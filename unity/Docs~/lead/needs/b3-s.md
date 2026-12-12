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
mode. A stage with no hooks bound is refused by every read the same way, a NotPortedException naming `StageHooks.BindHooks` (the lead,
2026-12-12); it never runs as if it had none. A Game-side binder (the host's load, LevelStage's maker, the harnesses that load level
records) is B3-A3's and the host's to write. **For B3-A3:** a bound stage is asked for rout and escape only where it holds them, as the
source's `world.stage?.rout?.(...)`, so LevelStage's maker sets `Stage.Rout` and `Stage.Escape` to `JsFunction.Held` (a load does already).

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
| world.stage.damp | physics/ranged.js:891 | IStage.Damp; asked of a bound stage only (unbound: NotPorted, as every read). No source stage sets one, no record holds one. |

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

## The goldens: by value, then by sharing with a named allow-list (PARITY D16)

ReviveGoldenTests holds each call's record after it by value (Tests/Level/RecordValues.cs, the probe's `afterValue`: every key in its order
and every number's bits, the rows below unfolded), then its sharing: the record's bytes where the C# shares as the JS does, else its
aliases (a reference to a row met before, `<path> -> <first path>`; the probe's `afterShared`), every alias held but these:

| Let go | Source | Why |
|---|---|---|
| NO_PROTECTION's `bullet` (`{ head: 0, torso: 0, limb: 0 }`), at `.protection.bullet` | outfits.js:38 (gearTraits' `{ ...NO_PROTECTION, ...spec.protection }`) | D16: a reload separates the module's object; a body built after a load holds the memo's, the loaded bodies their copy |
| NO_HELMET (`{ mass: 0, padding: 0, curve: 0 }`), at `.gear.helmet` | outfits.js:4308 | D16, as above |
| GAITS, at `.mount.gaits` | physics/mounted.js:67 (createHorse :136 `breed.gaits ?? GAITS`) | D16's kind: a module constant handed out by reference; a horse made after a load holds the Tables', the loaded horses their copy |
| the call's inputs' objects the JS run shares with its world, by identity (the probe's `inputsShared`) | duel's reclothe: level.js:332's `{ ...inputs, outfit }` (look, accessories); loot: look; guards: outfit.badge / crest; respawn: the inputs themselves (checkpoints.js:132) | the inputs load from a record of their own, which cannot hold a sharing with the world (a harness limit, not the port's) |

Any other sharing difference fails. Of the 17 calls: 15 checked, 5 equal by bytes, 10 by value and by sharing so; respawn's calls 1-2
are unloadable (the census row above).

## Respawn's level men: what is checked without them

Respawn's calls 1-2 (the level men, `reviveWorld`) stay unchecked until the census retype above (the lead's, at landing; a re-record may
follow, D34). Their kept keys are checked elsewhere: `dormant: true` on the Last Gate's wakes (ReviveGoldenTests, by value and sharing),
and a post (`spawn`, an object) with `dormant` on a C# world's man, kept by reference in createFighter's literal places, without the codec
(ReviveTests.ALevelMansPostAndSleepAreKeptInTheLiteralsPlaces).

## Words outside the modes' table

`GameWords.T` refuses any key outside WordsTables.g.cs's 35 (NotPortedException naming words.js:30 and the key; the lead, 2026-12-12):
the source gives UI's text for such a key, or the key itself where UI has none, and neither is ported. A mode that asks another key needs
it added to gen-words.mjs's scan (MODE_FILES): battletally.js, custombattle.js and roster.js import words.js and are not scanned yet.

## For B3-A3 (its run)

- test/fleescream.test.js:55 (and :64): flightScreamSeconds' bounds inside a level run (a man fleeing under awareness.js; the female take
  within 20% of 2.44 s). Their run is B3-A3's; the seconds themselves are held by CryVoiceTests against the JS by bits.

## Worlds.cs: what is widened, and why

`Riding`, `OnOpenGround` and `WornProps` are internal, for Revive.cs. `SpacedRoom` and `PlaceWings` are public with `RoomScale`, as the
source exports them, for lane B6d's muster (muster.js:219 drawUp's 'level' order, :278 its riders; the lead, 2026-12-12):
- `SpacedRoom(t, team, order, arena, front, riding)`: physics.js:2553, taking the caller's `riding` (createWorld passes Riding; muster
  passes `musterRides`).
- `PlaceWings(t, riders, sign, wings, footFront, footWidth, arena, place, horseLength = 0, horseWidth = 0, held = null)`: formation.js:539
  over plain riders, `place(index, x, z)`, then `held(index, side)` for the source's `rider.wing = { held: true, side }` (drawUp's marks
  are never read). createWorld's `List<Fighter>` form is a thin internal caller of it.

B6d's pending bodies (Content/Setups/MusterPhysicsPending.cs) become `Worlds.SpacedRoom(t, team, order, arena, front, riding)` (no memo;
RoomScale's Across and Deep for the tuple) and `Worlds.PlaceWings(t, riders, sign, wings, footFront, footWidth, arena, place)`.
WorldsReachTests holds both against the JS by bits; World0ParityTests' committed fights hold createWorld's calls.
