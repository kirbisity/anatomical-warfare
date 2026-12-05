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
    public sealed class WoundGuard
    {
        public double? Blunt;
        public double? Cut;
        public double? Pierce;
        public bool? Deflects;
        public bool? Worn;
        public double? Bites;
        public string Stuff;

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

        // ---- (1) C6b.3: body.js buildBody ----

        /// <summary>blunt.js:112 bluntReference(): the reference man (BLUNT.reference) built by body.js buildBody; at I1 a Tables member built at Load.</summary>
        internal static BodyModel BluntReference(Tables t) => No<BodyModel>("physics/blunt.js:112 bluntReference: body.js buildBody (C6b.3)");

        // ---- (1) C7.1: fighters, their arms ----

        internal static Debris DropWeapon(World world, Fighter fighter, string reason) => No<Debris>("physics.js:519 dropWeapon (C7.1)");

        internal static Debris DropOffWeapon(World world, Fighter fighter, string reason) => No<Debris>("physics.js:544 dropOffWeapon (C7.1)");

        internal static void DropShield(World world, Fighter fighter, string reason) => No("physics.js:760 dropShield (C7.1)");

        internal static void ShakenLoose(World world, Fighter fighter) => No("physics.js:728 shakenLoose (C7.1)");

        /// <summary>maiming.js:117 openArtery(fighter, joint, random): the vessel opened at a cut; returns its `clamped` (C7.1's maiming seam).</summary>
        internal static bool OpenArtery(World world, Fighter fighter, string joint) => No<bool>("maiming.js:117 openArtery (C7.1 seam)");

        // ---- (1) C7.3b: intent, deflect.js, arts.js ----

        internal static string BlockFor(Fighter fighter) => No<string>("physics.js:3129 blockFor (C7.3b)");

        internal static double BeatenThrough(double mass, double against) => No<double>("physics.js:3213 beatenThrough (C7.3b)");

        internal static bool LegBroken(Fighter fighter) => No<bool>("physics.js:3996 legBroken (C7.3b)");

        internal static void BreakOpen(World world, Fighter fighter, SimEvent simEvent) => No("physics/deflect.js:86 breakOpen (C7.3b)");

        internal static bool TurnsWithBlow(MoveSpec spec) => No<bool>("physics/arts.js turnsWithBlow (C7.3b)");

        internal static double TurningMass(WeaponSpec spec, double armsKg, double bodyKg, double distance, double armLength, double shoulder, double along) =>
            No<double>("physics/arts.js turningMass (C7.3b)");
    }
}
