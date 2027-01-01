// The setup a bout is made from (src/sim.js:68-76, createSim's `setup`; slice C9a) and what the game hands the engine for it. This is the
// seam scenarios and casts reach the engine through: whatever builds a bout (the sandbox, a level, the custom battle, a tool's named fight)
// ends in men as BodyInputs (the engine's spec type) with their corners, and a floor, rules, formation, place and climate as createWorld
// takes them (WorldCall). The level a bout fights is read through IBoutLevel: only what createSim reads of it.
// Not ported here, and thrown where reached (NotPortedException): `muster` (muster.js), a level
// (scenarios.js battleOf, custombattle.js customLevel). The setup's keys, in the order tools/livesim.mjs NAMED and main.js newBoutSteps
// write them: mode, scenario, muster, entries, seed, place, general, battleMode, simQuality (then largeBattle and posts where given).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    /// <summary>One man of a bout: `{ inputs, corner }`, as createWorld takes its entries (physics.js:2327).</summary>
    public sealed class BoutEntry
    {
        public BodyInputs Inputs;
        public string Corner;
        /// <summary>A made face the man wears (GameFaces.Wear; BodyLook.ReadMade), or null. Drawn only: kept beside his inputs, not in his look.</summary>
        public OrderedMap<string, JsValue> Face;
    }

    /// <summary>`general`: the man played's corner and index in a battle (sim.js:71).</summary>
    public sealed class BoutGeneral
    {
        public string Corner;
        public double Index;
    }

    /// <summary>createSim's setup (sim.js:68-76). A field is null where the setup has no such key or holds null or undefined there.</summary>
    public sealed class BoutSetup
    {
        /// <summary>'sandbox', 'level', ... (the page's mode; createSim does not read it, the command does).</summary>
        public string Mode;
        /// <summary>The battle's key (scenarios.js), null in the sandbox.</summary>
        public string Scenario;
        /// <summary>The battle as mustered (muster.js): not ported, null.</summary>
        public object Muster;
        public List<BoutEntry> Entries;
        /// <summary>The world's seed (createWorld's `seed = 1` where none).</summary>
        public double? Seed;
        /// <summary>The place's key: its floor (PLACE_ARENAS) where the level gives none, and the world's `place`.</summary>
        public string Place;
        public BoutGeneral General;
        /// <summary>Battle Mode's generals and guards (battlegeneral.js armGenerals).</summary>
        public bool BattleMode;
        /// <summary>Played with the large-battle tiers; null: worked out (sim.js:89).</summary>
        public bool? LargeBattle;
        /// <summary>The simulation budget's tier (detailload.js SIM_BUDGET); null: 'high'.</summary>
        public string SimQuality;
        /// <summary>The floor of a duel on a ground with works (CustomBattle.DuelFloor), or null: the place's own.</summary>
        public Arena Floor;
        /// <summary>Where the men stand (standPosts, the rosters' benches: a Modes.StandPosts), or null.</summary>
        public object Posts;
    }

    /// <summary>
    /// What createSim reads of a level (sim.js:78-89): its floor, rules, formation and climate (handed to createWorld), whether it is the
    /// custom battle and its guards (armGenerals), and whether it is a level-mode stage (no large-battle count). A level of the content
    /// (scenarios.js) implements it when the levels are ported.
    /// </summary>
    public interface IBoutLevel
    {
        Arena Arena { get; }
        Rules Rules { get; }
        /// <summary>createWorld's `formation` option (formation.js): typed when C7.1 ports createWorld.</summary>
        object Formation { get; }
        /// <summary>A climate's key (physics.js:2454), null for the place's own.</summary>
        string Climate { get; }
        /// <summary>`Boolean(level?.custom)`.</summary>
        bool Custom { get; }
        object Guards { get; }
        /// <summary>`level.stage`: null where the level is no level-mode stage.</summary>
        object Stage { get; }
    }

    /// <summary>
    /// createWorld's arguments as createSim makes them (sim.js:80): `createWorld(setup.entries, { seed, arena, rules, formation, place, climate,
    /// general })`, the options in that order. A null is the key holding undefined (createWorld's default) except `general`, which is null.
    /// The engine's WorldOptions (Engine/WorldOptions.cs, C7.1 part 1) now holds rules, formation, artillery, general, kitLevel, placeLie, engine
    /// and memo; this call is not yet mapped onto it (I1b).
    /// </summary>
    public sealed class WorldCall
    {
        public List<BoutEntry> Entries;
        public double? Seed;
        public Arena Arena;
        public Rules Rules;
        public object Formation;
        public string Place;
        public string Climate;
        /// <summary>When the battle is judged at the latest (s); null: the game's own limit.</summary>
        public double? TimeLimit;
        /// <summary>The side that had ground to hold in this battle (Game/GroundToHold.cs); null: neither.</summary>
        public string HeldGround;
        public BoutGeneral General;
    }
}
