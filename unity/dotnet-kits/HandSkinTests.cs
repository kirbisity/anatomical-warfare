using System;
using System.IO;
using Hacs.Viewer;
using NUnit.Framework;

namespace Hacs.Kits.Tests
{
    /// <summary>The anatomy drawn on a bare hand and foot (HandSkin): where it should lie, and no steeper than skin is. HACS_SKIN_PICTURE: a folder to lay its heights in as pictures.</summary>
    public class HandSkinTests
    {
        private static float At(float[] sheet, (double X, double Y) at) => sheet[(int)(at.Y * HandSkin.Size / 2) * HandSkin.Size + (int)(at.X * HandSkin.Size)];

        [Test]
        public void TheKnucklesAndTendonsStandOverTheHollowsBetweenThem()
        {
            HandSkin.Maps maps = HandSkin.Of().Result;
            Picture(maps);
            for (int f = 0; f < 3; f++)
            {
                double w = HandForm.KnuckleAt(f), next = HandForm.KnuckleAt(f + 1);
                Assert.That(At(maps.Lean, HandForm.SheetAt(false, 1, w)), Is.GreaterThan(0.001));
                Assert.That(At(maps.Lean, HandForm.SheetAt(false, 0.97, (w + next) / 2)), Is.LessThan(0));
                Assert.That(At(maps.Lean, HandForm.SheetAt(false, 0.55, w * 0.74)), Is.GreaterThan(0.0008));
                Assert.That(Math.Abs(At(maps.Lean, HandForm.SheetAt(true, 0.5, w))), Is.LessThan(1e-6), "the palm shows no tendon");
            }
            (double mid, _, double root, double length) = Footwear.ToeAt(0);
            HandSkin.FootAt(root + Footwear.Lean * mid, mid, out float u, out float v);
            Assert.That(v, Is.GreaterThan(0.5f));
            Assert.That(maps.Lean[(int)(v * HandSkin.Size) * HandSkin.Size + (int)(u * HandSkin.Size)], Is.GreaterThan(0.0008), "the big toe's tendon");
            HandSkin.FootAt(root + 0.8 * length + Footwear.Lean * mid, mid * 1.045, out u, out v);
            Assert.That(maps.Form[((int)(v * HandSkin.Size) * HandSkin.Size + (int)(u * HandSkin.Size)) * 4 + 3], Is.GreaterThan(150), "its nail");
            float steep = 0;
            for (int i = 0; i < maps.Slopes.Length; i++) steep = Math.Max(steep, Math.Abs(maps.Slopes[i]) / (i < maps.Slopes.Length / 2 ? 0.00046f : i % 2 == 0 ? 0.00025f : 0.0011f));
            TestContext.Out.WriteLine("steepest " + steep);
            Assert.That(steep, Is.LessThan(1.6f));
        }

        private static void Picture(HandSkin.Maps maps)
        {
            string folder = Environment.GetEnvironmentVariable("HACS_SKIN_PICTURE");
            if (string.IsNullOrEmpty(folder)) return;
            using (var file = new BinaryWriter(File.Create(Path.Combine(folder, "hand-skin.pgm"))))
            {
                int n = HandSkin.Size;
                file.Write(System.Text.Encoding.ASCII.GetBytes("P5 " + n + " " + n + " 255\n"));
                for (int y = n - 1; y >= 0; y--)
                    for (int x = 0; x < n; x++)
                    {
                        int q = y * n + x;
                        file.Write((byte)Math.Min(255, Math.Max(0, 128 + 255 * (-(maps.Slopes[q * 4] + maps.Slopes[q * 4 + 2]) * 1000 + (maps.Slopes[q * 4 + 1] + maps.Slopes[q * 4 + 3]) * 1000) * 1.2)));
                    }
            }
        }

        [Test]
        public void ALeanHandShowsMoreThanAFatOne()
        {
            Assert.That(HandSkin.Shows(0, 0), Is.LessThan(0.2f));
            Assert.That(HandSkin.Shows(0.8f, 0.1f), Is.GreaterThan(0.7f));
            Assert.That(HandSkin.Shows(0.05f, 0.95f), Is.GreaterThan(0.9f));
        }
    }
}
