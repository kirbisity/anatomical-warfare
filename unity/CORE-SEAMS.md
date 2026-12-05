# Seams: the simulation core

Lead-decided during the unattended run of 2026-12-05, for the user's review. Source frozen at HACS `37c54d48`.
Developers fill in the insides; a public signature changes only through the lead. Module map: the oracle's
headless set, 111 modules, ~82.7k lines, layers L0 data → L6 scenarios (see PARITY.md core rows).

## Assemblies

| Assembly | Folder | References | Rule |
|---|---|---|---|
| `Hacs.Sim` | `Assets/Hacs/Sim/Core/` | nothing (`noEngineReferences: true`) | Pure C#, C# 9. The whole simulation. |
| `Hacs.Sim.Tests` | `Assets/Hacs/Sim/Tests/` | `Hacs.Sim`, NUnit | Ported tests + golden checks, at module boundaries. |

`unity/dotnet-sim/Hacs.Sim.Tests.csproj` (net10.0, `LangVersion` 9, links the two folders by glob) runs the same tests
outside Unity: `dotnet test unity/dotnet-sim`. Namespaces mirror source folders: `src/physics/terrain.js` →
`Hacs.Sim.Physics.Terrain` (one static class or one type per JS module, same file name in PascalCase).

## Rules enforced as code (Foundation slice C0)

| Rule | Why | Check |
|---|---|---|
| `double` for all sim state and maths | JS numbers are float64; sim state is Float64Array | Float only where the source uses Float32Array (groundplan.js:97, physics.js:5976), named `*F32` |
| No mutable static state in `Hacs.Sim` | Module-level state changes results (polegrip.js:30, ai.js:906-975 …); it becomes `World` fields. Config tables that tests or `--perturb` assign into live on World (`world.Config`) | Reflection test: no non-readonly static field, and no static readonly field of a mutable type (array, collection, class with settable members), in any `Hacs.Sim` type |
| One RNG algorithm, streams as in the source, bit-exact | Draw order is behaviour. The source has two streams from one seed: `seededRandom(seed)` for the cast (simcases.js:55) and `world.random` for the fight (physics.js:2324) — never merge them | `Rng` = mulberry32 (physics.js:121-137), same uint32 state; golden test vs JS; from C7, `rng.state` compared exactly in one-step parity |
| JS semantics where logic depends on them | Stable sort, insertion-ordered Map/Set/Object (integer-like Object keys first, ascending), `Math.round` half toward +∞ (edge cases 0.49999999999999994, -0, above 2^53), `toFixed`, `Infinity` sentinels, `x \|\| d` vs `x ?? d` (0, NaN, "" differ from absent) | `Js` helpers (`Js.Round`, `Js.StableSort`, `OrderedMap<K,V>`, `Js.ToFixed`, `Js.Or`, `Js.Coalesce`); an absent optional double is `double?` (null), never 0 or NaN; `Math.Round`/`List.Sort`/`Dictionary` iteration-order reliance are banned in `Hacs.Sim` by a source-scan test |
| Same results on every runtime | dotnet, Mono and IL2CPP may differ in parsing or FMA | Every golden runs in both `dotnet test` and Unity EditMode; golden files carry the float64 bits (hex) beside the values |
| Numbers are never hand-typed | README: every coefficient sits in config with its source beside it | C# constants are generated from the JS modules by script, or loaded from data; the JS stays the cited source |
| Data by script | The live source tables are the truth; `data/*.json` is tools/exportdata.js's output and is stale in 10-11 files at the frozen commit | `Tools~/export-sim-data.mjs` encodes the live tables into `Assets/Hacs/Sim/Data/` with exportdata.js's encoding (proved equal to it on every run) plus `{"$number":"-0"}` for -0; loader handles `$number` (Infinity/NaN/-0) and `$set` |
| Golden checks for pure functions | Level 1 beyond the source's own cases | `Tools~/golden/<module>.mjs` runs the JS on fixed inputs and writes `Tests/Golden/<module>.json`; C# asserts equal (exact for integers/strings, 1e-12 relative for doubles unless a transcendental needs more — then say so) |

## Benchmark (the user asked: old vs new)

`Tools~/bench/` : the same golden inputs, timed in Node (`node --expose-gc`) and in .NET (Release, Stopwatch,
warm-up then median of N). Results go in PARITY.md's evidence column per slice.

## One-step parity (from C7)

Golden checks of pure functions cannot see the solver, motors, collisions or AI. `src/simsnapshot.js` writes the whole
world bit-exact as JSON (Map/Set order kept). `Tools~/stepdump.mjs` (in `tools/`-style, no change to `src/`) dumps the world
at steps k and k+1 along the oracle corpus fights, with `rng.state` and the events emitted. C# loads k, runs one think+step,
and must match k+1: positions and velocities to 1e-9 relative, `rng.state` and event kinds exactly. No error accumulates,
so chaos does not blur the comparison. Coverage: run the goldens and one seed per oracle job under `NODE_V8_COVERAGE`;
functions reached by none are listed "ported, unverified" in PARITY.md.

## Order (see PARITY.md core rows)

C0 alone (sets the pattern) → C1, C2, C3a, C4a in parallel (modules with no import into the 6-module body cycle) →
C6a tables and leaf maths of the cycle → C6b its functions → C3b/C4b (modules importing the cycle) and O1 (oracle
runner, snapshot loader, effect-text contract) → C7 by step pipeline (world wiring, integrate/constraints/ground,
motors, fighter collisions/strikes/wounds, satellites), each gated by one-step parity; the staff-smash set piece needs no
AI and gives the first level-2 gate → C8 AI → C9 scenarios and the `sim.js` boundary.

## Not the lead's to decide alone

Any change to the gauge (oracle tolerance, `--allow`, group limit, looser golden tolerances, a regenerated source
baseline replacing `oracle/baseline.json`); declaring the whole core ported; fixing a source bug in the port; editing
`src/` at the frozen commit; dropping parts the game needs from "core"; performance restructuring (float, structs,
Burst) before level 2 passes.

## Who builds what (user's direction, 2026-12-05)

Core engine slices (C6a/b, O1, C7.x, C8) are written by Opus developers; the physics engine's architecture gets a Fable
design pass with the visionary-strategist before C7. Sonnet builds data tables, assets and repetitive ports (C1, C2, C3a,
C4a, C3b/C4b, menu screens). Elegance shapes structure (World and systems, data-driven, extensible); behaviour stays the
source's, and performance restructuring waits for level 2.
