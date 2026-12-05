// Slice C7.4a's calls into lines other slices port (C7-COMMON: "a private placeholder in your own file"). Each throws
// NotPortedException naming the source site and the owning slice; the lead swaps them for the real calls at integration.
// Never skipped, never a made-up value. The few that are not placeholders say why (a key no World can hold, a table C# has).
//
// The stand-in types below (PartProtection, Fists, BluntMeets, GuardGiven) are the fields this slice reads off what an unported
// function returns; the slice that ports the function settles its type (they are not census kinds: nothing stores them).
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    /// <summary>protectionAt's result (physics.js:969, C7.1): the guard over a part, `{ blunt, cut, pierce, deflects, stuff, ... }`. The fields read here.</summary>
    public sealed class PartProtection
    {
        public double? Blunt;
        public double? Cut;
        public bool? Deflects;
    }

    /// <summary>fistsOf's result (physics.js:2288, C7.1): WORLD.fists.gloved or WORLD.fists.bare (two config classes of one shape).</summary>
    public sealed class Fists
    {
        public double Radius;
        public double ContactSeconds;
        public double HandFracture;
        public double CutForce;
    }

    /// <summary>physics/blunt.js bluntPart's `{ depth, stretch, pad, toll, size }` and guardMeets' (with `region`, `edge`): what a blow meets on a part.</summary>
    public sealed class BluntMeets
    {
        public double Depth;
        public double Stretch;
        public double Pad;
        public double Toll;
        public double Size;
        /// <summary>guardMeets' `region` ('part', 'hand', 'forearm'); null (undefined) from bluntPart.</summary>
        public string Region;
        public double Edge;
    }

    /// <summary>physics/blunt.js:199 guardGives' `{ through, holds, taken }`.</summary>
    public sealed class GuardGiven
    {
        public double Through;
        public double Holds;
        public double Taken;
    }

    public static partial class Contacts
    {
        // ---- C7.1 making (physics.js:140-296, :298-1906, :2109-2945) ----
        private static double[] Point(double[] array, int index) => throw new NotPortedException("physics.js:2801 point (C7.1)");
        private static List<Weapon> HeldBlades(Fighter fighter) => throw new NotPortedException("physics.js:444 heldBlades (C7.1)");
        private static Punch StrokeOf(Fighter fighter, Weapon weapon) => throw new NotPortedException("physics.js:462 strokeOf (C7.1)");
        private static Fists FistsOf(World world, BodyModel body) => throw new NotPortedException("physics.js:2288 fistsOf (C7.1)");
        private static PartProtection ProtectionAt(GearTraits gear, string capsuleKey) => throw new NotPortedException("physics.js:969 protectionAt (C7.1)");
        private static void DropShield(World world, Fighter fighter, string reason, double[] push) => throw new NotPortedException("physics.js:760 dropShield (C7.1)");
        private static void StrainGrip(World world, Fighter fighter, double impulse, double[] push, Weapon weapon) => throw new NotPortedException("physics.js:1213 strainGrip (C7.1)");
        // outfits.js:4543 glovedFists(body.inputs): C6b.2's Outfits.GlovedFists reads an IOutfitInputs, which BodyInputs does not implement yet.
        private static bool GlovedFists(World world, BodyModel body) => throw new NotPortedException("outfits.js:4543 glovedFists of body.inputs (C7.1: BodyInputs as IOutfitInputs)");
        // overdraft.js:52 takeWind: C3a's Overdraft.TakeWind reads an IOverdraftFighter, which Fighter does not implement yet.
        private static void TakeWind(Fighter fighter, double demand, bool push) => throw new NotPortedException("physics/overdraft.js:52 takeWind of a Fighter (C7.1: Fighter as IOverdraftFighter)");

        // ---- C7.2 solver (physics.js:1907-2108, :6590-7766, :11418-~11520) ----
        private static ShieldDisc ShieldDisc(Fighter fighter) => throw new NotPortedException("physics.js:2081 shieldDisc (C7.2)");
        private static void BreakJoint(World world, Fighter fighter, string joint, string segment) => throw new NotPortedException("physics.js:7362 breakJoint (C7.2)");
        private static double FloorUnder(Arena arena, double z, double x, double y) => throw new NotPortedException("physics.js:7608 floorUnder (C7.2)");
        private static double HarmShare(Fighter attacker, Fighter defender, MoveSpec spec, string struckKey) => throw new NotPortedException("physics.js:7740 harmShare (C7.2)");
        private static bool Blindside(Fighter defender, Fighter attacker) => throw new NotPortedException("physics.js:7748 blindside (C7.2)");
        private static void ApplyHeadDamage(World world, Fighter defender, SimEvent simEvent) => throw new NotPortedException("physics.js:11452 applyHeadDamage (C7.2)");
        private static double StaggerShare(Fighter fighter, double floor) => throw new NotPortedException("physics.js:11504 staggerShare (C7.2)");
        private static void Stagger(World world, Fighter fighter, double severity, SimEvent simEvent) => throw new NotPortedException("physics.js:11513 stagger (C7.2)");

        // ---- C7.3a roots, timers, feet (physics.js:4139-5060, :5304-5417, :5429-5880, :6204-6590, :7766-7972; footing.js) ----
        private static List<CapsuleCacheList> Capsules(Fighter fighter) => throw new NotPortedException("physics.js:7897 capsules (C7.3a)");
        private static List<CapsuleCacheList> BladeCapsules(Fighter fighter) => throw new NotPortedException("physics.js:7918 bladeCapsules (C7.3a)");
        private static double[][] CapsuleEnds(Fighter fighter, CapsuleCacheList capsule) => throw new NotPortedException("physics.js:7954 capsuleEnds (C7.3a)");
        // (The shoulders' capsule is the census's Shoulders, not a CapsuleCacheList: the same call on the other kind.)
        private static double[][] CapsuleEnds(Fighter fighter, Shoulders capsule) => throw new NotPortedException("physics.js:7954 capsuleEnds of the shoulders (C7.3a)");
        private static double GapToSegment(double px, double py, double pz, double ax, double ay, double az, double bx, double by, double bz) => throw new NotPortedException("physics.js:7961 gapToSegment (C7.3a)");
        private static FloorGrid FloorGrid() => throw new NotPortedException("physics.js:6274 floorGrid (C7.3a)");
        private static FloorGrid FillGrid(FloorGrid grid, List<Fighter> fighters, double cell) => throw new NotPortedException("physics.js:6279 fillGrid (C7.3a)");
        private static List<double> GridNear(FloorGrid grid, int index, List<double> found) => throw new NotPortedException("physics.js:6326 gridNear (C7.3a)");
        private static void KnockOff(World world, Fighter fighter, SimEvent simEvent) => throw new NotPortedException("physics.js:7766 knockOff (C7.3a)");
        private static void KnockHelmetOff(World world, Fighter fighter, SimEvent simEvent) => throw new NotPortedException("physics.js:7817 knockHelmetOff (C7.3a)");
        private static void Fall(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:5368 fall (C7.3a)");
        private static bool Striding(Fighter fighter) => throw new NotPortedException("physics.js:4353 striding (C7.3a)");
        private static bool LyingLow(Fighter fighter) => throw new NotPortedException("physics/footing.js:35 lyingLow (C7.3a)");

        // ---- C7.3b intent and blows begun (physics.js:2945-4139, :5262-5302, :5880-6203; arts.js) ----
        private static double CoarseStride(World world) => throw new NotPortedException("physics.js:5880 coarseStride (C7.3b)");
        private static double FightTier(World world) => throw new NotPortedException("physics.js:5885 fightTier (C7.3b)");
        private static double[] StrikeSpan(Weapon weapon, Punch stroke) => throw new NotPortedException("physics/arts.js:125 strikeSpan (C7.3b)");
        private static double HiltKnob() => throw new NotPortedException("physics/arts.js:132 hiltKnob (C7.3b)");
        private static bool Hostile(Fighter first, Fighter second) => throw new NotPortedException("physics.js:3991 hostile (C7.3b)");
        private static void Perform(World world, Fighter fighter, string name) => throw new NotPortedException("physics.js:3246 perform (C7.3b)");

        // ---- C7.4b wounds (physics.js ~:9700-11417) ----
        private static double StrikeLiveUntil(MoveSpec spec) => throw new NotPortedException("physics.js:10367 strikeLiveUntil (C7.4b)");
        /// <summary>registerWeaponImpact's result: truthy (landed: through), null (not a blow yet: forget it), else falsy.</summary>
        private static bool? RegisterWeaponImpact(World world, Fighter attacker, Fighter defender, Striker striker, Closest closest, CapsuleCacheList capsule, double[] normal, double time) => throw new NotPortedException("physics.js:10422 registerWeaponImpact (C7.4b)");
        private static void RegisterBladeBlock(World world, Fighter attacker, Fighter defender, Striker striker, Closest closest, double[] away, Weapon weapon) => throw new NotPortedException("physics.js:10855 registerBladeBlock (C7.4b)");
        private static void RegisterShieldImpact(World world, Fighter attacker, Fighter defender, Striker striker, ShieldDisc disc, ShieldContactResult hit, double[] away) => throw new NotPortedException("physics.js:10919 registerShieldImpact (C7.4b)");
        private static double[] StrikerVelocity(Fighter attacker, Striker striker, double along) => throw new NotPortedException("physics.js:11017 strikerVelocity (C7.4b)");
        private static void ShieldArmGives(World world, Fighter defender, double[] at, double[] direction, double impulse, SimEvent simEvent) => throw new NotPortedException("physics.js:11031 shieldArmGives (C7.4b)");
        private static void PressOnShield(Fighter attacker, Fighter defender, Striker striker, ShieldContactResult hit, double[] away, double depth) => throw new NotPortedException("physics.js:11084 pressOnShield (C7.4b)");
        private static void ClashBlades(World world, Fighter first, Fighter second) => throw new NotPortedException("physics.js:11130 clashBlades (C7.4b)");
        private static bool HiltShelters(Fighter fighter, CapsuleCacheList capsule, double along, double[] from, double[] to, double radius) => throw new NotPortedException("physics.js:11148 hiltShelters (C7.4b)");
        private static double[] FlatOf(double[] axis) => throw new NotPortedException("physics.js:11402 flatOf (C7.4b)");

        // ---- physics.js after C7.2's :11418-~11520 (no slice row names :11520-11937) ----
        private static void AddDamage(Fighter fighter, string key, double deltaV, bool blocked) => throw new NotPortedException("physics.js:11694 addDamage (unassigned tail)");
        private static void Injure(Fighter fighter, string key, double amount) => throw new NotPortedException("physics.js:11711 injure (unassigned tail)");
        private static double LegCapacity() => throw new NotPortedException("physics.js:11815 legCapacity (unassigned tail)");
        private static double PartHealth(Fighter fighter, string key) => throw new NotPortedException("physics.js:11845 partHealth (unassigned tail)");
        private static void KnockOut(World world, Fighter defender, SimEvent simEvent, string reason) => throw new NotPortedException("physics.js:11885 knockOut (unassigned tail)");
        private static void KnockDown(World world, Fighter defender, SimEvent simEvent, string reason) => throw new NotPortedException("physics.js:11906 knockDown (unassigned tail)");

        // ---- satellites ----
        private static void Drive(World world, Fighter fighter, Fighter target, double[] direction, double share) => throw new NotPortedException("physics/grappling.js:387 drive (C7.5a)");
        private static double SeatMass(Fighter fighter) => throw new NotPortedException("physics/mounted.js:1198 seatMass (C7.5b)");
        private static BluntMeets BluntPart(World world, BodyModel body, string key) => throw new NotPortedException("physics/blunt.js:131 bluntPart (blunt.js: no slice row)");
        private static BluntMeets GuardMeets(World world, BodyModel body, string key, double[] at, double[] normal, double[] elbow, double[] hand, double[] shoulder, bool gloved, double gloveStretch, double handFrom) =>
            throw new NotPortedException("physics/blunt.js:157 guardMeets (blunt.js: no slice row)");
        private static double? FaceThrough(double? face, double depth) => throw new NotPortedException("physics/blunt.js:190 faceThrough (blunt.js: no slice row)");
        private static double BendShare(World world, BodyModel body, string key, double? face, double depth) => throw new NotPortedException("physics/blunt.js:211 bendShare (blunt.js: no slice row)");
        private static GuardGiven GuardGives(double impulse, double mass, double force, double gap) => throw new NotPortedException("physics/blunt.js:199 guardGives (blunt.js: no slice row)");
        private static double BluntGuard(string key) => throw new NotPortedException("physics/blunt.js:69 BLUNT.guard." + key + " (blunt.js: no slice row)");
        // audio/log.js: called only under `world.ear` (below), so never on a World; still a placeholder, not a skip.
        private static void SoundHit(World world, Fighter struck, Fighter by, string part, double[] at, double energy, double impulse, string striker, string covering, bool braced, double deltaV) =>
            throw new NotPortedException("audio/log.js:192 soundHit (audio)");
        private static void SoundWound(World world, Fighter fighter, string kind, double severity, double[] at) => throw new NotPortedException("audio/log.js:204 soundWound (audio)");
        private static string ShieldCovering(Shield shield) => throw new NotPortedException("audio/log.js:129 shieldCovering (audio)");
        private static string LimbStriker(string limb) => throw new NotPortedException("audio/log.js:134 limbStriker (audio)");

        // ---- tables C# does not have yet ----
        // moves.js STYLES: Hacs.Sim.Moves reads them (moves.json) but Tables has no Moves member (census/tables need filed).
        private static StyleSpec StyleOf(World world, string style) => throw new NotPortedException("moves.js STYLES[style] (Tables has no Moves)");

        // ---- keys no World can hold (the census never saw them: needs filed); each the value every World has ----
        /// <summary>`world.ear` (physics.js:9033, :9151, :9312): no such field on World; undefined on every World, so falsy.</summary>
        private static bool Ear(World world) => false;
        /// <summary>`world.stage` (physics.js:9109, level mode): no such field on World; undefined on every World, so falsy.</summary>
        private static bool Stage(World world) => false;
        /// <summary>`fighter.intent.check` (set at physics.js:4097, read :9261): no such field on Intent; undefined on every Intent, so falsy.</summary>
        private static bool IntentCheck(Intent intent) => false;
        /// <summary>`body.inputs?.outfit?.packKg ?? 0` (physics.js:9657; set by flame.js withTanks): BodyOutfit has no packKg, so 0.</summary>
        private static double PackKg(BodyModel body) => 0;
    }
}
