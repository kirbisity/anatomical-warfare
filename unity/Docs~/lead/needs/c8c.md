# Census needs: slice C8c (the mind: src/ai.js 2321-2364, 3191-3483, 3718-4065)

Keys the mind's source reads that the generated types lack. Until generated, the C# reads each as the source's absent value
(D19: Core/AI/AiFns.Mind.cs `VerdictOf`, `VerdictPendingOf`), and `Sim/Tests/AiMindGoldenTests.TheCensusHasNoneOfTheKeysTheMindStandsInFor`
fails once the census gains one.

| Field path | Source line | JS shape seen |
|---|---|---|
| world.verdict | ai.js:3226 sideBeaten (`world.verdict ?? world.verdictPending`, then `call.winner`); written by battleend.js:199 (the final call of a battle) | object `{ winner, loser, how, time }` (winner a corner, or none for a draw). Never in a census fight (no census battle runs to its call). C# reads absent: no side beaten. |
| world.verdictPending | ai.js:3226 sideBeaten; written by battleend.js:244 (a defeat set, not yet confirmed; null again at :198, :234) | object `{ winner, loser, how, time }`, or null. Never in a census fight. C# reads absent. |
| world.finalCharge | finalcharge.js:59 finalChargeNerve, called by ai.js:3976 feelFear (`world.finalCharge?.[corner]`: `{ at }` per side); written by command.js:662-663 giveFinalCharge (a side's last charge) | object by corner, each `{ at, by, auto, serial }`. Never in a census fight. Not read by the C# yet: finalChargeNerve is in no think lane (B5, the army's AI), a placeholder (AiFns.MindPending.FinalChargeNerve) that throws. With the key absent it returns 1. |
