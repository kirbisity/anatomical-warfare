# C7 common brief (every physics slice of this wave reads this first)

You port one slice of the HACS JS simulation engine to C# for Unity, against the JS source as the spec. The lead
(Opus, main session) merges on evidence. Your slice brief names the source lines, the C# files and the phases.

## Setup

- Your worktree is your own. First: `git checkout -b unity-port/<slice> 84892947` (pilot `unity-port/pilot-menu`,
  everything through C4d merged). Never push, never touch `main`, never merge other branches unless told.
- Tools (not on PATH in bash): dotnet `"/c/Program Files/dotnet/dotnet.exe"`, node `"/c/Program Files/nodejs/node.exe"`
  (Node 22, as the source). In PowerShell reload PATH first:
  `$env:Path = [Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [Environment]::GetEnvironmentVariable("Path","User")`.
- Gates (all must pass before your final commit):
  1. `dotnet test unity/dotnet-sim` (Sim tests incl. the scans) and `dotnet test unity/dotnet` (the menu suite).
  2. Generators unchanged, from bash in `unity/Tools~`:
     `for g in gen-*.mjs; do [ "$g" = gen-tables-lib.mjs ] && continue; "$N" $g --check > /dev/null 2>&1 || echo "NOT UP TO DATE: $g"; done` (the exit code decides: five generators end on another line when current, ORC's finding)
     (gen-shape's check reruns the census, 7-10 min; run it once at the end).
  3. Unity EditMode, all pass and 0 `error CS`:
     `"C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults <abs xml> -logFile <abs log>`
     (first import in a new worktree takes several minutes; run it in the background).
- Commit as `git -c user.name=kirbisity -c user.email=zhuyanlin96@gmail.com commit`, message ending with
  `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Write files with your Write/Edit tools (PowerShell 5.1 writes ANSI).

## Read first

`unity/ENGINE-DESIGN.md` §1 (world, tables, engine state, memos), §2 (the step, Stepping, where modules land), §4.4
(phase parity) and your §6 row; `unity/PARITY.md` (rules, deviations D1-D17, quirks, the rows of slices you call into);
`Assets/Hacs/Sim/Core/Engine/Stepping.cs`, `EngineState.cs`, `SnapshotCodec.cs` (LoadProbe/SaveProbe), the SnapshotDiff;
`Assets/Hacs/Sim/Tests/EngineFrameTests.cs` (the probe-test pattern); `unity/Tools~/stepdump.mjs` header (fights, boundaries).
Code beats docs: where a doc and the code differ, the code wins and you say so in your report.

## Method

1. **Port the source's unit tests** for your modules (`test/*.test.js`), identical cases, assertions and tolerances.
   A source test that fails on the frozen source (check with `node --test test/x.test.js`) is ported with the source's
   value and `[Ignore("source test stale: <why>")]`, and listed in your report. Never assert a value the source doesn't.
2. **Port the code**: the source lines of your range, whole, in the source's order and with its operation order. One C#
   file per source area, as your brief names. Elegance is in names, module boundaries and seams, never in reordering
   arithmetic, merging loops or caching what the source recomputes. Efficient means no per-substep allocation the
   source doesn't make (no LINQ, no closures in hot loops); otherwise the source's shape.
3. **Phase parity** (ENGINE-DESIGN §4.4): for each phase in your row, probes from `stepdump.mjs` at steps where the
   phase does real work; C#: `LoadProbe(before)` -> `Stepping.Run(world, phase, ...)` -> `SaveProbe` -> `SnapshotDiff`
   against `after`: positions and velocities to 1e-9 relative, everything discrete exact, `rng.state` exact. Per-man
   stages (Prelude, Finish) use stage probes if stepdump has them; if not, say so and test the whole phase.
   Commit fixtures under `Assets/Hacs/Sim/Tests/Probes~/<slice>/`, written by your own `unity/Tools~/probes-<slice>.mjs`
   (it calls stepdump; `--check` reruns it and compares byte for byte). Keep them small (duel, 2v2, staff first; a few
   MB at most). Also JS goldens by float64 bits for your module's pure functions where phase parity doesn't reach them
   (the pattern of `Tools~/golden-*.mjs` and the C3b/C4b goldens).
4. **Stepping.cs**: edit only your own phases' stub lines (the `throw new System.NotImplementedException()` becomes a call
   into your module). Nothing else in that file. Adjacent-line conflicts there at merge are the lead's.

## Rules (scans enforce most; the reviewer checks the rest)

- `double` for every JS number; `int` only for ids, particle indices, counts, steps. `JsMath`/`Js.*` helpers for Math and
  number formatting; `OrderedMap`/`OrderedSet` where JS has objects-as-maps, Map or Set. Index loops; `foreach` only with
  `// js-for-of`. Banned: number `.ToString(`, `Math.Max/Min/Sign`, `double.Parse`, LINQ ordering, `System.Random`,
  `GetEnumerator` outside Foundation. No mutable statics. No reflection on the sim path.
- **One C# type per JS kind (E1).** Engine state uses the generated types (`Engine/*.g.cs`: Fighter, World, Weapon, Intent,
  ...); tables use the generated table classes. Never declare a parallel type for a kind the census or a table
  generator owns. Fighter/World/EngineState are declared only in `Core/Engine`; your module reaches state through
  them and the seams (D10).
- **Do not edit**: generated `*.g.cs`, `gen-*.mjs`, `owned.mjs`, `jskinds.mjs`, `shape.json`, `SnapshotCodec.cs`,
  `SnapshotDiff`, `stepdump.mjs`, `probe/*`, `PARITY.md`, `ENGINE-DESIGN.md`. You may add a member to `MemoTables` /
  `EngineState` for a module cache the design lists (§1.3, §1.4), as a get-only property (transparent memo) or a
  `[Memo]` field (identity memo): small, expected conflicts.
- **Census needs**: if the census lacks a key you need, or types a field `JsValue` that you need typed, append it at once
  to `C:\Users\zyn_z\AppData\Local\Temp\claude\s\949629695169\scratchpad\needs\<slice>.md` (field path, source line,
  the JS shape you saw). The lead forwards these to E4, the census owner. Work on with a typed accessor in your own file
  if that is honest; if it blocks a phase, test the others and report.
- **Calls into another slice's code**: a private placeholder in your own file that throws
  `new NotPortedException("file.js:line fn (slice)")`. Never skip, never return a made-up value. The lead swaps
  placeholders for the real calls at integration. If every probe of a phase reaches one, name it and test what runs.
- **Port, don't improve.** Source bugs are ported as they are and listed with file:line. No `src/` edits.
- **Stop and report rather than**: changing any assertion, tolerance, fixture, golden, baseline or diff tolerance; or
  guessing past a parity failure. After two honest rounds on one failure, stop with the evidence (first differing path,
  both values, the source lines).

## Report (your final message; the lead reads only this)

Branch and head SHA; test counts (dotnet-sim, Unity: passed/total, 0 error CS); per phase: fights, steps, boundaries,
max relative diff, rng exact yes/no; placeholders left (source, owning slice); census needs filed; stale source tests;
source bugs/quirks (file:line); proposed deviations; the PARITY row text you'd write. Short: under 60 lines.

## Slices running in parallel (all from 84892947 unless noted; their code is theirs: placeholders only)

| Slice | Source | C# (Sim/Core/Physics/) | Phases |
|---|---|---|---|
| C7.2 solver | physics.js:1907-2108, :6590-7527, :7528-7766, :11418-~11520; rising.js supportLimit | Motors, Solver, Ground, WeaponPose, SupportLimit | Select, Integrate, Constraints, Finish, Impulses |
| C7.3a roots, timers, feet | physics.js:4139-5060, :5304-5417, :5429-5880, :6204-6590, :7766-7972; gait.js, footing.js, heat.js | Feet, Roots, Timers, Balance, Gait, Footing, Heat | Begin, Prelude stages (moveRoot, updateTimers, updateFeet), Aftermath, Props |
| C7.4a contacts | physics.js:7973-~9700 (to the wound code); press.js | Contacts, Press | Contacts (no wound), Press |
| C7.5a down and up | rising.js (not supportLimit), diveroll.js, grappling.js, quadruped.js, afflictions.js | Rising, DiveRoll, Grappling, Quadruped, Afflictions | Clinches, Shoots, Pins (grappling, physics.js:5156-5158) |
| C7.5b horse | mounted.js | Mounted | Horses, HorseContacts, HorseTimers |
| C7.5c shot | ranged.js, suppression.js, cover.js, net.js, throwable.js, beltpistol.js, whip.js | Ranged, Suppression, Cover, Net, Throwable, BeltPistol, Whip | Arrows, Nets, Thrown, Whips (beltpistol is called from updateTimers :6383: C7.3a calls it) |
| C7.5d field | fieldworks.js, ladders.js, groundplan.js, walkfield.js, stepover.js, brush.js | FieldWorks, Ladders, GroundPlan, WalkField, StepOver, Brush | Mire, Ladders, Brushes |
| C7.5e fire, guns, table duel | flame.js, artillery.js, tableduel.js (collideCrowd is in C7.4a's range) | Flame, Artillery, TableDuel | Flame, Artillery |
| G1 viewer (Sonnet) | presentation only | Assets/Hacs/Viewer | none |
| Later: E4 census key logs, C6b.3 buildBody/pose, C7.1 making, C7.3b intent (physics.js:2945-4139, :5262-5302, :5880-6203; setpoint, arts, deflect, display), C7.4b wounds (~:9700-11417, lodge, gaps, armourwear, wear) | | | |

If ENGINE-DESIGN §2.2/§2.4 assigns a phase differently from this table, the design wins: say so in your report.
