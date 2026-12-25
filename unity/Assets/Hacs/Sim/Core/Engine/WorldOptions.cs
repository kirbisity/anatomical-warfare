// Slice C7.1: what createWorld takes (src/physics.js:2321 `createWorld(fighterInputs, { seed, arena, rules, formation, place, climate, artillery,
// timeLimit, general })`) beside the men, and the per-side order a level gives (`formation[corner]`, read at :2361-2513). A null is the
// option's absent (undefined: the source's default). A march (`marched`) is held typed, but the code that reaches it throws
// NotPortedException, naming the source (marchBefore).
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
        /// <summary>`layout`: each man's own place `[back, across]` (m), in the order the side was cast (an entry may be missing: null).</summary>
        public double[][] Layout;
        /// <summary>`wings`: the side's horse held on the flanks (formation.js placeWings), over formation.js WINGS.</summary>
        public WingsOrder Wings;
        /// <summary>`drill`: the whole side drilled (formation.js formUp), its keys in the order given (the formation's drill spreads them).</summary>
        public Drill Drill;
        /// <summary>`train`: `{ back, across }` (m), the side's baggage train.</summary>
        public TrainOrder Train;
        /// <summary>`ambush`: `{ signal }` (s), the side lying in ambush.</summary>
        public AmbushOrder Ambush;
        /// <summary>`marched`: `{ metres, pace }`, the walk the side made before the floor begins (not ported: createWorld throws there).</summary>
        public MarchOrder Marched;

        internal SideOrder Copy() => (SideOrder)MemberwiseClone();
    }

    /// <summary>`formation[corner].wings` (physics.js:2367, formation.js placeWings :540 `{ ...WINGS, ...order.wings }`, createWorld :2463). Null: absent.</summary>
    public sealed class WingsOrder
    {
        /// <summary>`styles`: the styles of the riders the wing holds (null: every rider of the side).</summary>
        public string[] Styles;
        /// <summary>`side`: the one flank (+1 or -1 across the field); null for half and half.</summary>
        public double? Side;
        public double? Out;
        public double? Back;
        public double? Abreast;
        public double? Spacing;
        public double? RankBack;
        public double? Release;
        public double? By;

        internal WingsOrder Copy() => (WingsOrder)MemberwiseClone();
    }

    /// <summary>`formation[corner].train` (physics.js:2468). Null: absent.</summary>
    public sealed class TrainOrder
    {
        public double? Back;
        public double? Across;
    }

    /// <summary>`formation[corner].ambush` (physics.js:2496). Null: absent.</summary>
    public sealed class AmbushOrder
    {
        public double? Signal;
    }

    /// <summary>`formation[corner].marched` (physics.js:2528 marchBefore). Null: absent.</summary>
    public sealed class MarchOrder
    {
        public double? Metres;
        public double? Pace;
        /// <summary>`ground`: how many times a road's walking the ground cost (null: a road, and the field's own mud where he stands in it).</summary>
        public double? Ground;
        /// <summary>`restHours`: between the march and the battle.</summary>
        public double? RestHours;
        /// <summary>`fed`: the share of his food he had in the days before (1); `drank`: of the water he sweated (1).</summary>
        public double? Fed;
        public double? Drank;
        /// <summary>`then`: the next leg of the way, after this one's rest (null: this was the last).</summary>
        public MarchOrder Then;
    }

    /// <summary>
    /// A drill's own keys in their order (E4b's key log): a side's drill from its level, and the formation's drill spread from a kit's and a
    /// side's (formation.js:195 `{ ...drillOf(leader), ...sideDrill }`), whose key order is the spread's, not the census'.
    /// </summary>
    public sealed partial class Drill : IJsKeyLogged
    {
        private JsKeyLog _keyLog;

        JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set => _keyLog = value; }
    }

    public sealed partial class WorldOptions
    {
        /// <summary>The floor's ground, and where the sides and the guns stand on it, are turned over from their plan into the simulation's space (Physics/TurnedGround.cs, SimSpace): as the game makes its worlds.</summary>
        public bool TurnGround;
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
        /// The content's flags: the weapon a flag of this cloth (a man's `standardColour`) is as carried; null for a colour that is no flag's of its own. Null: not
        /// given, a side then raises its faction's standard.
        /// </summary>
        public Func<string, string> FlagKind;
        /// <summary>The content's measure of what a man wears on his head: how high the bowl and how high the highest thing on it stand over his crown, in shares of his height (null: not known). Null: not given, all heads bare.</summary>
        public Func<BodyInputs, double[]> HelmetHigh;
        /// <summary>A man's own hands, hilt and shaft keep outside what he wears on his head, by its measured size (Body/HeadPiece.cs; needs <see cref="HelmetHigh"/>). False: the skull's ball alone, as before it.</summary>
        public bool HeadPieceRoom = true;
        /// <summary>
        /// The content's terrain of a place as the lie of its land reads it (env/config.js PLACE_ENV[place]; null where it has none), which
        /// createWorld's arenaOnItsGround lays under an open-air floor (env/lie.js envLieOf). Null: not given; createWorld throws where the
        /// source reads it.
        /// </summary>
        public Func<string, PlaceLie> PlaceLie;
        /// <summary>
        /// T0 (DESIGN-TERRAIN.md): the place's height field (a .hland: Content/Places/PlaceLandTables.Of), which arenaOnItsGround lays under an
        /// open-air floor in place of the lie's. Null (the default, and every harness and golden): not asked for, and the world is as it was.
        /// A function that answers null for a place has no land there, and the lie is taken.
        /// </summary>
        public Func<string, Physics.LandField> PlaceLand;
        /// <summary>
        /// The engine state and identity memos the world starts with (D7: the JS keeps them per process, so a world made after others meets
        /// what they left); null: fresh, as in a new process.
        /// </summary>
        public EngineState Engine;
        public MemoTables Memo;
    }
}
