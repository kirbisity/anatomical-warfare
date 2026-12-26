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
    }
}
