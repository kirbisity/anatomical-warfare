using System.Collections.Generic;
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
    /// Rising.RiseTargetInto (the solver's, over the world's pool: no new array) gives what RiseTarget gives for every part of
    /// every man getting up, in every stage a battle shows (to 1e-9: a standing foot's target is the pooled one's, an ulp off the other in places): the stages seen are told, and the stand must be among them.
    /// </summary>
    public class RiseTargetIntoTests
    {
        [Test, Timeout(600000)]
        public void ThePooledRiseTargetIsTheSame()
        {
            var stages = new SortedDictionary<string, int>();
            double[] target = new double[3], velocity = new double[3];
            int rolls = 0;
            // (Not in every battle does a man roll over as he gets up: the next is watched till one has.)
            for (int seed = 1; seed <= 5 && rolls == 0; seed++) Watch(BodyDumpBench.Started("agincourt", seed, out ControlPlay play, out SimHost sim), play, sim, stages, target, velocity, ref rolls);
            string told = "";
            foreach (KeyValuePair<string, int> stage in stages) told += stage.Key + " " + stage.Value + "; ";
            TestContext.WriteLine(told + "rolling " + rolls);
            Assert.That(stages.ContainsKey("stand"), Is.True, "a man standing up was seen: " + told);
            Assert.That(rolls, Is.GreaterThan(0), "and one rolling over: " + told);
        }

        private static void Watch(World world, ControlPlay play, SimHost sim, SortedDictionary<string, int> stages, double[] target, double[] velocity, ref int rolls)
        {
            while (world.Time < 90 && !(stages.TryGetValue("stand", out int stood) && stood > 2000 && stages.Count >= 3 && rolls > 0))
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                foreach (Fighter man in world.Fighters)
                {
                    if (man.State != FighterStates.Rising || man.Rise == null || man.Halves != null) continue;
                    stages[man.Rise.Stage] = (stages.TryGetValue(man.Rise.Stage, out int seen) ? seen : 0) + 1;
                    if (man.Rise.Roll != null) rolls += 1;
                    for (int index = 0; index < P.Count; index += 1)
                    {
                        PartTarget made = Rising.RiseTarget(world.Tables, man, index);
                        Rising.RiseTargetInto(world.Tables, man, index, world.Engine.Physics, target, velocity);
                        for (int axis = 0; axis < 3; axis += 1)
                        {
                            Assert.That(target[axis], Is.EqualTo(made.Target[axis]).Within(1e-9), "target of part " + index + " axis " + axis + ", man " + man.Id + " in " + man.Rise.Stage + " at " + world.Time.ToString("0.00") + " s");
                            Assert.That(velocity[axis], Is.EqualTo(made.Velocity[axis]).Within(1e-9), "velocity of part " + index + " axis " + axis + ", man " + man.Id + " in " + man.Rise.Stage + " at " + world.Time.ToString("0.00") + " s");
                        }
                    }
                }
            }
        }
    }
}
