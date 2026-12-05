// Slice C7.4b: everything the wounds code calls that is not its own or merged, in one place, so integration is one file's work.
// (1) Placeholders: a call into an unmerged slice's lines throws NotPortedException naming the source site and the owning slice; never
//     skipped, never a made-up value. The lead swaps each for the real call at integration (I1).
// (2) Census stand-ins (filed in needs/c7-4b.md): a key the census never saw reads as absent and a write throws (CensusGap), naming the
//     field and the site.
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// physics.js:969 protectionAt's result (C7.1): the kit's guard over a part (outfits.js's `{ blunt, cut, pierce, deflects, worn, bites }`)
    /// with what it is made of there (`stuff`). A stand-in with every field the wounds read; C7.1 settles the type (C7.4a's PartProtection
    /// is its blunt, cut and deflects: Part() gives it that).
    /// </summary>
    public sealed class WoundGuard : ICutProtection
    {
        public double? Blunt;
        public double? Cut;
        public double? Pierce;
        public bool? Deflects;
        public bool? Worn;
        public double? Bites;
        public string Stuff;

        double? ICutProtection.Cut => Cut;

        public PartProtection Part() => new PartProtection { Blunt = Blunt, Cut = Cut, Deflects = Deflects };
    }

    internal static class WoundsPending
    {
        private static T No<T>(string site) => throw new NotPortedException(site);

        private static void No(string site) => throw new NotPortedException(site);

        /// <summary>A key the census has no place for, written: thrown, naming it and the site (E4 census key logs).</summary>
        internal static T CensusGap<T>(string field, string site) => throw new NotPortedException(site + ": " + field + " (census: never seen)");

        internal static void CensusGap(string field, string site) => throw new NotPortedException(site + ": " + field + " (census: never seen)");

        // ---- (2) census stand-ins ----

        /// <summary>
        /// `fighter.finisher.mode` (finisher.js:464 startExecution writes it; lodge.js:94 executionLodges reads it): the census never saw the key
        /// (Engine.Finisher has none), so it reads as absent (undefined).
        /// </summary>
        internal static string FinisherMode(Finisher state) => null;

        /// <summary>`fighter.coldHarm` (physics/afflictions.js; physics.js:11880 bodyHarm reads it): the census never saw it, so absent (0).</summary>
        internal static double ColdHarm(Fighter fighter) => 0;

        /// <summary>
        /// `punch.finisher.zone` (finisher.js: an execution's point put to a gap; physics.js:10458, :10525 read it): the census never saw the
        /// key (Engine.PunchFinisher has body, lean, depth, blunt, gap, drive), so it reads as absent (undefined).
        /// </summary>
        internal static string FinisherZone(PunchFinisher finisher) => null;

        // ---- (1) C6b.3: body.js buildBody ----

        /// <summary>blunt.js:112 bluntReference(): the reference man (BLUNT.reference) built by body.js buildBody; at I1 a Tables member built at Load.</summary>
        internal static BodyModel BluntReference(Tables t) => No<BodyModel>("physics/blunt.js:112 bluntReference: body.js buildBody (C6b.3)");

        // ---- (1) C7.1: fighters, their arms ----

        internal static Debris DropWeapon(World world, Fighter fighter, string reason) => No<Debris>("physics.js:519 dropWeapon (C7.1)");

        internal static Debris DropOffWeapon(World world, Fighter fighter, string reason) => No<Debris>("physics.js:544 dropOffWeapon (C7.1)");

        internal static void DropShield(World world, Fighter fighter, string reason) => No("physics.js:760 dropShield (C7.1)");

        /// <summary>physics.js:760 dropShield(world, fighter, reason, push): the shield torn off with a push (registerShieldImpact's `wrenched`).</summary>
        internal static void DropShield(World world, Fighter fighter, string reason, double[] push) => No("physics.js:760 dropShield (C7.1)");

        internal static void ShakenLoose(World world, Fighter fighter) => No("physics.js:728 shakenLoose (C7.1)");

        /// <summary>maiming.js:117 openArtery(fighter, joint, random): the vessel opened at a cut; returns its `clamped` (C7.1's maiming seam).</summary>
        internal static bool OpenArtery(World world, Fighter fighter, string joint) => No<bool>("maiming.js:117 openArtery (C7.1 seam)");

        /// <summary>physics.js:969 protectionAt(gear, capsuleKey, along = null): the kit's guard over a part (WoundGuard stands in for its type).</summary>
        internal static WoundGuard ProtectionAt(GearTraits gear, string capsuleKey, double? along = null) => No<WoundGuard>("physics.js:969 protectionAt (C7.1)");

        /// <summary>physics.js:1016 armourPieceAt(gear, capsuleKey, along): the armour piece drawn outermost there (coverage.js), or null.</summary>
        internal static Armour.CoverPiece ArmourPieceAt(GearTraits gear, string capsuleKey, double? along) => No<Armour.CoverPiece>("physics.js:1016 armourPieceAt (C7.1)");

        /// <summary>physics.js:1086 wornProtection(gear, capsuleKey, protection, worn): the guard as the blows taken there left it.</summary>
        internal static WoundGuard WornProtection(GearTraits gear, string capsuleKey, WoundGuard protection, ArmourLeft worn) => No<WoundGuard>("physics.js:1086 wornProtection (C7.1)");

        internal static void Chip(World world, Fighter fighter) => No("physics.js:1134 chip (C7.1)");

        /// <summary>physics.js:1150 breakWeapon(world, fighter, weapon, part, reason, at = weapon.tip): every caller here passes `at` (null: where it bowed).</summary>
        internal static void BreakWeapon(World world, Fighter fighter, Weapon weapon, string part, string reason, double[] at) => No("physics.js:1150 breakWeapon (C7.1)");

        internal static void BreakShield(World world, Fighter fighter) => No("physics.js:1176 breakShield (C7.1)");

        internal static System.Collections.Generic.List<Weapon> HeldBlades(Fighter fighter) => No<System.Collections.Generic.List<Weapon>>("physics.js:444 heldBlades (C7.1)");

        /// <summary>physics.js:1213 strainGrip(world, fighter, impulse, push, weapon, along): `along` undefined where the caller gives none (null).</summary>
        internal static void StrainGrip(World world, Fighter fighter, double impulse, double[] push, Weapon weapon, double? along = null) => No("physics.js:1213 strainGrip (C7.1)");

        /// <summary>outfits.js:4543 glovedFists(body.inputs): C6b.2's Outfits.GlovedFists reads an IOutfitInputs, which BodyInputs does not implement yet.</summary>
        internal static bool GlovedFists(World world, BodyModel body) => No<bool>("outfits.js:4543 glovedFists of body.inputs (C7.1: BodyInputs as IOutfitInputs)");

        // ---- (1) C7.4a: merged, but private in Contacts (I1: make each internal and call it; no copy here) ----

        internal static (double Share, double Twist) HelmetGlance(World world, Fighter defender, CapsuleCacheList capsule, double[] relative, double closing) =>
            No<(double, double)>("physics.js:9182 helmetGlance (C7.4a: private Contacts.HelmetGlance)");

        internal static double StruckMassOf(Fighter defender, CapsuleCacheList capsule, double t) => No<double>("physics.js:9220 struckMassOf (C7.4a: private Contacts.StruckMassOf)");

        internal static BluntMeets BluntAt(World world, Fighter defender, CapsuleCacheList capsule, double[] contactPoint, double[] normal) =>
            No<BluntMeets>("physics.js:9349 bluntAt (C7.4a: private Contacts.BluntAt)");

        internal static void PushBack(World world, Fighter attacker, Fighter defender, CapsuleCacheList capsule, Closest closest, double[] contactPoint, double[] normal, double impulse, double harm,
            bool blocked, MoveSpec spec, System.Collections.Generic.List<double[]> recoil, double time, SimEvent simEvent, double share) => No("physics.js:9667 pushBack (C7.4a: private Contacts.PushBack)");

        internal static void ShieldArmTakes(World world, Fighter bearer, double impulse, double braced) => No("physics.js:9080 shieldArmTakes (C7.4a: private Contacts.ShieldArmTakes)");

        internal static void ShieldArmBreaks(World world, Fighter bearer, double impulse, double armHarm, double seconds, SimEvent simEvent) =>
            No("physics.js:9089 shieldArmBreaks (C7.4a: private Contacts.ShieldArmBreaks)");

        // ---- (1) C7.3b: intent, deflect.js, arts.js ----

        internal static string BlockFor(Fighter fighter) => No<string>("physics.js:3129 blockFor (C7.3b)");

        internal static double BeatenThrough(double mass, double against) => No<double>("physics.js:3213 beatenThrough (C7.3b)");

        internal static bool LegBroken(Fighter fighter) => No<bool>("physics.js:3996 legBroken (C7.3b)");

        internal static void BreakOpen(World world, Fighter fighter, SimEvent simEvent) => No("physics/deflect.js:86 breakOpen (C7.3b)");

        internal static bool TurnsWithBlow(MoveSpec spec) => No<bool>("physics/arts.js turnsWithBlow (C7.3b)");

        internal static double TurningMass(WeaponSpec spec, double armsKg, double bodyKg, double distance, double armLength, double shoulder, double along) =>
            No<double>("physics/arts.js turningMass (C7.3b)");

        internal static bool AssistedDeflect(World world, Fighter attacker, Punch punch, Fighter defender) => No<bool>("physics.js:3171 assistedDeflect (C7.3b)");

        internal static bool TooHeavyToDeflect(Fighter attacker, Punch punch, Fighter defender) => No<bool>("physics.js:3180 tooHeavyToDeflect (C7.3b)");

        internal static bool InFight(Fighter fighter) => No<bool>("physics.js:3982 inFight (C7.3b)");

        internal static bool Deflecting(Fighter fighter, double time) => No<bool>("physics/deflect.js:54 deflecting (C7.3b)");

        internal static bool BigDeflect(Fighter fighter, double time) => No<bool>("physics/deflect.js:76 bigDeflect (C7.3b)");

        internal static double HiltCrush() => No<double>("physics/arts.js:137 hiltCrush (C7.3b)");

        internal static HarmMixResult HiltMix() => No<HarmMixResult>("physics/arts.js:142 hiltMix (C7.3b)");

        internal static HarmMixResult BeakMix(WeaponSpec spec) => No<HarmMixResult>("physics/arts.js:147 beakMix (C7.3b)");

        internal static double HookPull(Fighter fighter) => No<double>("physics/arts.js:152 hookPull (C7.3b)");

        // ---- (1) C7.5d: brush.js ----

        internal static void BrushTouch(World world, Fighter first, Fighter second, Weapon a, Weapon b, double alongA, double alongB, bool touching, double[] velocityA = null, double[] velocityB = null) =>
            No("physics/brush.js:79 brushTouch (C7.5d)");

        internal static bool Tangled(Fighter first, Fighter second, Weapon a, Weapon b) => No<bool>("physics/brush.js:125 tangled (C7.5d)");

        // ---- (1) audio/log.js, no slice: these two are on the sim path (a clash's `parts`, and which part of a blade dulls) ----

        internal static string WeaponPart(Weapon weapon, double along) => No<string>("audio/log.js:153 weaponPart (audio: no slice; read on the sim path)");

        internal static string ShieldCovering(Shield shield) => No<string>("audio/log.js:129 shieldCovering (audio: no slice; read on the sim path)");
    }
}
