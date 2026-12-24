using System;
using System.Collections.Generic;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Two rules of men among their own side. A rider keeps pace with a horse ahead in his lane only while it is on its feet: one that is down is a
    /// thing lying in his way (RidingFns.KeepLane). An archer's arc is one whose whole flight is clear of every part of his men, so a rank behind
    /// its own looses over it and is not left holding at the draw (Ranged.OverHeads).
    /// </summary>
    public class RidersAndArchersAmongTheirOwnTests
    {
        /// <summary>
        /// The English at Agincourt stand in ranks behind their own: of the shots their archers come to the loose with in the opening, nearly all are
        /// let go (before, with every part of a comrade in the flight's picture and his head alone in the arc's, one in nine was held at the draw).
        /// </summary>
        [Test]
        public void ArchersInRanksLooseOverTheirOwnMen()
        {
            World world = BodyDumpBench.Started("agincourt", 1, out ControlPlay play, out SimHost sim);
            var came = new HashSet<Punch>();
            int asked = 0, loosed = 0, read = 0;
            while (world.Time < 30)
            {
                SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                foreach (Fighter fighter in world.Fighters)
                {
                    Punch punch = fighter.Punch;
                    if (fighter.Corner != "blue" || punch == null || punch.Fired != true || fighter.Weapon?.Spec.Bow != true || !came.Add(punch)) continue;
                    asked++;
                }
                if (read > world.Events.Count) read = 0;
                for (; read < world.Events.Count; read++) if (world.Events[read].Kind == "loosed") loosed++;
            }
            TestContext.Out.WriteLine("came to the loose " + asked + ", loosed " + loosed);
            Assert.That(asked, Is.GreaterThan(100), "they shoot");
            Assert.That(loosed, Is.GreaterThanOrEqualTo(asked * 0.95), "a rank behind its own looses over it");
        }
    }
}
