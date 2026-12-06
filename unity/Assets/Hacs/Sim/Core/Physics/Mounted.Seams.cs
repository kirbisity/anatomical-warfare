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
        // Reads are the source's. The robot's own writes (its jump, recoil, a leg cut off, clearance) are not ported: they throw (Census).

        private static NotPortedException Census(string what) => new NotPortedException(what + " (a robot dog's mechanics: not ported yet)");

        private static RobotDog Dog(Horse horse) => horse.Spec as RobotDog;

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

        /// <summary>`world.arena.ride` (a mode's own field for riders: The Last Gate's): the census' Arena has none (E4a: never seen).</summary>
        private static bool ArenaRide(Arena arena) => false;

        /// <summary>`world.ear` (audio/log.js: a world being listened to).</summary>
        private static bool Ear(World world) => world.Ear != null;

        /// <summary>createHorse :136 `spec: breed`: the breed's own object.</summary>
        private static IBreed SpecOf(IBreed breed) => breed;

        /// <summary>createHorse :136 `shape: breed.shape ?? HORSE_SHAPE`.</summary>
        private static DogShape ShapeOf(Tables t, IBreed breed) => breed is RobotDog dog && dog.Shape != null ? dog.Shape : t.HorseShape;

        /// <summary>createHorse :136 `gaits: breed.gaits ?? GAITS`.</summary>
        private static DogGait[] GaitsOf(Tables t, IBreed breed) => breed is RobotDog dog && dog.Gaits != null ? dog.Gaits : t.Gaits;

        // ---- result types of other slices' functions (theirs replace these at integration; only their placeholders make them) -------------

        /// <summary>physics.js:10281 bladeStrike's result: `along` the blade, the `strikeMass` behind it.</summary>
        private sealed class BladedStrike
        {
            public readonly double Along;
            public readonly double StrikeMass;

            public BladedStrike(double along, double strikeMass)
            {
                Along = along;
                StrikeMass = strikeMass;
            }
        }

        /// <summary>physics/wear.js drivePoint's result: what the point carried in, and whether (and how) the shaft gave.</summary>
        private sealed class DrivenPoint
        {
            public readonly double Carried;
            public readonly bool Snapped;
            public readonly string Part;
            public readonly string Reason;

            public DrivenPoint(double carried, bool snapped, string part, string reason)
            {
                Carried = carried;
                Snapped = snapped;
                Part = part;
                Reason = reason;
            }
        }

        /// <summary>physics/stepover.js STEPOVER.horse: `{ shock, shove, shift }`.</summary>
        private sealed class StepOverHorse
        {
            public readonly double Shock;
            public readonly double Shove;
            public readonly double Shift;

            public StepOverHorse(double shock, double shove, double shift)
            {
                Shock = shock;
                Shove = shove;
                Shift = shift;
            }
        }

        // ---- placeholders: physics.js, making (C7.1) ----------------------------------------------------------------------------------------

        private static List<Weapon> HeldBlades(Fighter fighter) => throw new NotPortedException("physics.js:444 heldBlades (C7.1)");

        private static Weapon BladeFor(Fighter fighter, MoveSpec spec) => throw new NotPortedException("physics.js:452 bladeFor (C7.1)");

        private static Punch StrokeOf(Fighter fighter, Weapon weapon) => throw new NotPortedException("physics.js:462 strokeOf (C7.1)");

        private static void Afoot(World world, Fighter fighter) => throw new NotPortedException("physics.js:500 afoot (C7.1)");

        private static void ShakenLoose(World world, Fighter fighter) => throw new NotPortedException("physics.js:728 shakenLoose (C7.1)");

        private static void BreakWeapon(World world, Fighter fighter, Weapon weapon, string part, string reason) => throw new NotPortedException("physics.js:1150 breakWeapon (C7.1)");

        private static void StrainGrip(World world, Fighter fighter, double impulse, double[] direction, Weapon weapon) => throw new NotPortedException("physics.js:1213 strainGrip (C7.1)");

        private static void PlaceFighter(World world, Fighter fighter, double x, double z) => throw new NotPortedException("physics.js:2109 placeFighter (C7.1)");

        private static double[] Point(double[] x, int index) => throw new NotPortedException("physics.js:2801 point (C7.1)");

        /// <summary>crowdgrid.js:133 crowdNear (ported, C4b: CrowdGridFns.CrowdNear), over the world as ICrowdWorld, which the engine's World is not yet.</summary>
        private static List<Fighter> CrowdNear(World world, double x, double z, double radius) => throw new NotPortedException("crowdgrid.js:133 crowdNear (C7.1: the World as ICrowdWorld)");

        // (physics.js's solver (C7.2: handVelocityOf, shieldDisc, stagger), roots and feet (C7.3a: fall; footing.js partUnder, treadOn, footingOn)
        // and contacts (C7.4a: closestBetween, wholeVelocity, crashOf, fighterParty, crashBetween, crashHarm, crashHardness, groundBrace, shieldParty,
        // shieldHarm, poiseOf) are called directly since I1a, with their own result types.)

        // ---- placeholders: physics.js, wounds; wear.js (C7.4b) ------------------------------------------------------------------------------

        private static BladedStrike BladeStrike(Fighter attacker, Weapon weapon, Punch punch, double[] relative, double distance) => throw new NotPortedException("physics.js:10281 bladeStrike (C7.4b)");

        private static double StrikeLiveUntil(MoveSpec spec) => throw new NotPortedException("physics.js:10367 strikeLiveUntil (C7.4b)");

        private static void KnockOut(World world, Fighter fighter, SimEvent evt, string reason, string kind) => throw new NotPortedException("physics.js:11885 knockOut (C7.4b)");

        private static HarmMixResult BluntEdge(Weapon weapon, HarmMixResult mix) => throw new NotPortedException("physics/wear.js bluntEdge (C7.4b)");

        private static DrivenPoint DrivePoint(Weapon weapon, Fighter attacker, double time, double joules, double stop) => throw new NotPortedException("physics/wear.js drivePoint (C7.4b)");

        private static void DullEdge(Weapon weapon, Fighter attacker, double time, double joules, double hardness) => throw new NotPortedException("physics/wear.js dullEdge (C7.4b)");

        private static double ArmourHardness(BardingPart protection) => throw new NotPortedException("physics/wear.js armourHardness (C7.4b)");

        private static double StopIn(BardingPart protection) => throw new NotPortedException("physics/wear.js stopIn (C7.4b)");

        // ---- placeholders: setpoint.js (C7.3b) ----------------------------------------------------------------------------------------------

        /// <summary>physics/setpoint.js SET_POINT_MOVE: the move of a point set for horse.</summary>
        private static MoveSpec SetPointMove() => throw new NotPortedException("physics/setpoint.js SET_POINT_MOVE (C7.3b)");

        // ---- fieldworks.js, groundplan.js, stepover.js (C7.5d) ------------------------------------------------------------------------------
        // (horseMire, horseBalks, horseFounders, horseOnWorks (FieldWorks) and steerOnGround, horseOnSolids (GroundPlanFns) are called directly
        // since I1a pass b; pose.js twoBoneIK and tiltToward (C6b.3: Pose) too, and body.js's inputs are fighter.Body.Inputs.)

        /// <summary>:1663 HORSE_HURT `{ jolt, harm }`: what fieldworks.js and groundplan.js hurt a horse with (jolt :77, harmHorse :298). No state.</summary>
        private sealed class HorseHurt : IWorksHurt
        {
            public void Jolt(World world, Horse horse, double[] dv, string reason) => Mounted.Jolt(world, horse, dv, reason);

            public void Harm(World world, Horse horse, Capsule capsule, WorksHarm harm, SimEvent ev) => HarmHorse(world, horse, capsule, harm.Blunt, harm.Cut, harm.Pierce, ev);
        }

        /// <summary>HORSE_HURT's one object (it holds nothing).</summary>
        private static readonly HorseHurt HorseHurtOne = new HorseHurt();

        private static StepOverHorse StepOverHorseSpec() => throw new NotPortedException("physics/stepover.js STEPOVER.horse (C7.5d)");

        // ---- placeholders: audio (only under `world.ear`, which no census world has) --------------------------------------------------------

        /// <summary>audio/log.js soundEvent(world, 'horse', { at, kind, gait, speed, surface, mass, horse, leg?, bard?, rider? }).</summary>
        private static void SoundEvent(World world, string type, double[] at, string kind, string gait, double speed, string surface, double mass, double horse,
            string leg, string bard, string rider) => throw new NotPortedException("audio/log.js soundEvent");

        /// <summary>A sound under `world.ear` (audio/log.js soundEvent, soundHit): the site it is made at.</summary>
        private static void Sound(string site) => throw new NotPortedException("audio/log.js (" + site + ")");

        private static string SurfaceAt(World world, double x, double y, double z) => throw new NotPortedException("audio/surface.js surfaceAt");

        private static string ArmourOf(Fighter fighter) => throw new NotPortedException("audio/log.js armourOf");
    }
}
