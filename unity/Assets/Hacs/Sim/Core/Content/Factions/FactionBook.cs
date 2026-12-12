// src/factions.js (slice B6c), line for line: the regions and factions' functions over the module's data (FactionsTables, gen-factions.mjs),
// and the four maps the module works out once when it loads (:385-394 cardPolity, plainHome, firstHome; :411 armyPolity), worked out here
// the same way when the class is made. outfits.js factionOf (polityOfMan's last resort) is Gear's Outfits.FactionOf, over the memos handed in.
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;


namespace Hacs.Content
{
    /// <summary>A faction's fighter (factions.js:380 politySlots): `{ key, unit, polity, period, look }`, `look` null where the faction gives none.</summary>
    public sealed class PolitySlot
    {
        public string Key;
        public string Unit;
        public string Polity;
        public string Period;
        /// <summary>`spec.looks?.[unit] ?? null`: the faction's look of the unit (`{ name, design, theme }`), null for none.</summary>
        public DataNode Look;
    }

    /// <summary>
    /// src/factions.js as loaded: POLITIES and the regions, and its functions. (Named FactionBook, not Factions: the engine's Gear/OutfitsTables
    /// holds a member `Factions`, and no engine file may name a Content type: ArchitectureTests.EngineNeverNamesContent.)
    /// </summary>
    public sealed class FactionBook
    {
        private readonly Tables _t;
        private readonly DataNode _d;
        private readonly List<string> _polityKeys = new List<string>();
        private readonly List<string> _regionKeys = new List<string>();
        private readonly OrderedMap<string, string> _cardPolity = new OrderedMap<string, string>();
        private readonly OrderedMap<string, string> _plainHome = new OrderedMap<string, string>();
        private readonly OrderedMap<string, string> _firstHome = new OrderedMap<string, string>();
        private readonly OrderedMap<string, string> _armyPolity = new OrderedMap<string, string>();

        public FactionBook(Tables t, FactionsTables tables)
        {
            _t = t;
            _d = tables.Tables;
            for (int i = 0; i < _d["POLITY_KEYS"].Count; i++) _polityKeys.Add(_d["POLITY_KEYS"][i].Text());
            for (int i = 0; i < _d["REGION_KEYS"].Count; i++) _regionKeys.Add(_d["REGION_KEYS"][i].Text());
            // :385-394 each card key's faction, and each unit's own faction (the first that lists him in his own look, else the first at all).
            for (int p = 0; p < _polityKeys.Count; p++)
            {
                string polity = _polityKeys[p];
                List<PolitySlot> slots = PolitySlots(polity);
                for (int s = 0; s < slots.Count; s++)
                {
                    PolitySlot slot = slots[s];
                    _cardPolity[slot.Key] = polity;
                    if (slot.Look == null && !_plainHome.ContainsKey(slot.Unit)) _plainHome[slot.Unit] = polity;
                    if (!_firstHome.ContainsKey(slot.Unit)) _firstHome[slot.Unit] = polity;
                }
            }
            // :411-412 each army's faction (the first whose periods draw on it).
            for (int p = 0; p < _polityKeys.Count; p++)
            {
                List<string> entries = PolityArmies(_polityKeys[p]);
                for (int e = 0; e < entries.Count; e++) if (!_armyPolity.ContainsKey(entries[e])) _armyPolity[entries[e]] = _polityKeys[p];
            }
        }

        /// <summary>POLITIES (:60), as the module holds it.</summary>
        public DataNode Polities => _d["POLITIES"];

        /// <summary>FACTION_REGIONS (:40).</summary>
        public DataNode Regions => _d["FACTION_REGIONS"];

        /// <summary>FACTION_ALIASES (:359).</summary>
        public DataNode Aliases => _d["FACTION_ALIASES"];

        /// <summary>REGION_ALIASES (:53).</summary>
        public DataNode RegionAliases => _d["REGION_ALIASES"];

        /// <summary>POLITY_KEYS (:353): POLITIES' keys in order.</summary>
        public IReadOnlyList<string> PolityKeys => _polityKeys;

        /// <summary>REGION_KEYS (:50).</summary>
        public IReadOnlyList<string> RegionKeys => _regionKeys;

        /// <summary>`POLITIES[key]`: the faction's spec, null where there is none.</summary>
        public DataNode Polity(string key) => key != null && Polities.Has(key) ? Polities[key] : null;

        /// <summary>:56 regionKey(key): the region a key names, itself or what an old key stands for now; null for neither.</summary>
        public string RegionKey(string key)
        {
            if (key != null && Regions.Has(key)) return key;
            return key != null && RegionAliases.Has(key) ? RegionAliases[key].Text() : null;
        }

        /// <summary>:362 polityKey(key): the faction a key names, itself or what an old key stands for now; null for a key that is neither.</summary>
        public string PolityKey(string key)
        {
            if (key != null && Polities.Has(key)) return key;
            return key != null && Aliases.Has(key) ? Aliases[key].Text() : null;
        }

        /// <summary>:368 politiesIn(region): a region's factions, in the table's order.</summary>
        public List<string> PolitiesIn(string region)
        {
            var keys = new List<string>();
            for (int i = 0; i < _polityKeys.Count; i++) if (Polities[_polityKeys[i]]["region"].Text() == region) keys.Add(_polityKeys[i]);
            return keys;
        }

        /// <summary>:371 factionRegionOf(key): `POLITIES[polityKey(key)]?.region ?? null`.</summary>
        public string FactionRegionOf(string key) => Polity(PolityKey(key))?["region"].Text();

        /// <summary>:374 cardKeyOf(unit, polity): `unit@faction` where the faction gives it a look of its own, else the unit's own key.</summary>
        public string CardKeyOf(string unit, string polity) => LookOf(polity, unit) != null ? unit + "@" + polity : unit;

        /// <summary>`POLITIES[polity]?.looks?.[unit]`, null where none.</summary>
        public DataNode LookOf(string polity, string unit)
        {
            DataNode spec = Polity(polity);
            if (spec == null || !spec.Has("looks") || unit == null || !spec["looks"].Has(unit)) return null;
            return spec["looks"][unit];
        }

        /// <summary>:377 politySlots(polity): a faction's fighters, `{ key (its card's), unit, polity, period, look }` each, in its periods' order.</summary>
        public List<PolitySlot> PolitySlots(string polity)
        {
            var slots = new List<PolitySlot>();
            DataNode spec = Polity(polity);
            if (spec == null) return slots;
            DataNode periods = spec["periods"];
            for (int p = 0; p < periods.Count; p++)
            {
                DataNode period = periods[p];
                if (!period.Has("units")) continue; // `period.units ?? []`
                DataNode units = period["units"];
                for (int u = 0; u < units.Count; u++)
                {
                    string unit = units[u].Text();
                    slots.Add(new PolitySlot { Key = CardKeyOf(unit, polity), Unit = unit, Polity = polity, Period = period["key"].Text(), Look = LookOf(polity, unit) });
                }
            }
            return slots;
        }

        /// <summary>:397 homePolityOf(unit): the faction that lists him in his own look, else the first that lists him; null for none.</summary>
        public string HomePolityOf(string unit)
        {
            if (unit != null && _plainHome.TryGetValue(unit, out string plain)) return plain;
            return unit != null && _firstHome.TryGetValue(unit, out string first) ? first : null;
        }

        /// <summary>:400 polityOfCard(key): the faction of a card key (`unit@faction`, or a unit's own key: his home faction's).</summary>
        public string PolityOfCard(string key)
        {
            if (key != null && _cardPolity.TryGetValue(key, out string polity)) return polity;
            return HomePolityOf((key ?? "undefined").Split('@')[0]);
        }

        /// <summary>:403 polityArmies(polity): a faction's period armies' entries, 'army' or 'army.rank' (every period's, once each).</summary>
        public List<string> PolityArmies(string polity)
        {
            var entries = new List<string>();
            DataNode spec = Polity(polity);
            if (spec == null) return entries;
            DataNode periods = spec["periods"];
            for (int p = 0; p < periods.Count; p++)
            {
                if (!periods[p].Has("armies")) continue;
                DataNode armies = periods[p]["armies"];
                for (int a = 0; a < armies.Count; a++) if (!entries.Contains(armies[a].Text())) entries.Add(armies[a].Text());
            }
            return entries;
        }

        /// <summary>:408 armyTakes(entry, army, rank): whether an army entry ('army' or 'army.rank') takes this rank of this army.</summary>
        public static bool ArmyTakes(string entry, string army, string rank) => entry == army || entry == army + "." + rank;

        /// <summary>:415 polityOfArmy(army, rank): the faction an army's rank is of (the first whose periods draw on it), null for none.</summary>
        public string PolityOfArmy(string army, string rank)
        {
            if (_armyPolity.TryGetValue(army + "." + rank, out string polity)) return polity;
            return army != null && _armyPolity.TryGetValue(army, out string whole) ? whole : null;
        }

        /// <summary>
        /// :422 polityOfMan(inputs): the faction a man is of: the one he was raised for (`polity`), else his card's (`rosterKey`), else his rank's
        /// army's (`rankUnit` "army.rank.style"), else the faction his kit's people stand for now (outfits.js factionOf, through FACTION_ALIASES).
        /// </summary>
        public string PolityOfMan(MemoTables memo, BodyInputs inputs)
        {
            if (inputs == null) return null;
            if (inputs.Polity != null && Polities.Has(inputs.Polity)) return inputs.Polity;
            if (!string.IsNullOrEmpty(inputs.RosterKey))
            {
                string polity = PolityOfCard(inputs.RosterKey);
                if (polity != null) return polity;
            }
            if (!string.IsNullOrEmpty(inputs.RankUnit))
            {
                string[] parts = inputs.RankUnit.Split('.');
                string polity = PolityOfArmy(parts[0], parts.Length > 1 ? parts[1] : "undefined");
                if (polity != null) return polity;
            }
            return PolityKey(Outfits.FactionOf(_t, memo, inputs));
        }

        /// <summary>:438 pricesOfPeople(people): `POLITIES[polityKey(people)]?.prices ?? null`.</summary>
        public string PricesOfPeople(string people) => Polity(PolityKey(people))?["prices"].Text();
    }
}
