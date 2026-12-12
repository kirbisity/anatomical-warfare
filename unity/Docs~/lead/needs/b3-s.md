# Needs: slice B3-S (the shared pieces: Revive, the rebels' makers, the words, the voice readers, the IStage seam)

What B3-S could not do inside its own files, for the lead and the slices that join after it.

## One word in a file this lane does not write

| File | Change | Why | Until then |
|---|---|---|---|
| Physics/Fighters.cs:139 | `private static double[] ParticleRadii` to `internal` | reclothe (physics.js:2204) calls particleRadii | Physics/RevivePending.cs holds its body line for line; ReviveTests.ReclothedInHisOwnClothesEveryPresetKeepsHisRadii holds the copy to createFighter's radii on every preset, bit for bit. The join deletes RevivePending.cs and calls Fighters.ParticleRadii in Revive.Reclothe. |

## keylog-scan's baseline (unity/Tools~/keylog-scan/baseline.tsv, not this lane's file)

One new gated row, a write the source makes (physics.js:2225 `fighter.heat.kit = null`); `keylog-scan --check` reports it and nothing
else ("NEW Physics/Revive.cs:87  Heat.kit (nullish, no log, null) in Reclothe: fighter.Heat.Kit = null   [physics.js:2200 (@-48)]"). The
row to add, tab-separated as `--write` makes it, with this verdict:

`Physics/Revive.cs:87\tHeat\tKit\tkit\tnullish, no log\tnull\tReclothe\tphysics.js:2200 (@-48)\tfighter.Heat.Kit = null\tpart 2: a nullish write on a class with no key log (a class made IJsKeyLogged renames a generated class: CENSUS-3); kit is always a key of heat (heat.js:15 freshHeat's literal), so the null lands on a present key as the JS's does`

Heat keeps no key log, and freshHeat's literal (physics/heat.js:15 `{ core, last, debt, kit: null, toSweat }`) always holds `kit`.

## The IStage seam: what swaps to it at the join

The hooks are bound **explicitly** (delegated, the cheapest generic option): whoever makes a level's stage, or loads a world that has one, calls
`StageHooks.BindHooks(world, hooks)`. Nothing binds by itself: the engine cannot name the level's code, and the codec makes a stage without the
mode. A stage holding `rout`/`escape` (JsFunction.Held after a load) with no hooks bound refuses every read that needs them, naming
`StageHooks.BindHooks`; it never runs as if it had none. A Game-side binder (the host's load, LevelStage's maker, the harnesses that load level
records) is B3-A3's and the host's to write.

| Stop today | Swaps to | Owner |
|---|---|---|
| AI/AiFns.MindPending.cs StageRout (ai.js:3809) | `StageHooks.AskRout(world, fighter, opponent)` | B3-A3 (LevelStage implements IStage) |
| AI/AiFns.FeetPending.cs StageEscape (ai.js:4504) | `StageHooks.AskEscape(world, fighter, opponent)` | B3-A3 |
| AI/AiFns.BladePending.cs MayTargetAbsent (ai.js:1898, :1978) | `StageHooks.AskMayTarget` / `StageHooks.AskHasMayTarget` | B3-A3, after B3-C's census |
| Physics/ShotShared.cs CensusGap.Stage(world).Damp (ranged.js:891) | `StageHooks.AskDamp(world) ?? WORLD.damp` | the join (no source stage sets a damp) |
| Physics/Surface.cs:204-210 the stage water's placeholders (surface.js:103-112) | `StageHooks.AskWaterUnder(world, x, y, z)` (the depth, null for none; Surface keeps `> WADE_FROM`) | B3-L2 (water.js) |

## Census keys none of the corpus saw

| Field path | Source line | Now |
|---|---|---|
| world.fighters[].mayTarget | levelmode/awareness.js:1874, :1903 (a closure) | IStage.HasMayTarget / MayTarget answer for it; no Fighter field. When B3-C adds it (JsFunction), a bound stage still answers. |
| world.stage.damp | physics/ranged.js:891 | IStage.Damp; unbound, null (no source stage sets one, no record holds one). |

## For PARITY (the owner's eye)

- **Words fixed at 'en' in the simulation** (PLAN-B3 risk 5; delegated 2026-12-11): t, pick and tname in Game/Words run in the source's
  default language; the sim's toasts, comrades' cries, the Last Gate's share line and poster words are English, as the source writes them
  before any setLang. The Chinese is the UI layer's (D40, D48). WordsTables.g.cs carries the English of the 35 keys the modes ask for
  (gen-words.mjs scans their t() calls); tname's NAMES_ZH, kit-tail and personal-name readings are never reached in 'en' and are not ported.

## For the owners of other files

- Tests/OverdraftTests.cs:13 lists reviveFighter among its deferred cases: test/overdraft.test.js:352 is now
  Tests/Level/ReviveTests.RevivingAFighterKeepsThePlayerFlagANewFighterHasNone.
- Physics/Worlds.cs:205 `works.Relief != null` tests a bool (always true); ReliefAt returns 0 without relief, so nothing differs. Worlds.cs is
  this lane's one edit, but only to visibility: left as it is, reported (findings/b3-s.md).

## The census: one JS object it types as two classes

| Field path | Change (unity/Tools~/shape-overrides.mjs, then gen-shape.mjs) | Why | Until then |
|---|---|---|---|
| world.stage.level.checkpoint.gear.inputs | type it BodyInputs (it is `structuredClone(me.body.inputs)`, checkpoints.js:25), not the census' own `Inputs`/`InputsOutfit` (World.Fields.g.cs:3110) | checkpoints.js:132 and :171 hand the checkpoint's own `gear.inputs` to reviveFighter, so after a respawn the player's `body.inputs.outfit` IS the checkpoint's: one row, and the codec refuses it ("snapshot: world.stage.level.checkpoint.gear.inputs.outfit: row 7 is a BodyOutfit here and a InputsOutfit where it was first met") | ReviveGoldenTests.Unloadable lists respawn's calls 1 and 2 (their records hold that sharing), unchecked; the entry fails once the records load, to be taken out |

## The goldens hold the calls by value (PARITY D16)

ReviveGoldenTests holds each call's record after it by value (Tests/Level/RecordValues.cs, the probe's `afterValue`): every key in its
order and every number's bits, the rows below unfolded. Which places share one object is held by the sha256 only where the C# can share as
the JS does: a reload separates gear's memo sub-objects (NO_PROTECTION, NO_HELMET) from the memo (D16), so a body built after a load shares
none with the loaded bodies, and a call's inputs, loaded from a record of their own, share nothing with the world they came from. For the
owner's eye with D16: such a sharing is never compared by reference in src (D16's own reason), so no value moves.
