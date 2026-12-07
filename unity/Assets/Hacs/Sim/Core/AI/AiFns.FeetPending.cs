// Slice C8d (the feet, A10): what the feet's functions call that another lane owns, or that no lane has merged on this lane's base (37d5b164).
// Each is a private placeholder with the callee's signature, throwing NotPortedException with `<source line> <name> (<owner>)`, for the join to
// swap for the owner's port (a duplicate member then names each one). One is not a throw: relentless (ai.js:3942, C8b6's) is one key read,
// `inputs.relentless`, which the census never typed for a body's inputs (BodyInputs: D19, A6b), so it is read as absent, as C8b6's brief has it
// until A6b merges (AiFeetGoldenTests.TheCensusHasNoRelentlessForABodysInputs is the tripwire; unity/Docs~/lead/needs/c8d.md).
using Hacs.Sim.Engine;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- C8b6's (the preamble) -----------------------------------------------------------------------------------------------------------

        /// <summary>ai.js:3942 relentless (C8b6): `Boolean(fighter.body.inputs?.relentless)`, the key read as absent (D19, A6b): false.</summary>
        private static bool Relentless(Fighter fighter) => false;

        /// <summary>ai.js:3950 knowsNoFear (C8b6).</summary>
        private static bool KnowsNoFear(World world, Fighter fighter) => throw new NotPortedException("ai.js:3950 knowsNoFear (C8b6)");

        /// <summary>ai.js:1500 drawAfterVolley (C8b6).</summary>
        private static bool DrawAfterVolley(AiData d, World world, Fighter fighter, Formation formation, double distance) =>
            throw new NotPortedException("ai.js:1500 drawAfterVolley (C8b6)");

        // ---- C8c's (the mind) ----------------------------------------------------------------------------------------------------------------

        /// <summary>ai.js:2321 confidence (C8c).</summary>
        private static double Confidence(AiData d, Fighter fighter, Fighter opponent, World world) => throw new NotPortedException("ai.js:2321 confidence (C8c)");

        /// <summary>ai.js:3958 feelFear (C8c).</summary>
        private static void FeelFear(AiData d, World world, Fighter fighter, double nerve, double dt, Fighter opponent) =>
            throw new NotPortedException("ai.js:3958 feelFear (C8c)");

        // ---- C8e's (the blade) ---------------------------------------------------------------------------------------------------------------

        /// <summary>ai.js:1882 foeOf (C8e).</summary>
        private static bool FoeOf(Fighter fighter, Fighter other) => throw new NotPortedException("ai.js:1882 foeOf (C8e)");

        /// <summary>ai.js:1891 chooseFocus (C8e).</summary>
        private static void ChooseFocus(AiData d, World world, Fighter fighter) => throw new NotPortedException("ai.js:1891 chooseFocus (C8e)");

        // ---- the ranged block (ai.js:4120-4409: nobody's before target (a)) ------------------------------------------------------------------

        /// <summary>ai.js:4150 shotFouled (the ranged block): a reason ('line', ...) or null.</summary>
        private static string ShotFouled(AiData d, World world, Fighter fighter, Fighter opponent, bool overHeads) =>
            throw new NotPortedException("ai.js:4150 shotFouled (the ranged block, nobody before target (a))");

        /// <summary>ai.js:4226 clearMark (the ranged block).</summary>
        private static Fighter ClearMark(AiData d, World world, Fighter fighter, bool overHeads) =>
            throw new NotPortedException("ai.js:4226 clearMark (the ranged block, nobody before target (a))");

        /// <summary>ai.js:4191 laneFouled (the ranged block): the comrade in the lane (physics/ranged.js comradeInLane), or null.</summary>
        private static Hacs.Sim.Physics.LaneComrade LaneFouled(AiData d, World world, Fighter fighter, Fighter opponent) =>
            throw new NotPortedException("ai.js:4191 laneFouled (the ranged block, nobody before target (a))");

        /// <summary>ai.js:4197 clearLane (the ranged block).</summary>
        private static Fighter ClearLane(AiData d, World world, Fighter fighter, double within) =>
            throw new NotPortedException("ai.js:4197 clearLane (the ranged block, nobody before target (a))");

        // ---- the physics and the rest, not merged on the base --------------------------------------------------------------------------------

        /// <summary>physics.js:2835 nearestOpponent (A2: Arms.Aim.cs holds its placeholder too).</summary>
        private static Fighter NearestOpponent(World world, Fighter fighter) => throw new NotPortedException("physics.js:2835 nearestOpponent (A2)");

        /// <summary>physics.js:882 startPickup (A8b).</summary>
        private static void StartPickup(World world, Fighter fighter, Debris debris) => throw new NotPortedException("physics.js:882 startPickup (A8b)");

        /// <summary>riding.js:207 reinFrom (in no lane's range: riding.js).</summary>
        private static void ReinFrom(World world, Fighter fighter, double[] toward) => throw new NotPortedException("riding.js:207 reinFrom (no lane)");

        /// <summary>
        /// `world.stage?.escape?.(world, fighter, opponent)` (levelmode/awareness.js, a function the stage carries): none without a stage; with
        /// one, not ported (a function is no census key).
        /// </summary>
        private static double[] StageEscape(World world, Fighter fighter, Fighter opponent) =>
            world.Stage == null ? null : throw new NotPortedException("levelmode/awareness.js stage.escape (world.stage's escape, from ai.js:4420 escapePoint; no lane)");
    }
}
