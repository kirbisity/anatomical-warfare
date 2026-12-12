# Needs: B-CEN (the census gaps and named stops that block the kept modes)

What B-CEN closed, which rows of other lanes' needs files that answers, and what it leaves for others. No file B5t changed was touched
(B5t's two commits, c34b5ec1 and 7b09cc25: Game/Control's Act, Attack, Charge, ControlOrders, HostRecording, SimGenerals,
BattleGeneralFns.Arm; B-CEN's ControlPlay.cs and SimStep.cs edits are outside them).

## Rows of other needs files this answers (for the lead to strike)

| File | Row | Now |
|---|---|---|
| b6d.md | RandomArmy.RankMan's `doctrine` NotPorted; SetupsRollTests' pyramid at four seeds; custombattle.test.js's saved-setup case; LevelPlain.Json of a man made in code | BodyInputs declares `doctrine` and `saved` (gen-body.mjs); Body/BodyInputsJson.cs writes a man as JSON.stringify does; the four run |
| b3-s.md | Physics/Fighters.cs ParticleRadii `internal` | done; Physics/RevivePending.cs removed, Revive.cs calls it |
| c8d.md | `fighter.couched` as `{ backUntil }` | Couching (shape-overrides ADDED, PLACE_TYPES: `couched` a JsValue); AiFns.CouchedCharge ported; CouchedChargeTests |
| c8f.md | an edge's `punch.finisher` | PunchFinisher's `body` and `drive` optional (LATER); FinisherPending.cs removed; FinisherEdgeTests |
| c8k.md | the pod's `spot`; a volley made fresh; keepDoctrine; worthOf's kitLevel | Pod.Spot, DoctrineVolley.rank `double?` and count optional (overrides); DoctrineFns.KeepDoctrine ported; World.KitLevel; DoctrinePodsTests |

## The two stops the lead met on X1's trajectories (81dd35b9; X1 not merged, BattleWhole not run here)

| Battle | Stop | Now |
|---|---|---|
| corpus-scenario-pavia, step 1380 | ai.js:3039 couchedCharge's `couched = { backUntil }` | AiFns.CouchedCharge ported (above); CouchedChargeTests.ARiderWithHisManInsideHisPointBacksOffUnderTheSameWhile is the rider's path |
| corpus-scenario-wokou, step 1235 | physics.js:820 drawForFinisher with `offWeapon` null | Keep.OffWeapon a JsValue (Weapon, null or undefined: shape-overrides PLACE_TYPES); Hands.KeptOffWeapon and RestoreAfterFinisher keep null apart from undefined; FinisherDrawTests |

## Left for others

1. **A loaded world has no kitLevel.** `World.KitLevel` (createWorld keeps WorldOptions.KitLevel; doctrine.js:177 worthOf reads it) is
   `[NotInSnapshot]`. A world read back from a save or a probe has none, and worthOf of a man whose `docWorth` is not yet kept stops
   (NotPorted, naming WorldContent.Given). The lane that loads saves should set it from WorldContent, as it sets Memo and Engine.
2. **An edge's `punch.finisher` writes its keys in the declaration's order** (`lean, depth, blunt, gap, zone`) where the source's literal
   writes `gap, zone, blunt, lean, depth` (finisher.js:632). PunchFinisher is not key-logged and gen-shape's ADDED_KEY_ORDERS is by a
   kind's value only. No reader depends on the order; only a save's text differs. A by-shape added order would be gen-shape work.
3. **shape-overrides NAMES `'world.stage': 'Stage'`** was needed to regenerate at all: B3-S's Engine/Stage.Hooks.cs declares
   `partial class Stage`, so the generator reserved the name and called the class WorldStage. Noted in the override.
4. **A saved man's object faceShape or pistol.** BodyInputsClone and BodyInputsJson now copy and write a JsValue key holding a plain
   object or array (structuredClone's and JSON.stringify's rules). The tables' reader (gen-body's `TableRead.Value` with no object
   reader) still refuses one in JSON (FormatException). The source only ever puts a name or null there, so nothing is lost.
5. **Content's `DetailLoad` class is now `DetailLoadModel`** (Content/Detail/DetailLoad.cs, B6b's): the census' `World.DetailLoad` (the
   world's own `detailLoad`) shares its name, and EngineArchitectureTests lets the engine name no Content type.
6. **Not B-CEN's (story, on hold):** `checkpoint.gear.inputs` and `fighter.ease`, left as they are.
