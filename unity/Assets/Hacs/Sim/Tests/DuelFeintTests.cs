// duel-feint (the port's own): a man whose blow was turned aside by a guard timed to it feints the next one.
using System;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class DuelFeintTests
    {
        /// <summary>
        /// Red played against the computer, guarding only: `timed`, the guard pressed as each blow of blue's begins and let go when it is over; else held
        /// from the first moment. Blue's feints, his blows turned aside (deflects) before the first of them, and the feints that went on to land.
        /// </summary>
        private static (int feints, int turnedFirst, int feintsLanded) Guarding(string scene, int seed, double seconds, bool timed)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            sim.Command.Player = 0;
            // (A man played has his stick, sim.js: here it is at rest; and his lock on the other man.)
            sim.Command.Autopilot = false;
            sim.Command.Stick = new Hacs.Game.SimStick { Ahead = new double[] { 1, 0 }, Right = new double[] { 0, 1 }, Throttle = 0 };
            sim.Orders.Orders.Lock = (int)world.Fighters[1].Id;
            ControlOrders orders = sim.Orders.Orders;
            Fighter me = world.Fighters[0], him = world.Fighters[1];
            int feints = 0, turned = 0, turnedFirst = 0, landed = 0, events = 0;
            bool was = false;
            Punch feint = null;
            for (int i = 0; i < (int)Math.Round(seconds * 60) && me.State == "up" && him.State == "up"; i++)
            {
                orders.Guard = !timed || him.Punch != null;
                SimStep.StepSim(play, world, sim.Command, orders, null, sim.Hooks);
                for (; events < world.Events.Count; events++)
                {
                    SimEvent e = world.Events[events];
                    if (e.Attacker == him.Id && e.Kind == "deflect" && e.Fighter == me.Id) turned++;
                }
                if (him.AiFeint != null && !was)
                {
                    if (feints == 0) turnedFirst = turned;
                    feints++;
                    feint = him.Punch;
                }
                if (feint != null && feint.Landed) { landed++; feint = null; }
                if (him.Punch != feint) feint = null;
                was = him.AiFeint != null;
            }
            return (feints, turnedFirst, landed);
        }

        [Test]
        public void AManTurnedAsideByATimedGuardFeintsAndTheFeintIsGivenUp()
        {
            int feints = 0, landed = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                (int made, int turnedFirst, int feintsLanded) = Guarding("ronin:ronin", seed, 40, timed: true);
                if (made > 0) Assert.That(turnedFirst, Is.GreaterThan(0), "seed " + seed + ": he feints only after a blow of his was turned aside");
                feints += made;
                landed += feintsLanded;
            }
            Assert.That(feints, Is.GreaterThan(0), "every blow met with a timed guard: the feint comes");
            Assert.That(landed, Is.EqualTo(0), "a feint is given up before it is a blow");
        }

        [Test]
        public void AGuardOnlyHeldDrawsNoFeint()
        {
            int feints = 0;
            for (int seed = 1; seed <= 4; seed++) feints += Guarding("ronin:ronin", seed, 30, timed: false).feints;
            Assert.That(feints, Is.EqualTo(0), "nothing was turned aside by a timed guard: he has no cause to feint");
        }
    }
}
