# HACS Unity port: report on the unattended run (2026-12-05)

Everything is on local branches: nothing was pushed, no PR was opened, and `main` is untouched.

- **Working branch:** `unity-port/pilot-menu`, in `.worktrees/unity-pilot`, head `ca2d714f`.
- **Ledger:** `unity/PARITY.md` there has one row per slice, with its evidence, the deviations, the source findings and the decisions that are yours.

## Where it stands

You asked for three things in order: the core and physics engine, then the graphics, then a few pilot units and battles to close the loop.

- **Physics engine: mostly ported, not yet able to run a whole fight on its own.**
  - The simulation is 45k lines of hand-written C#, plus 19k lines of tests and 53k of generated types, ported from `physics.js` and its modules. The C7 slices cover the solver, roots and feet, contacts and press, wounds, down-and-up, horses, shot, field works, and fire and guns.
  - Each slice is checked against the JS in two ways: goldens compared bit for bit, and phase-parity probes taken from real JS fights.
  - Phases now bit-exact against the JS:
    - Select, Constraints, Finish, Impulses, Begin, Props, Press (duel and 2v2);
    - HorseTimers, Horses (riders), Pins, Mire, Arrows, Debris, Lodged;
    - the Artillery and Flame guards.
  - The rest stop at a function no slice has ported yet: world and fighter creation (C7.1: point, opponentFor, heldBlades) or intent (C7.3b: onKnees).
- **Census (E4a): done on its own branch, not merged.** It covers 373 fights, and the generated types grow from 201 classes to 366. It retypes much of what the physics slices use, so merging it is a slice of its own, and it is the first job of the next session.
- **Graphics: the Unity battle viewer plays fights the JS recorded,** through ported renderer code: the JS lofted body and base body, horses, the arena, and weapons and shields.
  - The geometry matches the JS bit for bit.
  - So the pilot battles show the JS simulation's motion drawn by the Unity renderer.
  - When C7.1, C7.3b and the E4a merge land, the same viewer can play the C# simulation's own fights. Running the C# sim beside the JS recording, frame for frame, is the end-to-end proof that comes next.

## Gates on the final head
Pilot head `6f244d55` (plus the ledger commit `ca2d714f`). Every check below ran on that tree:
- `dotnet test unity/dotnet-sim`: 677 passed, 13 skipped, 0 failed.
- `dotnet test unity/dotnet` (menu): 146 passed, 0 failed.
- Unity EditMode: 999 of 1017 passed, 0 failed, 0 `error CS`. The 5 inconclusive are pinned on purpose: Contacts waits on C7.1, and a key order waits on E4. The 13 skipped wait on a probe directory or on stale source tests.
- Every generator `--check` (gen-shape included) and all 9 probe sets `--check`: up to date. These ran on `d5c0a591`; nothing after it touches the simulation.
- The viewer goldens (weapons, arena, horses, base body, lofted body): byte-equal.
- `replay.mjs --check`: all 5 pilot fights byte-equal, and the world hash is the same whether recorded or not.

## Merged this session (the last part of the run)
| Slice | What | Evidence |
|---|---|---|
| C6b.3 | buildBody, pose.js | golden body.json 15 MB; normalise, boneStrength and IK exact by bits; buildBody to 1e-9 |
| C7.5a | down and up: rising, diveroll, grappling, quadruped, afflictions | Pins bit-exact; fresh review: no fidelity defect |
| C7.5c | shot: ranged, suppression, cover, net, throwable, whip | Arrows and a grenade in flight bit-exact; goldens 320 + 276 calls |
| C7.5d | field: fieldworks, ladders, walkfield, stepover, brush | Mire bit-exact (a wide run: 18 boundaries within 3.2e-16) |
| C7.4b | wounds: physics.js:9697-11937, blunt, lodge, gaps, armourwear, wear | Debris and Lodged bit-exact; 5 golden groups exact; fresh review: no unfaithful port |
| I1a | early integration: 100+ placeholders swapped for the real functions | Horses (riders) now bit-exact; every exact phase still exact; fresh review: no behavioural defect |
| G3 | base body (the JS default look) | 14 men bit-exact; posing allocates 0 B |
| G7 | horses: model, coats, gait | 13 models bit-exact; **checked in the real game page** with three r128: 13/13 exact |
| G8 | arena: ring, field, sarhu (classic look) | golden arena.json; replay hashes equal |
| G6 | weapons and shields | 105 meshes baked by running weaponview.js; **checked in the real page**: 105/105 kinds |

Every slice had a fresh review before merging, except G3 and G8. Those two are normal risk and their goldens are bit-exact.

## Benchmarks (Unity, 1600x900, CPU draw + submit, same machine)
| Build | duel | sarhu60 | sarhu600 (stress) |
|---|---|---|---|
| G2 lofted body | 1.8 ms | 3.6 ms | 8.4 ms |
| G3 base body | 1.4 | 3.0 | 8.5 |
| G6 weapons | 1.7 | 3.5 | 7.9 |
| G7 horses (27 horses, 25 calls) | | | 9.9-10.4 (the pilot without horses was 8.9 in that run) |
| G8 arena | 1.8 | 4.3 | 9.9 |
| **Final pilot (everything drawn)** | | | **6.3 ms total, 2.74 draw** (158 fps; 600 bodies in 63 calls, 4,867 pieces in 15) |

The earlier rows were measured while other agents were building and testing on the same machine, so they vary between runs: the pilot without horses measured 8.9 ms in one busy run, and the final pilot with everything drawn 6.3 ms in a quieter one. Read them as rough.
600 men stay at or above about 100 fps. These aren't measured the same way as the JS page, so this isn't a JS-against-Unity comparison yet.

## Captures
`C:\Users\zyn_z\AppData\Local\Temp\claude\s\949629695169\scratchpad\cap\` has one folder per slice (g3, g6, g7m, g8) plus `final` (everything together).
The men are drawn bare, because the wardrobe (G4) and heads, faces and hair (G5) aren't ported yet. Lighting is Unity's built-in pipeline, matched to three.js by eye. Judge the look (level 3) with both in mind.

## Decisions that are yours
1. **Bit-exact maths (fdlibm).** .NET and V8 differ in the last bit of sin, cos, exp, atan2 and pow.
   - **Size of the gap:** a few ulps; at most 3.6e-12 after a solver chain.
   - **The spike:** `spike/bitexact-math` ports V8's fdlibm and matches Node 22 on 16M inputs.
   - **New finding:** on this machine, the game page in Chrome 156 and Node 22 themselves differ in the last bit of `Math.cos` and `Math.exp`. For example, cos(-0.6853981633974483) ends ...e3 on the page and ...e4 in Node, and exp(1.7) ends ...a7 against ...a6. So the source's own behaviour depends on the platform, and fdlibm would pin the port to Node, not to every browser.
   - **My recommendation:** keep the transcendental chains at 1e-9, as now, unless you want replays bit-identical between JS and C#.
2. **The look (level 3).** Compare the captures with the page. The classic look (toon) is ported; the probe-lite "official" look (`env/`, about 12k lines) isn't. Do you want it?
3. **G6's approach.** It bakes weapon meshes by running the source's `weaponview.js` on a hand-written three r128 subset, checked against the real three in the page (105/105).
   - **Disclosure:** the G6 agent downloaded the three r128 source from GitHub to read three's arithmetic (it's in `scratchpad\g6\r128src`). It's the same library the game loads from its CDN.
4. **The mounted pilot's place.** It is recorded as 'field', by main.js:616's rule. I accepted that.
5. **Deviations D18-D22** (in PARITY.md):
   - JsMath.Fround;
   - census stand-ins backed by tripwire tests;
   - NotPorted placeholders;
   - type names that avoid the census's;
   - TABLE_DUEL on Config.

## Next, in order
1. **E4a merge** onto the pilot (Opus). Then flip the tripwire tests E4a lists.
2. **C7.1**, world and fighter creation (Opus). It unblocks Contacts, Prelude, HorseContacts and the 1,800 lines of wounds that have no executable check yet.
3. **C7.3b**, intent (it unblocks Integrate), and **E4b**, key logs and identity.
4. **I1**, the full integration: whole-step and N-step parity, then O1, the oracle over 32 seeds.
5. **Renderer:** G4 wardrobe, G5 heads, faces and hair, and the C# sim driving the viewer.

## Source findings (the source is frozen, so none are fixed)
- **Stale source tests:** peoples:12, outfits:10/:141, jump:106/:124/:137, zweihander:79, footing:117, mountedteams:66/:88, flame:63/:162, and fieldworks:395 (the world part).
- **Quirks ported as they are:**
  - roster.js:172 renames 89 presets;
  - stepStamp (physics.js:5070) counts steps across the process;
  - quadruped.js:319 styledCharge is never true;
  - the chip falls on fighter.weapon, not the blade that struck (physics.js:10625, :11182);
  - the classic look scatters the field with Math.random (render.js:1162, :1175-1177);
  - field weather multiplies the sun by 0.6 (render.js:449);
  - sarhu has no `far` (fog at 120 m against a 60 m place).

## Lessons for ai-toolkit
- **Integration is the real gate.** Per-slice parity is mostly blocked by calls into other slices, so schedule integration early (I1a), not last.
- **A fresh review finds what tests can't.** It caught float order in accumulations, a "transparent" memo that is written later (walkGrids), and argument mutations no test catches.
- **Byte-compared goldens need `.gitattributes -text`.** A Windows checkout makes them CRLF, and `--check` then fails.
- **Parallel slices collide on shared format versions.** Three slices all claimed HRPL v3. The lead renumbers at merge (v3 to v6), merges in a side worktree while gates run, and regenerates the data.
- **Check a hand-written subset of a library against the real library.** G6 matched only 96 of 105 until that check. "Bit-exact against my own transcription" proves less than it seems.
- **Expect an agent to go quiet.** An agent waiting on its own background work can't answer. The lead takes its last commit and moves on.

## Usage
- Weekly limit used: 46% at 14:15 UTC, up from 27% at 11:05 UTC.
- Fable: 6%.
