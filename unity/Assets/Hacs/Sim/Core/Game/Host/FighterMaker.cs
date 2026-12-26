// What the Deadliest Warrior character creator (Menu/Setup/FighterCreator) asks of the content, so that its screen names no body or engine type: a fighter is a
// SetupValue (his inputs as plain JSON, what a fighter's code holds), and each reader here answers about him in plain data while each writer returns a new
// SetupValue (the one given is not changed). It is src/menu.js's wizard over the game's own tables: the body's stats and calorie range (physiology.js), the
// styles by faction, the weapons by slot (loadout.js), the armour, its slots and finishes (outfits.js), the origin, skin and hair (faceregions.js, hairmass.js).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Frames;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    /// <summary>A choice of a picker: its key (what is kept) and its name in English (the content's own, for the screen to put in the language in force); Kg where the choice weighs something (a helm), else NaN.</summary>
    public sealed class MakerChoice
    {
        public readonly string Key, Name;
        /// <summary>The people whose piece it is (a helm's, an arm guard's), or null.</summary>
        public readonly string People;
        public readonly double Kg;

        public MakerChoice(string key, string name, double kg = double.NaN, string people = null)
        {
            People = people;
            Key = key;
            Name = name;
            Kg = kg;
        }
    }

    /// <summary>A group of choices under a heading (a faction's styles, a tier's helms, a part of the world's origins): the heading's key and name.</summary>
    public sealed class MakerGroup
    {
        public readonly string Key, Name;
        public readonly List<MakerChoice> Choices = new List<MakerChoice>();

        public MakerGroup(string key, string name)
        {
            Key = key;
            Name = name;
        }
    }

    /// <summary>The stat sheet of a body (physiology.js deriveStats): what the Body step reads out.</summary>
    public sealed class MakerStats
    {
        public readonly double Weight, BodyFat, Bench, Sprint;

        public MakerStats(double weight, double bodyFat, double bench, double sprint)
        {
            Weight = weight;
            BodyFat = bodyFat;
            Bench = bench;
            Sprint = sprint;
        }
    }

    /// <summary>His weapons by slot (menu.js armsFields): the styles his kit fights in, the weapons a picker may offer for the first, his second (after "none") and his third (the saddle's).</summary>
    public sealed class MakerArms
    {
        public string Style, FirstWeapon, Second, Third;
        /// <summary>The kit's own choices of style (more than one, or none listed).</summary>
        public readonly List<MakerChoice> FirstStyles = new List<MakerChoice>();
        /// <summary>The weapon kinds his first weapon may be (a picker of weapons is offered where more than one).</summary>
        public readonly List<string> FirstWeapons = new List<string>();
        public readonly List<MakerChoice> Seconds = new List<MakerChoice>();
        public readonly List<MakerChoice> Thirds = new List<MakerChoice>();
        public bool CanRide;
    }

    /// <summary>His armour and what he wears with it (menu.js stepGear): the set, its finishes, the helm and arm slots, the cloth, the headgear.</summary>
    public sealed class MakerGear
    {
        public string Kind, Set, SetName, Finish, Steel, Decor, Helm, Arms, Headgear;
        /// <summary>The set's finishes (a design's index as the key) where it has more than one.</summary>
        public readonly List<MakerChoice> Finishes = new List<MakerChoice>();
        public readonly List<MakerChoice> Steels = new List<MakerChoice>();
        public readonly List<MakerChoice> Decors = new List<MakerChoice>();
        public readonly List<MakerChoice> Headgears = new List<MakerChoice>();
        /// <summary>The helms and arm guards of other kits, by tier, lightest first.</summary>
        public readonly List<MakerGroup> Helms = new List<MakerGroup>();
        public readonly List<MakerGroup> ArmGuards = new List<MakerGroup>();
        public bool ArmSlotOpen, Cloth;
        /// <summary>The colours of the clothes under the kit now ('#rrggbb'), or null for the kit's own.</summary>
        public string Top, Bottom;
    }

    /// <summary>His look (menu.js stepLook, stepHair): his origin, skin shade and its span, eyes, hair.</summary>
    public sealed class MakerLook
    {
        public string Sex, Origin, Eyes, HairStyle, HairColour, FacialHair;
        /// <summary>Whether he has an origin (a person's, not an animal's or a machine's).</summary>
        public bool HasOrigin;
        /// <summary>His shade on the skin ladder and the span the player may move it in (the whole ladder where he has no origin).</summary>
        public double Shade, ShadeLeast, ShadeMost;
        /// <summary>Whether a face of his own was shaped (the customiser's face, kept beside him).</summary>
        public bool FaceShaped;
    }

    public sealed class FighterMaker
    {
        private static string[] Eyes() => new[] { "brown", "hazel", "blue", "green", "grey", "amber" };
        private static string[] FacialHairs() => new[] { "none", "stubble", "mustache", "beard" };
        private const string OwnCloth = "#000001";

        private readonly GameContent _c;
        private readonly MemoTables _memo = new MemoTables();
        private OrderedMap<string, string> _styleFaction;

        private FighterMaker(GameContent content) => _c = content;

        public static FighterMaker Of(GameContent content) => new FighterMaker(content ?? throw new ArgumentNullException(nameof(content)));

        private Tables T => _c.T;

        // ---- reading and writing a man ----

        private BodyInputs Man(SetupValue v) => SavedFighters.InputsOf(v);

        private BodyInputs Normalised(SetupValue v) => Bodies.NormaliseInputs(T, BodyInputsClone.Of(Man(v)));

        /// <summary>The man as plain JSON again, what the creator keeps beside him (the face shaped, the cloth colours picked by hand) carried over from <paramref name="old"/>.</summary>
        private static SetupValue Back(SetupValue old, BodyInputs man)
        {
            SetupValue value = SavedFighters.ValueOf(man);
            value.Members.Remove("leads");
            value.Members.Remove("saved");
            SavedFighters.CarryOver(old, value);
            return value;
        }

        /// <summary>The man written as every change here writes him, so that a change made is the only difference.</summary>
        public SetupValue Written(SetupValue v) => Back(v, Man(v));

        /// <summary>A fighter's name as the creator holds it (inputs.name).</summary>
        public static string NameOf(SetupValue v) => v.TextOf("name") ?? "";

        /// <summary>His sex, "male" or "female".</summary>
        public static string SexOf(SetupValue v) => v.TextOf("sex") == "female" ? "female" : "male";

        // ---- a man to start from ----

        /// <summary>
        /// A man dealt at random (cast.js randomCharacter): one of the roster's men, made a little different (his build, his face, his colours, sometimes the other
        /// sex), without the aptitude a cast gives; the same seed deals the same man.
        /// </summary>
        public SetupValue Dealt(double seed)
        {
            Rng random = Rng.Seeded(seed);
            var dealt = new List<RosterCard>();
            foreach (RosterCard card in _c.Roster.Warriors) if (card.Inputs.Undealt != true) dealt.Add(card); // js-for-of
            RosterCard one = dealt[(int)Math.Floor(random.Next() * dealt.Count)];
            BodyInputs man = _c.Scenarios.Cast.VaryCharacter(BodyInputsClone.Of(one.Inputs), random);
            man.Aptitude = null;
            man.JsDelete("aptitude");
            return Back(null, man);
        }

        /// <summary>
        /// The unit roster's unit <paramref name="id"/> as a man (menu.js: a unit's build copied into him, as Deadliest Warrior's Copy starts the creator from a man); null
        /// where the roster has no such unit or he fights in a style a fighter may not (the sandbox's passive one).
        /// </summary>
        public SetupValue OfUnit(string id)
        {
            foreach (Hacs.Game.Modes.UnitEntry unit in _c.Rosters.Units()) // js-for-of
            {
                if (unit.Id != id) continue;
                if (!T.Moves.Styles.TryGetValue(unit.Inputs.Style ?? "", out StyleSpec style) || !Fights(style)) return null;
                return Back(null, BodyInputsClone.Of(unit.Inputs));
            }
            return null;
        }

        /// <summary>The faction of a man (the people the fighter's code keeps him under), or null.</summary>
        public string FactionOf(SetupValue v) => _c.Factions.PolityOfMan(_memo, Man(v));

        /// <summary>Whether the man rides (a fighter's code keeps it).</summary>
        public bool Rides(SetupValue v) => _c.IsMounted(Man(v));

        // ---- body ----

        /// <summary>physiology.js deriveStats of the man as built: weight, body fat, bench and sprint.</summary>
        public MakerStats Stats(SetupValue v)
        {
            var body = Bodies.BuildBody(T, T.Moves, _memo, Normalised(v));
            DerivedStats s = Physiology.DeriveStats(T, body);
            return new MakerStats(s.Weight, s.BodyFat, s.Bench, s.Sprint);
        }

        /// <summary>physiology.js calorieRange of the man at his frame: [least, most] a day, the BMI 10 to 100 body.</summary>
        public double[] CalorieRange(SetupValue v)
        {
            BodyInputs man = Normalised(v);
            FrameSpec frame = JsObj.At(T.Body.Frames, man.Frame) ?? T.Body.Frames["medium"];
            return Physiology.CalorieRange(T, man, frame.Lean);
        }

        /// <summary>physiology.js exerciseHours: the hours a week a training level (0 to 1) is.</summary>
        public double Hours(double level) => Physiology.ExerciseHours(T, level);

        /// <summary>armycost.js manCost(...).total: what the man costs (silver oz).</summary>
        public double Cost(SetupValue v) => _c.Cost.ManCostOf(_memo, Man(v)).Total;

        // ---- sex, hair styles ----

        /// <summary>hairmass.js hairStylesFor: the styles offered to a man or a woman, the sex's own (and the unisex) first, then the rest (every style can be chosen).</summary>
        public static string[] HairStylesFor(string sex)
        {
            string[] keys = HrplHair.ShapeKeys();
            var own = new List<string>();
            var rest = new List<string>();
            for (int i = 0; i < keys.Length; i++)
            {
                string only = HairOnlyFor(keys[i]);
                if (only == null || only == sex) own.Add(keys[i]);
                else rest.Add(keys[i]);
            }
            own.AddRange(rest);
            return own.ToArray();
        }

        // (hairmass.js HAIR_SHAPES[key].sex: 'male' or 'female' for the cuts that are one sex's own, 'any' for the rest)
        private static string HairOnlyFor(string style)
        {
            switch (style)
            {
                case "caesar": case "sidePart": case "spiky": case "fade": case "twoBlock": case "mopTop": case "mullet": case "sweptBack": case "renaissanceCurls":
                case "topknot": case "sangtuLoose": case "topKnotFade": case "sakayaki": case "queue": case "mongolBraid": case "kegul": case "vikingUndercut": case "powderedWig":
                    return "male";
                case "modBob": case "precisionBob": case "fingerWave": case "hime": case "daenggi": case "shieldmaiden": case "ringletPigtails": case "matronUpdo":
                case "braidedUpdo": case "victorianUpdo": case "gibson": case "edoPinned":
                    return "female";
                default: return null;
            }
        }

        /// <summary>The man's sex set (menu.js stepWho): his hair style kept if the sex offers it, a woman clean-shaven, his origin settled on one with faces of her sex.</summary>
        public SetupValue WithSex(SetupValue v, string sex)
        {
            if (sex != "male" && sex != "female") return v;
            SetupValue next = v.Clone();
            next.Set("sex", sex);
            SetupValue look = LookOf(next);
            string style = look.TextOf("hairStyle");
            string resolved = style == null ? null : HrplHair.Alias(style) ?? style;
            if (Array.IndexOf(HairStylesFor(sex), resolved) < 0) look.Set("hairStyle", HairStylesFor(sex)[0]);
            if (sex == "female") look.Set("facialHair", "none");
            SettleOrigin(look, OriginsOf(sex));
            return next;
        }

        private static SetupValue LookOf(SetupValue man)
        {
            SetupValue look = man.Get("look");
            if (look == null || !look.IsPlain)
            {
                look = SetupValue.NewObject();
                man.Set("look", look);
            }
            return look;
        }

        // ---- styles by faction ----

        /// <summary>A style's name in English.</summary>
        public string StyleName(string key) => T.Moves.Styles.TryGetValue(key, out StyleSpec s) ? s.Label ?? key : key;

        private bool Fights(StyleSpec style) => style != null && style.Passive != true;

        /// <summary>menu.js STYLE_FACTION: the faction of the first character who fights in a style (ring if none does).</summary>
        public string StyleFaction(string style)
        {
            if (_styleFaction == null)
            {
                _styleFaction = new OrderedMap<string, string>();
                var cards = new List<RosterCard>();
                cards.AddRange(_c.Roster.Warriors);
                cards.AddRange(_c.Roster.Cards);
                for (int i = 0; i < cards.Count; i++)
                {
                    string key = cards[i].Inputs.Style;
                    if (key == null || _styleFaction.ContainsKey(key)) continue;
                    _styleFaction[key] = Outfits.FactionOf(T, _memo, cards[i].Inputs);
                }
            }
            return _styleFaction.TryGetValue(style ?? "", out string faction) ? faction : "ring";
        }

        /// <summary>Every style a fighter may fight in (not the sandbox's passive one), grouped by faction in the factions' order; a faction with none is left out.</summary>
        public List<MakerGroup> StyleGroups()
        {
            var groups = new List<MakerGroup>();
            string[] factions = T.Outfits.FactionKeys;
            for (int f = 0; f < factions.Length; f++)
            {
                MakerGroup group = null;
                foreach (var style in T.Moves.Styles) // js-for-of
                {
                    if (!Fights(style.Value) || StyleFaction(style.Key) != factions[f]) continue;
                    group ??= new MakerGroup(factions[f], T.Outfits.Factions[factions[f]].Label ?? factions[f]);
                    group.Choices.Add(new MakerChoice(style.Key, style.Value.Label ?? style.Key));
                }
                if (group != null) groups.Add(group);
            }
            return groups;
        }

        /// <summary>The style he fights in.</summary>
        public static string StyleOf(SetupValue v) => v.TextOf("style");

        /// <summary>
        /// A style chosen (menu.js styleCard): his style set, and, unless he has already chosen what to wear (<paramref name="gearTouched"/>), dressed for it as the
        /// first character who fights in it is, in colours drawn from <paramref name="seed"/>. A key that is no style a fighter fights in is refused (as he was).
        /// </summary>
        public SetupValue WithStyle(SetupValue v, string style, bool gearTouched, double seed)
        {
            if (style == null || !T.Moves.Styles.TryGetValue(style, out StyleSpec spec) || !Fights(spec)) return v;
            BodyInputs man = Man(v);
            man.Style = style;
            man.SetKey("style");
            if (!gearTouched)
            {
                RosterCard preset = null;
                var cards = new List<RosterCard>();
                cards.AddRange(_c.Roster.Warriors);
                cards.AddRange(_c.Roster.Cards);
                for (int i = 0; i < cards.Count && preset == null; i++) if (cards[i].Inputs.Style == style && cards[i].Inputs.Outfit != null) preset = cards[i];
                if (preset != null)
                {
                    BodyOutfit outfit = preset.Inputs.Outfit;
                    man.Outfit = BodyOutfit.JsWith(outfit, ("colors", Outfits.RandomColors(T, outfit.Kind, Rng.Seeded(seed))));
                    man.SetKey("outfit");
                    man.Accessories = preset.Inputs.Accessories != null ? (string[])preset.Inputs.Accessories.Clone() : new string[0];
                    man.SetKey("accessories");
                }
            }
            return Back(v, man);
        }

        // ---- arms ----

        private static string WeaponName(Tables t, string kind) => kind == "none" ? "none" : JsObj.At(t.Weapons.Weapons, kind)?.Label ?? kind;

        private List<string> FightingStyles()
        {
            var keys = new List<string>();
            foreach (var style in T.Moves.Styles) if (Fights(style.Value)) keys.Add(style.Key); // js-for-of
            return keys;
        }

        private List<string> FirstPool(BodyInputs man, List<string> styles, out List<string> kit)
        {
            kit = new List<string>();
            string[] first = Loadout.FirstOptions(T, T.Moves, man);
            for (int i = 0; i < first.Length; i++) if (styles.Contains(first[i])) kit.Add(first[i]);
            return kit.Count > 1 ? kit : styles;
        }

        /// <summary>His weapons by slot (menu.js armsFields).</summary>
        public MakerArms Arms(SetupValue v)
        {
            BodyInputs man = Man(v);
            var arms = new MakerArms { Style = man.Style, FirstWeapon = T.Moves.Styles.TryGetValue(man.Style ?? "", out StyleSpec own) ? own.Weapon : null };
            List<string> styles = FightingStyles();
            List<string> pool = FirstPool(man, styles, out List<string> kit);
            if (kit.Count > 1) for (int i = 0; i < kit.Count; i++) arms.FirstStyles.Add(new MakerChoice(kit[i], StyleName(kit[i])));
            for (int i = 0; i < pool.Count; i++)
            {
                string weapon = T.Moves.Styles[pool[i]].Weapon;
                if (!string.IsNullOrEmpty(weapon) && !arms.FirstWeapons.Contains(weapon)) arms.FirstWeapons.Add(weapon);
            }
            string[] second = Loadout.SecondOptions(T, T.Moves, man);
            if (second.Length > 0)
            {
                arms.Seconds.Add(new MakerChoice("none", "none"));
                for (int i = 0; i < second.Length; i++) arms.Seconds.Add(new MakerChoice(second[i], WeaponName(T, second[i])));
            }
            arms.Second = Loadout.ResolveArms(T, T.Moves, man).Second ?? "none";
            arms.CanRide = HorsesFns.CanRide(T, _memo, man);
            BodyInputs riding = BodyInputs.JsWith(man, ("mounted", (object)true));
            string[] third = arms.CanRide ? Loadout.ThirdOptions(T, T.Moves, riding) : new string[0];
            if (third.Length > 0)
            {
                arms.Thirds.Add(new MakerChoice("none", "none"));
                for (int i = 0; i < third.Length; i++) arms.Thirds.Add(new MakerChoice(third[i], WeaponName(T, third[i])));
            }
            arms.Third = Loadout.ResolveArms(T, T.Moves, riding).Third ?? "none";
            return arms;
        }

        /// <summary>His main weapon as one of the styles his kit fights in (menu.js: the style chosen); a key that is no style a fighter fights in is refused.</summary>
        public SetupValue WithFirstStyle(SetupValue v, string style)
        {
            if (style == null || !T.Moves.Styles.TryGetValue(style, out StyleSpec spec) || !Fights(spec)) return v;
            BodyInputs man = Man(v);
            man.Style = style;
            man.SetKey("style");
            return Back(v, man);
        }

        /// <summary>His main weapon chosen as a weapon (menu.js firstStyle): the style he has if it fights with it, else the first style of his kit's choices that does; refused where none does.</summary>
        public SetupValue WithFirstWeapon(SetupValue v, string weapon)
        {
            BodyInputs man = Man(v);
            List<string> pool = FirstPool(man, FightingStyles(), out List<string> _);
            string chosen = null;
            if (man.Style != null && pool.Contains(man.Style) && T.Moves.Styles[man.Style].Weapon == weapon) chosen = man.Style;
            for (int i = 0; chosen == null && i < pool.Count; i++) if (T.Moves.Styles[pool[i]].Weapon == weapon) chosen = pool[i];
            return chosen == null ? v : WithFirstStyle(v, chosen);
        }

        /// <summary>His second weapon (a kind of the kit's choices or "none"), the legacy sidearm dropped; a kind that is not his kit's is refused.</summary>
        public SetupValue WithSecond(SetupValue v, string kind)
        {
            BodyInputs man = Man(v);
            if (kind != "none" && Array.IndexOf(Loadout.SecondOptions(T, T.Moves, man), kind) < 0) return v;
            man.Arms = man.Arms != null ? BodyInputsArms.JsWith(man.Arms, ("second", kind)) : BodyInputsArms.JsLiteral(("second", kind));
            man.SetKey("arms");
            man.JsDelete("sidearm");
            return Back(v, man);
        }

        /// <summary>His third weapon, at the saddle (a kind of the kit's choices for a rider, or "none"); a kind that is not his kit's is refused.</summary>
        public SetupValue WithThird(SetupValue v, string kind)
        {
            BodyInputs man = Man(v);
            BodyInputs riding = BodyInputs.JsWith(man, ("mounted", (object)true));
            if (kind != "none" && (!HorsesFns.CanRide(T, _memo, man) || Array.IndexOf(Loadout.ThirdOptions(T, T.Moves, riding), kind) < 0)) return v;
            man.Arms = man.Arms != null ? BodyInputsArms.JsWith(man.Arms, ("third", kind)) : BodyInputsArms.JsLiteral(("third", kind));
            man.SetKey("arms");
            return Back(v, man);
        }

        // ---- gear ----

        /// <summary>His armour and its slots (menu.js stepGear).</summary>
        public MakerGear Gear(SetupValue v)
        {
            BodyInputs man = Man(v);
            var gear = new MakerGear();
            OutfitWorn worn = Outfits.OutfitOf(T, _memo, man);
            gear.Kind = worn.Kind;
            gear.Set = worn.SetKey;
            OutfitSpec spec = JsObj.At(T.Outfits.Outfits, worn.Kind);
            IReadOnlyList<OutfitSet> sets = Outfits.OutfitSets(T, _memo, worn.Kind);
            OutfitSet set = null;
            for (int i = 0; i < sets.Count && set == null; i++) if (sets[i].Key == worn.SetKey) set = sets[i];
            gear.SetName = set?.Name ?? worn.SetKey;
            double own = man.Outfit?.Design ?? 0;
            gear.Finish = Js.NumberToString(Js.Round(own));
            if (set != null)
            {
                for (int i = 0; i < set.Designs.Length; i++)
                {
                    int at = (int)set.Designs[i];
                    OutfitDesign design = spec.Designs[at];
                    if (design.LevelOnly == true) continue;
                    gear.Finishes.Add(new MakerChoice(Js.NumberToString(at), design.Label ?? Js.NumberToString(at)));
                }
                if (gear.Finishes.Count < 2) gear.Finishes.Clear();
            }
            FinishOptions finishes = Outfits.FinishOptions(T, worn.Kind);
            AddFinishes(gear.Steels, finishes.Steel);
            AddFinishes(gear.Decors, finishes.Decor);
            gear.Steel = man.Outfit?.Steel ?? (finishes.Steel != null ? finishes.Steel[0][0] : null);
            gear.Decor = man.Outfit?.Decor ?? (finishes.Decor != null ? finishes.Decor[0][0] : null);
            gear.Cloth = worn.Look.Top != null || worn.Look.Bottom != null;
            gear.Top = man.Outfit?.Colors?.Top;
            gear.Bottom = man.Outfit?.Colors?.Bottom;
            string[] headgear = Outfits.HeadgearOptions(T, man.Outfit?.Kind ?? "boxing");
            for (int i = 0; i < headgear.Length; i++) gear.Headgears.Add(new MakerChoice(headgear[i], headgear[i] == "none" ? "none" : JsObj.At(T.Outfits.Headgear, headgear[i])?.Label ?? headgear[i]));
            gear.Headgear = man.Accessories != null && man.Accessories.Length > 0 ? man.Accessories[0] : "none";
            gear.Helm = Outfits.HelmSlotOf(T, _memo, man);
            AddTiers(gear.Helms, Outfits.HelmChoicesByTier(T, _memo));
            gear.ArmSlotOpen = Outfits.ArmSlotOpen(T, _memo, worn.Kind, worn.Design);
            gear.Arms = Outfits.ArmSlotOf(T, man);
            AddTiers(gear.ArmGuards, Outfits.ArmChoicesByTier(T, _memo));
            return gear;
        }

        private static void AddFinishes(List<MakerChoice> into, string[][] options)
        {
            if (options == null) return;
            for (int i = 0; i < options.Length; i++) into.Add(new MakerChoice(options[i][0], options[i][1]));
        }

        private static void AddTiers(List<MakerGroup> into, ChoicesOfTier[] tiers)
        {
            for (int t = 0; t < tiers.Length; t++)
            {
                var group = new MakerGroup(tiers[t].Tier, tiers[t].Tier);
                for (int i = 0; i < tiers[t].Choices.Length; i++) group.Choices.Add(new MakerChoice(tiers[t].Choices[i].Key, tiers[t].Choices[i].Name, tiers[t].Choices[i].Kg, tiers[t].Choices[i].Faction));
                into.Add(group);
            }
        }

        /// <summary>The cloth colours (CLOTH_COLORS): each name and its colour ('#rrggbb') as the key, in the table's order.</summary>
        public List<MakerChoice> ClothColours()
        {
            var colours = new List<MakerChoice>();
            for (int i = 0; i < T.Outfits.ClothColors.Count; i++) colours.Add(new MakerChoice(T.Outfits.ClothColors[T.Outfits.ClothColors.KeyAt(i)], T.Outfits.ClothColors.KeyAt(i)));
            return colours;
        }

        /// <summary>
        /// A set of the armour roster put on (menu.js pickSet): its first design, fresh cloth colours where the kit is another, his helmet and arm slots kept, and his
        /// headgear kept where the new kit offers it. A set the content lacks is refused.
        /// </summary>
        public SetupValue WithSet(SetupValue v, string kind, string key, double seed)
        {
            if (kind == null || key == null || !T.Outfits.Outfits.ContainsKey(kind)) return v;
            double? design = Outfits.FirstDesignOf(T, _memo, kind, key);
            if (!design.HasValue) return v;
            BodyInputs man = Man(v);
            BodyOutfit was = man.Outfit ?? BodyOutfit.JsLiteral(("kind", "boxing"), ("design", 0.0));
            bool changed = kind != was.Kind;
            var entries = new List<(string Key, object Value)> { ("kind", kind), ("design", design.Value) };
            BodyOutfitColors colours = changed ? Outfits.RandomColors(T, kind, Rng.Seeded(seed)) : was.Colors;
            if (colours != null) entries.Add(("colors", colours));
            if (was.Helm != null) entries.Add(("helm", was.Helm));
            if (was.BareHead == true) entries.Add(("bareHead", (object)true));
            if (was.Arms != null) entries.Add(("arms", was.Arms));
            if (was.BareArms == true) entries.Add(("bareArms", (object)true));
            man.Outfit = BodyOutfit.JsLiteral(entries.ToArray());
            man.SetKey("outfit");
            if (changed)
            {
                string head = man.Accessories != null && man.Accessories.Length > 0 ? man.Accessories[0] : null;
                if (Array.IndexOf(Outfits.HeadgearOptions(T, kind), head) < 0) { man.Accessories = new string[0]; man.SetKey("accessories"); }
            }
            SetupValue set = Back(v, man);
            set.Get("outfit")?.Members.Remove("handColors"); // (a set picked is dressed as the web dresses it: the cloth colours picked by hand are not carried)
            return set;
        }

        /// <summary>The set's finish (a design index of the set) chosen.</summary>
        public SetupValue WithFinish(SetupValue v, string design)
        {
            if (string.IsNullOrEmpty(design)) return v;
            double at = 0;
            for (int i = 0; i < design.Length; i++)
            {
                if (design[i] < '0' || design[i] > '9') return v;
                at = at * 10 + (design[i] - '0');
            }
            BodyInputs man = Man(v);
            if (man.Outfit == null) return v;
            man.Outfit = BodyOutfit.JsWith(man.Outfit, ("design", at));
            man.SetKey("outfit");
            return Back(v, man);
        }

        /// <summary>The steel's finish or the decoration ("steel" or "decor") chosen, as the kit offers it (its own or none where that is the value).</summary>
        public SetupValue WithMetal(SetupValue v, string field, string value)
        {
            if (field != "steel" && field != "decor") return v;
            BodyInputs man = Man(v);
            man.Outfit = Outfits.WithFinish(man.Outfit, field, value);
            man.SetKey("outfit");
            return Back(v, man);
        }

        /// <summary>The colour of the clothes under the kit ("top" or "bottom"): <paramref name="hex"/>, or the kit's own where it is null; it is his own pick, so an army's colours never paint over it (<c>handColors</c>).</summary>
        public SetupValue WithCloth(SetupValue v, string part, string hex)
        {
            if (part != "top" && part != "bottom") return v;
            SetupValue next = v.Clone();
            SetupValue outfit = next.Get("outfit");
            if (outfit == null || !outfit.IsPlain) return v;
            SetupValue colours = outfit.Get("colors");
            if (colours == null || !colours.IsPlain) { colours = SetupValue.NewObject(); outfit.Set("colors", colours); }
            if (hex == null || hex == OwnCloth) colours.Members.Remove(part);
            else colours.Set(part, hex);
            outfit.Set("handColors", true);
            return next;
        }

        /// <summary>His headgear (an option of his kit or "none").</summary>
        public SetupValue WithHeadgear(SetupValue v, string item)
        {
            BodyInputs man = Man(v);
            if (Array.IndexOf(Outfits.HeadgearOptions(T, man.Outfit?.Kind ?? "boxing"), item) < 0) return v;
            man.Accessories = item == "none" ? new string[0] : new[] { item };
            man.SetKey("accessories");
            return Back(v, man);
        }

        /// <summary>The helmet slot set: "own", "none" or the key of a helm of another kit.</summary>
        public SetupValue WithHelm(SetupValue v, string key)
        {
            BodyInputs man = Man(v);
            Outfits.SetHelmSlot(T, _memo, man, key);
            return Back(v, man);
        }

        /// <summary>The arm slot set: "own", "none" or the key of an arm guard of another kit.</summary>
        public SetupValue WithArmGuard(SetupValue v, string key)
        {
            BodyInputs man = Man(v);
            Outfits.SetArmSlot(T, _memo, man, key);
            return Back(v, man);
        }

        // ---- look: origin, skin ----

        private static List<string> OriginsOf(string sex)
        {
            var sets = new List<string>();
            string[] all = HrplFaceTables.FaceSets();
            for (int i = 0; i < all.Length; i++)
            {
                string[] faces = sex == "female" ? HrplFaceTables.SetFacesFemale(all[i]) : HrplFaceTables.SetFacesMale(all[i]);
                if (faces != null && faces.Length > 0) sets.Add(all[i]);
            }
            return sets;
        }

        private static string[] Ladder => HrplHeaderRecords.SkinLadder();

        private static string ToneOf(string set) => HrplFaceTables.RegionTone(HrplFaceRecords.ToOrigin(set)) ?? "medium";

        private static void ToneSpan(string set, out double low, out double high)
        {
            int middle = Array.IndexOf(Ladder, ToneOf(set));
            double reach = HrplFaceTables.ToneReachWide(HrplFaceRecords.ToOrigin(set)) ?? HrplFaceTables.ToneReachSteps;
            low = Js.Max(0, middle - reach);
            high = Js.Min(Ladder.Length - 1, middle + reach);
        }

        private static double Shade(string tone) => Js.Max(0, Array.IndexOf(Ladder, Array.IndexOf(Ladder, tone) >= 0 ? tone : "medium"));

        private static string ToneName(double shade) => Ladder[(int)Js.Min(Ladder.Length - 1, Js.Max(0, Js.Round(shade)))];

        private static double Finite(SetupValue look, string key)
        {
            SetupValue at = look.Get(key);
            return at != null && at.IsNumber && !double.IsNaN(at.Num) && !double.IsInfinity(at.Num) ? at.Num : double.NaN;
        }

        private static void SetShade(SetupValue look, double shade)
        {
            double rounded = Js.Round(shade * 100) / 100;
            look.Set("skinShade", rounded);
            look.Set("skinTone", ToneName(rounded));
        }

        /// <summary>faceregions.js settleOrigin: an origin with no faces among <paramref name="available"/> becomes the nearest that has some, the shade kept within its span.</summary>
        private static void SettleOrigin(SetupValue look, List<string> available)
        {
            string own = look.TextOf("faceRegion");
            if (own == null || available.Count == 0) return;
            string origin = HrplFaceRecords.NearestRegion(own, available);
            double shade = ShadeIn(origin, look);
            double now = Finite(look, "skinShade");
            if (origin == own && (double.IsNaN(now) || now == shade)) return;
            look.Set("faceRegion", origin);
            SetShade(look, shade);
        }

        /// <summary>faceregions.js skinShadeOf: the look's shade within the origin's span (the whole ladder for none), else its named tone's.</summary>
        private static double ShadeIn(string origin, SetupValue look)
        {
            double low = 0, high = Ladder.Length - 1;
            if (origin != null) ToneSpan(origin, out low, out high);
            double own = Finite(look, "skinShade");
            if (!double.IsNaN(own)) return Js.Min(high, Js.Max(low, own));
            double tone = Shade(look.TextOf("skinTone"));
            return Js.Min(high, Js.Max(low, tone));
        }

        /// <summary>His origin as the creator shows it (menu.js originNow): his own, else his kit's commonest, each the nearest of the sets with faces of his sex; null for an animal or a machine.</summary>
        private string OriginNow(SetupValue v, BodyInputs man)
        {
            if (!HrplFaceRecords.HasOrigin(man)) return null;
            List<string> regions = HrplFaceRecords.RegionsFor(man, null);
            return regions.Count == 0 ? null : HrplFaceRecords.NearestRegion(regions[0], OriginsOf(SexOf(v)));
        }

        /// <summary>The origins offered to his sex, by part of the world (facecatalog.js FACE_GROUPS), each labelled as its set is.</summary>
        public List<MakerGroup> Origins(SetupValue v)
        {
            List<string> available = OriginsOf(SexOf(v));
            var groups = new List<MakerGroup>();
            string[] order = { "europe", "middleEastCentralAsia", "eastAsia", "southeastAsia", "africa", "americas", "historical" };
            for (int g = 0; g < order.Length; g++)
            {
                MakerGroup group = null;
                for (int i = 0; i < available.Count; i++)
                {
                    if (OriginGroup(available[i]) != order[g]) continue;
                    group ??= new MakerGroup(order[g], OriginGroupName(order[g]));
                    group.Choices.Add(new MakerChoice(available[i], OriginName(available[i])));
                }
                if (group != null) groups.Add(group);
            }
            return groups;
        }

        /// <summary>His look (menu.js stepLook, stepHair).</summary>
        public MakerLook Look(SetupValue v)
        {
            BodyInputs man = Normalised(v);
            SetupValue look = LookOf(v.Clone());
            string origin = OriginNow(v, man);
            var made = new MakerLook
            {
                Sex = SexOf(v), Origin = origin, HasOrigin = origin != null, Eyes = look.TextOf("eyeColor"), HairStyle = look.TextOf("hairStyle"),
                HairColour = look.TextOf("hairColor"), FacialHair = look.TextOf("facialHair"), FaceShaped = SavedFighters.FaceOf(v) != null,
            };
            made.ShadeLeast = 0;
            made.ShadeMost = Ladder.Length - 1;
            if (origin != null) ToneSpan(origin, out made.ShadeLeast, out made.ShadeMost);
            // (the shade seen: his own once the origin is his, else, cast from his kit, the origin's own tone)
            made.Shade = origin == null || look.TextOf("faceRegion") != null ? ShadeIn(origin, look) : Shade(ToneOf(origin));
            return made;
        }

        /// <summary>The faces of the game's set his origin has of his sex (facecatalog.js), none for a man with no origin; the first is the face a new shaped face starts from.</summary>
        public string[] FaceIds(SetupValue v)
        {
            string origin = OriginNow(v, Normalised(v));
            if (origin == null) return new string[0];
            string[] faces = SexOf(v) == "female" ? HrplFaceTables.SetFacesFemale(origin) : HrplFaceTables.SetFacesMale(origin);
            return faces == null ? new string[0] : (string[])faces.Clone();
        }

        /// <summary>The ladder's tones, lightest first, as keys of the skin's words.</summary>
        public static string[] SkinTones() => (string[])Ladder.Clone();

        /// <summary>The tone nearest a shade.</summary>
        public static string ToneNameOf(double shade) => ToneName(shade);

        /// <summary>His origin chosen (menu.js originPicker): the faces of that people, the skin back at the people's own tone.</summary>
        public SetupValue WithOrigin(SetupValue v, string origin)
        {
            if (Array.IndexOf(HrplFaceTables.FaceSets(), origin) < 0) return v;
            SetupValue next = v.Clone();
            SetupValue look = LookOf(next);
            look.Set("faceRegion", origin);
            SetShade(look, Shade(ToneOf(origin)));
            return next;
        }

        /// <summary>His skin's shade (menu.js skinSlider), held to his origin's span; it settles the origin shown, since the shade is reckoned from it.</summary>
        public SetupValue WithShade(SetupValue v, double shade)
        {
            SetupValue next = v.Clone();
            SetupValue look = LookOf(next);
            string origin = OriginNow(v, Normalised(v));
            SetShade(look, origin == null ? Js.Min(Ladder.Length - 1, Js.Max(0, shade)) : ShadeSpan(origin, shade));
            if (origin != null && look.TextOf("faceRegion") == null) look.Set("faceRegion", origin);
            return next;
        }

        private static double ShadeSpan(string origin, double shade)
        {
            ToneSpan(origin, out double low, out double high);
            return Js.Min(high, Js.Max(low, shade));
        }

        /// <summary>His eyes (brown, hazel, blue, green, grey, amber).</summary>
        public SetupValue WithEyes(SetupValue v, string eyes) => WithLook(v, Array.IndexOf(Eyes(), eyes) >= 0, "eyeColor", eyes);

        /// <summary>The eye colours offered.</summary>
        public static string[] EyeColours() => Eyes();

        /// <summary>His facial hair (none, stubble, mustache, beard; a woman has none).</summary>
        public SetupValue WithFacialHair(SetupValue v, string hair) => SexOf(v) == "female" ? v : WithLook(v, Array.IndexOf(FacialHairs(), hair) >= 0, "facialHair", hair);

        /// <summary>The facial hair offered to a man.</summary>
        public static string[] FacialHairOptions() => FacialHairs();

        /// <summary>His hair colour ('#rrggbb').</summary>
        public SetupValue WithHairColour(SetupValue v, string hex) => WithLook(v, hex != null && hex.Length == 7 && hex[0] == '#', "hairColor", hex);

        /// <summary>His hair style (every style can be chosen); his own then, not his people's custom dealt (hairDealt off).</summary>
        public SetupValue WithHairStyle(SetupValue v, string style)
        {
            if (Array.IndexOf(HrplHair.ShapeKeys(), style) < 0) return v;
            SetupValue next = v.Clone();
            SetupValue look = LookOf(next);
            look.Set("hairStyle", style);
            look.Set("hairDealt", false);
            return next;
        }

        private static SetupValue WithLook(SetupValue v, bool valid, string key, string value)
        {
            if (!valid) return v;
            SetupValue next = v.Clone();
            LookOf(next).Set(key, value);
            return next;
        }

        // ---- the face catalog's names (facecatalog.js FACE_SETS, FACE_GROUPS) ----

        private static string OriginGroup(string set)
        {
            switch (set)
            {
                case "british": case "dutch": case "finnish": case "french": case "german": case "irish": case "russian": case "spanish": case "swedish": case "swiss": return "europe";
                case "afghan": case "iranian": case "uzbek": return "middleEastCentralAsia";
                case "chinese": case "japanese": case "korean": case "mongolian": return "eastAsia";
                case "filipino": case "thai": return "southeastAsia";
                case "blackSouthAfrican": case "ethiopian": case "westAfrican": return "africa";
                case "africanAmerican": case "mexican": case "puertoRican": case "whiteAmerican": return "americas";
                default: return "historical";
            }
        }

        private static string OriginGroupName(string group)
        {
            switch (group)
            {
                case "europe": return "Europe";
                case "middleEastCentralAsia": return "Middle East & Central Asia";
                case "eastAsia": return "East Asia";
                case "southeastAsia": return "Southeast Asia";
                case "africa": return "Africa";
                case "americas": return "The Americas";
                default: return "Historical";
            }
        }

        /// <summary>facecatalog.js FACE_SETS[set].label: a people's name in English.</summary>
        public static string OriginName(string set)
        {
            switch (set)
            {
                case "blackSouthAfrican": return "Black South African";
                case "westAfrican": return "West African";
                case "africanAmerican": return "African American";
                case "puertoRican": return "Puerto Rican";
                case "whiteAmerican": return "White American";
                case "graecoRoman": return "Graeco-Roman";
                case "preColonialAndean": return "Pre-Colonial Andean";
                default: return set.Length == 0 ? set : char.ToUpperInvariant(set[0]) + set.Substring(1);
            }
        }
    }
}
