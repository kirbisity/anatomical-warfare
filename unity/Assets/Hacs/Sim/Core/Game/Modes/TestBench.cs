// src/testbench.js (lane E-MODES): the rosters' Test buttons, a small fight set up to try an entry out, built as plain data and fought through
// the menus' own way into a one-on-one (main.js testBench). A bench is { kind, player, opponents, posts, opponentMode, place }:
//   player        the man played (inputs), on the red side;
//   opponents     the blue side (inputs), one or more;
//   posts         where each stands (Modes/BenchPosts.cs: { red, blue, hold }), or none (the bout's own line-up);
//   opponentMode  'passive': the blue side stands still (the step's standStill); 'hold': each holds his post and fights only a man come within
//                 his reach, a shooter only one within GAUNTLET.hold.shootWithin (a standing Hold); 'fight': it fights as it would;
//   place         where (the sandbox's places, props/arenasize.js).
// - Test armour: he wears the set, his hands empty, in the middle of the Colosseum; four unarmoured men hold its far corners, with a
//   matchlock, an odachi, a two-handed war spear and a war hammer; he walks up to whichever he likes, and that man goes for him.
// - Test weapon: he holds it; three men stand still in front of him: unarmoured, a common soldier's mail, full plate.
// - Test unit: he plays the unit against another of the same broad class (BenchClass) within a wide band of his rating (BenchFoes), drawn at
//   random each time; that man fights.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Modes
{
    /// <summary>A bench (testbench.js's): plain data a one-on-one is set up from.</summary>
    public sealed class BenchSetup
    {
        /// <summary>'armour' | 'weapon' | 'unit'.</summary>
        public string Kind;
        /// <summary>The roster entry's id.</summary>
        public string Id;
        /// <summary>The unit bench's opponent's id (else null).</summary>
        public string Foe;
        /// <summary>The armour bench's weapons, one a man (else null).</summary>
        public string[] Weapons;
        public BodyInputs Player;
        public List<BodyInputs> Opponents;
        public StandPosts Posts;
        /// <summary>'passive' | 'hold' | 'fight'.</summary>
        public string OpponentMode;
        public string Place;
    }

    /// <summary>A kit of the weapon bench's men: its outfit kind and set key.</summary>
    public sealed class BenchKit
    {
        public readonly string Kind, Set;
        public BenchKit(string kind, string set) { Kind = kind; Set = set; }
    }

    public sealed class Benches
    {
        // testbench.js:26 BENCH_MODEL: the man the armour and the weapon benches are fought by and on: one man of middling build.
        private const double ModelHeightCm = 178, ModelAge = 30, ModelExercise = 0.6, ModelCalories = 3400;
        private const string ModelFrame = "medium";

        /// <summary>testbench.js:29 BENCH_KITS: none, the common foot soldier's (a mail-shirted footman), full plate; in that order.</summary>
        public static OrderedMap<string, BenchKit> BenchKits => new OrderedMap<string, BenchKit>
        {
            ["bare"] = new BenchKit("commoner", "own"),
            ["soldier"] = new BenchKit("footman", "mail"),
            ["plate"] = new BenchKit("knight", "sallet"),
        };

        /// <summary>testbench.js:46 GAUNTLET: the armour bench's place, its four weapons, how far in from each wall (m), and the standing Hold.</summary>
        public static class Gauntlet
        {
            public const string Place = "colosseum";
            public static string[] Weapons => new string[] { "matchlock", "odachi", "longSpear", "warhammer" };
            public const double Corner = 2.2;
            public static HoldSpec Hold() => new HoldSpec { ShootWithin = 7, Engage = 1.5, Leash = 2.5 };
        }

        /// <summary>testbench.js:89 BENCH_NEAREST: how many of the nearest the unit bench's opponent is drawn from where nobody else is of his class.</summary>
        public const int BenchNearest = 6;

        /// <summary>testbench.js:128 BENCH_BAND: his own class within x1/band to x band of his rating, the band doubled until it holds `fewest`.</summary>
        public const double BenchBand = 2;
        public const int BenchFewest = 4;

        private readonly Rosters _r;
        private readonly PlaceArenas _places;

        public Benches(Rosters rosters, PlaceArenas places)
        {
            _r = rosters;
            _places = places;
        }

        private Tables T => _r.T;

        /// <summary>testbench.js:36 benchMan(kind, set, { name, style = 'unskilled' }): a man of the model's build in a set, fighting in `style`.</summary>
        public BodyInputs BenchMan(string kind, string set, string name = null, string style = "unskilled") =>
            BodyInputs.JsWith(_r.Preset("amateur"), ("heightCm", ModelHeightCm), ("frame", ModelFrame), ("age", ModelAge), ("exercise", ModelExercise), ("calories", ModelCalories),
                ("name", name ?? (object)JsValue.Undefined), ("style", style), ("outfit", Rosters.OutfitLiteral(kind, Outfits.FirstDesignOf(T, _r.Memo, kind, set))), ("accessories", new string[0]), ("mounted", false));

        /// <summary>
        /// testbench.js:52 armourBench(entry): the set worn by the player, his hands empty, in the middle of the Colosseum; GAUNTLET's four
        /// unarmoured men in its corners, each with his weapon and holding his post (opponentMode 'hold').
        /// </summary>
        public BenchSetup ArmourBench(ArmourEntry entry)
        {
            string[] weapons = Gauntlet.Weapons;
            Arena arena = _places.Of(Gauntlet.Place);
            double x = arena.HalfX - Gauntlet.Corner;
            double z = arena.HalfZ - Gauntlet.Corner;
            var corners = new List<double[]> { new[] { x, z }, new[] { x, -z }, new[] { -x, z }, new[] { -x, -z } };
            var opponents = new List<BodyInputs>();
            var blue = new List<double[]>();
            BenchKit bare = BenchKits["bare"];
            for (int i = 0; i < weapons.Length; i++)
            {
                // (Each named for his weapon: his name is his tag in the fight.)
                opponents.Add(BenchMan(bare.Kind, bare.Set, JsObj.At(T.Weapons.Weapons, weapons[i]).Label, Hands.StyleForWeapon(T, weapons[i])));
                blue.Add(corners[i]);
            }
            return new BenchSetup
            {
                Kind = "armour", Id = entry.Id, Weapons = weapons, Player = BenchMan(entry.Kind, entry.Key, "Tester"), Opponents = opponents,
                Posts = new StandPosts { Red = new double[] { 0, 0 }, Blue = blue, Hold = Gauntlet.Hold() }, OpponentMode = "hold", Place = Gauntlet.Place,
            };
        }

        /// <summary>testbench.js:70 benchStyleFor(entry): the style a weapon roster entry is held in: its carrier's if he does, else the first that does.</summary>
        public string BenchStyleFor(WeaponEntry entry)
        {
            var holds = new List<string>();
            for (int i = 0; i < entry.Styles.Count; i++)
            {
                StyleSpec style = _r.Style(entry.Styles[i]);
                if ((entry.Shield ? style.Shield : style.Weapon) == entry.Key) holds.Add(entry.Styles[i]);
            }
            if (entry.PricedOn != null && holds.Contains(entry.PricedOn.Style)) return entry.PricedOn.Style;
            return holds.Count > 0 ? holds[0] : Hands.StyleForWeapon(T, entry.Key);
        }

        /// <summary>testbench.js:77 weaponBench(entry): the weapon held by the man it is priced on (on foot), three men still before him in the three kits.</summary>
        public BenchSetup WeaponBench(WeaponEntry entry)
        {
            BodyInputs carrier = BodyInputsClone.Of(entry.PricedOn ?? T.Body.Presets["contender"]);
            carrier.JsDelete("arms");
            carrier.JsDelete("sidearm");
            var opponents = new List<BodyInputs>();
            int n = 0;
            foreach (KeyValuePair<string, BenchKit> kit in BenchKits) opponents.Add(BenchMan(kit.Value.Kind, kit.Value.Set, "Dummy " + Js.NumberToString(++n))); // js-for-of
            return new BenchSetup
            {
                Kind = "weapon", Id = entry.Id, Player = BodyInputs.JsWith(carrier, ("name", carrier.Name ?? "Tester"), ("style", BenchStyleFor(entry)), ("mounted", false)),
                Opponents = opponents, OpponentMode = "passive", Place = "colosseum",
            };
        }

        /// <summary>testbench.js:92 strengthGap(entry, other): the log of their ratings' ratio, else of their prices'.</summary>
        private static double StrengthGap(UnitEntry entry, UnitEntry other) =>
            Js.Or(entry.Rating, 0) != 0 && Js.Or(other.Rating, 0) != 0
                ? Math.Abs(JsMath.Log(other.Rating.Value / entry.Rating.Value))
                : Math.Abs(JsMath.Log(Js.Or(other.Price, 1) / Js.Or(entry.Price, 1)));

        private static bool Rated(UnitEntry entry) => Js.Or(entry.Rating, 0) != 0;

        /// <summary>testbench.js:97 similarUnits(entry, roster, count): the units nearest in strength (those with a rating first); never himself.</summary>
        public static List<UnitEntry> SimilarUnits(UnitEntry entry, IReadOnlyList<UnitEntry> roster, int count = BenchNearest)
        {
            var near = new List<(UnitEntry Other, double Gap)>();
            for (int i = 0; i < roster.Count; i++)
                if (roster[i].Id != entry.Id) near.Add((roster[i], StrengthGap(entry, roster[i]) + (Rated(entry) && Rated(roster[i]) ? 0 : 10)));
            Js.StableSort(near, (a, b) => a.Gap - b.Gap != 0 ? a.Gap - b.Gap : string.CompareOrdinal(a.Other.Id, b.Other.Id) < 0 ? -1 : 1);
            var picked = new List<UnitEntry>();
            for (int i = 0; i < near.Count && i < count; i++) picked.Add(near[i].Other);
            return picked;
        }

        /// <summary>
        /// testbench.js:109 benchClass(inputs): a man's broad class for a duel: a machine ('gunMachine' if it shoots), an animal, a rider ('horse'), a
        /// shooter with a gun ('gun') or a bow ('bow': or a crossbow, a dart), a man with a hand weapon ('blade'), or with empty hands ('hand').
        /// </summary>
        public string BenchClass(BodyInputs inputs)
        {
            StyleSpec style = _r.Style(inputs.Style);
            if (inputs.Build?.Rigid == true) return style?.Ranged != null ? "gunMachine" : "machine";
            if (inputs.Build?.Bite != null) return "animal";
            if (HorsesFns.IsMounted(T, _r.Memo, inputs)) return "horse";
            WeaponSpec weapon = !string.IsNullOrEmpty(style?.Weapon) ? JsObj.At(T.Weapons.Weapons, style.Weapon) : null;
            if (style?.Ranged != null) return weapon != null && weapon.Bow != true && weapon.Shot?.Bolt != true ? "gun" : "bow";
            return weapon != null ? "blade" : "hand";
        }

        /// <summary>testbench.js:131 benchFoes(entry, roster): his own class within the band; with none of his class, the nearest of any.</summary>
        public List<UnitEntry> BenchFoes(UnitEntry entry, IReadOnlyList<UnitEntry> roster)
        {
            string kind = BenchClass(entry.Inputs);
            var mates = new List<UnitEntry>();
            for (int i = 0; i < roster.Count; i++) if (roster[i].Id != entry.Id && BenchClass(roster[i].Inputs) == kind) mates.Add(roster[i]);
            if (mates.Count == 0) return SimilarUnits(entry, roster);
            int fewest = mates.Count < BenchFewest ? mates.Count : BenchFewest;
            for (double band = BenchBand; ; band *= 2)
            {
                var within = new List<UnitEntry>();
                for (int i = 0; i < mates.Count; i++) if (StrengthGap(entry, mates[i]) <= JsMath.Log(band)) within.Add(mates[i]);
                if (within.Count >= fewest) return within;
            }
        }

        /// <summary>
        /// testbench.js:146 unitBench(entry, roster, random, previous): the unit played against one of his class and band, drawn with `random` (0..1),
        /// never `previous` (the last one's id) where there is another; the other fights (on the field if either rides, else the Colosseum).
        /// </summary>
        public BenchSetup UnitBench(UnitEntry entry, IReadOnlyList<UnitEntry> roster, Func<double> random, string previous = null)
        {
            List<UnitEntry> pool = BenchFoes(entry, roster);
            List<UnitEntry> fresh = pool.Count > 1 ? pool.FindAll(other => other.Id != previous) : pool;
            UnitEntry foe = fresh[(int)Js.Min(fresh.Count - 1, Math.Floor(random() * fresh.Count))];
            bool mounted = entry.Inputs.Mounted == true || foe.Inputs.Mounted == true;
            return new BenchSetup
            {
                Kind = "unit", Id = entry.Id, Foe = foe.Id, Player = BodyInputsClone.Of(entry.Inputs), Opponents = new List<BodyInputs> { BodyInputsClone.Of(foe.Inputs) },
                OpponentMode = "fight", Place = mounted ? "field" : "colosseum",
            };
        }
    }
}
