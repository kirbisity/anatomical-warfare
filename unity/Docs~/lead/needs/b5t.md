# B5t needs (for the lead to route)

B5t ported the mounted player's charge (control.js chargeOrder, autoCharge, a charge ended, chargeAt; riding.js saddleBlowAt, closeIn,
closeOnHim, chargeAt, blowInPassing) and addGuards through B3-S's joinWorld. Tests are behaviour tests (D54): no new JS probe, no new golden.

1. **Goldens moved by this change: none.** `late` is a new, optional key of a recorded charge (HostRecording.Charge writes it only where
   chargeAt set it), and no recorded session holds a charge. No golden or key log was re-recorded.
2. **keylog-scan --check fails on a row that came with B3-S's cf0d5e8d, not from this lane:** `NEW Physics/Revive.cs:87 Heat.kit (nullish, no log,
   null) in Reclothe: fighter.Heat.Kit = null [physics.js:2200]`. 247 rows against a baseline of 246. B3-S (Revive.cs) owns the verdict row.
3. **The fight page's lane: fightui/target.js fightUiChargePick** (ridereach.test.js:253, "a tap from the saddle on an enemy far off picks the one it
   lands on"). Not ported; RiderChargeSourceTests holds the case as Inconclusive. test/chargefeel.test.js (the charge's feel on the screen) is the
   graphics lane's.
4. **B6d: randomarmy.js guardRetainer.** addGuards takes it as a delegate (`retainer`, BattleGeneralFns.ArmGenerals's last parameter). SimGenerals
   throws NotPorted when a level is `custom` (SimSetup's `Custom` is false until custombattle.js customLevel lands), naming guardRetainer: the call
   must be given the retainer then. The 19 BattleGeneralSourceTests cases stay Ignored on B6d's custombattle.
5. **Doctrine stops (needs/b5s.md 7): not ported, off this code path and not small.** Exact lines:
   - CommandFns.Keep.cs:140, doctrine.js:187-:400s keepDoctrine for a side of pods (the picture of the field: mid, foe, axis, reserve, prizes,
     worn, pinned, shot, gun, bow, horse, foot, hold);
   - DoctrineFns.Ride.cs:43 podOf (doctrine.js:136), :62 worthOf (doctrine.js:176: armycost kitLevel, not kept on the world), :145 gammaPrey (doctrine.js:398);
   - DoctrineFns.Move.cs:228 doctrineHoldsFire (doctrine.js:713, world.doctrineVolley), :381 lineMove (doctrine.js:837, pod.spot at :752).
   `doctrine` as a BodyInputs key stays the lead's census (not added to gen-body.mjs).
