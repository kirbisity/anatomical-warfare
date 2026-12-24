using System;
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
    /// A landing is the speed the mass behind a part carried into the ground (GroundContact.LandingSpeed): a hand slapped or pressed onto the floor by its
    /// own muscles, with the body behind it still, is no landing; the same hand with the trunk coming down on it is.
    /// </summary>
    public class LandingTests
    {
        [Test]
        public void AHandComesDownAsHardAsTheBodyBehindIt()
        {
            World world = BodyDumpBench.Started("mingDangpa:mingEliteInfantry", 1, out ControlPlay play, out SimHost sim);
            Fighter man = world.Fighters[0];
            double breaks = GroundContact.LandingBreakSpeed(world.Tables, man), bruises = world.Tables.Config.World.Impact.MinSpeed;
            foreach (int hand in new[] { P.LHand, P.RHand, P.LElbow, P.RElbow, P.LKnee, P.RKnee })
            {
                int root = hand == P.LHand || hand == P.LElbow ? P.LShoulder : hand == P.RHand || hand == P.RElbow ? P.RShoulder : hand == P.LKnee ? P.LHip : P.RHip;
                // His trunk still: the part alone, however fast its muscles drive it down, is its own kilogram or two.
                man.V[root * 3 + 1] = 0;
                Assert.That(GroundContact.LandingSpeed(man, hand, 4), Is.LessThan(bruises), "pressed or slapped down at 4 m/s, nothing behind it: no bruise");
                Assert.That(GroundContact.LandingSpeed(man, hand, 2 * breaks), Is.LessThan(breaks), "nor a break, at twice the speed that breaks an arm");
                // His trunk coming down with it: he lands on it.
                man.V[root * 3 + 1] = -4;
                Assert.That(GroundContact.LandingSpeed(man, hand, 4), Is.EqualTo(4).Within(1e-9), "fallen on at 4 m/s: 4 m/s");
                Assert.That(GroundContact.LandingSpeed(man, hand, 6), Is.GreaterThan(4).And.LessThan(4.5), "a hand flung ahead of the fall adds its own little");
                // (Never more than the part's own speed into the floor.)
                Assert.That(GroundContact.LandingSpeed(man, hand, 1), Is.EqualTo(1).Within(1e-9));
            }
            // The trunk's own parts and the head land as they come.
            man.V[P.Neck * 3 + 1] = 0;
            foreach (int part in new[] { P.Pelvis, P.Neck, P.LShoulder, P.RHip, P.Head, P.LFoot }) Assert.That(GroundContact.LandingSpeed(man, part, 5), Is.EqualTo(5));
        }
    }
}
