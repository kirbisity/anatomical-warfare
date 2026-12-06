using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice V2: what the page's hear() asks of its views at once (Live/LiveFeel.cs: hitfeel.js hear's puff, artdrama.js hear's gleam and burst), at the page's own numbers
    /// worked by hand from the source (HITFEEL.puff { size 0.26, opacity 0.45, seconds 0.35 }, HITFEEL.share, ARTDRAMA.gleam and ARTDRAMA.burst).
    /// </summary>
    public class LiveLookFeelTests
    {
        private static FeelEvent Blow(string kind, int attacker, int defender, double hit) => new FeelEvent { kind = kind, attacker = attacker, defender = defender, hit = hit, point = true, at = new[] { 1f, 2f, 3f }, normal = new[] { 0f, 0f, 1f } };

        [Test]
        public void A_blow_the_man_played_lands_throws_the_mist_at_the_pages_size()
        {
            var feel = new LiveFeel();
            feel.Hear(Blow("landed", 0, 1, 0.5), 0, 2, 5);
            Assert.AreEqual(1, feel.Puffs.Count);
            LiveFeel.Puff puff = feel.Puffs.Dequeue();
            Assert.AreEqual(0.26 * (0.4 + 0.6 * 0.5), puff.Size, 1e-12);
            Assert.AreEqual(0.45 * 0.5, puff.Opacity, 1e-12);
            Assert.AreEqual(0.35, puff.Seconds, 0);
            CollectionAssert.AreEqual(new[] { 1f, 2f, 3f }, puff.Point);
            CollectionAssert.AreEqual(new[] { 0f, 0f, 1f }, puff.Normal);
        }

        [Test]
        public void A_blow_he_takes_is_felt_at_its_share_and_one_on_a_guard_throws_none()
        {
            var feel = new LiveFeel();
            // (HITFEEL.share.taken 0.55)
            feel.Hear(Blow("landed", 1, 0, 0.5), 0, 2, 5);
            LiveFeel.Puff puff = feel.Puffs.Dequeue();
            Assert.AreEqual(0.26 * (0.4 + 0.6 * 0.275), puff.Size, 1e-12);
            Assert.AreEqual(0.45 * 0.275, puff.Opacity, 1e-12);
            feel.Hear(Blow("blocked", 0, 1, 0.9), 0, 2, 6);
            Assert.AreEqual(0, feel.Puffs.Count, "the mist is off a struck place, not a guard");
            // (a hard blow's mist is no thicker than 0.6: 0.45 at full strength)
            feel.Hear(Blow("landed", 0, 1, 1), 0, 2, 7);
            Assert.AreEqual(0.45, feel.Puffs.Dequeue().Opacity, 1e-12);
            // (watched: nothing is felt)
            var watched = new LiveFeel();
            watched.Hear(Blow("landed", 0, 1, 0.5), -1, 2, 5);
            Assert.AreEqual(0, watched.Puffs.Count);
        }

        [Test]
        public void The_arts_start_gleams_and_its_contact_bursts_by_what_it_met()
        {
            var feel = new LiveFeel();
            feel.Hear(new FeelEvent { kind = "art", attacker = 0, punch = "artIai", time = 1, windup = 0.3, duration = 1 }, 0, 2, 10);
            LiveFeel.ArtFelt start = feel.ArtFelts.Dequeue();
            Assert.IsTrue(start.Start);
            Assert.AreEqual(0, start.Fighter);
            Assert.AreEqual(0.42, start.GleamSize, 0);
            Assert.AreEqual(0.38, start.GleamSeconds, 0);

            // flesh: blood off an edge that bit and dust, no sparks (burst.blood { base 8, per 26, speed 1.8, speedPer 2.2 }, burst.dust { puffs 2, per 4, size 0.32 })
            FeelEvent bit = Blow("landed", 0, 1, 0.5);
            bit.punch = "artIai"; bit.time = 1.5; bit.edge = 30;
            feel.Hear(bit, 0, 2, 10.5);
            LiveFeel.ArtFelt contact = feel.ArtFelts.Dequeue();
            Assert.IsFalse(contact.Start);
            Assert.AreEqual(0, contact.Sparks);
            Assert.AreEqual(21, contact.Blood);
            Assert.AreEqual(1.8 + 2.2 * 0.5, contact.BloodSpeed, 1e-12);
            Assert.AreEqual(4, contact.Dust);
            Assert.AreEqual(0.32 * (0.6 + 0.4 * 0.5), contact.DustSize, 1e-12);

            // plate that turned it: sparks, no blood and no dust (burst.sparks { base 14, per 34 })
            var steel = new LiveFeel();
            steel.Hear(new FeelEvent { kind = "art", attacker = 0, punch = "artIai", time = 1, windup = 0.3, duration = 1 }, 0, 2, 10);
            steel.ArtFelts.Clear();
            FeelEvent turned = Blow("landed", 0, 1, 0.5);
            turned.punch = "artIai"; turned.time = 1.5; turned.plate = true; turned.edge = 30;
            steel.Hear(turned, 0, 2, 10.5);
            LiveFeel.ArtFelt rang = steel.ArtFelts.Dequeue();
            Assert.AreEqual(31, rang.Sparks);
            Assert.AreEqual(0, rang.Blood);
            Assert.AreEqual(0, rang.Dust);
            // (one contact an art: a second blow of it bursts nothing)
            steel.Hear(turned, 0, 2, 10.6);
            Assert.AreEqual(0, steel.ArtFelts.Count);
        }
    }
}
