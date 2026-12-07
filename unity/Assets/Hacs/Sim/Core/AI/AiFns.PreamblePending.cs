// The functions C8b6's ported code calls that another lane owns (BRIEF-THINK-COMMON rule 3): each a private placeholder with the callee's C#
// signature, throwing NotPortedException naming `<file>:<line> <name> (<owner lane>)`. The join swaps each for the real call.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        /// <summary>ai.js:3462 knotEnemy (C8c): an enemy standingFear weighs. farFromFoes asks it on this think's fear map.</summary>
        private static bool KnotEnemy(Fighter other, Fighter fighter) =>
            throw new NotPortedException("ai.js:3462 knotEnemy (C8c), from ai.js:984 farFromFoes");
    }
}
