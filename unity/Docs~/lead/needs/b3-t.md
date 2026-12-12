# Needs: slice B3-T (the level tables as data)

What B3-T could not do in its own files. For the lead.

| What | Where | Whose | What it costs now |
|---|---|---|---|
| A camelCase export's path back | Engine/SnapshotTables.cs FieldOfExport / ExportOfField (PathOf) | engine | testyard-vault.js exports `testVault`; its holder field is `Testvault` (FieldOfExport), whose ExportOfField is `TESTVAULT`. Resolve("levelmode/stages/testyard-vault.js:testVault") finds the vault, but PathOf(vault) is `levelmode/stages/testyard-vault.js:TESTVAULT`, a path no module exports: a level world made in C# (not loaded) that holds TESTYARD would be saved listing its vault there, where the JS lists `testVault`. A loaded world keeps the paths it was loaded at, so the records round-trip. Fix: PathOf could check ExportOfField against the module's exports (or take the export's name from the holder). |
| places/pyongyang.js's tables | HacsPack.cs `places/pyongyang.js` NoTableYet | B7 (parked) | pyongyang-night.js PYONGYANG_NIGHT's townWeather holds PYONGYANG_PLACE.fog and PYONGYANG_WEATHER.night.mist, so a record holding PYONGYANG_NIGHT loads it and its townWeather unfit, "lacks the source's sharing below it" (new objects equal to the pack's), until B7 gives the place its table. |
| scenarios.js's pyongyang arena terrain | Content/Scenarios/PackModules.cs (ScenariosModule), ScenariosTables | B6 / B7 | level-pyongyangNight (Tests/Probes~/b3-t) lists `scenarios.js:SCENARIOS.pyongyang.arena.terrain.solids[0..2].heights`, which the pack does not hold (the pyongyang arena's `terrain` is a getter the data does not call), so the record does not load with HACS's pack: "row 133 is listed as the table object ... which these Tables do not hold". LevelTablesTests reads it without its scenarios.js listing to prove the level rows bind; the tripwire LevelTablesTests.ThePyongyangNightRecordStillLacksTheScenariosTerrain fails once the pack holds it. |

Not reached (their harness is another slice's): test/riseandrun.test.js:52 and :93 (riseAlone, tools/getting-up.js) with levelPreset('pyFather'),
('pyDaughter'), ('demonOdachi'), ('forger'). LevelPresets.Preset is what they need of B3-T.
