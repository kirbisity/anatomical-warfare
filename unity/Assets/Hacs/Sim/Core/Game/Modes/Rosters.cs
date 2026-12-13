// The three rosters (lane E-MODES): src/armourroster.js, src/unitroster.js and src/weaponroster.js, the entries the roster pages show (the
// pages themselves are the menu's: rosterview.js). Every figure is read from the content and the engine's tables through their own readers
// (the content pack's RosterCards, CustomBattles, FactionBook; the engine's outfits, weapons, styles; armycost.js's prices): nothing is typed in
// by hand. Each roster is worked out once, as the source's module memo is (the content is fixed once loaded).
// Not here: a unit's note (unitnotes.js UNIT_NOTES) and a weapon's description (stylenotes.js STYLE_NOTES), content the pack does not hold
// yet: both are null (needs/e-modes.md).
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;

namespace Hacs.Game.Modes
{
    /// <summary>The content the rosters read, and each roster made once from it.</summary>
    public sealed partial class Rosters
    {
        public readonly Tables T;
        public readonly MemoTables Memo;
        public readonly ArmyCost Cost;
        public readonly RosterCards Roster;
        public readonly CustomBattles Custom;
        public readonly FactionBook Factions;

        public Rosters(Tables t, ArmyCost cost, RosterCards roster, CustomBattles custom, FactionBook factions, MemoTables memo = null)
        {
            T = t;
            Cost = cost;
            Roster = roster;
            Custom = custom;
            Factions = factions;
            Memo = memo ?? new MemoTables();
        }

        /// <summary>`structuredClone(PRESETS[key])`.</summary>
        internal BodyInputs Preset(string key) => BodyInputsClone.Of(T.Body.Presets[key]);

        /// <summary>`{ kind, design }`: an outfit's literal (a design of none is the key undefined).</summary>
        public static BodyOutfit OutfitLiteral(string kind, double? design) =>
            design.HasValue ? BodyOutfit.JsLiteral(("kind", kind), ("design", design.Value)) : BodyOutfit.JsLiteral(("kind", kind), ("design", JsValue.Undefined));

        /// <summary>STYLES[key], or null.</summary>
        internal StyleSpec Style(string key) => key != null && T.Moves.Styles.TryGetValue(key, out StyleSpec style) ? style : null;
    }
}
