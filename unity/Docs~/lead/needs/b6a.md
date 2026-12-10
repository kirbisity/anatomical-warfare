# Needs: slice B6a (the scenario levels' world 0 made by C#)

What a level hands createWorld, or the proof reads, that a file outside B6a's lane does not hold yet. Each level that waits on one is
Inconclusive in `Tests/Content/LevelWorld0Tests.cs`, its message naming the need; none is skipped as a pass.

| Need | Where | Source | Levels waiting on it | Whose |
|---|---|---|---|---|
| A place's lie for every level scene PLACE_ENV holds | `unity/Tools~/gen-placelie.mjs` PLACES holds `sengoku`, `colosseum`; `Tests/PlaceLieTablesTests.cs:52-54` asserts `Held()` is exactly those two and that `field` is refused | physics.js arenaOnItsGround :2303, env/lie.js envLieOf :76 | every level whose scene is a PLACE_ENV entry other than sengoku: canton, carrhae, catalaunian, hattin, legion, mobei, rebellion, sanyuanli, thirty (cast ported), and agincourt, ainJalut, byeokjegwan, cajamarca, cerignola, malta, mohi, nanjing, otumba, pavia, qiJiguang, rhodes, ronin47, sarhu, tumu, wokou, zeelandia (cast still B6a's) | the lead: "a place is one more name in PLACES and a rerun", but the test's assertion is not B6a's to change |
| Orc loads its Tables without HACS's pack | `unity/dotnet-sim/orc/Program.cs:40-46` `Tables.Load(name => SimFiles.Read("Data", name))` | - | none of the levels; the 17 corpus fights PLAN-b2 section 8 found unloadable reach the pack's registration (74ed501a) only through `HacsPack.LoadTables` | O2-4a / the lead |
| props/arenasize.js's floors as the engine's Arena | `Content/Places/ArenaSizeTables.g.cs` (gen-arenasize.mjs): SUBWAY_ARENA, PLACE_ARENAS are PlaceArena | scenarios.js subway `arena: SUBWAY_ARENA` | subway (equal; its seed-1 record excuses 2 rows the replay itself loads unfit) | B10a / C9 |
