# Renderer slices: common brief (G3 onward; read this first)

You port one slice of the HACS JS renderer to the Unity viewer, which plays recorded JS fights. The JS source is the spec.
The lead (Opus, main session) merges on evidence.

## What must be exact and what may be better (the user's decision, 2026-12-05; PARITY D30)
- **The simulation is exact.** The simulation is the game:
  - armour coverage and gaps, and material strength;
  - arrows and bullets against armour;
  - bones and joints scaled by diet, height, size and age;
  - each weapon's speed and momentum, against each kind of armour;
  - fear;
  - and the rest.

  Everything under `Assets/Hacs/Sim/` stays a bit-exact port, held by its goldens and tests. "Port, don't improve" applies there
  in full.
- **The graphics are faithful, not exact.**
  - *Faithful:* the picture shows what the sim measures, as the sim has it. Bodies, armour and its gaps, weapons, helmets,
    wounds, and where everything stands come from the source's own data and geometry. They are converted by script and kept by
    their goldens.
  - *Free:* how it all is lit, shaded and set. That covers materials, light, fog, particles, cloth, post effects and the
    environment's own assets. Unity's own methods are welcome, and the aim is to look better than the web.
  - *How to judge it:* against the user's references (`scratchpad\ref\user\`) and against the page, side by side, with
    measurements where they help.
- **The parity looks (classic, official) stay as they stand.** They are a reference and a regression guard. Their captures must
  not change, and no new work goes into them. New graphics go into the Unity-native look (today `Viewer/Showcase/`).
- **Third-party assets and packages need the user's approval before any download.** That covers models, textures, Asset Store
  packs and new packages. Ask the lead, with the name, source, size and cost.

## Setup
- **Branch.** Your worktree is your own. First run `git checkout -b unity-port/<slice> <pilot SHA from your brief>`.
  Never push, never touch `main`, never merge other branches unless told.
- **Tools.** They are not on PATH in bash:
  - dotnet: `"/c/Program Files/dotnet/dotnet.exe"`
  - node (Node 22, as the source): `"/c/Program Files/nodejs/node.exe"`
  - Unity: `"C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe"`

  In PowerShell, reload PATH first:
  `$env:Path = [Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [Environment]::GetEnvironmentVariable("Path","User")`.
- **One Unity at a time** per worktree. A new worktree's first import takes several minutes, so run it in the background.
- **Commits.** Commit as `git -c user.name=kirbisity -c user.email=zhuyanlin96@gmail.com commit`, with the message ending
  `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Writing files.** Write files with your Write/Edit tools; PowerShell 5.1 writes ANSI.

## The method: `unity/Assets/Hacs/Viewer/RENDER-PORT.md`
Read RENDER-PORT.md whole; it is the pattern G2 (the lofted body) set. In short:
- **Golden tool.** A JS golden tool, `unity/Tools~/golden/<slice>.mjs`, runs the source's own geometry functions on the men of the
  recorded pilot fights, plus named edge cases. It writes `Tests/Golden/<slice>.json` (under about 5 MB), and `--check` must be
  byte-equal.
  - Compare ignoring line endings, as `genfile.mjs` does. The repo checks out CRLF on Windows.
  - Where the JS calls three.js, write three's arithmetic out by hand and say so.
- **C# port.** It goes under `Viewer/<Area>/`.
  - Port in the source's order of operations.
  - Use doubles where the JS has numbers and float where it stores a Float32Array.
  - Use `JsMath` where V8 and .NET differ.
  - Iterate Map and Set in insertion order, and sort stably.
  - No LINQ, and no per-frame allocation. A test must measure the real draw path, not a copy of its steps.
- **Tests.** Counts and indices exact; positions and normals within 1e-5; frames within 1e-9.
- **Data files.** A data file the JS imports (`*-data.js`) is converted by a script you write and commit (`unity/Tools~/`),
  never by hand or by model output.
- **Replay data.** If you need more of a man than the replay has, grow HRPL as RENDER-PORT.md says:
  - append a block, bump the version, keep the old versions readable, and record only what the C# can't derive;
  - other renderer slices run in parallel and may bump it too, so at merge the lead renumbers the versions and regenerates the
    pilot replays with `replay.mjs`;
  - keep your block's writer in a module that the golden tool shares (as `bodyrecord.mjs`).
- **Look.** Lighting, materials, outlines and post effects can't be checked number for number (three.js against Unity's
  built-in pipeline). Match them by eye in your captures, and list every difference you know of in your report.
  - The lead compares your captures with the JS page side by side, and the user judges the look (parity level 3).

## Rules
- **Do not edit:**
  - `src/` (the source is frozen);
  - anything under `Assets/Hacs/Sim/` (the simulation);
  - `PARITY.md` and `ENGINE-DESIGN.md`;
  - another slice's area, except the shared viewer files your slice must touch.
- **Shared viewer files.** Change `BattleViewer.cs`, `BodyRenderer.cs`, `replay.mjs`, `bodyrecord.mjs` and `RecordedJsFrames` only where
  your slice needs it, in small, clearly separated edits. Parallel slices touch them too.
- **Port, don't improve: the simulation, and the data and geometry the picture draws from.** Port source bugs as they are and list
  them with file:line. Lighting, shading and setting in the Unity-native look may improve on the page (see the top of this file).
- **Evidence over taste.** Where a JS function's output can be computed in Node, it goes in the golden. "Looks right" is evidence
  only for shading and lighting.
- **Stop and report** rather than change a tolerance, a golden or a test assertion to get a pass. After two honest rounds on one
  failure, stop with the evidence.

## Gates (all must pass before your final commit)
1. `dotnet test unity/dotnet-sim` and `dotnet test unity/dotnet`. They should be unaffected; they guard against stray edits.
2. Unity EditMode: all pass and 0 `error CS`. Use
   `Unity.exe -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults <abs xml> -logFile <abs log>`.
3. `node unity/Tools~/golden/<slice>.mjs --check`. If you changed the recorder, also run `node unity/Tools~/replay.mjs --check`.
4. Captures and the bench, as RENDER-PORT.md has them (with a graphics device, without `-nographics`):
   - Rebuild the scene first: `-executeMethod Hacs.Viewer.Editor.ViewerSceneBuilder.Build -quit`.
   - Capture the pilot fights at 1600x900 into a scratch folder: `C:\Users\zyn_z\AppData\Local\Temp\claude\s\949629695169\scratchpad\cap\<slice>\`.
   - Bench duel, sarhu60, and the 600-man stress case. G2's numbers, for comparison: duel 1.8 ms, sarhu60 3.6 ms, sarhu600 8.4 ms draw.
   - Look at your own captures. If a part you added is invisible or garbled, that is a failure.

## Report (your final message; the lead reads only this)
Keep it under 50 lines:
- branch and head SHA;
- gates (Unity passed/total, 0 error CS);
- the golden: what it covers, max diffs, and bit-exact counts;
- the mutation you tried and the test that caught it;
- capture paths, and bench numbers against G2's;
- look differences you know of (lighting, materials);
- what of the JS this slice still leaves out;
- any HRPL change (version, block);
- source quirks;
- the PARITY row text you'd write.
