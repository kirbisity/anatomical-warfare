// Slice C7.2: everything the solver calls that is not its own, in one place, so integration is one file's work.
// (1) Placeholders: a call into another slice's lines throws NotPortedException naming the source site and the slice that owns
//     it; never skipped, never a made-up value. The lead swaps each for the real call when that slice lands.
// (2) Verbatim copies of small pure helpers of slices not in this wave (physics.js Frames :2801-2809, bladeFor :452, strokeOf
//     :462: C7.1), so the solver's phases run; the lead deletes them for C7.1's at integration.
// (3) Typed accessors for fields the census lacked or held as JsValue (filed in needs/c7-2.md; E4a typed them): each reads the field,
//     and throws where a shape is still not the source's (punch.with).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    internal static class SolverPending
    {
        // ---- (2) copies: physics.js Frames (:2799-2809) and Arms (:452-468), C7.1 ----

        /// <summary>physics.js:2801 point(array, index): a fresh [x, y, z] (C7.1's Fighters.Point since I1a round 2).</summary>
        internal static double[] Point(double[] array, int index) => Fighters.Point(array, index);

        /// <summary>physics.js:2805 pointInto(into, array, index).</summary>
        internal static void PointInto(double[] into, double[] array, int index)
        {
            into[0] = array[index * 3];
            into[1] = array[index * 3 + 1];
            into[2] = array[index * 3 + 2];
        }

        /// <summary>physics.js:452 bladeFor(fighter, spec): the off hand's blade for a blade move of that hand, else the weapon.</summary>
        internal static Weapon BladeFor(Fighter fighter, MoveSpec spec)
        {
            Weapon off = fighter.OffWeapon;
            return off != null && off.Held && spec?.Path == "blade" && FirstLetterIs(spec.Limb, off.Main) ? off : fighter.Weapon;
        }

        // `spec.limb[0] === off.main`: the limb's first letter (undefined for an empty string) against the hand's side.
        private static bool FirstLetterIs(string limb, string side) => limb.Length > 0 && side != null && side.Length == 1 && limb[0] == side[0];

        /// <summary>
        /// physics.js:462 strokeOf(fighter, weapon): the strike in flight if it is that blade's, or the second blade's half of a
        /// two-bladed move (`punch.with`, which the census never saw: read through PunchWith), else null.
        /// </summary>
        internal static Punch StrokeOf(Fighter fighter, Weapon weapon)
        {
            Punch punch = fighter.Punch;
            if (punch == null || punch.Spec.Path != "blade" || weapon == null || !weapon.Held) return null;
            if (BladeFor(fighter, punch.Spec) == weapon) return punch;
            Punch second = PunchWith(punch);
            return second != null && BladeFor(fighter, second.Spec) == weapon ? second : null;
        }

        // ---- (3) typed accessors (needs/c7-2.md; E4a typed their fields, but `punch.with`'s kind) ----

        /// <summary>JS truthiness of a value held untyped.</summary>
        internal static bool Truthy(JsValue value)
        {
            switch (value.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: return false;
                case JsKind.Bool: return value.Bool;
                case JsKind.Number: return value.Number != 0 && !double.IsNaN(value.Number);
                case JsKind.String: return value.Text.Length > 0;
                default: return true;
            }
        }

        /// <summary>
        /// `punch.with` (physics.js:3045 a second stroke `{ type, spec, zone, t, ... }`): E4a's census types it as a class of its own (With),
        /// not the Punch strokeOf returns (the source's one kind of stroke). Undefined is no second stroke; one held throws until the two are
        /// one type.
        /// </summary>
        internal static Punch PunchWith(Punch punch)
        {
            if (punch.With == null) return null;
            throw new NotPortedException("census: punch.with is a With, not a Punch (physics.js:466 strokeOf's second stroke: one kind, two classes)");
        }

        /// <summary>`fighter.diveRoll` (physics/diveroll.js:563): truthy while he rolls.</summary>
        internal static bool HasDiveRoll(Fighter fighter) => fighter.DiveRoll != null;

        /// <summary>`fighter.diveRoll.impulse` (diveroll.js:563).</summary>
        internal static double[] DiveRollImpulse(Fighter fighter) => fighter.DiveRoll.Impulse;

        /// <summary>`world.ear` (audio, the browser's only: a world being listened to).</summary>
        internal static bool HasEar(World world) => world.Ear != null;

        /// <summary>`arena.open` (levelmode/stage.js:270): an open arena's box has no walls.</summary>
        internal static bool IsOpen(Arena arena) => arena.Open == true;

        /// <summary>`fighter.jump?.phase === 'air'` (physics.js:4695).</summary>
        internal static bool InJumpFlight(Fighter fighter) => fighter.Jump?.Phase == "air";

        /// <summary>`weapon.turretMark ?? null` (physics.js:1912, set by the robot's aim, :1603).</summary>
        internal static double[] TurretMark(Weapon weapon) => weapon.TurretMark;

        /// <summary>`fighter.jumpLandedAt` (physics.js:4993, a time): null where undefined.</summary>
        internal static double? JumpLandedAt(Fighter fighter) => fighter.JumpLandedAt;

        /// <summary>`fighter.landedAt` (physics.js:7713, a time): null where undefined.</summary>
        internal static double? LandedAt(Fighter fighter) => fighter.LandedAt;

        // ---- (1) placeholders ----

        // physics.js (C7.1: making, Arms, Frames)
        internal static double? ProtectionOf(GearTraits gear, string capsuleKey, string kind) => throw new NotPortedException("physics.js:969 protectionAt (C7.1)");
        internal static void DropWeapon(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:519 dropWeapon (C7.1)");
        internal static void FitToHands(World world, Fighter fighter) => throw new NotPortedException("physics.js:618 fitToHands (C7.1)");

        // physics.js (C7.3b: intent; IntentFns since A8a)
        /// <summary>physics.js:3861 onKnees: `fighter.kneel`, a key the census never saw, is read as absent there (D19, IntentStandInTests).</summary>
        internal static bool OnKnees(Fighter fighter) => IntentFns.OnKnees(fighter);
        internal static bool StartCrawl(World world, Fighter fighter, string reason, bool keep) => IntentFns.StartCrawl(world, fighter, reason, keep);
        internal static void HoldPoseVelocity(World world, Fighter fighter, double span) => IntentFns.HoldPoseVelocity(world, fighter, span);

        // physics.js (C7.4b: wounds, Debris; Wounding since I1a round 2)
        internal static void StepHalves(World world, Fighter fighter, double h, double time) => Wounding.StepHalves(world, fighter, h, time);
        internal static bool StaggerInstead(World world, Fighter fighter, double severity, SimEvent hit) => Wounding.StaggerInstead(world, fighter, severity, hit);
        internal static double ConcussionCapacity(Tables t, Fighter fighter) => Wounding.ConcussionCapacity(t, fighter);
        internal static double ChinNow(Tables t, Fighter fighter) => Wounding.ChinNow(t, fighter);
        internal static void AddDamage(Tables t, Fighter fighter, string key, double deltaV, bool blocked) => Wounding.AddDamage(t, fighter, key, deltaV, blocked);
        internal static double LegCapacity(Tables t) => Wounding.LegCapacity(t);
        internal static void KnockOut(World world, Fighter defender, SimEvent hit, string reason, string kind = "knockout") => Wounding.KnockOut(world, defender, hit, reason, kind);
        internal static void KnockDown(World world, Fighter defender, SimEvent hit, string reason) => Wounding.KnockDown(world, defender, hit, reason);

        // physics/rising.js, physics/diveroll.js (C7.5a: Rising, DiveRoll since I1a round 2)
        internal static PartTarget RiseTarget(Tables t, Fighter fighter, int index) => Rising.RiseTarget(t, fighter, index);
        /// <summary>physics/rising.js:61 riseForces: `{ arm: { l, r }, leg: { l, r }, weight }`, of which supportLimit reads arm and leg.</summary>
        internal static (Sided<double> Arm, Sided<double> Leg) RiseForces(World world, Fighter fighter, double strength)
        {
            RiseForces forces = Rising.RiseForces(world, fighter, strength);
            return (forces.Arm, forces.Leg);
        }
        internal static PartTarget DiveRollTarget(Tables t, Fighter fighter, int index) => DiveRoll.DiveRollTarget(t, fighter, index);

        // physics/fieldworks.js (C7.5d): worksOf, floorFor, faceOutside and collideWorks are called directly since I1a pass b (GroundContact.CollideFloor).
        /// <summary>
        /// physics.js:7615 floorUnder on fieldworks, `looseFloor(worksOf(arena), x, z)`: FieldWorks.WorksOf keeps its compiled works in the world's
        /// memo (MemoTables.CompiledWorks), and of floorUnder's callers the contacts, footing and feet hold only the Config (the others pass the
        /// memo). Unreached by every probe (no probed arena has works); joined once the memo is threaded to those.
        /// </summary>
        internal static double LooseFloorUnder(Arena arena, double x, double z) =>
            throw new NotPortedException("physics.js:7615 floorUnder on fieldworks: looseFloor(worksOf(arena)) needs the world's memo, which floorUnder's Config-only callers lack (I1)");

        // physics/polegrip.js (ported: PoleGrip; its IPoleFighter/IPoleWeapon seams are C7.1's)
        internal static void StepPoleGrip(Fighter fighter, Weapon weapon, Punch stroke, double h) => throw new NotPortedException("physics/polegrip.js:103 stepPoleGrip (C7.1 seams; STYLES: E4)");
        internal static double SlidingHandAlong(Weapon weapon, double reached, double shortest, double clear) => throw new NotPortedException("physics/polegrip.js:129 slidingHandAlong (C7.1 seam)");
        /// <summary>`STYLES[fighter.style]?.stance?.lean` (physics.js:7288): read by key (C7.1's Arms.StyleOf, Tables.Moves.Styles; no identity asked).</summary>
        internal static double? StyleStanceLean(Tables t, Fighter fighter) => Arms.StyleOf(t, fighter.Style)?.Stance?.Lean;

        // (pose.js twoBoneIK and lockedHead (C6b.3: Pose) are called directly since I1a pass b.)

        // maiming.js (ported: Maiming; its IMaimFighter seam is C7.1's)
        internal static void OpenArtery(World world, Fighter fighter, string level) => throw new NotPortedException("maiming.js:117 openArtery (C7.1 seam)");
        internal static double ShockOf(Tables t, Fighter fighter, string level, bool broken) => throw new NotPortedException("maiming.js:148 shockOf (C7.1 seam)");
        internal static void FeelShock(Tables t, Fighter fighter, double amount, double time) => throw new NotPortedException("maiming.js:154 feelShock (C7.1 seam)");
        internal static double PlayerStun(Tables t, Fighter fighter, double amount) => throw new NotPortedException("maiming.js:166 playerStun (C7.1 seam)");

        // audio/log.js (under world.ear only: no slice)
        internal static void SoundDown(World world, Fighter fighter, string type, int index, double speed) => throw new NotPortedException("audio/log.js:225 soundDown");
        internal static void SoundWound(World world, Fighter fighter, string kind, double severity, int index) => throw new NotPortedException("audio/log.js:204 soundWound");
    }
}
