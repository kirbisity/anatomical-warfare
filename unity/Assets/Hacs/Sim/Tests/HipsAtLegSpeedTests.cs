using System;
using System.Linq;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The height a man's hips are asked to hold moves no faster than his legs can bend or straighten (IntentFns.HipsAtLegSpeed), whatever asks:
    /// and the lean of his trunk over
    /// them goes with it; here a man alone stooping for a weapon dropped by him, which asked for 0.6 m and 0.6 rad in one step and gave them back in one.
    /// </summary>
    public class HipsAtLegSpeedTests
    {
        [Test]
        public void TheHeightAskedOfHisHipsMovesAtHisLegsSpeed()
        {
            World world = BodyDumpBench.Started("agincourt", 1, out ControlPlay play, out SimHost sim);
            Fighter man = world.Fighters.First(f => f.Id == 65);
            Fighter foe = world.Fighters.Where(f => f.Mount == null && f.Corner != man.Corner).OrderBy(f => Math.Abs(f.X[P.Pelvis * 3] - man.X[P.Pelvis * 3])).First();
            foreach (Fighter other in world.Fighters) if (other != man && other != foe) other.State = FighterStates.Out;
            double legs = Jump.LegsSpeed(world.Tables.Config, man);
            double was = double.NaN, leant = double.NaN, fastest = 0, turned = 0, time = world.Time;
            bool stooped = false;
            while (world.Time < 4)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                stooped |= man.Pickup != null;
                double[] hips = man.Desired?[P.Pelvis], neck = man.Desired?[P.Neck];
                if (hips == null || neck == null) continue;
                double asked = hips[1], lean = Math.Atan2(neck[0] - hips[0], neck[1] - hips[1]);
                // (Far off he is posed on a beat of several steps: what is asked moves once for all of them, so it is timed from its last move.)
                if (asked == was && lean == leant) continue;
                if (!double.IsNaN(was))
                {
                    fastest = Math.Max(fastest, Math.Abs(asked - was) / (world.Time - time));
                    turned = Math.Max(turned, Math.Abs(lean - leant) / (world.Time - time));
                }
                was = asked;
                leant = lean;
                time = world.Time;
            }
            Assert.That(stooped, "he stooped for a weapon: the case");
            Assert.That(legs, Is.InRange(1.5, 4.5), "his legs' speed, m/s");
            Assert.That(turned * man.Body.Lengths.Trunk, Is.LessThanOrEqualTo(legs * 1.05), "the fastest the top of his trunk was asked to move about his hips, m/s");
            // (A twentieth over: the height asked is one term of the pose's hips; its small moves of its own ride on it, 0.05 m/s here.)
            Assert.That(fastest, Is.LessThanOrEqualTo(legs * 1.05), "the fastest his hips' height was asked to move, m/s, against his legs' " + legs.ToString("0.00"));
        }
    }
}
