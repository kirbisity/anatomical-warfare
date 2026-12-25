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
            Run(world, play, sim, FieldGeneralFns.LookEvery + 0.5);
            Assert.That(CommandFns.StandingOrder(world, "red", "foot"), Is.EqualTo("advance"), "red's foot");
            Assert.That(CommandFns.StandingOrder(world, "blue", "foot"), Is.EqualTo("advance"), "blue's foot");
            // The order is the commander's own, given as the player's is: by him, numbered with the world's orders.
            Assert.That(world.GroupCommands["red"].Foot.By, Is.EqualTo(world.Commanders["red"]));
            Assert.That(world.OrderCount, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void TheSideAPlayerLeadsHearsHimAlone()
        {
            World probe = Started("sekigahara", -1, out _, out _);
            int general = (int)probe.Commanders["red"].Value;
            World world = Started("sekigahara", general, out ControlPlay play, out SimHost sim);
            Run(world, play, sim, 8);
            Assert.That(CommandFns.StandingOrder(world, "red", "foot"), Is.EqualTo("free"), "the player's side, given no order by him");
            Assert.That(CommandFns.StandingOrder(world, "blue", "foot"), Is.Not.EqualTo("free"), "the side against him");
        }

        [Test]
        public void ASideDrawnUpByItsLevelKeepsItsPlan()
        {
            // Cerignola: Gonzalo's men stand behind the ditch by their drill; the French, a band with no ranks of their own, are led in.
            World world = Started("cerignola", -1, out ControlPlay play, out SimHost sim);
            Run(world, play, sim, 8);
            Assert.That(CommandFns.StandingOrder(world, "blue"), Is.EqualTo("free"));
            Assert.That(CommandFns.StandingOrder(world, "blue", "foot"), Is.EqualTo("free"));
            Assert.That(CommandFns.StandingOrder(world, "red", "foot"), Is.EqualTo("advance"));
        }

        [Test]
        public void WithItsCommanderFallenASideHasNoMoreOrders()
        {
            World world = Started("sekigahara", -1, out ControlPlay play, out SimHost sim);
            world.Commanders["blue"] = null;
            Run(world, play, sim, 8);
            Assert.That(CommandFns.StandingOrder(world, "blue", "foot"), Is.EqualTo("free"));
        }

        [Test]
        public void SwitchedOffNobodyIsGivenAnOrder()
        {
            World world = Started("sekigahara", -1, out ControlPlay play, out SimHost sim);
            world.NoFieldGenerals = true;
            Run(world, play, sim, 8);
            Assert.That(world.OrderCount ?? 0, Is.EqualTo(0));
        }
    }
}
