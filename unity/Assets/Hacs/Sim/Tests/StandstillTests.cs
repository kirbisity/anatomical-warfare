using System.Collections.Generic;
using System.Text;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>The battle's end by standstill (Game/BattleEnd.cs Standstill): a field where nobody fights, shoots or comes on any more is over, and who holds it is who has clearly the more men.</summary>
    public class StandstillTests
    {
        /// <summary>
        /// Agincourt at its start, the lines counted as having met: `french` Frenchmen on foot and their commander told to stand, the
        /// English archers without an arrow, `archers` of them kept with their commander (all the English when it is not given).
        /// </summary>
        private static World StoodStill(int french, int archers, int playAs, out ControlPlay play, out SimHost sim)
        {
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) => { if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length)); });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"battle\",\"key\":\"agincourt\"},\"seed\":1,\"playAs\":" + playAs + "}");
            lock (BigBattleBench.HostData) host.Receive(LivePackets.Start, start, start.Length);
            Assert.That(errors, Is.Empty, "the start");
            sim = host.Host;
            play = BigBattleBench.HostData.Value.Play.Fresh();
            World world = host.World;
            Fighter frenchLord = world.Fighters[(int)world.Commanders["red"].Value];
            Fighter englishLord = world.Fighters[(int)world.Commanders["blue"].Value];
            int kept = 0, bows = 0;
            foreach (Fighter man in world.Fighters)
            {
                if (man.Corner == "blue" && !ReferenceEquals(man, englishLord) && man.Player != true)
                {
                    bool archer = man.Weapon != null && man.Weapon.Spec.Ranged == true;
                    if (archer) { man.Weapon.Spent = true; man.Arrows = 0; }
                    if (archers >= 0 && (!archer || bows++ >= archers)) AiFns.LeaveField(world, man, "taken off for the test");
                }
                if (man.Corner != "red" || ReferenceEquals(man, frenchLord) || man.Player == true) continue;
                if (man.Mount == null && kept < french) kept++;
                else AiFns.LeaveField(world, man, "taken off for the test");
            }
            Assert.That(CommandFns.GiveOrder(play.Ai, world, frenchLord, "hold"), Is.Not.Null, "the French told to stand");
            world.ContactAt = world.Time;
            return world;
        }

        private static void Run(World world, ControlPlay play, SimHost sim, double seconds)
        {
            double until = world.Time + seconds;
            while (world.Time < until && world.Verdict == null)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                BattleEnd.JudgeBattle(play.Ai, world);
            }
        }

        [Test]
        public void AFieldThatStandsStillIsHeldByTheSideWithClearlyMoreMen()
        {
            // Twelve Frenchmen and their lord who stand; all the English, the archers with nothing left to loose. Nobody comes on: within a minute and a little the day is over.
            World world = StoodStill(12, -1, -1, out ControlPlay play, out SimHost sim);
            Run(world, play, sim, 50);
            Assert.That(world.Verdict, Is.Null, "not before its minute");
            Run(world, play, sim, 20);
            Assert.That(world.Verdict, Is.Not.Null, "the battle over");
            Assert.That(world.Verdict.How, Is.EqualTo("standstill"));
            Assert.That(world.Verdict.Winner, Is.EqualTo("blue"), "the English hold the field");
        }

        [Test]
        public void TheProofsStandstillIsTheGamesOwn_FromTheReadingToTheVerdict()
        {
            // (the walk that shows the Conclude button puts the standstill's clock back: from there on nothing is the proof's)
            World world = StoodStill(12, -1, -1, out ControlPlay play, out SimHost sim);
            sim.Command.Player = (int)world.Commanders["blue"].Value;
            sim.Command.Stick = new SimStick { Keys = new List<string>(), Ahead = new double[] { 1, 0 }, Right = new double[] { 0, 1 }, Running = false, Throttle = 0 };
            Run(world, play, sim, 2);
            Assert.That(BattleEnd.StoodStill(world), Is.False);
            sim.Tick(new HostTick { Dt = 1.0 / 60, Speed = 1, ProofStill = true });
            Assert.That(BattleEnd.StoodStill(world), Is.True);
            Assert.That(world.Verdict, Is.Null, "his to end, who leads");
            sim.Tick(HostTick.FromJson(1.0 / 60, 1, 0, Hacs.Sim.Foundation.Data.ParseJson("{\"actions\":[{\"kind\":\"conclude\"}]}", "tick")));
            Assert.That(world.Verdict, Is.Not.Null, "concluded");
            Assert.That(world.Verdict.How, Is.EqualTo("standstill"));
            Assert.That(world.Verdict.Winner, Is.EqualTo("blue"), "the ground was theirs to hold");
        }

        [Test]
        public void TheSideWithGroundToHoldHoldsItThoughOutnumbered()
        {
            // Seventeen French against twelve English behind their stakes: the attack has died away, and the field is the defender's (Cerignola's ending).
            World world = StoodStill(16, 11, -1, out ControlPlay play, out SimHost sim);
            Run(world, play, sim, 70);
            Assert.That(world.Verdict, Is.Not.Null, "the battle over");
            Assert.That(world.Verdict.How, Is.EqualTo("standstill"));
            Assert.That(world.Verdict.Winner, Is.EqualTo("blue"), "the English hold the field");
        }

        [Test]
        public void WithNoGroundToHoldAndTheNumbersCloseNobodyHoldsIt()
        {
            // Thirteen French against twelve English, the level's word for the English ground taken away: nobody has the more by a quarter.
            World world = StoodStill(12, 11, -1, out ControlPlay play, out SimHost sim);
            Assert.That(world.HeldGround, Is.EqualTo("blue"), "the level's word");
            world.HeldGround = null;
            Run(world, play, sim, 70);
            Assert.That(world.Verdict, Is.Not.Null, "the battle over");
            Assert.That(world.Verdict.How, Is.EqualTo("standstill"));
            Assert.That(world.Verdict.Winner, Is.Null, "nobody holds the field");
        }

        /// <summary>The clock made to fall now: the lines counted as met its whole length ago, the level's own length none.</summary>
        private static Verdict AtTheClock(World world, ControlPlay play)
        {
            world.TimeLimit = 0;
            world.ContactAt = world.Time - BattleEndSpec.TimeLimit;
            return BattleEnd.JudgeBattle(play.Ai, world);
        }

        [Test]
        public void AtTheClockWithTheHeadsCloseTheSideWithGroundToHoldHasHeldIt()
        {
            // Thirteen French against twelve English when time is up: nobody by heads, and the English still stand on the ground they had to hold.
            World world = StoodStill(12, 11, -1, out ControlPlay play, out SimHost sim);
            Verdict verdict = AtTheClock(world, play);
            Assert.That(verdict, Is.Not.Null, "the clock");
            Assert.That(verdict.How, Is.EqualTo("time"));
            Assert.That(verdict.Winner, Is.EqualTo("blue"), "the English held their ground");
        }

        [Test]
        public void AtTheClockAnAttackerWithAQuarterMoreMenHasTheField()
        {
            // Seventeen French against twelve English: the attacker has the field, stakes or no stakes.
            World world = StoodStill(16, 11, -1, out ControlPlay play, out SimHost sim);
            Verdict verdict = AtTheClock(world, play);
            Assert.That(verdict, Is.Not.Null, "the clock");
            Assert.That(verdict.How, Is.EqualTo("time"));
            Assert.That(verdict.Winner, Is.EqualTo("red"), "the French have the field");
        }

        [Test]
        public void AtTheClockWithNoGroundToHoldAndTheHeadsCloseNobodyHasIt()
        {
            World world = StoodStill(12, 11, -1, out ControlPlay play, out SimHost sim);
            world.HeldGround = null;
            Verdict verdict = AtTheClock(world, play);
            Assert.That(verdict, Is.Not.Null, "the clock");
            Assert.That(verdict.How, Is.EqualTo("time"));
            Assert.That(verdict.Winner, Is.Null, "a drawn field");
        }

        [Test]
        public void WhileAPlayerLeadsItIsHisToConclude()
        {
            World world = StoodStill(12, -1, -1, out ControlPlay play, out SimHost sim);
            // (The English commander played: the step reads the command's man and marks him.)
            sim.Command.Player = (int)world.Commanders["blue"].Value;
            sim.Command.Stick = new SimStick { Keys = new List<string>(), Ahead = new double[] { 1, 0 }, Right = new double[] { 0, 1 }, Running = false, Throttle = 0 };
            Run(world, play, sim, 5);
            Assert.That(BattleEnd.ConcludeBattle(world), Is.Null, "nothing to conclude yet");
            Run(world, play, sim, 70);
            Assert.That(world.Verdict, Is.Null, "the battle is his to end");
            Verdict called = BattleEnd.ConcludeBattle(world);
            Assert.That(called, Is.Not.Null, "concluded");
            Assert.That(called.How, Is.EqualTo("standstill"));
            Assert.That(called.Winner, Is.EqualTo("blue"));
        }
    }
}
