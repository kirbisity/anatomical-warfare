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
        /// from the first moment. Blue's feints, his blows turned aside (deflects) before the first of them, and the feints that went on past their wind-up as blows.
        /// </summary>
        private static (int feints, int turnedFirst, int feintsLanded) Guarding(string scene, int seed, double seconds, bool timed, System.Text.StringBuilder told = null)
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
            bool was = false, wasFeint = false;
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
                // (What became of a feint that was not given up, for the failure's text: the stroke, where its clock stood, its wind-up.)
                if (feint != null && him.AiFeint == null && ReferenceEquals(him.Punch, feint) && !feint.Landed && wasFeint)
                    told?.Append(" [seed " + seed + " t " + world.Time.ToString("0.00") + " forgotten: " + feint.TypeValue + " T " + feint.T.ToString("0.000") + " windup " + (feint.Spec.Windup ?? 0).ToString("0.000") + " last " + him.AiFeintT.ToString("0.000") + "]");
                // (A stroke's `landed` is also set where blade meets blade, physics.js clashWeapons: a feint that met the guard raised at it in
                // its wind-up is stopped there, which is the feint doing its work, and no blow. A feint gone on is one past its wind-up unstopped.)
                // (Stopped is also set where a stroke lands on a man: so past its wind-up it is a feint gone on whether stopped by then or not; one stopped
                // within its wind-up is done and looked at no more.)
                if (feint != null && ReferenceEquals(him.Punch, feint) && feint.Stopped == true && feint.T <= (feint.Spec.Windup ?? 0) + 2.0 / 60) feint = null;
                if (feint != null && ReferenceEquals(him.Punch, feint) && feint.T > (feint.Spec.Windup ?? 0) + 2.0 / 60)
                {
                    told?.Append(" [seed " + seed + " t " + world.Time.ToString("0.00") + " went on: " + feint.TypeValue + " path " + feint.Spec.Path + " T " + feint.T.ToString("0.000") + " windup " + (feint.Spec.Windup ?? 0).ToString("0.000") + " landed " + feint.Landed + " still his feint " + (him.AiFeint != null) + "]");
                    landed++;
                    feint = null;
                }
                wasFeint = him.AiFeint != null;
                if (him.Punch != feint) feint = null;
                was = him.AiFeint != null;
            }
            return (feints, turnedFirst, landed);
        }

        [Test]
        public void AManTurnedAsideByATimedGuardFeintsAndTheFeintIsGivenUp()
        {
            int feints = 0, landed = 0;
            var told = new System.Text.StringBuilder();
            for (int seed = 1; seed <= 4; seed++)
            {
                (int made, int turnedFirst, int feintsLanded) = Guarding("ronin:ronin", seed, 40, timed: true, told);
                if (made > 0) Assert.That(turnedFirst, Is.GreaterThan(0), "seed " + seed + ": he feints only after a blow of his was turned aside");
                feints += made;
                landed += feintsLanded;
            }
            Assert.That(feints, Is.GreaterThan(0), "every blow met with a timed guard: the feint comes");
            Assert.That(landed, Is.EqualTo(0), "a feint is given up before it is a blow; of " + feints + " feints:" + told);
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
