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
| No mutable static state in `Hacs.Sim` | Module-level state changes results (polegrip.js:30, ai.js:906-975 …); it becomes `World` fields | Reflection test: no non-readonly static field, no static collection, in any `Hacs.Sim` type |
| One RNG, bit-exact | Draw order is behaviour | `Rng` = mulberry32 (physics.js:121-137), same uint32 state; golden test vs JS |
| JS semantics where logic depends on them | Stable sort, insertion-ordered Map/Set/Object, `Math.round` half-up, `toFixed`, `Infinity` sentinels | `Js` helpers (`Js.Round`, `Js.StableSort`, `OrderedMap<K,V>`, `Js.ToFixed`); `Math.Round`/`List.Sort`/`Dictionary` iteration-order reliance are banned in `Hacs.Sim` by a source-scan test |
| Data by script | data/*.json is the exported truth (tools/exportdata.js) | `Tools~/export-sim-data.mjs` copies/derives into `Assets/Hacs/Sim/Data/`; loader handles `$number` (Infinity/NaN) and `$set` |
| Golden checks for pure functions | Level 1 beyond the source's own cases | `Tools~/golden/<module>.mjs` runs the JS on fixed inputs and writes `Tests/Golden/<module>.json`; C# asserts equal (exact for integers/strings, 1e-12 relative for doubles unless a transcendental needs more — then say so) |

## Benchmark (the user asked: old vs new)

`Tools~/bench/` : the same golden inputs, timed in Node (`node --expose-gc`) and in .NET (Release, Stopwatch,
warm-up then median of N). Results go in PARITY.md's evidence column per slice.

## Order

C0 foundation alone (sets the pattern) → L0 data/constants and L1 maths in parallel → L2 body → L3 weapons/armour
→ the 31-module physics cycle as one assembly-internal unit, ported under a design pass first → AI → scenarios → oracle runner (level 2).
