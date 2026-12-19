// What a Deadliest Warrior fighter brings to the bout (menu.js versus: on foot or mounted, his armour, his weapons), asked of the content so that a screen
// names no body or engine type. A fighter is a SavedFighter (a roster man is SavedFighters.OfRoster); a choice (KitChoice) rides on a versus request as
// its `kits` (GameEntry.Kits) and is applied to the man when the bout is made (GameEntries.Read).
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    /// <summary>An armour a fighter may wear: its kit kind and set key (what a versus request carries) and its name.</summary>
    public sealed class ArmourOption
    {
        public readonly string Kind, Key, Name;

        public ArmourOption(string kind, string key, string name)
        {
            Kind = kind;
            Key = key;
            Name = name;
        }

        public bool Is(string kind, string key) => Kind == kind && Key == key;
    }

    /// <summary>A weapon or a style a fighter may fight with: its key (a style's, or a weapon kind) and its name.</summary>
    public sealed class KitWeapon
    {
        public readonly string Key, Name;

        public KitWeapon(string key, string name)
        {
            Key = key;
            Name = name;
        }
    }

    /// <summary>What the player chose for a fighter on a side: on a horse or not, an armour; each null where it is left as the fighter has it.</summary>
    public sealed class KitChoice
    {
        public bool? Mounted;
        public string ArmourKind, ArmourKey;

        public bool IsEmpty => !Mounted.HasValue && ArmourKind == null;

        public KitChoice Copy() => new KitChoice { Mounted = Mounted, ArmourKind = ArmourKind, ArmourKey = ArmourKey };

        /// <summary>The choice as a JSON object (what a versus side's `kits` holds).</summary>
        public string Json()
        {
            var o = new JsJson().Open();
            if (Mounted.HasValue) o.Value("mounted", Mounted.Value);
            if (ArmourKind != null) o.Object("armour").Value("kind", ArmourKind).Value("key", ArmourKey).Close();
            return o.Close().Text;
        }

        /// <summary>The choice an object holds (unknown keys ignored); null for none.</summary>
        public static KitChoice Read(DataNode node)
        {
            if (node == null || !node.IsObject) return null;
            var choice = new KitChoice();
            if (node.Has("mounted") && node["mounted"].IsBool) choice.Mounted = node["mounted"].Bool();
            if (node.Has("armour") && node["armour"].IsObject)
            {
                DataNode armour = node["armour"];
                if (armour.Has("kind") && armour["kind"].IsString && armour.Has("key") && armour["key"].IsString)
                {
                    choice.ArmourKind = armour["kind"].Text();
                    choice.ArmourKey = armour["key"].Text();
                }
            }
            return choice;
        }
    }

    /// <summary>A fighter with a choice applied, as the screen shows him: whether he rides and on what, his armour and its choices, his weapons and theirs.</summary>
    public sealed class FighterKitView
    {
        public bool CanRide, Bolted, Mounted;
        /// <summary>His horse's breed key and name (null where he cannot ride) and the barding his kit puts on it ("bare" for none).</summary>
        public string BreedKey, Breed, Barding;
        public ArmourOption Worn;
        public IReadOnlyList<ArmourOption> Armours;
        /// <summary>His main weapon as a style (his kit's choices, his own among them) and his second as a weapon kind ("none" for none; null where his kit has no choice).</summary>
        public string Style, Second;
        public IReadOnlyList<KitWeapon> Styles, Seconds;
    }

    /// <summary>The fighters' kit readers over a content (<see cref="GameContent.Kits"/>).</summary>
    public sealed class FighterKits
    {
        private readonly GameContent _content;
        private readonly MemoTables _memo = new MemoTables();

        public FighterKits(GameContent content)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
        }

        private Tables T => _content.T;

        /// <summary>The fighter with the choice applied, as the screen shows him.</summary>
        public FighterKitView View(SavedFighter fighter, KitChoice choice)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));
            BodyInputs man = Apply(SavedFighters.InputsOf(fighter.Inputs), choice);
            return ViewOf(man, fighter.Faction);
        }

        /// <summary>Whether the fighter with the choice applied rides (a horseman fights on the open field, not in the Colosseum).</summary>
        public bool Rides(SavedFighter fighter, KitChoice choice)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));
            return HorsesFns.IsMounted(T, _memo, Apply(SavedFighters.InputsOf(fighter.Inputs), choice));
        }

        /// <summary>Whether the fighter with the choice applied fights with a weapon (menu.js:829 `STYLES[style]?.weapon`).</summary>
        public bool Armed(SavedFighter fighter, KitChoice choice)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));
            BodyInputs man = Apply(SavedFighters.InputsOf(fighter.Inputs), choice);
            return man.Style != null && T.Moves.Styles.ContainsKey(man.Style) && T.Moves.Styles[man.Style].Weapon != null;
        }

        private FighterKitView ViewOf(BodyInputs man, string faction)
        {
            var view = new FighterKitView { CanRide = HorsesFns.CanRide(T, _memo, man), Bolted = HorsesFns.BoltedOn(T, _memo, man), Mounted = HorsesFns.IsMounted(T, _memo, man) };
            MountKit mount = HorsesFns.MountOf(T, _memo, man);
            if (mount != null)
            {
                view.BreedKey = mount.Breed;
                view.Breed = HorsesFns.BreedOf(T, mount.Breed)?.Label ?? mount.Breed;
                view.Barding = mount.Barding;
            }
            ArmourSet worn = _content.Editor.KitArmourOf(man);
            string people = _content.Factions.PolityKey(faction) ?? _content.Factions.PolityOfMan(_memo, man);
            var armours = new List<ArmourOption>();
            foreach (ArmourSet set in _content.Editor.ArmourChoices(_content.Custom.KitKindsOf(people), man)) armours.Add(new ArmourOption(set.Kind, set.Key, set.Name ?? set.Key)); // js-for-of
            view.Armours = armours;
            view.Worn = new ArmourOption(worn.Kind, worn.Key, NameOfArmour(armours, worn));
            view.Style = man.Style;
            var styles = new List<KitWeapon>();
            string[] firsts = Loadout.FirstOptions(T, T.Moves, man);
            bool has = false;
            for (int i = 0; i < firsts.Length; i++)
            {
                styles.Add(new KitWeapon(firsts[i], T.Moves.Styles[firsts[i]].Label ?? firsts[i]));
                if (firsts[i] == man.Style) has = true;
            }
            if (!has && man.Style != null && T.Moves.Styles.ContainsKey(man.Style)) styles.Insert(0, new KitWeapon(man.Style, T.Moves.Styles[man.Style].Label ?? man.Style));
            view.Styles = styles;
            var seconds = new List<KitWeapon>();
            string[] options = Loadout.SecondOptions(T, T.Moves, man);
            if (options.Length > 0) seconds.Add(new KitWeapon("none", "none"));
            for (int i = 0; i < options.Length; i++) seconds.Add(new KitWeapon(options[i], JsObj.At(T.Weapons.Weapons, options[i])?.Label ?? options[i]));
            view.Seconds = seconds;
            view.Second = options.Length == 0 ? null : Loadout.ResolveArms(T, T.Moves, man).Second ?? "none";
            return view;
        }

        private static string NameOfArmour(List<ArmourOption> armours, ArmourSet worn)
        {
            for (int i = 0; i < armours.Count; i++) if (armours[i].Is(worn.Kind, worn.Key)) return armours[i].Name;
            return worn.Key;
        }

        /// <summary>
        /// The man with the choice applied (a new man): in the armour chosen (its first design and its own headgear, as the setup editor puts him in a kit;
        /// a kit this game lacks is left), on a horse or on foot as chosen (a man who cannot ride stays on foot; a robot dog's rider is always bolted on).
        /// </summary>
        public BodyInputs Apply(BodyInputs inputs, KitChoice choice)
        {
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            BodyInputs man = BodyInputsClone.Of(inputs);
            if (choice == null) return man;
            if (choice.ArmourKind != null) man = _content.Editor.EditFighter(man, new UnitEditChange { Armour = new ArmourSet(choice.ArmourKind, choice.ArmourKey) });
            if (choice.Mounted.HasValue) CastMakers.Assign(man, "mounted", (choice.Mounted.Value || HorsesFns.BoltedOn(T, _memo, man)) && HorsesFns.CanRide(T, _memo, man));
            return man;
        }

        /// <summary>
        /// The fighter adjusted: his main weapon as a style of his kit (<paramref name="style"/>), his second weapon (a kind from his kit's choices or "none"),
        /// and the choice's armour; each left as he has it where null or not his kit's to give. A new fighter (his mount choice kept as he rides); the one
        /// given is not changed.
        /// </summary>
        public SavedFighter Adjust(SavedFighter fighter, KitChoice choice, string style, string second)
        {
            if (fighter == null) throw new ArgumentNullException(nameof(fighter));
            BodyInputs man = Apply(SavedFighters.InputsOf(fighter.Inputs), choice);
            if (style != null && T.Moves.Styles.ContainsKey(style) && Array.IndexOf(Loadout.FirstOptions(T, T.Moves, man), style) >= 0)
            {
                man.Style = style;
                man.SetKey("style");
            }
            if (second != null && (second == "none" || Array.IndexOf(Loadout.SecondOptions(T, T.Moves, man), second) >= 0))
            {
                man.Arms = man.Arms != null ? BodyInputsArms.JsWith(man.Arms, ("second", second)) : BodyInputsArms.JsLiteral(("second", second));
                man.SetKey("arms");
                if (man.Sidearm != null) { man.Sidearm = null; man.SetKey("sidearm"); } // (the old sidearm no longer chooses)
            }
            SetupValue value = SavedFighters.ValueOf(man);
            value.Members.Remove("leads");
            value.Members.Remove("saved");
            SavedFighters.CarryOver(fighter.Inputs, value); // (what the creator kept beside him, his face and his cloth picks, is still his)
            return new SavedFighter { Inputs = value, Title = fighter.Title, Faction = fighter.Faction, Mounted = HorsesFns.IsMounted(T, _memo, man) };
        }
    }
}
