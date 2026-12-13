// src/randomfight.js and src/eras.js (lane E-MODES): the Deadliest Warrior screen's Random fight. Two roster fighters of about the same cost and
// the same period, drawn by weight, not evenly (never two of one unit). Half the draws are two medieval-era fighters of different factions, a
// fifth two ring fighters, a tenth two gladiators, the rest any two that pass the rules. A pair is only ever matched on cost and period:
// strength is left to the bout.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Modes
{
    /// <summary>
    /// eras.js: the era a man fights in, by his weapon, else his kit, else his faction: 'ancient', 'medieval', 'earlyModern', 'modern', 'beasts'.
    /// The game's own reading (the Random fight's), read from his inputs; the table is eras.js's ERAS.
    /// </summary>
    public static class FightingEras
    {
        /// <summary>eras.js:11 ERAS.byFaction.</summary>
        public static OrderedMap<string, string> ByFaction => new OrderedMap<string, string>
        {
            ["gladiators"] = "ancient", ["romans"] = "ancient", ["knights"] = "medieval", ["steppe"] = "medieval", ["ottomans"] = "earlyModern", ["manchu"] = "earlyModern",
            ["mexica"] = "earlyModern", ["japanese"] = "earlyModern", ["chinese"] = "earlyModern", ["law"] = "modern", ["street"] = "modern", ["ring"] = "modern",
            ["machines"] = "modern", ["primates"] = "beasts",
        };

        /// <summary>eras.js:13 ERAS.byKit.</summary>
        public static OrderedMap<string, string> ByKit => new OrderedMap<string, string>
        {
            ["hanSoldier"] = "ancient", ["guanYu"] = "ancient",
            ["ironPagoda"] = "medieval", ["wuxia"] = "medieval", ["oyoroi"] = "medieval", ["samurai"] = "medieval", ["sohei"] = "medieval", ["saladin"] = "medieval", ["gaziAlp"] = "medieval",
            ["tournament"] = "earlyModern", ["conquistadorPlate"] = "earlyModern", ["conquistadorQuilted"] = "earlyModern",
            ["kungfu"] = "modern", ["imperialArmy"] = "modern",
        };

        /// <summary>eras.js:20 ERAS.byWeapon: a medieval foot soldier with a gun is pike and shot.</summary>
        public static OrderedMap<string, string> ByWeapon => new OrderedMap<string, string> { ["matchlock"] = "earlyModern" };

        private static string At(OrderedMap<string, string> map, string key) => key != null && map.TryGetValue(key, out string value) ? value : null;

        /// <summary>eras.js:24 fightingEraOf(inputs): his weapon's era, else his kit's, else his faction's ('modern' if none).</summary>
        public static string FightingEraOf(Tables t, MemoTables memo, BodyInputs inputs)
        {
            string weapon = inputs.Style != null && t.Moves.Styles.TryGetValue(inputs.Style, out StyleSpec style) ? style.Weapon : null;
            return At(ByWeapon, weapon) ?? At(ByKit, inputs.Outfit?.Kind) ?? At(ByFaction, Outfits.FactionOf(t, memo, inputs) ?? "none") ?? "modern";
        }
    }

    /// <summary>One Random fight draw: the kind of pair, and the two fighters (null for a roster with no fair pair at all).</summary>
    public sealed class FightDraw
    {
        public string Kind;
        public RosterCard[] Pair;
    }

    public sealed class RandomFight
    {
        /// <summary>randomfight.js:13 FIGHT_WEIGHTS: how often each kind of pair is drawn (they add up to one), in their order.</summary>
        public static OrderedMap<string, double> FightWeights => new OrderedMap<string, double> { ["medievalCross"] = 0.5, ["ring"] = 0.2, ["gladiators"] = 0.1, ["any"] = 0.2 };

        /// <summary>randomfight.js:16 COST_BAND: the dearer of a pair is at most this much more than the cheaper.</summary>
        public const double CostBand = 0.3;

        // randomfight.js:19 MEDIEVAL_ERAS: the eras the "medieval" draw covers.
        private static string[] MedievalEras => new string[] { "medieval", "earlyModern" };

        private sealed class FightMan
        {
            public RosterCard Warrior;
            public string Era;
            public double Cost;
        }

        private readonly Tables _t;
        private readonly MemoTables _memo;
        private readonly ArmyCost _cost;
        private readonly IReadOnlyList<RosterCard> _warriors;
        // randomfight.js:44 pairTables: every valid pair of each kind for a roster, worked out once (keyed by the roster list itself).
        private readonly List<(IReadOnlyList<RosterCard> Roster, OrderedMap<string, List<RosterCard[]>> Table)> _pairTables = new List<(IReadOnlyList<RosterCard>, OrderedMap<string, List<RosterCard[]>>)>();

        public RandomFight(Tables t, ArmyCost cost, RosterCards roster, MemoTables memo = null)
        {
            _t = t;
            _cost = cost;
            _warriors = roster.Warriors;
            _memo = memo ?? new MemoTables();
        }

        /// <summary>The roster's WARRIORS (randomDraw's default roster).</summary>
        public IReadOnlyList<RosterCard> Warriors => _warriors;

        private string EraOf(RosterCard warrior) => FightingEras.FightingEraOf(_t, _memo, warrior.Inputs);

        private double CostOf(RosterCard warrior) => _cost.ManCostOf(_memo, warrior.Inputs).Total;

        /// <summary>randomfight.js:22 KINDS: which pairs each kind of draw may take, beyond the cost and period rules.</summary>
        private static bool Allows(string kind, FightMan a, FightMan b)
        {
            switch (kind)
            {
                case "medievalCross": return Array.IndexOf(MedievalEras, a.Era) >= 0 && a.Warrior.Faction != b.Warrior.Faction;
                case "ring": return a.Warrior.Faction == "ring" && b.Warrior.Faction == "ring";
                case "gladiators": return a.Warrior.Faction == "gladiators" && b.Warrior.Faction == "gladiators";
                default: return true;
            }
        }

        /// <summary>randomfight.js:30 fairPair(a, b, costOf): whether two fighters are of about the same cost and in the same period.</summary>
        public bool FairPair(RosterCard a, RosterCard b, Func<RosterCard, double> costOf = null)
        {
            costOf ??= CostOf;
            double x = costOf(a), y = costOf(b);
            double low = x <= y ? x : y, high = x <= y ? y : x;
            return EraOf(a) == EraOf(b) && high <= low * (1 + CostBand);
        }

        /// <summary>randomfight.js:44 pairsOf(roster).</summary>
        private OrderedMap<string, List<RosterCard[]>> PairsOf(IReadOnlyList<RosterCard> roster)
        {
            for (int i = 0; i < _pairTables.Count; i++) if (ReferenceEquals(_pairTables[i].Roster, roster)) return _pairTables[i].Table;
            var men = new List<FightMan>(roster.Count);
            for (int i = 0; i < roster.Count; i++) men.Add(new FightMan { Warrior = roster[i], Era = EraOf(roster[i]), Cost = CostOf(roster[i]) });
            var table = new OrderedMap<string, List<RosterCard[]>>();
            foreach (KeyValuePair<string, double> kind in FightWeights) table[kind.Key] = new List<RosterCard[]>(); // js-for-of
            for (int i = 0; i < men.Count; i += 1)
            {
                for (int j = i + 1; j < men.Count; j += 1)
                {
                    FightMan a = men[i], b = men[j];
                    double low = a.Cost <= b.Cost ? a.Cost : b.Cost, high = a.Cost <= b.Cost ? b.Cost : a.Cost;
                    if (a.Era != b.Era || high > low * (1 + CostBand) || (a.Warrior.Unit ?? a.Warrior.Key) == (b.Warrior.Unit ?? b.Warrior.Key)) continue;
                    foreach (KeyValuePair<string, double> kind in FightWeights) if (Allows(kind.Key, a, b)) table[kind.Key].Add(new[] { a.Warrior, b.Warrior }); // js-for-of
                }
            }
            _pairTables.Add((roster, table));
            return table;
        }

        /// <summary>
        /// randomfight.js:63 randomDraw(random, roster): the kind of pair the weights gave (`any` where that kind has no pair to give), and the two
        /// fighters in a random order (null for a roster with no fair pair at all). `random` gives a number in [0, 1), so a seed gives the same draw.
        /// </summary>
        public FightDraw RandomDraw(Func<double> random, IReadOnlyList<RosterCard> roster = null)
        {
            OrderedMap<string, List<RosterCard[]>> table = PairsOf(roster ?? _warriors);
            double roll = random();
            string kind = "any";
            foreach (KeyValuePair<string, double> weight in FightWeights) // js-for-of
            {
                kind = weight.Key;
                roll -= weight.Value;
                if (roll < 0) break;
            }
            // (A kind with no valid pair falls through to any two that pass the rules.)
            if (table[kind].Count == 0) kind = "any";
            List<RosterCard[]> pairs = table[kind];
            if (pairs.Count == 0) return new FightDraw { Kind = kind, Pair = null };
            RosterCard[] pair = pairs[(int)Js.Min(pairs.Count - 1, Math.Floor(random() * pairs.Count))];
            return new FightDraw { Kind = kind, Pair = random() < 0.5 ? new[] { pair[0], pair[1] } : new[] { pair[1], pair[0] } };
        }

        /// <summary>randomfight.js:82 randomPair(random, roster): two roster fighters for a Random fight.</summary>
        public RosterCard[] RandomPair(Func<double> random, IReadOnlyList<RosterCard> roster = null) => RandomDraw(random, roster).Pair;
    }
}
