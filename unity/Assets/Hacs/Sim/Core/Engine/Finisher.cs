// A finisher's C#-only member (slice C8f): its fields, the source's keys, are Fighter.Fields.g.cs's (generated from the census).
using System;

namespace Hacs.Sim.Engine
{
    /// <summary>`fighter.finisher` (finisher.js:598, :464). Fields: Fighter.Fields.g.cs.</summary>
    public sealed partial class Finisher
    {
        /// <summary>
        /// finisher.js:598 `spare`: the caller's closure itself (ai.js:4675 `(man) => sparedOnFloor(world, fighter, man)`), as a finisher started
        /// in C# holds it (AI/FinisherFns.Start.cs StartFinisher), called by brokenOff (:684). The source's key is <see cref="Spare"/>, a
        /// function's marker: the codec writes it as one and loads JsFunction.Held, so a loaded finisher has the marker and no closure here
        /// (brokenOff then throws NotPorted). A property, not a field: the codec, the probe list and EngineFrameTests bind public fields only.
        /// (Here, not in AI/: a file of AI/ declares Hacs.Sim.AI only (EngineArchitectureTests), and a static table may hold no closure.)
        /// </summary>
        public Func<Fighter, bool> SpareCall { get; set; }
    }
}
