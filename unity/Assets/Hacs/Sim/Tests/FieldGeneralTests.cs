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
    /// <summary>The general of a side nobody plays (AI/FieldGeneralFns.cs): whom he commands, that he uses the player's orders, and that a played side hears the player alone.</summary>
    public class FieldGeneralTests
    {
        private static World Started(string battle, int playAs, out ControlPlay play, out SimHost sim)
        {
            var errors = new List<string>();
            var host = new LiveHost(BigBattleBench.HostData.Value, () => 0, (kind, payload, length) => { if (kind == LivePackets.Error) errors.Add(Encoding.UTF8.GetString(payload, 0, length)); });
            byte[] start = Encoding.UTF8.GetBytes("{\"entry\":{\"mode\":\"battle\",\"key\":\"" + battle + "\"},\"seed\":1,\"playAs\":" + playAs + "}");
            lock (BigBattleBench.HostData) host.Receive(LivePackets.Start, start, start.Length);
            Assert.That(errors, Is.Empty, "the start of " + battle);
            sim = host.Host;
            play = BigBattleBench.HostData.Value.Play.Fresh();
            return host.World;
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
        public void BothSidesOfAWatchedBattleAreLedInAsOneLine()
        {
            World world = Started("sekigahara", -1, out ControlPlay play, out SimHost sim);
            Assert.That(CommandFns.StandingOrder(world, "red", "foot"), Is.EqualTo("free"));
            Run(world, play, sim, 12);
            Assert.That(CommandFns.StandingOrder(world, "red", "foot"), Is.EqualTo("advance").Or.EqualTo("charge"), "red's foot");
            Assert.That(CommandFns.StandingOrder(world, "blue", "foot"), Is.EqualTo("advance").Or.EqualTo("charge"), "blue's foot");
            // The order is the commander's own, given as the player's is: by him, numbered with the world's orders.
            Assert.That(world.GroupCommands["red"].Foot.By, Is.EqualTo(world.Commanders["red"]));
            Assert.That(world.OrderCount, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void TheSideAPlayerLeadsHearsHimAlone()
        {
            World world = Started("sekigahara", 0, out ControlPlay play, out SimHost sim);
            // (The keys' stick as the page's command has it while nothing is pressed: sim.js stepSim reads it of a man played.)
            sim.Command.Stick = new SimStick { Keys = new List<string>(), Ahead = new double[] { 1, 0 }, Right = new double[] { 0, 1 }, Running = false, Throttle = 0 };
            // (The man played is the command's; the step marks him `player` on its first tick.)
            Assert.That(sim.Command.Player, Is.Not.Null, "a man is played");
            string mine = world.Fighters[sim.Command.Player.Value].Corner;
            string theirs = mine == "red" ? "blue" : "red";
            Run(world, play, sim, 12);
            Assert.That(CommandFns.StandingOrder(world, mine, "foot"), Is.EqualTo("free"), "the player's side, given no order by him");
            Assert.That(CommandFns.StandingOrder(world, mine, "shot"), Is.EqualTo("free"), "the player's shot");
            Assert.That(CommandFns.StandingOrder(world, theirs, "foot"), Is.Not.EqualTo("free"), "the side against him");
        }

        [Test]
        public void ASideDrawnUpByItsLevelKeepsItsPlan()
        {
            // Cerignola: Gonzalo's men stand behind the ditch by their drill; the French, a band with no ranks of their own, are led in.
            World world = Started("cerignola", -1, out ControlPlay play, out SimHost sim);
            Run(world, play, sim, 12);
            Assert.That(CommandFns.StandingOrder(world, "blue"), Is.EqualTo("free"));
            Assert.That(CommandFns.StandingOrder(world, "blue", "foot"), Is.EqualTo("free"));
            // (Led in: in order at first, then, the guns before them and the run short, at the charge.)
            Assert.That(CommandFns.StandingOrder(world, "red", "foot"), Is.EqualTo("advance").Or.EqualTo("charge"));
            Assert.That(world.FieldGenerals["red"].Bold, Is.EqualTo(0.8), "Nemours");
        }

        [Test]
        public void TheHorseItsLevelPutOnAWingIsLeftToTheLevel()
        {
            // Agincourt: the French horse go first, by the level's own time. The wing lets them go within seconds; they are still not the general's to rein in.
            World world = Started("agincourt", -1, out ControlPlay play, out SimHost sim);
            Run(world, play, sim, 30);
            Assert.That(world.FieldGenerals["red"].LevelHorse, Is.True, "he knows them for the level's");
            Assert.That(CommandFns.StandingOrder(world, "red", "horse"), Is.EqualTo("free"), "no order to the horse");
            Assert.That(CommandFns.StandingOrder(world, "red", "foot"), Is.Not.EqualTo("free"), "the foot are led");
        }

        [Test]
        public void WithItsCommanderFallenASideHasNoMoreOrders()
        {
            World world = Started("sekigahara", -1, out ControlPlay play, out SimHost sim);
            Run(world, play, sim, 4);
            Assert.That(CommandFns.StandingOrder(world, "blue", "foot"), Is.EqualTo("advance"), "his plan is given");
            // He breaks: fallen from command as the player's general is (battlegeneral.js keepCommanders), and nobody takes over a side nobody plays.
            Fighter general = world.Fighters[(int)world.Commanders["blue"].Value];
            general.Panicked = true;
            Run(world, play, sim, 0.1);
            Assert.That(world.Commanders["blue"], Is.Null, "demoted");
            double last = world.FieldGenerals["blue"].OrderedAt;
            // Take every order of his back, as if they had lapsed: nobody gives the side another.
            world.GroupCommands["blue"].Foot = null;
            world.GroupCommands["blue"].Shot = null;
            Run(world, play, sim, 6);
            Assert.That(world.FieldGenerals["blue"].OrderedAt, Is.EqualTo(last), "no order after his fall");
            Assert.That(CommandFns.StandingOrder(world, "blue", "foot"), Is.EqualTo("free"));
            Assert.That(CommandFns.StandingOrder(world, "blue", "shot"), Is.EqualTo("free"));
            // The other side's general goes on commanding.
            Assert.That(world.Commanders["red"], Is.Not.Null);
        }

        [Test]
        public void ARiderHeldByAnOrderThatStandsNoMoreIsLetGo()
        {
            // A side with no wing of its level's own, its horse reined in by an order; the order gone (its giver fallen), the riders are their own again.
            World world = Started("sekigahara", -1, out ControlPlay play, out SimHost sim);
            world.NoFieldGenerals = true;
            world.Wings = null;
            foreach (Fighter man in world.Fighters) if (man.Wing != null) man.Wing = null;
            Fighter general = world.Fighters[(int)world.Commanders["red"].Value];
            Assert.That(CommandFns.GiveOrder(play.Ai, world, general, "hold", null, "horse"), Is.Not.Null);
            int held = 0;
            foreach (Fighter man in world.Fighters) if (man.Corner == "red" && man.Wing != null && man.Wing.Held) held++;
            Assert.That(held, Is.GreaterThan(0), "reined in");
            world.GroupCommands["red"].Horse = null;
            Run(world, play, sim, 2);
            foreach (Fighter man in world.Fighters) if (man.Corner == "red" && man.Wing != null) Assert.That(man.Wing.Held, Is.False, "let go");
        }

        [Test]
        public void SwitchedOffNobodyIsGivenAnOrder()
        {
            World world = Started("sekigahara", -1, out ControlPlay play, out SimHost sim);
            world.NoFieldGenerals = true;
            Run(world, play, sim, 12);
            Assert.That(world.OrderCount ?? 0, Is.EqualTo(0));
        }
    }
}
