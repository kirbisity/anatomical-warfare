using System;
using System.Collections.Generic;
using System.Linq;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>What a kit's weight does by where it hangs, and what a neck does for the head on it: the mechanism, never who wins.</summary>
    public class LoadMechanismTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private static readonly MemoTables Memo = new MemoTables();

        private static BodyModel Built(string kind, double design) => Bodies.BuildBody(T, T.Moves, Memo, ArmourBuildTests.Man(kind, design));

        private static Fighter Standing(string kind, double design)
        {
            var entries = new List<WorldEntry> { new WorldEntry { Inputs = ArmourBuildTests.Man(kind, design), Corner = "red" }, new WorldEntry { Inputs = ArmourBuildTests.Man("casual", 0), Corner = "blue" } };
            return Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 1, KitLevel = _ => 0 }).Fighters[0];
        }

        [Test]
        public void TheParticlesWeighTheManAndHisKitAndTheKitIsWhereItHangs()
        {
            BodyModel bare = Built("casual", 0), knight = Built("knight", 0), regular = Built("mingBrigandine", 0);
            double gloves = 2 * T.Body.Body.GloveKg;
            foreach (BodyModel man in new[] { bare, knight, regular }) Assert.That(man.Masses.Sum(), Is.EqualTo(man.MassKg.Value + gloves).Within(1e-9)); // js-for-of
            Assert.That(knight.Masses[P.LFoot], Is.GreaterThan(bare.Masses[P.LFoot] + 0.5), "a greave and a sabaton");
            Assert.That(regular.Masses[P.LFoot], Is.EqualTo(bare.Masses[P.LFoot]).Within(1e-9), "a vest weighs nothing on the feet");
            Assert.That(regular.Masses[P.RHand], Is.EqualTo(bare.Masses[P.RHand]).Within(1e-9), "nor on the hands");
        }

        [Test]
        public void AKiloOnTheLegsCostsMoreThanAKiloOnTheTrunk()
        {
            BodyModel knight = Built("knight", 0), regular = Built("mingBrigandine", 0);
            Assert.That(regular.Load.WalkKg / regular.GearKg.Value, Is.InRange(0.99, 1.1), "a vest costs what it weighs");
            Assert.That(knight.Load.WalkKg / knight.GearKg.Value, Is.GreaterThan(regular.Load.WalkKg / regular.GearKg.Value));
            Assert.That(knight.Load.Leg, Is.LessThan(regular.Load.Leg));
            Assert.That(knight.Load.Turn, Is.LessThan(regular.Load.Turn), "and he turns slower");
            Assert.That(regular.Load.Turn, Is.InRange(0.8, 0.99));
            Assert.That(regular.Gear.Foot, Is.GreaterThan(0.98), "his legs are free");
        }

        [Test]
        public void ASleeveSlowsTheArmAndTiresItNotTheRestOfTheKit()
        {
            WeaponSpec sword = T.Weapons.Weapons["longsword"];
            BodyModel bare = Built("casual", 0), knight = Built("knight", 0), regular = Built("mingBrigandine", 0);
            double Pace(BodyModel man) => HandlingFns.HandlingOf(T.Handling, man, HandlingSpec.Of(sword)).Speed;
            Assert.That(Pace(regular), Is.EqualTo(Pace(bare)).Within(1e-9));
            Assert.That(Pace(knight), Is.LessThan(Pace(bare)).And.GreaterThan(0.75 * Pace(bare)));
            var cut = new MoveSpec { Mode = "cut" };
            Assert.That(Effort.StrokeHeft(T, sword, knight.Reach.Value, cut, knight.Load), Is.GreaterThan(Effort.StrokeHeft(T, sword, knight.Reach.Value, cut)));
            Assert.That(Effort.GuardWork(Standing("knight", 0)), Is.GreaterThan(1));
            Assert.That(Effort.GuardWork(Standing("mingBrigandine", 0)), Is.EqualTo(1));
        }

        [Test]
        public void ARunPastHisBreathEmptiesHimAWalkDoesNotAndArmourTheSooner()
        {
            double After(string kind, double design, double speed, double seconds)
            {
                var world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = ArmourBuildTests.Man(kind, design), Corner = "red" }, new WorldEntry { Inputs = ArmourBuildTests.Man("casual", 0), Corner = "blue" } }, new WorldOptions { Seed = 1, KitLevel = _ => 0 });
                Fighter man = world.Fighters[0];
                for (double t = 0; t < seconds; t += 0.1)
                {
                    man.RootVelocity = new[] { speed, 0.0 };
                    Timers.UpdateTimers(world, man, 0.1);
                }
                return man.Stamina;
            }
            Assert.That(After("knight", 0, 1.3, 600), Is.EqualTo(1).Within(1e-9), "ten minutes' walk in plate");
            Assert.That(After("sports", 0, 2.4, 600), Is.EqualTo(1).Within(1e-9), "a jog under his breath");
            Assert.That(After("sports", 0, 4, 30), Is.InRange(0.5, 0.95), "half a minute's run costs him");
            Assert.That(After("knight", 0, 3.2, 60), Is.LessThan(After("sports", 0, 3.2, 60) - 0.1), "and a man in plate more at the same pace");
            Assert.That(After("knight", 0, 3.2, 20), Is.GreaterThan(0.7), "a short charge is his to make");
            Assert.That(After("knight", 0, 3.2, 240), Is.LessThan(0.05), "four minutes at it are not");
        }

        private static double Head(Fighter man, double newtonSeconds, double peak, bool unseen = false) =>
            Knocks.HeadSpeed(T, man, newtonSeconds / man.Body.HeadEffectiveMass.Value, 1, peak, unseen);

        [Test]
        public void TheNeckHoldsAgainstALightBlowMoreThanAHardOneAndNeverByMuch()
        {
            Fighter thin = Standing("casual", 0), thick = Standing("casual", 0);
            thin.Body.NeckIndex = 0;
            thick.Body.NeckIndex = 1.4;
            double Gain(double peak) => 1 - Head(thick, 20, peak) / Head(thin, 20, peak);
            Assert.That(Gain(2000), Is.GreaterThan(Gain(4000)));
            Assert.That(Gain(4000), Is.GreaterThan(Gain(12000)).And.GreaterThan(0));
            Assert.That(Gain(4000), Is.LessThan(0.25), "a helping, not a shield");
            Assert.That(Head(thick, 20, 3000, true), Is.GreaterThan(Head(thick, 20, 3000)), "unwarned, the head snaps further");
            thick.Stamina = 0;
            Assert.That(Head(thick, 20, 3000), Is.GreaterThan(Head(Standing("casual", 0), 20, 3000) * 0.9), "spent, a thick neck holds less");
        }

        [Test]
        public void AHeavierHelmetLowersTheHeadsSpeedFromTheSameBlow()
        {
            Fighter bare = Standing("casual", 0), helmed = Standing("knight", 0);
            Assert.That(Head(helmed, 30, 6000), Is.LessThan(Head(bare, 30, 6000)));
        }

        [Test]
        public void AHelmetKnockedOffLeavesTheHeadOnly()
        {
            var fresh = Standing("knight", 0);
            double[] was = (double[])fresh.Body.Masses.Clone();
            double helmet = fresh.Body.Gear.Helmet.Mass, walk = fresh.Body.Load.WalkKg;
            var world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = ArmourBuildTests.Man("knight", 0), Corner = "red" }, new WorldEntry { Inputs = ArmourBuildTests.Man("casual", 0), Corner = "blue" } }, new WorldOptions { Seed = 1, KitLevel = _ => 0 });
            Fighter man = world.Fighters[0];
            Props.KnockHelmetOff(world, man, new SimEvent { Kind = "landed", HeadDeltaV = 1000, Point = new[] { man.X[0] + 0.1, man.X[1], man.X[2] }, Normal = new double[] { 1, 0, 0 }, Effects = new List<string>() });
            Assert.That(man.HelmetOff, Is.Not.Null);
            for (int i = 0; i < was.Length; i++)
            {
                if (i == P.Head) Assert.That(man.Body.Masses[i], Is.LessThan(was[i] - 0.8 * helmet));
                else Assert.That(man.Body.Masses[i], Is.EqualTo(was[i]).Within(1e-9), "particle " + i);
            }
            Assert.That(man.Body.Load.WalkKg, Is.LessThan(walk));
        }

        private static Fighter Marched(string kind, double design, MarchOrder march, bool rides = false)
        {
            BodyInputs man = ArmourBuildTests.Man(kind, design);
            if (rides) man = BodyInputs.JsWith(man, ("mounted", (bool?)true));
            World world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = man, Corner = "red" }, new WorldEntry { Inputs = ArmourBuildTests.Man("casual", 0), Corner = "blue" } }, new WorldOptions { Seed = 1, KitLevel = _ => 0 });
            if (march != null) Reserves.March(world, world.Fighters[0], march);
            return world.Fighters[0];
        }

        [Test]
        public void AMarchDrawsDownWhatComesBackInHoursAndTheMoreTheDearerTheKitAndTheGround()
        {
            MarchOrder Road(double km, double ground = 1, double rest = 0, double fed = 1, double drank = 1) => new MarchOrder { Metres = km * 1000, Pace = 1.3, Ground = ground, RestHours = rest, Fed = fed, Drank = drank };
            Fighter fresh = Marched("knight", 0, null), four = Marched("knight", 0, Road(4)), twenty = Marched("knight", 0, Road(20)), regular = Marched("mingBrigandine", 0, Road(20));
            Assert.That(fresh.Heat.Stores, Is.EqualTo(1));
            Assert.That(four.Heat.Stores, Is.LessThan(1).And.GreaterThan(twenty.Heat.Stores));
            Assert.That(twenty.Heat.Stores, Is.InRange(0.6, 0.9), "a day's march does not empty a man");
            Assert.That(regular.Heat.Stores, Is.GreaterThan(twenty.Heat.Stores));
            Assert.That(Marched("knight", 0, Road(20, ground: 1.8)).Heat.Stores, Is.LessThan(twenty.Heat.Stores));
            Assert.That(Marched("knight", 0, Road(20), rides: true).Heat.Stores, Is.GreaterThan(twenty.Heat.Stores), "the horse carries the harness");
            Assert.That(Marched("knight", 0, Road(20, drank: 0)).Heat.Dry, Is.GreaterThan(0.005), "no water on the way");
            Assert.That(twenty.Heat.Dry, Is.Zero);
            Assert.That(HeatFns.HeatRecovery(T.Config, twenty), Is.LessThan(HeatFns.HeatRecovery(T.Config, four)));
            Assert.That(twenty.Stamina, Is.LessThanOrEqualTo(Reserves.BarOf(twenty) + 1e-12).And.GreaterThan(0.7));
            Assert.That(Marched("knight", 0, Road(20, rest: 10)).Heat.Stores, Is.GreaterThan(twenty.Heat.Stores), "a night's rest and food");
            Assert.That(Marched("knight", 0, Road(20, rest: 10, fed: 0)).Heat.Stores, Is.LessThan(Marched("knight", 0, Road(20, rest: 10)).Heat.Stores), "but not on an empty belly");
        }

        [Test]
        public void ASecondsBreathDoesNotBringBackAMarch()
        {
            var world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = ArmourBuildTests.Man("knight", 0), Corner = "red" }, new WorldEntry { Inputs = ArmourBuildTests.Man("casual", 0), Corner = "blue" } }, new WorldOptions { Seed = 1, KitLevel = _ => 0 });
            Fighter man = world.Fighters[0];
            Reserves.March(world, man, new MarchOrder { Metres = 20000, Pace = 1.3, Ground = 1 });
            double left = man.Heat.Stores, most = Reserves.BarOf(man);
            Engine.Sim.Advance(world, 60);
            Assert.That(man.Heat.Stores, Is.LessThanOrEqualTo(left).And.GreaterThan(left - 0.01));
            Assert.That(man.Stamina, Is.LessThanOrEqualTo(most + 1e-9));
        }
    }
}
