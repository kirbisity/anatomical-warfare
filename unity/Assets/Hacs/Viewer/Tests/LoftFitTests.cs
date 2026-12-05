using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The fit of the lofted armour (G4-W1b) against the JS: V8Math's sin, cos, atan, atan2 bit for bit (Tests/Golden/v8math.json), then for
    /// each duel man the base skin added to the 'pre' mesh and fitted (fitClothToBase, ridePieces, capsFollow, clearBoards) against the 'fit'
    /// stage of Tests/Golden/loftarmour.json. The closures of the parts (depth, width, offset, bulged, bones, cutAt) are answered from the
    /// oracle the golden recorded (loftfit.json); a question the JS never asked throws. The finish stage (relax .. skin weights) is not ported yet.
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
    }
}
