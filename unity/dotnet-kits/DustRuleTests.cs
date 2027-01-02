using System;
using Hacs.Viewer.Showcase.Fx;
using NUnit.Framework;

namespace Hacs.Kits.Tests
{
    /// <summary>What raises dust when men fight on the ground (Viewer/Showcase/Fx/Impact/DustRule.cs).</summary>
    public class DustRuleTests
    {
        private const float Step = 1f / 30f, Touch = 0.09f;

        // A part let fall from `height` m over the ground: how hard it lands.
        private static float Drop(DustRule rule, float height)
        {
            float over = height, speed = 0f;
            for (int i = 0; i < 90; i++)
            {
                speed -= 9.81f * Step;
                over = Math.Max(0f, over + speed * Step);
                float hard = rule.Landed(0, over, speed, over < Touch);
                if (over < Touch) return hard;
            }
            return -1f;
        }

        [Test]
        public void AFallLandsAsHardAsItFell()
        {
            float hips = Drop(new DustRule(1), 0.9f), limb = Drop(new DustRule(1), 0.35f);
            Assert.That(hips, Is.GreaterThan(0.6f));
            Assert.That(limb, Is.LessThan(0.5f * hips));
        }

        [Test]
        public void WhatOnlyStirsOnTheGroundHasNotComeDown()
        {
            var rule = new DustRule(1);
            // (the page's rule took each of these for a footfall: an arm swung along the ground at 4 m/s and stopped, a hand's breadth up and down, five seconds long)
            for (int i = 0; i < 150; i++)
            {
                float over = 0.06f + 0.06f * (float)Math.Sin(i * 0.9), up = 0.06f * 0.9f / Step * (float)Math.Cos(i * 0.9);
                Assert.That(rule.Landed(0, over, up, over < Touch), Is.EqualTo(0f));
            }
        }

        [Test]
        public void KneelingDownRaisesNothing()
        {
            var rule = new DustRule(1);
            for (float over = 0.45f; over > -0.02f; over -= 1.2f * Step) Assert.That(rule.Landed(0, Math.Max(0f, over), -1.2f, over < Touch), Is.EqualTo(0f));
        }

        [Test]
        public void ARaisedPatchGivesOnlyWhatIsMore_AndLiesStillAgain()
        {
            var rule = new DustRule(1);
            Assert.That(rule.Give(0.1f, 0.1f, 0.5f, 1f), Is.EqualTo(1f));
            Assert.That(rule.Give(0.2f, 0.3f, 0.5f, 1.05f), Is.LessThan(0.1f), "the same again at once");
            Assert.That(rule.Give(0.2f, 0.3f, 1.5f, 1.1f), Is.InRange(0.6f, 0.8f), "a heavier part on it");
            Assert.That(rule.Give(5f, 5f, 0.5f, 1.1f), Is.EqualTo(1f), "ground not raised");
            Assert.That(rule.Give(0.1f, 0.1f, 0.5f, 20f), Is.GreaterThan(0.95f), "lain still");
            Assert.That(rule.Give(9f, 9f, 0.05f, 30f), Is.EqualTo(0f), "not worth a puff");
        }

        /// <summary>The fault itself: two men wrestling five seconds on one spot, six parts of them scraping there at 2 m/s, a puff asked for every frame. All they raise together is no more than a fall or two.</summary>
        [Test]
        public void WrestlingOnOneSpotDoesNotBuildUp()
        {
            var rule = new DustRule(1);
            float asked = 0f, given = 0f;
            for (int i = 0; i < 150; i++)
                for (int part = 0; part < 6; part++)
                {
                    float want = 0.11f * 1.5f;
                    asked += want;
                    given += want * rule.Give(0.1f * part, 0.05f * part, want, i * Step);
                }
            Assert.That(given, Is.LessThan(asked * 0.02f));
            Assert.That(given, Is.LessThan(2.5f));
        }

        [Test]
        public void TheSameFightRaisesTheSame()
        {
            DustRule a = new DustRule(1), b = new DustRule(1);
            var dice = new Random(3);
            for (int i = 0; i < 2000; i++)
            {
                float x = (float)dice.NextDouble() * 60f - 30f, z = (float)dice.NextDouble() * 60f - 30f, want = (float)dice.NextDouble();
                Assert.That(a.Give(x, z, want, i * 0.01f), Is.EqualTo(b.Give(x, z, want, i * 0.01f)));
            }
        }
    }
}
