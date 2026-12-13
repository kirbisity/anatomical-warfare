using System.Collections.Generic;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// K-ERA 4 (mac-faces.md): the face events in the EXPR block, HRPL v13: the side of the last head blow (his own left, right, or front) and how he
    /// is out (still in, knocked out, dead). Drawn only: nothing here is read back by the simulation.
    /// </summary>
    public class EraExprTests
    {
        private static LiveHostData Data => EraWorlds.HostData.Value;

        [Test]
        public void TheSideOfAHeadBlowIsHisOwnLeftRightOrFront()
        {
            World world = EraWorlds.Riders();
            Fighter man = world.Fighters[0];
            double[] ahead = Yaw.Rotate(new double[] { 1, 0, 0 }, man.Yaw);
            double[] left = Yaw.Rotate(new double[] { 0, 0, 1 }, man.Yaw);
            double[] Mix(double a, double l) => new[] { ahead[0] * a + left[0] * l, 0, ahead[2] * a + left[2] * l };
            Assert.That(HrplEra.HeadSide(man, null), Is.EqualTo(HrplEra.SideNone));
            Assert.That(HrplEra.HeadSide(man, Mix(1, 0)), Is.EqualTo(HrplEra.SideFront), "from where he looks");
            Assert.That(HrplEra.HeadSide(man, Mix(0, 1)), Is.EqualTo(HrplEra.SideLeft));
            Assert.That(HrplEra.HeadSide(man, Mix(0, -1)), Is.EqualTo(HrplEra.SideRight));
            Assert.That(HrplEra.HeadSide(man, Mix(-1, 0.4)), Is.EqualTo(HrplEra.SideLeft), "from behind, on his left");
            Assert.That(HrplEra.HeadSide(man, Mix(-1, -0.4)), Is.EqualTo(HrplEra.SideRight));
        }

        [Test]
        public void DeadIsToldFromKnockedOut()
        {
            Fighter man = EraWorlds.Riders().Fighters[0];
            Assert.That(HrplEra.OutKind(man), Is.EqualTo(HrplEra.OutNone));
            man.State = "down";
            Assert.That(HrplEra.OutKind(man), Is.EqualTo(HrplEra.OutNone), "down is not out");
            man.State = "out";
            Assert.That(HrplEra.OutKind(man), Is.EqualTo(HrplEra.OutKnockedOut));
            man.DiedAt = 1.5;
            Assert.That(HrplEra.OutKind(man), Is.EqualTo(HrplEra.OutDead));
        }

        private static byte[] FirstFrame(World world, int version)
        {
            var encoder = new LiveEncoder(Data.T, world, new HrplSpec { Title = "era", Key = "era", Stride = 1 }, Data.Faces, version, Data.Era);
            encoder.WriteHeader(new HrplWriter(1 << 16), 0);
            var frame = new HrplWriter(1 << 16);
            encoder.WriteFrame(0, frame, true);
            return frame.Done();
        }

        [Test]
        public void TheLastBlowToTheHeadIsReadFromTheEventsAndWrittenInTheExprBlock()
        {
            World world = EraWorlds.Riders();
            Fighter last = world.Fighters[world.Fighters.Count - 1];
            double[] left = Yaw.Rotate(new double[] { 0, 0, 1 }, last.Yaw);
            world.Events.Add(new SimEvent { Time = 0, Kind = "landed", Attacker = 0, Defender = last.Id, Target = JsValue.Of("head"), Normal = new[] { left[0], 0, left[2] }, Effects = new List<string>() });
            // (a blow to his trunk is not a blow to the head, and a later one on it must not take the head's place)
            world.Events.Add(new SimEvent { Time = 0, Kind = "landed", Attacker = 0, Defender = last.Id, Target = JsValue.Of("trunk"), Normal = new[] { -left[0], 0, -left[2] }, Effects = new List<string>() });
            byte[] bytes = FirstFrame(world, 13);
            Assert.That(bytes[bytes.Length - 2], Is.EqualTo(HrplEra.SideLeft), "the last man's EXPR block ends with the side of his last head blow");
            Assert.That(bytes[bytes.Length - 1], Is.EqualTo(HrplEra.OutNone));
        }

        [Test]
        public void Version13AddsTwoBytesToEachExprRecord()
        {
            int v12 = FirstFrame(EraWorlds.Riders(), 12).Length;
            int v13 = FirstFrame(EraWorlds.Riders(), 13).Length;
            Assert.That(v13, Is.GreaterThan(v12));
            Assert.That((v13 - v12) % HrplEra.ExprExtra, Is.EqualTo(0), "two bytes more for each man drawn in full");
        }
    }
}
