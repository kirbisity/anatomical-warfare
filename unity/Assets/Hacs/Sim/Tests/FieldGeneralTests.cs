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

        /// <summary>
        /// Agincourt a few seconds in, the French cut down by hand to their commander and `keep` more men on foot (the rest off the field), and the English archers' quivers
        /// emptied. `stand`: the French left are told to stand where they are, and their own general gives nothing more.
        /// </summary>
        private static World AgincourtWithARemnant(int keep, bool stand, out ControlPlay play, out SimHost sim, int archers = int.MaxValue)
        {
            World world = Started("agincourt", -1, out play, out sim);
            Run(world, play, sim, 3);
            Fighter french = world.Fighters[(int)world.Commanders["red"].Value];
            Fighter english = world.Fighters[(int)world.Commanders["blue"].Value];
            int kept = 0, bows = 0;
            foreach (Fighter man in world.Fighters)
            {
                // (The English, where `archers` says so: their commander and that many archers, no more. Fewer than three to one in strength, the battle is not called of itself.)
                if (man.Corner == "blue" && !ReferenceEquals(man, english))
                {
                    bool archer = man.Weapon != null && man.Weapon.Spec.Ranged == true;
                    if (archer) { man.Weapon.Spent = true; man.Arrows = 0; }
                    if (archers != int.MaxValue && (!archer || bows++ >= archers)) AiFns.LeaveField(world, man, "taken off for the test");
                }
                if (man.Corner != "red" || ReferenceEquals(man, french)) continue;
                if (man.Mount == null && kept < keep) kept++;
                else AiFns.LeaveField(world, man, "taken off for the test");
            }
            if (stand)
            {
                world.FieldGenerals["red"].Men = 0;
                Assert.That(CommandFns.GiveOrder(play.Ai, world, french, "hold"), Is.Not.Null, "the remnant told to stand");
            }
            return world;
        }

        [Test]
        public void TheFieldWonHeTakesHisLineForwardOnTheRemnant()
        {
            // The French down to five who stand and do not come; the English mostly archers with no arrow left. Henry's line, drawn up by its level, stood there for ever.
            World world = AgincourtWithARemnant(4, true, out ControlPlay play, out SimHost sim, 11);
            Assert.That(CommandFns.StandingOrder(world, "blue"), Is.EqualTo("free"), "the level's plan till then");
            var was = new Dictionary<double, double>();
            foreach (Fighter man in world.Fighters) if (man.Corner == "blue" && man.Weapon != null && man.Weapon.Spec.Ranged == true) was[man.Id] = man.X[Hacs.Sim.P.Pelvis * 3];
            Assert.That(was.Count, Is.GreaterThan(0), "archers");
            Run(world, play, sim, 10);
            Assert.That(CommandFns.StandingOrder(world, "blue"), Is.EqualTo("free"), "not at his first sight of it");
            // (At his second look 15 s on, a cautious man's third: within 35 s either.)
            Run(world, play, sim, 35);
            Assert.That(world.Verdict, Is.Null, "the battle still on");
            Assert.That(CommandFns.StandingOrder(world, "blue"), Is.EqualTo("advance").Or.EqualTo("charge"), "seen again, the remnant no nearer: forward");
            Assert.That(world.Commands["blue"].By, Is.EqualTo(world.Commanders["blue"]), "his own order, as the player's");
            Run(world, play, sim, 40);
            double furthest = 0;
            foreach (Fighter man in world.Fighters) if (was.TryGetValue(man.Id, out double x)) furthest = System.Math.Max(furthest, System.Math.Abs(man.X[Hacs.Sim.P.Pelvis * 3] - x));
            Assert.That(furthest, Is.GreaterThan(5), "an archer with an empty quiver walks up with the line");
        }

        [Test]
        public void WhileTheRemnantStillComesOnHeStands()
        {
            // The same five, but coming on under their own general's order: he stands to receive them, as his level has him.
            World world = AgincourtWithARemnant(4, false, out ControlPlay play, out SimHost sim, 11);
            Run(world, play, sim, 22);
            Assert.That(world.Verdict, Is.Null, "the battle still on");
            Assert.That(CommandFns.StandingOrder(world, "blue"), Is.EqualTo("free"));
            Assert.That(world.FieldGenerals["blue"].Pursues, Is.False);
        }

        [Test]
        public void WithASecondBodyOfTheEnemyUnhurtHeStands()
        {
            // More than a quarter of the French are still on the field, standing off: no remnant, and no order however long they stand.
            World counted = Started("agincourt", -1, out ControlPlay _, out SimHost _);
            int french = 0;
            foreach (Fighter man in counted.Fighters) if (man.Corner == "red" && man.Mount == null) french++;
            World world = AgincourtWithARemnant(4 + french / 3, true, out ControlPlay play, out SimHost sim);
            Run(world, play, sim, 40);
            Assert.That(world.Verdict, Is.Null, "the battle still on");
            Assert.That(CommandFns.StandingOrder(world, "blue"), Is.EqualTo("free"));
            Assert.That(world.FieldGenerals["blue"].Pursues, Is.False);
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
