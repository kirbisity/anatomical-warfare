# needs/int-1: the modes' rules on the host, the battle tutorial's retainers, the player's file name (lane INT-1)

Branch `unity-port/int-1` (from 8d34f7f4, after B4c and E-MODES merged).

## Setup deviation

- The brief asked for `git worktree add -b unity-port/int-1 <S>/int-1 8d34f7f4`. This agent runs isolated in its own worktree
  (`.claude/worktrees/agent-ae30267d461bed2ba`), which refused it, so the branch was made there with `git checkout -b`.

## What changed

- **Adapters (Game/Modes/ModeRules.cs).** `BenchRules` and `TutorialRules` implement `Host.IGameModeRules`; `ModeRules.Register(modes)` puts
  them on a `GameModeRules`. `LiveHostData.Modes` is made registered, so every host (CSharpSim, the tests) has them.
  - bench: the entry's `key` is a roster entry's id, looked up in this order: the unit roster (testbench.js unitBench, the foe drawn from
    `Rng.Seeded(seed)`), then the armour roster (`kind/key`: armourBench, the gauntlet at its posts, holding: `GameMatch.Posts` = the bench's
    `StandPosts`), then the weapon roster (`key`, `shield/key`: weaponBench). An id in none of them is refused by name.
  - tutorial: `key` 'yard' or none: main.js enterTutorialSteps' men (YardSpec.Trainee, YardSpec.Partner) in the yard's place, game 'tutorial'.
    `key` 'battle': battletutorial.js tutorialBattle fought as a custom battle (game 'level'), through a new `GameMatch.Battle` (a settled
    LevelPlain). GameEntries.CustomBattle now takes the settled battle; the custom mode settles its file (or takes firstBattle) as before.
- **Stand-ins gone.** `GameEntries.StandIn` and `NextWarrior` are removed. `GameEntries.Read` is the host's own reading for versus and sandbox
  only; a bench or tutorial entry with no rules is refused ("the bench mode has no rules on this host"). Battle, custom, versus and sandbox
  behave as before.
- **A warrior's key on the bench.** The menu's bench request (GameRequest.Bench("plate"), PlayerProof) names a one-on-one warrior, which the
  unit roster does not list. `Rosters.WarriorUnit(card)` (UnitRoster.cs, additive) makes his unit entry as unitEntry does, and he is benched as
  a unit against the unit roster. The web has no such bench (it benches roster entries only); this keeps the menu's request working.
- **Battle tutorial's retainers.** `ModesKit.CreateSim` hands `SimGenerals.Of(Ai, Content, K.Armies.GuardRetainer)`. Of the 3 ignored cases
  (BattleTutorialPortedTests), the watcher on a real world and the blow from behind now run and pass unchanged. The battle as made
  (`TheBattle_AMountedGeneral_...`) passes every assert up to "all spearmen": the general rides, has 2 mounted retainers, 12 matchlocks, 12 blue.
  It then fails `weapon.kind == 'yari'`: each spearman's weapon is `nagaeYari` (style yari), because moves.js `STYLES.yari.own = { ashigaru:
  'nagaeYari' }`. The source's own case fails the same way at 515af919 (`node --test test/battletutorial.test.js`: not ok, 'all spearmen'),
  so the C# matches the source. It is `[Ignore]`d again with that reason, and its assert is unchanged. The fix belongs to the source's test (or
  a ruling); D54 makes that a cheap web fix if the lead wants one.
- **The player's file name.** `PlayerBuild.ExeName` is "Anatomical Warfare.exe" (Viewer/Showcase/Editor/PlayerBuild.cs:29, the one edit in
  Viewer/Showcase, which becomes the MacBook's). The data folder follows the exe's name (`<name>_Data`), so the third-party note the build
  writes (PlayerBuild.cs:421) and Tools~/build/README-PLAYER.txt now say `Anatomical Warfare_Data`; needs/b4c.md's proof line quotes the path
  (it has a space).

## Left for others (named, not done)

- **The seam carries no per-step hooks.** IGameModeRules has `Match` and `Ended` only, so the yard's placing and partner (main.js placeYard,
  yardStep: YardStage.Hooks), the battle tutorial's staging (Hold fire, the spearmen held) and the weapon bench's standing still (opponentMode
  'passive', the step's standStill) are not applied on the host; the armour bench's Hold is (it travels in the posts). Every mode ends on the
  verdict (`Ended` returns null): the yard's and the battle's runs need the player's signals (the viewer side). A hooks member on the seam
  (`SimHooks Hooks(World)`) is the next step; it is Game/Host's call.
- **"HACS" left in places that are not the exe:** CSharpSim.cs:55,58 (Viewer/Frames, comments naming `HACS_Data`), RESUME.md:20 (lead's,
  a list of build outputs), PARITY.md:127 (the LS7 row: a record of what was built then), README-PLAYER.txt's heading "HACS - the Windows
  player". Out-of-repo scripts that find the player by process name should look for "Anatomical Warfare" now (none found in the scratchpad's
  .ps1/.sh).
- The first Unity build after this makes a new folder layout (`Anatomical Warfare.exe`, `Anatomical Warfare_Data`); an older build folder
  keeps HACS.exe beside it until it is cleared.
