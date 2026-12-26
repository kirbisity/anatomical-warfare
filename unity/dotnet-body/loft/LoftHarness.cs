using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using Hacs.Sim.Foundation;
using Hacs.Viewer;

/// <summary>
/// The C# loft outside Unity: each man of dressed.json (dump_dressed.mjs) dressed by ArmourPipeline.Build, once with BodyForm off and once on, written as
/// JSON (positions, indices, regions, bones, weights, bind) for the offline pictures and measures. HACS_UNITY_DLLS: folders to find Unity's assemblies in (;).
/// </summary>
public static class LoftHarness
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;

    public static int Main(string[] args)
    {
        string[] folders = (Environment.GetEnvironmentVariable("HACS_UNITY_DLLS") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            foreach (string folder in folders)
            {
                string path = Path.Combine(folder, name.Name + ".dll");
                if (File.Exists(path)) return context.LoadFromAssemblyPath(path);
            }
            return null;
        };
        return Run(args);
    }

    private static int Run(string[] args)
    {
        string assets = args[0], dressed = args[1], outDir = args[2];
        Directory.CreateDirectory(outDir);
        // Unity's reads, put in
        typeof(LoftData).GetField("_shared", Hidden).SetValue(null, LoftData.Read(File.ReadAllBytes(Path.Combine(assets, "Hacs", "Viewer", "Resources", "hacs-loftdata.bytes"))));
        string data = Path.Combine(assets, "Hacs", "Sim", "Data");
        Hacs.Sim.Engine.Tables tables = Hacs.Sim.Engine.Tables.Load(name => File.ReadAllText(Path.Combine(data, name)));
        var memo = new Hacs.Sim.Engine.MemoTables();
        byte[] baked = File.ReadAllBytes(Path.Combine(assets, "Hacs", "Viewer", "Resources", "hacs-basebody.bytes"));
        BaseRig[] rigs = BaseRig.Load(baked);
        BaseRig[] crowdRigs = BaseRig.LoadCrowd(baked);
        var crowdDetail = new LoftDetail { Sides = 0.5, Rows = 0.5, Sampling = 3 };
        MethodInfo dressOf = typeof(ArmourPipeline).GetMethod("DressOf", Hidden, null, new[] { typeof(DressInputs), typeof(Hacs.Sim.Engine.Tables), typeof(Hacs.Sim.Engine.MemoTables) }, null);

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(dressed));
        var bare = new HashSet<string>();
        // (the poses to show him in: dump_body.mjs's, bodies.<build>.poses.<pose>, the 17 bones' frames; none given: standing only)
        using JsonDocument poses = args.Length > 3 ? JsonDocument.Parse(File.ReadAllText(args[3])) : null;
        foreach (JsonProperty man in doc.RootElement.EnumerateObject())
        {
            JsonElement e = man.Value;
            double[] Numbers(string key)
            {
                var list = new List<double>();
                foreach (JsonElement v in e.GetProperty(key).EnumerateArray()) list.Add(v.GetDouble());
                return list.ToArray();
            }
            var body = new BodyRecord { Flags = e.GetProperty("flags").GetInt32(), HeightM = e.GetProperty("heightM").GetDouble(), NeckIndex = e.GetProperty("neckIndex").GetDouble(), Base = new BaseRecord() };
            double[] plate = Numbers("breastplate");
            body.BreastplateFrom = plate[0]; body.BreastplateTo = plate[1];
            Numbers("lengths").CopyTo(body.Lengths, 0);
            Numbers("segments").CopyTo(body.Segments, 0);
            body.Base.SetScalars(Numbers("scalars"));
            Numbers("rings").CopyTo(body.Base.Rings, 0);
            int at = 0;
            DressInputs inputs = DressInputs.Read(Convert.FromBase64String(e.GetProperty("dress").GetString()), ref at);
            string file = man.Name.Replace(':', '-');
            var crowdBody = new BodyRecord { Flags = body.Flags, HeightM = body.HeightM, NeckIndex = body.NeckIndex, BreastplateFrom = body.BreastplateFrom, BreastplateTo = body.BreastplateTo, Base = new BaseRecord() };
            body.Lengths.CopyTo(crowdBody.Lengths, 0);
            body.Segments.CopyTo(crowdBody.Segments, 0);
            crowdBody.Base.SetScalars(Numbers("crowdScalars"));
            Numbers("crowdRings").CopyTo(crowdBody.Base.Rings, 0);
            crowdBody.CrowdBase = crowdBody.Base;
            int female = body.Has(BodyRecord.Female) ? 1 : 0;
            // (the bare skins, once a build: his own, the crowd's base mesh, and the plain low loft)
            string build = man.Name.Split(':')[2];
            if (bare.Add(build))
                foreach (string kind in new[] { "near", "crowd", "plain" })
                foreach (bool mended in new[] { false, true })
                {
                    BodyForm.On = BodyForm.Crowd = BodyForm.Cut = mended;
                    LoftMesh m = kind == "near" ? BaseBody.Build(body, rigs[female], null, true) : kind == "crowd" ? BaseBody.BuildCrowd(crowdBody, crowdRigs[female], null, true) : LoftBody.Build(body, true);
                    var regions = new string[m.Vertices];
                    Array.Fill(regions, "skin");
                    var skin = new FitFinal { Vertices = m.Vertices, Positions = m.Positions, Indices = m.Indices, Regions = regions, SkinIndex = m.SkinIndex, SkinWeight = m.SkinWeight };
                    var shown = new Dictionary<string, double[]>();
                    if (poses != null && poses.RootElement.GetProperty("bodies").TryGetProperty(build, out JsonElement its))
                        foreach (JsonProperty pose in its.GetProperty("poses").EnumerateObject()) shown[pose.Name] = Posed(skin, m.BindFrames, Frames(pose.Value));
                    Write(Path.Combine(outDir, "bare-" + build + "-" + kind + (mended ? "-mended" : "-old") + ".json"), skin, m.BindFrames, shown);
                }
            foreach (bool crowd in new[] { false, true })
            foreach (bool mended in new[] { false, true })
            {
                BodyForm.On = BodyForm.Crowd = BodyForm.Cut = mended;
                string name = file + (crowd ? "-crowd" : "") + (mended ? "-mended" : "-old");
                try
                {
                    var dress = (ArmourDress)dressOf.Invoke(null, new object[] { inputs, tables, memo });
                    FitFinal final = crowd ? ArmourPipeline.Build(crowdBody, dress, crowdRigs[female], crowdDetail) : ArmourPipeline.Build(body, dress, rigs[female]);
                    BoneFrame[] bind = crowd ? BaseBody.BuildCrowd(crowdBody, crowdRigs[female], null, true).BindFrames : BaseBody.Build(body, rigs[female], null, true).BindFrames;
                    var posed = new Dictionary<string, double[]>();
                    if (poses != null && poses.RootElement.GetProperty("bodies").TryGetProperty(man.Name.Split(':')[2], out JsonElement his))
                        foreach (JsonProperty pose in his.GetProperty("poses").EnumerateObject()) posed[pose.Name] = Posed(final, bind, Frames(pose.Value));
                    Write(Path.Combine(outDir, name + ".json"), final, bind, posed);
                    Console.WriteLine(name + " " + final.Vertices + " points, " + final.Indices.Length / 3 + " triangles" + (final.Skirt != null ? ", skirt bones" : ""));
                }
                catch (Exception error)
                {
                    Exception inner = error is TargetInvocationException && error.InnerException != null ? error.InnerException : error;
                    while (inner is TypeInitializationException && inner.InnerException != null) inner = inner.InnerException;
                    Console.WriteLine(name + ": " + inner.GetType().Name + ": " + inner.Message + "\n" + inner.StackTrace);
                }
            }
        }
        return 0;
    }

    private static readonly int[] EndAt = { Rig.Spine, Rig.Chest, Rig.Neck, Rig.Head, -1, Rig.LUpperArm, Rig.LForearm, -1, Rig.RUpperArm, Rig.RForearm, -1, Rig.LShin, Rig.LFoot, -1, Rig.RShin, Rig.RFoot, -1 };

    /// <summary>The 17 bones' frames of a pose (each x, y, z, origin, flat or in rows); a bone's end is the next one's origin.</summary>
    private static BoneFrame[] Frames(JsonElement e)
    {
        var n = new List<double>();
        foreach (JsonElement v in e.EnumerateArray())
            if (v.ValueKind == JsonValueKind.Array) foreach (JsonElement w in v.EnumerateArray()) n.Add(w.GetDouble());
            else n.Add(v.GetDouble());
        var frames = new BoneFrame[Rig.BoneCount];
        for (int b = 0; b < frames.Length; b++)
        {
            int k = b * 12;
            frames[b] = new BoneFrame { X = new D3(n[k], n[k + 1], n[k + 2]), Y = new D3(n[k + 3], n[k + 4], n[k + 5]), Z = new D3(n[k + 6], n[k + 7], n[k + 8]), Origin = new D3(n[k + 9], n[k + 10], n[k + 11]) };
        }
        for (int b = 0; b < frames.Length; b++) frames[b].End = EndAt[b] >= 0 ? frames[EndAt[b]].Origin : D3.Add(frames[b].Origin, D3.Scale(frames[b].Y, 0.1));
        return frames;
    }

    /// <summary>The dressed man's points in a pose, his skirts hung as they hang on a man standing still in it (as the viewer's tests pose him, SeamSight.Posed).</summary>
    private static double[] Posed(FitFinal f, BoneFrame[] bind, BoneFrame[] now)
    {
        var m = new float[Rig.BoneCount * Skinning.Floats];
        Skinning.BoneMatrices(now, Skinning.Inverses(bind), m, 0, new double[32]);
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
        var o = new double[f.Vertices * 3];
        for (int v = 0; v < f.Vertices; v++)
        {
            var p = new D3(f.Positions[v * 3], f.Positions[v * 3 + 1], f.Positions[v * 3 + 2]);
            for (int s = v * 4; s < v * 4 + 4; s++)
            {
                double w = f.SkinWeight[s];
                if (w == 0) continue;
                Affine a = Affine.Of(m, f.SkinIndex[s] * Skinning.Floats);
                o[v * 3] += w * (a.X.X * p.X + a.Y.X * p.Y + a.Z.X * p.Z + a.T.X);
                o[v * 3 + 1] += w * (a.X.Y * p.X + a.Y.Y * p.Y + a.Z.Y * p.Z + a.T.Y);
                o[v * 3 + 2] += w * (a.X.Z * p.X + a.Y.Z * p.Y + a.Z.Z * p.Z + a.T.Z);
            }
        }
        return o;
    }

    private static void Write(string path, FitFinal m, BoneFrame[] bind, Dictionary<string, double[]> posed)
    {
        CultureInfo inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder("{\"positions\":[");
        for (int i = 0; i < m.Vertices * 3; i++) sb.Append(i > 0 ? "," : "").Append(((double)m.Positions[i]).ToString("F6", inv));
        sb.Append("],\"indices\":[").Append(string.Join(",", m.Indices));
        sb.Append("],\"regions\":[");
        for (int i = 0; i < m.Vertices; i++) sb.Append(i > 0 ? ",\"" : "\"").Append(m.Regions[i]).Append('"');
        sb.Append("],\"bones\":[").Append(string.Join(",", m.SkinIndex));
        sb.Append("],\"weights\":[");
        for (int i = 0; i < m.Vertices * 4; i++) sb.Append(i > 0 ? "," : "").Append(m.SkinWeight[i].ToString("F4", inv));
        sb.Append("],\"bind\":[");
        for (int b = 0; b < bind.Length; b++)
        {
            BoneFrame f = bind[b];
            double[] row = { f.X.X, f.X.Y, f.X.Z, f.Y.X, f.Y.Y, f.Y.Z, f.Z.X, f.Z.Y, f.Z.Z, f.Origin.X, f.Origin.Y, f.Origin.Z };
            sb.Append(b > 0 ? ",[" : "[");
            for (int k = 0; k < 12; k++) sb.Append(k > 0 ? "," : "").Append(row[k].ToString("F6", inv));
            sb.Append("]");
        }
        sb.Append("],\"posed\":{");
        bool first = true;
        foreach (KeyValuePair<string, double[]> pose in posed)
        {
            sb.Append(first ? "\"" : ",\"").Append(pose.Key).Append("\":[");
            for (int i = 0; i < pose.Value.Length; i++) sb.Append(i > 0 ? "," : "").Append(pose.Value[i].ToString("F5", inv));
            sb.Append("]");
            first = false;
        }
        sb.Append("}}");
        File.WriteAllText(path, sb.ToString());
    }
}
