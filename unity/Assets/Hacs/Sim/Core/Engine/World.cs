// Interface stub (unity/ENGINE-DESIGN.md section 1). Types and signatures only; bodies come with slices E0-C7.
// Source: src/physics.js createWorld :2321-2525 (the world literal is :2457).
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>
    /// One fight's whole state. Partial: each mechanism declares the fields it owns in its own file
    /// (World.Ranged.cs, World.Command.cs ...), so a new mechanic adds a file and edits none.
    /// Every field that the source keeps on `world` is a public field here, named as there in PascalCase;
    /// the snapshot codec binds them by name and fails on a key it cannot bind.
    /// </summary>
    public sealed partial class World
    {
        // ---- physics.js:2457, in the literal's order ----
        public double Time;
        public List<Fighter> Fighters = new List<Fighter>();
        public List<SimEvent> Events = new List<SimEvent>();
        // `rng` and `random` (physics.js:2324-2325) are one field, `Rng Rng` (Foundation, C0): declared in World.Foundation.cs
        // by the slice that merges with C0, as are the insertion-ordered members (`clashing` Set, `standards`, `groundFields`).
        public bool Over;
        public List<Impulse> PendingImpulses = new List<Impulse>();
        public double LastDt = 1.0 / 60.0;
        public Arena Arena;
        public string Place;
        public double Screened;

        // ---- set after the literal (physics.js:2460-2523) or by the step ----
        public bool Armed;                    // :2460
        public double? TimeLimit;             // :2519
        /// <summary>Outer steps taken (physics.js:5081 `world.steps = (world.steps ?? 0) + 1`): null until the first step.</summary>
        public int? Steps;
        /// <summary>physics.js:5190 `world.crashQueued`: null until a crash queues one.</summary>
        public List<Fighter> CrashQueued;

        // ---- not on the source's world: what its modules kept at module level (section 1 of the design) ----
        /// <summary>The former module-level state of physics.js and its satellites. Not in a snapshot.</summary>
        [NotInSnapshot] public readonly EngineState Engine = new EngineState();
        /// <summary>The former module-level memo caches (identity-keyed). Not in a snapshot.</summary>
        [NotInSnapshot] public readonly MemoTables Memo = new MemoTables();
        /// <summary>The step's ordered phases (physics.js:5078-5239). Set by the world's maker; `StepPipeline.Source()` is the source's.</summary>
        [NotInSnapshot] public StepPipeline Pipeline;
    }

    /// <summary>The floor (physics.js:2321 `arena`): half-sizes, and what the place adds. Shared by reference with every fighter (`fighter.arena`).</summary>
    public sealed partial class Arena
    {
        public double HalfX;
        public double HalfZ;
        public bool? Ring;
    }

    /// <summary>A push waiting for the end of its substep (physics.js:5188, deliverImpulse :11418). Fields come with C7.2.</summary>
    public sealed partial class Impulse
    {
        public Fighter Fighter;
        public double[] Direction;
        [Js("impulse")] public double Size;
    }
}
