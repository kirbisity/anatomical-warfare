// src/roster.js (slice B6c): the whole roster as the module builds it when it loads, from its data (RosterCardsTables, gen-roster.mjs: WARRIORS
// named and sorted, CARDS each faction's fighters in its looks), and the functions over it the custom battle and the random armies read:
// cardsOf (:462), cardByKey (:468) and ratingOf (:371, over ratings.json's RATINGS and moves.js STYLES' `ratedAs`).
// Roster.cs (C9a) stays as it is, the four entries the flagship duels name built line for line; RosterCardsTests holds those four of this
// roster equal to them by value. Every entry here is read afresh from the data (its own objects: a card's inputs and its warrior's are never
// one object, where the source's card of no look is its warrior's very inputs: every reader here clones before it changes them, as the
// source's do). A key the data lists as holding undefined (`Undefined`: the boxer's `outfit`) holds JsValue.Undefined, in its place.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>A WARRIORS entry or a CARDS card: `{ key, title, inputs, faction, line, flagship, legend }`, and a card's `unit`, `period`, `look`.</summary>
    public sealed class RosterCard
    {
        public string Key;
        public string Title;
        public BodyInputs Inputs;
        public string Faction;
        public string Line;
        public bool Flagship;
        /// <summary>`legend` (intro.js's), null for none.</summary>
        public DataNode Legend;
        /// <summary>A card's warrior's key (`unit`); null for a WARRIORS entry.</summary>
        public string Unit;
        /// <summary>A card's period's key; null for a WARRIORS entry.</summary>
        public string Period;
        /// <summary>A card in a look of its faction's (`look: true`).</summary>
        public bool Look;
        /// <summary>Whether this is a CARDS card (not a WARRIORS entry).</summary>
        public bool IsCard;
    }

    public sealed class RosterCards
    {
        private readonly Tables _t;
        private readonly FactionBook _factions;
        private readonly List<RosterCard> _warriors = new List<RosterCard>();
        private readonly List<RosterCard> _cards = new List<RosterCard>();
        private readonly DataNode _ratingTypes;
        private readonly List<double> _starBands = new List<double>();
        private readonly string[] _versusStart = new string[2];

        /// <param name="readData">the text of a file of Sim/Data by its name (ratings.json: RATINGS).</param>
        public RosterCards(Tables t, FactionBook factions, RosterCardsTables tables, Func<string, string> readData)
        {
            _t = t;
            _factions = factions;
            var undefined = new OrderedSet<string>();
            for (int i = 0; i < tables.Undefined.Count; i++) undefined.Add(tables.Undefined[i].Text());
            DataNode warriors = tables.Tables["WARRIORS"];
            for (int i = 0; i < warriors.Count; i++) _warriors.Add(Read(warriors[i], "WARRIORS[" + i + "]", undefined, false));
            DataNode cards = tables.Tables["CARDS"];
            for (int i = 0; i < cards.Count; i++) _cards.Add(Read(cards[i], "CARDS[" + i + "]", undefined, true));
            _ratingTypes = Data.Parse(readData("ratings.json"), "ratings.json")["tables"]["RATINGS"]["types"];
            DataNode bands = tables.Tables["STARS"]["bands"];
            for (int i = 0; i < bands.Count; i++) _starBands.Add(bands[i].Number());
            _versusStart[0] = tables.Tables["VERSUS_START"]["red"].Text();
            _versusStart[1] = tables.Tables["VERSUS_START"]["blue"].Text();
        }

        private static RosterCard Read(DataNode node, string path, OrderedSet<string> undefined, bool card)
        {
            BodyInputs inputs = BodyInputs.Read(node["inputs"], new TableLinks());
            string head = path + ".inputs.";
            foreach (string at in undefined) // js-for-of (a set of paths; each its own key)
            {
                if (!at.StartsWith(path + ".", StringComparison.Ordinal)) continue;
                if (!at.StartsWith(head, StringComparison.Ordinal) || at.IndexOf('.', head.Length) >= 0) throw new NotPortedException("roster.js " + at + ": a key holding undefined past a man's own inputs");
                inputs = BodyInputs.JsWith(inputs, (at.Substring(head.Length), JsValue.Undefined));
            }
            return new RosterCard
            {
                Key = node["key"].Text(),
                Title = node["title"].Text(),
                Inputs = inputs,
                Faction = node.Has("faction") && !node["faction"].IsNull ? node["faction"].Text() : null,
                Line = node.Has("line") ? node["line"].Text() : null,
                Flagship = node.Has("flagship") && node["flagship"].Bool(),
                Legend = node.Has("legend") ? node["legend"] : null,
                Unit = card ? node["unit"].Text() : null,
                Period = card ? node["period"].Text() : null,
                Look = card && node["look"].Bool(),
                IsCard = card,
            };
        }

        /// <summary>WARRIORS (roster.js:179), named (unitNamed) and in the roster's order (:435).</summary>
        public IReadOnlyList<RosterCard> Warriors => _warriors;

        /// <summary>CARDS (roster.js:453): every faction's cards, faction by faction, each faction's in the roster's order.</summary>
        public IReadOnlyList<RosterCard> Cards => _cards;

        /// <summary>roster.js STARS.bands: the ratings at which a fighter earns another star.</summary>
        public IReadOnlyList<double> StarBands => _starBands;

        /// <summary>menu.js versus: the factions the red and the blue corner start on (index 0 red, 1 blue).</summary>
        public IReadOnlyList<string> VersusStart => _versusStart;

        /// <summary>:413 starsOf(inputs) over a rating: 1 plus the bands it reaches; 0 for none (a fighter never rated).</summary>
        public int StarsOf(double? rating)
        {
            if (rating == null || rating.Value == 0) return 0;
            int stars = 1;
            for (int i = 0; i < _starBands.Count; i++) if (rating.Value >= _starBands[i]) stars += 1;
            return stars;
        }

        /// <summary>:462 cardsOf(polity): a faction's cards, in their order (a new list: the custom battle sorts it).</summary>
        public List<RosterCard> CardsOf(string polity)
        {
            string key = _factions.PolityKey(polity) ?? polity;
            var cards = new List<RosterCard>();
            for (int i = 0; i < _cards.Count; i++) if (_cards[i].Faction == key) cards.Add(_cards[i]);
            return cards;
        }

        /// <summary>:468 cardByKey(key): the card, or the warrior of a key every faction shows in a look of its own; null if none.</summary>
        public RosterCard CardByKey(string key)
        {
            for (int i = 0; i < _cards.Count; i++) if (_cards[i].Key == key) return _cards[i];
            for (int i = 0; i < _warriors.Count; i++) if (_warriors[i].Key == key) return _warriors[i];
            return null;
        }

        /// <summary>`WARRIORS.find((warrior) => warrior.key === key)`, null if none.</summary>
        public RosterCard Warrior(string key)
        {
            for (int i = 0; i < _warriors.Count; i++) if (_warriors[i].Key == key) return _warriors[i];
            return null;
        }

        /// <summary>
        /// :371 ratingOf(inputs): a fighter's rating by his type (style and armour), else the geometric mean of his style's types' (rounded to a
        /// tenth under 10, else whole); null if neither was rated. A style not in the table yet is rated as the one it stands for (`ratedAs`).
        /// </summary>
        public double? RatingOf(BodyInputs inputs)
        {
            string style = inputs.Style != null && _t.Moves.Styles.TryGetValue(inputs.Style, out StyleSpec spec) && spec.RatedAs != null ? spec.RatedAs : inputs.Style;
            string kind = inputs.Outfit?.Kind ?? "boxing";
            string type = (style ?? "undefined") + "|" + kind;
            // `RATINGS.types[type]` read as truthy: a rating of 0 is none.
            if (_ratingTypes.Has(type) && _ratingTypes[type].Number() != 0) return _ratingTypes[type].Number();
            string prefix = (style ?? "undefined") + "|";
            double sum = 0;
            int count = 0;
            foreach (KeyValuePair<string, DataNode> member in _ratingTypes.Members) // js-for-of (Object.entries)
            {
                if (!member.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                sum = sum + JsMath.Log(member.Value.Number());
                count += 1;
            }
            if (count == 0) return null;
            double mean = JsMath.Exp(sum / count);
            return mean < 10 ? Js.Round(mean * 10) / 10 : Js.Round(mean);
        }
    }
}
