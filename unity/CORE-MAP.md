# HACS core simulation: module map for the C# port

Repo: worktree `unity-pilot` (HEAD 3c6712c8; sim source frozen at HACS 37c54d48 per unity/PARITY.md). All numbers measured by static import walk (script in scratchpad: graph.mjs/min.mjs/scc.mjs/gen.mjs) plus tools/coupling.js output. Test counts = `test(`/`it(` lines at line start in test files that import the module DIRECTLY (upper bound for "covers"; transitive coverage via physics.js is far larger).

Repo totals: src 253,931 lines (251 files at src/ top level + subdirs), test 52,307 lines (354 files, 349 `*.test.js`, ~2,492 test() calls; 346 of them import src).

## 1. Headless simulation boundary

Oracle entry: `tools/oracle.js` (403 lines). Static imports are only node builtins. Per job it dynamic-imports (string literals, no other dynamic import() anywhere in src): `src/ai.js`, `src/physics.js`, `tools/simcases.js`, `src/tableduel.js`. simcases imports body, physics, scenarios, tableduel, roster, custombattle, muster.

Three nested sets (all counted from the real import graph):

| set | modules | lines | definition |
|---|---|---|---|
| A. full static closure of oracle.js | 170 | 117,890 | everything Node loads (includes townkit/env/loftbody/basebody/places because scenarios.js, custombattle.js and wind.js import them) |
| B. "core" per tools/coupling.js | 117 | 84,771 | A minus edges in coupling.js `DATA_PULLS` (scenarios->places/pyongyang.js, custombattle->places/pyongyang+canaltown, wind->levelmode/stagelooks): presentation dragged in only to fetch one table or plan |
| C. **oracle-needed (use this)** | **111** | **82,702** | B minus what only `simcases.custom()` uses (custombattle.js, muster.js, unitedit.js, savedsetups.js, randomarmy.js, story/ground/walls.js). Includes tools/oracle.js (403) and tools/simcases.js (88); 109 src modules = 82,211 lines |

Set C is browser-free. Scan for THREE|document|window|localStorage|navigator|AudioContext|globalThis|performance|setTimeout|fetch|process over set C finds only: `src/env/noise.js:5` (a stale `/* global THREE */` comment) and prose uses of the word "window". No DOM/Three.js/browser global in the oracle-needed set. (tools/oracle.js uses process/fork/fs/Date, harness only.)

Static-import-only (in A, not in C): 59 modules, 35,188 lines. They are loaded by Node but never *called* by a fight. The DOM/Three/clock sites inside them (file:line, first/typical):

| module (lines) | where | what |
|---|---|---|
| places/pyongyang.js (2550) | :1354 `document.createElement('canvas')`; THREE x8 | town builder; the sim needs only `pyongyangTownTerrain` / `pyongyangPlan` (solids, wall/field plan), imported by scenarios.js, custombattle.js |
| places/canaltown.js (855) | THREE.Group :837 | `CANAL_TOWN`, `canalTownPlan` for custombattle.js |
| townkit/place.js (518) | :97 `new THREE.BufferGeometry` (25 refs) | |
| townkit/stir.js (580) | :481 THREE.Group | |
| townkit/weather.js (966) | :209 THREE.Vector3/Color | |
| townkit/tex.js (531) | :13 `/* global THREE */`, :519 DataTexture | |
| townkit/lay.js | :66,:356 performance.now; :371 DataTexture | |
| townkit/beams.js | :154 BufferGeometry | |
| townkit/near.js | :43 `now = () => performance.now()` | |
| env/air.js (824) | :7 THREE global, :142, :235 DataTexture | env/config.js, env/lie.js, env/noise.js are pure and ARE in set C |
| env/post.js (447) | :13, :272 ShaderMaterial | |
| env/terrain.js (684) | :7, :242 `THREE.DataUtils.toHalfFloat` | |
| env/press.js (449) | :14, :100 `typeof THREE` | |
| env/noisetexture.js | :15 DataTexture | |
| levelmode/kitshadow.js | :25 DataTexture, :134/:210 performance.now | |
| levelmode/sectionstream.js | :89 `now = () => performance.now()` | |
| shadowcache.js | :115 THREE.VSMShadowMap | |
| occluders.js | :12 THREE, :201 Box3, :280-287 performance.now | |
| meshpack.js | :11, :21 BufferAttribute | |
| skindetail.js | :109-114 DataTexture | |
| basebody.js (1868) | :1148,:1225 `globalThis.BASE_WIDTHS` (debug hook) | body mesh; not needed by sim |
| detailmaps.js (816) | :29 `typeof location !== 'undefined' ? location.hash` | |
| loftbody.js (6462) | imports body/basebody/bodymesh/rig/sculpt/skinrules/detailmaps | pure mesh generation, pulled via pyongyang.js only |
| audio/cries.js, audio/sfx/voice.js, audio/synth.js | Math.random (synth:117,147,233,251; voice:116,121; cries:168) | reached via control.js/awareness.js (presentation) |
| control.js (1626), levelmode/awareness.js (1652), levelmode/stage.js, runsteer.js, lowstrike.js, weaponarts.js | pure game logic (coupling.js: "sim") | in A only through wind.js->levelmode/stage.js |

Notes: `physics.js` imports `audio/log.js` (298) and `audio/surface.js` (133): a sound-event log that is a no-op unless `world.ear` is set (log.js header lines 1-10); the port can stub it. The formal production boundary is `src/sim.js` (458 lines: createSim/stepSim, "nothing reads the page, the camera, the keys or the clock") plus `simsnapshot.js` (131) and `simworker.js` (131); the oracle bypasses it and calls `thinkAll(world, dt)` + `step(world, dt)` directly (oracle.js:133-135, :183-190).

tools/coupling.js (existing audit, run it: `node tools/coupling.js`): 519 modules: sim 146 (97,001 lines), mixed 1, pulled 43 (27,348), presentation 162 (94,149), presentation-pure 167 (35,704).

Existing port groundwork already in the repo: `data/*.json` (25 files, written by `tools/exportdata.js`, schema in data/SCHEMA.md) and a pure-C# menu pilot in `unity/` (asmdef `Hacs.Menu`, `noEngineReferences`, LangVersion 9, dotnet test; unity/SEAMS.md, PARITY.md).

## 2. Layering (set C, 111 modules, 82,702 lines)

Layer assignment is mine (by role); `*` = member of an import cycle (see cycles). Imports listed are in-set only. Exports are first 10 `export` names. Tests = direct-importer test files.

Cycles (ESM circular imports; C# needs partial classes / one assembly / static classes):
- SCC-1 (6): body.js <-> outfits.js <-> weapons.js <-> pose.js <-> joints.js <-> loadout.js (body->outfits->loadout->weapons->pose->body).
- SCC-2 (31): physics.js plus 30 satellites that import it back: physics/{whip,afflictions,heat,display,quadruped,gait,diveroll,lodge,brush,ladders,artillery,beltpistol,throwable,net,grappling,suppression,cover,flame,stepover,rising,footing,mounted,fieldworks,ranged}.js, doctrine.js, battlegeneral.js, command.js, formation.js, audio/surface.js, audio/log.js. ~22,000 lines. physics.js alone is 11,938 lines (178 exports).
- Acyclic depth (condensation): 0 = leaf data (25 modules); 1-5 = body/weapons/pose etc.; 6 = the SCC-2 blob; 7 = finisher, movefit, parrykeen, walkfield, riding, roster, scenarios; 8 = ai.js, simcases; 9 = oracle.

Layer totals:

| layer | modules | lines |
|---|---|---|
| L0 data/constants (tables, generated ratings, i18n strings) | 31 | 24,546 |
| L1 math/geometry/height fields (RNG is in physics.js:121-137) | 14 | 3,522 |
| L2 body/muscles/life/horses | 9 | 2,973 |
| L3 weapons/armour/gear + weapon-class mechanisms | 19 | 13,435 |
| L4 physics world + combat rules | 21 | 22,896 |
| L5 AI + command/doctrine + table duel | 10 | 9,490 |
| L6 scenario/roster/cast/orchestration (+ tools/simcases, tools/oracle) | 7 | 5,840 |

Where the named mechanisms live: XPBD particle layout `body.js:10` (PARTICLES x15: head, neck, l/rShoulder, l/rElbow, l/rHand, pelvis, l/rHip, l/rKnee, l/rFoot), SEGMENTS `body.js:17`; constraint creation `physics.js:2280 addConstraint`; step `physics.js:5073`; `WORLD.substeps = 8` (`physics/config.js:6`); per substep: `integrate` `physics.js:6698`, `solveConstraints` :6831, `solveJointLimits` :6931, `motorTarget` :6596 (muscle-limited motors; muscle tables in body.js/physiology.js/life.js), `collideFighters` :7973, `collideGround` :7528. Joint maths `joints.js` (264), vector lib `pose.js` (`vec`, 470). Bout end `boutWinner` :11932. Fixed step 1/60 s (`advance` :5419 loops `think` then `step`).

## 3. Leaf / near-leaf modules (candidate first slices)

Leaf = no in-set imports (or data-only imports, not in a cycle). Lines | imports | direct-importer tests (files / test() calls).

| module | lines | in-set imports | tests (files/calls) | note |
|---|---|---|---|---|
| physics/config.js | 1969 | - | 26 / 278 | `WORLD` tuning table (substeps 8, tiers, weapons...). Exported in data/physics-config.json (33 KB). Contains `Infinity` (1 value) |
| moves.js | 2774 | - | 47 / 374 | MOVES, STYLES, DEFENCES, STRATEGIES; data/moves.json (292 KB), 4 `Infinity`s; mostly tables plus small functions |
| weapons.js (SCC-1, not leaf) | 3126 | pose, ballistics, config | 59 calls in direct-importer files (weapons.test.js alone 27) | WEAPONS/SHIELDS/MATERIALS/BLADES/PUNCTURE tables + `effectiveMassAt` etc; module-level scratch Float64Arrays :2028-2032 |
| armourkinds.js | 678 | - | 0 direct (covered via data/armourkinds.json check) | ARMOR_KINDS; data/armourkinds.json 75 KB |
| outfitsets.js | 617 | - | 3 / 22 | |
| peoples.js | 300 | - | 1 / 2 | |
| aging.js | 110 | - | 2 / 13 | pure functions |
| maiming.js | 169 | - | 1 / 11 | MAIMING table + functions; data/maiming.json |
| physics/ballistics.js | 284 | - | 5 / 36 | pure projectile maths (drag, arcs; uses exp/pow) |
| physics/overdraft.js | 88 | config | 2 / 28 | fatigue/overdraft curve |
| physics/press.js | 267 | config | 1 / 6 | crowd press |
| physics/terrain.js | 642 | config | 30 / 331 | height field, solids; pure maths; well tested |
| physics/effort.js | 38 | weapons, config | 1 / 7 | |
| physics/hilt.js | 82 | pose | 2 / 15 | |
| physics/polegrip.js | 155 | pose | 0 | staff grip; WeakMap spec cache at :30 (oracle-visible state, see risks) |
| physics/jump.js | 130 | body, config | 3 / 26 | |
| physiology.js | 370 | aging | 10 / 78 | body-composition / strength model |
| handling.js | 131 | body | 3 / 18 | |
| stancefit.js | 98 | body | 1 / 3 | |
| coverage.js | 157 | armourkinds | 1 / 10 | armour coverage of body regions |
| horses.js | 287 | outfits, robotdogs | 13 / 108 | |
| crowdgrid.js | 325 | body | 1 / 5 | spatial grid; Float64/Int32Array; module `liveCrowdGrid` :26 |
| levelmode/water.js + config.js | 241 + 98 | config | 6 / 67 ; 4 / 59 | |
| props/arenasize.js | 68 | config | 1 / 6 | |
| env/noise.js | 111 | - | 0 | mulberry-style value noise (`Math.imul` hash :19-21) used by env/lie.js (ground relief for open-air places); no test |
| tableduel.js | 283 | body, ratings, outfits, moves, crowdgrid, config | 3 / 12 | needs RATINGS (12,467-line generated table) |
| ratings.js | 12467 | - | 4 / 23 | GENERATED by tools/ratings.js (Bradley-Terry fit, 25,420 bouts); one `export const RATINGS = {...}` object, pure data |
| i18n/* (21 files) | ~3,700 | - | - | string tables; only reached via roster.js -> i18n/words.js; port can drop (set C only needs `words.js` for names) |

Recommended first slices, in order (tests already exist in JS to port as C# golden tests):
1. Data loader for `data/*.json` (exportdata.js already writes 25 files; handles `$number` Infinity/NaN and `$set`). Functions in data (25 `SCENARIOS[*].cast`, getters) are NOT in JSON: port as code.
2. RNG: `rngStepper`/`seededRandom` physics.js:121-137 (mulberry32, uint32 state, `Math.imul`); plus FNV-1a hashes physics/wear.js:17-20 and armythemes.js:335. 20 lines, bit-exact testable.
3. physics/config.js + moves.js + armourkinds.js + weapons tables (via JSON export) then pose.js `vec` + joints.js maths.
4. physics/ballistics.js, overdraft.js, press.js, terrain.js (30 test files), polegrip.js, hilt.js, effort.js.
5. aging.js, physiology.js, maiming.js, coverage.js, handling.js, stancefit.js, horses.js (13 test files).
6. body.js (PARTICLES/SEGMENTS/PRESETS, `normaliseInputs`) + life.js: then the 15-particle fighter creation `createFighter` physics.js:158.
7. Then the SCC-2 blob (physics.js and satellites) as one assembly: solver, motors, collisions (the real work: ~22,900 lines, no leaf break-up possible since it is cyclic through physics.js).

## 4. Determinism

- Seed: oracle jobs carry integer `seed` (1..8, battles 1..3). `createWorld(inputs, { seed })` physics.js:2321; `const rng = { state: seed >>> 0 }` :2324; `const random = rngStepper(rng)` :2325; stored `world.rng`, `world.random` (:2457). `seededRandom(seed)` :121 builds an independent stream from the same seed (used by simcases.js:55 `level.cast(seededRandom(seed))` to draw an army). So a battle draws the cast from one stream and the world from a second stream that starts at the same state.
- Generator: mulberry32 over a plain-data state (physics.js:127-138): `state = (state + 0x6d2b79f5) >>> 0; t = imul(t ^ (t>>>15), t|1); t ^= t + imul(t ^ (t>>>7), t|61); return ((t ^ (t>>>14))>>>0)/4294967296`. State is a field of the world (snapshot-friendly).
- Passing: `createFighter(inputs, {..., random})` :158; `armFighter(..., {random})` :310; everything else reads `world.random` (ai.js 64 call sites, physics.js 30, cast.js 26, ranged.js 17, riding/mounted/grappling 7 each). Draw ORDER matters (same stream shared by AI, impacts, debris, style mix); a port must draw in identical order to match bit-for-bit, but the oracle only needs distributional equality.
- `Math.random` in the oracle-needed set: ONLY as default parameters, never reached when seeded: physics.js:179, :292, :310 (createFighter/armFighter when `random` omitted), physics/afflictions.js:201 (`world.random ?? Math.random`), outfits.js:3649, :3660, cast.js default params (about 62 builders e.g. :103, :152, :201 ... :1139), unitedit.js:143 (outside C). All call sites in the oracle path pass the seeded stream. tools/determinism.js case C verifies this (counts Math.random/performance.now/Date.now by call site).
- `Date.now`/`new Date` in set C: only tools/oracle.js:343,354,380 (harness timing/metadata). `performance.now`: none in set C (only in presentation modules listed in section 1).
- Module-level mutable state that affects results (tools/determinism.js cases A2/I/P document it): `TABLE_DUEL.enabled` (tableduel.js, set by oracle.js:132,:179); `physics/polegrip.js` poleGripSpec cache (:30 WeakMap, "a staff's grip depends on who held a staff first": oracle forks one process per fight to avoid it); ai.js `let fieldSeen/fieldCorners/headcount/fieldMap` :906,:908,:932,:975; physics.js `stepStamp` :5070, `stepEvery/posed` :5250-5251, `watchX/Z/Far` :6021-6023, `seenExchanges` Set :6018, `crowdHipX/Z/Beyond` :8010-8012; crowdgrid.js `liveCrowdGrid` :26; walkfield.js heap buffers :194-221; pose.js `lastYaw/lastCos/lastSin` :131-133 (trig cache); tableduel.js `strengths` :92 lazy table; blunt.js `referenceMan` :110. A port should hold these per World or reset per fight.
- Fixed timestep 1/60 s; `advance` :5419 uses `Math.min(stepSeconds, left)` with `left > 1e-9` (float accumulation of seconds; oracle passes whole seconds). Substeps 8 -> h = dt/8. LOD/detail tiers (`WORLD.tiers`, `chooseDetail`, TABLE_DUEL poses) change which men are physically stepped each substep (physics.js:5124-5180); modelled costs only, no clock (`detailload.js` cost model, outside C).

## 5. Numerics

- State is float64: fighter particles `x/v/prev` are `Float64Array(count*3)` (physics.js:164); scratch `Float64Array` at weapons.js:2028-2032, physics.js:6696 (`accelerations`), :8201 (`segmentPair`), :6275/:6282 grid, :8010-8032 crowd, rising.js:49 (`restAt`), groundplan.js:187-196/:278, crowdgrid.js:21-37, walkfield.js:194-196. C# `double` matches; do NOT use `float`.
- Float32 present in set C (check whether any feeds back into the sim): `physics.js:5201` `proxyFrom = new Float32Array(...)` (render proxy copy: drawing only) and `:5976` `poseVelocity = Float32Array.from(fighter.v)` (a SIM input: read back by holdPoseVelocity :5182/:5991, so those velocities are float32-rounded); `physics/groundplan.js:97` `floor = new Float32Array(nx*nz)` (ground-plan floor heights: SIM input; stores float32-rounded heights, so C# must round-trip through `float` here to match). No `Math.fround` anywhere in set C. Uint8Array/Int32Array flags: ai.js:936, weapons.js:2028, physics.js:5250-5267, groundplan.js:98,:191-196, crowdgrid.js:34-63.
- Integer/bit ops in sim: mulberry32 (physics.js:122-136, wear.js:17-20 FNV/mix, armythemes.js:335-336 FNV-1a `>>> 0`, `(hash >>> 3) % n` :388 picks a colour), env/noise.js:11-21 (`| 0`, imul), armythemes.js:288 rgb unpack. `Math.imul` and `>>> 0` have exact C# `unchecked` uint equivalents. Few other bit tricks; counts of `|0 >>> << >>` in core are tiny (physics.js 6 lines).
- Transcendentals in hot paths (results are NOT guaranteed identical between V8 and .NET/Unity; expect last-ulp differences): `Math.sin/cos` 53 sites in physics.js (e.g. :2046, :3424 wobble, :3919 crawl swing, :4540, :7009 joint limit, :10499), 32 in physics/mounted.js, 17 pose.js, 16 diveroll.js, 14 ai.js, 13 ranged.js; `Math.atan2/acos/asin` physics.js 17 sites, mounted.js 19, joints.js 7, riding.js 7; `Math.exp/log` ai.js 16, physics.js 14 (:1284 `1 - Math.exp(-(dt)/lag)` low-pass), mounted.js 9, gait.js 4, tableduel.js 3 (strength fit, `Math.log/exp` over RATINGS); `**` / Math.pow: physics.js 466 `**` (mostly `** 2`), ai.js 227, ai.js:2986 `(m/75) ** 0.25`; `Math.sqrt` 103 sites in physics.js (exactly rounded in IEEE, safe) but `Math.hypot` is also heavy (physics.js 67, ai.js 76): V8 hypot is NOT the same as .NET `Math.Sqrt(x*x+y*y)` (so use Math.Sqrt of the sum and accept ulp drift); `Math.tanh` physics.js 1 site. XPBD with 8 substeps/step and chaotic contact means last-ulp differences amplify within ~1 s: hence the oracle is distributional, not hash-based (docs/oracle.md line 3).
- NaN/Infinity: data uses `Infinity` for "no limit" (12 values in data/*.json: weapons 7, moves 4, WORLD 1) and `-Infinity` sentinels in groundplan.js:106 and :417 (`land === -Infinity`) and physics.js:6023 (`watchFar = Infinity`); port as double.PositiveInfinity, not sentinels.
- Rounding/formatting that is observable: `Math.round` (physics.js 7 `Math.round/sign` hits; tableduel.js:86 `Math.round(inFull*share*share)`; simcases.js:60 perRow round, oracle.js:183 `Math.round(seconds*60)`): JS rounds half toward +Infinity, C# `Math.Round` defaults to banker's rounding -> use `Math.Floor(x+0.5)`. `toFixed` in effect strings (physics.js:9690, :10738, :11463, :11484, :11529...): the oracle reads wounds by regexp over these English strings (see section 6), so the effect TEXT is part of the contract.
- JS semantics to watch: array/`Object.keys` insertion-order iteration (physics.js 20 sites, ai.js 20, scenarios.js 23, command.js 10; e.g. physics.js:795 `STYLE_KEYS_ALL = Object.keys(STYLES)`, :2731 `Object.entries(standards)`) - use ordered dictionaries; `Array.prototype.sort` is stable in JS (command.js 6 sorts, physics.js 3, ladders.js 3, scenarios/roster/riding/formation/doctrine 2 each) while .NET `List.Sort`/`Array.Sort` is unstable -> use stable sort (OrderBy) or tie-break by index; `Map`/`Set` insertion-order iteration (physics.js 33 uses, ai.js 11); `structuredClone` of inputs (simcases.js:21,:53); `Math.max(...)` on spreads; `?.`/`??` and undefined-vs-null (physics objects are open-shape: `fighter.x ??= ...`, `Object.keys(fighter)` + `delete` at physics.js:2249 resets a fighter in place); `==` on numbers none checked.

## 6. The oracle

- Files: `tools/oracle.js` (403: corpus, jobs, reading, metrics, tolerance, runner), `tools/oraclecheck.js` (114: comparator, imports `spreadOf/TOLERANCE` from oracle.js), `tools/simcases.js` (88: `duel`, `kitDuel`, `team`, `scaledBattle`, `custom`), `docs/oracle.md` (210), `test/oracle.test.js` (3 tests: comparator only, no fights), `tools/determinism.js` (cases duel, 2v2, battle60, custom500, staff), `oracle/baseline.json` (341 KB).
- Corpus (oracle.js:34-65; docs/oracle.md "The corpus"): (1) matrix 6 weapons (longsword, katana, warhammer, spear, zweihander, staff) x 4 armours (commoner, footman, samurai, knight), both men the roster body `plate` with `style`+`outfit.kind` overridden, foe = longsword, 60 s, row man red on odd seeds; (2) 7 roster pairs (doppelsoeldner/plate, /halberdier, /footSpear, plate/plate, tosei/plate, hammer/plate, shaolin/plate), 90 s; (3) staff smash: shaolin vs plate at 1.5 and 2.1 m, standing/parrying, settle 0.3 s, `throwPunch(world, monk, 'staffSmash', 'head')`, read 1.4 s; (4) battles sarhu600 + wokou400 (TABLE_DUEL on) and sarhu60 (full physics), 30 s, read at 10/20/30 s.
- Run input: a job `{type: matrix|pair|staff|battle, weapon, armour | a,b | parrying,gap | key, seed}`. Needs: roster `WARRIORS` entry inputs (roster.js), `kitted()` override of style/outfit, `createWorld(entries, {seed, arena, formation, rules, place, climate})`, `battleOf(key).cast(seededRandom(seed))` for battles (scenarios.js `sarhu`, `wokou`), arena scaled by `sqrt(men/60)`, `world.perceiver` = last red man, `TABLE_DUEL.enabled`. Loop: duels `advance(world, 1, thinkAll)` per whole second until `boutWinner(world)` or limit (oracle.js:133-135); battles `thinkAll(world,1/60); step(world,1/60)` x 1800, curve every 600 steps (oracle.js:183-190).
- API a port must expose: `createWorld`, `thinkAll(world, dt, only?)`, `step`, `advance`, `boutWinner`, `placeFighter`, `throwPunch(world, fighter, type, zone)`, `world.events[]` with kinds `landed{attacker,defender,target,punch,effects[],speed}`, `disarmed`, `deflect`, `halfSword`, `severed`, `weaponBroke`, `killed`, `knockout`, `bledOut`, `clash{energy}`; `fighter.state` in up/down/out/crawling/dead; `fighter.corner`.
- Output schema `hacs-oracle/1` (docs/oracle.md): `{schema, producer{engine,commit,srcTree,node,date,seeds,seedBase,battleSeeds,quick,jobs,wallSeconds}, tolerance{z:3,floor:0.1,floorAbs{rate:0.05,mean:0.25}}, corpus{...}, metrics{key:{kind:'rate'|'mean',value,n,sd,unit,describes,tolerance}}, fights[{job,out}]}`. Candidate needs only `schema`, `producer`, `metrics` (kind,value,n; sd for means). Keys `duel/<weapon>/<armour|any>/...`, `duel/any/<armour>/...`, `pair/<a>/<b>/...`, `staff/smash/<standing|parrying>/<1.5|2.1>m/...`, `battle/<key>/down/<red|blue>/<10|20|30>s`. Baseline: 899 metrics from 273 fights (192 matrix, 56 pair, 16 staff, 9 battle), seeds 1..8 (battles 3), commit d6a3ad61, node v22.2.0.
- Out record per bout: `{result win|loss|draw, seconds, end killed|knockout|bledOut|other|none, landed, landedOn, wounds{glance,cut,stab,gap,fracture,concussion}, disarmedMe/Foe, deflectsBy, halfSwordMe/Foe, severed, weaponBroke}` (readBout oracle.js:77-101). Wound kinds = regexes over English effect text (oracle.js:67-74): the port must map its outcomes onto these kinds.
- Verdict (oraclecheck): per metric |cand - base| <= max(3 x SE, floorAbs); allowed failures 1% (min 1); group mean z^2 <= 3.5 (rows, columns, pairs, battles, staff set piece). Sensitivity: detects gross errors only (PUNCTURE x0.3 fails; hammer mass x2 and PUNCTURE x0.7 pass at 8 seeds). 32 seeds halves tolerance.
- Runtime: docs say "about 5 minutes on 8 workers" (quick: 3 seeds/2 battle seeds/20 s); the committed baseline's own producer.wallSeconds = 1508 s (about 25 min, 8 workers), so the doc figure is stale. 32-seed run quoted at "about 20 minutes" in docs. Each fight is a fresh forked process (~0.2 s load). A 500-man step is about 30 ms (determinism.js header), i.e. sarhu600 for 1800 steps is minutes per seed in JS: the heaviest jobs (cost 200) dominate; C# must be at least as fast to be usable.
- Port harness needed: a C# runner emitting the same JSON (`engine: 'hacs-cs'`) and `node tools/oraclecheck.js candidate.json`. oraclecheck/oracle.js import the whole JS sim (via `spreadOf`) so the checker runs only where Node + repo are present.

## 7. Baked data (`src/*-data.js`)

All are single-line `export const` blobs (base64 typed arrays / WebP). All are presentation (meshes, textures, faces): NOT in set C. Only basebody-data.js and headrings-data.js appear even in the full static closure A (via loftbody/basebody). Sizes in bytes:

| file | bytes | holds | generated by |
|---|---|---|---|
| detailmaps-data.js | 15,314,154 | armour/ground PBR tiles (WebP base64) | tools/blender/pack.py (tiles from tools/blender/*.py) |
| helmmaps-data.js | 1,241,707 | helmet texture sheets | tools/blender/packhelm.py (helmforms.py, helmsheets.py, helmbake.py) |
| clothmaps-data.js | 1,216,347 | textile/organic tile atlas | tools/blender/packcloth.py (cloth.py, clothtiles.py) |
| faceheads-data.js | 863,905 | per-reference-face residuals (Int16 base64) | tools/blender/head/residuals.py |
| basebody-data.js | 795,450 | each sex's body mesh sans head/hands/feet, starved deltas (Int16/Uint16/Uint8 base64) | tools/basebody-pack.js from tools/blender/basebody.py, emaciated.py |
| headgrid-data.js | 509,411 | head lattices (16-bit ints) | tools/headbases.mjs |
| knighthelms-data.js | 196,148 | knight helmet sheets | tools/blender/packknight.py |
| horsebase-data.js | 54,025 | horse mesh, joints | tools/blender/horsebase.py |
| portraits-data.js | 22,176 | portrait sheet index | tools/portraits.mjs |
| headrings-data.js | 15,948 | jaw/neck rings per sex | tools/headrings.mjs |
| facebases-data.js | 3,066 | base-head ids and shares per reference set | tools/facefits.mjs |
| emblems-data.js | 679 | emblem atlas index | tools/emblems.py |

Total 20.2 MB, none needed by the simulation (the sim uses only tables). Sim-relevant "baked" data: `src/ratings.js` (generated by `tools/ratings.js`, 12,467 lines, ~25k bouts, feeds tableduel.js:12 and roster.js:8) and the `data/*.json` exports (`tools/exportdata.js`, `--check` verifies currency): weapons, armourkinds, outfits (270 KB), moves (292 KB), body (59 KB), physics-config, ai, horses, maiming, riding, command, formation, tableduel, detailload, control, pose, cast, roster, ratings, scenarios, custombattle, props-arenasize, simworker, drawnrecord, manifest. 25 JSON files + manifest in data/ (about 1.3 MB).

## 8. Top porting risks (with file:line)

1. **Cyclic 31-module blob around physics.js** (11,938 lines, 178 exports; 30 satellites import it back, plus body<->outfits<->weapons<->pose<->joints<->loadout cycle). No leaf decomposition; needs one assembly with partial/static classes, or a prior JS refactor. physics.js:5073 `step`, :6698 `integrate`, :6831 `solveConstraints`.
2. **Open-shape dynamic state**: fighters/world are plain objects extended ad hoc (`fighter.proxyFrom ??=` physics.js:5201, `Object.keys(fighter)`+`delete` :2249, `world.groundFields[key] =` groundplan.js:278), event objects `{kind,...}` with variant fields, effect strings as data (physics.js:9690, :10738, :11463; oracle regexes oracle.js:67-74). Needs a dictionary-backed or per-field typed model and the effect-text contract fixed first.
3. **Transcendental and float-order divergence** under 8 substeps/step chaotic contact: Math.sin/cos/exp/atan2 across physics.js (:1284, :2046, :3424, :7009, :10499), mounted.js, ai.js:2986 `** 0.25`; Float32 rounding at groundplan.js:97. Only distributional matching is achievable (docs/oracle.md).
4. **Shared mutable module state / per-process caches** that change results: polegrip.js:30, TABLE_DUEL.enabled (oracle.js:132), ai.js:906-975, physics.js:5070,:5250,:6018-6023,:8010, pose.js:131-133. Must become World fields and be reset per fight; the oracle forks per job for exactly this reason (oracle.js:346-348 comments).
5. **JS-specific semantics baked into logic**: stable `Array.sort` (command.js x6, physics.js x3), insertion-ordered Object/Map/Set iteration (physics.js x33 Map/Set, 20 Object.keys/entries), `Math.round` half-up, `Infinity` sentinels in tables, `toFixed` strings read back by regex, `undefined` vs `null` defaults and `??`/`?.` everywhere, destructured option bags with defaults (`createWorld` :2321). RNG draw order is shared and implicit (ai.js 64 draws).
6. (also) **Scale**: 82.7k-line set, ratings.js 12.5k generated lines (load via JSON), scenarios.js `cast` builder functions (25 functions not exportable to JSON, data/SCHEMA.md), battles of 600 men need performance parity (tableduel.js LOD tiers).
7. (also) **Oracle itself is coarse** (8 seeds, +-0.6 on a cell's win rate; docs/oracle.md "What the oracle can tell apart"): a subtly wrong mechanism passes. Add unit-level golden tests per slice from existing test/*.test.js (102 test files import only set-C modules: 591 test calls).

## 9. Layer tables (module-by-module)

Legend: `*` = in an import cycle (SCC-1: body/outfits/weapons/pose/joints/loadout; SCC-2: physics.js blob).

### L0 data/constants  (31 modules, 24546 lines)

| module | lines | in-set imports | top exports | tests (direct importers: file:count) |
|---|---|---|---|---|
| ratings.js | 12467 | - | RATINGS | 4 files: beasts:7, cuman:6, ratings:4, tableduel:6 |
| moves.js | 2774 | - | MOVES, DEFENCES, STYLES, STYLE_KEYS, CUSTOM_STYLE_KEYS, STRATEGIES, movesFor, strikeTargets, POINT_ROOM, pointRoomOf (+5) | 47 files: armoursense:4, arts-everyone:1, banners:9, beasts:7, blunt:8, cast:10 … |
| physics/config.js | 1969 | - | WORLD, SPACING | 26 files: contact:2, crowdpress:6, detailload:5, evade:4, exhaustion:6, exposure:4 … |
| env/config.js | 1731 | - | ENV, ENV_TREES, ENV_WEATHER, ENV_PLACE_PLAIN, PLACE_ENV | 2 files: openground:2, weather:6 |
| i18n/names-kit.js | 691 | - | NAMES_KIT | 0 files |
| armourkinds.js | 678 | - | MAIL, SPLINTED_SHIN, SPLINTED_SLEEVE, ARMOR_KINDS, pieceMaterial | 0 files |
| outfitsets.js | 617 | - | OUTFIT_SETS, OUTFIT_BLURBS, HELM_NAMES, ARM_NAMES | 3 files: cuman:6, outfitsets:9, zweihander:7 |
| i18n/names-battles.js | 349 | - | NAMES_BATTLES | 0 files |
| i18n/ui-fight.js | 303 | - | UI_FIGHT | 0 files |
| peoples.js | 300 | - | PEOPLES, peopleBuilds | 1 files: peoples:2 |
| i18n/names-world.js | 295 | - | NAMES_WORLD | 0 files |
| i18n/ui-menu.js | 269 | - | UI_MENU | 0 files |
| i18n/ui-squad.js | 256 | - | UI_SQUAD | 0 files |
| i18n/ui-builder.js | 206 | - | UI_BUILDER | 1 files: hairstyles:8 |
| i18n/names-level.js | 195 | - | NAMES_LEVEL | 0 files |
| i18n/names-parts.js | 177 | - | NAME_PARTS_EAST, NAME_PARTS, NAME_TITLES | 1 files: i18n-names:3 |
| maiming.js | 169 | - | MAIMING, ARM_CUTS, LEG_CUTS, brokenLevel, bloodMl, openArtery, stepVessels, bleedingNow, bleedingFast, shockOf (+3) | 1 files: maiming:11 |
| i18n/names-people.js | 167 | - | NAMES_PEOPLE | 0 files |
| coverage.js | 157 | armourkinds.js | ARMOUR_COVER, EDGE_TURNS, COVERED_STUFF, coverageKnown, coverageOf, piecesAt, mostStuff, coveredShare | 1 files: coverage:10 |
| robotdogs.js | 126 | - | DOG_JUMP, ROBOT_DOGS, ROBOT_SHELL | 1 files: robodogs:6 |
| aging.js | 110 | - | AGEING, ageing, GREYING, greyShare, greyedHair | 2 files: hairage:4, story-life:9 |
| i18n/words.js | 101 | i18n/ui.js, i18n/names.js, i18n/names-parts.js | getLang, setLangNow, pick, t, tname, tlist, SEP | 1 files: pyongyangnight:9 |
| levelmode/config.js | 98 | - | LEVEL_CONFIG | 4 files: dunnottarcesspool:15, interactreach:4, levelplayer:28, wading:12 |
| i18n/ui-cards.js | 91 | - | UI_CARDS | 0 files |
| i18n/ui-faceui.js | 70 | - | UI_FACEUI | 0 files |
| props/arenasize.js | 68 | physics/config.js | COLOSSEUM, SUBWAY_ARENA, PLACE_ARENAS | 1 files: weather:6 |
| i18n/names-events.js | 40 | - | NAMES_EVENTS | 0 files |
| i18n/ui-level.js | 28 | - | UI_LEVEL | 0 files |
| i18n/ui.js | 16 | i18n/ui-common.js, i18n/ui-menu.js, i18n/ui-fight.js, i18n/ui-builder.js, i18n/ui-level.js, i18n/ui-squad.js, i18n/ui-cards.js, i18n/ui-faceui.js | UI_TABLES, UI | 6 files: armourroster:7, i18n:8, pickgroups:2, testbench:7, unitroster:5, weaponroster:5 |
| i18n/names.js | 14 | i18n/names-people.js, i18n/names-kit.js, i18n/names-world.js, i18n/names-battles.js, i18n/names-events.js, i18n/names-level.js | NAME_TABLES, NAMES_ZH | 1 files: i18n:8 |
| i18n/ui-common.js | 14 | - | UI_COMMON | 0 files |

### L1 math/geometry/fields (+RNG lives in physics.js:121)  (14 modules, 3522 lines)

| module | lines | in-set imports | top exports | tests (direct importers: file:count) |
|---|---|---|---|---|
| physics/terrain.js | 642 | physics/config.js | fieldHeight, createTerrain, floorAt, terrainLand, awayFromEdges, ceilingAt, pushOut, feelers, rayBlocked, sweepReach (+12) | 30 files: audioacoustics:6, audiospace:5, awareness:34, botnav:3, cameraarm:17, cameralevel:2 … |
| pose.js * | 470 | body.js, physics/config.js, joints.js | POSE, armClearance, restArmAngle, elbowClearOfTrunk, vec, yawCos, yawSin, yawRotate, twoBoneIK, tiltToward (+5) | 16 files: armrange:2, crash:16, cutguard:8, gaps:10, horsepeoples:6, lod:13 … |
| physics/groundplan.js | 453 | body.js, physics/config.js, physics/terrain.js | GROUND_PLAN, groundPlanOf, makeGroundPlan, groundOpen, spreadGround, clearOnGround, wayOnFoot, steerOnGround, horseOnSolids | 1 files: groundplan:5 |
| crowdgrid.js | 325 | body.js | CROWD_GRID, withCrowdGrid, crowdNear, crowdEach, crowdAnyAlong, crowdFirst, crowdNearest | 1 files: crowdgrid:5 |
| physics/ballistics.js | 284 | - | BALLISTICS, dragCoefficient, dragRate, projectileSize, flightStep, traceFlight, rangeTable, atRange, holdover, BALL_GUN (+6) | 5 files: arrowpath:3, ballistics:7, beltpistol:9, matchlock:10, optimal:7 |
| physics/press.js | 267 | physics/config.js | pressRecord, recordContact, slopeOf, gripOf, slopeFall, slopeHold, solvePress, setDrive, blockStep, carried (+1) | 1 files: crowdpress:6 |
| joints.js * | 264 | physics/config.js, pose.js | trunkAxes, turnAbout, limbTwist, twistRange, twistExcess, wristAngle, shoulderRangeOf, shoulderBehindLimit, shoulderExcess, swivelIntoRange | 1 files: armrange:2 |
| levelmode/water.js | 241 | levelmode/config.js | WATER, BATTLE_WATER, worksWaters, stageWaters, waterContains, waterAt, STENCH, waterStench, stenchAt, waterDepth (+7) | 6 files: afflictions:9, battlewater:5, dunnottarcesspool:15, dunnottartwist:12, lastgate:14, wading:12 |
| physics/polegrip.js | 155 | pose.js | POLE_GRIP, poleGripSpec, stepPoleGrip, slidingHandAlong, offHandSide, gripDrawing | 0 files |
| env/noise.js | 111 | - | envRandom, envValueNoise, envFbm, ENV_NOISE_SIZE, ENV_NOISE_CELLS, envNoiseValues, envNoiseAt | 0 files |
| env/lie.js | 102 | env/config.js, env/noise.js, physics/terrain.js | ENV_LIE, envLieRoll, envLieHeight, envLieField, envLieFieldAt, envLieOf | 1 files: openground:2 |
| physics/overdraft.js | 88 | physics/config.js | overdraws, overdraftDepth, fatigueScale, drawStamina, takeWind, recoveryShare, overdraftScreen, fadeOf, staminaBar | 2 files: exhaustion:6, overdraft:22 |
| physics/hilt.js | 82 | pose.js | HILT, guardPartReach, guardBars, guardCatch, guardShelters, gatheredPast | 2 files: guards:8, zweihander:7 |
| physics/effort.js | 38 | weapons.js, physics/config.js | weaponInertia, strokeHeft, swingEffort, bowShotCost | 1 files: zweihander:7 |

### L2 body/muscles/life  (9 modules, 2973 lines)

| module | lines | in-set imports | top exports | tests (direct importers: file:count) |
|---|---|---|---|---|
| body.js * | 1380 | aging.js, physiology.js, outfits.js, peoples.js | PARTICLES, P, SEGMENTS, REACH_REFERENCE, ARM_LENGTHS, FRAMES, BODY, boneStrength, DEFAULT_INPUTS, PRESETS (+3) | 221 files: afflictions:9, agincourtcamera:2, aging:5, allies:9, ammo:4, armourroster:7 … |
| physiology.js | 370 | aging.js | PHYSIOLOGY, exerciseHours, baselineLean, restingMetabolism, metabolicAge, dailyExpenditure, settleComposition, caloriesForWeight, caloriesForBodyFat, calorieRange (+7) | 10 files: basebody:8, blunt:8, cutguard:8, gun:10, lastgate:14, physiology:4 … |
| horses.js | 287 | outfits.js, robotdogs.js | HORSES, HORSE_LOAD, BARDING, bardingAt, breedOf, breedKeyOf, canRide, kitRides, mountOf, boltedOn (+4) | 13 files: beasts:7, breeds:2, custombattle:15, horsebard:5, horsemesh:7, horsepeoples:6 … |
| loadout.js * | 277 | moves.js, weapons.js | CARRY, carriedAs, drawnStyle, KIT_ARMS, KIT_FIRST, KIT_RIDE, ridingInputs, firstOptions, firstWeapon, secondOptions (+4) | 3 files: loadout:5, weaponroster:5, zweihander:7 |
| physics/blunt.js | 216 | body.js, physiology.js | BLUNT, bluntFlesh, fleshStretch, bluntPart, guardMeets, faceThrough, guardGives, bendShare | 2 files: blunt:8, cutguard:8 |
| handling.js | 131 | body.js | HANDLING, handling, drawShares, crossbowSpan | 3 files: aging:5, bowcast:7, kilij:6 |
| physics/jump.js | 130 | body.js, physics/config.js | jumpBody, jumpBodyOf, wadeFactor, jumpOf, jumpLanding, jumpBlocked | 3 files: evade:4, jump:16, stepover:6 |
| stancefit.js | 98 | body.js | STANCE_FIT, stanceAbility, freshShare, armHold, fitStance, kickCeiling | 1 files: stancefit:3 |
| life.js | 84 | moves.js, physics/config.js, physics/overdraft.js, stancefit.js | LIFE, lifePhases, idleMotion | 0 files |

### L3 weapons/armour/gear  (19 modules, 13435 lines)

| module | lines | in-set imports | top exports | tests (direct importers: file:count) |
|---|---|---|---|---|
| outfits.js * | 4664 | outfitsets.js, weapons.js, loadout.js, armourkinds.js, coverage.js | DAMAGE_TYPES, MOVEMENT, ARMOUR_METALS, HAND_COVERS, FOOT_COVERS, footCoverOf, CLOTH_COLORS, STEEL_FINISHES, ARMOUR_DECOR, finishOptions (+54) | 63 files: armourroster:7, armslot:7, armycost:9, armythemes:7, audiosamples:35, banners:9 … |
| weapons.js * | 3126 | pose.js, physics/ballistics.js, physics/config.js | CROSSBOW, PILUM, DART, NU, ADAMS, WHIP, MATCHLOCK, FLINTLOCK, SNIDER, NIAOCHONG (+63) | 59 files: aging:5, ammo:4, artillery:8, arts-everyone:1, audiosamples:35, ballistics:7 … |
| physics/ranged.js * | 1366 | audio/log.js, audio/surface.js, body.js, moves.js, outfits.js, physics.js, physiology.js, pose.js, weapons.js, physics/config.js, physics/gaps.js, horses.js, physics/mounted.js, physics/flame.js, physics/cover.js, physics/suppression.js, physics/ballistics.js | aimTargets, SUPPORT_GRIP, overGround, leadFor, SADDLE_SPREAD, raisedAim, LONG_GUN, CYLINDER_LOAD, reloadKind, MAGAZINE_CHANGE (+32) | 14 files: ammo:4, arrowpath:3, ballistics:7, bowcast:7, fieldworks:14, horsepeoples:6 … |
| physics/flame.js * | 689 | audio/log.js, audio/surface.js, body.js, coverage.js, outfits.js, physics.js, pose.js, physics/config.js, physics/mounted.js, physics/terrain.js | FLAME, withTanks, aimJet, flamePulse, stepFlame, struckPart, struckHorse, patchReach, torchFlameHeight, litTorch (+5) | 3 files: firesuit:7, flame:10, torch:7 |
| physics/artillery.js * | 546 | body.js, physics.js, audio/log.js, outfits.js, pose.js, weapons.js, physics/ranged.js, physics/mounted.js, physics/cover.js, physics/config.js, physics/fieldworks.js, physics/ballistics.js | ARTILLERY, tissueLoss, createArtillery, postOf, atGun, serveGun, stepArtillery, firePiece, ballInHorse | 3 files: artillery:8, fieldworks:14, story-battles-korea:6 |
| physics/throwable.js * | 382 | audio/log.js, body.js, pose.js, weapons.js, physics/config.js, physics/terrain.js, physics/ranged.js, physics.js | carriedThrowable, throwableOf, throwBlocked, throwMark, startThrow, stepThrow, lobVelocity, flyThrown, throwChoice, throwPose | 1 files: throwable:6 |
| physics/armourwear.js | 315 | body.js, pose.js | ARMOUR_WEAR, armourConstructionOf, armourSpotAt, armourWearOf, armourStageAt, armourWornAt, wearWork, wearFrom, wearArmour | 1 files: armourwear:8 |
| physics/suppression.js * | 312 | audio/log.js, body.js, physics.js | VOLLEY_SHOCK, NEAR_MISS, passWeight, passFalloff, missOf, nearMissable, steadyUnderFire, suppressionLevel, volleyShockLevel, volleyShockFelt (+10) | 1 files: suppression:13 |
| physics/whip.js * | 257 | audio/log.js, body.js, pose.js, weapons.js, physics/config.js, physics.js | stepWhips, whipDrive, startPain, painShare | 0 files |
| physics/wear.js | 255 | physics/config.js, weapons.js | shaftFlex, wearOf, keenness, bluntEdge, armourHardness, partHardness, dullEdge, strainBlade, driveShaft, driveBlade (+6) | 3 files: kilij:6, staffflex:2, wear:12 |
| physics/lodge.js * | 238 | body.js, pose.js, weapons.js, physics.js | LODGE, executionLodges, lodgeDepth, lodgeHold, lodgeBlade, carryStuck, skullLeft | 2 files: cutguard:8, lodge:8 |
| physics/brush.js * | 221 | body.js, pose.js, physics.js | BRUSH, brushTouch, sweepShare, tangled, caughtBlade, holdBrushes, heldOffAt, brushKeepsOff, pinnedByBrush, brushScreens | 2 files: mingeliteinfantry:4, qijiguang:11 |
| physics/gaps.js | 219 | body.js, pose.js, weapons.js | rigidAt, gapsOf, gapTrunkFrame, gapZoneAt, gapChance, gapUnder, markGap, expectedGap, armRaised, gapExposure (+1) | 6 files: armslot:7, coverage:10, exposure:4, gaps:10, halfsword-guards:4, underarmour:2 |
| physics/cover.js * | 174 | body.js, physics.js, weapons.js, physics/fieldworks.js | COVER, missileOf, screenOnPath, screensClear, exposureOf | 1 files: artillery:8 |
| physics/beltpistol.js * | 166 | body.js, pose.js, weapons.js, outfits.js, physics/ranged.js, physics.js | carriedPistol, heavyArmour, pistolHand, pistolChoice, startPistol, pistolShot, stepPistol, pistolPose | 1 files: beltpistol:9 |
| physics/setpoint.js | 165 | moves.js, pose.js, physics/config.js | canSetForHorse, askBrace, braceShare, braceWanted, braceLines, stepBrace, braceForbids, braceTurn, SET_POINT_MOVE, bracePose | 2 files: optimal:7, setpoint:3 |
| physics/arts.js | 156 | body.js, weapons.js | ART_MECHANICS, turnsWithBlow, turningMass, rangeOff, rangeDrive, coiledTwist, artTurn, retreatDrive, strikeSpan, hiltKnob (+4) | 0 files |
| physics/deflect.js | 99 | weapons.js, physics/config.js, physics/effort.js | deflectsWith, guarding, noteGuard, deflectWindow, deflecting, guardHold, bigDeflect, breakOpen | 2 files: deflect:9, execute:8 |
| physics/net.js * | 85 | body.js, moves.js, pose.js, weapons.js, physics/config.js, physics.js | castNet, flyNets | 1 files: weapons:27 |

### L4 physics world + combat rules  (21 modules, 22896 lines)

| module | lines | in-set imports | top exports | tests (direct importers: file:count) |
|---|---|---|---|---|
| physics.js * | 11938 | loadout.js, body.js, life.js, stancefit.js, moves.js, outfits.js, coverage.js, weapons.js, pose.js, physics/config.js, physics/gaps.js, physics/armourwear.js, joints.js, physics/ranged.js, physics/grappling.js, physics/net.js, physics/throwable.js, physics/beltpistol.js, physics/artillery.js, physics/ladders.js, physics/brush.js, physics/lodge.js, physics/polegrip.js, physics/setpoint.js, physics/arts.js, physics/footing.js, physics/stepover.js, physics/wear.js, physics/press.js, physics/rising.js, physics/diveroll.js, physics/gait.js, physics/quadruped.js, physics/display.js, physics/terrain.js, physics/overdraft.js, physics/heat.js, physics/afflictions.js, physics/effort.js, physics/deflect.js, physics/hilt.js, physics/jump.js, physics/blunt.js, formation.js, command.js, handling.js, maiming.js, physics/whip.js, physics/suppression.js, horses.js, sidegeneral.js, physics/flame.js, env/lie.js, crowdgrid.js, tableduel.js, physics/groundplan.js, physics/fieldworks.js, physics/mounted.js, audio/log.js | PUNCHES, TRUNK_PARTICLES, BLOCKING, seededRandom, rngStepper, createFighter, ownStyle, heldBlades, bladeFor, strokeOf (+171) | 212 files: afflictions:9, agincourtcamera:2, aging:5, alliedsides:6, allies:9, ammo:4 … |
| physics/mounted.js * | 2303 | audio/log.js, audio/surface.js, body.js, horses.js, robotdogs.js, pose.js, weapons.js, physics/wear.js, physics.js, physics/config.js, physics/setpoint.js, crowdgrid.js, physics/footing.js, physics/stepover.js, physics/fieldworks.js, physics/groundplan.js | HORSE_SHAPE, gaitAt, mountFootprint, createHorse, placeMounted, pacesOf, turnRadius, yawAccelOf, turnAhead, horsePoint (+46) | 18 files: battlegeneral:24, beasts:7, doctrine:13, fieldworks:14, flankride:1, footing:6 … |
| riding.js | 1192 | body.js, moves.js, physics.js, physics/mounted.js, physics/ranged.js, robotdogs.js, pose.js | RIDING, ringHeading, reinFrom, contactTime, steerBlow, blowReach, saddleBlowAt, closeIn, ride, chargePace (+3) | 5 files: flankride:1, horsepeoples:6, horsewind:4, ridelock:11, ridereach:16 |
| physics/fieldworks.js * | 1160 | body.js, levelmode/water.js, horses.js, physics/config.js, physics/terrain.js, physics/groundplan.js, weapons.js, physics.js, physics/overdraft.js | FIELDWORKS, worksOf, wallsOf, worksStateOf, stakeStanding, reliefAt, faceBetween, faceOutside, softAt, standingWater (+18) | 12 files: artillery:8, battlewater:5, climbing:9, exhaustion:6, fieldworks:14, lastgate:14 … |
| physics/ladders.js * | 888 | body.js, physics.js, pose.js, physics/config.js, physics/fieldworks.js | LADDERS, ladderPushSeconds, ladderStance, createLadders, standLadder, ladderPlace, ladderLimbs, ladderPose, boardLadder, ladderWish (+7) | 2 files: artillery:8, climbing:9 |
| finisher.js | 823 | body.js, crowdgrid.js, pose.js, moves.js, weapons.js, physics/gaps.js, physics.js | FINISHER, regionPoint, firstMet, planFinisher, leastProtected, finisherBlade, canFinish, helplessOnFloor, executable, executionOffered (+7) | 8 files: allies:9, crawlmode:12, deflect:9, execute:8, exhaustion:6, finisher:12 … |
| physics/diveroll.js * | 706 | body.js, physics.js, pose.js, joints.js, physics/jump.js, physics/overdraft.js, physics/rising.js, physics/config.js | tuckFold, diveRollBody, diveRollModel, stepDiveRollModel, diveRollOutlook, wantsDiveRoll, startDiveRoll, diveRollTarget, updateDiveRoll | 1 files: diveroll:4 |
| physics/rising.js * | 556 | body.js, physics.js, pose.js, joints.js, physics/config.js | restedToRise, riseForces, riseMargins, stagePace, beginRise, riseTarget, updateRise, liftMargin, standWobble, supportLimit | 2 files: motion:13, riseandrun:6 |
| physics/gait.js * | 486 | body.js, physics.js, pose.js, physics/config.js | gaitBody, gaitOf, footworkQuickness, runLegs, runSpeed, jogSpeed, hipHeightOf, walkRunSpeed, gaitKind, preferredWalk (+17) | 6 files: gaitwalk:4, riseandrun:6, runcorner:9, runmode:10, runstance:7, wading:12 |
| physics/grappling.js * | 456 | audio/log.js, body.js, moves.js, physics.js, physics/rising.js, pose.js, physics/config.js, weapons.js | grapplingOf, grappleOver, grappleEdge, holdClinch, clinchGrip, biteOf, pinPoints, startPin, pinnedBy, neckLow (+9) | 1 files: quadruped:5 |
| physics/stepover.js * | 390 | body.js, physics/config.js, physics.js, physics/footing.js, physics/press.js | STEPOVER, crossingsAhead, groundAttention, stepReach, leapOver, planCrossing, alongCrossing, clearStep, clearHeight | 1 files: stepover:6 |
| physics/walkfield.js | 362 | body.js, physics.js, physics/fieldworks.js | WALKFIELD, nearestWalk | 1 files: walkfield:3 |
| physics/afflictions.js * | 328 | physics/config.js, body.js, audio/log.js, audio/surface.js | AFFLICT, nauseaOf, staminaCeiling, nauseaRecovery, recoverUnder, stepNausea, heaveOf, chillOf, coldStrength, groundChills (+4) | 2 files: afflictions:9, groundchill:13 |
| physics/quadruped.js * | 321 | body.js, moves.js, physics.js, pose.js, physics/config.js | QUADRUPED, quadBody, goesOnFours, quadWanted, onFours, quadBearing, quadRunSpeed, quadRush, quadPose, handsBase (+1) | 1 files: quadruped:5 |
| audio/log.js * | 298 | body.js, outfits.js, physics.js, physics/config.js, weapons.js, audio/surface.js | SOUND_RING, soundEvent, readSounds, ARMOUR_COVERING, HELM_COVERING, coveringAt, armourOf, shieldCovering, limbStriker, weaponStriker (+11) | 6 files: afflictions:9, audiosamples:35, dunnottarbosses:13, execute:8, fleescream:8, soundlog:8 |
| physics/heat.js * | 176 | physics/config.js, physics/afflictions.js | freshHeat, climateOf, evaporationShare, kitHeat, loadWatts, stepHeat, sweatWatts, heatMark, heatStrain, heatRecovery (+1) | 5 files: afflictions:9, groundchill:13, heat:8, mongolwars:6, story-battles-korea:6 |
| physics/footing.js * | 161 | body.js, pose.js, physics/config.js, physics.js, physics/rising.js | lyingLow, partUnder, holdsUnder, treadOn, footingOn | 1 files: footing:6 |
| audio/surface.js * | 133 | levelmode/water.js, physics/fieldworks.js | STYLE_SURFACE, PLACE_SURFACE, surfaceUnder, surfaceAt | 5 files: battlewater:5, fieldworks:14, lastgate:14, plainscenes:3, soundlog:8 |
| physics/display.js * | 89 | body.js, moves.js, physics.js, pose.js | DISPLAY, startDisplay, stepDisplay, displayMoves, displayPose | 1 files: quadruped:5 |
| parrykeen.js | 70 | weapons.js, physics.js, physics/deflect.js, physics/effort.js, physics/hilt.js | PARRY_KEEN, parryKeen, parryWilling, timedParryAt | 1 files: guards:8 |
| movefit.js | 60 | body.js, physics.js | MOVE_FIT, fitSense, moveFit | 0 files |

### L5 AI + command/doctrine  (10 modules, 9490 lines)

| module | lines | in-set imports | top exports | tests (direct importers: file:count) |
|---|---|---|---|---|
| ai.js | 5704 | movefit.js, finisher.js, crowdgrid.js, tableduel.js, fearmap.js, formation.js, command.js, doctrine.js, finalcharge.js, battlegeneral.js, body.js, moves.js, maiming.js, parrykeen.js, physics.js, pose.js, weapons.js, outfits.js, physics/net.js, physics/diveroll.js, physics/stepover.js, physics/throwable.js, physics/beltpistol.js, physics/brush.js, physics/gaps.js, physics/grappling.js, physics/arts.js, handling.js, riding.js, physics/setpoint.js, physics/fieldworks.js, physics/walkfield.js, physics/artillery.js, physics/ladders.js, physics/cover.js, physics/heat.js, physics/ranged.js, physics/terrain.js, physics/suppression.js, physics/mounted.js, physics/display.js | AI, thinkAll, seeingField, generalOf, successorOf, generalFear, chooseDefence, readingOf, reactionTime, chaseReach (+48) | 115 files: allies:9, ammo:4, armoursense:4, armrange:2, arrowpath:3, attackanyone:8 … |
| command.js * | 1177 | battlegeneral.js, body.js, formation.js, physics.js, physics/fieldworks.js, physics/groundplan.js, finalcharge.js, doctrine.js | COMMAND, ORDER_SHAPES, BLOCK_SHAPES, SHAPE_BLOCK_MEN, COMMAND_GROUPS, COMMAND_ORDERS, MARCH_ORDERS, FIRE_ORDER_KEY, FINAL_CHARGE_KEY, ordersFor (+24) | 11 files: battlegeneral:24, battletutorial:16, command:25, doctrine:13, faceexpr:8, finalcharge:6 … |
| doctrine.js * | 910 | body.js, armycost.js, formation.js | DOCTRINE, podOf, doctrineOfInputs, sideDoctrine, byDoctrine, keepDoctrine, doctrineFocus, doctrineRide, doctrineMove, doctrineHoldsFire (+1) | 1 files: doctrine:13 |
| formation.js * | 611 | body.js, physics/config.js, physics/fieldworks.js, physics/heat.js | DRILL, WINGS, formUp, slotAt, moveFormations, volleyDue, volleyCalled, fallIn, walkToSlot, aheadOfSlot (+3) | 8 files: command:25, fieldworks:14, formation:4, heat:8, pikeshot:6, qijiguang:11 … |
| armycost.js | 291 | body.js, horses.js, moves.js, outfits.js, factions.js, weapons.js | ARMY_COST, ERA_PRICES, eraOf, buyingPower, weaponKind, manCost, kitLevel, KIT_LEVEL_SLACK, noBetterKit, armyCost (+2) | 16 files: alliedsides:6, armourroster:7, armycost:9, battlegeneral:24, beltpistol:9, custombattle:15 … |
| tableduel.js | 283 | body.js, ratings.js, outfits.js, moves.js, crowdgrid.js, physics/config.js | TABLE_DUEL, tableOn, largeBattleOf, fullCircle, fightingStrength, watchPlace, tableEligible, ghostable, ghostNow, ghostStill (+4) | 3 files: detailload:5, tableduel:6, thinkslots:1 |
| battlegeneral.js * | 248 | armycost.js, body.js, handling.js, horses.js, physics.js, physics/mounted.js, doctrine.js | BATTLE_GENERAL, guardCount, guardSlot, isCommander, demote, handOffTarget, guardInputs, armGenerals, armedFor, keepCommanders | 2 files: battlegeneral:24, doctrine:13 |
| fearmap.js | 163 | body.js | FEAR_MAP, keepFearMap, readMap, nearestOnMap | 1 files: fearmap:1 |
| finalcharge.js | 66 | outfits.js | FINAL_CHARGE, sidePeople, finalChargeTradition, finalChargeMade, finalChargeNerve | 1 files: finalcharge:6 |
| sidegeneral.js | 37 | armycost.js | SIDE_GENERAL, defaultGeneralIndex | 2 files: sidegeneral:2, standards:12 |

### L6 scenario/orchestration  (7 modules, 5840 lines)

| module | lines | in-set imports | top exports | tests (direct importers: file:count) |
|---|---|---|---|---|
| scenarios.js | 2834 | armythemes.js, body.js, physiology.js, physics.js, moves.js, props/arenasize.js, cast.js | LEGION, legionSides, WEATHER_MIST, MANDARIN_DUCK, qiJiguangLevel, ARMIES, battleOf, SPREAD, drawnApart, SCENARIOS (+3) | 49 files: agincourtcamera:2, armycost:9, armythemes:7, audioacoustics:6, audiofarfield:3, banners:9 … |
| cast.js | 1155 | body.js, peoples.js, outfits.js, physiology.js, moves.js | CAST, UNIT_VARIATION, unitVariation, UNIT_MEAN, pinNamed, pinNamedSides, variedMan, varyCharacter, drilledSoldier, redress (+67) | 29 files: arrowpath:3, artillery:8, ballistics:7, battlewater:5, beasts:7, beltpistol:9 … |
| roster.js | 469 | body.js, moves.js, outfits.js, ratings.js, weapons.js, physics/flame.js, i18n/words.js, armythemes.js, factions.js | styleName, styleNameShown, lineShown, UNIT_NAMES, WARRIORS, TEST_WARRIORS, testUnitsOn, addTestUnits, ratingOf, PAIRING (+7) | 34 files: armoursense:4, armycost:9, banners:9, beasts:7, cuman:6, custombattle:15 … |
| armythemes.js | 452 | outfits.js, factions.js | ARMY_THEMES, BATTLE_THEMES, ARMY_DEFAULT, FACTION_THEMES, THEME_SHADE, THEME_CONTRAST, shadeOf, hslOf, sameLook, themedMan (+4) | 4 files: alliedsides:6, armythemes:7, factions:9, mongolwars:6 |
| factions.js | 439 | outfits.js | FACTION_REGIONS, REGION_KEYS, REGION_ALIASES, regionKey, POLITIES, POLITY_KEYS, FACTION_ALIASES, polityKey, politiesIn, factionRegionOf (+9) | 6 files: alliedsides:6, banners:9, factions:9, intro:4, optimal:7, unitroster:5 |
| tools/oracle.js | 403 | ai.js, physics.js, tools/simcases.js, tableduel.js | MATRIX, PAIRS, STAFF_SMASH, BATTLES, WOUND_KINDS, runJob, TOLERANCE, spreadOf, toleranceOf | 1 files: oracle:3 |
| tools/simcases.js | 88 | body.js, physics.js, scenarios.js, tableduel.js, roster.js | WARRIOR, duel, kitted, kitDuel, team, scaledBattle, custom | 1 files: simsnapshot:2 |
