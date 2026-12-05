// Slice C7.3a's calls into code other slices own (unity/ENGINE-DESIGN.md: one slice's code, the rest placeholders until the lead joins
// them). Each placeholder throws NotPortedException naming its source and its owner; none returns a made-up value. Besides them:
//  - copies of pure helpers C7.3a's code calls on every path (point, toWorld, toLocal of C7.1's range; hostile of C7.3b's), to be
//    replaced by their owners' on the join;
//  - honest reads of fields the census never saw (so no C# field holds them): absent in every recorded world, falsy as JS reads them;
//  - CensusGap, for a write or read of a field the census has no place for: it throws.
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    /// <summary>crashOf's result (physics.js:8782): `{ reduced, impulse, energy }`.</summary>
    public sealed class CrashFound
    {
        public double Reduced;
        public double Impulse;
        public double Energy;
    }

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
        public static double[] Point(double[] array, int index) => new[] { array[index * 3], array[index * 3 + 1], array[index * 3 + 2] };

        /// <summary>toWorld(fighter, local) (physics.js:2815, C7.1): a point of his stance frame in the world.</summary>
        public static double[] ToWorld(Fighter fighter, double[] local)
        {
            double[] turned = Yaw.Rotate(local, fighter.Yaw);
            return new[] { fighter.Root[0] + turned[0], turned[1] + (fighter.Lift ?? 0), fighter.Root[1] + turned[2] };
        }

        /// <summary>toLocal(fighter, world) (physics.js:2820, C7.1): a world point in his stance frame.</summary>
        public static double[] ToLocal(Fighter fighter, double[] at) =>
            Yaw.Rotate(new[] { at[0] - fighter.Root[0], at[1] - (fighter.Lift ?? 0), at[2] - fighter.Root[1] }, -fighter.Yaw);

        /// <summary>hostile(first, second) (physics.js:3991, C7.3b): of different corners, neither grey.</summary>
        public static bool Hostile(Fighter first, Fighter second) => first.Corner != second.Corner && first.Corner != "grey" && second.Corner != "grey";

        // ---- Honest reads of fields the census never saw (absent: falsy) ----

        /// <summary>`fighter.intent.check` (physics.js:4160): never seen.</summary>
        public static bool IntentCheck(Fighter fighter) => false;

        /// <summary>`world.ear` (the audio log's listener, physics.js:4205, :5216): never set in a simulated world.</summary>
        public static bool Ear(World world) => false;

        /// <summary>`world.stage` (physics.js:5451, :5852): never seen.</summary>
        public static bool Stage(World world) => false;

        /// <summary>`fighter.walking` (physics.js:5492): never seen.</summary>
        public static bool Walking(Fighter fighter) => false;

        /// <summary>`fighter.mired?.byWater` (physics.js:5572): never seen.</summary>
        public static bool MiredByWater(Fighter fighter) => false;

        /// <summary>`fighter.brokenOpen` (physics.js:6396): never seen (0).</summary>
        public static double BrokenOpen(Fighter fighter) => 0;

        /// <summary>`fighter.diveRoll` (physics.js:6446, :6485): never seen.</summary>
        public static bool DiveRolling(Fighter fighter) => false;

        /// <summary>`fighter?.mount?.spec?.legs` (a robot dog, robotdogs.js; physics.js:4657, :4674): the census's horse spec has no `legs`.</summary>
        public static bool RobotMount(Fighter fighter) => false;

        // ---- Module constants of tables the world does not reach yet ----

        public static double StepoverLeapCrouch() => No<double>("physics/stepover.js STEPOVER.leap.crouch (C7.5d)");
        public static double StepoverLeapTuck() => No<double>("physics/stepover.js STEPOVER.leap.tuck (C7.5d)");
        public static double StepoverLeapSplit() => No<double>("physics/stepover.js STEPOVER.leap.split (C7.5d)");
        public static double NearMissHalt() => No<double>("physics/suppression.js:82 NEAR_MISS.halt (C7.5c)");
        public static double LaddersClimbHold() => No<double>("physics/ladders.js:43 LADDERS.climb.hold (C7.5d)");
        public static double FieldworksFaceReach() => No<double>("physics/fieldworks.js:61 FIELDWORKS.face.reach (C7.5d)");
        public static double FieldworksFaceDrop() => No<double>("physics/fieldworks.js:61 FIELDWORKS.face.drop (C7.5d)");
        public static bool TableDuelPoseBeat() => No<bool>("tableduel.js:61 TABLE_DUEL.poseBeat (C7.5e)");
        public static double SidestepStep() => No<double>("moves.js DEFENCES.sidestep.step (lead: the world reaches no Moves)");
        public static bool StyleChargeFours(string style) => No<bool>("moves.js STYLES[style].charge.fours (lead: the world reaches no Moves)");
        public static double BlowSide(MoveSpec spec) => No<double>("moves.js:2678 blowSide (lead: the world reaches no Moves)");

        // ---- physics.js, C7.1 making ----

        public static void ArmFighter(World world, Fighter fighter, string kind) => No("physics.js:310 armFighter (C7.1)");
        public static List<Weapon> HeldBlades(Fighter fighter) => No<List<Weapon>>("physics.js:444 heldBlades (C7.1)");
        public static string BladeForMain(Fighter fighter, MoveSpec spec) => No<string>("physics.js:452 bladeFor (C7.1)");
        public static object StrokeOf(Fighter fighter, Weapon weapon) => No<object>("physics.js:462 strokeOf (C7.1)");
        public static void FitToHands(World world, Fighter fighter) => No("physics.js:618 fitToHands (C7.1)");
        public static void ShakenLoose(World world, Fighter fighter) => No("physics.js:728 shakenLoose (C7.1)");
        public static void UpdatePickup(World world, Fighter fighter, double dt) => No("physics.js:919 updatePickup (C7.1)");
        public static ProtectionFound ProtectionAt(GearTraits gear, string key) => No<ProtectionFound>("physics.js:969 protectionAt (C7.1)");
        public static Fighter OpponentFor(World world, Fighter fighter) => No<Fighter>("physics.js:2828 opponentFor (C7.1)");
        public static double[] AimPoint(Fighter fighter, string at) => No<double[]>("physics.js:2856 aimPoint (C7.1)");

        // ---- physics.js, C7.3b intent ----

        public static void UpdateIntent(World world, Fighter fighter, double dt) => No("physics.js:3350 updateIntent (C7.3b)");
        public static bool OnKnees(Fighter fighter) => No<bool>("physics.js:3861 onKnees (C7.3b; fighter.kneel never seen by the census)");
        public static void StartCrawl(World world, Fighter fighter, string effect) => No("physics.js:3959 startCrawl (C7.3b)");
        public static bool LegBroken(Fighter fighter) => No<bool>("physics.js:3996 legBroken (C7.3b)");
        public static bool ProxyBeat(World world, Fighter fighter) => No<bool>("physics.js:6141 proxyBeat (C7.3b)");
        public static double ProxyEveryOf(Fighter fighter) => No<double>("physics.js:6149 proxyEveryOf (C7.3b)");
        public static void StepBrace(Fighter fighter, double dt) => No("physics/setpoint.js:98 stepBrace (C7.3b)");
        public static double BraceTurn(Fighter fighter, double change) => No<double>("physics/setpoint.js:128 braceTurn (C7.3b)");
        public static double ArtTurn(Punch punch) => No<double>("physics/arts.js:105 artTurn (C7.3b)");
        public static double? RangeDrive(Punch punch) => No<double?>("physics/arts.js:81 rangeDrive (C7.3b)");
        public static double? RetreatDrive(Punch punch) => No<double?>("physics/arts.js:116 retreatDrive (C7.3b)");
        public static void NoteGuard(World world, Fighter fighter) => No("physics/deflect.js:29 noteGuard (C7.3b)");

        // ---- physics.js, C7.2 solver ----

        public static Shares LimbShares(Fighter fighter) => No<Shares>("physics.js:6816 limbShares (C7.2)");
        public static bool Gone(Fighter fighter) => No<bool>("physics.js:7085 gone (C7.2)");
        public static void BreakJoint(World world, Fighter fighter, string joint) => No("physics.js:7362 breakJoint (C7.2)");
        public static void FightFromGround(World world, Fighter fighter) => No("physics.js:7418 fightFromGround (C7.2)");
        public static void LostToSea(World world, Fighter fighter) => No("physics.js:7521 lostToSea (C7.2)");
        public static double FloorUnder(Arena arena, double z, double x, double y) => No<double>("physics.js:7608 floorUnder (C7.2)");
        public static void OverTheEdge(World world, Fighter fighter) => No("physics.js:7626 overTheEdge (C7.2)");
        public static double DazedShare(Fighter fighter) => No<double>("physics.js:11489 dazedShare (C7.2)");
        public static bool Armoured(Fighter fighter) => No<bool>("physics.js:11496 armoured (C7.2)");
        public static double StaggerShare(Fighter fighter, double strength) => No<double>("physics.js:11504 staggerShare (C7.2)");
        public static void Stagger(World world, Fighter fighter, double severity) => No("physics.js:11513 stagger (C7.2)");

        // ---- physics.js, C7.4a contacts; press.js ----

        public static CrashFound CrashOf(double a, double b, double closing) => No<CrashFound>("physics.js:8780 crashOf (C7.4a)");
        public static bool LyingOnFloor(Fighter fighter, string key) => No<bool>("physics.js:8801 lyingOnFloor (C7.4a)");
        public static SimEvent CrashHarm(World world, Fighter victim, string key, double impulse, double mass, double closing, double energy, double[] point, double[] normal,
            Fighter source, double hard, string by, double? face, double? reduced) => No<SimEvent>("physics.js:8843 crashHarm (C7.4a)");
        public static double CrashHardness(double? blunt) => No<double>("physics.js:8885 crashHardness (C7.4a)");
        public static void PushCrash(World world, Fighter fighter, List<double[]> shares, double[] way, double impulse, double spin) => No("physics.js:8908 pushCrash (C7.4a)");
        public static double StruckMassOf(Fighter fighter, string key) => No<double>("physics.js:9220 struckMassOf (C7.4a)");
        public static double PoiseOf(Fighter fighter) => No<double>("physics.js:9653 poiseOf (C7.4a)");
        public static void SetDrive(Config config, Fighter fighter, double[] wanted, double footwork) => No("physics/press.js:221 setDrive (C7.4a)");
        public static void BlockStep(Fighter fighter, double[] wanted, double[] forward) => No("physics/press.js:239 blockStep (C7.4a)");
        public static bool Carried(Fighter fighter) => No<bool>("physics/press.js:259 carried (C7.4a)");

        // ---- physics.js, C7.4b wounds ----

        public static bool StaggerInstead(World world, Fighter fighter, double severity) => No<bool>("physics.js:11573 staggerInstead (C7.4b)");
        public static void AddDamage(Fighter fighter, string key, double amount, bool counted) => No("physics.js:11694 addDamage (C7.4b)");
        public static void DrainInjury(Fighter fighter, double dt) => No("physics.js:11732 drainInjury (C7.4b)");
        public static void SufferInjuries(World world, Fighter fighter) => No("physics.js:11794 sufferInjuries (C7.4b)");
        public static double LegCapacity() => No<double>("physics.js:11815 legCapacity (C7.4b)");
        public static double CollapseAt() => No<double>("physics.js:11826 collapseAt (C7.4b)");
        public static double DeathAt() => No<double>("physics.js:11831 deathAt (C7.4b)");
        public static void KnockOut(World world, Fighter fighter, SimEvent hit, string effect, string kind) => No("physics.js:11885 knockOut (C7.4b)");
        public static void TrackHandSpeed(Fighter fighter) => No("physics.js:11921 trackHandSpeed (C7.4b)");
        public static double StepVessels(Fighter fighter, double dt) => No<double>("maiming.js:128 stepVessels (C7.4b)");

        // ---- C7.1 seams: jump.js and overdraft.js are ported, the engine's Fighter does not implement their fighter yet ----

        public static JumpModel JumpOf(Config config, Fighter fighter, Sided<double> legs, double strength) => No<JumpModel>("physics/jump.js:59 jumpOf (C7.1: Fighter as IJumpFighter)");
        public static JumpLandingResult JumpLanding(Config config, Fighter fighter, double speed, Sided<double> legs, double strength) => No<JumpLandingResult>("physics/jump.js:79 jumpLanding (C7.1: Fighter as IJumpFighter)");
        public static string JumpBlocked(Fighter fighter, double time) => No<string>("physics/jump.js:118 jumpBlocked (C7.1: Fighter as IJumpFighter)");
        public static void DrawStamina(Config config, Fighter fighter, double amount) => No("physics/overdraft.js:35 drawStamina (C7.1: Fighter as IOverdraftFighter)");
        public static bool Overdraws(Fighter fighter) => No<bool>("physics/overdraft.js:12 overdraws (C7.1: Fighter as IOverdraftFighter)");

        // ---- C6b.3 body and pose; outfits on the body's inputs ----

        public static double RestArmAngle(BodyModel body) => No<double>("pose.js:78 restArmAngle (C6b.3)");
        public static Head OutfitHead(World world, BodyModel body) => No<Head>("outfits.js:3829 outfitOf(inputs).look.head (C6b.3: BodyInputs as IOutfitInputs)");
        public static string HelmetNameOf(World world, BodyModel body) => No<string>("outfits.js:4323 helmetNameOf (C6b.3: BodyInputs as IOutfitInputs)");
        public static void BareHead(World world, BodyModel body) => No("physics.js:7826-7830 the bare-headed inputs and outfits.js:4426 gearTraits (C6b.3: BodyInputs as IOutfitInputs)");

        // ---- C7.5a down and up: rising, diveroll, grappling, quadruped, afflictions ----

        public static bool RestedToRise(Fighter fighter, double dt) => No<bool>("physics/rising.js:42 restedToRise (C7.5a)");
        public static RiseForcesFound RiseForces(Fighter fighter, double strength) => No<RiseForcesFound>("physics/rising.js:61 riseForces (C7.5a)");
        public static double RiseMarginStand(Fighter fighter, double recovering) => No<double>("physics/rising.js:76 riseMargins (C7.5a)");
        public static void BeginRise(Fighter fighter, bool fromKnees) => No("physics/rising.js:119 beginRise (C7.5a)");
        public static string UpdateRise(Fighter fighter, double dt) => No<string>("physics/rising.js:385 updateRise (C7.5a)");
        public static Wobble StandWobble(Fighter fighter) => No<Wobble>("physics/rising.js:475 standWobble (C7.5a)");
        public static bool WantsDiveRoll(World world, Fighter fighter, Fighter striker) => No<bool>("physics/diveroll.js:520 wantsDiveRoll (C7.5a)");
        public static bool StartDiveRoll(World world, Fighter fighter, bool landing, string effect) => No<bool>("physics/diveroll.js:541 startDiveRoll (C7.5a)");
        public static void UpdateDiveRoll(World world, Fighter fighter, double dt) => No("physics/diveroll.js:619 updateDiveRoll (C7.5a)");
        public static double GrappleEdge(Fighter holder, Fighter held) => No<double>("physics/grappling.js:25 grappleEdge (C7.5a)");
        public static List<Fighter> PinnedBy(World world, Fighter fighter) => No<List<Fighter>>("physics/grappling.js:205 pinnedBy (C7.5a)");
        public static bool NeckLow(Fighter fighter) => No<bool>("physics/grappling.js:209 neckLow (C7.5a)");
        public static void CountPin(World world, Fighter fighter, double dt) => No("physics/grappling.js:264 countPin (C7.5a)");
        public static bool QuadBearing(Fighter fighter) => No<bool>("physics/quadruped.js:144 quadBearing (C7.5a)");
        public static double? QuadRunSpeed(Fighter fighter, bool sprint) => No<double?>("physics/quadruped.js:157 quadRunSpeed (C7.5a)");
        public static QuadRushFound QuadRush(Fighter fighter) => No<QuadRushFound>("physics/quadruped.js:165 quadRush (C7.5a)");
        public static double[] HandsBase(Fighter fighter) => No<double[]>("physics/quadruped.js:313 handsBase (C7.5a)");
        public static double NauseaRecovery(Fighter fighter) => No<double>("physics/afflictions.js:165 nauseaRecovery (C7.5a)");
        public static double RecoverUnder(Fighter fighter, double amount) => No<double>("physics/afflictions.js:168 recoverUnder (C7.5a)");
        public static void StepNausea(World world, Fighter fighter, double dt) => No("physics/afflictions.js:174 stepNausea (C7.5a)");
        public static double ColdStrength(Fighter fighter) => No<double>("physics/afflictions.js:230 coldStrength (C7.5a)");
        public static double TissueInsulation(BodyModel body, double area) => No<double>("physics/afflictions.js:261 tissueInsulation (C7.5a)");
        public static void StepCold(World world, Fighter fighter, Kit kit, double made, double dry, double dt) => No("physics/afflictions.js:289 stepCold (C7.5a)");
        public static bool FrozenToDeath(Fighter fighter) => No<bool>("physics/afflictions.js:327 frozenToDeath (C7.5a)");

        // ---- C7.5b horse ----

        public static bool MountJump(World world, Horse robot) => No<bool>("physics/mounted.js:550 mountJump (C7.5b)");
        public static JumpTry MountJumpNow(World world, Fighter fighter) => No<JumpTry>("physics.js:4657 mountJumpOf, mountJumpBlocked (physics/mounted.js, C7.5b)");
        public static void RiderFacing(Fighter fighter, double[] at, double dt) => No("physics/mounted.js:1070 riderFacing (C7.5b)");
        public static void GoalFromFootwork(World world, Fighter fighter, double dt) => No("physics/mounted.js:1101 goalFromFootwork (C7.5b)");
        public static void KeepSeat(World world, Fighter fighter) => No("physics/mounted.js:1150 keepSeat (C7.5b)");

        // ---- C7.5c shot ----

        public static void Reload(World world, Fighter fighter, double dt) => No("physics/ranged.js:938 reload (C7.5c)");
        public static void StepThrow(World world, Fighter fighter, double dt) => No("physics/throwable.js:94 stepThrow (C7.5c)");
        public static void StepPistol(World world, Fighter fighter, double dt) => No("physics/beltpistol.js:110 stepPistol (C7.5c)");
        public static double FlinchShare(Fighter fighter) => No<double>("physics/suppression.js:200 flinchShare (C7.5c)");
        public static double? WhipDrive(World world, Fighter fighter) => No<double?>("physics/whip.js:136 whipDrive (C7.5c)");

        // ---- C7.5d field ----

        public static object WorksOf(Arena arena) => No<object>("physics/fieldworks.js:218 worksOf (C7.5d)");
        public static double ReliefAt(object works, double x, double z) => No<double>("physics/fieldworks.js:395 reliefAt (C7.5d)");
        public static double FaceBetween(object works, double[] from, double[] to) => No<double>("physics/fieldworks.js:426 faceBetween (C7.5d)");
        public static double SpentPace(Fighter fighter, double sunk, double recovery) => No<double>("physics/fieldworks.js:632 spentPace (C7.5d)");
        public static double[] StepOnWorks(object works, Fighter fighter, double[] wanted, World world) => No<double[]>("physics/fieldworks.js:650 stepOnWorks (C7.5d)");
        public static void KeepRootOff(object works, Fighter fighter, World world) => No("physics/fieldworks.js:784 keepRootOff (C7.5d)");
        public static bool ClimbLadder(World world, Fighter fighter, double dt) => No<bool>("physics/ladders.js:428 climbLadder (C7.5d)");
        public static double[] WayOnFoot(World world, Fighter fighter, double[] to, Fighter opponent) => No<double[]>("physics/groundplan.js:341 wayOnFoot (C7.5d)");
        public static void PlanCrossing(World world, Fighter fighter, double dt, List<double> near) => No("physics/stepover.js:245 planCrossing (C7.5d)");
        public static Clear ClearStep(Fighter fighter, double[] from, double[] to, double stride) => No<Clear>("physics/stepover.js:350 clearStep (C7.5d)");
        public static double ClearHeight(Clear clear, double t) => No<double>("physics/stepover.js:382 clearHeight (C7.5d)");
        public static double[] BrushKeepsOff(World world, Fighter fighter, double[] wanted) => No<double[]>("physics/brush.js:170 brushKeepsOff (C7.5d)");

        // ---- C7.5e table duel ----

        public static bool TableOn(World world) => No<bool>("tableduel.js:67 tableOn (C7.5e)");

        // ---- The audio log (never reached: world.ear is never set in a simulated world) ----

        public static void SoundStep(World world, Fighter fighter, string side, double[] at, double speed) => No("audio/log.js:235 soundStep");
        public static void SoundDown(World world, Fighter fighter, string kind, int particle, double speed) => No("audio/log.js:225 soundDown");
        public static void TrackSwing(World world, Fighter fighter, Weapon weapon, object stroke) => No("audio/log.js:253 trackSwing");
        public static void TrackPunchSwing(World world, Fighter fighter) => No("audio/log.js:286 trackPunchSwing");
    }
}
