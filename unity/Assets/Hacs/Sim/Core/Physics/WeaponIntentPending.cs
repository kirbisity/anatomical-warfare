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
        /// <summary>
        /// physics.js:3881 stoopShift(fighter, fighter.lowStrike.stoop): C7.3b's port is IntentFns.StoopShift(fighter, depth), and the depth is
        /// `lowStrike.stoop` of an untyped JsValue (the census never typed fighter.lowStrike: needs/a8a.md), so a low strike held still throws
        /// here, at the read the port cannot make, as IntentFns.LowStrikeOf does.
        /// </summary>
        internal static double[] StoopShift(Fighter fighter, JsValue lowStrike) => throw new NotPortedException("physics.js:3881 stoopShift (C7.3b): fighter.lowStrike is an untyped JsValue in the census, its stoop unreadable");

        // (2) (bladeFor and strokeOf are TA7's Arms.BladeFor and Arms.StrokeOf, offHandSide is PoleGrip.OffHandSide over the Weapon as IPoleWeapon:
        // called at their sites since A8b-1; the adapters and the verbatim copy of offHandSide are gone.)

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
