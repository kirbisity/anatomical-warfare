# Needs: slice B6a (the scenario levels' world 0 made by C#)

What a level hands createWorld, or the proof reads, that a file outside B6a's lane does not hold yet. Each level that waits on one is
Inconclusive in `Tests/Content/LevelWorld0Tests.cs`, its message naming the need; none is skipped as a pass.

| Need | Where | Source | Levels waiting on it | Whose |
|---|---|---|---|---|
| A place's lie for every level scene PLACE_ENV holds | `unity/Tools~/gen-placelie.mjs` PLACES holds `sengoku`, `colosseum`; `Tests/PlaceLieTablesTests.cs` asserts `Held()` is exactly those two and that `field` is refused | physics.js arenaOnItsGround :2303, env/lie.js envLieOf :76 | every level whose scene is a PLACE_ENV entry other than those two (agincourt, cajamarca, carrhae, catalaunian, cerignola, coastFort, edoMansion, field, hospitallerFort, jiangnan, mobei, pearlRiver, plain, sarhu, town scenes) | the lead: "a place is one more name in PLACES and a rerun", but the test's assertion is not B6a's to change |
| Orc loads its Tables without HACS's pack | `unity/dotnet-sim/orc/Program.cs:40-46` `Tables.Load(name => SimFiles.Read("Data", name))` | - | the 17 corpus fights PLAN-b2 section 8 found unloadable: the pack's registration (B6a's first commit) reaches them only through `HacsPack.LoadTables` | O2-4a / the lead |
