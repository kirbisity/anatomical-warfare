// HACS's content pack as the engine's Tables read it (ENGINE-ARCHITECTURE.md section 3, `HacsPack` that hands the pack to Tables.Load; slice
// E4b part 2 builds the first of it, the identity seam). The engine never names a module of the pack: the pack registers the modules whose
// table objects a world holds by reference, by source file and holder (Engine/Tables.Pack.cs ITablesPack), after the engine's own, in the
// order probe/identity.mjs TABLE_MODULES lists them.
//
// scenarios.js: a battle's world holds its scenario's own objects (scenarioWorld, scenarios.js:2790, `arena: scenario.arena, rules:
// scenario.rules`; scenarioFighters' men their outfits and accessories), so a probe record lists them as `scenarios.js:SCENARIOS.<key>.arena`
// and below. B6a: the pack holds SCENARIOS' levels as the engine's objects a world holds (Scenarios/PackModules.cs ScenariosModule: the Arena
// with its Works, the Rules, each man's BodyOutfit and accessories), read from the module's data (ScenariosTables, gen-scenarios.mjs), so a
// listed row binds to the Tables' object as the engine's own do; pyongyang's arena terrain, a getter (scenarios.js:2521), is the place's floor
// that B7's PlacesPack.PlacedModules gives the module (PyongyangTown.TownTerrain). scenarios.js's other exports (LEGION, WEATHER_MIST, ...) share
// objects with SCENARIOS: such a row is listed at its first path (LEGION.arena) and resolved at SCENARIOS' (identity.mjs NODE_MODULES,
// TableAliases.g.cs).
//
// A4 (E4b part 2, PARITY D34): every module of A4c's by-reference census that is HACS's, in TABLE_MODULES' order after the engine's own:
// - armythemes.js: B6a, ARMY_THEMES' crests and badges a battle's men hold in their outfit inputs (PackModules.cs ArmyThemesModule).
// - props/arenasize.js: ArenaSizeTables (gen-arenasize), COLOSSEUM, SUBWAY_ARENA, PLACE_ARENAS; a world's arena is one of them (scenario
//   subway, a place's createSim), which is the engine's Arena (census) there, so those rows load unfit until the places hold an Arena (C9).
// - levelmode/awareness.js, levelmode/presets.js and the nine level stages: B3-T, Levels/LevelTables.cs's holders over one LevelObjects
//   (gen-stages.mjs), each object the class of the place a world holds it at (world.stage.def, world.stage.aware.config, ...).
// - places/pyongyang.js: B7's place (Places/PlacesPack.cs). Every module registered here passes through its PlacedModules, which gives the
//   place's own holder (PyongyangModule: PYONGYANG_PLACE, PYONGYANG_WEATHER, which pyongyang-night.js's town weather holds) and scenarios.js's
//   pyongyang arena its floor; so these Tables are the places' (PlacesPack.LoadTables is LoadTables).
// - the five story battles (a story battle's arena, C9): no table yet.
// - scenarios.js, as E4b part 2 left it.
// A module's rows that load unfit are reported (SnapshotCodec.UnfitTableRows) and listed again on save; none is bound to a copy.
using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed class HacsPack : ITablesPack
    {
        /// <summary>The content pack the modules are read from (C-CUT, CONTENT-PACK.md section 3); null: the game's, DataFolder.Content().</summary>
        private readonly DataFolder _content;

        public HacsPack() : this(null) { }

        /// <summary>HACS's pack over the content pack <paramref name="content"/> (null: the game's).</summary>
        public HacsPack(DataFolder content) { _content = content; }

        /// <summary>The engine's Tables with HACS's pack (<see cref="Tables.Load(Func{string, string}, ITablesPack)"/>).</summary>
        public static Tables LoadTables(Func<string, string> readData) => Tables.Load(readData, new HacsPack());

        /// <summary>The engine's Tables with HACS's pack read from <paramref name="content"/>, its items (the item tables' own data, K-PACK) as well.</summary>
        public static Tables LoadTables(Func<string, string> readData, DataFolder content) => Tables.Load(readData, content, new HacsPack(content));

        /// <summary>
        /// SCENARIOS' table objects as these Tables hold them (the very objects the codec binds a record's rows to, so a world the content makes
        /// holds them as the JS's does and a save lists them); a module of its own where the Tables were loaded without the pack.
        /// </summary>
        public static OrderedMap<string, ScenarioObjects> ScenariosOf(Tables t, ScenariosTables tables) =>
            new SnapshotCodec(t).TableObjectAt("scenarios.js:SCENARIOS") as OrderedMap<string, ScenarioObjects> ?? new ScenariosModule(tables).Scenarios;

        /// <summary>ARMY_THEMES' table objects as these Tables hold them (as <see cref="ScenariosOf"/>).</summary>
        public static OrderedMap<string, ArmyThemeObjects> ArmyThemesOf(Tables t, ArmyThemesTables tables) =>
            new SnapshotCodec(t).TableObjectAt("armythemes.js:ARMY_THEMES") as OrderedMap<string, ArmyThemeObjects> ?? new ArmyThemesModule(tables).ArmyThemes;

        private const string StoryBattles = "a story battle's own table (its arena, ground and water); the story battles are not ported yet (C9)";

        public void RegisterIdentityModules(Action<string, object> register, Func<string, string> readData)
        {
            // B7 (needs/b7.md 1): every holder passes through the places (one PlacedModules per Tables, as the source makes each place once).
            var places = new PlacesPack.PlacedModules(readData);
            Action<string, object> put = (file, holder) => register(file, places.Placed(file, holder));
            DataFolder content = _content ?? DataFolder.Content();
            put("armythemes.js", new ArmyThemesModule(ArmyThemesTables.Load(content)));
            put("props/arenasize.js", ArenaSizeTables.Load(readData));
            // B3-T: the level modules' holders over one LevelObjects (Levels/LevelTables.cs, gen-stages.mjs), so what they share is one object.
            LevelTables levels = LevelTables.Load();
            put("levelmode/awareness.js", levels.Awareness);
            put("levelmode/presets.js", levels.Presets);
            // The place's own holder is the places' (Placed: PyongyangModule); none here, so a Placed that gave none fails the load.
            put("places/pyongyang.js", null);
            put("scenarios.js", new ScenariosModule(ScenariosTables.Load(content)));
            put("story/battles/01-suppression.js", new NoTableYet(StoryBattles));
            put("story/battles/02-wokou.js", new NoTableYet(StoryBattles));
            put("story/battles/04-byeokjegwan.js", new NoTableYet(StoryBattles));
            put("story/battles/06-liaodong.js", new NoTableYet(StoryBattles));
            put("story/battles/08-hunriver.js", new NoTableYet(StoryBattles));
            put("levelmode/stages/dnbuild.js", levels.Dnbuild);
            put("levelmode/stages/dunnottar-sewer.js", levels.DunnottarSewer);
            put("levelmode/stages/dunnottar-chapel.js", levels.DunnottarChapel);
            put("levelmode/stages/dunnottar-vault.js", levels.DunnottarVault);
            put("levelmode/stages/dunnottar-light.js", levels.DunnottarLight);
            put("levelmode/stages/dunnottar.js", levels.Dunnottar);
            put("levelmode/stages/pyongyang-night.js", levels.PyongyangNight);
            put("levelmode/stages/testyard-vault.js", levels.TestyardVault);
            put("levelmode/stages/testyard.js", levels.Testyard);
        }
    }
}
