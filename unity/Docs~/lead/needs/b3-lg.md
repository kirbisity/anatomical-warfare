# B3-LG needs (WIP: Last Stand Squad on hold, 2026-12-12)

The owner put Last Stand Squad on hold mid-slice. Nothing of B3-LG is in the compiled tree. The sources written so far are in
`b3-lg-wip/`, beside this file. That folder is outside every compile glob and Unity ignores it (`~`). They have **never been compiled or
tested**. Each file goes back to `unity/Assets/Hacs/Sim/Core/Game/LastGate/` and needs a fresh `.meta`.

| File | What it ports | State |
|---|---|---|
| `LastGateFoes.cs` | lastgate.js:131-148, :163-264, :293-362: the heroes, the companions, the androids, lastGateRebel, LAST_GATE_FOES, lastGateFoe, lgEnemy | written, unchecked |
| `LastGateRun.cs` | :400 createLastGate, :450 lastGateArena, :487-657 lg*, :663 lgStream, :678 stepLastGate, :765 lgHoldFormation, :782 drainLastGate, :796 lastGateResult | written, unchecked; its key-log writes are logged |
| `LastGateBoard.cs` | :810-905: the board (compare, rank, key, createLastGateBoard over an `ILastGateStorage`), the share line, the poster words, foe names, an ICU-root `localeCompare` (LastGateCollate) | written, unchecked |
| `Squad.cs` | squad.js, all of it (lastStandLevel as a ScenarioLevel) | written, unchecked |
| `LastGatePending.cs` | the seams below | written, unchecked |

Not started: the tests in `Tests/LastGate/`, the runs-to-end bench, the mutation job and the `.meta` files.

## Needs found (for whoever resumes)

| File (lane) | Change | Why | Until then |
|---|---|---|---|
| Game/SimStep.cs:264 | `if (world.LastGate != null) LastGatePending.StepLastGate(k.LastGate, world, dt, played);` in place of the NotPortedException | sim.js:260 | the throw stays |
| Game/Control/ControlPlay.cs | a `LastGateRun LastGate` member, set by the host that made the Last Gate world | the step needs the run's men and stream | `LastGatePending.StepLastGate` throws NotPorted when it is given none |
| Engine LastGate (World.Fields.g.cs partial) | `[NotInSnapshot] public Rng Stream` | lastgate.js:403: the run's own `random` | a ConditionalWeakTable held by LastGateRun |
| BodyInputs (gen-body) | the `endlessAmmo` key | lastgate.js:223, the Mongol hero | `LastGatePending.KeepAmmo` sets `body.gear.endlessAmmo` after createWorld. Only ranged.js:463 reads it; Props.cs carries it across a helmet swap |
| RosterCards (gen-roster) | STARS and starsOf | squad.js `stars` | `LastGatePending.StarsOf` (bands 5, 20, 60, 150) |
