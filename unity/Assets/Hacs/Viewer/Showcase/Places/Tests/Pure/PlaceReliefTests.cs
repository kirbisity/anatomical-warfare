using System;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Places.Tests
{
    // The relief round a fought floor (slice L0 session 2): the Terrain's layout is DESIGN-TERRAIN's (513 samples over 512 m, centred), the floor and the margin the sim
    // reads are the ground as given to the bit, the relief beyond is varied and rises to a rim of hills, and erosion wears it without making or losing ground.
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
        public void BeyondTheFloorTheGroundIsVariedAndRisesToARimOfHills()
        {
            foreach (string family in new[] { PlaceFamilies.Field, PlaceFamilies.Dust, PlaceFamilies.Mist })
            {
                PlaceRelief.Recipe r = PlaceRelief.For(family);
                double[] h = PlaceRelief.Heights((x, z) => 0, HalfX, HalfZ, Margin, r);
                double sum = 0, sum2 = 0, rim = 0;
                int count = 0, rimCount = 0;
                for (int j = 0; j < PlaceRelief.Samples; j++)
                    for (int i = 0; i < PlaceRelief.Samples; i++)
                    {
                        double x = PlaceRelief.X(i), z = PlaceRelief.X(j), v = h[j * PlaceRelief.Samples + i];
                        double edge = Math.Max(Math.Abs(x), Math.Abs(z));
                        if (PlaceRelief.Weight(x, z, HalfX, HalfZ, Margin, r.Blend) >= 1 && edge < 200) { sum += v; sum2 += v * v; count++; }
                        if (edge >= 250) { rim += v; rimCount++; }
                    }
                double mean = sum / count, spread = Math.Sqrt(sum2 / count - mean * mean);
                Assert.That(spread, Is.GreaterThan(0.15 * r.Amplitude), family + ": hills, not a plain (spread " + spread + " m)");
                Assert.That(rim / rimCount, Is.GreaterThan(mean + 0.5 * r.RimRise), family + ": the rim stands above the land inside it, hiding the horizon's edge");
            }
        }

        [Test]
        public void ErosionWearsTheSlopesWithoutMakingOrLosingGround()
        {
            PlaceRelief.Recipe r = PlaceRelief.For(PlaceFamilies.Mist);
            PlaceRelief.Recipe raw = r;
            raw.Erosion = 0;
            double[] before = PlaceRelief.Heights((x, z) => 0, HalfX, HalfZ, Margin, raw), after = PlaceRelief.Heights((x, z) => 0, HalfX, HalfZ, Margin, r);
            double sumBefore = 0, sumAfter = 0;
            for (int k = 0; k < before.Length; k++) { sumBefore += before[k]; sumAfter += after[k]; }
            Assert.That(sumAfter, Is.EqualTo(sumBefore).Within(1e-6 * before.Length));
            Assert.That(Steepest(after), Is.LessThan(Steepest(before)), "the steepest step is worn down");
            Assert.That(PlaceRelief.Heights((x, z) => 0, HalfX, HalfZ, Margin, r), Is.EqualTo(after), "the same each time");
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
