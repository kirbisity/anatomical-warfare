// src/story/scenes/sets.js (slice B3-S3): story mode's staged sets: the places a scene or a remembered moment is played in when it is not the battle's own
// field. A set is data (STORY_SETS, StoryScenesTables: the place and its air, the props on the ground, the figures each by who he is in the life or by
// a role, and how he stands); StorySets.Setup turns it into what a battle's setup is (StorySetup) so the page shows it as it shows a battle, and the
// scene (Scenes.cs) places and poses the figures on it. Every figure is the game's own man: built by cast.js (CastMakers), dressed by outfits.js.
// What it calls that another lane ports goes through SceneSetsPending: cast.js starvedRebel (B3-S).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Story
{
    /// <summary>sets.js:22 STORY_SET.poses[pose]: `{ share, lean, behind? }`.</summary>
    public sealed class PoseSpec
    {
        public double Share, Lean;
        public bool Behind;
    }

    /// <summary>A hand let down by his side (`ahead`, `out` of height, the arm `hang` of its length).</summary>
    public sealed class HandSpec
    {
        public double Ahead, Out, Hang;

        public static HandSpec Of(JsValue hand) => new HandSpec { Ahead = StoryJs.Get(hand, "ahead").Number, Out = StoryJs.Get(hand, "out").Number, Hang = StoryJs.Get(hand, "hang").Number };
    }

    /// <summary>sets.js:49 STORY_SET.ease, typed.</summary>
    public sealed class EaseSpec
    {
        public readonly HandSpec Hand, LowHand;
        public readonly double GroundedFrom, GroundedMost, GroundedLean, GroundedFloor, StanceStagger;
        public readonly double[] GroundedHand, LowDir, CarriedHand, CarriedDir, Shield;
        public readonly double VaryRoll, VaryHipYaw, VaryTwist, VaryHead, VaryLean, SwayRoll, SwayHz;
        private readonly JsValue _stance;

        public EaseSpec(JsValue ease)
        {
            Hand = HandSpec.Of(StoryJs.Get(ease, "hand"));
            JsValue grounded = StoryJs.Get(ease, "grounded"), low = StoryJs.Get(ease, "low"), carried = StoryJs.Get(ease, "carried"), vary = StoryJs.Get(ease, "vary"), sway = StoryJs.Get(ease, "sway");
            GroundedFrom = StoryJs.Get(grounded, "from").Number;
            GroundedHand = SceneSpec.Numbers(StoryJs.Get(grounded, "hand"));
            GroundedMost = StoryJs.Get(grounded, "most").Number;
            GroundedLean = StoryJs.Get(grounded, "lean").Number;
            GroundedFloor = StoryJs.Get(grounded, "floor").Number;
            LowHand = HandSpec.Of(StoryJs.Get(low, "hand"));
            LowDir = SceneSpec.Numbers(StoryJs.Get(low, "dir"));
            CarriedHand = SceneSpec.Numbers(StoryJs.Get(carried, "hand"));
            CarriedDir = SceneSpec.Numbers(StoryJs.Get(carried, "dir"));
            Shield = SceneSpec.Numbers(StoryJs.Get(ease, "shield"));
            _stance = StoryJs.Get(ease, "stance");
            StanceStagger = StoryJs.Get(_stance, "stagger").Number;
            VaryRoll = StoryJs.Get(vary, "roll").Number;
            VaryHipYaw = StoryJs.Get(vary, "hipYaw").Number;
            VaryTwist = StoryJs.Get(vary, "twist").Number;
            VaryHead = StoryJs.Get(vary, "head").Number;
            VaryLean = StoryJs.Get(vary, "lean").Number;
            SwayRoll = StoryJs.Get(sway, "roll").Number;
            SwayHz = StoryJs.Get(sway, "hz").Number;
        }

        /// <summary>`{ ...spec.stance, stagger }`: a new object, the stance's keys in their order.</summary>
        public JsValue StanceWith(double stagger)
        {
            JsValue stance = StoryJs.Spread(_stance);
            StoryJs.Set(stance, "stagger", JsValue.Of(stagger));
            return stance;
        }
    }

    /// <summary>sets.js:62 STORY_SET.walk.</summary>
    public sealed class WalkSpec
    {
        public double Pace, Stop, Run, Slow, Short;
    }

    /// <summary>sets.js:18 STORY_SET, typed.</summary>
    public sealed class SetSpec
    {
        public readonly Dictionary<string, PoseSpec> Poses = new Dictionary<string, PoseSpec>();
        public readonly EaseSpec Ease;
        public readonly double RestAhead, RestUp, RestApart, WomanHeight, CarrierExercise, ArenaHalfX, ArenaHalfZ;
        public readonly WalkSpec Walk;
        public readonly double[][] ChildHeight;
        public readonly JsValue Clothes;

        public SetSpec(JsValue set)
        {
            foreach (string key in StoryJs.Keys(StoryJs.Get(set, "poses")))
            {
                JsValue pose = StoryJs.Get(StoryJs.Get(set, "poses"), key);
                Poses[key] = new PoseSpec { Share = StoryJs.Get(pose, "share").Number, Lean = StoryJs.Get(pose, "lean").Number, Behind = StoryJs.Truthy(StoryJs.Get(pose, "behind")) };
            }
            Ease = new EaseSpec(StoryJs.Get(set, "ease"));
            JsValue rest = StoryJs.Get(set, "rest"), walk = StoryJs.Get(set, "walk"), arena = StoryJs.Get(set, "arena");
            RestAhead = StoryJs.Get(rest, "ahead").Number;
            RestUp = StoryJs.Get(rest, "up").Number;
            RestApart = StoryJs.Get(rest, "apart").Number;
            Walk = new WalkSpec { Pace = StoryJs.Get(walk, "pace").Number, Stop = StoryJs.Get(walk, "stop").Number, Run = StoryJs.Get(walk, "run").Number, Slow = StoryJs.Get(walk, "slow").Number, Short = StoryJs.Get(walk, "short").Number };
            List<JsValue> table = StoryJs.ListOf(StoryJs.Get(set, "childHeight"));
            ChildHeight = new double[table.Count][];
            for (int i = 0; i < table.Count; i++) ChildHeight[i] = SceneSpec.Numbers(table[i]);
            WomanHeight = StoryJs.Get(set, "womanHeight").Number;
            CarrierExercise = StoryJs.Get(set, "carrierExercise").Number;
            ArenaHalfX = StoryJs.Get(arena, "halfX").Number;
            ArenaHalfZ = StoryJs.Get(arena, "halfZ").Number;
            Clothes = StoryJs.Get(set, "clothes");
        }
    }

    /// <summary>
    /// What a battle's setup is, and a set's (sets.js:214 storySetSetup's `{ fighters, options, view, camera, cameras, player, comrades, figures, set }`; the battles'
    /// `{ fighters, options, player, comrades, view, squad, slot, storm, names, superior }`, runner.js:261-312). Slice B3-S2's battles make theirs as this shape.
    /// </summary>
    public sealed class StorySetup
    {
        public List<WorldEntry> Fighters = new List<WorldEntry>();
        public WorldOptions Options;
        /// <summary>`view`: `{ scene, weather, camera, roam?, day? }` as the page reads it (a plain value).</summary>
        public JsValue View = JsValue.Null;
        public SceneCamera Camera;
        public Dictionary<string, SceneCamera> Cameras = new Dictionary<string, SceneCamera>();
        public int Player;
        /// <summary>`comrades`: who -> index into `fighters`, in the order set.</summary>
        public OrderedMap<string, int> Comrades = new OrderedMap<string, int>(true);
        public List<SceneFigure> Figures;
        public JsValue Set = JsValue.Undefined;
        /// <summary>A set's props on the ground (`arena.works.props`: the census has no such key in the works yet: the viewer's).</summary>
        public JsValue Props = JsValue.Undefined;
        /// <summary>A battle's own: his squad (indices), his place (`slot: { x, z }`), `storm`, the names by index, and the man over him.</summary>
        public List<int> Squad;
        public double[] Slot;
        public bool? Storm;
        public Dictionary<int, JsValue> Names;
        public int? Superior;
    }

    /// <summary>What sets.js calls that another lane ports (the C8 pattern).</summary>
    internal static class SceneSetsPending
    {
        /// <summary>cast.js:288 starvedRebel(random): a starved rebel's inputs (B3-S: Cast.Makers.Rebels.cs).</summary>
        internal static BodyInputs StarvedRebel(Rng random) => throw new NotPortedException("cast.js:288 starvedRebel (B3-S)");
    }

    public sealed class StorySets
    {
        private readonly Tables _t;
        private readonly CastMakers _cast;
        private readonly StoryLife _life;
        private readonly SetSpec _set;
        private readonly JsValue _sets;

        public StorySets(Tables t, CastMakers cast, StoryLife life, StoryScenesTables tables, SetSpec set)
        {
            _t = t;
            _cast = cast;
            _life = life;
            _set = set;
            _sets = tables.StorySets;
            StarvedRebel = SceneSetsPending.StarvedRebel;
        }

        /// <summary>cast.js starvedRebel: the cast maker sets.js builds the people from (B3-S's port, once it lands).</summary>
        public Func<Rng, BodyInputs> StarvedRebel;

        /// <summary>sets.js:277 STORY_SETS[id].</summary>
        public JsValue SetOf(string id) => StoryJs.Get(_sets, id);

        public SetSpec Spec => _set;

        /// <summary>sets.js:83 storyChildHeight: a child's height (cm) at an age.</summary>
        public double ChildHeight(double age)
        {
            double[][] table = _set.ChildHeight;
            if (age <= table[0][0]) return table[0][1];
            for (int index = 1; index < table.Length; index += 1)
            {
                double a = table[index][0], h = table[index][1];
                double a0 = table[index - 1][0], h0 = table[index - 1][1];
                if (age <= a) return Js.Round(h0 + ((h - h0) * (age - a0)) / (a - a0));
            }
            return table[table.Length - 1][1];
        }

        /// <summary>sets.js:95 setHash: a string hash, for a stable seed per figure.</summary>
        private static uint Hash(string text) => StoryLife.Hash(text);

        private BodyInputs With(BodyInputs inputs, params (string Key, object Value)[] changes) => _cast.With(inputs, changes);

        private BodyInputs Normalise(BodyInputs inputs) => _cast.Normalise(inputs);

        private static BodyOutfitColors ColorsOf(JsValue clothes) => BodyOutfitColors.JsLiteral(("top", StoryJs.Get(clothes, "top").Text), ("bottom", StoryJs.Get(clothes, "bottom").Text));

        /// <summary>sets.js:102 setCivilian: plain people's clothes and looks: the commoner's tunic, a woman's or a child's build.</summary>
        public BodyInputs Civilian(Rng random, string sex, double age, double heightCm, JsValue clothes, string hair = null)
        {
            BodyInputs baseInputs = StarvedRebel(random);
            BodyLook look = BodyLook.JsWith(baseInputs.Look,
                ("hairStyle", hair ?? baseInputs.Look.HairStyle),
                ("facialHair", sex == "female" || age < 18 ? "none" : baseInputs.Look.FacialHair),
                ("hairColor", age > 55 ? "#8a8680" : "#1c1612"));
            return Normalise(With(baseInputs,
                ("sex", sex), ("age", (double?)age), ("heightCm", heightCm), ("style", "unskilled"),
                // Fed as a poor household is fed, not starved.
                ("calories", JsValue.Undefined),
                ("bodyFat", (double?)(sex == "female" ? 0.24 : 0.13)),
                ("exercise", (double?)0.4),
                ("accessories", new string[0]),
                ("outfit", BodyOutfit.JsLiteral(("kind", "commoner"), ("design", (double?)0.0), ("colors", ColorsOf(clothes)))),
                ("look", look)));
        }

        private static JsValue Family(JsValue life, string who) => StoryJs.Opt(StoryJs.Opt(life, "family"), who);

        /// <summary>sets.js:119 setFamilyInputs: the life's people at a year: his brother, wife, son, daughter (life.family: kept inputs, else made from the life's seed).</summary>
        private BodyInputs FamilyInputs(JsValue life, string who, double year)
        {
            JsValue entry = Family(life, who);
            JsValue person = entry.Kind == JsKind.Object && StoryJs.Truthy(entry) ? entry : StoryJs.Obj();
            var random = Rng.Seeded(Hash(StoryJs.ToStr(StoryJs.Get(life, "seed")) + ":" + who));
            double fallback = who == "brother" ? 1559 : who == "wife" ? 1586 : who == "son" ? 1608 : who == "daughter" ? 1611 : double.NaN;
            JsValue bornValue = StoryJs.Coalesce(StoryJs.Opt(person, "born"), double.IsNaN(fallback) ? JsValue.Undefined : JsValue.Of(fallback));
            double born = StoryJs.ToNumber(StoryJs.Coalesce(bornValue, JsValue.Of(1580)));
            double age = Js.Max(2, year - born);
            string name = StoryJs.ToStr(StoryJs.Coalesce(StoryJs.Opt(StoryJs.Opt(person, "name"), "en"), JsValue.Of(who)));
            if (who == "brother")
            {
                // The man the battle cast (kept in the life), else one as it casts him: a starved carrier of the column.
                JsValue kept = StoryJs.Opt(person, "inputs");
                BodyInputs baseInputs = StoryJs.Truthy(kept)
                    ? Normalise(BodyInputsClone.Of(StoryJs.InputsOf(kept)))
                    : Normalise(With(StarvedRebel(random), ("exercise", (double?)_set.CarrierExercise)));
                // Before the famine year he was not starving: fed as a labourer is.
                BodyInputs fed = year < 1587 ? With(baseInputs, ("calories", JsValue.Undefined), ("bodyFat", (double?)0.12)) : baseInputs;
                return Normalise(With(fed, ("name", name), ("style", "unskilled"), ("age", (double?)age)));
            }
            JsValue clothes = StoryJs.Get(_set.Clothes, who == "wife" ? "woman" : who == "son" ? "boy" : who == "daughter" ? "girl" : "old");
            if (who == "wife") return With(Civilian(random, "female", age, _set.WomanHeight, clothes, "bun"), ("name", name));
            if (who == "son") return With(Civilian(random, "male", age, age < 16 ? ChildHeight(age) : 162, clothes, "topknot"), ("name", name));
            if (who == "daughter") return With(Civilian(random, "female", age, ChildHeight(age), clothes, "bun"), ("name", name));
            return With(Civilian(random, "male", age, 166, clothes), ("name", name));
        }

        private BodyInputs Unarmed(BodyInputs inputs) => Normalise(With(inputs, ("style", "unskilled")));

        /// <summary>sets.js:140 setRoleInputs: a role's man (no one the life names): an officer, a soldier of the ranks, the condemned, a northern trooper, ...</summary>
        private BodyInputs RoleInputs(string role, Rng random, double year)
        {
            JsValue clothes = _set.Clothes;
            switch (role)
            {
                case "officer": return _cast.MingSoldier(random, "dao", "elite", "mingSouth");
                case "executioner": return _cast.MingSoldier(random, "dao", "garrison", "ming");
                case "soldier": return _cast.MingSoldier(random, "spear", "garrison", "mingSouth");
                case "northSoldier": return _cast.MingSoldier(random, "spear", "garrison", "ming");
                case "squadLeader": return _cast.MingSoldier(random, "swordShield", "brigandine", "mingSouth");
                case "condemned": return Unarmed(_cast.MingSoldier(random, "spear", "garrison", "mingSouth"));
                case "northTrooper":
                {
                    // (`delete trooper.mounted`: the key held undefined here, as normaliseInputs reads it the same.)
                    BodyInputs trooper = With(_cast.MingHorseman(random, "dao"), ("mounted", JsValue.Undefined));
                    return Normalise(trooper);
                }
                case "jinSoldier": return _cast.Bannerman(random, "spear");
                case "refugee": return Unarmed(StarvedRebel(random));
                case "digger": return Normalise(With(StarvedRebel(random), ("style", "unskilled"), ("calories", JsValue.Undefined), ("bodyFat", (double?)0.1)));
                case "oldMan": return Civilian(random, "male", 63, 166, StoryJs.Get(clothes, "old"));
                case "oldWoman": return Civilian(random, "female", 58, 154, StoryJs.Get(clothes, "old"), "bun");
                case "official": return Civilian(random, "male", 46, 170, StoryJs.Get(clothes, "official"), "topknot");
                case "boy": return Civilian(random, "male", 9, ChildHeight(9), StoryJs.Get(clothes, "boy"), "topknot");
                default: return _cast.MingSoldier(random, "spear", "garrison", year < 1600 ? "mingSouth" : "ming");
            }
        }

        /// <summary>sets.js:166 setHeroInputs: the hero at a year as the figure asks: his age then, his kit (`rank`), his weapon (`style`); a boy (`child`: the age); or not yet a soldier (`civilian`).</summary>
        private BodyInputs HeroInputs(JsValue life, JsValue figure, double year)
        {
            JsValue child = StoryJs.Opt(figure, "child");
            JsValue hero = StoryJs.Get(life, "hero");
            if (StoryJs.Truthy(child))
            {
                var random = Rng.Seeded(Hash(StoryJs.ToStr(StoryJs.Get(life, "seed")) + ":child"));
                double age = StoryJs.ToNumber(child);
                BodyInputs boy = Civilian(random, "male", age, ChildHeight(age), StoryJs.Get(_set.Clothes, "child"), "topknot");
                // His own face and colouring, as a boy.
                BodyInputs own = StoryJs.InputsOf(StoryJs.Get(hero, "inputs"));
                BodyLook look = BodyLook.JsWith(boy.Look,
                    ("skinTone", own.Look?.SkinTone ?? boy.Look.SkinTone),
                    ("eyeColor", own.Look?.EyeColor ?? boy.Look.EyeColor));
                return Normalise(With(boy, ("look", look), ("name", StoryJs.ToStr(StoryJs.Get(StoryJs.Get(hero, "name"), "en")))));
            }
            JsValue lifeAs = StoryJs.Spread(life);
            StoryJs.Set(lifeAs, "rank", StoryJs.Coalesce(StoryJs.Opt(figure, "rank"), StoryJs.Opt(life, "rank")));
            BodyInputs inputs = _life.HeroInputs(lifeAs, year);
            // Before the army: a poor man's own clothes, nothing in his hands.
            if (StoryJs.Truthy(StoryJs.Opt(figure, "civilian")))
                return Normalise(With(inputs, ("style", "unskilled"), ("outfit", BodyOutfit.JsLiteral(("kind", "commoner"), ("design", (double?)0.0), ("colors", ColorsOf(StoryJs.Get(_set.Clothes, "child"))))), ("accessories", new string[0])));
            JsValue style = StoryJs.Opt(figure, "style");
            return StoryJs.Truthy(style) ? Normalise(With(inputs, ("style", style.Text))) : Normalise(With(inputs));
        }

        private static readonly string[] Kin = { "brother", "wife", "son", "daughter" };

        private static bool IsKin(JsValue who) => who.Kind == JsKind.String && Array.IndexOf(Kin, who.Text) >= 0;

        /// <summary>
        /// sets.js:184 setFigurePresent: a figure is in the set: a role always; the hero always; a named man if he is in the life: living, unless `always` (he
        /// is there at the moment the scene shows, as Jin Aman is at the flagpole) or remembered (`memory`); `dead`: only if he fell in the battle just fought
        /// (the chapter the life is in), as the field after it shows him.
        /// </summary>
        private static bool Present(JsValue life, JsValue figure, bool memory)
        {
            JsValue who = StoryJs.Opt(figure, "who");
            if (StoryJs.Same(who, "hero") || StoryJs.Truthy(StoryJs.Opt(figure, "role"))) return true;
            if (IsKin(who)) return who.Text == "brother" || StoryJs.Truthy(Family(life, who.Text));
            JsValue comrade = JsValue.Undefined;
            JsValue comrades = StoryJs.Opt(life, "comrades");
            if (!comrades.IsNullish) foreach (JsValue each in StoryJs.ListOf(comrades)) if (StoryJs.Same(StoryJs.Get(each, "id"), who)) { comrade = each; break; }
            if (!StoryJs.Truthy(comrade)) return false;
            if (StoryJs.Truthy(StoryJs.Opt(figure, "dead")))
                return StoryJs.Same(StoryJs.Get(comrade, "alive"), JsValue.False) && StoryJs.Same(StoryJs.Opt(StoryJs.Opt(comrade, "diedAt"), "chapter"), StoryJs.Opt(life, "chapter")) && !StoryJs.Same(StoryJs.Opt(StoryJs.Opt(comrade, "diedAt"), "how"), "executed");
            return memory || StoryJs.Truthy(StoryJs.Opt(figure, "always")) || !StoryJs.Same(StoryJs.Get(comrade, "alive"), JsValue.False);
        }

        /// <summary>sets.js:194 setRowFigures: a row of figures (`rows`): `count` of a role from `from`, `step` m apart, each as the row's figure says.</summary>
        private static List<JsValue> RowFigures(JsValue row, int rowIndex)
        {
            var figures = new List<JsValue>();
            double count = StoryJs.Get(row, "count").Number;
            double[] from = SceneSpec.Numbers(StoryJs.Get(row, "from")), step = SceneSpec.Numbers(StoryJs.Get(row, "step"));
            for (int index = 0; index < count; index += 1)
            {
                JsValue figure = StoryJs.Spread(row);
                StoryJs.Set(figure, "role", StoryJs.Get(row, "role"));
                StoryJs.Set(figure, "who", JsValue.Of(StoryJs.ToStr(StoryJs.Get(row, "role")) + "-" + rowIndex + "-" + index));
                StoryJs.Set(figure, "at", StoryJs.Arr(JsValue.Of(from[0] + step[0] * index), JsValue.Of(from[1] + step[1] * index)));
                StoryJs.Set(figure, "face", StoryJs.Opt(row, "face"));
                figures.Add(figure);
            }
            return figures;
        }

        /// <summary>sets.js:205 setYaw: the direction (yaw, rad) from one point to another on the floor (yaw 0 faces +x, and +yaw turns toward -z).</summary>
        public static double YawOf(double[] from, double[] to) => JsMath.Atan2(-(to[1] - from[1]), to[0] - from[0]);

        /// <summary>
        /// sets.js:214 storySetSetup: the world for a set: `set` (a STORY_SETS entry, or one of its own), the life, the year of it, whether it is remembered
        /// (`memory`: the dead are there as they were), the seed, `alias` (a set's stand-in names: { friend: 'zhu' }). Returns a battle setup's shape and
        /// `figures` for the scene to place and pose.
        /// </summary>
        public StorySetup Setup(JsValue set, JsValue life, double? year = null, bool memory = false, double seed = 1, IReadOnlyDictionary<string, string> alias = null)
        {
            double at = year ?? StoryJs.ToNumber(StoryJs.Coalesce(StoryJs.Opt(life, "year"), JsValue.Of(1587)));
            string setId = StoryJs.ToStr(StoryJs.Coalesce(StoryJs.Opt(set, "id"), JsValue.Of("set")));
            var random = Rng.Seeded(Hash(StoryJs.ToStr(StoryJs.Get(life, "seed")) + ":" + setId + ":" + StoryJs.ToStr(JsValue.Of(seed))));
            var listed = new List<JsValue>();
            JsValue figuresOf = StoryJs.Opt(set, "figures");
            if (!figuresOf.IsNullish) listed.AddRange(StoryJs.ListOf(figuresOf));
            JsValue rows = StoryJs.Opt(set, "rows");
            if (!rows.IsNullish)
            {
                List<JsValue> rowList = StoryJs.ListOf(rows);
                for (int r = 0; r < rowList.Count; r++) listed.AddRange(RowFigures(rowList[r], r));
            }
            var present = new List<JsValue>();
            foreach (JsValue figure in listed)
            {
                // (A set's stand-in names, `friend`: whom the scene says it is.)
                JsValue named = figure;
                JsValue who = StoryJs.Opt(figure, "who");
                if (alias != null && who.Kind == JsKind.String && alias.TryGetValue(who.Text, out string other) && other.Length > 0)
                {
                    named = StoryJs.Spread(figure);
                    StoryJs.Set(named, "who", JsValue.Of(other));
                }
                if (Present(life, named, memory)) present.Add(named);
            }
            var setup = new StorySetup { Set = set };
            int player = -1;
            foreach (JsValue figure in present)
            {
                JsValue who = StoryJs.Opt(figure, "who"), role = StoryJs.Opt(figure, "role"), pose = StoryJs.Opt(figure, "pose"), style = StoryJs.Opt(figure, "style");
                BodyInputs inputs;
                if (StoryJs.Same(who, "hero")) inputs = HeroInputs(life, figure, at);
                else if (StoryJs.Truthy(role)) inputs = RoleInputs(role.Text, random, at);
                else if (IsKin(who)) inputs = FamilyInputs(life, who.Text, at);
                else
                {
                    JsValue comrade = JsValue.Undefined;
                    foreach (JsValue each in StoryJs.ListOf(StoryJs.Get(life, "comrades"))) if (StoryJs.Same(StoryJs.Get(each, "id"), who)) { comrade = each; break; }
                    inputs = _life.ComradeFighter(comrade, at);
                }
                if (StoryJs.Truthy(style) && !StoryJs.Same(who, "hero")) inputs = Normalise(With(inputs, ("style", style.Text)));
                // A bound man has nothing in his hands.
                string poseName = pose.Kind == JsKind.String ? pose.Text : null;
                if (poseName != null && _set.Poses.TryGetValue(poseName, out PoseSpec posed) && posed.Behind) inputs = Normalise(With(inputs, ("style", "unskilled")));
                // The dead lie bareheaded (a head wrap knocked loose would lie beside him as a cloth on the ground).
                if (poseName == "lie" || poseName == "lieUp") inputs = Normalise(With(inputs, ("accessories", new string[0])));
                int index = setup.Fighters.Count;
                setup.Fighters.Add(new WorldEntry { Inputs = inputs, Corner = "red" });
                if (StoryJs.Same(who, "hero")) player = index;
                // (`cast[figure.who] = index`: a role's figure has no `who`, so the key is "undefined", as the source's object has it.)
                setup.Comrades[who.IsNullish ? "undefined" : StoryJs.ToStr(who)] = index;
                if (StoryJs.Truthy(role) && !setup.Comrades.ContainsKey(role.Text)) setup.Comrades[role.Text] = index;
                double[] place = SceneSpec.Numbers(StoryJs.Get(figure, "at"));
                JsValue face = StoryJs.Opt(figure, "face");
                double yaw = StoryJs.IsArray(face) ? YawOf(place, SceneSpec.Numbers(face)) : StoryJs.ToNumber(StoryJs.Coalesce(face, JsValue.Of(0)));
                JsValue walk = StoryJs.Opt(figure, "walk");
                setup.Figures ??= new List<SceneFigure>();
                setup.Figures.Add(new SceneFigure
                {
                    Index = index,
                    Who = StoryJs.ToStr(StoryJs.Coalesce(who, role)),
                    At = (double[])place.Clone(),
                    Yaw = yaw,
                    Pose = poseName ?? "stand",
                    Walk = walk.IsNullish ? null : new SceneWalk
                    {
                        To = SceneSpec.Numbers(StoryJs.Get(walk, "to")),
                        Pace = StoryJs.Opt(walk, "pace").IsNullish ? (double?)null : StoryJs.Get(walk, "pace").Number,
                        Stop = StoryJs.Opt(walk, "stop").IsNullish ? (double?)null : StoryJs.Get(walk, "stop").Number,
                        Then = StoryJs.Opt(walk, "then").IsNullish ? null : StoryJs.Get(walk, "then").Text,
                    },
                    Hands = StoryJs.Opt(figure, "hands").IsNullish ? null : StoryJs.Get(figure, "hands").Text,
                    Lean = StoryJs.Opt(figure, "lean").IsNullish ? (double?)null : StoryJs.Get(figure, "lean").Number,
                });
            }
            setup.Figures ??= new List<SceneFigure>();
            // A set with no hero in it (a remembered doorway he is not in): the first figure is the one the page follows.
            if (player < 0) player = 0;
            setup.Player = player;
            JsValue arenaSpec = StoryJs.Opt(set, "arena");
            double halfX = arenaSpec.IsNullish ? _set.ArenaHalfX : StoryJs.Get(arenaSpec, "halfX").Number, halfZ = arenaSpec.IsNullish ? _set.ArenaHalfZ : StoryJs.Get(arenaSpec, "halfZ").Number;
            if (!StoryJs.Opt(set, "works").IsNullish) throw new NotSupportedException("StorySets.Setup: a set's own `works` (no story set has any: sets.js:244 spreads them into the arena's works)");
            // (No side raises a standard: nobody here is an army in the field.)
            setup.Options = new WorldOptions { Seed = Js.ToUint32(seed), Arena = new Arena { HalfX = halfX, HalfZ = halfZ, Works = new Works() }, Place = StoryJs.Opt(set, "place").IsNullish ? "plain" : StoryJs.Get(set, "place").Text, Rules = new Rules { NoStandards = true } };
            setup.Props = StoryJs.Coalesce(StoryJs.Opt(set, "props"), StoryJs.Arr());
            JsValue camera = StoryJs.Opt(set, "camera");
            string scene = StoryJs.Opt(set, "place").IsNullish ? "plain" : StoryJs.Get(set, "place").Text;
            // (The page's orbit takes the view's yaw, pitch and distance; the scene's camera, its target and drift, is `camera`.)
            setup.View = StoryJs.Obj(
                ("scene", JsValue.Of(scene)),
                ("weather", StoryJs.Coalesce(StoryJs.Opt(set, "weather"), JsValue.Null)),
                ("camera", StoryJs.Obj(
                    ("yaw", StoryJs.Coalesce(StoryJs.Opt(camera, "yaw"), JsValue.Of(0))),
                    ("pitch", StoryJs.Coalesce(StoryJs.Opt(camera, "pitch"), JsValue.Of(0.2))),
                    ("distance", StoryJs.Coalesce(StoryJs.Opt(camera, "distance"), JsValue.Of(5))))));
            setup.Camera = SceneCamera.Of(camera);
            // (Its other shots, by name, for a line's `shot:name`.)
            JsValue shots = StoryJs.Opt(set, "cameras");
            if (!shots.IsNullish) foreach (string key in StoryJs.Keys(shots)) setup.Cameras[key] = SceneCamera.Of(StoryJs.Get(shots, key));
            return setup;
        }
    }
}
