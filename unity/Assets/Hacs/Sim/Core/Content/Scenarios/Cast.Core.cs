// src/cast.js (slice B6a), line for line: the cast's makers as the scenario levels call them, every draw from the cast's seeded stream (Rng,
// physics.js seededRandom) in the source's order: one draw missed or moved shifts every later man. The data is cast.js's own (CastTables,
// gen-cast.mjs); a list written inside a function's body (a maker's names) is that function's code, ported with it.
// This part: the cast's machinery (cast.js:1-218, :659-692): the unit's variation, a varied character, the unit mean (UNIT_MEAN, a Symbol on
// the man in the source: here a table beside the men, by identity, copied by every spread and normaliseInputs as a symbol key is), redress,
// the weight and build a man is fed to, and builtLike.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    /// <summary>`{ height, weight, skill }` (cast.js:51 unitVariation): one man's own share of his unit's height, weight and skill.</summary>
    public readonly struct UnitVary
    {
        public readonly double Height;
        public readonly double Weight;
        public readonly double Skill;

        public UnitVary(double height, double weight, double skill)
        {
            Height = height;
            Weight = weight;
            Skill = skill;
        }
    }

    /// <summary>`man[UNIT_MEAN]` (cast.js:66 withMean): `{ heightCm, weightKg, name, varied: { heightCm, calories, aptitude } }`.</summary>
    public sealed class UnitMean
    {
        public double HeightCm;
        public double WeightKg;
        public string Name;
        public double VariedHeightCm;
        public double? VariedCalories;
        public double? VariedAptitude;
    }

    /// <summary>
    /// A period's build as builtLike takes it (cast.js:659 `kind`): `{ heightCm, weightKg, exercise, skill?, spread?, ages?, mix? }`, from a table
    /// (PERIOD_BUILD's, ANCIENT_BUILD's, ORDER_RANKS' `build`) or made in code (orderMan's woman). A mix's pick is spread over it (`{ ...kind,
    /// ...pick }`).
    /// </summary>
    public sealed class CastBuild
    {
        public double HeightCm = double.NaN;
        public double WeightKg = double.NaN;
        public double Exercise = double.NaN;
        public double? Skill;
        public double? Spread;
        public DataNode Ages;
        public DataNode Mix;

        /// <summary>A build table's object; a key it lacks is the source's undefined (NaN in arithmetic, absent for skill, spread, ages, mix).</summary>
        public static CastBuild Of(DataNode n) => new CastBuild().Over(n);

        /// <summary>`{ ...this, ...n }`: n's keys over this one's.</summary>
        public CastBuild Over(DataNode n)
        {
            var made = (CastBuild)MemberwiseClone();
            foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of (a table's object, never changed)
            {
                DataNode v = member.Value;
                switch (member.Key)
                {
                    case "heightCm": made.HeightCm = v.Number(); break;
                    case "weightKg": made.WeightKg = v.Number(); break;
                    case "exercise": made.Exercise = v.Number(); break;
                    case "skill": made.Skill = v.IsNull ? (double?)null : v.Number(); break;
                    case "spread": made.Spread = v.IsNull ? (double?)null : v.Number(); break;
                    case "ages": made.Ages = v.IsNull ? null : v; break;
                    case "mix": made.Mix = v.IsNull ? null : v; break;
                    // (A key builtLike never reads: a people's name for its rank, its label.)
                    default: break;
                }
            }
            return made;
        }

        public CastBuild Copy() => (CastBuild)MemberwiseClone();
    }

    /// <summary>cast.js: the makers of the scenario levels' men (see the head of each part).</summary>
    public sealed partial class CastMakers
    {
        private readonly Tables _t;
        private readonly DataNode _d;
        private readonly SettleCache _settled = new SettleCache();
        private readonly OrderedMap<BodyInputs, UnitMean> _means = new OrderedMap<BodyInputs, UnitMean>(new ReferenceComparer());

        /// <summary>The engine's tables (body.js PRESETS and FRAMES, outfits.js OUTFITS) and cast.js's data.</summary>
        public CastMakers(Tables t, CastTables tables)
        {
            _t = t;
            _d = tables.Tables;
        }

        public Tables Tables => _t;

        /// <summary>cast.js's table by its name (CAST, PERIOD_BUILD, ORDER_RANKS ...).</summary>
        public DataNode Data(string name) => _d[name];

        private BodyInputs Preset(string key) => _t.Body.Presets[key];

        // ---- cast.js:33-44 ----------------------------------------------------------------------------------------------------------------

        /// <summary>cast.js:33 pickOne(list, random).</summary>
        public static string PickOne(string[] list, Rng random) => list[(int)Math.Floor(random.Next() * list.Length)];

        /// <summary>cast.js:33 pickOne over a table's list.</summary>
        public static DataNode PickOne(DataNode list, Rng random) => list[(int)Math.Floor(random.Next() * list.Count)];

        /// <summary>pickOne over numbers (a list of designs).</summary>
        public static double PickOne(double[] list, Rng random) => list[(int)Math.Floor(random.Next() * list.Length)];

        /// <summary>cast.js:34 jitter(random): in [-1, 1).</summary>
        public static double Jitter(Rng random) => random.Next() * 2 - 1;

        /// <summary>cast.js:43 bell(random).</summary>
        private static double Bell(Rng random) => (random.Next() + random.Next() + random.Next()) / 1.5 - 1;

        /// <summary>cast.js:44 unit(value).</summary>
        private static double UnitOf(double value) => Js.Min(1, Js.Max(-1, value));

        /// <summary>A table's list of strings.</summary>
        public static string[] Strings(DataNode list)
        {
            var strings = new string[list.Count];
            for (int i = 0; i < strings.Length; i++) strings[i] = list[i].Text();
            return strings;
        }

        /// <summary>A table's list of numbers.</summary>
        public static double[] Numbers(DataNode list)
        {
            var numbers = new double[list.Count];
            for (int i = 0; i < numbers.Length; i++) numbers[i] = list[i].Number();
            return numbers;
        }

        // ---- The unit mean (cast.js:65-87) ------------------------------------------------------------------------------------------------

        /// <summary>`man[UNIT_MEAN]`, null where he has none.</summary>
        public UnitMean MeanOf(BodyInputs man) => man != null && _means.TryGetValue(man, out UnitMean mean) ? mean : null;

        /// <summary>A symbol key carried to a new object made of `from` (a spread, Object.assign's target, normaliseInputs).</summary>
        private BodyInputs Carry(BodyInputs from, BodyInputs to)
        {
            UnitMean mean = MeanOf(from);
            if (mean != null) _means[to] = mean;
            return to;
        }

        /// <summary>`{ ...man, k: v, ... }`: the man's keys, the changes over them, his unit mean carried.</summary>
        public BodyInputs With(BodyInputs man, params (string Key, object Value)[] changes) => Carry(man, BodyInputs.JsWith(man, changes));

        /// <summary>body.js normaliseInputs(raw), which spreads `raw` (its unit mean carried).</summary>
        public BodyInputs Normalise(BodyInputs raw) => Carry(raw, Bodies.NormaliseInputs(_t, raw));

        /// <summary>`Object.assign(man, { key: value })` on a man's own key (a bool or a number), the object itself kept.</summary>
        public static BodyInputs Assign(BodyInputs man, string key, object value)
        {
            switch (key)
            {
                case "mounted": man.Mounted = (bool)value; break;
                case "leads": man.Leads = (bool)value; break;
                case "calories": man.Calories = (double)value; break;
                case "aptitude": man.Aptitude = (double)value; break;
                default: throw new ArgumentException("Cast.Assign: no case for " + key);
            }
            man.SetKey(key);
            return man;
        }

        /// <summary>cast.js:66 withMean(man, mean): the unit mean set on him (the man himself returned).</summary>
        private BodyInputs WithMean(BodyInputs man, double heightCm, double weightKg)
        {
            _means[man] = new UnitMean { HeightCm = heightCm, WeightKg = weightKg, Name = man.Name, VariedHeightCm = man.HeightCm, VariedCalories = man.Calories, VariedAptitude = man.Aptitude };
            return man;
        }

        /// <summary>
        /// cast.js:74 pinNamed(man): one who leads his side or whom his battle names stands at his unit's own height, weight and skill (what his
        /// battle set of its own kept).
        /// </summary>
        public BodyInputs PinNamed(BodyInputs man)
        {
            UnitMean mean = MeanOf(man);
            if (mean == null || !(man.Leads == true || man.Name != mean.Name)) return man;
            // `const { aptitude, ...his } = man`: his keys without `aptitude` (a rest object copies own symbol keys too: his unit mean rides on).
            BodyInputs his = Carry(man, BodyInputs.JsWith(man));
            his.JsDelete("aptitude");
            double heightCm = man.HeightCm == mean.VariedHeightCm ? mean.HeightCm : man.HeightCm;
            // `aptitude === mean.varied.aptitude ? {} : { aptitude }` (both undefined: equal).
            bool keptAptitude = !Same(man.IsUndefined("aptitude") ? (double?)null : man.Aptitude, mean.VariedAptitude);
            if (!Same(man.Calories, mean.VariedCalories))
            {
                BodyInputs kept = With(his, ("heightCm", heightCm));
                return keptAptitude ? With(kept, ("aptitude", AptitudeValue(man))) : kept;
            }
            BodyInputs fed = AtWeight(With(his, ("heightCm", heightCm)), mean.WeightKg);
            return keptAptitude ? With(fed, ("aptitude", AptitudeValue(man))) : fed;
        }

        private static object AptitudeValue(BodyInputs man) => man.IsUndefined("aptitude") ? (object)JsValue.Undefined : man.Aptitude;

        /// <summary>`a === b` on two numbers that may be undefined (null).</summary>
        private static bool Same(double? a, double? b) => a.HasValue ? b.HasValue && a.Value == b.Value : !b.HasValue;

        /// <summary>cast.js:85 pinNamedSides(sides): each side's men pinned (pinNamed).</summary>
        public CastSides PinNamedSides(CastSides sides)
        {
            var pinned = new CastSides();
            for (int s = 0; s < sides.Corners.Count; s++)
            {
                List<BodyInputs> men = sides[sides.Corners[s]];
                var list = new List<BodyInputs>(men.Count);
                for (int i = 0; i < men.Count; i++) list.Add(PinNamed(men[i]));
                pinned[sides.Corners[s]] = list;
            }
            return pinned;
        }

        // ---- cast.js:51 unitVariation -----------------------------------------------------------------------------------------------------

        /// <summary>cast.js:51 unitVariation(random, spread = 1): three bells' worth of draws (nine), the skill's last.</summary>
        public UnitVary UnitVariation(Rng random, double spread = 1)
        {
            DataNode uv = _d["UNIT_VARIATION"];
            double tall = UnitOf(Bell(random) * spread);
            double own = UnitOf(Bell(random) * spread);
            double r = uv["heightWeight"].Number();
            double heavy = UnitOf(r * tall + JsMath.Sqrt(1 - r * r) * own);
            double skilled = Bell(random);
            return new UnitVary(1 + tall * uv["height"].Number(), 1 + heavy * uv["weight"].Number(), 1 + skilled * uv["skill"].Number());
        }

        // ---- cast.js:103 varyCharacter --------------------------------------------------------------------------------------------------

        /// <summary>
        /// cast.js:103 varyCharacter(inputs, random, { sex }): someone like this fighter, the same style, outfit and headgear; a slightly
        /// different body and face, sometimes the other sex (`wanted` null: drawn); fresh outfit colours.
        /// </summary>
        public BodyInputs VaryCharacter(BodyInputs inputs, Rng random, string wanted = null)
        {
            DataNode cast = _d["CAST"];
            BodyInputs b = Bodies.NormaliseInputs(_t, BodyInputsClone.Of(inputs));
            string sex = wanted ?? (random.Next() < cast["otherSex"].Number() ? (b.Sex == "female" ? "male" : "female") : b.Sex);
            double sexShift = sex == b.Sex ? 0 : sex == "female" ? -cast["sexHeight"].Number() : cast["sexHeight"].Number();
            DataNode looks = cast["looks"];
            UnitVary vary = UnitVariation(random);
            string name = PickOne(Strings(cast["names"][sex]), random);
            double baseHeight = b.HeightCm;
            double heightCm = Js.Round(Js.Min(205, Js.Max(Js.Min(150, baseHeight), (baseHeight + sexShift) * vary.Height)));
            double age = Js.Round(Js.Min(55, Js.Max(18, (b.Age ?? double.NaN) + Jitter(random) * cast["age"].Number())));
            double exercise = Js.Min(1, Js.Max(0.05, (b.Exercise ?? double.NaN) + Jitter(random) * cast["exercise"].Number()));
            string skinTone = PickOne(Strings(looks["skinTone"]), random);
            string hairColor = PickOne(Strings(looks["hairColor"]), random);
            string eyeColor = PickOne(Strings(looks["eyeColor"]), random);
            string hairStyle = PickOne(Strings(looks["hair"][sex]), random);
            string facialHair = sex == "female" ? "none" : PickOne(Strings(looks["facialHair"]), random);
            BodyLook look = BodyLook.JsWith(b.Look, ("skinTone", skinTone), ("hairColor", hairColor), ("eyeColor", eyeColor), ("hairStyle", hairStyle), ("facialHair", facialHair), ("hairDealt", true));
            BodyInputs varied = With(b, ("sex", sex), ("name", name), ("heightCm", heightCm), ("age", age), ("exercise", exercise), ("look", look));
            double build = sex == b.Sex ? 1 : sex == "female" ? cast["sexBuild"].Number() : 1 / cast["sexBuild"].Number();
            // His weight his own share of what a man of his model's build weighs at the model's height (or hers, the other sex).
            double metres = (baseHeight + sexShift) / 100;
            double meanKg = BmiOf(b) * build * JsMath.Pow(metres, 2);
            double calories = AtWeight(varied, meanKg * vary.Weight).Calories ?? double.NaN;
            varied.Calories = calories;
            varied.SetKey("calories");
            varied.Aptitude = vary.Skill;
            varied.SetKey("aptitude");
            if (inputs.IsUndefined("skill")) varied.JsDelete("skill");
            varied.JsDelete("hero");
            string kind = varied.Outfit?.Kind;
            if (!string.IsNullOrEmpty(kind)) varied.Outfit = BodyOutfit.JsWith(varied.Outfit, ("colors", Outfits.RandomColors(_t, kind, random)));
            OutfitSpec spec = JsObj.At(_t.Outfits.Outfits, kind);
            BodyInputs dressed = Normalise(JsObj.Truthy(spec?.Family) || spec?.Picked != null ? Redress(varied, random) : varied);
            if (inputs.IsUndefined("skill")) dressed.JsDelete("skill");
            return dressed;
        }

        /// <summary>
        /// cast.js:152 drilledSoldier(preset, random, { name }): the preset's man, varied in build only (height, weight, age, fitness), his kit
        /// and looks those of his unit; his unit mean set.
        /// </summary>
        public BodyInputs DrilledSoldier(BodyInputs preset, Rng random, string name = null)
        {
            DataNode cast = _d["CAST"];
            BodyInputs b = Bodies.NormaliseInputs(_t, BodyInputsClone.Of(preset));
            UnitVary vary = UnitVariation(random);
            BodyLook look = BodyLook.JsWith(b.Look, ("hairDealt", true));
            string drawn = name ?? PickOne(Strings(cast["names"][b.Sex]), random);
            double heightCm = Js.Round(Js.Min(200, Js.Max(150, b.HeightCm * vary.Height)));
            double age = Js.Round(Js.Min(45, Js.Max(18, (b.Age ?? double.NaN) + Jitter(random) * cast["age"].Number())));
            double exercise = Js.Min(1, Js.Max(0.05, (b.Exercise ?? double.NaN) + Jitter(random) * cast["exercise"].Number()));
            BodyInputs soldier = With(b, ("look", look), ("name", drawn), ("heightCm", heightCm), ("age", age), ("exercise", exercise), ("aptitude", vary.Skill));
            double unitKg = BmiOf(b) * JsMath.Pow(b.HeightCm / 100, 2);
            return WithMean(AtWeight(soldier, unitKg * vary.Weight), Js.Round(Js.Min(200, Js.Max(150, b.HeightCm))), unitKg);
        }

        /// <summary>cast.js:170 bmiOf(inputs): his BMI as his inputs settle him (physiology.js settleComposition).</summary>
        private double BmiOf(BodyInputs inputs) => Physiology.SettleComposition(_t, inputs, FrameLean(inputs), _settled).Bmi;

        /// <summary>`(FRAMES[inputs.frame] ?? FRAMES.medium).lean`.</summary>
        private double FrameLean(BodyInputs inputs) => (JsObj.At(_t.Body.Frames, inputs.Frame) ?? _t.Body.Frames["medium"]).Lean;

        /// <summary>cast.js:175 atBuild(inputs, bmi): fed to a build, the calories that settle him at this BMI for his height.</summary>
        private BodyInputs AtBuild(BodyInputs inputs, double bmi)
        {
            double metres = inputs.HeightCm / 100;
            return AtWeight(inputs, bmi * metres * metres);
        }

        /// <summary>
        /// cast.js:185 redress(inputs, random, { anyKind }): the same fighter in another of his armour's designs among those picked for the game;
        /// with `anyKind`, in any armour of the same family. Headgear follows the armour.
        /// </summary>
        public BodyInputs Redress(BodyInputs inputs, Rng random, bool anyKind = false)
        {
            string current = inputs.Outfit?.Kind;
            OutfitSpec spec = JsObj.At(_t.Outfits.Outfits, current);
            string family = spec?.Family;
            if (!JsObj.Truthy(family) && spec?.Picked == null) return inputs;
            OutfitDesign worn = spec == null || inputs.Outfit?.Design == null ? null : JsObj.At(spec.Designs, inputs.Outfit.Design.Value);
            if (worn?.Special == true || worn?.Chosen == true) return inputs;
            string kind = anyKind && JsObj.Truthy(family) ? PickOne(Outfits.FamilyKinds(_t, family), random) : current;
            string[] options = Outfits.HeadgearOptions(_t, kind);
            var accessories = new List<string>();
            string[] had = inputs.Accessories ?? Array.Empty<string>();
            for (int i = 0; i < had.Length; i++) if (Array.IndexOf(options, had[i]) >= 0) accessories.Add(had[i]);
            double design = Outfits.RandomDesign(_t, kind, random, inputs.Sex);
            BodyOutfit outfit = BodyOutfit.JsWith(inputs.Outfit, ("kind", kind), ("design", design));
            object worn2 = kind == current ? (object)inputs.Accessories ?? (inputs.IsUndefined("accessories") ? JsValue.Undefined : null) : accessories.Count > 0 ? accessories.ToArray() : Outfits.DefaultHeadgear(_t, kind);
            return With(inputs, ("outfit", outfit), ("accessories", worn2));
        }

        /// <summary>cast.js:208 weightOf(inputs): a fighter's own weight (kg), without his kit.</summary>
        // (Not ported: variedMan, randomBoxer and the custom battle's units read it; no scenario level does. B6b.)

        /// <summary>cast.js:214 atWeight(inputs, kg): fed to a weight, the calories that settle him there (a clone: no unit mean).</summary>
        public BodyInputs AtWeight(BodyInputs inputs, double kg)
        {
            BodyInputs fed = Bodies.NormaliseInputs(_t, BodyInputsClone.Of(inputs));
            fed.Calories = Js.Round(Physiology.CaloriesForWeight(_t, fed, kg, FrameLean(fed)));
            fed.SetKey("calories");
            return Bodies.NormaliseInputs(_t, fed);
        }

        // ---- cast.js:659-692 builtLike ----------------------------------------------------------------------------------------------------

        /// <summary>A period's build: PERIOD_BUILD[people][rank].</summary>
        public CastBuild PeriodBuild(string people, string rank) => CastBuild.Of(_d["PERIOD_BUILD"][people][rank]);

        /// <summary>cast.js:659 builtLike(inputs, kind, random): this man at a period's build, its height and training give or take, fed to its weight.</summary>
        public BodyInputs BuiltLike(BodyInputs inputs, CastBuild kind, Rng random)
        {
            CastBuild build = kind.Mix != null ? kind.Over(PickByShare(kind.Mix, random)) : kind;
            UnitVary vary = UnitVariation(random, build.Spread ?? 1);
            double heightCm = Js.Round(build.HeightCm * vary.Height);
            double weightKg = build.WeightKg * vary.Weight;
            double exercise = Js.Min(1, Js.Max(0.2, build.Exercise + Jitter(random) * 0.08));
            object age = build.Ages != null ? AgeFrom(build.Ages, random) : inputs.IsUndefined("age") ? (object)JsValue.Undefined : inputs.Age;
            double? skill = build.Skill ?? (inputs.IsUndefined("skill") ? null : inputs.Skill);
            bool hasSkill = build.Skill != null || !inputs.IsUndefined("skill");
            BodyInputs spread = hasSkill
                ? With(inputs, ("heightCm", heightCm), ("exercise", exercise), ("age", age), ("aptitude", vary.Skill), ("skill", skill))
                : With(inputs, ("heightCm", heightCm), ("exercise", exercise), ("age", age), ("aptitude", vary.Skill));
            return WithMean(AtWeight(spread, weightKg), build.HeightCm, build.WeightKg);
        }

        /// <summary>cast.js:674 pickByShare(pairs, random): one of [share, value] pairs by its share.</summary>
        private static DataNode PickByShare(DataNode pairs, Rng random)
        {
            double sum = 0;
            for (int i = 0; i < pairs.Count; i++) sum += pairs[i][0].Number();
            double roll = random.Next() * sum;
            for (int i = 0; i < pairs.Count; i++)
            {
                double share = pairs[i][0].Number();
                if (roll < share) return pairs[i][1];
                roll -= share;
            }
            return pairs[pairs.Count - 1][1];
        }

        /// <summary>cast.js:684 ageFrom(ages, random): an age (whole years) from [share, from, to] bands.</summary>
        private static double AgeFrom(DataNode ages, Rng random)
        {
            double sum = 0;
            for (int i = 0; i < ages.Count; i++) sum += ages[i][0].Number();
            double roll = random.Next() * sum;
            for (int i = 0; i < ages.Count; i++)
            {
                double share = ages[i][0].Number();
                if (roll < share) return Js.Round(ages[i][1].Number() + random.Next() * (ages[i][2].Number() - ages[i][1].Number()));
                roll -= share;
            }
            DataNode last = ages[ages.Count - 1];
            return Js.Round(last[1].Number() + random.Next() * (last[2].Number() - last[1].Number()));
        }
    }

    /// <summary>A cast's sides, `{ red: [inputs], blue: [inputs] }`, in the order the cast wrote its corners.</summary>
    public sealed class CastSides
    {
        public readonly List<string> Corners = new List<string>();
        private readonly OrderedMap<string, List<BodyInputs>> _sides = new OrderedMap<string, List<BodyInputs>>();

        public List<BodyInputs> this[string corner]
        {
            get => _sides.TryGetValue(corner, out List<BodyInputs> men) ? men : null;
            set
            {
                if (!_sides.ContainsKey(corner)) Corners.Add(corner);
                _sides[corner] = value;
            }
        }

        public static CastSides Of(List<BodyInputs> red, List<BodyInputs> blue) => new CastSides { ["red"] = red, ["blue"] = blue };
    }
}
