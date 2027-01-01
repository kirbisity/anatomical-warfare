using NUnit.Framework;

namespace Hacs.Viewer.Showcase.Fx.Tests
{
    /// <summary>The wet-and-water lane's rules (Fx/Wet/WetRules.cs): how a man gets wet by cause, how he dries, what water does round a leg.</summary>
    public sealed class WetRulesTests
    {
        private static WetMan Run(WetMan m, float seconds, float rain, float depth, float speed = 0f, bool lying = false, float groundWet = 0f, float heat = 0f, float wind = 0f)
        {
            for (float t = 0f; t < seconds; t += 0.1f) WetRules.Step(ref m, 0.1f, rain, depth, speed, lying, groundWet, heat, wind);
            return m;
        }

        [Test]
        public void RainSoaksByMinutesAndWaterAtOnce()
        {
            WetMan heavy = Run(default, 60f, 1f, 0f), drizzle = Run(default, 60f, 0.2f, 0f);
            Assert.That(heavy.Top, Is.InRange(0.35f, 0.45f), "a minute of the heaviest rain: shoulders and head, not yet through");
            Assert.That(drizzle.Top, Is.InRange(0.06f, 0.10f), "a minute of drizzle: spots");
            Assert.That(Run(default, 200f, 1f, 0f).Top, Is.EqualTo(1f), "wet through inside four minutes of it");
            WetMan waded = Run(default, 0.1f, 0f, 0.5f);
            Assert.That(waded.Low, Is.EqualTo(1f), "water wets at once");
            Assert.That(waded.Line, Is.InRange(0.5f, 0.6f), "to its level and a splash over it");
            Assert.That(waded.Top, Is.EqualTo(0f), "and not his shoulders");
        }

        [Test]
        public void TheLineStaysCreepsAndDries()
        {
            WetMan m = Run(default, 1f, 0f, 0.5f);
            float line = m.Line;
            m = Run(m, 90f, 0f, 0f);
            Assert.That(m.Line, Is.InRange(line + 0.04f, line + 0.08f), "the cloth draws the water up a few centimetres");
            Assert.That(m.Low, Is.InRange(0.9f, 0.96f), "and has hardly begun to dry");
            Assert.That(m.Drip, Is.EqualTo(0f), "he has stopped dripping");
            WetMan shallow = Run(m, 1f, 0f, 0.1f);
            Assert.That(shallow.Line, Is.EqualTo(m.Line), "shallower water afterwards does not lower a line still wet");
            WetMan dried = Run(m, 1600f, 0f, 0f);
            Assert.That(dried.Low, Is.EqualTo(0f));
            Assert.That(dried.Line, Is.EqualTo(0f), "a dried line is forgotten");
        }

        [Test]
        public void AFireAndWindDryFaster()
        {
            var soaked = new WetMan { Top = 1f };
            float still = Run(soaked, 120f, 0f, 0f).Top, fire = Run(soaked, 120f, 0f, 0f, heat: 1f).Top, wind = Run(soaked, 120f, 0f, 0f, wind: 1f).Top;
            Assert.That(1f - fire, Is.EqualTo((1f - still) * WetRules.FireDries).Within(0.01f));
            Assert.That(1f - wind, Is.EqualTo((1f - still) * WetRules.WindDries).Within(0.01f));
            Assert.That(Run(soaked, 120f, 0.5f, 0f, heat: 1f).Top, Is.EqualTo(1f), "nothing dries while it rains on him");
        }

        [Test]
        public void LyingOnWetGroundSmearsAndDryGroundDoesNot()
        {
            Assert.That(Run(default, 5f, 0f, 0f, lying: true, groundWet: 1f).Lain, Is.EqualTo(1f));
            Assert.That(Run(default, 5f, 0f, 0f, lying: true, groundWet: 0.4f).Lain, Is.EqualTo(0.4f).Within(1e-3f), "no wetter than the ground");
            Assert.That(Run(default, 5f, 0f, 0f, lying: true, groundWet: 0f).Lain, Is.EqualTo(0f));
            Assert.That(Run(default, 5f, 0f, 0f, lying: false, groundWet: 1f).Lain, Is.EqualTo(0f), "a standing man is not smeared");
        }

        [Test]
        public void WadingByDepthAndSpeed()
        {
            WetRules.Wade stand = WetRules.WadeOf(0.3f, 0f), walk = WetRules.WadeOf(0.3f, 1.3f), run = WetRules.WadeOf(0.1f, 4f), thigh = WetRules.WadeOf(0.7f, 1f);
            Assert.That(stand.Drops, Is.EqualTo(0f)); Assert.That(stand.Bow, Is.EqualTo(0f)); Assert.That(stand.Rings, Is.GreaterThan(0f), "standing: rings alone");
            Assert.That(walk.Bow, Is.InRange(0.06f, 0.11f), "a walk knee deep: the water climbs the shin a hand's breadth");
            Assert.That(walk.Drops, Is.LessThan(5f), "and is hardly thrown");
            Assert.That(run.Drops, Is.GreaterThan(30f), "a run through the shallows throws sheets of it");
            Assert.That(run.Bow, Is.LessThanOrEqualTo(0.1f), "no higher than the water is deep again");
            Assert.That(thigh.Foam, Is.GreaterThan(0.3f), "thigh deep the water piles and foams");
            Assert.That(WetRules.WadeOf(0f, 3f).Rings, Is.EqualTo(0f), "no water, nothing");
        }

        [Test]
        public void WetPrintsFadeOverSomeSteps()
        {
            Assert.That(WetRules.PrintOf(0, 1f), Is.EqualTo(1f));
            Assert.That(WetRules.PrintOf(9, 1f), Is.InRange(0.4f, 0.6f));
            Assert.That(WetRules.PrintOf(18, 1f), Is.EqualTo(0f));
            Assert.That(WetRules.PrintOf(8, 0f), Is.EqualTo(0f), "a man who only wet his soles leaves eight");
        }
    }
}
