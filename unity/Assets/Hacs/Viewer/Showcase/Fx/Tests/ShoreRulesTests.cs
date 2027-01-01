using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Fx.Tests
{
    /// <summary>Water against a shore as rules (<see cref="ShoreRules"/>).</summary>
    public sealed class ShoreRulesTests
    {
        [Test]
        public void AWaveRunsUpFastAndDrainsSlower()
        {
            Assert.That(ShoreRules.Level(0), Is.EqualTo(0).Within(1e-5));
            Assert.That(ShoreRules.Level(ShoreRules.Uprush), Is.EqualTo(1).Within(1e-5));
            Assert.That(ShoreRules.Level(0.999f), Is.LessThan(0.01f));
            Assert.That(ShoreRules.Level(ShoreRules.Uprush * 0.5f), Is.GreaterThan(ShoreRules.Level(ShoreRules.Uprush + (1 - ShoreRules.Uprush) * 0.5f)), "half way up is higher than half way down");
        }

        [Test]
        public void AStormRunsHigherAndRockHigherThanSand()
        {
            Assert.That(ShoreRules.RunUp(0, true), Is.LessThan(0.2f));
            Assert.That(ShoreRules.RunUp(1, true), Is.GreaterThan(ShoreRules.RunUp(0.3f, true)));
            Assert.That(ShoreRules.RunUp(1, false), Is.GreaterThan(ShoreRules.RunUp(1, true)));
            Assert.That(ShoreRules.Period(1), Is.GreaterThan(ShoreRules.Period(0)));
        }

        [Test]
        public void EveryWavePeaksOnceAtAPlaceAndNotEverywhereAtOnce()
        {
            int here = 0, together = 0;
            float clock = 0;
            for (int step = 0; step < 6000; step++)
            {
                float next = clock + 1f / 600;
                bool a = ShoreRules.Peaks(clock, next, 10, 20, out float amplitude);
                if (a) { here++; Assert.That(amplitude, Is.InRange(ShoreRules.Least - ShoreRules.Swing, 1.0001f)); }
                if (a && ShoreRules.Peaks(clock, next, 70, -40, out _)) together++;
                clock = next;
            }
            Assert.That(here, Is.InRange(9, 11), "ten periods, ten waves");
            Assert.That(together, Is.LessThan(here), "another stretch of shore has its waves at other moments");
            for (float c = 0; c < 3; c += 0.01f) Assert.That(ShoreRules.Reach(c, 10, 20, 1.5f), Is.InRange(0f, 1.5001f));
        }

        [Test]
        public void TheWetLineRisesAtOnceAndDriesFromTheTop()
        {
            float mark = ShoreRules.Mark(0, 2, 1, 0.1f, 900);
            Assert.That(mark, Is.EqualTo(3));
            // the tide falls a metre: the line stays, and sinks as the rock dries, never under the water's reach
            float later = ShoreRules.Mark(mark, 1, 1, 450, 900);
            Assert.That(later, Is.EqualTo(2.5f).Within(1e-4));
            Assert.That(ShoreRules.Mark(mark, 1, 1, 5000, 900), Is.EqualTo(2));
            Assert.That(ShoreRules.Mark(mark, 1, 1, 5000, ShoreRules.DrySeconds(0.5f, 1)), Is.EqualTo(3), "nothing dries in rain");
        }
    }
}
