// Slice C7.3a's calls into code other slices own (unity/ENGINE-DESIGN.md: one slice's code, the rest placeholders until the lead joins
// them). Each placeholder throws NotPortedException naming its source and its owner; none returns a made-up value. Besides them:
//  - copies of pure helpers C7.3a's code calls on every path (point, toWorld, toLocal of C7.1's range; hostile of C7.3b's), to be
//    replaced by their owners' on the join;
//  - reads of fields the census once lacked (E4a typed them), truthy as JS reads them;
//  - CensusGap, for a write or read of a field the census has no place for: it throws.
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    /// <summary>riseForces' result (physics/rising.js:61) as footing.js reads it: the arms' and legs' push (N) and the weight they bear.</summary>
    public sealed class RiseForcesFound
    {
        public double ArmL;
        public double ArmR;
        public double LegL;
        public double LegR;
        public double Weight;
    }

    /// <summary>quadRush's result (physics/quadruped.js:165): a gallop's speed (m/s) and acceleration (m/s²).</summary>
    public sealed class QuadRushFound
    {
        public double Speed;
        public double Accel;
    }

    /// <summary>protectionAt's result (physics.js:969) as the kick reads it: the blunt guard over the place.</summary>
    public sealed class ProtectionFound
    {
        public double? Blunt;
    }

    internal static class RootsFeetPlaceholders
    {
        private static T No<T>(string site) => throw new NotPortedException(site);

        private static void No(string site) => throw new NotPortedException(site);

        /// <summary>A field the census has no place for, written or read: thrown, naming it and the site (E4 census key logs).</summary>
        public static T CensusGap<T>(string field, string site) => throw new NotPortedException(site + ": " + field + " (census: never seen)");

        // ---- Copies of pure helpers (replaced by their owners' on the join) ----

        /// <summary>point(array, index) (physics.js:2801, C7.1): particle `index` of a flat array, a new [x, y, z].</summary>
        public static double[] Point(double[] array, int index) => Fighters.Point(array, index);

        /// <summary>toWorld(fighter, local) (physics.js:2815, C7.1): a point of his stance frame in the world.</summary>
        public static double[] ToWorld(Fighter fighter, double[] local) => Fighters.ToWorld(fighter, local);

        /// <summary>toLocal(fighter, world) (physics.js:2820, C7.1): a world point in his stance frame.</summary>
        public static double[] ToLocal(Fighter fighter, double[] at) => Fighters.ToLocal(fighter, at);

        /// <summary>hostile(first, second) (physics.js:3991, C7.3b's IntentFns.Hostile since A8a): of different corners, neither grey.</summary>
        public static bool Hostile(Fighter first, Fighter second) => IntentFns.Hostile(first, second);

        // ---- Reads of fields the census once lacked (E4a typed them), truthy as JS reads them ----

        /// <summary>`fighter.intent.check` (physics.js:4160).</summary>
        public static bool IntentCheck(Fighter fighter) => fighter.Intent.Check == true;

        /// <summary>`world.ear` (the audio log's listener, physics.js:4205, :5216).</summary>
        public static bool Ear(World world) => world.Ear != null;

        /// <summary>`world.stage` (physics.js:5451, :5852).</summary>
        public static bool Stage(World world) => world.Stage != null;

        /// <summary>`fighter.walking` (physics.js:5492).</summary>
        public static bool Walking(Fighter fighter) => fighter.Walking == true;

        /// <summary>`fighter.mired?.byWater` (physics.js:5572).</summary>
        public static bool MiredByWater(Fighter fighter) => fighter.Mired?.ByWater == true;

        /// <summary>`fighter.brokenOpen` (physics.js:6396), 0 where undefined (read only as `> 0`).</summary>
        public static double BrokenOpen(Fighter fighter) => fighter.BrokenOpen ?? 0;

        /// <summary>`fighter.diveRoll` (physics.js:6446, :6485), truthy.</summary>
        public static bool DiveRolling(Fighter fighter) => fighter.DiveRoll != null;

        /// <summary>`fighter?.mount?.spec?.legs` (a robot dog, robotdogs.js; physics.js:4657, :4674): a horse's breed has no `legs`.</summary>
        public static bool RobotMount(Fighter fighter) => (fighter?.Mount?.Spec as RobotDog)?.Legs != null;

        // ---- Module constants of tables the world does not reach yet ----

        public static double StepoverLeapCrouch() => StepOverSpec.Leap.Crouch;
        public static double StepoverLeapTuck() => StepOverSpec.Leap.Tuck;
        public static double StepoverLeapSplit() => StepOverSpec.Leap.Split;
        public static double LaddersClimbHold() => LaddersSpec.Climb.Hold;
        public static double FieldworksFaceReach() => FieldWorksSpec.Face.Reach;
        public static double FieldworksFaceDrop() => FieldWorksSpec.Face.Drop;
        /// <summary>`DEFENCES.sidestep.step` (moves.js; Tables.Moves since C7.5e): a value read by key, no identity asked.</summary>
        public static double SidestepStep(Tables t) => t.Moves.Defences["sidestep"].Step ?? double.NaN;
        public static bool StyleChargeFours(string style) => No<bool>("moves.js STYLES[style].charge.fours (lead: the world reaches no Moves)");
        /// <summary>moves.js:2678 blowSide (Tables.Moves.BlowSide since C7.5e).</summary>
        public static double BlowSide(Tables t, MoveSpec spec) => t.Moves.BlowSide(spec);

        // ---- physics.js, C7.1 making ----

        /// <summary>armFighter(fighter, kind, { random: world.random }) (physics.js:310; C7.1, Arms.cs).</summary>
        public static void ArmFighter(World world, Fighter fighter, string kind) => Arms.ArmFighter(world.Tables, world.Memo, fighter, kind, world.Rng);
        public static List<Weapon> HeldBlades(Fighter fighter) => No<List<Weapon>>("physics.js:444 heldBlades (C7.1)");
        public static string BladeForMain(Fighter fighter, MoveSpec spec) => No<string>("physics.js:452 bladeFor (C7.1)");
        public static object StrokeOf(Fighter fighter, Weapon weapon) => No<object>("physics.js:462 strokeOf (C7.1)");
        public static void FitToHands(World world, Fighter fighter) => No("physics.js:618 fitToHands (C7.1)");
        public static void ShakenLoose(World world, Fighter fighter) => No("physics.js:728 shakenLoose (C7.1)");
        public static void UpdatePickup(World world, Fighter fighter, double dt) => No("physics.js:919 updatePickup (C7.1)");
        public static ProtectionFound ProtectionAt(GearTraits gear, string key) => No<ProtectionFound>("physics.js:969 protectionAt (C7.1)");
        public static Fighter OpponentFor(World world, Fighter fighter) => No<Fighter>("physics.js:2828 opponentFor (C7.1)");
        public static double[] AimPoint(Fighter fighter, string at) => No<double[]>("physics.js:2856 aimPoint (C7.1)");

        // ---- physics.js, C7.3b intent (IntentFns, Arts, SetPoint, Deflect since A8a; `world` only for its tables where the source has none) ----

        public static void UpdateIntent(World world, Fighter fighter, double dt) => IntentFns.UpdateIntent(world, fighter, dt);
        /// <summary>physics.js:3861 onKnees: `fighter.kneel`, a key the census never saw, is read as absent there (D19, IntentStandInTests).</summary>
        public static bool OnKnees(Fighter fighter) => IntentFns.OnKnees(fighter);
        /// <summary>physics.js:3959 startCrawl(world, fighter, reason): `keep` its default (false); the source's two callers here drop its answer.</summary>
        public static void StartCrawl(World world, Fighter fighter, string effect) => IntentFns.StartCrawl(world, fighter, effect);
        public static bool LegBroken(World world, Fighter fighter) => IntentFns.LegBroken(world, fighter);
        public static bool ProxyBeat(World world, Fighter fighter) => IntentFns.ProxyBeat(world, fighter);
        public static double ProxyEveryOf(World world, Fighter fighter) => IntentFns.ProxyEveryOf(world, fighter);
        public static void StepBrace(World world, Fighter fighter, double dt) => SetPoint.StepBrace(world, fighter, dt);
        public static double BraceTurn(World world, Fighter fighter, double change) => SetPoint.BraceTurn(world, fighter, change);
        public static double ArtTurn(Punch punch) => Arts.ArtTurn(punch);
        public static double? RangeDrive(Punch punch) => Arts.RangeDrive(punch);
        public static double? RetreatDrive(Punch punch) => Arts.RetreatDrive(punch);
        public static void NoteGuard(World world, Fighter fighter) => Deflect.NoteGuard(world, fighter);

        // ---- physics.js, C7.4b wounds ----

        public static bool StaggerInstead(World world, Fighter fighter, double severity) => Wounding.StaggerInstead(world, fighter, severity, null);
        public static void AddDamage(Tables t, Fighter fighter, string key, double amount, bool counted) => Wounding.AddDamage(t, fighter, key, amount, counted);
        public static void DrainInjury(Tables t, Fighter fighter, double dt) => Wounding.DrainInjury(t, fighter, dt);
        public static void SufferInjuries(World world, Fighter fighter) => Wounding.SufferInjuries(world, fighter);
        public static double LegCapacity(Tables t) => Wounding.LegCapacity(t);
        public static double CollapseAt(Tables t) => Wounding.CollapseAt(t);
        public static double DeathAt(Tables t) => Wounding.DeathAt(t);
        public static void KnockOut(World world, Fighter fighter, SimEvent hit, string effect, string kind) => Wounding.KnockOut(world, fighter, hit, effect, kind);
        public static void TrackHandSpeed(Fighter fighter) => Wounding.TrackHandSpeed(fighter);
        public static double StepVessels(Fighter fighter, double dt) => No<double>("maiming.js:128 stepVessels (C7.4b)");

        // ---- C7.1 seams: jump.js and overdraft.js are ported, the engine's Fighter does not implement their fighter yet ----

        public static JumpModel JumpOf(Config config, Fighter fighter, Sided<double> legs, double strength) => No<JumpModel>("physics/jump.js:59 jumpOf (C7.1: Fighter as IJumpFighter)");
        public static JumpLandingResult JumpLanding(Config config, Fighter fighter, double speed, Sided<double> legs, double strength) => No<JumpLandingResult>("physics/jump.js:79 jumpLanding (C7.1: Fighter as IJumpFighter)");
        public static string JumpBlocked(Fighter fighter, double time) => No<string>("physics/jump.js:118 jumpBlocked (C7.1: Fighter as IJumpFighter)");
        // (overdraft.js over C7.3b's Fighter as IOverdraftFighter, IntentFns.StaminaOf and IntentFns.Overdraws, since A8a.)
        public static void DrawStamina(Config config, Fighter fighter, double amount) => Overdraft.DrawStamina(config, new IntentFns.StaminaOf(fighter), amount);
        public static bool Overdraws(Fighter fighter) => IntentFns.Overdraws(fighter);

        // ---- C6b.3 body and pose; outfits on the body's inputs ----

        public static double RestArmAngle(Tables t, BodyModel body) => Pose.RestArmAngle(t, body);
        public static Head OutfitHead(World world, BodyModel body) => No<Head>("outfits.js:3829 outfitOf(inputs).look.head (C6b.3: BodyInputs as IOutfitInputs)");
        public static string HelmetNameOf(World world, BodyModel body) => No<string>("outfits.js:4323 helmetNameOf (C6b.3: BodyInputs as IOutfitInputs)");
        public static void BareHead(World world, BodyModel body) => No("physics.js:7826-7830 the bare-headed inputs and outfits.js:4426 gearTraits (C6b.3: BodyInputs as IOutfitInputs)");

        // ---- C7.5a down and up: rising, diveroll, grappling, quadruped, afflictions ----

        public static bool RestedToRise(Tables t, Fighter fighter, double dt) => Rising.RestedToRise(t, fighter, dt);
        public static RiseForcesFound RiseForces(World world, Fighter fighter, double strength)
        {
            RiseForces forces = Rising.RiseForces(world, fighter, strength);
            return new RiseForcesFound { ArmL = forces.Arm.L, ArmR = forces.Arm.R, LegL = forces.Leg.L, LegR = forces.Leg.R, Weight = forces.Weight };
        }
        public static double RiseMarginStand(World world, Fighter fighter, double recovering) => Rising.RiseMargins(world, fighter, recovering).Stand;
        public static void BeginRise(World world, Fighter fighter, bool fromKnees) => Rising.BeginRise(world, fighter, fromKnees);
        public static string UpdateRise(World world, Fighter fighter, double dt) => Rising.UpdateRise(world, fighter, dt);
        public static Wobble StandWobble(Tables t, Fighter fighter) => Rising.StandWobble(t, fighter);
        public static bool WantsDiveRoll(World world, Fighter fighter, Fighter striker) => DiveRoll.WantsDiveRoll(world, fighter, striker);
        /// <summary>diveroll.js:541 startDiveRoll(world, fighter, { gathered, reason }) (physics.js:4737, :5023: `landing` is `gathered`; `aside` its default 0).</summary>
        public static bool StartDiveRoll(World world, Fighter fighter, bool landing, string effect) => DiveRoll.StartDiveRoll(world, fighter, landing, 0, effect);
        public static void UpdateDiveRoll(World world, Fighter fighter, double dt) => DiveRoll.UpdateDiveRoll(world, fighter, dt);
        public static double GrappleEdge(Tables t, Fighter holder, Fighter held) => Grappling.GrappleEdge(t, holder, held);
        public static List<Fighter> PinnedBy(World world, Fighter fighter) => Grappling.PinnedBy(world, fighter);
        public static bool NeckLow(Tables t, Fighter fighter) => Grappling.NeckLow(t, fighter);
        public static void CountPin(World world, Fighter fighter, double dt) => Grappling.CountPin(world, fighter, dt);
        public static bool QuadBearing(Fighter fighter) => Quadruped.QuadBearing(fighter);
        public static double? QuadRunSpeed(World world, Fighter fighter, bool sprint) => Quadruped.QuadRunSpeed(world, fighter, sprint);
        public static QuadRushFound QuadRush(World world, Fighter fighter)
        {
            QuadCharge rush = Quadruped.QuadRush(world, fighter);
            return rush == null ? null : new QuadRushFound { Speed = rush.Speed, Accel = rush.Accel };
        }
        public static double[] HandsBase(Fighter fighter) => Quadruped.HandsBase(fighter);
        public static double NauseaRecovery(Fighter fighter) => Afflictions.NauseaRecovery(fighter);
        public static double RecoverUnder(Fighter fighter, double amount) => Afflictions.RecoverUnder(fighter, amount);
        public static void StepNausea(World world, Fighter fighter, double dt) => Afflictions.StepNausea(world, fighter, dt);
        public static void StepCold(World world, Fighter fighter, Kit kit, double made, double dry, double dt) => Afflictions.StepCold(world, fighter, kit, made, dry, dt);
        public static bool FrozenToDeath(Fighter fighter) => Afflictions.FrozenToDeath(fighter);

        // ---- C7.5b horse: a robot's jump spread into jumpNow's answer ----

        /// <summary>
        /// jumpNow on a robot dog's back (physics.js:4657): `{ ...mountJumpOf(world, fighter.mount), blocked }`. mountJumpOf and mountJumpBlocked are
        /// ported (Mounted, C7.5b), but their model is a robot's `{ v, stroke, push, height, reach }`, and JumpTry, the answer this returns, holds a
        /// man's (no stroke, no reach): a spread C# cannot make without a type for the robot's answer. Unreachable while RobotMount is false (E4).
        /// </summary>
        public static JumpTry MountJumpNow(World world, Fighter fighter) => No<JumpTry>("physics.js:4657 jumpNow's robot answer: mountJumpOf's { stroke, reach } have no place in JumpTry (C7.3a type; robot keys: E4)");

        // (C7.5c's reload, stepThrow, stepPistol, flinchShare, whipDrive and NEAR_MISS.halt, and C7.5a's coldStrength and tissueInsulation,
        // are called directly since I1a pass b.)

        // ---- C7.5d field ----

        public static GridWorks WorksOf(World world) => FieldWorks.WorksOf(world.Memo, world.Arena);
        public static double ReliefAt(GridWorks works, double x, double z) => FieldWorks.ReliefAt(works, x, z);
        public static double FaceBetween(GridWorks works, double[] from, double[] to) => FieldWorks.FaceBetween(works, from, to);
        public static double SpentPace(Config config, Fighter fighter, double sunk, double recovery) => FieldWorks.SpentPace(config, fighter, sunk, recovery);
        public static double[] StepOnWorks(GridWorks works, Fighter fighter, double[] wanted, World world) => FieldWorks.StepOnWorks(works, fighter, wanted, world);
        public static void KeepRootOff(GridWorks works, Fighter fighter, World world) => FieldWorks.KeepRootOff(works, fighter, world);
        public static bool ClimbLadder(World world, Fighter fighter, double dt) => Ladders.ClimbLadder(world, fighter, dt);
        public static double[] WayOnFoot(World world, Fighter fighter, double[] to, Fighter opponent) => GroundPlanFns.WayOnFoot(world, fighter, to, opponent);
        public static void PlanCrossing(World world, Fighter fighter, double dt, List<double> near) => No("physics/stepover.js:245 planCrossing (C7.5d)");
        public static Clear ClearStep(Fighter fighter, double[] from, double[] to, double stride) => StepOver.ClearStep(fighter, from, to, stride);
        public static double ClearHeight(Clear clear, double t) => StepOver.ClearHeight(clear, t);
        public static double[] BrushKeepsOff(World world, Fighter fighter, double[] wanted) => Brush.BrushKeepsOff(world, fighter, wanted);

        // ---- The audio log (never reached: world.ear is never set in a simulated world) ----

        public static void SoundStep(World world, Fighter fighter, string side, double[] at, double speed) => No("audio/log.js:235 soundStep");
        public static void SoundDown(World world, Fighter fighter, string kind, int particle, double speed) => No("audio/log.js:225 soundDown");
        public static void TrackSwing(World world, Fighter fighter, Weapon weapon, object stroke) => No("audio/log.js:253 trackSwing");
        public static void TrackPunchSwing(World world, Fighter fighter) => No("audio/log.js:286 trackPunchSwing");
    }
}
