// HACS's content pack as the engine's Tables read it (ENGINE-ARCHITECTURE.md section 3, `HacsPack` that hands the pack to Tables.Load; slice
// E4b part 2 builds the first of it, the identity seam). The engine never names a module of the pack: the pack registers the modules whose
// table objects a world holds by reference, by source file and holder (Engine/Tables.Pack.cs ITablesPack), after the engine's own, in the
// order probe/identity.mjs TABLE_MODULES lists them.
//
// scenarios.js: a battle's world holds its scenario's own objects (scenarioWorld, scenarios.js:2790, `arena: scenario.arena, rules:
// scenario.rules`), so a probe record lists them as `scenarios.js:SCENARIOS.<key>.arena` and below. The pack holds SCENARIOS as the nodes of
// its data file (Sim/Data/scenarios.json; the levels are not ported yet, slice C9), which every path of SCENARIOS resolves in. The world's
// places are the engine's census classes (Arena, Works, Rules), so a listed scenario row loads as a new object of its class and is listed
// again when saved (SnapshotCodec.UnfitTableRows, E2's known gap), until the levels' port holds a scenario's arena as the engine's Arena.
// scenarios.js's other exports (LEGION, WEATHER_MIST, ...) share objects with SCENARIOS, which the data file holds only there: such a row is
// listed at its first path (LEGION.arena) and resolved at SCENARIOS' (identity.mjs NODE_MODULES, TableAliases.g.cs).
//
// A4 (E4b part 2, PARITY D34): every module of A4c's by-reference census that is HACS's, in TABLE_MODULES' order after the engine's own:
// - armythemes.js: no table yet (NoTableYet); a battle's men hold ARMY_THEMES' crests and badges in their outfit inputs.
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

        private const string Levels = "a level's own table, held whole at world.stage; levelmode is not ported yet (C9)";
        private const string StoryBattles = "a story battle's own table (its arena, ground and water); the story battles are not ported yet (C9)";

        public void RegisterIdentityModules(Action<string, object> register, Func<string, string> readData)
        {
            register("armythemes.js", new NoTableYet("ARMY_THEMES, the crests and badges a battle's men wear (outfit inputs); no C# table yet (the cast, C9)"));
            register("props/arenasize.js", ArenaSizeTables.Load(readData));
            register("levelmode/awareness.js", new NoTableYet("AWARE, a level's awareness config (world.stage.aware.config); " + Levels));
            register("levelmode/presets.js", new NoTableYet("LEVEL_PRESETS, a level's spawned men's inputs; " + Levels));
            register("places/pyongyang.js", new NoTableYet("PYONGYANG_PLACE and PYONGYANG_WEATHER, a level's town weather; " + Levels));
            register("scenarios.js", new ScenariosModule(Data.Parse(readData("scenarios.json"), "scenarios.json")["tables"]["SCENARIOS"]));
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

        /// <summary>scenarios.js's exported table the pack holds: SCENARIOS, as its data file's nodes.</summary>
        private sealed class ScenariosModule
        {
            public readonly DataNode Scenarios;

            public ScenariosModule(DataNode scenarios) { Scenarios = scenarios; }
        }
    }
}
