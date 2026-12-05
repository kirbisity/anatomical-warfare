# Census needs: slice C7.3a (roots, timers, feet; gait.js, footing.js, heat.js)

Keys C7.3a's code reads or writes that the generated types (84892947) lack, or hold as JsValue. Until generated, C7.3a reaches them
through Physics/RootsFeetPlaceholders.cs: a key the census never saw is read as absent (falsy: no loaded state can hold it, the codec
throws on an unbound key), and a write of one throws `NotPortedException(... "(census: never seen)")` via `CensusGap`. Mixed JsValue
fields are read with Physics/JsValueRead.cs (truthiness; a number, else NotPorted).

| Field path | Source line | JS shape |
|---|---|---|
| world.fighters[].jump | physics.js:4695 (set), :4785 (`= null`), read :4160-5060, :5096-5112, :5313 | `{ phase: 'crouch'/'air'/'land', t, model: { v, height, flight, force, push, cost, can, blocked }, base: number or undefined (fighter.lift), standing, depth, crouch, from, apex (-Infinity at first), takeoff, ground, landing: null or jumpLanding's result, bumped: bool, away: [x, z] or null, up, over: id or undefined }`. C# today: Feet.cs JumpState (JumpTry for model) held as JsValue.OfObject; a loaded untyped object throws. |
| world.fighters[].landBruise | physics.js:5001 (`??= { l: 0, r: 0 }`), :4770-4778 (healLandBruise; `= undefined` when healed) | `{ l: number, r: number }` (C#: Sided<double> in the JsValue) |
| world.fighters[].jumpReadyAt | physics.js:4992 (set), jump.js:118 (read) | number (s) |
| world.fighters[].jumpLandedAt | physics.js:4993 (set) | number (s) |
| world.fighters[].kneel | physics.js:3861 onKnees (C7.3b), read by C7.3a at :4418, :4610, :5313, :5462 | truthy while kneeling |
| world.fighters[].wading.jump | physics/jump.js:51 | number (a share of the jump), else absent |
| world.fighters[].pain | physics.js:6375-6377 (`pain.t += dt`; `= null`) | `{ t: number, ... }` (whip.js sets it) |
| world.fighters[].brokenOpen | physics.js:6396-6397 | number (s), counted down |
| world.fighters[].diveRoll | physics.js:6446 (`= null` when not rising), :6485 | diveroll.js's roll object (C7.5a filed it) |
| world.fighters[].walking | physics.js:5492 | truthy (a walking man's legs at full quickness) |
| world.fighters[].intent.check | physics.js:4160 | truthy (the left foot lifted to check a kick) |
| world.fighters[].mired.byWater | physics.js:5572 | truthy |
| world.fighters[].spawn.pen | physics.js:5606 (keepToPen :5693) | `{ at: [x, z], size: [x, z] }` (level mode); fighter.spawn is a JsValue seen only undefined |
| world.fighters[].mount.spec.legs | physics.js:4657, :4675 | a robot dog's legs (robotdogs.js); the census's horse Spec has no `legs` |
| world.fighters[].defence.kind | physics.js:4751 (set), :5560 (read) | 'aside' / 'back' / 'duck' / 'hop' (an evade's) |
| world.fighters[].defence.from, .cover | physics.js:4751 | id or null; undefined |
| world.ear | physics.js:4205, :4960, :5216 | the audio listener (truthiness only) |
| world.stage | physics.js:5451, :5852 | level mode's stage (truthiness only) |
| world.events[] kind 'trodden', key `kicked` | physics.js:4289 | `{ time, kind: 'trodden', attacker, defender, part, impulse, kicked: true, harmed, fell, effects }` |
| world.events[] kind 'jump', key `leap` | physics.js:4707 | `{ time, kind: 'jump', fighter, height, leap: id or undefined, effects }` (undefined written as a key) |
| world.events[] kind 'evade', key `how` | physics.js:4757 | `{ time, kind: 'evade', fighter, how: string, from: id or null, effects }` (`from` here is an id, not the number[3] the census typed) |
| world.events[] kind 'land', key `ratio` | physics.js:5012, :5018 | `{ time, kind: 'land', fighter, speed, ratio: number, height, effects }` |
