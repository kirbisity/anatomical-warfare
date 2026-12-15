using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// (mac/crowdlooks) The crowd dressed. A battle's crowd men were drawn on G2's stand-in, the bare low-detail loft (RENDER-PORT.md "Crowd men":
    /// "the stand-in until the crowd is dressed (G9)"): a pale mannequin with no clothes at any distance, whatever the sim's detail. Here each crowd
    /// man is drawn in his look's clothes, as the page bakes a crowd template's (render.js bakeCrowdTemplate: the crowd's base body with its clothes):
    /// <list type="bullet">
    /// <item>The crowd men are grouped by what they wear (<see cref="DressKey"/>: sex, side, faction, the outfit without its colours, the body flags the
    /// armour reads). A group's dress is the lofted armour (<see cref="ArmourPipeline"/>, <see cref="ArmourSkins"/>) built once, on the crowd's base body
    /// (<see cref="BaseRig.SharedCrowd"/>, his HRPL CROWD record: <see cref="BodyRecord.CrowdBase"/>) of the group's first man who has one; every man of
    /// the group is drawn on it, its bones stretched to his (<see cref="Skinning.StretchedInverses"/>, as a crowd template is shared), in its colours.</item>
    /// <item>Its far body is the dressed body simplified (<see cref="FarBody.BuildPainted"/>), so past the near distance he is still in his clothes; a
    /// tiny man's shared body takes the dress's mean colour.</item>
    /// <item>The builds run on worker threads (at most <see cref="DressWorkers"/> at once), the group with a man nearest the camera first; the paint and the
    /// meshes are made on the main thread, at most one group a frame. A man waits on the stand-in until his group's dress is made.</item>
    /// </list>
    /// The detail tier the sim gives a man (U-WATCH-LOD: full, coarse, proxy) is not read: it is the AI's and the physics' cost, never what he wears.
    /// </summary>
    public sealed partial class BodyRenderer
    {
        /// <summary>The switch (on; <c>-hacsCrowdBare</c> on the command line: off, the stand-in as before, for an A/B).</summary>
        public static bool DressCrowd = Array.IndexOf(Environment.GetCommandLineArgs(), "-hacsCrowdBare") < 0;
        /// <summary>Dress builds at once on worker threads (a build is a second or two of one core's: the fit, as a lead's armour).</summary>
        public static int DressWorkers = Math.Max(1, Math.Min(3, SystemInfo.processorCount / 2 - 1));

        private static readonly Vector4[] NoSwing = new Vector4[Rig.BoneCount];

        private sealed class DressGroup
        {
            public string Key;
            public int Template = -1;
            public BodyRecord Body;
            public FighterInfo Info;
            public ArmourDress Dress;
            public BaseRig Rig;
            public BoneFrame[] BindFrames;
            public readonly List<int> Men = new List<int>();
            public ArmourSkins.PaintPlan Plan;
            public Task<Made> Task;
            public int Skin = -1;
            public bool Failed;
            public string Note;
            public double Want = double.PositiveInfinity;
            public double BuildMs, MakeMs;
            public int Vertices;
        }

        /// <summary>What a worker makes of a group: the paint, its occlusion and its far body (plain arrays; the Unity meshes are the main thread's).</summary>
        private sealed class Made
        {
            public ArmourPaint Paint;
            public SplitMeshes.SplitData Split;
            public FarMesh Far;
            public Vector4 Mean;
        }

        private readonly List<DressGroup> _groups = new List<DressGroup>();
        private int _dressRunning;

        /// <summary>A line of what the crowd's dress did: groups, made, failed, waiting, vertices and times.</summary>
        public string CrowdDressSummary()
        {
            int made = 0, failed = 0, waiting = 0, men = 0, vertices = 0;
            double build = 0, make = 0, worstMake = 0;
            // (BuildMs: the worker's whole job, the fit, paint, occlusion and far body; MakeMs: the main thread's meshes and materials)
            foreach (DressGroup g in _groups)
            {
                men += g.Men.Count;
                if (g.Skin >= 0) { made++; vertices += g.Vertices; build += g.BuildMs; make += g.MakeMs; worstMake = Math.Max(worstMake, g.MakeMs); }
                else if (g.Failed) failed++;
                else waiting++;
            }
            var o = new StringBuilder();
            o.AppendFormat(CultureInfo.InvariantCulture, "crowd dress: {0} groups for {1} crowd men, {2} made ({3} vertices), {4} failed, {5} waiting; build {6:F0} ms a group on a worker ({9} at once), meshes {7:F1} ms a group on the main thread (worst {8:F1})",
                _groups.Count, men, made, vertices, failed, waiting, made > 0 ? build / made : 0, made > 0 ? make / made : 0, worstMake, DressWorkers);
            foreach (DressGroup g in _groups) if (g.Failed) o.Append("; failed ").Append(g.Key).Append(": ").Append(g.Note);
            return o.ToString();
        }

        /// <summary>What a man wears, as one key: men of one key are drawn in one dress (their colours: the first's).</summary>
        public static string DressKey(FighterInfo info)
        {
            DressInputs d = info.Dress;
            var o = new StringBuilder();
            o.Append(info.Body.Has(BodyRecord.Female) ? 'f' : 'm').Append('|').Append(info.Corner).Append('|').Append(info.Body.Flags).Append('|')
                .Append(d.Faction).Append('|').Append(d.Second).Append('|');
            var leaves = new List<(string path, string kind, string text)>();
            d.Outfit.Leaves("", leaves);
            foreach ((string path, string kind, string text) in leaves)
            {
                // (crowdview.js crowdShapeKey: the outfit's paint, theme and colours are its colour only)
                if (path.StartsWith("paint", StringComparison.Ordinal) || path.StartsWith("theme", StringComparison.Ordinal) || path.StartsWith("colors", StringComparison.Ordinal)) continue;
                o.Append(path).Append('=').Append(text).Append(';');
            }
            d.Accessories.Leaves("acc", leaves = new List<(string, string, string)>());
            foreach ((string path, string kind, string text) in leaves) o.Append(path).Append('=').Append(text).Append(';');
            return o.ToString();
        }

        /// <summary>At <see cref="Build"/>: the crowd men grouped by their dress, each man's bones fitted to his group's first (nothing is built yet).</summary>
        private void PlanCrowdDress(IFrameSource source)
        {
            _groups.Clear();
            _dressRunning = 0;
            if (!DressCrowd || _armourShader == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            BaseRig[] rigs = BaseRig.SharedCrowd();
            if (rigs == null) return;
            int n = source.FighterCount;
            var byKey = new Dictionary<string, int>();
            var own = new BoneFrame[Rig.BoneCount];
            for (int i = 0; i < n; i++)
            {
                Man man = _men[i];
                if (man == null || !man.Crowd || man.Machine != MachineKind.None) continue;
                FighterInfo info = source.Fighter(i);
                if (info.Body == null || ApeOf(info) != null) continue;
                man.TinyColour = TinyColourOf(info);
                man.HasTinyColour = true;
                if (info.Dress == null) continue;
                string key = DressKey(info);
                if (!byKey.TryGetValue(key, out int g))
                {
                    g = _groups.Count;
                    byKey.Add(key, g);
                    _groups.Add(new DressGroup { Key = key });
                }
                DressGroup group = _groups[g];
                // (the group's body: the first man's crowd record, his own or his colouring's first man's, who has it)
                if (group.Template < 0)
                {
                    int of = info.Body.CrowdBase != null ? i : info.Colouring >= 0 && info.Colouring < n && source.Fighter(info.Colouring).Body?.CrowdBase != null ? info.Colouring : -1;
                    if (of >= 0) Begin(group, source, of, rigs);
                }
                group.Men.Add(i);
            }
            // (each man's bones stretched to his group's body; a group with no crowd record, or a dress the pipeline cannot read, keeps the stand-in)
            foreach (DressGroup group in _groups)
            {
                if (group.Template < 0) { group.Failed = true; group.Note ??= "no crowd BASE record in the group"; continue; }
                if (group.Failed) continue;
                BaseRecord rec = group.Body.Base;
                double head = group.Body.Lengths[BodyRecord.HeadRadius];
                foreach (int i in group.Men)
                {
                    BodyRecord body = source.Fighter(i).Body;
                    BindFramesOf(body, group.Rig, rec, own);
                    _men[i].DressInverses = Skinning.StretchedInverses(group.BindFrames, own, body.Lengths[BodyRecord.HeadRadius] / head);
                    _men[i].DressGroup = _groups.IndexOf(group);
                }
            }
            // (the builds start now, while the battle loads: the largest groups first, then the nearest the camera wants)
            StartBuilds();
        }

        private static void BindFramesOf(BodyRecord body, BaseRig rig, BaseRecord rec, BoneFrame[] into)
        {
            BaseBody.BindJoints joints = BaseBody.BindJointsOf(rig, Rig.BindPoints(body), body.HeightM, rec.Apart, rec.WristToFist);
            new Rig(body).BoneFrames(joints.Bind, into);
        }

        /// <summary>The group's body (his record with the crowd's base as its base), its dress read on this thread (the Sim's memo tables are for one thread).</summary>
        private static void Begin(DressGroup group, IFrameSource source, int of, BaseRig[] rigs)
        {
            FighterInfo info = source.Fighter(of);
            BodyRecord b = info.Body;
            var body = new BodyRecord
            {
                Flags = b.Flags, Base = b.CrowdBase, CrowdBase = b.CrowdBase, Face = b.Face, BreastplateFrom = b.BreastplateFrom, BreastplateTo = b.BreastplateTo,
                HeightM = b.HeightM, NeckIndex = b.NeckIndex,
            };
            Array.Copy(b.Lengths, body.Lengths, b.Lengths.Length);
            Array.Copy(b.Segments, body.Segments, b.Segments.Length);
            group.Template = of;
            group.Body = body;
            group.Info = info;
            group.Rig = rigs[b.Has(BodyRecord.Female) ? 1 : 0];
            try { group.Dress = ArmourPipeline.DressOf(info.Dress); }
            catch (NotSupportedException e) { group.Failed = true; group.Note = e.Message; return; }
            if (group.Dress == null) { group.Failed = true; group.Note = "no dress (the Sim's tables are not loaded)"; return; }
            group.BindFrames = new BoneFrame[Rig.BoneCount];
            BindFramesOf(body, group.Rig, body.Base, group.BindFrames);
        }

        private void DressFrameBegin()
        {
            foreach (DressGroup g in _groups) g.Want = double.PositiveInfinity;
        }

        /// <summary>Whether the man is drawn in his group's dress (made); one not made yet marks his group wanted at his distance.</summary>
        private bool DressReady(Man man, double distance)
        {
            if (man.DressGroup < 0) return false;
            DressGroup g = _groups[man.DressGroup];
            if (g.Skin >= 0) return true;
            if (distance < g.Want) g.Want = distance;
            return false;
        }

        /// <summary>Which inverses the man is posed with now: 0 his skin's, 1 his tiny body's, 2 his dress's.</summary>
        private static int With(Man man) => man.Tiny ? 1 : man.Dressed ? 2 : 0;

        /// <summary>Once a frame: one finished build made into its meshes and materials, and the free workers given the wanted groups, nearest first.</summary>
        private void PumpCrowdDress()
        {
            if (_groups.Count == 0) return;
            for (int k = 0; k < _groups.Count; k++)
            {
                DressGroup g = _groups[k];
                if (g.Task == null || !g.Task.IsCompleted || g.Skin >= 0 || g.Failed) continue;
                _dressRunning--;
                Make(g);
                g.Task = null;
                break;
            }
            StartBuilds();
        }

        /// <summary>The free workers given the groups not yet built: the one with a man nearest the camera first, else the largest.</summary>
        private void StartBuilds()
        {
            while (_dressRunning < DressWorkers)
            {
                DressGroup next = null;
                foreach (DressGroup g in _groups)
                {
                    if (g.Task != null || g.Skin >= 0 || g.Failed) continue;
                    if (next == null || g.Want < next.Want || (g.Want == next.Want && g.Men.Count > next.Men.Count)) next = g;
                }
                if (next == null) break;
                // (the plan reads the Sim's tables: this thread's; the pipeline's lazily made statics too, before a worker asks, as BuildArmourAhead does)
                _ = LoftData.Shared;
                _ = ArmourPipeline.Spec;
                _ = FaceData.Shared();
                FighterInfo info = next.Info;
                next.Plan = ArmourSkins.Plan(info.Dress, next.Dress, HexOf(MachineLook.SkinOf(info)), HexOf(info.CornerColour));
                if (next.Plan == null) { next.Failed = true; next.Note = "the Sim's tables are not loaded"; continue; }
                DressGroup group = next;
                // (a thread of its own, below the sim's and the viewer's in priority: a second or two of work, which the pool's threads are not for)
                next.Task = System.Threading.Tasks.Task.Factory.StartNew(() =>
                {
                    System.Threading.Thread.CurrentThread.Priority = System.Threading.ThreadPriority.BelowNormal;
                    return Work(group);
                }, System.Threading.CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                _dressRunning++;
            }
        }

        private static float Linear(float c) => c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055) / 1.055, 2.4);

        /// <summary>A worker's job: the group's dress built and painted, its occlusion, its far body in its colours and its mean colour.</summary>
        private static Made Work(DressGroup g)
        {
            var clock = Stopwatch.StartNew();
            FitFinal built = ArmourPipeline.Build(g.Body, g.Dress, g.Rig);
            ArmourPaint paint = ArmourSkins.Paint(g.Body, g.Rig, g.Plan, built);
            float[] occlusion = ArmourSkins.OcclusionOf(paint);
            FitFinal f = paint.Final;
            var linear = new float[f.Vertices * 3];
            double r = 0, gr = 0, b = 0;
            for (int v = 0; v < f.Vertices; v++)
            {
                // (the sRGB curve, as LookColor.ToLinear's, in plain C#: this is a worker thread)
                float cr = Linear(paint.Colors[v * 3]), cg = Linear(paint.Colors[v * 3 + 1]), cb = Linear(paint.Colors[v * 3 + 2]);
                linear[v * 3] = cr;
                linear[v * 3 + 1] = cg;
                linear[v * 3 + 2] = cb;
                r += cr; gr += cg; b += cb;
            }
            int count = Math.Max(1, f.Vertices);
            var made = new Made
            {
                Paint = paint,
                Split = ArmourSkins.Prepare(paint, g.Info.Name + " (crowd dress)", occlusion, Linear),
                Far = FarBody.BuildPainted(f.Vertices, f.Positions, f.Normals, f.Indices, f.SkinIndex, f.SkinWeight, linear),
                Mean = new Vector4((float)(r / count), (float)(gr / count), (float)(b / count), 1f),
            };
            g.BuildMs = clock.Elapsed.TotalMilliseconds;
            return made;
        }

        /// <summary>A finished build made into the group's skin (its dressed body and far body, the Unity meshes and materials), and its men's tiny colour.</summary>
        private void Make(DressGroup g)
        {
            var clock = Stopwatch.StartNew();
            try
            {
                Made made = g.Task.Result;
                FighterInfo info = g.Info;
                ArmourSkin dressed = ArmourSkins.Make(made.Paint, _armourShader, SplitMeshes.Upload(made.Split));
                var skin = new Skin
                {
                    Near = dressed.Split.Mesh,
                    Far = BodyMeshes.WithArmourStreams(BodyMeshes.Of(made.Far, info.Name + " (crowd dress, far)", made.Far.Colors)),
                    Materials = dressed.Materials,
                    Men = g.Men.ToArray(),
                    Dress = true,
                };
                var grown = new Skin[_skins.Length + 1];
                Array.Copy(_skins, grown, _skins.Length);
                grown[_skins.Length] = skin;
                _skins = grown;
                g.Skin = _skins.Length - 1;
                g.Vertices = made.Paint.Final.Vertices + made.Far.Vertices;
                Vertices += g.Vertices;
                foreach (int i in g.Men)
                {
                    _men[i].TinyColour = made.Mean;
                    _men[i].HasTinyColour = true;
                }
            }
            catch (Exception e)
            {
                // (a dress the pipeline does not draw yet: its men keep the stand-in, and the summary says why)
                g.Failed = true;
                Exception inner = e is AggregateException a && a.InnerException != null ? a.InnerException : e;
                g.Note = inner.GetType().Name + ": " + inner.Message;
            }
            finally { g.MakeMs = clock.Elapsed.TotalMilliseconds; g.Plan = null; }
        }

        /// <summary>
        /// (mac/crowdlooks) A crowd man's stand-in colours, a vertex by its strongest bone (linear rgb): his recorded figure colours as G1's figure wears
        /// them (FigureRenderer: the torso his armour or shirt, the sleeves his shirt, the legs his trousers), his head and neck his skin, his feet his boots.
        /// What he is drawn in while his dress is made, and where the pipeline cannot make it: never the bare mannequin.
        /// </summary>
        public static float[] StandInTint(int[] skinIndex, int vertices, FighterInfo info)
        {
            StandInColours(info, out Color torso, out Color sleeve, out Color pants, out Color skin);
            Color boot = LookColor.ToLinear(new Color32(0x2a, 0x22, 0x1c, 255));
            var tint = new float[vertices * 3];
            for (int v = 0; v < vertices; v++)
            {
                int bone = skinIndex[v * 4];
                Color c = bone == Rig.Head || bone == Rig.Neck ? skin
                    : bone == Rig.LUpperArm || bone == Rig.RUpperArm || bone == Rig.LForearm || bone == Rig.RForearm ? sleeve
                    : bone == Rig.LThigh || bone == Rig.RThigh || bone == Rig.LShin || bone == Rig.RShin ? pants
                    : bone == Rig.LFoot || bone == Rig.RFoot ? boot
                    : torso;
                tint[v * 3] = c.r;
                tint[v * 3 + 1] = c.g;
                tint[v * 3 + 2] = c.b;
            }
            return tint;
        }

        private static void StandInColours(FighterInfo info, out Color torso, out Color sleeve, out Color pants, out Color skin)
        {
            bool armoured = info.Armour.a > 0;
            Color32 shirt = info.Cloth.a > 0 ? info.Cloth : armoured ? info.Armour : info.CornerColour;
            Color32 legs = info.Legs.a > 0 ? info.Legs : armoured ? Scaled(info.Armour, 0.8f) : Scaled(info.CornerColour, 0.7f);
            torso = LookColor.ToLinear(armoured ? info.Armour : shirt);
            sleeve = LookColor.ToLinear(shirt);
            pants = LookColor.ToLinear(legs);
            skin = LookColor.ToLinear(MachineLook.SkinOf(info));
        }

        private static Color32 Scaled(Color32 c, float k) => new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), c.a);

        /// <summary>A tiny crowd man's one colour until his dress is made: his clothes', torso and legs.</summary>
        private static Vector4 TinyColourOf(FighterInfo info)
        {
            StandInColours(info, out Color torso, out Color sleeve, out Color pants, out Color _);
            return new Vector4(torso.r * 0.45f + sleeve.r * 0.15f + pants.r * 0.4f, torso.g * 0.45f + sleeve.g * 0.15f + pants.g * 0.4f, torso.b * 0.45f + sleeve.b * 0.15f + pants.b * 0.4f, 1f);
        }

        private Material _dressFar;

        /// <summary>The material every dressed far body is drawn in: the armour's cloth (<see cref="SplitRole.Body"/>), lit as cloth, its colour the vertex's.</summary>
        private Material DressFarMaterial()
        {
            if (_dressFar != null) return _dressFar;
            _dressFar = SplitMaterials.Make(_armourShader, SplitRole.Body, null, null, false, false);
            _dressFar.name = "Crowd dress, far";
            _dressFar.enableInstancing = true;
            ArmourSkins.DrawState(_dressFar, SplitRole.Body, false);
            return _dressFar;
        }

        private void ReleaseCrowdDress()
        {
            if (_dressFar != null) { Destroy(_dressFar); _dressFar = null; }
            // (the skins are released with the rest; a build still running finishes into nothing)
            _groups.Clear();
            _dressRunning = 0;
        }
    }
}
