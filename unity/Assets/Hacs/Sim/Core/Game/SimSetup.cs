// src/sim.js:56-97 (slice C9a): a bout's level and world from its setup, line for line, as far as the ported modules reach. The world itself
// is physics.js createWorld (C7.1 part 1: Physics/Worlds.cs, behind Engine/Sim.cs CreateWorld), which CreateSim still takes as an argument. What is not ported is thrown
// where the source reaches it (NotPortedException): a level (simBattleNamed, musterLevel), the posts (standPosts). Battle Mode (armGenerals, B5r)
// is the caller's ArmGeneralsCall, as createWorld is (it reads the content).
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
        /// <summary>sim.js:62 simLevel(setup): the level a bout fights, null in the sandbox's ring (no `scenario`); a level needs the content (the overload below).</summary>
        public static IBoutLevel SimLevel(BoutSetup setup)
        {
            if (string.IsNullOrEmpty(setup.Scenario)) return null;
            throw new NotPortedException("sim.js:64 simLevel: a level's setup needs the content's scenarios (SimLevel(setup, scenarios))");
        }

        /// <summary>
        /// sim.js:62 simLevel(setup): the level a bout fights, null in the sandbox's ring (no `scenario`): :64 simBattleNamed (:57: the custom
        /// battle's customLevel, else scenarios.js battleOf), then :65 musterLevel when mustered.
        /// </summary>
        public static IBoutLevel SimLevel(BoutSetup setup, Scenarios scenarios)
        {
            if (string.IsNullOrEmpty(setup.Scenario)) return null;
            // :57 `key === CUSTOM_BATTLE.key ? customLevel(muster.battle) : battleOf(key)` (custombattle.js:32 CUSTOM_BATTLE.key 'custom').
            if (setup.Scenario == "custom") throw new NotPortedException("sim.js:57 custombattle.js customLevel (B6b)");
            IBoutLevel level = new ScenarioBoutLevel(scenarios.BattleOf(setup.Scenario), scenarios);
            if (setup.Muster != null) throw new NotPortedException("sim.js:65 muster.js musterLevel (B6b)");
            return level;
        }

        /// <summary>A level of scenarios.js as createSim reads it: its floor, rules and formation as the engine takes them, made once.</summary>
        public sealed class ScenarioBoutLevel : IBoutLevel
        {
            public readonly ScenarioLevel Level;
            private readonly Arena _arena;
            private readonly Rules _rules;
            private readonly LevelFormation _formation;

            public ScenarioBoutLevel(ScenarioLevel level, Scenarios scenarios)
            {
                Level = level;
                _arena = scenarios.ArenaOf(level);
                _rules = scenarios.RulesOf(level);
                _formation = LevelWorld.FormationOf(level.Formation, level.Key);
            }

            public Arena Arena => _arena;
            public Rules Rules => _rules;
            public object Formation => _formation;
            public string Climate => Level.Climate;
            /// <summary>A level of scenarios.js is no custom battle.</summary>
            public bool Custom => false;
            public object Guards => Level.Data["guards"].IsNullish ? null : Level.Data["guards"];
            public object Stage => Level.Stage.IsNullish ? null : Level.Stage;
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

        /// <summary>
        /// sim.js:87 armGenerals' call (battlegeneral.js armGenerals, B5r: AI/BattleGeneralFns.Arm.cs), handed in by the caller as createWorld is:
        /// it reads the content (the kit level guards are drawn by, armycost.js noBetterKit; a custom battle's retainers, randomarmy.js
        /// guardRetainer). `playerCorner`, `playerIndex`: the setup's general's; `custom`: the level's; `guards`: the level's own counts, or null.
        /// </summary>
        public delegate void ArmGeneralsCall(World world, string playerCorner, double playerIndex, bool custom, object guards);

        /// <summary>sim.js:77 createSim(setup): <see cref="CreateSim(BoutSetup, IBoutLevel, PlaceArenas, Func{WorldCall, World}, ArmGeneralsCall)"/> of simLevel(setup).</summary>
        public static World CreateSim(BoutSetup setup, PlaceArenas places, Func<WorldCall, World> createWorld, ArmGeneralsCall armGenerals = null) =>
            CreateSim(setup, SimLevel(setup), places, createWorld, armGenerals);

        /// <summary>
        /// sim.js:77 createSim(setup, level): the bout's world, made by <paramref name="createWorld"/> (physics.js:2321) from <see cref="WorldCallOf"/>,
        /// Battle Mode's generals by <paramref name="armGenerals"/> (:87; none handed in: not ported, it throws), then the two keys createSim adds
        /// to it, each last, in the source's order (:88 largeBattle, :91 simQuality: key-logged, A5a-null-2).
        /// </summary>
        public static World CreateSim(BoutSetup setup, IBoutLevel level, PlaceArenas places, Func<WorldCall, World> createWorld, ArmGeneralsCall armGenerals = null)
        {
            World world = createWorld(WorldCallOf(setup, level, places));
            // Battle Mode: each side's commander, his bump and his guards (:87 armGenerals, guards of randomarmy.js guardRetainer).
            if (setup.BattleMode)
            {
                if (armGenerals == null) throw new NotPortedException("sim.js:87 battlegeneral.js armGenerals (no ArmGeneralsCall handed in: it reads the content)");
                armGenerals(world, setup.General?.Corner, setup.General?.Index ?? 0, level?.Custom ?? false, level?.Guards);
            }
            world.LargeBattle = setup.LargeBattle ?? (level != null && level.Stage == null && TableDuelFns.LargeBattleOf(world));
            // :91 the quality tier the simulation's budget is read by (detailload.js SIM_BUDGET; none: 'high').
            world.SimQuality = setup.SimQuality ?? "high";
            if (setup.Posts != null) throw new NotPortedException("sim.js:93 standPosts");
            return world;
        }

        /// <summary>sim.js:92 `setup.simQuality ?? 'high'`: the quality tier the simulation's budget is read by.</summary>
        public static string SimQualityOf(BoutSetup setup) => setup.SimQuality ?? "high";
    }
}
