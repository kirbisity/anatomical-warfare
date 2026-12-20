using System;
using System.Linq;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // The relief round a fought floor (slice L0 sessions 2 and 3): the near Terrain's layout is DESIGN-TERRAIN's (513 samples over 512 m, centred), the floor and the
    // margin the sim reads are the ground as given to the bit, beyond a place without a land of its own has its family's hills and one with a land only that land,
    // erosion wears slopes without making or losing ground, and the far Terrain meets the near one on its edge and lies under it inside.
    public sealed class PlaceReliefTests
    {
        // (a floor of the field's size, a margin of EnvLie's 2 m)
        private const double HalfX = 60, HalfZ = 40, Margin = 2;

        private static double Lie(double x, double z) => 0.3 * Math.Sin(x * 0.11) + 0.2 * Math.Cos(z * 0.07);

        [Test]
        public void TheLayoutIsTheDesignsOneSampleAMetreCentredOnTheFloor()
        {
            Assert.That(PlaceRelief.Samples, Is.EqualTo(513));
            Assert.That(PlaceRelief.Size, Is.EqualTo(512));
            Assert.That(PlaceRelief.X(0), Is.EqualTo(-256));
            Assert.That(PlaceRelief.X(256), Is.EqualTo(0));
            Assert.That(PlaceRelief.X(512), Is.EqualTo(256));
            Assert.That(PlaceRelief.X(1) - PlaceRelief.X(0), Is.EqualTo(1));
        }

        [Test]
        public void TheWeightIsNothingWhereTheSimReadsAndRisesSmoothlyBeyond()
        {
            Assert.That(PlaceRelief.Weight(0, 0, HalfX, HalfZ, Margin, 60), Is.EqualTo(0));
            Assert.That(PlaceRelief.Weight(HalfX + Margin, HalfZ + Margin, HalfX, HalfZ, Margin, 60), Is.EqualTo(0));
            Assert.That(PlaceRelief.Weight(-(HalfX + Margin), 0, HalfX, HalfZ, Margin, 60), Is.EqualTo(0));
            Assert.That(PlaceRelief.Weight(HalfX + Margin + 60, 0, HalfX, HalfZ, Margin, 60), Is.EqualTo(1));
            double last = 0;
            for (double d = 0; d <= 70; d += 1)
            {
                double w = PlaceRelief.Weight(0, HalfZ + Margin + d, HalfX, HalfZ, Margin, 60);
                Assert.That(w, Is.GreaterThanOrEqualTo(last));
                last = w;
            }
        }

        [Test]
        public void TheFloorAndItsMarginAreTheGroundAsGivenToTheBit()
        {
            foreach (string family in new[] { PlaceFamilies.Field, PlaceFamilies.Dust, PlaceFamilies.Mist })
            {
                double[] h = PlaceRelief.Heights(Lie, HalfX, HalfZ, Margin, PlaceRelief.For(family));
                int checkedCells = 0;
                for (int j = 0; j < PlaceRelief.Samples; j++)
                    for (int i = 0; i < PlaceRelief.Samples; i++)
                    {
                        double x = PlaceRelief.X(i), z = PlaceRelief.X(j);
                        if (Math.Abs(x) > HalfX + Margin || Math.Abs(z) > HalfZ + Margin) continue;
                        Assert.That(h[j * PlaceRelief.Samples + i], Is.EqualTo(Lie(x, z)), family + " at " + x + ", " + z);
                        checkedCells++;
                    }
                Assert.That(checkedCells, Is.EqualTo((2 * 62 + 1) * (2 * 42 + 1)));
            }
        }

        [Test]
        public void BeyondTheFloorAPlaceWithoutLandHasItsFamilysHillsAndOneWithLandOnlyThatLand()
        {
            foreach (string family in new[] { PlaceFamilies.Field, PlaceFamilies.Dust, PlaceFamilies.Mist })
            {
                PlaceRelief.Recipe r = PlaceRelief.For(family);
                double[] h = PlaceRelief.Heights((x, z) => 0, HalfX, HalfZ, Margin, r);
                double sum = 0, sum2 = 0;
                int count = 0;
                for (int j = 0; j < PlaceRelief.Samples; j++)
                    for (int i = 0; i < PlaceRelief.Samples; i++)
                    {
                        double x = PlaceRelief.X(i), z = PlaceRelief.X(j), v = h[j * PlaceRelief.Samples + i];
                        if (PlaceRelief.Weight(x, z, HalfX, HalfZ, Margin, r.Blend) >= 1) { sum += v; sum2 += v * v; count++; }
                    }
                double mean = sum / count, spread = Math.Sqrt(sum2 / count - mean * mean);
                Assert.That(spread, Is.GreaterThan(0.15 * r.Amplitude), family + ": hills, not a plain (spread " + spread + " m)");

                // (a land of its own, gentle enough that no slope passes the talus: the heights are that land's, but on the edge laid straight for the seam)
                PlaceRelief.Recipe own = PlaceRelief.For(family, true);
                Assert.That(own.Amplitude, Is.EqualTo(0), family);
                double[] land = PlaceRelief.Heights(Lie, HalfX, HalfZ, Margin, own);
                for (int j = 1; j + 1 < PlaceRelief.Samples; j++)
                    for (int i = 1; i + 1 < PlaceRelief.Samples; i++)
                        Assert.That(land[j * PlaceRelief.Samples + i], Is.EqualTo(Lie(PlaceRelief.X(i), PlaceRelief.X(j))).Within(0.0), family + " at " + i + ", " + j);
            }
        }

        [Test]
        public void ErosionWearsTheSlopesWithoutMakingOrLosingGround()
        {
            PlaceRelief.Recipe r = PlaceRelief.For(PlaceFamilies.Mist);
            PlaceRelief.Recipe raw = r;
            raw.Erosion = 0;
            int n = PlaceRelief.Samples;
            double[] before = PlaceRelief.Heights((x, z) => 0, HalfX, HalfZ, Margin, raw);
            var w = new double[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++) w[j * n + i] = PlaceRelief.Weight(PlaceRelief.X(i), PlaceRelief.X(j), HalfX, HalfZ, Margin, r.Blend);
            double talus = Math.Tan(r.Talus * Math.PI / 180);
            double[] after = (double[])before.Clone(), again = (double[])before.Clone();
            PlaceRelief.Erode(after, w, n, talus, r.Erosion);
            PlaceRelief.Erode(again, w, n, talus, r.Erosion);
            double sumBefore = 0, sumAfter = 0;
            for (int k = 0; k < before.Length; k++) { sumBefore += before[k]; sumAfter += after[k]; }
            Assert.That(sumAfter, Is.EqualTo(sumBefore).Within(1e-6 * before.Length));
            Assert.That(Steepest(after), Is.LessThan(Steepest(before)), "the steepest step is worn down");
            Assert.That(again, Is.EqualTo(after), "the same each time");
        }

        [Test]
        public void TheFarTerrainMeetsTheNearOnItsEdgeAndLiesUnderItInside()
        {
            PlaceRelief.Recipe r = PlaceRelief.For(PlaceFamilies.Field);
            double[] near = PlaceRelief.Heights(Lie, HalfX, HalfZ, Margin, r), far = PlaceRelief.FarHeights(Lie, near, r);
            int n = PlaceRelief.Samples, every = 16, from = 496, to = 528;
            Assert.That(PlaceRelief.FarX(from), Is.EqualTo(-PlaceRelief.Half).Within(0.0));
            Assert.That(PlaceRelief.FarX(to), Is.EqualTo(PlaceRelief.Half).Within(0.0));
            Assert.That(every * PlaceRelief.Size / (n - 1), Is.EqualTo(PlaceRelief.FarStep).Within(0.0));
            for (int j = from; j <= to; j++)
                for (int i = from; i <= to; i++)
                {
                    bool edge = i == from || i == to || j == from || j == to;
                    double under = near[(j - from) * every * n + (i - from) * every];
                    Assert.That(far[j * PlaceRelief.FarSamples + i], Is.EqualTo(edge ? under : under - PlaceRelief.Under).Within(0.0), i + ", " + j);
                }
            // (the near edge is the straight line between those samples, as the far Terrain's edge is)
            for (int k = 0; k < n - 1; k++)
            {
                int k0 = k / every * every, k1 = k0 + every;
                double t = (k - k0) / (double)every;
                Assert.That(near[k], Is.EqualTo(near[k0] + (near[k1] - near[k0]) * t).Within(1e-9), "the south edge at " + k);
                Assert.That(near[k * n], Is.EqualTo(near[k0 * n] + (near[k1 * n] - near[k0 * n]) * t).Within(1e-9), "the west edge at " + k);
            }
            // (beyond the near square the far Terrain is the land and the family's hills; far off the land's own: the level ground's here, plus the hills)
            Assert.That(far.Max() - far.Min(), Is.GreaterThan(r.Amplitude * 0.5), "the far land is not level");
        }

        [Test]
        public void TheGridsAreTheFloorsAndGrowWithItUncapped()
        {
            // (every floor of today, the longest 135 m by 9 m, stands on the least grids)
            PlaceRelief.Grid today = PlaceRelief.NearFor(135, 9, Margin);
            Assert.That(today.Samples, Is.EqualTo(PlaceRelief.Samples));
            Assert.That(PlaceRelief.FarFor(today).Samples, Is.EqualTo(PlaceRelief.FarSamples));
            // (a larger floor a larger grid: a metre a sample still, 2^n + 1 a side, the floor, its margin and the ring inside, the far grid round it; no cap)
            foreach (double half in new[] { 300.0, 1500.0, 6000.0 })
            {
                PlaceRelief.Grid near = PlaceRelief.NearFor(half, half / 2, Margin), far = PlaceRelief.FarFor(near);
                Assert.That(near.Step, Is.EqualTo(1.0).Within(0.0), half + ": a metre a sample");
                Assert.That((near.Samples - 1) & (near.Samples - 2), Is.EqualTo(0), half + ": 2^n + 1 a side");
                Assert.That(near.Half, Is.GreaterThanOrEqualTo(half + Margin + PlaceRelief.Ring), half + ": the floor, its margin and the ring inside");
                Assert.That(far.Step, Is.EqualTo(PlaceRelief.FarStep).Within(0.0));
                Assert.That(far.Size, Is.GreaterThanOrEqualTo(Math.Max(PlaceRelief.FarSize, 4 * near.Size)), half + ": the far grid round the near one");
            }
            // (and on a larger grid the floor is still the ground to the bit, and the far grid meets the near one on its edge)
            const double bigX = 300, bigZ = 150;
            PlaceRelief.Recipe r = PlaceRelief.For(PlaceFamilies.Field);
            double[] h = PlaceRelief.Heights(Lie, bigX, bigZ, Margin, r), f = PlaceRelief.FarHeights(Lie, h, r);
            PlaceRelief.Grid g = PlaceRelief.NearFor(bigX, bigZ, Margin), fg = PlaceRelief.FarFor(g);
            Assert.That(g.Samples, Is.EqualTo(1025));
            Assert.That(h.Length, Is.EqualTo(g.Samples * g.Samples));
            Assert.That(f.Length, Is.EqualTo(fg.Samples * fg.Samples));
            for (int j = 0; j < g.Samples; j += 7)
                for (int i = 0; i < g.Samples; i += 7)
                {
                    double x = g.X(i), z = g.X(j);
                    if (Math.Abs(x) <= bigX + Margin && Math.Abs(z) <= bigZ + Margin) Assert.That(h[j * g.Samples + i], Is.EqualTo(Lie(x, z)).Within(0.0), x + ", " + z);
                }
            int every = (int)Math.Round(PlaceRelief.FarStep / g.Step), from = (int)Math.Round((fg.Half - g.Half) / fg.Step);
            for (int k = 0; k < g.Samples; k += every)
                Assert.That(f[from * fg.Samples + from + k / every], Is.EqualTo(h[k]).Within(0.0), "the south seam at " + k);
        }

        private static double Steepest(double[] h)
        {
            int n = PlaceRelief.Samples;
            double most = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i + 1 < n; i++) most = Math.Max(most, Math.Abs(h[j * n + i] - h[j * n + i + 1]));
            return most;
        }
    }
}
