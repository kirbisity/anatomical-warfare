// src/levelmode/adapter.js (slice B3-L2): the player's systems' seam with the awareness AI (levelmode/awareness.js), behind names of their own,
// so that one file says what is borrowed. The awareness itself is B3-A1..A3's (StagePending.cs until they merge); LEVEL_CONFIG.awareRange is
// levelmode/config.js's (B3-T), passed in until its table is generated.
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    public static class LevelAdapter
    {
        /// <summary>
        /// adapter.js:13 levelAware: whether an enemy is aware of the player (the awareness' aggro or search). A world with no awareness has the
        /// stand-in: any awake enemy within `awareRange` (LEVEL_CONFIG.awareRange) of him, on the floor plan.
        /// </summary>
        public static bool LevelAware(World world, Fighter fighter, double awareRange)
        {
            if (fighter.Dormant == true || fighter.State == "out") return false;
            if (world.Stage?.Aware != null)
            {
                string state = StagePending.MindState(world, fighter.Id);
                return state == "aggro" || state == "search";
            }
            Fighter me = world.Fighters[0];
            return JsMath.Hypot(fighter.X[P.Pelvis * 3] - me.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] - me.X[P.Pelvis * 3 + 2]) <= awareRange;
        }

        /// <summary>adapter.js:24 levelRoused: he has the player, or is coming up out of his hiding at him (the awareness' `rise`).</summary>
        public static bool LevelRoused(World world, Fighter fighter, double awareRange) =>
            LevelAware(world, fighter, awareRange) || (fighter.Dormant != true && fighter.State != "out" && StagePending.MindState(world, fighter.Id) == "rise");

        /// <summary>adapter.js:29 levelFreePrisoner: the prisoner `id` (a spawn id) is let out (awareness.js freePrisoner).</summary>
        public static bool LevelFreePrisoner(World world, string id) => StagePending.FreePrisoner(world, id);

        /// <summary>
        /// adapter.js:37 levelResetMinds: after men are made new in place, every mind starts over and the followers come to the player's side; what
        /// the awareness keeps for the ending (civilians harmed) is kept. Nothing without the awareness.
        /// </summary>
        public static void LevelResetMinds(World world)
        {
            if (world.Stage.Aware == null) return;
            bool harmed = world.Stage.CiviliansHarmed;
            StagePending.CreateAwareness(world);
            world.Stage.CiviliansHarmed = harmed;
            StagePending.GatherFollowers(world);
        }

        /// <summary>adapter.js:46 levelTracksMark: the trackers' prints now (awareness.js tracksMark), for a checkpoint; null with none.</summary>
        public static object LevelTracksMark(World world) => StagePending.TracksMark(world);

        /// <summary>adapter.js:49 levelTracksRewind: a retry from a checkpoint: the prints since forgotten (awareness.js tracksRewind).</summary>
        public static void LevelTracksRewind(World world, object mark) => StagePending.TracksRewind(world, mark);
    }
}
