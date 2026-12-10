// HACS's content pack as the engine's Tables read it (ENGINE-ARCHITECTURE.md section 3, `HacsPack` that hands the pack to Tables.Load; slice
// E4b part 2 builds the first of it, the identity seam). The engine never names a module of the pack: the pack registers the modules whose
// table objects a world holds by reference, by source file and holder (Engine/Tables.Pack.cs ITablesPack), after the engine's own, in the
// order probe/identity.mjs TABLE_MODULES lists them.
//
// scenarios.js: a battle's world holds its scenario's own objects (scenarioWorld, scenarios.js:2790, `arena: scenario.arena, rules:
// scenario.rules`; scenarioFighters' men their outfits and accessories), so a probe record lists them as `scenarios.js:SCENARIOS.<key>.arena`
// and below. B6a: the pack holds SCENARIOS' levels as the engine's objects a world holds (Scenarios/PackModules.cs ScenariosModule: the Arena
// with its Works, the Rules, each man's BodyOutfit and accessories), read from the module's data (ScenariosTables, gen-scenarios.mjs), so a
// listed row binds to the Tables' object as the engine's own do; what the reader holds no field for (pyongyang's arena terrain, a getter, B7)
// stays its data node and loads unfit, reported (SnapshotCodec.UnfitTableRows). scenarios.js's other exports (LEGION, WEATHER_MIST, ...) share
// objects with SCENARIOS: such a row is listed at its first path (LEGION.arena) and resolved at SCENARIOS' (identity.mjs NODE_MODULES,
// TableAliases.g.cs).
//
// A4 (E4b part 2, PARITY D34): every module of A4c's by-reference census that is HACS's, in TABLE_MODULES' order after the engine's own:
// - armythemes.js: B6a, ARMY_THEMES' crests and badges a battle's men hold in their outfit inputs (PackModules.cs ArmyThemesModule).
// - props/arenasize.js: ArenaSizeTables (gen-arenasize), COLOSSEUM, SUBWAY_ARENA, PLACE_ARENAS; a world's arena is one of them (scenario
//   subway, a place's createSim), which is the engine's Arena (census) there, so those rows load unfit until the places hold an Arena (C9).
// - levelmode/awareness.js, levelmode/presets.js, places/pyongyang.js, the five story battles and the nine level stages: no table yet; their
//   objects are held in the levels (world.stage) and a story battle's arena, which C9 ports.
// - scenarios.js, as E4b part 2 left it.
// A module's rows that load unfit are reported (SnapshotCodec.UnfitTableRows) and listed again on save; none is bound to a copy.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed class HacsPack : ITablesPack
    {
        /// <summary>The engine's Tables with HACS's pack (<see cref="Tables.Load(Func{string, string}, ITablesPack)"/>).</summary>
        public static Tables LoadTables(Func<string, string> readData) => Tables.Load(readData, new HacsPack());

        /// <summary>
        /// SCENARIOS' table objects as these Tables hold them (the very objects the codec binds a record's rows to, so a world the content makes
        /// holds them as the JS's does and a save lists them); a module of its own where the Tables were loaded without the pack.
        /// </summary>
        public static OrderedMap<string, ScenarioObjects> ScenariosOf(Tables t, ScenariosTables tables) =>
            new SnapshotCodec(t).TableObjectAt("scenarios.js:SCENARIOS") as OrderedMap<string, ScenarioObjects> ?? new ScenariosModule(tables).Scenarios;

        /// <summary>ARMY_THEMES' table objects as these Tables hold them (as <see cref="ScenariosOf"/>).</summary>
        public static OrderedMap<string, ArmyThemeObjects> ArmyThemesOf(Tables t, ArmyThemesTables tables) =>
            new SnapshotCodec(t).TableObjectAt("armythemes.js:ARMY_THEMES") as OrderedMap<string, ArmyThemeObjects> ?? new ArmyThemesModule(tables).ArmyThemes;

        private const string Levels ="a level's own table, held whole at world.stage; levelmode is not ported yet (C9)";
        private const string StoryBattles = "a story battle's own table (its arena, ground and water); the story battles are not ported yet (C9)";

        public void RegisterIdentityModules(Action<string, object> register, Func<string, string> readData)
        {
            register("armythemes.js", new ArmyThemesModule(ArmyThemesTables.Load()));
            register("props/arenasize.js", ArenaSizeTables.Load(readData));
            register("levelmode/awareness.js", new NoTableYet("AWARE, a level's awareness config (world.stage.aware.config); " + Levels));
            register("levelmode/presets.js", new NoTableYet("LEVEL_PRESETS, a level's spawned men's inputs; " + Levels));
            register("places/pyongyang.js", new NoTableYet("PYONGYANG_PLACE and PYONGYANG_WEATHER, a level's town weather; " + Levels));
            register("scenarios.js", new ScenariosModule(ScenariosTables.Load()));
            register("story/battles/01-suppression.js", new NoTableYet(StoryBattles));
            register("story/battles/02-wokou.js", new NoTableYet(StoryBattles));
            register("story/battles/04-byeokjegwan.js", new NoTableYet(StoryBattles));
            register("story/battles/06-liaodong.js", new NoTableYet(StoryBattles));
            register("story/battles/08-hunriver.js", new NoTableYet(StoryBattles));
            register("levelmode/stages/dnbuild.js", new NoTableYet(Levels));
            register("levelmode/stages/dunnottar-sewer.js", new NoTableYet(Levels));
            register("levelmode/stages/dunnottar-chapel.js", new NoTableYet(Levels));
            register("levelmode/stages/dunnottar-vault.js", new NoTableYet(Levels));
            register("levelmode/stages/dunnottar-light.js", new NoTableYet(Levels));
            register("levelmode/stages/dunnottar.js", new NoTableYet(Levels));
            register("levelmode/stages/pyongyang-night.js", new NoTableYet(Levels));
            register("levelmode/stages/testyard-vault.js", new NoTableYet(Levels));
            register("levelmode/stages/testyard.js", new NoTableYet(Levels));
        }
    }
}
