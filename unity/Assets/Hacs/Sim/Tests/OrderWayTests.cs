using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;
using static Hacs.Sim.Tests.OrdersTool;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A man under an order, still on the way to his place, with an enemy on him: his feet are the order's, his hands his own. He guards himself and strikes whoever is within reach, fights the one who
    /// bars his way, and goes on to his place as soon as he can; he does not leave it for a chase.
    /// </summary>
    public class OrderWayTests
    {
        private sealed class Walk
        {
            public World World;
            public Fighter Man, Foe;
            public double[] Place;
            /// <summary>He struck, and he put up a guard, further from his place than an order's leash; the least he was from it, at last.</summary>
            public bool Struck, Guarded;
            public double Nearest = double.PositiveInfinity, Ends;
        }

        /// <summary>
        /// Eight French men-at-arms ordered to `kind`; one of them stands 6 m behind his place, an English one `ahead` m before him on his way and `aside` m beside it. That one fights (`foeFights`) or
        /// stands there. The rest of the English stand far off.
        /// </summary>
        private static Walk Ordered(string kind, double ahead, double aside, bool foeFights, double seconds, int seed = 1)
        {
            CastSides cast = Levels.BattleOf("agincourt").Cast(Rng.Seeded(1));
            var entries = new List<WorldEntry>();
            foreach (BodyInputs inputs in cast["red"]) if (inputs.Mounted != true && entries.Count < 8) entries.Add(new WorldEntry { Inputs = inputs, Corner = "red" });
            foreach (WorldEntry red in entries.GetRange(1, 5)) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(red.Inputs), Corner = "blue" });
            World world = Engine.Sim.CreateWorld(OrdersTool.T, entries, WorldContent.Load(OrdersTool.T).Given(new WorldOptions { Seed = Js.ToUint32(seed), Arena = new Arena { HalfX = 60, HalfZ = 25 } }));
            Fighter leader = world.Fighters[0], man = world.Fighters[5], foe = world.Fighters[8];
            for (int i = 0; i < 8; i++) Engine.Sim.PlaceFighter(world.Fighters[i], 0, (i - 3.5) * 1.4);
            for (int i = 9; i < 13; i++) Engine.Sim.PlaceFighter(world.Fighters[i], 45, (i - 10.5) * 1.4);
            Engine.Sim.PlaceFighter(foe, 45, 8);
            AiFns.KeepLeaders(Ai, world);
            Command order = CommandFns.GiveOrder(Ai, world, leader, kind, new double[] { 1, 0 });
            Assert.That(order, Is.Not.Null, kind + " is given");
            string id = Js.NumberToString(man.Id);
            double[] PlaceNow() => order.Offset != null ? new[] { order.Base[id][0] + order.Offset[0], order.Base[id][1] + order.Offset[1] } : order.Places[id];
            double[] first = PlaceNow();
            Engine.Sim.PlaceFighter(man, first[0] - 6, first[1]);
            Engine.Sim.PlaceFighter(foe, first[0] - 6 + ahead, first[1] + aside);
            var stand = new OrderedSet<double> { leader.Id };
            for (int i = foeFights ? 9 : 8; i < 13; i++) stand.Add(world.Fighters[i].Id);
            var walk = new Walk { World = world, Man = man, Foe = foe };
            double leash = Ai.Command.Command.Leash;
            Engine.Sim.Advance(world, seconds, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, stand);
                foreach (Fighter still in current.Fighters) if (stand.Contains(still.Id)) { still.Move = 0; still.Strafe = 0; }
                walk.Place = PlaceNow();
                walk.Ends = Apart(At(man), walk.Place);
                walk.Nearest = Math.Min(walk.Nearest, walk.Ends);
                if (walk.Ends <= leash + 0.1) return;
                walk.Struck |= man.Punch != null;
                walk.Guarded |= man.Defence != null;
            });
            Assert.That(CommandFns.StandingOrder(world, "red"), Is.EqualTo(kind), "the order stands, no charge came of it");
            return walk;
        }

        /// <summary>
        /// Eight French ordered back with seven English on them, 2 m before their line, `room` m of field behind it: how far back each man of theirs still on his feet stands from where he stood after
        /// `seconds` (their leader aside), and how many of them struck a blow in the last half of it.
        /// </summary>
        private static (List<double> Back, int Struck) FallenBack(double room, double seconds)
        {
            CastSides cast = Levels.BattleOf("agincourt").Cast(Rng.Seeded(1));
            var entries = new List<WorldEntry>();
            foreach (BodyInputs inputs in cast["red"]) if (inputs.Mounted != true && entries.Count < 8) entries.Add(new WorldEntry { Inputs = inputs, Corner = "red" });
            foreach (WorldEntry red in entries.GetRange(1, 7)) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(red.Inputs), Corner = "blue" });
            const double half = 40;
            World world = Engine.Sim.CreateWorld(OrdersTool.T, entries, WorldContent.Load(OrdersTool.T).Given(new WorldOptions { Seed = 1, Arena = new Arena { HalfX = half, HalfZ = 20 } }));
            double line = room - half;
            // (The leader well aside: with him out his order would lapse.)
            Engine.Sim.PlaceFighter(world.Fighters[0], line, -17);
            for (int i = 1; i < 8; i++) Engine.Sim.PlaceFighter(world.Fighters[i], line, (i - 4) * 1.4);
            for (int i = 8; i < 15; i++) Engine.Sim.PlaceFighter(world.Fighters[i], line + 2, (i - 11) * 1.4);
            AiFns.KeepLeaders(Ai, world);
            Fighter leader = world.Fighters[0];
            Assert.That(CommandFns.GiveOrder(Ai, world, leader, "fallback", new double[] { 1, 0 }), Is.Not.Null);
            var struck = new HashSet<double>();
            RunOrders(world, leader, seconds, current =>
            {
                if (current.Time > seconds / 2) for (int i = 1; i < 8; i++) if (current.Fighters[i].Punch != null) struck.Add(i);
            });
            Assert.That(CommandFns.StandingOrder(world, "red"), Is.EqualTo("fallback"), "the order stands");
            return (world.Fighters.GetRange(1, 7).FindAll(CommandFns.InStateToHear).Select(man => line - At(man)[0]).OrderBy(back => back).ToList(), struck.Count);
        }

        [Test]
        public void ALineOrderedBackWithTheEnemyOnItGainsGroundToTheRear()
        {
            List<double> back = FallenBack(30, 20).Back;
            Assert.That(back.Count, Is.GreaterThanOrEqualTo(3), "men of the line still in the fight");
            Assert.That(back[back.Count / 2], Is.GreaterThan(1.5), "how far back they stand (m): " + string.Join(", ", back.Select(m => m.ToString("F1"))));
        }

        [Test]
        public void AtTheFieldsEdgeTheyTurnAndFightThere()
        {
            (List<double> back, int struck) = FallenBack(4, 24);
            Assert.That(back.All(m => m < 4), "nobody is off the field");
            Assert.That(struck, Is.GreaterThanOrEqualTo(2), "of the seven, those who struck in the last half");
        }

        [Test]
        public void HeStrikesTheEnemyWhoBarsHisWay([Values("advance", "wedge", "square", "fallback")] string kind)
        {
            Assert.That(Ordered(kind, 1.3, 0, false, 5).Struck, "a blow on the way");
        }

        [Test]
        public void HeGuardsHimselfOnTheWay([Values("advance", "wedge", "square", "fallback")] string kind)
        {
            int guarded = Enumerable.Range(1, 4).Count(seed => Ordered(kind, 0.4, 1.3, true, 5, seed).Guarded);
            Assert.That(guarded, Is.GreaterThanOrEqualTo(2), "of four fights, those in which he put up a guard on the way");
        }

        [Test]
        public void AnEnemyWhoStandsAsideDoesNotKeepHimFromHisPlace([Values("advance", "wedge", "square", "fallback")] string kind)
        {
            Walk walk = Ordered(kind, 2.0, 1.4, false, 20);
            Assert.That(walk.Nearest, Is.LessThan(1), "he came to his place");
            Assert.That(walk.Ends, Is.LessThan(2), "and keeps it");
        }
    }
}
