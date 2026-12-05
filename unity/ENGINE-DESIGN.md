# Engine design: the World, the step, the body (C6-C8)

Design pass before the port of the physics engine, revised after the strategist's review. Source frozen at HACS
`37c54d48`; every `file:line` is in that tree. Behaviour is the source's, exactly: this document shapes structure
only. Stubs that compile (C# 9, no Unity, no Foundation types) are in `Assets/Hacs/Sim/Core/Engine/`. Where the
source is ambiguous or I did not verify, it says so.

**The five decisions**

1. **Mirror the source's objects first.** Per-man `double[]` particles, reference-type sub-objects, `double[]` vectors.
   The snapshot is an object graph with shared rows; a C# graph of the same shape makes parity a field-by-field walk.
2. **The step is one table**: `Stepping.cs`, an enum whose order is `stepWorld`'s and a switch from name to static
   method. The order is code, read top to bottom beside the source; it is not data and not world state.
3. **Parity is per phase as well as per step**: load-time probes of the JS dump the world, the module state and the
   identity memos at each phase boundary, so a slice is gated before the rest of the step, and the AI, exist.
4. **Typed fields, generated from a census**, not a dictionary and not hand-typed: every key the JS puts on a
   fighter, a world or an event is found by script and declared by script; an unbound key is an error.
5. **Module state has two homes on World** (`Engine`, `Memo`) and the tables one (`Tables`, immutable, holding `Config`).

## 1. The World

`Hacs.Sim.Engine.World` (stub `World.cs`), a `sealed partial class`. Fields are public fields named as the source's
keys in PascalCase (the codec binds by name, section 4). The declarations are generated (5.1); the stub's are a sample.

### 1.1 Particles: per-man `double[]`, as the source

`fighter.x`, `v`, `prev` are three `Float64Array(45)` per man (physics.js:164); the port keeps `double[] X, V, Prev` on
`Fighter`. Not one world slab yet, because:
- the snapshot writes each as its own typed row (simsnapshot.js:54), and parity compares row to row;
- `reviveFighter` replaces a man's arrays with a fresh man's (physics.js:2249-2250), `chooseDetail` copies `v` out
  (:5976), a man cut in two steps as two bodies with arrays of their own (`stepHalves` :5168, :10101), horses have theirs;
- the hot loops already index `x[i * 3 + axis]` (:6837-6851), which reads the same from a slab.

Room for the slab later: (a) code takes `var x = fighter.X;` and indexes it, never stores the array in another object
(a source-scan test); (b) then `X` can become a `Span<double>` view of `World.Particles` with no change to call sites.
I did not verify that the source never aliases `fighter.x` elsewhere; the census (5.1) reports every row referenced
from two places, which settles it.

Vectors stay `double[]` (`vec.add` returns a new array, pose.js:115-126; `fighter.knock`, `root`, `desired[i]` are
mutated in place and shared: simsnapshot.js:5-6). The source already removed allocation from its hot paths by hand
(`motorAim`, `want`, `toWorldInto`: physics.js:6592-6630); the port keeps those `*Into` forms. A `Vec3` struct is a
performance change with an aliasing analysis behind it: after level 2.

### 1.2 Tables, Config, the two RNG streams

| Source | Home | Note |
|---|---|---|
| Every exported table (`STYLES`, `WEAPONS`, `OUTFITS`, `AI`, `POSE` ...) and what is derived from tables alone | `Tables` | **Immutable after `Tables.Load`.** One instance shared by every world of a run. `--perturb module.js:TABLE.key*f` (tools/oracle.js:107-121) is an argument of `Load`, applied before anything is built. |
| `WORLD` (physics/config.js) and every per-fight switch the oracle or a test assigns: `TABLE_DUEL.enabled` (tools/oracle.js:132, :179), `CROWD_GRID.enabled` (crowdgrid.js:18) | `Config`, reached as `tables.Config` | A fight with other switches has its own `Config` and its own `Tables` (`tables.With(config)`: a new `Tables` sharing every other table). Set before the world is made, never during a fight (as the oracle does). |
| `world.rng`, `world.random` (physics.js:2324-2325, :2457) | `world.Rng` (Foundation `Rng`, `State` uint) | `world.random()` is `world.Rng.Next()`; the snapshot's `rng.state` binds to `Rng.State`, `random` is `{f:1}` |
| `seededRandom(seed)` for the cast (physics.js:121, simcases.js:55) | a second `new Rng(seed)` made by the scenario runner, passed to the cast builder | never stored on World, never merged |
| `createFighter(..., { random })` (physics.js:158, :179, :292) | an `Rng` argument | the `Math.random` fallback is unreachable when seeded (CORE-MAP 4): null throws |

**One argument, not two.** A function that reads tables but takes no world in the source (`buildBody`, `restPose`,
`desiredPose`, `gripSpec`) takes `Tables t` first and reads `t.Config`; one that takes `world` reads `world.Tables`
(and `world.Tables.Config`). Nothing reads a static.

### 1.3 Stepping state: `world.Engine`

`EngineState` (stub `EngineState.cs`) has one member per source module (`Engine.Physics`, later `Engine.CrowdGrid`,
`Engine.Ai`, `Engine.WalkField`), because a JS probe can see only its own module's variables (4.4). Every field
carries `[Lives(Lifetime.X)]`; the probes' dump list is derived from the attribute, not kept by hand.

| Lifetime | Meaning | Dumped at | Fields (source site) |
|---|---|---|---|
| `Scratch` | written before read within one call | never | `motorAim`, `motorVelocity` physics.js:6592-6593; `want`, `accelerations` :6695-6696; `segmentPair` :8201; `crowdHipX/Z`, `crowdBeyond` :8010-8012 (refilled :8038-8048); `detailBefore`, `detailGrid`, `targetedIds` :5902-5904; `seenExchanges`, `watchX/Z/Far` :6018-6023 (refilled at :5920 before each read :5945-5967, :6086); weapons.js:2028-2032 `sample*`; walkfield.js:194-221 heap; ranged.js:750 `ARROW_PASSING` (filled :695, read and cleared :760-765; iterated, so an ordered map) |
| `Substep` | crosses phases in one substep | substep-phase boundaries | `moving`, `movingSpan` physics.js:5068, :5254 |
| `Step` | crosses phases in one step or think | every phase boundary | `stepEvery`, `posed`, `bodies`, `bodyIndex` :5250-5253 (filled by `physicalMen` :5262, read :5136-5177, :8039-8112); `crowdNeighbours` :8013 (emptied :5296); `h`, `stride` (stepWorld's locals :5120-5121); crowdgrid.js:25-26 `crowdGrids`, `liveCrowdGrid` (set and restored in `try/finally` :80-92); ai.js:904-908, :932, :975 `nearGrid`, `sightGrid`, `fieldSeen`, `fieldCorners`, `headcount`, `fieldMap` (`try/finally` :911-922, :963-972) |
| `Carried` | outlives the step | every boundary and every whole-step record | `stepStamp` physics.js:5070 (stamps `limbCache` :6819-6827, which the snapshot carries); audio/log.js:222 `fellAt`, :247 `swings` (under `world.ear` only) |

`pose.js:131-133` (`lastYaw/Cos/Sin`) is dropped: `lastCos` is always `cos(lastYaw)` (:134-139), so `Yaw.Cos(a)`
computing through `Js.Math` gives the same number.

### 1.4 Memo caches: `world.Memo`, each site with a verdict

A **transparent memo** gives the same values with or without it and nothing compares its objects: not dumped, refills
itself. An **identity memo** hands out objects that the fight then holds and compares by reference: it is state; a probe
dumps it (keys and values are rows of the one table) and `LoadProbe` sets it. "Read" = I read the function; "site" = I
read only the lines at the site, the porting slice confirms.

| Site | Cache | Class | Verdict |
|---|---|---|---|
| polegrip.js:30 `poleSpecs` | grip spec by base spec, then by end (`a` or `b`) and centimetres | identity memo | Read. Values no longer depend on the first caller: built from the key (:53-54), so tools/oracle.js:346-348's "depends on who held a staff first" is stale against this code (the code wins). Identity still matters: `weapon.spec !== weapon.gripSpec` (:34). Dump and set. |
| physics.js:403 `madeSpecs` | a weapon as a people made it, `{ ...spec, ...own }` | identity memo | Read (:405-412: "kept so it is the same object each time"). The object is `weapon.spec` in the snapshot. Dump and set. |
| outfits.js:3778 `setSpecs` | an outfit as worn in a set | identity memo | Site ("kept, so it is the same object each time"). Dump and set if a fighter holds it (census). |
| groundplan.js:73 `groundPlans` | plan by terrain and floor size | identity memo | Read (:76-85). `world.groundFields[key].plan !== plan` (:278) rebuilds a side's field when the plan object differs: a load that made a new plan would rebuild every field early. Set from the snapshot's `groundFields[].plan`. |
| physics.js:2296 `arenasOnGround` | the arena with its place's ground added | identity memo, at making only | Read (:2303-2311). Used by createWorld alone; its result is `world.arena`, in the snapshot. Nothing to set after a load. Shares one arena object between the worlds of a JS process (see 1.5). |
| env/lie.js:41 `envLieMade`, :85 `envLieLevelledMade` | a place's ground field | transparent memo, at making only | Site. Feeds `arenaOnItsGround` only. |
| fieldworks.js:192 `compiledWorks` | an arena's works compiled | transparent memo **if** nothing writes into the compiled works | Site (:221-224). The mutable part is said to be `world.worksState`; unverified. C7.5d decides. |
| walkfield.js:53 `walkGrids` | grid by the walls as they stand | transparent memo | Site (:56-62): keyed by `wallsOf(works, world)`, remade when the walls change. |
| physics.js:8147 `handStrikerCache` | the two hand strikers by fist spec | transparent memo if strikers are never written | Site (:8148-8155). C7.4a confirms. |
| quadruped.js:64 `QUAD_BODIES` | a body's all-fours figures | transparent memo | Site (:77-118), by body. |
| blunt.js:120 `bluntParts` | a body's parts under a blunt blow | **unverified**: possibly not transparent | Site. Keyed by body, with "size: the part's mass"; `body.masses` change when a weapon or shield is taken up (physics.js:300-303). If it reads `masses`, the first asker's kit is kept. C7.4b reads it. |
| ballistics.js:60 `curveOf`, :155 `tables` | drag shape and range table by projectile | transparent memo | Site (:63-72, :161-163): pure of the projectile. |
| ranged.js:562 `ARROW_PROJECTILES`, artillery.js:381 `GUN_PROJECTILES` | a projectile object per key | identity memo if arrows or balls hold the object (they key ballistics' maps by it) | Site (:555-558, :379). Values transparent either way; C7.5c, C7.5e decide whether to set. |
| weapons.js:2754 `bendReaches`, :3045 `LEVEL_CUTS` | shaft flex, level cut, by spec | transparent memo | Site (:2760-2764, :3053-3066). |
| outfits.js:3752 `setsByKind`, :3995 `armPieces`, :3883 `helmChoiceList`, :4114 `armChoiceList` | sets, arm pieces, the menus' lists | transparent memo | Site. The two lists are menu data; pure of tables, so they may be built in `Tables.Load`. |
| audio/surface.js:43-44 `watersOf`, `stylesOf` | a terrain's waters and surfaces | transparent memo | Site (:61-73, :106-109). |
| blunt.js:110 `referenceMan`, tableduel.js:92 `strengths`, env/noise.js:70 `envNoiseData` | lazy constants, pure of tables | not a memo: a `Tables` member built at `Load` | Read (blunt :112-118, tableduel :93-100), site (noise). |

### 1.5 Known difference: memos are per world

The JS keeps these caches for the life of the process; the game fights many fights in one process, the oracle one
(tools/oracle.js:346-350 forks per fight). `world.Memo` is the oracle's case. In the JS game a later fight therefore
shares spec and arena objects with an earlier one; in the port it does not. It changes results only where a shared
object is written to (unverified sites above). To be recorded in PARITY.md as a deviation (proposed D7), not hidden.

### 1.6 Events

`world.events` is an append-only array (`push` at 144 sites: physics.js 46, ai.js 17, ranged.js 11, grappling.js 10 ...)
read by cursors (`aiEventCursor`, `artEventCursor`: physics.js:210; `world.ambush.cursor` :2484) and by the oracle
(tools/oracle.js:77-101, :167-173). It becomes `List<SimEvent>`; the type is in 5.2.

## 2. The step

### 2.1 The order, from the source

`step` (physics.js:5073) runs `stepWorld` (:5078) inside `withCrowdGrid('step', ...)` (crowdgrid.js:80-92). Each row is
one member of `StepPhase` or `SubstepPhase` and one static method (`Stepping.cs`).

| # | Phase | physics.js | Calls, in order | Reads / writes (main) |
|---|---|---|---|---|
| 1 | `Begin` | :5079-5081 | `stepStamp += 1`; `measureNearestFoes` :6204; `world.steps` | w `Engine.Physics.StepStamp`, `fighter.nearestFoe`, `world.Steps` |
| 2 | `Press` | :5083 | `solvePress(world, dt, balanceFooting)` press.js:99 | r last step's contacts; w `fighter.press`, knock |
| 3 | `Mire` | :5085 | `mireStep` fieldworks.js:532, if `arena.works` | w `fighter.mired`, `world.worksState` |
| 4 | `Prelude` | :5086-5118 | per man: `outFor`; gone: `bleedOn` :6351, next; `goalFromFootwork` (mounted.js:1101); `stepBrace` (setpoint.js:98); `moveRoot` :5429; pose-beat gate :5100-5104; `updateTimers` :6369; proxy gate :5108; `updateIntent` :3350; `updateFeet` :4139; `jumpStance` :4793; `groundStance` :4559; `trackAir` :4644 | r intent from the think; w root, yaw, timers, `desired`, `feet`, stance |
| 5 | `ChooseDetail` | :5119 | `chooseDetail` :5906 (`markSeenExchanges` :6045, `chooseHorseDetail` mounted.js:1812) | w `fighter.detail`, `poseFar`, `prev`, `poseVelocity` (float32) |
| 6 | `PhysicalMen` | :5120-5123 | `h = dt / WORLD.substeps`; `coarseStride` :5880; `physicalMen` :5262 | w `Engine.Physics.H`, `.Stride`, `.StepEvery`, `.Posed`, `.Bodies`, `world.stepLoad` |
| 7 | `Substeps` | :5124-5194 | the substep phases below, `WORLD.substeps` times, `time = world.time + substep * h` | |
| 7.1 | `Horses` | :5127-5130 | `horse.stepped`; `stepHorse` mounted.js:376 | w horses |
| 7.2 | `Select` | :5131-5140 | fill `moving`, `movingSpan` (skips `halves`, `asleep` :7080) | w `Engine.Physics.Moving` |
| 7.3 | `Integrate` | :5141-5147 | per moving man: `relaxedTone` :7055 if limp; `integrate` :6698 (`motorTarget` :6596); `seatRider` mounted.js:1031 | w `x`, `v`, `prev`, `targets` |
| 7.4 | `Constraints` | :5148-5155 | per moving man: `solveConstraints` :6831; `solveJointLimits` :6931; `updateWeapon` :1907 main, then off | w `x`, `prev`, `atLimits`, weapon |
| 7.5 | `Clinches` | :5156 | `holdClinch` grappling.js:35 over `bodies` | |
| 7.6 | `Shoots` | :5157 | `shootStep` grappling.js:412 | |
| 7.7 | `Pins` | :5158 | `holdPin` grappling.js:223 | |
| 7.8 | `Contacts` | :5159 | `collideFighters` :7973 (`collideCrowd` :8026 above `WORLD.tiers.full`): strikers, `pushApart` :8621, `clashBlades` :11130 | w `x`, wounds, events, `pendingImpulses`, draws `Rng` |
| 7.9 | `HorseContacts` | :5160-5163 | `strikeHorses` mounted.js:1353; `collideHorses` :1791, if any horse | |
| 7.10 | `Whips` | :5164 | `stepWhips` whip.js:38 | |
| 7.11 | `Finish` | :5165-5187 | per body: `stepHalves` :10101; posed: next; asleep: `prev = x`, `v = 0`; `collideGround` :7528; `v = (x - prev) / own`; `holdPoseVelocity` :5990; `stopAtLimits` :6899; `resistLimbTwist` :7194; `settleWhenStill` :7069; `seatRider` | w `x`, `v`, `prev` |
| 7.12 | `Impulses` | :5188-5189 | `deliverImpulse` :11418 for each pending; then `world.pendingImpulses = []`: a **new list** | w `v` |
| 7.13 | `CrashQueue` | :5190-5193 | `crashDv = null`; `crashQueued.length = 0`: a **Clear** of the same list | |
| 8 | `Proxies` | :5195-5207 | per proxy: `carryProxyRider` :6116, or on his beat `proxyFrom`, `proxyDirs`, `proxyAt`, `proxyEvery`, `poseProxy` :6168 | w `x`, drawn-only fields |
| 9 | `HorseTimers` | :5208-5211 | `horseTimers` mounted.js:1654; `loseHorse` :1304 | |
| 10 | `Aftermath` | :5212-5224 | per man not dormant: `trackHandSpeed` :11921; sounds if `world.ear`; `keepSeat` mounted.js:1150 or `checkBalance` :5309; `knockOff` :7766; `lostToSea` :7521 | w `state`, `knock`, events |
| 11-21 | `Props`, `Debris`, `Arrows`, `Nets`, `Thrown`, `Artillery`, `Ladders`, `Flame`, `Brushes`, `Lodged`, `Blocks` | :5225-5236 | `moveProps` :7862; `moveDebris` :11345; `flyArrows` ranged.js:680; `flyNets` net.js:31; `flyThrown` throwable.js:151; `stepArtillery` artillery.js:284; `stepLadders` ladders.js:532; `stepFlame` flame.js:173; `holdBrushes` brush.js:137; `carryStuck` lodge.js:218; `payForBlocks` :3231 | each under the source's own guard (`world.arrows.length`, `world.nets?.length` ...) |
| 22 | `End` | :5237-5238 | `world.time += dt`; `world.lastDt = dt` | |

One step, in a line: Begin, Press, Mire, Prelude (per man), ChooseDetail, PhysicalMen, 8 x [Horses, Select, Integrate,
Constraints, Clinches, Shoots, Pins, Contacts, HorseContacts, Whips, Finish, Impulses, CrashQueue], Proxies, HorseTimers,
Aftermath (per man), Props, Debris, Arrows, Nets, Thrown, Artillery, Ladders, Flame, Brushes, Lodged, Blocks, End.

The think is the same pattern, C8's to list in full: `thinkAll` (ai.js:896) = `seeingField` (:911) around `thinkEach`
(:963), whose world-level order is `keepGenerals`, `keepLeaders`, `keepSides`, `springAmbush`, `keepShock`, `keepBraces`,
`moveFormations`, `moveWings`, `keepOrders`, `keepDoctrine` (ai.js:989-1000), then the men (:1008). `advance`
(physics.js:5419) is think then step.

### 2.2 `Stepping.cs`: the table

```csharp
public static void StepWorld(World world, double dt, IPhaseProbe probe = null) {
    for (int at = 0; at < StepPhaseCount; at += 1) {            // the enum's order is the step's order
        probe?.Before(world, (StepPhase)at); Run(world, (StepPhase)at, dt, probe); probe?.After(world, (StepPhase)at);
    }
}
public static void Run(World world, StepPhase phase, double dt, IPhaseProbe probe = null) {
    switch (phase) {
        case StepPhase.Begin: Begin(world); return;             // :5079-5081
        case StepPhase.Press: Press(world, dt); return;         // :5083
        ...                                                     // one line per row of 2.1
    }
}
```

No list object, no per-world pipeline, no insertion API, no static data (the mutable-static ban holds). `Run` is
also how a parity run executes one phase alone. `Stepping.Step` fills the step's crowd grid and holds it live in a
`try/finally` (crowdgrid.js:84-91) around `StepWorld`; a phase run alone never refills it: it has the grid as the
probe dumped it at the step's start (`Engine.CrowdGrid`, lifetime `Step`), since the men have moved since the fill.

**Adding a mechanic later** (say smoke that drifts and blinds): `World.Smoke.cs` and `Fighter.Smoke.cs` (its fields,
partial classes), `Smoke.cs` (its functions), one enum member where it runs, one `case` line in the table. Two lines
in one existing file, both in the place a reader looks for the order. A per-world or data-driven pipeline is not built
until something needs one. A mechanic that must act inside a per-man loop edits that phase's body, as the source does
(`if (fighter.brace) stepBrace` :5095): hooks inside per-man bodies would hide order, which is behaviour.

**The order is checked against the JS, not against itself**: `stepdump.mjs` (4.4) writes the sequence of probe names
one real JS step fired to `Tests/Golden/step-order.json`; a C# test asserts the two enums, in order, equal it.

### 2.3 Rules that keep the order the source's

- **A loop's body is one phase.** In `Prelude`, man 2's `moveRoot` reads man 1's root as man 1's `updateFeet` left it
  (`opponentFor`, :5430): a loop per call would change results. The body is ported as one method, its `continue`s
  intact (:5091, :5103, :5108).
- **A phase holds no state.** What phases share are World fields or `Engine` fields (`H`, `Stride`, `Bodies`); the
  substep's locals are the `Substep` struct. So a phase can be run alone from a probe record.
- **Guards stay inside the phase** (`if (world.flame)` :5232): the table is the same for every fight.
- **Every loop over a World or Fighter collection is an index loop that re-reads `Count` each turn**, for adds and
  removes alike, with no exemption. JS `for...of` over an array sees items pushed during the loop and skips none of the
  survivors' successors when one is spliced out behind the cursor; `foreach` throws. `OrderedSet` / `OrderedMap`
  enumeration must see entries added during it and skip those removed, as JS Sets and Maps do (asked of C0).
- **Assignment and emptying are different**: `x = []` is a new list (holders of the old one keep it); `x.length = 0`
  is `Clear` (holders see it empty). Both occur side by side at :5189 and :5192.
- **All maths through `Js.Math`** (C0's facade; `System.Math` transcendentals are banned by its scan).

### 2.4 Where physics.js and the 31 cycle modules land

C# has no import cycles inside one assembly, so the 31-module cycle needs no untangling, only an order of work.
`Hacs.Sim.Physics` is the namespace of `src/physics/*.js` (CORE-SEAMS), so physics.js cannot be a class `Physics`: it
becomes these static classes in `Hacs.Sim.Physics`, one file each, cut at function boundaries (the developer adjusts
a boundary by a function, not a region):

| Class | physics.js | Phases served |
|---|---|---|
| `Fighters` | :140-296, :2109-2285 (createFighter, placeFighter, reviveFighter, joinWorld, addConstraint) | making |
| `Arms` | :298-1906 (armFighter, grips, blades in hand), `WeaponPose` :1907-2108 (updateWeapon) | making; 7.4 |
| `Worlds` | :2296-2945 (createWorld, lines, standards) | making |
| `Punches` | :2945-3350 (throwPunch, blocks, payForBlocks) | think's acts; 21 |
| `Intent` | :3350-4139 (updateIntent) | 4 |
| `Feet` | :4139-5060 (updateFeet, stances, jump) | 4 |
| `Balance` | :5304-5417 | 10 |
| `Roots` | :5429-5880 (moveRoot) | 4 |
| `Detail` | :5880-6203 (tiers, chooseDetail, proxies), and physicalMen :5262-5302 | 5, 6, 8 |
| `Timers` | :6204-6590 (nearest foes, bleeding, updateTimers, down and up) | 1, 4 |
| `Motors` | :6590-6830 (motorTarget, integrate, limbShares) | 7.3 |
| `Solver` | :6831-7527 (constraints, joint limits, limp, settle, limb twist) | 7.4, 7.11 |
| `Ground` | :7528-7972 (collideGround, knockOff, moveProps) | 7.11, 10, 11 |
| `Contacts` | :7973-~9700 (collideFighters, collideCrowd, strikers, collideStriker, pushApart) | 7.8 |
| `Wounds` | ~:9700-11344 (the blow landed, wounds, severing, stepHalves, clashBlades) | 7.8, 7.11 |
| `Debris` | :11345-11938 (moveDebris, deliverImpulse, trackHandSpeed, boutWinner) | 7.12, 12, 10 |

(`Stepping`, in `Hacs.Sim.Engine`, is :5065-5239 and `advance` :5419.) The satellites: one static class per module
(CORE-SEAMS), entered from these verified sites:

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

### 3.1 Types (data only)

| Type | Source | Shape |
|---|---|---|
| `Fighter` (partial class) | physics.js:162-286 | Identity matters (`seenPunch` is the other man's `punch`). Declarations generated from the census, in the source literal's order (5.1). |
| Specs: `WeaponSpec`, `ShieldSpec`, `OutfitSpec`, `StyleSpec`, `BodyModel`, `GearTraits` | weapons.js, outfits.js, moves.js, body.js:1117 | **Classes compared by reference; never `record`, never an `Equals` override.** polegrip.js:34 and every identity memo of 1.4 tell two equal specs apart. A scan test bans `record` in `Hacs.Sim`. |
| `Constraint` (class) | physics.js:2284 `{ i, j, rest, compliance }` | List in creation order: `BONE_LINKS` then `BRACES` (:290-291, tables :73-98). A struct array is the first SoA candidate later. |
| Joints | joints.js; physics.js:6931-7045 | No joint objects in the source: limits are computed from particle positions each substep. So none here: `Joints` is functions, `fighter.broken` an ordered set of joint names (:184), `fighter.strain` an ordered map (:6936), `fighter.atLimits` a list (:6884). |
| Muscles / motors | physics.js:6596-6801; `WORLD.motor[group]` :6728 | No motor objects either: a motor is `PARTICLE_INFO[index].motorGroup` (:99) + `body.motorForce[index]`, `strikeForce`, `topSpeed` + the man's state. `ParticleInfo` is a `Tables` member of 15. |

### 3.2 The 6-module cycle, made acyclic by what its edges carry

The cycle body -> outfits -> loadout -> weapons -> pose -> body (+ pose <-> joints) is closed by three thin edges:
`weapons.js:15` imports only `vec` from pose; `joints.js:10` imports only `vec` from pose; `pose.js:5` imports only
`P`, `PARTICLES` from body. Lift those leaves out and the rest is a chain:

```
Hacs.Sim.V3 (pose.js:114-127), Hacs.Sim.Yaw (pose.js:134-159), Hacs.Sim.P (body.js:10-14)     leaves, no imports
  -> Joints (joints.js; V3, Config)
  -> Weapons (weapons.js; V3, ballistics, Config) -> Loadout (moves, Weapons)
  -> Outfits (outfitsets, Weapons, Loadout, armourkinds, coverage) -> Body (aging, physiology, Outfits, peoples)
  -> Pose (pose.js rest; P, Config, Joints, the BodyModel type)
```

- The three leaves are in namespace `Hacs.Sim`, where pose.js and body.js belong as top-level modules (the stub `P.cs`
  is there; C6a moves the file beside `Body`). Same functions under another class name: behaviour untouched.
- **Types first** (C6a): the spec types of 3.1 and the tables' loaders. **Functions after** (C6b), in the chain's order.
- `Tables.Load` builds in the same order, explicitly: no static initialisers, so no initialisation-order hazard. A
  module's top-level derived tables come from `data/*.json` where exported, else are computed in `Load` at the
  module's place in the chain. Any order that works in JS is consistent with this one, since ES modules throw on a
  binding read before its module ran.

## 4. Snapshot: JSON to World and back

### 4.1 Reading

`SnapshotDoc.Parse` reads `{ version, root, rows }` (simsnapshot.js:69) into rows of five kinds and values of seven
(stub `Snapshot.cs`; format simsnapshot.js:34-39). The codec makes one C# object per row, memoised by row index, so
shared rows stay shared and cycles close (as `made` does, simsnapshot.js:80, :95). Two roots:

- `Load(doc)`: the root is `world`, the source's own format. `Engine` and `Memo` are fresh, as in a fresh process.
  Right for a step-0 world and for the JS-restored reference of 4.4.
- `LoadProbe(doc)`: the root is `{ world, engine, memo }`, **one root in one row table**. Mid-fight state needs all
  three: `engine.physics.bodies` and `moving` hold the same Fighter rows as `world.fighters`; an identity memo's keys
  and values are the spec rows the men's weapons point at. Encoded apart, that sharing would be lost.

Unlike `restoreWorld`, which pours into a world made afresh because functions are not data (simsnapshot.js:12-16),
the codec builds the World from the record alone: C# keeps no functions in fields. So **phase parity needs no
`createWorld`**. A row whose JS object holds functions (`{f:1}`: a terrain's lookups) binds to a type that is
`IRemadeAfterLoad`; `world.random` is skipped by name; any other `{f:1}` throws with its path (as simsnapshot.js:89).

### 4.2 Field mapping

| Snapshot | C# | Rule |
|---|---|---|
| `{o}` row at a typed place | class instance; key `fooBar` -> field `FooBar` (`[Js("key")]` where it differs) | a key with no field **throws**; a field with no key keeps its default |
| `{o}` row used as a dictionary (`fighter.damage` :184, `strain`, `world.groundFields`, `world.standards`) | `OrderedMap<string, T>` | insertion order kept; JS's integer-like-keys-first rule applies (`world.formations[fighter.formation]`) |
| `{o}` with keys `l`, `r` (`feet`, `legDamage` :181) | `Sided<T>` (`L`, `R`; enumerates l then r, as `Object.values(fighter.feet)` :5324) | only where the census shows exactly those keys |
| `{a}` of numbers | `double[]` | plain array (`root`, `knock`, `invMass`) |
| `{t:'Float64Array'}` | `double[]` with `[F64]` | the attribute records the row kind for writing back |
| `{t:'Float32Array'}` | `float[]` with `[F32]`, name ends `F32` | `poseVelocity` (physics.js:5976), `proxyFrom` (:5201), groundplan `floor` (groundplan.js:97) |
| `{t:'Uint8Array' / 'Int32Array'}` | `byte[]` / `int[]` | |
| `{a}` of rows | `List<T>`, or `T[]` only where the source never changes its length | |
| `{s}` / `{m}` | `OrderedSet<T>` (`broken`, `limp`, `contacts` :184-189, `world.clashing` :2457) / `OrderedMap<K, V>` | insertion order; object keys by reference |
| number | `double`; `int` only for ids, particle indices, counts and steps | a non-integer into an `int` field throws |
| `{u:1}` / `null` | `null` (`double?`, `bool?`, reference) | 5.3 |
| `{r}` | the row's object | identity kept |
| string | `string` | `state`, `detail`, `corner`, style and weapon keys stay strings; enums are a later pass |

The binder is reflection over public instance fields, cached in the `SnapshotCodec` instance (no static). It runs
at load and save only, never in a step.

### 4.3 Writing back

`Save` and `SaveProbe` read **every value from the typed fields as they are now**. The codec's memory of a loaded
object is two things only: its row's key order, and which of its absent fields were `{u:1}` and which `null`. An
object made since the load writes its fields in declaration order (hence the generated declarations follow the
source literal's order). Tests: (a) **poke test**: for every bound field of every type, by reflection, load a record,
change that one field, save, and the output differs at that key and nowhere else; (b) **round trip**: JS world at step
k -> C# -> JSON -> JS `restoreWorld` -> JS runs N steps, IDENTICAL to JS running on by itself (the check
`tools/snapshot.js` makes for JS alone: test/simsnapshot.test.js:13-18).

### 4.4 Parity: phases, then the whole step, then N steps

CORE-SEAMS has C# run "one think+step" from snapshot k and match k+1. That stays, as the gate at the end of C7.4
and of C8. Before it can run, three facts hold: the think is AI (C8, after C7); a step needs every phase; and what
phases share is in no snapshot. So `Tools~/stepdump.mjs`:

- **One load hook per module**, because a closure sees only its own module's variables: physics.js (its `let`s and
  arrays of 1.3), crowdgrid.js (`crowdGrids`, `liveCrowdGrid`), ai.js (the grids and `headcount`), polegrip.js
  (`poleSpecs`), and each module of 1.4 that has an identity memo. A hook inserts
  `globalThis.__probe?.('Contacts', world, substep, () => ({ stepEvery, posed, bodies, ... }))` at the lines of 2.1
  and exposes the module's values through `globalThis.__state.<module>`; it rewrites `new WeakMap()` at the cited
  cache lines to `new Map()` so a memo can be listed (same lookups; entries are no longer collected, which a fight's
  length does not notice). Nothing is written to `src/`.
- **Each hook asserts the content hash of the file it patches** (the frozen commit's), so a line number can never
  land in a changed file. With probes off, `worldHash` (sim.js:347) of a hooked run must equal the unhooked run's.
- A record is `snapshotWorld({ world, engine, memo })` before a phase and after it, plus the events added. The
  `engine` and `memo` field lists come from the C# `[Lives]` attributes and the memo table (a script writes
  `Tools~/probe-fields.json` from them; a test fails when it is stale).
- C#: `LoadProbe(before)`, `Stepping.Run(world, phase, ...)`, `SaveProbe`, `SnapshotDiff` against "after": positions
  and velocities to 1e-9 relative, everything discrete exact, `rng.state` exact (CORE-SEAMS's tolerances).
- Per-man stages inside `Prelude` and `Finish` get probes keyed (phase, man, stage), one man at a time.
- **Whole-step** (record after the think -> k+1) and **N-step runs** (60 and 600 steps from a record, compared at
  the end with a looser, stated tolerance, and by event kinds) run from the end of C7.4, beside the phases: phases
  find the fault, the step and the run prove the sum. Think parity (k -> after the think) gates C8.
- stepdump also reports, per record, whether JS restored from `snapshotWorld(world)` alone continues as JS did
  (test/simsnapshot.test.js proves it only for a duel and a 2v2, :14): where it does not, module state matters there.

## 5. Dynamic JS shapes

### 5.1 The census, and declarations generated from it

`Tools~/fieldcensus.mjs` (no change to `src/`): runs the oracle corpus and the source's own test worlds, snapshots
every N steps, and for each object kind (by path pattern: `world`, `fighters[]`, `fighters[].weapon`, `events[]` by
`kind` ...) records every key in first-seen order, the value kinds seen (number, integer-only, string, bool, null,
undefined, row kind and element kind), and every row referenced from more than one place. Unioned with a static scan
of `(fighter|world)\.\w+ =` and of the createFighter literal (physics.js:162-286, which fixes the order). Output:
`Assets/Hacs/Sim/Data/schema/shape.json`, reviewed and committed.

`Tools~/gen-shape.mjs` writes the declarations from it: `World.g.cs`, `Fighter.g.cs`, `SimEvent.g.cs` and one file
per sub-object kind, each field with its key, its C# type by the table of 4.2, and the source site that first sets
it. **No state field is typed by hand**; a type the census cannot decide (5.2's mixed fields, 5.3) is set in a small
reviewed override file the generator reads. A test regenerates and fails on a difference. A C#-only mechanic (2.2)
adds a hand-written partial. The census is a floor: a key only an unreached path sets is caught by the static scan
or, failing both, by the codec's throw.

### 5.2 Each shape

| JS | Where | C# |
|---|---|---|
| Fields named `undefined` at birth so all men share a shape | physics.js:190-285 | declared fields, default null |
| Fields added later (`hidden` :2485, `poseOwed` :5100, `poseFar` :5965, `tableDuel`, `ghost` :5938, `brace` :5095, `unperceived` :5927, `mired`, `driven`) | many | declared, found by the census and the scan |
| `fighter.proxyFrom ??= new Float32Array(n)` then `.set(x)` | physics.js:5201 | `if (f.ProxyFromF32 == null) f.ProxyFromF32 = new float[n];` then a narrowing copy; drawn only |
| `for (key of Object.keys(fighter)) if (!(key in fresh)) delete fighter[key]; Object.assign(fighter, fresh, { arena, spawn, dormant, walking, player })` | physics.js:2249-2250 | `fighter.AssignFrom(fresh)`, generated: every field copied from `fresh`, then the five restored. Equal while nothing else tests a key's presence on a fighter (my grep for a quoted key `in fighter` and for `hasOwnProperty` in the sim found only :2249; a computed-key test would not show, so the slice re-checks) |
| `delete world.commands[corner]`, `delete arms[group]`, `delete answers.slip`, `delete seared[key]` | command.js:326-348, :984-991; ai.js:1827-1872; flame.js:427 | `OrderedMap.Remove` (these are dictionaries) |
| `world.groundFields ??= {}; world.groundFields[`${corner}:${kind}`]` | groundplan.js:275-278 | `OrderedMap<string, GroundField>`, null until first use; the key string built the same way |
| `world.trains ??= {}`, `world.discipline`, `world.quarter` keyed by corner | physics.js:2468-2478 | `OrderedMap<string, T>` (corners are open strings; more than two sides exist: ai.js:974) |
| `world.stepLoad ??= { full, unseen, ... }` | physics.js:5272 | `StepLoad` class, null until the first step |
| Events `{ time, kind, ...variant }` | 144 sites | one `SimEvent` class, the union of the fields, nullable. The source reads events by field across kinds (tools/oracle.js:167-173), so a class per kind would add casts at every reader. `Effects` is `List<string>`, the English text exact (oracle.js:67-74) |
| A field holding different types by case (number or object or `false`) | census reports them | `JsValue` (a small tagged struct) for those fields only |
| `for (joint in fighter.strain)`, `Object.values(fighter.feet)` | physics.js:6936, :5324 | `OrderedMap` / `Sided<T>` enumeration |
| `Math.max(...fighter.hitAt)` (:5344), `Math.max(0, ...list)` (:2330) | | `Js.Max` over a span from `-Infinity` (empty gives `-Infinity`, a `NaN` poisons) |
| `x \|\| d` on a number that may be `NaN` (`Math.sqrt(...) \|\| 1e-9` :6840) | | `Js.Or`: `NaN` and 0 both take the default; `x == 0 ? d : x` is wrong |

### 5.3 `undefined`, `null`, absent

C# `null` stands for all three unless the source tells them apart on that field. It does in places
(`fighter.unawareUntil !== undefined` ai.js:1015; `fighter.rush?.shoot !== undefined` physics.js:5157;
`shield !== undefined` vs `null` :2238; `fighter.poseFar = (...) || undefined` :5965; `world.awake !== undefined`
:5960). The census lists every field seen as both `null` and `undefined`; the porting slice greps that field's strict
tests. Where both occur and a strict test exists, the field is a `JsValue`; elsewhere `null` is exact. On save, a
loaded object writes each absent field in the form it was read in; a new object writes `{u:1}` for fields
createFighter names `undefined` and omits the rest. `SnapshotDiff` treats the three as equal except on the listed fields.

## 6. The slice cut

Each row is one Opus session (source lines to read in brackets). Evidence is cumulative: ported unit tests and
goldens as PARITY.md already requires, plus what is named here. **E0 runs beside C6a and C6b and blocks neither**:
it needs from C6 only the spec types' names (3.1), which this document fixes.

| Slice | Source | C# files (in `Sim/Core/`) | Parity evidence |
|---|---|---|---|
| **C6a** types and leaves [~1.5k of code among 9.9k of tables] | pose.js:114-159; joints.js; body.js:1-230; the tables and record shapes of weapons.js, outfits.js, loadout.js | `V3`, `Yaw`, `P`, `Joints`; the spec types; `Tables` and its loaders | goldens for `vec`, yaw, every joints.js export; tables equal the JSON key for key |
| **C6b.1** [~3.4k] | weapons.js functions; loadout.js | `Weapons`, `Loadout` | goldens per export; ported tests |
| **C6b.2** [~4.7k, mostly tables] | outfits.js functions (`gearTraits`, coverage, makes) | `Outfits` | goldens: `gearTraits` for every roster outfit |
| **C6b.3** [~1.9k] | body.js:200-1380 (`buildBody`); pose.js rest (`desiredPose`, `restPose`, IK) | `Body`, `Pose` | golden: `buildBody` and `restPose` for every `WARRIORS` entry and `PRESETS` body, bit-compared |
| **E0** engine frame [simsnapshot.js 131 + tools] (O1's snapshot half) | simsnapshot.js; physics.js:5065-5303 for the table | `Engine/*`; generated `*.g.cs`; `Tools~/fieldcensus.mjs`, `gen-shape.mjs`, `stepdump.mjs` with its hooks | round trip and poke test (4.3) on duel, 2v2, staff, sarhu60; no unbound key over the corpus; hooks hash-checked and proved inert; `step-order.json` equals the enums |
| **C7.1** making [~2.6k] | physics.js:140-296, :298-1906, :2109-2945; formation.js `formUp`, `placeWings` | `Physics/Fighters`, `Arms`, `Worlds`; satellite stub classes | **world-0 parity**: `CreateWorld` for every matrix cell and pair, seeds 1-8, saved and diffed against the JS world at step 0, `rng.state` exact |
| **C7.2** solver [~1.9k] | physics.js:1907-2108, :6590-7527, :7528-7766, :11418-~11520; rising.js `supportLimit` | `Physics/Motors`, `Solver`, `Ground`, `WeaponPose` | phase parity on `Select`, `Integrate`, `Constraints`, `Finish`, `Impulses` from duel probes |
| **C7.3a** roots, timers, feet [~3.3k] | physics.js:4139-5060, :5304-5417, :5429-5880, :6204-6590, :7766-7972; gait.js, footing.js, heat.js | `Physics/Feet`, `Roots`, `Timers`, `Balance` + 3 satellites | phase parity on `Begin`, `Prelude` stages (`moveRoot`, `updateTimers`, `updateFeet`), `Aftermath`, `Props` |
| **C7.3b** intent and blows begun [~2.1k] | physics.js:2945-4139, :5262-5302, :5880-6203; setpoint.js, arts.js, deflect.js, display.js | `Physics/Punches`, `Intent`, `Detail` | phase parity on `Prelude` (`updateIntent`), `ChooseDetail`, `PhysicalMen`, `Proxies`, `Blocks`; `ThrowPunch` world diff |
| **C7.4a** contacts [~1.8k + press.js 267] | physics.js:7973-~9700 | `Physics/Contacts` | phase parity on `Contacts` (no wound landed) and `Press`; `Rng.State` exact |
| **C7.4b** wounds [~2.2k + lodge, gaps, armourwear, wear] | physics.js ~:9700-11417 | `Physics/Wounds`, `Debris` | phase parity on `Contacts` with wounds: events equal field for field, effect text exact; `Debris`, `Lodged`. Then the **C7.4 gate: whole-step parity and N-step runs** over the duel corpus, and **level 2: staff smash, standing** (no AI: oracle.js:156) |
| **C7.5a** down and up [~2.1k] | rising.js, diveroll.js, grappling.js, quadruped.js, afflictions.js | satellites | phase parity where the corpus reaches; else unit goldens |
| **C7.5b** horse [~2.3k] | mounted.js | `Physics/Mounted` | phase parity on `Horses`, `HorseContacts`, `HorseTimers` from a mounted pair's probes |
| **C7.5c** shot [~2.9k] | ranged.js, suppression.js, cover.js, net.js, throwable.js, beltpistol.js, whip.js | satellites | phase parity on `Arrows`, `Nets`, `Thrown`, `Whips` |
| **C7.5d** field [~3.4k] | fieldworks.js, ladders.js, groundplan.js, walkfield.js, stepover.js, brush.js | satellites | phase parity on `Mire`, `Ladders`, `Brushes` (sarhu60 probes) |
| **C7.5e** fire, guns, crowd [~1.9k] | flame.js, artillery.js, crowdgrid.js, tableduel.js | satellites | phase parity on `Flame`, `Artillery`; `collideCrowd` on sarhu600 probes |
| **C8.1-C8.4** [5.7k + 4.5k] | ai.js in two halves at a function boundary near the middle (frame, perception and morale; then `decide` to the end, with finisher.js, movefit.js, parrykeen.js, fearmap.js); command.js + doctrine.js + formation.js; riding.js + battlegeneral.js + finalcharge.js + armycost.js | `AI/*` | **think parity** (k -> after think, `Rng.State` exact: ai.js draws at 64 sites); then think+step as CORE-SEAMS wrote it; **level 2: matrix, pairs, staff parrying** |

Which satellites the corpus reaches is not known yet: the V8 coverage run CORE-SEAMS already plans decides the order
inside C7.5 and what is "ported, unverified". I did not measure ai.js's internal boundaries: C8's cut is by size only.

## 7. Risks the plan misses, ranked

1. **Whole-step parity alone cannot gate C7.** It needs the think (C8) and every phase, so C7.2-C7.4 would be
   ported blind for ~11k lines. Phase parity (4.4) fixes it; it costs the hooks and their inertness proof, in E0.
2. **Mid-fight state lives outside `world`**: stepping state in four modules and the identity memos (1.3, 1.4).
   A probe that misses one gives a C# phase a wrong start and a failure that is not the port's. The dump list is
   derived from `[Lives]` so that adding a field adds it to the dump; the memo verdicts marked unverified are the gap.
3. **A cache that is not transparent and not known to be** (`bluntParts`, `compiledWorks`, `handStrikerCache`: 1.4).
   The reflection test bans statics but cannot tell whether a cache moved to `Memo` changes results. Each needs its
   verdict in PARITY.md from the slice that ports it. And per-world memos differ from the JS game across fights (1.5).
4. **Discrete flips inside a 1e-9 tolerance.** A last-ulp difference in `hypot`, `sin`, `exp` across a threshold
   (`near` physics.js:7986; `checkBalance` :5317) is a whole different step, reported as a failure that is noise.
   `Js.Math` (C0) is the place to remove it: if its functions reproduce V8's bits (goldens decide; I have not verified
   V8's algorithms), a phase's tolerance can be zero. Until then a failure is triaged by re-running the JS phase
   from the C# inputs' bits before anyone debugs.
5. **`undefined` / `null` / `0` / `NaN` / `false`.** `??` vs `||`, `!== undefined`, `Math.max(...[])`, `NaN || d`:
   5.2-5.3. `double?` silently merges cases the source separates. The census finds the fields; nothing finds a
   wrong `??` translation except parity on a path that reaches it.
6. **Collections that change under a loop, and lists replaced versus emptied** (2.3). Wrong either way is silent.
7. **`int` vs `double`.** Ids and indices are JS numbers; `punch.target`, `fighter.focus` (:6058, tested against
   both `undefined` and `null` at :6070) are ids or absent. An `int` field fed a fraction or `NaN` throws at load.
8. **Speed of a faithful mirror.** The JS was tuned for V8 (one hidden class per man: physics.js:190-192; flat arrays
   :5241-5249). A `double[]`-per-vector mirror on Mono may be slower than V8, and sarhu600 is 1800 steps of ~30 ms
   in JS (CORE-MAP 6). Bench each C7 slice on dotnet and Mono; if the level-2 battles are too slow to run, the
   performance pass on `Contacts` and `Solver` is needed before level 2, which CORE-SEAMS forbids: flag early.
9. **Effect text as contract, before C7.4b.** `toFixed` and the English strings (physics.js:9690, :10738, :11463)
   are read by regexp; O1 should freeze the list of effect strings from the corpus as a golden.

## 8. What I would change in CORE-SEAMS

1. "One-step parity" gains **phase parity** before it (4.4): records are `{ world, engine, memo }` in one row table,
   taken by per-module, hash-checked hooks; whole-step and N-step runs stay, as the gate at the end of C7.4 and C8.
2. Add slice **E0** (census, generated declarations, codec, probes, `Stepping`) beside C6; it is O1's snapshot half.
   `createFighter` moves from C6b to C7.1 (it is physics.js and needs `armFighter`, `plantFeet`).
3. "One static class per JS module": allow `V3`, `Yaw`, `P` as leaves in `Hacs.Sim` (3.2), and physics.js as the
   classes of 2.4 (it cannot be `Hacs.Sim.Physics`, which is a namespace).
4. The static-state rule names the homes: `Tables` (immutable after Load, holds `Config` with every per-fight
   switch), `Engine` (a lifetime per field), `Memo` (a verdict per cache). PARITY gains D7: memos per world (1.5).
5. Add to the `Js` rules: index loops re-reading `Count`, without exemption; new list versus `Clear`;
   enumeration-during-change for `OrderedSet`/`OrderedMap`; `Js.Or` for `NaN`; `Js.Max` over spreads; integer-like key
   order for object-as-dictionary; spec types are classes, `record` banned.
6. tools/oracle.js:346-348 describes polegrip as it was; at the frozen commit the spec is built from its key
   (polegrip.js:53-54). The doc gap is the source's, noted, not fixed.
