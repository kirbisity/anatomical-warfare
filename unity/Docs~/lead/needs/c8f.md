# Census needs: slice C8f (the finisher: finisher.js's unported rest)

Keys and shapes the source writes that the generated types cannot hold. Each is reached only by the played man's execution (control.js,
B1: startExecution and an execution's updateFinisher), which no census fight has, so the census never saw them. Until each is generated,
C8f stands in for it by name (THINK-COMMON rule 8, D19), and `AiFinisherGoldenTests.TheCensusHasNoOrderPickupNorStruck` fails the day a
field binds one.

| Field path | Source line | JS shape | Stand-in |
|---|---|---|---|
| world.fighters[].orderPickup | finisher.js:462 (startExecution: `= null`); control.js:1465, :1508, :1522; levelmode/loot.js:61, checkpoints.js:169 | a debris id or null | `FinisherPending.ClearOrderPickup` does nothing (the key is added with null in the source; the record after an execution's start lacks it) |
| world.fighters[].finisher.struck | finisher.js:772, :780 (read), :781 (`= true`) | true, an execution's blow home | `FinisherPending.Struck` reads it as absent (false); `SetStruck` throws NotPorted (read as absent again, the blow's event would repeat each step) |
| world.fighters[].punch.finisher (an edge's) | finisher.js:632 executionProfile, :759 | `{ gap, zone, blunt: 1, lean: 0, depth: 0 }` (no body, no drive) | `FinisherPending.PunchFinisherOf` throws NotPorted for it (PunchFinisher's body and drive are numbers) |
| world.fighters[].finisher (an execution's) | finisher.js:464 | the literal without `spare` and without `lastAim` until updateFinisher | none: a Finisher made in C# is saved with `spare: null` and `lastAim: null` (Finisher has no key log) |
| world.fighters[].finisher (a ground finisher's, before its first update) | finisher.js:598 | no `lastAim` key until updateFinisher (:708); `place: {}` where no plan | none: saved with `lastAim: null`, and `place: { along: null }` where the source has `{}`; a record taken between startFinisher and updateFinisher (inside decide, ai.js:4677) differs by these keys |
| world.fighters[].punch.spec (a punch thrown in C#) | finisher.js:758 throwPunch (physics.js); any C# ThrowPunch | MOVES' entry, inline with its own keys (moves.js is no table module of the records) | none: the C# punch holds the Tables' MoveSpec, which holds no key log, so the codec writes every field of the class in its order (`dip: null`, ...); AiFinisherWaiting.Spec lists the two updateFinisher rows that throw the thrust (every other difference by value checked to be none) |
