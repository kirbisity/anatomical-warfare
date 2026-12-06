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
        // (point (Fighters.Point) and moves.js STYLES[style] (Arms.StyleOf) are called directly since I1a round 2, C7.1 part 1.)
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

        // (C7.2 solver, C7.3a roots, timers, feet and footing.js, and C7.5b mounted.js seatMass are called directly since I1a.)

        // ---- C7.3b intent and blows begun (physics.js:2945-4139, :5262-5302, :5880-6203; arts.js) ----
        private static double CoarseStride(World world) => throw new NotPortedException("physics.js:5880 coarseStride (C7.3b)");
        private static double FightTier(World world) => throw new NotPortedException("physics.js:5885 fightTier (C7.3b)");
        private static double[] StrikeSpan(Weapon weapon, Punch stroke) => throw new NotPortedException("physics/arts.js:125 strikeSpan (C7.3b)");
        private static double HiltKnob() => throw new NotPortedException("physics/arts.js:132 hiltKnob (C7.3b)");
        private static bool Hostile(Fighter first, Fighter second) => throw new NotPortedException("physics.js:3991 hostile (C7.3b)");
        private static void Perform(World world, Fighter fighter, string name) => throw new NotPortedException("physics.js:3246 perform (C7.3b)");

        // (C7.4b's wounds (Wounding: strikeLiveUntil, registerWeaponImpact, registerBladeBlock, registerShieldImpact, strikerVelocity,
        // shieldArmGives, pressOnShield, clashBlades, hiltShelters, flatOf; addDamage, injure, legCapacity, partHealth, knockOut, knockDown) and
        // blunt.js (Blunt), and C7.5a's grappling.js drive (Grappling.Drive), are called directly since I1a round 2.)

        // ---- satellites ----
        // audio/log.js: called only under `world.ear` (below), so never on a World; still a placeholder, not a skip.
        private static void SoundHit(World world, Fighter struck, Fighter by, string part, double[] at, double energy, double impulse, string striker, string covering, bool braced, double deltaV) =>
            throw new NotPortedException("audio/log.js:192 soundHit (audio)");
        private static void SoundWound(World world, Fighter fighter, string kind, double severity, double[] at) => throw new NotPortedException("audio/log.js:204 soundWound (audio)");
        private static string ShieldCovering(Shield shield) => throw new NotPortedException("audio/log.js:129 shieldCovering (audio)");
        private static string LimbStriker(string limb) => throw new NotPortedException("audio/log.js:134 limbStriker (audio)");

        // (`world.ear`, `world.stage` and `fighter.intent.check` are read from their fields since I1a round 2: E4a typed them.)
    }
}
