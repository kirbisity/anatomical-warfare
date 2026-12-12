// src/story/battles/korea.js (slice B3-S2), line for line: what the Korea battles (02-05) share, the hero and his living comrades made into fighters of
// the battle, placed where a man of his rank stood, and the armies set down where the battle had them. A side is `{ men, places }` (KoreaSide); the
// world's own metres, red at -x, blue at +x.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>A side's men and their places (`{ men: [inputs], places: [[x, z]] }`).</summary>
    public sealed class KoreaSide
    {
        public readonly List<BodyInputs> Men = new List<BodyInputs>();
        public readonly List<double[]> Places = new List<double[]>();

        /// <summary>`red.men.push(...part.men); red.places.push(...part.places)`.</summary>
        public void Add(KoreaSide part)
        {
            Men.AddRange(part.Men);
            Places.AddRange(part.Places);
        }

        public void Add(BodyInputs man, double x, double z)
        {
            Men.Add(man);
            Places.Add(new[] { x, z });
        }
    }

    /// <summary>koreaSeat's `{ hero, comrades }`: indices into the side.</summary>
    public sealed class KoreaSeat
    {
        public int Hero;
        public OrderedMap<string, int> Comrades = new OrderedMap<string, int>(true);
    }

    /// <summary>koreaAssemble's `{ fighters, layouts, player, comrades }`: indices into `fighters`.</summary>
    public sealed class KoreaBuilt
    {
        public List<StoryFighter> Fighters;
        public double[][] RedLayout;
        public double[][] BlueLayout;
        public int Player;
        public OrderedMap<string, int> Comrades = new OrderedMap<string, int>(true);

        public double[][] LayoutOf(string corner) => corner == "red" ? RedLayout : BlueLayout;
    }

    public sealed class StoryKorea
    {
        private readonly Tables _t;
        private readonly CastMakers _cast;

        public StoryKorea(Tables t, CastMakers cast)
        {
            _t = t;
            _cast = cast;
        }

        /// <summary>korea.js:14 KOREA_KIT: the outfit kind by a man's rank (the life's `kit` for the hero, where it gives one).</summary>
        public static string KitOfRank(JsValue rank)
        {
            if (StoryJs.Same(rank, "soldier")) return "mingGarrison";
            if (StoryJs.Same(rank, "squadLeader")) return "mingBrigandine";
            if (StoryJs.Same(rank, "officer")) return "mingElite";
            return null;
        }

        /// <summary>korea.js:16 KOREA_CAST_RANK: the rank each kit is cast as (cast.js mingSoldier), for a stand-in man's build.</summary>
        private static string CastRankOf(string kit) => kit switch
        {
            "mingGarrison" => "garrison",
            "mingBrigandine" => "brigandine",
            "mingEliteInfantry" => "eliteInfantry",
            "mingElite" => "elite",
            _ => null,
        };

        /// <summary>korea.js:19 koreaAge(born, year): his age in a battle's year (never under 16); undefined (null) where he has no birth year.</summary>
        private static double? Age(JsValue born, double year) =>
            StoryJs.IsFinite(born) ? Js.Max(16, year - born.Number) : (double?)null;

        /// <summary>
        /// korea.js:27 koreaFighter(man, { year, kit, style, design }): a man of the life (the hero, or a comrade) as a fighter of this battle: his own
        /// body, in his rank's kit, with the weapon of the place he stands in. `design`: the army's colour for each kit.
        /// </summary>
        public BodyInputs Fighter(JsValue man, double year, string kit, string style, IReadOnlyDictionary<string, double> design)
        {
            JsValue given = StoryJs.Get(man, "inputs");
            BodyInputs inputs = given.IsNullish ? new BodyInputs() : BodyInputsClone.Of(StoryJs.InputsOf(given));
            string kind = kit ?? inputs.Outfit?.Kind ?? "mingGarrison";
            double? age = Age(StoryJs.Get(man, "born"), year) ?? inputs.Age;
            JsValue name = StoryJs.Opt(StoryJs.Opt(man, "name"), "en");
            double? drawn = design != null && design.TryGetValue(kind, out double colour) ? colour : (double?)null;
            double designOf = drawn ?? inputs.Outfit?.Design ?? 0;
            BodyOutfit outfit = inputs.Outfit != null ? BodyOutfit.JsWith(inputs.Outfit, ("kind", kind), ("design", designOf)) : BodyOutfit.JsLiteral(("kind", kind), ("design", designOf));
            var changes = new List<(string, object)> { ("name", name.IsNullish ? inputs.Name : name.Text), ("style", style ?? inputs.Style) };
            if (age.HasValue) changes.Add(("age", age.Value));
            changes.Add(("outfit", outfit));
            return Hacs.Sim.Bodies.NormaliseInputs(_t, BodyInputs.JsWith(inputs, changes.ToArray()));
        }

        /// <summary>korea.js:41 koreaComrades(life): the comrades still living, closest first (bond, then rank), as they would stand by him.</summary>
        public static List<JsValue> Comrades(JsValue life)
        {
            var living = new List<JsValue>();
            List<JsValue> all = StoryJs.ListOf(StoryJs.Coalesce(StoryJs.Get(life, "comrades"), StoryJs.Arr())) ?? new List<JsValue>();
            for (int i = 0; i < all.Count; i++)
            {
                JsValue alive = StoryJs.Get(all[i], "alive"); // `comrade.alive !== false`
                if (!(alive.Kind == JsKind.Bool && !alive.Bool)) living.Add(all[i]);
            }
            Js.StableSort(living, (a, b) =>
            {
                double bond = StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Get(b, "bond"), JsValue.Of(0))) - StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Get(a, "bond"), JsValue.Of(0)));
                if (bond != 0 && !double.IsNaN(bond)) return bond;
                return RankOrder(StoryJs.Get(a, "rank")) - RankOrder(StoryJs.Get(b, "rank"));
            });
            return living;
        }

        private static double RankOrder(JsValue rank) => StoryJs.Same(rank, "officer") ? 0 : StoryJs.Same(rank, "squadLeader") ? 1 : StoryJs.Same(rank, "soldier") ? 2 : 3;

        /// <summary>korea.js:47 koreaHeroKit(life): the hero's own kit: the life's, else his rank's.</summary>
        public static string HeroKit(JsValue life)
        {
            JsValue kit = StoryJs.Get(life, "kit");
            if (!kit.IsNullish) return kit.Text;
            return KitOfRank(StoryJs.Get(life, "rank")) ?? "mingGarrison";
        }

        // The Ming kits from least to most protection (outfits.js): the hemp vest, the brigandine, Qi's elite infantry's, the retainer's.
        private static readonly string[] KitOrder = { "mingGarrison", "mingBrigandine", "mingEliteInfantry", "mingElite" };

        /// <summary>korea.js:55 koreaKitFor(rankKit, placeKit): what a man wears in the place he is given: what that place was issued, or his rank's kit where that is better.</summary>
        public static string KitFor(string rankKit, string placeKit)
        {
            int rank = Array.IndexOf(KitOrder, rankKit);
            int place = Array.IndexOf(KitOrder, placeKit);
            return place > rank ? placeKit : rankKit;
        }

        /// <summary>korea.js:62 koreaLayout(corner, places): a side's layout from world places ([x, z] each, in the side's cast order).</summary>
        public static double[][] Layout(string corner, List<double[]> places)
        {
            double sign = corner == "red" ? -1 : 1;
            var layout = new double[places.Count][];
            for (int i = 0; i < layout.Length; i++) layout[i] = new[] { sign * places[i][0], sign * places[i][1] };
            return layout;
        }

        /// <summary>korea.js:73 koreaAssemble: the battle's fighters and the indices the engine reads, from each side's men and places in order.</summary>
        public static KoreaBuilt Assemble(KoreaSide red, KoreaSide blue, string heroCorner, int hero, OrderedMap<string, int> comrades)
        {
            var fighters = new List<StoryFighter>();
            for (int i = 0; i < red.Men.Count; i++) fighters.Add(new StoryFighter(red.Men[i], "red"));
            for (int i = 0; i < blue.Men.Count; i++) fighters.Add(new StoryFighter(blue.Men[i], "blue"));
            int offset = heroCorner == "red" ? 0 : red.Men.Count;
            var built = new KoreaBuilt { Fighters = fighters, RedLayout = Layout("red", red.Places), BlueLayout = Layout("blue", blue.Places), Player = offset + hero };
            foreach (var member in comrades) built.Comrades[member.Key] = offset + member.Value; // js-for-of
            return built;
        }

        /// <summary>korea.js:86 koreaStandIn(random, style, kit, { people, design }): a stand-in Ming soldier of the same army, for a place the life does not fill.</summary>
        public BodyInputs StandIn(Rng random, string style, string kit, string people, IReadOnlyDictionary<string, double> design)
        {
            double? colour = design != null && design.TryGetValue(kit, out double drawn) ? drawn : (double?)null;
            return _cast.MingSoldier(random, style, CastRankOf(kit) ?? "brigandine", people, colour);
        }

        /// <summary>
        /// korea.js:94 koreaRows({ at, styles, abreast, spacing, rowSpacing, back, make }): a body of men in rows, `styles` in order, `abreast` to a row
        /// `spacing` m apart, rows `rowSpacing` m behind each other (`back`: -1 for a side facing +x), the first row's middle at `at`.
        /// </summary>
        public static KoreaSide Rows(double[] at, IReadOnlyList<string> styles, double abreast, double spacing, double rowSpacing, double back, Func<string, BodyInputs> make)
        {
            var side = new KoreaSide();
            for (int index = 0; index < styles.Count; index++)
            {
                double row = Math.Floor(index / abreast);
                double inRow = Js.Min(abreast, styles.Count - row * abreast);
                side.Men.Add(make(styles[index]));
                side.Places.Add(new[] { at[0] + back * row * rowSpacing, at[1] + ((index % abreast) - (inRow - 1) / 2) * spacing });
            }
            return side;
        }

        /// <summary>korea.js:107 koreaStyles(counts): styles from counts (`{ style: n }`), in the order given.</summary>
        public static List<string> Styles(params (string Style, int Count)[] counts)
        {
            var styles = new List<string>();
            for (int i = 0; i < counts.Length; i++) for (int k = 0; k < counts[i].Count; k++) styles.Add(counts[i].Style);
            return styles;
        }

        /// <summary>
        /// korea.js:116 koreaSeat(life, side, { at, year, design }): the hero and his living comrades seated in a side already cast and placed (`side`
        /// changed in place): the hero in the place nearest `at` (on foot), each comrade in the next nearest to the hero's, closest bond first.
        /// </summary>
        public KoreaSeat Seat(JsValue life, KoreaSide side, double[] at, double year, IReadOnlyDictionary<string, double> design)
        {
            double Distance(int index, double[] to) => JsMath.Hypot(side.Places[index][0] - to[0], side.Places[index][1] - to[1]);
            var indices = new List<int>();
            for (int i = 0; i < side.Men.Count; i++) if (side.Men[i].Mounted != true) indices.Add(i);
            int hero = indices[0];
            for (int i = 0; i < indices.Count; i++) if (Distance(indices[i], at) < Distance(hero, at)) hero = indices[i];
            double[] seat = side.Places[hero];
            side.Men[hero] = Fighter(StoryJs.Get(life, "hero"), year, KitFor(HeroKit(life), side.Men[hero].Outfit?.Kind), side.Men[hero].Style, design);
            var near = new List<int>();
            for (int i = 0; i < indices.Count; i++) if (indices[i] != hero) near.Add(indices[i]);
            Js.StableSort(near, (a, b) => Distance(a, seat) - Distance(b, seat));
            var seated = new KoreaSeat { Hero = hero };
            List<JsValue> comrades = Comrades(life);
            for (int k = 0; k < comrades.Count && k < near.Count; k++)
            {
                JsValue comrade = comrades[k];
                int index = near[k];
                string rankKit = KitOfRank(StoryJs.Get(comrade, "rank")) ?? "mingGarrison";
                side.Men[index] = Fighter(comrade, year, KitFor(rankKit, side.Men[index].Outfit?.Kind), side.Men[index].Style, design);
                seated.Comrades[StoryJs.ToStr(StoryJs.Get(comrade, "id"))] = index;
            }
            return seated;
        }

        /// <summary>korea.js:128 koreaRowOf(life, rows): how far back of the front a man of this rank and place stands: the hero's row in an attack.</summary>
        public static double[] RowOf(JsValue life, IReadOnlyDictionary<string, double[]> rows)
        {
            JsValue rank = StoryJs.Get(life, "rank");
            if (StoryJs.Same(rank, "officer")) return rows["officer"];
            if (StoryJs.Same(rank, "squadLeader")) return rows["squadLeader"];
            JsValue place = StoryJs.Get(life, "place");
            return place.Kind == JsKind.String && rows.TryGetValue(place.Text, out double[] own) ? own : rows["front"];
        }
    }
}
