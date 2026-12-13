// src/weaponroster.js (lane E-MODES): every weapon the builders offer (the styles' weapons and second hands, moves.js CUSTOM_STYLE_KEYS, and
// the kits' belt and saddle weapons, loadout.js KIT_ARMS) and every shield a style carries, each with its figures as weapons.js has them, the
// people and period of the man who carries it, its kind, and its price in silver (PPP, armycost.js weaponCost).
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Modes
{
    /// <summary>A weapon roster entry (weaponroster.js weaponRoster's).</summary>
    public sealed class WeaponEntry
    {
        /// <summary>A weapon key, or 'shield/key'.</summary>
        public string Id, Key;
        public bool Shield;
        public string Name;
        /// <summary>stylenotes.js STYLE_NOTES' note of the carrier's style: not in the content pack yet, null (needs/e-modes.md).</summary>
        public object Blurb;
        /// <summary>The builder styles that fight with it.</summary>
        public List<string> Styles;
        /// <summary>WEAPON_ROSTER_KINDS.</summary>
        public string Kind;
        public string Faction, Era, Hands;
        /// <summary>m overall (a shield's across, or its height); m ahead of the hand (null for a shield).</summary>
        public double Kg, Length;
        public double? Reach;
        public WeaponHarm Harm;
        public bool Ranged;
        public double? Rounds, Reload;
        /// <summary>Silver oz, PPP.</summary>
        public double Price;
        /// <summary>The man it is priced on.</summary>
        public BodyInputs PricedOn;
    }

    public sealed partial class Rosters
    {
        /// <summary>weaponroster.js:19 WEAPON_ROSTER_KINDS: the roster's kinds of weapon, in its filter's order.</summary>
        public static string[] WeaponRosterKinds => new string[] { "sword", "polearm", "blunt", "bow", "firearm", "shield" };

        /// <summary>weaponroster.js:22 POLE_LENGTH: a weapon this long overall (m) with no sword's guard is fought from a shaft.</summary>
        public const double PoleLength = 1.8;

        private List<WeaponEntry> _weapons;

        private WeaponSpec WeaponOf(string key) => JsObj.At(T.Weapons.Weapons, key);

        /// <summary>weaponroster.js:28 weaponRosterKind(key): a weapon's kind, read from its own data (a long guardless edged weapon among the polearms).</summary>
        public string WeaponRosterKind(string key)
        {
            WeaponSpec weapon = WeaponOf(key);
            // (A thrown spear or dart, the pilum and the atlatl's, is a spear.)
            if (weapon.Ranged == true && weapon.Shot?.Thrown != true && weapon.Shot?.Dart != true) return weapon.Bow == true || weapon.Shot?.Bolt == true ? "bow" : "firearm";
            if (weapon.Ranged == true) return "polearm";
            if (weapon.Art == "artSpear" || weapon.Art == "artWheel") return "polearm";
            bool blunt = (weapon.Harm?.Swing?.Blunt ?? 0) > (weapon.Harm?.Swing?.Cut ?? 0);
            if (!blunt && weapon.CrossGuard == null && (weapon.Length ?? double.NaN) + (weapon.Handle ?? 0) > PoleLength) return "polearm";
            return blunt ? "blunt" : "sword";
        }

        /// <summary>weaponroster.js:40 offeredWeapons(): the weapon keys the builders offer, in weapons.js order.</summary>
        public List<string> OfferedWeapons()
        {
            var offered = new OrderedSet<string>();
            List<string> styles = T.Moves.CustomStyleKeys;
            for (int i = 0; i < styles.Count; i++)
            {
                StyleSpec style = Style(styles[i]);
                if (!string.IsNullOrEmpty(style.Weapon)) offered.Add(style.Weapon);
                if (!string.IsNullOrEmpty(style.OffWeapon)) offered.Add(style.OffWeapon);
            }
            TableMap<KitArms> kits = T.Loadout.KitArms;
            for (int k = 0; k < kits.Count; k++)
            {
                KitArms arms = kits.ValueAt(k);
                for (int i = 0; i < arms.Second.Length; i++) offered.Add(arms.Second[i]);
                for (int i = 0; arms.Third != null && i < arms.Third.Length; i++) offered.Add(arms.Third[i]);
            }
            var keys = new List<string>();
            string[] all = T.Weapons.WeaponKeys;
            for (int i = 0; i < all.Length; i++) if (offered.Contains(all[i])) keys.Add(all[i]);
            return keys;
        }

        /// <summary>weaponroster.js:48 offeredShields(): the shields the builders' styles carry, in weapons.js order.</summary>
        public List<string> OfferedShields()
        {
            var keys = new List<string>();
            List<string> styles = T.Moves.CustomStyleKeys;
            TableMap<ShieldSpec> shields = T.Weapons.Shields;
            for (int s = 0; s < shields.Count; s++)
            {
                string key = shields.KeyAt(s);
                for (int i = 0; i < styles.Count; i++) if (Style(styles[i]).Shield == key) { keys.Add(key); break; }
            }
            return keys;
        }

        /// <summary>`{ ...inputs, mounted: true }`'s resolveArms: whether he carries `key` at his belt or saddle (weaponroster.js:76 `carries`).</summary>
        private bool Carries(BodyInputs inputs, string key)
        {
            ArmsBySlot arms = Loadout.ResolveArms(T, T.Moves, BodyInputs.JsWith(inputs, ("mounted", true)));
            return arms.Second == key || arms.Third == key;
        }

        /// <summary>
        /// weaponroster.js:54 weaponCarrier(styles, carries): the first roster fighter (in his kit) who fights with it, else the first who carries it,
        /// else the first builder character fighting with it, else the builder's default man with it in a kit that carries it.
        /// </summary>
        private BodyInputs WeaponCarrier(List<string> styles, System.Func<BodyInputs, bool> carries)
        {
            IReadOnlyList<RosterCard> cards = Roster.Cards;
            for (int i = 0; i < cards.Count; i++) if (styles.Contains(cards[i].Inputs.Style)) return cards[i].Inputs;
            for (int i = 0; i < cards.Count; i++) if (carries(cards[i].Inputs)) return cards[i].Inputs;
            TableMap<BodyInputs> presets = T.Body.Presets;
            for (int i = 0; i < presets.Count; i++) if (styles.Contains(presets.ValueAt(i).Style)) return presets.ValueAt(i);
            BodyInputs contender = presets["contender"];
            string kit = null;
            TableMap<KitArms> kits = T.Loadout.KitArms;
            for (int k = 0; k < kits.Count && kit == null; k++)
                if (carries(BodyInputs.JsWith(contender, ("outfit", OutfitLiteral(kits.KeyAt(k), 0)), ("mounted", true)))) kit = kits.KeyAt(k);
            BodyInputs made = BodyInputs.JsWith(BodyInputsClone.Of(contender), ("style", styles.Count > 0 ? styles[0] : contender.Style));
            return kit != null ? BodyInputs.JsWith(made, ("outfit", OutfitLiteral(kit, 0))) : made;
        }

        /// <summary>weaponroster.js:12 styles fighting with a weapon (in the main or the other hand) among CUSTOM_STYLE_KEYS.</summary>
        private List<string> StylesWith(System.Func<StyleSpec, bool> holds)
        {
            var styles = new List<string>();
            List<string> keys = T.Moves.CustomStyleKeys;
            for (int i = 0; i < keys.Count; i++) if (holds(Style(keys[i]))) styles.Add(keys[i]);
            return styles;
        }

        private WeaponEntry WeaponEntryOf(string key)
        {
            WeaponSpec weapon = WeaponOf(key);
            List<string> styles = StylesWith(style => style.Weapon == key || style.OffWeapon == key);
            BodyInputs carrier = WeaponCarrier(styles, inputs => Carries(inputs, key));
            WeaponShot shot = weapon.Shot;
            return new WeaponEntry
            {
                Id = key, Key = key, Shield = false, Name = weapon.Label, Blurb = null, Styles = styles, Kind = WeaponRosterKind(key),
                Faction = Outfits.FactionOf(T, Memo, carrier), Era = Cost.EraOf(Memo, carrier), Hands = weapon.Hands, Kg = weapon.Mass ?? double.NaN,
                Length = (weapon.Length ?? double.NaN) + (weapon.Handle ?? 0), Reach = weapon.Length, Harm = weapon.Harm, Ranged = weapon.Ranged == true,
                Rounds = shot != null && shot.Rounds.HasValue && !double.IsNaN(shot.Rounds.Value) && !double.IsInfinity(shot.Rounds.Value) ? shot.Rounds : null,
                Reload = shot != null ? shot.ReloadSeconds : (double?)null,
                Price = Cost.WeaponCost(Memo, key, carrier), PricedOn = carrier,
            };
        }

        private WeaponEntry ShieldEntryOf(string key)
        {
            ShieldSpec shield = T.Weapons.Shields[key];
            List<string> styles = StylesWith(style => style.Shield == key);
            BodyInputs carrier = WeaponCarrier(styles, inputs => false);
            return new WeaponEntry
            {
                Id = "shield/" + key, Key = key, Shield = true, Name = shield.Label, Blurb = null, Styles = styles, Kind = "shield",
                Faction = Outfits.FactionOf(T, Memo, carrier), Era = Cost.EraOf(Memo, carrier), Hands = "one", Kg = shield.Mass,
                Length = Js.Or(shield.Radius, 0) != 0 ? shield.Radius.Value * 2 : shield.Height ?? double.NaN, Reach = null, Harm = null, Ranged = false,
                Rounds = null, Reload = null, Price = Cost.WeaponCost(Memo, "shield", carrier), PricedOn = carrier,
            };
        }

        /// <summary>weaponroster.js:97 weaponRoster(): every weapon in the roster, then every shield.</summary>
        public IReadOnlyList<WeaponEntry> Weapons()
        {
            if (_weapons != null) return _weapons;
            var entries = new List<WeaponEntry>();
            List<string> weapons = OfferedWeapons();
            for (int i = 0; i < weapons.Count; i++) entries.Add(WeaponEntryOf(weapons[i]));
            List<string> shields = OfferedShields();
            for (int i = 0; i < shields.Count; i++) entries.Add(ShieldEntryOf(shields[i]));
            _weapons = entries;
            return _weapons;
        }
    }
}
