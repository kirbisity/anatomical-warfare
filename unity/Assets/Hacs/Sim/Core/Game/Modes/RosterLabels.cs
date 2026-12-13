// The words the roster pages show beside the roster entries (lane U-S1): the labels of the engine's weapons, shields, styles, kits and peoples, and the
// factions' periods, read from the content's own tables so that a screen names no engine type (src/armourroster.js, weaponroster.js, unitroster.js,
// unitrosterview.js: `WEAPONS[key].label`, `SHIELDS[key].label`, `STYLES[key].label`, `OUTFITS[kind].label`, `FACTIONS[key].label`, `POLITIES[key].periods`).
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Modes
{
    public sealed partial class Rosters
    {
        /// <summary>`WEAPONS[key].label`, or the key where the weapon is unknown.</summary>
        public string WeaponLabel(string key) => key != null && T.Weapons.Weapons.ContainsKey(key) ? WeaponOf(key).Label : key;

        /// <summary>`SHIELDS[key].label`, or the key where the shield is unknown.</summary>
        public string ShieldLabel(string key) => key != null && T.Weapons.Shields.ContainsKey(key) ? T.Weapons.Shields[key].Label : key;

        /// <summary>`STYLES[key].label`, or the key where the style is unknown.</summary>
        public string StyleLabel(string key) => Style(key)?.Label ?? key;

        /// <summary>The label of the weapon a style names where it differs from the style's own (roster.js styleNameShown's second part, case-blind), else null.</summary>
        public string StyleWeaponLabel(string key)
        {
            StyleSpec style = Style(key);
            if (style == null || string.IsNullOrEmpty(style.Weapon) || !T.Weapons.Weapons.ContainsKey(style.Weapon)) return null;
            string weapon = WeaponOf(style.Weapon).Label;
            return string.Equals(weapon, style.Label, System.StringComparison.OrdinalIgnoreCase) ? null : weapon;
        }

        /// <summary>`OUTFITS[kind].label`, or null where there is none.</summary>
        public string OutfitLabel(string kind) => kind != null && T.Outfits.Outfits.ContainsKey(kind) ? T.Outfits.Outfits[kind].Label : null;

        /// <summary>outfits.js FACTION_KEYS: the peoples of the weapon and armour rosters, in the filter's order.</summary>
        public IReadOnlyList<string> PeopleKeys => T.Outfits.FactionKeys;

        /// <summary>`FACTIONS[key]?.label ?? key`.</summary>
        public string PeopleLabel(string key) => key != null && T.Outfits.Factions.ContainsKey(key) ? T.Outfits.Factions[key].Label : key;

        /// <summary>outfits.js ARMOUR_TIERS.</summary>
        public IReadOnlyList<string> ArmourTiers => T.Outfits.ArmourTiers;

        /// <summary>factions.js POLITY_KEYS.</summary>
        public IReadOnlyList<string> PolityKeys => Factions.PolityKeys;

        /// <summary>`POLITIES[key]?.label ?? key`.</summary>
        public string PolityLabel(string key)
        {
            DataNode polity = Factions.Polity(key);
            return polity != null && polity.Has("label") ? polity["label"].Text() : key;
        }

        /// <summary>The period's name and its years (null where there are none), of `POLITIES[faction].periods.find(key)`; null where the faction has no such period.</summary>
        public string[] PeriodWords(string faction, string period)
        {
            DataNode polity = Factions.Polity(faction);
            if (polity == null || period == null) return null;
            DataNode periods = polity["periods"];
            for (int p = 0; p < periods.Count; p++)
            {
                if (periods[p]["key"].Text() != period) continue;
                return new[] { periods[p]["label"].Text(), periods[p].Has("years") ? periods[p]["years"].Text() : null };
            }
            return null;
        }
    }
}
