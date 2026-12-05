// src/physics/mounted.js:14-29 (slice C7.5b): what mounted.js imports from modules other slices port, as placeholders that throw (CORE-SEAMS C7.5:
// never skipped, never a made-up value; the lead swaps each for the real call at integration, with its owner's types for the small result
// classes declared here), and the keys of a horse the census does not have (a robot dog's: E4), read as the census can hold them.
//
// Imports ported already and called directly: horses.js (HorsesFns, Tables.Horses), robotdogs.js DOG_JUMP (Tables.RobotDogs), body.js P and
// BODY (P, Tables.Body), pose.js vec and yawRotate (V3, Yaw), weapons.js (Weapons, Tables.Weapons), config.js WORLD and SPACING (Tables.Config).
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

        // ---- the census' horse (E4: a robot dog's keys) -------------------------------------------------------------------------------------
        // Engine.Horse's spec is the census' Spec (a horse breed's eleven keys), its shape a Shape and its gaits Gaits: a robot dog's own keys
        // (`robot`, `machine`, `level`, `legs`, `stance`, `harm`, `yawAccel`; `shape.strideMost`, a leg's `bend`) and the state only a robot's
        // jump, recoil or a cut-off leg writes (`air`, `lift`, `kick`, `severed`, `clearance`, `jumpReadyAt`) have no place there. Every world the
        // codec can hold has them undefined, as a horse has them in the source: read so here. Writing one throws (Census).

        private static NotPortedException Census(string what) => new NotPortedException(what + " (E4 census: a robot dog's keys)");

        /// <summary>`horse.spec?.robot`.</summary>
        private static bool SpecRobot(Horse horse) => false;

        /// <summary>`horse.spec?.machine`.</summary>
        private static bool SpecMachine(Horse horse) => false;

        /// <summary>`horse.spec?.level`.</summary>
        private static bool SpecLevel(Horse horse) => false;

        /// <summary>`horse.spec?.legs` (a robot's knees: DogKnees).</summary>
        private static bool SpecHasLegs(Horse horse) => false;

        /// <summary>`horse.spec?.yawAccel`.</summary>
        private static double? SpecYawAccel(Horse horse) => null;

        /// <summary>`shape.strideMost`.</summary>
        private static double? ShapeStrideMost(Shape shape) => null;

        /// <summary>`leg.bend`.</summary>
        private static double? LegBend(Leg leg) => null;

        /// <summary>`horse.air?.phase`: null while it is on the ground (no jump).</summary>
        private static string AirPhase(Horse horse) => null;

        /// <summary>`horse.lift`.</summary>
        private static double? HorseLift(Horse horse) => null;

        /// <summary>`horse.kick?.pitch`, `horse.kick?.roll` (a robot's recoil).</summary>
        private static double? KickPitch(Horse horse) => null;

        private static double? KickRoll(Horse horse) => null;

        /// <summary>`horse.severed?.has(key)`.</summary>
        private static bool Severed(Horse horse, string key) => false;

        /// <summary>`world.arena.ride` (a mode's own field for riders: The Last Gate's): the census' Arena has none.</summary>
        private static bool ArenaRide(Arena arena) => false;

        /// <summary>`world.ear` (audio/log.js: a world being listened to): the census' World has none (no corpus fight has an ear).</summary>
        private static bool Ear(World world) => false;

        /// <summary>createHorse :136 `spec: breed`: the census' Spec of a horse breed (its eleven keys, the table's values; a new object).</summary>
        private static Spec SpecOf(IBreed breed)
        {
            if (breed is RobotDog) throw Census("mounted.js:121 createHorse: spec: a robot dog's breed (Engine.Spec holds a horse breed's keys)");
            return new Spec
            {
                Label = breed.Label, Mass = breed.Mass, Withers = breed.Withers, Gallop = breed.Gallop, Canter = breed.Canter, Trot = breed.Trot, Walk = breed.Walk,
                Accel = breed.Accel, Lateral = breed.Lateral, Spin = breed.Spin, Coats = new List<string>(breed.Coats),
            };
        }

        /// <summary>createHorse :136 `shape: breed.shape ?? HORSE_SHAPE`.</summary>
        private static Shape ShapeOf(Tables t, IBreed breed)
        {
            if (breed is RobotDog) throw Census("mounted.js:136 createHorse: shape: a robot dog's DogShape (Engine.Horse.shape is a Shape)");
            return t.HorseShape;
        }

        /// <summary>createHorse :136 `gaits: breed.gaits ?? GAITS`.</summary>
        private static List<Gait> GaitsOf(Tables t, IBreed breed)
        {
            if (breed is RobotDog) throw Census("mounted.js:136 createHorse: gaits: a robot dog's DogGaits (Engine.Horse.gaits are Gaits)");
            return t.Gaits;
        }

        // ---- result types of other slices' functions (theirs replace these at integration; only their placeholders make them) -------------

        /// <summary>physics.js:8279 closestBetween's result: `s` along the first segment, the closest points on each.</summary>
        private sealed class ClosestPoints
        {
            public readonly double S;
            public readonly double[] OnFirst;
            public readonly double[] OnSecond;

            public ClosestPoints(double s, double[] onFirst, double[] onSecond)
            {
                S = s;
                OnFirst = onFirst;
                OnSecond = onSecond;
            }
        }

        /// <summary>A body in a crash (physics.js crashBetween's parties): `{ local, whole, velocity, supported }` (horseParty :1707, fighterParty, shieldParty).</summary>
        private sealed class CrashParty
        {
            public double Local;
            public double Whole;
            public double[] Velocity;
            public bool Supported;
        }

        /// <summary>physics.js:8823 crashBetween's (and :8780 crashOf's) result: the impulse, the second's mass in it, the energy taken up.</summary>
        private sealed class CrashMet
        {
            public readonly double Impulse;
            public readonly double MassSecond;
            public readonly double Energy;

            public CrashMet(double impulse, double massSecond, double energy)
            {
                Impulse = impulse;
                MassSecond = massSecond;
                Energy = energy;
            }
        }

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

        /// <summary>physics/fieldworks.js horseMire's result `{ sunk, pace }`.</summary>
        private sealed class HorseMireResult
        {
            public readonly double? Sunk;
            public readonly double? Pace;

            public HorseMireResult(double? sunk, double? pace)
            {
                Sunk = sunk;
                Pace = pace;
            }
        }

        /// <summary>physics/footing.js partUnder's result: the man, his part's key, the point under the sole.</summary>
        private sealed class PartUnderResult
        {
            public readonly Fighter Fighter;
            public readonly string Key;
            public readonly double[] Point;

            public PartUnderResult(Fighter fighter, string key, double[] point)
            {
                Fighter = fighter;
                Key = key;
                Point = point;
            }
        }

        /// <summary>physics/footing.js treadOn's result: its harm (null: none) `{ energy, effects }`, the impulse, whether he was pressed flat.</summary>
        private sealed class TreadResult
        {
            public readonly double? HarmEnergy;
            public readonly List<string> HarmEffects;
            public readonly bool Harmed;
            public readonly double Impulse;
            public readonly bool Flattened;

            public TreadResult(double? harmEnergy, List<string> harmEffects, bool harmed, double impulse, bool flattened)
            {
                HarmEnergy = harmEnergy;
                HarmEffects = harmEffects;
                Harmed = harmed;
                Impulse = impulse;
                Flattened = flattened;
            }
        }

        /// <summary>physics/footing.js footingOn's result: the size of the knock, the knock (m/s), whether the sole slipped off.</summary>
        private sealed class FootingResult
        {
            public readonly double Size;
            public readonly double[] Knock;
            public readonly bool Slipped;

            public FootingResult(double size, double[] knock, bool slipped)
            {
                Size = size;
                Knock = knock;
                Slipped = slipped;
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

        /// <summary>body.js inputs (BodyInputs) as horses.js reads them (IOutfitInputs): the seam C6b.3 makes.</summary>
        private static IOutfitInputs InputsOf(Fighter fighter) => throw new NotPortedException("body.js inputs as IOutfitInputs (C6b.3)");

        // ---- placeholders: physics.js, solver (C7.2) ----------------------------------------------------------------------------------------

        private static double[] HandVelocityOf(Fighter fighter, int hand) => throw new NotPortedException("physics.js:2026 handVelocityOf (C7.2)");

        private static ShieldDisc ShieldDiscOf(Fighter fighter) => throw new NotPortedException("physics.js:2081 shieldDisc (C7.2)");

        private static bool Stagger(World world, Fighter fighter, double strength, SimEvent evt, bool flag) => throw new NotPortedException("physics.js:11513 stagger (C7.2)");

        // ---- placeholders: physics.js, roots and feet (C7.3a) -------------------------------------------------------------------------------

        private static void Fall(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:5368 fall (C7.3a)");

        private static PartUnderResult PartUnder(World world, List<Fighter> near, double x, double z, double sole, Func<Fighter, bool> skip, double legLength) =>
            throw new NotPortedException("physics/footing.js partUnder (C7.3a)");

        /// <summary>footing.js treadOn(world, under, { mass, speed, weight, source, reason, by: { key: 'hoof', soft: false }, face }).</summary>
        private static TreadResult TreadOn(World world, PartUnderResult under, double mass, double speed, double weight, Fighter source, string reason, string byKey, bool bySoft, double face) =>
            throw new NotPortedException("physics/footing.js treadOn (C7.3a)");

        /// <summary>footing.js footingOn(under, { leg, velocity, legLength, mass, flattened }).</summary>
        private static FootingResult FootingOn(World world, PartUnderResult under, double[] leg, double[] velocity, double legLength, double mass, bool flattened) =>
            throw new NotPortedException("physics/footing.js footingOn (C7.3a)");

        // ---- placeholders: physics.js, contacts (C7.4a) -------------------------------------------------------------------------------------

        private static ClosestPoints ClosestBetween(double[] a, double[] b, double[] c, double[] d) => throw new NotPortedException("physics.js:8279 closestBetween (C7.4a)");

        private static double[] WholeVelocity(Fighter fighter) => throw new NotPortedException("physics.js:8769 wholeVelocity (C7.4a)");

        private static CrashMet CrashOf(double first, double second, double closing) => throw new NotPortedException("physics.js:8780 crashOf (C7.4a)");

        private static CrashParty FighterParty(Fighter fighter, string key) => throw new NotPortedException("physics.js:8811 fighterParty (C7.4a)");

        private static CrashMet CrashBetween(CrashParty first, CrashParty second, double[] normal, double closing) => throw new NotPortedException("physics.js:8823 crashBetween (C7.4a)");

        /// <summary>physics.js crashHarm(world, man, key, { impulse, mass, closing, energy, point, normal, source, hard, by: { key, soft }, face }).</summary>
        private static void CrashHarm(World world, Fighter man, string key, double impulse, double mass, double closing, double energy, double[] point, double[] normal, Fighter source,
            double hard, string byKey, bool bySoft, double face) => throw new NotPortedException("physics.js:8843 crashHarm (C7.4a)");

        private static double CrashHardness(double? blunt) => throw new NotPortedException("physics.js:8885 crashHardness (C7.4a)");

        private static double GroundBrace(Fighter fighter, double[] direction, bool set) => throw new NotPortedException("physics.js:8929 groundBrace (C7.4a)");

        private static CrashParty ShieldParty(Fighter fighter) => throw new NotPortedException("physics.js:9053 shieldParty (C7.4a)");

        /// <summary>physics.js shieldHarm(world, man, { crash, closing, at, normal, offCentre, source }).</summary>
        private static void ShieldHarm(World world, Fighter man, CrashMet crash, double closing, double[] at, double[] normal, double offCentre, Fighter source) =>
            throw new NotPortedException("physics.js:9065 shieldHarm (C7.4a)");

        private static double PoiseOf(Fighter fighter) => throw new NotPortedException("physics.js:9653 poiseOf (C7.4a)");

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

        // ---- placeholders: fieldworks.js, groundplan.js, stepover.js (C7.5d) ----------------------------------------------------------------
        // (HORSE_HURT, :1663: fieldworks.js and groundplan.js take jolt and harmHorse from here, `{ jolt, harm }`: passed at integration.)

        private static HorseMireResult HorseMire(World world, Horse horse) => throw new NotPortedException("physics/fieldworks.js horseMire (C7.5d)");

        private static double HorseBalks(World world, Horse horse) => throw new NotPortedException("physics/fieldworks.js horseBalks (C7.5d)");

        private static double HorseFounders(Horse horse, double? sunk) => throw new NotPortedException("physics/fieldworks.js:955 horseFounders (C7.5d)");

        private static void HorseOnWorks(World world, Horse horse, double[] before) => throw new NotPortedException("physics/fieldworks.js horseOnWorks (C7.5d)");

        private static void HorseOnSolids(World world, Horse horse) => throw new NotPortedException("physics/groundplan.js horseOnSolids (C7.5d)");

        private static double SteerOnGround(World world, Horse horse, double heading, double[] at, string corner) => throw new NotPortedException("physics/groundplan.js steerOnGround (C7.5d)");

        private static StepOverHorse StepOverHorseSpec() => throw new NotPortedException("physics/stepover.js STEPOVER.horse (C7.5d)");

        // ---- placeholders: pose.js (C6b.3) --------------------------------------------------------------------------------------------------

        private static double[] TwoBoneIK(double[] root, double[] end, double upper, double lower, double[] pole) => throw new NotPortedException("pose.js twoBoneIK (C6b.3)");

        private static double[] TiltToward(double[] v, double[] toward, double tilt) => throw new NotPortedException("pose.js tiltToward (C6b.3)");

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
