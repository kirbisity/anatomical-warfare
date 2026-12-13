using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Game.Host;
using Hacs.Game.Modes;

namespace Hacs.Menu.Setup
{
    /// <summary>An armour set's card (armourroster.js entries, setcard.js): what the compact and the full card show, in plain data.</summary>
    public sealed class ArmourCard : RosterEntry
    {
        public string Kind, Key, Name, Faction, FactionLabel, Era, Tier, Movement, Face, Helm;
        /// <summary>Its description in both languages (a set has one, or none).</summary>
        public Localized? Blurb;
        public double Kg, HelmetKg;
        /// <summary>The price as the roster shows it (armourroster.js priceText), silver oz.</summary>
        public string Price;
        /// <summary>The six axes of the radar, each 0..1 (setcard.js setRadarAxes): blunt, cut, pierce, head, movement, lightness.</summary>
        public double[] Radar;
        /// <summary>The portrait's key in the sheets (`set:kind/key`).</summary>
        public string PortraitKey;

        /// <summary>The UI string of a tier's name (armourroster.js armourTierName).</summary>
        public string TierKey => TierWords(Tier);

        public static string TierWords(string tier) => tier == "none" ? "roster.armour.tier.none" : "builder.tier." + tier;

        /// <summary>The weight as the card's line has it (setcard.js setStatsHtml): whole kilograms from ten up, tenths below; null for a kit that weighs next to nothing.</summary>
        public string WeightText => Kg >= 0.5 ? Kg.ToString(Kg < 10 ? "F1" : "F0", CultureInfo.InvariantCulture) + " kg" : null;

        /// <summary>The weight in the compact card's summary (a whole number of kilograms), null for none.</summary>
        public string ShortWeightText => Kg >= 0.5 ? Math.Round(Kg, MidpointRounding.AwayFromZero).ToString("F0", CultureInfo.InvariantCulture) + " kg" : null;

        /// <summary>The helmet's text: `name, 2.1 kg`, or None where there is no helm and it weighs under half a kilogram (the UI makes `cards.helmetKg` of the weight).</summary>
        public string HelmetKgText => HelmetKg.ToString("F1", CultureInfo.InvariantCulture);
    }

    /// <summary>The armour roster page (armourrosterview.js over armourroster.js): every set the builders offer, filtered by tier and people.</summary>
    public static class ArmourRosterView
    {
        // setcard.js: how freely each movement class lets a man move; the heaviest kit the radar reckons with; the share of blows on each part.
        private const double HeaviestKg = 36;

        public static RosterView<ArmourCard> Of(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            Rosters rosters = content.Rosters;
            var cards = new List<ArmourCard>();
            foreach (ArmourEntry entry in rosters.Armour())
            {
                var card = new ArmourCard
                {
                    Id = entry.Id, Kind = entry.Kind, Key = entry.Key, Name = entry.Name, Faction = entry.Faction, FactionLabel = rosters.PeopleLabel(entry.Faction),
                    Era = entry.Era, Tier = entry.Tier, Movement = entry.Movement, Face = entry.Face, Helm = entry.Card.Helm, Kg = entry.Kg, HelmetKg = entry.HelmetKg,
                    Price = Rosters.PriceText(entry.Price), Blurb = Blurb(entry), Radar = Axes(entry), PortraitKey = PortraitIndex.SetKey(entry.Kind, entry.Key),
                };
                card.Filters["tier"] = entry.Tier;
                card.Filters["people"] = entry.Faction;
                cards.Add(card);
            }
            var tiers = new List<RosterOption>();
            foreach (string tier in rosters.ArmourTiers) tiers.Add(new RosterOption(tier, ArmourCard.TierWords(tier), null));
            var peoples = new List<RosterOption>();
            foreach (string people in RosterView<ArmourCard>.Held(cards, "people", rosters.PeopleKeys)) peoples.Add(new RosterOption(people, null, rosters.PeopleLabel(people)));
            return new RosterView<ArmourCard>(cards, new[]
            {
                new RosterFilter("tier", "roster.armour.tier", tiers), new RosterFilter("people", "roster.armour.people", peoples),
            });
        }

        private static Localized? Blurb(ArmourEntry entry)
        {
            if (entry.Blurb.Kind == Hacs.Sim.Engine.JsKind.String) return new Localized(entry.Blurb.Text, entry.Blurb.Text);
            var pair = entry.Blurb.Object as Hacs.Sim.OutfitBlurb;
            return pair == null ? (Localized?)null : new Localized(pair.En, pair.Zh);
        }

        /// <summary>setcard.js setRadarAxes: blunt, cut and pierce stopped over the body (a half on the trunk, a quarter each on head and arms), the head's own guard, movement, lightness.</summary>
        public static double[] Axes(ArmourEntry card)
        {
            double Body(double torso, double head, double arm) => 0.5 * torso + 0.25 * head + 0.25 * arm;
            double head3 = ((card.Head.Blunt ?? 0) + (card.Head.Cut ?? 0) + (card.Head.Pierce ?? 0)) / 3;
            double move;
            switch (card.Movement)
            {
                case "excellent": move = 1; break;
                case "good": move = 0.75; break;
                case "limited": move = 0.5; break;
                case "slow": move = 0.28; break;
                default: move = 1; break;
            }
            double light = 1 - card.Kg / HeaviestKg;
            return new[]
            {
                Body(card.Torso.Blunt ?? 0, card.Head.Blunt ?? 0, card.Arm.Blunt ?? 0), Body(card.Torso.Cut ?? 0, card.Head.Cut ?? 0, card.Arm.Cut ?? 0),
                Body(card.Torso.Pierce ?? 0, card.Head.Pierce ?? 0, card.Arm.Pierce ?? 0), head3, move, light < 0 ? 0 : light,
            };
        }
    }
}
