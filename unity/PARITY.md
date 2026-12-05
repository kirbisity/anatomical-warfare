# Parity ledger: menu pilot

Source: HACS `37c54d48`. Target: Unity 6, UI Toolkit. Branch `unity-port/pilot-menu`. Interfaces: [SEAMS.md](SEAMS.md).

## Slices

| # | Slice | Source | Target | Depends | Level | Risk | Owner | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|
| S1 | Menu core: strings, catalog, wars, data export | src/i18n.js, src/i18n/ui-menu.js, ui-common.js, ui-cards.js, names*.js, src/battlebranches.js, src/scenarios.js (title, place, cast), src/lastgate.js (title); test/levelmode-menu.test.js L69-100 | Core/, Data/, Tools~/export-menu-data.mjs, Tests/ | â€” | 1 | Normal | dev | merged 81d89833 (+S1b review fixes pending) | dotnet test 60/60; node --test levelmode-menu 4/4; export byte-identical |
| S2 | Vector icons: SVG path parser and renderer, emblem, corners, diamond rule | src/uiicons.js, boxer.css --device L2028, --corners L2035-2043, .titles::after L1827/1981 | Core/SvgPath.cs, UI/IconElement.cs, UI/CornerBrackets.cs, UI/DiamondRule.cs, Tests/ | S1 (icons.json) | 1 + 3 | Normal | dev | merged (UI uncompiled until the editor is installed) | dotnet test 71/71 |
| S3 | Assets: fonts, posters and thumbnails | index.html:8 (Google Fonts), assets/battles/*.webp | Fonts/, Posters/, Tools~/convert-posters.* | â€” | 3 | Low | dev | merged 5233ab3c | 58 PNG, sizes match, byte-identical rerun; fonts OFL with README |
| S4 | Home screen | src/menu.js L95-178, boxer.css home rules (L1827-2226 final values) | UI/Home/ | S1, S2, S3 | 3 | Normal | dev | planned | |
| S5 | Battle Mode screen | src/menu.js L445-506, boxer.css L290, L1301-1311, L2674-2680 | UI/Levels/ | S1, S2, S3 | 3 | Normal | dev | planned | |
| S6 | Backdrop and router | src/menubackdrop.js, boxer.css L2615-2625 | UI/MenuBackdrop.cs, UI/MenuRouter.cs, Scenes/Menu.unity | S1, S3 | 3 | Normal | dev | planned | |

## Deviations

| # | Difference | Why | Approved by |
|---|---|---|---|
| D1 | Presentation ported before the core simulation | The user chose the menu as the pilot | user, 2026-12-05 |
| D2 | Developers merge the pilot branch into their worktree first, because worktrees branch from `main` | The port lives on a branch until the user merges it | lead (process) |
| D3 | CSS media queries become router-set classes (`.narrow`, `.short`, `.very-short`) | UI Toolkit has no media queries | lead, pending strategist |
| D4 | No live language toggle on home, as the source (Settings holds it); the pilot adds none | Port, don't improve | â€” |
| D5 | The source's overlay-id to poster-group map (menubackdrop.js `SCREEN_POSTERS`) is not exported; each Unity screen passes its own group name ("home", "battles") to `MenuBackdrop` | Not needed for the pilot's screens | lead |

## Core slices (lead-decided 2026-12-05, unattended run; for user review)

| # | Slice | Source | Target | Depends | Level | Risk | Owner | Status | Evidence |
|---|---|---|---|---|---|---|---|---|---|
| C0 | Foundation: Rng (mulberry32), FNV hashes, Js semantics helpers, OrderedMap, data loader ($number/$set), sim data export, golden + bench harness, architecture tests | physics.js:121-137, physics/wear.js:17-20, armythemes.js:335, data/*.json, tools/exportdata.js | Sim/Core/Foundation, Sim/Data, Tools~/export-sim-data.mjs, Tools~/golden, Tools~/bench, dotnet-sim | — | 1 | Normal | dev | planned | |
| C1 | physics/config.js | src/physics/config.js (1969) | Sim/Core/Physics/Config.cs | C0 | 1 | Normal | dev | planned | |
| C2 | moves.js | src/moves.js (2774) | Sim/Core/Moves.cs | C0 | 1 | Normal | dev | planned | |
| C3 | terrain, ballistics, overdraft, press, effort, hilt | src/physics/terrain.js etc. | Sim/Core/Physics/ | C0, C1 | 1 | Normal | dev | planned | |
| C4 | aging, physiology, maiming, coverage, handling, horses | src/… | Sim/Core/ | C0, C1 | 1 | Normal | dev | planned | |
| C5 | armourkinds and the rest of L0/L1 | src/armourkinds.js … | Sim/Core/ | C0 | 1 | Normal | dev | planned | |
| C6 | pose/joints maths, body (createFighter) — the 6-module cycle | pose.js, joints.js, body.js, outfits.js, weapons.js, loadout.js | Sim/Core/Body/ | C1-C5 | 1 | High | dev | planned | |
| C7 | The 31-module physics cycle (design pass first) | physics.js + satellites | Sim/Core/Physics/ | C6 | 1?2 | High | dev | planned | |

Module map: [CORE-MAP.md](CORE-MAP.md). Interfaces and rules: [CORE-SEAMS.md](CORE-SEAMS.md).
