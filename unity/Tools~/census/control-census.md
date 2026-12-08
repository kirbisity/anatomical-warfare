# Player control's list: the four control files, declaration by declaration

Made by control-census.mjs (this folder) from src/ and the C# port (Core/Game/Control; lowstrike.js's in Core/AI/LowStrikeFns.cs). Verdict: "free", everything it reaches through the four files is ported in the core; "step", free but it reaches the step (perform, throwPunch); otherwise what it waits on. C#: the file of the port (its `// ---- file.js:line name` header), a generated table, a placeholder (its header names NotPortedException: it throws with the owner's name), or not ported.

## src/runsteer.js

| line | name | kind | references | verdict | C# |
|---|---|---|---|---|---|
| 11 | RUN_STEER | table | - | free | RunSteerTables.g.cs (generated) |
| 57 | wrapSteer | function | - | free | RunSteerFns.cs |
| 58 | smoothStep | function | - | free | RunSteerFns.cs |
| 62 | rotateWay | function | - | free | RunSteerFns.cs |
| 68 | wantedBend | function | RUN_STEER(), wrapSteer(), smoothStep() | free | RunSteerFns.cs |
| 106 | menBend | function | RUN_STEER() | free | RunSteerFns.cs |
| 126 | stairLine | function | WORLD, floorAt, RUN_STEER() | free | RunSteerFns.cs |
| 141 | stairBend | function | RUN_STEER(), wrapSteer(), smoothStep() | free | RunSteerFns.cs |
| 157 | runSteer | function | feelers, RUN_STEER(), rotateWay(), wantedBend(), menBend(), stairLine(), stairBend() | free | RunSteerFns.cs |

## src/control.js

| line | name | kind | references | verdict | C# |
|---|---|---|---|---|---|
| 28 | CONTROL | table | WORLD | free | ControlTables.g.cs (generated) |
| 166 | newOrders | function | - | free | ControlFns.cs |
| 176 | keyStick | function | CONTROL(), MOVE_KEYS() | free | ControlFns.cs |
| 192 | MOVE_KEYS | table | - | free | ControlTables.g.cs (generated) |
| 200 | stickPace | function | CONTROL() | free | ControlFns.cs |
| 212 | runShare | function | jogSpeed, runSpeed | free | ControlFns.cs |
| 222 | keyThrottle | function | CONTROL() | free | ControlFns.cs |
| 231 | walkPace | function | WORLD, jogSpeed, preferredWalk, CONTROL() | free | ControlFns.cs |
| 241 | holdDistance | function | STYLES, reachOf, CONTROL() | free | ControlFns.cs |
| 249 | foeNear | function | P, hostile, inFight, point | free | ControlFns.Steer.cs |
| 260 | facesFoe | function | STYLES, CONTROL(), foeNear() | free | ControlFns.Steer.cs |
| 267 | dropsAhead | function | P, point, WORLD, floorAt, pushOut, RUN_STEER | free | ControlFns.Steer.cs |
| 282 | cannotRun | function | - | free | ControlFns.cs |
| 288 | breakRun | function | - | free | ControlFns.cs |
| 298 | runStep | function | CONTROL(), cannotRun(), windedLatch() | free | ControlFns.Steer.cs |
| 307 | windedLatch | function | CONTROL() | free | ControlFns.cs |
| 314 | payRun | function | CONTROL() | free | ControlFns.cs |
| 323 | keepsRoom | function | pointRoomOf, hostile, CONTROL(), reachBetween() | free | ControlFns.Steer.cs |
| 338 | steer | function | P, point, yawRotate, runSteer, runSpeed, CONTROL(), stickPace(), runShare(), walkPace(), holdDistance(), dropsAhead(), runStep(), payRun(), keepsRoom(), rideStick() | free | ControlFns.Steer.cs |
| 418 | ridesRing | function | - | free | ControlFns.cs |
| 428 | circleStick | function | ringHeading, CONTROL() | free | ControlFns.cs |
| 454 | rideStick | function | P, point, CONTROL(), ridesRing(), circleStick() | free | ControlFns.Steer.cs |
| 498 | ATTACK_PAD | table | - | free | ControlTables.g.cs (generated) |
| 520 | clampPad | function | - | free | ControlFns.cs |
| 523 | padPlace | function | ATTACK_PAD(), clampPad() | free | ControlFns.cs |
| 543 | attackLayout | function | MOVES, STYLES, tapAttacks, ATTACK_PAD(), clampPad(), padPlace() | free | ControlFns.cs |
| 563 | attackAt | function | MOVES, ATTACK_PAD(), attackLayout() | free | ControlFns.cs |
| 585 | MOVE_NAMES | table | - | free | ControlTables.g.cs (generated) |
| 625 | moveName | function | MOVES, MOVE_NAMES(), mirrorName(), mirrorGloss() | free | ControlFns.cs |
| 640 | mirrorName | function | - | free | ControlFns.cs |
| 647 | mirrorGloss | function | blowSide | free | ControlFns.cs |
| 655 | attackWhere | function | - | free | ControlFns.cs |
| 668 | strikeOutcome | function | - | free | ControlFns.cs |
| 685 | LINE_ZONE | table | - | free | ControlFns.Attack.cs |
| 688 | limbLost | function | P | free | ControlFns.cs |
| 699 | chooseAttack | function | P, blowSide, MOVES, STYLES, moveRange, tapAttacks, point, WORLD, shootable, vec, LINE_ZONE(), limbLost(), comboAfter() | free | ControlFns.Attack.cs |
| 770 | comboAfter | function | - | free | ControlFns.cs |
| 779 | lineFor | function | P, point, reachOf, CONTROL() | free | ControlFns.cs |
| 792 | tapAround | function | P, point, yawRotate, CONTROL() | free | ControlFns.cs |
| 802 | pointAt | function | aimPoint, protectionAt, vec, BLADES, rigidAt, CONTROL() | free | ControlFns.cs |
| 819 | airAhead | function | P, point, reachOf, yawRotate | free | ControlFns.cs |
| 832 | attackMark | function | nearestAnyone, CONTROL(), reachBetween() | free | ControlFns.Attack.cs |
| 842 | chargeTarget | function | hostile, inFight, CONTROL(), reachBetween() | free | ControlFns.Attack.cs |
| 849 | lockCandidate | function | nearestAnyone, CONTROL() | free | ControlFns.Attack.cs |
| 854 | reachBetween | function | P | free | ControlFns.cs |
| 865 | finishOnAttack | function | executable, FINISHER, finishTarget, startFinisher, askExecution() | free | ControlFns.Attack.cs |
| 875 | EXECUTION_ASKED_JOULES | table | - | free | ControlFns.Attack.cs |
| 882 | askExecution | function | P, point, soundEvent, executionOffered, EXECUTION_ASKED_JOULES() | free | ControlFns.Attack.cs |
| 899 | carryOutExecution | function | FINISHER, startExecution | free | ControlFns.Attack.cs |
| 916 | lowOnAttack | function | lowTarget, startLowStrike | free | ControlFns.Attack.cs |
| 925 | swingAt | function | P, MOVES, aimPoint, hostile, opponentFor, point, throwPunch, CONTROL(), airAhead(), attackMark(), finishOnAttack(), lowOnAttack(), chargeOrder() | waits: closeIn: not ported (riding.js, C8b); saddleBlowAt: not ported (riding.js, C8b) | ControlFns.Attack.cs |
| 950 | chargeOrder | function | MOVES, hostile, closeIn, saddleBlowAt, CONTROL() | waits: closeIn: not ported (riding.js, C8b); saddleBlowAt: not ported (riding.js, C8b) | placeholder (ControlFns.Attack.cs) |
| 973 | autoCharge | function | P, STYLES, inRiderArc, hostile, point, CONTROL(), chooseAttack(), chargeOrder() | waits: closeIn: not ported (riding.js, C8b); saddleBlowAt: not ported (riding.js, C8b) | placeholder (ControlFns.Attack.cs) |
| 1007 | attack | function | MOVES, STYLES, aimPoint, hostile, manNear, throwPunch, WORLD, CONTROL(), chooseAttack(), comboAfter(), lineFor(), tapAround(), pointAt(), airAhead(), attackMark(), chargeTarget(), finishOnAttack(), askExecution(), lowOnAttack(), chargeOrder(), runStrikeWaits(), padAttack() | waits: closeIn: not ported (riding.js, C8b); saddleBlowAt: not ported (riding.js, C8b) | ControlFns.Attack.cs |
| 1070 | padReach | function | moveRange, CONTROL() | free | ControlFns.Attack.cs |
| 1079 | runStrikeWaits | function | MOVES, hostile, reachBetween(), padReach(), closingBy() | free | ControlFns.Attack.cs |
| 1094 | padAttack | function | P, blowSide, MOVES, STYLES, aimPoint, hostile, point, throwPunch, yawRotate, CONTROL(), comboAfter(), padReach(), closingBy() | step (throwPunch) | ControlFns.Attack.cs |
| 1132 | closingBy | function | P, point, yawRotate | free | ControlFns.Attack.cs |
| 1147 | continueCombo | function | throwPunch | step (throwPunch) | ControlFns.Attack.cs |
| 1156 | pressHeld | function | P, MOVES, STYLES, throwPunch, CONTROL(), askExecution() | step (throwPunch) | ControlFns.Attack.cs |
| 1173 | goPin | function | P, AI, perform, point, vec | step (perform) | ControlFns.Attack.cs |
| 1203 | evasionFor | function | chooseDefence, DEFENCES, STYLES | free | ControlFns.Act.cs |
| 1216 | defend | function | holdGuard, perform, startEvade, evasionFor() | step (perform) | ControlFns.Act.cs |
| 1239 | ACTIONS | table | - | free | ControlTables.g.cs (generated) |
| 1267 | horseAction | function | dismountReady, horseToMount | free | ControlFns.Act.cs |
| 1274 | holder | function | inFight | free | ControlFns.Act.cs |
| 1279 | looseNearby | function | P, STYLES, point, WEAPONS, handling, CONTROL() | free | ControlFns.Act.cs |
| 1302 | clinchMove | function | MOVES | free | ControlFns.cs |
| 1310 | kitStandNear | function | P, point, CONTROL() | free | ControlFns.Act.cs |
| 1320 | contextAction | function | P, bestHarmThrough, STYLES, opponentFor, point, reachOf, vec, executionOffered, finishTarget, braceWanted, canSetForHorse, CONTROL(), holdDistance(), holder(), looseNearby(), clinchMove(), kitStandNear() | free | ControlFns.Act.cs |
| 1362 | playerCrawl | function | legBroken, retryFromKnees, startCrawl | free | ControlFns.Act.cs |
| 1382 | toggleCrawl | function | dropAndRoll, playerCrawl() | free | ControlFns.Act.cs |
| 1392 | crawlReady | function | legBroken | free | ControlFns.Act.cs |
| 1403 | steepUnder | function | P, point, WORLD, floorAt, CONTROL() | free | ControlFns.Act.cs |
| 1420 | doAction | function | P, MOVES, STYLES, dropWeapon, opponentFor, perform, swapSidearm, throwPunch, goToGrips, dismount, mountHorse, throwFromHold, finishTarget, startFinisher, startArt, askBrace, CONTROL(), holder(), looseNearby(), kitStandNear(), contextAction() | step (perform, throwPunch) | ControlFns.Act.cs |
| 1489 | goClinch | function | STYLES, perform, clinchMove() | step (perform) | ControlFns.Act.cs |
| 1505 | goPickUp | function | P, AI, point, startPickup | free | ControlFns.Act.cs |
| 1533 | directFighter | function | STYLES, BLOCKS, hostile, inFight, opponentFor, startJump, updateFinisher, updateLowStrike, chargeAt, ARTS, artBlocked, feelAdrenaline, startArt, CONTROL(), facesFoe(), steer(), askExecution(), carryOutExecution(), autoCharge(), attack(), continueCombo(), pressHeld(), goPin(), defend(), playerCrawl(), steepUnder(), doAction(), goClinch(), goPickUp() | waits: chargeAt: not ported (riding.js, C8b); closeIn: not ported (riding.js, C8b); saddleBlowAt: not ported (riding.js, C8b) | ControlFns.Act.cs |

## src/lowstrike.js

| line | name | kind | references | verdict | C# |
|---|---|---|---|---|---|
| 19 | PARTS | table | P, vec, point | free | LowStrikeFns.cs |
| 26 | groundUnder | function | P | free | LowStrikeFns.cs |
| 31 | stanceOf | function | STYLES, POSE | free | LowStrikeFns.cs |
| 37 | standingShoulder | function | stanceOf() | free | LowStrikeFns.cs |
| 44 | lowMan | function | P, WORLD, groundUnder(), standingShoulder() | free | LowStrikeFns.cs |
| 58 | strikeReachOf | function | bladeFor, WORLD, contactShare | free | LowStrikeFns.cs |
| 74 | usable | function | P, MOVES, strikeReachOf() | free | LowStrikeFns.cs |
| 87 | downward | function | - | free | LowStrikeFns.cs |
| 98 | lowMove | function | MOVES, STYLES, WORLD, usable(), downward() | free | LowStrikeFns.cs |
| 109 | nearestPart | function | P, point, WORLD, PARTS() | free | LowStrikeFns.cs |
| 129 | stoopNeeded | function | stoopShift, standingShoulder(), strikeReachOf(), clearOfPoint() | free | LowStrikeFns.cs |
| 147 | clearOfPoint | function | WORLD | free | LowStrikeFns.cs |
| 157 | standingOff | function | vec, stoopShift, WORLD, strikeReachOf() | free | LowStrikeFns.cs |
| 183 | lowTarget | function | P, hostile, WORLD, lowMan() | free | LowStrikeFns.cs |
| 201 | startLowStrike | function | MOVES, PARTS(), lowMove(), nearestPart() | free | LowStrikeFns.cs |
| 211 | endLowStrike | function | - | free | LowStrikeFns.cs |
| 223 | updateLowStrike | function | P, MOVES, vec, hostile, point, throwPunch, WORLD, stepTowards, PARTS(), groundUnder(), lowMan(), stoopNeeded(), standingOff(), endLowStrike() | step (throwPunch) | LowStrikeFns.cs |

## src/weaponarts.js

| line | name | kind | references | verdict | C# |
|---|---|---|---|---|---|
| 39 | ARTS | table | - | free | WeaponArtsTables.g.cs (generated) |
| 138 | armourClass | function | protectionAt, rigidAt, ARTS() | free | WeaponArtsFns.cs |
| 151 | artSituation | function | halfSwordPays, P, STYLES, point, reachOf, WORLD, yawRotate, ARTS(), armourClass() | free | WeaponArtsFns.cs |
| 198 | chooseArt | function | ARTS(), artSituation(), artOf(), artTarget() | free | WeaponArtsFns.cs |
| 214 | artOf | function | MOVES, STYLES | free | WeaponArtsFns.cs |
| 225 | artPrimed | function | throwableOf, ARTS(), artOf() | free | WeaponArtsFns.cs |
| 235 | artBlocked | function | STYLES, throwableOf, throwBlocked, artOf(), artPrimed() | free | WeaponArtsFns.cs |
| 248 | artReady | function | artBlocked() | free | WeaponArtsFns.cs |
| 253 | artTarget | function | P, hostile, opponentFor, reachOf, ARTS() | free | WeaponArtsFns.cs |
| 261 | artIntoAir | function | P, opponentFor, point, reachOf | free | WeaponArtsFns.cs |
| 275 | artLabel | function | throwableOf, ARTS(), chooseArt(), artOf() | free | WeaponArtsFns.cs |
| 287 | startArt | function | soundEvent, P, MOVES, perform, point, throwPunch, startThrow, throwableOf, ARTS(), chooseArt(), artReady(), artTarget(), artIntoAir() | step (perform, throwPunch) | WeaponArtsFns.cs |
| 315 | feelAdrenaline | function | AI, adrenalineGain, surge, P, hostile, inFight, point, ARTS(), artOf() | free | WeaponArtsFns.cs |

## Counts

| file | declarations | ported | placeholders | not ported | waiting on the core |
|---|---:|---:|---:|---:|---:|
| src/runsteer.js | 9 | 9 | 0 | 0 | 0 |
| src/control.js | 78 | 76 | 2 | 0 | 5 |
| src/lowstrike.js | 17 | 17 | 0 | 0 | 0 |
| src/weaponarts.js | 13 | 13 | 0 | 0 | 0 |
