# B5s needs (for the lead to route)

1. **B6d: fold in Scenarios.LegionPending.cs.** `Content/Scenarios/Scenarios.LegionPending.cs` is a C8-pattern placeholder in B6d's
   folder. It reaches the private `LegionSides` (scenarios.js:33 legionSides, an export) for command.test.js's `legion()`. Once
   Scenarios.Casts.cs makes LegionSides public, delete the file and rename the call in Tests/CommandSourceTests.cs
   (`Levels.LegionSidesOf` becomes `Levels.LegionSides`).
2. **B6d: un-ignore 19 battlegeneral cases.** When custombattle.js settleBattle and customSetup and sim.js:57 customLevel land, the 19
   cases in Tests/BattleGeneralSourceTests.cs marked `waits on B6d's custombattle` are ready to run. Fill in their two placeholders,
   `CustomBattle` (battlegeneral.test.js:23) and `GarrisonBattle` (:136).
   - Two of them (:303 and :465, the replays) also need a Game home for sim.js createRecorder and replayRecording of a BoutSetup.
     Today the C# replays only a session's file, in Tests/SessionRecording.cs.
   - The honest tally (review-b5s.md 4): of the 23 source cases here, 1 runs (guardCount); 3 skip on content; 19 are Ignored and have
     never run. Beside them, the three hand-off cases also run on command.test.js's legion() (LegionHandOffField), and :244's second
     half (armGenerals on a plain agincourt world) is its own case, skipped on agincourt's cast till B6a lands it.
3. **B4c (LiveHost's owner): B5s wrote into its files tonight.**
   - The setup start (livesim.mjs:116-128 boutOf's setup branch) is in LiveHost.Bout.cs, with Game/Host/LiveSetup.cs.
   - LiveHostData has a lazy `Levels` (Scenarios).
   - The recording's setup for a setup start is the start's own JSON (LiveHost.Packets.cs Finish).
4. **The census: GroupCommand is key-logged.** It is now a hand partial in Engine/JsKeyLog.cs, and shape-overrides.mjs NAMES maps
   `world.groupCommands<>` to it. A census re-record keeps the class name through that entry.
5. **Content the command and battlegeneral cases wait on.** These are skipped by OrdersTool.MadeOrWaits until the content holds them:
   - level casts: wokou and agincourt (B6a);
   - place lies: plain, catalaunian and town (unity/Tools~/gen-placelie.mjs PLACES).
   Twelve command cases and four battlegeneral ones run with no edit once they land.
   - The Catalaunian Plains' lie is the exact blocker of command.test.js:85 'Advance' (orderBattle('legion'): scenarioWorld's place,
     `PLACE_ENV.catalaunian's lie: not generated`). The advance's pace is pinned meanwhile on legion() by Tests/MarchGoldenTests.cs
     (Tools~/golden/march.mjs: To me, Advance and Fall back, every tick's offset and anchor by bits).
6. **Two command.test.js cases fail in the source at 515af919, and the C# fails them the same way.** Both are Ignored with the
   JS's numbers:
   - 'Hold fire': shots(true) is 5: red's bowmen threw 0, 1, 3, 1, 0, each holdFire true (shots(false): 6, 7, 6, 6, 3). The C#'s
     split is pinned to the JS's by CommandSourceTests.HoldFireTheCSharpThrowsAsTheJsDoesManByMan;
   - 'the general played stands in the middle': 2.45 m from the middle against a nearest man at 0.85 m.
   A ruling is needed on whether the source tests or the behaviour is wrong (findings/b5s.md).
7. **B5r's I3, still open in part (review-b5s.md).**
   - The mounted player's charge: control.js:950 chargeOrder past the rider's first line, :973 autoCharge, :1564 a charge ended and
     :1609 chargeAt, with riding.js saddleBlowAt (:392), closeIn (:425), closeOnHim (:454), chargeAt (:1029) and blowInPassing (:1118).
     B5s ports it this round (see its report for how far it got).
   - The doctrine and census stops (doctrine.js worthOf and podOf for a side of pods at keepDoctrine, CommandFns.Keep.cs:140;
     doctrineVolley, pod.spot, gammaPrey): not started, no lane holds them.
