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
    }
}
