# Engine design: the World, the step, the body (C6-C8)

Design pass before the port of the physics engine. Source frozen at HACS `37c54d48`; every `file:line` below is in that
tree. Behaviour is the source's, exactly: this document shapes structure only. Stubs that compile (C# 9, no Unity, no
Foundation types) are in `Assets/Hacs/Sim/Core/Engine/`. Where the source is ambiguous or I did not verify, it says so.

**The five decisions**

1. **Mirror the source's objects first.** Per-man `double[]` particles, reference-type sub-objects, `double[]` vectors.
   The snapshot is an object graph with shared rows; a C# graph of the same shape makes parity a field-by-field walk.
2. **The step is a list of phases**, one per world-level call or loop of `stepWorld`, in the source's order. A phase is
   the unit of order, of extension and of parity.
3. **Parity is per phase, not per step** (changes CORE-SEAMS): a load-time probe of the JS dumps the world at each phase
   boundary, so a slice is gated before the rest of the step exists, and before the AI exists.
4. **Typed fields, closed by a census**, not a dictionary: every key the JS puts on a fighter, a world or an event is
   found by script and bound by name; an unbound key is an error.
5. **Module state has three homes on World** (`Engine`, `Memo`, `Tables`), none in a snapshot, each field citing its site.

## 1. The World

`Hacs.Sim.Engine.World` (stub `World.cs`), a `sealed partial class`: each mechanism declares its world fields in its own
partial file (`World.Ranged.cs`: `arrows`, `fireSerial`...), so adding a mechanic edits no existing file. Fields are
public fields named as the source's keys in PascalCase (the codec binds by name, section 4).

### 1.1 Particles: per-man `double[]`, as the source

`fighter.x`, `v`, `prev` are three `Float64Array(45)` per man (physics.js:164); the port keeps `double[] X, V, Prev` on
`Fighter`. Not one world slab yet, because:
- the snapshot writes each as its own typed row (simsnapshot.js:54), and parity compares row to row;
- `reviveFighter` replaces a man's arrays with a fresh man's (physics.js:2249-2250), `chooseDetail` copies `v` out
  (:5976), a man cut in two steps as two bodies with arrays of their own (`stepHalves` :5168, :10101), horses have theirs;
- the hot loops already index `x[i * 3 + axis]` (:6837-6851), which reads the same from a slab.

Room for the slab later: (a) code takes `var x = fighter.X;` and indexes it, never stores the array in another object
(a source-scan test: `.X`, `.V`, `.Prev` are never the right side of a field assignment outside `Fighter` and
`reviveFighter`); (b) then `X` can become a `Span<double>` view of `World.Particles` with no change to call sites.
I did not verify that the source never aliases `fighter.x` elsewhere; the census (5.1) reports every row referenced
from two places, which settles it.

Vectors stay `double[]` (`vec.add` returns a new array, pose.js:115-126; `fighter.knock`, `root`, `desired[i]` are
mutated in place and shared: simsnapshot.js:5-6). The source already removed allocation from its hot paths by hand
(`motorAim`, `want`, `toWorldInto`: physics.js:6592-6630); the port keeps those `*Into` forms. A `Vec3` struct is a
performance change with an aliasing analysis behind it: after level 2.

### 1.2 Config, tables, the two RNG streams

| Source | Home | Note |
|---|---|---|
| `WORLD` (physics/config.js) | `world.Config` (C1) | as CORE-SEAMS |
| Other tables code or `--perturb` assigns into: `TABLE_DUEL.enabled` (tools/oracle.js:132, :179), `CROWD_GRID.enabled` (crowdgrid.js:18), any `module.js:TABLE.key` (oracle.js:112-119) | `world.Tables` (`Tables.TableDuel`, `.CrowdGrid`, `.Styles`, `.Weapons`, `.Ai` ...) | One `Tables` object, built once in the order of 3.2, shared by worlds until one is perturbed (then cloned). |
| `world.rng`, `world.random` (physics.js:2324-2325, :2457) | `world.Rng` (Foundation `Rng`, `State` uint) | one field: `world.random()` is `world.Rng.Next()`; the snapshot's `rng.state` binds to `Rng.State`, `random` is `{f:1}` |
| `seededRandom(seed)` for the cast (physics.js:121, simcases.js:55) | a second `new Rng(seed)` made by the scenario runner and passed to the cast builder | never stored on World, never merged |
| `createFighter(..., { random })` (physics.js:158, :179, :292) | an `Rng` argument | the `Math.random` fallback is unreachable when seeded (CORE-MAP 4): null throws |

Functions that read tables but take no world in the source (`buildBody`, `restPose`, `desiredPose`, `gripSpec`) take
`Tables` as their first argument; functions that take `world` reach them through it. Nothing reads a static.

### 1.3 Former module-level state: each site and its new home

`world.Engine` (`EngineState.cs`, partial per module) holds stepping state; `world.Memo` (`MemoTables`, partial) holds
identity-keyed caches. Neither is in a snapshot (the source's are not: simsnapshot.js writes `world` only).

| Source site | What | Home | Lives |
|---|---|---|---|
| physics.js:5070 `stepStamp` | outer-step counter, stamps `limbCache` (:6819-6827) | `Engine.StepStamp` | carried; per world is equivalent (see stub) |
| physics.js:5068, :5254 `moving`, `movingSpan` | this substep's men | `Engine.Moving`, `.MovingSpan` | one substep |
| physics.js:5250-5253 `stepEvery`, `posed`, `bodies`, `bodyIndex` | filled by `physicalMen` :5262, read :5136-5177, :8039-8112 | `Engine.StepEvery` ... | one step |
| physics.js:5902-5904 `detailBefore`, `detailGrid`, `targetedIds` | `chooseDetail`'s | `Engine.DetailBefore` ... | one call |
| physics.js:6018-6023 `seenExchanges`, `watchX/Z/Far` | refilled at :5920 before each read (:5945-5967, :6086) | `Engine.SeenExchanges`, `.Watch*` | kept, refilled before read |
| physics.js:6592-6593, :6695-6696, :8201 | `motorAim`, `motorVelocity`, `want`, `accelerations`, `segmentPair` | `Engine.*` | scratch |
| physics.js:8010-8014 `crowdHipX/Z`, `crowdBeyond`, `crowdNeighbours`, `contactGrid` | `collideCrowd`'s | `Engine.Crowd*` | one step (`crowdNeighbours` emptied :5296) |
| crowdgrid.js:25-26 `crowdGrids`, `liveCrowdGrid` | the live grid, set and restored in `try/finally` (:80-92) | `Engine.CrowdGrids`, `.LiveCrowdGrid` | one think or step |
| ai.js:904-908, :932, :975 `nearGrid`, `sightGrid`, `fieldSeen`, `fieldCorners`, `headcount`, `fieldMap` | set and cleared in `try/finally` (:911-922, :963-972) | `Engine.Ai*` (C8) | one think |
| walkfield.js:194-221 heap buffers | scratch | `Engine.WalkHeap*` | one call |
| weapons.js:2028-2032 `sample*` | scratch | `Engine.Sample*` | one call |
| pose.js:131-133 `lastYaw/Cos/Sin` | a memo of `Math.cos/sin(angle)` (:134-139) | dropped: `Yaw.Cos(a)` computes | value-transparent (`lastCos` is always `cos(lastYaw)`) |
| polegrip.js:30 `poleSpecs` | spec per grip, by base spec identity; **changes results** (CORE-MAP 4) | `Memo.PoleSpecs` | the world's life = the oracle's fresh process per fight |
| physics.js:403 `madeSpecs`, :8147 `handStrikerCache` | spec caches | `Memo.*` | world |
| physics.js:2296 `arenasOnGround` | the same arena object for the same arena and place (:2303-2311) | `Memo.ArenasOnGround` | world; see risk 3 |
| fieldworks.js:192, groundplan.js:73, walkfield.js:53, quadruped.js:64, blunt.js:110/:120, ballistics.js:60/:155, ranged.js:562/:750, artillery.js:381, weapons.js:2754/:3045, outfits.js:3752/:3778/:3883/:3995/:4114, env/lie.js:41/:85, env/noise.js:70, tableduel.js:92, audio/log.js:222/:247, audio/surface.js:43-44 | memo caches (WeakMap / Map / lazy table) | `Memo.<Module><Name>`, one field each, added by the slice porting the site | world |

These last 24 sites are beyond D6's list. Each porting slice states whether its cache is value-transparent (same result
with or without it) or, like polegrip, not; I verified only pose.js and polegrip.js.

### 1.4 Events

`world.events` is an append-only array (`push` at 144 sites: physics.js 46, ai.js 17, ranged.js 11, grappling.js 10 ...)
read by cursors (`aiEventCursor`, `artEventCursor`: physics.js:210; `world.ambush.cursor` :2484) and by the oracle
(tools/oracle.js:77-101, :167-173). It becomes `List<SimEvent>`; the type is in 5.2.

## 2. The step pipeline

### 2.1 The order, from the source

`step` (physics.js:5073) runs `stepWorld` (:5078) inside `withCrowdGrid('step', ...)` (crowdgrid.js:80-92). Each row is
one phase: a type implementing `IStepPhase` / `ISubstepPhase` (`StepPipeline.cs`), named by `StepPhases` / `SubstepPhases`.

| # | Phase | physics.js | Calls, in order | Reads / writes (main) |
|---|---|---|---|---|
| 1 | `begin` | :5079-5081 | `stepStamp += 1`; `measureNearestFoes` :6204; `world.steps` | w `Engine.StepStamp`, `fighter.nearestFoe`, `world.Steps` |
| 2 | `press` | :5083 | `solvePress(world, dt, balanceFooting)` press.js:99 | r last step's contacts; w `fighter.press`, knock |
| 3 | `mire` | :5085 | `mireStep` fieldworks.js:532, if `arena.works` | w `fighter.mired`, `world.worksState` |
| 4 | `prelude` | :5086-5118 | per man: `outFor`; gone: `bleedOn` :6351, next; `goalFromFootwork` (mounted.js:1101); `stepBrace` (setpoint.js:98); `moveRoot` :5429; pose-beat gate :5100-5104; `updateTimers` :6369; proxy gate :5108; `updateIntent` :3350; `updateFeet` :4139; `jumpStance` :4793; `groundStance` :4559; `trackAir` :4644 | r intent from the think; w root, yaw, timers, `desired`, `feet`, stance |
| 5 | `chooseDetail` | :5119 | `chooseDetail` :5906 (`markSeenExchanges` :6045, `chooseHorseDetail` mounted.js:1812) | w `fighter.detail`, `poseFar`, `prev`, `poseVelocity` (float32) |
| 6 | `physicalMen` | :5120-5123 | `h = dt / WORLD.substeps`; `coarseStride` :5880; `physicalMen` :5262 | w `Engine.H`, `.Stride`, `.StepEvery`, `.Posed`, `.Bodies`, `world.stepLoad` |
| 7 | `substeps` | :5124-5194 | the substep phases below, `WORLD.substeps` times, `time = world.time + substep * h` | |
| 7.1 | `horses` | :5127-5130 | `horse.stepped`; `stepHorse` mounted.js:376 | w horses |
| 7.2 | `select` | :5131-5140 | fill `moving`, `movingSpan` (skips `halves`, `asleep` :7080) | w `Engine.Moving` |
| 7.3 | `integrate` | :5141-5147 | per moving man: `relaxedTone` :7055 if limp; `integrate` :6698 (`motorTarget` :6596); `seatRider` mounted.js:1031 | w `x`, `v`, `prev`, `targets` |
| 7.4 | `constraints` | :5148-5155 | per moving man: `solveConstraints` :6831; `solveJointLimits` :6931; `updateWeapon` :1907 main, then off | w `x`, `prev`, `atLimits`, weapon |
| 7.5 | `clinches` | :5156 | `holdClinch` grappling.js:35 over `bodies` | |
| 7.6 | `shoots` | :5157 | `shootStep` grappling.js:412 | |
| 7.7 | `pins` | :5158 | `holdPin` grappling.js:223 | |
| 7.8 | `contacts` | :5159 | `collideFighters` :7973 (`collideCrowd` :8026 above `WORLD.tiers.full`): strikers, `pushApart` :8621, `clashBlades` :11130 | w `x`, wounds, events, `pendingImpulses`, draws `Rng` |
| 7.9 | `horseContacts` | :5160-5163 | `strikeHorses` mounted.js:1353; `collideHorses` :1791, if any horse | |
| 7.10 | `whips` | :5164 | `stepWhips` whip.js:38 | |
| 7.11 | `finish` | :5165-5187 | per body: `stepHalves` :10101; posed: next; asleep: `prev = x`, `v = 0`; `collideGround` :7528; `v = (x - prev) / own`; `holdPoseVelocity` :5990; `stopAtLimits` :6899; `resistLimbTwist` :7194; `settleWhenStill` :7069; `seatRider` | w `x`, `v`, `prev` |
| 7.12 | `impulses` | :5188-5189 | `deliverImpulse` :11418 for each pending; list replaced by `[]` | w `v` |
| 7.13 | `crashQueue` | :5190-5193 | `crashDv = null`; queue emptied | |
| 8 | `proxies` | :5195-5207 | per proxy: `carryProxyRider` :6116, or on his beat `proxyFrom`, `proxyDirs`, `proxyAt`, `proxyEvery`, `poseProxy` :6168 | w `x`, drawn-only fields |
| 9 | `horseTimers` | :5208-5211 | `horseTimers` mounted.js:1654; `loseHorse` :1304 | |
| 10 | `aftermath` | :5212-5224 | per man not dormant: `trackHandSpeed` :11921; sounds if `world.ear`; `keepSeat` mounted.js:1150 or `checkBalance` :5309; `knockOff` :7766; `lostToSea` :7521 | w `state`, `knock`, events |
| 11-21 | `props`, `debris`, `arrows`, `nets`, `thrown`, `artillery`, `ladders`, `flame`, `brushes`, `lodged`, `blocks` | :5225-5236 | `moveProps` :7862; `moveDebris` :11345; `flyArrows` ranged.js:680; `flyNets` net.js:31; `flyThrown` throwable.js:151; `stepArtillery` artillery.js:284; `stepLadders` ladders.js:532; `stepFlame` flame.js:173; `holdBrushes` brush.js:137; `carryStuck` lodge.js:218; `payForBlocks` :3231 | each under the source's own guard (`world.arrows.length`, `world.nets?.length` ...) |
| 22 | `end` | :5237-5238 | `world.time += dt`; `world.lastDt = dt` | |

One step, in a line: begin, press, mire, prelude (per man), chooseDetail, physicalMen, 8 x [horses, select, integrate,
constraints, clinches, shoots, pins, contacts, horseContacts, whips, finish, impulses, crashQueue], proxies, horseTimers,
aftermath (per man), props, debris, arrows, nets, thrown, artillery, ladders, flame, brushes, lodged, blocks, end.

The think is the same pattern, C8's to list in full: `thinkAll` (ai.js:896) = `seeingField` (:911) around `thinkEach`
(:963), whose world-level order is `keepGenerals`, `keepLeaders`, `keepSides`, `springAmbush`, `keepShock`, `keepBraces`,
`moveFormations`, `moveWings`, `keepOrders`, `keepDoctrine` (ai.js:989-1000), then the men (:1008). `advance`
(physics.js:5419) is think then step.

### 2.2 Rules that keep the order the source's

- **A loop's body is one phase.** In `prelude`, man 2's `moveRoot` reads man 1's root as man 1's `updateFeet` left it
  (`opponentFor`, :5430): splitting the loop into a loop per call would change results. The body is ported as one
  method, its `continue`s intact (:5091, :5103, :5108).
- **A phase holds no state.** What phases share are World fields or `Engine` fields (`H`, `Stride`, `Bodies`); the
  substep's locals are the `Substep` struct. So a phase can be run alone from a snapshot (section 4.4).
- **Guards stay inside the phase** (`if (world.flame)` :5232): the list is the same for every fight.
- **JS loops over a growing list are index loops.** `for (const impulse of world.pendingImpulses)` (:5188) sees items
  pushed during the loop; a C# `foreach` throws. Every `for...of` over a world list ports as `for (i = 0; i < Count; i++)`
  unless the body provably never appends. `OrderedSet`/`OrderedMap` enumeration must likewise see what is added
  during it, as JS Sets and Maps do (ask of C0).
- **The order is tested twice**: `StepOrderTests` asserts `StepPipeline.Source()`'s names equal the list in 2.1 (kept
  as a golden generated from the source's line numbers); phase parity (4.4) proves each phase's effect.

### 2.3 Adding a mechanic later

A new world-level mechanic (say, smoke that drifts and blinds) is four additions and no edits to another system:
1. `World.Smoke.cs`: its world fields (`partial class World`); `Fighter.Smoke.cs` if men carry state.
2. `Smoke.cs`: `sealed class SmokePhase : IStepPhase { Name = "smoke"; Run(world, dt) }`.
3. Where the world is made: `world.Pipeline = StepPipeline.Source().InsertAfter(StepPhases.Flame, new SmokePhase())`.
   The pipeline is immutable and per world, so a world without smoke runs the source's list untouched, and the
   oracle's worlds are provably unaffected.
4. One line in the order test's expected list for worlds that have it.

A mechanic that must act inside an existing loop (per man, between `updateIntent` and `updateFeet`) is coupled to that
loop by nature and edits that phase's body, as the source does (`if (fighter.brace) stepBrace` :5095). The design does
not pretend otherwise: hooks inside per-man bodies would hide order, which is behaviour.

### 2.4 Where physics.js and the 31 cycle modules land

C# has no import cycles inside one assembly, so the 31-module cycle needs no untangling, only an order of work.
Two things do need deciding. First, `Hacs.Sim.Physics` is the namespace of `src/physics/*.js` (CORE-SEAMS), so
physics.js cannot be a class `Physics`: it becomes these static classes in `Hacs.Sim.Physics`, one file each, cut at
function boundaries (the developer adjusts a boundary by a function, not a region):

| Class | physics.js | Phases served |
|---|---|---|
| `Fighters` | :140-296, :2109-2285 (createFighter, placeFighter, reviveFighter, joinWorld, addConstraint) | making |
| `Arms` | :298-1906 (armFighter, grips, blades in hand), `WeaponPose` :1907-2108 (updateWeapon) | making; 7.4 |
| `Worlds` | :2296-2945 (createWorld, lines, standards) | making |
| `Punches` | :2945-3350 (throwPunch, blocks, payForBlocks) | think's acts; 21 |
| `Intent` | :3350-4139 (updateIntent) | 4 |
| `Feet` | :4139-5060 (updateFeet, stances, jump) | 4 |
| `Stepping` | :5065-5303, :5419-5428 (the phases' glue, physicalMen, advance) | all |
| `Balance` | :5304-5417 | 10 |
| `Roots` | :5429-5880 (moveRoot) | 4 |
| `Detail` | :5880-6203 (tiers, chooseDetail, proxies) | 5, 8 |
| `Timers` | :6204-6590 (nearest foes, bleeding, updateTimers, down and up) | 1, 4 |
| `Motors` | :6590-6830 (motorTarget, integrate, limbShares) | 7.3 |
| `Solver` | :6831-7527 (constraints, joint limits, limp, settle, limb twist) | 7.4, 7.11 |
| `Ground` | :7528-7972 (collideGround, knockOff, moveProps) | 7.11, 10, 11 |
| `Contacts` | :7973-~9700 (collideFighters, collideCrowd, strikers, collideStriker, pushApart) | 7.8 |
| `Wounds` | ~:9700-11344 (the blow landed, wounds, severing, stepHalves, clashBlades) | 7.8, 7.11 |
| `Debris` | :11345-11938 (moveDebris, deliverImpulse, trackHandSpeed, boutWinner) | 7.12, 12, 10 |

Second, the satellites: one static class per module (CORE-SEAMS), entered from these verified sites:

| Module | Entered from | Module | Entered from |
|---|---|---|---|
| crowdgrid | physics.js:5075 (step), ai.js:918 (think) | physics/mounted | :5093, :5129, :5146, :5161-5162, :5186, :5197, :5209-5210, :5220, :5967 |
| physics/fieldworks | :5085, createWorld :2438-2441 | physics/grappling | :5156-5158, :3272 |
| physics/whip | :5164 | physics/ranged, net, throwable | :5227-5229; throwable also :6381 |
| physics/artillery, ladders | :5230-5231, made at :2515-2516; ladders :3644 | physics/flame, brush, lodge | :5232-5235; brush :11210, lodge :10813 |
| physics/heat, afflictions | `updateTimers` :6417, :6422; heat also :2537 | physics/rising, diveroll | `updateTimers` :6474-6490, :6575; `motorTarget` :6598-6605; `integrate` :6760 |
| physics/display, quadruped | `updateIntent` :3673, :3676 | physics/stepover, footing | `updateFeet` :4226, :4321-4326 |
| physics/beltpistol | `updateTimers` :6383 | tableduel | :5101, :5919-5922, :5964-5967 |
| formation, command | createWorld :2473, :2521; think ai.js:995-998 | doctrine, battlegeneral | doctrine: think ai.js:1000; battlegeneral: not line-verified (`joinWorld` :2262 is made for it) |
| audio/log, audio/surface | under `world.ear` only (:938, :5216-5219, :10484) | physics/gait, cover, suppression | not line-verified: gait from moveRoot and updateFeet, the other two from ranged.js |

Every satellite gets its stub class at C7.1 with the signatures physics.js imports (:1-110), each body
`throw new NotPortedException("physics/flame.js stepFlame")`: the step compiles whole from the first slice, and an
unported path fails loudly (CORE-SEAMS C7.5). `audio/log` is the exception the source allows: a no-op unless `world.ear`.

## 3. The body

### 3.1 Types (data only; `Fighter.cs` stub)

| Type | Source | Shape |
|---|---|---|
| `Fighter` (partial class) | physics.js:162-286 | Identity matters (`seenPunch` is the other man's `punch`). Fields in the source literal's order, grouped into partial files by owning module: `Fighter.cs` (solver: `X`, `V`, `Prev`, `InvMass`, `Radius`, `Constraints`, `Root`, `Yaw`, `Desired`, `Targets`, `HitAt`, `State`), `Fighter.Combat.cs`, `Fighter.Ai.cs` (the `ai*` fields :210, :223-228), `Fighter.Mounted.cs`, `Fighter.Gait.cs` ... |
| `Constraint` (class) | physics.js:2284 `{ i, j, rest, compliance }` | List in creation order: `BONE_LINKS` then `BRACES` (:290-291, tables :73-98). A class while objects mirror the source; a struct array is the first SoA candidate later. |
| `BodyModel` | body.js:1117 `buildBody` | `masses`, `motorForce`, `strikeForce`, `topSpeed` (arrays of 15), `lengths`, `segments`, `gear`, `inputs` ... (C6a types, from data/body.json's schema) |
| Joints | joints.js; physics.js:6931-7045 | No joint objects in the source: limits are computed from particle positions each substep. So none here: `Joints` is functions (`TrunkAxes`, `LimbTwist`, `SwivelIntoRange`), `fighter.broken` an ordered set of joint names (:184), `fighter.strain` an ordered map (:6936), `fighter.atLimits` a list (:6884). |
| Muscles / motors | physics.js:6596-6801; `WORLD.motor[group]` :6728 | No motor objects either: a motor is `PARTICLE_INFO[index].motorGroup` (:99) + `body.motorForce[index]`, `strikeForce`, `topSpeed` + the man's state. `ParticleInfo` is an immutable table of 15 built with `Tables`. |
| `P` | body.js:10-14 | consts 0..14 (stub; generated in the port: numbers are never hand-typed) |

### 3.2 The 6-module cycle, made acyclic by what its edges carry

The cycle body -> outfits -> loadout -> weapons -> pose -> body (+ pose <-> joints) is closed by three thin edges:
`weapons.js:15` imports only `vec` from pose; `joints.js:10` imports only `vec` from pose; `pose.js:5` imports only
`P`, `PARTICLES` from body. Lift those two leaves out and the rest is a chain:

```
V3 (pose.js:114-127), Yaw (pose.js:134-159), P (body.js:10-14)        leaves, no imports
  -> Joints (joints.js; needs V3, Config)
  -> Weapons (weapons.js; V3, ballistics, Config) -> Loadout (moves, Weapons)
  -> Outfits (outfitsets, Weapons, Loadout, armourkinds, coverage) -> Body (aging, physiology, Outfits, peoples)
  -> Pose (pose.js rest; P, Config, Joints, the BodyModel type)
```

- **Types first** (C6a): `BodyInputs`, `BodyModel`, `GearTraits`, `WeaponSpec`, `ShieldSpec`, `OutfitSpec`, `StyleSpec`
  and the tables' loaders. **Functions after** (C6b), in the chain's order. Each step compiles and is golden-tested
  alone.
- `Tables` is built in the same order, explicitly (`Tables.Load`): no static initialisers, so no initialisation-order
  hazard. A module's top-level derived tables (computed at import in JS) come from `data/*.json` where exported, else
  are computed in `Tables.Load` at the module's place in the chain. Any order that works in JS is consistent with
  this one, since ES modules throw on a binding read before its module ran.
- Behaviour is untouched: `V3` and `Yaw` are the same functions under another class name. This departs from "one
  type per JS module" by two leaf types: for the lead to accept (section 8).

## 4. Snapshot: JSON to World and back

### 4.1 Reading

`SnapshotDoc.Parse` reads `{ version, root, rows }` (simsnapshot.js:69) into rows of five kinds and values of seven
(stub `Snapshot.cs`; format simsnapshot.js:34-39). `SnapshotCodec.Load(doc)` makes one C# object per row, memoised by
row index, so shared rows stay shared and cycles close (as `made` does, simsnapshot.js:80, :95).

Unlike `restoreWorld`, which pours into a world made afresh because functions are not data (simsnapshot.js:12-16),
`Load` builds the World from the snapshot alone: C# keeps no functions in fields. So **phase parity needs no
`createWorld`** and can gate C7.2 before C7.1 is right. A row whose JS object holds functions (`{f:1}`: `world.random`,
a terrain's lookups) binds to a type that is `IRemadeAfterLoad` (`Terrain` rebuilds its lookups from its solids) or,
for `random`, is skipped by name; any other `{f:1}` throws with its path (as simsnapshot.js:89).

### 4.2 Field mapping

| Snapshot | C# | Rule |
|---|---|---|
| `{o}` row at a typed place | class instance; key `fooBar` -> field `FooBar` (`[Js("key")]` where it differs) | a key with no field **throws**; a field with no key keeps its default |
| `{o}` row used as a dictionary (`fighter.damage` :184, `strain`, `world.groundFields`, `world.standards`) | `OrderedMap<string, T>` | insertion order kept; JS's integer-like-keys-first rule applies (`world.formations[fighter.formation]`: C0's `OrderedMap` must offer it, or these use a `JsObjectMap`) |
| `{o}` with keys `l`, `r` (`feet`, `legDamage` :181) | `Sided<T>` (`L`, `R`; enumerates l then r, as `Object.values(fighter.feet)` :5324) | only where the census shows exactly those keys |
| `{a}` of numbers | `double[]` | plain array (`root`, `knock`, `invMass`) |
| `{t:'Float64Array'}` | `double[]` with `[F64]` | the attribute records the row kind for writing back |
| `{t:'Float32Array'}` | `float[]` with `[F32]`, name ends `F32` | `poseVelocity` (physics.js:5976), `proxyFrom` (:5201), groundplan `floor` (groundplan.js:97) |
| `{t:'Uint8Array' / 'Int32Array'}` | `byte[]` / `int[]` | |
| `{a}` of rows | `List<T>` or `T[]` | `T[]` only where the source never changes its length |
| `{s}` | `OrderedSet<T>` (`broken`, `limp`, `contacts` :184-189, `world.clashing` :2457) | insertion order |
| `{m}` | `OrderedMap<K, V>` | insertion order |
| number | `double`; `int` only for ids, particle indices, counts and steps (`Id`, `Constraint.I`, `world.Steps`) | a non-integer into an `int` field throws |
| `{u:1}` / `null` | `null` (`double?`, `bool?`, reference) | 5.3 |
| `{r}` | the row's object | identity kept |
| string | `string` | `state`, `detail`, `corner`, style and weapon keys stay strings (the snapshot's, the events' and the tables' own vocabulary); enums are a later pass |

The binder is reflection over public instance fields, cached in the `SnapshotCodec` instance (no static). It runs
at load and save only, never in a step.

### 4.3 Writing back

`SnapshotCodec.Save(world)` walks from World in the source's key order for a loaded object (the codec remembers each
loaded row's keys and its `{u:1}`-or-`null` forms) and in field declaration order for an object made since: hence
fields are declared in the source literal's order. Sets and maps write in their own order. The output is valid input to
JS `restoreWorld`. That gives the **round-trip test** (evidence for E0): JS world at step k -> C# -> JSON -> JS
`restoreWorld` -> JS runs N steps, and must be IDENTICAL to JS running on by itself (the check `tools/snapshot.js`
already makes for JS alone: test/simsnapshot.test.js:13-18). It proves the codec loses nothing, before any physics is ported.

### 4.4 Phase parity (replaces whole-step parity as the gate for C7)

CORE-SEAMS has C# run "one think+step" from snapshot k and match k+1. Three facts make that unusable until C8:
the think is AI (C8, after C7); a step needs every phase ported; and module state that phases share (`bodies`,
`stepEvery`: 1.3) is in no snapshot. So:

- `Tools~/stepdump.mjs` loads the source through a Node module-load hook that inserts
  `globalThis.__probe?.('contacts', world, substep, () => ({ stepStamp, stepEvery, posed, bodyIndex, ... }))` at the
  phase boundaries of 2.1 (physics.js line numbers at the frozen commit) and writes nothing to `src/`. The closure
  runs inside the module, so it can read module-level `let`s. Probes off, `worldHash` (sim.js:347) of the run must
  equal the unhooked run's: the instrumentation is proved inert.
- A probe record is: the snapshot before a phase, the snapshot after it, the `Engine` values, `rng.state`, the events added.
- C# (`IPhaseProbe`, `SnapshotDiff`): load "before", set `Engine`, run that one phase, compare with "after".
  Positions and velocities to 1e-9 relative, everything discrete exact (CORE-SEAMS's tolerances, unchanged).
- Per-man stages inside `prelude` and `finish` get probes keyed (phase, man, stage), taken for one man at a time.
- Whole-step parity (snapshot after the think -> k+1) is then the sum, run once the step is complete (end of C7.4);
  think parity (k -> after the think, `rng.state` exact) gates C8; think+step as CORE-SEAMS wrote it gates C8's end.

## 5. Dynamic JS shapes

### 5.1 The field census (closes every open shape)

`Tools~/fieldcensus.mjs` (no change to `src/`): runs the oracle corpus and the source's own test worlds, snapshots
every N steps, and for each object kind (by path pattern: `world`, `fighters[]`, `fighters[].weapon`, `events[]` by
`kind` ...) records every key, the value kinds seen (number, integer-only, string set, bool, null, undefined, row
kind), and every row referenced from more than one place. Unioned with a static scan of `(fighter|world)\.\w+ =`.
Output `Assets/Hacs/Sim/Data/schema/shape.json`; a test asserts each key has a C# field of a compatible type and
that each C# field is a census key or marked `[NotInSnapshot]`. The census is a floor, not a ceiling: a key only an
unreached path sets is caught by the static scan or, failing both, by the codec's throw.

### 5.2 Each shape

| JS | Where | C# |
|---|---|---|
| Fields named `undefined` at birth so all men share a shape | physics.js:190-285 | declared fields, default null |
| Fields added later (`hidden` :2485, `poseOwed` :5100, `poseFar` :5965, `tableDuel`, `ghost` :5938, `brace` :5095, `unperceived` :5927, `mired`, `driven`) | many | declared in the owning module's partial file; found by the census |
| `fighter.proxyFrom ??= new Float32Array(n)` then `.set(x)` | physics.js:5201 | `if (f.ProxyFromF32 == null) f.ProxyFromF32 = new float[n];` then a narrowing copy; drawn only |
| `for (key of Object.keys(fighter)) if (!(key in fresh)) delete fighter[key]; Object.assign(fighter, fresh, { arena, spawn, dormant, walking, player })` | physics.js:2249-2250 | `fighter.AssignFrom(fresh)`: every snapshot-bound field copied from `fresh` (by the codec's field list, so none is forgotten), then the five restored. Equal because a key absent from `fresh` becomes absent = default; that holds while nothing else tests a key's presence on a fighter (my grep for a quoted key `in fighter` and for `hasOwnProperty` in the sim found only :2249; a computed-key test would not show, so the slice re-checks) |
| `delete world.commands[corner]`, `delete arms[group]`, `delete answers.slip`, `delete seared[key]` | command.js:326-348, :984-991; ai.js:1827-1872; flame.js:427 | `OrderedMap.Remove` (these are dictionaries); `answers` is a local map of candidate defences |
| `world.groundFields ??= {}; world.groundFields[`${corner}:${kind}`]` | groundplan.js:275-278 | `OrderedMap<string, GroundField>`, null until first use; the key string built the same way |
| `world.trains ??= {}`, `world.discipline`, `world.quarter` keyed by corner | physics.js:2468-2478 | `OrderedMap<string, T>` (corners are open strings: 'red', 'blue', 'grey', and more than two sides exist: ai.js:974) |
| `world.stepLoad ??= { full, unseen, ... }` | physics.js:5272 | `StepLoad` class, null until the first step |
| Events `{ time, kind, ...variant }` | 144 sites | one `SimEvent` class, the union of the fields, nullable, partial (stub `SimEvent.cs`). The source reads events by field across kinds (tools/oracle.js:167-173), so a class per kind would add casts at every reader; the union is the record's true type. `Effects` is `List<string>`, the English text exact (oracle.js:67-74) |
| A field holding different types by case (number or object or `false`) | census reports them | `JsValue` (a small tagged struct: Undefined, Null, Bool, Number, String, Ref) for those fields only; code reads it through the same tests the source makes |
| `for (joint in fighter.strain)`, `Object.values(fighter.feet)` | physics.js:6936, :5324 | `OrderedMap` / `Sided<T>` enumeration |
| `Math.max(...fighter.hitAt)` (:5344), `Math.max(0, ...list)` (:2330) | | a `Js.Max` over a span starting from `-Infinity` (empty gives `-Infinity`, a `NaN` poisons) |
| `x \|\| d` on a number that may be `NaN` (`Math.sqrt(...) \|\| 1e-9` :6840) | | `Js.Or`: `NaN` and 0 both take the default; `x == 0 ? d : x` is wrong |

### 5.3 `undefined`, `null`, absent

C# `null` stands for all three unless the source tells them apart on that field. It does in places
(`fighter.unawareUntil !== undefined` ai.js:1015; `fighter.rush?.shoot !== undefined` physics.js:5157;
`shield !== undefined` vs `null` :2238; `fighter.poseFar = (...) || undefined` :5965; `world.awake !== undefined`
:5960). The census lists every field seen as both `null` and `undefined`; the porting slice greps that field's strict
tests. Where both occur and a strict test exists, the field is a `JsValue` (or carries a `bool ...Set` companion);
elsewhere `null` is exact. On save, a loaded object writes each absent field in the form it was read in; a new
object writes `{u:1}` for fields createFighter names `undefined` and omits the rest. `SnapshotDiff` treats `{u:1}`,
`null` and absent as equal except on the listed fields.

## 6. The slice cut

Each row is one Opus session (source lines to read in brackets). Evidence is cumulative: ported unit tests and
goldens as PARITY.md already requires, plus what is named here.

| Slice | Source | C# files (in `Sim/Core/`) | Parity evidence |
|---|---|---|---|
| **C6a** types and leaves [~1.5k of code among 9.9k of tables] | pose.js:114-159; joints.js; body.js:1-230; the tables and record shapes of weapons.js, outfits.js, loadout.js (data from `data/*.json`) | `Body/V3`, `Yaw`, `P`, `Joints`; types `BodyInputs`, `BodyModel`, `GearTraits`, `WeaponSpec`, `ShieldSpec`, `OutfitSpec`; `Tables` and its loaders | goldens for `vec`, yaw, every joints.js export; tables equal the JSON key for key |
| **C6b.1** [~3.4k] | weapons.js functions; loadout.js | `Weapons`, `Loadout` | goldens per export; ported weapons, loadout tests |
| **C6b.2** [~4.7k, mostly tables] | outfits.js functions (`gearTraits`, coverage, makes) | `Outfits` | goldens: `gearTraits` for every roster outfit |
| **C6b.3** [~1.9k] | body.js:200-1380 (`buildBody`); pose.js rest (`desiredPose`, `restPose`, IK) | `Body`, `Pose` | golden: `buildBody` and `restPose` for every `WARRIORS` entry and `PRESETS` body, bit-compared |
| **E0** engine frame [simsnapshot.js 131 + tools] (O1's snapshot half; needs C6a types) | simsnapshot.js; physics.js:5065-5303 for the shell | `Engine/*` (stubs filled), `World.*.cs`, `Fighter.*.cs` from the census; `Tools~/fieldcensus.mjs`, `stepdump.mjs` | round trip (4.3) IDENTICAL on duel, 2v2, staff, sarhu60; no unbound key over the corpus; `StepOrderTests`; probes proved inert |
| **C7.1** making [~2.6k] | physics.js:140-296, :298-1906, :2109-2945; formation.js `formUp`, `placeWings` | `Physics/Fighters`, `Arms`, `Worlds`; satellite stub classes | **world-0 parity**: `CreateWorld` for every matrix cell and pair, seeds 1-8, saved and diffed against the JS world at step 0, `rng.state` exact |
| **C7.2** solver [~1.9k] | physics.js:1907-2108, :6590-7527, :7528-7766, :11418-~11520; rising.js `supportLimit` | `Physics/Motors`, `Solver`, `Ground`, `WeaponPose`, `Stepping` | phase parity on `select`, `integrate`, `constraints`, `finish`, `impulses` from duel probes |
| **C7.3a** roots, timers, feet [~3.3k] | physics.js:4139-5060, :5304-5417, :5429-5880, :6204-6590, :7766-7972; gait.js, footing.js, heat.js | `Physics/Feet`, `Roots`, `Timers`, `Balance` + 3 satellites | phase parity on `begin`, `prelude` stages (`moveRoot`, `updateTimers`, `updateFeet`), `aftermath`, `props` |
| **C7.3b** intent and blows begun [~2.1k] | physics.js:2945-4139, :5880-6203; setpoint.js, arts.js, deflect.js, display.js | `Physics/Punches`, `Intent`, `Detail` | phase parity on `prelude` (`updateIntent`), `chooseDetail`, `physicalMen`, `proxies`, `blocks`; `ThrowPunch` world diff |
| **C7.4a** contacts [~1.8k + press.js 267] | physics.js:7973-~9700 | `Physics/Contacts` | phase parity on `contacts` (no wound landed) and `press`; `Rng.State` exact |
| **C7.4b** wounds [~2.2k + lodge, gaps, armourwear, wear] | physics.js ~:9700-11417 | `Physics/Wounds`, `Debris` | phase parity on `contacts` with wounds: events equal field for field, effect text exact; `debris`, `lodged`; **whole-step parity** over the duel corpus; **level 2: staff smash, standing** (no AI: oracle.js:156) |
| **C7.5a** down and up [~2.1k] | rising.js, diveroll.js, grappling.js, quadruped.js, afflictions.js | satellites | phase parity where the corpus reaches; else unit goldens |
| **C7.5b** horse [~2.3k] | mounted.js | `Physics/Mounted` | phase parity on `horses`, `horseContacts`, `horseTimers` from a mounted pair's probes |
| **C7.5c** shot [~2.9k] | ranged.js, suppression.js, cover.js, net.js, throwable.js, beltpistol.js, whip.js | satellites | phase parity on `arrows`, `nets`, `thrown`, `whips` |
| **C7.5d** field [~3.4k] | fieldworks.js, ladders.js, groundplan.js, walkfield.js, stepover.js, brush.js | satellites | phase parity on `mire`, `ladders`, `brushes` (sarhu60 probes) |
| **C7.5e** fire, guns, crowd [~1.9k] | flame.js, artillery.js, crowdgrid.js, tableduel.js | satellites | phase parity on `flame`, `artillery`; `collideCrowd` on sarhu600 probes |
| **C8.1-C8.4** [5.7k + 4.5k] | ai.js in two halves at a function boundary near the middle (frame, perception and morale; then `decide` to the end, with finisher.js, movefit.js, parrykeen.js, fearmap.js); command.js + doctrine.js + formation.js; riding.js + battlegeneral.js + finalcharge.js + armycost.js | `AI/*` | **think parity** (k -> after think, `Rng.State` exact: ai.js draws at 64 sites); then think+step; **level 2: matrix, pairs, staff parrying** |

Which satellites the corpus reaches is not known yet: the V8 coverage run CORE-SEAMS already plans decides the order
inside C7.5 and what is "ported, unverified". I did not measure ai.js's internal boundaries: C8's cut is by size only.

## 7. Risks the plan misses, ranked

1. **Whole-step parity cannot gate C7.** It needs the think (C8) and every phase, so C7.2-C7.4 would be ported
   blind for ~11k lines. Phase parity (4.4) fixes it; it costs the load-hook tool and its inertness proof, in E0.
2. **Module state is in no snapshot.** `stepEvery`, `bodies`, the crowd arrays and ~30 caches (1.3) live outside
   `world`. test/simsnapshot.test.js proves restore = continue for a duel and a 2v2 only (:14); for tier 3+ battles
   with the table on it is unproven in JS itself. The probe must dump `Engine` state, and stepdump should also report
   where JS-restored differs from JS-continued, so a C# mismatch is not chased when the JS disagrees with itself.
3. **Twenty-four memo caches beyond D6's list** (1.3), keyed by object identity. `arenasOnGround` (physics.js:2296)
   hands the *same* arena object to every world of a process, with its compiled works (fieldworks.js:192); if anything
   mutates those, fights in one process couple. The reflection test bans statics but cannot tell whether a cache
   moved to `Memo` was transparent. Each needs a one-line verdict in PARITY.md from the slice that ports it.
4. **Discrete flips inside a 1e-9 tolerance.** `Math.hypot` (67 sites in physics.js by CORE-MAP 5; `near`
   :7986, `checkBalance` :5317) and sin/cos/exp may differ from .NET's in the last ulp; one ulp across a threshold
   (`< WORLD.contactRange`) is a whole different step, reported as a parity failure that is noise. V8's
   transcendentals are software routines (fdlibm lineage), deterministic across machines; .NET's are the platform's
   C runtime and differ between dotnet, Mono and IL2CPP. Porting those routines into `Js` (`Js.Hypot`, `Js.Sin`,
   `Js.Exp`, `Js.Atan2`, `Js.Pow` ...) would make parity bit-exact and satisfy "same results on every runtime" by
   construction. I have not verified V8's exact algorithms: a C0 follow-up with bit goldens decides. Until then,
   a parity failure is triaged by re-running the JS phase with the C# inputs' bits before anyone debugs.
5. **`undefined` / `null` / `0` / `NaN` / `false`.** `??` vs `||`, `!== undefined`, `Math.max(...[])`, `NaN || d`:
   5.2-5.3. `double?` silently merges cases the source separates. The census finds the fields; nothing finds a
   wrong `??` translation except phase parity on a path that reaches it.
6. **Loops over collections that change under them** (2.2): JS tolerates, C# throws or, with an index loop written
   carelessly, skips. Needs the C0 collections to define enumeration-during-add, and a scan for `foreach` over World lists.
7. **`int` vs `double`.** Ids and indices are JS numbers; `punch.target`, `fighter.focus` (:6058, tested against
   both `undefined` and `null` at :6070) are ids or absent. An `int` field fed a fraction or `NaN` must throw at
   load, not truncate.
8. **Speed of a faithful mirror.** The JS was tuned for V8 (one hidden class per man: physics.js:190-192; flat arrays
   :5241-5249). A `double[]`-per-vector mirror on Mono may be slower than V8, and sarhu600 is 1800 steps of ~30 ms
   in JS (CORE-MAP 6). Bench each C7 slice on dotnet and Mono; if the level-2 battles are too slow to run, the
   performance pass on `Contacts` and `Solver` (slab particles, struct constraints) is needed before level 2, which
   CORE-SEAMS forbids: flag early.
9. **Effect text as contract, before C7.4b.** `toFixed` and the English strings (physics.js:9690, :10738, :11463)
   are read by regexp; O1 should freeze the list of effect strings from the corpus as a golden.

## 8. What I would change in CORE-SEAMS

1. "One-step parity" becomes **phase parity** (4.4): three checkpoints per step (before think, after think, after
   step) and the phase boundaries of 2.1; C7 gated by phases and by step-after-think, C8 by think.
2. Add slice **E0** (engine frame, census, codec, probes) before C7.1; it is O1's snapshot half made first.
   `createFighter` moves from C6b to C7.1 (it is physics.js and needs `armFighter`, `plantFeet`).
3. "One static class per JS module": allow `V3`, `Yaw`, `P` as leaves lifted out of pose.js and body.js (3.2), and
   physics.js as the classes of 2.4 (it cannot be `Hacs.Sim.Physics`, which is a namespace).
4. D6 names 4 sites of module state; the rule should name the three homes (`Engine`, `Memo`, `Tables`) and require
   a transparency verdict per cache (risk 3).
5. Add to the `Js` rules: index loops over growing lists; enumeration-during-add for `OrderedSet`/`OrderedMap`;
   `Js.Or` for `NaN`; `Js.Max` over spreads; integer-like key order for object-as-dictionary.
6. Consider bit-exact maths in `Js` (risk 4): it would let the tolerance for one phase be zero.
