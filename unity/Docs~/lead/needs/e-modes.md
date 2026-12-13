# E-MODES needs and gaps

Lane E-MODES (Windows): the yard and the tutorials, the test bench, Random fight and the three rosters, ported into
Game/Modes and Game/Tutorial, with the source tests' cases under Tests/Modes.

## Setup deviation

- The brief asked for `git worktree add -b unity-port/e-modes <S>/e-modes 92f97d95`. This agent runs isolated in its
  own worktree (`.claude/worktrees/agent-a379a9b079eb28c03`), which refused a second worktree, so the branch
  `unity-port/e-modes` was made there from 92f97d95 with `git checkout -b`.

## Content the pack does not carry (stop-and-note; nothing hand-edited)

- **UNIT_NOTES** (src/unitnotes.js): the unit roster's notes. `UnitEntry.Note` is null. Ported test
  `Units_EveryUnitHasItsOwnNote_InEnglishAndChinese_OfAFewSentences` is kept with its asserts and `[Ignore]`d with this
  reason. Needs a content field (or file) from C-CUT.
- **STYLE_NOTES** (src/stylenotes.js): the weapons' descriptions. `WeaponEntry.Blurb` is null. The assert "most have a
  description" (weaponroster.test.js case 2) is split out as `Weapons_MostHaveADescription`, `[Ignore]`d with this
  reason; the rest of that case runs.

## Cases not ported, with reasons (view/menu: lane B4c)

- armourroster 4 (UI_TABLES roster words), 5 (`filterEntries`, rosterview.js), 6 (picker DOM), 7 (radar/setcard
  DOM).
- unitroster 3 (UI_TABLES words), 4 (picker DOM).
- weaponroster 4 (UI_TABLES words, `tname` Chinese names), 5 (picker DOM).
- testbench 6 (the Test button in each pop-up, DOM), 7 (bench labels in both languages, UI_TABLES).
- randomfight 2: `tierOf(warrior).era` is tools/ratings.js (a dev tool, not ported); it is `fightingEraOf(inputs)`,
  the same eras.js table, so the assert reads FightingEras.FightingEraOf. Not a loosened assert, but noted.
- yardkit-control 3: already ported by slice B1b (Tests/YardKitControlTests.cs); counted, not duplicated.

## Edits outside Game/Modes and Game/Tutorial (cross-lane, please review)

- `Core/Content/Cost/ArmyCost.cs`: added `ArmourCost(memo, inputs)` (armycost.js:275) and `WeaponCost(memo, key,
  inputs)` (:286), which the rosters price with. Content code is C-CUT's; the methods are additive.
- `Core/Game/SimSetup.cs`, `Core/Game/BoutSetup.cs`: sim.js:80/:93 standPosts are now ported (Modes/BenchPosts.cs):
  posts give a world with no standards and a standing hold per corner. `BoutSetup.Posts` stays `object`
  (LiveSetup passes a JsValue); anything not a `Modes.StandPosts` still throws NotPorted.
- `Tests/FlagshipSetupsGoldenTests.cs`: its "posts are not ported" pin was moved to "untyped posts are not ported".

## Engine gaps met

- **guardRetainer** (randomarmy.js, sim.js:87: a custom battle's retainers) is NotPorted in SimSetup (B6b's). The battle
  tutorial's battle has two retainers (`guards: { red: 2 }`), so battletutorial cases 2 (the battle as made), 14 and
  15 (the watcher on a real world) are kept with their asserts and `[Ignore]`d with this reason. They should pass as
  written once B6b lands guardRetainer.

- `fighter.guardOf` undefined vs null: only told apart through the key log (BattleWatch.NoGuardOf).
- The yard's bow steps: putting the bow by for the sidearm (`fighter.stowed` swap) is A2Pending in the engine, so
  YardStage's shoot/sidearm staging reaches it there.
- main.js's yard staging (YardStage.cs) has no source tests; it is ported headless, hooks for the view
  (`Rebuilt`, `StepShown`).
