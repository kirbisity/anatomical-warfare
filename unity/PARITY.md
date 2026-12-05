# Parity ledger

Source: HACS `37c54d48` (src tree `34df2a87`). Target: Unity 6 (6000.6.12f1), UI Toolkit, pure C# core. Integration branch
`unity-port/pilot-menu` (local only). Interfaces: [SEAMS.md](SEAMS.md) (menu), [CORE-SEAMS.md](CORE-SEAMS.md) (simulation).
Module map: [CORE-MAP.md](CORE-MAP.md).

## Menu slices

| # | Slice | Source | Target | Depends | Level | Risk | Owner | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|
| S1 | Menu core: strings, catalog, wars, data export | src/i18n.js, src/i18n/*.js, names*.js, battlebranches.js, scenarios.js (title, place, cast), lastgate.js; test/levelmode-menu.test.js L69-100 | Menu/Core, Menu/Data, Tools~/export-menu-data.mjs, Menu/Tests | — | 1 | Normal | dev | merged (81d89833, review fixes e2665c55) | dotnet 64/64 then; export byte-identical; fresh review: no blocker |
| S2 | Vector icons: SVG path parser, arcs to cubics, renderer, emblem, corners, diamond rule | src/uiicons.js, boxer.css --device L2028, --corners L2035-2043, .titles::after | Menu/Core/SvgPath, PathGeometry, IconSet; Menu/UI/IconElement, CornerBrackets, DiamondRule | S1 | 1 + 3 | Normal | dev | merged (4c922b4f) | dotnet 71/71; compiles in Unity |
| S3 | Assets: posters, thumbnails, fonts | assets/battles/*.webp, index.html:8 | Menu/Posters, Menu/Fonts, Tools~/convert-posters.ps1, export-posters.mjs | — | 3 | Low | dev | merged (5233ab3c) | 58 PNG, sizes match, byte-identical rerun; 5 OFL families with README |
| — | Unity project skeleton | — | unity/ProjectSettings, Packages, .meta | S1-S3 | — | Low | lead | merged (3c6712c8) | Unity EditMode 75/75; dotnet 75/75 |
| S4+S6 | Home screen, backdrop, router, capture script | src/menu.js L95-178, menubackdrop.js, boxer.css home + backdrop rules | Menu/UI/Home, MenuBackdrop, MenuRouter, Theme.uss, Scenes/Menu.unity, Editor/MenuCapture | S1-S3 | 3 | Normal | dev | merged (69384818) | fresh review BLOCK (home ground must be boxer.css:2625; very-short layout :2514 missing; tests pinned C# against itself) then MERGE after fixes 1571a534; lead gates on merge: dotnet-sim 179/179, menu 114/114, Unity EditMode 293/293; captures 1600x900, 700x900, 1000x400 compared with the source; deviations below (fonts at default weight, no embers, English only, no box-shadow/gradient text/line-height) |
| S5 | Battle Mode screen | src/menu.js L445-506, boxer.css L290, L1301-1311, L2674-2680 | Menu/UI/Levels | S4+S6 | 3 | Normal | dev | merged (14cebc73, follow-ups S5b f42c111a) | fresh review: merge with follow-ups (done in S5b); lead gates on merge: dotnet-sim 223/223, menu 144/144, Unity EditMode 367/367; S5b: dev 224/146/370; war cards and JsNumber tested against source-computed goldens; menu Json reads numbers as JS (JsNumber = copy of the sim's Js.ParseNumber, tied by a shared-vector test); captures 1600x900, 700x900, 1000x400; deviations D12 |

## Core slices (lead-decided 2026-12-05 in the unattended run, revised after the strategist's review; for the user's review)

Evidence per slice: ported unit tests (identical cases) + golden checks of the slice's pure functions against JS outputs,
run under both `dotnet test unity/dotnet-sim` and Unity EditMode; old-vs-new bench. From C7 on, also one-step parity
(CORE-SEAMS.md). Any function reached by neither a ported test, a golden nor the oracle corpus is listed "ported, unverified".

| # | Slice | Source | Target | Depends | Level | Risk | Owner | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|
| C0 | Foundation: Rng (mulberry32, streams as in the source), FNV hashes, Js semantics helpers, OrderedMap, data loader, data export, golden + bench harness, architecture tests | physics.js:121-137, physics/wear.js:15-21, armythemes.js:333-337, data/*.json, tools/exportdata.js | Sim/Core/Foundation, Sim/Data, Tools~/export-sim-data.mjs, Tools~/golden, Tools~/bench, dotnet-sim | — | 1 | Normal | dev | done, review fixes applied | dotnet test dotnet-sim 89/89 (Hacs.Sim as a netstandard2.1 library), dotnet 75/75; Unity EditMode (Mono) 164/164; golden foundation.json rerun byte-identical; export rerun identical, output = tools/exportdata.js's plus 28 -0 spots (data/ itself is behind src in 10 files); bench Node/.NET median of 7 after 3 warm-ups, checksums equal: rng 87.5/15.3 ms, fnv 57/15.0, parse 22.7/64.6, toFixed 43.9/42.1, data (25 files) 21/49.2 |
| C1 | physics/config.js, on World (world.Config), not static | src/physics/config.js | Sim/Core/Physics/Config | C0 | 1 | Normal | dev | merged (110d24a2, follow-ups C1b aa18df67) | dotnet-sim 128/128 on merge; Unity 203/203 (dev); golden config.json real JS by bits; perturbation follows the oracle (regex read from tools/oracle.js, Number() factor via Js.ToNumber); fresh review: merge with follow-ups (done in C1b); bench config.read 7.7x, perturb 27x faster in .NET, load 0.2x |
| C2 | moves.js | src/moves.js | Sim/Core/Moves | C0 | 1 | Normal | dev | merged (edf4d369, follow-ups C2b 08b5561e) | lead gates on merge: dotnet-sim 140/140, menu 75/75, Unity 215/215; golden moves.json (every table by bits, every function incl. private) real JS; gen-moves --check; fresh review: nothing in src mutates styles' shared nested objects, so per-style copies are parity-safe; 47 importer test files deferred (each needs another module); bench moves.targets Node 5.1 / .NET 6.2 ms |
| C3a | Leaf maths with no import into the body cycle: terrain, ballistics, overdraft, press; JsMath.Pow special cases | src/physics/{terrain,ballistics,overdraft,press}.js | Sim/Core/Physics | C0, C1 | 1 | Normal | dev | merged (ac6b7da8) | all 60 functions ported; 41 tests ported (terrain 18, ballistics 4, overdraft 7, crowdpress 4), rest deferred to modules not yet ported; golden leafmaths.json: 16,930 values exact by bits, 8,869 at 1e-9 (sin/cos/atan2/exp/pow/cbrt/atan on the path; most of those bit-equal too); jspow.json: 456 Number::exponentiate cases by bits; lead gates on merge: dotnet-sim 223/223, menu 114/114; fresh review reran goldens byte-identical and 124 slice tests; bench terrain.query 2.5x, ballistics 1.2x, overdraft 1.4x faster in .NET, press 0.7x |
| C4a | Leaf body-free modules: aging, physiology, maiming, coverage, armourkinds | src/{aging,physiology,maiming,armourkinds,coverage}.js | Sim/Core | C0, C1 | 1 | Normal | dev | merged (66ccc21e, follow-ups C4b fbb7fb13) | every export ported except MAIL/SPLINTED_* (drawing only); golden leafbody.json (3,601 table leaves by bits; functions exact except 14 through pow/log/exp at 1e-9, measured mostly bit-equal); 6 tests ported, ~35 deferred (need buildBody, physics, ai); lead gates on merge: dotnet-sim 179/179, menu 75/75, Unity 254/254; fresh review: maiming write order, settle memo key and RNG order checked (RNG-before-throw fixed in C4b); bench ageing 18x, settle 2x, coverage 2.6x faster in .NET, load 0.6x |
| C4c | Leaf tables imported by the cycle: outfitsets.js, peoples.js (+ peopleBuilds) | src/{outfitsets,peoples}.js | Sim/Core/Gear/OutfitSetsTables.g.cs, Sim/Core/Peoples, Engine/Tables.Peoples.cs | C0 | 1 | Normal | dev (Sonnet) | merged e3dd72ef | Sonnet review MERGE-WITH-FOLLOWUPS, no blockers (own Node census: 3 shared in outfitsets, 0 in peoples; golden regenerated byte-equal); gen-outfitsets 4 tables/8 classes/3 shared, gen-peoples 1/2/0; golden peoples-outfitsets.json (1870 table entries, 22 peoples' builds, 13 edge inputs) by bits; dotnet-sim 248 + 1 ignored (stale source test), menu 146. Rest of outfitsets.test.js and peoples.test.js deferred to C6b/cast.js. Follow-up: read-only wrapper for PeopleBuilds output when cast.js is ported |
| C6a | The 6-module cycle, part 1: its tables and `vec`/joint maths (data and leaf functions) | pose.js, joints.js, body.js, outfits.js, weapons.js, loadout.js | Sim/Core/Body | C1, C4a | 1 | High | dev (Opus) | merged c2cb699b | Opus review MERGE-WITH-FOLLOWUPS, no blockers; `dotnet test unity/dotnet-sim` 239/239, menu 146/146; five generators `--check` up to date (weapons 35 tables/51 shared/1 undefined, outfits 17/74/0); golden regenerated equal; reviewer's Node identity census: 0 objects shared across modules, within-module sharing matches TableLinks. Follow-ups: typed JsValue hints for the codec (OutfitSpec.coverAlso, Mail, BladesGapZone), TableMap as §4.2 deviation (D13), code-made BodyInputs key list for spreads (C6b), TwistRange throws (D14) |
| C6b | The 6-module cycle, part 2: functions (weapons+loadout, outfits, buildBody+pose; see ENGINE-DESIGN.md) | same | Sim/Core/Body | C6a | 1 | High | dev (Opus) | planned | |
| E0 | Engine frame: field census, shape-generated declarations, snapshot codec (load/save + probe root {world, engine, memo}), per-module JS phase probes with file-hash asserts, step-order golden | src/simsnapshot.js, physics.js, crowdgrid.js, ai.js, polegrip.js | Sim/Core/Engine, Tools~/stepdump.mjs, Tools~/gen-shape.mjs | C0 | round trip | High | dev (Opus) | merged 4cc1b3f3 | Opus review MERGE-WITH-FOLLOWUPS, recheck after fixes MERGE-WITH-FOLLOWUPS (its fix-now, readonly fields bound, in d9d9193b); lead gates on the merge: dotnet-sim 294/296, menu 146, Unity 440/442, generator outputs content-equal. dotnet test dotnet-sim 294/296 (skipped: the HACS_PROBE_DIR test, run by hand on a full fresh stepdump of 2v2 step 77 and staff steps 1, 23: 387 records round trip byte-identical; and C4c's stale-source test), dotnet 146/146; Unity EditMode (Mono) 440/442 (same skips), 0 error CS. Every public field binds, readonly ones too (C6a's table records save by their own key list and load back equal; test with a gorilla's build), else Bind throws. Known gap: a key loaded undefined, set to a value and back to null with no save between, is still written undefined (a C# null cannot say it was assigned); a strict SnapshotDiff (the default) shows it. Census over the 40 oracle-corpus fights (30812 walks, largest 132238 objects): 234 classes, 2064 fields (one ADDED, compile-only until the census sees it: body.inputs.build, C6a's BodyBuild; E1 adds an animal or robot fight), 27 dictionaries, 8 sided, 527 identity-shared places; 98 undecided + 13 mixed fields as JsValue, 26 seen both null and undefined, 2 classes never seen (GroundPlan, Headcount), all listed in shape.json review; spec types' fields provisional in Specs.Fields.g.cs until C6a; gen-shape rerun byte-identical. Probes: hooks patch 7 files (audio/log.js included) after a sha256 check; inert (duel and 2v2, 300 steps: unhooked, hooked, probed at 75600 boundaries, same worldHash and snapshot). Fixtures (duel steps 2, 300; 12 records + 2 world.json, 3.2 MB) JS->C#->JS byte-identical; every bound field of each class reached, poked, shows at its key only; step-order.json = StepPhase/SubstepPhase; probe-fields.json = the [Lives] attributes |
| E1 | Engine frame, part 2: one type per JS kind (spec types owned by the table generators bound by `[Js]`, OWNED_ELSEWHERE list + subset check in gen-shape, one shared JS-kind→C# rule module, MoveSpec.Hilt and other mixed keys as JsValue, Weapon.Spec/GripBase/GripSpec/Shield.Spec/MemoTables.PoleSpecs retyped to the table types so C6b.1's WeaponInHand becomes E0's Weapon); codec binds spec rows to the Tables instances by reference, TableMap/TableRecord in the binder, typed hints for derived specs; constructed objects record their key list (BodyInputs spreads); SimEvent key order per kind (shot has 2) and nullish-present Optional keys; probe corpus widened to every scenario (carrhae, hattin, nagashino, pyongyang, shiroyama, port, canton fail to load; subway does not build in JS) plus an animal or robot fight so the census sees body.inputs.build; Build.ShaftRadius and Weapon.Handling undefined; `--check` on gen-shape, gen-config, gen-leafbody, gen-ballistics; T[] vs List rule | Tools~, Sim/Core/Engine | E0, C6b.1 | round trip | High | dev (Opus) | planned | |
| C3b/C4b | Modules importing the cycle: effort, hilt, polegrip, handling, stancefit, jump, crowdgrid, horses | src/... | Sim/Core | C6b | 1 | Normal | dev | planned | |
| O1 | Oracle runner in C# + snapshot loader (simsnapshot.js format) + effect-text contract | tools/oracle.js, src/simsnapshot.js | Sim/Oracle, unity/oracle-runner | C6b | 2 | High | dev | planned | |
| C7.1 | createWorld/createFighter (moved here from C6b), constraint list; world-0 parity | physics.js | Sim/Core/Physics | C6b, E0 | 1 + phase | High | dev (Opus) | planned | |
| C7.2 | integrate, solveConstraints, solveJointLimits, collideGround | physics.js | same | C7.1 | step | High | dev | planned | |
| C7.3 | Motors | physics.js + satellites | same | C7.2 | step | High | dev | planned | |
| C7.4 | collideFighters, strikes, wounds | physics.js + satellites | same | C7.3 | step + 2 (staff smash) | High | dev | planned | |
| C7.5 | Satellites the corpus reaches, then the rest (unported ones throw, never no-op) | physics/* | same | C7.4 | step + 2 | High | dev | planned | |
| C8 | AI, command, doctrine, tableduel | ai.js ... | Sim/Core/AI | C7.5 | 2 | High | dev | planned | |
| C9 | Scenarios, roster, cast, custombattle, muster, the sim.js boundary | scenarios.js ... | Sim/Core/Scenarios | C8 | 2 | High | dev | planned | |

## Oracle baseline

`oracle/baseline.json` was made at `d6a3ad61` (src tree `afc32f7e`), not at the frozen `37c54d48` (src tree `34df2a87`):
289 commits touched src between them. The port is judged against new baselines made at the frozen commit, kept apart
from the source's own: `unity/oracle/baseline-37c54d48.json` (8 seeds, the checker's default design) and
`unity/oracle/baseline-37c54d48-s32.json` (32 seeds, battles 8; a tighter gauge). Tolerances are unchanged.

Gauge checks (2026-12-05, Node v22.23.5, 16 workers; `node tools/oraclecheck.js <run> --baseline <file>`):

| Run | vs 8-seed baseline | vs 32-seed baseline |
|---|---|---|
| Independent seeds (noise) | PASS, 4 failed of 898 (8 allowed) | PASS, 1 failed of 899 |
| PUNCTURE ×0.3 (a gross error) | **PASS** (3 failed): the 8-seed gauge cannot see it at the frozen commit | **FAIL**, 30 failed, groups samurai 9.6 and footman 3.8 over 3.5 |
| PUNCTURE ×0.7 | — | PASS (1 failed): below what the oracle resolves |
| Old baseline (d6a3ad61) | FAIL, 14 failed, 2 groups: the 289 source commits moved behaviour | — |

Decision (lead): level 2 for the port is the 32-seed design (32 seeds, battles 8), tolerances unchanged. A ×0.7 change
is invisible to it, so exact phase parity (CORE-SEAMS) carries the fine-grained proof; the oracle catches gross gaps.

## Deviations

| # | Difference | Why | Approved by |
|---|---|---|---|
| D1 | Presentation ported before the core simulation | The user chose the menu as the pilot | user, 2026-12-05 |
| D2 | Developers branch from the pilot branch in their worktree first, because worktrees branch from `main` | The port lives on a branch until the user merges it | lead (process) |
| D3 | CSS media queries become router-set classes (`.narrow`, `.short`, `.very-short`) | UI Toolkit has no media queries | lead |
| D4 | No live language toggle on home, as the source (Settings holds it) | Port, don't improve | — |
| D5 | The overlay-id to poster-group map (menubackdrop.js `SCREEN_POSTERS`) is not exported; each Unity screen passes its own group name | Not needed for the pilot's screens | lead |
| D6 | Module-level mutable state becomes World fields (polegrip.js:30, ai.js:906-975, physics.js state, pose.js:131-133); config tables live on World | Same behaviour as the oracle's fresh process per fight; lets tests and `--perturb` change a table per world | lead, for user review |
| D7 | Memo caches live per world, not per process | The oracle runs one fight per process, so its results are the same; the JS game reuses caches across fights in one page | lead, for user review |
| D8 | Home screen fonts drawn at the variable fonts' default weight (Cormorant 300, IBM Plex Sans 400): the title and plate names look thinner than the source | UI Toolkit exposes no variable-font axes; static weight files would fix it but need a download | **user (level 3)** |
| D9 | Home screen: no embers, no reduced-motion handling, English only (Chinese typography and a CJK sans fallback not ported), no box-shadow / gradient text / line-height (flat gold title with one hard shadow), letter-spacing through `<cspace>` rich text (USS letter-spacing renders ~1/20 strength), `text-wrap: balance` by a split at the middle space, content taller than the window clipped not scrolled, `title` attributes as tooltips | UI Toolkit limits (USS has none of these) or deferred to later slices | lead, for user review (level 3) |
| D10 | Leaf modules reach fighter, world and body state through narrow seam interfaces named after the JS fields (IMoveFighter, IMaimFighter, IPressFighter, IOverdraftFighter, IStatsBody, IPressWorld …); the engine implements them at C7.1, the body at C6 | Keeps one writer per engine type; enforced by an architecture scan (C0d) | lead |
| D11 | ballistics.js's WeakMap caches (curveOf, tables) are fields on each Projectile | Same key identity as the WeakMap (per projectile object); the memo is pure, so hits change cost only | lead |
| D12 | Battle Mode: the war branch screen and keepBranch/openBranch not ported (a war card press logs); Start, Custom Battle and the other home buttons log; square picture tops; no backdrop-filter on the count pill, no line-height, card box-shadow or emblem drop-shadow; the auto-fill grid, 16:9 thumbnails and head-to-body gap computed in C# | Later screens; UI Toolkit has no form for the CSS effects | lead, for user review (level 3) |
| D13 | Table dictionaries are TableMap/TableRecord (read-only, key order kept) in place of §4.2's `OrderedMap<string,T>`; table arrays are `T[]` (tables never change length) | Read-only tables; the E0 codec must know these types | lead |
| D14 | `Joints.TwistRange` throws for a kind other than arm/leg, where JS returns NaN or throws later | No caller passes another kind; a loud failure over a silent NaN | lead, for user review |

## Lead decisions in the unattended run (2026-12-05), for the user's review

| Decision | Basis |
|---|---|
| Core plan, interfaces (CORE-SEAMS, ENGINE-DESIGN) and slice order decided by the lead | User's blanket go-ahead; strategist reviewed both; all on a local branch |
| Level-2 gauge = 32 seeds, tolerances unchanged | Gauge checks above: the 8-seed design cannot see PUNCTURE x0.3 |
| Phase parity (per phase, from JS load-hook probes, no src change) replaces one-step parity; whole-step and N-step runs kept as the C7.4 gate | Engine design + strategist: whole-step parity would port ~11k lines untested |
| Sim/Data encoded from the live source tables by the port's own script (keeps 28 `-0`; byte-equal to the source encoder elsewhere) | `JSON.stringify(-0)` writes 0; data/ is stale (below) |
| Bit-exact maths: a spike only, branch spike/bitexact-math; adoption needs the user (third-party code, licence, pinned Node) | Strategist: a more faithful port, but third-party code is the user's call |
| Spike result (spike/bitexact-math b5da1009, REPORT.md there): **GO, awaiting the user.** A C# port of V8's fdlibm (sin…pow, log2, cbrt, tanh) and its hypot matches Node 22.23.5 bit for bit: 0 of 16 M on .NET 10 and Unity Mono x64 (dev), 0 of 3.2 M on the lead's rerun; System.Math differs on 0.2–38% of everyday calls. Licences: Sun fdlibm notice + V8 BSD-3 (permissive, notices must ship); glibc (LGPL) not needed. Open: IL2CPP on ARM64 may fuse a*b+c (not testable here, no IL2CPP module). Until the user decides, Core keeps System.Math behind the JsMath facade (Hypot already V8's) | Adopting means: third-party code, pinning Node 22.23.5, and later tightening the phase-parity gauge to exact — all the user's |
| Core engine slices by Opus developers, design by Fable, data/assets by Sonnet | User's direction during the run |

## Source findings (not fixed: the source is frozen; for the user)

| Finding | Where |
|---|---|
| Committed `data/*.json` is behind `src/` at the frozen commit in 10-11 files (e.g. spear length 1.75 in data/weapons.json, 2 in the source) | tools/exportdata.js output not regenerated |
| `node tools/exportdata.js --check` crashes on Windows (ESM import of a `c:` path) | tools/exportdata.js:95 |
| `oracle/baseline.json` predates the frozen commit by 289 src commits | oracle/baseline.json header |
| The oracle's "depends on who held a staff first" note is stale: poleGripSpec builds from its key | tools/oracle.js:346-348 vs src/physics/polegrip.js:53-54 |
| test/peoples.test.js:12 fails at the frozen commit (expects ming brigandine exercise 0.68; peoples.js:31 now gives 0.5 + 0.28 = 0.78). Ported with the source's 0.68 and [Ignore]; the golden carries 0.78 | test/peoples.test.js:12, src/peoples.js:31 |

## Source quirks carried over (port, don't improve)

| Where | Quirk |
|---|---|
| peoples.js peopleBuilds | an `of` naming an Object.prototype key gives NaN builds in JS; the port throws (as armourkinds, i18n t()). Unreachable from the tables or callers, and also differing: a mix pair shorter than 2 (IndexOutOfRange vs TypeError), a non-numeric share, a null base figure (NaN vs JS 0); unknown keys in a custom peoples input throw at load |
| i18n.js t() | `t('constructor')` and other Object.prototype names return a function's text in JS; the port returns the key |
| cross-fight state | polegrip.js:30 cache, float32 `poseVelocity` (physics.js:5976), the cast and fight RNG streams sharing one seed: ported as they are |
| physics/press.js recordContact | the contact key `lowId * 65536 + highId` collides once ids reach 65536 |
| physics/terrain.js rayBlocked, sweepReach | loop forever on an infinite or huge segment |
| physics/ballistics.js rangeTable | NaN holes when a shot moves more than 1 m per step (muzzle velocity above 1000 m/s) |
| physics/terrain.js fieldHeight | a fractional cell count reads undefined, so the sum is NaN |
| physiology.js, maiming.js | an unknown sex is `undefined` in table lookups → NaN, except where the source falls back with `?? male` |
| coverage.js | `coverageOf` with `also: {trunk: []}` yields one NaN-bounded piece; `piecesAt`/`mostStuff`/`coveredShare` on a hand or foot holding a material throw (TypeError in JS, InvalidOperationException in C#) |
| armourkinds.js | Object.prototype names ('constructor', 'toString') resolve as armour kinds in JS; the port does not reproduce this (as i18n's t()) |
| maiming.js openArtery | an unknown level draws one random number (when not ruin) and then throws: ported in that order |
| menu breakpoints | the 760–761px gap between the narrow and short rules is kept |
