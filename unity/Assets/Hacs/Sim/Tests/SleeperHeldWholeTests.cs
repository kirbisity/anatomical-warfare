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
    /// A man asleep (out and gone, or limp and still) is held still, and held whole (SolverPhases.Finish): his bones, joints and floor are not
    /// solved, so nothing may move a part of him. Another body lying into his trunk used to push his neck and hips alone, a little every
    /// substep, till his trunk had sunk through his own arm.
    /// </summary>
    public class SleeperHeldWholeTests
    {
        [Test]
        public void ABodyOnASleepersTrunkMovesNoPartOfHim()
        {
            World world = BodyDumpBench.Started("agincourt", 1, out ControlPlay play, out SimHost sim);
            Fighter sleeper = world.Fighters.First(f => f.Mount == null && f.Halves == null);
            Fighter other = world.Fighters.Where(f => f != sleeper && f.Mount == null).OrderBy(f => Math.Abs(f.X[P.Pelvis * 3] - sleeper.X[P.Pelvis * 3]) + Math.Abs(f.X[P.Pelvis * 3 + 2] - sleeper.X[P.Pelvis * 3 + 2])).First();
            sleeper.State = FighterStates.Out;
            other.State = FighterStates.Out;
            sleeper.OutFor = 1e9;
            Assert.That(Solver.Asleep(world.Tables, sleeper), Is.True, "he is asleep");
            Assert.That(Solver.Asleep(world.Tables, other), Is.False, "the other is not");
            // The other's hips put a hand's breadth beside the middle of the sleeper's trunk: their trunks are in each other.
            double[] shift = new double[3];
            for (int axis = 0; axis < 3; axis += 1)
                shift[axis] = (sleeper.X[P.Pelvis * 3 + axis] + sleeper.X[P.Neck * 3 + axis]) / 2 - other.X[P.Pelvis * 3 + axis];
            shift[0] += 0.1;
            for (int index = 0; index < P.Count; index += 1)
                for (int axis = 0; axis < 3; axis += 1)
                {
                    other.X[index * 3 + axis] += shift[axis];
                    other.Prev[index * 3 + axis] += shift[axis];
                }
            double[] before = (double[])sleeper.X.Clone();
            double start = world.Time;
            while (world.Time < start + 0.5)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                if (!Solver.Asleep(world.Tables, sleeper)) break;
                for (int index = 0; index < before.Length; index += 1)
                    Assert.That(sleeper.X[index], Is.EqualTo(before[index]), "part " + (index / 3) + " axis " + (index % 3) + " at " + world.Time.ToString("0.000") + " s");
            }
            Assert.That(Solver.Asleep(world.Tables, sleeper), Is.True, "nothing woke him");
        }

        private static double Low(Fighter man) => Math.Max(man.X[P.Pelvis * 3 + 1], man.X[P.Neck * 3 + 1]) - (man.Lift ?? 0);

        private static double Trunk(Fighter man) => Math.Sqrt(Math.Pow(man.X[P.Neck * 3] - man.X[P.Pelvis * 3], 2) + Math.Pow(man.X[P.Neck * 3 + 1] - man.X[P.Pelvis * 3 + 1], 2) + Math.Pow(man.X[P.Neck * 3 + 2] - man.X[P.Pelvis * 3 + 2], 2));

        /// <summary>
        /// Held still only while what holds him up is. A man gone, asleep on another's body (here: noted so, and held 0.5 m up where that
        /// body would bear him), stays while the other sleeps; when the other gets up he is woken, falls to the ground whole (his trunk its
        /// own length still) and sleeps again there. Left asleep he hung in the air where the body had been.
        /// </summary>
        [Test, Timeout(600000)]
        public void ASleeperFallsWhenTheBodyUnderHimGetsUp()
        {
            World world = BodyDumpBench.Started("agincourt", 1, out ControlPlay play, out SimHost sim);
            void Run(double seconds) { double until = world.Time + seconds; while (world.Time < until) SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks); }
            Fighter under = world.Fighters.First(f => f.Mount == null && f.Halves == null);
            Fighter top = world.Fighters.Where(f => f != under && f.Mount == null).OrderBy(f => Math.Abs(f.X[P.Pelvis * 3] - under.X[P.Pelvis * 3]) + Math.Abs(f.X[P.Pelvis * 3 + 2] - under.X[P.Pelvis * 3 + 2])).First();
            under.State = FighterStates.Out;
            top.State = FighterStates.Out;
            Run(4);
            under.OutFor = 1e9;
            top.OutFor = 1e9;
            Run(0.1);
            Assert.That(Solver.Asleep(world.Tables, top) && Solver.Asleep(world.Tables, under), Is.True, "both down, gone and asleep");
            for (int index = 0; index < P.Count; index += 1)
            {
                top.X[index * 3 + 1] += 0.5;
                top.Prev[index * 3 + 1] += 0.5;
            }
            Solver.NoteRest(top, under);
            double held = Low(top), trunk = Trunk(top);
            Run(0.5);
            Assert.That(Low(top), Is.EqualTo(held), "held while the body under him sleeps");
            under.State = FighterStates.Up;
            Run(0.05);
            Assert.That(Solver.Asleep(world.Tables, top), Is.False, "woken when the body under him is");
            // (And that one down again, out for good: on a living man he would rightly lie awake.)
            under.State = FighterStates.Out;
            string settling = "";
            for (int second = 0; second < 25 && !Solver.Asleep(world.Tables, top); second++)
            {
                Run(1);
                double speed = 0;
                int which = 0;
                for (int index = 0; index < P.Count; index += 1)
                {
                    double v = Math.Sqrt(top.V[index * 3] * top.V[index * 3] + top.V[index * 3 + 1] * top.V[index * 3 + 1] + top.V[index * 3 + 2] * top.V[index * 3 + 2]);
                    if (v > speed) { speed = v; which = index; }
                }
                settling += speed.ToString("0.000") + " (part " + which + ", y " + top.X[which * 3 + 1].ToString("0.00") + ") ";
            }
            Assert.That(Low(top), Is.LessThan(held - 0.3), "he came down: from " + held.ToString("0.00") + " m");
            Assert.That(Trunk(top), Is.EqualTo(trunk).Within(0.03), "whole: his trunk its own length");
            double fastest = 0;
            for (int index = 0; index < P.Count; index += 1) fastest = Math.Max(fastest, Math.Sqrt(top.V[index * 3] * top.V[index * 3] + top.V[index * 3 + 1] * top.V[index * 3 + 1] + top.V[index * 3 + 2] * top.V[index * 3 + 2]));
            Assert.That(Solver.Asleep(world.Tables, top), Is.True, "and asleep again on the ground: still for " + top.StillFor + " s, fastest part " + fastest.ToString("0.000") + " m/s, noted on the other " + Solver.RestsOn(top, under) + ", the other asleep " + Solver.Asleep(world.Tables, under) + ", detail " + top.Detail + "; fastest part each second: " + settling);
        }

        /// <summary>A limp man fallen across another is noted lying on him (Contacts.PushApart), in one at least of a few ways of dropping him there.</summary>
        [Test, Timeout(600000)]
        public void ALimpManFallenOnAnotherIsNotedLyingOnHim()
        {
            string tried = "";
            for (int variant = 0; variant < 24; variant++)
            {
                World world = BodyDumpBench.Started("agincourt", 1 + variant / 8, out ControlPlay play, out SimHost sim);
                void Run(double seconds) { double until = world.Time + seconds; while (world.Time < until) SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks); }
                // (the man on foot with the most room round him: his mates stand on their line now while no order is given, and one standing in the heap keeps it awake)
                double From(Fighter a, Fighter b) => Math.Sqrt(Math.Pow(a.X[P.Pelvis * 3] - b.X[P.Pelvis * 3], 2) + Math.Pow(a.X[P.Pelvis * 3 + 2] - b.X[P.Pelvis * 3 + 2], 2));
                Fighter under = world.Fighters.Where(f => f.Mount == null && f.Halves == null).OrderByDescending(f => world.Fighters.Where(o => o != f).Select(o => From(o, f)).OrderBy(d => d).Skip(1).First()).First();
                Fighter top = world.Fighters.Where(f => f != under && f.Mount == null).OrderBy(f => Math.Abs(f.X[P.Pelvis * 3] - under.X[P.Pelvis * 3]) + Math.Abs(f.X[P.Pelvis * 3 + 2] - under.X[P.Pelvis * 3 + 2])).First();
                under.State = FighterStates.Out;
                Run(3);
                top.State = FighterStates.Out;
                double along = 0.2 + 0.1 * (variant % 8);
                double[] shift = new double[3];
                for (int axis = 0; axis < 3; axis += 1)
                    shift[axis] = under.X[P.Pelvis * 3 + axis] + (under.X[P.Neck * 3 + axis] - under.X[P.Pelvis * 3 + axis]) * along - top.X[P.Pelvis * 3 + axis];
                shift[1] += 0.45;
                for (int index = 0; index < P.Count; index += 1)
                    for (int axis = 0; axis < 3; axis += 1)
                    {
                        top.X[index * 3 + axis] += shift[axis];
                        top.Prev[index * 3 + axis] += shift[axis];
                    }
                Run(4);
                tried += "variant " + variant + ": asleep " + Solver.Asleep(world.Tables, top) + ", on him " + Solver.RestsOn(top, under) + "; ";
                if (Solver.Asleep(world.Tables, top) && Solver.RestsOn(top, under)) return;
            }
            Assert.Fail("no start left the second man asleep across the first: " + tried);
        }
    }
}
