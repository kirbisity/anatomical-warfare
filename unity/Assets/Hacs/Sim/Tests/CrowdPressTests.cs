using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/crowdpress.test.js, the cases that call press.js on bare men (the first four): the same cases, assertions and tolerances.
    /// Deferred (they need physics.js createWorld/advance/placeOnFloor, ai.js swingFouled, terrain via a world): `a run down a slope goes faster than on the flat, and up it slower`,
    /// `a swing has no room with a man at his side...`. test/press.test.js (ai.js AI.press: the pressing fight) and test/pressedground.test.js (env/press.js) are about other
    /// modules, and test/presssend.test.js about the crowd's sending: none tests physics/press.js.
    /// </summary>
    public class CrowdPressTests
    {
        private static readonly Tables Loaded = Tables.Load(name => SimFiles.Read("Data", name));
        private static Config Cfg => Loaded.Config;

        /// <summary>A bare man for the press: his mass, standing.</summary>
        private static FakeMan Man(int id, double kg = 80) => new FakeMan { Id = id, State = "up", Body = new FakeBody { MassKg = kg }, Knock = new double[] { 0, 0, 0 }, RootVelocity = new double[] { 0, 0 } };

        private sealed class FileResult
        {
            public List<FakeMan> Men;
            public double Most;
        }

        /// <summary>
        /// A file of men along +x, each touching the next, the first `pushers` (from the back) driving on toward +x; the press run for `seconds` with the knock
        /// decaying as checkBalance lets it. Returns the men (the front man last).
        /// </summary>
        private static FileResult File(int count, int pushers, double seconds = 1)
        {
            var men = new List<FakeMan>();
            for (int index = 0; index < count; index++) men.Add(Man(index));
            var world = new FakeWorld { Fighters = men };
            double dt = 1.0 / 60;
            double decay = JsMath.Exp(-Cfg.World.Balance.AbsorbPerSecond * dt);
            double most = 0;
            for (double t = 0; t < seconds; t += dt)
            {
                // (pushApart's normal is from the second to the first: the man behind to the man before is -x.)
                for (int index = 0; index + 1 < count; index += 1) Press.RecordContact(world, men[index + 1], men[index], new double[] { 1, 0, 0 }, 0.02);
                for (int index = 0; index < men.Count; index++) Press.SetDrive(Cfg, men[index], index < pushers ? new double[] { 1, 0 } : new double[] { 0, 0 }, 1);
                Press.SolvePress(Cfg, world, dt, one => 1);
                for (int k = 0; k < men.Count; k++)
                {
                    double[] knock = men[k].Knock;
                    men[k].Knock = new[] { knock[0] * decay, knock[1] * decay, knock[2] * decay };
                }
                double[] front = men[men.Count - 1].Knock;
                most = Js.Max(most, JsMath.Hypot(front[0], front[1], front[2]));
            }
            return new FileResult { Men = men, Most = most };
        }

        [Test]
        public void OneManPushingAManStandingIsHeldByHisFeetFourRanksBehindCarryTheFrontManOffHisFeet()
        {
            double limit = Cfg.World.Balance.Speed;
            FileResult one = File(2, 1);
            Assert.That(one.Most < 0.2 * limit, Is.True, "one pusher: knock " + Js.ToFixed(one.Most, 2));
            FileResult four = File(5, 4);
            Assert.That(four.Most > limit, Is.True, "four ranks: knock " + Js.ToFixed(four.Most, 2) + " past " + limit);
            // The more ranks behind, the more bears on the front man.
            var loads = new List<double>();
            foreach (int count in new[] { 2, 3, 4, 5 }) loads.Add(File(count, count - 1).Men[count - 1].Press.Load);
            for (int index = 1; index < loads.Count; index += 1) Assert.That(loads[index] > loads[index - 1], Is.True, "loads " + string.Join(",", loads));
        }

        [Test]
        public void AManPinnedBetweenTheRanksPushingBehindHimAndAManBeforeHimIsSqueezedNotKnocked()
        {
            List<FakeMan> men = File(4, 2).Men;
            FakeMan pinned = men[2];
            Assert.That(pinned.Press.Load > 0.5, Is.True, "load " + Js.ToFixed(pinned.Press.Load, 2));
            Assert.That(pinned.Press.Knock, Is.EqualTo(0));
            Assert.That(pinned.Press.Count, Is.EqualTo(2));
        }

        [Test]
        public void AManBorneOnFromBehindCannotStepBackIntoHimAStepForwardOrBackFromAManIdleBehindHimGoes()
        {
            List<FakeMan> men = File(3, 1).Men;
            FakeMan middle = men[1];
            var facing = new double[] { 1, 0, 0 };
            var back = new double[] { -1, 0 };
            Press.BlockStep(middle, back, facing);
            Assert.That(Math.Abs(back[0]) < 1e-9, Is.True, "step back " + back[0]);
            var on = new double[] { 1, 0 };
            Press.BlockStep(middle, on, facing);
            Assert.That(on[0], Is.EqualTo(1));
            // Nobody pushing: the man behind is shouldered aside.
            FakeMan idle = File(3, 0).Men[1];
            var free = new double[] { -1, 0 };
            Press.BlockStep(idle, free, facing);
            Assert.That(free[0], Is.EqualTo(-1));
        }

        [Test]
        public void OnASlopeAPushDownItIsHeldTheLessOneUpItTheMoreOnTheFlatAsEver()
        {
            FakeMan flat = Man(0);
            Assert.That(Press.SlopeHold(Cfg, flat, 1, 0), Is.EqualTo(1));
            // A 20% slope falling toward +x.
            FakeMan hill = Man(1);
            hill.GroundSlope = new double[] { -0.2, 0 };
            double down = Press.SlopeHold(Cfg, hill, 1, 0);
            double up = Press.SlopeHold(Cfg, hill, -1, 0);
            Assert.That(down < 0.8 && down > 0.6, Is.True, "down " + Js.ToFixed(down, 2));
            Assert.That(up > 1.2 && up < 1.35, Is.True, "up " + Js.ToFixed(up, 2));
            // Men standing on a hill each hold their own weight's pull; pushing down it, the slope's pull goes on with the push.
            Func<double, double> front = fall =>
            {
                var men = new List<FakeMan>();
                for (int index = 0; index < 3; index++)
                {
                    FakeMan m = Man(index);
                    m.GroundSlope = new double[] { -fall, 0 };
                    men.Add(m);
                }
                var world = new FakeWorld { Fighters = men };
                for (int step = 0; step < 4; step += 1)
                {
                    for (int index = 0; index + 1 < men.Count; index += 1) Press.RecordContact(world, men[index + 1], men[index], new double[] { 1, 0, 0 }, 0.02);
                    for (int index = 0; index < men.Count; index++) Press.SetDrive(Cfg, men[index], index < 2 ? new double[] { 1, 0 } : new double[] { 0, 0 }, 1);
                    Press.SolvePress(Cfg, world, 1.0 / 60, one => 1);
                }
                return men[2].Press.Load;
            };
            Assert.That(front(0.2) > front(0) * 1.2, Is.True, "on the hill " + Js.ToFixed(front(0.2), 2) + ", flat " + Js.ToFixed(front(0), 2));
        }
    }
}
