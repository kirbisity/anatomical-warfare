using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The fit and finish of the lofted armour (G4-W1b) against the JS: V8Math's sin, cos, atan, atan2 bit for bit (Tests/Golden/v8math.json), then
    /// for each duel man the base skin added to the 'pre' mesh and fitted (fitClothToBase, ridePieces, capsFollow, clearBoards) against the 'fit'
    /// stage of Tests/Golden/loftarmour.json, and finished (retile .. stiffWeights: <see cref="FitFinish"/>) against its `final` arrays. The closures
    /// of the parts (depth, width, offset, bulged, bones, cutAt) are answered from the oracle the golden recorded (loftfit.json); a question the JS
    /// never asked throws. The neck's top under the head (neckUnderHead: its points and its normals) is slice G5a's: the golden's are put in.
    /// </summary>
    public class LoftFitTests
    {
        private const double Tolerance = 1e-9;

        [Serializable] private class V8 { public string angles, sin, cos, y, x, atan2, atanIn, atan, hypot; }

        private static string Golden(string file) => Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", file);

        private static GFit _fit;
        private static GArm _arm;
        private static BaseRig[] _rigs;

        private static void Load()
        {
            if (_fit != null) return;
            _rigs = BaseRig.Load(File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Resources", "hacs-basebody.bytes")));
            _fit = JsonUtility.FromJson<GFit>(File.ReadAllText(Golden("loftfit.json")));
            _arm = JsonUtility.FromJson<GArm>(File.ReadAllText(Golden("loftarmour.json")));
        }

        private static long Bits(double v) => BitConverter.DoubleToInt64Bits(v);

        private static double MaxDiff(double[] want, double[] got, int from, string what)
        {
            double most = 0;
            int exact = 0;
            for (int i = 0; i < want.Length; i++)
            {
                double d = Math.Abs(want[i] - got[from + i]);
                if (d == 0) exact++;
                if (d > most) most = d;
            }
            Debug.Log($"LoftFit {what}: {want.Length} values, {exact} exact, max diff {most:E3}");
            return most;
        }

        [Test]
        public void V8MathIsBitExact()
        {
            var g = JsonUtility.FromJson<V8>(File.ReadAllText(Golden("v8math.json")));
            double[] a = GoldenBuf.F64s(g.angles), s = GoldenBuf.F64s(g.sin), c = GoldenBuf.F64s(g.cos);
            for (int i = 0; i < a.Length; i++)
            {
                Assert.AreEqual(Bits(s[i]), Bits(V8Math.Sin(a[i])), $"sin({a[i]:R})");
                Assert.AreEqual(Bits(c[i]), Bits(V8Math.Cos(a[i])), $"cos({a[i]:R})");
            }
            double[] y = GoldenBuf.F64s(g.y), x = GoldenBuf.F64s(g.x), t2 = GoldenBuf.F64s(g.atan2), h = GoldenBuf.F64s(g.hypot);
            for (int i = 0; i < y.Length; i++)
            {
                double got = V8Math.Atan2(y[i], x[i]);
                if (!(double.IsNaN(got) && double.IsNaN(t2[i]))) Assert.AreEqual(Bits(t2[i]), Bits(got), $"atan2({y[i]:R}, {x[i]:R})");
                Assert.AreEqual(Bits(h[i]), Bits(Hacs.Sim.Foundation.JsMath.Hypot(y[i], x[i])), $"hypot({y[i]:R}, {x[i]:R})");
            }
            double[] ai = GoldenBuf.F64s(g.atanIn), at = GoldenBuf.F64s(g.atan);
            for (int i = 0; i < ai.Length; i++) Assert.AreEqual(Bits(at[i]), Bits(V8Math.Atan(ai[i])), $"atan({ai[i]:R})");
        }

        private static void ForEachMan(Action<GFitBody, GArmBody, FitMesh, FitSpec, OracleParts, FitPart[]> check, bool placed)
        {
            Load();
            var spec = new FitSpec(FitGoldenLoader.Tables(_fit.loft));
            foreach (GFitBody fb in _fit.bodies)
            {
                GArmBody ab = Array.Find(_arm.bodies, b => b.key == fb.key);
                FitMesh mesh = FitGoldenLoader.Mesh(fb, ab, _arm.roles);
                FitPart[] parts = FitGoldenLoader.PartsOf(fb);
                var oracle = new OracleParts(fb, parts);
                float[] over = null;
                if (placed)
                {
                    double[] gold = GoldenBuf.F64s(fb.@base.positions);
                    over = new float[gold.Length];
                    for (int i = 0; i < gold.Length; i++) over[i] = (float)gold[i];
                }
                FitBaseSkin.Add(mesh, FitGoldenLoader.Record(ab), _rigs[fb.sex == "female" ? 1 : 0], oracle, parts, spec, over);
                check(fb, ab, mesh, spec, oracle, parts);
            }
        }

        [Test]
        public void TheBaseSkinIsAddedLikeTheSource()
        {
            ForEachMan((fb, ab, mesh, spec, oracle, parts) =>
            {
                Assert.AreEqual(fb.@base.herShare, mesh.Base.HerShare, 0, fb.key + " herShare");
                Assert.AreEqual(0, MaxDiff(GoldenBuf.F64s(fb.@base.swell), mesh.Base.Swell, 0, fb.key + " swell"), fb.key + " swell");
                int[] masks = GoldenBuf.I32s(fb.@base.boneMasks);
                for (int i = 0; i < masks.Length; i++) Assert.AreEqual(masks[i], mesh.BoneMask[fb.@base.start + i], fb.key + " bone mask " + i);
                // The skin's points as BaseBody places them: all the golden's but the neck's top under the head (neckUnderHead, slice G5a's).
                double[] want = GoldenBuf.F64s(fb.@base.positions);
                int off = 0;
                for (int v = 0; v < want.Length / 3; v++)
                    if (Math.Abs(want[v * 3] - mesh.Positions[fb.@base.start * 3 + v * 3]) > 1e-6 || Math.Abs(want[v * 3 + 1] - mesh.Positions[fb.@base.start * 3 + v * 3 + 1]) > 1e-6 || Math.Abs(want[v * 3 + 2] - mesh.Positions[fb.@base.start * 3 + v * 3 + 2]) > 1e-6) off++;
                Debug.Log($"LoftFit {fb.key} base points off by the neck's top (G5a): {off} of {want.Length / 3}");
                Assert.LessOrEqual(off, 220, fb.key);
            }, false);
        }

        [Test]
        public void TheFitMatchesTheFitStage()
        {
            ForEachMan((fb, ab, mesh, spec, oracle, parts) =>
            {
                FitCloth.Run(mesh, parts, oracle, spec, fb.armoured);
                FitBoards.RidePieces(mesh);
                FitBoards.CapsFollow(mesh, spec);
                FitBoards.ClearBoards(mesh);
                Assert.AreEqual(ab.stages.fit.vertices, mesh.Count, fb.key + " vertices");
                Assert.LessOrEqual(MaxDiff(GoldenBuf.F64s(ab.stages.fit.positions), mesh.Positions, 0, fb.key + " fit positions"), Tolerance, fb.key + " positions");
                Assert.LessOrEqual(MaxDiff(GoldenBuf.F64s(ab.stages.fit.weightPositions), mesh.WeightPositions, 0, fb.key + " fit weight positions"), Tolerance, fb.key + " weight positions");
                Assert.AreEqual(GoldenBuf.I32s(fb.fit.underLayer).Length, mesh.UnderLayer.Count, fb.key + " underLayer");
                Assert.AreEqual(GoldenBuf.I32s(fb.fit.onSkin).Length, mesh.OnSkin.Count, fb.key + " onSkin");
            }, true);
        }

        private static double[] Doubles(float[] a) { var o = new double[a.Length]; for (int i = 0; i < a.Length; i++) o[i] = a[i]; return o; }

        private static void Fit(GFitBody fb, FitMesh mesh, FitPart[] parts, OracleParts oracle, FitSpec spec)
        {
            FitGoldenLoader.NeckNormals(fb, mesh);
            FitCloth.Run(mesh, parts, oracle, spec, fb.armoured);
            FitBoards.RidePieces(mesh);
            FitBoards.CapsFollow(mesh, spec);
            FitBoards.ClearBoards(mesh);
        }

        [Test]
        public void TheFinishReadsWhatTheSourceDid()
        {
            ForEachMan((fb, ab, mesh, spec, oracle, parts) =>
            {
                Fit(fb, mesh, parts, oracle, spec);
                BaseRig rig = _rigs[fb.sex == "female" ? 1 : 0];
                FitFinishInputs inputs = FitGoldenLoader.FinishInputs(fb, ab, rig, FitGoldenLoader.Record(ab));
                // The loft's joints and bones' frames (G3's baseBindJoints and rig.js boneFrames: .NET's sqrt may round the last bit apart).
                var frames = new double[Rig.BoneCount * 15];
                for (int b = 0; b < Rig.BoneCount; b++)
                {
                    BoneFrame f = inputs.Frames[b];
                    D3[] v = { f.Origin, f.X, f.Y, f.Z, f.End };
                    for (int k = 0; k < 5; k++) { frames[b * 15 + k * 3] = v[k].X; frames[b * 15 + k * 3 + 1] = v[k].Y; frames[b * 15 + k * 3 + 2] = v[k].Z; }
                }
                Assert.LessOrEqual(MaxDiff(GoldenBuf.F64s(fb.finish.frames), frames, 0, fb.key + " loft frames"), 1e-15, fb.key + " frames");
                var points = new double[inputs.Points.Length * 3];
                for (int p = 0; p < inputs.Points.Length; p++) { points[p * 3] = inputs.Points[p].X; points[p * 3 + 1] = inputs.Points[p].Y; points[p * 3 + 2] = inputs.Points[p].Z; }
                Assert.AreEqual(0, MaxDiff(GoldenBuf.F64s(fb.finish.points), points, 0, fb.key + " loft points"), fb.key + " points");
                int[] kindBodies = GoldenBuf.I32s(fb.finish.kindBodies);
                Assert.AreEqual(kindBodies.Length, mesh.Kinds.Count, fb.key + " stiff bodies");
                for (int i = 0; i < kindBodies.Length; i++) Assert.AreEqual(fb.finish.kindNames[i], mesh.Kinds[kindBodies[i]], fb.key + " kind of body " + kindBodies[i]);
                // clothHeat: each worn point's bone heat, by its count of bones and sum((bone + 1) * weight) in its order.
                var heat = FitFinish.ClothHeat(mesh, spec, inputs.HeatBoneNames);
                int[] counts = GoldenBuf.U8s(fb.finish.heatCounts);
                double[] sums = GoldenBuf.F64s(fb.finish.heatSums);
                for (int v = 0; v < counts.Length; v++)
                {
                    Assert.AreEqual(counts[v], heat[v].bones == null ? 255 : heat[v].bones.Length, fb.key + " heat of " + v);
                    double sum = 0;
                    if (heat[v].bones != null) for (int h = 0; h < heat[v].bones.Length; h++) sum += (heat[v].bones[h] + 1) * heat[v].weights[h];
                    Assert.AreEqual(Bits(sums[v]), Bits(sum), fb.key + " heat sum of " + v);
                }
                // retile: the tiles of what gives measured again as worn.
                FitFinish.Retile(mesh);
                double[] retiled = GoldenBuf.F64s(fb.finish.retiled);
                int at = 0;
                foreach (var (start, rows, stride, tile) in mesh.WornTiles)
                {
                    for (int i = 0; i < rows * stride * 2; i++) Assert.AreEqual(Bits(retiled[at + i]), Bits(mesh.Uvs[start * 2 + i]), fb.key + " retiled " + tile + " " + i);
                    at += rows * stride * 2;
                }
                Assert.AreEqual(retiled.Length, at, fb.key + " retiled points");
                // drapeOf, by each role's material.
                foreach (GFitDrape d in fb.clothDrape)
                {
                    FitFinish.DrapeOf(DetailMaps.ClothMaterialOf(inputs.Look, d.role, inputs.Faction, inputs.Outfit) ?? "default", d.role, out double swing, out double air);
                    Assert.AreEqual(Bits(GoldenBuf.F64s(d.swing)[0]), Bits(swing), fb.key + " swing of " + d.role);
                    Assert.AreEqual(Bits(GoldenBuf.F64s(d.air)[0]), Bits(air), fb.key + " air of " + d.role);
                }
                // relax, with the welds: the base style puts every point back after it (no lofted point is skin), so the final arrays never show
                // it; its answer by digest (sum of x * (index % 13 + 1), in order) and by how many coordinates it moved, bit for bit.
                var loose = new float[mesh.Count * 3];
                for (int i = 0; i < loose.Length; i++) loose[i] = (float)mesh.Positions[i];
                float[] relaxed = LoftBody.Relax((float[])loose.Clone(), mesh.Indices.ToArray(), spec.RelaxPasses, spec.RelaxAmount, mesh.Welds);
                double digest = 0;
                int moved = 0;
                for (int i = 0; i < relaxed.Length; i++)
                {
                    digest += relaxed[i] * (double)(i % 13 + 1);
                    if (relaxed[i] != loose[i]) moved++;
                }
                Debug.Log($"LoftFit {fb.key} relax: {moved} coordinates moved, digest {digest:R}");
                Assert.AreEqual(fb.finish.relaxMoved, moved, fb.key + " relax: coordinates moved");
                Assert.AreEqual(Bits(GoldenBuf.F64s(fb.finish.relaxDigest)[0]), Bits(digest), fb.key + " relax digest");
            }, true);
        }

        [Test]
        public void TheFinishMatchesTheFinalArrays()
        {
            ForEachMan((fb, ab, mesh, spec, oracle, parts) =>
            {
                Fit(fb, mesh, parts, oracle, spec);
                BaseRig rig = _rigs[fb.sex == "female" ? 1 : 0];
                FitFinal final = FitFinish.Run(mesh, oracle, spec, FitGoldenLoader.FinishInputs(fb, ab, rig, FitGoldenLoader.Record(ab)));
                GArmFinal g = ab.final;
                // Counts, triangles, roles, what is hidden and what is covered: exact.
                Assert.AreEqual(g.vertices, final.Vertices, fb.key + " vertices");
                Assert.AreEqual(g.hiddenTriangles, final.HiddenTriangles, fb.key + " hidden triangles");
                Assert.AreEqual(GoldenBuf.U16s(g.indices), final.Indices, fb.key + " indices");
                int[] regions = GoldenBuf.U16s(g.regions);
                Assert.AreEqual(regions.Length, final.Regions.Length, fb.key + " regions");
                for (int v = 0; v < regions.Length; v++) Assert.AreEqual(_arm.roles[regions[v]], final.Regions[v], fb.key + " region of " + v);
                Assert.AreEqual(g.coveredParts, final.Covered.Names.ToArray(), fb.key + " covered parts");
                double[] covered = GoldenBuf.F64s(g.covered);
                int at = 0;
                for (int p = 0; p < g.coveredParts.Length; p++)
                {
                    var stretches = final.Covered.Stretches[g.coveredParts[p]];
                    Assert.AreEqual(g.coveredCounts[p], stretches.Count, fb.key + " covered stretches of " + g.coveredParts[p]);
                    foreach (double[] s in stretches) { Assert.AreEqual(Bits(covered[at]), Bits(s[0]), fb.key + " covered"); Assert.AreEqual(Bits(covered[at + 1]), Bits(s[1]), fb.key + " covered"); at += 2; }
                }
                Assert.AreEqual(covered.Length, at, fb.key + " covered values");
                // The arrays the renderer takes: within 1e-9 (they are float32: in practice bit for bit).
                void Near(double[] want, double[] got, string what)
                {
                    Assert.AreEqual(want.Length, got.Length, fb.key + " " + what + " length");
                    Assert.LessOrEqual(MaxDiff(want, got, 0, fb.key + " final " + what), Tolerance, fb.key + " " + what);
                }
                Near(Doubles(GoldenBuf.F32s(g.positions)), Doubles(final.Positions), "positions");
                Near(Doubles(GoldenBuf.F32s(g.normals)), Doubles(final.Normals), "normals");
                Near(Doubles(GoldenBuf.F32s(g.uvs)), Doubles(final.Uvs), "uvs");
                Assert.AreEqual(GoldenBuf.U16s(g.skinIndex), final.SkinIndex, fb.key + " skinIndex");
                Near(Doubles(GoldenBuf.F32s(g.skinWeight)), Doubles(final.SkinWeight), "skinWeight");
                Assert.IsNotEmpty(g.sway, fb.key + " the golden's sway");
                Near(Doubles(GoldenBuf.F32s(g.sway)), Doubles(final.Sway), "sway");
                Near(Doubles(GoldenBuf.F32s(g.air)), Doubles(final.Air), "air");
                int[] rigid = GoldenBuf.U8s(g.rigid);
                Assert.AreEqual(rigid.Length, final.Rigid.Length, fb.key + " rigid");
                for (int v = 0; v < rigid.Length; v++) Assert.AreEqual(rigid[v] != 0, final.Rigid[v], fb.key + " rigid " + v);
                Assert.IsNull(final.FallOff, fb.key + " no hung bags");
            }, true);
        }
    }
}
