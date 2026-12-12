# Needs: lane P-BAKE-R (the baked place format and the sim's reader, PARITY D57)

The format: `unity/Docs~/lead/BAKED-PLACE.md`. The Mac's contract: `needs/mac-p-bake.md`. Code: `Sim/Core/Content/Places/BakedPlace.cs`
(model, `ArenaOf`), `BakedPlace.Read.cs` (strict reader), `BakedPlace.Write.cs` (canonical text, chunk files), `BakedPlaceExport.cs`
(bake from the sim's own data, `SameFloor`). Files: `StreamingAssets/Content/places/{field,pyongyangtown,sarhu}.json`. Tests:
`Sim/Tests/Places/BakedPlaceTests.cs`.

## Proof

Each level's world 0 (seed 1) made by the C# as LevelWorld0Tests makes it, then again with the level's floor read from the committed
baked file (`BakedPlace.Of(pack, place).ArenaOf("main", config)` as the call's arena). The floors are equal by value (`SameFloor`: every
number by its bits, compiled solids, the grid) and the worldHash is equal at world 0 and after each of 60 think-then-step steps (1/60 s):

| Place (level) | What it holds | World 0 | Step 60 | Hand-built (world 0, step 60) |
|---|---|---|---|---|
| field (thirty) | the lie's land, 49 x 22 cells, floor 22.25 x 9, camps false | a2f979d8 | 45257375 | a2f979d8, 45257375 |
| pyongyangtown (pyongyang) | 931 solids in the place's frame, floor at PY_TOWN_FIGHT.at [60, 0], 26 x 15 | b36ec7f0 | 7770986a | b36ec7f0, 7770986a |
| sarhu (byeokjegwan) | one mud field (soft ground), floor 24 x 14 | d053e0d1 | 06302dd3 | d053e0d1, 06302dd3 |

- The committed files are the exporter's text from those worlds (the test holds file == fresh export), not typed by hand.
- Round trip: each file read, written, read is the same text, and the floors from both readings are equal; the field's land cut into
  16-cell chunk files reads back the same; a broken shared chunk edge, a missing chunk, a wrong corner count and an unknown key are refused.
- Mutation: the height parse made to round each height to float (BakedPlace.Read.cs FieldOf) turned
  `TheBakedFloorFightsAsTheHandBuilt(thirty, field)` and `ReadWriteReadIsTheSameTextAndData(field)` red (the two places without a land
  field stayed green, as they should), then was restored; the restored run is the green one above (11 passed).

## Needs

| Need | From | Why |
|---|---|---|
| Wire a baked place into the game, place by place | the family lanes, the lead | Nothing reads `places/` yet: a level's arena comes from scenarios.js, a duel's from `PlaceArenas.Of` (`SimSetup.WorldCallOf`). Swapping in `BakedPlace.Of(...).ArenaOf(...)` is the proof's own path. |
| A floor with no land should not ask the lie | the wiring lane, the engine's owner | createWorld lays `PLACE_ENV`'s lie under an Arena with no `works.ground`; sarhu matches only because its lie lays nothing under its floor. An empty `ground` list or a baked place skipping the lie fixes it. |
| Walls, stakes, ditches, breach, ladders, gatehouse, placeDraws as place data? | the lead | v1 holds land, soft ground and solids; the exporter refuses the others. They are the levels' today; a fortress's walls may be the place's (v2). |
| Spawn and start areas, a per-cell ground-kind map, reading `surface` | the lead, the modes | Not read by the sim today; reserved for v2 (BAKED-PLACE.md section 9). |
| The editor baker | the MacBook | needs/mac-p-bake.md. |
| Agincourt's `.hland` as a baked place | a family lane | Its field is a place-level `ground`; not converted here. |
