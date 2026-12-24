using System;
using System.Collections.Generic;
using Hacs.Game.Frames;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// U-SHOTS: HRPL v14 carries every shot fired in the frames' events (the shooter, the weapon's kind, the muzzle) and where it came down, a miss too;
    /// made from the events the sim already logs, so the fight (its rng, its events, its hash) is the one it was. Below v14 the records are the page's.
    /// </summary>
    public class ShotRecordsTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly Hacs.Content.WorldContent Content = Hacs.Content.WorldContent.Load(T);
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));

        private static World Bout(string red, string blue, uint seed, double seconds)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[red]), Corner = "red" },
                new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets[blue]), Corner = "blue" },
            };
            World world = Engine.Sim.CreateWorld(T, entries, Content.Given(new WorldOptions { Seed = seed }));
            Engine.Sim.Advance(world, seconds, (current, dt) => Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, null));
            return world;
        }

        private static int Count(List<HrplEvent> records, HrplEventState state, string kind)
        {
            int n = 0;
            foreach (HrplEvent e in records) if (state.Kinds[e.Kind] == kind) n++;
            return n;
        }

        [Test]
        public void AGunmansEveryRoundIsAShotAtItsMuzzleAndALandingWhereItCameDown_AMissToo()
        {
            World world = Bout("matchlock", "light", 1, 40);
            int rounds = 0, misses = 0;
            foreach (SimEvent e in world.Events)
                if (e.Kind == "shot" && e.Gun.IsNullish && e.From.Object is double[]) { rounds++; if (e.Target.IsNullish) misses++; }
            Assert.That(rounds, Is.GreaterThan(0), "the gunman fired");

            var state = new HrplEventState();
            var kept = new List<SimEvent>();
            List<HrplEvent> records = HrplEvents.Collect(world, state, 7, kept, true);
            Assert.That(kept.Count, Is.EqualTo(records.Count), "an event behind each record, for the impact records");
            Assert.That(Count(records, state, HrplEvents.ShotKind), Is.EqualTo(rounds));
            Assert.That(Count(records, state, HrplEvents.ShotLandKind), Is.EqualTo(rounds));
            int missed = 0;
            foreach (HrplEvent e in records)
            {
                if (state.Kinds[e.Kind] == HrplEvents.ShotKind)
                {
                    Assert.That(state.Texts[e.Text], Is.EqualTo("matchlock"));
                    Assert.That(e.A, Is.EqualTo(0));
                    Assert.That(e.Frame, Is.EqualTo(7));
                }
                else if (state.Kinds[e.Kind] == HrplEvents.ShotLandKind && state.Texts[e.Text] == "missed") missed++;
            }
            Assert.That(missed, Is.EqualTo(misses));
        }

        [Test]
        public void AnArcherLoosingIsAShotAtHisHand_AndAnArrowsHitIsALanding()
        {
            World world = Bout("longbow", "longbow", 1, 40);
            int loosed = 0, hits = 0;
            foreach (SimEvent e in world.Events) { if (e.Kind == "loosed") loosed++; else if (e.Kind == "arrow") hits++; }
            Assert.That(loosed, Is.GreaterThan(0), "the archer loosed");
            var state = new HrplEventState();
            List<HrplEvent> records = HrplEvents.Collect(world, state, 0, null, true);
            Assert.That(Count(records, state, HrplEvents.ShotKind), Is.EqualTo(loosed));
            Assert.That(Count(records, state, HrplEvents.ShotLandKind), Is.EqualTo(hits));
            HrplEvent shot = records.Find(e => state.Kinds[e.Kind] == HrplEvents.ShotKind);
            Assert.That(state.Texts[shot.Text], Is.Not.Empty, "the weapon's kind");
        }

        [Test]
        public void TheMuzzleIsTheEventsFromPointQuantisedLikeAnyPoint()
        {
            World world = Bout("matchlock", "light", 1, 40);
            SimEvent first = null;
            foreach (SimEvent e in world.Events) if (e.Kind == "shot" && e.Gun.IsNullish && e.From.Object is double[]) { first = e; break; }
            Assert.That(first, Is.Not.Null);
            var state = new HrplEventState();
            List<HrplEvent> records = HrplEvents.Collect(world, state, 0, null, true);
            HrplEvent shot = records.Find(e => state.Kinds[e.Kind] == HrplEvents.ShotKind);
            var muzzle = (double[])first.From.Object;
            for (int i = 0; i < 3; i++) Assert.That(shot.Point[i], Is.EqualTo(HrplFrames.Quantise(muzzle[i])));
        }

        [Test]
        public void WithoutShotsTheRecordsAreTheKeptEventsOnly_TheV12AndV13Stream()
        {
            World world = Bout("matchlock", "light", 1, 40);
            var plain = new HrplEventState();
            List<HrplEvent> before = HrplEvents.Collect(world, plain, 0);
            Assert.That(plain.Kinds, Does.Not.Contain(HrplEvents.ShotKind));
            Assert.That(plain.Kinds, Does.Not.Contain(HrplEvents.ShotLandKind));
            var withShots = new HrplEventState();
            List<HrplEvent> after = HrplEvents.Collect(world, withShots, 0, null, true);
            int others = 0;
            foreach (HrplEvent e in after) { string k = withShots.Kinds[e.Kind]; if (k != HrplEvents.ShotKind && k != HrplEvents.ShotLandKind) others++; }
            Assert.That(others, Is.EqualTo(before.Count), "the shots are added to the kept events, none taken away");
        }

        [Test]
        public void AWorldsHashIsTheSameWhetherOrNotItsShotsAreCollected()
        {
            World a = Bout("matchlock", "light", 3, 20);
            World b = Bout("matchlock", "light", 3, 20);
            HrplEvents.Collect(b, new HrplEventState(), 0, null, true);
            Assert.That(b.Events.Count, Is.EqualTo(a.Events.Count));
            Assert.That(b.Rng.Next(), Is.EqualTo(a.Rng.Next()), "no draw was made");
        }
    }
}
