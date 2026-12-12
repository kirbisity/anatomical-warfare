using System;
using System.Collections.Generic;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// F5 (A6's census on pilot-next): the readers that stood in for keys the census never saw (D19) read the census' fields now, each with
    /// its tripwire's line dropped in the same commit (AiStandInTests, AiFeetGoldenTests, DownUpStandInTests, MountedPhaseParityTests,
    /// FighterSeamTests). Each test here fails on the stand-in (a constant read or a NotPorted write) and passes on the field: Battle Mode's
    /// world.battleMode and world.commanders (battlegeneral.js:73 isCommander, :79 demote, :236 keepCommanders), world.commands
    /// (ai.js:1467 generalCharging; command.js:974 keepOrders, ported by B5r: an order whose giver is no man lapses, :990-991),
    /// fighter.guardOf (ai.js:1413 keepByGeneral, ported by B5r: a guard whose general still fights is on his duty, :1423), world.view.at (ai.js:1102 perceptionOf, a table duel's watch),
    /// world.arena.ride (mounted.js:1330 steerInside) and fighter.kneel (jump.js:125).
    /// </summary>
    public class CensusReaderFlipTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        private static OrderedMap<string, double?> Commanders(double? red, double? blue)
        {
            var commanders = new OrderedMap<string, double?>();
            commanders["red"] = red;
            commanders["blue"] = blue;
            return commanders;
        }

        [Test]
        public void InBattleModeOnlyTheSidesCommanderCommands()
        {
            var world = new World { BattleMode = true, Commanders = Commanders(3, null) };
            Assert.That(BattleGeneralFns.IsCommander(world, new Fighter { Corner = "red", Id = 3 }), Is.True, "red's commander");
            Assert.That(BattleGeneralFns.IsCommander(world, new Fighter { Corner = "red", Id = 4 }), Is.False, "another red man");
            Assert.That(BattleGeneralFns.IsCommander(world, new Fighter { Corner = "blue", Id = 5 }), Is.False, "blue's commander demoted (null)");
            world.BattleMode = false;
            Assert.That(BattleGeneralFns.IsCommander(world, new Fighter { Corner = "red", Id = 4 }), Is.True, "out of Battle Mode anyone");
        }

        [Test]
        public void DemoteWritesTheSidesCommanderNull()
        {
            var world = new World { BattleMode = true, Commanders = Commanders(3, 5) };
            BattleGeneralFns.Demote(world, "red");
            Assert.That(world.Commanders.TryGetValue("red", out double? red), Is.True);
            Assert.That(red, Is.Null);
            Assert.That(world.Commanders["blue"], Is.EqualTo(5));
            var keys = new List<string>();
            world.Commanders.KeysInto(keys);
            Assert.That(keys, Is.EqualTo(new[] { "red", "blue" }), "the key keeps its place");
        }

        [Test]
        public void KeepCommandersDemotesAFallenCommanderAndLetsHisGuardsGo()
        {
            var fighters = new List<Fighter>
            {
                new Fighter { Id = 0, Corner = "red", State = "out" },
                new Fighter { Id = 1, Corner = "red", State = "up", GuardOf = 0 },
                new Fighter { Id = 2, Corner = "blue", State = "up" },
                new Fighter { Id = 3, Corner = "blue", State = "up", GuardOf = 2 },
                new Fighter { Id = 4, Corner = "blue", State = "up", Crawling = true, Walking = true },
            };
            var world = new World { BattleMode = true, Commanders = Commanders(0, 2), Fighters = fighters };
            BattleGeneralFns.KeepCommanders(world);
            Assert.That(world.Commanders["red"], Is.Null, "red's commander is out: demoted");
            Assert.That(fighters[1].GuardOf, Is.Null, "his guard let go");
            Assert.That(world.Commanders["blue"], Is.EqualTo(2), "blue's commander fights on");
            Assert.That(fighters[3].GuardOf, Is.EqualTo(2), "his guard keeps him");
            // An AI commander crawling off falls; one played does not (battlegeneral.js:245).
            world.Commanders["blue"] = 4;
            fighters[3].GuardOf = 4;
            fighters[4].Player = true;
            BattleGeneralFns.KeepCommanders(world);
            Assert.That(world.Commanders["blue"], Is.EqualTo(4), "a man played crawling by his own choice has not fallen");
            fighters[4].Player = null;
            BattleGeneralFns.KeepCommanders(world);
            Assert.That(world.Commanders["blue"], Is.Null, "an AI commander crawling off has");
            Assert.That(fighters[3].GuardOf, Is.Null);
        }

        [Test]
        public void AGeneralsOwnChargeIsHisCharging()
        {
            var general = new Fighter { Id = 3, Corner = "red", Running = false, Move = 0 };
            var world = new World { Commands = new OrderedMap<string, Command>() };
            Assert.That(AiFns.GeneralCharging(world, general), Is.False, "no order, not running");
            world.Commands["red"] = new Command { Kind = "charge", By = 3 };
            Assert.That(AiFns.GeneralCharging(world, general), Is.True, "his own Charge stands over his side");
            world.Commands["red"] = new Command { Kind = "charge", By = 7 };
            Assert.That(AiFns.GeneralCharging(world, general), Is.False, "another man's Charge is not his");
            world.Commands["red"] = new Command { Kind = "hold", By = 3 };
            Assert.That(AiFns.GeneralCharging(world, general), Is.False, "his Hold");
        }

        [Test]
        public void KeepOrdersLapsesAnOrderWhoseGiverIsGone()
        {
            var world = new World { OpeningHoldUntil = 0, Fighters = new List<Fighter>(), Commands = new OrderedMap<string, Command>(), GroupCommands = new OrderedMap<string, GroupCommand>() };
            Assert.DoesNotThrow(() => CommandFns.KeepOrders(D, world), "no order stands: nothing lapses or marches");
            // command.js:989 an order nobody gave (`by` null, standingHold) never lapses.
            world.Commands["blue"] = new Command { Kind = "hold", By = null };
            // command.js:990-991 `world.fighters[command.by]` is no man (there is no fighter 0): his order lapses, its key deleted.
            world.Commands["red"] = new Command { Kind = "hold", By = 0 };
            Assert.DoesNotThrow(() => CommandFns.KeepOrders(D, world), "an order stands: command.js:974 keepOrders reads world.commands");
            Assert.That(world.Commands.ContainsKey("red"), Is.False, "command.js:990-991 the order of a giver who is no man lapses");
            Assert.That(world.Commands.ContainsKey("blue"), Is.True, "command.js:989 an order nobody gave is kept");
        }

        [Test]
        public void AGeneralsStandingGuardIsOnHisDuty()
        {
            var world = new World { Fighters = new List<Fighter>() };
            Assert.That(AiFns.KeepByGeneral(D, world, new Fighter { Id = 1, Corner = "red" }), Is.False, "ai.js:1420 nobody's guard");
            Assert.That(AiFns.KeepByGeneral(D, world, new Fighter { Id = 1, Corner = "red", GuardOf = 0 }), Is.False, "ai.js:1421-1422 his general is no man (there is no fighter 0)");
            world.Fighters.Add(new Fighter { Id = 0, Corner = "red", State = "up" });
            Assert.That(AiFns.KeepByGeneral(D, world, new Fighter { Id = 1, Corner = "red", State = "down", GuardOf = 0 }), Is.True, "ai.js:1423 his general still fighting, he down: on his duty");
        }

        [Test]
        public void ATableDuelWatchedIsPerceivedAboutTheCamerasMark()
        {
            var world = new World(T) { LargeBattle = true, Fighters = new List<Fighter>() };
            world.View = new View { Eye = new[] { 0.0, 2.0, 0.0 }, Ahead = new[] { 1.0, 0.0 }, Half = 0.5 };
            Assert.That(AiFns.PerceptionOf(D, world), Is.Null, "a view with no mark: none");
            world.View.At = new[] { 2.0, 3.0 };
            Perception view = AiFns.PerceptionOf(D, world);
            Assert.That(view.Id, Is.EqualTo(-1));
            Assert.That(view.At, Is.SameAs(world.View.At));
            Assert.That(view.Eye, Is.SameAs(world.View.Eye));
            Assert.That(view.Ahead, Is.SameAs(world.View.Ahead));
            Assert.That(view.Cos, Is.EqualTo(Math.Cos(Math.Min(Math.PI, 0.5 + D.Ai.Ai.Perceive.FrameSlack))));
            Assert.That(view.Engaged.Count, Is.EqualTo(0), "nobody is fighting the watcher");
        }

        [Test]
        public void ARiderKeepsToTheArenasRide()
        {
            var horse = new Horse { At = new[] { 8.0, 0.0 }, Speed = 0 };
            var world = new World(T) { Arena = new Arena { HalfX = 50, HalfZ = 50 } };
            Assert.That(Mounted.SteerInside(world, horse, 0, 1.5), Is.EqualTo(0), "the arena's own bounds: well inside");
            world.Arena.Ride = new ArenaRide { X = new[] { -10.0, 10.0 }, Z = new[] { -5.0, 5.0 }, Edge = 1 };
            Assert.That(Mounted.SteerInside(world, horse, 0, 1.5), Is.EqualTo(Math.Atan2((0 - 0) * 0.3, 0 - 8.0)), "the ride's: at its edge, turned to its middle");
        }

        [Test]
        public void AManKneelingIsKneelingToTheJump()
        {
            Assert.That(((IJumpFighter)new Fighter()).Kneel, Is.False);
            Assert.That(((IJumpFighter)new Fighter { Kneel = new KneelState { Share = 1 } }).Kneel, Is.True, "jump.js:125 `fighter.kneel` truthy");
        }
    }
}
