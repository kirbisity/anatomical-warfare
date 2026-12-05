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
| S4+S6 | Home screen, backdrop, router, capture script | src/menu.js L95-178, menubackdrop.js, boxer.css home + backdrop rules | Menu/UI/Home, MenuBackdrop, MenuRouter, Theme.uss, Scenes/Menu.unity, Editor/MenuCapture | S1-S3 | 3 | Normal | dev | in progress | |
| S5 | Battle Mode screen | src/menu.js L445-506, boxer.css L290, L1301-1311, L2674-2680 | Menu/UI/Levels | S4+S6 | 3 | Normal | dev | planned | |

## Core slices (lead-decided 2026-12-05 in the unattended run, revised after the strategist's review; for the user's review)

Evidence per slice: ported unit tests (identical cases) + golden checks of the slice's pure functions against JS outputs,
run under both `dotnet test unity/dotnet-sim` and Unity EditMode; old-vs-new bench. From C7 on, also one-step parity
(CORE-SEAMS.md). Any function reached by neither a ported test, a golden nor the oracle corpus is listed "ported, unverified".

| # | Slice | Source | Target | Depends | Level | Risk | Owner | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|
| C0 | Foundation: Rng (mulberry32, streams as in the source), FNV hashes, Js semantics helpers, OrderedMap, data loader, data export, golden + bench harness, architecture tests | physics.js:121-137, physics/wear.js:15-21, armythemes.js:333-337, data/*.json, tools/exportdata.js | Sim/Core/Foundation, Sim/Data, Tools~/export-sim-data.mjs, Tools~/golden, Tools~/bench, dotnet-sim | — | 1 | Normal | dev | done, review fixes applied | dotnet test dotnet-sim 89/89 (Hacs.Sim as a netstandard2.1 library), dotnet 75/75; Unity EditMode (Mono) 164/164; golden foundation.json rerun byte-identical; export rerun identical, output = tools/exportdata.js's plus 28 -0 spots (data/ itself is behind src in 10 files); bench Node/.NET median of 7 after 3 warm-ups, checksums equal: rng 87.5/15.3 ms, fnv 57/15.0, parse 22.7/64.6, toFixed 43.9/42.1, data (25 files) 21/49.2 |
| C1 | physics/config.js, on World (world.Config), not static | src/physics/config.js | Sim/Core/Physics/Config | C0 | 1 | Normal | dev | planned | |
| C2 | moves.js | src/moves.js | Sim/Core/Moves | C0 | 1 | Normal | dev | planned | |
| C3a | Leaf maths with no import into the body cycle: terrain, ballistics, overdraft, press | src/physics/... | Sim/Core/Physics | C0, C1 | 1 | Normal | dev | planned | |
| C4a | Leaf body-free modules: aging, physiology, maiming, coverage, armourkinds, rest of L0 | src/... | Sim/Core | C0, C1 | 1 | Normal | dev | planned | |
| C6a | The 6-module cycle, part 1: its tables and `vec`/joint maths (data and leaf functions) | pose.js, joints.js, body.js, outfits.js, weapons.js, loadout.js | Sim/Core/Body | C1, C4a | 1 | High | dev | planned | |
| C6b | The 6-module cycle, part 2: functions, createFighter | same | Sim/Core/Body | C6a | 1 | High | dev | planned | |
| C3b/C4b | Modules importing the cycle: effort, hilt, polegrip, handling, stancefit, jump, crowdgrid, horses | src/... | Sim/Core | C6b | 1 | Normal | dev | planned | |
| O1 | Oracle runner in C# + snapshot loader (simsnapshot.js format) + effect-text contract | tools/oracle.js, src/simsnapshot.js | Sim/Oracle, unity/oracle-runner | C6b | 2 | High | dev | planned | |
| C7.1 | createWorld/createFighter wiring, constraint list | physics.js | Sim/Core/Physics | C6b, O1 | 1 + step | High | dev | planned | |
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

## Source quirks carried over (port, don't improve)

| Where | Quirk |
|---|---|
| i18n.js t() | `t('constructor')` and other Object.prototype names return a function's text in JS; the port returns the key |
| cross-fight state | polegrip.js:30 cache, float32 `poseVelocity` (physics.js:5976), the cast and fight RNG streams sharing one seed: ported as they are |
