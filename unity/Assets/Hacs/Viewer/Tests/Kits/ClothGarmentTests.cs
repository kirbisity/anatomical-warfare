using System;
using System.IO;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>The simulated cloth's tables (<see cref="ClothGarment"/>) from a mesh's own record: what hangs loose is cloth, where it meets what does not it is sewn. No UnityEngine here.</summary>
    public sealed class ClothGarmentTests
    {
        /// <summary>A tube of <paramref name="rows"/> rings hanging from y = 1, its top two rings fitted (not loose), looser the further down.</summary>
        private static ClothInput Tube(int sides, int rows)
        {
            int n = sides * rows;
            var m = new ClothInput { Name = "tube", Vertices = n, Positions = new float[n * 3], Normals = new float[n * 3], SkinIndex = new int[n * 4], SkinWeight = new float[n * 4], Loose = new float[n] };
            for (int r = 0; r < rows; r++)
                for (int s = 0; s < sides; s++)
                {
                    int v = r * sides + s;
                    double a = 2 * Math.PI * s / sides;
                    m.Positions[v * 3] = (float)(0.1 * Math.Cos(a)); m.Positions[v * 3 + 1] = 1 - 0.03f * r; m.Positions[v * 3 + 2] = (float)(0.1 * Math.Sin(a));
                    m.Normals[v * 3] = (float)Math.Cos(a); m.Normals[v * 3 + 2] = (float)Math.Sin(a);
                    m.SkinWeight[v * 4] = 1;
                    m.Loose[v] = r < 2 ? 0 : (float)(r - 1) / (rows - 2);
                }
            var index = new System.Collections.Generic.List<int>();
            for (int r = 0; r + 1 < rows; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = r * sides + s, b = r * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                    index.AddRange(new[] { a, b, c, b, d, c });
                }
            m.Indices = index.ToArray();
            return m;
        }

        [Test]
        public void ClothRoundTheLegsIsLeftToTheBodyButALooseEndIsNot()
        {
            int was = ClothGarment.Spec.Parts;
            try
            {
                // the tube on a bone of the legs: it goes round them
                ClothInput legs = Tube(12, 10);
                legs.Lower = new[] { true };
                ClothGarment.Spec.Parts = 0;
                Assert.That(ClothGarment.Of(legs), Is.Null, "nothing of a skirt is cloth");
                ClothGarment.Spec.Parts = 1;
                Assert.That(ClothGarment.Of(legs)?.Free, Is.EqualTo(12 * 8), "asked for, all of it is");
                // the same tube on an arm: a sleeve
                ClothGarment.Spec.Parts = 0;
                ClothInput arm = Tube(12, 10);
                arm.Lower = new[] { false };
                Assert.That(ClothGarment.Of(arm)?.Free, Is.EqualTo(12 * 8));
                // the tube pressed flat (1 cm thick) on the hips: a sash's tail
                ClothInput tail = Tube(12, 10);
                tail.Lower = new[] { true };
                for (int v = 0; v < tail.Vertices; v++) tail.Positions[v * 3 + 2] *= 0.05f;
                ClothGarment g = ClothGarment.Of(tail);
                Assert.That(g?.Free, Is.EqualTo(12 * 8), "a flat piece is a loose end");
                Assert.That(g.Round, Is.EqualTo(0));
            }
            finally { ClothGarment.Spec.Parts = was; }
        }

        [Test]
        public void ATubeHangsFromWhereItIsFitted()
        {
            const int sides = 12, rows = 10;
            ClothGarment g = ClothGarment.Of(Tube(sides, rows));
            Assert.That(g, Is.Not.Null);
            TestContext.Progress.WriteLine(g.Says());
            Assert.That(g.Free, Is.EqualTo(sides * (rows - 2)), "every loose point is cloth");
            Assert.That(g.Sewn, Is.EqualTo(sides), "and the ring over them is where it is sewn; the ring over that is no cloth's");
            Assert.That(g.Islands, Is.EqualTo(1));
            Assert.That(g.IslandsHung, Is.EqualTo(0));
            Assert.That(g.Longest, Is.EqualTo(0.03 * (rows - 2)).Within(0.02), "the hem's tether is the cloth's length down the tube");
            // no two of a colour linked; every free point tethered to a sewn one; a fan a triangle
            for (int c = 0; c < g.ColourFrom.Length; c++)
                for (int p = g.ColourFrom[c]; p < g.ColourFrom[c] + g.ColourCount[c]; p++)
                {
                    Assert.That(g.Rest[p * 4 + 3], Is.EqualTo(1f));
                    for (int k = 0; k < g.Range[p * 4 + 1]; k++)
                    {
                        int to = (int)g.Links[(g.Range[p * 4] + k) * 4];
                        Assert.That(to < g.ColourFrom[c] || to >= g.ColourFrom[c] + g.ColourCount[c], "a link within colour " + c);
                    }
                    int sewn = (int)g.Info[p * 4];
                    Assert.That(sewn, Is.GreaterThanOrEqualTo(g.Free));
                    Assert.That(g.Info[p * 4 + 3], Is.EqualTo(1f), "the normal as the mesh has it");
                }
            Assert.That(g.ColourFrom.Length, Is.LessThanOrEqualTo(12));
            int mapped = 0;
            foreach (int p in g.Map) if (p >= 0) mapped++;
            Assert.That(mapped, Is.EqualTo(g.Free));
        }

        [Test]
        public void ClothWithNothingFittedHangsByItsTightestPoints()
        {
            ClothInput m = Tube(8, 6);
            for (int v = 0; v < m.Vertices; v++) m.Loose[v] = 0.3f + 0.1f * (v / 8);
            ClothGarment g = ClothGarment.Of(m);
            Assert.That(g.IslandsHung, Is.EqualTo(1));
            Assert.That(g.Sewn, Is.EqualTo(8), "its top ring");
        }

        [Test]
        public void NothingLooseIsNoGarment()
        {
            ClothInput m = Tube(8, 6);
            Array.Clear(m.Loose, 0, m.Loose.Length);
            Assert.That(ClothGarment.Of(m), Is.Null);
        }

        /// <summary>The kits in the game: only their parts of cloth alone are cloth (a panel with studs rides its bones).</summary>
        [Test]
        public void TheKitsOfTheGame()
        {
            string folder = AppContext.BaseDirectory;
            while (folder != null && !Directory.Exists(Path.Combine(folder, "Assets", "Hacs", "Viewer", "Resources", "Armour", "Kits"))) folder = Path.GetDirectoryName(folder);
            if (folder == null) Assert.Ignore("the kits' folder is not here");
            foreach (string path in Directory.GetFiles(Path.Combine(folder, "Assets", "Hacs", "Viewer", "Resources", "Armour", "Kits"), "*.near.kit.bytes"))
            {
                KitFile kit = KitFile.Read(File.ReadAllBytes(path), Path.GetFileName(path));
                ClothGarment g = ClothGarment.Of(ClothInputs.OfKit(kit, kit.HeightM, kit.Kit));
                TestContext.Progress.WriteLine(g == null ? kit.Kit + ": nothing hangs loose" : g.Says());
                if (g == null) continue;
                Assert.That(g.Sewn, Is.GreaterThan(0));
                Assert.That(g.ColourFrom.Length, Is.LessThanOrEqualTo(24));
                for (int v = 0; v < kit.Vertices; v++)
                    if (g.Map[v] >= 0) Assert.That(new[] { "cloth", "cloth_light", "cloth_dark", "sleeve", "sash", "tuft" }, Has.Member(kit.Zones[kit.Zone[v]]));
            }
        }
    }
}
