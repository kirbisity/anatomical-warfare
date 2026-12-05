// Slice C7.2: everything the solver calls that is not its own, in one place, so integration is one file's work.
// (1) Placeholders: a call into another slice's lines throws NotPortedException naming the source site and the slice that owns
//     it; never skipped, never a made-up value. The lead swaps each for the real call when that slice lands.
// (2) Verbatim copies of small pure helpers of slices not in this wave (physics.js Frames :2801-2809, bladeFor :452, strokeOf
//     :462: C7.1), so the solver's phases run; the lead deletes them for C7.1's at integration.
// (3) Typed accessors for fields the census lacks or holds as JsValue (filed in needs/c7-2.md): each reads what a loaded world
//     can hold and throws where it would have to guess a shape.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    internal static class SolverPending
    {
        // ---- (2) copies: physics.js Frames (:2799-2809) and Arms (:452-468), C7.1 ----

        /// <summary>physics.js:2801 point(array, index): a fresh [x, y, z].</summary>
        internal static double[] Point(double[] array, int index) => new[] { array[index * 3], array[index * 3 + 1], array[index * 3 + 2] };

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

        // ---- (3) typed accessors (needs/c7-2.md) ----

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
        /// `punch.with` (physics.js:3045 a second stroke `{ type, spec, zone, t, ... }`): the census saw only undefined, so Punch.With is
        /// a JsValue. Nullish is no second stroke; any other value has no type to read it by.
        /// </summary>
        internal static Punch PunchWith(Punch punch)
        {
            if (punch.With.IsNullish) return null;
            throw new NotPortedException("census: punch.with untyped (physics.js:466 strokeOf; E4)");
        }

        /// <summary>
        /// `fighter.diveRoll` (physics/diveroll.js:563): not in the census (no corpus fight rolls), so no loaded world holds one:
        /// always undefined here. A key the codec cannot bind fails the load, so this is what every loadable world has.
        /// </summary>
        internal static bool HasDiveRoll(Fighter fighter) => false;

        /// <summary>`fighter.diveRoll.impulse` (diveroll.js:563): unreachable while HasDiveRoll is false.</summary>
        internal static double[] DiveRollImpulse(Fighter fighter) => throw new NotPortedException("census: fighter.diveRoll (physics.js:11421 deliverImpulse; E4)");

        /// <summary>`world.ear` (audio, the browser's only): not in the census; no loaded world has one.</summary>
        internal static bool HasEar(World world) => false;

        /// <summary>`arena.open` (levelmode/stage.js:270): not in the census; no loaded arena has it, so its box's walls stand.</summary>
        internal static bool IsOpen(Arena arena) => false;

        /// <summary>`fighter.jump?.phase === 'air'` (physics.js:4695): Fighter.Jump is a JsValue (the census saw undefined only); a record read by its key.</summary>
        internal static bool InJumpFlight(Fighter fighter)
        {
            JsValue jump = fighter.Jump;
            if (jump.Kind != JsKind.Object) return false;
            if (jump.Object is OrderedMap<string, JsValue> record)
                return record.TryGetValue("phase", out JsValue phase) && phase.Kind == JsKind.String && phase.Text == "air";
            throw new NotPortedException("census: fighter.jump untyped (physics.js:4695; E4)");
        }

        /// <summary>`fighter.jumpLandedAt` (physics.js:4993, a time): null where undefined.</summary>
        internal static double? JumpLandedAt(Fighter fighter) => TimeOf(fighter.JumpLandedAt, "fighter.jumpLandedAt (physics.js:4993)");

        /// <summary>`fighter.landedAt` (physics.js:7713, a time): null where undefined.</summary>
        internal static double? LandedAt(Fighter fighter) => TimeOf(fighter.LandedAt, "fighter.landedAt (physics.js:7713)");

        private static double? TimeOf(JsValue value, string field)
        {
            if (value.Kind == JsKind.Undefined) return null;
            if (value.Kind == JsKind.Number) return value.Number;
            throw new NotPortedException("census: " + field + " held as " + value.Kind + " (E4)");
        }

        // ---- (1) placeholders ----

        // physics.js (C7.1: making, Arms, Frames)
        internal static double? ProtectionOf(GearTraits gear, string capsuleKey, string kind) => throw new NotPortedException("physics.js:969 protectionAt (C7.1)");
        internal static void DropWeapon(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:519 dropWeapon (C7.1)");
        internal static void FitToHands(World world, Fighter fighter) => throw new NotPortedException("physics.js:618 fitToHands (C7.1)");

        // physics.js (C7.3a: feet, roots, timers)
        internal static double[] FootTarget(Fighter fighter, Foot foot) => throw new NotPortedException("physics.js:4423 footTarget (C7.3a)");
        internal static double[] SwingVelocity(Fighter fighter, Foot foot) => throw new NotPortedException("physics.js:4487 swingVelocity (C7.3a)");
        internal static double AirSpell(World world, Fighter fighter) => throw new NotPortedException("physics.js:4638 airSpell (C7.3a)");
        internal static void Fall(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:5368 fall (C7.3a)");
        internal static double ReflexShare(Fighter fighter, double elapsed) => throw new NotPortedException("physics.js:6581 reflexShare (C7.3a)");
        internal static double HeatStrength(Fighter fighter) => throw new NotPortedException("physics/heat.js:169 heatStrength (C7.3a)");

        // physics.js (C7.3b: intent)
        internal static bool OnKnees(Fighter fighter) => throw new NotPortedException("physics.js:3861 onKnees (C7.3b; census: fighter.kneel)");
        internal static bool StartCrawl(World world, Fighter fighter, string reason, bool keep) => throw new NotPortedException("physics.js:3959 startCrawl (C7.3b)");
        internal static void HoldPoseVelocity(World world, Fighter fighter, double span) => throw new NotPortedException("physics.js:5990 holdPoseVelocity (C7.3b)");

        // physics.js (C7.4b: wounds, Debris)
        internal static void StepHalves(World world, Fighter fighter, double h, double time) => throw new NotPortedException("physics.js:10101 stepHalves (C7.4b)");
        internal static bool StaggerInstead(World world, Fighter fighter, double severity, SimEvent hit) => throw new NotPortedException("physics.js:11573 staggerInstead (C7.4b)");
        internal static double ConcussionCapacity(Fighter fighter) => throw new NotPortedException("physics.js:11679 concussionCapacity (C7.4b)");
        internal static double ChinNow(Fighter fighter) => throw new NotPortedException("physics.js:11684 chinNow (C7.4b)");
        internal static void AddDamage(Fighter fighter, string key, double deltaV, bool blocked) => throw new NotPortedException("physics.js:11694 addDamage (C7.4b)");
        internal static double LegCapacity(Tables t) => throw new NotPortedException("physics.js:11815 legCapacity (C7.4b)");
        internal static void KnockOut(World world, Fighter defender, SimEvent hit, string reason, string kind = "knockout") => throw new NotPortedException("physics.js:11885 knockOut (C7.4b)");
        internal static void KnockDown(World world, Fighter defender, SimEvent hit, string reason) => throw new NotPortedException("physics.js:11906 knockDown (C7.4b)");

        // physics/rising.js, physics/diveroll.js (C7.5a)
        internal static PartTarget RiseTarget(Fighter fighter, int index) => throw new NotPortedException("physics/rising.js:312 riseTarget (C7.5a)");
        /// <summary>physics/rising.js:61 riseForces: `{ arm: { l, r }, leg: { l, r }, weight }`, of which supportLimit reads arm and leg.</summary>
        internal static (Sided<double> Arm, Sided<double> Leg) RiseForces(Fighter fighter, double strength) => throw new NotPortedException("physics/rising.js:61 riseForces (C7.5a)");
        internal static PartTarget DiveRollTarget(Fighter fighter, int index) => throw new NotPortedException("physics/diveroll.js:589 diveRollTarget (C7.5a)");

        // physics/mounted.js (C7.5b)
        internal static void StepTurret(Fighter fighter, Weapon weapon, double h) => throw new NotPortedException("physics/mounted.js:662 stepTurret (C7.5b; census: weapon.turretMark)");
        internal static double[] TurnCarried(Fighter fighter) => throw new NotPortedException("physics/mounted.js:928 turnCarried (C7.5b)");
        internal static void SeatRider(Fighter fighter, double h) => throw new NotPortedException("physics/mounted.js:1031 seatRider (C7.5b)");
        internal static double SeatMass(Fighter fighter) => throw new NotPortedException("physics/mounted.js:1198 seatMass (C7.5b)");

        // physics/fieldworks.js (C7.5d). worksOf is null for an arena without works (fieldworks.js:219), the corpus duels' case.
        internal static object WorksOf(Arena arena)
        {
            if (arena?.Works == null) return null;
            throw new NotPortedException("physics/fieldworks.js:218 worksOf (C7.5d)");
        }
        internal static double FloorFor(object works, Fighter fighter, int index, double x, double z) => throw new NotPortedException("physics/fieldworks.js:501 floorFor (C7.5d)");
        /// <summary>fieldworks.js:440 faceOutside: `{ at: [x, z], up: [x, z] }` or null (null At here); its type is C7.5d's to declare.</summary>
        internal static (double[] At, double[] Up) FaceOutside(object works, double x, double z, double height) => throw new NotPortedException("physics/fieldworks.js:440 faceOutside (C7.5d)");
        internal static double LooseFloor(object works, double x, double z) => throw new NotPortedException("physics/fieldworks.js:513 looseFloor (C7.5d)");
        internal static void CollideWorks(World world, Fighter fighter) => throw new NotPortedException("physics/fieldworks.js:820 collideWorks (C7.5d)");

        // physics/polegrip.js (ported: PoleGrip; its IPoleFighter/IPoleWeapon seams are C7.1's) and moves.js STYLES (not on Tables: E4)
        internal static void StepPoleGrip(Fighter fighter, Weapon weapon, Punch stroke, double h) => throw new NotPortedException("physics/polegrip.js:103 stepPoleGrip (C7.1 seams; STYLES: E4)");
        internal static double SlidingHandAlong(Weapon weapon, double reached, double shortest, double clear) => throw new NotPortedException("physics/polegrip.js:129 slidingHandAlong (C7.1 seam)");
        internal static double? StyleStanceLean(Fighter fighter) => throw new NotPortedException("moves.js STYLES[fighter.style].stance.lean (E4: STYLES not on Tables)");

        // pose.js (C6b.3)
        internal static double[] TwoBoneIK(double[] root, double[] target, double upperLength, double lowerLength, double[] pole) => throw new NotPortedException("pose.js:162 twoBoneIK (C6b.3)");
        internal static double[] LockedHead(BodyModel body, double[] neck, double[] up, double[] forward, double restLean) => throw new NotPortedException("pose.js:204 lockedHead (C6b.3)");

        // maiming.js (ported: Maiming; its IMaimFighter seam is C7.1's)
        internal static void OpenArtery(World world, Fighter fighter, string level) => throw new NotPortedException("maiming.js:117 openArtery (C7.1 seam)");
        internal static double ShockOf(Tables t, Fighter fighter, string level, bool broken) => throw new NotPortedException("maiming.js:148 shockOf (C7.1 seam)");
        internal static void FeelShock(Tables t, Fighter fighter, double amount, double time) => throw new NotPortedException("maiming.js:154 feelShock (C7.1 seam)");
        internal static double PlayerStun(Tables t, Fighter fighter, double amount) => throw new NotPortedException("maiming.js:166 playerStun (C7.1 seam)");

        // audio/log.js (under world.ear only: no slice; HasEar is false for every loaded world)
        internal static void SoundDown(World world, Fighter fighter, string type, int index, double speed) => throw new NotPortedException("audio/log.js:225 soundDown");
        internal static void SoundWound(World world, Fighter fighter, string kind, double severity, int index) => throw new NotPortedException("audio/log.js:204 soundWound");
    }
}
