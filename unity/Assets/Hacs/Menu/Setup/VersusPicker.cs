using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Game.Modes;
using Hacs.Sim.Foundation;

namespace Hacs.Menu.Setup
{
    /// <summary>A faction's period as its card says it (factions.js periods: the Iron Pagoda the Jin's of 1115-1234): the label, the years, whether it has an emblem of its own.</summary>
    public sealed class PickerPeriod
    {
        public readonly string Key, Label, Years;
        public readonly bool Emblem;

        public PickerPeriod(string key, string label, string years, bool emblem)
        {
            Key = key;
            Label = label;
            Years = years;
            Emblem = emblem;
        }
    }

    /// <summary>One card of a faction's carousel (roster.js CARDS): a fighter in the faction's own look. Plain data.</summary>
    public sealed class PickerCard
    {
        public readonly string Key, Title, Line, Faction, Unit;
        public readonly bool Flagship, Look;
        public readonly PickerPeriod Period;
        /// <summary>The card's fighter in <see cref="VersusFighters.Fighters"/> (the same man the bout is told by), -1 for a card of a look of the faction's own.</summary>
        public readonly int Warrior;
        /// <summary>1 to 5 stars by his rating; 0 where unrated.</summary>
        public readonly int Stars;
        public readonly string Rating;

        public PickerCard(string key, string title, string line, string faction, string unit, bool flagship, bool look, PickerPeriod period, int warrior, int stars, string rating)
        {
            Key = key;
            Title = title;
            Line = line;
            Faction = faction;
            Unit = unit;
            Flagship = flagship;
            Look = look;
            Period = period;
            Warrior = warrior;
            Stars = stars;
            Rating = rating;
        }
    }

    /// <summary>A faction of the picker (factions.js POLITIES): its label, colour, glyph, blurb and the cards it shows, and the one it opens on.</summary>
    public sealed class PickerFaction
    {
        public readonly string Key, Label, Colour, Glyph, Region, Emblem;
        public readonly Localized Blurb;
        public readonly IReadOnlyList<PickerCard> Cards;
        /// <summary>The card the faction opens on: its flagship, else its first.</summary>
        public readonly int Opening;

        public PickerFaction(string key, string label, string colour, string glyph, string region, string emblem, Localized blurb, IReadOnlyList<PickerCard> cards)
        {
            Key = key;
            Label = label;
            Colour = colour;
            Glyph = glyph;
            Region = region;
            Emblem = emblem;
            Blurb = blurb;
            Cards = cards;
            int opening = 0;
            for (int i = 0; i < cards.Count; i++) if (cards[i].Flagship) { opening = i; break; }
            Opening = opening;
        }
    }

    /// <summary>A region of the picker (factions.js FACTION_REGIONS) with the factions that have cards to pick.</summary>
    public sealed class PickerRegion
    {
        public readonly string Key, Label, Colour, Glyph, Emblem;
        public readonly Localized Blurb;
        public readonly IReadOnlyList<PickerFaction> Factions;

        public PickerRegion(string key, string label, string colour, string glyph, string emblem, Localized blurb, IReadOnlyList<PickerFaction> factions)
        {
            Key = key;
            Label = label;
            Colour = colour;
            Glyph = glyph;
            Emblem = emblem;
            Blurb = blurb;
            Factions = factions;
        }
    }

    /// <summary>
    /// The Deadliest Warrior picker's structure (menu.js versus): region tabs, then the region's faction tabs, then the faction's cards (roster.js CARDS), the
    /// carousel opening on its flagship. Everything is read from the content (factions.json, roster-cards.json), none of it held here; a region or faction
    /// with no cards is left out, as the web leaves it. The starting corners are the web's (England against the Japanese).
    /// </summary>
    public sealed class VersusPicker
    {
        private readonly VersusFighters _fighters;
        private readonly GameContent _content;
        private readonly List<PickerRegion> _regions = new List<PickerRegion>();
        private readonly Dictionary<string, PickerFaction> _factions = new Dictionary<string, PickerFaction>();
        private readonly Dictionary<string, ArmourCard> _armours = new Dictionary<string, ArmourCard>();

        private VersusPicker(VersusFighters fighters)
        {
            _fighters = fighters;
            _content = fighters.Content;
            FactionBook book = _content.Factions;
            foreach (string regionKey in book.RegionKeys) // js-for-of
            {
                var factions = new List<PickerFaction>();
                foreach (string polity in book.PolitiesIn(regionKey)) // js-for-of
                {
                    PickerFaction faction = MakeFaction(book, polity);
                    if (faction == null) continue;
                    factions.Add(faction);
                    _factions[polity] = faction;
                }
                if (factions.Count == 0) continue;
                DataNode spec = book.Regions[regionKey];
                _regions.Add(new PickerRegion(regionKey, spec["label"].Text(), spec["colour"].Text(), spec["glyph"].Text(), Text(spec, "emblem"), Blurb(spec), factions));
            }
        }

        public static VersusPicker Of(VersusFighters fighters)
        {
            if (fighters == null) throw new ArgumentNullException(nameof(fighters));
            return new VersusPicker(fighters);
        }

        /// <summary>The factions the two corners start on (the web's: red and blue), read from the content (roster-cards.json VERSUS_START).</summary>
        public IReadOnlyList<string> StartFactions => _content.Roster.VersusStart;

        /// <summary>The regions that have a faction with cards, in the content's order.</summary>
        public IReadOnlyList<PickerRegion> Regions => _regions;

        /// <summary>A faction by its key, null where it has no cards.</summary>
        public PickerFaction Faction(string key) => key != null && _factions.TryGetValue(key, out PickerFaction faction) ? faction : null;

        /// <summary>A region by its key, null where it has none.</summary>
        public PickerRegion Region(string key)
        {
            foreach (PickerRegion region in _regions) if (region.Key == key) return region; // js-for-of
            return null;
        }

        /// <summary>The faction a fighter of the roster stands in: the one the corner was on if he is among its cards, else the first that shows him; null if none.</summary>
        public PickerFaction FactionOf(string warriorKey, string prefer = null)
        {
            if (Find(Faction(prefer), warriorKey) >= 0) return Faction(prefer);
            foreach (PickerRegion region in _regions)
                foreach (PickerFaction faction in region.Factions)
                    if (Find(faction, warriorKey) >= 0) return faction; // js-for-of
            return null;
        }

        /// <summary>Where the faction's cards show the fighter (by his card key, else by his unit), -1 if they do not.</summary>
        public static int Find(PickerFaction faction, string warriorKey)
        {
            if (faction == null || warriorKey == null) return -1;
            for (int i = 0; i < faction.Cards.Count; i++) if (faction.Cards[i].Key == warriorKey) return i;
            for (int i = 0; i < faction.Cards.Count; i++) if (faction.Cards[i].Unit == warriorKey && !faction.Cards[i].Look) return i;
            return -1;
        }

        /// <summary>What a card fights with: the roster's own fighter, or for a card in a look of its faction's own the card's man kept as he is.</summary>
        public FighterPick PickOf(PickerCard card)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            return card.Warrior >= 0 ? FighterPick.Roster(card.Warrior) : FighterPick.Kept(SavedFighters.OfRoster(_content, card.Key));
        }

        /// <summary>A fighter's rating (null where his type was never rated), over his inputs as he stands (his chosen kit baked in).</summary>
        public double? Rating(FighterPick pick)
        {
            if (pick == null) return null;
            SavedFighter saved = pick.Kit != null ? _fighters.Kits.Baked(pick) : _fighters.SavedOf(pick);
            return _content.Roster.RatingOf(SavedFighters.InputsOf(saved.Inputs));
        }

        /// <summary>1 to 5 stars for a rating (roster.js starsOf, the bands STARS gives); 0 for none.</summary>
        public int Stars(double? rating) => _content.Roster.StarsOf(rating);

        /// <summary>The stars of the fighter a corner fights with.</summary>
        public int Stars(FighterPick pick) => Stars(Rating(pick));

        /// <summary>What a card's fighter costs, as the rosters write a price (the army cost reader's man cost); worked out when asked.</summary>
        public string CostText(PickerCard card) => Rosters.PriceText(_content.Cost.ManCostOf(new Hacs.Sim.Engine.MemoTables(), _content.Roster.CardByKey(card.Key).Inputs).Total);

        /// <summary>The stars as the card writes them: filled and empty, five in all ("" for none).</summary>
        public static string StarLine(int stars) => stars <= 0 ? "" : new string('★', stars) + new string('☆', 5 - stars);

        /// <summary>The rating as the number behind the stars (hover, long press) says it; "" where unrated.</summary>
        public string RatingText(FighterPick pick)
        {
            double? rating = Rating(pick);
            return rating == null || rating.Value == 0 ? "" : rating.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The armour card of what a pick wears (his chosen kit or his own), null for none.</summary>
        public ArmourCard ArmourOf(FighterPick pick)
        {
            KitArmour worn = _fighters.Kits.Look(pick).Worn;
            if (worn == null) return null;
            if (_armours.Count == 0)
                foreach (ArmourCard card in ArmourRosterView.Of(_content).Entries) _armours[card.Kind + "/" + card.Key] = card; // js-for-of
            return _armours.TryGetValue(worn.Kind + "/" + worn.Key, out ArmourCard found) ? found : null;
        }

        private PickerFaction MakeFaction(FactionBook book, string polity)
        {
            List<RosterCard> cards = _content.Roster.CardsOf(polity);
            if (cards.Count == 0) return null;
            DataNode spec = book.Polities[polity];
            var shown = new List<PickerCard>();
            foreach (RosterCard card in cards) shown.Add(MakeCard(spec, card)); // js-for-of
            return new PickerFaction(polity, spec["label"].Text(), spec["colour"].Text(), spec["glyph"].Text(), spec["region"].Text(), Text(spec, "emblem"), Blurb(spec), shown);
        }

        private PickerCard MakeCard(DataNode polity, RosterCard card)
        {
            PickerPeriod period = null;
            if (polity.Has("periods"))
            {
                DataNode periods = polity["periods"];
                for (int i = 0; i < periods.Count; i++)
                {
                    if (periods[i]["key"].Text() != card.Period) continue;
                    DataNode each = periods[i];
                    period = new PickerPeriod(card.Period, each["label"].Text(), Text(each, "years"), each.Has("emblem") && !each["emblem"].IsNull);
                    break;
                }
            }
            // (the roster's fighter of the card's own key; a card in a look of its faction's own has no such man)
            int warrior = card.Look ? -1 : _fighters.IndexOf(card.Key);
            double? rating = _content.Roster.RatingOf(card.Inputs);
            string text = rating == null || rating.Value == 0 ? "" : rating.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            return new PickerCard(card.Key, card.Title, card.Line ?? "", card.Faction, card.Unit, card.Flagship, card.Look, period, warrior, _content.Roster.StarsOf(rating), text);
        }

        private static string Text(DataNode node, string key) => node.Has(key) && !node[key].IsNull ? node[key].Text() : null;

        private static Localized Blurb(DataNode spec)
        {
            if (!spec.Has("blurb") || spec["blurb"].IsNull) return new Localized("", "");
            DataNode blurb = spec["blurb"];
            return new Localized(Text(blurb, "en"), Text(blurb, "zh"));
        }
    }
}
