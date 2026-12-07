using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Hacs.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// Draws every man's lofted skin (<see cref="LoftBody"/>), skinned on the GPU (<c>Hacs/Skinned</c>) to his bones (<see cref="Rig"/>), by the JS
    /// renderer's rules (<see cref="CrowdLod"/>): in a fight of more than 8, each side's lead in full and the rest as a crowd on their templates'
    /// skins, a crowd man culled off screen, his far body past 12 m, no shadow past 20 m; every man posed as often as his height on the screen
    /// asks (viewbudget.js), held as he was between poses. Each man's pose (his particles, weapons, shield and horse) as last posed is kept in
    /// <see cref="Posed"/>, so what is drawn of him by <see cref="FigureRenderer"/> (his head, hands, feet, weapons, shield, horse) goes with it.
    /// The men of one skin are one instanced call (two with the shadowless); nothing is allocated per frame. A lead on the base body whose lofted armour
    /// the pipeline builds (slice G4-W1: <see cref="ArmourSkins"/>) is drawn in it instead of his bare skin, on the same bones, a call a part in
    /// <c>Hacs/Armour</c>, his cloth swaying by his <see cref="ClothSwing"/> and the wind (Kit/SWAY-HOOK.md); one it does not draw yet keeps his bare skin.
    /// </summary>
    public sealed class BodyRenderer : IDisposable
    {
        /// <summary>A seek re-plays this many recorded frames before the one drawn, so each bone's twist (rig.js coherentFrames) is carried in as played.</summary>
        public const int WarmFrames = 30;
        /// <summary>A jump of more than this many frames forward (or any back) is a seek, not play.</summary>
        public const int SeekFrames = 8;
        private const int RowsPerMan = Rig.BoneCount * 3;
        private static readonly int BonesId = Shader.PropertyToID("_Bones");
        private static readonly int BoneBaseId = Shader.PropertyToID("_BoneBase");
        private static readonly int ColourId = Shader.PropertyToID("_Color");
        // the armour's sway (Hacs/Armour: Kit/SWAY-HOOK.md's uniforms)
        private static readonly int SwingId = Shader.PropertyToID("_ClothSwing"), HemId = Shader.PropertyToID("_ClothHem"), ClockId = Shader.PropertyToID("_ClothClock"),
            SoftId = Shader.PropertyToID("_ClothSoft"), WetId = Shader.PropertyToID("_ClothWet"), WindTimeId = Shader.PropertyToID("_ClothWindTime"),
            WindWayId = Shader.PropertyToID("_ClothWindWay"), WindStrengthId = Shader.PropertyToID("_ClothWindStrength");

        private sealed class Man
        {
            public Rig Rig;
            public double[] Inverses;
            public bool Crowd;
            public double HeightM;
            public Vector4 Colour;
            public readonly BoneFrame[] Frames = new BoneFrame[Rig.BoneCount], Previous = new BoneFrame[Rig.BoneCount];
            public bool HasPrevious, Stale = true;
            public CrowdDraw Draw = new CrowdDraw { Shadow = true };
            /// <summary>His lofted skin (a man drawn in full: the fits of his wrists and ankles read it) and his cloth's springs (slice G4-W3; null for a crowd man).</summary>
            public LoftMesh Full;
            public ClothSwing Sway;
            public int SwayFrame = -1;
            /// <summary>His lofted armour, drawn in place of his bare skin (slice G4-W1; null: the bare skin), or why not (<see cref="ArmourNote"/>).</summary>
            public ArmourSkin Armour;
            public string ArmourNote;
            /// <summary>His cloth's swing and hem per bone as the armour's shader reads them (Unity axes: z mirrored).</summary>
            public readonly Vector4[] SwingRows = new Vector4[Rig.BoneCount], HemRows = new Vector4[Rig.BoneCount];
        }

        /// <summary>A skin drawn for one or more men: a lead's own, or a crowd template's (with its far body); an armoured lead's, a material a submesh.</summary>
        private sealed class Skin
        {
            public Mesh Near, Far;
            public int[] Men;
            public Material[] Materials;
            /// <summary>
            /// Slice P1d, a kit a look: a colouring drawn on its shape's mesh (<see cref="SharedNear"/>: the mesh is the shape's first colouring's skin's, freed with
            /// that one) with its own vertex colours, three floats a vertex (<see cref="KitColours"/>; <see cref="Paint"/> the same for the shader, null with no device).
            /// </summary>
            public bool SharedNear;
            public float[] KitColours;
            public GraphicsBuffer Paint;
            /// <summary>A crowd colouring's kit (null: a lead's skin, or the bare crowd skin).</summary>
            public ArmourSkin Kit;
            /// <summary>The man whose body the skin's near mesh was built on (a crowd skin: its men are stretched from his bind frames), and the first man of its shape.</summary>
            public int Bound = -1, Shape = -1;
            /// <summary>Slice P1e: the far mesh carries its own colours (a kit's far body): its men are drawn white over them, not in their skin's colour.</summary>
            public bool FarPainted;
            public float[] FarColours;
        }

        /// <summary>A crowd shape's kit (crowdview.js crowdShapeKey: the men of one build and one outfit, whatever their colours), built once on its first man.</summary>
        private sealed class KitShape
        {
            public ArmourSkin Kit;
            public LoftMesh Body;
            public string Note;
            /// <summary>Slice P1e: the kit's far body (crowdview.js simplifyTemplate on the dressed body), in the shape's first colouring's colours.</summary>
            public FarMesh Far;
        }

        private readonly Material _material;
        private readonly Shader _armourShader;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Matrix4x4[] _identity = new Matrix4x4[InstanceBatch.MaxPerCall];
        private readonly float[] _bases = new float[InstanceBatch.MaxPerCall];
        private readonly Vector4[] _colours = new Vector4[InstanceBatch.MaxPerCall];
        private readonly D3[] _points = new D3[P.Count];
        private readonly double[] _scratch = new double[32];
        private readonly float[] _matrices = new float[Rig.BoneCount * Skinning.Floats];
        private readonly Plane[] _planes = new Plane[6];
        private Man[] _men = Array.Empty<Man>();
        private Skin[] _skins = Array.Empty<Skin>();
        private bool[] _culled = Array.Empty<bool>();
        private ComputeBuffer _bones;
        private GraphicsBuffer _noPaint;
        private static readonly int KitPaintId = Shader.PropertyToID("_KitPaint"), KitPaintOnId = Shader.PropertyToID("_KitPaintOn");
        private float[] _boneRows;
        private FrameBuffer _posed, _warm;
        private long _viewFrame;
        private int _lastFrame = -1;
        private int _count;
        // the cloth sway (slice G4-W3, Kit/SWAY-HOOK.md): the soft swing is the page's for the two of a duel (main.js :2235), the frames' length, the shared wind
        private double _frameSeconds = 1.0 / 60;
        private bool _softSwing;
        private PlaceWindBase _windBase;
        private string _windPlace;

        /// <summary>The view budget's tier (viewbudget.js VIEW_BUDGET.high on a desk), and its switch (off: every man posed every frame).</summary>
        public PoseBudget Budget = PoseBudget.High;
        public bool BudgetOn = true;

        /// <summary>Each man as last posed (the frame's buffer for <see cref="FigureRenderer"/>).</summary>
        public FrameBuffer Posed => _posed;
        /// <summary>Skins drawn in the last <see cref="Draw"/>, the calls they took, the men posed, and the skins built for this fight (vertices).</summary>
        public int Instances { get; private set; }
        public int Calls { get; private set; }
        public int PosedMen { get; private set; }
        public int SkinCount => _skins.Length;
        public int Vertices { get; private set; }

        /// <summary><paramref name="armour"/>: <c>Hacs/Armour</c>, for the leads' lofted armour (null: every man in his bare skin, as before slice G4-W1).</summary>
        public BodyRenderer(Material material, Shader armour = null)
        {
            _material = material;
            _armourShader = armour;
            for (int i = 0; i < _identity.Length; i++) _identity[i] = Matrix4x4.identity;
        }

        /// <summary>Fighter <paramref name="i"/>'s lofted armour as drawn (null: his bare skin), and why a lead drawn in full has none (null where he has it, or is not a lead).</summary>
        public ArmourSkin ArmourOf(int i) => Lofted(i) ? _men[i].Armour : null;
        public string ArmourNote(int i) => Lofted(i) ? _men[i].ArmourNote : null;

        /// <summary>Whether fighter <paramref name="i"/> is drawn lofted (else as G1's figure: a source without bodies).</summary>
        public bool Lofted(int i) => i < _men.Length && _men[i] != null;

        /// <summary>The bone frames fighter <paramref name="i"/> was last posed with (null: not lofted). Read-only: the helmets and scabbards ride on them (slice G4-W2).</summary>
        public BoneFrame[] FramesOf(int i) => Lofted(i) && _men[i].HasPrevious ? _men[i].Frames : null;

        /// <summary>Whether fighter <paramref name="i"/> was left out of the last frame (a crowd man off screen: nothing of him drawn).</summary>
        public bool Culled(int i) => i < _culled.Length && _culled[i];

        /// <summary>Fighter <paramref name="i"/>'s head bone's frame as last posed (the JS's axes): where <see cref="HeadRenderer"/> sets his head.</summary>
        public bool HeadFrame(int i, out BoneFrame frame)
        {
            frame = default;
            if (!Lofted(i)) return false;
            frame = _men[i].Frames[Rig.Head];
            return true;
        }

        /// <summary>Whether fighter <paramref name="i"/> is a crowd man, and whether he was drawn with his far body.</summary>
        public bool CrowdMan(int i) => Lofted(i) && _men[i].Crowd;
        public bool Far(int i) => Lofted(i) && _men[i].Draw.Far;

        /// <summary>Fighter <paramref name="i"/>'s lofted skin when he is drawn in full (else null), his bone frames as last posed (JS axes), and his cloth swing: the per-bone offsets the body shader reads (Kit/SWAY-HOOK.md).</summary>
        public LoftMesh LoftOf(int i) => Lofted(i) ? _men[i].Full : null;
        public ClothSwing SwayOf(int i) => Lofted(i) ? _men[i].Sway : null;

        /// <summary>Build the skins of a fight's men (once a fight: lofting, relaxing and weighting a skin is a millisecond or two).</summary>
        public void Build(IFrameSource source)
        {
            Release();
            int n = source.FighterCount;
            _men = new Man[n];
            _culled = new bool[n];
            _posed = source.CreateBuffer();
            _warm = source.CreateBuffer();
            _lastFrame = -1;
            _frameSeconds = source.FrameSeconds > 0 ? source.FrameSeconds : 1.0 / 60;
            _softSwing = n <= 2;
            _windPlace = null;
            Vertices = 0;
            CrowdKits = 0;
            CrowdKitShapes = 0;
            CrowdKitNotes.Clear();
            bool crowded = CrowdLod.Crowded(n);
            int redLead = CrowdLod.LeadOf(source, 0), blueLead = CrowdLod.LeadOf(source, 1);
            var skins = new List<Skin>();
            var men = new List<List<int>>();
            var templates = new Dictionary<int, int>();
            var templateMeshes = new Dictionary<int, LoftMesh>();
            var shapes = new Dictionary<int, KitShape>();
            var ownFrames = new BoneFrame[Rig.BoneCount];
            // (slice G4-W1d: the lofted armour's build and fit, nearly all of an armoured lead's cost at open, is made for every lead at once on worker threads while this thread lofts the skins)
            // (slice P1e: the first man of each colouring's look, read once, here on the main thread: the Sim's memo tables are for one thread)
            var clock = System.Diagnostics.Stopwatch.StartNew();
            long msLooks, msKits = 0, msRecolours = 0, msFar = 0, msBare = 0, at;
            int[] kitShapes = KitShapes(source, crowded, redLead, blueLead);
            msLooks = clock.ElapsedMilliseconds;
            CrowdKitLooks = 0;
            if (kitShapes != null) for (int i = 0; i < n; i++) if (kitShapes[i] == i) CrowdKitLooks++;
            Task<FitFinal>[] ahead = BuildArmourAhead(source, crowded, redLead, blueLead, kitShapes);
            for (int i = 0; i < n; i++)
            {
                FighterInfo info = source.Fighter(i);
                BodyRecord body = info.Body;
                if (body == null) continue;
                var man = new Man
                {
                    Rig = new Rig(body),
                    HeightM = body.HeightM,
                    Colour = new Vector4(info.Skin.r / 255f, info.Skin.g / 255f, info.Skin.b / 255f, 1f),
                    Crowd = crowded && i != redLead && i != blueLead,
                };
                int skin;
                if (!man.Crowd)
                {
                    // The page's default body is the base body (basebody.js) wherever the replay carries its record and the rig is baked.
                    BaseRig[] baseRigs = body.Base != null ? BaseRig.Shared() : null;
                    BaseRig baseRig = baseRigs?[body.Has(BodyRecord.Female) ? 1 : 0];
                    LoftMesh full = baseRigs != null
                        ? BaseBody.Build(body, baseRig)
                        : LoftBody.Build(body, lowDetail: false);
                    man.Inverses = Skinning.Inverses(full.BindFrames);
                    man.Full = full;
                    man.Sway = new ClothSwing(Rig.BoneCount);
                    skin = skins.Count;
                    // (slice G4-W1: the page's lofted armour over the base body, bound to the same bind frames; a man it does not draw yet keeps his bare skin)
                    man.Armour = baseRig != null && _armourShader != null ? ArmourFor(info, baseRig, out man.ArmourNote, ahead?[i]) : null;
                    if (baseRig != null && _armourShader == null) man.ArmourNote = "no Hacs/Armour shader";
                    if (man.Armour != null)
                    {
                        skins.Add(new Skin { Near = man.Armour.Split.Mesh, Materials = man.Armour.Materials });
                        Vertices += man.Armour.Vertices;
                    }
                    else
                    {
                        skins.Add(new Skin { Near = BodyMeshes.Of(full, info.Name) });
                        Vertices += full.Vertices;
                    }
                    men.Add(new List<int>());
                }
                else
                {
                    int template = info.Template >= 0 && info.Template < n && source.Fighter(info.Template).Body != null ? info.Template : i;
                    // (slice P1b: in its kit a crowd is grouped by its colouring, the men of one look: the first of them carries the base record his kit is built on)
                    int look = KitOf(source, i);
                    if (look >= 0) template = look;
                    if (!templates.TryGetValue(template, out skin))
                    {
                        FighterInfo of = source.Fighter(template);
                        skin = skins.Count;
                        templates.Add(template, skin);
                        // (slice P1b, the men's kit: a battle's men are drawn near in their template's kit, the lofted armour over the base body made once a template as a
                        // lead's is, and stretched to each man as the bare crowd skin is; the page bakes a crowd's kit into its templates the same way (crowdview.js))
                        // (slice P1d, a kit a look: the kit is built once a shape, on the shape's first man, and a colouring of it is that mesh with its own colours and
                        // materials, as the page shares a shape between its colourings (render.js shareShape); its men are stretched from the shape's man)
                        ArmourSkin kit = null;
                        LoftMesh kitBody = null;
                        int shapeMan = template;
                        bool sharedNear = false;
                        if (DressCrowd && _armourShader != null && of.Body.Base != null)
                        {
                            shapeMan = kitShapes != null && kitShapes[template] >= 0 ? kitShapes[template] : template;
                            FighterInfo first = source.Fighter(shapeMan);
                            BaseRig kitRig = BaseRig.Shared()?[first.Body.Has(BodyRecord.Female) ? 1 : 0];
                            if (kitRig != null)
                            {
                                if (!shapes.TryGetValue(shapeMan, out KitShape shape))
                                {
                                    shape = new KitShape();
                                    at = clock.ElapsedMilliseconds;
                                    shape.Kit = ArmourFor(first, kitRig, out shape.Note, ahead?[shapeMan]);
                                    if (shape.Kit != null) shape.Body = BaseBody.Build(first.Body, kitRig);
                                    msKits += clock.ElapsedMilliseconds - at;
                                    at = clock.ElapsedMilliseconds;
                                    if (shape.Kit != null) shape.Far = FarBody.Build(shape.Kit.Paint.Final, shape.Kit.Paint.Colors, shape.Kit.Paint.SkinMask);
                                    msFar += clock.ElapsedMilliseconds - at;
                                    shapes.Add(shapeMan, shape);
                                    if (shape.Kit != null) CrowdKitShapes++;
                                }
                                string kitNote = shape.Note;
                                at = clock.ElapsedMilliseconds;
                                if (shapeMan == template) kit = shape.Kit;
                                else if (shape.Kit != null) kit = Recoloured(of, first, kitRig, shape.Kit, out kitNote, out sharedNear);
                                msRecolours += clock.ElapsedMilliseconds - at;
                                if (kit != null) kitBody = shape.Body;
                                else if (kitNote != null) CrowdKitNotes.Add(of.Name + ": " + kitNote);
                            }
                        }
                        if (kit != null)
                        {
                            templateMeshes.Add(template, kitBody);
                            // (slice P1e: his far body is his kit's, merged as the page merges a dressed template's (crowdview.js simplifyTemplate), in his own colours
                            // (clusterColors); it was the bare crowd skin in his skin's colour, so an army seen from afar was pale and naked)
                            at = clock.ElapsedMilliseconds;
                            FarMesh kitFar = shapes[shapeMan].Far;
                            bool ownFar = ReferenceEquals(kit.Paint.Final, shapes[shapeMan].Kit.Paint.Final);
                            if (!ownFar) kitFar = FarBody.Build(kit.Paint.Final, kit.Paint.Colors, kit.Paint.SkinMask);
                            float[] farColours = shapeMan == template || !ownFar ? kitFar.Colors : FarBody.ClusterColors(kitFar, kit.Paint.Colors);
                            var dressed = new Skin { Near = kit.Split.Mesh, Materials = kit.Materials, Far = BodyMeshes.Of(kitFar, of.Name + " (far)", farColours), FarPainted = true, Bound = shapeMan, Shape = shapeMan, SharedNear = sharedNear, Kit = kit };
                            if (sharedNear) dressed.KitColours = kit.Paint.Colors;
                            dressed.FarColours = farColours;
                            msFar += clock.ElapsedMilliseconds - at;
                            skins.Add(dressed);
                            Vertices += (sharedNear ? 0 : kit.Vertices) + kitFar.Vertices;
                            CrowdKits++;
                        }
                        else
                        {
                            at = clock.ElapsedMilliseconds;
                            LoftMesh crowdSkin = LoftBody.Build(of.Body, lowDetail: true);
                            var colour = new[] { (float)(of.Skin.r / 255.0), (float)(of.Skin.g / 255.0), (float)(of.Skin.b / 255.0) };
                            FarMesh far = FarBody.Build(crowdSkin, colour);
                            templateMeshes.Add(template, crowdSkin);
                            skins.Add(new Skin { Near = BodyMeshes.Of(crowdSkin, of.Name + " (crowd)"), Far = BodyMeshes.Of(far, of.Name + " (far)"), Bound = template });
                            Vertices += crowdSkin.Vertices + far.Vertices;
                            msBare += clock.ElapsedMilliseconds - at;
                        }
                        men.Add(new List<int>());
                    }
                    LoftMesh shared = templateMeshes[template];
                    man.Rig.BoneFrames(Rig.BindPoints(body), ownFrames);
                    man.Inverses = Skinning.StretchedInverses(shared.BindFrames, ownFrames, body.Lengths[BodyRecord.HeadRadius] / source.Fighter(skins[skin].Bound).Body.Lengths[BodyRecord.HeadRadius]);
                }
                men[skin].Add(i);
                _men[i] = man;
            }
            _skins = new Skin[skins.Count];
            for (int s = 0; s < skins.Count; s++)
            {
                skins[s].Men = men[s].ToArray();
                _skins[s] = skins[s];
            }
            OpenTimes = $"the bodies in {clock.ElapsedMilliseconds} ms: the looks read in {msLooks}, {CrowdKitShapes} kits built and painted in {msKits}, {CrowdKits - CrowdKitShapes} colourings painted in {msRecolours}, the far bodies in {msFar}, the bare crowd skins in {msBare}";
            if (_skins.Length == 0) return;
            _boneRows = new float[n * RowsPerMan * 4];
            // (No graphics device, -nographics: the men are posed and chosen as ever, and nothing is sent to be drawn.)
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            _bones = new ComputeBuffer(n * RowsPerMan, 16);
            _bones.SetData(_boneRows);
            // (slice P1d: a colouring's own colours on its shape's mesh, three floats a vertex, read by the vertex's number: Hacs/Armour _KitPaint)
            _noPaint = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, 12);
            _noPaint.SetData(new float[3]);
            foreach (Skin skin in _skins)
            {
                if (skin.KitColours == null) continue;
                skin.Paint = new GraphicsBuffer(GraphicsBuffer.Target.Structured, skin.KitColours.Length / 3, 12);
                skin.Paint.SetData(skin.KitColours);
            }
            _block.Clear();
            _block.SetBuffer(BonesId, _bones);
        }

        /// <summary>A lead's lofted armour from his records (<see cref="ArmourSkins"/>), or null and why: the pipeline does not draw him yet (NotSupported), or no tables.</summary>
        private ArmourSkin ArmourFor(FighterInfo info, BaseRig rig, out string note, Task<FitFinal> ahead = null)
        {
            note = null;
            try
            {
                // (a build that threw NotSupported on its thread is that exception here, as if it had been made here)
                FitFinal built = null;
                if (ahead != null)
                {
                    try { built = ahead.Result; }
                    catch (AggregateException e) when (e.InnerException is NotSupportedException) { throw e.InnerException; }
                }
                ArmourPaint paint = ArmourSkins.Paint(info.Body, info.Dress, rig, HexOf(info.Skin), HexOf(info.CornerColour), built);
                if (paint == null)
                {
                    note = "the Sim's tables are not loaded: " + DressTables.Error;
                    return null;
                }
                return ArmourSkins.Make(paint, _armourShader, info.Name + " (armour)");
            }
            catch (NotSupportedException e)
            {
                note = e.Message;
                return null;
            }
        }

        /// <summary>Slice P1b: a crowd's men drawn near in their template's kit (the lofted armour), not the bare crowd skin. Off: as before (the tests' crowds, the recorded fights).</summary>
        public static bool DressCrowd;
        /// <summary>The crowd templates drawn in their kit by the last <see cref="Build"/>, and those the armour pipeline would not make, with why.</summary>
        public int CrowdKits { get; private set; }
        /// <summary>Slice P1d: the kits built for them, one a shape (crowdview.js crowdShapeKey); the other colourings are a shape's mesh in their own colours.</summary>
        public int CrowdKitShapes { get; private set; }

        /// <summary>Slice P1e: the looks among the crowd's colourings in the last <see cref="Build"/> (<see cref="ArmourPipeline.LookKey"/>): a kit is built for each the pipeline makes.</summary>
        public int CrowdKitLooks { get; private set; }
        /// <summary>Slice P1e: where the last <see cref="Build"/>'s time went (ms), for the opening's measure.</summary>
        public string OpenTimes { get; private set; } = "";

        /// <summary>
        /// Slice P1e, a kit a look: for each crowd colouring's first man (<see cref="KitOf"/>), the first such man of his look (<see cref="ArmourPipeline.LookKey"/>: his
        /// sex and his dress's pieces, whatever their colours), whose kit his colouring is drawn in; -1 for every other man. A man whose dress cannot be read is his
        /// own. Null where no crowd is dressed. (The record's template, crowdview.js crowdShapeKey, is nearly a man a shape in a cast battle, 506 of the 510: it keeps
        /// his aptitude, training and body fat. So the kit's girth is its look's first man's, and the others of the look are stretched to it by their bones.)
        /// </summary>
        private static int[] KitShapes(IFrameSource source, bool crowded, int redLead, int blueLead)
        {
            if (!crowded || !DressCrowd) return null;
            int n = source.FighterCount;
            var shapes = new int[n];
            var firstOf = new Dictionary<string, int>();
            for (int i = 0; i < n; i++)
            {
                shapes[i] = -1;
                FighterInfo info = source.Fighter(i);
                if (info.Body == null || i == redLead || i == blueLead || KitOf(source, i) != i) continue;
                shapes[i] = i;
                ArmourDress dress;
                try { dress = ArmourPipeline.DressOf(info.Dress); }
                catch (NotSupportedException) { continue; }
                if (dress == null) continue;
                string key = ArmourPipeline.LookKey(info.Body.Has(BodyRecord.Female) ? "female" : "male", dress);
                if (firstOf.TryGetValue(key, out int first)) shapes[i] = first;
                else firstOf.Add(key, i);
            }
            return shapes;
        }

        /// <summary>
        /// Slice P1d: colouring <paramref name="of"/>'s kit on its shape's (<paramref name="shape"/>, built on <paramref name="first"/>): the shape's build painted
        /// from this colouring's own dress, skin and side. <paramref name="shared"/>: drawn on the shape's own mesh (the same split of its triangles); else
        /// (an armour's `matte` that differs within a shape) a mesh of its own from the same build. Null and why where the dress cannot be read.
        /// </summary>
        private ArmourSkin Recoloured(FighterInfo of, FighterInfo first, BaseRig rig, ArmourSkin shape, out string note, out bool shared)
        {
            note = null;
            shared = false;
            try
            {
                ArmourPaint paint = ArmourSkins.Paint(first.Body, of.Dress, rig, HexOf(of.Skin), HexOf(of.CornerColour), null, shape.Paint);
                if (paint == null)
                {
                    note = "the Sim's tables are not loaded: " + DressTables.Error;
                    return null;
                }
                shared = ArmourSkins.SharesSplit(shape, paint);
                return shared ? ArmourSkins.Recoloured(shape, paint, _armourShader) : ArmourSkins.Make(paint, _armourShader, of.Name + " (armour)");
            }
            catch (NotSupportedException e)
            {
                note = e.Message;
                return null;
            }
        }

        /// <summary>
        /// Slice P1d, for tests: skin <paramref name="s"/>'s kit as built. <paramref name="men"/> its men, <paramref name="shape"/> the first man of its shape
        /// (-1: no crowd kit), <paramref name="kit"/> the kit, <paramref name="mesh"/> its near mesh and <paramref name="colours"/> its own vertex colours where the mesh is its shape's (else null:
        /// the mesh's own colours are its).
        /// </summary>
        public void KitOfSkin(int s, out int[] men, out int shape, out ArmourSkin kit, out Mesh mesh, out float[] colours)
        {
            Skin skin = _skins[s];
            men = skin.Men;
            shape = skin.Kit != null ? skin.Shape : -1;
            kit = skin.Kit;
            mesh = skin.Near;
            colours = skin.KitColours;
        }

        /// <summary>Slice P1e, for tests: skin <paramref name="s"/>'s far mesh and, where it is a kit's far body, its own colours (else null: drawn in the man's skin colour).</summary>
        public void FarOfSkin(int s, out Mesh far, out float[] colours)
        {
            far = _skins[s].Far;
            colours = _skins[s].FarColours;
        }
        public readonly List<string> CrowdKitNotes = new List<string>();
        private static readonly Vector4[] NoSwing = new Vector4[Rig.BoneCount];

        /// <summary>The man whose kit crowd man <paramref name="i"/> is drawn in: the first of his colouring, where the record gives that man a base record and a dress; else -1 (the bare crowd skin).</summary>
        private static int KitOf(IFrameSource source, int i)
        {
            if (!DressCrowd) return -1;
            int n = source.FighterCount, look = source.Fighter(i).Colouring;
            if (look < 0 || look >= n) return -1;
            FighterInfo of = source.Fighter(look);
            return of.Body?.Base != null && of.Dress != null ? look : -1;
        }

        /// <summary>Whether <see cref="Build"/> makes the men's armour on worker threads (the same arrays, a test compares; false: on this thread, as before).</summary>
        public static bool ParallelArmour = true;

        /// <summary>
        /// Starts <see cref="ArmourPipeline.Build"/> for each lead the armour is drawn on (the men <see cref="Build"/> asks it of), on the thread pool. The build reads only the man's
        /// record, his dress (made here: that reads and fills the Sim's memo tables, which are not for two threads) and the shared base rig and tables, and writes only its own arrays;
        /// the pipeline's lazily made statics are made first, here. Null: nothing started (no shader, the switch off, or one core).
        /// </summary>
        private Task<FitFinal>[] BuildArmourAhead(IFrameSource source, bool crowded, int redLead, int blueLead, int[] kitShapes)
        {
            if (_armourShader == null || !ParallelArmour || SystemInfo.processorCount < 2) return null;
            BaseRig[] rigs = BaseRig.Shared();
            if (rigs == null) return null;
            int n = source.FighterCount;
            Task<FitFinal>[] tasks = null;
            // (slice P1b: with a crowd in its kit, the templates' armour is made ahead too)
            bool[] isTemplate = null;
            if (kitShapes != null)
            {
                isTemplate = new bool[n];
                // (slice P1d: a kit is built once a shape, on the shape's first man)
                for (int i = 0; i < n; i++) if (kitShapes[i] >= 0) isTemplate[kitShapes[i]] = true;
            }
            for (int i = 0; i < n; i++)
            {
                FighterInfo info = source.Fighter(i);
                BodyRecord body = info.Body;
                if (body?.Base == null || info.Dress == null || (crowded && i != redLead && i != blueLead && !(isTemplate != null && isTemplate[i]))) continue;
                ArmourDress dress;
                try { dress = ArmourPipeline.DressOf(info.Dress); }
                catch (NotSupportedException) { continue; }
                if (dress == null) continue;
                if (tasks == null)
                {
                    tasks = new Task<FitFinal>[n];
                    // (slice T1: every lazily read table is made here, on this thread, before a worker asks: Resources.Load is for the main thread, and the rest are locked)
                    _ = LoftData.Shared;
                    _ = ArmourPipeline.Spec;
                    _ = FaceData.Shared();
                }
                BaseRig rig = rigs[body.Has(BodyRecord.Female) ? 1 : 0];
                tasks[i] = Task.Run(() => ArmourPipeline.Build(body, dress, rig));
            }
            return tasks;
        }

        private static int HexOf(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;

        /// <summary>Fighter <paramref name="i"/>'s skinning rows as last posed (17 bones × 3 rows × 4, Unity axes): for tests.</summary>
        public void BoneRows(int i, float[] into) => Array.Copy(_boneRows, i * RowsPerMan * 4, into, 0, RowsPerMan * 4);

        /// <summary>Pose the men due this frame from <paramref name="frame"/> (the blended frame), choose how each is drawn, and draw the skins.</summary>
        public void Draw(IFrameSource source, FrameBuffer frame, Camera camera)
        {
            Instances = 0;
            Calls = 0;
            PosedMen = 0;
            if (_posed == null) return;
            _viewFrame++;
            if (_lastFrame < 0 || frame.Frame < _lastFrame || frame.Frame - _lastFrame > SeekFrames) Warm(source, frame.Frame);
            _lastFrame = frame.Frame;
            ClothWind.Update(ref _windBase, ref _windPlace, source.Arena.Place ?? "", WeatherWind.None, frame.Frame * _frameSeconds);
            // (the wind every armour's cloth takes: clothwind.js's shared uniforms, its way's z mirrored)
            Shader.SetGlobalFloat(WindTimeId, (float)ClothWind.Time);
            Shader.SetGlobalFloat(WindStrengthId, (float)ClothWind.Strength);
            Shader.SetGlobalVector(WindWayId, new Vector4((float)ClothWind.WayX, (float)-ClothWind.WayZ, 0f, 0f));
            GeometryUtility.CalculateFrustumPlanes(camera, _planes);
            double scale = CrowdLod.ScreenScale(camera.pixelHeight, camera.fieldOfView);
            Vector3 eye = camera.transform.position;
            for (int i = 0; i < _men.Length; i++)
            {
                Man man = _men[i];
                if (man == null)
                {
                    // (drawn as G1's figure, every frame)
                    _posed.CopyFighter(frame, i);
                    _culled[i] = false;
                    continue;
                }
                Vector3 pelvis = frame.Particle(i, P.Pelvis);
                double distance = (pelvis - eye).magnitude;
                bool fallen = FrameFlags.State(frame.Flags[i]) != FrameFlags.Up;
                if (man.Crowd) CrowdLod.ChooseDraw(ref man.Draw, distance, fallen, safe: false, inView: InView(pelvis, (float)CrowdLod.CullRadius), inShadow: true);
                _culled[i] = man.Draw.Culled;
                if (man.Draw.Culled)
                {
                    man.Stale = true;
                    continue;
                }
                double px = CrowdLod.ScreenPx(scale, man.HeightM, distance);
                if (BudgetOn && !CrowdLod.PoseNow(Budget, px, fallen, man.Stale, safe: false, _viewFrame, i)) continue;
                man.Stale = false;
                _posed.CopyFighter(frame, i);
                Pose(man, frame, i);
                Sway(man, frame.Frame);
                PosedMen++;
            }
            if (_bones != null) _bones.SetData(_boneRows);
            for (int s = 0; s < _skins.Length; s++)
            {
                Skin skin = _skins[s];
                DrawSkin(skin, skin.Near, far: false, shadow: true);
                DrawSkin(skin, skin.Near, far: false, shadow: false);
                if (skin.Far == null) continue;
                DrawSkin(skin, skin.Far, far: true, shadow: true);
                DrawSkin(skin, skin.Far, far: true, shadow: false);
            }
        }

        /// <summary>A man's bones from fighter <paramref name="i"/>'s particles of <paramref name="frame"/> (Unity axes, z mirrored back to the JS's), carried on from his last.</summary>
        private void Bones(Man man, FrameBuffer frame, int i)
        {
            float[] particles = frame.Particles;
            int at = i * FrameBuffer.ParticleFloats;
            for (int p = 0; p < P.Count; p++) _points[p] = new D3(particles[at + p * 3], particles[at + p * 3 + 1], -particles[at + p * 3 + 2]);
            man.Rig.BoneFrames(_points, man.Frames);
            Rig.CoherentFrames(man.Frames, man.HasPrevious ? man.Previous : null);
            Array.Copy(man.Frames, man.Previous, Rig.BoneCount);
            man.HasPrevious = true;
        }

        /// <summary>The man's cloth springs moved on to <paramref name="frameNumber"/> (clothsway.js ClothSwing.update, at the frames' own length: none while the frame is the same).</summary>
        private void Sway(Man man, int frameNumber)
        {
            if (man.Sway == null) return;
            double dt = man.SwayFrame < 0 ? 0 : Math.Max(0, frameNumber - man.SwayFrame) * _frameSeconds;
            man.Sway.SoftWanted = _softSwing ? 1 : 0;
            man.Sway.Update(man.Frames, dt);
            man.SwayFrame = frameNumber;
            if (man.Armour == null) return;
            float[] swing = man.Sway.Swing, hem = man.Sway.Hem;
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                man.SwingRows[bone] = new Vector4(swing[bone * 3], swing[bone * 3 + 1], -swing[bone * 3 + 2], 0f);
                man.HemRows[bone] = new Vector4(hem[bone * 3], hem[bone * 3 + 1], -hem[bone * 3 + 2], 0f);
            }
        }

        /// <summary>Pose a man: his bones, and their skinning matrices (three.js's, float32) into the bone buffer as three rows each, in Unity's axes (S M S, S the z mirror).</summary>
        private void Pose(Man man, FrameBuffer frame, int i)
        {
            Bones(man, frame, i);
            Skinning.BoneMatrices(man.Frames, man.Inverses, _matrices, 0, _scratch);
            float[] rows = _boneRows;
            int to = i * RowsPerMan * 4;
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                int m = bone * Skinning.Floats;
                for (int r = 0; r < 3; r++)
                {
                    // row r of S M S: element (r, c) times s_r s_c, s = (1, 1, -1, 1)
                    float sr = r == 2 ? -1f : 1f;
                    rows[to++] = _matrices[m + r] * sr;
                    rows[to++] = _matrices[m + 4 + r] * sr;
                    rows[to++] = -_matrices[m + 8 + r] * sr;
                    rows[to++] = _matrices[m + 12 + r] * sr;
                }
            }
        }

        /// <summary>After a seek: every man's bones re-played over the recorded frames before <paramref name="frame"/>, as if played to it.</summary>
        private void Warm(IFrameSource source, int frame)
        {
            for (int i = 0; i < _men.Length; i++)
            {
                if (_men[i] == null) continue;
                _men[i].HasPrevious = false;
                _men[i].Stale = true;
                _men[i].SwayFrame = -1;
            }
            for (int k = Math.Max(0, frame - WarmFrames); k < frame; k++)
            {
                source.ReadFrame(k, _warm);
                for (int i = 0; i < _men.Length; i++)
                    if (_men[i] != null)
                    {
                        Bones(_men[i], _warm, i);
                        Sway(_men[i], k);
                    }
            }
        }

        private bool InView(Vector3 centre, float radius)
        {
            for (int p = 0; p < 6; p++) if (_planes[p].GetDistanceToPoint(centre) < -radius) return false;
            return true;
        }

        private void DrawSkin(Skin skin, Mesh mesh, bool far, bool shadow)
        {
            _count = 0;
            int[] men = skin.Men;
            for (int k = 0; k < men.Length; k++)
            {
                int i = men[k];
                Man man = _men[i];
                if (_culled[i] || man.Draw.Far != far || man.Draw.Shadow != shadow) continue;
                if (_count == InstanceBatch.MaxPerCall) Flush(skin, mesh, shadow);
                _bases[_count] = i * Rig.BoneCount;
                // (the armour's paint is in its vertex colours, the skin's too)
                _colours[_count] = skin.Materials != null && (!far || skin.FarPainted) ? Vector4.one : man.Colour;
                _count++;
            }
            Flush(skin, mesh, shadow);
        }

        private void Flush(Skin skin, Mesh mesh, bool shadow)
        {
            if (_count == 0) return;
            if (_bones != null)
            {
                _block.SetFloatArray(BoneBaseId, _bases);
                _block.SetVectorArray(ColourId, _colours);
                ShadowCastingMode shadows = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                // (slice P1b: a crowd colouring in its kit has a far body too, the bare one, drawn with the body's own material: the kit's materials are for the kit's mesh)
                Material[] kit = KitMaterials(skin, mesh);
                if (kit == null) Graphics.DrawMeshInstanced(mesh, 0, _material, _identity, _count, _block, shadows, true);
                else
                {
                    // an armoured lead (his skin is his alone): his swing, and a call a part
                    // (slice P1b: a crowd template's kit is many men's: its cloth hangs still, as the page's baked crowd's does)
                    Man man = _men[skin.Men[0]];
                    bool swings = man.Sway != null;
                    _block.SetVectorArray(SwingId, swings ? man.SwingRows : NoSwing);
                    _block.SetVectorArray(HemId, swings ? man.HemRows : NoSwing);
                    _block.SetFloat(ClockId, swings ? (float)man.Sway.Clock : 0f);
                    _block.SetFloat(SoftId, swings ? (float)man.Sway.Soft : 0f);
                    _block.SetFloat(WetId, swings ? (float)man.Sway.Wet : 0f);
                    // (slice P1d: a colouring on its shape's mesh is painted from its own colours; any other kit from its mesh's)
                    _block.SetBuffer(KitPaintId, skin.Paint ?? _noPaint);
                    _block.SetFloat(KitPaintOnId, skin.Paint != null ? 1f : 0f);
                    for (int s = 0; s < kit.Length; s++) Graphics.DrawMeshInstanced(mesh, s, kit[s], _identity, _count, _block, shadows, true);
                }
            }
            Instances += _count;
            Calls += skin.Materials?.Length ?? 1;
            _count = 0;
        }

        /// <summary>The materials one of a skin's meshes is drawn with, a call a submesh: the kit's for the kit's own mesh; null for the body's one material (a bare skin, and a kit colouring's far body).</summary>
        private static Material[] KitMaterials(Skin skin, Mesh mesh) => skin.Materials == null || mesh == skin.Far ? null : skin.Materials;

        /// <summary>
        /// Slice P1c: the submeshes of skin <paramref name="s"/>'s near or far mesh, and the calls <see cref="Flush"/> draws it with (-1, -1: no such mesh). They must be the same:
        /// a call past the mesh's submeshes throws in the draw and takes every later skin of the frame with it (run3 and walls2: a kit colouring's far body drawn with the kit's materials).
        /// </summary>
        public void DrawCalls(int s, bool far, out int submeshes, out int calls)
        {
            Skin skin = _skins[s];
            Mesh mesh = far ? skin.Far : skin.Near;
            submeshes = mesh != null ? mesh.subMeshCount : -1;
            calls = mesh != null ? KitMaterials(skin, mesh)?.Length ?? 1 : -1;
        }

        private void Release()
        {
            foreach (Skin skin in _skins)
            {
                // (a colouring on its shape's mesh: the mesh is freed with the shape's own skin)
                if (!skin.SharedNear) Destroy(skin.Near);
                Destroy(skin.Far);
                if (skin.Materials != null) foreach (Material material in skin.Materials) Destroy(material);
                skin.Paint?.Release();
                skin.Paint = null;
            }
            _skins = Array.Empty<Skin>();
            _bones?.Release();
            _bones = null;
            _noPaint?.Release();
            _noPaint = null;
        }

        private static void Destroy(UnityEngine.Object thing)
        {
            if (thing == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(thing);
            else UnityEngine.Object.DestroyImmediate(thing);
        }

        public void Dispose() => Release();
    }
}
