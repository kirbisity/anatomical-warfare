using System;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source's direct tests of joints.js and of vec/yaw that need nothing past this slice (C6a), ported as they are.
    /// Ported: test/armrange.test.js:48 'a shoulder range: extension behind the trunk hanging, less out at the side, little overhead'.
    /// Deferred (they run createWorld/advance/thinkAll, C7+): armrange.test.js:61 the four polearm duels; chargefeel, crash, cutguard, gaps,
    /// horsepeoples, lod, lodge, mesh, motion, mounted, ridereach, sim, zweihander, which use vec/yawRotate only as helpers on a running world.
    /// </summary>
    public class BodyTypesPortedTests
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static double Deg(double rad) => rad * 180 / Math.PI;

        [Test]
        public void AShoulderRangeExtensionBehindTheTrunkHangingLessOutAtTheSideLittleOverhead()
        {
            // shoulderRangeOf(PRESETS.veteran): the source hands it a preset's inputs, which have no `inputs` key, so WORLD's range; the C# takes a
            // body, and a body without inputs is that case.
            CfgWorldJointShoulder range = Joints.ShoulderRangeOf(T, new BodyModel());
            Assert.That(Deg(Joints.ShoulderBehindLimit(range, -Math.PI / 2)), Is.InRange(50.0, 60.0));
            Assert.That(Deg(Joints.ShoulderBehindLimit(range, 0)), Is.InRange(30.0, 45.0));
            Assert.That(Joints.ShoulderBehindLimit(range, Math.PI / 2), Is.LessThan(Joints.ShoulderBehindLimit(range, 0)));
            // A build may bring its own shoulders.
            BodyBuild build = BodyBuild.Read(Data.Parse("{\"version\":1,\"build\":{\"shoulder\":{\"hanging\":0.5}}}", "own")["build"], new TableLinks());
            CfgWorldJointShoulder own = Joints.ShoulderRangeOf(T, new BodyModel { Inputs = new BodyInputsRecord { Build = build } });
            Assert.That(own.Hanging, Is.EqualTo(0.5));
            Assert.That(own.Level, Is.EqualTo(range.Level));
        }
    }
}
