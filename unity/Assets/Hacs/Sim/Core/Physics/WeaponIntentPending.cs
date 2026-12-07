// Slice A2 (C7.1d: the weapon's intent, the hands and the rider's reach): what its code calls that is not its own, in one place, so
// integration is one file's work. The lead swaps each for the real call when its slice lands (the list: the slice's report).
// (1) Placeholders: a call into another slice's lines throws NotPortedException naming the source site and the slice that owns it; never
//     skipped, never a made-up value.
// (2) Adapters to merged code: C7.2's verbatim copies of bladeFor and strokeOf (SolverPending), as C7.3b's Intent.Pending.cs reads them,
//     and a verbatim copy of PoleGrip's offHandSide; I1 replaces each with its owner's.
// (3) Census stand-ins (D19): a key or kind the census never saw, a CensusGap throw at the site (needs/a2.md).
// A8b-0 swapped TA7's fitToHands, dropShield and aimPoint (Arms) and C7.3b's inFight and hostile (IntentFns) in at their call sites, and
// took out the copies of Arms' gripSpec, madeSpec and offGuardTargets (internal there now).
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    internal static class A2Pending
    {
        // ---- (1) placeholders ---------------------------------------------------------------------------------------------------------------

        // physics.js (C7.3b part 2)
        /// <summary>physics.js:3881 stoopShift(fighter, fighter.lowStrike.stoop) (C7.3b part 2): `lowStrike` the fighter's (a JsValue; the stoop is read off it).</summary>
        internal static double[] StoopShift(Fighter fighter, JsValue lowStrike) => throw new NotPortedException("physics.js:3881 stoopShift (C7.3b)");

        // ---- (2) adapters to merged code -------------------------------------------------------------------------------------------------------

        /// <summary>physics.js:452 bladeFor(fighter, spec) (TA7's): C7.2's verbatim copy, SolverPending.BladeFor, until I1.</summary>
        internal static Weapon BladeFor(Fighter fighter, MoveSpec spec) => SolverPending.BladeFor(fighter, spec);

        /// <summary>physics.js:462 strokeOf(fighter, weapon) (TA7's): C7.2's verbatim copy, SolverPending.StrokeOf (a second stroke `punch.with` throws: census).</summary>
        internal static Punch StrokeOf(Fighter fighter, Weapon weapon) => SolverPending.StrokeOf(fighter, weapon);

        /// <summary>physics/polegrip.js:141 offHandSide(weapon): PoleGrip.OffHandSide's verbatim copy (it takes an IPoleWeapon, a C7.1 seam Weapon
        /// does not implement yet). It stays until Weapon is an IPoleWeapon (A8b-0 left it: no swap without that seam).</summary>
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
