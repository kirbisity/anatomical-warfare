// src/physics/effort.js (slice C3b): what a stroke or a shot costs a man in stamina by the weapon in his hands (WORLD.weapons.effort,
// WORLD.heat). No module state in the source. Reads weapons.js's WEAPONS (t.Weapons.Weapons) and bowCast (C6b.1), WORLD through t.Config.
// A spec's key that is undefined reads as NaN in the source's arithmetic (`N`), as Weapons.cs reads it.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Effort
    {
        private static double N(double? x) => x ?? double.NaN;

        /// <summary>weaponInertia(spec, reach): a weapon's moment of inertia about the shoulder (kg m²), held at arm's length `reach`.</summary>
        public static double WeaponInertia(WeaponSpec spec, double reach)
        {
            double length = N(spec.Length) + (spec.Handle ?? 0);
            return N(spec.Mass) * JsMath.Pow(reach + N(spec.Balance), 2) + (N(spec.Mass) * length * length) / 12;
        }

        /// <summary>
        /// strokeHeft(spec, reach, move): a stroke's heft against the move's reference weapon (`move.refWeapon`, else WORLD.weapons.effort.ref):
        /// a thrust's mass, a swing's inertia about the shoulder. <paramref name="move"/> null is undefined (a swing against the katana).
        /// physics.js:3202 passes a fresh `{ mode }`: a MoveSpec with only Mode set. An unknown reference key throws (a TypeError in the source).
        /// </summary>
        public static double StrokeHeft(Tables t, WeaponSpec spec, double reach, MoveSpec move)
        {
            WeaponSpec reference = t.Weapons.Weapons[move?.RefWeapon ?? t.Config.World.Weapons.Effort.Ref];
            if (reference == null) throw new System.InvalidOperationException("strokeHeft: no weapon " + (move?.RefWeapon ?? t.Config.World.Weapons.Effort.Ref));
            return move?.Mode == "thrust" ? N(spec.Mass) / N(reference.Mass) : WeaponInertia(spec, reach) / WeaponInertia(reference, reach);
        }

        /// <summary>swingEffort(spec, reach, move): the stroke's cost as a multiple of its move's own, by the weapon (1 for the reference).</summary>
        public static double SwingEffort(Tables t, WeaponSpec spec, double reach, MoveSpec move)
        {
            CfgWorldWeaponsEffort rule = t.Config.World.Weapons.Effort;
            double ratio = StrokeHeft(t, spec, reach, move);
            return 1 - rule.Share + rule.Share * Js.Min(rule.Cap, ratio);
        }

        /// <summary>bowShotCost(spec, drawEnergy = 1): what one shot of a bow costs his bar. <paramref name="drawEnergy"/> null is undefined (its default).</summary>
        public static double BowShotCost(Tables t, WeaponSpec spec, double? drawEnergy = null)
        {
            double draw = drawEnergy ?? 1;
            return (Weapons.BowCast(t, spec).Stored * draw) / (t.Config.World.Heat.Efficiency * t.Config.World.Heat.StaminaJoules);
        }
    }
}
