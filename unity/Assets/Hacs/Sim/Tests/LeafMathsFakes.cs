using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A bare man for the overdraft tests, as the JS tests' `{ player, overdraw, stamina, ... }` literals: implements overdraft.js's seam
    /// (IOverdraftFighter). press.js reads the engine's own Fighter since C7.4a (BareMan below).
    /// </summary>
    internal sealed class FakeMan : IOverdraftFighter
    {
        public bool Player { get; set; }
        public bool Overdraw { get; set; }
        public double Stamina { get; set; } = 1;
        public double? FaintGrace { get; set; }
        public bool FaintDue { get; set; }
        public double? WindDebt { get; set; }
        public double? Blackout { get; set; }
    }

    /// <summary>The JS press tests' bare men and worlds, as the engine's own types (press.js reads them directly since C7.4a).</summary>
    internal static class PressFakes
    {
        /// <summary>`{ id, state: 'up', body: { massKg }, knock: [0, 0, 0], rootVelocity: [0, 0], groundSlope }` (test/crowdpress.test.js man()).</summary>
        public static Fighter BareMan(int id, double massKg, double[] slope = null) =>
            new Fighter { Id = id, State = "up", Body = new BodyModel { MassKg = massKg }, Knock = new double[] { 0, 0, 0 }, RootVelocity = new double[] { 0, 0 }, GroundSlope = slope };

        /// <summary>`{ fighters }`.</summary>
        public static World WorldOf(List<Fighter> men) => new World { Fighters = men };
    }
}
