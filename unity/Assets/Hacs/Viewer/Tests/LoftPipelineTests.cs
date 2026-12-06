using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The lofted armour as one pipeline (<see cref="ArmourPipeline"/>: record -> build -> fit -> finish), for the duel's two men, against the JS
    /// (Tests/Golden/loftarmour.json, loftfit.json): the LOFT table the fit reads is the build's own; the build's mesh is what the fit was given,
    /// and its skin parts' closures answer what the JS's answered (every question of the golden's oracle); and from the pilot replay alone (its
    /// body, BASE, FACE and dress records) the final arrays are the JS's.
    /// </summary>
    public class LoftPipelineTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static GFit _fit;
        private static GArm _arm;
        private static LoftArmourGolden _build;
        private static BaseRig[] _rigs;

        private static void Load()
        {
            if (_fit != null) return;
            _rigs = BaseRig.Load(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-basebody.bytes")));
            string arm = File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "loftarmour.json"));
            _arm = JsonUtility.FromJson<GArm>(arm);
            _build = JsonUtility.FromJson<LoftArmourGolden>(arm);
            _fit = JsonUtility.FromJson<GFit>(File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "loftfit.json")));
        }

        private static long Bits(double v) => BitConverter.DoubleToInt64Bits(v);

        private static double Gap(double a, double b) => double.IsNaN(a) && double.IsNaN(b) ? 0 : double.IsNaN(a) || double.IsNaN(b) ? double.PositiveInfinity : Math.Abs(a - b);

        [Test]
        public void TheLoftTableIsTheOneTheGoldenRead()
        {
            Load();
            FitTables want = FitGoldenLoader.Tables(_fit.loft), got = FitTables.FromLoft(LoftData.Shared.Loft);
            int numbers = 0, strings = 0;
            foreach (string path in want.NumberPaths)
            {
                Assert.IsTrue(got.Has(path) || (want.A(path).Length == 0 && got.S(path) != null), "LOFT." + path);
                double[] w = want.A(path);
                if (w.Length == 0) continue;
                double[] g = got.A(path);
                Assert.AreEqual(w.Length, g.Length, "LOFT." + path);
                for (int i = 0; i < w.Length; i++) Assert.AreEqual(Bits(w[i]), Bits(g[i]), "LOFT." + path + "[" + i + "]");
                numbers++;
            }
            foreach (string path in want.StringPaths) { Assert.AreEqual(want.S(path), got.S(path), "LOFT." + path); strings++; }
            Debug.Log($"LoftPipeline LOFT: {numbers} number paths and {strings} string paths as the golden's");
        }

        [Test]
        public void TheBuildGivesTheFitWhatTheJsGaveIt()
        {
            Load();
            FitSpec spec = ArmourPipeline.Spec;
            foreach (GFitBody fb in _fit.bodies)
            {
                GArmBody ab = Array.Find(_arm.bodies, b => b.key == fb.key);
                LoftArmourBody lb = Array.Find(_build.bodies, b => b.key == fb.key);
                ArmourDress dress = LoftBuildGolden.DressOf(lb);
                ArmourMesh built = ArmourBuild.Pieces(LoftBuildGolden.RecordOf(lb), dress, _rigs[fb.sex == "female" ? 1 : 0]);
                FitMesh got = FitFromBuild.Mesh(built, out FitPart[] parts);
                FitMesh want = FitGoldenLoader.Mesh(fb, ab, _arm.roles);
                string k = fb.key + " ";
                Assert.AreEqual(want.Count, got.Count, k + "vertices");
                Assert.AreEqual(want.Indices, got.Indices, k + "indices");
                Assert.AreEqual(want.Colors, got.Colors, k + "roles");
                Assert.AreEqual(want.BoneMask, got.BoneMask, k + "bone masks");
                Assert.AreEqual(want.BoneChest, got.BoneChest, k + "chest-only");
                Assert.AreEqual(want.Stiff, got.Stiff, k + "stiff");
                Assert.AreEqual(want.Kinds, got.Kinds, k + "kinds");
                Assert.AreEqual(want.RingOf, got.RingOf, k + "ring of each vertex");
                Assert.AreEqual(want.Rings.Length, got.Rings.Length, k + "rings");
                double worst = 0;
                void Near(double a, double b) => worst = Math.Max(worst, Gap(a, b));
                void NearV(D3 a, D3 b) { Near(a.X, b.X); Near(a.Y, b.Y); Near(a.Z, b.Z); }
                for (int i = 0; i < want.Positions.Length; i++) { Near(want.Positions[i], got.Positions[i]); Near(want.WeightPositions[i], got.WeightPositions[i]); }
                for (int i = 0; i < want.Count; i++) { Near(want.RingT[i], got.RingT[i]); Near(want.RingA[i], got.RingA[i]); Near(want.Uvs[i * 2], got.Uvs[i * 2]); Near(want.Uvs[i * 2 + 1], got.Uvs[i * 2 + 1]); }
                for (int i = 0; i < want.Rings.Length; i++)
                {
                    FitRing w = want.Rings[i], g = got.Rings[i];
                    Assert.AreEqual((w.Piece, w.Kind, w.Free, w.Collar, w.Band, w.Over, w.Torn, w.HasAlong), (g.Piece, g.Kind, g.Free, g.Collar, g.Band, g.Over, g.Torn, g.HasAlong), k + "ring " + i);
                    NearV(w.Center, g.Center); NearV(w.DepthAxis, g.DepthAxis); NearV(w.WidthAxis, g.WidthAxis); Near(w.Depth, g.Depth); Near(w.Width, g.Width); Near(w.T, g.T);
                    if (w.HasAlong) NearV(w.Along, g.Along);
                }
                Assert.AreEqual(want.Welds.Count, got.Welds.Count, k + "welds");
                for (int i = 0; i < want.Welds.Count; i++) Assert.AreEqual(want.Welds[i], got.Welds[i], k + "weld " + i);
                Assert.AreEqual(want.Hung.Keys, got.Hung.Keys, k + "hung");
                foreach (int v in want.Hung.Keys) Near(want.Hung[v], got.Hung[v]);
                CollectionAssert.AreEquivalent(want.Held, got.Held, k + "held");
                Assert.AreEqual(want.BodyFall.Keys, got.BodyFall.Keys, k + "bodyFall");
                foreach (int b in want.BodyFall.Keys) for (int i = 0; i < 3; i++) Near(want.BodyFall[b][i], got.BodyFall[b][i]);
                Assert.AreEqual(want.WornTiles, got.WornTiles, k + "worn tiles");
                Assert.AreEqual(want.CoverOrder, got.CoverOrder, k + "cover");
                foreach (string covered in want.CoverOrder)
                {
                    Assert.AreEqual(want.Cover[covered].Count, got.Cover[covered].Count, k + "cover " + covered);
                    for (int i = 0; i < want.Cover[covered].Count; i++) { Near(want.Cover[covered][i][0], got.Cover[covered][i][0]); Near(want.Cover[covered][i][1], got.Cover[covered][i][1]); }
                }
                Assert.AreEqual(want.GridRing, got.GridRing, k + "grid rings");
                Assert.AreEqual(want.Caps.Count, got.Caps.Count, k + "caps");
                for (int i = 0; i < want.Caps.Count; i++) { Assert.AreEqual((want.Caps[i].center, want.Caps[i].from, want.Caps[i].count), (got.Caps[i].center, got.Caps[i].from, got.Caps[i].count), k + "cap " + i); NearV(want.Caps[i].away, got.Caps[i].away); }
                Assert.AreEqual(want.Boards.Count, got.Boards.Count, k + "boards");
                for (int i = 0; i < want.Boards.Count; i++)
                {
                    FitBoard w = want.Boards[i], g = got.Boards[i];
                    Assert.AreEqual((w.From, w.To), (g.From, g.To), k + "board " + i);
                    NearV(w.Origin, g.Origin); NearV(w.Axis, g.Axis); NearV(w.Fore, g.Fore); NearV(w.Out, g.Out);
                    Near(w.Length, g.Length); Near(w.Half, g.Half); Near(w.Clear, g.Clear); Near(w.Bow, g.Bow); Near(w.Over, g.Over); Near(w.Give, g.Give);
                }
                Assert.AreEqual(want.RingPoints.Keys, got.RingPoints.Keys, k + "rings' last points");
                foreach (int ring in want.RingPoints.Keys) Assert.AreEqual(want.RingPoints[ring], got.RingPoints[ring], k + "last points of ring " + ring);
                Assert.AreEqual(want.Riders.Count, got.Riders.Count, k + "riders");
                for (int i = 0; i < want.Riders.Count; i++)
                {
                    FitRider w = want.Riders[i], g = got.Riders[i];
                    Assert.AreEqual((w.Vertex, w.Rings.Length), (g.Vertex, g.Rings.Length), k + "rider " + i);
                    Assert.AreEqual(w.Rings, g.Rings, k + "rider rings " + i);
                    Near(w.Angle, g.Angle); NearV(w.Centre, g.Centre);
                    for (int u = 0; u < w.Rings.Length; u++) { Near(w.Weights[u], g.Weights[u]); Near(w.Was[u], g.Was[u]); }
                }
                // The skin parts: their frames, and their closures against every answer of the golden's oracle.
                FitPart[] wantParts = FitGoldenLoader.PartsOf(fb);
                Assert.AreEqual(Array.ConvertAll(wantParts, p => p.Name), Array.ConvertAll(parts, p => p.Name), k + "skin parts");
                for (int i = 0; i < parts.Length; i++)
                {
                    Assert.AreEqual((wantParts[i].HasBulged, wantParts[i].HasBones, wantParts[i].HasSwell), (parts[i].HasBulged, parts[i].HasBones, parts[i].HasSwell), k + parts[i].Name);
                    NearV(wantParts[i].A, parts[i].A); NearV(wantParts[i].B, parts[i].B); NearV(wantParts[i].Forward, parts[i].Forward);
                }
                double meshGap = worst;
                worst = 0;
                var closures = new ArmourParts(built, parts, dress, spec);
                int[] part = GoldenBuf.I32s(fb.oracle.part), fn = GoldenBuf.I32s(fb.oracle.fn);
                double[] a = GoldenBuf.F64s(fb.oracle.a), b2 = GoldenBuf.F64s(fb.oracle.b), value = GoldenBuf.F64s(fb.oracle.value);
                int bonesWrong = 0;
                for (int i = 0; i < part.Length; i++)
                {
                    FitPart p = parts[part[i]];
                    switch (fn[i])
                    {
                        case 0: Near(value[i], closures.Depth(p, a[i])); break;
                        case 1: Near(value[i], closures.Width(p, a[i])); break;
                        case 2: Near(value[i], closures.Offset(p, a[i])); break;
                        case 3: Near(value[i], closures.Bulged(p, a[i])); break;
                        case 5:
                            closures.Bones(p, a[i], b2[i], out int mask, out bool chest);
                            if ((long)mask * 2 + (chest ? 1 : 0) != (long)value[i]) bonesWrong++;
                            break;
                        default: Assert.Fail(k + "the oracle asked fn " + fn[i]); break;
                    }
                }
                foreach (GFitCut cut in fb.cuts)
                {
                    string[] rp = cut.key.Split('|');
                    Assert.AreEqual(cut.cut == "" ? null : cut.cut, closures.CutOf(rp[0], rp[1]), k + "garmentCut " + cut.key);
                }
                Debug.Log($"LoftPipeline {fb.key}: the build's mesh against the fit's input, worst gap {meshGap:E3}; {part.Length} closure answers, worst gap {worst:E3}, {bonesWrong} bone lists differ; {fb.cuts.Length} cuts");
                Assert.LessOrEqual(meshGap, 1e-12, k + "mesh");
                Assert.LessOrEqual(worst, 1e-12, k + "closures");
                Assert.AreEqual(0, bonesWrong, k + "bones");
            }
        }

        /// <summary>
        /// The census for the next slices: every man of every pilot replay drawn in full (with a BASE record and a dress record), built through the
        /// pipeline, and what stops the ones it cannot build (a branch not ported): since G4-W1e, none.
        /// </summary>
        [Test]
        public void TheCensusOfThePilotsMen()
        {
            Load();
            var report = new System.Text.StringBuilder();
            int built = 0, stopped = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(Viewer, "Replays"), "*.bytes"))
            {
                RecordedJsFrames replay = RecordedJsFrames.FromFile(file);
                string name = Path.GetFileNameWithoutExtension(file);
                for (int i = 0; i < replay.FighterCount; i++)
                {
                    FighterInfo man = replay.Fighter(i);
                    if (man.Body?.Base == null || man.Dress == null) continue;
                    string outcome;
                    try
                    {
                        ArmourDress dress = ArmourPipeline.DressOf(man.Dress);
                        if (dress == null) outcome = "no dress: " + DressTables.Error;
                        else
                        {
                            FitFinal final = ArmourPipeline.Build(man.Body, dress, _rigs[man.Body.Has(BodyRecord.Female) ? 1 : 0]);
                            outcome = "built (" + dress.Outfit + ", " + final.Vertices + " vertices)";
                            built++;
                        }
                    }
                    catch (Exception e) { outcome = e.GetType().Name + ": " + e.Message; stopped++; }
                    if (name == "duel") Assert.That(outcome, Does.StartWith("built"), "duel/" + i);
                    report.Append(name).Append('/').Append(i).Append(' ').Append(man.Name).Append(": ").Append(outcome).Append('\n');
                }
            }
            Debug.Log($"LoftPipeline census: {built} built, {stopped} stopped\n{report}");
            // (G4-W1e: every man of the pilots' replays drawn in full is built.)
            Assert.AreEqual(0, stopped, "men the pipeline stops");
        }

        [Test]
        public void TheArmourFromTheReplayIsTheJs()
        {
            Load();
            foreach (GFitBody fb in _fit.bodies) FromTheReplay(_arm, _build, fb.key, 1e-9);
        }

        private static GArm _censusArm;
        private static LoftArmourGolden _censusBuild;

        /// <summary>
        /// The census's men (slice G4-W1e: Tests/Golden/loftcensus.json, the pilots' men the duel's two did not reach, recorded from the page's
        /// own functions by loftarmour.mjs) from their replays alone: every final array bit-exact.
        /// </summary>
        [TestCase("2v2/1")]
        [TestCase("2v2/3")]
        [TestCase("mounted/0")]
        [TestCase("mounted/1")]
        [TestCase("sarhu60/0")]
        [TestCase("sarhu60/30")]
        [TestCase("staff/0")]
        [TestCase("duel-colosseum/0")]
        // (duel-colosseum/1, the retiarius, is in the golden and the draw test but not here: his muscleKg, from the Sim's settled composition, is one ulp
        // from the JS's, the Math.log gap JsMath names, and this test compares it bit for bit. His loft builds: the census above.)
        public void TheCensusManFromTheReplayIsTheJs(string key)
        {
            Load();
            if (_censusArm == null)
            {
                string census = File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", "loftcensus.json"));
                _censusArm = JsonUtility.FromJson<GArm>(census);
                _censusBuild = JsonUtility.FromJson<LoftArmourGolden>(census);
            }
            FromTheReplay(_censusArm, _censusBuild, key, 0);
        }

        /// <summary>One man's lofted armour from his replay (fight/index) against the golden's: his dress as the JS read it, the final arrays within `bound`.</summary>
        private static void FromTheReplay(GArm arm, LoftArmourGolden build, string key, double bound)
        {
            {
                string[] fightIndex = key.Split('/');
                RecordedJsFrames replay = RecordedJsFrames.FromFile(Path.Combine(Viewer, "Replays", fightIndex[0] + ".bytes"));
                GArmBody ab = Array.Find(arm.bodies, b => b.key == key);
                LoftArmourBody lb = Array.Find(build.bodies, b => b.key == key);
                Assert.IsNotNull(ab, key + " in the golden");
                FighterInfo man = replay.Fighter(int.Parse(fightIndex[1]));
                string k = key + " ";
                Assert.IsNotNull(man.Body?.Base, k + "BASE record");
                Assert.IsNotNull(man.Body.Face, k + "FACE record");
                // What the dress record gives the build, against what the golden's JS read.
                ArmourDress dress = ArmourPipeline.DressOf(man.Dress);
                Assert.IsNotNull(dress, k + "dress: " + DressTables.Error);
                ArmourDress gold = LoftBuildGolden.DressOf(lb);
                Assert.AreEqual(Bits(gold.MuscleKg), Bits(dress.MuscleKg), k + "muscleKg");
                Assert.AreEqual(Bits(gold.StatureM), Bits(dress.StatureM), k + "statureM");
                Assert.AreEqual(Bits(gold.Exercise), Bits(dress.Exercise), k + "exercise");
                Assert.AreEqual(gold.Faction, dress.Faction, k + "faction");
                Assert.AreEqual(gold.Outfit, dress.Outfit, k + "outfit");
                Assert.AreEqual(DressJson.Write(gold.MailGaps), DressJson.Write(dress.MailGaps), k + "mail gaps");
                Assert.AreEqual(DressJson.Write(gold.Look), DressJson.Write(dress.Look), k + "look");
                FitFinal final = ArmourPipeline.Build(man.Body, dress, _rigs[lb.sex == "female" ? 1 : 0]);
                GArmFinal g = ab.final;
                Assert.AreEqual(g.vertices, final.Vertices, k + "vertices");
                Assert.AreEqual(g.hiddenTriangles, final.HiddenTriangles, k + "hidden triangles");
                Assert.AreEqual(GoldenBuf.U16s(g.indices), final.Indices, k + "indices");
                int[] regions = GoldenBuf.U16s(g.regions);
                for (int v = 0; v < regions.Length; v++) Assert.AreEqual(arm.roles[regions[v]], final.Regions[v], k + "region of " + v);
                Assert.AreEqual(GoldenBuf.U16s(g.skinIndex), final.SkinIndex, k + "skinIndex");
                double Max(float[] want, float[] got, string what)
                {
                    Assert.AreEqual(want.Length, got.Length, k + what);
                    double most = 0;
                    int exact = 0;
                    for (int i = 0; i < want.Length; i++) { double d = Gap(want[i], got[i]); if (d == 0) exact++; most = Math.Max(most, d); }
                    Debug.Log($"LoftPipeline {key} from the replay, {what}: {want.Length} values, {exact} exact, max diff {most:E3}");
                    return most;
                }
                var gaps = new[]
                {
                    Max(GoldenBuf.F32s(g.positions), final.Positions, "positions"), Max(GoldenBuf.F32s(g.normals), final.Normals, "normals"),
                    Max(GoldenBuf.F32s(g.uvs), final.Uvs, "uvs"), Max(GoldenBuf.F32s(g.skinWeight), final.SkinWeight, "skinWeight"),
                    Max(GoldenBuf.F32s(g.sway), final.Sway, "sway"), Max(GoldenBuf.F32s(g.air), final.Air, "air"),
                };
                int[] rigid = GoldenBuf.U8s(g.rigid);
                for (int v = 0; v < rigid.Length; v++) Assert.AreEqual(rigid[v] != 0, final.Rigid[v], k + "rigid " + v);
                foreach (double gap in gaps) Assert.LessOrEqual(gap, bound, k + "final arrays");
            }
        }
    }
}
