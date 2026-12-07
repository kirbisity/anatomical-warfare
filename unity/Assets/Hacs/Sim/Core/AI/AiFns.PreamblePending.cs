// The functions C8b6's ported code calls that another lane owns (BRIEF-THINK-COMMON rule 3): each a private placeholder with the callee's C#
// signature, throwing NotPortedException naming `<file>:<line> <name> (<owner lane>)`. The join swaps each for the real call.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        /// <summary>
        /// ai.js:4616 decide (D1): the man's decision. think (ai.js:4543) calls it first. The message names the man and the world's step, so a
        /// think parity stopped here says who was the first to think (the join's starting table).
        /// </summary>
        private static void Decide(AiData d, World world, Fighter fighter, double dt) =>
            throw new NotPortedException("ai.js:4616 decide (D1), from ai.js:4546 think: fighter " + Js.NumberToString(fighter.Id) + " at world.steps "
                + (world.Steps == null ? "undefined" : Js.NumberToString(world.Steps.Value)) + ", dt " + Js.NumberToString(dt));

        /// <summary>ai.js:1882 foeOf (C8e): an enemy he may go for (hostile, awake, seen; fighter.mayTarget). keepBraces asks it of each man before a horse.</summary>
        private static bool FoeOf(Fighter fighter, Fighter other) =>
            throw new NotPortedException("ai.js:1882 foeOf (C8e), from ai.js:3527 keepBraces");

        /// <summary>ai.js:3462 knotEnemy (C8c): an enemy standingFear weighs. farFromFoes asks it on this think's fear map.</summary>
        private static bool KnotEnemy(Fighter other, Fighter fighter) =>
            throw new NotPortedException("ai.js:3462 knotEnemy (C8c), from ai.js:984 farFromFoes");

        /// <summary>ai.js:1648 keepWithLeader (C8d): a loose man keeps near his side's leader. keepPlace calls it for a man in no formation.</summary>
        private static void KeepWithLeader(AiData d, World world, Fighter fighter) =>
            throw new NotPortedException("ai.js:1648 keepWithLeader (C8d), from ai.js:1388 keepPlace");

        /// <summary>ai.js:1678 keepWithHisMen (C8d): a loose man keeps with his men. keepPlace calls it after keepWithLeader.</summary>
        private static void KeepWithHisMen(AiData d, World world, Fighter fighter) =>
            throw new NotPortedException("ai.js:1678 keepWithHisMen (C8d), from ai.js:1389 keepPlace");

        /// <summary>physics.js:882 startPickup (A2): he stoops for a thing on the floor. takeUpStandard calls it once the standard rests.</summary>
        private static void StartPickup(World world, Fighter fighter, Debris debris) =>
            throw new NotPortedException("physics.js:882 startPickup (A2), from ai.js:1368 takeUpStandard");
    }
}
