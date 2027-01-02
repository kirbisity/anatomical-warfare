// duel-guard (the port's own): a guard held up that has stopped a man's blow is gone at with the shove, by who can.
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
    public class DuelGuardTests
    {
        /// <summary>Red played, only holding his guard up, against the computer: the shoves blue made at him, and blue's blows stopped on that guard before the first of them.</summary>
        private static (int shoves, int stoppedFirst) HeldAgainst(string scene, int seed, double seconds)
        {
            World world = BodyDumpBench.Started(scene, seed, out ControlPlay play, out SimHost sim);
            sim.Command.Player = 0;
            // (A man played has his stick, sim.js: here it is at rest; and his lock on the other man.)
            sim.Command.Autopilot = false;
            sim.Command.Stick = new Hacs.Game.SimStick { Ahead = new double[] { 1, 0 }, Right = new double[] { 0, 1 }, Throttle = 0 };
            sim.Orders.Orders.Lock = (int)world.Fighters[1].Id;
            sim.Orders.Orders.Guard = true;
            Fighter me = world.Fighters[0], him = world.Fighters[1];
            int shoves = 0, stopped = 0, stoppedFirst = 0, events = 0;
            Punch last = null;
            for (int i = 0; i < (int)Math.Round(seconds * 60) && me.State == "up" && him.State == "up"; i++)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                for (; events < world.Events.Count; events++)
                {
                    SimEvent e = world.Events[events];
                    if (e.Attacker == him.Id && (e.Kind == "parry" || e.Kind == "deflect") && e.Fighter == me.Id) stopped++;
                }
                if (him.Punch != null && him.Punch != last && him.Punch.Spec.Push == true)
                {
                    if (shoves == 0) stoppedFirst = stopped;
                    shoves++;
                }
                last = him.Punch;
            }
            return (shoves, stoppedFirst);
        }

        [Test]
        public void AGuardHeldThatHasStoppedHisBlowIsShovedByAManOfLikeReach()
        {
            int shoves = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                (int made, int stoppedFirst) = HeldAgainst("ronin:ronin", seed, 30);
                if (made > 0) Assert.That(stoppedFirst, Is.GreaterThan(0), "seed " + seed + ": he shoves only a guard that has stopped a blow of his");
                shoves += made;
            }
            Assert.That(shoves, Is.GreaterThan(0), "sword against sword, the guard only held: the shove comes");
        }

        [Test]
        public void TheManWithMuchTheLongerWeaponKeepsHisLengthAndDoesNotShove()
        {
            int shoves = 0;
            for (int seed = 1; seed <= 4; seed++) shoves += HeldAgainst("ronin:ashigaruSpear", seed, 30).shoves;
            Assert.That(shoves, Is.EqualTo(0), "a spearman does not come inside his point to shove");
        }
    }
}
