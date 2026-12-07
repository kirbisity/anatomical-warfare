# Census needs: slice C8k (B5's part of decide on foot: command.js 1034-1176, doctrine.js 433-515 and 685-909)

Keys the orders' and the pods' functions read or write that no generated engine type holds on the base (fd5b495b) (D19). The C# reads each
as absent or throws `NotPortedException` where the source needs it. Tripwires: AiOrdersGoldenTests.TheCensusHasNoneOfTheKeysTheOrdersStandInForOrStopAt
(and AiStandInTests for world.commands, world.groupCommands, inputs.pod, inputs.doctrine).

| Field path | Source line | JS shape | C# now |
|---|---|---|---|
| world.commands[corner], world.groupCommands[corner][group] | command.js:312-362 giveOrder, standingHold; :648 giveFinalCharge; read by orderFor :941 | `{ kind, by, at, dir, since, serial, group }` and by kind `anchor`, `places` (id -> [x, z]), `offset`, `base`, `final`, `giver`, `shootWithin`, `engage`, `leash` | C8b6's CommandsOf / GroupCommandsOf read absent; orderFor finds no order; CommandFns.OrderedFocus and ObeyOrder return on their first line and throw past it (command.js:1035, :1078). A record holding either key is refused by the codec |
| world.fighters[].order | command.js:950 orderFor writes; orderedFocus, obeyOrder, orderKeepsPlace read | `{ serial, spot: [x, z], ranks: bool, target: id or null, retargetAt: number (-Infinity), halted: bool, joined: [x, z] or null }` | no field: orderedFocus/obeyOrder past orderFor are not written; placeFor (:1114) not written (its argument is the order) |
| world.fighters[].pod.spot | doctrine.js:756 fileBehindPikes, :796-830 lineMove write; :766, :837 read | `[x, z]`, or null (written null on the push) | DoctrineFns.PodSpotOf reads absent; SetPodKey throws at each write |
| world.fighters[].pod.retargetAt | doctrine.js:449, :472 doctrineFocus (gamma, epsilonHorse riders) | number (world time) | DoctrineFns.PodRetargetAtOf reads absent (0 by the source's `?? 0`); SetPodKey throws at the write |
| world.doctrineVolley[corner] made fresh | doctrine.js:713 doctrineHoldsFire `??= { opened: -Infinity, rank: null }` | `rank` null and no `count` until the first volley opens | DoctrineVolley's Rank and Count are doubles (the census saw them opened only): NotPorted where a fresh one is made |
| world.fighters[].pod.contactSince, .backUntil written null | doctrine.js:880 betaFallsBack (`contactSince = foes ? ... : null`), :886 | null on a pod that may not have the key yet | Pod has no key log: a new Pod (or one loaded without the key) saves no key for a null where the JS has `contactSince: null`. Needs Pod key-logged (E4b) or JsValue fields |
