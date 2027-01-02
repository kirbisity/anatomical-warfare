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
    public sealed partial class BodyRenderer : IDisposable
    {
        /// <summary>A seek re-plays this many recorded frames before the one drawn, so each bone's twist (rig.js coherentFrames) is carried in as played.</summary>
        public const int WarmFrames = 30;
        /// <summary>A jump of more than this many frames forward (or any back) is a seek, not play.</summary>
        public const int SeekFrames = 8;
        private const int RowsPerMan = Rig.BoneCount * 3;
        private static readonly int BonesId = Shader.PropertyToID("_Bones");
        private static readonly int BoneBaseId = Shader.PropertyToID("_BoneBase");
        private static readonly int BadgeId = Shader.PropertyToID("_HacsBadge");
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
            public double HeightM, NeckM;
            public Vector4 Colour;
            public readonly BoneFrame[] Frames = new BoneFrame[Rig.BoneCount], Previous = new BoneFrame[Rig.BoneCount];
            public bool HasPrevious, Stale = true;
            public CrowdDraw Draw = new CrowdDraw { Shadow = true };
            /// <summary>His lofted skin (a man drawn in full: the fits of his wrists and ankles read it) and his cloth's springs (slice G4-W3; null for a crowd man).</summary>
            public LoftMesh Full;
            /// <summary>The skin at rest that <see cref="Inverses"/> are for: his own, or his crowd template's.</summary>
            public LoftMesh Rest;
            public ClothSwing Sway;
            public double SwayAt = double.NaN;
            /// <summary>His lofted armour, drawn in place of his bare skin (slice G4-W1; null: the bare skin), or why not (<see cref="ArmourNote"/>).</summary>
            public ArmourSkin Armour;
            public string ArmourNote;
            /// <summary>A machine (no skin: <see cref="MachineRenderer"/> draws his shells) or a robot dog's load (never drawn as a man), else none.</summary>
            public MachineKind Machine;
            /// <summary>His cloth's swing and hem per bone as the armour's shader reads them (Unity axes: z as drawn).</summary>
            public readonly Vector4[] SwingRows = new Vector4[SwayBones], HemRows = new Vector4[SwayBones];
            /// <summary>The first bone of his block of the buffer (<see cref="PlanBones"/>), his skirts' swing, and his modelled kit (null: none).</summary>
            public int Block;
            /// <summary>His body's record, for the skeleton of a half of him (BodyRendererSevered).</summary>
            public BodyRecord CutBody;
            public double SkirtAt = double.NaN;
            public KitSwing SkirtSwing;
            public Worn Kit;
            /// <summary>
            /// (round 12) A crowd man under <see cref="TinyPx"/>: drawn on the far body of the first template of his sex (<see cref="TinySkin"/>),
            /// stretched to his own bones (<see cref="TinyInverses"/>), so the tiny men of a battle share a few instanced calls, not one a man.
            /// </summary>
            public int TinySkin = -1;
            public double[] TinyInverses;
            public bool Tiny;
            /// <summary>(mac/crowdlooks) Which bones' inverses he was last posed with (<see cref="With"/>: his own skin's, his tiny body's, his dress's).</summary>
            public int PosedWith;
            /// <summary>
            /// (mac/crowdlooks) A crowd man's dress (<see cref="CrowdDress"/>): his group's index (-1 none), the bone inverses that fit the group's dressed
            /// body to him, whether he was drawn in it in the last frame, and the colour his tiny body takes once his group is dressed.
            /// </summary>
            public int DressGroup = -1;
            public double[] DressInverses;
            public bool Dressed;
            public Vector4 TinyColour;
            public bool HasTinyColour;
            /// <summary>Which of his group's paints he wears, and how much of his close body is drawn (<see cref="CloseMen"/>: 0 none, 1 all).</summary>
            public int DressLot;
            public float CloseShare;
        }

        /// <summary>A skin drawn for one or more men: a lead's own, or a crowd template's (with its far body); an armoured lead's, a material a submesh.</summary>
        private sealed class Skin
        {
            public Mesh Near, Far;
            public int[] Men;
            /// <summary>(round 12) The crowd men drawn on this skin's far body while tiny, its own among them (empty for a skin no one shares so).</summary>
            public int[] TinyMen = Array.Empty<int>();
            public Material[] Materials;
            /// <summary>(mac/crowdlooks) A crowd dress group's skin: its men drawn on it while <see cref="Man.Dressed"/>, its far body in its painted colours.</summary>
            public bool Dress;
            /// <summary>
            /// (mac/crowdlooks) A crowd template's skin painted in his clothes' colours by bone (<see cref="StandInTint"/>), drawn in the armour's cloth
            /// material while his dress is made (or where the pipeline cannot make it); <see cref="Tiny"/>: its far body unpainted, for the tiny men it carries.
            /// </summary>
            public bool StandIn;
            public Mesh Tiny;
            /// <summary>The badge on its men's breasts and backs (<see cref="SignsKit.Sewn"/>).</summary>
            public Vector4 Badge;
            /// <summary>Copies of its materials for a man fading (<see cref="FadeOf"/>), made when first wanted.</summary>
            public Material[] Fading;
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

        /// <summary>
        /// (round 12, perception-based detail) A crowd man drawn far and under this many pixels tall is drawn on a shared far body (<see cref="Man.TinySkin"/>);
        /// at or over it, and every lead, on his own skin as ever. 40 px, the faces' and the hair's line: at the 1600x900 bench's view of the 500-man battle
        /// every far man stands 16 to 40 px tall, so a lower line shares nothing there. <see cref="TinyOn"/> false: none is.
        /// Off now (<c>-hacsTiny PX</c> turns it on under so many pixels, for a timing): the shared body is a bare one in the one mean colour of his clothes, so past fifty metres an army in robes was thin naked men.
        /// Each is drawn in his own clothes' far body, which his group shares.
        /// </summary>
        public const double TinyPx = 40;
        public bool TinyOn = TinyAsked > 0;
        private static readonly double TinyAsked = CloseAsked("-hacsTiny", 0);
        private static readonly double TinyLine = TinyAsked > 0 ? Math.Min(TinyAsked, TinyPx) : TinyPx;

        /// <summary>Whether a man of this kind, so far and so tall on screen, is drawn on the shared far body.</summary>
        public static bool DrawnTiny(bool crowd, bool far, double px) => crowd && far && px < TinyPx;

        /// <summary>Men drawn on a shared far body in the last <see cref="Draw"/>.</summary>
        public int TinyMen { get; private set; }

        /// <summary>Men in view left out of the last <see cref="Draw"/>, their clothes not made yet: a still is whole once it is 0.</summary>
        public int Undressed { get; private set; }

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
            long lap = LoadLap.Now;
            _material = material;
            _armourShader = armour;
            for (int i = 0; i < _identity.Length; i++) _identity[i] = Matrix4x4.identity;
            LoadLap.Add("prepare: bodies renderer", lap);
        }

        /// <summary>Fighter <paramref name="i"/>'s lofted armour as drawn (null: his bare skin), and why a lead drawn in full has none (null where he has it, or is not a lead).</summary>
        public ArmourSkin ArmourOf(int i) => Lofted(i) ? _men[i].Armour : null;
        public string ArmourNote(int i) => Lofted(i) ? _men[i].ArmourNote : null;

        /// <summary>Whether crowd man <paramref name="i"/> was drawn in his dressed crowd body in the last <see cref="Draw"/>.</summary>
        public bool CrowdDressOf(int i) => Lofted(i) && _men[i].Dressed && !_men[i].Draw.Culled;

        /// <summary>The colour fighter <paramref name="i"/>'s bare skin reaches the shader with (_Color: linear, <see cref="LookColor"/>).</summary>
        public Vector4 ColourOf(int i) => Lofted(i) ? _men[i].Colour : Vector4.zero;

        /// <summary>Whether fighter <paramref name="i"/> is drawn lofted (else as G1's figure: a source without bodies).</summary>
        public bool Lofted(int i) => i < _men.Length && _men[i] != null;

        /// <summary>The bone frames fighter <paramref name="i"/> was last posed with (null: not lofted). Read-only: the helmets and scabbards ride on them (slice G4-W2).</summary>
        public BoneFrame[] FramesOf(int i) => Lofted(i) && _men[i].HasPrevious ? _men[i].Frames : null;

        /// <summary>Fighter <paramref name="i"/>'s skin as last posed, for what lies on it (<see cref="SkinAnchor"/>); false: he is not drawn.</summary>
        public bool SkinOf(int i, out SkinPose skin)
        {
            BoneFrame[] frames = Culled(i) ? null : FramesOf(i);
            skin = frames == null ? default : new SkinPose(_men[i].Rest, _men[i].Inverses, frames, PartsOf(i));
            return frames != null;
        }

        /// <summary>Whether fighter <paramref name="i"/> was left out of the last frame (a crowd man off screen, or a robot dog's load: nothing of him drawn as a man).</summary>
        public bool Culled(int i) => i < _culled.Length && _culled[i];

        /// <summary>Whether fighter <paramref name="i"/> was off screen in the last frame (a crowd man culled), whatever he is drawn as.</summary>
        public bool OffScreen(int i) => Lofted(i) && _men[i].Draw.Culled;

        /// <summary>What fighter <paramref name="i"/> is drawn as beyond a man (<see cref="MachineLook"/>): a machine has no skin, a robot dog's load nothing of a man.</summary>
        public MachineKind Machine(int i) => Lofted(i) ? _men[i].Machine : MachineKind.None;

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
        /// <summary>(round 12) Whether man <paramref name="i"/> was drawn on a shared far body in the last <see cref="Draw"/>.</summary>
        public bool DrawsTiny(int i) => Lofted(i) && _men[i].Tiny;

        /// <summary>Fighter <paramref name="i"/>'s lofted skin when he is drawn in full (else null), his bone frames as last posed (JS axes), and his cloth swing: the per-bone offsets the body shader reads (Kit/SWAY-HOOK.md).</summary>
        public LoftMesh LoftOf(int i) => Lofted(i) ? _men[i].Full : null;
        public ClothSwing SwayOf(int i) => Lofted(i) ? _men[i].Sway : null;

        /// <summary>Build the skins of a fight's men (once a fight: lofting, relaxing and weighting a skin is a millisecond or two).</summary>
        public void Build(IFrameSource source) => LoadSteps.Drain(BuildSteps(source));

        /// <summary>The same in steps (LoadSteps): a lead at a time, some of the crowd at a time, and what the workers do waited for between frames.</summary>
        public System.Collections.IEnumerator BuildSteps(IFrameSource source)
        {
            double all = 0;
            long began = LoadLap.Now;
            Release();
            int n = source.FighterCount;
            LoadLap.Men = n;
            KitShelf.Men(source);
            // (BodyForm: a man under a kit modelled on the old body keeps its skin, so the kit sits on him as its modeller saw it; set before any skin is built)
            for (int i = 0; i < n; i++)
            {
                FighterInfo wearer = source.Fighter(i);
                if (wearer?.Body != null) wearer.Body.KitShape = KitShelf.Of(wearer.Dress) is KitSet worn && !worn.OnMended;
            }
            _men = new Man[n];
            _culled = new bool[n];
            _posed = source.CreateBuffer();
            _warm = source.CreateBuffer();
            _lastFrame = -1;
            _close.Clear();
            _closeDrawn.Clear();
            _eyeWas = Vector3.positiveInfinity;
            _frameSeconds = source.FrameSeconds > 0 ? source.FrameSeconds : 1.0 / 60;
            _softSwing = n <= 2;
            _windPlace = null;
            Vertices = 0;
            bool crowded = CrowdLod.Crowded(n);
            int redLead = CrowdLod.LeadOf(source, 0), blueLead = CrowdLod.LeadOf(source, 1);
            var skins = new List<Skin>();
            var men = new List<List<int>>();
            var templates = new Dictionary<int, int>();
            var templateMeshes = new Dictionary<int, LoftMesh>();
            var ownFrames = new BoneFrame[Rig.BoneCount];
            bool standIn = crowded && DressCrowd && _armourShader != null;
            // (slice G4-W1d: the lofted armour's build and fit, nearly all of an armoured lead's cost at open, is made for every lead at once on worker threads while this thread lofts the skins)
            long t = LoadLap.Now;
            Task<FitFinal>[] ahead = BuildArmourAhead(source, crowded, redLead, blueLead);
            Task<LeadMade>[] leads = BuildLeadsAhead(source, crowded, redLead, blueLead, ahead);
            LoadLap.Add("bodies: armour started ahead", t);
            all += Since(began);
            yield return "bodies: armour started";
            t = began = LoadLap.Now;
            var lofting = new CrowdLoft(source, crowded, redLead, blueLead);
            yield return lofting.Work;
            Dictionary<int, (LoftMesh Skin, FarMesh Far)> lofted = lofting.Made();
            t = LoadLap.Add("bodies: crowd lofted and far bodies made (worker threads)", t);
            all += Since(began);
            yield return "bodies: crowd lofted";
            LoadSteps.Mark(0.12f);
            t = began = LoadLap.Now;
            for (int i = 0; i < n; i++)
            {
                FighterInfo info = source.Fighter(i);
                BodyRecord body = info.Body;
                if (body == null) continue;
                // (his look's own skin colour where it has one: a primate's coat, render.js skinHex)
                Color32 skinColour = MachineLook.SkinOf(info);
                var man = new Man
                {
                    Rig = new Rig(body),
                    HeightM = body.HeightM,
                    NeckM = body.Lengths[BodyRecord.NeckToHead],
                    Colour = LookColor.ToLinear(new Vector4(skinColour.r / 255f, skinColour.g / 255f, skinColour.b / 255f, 1f)),
                    Crowd = crowded && i != redLead && i != blueLead,
                    Machine = MachineOf(info),
                };
                int skin;
                t = LoadLap.Add("bodies: rigs", t);
                LeadMade lead = null;
                if (!man.Crowd && leads?[i] != null)
                {
                    all += Since(began);
                    yield return leads[i];
                    lead = leads[i].Result;
                    began = LoadLap.Now;
                    t = LoadLap.Add("bodies: leads waited for (their skin and armour on workers)", t);
                }
                if (!man.Crowd)
                {
                    // The page's default body is the base body (basebody.js) wherever the replay carries its record and the rig is baked.
                    BaseRig[] baseRigs = body.Base != null ? BaseRig.Shared() : null;
                    BaseRig baseRig = baseRigs?[body.Has(BodyRecord.Female) ? 1 : 0];
                    // (a great ape, the look's bodyStyle 'ape': its own furred body, apebody.js, its coat's saddle in its vertex colours)
                    ApeBody.Built ape = ApeOf(info);
                    LoftMesh full = ape != null ? ape.Mesh
                        : lead != null ? lead.Full
                        : baseRigs != null ? BaseBody.Build(body, baseRig)
                        : LoftBody.Build(body, lowDetail: false);
                    man.Inverses = Skinning.Inverses(full.BindFrames);
                    man.Full = man.Rest = full;
                    man.Sway = new ClothSwing(Rig.BoneCount);
                    skin = skins.Count;
                    // (slice G4-W1: the page's lofted armour over the base body, bound to the same bind frames; a man it does not draw yet keeps his bare skin)
                    // (a machine and a robot dog's load wear no lofted armour: render.js :2708 leaves a machine's body mesh empty)
                    man.Armour = baseRig != null && _armourShader != null && ape == null && man.Machine != MachineKind.Robot && man.Machine != MachineKind.Dog ? ArmourFor(info, baseRig, out man.ArmourNote, ahead?[i], lead) : null;
                    if (baseRig != null && _armourShader == null) man.ArmourNote = "no Hacs/Armour shader";
                    if (man.Armour != null)
                    {
                        skins.Add(new Skin { Near = man.Armour.Split.Mesh, Materials = man.Armour.Materials, Badge = BadgeOf(info) });
                        Vertices += man.Armour.Vertices;
                    }
                    else
                    {
                        // (v13: his face colour carried down his bare neck, faded out over two thirds of it: NeckTint; D61: a tint over the skin, made linear multiples)
                        var skinBase = new Color(Math.Max(8, (int)skinColour.r) / 255f, Math.Max(8, (int)skinColour.g) / 255f, Math.Max(8, (int)skinColour.b) / 255f);
                        float[] neckTint = ape == null && info.FaceColor != 0
                            ? NeckTint.Tint(NeckTint.Fade(full.Positions, NeckPoints(body, baseRig, out D3 bareHead), bareHead, body.Lengths[BodyRecord.HeadRadius], null), skinColour, info.FaceColor)
                            : null;
                        skins.Add(new Skin { Near = ape != null ? BodyMeshes.Of(full, info.Name + " (ape)", LookColor.Multiples(ape.Tint, skinBase)) : neckTint != null ? BodyMeshes.Of(full, info.Name, LookColor.Multiples(neckTint, skinBase)) : BodyMeshes.Of(full, info.Name) });
                        Vertices += full.Vertices;
                    }
                    men.Add(new List<int>());
                    t = LoadLap.Add("bodies: leads (skin, armour, neck)", t);
                }
                else
                {
                    int template = info.Template >= 0 && info.Template < n && source.Fighter(info.Template).Body != null ? info.Template : i;
                    if (!templates.TryGetValue(template, out skin))
                    {
                        FighterInfo of = source.Fighter(template);
                        (LoftMesh crowdSkin, FarMesh far) = lofted[template];
                        skin = skins.Count;
                        templates.Add(template, skin);
                        templateMeshes.Add(template, crowdSkin);
                        bool painted = standIn && MachineOf(of) == MachineKind.None && ApeOf(of) == null;
                        skins.Add(painted
                            ? new Skin
                            {
                                Near = BodyMeshes.WithArmourStreams(BodyMeshes.Of(crowdSkin, of.Name + " (crowd)", StandInTint(crowdSkin.SkinIndex, crowdSkin.Vertices, of))),
                                Far = BodyMeshes.WithArmourStreams(BodyMeshes.Of(far, of.Name + " (far)", StandInTint(far.SkinIndex, far.Vertices, of))),
                                StandIn = true,
                            }
                            : new Skin { Near = BodyMeshes.Of(crowdSkin, of.Name + " (crowd)"), Far = BodyMeshes.Of(far, of.Name + " (far)") });
                        t = LoadLap.Add("bodies: crowd meshes", t);
                        men.Add(new List<int>());
                        Vertices += crowdSkin.Vertices + far.Vertices;
                    }
                    LoftMesh shared = man.Rest = templateMeshes[template];
                    man.Rig.BoneFrames(Rig.BindPoints(body), ownFrames);
                    man.Inverses = Skinning.StretchedInverses(shared.BindFrames, ownFrames, body.Lengths[BodyRecord.HeadRadius] / source.Fighter(template).Body.Lengths[BodyRecord.HeadRadius]);
                    t = LoadLap.Add("bodies: crowd bones", t);
                }
                men[skin].Add(i);
                _men[i] = man;
                if (!man.Crowd || Since(began) > 20)
                {
                    LoadLap.Add("bodies: rigs", t);
                    all += Since(began);
                    yield return man.Crowd ? "bodies: some of the crowd" : "bodies: a lead";
                    t = began = LoadLap.Now;
                }
            }
            _skins = new Skin[skins.Count];
            for (int s = 0; s < skins.Count; s++)
            {
                skins[s].Men = men[s].ToArray();
                _skins[s] = skins[s];
            }
            t = LoadLap.Add("bodies: rigs", t);
            ShareTinySkins(source, templates, templateMeshes, lofted);
            LoadLap.Add("bodies: shared far bodies", t);
            all += Since(began);
            yield return "bodies: shared far bodies";
            LoadSteps.Mark(0.2f);
            t = LoadLap.Now;
            yield return DressSteps(source);
            LoadLap.Add("bodies: crowd dress groups", t);
            all += Since(t);
            began = LoadLap.Now;
            if (_skins.Length == 0) { LoadLap.AddMs("bodies", all); yield break; }
            int bones = PlanBones(source);
            _boneRows = new float[bones * 12];
            // (No graphics device, -nographics: the men are posed and chosen as ever, and nothing is sent to be drawn.)
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { LoadLap.AddMs("bodies", all + Since(began)); yield break; }
            _bones = new ComputeBuffer(bones * 3, 16);
            _bones.SetData(_boneRows);
            _block.Clear();
            _block.SetBuffer(BonesId, _bones);
            ClothForget();
            LoadLap.AddMs("bodies", all + Since(began));
            yield return "bodies: their bones' store";
        }

        private static double Since(long lap) => (LoadLap.Now - lap) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        /// <summary>A lead's lofted armour from his records (<see cref="ArmourSkins"/>), or null and why: the pipeline does not draw him yet (NotSupported), or no tables.</summary>
        /// <summary>
        /// (the load split) Each crowd template's low skin and far body, made on worker threads (a custom battle's 500 men are 500 templates: 2.3 s on one
        /// thread). The same pure builds as before, so the same meshes; the meshes themselves are made on this thread after.
        /// </summary>
        private sealed class CrowdLoft
        {
            /// <summary>The workers' part, begun at once.</summary>
            public readonly Task Work = Task.CompletedTask;
            private readonly List<int> _templates = new List<int>();
            private readonly LoftMesh[] _skins = Array.Empty<LoftMesh>();
            private readonly FarMesh[] _fars = Array.Empty<FarMesh>();

            public Dictionary<int, (LoftMesh Skin, FarMesh Far)> Made()
            {
                var made = new Dictionary<int, (LoftMesh, FarMesh)>();
                for (int k = 0; k < _templates.Count; k++) made.Add(_templates[k], (_skins[k], _fars[k]));
                return made;
            }

            public CrowdLoft(IFrameSource source, bool crowded, int redLead, int blueLead)
            {
            int n = source.FighterCount;
            if (!crowded) return;
            List<int> templates = _templates;
            var bodies = new List<BodyRecord>();
            var colours = new List<float[]>();
            var seen = new HashSet<int>();
            for (int i = 0; i < n; i++)
            {
                if (i == redLead || i == blueLead || source.Fighter(i).Body == null) continue;
                FighterInfo info = source.Fighter(i);
                int template = info.Template >= 0 && info.Template < n && source.Fighter(info.Template).Body != null ? info.Template : i;
                if (!seen.Add(template)) continue;
                FighterInfo of = source.Fighter(template);
                Color32 ofSkin = MachineLook.SkinOf(of);
                templates.Add(template);
                bodies.Add(of.Body);
                colours.Add(new[] { (float)(ofSkin.r / 255.0), (float)(ofSkin.g / 255.0), (float)(ofSkin.b / 255.0) });
            }
            LoftMesh[] skins = _skins = new LoftMesh[templates.Count];
            FarMesh[] fars = _fars = new FarMesh[templates.Count];
            Work = Task.Run(() => Parallel.For(0, templates.Count, k =>
            {
                skins[k] = LoftBody.Build(bodies[k], lowDetail: true);
                fars[k] = FarBody.Build(skins[k], colours[k]);
            }));
            }
        }

        /// <summary>(round 12) Each crowd man's shared far body for when he is small: the first template of his sex, his bones stretched to it.</summary>
        private void ShareTinySkins(IFrameSource source, Dictionary<int, int> templates, Dictionary<int, LoftMesh> templateMeshes, Dictionary<int, (LoftMesh Skin, FarMesh Far)> lofted)
        {
            // (the far body's vertices are white, Hacs/Skinned taking the man's own colour from his instance: its shape alone is shared, a man's sex's)
            var proxies = new Dictionary<bool, int>();
            var tiny = new List<int>[_skins.Length];
            var ownFrames = new BoneFrame[Rig.BoneCount];
            foreach (KeyValuePair<int, int> pair in templates)
            {
                FighterInfo of = source.Fighter(pair.Key);
                bool key = of.Body.Has(BodyRecord.Female);
                if (!proxies.ContainsKey(key) || pair.Key < ProxyTemplate(proxies[key], templates)) proxies[key] = pair.Value;
            }
            for (int i = 0; i < _men.Length; i++)
            {
                Man man = _men[i];
                if (man == null || !man.Crowd || man.Machine != MachineKind.None) continue;
                FighterInfo info = source.Fighter(i);
                if (!proxies.TryGetValue(info.Body.Has(BodyRecord.Female), out int proxy) || _skins[proxy].Far == null) continue;
                int template = ProxyTemplate(proxy, templates);
                man.Rig.BoneFrames(Rig.BindPoints(info.Body), ownFrames);
                man.TinyInverses = Skinning.StretchedInverses(templateMeshes[template].BindFrames, ownFrames,
                    info.Body.Lengths[BodyRecord.HeadRadius] / source.Fighter(template).Body.Lengths[BodyRecord.HeadRadius]);
                man.TinySkin = proxy;
                (tiny[proxy] ??= new List<int>()).Add(i);
            }
            for (int s = 0; s < _skins.Length; s++)
            {
                if (tiny[s] == null) continue;
                _skins[s].TinyMen = tiny[s].ToArray();
                // (mac/crowdlooks: a painted far body is its own man's colours; the tiny men it carries are drawn on it unpainted, each in his own colour)
                if (_skins[s].StandIn) _skins[s].Tiny = BodyMeshes.Of(lofted[ProxyTemplate(s, templates)].Far, "tiny body");
            }
        }

        private static int ProxyTemplate(int skin, Dictionary<int, int> templates)
        {
            int best = int.MaxValue;
            foreach (KeyValuePair<int, int> pair in templates) if (pair.Value == skin && pair.Key < best) best = pair.Key;
            return best;
        }

        /// <summary>A lead's skin, and his armour painted, made on a worker (<see cref="BuildLeadsAhead"/>).</summary>
        private sealed class LeadMade
        {
            public LoftMesh Full;
            public ArmourPaint Paint;
            public float[] Occlusion;
            /// <summary>What is not drawn of him, said as it would be here.</summary>
            public NotSupportedException Not;
        }

        /// <summary>
        /// Each lead's skin lofted and his armour painted on workers, over the armour <paramref name="ahead"/> builds there: what of him reads the Sim's tables (the paint's plan, his skin's
        /// colour) is read here first. The same arrays as this thread would make. Null, and null for a man: made here, as ever.
        /// </summary>
        private Task<LeadMade>[] BuildLeadsAhead(IFrameSource source, bool crowded, int redLead, int blueLead, Task<FitFinal>[] ahead)
        {
            if (ahead == null) return null;
            BaseRig[] rigs = BaseRig.Shared();
            var leads = new Task<LeadMade>[ahead.Length];
            for (int i = 0; i < ahead.Length; i++)
            {
                if (ahead[i] == null) continue;
                FighterInfo info = source.Fighter(i);
                BodyRecord body = info.Body;
                MachineKind machine = MachineOf(info);
                if (machine == MachineKind.Robot || machine == MachineKind.Dog || ApeOf(info) != null) continue;
                BaseRig rig = rigs[body.Has(BodyRecord.Female) ? 1 : 0];
                Color32 skin = MachineLook.SkinOf(info);
                ArmourSkins.PaintPlan plan;
                try { plan = ArmourSkins.Plan(info.Dress, ArmourPipeline.DressOf(info.Dress), HexOf(skin), HexOf(info.CornerColour)); }
                catch (NotSupportedException) { continue; }
                if (plan == null) continue;
                uint faceColor = info.FaceColor;
                Task<FitFinal> built = ahead[i];
                _ = FaceData.Shared();
                leads[i] = Task.Run(() =>
                {
                    var made = new LeadMade { Full = BaseBody.Build(body, rig) };
                    try
                    {
                        FitFinal final;
                        try { final = built.Result; }
                        catch (AggregateException e) when (e.InnerException is NotSupportedException) { throw e.InnerException; }
                        made.Paint = ArmourSkins.Paint(body, rig, plan, final);
                        TintNeck(made.Paint, body, rig, skin, faceColor);
                        made.Occlusion = ArmourSkins.OcclusionOf(made.Paint);
                    }
                    catch (NotSupportedException e) { made.Not = e; }
                    return made;
                });
            }
            return leads;
        }

        /// <summary>(v13: his face colour carried down the bare skin of his neck, faded out at the collar: NeckTint)</summary>
        private static void TintNeck(ArmourPaint paint, BodyRecord body, BaseRig rig, Color32 skin, uint faceColor)
        {
            if (faceColor == 0) return;
            D3 neck = NeckPoints(body, rig, out D3 head);
            float[] fade = NeckTint.Fade(paint.Final.Positions, neck, head, body.Lengths[BodyRecord.HeadRadius], paint.SkinMask);
            NeckTint.Paint(paint.Colors, fade, paint.SkinMask, skin, faceColor);
        }

        private ArmourSkin ArmourFor(FighterInfo info, BaseRig rig, out string note, Task<FitFinal> ahead = null, LeadMade lead = null)
        {
            note = null;
            try
            {
                if (lead?.Not != null) throw lead.Not;
                if (lead != null) return ArmourSkins.Make(lead.Paint, _armourShader, info.Name + " (armour)", lead.Occlusion);
                // (a build that threw NotSupported on its thread is that exception here, as if it had been made here)
                FitFinal built = null;
                if (ahead != null)
                {
                    try { built = ahead.Result; }
                    catch (AggregateException e) when (e.InnerException is NotSupportedException) { throw e.InnerException; }
                }
                ArmourPaint paint = ArmourSkins.Paint(info.Body, info.Dress, rig, HexOf(MachineLook.SkinOf(info)), HexOf(info.CornerColour), built);
                if (paint == null)
                {
                    note = "the Sim's tables are not loaded: " + DressTables.Error;
                    return null;
                }
                TintNeck(paint, info.Body, rig, MachineLook.SkinOf(info), info.FaceColor);
                return ArmourSkins.Make(paint, _armourShader, info.Name + " (armour)");
            }
            catch (NotSupportedException e)
            {
                note = e.Message;
                return null;
            }
        }

        /// <summary>His neck's and head's points in the bind pose his skin (and armour) is built in: the base body's where he has one, else the rig's.</summary>
        public static D3 NeckPoints(BodyRecord body, BaseRig rig, out D3 head)
        {
            D3[] points = Rig.BindPoints(body);
            if (rig != null && body.Base != null) points = BaseBody.BindJointsOf(rig, points, body.HeightM, body.Base.Apart, body.Base.WristToFist).Bind;
            head = points[P.Head];
            return points[P.Neck];
        }

        /// <summary>Whether <see cref="Build"/> makes the men's armour on worker threads (the same arrays, a test compares; false: on this thread, as before).</summary>
        public static bool ParallelArmour = true;

        /// <summary>
        /// Starts <see cref="ArmourPipeline.Build"/> for each lead the armour is drawn on (the men <see cref="Build"/> asks it of), on the thread pool. The build reads only the man's
        /// record, his dress (made here: that reads and fills the Sim's memo tables, which are not for two threads) and the shared base rig and tables, and writes only its own arrays;
        /// the pipeline's lazily made statics are made first, here. Null: nothing started (no shader, the switch off, or one core).
        /// </summary>
        private Task<FitFinal>[] BuildArmourAhead(IFrameSource source, bool crowded, int redLead, int blueLead)
        {
            if (_armourShader == null || !ParallelArmour || SystemInfo.processorCount < 2) return null;
            BaseRig[] rigs = BaseRig.Shared();
            if (rigs == null) return null;
            int n = source.FighterCount;
            Task<FitFinal>[] tasks = null;
            for (int i = 0; i < n; i++)
            {
                FighterInfo info = source.Fighter(i);
                BodyRecord body = info.Body;
                if (body?.Base == null || info.Dress == null || (crowded && i != redLead && i != blueLead)) continue;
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

        /// <summary>
        /// A great ape's body (<see cref="ApeBody"/>) for a man whose look's <c>bodyStyle</c> is 'ape' (body.js PRESETS.gorilla), coloured as apebody.js
        /// coatTint does: the coat his look's <c>skinColor</c> (else his armour's cloth), the saddle his armour's colour; null for any other man.
        /// </summary>
        public static ApeBody.Built ApeOf(FighterInfo info)
        {
            DressValue look = info?.Dress?.Raw("look");
            if (info?.Body == null || look == null || !look.IsObject || look.Get("bodyStyle").AsString() != "ape") return null;
            DressValue armor;
            try { armor = MachineLook.Of(info).Armor; }
            catch (Exception) { armor = DressValue.Null; }
            int coat = MachineLook.Hex(look.Get("skinColor"), MachineLook.Hex(armor.IsObject ? armor.Get("cloth") : DressValue.Null, 0x232226));
            int saddle = MachineLook.Hex(armor.IsObject ? armor.Get("color") : DressValue.Null, coat);
            return ApeBody.Build(info.Body, coat, saddle);
        }

        /// <summary>What a man is drawn as (a machine, a robot dog's load), or none where his look cannot be read.</summary>
        private static MachineKind MachineOf(FighterInfo info)
        {
            try { return MachineLook.Of(info).Kind; }
            catch (Exception) { return MachineKind.None; }
        }

        /// <summary>Fighter <paramref name="i"/>'s skinning rows as last posed (17 bones × 3 rows × 4, Unity axes): for tests.</summary>
        public void BoneRows(int i, float[] into) => Array.Copy(_boneRows, _men[i].Block * 12, into, 0, RowsPerMan * 4);

        /// <summary>Pose the men due this frame from <paramref name="frame"/> (the blended frame), choose how each is drawn, and draw the skins.</summary>
        public void Draw(IFrameSource source, FrameBuffer frame, Camera camera)
        {
            Instances = 0;
            Calls = 0;
            PosedMen = 0;
            TinyMen = 0;
            Undressed = 0;
            if (_posed == null) return;
            _floor = source.Floor;
            _viewFrame++;
            if (_lastFrame < 0 || frame.Frame < _lastFrame || frame.Frame - _lastFrame > SeekFrames) Warm(source, frame.Frame);
            _lastFrame = frame.Frame;
            ClothWind.Update(ref _windBase, ref _windPlace, source.Arena.Place ?? "", WeatherWind.None, frame.Frame * _frameSeconds);
            // (the wind every armour's cloth takes: clothwind.js's shared uniforms, its way's z mirrored)
            Shader.SetGlobalFloat(WindTimeId, (float)ClothWind.Time);
            Shader.SetGlobalFloat(WindStrengthId, (float)ClothWind.Strength);
            Shader.SetGlobalVector(WindWayId, new Vector4((float)ClothWind.WayX, -(float)ClothWind.WayZ, 0f, 0f));
            GeometryUtility.CalculateFrustumPlanes(camera, _planes);
            double scale = CrowdLod.ScreenScale(camera.pixelHeight, camera.fieldOfView);
            Vector3 eye = camera.transform.position;
            CutsRead(source);
            DressFrameBegin();
            CloseFrameBegin(source, frame, eye, scale);
            KitFrameBegin(frame, eye, scale);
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
                if (man.Crowd) CrowdLod.ChooseDraw(ref man.Draw, distance, fallen, safe: false, inView: InView(pelvis, (float)CrowdLod.CullRadius), inShadow: true, reach: CrowdLod.FarReach(scale));
                _culled[i] = man.Draw.Culled;
                if (man.Draw.Culled)
                {
                    man.Stale = true;
                    man.Dressed = false;
                    man.CloseShare = 0;
                    continue;
                }
                if (man.Crowd) CloseStep(man, i);
                double px = CrowdLod.ScreenPx(scale, man.HeightM, distance);
                man.Tiny = TinyOn && man.TinySkin >= 0 && DrawnTiny(man.Crowd, man.Draw.Far, px * (TinyPx / TinyLine));
                if (man.Tiny) TinyMen++;
                // (mac/crowdlooks: a crowd man whose group's dress is made is drawn in it, near or far; one not yet made asks for it, the nearest first)
                man.Dressed = !man.Tiny && DressReady(man, distance);
                // (nobody is seen undressed: a man whose clothes are on their way is not drawn, he, his horse and his arms, till they are there)
                if (man.Crowd && !man.Tiny && !man.Dressed && man.DressGroup >= 0 && !_groups[man.DressGroup].Failed)
                {
                    _culled[i] = true;
                    man.Stale = true;
                    man.CloseShare = 0;
                    Undressed++;
                    continue;
                }
                if (man.Kit != null) KitLevel(man, i, i == _played || i == _lockedOn ? CloseMen.Always : px);
                // (a man crossing the tiny line, or into his dress, is posed at once, his bones for the skin he is drawn on now)
                if (BudgetOn && With(man) == man.PosedWith && !(man.Kit != null && man.Kit.Due) && !CrowdLod.PoseNow(Budget, px, fallen, man.Stale, safe: false, _viewFrame, i)) continue;
                man.Stale = false;
                _posed.CopyFighter(frame, i);
                Pose(man, frame, i);
                PoseMore(man, frame, source, i);
                CutBlocks(man, i);
                Sway(man, DrawnAt(frame));
                PosedMen++;
            }
            // (a robot dog's load is posed, for what the dog carries along its arm and gun, but nothing of him is drawn as a man)
            for (int i = 0; i < _men.Length; i++) if (_men[i] != null && _men[i].Machine == MachineKind.Dog) _culled[i] = true;
            // (a story's camera inside the man played: he is posed, and nothing of him is drawn but his shadow)
            _shadowOf = FollowCam.WithinHim ? _played : -1;
            if (_shadowOf >= 0 && (_men[_shadowOf] == null || _culled[_shadowOf])) _shadowOf = -1;
            if (_shadowOf >= 0) _culled[_shadowOf] = true;
            if (_bones != null) _bones.SetData(_boneRows);
            ClothFrame(source, frame, eye);
            PumpCrowdDress();
            DrawSkins();
            DrawClose();
            DrawKits(eye);
            DrawParted(eye);
        }

        private void DrawSkins()
        {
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

        /// <summary>The floor the drawn men stand on (IFrameSource.Floor): their feet roll on it.</summary>
        private Func<double, double, double, double> _floor;

        /// <summary>How much longer than his own neck the drawn one may be.</summary>
        private const double NeckStretch = 1.04;

        /// <summary>A man's bones from fighter <paramref name="i"/>'s particles of <paramref name="frame"/> (Unity axes, back to the simulation's), carried on from his last.</summary>
        private void Bones(Man man, FrameBuffer frame, int i)
        {
            float[] particles = frame.Particles;
            int at = i * FrameBuffer.ParticleFloats;
            for (int p = 0; p < P.Count; p++) _points[p] = new D3(particles[at + p * 3], particles[at + p * 3 + 1], SimDrawn.Z(particles[at + p * 3 + 2]));
            // (a man whom the sim keeps only as a pose may have his head stand off from his neck: drawn on it)
            D3 crown = D3.Sub(_points[P.Head], _points[P.Neck]);
            double off = D3.Length(crown), most = man.NeckM * NeckStretch;
            if (off > most && most > 0) _points[P.Head] = D3.Add(_points[P.Neck], D3.Scale(crown, most / off));
            if (!TrunkBones(man, frame, i)) man.Rig.BoneFrames(_points, man.Frames, FrameFlags.State(frame.Flags[i]) == FrameFlags.Up && !FrameFlags.Mounted(frame.Flags[i]) ? _floor : null);
            Rig.CoherentFrames(man.Frames, man.HasPrevious ? man.Previous : null);
            Array.Copy(man.Frames, man.Previous, Rig.BoneCount);
            man.HasPrevious = true;
            CutBones(man, frame, i);
        }

        /// <summary>The man's cloth springs moved on to <paramref name="now"/> (s of the fight; clothsway.js ClothSwing.update: none while the moment is the same).</summary>
        private void Sway(Man man, double now)
        {
            if (man.Sway == null) return;
            double dt = DrawnClock.Since(ref man.SwayAt, now);
            man.Sway.SoftWanted = _softSwing ? 1 : 0;
            man.Sway.Update(man.Frames, dt);
            if (man.Armour == null) return;
            float[] swing = man.Sway.Swing, hem = man.Sway.Hem;
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                man.SwingRows[bone] = new Vector4(swing[bone * 3], swing[bone * 3 + 1], SimDrawn.Z(swing[bone * 3 + 2]), 0f);
                man.HemRows[bone] = new Vector4(hem[bone * 3], hem[bone * 3 + 1], SimDrawn.Z(hem[bone * 3 + 2]), 0f);
            }
            if (man.Armour.Paint.Final.Skirt?.Legs != true) return;
            // (a wide leg's cloth swings as its leg's does)
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                int slot = LegCloth.SlotOf(bone);
                if (slot < 0) continue;
                man.SwingRows[slot] = man.SwingRows[bone];
                man.HemRows[slot] = man.HemRows[bone];
            }
        }

        /// <summary>Pose a man: his bones, and their skinning matrices (three.js's, float32) into the bone buffer as three rows each, in Unity's axes (S M S, S the z mirror).</summary>
        private void Pose(Man man, FrameBuffer frame, int i)
        {
            Bones(man, frame, i);
            man.PosedWith = With(man);
            Skinning.BoneMatrices(man.Frames, man.Tiny ? man.TinyInverses : man.Dressed ? man.DressInverses : man.Inverses, _matrices, 0, _scratch);
            float[] rows = _boneRows;
            int to = man.Block * 12;
            for (int bone = 0; bone < Rig.BoneCount; bone++)
            {
                int m = bone * Skinning.Floats;
                for (int r = 0; r < 3; r++)
                {
                    // row r of S M S: element (r, c) times s_r s_c, s = (1, 1, SimSpace.Side, 1)
                    float sr = r == 2 ? Hacs.Sim.SimSpace.Side : 1f;
                    rows[to++] = _matrices[m + r] * sr;
                    rows[to++] = _matrices[m + 4 + r] * sr;
                    rows[to++] = SimDrawn.Z(_matrices[m + 8 + r]) * sr;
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
                _men[i].SwayAt = double.NaN;
                LayAgain(_men[i]);
            }
            for (int k = Math.Max(0, frame - WarmFrames); k < frame; k++)
            {
                source.ReadFrame(k, _warm);
                for (int i = 0; i < _men.Length; i++)
                    if (_men[i] != null)
                    {
                        Bones(_men[i], _warm, i);
                        Sway(_men[i], k * _frameSeconds);
                    }
            }
        }

        private bool InView(Vector3 centre, float radius)
        {
            for (int p = 0; p < 6; p++) if (_planes[p].GetDistanceToPoint(centre) < -radius) return false;
            return true;
        }

        // (the man played while a story's camera is inside him: his shadow alone; -1: nobody)
        private int _shadowOf = -1;
        private bool _shadowOnly;

        private void DrawSkin(Skin skin, Mesh mesh, bool far, bool shadow)
        {
            _count = 0;
            int[] men = skin.Men;
            if (_shadowOf >= 0 && shadow && Array.IndexOf(men, _shadowOf) >= 0)
            {
                Man own = _men[_shadowOf];
                if (own.Draw.Far == far && own.Draw.Shadow && own.Machine != MachineKind.Robot && !own.Tiny && own.Dressed == skin.Dress)
                {
                    _bases[0] = own.Block;
                    _colours[0] = Vector4.one;
                    _count = 1;
                    _shadowOnly = true;
                    Flush(skin, mesh, shadow);
                    _shadowOnly = false;
                }
            }
            for (int k = 0; k < men.Length; k++)
            {
                int i = men[k];
                Man man = _men[i];
                if (_culled[i] || man.Draw.Far != far || man.Draw.Shadow != shadow || man.Machine == MachineKind.Robot || man.Tiny || man.Dressed != skin.Dress || man.Dressed && man.CloseShare > 0) continue;
                if (_count == InstanceBatch.MaxPerCall) Flush(skin, mesh, shadow);
                _bases[_count] = man.Block;
                // (the armour's paint is in its vertex colours, the skin's too; a dressed crowd's far body likewise)
                _colours[_count] = skin.Materials != null || skin.StandIn ? Vector4.one : man.Colour;
                _count++;
            }
            // (mac/crowdlooks: the men first, then the tiny men, who may be drawn on a mesh and material of their own)
            Flush(skin, mesh, shadow);
            if (far && skin.Tiny != null) mesh = skin.Tiny;
            // (round 12: the tiny men this skin's far body carries, their own skin's and others')
            int[] tiny = far ? skin.TinyMen : Array.Empty<int>();
            for (int k = 0; k < tiny.Length; k++)
            {
                int i = tiny[k];
                Man man = _men[i];
                if (_culled[i] || !man.Tiny || man.Draw.Shadow != shadow) continue;
                if (_count == InstanceBatch.MaxPerCall) Flush(skin, mesh, shadow, tiny: true);
                _bases[_count] = man.Block;
                // (the armour's paint is in its vertex colours, the skin's too; mac/crowdlooks: a tiny crowd man takes his clothes' colour)
                _colours[_count] = skin.Materials != null ? Vector4.one : man.HasTinyColour ? man.TinyColour : man.Colour;
                _count++;
            }
            Flush(skin, mesh, shadow, tiny: true);
        }

        private static Vector4 BadgeOf(FighterInfo info) =>
            KitShelf.Of(info.Dress) != null || SignsKit.OnBoard(MachineLook.Of(info).Armor) ? Vector4.zero : SignsKit.Sewn(info.Dress, info.Body.HeightM);

        private void Flush(Skin skin, Mesh mesh, bool shadow, bool tiny = false)
        {
            if (_count == 0) return;
            if (_bones != null)
            {
                if (DrawTap.Sink != null)
                {
                    // (mac/figure-export: the men of this call, each with the submeshes drawn for him: the armour's parts, else the one body)
                    bool parts = !skin.StandIn && skin.Materials != null && (!skin.Dress || mesh == skin.Near);
                    for (int k = 0; k < _count; k++)
                        for (int s = 0; s < (parts ? skin.Materials.Length : 1); s++)
                            DrawTap.Sink.Skinned(mesh, s, _boneRows, (int)_bases[k], (parts ? "armour:" + skin.Materials[s].name : skin.Dress ? "dress" : "body") + (tiny ? ":tiny" : ""));
                }
                _block.SetFloatArray(BoneBaseId, _bases);
                _block.SetVectorArray(ColourId, _colours);
                _block.SetVector(BadgeId, tiny ? Vector4.zero : skin.Badge);
                ClothNone(_block);
                ShadowCastingMode shadows = _shadowOnly ? ShadowCastingMode.ShadowsOnly : shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (skin.StandIn && !tiny)
                {
                    // (mac/crowdlooks) a crowd template's painted stand-in, in the dress's far material (its colours the vertices'), no swing
                    Still();
                    if (DrawParts.Bodies) Graphics.DrawMeshInstanced(mesh, 0, DressFarMaterial(), _identity, _count, _block, shadows, true);
                }
                else if (skin.Dress)
                {
                    // (mac/crowdlooks) a crowd's dress, many men on one skin: no swing of its own (crowdview.js: none on a crowd's body); near, a call a
                    // part; far, its simplified body in one call of the armour's cloth material, its paint in its vertex colours (Hacs/Skinned's
                    // showcase form draws only the instance's colour)
                    Still();
                    if (mesh != skin.Near) { if (DrawParts.Bodies) Graphics.DrawMeshInstanced(mesh, 0, DressFarMaterial(), _identity, _count, _block, shadows, true); }
                    else for (int s = 0; s < skin.Materials.Length && DrawParts.Armour; s++) Graphics.DrawMeshInstanced(mesh, s, skin.Materials[s], _identity, _count, _block, shadows, true);
                }
                else if (skin.Materials == null) { if (DrawParts.Bodies) Graphics.DrawMeshInstanced(mesh, 0, _material, _identity, _count, _block, shadows, true); }
                else
                {
                    // an armoured lead (his skin is his alone): his swing, and a call a part
                    Man man = _men[skin.Men[0]];
                    _block.SetVectorArray(SwingId, man.SwingRows);
                    _block.SetVectorArray(HemId, man.HemRows);
                    _block.SetFloat(ClockId, (float)man.Sway.Clock);
                    _block.SetFloat(SoftId, (float)man.Sway.Soft);
                    _block.SetFloat(WetId, (float)man.Sway.Wet);
                    ClothBind(_block, skin.Men[0], kit: false);
                    for (int s = 0; s < skin.Materials.Length && DrawParts.Armour; s++) Graphics.DrawMeshInstanced(mesh, s, skin.Materials[s], _identity, _count, _block, shadows, true);
                }
            }
            Instances += _count;
            Calls += skin.Materials != null && mesh == skin.Near ? skin.Materials.Length : 1;
            _count = 0;
        }

        private void Release()
        {
            foreach (Skin skin in _skins)
            {
                Destroy(skin.Near);
                Destroy(skin.Far);
                Destroy(skin.Tiny);
                if (skin.Materials != null) foreach (Material material in skin.Materials) Destroy(material);
                if (skin.Fading != null) foreach (Material material in skin.Fading) Destroy(material);
            }
            _skins = Array.Empty<Skin>();
            ReleaseCrowdDress();
            ClothRelease();
            CutsRelease();
            _bones?.Release();
            _bones = null;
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
