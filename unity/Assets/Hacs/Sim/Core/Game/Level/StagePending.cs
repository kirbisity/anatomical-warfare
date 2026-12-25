// Slice B3-L2 (levelmode/stage.js, water.js, adapter.js): what these files call that another lane ports, the C8 pattern. Each placeholder has the
// callee's signature and throws NotPortedException with `<source line> <name> (<owner>)`, for the join to swap for the owner's port. Where the
// callee begins with a guard that returns without the awareness (`world.stage?.aware`, `world.stage?.tracks` absent), the guard is kept as the
// source has it, so a stage made with `awareness: false` runs through; past the guard it throws.
//   - B3-A1, A2, A3 (levelmode/awareness.js): createAwareness, mindState, rehomeFollowers, updateAwareness, freePrisoner, gatherFollowers,
//     tracksMark, tracksRewind.
//   - B3-T (levelmode/presets.js): LEVEL_PRESETS and levelPreset, behind ILevelPresets (passed in, so a caller holds the level cast's table).
//   - B3-S (Engine/IStage.cs): the stage's seam with the engine. Nothing in this slice calls it, so it has no placeholder here; the members
//     this slice's water functions would back are the water under a point (surface.js:105-107: waterAt over stageWaters(world.stage.def), or
//     null) and the stage's dampness (world.stage.damp, ShotShared.cs:106); LevelStage (B3-A3) is to implement IStage with them.
using Hacs.Sim.Body;
using Hacs.Sim.Engine;

namespace Hacs.Game
{
    /// <summary>
    /// levelmode/presets.js as stage.js reads it: `LEVEL_PRESETS[key]` (truthy: the level cast has the key) and `levelPreset(key)` (its inputs,
    /// normalised, a fresh object). B3-T's LevelPresets is to implement this (or the join swaps the calls for its own).
    /// </summary>
    public interface ILevelPresets
    {
        /// <summary>`LEVEL_PRESETS[key]` is truthy.</summary>
        bool Has(string key);

        /// <summary>presets.js levelPreset(key): the level preset's inputs, normalised, a new object.</summary>
        BodyInputs Preset(string key);
    }

    internal static class StagePending
    {
        private const string Aware = "levelmode/awareness.js";

        /// <summary>The level cast's table until B3-T: every key asks it, so it throws.</summary>
        internal sealed class NoLevelPresets : ILevelPresets
        {
            public bool Has(string key) => throw new NotPortedException("levelmode/presets.js:1 LEVEL_PRESETS (B3-T)");

            public BodyInputs Preset(string key) => throw new NotPortedException("levelmode/presets.js levelPreset (B3-T)");
        }

        internal static ILevelPresets None => new NoLevelPresets();

        /// <summary>awareness.js:309 createAwareness(world): who has noticed whom (B3-A1).</summary>
        internal static void CreateAwareness(World world) => throw new NotPortedException(Aware + ":309 createAwareness (B3-A1). On purpose: a story brings its own minds (Hacs.Story, StoryMinds); make its stage with StageWorldOptions.Awareness = false");

        /// <summary>awareness.js:455 mindState: `world.stage?.aware?.minds[id]?.state`; undefined (null) without the awareness.</summary>
        internal static string MindState(World world, int id) =>
            world.Stage?.Aware == null ? null : throw new NotPortedException(Aware + ":455 mindState (B3-A3)");

        /// <summary>awareness.js:2021 rehomeFollowers(world, ids): returns at once without the awareness or with no ids.</summary>
        internal static void RehomeFollowers(World world, System.Collections.Generic.List<string> ids)
        {
            if (world.Stage?.Aware == null || ids.Count == 0) return;
            throw new NotPortedException(Aware + ":2021 rehomeFollowers (B3-A3)");
        }

        /// <summary>awareness.js:1203 updateAwareness(world): returns at once without the awareness.</summary>
        internal static void UpdateAwareness(World world)
        {
            if (world.Stage?.Aware == null) return;
            throw new NotPortedException(Aware + ":1203 updateAwareness (B3-A2)");
        }

        /// <summary>awareness.js:1856 freePrisoner(world, id): false without the awareness.</summary>
        internal static bool FreePrisoner(World world, string id)
        {
            if (world.Stage?.Aware == null) return false;
            throw new NotPortedException(Aware + ":1856 freePrisoner (B3-A3)");
        }

        /// <summary>awareness.js:1998 gatherFollowers(world): 0 without the awareness.</summary>
        internal static double GatherFollowers(World world)
        {
            if (world.Stage?.Aware == null) return 0;
            throw new NotPortedException(Aware + ":1998 gatherFollowers (B3-A3)");
        }

        /// <summary>awareness.js:1180 tracksMark(world): null on a stage with no trackers' prints (`world.stage?.tracks`).</summary>
        internal static object TracksMark(World world)
        {
            if (world.Stage?.Tracks == null) return null;
            throw new NotPortedException(Aware + ":1180 tracksMark (B3-A2)");
        }

        /// <summary>awareness.js:1190 tracksRewind(world, mark): nothing with no prints or no mark.</summary>
        internal static void TracksRewind(World world, object mark)
        {
            if (world.Stage?.Tracks == null || mark == null) return;
            throw new NotPortedException(Aware + ":1190 tracksRewind (B3-A2)");
        }
    }
}
