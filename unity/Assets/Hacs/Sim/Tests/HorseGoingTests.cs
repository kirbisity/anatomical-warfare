using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>A horse against the mud, a point and the stakes: the mechanisms (thresholds and directions, never who wins).</summary>
    public class HorseGoingTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static HorseMired Mired(double depth, double firm, double viscosity = 2, string barding = "chanfron")
        {
            World w = HorseBench.Mounted(HorseBench.Ground(depth, firm, viscosity), 0, 0, barding);
            return FieldWorks.HorseMire(w, w.Horses[0]);
        }

        [Test]
        public void DeeperOrStickierGroundLeavesAHorseLessPace()
        {
            HorseMired shallow = Mired(0.05, 0.1), plough = Mired(0.13, 0.2), deep = Mired(0.26, 0.5), loose = Mired(0.26, 0.5, 1), none = Mired(0, 0);
            Assert.That(none.Pace, Is.EqualTo(1));
            Assert.That(shallow.Pace < 1 && plough.Pace < shallow.Pace && deep.Pace < plough.Pace, Is.True, shallow.Pace + " " + plough.Pace + " " + deep.Pace);
            Assert.That(plough.Legs < shallow.Legs && deep.Legs < plough.Legs, Is.True);
            Assert.That(loose.Pace > deep.Pace && loose.Legs > deep.Legs, Is.True, "clay holds the hoof, water does not");
        }

        [Test]
        public void AHoofIsLateOnlyPastWhatItsLegsCanPlace_AndTheTireder()
        {
            World w = HorseBench.Mounted(HorseBench.Ground(0.26, 0.5), 0, 0);
            Horse horse = w.Horses[0];
            HorseBench.Ride(w, 0.1, 0);
            double Drops(double pace, double tire)
            {
                horse.Speed = pace; horse.Tire = tire;
                double sum = 0;
                for (int i = 0; i < 200; i++) sum += FieldWorks.HoofDrop(w, horse, i * 0.4 - 40, 0);
                return sum;
            }
            Assert.That(Drops(1.5, 1), Is.EqualTo(0), "at a walk it picks its feet out");
            Assert.That(Drops(9, 0) > Drops(6, 0) && Drops(6, 1) > Drops(6, 0), Is.True);
            Assert.That(FieldWorks.HoofDrop(w, horse, 3, 3), Is.EqualTo(FieldWorks.HoofDrop(w, horse, 3, 3)), "the ground's, not a draw's");
        }

        private static SimEvent Shoot(World w, double[] mark, double[] dir, double joules, double width = 0.022)
        {
            HorseHit hit = Ranged.HorseOnPath(w, null, V3.Sub(mark, V3.Scale(dir, 4)), V3.Add(mark, V3.Scale(dir, 4)));
            int events = w.Events.Count;
            Ranged.MissileInHorse(w, null, hit, dir, joules, true, 0, width);
            return w.Events.Skip(events).First(e => e.Kind == "horseHit");
        }

        [Test]
        public void AnArrowOpensWhatLiesOnItsWay()
        {
            World w = HorseBench.Mounted(null, 0, 0, "bare");
            Horse horse = w.Horses[0];
            double[] side = { 0, 0, 1 };
            double[] At(double x, double y) => Mounted.HorsePoint(horse, new[] { x * horse.Withers, y * horse.Withers, 0 });
            Assert.That(Shoot(w, At(0.24, 0.68), side, 90).Effects, Has.Member("through the heart"));
            Assert.That(Shoot(w, At(0.05, 0.82), side, 90).Effects.Exists(e => e.Contains("lung")), Is.True);
            Assert.That(Shoot(w, At(-0.3, 0.74), side, 90).Effects, Has.Member("into the gut"));
            Assert.That(Shoot(w, At(0.24, 0.68), side, 8).Effects, Has.No.Member("through the heart"), "a spent arrow stops short of it");
            for (int i = 0; i < 90 * 60 && horse.State == "up"; i++) Mounted.HorseTimers(w, horse, 1.0 / 60);
            Assert.That(horse.State, Is.Not.EqualTo("up"));
        }

        [Test]
        public void HurtPastWhatItBearsItBoltsTheWayTheHurtWent_ABetterRiderHoldsItLonger()
        {
            int Arrows(double skill)
            {
                World w = HorseBench.Mounted(null, 0, 0, "bare");
                Horse horse = w.Horses[0];
                w.Fighters[0].Body.Skill = skill;
                for (int n = 1; n < 20; n++)
                {
                    Shoot(w, Mounted.HorsePoint(horse, new[] { 0.4, 0.75 * horse.Withers, 0 }), new double[] { -1, 0, 0 }, 40);
                    if (Mounted.Bolting(w, horse)) { Assert.That(Math.Cos(horse.FledFrom.Value), Is.LessThan(-0.9), "back from where it came"); return n; }
                }
                return 99;
            }
            Assert.That(Arrows(0.1) < Arrows(1) && Arrows(1) < 20, Is.True);
        }

        [Test]
        public void AStakeHoldsByTheGroundItStandsIn_AndAHorseThatSeesItStops()
        {
            double Holds(double depth, double firm)
            {
                GridWorks works = FieldWorks.WorksOf(new MemoTables(), new Arena { HalfX = 320, HalfZ = 70, Works = HorseBench.Ground(depth, firm, 2, true) });
                return FieldWorks.StakeHolds(works, works.Stakes[0]);
            }
            Assert.That(Holds(0.26, 0.5) < Holds(0.13, 0.2) && Holds(0.13, 0.2) < Holds(0, 0), Is.True);
            World w = HorseBench.Mounted(HorseBench.Ground(0, 0, 2, true), -40, 0);
            HorseBench.Ride(w, 15, 20);
            Assert.That(w.Horses[0].At[0] > -20 && w.Horses[0].At[0] < 0 && w.Horses[0].State == "up" && !w.Events.Exists(e => e.Kind == "horseHit"), Is.True, "refused");
        }

        [Test]
        public void AChanfronOrAHorseCloseAheadShortensWhatItSees()
        {
            World bare = HorseBench.Mounted(null, 0, 0, "bare"), armoured = HorseBench.Mounted(null, 0, 0, "chanfron");
            Assert.That(Mounted.HorseSees(armoured, armoured.Horses[0]), Is.LessThan(Mounted.HorseSees(bare, bare.Horses[0])));
        }

        [Test]
        public void ABoltingHorseSwervesRoundAManItSees_WhateverHisSide()
        {
            World w = HorseBench.Mounted(null, 0, 0, "bare");
            Horse horse = w.Horses[0];
            Engine.Sim.PlaceFighter(w.Fighters[1], 40, 0.3);
            horse.Fright = 9; horse.FledFrom = 0; horse.BoltUntil = 60; horse.Speed = 9;
            HorseBench.Ride(w, 6, 20);
            Assert.That(horse.At[0], Is.GreaterThan(42), "past him");
            Assert.That(w.Events.Exists(e => e.Kind == "trod" || e.Kind == "trampled" || e.Kind == "crash"), Is.False, "and not over him");
        }

        [Test]
        public void AFallingHorseComesDownAsItTurnsOver_ItsHoovesNotInTheGround()
        {
            World w = HorseBench.Mounted(null, 0, 0, "bare");
            Horse horse = w.Horses[0];
            HorseBench.Ride(w, 0.5, 0);
            Mounted.BringDown(w, horse, "bled out");
            double last = double.PositiveInfinity;
            for (int i = 0; i < 90; i++)
            {
                Engine.Sim.Advance(w, 1.0 / 60);
                double pivot = Mounted.HorsePoint(horse, new[] { 0, 0.76 * horse.Withers, 0 })[1];
                Assert.That(pivot, Is.LessThanOrEqualTo(last + 1e-9), "only down");
                if (Math.Abs(horse.Roll) < 0.4 && horse.State == "falling") Assert.That(pivot, Is.GreaterThan(0.7 * horse.Withers), "not down before it has turned");
                foreach (var leg in horse.Legs) Assert.That(leg.Value.Hoof[1], Is.GreaterThan(-0.02), "hoof " + leg.Key + " at " + leg.Value.Hoof[1]); // js-for-of
                last = pivot;
            }
            Assert.That(horse.State, Is.EqualTo("down"));
            Assert.That(last, Is.EqualTo(0.21 * horse.Withers).Within(0.01));
        }

        /// <summary>Two enemies on their horses, each set down with its way, ridden straight on at a gallop for some seconds; what became of them.</summary>
        private static World Meet((double X, double Z, double Yaw) red, (double X, double Z, double Yaw) blue, double seconds)
        {
            var entries = new List<WorldEntry>
            {
                new WorldEntry { Inputs = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["steppeBow"]), ("mounted", true)), Corner = "red" },
                new WorldEntry { Inputs = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["knight"]), ("mounted", true)), Corner = "blue" },
            };
            World w = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 120, HalfZ = 90 } });
            Mounted.PlaceMounted(w, w.Fighters[0], red.X, red.Z, red.Yaw);
            Mounted.PlaceMounted(w, w.Fighters[1], blue.X, blue.Z, blue.Yaw);
            double[] ways = { red.Yaw, blue.Yaw };
            for (int i = 0; i < seconds * 60; i++)
                Engine.Sim.Advance(w, 1.0 / 60, (x, dt) =>
                {
                    for (int k = 0; k < 2; k++)
                    {
                        x.Horses[k].Goal = new Goal { Heading = ways[k], Speed = x.Horses[k].Paces.Gallop };
                        x.Horses[k].GoalAt = x.Time;
                    }
                });
            return w;
        }

        [Test]
        public void TwoEnemiesHorsesGoByEachOther_HeadOnAndCrossing()
        {
            foreach (double aside in new[] { 0.0, 0.4, -0.4 }) // js-for-of
            {
                World on = Meet((-45, aside, 0), (45, 0, Math.PI), 8);
                Assert.That(on.Horses[0].At[0] > 5 && on.Horses[1].At[0] < -5, Is.True, "past each other, " + aside);
                Assert.That(on.Events.Exists(e => e.Kind == "horseCrash"), Is.False, "head on, " + aside);
                // (Yaw a quarter to the right goes along -z: from z = 45 toward the first one's way, which it comes to as he does.)
                World across = Meet((-45, 0, 0), (0, 45 + aside, Math.PI / 2), 8);
                Assert.That(across.Events.Exists(e => e.Kind == "horseCrash"), Is.False, "crossing, " + aside);
                Assert.That(across.Horses[0].State == "up" && across.Horses[1].State == "up", Is.True);
            }
        }

        [Test]
        public void TwoRidersNeedTheirBarrelsAndTheirLegsToPass()
        {
            World w = Meet((-45, 0, 0), (45, 0, Math.PI), 0);
            Horse one = w.Horses[0], other = w.Horses[1];
            double barrels = 0.21 * (one.Withers + other.Withers);
            Assert.That(Mounted.PassRoom(one, other), Is.GreaterThan(barrels + 0.2).And.LessThan(1.5), "and near enough for a lance");
        }
    }
}
