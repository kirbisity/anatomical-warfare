// unity/ENGINE-DESIGN.md section 1. Source: src/physics.js createWorld :2321-2525 (the world literal is :2457).
// The fields the source keeps on `world` are generated from the field census (World.Fields.g.cs, by Tools~/gen-shape.mjs);
// this file holds what is not in the source's world.

namespace Hacs.Sim.Engine
{
    /// <summary>
    /// One fight's whole state. Partial: the source's keys are declared in World.Fields.g.cs (generated, in the order the census
    /// first met them: the literal's); a mechanism's C#-only members go in a file of its own (World.Ranged.cs ...).
    /// The snapshot codec binds fields to keys by name and fails on a key it cannot bind.
    /// </summary>
    public sealed partial class World
    {
        // ---- not on the source's world: what its modules kept at module level (section 1 of the design) ----
        // Not keys of the source's `world` ([NotInSnapshot]); a probe's root holds them beside it, `{ world, engine, memo }`,
        // and SnapshotCodec.LoadProbe sets them.
        /// <summary>The former module-level state of physics.js, crowdgrid.js and ai.js.</summary>
        [NotInSnapshot] public EngineState Engine = new EngineState();
        /// <summary>The former module-level identity memos. Per world: the JS keeps them for the process (design 1.5, D7).</summary>
        [NotInSnapshot] public MemoTables Memo = new MemoTables();
        /// <summary>
        /// The run's immutable tables (design 1.2; C1): Config, the fight's WORLD and switches. Not a key of the source's world: a
        /// loaded world gets the Tables its codec was made with (SnapshotCodec(tables)), null if none.
        /// </summary>
        [NotInSnapshot] public readonly Tables Tables;
        /// <summary>
        /// armycost.js kitLevel, the content's measure of a man's kit, which doctrine.js:177 worthOf imports (B-CEN): createWorld keeps
        /// WorldOptions.KitLevel here. Not a key of the source's world; null on a world made without it or loaded (worthOf then stops).
        /// </summary>
        [NotInSnapshot] public System.Func<Hacs.Sim.Body.BodyInputs, double> KitLevel;

        /// <summary>
        /// The made faces (the face customiser's), by the man's name (his inputs' `name`): drawn only, never read by the fight, so kept here and
        /// not in his look (a look is copied on the substep path). Null where no man wears one. Not a key of the source's world.
        /// </summary>
        [NotInSnapshot] public Hacs.Sim.Foundation.OrderedMap<string, Hacs.Sim.Foundation.OrderedMap<string, JsValue>> MadeFaces;

        public World() { }

        public World(Tables tables) { Tables = tables; }
    }

    /// <summary>The floor (physics.js:2321 `arena`): shared by reference with every fighter (`fighter.arena`). Fields: World.Fields.g.cs.</summary>
    public sealed partial class Arena
    {
    }

    /// <summary>A push waiting for the end of its substep (physics.js:5188, deliverImpulse :11418). Fields: World.Fields.g.cs.</summary>
    public sealed partial class Impulse
    {
    }
}
