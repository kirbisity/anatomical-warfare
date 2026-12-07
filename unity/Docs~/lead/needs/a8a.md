# Census needs: slice A8a (the step's frame, and the swaps whose targets were merged)

Keys a swap put on the step's path that the generated types lack (D19). A8a made no new stand-in: each is read where its port reads it,
as the source's absent value, and each already has its tripwire, which fails once the census gains the key. For A6 (E4c).

| Field path | Source line | Now reached through | Read as | Tripwire |
|---|---|---|---|---|
| world.fighters[].kneel | physics.js:3861 onKnees (a scene's kneel, levelmode/ending.js) | RootsFeetPlaceholders.OnKnees (Balance.CheckBalance, Feet, Roots.MoveRoot) and SolverPending.OnKnees (Motors.StandingTargetInto): the aftermath and every substep's integrate | absent (Intent.Poses.cs KneelOf: null) | IntentStandInTests (`kneel` not a Fighter key) |
| world.fighters[].lowStrike | physics.js:3861 onKnees, :3869 stoopPose (lowstrike.js) | the same two | an untyped JsValue: absent is the source's false; present throws NotPorted (Intent.Poses.cs LowStrikeOf) | IntentStandInTests.OnKneesReadsTheFinishersKneelAndAnAbsentLowStrike (a present one throws) |
| world.fighters[].body.inputs.gloves | outfits.js:4544 glovedFists (`!== undefined`) | Contacts.Pending.GlovedFists, WoundsPending.GlovedFists (Outfits.GlovedFists over BodyInputs as IOutfitInputs) | undefined (the kit's gloves decide) | BodyGoldenTests.TheKnownGapsInBodyInputsAreStillGaps (LackedKeys `gloves`; needs/c6b3.md) |
| world.fighters[].body.inputs.faction | outfits.js:3746 factionOf, read by outfitOf | Artillery.OutfitKindOf, TableDuel.OutfitKindOf, Flame.OutfitSpecExtraMass (Outfits.OutfitOf) | null (by what he wears) | BodyGoldenTests.TheKnownGapsInBodyInputsAreStillGaps (LackedKeys `faction`; needs/c6b3.md) |
