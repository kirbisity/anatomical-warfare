// Slice C7.4b: everything the wounds code calls that is not its own or merged, in one place, so integration is one file's work.
// (1) Placeholders: a call into an unmerged slice's lines throws NotPortedException naming the source site and the owning slice; never
//     skipped, never a made-up value. The lead swaps each for the real call at integration (I1).
// (2) Census stand-ins (filed in needs/c7-4b.md): a key the census never saw reads as absent and a write throws (CensusGap), naming the
//     field and the site.
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// The guard a blow meets, as the wounds read it: protectionAt's (physics.js:969, C7.1's Arms.ProtectionAt, a GuardOver: <see cref="Of"/>),
    /// an outfit's figures (hungOff's `under`) or gapUnder's `{ blunt, cut, pierce }` (gaps.js:139), with what it is made of there (`stuff`).
    /// Every field the wounds and gaps.js read (C7.4a's PartProtection is its blunt, cut and deflects: Part() gives it that).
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

        /// <summary>The fields the wounds read of protectionAt's guard (each null where the guard holds none or undefined).</summary>
        public static WoundGuard Of(GuardOver guard) =>
            new WoundGuard { Blunt = guard.Blunt, Cut = guard.Cut, Pierce = guard.Pierce, Deflects = guard.Deflects, Worn = guard.Worn, Bites = guard.Bites, Stuff = guard.Stuff };
    }

    internal static class WoundsPending
    {
        private static T No<T>(string site) => throw new NotPortedException(site);

        private static void No(string site) => throw new NotPortedException(site);

        /// <summary>A key the census has no place for, written: thrown, naming it and the site (E4 census key logs).</summary>
        internal static T CensusGap<T>(string field, string site) => throw new NotPortedException(site + ": " + field + " (census: never seen)");

        internal static void CensusGap(string field, string site) => throw new NotPortedException(site + ": " + field + " (census: never seen)");

        // ---- (2) census stand-ins ----

        /// <summary>`fighter.finisher.mode` (finisher.js:464 startExecution writes it; lodge.js:94 executionLodges reads it).</summary>
        internal static string FinisherMode(Finisher state) => state.Mode;

        /// <summary>`fighter.coldHarm ?? 0` (physics/afflictions.js; physics.js:11880 bodyHarm reads it).</summary>
        internal static double ColdHarm(Fighter fighter) => fighter.ColdHarm ?? 0;

        /// <summary>`punch.finisher?.zone` (finisher.js:631: an execution's point put to a gap; physics.js:10458, :10525 read it).</summary>
        internal static string FinisherZone(PunchFinisher finisher) => finisher?.Zone;

        // (blunt.js:110 bluntReference, buildBody of C6b.3, is Blunt.BluntReference since I1a round 2.)

        // ---- (1) C7.1: fighters, their arms ----
        // (dropWeapon, dropOffWeapon, dropShield, shakenLoose, protectionAt, armourPieceAt, wornProtection, chip, breakWeapon, breakShield,
        // heldBlades and strainGrip are Arms' since A8b-2, called where they are: breakWeapon with its `at` (every caller passes one, null where
        // it bowed), strainGrip with its weapon given.)

        /// <summary>maiming.js:117 openArtery(fighter, joint, random): the vessel opened at a cut; returns its `clamped` (C7.1's maiming seam).</summary>
        internal static bool OpenArtery(World world, Fighter fighter, string joint) => No<bool>("maiming.js:117 openArtery (C7.1 seam)");

        /// <summary>outfits.js:4543 glovedFists(body.inputs): C6b.2's Outfits.GlovedFists over BodyInputs as IOutfitInputs (C6b.3's seam, since A8a).</summary>
        internal static bool GlovedFists(World world, BodyModel body) => Outfits.GlovedFists(world.Tables, world.Memo, body.Inputs);

        // (C7.4a's helmetGlance, struckMassOf, bluntAt, pushBack, shieldArmTakes and shieldArmBreaks are Contacts' own, internal and called since
        // I1a round 2.)

        // ---- (1) C7.3b: intent, deflect.js, arts.js (IntentFns, Deflect, Arts since A8a; `world` only for its tables where the source has none) ----

        internal static string BlockFor(World world, Fighter fighter) => IntentFns.BlockFor(world, fighter);

        internal static double BeatenThrough(World world, double mass, double against) => IntentFns.BeatenThrough(world, mass, against);

        internal static bool LegBroken(World world, Fighter fighter) => IntentFns.LegBroken(world, fighter);

        internal static void BreakOpen(World world, Fighter fighter, SimEvent simEvent) => Deflect.BreakOpen(world, fighter, simEvent);

        internal static bool TurnsWithBlow(MoveSpec spec) => Arts.TurnsWithBlow(spec);

        internal static double TurningMass(WeaponSpec spec, double armsKg, double bodyKg, double distance, double armLength, double shoulder, double along) =>
            Arts.TurningMass(spec, armsKg, bodyKg, distance, armLength, shoulder, along);

        internal static bool AssistedDeflect(World world, Fighter attacker, Punch punch, Fighter defender) => IntentFns.AssistedDeflect(world, attacker, punch, defender);

        internal static bool TooHeavyToDeflect(World world, Fighter attacker, Punch punch, Fighter defender) => IntentFns.TooHeavyToDeflect(world, attacker, punch, defender);

        internal static bool InFight(Fighter fighter) => IntentFns.InFight(fighter);

        internal static bool Deflecting(World world, Fighter fighter, double time) => Deflect.Deflecting(world, fighter, time);

        internal static bool BigDeflect(World world, Fighter fighter, double time) => Deflect.BigDeflect(world, fighter, time);

        internal static double HiltCrush() => Arts.HiltCrush();

        internal static HarmMixResult HiltMix() => Arts.HiltMix();

        internal static HarmMixResult BeakMix(WeaponSpec spec) => Arts.BeakMix(spec);

        internal static double HookPull(Fighter fighter) => Arts.HookPull(fighter);

        // (C7.5d's brush.js brushTouch and tangled are called (Brush) since I1a round 2.)

        // ---- (1) audio/log.js, no slice: these two are on the sim path (a clash's `parts`, and which part of a blade dulls) ----

        internal static string WeaponPart(Weapon weapon, double along) => No<string>("audio/log.js:153 weaponPart (audio: no slice; read on the sim path)");

        internal static string ShieldCovering(Shield shield) => No<string>("audio/log.js:129 shieldCovering (audio: no slice; read on the sim path)");
    }
}
