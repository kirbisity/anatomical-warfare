using System;
using Hacs.Content;
using Hacs.Game.Host;

namespace Hacs.Menu.Setup
{
    /// <summary>
    /// What a Deadliest Warrior corner's fighter brings (menu.js versus: ride or fight on foot, his armour, adjusting his weapons): the view of a pick with what was
    /// chosen for him, and the choices as picks (a choice rides on its <see cref="FighterPick.Kit"/> to the request). Plain data over the host's readers, so the
    /// screen names no body or engine type; every call leaves the pick it was given as it was.
    /// </summary>
    public sealed class VersusKits
    {
        private readonly VersusFighters _fighters;
        private readonly FighterKits _kits;

        private VersusKits(VersusFighters fighters, FighterKits kits)
        {
            _fighters = fighters;
            _kits = kits;
        }

        public static VersusKits Of(VersusFighters fighters, GameContent content)
        {
            if (fighters == null) throw new ArgumentNullException(nameof(fighters));
            if (content == null) throw new ArgumentNullException(nameof(content));
            return new VersusKits(fighters, content.Kits);
        }

        /// <summary>The pick as he stands with what was chosen for him: whether he rides (and on what), his armour and its choices, his weapons and theirs.</summary>
        public FighterKitView View(FighterPick pick) => _kits.View(_fighters.SavedOf(pick), pick.Kit);

        /// <summary>
        /// <see cref="View"/> as the screen reads it: the menu's own plain types (<see cref="KitLook"/>), since the screens' assembly (Hacs.Menu.UI) reaches
        /// the sim only through this one and may name none of the host's types.
        /// </summary>
        public KitLook Look(FighterPick pick)
        {
            FighterKitView v = View(pick);
            var look = new KitLook
            {
                CanRide = v.CanRide, Bolted = v.Bolted, Mounted = v.Mounted, Breed = v.Breed, Barding = v.Barding,
                Worn = v.Worn == null ? null : new KitArmour(v.Worn.Kind, v.Worn.Key, v.Worn.Name),
                Style = v.Style, Second = v.Second,
            };
            for (int i = 0; i < v.Armours.Count; i++) look.Armours.Add(new KitArmour(v.Armours[i].Kind, v.Armours[i].Key, v.Armours[i].Name));
            for (int i = 0; i < v.Styles.Count; i++) look.Styles.Add(new KitArm(v.Styles[i].Key, v.Styles[i].Name));
            for (int i = 0; i < v.Seconds.Count; i++) look.Seconds.Add(new KitArm(v.Seconds[i].Key, v.Seconds[i].Name));
            return look;
        }

        /// <summary><see cref="Wear(FighterPick, ArmourOption)"/> by the armour's kind and key (one of <see cref="KitLook.Armours"/>).</summary>
        public FighterPick WearArmour(FighterPick pick, KitArmour armour)
        {
            if (armour == null) throw new ArgumentNullException(nameof(armour));
            return Wear(pick, new ArmourOption(armour.Kind, armour.Key, armour.Name));
        }

        /// <summary>His armours, by people (the ids are "kind/key").</summary>
        public PickList ArmourPicks(KitLook look) => _fighters.Picks.Armour(id => look.Armours.Exists(armour => armour.Kind + "/" + armour.Key == id));

        /// <summary>Whether he can be put on a horse (a man of a people that did not ride, a beast or a machine, cannot).</summary>
        public bool CanRide(FighterPick pick) => View(pick).CanRide;

        /// <summary>The pick set to ride or to fight on foot; a man who cannot ride is returned as he was, and a robot's rider stays bolted on.</summary>
        public FighterPick Ride(FighterPick pick, bool ride)
        {
            FighterKitView view = View(pick);
            if (!view.CanRide || view.Bolted) return pick;
            KitChoice kit = pick.Kit?.Copy() ?? new KitChoice();
            kit.Mounted = ride;
            return pick.WithKit(kit);
        }

        /// <summary>The pick put in the armour of <paramref name="armour"/> (one of his <see cref="FighterKitView.Armours"/>); the one he wears as the roster gives him is no choice at all.</summary>
        public FighterPick Wear(FighterPick pick, ArmourOption armour)
        {
            if (armour == null) throw new ArgumentNullException(nameof(armour));
            KitChoice kit = pick.Kit?.Copy() ?? new KitChoice();
            // (his own armour again: the choice taken back, so he keeps his own design and headgear)
            FighterKitView own = _kits.View(_fighters.SavedOf(pick), WithoutArmour(pick.Kit));
            if (own.Worn.Is(armour.Kind, armour.Key)) { kit.ArmourKind = null; kit.ArmourKey = null; }
            else if (ContainsArmour(own, armour))
            {
                kit.ArmourKind = armour.Kind;
                kit.ArmourKey = armour.Key;
            }
            else return pick;
            return pick.WithKit(kit);
        }

        private static bool ContainsArmour(FighterKitView view, ArmourOption armour)
        {
            for (int i = 0; i < view.Armours.Count; i++) if (view.Armours[i].Is(armour.Kind, armour.Key)) return true;
            return false;
        }

        private static KitChoice WithoutArmour(KitChoice kit)
        {
            if (kit == null) return null;
            KitChoice copy = kit.Copy();
            copy.ArmourKind = null;
            copy.ArmourKey = null;
            return copy;
        }

        /// <summary>The pick as a saved fighter with what was chosen for him (riding, armour) made part of him.</summary>
        public SavedFighter Baked(FighterPick pick) => _kits.Adjust(_fighters.SavedOf(pick), pick.Kit, null, null);

        /// <summary>
        /// The pick's fighter adjusted (the editor's Apply): his armour as shown, his main weapon as a style of his kit and his second weapon (a kind of his kit or
        /// "none"), each as he has it where null. A saved fighter (his own inputs, usable on either side), not yet kept: <see cref="MyFighters.Save"/> keeps him.
        /// </summary>
        public FighterPick Adjust(FighterPick pick, string style, string second)
        {
            if (pick == null) throw new ArgumentNullException(nameof(pick));
            SavedFighter made = _kits.Adjust(_fighters.SavedOf(pick), pick.Kit, style, second);
            return FighterPick.Kept(made);
        }
    }

    /// <summary>An armour a fighter may wear, as the versus screen shows it (the host's ArmourOption, in the menu's own type).</summary>
    public sealed class KitArmour
    {
        public readonly string Kind, Key, Name;
        public KitArmour(string kind, string key, string name) { Kind = kind; Key = key; Name = name; }
        public bool Is(string kind, string key) => Kind == kind && Key == key;
    }

    /// <summary>A weapon choice (a style of his kit or a second weapon), as the versus screen shows it.</summary>
    public sealed class KitArm
    {
        public readonly string Key, Name;
        public KitArm(string key, string name) { Key = key; Name = name; }
    }

    /// <summary>A pick as he stands with what was chosen for him (the host's FighterKitView, in the menu's own types).</summary>
    public sealed class KitLook
    {
        public bool CanRide, Bolted, Mounted;
        public string Breed, Barding, Style, Second;
        public KitArmour Worn;
        public readonly System.Collections.Generic.List<KitArmour> Armours = new System.Collections.Generic.List<KitArmour>();
        public readonly System.Collections.Generic.List<KitArm> Styles = new System.Collections.Generic.List<KitArm>();
        public readonly System.Collections.Generic.List<KitArm> Seconds = new System.Collections.Generic.List<KitArm>();
    }
}
