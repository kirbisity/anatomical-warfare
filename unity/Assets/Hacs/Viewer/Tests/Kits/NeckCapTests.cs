using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>Whatever is worn round a neck, no neck comes through it, thin or stout (<see cref="NeckCap"/>). No UnityEngine here.</summary>
    public sealed class NeckCapTests
    {
        private static IEnumerable<string> Names => KitRecipes.All.Keys;
        private static readonly Dictionary<string, KitFile> Files = new Dictionary<string, KitFile>();

        private static KitFile Near(string name)
        {
            string file = KitRecipes.All[name].File;
            if (!Files.TryGetValue(file, out KitFile whole))
            {
                string root = TestContext.CurrentContext.TestDirectory;
                while (!Directory.Exists(Path.Combine(root, "Assets"))) root = Path.GetDirectoryName(root);
                Files[file] = whole = KitFile.Read(File.ReadAllBytes(Path.Combine(root, "Assets", "Hacs", "Viewer", "Resources", "Armour", "Kits", file + ".near.kit.bytes")), file);
            }
            return whole.Only(name, KitRecipes.All[name].Parts);
        }

        /// <summary>A neck as a round post of a radius, from the collar bones to the jaw.</summary>
        private static float[] Post(in BoneFrame neck, double radius, out string[] regions)
        {
            var points = new List<float>();
            // (in the middle of the measure's cells, 5 mm and 5 degrees: a point on the line between two belongs to either)
            for (double up = -0.0325; up < 0.10; up += 0.005)
                for (int a = 0; a < 72; a++)
                {
                    double turn = (a + 0.5) * Math.PI / 36;
                    D3 p = D3.Add(D3.Add(neck.Origin, D3.Scale(neck.Y, up)), D3.Add(D3.Scale(neck.X, Math.Cos(turn) * radius), D3.Scale(neck.Z, Math.Sin(turn) * radius)));
                    points.Add((float)p.X); points.Add((float)p.Y); points.Add((float)p.Z);
                }
            regions = new string[points.Count / 3];
            for (int v = 0; v < regions.Length; v++) regions[v] = "skin";
            return points.ToArray();
        }

        [Test]
        public void NoNeckComesThroughWhatIsRoundIt([ValueSource(nameof(Names))] string name, [Values(0.045, 0.060, 0.075, 0.090)] double radius)
        {
            KitFile kit = Near(name);
            BoneFrame[] bind = KitBodies.Bind(kit.Body, out _);
            NeckCap cap = NeckCap.Of(kit, null, bind, bind, null, 1, KitWearer.GirthMost);
            if (cap == null) Assert.Ignore("nothing round the neck");
            float[] points = Post(bind[Rig.Neck], radius, out string[] regions), was = (float[])points.Clone();
            var inside = new bool[regions.Length];
            cap.TuckIn(points, regions, inside);
            for (int v = 0; v < regions.Length; v++)
            {
                var p = new D3(points[v * 3], points[v * 3 + 1], points[v * 3 + 2]);
                D3 again = cap.In(p);
                Assert.That(D3.Length(D3.Sub(again, p)), Is.LessThan(1e-5), name + ": still outside the cloth at point " + v);
                D3 moved = D3.Sub(p, new D3(was[v * 3], was[v * 3 + 1], was[v * 3 + 2]));
                Assert.That(D3.Length(moved), Is.LessThan(NeckCap.Over + NeckCap.Covered + 1e-4));
            }
        }

        /// <summary>A collar closed all round hides the neck within it, below its rim: nothing is left there to come through as he turns his head.</summary>
        [TestCase("KnightMaid")]
        [TestCase("KnightWhite")]
        [TestCase("KnightHarness")]
        public void TheNeckWellUnderAClosedCollarIsNotDrawn(string name)
        {
            KitFile kit = Near(name);
            BoneFrame[] bind = KitBodies.Bind(kit.Body, out _);
            NeckCap cap = NeckCap.Of(kit, null, bind, bind, null, 1, KitWearer.GirthMost);
            int hidden = 0;
            for (int a = 0; a < 72; a++)
            {
                double turn = a * Math.PI / 36;
                D3 p = D3.Add(D3.Add(bind[Rig.Neck].Origin, D3.Scale(bind[Rig.Neck].Y, 0.045)), D3.Add(D3.Scale(bind[Rig.Neck].X, Math.Cos(turn) * 0.07), D3.Scale(bind[Rig.Neck].Z, Math.Sin(turn) * 0.07)));
                if (cap.Hides(p)) hidden++;
            }
            Assert.That(hidden, Is.EqualTo(72));
        }

        /// <summary>What comes off with a helmet hides nothing: with the hood gone the neck is there.</summary>
        [Test]
        public void AHoodThatComesOffHidesNoNeck()
        {
            KitFile kit = Near("FootBrigandine").Only("hood", new[] { "helmet.hood" });
            BoneFrame[] bind = KitBodies.Bind(kit.Body, out _);
            NeckCap cap = NeckCap.Of(kit, null, bind, bind, null, 1, KitWearer.GirthMost);
            Assert.That(cap, Is.Not.Null);
            float[] points = Post(bind[Rig.Neck], 0.07, out string[] regions);
            var inside = new bool[regions.Length];
            cap.TuckIn(points, regions, inside);
            Assert.That(inside, Has.None.True);
        }
    }
}
