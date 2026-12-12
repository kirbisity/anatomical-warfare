// src/unitroster.js (lane E-MODES): every fighter the factions field (roster.js CARDS) and every rank of the factions' period armies that
// Battle Mode's setup offers as a unit (custombattle.js customUnitsOf), each with his faction and period, his type, his kit, his rating
// (roster.js ratingOf) and what one of him cost for a season (armycost.js manCost's total).
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Modes
{
    /// <summary>A unit's kit (unitroster.js unitKit): his armour's set name, his weapons by slot, his style's shield.</summary>
    public sealed class UnitKit
    {
        public string Armour;
        public List<string> Weapons;
        public string Shield;
    }

    /// <summary>A unit roster entry (unitroster.js unitRoster's).</summary>
    public sealed class UnitEntry
    {
        /// <summary>A card key, or 'army.rank.style'.</summary>
        public string Id;
        /// <summary>'fighter' | 'army'.</summary>
        public string Source;
        /// <summary>A card's title (one part), or a rank's label split on ' · ' ([rank, style] where the rank fights in several).</summary>
        public string[] Name;
        public string Faction, Period, Line, Era, Type, Style;
        public DataNode Legend;
        public BodyInputs Inputs;
        public UnitKit Kit;
        /// <summary>roster.js ratingOf, or null.</summary>
        public double? Rating;
        /// <summary>Silver oz PPP for a season (manCost's total).</summary>
        public double Price;
        /// <summary>unitnotes.js unitNote(id): not in the content pack yet, null (needs/e-modes.md).</summary>
        public object Note;
    }

    public sealed partial class Rosters
    {
        /// <summary>unitroster.js:19 UNIT_TYPES: the roster's types of unit, in its filter's order.</summary>
        public static string[] UnitTypes => new string[] { "foot", "horse", "missile" };

        private List<UnitEntry> _units;

        /// <summary>unitroster.js:22 unitType(inputs): missile if his style shoots, else horse if he rides, else foot.</summary>
        public string UnitType(BodyInputs inputs) => Style(inputs.Style)?.Ranged != null ? "missile" : HorsesFns.IsMounted(T, Memo, inputs) ? "horse" : "foot";

        /// <summary>unitroster.js:25 unitKit(inputs).</summary>
        private UnitKit KitOf(BodyInputs inputs)
        {
            OutfitWorn worn = Outfits.OutfitOf(T, Memo, inputs);
            IReadOnlyList<OutfitSet> sets = Outfits.OutfitSets(T, Memo, worn.Kind);
            OutfitSet set = null;
            for (int i = 0; i < sets.Count && set == null; i++) if (sets[i].Key == worn.SetKey) set = sets[i];
            ArmsBySlot arms = Loadout.ResolveArms(T, T.Moves, inputs);
            var weapons = new List<string>(3);
            string[] slots = { arms.First, arms.Second, arms.Third };
            for (int i = 0; i < slots.Length; i++) if (!string.IsNullOrEmpty(slots[i])) weapons.Add(slots[i]);
            string shield = Style(inputs.Style)?.Shield;
            return new UnitKit { Armour = set?.Name ?? worn.Spec.Label, Weapons = weapons, Shield = shield };
        }

        /// <summary>unitroster.js:33 unitEntry(...): a unit's entry from his inputs.</summary>
        private UnitEntry UnitOf(string id, string source, string[] name, string faction, string period, string line, DataNode legend, BodyInputs inputs) => new UnitEntry
        {
            Id = id, Source = source, Name = name, Faction = faction, Period = period, Line = line, Legend = legend, Inputs = inputs, Era = Cost.EraOf(Memo, inputs),
            Type = UnitType(inputs), Style = inputs.Style, Kit = KitOf(inputs), Rating = Roster.RatingOf(inputs), Price = Cost.ManCostOf(Memo, inputs).Total, Note = null,
        };

        /// <summary>
        /// A one-on-one roster warrior (roster.js WARRIORS) as a unit entry, as unitEntry makes one (source 'warrior'): the game host's bench takes
        /// a warrior's key too (the menu's Test bench request names one), which the web's unit roster does not list (lane INT-1).
        /// </summary>
        public UnitEntry WarriorUnit(RosterCard warrior) =>
            UnitOf(warrior.Key, "warrior", new[] { warrior.Title }, warrior.Faction, null, warrior.Line, warrior.Legend, warrior.Inputs);

        /// <summary>unitroster.js:41 rankPeriod(faction, army, rank): the period whose armies take this rank, or null.</summary>
        private string RankPeriod(string faction, string army, string rank)
        {
            DataNode polity = Factions.Polity(faction);
            if (polity == null) return null;
            DataNode periods = polity["periods"];
            for (int p = 0; p < periods.Count; p++)
            {
                if (!periods[p].Has("armies")) continue;
                DataNode armies = periods[p]["armies"];
                for (int a = 0; a < armies.Count; a++) if (FactionBook.ArmyTakes(armies[a].Text(), army, rank)) return periods[p]["key"].Text();
            }
            return null;
        }

        /// <summary>
        /// unitroster.js:52 unitRoster(): the factions' fighters (CARDS order), then the period armies' ranks (Battle Mode's factions in order, each
        /// rank once, under the first faction that fields it).
        /// </summary>
        public IReadOnlyList<UnitEntry> Units()
        {
            if (_units != null) return _units;
            var entries = new List<UnitEntry>();
            var seen = new OrderedSet<string>();
            IReadOnlyList<RosterCard> cards = Roster.Cards;
            for (int i = 0; i < cards.Count; i++)
            {
                RosterCard card = cards[i];
                entries.Add(UnitOf(card.Key, "fighter", new[] { card.Title }, card.Faction, card.Period, card.Line, card.Legend, card.Inputs));
                seen.Add(card.Key);
            }
            List<CustomFaction> factions = Custom.CustomFactions();
            for (int f = 0; f < factions.Count; f++)
            {
                string key = factions[f].Key;
                List<SetupUnit> units = Custom.CustomUnitsOf(key);
                for (int u = 0; u < units.Count; u++)
                {
                    SetupUnit unit = units[u];
                    if (string.IsNullOrEmpty(unit.Army) || seen.Contains(unit.Id)) continue;
                    seen.Add(unit.Id);
                    entries.Add(UnitOf(unit.Id, "army", unit.Label.Split(new[] { " · " }, System.StringSplitOptions.None), key, RankPeriod(key, unit.Army, unit.Rank), null, null, unit.MakeAt(0)));
                }
            }
            _units = entries;
            return _units;
        }
    }
}
