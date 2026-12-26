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
        public static bool DressCrowd = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCrowdBare") < 0;
        /// <summary>Dress builds at once on worker threads (a build is a second or two of one core's: the fit, as a lead's armour).</summary>
        /// <summary>
        /// (load) The dresses are built while the battle loads, on all the workers there are (<see cref="LoadWorkers"/>), so every group is dressed at the
        /// first frame and no dress is built while the battle runs: the hub would rather a longer load than a slow first minute. A group the load did not
        /// build (none yet: reinforcements, should men come mid-battle) is built in the battle on <see cref="DressWorkers"/> thread at the lowest priority.
        /// <c>-hacsCrowdDressLater</c>: none at the load, all in the battle (the round before).
        /// </summary>
        public static bool DressAtLoad = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCrowdDressLater") < 0;

        /// <summary>
        /// The load's dress workers: half the cores, eight at most. (The Mac, 10 cores, custom500's 28 builds: 4 workers 18.3 s, 7 workers 22.6 s, 9
        /// workers 23.9 s. The fit allocates heavily, and more workers than that only wait on one another and on the collector.)
        /// <c>-hacsCrowdLoadWorkers N</c> sets it.
        /// </summary>
        public static int LoadWorkers = LoadWorkersAsked();

        private static int LoadWorkersAsked()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-hacsCrowdLoadWorkers");
            return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int k) ? Math.Max(1, k) : Math.Max(1, Math.Min(8, SystemInfo.processorCount / 2));
        }

        /// <summary>The battle's dress workers: one, at the lowest priority, unless the load builds none (<c>-hacsCrowdDressLater</c>: three, as before).</summary>
        public static int DressWorkers = DressAtLoad ? 1 : Math.Max(1, Math.Min(3, SystemInfo.processorCount / 2 - 1));

        /// <summary>The load's dress build, ms (0: none).</summary>
        public double DressLoadMs { get; private set; }

        /// <summary>
        /// (crowd colours) How many paints of each group's dress at most: its men are split by their own colours (the outfit's chosen colours, the skin) into
        /// this many lots, each painted in its middle man's colours over the one build, so a group is not one man cloned. The build (the fit) is the dear part;
        /// a paint is a tenth of it, on the same worker. <c>-hacsCrowdVariants N</c> sets it (1: one paint a group, as before).
        /// </summary>
        public static int DressVariants = VariantsAsked();

        /// <summary>(proof) <c>-hacsCrowdProfile</c>: each build's steps timed (CPU ms of the thread) and their allocations summed: <see cref="ProfileReport"/>.</summary>
        public static bool Profile = ProfileOn();

        private static bool ProfileOn()
        {
            bool on = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCrowdProfile") >= 0;
            if (on) FitCloth.Laps = (step, from) => Note(step, from, 0);
            return on;
        }

        private static readonly object ProfileLock = new object();
        private static readonly List<string> ProfileOrder = new List<string>();
        private static readonly Dictionary<string, (double ms, long bytes, int count)> ProfileSums = new Dictionary<string, (double, long, int)>();

        private static void Note(string step, long from, long bytesFrom)
        {
            double ms = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - bytesFrom;
            lock (ProfileLock)
            {
                if (!ProfileSums.TryGetValue(step, out var sum)) ProfileOrder.Add(step);
                ProfileSums[step] = (sum.ms + ms, sum.bytes + bytes, sum.count + 1);
            }
        }

        /// <summary>(proof) The builds' steps: wall ms, MB allocated, times, summed over every build so far; with the collections counted since the start.</summary>
        public static string ProfileReport()
        {
            var o = new StringBuilder();
            lock (ProfileLock)
            {
                double all = 0;
                long bytes = 0;
                foreach (string step in ProfileOrder) { all += ProfileSums[step].ms; bytes += ProfileSums[step].bytes; }
                o.AppendFormat(CultureInfo.InvariantCulture, "dress build steps, summed over the builds: {0:F0} ms, {1:F0} MB allocated; GC collections gen0 {2} gen1 {3}\n", all, bytes / 1048576.0, GC.CollectionCount(0), GC.CollectionCount(1));
                foreach (string step in ProfileOrder)
                {
                    var s = ProfileSums[step];
                    o.AppendFormat(CultureInfo.InvariantCulture, "  {0,-34} {1,8:F0} ms {2,5:F1}% {3,8:F1} MB  x{4}\n", step, s.ms, all > 0 ? 100 * s.ms / all : 0, s.bytes / 1048576.0, s.count);
                }
            }
            return o.ToString();
        }

        /// <summary>ArmourPipeline.Build step by step, each timed (the same calls in the same order: the same output).</summary>
        private static FitFinal ProfiledBuild(DressGroup g)
        {
            long t = Stopwatch.GetTimestamp(), b = GC.GetAllocatedBytesForCurrentThread();
            void Step(string name) { Note(name, t, b); t = Stopwatch.GetTimestamp(); b = GC.GetAllocatedBytesForCurrentThread(); }
            BodyRecord body = g.Body;
            ArmourDress dress = g.Dress;
            BaseRig rig = g.Rig;
            ArmourMesh built = ArmourBuild.Pieces(body, dress, rig, Detail);
            Step("loft: ArmourBuild.Pieces");
            FitMesh mesh = FitFromBuild.Mesh(built, out FitPart[] partList);
            var parts = new ArmourParts(built, partList, dress, ArmourPipeline.Spec);
            Step("fit: FitFromBuild.Mesh");
            FitBaseSkin.Add(mesh, body, rig, parts, partList, ArmourPipeline.Spec);
            Step("fit: FitBaseSkin.Add");
            FitCloth.Run(mesh, partList, parts, ArmourPipeline.Spec, Js2.Truthy(dress.Look.Get("armor")), Detail);
            Step("fit: FitCloth.Run");
            FitBoards.RidePieces(mesh);
            Step("fit: riders");
            ArmourLoft.RelayDecals(mesh);
            Step("fit: decals");
            FitBoards.CapsFollow(mesh, ArmourPipeline.Spec);
            FitBoards.ClearBoards(mesh);
            Step("fit: caps, boards");
            FitFinishInputs.LoftJoints(body, rig, out D3[] points, out BoneFrame[] frames);
            var inputs = new FitFinishInputs
            {
                Frames = frames, Points = points, Look = dress.Look, Faction = dress.Faction, Outfit = dress.Outfit,
                Tight = dress.Look.Get("fit").AsString() == "tight", RibBand = false, HideCovered = true, HeatBoneNames = FitFinishInputs.HeatNamesOf(rig), SkinRig = rig,
            };
            FitFinal final = FitFinish.Run(mesh, parts, ArmourPipeline.Spec, inputs);
            Step("finish: FitFinish.Run");
            return final;
        }

        /// <summary>
        /// The crowd's loft, coarser than a lead's (LoftDetail): <c>-hacsCrowdSides S</c>, <c>-hacsCrowdRows R</c> the shares kept, <c>-hacsCrowdSampling F</c> the
        /// skin's sampling spread (all 1: the page's own).
        /// </summary>
        public static LoftDetail Detail = DetailAsked();

        private static LoftDetail DetailAsked()
        {
            double Arg(string name, double otherwise)
            {
                string[] args = global::Hacs.Prefs.EditorArgs.Get();
                int at = Array.IndexOf(args, name);
                return at >= 0 && at + 1 < args.Length && double.TryParse(args[at + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : otherwise;
            }
            // (the default: half the sides and rings, the skin sampled 3 times as far apart: custom500's 28 builds 40.8 s of one thread at the page's
            // detail, 4-5 s so with the shared fixes; no loss to be seen at crowd distances, a loss of the lames' and splints' count at arm's length)
            var detail = new LoftDetail { Sides = Arg("-hacsCrowdSides", 0.5), Rows = Arg("-hacsCrowdRows", 0.5), Sampling = Arg("-hacsCrowdSampling", 3) };
            return detail.Sides == 1 && detail.Rows == 1 && detail.Sampling == 1 ? null : detail;
        }

        private static int VariantsAsked()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-hacsCrowdVariants");
            return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out int k) ? Math.Max(1, Math.Min(8, k)) : 4;
        }

        private static readonly Vector4[] NoSwing = new Vector4[SwayBones];

        private sealed class DressGroup
        {
            public string Key;
            public int Template = -1;
            public BodyRecord Body;
            public FighterInfo Info;
            public ArmourDress Dress;
            public BaseRig Rig;
            public BoneFrame[] BindFrames;
            /// <summary>The bones its skirts hang on (null: none, or not made yet).</summary>
            public SkirtBones Skirt;
            public readonly List<int> Men = new List<int>();
            /// <summary>The group's paints: each its men, the man whose colours it wears, and its plan (null once made).</summary>
            public readonly List<Variant> Variants = new List<Variant>();
            public Task<Made[]> Task;
            /// <summary>The paints' skins made so far, one a frame (a mesh upload each: the main thread's), the group drawn in its dress once all are.</summary>
            public readonly List<Skin> Uploaded = new List<Skin>();
            /// <summary>(proof, -hacsCrowdDetailAB) The group's skins at the other loft detail, swapped in by <see cref="SwapCrowdDetail"/>.</summary>
            public Skin[] Other;
            /// <summary>Its close body in each of its paints (<see cref="CloseMen"/>; null: none yet), the wrists of that body, and its making: the paints made of it so far, the tallest man who wants it.</summary>
            public Skin[] Close;
            public HandForm.WristFitResult[] CloseWrists;
            public Task<CloseMade> CloseTask;
            public Skin[] CloseMaking;
            public int CloseDone;
            public double CloseWant;
            public bool CloseFailed;
            public int Skin = -1;
            public bool Failed;
            public string Note;
            public double Want = double.PositiveInfinity;
            public double BuildMs, MakeMs;
            public int Vertices;
        }

        /// <summary>What a worker makes of a group: the paint, its occlusion and its far body (plain arrays; the Unity meshes are the main thread's).</summary>
        private sealed class Variant
        {
            public int Of;
            public FighterInfo Info;
            public readonly List<int> Men = new List<int>();
            public ArmourSkins.PaintPlan Plan;
        }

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
        /// <summary>(proof) Each group's paints: whose colours each wears (his skin, his outfit's colours) and how many men it dresses.</summary>
        public string CrowdDressPaints()
        {
            var o = new StringBuilder();
            foreach (DressGroup g in _groups)
            {
                o.Append("group ").Append(g.Info?.Name ?? "?").Append(" (").Append(g.Men.Count).Append(" men)").Append(g.Skin >= 0 ? "" : g.Failed ? " failed" : " waiting").Append('\n');
                foreach (Variant v in g.Variants)
                {
                    Color32 c = MachineLook.SkinOf(v.Info);
                    o.Append("  paint of ").Append(v.Info.Name).Append(": ").Append(v.Men.Count).Append(" men, skin #").Append(c.r.ToString("x2")).Append(c.g.ToString("x2")).Append(c.b.ToString("x2"))
                        .Append(", colours ").Append(ColourKey(v.Info.Dress)).Append('\n');
                }
            }
            return o.ToString();
        }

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
            o.AppendFormat(CultureInfo.InvariantCulture, "crowd dress: {0} groups for {1} crowd men, {2} made ({3} vertices), {4} failed, {5} waiting; build {6:F0} ms a group on a worker ({9} at once), meshes one paint a frame on the main thread, {7:F1} ms the slowest of a group on average (worst {8:F1})",
                _groups.Count, men, made, vertices, failed, waiting, made > 0 ? build / made : 0, made > 0 ? make / made : 0, worstMake, DressWorkers);
            o.AppendFormat(CultureInfo.InvariantCulture, "; at the load: {0}", DressAtLoad ? (DressLoadMs / 1000).ToString("F1", CultureInfo.InvariantCulture) + " s on " + LoadWorkers + " workers" : "none (-hacsCrowdDressLater)");
            int paints = 0, most = 0;
            foreach (DressGroup g in _groups)
            {
                paints += g.Variants.Count;
                most = Math.Max(most, g.Variants.Count);
            }
            o.Append("; ").Append(paints).Append(" paints by the men's own colours, at most ").Append(most).Append(" a group (-hacsCrowdVariants ").Append(DressVariants).Append(')');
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
        private System.Collections.IEnumerator DressSteps(IFrameSource source)
        {
            _groups.Clear();
            _dressRunning = 0;
            if (!DressCrowd || _armourShader == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            BaseRig[] rigs = BaseRig.SharedCrowd();
            if (rigs == null) yield break;
            long lap = LoadLap.Now;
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
                if (Since(lap) > 20) { yield return "crowd dress: groups begun"; lap = LoadLap.Now; }
            }
            yield return "crowd dress: groups begun";
            lap = LoadLap.Now;
            // (each man's bones stretched to his group's body; a group with no crowd record, or a dress the pipeline cannot read, keeps the stand-in)
            foreach (DressGroup group in _groups)
            {
                if (group.Template < 0) { group.Failed = true; group.Note ??= "no crowd BASE record in the group"; Undress(group); continue; }
                if (group.Failed) { Undress(group); continue; }
                BaseRecord rec = group.Body.Base;
                double head = group.Body.Lengths[BodyRecord.HeadRadius];
                foreach (int i in group.Men)
                {
                    BodyRecord body = source.Fighter(i).Body;
                    BindFramesOf(body, group.Rig, rec, own);
                    _men[i].DressInverses = Skinning.StretchedInverses(group.BindFrames, own, body.Lengths[BodyRecord.HeadRadius] / head);
                    _men[i].DressGroup = _groups.IndexOf(group);
                }
                SplitColours(group, source);
                if (Since(lap) > 20) { yield return "crowd dress: men stretched to their groups"; lap = LoadLap.Now; }
            }
            yield return "crowd dress: men stretched to their groups";
            // (all built now, at the load; or, -hacsCrowdDressLater, started now and built through the battle, the nearest the camera wants first)
            if (DressAtLoad) yield return BuildAllSteps();
            else StartBuilds();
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

        /// <summary>Which inverses the man is posed with now: 0 his skin's, 1 his tiny body's, 2 his dress's; and past four, the level his kit is drawn at.</summary>
        private static int With(Man man) => (man.Tiny ? 1 : man.Dressed ? 2 : 0) + (man.Kit == null ? 0 : 4 * (man.Kit.Level + 1));

        /// <summary>Once a frame: one finished build made into its meshes and materials, and the free workers given the wanted groups, nearest first.</summary>
        private void PumpCrowdDress()
        {
            if (_groups.Count == 0) return;
            for (int k = 0; k < _groups.Count; k++)
            {
                DressGroup g = _groups[k];
                if (g.Task == null || !g.Task.IsCompleted || g.Skin >= 0 || g.Failed) continue;
                if (Make(g))
                {
                    _dressRunning--;
                    g.Task = null;
                }
                break;
            }
            StartBuilds();
        }

        /// <summary>The free workers given the groups not yet built: the one with a man nearest the camera first, else the largest.</summary>
        /// <summary>The group's paint plans, on this (the main) thread; false: it cannot be painted (marked failed).</summary>
        private bool PlanPaints(DressGroup g)
        {
            // (the plan reads the Sim's tables: this thread's; the pipeline's lazily made statics too, before a worker asks, as BuildArmourAhead does)
            _ = LoftData.Shared;
            _ = ArmourPipeline.Spec;
            _ = FaceData.Shared();
            foreach (Variant v in g.Variants)
            {
                // (his own record: its chosen colours and tint over the group's look; his skin)
                FighterInfo info = v.Info;
                // (12-23: and his own look, for its paint is in it: laid over the group's first man's look, every paint of a group had that man's coat, whatever each wore)
                v.Plan = ArmourSkins.Plan(info.Dress, g.Dress.Kit == null ? g.Dress.Wearing(ArmourPipeline.LookOf(info.Dress)) : g.Dress, HexOf(MachineLook.SkinOf(info)), HexOf(info.CornerColour));
                if (v.Plan == null) break;
            }
            if (!g.Variants.Exists(v => v.Plan == null)) return true;
            g.Failed = true;
            g.Note = "the Sim's tables are not loaded";
            Undress(g);
            return false;
        }

        /// <summary>
        /// (load) Every group built now, on all the workers, and made into its meshes on this thread: the battle opens with its crowd dressed and no dress
        /// thread running.
        /// </summary>
        private System.Collections.IEnumerator BuildAllSteps()
        {
            var clock = Stopwatch.StartNew();
            long lap = LoadLap.Now;
            var todo = new List<DressGroup>();
            foreach (DressGroup g in _groups)
            {
                if (!g.Failed && g.Skin < 0 && g.Task == null && PlanPaints(g)) todo.Add(g);
                if (Since(lap) > 20) { yield return "crowd dress: paints planned"; lap = LoadLap.Now; }
            }
            int gcFrom = GC.CollectionCount(0);
            long heapFrom = GC.GetTotalMemory(false);
            var made = new Made[todo.Count][];
            var failed = new Exception[todo.Count];
            yield return System.Threading.Tasks.Task.Run(() => System.Threading.Tasks.Parallel.For(0, todo.Count, new ParallelOptions { MaxDegreeOfParallelism = LoadWorkers }, k =>
            {
                try { made[k] = Work(todo[k]); }
                catch (Exception e) { failed[k] = e; }
            }));
            yield return "crowd dress: built (workers)";
            LoadSteps.Mark(0.3f);
            for (int k = 0; k < todo.Count; k++)
            {
                LoadSteps.Mark(0.3f + 0.08f * k / todo.Count);
                DressGroup g = todo[k];
                g.Task = failed[k] != null ? System.Threading.Tasks.Task.FromException<Made[]>(failed[k]) : System.Threading.Tasks.Task.FromResult(made[k]);
                while (!Make(g)) yield return "crowd dress: a group's meshes";
                g.Task = null;
                yield return "crowd dress: a group's meshes";
            }
            DressLoadMs = clock.Elapsed.TotalMilliseconds;
            if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCrowdDetailAB") >= 0) BuildOtherDetail();
            string gcCost = "";
            if (Profile)
            {
                var gc = Stopwatch.StartNew();
                GC.Collect();
                gcCost = "; one full collection now " + gc.Elapsed.TotalMilliseconds.ToString("F0", CultureInfo.InvariantCulture) + " ms";
            }
            if (Profile) UnityEngine.Debug.Log("[crowd dress] the load's builds: " + DressLoadMs.ToString("F0", CultureInfo.InvariantCulture) + " ms, " + todo.Count + " groups\n" + ProfileReport() + "collections during the load's builds: " + (GC.CollectionCount(0) - gcFrom) + ", heap " + (heapFrom / 1048576) + " MB before, " + (GC.GetTotalMemory(false) / 1048576) + " MB after" + gcCost);
        }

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
                if (!PlanPaints(next)) continue;
                DressGroup group = next;
                // (a thread of its own, at the lowest priority: a second or two of work while the battle runs, which the pool's threads are not for)
                System.Threading.ThreadPriority priority = DressAtLoad ? System.Threading.ThreadPriority.Lowest : System.Threading.ThreadPriority.BelowNormal;
                next.Task = System.Threading.Tasks.Task.Factory.StartNew(() =>
                {
                    System.Threading.Thread.CurrentThread.Priority = priority;
                    return Work(group);
                }, System.Threading.CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                _dressRunning++;
            }
        }

        private static float Linear(float c) => c <= 0.04045f ? c / 12.92f : (float)Math.Pow((c + 0.055) / 1.055, 2.4);

        /// <summary>A worker's job: the group's dress built and painted, its occlusion, its far body in its colours and its mean colour.</summary>
        private static Made[] Work(DressGroup g) => Work(g, Detail);

        /// <summary>
        /// (proof) Each made group built again at the other loft detail (the page's own if the crowd's is coarser, else half), its skins kept aside: the same
        /// frame drawn both ways by <see cref="SwapCrowdDetail"/>.
        /// </summary>
        private void BuildOtherDetail()
        {
            LoftDetail other = Detail == null ? new LoftDetail { Sides = 0.5, Rows = 0.5, Sampling = 2 } : null;
            foreach (DressGroup g in _groups)
            {
                if (g.Skin < 0 || g.Failed || !PlanPaints(g)) continue;
                try
                {
                    Made[] made = Work(g, other);
                    g.Other = new Skin[made.Length];
                    for (int k = 0; k < made.Length; k++)
                    {
                        ArmourSkin dressed = ArmourSkins.Make(made[k].Paint, _armourShader, SplitMeshes.Upload(made[k].Split));
                        g.Other[k] = new Skin
                        {
                            Near = dressed.Split.Mesh,
                            Far = BodyMeshes.WithArmourStreams(BodyMeshes.Of(made[k].Far, g.Info.Name + " (crowd dress " + k + ", other detail, far)", made[k].Far.Colors)),
                            Materials = dressed.Materials,
                            Men = g.Variants[k].Men.ToArray(),
                            Dress = true,
                            Badge = BadgeOf(g.Info),
                        };
                    }
                }
                catch (Exception) { g.Other = null; }
                if (!CloseLofts) foreach (Variant v in g.Variants) v.Plan = null;
            }
        }

        /// <summary>(proof) Every group's skins swapped with those at the other loft detail (-hacsCrowdDetailAB); again swaps them back.</summary>
        public void SwapCrowdDetail()
        {
            foreach (DressGroup g in _groups)
            {
                if (g.Other == null || g.Skin < 0) continue;
                for (int k = 0; k < g.Other.Length; k++)
                {
                    Skin was = _skins[g.Skin + k];
                    _skins[g.Skin + k] = g.Other[k];
                    g.Other[k] = was;
                }
            }
        }

        private static Made[] Work(DressGroup g, LoftDetail detail, bool far = true)
        {
            var clock = Stopwatch.StartNew();
            FitFinal built = Profile && detail == Detail && g.Dress.Kit == null ? ProfiledBuild(g) : ArmourPipeline.Build(g.Body, g.Dress, g.Rig, detail);
            long lap = Profile ? Stopwatch.GetTimestamp() : 0;
            long bytes = Profile ? GC.GetAllocatedBytesForCurrentThread() : 0;
            var made = new Made[g.Variants.Count];
            float[] occlusion = null;
            ClothWear.WearMarks marks = null;
            for (int k = 0; k < made.Length; k++)
            {
                // (each paint over the one build: Paint copies what it grows, the build is read only)
                long pt = Profile ? Stopwatch.GetTimestamp() : 0;
                // (the paints after the first: only their colours made again over the first's masks, parts and mesh arrays, where that gives the same)
                ArmourPaint paint = k > 0 ? ArmourSkins.Repaint(made[0].Paint, g.Body, g.Rig, g.Variants[k].Plan, ref marks) : null;
                bool repainted = paint != null;
                paint ??= ArmourSkins.Paint(g.Body, g.Rig, g.Variants[k].Plan, built);
                if (Profile) { Note("paint: ArmourSkins.Paint", pt, 0); pt = Stopwatch.GetTimestamp(); }
                // (the layers' shading is the build's shape, the same under every paint where the paint adds no gear)
                if (occlusion == null || occlusion.Length != paint.Final.Vertices) occlusion = ArmourSkins.OcclusionOf(paint);
                if (Profile) { Note("paint: occlusion", pt, 0); pt = Stopwatch.GetTimestamp(); }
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
                SplitMeshes.SplitData split = repainted
                    ? SplitMeshes.Repainted(made[0].Split, g.Info.Name + " (crowd dress " + k + ")", paint.Colors, occlusion, Linear)
                    : ArmourSkins.Prepare(paint, g.Info.Name + " (crowd dress " + k + ")", occlusion, Linear);
                if (Profile) { Note("paint: split mesh arrays", pt, 0); pt = Stopwatch.GetTimestamp(); }
                FarMesh simple = !far ? null : FarBody.BuildPainted(f.Vertices, f.Positions, f.Normals, f.Indices, f.SkinIndex, f.SkinWeight, linear);
                if (Profile) Note("paint: far body", pt, 0);
                made[k] = new Made
                {
                    Paint = paint,
                    Split = split,
                    Far = simple,
                    Mean = new Vector4((float)(r / count), (float)(gr / count), (float)(b / count), 1f),
                };
            }
            if (Profile) Note("paints all", lap, bytes);
            if (far) g.BuildMs += clock.Elapsed.TotalMilliseconds;
            return made;
        }

        /// <summary>
        /// The group's men split by their colours into at most <see cref="DressVariants"/> lots: the man with the most like him first, then each time the man
        /// least like those chosen (a different outfit colour counts as far as the farthest skins); each man to the lot whose man is most like him.
        /// </summary>
        private static void SplitColours(DressGroup g, IFrameSource source)
        {
            g.Variants.Clear();
            int n = g.Men.Count;
            if (n == 0) return;
            var cloth = new string[n];
            var colours = new Dictionary<string, string>[n];
            var skin = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                FighterInfo info = source.Fighter(g.Men[k]);
                cloth[k] = ColourKey(info.Dress, colours[k] = new Dictionary<string, string>());
                Color32 c = MachineLook.SkinOf(info);
                skin[k] = new Vector3(c.r, c.g, c.b) / 255f;
            }
            float Apart(int a, int b) => (skin[a] - skin[b]).magnitude + (cloth[a] == cloth[b] ? 0f : ClothApart(colours[a], colours[b]));
            var chosen = new List<int>();
            // (the first: his outfit colours the most worn, his skin the middle of theirs)
            var worn = new Dictionary<string, int>();
            foreach (string c in cloth) worn[c] = worn.TryGetValue(c, out int m) ? m + 1 : 1;
            int first = 0;
            float best = float.MaxValue;
            for (int a = 0; a < n; a++)
            {
                float sum = 0;
                for (int b = 0; b < n; b++) if (cloth[b] == cloth[a]) sum += (skin[a] - skin[b]).magnitude;
                float score = sum - 1000f * worn[cloth[a]];
                if (score < best) { best = score; first = a; }
            }
            chosen.Add(first);
            var near = new float[n];
            for (int a = 0; a < n; a++) near[a] = Apart(a, first);
            while (chosen.Count < DressVariants)
            {
                int far = -1;
                float farthest = 0.08f;
                for (int a = 0; a < n; a++) if (near[a] > farthest) { farthest = near[a]; far = a; }
                if (far < 0) break;
                chosen.Add(far);
                for (int a = 0; a < n; a++) near[a] = Math.Min(near[a], Apart(a, far));
            }
            foreach (int c in chosen) g.Variants.Add(new Variant { Of = g.Men[c], Info = source.Fighter(g.Men[c]) });
            for (int a = 0; a < n; a++)
            {
                int to = 0;
                float d = float.MaxValue;
                for (int c = 0; c < chosen.Count; c++)
                {
                    float e = Apart(a, chosen[c]);
                    if (e < d) { d = e; to = c; }
                }
                g.Variants[to].Men.Add(g.Men[a]);
            }
        }

        /// <summary>His outfit's colours only (crowdview.js crowdShapeKey's other half: the paint, theme and colours the dress key leaves out).</summary>
        private static string ColourKey(DressInputs d) => ColourKey(d, null);

        /// <summary>
        /// How far apart two men's outfit colours are: each colour by its own distance (3 for black to a primary's full, 2 at the most), a word that is no colour 2. (It was 2 for any
        /// difference at all: where every man's coat is a tone of his own, the Ming palettes', a lot was then as good as any other, and a man in an ochre hood wore a green coat.)
        /// </summary>
        public static float ClothApart(Dictionary<string, string> a, Dictionary<string, string> b)
        {
            float far = 0f;
            foreach (KeyValuePair<string, string> one in a) far += b.TryGetValue(one.Key, out string other) ? Colours(one.Value, other) : 2f;
            foreach (string path in b.Keys) if (!a.ContainsKey(path)) far += 2f;
            return far;
        }

        private static float Colours(string a, string b)
        {
            if (a == b) return 0f;
            string x = a.Trim('"'), y = b.Trim('"');
            if (x.Length != 7 || y.Length != 7 || !ColorUtility.TryParseHtmlString(x, out Color p) || !ColorUtility.TryParseHtmlString(y, out Color q)) return 2f;
            return Mathf.Min(2f, 3f * new Vector3(p.r - q.r, p.g - q.g, p.b - q.b).magnitude);
        }

        private static string ColourKey(DressInputs d, Dictionary<string, string> each)
        {
            var leaves = new List<(string path, string kind, string text)>();
            d.Outfit.Leaves("", leaves);
            var o = new StringBuilder();
            foreach ((string path, string kind, string text) in leaves)
                if (path.StartsWith("paint", StringComparison.Ordinal) || path.StartsWith("theme", StringComparison.Ordinal) || path.StartsWith("colors", StringComparison.Ordinal))
                {
                    o.Append(path).Append('=').Append(text).Append(';');
                    if (each != null) each[path] = text;
                }
            return o.ToString();
        }

        /// <summary>One paint of the group made into its meshes and materials; true once the group is done (all made, or failed).</summary>
        private bool Make(DressGroup g)
        {
            var clock = Stopwatch.StartNew();
            bool done = true;
            try
            {
                Made[] made = g.Task.Result;
                int k = g.Uploaded.Count;
                g.Skirt = made[0].Paint.Final.Skirt;
                ArmourSkin dressed = ArmourSkins.Make(made[k].Paint, _armourShader, SplitMeshes.Upload(made[k].Split));
                g.Uploaded.Add(new Skin
                {
                    Near = dressed.Split.Mesh,
                    Far = BodyMeshes.WithArmourStreams(BodyMeshes.Of(made[k].Far, g.Info.Name + " (crowd dress " + k + ", far)", made[k].Far.Colors)),
                    Materials = dressed.Materials,
                    Men = g.Variants[k].Men.ToArray(),
                    Dress = true,
                    Badge = BadgeOf(g.Info),
                });
                g.Vertices += made[k].Paint.Final.Vertices + made[k].Far.Vertices;
                foreach (int i in g.Variants[k].Men)
                {
                    _men[i].DressLot = k;
                    _men[i].TinyColour = made[k].Mean;
                    _men[i].HasTinyColour = true;
                }
                if (g.Uploaded.Count < made.Length) done = false;
                else
                {
                    var grown = new Skin[_skins.Length + g.Uploaded.Count];
                    Array.Copy(_skins, grown, _skins.Length);
                    g.Uploaded.CopyTo(grown, _skins.Length);
                    g.Skin = _skins.Length;
                    _skins = grown;
                    Vertices += g.Vertices;
                    g.Uploaded.Clear();
                }
            }
            catch (Exception e)
            {
                // (a dress the pipeline does not draw yet: its men keep the stand-in, and the summary says why)
                g.Failed = true;
                Exception inner = e is AggregateException a && a.InnerException != null ? a.InnerException : e;
                g.Note = inner.GetType().Name + ": " + inner.Message;
                Undress(g);
                foreach (Skin made in g.Uploaded) DestroySkinMeshes(made);
                g.Uploaded.Clear();
            }
            finally
            {
                g.MakeMs = Math.Max(g.MakeMs, clock.Elapsed.TotalMilliseconds);
                // (the plans are the close body's too)
                if (done && !CloseLofts) foreach (Variant v in g.Variants) v.Plan = null;
            }
            return done;
        }

        /// <summary>
        /// (mac/crowdlooks) A crowd man's stand-in colours, a vertex by its strongest bone (linear rgb): his recorded figure colours as G1's figure wears
        /// them (FigureRenderer: the torso his armour or shirt, the sleeves his shirt, the legs his trousers), his head and neck his skin, his feet his boots.
        /// What he is drawn in while his dress is made, and where the pipeline cannot make it: never the bare mannequin.
        /// </summary>
        public static float[] StandInTint(int[] skinIndex, int vertices, FighterInfo info)
        {
            // (a stand-in is seen only where an outfit cannot be made (Undress): in his army's colour from neck to ankle. In his clothes' own, an ochre vest and a pale
            // robe on a bare body, he looked a naked man)
            Color32 army = info.CornerColour;
            Color torso = LookColor.ToLinear(army), sleeve = LookColor.ToLinear(Scaled(army, 0.85f)), pants = LookColor.ToLinear(Scaled(army, 0.5f)), skin = LookColor.ToLinear(MachineLook.SkinOf(info));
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

        /// <summary>An outfit that cannot be made said by its name: its men wear the stand-in for good.</summary>
        private static void Undress(DressGroup g) =>
            UnityEngine.Debug.LogWarning("[crowd dress] the outfit " + (g.Info?.Dress != null ? g.Info.Dress.Kind + "/" + g.Info.Dress.Design : "of " + (g.Men.Count > 0 ? "man " + g.Men[0] : "nobody")) + " cannot be made (" + g.Note + "): its " + g.Men.Count + " men are drawn in their army's colour");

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

        private static void DestroySkinMeshes(Skin skin)
        {
            Destroy(skin.Near);
            Destroy(skin.Far);
            if (skin.Materials != null) foreach (Material material in skin.Materials) Destroy(material);
            if (skin.Fading != null) foreach (Material material in skin.Fading) Destroy(material);
        }

        private void ReleaseCrowdDress()
        {
            if (_dressFar != null) { Destroy(_dressFar); _dressFar = null; }
            // (the skins are released with the rest, but for a group's paints not yet all made; a build still running finishes into nothing)
            foreach (DressGroup g in _groups)
            {
                foreach (Skin made in g.Uploaded) DestroySkinMeshes(made);
                if (g.Other != null) foreach (Skin made in g.Other) DestroySkinMeshes(made);
                if (g.CloseMaking != null) foreach (Skin made in g.CloseMaking) if (made != null) DestroySkinMeshes(made);
            }
            _groups.Clear();
            _closeRunning = _closeOutfits = 0;
            _closeBytes = 0;
            _closeBuildMs = _closeUploadMs = 0;
            _dressRunning = 0;
        }
    }
}
