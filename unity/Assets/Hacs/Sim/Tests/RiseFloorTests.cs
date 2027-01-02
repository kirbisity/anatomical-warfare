using System;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A man getting up is held by his own floor and by nothing else (Physics/Rising.cs Fallen). Cerignola, 2026-12-25: a pikeman of Gonzalo's rear rank,
    /// getting up on the bank and moved meanwhile to over the ditch, hung there for a second and a half at the bank's height, his feet 1.4 m over the
    /// ditch's floor: the points his muscles drove him to were where he had lain, in the world, whatever was under him now.
    /// </summary>
    public class RiseFloorTests
    {
        [Test]
        public void ThePointsOfAGettingUpGoDownWithHisFloor_NoneStaysHigherOverItThanItWas()
        {
            World world = BodyDumpBench.Started("mingDangpa:mingEliteInfantry", 1, out ControlPlay play, out SimHost sim);
            Fighter man = world.Fighters[0];
            Rising.BeginRise(world, man);
            Assert.That(man.Rise, Is.Not.Null, "he is getting up");
            double floor = man.Lift ?? 0;
            var before = new double[P.Count];
            for (int i = 0; i < P.Count; i++) before[i] = Rising.RiseTarget(world.Tables, man, i).Target[1] - floor;
            // His floor a ditch's depth lower (moved to over it), and half as much higher (moved up a bank).
            foreach (double moved in new[] { -1.5, 0.6 })
            {
                man.Lift = floor + moved;
                for (int i = 0; i < P.Count; i++)
                {
                    double over = Rising.RiseTarget(world.Tables, man, i).Target[1] - (floor + moved);
                    Assert.That(over, Is.EqualTo(before[i]).Within(1e-9), "part " + i + " is driven to the same height over his floor as before it moved " + moved + " m");
                    var target = new double[3];
                    var velocity = new double[3];
                    Rising.RiseTargetInto(world.Tables, man, i, world.Engine.Physics, target, velocity);
                    Assert.That(target[1] - (floor + moved), Is.EqualTo(before[i]).Within(1e-9), "and the solver's own copy of it");
                }
            }
        }

        /// <summary>
        /// A dive and its roll go over the floor under the man now (Physics/DiveRoll.cs OverHisFloor). Cerignola, 12-25: a man dived on the bank's
        /// lip and rolled on through the air across the ditch at the bank's height.
        /// </summary>
        [Test]
        public void ADiveOverADitchFallsIntoIt_AndARollGoneOffAnEdgeIsLost()
        {
            const double dt = 1.0 / 60, ditch = 1.9;
            // In the air when the floor goes: he falls on, by gravity alone, until he is on the floor below.
            DiveRollModel model = Dived(out World world, out Fighter man);
            for (int i = 0; i < 600 && model.Phase != "air"; i++) { DiveRoll.OverHisFloor(model, man); DiveRoll.StepDiveRollModel(world.Tables, model, man, dt); }
            Assert.That(model.Phase, Is.EqualTo("air"), "he dives");
            double floor = (man.Lift ?? 0) - ditch;
            man.Lift = floor;
            double was = model.Centre[1], speed = model.V[1];
            int steps = 0;
            while (model.Phase == "air" && steps < 600)
            {
                Assert.That(DiveRoll.OverHisFloor(model, man), Is.False, "a dive is not lost for the floor falling away: he is in the air already");
                DiveRoll.StepDiveRollModel(world.Tables, model, man, dt);
                steps += 1;
                if (model.Phase != "air") break;
                Assert.That(model.V[1], Is.LessThan(speed), "falling faster each step");
                Assert.That(model.Centre[1], Is.LessThan(Math.Max(was, was + speed * dt) + 1e-9), "and no higher than his own speed carries him");
                was = model.Centre[1];
                speed = model.V[1];
            }
            Assert.That(model.Phase, Is.Not.EqualTo("air"), "he comes down");
            Assert.That(model.Centre[1] - floor, Is.LessThan(1.0), "on the ditch's floor, not at the height he dived from");
            Assert.That(-speed, Is.GreaterThan(Math.Sqrt(2 * 9.8 * ditch) * 0.9), "at the speed of the fall into it");

            // On the floor when it goes: the roll is lost.
            model = Dived(out world, out man);
            for (int i = 0; i < 600 && model.Phase != "roll" && model.Outcome == null; i++) { DiveRoll.OverHisFloor(model, man); DiveRoll.StepDiveRollModel(world.Tables, model, man, dt); }
            Assert.That(model.Phase, Is.EqualTo("roll"), "he rolls");
            // (A slope's step first: he rides it down.)
            man.Lift = (man.Lift ?? 0) - 0.02;
            double rode = model.Centre[1] - model.Lift;
            Assert.That(DiveRoll.OverHisFloor(model, man), Is.False, "a slope is rolled down");
            Assert.That(model.Centre[1] - (man.Lift ?? 0), Is.EqualTo(rode).Within(1e-9), "at the same height over it");
            man.Lift = (man.Lift ?? 0) - ditch;
            Assert.That(DiveRoll.OverHisFloor(model, man), Is.True, "nobody rolls on over air");
        }

        /// <summary>
        /// A part gone sideways into a slope comes out along the slope's normal (Physics/FieldWorks.cs OutOfSlope): it gains no more height than
        /// that, where it was put on top of the ground over it at once. On flat ground it is lifted as ever.
        /// </summary>
        [Test]
        public void APartInASlopeComesOutAlongItsNormal_NotStraightUp()
        {
            FieldWorks.OutOfSlope(0, 0, 0.3, out double dx, out double dy, out double dz);
            Assert.That(new[] { dx, dy, dz }, Is.EqualTo(new[] { 0, 0.3, 0 }), "flat ground: up by all it was under, to the bit");
            // Cerignola's ditch side: 2.4 up for 1 along. Half a metre under it.
            FieldWorks.OutOfSlope(2.4, 0, 0.5, out dx, out dy, out dz);
            Assert.That(dy, Is.LessThan(0.5 / 6), "up by a sixth of what was over it at most");
            Assert.That(dx, Is.LessThan(0), "and back down the slope");
            Assert.That(dy - 0.5, Is.EqualTo(2.4 * dx).Within(1e-12), "onto the slope's own plane");
            Assert.That(dx * 2.4 + dy * -1, Is.LessThan(0), "along its normal");
        }

        private static DiveRollModel Dived(out World world, out Fighter man)
        {
            world = BodyDumpBench.Started("mingDangpa:mingEliteInfantry", 1, out ControlPlay play, out SimHost sim);
            man = world.Fighters[0];
            man.RootVelocity = new[] { 4 * Math.Cos(man.Yaw), -4 * Math.Sin(man.Yaw) };
            for (int i = 0; i < man.V.Length; i += 3) { man.V[i] = man.RootVelocity[0]; man.V[i + 2] = man.RootVelocity[1]; }
            Assert.That(DiveRoll.StartDiveRoll(world, man), Is.True, "he dives into a roll");
            return man.DiveRoll.Model;
        }
    }
}
