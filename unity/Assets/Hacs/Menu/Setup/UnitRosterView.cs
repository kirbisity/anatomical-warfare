using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Game.Host;
using Hacs.Game.Modes;

namespace Hacs.Menu.Setup
{
    /// <summary>A unit's card (unitroster.js entries, unitrosterview.js): what the compact and the full card show, in plain data.</summary>
    public sealed class UnitCard : RosterEntry
    {
        /// <summary>'fighter' or 'army'.</summary>
        public string Source;
        /// <summary>His name's parts (a rank's two parts, the rank and its style), kept English in the data: each is put in the language in force and they are joined by ' · '.</summary>
        public string[] NameParts;
        public string Faction, FactionLabel, Era, Type, Style, StyleLabel, StyleWeaponLabel, WornLabel;
        /// <summary>His faction's period's name and years (null for either); null where the faction has no such period.</summary>
        public string PeriodLabel, PeriodYears;
        public bool HasPeriod;
        /// <summary>His kit (unitroster.js unitKit): his armour's set name, his weapons by slot and his shield, kept English in the data.</summary>
        public string KitArmour, KitShield;
        public List<string> KitWeapons = new List<string>();
        public double? Rating;
        /// <summary>The price as the roster shows it (armourroster.js priceText), silver oz for a season.</summary>
        public string Price;
        /// <summary>His description: his note (unitnotes.js), else his legend's line, else his style's note (stylenotes.js); null for none.</summary>
        public Localized? Blurb;
        /// <summary>The portrait's key in the sheets: the fighter's card key, or the army rank's `rank:army/rank`.</summary>
        public string PortraitKey;

        public string TypeKey => "roster.units.type." + Type;
        public string EraKey => "roster.armour.era." + Era;

        /// <summary>unitrosterview.js unitName: his name in the language in force, a rank's parts each looked up and joined.</summary>
        public string DisplayName(Strings strings)
        {
            var parts = new string[NameParts.Length];
            for (int i = 0; i < parts.Length; i++) parts[i] = strings.Name(NameParts[i]);
            return string.Join(" · ", parts);
        }

        /// <summary>roster.js lineShown: how he fights and what he wears: his style's name (and its weapon's where that is not the style's own) and his kit's name past its dash, left off when the style already says it.</summary>
        public string Line(Strings strings)
        {
            string style = strings.Name(StyleLabel) + (StyleWeaponLabel != null ? " · " + strings.Name(StyleWeaponLabel) : "");
            string worn = null;
            if (!string.IsNullOrEmpty(WornLabel) && !(StyleLabel != null && WornLabel.StartsWith(StyleLabel, StringComparison.Ordinal)))
            {
                if (strings.Lang == Lang.En)
                {
                    int dash = WornLabel.LastIndexOf(" — ", StringComparison.Ordinal);
                    worn = dash >= 0 ? WornLabel.Substring(dash + 3) : WornLabel;
                }
                else
                {
                    string[] tail = strings.Name(WornLabel).Split(new[] { "——" }, StringSplitOptions.None);
                    worn = tail[tail.Length - 1];
                }
            }
            return worn != null && worn.Length > 0 ? style + " · " + worn : style;
        }

        /// <summary>unitrosterview.js unitPeriodWords: his period's name and years, else the era's words.</summary>
        public string PeriodWords(Strings strings) =>
            HasPeriod ? strings.Name(PeriodLabel) + (string.IsNullOrEmpty(PeriodYears) ? "" : " " + strings.Years(PeriodYears)) : strings.T(EraKey);
    }

    /// <summary>The unit roster page (unitrosterview.js over unitroster.js): every fighter and every Battle Mode rank, filtered by source, faction, period and type.</summary>
    public static class UnitRosterView
    {
        // unitrosterview.js ERA_ORDER
        private static readonly string[] EraOrder = { "ancient", "medieval", "eastAsia", "qing", "industrial", "modern" };

        /// <summary>The whole roster; <paramref name="notes"/>: the notes the descriptions come from (RosterNotes.None: cards without them).</summary>
        public static RosterView<UnitCard> Of(GameContent content, RosterNotes notes)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (notes == null) throw new ArgumentNullException(nameof(notes));
            Rosters rosters = content.Rosters;
            var cards = new List<UnitCard>();
            foreach (UnitEntry entry in rosters.Units())
            {
                string[] period = rosters.PeriodWords(entry.Faction, entry.Period);
                var card = new UnitCard
                {
                    Id = entry.Id, Source = entry.Source, NameParts = entry.Name, Faction = entry.Faction, FactionLabel = rosters.PolityLabel(entry.Faction), Era = entry.Era,
                    Type = entry.Type, Style = entry.Style, StyleLabel = rosters.StyleLabel(entry.Style), StyleWeaponLabel = rosters.StyleWeaponLabel(entry.Style),
                    WornLabel = rosters.OutfitLabel(entry.Inputs.Outfit?.Kind), HasPeriod = period != null, PeriodLabel = period?[0], PeriodYears = period?[1],
                    KitArmour = string.IsNullOrEmpty(entry.Kit.Armour) ? null : entry.Kit.Armour, Rating = entry.Rating, Price = Rosters.PriceText(entry.Price),
                    PortraitKey = entry.Source == "fighter" ? entry.Id : PortraitIndex.RankKey(entry.Id),
                };
                foreach (string weapon in entry.Kit.Weapons) card.KitWeapons.Add(rosters.WeaponLabel(weapon));
                if (!string.IsNullOrEmpty(entry.Kit.Shield)) card.KitShield = rosters.ShieldLabel(entry.Kit.Shield);
                card.Blurb = Blurb(entry, notes);
                card.Filters["source"] = entry.Source;
                card.Filters["faction"] = entry.Faction;
                card.Filters["era"] = entry.Era;
                card.Filters["type"] = entry.Type;
                cards.Add(card);
            }
            var sources = new List<RosterOption>();
            foreach (string source in new[] { "fighter", "army" }) sources.Add(new RosterOption(source, "roster.units.source." + source, null));
            var factions = new List<RosterOption>();
            foreach (string faction in RosterView<UnitCard>.Held(cards, "faction", rosters.PolityKeys)) factions.Add(new RosterOption(faction, null, rosters.PolityLabel(faction)));
            var eras = new List<RosterOption>();
            foreach (string era in RosterView<UnitCard>.Held(cards, "era", EraOrder)) eras.Add(new RosterOption(era, "roster.armour.era." + era, null));
            var types = new List<RosterOption>();
            foreach (string type in Rosters.UnitTypes) types.Add(new RosterOption(type, "roster.units.type." + type, null));
            return new RosterView<UnitCard>(cards, new[]
            {
                new RosterFilter("source", "roster.units.source", sources), new RosterFilter("faction", "roster.units.faction", factions),
                new RosterFilter("era", "roster.units.period", eras), new RosterFilter("type", "roster.units.type", types),
            });
        }

        /// <summary>unitrosterview.js unitBlurb: his note, else his legend's line, else his style's note.</summary>
        private static Localized? Blurb(UnitEntry entry, RosterNotes notes)
        {
            Localized? note = notes.Unit(entry.Id);
            if (note.HasValue) return note;
            if (entry.Legend != null && entry.Legend.IsObject && entry.Legend.Has("line"))
            {
                var line = entry.Legend["line"];
                if (line.IsObject) return new Localized(line.Has("en") ? line["en"].Text() : null, line.Has("zh") ? line["zh"].Text() : null);
                if (line.IsString) return new Localized(line.Text(), line.Text());
            }
            return notes.Style(entry.Style);
        }
    }
}
