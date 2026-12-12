# Needs: slice B6d (random armies, the unit editor, custom battles; B6c's Part 2 continued)

What B6d reaches that a file outside its lane does not hold (as of pilot-next 40263039, merged at 4b9fc6e6, and B7's ef5162fd, merged at
5ed4e96b: Worlds.cs's SpacedRoom and PlaceWings still private). B6c's table (needs/b6c.md) is superseded for the rows below; B6b's
(needs/b6b.md) still stands for `world.detailLoad`, `Rules.noStandards`, `standingHold` and `armGenerals` (createSim's Battle Mode: every
world 0 here is createWorld's world, before it).

## Waiting on a file outside B6d's lane

| Need | Where | Source | What waits on it |
|---|---|---|---|
| physics.js `spacedRoom(team, order, arena, front, riding)` reachable from Content, taking the caller's `riding` (muster.js passes `musterRides`) | `Core/Physics/Worlds.cs` `SpacedRoom` (private; lane B3-S is making it internal) | muster.js:219 drawUp's `'level'` order | `Content/Setups/MusterPhysicsPending.cs` `SpacedRoom` throws NotPortedException naming B3-S; `Muster.DrawUp(..., "level")` is ported in full over it. `MusterLevelOrderTests.TheLevelsOwnOrderIsWhereCreateWorldPutsThem` is `[Ignore("waits on B3-S's Worlds.cs")]` (every level it takes draws up in 'level'); `MusterLevelOrderTests.EverySideDrawnUpInEachShape` compares every shape that reaches neither pending function now and ends Inconclusive naming the rest |
| formation.js `placeWings(riders, sign, { wings }, { front, width }, arena, place)` reachable from Content, with a `place(index, x, z)` callback over plain riders (drawUp's riders are no Fighters; `horse` 0 by 0) | `Core/Physics/Worlds.cs` `PlaceWings` (private, over `List<Fighter>`; lane B3-S) | muster.js:278 drawUp's riders | `MusterPhysicsPending.PlaceWings` throws; `Muster.DrawUp` for any side with riders. When B3-S lands: each pending body calls Worlds' own, the file goes and the Ignore above comes off |
| `doctrine` as a BodyInputs key | `Tools~/gen-body.mjs` samples.BodyInputs (`Core/Body/BodyTables.g.cs`) | randomarmy.js:133 rankMan `{ ...man, rankUnit, doctrine }` (ARMIES.optimal: `doctrine: 'pods'`) | Kirbisity's Order (`optimal`): its random army, its rank units' men (customUnitsOf), its retainer. `RandomArmy.RankMan` throws NotPortedException after the make; the tests name it (Inconclusive). **`RandomArmy.PyramidArmy` (randomarmy.js:511 pyramidArmy: styleAt's rounding, `cheapest`, the first man's `leads`) is read-verified only until then**: `SetupsRollTests.TheOrdersPyramidArmyFourWaysAtFourSeeds_EveryManEqualByValue` (the probe's `pyramidArmies`, 16 rolls by value) is Inconclusive on that NotPorted and runs by itself once BodyInputs declares `doctrine` (nothing to un-skip; check it then turns green, not red) |
| `saved` as a BodyInputs key | `Tools~/gen-body.mjs` | savedsetups.js marks a man loaded from a saved setup `saved: true`; custombattle.test.js 'a man loaded from a saved setup' | that test is Inconclusive after its last assertion that needs no `saved` (it asks whether BodyInputs declares the key: no message matched) |
| a JSON writer of BodyInputs | (no file yet: savedsetups.js's JSON of a man) | custombattle.js:548 writeCustomBattle of a battle holding a man's inputs made in code (`LevelPlain.OfInputs`) | `LevelPlain.Json` throws NotPortedException for such a man (a battle read from JSON holds plain inputs and writes). Such a writer must keep a key holding undefined apart from one holding null (cast.js:361 an outfit's `banner`: undefined for a side with no banner key, null for `banner: null`; `TableRecord.IsUndefined` tells them apart, `Outfit.Banner` does not) |
| places/canaltown.js `CANAL_TOWN.court`, `CANAL_TOWN_WEATHER`; story/battles/02-wokou.js `wokouBattle` | no lane yet (B7 holds Pyongyang only) | custombattle.js:79 `CUSTOM_BATTLE.maps.canaltown` (a getter, last in `Object.keys(maps)`) | `CustomBattles.MapNamed("canaltown")` throws NotPortedException; custombattle.test.js's canal town test is Inconclusive, and the bounds test names that ground after the rest |
| i18n/names.js `NAMES_ZH` (and words.js `setLang`) | no lane yet (the i18n tables) | words.js:39-42 tname: at 'en' (the module's default, as every probe records) the English; past it, NAMES_ZH | `CustomBattles.TName` is tname at 'en': a custom level's `blurb.zh` holds the English names, as the source's at 'en' does. A Chinese release needs the table and the language before the blurb is shown |
| `HacsPack` registering the places' objects (PlacesPack) | `Content/HacsPack.cs` (lane B3-T, needs/b7.md 1) | scenarios.js SCENARIOS.pyongyang.arena.terrain (a getter: places/pyongyang.js) | `Scenarios.ArenaOf` gives pyongyang's arena `PlacesPack.FloorOf`'s floor and throws NotPortedException where the Tables lack it; `LevelWorld0Tests` loads `PlacesPack.LoadTables` until then |

## Ported in B6d (no longer needs)

| Part | Source | Where |
|---|---|---|
| `rankMan`, `rankSample`, `randomArmy`, `armyPlaces`, `guardRetainer` (`retainerOf`, `ownKind`), `pyramidArmy`, `pyramidCounts`, `gradeShares`; armycost.js `noBetterKit` | randomarmy.js; armycost.js:262 | `Content/Setups/RandomArmy.cs` |
| every function but `draftCode` and `soundInputs` (the page's) | unitedit.js | `Content/Setups/UnitEdit.cs` |
| `variedMan`, `weightOf` | cast.js:93, :208 | `Content/Scenarios/Cast.Varied.cs` |
| every function | custombattle.js | `Content/Setups/CustomBattle.cs` (the canal town thrown, above) |
| `CUSTOM_BATTLE.maps.pyongyang` (B7 landed): PYONGYANG_1593's wall (wallWorks, B3-S1's `StoryWalls`), the plan's `outside` (B7's `PyongyangTown`), PYONGYANG_WEATHER less night | custombattle.js:76 | `CustomBattles.MapNamed`/`CustomPyongyang`; its works carried as a `LevelPlain.OfWorks` record into `LevelWorld.ArenaOf` |
| `factionThemes` | armythemes.js:445 | `Content/Scenarios/ArmyThemes.cs` |
| `SimLevel`'s custom and muster branches, `simBattleNamed` | sim.js:57, :62-66 | `Core/Game/SimSetup.cs` (`SimLevel(setup, scenarios, muster, custom)`, `CustomBoutLevel`) |
| drawUp's `'level'` order and riders | muster.js:219-283 | `Content/Setups/Muster.cs` over `MusterPhysicsPending.cs` (above) |
| pyongyang's cast and its wings' cast (B7 landed) | scenarios.js:145 pyongyangSides, :2525, :2537 | `Scenarios.Casts.cs` (`PyongyangSides`) |
| a level's floor from a place's getter (B7 landed) | scenarios.js SCENARIOS.pyongyang(.wings).arena.terrain | `Scenarios.ArenaOf`: `PlacesPack.FloorOf` where `ScenariosTables.Getters` lists the getter |
| pyongyang's world 0 at seeds 1-4 | probes-b6-world0.mjs (`WAITING` now empty; the arena's terrain written once, its grid as indices into its solids) | `LevelWorld0Tests` (`LevelCanonical.TerrainOf`) |
