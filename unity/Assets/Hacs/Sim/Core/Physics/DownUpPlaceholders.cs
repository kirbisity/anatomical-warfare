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
    /// <summary>`{ target, velocity }`: where the muscles drive a part (physics.js motorTarget's sources: standingTarget, riseTarget, diveRollTarget).</summary>
    public sealed class PartTarget
    {
        public double[] Target;
        public double[] Velocity;

        public PartTarget(double[] target, double[] velocity)
        {
            Target = target;
            Velocity = velocity;
        }
    }

    internal static class DownUpPlaceholders
    {
        // ---- stand-ins: the source's own code (physics.js, C7.1 Worlds) ----

        /// <summary>physics.js:2801 point: a particle's position, a new array.</summary>
        internal static double[] Point(double[] array, int index) => new[] { array[index * 3], array[index * 3 + 1], array[index * 3 + 2] };

        /// <summary>physics.js:2815 toWorld: a point in his own frame to the world's (on horseback lifted to the saddle, `lift`).</summary>
        internal static double[] ToWorld(Fighter fighter, double[] local)
        {
            double[] turned = Yaw.Rotate(local, fighter.Yaw);
            return new[] { fighter.Root[0] + turned[0], turned[1] + (fighter.Lift ?? 0), fighter.Root[1] + turned[2] };
        }

        /// <summary>physics.js:2820 toLocal.</summary>
        internal static double[] ToLocal(Fighter fighter, double[] world) =>
            Yaw.Rotate(new[] { world[0] - fighter.Root[0], world[1] - (fighter.Lift ?? 0), world[2] - fighter.Root[1] }, -fighter.Yaw);

        /// <summary>physics.js:109 TRUNK_PARTICLES (pelvis, lHip, rHip, neck, lShoulder, rShoulder) mapped `(index) => [index, 1]`: an impulse's shares.</summary>
        internal static List<double[]> TrunkShares() => new List<double[]>
        {
            new double[] { P.Pelvis, 1 }, new double[] { P.LHip, 1 }, new double[] { P.RHip, 1 },
            new double[] { P.Neck, 1 }, new double[] { P.LShoulder, 1 }, new double[] { P.RShoulder, 1 },
        };

        // ---- placeholders: other slices' functions ----

        internal static Shares LimbShares(Fighter fighter) => throw new NotPortedException("physics.js:6816 limbShares (C7.2 Motors)");

        internal static PartTarget StandingTarget(Fighter fighter, int index) => throw new NotPortedException("physics.js:6633 standingTarget (C7.2 Motors)");

        internal static double BodyHarm(Fighter fighter) => throw new NotPortedException("physics.js:11873 bodyHarm (C7.4b Debris)");

        internal static void AddDamage(Fighter fighter, string key, double deltaV, bool blocked, double toBone = 1) =>
            throw new NotPortedException("physics.js:11694 addDamage (C7.4b Debris)");

        internal static double BoneShare(double joules, double square) => throw new NotPortedException("physics.js:11745 boneShare (C7.4b Debris)");

        internal static void Wound(Fighter defender, string kind, double joules, string key, Fighter attacker) =>
            throw new NotPortedException("physics.js:10154 wound (C7.4b Wounds)");

        internal static void Fall(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:5368 fall (C7.3a Balance)");

        internal static void PlantFeet(Fighter fighter) => throw new NotPortedException("physics.js:4130 plantFeet (C7.3b Intent)");

        internal static bool ArmGone(Fighter fighter, string side) => throw new NotPortedException("physics.js:4001 armGone (C7.3b Intent)");

        internal static void DropWeapon(World world, Fighter fighter, string reason) => throw new NotPortedException("physics.js:519 dropWeapon (C7.1 Arms)");

        /// <summary>The guard of a place (physics.js:969 protectionAt): its `pierce` and `cut` are what bite reads.</summary>
        internal static OutfitGuard ProtectionAt(GearTraits gear, string capsuleKey) => throw new NotPortedException("physics.js:969 protectionAt (C7.1 Arms)");

        internal static bool ThrowPunch(World world, Fighter fighter, string type, string zone) => throw new NotPortedException("physics.js:2945 throwPunch (C7.3b Punches)");

        internal static Fighter OpponentFor(World world, Fighter fighter) => throw new NotPortedException("physics.js:2828 opponentFor (C7.1 Worlds)");

        internal static double[] TwoBoneIK(double[] root, double[] target, double upperLength, double lowerLength, double[] pole) =>
            throw new NotPortedException("pose.js:162 twoBoneIK (C6b.3)");

        internal static double[] ClampReach(double[] shoulder, double[] target, double reach) => throw new NotPortedException("pose.js:190 clampReach (C6b.3)");

        /// <summary>jump.js:59 jumpOf, ported (C3b Jump.JumpOf) over IJumpFighter, which the engine's Fighter does not implement yet.</summary>
        internal static JumpModel JumpOf(Fighter fighter, Sided<double> legs, double strength) =>
            throw new NotPortedException("jump.js:59 jumpOf: Fighter as IJumpFighter (C7.1 seam)");

        /// <summary>jump.js:35 jumpBodyOf, ported (C3b Jump.JumpBodyOf) over IJumpFighter, which the engine's Fighter does not implement yet.</summary>
        internal static JumpBody JumpBodyOf(Fighter fighter) => throw new NotPortedException("jump.js:35 jumpBodyOf: Fighter as IJumpFighter (C7.1 seam)");

        /// <summary>overdraft.js:35 drawStamina, ported (C3a Overdraft.DrawStamina) over IOverdraftFighter, which the engine's Fighter does not implement yet.</summary>
        internal static void DrawStamina(Fighter fighter, double amount) =>
            throw new NotPortedException("overdraft.js:35 drawStamina: Fighter as IOverdraftFighter (C7.1 seam)");

        /// <summary>audio/log.js:214 soundVoice; its callers here call it under `if (world.ear)` (HasEar), which no state holds.</summary>
        internal static void SoundVoice(World world, Fighter fighter, string kind, double strength) =>
            throw new NotPortedException("audio/log.js:214 soundVoice (no slice yet)");

        internal static string SurfaceAt(World world, double x, double y, double z) => throw new NotPortedException("audio/surface.js:130 surfaceAt (no slice yet)");

        // ---- census gaps (needs/c7-5a.md): keys with no field ----

        /// <summary>`world.ear` (audio/log.js:215): no field (the census never saw one: no corpus fight listens), undefined in every state.</summary>
        internal static bool HasEar(World world) => false;

        /// <summary>A write of a key the census never saw: thrown until E4 generates its field.</summary>
        internal static System.Exception CensusGap(string path, string site) => new NotPortedException(site + " sets " + path + ", which has no field (census need, E4)");
    }
}
