using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    /// <summary>A moor's ground as a Terrain draws it (12-25): Dunnottar's hill, its way worn into it.</summary>
    public sealed class ScotsMoorGroundTests
    {
        private static DataNode File([CallerFilePath] string here = null)
        {
            string unity = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", "..", "..", "..", ".."));
            string path = Path.Combine(unity, "Assets", "StreamingAssets", "Content", "stories", "dunnottar", "place.json");
            return Data.ParseJson(System.IO.File.ReadAllText(path), "place.json");
        }

        [Test]
        public void TheHillsMoorHasItsWayAndDrawsBoth()
        {
            List<ScotsMoorGround> moors = ScotsMoorGround.Of(File());
            Assert.That(moors.Count, Is.EqualTo(1));
            ScotsMoorGround moor = moors[0];
            Assert.That(moor.Ways.Count, Is.EqualTo(1), "the hill's way, and not the road down the neck");
            Assert.That(new List<string>(moor.Draws()), Is.EquivalentTo(new[] { "hill-moor", "hill-way", "top:hill" }));
        }

        [Test]
        public void WhereTheManBeginsAndWhereTheFireLiesNoTussockAndNoPoolStands()
        {
            ScotsMoorGround moor = ScotsMoorGround.Of(File())[0];
            Assert.That(moor.Clearings.Count, Is.GreaterThanOrEqualTo(4), "the kept points, two tents and the fire");
            foreach (double[] man in new[] { new[] { -152.0, 0.0 }, new[] { -146.0, 0.0 }, new[] { -143.6, 1.5 }, new[] { -153.7, 1.7 }, new[] { -153.4, -1.9 }, new[] { -168.0, 0.0 } })
                Assert.That(moor.Blades(man[0], man[1]), Is.EqualTo(0).Within(1e-9), "a tussock under the story's man at " + man[0] + ", " + man[1]);
            foreach (double[] c in moor.Clearings)
                for (int k = 0; k < 24; k++)
                {
                    double a = 2 * Math.PI * k / 24, r = c[2] * (k % 3) / 2.0, x = c[0] + Math.Cos(a) * r, z = c[1] + Math.Sin(a) * r;
                    if (!moor.Holds(x, z)) continue;
                    Assert.That(moor.Blades(x, z), Is.EqualTo(0).Within(1e-9), "a tussock at " + x.ToString("0.0") + ", " + z.ToString("0.0"));
                    Assert.That(moor.At(x, z).Water, Is.EqualTo(0).Within(1e-9), "a pool at " + x.ToString("0.0") + ", " + z.ToString("0.0"));
                    Assert.That(moor.High(x, z) - moor.Y, Is.LessThanOrEqualTo(0.02));
                }
        }

        [Test]
        public void TheDrawnGroundIsNeverOverAMansSolesAndNotAtAllOnTheWay()
        {
            ScotsMoorGround moor = ScotsMoorGround.Of(File())[0];
            var cover = new float[ScotsMoorGround.Covers];
            double[] shares = new double[ScotsMoorGround.Covers];
            int n = 0;
            for (double x = moor.X0; x <= moor.X1; x += 0.37)
                for (double z = moor.Z0; z <= moor.Z1; z += 0.41, n++)
                {
                    // the men stand on the floor: at most 2 cm of drawn ground over it anywhere, none on the worn way; its shape goes down
                    double high = moor.High(x, z) - moor.Y;
                    Assert.That(high, Is.InRange(-0.09, 0.02), "at " + x + ", " + z);
                    if (moor.At(x, z).Worn > 0.95) Assert.That(high, Is.LessThanOrEqualTo(0.005), "on the way at " + x + ", " + z);
                    moor.Cover(x, z, cover);
                    float sum = 0;
                    for (int k = 0; k < cover.Length; k++) { Assert.That(cover[k], Is.InRange(0f, 1f)); sum += cover[k]; shares[k] += cover[k]; }
                    Assert.That(sum, Is.EqualTo(1f).Within(1e-4));
                    Assert.That(moor.Blades(x, z), Is.InRange(0.0, 1.0));
                }
            // the moor is mostly grass and heath, some of each; the worn earth and the water are a little of it, and there is some of each
            Assert.That(shares[ScotsMoorGround.Grass] / n, Is.InRange(0.3, 0.75));
            Assert.That(shares[ScotsMoorGround.Heath] / n, Is.InRange(0.15, 0.6));
            Assert.That(shares[ScotsMoorGround.Earth] / n, Is.InRange(0.02, 0.2));
            Assert.That(shares[ScotsMoorGround.Water] / n, Is.InRange(0.001, 0.06));
        }

        [Test]
        public void TheWayIsBareInItsMiddleAndGrownAPaceOffIt()
        {
            ScotsMoorGround moor = ScotsMoorGround.Of(File())[0];
            double[] p = moor.Ways[0].Points;
            int bare = 0, grown = 0, tried = 0;
            for (int i = 0; i + 3 < p.Length; i += 2)
                for (double t = 0.1; t < 1; t += 0.2, tried++)
                {
                    double x = p[i] + (p[i + 2] - p[i]) * t, z = p[i + 1] + (p[i + 3] - p[i + 1]) * t;
                    double dx = p[i + 2] - p[i], dz = p[i + 3] - p[i + 1], len = Math.Sqrt(dx * dx + dz * dz);
                    // (worn through in its middle; what grows there is the crown between the ruts)
                    if (moor.At(x, z).Worn > 0.9) bare++;
                    double ox = x - dz / len * 3, oz = z + dx / len * 3;
                    if (moor.At(ox, oz).Worn < 0.05) grown++;
                }
            Assert.That(bare, Is.GreaterThan(tried * 0.85), "the way's middle bare");
            Assert.That(grown, Is.EqualTo(tried), "three metres off the way nothing is worn");
        }

        // MOOR_PICTURE=<file.ppm>: the covers as a picture for a look outside Unity, 8 texels a metre (no check: a tool).
        [Test]
        public void ALookAtTheCovers()
        {
            string to = Environment.GetEnvironmentVariable("MOOR_PICTURE");
            if (string.IsNullOrEmpty(to)) Assert.Ignore("no MOOR_PICTURE");
            ScotsMoorGround moor = ScotsMoorGround.Of(File())[0];
            // a stretch of it round the way's middle
            double x0 = -170, x1 = -120, z0 = -12, z1 = 18;
            int w = (int)((x1 - x0) * 8), h = (int)((z1 - z0) * 8);
            var bytes = new byte[w * h * 3];
            var cover = new float[ScotsMoorGround.Covers];
            double[][] colours = { new[] { 0.2, 0.17, 0.14 }, new[] { 0.4, 0.37, 0.25 }, new[] { 0.17, 0.14, 0.12 }, new[] { 0.5, 0.6, 0.75 } };
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    double x = x0 + (i + 0.5) / 8, z = z1 - (j + 0.5) / 8;
                    moor.Cover(x, z, cover);
                    double light = 0.75 + 4 * (moor.High(x + 0.06, z) - moor.High(x - 0.06, z)) + 0.5 * moor.Blades(x, z) * 0.3;
                    for (int c = 0; c < 3; c++)
                    {
                        double v = 0;
                        for (int k = 0; k < cover.Length; k++) v += cover[k] * colours[k][c];
                        bytes[(j * w + i) * 3 + c] = (byte)Math.Max(0, Math.Min(255, 255 * Math.Sqrt(Math.Max(0, v * light)) ));
                    }
                }
            using FileStream stream = System.IO.File.Create(to);
            byte[] head = System.Text.Encoding.ASCII.GetBytes("P6\n" + w + " " + h + "\n255\n");
            stream.Write(head, 0, head.Length);
            stream.Write(bytes, 0, bytes.Length);
        }
    }
}
