# Census needs: slice C8d (the feet: ai.js 1519-1739, 2381-2457, 2482-2982, 3012-3078, 4066-4119, 4410-4542)

Keys the feet's functions read or write that no generated engine type holds (D19). The C# reads each as absent (a named stand-in in
Core/AI/AiFns.FeetPending.cs) or throws `NotPortedException` where the source writes it. Tripwire:
AiFeetGoldenTests.TheCensusHasNoneOfTheKeysTheFeetStandInForOrStopAt fails once the census declares any of them.

| Field path | Source line | JS shape seen | C# now |
|---|---|---|---|
| world.fighters[].body.inputs.relentless | ai.js:3942 relentless (read by cadenceStep, catchBreath, nextGap, and decide); levelmode/presets.js:184, :200 | true (a level's boss) | AiFns.Relentless (FeetPending, the C8b6 function's placeholder): absent, false. A6b brings the field; C8b6 owns the function |
| world.fighters[].aiUnpinned | ai.js:2859 pressOn writes (a relentless man stepping out from a wall) | number (world time) | NotPorted at the write (AiFns.PressOn); unreachable while relentless reads false |
| world.fighters[].couched as `{ backUntil }` | ai.js:3039 couchedCharge `fighter.couched ??= { backUntil }`, :3041 reads it | object `{ backUntil: number }`, or the strings 'striking', 'done' | Fighter.Couched is a string: NotPorted at the `??=` (AiFns.CouchedCharge). Needs a union (JsValue, or an object with a mode) |
