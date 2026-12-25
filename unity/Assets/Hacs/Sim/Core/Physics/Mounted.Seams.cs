// src/physics/mounted.js:14-29 (slice C7.5b): what mounted.js imports from modules other slices port, as placeholders that throw (CORE-SEAMS C7.5:
// never skipped, never a made-up value; the lead swaps each for the real call at integration, with its owner's types for the small result
// classes declared here), and the keys of a horse the census does not have (a robot dog's: E4), read as the census can hold them.
//
// Imports ported already and called directly: horses.js (HorsesFns, Tables.Horses), robotdogs.js DOG_JUMP (Tables.RobotDogs), body.js P and
// BODY (P, Tables.Body), pose.js vec and yawRotate (V3, Yaw), weapons.js (Weapons, Tables.Weapons), config.js WORLD and SPACING (Tables.Config);
// since I1a, physics.js's solver (WeaponPose, Knocks), roots (Balance), contacts (Contacts) and footing.js (Footing), with their result types.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    /// <summary>A barding part is a protection against an edge for weapons.js sliceGain (mounted.js:1503 passes it as a man's armour).</summary>
    public sealed partial class BardingPart : ICutProtection
    {
        double? ICutProtection.Cut => Cut;
    }
}

namespace Hacs.Sim.Physics
{
    public static partial class Mounted
    {
        // ---- JS values ---------------------------------------------------------------------------------------------------------------------

        private static bool Truthy(double x) => x != 0 && !double.IsNaN(x);

        private static bool Truthy(double? x) => x.HasValue && Truthy(x.Value);

        private static bool Truthy(JsValue x)
        {
            switch (x.Kind)
            {
                case JsKind.Undefined:
                case JsKind.Null: return false;
                case JsKind.Bool:
                case JsKind.Number: return Truthy(x.Number);
                case JsKind.String: return x.Text.Length > 0;
                default: return true;
            }
        }

        /// <summary>`world.fighters[id]`: undefined (null) for an id that is no index of the list.</summary>
        private static Fighter FighterAt(World world, double id)
        {
            List<Fighter> fighters = world.Fighters;
            if (double.IsNaN(id) || id < 0 || id >= fighters.Count || Math.Floor(id) != id) return null;
            return fighters[(int)id];
        }

        /// <summary>`P[`${side}Hand`]` (a weapon's `main` is 'l' or 'r').</summary>
        private static int HandOf(string side) => side == "l" ? P.LHand : P.RHand;

        private static int ElbowOf(string side) => side == "l" ? P.LElbow : P.RElbow;

        private static int ShoulderOf(string side) => side == "l" ? P.LShoulder : P.RShoulder;

        // ---- a horse's breed and robot keys (E4a: horse.spec is the breed's own object, a HorseBreed or a RobotDog; horse.shape a DogShape,
        // a dog's or HORSE_SHAPE; the state a robot's jump, recoil or a cut-off leg writes is typed) ------------------------------------------
        // Reads are the source's; the robot's own writes (its jump, its turret and recoil, a leg cut off) are Mounted.Robot.cs's (B9r).

        private static RobotDog Dog(Horse horse) => horse.Spec as RobotDog;

        /// <summary>
        /// `{ ...WORLD.mount.horse, ...horse.spec?.harm }[key]` (mounted.js:1553 harmHorse, :1645 horseHealth): a robot dog's own limit
        /// (robotdogs.js `harm`, DogHarm: legBreak, legSever, headStun, trunkFatal) where its harm holds the key; null where it does not (the
        /// caller reads WORLD.mount.horse's). A horse's breed has no `harm`.
        /// </summary>
        private static double? RobotHarm(Horse horse, string key)
        {
            DogHarm harm = Dog(horse)?.Harm;
            if (harm == null || !harm.Has(key)) return null;
            switch (key)
            {
                case "legBreak": return harm.LegBreak;
                case "legSever": return harm.LegSever;
                case "headStun": return harm.HeadStun;
                case "trunkFatal": return harm.TrunkFatal;
                default: throw new ArgumentException("robotdogs.js harm holds no " + key);
            }
        }

        /// <summary>`horse.spec?.robot`.</summary>
        private static bool SpecRobot(Horse horse) => Dog(horse)?.Robot == true;

        /// <summary>`horse.spec?.machine`.</summary>
        private static bool SpecMachine(Horse horse) => Dog(horse)?.Machine == true;

        /// <summary>`horse.spec?.level`.</summary>
        private static bool SpecLevel(Horse horse) => Dog(horse)?.Level == true;

        /// <summary>`horse.spec?.legs` (a robot's knees: DogKnees).</summary>
        private static bool SpecHasLegs(Horse horse) => Dog(horse)?.Legs != null;

        /// <summary>`horse.spec?.yawAccel`.</summary>
        private static double? SpecYawAccel(Horse horse)
        {
            RobotDog dog = Dog(horse);
            return dog != null && dog.Has("yawAccel") ? dog.YawAccel : (double?)null;
        }

        /// <summary>`shape.strideMost` (HORSE_SHAPE has none).</summary>
        private static double? ShapeStrideMost(DogShape shape) => shape.Has("strideMost") ? shape.StrideMost : (double?)null;

        /// <summary>`leg.bend` (HORSE_SHAPE's legs have none).</summary>
        private static double? LegBend(DogLeg leg) => leg.Has("bend") ? leg.Bend : (double?)null;

        /// <summary>`horse.air?.phase`: null while it is on the ground (no jump).</summary>
        private static string AirPhase(Horse horse) => horse.Air?.Phase;

        /// <summary>`horse.lift`.</summary>
        private static double? HorseLift(Horse horse) => horse.Lift;

        /// <summary>`horse.kick?.pitch`, `horse.kick?.roll` (a robot's recoil).</summary>
        private static double? KickPitch(Horse horse) => horse.Kick?.Pitch;

        private static double? KickRoll(Horse horse) => horse.Kick?.Roll;

        /// <summary>`horse.severed?.has(key)`.</summary>
        private static bool Severed(Horse horse, string key) => horse.Severed != null && horse.Severed.Contains(key);

        /// <summary>`world.ear` (audio/log.js: a world being listened to).</summary>
        private static bool Ear(World world) => world.Ear != null;

        /// <summary>createHorse :136 `spec: breed`: the breed's own object.</summary>
        private static IBreed SpecOf(IBreed breed) => breed;

        /// <summary>createHorse :136 `shape: breed.shape ?? HORSE_SHAPE`.</summary>
        private static DogShape ShapeOf(Tables t, IBreed breed) => breed is RobotDog dog && dog.Shape != null ? dog.Shape : t.HorseShape;

        /// <summary>createHorse :136 `gaits: breed.gaits ?? GAITS`.</summary>
        private static DogGait[] GaitsOf(Tables t, IBreed breed) => breed is RobotDog dog && dog.Gaits != null ? dog.Gaits : t.Gaits;

        // ---- result types of other slices' functions (theirs replace these at integration; only their placeholders make them) -------------

        // (bladeStrike's and drivePoint's results are C7.4b's own BladeStrikeResult and PointDrive since I1a round 2; STEPOVER.horse is
        // StepOverSpec.Horses.)

        // ---- physics.js, making (C7.1) ------------------------------------------------------------------------------------------------------
        // (heldBlades, bladeFor, strokeOf, afoot, shakenLoose, breakWeapon and strainGrip are Arms' since A8b-2, called where they are:
        // breakWeapon with mounted.js:1534's `null` (where it bowed), strainGrip with its weapon given.)

        /// <summary>
        /// crowdgrid.js:133 `crowdNear(world, [[x, z, radius]])` (C4b's CrowdGridFns.CrowdNear over the World as ICrowdWorld, since A8a): the men the
        /// live grid has near (x, z), in index order; null with no grid live (the caller walks world.fighters). In <paramref name="men"/>, emptied first.
        /// </summary>
        private static List<Fighter> CrowdNear(World world, double x, double z, double radius, List<Fighter> men)
        {
            List<ICrowdFighter> near = world.Engine.Physics.HorseCrowd;
            if (!CrowdGridFns.CrowdNearPointInto(world, x, z, radius, near)) return null;
            men.Clear();
            for (int i = 0; i < near.Count; i += 1) men.Add((Fighter)near[i]);
            return men;
        }

        // (physics.js's solver (C7.2: handVelocityOf, shieldDisc, stagger), roots and feet (C7.3a: fall; footing.js partUnder, treadOn, footingOn)
        // and contacts (C7.4a: closestBetween, wholeVelocity, crashOf, fighterParty, crashBetween, crashHarm, crashHardness, groundBrace, shieldParty,
        // shieldHarm, poiseOf) are called directly since I1a, with their own result types.)

        // (physics.js's wounds (Wounding: bladeStrike, strikeLiveUntil, knockOut) and wear.js (WearFns: bluntEdge, drivePoint, dullEdge,
        // armourHardness, stopIn) are called directly since I1a round 2; placeFighter and point (C7.1 part 1: Fighters) too.)

        // ---- placeholders: setpoint.js (C7.3b) ----------------------------------------------------------------------------------------------

        /// <summary>physics/setpoint.js:112 SET_POINT_MOVE: the move of a point set for horse (C7.3b's SetPoint.SetPointMove since A8a: a copy each call).</summary>
        private static MoveSpec SetPointMove(World world) => SetPoint.SetPointMove(world.Tables);

        // ---- fieldworks.js, groundplan.js, stepover.js (C7.5d) ------------------------------------------------------------------------------
        // (horseMire, horseBalks, horseFounders, horseOnWorks (FieldWorks) and steerOnGround, horseOnSolids (GroundPlanFns) are called directly
        // since I1a pass b; pose.js twoBoneIK and tiltToward (C6b.3: Pose) too, and body.js's inputs are fighter.Body.Inputs.)

        /// <summary>:1663 HORSE_HURT `{ jolt, harm }`: what fieldworks.js and groundplan.js hurt a horse with (jolt :77, harmHorse :298). No state.</summary>
        private sealed class HorseHurt : IWorksHurt
        {
            public void Jolt(World world, Horse horse, double[] dv, string reason) => Mounted.Jolt(world, horse, dv, reason);

            public void Harm(World world, Horse horse, Capsule capsule, WorksHarm harm, SimEvent ev) => HarmHorse(world, horse, capsule, harm.Blunt, harm.Cut, harm.Pierce, ev, null, harm.Into, harm.Width);
        }

        /// <summary>HORSE_HURT's one object (it holds nothing).</summary>
        private static readonly HorseHurt HorseHurtOne = new HorseHurt();

        // ---- audio (only under `world.ear`) ---------------------------------------------------------------------------------------------------
        // (audio/log.js:30 soundEvent and :192 soundHit are AUD-b's SoundLog writers: rideDown's and trodOn's hits call SoundLog.SoundHit.)

        /// <summary>
        /// mounted.js:792 (a hoof: `leg`, `bard`, `rider` too) and :803 (a cry: without them) soundEvent(world, 'horse', { at, kind, gait, speed, surface,
        /// mass, horse, leg, bard, rider }): `leg` null for the cry's literal, which has none of the three.
        /// </summary>
        private static void SoundEvent(World world, string type, double[] at, string kind, string gait, double speed, string surface, double mass, double horse,
            string leg, string bard, string rider)
        {
            var data = new Sound { Kind = kind, Gait = gait, Speed = speed, Surface = surface, Mass = mass, Horse = horse, Leg = leg, Bard = bard, Rider = rider };
            SoundLog.SoundEvent(world, type, at, leg != null
                ? SoundLog.Data(data, "at", "kind", "gait", "speed", "surface", "mass", "horse", "leg", "bard", "rider")
                : SoundLog.Data(data, "at", "kind", "gait", "speed", "surface", "mass", "horse"));
        }

        // (audio/surface.js:130 surfaceAt is SURF's Surface.SurfaceAt since A8b-2: Mounted.Seat's two sounds call it for their `surface`.)
        // (audio/log.js:123 armourOf is AUD-a's SoundLog.ArmourOf: the hoof beat's `rider` calls it.)
    }
}
