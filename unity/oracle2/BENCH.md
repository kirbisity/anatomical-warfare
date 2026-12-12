# ORACLE-2: the bench and its matrix (written by unity/Tools~/oracle2/bench.mjs --matrix; do not edit by hand)

The bench (PLAN-b2 section 4, C): each probe sets its input on a world of its own making, with no think and no shared random stream, and writes numbers; the C# makes and drives every cell again and must give the same numbers (Tests/Oracle/OracleBench.cs). The matrix: each of the 294 numbers of the named tables (weapons.js:PUNCTURE, weapons.js:EDGE_PROOF, physics/blunt.js:BLUNT, physics/config.js:WORLD.impact, physics/config.js:WORLD.terrain.fall, physics/config.js:WORLD.helmet, physics/config.js:WORLD.rise, physics/config.js:WORLD.strikerRecoil, physics/config.js:WORLD.restitution, physics/config.js:WORLD.mount.coupling, weapons.js:WEAPONS.lance, physics/ballistics.js:BALLISTICS, weapons.js:WEAPONS.staff) x0.95, one at a time, every cell run again in a fresh process; a cell moves when its numbers are not the base's. A probe counts only if the matrix moves it; a constant no probe sees is listed.

**8 of 8 probes counted (moved by the matrix). 111 of 294 constants seen by a probe; 183 seen by none.**

| probe | cells | constants that move it |
|---|---:|---|
| C1 | 156 | 7: PUNCTURE.joules, PUNCTURE.at, PUNCTURE.power, PUNCTURE.after, PUNCTURE.spread, PUNCTURE.most, WORLD.helmet.glance |
| C2 | 48 | 36: EDGE_PROOF.joules, EDGE_PROOF.at, EDGE_PROOF.power, EDGE_PROOF.spread, BLUNT.cover.head.skin, BLUNT.cover.head.fat, BLUNT.cover.trunk.skin, BLUNT.cover.trunk.fat, BLUNT.cover.trunk.muscle, BLUNT.cover.upperArm.skin, BLUNT.cover.upperArm.fat, BLUNT.cover.upperArm.muscle, BLUNT.cover.forearm.skin, BLUNT.cover.forearm.fat, BLUNT.cover.forearm.muscle, BLUNT.cover.thigh.skin, BLUNT.cover.thigh.fat, BLUNT.cover.thigh.muscle, BLUNT.give, BLUNT.muscle, BLUNT.bony.head, BLUNT.bony.trunk, BLUNT.bony.upperArm, BLUNT.bony.forearm, BLUNT.bony.thigh, BLUNT.reference.heightCm, BLUNT.reference.exercise, BLUNT.reference.kg, BLUNT.guard.hold, BLUNT.guard.unset, BLUNT.guard.upperArm, BLUNT.meets.fist, BLUNT.meets.edge, BLUNT.meets.flat, WORLD.helmet.glance, WORLD.restitution |
| C3 | 72 | 47: BLUNT.cover.head.skin, BLUNT.cover.head.fat, BLUNT.cover.trunk.skin, BLUNT.cover.trunk.fat, BLUNT.cover.trunk.muscle, BLUNT.cover.upperArm.skin, BLUNT.cover.upperArm.fat, BLUNT.cover.upperArm.muscle, BLUNT.cover.forearm.skin, BLUNT.cover.forearm.fat, BLUNT.cover.forearm.muscle, BLUNT.cover.thigh.skin, BLUNT.cover.thigh.fat, BLUNT.cover.thigh.muscle, BLUNT.give, BLUNT.muscle, BLUNT.bony.head, BLUNT.bony.trunk, BLUNT.bony.upperArm, BLUNT.bony.forearm, BLUNT.bony.thigh, BLUNT.reference.heightCm, BLUNT.reference.exercise, BLUNT.reference.kg, BLUNT.guard.hold, BLUNT.guard.unset, BLUNT.guard.upperArm, BLUNT.meets.fist, BLUNT.meets.edge, BLUNT.meets.flat, WORLD.helmet.paddingStretch, WORLD.helmet.glance, WORLD.helmet.slide, WORLD.helmet.glancedBelow, WORLD.restitution, WEAPONS.staff.length, WEAPONS.staff.handle, WEAPONS.staff.spacing, WEAPONS.staff.ends, WEAPONS.staff.mass, WEAPONS.staff.balance, WEAPONS.staff.radius, WEAPONS.staff.harm.swing.blunt, WEAPONS.staff.contactSeconds, WEAPONS.staff.rotation, WEAPONS.staff.wrist.omega, WEAPONS.staff.wrist.zeta |
| C4 | 48 | 29: WORLD.impact.body, WORLD.impact.referenceKg, WORLD.terrain.fall.safe, WORLD.terrain.fall.legs, WORLD.terrain.fall.bodyFrom, WORLD.terrain.fall.body, WORLD.terrain.fall.stumble, WORLD.terrain.fall.ankleTo, WORLD.terrain.fall.compress, WORLD.terrain.fall.compressFrom, WORLD.rise.strengthFrom, WORLD.rise.seconds.gather, WORLD.rise.seconds.push, WORLD.rise.seconds.step, WORLD.rise.reached, WORLD.rise.asks.push, WORLD.rise.legsInPush, WORLD.rise.kneeShare, WORLD.rise.legFatigue, WORLD.rise.pace.easy, WORLD.rise.pace.low, WORLD.rise.pace.k, WORLD.rise.effort, WORLD.rise.oneArmIn, WORLD.rise.kneesBack, WORLD.rise.contact, WORLD.rise.toes, WORLD.rise.pushShare, WORLD.rise.freshStrength |
| C5 | 16 | 38: WORLD.impact.minSpeed, WORLD.impact.body, WORLD.rise.strengthFrom, WORLD.rise.seconds.gather, WORLD.rise.seconds.roll, WORLD.rise.seconds.push, WORLD.rise.seconds.step, WORLD.rise.seconds.kneel, WORLD.rise.seconds.stand, WORLD.rise.reached, WORLD.rise.stood, WORLD.rise.slowest, WORLD.rise.asks.push, WORLD.rise.asks.step, WORLD.rise.asks.kneel, WORLD.rise.asks.stand, WORLD.rise.legsInPush, WORLD.rise.rearShare, WORLD.rise.kneeShare, WORLD.rise.legFatigue, WORLD.rise.braceBelow, WORLD.rise.braceShare, WORLD.rise.braceSlow, WORLD.rise.pace.easy, WORLD.rise.pace.low, WORLD.rise.pace.k, WORLD.rise.effort, WORLD.rise.kneesBack, WORLD.rise.kneelLean, WORLD.rise.legReach, WORLD.rise.contact, WORLD.rise.toes, WORLD.rise.pushShare, WORLD.rise.brace, WORLD.rise.braceFrom, WORLD.rise.braceTo, WORLD.rise.freshStrength, WORLD.rise.freshPace |
| C6 | 24 | 35: BLUNT.cover.head.skin, BLUNT.cover.head.fat, BLUNT.cover.upperArm.skin, BLUNT.cover.upperArm.fat, BLUNT.cover.upperArm.muscle, BLUNT.cover.forearm.skin, BLUNT.cover.forearm.fat, BLUNT.give, BLUNT.muscle, BLUNT.bony.head, BLUNT.reference.heightCm, BLUNT.reference.exercise, BLUNT.reference.kg, BLUNT.guard.hold, BLUNT.guard.unset, BLUNT.guard.upperArm, BLUNT.meets.fist, BLUNT.meets.edge, BLUNT.meets.flat, WORLD.helmet.paddingStretch, WORLD.helmet.glance, WORLD.helmet.slide, WORLD.helmet.glancedBelow, WORLD.restitution, WEAPONS.staff.length, WEAPONS.staff.handle, WEAPONS.staff.spacing, WEAPONS.staff.ends, WEAPONS.staff.mass, WEAPONS.staff.balance, WEAPONS.staff.harm.swing.blunt, WEAPONS.staff.contactSeconds, WEAPONS.staff.rotation, WEAPONS.staff.wrist.omega, WEAPONS.staff.wrist.zeta |
| C7 | 24 | 24: BLUNT.cover.trunk.skin, BLUNT.cover.trunk.fat, BLUNT.cover.trunk.muscle, BLUNT.cover.forearm.skin, BLUNT.cover.forearm.fat, BLUNT.cover.thigh.skin, BLUNT.cover.thigh.fat, BLUNT.cover.thigh.muscle, BLUNT.cover.shank.skin, BLUNT.cover.shank.fat, BLUNT.cover.shank.muscle, BLUNT.give, BLUNT.muscle, BLUNT.reference.heightCm, BLUNT.reference.exercise, BLUNT.reference.kg, BLUNT.meets.edge, BLUNT.meets.flat, BLUNT.rebound.instep, BLUNT.rebound.kneecap, WORLD.helmet.paddingStretch, WORLD.helmet.glance, WORLD.strikerRecoil.share, WORLD.restitution |
| C10 | 20 | 23: BLUNT.cover.head.skin, BLUNT.cover.head.fat, BLUNT.give, BLUNT.bony.head, BLUNT.reference.heightCm, BLUNT.reference.exercise, BLUNT.reference.kg, WORLD.helmet.paddingStretch, WORLD.helmet.glance, WORLD.helmet.slide, WORLD.restitution, WEAPONS.staff.length, WEAPONS.staff.handle, WEAPONS.staff.spacing, WEAPONS.staff.ends, WEAPONS.staff.mass, WEAPONS.staff.balance, WEAPONS.staff.radius, WEAPONS.staff.harm.swing.blunt, WEAPONS.staff.contactSeconds, WEAPONS.staff.rotation, WEAPONS.staff.wrist.omega, WEAPONS.staff.wrist.zeta |
| C8 | - | not built yet: a couched lance (the couched form, WEAPONS.lance: energy delivered, unhorsed, broken) |
| C9 | - | not built yet: a shot at range (BALLISTICS: energy at range, drop, through or stopped) |

## Per constant: the probes it moves (cells moved)

| constant | moves |
|---|---|
| weapons.js:PUNCTURE.joules | C1 (68) |
| weapons.js:PUNCTURE.at | C1 (66) |
| weapons.js:PUNCTURE.power | C1 (58) |
| weapons.js:PUNCTURE.width | **none** |
| weapons.js:PUNCTURE.after | C1 (66) |
| weapons.js:PUNCTURE.spread | C1 (66) |
| weapons.js:PUNCTURE.most | C1 (30) |
| weapons.js:EDGE_PROOF.joules | C2 (4) |
| weapons.js:EDGE_PROOF.at | C2 (3) |
| weapons.js:EDGE_PROOF.power | C2 (3) |
| weapons.js:EDGE_PROOF.spread | C2 (4) |
| weapons.js:EDGE_PROOF.most | **none** |
| physics/blunt.js:BLUNT.cover.head.skin | C2 (15), C3 (16), C6 (21), C10 (13) |
| physics/blunt.js:BLUNT.cover.head.fat | C2 (15), C3 (16), C6 (21), C10 (13) |
| physics/blunt.js:BLUNT.cover.head.muscle | **none** |
| physics/blunt.js:BLUNT.cover.trunk.skin | C2 (1), C3 (4), C7 (7) |
| physics/blunt.js:BLUNT.cover.trunk.fat | C2 (1), C3 (4), C7 (7) |
| physics/blunt.js:BLUNT.cover.trunk.muscle | C2 (1), C3 (4), C7 (7) |
| physics/blunt.js:BLUNT.cover.upperArm.skin | C2 (6), C3 (12), C6 (2) |
| physics/blunt.js:BLUNT.cover.upperArm.fat | C2 (6), C3 (12), C6 (2) |
| physics/blunt.js:BLUNT.cover.upperArm.muscle | C2 (6), C3 (12), C6 (2) |
| physics/blunt.js:BLUNT.cover.forearm.skin | C2 (6), C3 (28), C6 (1), C7 (3) |
| physics/blunt.js:BLUNT.cover.forearm.fat | C2 (6), C3 (28), C6 (1), C7 (3) |
| physics/blunt.js:BLUNT.cover.forearm.muscle | C2 (6), C3 (28) |
| physics/blunt.js:BLUNT.cover.thigh.skin | C2 (4), C3 (12), C7 (23) |
| physics/blunt.js:BLUNT.cover.thigh.fat | C2 (4), C3 (12), C7 (23) |
| physics/blunt.js:BLUNT.cover.thigh.muscle | C2 (4), C3 (12), C7 (23) |
| physics/blunt.js:BLUNT.cover.shank.skin | C7 (17) |
| physics/blunt.js:BLUNT.cover.shank.fat | C7 (17) |
| physics/blunt.js:BLUNT.cover.shank.muscle | C7 (17) |
| physics/blunt.js:BLUNT.give | C2 (32), C3 (72), C6 (24), C7 (23), C10 (13) |
| physics/blunt.js:BLUNT.muscle | C2 (17), C3 (56), C6 (3), C7 (23) |
| physics/blunt.js:BLUNT.bony.head | C2 (15), C3 (16), C6 (21), C10 (1) |
| physics/blunt.js:BLUNT.bony.trunk | C2 (1), C3 (4) |
| physics/blunt.js:BLUNT.bony.upperArm | C2 (6), C3 (12) |
| physics/blunt.js:BLUNT.bony.forearm | C2 (6), C3 (28) |
| physics/blunt.js:BLUNT.bony.thigh | C2 (4), C3 (12) |
| physics/blunt.js:BLUNT.bony.shank | **none** |
| physics/blunt.js:BLUNT.bend.broad | **none** |
| physics/blunt.js:BLUNT.bend.thigh | **none** |
| physics/blunt.js:BLUNT.toll.0 | **none** |
| physics/blunt.js:BLUNT.toll.1 | **none** |
| physics/blunt.js:BLUNT.reference.heightCm | C2 (32), C3 (72), C6 (21), C7 (23), C10 (1) |
| physics/blunt.js:BLUNT.reference.age | **none** |
| physics/blunt.js:BLUNT.reference.exercise | C2 (32), C3 (72), C6 (21), C7 (23), C10 (1) |
| physics/blunt.js:BLUNT.reference.kg | C2 (32), C3 (72), C6 (21), C7 (23), C10 (1) |
| physics/blunt.js:BLUNT.guard.hold | C2 (1), C3 (8), C6 (6) |
| physics/blunt.js:BLUNT.guard.unset | C2 (1), C3 (8), C6 (6) |
| physics/blunt.js:BLUNT.guard.least | **none** |
| physics/blunt.js:BLUNT.guard.upperArm | C2 (1), C3 (8), C6 (6) |
| physics/blunt.js:BLUNT.guard.shown | **none** |
| physics/blunt.js:BLUNT.guard.beaten | **none** |
| physics/blunt.js:BLUNT.meets.cuff | **none** |
| physics/blunt.js:BLUNT.meets.fist | C2 (4), C3 (16), C6 (6) |
| physics/blunt.js:BLUNT.meets.edge | C2 (2), C3 (12), C6 (1), C7 (3) |
| physics/blunt.js:BLUNT.meets.flat | C2 (2), C3 (12), C6 (1), C7 (3) |
| physics/blunt.js:BLUNT.rebound.instep | C7 (7) |
| physics/blunt.js:BLUNT.rebound.sole | **none** |
| physics/blunt.js:BLUNT.rebound.kneecap | C7 (7) |
| physics/config.js:WORLD.impact.minSpeed | C5 (16) |
| physics/config.js:WORLD.impact.head | **none** |
| physics/config.js:WORLD.impact.body | C4 (29), C5 (16) |
| physics/config.js:WORLD.impact.fractureSpeed | **none** |
| physics/config.js:WORLD.impact.referenceKg | C4 (1) |
| physics/config.js:WORLD.terrain.fall.safe | C4 (28) |
| physics/config.js:WORLD.terrain.fall.legs | C4 (28) |
| physics/config.js:WORLD.terrain.fall.bodyFrom | C4 (29) |
| physics/config.js:WORLD.terrain.fall.body | C4 (29) |
| physics/config.js:WORLD.terrain.fall.stumble | C4 (1) |
| physics/config.js:WORLD.terrain.fall.airMin | **none** |
| physics/config.js:WORLD.terrain.fall.ankleFrom | **none** |
| physics/config.js:WORLD.terrain.fall.ankleTo | C4 (1) |
| physics/config.js:WORLD.terrain.fall.compress | C4 (11) |
| physics/config.js:WORLD.terrain.fall.compressFrom | C4 (13) |
| physics/config.js:WORLD.terrain.fall.together | **none** |
| physics/config.js:WORLD.terrain.fall.footOver | **none** |
| physics/config.js:WORLD.helmet.paddingStretch | C3 (34), C6 (18), C7 (6), C10 (13) |
| physics/config.js:WORLD.helmet.glance | C1 (7), C2 (9), C3 (13), C6 (12), C7 (1), C10 (13) |
| physics/config.js:WORLD.helmet.slide | C3 (12), C6 (12), C10 (1) |
| physics/config.js:WORLD.helmet.glancedBelow | C3 (1), C6 (1) |
| physics/config.js:WORLD.rise.restSpeed | **none** |
| physics/config.js:WORLD.rise.restSeconds | **none** |
| physics/config.js:WORLD.rise.waitMost | **none** |
| physics/config.js:WORLD.rise.strengthFrom | C4 (5), C5 (9) |
| physics/config.js:WORLD.rise.seconds.gather | C4 (5), C5 (10) |
| physics/config.js:WORLD.rise.seconds.roll | C5 (6) |
| physics/config.js:WORLD.rise.seconds.push | C4 (3), C5 (13) |
| physics/config.js:WORLD.rise.seconds.step | C4 (1), C5 (14) |
| physics/config.js:WORLD.rise.seconds.kneel | C5 (14) |
| physics/config.js:WORLD.rise.seconds.stand | C5 (16) |
| physics/config.js:WORLD.rise.rollFrom | **none** |
| physics/config.js:WORLD.rise.reached | C4 (1), C5 (8) |
| physics/config.js:WORLD.rise.stood | C5 (16) |
| physics/config.js:WORLD.rise.patience | **none** |
| physics/config.js:WORLD.rise.gain | **none** |
| physics/config.js:WORLD.rise.strainMost | **none** |
| physics/config.js:WORLD.rise.slowest | C5 (1) |
| physics/config.js:WORLD.rise.asks.push | C4 (3), C5 (11) |
| physics/config.js:WORLD.rise.asks.step | C5 (16) |
| physics/config.js:WORLD.rise.asks.kneel | C5 (16) |
| physics/config.js:WORLD.rise.asks.stand | C5 (16) |
| physics/config.js:WORLD.rise.legsInPush | C4 (3), C5 (12) |
| physics/config.js:WORLD.rise.rearShare | C5 (16) |
| physics/config.js:WORLD.rise.kneeShare | C4 (3), C5 (5) |
| physics/config.js:WORLD.rise.legFatigue | C4 (3), C5 (16) |
| physics/config.js:WORLD.rise.braceBelow | C5 (6) |
| physics/config.js:WORLD.rise.braceShare | C5 (14) |
| physics/config.js:WORLD.rise.braceSlow | C5 (14) |
| physics/config.js:WORLD.rise.kneelLeanFree | **none** |
| physics/config.js:WORLD.rise.pace.easy | C4 (2), C5 (12) |
| physics/config.js:WORLD.rise.pace.low | C4 (2), C5 (10) |
| physics/config.js:WORLD.rise.pace.k | C4 (2), C5 (10) |
| physics/config.js:WORLD.rise.effort | C4 (3), C5 (16) |
| physics/config.js:WORLD.rise.roll.choiceFrom | **none** |
| physics/config.js:WORLD.rise.roll.badArm | **none** |
| physics/config.js:WORLD.rise.roll.weapon | **none** |
| physics/config.js:WORLD.rise.roll.limbs | **none** |
| physics/config.js:WORLD.rise.oneArmIn | C4 (1) |
| physics/config.js:WORLD.rise.rest.seconds | **none** |
| physics/config.js:WORLD.rise.rest.perTry | **none** |
| physics/config.js:WORLD.rise.rest.most | **none** |
| physics/config.js:WORLD.rise.rest.crawlAfter | **none** |
| physics/config.js:WORLD.rise.retryMargin | **none** |
| physics/config.js:WORLD.rise.wobble.seconds | **none** |
| physics/config.js:WORLD.rise.wobble.size | **none** |
| physics/config.js:WORLD.rise.wobble.least | **none** |
| physics/config.js:WORLD.rise.wobble.hz.0 | **none** |
| physics/config.js:WORLD.rise.wobble.hz.1 | **none** |
| physics/config.js:WORLD.rise.wobble.easyMargin | **none** |
| physics/config.js:WORLD.rise.wobble.strain | **none** |
| physics/config.js:WORLD.rise.wobble.tired | **none** |
| physics/config.js:WORLD.rise.wobble.dazed | **none** |
| physics/config.js:WORLD.rise.wobble.fat | **none** |
| physics/config.js:WORLD.rise.wobble.old | **none** |
| physics/config.js:WORLD.rise.kneesBack | C4 (3), C5 (4) |
| physics/config.js:WORLD.rise.kneelLean | C5 (3) |
| physics/config.js:WORLD.rise.legReach | C5 (5) |
| physics/config.js:WORLD.rise.contact | C4 (3), C5 (5) |
| physics/config.js:WORLD.rise.toes | C4 (1), C5 (3) |
| physics/config.js:WORLD.rise.pushShare | C4 (3), C5 (16) |
| physics/config.js:WORLD.rise.brace | C5 (6) |
| physics/config.js:WORLD.rise.braceFrom | C5 (7) |
| physics/config.js:WORLD.rise.braceTo | C5 (7) |
| physics/config.js:WORLD.rise.braceStall | **none** |
| physics/config.js:WORLD.rise.freshDown | **none** |
| physics/config.js:WORLD.rise.freshStrength | C4 (5), C5 (7) |
| physics/config.js:WORLD.rise.freshPace | C5 (7) |
| physics/config.js:WORLD.strikerRecoil.share | C7 (23) |
| physics/config.js:WORLD.strikerRecoil.gloved | **none** |
| physics/config.js:WORLD.strikerRecoil.armour | **none** |
| physics/config.js:WORLD.restitution | C2 (1), C3 (72), C6 (24), C7 (23), C10 (13) |
| physics/config.js:WORLD.mount.coupling.forms.couched | **none** |
| physics/config.js:WORLD.mount.coupling.forms.twoThrust | **none** |
| physics/config.js:WORLD.mount.coupling.forms.oneThrust | **none** |
| physics/config.js:WORLD.mount.coupling.forms.twoSwing | **none** |
| physics/config.js:WORLD.mount.coupling.forms.oneSwing | **none** |
| physics/config.js:WORLD.mount.coupling.across | **none** |
| physics/config.js:WORLD.mount.coupling.horse | **none** |
| weapons.js:WEAPONS.lance.pointFrom | **none** |
| weapons.js:WEAPONS.lance.length | **none** |
| weapons.js:WEAPONS.lance.strikeFrom | **none** |
| weapons.js:WEAPONS.lance.handle | **none** |
| weapons.js:WEAPONS.lance.spacing | **none** |
| weapons.js:WEAPONS.lance.mass | **none** |
| weapons.js:WEAPONS.lance.balance | **none** |
| weapons.js:WEAPONS.lance.radius | **none** |
| weapons.js:WEAPONS.lance.pointWidth | **none** |
| weapons.js:WEAPONS.lance.vamplate | **none** |
| weapons.js:WEAPONS.lance.harm.thrust.pierce | **none** |
| weapons.js:WEAPONS.lance.harm.thrust.blunt | **none** |
| weapons.js:WEAPONS.lance.harm.thrust.cut | **none** |
| weapons.js:WEAPONS.lance.harm.swing.blunt | **none** |
| weapons.js:WEAPONS.lance.contactSeconds | **none** |
| weapons.js:WEAPONS.lance.rotation | **none** |
| weapons.js:WEAPONS.lance.wrist.omega | **none** |
| weapons.js:WEAPONS.lance.wrist.zeta | **none** |
| weapons.js:WEAPONS.lance.threat | **none** |
| weapons.js:WEAPONS.lance.grip | **none** |
| weapons.js:WEAPONS.lance.build.shaftRadius | **none** |
| physics/ballistics.js:BALLISTICS.gravity | **none** |
| physics/ballistics.js:BALLISTICS.air.density | **none** |
| physics/ballistics.js:BALLISTICS.air.sound | **none** |
| physics/ballistics.js:BALLISTICS.lead | **none** |
| physics/ballistics.js:BALLISTICS.bcUnit | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.0.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.0.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.1.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.1.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.2.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.2.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.3.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.3.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.4.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.4.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.5.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.5.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.6.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.6.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.7.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.7.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.8.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.8.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.9.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.9.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.10.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.10.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.11.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.sphere.11.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.0.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.0.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.1.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.1.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.2.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.2.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.3.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.3.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.4.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.4.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.5.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.5.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.6.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.6.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.7.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.7.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.8.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.8.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.9.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.9.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.10.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.10.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.11.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.11.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.12.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.12.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.13.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g1.13.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.0.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.0.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.1.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.1.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.2.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.2.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.3.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.3.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.4.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.4.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.5.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.5.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.6.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.6.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.7.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.7.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.8.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.8.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.9.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.9.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.10.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.10.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.11.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.11.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.12.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.12.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.13.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.13.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.14.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.14.1 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.15.0 | **none** |
| physics/ballistics.js:BALLISTICS.curves.g7.15.1 | **none** |
| physics/ballistics.js:BALLISTICS.step | **none** |
| physics/ballistics.js:BALLISTICS.chord | **none** |
| physics/ballistics.js:BALLISTICS.cutoff.path | **none** |
| physics/ballistics.js:BALLISTICS.cutoff.spent | **none** |
| physics/ballistics.js:BALLISTICS.cutoff.seconds | **none** |
| physics/ballistics.js:BALLISTICS.cutoff.beyond | **none** |
| physics/ballistics.js:BALLISTICS.judge.spread.0 | **none** |
| physics/ballistics.js:BALLISTICS.judge.spread.1 | **none** |
| physics/ballistics.js:BALLISTICS.judge.short.0 | **none** |
| physics/ballistics.js:BALLISTICS.judge.short.1 | **none** |
| weapons.js:WEAPONS.staff.length | C3 (24), C6 (6), C10 (18) |
| weapons.js:WEAPONS.staff.strikeFrom | **none** |
| weapons.js:WEAPONS.staff.handle | C3 (24), C6 (6), C10 (17) |
| weapons.js:WEAPONS.staff.spacing | C3 (24), C6 (6), C10 (18) |
| weapons.js:WEAPONS.staff.ends | C3 (24), C6 (6), C10 (18) |
| weapons.js:WEAPONS.staff.mass | C3 (24), C6 (6), C10 (18) |
| weapons.js:WEAPONS.staff.balance | C3 (24), C6 (6), C10 (17) |
| weapons.js:WEAPONS.staff.radius | C3 (12), C10 (12) |
| weapons.js:WEAPONS.staff.harm.swing.blunt | C3 (24), C6 (6), C10 (13) |
| weapons.js:WEAPONS.staff.harm.thrust.blunt | **none** |
| weapons.js:WEAPONS.staff.contactSeconds | C3 (24), C6 (6), C10 (13) |
| weapons.js:WEAPONS.staff.rotation | C3 (4), C6 (3), C10 (1) |
| weapons.js:WEAPONS.staff.wrist.omega | C3 (24), C6 (6), C10 (18) |
| weapons.js:WEAPONS.staff.wrist.zeta | C3 (24), C6 (6), C10 (18) |
| weapons.js:WEAPONS.staff.threat | **none** |
| weapons.js:WEAPONS.staff.grip | **none** |

## Constants no probe sees

- weapons.js:PUNCTURE: width
- weapons.js:EDGE_PROOF: most
- physics/blunt.js:BLUNT: cover.head.muscle, bony.shank, bend.broad, bend.thigh, toll.0, toll.1, reference.age, guard.least, guard.shown, guard.beaten, meets.cuff, rebound.sole
- physics/config.js:WORLD.impact: head, fractureSpeed
- physics/config.js:WORLD.terrain.fall: airMin, ankleFrom, together, footOver
- physics/config.js:WORLD.rise: restSpeed, restSeconds, waitMost, rollFrom, patience, gain, strainMost, kneelLeanFree, roll.choiceFrom, roll.badArm, roll.weapon, roll.limbs, rest.seconds, rest.perTry, rest.most, rest.crawlAfter, retryMargin, wobble.seconds, wobble.size, wobble.least, wobble.hz.0, wobble.hz.1, wobble.easyMargin, wobble.strain, wobble.tired, wobble.dazed, wobble.fat, wobble.old, braceStall, freshDown
- physics/config.js:WORLD.strikerRecoil: gloved, armour
- physics/config.js:WORLD.mount.coupling: forms.couched, forms.twoThrust, forms.oneThrust, forms.twoSwing, forms.oneSwing, across, horse
- weapons.js:WEAPONS.lance: pointFrom, length, strikeFrom, handle, spacing, mass, balance, radius, pointWidth, vamplate, harm.thrust.pierce, harm.thrust.blunt, harm.thrust.cut, harm.swing.blunt, contactSeconds, rotation, wrist.omega, wrist.zeta, threat, grip, build.shaftRadius
- physics/ballistics.js:BALLISTICS: gravity, air.density, air.sound, lead, bcUnit, curves.sphere.0.0, curves.sphere.0.1, curves.sphere.1.0, curves.sphere.1.1, curves.sphere.2.0, curves.sphere.2.1, curves.sphere.3.0, curves.sphere.3.1, curves.sphere.4.0, curves.sphere.4.1, curves.sphere.5.0, curves.sphere.5.1, curves.sphere.6.0, curves.sphere.6.1, curves.sphere.7.0, curves.sphere.7.1, curves.sphere.8.0, curves.sphere.8.1, curves.sphere.9.0, curves.sphere.9.1, curves.sphere.10.0, curves.sphere.10.1, curves.sphere.11.0, curves.sphere.11.1, curves.g1.0.0, curves.g1.0.1, curves.g1.1.0, curves.g1.1.1, curves.g1.2.0, curves.g1.2.1, curves.g1.3.0, curves.g1.3.1, curves.g1.4.0, curves.g1.4.1, curves.g1.5.0, curves.g1.5.1, curves.g1.6.0, curves.g1.6.1, curves.g1.7.0, curves.g1.7.1, curves.g1.8.0, curves.g1.8.1, curves.g1.9.0, curves.g1.9.1, curves.g1.10.0, curves.g1.10.1, curves.g1.11.0, curves.g1.11.1, curves.g1.12.0, curves.g1.12.1, curves.g1.13.0, curves.g1.13.1, curves.g7.0.0, curves.g7.0.1, curves.g7.1.0, curves.g7.1.1, curves.g7.2.0, curves.g7.2.1, curves.g7.3.0, curves.g7.3.1, curves.g7.4.0, curves.g7.4.1, curves.g7.5.0, curves.g7.5.1, curves.g7.6.0, curves.g7.6.1, curves.g7.7.0, curves.g7.7.1, curves.g7.8.0, curves.g7.8.1, curves.g7.9.0, curves.g7.9.1, curves.g7.10.0, curves.g7.10.1, curves.g7.11.0, curves.g7.11.1, curves.g7.12.0, curves.g7.12.1, curves.g7.13.0, curves.g7.13.1, curves.g7.14.0, curves.g7.14.1, curves.g7.15.0, curves.g7.15.1, step, chord, cutoff.path, cutoff.spent, cutoff.seconds, cutoff.beyond, judge.spread.0, judge.spread.1, judge.short.0, judge.short.1
- weapons.js:WEAPONS.staff: strikeFrom, harm.thrust.blunt, threat, grip

