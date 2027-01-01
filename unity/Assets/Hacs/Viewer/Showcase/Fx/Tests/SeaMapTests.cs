using System;
using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Fx.Tests
{
    /// <summary>A coast's sea as its waves find it (<see cref="SeaMap"/>).</summary>
    public sealed class SeaMapTests
    {
        // (a shore along x: the sea to the south shelving from 8 m to nothing at z = 60, land beyond; an island of 30 m across at (0, -40))
        private static double Depth(double x, double z)
        {
            if (x * x + (z + 40) * (z + 40) < 15 * 15) return -2;
            return Math.Min(8, (60 - z) * 0.08);
        }

        private static SeaMap Map() => new SeaMap(Depth, 0f, 0f, 384f, 96, 0.3, 0.2);

        [Test]
        public void TheSwellComesInTowardTheLandAndItsTimesGrowToTheShore()
        {
            SeaMap map = Map();
            Assert.That(map.InZ, Is.GreaterThan(0.8), "toward the land, whatever the wind asked");
            float before = map.TimeAt(100, -150);
            for (float z = -140; z <= 55; z += 5)
            {
                float t = map.TimeAt(100, z);
                Assert.That(t, Is.GreaterThan(before), "later nearer the shore, at z " + z);
                before = t;
            }
            // (slower over the shelf: the last 50 m take longer than 50 m of deep water)
            Assert.That(map.TimeAt(100, 55) - map.TimeAt(100, 5), Is.GreaterThan(map.TimeAt(100, -100) - map.TimeAt(100, -150)));
        }

        [Test]
        public void NoPointIsWithoutATimeAndAnIslandsLeeIsLater()
        {
            SeaMap map = Map();
            for (int k = 0; k < map.Time.Length; k++)
            {
                Assert.That(float.IsNaN(map.Time[k]) || float.IsInfinity(map.Time[k]), Is.False, "point " + k);
                Assert.That(float.IsNaN(map.RiseX[k]) || float.IsNaN(map.RiseZ[k]), Is.False, "point " + k);
            }
            Assert.That(map.TimeAt(0, -15) - map.TimeAt(0, -70), Is.GreaterThan(map.TimeAt(90, -15) - map.TimeAt(90, -70) + 0.1f), "the wave goes round the island: the same stretch takes longer past it than over open water");
            // (the land has its shore's time, not a walk's: 20 m inland within a few seconds of the water's edge)
            Assert.That(map.TimeAt(100, 80) - map.TimeAt(100, 58), Is.InRange(0f, 4f));
        }

        [Test]
        public void ACrestComesOnceAPeriodAndSomeWavesAreBig()
        {
            SeaMap map = Map();
            int here = 0, big = 0;
            float clock = 100;
            for (int step = 0; step < 12000; step++)
            {
                float next = clock + 1f / 600;
                if (map.Arrives(clock, next, 100, 40, out float share))
                {
                    here++;
                    Assert.That(share, Is.InRange(0.25f, 1.2f));
                    if (share > 0.9f) big++;
                }
                clock = next;
            }
            Assert.That(here, Is.InRange(19, 21), "twenty periods, twenty crests");
            Assert.That(big, Is.InRange(2, 8), "every fourth or fifth is a big one");
        }
    }
}
