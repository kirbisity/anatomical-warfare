using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Game.Host;
using Hacs.Game.Modes;

namespace Hacs.Menu.Setup
{
    /// <summary>One blow's harm in a weapon's table (weapons.js `harm.swing` / `harm.thrust`): the share of each kind of harm, null (shown as a dash) where there is none.</summary>
    public sealed class BlowHarm
    {
        /// <summary>'swing' or 'thrust' (the UI string `roster.weapons.<blow>`).</summary>
        public readonly string Blow;
        public readonly double? Cut, Pierce, Blunt;

        public BlowHarm(string blow, double? cut, double? pierce, double? blunt)
        {
            Blow = blow;
            Cut = cut;
            Pierce = pierce;
            Blunt = blunt;
        }

        /// <summary>weaponrosterview.js: a figure to two places, a dash where it is nothing.</summary>
        public static string Text(double? figure) => figure.HasValue && figure.Value != 0 && !double.IsNaN(figure.Value) ? figure.Value.ToString("F2", CultureInfo.InvariantCulture) : "–";
    }

    /// <summary>A weapon's or shield's card (weaponroster.js entries, weaponrosterview.js): what the compact and the full card show, in plain data.</summary>
    public sealed class WeaponCard : RosterEntry
    {
        public string Key, Name, Kind, Faction, FactionLabel, Era, Hands;
        public bool Shield;
        public double Kg, Length;
        public double? Reach, Rounds, Reload;
        /// <summary>The price as the roster shows it (armourroster.js priceText), silver oz.</summary>
        public string Price;
        /// <summary>The name of each style that fights with it (kept English in the data).</summary>
        public List<string> Styles = new List<string>();
        /// <summary>Its description: the note of the style that fights with it (stylenotes.js), in both languages; null where the style has none.</summary>
        public Localized? Blurb;
        /// <summary>The swing's and the thrust's harm, those it has (weapons.js `harm`).</summary>
        public List<BlowHarm> Harm = new List<BlowHarm>();

        /// <summary>The UI string of the kind's name (weaponrosterview.js weaponKindName).</summary>
        public string KindKey => KindWords(Kind);

        public static string KindWords(string kind) => kind == "shield" ? "roster.weapons.kind.shield" : "builder.kind." + kind;

        /// <summary>The icon of the kind's glyph (weaponrosterview.js WEAPON_GLYPHS).</summary>
        public string Glyph
        {
            get
            {
                switch (Kind)
                {
                    case "sword": return "blade";
                    case "polearm": return "spear";
                    case "blunt": return "axe";
                    case "bow": return "bow";
                    case "firearm": return "gun";
                    default: return "shield";
                }
            }
        }

        public string LengthText => Length.ToString("F2", CultureInfo.InvariantCulture);
        public string ReachText => Reach.HasValue && Reach.Value != 0 ? Reach.Value.ToString("F2", CultureInfo.InvariantCulture) : null;
        /// <summary>The shots and the reload's seconds as numbers in the text (roster.weapons.rounds); null where it does not shoot.</summary>
        public string RoundsText => Rounds.HasValue && Rounds.Value != 0 ? Rounds.Value.ToString("0.###", CultureInfo.InvariantCulture) : null;
        public string ReloadText => Reload.HasValue ? Reload.Value.ToString("0.###", CultureInfo.InvariantCulture) : "0";
        public string KgText => Kg.ToString(Kg < 10 ? "F2" : "F1", CultureInfo.InvariantCulture);
    }

    /// <summary>The weapon roster page (weaponrosterview.js over weaponroster.js): every weapon and shield the builders offer, filtered by kind and people.</summary>
    public static class WeaponRosterView
    {
        /// <summary>The whole roster; <paramref name="notes"/>: the style notes the descriptions come from (RosterNotes.None: cards without them).</summary>
        public static RosterView<WeaponCard> Of(GameContent content, RosterNotes notes) => Of(content, notes, null);

        /// <summary>The roster of the weapons whose ids are in <paramref name="only"/> (null: all), as the picker's `only` has it.</summary>
        public static RosterView<WeaponCard> Of(GameContent content, RosterNotes notes, ICollection<string> only)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (notes == null) throw new ArgumentNullException(nameof(notes));
            Rosters rosters = content.Rosters;
            var cards = new List<WeaponCard>();
            foreach (WeaponEntry entry in rosters.Weapons())
            {
                if (only != null && !only.Contains(entry.Id)) continue;
                var card = new WeaponCard
                {
                    Id = entry.Id, Key = entry.Key, Name = entry.Name, Kind = entry.Kind, Faction = entry.Faction, FactionLabel = rosters.PeopleLabel(entry.Faction), Era = entry.Era,
                    Hands = entry.Hands, Shield = entry.Shield, Kg = entry.Kg, Length = entry.Length, Reach = entry.Reach, Rounds = entry.Rounds, Reload = entry.Reload,
                    Price = Rosters.PriceText(entry.Price), Blurb = Blurb(entry, notes),
                };
                foreach (string style in entry.Styles) card.Styles.Add(rosters.StyleLabel(style));
                if (entry.Harm != null)
                {
                    // (`['swing', 'thrust'].filter((blow) => harm?.[blow])`: a blow the weapon has)
                    if (entry.Harm.Swing != null) card.Harm.Add(new BlowHarm("swing", entry.Harm.Swing.Cut, entry.Harm.Swing.Pierce, entry.Harm.Swing.Blunt));
                    if (entry.Harm.Thrust != null) card.Harm.Add(new BlowHarm("thrust", entry.Harm.Thrust.Cut, entry.Harm.Thrust.Pierce, entry.Harm.Thrust.Blunt));
                }
                card.Filters["kind"] = entry.Kind;
                card.Filters["people"] = entry.Faction;
                cards.Add(card);
            }
            var kinds = new List<RosterOption>();
            foreach (string kind in RosterView<WeaponCard>.Held(cards, "kind", Rosters.WeaponRosterKinds)) kinds.Add(new RosterOption(kind, WeaponCard.KindWords(kind), null));
            var peoples = new List<RosterOption>();
            foreach (string people in RosterView<WeaponCard>.Held(cards, "people", rosters.PeopleKeys)) peoples.Add(new RosterOption(people, null, rosters.PeopleLabel(people)));
            return new RosterView<WeaponCard>(cards, new[]
            {
                new RosterFilter("kind", "roster.weapons.kind", kinds), new RosterFilter("people", "roster.armour.people", peoples),
            });
        }

        /// <summary>weaponroster.js weaponBlurb: the note of the carrier's style where it fights with the weapon, else of the first of its styles that has one.</summary>
        private static Localized? Blurb(WeaponEntry entry, RosterNotes notes)
        {
            string carrier = entry.PricedOn.Style;
            if (carrier != null && entry.Styles.Contains(carrier)) return notes.Style(carrier);
            foreach (string style in entry.Styles)
            {
                Localized? note = notes.Style(style);
                if (note.HasValue) return note;
            }
            return null;
        }
    }
}
