# Engine roadmap: from today's C# core to a whole, exact, modular RACE

Engine director, 2026-12-06, on pilot `16483dc7`. The owner's direction (2026-12-06): the engine takes the time it
needs; exactly correct beats fast; every shortcoming is found and logged; it is modular both ways (one engine for two
games, one game's assets on two engines, RACE and FACE); it is efficient and physically accurate. This document answers
"how much work is left". It plans; it changes no code, test or golden. `ENGINE-ARCHITECTURE.md` stays the design and
`PARITY.md` the ledger; where this document and the code differ, the code wins.

**How the numbers were made.** Source lines are `wc -l` of `src/` at the port's base `37c54d48`. "Function lines" are
the lines of top-level functions. "Has a C# method" is a sweep by name (`weaponIntent` -> a method `WeaponIntent` with a
body in `Sim/Core`): a floor, not a proof, and it misses a function ported under another name (`envLieOf` is
`EnvLie.Of`). The AI's counts come from the C8a census (`fns.json` joined to `CENSUS.md` as C8b part 1 left it). The
scripts are in the run's scratchpad under `roadmap/` (`closure.mjs`, `sweep.mjs`, `ai.mjs`, `groups.mjs`,
`nodebench.mjs`).

**A developer session** is one developer agent's run to its handoff (about 60% of its context), the unit the lead has
used all along. Measured on the merged slices: a session lands 400 to 1,000 source lines of world-bound code with its
proof (TA5: createFighter, armFighter and createWorld, about 700 lines, proven on 319 fights; TA6: the formation's
placing, about 400; C7.3b part 1: about 900; C8b part 1: 99 functions), or 2,000 to 3,500 lines of tables and pure
functions. Sizes below use 700 for world-bound code. Each merged slice also costs about half a session of fresh review
and the lead's gates; the totals count developer sessions only, so multiply by 1.5 for the team's whole cost.

## 1. Where the engine is

### 1.1 The size of the job

| What | Files | Lines |
|---|---:|---:|
| `src/`, all JavaScript | 253,931 lines | |
| The import closure of `src/sim.js` (what a fight can load) | 186 | 123,469 |
| of it, presentation that rides along (loftbody, basebody, env, townkit, detail maps, i18n, skin) | about 60 | about 35,000 |
| of it, the simulation proper: mechanisms, AI, control, the bout's frame, content, level mode | about 125 | about 88,000 |
| `Sim/Core` C# today | 236 | 128,372 (53,003 hand-written, 75,369 generated) |
| `Sim/Tests` C# | 82 | 22,624 |
| Goldens and probe fixtures | 31 golden files, 12 probe sets | 94 MB and 52 MB |

### 1.2 Ported and proven, by module

"Proven" means a ported source test, a golden by float64 bits or a phase probe passes on it. With M1 (V8's maths in
C#) the transcendental paths are exact too.

| Group | Source | Lines | State |
|---|---|---:|---|
| Foundation, engine frame, codec | physics.js RNG, simsnapshot.js, the census | - | Proven: 373-fight census, 366 classes, 3,035 fields; round trips byte-equal on 12 of 16 dumped fights (4 wait on body input keys) |
| Tables and leaf functions (C1 to C6, C3b, C4) | 28 modules: config, moves, body, pose, joints, outfits, weapons, loadout, handling, horses and others | 19,950 | Proven by goldens, exact by bits |
| Physics modules of `src/physics/` (C7.3a to C7.5e) | 35 modules | 15,028 | Functions proven by goldens. Phases: see 1.3 |
| `physics.js` | 462 top-level functions, 9,483 function lines | 11,937 | 359 functions (7,753 lines) have a C# method; 103 (1,730 lines) have none or a placeholder |
| The lie of open-air places | env/lie.js, env/noise.js | 211 | Proven at world 0 |
| createWorld at world 0 (C7.1 parts 1 and 2) | physics.js:162-440, :2321-2770, formation.js placing | about 1,100 | 360 of 375 corpus fights byte-equal, 0 differ, 3 NotPorted, 12 not loadable |
| The AI cluster (C8a, C8b part 1) | ai, command, doctrine, formation, finisher, fearmap, finalcharge, battlegeneral, parrykeen, movefit, riding, lastgate, matchups | 13,497 | Tables: 1,007 of 1,007 by bits. Functions: 186 of 494 ported (1,462 of 7,832 function lines), all bit-equal on their goldens |
| Content for the two flagship duels (C9a) | roster (4 warriors), arenasize, SimSetup | about 600 | Proven by goldens; a bout cannot yet make its own world |

### 1.3 The step's phases

The step table (`Engine/Stepping.cs`) has 22 step phases and 13 substep phases.

| State | Phases |
|---|---|
| Bit-exact on a probe where the phase does real work | Begin, Press (duel 243, a standing pair), Mire, PhysicalMen (duel), Blocks, HorseTimers, Props, Debris, Lodged, Arrows, Thrown (a grenade in flight); substep Horses (riders), Select, Constraints, Finish, Impulses, Pins |
| Pass, but the probe exercises nothing | Ladders, Brushes (no siege ladder or brush touch in the fixtures), Artillery, Flame (no corpus fight has a gun, a flamethrower or a lit torch) |
| Blocked or inconclusive at the last run on record | Prelude (opponentFor), Aftermath and Integrate (onKnees), Contacts (heldBlades: duel 242, staff 45), HorseContacts (crowdNear, heldBlades), Clinches (a census gap, and ronin47 cannot be recorded), Shoots (rush.shoot), ChooseDetail and Proxies on sarhu60 (crowdNear, onKnees); Nets and Whips have a test and no result in the ledger |
| Not wired: throws `NotImplementedException` | `Stepping.Step`, the Substeps loop, End, CrashQueue; `Sim.Step`, `Sim.Advance`, `Sim.ThrowPunch` |

### 1.4 Not ported

| What | Source | Size |
|---|---|---:|
| `physics.js`: updateIntent, the poses, the punches (C7.3b part 2, running) | :2945-4139 | about 1,180 lines |
| `physics.js`: the arms functions (TA7, running) | :444-1213, 23 named functions and their helpers | about 450 function lines |
| `physics.js`: the weapon's intent and the guard reading. **In no running brief** | :1238-1893: blowComing, guardReading, blowRead, coverArms, interceptBlock, longPoint, shieldOnLine, carryKind, carriedTargets, runGait, runTrunk, runHand, walksFree, brakesFromGait, blendStance, halfGripped, weaponIntent (152 lines), heldOut, strokeTargets, pitchedSwing, closeCut, withinSwing, offBladeIntent, pairedGun | 24 functions, about 490 lines |
| `physics.js`: changing hands and sidearms. **In no running brief** | :480-910: goToGrips, regrip, fitToSaddle, shareAgain, changeHands, releaseWeapon, useMounted, styleForWeapon, unloadBlade, reloadBlade, drawForFinisher, restoreAfterFinisher, sidearmKindOf, sidearmSwapReady, swapSidearm, startPickup, putAway | 17 functions, about 190 lines |
| `physics.js`: small world functions. **In no running brief** | :2768-2944 shedStandard, layWeapon, nearestOpponent, couchedGap, couchedNear, inRiderArc; :4228 crossingTools; :2189-2280 refreshProps, reclothe, reviveFighter, joinWorld (level mode) | about 160 lines |
| `physics.js`: a man cut in two | :9980-10139 trunkSides, trunkHalf, halfPoints, the rest of severTrunk | about 120 lines |
| The AI's world-bound functions | 304 functions: ai.js 134 (3,139 lines; `decide` alone is 585), riding 26 (724), doctrine 24 (635), command 41 (558), finisher 28 (438), lastgate 30 (426), formation 4 (174), battlegeneral 11 (121), others 6 | 6,268 function lines |
| Player control | control.js (70 functions), weaponarts.js, lowstrike.js, runsteer.js | 2,460 lines; 1,559 function lines |
| The bout's frame | sim.js (createSim, stepSim, worldHash, recorder), battleend.js, simsnapshot.js restore | 938 lines |
| Content beyond the two duels | cast.js (76 functions), scenarios.js, custombattle.js, randomarmy.js, muster.js, armycost.js, factions.js, armythemes.js, the rest of roster.js, ratings.js (data) | 19,933 lines, about 2,300 function lines; the rest is data |
| Places the sim reads | places/pyongyang*.js, canaltown.js, townkit/ as far as works, solids and `own` | about 4,400 lines of places, townkit about 6,000 |
| Level mode and story, sim side | levelmode/stage, awareness (1,651), level, ending and 12 more; story/life, ranks, scenes | 7,577 lines |
| Sim logic filed under audio | audio/surface.js surfaceAt, levelmode/water.js, wind.js | about 575 lines |
| The sound log under `world.ear` | audio/log.js: 38 placeholder sites | 297 lines |
| The frame producer's view-side decisions | drama, hitfeel, artdrama, faceexpr, followcam, combatfx, drawnrecord; hrpl.mjs and the recorders | about 3,000 and 1,700 lines |

**Placeholders in `Sim/Core` at `16483dc7`:** 212 NotPorted sites (from 348 before I1a): C7.1 not ported 74, C7.3b 41,
audio 38, the nine blocked swaps (PlanCrossing, ShotPending.WorksOf, RigidAt, ReferenceInputs, BuildBody, StepVessels,
OutfitHead, HelmetNameOf, BareHead), census stand-ins 8, E4b 1, and 41 that stay (guards and census writes).

### 1.5 What has never run

- **A whole substep.** The substep loop throws. The longest thing that has run in C# is one phase from a JS record.
- **A whole step.** `Stepping.Step` throws. Its crowd grid fill around the phases has run only in a golden.
- **A think.** `Think.ThinkAll` stops at its first waiting step; of the think's body, 304 functions are missing.
- **Two steps in a row.** Every proof so far loads a JS record first. No C# state has ever fed a second C# step, so no
  error has ever had the chance to grow.
- **A whole fight,** from C#'s own world 0 to a verdict.
- **Any fight with a gun, a flame, a siege ladder in use, a brush touch, a robot dog's jump or a trunk cut.**
- **About 1,800 lines of impacts, cuts and clashes** (C7.4b) compile and have no executable check.
- **The C# sim under IL2CPP, on ARM64, or in a player.** Only .NET and Unity's Mono on x64 have run it.
- **A step bench.** The bench covers leaf workloads only (rng, config, terrain, press); no step cost is known in C#.

Mutations that passed every test are on record (pushApart; RunSpeed's sprint; ReflexShare's time): proof by phase is
thinner than the phase list suggests. The whole-step runner is what closes that.

## 2. The road to a whole fight in C#, exact by bits

**The target (a):** the two flagship duels (duel-sengoku seed 7, duel-colosseum seed 152), duel-field, 2v2 and the
staff smash, each made by C#'s createSim, thought and stepped in C# alone to the verdict, with the world's record equal
to the sidecar's at every step and `worldHash` equal at the end. Battles, guns, horses and levels are section 3.

Slices in dependency order. "Running" is running now; sizes are remaining developer sessions, with the running session
counted.

| # | Slice | What | After | Source size | Proof | Sessions |
|---|---|---|---|---|---|---:|
| A1 | **TA7**, C7.1 part 3 (running) | The 23 arms functions; marchBefore, onOpenGround; the census needs of four files; KitLevel and PlaceLie bound in HacsPack | - | about 450 function lines, armycost.js 290 | A golden of real call arguments through hash-checked hooks, by bits; writers by the touched records; world 0 at 375 of 375 loadable | 2 |
| A2 | **C7.1d**, the weapon's intent (new; see 2.1) | physics.js:1238-1893, the hand-changing functions of :480-910, :2768-2944, crossingTools | A1's types; can start now in its own files | about 750 function lines | As A1; then the intent stage probes of A3 stop being Inconclusive | 2 |
| A3 | **C7.3b part 2** (running) | updateIntent, easeRunPose, the poses, the punches | - (placeholders into A1, A2) | about 1,180 lines | Stage probes on the duels, 2v2, staff, riders, byte-equal | 2 |
| A4 | **E4b part 2** (waits on the owner) | Identity by reference for MOVES, DEFENCES, STYLES, HORSES, HORSE_SHAPE, SCENARIOS and the places' arenas; the fixtures re-recorded once | the owner's word | branch `ta-core-4-e4b2` exists | Every fixture re-recorded by its own tool, the diff being the identity list only; the binding assertion over the corpus | 1 |
| A5 | **CG**, the codec's memory (new) | A key set to undefined or null against its load; added keys in assignment order; the audit of every lazy `x ??=` maker and null write for its key log ("I1 the rest") | A4 (same files) | SnapshotCodec.cs Remember, :1300-1320 | The four CodecGap writers of the AI golden pass by full hash; the list empties | 2 |
| A6 | **E4c**, the census' last keys | What A1 leaves: kneel, lowStrike, ease, tending, rally, handsDown typed; event.big; halves; hurdle; seared, burning; punch.with; commands and groupCommands; Volley.rank; along | A1 | shape overrides, a full census (22 to 40 minutes each) | gen-shape --check; each tripwire flipped to a real read | 1 |
| A7 | **ORC**, the step runner (running) | The sidecar's record before and after each step; the C# step between; the diff at Relative 0; the table of stops | - | Tools~/live, a harness | Hooks inert by hash; a one-ulp mutation seen | 2 |
| A8 | **I1b**, integration | The 115 C7.1 and C7.3b placeholders and the nine blocked swaps; Step, Substeps, End, CrashQueue, advance; Intent as IPoseIntent, Fighter as IOverdraftFighter and IMaimFighter; every blocked phase probe rerun; new probes (PushApart, CollideStriker) | A1, A2, A3, A5, A6 | about 130 sites | Every phase probe conclusive and exact; ORC's table has no stop on the duel corpus | 2 |
| A9 | **W1**, the whole step | ORC's table driven to zero differing steps on the duels, 2v2 and staff: each difference bisected to its phase by the phase probes, fixed at its cause | A8 | unknown defect count | 0 differing steps at Relative 0, every recorded step; then 60 and 600 steps chained from one record, hash equal | 4 (3 to 6) |
| A10 | **C8b part 2**, the think for a foot fight | The think-parity harness (record before the think, record after); ai.js's 134 functions; finisher's 28; parrykeen, movefit | A1, A2 (inFight, hostile, guardReading, longPoint, nearestOpponent); can start on the functions that wait on nothing | 3,600 function lines | Think parity per step over the duel corpus, rng exact; then think plus step from a record before the think | 5 |
| A11 | **BF**, the bout's frame | createSim's WorldCall onto WorldOptions; stepSim; worldHash; battleend's verdict | A8 | sim.js 279 and battleend.js 144 function lines | worldHash equal to the sidecar's on any record; the verdict equal | 1 |
| A12 | **W2**, the whole fight | From C#'s world 0 to the verdict, think and step, diffed against the sidecar at every step | A9, A10, A11 | - | Every step equal on the five fights; final hashes equal; rerun under Unity's Mono | 3 (2 to 4) |

**Total for (a): about 27 developer sessions, range 22 to 36, three of them running now.** The critical path is A1,
A2, A8, A9, A12: about 12 sessions end to end. A10 (five sessions) and A5 run beside it, so with four lanes the whole
fight is about 12 to 14 sessions of wall time.

### 2.1 A gap in the running slices

`physics.js:1238-1893` (weaponIntent and the 23 functions around it), the hand-changing functions of `:480-910` and
`:2768-2944` have no C# method and are named in no running brief. TA7's list is the 23 functions other slices already
call through placeholders. C7.3b part 2's brief says TA7 ports "heldBlades, bladeFor, strokeOf, opponentFor, aimPoint
and the rest", but C7.3b part 1's handoff lists what updateIntent needs beyond those: blendStance, coverArms,
weaponIntent, pairedGun, fitToSaddle, runHand, couchedNear, inRiderArc, releaseWeapon. So updateIntent will compile and
every one of its stage probes will stay Inconclusive, and the whole step cannot run, until this range has an owner. It
is slice A2 above: about 750 function lines, two sessions, and it sits on the critical path.

### 2.2 Order and rules

- **ORC before more porting is trusted.** The runner's table is the work list for I1b and W1. Nothing after A8 is
  estimated well until that table exists.
- **Per step, never only at the end.** One ulp anywhere diverges a fight chaotically within seconds. The diff is at
  Relative 0 at every recorded step, and a difference is bisected with the phase probes at that step.
- **The gauge does not move.** A5 exists so that undefined against null, and key order, are carried by a mechanism
  (the codec's memory), not by an order-free or nullish-equal diff. Any such loosening is the owner's decision.
- **Fix at the cause.** W1 and W2 fix a port defect in the file of the slice that owns the function, with the source
  line in the commit.
- **The AI can start now.** Many of C8's 304 functions were marked as waiting on census keys that E4a has since
  typed (C8b part 1's note); rerun `c8a/census.mjs` against today's `shape.json` first to see which are free.

## 3. From a whole fight to the sidecar's retirement and the iPhone

### 3.1 The sidecar retired on PC, for the two flagship duels (b1)

| # | Slice | What | Source size | Proof | Sessions |
|---|---|---|---|---|---:|
| B1 | **CTL**, player control | control.js, weaponarts.js, lowstrike.js, runsteer.js; the finisher's played side | 1,559 function lines | The sidecar's scripted play sessions (`pad.mjs` key logs) replayed in C#: every step equal, `parted` empty, the final hash equal; the ported control tests | 3 |
| B2 | **FP**, the frame producer | The frame records the viewer reads (BODY, BASE, ARMS, EXPR, FACE, OUTFIT, the event and wound records), the look and feel packets and the sound cues, made from a C# world | hrpl.mjs 718, the recorders about 1,000, livesim 448; drama, hitfeel, artdrama, faceexpr about 1,300 | The C# producer's frames byte-equal to `replay.mjs`'s recorded frames on the eight replays; the feel and cue goldens unchanged | 4 (3 to 5) |
| B3 | **PB0**, the step bench | Section 5's P0 and P1: the whole-step bench, the allocation count on the substep path | - | The bench in the gates; a duel's step under 0.4 ms and 0 bytes a substep | 2 |
| B4 | **SWAP** | `CSharpSim : IFrameSource` behind LS2's interface; a debug toggle runs both producers on one input stream and diffs each step; a player build with no node | - | Whole-bout hashes agree over the recorded sessions; the owner plays both flagships on C# alone | 2 |

**b1: about 11 sessions, range 9 to 15.** The sidecar stays in the repository as the oracle after the swap; "retired"
means the shipped player does not start it.

### 3.2 Battles and the third flagship, Pyongyang (b2)

| # | Slice | What | Source size | Sessions |
|---|---|---|---|---:|
| B5 | The AI for armies | riding (26 functions), command (41), doctrine (24), formation (4), battlegeneral (11), finalcharge (4) | 2,237 function lines | 3 |
| B6 | C9, the content | cast.js, scenarios.js, custombattle.js, randomarmy.js, muster.js, the roster, factions, army themes, ratings as data | about 2,300 function lines and the tables' generators | 3 |
| B7 | Places the sim reads | Pyongyang's walls, works and `own`; the town kit as far as the physics reads it | scoped by the scene | 2 |
| B8 | Probes the corpus lacks | Fights built from the source modules with a gun, a cannon, a flamethrower, a lit torch, a siege ladder in use, a brush touch, so Artillery, Flame, Ladders and Brushes do real work; ArtilleryTable, FlameTable and the shot specs generated from the source, not typed by hand | - | 2 |
| B9 | The mechanisms still stopping | A man cut in two (trunkHalf and the halves' codec form); a robot dog's jump, recoil and cut leg; surfaceAt and the water; fire's `seared` and `burning` | about 700 lines | 2 |
| B10 | W3, battles whole | ORC's corpus widened to the 33 scenario levels, mounted, sarhu60 and sarhu600; every step equal | unknown defect count | 5 (4 to 8) |
| B11 | Battle speed | Section 5's P2 on sarhu600 | - | 2 |

**b2: about 19 sessions, range 15 to 28.**

### 3.3 Every mode (b3)

Level mode's sim side (stage, awareness, level, ending and the rest: 7,577 lines; `IStage` of ENGINE-ARCHITECTURE
section 3 comes with it) is about 8 sessions; the Last Gate (30 functions, and its AI functions that have no owner
today) 1; the story's runner and battles 3. **b3: about 12 sessions, range 10 to 18.** By the intent these go one
scene at a time, each when its vertical scene needs it, not as one block.

**The sidecar off everywhere: b1 + b2 + b3, about 42 sessions, range 34 to 61.**

### 3.4 The iPhone (c)

| # | Slice | What | Needs | Sessions |
|---|---|---|---|---:|
| M0a | Exactness under IL2CPP, x64 | The whole bit-exact golden suite and the N-step hashes run in an IL2CPP Windows player. Reflection off the sim path or kept by `link.xml`: `RecordWith` calls `JsWith` by reflection (Outfits.cs:404-417); the codec binds fields by reflection | The owner installs the IL2CPP module in Unity Hub | 1 |
| M0b | Exactness on ARM64 | The same suite on an ARM64 device. The open question is fused multiply-add: a C++ compiler may fuse `a*b+c` on ARM64 and change the last bit. First try the compiler flag that forbids contraction; if a path still differs, find it with the phase probes | An ARM64 device (an Android phone or an Apple-silicon Mac serves before the iPhone does) | 2 (1 to 5) |
| M1b | The iOS build | The player with no node and no file the sidecar needed; the data pack in StreamingAssets | The owner's Mac, Xcode and Apple account | 2 |
| M2 | The phone's speed | Section 5's P2 and P3 to the phone's budget for 100 fighters | A phone to measure on | 4 (2 to 8) |

**c: about 9 sessions, range 6 to 16,** on top of (a) and b1. Touch control and the phone's rendering are
presentation and are not counted here.

**M0a and M0b do not need a whole fight.** The goldens already hold tens of thousands of values by bits (leaf maths
16,930; the AI 35,451 and 6,840; V8's maths 60 tests). Running them under IL2CPP on ARM64 answers the largest open
question of the phone build now, for one to three sessions, instead of after 40.

## 4. Modular both ways

### 4.1 One engine, two games: the content seam today

Checked against ENGINE-ARCHITECTURE sections 2 and 3 on `16483dc7`, by the architecture tests' baselines (108 pass, 6
strict rules ignored until their slice).

| Rule | Today | Made true by |
|---|---|---|
| References point down; no engine file names content or the game | Holds by folder and namespace (`Core/Content`, `Core/Game` exist since N1; the AI names no LastGate or Matchups type). One assembly still | R5 (the compiler holds it) |
| No engine code holds a content key | 22 baseline rows in 22 files, up from 16 files when the rule was written: the new ports brought `boxing` (Arms, Fighters, IntentDisplay), `brawler` and `mix` (the AI), `tridentTwo` (Net). 8 rows are the mechanisms' vocabulary and stay | S1 (roles: 10 rows), S2 (tables to data: 4 rows) |
| No named item on the engine's tables | 3 rows: `t.Weapons.Matchlock` in Artillery, `t.Weapons.Whip` in Whip, `Body.DefaultInputs` (a role already) | S1, then S3 |
| A game's data is not compiled into the engine | 26 generated files embed `const string Json` (9 when the rule was written). 13 are the engine's own parameters (the AI's 11 tables, the mounted table, the moves' tap data); 13 hold the game's items: weapons, outfits, outfit sets, loadout, horses, robot dogs, peoples, body presets, pose, the roster, the arenas, matchups, the Last Gate | S3 |
| Tables come from a pack | `Tables.Load(readData)` takes its source; KitLevel and PlaceLie are already options content binds (A1). Tables still takes each table by name | S4, with the Minimal pack fighting 600 steps |
| Moves and defences are a game's data | Name dispatch at physics.js:3143, :3251-3285, :4085-4123 and about 40 sites in the AI; C7.3b part 2 and C8b part 2 port them exactly and list them | S5, behind the 2% step bench |
| A mode steers the engine through an interface | No stage: `CensusGap.Stage` | `IStage`, with level mode (b3) |
| Content the engine still reaches by name beyond the baselines | createSim names places, levels and the guard retainer; the AI's tables hold `['japanese']`, the belt `'knife'`, `'spearThrust'`; fear reads FACTIONS; the table duel reads HACS's ratings; ArtilleryTable's guns typed by hand | S1, S2; `BoutContent` (C9a) |

A second game today would edit: the 14 non-vocabulary key rows, the three named-item sites, the generators (their
tables are HACS's), and the spec classes where a field is required only because every HACS item has it.

### 4.2 One game's assets, two engines: where FACE's swap would cut

Checked against section 9.

| Seam | Today | Where the cut runs | Made true by |
|---|---|---|---|
| The contract (presentation sees no engine type) | The viewer reads recorded frames through `IFrameSource` and reaches the engine in 5 namespaces and 3 files (ArmourPipeline and HandsFeetDress into Body, the viewer's EnvLie into Physics). The frame format and the feel packet define a fighter's visible state twice | At `IFrameSource` and the frame producer | K1; **B2 first** (4.3) |
| Events without prose | The engine writes English into events (`'cut down by canister'`); about 18 lines in the physics by the architecture document's count | At the event's `killedBy`, `reason` and `effects` fields | K2 |
| Content describes the thing, not the solver | 8 spec fields are RACE's tuning: a weapon's wrist omega and zeta, contactSeconds, rotation, threat; an outfit's damageDealt, skillFactor, poise, cutProof | In the generated spec classes | K5 |
| Rating tags | None; no item carries one | The pack's loader | K4 |
| The solver apart from the mechanisms | `Solver.cs` and `Terrain.cs` name no combat type. Six solver files name 20 combat types between them (15 when the ratchet was set; the growth is one row, `SolverPending.cs`, which I1a made the solver's single forwarding file) | **`SolverPending.cs` is the cut:** the solver reaches point, the style's stance, riseTarget, diveRollTarget, riseForces and the wounds only through it. Keep it as the hook list | K3 |
| The harm model apart | `Wounds.*.cs`, `Blunt`, `Gaps`, `ArmourWear`, `Wear`, `Lodge`, `Afflictions`, `Maiming`; entered from `Contacts.Blows` (registerWeaponImpact, registerShieldImpact, clashBlades), `Knocks`, the bleeding in `Timers` | At those entry calls: FACE answers them with stagger, knockdown and knockout | K3's line; the owner's open question (harm only, or the whole middle layer) |
| The rig as shared data | `BodyModel` carries strength, endurance and fracture limits beside the skeleton | Inside `BodyModel` | K3 |

### 4.3 What to do before parity, because after costs more

Section 9's rule stands: the seams are slices after parity. Five things are cheaper now, and none of them moves a
golden.

1. **Write the frame producer (B2) against the contract's shape.** B2 is new code that reads a fighter's visible
   state: side, the rig's joints, what is held and worn, state, the move and its phase, stamina, and RACE's optional
   facts. If it reads `Fighter` directly, K1 rewrites it. If it reads a small interface that `Fighter` implements, K1
   is a move. Same cost today; about two sessions saved later, and the "visible state defined twice" finding closes.
2. **Register every identity module in A4's one re-record.** Each new identity module re-records every probe fixture.
   Before the re-record, run one census of which objects a world holds by reference across the 373 fights, and
   register all of their modules together (the places' arenas, SET_POINT_MOVE, the walk and run stances, and what C9's
   cast will bring), through the pack, as the lead decided. Keep the paths in the source's names
   (`scenarios.js:SCENARIOS.x`), never C# names, so R1 and R6 cannot touch a fixture.
3. **Generate the hand-typed numbers** (ArtilleryTable, FlameTable, the shot specs: Artillery.cs:20-52,
   Tables.cs:45-62) before B8's gun and flame probes. A mistyped number there shows only as a diff in a fight nobody
   has run.
4. **Decide `internal` with `InternalsVisibleTo` now** (the I1 checklist asked for it before I1). Every ported function
   is public today. R5 and K1 need narrow surfaces, and the list to narrow grows with every slice.
5. **Keep the dispatch lists.** C7.3b part 2 and C8b part 2 list each site that selects on a move, defence, style or
   item name, with its source line, as C7.3b part 1 did. S5 and S1 then start from a list, not a search.

Not before parity: R1's moves (they would conflict with every running lane), S3 and S4 (the generators are still
growing), K3 (the state split; the advice of section 10 stands: the solver stays a namespace held by its ratchet until
a second core or the skiing simulator exists).

### 4.4 The refactors' size (d)

| Slice | Sessions | Slice | Sessions |
|---|---:|---|---:|
| R1 move only | 1 | K1 the contract | 3 (2 with 4.3 item 1) |
| S1 roles | 1 | K2 events and the rating policy | 2 |
| S2 content-keyed tables to data | 1 | K4 rating tags | 1 |
| S3 schema apart from data | 2 | K5 tuning out of the specs | 1 |
| S4 tables from a pack, the Minimal pack | 2 | K3 the solver apart | 5 (4 to 8) |
| S5 moves and defences as data | 3 (2 to 4) | R5 the assemblies | 1 |
| R6 names | 1 | | |

**d: about 19 sessions without K3 (range 16 to 26), 24 with it.** "One engine, two games" is R1, S1 to S5 and R5:
11 sessions, proven by the Minimal pack. "One game, two engines" is K1, K2, K4 and K5: 7 sessions, with K3 only when a
second core exists.

## 5. Efficient and physically accurate

### 5.1 The performance plan

**The baseline the C# step is read against** (the JS sim under Node 22 on this laptop, median of three runs, other
lanes running beside it; `roadmap/nodebench.mjs`):

| Fight | Men | Think, ms a step | Step, ms a step |
|---|---:|---:|---:|
| duel-sengoku | 2 | 0.096 | 0.384 |
| duel-colosseum | 2 | 0.081 | 0.383 |
| 2v2 | 4 | 0.121 | 0.573 |
| mounted | 2 | 0.028 | 0.542 |
| sarhu60 | 60 | 1.345 | 4.353 |

A step is 16.7 ms of game time, so on PC the JS sim uses about 3% of a frame for a duel and a third of one for sixty
men. The C# step has no number yet. On the leaf bench .NET runs ported arithmetic at 0.7 to 15 times Node's speed (press 0.7, terrain 2.6, ageing 14.6)
and loads and parses 2 to 50 times slower (the config's load: 432 ms against 8).

| Stage | What | Gate |
|---|---|---|
| P0, with A9 | **The whole-step bench:** duel, 2v2, sarhu60, sarhu600; think and step apart; median of 7 after 3 warm-ups, the checksum being `worldHash`; Node beside .NET and Unity's Mono. It joins the gates. Every 2% gate in ENGINE-ARCHITECTURE (S5, K1, K5, K3) needs it, so none of those slices can start before it | Hashes equal; a recorded baseline |
| P1, with B3 | **Allocations on the substep path.** Counted first, per substep, by a test (the viewer's reader has such a test at 0 bytes). Known sources: `foreach` over OrderedMap and OrderedSet (a boxed enumerator: Contacts.cs:546-592); collideFighters' per-substep `hips` and `beyond` arrays; a closure per call in Press; `new StanceFitTable()` per man per step; an adapter per think (MoveWeaponOf); a fresh intent with a key log per man per step; 203 `new double[3]` and array-literal sites in the hand-written physics, 44 of them in the solver, contacts, feet and roots. Scratch buffers on the world's engine state replace them only where the source's object is never kept or compared | 0 bytes a substep on the duel; hashes equal |
| P2, with B11 | **Cost by phase on sarhu600,** from the phase probe's hooks as timers. Then the fixes the profile names: the key log as per-class key ids instead of string lists searched linearly; the memos that do not depend on the fight kept on the shared tables, so a batch does not refill them; a struct enumerator in Foundation | The bench against P0; hashes equal |
| P3, with M2 | **Data layout.** A man's particles are already flat `double[]` (`Fighter.X`, `.V`), as the source's typed arrays. One slab per world for them; the step's flat per-man arrays (`stepEvery`, `posed`, `bodies`) as the source's comment already sketches for a native port; Burst on the solver's loops (Integrate, Constraints) where the data is flat. Doubles stay: Burst compiles double arithmetic, and each loop keeps the source's operation order with no fast-math and no fusing | Bit-equal by ORC at every step, on x64 and ARM64 |
| P4, the owner's call | **Float, or a reordered loop.** This changes bits. It is allowed only "where the oracle still passes" (level 2: 32 seeds, tolerances unchanged), and it ends exact parity with the web for that build. It is a different product decision from P0 to P3 and is not assumed in any total | The oracle; the owner |

Independent fights in parallel, one world per thread, are safe today (no static state) and serve matchup batches; they
need no slice beyond a runner.

### 5.2 Where the physics is approximate in the source itself

The port carries these exactly (port, don't improve). Each is on the findings list. "After parity" means: the web
source is no longer the gauge for that mechanism, so the fix needs the owner's word, a new baseline for the oracle and
a rerun of the matchup evidence. None is in a total above.

| Where | What the source does | Kind | What fixing it means |
|---|---|---|---|
| physics.js:4765 floorBelow | Reads a foot's floor at x = 0 on fieldworks (floorUnder called without x and y) | bug | Feet land on the right ground in every works fight; every works fight changes |
| physics.js:7741 harmShare | Always blunt | bug | Cut and pierce shares reach the solver's harm; wounds change wherever it is read |
| physics.js:7337-7341 | A NaN strain breaks a joint | bug | A guard; changes only fights that reach a NaN |
| physics.js:10625, :11182 | The blade that chips is `fighter.weapon`, not the blade that struck | bug | An off-hand obsidian blade chips; changes paired-weapon fights |
| physics.js:8630 `placed` | Compares undefined with undefined as true | quirk | Check what was meant, then fix |
| artillery.js:150, :516, :543 | A cannon ball's wound is the matchlock's wound table scaled by the energy left | a multiplier, against "simulate, don't script" | Derive the wound from the ball and the tissue model; every artillery fight changes |
| afflictions.js:73-76 | Cold kept by dress is a number per outfit name, and a new outfit silently gets `clothes` | a table keyed by content | Derive from coverage and layers; cold fights change |
| outfits.js:855, :1288-1290, :3517 | damageDealt, skillFactor and poise are multipliers on an outfit; cutProof stands for covered joints | multipliers, which the intent rules out | Derive from the armour's gaps and mass; many matchups change. This is K5's second half and what lets FACE read the same pack |
| weapons.js:496 | A weapon's wrist omega and zeta, contactSeconds and rotation are solver tuning on the spec | tuning | Derive contactSeconds from the head's material and the rest from mass and balance |
| whip.js:11 | Every rope weapon reads one global WHIP table | one item's numbers as the mechanism's | The rope's numbers on the weapon; no change for the whip |
| ballistics.js rangeTable | NaN holes above 1,000 m/s (a shot moving more than 1 m a step) | a limit | Sub-step the flight; no change below the limit |
| press.js recordContact | Contact keys collide once ids reach 65,536 | a limit | A wider key; no change below it |
| terrain.js rayBlocked, sweepReach | Never end on an infinite segment | a limit | A guard |
| mounted.js:2239, :1353, :1791 | friendlyAvoid uses the unscaled clearance for one test; strikeHorses ignores its time, collideHorses its step | quirks | Small; changes mounted fights in the last digits and then chaotically |
| quadruped.js:77, :319 | QUAD_BODIES goes stale when a body's masses change, and a save and load resets it; styledCharge reads a field no style has | bugs | A replay across a save is then the same fight |
| physics.js:5070 stepStamp; polegrip.js:30; roster.js:172 | State kept across fights in one process | bugs | The port already keeps these per world (D6, D7); the fix is on the web side |
| ai.js:2463-2468 switchMix | Throws when a mix holds only the man's own style | bug | A guard |
| physics.js:5976 | Pose velocity kept in float32 | a precision choice | Double; every fight changes in the last digits |
| Chrome and Node | Differ in the last bit of cos and exp, so the web page drifts from the Node record after about 4 s on duel-colosseum | platform | The C# engine is the fix: with M1 a seed gives one fight on every platform. The web would need the same maths in JS to agree |

**The order after parity:** first the fixes that change nothing below a limit (guards, key widths); then the bugs, one
at a time, each with the oracle's 32-seed run before and after and the matchups that move named; then the derived
quantities (the multipliers and tuning fields), which are engine work in their own right and the real content of
"physically accurate".

**A check the port makes possible.** The solver's own accuracy (energy and momentum over a step, constraint drift,
the error against a smaller time step) has never been measured in either language. Once the C# step runs, a test can
step the same world at 8 and at 16 substeps and report the difference per quantity. It changes no number and says
where the approximation is largest. One session, after A9.

## 6. The total

Developer sessions remaining, the running ones counted. Multiply by 1.5 for review and the lead's gates.

| Target | Sessions | Range | Depends on |
|---|---:|---:|---|
| (a) A whole fight exact: the flagship duels, think and step in C# | 27 | 22 to 36 | - |
| (b1) The sidecar retired on PC for the two flagship duels, played | 11 | 9 to 15 | (a) |
| (b2) Battles and the Pyongyang flagship on C# | 19 | 15 to 28 | (a); beside (b1) |
| (b3) Every mode: level mode, the Last Gate, the story | 12 | 10 to 18 | (b2), scene by scene |
| (c) The iPhone build, engine side | 9 | 6 to 16 | (a), (b1); M0 can start now |
| (d) The modular refactors, without K3 | 19 | 16 to 26 | P0; each when its files are free |
| K3, the solver apart (advised: not until a second core exists) | 5 | 4 to 8 | all of (d) |
| **All of it, without K3** | **97** | **78 to 139** | |

The flagship duels playable on PC with no sidecar are (a) + (b1): about 38 sessions. The same on the iPhone adds (c):
about 47. With four lanes the critical path to (a) is about 12 to 14 sessions of wall time.

### 6.1 The risks that could double it

1. **The first whole steps.** About 11,000 lines of physics have been proven a phase at a time from JS records and
   never run together; 1,800 lines of impacts and cuts have no executable check; three mutations are known to pass
   every test. W1, W2 and W3 are sized at 12 sessions and could be 25. What holds it down: ORC's per-step diff, the
   phase probes to bisect with, and doing W1 on the duels before anything else is built on it.
2. **Exactness on ARM64 under IL2CPP.** Not testable today: no IL2CPP module and no device. If the compiler fuses
   multiply-adds and the flag does not hold everywhere, every arithmetic expression on the sim path is a suspect, and
   the phone either loses "the same seed, the same fight" with PC or costs many sessions. What holds it down: M0a and
   M0b now, on the goldens that exist.
3. **The record as the gauge.** Byte equality of the whole record also measures things that are not behaviour:
   undefined against null, key order, identity. Each one costs a mechanism (the key log, the codec's memory, the
   identity list), each new identity module re-records every fixture, and each re-record waits on the owner. A5 and
   4.3 item 2 hold it down; the alternative, a diff that ignores them, is the owner's decision and has its own cost
   (an audit that no source code iterates those keys).
4. **The AI's size and shape.** 6,268 function lines remain, `decide` is one function of 585 lines, and the think
   draws from the fight's RNG, so one missed draw shifts every later one. Think parity per step is the instrument;
   the harness is part of A10.
5. **The phone's speed with exact doubles.** If P1 and P2 do not reach the phone's budget for 100 fighters, P3's data
   layout touches most accesses of a man's state, on the scale of K3. Float (P4) would end exact parity.
6. **The source moves.** The port's base is `37c54d48`. The web game's newest branch (`night-r2`, `515af919`) already
   differs from it in 18 source files (+1,013, -140 lines), 5 of them simulation modules (+252, -35: the rise, the
   landing's fractures). Catching up means a new census, new goldens and a re-port of each changed function. It is
   mechanical for tables (the generators' `--check` and the hooks' file hashes find every change) and manual for
   functions. Each month adds to it. The owner decides when the base moves; the cheapest moment is right after (a),
   before the corpus widens.
7. **One laptop.** One Unity at a time, a full census of 22 to 40 minutes, the AI world golden at 4.5 minutes in .NET
   and 23 to 29 under Mono, two freezes on record. Lanes wait on the memory gate, not on each other's code.

### 6.2 What only the owner can unblock

- The fixture re-record for E4b part 2 (A4), asked once for every identity module (4.3 item 2).
- The IL2CPP module in Unity Hub, and an ARM64 device to test on (M0a, M0b).
- Whether the port's base moves to a newer source, and when (risk 6).
- The open questions of ENGINE-ARCHITECTURE section 10 (the `Ace.*` name, where FACE's line sits, K3's timing, the
  rating tags).
- Any fix of section 5.2, and float (P4).

## 7. What the lead should change in the running slices

1. **Give physics.js:1238-1893, :480-910's hand-changing functions and :2768-2944 an owner now** (slice A2, section
   2.1). Either extend TA7's list or start a developer in new files (`Physics/WeaponIntent.cs`, `Physics/Hands.cs`).
   Tell C7.3b part 2 which names are TA7's and which are A2's, so its placeholders name the right slice.
2. **Start M0a and M0b as soon as the owner installs IL2CPP:** the bit-exact goldens under IL2CPP, then on ARM64.
   They need no whole fight and they settle risk 2.
3. **Start the AI's next part (A10) now, beside Track A,** in the AI's own files, beginning with the think-parity
   harness and a rerun of the C8a census against today's `shape.json`. It is five sessions that the critical path
   does not wait for.
4. **Put the codec's memory (A5) before I1b,** not inside it. Otherwise ORC's first whole steps fail on undefined
   against null and key order, and real differences hide among them. Ask ORC to report those classes of difference
   apart from numeric ones in its table.
5. **Ask ORC to time each phase while it steps** (the probe hooks already bracket them). That is P0's first number
   for no extra slice.
6. **In A4, register every identity module at once** and keep the list in the source's names (4.3 item 2).
7. **Ask B2's brief (later) for the contract's shape** (4.3 item 1), and ask TA7, C7.3b part 2 and C8b part 2 to keep
   their dispatch lists (4.3 item 5).
