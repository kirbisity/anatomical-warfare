using System;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice V1: the screen's share of the page's feel (Live/LiveFeel.cs: drama.js drawFlash and updateIcons, hitfeel.js vignette, dim and screen, artdrama.js envelope,
    /// push, roll, shake, flash and caption) at the page's own numbers, worked by hand from the source's formulas.
    /// </summary>
    public class LiveScreenFeelTests
    {
        private static FeelEvent Moment(string kind, int fighter = 1, int particle = 3) => new FeelEvent { kind = kind, moment = new FeelMoment { kind = kind, fighter = fighter, particle = particle } };

        [Test]
        public void A_knockouts_flash_is_three_tenths_and_gone_in_six_tenths_of_a_second()
        {
            var feel = new LiveFeel();
            feel.Hear(Moment("knockout"), -1, 2, 10);
            Assert.AreEqual(0.3, feel.Flash(10), 1e-12);
            Assert.AreEqual(0.3 * 0.5 * 0.5, feel.Flash(10.3), 1e-12);
            Assert.AreEqual(0, feel.Flash(10.6), 1e-12);
            // (bledOut has none: drama.js DRAMA.bledOut.flash 0)
            var quiet = new LiveFeel();
            quiet.Hear(Moment("bledOut"), -1, 2, 10);
            Assert.AreEqual(0, quiet.Flash(10.01), 0);
        }

        [Test]
        public void An_icon_rises_fades_and_ranks_as_the_pages()
        {
            var feel = new LiveFeel();
            feel.Hear(Moment("knockdown"), -1, 2, 1);
            feel.Hear(Moment("bledOut"), -1, 2, 2);
            // (in a crowd the moment does not play, but its icon is added: main.js consumeEvents)
            feel.Hear(Moment("staggered", 0), -1, 40, 2);
            var icons = feel.IconsNow(2.5);
            Assert.AreEqual(3, icons.Count);
            Assert.AreEqual(1, icons[0].Rank, "the older icon of the same man stands a plate higher");
            Assert.AreEqual(0, icons[1].Rank);
            Assert.AreEqual(0, icons[2].Rank);
            Assert.AreEqual("BLED OUT", LiveFeel.Icons[icons[1].Kind].label);
            Assert.AreEqual(0.5, LiveFeel.IconOpacity(0.05, 0), 1e-12);
            Assert.AreEqual(1, LiveFeel.IconOpacity(0.3, 0), 1e-12);
            Assert.AreEqual(0.5, LiveFeel.IconOpacity(0.8, 0), 1e-12);
            Assert.AreEqual(0, LiveFeel.IconOpacity(0.3, LiveFeel.IconsShown), 0);
            Assert.AreEqual(0.85, LiveFeel.IconScale(0.0625), 1e-12);
            Assert.AreEqual(2, feel.IconsNow(1 + LiveFeel.IconSeconds).Count, "an icon is gone after iconSeconds");
            feel.Reset();
            Assert.AreEqual(0, feel.IconList.Count);
        }

        [Test]
        public void A_heavy_blow_landed_darkens_the_edges_and_drains_the_colour()
        {
            var feel = new LiveFeel();
            feel.Hear(new FeelEvent { kind = "landed", attacker = 0, defender = 1, hit = 1 }, 0, 2, 5);
            Assert.AreEqual(0.5, feel.Vignette(5), 1e-12);
            Assert.AreEqual(0.5 * 0.25, feel.Vignette(5.2), 1e-12);
            Assert.AreEqual(0, feel.Vignette(5.4), 1e-12);
            // screen: 0.6 * clamp((1 - 0.9) / 0.1 + 0.5) = 0.6, in over 0.04 s, out over 0.5 s
            double left = 1 - 0.02 / 0.5;
            Assert.AreEqual(0.6 * 0.5 * left * left * (3 - 2 * left), feel.Screen(5.02), 1e-12);
            Assert.AreEqual(0, feel.Dim(5.1), 0, "a blow landed does not dim");
            // watched: nothing of the hit feel
            var watched = new LiveFeel();
            watched.Hear(new FeelEvent { kind = "landed", attacker = 0, defender = 1, hit = 1 }, -1, 2, 5);
            Assert.AreEqual(0, watched.Vignette(5), 0);
        }

        [Test]
        public void A_blow_taken_dims_the_screen_by_its_harm()
        {
            var feel = new LiveFeel();
            feel.Hear(new FeelEvent { kind = "landed", attacker = 1, defender = 0, hit = 1, harm = 0.8 }, 0, 2, 5);
            Assert.AreEqual(0.4, feel.Dim(5), 1e-12);
            Assert.AreEqual(0.4 * 0.25, feel.Dim(5.45), 1e-12);
            // (taken: its strength is 0.55 of the blow's: (0.55 - 0.4) / 0.6 of the vignette's 0.5)
            Assert.AreEqual(0.5 * (0.55 - 0.4) / 0.6, feel.Vignette(5), 1e-12);
            Assert.AreEqual(0, feel.Screen(5.1), 0);
        }

        [Test]
        public void The_arts_push_roll_shake_glare_and_name()
        {
            var feel = new LiveFeel();
            feel.Hear(new FeelEvent { kind = "art", attacker = 0, punch = "artIai", time = 3, windup = 0.3, duration = 1 }, 0, 2, 20);
            Assert.AreEqual(0.5, feel.ArtEnvelope(20.11), 1e-12);
            Assert.AreEqual(0.14 * 0.5, feel.ArtPush(20.11), 1e-12);
            Assert.AreEqual(2.2 * Math.PI / 180, feel.ArtRoll(20.5), 1e-12);
            Assert.AreEqual(0, feel.ArtEnvelope(20 + 0.22 + 0.85 + 0.6), 1e-12);
            Assert.AreEqual("artIai", feel.ArtCaption(20.9, out double opacity));
            Assert.AreEqual(1, opacity, 1e-12);
            Assert.IsNull(feel.ArtCaption(21.8, out _));
            var shake = new double[3];
            feel.ArtShake(20.4, shake);
            Assert.AreEqual(0, shake[0], 0, "no shake before the contact");
            Assert.AreEqual(0, feel.ArtFlash(20.4), 0);
            // the contact: his art lands
            feel.Hear(new FeelEvent { kind = "landed", attacker = 0, defender = 1, punch = "artIai", time = 3.4, hit = 1, point = true }, 0, 2, 20.4);
            Assert.AreEqual(0.22, feel.ArtFlash(20.4), 1e-12);
            Assert.AreEqual(0.22 * 0.25, feel.ArtFlash(20.49), 1e-12);
            Assert.AreEqual(0.14 + 0.05, feel.ArtPush(20.4), 1e-12);
            feel.ArtShake(20.41, shake);
            double metres = 0.06 * Math.Exp(-0.01 / 0.09), a = 2 * Math.PI * 17 * 0.01, b = 2 * Math.PI * 23 * 0.01, c = 2 * Math.PI * 31 * 0.01;
            Assert.AreEqual(metres * (Math.Sin(a) * 0.6 + Math.Sin(c + 1.3) * 0.4), shake[0], 1e-9);
            Assert.AreEqual(metres * (Math.Sin(b + 0.7) * 0.7 + Math.Sin(a + 2.1) * 0.3), shake[1], 1e-9);
            Assert.AreEqual(metres * (Math.Sin(c) * 0.5 + Math.Sin(b + 2.9) * 0.5), shake[2], 1e-9);
        }
    }
}
