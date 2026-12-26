using System;
using System.Collections.Generic;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Two rules of men among their own side. A rider keeps pace with a horse ahead in his lane only while it is on its feet: one that is down is a
    /// thing lying in his way (RidingFns.KeepLane). An archer's arc is one whose whole flight is clear of every part of his men, so a rank behind
    /// its own looses over it and is not left holding at the draw (Ranged.OverHeads).
    /// </summary>
    public class RidersAndArchersAmongTheirOwnTests
    {
        [Test]
        public void ARiderKeepsPaceWithAHorseAheadOnItsFeet_NotWithOneThatIsDown()
        {
            World world = BodyDumpBench.Started("agincourt", 1, out ControlPlay play, out SimHost sim);
            Horse mine = null, other = null;
            foreach (Horse horse in world.Horses)
            {
                if (horse.Corner != "red" || horse.Rider == null) continue;
                if (mine == null) mine = horse; else if (other == null) other = horse;
            }
            Assert.That(other, Is.Not.Null, "two French horses");
            Fighter rider = null;
            foreach (Fighter fighter in world.Fighters) if (fighter.Id == mine.Rider.Value) rider = fighter;
            // (Every other horse out of the way; the one ahead of him 2 m on, a little to one side, standing still.)
            foreach (Horse horse in world.Horses) if (horse != mine && horse != other) { horse.At[0] += 500; }
            double[] ahead = RidingFns.AheadOf(mine.Yaw), left = RidingFns.LeftwardOf(mine.Yaw);
            other.At[0] = mine.At[0] + ahead[0] * 2 + left[0] * 0.4;
            other.At[1] = mine.At[1] + ahead[2] * 2 + left[2] * 0.4;
            other.Velocity = new double[] { 0, 0, 0 };
            mine.Velocity = new double[] { ahead[0] * 3, 0, ahead[2] * 3 };
            double asked = mine.Paces.Gallop;

            other.State = FighterStates.Up;
            (double Heading, double Speed) behind = RidingFns.KeepLane(play.Ai, world, rider, mine.Yaw, asked);
            Assert.That(behind.Speed, Is.LessThan(asked * 0.5), "a standing horse ahead in his lane: held to its pace");

            other.State = FighterStates.Down;
            (double Heading, double Speed) round = RidingFns.KeepLane(play.Ai, world, rider, mine.Yaw, asked);
            Assert.That(round.Speed, Is.EqualTo(asked), "a horse down ahead: his pace is his own");
            Assert.That(Math.Abs(round.Heading - mine.Yaw), Is.GreaterThan(1e-3), "and he steers round it");
        }

        /// <summary>
        /// The English at Agincourt stand in ranks behind their own: of the shots their archers come to the loose with in the opening, nearly all are
        /// let go (before, with every part of a comrade in the flight's picture and his head alone in the arc's, one in nine was held at the draw).
        /// Over eight battles: in one alone a few archers with a man standing close before them hold every shot, as they should, and most that are held are held
        /// from a rider in among the stakes, 5 to 18 m off with their own men between (24 battles read: 96.8% let go, 92 to 99% in one battle; three were too few to tell).
        /// </summary>
        [Test]
        public void ArchersInRanksLooseOverTheirOwnMen()
        {
            int asked = 0, loosed = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                World world = BodyDumpBench.Started("agincourt", seed, out ControlPlay play, out SimHost sim);
                var came = new HashSet<Punch>();
                int read = 0;
                while (world.Time < 30)
                {
                    SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                    foreach (Fighter fighter in world.Fighters)
                    {
                        Punch punch = fighter.Punch;
                        if (fighter.Corner != "blue" || punch == null || punch.Fired != true || fighter.Weapon?.Spec.Bow != true || !came.Add(punch)) continue;
                        asked++;
                    }
                    if (read > world.Events.Count) read = 0;
                    for (; read < world.Events.Count; read++) if (world.Events[read].Kind == "loosed") loosed++;
                }
            }
            TestContext.Out.WriteLine("came to the loose " + asked + ", loosed " + loosed);
            Assert.That(asked, Is.GreaterThan(300), "they shoot");
            Assert.That(loosed, Is.GreaterThanOrEqualTo(asked * 0.95), "a rank behind its own looses over it");
        }

        [Test]
        public void ZzTimes()
        {
            var askedAt = new int[15]; var loosedAt = new int[15];
            for (int seed = 1; seed <= 24; seed++)
            {
                World world = BodyDumpBench.Started("agincourt", seed, out ControlPlay play, out SimHost sim);
                var came = new HashSet<Punch>(); int read = 0;
                while (world.Time < 30)
                {
                    SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                    int b = Math.Min(14, (int)(world.Time / 2));
                    foreach (Fighter f in world.Fighters) if (f.Corner == "blue" && f.Punch != null && f.Punch.Fired == true && f.Weapon?.Spec.Bow == true && came.Add(f.Punch)) askedAt[b]++;
                    if (read > world.Events.Count) read = 0;
                    for (; read < world.Events.Count; read++) if (world.Events[read].Kind == "loosed") loosedAt[b]++;
                }
                TestContext.Out.WriteLine("SEED " + seed + " " + string.Join(" ", askedAt) + " | " + string.Join(" ", loosedAt));
            }
        }

        [Test]
        public void ZzCasts([Values("agincourt", "cerignola", "thirty", "rebellion", "hattin", "pavia", "mohi", "malta", "rhodes", "otumba", "cajamarca", "zeelandia")] string battle)
        {
            World world;
            try { world = BodyDumpBench.Started(battle, 1, out ControlPlay play, out SimHost sim); } catch (Exception e) { TestContext.Out.WriteLine("CAST " + battle + " none: " + e.Message); return; }
            var n = new SortedDictionary<string, int>();
            foreach (Fighter f in world.Fighters) { string k = f.Corner + " " + f.Body.Inputs.Outfit?.Kind + "/" + f.Body.Inputs.Outfit?.Design; n[k] = n.TryGetValue(k, out int c) ? c + 1 : 1; }
            var parts = new List<string>(); foreach (KeyValuePair<string, int> k in n) parts.Add(k.Key + " x" + k.Value);
            TestContext.Out.WriteLine("CAST " + battle + " : " + string.Join("; ", parts));
        }
    }
}
