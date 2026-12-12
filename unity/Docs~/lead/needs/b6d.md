# Needs: slice B6d (random armies, the unit editor, custom battles; B6c's Part 2 continued)

What B6d reaches that a file outside its lane does not hold (as of pilot-next 40263039, merged at 4b9fc6e6: Worlds.cs's SpacedRoom and PlaceWings still private). B6c's table (needs/b6c.md) is superseded for the rows below; B6b's
(needs/b6b.md) still stands for `world.detailLoad`, `Rules.noStandards`, `standingHold` and `armGenerals` (createSim's Battle Mode: every
world 0 here is createWorld's world, before it).

## Waiting on a file outside B6d's lane

| Need | Where | Source | What waits on it |
|---|---|---|---|
| physics.js `spacedRoom(team, order, arena, front, riding)` reachable from Content, taking the caller's `riding` (muster.js passes `musterRides`) | `Core/Physics/Worlds.cs` `SpacedRoom` (private; lane B3-S is making it internal) | muster.js:219 drawUp's `'level'` order | `Content/Setups/MusterPhysicsPending.cs` `SpacedRoom` throws NotPortedException naming B3-S; `Muster.DrawUp(..., "level")` is ported in full over it. `MusterLevelOrderTests` (both tests `[Ignore("waits on B3-S's Worlds.cs")]`) |
| formation.js `placeWings(riders, sign, { wings }, { front, width }, arena, place)` reachable from Content, with a `place(index, x, z)` callback over plain riders (drawUp's riders are no Fighters; `horse` 0 by 0) | `Core/Physics/Worlds.cs` `PlaceWings` (private, over `List<Fighter>`; lane B3-S) | muster.js:278 drawUp's riders | `MusterPhysicsPending.PlaceWings` throws; `Muster.DrawUp` for any side with riders. When B3-S lands: each pending body calls Worlds' own and the file goes |
| `doctrine` as a BodyInputs key | `Tools~/gen-body.mjs` samples.BodyInputs (`Core/Body/BodyTables.g.cs`) | randomarmy.js:133 rankMan `{ ...man, rankUnit, doctrine }` (ARMIES.optimal: `doctrine: 'pods'`) | Kirbisity's Order (`optimal`): its random army, its rank units' men (customUnitsOf), its retainer. `RandomArmy.RankMan` throws NotPortedException after the make; the tests name it (Inconclusive) |
| `saved` as a BodyInputs key | `Tools~/gen-body.mjs` | savedsetups.js marks a man loaded from a saved setup `saved: true`; custombattle.test.js 'a man loaded from a saved setup' | that test is Inconclusive after its last assertion (the one that needs no `saved`) |
| a JSON writer of BodyInputs | (no file yet: savedsetups.js's JSON of a man) | custombattle.js:548 writeCustomBattle of a battle holding a man's inputs made in code (`LevelPlain.OfInputs`) | `LevelPlain.Json` throws NotPortedException for such a man (a battle read from JSON holds plain inputs and writes) |
| places/pyongyang.js, places/canaltown.js, story/ground/walls.js wallWorks | B7's places | custombattle.js:76, :79 `CUSTOM_BATTLE.maps.pyongyang`, `.canaltown` (getters, last in `Object.keys(maps)`) | `CustomBattles.MapNamed` throws NotPortedException naming B7 for either ground; custombattle.test.js's two place tests are Inconclusive, and the bounds test names both grounds after the rest |

## B6d's own work that waits on B7 landing (unity-port/b7-places, its needs/b7.md)

Not started: done in B6d's files once the coordinator gives B7's landed sha (B7's branch is not merged here).

1. The pyongyang cast: scenarios.js:145 and :2532 (`Scenarios.Casts*.cs`; today `SCENARIOS.pyongyang.cast` throws NotPortedException, B6a).
2. The drawn-apart arena takes its floor from B7's `PlacesPack.FloorOf` (Content/Places/PlacesPack.cs).
3. With the cast in, `WAITING.pyongyang` comes out of `unity/Tools~/probes-b6-world0.mjs` (and its world 0 is recorded).

## Ported in B6d (no longer needs)

| Part | Source | Where |
|---|---|---|
| `rankMan`, `rankSample`, `randomArmy`, `armyPlaces`, `guardRetainer` (`retainerOf`, `ownKind`), `pyramidArmy`, `pyramidCounts`, `gradeShares`; armycost.js `noBetterKit` | randomarmy.js; armycost.js:262 | `Content/Setups/RandomArmy.cs` |
| every function but `draftCode` and `soundInputs` (the page's) | unitedit.js | `Content/Setups/UnitEdit.cs` |
| `variedMan`, `weightOf` | cast.js:93, :208 | `Content/Scenarios/Cast.Varied.cs` |
| every function | custombattle.js | `Content/Setups/CustomBattle.cs` (the two grounds above thrown) |
| `factionThemes` | armythemes.js:445 | `Content/Scenarios/ArmyThemes.cs` |
| `SimLevel`'s custom and muster branches, `simBattleNamed` | sim.js:57, :62-66 | `Core/Game/SimSetup.cs` (`SimLevel(setup, scenarios, muster, custom)`, `CustomBoutLevel`) |
| drawUp's `'level'` order and riders | muster.js:219-283 | `Content/Setups/Muster.cs` over `MusterPhysicsPending.cs` (above) |
