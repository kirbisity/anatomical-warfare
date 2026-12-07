// C8e: the types of D1's seam of `decide` (AI/DecidePending.cs, commit 365d99a5, on unity-port/pilot-next) that C8e's ports take or return,
// copied member for member, because this branch's base (37d5b164) has no DecidePending.cs. The join (C8j), which brings DecidePending.cs in,
// deletes this file whole: the seam's declarations are these, so every call compiles against them unchanged.

namespace Hacs.Sim.AI
{
    /// <summary>ai.js:5206 stopThrust's options `{ style, plan, cadence, distance, cramped }`.</summary>
    public sealed class StopThrustOptions
    {
        public StyleSpec Style;
        public StrategySpec Plan;
        public CadenceRates Cadence;
        public double Distance;
        public bool Cramped;
    }

    /// <summary>parrykeen.js:60 timedParryAt's options `{ held = false }`.</summary>
    public sealed class TimedParryOptions
    {
        public bool? Held;
    }

    /// <summary>ai.js:1740 chooseDefence's result `{ name, side }` (decide may change the name after: `let { name, side }`).</summary>
    public sealed class DefenceChoice
    {
        public string Name;
        public double Side;
    }
}
