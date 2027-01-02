// src/sim.js:56-97 (slice C9a): a bout's level and world from its setup, line for line, as far as the ported modules reach. The world itself
// is physics.js createWorld (C7.1 part 1: Physics/Worlds.cs, behind Engine/Sim.cs CreateWorld), which CreateSim still takes as an argument. What is not ported is thrown
// where the source reaches it (NotPortedException). The posts (standPosts, E-MODES) are Modes/BenchPosts.cs. Battle Mode (armGenerals, B5r) is the caller's ArmGeneralsCall,
// as createWorld is (it reads the content). A level (simBattleNamed, musterLevel: B6d) is the content's: SimLevel takes its Scenarios, Muster and CustomBattles.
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

        /// <summary>sim.js:62 simLevel(setup) of a set battle, not mustered: <see cref="SimLevel(BoutSetup, Scenarios, Muster, CustomBattles)"/> without the muster's content.</summary>
        public static IBoutLevel SimLevel(BoutSetup setup, Scenarios scenarios) => SimLevel(setup, scenarios, null, null);

        /// <summary>
        /// sim.js:62 simLevel(setup): the level a bout fights, null in the sandbox's ring (no `scenario`): :64 simBattleNamed (:57: the custom
        /// battle's customLevel of its muster's battle, else scenarios.js battleOf), then :65 musterLevel when mustered (`setup.muster` a
        /// MusterSetup: muster.js's, or custombattle.js customSetup's). A mustered setup needs the content's Muster, the custom battle its
        /// CustomBattles: thrown where not given.
        /// </summary>
        public static IBoutLevel SimLevel(BoutSetup setup, Scenarios scenarios, Muster muster, CustomBattles custom)
        {
            if (string.IsNullOrEmpty(setup.Scenario)) return null;
            if (setup.Muster != null && !(setup.Muster is MusterSetup)) throw new ArgumentException("sim.js:65 setup.muster: a MusterSetup (muster.js musterLevel's setup), not a " + setup.Muster.GetType().Name);
            var mustered = (MusterSetup)setup.Muster;
            ScenarioLevel level = SimBattleNamed(setup.Scenario, mustered, scenarios, custom);
            // :65 `setup.muster ? musterLevel(level, setup.muster) : level`
            if (mustered != null) level = (muster ?? throw new InvalidOperationException("sim.js:65 musterLevel: a mustered setup needs the content's Muster")).MusterLevel(level, mustered);
            return setup.Scenario == CustomKey ? new CustomBoutLevel(level, custom?.StreetOf(level.Scene)) : (IBoutLevel)new ScenarioBoutLevel(level, scenarios);
        }

        /// <summary>custombattle.js:32 CUSTOM_BATTLE.key: the custom battle's key where a level's would be.</summary>
        private const string CustomKey = "custom";

        /// <summary>sim.js:57 simBattleNamed(key, muster): `key === CUSTOM_BATTLE.key ? customLevel(muster.battle) : battleOf(key)`.</summary>
        public static ScenarioLevel SimBattleNamed(string key, MusterSetup muster, Scenarios scenarios, CustomBattles custom)
        {
            if (key != CustomKey) return scenarios.BattleOf(key);
            if (custom == null) throw new InvalidOperationException("sim.js:58 the custom battle's level needs the content's CustomBattles");
            // (`muster.battle` of no muster: the source's TypeError.)
            if (muster == null) throw new NullReferenceException("sim.js:58 customLevel(muster.battle): the custom battle has no muster");
            return custom.CustomLevelOf(muster.Battle).Level;
        }

        /// <summary>
        /// The custom battle's level (custombattle.js customLevel, mustered) as createSim reads it: its floor (the ground's plain `arena`, no
        /// works: a ground with works is pyongyang's, B7's, thrown before here), no rules, its formation, `custom`, its guards; made once.
        /// </summary>
        public sealed class CustomBoutLevel : IBoutLevel
        {
            public readonly ScenarioLevel Level;
            private readonly Arena _arena;
            private readonly Rules _rules;
            private readonly LevelFormation _formation;

            /// <param name="street">The solids of a ground that has its own (CustomBattles.StreetOf: inside Pyongyang); null for the others.</param>
            public CustomBoutLevel(ScenarioLevel level, TerrainData street)
            {
                Level = level;
                _arena = LevelWorld.ArenaOf(level.Arena, level.Key);
                if (_arena != null && street != null) { _arena.Terrain = street; _arena.JsSet("terrain"); }
                _rules = LevelWorld.RulesOf(level.Rules, level.Key);
                _formation = LevelWorld.FormationOf(level.Formation, level.Key);
            }

            public Arena Arena => _arena;
            public Rules Rules => _rules;
            public object Formation => _formation;
            public string Climate => Level.Climate;
            /// <summary>sim.js:87 `Boolean(level?.custom)`.</summary>
            public bool Custom => Level.Data["custom"].Truthy;
            public object Guards => Level.Data["guards"].IsNullish ? null : Level.Data["guards"];
            public object Stage => Level.Stage.IsNullish ? null : Level.Stage;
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
            /// <summary>The level's own `timeLimit` (s): when it is judged at the latest, for a battle that is long by its nature (BattleEnd.BattleTimeLimit); null: the game's.</summary>
            public double? TimeLimit => Level.Data["timeLimit"].IsNullish ? (double?)null : Level.Data["timeLimit"].Number();
        }

        /// <summary>sim.js:78-80: the floor (the level's, else the place's), the rules, and createWorld's arguments.</summary>
        public static WorldCall WorldCallOf(BoutSetup setup, IBoutLevel level, PlaceArenas places)
        {
            Arena arena = level?.Arena ?? setup.Floor ?? places.Of(setup.Place);
            // (Men at their posts, `posts`, are no company: no standard is raised among them, nobody forms up on a leader.)
            Rules rules = level?.Rules ?? (setup.Posts != null ? new Rules { NoStandards = true } : null);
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
                TimeLimit = (level as ScenarioBoutLevel)?.TimeLimit,
                HeldGround = level is ScenarioBoutLevel fought ? GroundToHold.Of(fought.Level.Key) : null,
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
            // The sandbox's ring takes the large-battle tables too past TABLE_DUEL.from men (owner 2026-12-14, D-SANDBOX-LOD: its big fights change
            // for speed, as the custom battle's did); a level's stage still never does.
            world.LargeBattle = setup.LargeBattle ?? (((setup.Mode == "sandbox" && world.Fighters != null) || (level != null && level.Stage == null)) && TableDuelFns.LargeBattleOf(world));
            // :91 the quality tier the simulation's budget is read by (detailload.js SIM_BUDGET; none: 'high').
            world.SimQuality = setup.SimQuality ?? "high";
            // :93 where the men stand, and whether the blue side holds its ground (testbench.js's benches: Modes/BenchPosts.cs).
            if (setup.Posts != null) Modes.BenchPosts.Stand(world, PostsOf(setup));
            // The made faces the men wear (drawn only: HrplFaceRecords reads them by the man's name).
            if (setup.Entries != null)
                for (int i = 0; i < setup.Entries.Count; i++)
                {
                    BoutEntry entry = setup.Entries[i];
                    if (entry.Face == null || entry.Inputs?.Name == null) continue;
                    if (world.MadeFaces == null) world.MadeFaces = new Hacs.Sim.Foundation.OrderedMap<string, Hacs.Sim.Foundation.OrderedMap<string, JsValue>>();
                    world.MadeFaces[entry.Inputs.Name] = entry.Face;
                }
            return world;
        }

        /// <summary>The setup's posts as standPosts reads them; any other kind (a page's plain JSON: LiveSetup) is not read here.</summary>
        private static Modes.StandPosts PostsOf(BoutSetup setup) =>
            setup.Posts as Modes.StandPosts ?? throw new NotPortedException("sim.js:93 standPosts of a " + setup.Posts.GetType().Name + " (the typed posts are Modes.StandPosts)");

        /// <summary>sim.js:92 `setup.simQuality ?? 'high'`: the quality tier the simulation's budget is read by.</summary>
        public static string SimQualityOf(BoutSetup setup) => setup.SimQuality ?? "high";
    }
}
