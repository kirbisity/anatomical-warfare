using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Hacs.Game.Host;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Viewer;

/// <summary>
/// Pictures and measures of the men of a battle, with no editor: each man as the game dresses him (ArmourPipeline), his head (HeadGeometries) and his skin's own maps (SkinRelief), at rest
/// and as the fight has him (CSharpSim), under one sun, old shape (BodyForm.On false) beside new.
///   view REPO BATTLE.json OUT.png [men=0,1] [views=20,90,200] [pose=rest,fight] [shape=old,new] [px=420] [from=0.9 to=1.8] [crowd] [bare] [clay] [t=1]
/// A row a man and pose, a column a view and shape. Prints each man's girths.
/// </summary>
public static class BodyView
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;

    private sealed class Log : UnityEngine.ILogHandler
    {
        public void LogFormat(UnityEngine.LogType type, UnityEngine.Object context, string format, params object[] args) => Console.WriteLine(type + ": " + string.Format(format, args));
        public void LogException(Exception exception, UnityEngine.Object context) => Console.WriteLine(exception);
    }

    private sealed class Solid
    {
        public int Count;
        public double[] P, N;
        public float[] Uv, Lies;
        public int[] I;
        /// <summary>0 body skin, 1 head skin, 2 cloth.</summary>
        public byte[] Kind;
        public float[] Colour;
        public SkinBuild Build;
        public bool Female;
    }

    public static int Main(string[] args)
    {
        UnityEngine.Debug.unityLogger.logHandler = new Log();
        string repo = args[0], battle = File.ReadAllText(args[1]), output = args[2];
        string Opt(string key, string or) { foreach (string a in args) if (a.StartsWith(key + "=")) return a.Substring(key.Length + 1); return or; }
        bool Flag(string key) => Array.IndexOf(args, key) >= 0;
        string hacs = Path.Combine(repo, "unity", "Assets", "Hacs"), resources = Path.Combine(hacs, "Viewer", "Resources"), data = Path.Combine(hacs, "Sim", "Data");
        byte[] baked = File.ReadAllBytes(Path.Combine(resources, "hacs-basebody.bytes"));
        BaseRig[] rigs = BaseRig.Load(baked), crowdRigs = BaseRig.LoadCrowd(baked);
        typeof(BaseRig).GetField("_shared", Hidden).SetValue(null, rigs);
        typeof(BaseRig).GetField("_sharedCrowd", Hidden).SetValue(null, crowdRigs);
        typeof(LoftData).GetField("_shared", Hidden).SetValue(null, LoftData.Read(File.ReadAllBytes(Path.Combine(resources, "hacs-loftdata.bytes"))));
        FaceData faces = FaceData.Load(File.ReadAllBytes(Path.Combine(resources, "hacs-faces.bytes")));
        typeof(FaceData).GetField("_shared", Hidden).SetValue(null, faces);
        typeof(CSharpSim).GetField("_data", Hidden).SetValue(null, new LiveHostData(n => File.ReadAllText(Path.Combine(data, n)), p => File.ReadAllText(Path.Combine(repo, "assets", p))));
        Tables tables = Tables.Load(name => File.ReadAllText(Path.Combine(data, name)));
        var memo = new MemoTables();
        MethodInfo dressOf = typeof(ArmourPipeline).GetMethod("DressOf", Hidden, null, new[] { typeof(DressInputs), typeof(Tables), typeof(MemoTables) }, null);

        if (Flag("kits")) { Kits(repo, resources, rigs[0]); return 0; }
        var sim = new CSharpSim(true, 0);
        sim.StartBout("{\"entry\":{\"mode\":\"custom\",\"still\":\"red\",\"battle\":" + battle + "},\"seed\":1}");
        if (!sim.WaitStatus(120000) || sim.Frames == null || !sim.Frames.HasHeader) { Console.WriteLine("no fight: " + sim.Failure); return 1; }
        double seconds = double.Parse(Opt("t", "1")), clock = 0;
        while (clock < seconds && sim.Failure == null) { sim.Tick(1 / 30.0, 1, clock); sim.WaitStatus(60000); clock += 1 / 30.0; }
        LiveJsFrames fight = sim.Frames;
        FrameBuffer frame = fight.CreateBuffer();
        ((IFrameSource)fight).ReadFrame(fight.FrameCount - 1, frame);

        int[] men = Opt("men", "").Length > 0 ? Opt("men", "").Split(',').Select(int.Parse).ToArray() : Enumerable.Range(0, fight.FighterCount).ToArray();
        double[] views = Opt("views", "20,90,200").Split(',').Select(double.Parse).ToArray();
        string[] poses = Opt("pose", "rest").Split(','), shapes = Opt("shape", "old,new").Split(',');
        int px = int.Parse(Opt("px", "420"));
        double from = double.Parse(Opt("from", "-0.02")), to = double.Parse(Opt("to", "1.85"));
        bool crowd = Flag("crowd"), bare = Flag("bare"), clay = Flag("clay");
        _black = Flag("black");
        double[] probe = Opt("probe", "").Length > 0 ? Opt("probe", "").Split(',').Select(double.Parse).ToArray() : null;
        int w = (int)(px * double.Parse(Opt("wide", "1.0")) / (to - from)), h = px;
        int rows = men.Length * poses.Length, columns = views.Length * shapes.Length;
        var sheet = new byte[rows * h * columns * w * 3];
        int row = 0;
        foreach (int m in men)
        {
            FighterInfo info = fight.Fighter(m);
            BodyRecord body = info.Body;
            bool female = body.Has(BodyRecord.Female);
            BaseRig rig = crowd ? crowdRigs[female ? 1 : 0] : rigs[female ? 1 : 0];
            var dress = (ArmourDress)dressOf.Invoke(null, new object[] { info.Dress, tables, memo });
            var made = new Dictionary<string, (Solid Body, BoneFrame[] Bind, FitFinal Final)>();
            foreach (string shape in shapes)
            {
                BodyForm.On = shape != "old";
                BodyForm.Trace = Flag("trace");
                if (crowd && body.CrowdBase == null) continue;
                // (a crowd man's record is his crowd base's: as BodyRendererCrowdDress has it)
                BodyRecord his = body;
                LoftMesh skin = crowd ? BaseBody.BuildCrowd(body, rig) : BaseBody.Build(body, rig);
                FitFinal final = null;
                if (!bare)
                    try { final = crowd ? CrowdDress(body, dress, rig) : ArmourPipeline.Build(his, dress, rig); }
                    catch (Exception e) { Console.WriteLine("  not dressed: " + e.GetBaseException().Message); }
                SkinBuild build = SkinBuild.Of(ArmourSculpt.SculptTraits(body, dress.MuscleKg, dress.StatureM, dress.Exercise), (body.Base ?? body.CrowdBase).Starve);
                made[shape] = (final != null ? Of(final, build, female) : Of(skin, rig, build, female), skin.BindFrames, final);
                Console.WriteLine((info.Name + " " + shape).PadRight(18) + FormattableString.Invariant($" {(body.Face?.Morph[0] ?? 0) * body.HeightM * body.HeightM:0} kg {body.HeightM * 100:0} cm fat {(body.Face?.Morph[2] ?? 0) * 100:0}% muscle {dress.MuscleKg:0}  ") + (final != null ? final.Indices.Length : skin.Indices.Length) / 3 + " tris  " + Girths(skin, rig, body));
            }
            HeadGeometry head = body.Face?.Cast != null ? HeadGeometries.Build(faces, body.Face, female, body.Lengths[BodyRecord.HeadRadius], painted: false, drawn: true) : null;
            foreach (string pose in poses)
            {
                int column = 0;
                foreach (double view in views)
                    foreach (string shape in shapes)
                    {
                        if (made.TryGetValue(shape, out var man))
                        {
                            BoneFrame[] now = man.Bind;
                            Solid solid = man.Body;
                            if (pose != "rest")
                            {
                                var points = new D3[P.Count];
                                int at = m * FrameBuffer.ParticleFloats;
                                for (int p = 0; p < P.Count; p++) points[p] = new D3(frame.Particles[at + p * 3], frame.Particles[at + p * 3 + 1], SimDrawn.Z(frame.Particles[at + p * 3 + 2]));
                                now = new BoneFrame[Rig.BoneCount];
                                new Rig(body).BoneFrames(points, now);
                                solid = Posed(man.Body, man.Final, man.Bind, now, man.Final == null ? made[shape].Body : null);
                            }
                            var all = new List<Solid> { solid };
                            if (head != null) all.Add(Of(head, now[Rig.Head], body.Lengths[BodyRecord.HeadRadius], female));
                            D3 pelvis = now[Rig.Pelvis].Origin, ahead = now[Rig.Chest].X;
                            double facing = Math.Atan2(ahead.Z, ahead.X);
                            _probe = probe == null || probe[0] < column * w || probe[0] >= (column + 1) * w || probe[1] < row * h || probe[1] >= (row + 1) * h ? -1 : (int)((probe[1] - row * h) * 2) * w * 2 + (int)((probe[0] - column * w) * 2);
                            _rest = man.Body; _final = man.Final;
                            byte[] shot = Draw(all, w * 2, h * 2, view * Math.PI / 180 + facing, new D3(pelvis.X, now[Rig.Neck].Origin.Y - man.Bind[Rig.Neck].Origin.Y, pelvis.Z), from, to, clay);
                            for (int y = 0; y < h; y++)
                                for (int x = 0; x < w; x++)
                                    for (int c = 0; c < 3; c++)
                                    {
                                        int sum = 0;
                                        for (int k = 0; k < 4; k++) sum += shot[((y * 2 + k / 2) * w * 2 + x * 2 + k % 2) * 3 + c];
                                        sheet[((row * h + y) * columns * w + column * w + x) * 3 + c] = (byte)(sum / 4);
                                    }
                        }
                        column++;
                    }
                row++;
            }
        }
        Png(output, sheet, columns * w, rows * h);
        Environment.Exit(0);
        return 0;
    }

    /// <summary>
    /// Which kits the mended body would come through: for each kit modelled on the standard man, his old skin's points that lie under it (the kit within 6 cm straight out of them), how far the
    /// mended skin moves there, and where that is more than the room there was. By the bone each point goes with most, the worst first.
    /// </summary>
    private static void Kits(string repo, string resources, BaseRig rig)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "unity", "dotnet-body", "records.json")));
        System.Text.Json.JsonElement e = doc.RootElement.GetProperty("standard");
        double[] Numbers(string key) => e.GetProperty(key).EnumerateArray().Select(v => v.GetDouble()).ToArray();
        var body = new BodyRecord { Flags = e.GetProperty("flags").GetInt32(), HeightM = e.GetProperty("heightM").GetDouble(), NeckIndex = e.GetProperty("neckIndex").GetDouble(), Base = new BaseRecord() };
        Numbers("lengths").CopyTo(body.Lengths, 0);
        Numbers("segments").CopyTo(body.Segments, 0);
        body.Base.SetScalars(Numbers("scalars"));
        Numbers("rings").CopyTo(body.Base.Rings, 0);
        BodyForm.On = false;
        LoftMesh old = BaseBody.Build(body, rig, null, false);
        BodyForm.On = true;
        LoftMesh mended = BaseBody.Build(body, rig, null, false);
        D3 At(float[] p, int v) => new D3(p[v * 3], p[v * 3 + 1], p[v * 3 + 2]);
        foreach (string path in Directory.GetFiles(Path.Combine(resources, "Armour", "Kits"), "*.near.kit.bytes"))
        {
            KitFile kit = KitFile.Read(File.ReadAllBytes(path), Path.GetFileName(path));
            bool[] hidden = new bool[old.Vertices];
            var regions = new string[old.Vertices];
            Array.Fill(regions, "skin");
            if (kit.Covers.Length > 0) hidden = KitCovers.Inside(old.Positions, regions, old.SkinIndex, old.SkinWeight, old.BindFrames, kit.Covers);
            var cells = new Dictionary<(int, int, int), List<int>>();
            const double Cell = 0.04;
            for (int t = 0; t < kit.Index.Length; t += 3)
            {
                D3 a = At(kit.Position, kit.Index[t]), b = At(kit.Position, kit.Index[t + 1]), c = At(kit.Position, kit.Index[t + 2]);
                for (int x = (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)) / Cell); x <= Math.Floor(Math.Max(a.X, Math.Max(b.X, c.X)) / Cell); x++)
                    for (int y = (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)) / Cell); y <= Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) / Cell); y++)
                        for (int z = (int)Math.Floor(Math.Min(a.Z, Math.Min(b.Z, c.Z)) / Cell); z <= Math.Floor(Math.Max(a.Z, Math.Max(b.Z, c.Z)) / Cell); z++)
                        {
                            if (!cells.TryGetValue((x, y, z), out List<int> list)) cells[(x, y, z)] = list = new List<int>();
                            list.Add(t);
                        }
            }
            var counts = new SortedDictionary<int, (int Under, int Through, double Most, string Part)>();
            for (int v = 0; v < old.Vertices; v++)
            {
                if (hidden[v]) continue;
                D3 p = At(old.Positions, v), n = At(old.Normals, v);
                double room = double.PositiveInfinity;
                string part = "";
                var seen = new HashSet<int>();
                for (double s = 0; s <= 0.06; s += 0.02)
                {
                    D3 q = D3.Add(p, D3.Scale(n, s));
                    for (int k = 0; k < 27; k++)
                        if (cells.TryGetValue(((int)Math.Floor(q.X / Cell) + k % 3 - 1, (int)Math.Floor(q.Y / Cell) + k / 3 % 3 - 1, (int)Math.Floor(q.Z / Cell) + k / 9 - 1), out List<int> list))
                            foreach (int t in list)
                            {
                                if (!seen.Add(t)) continue;
                                D3 a = At(kit.Position, kit.Index[t]), e1 = D3.Sub(At(kit.Position, kit.Index[t + 1]), a), e2 = D3.Sub(At(kit.Position, kit.Index[t + 2]), a), h = D3.Cross(n, e2);
                                double det = D3.Dot(e1, h);
                                if (Math.Abs(det) < 1e-14) continue;
                                D3 off = D3.Sub(p, a), g = D3.Cross(off, e1);
                                double u = D3.Dot(off, h) / det, w = D3.Dot(n, g) / det, far = D3.Dot(e2, g) / det;
                                if (u < 0 || w < 0 || u + w > 1 || far < 0 || far > 0.06 || far >= room) continue;
                                room = far;
                                part = kit.Parts[kit.Part[kit.Index[t]]];
                            }
                }
                if (double.IsInfinity(room)) continue;
                double moved = D3.Dot(D3.Sub(At(mended.Positions, v), p), n);
                int bone = 0;
                double heavy = 0;
                for (int s = v * 4; s < v * 4 + 4; s++) if (old.SkinWeight[s] > heavy) { heavy = old.SkinWeight[s]; bone = old.SkinIndex[s]; }
                counts.TryGetValue(bone, out var had);
                bool through = moved > room - 0.001 && moved > 0.0005;
                counts[bone] = (had.Under + 1, had.Through + (through ? 1 : 0), through && moved - room > had.Most ? moved - room : had.Most, through && moved - room >= had.Most ? part : had.Part);
            }
            Console.WriteLine(Path.GetFileName(path) + " on " + kit.Body);
            foreach (var c in counts) if (c.Value.Through > 0) Console.WriteLine($"   {Rig.Names[c.Key],-10} {c.Value.Through} of {c.Value.Under} points through, by {c.Value.Most * 1000:0} mm at most ({c.Value.Part})");
        }
    }

    private static FitFinal CrowdDress(BodyRecord body, ArmourDress dress, BaseRig rig)
    {
        var his = new BodyRecord { Flags = body.Flags, HeightM = body.HeightM, NeckIndex = body.NeckIndex, BreastplateFrom = body.BreastplateFrom, BreastplateTo = body.BreastplateTo, Base = body.CrowdBase, CrowdBase = body.CrowdBase, Face = body.Face, KitShape = body.KitShape };
        body.Lengths.CopyTo(his.Lengths, 0);
        body.Segments.CopyTo(his.Segments, 0);
        return ArmourPipeline.Build(his, dress, rig, new LoftDetail { Sides = 0.5, Rows = 0.5, Sampling = 3 });
    }

    private static Solid Of(LoftMesh m, BaseRig rig, SkinBuild build, bool female)
    {
        var s = new Solid { Count = m.Vertices, P = m.Positions.Select(v => (double)v).ToArray(), N = m.Normals.Select(v => (double)v).ToArray(), I = m.Indices, Kind = new byte[m.Vertices], Build = build, Female = female, Colour = new float[m.Vertices * 3] };
        return s;
    }

    private static Solid Of(FitFinal f, SkinBuild build, bool female)
    {
        int n = f.Vertices;
        var s = new Solid { Count = n, P = new double[n * 3], N = new double[n * 3], Uv = (float[])f.Uvs.Clone(), I = f.Indices, Kind = new byte[n], Colour = new float[n * 3], Build = build, Female = female };
        for (int k = 0; k < n * 3; k++) { s.P[k] = f.Positions[k]; s.N[k] = f.Normals[k]; }
        bool[] skin = PaintRoles.SkinMask(f.Regions);
        for (int v = 0; v < n; v++)
        {
            s.Kind[v] = (byte)(skin[v] ? 0 : 2);
            if (skin[v]) continue;
            int hash = 17;
            foreach (char c in f.Regions[v]) hash = hash * 31 + c;
            var random = new Random(hash);
            s.Colour[v * 3] = 0.1f + 0.3f * random.NextSingle(); s.Colour[v * 3 + 1] = 0.1f + 0.3f * random.NextSingle(); s.Colour[v * 3 + 2] = 0.15f + 0.35f * random.NextSingle();
        }
        s.Lies = SkinCoords.Even(n, f.Positions, f.Normals, f.Indices, skin, s.Uv);
        return s;
    }

    private static Solid Of(HeadGeometry g, in BoneFrame f, double radius, bool female)
    {
        int n = g.Vertices;
        double scale = HeadRenderer.HeadSize * (1 - HeadRenderer.HeadSmaller), seat = HeadRenderer.HeadSeat * radius;
        var s = new Solid { Count = n, P = new double[n * 3], N = new double[n * 3], I = g.Near.Concat(g.Ears).ToArray(), Kind = new byte[n], Colour = new float[n * 3], Female = female };
        for (int v = 0; v < n; v++)
        {
            double x = g.Positions[v * 3], y = g.Positions[v * 3 + 1], z = g.Positions[v * 3 + 2], a = g.Normals[v * 3], b = g.Normals[v * 3 + 1], c = g.Normals[v * 3 + 2];
            s.P[v * 3] = f.Origin.X + scale * (f.X.X * x + f.Y.X * y + f.Z.X * z) - f.Y.X * seat;
            s.P[v * 3 + 1] = f.Origin.Y + scale * (f.X.Y * x + f.Y.Y * y + f.Z.Y * z) - f.Y.Y * seat;
            s.P[v * 3 + 2] = f.Origin.Z + scale * (f.X.Z * x + f.Y.Z * y + f.Z.Z * z) - f.Y.Z * seat;
            // (the skirt's lower part takes the neck's normal, as the shader has it)
            LatticeHead l = g.Skull;
            if (v < g.SkullVertices && l.SkirtShares != null)
            {
                double u = Math.Min(1, Math.Max(0, (l.SkirtShares[v] - 0.4) / 0.6));
                u = u * u * (3 - 2 * u);
                if (l.SkirtNeckNormals[v * 3] != 0 || l.SkirtNeckNormals[v * 3 + 1] != 0 || l.SkirtNeckNormals[v * 3 + 2] != 0)
                {
                    a += (l.SkirtNeckNormals[v * 3] - a) * u; b += (l.SkirtNeckNormals[v * 3 + 1] - b) * u; c += (l.SkirtNeckNormals[v * 3 + 2] - c) * u;
                }
            }
            s.N[v * 3] = f.X.X * a + f.Y.X * b + f.Z.X * c; s.N[v * 3 + 1] = f.X.Y * a + f.Y.Y * b + f.Z.Y * c; s.N[v * 3 + 2] = f.X.Z * a + f.Y.Z * b + f.Z.Z * c;
            s.Kind[v] = 1;
        }
        return s;
    }

    private static Solid Posed(Solid rest, FitFinal f, BoneFrame[] bind, BoneFrame[] now, Solid bare)
    {
        var m = new float[Rig.BoneCount * Skinning.Floats];
        Skinning.BoneMatrices(now, Skinning.Inverses(bind), m, 0, new double[32]);
        if (f == null) return rest;
        if (f.Skirt != null)
        {
            var maps = new Affine[Rig.BoneCount + SkirtBones.Count];
            for (int b = 0; b < Rig.BoneCount; b++) maps[b] = Affine.Of(m, b * Skinning.Floats);
            f.Skirt.Pose(now, new KitAir { GroundY = double.NegativeInfinity }, new KitSwing(SkirtBones.Count, false), 1, maps);
            Array.Resize(ref m, maps.Length * Skinning.Floats);
            for (int b = Rig.BoneCount; b < maps.Length; b++)
                for (int c = 0; c < 4; c++)
                {
                    D3 v = c == 0 ? maps[b].X : c == 1 ? maps[b].Y : c == 2 ? maps[b].Z : maps[b].T;
                    int to = b * Skinning.Floats + c * 4;
                    m[to] = (float)v.X; m[to + 1] = (float)v.Y; m[to + 2] = (float)v.Z;
                }
        }
        var o = new Solid { Count = rest.Count, P = new double[rest.Count * 3], N = new double[rest.Count * 3], Uv = rest.Uv, Lies = (float[])rest.Lies?.Clone(), I = rest.I, Kind = rest.Kind, Colour = rest.Colour, Build = rest.Build, Female = rest.Female };
        for (int v = 0; v < rest.Count; v++)
        {
            double lx = 0, ly = 0, lz = 0;
            for (int s = v * 4; s < v * 4 + 4; s++)
            {
                double w = f.SkinWeight[s];
                if (w == 0) continue;
                Affine a = Affine.Of(m, f.SkinIndex[s] * Skinning.Floats);
                double x = rest.P[v * 3], y = rest.P[v * 3 + 1], z = rest.P[v * 3 + 2];
                o.P[v * 3] += w * (a.X.X * x + a.Y.X * y + a.Z.X * z + a.T.X);
                o.P[v * 3 + 1] += w * (a.X.Y * x + a.Y.Y * y + a.Z.Y * z + a.T.Y);
                o.P[v * 3 + 2] += w * (a.X.Z * x + a.Y.Z * y + a.Z.Z * z + a.T.Z);
                x = rest.N[v * 3]; y = rest.N[v * 3 + 1]; z = rest.N[v * 3 + 2];
                o.N[v * 3] += w * (a.X.X * x + a.Y.X * y + a.Z.X * z);
                o.N[v * 3 + 1] += w * (a.X.Y * x + a.Y.Y * y + a.Z.Y * z);
                o.N[v * 3 + 2] += w * (a.X.Z * x + a.Y.Z * y + a.Z.Z * z);
                if (o.Lies == null) continue;
                x = rest.Lies[v * 4]; y = rest.Lies[v * 4 + 1]; z = rest.Lies[v * 4 + 2];
                lx += w * (a.X.X * x + a.Y.X * y + a.Z.X * z); ly += w * (a.X.Y * x + a.Y.Y * y + a.Z.Y * z); lz += w * (a.X.Z * x + a.Y.Z * y + a.Z.Z * z);
            }
            if (o.Lies != null) { o.Lies[v * 4] = (float)lx; o.Lies[v * 4 + 1] = (float)ly; o.Lies[v * 4 + 2] = (float)lz; }
        }
        return o;
    }

    // ---------------------------------------------------------------------------------------------------------------- the measures

    /// <summary>A tape round the bare skin at rest: neck (its least), shoulders' breadth, chest, waist (least), seat, upper arm, forearm, thigh, knee, calf, ankle (cm).</summary>
    private static string Girths(LoftMesh m, BaseRig rig, BodyRecord body)
    {
        double h = body.HeightM;
        string Name(int v) => BaseRig.Names[rig.RenderPart[v]];
        double Cut(Func<int, bool> of, D3 a, D3 axis)
        {
            // the plane's own section: where the triangles' sides cross it
            var ring = new List<double>();
            D3 u = D3.Normalize(D3.Cross(axis, Math.Abs(axis.Y) < 0.9 ? D3.UnitY : D3.UnitX)), v2 = D3.Cross(axis, u);
            for (int t = 0; t < m.Indices.Length; t += 3)
            {
                if (!of(m.Indices[t]) || !of(m.Indices[t + 1]) || !of(m.Indices[t + 2])) continue;
                for (int k = 0; k < 3; k++)
                {
                    int i = m.Indices[t + k], j = m.Indices[t + (k + 1) % 3];
                    D3 p = D3.Sub(new D3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]), a), q = D3.Sub(new D3(m.Positions[j * 3], m.Positions[j * 3 + 1], m.Positions[j * 3 + 2]), a);
                    double dp = D3.Dot(p, axis), dq = D3.Dot(q, axis);
                    if (dp * dq > 0 || dp == dq) continue;
                    D3 c = D3.Add(p, D3.Scale(D3.Sub(q, p), dp / (dp - dq)));
                    ring.Add(D3.Dot(c, u)); ring.Add(D3.Dot(c, v2));
                }
            }
            return ring.Count < 8 ? double.NaN : BodyForm.HullGirth(ring) * 100;
        }
        bool NotArm(int v) => !Name(v).Contains("pper") && !Name(v).Contains("ore");
        double Least(double a, double b, Func<int, bool> of) { double l = double.MaxValue; for (double y = a; y <= b; y += 0.005) { double g = Cut(of, new D3(0, y * h, 0), D3.UnitY); if (g < l) l = g; } return l; }
        double Most(double a, double b, Func<int, bool> of) { double l = 0; for (double y = a; y <= b; y += 0.005) { double g = Cut(of, new D3(0, y * h, 0), D3.UnitY); if (g > l) l = g; } return l; }
        double Limb(int from, int to, double lo, double hi, int part, bool most)
        {
            D3 a = m.BindFrames[from].Origin, b = to < 0 ? m.BindFrames[from].End : m.BindFrames[to].Origin, axis = D3.Normalize(D3.Sub(b, a));
            double best = most ? 0 : double.MaxValue;
            for (double t = lo; t <= hi; t += 0.02)
            {
                double g = Cut(v => rig.RenderPart[v] == part || (part == BaseRig.LFore && rig.RenderPart[v] == BaseRig.LUpper) || (part == BaseRig.LUpper && rig.RenderPart[v] == BaseRig.LFore) || (part == BaseRig.LShin && rig.RenderPart[v] == BaseRig.LThigh) || (part == BaseRig.LThigh && rig.RenderPart[v] == BaseRig.LShin), D3.Add(a, D3.Scale(D3.Sub(b, a), t)), axis);
                if (!double.IsNaN(g)) best = most ? Math.Max(best, g) : Math.Min(best, g);
            }
            return best;
        }
        double wide = 0;
        for (int v = 0; v < m.Vertices; v++) if (m.Positions[v * 3 + 1] > 0.72 * h) wide = Math.Max(wide, Math.Abs(m.Positions[v * 3 + 2]) * 200);
        D3 neck = m.BindFrames[Rig.Neck].Origin, skull = m.BindFrames[Rig.Head].Origin, up = D3.Normalize(D3.Sub(skull, neck));
        double neckLeast = double.MaxValue;
        for (double t = 0.2; t <= 0.7; t += 0.05) { double g = Cut(v => NotArm(v), D3.Add(neck, D3.Scale(D3.Sub(skull, neck), t)), up); if (g < neckLeast) neckLeast = g; }
        bool LeftLeg(int v) => m.Positions[v * 3 + 2] > 0;
        return FormattableString.Invariant($"neck {neckLeast:0.0} (his {(body.Base ?? body.CrowdBase).NeckGirth * 100:0.0}) shoulders {wide:0.0} chest {Most(0.70, 0.76, NotArm):0.0} waist {Least(0.57, 0.66, NotArm):0.0} seat {Most(0.48, 0.54, NotArm):0.0} arm {Limb(Rig.LUpperArm, Rig.LForearm, 0.45, 0.7, BaseRig.LUpper, true):0.0} elbow {Limb(Rig.LUpperArm, Rig.LForearm, 0.85, 1.0, BaseRig.LUpper, false):0.0} fore {Limb(Rig.LForearm, -1, 0.1, 0.5, BaseRig.LFore, true):0.0} wrist {Limb(Rig.LForearm, -1, 0.6, 1.0, BaseRig.LFore, false):0.0} thigh {Limb(Rig.LThigh, Rig.LShin, 0.25, 0.3, BaseRig.LThigh, true):0.0}/{Limb(Rig.LThigh, Rig.LShin, 0.5, 0.52, BaseRig.LThigh, true):0.0} knee {Limb(Rig.LThigh, Rig.LShin, 0.95, 1.0, BaseRig.LThigh, false):0.0} calf {Limb(Rig.LShin, Rig.LFoot, 0.15, 0.5, BaseRig.LShin, true):0.0} ankle {Limb(Rig.LShin, Rig.LFoot, 0.6, 0.98, BaseRig.LShin, false):0.0}");
    }

    // ---------------------------------------------------------------------------------------------------------------- the picture

    private static bool _black;
    private static int _probe = -1;
    private static Solid _rest;
    private static FitFinal _final;

    private static byte[] Draw(List<Solid> all, int w, int h, double yaw, D3 centre, double from, double to, bool clay)
    {
        var image = new byte[w * h * 3];
        var depth = new double[w * h];
        for (int k = 0; k < image.Length; k++) image[k] = 118;
        // the camera: 7 m off at the picture's middle height, to the man's own front by yaw
        double mid = (from + to) / 2, far = 7;
        D3 back = new D3(Math.Cos(yaw), 0, Math.Sin(yaw)), right = new D3(Math.Sin(yaw), 0, -Math.Cos(yaw)), up = D3.UnitY, eye = D3.Add(new D3(centre.X, mid + centre.Y, centre.Z), D3.Scale(back, far));
        D3 sun = D3.Normalize(D3.Add(D3.Add(D3.Scale(right, -0.75), D3.Scale(up, 0.6)), D3.Scale(back, 0.5)));
        double focal = h / (to - from) * far;
        foreach (Solid s in all)
        {
            SkinRelief.Maps maps = s.Uv != null ? SkinRelief.Of(s.Female).Result : null;
            var x = new double[s.Count]; var y = new double[s.Count]; var z = new double[s.Count];
            for (int v = 0; v < s.Count; v++)
            {
                D3 d = D3.Sub(new D3(s.P[v * 3], s.P[v * 3 + 1], s.P[v * 3 + 2]), eye);
                double off = -D3.Dot(d, back);
                x[v] = w / 2.0 + D3.Dot(d, right) * focal / off; y[v] = h / 2.0 - D3.Dot(d, up) * focal / off; z[v] = 1 / off;
            }
            for (int t = 0; t < s.I.Length; t += 3)
            {
                int a = s.I[t], b = s.I[t + 1], c = s.I[t + 2];
                double det = (x[b] - x[a]) * (y[c] - y[a]) - (x[c] - x[a]) * (y[b] - y[a]);
                if (Math.Abs(det) < 1e-9) continue;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(x[a], Math.Min(x[b], x[c])))), x1 = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(x[a], Math.Max(x[b], x[c]))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(y[a], Math.Min(y[b], y[c])))), y1 = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(y[a], Math.Max(y[b], y[c]))));
                for (int j = y0; j <= y1; j++)
                    for (int i = x0; i <= x1; i++)
                    {
                        double u = ((i + 0.5 - x[a]) * (y[c] - y[a]) - (x[c] - x[a]) * (j + 0.5 - y[a])) / det, v = ((x[b] - x[a]) * (j + 0.5 - y[a]) - (i + 0.5 - x[a]) * (y[b] - y[a])) / det, q = 1 - u - v;
                        if (u < -1e-6 || v < -1e-6 || q < -1e-6) continue;
                        double near = q * z[a] + u * z[b] + v * z[c];
                        int at = j * w + i;
                        if (near <= depth[at]) continue;
                        depth[at] = near;
                        if (at == _probe)
                            Console.WriteLine("  probe: " + (s.Kind[a] == 1 ? "head" : _final?.Regions[a] + " " + string.Join(" ", new[] { a, b, c }.Select(k => FormattableString.Invariant($"{k} rest ({_rest.P[k * 3]:0.000} {_rest.P[k * 3 + 1]:0.000} {_rest.P[k * 3 + 2]:0.000}) bones {string.Join("/", Enumerable.Range(k * 4, 4).Where(e => _final.SkinWeight[e] > 0.02).Select(e => _final.SkinIndex[e] + ":" + _final.SkinWeight[e].ToString("0.00")))}")))));
                        Shade(s, maps, a, b, c, q, u, v, sun, back, clay, image, at * 3);
                    }
            }
        }
        return image;
    }

    private static void Shade(Solid s, SkinRelief.Maps maps, int a, int b, int c, double q, double u, double v, D3 sun, D3 eye, bool clay, byte[] image, int to)
    {
        double Mix(double[] k, int i) => k[a * 3 + i] * q + k[b * 3 + i] * u + k[c * 3 + i] * v;
        if (_black) { image[to] = image[to + 1] = image[to + 2] = 12; return; }
        D3 n = D3.Normalize(new D3(Mix(s.N, 0), Mix(s.N, 1), Mix(s.N, 2)));
        // (an inside seen: dark, so a hole is plain)
        bool inside = D3.Dot(n, eye) < -0.25;
        double hollow = 0, proud = 0;
        D3 gloss = n;
        byte kind = s.Kind[a];
        if (!clay && kind == 0 && maps != null && s.Lies != null)
        {
            double Float(float[] k, int per, int i) => k[a * per + i] * q + k[b * per + i] * u + k[c * per + i] * v;
            double mu = Float(s.Uv, 2, 0), mv = Float(s.Uv, 2, 1);
            int region = mu * 1024 > 512 ? 1 + (int)Math.Min(3, Math.Max(0, (mu * 1024 - 512) / 128)) : 0;
            double muscle = s.Build.Muscle[region], bone = s.Build.Bone[region];
            double fx = Math.Min(1022.99, Math.Max(0, mu * 1024 - 0.5)), fy = Math.Min(510.99, Math.Max(0, mv * 512 - 0.5));
            int ix = (int)fx, iy = (int)fy;
            double ax = fx - ix, ay = fy - iy;
            double Slope(int k) { double S(int dx, int dy) => maps.Slopes[((iy + dy) * 1024 + ix + dx) * 4 + k]; return (S(0, 0) * (1 - ax) + S(1, 0) * ax) * (1 - ay) + (S(0, 1) * (1 - ax) + S(1, 1) * ax) * ay; }
            double Form(int k) { double S(int dx, int dy) => maps.Form[((iy + dy) * 1024 + ix + dx) * 4 + k] / 255.0; return (S(0, 0) * (1 - ax) + S(1, 0) * ax) * (1 - ay) + (S(0, 1) * (1 - ax) + S(1, 1) * ax) * ay; }
            double rx = (Slope(0) * muscle + Slope(2) * bone) * 0.001 * 1024 * MapScale, ry = (Slope(1) * muscle + Slope(3) * bone) * 0.001 * 512 * MapScale;
            var lies = new D3(Float(s.Lies, 4, 0), Float(s.Lies, 4, 1), Float(s.Lies, 4, 2));
            D3 slope = D3.Add(D3.Scale(lies, rx), D3.Scale(D3.Cross(n, lies), ry * Float(s.Lies, 4, 3)));
            slope = D3.Sub(slope, D3.Scale(n, D3.Dot(n, slope)));
            double soft = 1 / Math.Sqrt(1 + D3.Dot(slope, slope) / 0.5625);
            gloss = D3.Normalize(D3.Sub(n, D3.Scale(slope, 1.3 * soft)));
            n = D3.Normalize(D3.Sub(n, D3.Scale(slope, soft)));
            double stands = Math.Max(-1, Math.Min(1, (Form(0) * 2 - 1.004) * muscle + (Form(1) * 2 - 1.004) * bone));
            hollow = Math.Max(0, -stands); proud = Math.Max(0, stands);
        }
        double[] albedo = clay ? new[] { 0.45, 0.45, 0.45 } : kind == 2 ? new double[] { s.Colour[a * 3], s.Colour[a * 3 + 1], s.Colour[a * 3 + 2] } : new[] { 0.36, 0.20, 0.125 };
        double nl = D3.Dot(n, sun);
        var half = D3.Normalize(D3.Add(sun, eye));
        double shine = kind == 2 || clay ? 0 : (0.6 + 0.5 * proud) * (1 - 0.9 * hollow) * 0.16 * Math.Pow(Math.Max(0, D3.Dot(gloss, half)), 22) * Math.Max(0, nl);
        for (int k = 0; k < 3; k++)
        {
            double wrap = kind == 2 || clay ? 0.1 : k == 0 ? 0.45 : k == 1 ? 0.21 : 0.13;
            double light = 1.35 * Math.Pow(Math.Max(0, (nl + wrap) / (1 + wrap)), 1 + wrap) + (0.30 + 0.16 * n.Y) * (1 - 0.55 * hollow) * (k == 2 ? 1.12 : 1);
            double deep = 1 - hollow * 0.6 * (1 - (k == 0 ? 0.74 : k == 1 ? 0.62 : 0.58));
            double colour = albedo[k] * deep * light + shine;
            if (inside) colour = k == 2 ? 0.35 : 0.02;
            image[to + k] = (byte)(255 * Math.Pow(Math.Min(1, colour / (1 + 0.15 * colour)), 1 / 2.2));
        }
    }

    private const double MapScale = 1.0;

    private static void Png(string path, byte[] rgb, int w, int h)
    {
        using FileStream file = File.Create(path);
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        void Chunk(string name, byte[] data)
        {
            byte[] Big(uint v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
            var body = System.Text.Encoding.ASCII.GetBytes(name).Concat(data).ToArray();
            uint crc = 0xffffffff;
            foreach (byte b in body) { crc ^= b; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320 : crc >> 1; }
            file.Write(Big((uint)data.Length)); file.Write(body); file.Write(Big(crc ^ 0xffffffff));
        }
        byte[] Int(int v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
        Chunk("IHDR", Int(w).Concat(Int(h)).Concat(new byte[] { 8, 2, 0, 0, 0 }).ToArray());
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Fastest, true))
            for (int y = 0; y < h; y++) { z.WriteByte(0); z.Write(rgb, y * w * 3, w * 3); }
        Chunk("IDAT", packed.ToArray());
        Chunk("IEND", Array.Empty<byte>());
    }
}
