using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice P1c, the Pyongyang flagship's kits against the page: a man of each kit the armour pipeline did not make before this slice (the
    /// lamellar o-yoroi first), from the flagship's casts, as src/loftbody.js builds him for the body style 'base' (Tests/Golden/loftkit-pyongyang.json,
    /// written by `unity/Tools~/golden/loftarmour.mjs --battle`, the census's shape). From the golden's own inputs (his records, his look),
    /// every final array bit for bit, as the census's men are held (LoftPipelineTests.TheCensusManFromTheReplayIsTheJs).
    /// </summary>
    public class BattleKitGoldenTests
    {
        private static GArm _arm;
        private static LoftArmourGolden _build;
        private static BaseRig[] _rigs;

        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");

        // (slice P1d: a golden a battle; the 510's holds a man of each kit this slice ported: flannel, the nanban do's rigid breastplate, an o-yoroi's
        // and a monk's knee-tied hakama, the monk's robe under his armour)
        private static readonly string[] Files = { "loftkit-pyongyang.json", "loftkit-pyongyang-walls.json" };
        private static GArm[] _arms;
        private static LoftArmourGolden[] _builds;

        private static void Load()
        {
            if (_arms != null) return;
            _rigs = BaseRig.Load(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-basebody.bytes")));
            var arms = new GArm[Files.Length];
            _builds = new LoftArmourGolden[Files.Length];
            for (int f = 0; f < Files.Length; f++)
            {
                string text = File.ReadAllText(Path.Combine(Viewer, "Tests", "Golden", Files[f]));
                _builds[f] = JsonUtility.FromJson<LoftArmourGolden>(text);
                arms[f] = JsonUtility.FromJson<GArm>(text);
            }
            _arms = arms;
        }

        /// <summary>The golden file that holds <paramref name="key"/> (its roles are its own).</summary>
        private static void Pick(string key)
        {
            Load();
            for (int f = 0; f < _arms.Length; f++)
                if (Array.Exists(_arms[f].bodies, b => b.key == key)) { _arm = _arms[f]; _build = _builds[f]; return; }
            Assert.Fail("no golden holds " + key);
        }

        private static IEnumerable<string> Keys()
        {
            Load();
            foreach (GArm arm in _arms) foreach (GArmBody body in arm.bodies) yield return body.key;
        }

        private static double Gap(float a, float b) => a == b || (float.IsNaN(a) && float.IsNaN(b)) ? 0 : Math.Abs((double)a - b);

        [TestCaseSource(nameof(Keys))]
        public void TheKitIsThePages(string key)
        {
            Pick(key);
            GArmBody ab = Array.Find(_arm.bodies, b => b.key == key);
            LoftArmourBody lb = Array.Find(_build.bodies, b => b.key == key);
            string k = key + " (" + lb.source + ") ";
            FitFinal final = ArmourPipeline.Build(LoftBuildGolden.RecordOf(lb), LoftBuildGolden.DressOf(lb), _rigs[lb.sex == "female" ? 1 : 0]);
            GArmFinal g = ab.final;
            Assert.AreEqual(g.vertices, final.Vertices, k + "vertices");
            Assert.AreEqual(g.hiddenTriangles, final.HiddenTriangles, k + "hidden triangles");
            Assert.AreEqual(GoldenBuf.U16s(g.indices), final.Indices, k + "indices");
            int[] regions = GoldenBuf.U16s(g.regions);
            for (int v = 0; v < regions.Length; v++) Assert.AreEqual(_arm.roles[regions[v]], final.Regions[v], k + "region of " + v);
            Assert.AreEqual(GoldenBuf.U16s(g.skinIndex), final.SkinIndex, k + "skinIndex");
            double Max(float[] want, float[] got, string what)
            {
                Assert.AreEqual(want.Length, got.Length, k + what);
                double most = 0;
                int exact = 0;
                for (int i = 0; i < want.Length; i++) { double d = Gap(want[i], got[i]); if (d == 0) exact++; most = Math.Max(most, d); }
                Debug.Log($"BattleKitGolden {key}, {what}: {want.Length} values, {exact} exact, max diff {most:E3}");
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
            foreach (double gap in gaps) Assert.AreEqual(0, gap, k + "final arrays");
        }
    }
}
