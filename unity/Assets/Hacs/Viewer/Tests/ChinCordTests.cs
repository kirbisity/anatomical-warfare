using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// The straw hat's chin cords (ChinCord): cut out of the hat as the looks are finished, and laid on a lead's head (with his hat's fit) and on a crowd template's
    /// coarse head (the cords alone). On each: the knot under the chin on the middle line, every cord point outside the skin and the cord's middle within a few
    /// millimetres of it, the two sides each other's mirror. Pure: no scene, the looks and faces files only.
    /// </summary>
    public class ChinCordTests
    {
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static FaceData _data;
        private static FaceData Data => _data ??= FaceData.Load(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-faces.bytes")));
        private static HelmetLooks _looks;
        private static HelmetLooks Looks
        {
            get
            {
                if (_looks != null) return _looks;
                _looks = HelmetLooks.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks.bytes")), File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks-paint.bytes")));
                HelmetLookDress.Apply(_looks);
                return _looks;
            }
        }

        [Test]
        public void TheKasaIsCutInTwo_TheHatKeepsNoCord()
        {
            HelmetLooks looks = Looks;
            int kasa = Array.FindIndex(looks.File.Pieces, p => p.FitKind == "kasa");
            Assert.GreaterOrEqual(kasa, 0, "a kasa in the looks");
            HelmetPiece hat = looks.File.Pieces[kasa];
            HelmetPiece cord = ChinCord.CordOf(hat);
            Assert.IsNotNull(cord, "its cords cut out");
            Assert.AreEqual(hat.Group, cord.Group);
            Assert.AreEqual(hat.Anchor, cord.Anchor);
            ChinCord.Parts parts = ChinCord.Of(cord, RadiusOf(looks, hat));
            Assert.AreEqual(2, parts.Cords.Count, "two cords");
            Assert.AreEqual(1, parts.Knots.Count, "one knot");
            Assert.IsFalse(ChinCord.Of(hat, RadiusOf(looks, hat)).Any, "the hat keeps no cord");
        }

        [TestCase("japanese-m1", false)]
        [TestCase("korean-m2", false)]
        [TestCase("japanese-m1", true)]
        [TestCase("chinese-m2", true)]
        public void TheCordIsLaidUnderTheChin(string face, bool crowd)
        {
            HelmetLooks looks = Looks;
            int kasa = Array.FindIndex(looks.File.Pieces, p => p.FitKind == "kasa");
            double r = RadiusOf(looks, looks.File.Pieces[kasa]);
            var s = new FaceStudio.Subject { FaceId = face, Female = false, Build = "N", FacialHair = "none", HairStyle = "cleanShort", Label = face };
            HeadGeometry g = HeadGeometries.Build(Data, FaceStudio.Record(Data, s), false, r, crowd, drawn: true);
            List<string> wrong = Check(looks.File, new[] { kasa }, r, g, crowd, out string measured);
            TestContext.WriteLine(face + (crowd ? " crowd: " : " lead: ") + measured);
            Assert.IsEmpty(wrong, string.Join("; ", wrong));
        }

        private static double RadiusOf(HelmetLooks looks, HelmetPiece hat)
        {
            double r = looks.RadiusOf(HelmetLookDress.LookOf(hat.Key, hat.Group));
            return r > 0 ? r : 0.098;
        }

        /// <summary>
        /// Lay the tied hats among <paramref name="pieces"/> on the head <paramref name="g"/> (made on the bake's radius <paramref name="r"/>) as a lead's (the hat's
        /// fit, <see cref="HelmetFit.Of"/>) or a crowd template's (the cords alone, <see cref="HelmetFit.Cords"/>), and say what is wrong with the cords (none: right).
        /// </summary>
        public static List<string> Check(HelmetMeshFile file, int[] pieces, double r, HeadGeometry g, bool crowd, out string measured)
        {
            var wrong = new List<string>();
            var head = new FitHead(g.Positions, g.Normals, g.Uvs, g.SkullVertices, true, r);
            ManFit fit = crowd ? HelmetFit.Cords(file, pieces, head) : HelmetFit.Of(file, pieces, head);
            measured = "";
            int k = Array.FindIndex(pieces, p => ChinCord.CordOf(file.Pieces[p]) != null);
            if (k < 0) { wrong.Add("no piece with cords"); return wrong; }
            float[] laid = fit?.CordLaid?[k];
            if (laid == null) { wrong.Add("no cord laid"); return wrong; }
            HelmetPiece cord = ChinCord.CordOf(file.Pieces[pieces[k]]);
            ChinCord.Parts parts = ChinCord.Of(cord, r);
            // (signed, metres: along the nearest skin point's normal)
            double Off(double x, double y, double z)
            {
                int best = 0;
                double least = double.MaxValue;
                for (int i = 0; i < g.SkullVertices; i++)
                {
                    double dx = x - g.Positions[i * 3], dy = y - g.Positions[i * 3 + 1], dz = z - g.Positions[i * 3 + 2];
                    double d = dx * dx + dy * dy + dz * dz;
                    if (d < least) { least = d; best = i; }
                }
                double nx = g.Normals[best * 3], ny = g.Normals[best * 3 + 1], nz = g.Normals[best * 3 + 2], length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                return ((x - g.Positions[best * 3]) * nx + (y - g.Positions[best * 3 + 1]) * ny + (z - g.Positions[best * 3 + 2]) * nz) / Math.Max(length, 1e-9);
            }
            double[] Middle(int[] ring)
            {
                double x = 0, y = 0, z = 0;
                foreach (int v in ring) { x += laid[v * 3]; y += laid[v * 3 + 1]; z += laid[v * 3 + 2]; }
                return new[] { x / ring.Length, y / ring.Length, z / ring.Length };
            }
            var sides = new List<double[][]>();
            double nearest = double.MaxValue, farthest = 0, lowestPoint = double.MaxValue;
            foreach (int[][] rings in parts.Cords)
            {
                var middles = rings.Select(Middle).ToArray();
                sides.Add(middles);
                foreach (double[] m in middles)
                {
                    double off = Off(m[0], m[1], m[2]);
                    nearest = Math.Min(nearest, off); farthest = Math.Max(farthest, off);
                }
                foreach (int[] ring in rings) foreach (int v in ring) lowestPoint = Math.Min(lowestPoint, Off(laid[v * 3], laid[v * 3 + 1], laid[v * 3 + 2]));
            }
            if (lowestPoint <= 0) wrong.Add($"a cord point {lowestPoint * 1000:F1} mm inside the skin");
            if (farthest > 0.008) wrong.Add($"a cord's middle {farthest * 1000:F1} mm off the skin");
            if (sides.Count == 2)
            {
                double worst = 0;
                for (int i = 0; i < Math.Min(sides[0].Length, sides[1].Length); i++)
                    worst = Math.Max(worst, Math.Max(Math.Abs(sides[0][i][0] - sides[1][i][0]), Math.Max(Math.Abs(sides[0][i][1] - sides[1][i][1]), Math.Abs(sides[0][i][2] + sides[1][i][2]))));
                if (worst > 0.006) wrong.Add($"the sides differ by {worst * 1000:F1} mm from mirrored");
                measured += $"mirror within {worst * 1000:F1} mm; ";
            }
            else wrong.Add(sides.Count + " cords");
            measured += $"cord middles {nearest * 1000:F1} to {farthest * 1000:F1} mm off the skin, every point at least {lowestPoint * 1000:F1} mm out; ";
            foreach (int[] knot in parts.Knots)
            {
                double[] m = Middle(knot);
                int best = 0;
                double least = double.MaxValue;
                for (int i = 0; i < g.SkullVertices; i++)
                {
                    double dx = m[0] - g.Positions[i * 3], dy = m[1] - g.Positions[i * 3 + 1], dz = m[2] - g.Positions[i * 3 + 2];
                    double d = dx * dx + dy * dy + dz * dz;
                    if (d < least) { least = d; best = i; }
                }
                double ny = g.Normals[best * 3 + 1] / Math.Max(1e-9, Math.Sqrt(g.Normals[best * 3] * g.Normals[best * 3] + g.Normals[best * 3 + 1] * g.Normals[best * 3 + 1] + g.Normals[best * 3 + 2] * g.Normals[best * 3 + 2]));
                measured += $"knot at ({m[0] / r:F2}, {m[1] / r:F2}, {m[2] / r:F3}) r, {Off(m[0], m[1], m[2]) * 1000:F1} mm off skin facing {ny:F2} down";
                if (Math.Abs(m[2]) > 0.01 * r) wrong.Add($"the knot {m[2] * 1000:F1} mm off the middle line");
                if (ny > -0.5) wrong.Add($"the knot's skin faces {ny:F2} (not the chin's underside)");
                if (m[0] < 0.3 * r) wrong.Add($"the knot {m[0] / r:F2} r forward: on the throat");
                double off = Off(m[0], m[1], m[2]);
                if (off < 0.002 || off > 0.012) wrong.Add($"the knot {off * 1000:F1} mm off the skin");
            }
            if (parts.Knots.Count != 1) wrong.Add(parts.Knots.Count + " knots");
            return wrong;
        }
    }
}
