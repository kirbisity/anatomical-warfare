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
3. **B4c (LiveHost's owner): B5s wrote into its files tonight.**
   - The setup start (livesim.mjs:116-128 boutOf's setup branch) is in LiveHost.Bout.cs, with Game/Host/LiveSetup.cs.
   - LiveHostData has a lazy `Levels` (Scenarios).
   - The recording's setup for a setup start is the start's own JSON (LiveHost.Packets.cs Finish).
4. **The census: GroupCommand is key-logged.** It is now a hand partial in Engine/JsKeyLog.cs, and shape-overrides.mjs NAMES maps
   `world.groupCommands<>` to it. A census re-record keeps the class name through that entry.
5. **Content the command and battlegeneral cases wait on.** These are skipped by OrdersTool.MadeOrWaits until the content holds them:
   - level casts: wokou and agincourt (B6a);
   - place lies: plain, catalaunian and town (unity/Tools~/gen-placelie.mjs PLACES).
   Twelve command cases and three battlegeneral ones run with no edit once they land.
6. **Two command.test.js cases fail in the source at 515af919, and the C# fails them the same way.** Both are Ignored with the
   JS's numbers:
   - 'Hold fire': shots(true) is 5;
   - 'the general played stands in the middle': 2.45 m from the middle against a nearest man at 0.85 m.
   A ruling is needed on whether the source tests or the behaviour is wrong (findings/b5s.md).
