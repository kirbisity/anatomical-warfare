// Slice C7.1: what createWorld takes (src/physics.js:2321 `createWorld(fighterInputs, { seed, arena, rules, formation, place, climate, artillery,
// timeLimit, general })`) beside the men, and the per-side order a level gives (`formation[corner]`, read at :2361-2513). A null is the
// option's absent (undefined: the source's default). The orders' parts createWorld does not yet port (a layout, wings, a train, an ambush, a
// march, a drill) are held only to be told present: the code that reaches them throws NotPortedException, naming the source.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    /// <summary>One man of a fight: `{ inputs, corner }` (physics.js:2327); a null corner is his place's (red for the even).</summary>
    public sealed class WorldEntry
    {
        public BodyInputs Inputs;
        public string Corner;
    }

    /// <summary>`general`: the man played's corner and index in his side (physics.js:2436).</summary>
    public sealed class WorldGeneral
    {
        public string Corner;
        public double Index;
    }

    /// <summary>`formation[corner]`: a side's order from its level (physics.js:2350-2513). Null members are the key's absence.</summary>
    public sealed class SideOrder
    {
        public double? Front;
        public double? Spacing;
        public double? RowSpacing;
        public double? PerRow;
        public double? Loose;
        public double? ShootersFront;
        public bool? Placed;
        public string Facing;
        public double? Discipline;
        public double? Quarter;
        public double? Worn;
        public double? Surprised;
        /// <summary>`layout`, `wings`, `drill`, `train`, `ambush`, `marched`: present or not (not ported: createWorld throws where it reads them).</summary>
        public object Layout;
        public object Wings;
        public object Drill;
        public object Train;
        public object Ambush;
        public object Marched;
    }

    public sealed partial class WorldOptions
    {
        /// <summary>`rules` (default `{}`): the world's own object.</summary>
        public Rules Rules;
        /// <summary>`formation` by corner (default `{}`).</summary>
        public OrderedMap<string, SideOrder> Formation;
        /// <summary>`artillery`: the guns on the field (physics/artillery.js createArtillery), null for none.</summary>
        public IReadOnlyList<GunOrder> Artillery;
        public WorldGeneral General;
        /// <summary>
        /// The content's measure of a man's kit (armycost.js kitLevel: HACS's prices), which a side's general is picked by (sidegeneral.js
        /// defaultGeneralIndex). Null: not given; createWorld throws where the source reads it.
        /// </summary>
        public Func<BodyInputs, double> KitLevel;
        /// <summary>
        /// The content's terrain of a place as the lie of its land reads it (env/config.js PLACE_ENV[place]; null where it has none), which
        /// createWorld's arenaOnItsGround lays under an open-air floor (env/lie.js envLieOf). Null: not given; createWorld throws where the
        /// source reads it.
        /// </summary>
        public Func<string, PlaceLie> PlaceLie;
        /// <summary>
        /// The engine state and identity memos the world starts with (D7: the JS keeps them per process, so a world made after others meets
        /// what they left); null: fresh, as in a new process.
        /// </summary>
        public EngineState Engine;
        public MemoTables Memo;
    }
}
