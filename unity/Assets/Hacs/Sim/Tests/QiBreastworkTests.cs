using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Qi Jiguang's breastwork (owner, 12-23, in the place of the ditch across the square): three short lengths of low rammed earth before the squads, open between them, solid by the works' own
    /// rules: men go round it, a missile or a blade under its top is stopped and over it is not.
    /// </summary>
    public class QiBreastworkTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static World Square(params double[][] men)
        {
            Works works = OrdersTool.Levels.ArenaOf(OrdersTool.Levels.BattleOf("qiJiguang")).Works;
            var entries = new List<WorldEntry>();
            for (int i = 0; i < Math.Max(2, men.Length); i++) entries.Add(new WorldEntry { Inputs = Body.BodyInputsClone.Of(T.Body.Presets["contender"]), Corner = i == 0 ? "red" : "blue" });
            World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 18, HalfZ = 9, Works = works } });
            for (int i = 0; i < men.Length; i++) Engine.Sim.PlaceFighter(world.Fighters[i], men[i][0], men[i][1]);
            return world;
        }

        private static List<Wall> Walls(World world) => FieldWorks.WorksOf(world.Memo, world.Arena).Walls;

        [Test]
        public void TheSquareIsNotDugUpAndThreeShortLowLengthsStandOnIt()
        {
            Works works = OrdersTool.Levels.ArenaOf(OrdersTool.Levels.BattleOf("qiJiguang")).Works;
            Assert.That(works.Ditches, Is.Null);
            World world = Square();
            GridWorks laid = FieldWorks.WorksOf(world.Memo, world.Arena);
            Assert.That(laid.Relief, Is.False, "the ground is level");
            Assert.That(laid.Walls.Count, Is.EqualTo(3));
            foreach (Wall wall in laid.Walls)
            {
                Assert.That(wall.Kind, Is.EqualTo("earth"));
                Assert.That(wall.Height, Is.InRange(1.0, 1.2));
                Assert.That(wall.Cover.Thick, Is.InRange(0.6, 0.8));
                Assert.That(wall.Length + wall.Cover.Thick, Is.InRange(1.5, 3));
            }
        }

        [Test]
        public void ItsGapsAreWideEnoughForASquadTwoAbreastAndItStandsBeforeTheShields()
        {
            Wall[] walls = Walls(Square()).OrderBy(w => w.A[1]).ToArray();
            for (int k = 0; k + 1 < walls.Length; k++)
                Assert.That(walls[k + 1].A[1] - walls[k].B[1] - walls[k].Cover.Thick, Is.GreaterThan(2.5), "gap " + k);
            // (past its two ends, inside the fought floor)
            Assert.That(9 - (walls[2].B[1] + 0.35), Is.GreaterThan(2));
            Assert.That(9 + (walls[0].A[1] - 0.35), Is.GreaterThan(2));
            double shields = LevelWorld.FormationOf(OrdersTool.Levels.BattleOf("qiJiguang").Formation, "qiJiguang").Orders["blue"].Front.Value;
            foreach (Wall wall in walls) Assert.That(shields - Math.Max(wall.A[0], wall.B[0]) - 0.35, Is.InRange(0.4, 1.2), "close before the shields' line at " + shields);
        }

        [Test]
        public void ABallOrABladeUnderItsTopIsStoppedAndOneOverItIsNot()
        {
            World world = Square();
            var ball = new ScreenMissile { Area = T.Shot.Cover.BallArea, Joules = 1500 };
            Assert.That(CoverFns.ScreensClear(world, new[] { 9, 0.7, 0.1 }, new[] { 13, 0.7, 0.1 }, ball), Is.False, "a ball at the hip");
            Assert.That(CoverFns.ScreensClear(world, new[] { 13, 1.45, 0.1 }, new[] { 6, 1.3, 0.1 }, ball), Is.True, "a gunner fires over it");
            Assert.That(CoverFns.ScreensClear(world, new[] { 9, 0.7, 2.7 }, new[] { 13, 0.7, 2.7 }, ball), Is.True, "and through the gap");
            Assert.That(FieldWorks.EarthBetween(world, new[] { 10.2, 1.2, 0.1 }, new[] { 11.6, 0.4, 0.1 }), Is.True, "a cut at the legs behind it");
            Assert.That(FieldWorks.EarthBetween(world, new[] { 10.2, 1.3, 0.1 }, new[] { 11.6, 1.4, 0.1 }), Is.False, "a thrust over it at the chest");
            Assert.That(FieldWorks.EarthBetween(world, new[] { 10.2, 1.2, 2.7 }, new[] { 11.6, 0.4, 2.7 }), Is.False, "and in the gap");
        }

        [Test]
        public void AManWalksRoundItAndNeverIntoIt()
        {
            foreach (double z in new[] { -5.9, -5.0, -0.3, 0.1, 0.6, 5.1, 5.8 })
            {
                World world = Square(new[] { 8.5, z }, new[] { -10.0, 0 });
                Fighter man = world.Fighters[0];
                GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
                double least = double.PositiveInfinity;
                int steps = 0;
                for (; steps < 60 * 12 && man.Root[0] < 12.5; steps++)
                {
                    double[] step = FieldWorks.StepOnWorks(works, man, new[] { 1.4, 0 }, world);
                    man.Root = new[] { man.Root[0] + step[0] / 60, man.Root[1] + step[1] / 60 };
                    FieldWorks.KeepRootOff(works, man, world);
                    foreach (Wall w in works.Walls)
                    {
                        double t = Math.Max(0, Math.Min(w.Length, (man.Root[0] - w.A[0]) * w.U[0] + (man.Root[1] - w.A[1]) * w.U[1]));
                        least = Math.Min(least, JsMath.Hypot(man.Root[0] - w.A[0] - w.U[0] * t, man.Root[1] - w.A[1] - w.U[1] * t));
                    }
                }
                Assert.That(man.Root[0], Is.GreaterThanOrEqualTo(12.5), "stuck, from z " + z);
                Assert.That(least, Is.GreaterThan(0.35), "in the earth, from z " + z);
            }
        }
    }
}
