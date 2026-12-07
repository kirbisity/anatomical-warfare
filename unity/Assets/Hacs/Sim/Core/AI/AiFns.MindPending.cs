// The mind's placeholders (slice C8c, THINK-COMMON rule 3): the functions the mind calls that another lane owns, or no think lane, each with
// the C# signature its port is to have and a NotPortedException naming `<module>.js:<line> <name> (<owner>)`. The join (C8j) swaps each for
// its lane's function and deletes it here; the golden's rows that stop at one are on AiMindGoldenTests' list of Inconclusive rows.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        private static class MindPending
        {
            private static NotPortedException No(string what) => new NotPortedException(what);

            /// <summary>ai.js:955 standingOf(world, corner): how many of a side still fight (thinkEach's headcount, or counted). C8b6's range.</summary>
            internal static double StandingOf(AiData d, World world, string corner) => throw No("ai.js:955 standingOf (C8b6)");

            /// <summary>ai.js:1309 generalFear(world, fighter): fear from his general, −heart..fell+saw. C8b6's range.</summary>
            internal static double GeneralFear(AiData d, World world, Fighter fighter) => throw No("ai.js:1309 generalFear (C8b6)");

            /// <summary>ai.js:3684 shockFear(world, fighter): fear from guns gone off near him and a horse of theirs coming at him. C8b6's range.</summary>
            internal static double ShockFear(AiData d, World world, Fighter fighter) => throw No("ai.js:3684 shockFear (C8b6)");

            /// <summary>ai.js:3950 knowsNoFear(world, fighter): a machine, a relentless man, a side on its own ground, a man in a rage. C8b6's range.</summary>
            internal static bool KnowsNoFear(AiData d, World world, Fighter fighter) => throw No("ai.js:3950 knowsNoFear (C8b6)");

            /// <summary>ai.js:1882 foeOf(fighter, other): a man he may fight. C8e's range.</summary>
            internal static bool FoeOf(AiData d, Fighter fighter, Fighter other) => throw No("ai.js:1882 foeOf (C8e)");

            /// <summary>ai.js:3064 crawlOnBrokenLimb(world, fighter, dt): a leg or both arms gone may put him on his knees (draws). C8d's range.</summary>
            internal static void CrawlOnBrokenLimb(AiData d, World world, Fighter fighter, double dt) => throw No("ai.js:3064 crawlOnBrokenLimb (C8d)");

            /// <summary>
            /// finalcharge.js:58 finalChargeNerve(world, corner): the share of his fear a man of a side in its last charge feels (reads
            /// world.finalCharge, a key the census has not). In no think lane's range (the army's AI, B5).
            /// </summary>
            internal static double FinalChargeNerve(AiData d, World world, string corner) => throw No("finalcharge.js:58 finalChargeNerve (B5)");

            /// <summary>
            /// levelmode's `world.stage.rout(world, fighter, opponent)` (levelmode/awareness.js): a stage's garrison runs for its section's rear.
            /// Level mode has no lane before target (a); rout reaches it only on an open arena.
            /// </summary>
            internal static bool StageRout(World world, Fighter fighter, Fighter opponent) => throw No("levelmode/awareness.js world.stage.rout (level mode)");
        }
    }
}
