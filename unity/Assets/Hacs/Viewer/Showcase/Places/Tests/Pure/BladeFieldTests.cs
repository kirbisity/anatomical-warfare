using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // The indirect blades' maths (terrain design S1, section 2.5; PlaceBlades.compute does it again): blades thin with distance from all of them to none at the
    // reach and widen as the page's rings do, each stands where it stood whatever the camera does, a lower scale takes some of the same blades away, none pops,
    // a cell's group looks only at the slots that can grow, and the budget is the design's (about 40 m on the laptop, 25 m at a quarter on the phone).
    public sealed class BladeFieldTests
    {
        private static readonly BladeField.Lod Pc = BladeField.Lod.For(PlaceTier.Pc), Phone = BladeField.Lod.For(PlaceTier.Phone);
        private static int Slots => BladeField.Slots(BladeField.WebPerSquareMetre);

        [Test]
        public void TheSwardIsThePagesFinest()
        {
            Assert.That(BladeField.WebPerSquareMetre, Is.EqualTo(110000.0 / 256).Within(1e-9));
            Assert.That(Slots, Is.EqualTo(1719), "(2 m cells: 4 m2 at 429.7 a m2)");
            Assert.That(Pc.Reach, Is.EqualTo(40));
            Assert.That(Phone.Reach, Is.EqualTo(25));
        }

        [Test]
        public void TheKeepIsAllNearNoneAtTheReachAndNeverRisesBetween()
        {
            foreach (BladeField.Lod lod in new[] { Pc, Phone })
            {
                Assert.That(lod.Keep(0), Is.EqualTo(1));
                Assert.That(lod.Keep(lod.Near), Is.EqualTo(1));
                Assert.That(lod.Keep(lod.Reach), Is.EqualTo(0));
                Assert.That(lod.Keep(lod.Reach + 10), Is.EqualTo(0));
                double last = 1;
                for (double d = 0; d <= lod.Reach; d += 0.05)
                {
                    double k = lod.Keep(d);
                    Assert.That(k, Is.LessThanOrEqualTo(last + 1e-12), "at " + d + " m");
                    Assert.That(k, Is.InRange(0.0, 1.0));
                    last = k;
                }
            }
            // (the falloff: (6 / 12)^2 at 12 m on the laptop)
            Assert.That(Pc.Keep(12), Is.EqualTo(0.25).Within(1e-12));
        }

        [Test]
        public void ABladeIsWidenedAsThePagesRingsAreToCoverTheSameGround()
        {
            Assert.That(BladeField.Widen(1), Is.EqualTo(1));
            Assert.That(BladeField.Widen(0.25), Is.EqualTo(2).Within(1e-12));
            Assert.That(BladeField.Widen(0), Is.EqualTo(8));
            // (the cover kept: blades a metre times width, the share kept times the widening, is sqrt(keep): at 40 m's least keep still a seventh of the near's)
            Assert.That(Pc.Least * BladeField.Widen(Pc.Least), Is.EqualTo(Math.Sqrt(Pc.Least)).Within(1e-12));
        }

        [Test]
        public void TheHashIsPcgsAndItsNumbersAreEvenAndTheirOwn()
        {
            // (pcg_hash, worked by hand: state = 0 * 747796405 + 2891336453; word = ((state >> ((state >> 28) + 4)) ^ state) * 277803737; (word >> 22) ^ word)
            unchecked
            {
                uint state = 2891336453u;
                uint word = ((state >> (int)((state >> 28) + 4u)) ^ state) * 277803737u;
                Assert.That(BladeField.Hash(0), Is.EqualTo((word >> 22) ^ word));
            }
            double sum = 0;
            int n = 0;
            var buckets = new int[10];
            for (int cx = -20; cx < 20; cx++)
                for (int slot = 0; slot < 200; slot++)
                {
                    double r = BladeField.Random(cx, 7, slot, 3);
                    Assert.That(r, Is.GreaterThanOrEqualTo(0).And.LessThan(1));
                    sum += r;
                    buckets[(int)(r * 10)]++;
                    n++;
                }
            Assert.That(sum / n, Is.EqualTo(0.5).Within(0.01));
            foreach (int b in buckets) Assert.That(b, Is.InRange(n / 10 * 0.9, n / 10 * 1.1));
            Assert.That(BladeField.Random(3, 4, 5, 0), Is.Not.EqualTo(BladeField.Random(3, 4, 5, 1)));
            Assert.That(BladeField.Random(3, 4, 5, 0), Is.Not.EqualTo(BladeField.Random(4, 3, 5, 0)));
        }

        [Test]
        public void ABladeStandsWhereItStoodWhateverTheCameraDoes()
        {
            for (int slot = 0; slot < 50; slot++)
            {
                BladeField.Blade a = BladeField.At(5, -3, slot, Slots, 0, 0, 1.6, Pc, 1, null), b = BladeField.At(5, -3, slot, Slots, 30, -12, 8, Pc, 0.4, null);
                Assert.That(b.X, Is.EqualTo(a.X));
                Assert.That(b.Z, Is.EqualTo(a.Z));
                Assert.That(b.Threshold, Is.EqualTo(a.Threshold));
                Assert.That(b.R1, Is.EqualTo(a.R1));
                Assert.That(a.X, Is.InRange(10.0, 12.0));
                Assert.That(a.Z, Is.InRange(-6.0, -4.0));
            }
        }

        [Test]
        public void ALowerScaleTakesSomeOfTheSameBladesAwayAndAddsNone()
        {
            var cells = new List<(int, int)>();
            for (int cx = -3; cx <= 3; cx++) for (int cz = -3; cz <= 3; cz++) cells.Add((cx, cz));
            int full = 0, half = 0;
            foreach ((int cx, int cz) in cells)
                for (int slot = 0; slot < Slots; slot++)
                {
                    BladeField.Blade a = BladeField.At(cx, cz, slot, Slots, 1, 1, 1.6, Pc, 1, null), b = BladeField.At(cx, cz, slot, Slots, 1, 1, 1.6, Pc, 0.5, null);
                    if (b.Grows) Assert.That(a.Grows, Is.True, "a blade grown at half is grown at full");
                    if (a.Grows) full++;
                    if (b.Grows) half++;
                }
            Assert.That((double)half / full, Is.EqualTo(0.5).Within(0.02));
        }

        [Test]
        public void NoBladePopsAndTheNearSwardKeepsThePagesHeights()
        {
            Assert.That(BladeField.Emerge(0.5, 0.5), Is.EqualTo(0));
            Assert.That(BladeField.Emerge(0.6, 0.5), Is.EqualTo(0));
            Assert.That(BladeField.Emerge(0.499999, 0.5), Is.LessThan(0.08), "(just under its threshold it is short)");
            Assert.That(BladeField.Emerge(0.2, 0.5), Is.EqualTo(1).Within(1e-12));
            Assert.That(BladeField.Emerge(0.99, 1), Is.EqualTo(1), "(where all are wanted, all are full)");
            // (as the wanted share falls past a blade's threshold, its height goes smoothly to nothing)
            double last = 1;
            for (double want = 1; want > 0.3; want -= 0.001)
            {
                double e = BladeField.Emerge(0.3, want);
                Assert.That(e, Is.LessThanOrEqualTo(last + 1e-9));
                Assert.That(last - e, Is.LessThan(0.03), "at want " + want);
                last = e;
            }
        }

        [Test]
        public void ACellsGroupLooksAtEverySlotThatCanGrowAndNoMore()
        {
            foreach (double scale in new[] { 1.0, 0.6, 0.25 })
                for (int cx = -12; cx <= 12; cx += 3)
                {
                    const int cz = 2;
                    double camX = 0.7, camZ = -0.3, height = 1.6;
                    double nearest = BladeField.Distance(BladeField.CellDistance(camX, camZ, cx, cz), 0, height);
                    int looked = BladeField.Looked(Slots, Pc.Keep(nearest), scale);
                    for (int slot = looked; slot < Slots; slot++)
                        Assert.That(BladeField.At(cx, cz, slot, Slots, camX, camZ, height, Pc, scale, null).Grows, Is.False, "cell " + cx + " slot " + slot + " past " + looked);
                }
        }

        [Test]
        public void TheDensityMapThinsTheBladesAndBareGroundHasFewerAndNoSwardNone()
        {
            // (a 2 x 2 near map: full sward, half bare, no sward, sward with bare all)
            var values = new float[] { 0, 1, 1, 0, 0, 1, 1, 0.5f, 0, 0, 1, 0, 0, 0.4f, 1, 1 };
            float[] density = BladeField.DensityFromNearMap(values, 2);
            Assert.That(density[0], Is.EqualTo(1f));
            Assert.That(density[1], Is.EqualTo(0.575f).Within(1e-6));
            Assert.That(density[2], Is.EqualTo(0f));
            Assert.That(density[3], Is.EqualTo(0.15f).Within(1e-6));
            int grown = 0, n = 0;
            for (int cx = 0; cx < 4; cx++)
                for (int slot = 0; slot < Slots; slot++, n++)
                    if (BladeField.At(cx, 0, slot, Slots, 4, 1, 1.6, Pc, 1, (x, z) => 0.575).Grows) grown++;
            Assert.That((double)grown / n, Is.EqualTo(0.575).Within(0.01));
        }

        [Test]
        public void TheLawnStandsWhereTheGroundIsNotBareWhateverTheSward()
        {
            // (live6: full sward, half bare, no sward, sward with bare all: the lawn one less its bareness half again, none on a bare path)
            var values = new float[] { 0, 1, 1, 0, 0, 1, 1, 0.5f, 0, 0, 1, 0, 0, 0.4f, 1, 1 };
            float[] lawn = BladeField.LawnFromNearMap(values, 2);
            Assert.That(lawn[0], Is.EqualTo(1f));
            Assert.That(lawn[1], Is.EqualTo(0.25f).Within(1e-6));
            Assert.That(lawn[2], Is.EqualTo(1f));
            Assert.That(lawn[3], Is.EqualTo(0f));
        }

        [Test]
        public void TheBudgetIsTheDesignsAndTheCountMatchesIt()
        {
            double pc = BladeField.Expected(Pc, BladeField.WebPerSquareMetre, 1, 1);
            double phone = BladeField.Expected(Phone, BladeField.WebPerSquareMetre, 1, 0.25);
            Assert.That(pc, Is.InRange(150000.0, 300000.0), "(the laptop's blades on full sward, 1-2 ms by the design's estimate)");
            Assert.That(phone, Is.LessThan(40000.0), "(the phone's: a quarter to 25 m)");
            Assert.That(BladeField.Expected(Pc, BladeField.WebPerSquareMetre, 1, 0.5), Is.EqualTo(pc / 2).Within(1e-6 * pc));
            // (the blades the cells grow round a camera at the ground are the budget's, give or take the sampling)
            int across = BladeField.CellsAcross(Pc), first = BladeField.CellOf(-Pc.Reach);
            int grown = 0;
            for (int cx = first; cx < first + across; cx++)
                for (int cz = first; cz < first + across; cz++)
                {
                    int looked = BladeField.Looked(Slots, Pc.Keep(BladeField.CellDistance(0, 0, cx, cz)), 1);
                    for (int slot = 0; slot < looked; slot++)
                        if (BladeField.At(cx, cz, slot, Slots, 0, 0, 0, Pc, 1, null).Grows) grown++;
                }
            Assert.That(grown, Is.EqualTo(pc).Within(0.03 * pc));
        }
    }
}
