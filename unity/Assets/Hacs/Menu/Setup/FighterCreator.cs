using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>A people or period the creator's fighter may come from (the roster's factions): its key, its label and the roster fighters of it (by index).</summary>
    public sealed class CreatorCulture
    {
        public readonly string Key, Label;
        public readonly IReadOnlyList<int> Fighters;

        public CreatorCulture(string key, string label, IReadOnlyList<int> fighters)
        {
            Key = key;
            Label = label;
            Fighters = fighters;
        }
    }

    /// <summary>
    /// The Deadliest Warrior character creator's state (src/menu.js wizard, ten steps as the web has them): who he is (name, sex, the man he is made from, a unit
    /// of the roster), his body (height, frame, the stats it makes), what he eats and how he trains (a calorie range of his own body, training in hours, the curve),
    /// his style (every style by faction), his weapons (first, second, the saddle's), his gear (the whole armour roster, helm and arm slots, finish, steel and
    /// decoration, cloth colours, headgear), his look (a face shaped, origin, skin, eyes), his hair, and the end, <see cref="Save"/>, which keeps him in My fighters
    /// so that he is in the versus lists and fights. He is one man as a fighter's code holds him (a <see cref="SetupValue"/>), so every field round-trips through
    /// the code; the content's own readers (<see cref="FighterMaker"/>) answer what he may be. A fighter kept can be opened again (<see cref="Editing"/>) and changed
    /// or deleted; the man shown in a corner can be taken as the start (<see cref="Copy"/>). Plain data, so the screen names no sim type.
    /// </summary>
    public sealed class FighterCreator
    {
        /// <summary>The steps, in order (the screen's step dots): menu.js's ten.</summary>
        public static readonly IReadOnlyList<string> Steps = new[] { "who", "body", "eating", "training", "style", "arms", "gear", "look", "hair", "ready" };

        public const int NameMost = 32;
        public const double AgeLeast = 18, AgeMost = 100, HeightLeast = 150, HeightMost = 210;
        public static readonly IReadOnlyList<string> Frames = new[] { "small", "medium", "large" };
        /// <summary>The value the kit's own cloth colour has in a picker (menu.js clothPicker).</summary>
        public const string OwnCloth = "#000001";
        /// <summary>The name a fighter with none typed has (menu.js: `name.value || 'Fighter'`).</summary>
        public const string NamelessName = "Fighter";

        // What a man the inputs say nothing of is taken to be (an adult of average height, build and training).
        private const double AgeOf = 27, HeightOf = 175, ExerciseOf = 0.5, CaloriesOf = 2500;

        private readonly VersusFighters _fighters;
        private readonly MyFighters _mine;
        private readonly FighterMaker _maker;
        private readonly GameContent _content;
        private readonly IReadOnlyList<CreatorCulture> _cultures;

        private SetupValue _man;
        private string _editing;
        private int _baseIndex = -1;
        private string _faction = "";
        private bool _gearTouched;
        private readonly HashSet<string> _said = new HashSet<string>();
        private int _deals;
        private MenuRosters _rosters;
        private string _curveKey;
        private List<CurvePoint> _curve;

        public FighterCreator(VersusFighters fighters, MyFighters mine, GameContent content)
        {
            _fighters = fighters ?? throw new ArgumentNullException(nameof(fighters));
            _mine = mine ?? throw new ArgumentNullException(nameof(mine));
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _maker = FighterMaker.Of(content);
            _cultures = CulturesOf(fighters, content);
            Start(1);
        }

        /// <summary>
        /// A creator that starts from the fighter shown in a corner (menu.js Copy: his body, style, kit and look as they are, to change); the one made stands as a new
        /// fighter of his own, kept in My fighters when he is saved.
        /// </summary>
        public static FighterCreator FromFighter(VersusFighters fighters, MyFighters mine, GameContent content, FighterPick pick)
        {
            var creator = new FighterCreator(fighters, mine, content);
            creator.Copy(pick);
            return creator;
        }

        /// <summary>The peoples the man may come from, in the roster's order of them.</summary>
        public IReadOnlyList<CreatorCulture> Cultures => _cultures;

        private static IReadOnlyList<CreatorCulture> CulturesOf(VersusFighters fighters, GameContent content)
        {
            var labels = new Dictionary<string, string>();
            foreach (FactionOption option in CustomFactions.Of(content).Factions) labels[option.Key] = option.Label; // js-for-of
            var keys = new List<string>();
            var members = new Dictionary<string, List<int>>();
            for (int i = 0; i < fighters.Fighters.Count; i++)
            {
                string key = fighters.Fighters[i].Faction ?? "";
                if (!members.ContainsKey(key)) { members[key] = new List<int>(); keys.Add(key); }
                members[key].Add(i);
            }
            var list = new List<CreatorCulture>();
            foreach (string key in keys) list.Add(new CreatorCulture(key, labels.TryGetValue(key, out string label) ? label : key, members[key])); // js-for-of
            return list;
        }

        // ---- starting ----

        /// <summary>Starts a new fighter: a man dealt at random (menu.js Make your own), under his own name.</summary>
        public void Start() => Start(unchecked(Environment.TickCount * 31 + ++_deals));

        /// <summary>Starts a new fighter from the man the seed deals (the same seed deals the same man).</summary>
        public void Start(int seed)
        {
            _editing = null;
            Take(_maker.Dealt(seed), "", -1);
        }

        /// <summary>Starts a new fighter from <paramref name="pick"/> as he stands (menu.js Copy): his own body, style, kit and look, under his own name.</summary>
        public void Copy(FighterPick pick)
        {
            if (pick == null) throw new ArgumentNullException(nameof(pick));
            SavedFighter baked = _fighters.Kits.Baked(pick);
            _editing = null;
            Take(baked.Inputs.Clone(), baked.Faction ?? "", pick.IsSaved ? -1 : pick.Index);
            string title = baked.Title;
            if (!string.IsNullOrEmpty(title)) Name = title;
        }

        /// <summary>
        /// Takes up a man of a battle being set up as he stands, to change what the player changes and nothing else: his armour stays when his weapons change, and he is kept
        /// nowhere. Returns him as taken up, for <see cref="MusterSheet.Rebuild"/> to tell what was changed.
        /// </summary>
        public FighterPick Adjusting(FighterPick man)
        {
            if (man == null || !man.IsSaved) throw new ArgumentException("a man of the battle");
            _editing = null;
            Take(_maker.Written(man.Saved.Inputs), man.Saved.Faction ?? "", -1);
            _gearTouched = true;
            _said.Clear();
            return Build();
        }

        /// <summary>What the player set since <see cref="Adjusting"/>, also where the man taken up had it so already: of several men the others may not.</summary>
        public IReadOnlyCollection<string> Said => _said;

        /// <summary>The man worn by the creator's face: the face kept for the player (the customiser's) put on a man started from, as the web starts a made fighter in the kept face.</summary>
        public void WearFace(CustomFace face)
        {
            if (face != null) _man = WithFace(_man, face);
        }

        private void Take(SetupValue man, string faction, int baseIndex)
        {
            _man = man;
            _faction = faction;
            _baseIndex = baseIndex;
            _gearTouched = false;
            _curveKey = null;
        }

        // ---- step 1: who he is ----

        /// <summary>His name (what he is kept under); trimmed, held to <see cref="NameMost"/> letters, and "Fighter" where none is typed.</summary>
        public string Name
        {
            get => FighterMaker.NameOf(_man);
            set
            {
                string text = (value ?? "").Trim();
                if (text.Length > NameMost) text = text.Substring(0, NameMost);
                _man.Set("name", text.Length == 0 ? NamelessName : text);
            }
        }

        /// <summary>The fighter kept that is being changed, or null for a new one.</summary>
        public string EditingName => _editing;

        /// <summary>The roster man he is made from (an index of <see cref="VersusFighters.Fighters"/>), or -1 where he was dealt, copied from a kept fighter or is a unit of the roster.</summary>
        public int Base => _baseIndex;

        /// <summary>The key of the people he is of ("" where he was dealt).</summary>
        public string CultureKey => _faction;

        /// <summary>Makes him from the roster's man at <paramref name="index"/> (his kit and body start as that man's own, the name stays); false for no such man.</summary>
        public bool UseBase(int index)
        {
            if (index < 0 || index >= _fighters.Fighters.Count) return false;
            string name = Name;
            SavedFighter saved = _fighters.Saved(index);
            Take(saved.Inputs.Clone(), saved.Faction ?? "", index);
            _man.Set("name", name);
            return true;
        }

        /// <summary>Makes him from a fighter as he stands (a card of the picker's: the roster's man, or one in a look of his people's own); the name stays.</summary>
        public void UseFighter(FighterPick pick)
        {
            if (pick == null) throw new ArgumentNullException(nameof(pick));
            string name = Name;
            SavedFighter baked = _fighters.Kits.Baked(pick);
            Take(baked.Inputs.Clone(), baked.Faction ?? "", pick.IsSaved ? -1 : pick.Index);
            _man.Set("name", name);
        }

        /// <summary>Makes him from a fighter kept; false for a name not kept.</summary>
        public bool UseMade(string kept)
        {
            FighterPick made = kept == null ? null : _mine.Kept(kept);
            if (made == null) return false;
            UseFighter(made);
            return true;
        }

        /// <summary>Makes him from the first man of a people; false for a people the roster lacks.</summary>
        public bool UseCulture(string key)
        {
            foreach (CreatorCulture culture in _cultures) if (culture.Key == key) return UseBase(culture.Fighters[0]); // js-for-of
            return false;
        }

        /// <summary>His sex ("male" or "female").</summary>
        public string Sex => FighterMaker.SexOf(_man);

        public bool SetSex(string sex)
        {
            if (sex != "male" && sex != "female") return false;
            _man = _maker.WithSex(_man, sex);
            _said.Add("sex");
            return true;
        }

        /// <summary>The roster pages' data (armour, weapons, units), for the pickers: made from the content with no descriptions unless a screen hands in a set that has them.</summary>
        public MenuRosters Rosters
        {
            get => _rosters ??= MenuRosters.Of(_content, RosterNotes.None);
            set => _rosters = value;
        }

        /// <summary>The styles a unit may fight in for the unit picker (every style a fighter may fight in).</summary>
        public bool UnitFits(string style)
        {
            foreach (CreatorGroup group in StyleGroups()) foreach (CreatorChoice choice in group.Choices) if (choice.Key == style) return true; // js-for-of
            return false;
        }

        // ---- what he may be given, grouped as everything picked is (PickBook) ----

        public PickList UnitPicks()
        {
            var fits = new HashSet<string>();
            foreach (UnitCard card in Rosters.Units.Entries) if (UnitFits(card.Style)) fits.Add(card.Id); // js-for-of
            return _fighters.Picks.Units(fits.Contains);
        }

        public PickList StylePicks() => _fighters.Picks.Styles(StyleGroups());
        public PickList ArmourPicks() => _fighters.Picks.Armour();
        public PickList HelmPicks() => _fighters.Picks.Slot(Gear.Helms);
        public PickList ArmGuardPicks() => _fighters.Picks.Slot(Gear.ArmGuards);
        public PickList OriginPicks() => PickList.Of(Origins());

        /// <summary>The weapons of <paramref name="offered"/>, by class.</summary>
        public PickList WeaponPicks(ICollection<string> offered) => _fighters.Picks.Weapons(offered.Contains);

        /// <summary>A unit of the unit roster's build copied into him (the roster's `id`); his name stays. False for no such unit or one that fights in a style a fighter may not.</summary>
        public bool UseUnit(string id)
        {
            SetupValue unit = _maker.OfUnit(id);
            if (unit == null) return false;
            string name = Name;
            Take(unit, _maker.FactionOf(unit) ?? "", -1);
            _gearTouched = true; // (as the web: a unit picked is dressed as he is)
            _man.Set("name", name);
            return true;
        }

        // ---- step 2: his body ----

        public double Age => NumberOf("age", AgeOf);
        public double HeightCm => NumberOf("heightCm", HeightOf);
        public string Frame { get { string frame = _man.TextOf("frame"); return frame == "small" || frame == "large" ? frame : "medium"; } }
        /// <summary>His training, 0 to 1.</summary>
        public double Exercise => NumberOf("exercise", ExerciseOf);
        public double Calories => NumberOf("calories", CaloriesOf);

        private double NumberOf(string key, double fallback)
        {
            SetupValue at = _man.Get(key);
            return at != null && at.IsNumber && !double.IsNaN(at.Num) ? at.Num : fallback;
        }

        private void Say(string key, double value)
        {
            _man.Set(key, value);
            _said.Add(key);
        }

        private static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

        public void SetAge(double age) => Say("age", Clamp(Math.Round(age), AgeLeast, AgeMost));
        public void SetHeight(double cm) => Say("heightCm", Clamp(Math.Round(cm), HeightLeast, HeightMost));
        public void SetExercise(double share) => Say("exercise", Clamp(share, 0, 1));

        /// <summary>His calories a day, held to the range his body has (<see cref="Eating"/>).</summary>
        public void SetCalories(double kcal)
        {
            EatingScale scale = Eating;
            Say("calories", Clamp(Math.Round(kcal), scale.Least, scale.Most));
        }

        /// <summary>His frame ("small", "medium" or "large"); false for any other.</summary>
        public bool SetFrame(string frame)
        {
            if (Array.IndexOf(new[] { "small", "medium", "large" }, frame) < 0) return false;
            _man.Set("frame", frame);
            _said.Add("frame");
            return true;
        }

        /// <summary>The weight, body fat, bench and sprint his body makes (the Body step's readout).</summary>
        public CreatorStats Stats()
        {
            MakerStats s = _maker.Stats(_man);
            return new CreatorStats(s.Weight, s.BodyFat, s.Bench, s.Sprint);
        }

        /// <summary>The calories a day his body may eat, [least, most] (BMI 10 to 100 at his height, age, sex and frame), as the Eating step's slider spans it.</summary>
        public double[] CalorieRange() => _maker.CalorieRange(_man);

        /// <summary>The Eating slider's travel over his body's calorie range (geometric: finer on the left).</summary>
        public EatingScale Eating { get { double[] range = CalorieRange(); return new EatingScale(range[0], range[1]); } }

        /// <summary>The hours a week a level of training (0 to 1) is.</summary>
        public double Hours(double level) => _maker.Hours(level);

        /// <summary>Bench and body fat across training 0 to 1 at his diet, twenty-one bodies (menu.js trainingCurve): the Training step's curve. Kept until his body changes.</summary>
        public IReadOnlyList<CurvePoint> TrainingCurve()
        {
            string key = Sex + "|" + HeightCm + "|" + Frame + "|" + Age + "|" + Calories;
            if (_curve != null && key == _curveKey) return _curve;
            var points = new List<CurvePoint>();
            for (int step = 0; step <= 20; step++)
            {
                double level = step / 20.0;
                SetupValue at = _man.Clone();
                at.Set("exercise", level);
                MakerStats s = _maker.Stats(at);
                points.Add(new CurvePoint(level, Math.Max(0, s.Bench), s.BodyFat));
            }
            _curveKey = key;
            _curve = points;
            return points;
        }

        /// <summary>What he costs (armycost.js manCost, silver oz) as he stands.</summary>
        public double CostSilver() => _maker.Cost(_man);

        /// <summary>His fighter's code as he stands (the web's format; what Copy puts on the clipboard).</summary>
        public string Code() => _fighters.Code(BuildSaved());

        // ---- step 5: his style ----

        /// <summary>Every style a fighter may fight in, by faction (the factions' order).</summary>
        public List<CreatorGroup> StyleGroups() => CreatorGroup.Of(_maker.StyleGroups());

        /// <summary>The style he fights in.</summary>
        public string Style => FighterMaker.StyleOf(_man);

        /// <summary>The faction of a style (the group it stands in).</summary>
        public string StyleFaction(string style) => _maker.StyleFaction(style);

        /// <summary>A style chosen (any a fighter fights in): dressed for it unless he has chosen what to wear already; false for a style he may not have.</summary>
        public bool ChooseStyle(string style)
        {
            _said.Add("style");
            SetupValue next = _maker.WithStyle(_man, style, _gearTouched, unchecked(style.Length * 17 + ++_deals * 7919));
            if (ReferenceEquals(next, _man)) return false;
            _man = next;
            return true;
        }

        // ---- step 6: his weapons; step 7: his gear (the kit's own choices, as VersusKits reads them) ----

        /// <summary>His kit as it stands: riding, armour and its choices, his weapons and theirs (what <see cref="VersusKits.Look"/> reads).</summary>
        public KitLook Kit => _fighters.Kits.Look(Pick());

        private FighterPick Pick()
        {
            SavedFighter saved = BuildSaved();
            saved.Faction = _faction; // (his kit's choices are those of the people he started from, whatever he wears now)
            return FighterPick.Kept(saved);
        }

        private void Adopt(FighterPick pick) => _man = _fighters.Kits.Baked(pick).Inputs.Clone();

        public void Ride(bool ride)
        {
            Adopt(_fighters.Kits.Ride(Pick(), ride));
            _gearTouched = true;
        }

        /// <summary>Puts him in an armour of <see cref="Kit"/>; false where it is not his kit's (or he wears it already).</summary>
        public bool Wear(KitArmour armour)
        {
            FighterPick pick = Pick();
            FighterPick worn = _fighters.Kits.WearArmour(pick, armour);
            if (ReferenceEquals(worn, pick)) return false;
            Adopt(worn);
            _gearTouched = true;
            return true;
        }

        /// <summary>His main weapon as a style of his kit; false where it is not.</summary>
        public bool SetStyle(string style)
        {
            if (!Has(Kit.Styles, style)) return false;
            _man = _fighters.Kits.Adjust(Pick(), style, null).Saved.Inputs.Clone();
            return true;
        }

        /// <summary>His second weapon or shield (a kind of his kit or "none"); false where it is not.</summary>
        public bool SetSecond(string second)
        {
            if (!Has(Kit.Seconds, second)) return false;
            _man = _maker.WithSecond(_man, second);
            _gearTouched = true;
            return true;
        }

        private static bool Has(List<KitArm> arms, string key)
        {
            for (int i = 0; i < arms.Count; i++) if (arms[i].Key == key) return true;
            return false;
        }

        /// <summary>His weapons by slot as the Arms step shows them.</summary>
        public CreatorArms Arms => CreatorArms.Of(_maker.Arms(_man));

        /// <summary>His main weapon chosen as a weapon (the weapon roster's pick): the style of his kit that fights with it; false where none does.</summary>
        public bool SetFirstWeapon(string weapon)
        {
            SetupValue next = _maker.WithFirstWeapon(_man, weapon);
            if (ReferenceEquals(next, _man)) return false;
            _man = next;
            return true;
        }

        /// <summary>His third weapon, at the saddle (a rider's); false where it is not his kit's.</summary>
        public bool SetThird(string third)
        {
            SetupValue next = _maker.WithThird(_man, third);
            if (ReferenceEquals(next, _man)) return false;
            _man = next;
            _gearTouched = true;
            return true;
        }

        /// <summary>His armour and what goes with it as the Gear step shows them.</summary>
        public CreatorGear Gear => CreatorGear.Of(_maker.Gear(_man));

        /// <summary>The cloth colours to pick for the clothes under the kit (CLOTH_COLORS): the colour as the key, its name.</summary>
        public List<CreatorChoice> ClothColours() => CreatorChoice.Of(_maker.ClothColours());

        /// <summary>A set of the armour roster put on (any kind and key of it); false for one the content lacks.</summary>
        public bool WearSet(string kind, string key)
        {
            _said.Add("outfit");
            _said.Add("accessories");
            SetupValue next = _maker.WithSet(_man, kind, key, unchecked(key.Length * 13 + ++_deals * 7919));
            if (ReferenceEquals(next, _man)) return false;
            _man = next;
            _gearTouched = true;
            return true;
        }

        public void SetFinish(string design) { _man = _maker.WithFinish(_man, design); _gearTouched = true; }

        /// <summary>The steel's finish ("steel") or the decoration ("decor") chosen.</summary>
        public void SetMetal(string field, string value) { _man = _maker.WithMetal(_man, field, value); _gearTouched = true; }

        /// <summary>The colour of the clothes' top or bottom ("top", "bottom"); <see cref="OwnCloth"/> for the kit's own.</summary>
        public void SetCloth(string part, string hex) { _man = _maker.WithCloth(_man, part, hex); _gearTouched = true; }

        public void SetHeadgear(string item) { _man = _maker.WithHeadgear(_man, item); _gearTouched = true; }
        public void SetHelm(string key) { _man = _maker.WithHelm(_man, key); _gearTouched = true; }
        public void SetArmGuard(string key) { _man = _maker.WithArmGuard(_man, key); _gearTouched = true; }

        // ---- steps 8 and 9: his look and his hair ----

        /// <summary>His look as the Look and Hair steps show it.</summary>
        public CreatorLook Look => CreatorLook.Of(_maker.Look(_man));

        /// <summary>The origins his sex has faces of, by part of the world.</summary>
        public List<CreatorGroup> Origins() => CreatorGroup.Of(_maker.Origins(_man));

        public void SetOrigin(string origin) => _man = _maker.WithOrigin(_man, origin);
        public void SetShade(double shade) => _man = _maker.WithShade(_man, shade);
        public void SetEyes(string eyes) => _man = _maker.WithEyes(_man, eyes);
        public static IReadOnlyList<string> EyeColours => FighterMaker.EyeColours();
        public static IReadOnlyList<string> SkinTones => FighterMaker.SkinTones();

        /// <summary>The hair styles offered to him (his sex's own first).</summary>
        public IReadOnlyList<string> HairStyles => FighterMaker.HairStylesFor(Sex);

        public void SetHairStyle(string style) => _man = _maker.WithHairStyle(_man, style);
        public void SetHairColour(string hex) => _man = _maker.WithHairColour(_man, hex);
        public void SetFacialHair(string hair) => _man = _maker.WithFacialHair(_man, hair);
        public static IReadOnlyList<string> FacialHairs => FighterMaker.FacialHairOptions();

        /// <summary>The face he shaped (the face customiser's record), or null where his face is his people's own.</summary>
        public CustomFace Face
        {
            get
            {
                SetupValue face = SavedFighters.FaceOf(_man);
                return face == null ? null : CustomFace.FromJson(face.Stringify());
            }
        }

        /// <summary>The faces his origin and sex have (a face of the game's set), the first being what a new shaped face starts from.</summary>
        public IReadOnlyList<string> FaceIds() => _maker.FaceIds(_man);

        /// <summary>Starts shaping his face (the neutral one of his origin) where none is; the face he has otherwise.</summary>
        public CustomFace ShapeFace()
        {
            CustomFace face = Face;
            if (face != null) return face;
            face = new CustomFace();
            IReadOnlyList<string> ids = FaceIds();
            if (ids.Count > 0) face.FaceId = ids[0];
            _man = WithFace(_man, face);
            return face;
        }

        /// <summary>Keeps the face shaped (what the customiser hands back) with him.</summary>
        public void SetFace(CustomFace face)
        {
            if (face == null) throw new ArgumentNullException(nameof(face));
            _man = WithFace(_man, face);
        }

        /// <summary>Gives up the face shaped: his people's own again.</summary>
        public void DropFace()
        {
            _man = _man.Clone();
            SetupValue look = _man.Get("look");
            if (look != null && look.IsPlain) look.Members.Remove("faceCustom");
        }

        private static SetupValue WithFace(SetupValue man, CustomFace face)
        {
            SetupValue next = man.Clone();
            SetupValue look = next.Get("look");
            if (look == null || !look.IsPlain) { look = SetupValue.NewObject(); next.Set("look", look); }
            look.Set("faceCustom", SetupValue.Parse(face.ToJson()));
            return next;
        }

        /// <summary>The face a fighter made wears in a fight (the customiser's record as the host reads it, GameRequest.FaceJson), or null where he has none.</summary>
        public static string FaceJsonOf(SavedFighter fighter) => fighter?.Inputs == null ? null : SavedFighters.FaceOf(fighter.Inputs)?.Stringify();

        // ---- step 10: ready ----

        /// <summary>Whether he can be kept: always (a name left out is "Fighter").</summary>
        public bool Ready => true;

        private SavedFighter BuildSaved()
        {
            SetupValue inputs = _man.Clone();
            string name = Name;
            if (name.Length == 0) { name = NamelessName; inputs.Set("name", name); }
            return new SavedFighter { Inputs = inputs, Title = name, Faction = _maker.FactionOf(inputs) ?? _faction, Mounted = _maker.Rides(inputs) };
        }

        /// <summary>He as a fighter to fight with (not yet kept): the man as made, under his name.</summary>
        public FighterPick Build() => FighterPick.Kept(BuildSaved());

        /// <summary>
        /// Keeps him in My fighters (so that he is in the versus lists) and returns the name he is kept under; null where the store will not keep him (then a fighter
        /// being changed is as he was). A fighter being changed is replaced.
        /// </summary>
        public string Save()
        {
            FighterPick made = Build();
            FighterPick old = _editing == null ? null : _mine.Kept(_editing);
            if (_editing != null) _mine.Delete(_editing);
            string kept = _mine.Save(made);
            if (kept == null && old != null) _mine.Save(old);
            if (kept != null) _editing = kept;
            return kept;
        }

        // ---- the fighters made ----

        /// <summary>The names of the fighters kept, newest first (the creator's own list: change or delete one).</summary>
        public IReadOnlyList<string> Mine() => _mine.Names();

        /// <summary>Opens a fighter kept to change: his name, his body, his kit and his look are his; false for a name not kept.</summary>
        public bool Editing(string name)
        {
            FighterPick kept = name == null ? null : _mine.Kept(name);
            if (kept == null) return false;
            Take(kept.Saved.Inputs.Clone(), kept.Saved.Faction ?? "", -1);
            _man.Set("name", kept.Saved.Title);
            _gearTouched = true;
            _editing = name;
            return true;
        }

        /// <summary>Forgets a fighter kept; false for a name not kept. A fighter being changed becomes a new one.</summary>
        public bool Delete(string name)
        {
            if (name == null || _mine.Kept(name) == null) return false;
            bool done = _mine.Delete(name);
            if (done && _editing == name) _editing = null;
            return done;
        }
    }
}
