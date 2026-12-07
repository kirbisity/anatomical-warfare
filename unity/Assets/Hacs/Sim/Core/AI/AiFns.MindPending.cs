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

            /// <summary>
            /// levelmode's `world.stage.rout(world, fighter, opponent)` (levelmode/awareness.js): a stage's garrison runs for its section's rear.
            /// Level mode has no lane before target (a); rout reaches it only on an open arena.
            /// </summary>
            internal static bool StageRout(World world, Fighter fighter, Fighter opponent) => throw No("levelmode/awareness.js world.stage.rout (level mode)");
        }
    }
}
