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
    /// A joint's limit is a stop, never a spring (Solver.CorrectJoint): it takes away the speed its parts close into it at and gives none. A man
    /// alone on Agincourt's mud stoops for a weapon dropped by him, turning as he does, his thighs twisted past his hips' range with his knees on the ground; held there,
    /// each substep's correction used to be added to his hips' speed, till they left the ground at 8 m/s, his legs flew out and he fell
    /// "overreached" with nobody near him.
    /// </summary>
    public class JointLimitsStopTests
    {
        [Test]
        public void AManAloneLowOnHisLegsIsNotThrownByHisOwnJoints()
        {
            World world = BodyDumpBench.Started("agincourt", 1, out ControlPlay play, out SimHost sim);
            Fighter man = world.Fighters.First(f => f.Id == 65);
            Assert.That(man.Mount, Is.Null, "a man on foot");
            Fighter foe = world.Fighters.Where(f => f.Mount == null && f.Corner != man.Corner).OrderBy(f => Math.Abs(f.X[P.Pelvis * 3] - man.X[P.Pelvis * 3])).First();
            foreach (Fighter other in world.Fighters) if (other != man && other != foe) other.State = FighterStates.Out;
            double lowest = double.PositiveInfinity;
            while (world.Time < 4)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                Assert.That(man.State, Is.EqualTo(FighterStates.Up), "on his feet at " + world.Time.ToString("0.00") + " s");
                lowest = Math.Min(lowest, man.X[P.Pelvis * 3 + 1] - (man.Lift ?? 0));
            }
            // (The case is only a case while he does go low: if the pose no longer takes him there, find another man who is held past a range.)
            Assert.That(lowest, Is.LessThan(0.6 * (man.Body.Lengths.Thigh + man.Body.Lengths.Shank)), "he went low on his legs");
        }
    }
}
