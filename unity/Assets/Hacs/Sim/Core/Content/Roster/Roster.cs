// src/roster.js (slice C9a), the part the two flagship duels reach (content goes vertical, one flagship at a time): warrior (:35) and
// unitNamed (:169) over body.js PRESETS, line for line, for the WARRIORS entries the duels name (:180 plate, :189 tosei, :283 murmillo,
// :286 retiarius), in WARRIORS' order. Not ported, and listed in the slice's report: an entry's `faction` (factions.js homePolityOf,
// outfits.js factionOf) and `line` (styleName, OUTFITS' labels), which no duel setup reads (tools/simcases.js:23 WARRIOR is key -> inputs);
// the other entries, `legend` and `flagship`; TEST_WARRIORS, CARDS, lineShown, ratingOf, pairedOpponent, starsOf and armourWeight.
// Port, don't improve:
//   - roster.js:172 unitNamed writes the unit's name into the PRESETS entry a warrior was made from when he wears its name (`base.name =
//     unit`: after roster.js loads, PRESETS.knight is named 'Noble Knight'). The port leaves PRESETS as body.js has them: Tables are
//     immutable after Load (ENGINE-ARCHITECTURE.md section 2, rule 4), and the C#'s PRESETS are data/body.json's (the body golden builds
//     them before roster.js loads for that reason). The entries' inputs are the source's either way: WARRIORS is `[...].map(unitNamed)`,
//     so every warrior() has read PRESETS before the first rename.
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;

namespace Hacs.Content
{
    /// <summary>A roster entry as unitNamed leaves it, of the keys the port has: `{ key, title, inputs }` (`faction`, `line`: not ported).</summary>
    public sealed class RosterEntry
    {
        public readonly string Key;
        public readonly string Title;
        public readonly BodyInputs Inputs;

        internal RosterEntry(string key, string title, BodyInputs inputs)
        {
            Key = key;
            Title = title;
            Inputs = inputs;
        }
    }

    /// <summary>The roster's ported entries, built from one run's tables (as roster.js builds WARRIORS when it loads).</summary>
    public sealed class Roster
    {
        private readonly RosterEntry[] _warriors;

        /// <summary>WARRIORS (roster.js:179), the entries ported, in its order.</summary>
        public IReadOnlyList<RosterEntry> Warriors => _warriors;

        public Roster(Tables t, RosterTables tables)
        {
            TableMap<BodyInputs> presets = t.Body.Presets;
            _warriors = new[]
            {
                UnitNamed(tables, Warrior(t, "plate", "Sir Edric", presets["knight"])),
                UnitNamed(tables, Warrior(t, "tosei", "Date Masamune", presets["samurai"], BodyInputs.JsLiteral(("name", "Date Masamune"), ("heightCm", 166.0), ("calories", 3795.0),
                    ("outfit", BodyOutfit.JsLiteral(("kind", "samuraiTosei"), ("design", 2.0))), ("accessories", new[] { "crest" })))),
                UnitNamed(tables, Warrior(t, "murmillo", "Verus", presets["murmillo"])),
                UnitNamed(tables, Warrior(t, "retiarius", "Kalendio", presets["retiarius"])),
            };
        }

        /// <summary>The entry of a roster key (roster.js cardByKey's `WARRIORS.find((warrior) => warrior.key === key)`), null if none.</summary>
        public RosterEntry Warrior(string key)
        {
            for (int i = 0; i < _warriors.Length; i++)
                if (_warriors[i].Key == key) return _warriors[i];
            return null;
        }

        /// <summary>tools/simcases.js:23 `WARRIOR.get(key)`: the entry's inputs themselves (callers clone them, as the setups do), null if none.</summary>
        public BodyInputs InputsOf(string key) => Warrior(key)?.Inputs;

        /// <summary>
        /// roster.js:35 warrior(key, title, base, changes = {}): `normaliseInputs(structuredClone({ ...base, ...changes, outfit: changes.outfit
        /// ?? base.outfit }))`. The made entry keeps `base` beside the inputs for unitNamed (`{ base, ...entry }`).
        /// </summary>
        internal static (RosterEntry Entry, BodyInputs Base) Warrior(Tables t, string key, string title, BodyInputs basis, BodyInputs changes = null)
        {
            changes = changes ?? BodyInputs.JsLiteral();
            // `changes.outfit ?? base.outfit`: base's own value where changes has none (null), and undefined where base has none either.
            object outfit = changes.Outfit != null ? changes.Outfit : basis.Outfit != null ? basis.Outfit : basis.IsUndefined("outfit") ? JsValue.Undefined : (object)null;
            BodyInputs spread = BodyInputs.JsWith(BodyInputs.JsSpread(basis, changes), ("outfit", outfit));
            BodyInputs inputs = Bodies.NormaliseInputs(t, BodyInputsClone.Of(spread));
            return (new RosterEntry(key, title, inputs), basis);
        }

        /// <summary>
        /// roster.js:169 unitNamed({ base, ...entry }): under its unit's name (UNIT_NAMES[key]) where it has one, `{ ...entry, title: unit,
        /// inputs: { ...entry.inputs, name: unit } }`; else the entry. (:172 `base.name = unit`: not done, see the head.)
        /// </summary>
        internal static RosterEntry UnitNamed(RosterTables tables, (RosterEntry Entry, BodyInputs Base) made)
        {
            RosterEntry entry = made.Entry;
            string unit = tables.UnitNames[entry.Key];
            if (string.IsNullOrEmpty(unit)) return entry;
            return new RosterEntry(entry.Key, unit, BodyInputs.JsWith(entry.Inputs, ("name", unit)));
        }
    }
}
