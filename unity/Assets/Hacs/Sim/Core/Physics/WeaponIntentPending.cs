// Slice A2 (C7.1d: the weapon's intent, the hands and the rider's reach): what its code calls that is not its own, in one place, so
// integration is one file's work. The lead swaps each for the real call when its slice lands (the list: the slice's report).
// (1) Placeholders: a call into another slice's lines throws NotPortedException naming the source site and the slice that owns it; never
//     skipped, never a made-up value.
// (2) Adapters to merged code: C7.2's verbatim copies of bladeFor and strokeOf (SolverPending), as C7.3b's Intent.Pending.cs reads them,
//     RootsFeetPlaceholders' copy of hostile, and verbatim copies of Arms' private gripSpec, madeSpec and offGuardTargets; I1 replaces
//     each with its owner's.
// (3) Census stand-ins (D19): a key or kind the census never saw, a CensusGap throw at the site (needs/a2.md).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    internal static class A2Pending
    {
        // ---- (1) placeholders ---------------------------------------------------------------------------------------------------------------

        // physics.js (C7.1 part 3, TA7)
        /// <summary>physics.js:618 fitToHands(world, fighter) (TA7).</summary>
        internal static void FitToHands(World world, Fighter fighter) => throw new NotPortedException("physics.js:618 fitToHands (C7.1, TA7)");

        /// <summary>physics.js:760 dropShield(world, fighter, reason, push = [0, 0, 0]) (TA7).</summary>
        internal static void DropShield(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:760 dropShield (C7.1, TA7)");

        /// <summary>physics.js:2856 aimPoint(target, zone, spec = null) (TA7).</summary>
        internal static double[] AimPoint(Fighter target, string zone) => throw new NotPortedException("physics.js:2856 aimPoint (C7.1, TA7)");

        // physics.js (C7.3b part 2)
        /// <summary>physics.js:3982 inFight(fighter) (C7.3b part 2).</summary>
        internal static bool InFight(Fighter fighter) => throw new NotPortedException("physics.js:3982 inFight (C7.3b)");

        /// <summary>physics.js:3881 stoopShift(fighter, fighter.lowStrike.stoop) (C7.3b part 2): `lowStrike` the fighter's (a JsValue; the stoop is read off it).</summary>
        internal static double[] StoopShift(Fighter fighter, JsValue lowStrike) => throw new NotPortedException("physics.js:3881 stoopShift (C7.3b)");

        // ---- (2) adapters to merged code -------------------------------------------------------------------------------------------------------

        /// <summary>physics.js:452 bladeFor(fighter, spec) (TA7's): C7.2's verbatim copy, SolverPending.BladeFor, until I1.</summary>
        internal static Weapon BladeFor(Fighter fighter, MoveSpec spec) => SolverPending.BladeFor(fighter, spec);

        /// <summary>physics.js:462 strokeOf(fighter, weapon) (TA7's): C7.2's verbatim copy, SolverPending.StrokeOf (a second stroke `punch.with` throws: census).</summary>
        internal static Punch StrokeOf(Fighter fighter, Weapon weapon) => SolverPending.StrokeOf(fighter, weapon);

        /// <summary>physics.js:3991 hostile(first, second) (C7.3b part 2's): RootsFeetPlaceholders' verbatim copy, until I1.</summary>
        internal static bool Hostile(Fighter first, Fighter second) => RootsFeetPlaceholders.Hostile(first, second);

        /// <summary>gripSpec(kind, grip, make = null) (physics.js:369): Arms.GripSpec's verbatim copy (private there), until I1.</summary>
        internal static WeaponSpec GripSpec(World world, string kind, string grip, string make)
        {
            WeaponSpec spec = MadeSpec(world.Tables, world.Memo, kind, make);
            return !string.IsNullOrEmpty(grip) && grip != spec.Hands ? WeaponSpec.JsWith(spec, ("hands", grip)) : spec;
        }

        /// <summary>madeSpec(kind, make) (physics.js:406): Arms.MadeSpec's verbatim copy (private there), until I1.</summary>
        private static WeaponSpec MadeSpec(Tables t, MemoTables memo, string kind, string make)
        {
            WeaponSpec spec = t.Weapons.Weapons[kind];
            WeaponSpec own = !string.IsNullOrEmpty(make) ? spec.Makes?[make] : null;
            if (own == null) return spec;
            string id = kind + "/" + make;
            if (!memo.MadeSpecs.ContainsKey(id)) memo.MadeSpecs[id] = WeaponSpec.JsSpread(spec, own);
            return memo.MadeSpecs[id];
        }

        /// <summary>offGuardTargets(style, body) (physics.js:438): Arms.OffGuardTargets' verbatim copy (private there), until I1.</summary>
        internal static HandDir OffGuardTargets(StyleSpec style, BodyModel body)
        {
            double[] hand = style.OffGuard != null ? style.OffGuard.Hand : new[] { 0.2, 0.6, 0.1 };
            double[] dir = style.OffGuard != null ? style.OffGuard.Dir : new[] { 0.8, 0.6, 0 };
            return new HandDir(V3.Scale(hand, body.HeightM ?? double.NaN), V3.Normalize(dir));
        }

        /// <summary>physics/polegrip.js:141 offHandSide(weapon): PoleGrip.OffHandSide's verbatim copy (it takes an IPoleWeapon, a C7.1 seam Weapon
        /// does not implement yet), until I1.</summary>
        internal static double OffHandSide(Weapon weapon) => weapon?.GripBase != null && JsTruth.Of(weapon.OffSide) ? weapon.OffSide.Value : 1;

        // ---- (3) census stand-ins (needs/a2.md) --------------------------------------------------------------------------------------------------

        /// <summary>A key or kind the census never saw, at the site that would write or read it.</summary>
        internal static NotPortedException CensusGap(string field, string site) => new NotPortedException(site + ": " + field + " (census: never seen)");

        /// <summary>Whether a logged object's key reads undefined in JS (absent, or holding undefined); false where it holds a value or null.</summary>
        internal static bool Undefined(IJsKeyLogged o, string key)
        {
            JsKeyLog log = o.KeyLog;
            if (log == null) throw new NotPortedException("A2: a key log is needed to tell undefined from null (" + key + ")");
            for (int i = 0; i < log.Count; i++) if (log.KeyAt(i) == key) return log.UndefinedAt(i);
            return true;
        }

        /// <summary>A list of one string (an event's effects).</summary>
        internal static List<string> One(string text) => new List<string> { text };
    }
}
