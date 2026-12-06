using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// The source tests' cases on the AI's world-bound functions that C8b part 1 ported, case for case, where a case builds no world. The
    /// others build theirs with physics.js createWorld, a scenario or a battle's cast (cajamarca strangeness, suppression volleyFear, morale
    /// followRate, standards nearestFoe, command and formation slotAt and aheadOfSlot, pikeshot volleyDue, fearmap keepFearMap and
    /// nearestOnMap, maiming surge, custombattle within, awareness room): they wait for C7.1 (createWorld) and C9a (scenarios).
    /// </summary>
    public class AiWorldPortedTests
    {
        private static readonly AiData D = AiData.Load(name => SimFiles.Read("Data", name));

        // ---- test/horsewind.test.js:33, its last three asserts (the first ones load a horse through createWorld and horseTiring: C7.1) -------

        [Test]
        public void AHorseIsBlownTheSoonerTheHeavierItsLoad_AndABlownHorseIsChargedAtACanterUntilTheLastStretch_ChargePace()
        {
            var fresh = new Horse { Tire = 0, Paces = new Paces { Gallop = 10, Canter = 5.8 } };
            var blown = new Horse { Tire = 0.8, Paces = new Paces { Gallop = 10, Canter = 5.8 } };
            Assert.That(RidingFns.ChargePace(D, fresh, 80), Is.EqualTo(10));
            Assert.That(RidingFns.ChargePace(D, blown, 80), Is.EqualTo(5.8));
            Assert.That(RidingFns.ChargePace(D, blown, 8), Is.EqualTo(10));
        }
    }
}
