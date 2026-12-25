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
        // ---- (2) physics.js Frames (:2799-2809) and Arms (:452-468): C7.1's ports since A8b-1 (TA7's Arms.BladeFor and Arms.StrokeOf; the
        // verbatim copies are gone). The forwarders stay for the callers in the wounds' files (Wounds.*.cs), until FOLD. ----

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
        internal static Weapon BladeFor(Fighter fighter, MoveSpec spec) => Arms.BladeFor(fighter, spec);

        /// <summary>
        /// physics.js:462 strokeOf(fighter, weapon): the strike in flight if it is that blade's, or the second blade's half of a
        /// two-bladed move (`punch.with`, which the census never saw: read through PunchWith), else null.
        /// </summary>
        internal static Punch StrokeOf(Fighter fighter, Weapon weapon) => Arms.StrokeOf(fighter, weapon);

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
        /// <summary>`protectionAt(gear, capsuleKey)[kind]` (physics.js:969; TA7's Arms.ProtectionAt since A8b-1): null where the guard has no such number.</summary>
        internal static double? ProtectionOf(Tables t, GearTraits gear, string capsuleKey, string kind) => Arms.ProtectionAt(t, gear, capsuleKey).Number(kind);
        internal static void DropWeapon(World world, Fighter fighter, string reason) => Arms.DropWeapon(world, fighter, reason);
        internal static void FitToHands(World world, Fighter fighter) => Arms.FitToHands(world, fighter);

        // physics.js (C7.3b: intent; IntentFns since A8a)
        /// <summary>physics.js:3861 onKnees (Intent.Poses.cs: the finisher's kneeling, fighter.kneel, a low strike's stoop).</summary>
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
        /// <summary>physics/lodge: a man whose point is in another draws it (Wounding.DrawAim).</summary>
        internal static void DrawAim(Fighter fighter, int index, double[] target, double time) => Wounding.DrawAim(fighter, index, target, time);
        internal static void RiseTargetInto(Tables t, Fighter fighter, int index, PhysicsState scratch, double[] target, double[] velocity) => Rising.RiseTargetInto(t, fighter, index, scratch, target, velocity);
        /// <summary>physics/rising.js:61 riseForces: `{ arm: { l, r }, leg: { l, r }, weight }`, of which supportLimit reads arm and leg.</summary>
        internal static (Sided<double> Arm, Sided<double> Leg) RiseForces(World world, Fighter fighter, double strength)
        {
            RiseForces forces = Rising.RiseForces(world, fighter, strength);
            return (forces.Arm, forces.Leg);
        }
        internal static PartTarget DiveRollTarget(Tables t, Fighter fighter, int index) => DiveRoll.DiveRollTarget(t, fighter, index);
        internal static void DiveRollTargetInto(Tables t, Fighter fighter, int index, double[] target, double[] velocity) => DiveRoll.DiveRollTargetInto(t, fighter, index, target, velocity);

        // physics/fieldworks.js (C7.5d): worksOf, floorFor, faceOutside and collideWorks are called directly since I1a pass b (GroundContact.CollideFloor);
        // floorUnder's looseFloor(worksOf(arena)) too since A8b-1, its callers passing the world's memo.

        // (physics/polegrip.js stepPoleGrip and slidingHandAlong: WeaponPose calls PoleGrip itself since A8b-1, the Weapon an IPoleWeapon.)
        /// <summary>`STYLES[fighter.style]?.stance?.lean` (physics.js:7288): read by key (C7.1's Arms.StyleOf, Tables.Moves.Styles; no identity asked).</summary>
        internal static double? StyleStanceLean(Tables t, Fighter fighter) => Arms.StyleOf(t, fighter.Style)?.Stance?.Lean;

        // (pose.js twoBoneIK and lockedHead (C6b.3: Pose) are called directly since I1a pass b.)

        // maiming.js (Maiming; the Fighter is its IMaimFighter since A8b-1): shockOf stays here for the wounds' caller (Wounds.Cuts.cs), until FOLD;
        // openArtery, feelShock and playerStun are called by the solver itself.
        internal static double ShockOf(Tables t, Fighter fighter, string level, bool broken) => Hacs.Sim.Body.Maiming.ShockOf(t, fighter, level, broken);

        // audio/log.js:225 soundDown and :204 soundWound (under world.ear only), ported: SoundLog.SoundDown and SoundLog.SoundWound at
        // particleAt(fighter, index) (Ground's fall and landing, Solver's broken joint).
        internal static void SoundDown(World world, Fighter fighter, string type, int index, double speed) => SoundLog.SoundDown(world, fighter, type, SoundLog.ParticleAt(fighter, index), speed);
        internal static void SoundWound(World world, Fighter fighter, string kind, double severity, int index) => SoundLog.SoundWound(world, fighter, kind, severity, SoundLog.ParticleAt(fighter, index));
    }
}
