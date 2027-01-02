// The engine's Fighter, Weapon and Punch as physics/polegrip.js reads and writes them (Physics/PoleGrip.cs's seams IPoleFighter and IPoleWeapon,
// Physics/Hilt.cs's IStroke; C7.1, built by A8b-1 after REVIEW-5 4.2): explicit members over the census fields, so the port writes the man's own
// weapon, allocates nothing, and a stroke is the Punch itself (polegrip.js:86 compares `weapon.gripStroke === stroke` by reference).
//
// A Weapon carries its JS key log (JsKeyLog.cs), and polegrip.js adds keys to it and sets them to undefined: `weapon.gripBase = weapon.spec` and
// `weapon.grip = { ... }` (:35-36), `weapon.gripStroke = stroke` (:87), `weapon.offSide = ...` (:95, :135), `weapon.gripSpec = weapon.spec` (:126)
// and the four `= undefined` of a headed weapon back at its own grip (:119-122). Each setter here is that statement: the field, and the key
// logged as set or as holding undefined (the port's null is the source's undefined in every one of them).
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class Fighter : IPoleFighter
    {
        double IPoleFighter.Yaw => Yaw;
    }

    /// <summary>A stroke as hilt.js and polegrip.js read it (physics.js strokeOf's punch): its own `t` and `spec`.</summary>
    public sealed partial class Punch : IStroke
    {
        double IStroke.T => T;
        MoveSpec IStroke.Spec => Spec;
        /// <summary>(This port's) A blow checked as it meets, a teacher's: the share of its weight, the weapon's own and his behind it, that he lets through. Null: all of it.</summary>
        [Js("pulled", Optional = true)] public double? Pulled;
    }

    public sealed partial class Weapon : IPoleWeapon
    {
        WeaponSpec IPoleWeapon.Spec { get => Spec; set => Spec = value; }

        WeaponSpec IPoleWeapon.GripBase
        {
            get => GripBase;
            set { GripBase = value; Logged("gripBase", value == null); }
        }

        WeaponSpec IPoleWeapon.GripSpec
        {
            get => GripSpec;
            set { GripSpec = value; Logged("gripSpec", value == null); }
        }

        Grip IPoleWeapon.Grip
        {
            get => Grip;
            set { Grip = value; Logged("grip", value == null); }
        }

        double[] IPoleWeapon.Dir { get => Dir; set => Dir = value; }

        double? IPoleWeapon.OffSide
        {
            get => OffSide;
            set { OffSide = value; Logged("offSide", !value.HasValue); }
        }

        double? IPoleWeapon.BraceLead => BraceLead;

        double? IPoleWeapon.ChokeLead => ChokeLead;

        /// <summary>
        /// `weapon.gripStroke`: the stroke strokeOf gave (Arms.StrokeOf: a Punch, the second blade's `punch.with` too since B10b). Anything else given is thrown.
        /// </summary>
        IStroke IPoleWeapon.GripStroke
        {
            get => GripStroke;
            set
            {
                if (value != null && !(value is Punch)) throw new NotPortedException("physics/polegrip.js:87 weapon.gripStroke: a stroke that is not a Punch (census: punch.with is a With)");
                GripStroke = (Punch)value;
                Logged("gripStroke", value == null);
            }
        }

        // `weapon.key = value` (the key joins Object.keys where new) or `weapon.key = undefined`: a no-op on a weapon with no log.
        private void Logged(string key, bool undefinedValue)
        {
            if (undefinedValue) this.JsSetUndefined(key);
            else this.JsSet(key);
        }
    }
}
