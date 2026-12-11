# Needs: slice B6b (every level's world 0, and the other ways a battle is made)

Part 1 is done: the place lies for every PLACE_ENV key, the 17 casts, and world 0 of the 32 levels x seeds 1-4 equal by value (128 of 128;
pyongyang is B7's, parked). What Part 2 reaches that a file outside B6b's lane does not hold, and what B6b has not yet ported.

## Waiting on a file outside B6b's lane (Core/Physics, Core/AI, Core/Engine: B10b)

| Need | Where | Source | What waits on it |
|---|---|---|---|
| `world.detailLoad` as a World key (`{ share, smoothed, slowFor, easyFor }`) | `Core/Engine/World.Fields.g.cs` (it holds `stepLoad` and `detailShare`, not `detailLoad`) | detailload.js:105 `world.detailLoad ??= newDetailLoad()` | `Content/Detail/DetailLoad.cs` is ported and proven by value (DetailLoadTests); it keeps the state in a `DetailLoadState` the caller holds, so the step that calls it (sim.js thinkStep) cannot yet read `world.detailLoad` as the source does, nor key-log its first write |
| the rule `noStandards` in the engine's `Rules` | `Core/Physics` Rules | sim.js:80 `{ noStandards: true }` for a bout with `posts` | `SimSetup.WorldCallOf` still throws for `setup.Posts` |
| command.js `standingHold(world, 'blue', hold)` | not in C# (grep: no StandingHold) | sim.js standPosts :100 `if (hold) standingHold(...)`; testbench.js | standPosts' `hold` branch (its `placeFighter` part is `Sim.PlaceFighter`, which exists) |
| battlegeneral.js `armGenerals(world, { playerCorner, playerIndex, custom, retainer, guards })` | not in C# anywhere | sim.js:87 | `SimSetup.CreateSim` throws for `setup.BattleMode`, so a level's `createSim` world (after the generals' guards) is not made; world 0 (createWorld's) is |

## Content B6b has not ported (its own lane; not waiting on anyone)

| Part | Source | What it needs first |
|---|---|---|
| custombattle.js `customLevel`, `customUnitsOf`, `settleBattle`, `freshSide` ... | custombattle.js (609 lines) | factions.js POLITIES (data + `polityKey`, `polityOfMan`), roster.js CARDS over all of WARRIORS (Roster.cs holds 4 entries), scenarios.js ARMIES' rank `make` closures (code), randomarmy.js, muster.js `MUSTER`, `zoneOf`, `drawUp`, `intoZone`, unitedit.js `applyUnitEdit`, horses.js `canRide`/`boltedOn`/`isMounted`, armycost.js `armyCost` over sides, i18n `SEP`/`tname`, places/pyongyang.js and places/canaltown.js for two grounds |
| randomarmy.js `randomArmy`, `guardRetainer`, `retainerOf`, `ownKind`, `noBetterKit`, `armyPlaces`, `rankMan` | randomarmy.js (553 lines) | the same factions/roster/ARMIES |
| muster.js `musterLevel` | muster.js (357 lines) | custombattle.js's level and the same |
| `SimSetup.SimLevel`'s custom and muster branches | sim.js:57, :65 | the three above |

`SimSetup.SimLevel` keeps the NotPorted text for both branches, narrowed in `unity/Docs~/lead/needs/b6b.md` (here). No level or setup that needs
them is counted as a pass anywhere.
