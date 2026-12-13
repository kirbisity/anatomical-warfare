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
}
