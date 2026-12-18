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
    /// The Deadliest Warrior character creator's state (src/menu.js wizard, the basic Unity version, D61): who he is (a name and the people and man he is made from),
    /// his body (age, height, frame, training, eating), his kit (riding, armour, main and second weapon or shield, the content's own choices through
    /// <see cref="VersusKits"/>) and the end, <see cref="Save"/>, which keeps him in My fighters so that he is in the versus lists and fights. A fighter kept can be
    /// opened again (<see cref="Editing"/>) and changed or deleted. Plain data, so the screen names no sim type; each step's reads and setters are its own.
    /// </summary>
    public sealed class FighterCreator
    {
        /// <summary>The steps, in order (the screen's step dots): who he is, his body, his kit, ready to keep.</summary>
        public static readonly IReadOnlyList<string> Steps = new[] { "who", "body", "kit", "ready" };

        public const int NameMost = 32;
        public const double AgeLeast = 18, AgeMost = 100, HeightLeast = 150, HeightMost = 210, CaloriesLeast = 1200, CaloriesMost = 5000;
        public static readonly IReadOnlyList<string> Frames = new[] { "small", "medium", "large" };

        // What a man the inputs say nothing of is taken to be (an adult of average height, build and training).
        private const double AgeOf = 27, HeightOf = 175, ExerciseOf = 0.5, CaloriesOf = 2500;

        private readonly VersusFighters _fighters;
        private readonly MyFighters _mine;
        private readonly IReadOnlyList<CreatorCulture> _cultures;

        private FighterPick _pick;
        private string _name = "";
        private string _editing;
        private int _baseIndex = -1;
        private string _faction = "";
        private double _age = AgeOf, _height = HeightOf, _exercise = ExerciseOf, _calories = CaloriesOf;
        private string _frame = "medium";
        private bool _bodyTouched;

        public FighterCreator(VersusFighters fighters, MyFighters mine, GameContent content)
        {
            _fighters = fighters ?? throw new ArgumentNullException(nameof(fighters));
            _mine = mine ?? throw new ArgumentNullException(nameof(mine));
            if (content == null) throw new ArgumentNullException(nameof(content));
            _cultures = CulturesOf(fighters, content);
            Use(FighterPick.Roster(0));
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

        // ---- step 1: who he is ----

        /// <summary>His name (what he is kept under); trimmed, and held to <see cref="NameMost"/> letters.</summary>
        public string Name
        {
            get => _name;
            set
            {
                string text = (value ?? "").Trim();
                _name = text.Length > NameMost ? text.Substring(0, NameMost) : text;
            }
        }

        /// <summary>The fighter kept that is being changed, or null for a new one.</summary>
        public string EditingName => _editing;

        /// <summary>The roster man he is made from (an index of <see cref="VersusFighters.Fighters"/>), or -1 where he is made from a fighter kept.</summary>
        public int Base => _baseIndex;

        /// <summary>The key of the people he is of.</summary>
        public string CultureKey => _faction;

        /// <summary>Makes him from the roster's man at <paramref name="index"/> (his kit and body start as that man's own); false for no such man.</summary>
        public bool UseBase(int index)
        {
            if (index < 0 || index >= _fighters.Fighters.Count) return false;
            Use(FighterPick.Roster(index));
            return true;
        }

        /// <summary>Makes him from the first man of a people; false for a people the roster lacks.</summary>
        public bool UseCulture(string key)
        {
            foreach (CreatorCulture culture in _cultures) if (culture.Key == key) return UseBase(culture.Fighters[0]); // js-for-of
            return false;
        }

        private void Use(FighterPick pick)
        {
            _pick = pick;
            _baseIndex = pick.IsSaved ? -1 : pick.Index;
            _faction = pick.IsSaved ? pick.Saved.Faction ?? "" : _fighters.Fighters[pick.Index].Faction ?? "";
            ReadBody(_fighters.SavedOf(pick));
            _bodyTouched = false;
        }

        // ---- step 2: his body ----

        public double Age => _age;
        public double HeightCm => _height;
        public string Frame => _frame;
        /// <summary>His training, 0 to 1.</summary>
        public double Exercise => _exercise;
        public double Calories => _calories;

        public void SetAge(double age) { _age = Clamp(Math.Round(age), AgeLeast, AgeMost); _bodyTouched = true; }
        public void SetHeight(double cm) { _height = Clamp(Math.Round(cm), HeightLeast, HeightMost); _bodyTouched = true; }
        public void SetExercise(double share) { _exercise = Clamp(share, 0, 1); _bodyTouched = true; }
        public void SetCalories(double kcal) { _calories = Clamp(Math.Round(kcal), CaloriesLeast, CaloriesMost); _bodyTouched = true; }

        /// <summary>His frame ("small", "medium" or "large"); false for any other.</summary>
        public bool SetFrame(string frame)
        {
            if (Array.IndexOf(new[] { "small", "medium", "large" }, frame) < 0) return false;
            _frame = frame;
            _bodyTouched = true;
            return true;
        }

        private static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;

        private void ReadBody(SavedFighter fighter)
        {
            SetupValue v = fighter.Inputs;
            _age = NumberOf(v, "age", AgeOf);
            _height = NumberOf(v, "heightCm", HeightOf);
            _exercise = NumberOf(v, "exercise", ExerciseOf);
            _calories = NumberOf(v, "calories", CaloriesOf);
            string frame = v.TextOf("frame");
            _frame = frame == "small" || frame == "large" ? frame : "medium";
        }

        private static double NumberOf(SetupValue v, string key, double fallback)
        {
            SetupValue at = v.Get(key);
            return at != null && at.IsNumber && !double.IsNaN(at.Num) ? at.Num : fallback;
        }

        // ---- step 3: his kit ----

        /// <summary>His kit as it stands: riding, armour and its choices, his weapons and theirs (what <see cref="VersusKits.Look"/> reads).</summary>
        public KitLook Kit => _fighters.Kits.Look(_pick);

        public void Ride(bool ride) => _pick = _fighters.Kits.Ride(_pick, ride);

        /// <summary>Puts him in an armour of <see cref="Kit"/>; false where it is not his kit's (or he wears it already).</summary>
        public bool Wear(KitArmour armour)
        {
            FighterPick worn = _fighters.Kits.WearArmour(_pick, armour);
            bool changed = !ReferenceEquals(worn, _pick);
            _pick = worn;
            return changed;
        }

        /// <summary>His main weapon as a style of his kit; false where it is not.</summary>
        public bool SetStyle(string style)
        {
            if (!Has(Kit.Styles, style)) return false;
            _pick = _fighters.Kits.Adjust(_pick, style, null);
            return true;
        }

        /// <summary>His second weapon or shield (a kind of his kit or "none"); false where it is not.</summary>
        public bool SetSecond(string second)
        {
            if (!Has(Kit.Seconds, second)) return false;
            _pick = _fighters.Kits.Adjust(_pick, null, second);
            return true;
        }

        private static bool Has(List<KitArm> arms, string key)
        {
            for (int i = 0; i < arms.Count; i++) if (arms[i].Key == key) return true;
            return false;
        }

        // ---- step 4: ready ----

        /// <summary>Whether he can be kept: he has a name.</summary>
        public bool Ready => _name.Length > 0;

        /// <summary>He as a fighter to fight with (not yet kept): the man chosen, his kit baked in, his body as set, under his name; null where he has no name yet.</summary>
        public FighterPick Build()
        {
            if (!Ready) return null;
            SavedFighter baked = _fighters.Kits.Baked(_pick);
            SetupValue inputs = baked.Inputs.Clone();
            if (_bodyTouched)
            {
                inputs.Set("age", _age);
                inputs.Set("heightCm", _height);
                inputs.Set("frame", _frame);
                inputs.Set("exercise", _exercise);
                inputs.Set("calories", _calories);
            }
            inputs.Set("name", _name);
            return FighterPick.Kept(new SavedFighter { Inputs = inputs, Title = _name, Faction = baked.Faction, Mounted = baked.Mounted });
        }

        /// <summary>
        /// Keeps him in My fighters (so that he is in the versus lists) and returns the name he is kept under; null where he has no name or the store will not
        /// keep him (then a fighter being changed is as he was). A fighter being changed is replaced.
        /// </summary>
        public string Save()
        {
            FighterPick made = Build();
            if (made == null) return null;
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

        /// <summary>Opens a fighter kept to change: his name, his body and his kit are his; false for a name not kept.</summary>
        public bool Editing(string name)
        {
            FighterPick kept = name == null ? null : _mine.Kept(name);
            if (kept == null) return false;
            Use(kept);
            _name = kept.Saved.Title;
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

        /// <summary>Starts a new fighter (the first man of the roster, no name).</summary>
        public void Start()
        {
            _editing = null;
            _name = "";
            Use(FighterPick.Roster(0));
        }
    }
}
