using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Game.Modes;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// The one place that says how units, armour, helms, arm guards, ways to fight and weapons are grouped wherever one is picked: units and armour by people, weapons by
    /// class. What each entry is, is the content's own (Rosters, CustomBattles); a screen asks for the list of what it offers and draws it (PickView), and holds no group.
    /// </summary>
    public sealed class PickBook
    {
        private static readonly ConditionalWeakTable<GameContent, PickBook> Books = new ConditionalWeakTable<GameContent, PickBook>();

        private readonly GameContent _content;
        private readonly Rosters _rosters;
        private readonly PickRule _units, _armour, _weapons, _styles;
        private readonly Dictionary<string, PickEntry> _unitById = new Dictionary<string, PickEntry>(), _armourById = new Dictionary<string, PickEntry>(), _weaponById = new Dictionary<string, PickEntry>();

        public static PickBook Of(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            return Books.GetValue(content, c => new PickBook(c));
        }

        private PickBook(GameContent content)
        {
            _content = content;
            _rosters = content.Rosters;
            List<RosterOption> polities = Options(_rosters.PolityKeys, key => new RosterOption(key, null, _rosters.PolityLabel(key), Region(key)));
            // (a region's peoples together, the regions in the content's order)
            var places = new List<string>(content.Factions.RegionKeys);
            var ordered = new List<RosterOption>();
            foreach (string region in places) ordered.AddRange(polities.FindAll(o => content.Factions.Polities[o.Value]["region"].Text() == region));
            foreach (RosterOption polity in polities) if (!ordered.Contains(polity)) ordered.Add(polity);
            var options = new Dictionary<string, IReadOnlyList<RosterOption>>
            {
                ["faction"] = ordered,
                ["people"] = Options(_rosters.PeopleKeys, key => new RosterOption(key, null, _rosters.PeopleLabel(key))),
                ["tier"] = Options(_rosters.ArmourTiers, key => new RosterOption(key, ArmourCard.TierWords(key), null)),
                ["kind"] = Options(Rosters.WeaponRosterKinds, key => new RosterOption(key, WeaponCard.KindWords(key), null)),
                ["era"] = Options(UnitRosterView.EraOrder, key => new RosterOption(key, "roster.armour.era." + key, null)),
                ["source"] = Options(new[] { "fighter", "army" }, key => new RosterOption(key, "roster.units.source." + key, null)),
                ["type"] = Options(Rosters.UnitTypes, key => new RosterOption(key, "roster.units.type." + key, null)),
            };
            var arms = new List<RosterOption>(options["kind"]) { new RosterOption("bare", "builder.kind.bare", null) };
            options["arm"] = arms;
            _units = new PickRule("faction", new[] { "source", "type", "arm" }, options);
            _armour = new PickRule("people", new[] { "tier" }, options);
            _weapons = new PickRule("kind", new[] { "era" }, options);
            _styles = new PickRule("people", new[] { "arm" }, options);

            foreach (UnitEntry unit in _rosters.Units())
            {
                string[] name = unit.Name;
                string style = _rosters.StyleLabel(unit.Style);
                Add(_unitById, new PickEntry(unit.Id, UnitBy(unit.Faction, unit.Source, unit.Type, unit.Style), strings => Joined(strings, name), strings => strings.Name(style),
                    unit.Source == "fighter" ? unit.Id : PortraitIndex.RankKey(unit.Id)));
            }
            foreach (ArmourEntry armour in _rosters.Armour())
            {
                string name = armour.Name, tier = ArmourCard.TierWords(armour.Tier);
                double kg = armour.Kg;
                Add(_armourById, new PickEntry(armour.Id, ArmourBy(armour.Faction, armour.Tier), strings => strings.Name(name), strings => strings.T(tier) + Weight(kg), PortraitIndex.SetKey(armour.Kind, armour.Key)));
            }
            foreach (WeaponEntry weapon in _rosters.Weapons())
            {
                string name = weapon.Name, hands = weapon.Hands;
                double kg = weapon.Kg;
                Add(_weaponById, new PickEntry(weapon.Id, new Dictionary<string, string> { ["kind"] = weapon.Kind, ["era"] = weapon.Era }, strings => strings.Name(name),
                    strings => (string.IsNullOrEmpty(hands) ? "" : strings.T("roster.weapons.hands." + hands)) + Weight(kg)));
            }
        }

        private static void Add(Dictionary<string, PickEntry> into, PickEntry entry) => into[entry.Id] = entry;

        private static List<RosterOption> Options(IEnumerable<string> keys, Func<string, RosterOption> make)
        {
            var list = new List<RosterOption>();
            foreach (string key in keys) list.Add(make(key));
            return list;
        }

        private string Region(string polity) => _content.Factions.Regions[_content.Factions.Polities[polity]["region"].Text()]["label"].Text();

        private static string Joined(Strings strings, string[] parts)
        {
            var words = new string[parts.Length];
            for (int i = 0; i < parts.Length; i++) words[i] = strings.Name(parts[i]);
            return string.Join(" · ", words);
        }

        private static string Weight(double kg) => kg >= 0.05 ? "  ·  " + kg.ToString(kg < 10 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + " kg" : "";

        private Dictionary<string, string> UnitBy(string faction, string source, string type, string style) =>
            new Dictionary<string, string> { ["faction"] = faction, ["source"] = source, ["type"] = type, ["arm"] = ArmOf(style) };

        private static Dictionary<string, string> ArmourBy(string people, string tier) => new Dictionary<string, string> { ["people"] = people, ["tier"] = tier };

        private string ArmOf(string style)
        {
            string weapon = style != null && _rosters.T.Moves.Styles.TryGetValue(style, out var spec) ? spec.Weapon : null;
            return weapon != null && _rosters.T.Weapons.Weapons.ContainsKey(weapon) ? _rosters.WeaponRosterKind(weapon) : "bare";
        }

        private static PickList Only(PickRule rule, Dictionary<string, PickEntry> all, Func<string, bool> offered)
        {
            var entries = new List<PickEntry>();
            foreach (KeyValuePair<string, PickEntry> each in all) if (offered == null || offered(each.Key)) entries.Add(each.Value);
            return rule.List(entries);
        }

        // ---- the lists --------------------------------------------------------------------------------------------------------------------------

        /// <summary>The unit roster's units, by people (those <paramref name="offered"/>; null: all). The ids are the roster's.</summary>
        public PickList Units(Func<string, bool> offered = null) => Only(_units, _unitById, offered);

        /// <summary>The armour roster's sets, by people. The ids are "kind/key".</summary>
        public PickList Armour(Func<string, bool> offered = null) => Only(_armour, _armourById, offered);

        /// <summary>The weapons and shields, by class. The ids are the weapon roster's.</summary>
        public PickList Weapons(Func<string, bool> offered = null) => Only(_weapons, _weaponById, offered);

        /// <summary>The units a side may field, by the people each is of.</summary>
        internal PickList Side(IReadOnlyList<SetupUnit> units)
        {
            var entries = new List<PickEntry>();
            foreach (SetupUnit unit in units)
            {
                string[] name = (unit.Label ?? unit.Id ?? "").Split(new[] { " · " }, StringSplitOptions.None);
                double cost = _content.UnitCost(unit);
                string type = unit.Shoots ? "missile" : unit.Mounted ? "horse" : "foot";
                string style = unit.Style ?? (unit.Warrior != null ? _content.Roster.CardByKey(unit.Warrior)?.Inputs.Style : null);
                entries.Add(new PickEntry(unit.Id, UnitBy(_content.Factions.PolityKey(unit.Faction), string.IsNullOrEmpty(unit.Army) ? "fighter" : "army", type, style),
                    strings => Joined(strings, name), strings => cost.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " " + strings.T("muster.ozUnit"), UnitOption.PortraitOf(unit)));
            }
            return _units.List(entries);
        }

        /// <summary>The helms, or the arm guards, of the creator's slot, by the people whose they are.</summary>
        internal PickList Slot(IReadOnlyList<CreatorGroup> tiers)
        {
            var entries = new List<PickEntry>();
            foreach (CreatorGroup tier in tiers)
                foreach (CreatorChoice choice in tier.Choices)
                {
                    string name = choice.Name, words = "builder.tier." + tier.Key;
                    double kg = choice.Kg;
                    entries.Add(new PickEntry(choice.Key, ArmourBy(choice.People, tier.Key), strings => strings.Name(name), strings => strings.T(words) + Weight(kg)));
                }
            return _armour.List(entries);
        }

        /// <summary>The ways to fight, by the people whose each is.</summary>
        internal PickList Styles(IReadOnlyList<CreatorGroup> peoples)
        {
            var entries = new List<PickEntry>();
            foreach (CreatorGroup people in peoples)
                foreach (CreatorChoice style in people.Choices)
                {
                    string name = style.Name, weapon = _rosters.StyleWeaponLabel(style.Key);
                    entries.Add(new PickEntry(style.Key, new Dictionary<string, string> { ["people"] = people.Key, ["arm"] = ArmOf(style.Key) }, strings => strings.Name(name), strings => weapon == null ? "" : strings.Name(weapon)));
                }
            return _styles.List(entries);
        }

        /// <summary>Fighters of the player's own (a name and the people he is of), by people.</summary>
        internal PickList Kept(IEnumerable<(string Name, string Faction)> fighters)
        {
            var entries = new List<PickEntry>();
            foreach ((string name, string faction) in fighters)
                entries.Add(new PickEntry(name, UnitBy(_content.Factions.PolityKey(faction), "fighter", null, null), strings => strings.Name(name)));
            return _units.List(entries);
        }
    }
}
