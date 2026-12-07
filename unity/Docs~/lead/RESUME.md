# Resuming the Unity port after the machine move

Paused by the lead on 2026-12-06 at 22:45, because the owner is moving the machine. Every lane committed its work on
its own branch and wrote a handoff. Nothing is running, nothing is pushed, and every branch is local.

## State at the pause
- **Pilot:** `.worktrees/unity-pilot`, branch `unity-port/pilot-menu`, at 07e5e69c plus the commit that adds this
  file.
  - The last lead gate was gate-gt (18331c85): 85 of 85 exited 0. dotnet-sim ran 839 (817 passed, 22 skipped,
    0 failed), dotnet 146, and the tree was clean.
- **Nothing running:** no Unity, player, dotnet or node.
  - `scratchpad/locks/PAUSE` holds every job sent through heavy.sh.
  - The memory watchdog (memwatch.ps1) was still running; the shutdown ends it.

## Where things are
- **The scratchpad:** `C:\Users\zyn_z\AppData\Local\Temp\claude\s\949629695169\scratchpad`. It holds the scripts,
  briefs, handoffs, findings, the owner's reference photos and the outputs. It sits in %TEMP%, so it may not survive.
- **Its copy:** `C:\Users\zyn_z\workspace\hacs-scratchpad-backup-2026-12-06`, 16 GB in 39,281 files with 0 failed. The
  robocopy log sits beside it.
  - Left out: Unity Library, obj, bin, Temp and Logs; the build outputs (build, out, out2, HACS_Data); the merge clones
    merge-w4 and merge-w5; the review clones (`*-review`); and em-*, e1, e2, f2, f4, m1, cap and bitexact-unity.
  - The good Colosseum exe (d0c091fd) is installed in the owner's `hacs-builds\windows`.
    `v3c\good-exe-a61e78b4` is in the copy.
- **The dirty diffs of older worktrees** are saved in `C:\Users\zyn_z\workspace\hacs-pause-patches-2026-12-06`
  (see "Older worktrees").
- **The worktrees** live in the repo folder (`.claude/worktrees/agent-*`, `.worktrees/*`), with their Unity Library
  folders, so they survive the move.

## First steps on resume
1. **If the scratchpad is gone,** restore it: the scripts hard-code its path.
   ```
   robocopy C:\Users\zyn_z\workspace\hacs-scratchpad-backup-2026-12-06 C:\Users\zyn_z\AppData\Local\Temp\claude\s\949629695169\scratchpad /E
   ```
   - A new session gets a new scratchpad path.
   - Either keep the old path, as above, or edit `D=` in heavy.sh and the paths in the briefs.
2. **Memory:**
   - Close windows the run doesn't need.
   - Start the watchdog detached: `powershell -NoProfile -ExecutionPolicy Bypass -File <scratchpad>\memwatch.ps1`.
3. **Locks:**
   - `locks/` holds only PAUSE and heavy_end, so no stale slot or waiter is left.
   - Delete `locks/PAUSE` to let jobs run.
4. **Prove the machine:** run the lead's gate on the pilot (`gate-merge.sh`). Expect 85 of 85 to exit 0, dotnet-sim
   839 (817 passed, 22 skipped, 0 failed), dotnet 146, and a clean tree.
5. **Resume the lanes** in the order below.
   - Use one fresh agent per lane, in its own worktree, on a new branch from the SHA named.
   - Its brief points at the lane's handoff and repeats the rules.

## The lanes
Every handoff path below is relative to the scratchpad. Each lane's tree is clean unless its row says otherwise.

| # | Lane (model) | Branch @ SHA (base) | Where it stands | Handoff and next |
|---|---|---|---|---|
| 1 | C8b part 3 (Opus) | `unity-port/c8b3-think` @ c15891c6 (on 074637fa) | OrderedMap keeps a JS Map's null key. This is the fix for review D1 of C8b part 2, which is merged and fixed forward. **Gates partial:** dotnet-sim 848 (826 passed, 22 skipped, 0 failed), dotnet 146, architecture 108 (6 skipped, 0 failed), ai-think rerun 996 reads over 8 functions. **Not run:** the 30 gen `--check` and the final `git status`. | `c8b3\HANDOFF.md`. Finish the gates, then the lead's gate on a merge clone, then merge and the PARITY row. |
| 2 | GT2 (Opus) | `unity-port/gt2-handtyped` @ 5c7bee59 (WIP on 18331c85) | 5 generators plus srctables.mjs and handtyped.mjs; HandTypedGoldenTests 6/6. Full gates and mutations not run. Afflictions.cs and FieldWorks.cs have mixed line endings. | `gt2\HANDOFF.md`: gates.sh, then mutate.sh. |
| 3 | TA7 (Opus) | `unity-port/ta-core-7` @ 915d4cf7 (WIP) | d095e679 green: ArmsGoldenTests 54 exact, 18 Inconclusive, 0 failed. World-0 corpus: 363 the same, 12 throw on the BodyInputs and BodyLook keys. eab472cb gives the census types `world.quarter`, `cannotWield` and volley rank. | `ta7\HANDOFF.md`. `node unity/Tools~/gen-shape.mjs --jobs 3` (about 30 min), then `--check`. The BodyInputs and BodyLook keys need another lane. HacsPack is on ta-core-4-e4b2, not on the pilot. |
| 4 | A2b (Opus) | `unity-port/a2-weapon-intent` @ 87f35cb1 (WIP) | Golden 61 of 66 exact. goToGrips differs by `off: undefined` (SnapshotCodec.cs:1385). The CodecGap change has not been rerun. Mutations and gates not done. | `a2\HANDOFF.md` (a2/gate.sh). |
| 5 | C8b part 4 (Opus) | `unity-port/c8b4-think` @ 59977bbb (WIP on c15891c6) | Think parity; batch 1 (AiFns.Spacing.cs); batch 2 (keepGenerals' inputs: census-absent keys read as absent under D19, with a tripwire test); ThinkEachMan split to ai.js:990 keepLeaders; golden-tool changes. **Nothing built:** one build failed on an ambiguous `Think` at ThinkParity.cs:104, which is fixed but not rebuilt. | `c8b4\HANDOFF.md`. Build, then the think parity on `c8b3\think-corpus` (233 steps, 5 fights), the golden reruns, the mutations, then FREE.md's list. |
| 6 | P1d Pyongyang (Fable) | `unity-port/p1d-pyongyang` @ c050f0e3 (WIP on 305d291f) | Unity has compiled nothing of it. Proved earlier, on fea8f198: both anchors EQUAL in the player at step 3600, the 74-man aa5fdf00 and the 510-man walls 109d3d33. **32edf5aa** (P1c's lamellar golden, on `unity-port/p1c-pyongyang` after 305d291f) is **not** in p1d: reconcile it with P1d's own golden. The kit-sharing key is wrong: group by the look with colours blanked (51 looks), not by template. Still refused: long hakama, the unarmoured robe's collar bands, the kosode's hung sleeve. | `p1\HANDOFF-4.md` (cc.sh, sit1.sh, sit-build.sh). Compile; BattleKitTests and all of EditMode; a live-editor look; the player build to `p1\build`; the 510's frame times and stills. |
| 7 | V3e Colosseum (Fable) | `unity-port/v3e-colosseum-wip` @ 215d382a (d0c091fd plus V3d's look patch, never compiled) | d0c091fd is proven: check-proof duel-colosseum eef58a47 at 1140 EQUAL, duel-sengoku 7bb1a04c at 900 EQUAL. 1080p frame times: mean 4.33 to 4.36 ms, p99 8.3 to 11.9. 0 missing scripts and 0 exceptions. Not done: the clip, EditMode, compiling and tuning the look patch, Unity stills (views in `v3c\e-views.txt`), dust against ref 2, the audit recount, the LiveRefresh quit hook. | `v3c\HANDOFF.md` ("V3e's part"). See the a267 note below. |

**V3e's lane worktree** is `.claude/worktrees/agent-a267bea8783683976`, on `unity-port/v3c-colosseum` @ d0c091fd.
- It is **dirty**: 14 files, the same look patch applied by a script, plus noise from a Unity build. The diff is saved
  in the patches folder.
- To fold it in, restore its tracked files and delete its 3 new files: SkinRelief.cs, FleshDent.cs and
  FleshDentTests.cs, all of which are in 215d382a. Then fast-forward to 215d382a, or give the next agent a worktree of
  its own.

## Merge order, and what is still unproven
The lead gates every merge on a merge clone (`gate-merge.sh`) before it lands on the pilot. Core lanes go first:
1. **C8b part 3, c15891c6:** finishes the review's fix of C8b part 2.
2. **GT2:** after its gates and mutations. It doesn't depend on the C8b lanes.
3. **TA7:** after gen-shape and its gates.
4. **A2b:** after the goToGrips codec gap and its gates.
5. **C8b part 4:** after it builds and its think parity runs. It sits on c15891c6.

Then the graphics lanes:
- **V3e:** once the look patch compiles and EditMode passes.
- **P1d:** once BattleKitTests and the whole EditMode suite pass.

**The engine's critical path:** A8 I1b needs A5 CG, which needs A4 E4b part 2, which waits on the owner (question 2).

## The owner's open questions
1. **The 510-man flagship:** a run computed ahead (the 74-man stays live), or live at 0.15x real time? A step takes
   65 to 85 ms.
2. **E4b part 2:** re-record in one pass after a by-reference census (recommended), or narrow now. It is on the
   critical path.
3. **IL2CPP:** install the module in Unity Hub, for M0a and M0b.
4. **The Asset Store:** the six free items in `p1\ASSETS.md`. They need the owner's account.

Also waiting on the owner:
- the KB push: 3 local commits, 593ead0, c9a1a32 and bf43d85;
- the KB duplicates: lines 461-463; 556-557, which repeat 589-591; and line 530, where two bullets are joined;
- the sample licences;
- phonon.dll: Git LFS or a fetch step;
- confirming the `Ace.*` name.

## Older worktrees with uncommitted changes
These lanes are finished or merged. The run didn't touch them at the pause, and their diffs are in the patches folder.
- **Unity noise only** (ProjectAuditorSettings, ProjectSettings, a material or two): f2-flagship, l3-plants-p2,
  a3e06a82 (detached at a61e78b4), f1-flagship, g4-w1-wire, c6b3-body, c7-2-solver, g2-loftbody, t1-threads,
  c7-5d-field, m1-v8math, `.worktrees/ls2`.
- **Leftover temporary scripts:** TmpInProcessImports.cs in v2-forest and ls2.
- **c8b-ai-2:** 4 AI files modified on c6a6b150, which the pilot already holds. Probably stale; saved.
- **fxb-blood:** PlaceSpec.cs and generated shaders. **fxa2-impact:** the Looks assets. Saved.
- **Detached merge clones:** ae09a77d (4e883dd9) and afdab208 (cb1b6da7), from 12-05, with staged files. Saved.
- **Review and merge clones in the scratchpad** (c7-4b-review, c72-merge, merge-w4, merge-w5 and others) are
  disposable.

## Machine rules
- **One Unity process,** always through heavy.sh.
  - Heavy jobs are exclusive and need 12 GB free.
  - Light jobs (`HEAVY_CLASS=light`) run only while no heavy job holds the slot, with 8 GB free.
  - After a heavy job ends, the next heavy job waits up to 15 minutes while light jobs are queued.
- **The watchdog runs.** No VS Code, Visual Studio or extra browser windows.
- **Worktrees:** an agent can't run git or write in another agent's worktree. Each continuation gets its own worktree
  and a branch from the last SHA, both named in its brief.
- **Stopping scripts:** kill a looping script by pid with `kill -9`, since a trapped sh runs on after TERM. Never
  TaskStop a looping script.
- **Player builds:** a copied Unity Library can make a build lose scripts. Check every build log for "is missing or
  no valid script": 0 lines, or the build doesn't count. The cure is the forced reimport in `v3c\inner5.sh`.
- **Git:** local branches only; no push, no PR, no merge to main. Never edit src/, or a test, golden or tolerance, to
  get a pass.
