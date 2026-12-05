// src/loadout.js's functions (slice C6b.1), in the source's order; its tables are LoadoutTables (C6a, t.Loadout). A man's weapons by slot:
// the first his style's, the second at his belt, the third at his saddle. STYLES is moves.js's (Moves, slice C2), which Tables does not hold
// yet: each function that reads it takes the Moves of the run beside the Tables. The module's derived CARRIED (:25) is read through CARRY at
// each call (the same lookup: the last kind listed wins, as Object.fromEntries keeps the last); its private DRAWN_STYLE (:34) is spelled out
// here and checked against the source text by the golden (Tools~/golden/weapons-fns.mjs).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Sim
{
    /// <summary>
    /// What loadout.js reads of a man's inputs (body.js normaliseInputs' object): `style`, `outfit?.kind`, `rideWith`, `mounted`, `arms?.second`,
    /// `arms?.third`, `sidearm`. A string the inputs lack (undefined) is null. <see cref="Riding"/> is ridingInputs' `{ ...inputs, style, footStyle }`.
    /// </summary>
    // SEAM (C6b.3): body.js's inputs implement this (Core/Body/BodyInputs.Seams.cs). BodyInputs has no `rideWith` key yet: RideWith reads null
    // (undefined) until the census has it (census need, C6b.3).
    public interface ILoadoutInputs
    {
        string Style { get; }
        string OutfitKind { get; }
        string RideWith { get; }
        /// <summary>`inputs.mounted` read for truth.</summary>
        bool Mounted { get; }
        string ArmsSecond { get; }
        string ArmsThird { get; }
        string Sidearm { get; }

        /// <summary>`{ ...inputs, style, footStyle }`: a new inputs object with these two set, every other key as this one's.</summary>
        ILoadoutInputs Riding(string style, string footStyle);
    }

    /// <summary>resolveArms' result (loadout.js:275): `{ first, second, third }`, weapon kinds or null.</summary>
    public sealed class ArmsBySlot
    {
        public readonly string First;
        public readonly string Second;
        public readonly string Third;

        public ArmsBySlot(string first, string second, string third)
        {
            First = first;
            Second = second;
            Third = third;
        }
    }

    public static class Loadout
    {
        /// <summary>loadout.js:34 DRAWN_STYLE[kind], or null (undefined).</summary>
        public static string DrawnStyleOf(string kind)
        {
            switch (kind)
            {
                case "flangedMace": return "mace";
                case "armingSword": return "templar";
                case "sayf": return "saladin";
                case "gladius": return "gladius";
                case "macuahuitl": return "macuahuitl";
                default: return null;
            }
        }

        /// <summary>The keys of DRAWN_STYLE in the source's order (a new array; the golden checks it).</summary>
        public static string[] DrawnStyleKeys() => new[] { "flangedMace", "armingSword", "sayf", "gladius", "macuahuitl" };

        private static bool Truthy(string x) => !string.IsNullOrEmpty(x);

        /// <summary>`map[key]` for a key that may be undefined: TableMap's lookup takes no null.</summary>
        private static V At<V>(TableMap<V> map, string key) => key == null ? default : map[key];

        private static StyleSpec StyleOf(Moves moves, string key)
        {
            if (key == null) return null;
            return moves.Styles.TryGetValue(key, out StyleSpec style) ? style : null;
        }

        private static WeaponSpec WeaponOf(Tables t, string kind) => At(t.Weapons.Weapons, kind);

        /// <summary>carriedAs(kind) (loadout.js:28): 'sword', 'dagger' or 'hung', or null for one not carried at the belt.</summary>
        public static string CarriedAs(Tables t, string kind)
        {
            if (kind == null) return null;
            TableMap<string[]> carry = t.Loadout.Carry;
            string how = null;
            for (int i = 0; i < carry.Count; i++)
            {
                string[] kinds = carry.ValueAt(i);
                for (int k = 0; k < kinds.Length; k++) if (kinds[k] == kind) how = carry.KeyAt(i);
            }
            return how;
        }

        /// <summary>drawnStyle(kind) (loadout.js:37): the style a carried weapon is fought in once drawn, or null.</summary>
        public static string DrawnStyle(Moves moves, string kind)
        {
            if (!Truthy(kind)) return null;
            if (StyleOf(moves, kind)?.Weapon == kind) return kind;
            string drawn = DrawnStyleOf(kind);
            if (drawn != null) return drawn;
            // Object.keys(STYLES).find(...): STYLES is a table (immutable), so its entries in order are its keys' snapshot.
            foreach (KeyValuePair<string, StyleSpec> style in moves.Styles) if (style.Value.Weapon == kind && !Truthy(style.Value.Shield)) return style.Key; // js-for-of
            foreach (KeyValuePair<string, StyleSpec> style in moves.Styles) if (style.Value.Weapon == kind) return style.Key; // js-for-of
            return null;
        }

        /// <summary>
        /// ridingInputs(inputs) (loadout.js:204): a man as he rides, his kit's saddle weapon in place of a short one (a new inputs object), or
        /// the inputs themselves (the same object).
        /// </summary>
        public static ILoadoutInputs RidingInputs(Tables t, Moves moves, ILoadoutInputs inputs)
        {
            string riding = inputs?.RideWith == "own" ? null : At(t.Loadout.KitRide, inputs?.OutfitKind);
            StyleSpec style = StyleOf(moves, inputs?.Style);
            WeaponSpec weapon = WeaponOf(t, style?.Weapon);
            if (!Truthy(riding) || StyleOf(moves, riding) == null || weapon == null || weapon.Ranged == true || style.Ranged != null || inputs.Style == riding) return inputs;
            // Short: what is held within arm's reach (a sword, a mace, a hammer, a club), not a polearm.
            if ((weapon.Length ?? double.NaN) + (weapon.Handle ?? double.NaN) > 1.6) return inputs;
            return inputs.Riding(riding, inputs.Style);
        }

        /// <summary>firstOptions(inputs) (loadout.js:215): the styles his kit may fight with (a new array).</summary>
        public static string[] FirstOptions(Tables t, Moves moves, ILoadoutInputs inputs)
        {
            string[] kit = At(t.Loadout.KitFirst, inputs?.OutfitKind);
            var options = new List<string>();
            for (int i = 0; kit != null && i < kit.Length; i++) if (StyleOf(moves, kit[i]) != null) options.Add(kit[i]);
            return options.ToArray();
        }

        /// <summary>firstWeapon(inputs) (loadout.js:220): his style's weapon kind, or null.</summary>
        public static string FirstWeapon(Moves moves, ILoadoutInputs inputs) => StyleOf(moves, inputs?.Style)?.Weapon;

        /// <summary>secondOptions(inputs) (loadout.js:225): the second weapons his kit lets him carry, his first never among them (a new array).</summary>
        public static string[] SecondOptions(Tables t, Moves moves, ILoadoutInputs inputs)
        {
            KitArms arms = At(t.Loadout.KitArms, inputs?.OutfitKind);
            if (arms == null) return Array.Empty<string>();
            string first = FirstWeapon(moves, inputs);
            return Others(t, arms.Second, first);
        }

        /// <summary>`list.filter((kind) => kind !== first && WEAPONS[kind])`.</summary>
        private static string[] Others(Tables t, string[] list, string first)
        {
            var options = new List<string>();
            for (int i = 0; i < list.Length; i++) if (list[i] != first && WeaponOf(t, list[i]) != null) options.Add(list[i]);
            return options.ToArray();
        }

        /// <summary>thirdOptions(inputs) (loadout.js:233): the saddle weapons his kit lets a rider carry; none on foot (a new array).</summary>
        public static string[] ThirdOptions(Tables t, Moves moves, ILoadoutInputs inputs)
        {
            KitArms arms = At(t.Loadout.KitArms, inputs?.OutfitKind);
            if (arms?.Third == null || !(inputs?.Mounted ?? false)) return Array.Empty<string>();
            string first = FirstWeapon(moves, inputs);
            return Others(t, arms.Third, first);
        }

        /// <summary>secondFor(inputs) (loadout.js:241): the kit's sword if he does not fight with it, else its short blade; or null.</summary>
        public static string SecondFor(Tables t, Moves moves, ILoadoutInputs inputs)
        {
            string[] options = SecondOptions(t, moves, inputs);
            if (options.Length == 0) return null;
            KitArms arms = At(t.Loadout.KitArms, inputs.OutfitKind);
            string first = FirstWeapon(moves, inputs);
            // `first === arms.sword`: firstWeapon gives null, never undefined, so an absent `sword` never equals it.
            bool fightsWithSword = (first == arms.Sword && !(first == null && arms.IsUndefined("sword"))) || CarriedAs(t, first) == "sword";
            string wanted = fightsWithSword ? arms.Short : arms.Sword;
            return Array.IndexOf(options, wanted) >= 0 ? wanted : options[0];
        }

        /// <summary>thirdFor(inputs) (loadout.js:251), `second` at its default: resolveArms(inputs).second.</summary>
        public static string ThirdFor(Tables t, Moves moves, ILoadoutInputs inputs) => ThirdFor(t, moves, inputs, ResolveArms(t, moves, inputs).Second);

        /// <summary>thirdFor(inputs, second) (loadout.js:251): the kit's first saddle weapon that is not his second, or null.</summary>
        public static string ThirdFor(Tables t, Moves moves, ILoadoutInputs inputs, string second)
        {
            string[] options = ThirdOptions(t, moves, inputs);
            for (int i = 0; i < options.Length; i++) if (options[i] != second) return options[i];
            return null;
        }

        /// <summary>resolveArms(inputs) (loadout.js:260): his weapons by slot.</summary>
        public static ArmsBySlot ResolveArms(Tables t, Moves moves, ILoadoutInputs inputs)
        {
            string first = FirstWeapon(moves, inputs);
            string ownSecond = inputs?.ArmsSecond;
            string ownThird = inputs?.ArmsThird;
            string[] options = SecondOptions(t, moves, inputs);
            string legacy = Truthy(inputs?.Sidearm) ? StyleOf(moves, inputs.Sidearm)?.Weapon ?? inputs.Sidearm : null;
            string second;
            if (ownSecond == "none") second = null;
            else if (Truthy(ownSecond) && Array.IndexOf(options, ownSecond) >= 0) second = ownSecond;
            else if (Truthy(legacy) && (Array.IndexOf(options, legacy) >= 0 || At(t.Loadout.KitArms, inputs?.OutfitKind) == null)) second = legacy;
            else second = SecondFor(t, moves, inputs);
            string[] saddle = ThirdOptions(t, moves, inputs);
            string third = null;
            if (ownThird == "none") third = null;
            else if (Truthy(ownThird) && Array.IndexOf(saddle, ownThird) >= 0 && ownThird != second) third = ownThird;
            else for (int i = 0; i < saddle.Length; i++) if (saddle[i] != second) { third = saddle[i]; break; }
            return new ArmsBySlot(first, second, third);
        }
    }
}
