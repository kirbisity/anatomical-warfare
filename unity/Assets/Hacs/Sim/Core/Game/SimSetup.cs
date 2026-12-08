// src/sim.js:56-97 (slice C9a): a bout's level and world from its setup, line for line, as far as the ported modules reach. The world itself
// is physics.js createWorld (C7.1 part 1: Physics/Worlds.cs, behind Engine/Sim.cs CreateWorld), which CreateSim still takes as an argument. What is not ported is thrown
// where the source reaches it (NotPortedException): a level (simBattleNamed, musterLevel), Battle Mode (armGenerals), the posts (standPosts).
// Where the source names content here (the game may: ENGINE-ARCHITECTURE.md section 2): :57-58 CUSTOM_BATTLE.key, customLevel and battleOf;
// :78 PLACE_ARENAS; :87 randomarmy.js guardRetainer.
using System;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Game
{
    public static class SimSetup
    {
        /// <summary>sim.js:62 simLevel(setup): the level a bout fights, null in the sandbox's ring (no `scenario`).</summary>
        public static IBoutLevel SimLevel(BoutSetup setup)
        {
            if (string.IsNullOrEmpty(setup.Scenario)) return null;
            // :64-65 `simBattleNamed(setup.scenario, setup.muster)` (:57: custombattle.js customLevel or scenarios.js battleOf), then
            // muster.js musterLevel when mustered.
            throw new NotPortedException("sim.js:64 simLevel: scenarios.js battleOf, custombattle.js customLevel, muster.js musterLevel (the levels: after the flagship duels)");
        }

        /// <summary>sim.js:78-80: the floor (the level's, else the place's), the rules, and createWorld's arguments.</summary>
        public static WorldCall WorldCallOf(BoutSetup setup, IBoutLevel level, PlaceArenas places)
        {
            Arena arena = level?.Arena ?? places.Of(setup.Place);
            // (Men at their posts, `posts`, are no company: `{ noStandards: true }`, a key the engine's Rules does not have yet.)
            Rules rules = level?.Rules;
            if (rules == null && setup.Posts != null) throw new NotPortedException("sim.js:80 the posts' rules `{ noStandards: true }` (testbench.js standPosts)");
            return new WorldCall
            {
                Entries = setup.Entries,
                Seed = setup.Seed,
                Arena = arena,
                Rules = rules,
                Formation = level?.Formation,
                Place = setup.Place,
                Climate = level?.Climate,
                General = setup.General,
            };
        }

        /// <summary>sim.js:77 createSim(setup): <see cref="CreateSim(BoutSetup, IBoutLevel, PlaceArenas, Func{WorldCall, World})"/> of simLevel(setup).</summary>
        public static World CreateSim(BoutSetup setup, PlaceArenas places, Func<WorldCall, World> createWorld) => CreateSim(setup, SimLevel(setup), places, createWorld);

        /// <summary>
        /// sim.js:77 createSim(setup, level): the bout's world, made by <paramref name="createWorld"/> (physics.js:2321) from <see cref="WorldCallOf"/>,
        /// then the two keys createSim adds to it, each last, in the source's order (:88 largeBattle, :91 simQuality: key-logged, A5a-null-2).
        /// </summary>
        public static World CreateSim(BoutSetup setup, IBoutLevel level, PlaceArenas places, Func<WorldCall, World> createWorld)
        {
            World world = createWorld(WorldCallOf(setup, level, places));
            // Battle Mode: each side's commander, his bump and his guards (:87 armGenerals, guards of randomarmy.js guardRetainer).
            if (setup.BattleMode) throw new NotPortedException("sim.js:87 battlegeneral.js armGenerals");
            world.LargeBattle = setup.LargeBattle ?? (level != null && level.Stage == null && TableDuelFns.LargeBattleOf(world));
            world.JsSet("largeBattle");
            // :91 the quality tier the simulation's budget is read by (detailload.js SIM_BUDGET; none: 'high').
            world.SimQuality = setup.SimQuality ?? "high";
            world.JsSet("simQuality");
            if (setup.Posts != null) throw new NotPortedException("sim.js:93 standPosts");
            return world;
        }

        /// <summary>sim.js:92 `setup.simQuality ?? 'high'`: the quality tier the simulation's budget is read by.</summary>
        public static string SimQualityOf(BoutSetup setup) => setup.SimQuality ?? "high";
    }
}
