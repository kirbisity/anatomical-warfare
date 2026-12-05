using System.Collections.Generic;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Tests
{
    /// <summary>Test double of body.js's BodyModel for press.js (IPressBody).</summary>
    internal sealed class FakeBody : IPressBody
    {
        public double MassKg { get; set; }
    }

    /// <summary>
    /// A bare man for the leaf maths tests, as the JS tests' `{ id, state, body: { massKg }, knock, ... }` literals: implements the seams of overdraft.js and press.js
    /// (IOverdraftFighter, IPressFighter) the engine's Fighter will implement.
    /// </summary>
    internal sealed class FakeMan : IOverdraftFighter, IPressFighter
    {
        public int Id { get; set; }
        public string State { get; set; } = "up";
        public FakeBody Body { get; set; }
        IPressBody IPressFighter.Body => Body;
        public bool HasMount { get; set; }
        public bool Crawling { get; set; }
        public bool Air { get; set; }
        public bool Dormant { get; set; }
        public double[] GroundSlope { get; set; }
        public PressRecord Press { get; set; }
        public double[] Knock { get; set; }
        public double[] RootVelocity { get; set; }

        public bool Player { get; set; }
        public bool Overdraw { get; set; }
        public double Stamina { get; set; } = 1;
        public double? FaintGrace { get; set; }
        public bool FaintDue { get; set; }
        public double? WindDebt { get; set; }
        public double? Blackout { get; set; }
    }

    /// <summary>Test double of the world for press.js (IPressWorld): `{ fighters }` and `press`.</summary>
    internal sealed class FakeWorld : IPressWorld
    {
        public IReadOnlyList<IPressFighter> Fighters { get; set; }
        public PressContacts Press { get; set; }
    }
}
