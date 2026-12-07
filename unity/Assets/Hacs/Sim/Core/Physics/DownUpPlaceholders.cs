// What slice C7.5a's five modules (rising, diveroll, grappling, quadruped, afflictions) call in code other slices own, in one place: the
// lead swaps each for the owner's call at integration (C7-COMMON "Calls into another slice's code"), then deletes this file.
//
// - Placeholders throw NotPortedException("file.js:line fn (owner)"): never skipped, never a made-up value. A test that reaches one
//   reports it (the golden tests count such cases as blocked, by placeholder).
// - Stand-ins are the source's own lines, verbatim, for the three frame helpers of physics.js and one constant, which every phase of
//   this slice reads (a placeholder there would leave nothing to test): `point`, `toWorld`, `toLocal` (:2801-2823, C7.1 Worlds) and
//   TRUNK_PARTICLES (:109). Swap them for the owner's at integration like the rest.
// - Census gaps: keys the source sets that the field census never saw, so the generated types have no field for them (filed in
//   scratchpad needs/c7-5a.md). A loaded state cannot hold them (the codec throws on an unbound key), so a read is `undefined` and
//   exact; a write throws until E4 adds the field.
using System.Collections.Generic;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    internal static class DownUpPlaceholders
    {
        // ---- stand-ins: the source's own code (physics.js, C7.1 Worlds) ----

        /// <summary>physics.js:2801 point: a particle's position, a new array.</summary>
        internal static double[] Point(double[] array, int index) => Fighters.Point(array, index);

        /// <summary>physics.js:2815 toWorld: a point in his own frame to the world's (on horseback lifted to the saddle, `lift`).</summary>
        internal static double[] ToWorld(Fighter fighter, double[] local) => Fighters.ToWorld(fighter, local);

        /// <summary>physics.js:2820 toLocal.</summary>
        internal static double[] ToLocal(Fighter fighter, double[] world) => Fighters.ToLocal(fighter, world);

        /// <summary>physics.js:109 TRUNK_PARTICLES (pelvis, lHip, rHip, neck, lShoulder, rShoulder) mapped `(index) => [index, 1]`: an impulse's shares.</summary>
        internal static List<double[]> TrunkShares() => new List<double[]>
        {
            new double[] { P.Pelvis, 1 }, new double[] { P.LHip, 1 }, new double[] { P.RHip, 1 },
            new double[] { P.Neck, 1 }, new double[] { P.LShoulder, 1 }, new double[] { P.RShoulder, 1 },
        };

        // ---- placeholders: other slices' functions ----

        internal static double BodyHarm(Tables t, Fighter fighter) => Wounding.BodyHarm(t, fighter);

        internal static void AddDamage(Tables t, Fighter fighter, string key, double deltaV, bool blocked, double toBone = 1) => Wounding.AddDamage(t, fighter, key, deltaV, blocked, toBone);

        internal static double BoneShare(Tables t, double joules, double square) => Wounding.BoneShare(t, joules, square);

        internal static void Wound(Tables t, Fighter defender, string kind, double joules, string key, Fighter attacker) => Wounding.Wound(t, defender, kind, joules, key, attacker);

        /// <summary>physics.js:4001 armGone (C7.1 part 1: Arms.ArmGone).</summary>
        internal static bool ArmGone(Tables t, Fighter fighter, string side) => Arms.ArmGone(t, fighter, side);

        internal static void DropWeapon(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:519 dropWeapon (C7.1 Arms)");

        /// <summary>The guard of a place (physics.js:969 protectionAt): its `pierce` and `cut` are what bite reads.</summary>
        internal static OutfitGuard ProtectionAt(GearTraits gear, string capsuleKey) => throw new NotPortedException("physics.js:969 protectionAt (C7.1 Arms)");

        /// <summary>physics.js:2945 throwPunch (C7.3b, IntentFns.ThrowPunch since A8a; no C7.5a code calls it today).</summary>
        internal static bool ThrowPunch(World world, Fighter fighter, string type, string zone) => IntentFns.ThrowPunch(world, fighter, type, zone);

        internal static Fighter OpponentFor(World world, Fighter fighter) => throw new NotPortedException("physics.js:2828 opponentFor (C7.1 Worlds)");

        internal static double[] TwoBoneIK(double[] root, double[] target, double upperLength, double lowerLength, double[] pole) => Pose.TwoBoneIK(root, target, upperLength, lowerLength, pole);

        internal static double[] ClampReach(double[] shoulder, double[] target, double reach) => Pose.ClampReach(shoulder, target, reach);

        /// <summary>jump.js:59 jumpOf, ported (C3b Jump.JumpOf) over IJumpFighter, which the engine's Fighter does not implement yet.</summary>
        internal static JumpModel JumpOf(Fighter fighter, Sided<double> legs, double strength) =>
            throw new NotPortedException("jump.js:59 jumpOf: Fighter as IJumpFighter (C7.1 seam)");

        /// <summary>jump.js:35 jumpBodyOf, ported (C3b Jump.JumpBodyOf) over IJumpFighter, which the engine's Fighter does not implement yet.</summary>
        internal static JumpBody JumpBodyOf(Fighter fighter) => throw new NotPortedException("jump.js:35 jumpBodyOf: Fighter as IJumpFighter (C7.1 seam)");

        /// <summary>overdraft.js:35 drawStamina (C3a Overdraft.DrawStamina over C7.3b's Fighter as IOverdraftFighter, IntentFns.DrawStamina, since A8a); `world` for WORLD.overdraft.</summary>
        internal static void DrawStamina(World world, Fighter fighter, double amount) => IntentFns.DrawStamina(world, fighter, amount);

        /// <summary>
        /// audio/log.js:214 soundVoice: its first line, `if (!world.ear) return` (:215), is kept (as C7.5e's), so a world with no ear goes on
        /// as the JS does; with an ear, the rest throws until audio is ported.
        /// </summary>
        internal static void SoundVoice(World world, Fighter fighter, string kind, double strength)
        {
            if (!HasEar(world)) return;
            throw new NotPortedException("audio/log.js:214 soundVoice (no slice yet)");
        }

        internal static string SurfaceAt(World world, double x, double y, double z) => throw new NotPortedException("audio/surface.js:130 surfaceAt (no slice yet)");

        // ---- census gaps (needs/c7-5a.md): keys with no field ----

        /// <summary>`world.ear` (audio/log.js:215): a world being listened to.</summary>
        internal static bool HasEar(World world) => world.Ear != null;

        /// <summary>A write of a key the census never saw: thrown until E4 generates its field.</summary>
        internal static System.Exception CensusGap(string path, string site) => new NotPortedException(site + " sets " + path + ", which has no field (census need, E4)");
    }
}
