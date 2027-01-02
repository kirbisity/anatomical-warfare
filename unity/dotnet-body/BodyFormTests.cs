using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Hacs.Sim;
using Hacs.Viewer;
using NUnit.Framework;

namespace Hacs.Body.Tests
{
    /// <summary>
    /// The drawn man's shape (BodyForm) on the armour kits' three test builds, the standard, the slim and the stout man of 1.742 m: what it mends, measured, and
    /// what it must leave alone.
    /// </summary>
    [NonParallelizable]
    public class BodyFormTests
    {
        private static readonly string Here = FindHere();
        private static BaseRig _rig;
        private static readonly Dictionary<string, BodyRecord> Bodies = new Dictionary<string, BodyRecord>();

        private static string FindHere()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "records.json"))) dir = Path.GetDirectoryName(dir);
            return dir ?? throw new FileNotFoundException("records.json");
        }

        private static BaseRig Rig => _rig ??= BaseRig.Load(File.ReadAllBytes(Path.Combine(Here, "..", "Assets", "Hacs", "Viewer", "Resources", "hacs-basebody.bytes")))[0];

        private static BodyRecord Body(string name)
        {
            if (Bodies.TryGetValue(name, out BodyRecord made)) return made;
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Here, "records.json")));
            JsonElement e = doc.RootElement.GetProperty(name);
            double[] Numbers(string key)
            {
                var list = new List<double>();
                foreach (JsonElement v in e.GetProperty(key).EnumerateArray()) list.Add(v.GetDouble());
                return list.ToArray();
            }
            var body = new BodyRecord { Flags = e.GetProperty("flags").GetInt32(), HeightM = e.GetProperty("heightM").GetDouble(), NeckIndex = e.GetProperty("neckIndex").GetDouble(), Base = new BaseRecord() };
            Numbers("lengths").CopyTo(body.Lengths, 0);
            Numbers("segments").CopyTo(body.Segments, 0);
            body.Base.SetScalars(Numbers("scalars"));
            Numbers("rings").CopyTo(body.Base.Rings, 0);
            body.CrowdBase = new BaseRecord();
            body.CrowdBase.SetScalars(Numbers("crowdScalars"));
            Numbers("crowdRings").CopyTo(body.CrowdBase.Rings, 0);
            return Bodies[name] = body;
        }

        private static BaseRig _crowdRig;
        private static BaseRig CrowdRig => _crowdRig ??= BaseRig.LoadCrowd(File.ReadAllBytes(Path.Combine(Here, "..", "Assets", "Hacs", "Viewer", "Resources", "hacs-basebody.bytes")))[0];

        /// <summary>The crowd's skins: the crowd's base mesh (what a dressed man of a crowd stands on), and the plain low loft (a bare one).</summary>
        private static LoftMesh CrowdSkin(string name, bool mended, bool plain)
        {
            BodyRecord body = Body(name);
            bool was = BodyForm.On;
            BodyForm.On = mended;
            try { return plain ? LoftBody.Build(body, lowDetail: true) : BaseBody.BuildCrowd(body, CrowdRig, null, true); }
            finally { BodyForm.On = was; }
        }

        private static LoftMesh Skin(string name, bool mended, bool kitShape = false)
        {
            BodyRecord body = Body(name);
            bool was = BodyForm.On;
            BodyForm.On = mended;
            body.KitShape = kitShape;
            try { return BaseBody.Build(body, Rig); }
            finally { BodyForm.On = was; body.KitShape = false; }
        }

        private static readonly string[] Builds = { "standard", "slim", "heavy" };

        // ---- measuring: the drawn points

        /// <summary>The widest the skin is from side to side between two heights (m).</summary>
        private static double Breadth(LoftMesh m, double from, double to)
        {
            double low = double.MaxValue, high = double.MinValue;
            for (int v = 0; v < m.Vertices; v++)
            {
                double y = m.Positions[v * 3 + 1], z = m.Positions[v * 3 + 2];
                if (y < from || y > to) continue;
                low = Math.Min(low, z); high = Math.Max(high, z);
            }
            return high - low;
        }

        /// <summary>The girth of the outline of the l leg where the skin's triangles cross a height (m): a tape round the leg.</summary>
        private static double LegGirth(LoftMesh m, double y)
        {
            var ring = new List<double>();
            float[] p = m.Positions;
            for (int t = 0; t < m.Indices.Length; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = m.Indices[t + k], b = m.Indices[t + (k + 1) % 3];
                    double da = p[a * 3 + 1] - y, db = p[b * 3 + 1] - y;
                    if (da * db >= 0) continue;
                    double f = da / (da - db), x = p[a * 3] + (p[b * 3] - p[a * 3]) * f, z = p[a * 3 + 2] + (p[b * 3 + 2] - p[a * 3 + 2]) * f;
                    if (z < 0.002) continue;
                    ring.Add(x); ring.Add(z);
                }
            return BodyForm.HullGirth(ring);
        }

        /// <summary>The top of the shoulder (m) in a strip 24 mm wide at <paramref name="z"/> out to his left.</summary>
        private static double Top(LoftMesh m, double z)
        {
            double top = 0;
            for (int v = 0; v < m.Vertices; v++)
                if (Math.Abs(m.Positions[v * 3 + 2] - z) < 0.012 && m.Positions[v * 3 + 1] < 1.5) top = Math.Max(top, m.Positions[v * 3 + 1]);
            return top;
        }

        [Test]
        public void TheShouldersAreAMansAcross()
        {
            // across the deltoids (bideltoid breadth): about 0.27 to 0.30 of stature for men from slight to stout (ANSUR II: mean 51 cm at 175.6 cm and 85 kg)
            double standard = Breadth(Skin("standard", true), 1.25, 1.42), old = Breadth(Skin("standard", false), 1.25, 1.42);
            Assert.That(old, Is.GreaterThan(0.54), "the unmended standard man's shoulders were the box this mends");
            Assert.That(standard, Is.InRange(0.47, 0.515), "the standard man, 75 kg");
            Assert.That(Breadth(Skin("slim", true), 1.25, 1.42), Is.InRange(0.43, 0.48), "the slim man");
            Assert.That(Breadth(Skin("heavy", true), 1.25, 1.42), Is.InRange(0.50, 0.57), "the stout man");
        }

        [Test]
        public void TheShoulderFallsAwayFromTheNeck()
        {
            foreach (string name in Builds)
            {
                LoftMesh m = Skin(name, true);
                double edge = Breadth(m, 1.25, 1.42) / 2;
                // from the neck's side out to the deltoid's edge the top never rises, and by the edge it has fallen under the joint's own top
                double last = Top(m, 0.08);
                for (double z = 0.10; z < edge - 0.012; z += 0.02)
                {
                    double top = Top(m, z);
                    Assert.That(top, Is.LessThanOrEqualTo(last + 0.002), name + ": the shoulder's top rises at " + z.ToString("F2", CultureInfo.InvariantCulture) + " m out");
                    last = top;
                }
                Assert.That(Top(m, 0.10) - Top(m, edge - 0.02), Is.GreaterThan(0.045), name + ": a box's top, level to its edge");
            }
        }

        [Test]
        public void TheLegRunsAsOneLine()
        {
            foreach (string name in Builds)
            {
                LoftMesh old = Skin(name, false), m = Skin(name, true);
                // the knee joint stands at 0.499 m: the lower thigh 6 cm over it against the knee and against the calf's most
                double lowerOld = LegGirth(old, 0.56), lower = LegGirth(m, 0.56), calf = LegGirth(m, 0.36), mid = LegGirth(m, 0.70);
                Assert.That(lower, Is.GreaterThan(lowerOld * 1.10), name + ": the lower thigh is filled");
                Assert.That(lower, Is.GreaterThan(calf * 1.03), name + ": a lower thigh no rounder than the calf");
                Assert.That(mid, Is.EqualTo(LegGirth(old, 0.70)).Within(0.004), name + ": the thigh's middle is the build's own");
                // each leg swells about its own axis: no point is pushed towards the other leg's side by more than the swell
                for (int v = 0; v < m.Vertices; v++)
                {
                    double y = old.Positions[v * 3 + 1], z = old.Positions[v * 3 + 2];
                    if (y > 0.45 && y < 0.70) Assert.That(Math.Abs(m.Positions[v * 3 + 2] - z), Is.LessThan(0.2 * Math.Abs(z - Math.Sign(z) * 0.08) + 0.004), name + ": point " + v + " of the leg");
                }
                // no step: in 2 cm of height the girth never grows by more than 2 cm and 0.03 of the thigh's own (the old skin: 3.3 cm on the standard man, 0.06 of his thigh)
                for (double y = 0.50; y < 0.70; y += 0.02)
                    Assert.That(LegGirth(m, y + 0.02) - LegGirth(m, y), Is.LessThan(0.02 + 0.03 * LegGirth(m, 0.70)), name + ": a step at " + y.ToString("F2", CultureInfo.InvariantCulture));
            }
        }

        [Test]
        public void NoJointAndNoBindFrameMoves()
        {
            foreach (string name in Builds)
            {
                LoftMesh old = Skin(name, false), m = Skin(name, true);
                for (int b = 0; b < old.BindFrames.Length; b++)
                {
                    Assert.That(D3.Length(D3.Sub(old.BindFrames[b].Origin, m.BindFrames[b].Origin)), Is.EqualTo(0), name + " bone " + b);
                    Assert.That(D3.Length(D3.Sub(old.BindFrames[b].Y, m.BindFrames[b].Y)), Is.EqualTo(0), name + " bone " + b);
                }
                // (the weights are made from the points as placed: a man moves as he did)
                Assert.That(m.SkinWeight, Is.EqualTo(old.SkinWeight), name + ": the weights");
                Assert.That(m.SkinIndex, Is.EqualTo(old.SkinIndex), name + ": the bones");
            }
        }

        [Test]
        public void TheNeckAndTheAnkleAreAMansRound()
        {
            // (ANSUR II: a man's neck 35 to 42 cm from slight to stout, his ankle 20 to 25)
            foreach (string name in Builds)
            {
                LoftMesh old = Skin(name, false), m = Skin(name, true);
                double neck = NeckGirth(m, 1.515), ankle = LegGirth(m, 0.14);
                Assert.That(neck, Is.InRange(0.345, 0.44), name + ": the neck over the collar bones");
                Assert.That(ankle, Is.InRange(0.195, 0.27), name + ": the ankle");
                Assert.That(ankle, Is.GreaterThanOrEqualTo(LegGirth(old, 0.14) - 1e-6), name + ": an ankle is never made thinner");
                for (int v = 0; v < m.Vertices; v++)
                    Assert.That(D3.Length(D3.Sub(new D3(m.Positions[v * 3], m.Positions[v * 3 + 1], m.Positions[v * 3 + 2]), new D3(old.Positions[v * 3], old.Positions[v * 3 + 1], old.Positions[v * 3 + 2]))), Is.LessThan(0.065), name + ": point " + v);
            }
        }

        private static double NeckGirth(LoftMesh m, double y)
        {
            var ring = new List<double>();
            float[] p = m.Positions;
            for (int t = 0; t < m.Indices.Length; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = m.Indices[t + k], b = m.Indices[t + (k + 1) % 3];
                    double da = p[a * 3 + 1] - y, db = p[b * 3 + 1] - y;
                    if (da * db >= 0) continue;
                    double f = da / (da - db);
                    ring.Add(p[a * 3] + (p[b * 3] - p[a * 3]) * f); ring.Add(p[a * 3 + 2] + (p[b * 3 + 2] - p[a * 3 + 2]) * f);
                }
            return BodyForm.HullGirth(ring);
        }

        [Test]
        public void AManUnderAnOldKitKeepsTheOldBody()
        {
            foreach (string name in Builds)
                Assert.That(Skin(name, true, kitShape: true).Positions, Is.EqualTo(Skin(name, false).Positions), name);
        }

        /// <summary>HACS_BODY_OUT=dir: each build's skin, mended and not, as JSON for the offline pictures and the kits' new base.</summary>
        [Test]
        public void WritesTheSkinsWhereAsked()
        {
            string dir = Environment.GetEnvironmentVariable("HACS_BODY_OUT");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("HACS_BODY_OUT not set");
            Directory.CreateDirectory(dir);
            foreach (string name in Builds)
                foreach (string kind in new[] { "", "-crowd", "-plain" })
                foreach (bool mended in new[] { false, true })
                {
                    LoftMesh m = kind == "" ? Skin(name, mended) : CrowdSkin(name, mended, kind == "-plain");
                    var sb = new StringBuilder("{\"positions\":[");
                    for (int i = 0; i < m.Vertices * 3; i++) sb.Append(i > 0 ? "," : "").Append(((double)m.Positions[i]).ToString("F6", CultureInfo.InvariantCulture));
                    sb.Append("],\"indices\":[").Append(string.Join(",", m.Indices));
                    sb.Append("],\"bones\":[").Append(string.Join(",", m.SkinIndex));
                    sb.Append("],\"weights\":[");
                    for (int i = 0; i < m.SkinWeight.Length; i++) sb.Append(i > 0 ? "," : "").Append(m.SkinWeight[i].ToString("F4", CultureInfo.InvariantCulture));
                    sb.Append("],\"bind\":[");
                    for (int b = 0; b < m.BindFrames.Length; b++)
                    {
                        BoneFrame f = m.BindFrames[b];
                        double[] row = { f.X.X, f.X.Y, f.X.Z, f.Y.X, f.Y.Y, f.Y.Z, f.Z.X, f.Z.Y, f.Z.Z, f.Origin.X, f.Origin.Y, f.Origin.Z };
                        sb.Append(b > 0 ? ",[" : "[");
                        for (int k = 0; k < 12; k++) sb.Append(k > 0 ? "," : "").Append(row[k].ToString("F6", CultureInfo.InvariantCulture));
                        sb.Append("]");
                    }
                    sb.Append("]}");
                    File.WriteAllText(Path.Combine(dir, name + kind + (mended ? "-mended" : "-old") + ".json"), sb.ToString());
                }
        }
    }
}
