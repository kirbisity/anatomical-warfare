# The session corpus' coverage (slice B1b)

Made by `node --import ./unity/Tools~/live/count-register.mjs unity/Tools~/live/sessions.mjs --coverage` from the committed sessions' recordings, replayed headless with a call counter on each top-level function (count-hooks.mjs). "ported, unverified": no session calls it.

| function | sessions | calls |
|---|---|---:|
| control.js:newOrders | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 12 |
| control.js:keyStick | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 10955 |
| control.js:stickPace | colosseum-murmillo, colosseum-retiarius, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 1555 |
| control.js:runShare | sengoku-crawl-jump, sengoku-walk-run | 223 |
| control.js:keyThrottle | ported, unverified | 0 |
| control.js:walkPace | ported, unverified | 0 |
| control.js:holdDistance | colosseum-murmillo, colosseum-retiarius, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 4369 |
| control.js:foeNear | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 4995 |
| control.js:facesFoe | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 9856 |
| control.js:dropsAhead | ported, unverified | 0 |
| control.js:cannotRun | sengoku-crawl-jump, sengoku-walk-run | 223 |
| control.js:breakRun | ported, unverified | 0 |
| control.js:runStep | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 9597 |
| control.js:windedLatch | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 9597 |
| control.js:payRun | sengoku-crawl-jump, sengoku-walk-run | 223 |
| control.js:keepsRoom | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 7262 |
| control.js:steer | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 9597 |
| control.js:ridesRing | ported, unverified | 0 |
| control.js:circleStick | ported, unverified | 0 |
| control.js:rideStick | ported, unverified | 0 |
| control.js:padPlace | ported, unverified | 0 |
| control.js:attackLayout | ported, unverified | 0 |
| control.js:attackAt | ported, unverified | 0 |
| control.js:moveName | ported, unverified | 0 |
| control.js:mirrorName | ported, unverified | 0 |
| control.js:mirrorGloss | ported, unverified | 0 |
| control.js:attackWhere | ported, unverified | 0 |
| control.js:strikeOutcome | ported, unverified | 0 |
| control.js:limbLost | colosseum-murmillo, sengoku-requests | 83 |
| control.js:chooseAttack | colosseum-murmillo, sengoku-requests | 23 |
| control.js:comboAfter | sengoku-requests | 3 |
| control.js:lineFor | sengoku-requests | 3 |
| control.js:tapAround | sengoku-requests | 2 |
| control.js:pointAt | sengoku-requests | 1 |
| control.js:airAhead | ported, unverified | 0 |
| control.js:attackMark | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 39 |
| control.js:chargeTarget | colosseum-murmillo, sengoku-requests | 14 |
| control.js:lockCandidate | ported, unverified | 0 |
| control.js:reachBetween | colosseum-retiarius, sengoku-requests | 101 |
| control.js:finishOnAttack | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 39 |
| control.js:askExecution | colosseum-murmillo, colosseum-retiarius, sengoku-clinch, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 171 |
| control.js:carryOutExecution | sengoku-execute | 117 |
| control.js:lowOnAttack | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 36 |
| control.js:swingAt | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-samurai | 25 |
| control.js:chargeOrder | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 38 |
| control.js:autoCharge | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 9604 |
| control.js:attack | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 9604 |
| control.js:padReach | sengoku-requests | 1 |
| control.js:runStrikeWaits | sengoku-requests | 1 |
| control.js:padAttack | sengoku-requests | 1 |
| control.js:closingBy | sengoku-requests | 1 |
| control.js:continueCombo | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 9604 |
| control.js:pressHeld | colosseum-murmillo, sengoku-clinch, sengoku-requests | 4 |
| control.js:goPin | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 9679 |
| control.js:evasionFor | ported, unverified | 0 |
| control.js:defend | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 9381 |
| control.js:horseAction | ported, unverified | 0 |
| control.js:holder | colosseum-murmillo, sengoku-samurai | 4 |
| control.js:looseNearby | colosseum-murmillo, sengoku-samurai | 4 |
| control.js:clinchMove | sengoku-samurai | 9 |
| control.js:kitStandNear | colosseum-murmillo, sengoku-samurai | 3 |
| control.js:contextAction | colosseum-murmillo, sengoku-samurai | 4 |
| control.js:playerCrawl | sengoku-crawl-jump | 2 |
| control.js:toggleCrawl | sengoku-crawl-jump | 3 |
| control.js:crawlReady | ported, unverified | 0 |
| control.js:steepUnder | sengoku-crawl-jump | 149 |
| control.js:doAction | colosseum-murmillo, sengoku-samurai | 4 |
| control.js:goClinch | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 9604 |
| control.js:goPickUp | colosseum-murmillo | 75 |
| control.js:directFighter | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 10955 |
| lowstrike.js:groundUnder | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 43 |
| lowstrike.js:stanceOf | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 46 |
| lowstrike.js:standingShoulder | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 46 |
| lowstrike.js:lowMan | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 38 |
| lowstrike.js:strikeReachOf | sengoku-lock-strikes | 13 |
| lowstrike.js:usable | sengoku-lock-strikes | 5 |
| lowstrike.js:downward | sengoku-lock-strikes | 11 |
| lowstrike.js:lowMove | sengoku-lock-strikes | 1 |
| lowstrike.js:nearestPart | sengoku-lock-strikes | 1 |
| lowstrike.js:stoopNeeded | sengoku-lock-strikes | 4 |
| lowstrike.js:clearOfPoint | sengoku-lock-strikes | 84 |
| lowstrike.js:standingOff | sengoku-lock-strikes | 4 |
| lowstrike.js:lowTarget | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 33 |
| lowstrike.js:startLowStrike | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 33 |
| lowstrike.js:endLowStrike | sengoku-lock-strikes | 1 |
| lowstrike.js:updateLowStrike | sengoku-lock-strikes | 5 |
| weaponarts.js:armourClass | colosseum-murmillo, sengoku-deflect | 9 |
| weaponarts.js:artSituation | colosseum-murmillo, sengoku-deflect | 3 |
| weaponarts.js:chooseArt | colosseum-murmillo, sengoku-deflect | 3 |
| weaponarts.js:artOf | colosseum-murmillo, sengoku-autopilot-down, sengoku-clinch, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai | 3475 |
| weaponarts.js:artPrimed | colosseum-murmillo, sengoku-deflect | 6 |
| weaponarts.js:artBlocked | colosseum-murmillo, sengoku-deflect | 6 |
| weaponarts.js:artReady | colosseum-murmillo, sengoku-deflect | 3 |
| weaponarts.js:artTarget | colosseum-murmillo, sengoku-deflect | 3 |
| weaponarts.js:artIntoAir | ported, unverified | 0 |
| weaponarts.js:artLabel | ported, unverified | 0 |
| weaponarts.js:startArt | colosseum-murmillo, sengoku-deflect | 3 |
| weaponarts.js:feelAdrenaline | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 10201 |
| runsteer.js:wantedBend | ported, unverified | 0 |
| runsteer.js:menBend | ported, unverified | 0 |
| runsteer.js:stairLine | ported, unverified | 0 |
| runsteer.js:stairBend | ported, unverified | 0 |
| runsteer.js:runSteer | ported, unverified | 0 |
| sim.js:newCommand | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 12 |
| sim.js:walkAbout | sengoku-walk-run | 151 |
| sim.js:walkMode | sengoku-walk-run | 2 |
| sim.js:thinkStep | colosseum-murmillo, colosseum-retiarius, sengoku-autopilot-down, sengoku-clinch, sengoku-crawl-jump, sengoku-deflect, sengoku-execute, sengoku-lock-strikes, sengoku-requests, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 11227 |
| sim.js:stepSim | ported, unverified | 0 |
| sim.js:applyAction | colosseum-murmillo, colosseum-retiarius, sengoku-crawl-jump, sengoku-lock-strikes, sengoku-samurai, sengoku-walk-run, sengoku-watch-play | 35 |

| SIM_ACTIONS kind | sessions | calls |
|---|---|---:|
| clearOrders | sengoku-watch-play | 2 |
| crawl | sengoku-crawl-jump | 3 |
| perform | sengoku-lock-strikes | 2 |
| stop | sengoku-walk-run | 1 |
| swing | colosseum-murmillo, colosseum-retiarius, sengoku-lock-strikes, sengoku-samurai | 25 |
| walking | sengoku-walk-run | 2 |

81 of 109 functions reached by 12 sessions.
