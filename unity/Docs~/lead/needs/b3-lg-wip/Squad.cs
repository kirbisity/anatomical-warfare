// src/squad.js (slice B3-LG), line for line: Last Stand Squad's muster: who the player brings to the gate. SQUAD (:18), squadCost (:31),
// squadUnits (:42), squadSpent (:63), squadCanAdd (:75), squadStep (:83), squadMen (:92), firstSquad (:100), settleSquad (:107), readSquad
// (:119), writeSquad (:130) and lastStandLevel (:146). No DOM here, as in the source: lastgateview.js draws the builder, musterview.js places
// the men on lastStandLevel (a ScenarioLevel, as muster.js reads a level: Content/Setups/Muster.cs).
// A squad (`picks`, `{ [unit key]: count }`) is a JS object, as JSON.parse gives a kept one back: an OrderedMap<string, JsValue> of JS object
// keys. A kept squad is settled before anything counts it (settleSquad: whole numbers only), so the counts squadSpent adds are numbers; one
// that is not throws, naming the source's line. roster.js starsOf is the roster's (STARS is not in RosterCards yet: LastGatePending.cs).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    /// <summary>squadUnits' unit: `{ key, unit, label, line, faction, region, own, cost, stars, shoots, make() }`.</summary>
    public sealed class SquadUnit
    {
        public string Key, Unit, Label, Line, Faction, Region;
        public bool Own, Shoots;
        public double Cost, Stars;
        /// <summary>`make()`: the man, on foot, his roster key on him (a new object each call).</summary>
        public Func<BodyInputs> Make;
    }

    public sealed class Squad
    {
        // squad.js:18 SQUAD.
        /// <summary>Points to spend on the comrades: ~60 buys five ashigaru, three samurai, two footmen and a knight, or seven bowmen.</summary>
        public const double Budget = 60;
        /// <summary>A man's price: `scale` × √rating, rounded, at least `least`.</summary>
        public const double Scale = 1;
        public const double Least = 2;
        /// <summary>The most comrades beside the hero (the squad 8 at most), and the fewest (none: alone).</summary>
        public const double Most = 7;
        /// <summary>Where the last squad bought for each level is kept (a level's key after it).</summary>
        public const string StorageKey = "gladiator/laststand-squad";

        private readonly Tables _t;
        private readonly LastGateTables _lg;
        private readonly LastGateFoes _foes;
        private readonly FactionBook _factions;
        private readonly RosterCards _roster;
        private readonly MemoTables _memo = new MemoTables();

        public Squad(LastGateFoes foes, FactionBook factions, RosterCards roster)
        {
            _foes = foes;
            _t = foes.Tables;
            _lg = foes.Lg;
            _factions = factions;
            _roster = roster;
        }

        /// <summary>squadCost(inputs) (squad.js:31): a fighter's price in points (by his rating; one unrated is priced as the cheapest).</summary>
        public double SquadCost(BodyInputs inputs)
        {
            double? rating = _roster.RatingOf(inputs);
            return Js.Max(Least, Js.Round(Scale * JsMath.Sqrt(rating ?? 0)));
        }

        /// <summary>
        /// squadUnits(levelFactions = []) (squad.js:42): the men offered for a level: each faction's fighter (CARDS), on foot, the level's own
        /// first (in its factions' order), then the rest by faction (factions.js order); in each, cheapest first, then by label.
        /// </summary>
        public List<SquadUnit> SquadUnits(IReadOnlyList<string> levelFactions = null)
        {
            var factions = new List<string>();
            if (levelFactions != null) for (int i = 0; i < levelFactions.Count; i++) factions.Add(_factions.PolityKey(levelFactions[i]) ?? levelFactions[i]);
            IReadOnlyList<string> order = _factions.PolityKeys;
            var units = new List<SquadUnit>();
            IReadOnlyList<RosterCard> cards = _roster.Cards;
            for (int i = 0; i < cards.Count; i++)
            {
                RosterCard warrior = cards[i];
                double? rating = _roster.RatingOf(warrior.Inputs);
                if (HorsesFns.BoltedOn(_t, _memo, warrior.Inputs) || !(rating is double r && r != 0 && !double.IsNaN(r))) continue;
                units.Add(new SquadUnit
                {
                    Key = warrior.Key,
                    Unit = warrior.Unit,
                    Label = warrior.Title,
                    Line = warrior.Line,
                    Faction = warrior.Faction,
                    Region = _factions.Polity(warrior.Faction)["region"].Text(),
                    Own = factions.Contains(warrior.Faction),
                    Cost = SquadCost(warrior.Inputs),
                    Stars = LastGatePending.StarsOf(_roster.RatingOf(warrior.Inputs)),
                    Shoots = _foes.Ranged(warrior.Inputs.Style),
                    Make = () => BodyInputs.JsWith(BodyInputsClone.Of(warrior.Inputs), ("mounted", false), ("rosterKey", warrior.Key)),
                });
            }
            double Rank(SquadUnit unit) => unit.Own ? factions.IndexOf(unit.Faction) : factions.Count + IndexOf(order, unit.Faction);
            Js.StableSort(units, (a, b) => Or(Or(Rank(a) - Rank(b), a.Cost - b.Cost), LastGateCollate.LocaleCompare(a.Label, b.Label)));
            return units;
        }

        private static int IndexOf(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
            return -1;
        }

        /// <summary>`a || b` of numbers.</summary>
        private static double Or(double a, double b) => a != 0 && !double.IsNaN(a) ? a : b;

        /// <summary>`picks[key] ?? 0` as a number (squad.js:66): a count not a number throws (a squad not settled).</summary>
        private static double CountOf(OrderedMap<string, JsValue> picks, string key)
        {
            if (!picks.TryGetValue(key, out JsValue count) || count.IsNullish) return 0;
            if (count.Kind == JsKind.Number) return count.Number;
            throw new NotPortedException("squad.js:66 squadSpent: a count of " + count.Kind + " (the source's `+=` would join it as text; a settled squad holds numbers)");
        }

        /// <summary>squadSpent(units, picks) (squad.js:63): what a squad costs, and how many men it is.</summary>
        public (double Points, double Men) SquadSpent(IReadOnlyList<SquadUnit> units, OrderedMap<string, JsValue> picks)
        {
            double points = 0;
            double men = 0;
            for (int i = 0; i < units.Count; i++)
            {
                double count = CountOf(picks, units[i].Key);
                points += count * units[i].Cost;
                men += count;
            }
            return (points, men);
        }

        private static SquadUnit Find(IReadOnlyList<SquadUnit> units, string key)
        {
            for (int i = 0; i < units.Count; i++) if (units[i].Key == key) return units[i];
            return null;
        }

        /// <summary>squadCanAdd(units, picks, key, budget) (squad.js:75): one more of this unit fits: the points left and the room for one more man.</summary>
        public bool SquadCanAdd(IReadOnlyList<SquadUnit> units, OrderedMap<string, JsValue> picks, string key, double budget = Budget)
        {
            SquadUnit unit = Find(units, key);
            if (unit == null) return false;
            (double points, double men) = SquadSpent(units, picks);
            return men < Most && points + unit.Cost <= budget;
        }

        /// <summary>squadStep(units, picks, key, step, budget) (squad.js:83): the squad with one more (1) or one fewer (-1) of a unit, if it fits; else the same object.</summary>
        public OrderedMap<string, JsValue> SquadStep(IReadOnlyList<SquadUnit> units, OrderedMap<string, JsValue> picks, string key, double step, double budget = Budget)
        {
            if (step > 0 && !SquadCanAdd(units, picks, key, budget)) return picks;
            double count = Js.Max(0, Plus(picks.TryGetValue(key, out JsValue had) && !had.IsNullish ? had : JsValue.Of(0), step));
            // `{ ...picks, [key]: count }`, the key deleted where the count is none.
            var next = new OrderedMap<string, JsValue>(jsObjectKeys: true);
            foreach (KeyValuePair<string, JsValue> entry in picks) next[entry.Key] = entry.Value; // js-for-of (the spread: own keys in order)
            next[key] = JsValue.Of(count);
            if (count == 0 || double.IsNaN(count)) next.Remove(key);
            return next;
        }

        /// <summary>`value + step` (a kept count as text joins it, then Math.max reads the number of it).</summary>
        private static double Plus(JsValue value, double step)
        {
            switch (value.Kind)
            {
                case JsKind.Number: return value.Number + step;
                case JsKind.Bool: return (value.Bool ? 1 : 0) + step;
                case JsKind.String: return Js.ToNumber(value.Text + Js.NumberToString(step));
                default: return double.NaN;
            }
        }

        /// <summary>squadMen(units, picks) (squad.js:92): the comrades of a squad, made (each unit's men in the units' order).</summary>
        public List<BodyInputs> SquadMen(IReadOnlyList<SquadUnit> units, OrderedMap<string, JsValue> picks)
        {
            var men = new List<BodyInputs>();
            for (int i = 0; i < units.Count; i++)
            {
                // (Array.from's length: ToLength.)
                double count = CountOf(picks, units[i].Key);
                for (int k = 0; k < (double.IsNaN(count) ? 0 : Math.Floor(count)); k++) men.Add(units[i].Make());
            }
            return men;
        }

        /// <summary>
        /// firstSquad(units, prefer, budget) (squad.js:100): a first visit's squad: the level's soldier (`prefer`, a roster key), else its own
        /// cheapest kind that is not a shooter, else the first, as many as the budget buys (up to SQUAD.most).
        /// </summary>
        public OrderedMap<string, JsValue> FirstSquad(IReadOnlyList<SquadUnit> units, string prefer = null, double budget = Budget)
        {
            SquadUnit unit = Find(units, prefer);
            if (unit == null) for (int i = 0; i < units.Count && unit == null; i++) if (units[i].Own && !units[i].Shoots) unit = units[i];
            if (unit == null && units.Count > 0) unit = units[0];
            var picks = new OrderedMap<string, JsValue>(jsObjectKeys: true);
            if (unit == null) return picks;
            picks[unit.Key] = JsValue.Of(Js.Min(Most, Math.Floor(budget / unit.Cost)));
            return picks;
        }

        /// <summary>
        /// settleSquad(units, picks) (squad.js:107): a kept squad brought inside the rules: known units only, whole counts, within the budget and
        /// the room. `picks` any JSON value (JSON.parse's): one not an object holds no counts.
        /// </summary>
        public OrderedMap<string, JsValue> SettleSquad(IReadOnlyList<SquadUnit> units, JsValue picks)
        {
            OrderedMap<string, JsValue> kept = picks.Kind == JsKind.Object ? picks.Object as OrderedMap<string, JsValue> : null;
            var settled = new OrderedMap<string, JsValue>(jsObjectKeys: true);
            JsValue Read(string key) => kept != null && key != null && kept.TryGetValue(key, out JsValue value) ? value : JsValue.Undefined;
            // (A squad kept before the factions had cards of their own names a shared unit by its own key, `plate`: its first card is meant.)
            JsValue KeptAs(SquadUnit unit)
            {
                JsValue own = Read(unit.Key);
                if (own.Kind != JsKind.Undefined) return own;
                SquadUnit first = null;
                for (int i = 0; i < units.Count && first == null; i++) if (units[i].Unit == unit.Unit) first = units[i];
                return first == unit ? Read(unit.Unit) : JsValue.Of(0);
            }
            for (int i = 0; i < units.Count; i++)
            {
                SquadUnit unit = units[i];
                double number = NumberOf(KeptAs(unit));
                double count = Math.Floor(number != 0 && !double.IsNaN(number) ? number : 0);
                for (int k = 0; k < count; k += 1)
                {
                    OrderedMap<string, JsValue> next = SquadStep(units, settled, unit.Key, 1);
                    // (A step that does not fit gives the squad back as it was, and so does every one after it: the rest of the count changes nothing.)
                    if (ReferenceEquals(next, settled)) break;
                    settled = next;
                }
            }
            return settled;
        }

        /// <summary>`Number(value)`.</summary>
        private static double NumberOf(JsValue value)
        {
            switch (value.Kind)
            {
                case JsKind.Number: return value.Number;
                case JsKind.Null: return 0;
                case JsKind.Bool: return value.Bool ? 1 : 0;
                case JsKind.String: return Js.ToNumber(value.Text);
                case JsKind.Object when value.Object is List<JsValue> items:
                    // (An array: the number of its text: [] is 0, [x] is String(x)'s, more is NaN.)
                    return items.Count == 0 ? 0 : items.Count == 1 ? (items[0].IsNullish ? 0 : Js.ToNumber(LastGateBoardFns.JsString(items[0]))) : double.NaN;
                default: return double.NaN;
            }
        }

        /// <summary>
        /// readSquad(mode, units, { storage, prefer }) (squad.js:119): the last squad bought for a level here (settled), or a first visit's; storage
        /// that throws, or holds what is not JSON, keeps nothing.
        /// </summary>
        public OrderedMap<string, JsValue> ReadSquad(string mode, IReadOnlyList<SquadUnit> units, ILastGateStorage storage = null, string prefer = null)
        {
            try
            {
                string text = storage?.GetItem(StorageKey + "/" + mode);
                if (!string.IsNullOrEmpty(text)) return SettleSquad(units, LastGateBoardFns.ParseJson(text, StorageKey + "/" + mode));
            }
            catch (Exception error) when (!(error is NotPortedException))
            {
                // (Private browsing, storage blocked or a garbled entry: start afresh.)
            }
            return FirstSquad(units, prefer);
        }

        /// <summary>writeSquad(mode, picks, storage) (squad.js:130): a level's squad kept; false where the storage will not keep it.</summary>
        public bool WriteSquad(string mode, OrderedMap<string, JsValue> picks, ILastGateStorage storage)
        {
            try
            {
                // (`storage.setItem`: no storage is a TypeError, caught.)
                if (storage == null) return false;
                storage.SetItem(StorageKey + "/" + mode, LastGateBoardFns.Stringify(JsValue.OfObject(picks)));
                return true;
            }
            catch (Exception error) when (!(error is NotPortedException))
            {
                return false;
            }
        }

        // ---- squad.js:146 lastStandLevel --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// lastStandLevel(mode, men) (squad.js:146): the squad's placing as a level for the muster (its one side red): the gate's field (`zones`:
        /// the squad's ground before the gate; the foes' out in the mist), the wall drawn on it (`marks`), the hero and his men (`men`) at their
        /// default places, the gate's own formation for "At the gate" (a `layout` of those places), and `units` telling the hero and each roster
        /// fighter apart.
        /// </summary>
        public ScenarioLevel LastStandLevel(string mode, IReadOnlyList<BodyInputs> men)
        {
            string key = _foes.ModeKey(mode);
            LastGateMode spec = LastGateFns.LgMode(_lg, key);
            BodyInputs hero = Bodies.NormaliseInputs(_t, _foes.Hero(key));
            LastGateTable g = _lg.LastGate;
            bool rides = HorsesFns.IsMounted(_t, _memo, hero);
            List<double[]> places = LastGateFns.LastGateDefaultPlaces(_lg, men.Count, rides);
            // The front of a formation drawn up here, 3.5 m out from the gate; "At the gate" places each foot man `back` from it.
            double front = -(g.Gate.X + 3.5);
            var layout = new List<LevelPlain>();
            for (int index = 0; index < places.Count; index++)
            {
                if (index == 0 && rides) continue;
                layout.Add(Numbers(-places[index][0] - front, -places[index][1]));
            }
            var red = new List<SetupUnit>
            {
                new SetupUnit
                {
                    Id = "hero", Label = GameWords.T("squad.you", ("label", GameWords.TName(spec.Label))), Mounted = rides, Shoots = _foes.Ranged(hero.Style),
                    MakeWith = _ => BodyInputsClone.Of(hero),
                    Matches = inputs => inputs.Name == hero.Name && string.IsNullOrEmpty(inputs.RosterKey),
                },
            };
            List<SquadUnit> offered = SquadUnits(spec.Factions);
            for (int i = 0; i < offered.Count; i++)
            {
                SquadUnit unit = offered[i];
                red.Add(new SetupUnit { Id = unit.Key, Label = unit.Label, Mounted = false, Shoots = unit.Shoots, MakeWith = _ => unit.Make(), Matches = inputs => inputs.RosterKey == unit.Key });
            }
            LastGateZoneBox zone = LastGateFns.LastGateZone(_lg);
            double across = g.Arena.HalfZ - g.Zone.Edge;
            const string colour = "rgba(214, 208, 192, 0.85)";
            var redPlaces = new List<LevelPlain>();
            for (int i = 0; i < places.Count; i++) redPlaces.Add(Numbers(places[i][0], places[i][1]));
            LevelPlain data = LevelPlain.Object(
                ("title", LevelPlain.Of(GameWords.TName(spec.Title))),
                ("place", LevelPlain.Of("The gate")),
                ("scene", LevelPlain.Of(g.Place)),
                ("arena", LevelPlain.Object(("halfX", LevelPlain.Of(g.Arena.HalfX)), ("halfZ", LevelPlain.Of(g.Arena.HalfZ)))),
                ("zones", LevelPlain.Object(
                    ("red", LevelPlain.Object(("x", Numbers(zone.X[0], zone.X[1])), ("z", Numbers(zone.Z[0], zone.Z[1])))),
                    ("blue", LevelPlain.Object(("x", Numbers(g.Spawn.X - 1, g.Arena.HalfX - g.Zone.Edge)), ("z", Numbers(-across, across)))))),
                ("marks", LevelPlain.Array(new List<LevelPlain>
                {
                    LevelPlain.Object(("from", Numbers(g.Gate.X, -g.Arena.HalfZ)), ("to", Numbers(g.Gate.X, -g.Gate.HalfWidth)), ("width", LevelPlain.Of(0.5)), ("colour", LevelPlain.Of(colour))),
                    LevelPlain.Object(("from", Numbers(g.Gate.X, g.Gate.HalfWidth)), ("to", Numbers(g.Gate.X, g.Arena.HalfZ)), ("width", LevelPlain.Of(0.5)), ("colour", LevelPlain.Of(colour))),
                })),
                ("formation", LevelPlain.Object(("red", LevelPlain.Object(
                    ("front", LevelPlain.Of(front)), ("spacing", LevelPlain.Of(1.4)), ("rowSpacing", LevelPlain.Of(1.4)), ("layout", LevelPlain.Array(layout)))))),
                ("formationLabel", LevelPlain.Of("At the gate")),
                ("caps", LevelPlain.Object(("side", LevelPlain.Of(Most + 1)), ("total", LevelPlain.Of(Most + 1)))),
                ("sideNames", LevelPlain.Object(("red", LevelPlain.Of("Your squad")), ("blue", LevelPlain.Of(spec.Foes)))),
                ("places", LevelPlain.Object(("red", LevelPlain.Array(redPlaces)), ("blue", LevelPlain.Array(new List<LevelPlain>())))));
            var given = new List<BodyInputs>(men);
            return new ScenarioLevel
            {
                Key = null,
                Data = data,
                Units = new OrderedMap<string, List<SetupUnit>> { ["red"] = red, ["blue"] = new List<SetupUnit>() },
                // `cast: () => ({ red: [structuredClone(hero), ...men.map(structuredClone)], blue: [] })` (no stream: none is drawn).
                Cast = _ =>
                {
                    var cast = new List<BodyInputs> { BodyInputsClone.Of(hero) };
                    for (int i = 0; i < given.Count; i++) cast.Add(BodyInputsClone.Of(given[i]));
                    return CastSides.Of(cast, new List<BodyInputs>());
                },
            };
        }

        private static LevelPlain Numbers(double a, double b) => LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(a), LevelPlain.Of(b) });
    }
}
