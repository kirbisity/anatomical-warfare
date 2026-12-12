# Needs: slice B6c (custom battles, random armies and musters: B6b's Part 2 continued)

What B6c reaches that a file outside its lane does not hold, and what it has not yet ported. B6b's table (needs/b6b.md) still stands for
`world.detailLoad`, `Rules.noStandards`, `standingHold` and `armGenerals`: B6c needed none of them for what it ported.

## Waiting on a file outside B6c's lane (Core/Physics: B10b)

| Need | Where | Source | What waits on it |
|---|---|---|---|
| physics.js `spacedRoom(men, order, arena, front, rides)` reachable from Content | `Core/Physics/Worlds.cs` (`SpacedRoom`, private) | muster.js:219 drawUp's `'level'` order | `Muster.DrawUp(level, corner, men, "level")` throws NotPortedException; MUSTER.formations' four shapes are ported and equal by value (SetupsTests) |
| formation.js `placeWings(fake, sign, { wings }, { front, width }, arena, put)` reachable from Content | `Core/Physics/Worlds.cs` (`PlaceWings`, private) | muster.js:278 drawUp's riders | `Muster.DrawUp` throws for a side with riders (any shape); SetupsTests asserts the throw for each such side, never a guessed place |
| `doctrine` as a BodyInputs key | `Tools~/gen-body.mjs` samples.BodyInputs (Core/Body/BodyTables.g.cs) | randomarmy.js rankMan: `{ ...man, rankUnit, doctrine }` for the optimal army's ranks | randomarmy.js's rankMan for `optimal` (not ported yet; see below) |

## Content B6c has not ported (its own lane; not waiting on anyone)

| Part | Source | State |
|---|---|---|
| randomarmy.js `rankMan`, `rankSample`, `randomArmy`, `armyPlaces`, `guardRetainer` (`retainerOf`, `ownKind`), `pyramidArmy` | randomarmy.js | its data is generated (gen-setups.mjs -> Content/Setups/RandomArmyTables.g.cs); the functions are not ported |
| armycost.js `noBetterKit` | armycost.js:262 | one line over `KitLevel` (ArmyCost.cs) and `KitLevelSlack`; not added yet |
| custombattle.js `customLevel`, `customUnitsOf`, `groundCaps`, `settleBattle`, `freshSide`, `firstBattle`, `customSetup` | custombattle.js | data generated (CustomBattleTables.g.cs; the pyongyang and canaltown grounds are getters over places/*.js, B7's); functions not ported. `ScenarioLevel.Units` (added) is where customLevel's units go |
| unitedit.js `manUnitKeyOf`, `fedOf`, `applyUnitEdit`, `womenOf` | unitedit.js | data generated (UnitEditTables.g.cs); functions not ported |
| cast.js `variedMan`, `weightOf` | cast.js | customUnitsOf's card units need them |
| `SimSetup.SimLevel`'s custom and muster branches | sim.js:57, :65 | still NotPorted: the muster branch needs `battleNamed(key, setup)` for a custom key (customLevel) and the setup's plain `muster` read into a MusterSetup |
