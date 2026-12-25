using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A wall drawn over several points is one wall: a man who walks into it goes along it round its bends to what he goes for, and turns for its nearer end only where it stands between. (At Agincourt
    /// the French stood in the bends of the wood's edge till the end of the battle, their leader among them: one stretch sent a man on, the next sent him back.)
    /// </summary>
    public class WallBendTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static World With(Works works, double halfX = 30, double halfZ = 15)
        {
            var entries = new List<WorldEntry>();
            for (int i = 0; i < 2; i++) entries.Add(new WorldEntry { Inputs = Body.BodyInputsClone.Of(T.Body.Presets["contender"]), Corner = i == 0 ? "red" : "blue" });
            return Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = halfX, HalfZ = halfZ, Works = works } });
        }

        private static Works Edge(params double[][] points) => new Works { Walls = new List<WorksWall> { new WorksWall { Points = points.ToList(), Height = 6, Kind = "wood" } } };

        /// <summary>He walks for the goal at 1.4 m/s, stepping aside by `aside` (m/s, + to his left) as he goes, the works turning his step: the seconds he needs, infinite when he does not get there in `most`.</summary>
        private static double Walks(World world, double[] from, double[] goal, double aside, double most, bool player = false)
        {
            Fighter man = world.Fighters[0];
            Engine.Sim.PlaceFighter(man, from[0], from[1]);
            man.AlongWall = null;
            man.Player = player;
            man.GoTo = player ? null : new[] { goal[0], 0, goal[1] };
            GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
            for (int step = 0; step < most * 60; step++)
            {
                double x = goal[0] - man.Root[0], z = goal[1] - man.Root[1], far = Math.Sqrt(x * x + z * z);
                if (far < 0.5) return step / 60.0;
                x /= far;
                z /= far;
                double[] way = FieldWorks.StepOnWorks(works, man, new[] { 1.4 * x + aside * z, 1.4 * z - aside * x }, world);
                man.Root = new[] { man.Root[0] + way[0] / 60, man.Root[1] + way[1] / 60 };
                FieldWorks.KeepRootOff(works, man, world);
            }
            return double.PositiveInfinity;
        }

        [Test]
        public void HeGetsOutOfABendAndOnBothWaysRoundPressedIntoItOrNot([Values(false, true)] bool player, [Values(2.0, 6.0)] double deep)
        {
            // A corner drawn over three points, the men inside it: each side `deep` m back over 10 m.
            World world = With(Edge(new[] { -10.0, -10 + deep }, new[] { 0.0, -10 }, new[] { 10.0, -10 + deep }));
            foreach (double aside in new[] { -1.4, -0.7, 0, 0.7, 1.4 })
                foreach (double start in new[] { -7.0, -2, 0, 2, 7 })
                    foreach (int side in new[] { -1, 1 })
                    {
                        double[] from = { start, -10 + deep * Math.Abs(start) / 10 + 0.5 }, goal = { side * 12, -10 + deep * 1.2 + 0.8 };
                        // (A sidestep off the goal's line as wide as the way to it goes round it for ever, wall or none: only the one into the wall counts.)
                        if (aside * side < 0) continue;
                        Assert.That(Walks(world, from, goal, aside, 40, player), Is.LessThan(40), "from x " + start + " to x " + goal[0] + ", aside " + aside);
                    }
        }

        [Test]
        public void BehindAWallHeGoesRoundItsNearerEndNotTheNearerEndOfItsStretch()
        {
            // Three stretches, 18 m in all; what he goes for is right behind it. The nearer end is the one at x 8.
            World world = With(Edge(new[] { -10.0, 0 }, new[] { 0.0, -1 }, new[] { 5.0, -1 }, new[] { 8.0, 0 }));
            foreach (double start in new[] { 0.5, 1.5, 3, 6 })
                Assert.That(Walks(world, new[] { start, 0.5 }, new[] { start, -6.0 }, 0, 40), Is.LessThan(25), "from x " + start);
        }

        [Test]
        public void StraightBehindAShortWallHeGoesRoundItFromWhereverHeStands()
        {
            World world = With(Edge(new[] { -3.0, 0 }, new[] { 3.0, 0 }));
            for (int start = -8; start <= 8; start++)
                foreach (double goal in new[] { -2.0, 0, 2 })
                    Assert.That(Walks(world, new[] { start / 2.0, 2 }, new[] { goal, -3.0 }, 0, 15), Is.LessThan(15), "from x " + start / 2.0 + " to x " + goal);
        }

        [Test]
        public void AWallWithAGapIsTwoWalls()
        {
            Works works = Edge(new[] { -10.0, 0 }, new[] { 0.0, 0 }, new[] { 10.0, 0 });
            works.Walls[0].Gaps = new List<double[]> { new[] { 3.0, 5.0 } };
            World world = With(works);
            // (From x -3, the gap at -7 to -5 is nearer than the end at 10.)
            Assert.That(Walks(world, new[] { -3.0, 0.5 }, new[] { -3.0, -5.0 }, 0, 40), Is.LessThan(20));
        }

        [Test]
        public void AlongTheWoodsOfAgincourtNobodyStandsStill()
        {
            Arena field = OrdersTool.Levels.ArenaOf(OrdersTool.Levels.BattleOf("agincourt"));
            World world = With(field.Works, field.HalfX, field.HalfZ);
            foreach (int side in new[] { -1, 1 })
                for (double x = -48; x < 0; x += 3)
                {
                    // (Half a metre inside the edge, wherever it runs there.)
                    List<double[]> edge = field.Works.Walls[0].Points;
                    int k = edge.FindIndex(p => p[0] > x) - 1;
                    double z = side * (Math.Abs(edge[k][1] + (edge[k + 1][1] - edge[k][1]) * (x - edge[k][0]) / (edge[k + 1][0] - edge[k][0])) - 0.5);
                    // Up the field for the archers, stepping aside into the wood's edge as he goes; and back again to where he came from.
                    Assert.That(Walks(world, new[] { x, z }, new[] { 4.0, side * 7.0 }, side * -1.0, 80), Is.LessThan(80), "up from " + x + ", " + z);
                    Assert.That(Walks(world, new[] { 3.0, side * 7.5 }, new[] { -50.0, side * 10.0 }, side * 1.0, 100), Is.LessThan(100), "back to -50, side " + side);
                }
        }
    }
}
