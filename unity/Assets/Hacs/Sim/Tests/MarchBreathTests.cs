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
    /// <summary>A line on the march goes as fast as its slower men keep their breath: on firm ground at the order's pace, men in plate through deep mud slower, without a halt, and there with breath to fight.</summary>
    public class MarchBreathTests
    {
        /// <summary>Twelve French men-at-arms of Agincourt, their leader first, in two ranks on firm ground or in that field's mud; the English stand far off.</summary>
        private static (World World, Fighter Leader, List<Fighter> Men) Line(bool mud)
        {
            CastSides cast = Levels.BattleOf("agincourt").Cast(Rng.Seeded(1));
            var entries = new List<WorldEntry>();
            foreach (BodyInputs inputs in cast["red"]) if (inputs.Mounted != true && entries.Count < 12) entries.Add(new WorldEntry { Inputs = inputs, Corner = "red" });
            foreach (WorldEntry red in entries.GetRange(1, 5)) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(red.Inputs), Corner = "blue" });
            var arena = new Arena { HalfX = 65, HalfZ = 11.5 };
            if (mud) arena.Works = new Works { Soft = Levels.ArenaOf(Levels.BattleOf("agincourt")).Works.Soft };
            World world = Engine.Sim.CreateWorld(OrdersTool.T, entries, WorldContent.Load(OrdersTool.T).Given(new WorldOptions { Seed = 1, Arena = arena }));
            Engine.Sim.PlaceFighter(world.Fighters[0], -58, 0);
            for (int i = 1; i < 12; i++) Engine.Sim.PlaceFighter(world.Fighters[i], -52 - 1.2 * (i % 2), (i - 6) * 0.8);
            for (int i = 12; i < 17; i++) Engine.Sim.PlaceFighter(world.Fighters[i], 58, (i - 14) * 1.4);
            AiFns.KeepLeaders(Ai, world);
            return (world, world.Fighters[0], world.Fighters.GetRange(1, 11));
        }

        /// <summary>A second of it, the English standing where they are.</summary>
        private static void Second(World world, Fighter leader, double seconds = 1)
        {
            var stand = new OrderedSet<double> { leader.Id };
            for (int i = 12; i < 17; i++) stand.Add(world.Fighters[i].Id);
            Engine.Sim.Advance(world, seconds, (current, dt) =>
            {
                Hacs.Sim.AI.Think.ThinkAll(Ai, current, dt, stand);
                foreach (Fighter man in current.Fighters) if (stand.Contains(man.Id)) { man.Move = 0; man.Strafe = 0; }
            });
        }

        private static double Middle(IEnumerable<double> of) { double[] sorted = of.OrderBy(x => x).ToArray(); return sorted[sorted.Length / 2]; }

        /// <summary>The line's way of 45 m: how long it took, the middle man's wind at its end and the least of the middle man's way in any ten seconds of it.</summary>
        private static (double Seconds, double Wind, double Least) Marched(bool mud)
        {
            (World world, Fighter leader, List<Fighter> men) = Line(mud);
            Second(world, leader, 2);
            double[] from = men.Select(man => At(man)[0]).ToArray();
            Assert.That(CommandFns.GiveOrder(Ai, world, leader, "advance", new double[] { 1, 0 }), Is.Not.Null);
            var went = new List<double> { 0 };
            while (went[went.Count - 1] < 45 && went.Count < 400)
            {
                Second(world, leader);
                went.Add(Middle(men.Select((man, i) => At(man)[0] - from[i])));
            }
            double least = double.PositiveInfinity;
            for (int k = 15; k < went.Count; k++) least = Math.Min(least, went[k] - went[k - 10]);
            var told = (Seconds: (double)(went.Count - 1), Wind: Middle(men.Select(man => man.Stamina)), Least: least);
            TestContext.Out.WriteLine((mud ? "mud: " : "firm: ") + told.Seconds + " s, wind " + told.Wind.ToString("F2") + ", least in ten seconds " + told.Least.ToString("F1") + " m");
            return told;
        }

        [Test]
        public void OnFirmGroundTheLineGoesAtTheOrdersPace()
        {
            (double seconds, double wind, _) = Marched(false);
            Assert.That(seconds, Is.InRange(50, 68), "45 m at 0.8 m/s");
            Assert.That(wind, Is.GreaterThan(Ai.Ai.Ai.Breather.Until));
        }

        [Test]
        public void InPlateThroughDeepMudItGoesSlowerWithoutAHaltAndArrivesWithBreath()
        {
            if (!CommandFns.TheMarchSparesItsWind) Assert.Ignore("the march's sparing of its wind is switched off (CommandFns.TheMarchSparesItsWind)");
            (double seconds, double wind, double least) = Marched(true);
            Assert.That(seconds, Is.InRange(60, 300), "slower than on firm ground, and there");
            Assert.That(wind, Is.GreaterThanOrEqualTo(Ai.Ai.Ai.Breather.Until), "the wind at which a man goes back into the fight (AI.breather.until)");
            Assert.That(least, Is.GreaterThan(1), "the way of the middle man in the slowest ten seconds (m)");
        }

        [Test]
        public void FallingBackInTheMudIsSlowerThanGoingForwardThere()
        {
            double Way(string kind)
            {
                (World world, Fighter leader, List<Fighter> men) = Line(true);
                foreach (Fighter man in men) Engine.Sim.PlaceFighter(man, At(man)[0] + 40, At(man)[1]);
                Second(world, leader, 2);
                double[] from = men.Select(man => At(man)[0]).ToArray();
                CommandFns.GiveOrder(Ai, world, leader, kind, new double[] { 1, 0 });
                Second(world, leader, 30);
                return Middle(men.Select((man, i) => Math.Abs(At(man)[0] - from[i])));
            }
            double forward = Way("advance"), back = Way("fallback");
            Assert.That(back, Is.GreaterThan(1), "it goes back (m in 30 s)");
            Assert.That(back, Is.LessThan(forward), "forward " + forward.ToString("F1") + " m in 30 s");
        }

        [Test]
        public void ToldToChargeOutOfTheMarchTheyGoAtOnce()
        {
            (World world, Fighter leader, List<Fighter> men) = Line(true);
            CommandFns.GiveOrder(Ai, world, leader, "advance", new double[] { 1, 0 });
            Second(world, leader, 15);
            double[] marching = men.Select(man => At(man)[0]).ToArray();
            Second(world, leader, 3);
            double march = Middle(men.Select((man, i) => At(man)[0] - marching[i])) / 3;
            CommandFns.GiveOrder(Ai, world, leader, "charge", new double[] { 1, 0 });
            double[] from = men.Select(man => At(man)[0]).ToArray();
            Second(world, leader, 3);
            Assert.That(CommandFns.StandingOrder(world, "red"), Is.EqualTo("charge"));
            Assert.That(Middle(men.Select((man, i) => At(man)[0] - from[i])) / 3, Is.GreaterThan(march * 1.2), "their pace (m/s) in its first three seconds; on the march it was " + march.ToString("F2"));
        }

        /// <summary>Eleven French in a line, eleven or no English 2 m before it or far off, the French ordered back: how far the middle man has gone after `seconds`, straight back and in all.</summary>
        private static (double Straight, double All, World World, List<Fighter> Men) Back(double enemy, double leaderAt, bool looksAway, double seconds, List<WorksWall> walls = null)
        {
            CastSides cast = Levels.BattleOf("agincourt").Cast(Rng.Seeded(1));
            var entries = new List<WorldEntry>();
            foreach (BodyInputs inputs in cast["red"]) if (inputs.Mounted != true && entries.Count < 12) entries.Add(new WorldEntry { Inputs = inputs, Corner = "red" });
            foreach (WorldEntry red in entries.GetRange(1, 11)) entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(red.Inputs), Corner = "blue" });
            var arena = new Arena { HalfX = 60, HalfZ = 40 };
            if (walls != null) arena.Works = new Works { Walls = walls };
            World world = Engine.Sim.CreateWorld(OrdersTool.T, entries, WorldContent.Load(OrdersTool.T).Given(new WorldOptions { Seed = 1, Arena = arena }));
            Fighter leader = world.Fighters[0];
            Engine.Sim.PlaceFighter(leader, -6, leaderAt);
            for (int i = 1; i < 12; i++) Engine.Sim.PlaceFighter(world.Fighters[i], 0, (i - 6) * 1.2);
            // (The English some way along the front, so that their middle does not lie straight before it.)
            for (int i = 12; i < 23; i++) Engine.Sim.PlaceFighter(world.Fighters[i], enemy, (i - 17) * 1.2 + 4);
            AiFns.KeepLeaders(Ai, world);
            List<Fighter> men = world.Fighters.GetRange(1, 11);
            Dictionary<Fighter, double[]> from = men.ToDictionary(man => man, At);
            Assert.That(CommandFns.GiveOrder(Ai, world, leader, "fallback", new double[] { looksAway ? -1 : 1, 0 }), Is.Not.Null);
            RunOrders(world, leader, seconds);
            List<Fighter> up = men.FindAll(CommandFns.InStateToHear);
            return (Middle(up.Select(man => from[man][0] - At(man)[0])), Middle(up.Select(man => Apart(from[man], At(man)))), world, up);
        }

        [Test]
        public void WithTheEnemyOnThemTheyGoBackTheWayTheyWereOrderedNotAlongTheirFront([Values(-20.0, 0.0)] double leaderAt)
        {
            (double straight, double all, _, _) = Back(2, leaderAt, false, 25);
            Assert.That(straight, Is.GreaterThan(6), "straight back (m)");
            Assert.That(straight, Is.GreaterThan(0.8 * all), "of " + all.ToString("F1") + " m in all");
        }

        [Test]
        public void OrderedByAManWithHisBackToTheEnemyTheyGoBackAwayFromHimAllTheSame()
        {
            Assert.That(Back(2, 0, true, 20).Straight, Is.GreaterThan(4));
        }

        [Test]
        public void AWallBehindThemIsGoneRound()
        {
            var wall = new List<WorksWall> { new WorksWall { Points = new List<double[]> { new[] { -6.0, -3 }, new[] { -6.0, 3 } }, Height = 3, Kind = "wood" } };
            (double straight, _, World world, List<Fighter> up) = Back(30, -20, false, 45, wall);
            Assert.That(straight, Is.GreaterThan(12), "the middle man, straight back (m)");
            Assert.That(up.Count(man => At(man)[0] > -6), Is.LessThanOrEqualTo(1), "still before the wall, of " + up.Count + ": " + string.Join(" ", up.Select(man => At(man)[0].ToString("F1") + "/" + At(man)[1].ToString("F1"))));
        }
    }
}
