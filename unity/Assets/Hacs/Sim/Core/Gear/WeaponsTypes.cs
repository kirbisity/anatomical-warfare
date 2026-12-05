// The values src/weapons.js's functions take and return that are not its tables (slice C6b.1), and the seams through which they read a body
// and an armour's protection (D10: named after the JS fields read). Each result is a class compared by reference (ENGINE-DESIGN 3.1); a fresh
// object where the source makes a fresh one. A member that is `undefined` in the source is null here (as `x ?? d` and `x == null` read it).
using System.Runtime.CompilerServices;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    /// <summary>The body bladeTargets and guardTargets read (weapons.js:3032, :3079, :3114): `heightM` and `lengths.{ankle, shank, thigh, trunk}`.</summary>
    // SEAM (C6b.3): body.js's BodyModel implements this.
    public interface IBladeBody
    {
        double HeightM { get; }
        double Ankle { get; }
        double Shank { get; }
        double Thigh { get; }
        double Trunk { get; }
    }

    /// <summary>What sliceGain reads of the armour a blade met (weapons.js:2976 `protection.cut`): null where it has none (undefined).</summary>
    // SEAM (C6b.2 / C7.4): an outfit's per-region protection implements this.
    public interface ICutProtection
    {
        double? Cut { get; }
    }

    /// <summary>bowCast's result (weapons.js:476, :482): `{ stroke, stored, efficiency, joules, kg, speed }`, a fresh object.</summary>
    public sealed class BowCastResult
    {
        public readonly double Stroke;
        public readonly double Stored;
        public readonly double Efficiency;
        public readonly double Joules;
        public readonly double Kg;
        public readonly double Speed;

        public BowCastResult(double stroke, double stored, double efficiency, double joules, double kg, double speed)
        {
            Stroke = stroke;
            Stored = stored;
            Efficiency = efficiency;
            Joules = joules;
            Kg = kg;
            Speed = speed;
        }
    }

    /// <summary>
    /// A shield as physics.js shieldDisc (:2105) makes it: `{ centre, normal, up, across, radius, spec }` (radius: shieldReach(spec), null where
    /// that is undefined). Read by shieldClosest, behindShield and shieldContact; shieldContact's `away` may be this `Normal` array itself.
    /// </summary>
    public sealed class ShieldDisc
    {
        public double[] Centre;
        public double[] Normal;
        public double[] Up;
        public double[] Across;
        public double? Radius;
        public ShieldSpec Spec;
    }

    /// <summary>shieldContact's result (weapons.js:2115): `{ depth, point, along, from, away }`; `Away` is the disc's own Normal array for a flat shield met on its face.</summary>
    public sealed class ShieldContactResult
    {
        public readonly double Depth;
        public readonly double[] Point;
        public readonly double Along;
        public readonly double[] From;
        public readonly double[] Away;

        public ShieldContactResult(double depth, double[] point, double along, double[] from, double[] away)
        {
            Depth = depth;
            Point = point;
            Along = along;
            From = from;
            Away = away;
        }
    }

    /// <summary>
    /// segmentToDisc's result (weapons.js:2694, :2704): `{ distance, point, along, from }`. When no sample comes nearer than Infinity it is the
    /// first object, `{ distance: Infinity, point: centre, along: 0 }`: `Point` is the caller's centre array and `From` null (the key is absent).
    /// </summary>
    public sealed class DiscNearest
    {
        public readonly double Distance;
        public readonly double[] Point;
        public readonly double Along;
        public readonly double[] From;

        public DiscNearest(double distance, double[] point, double along, double[] from)
        {
            Distance = distance;
            Point = point;
            Along = along;
            From = from;
        }
    }

    /// <summary>
    /// A weapon in hand, as createWeapon (weapons.js:2710-2729) makes it: its fields in the literal's order. INTERIM, to be deleted for E0's
    /// Engine.Weapon (its first 28 fields, the same names) once E1 types Weapon.Spec as the table's WeaponSpec: E0's is the provisional census
    /// Engine.WeaponSpec (shape.json provisionalClashes), which cannot hold the table's own object createWeapon puts there.
    /// </summary>
    public sealed partial class WeaponInHand
    {
        [Js("kind")] public string Kind;
        [Js("spec")] public WeaponSpec Spec;
        [Js("main")] public string Main;
        [Js("off")] public string Off;
        [Js("held")] public bool Held;
        [Js("twoHanded")] public bool TwoHanded;
        [Js("dir")] public double[] Dir;
        [Js("spin")] public double[] Spin;
        [Js("tip")] public double[] Tip;
        [Js("tipPrev")] public JsValue TipPrev = JsValue.Null;
        [Js("tipVelocity")] public double[] TipVelocity;
        [Js("strain")] public double Strain;
        [Js("turnPace")] public double TurnPace;
        [Js("loaded")] public bool Loaded;
        [Js("reloaded")] public double Reloaded;
        [Js("handling")] public Handling Handling;
        [Js("charges", Undefined = true)] public double? Charges;
        [Js("colour", Undefined = true)] public string Colour;
        [Js("edge", Undefined = true)] public JsValue Edge;
        [Js("dulled", Undefined = true)] public JsValue Dulled;
        [Js("spent", Undefined = true)] public bool? Spent;
        [Js("draw", Undefined = true)] public double? Draw;
        [Js("facing", Undefined = true)] public double[] Facing;
        [Js("rope")] public JsValue Rope;
        [Js("wear", Undefined = true)] public Wear Wear;
        [Js("saddled", Undefined = true)] public JsValue Saddled;
        [Js("make")] public string Make;
        [Js("lit")] public bool Lit;
    }

    /// <summary>handShares's result (weapons.js:2734): `{ main, off }`, a fresh object.</summary>
    public sealed class HandSharesResult
    {
        public readonly double Main;
        public readonly double Off;

        public HandSharesResult(double main, double off)
        {
            Main = main;
            Off = off;
        }
    }

    /// <summary>shaftFlexOf's result (weapons.js:2772): `{ reach, wood }`; `Wood` null for a weapon that is all pole, or none that bends.</summary>
    public sealed class ShaftFlexResult
    {
        public readonly double Reach;
        public readonly double? Wood;

        public ShaftFlexResult(double reach, double? wood)
        {
            Reach = reach;
            Wood = wood;
        }
    }

    /// <summary>harmMix's result (weapons.js:2833): `{ blunt, cut, pierce }`, a fresh object its callers go on to change.</summary>
    public sealed class HarmMixResult
    {
        public double Blunt;
        public double Cut;
        public double Pierce;

        public HarmMixResult(double blunt, double cut, double pierce)
        {
            Blunt = blunt;
            Cut = cut;
            Pierce = pierce;
        }
    }

    /// <summary>edgeSlide's result (weapons.js:3004): `{ slide, press, chord, across }`.</summary>
    public sealed class EdgeSlideResult
    {
        public readonly double Slide;
        public readonly double Press;
        public readonly double Chord;
        public readonly double Across;

        public EdgeSlideResult(double slide, double press, double chord, double across)
        {
            Slide = slide;
            Press = press;
            Chord = chord;
            Across = across;
        }
    }

    /// <summary>The hand and blade targets of guardTargets and bladeTargets (weapons.js:3033, :3080): `{ hand, dir }`, a fresh object.</summary>
    public sealed class HandDir
    {
        public double[] Hand;
        public double[] Dir;

        public HandDir(double[] hand, double[] dir)
        {
            Hand = hand;
            Dir = dir;
        }
    }

    /// <summary>
    /// weapons.js's per-process objects, held per world on world.Memo.Weapons (D7, D15): its two memos (ENGINE-DESIGN 1.4: transparent, not
    /// dumped) `bendReaches` (:2754, shaftFlexOf by spec) and `LEVEL_CUTS` (:3045, levelCut by move), keyed by the object as the WeakMaps;
    /// and NO_BUILD (:1746), the one object buildOf hands out for a weapon that does not wear (a mutable Build, so not a static).
    /// LevelCuts is weak (physics.js:1799 closeCut makes a fresh move each substep; a strong map would keep them all) and never iterated;
    /// BendReaches holds specs, which are table objects or memoised made and grip specs (bounded), and is a plain map.
    /// </summary>
    public sealed class WeaponsMemo
    {
        public readonly OrderedMap<WeaponSpec, ShaftFlexResult> BendReaches = new OrderedMap<WeaponSpec, ShaftFlexResult>();
        public readonly ConditionalWeakTable<MoveSpec, object> LevelCuts = new ConditionalWeakTable<MoveSpec, object>();

        /// <summary>weapons.js:1746 NO_BUILD: `{ edge: null, blade: null, shaft: null, shaftRadius: 0, langets: 0, section: null }`.</summary>
        public readonly Build NoBuild = new Build { Edge = null, Blade = null, Shaft = null, ShaftRadius = 0, Langets = 0, Section = JsValue.Null };
    }
}
