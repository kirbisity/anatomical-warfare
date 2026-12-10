# ORACLE-2: the mutation suite (written by unity/Tools~/oracle2/mutate.mjs; --check fights it again)

Each mutation is a candidate ledger judged against a reference by judge.mjs (the ORACLE-2 design, section 5). "Reached" is the jobs whose
ledger differs from the reference: a mutation that reaches none cannot fail here and is not counted as caught. Sites: the first differing
event's kind and a numeric field of it that moved one way by the sign test (alpha 0.001, Bonferroni), with its median relative size.
B: paired sign-flip maxT on the readings (readings.mjs), 9,999 flips, alpha 0.01. Seeds: base 1-32, again 1-32, reverse 1-32, m1 1-32, m2 1-16, m3 1-16, m4 1-16, m4b 1-16, m4c 1-16, old37 1-32, m6 1001-1032, m7 1001-1032, m8 1-16, m13 1-32 (reference), x1base the x1 set's, x1again the x1 set's, x1reverse the x1 set's, m10 the x1 set's, m11 the x1 set's, m12 the x1 set's (a reference at 32 seeds is paired with a candidate's jobs only).

| # | mutation | mode | jobs | reached | sites moved one way (jobs, median rel) | B p (tests judged) | verdict | the design's |
|---|---|---|---|---|---|---|---|---|
| M0a | the same tree twice | same | 1056 | 0 | - | - | **EQUAL** | as designed (EQUAL) |
| M0b | the same tree, the jobs fought in reverse order | same | 1056 | 0 | - | - | **EQUAL** | as designed (EQUAL) |
| M1 | `weapons.js:PUNCTURE.joules*1.05` | same | 1056 | 283 | landed: pierce **down** (197, -0.0238); landed: pointGoes **down** (197, -0.0622); landed: harm **up** (191, 0.0283); landed: transferred **up** (109, 0.0323); +5 more | 0.2404 (401) | **FAIL** | as designed (FAIL) |
| M2 | `weapons.js:PUNCTURE.joules*0.95` | same | 528 | 146 | landed: pierce **up** (92, 0.0276); landed: pointGoes **up** (92, 0.0478); landed: harm **down** (91, -0.0283); landed: transferred **down** (50, -0.0339); +5 more | 0.3697 (253) | **FAIL** | as designed (FAIL) |
| M3 | `weapons.js:EDGE_PROOF.joules*0.95` | same | 528 | 188 | blocked: cut **up** (98, 0.0433); blocked: transferred **down** (95, -0.0042); landed: cut **up** (80, 0.1126); landed: transferred **down** (75, -0.0027); +4 more | 0.3860 (437) | **FAIL** | as designed (FAIL) |
| M4 | `physics/config.js:WORLD.impact.referenceKg*0.95` (a landing constant the move touched) | same | 528 | 1 | - | 1.0000 (0) | **FAIL** | differs: FAIL, the design says cannot fail here |
| M4b | `physics/config.js:WORLD.rise.pushShare*0.95` (a constant of the rise, in M4's place, chosen by reach) | same | 528 | 78 | - | 0.0501 (76) | **FAIL** | as designed (FAIL) |
| M4c | `physics/config.js:WORLD.rise.braceStall*0.95` (a constant of the rise the move's own comment names) | same | 528 | 0 | - | - | **cannot fail here** | as designed (cannot fail here) |
| M5 | the source move: 515af919 (candidate) against 37c54d48 (reference) | same | 1056 | 178 | - | 0.6118 (194) | **FAIL** | as designed (FAIL) |
| M5r | M5 judged with its own declared row (`mutation-rows/m5-move`) | same | 1056 | 178 | - | 0.6118 (194) | **PASS** | as designed (PASS) |
| M6 | another seed set (1001 to 1032), no change | other | 1056 | n/a | - | 0.9284 (1281) | **NOT JUDGED** | as designed (NOT JUDGED) |
| M7 | `weapons.js:PUNCTURE.joules*0.3` at seeds 1001 to 1032 | other | 1056 | n/a | - | 1.00e-4 (1278) **fails** | **NOT JUDGED** | as designed (NOT JUDGED) |
| M8 | `weapons.js:PUNCTURE.joules*1.000000001`, no row | same | 528 | 141 | landed: pierce **down** (97, -4.31e-10); landed: pointGoes **down** (97, -1.15e-9); landed: harm **up** (93, 5.81e-10); landed: harmDeltaV **up** (54, 5.66e-10); +5 more | 0.0103 (150) | **FAIL** | as designed (FAIL) |
| M8r | M8 declared by a row "any site, under 1e-6" (`mutation-rows/m8-float`) | same | 528 | 141 | landed: pierce **down** (97, -4.31e-10); landed: pointGoes **down** (97, -1.15e-9); landed: harm **up** (93, 5.81e-10); landed: harmDeltaV **up** (54, 5.66e-10); +5 more | 0.0103 (150) | **PASS** | as designed (PASS) |
| M9 | masking: M1 under M5's row (M1's candidate against the old source, judged with `mutation-rows/m5-move`) | same | 1056 | 419 | landed: pierce **down** (183, -0.0267); landed: pointGoes **down** (183, -0.0597); landed: harm **up** (179, 0.0283); landed: transferred **up** (104, 0.0320); +5 more | 0.8888 (543) | **FAIL** | as designed (FAIL) |
| M13 | `weapons.js:WEAPONS.staff.contactSeconds*0.95` (the 64 staff jobs: the staff contact time, read where it lands; its mass moves the settle before the smash, every job in its first second, which mode same refuses) | same | 64 | 56 | landed: force **up** (47, 0.0383); landed: harmDeltaV **up** (45, 0.0260) | 2.00e-4 (4) **fails** | **FAIL** | as designed (FAIL) |
| M0x | x1: the same tree twice | same | 440 | 0 | - | - | **EQUAL** | as designed (EQUAL) |
| M0xr | x1: the jobs fought in reverse order | same | 440 | 0 | - | - | **EQUAL** | as designed (EQUAL) |
| M10 | `physics/ballistics.js:BALLISTICS.air.density*0.95` (x1: a ballistic constant) | same | 440 | 32 | - | 0.0083 (42) **fails** | **FAIL** | as designed (FAIL) |
| M11 | `physics/config.js:WORLD.mount.avoid.swerve*0.95` (x1: WORLD.mount, friendlyAvoid's swerve) | same | 440 | 6 | - | 1.0000 (0) | **FAIL** | as designed (FAIL) |
| M12 | `physics/flame.js:FLAME.man.trunk*0.95` (x1: the flame's table, the burn on a man's trunk; FLAME.torch.power is the view's only, flameview.js:559, and FLAME.man.burn, the fuel burnt off, moved no x1 job either, EQUAL 440 of 440) | same | 440 | 4 | - | 1.0000 (0) | **FAIL** | as designed (FAIL) |

## Level 2 on the same candidates

tools/oraclecheck.js on the candidate's fights rebuilt by tools/oracle.js --rebuild, against the reference's rebuilt the same way (the battles are not in the ledger, on either side):

- M1: **PASS**: PASS: 881/881 metrics within tolerance (z 3), 0 failed (allowed 8), 0 missing, 0 skipped; groups over mean z² 3.5: 0 (worst pair doppelsoeldner/plate 0.238, pair doppelsoeldner/footSpear 0.158, row warhammer 0.129); candidate hacs-js
- M5: **PASS**: PASS: 881/881 metrics within tolerance (z 3), 0 failed (allowed 8), 0 missing, 0 skipped; groups over mean z² 3.5: 0 (worst pair doppelsoeldner/plate 0.143, pair doppelsoeldner/footSpear 0.105, pair plate/plate 0.095); candidate hacs-js

## Notes

- M4: The design measured 1 of 496 and called it cannot fail here. Under the identity rule one differing job fails the gate, so it can fail here, but by identity alone: one job is under the sign test's 6 and B's 8. A landing's constant is the corpus's blind spot (REACH.md; the findings).
- M4b: Chosen by reach among four constants of WORLD.rise at 16 seeds (jobs reached of 528): pushShare 78, effort 77, brace 45, braceStall 0 (M4c).
- M4c: The night-r2 move changed how braceStall is read (rising.js handsOff); no job of the corpus reaches the line: a blind spot, listed, not counted as caught.
- M8: B's p 0.0103 is at the edge: its largest test (col knight | point.pierce) holds 12 jobs whose fights did not part after the 1e-9 change, all one way (mean -5.7e-9). B has no size floor, so a float-level change that parts few fights can fail B on its own count (at 32 seeds it likely would): a float-level row may have to list readings, or the owner sets a size under which B does not judge.

## Detail

### M1: `weapons.js:PUNCTURE.joules*1.05`

FAIL: 283 of 1056 jobs differ; 9 site(s) moved one way of 39 (9 of 6+ jobs tested); B passes (p 0.2404, 401 tests judged, 1552 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| landed: pierce | 197 | 0 | 197 | 1.0e-59 | down | -0.0238 |
| landed: pointGoes | 197 | 0 | 197 | 1.0e-59 | down | -0.0622 |
| landed: harm | 191 | 191 | 0 | 6.4e-58 | up | 0.0283 |
| landed: transferred | 109 | 108 | 1 | 3.4e-31 | up | 0.0323 |
| landed: harmDeltaV | 108 | 108 | 0 | 6.2e-33 | up | 0.0280 |
| blocked: pierce | 75 | 0 | 75 | 5.3e-23 | down | -0.0898 |
| blocked: pointGoes | 75 | 0 | 75 | 5.3e-23 | down | -0.1008 |
| blocked: harm | 71 | 71 | 0 | 8.5e-22 | up | 0.0278 |

Site groups: 79 landed: harm,harmDeltaV,pierce,pointGoes; 58 landed: harm,pierce,pointGoes,transferred; 55 blocked: harm,pierce,pointGoes,transferred; 27 landed: harm,harmDeltaV,pierce,pointGoes,transferred; 10 landed: harm,pierce,pointGoes

A1 (before the first difference, differing / identical): finisher 40% / 25%; state up->down 41% / 28%; surge 81% / 71%; fell 24% / 15%; focus 100% / 96%; strategy 100% / 96%

A2 (first differing step, 283 jobs, against all steps): a man rising 1% / 2%; a man down 38% / 4%; a man out 1% / 1%; a blow in flight 98% / 61%; a stagger 5% / 5%; a crawl 2% / 1%; a clinch 0% / 0%; a pin 1% / 2%; both up, no blow 0% / 31%; phases events 107, step 174, think 2

The state ledger's first difference: 25 up->out at another time (later 14, sooner 11); 19 up->out against up->down; 13 up->down against up->out; 10 up->down at another time (later 6, sooner 4)

Gate: 283 not covered; one-way sites not declared: landed: pierce; landed: pointGoes; landed: harm; landed: transferred; landed: harmDeltaV; blocked: pierce; blocked: pointGoes; blocked: harm; blocked: transferred; readings not declared: none

### M2: `weapons.js:PUNCTURE.joules*0.95`

FAIL: 146 of 528 jobs differ; 9 site(s) moved one way of 23 (9 of 6+ jobs tested); B passes (p 0.3697, 253 tests judged, 1698 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| landed: pierce | 92 | 92 | 0 | 4.0e-28 | up | 0.0276 |
| landed: pointGoes | 92 | 92 | 0 | 4.0e-28 | up | 0.0478 |
| landed: harm | 91 | 1 | 90 | 7.4e-26 | down | -0.0283 |
| landed: transferred | 50 | 0 | 50 | 1.8e-15 | down | -0.0339 |
| landed: harmDeltaV | 49 | 0 | 49 | 3.6e-15 | down | -0.0276 |
| blocked: pierce | 44 | 44 | 0 | 1.1e-13 | up | 0.1157 |
| blocked: pointGoes | 44 | 44 | 0 | 1.1e-13 | up | 0.1091 |
| blocked: harm | 42 | 0 | 42 | 4.5e-13 | down | -0.0301 |

Site groups: 35 landed: harm,harmDeltaV,pierce,pointGoes; 35 blocked: harm,pierce,pointGoes,transferred; 31 landed: harm,pierce,pointGoes,transferred; 13 landed: harm,harmDeltaV,pierce,pointGoes,transferred; 8 landed: harm,pierce,pointGoes

A1 (before the first difference, differing / identical): finisher 40% / 25%; state up->down 40% / 27%; fell 24% / 15%; surge 77% / 72%; focus 100% / 96%; strategy 100% / 96%

A2 (first differing step, 146 jobs, against all steps): a man rising 1% / 2%; a man down 38% / 4%; a man out 1% / 1%; a blow in flight 97% / 61%; a stagger 7% / 5%; a crawl 3% / 1%; a pin 1% / 3%; both up, no blow 1% / 31%; phases events 52, step 94

The state ledger's first difference: 12 up->out at another time (later 4, sooner 8); 9 down->out at another time (later 2, sooner 7); 7 none against up->out; 7 up->out against none

Gate: 146 not covered; one-way sites not declared: landed: pierce; landed: pointGoes; landed: harm; landed: transferred; landed: harmDeltaV; blocked: pierce; blocked: pointGoes; blocked: harm; blocked: transferred; readings not declared: none

### M3: `weapons.js:EDGE_PROOF.joules*0.95`

FAIL: 188 of 528 jobs differ; 8 site(s) moved one way of 26 (8 of 6+ jobs tested); B passes (p 0.3860, 437 tests judged, 1514 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| blocked: cut | 98 | 98 | 0 | 6.3e-30 | up | 0.0433 |
| blocked: transferred | 95 | 0 | 95 | 5.0e-29 | down | -0.0042 |
| landed: cut | 80 | 80 | 0 | 1.7e-24 | up | 0.1126 |
| landed: transferred | 75 | 1 | 74 | 4.0e-21 | down | -0.0027 |
| landed: harm | 49 | 1 | 48 | 1.8e-13 | down | -0.0153 |
| blocked: harm | 39 | 0 | 39 | 3.6e-12 | down | -0.0149 |
| landed: depth | 30 | 30 | 0 | 1.9e-9 | up | 0.0979 |
| landed: harmDeltaV | 16 | 0 | 16 | 3.1e-5 | down | -0.0109 |

Site groups: 49 blocked: cut,transferred; 34 blocked: cut,harm,transferred; 25 landed: cut,depth,harm,transferred; 14 landed: cut,transferred; 13 landed: cut,harm,harmDeltaV,transferred

A1 (before the first difference, differing / identical): glance 65% / 47%; surge 78% / 70%; focus 100% / 95%; strategy 100% / 95%; armourWear 5% / 1%; diveRoll 1% / 1%

A2 (first differing step, 188 jobs, against all steps): a man rising 1% / 2%; a man down 2% / 4%; a blow in flight 98% / 61%; a stagger 4% / 5%; a crawl 1% / 1%; a pin 1% / 3%; both up, no blow 1% / 31%; phases step 164, events 24

The state ledger's first difference: 21 up->out at another time (later 8, sooner 13); 21 up->down against up->out; 17 none against up->out; 15 up->out against none

Gate: 188 not covered; one-way sites not declared: blocked: cut; blocked: transferred; landed: cut; landed: transferred; landed: harm; blocked: harm; landed: depth; landed: harmDeltaV; readings not declared: none

### M4: `physics/config.js:WORLD.impact.referenceKg*0.95` (a landing constant the move touched)

FAIL: 1 of 528 jobs differ; 0 site(s) moved one way of 0 (0 of 6+ jobs tested); B passes (p 1.0000, 0 tests judged, 1951 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|

Site groups: 1 sequence: glance -> broken

A1 (before the first difference, differing / identical): halfSword 100% / 15%; crash 100% / 20%; bump 100% / 25%; deflect 100% / 36%; accessory 100% / 36%; parry 100% / 61%

A2 (first differing step, 1 jobs, against all steps): a blow in flight 100% / 61%; phases step 1

The state ledger's first difference: 1 up->out against up->down

Gate: 1 not covered; one-way sites not declared: none; readings not declared: none

### M4b: `physics/config.js:WORLD.rise.pushShare*0.95` (a constant of the rise, in M4's place, chosen by reach)

FAIL: 78 of 528 jobs differ; 0 site(s) moved one way of 21 (4 of 6+ jobs tested); B passes (p 0.0501, 76 tests judged, 1875 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| disarmed: time | 11 | 5 | 6 | 1.0e+0 | - | -7.88e-4 |
| clash: energy | 8 | 7 | 1 | 7.0e-2 | - | 1.28e-4 |
| clash: impulse | 8 | 5 | 3 | 7.3e-1 | - | 4.70e-5 |
| focus: time | 8 | 5 | 3 | 7.3e-1 | - | 0.0030 |
| bump: energy | 5 | 1 | 4 | - | - | -0.0011 |
| bump: impulse | 5 | 1 | 4 | - | - | -0.0012 |
| bump: speed | 5 | 3 | 2 | - | - | 8.98e-5 |
| pinning: time | 5 | 4 | 1 | - | - | 3.87e-4 |

Site groups: 11 disarmed: time,point[]; 9 disarmed: point[]; 8 focus: time; 6 clash: energy,impulse,along[],normal[],point[],slide[]; 5 pinning: time

A1 (before the first difference, differing / identical): pinning 79% / 0%; state down->rising 76% / 0%; held 73% / 0%; state up->down 94% / 25%; finisher 79% / 26%; fell 62% / 9%

A2 (first differing step, 78 jobs, against all steps): a man rising 79% / 2%; a man down 21% / 4%; a man out 3% / 1%; a blow in flight 5% / 61%; a stagger 21% / 5%; a crawl 23% / 1%; a pin 69% / 3%; phases step 76, think 2

The state ledger's first difference: 41 rising->down at another time (later 35, sooner 6); 18 rising->up at another time (later 15, sooner 3); 3 down->rising at another time (later 0, sooner 3); 3 down->out at another time (later 1, sooner 2)

Gate: 78 not covered; one-way sites not declared: none; readings not declared: none

### M5: the source move: 515af919 (candidate) against 37c54d48 (reference)

FAIL: 178 of 1056 jobs differ; 0 site(s) moved one way of 58 (10 of 6+ jobs tested); B passes (p 0.6118, 194 tests judged, 1759 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| disarmed: time | 24 | 13 | 11 | 8.4e-1 | - | 0.0014 |
| clash: energy | 22 | 15 | 7 | 1.3e-1 | - | 5.99e-4 |
| clash: impulse | 22 | 15 | 7 | 1.3e-1 | - | 2.52e-4 |
| focus: time | 14 | 2 | 12 | 1.3e-2 | - | -0.0018 |
| bump: energy | 13 | 7 | 6 | 1.0e+0 | - | 8.52e-4 |
| bump: impulse | 13 | 7 | 6 | 1.0e+0 | - | 4.94e-4 |
| bump: speed | 13 | 7 | 6 | 1.0e+0 | - | 3.58e-4 |
| pinBroken: time | 9 | 2 | 7 | 1.8e-1 | - | -0.0068 |

Site groups: 24 disarmed: time,point[]; 18 disarmed: point[]; 14 focus: time; 13 blocked: strikerDeltaV*,strikerShare*; 13 clash: energy,impulse,along[],normal[],point[],slide[]

A1 (before the first difference, differing / identical): state down->rising 75% / 0%; pinning 72% / 0%; held 66% / 0%; state up->down 83% / 26%; fell 61% / 9%; finisher 70% / 27%

A2 (first differing step, 178 jobs, against all steps): a man rising 76% / 2%; a man down 16% / 4%; a man out 2% / 1%; a blow in flight 14% / 61%; a stagger 16% / 4%; a crawl 18% / 1%; a pin 60% / 2%; phases events 2, step 176

The state ledger's first difference: 63 rising->down at another time (later 13, sooner 50); 31 rising->up at another time (later 2, sooner 29); 14 down->rising at another time (later 6, sooner 8); 3 up->out at another time (later 1, sooner 2)

Gate: 178 not covered; one-way sites not declared: none; readings not declared: none

### M5r: M5 judged with its own declared row (`mutation-rows/m5-move`)

PASS: 178 of 1056 jobs differ; 0 site(s) moved one way of 58 (10 of 6+ jobs tested); B passes (p 0.6118, 194 tests judged, 1759 not); every difference declared by 1 row(s)

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| disarmed: time | 24 | 13 | 11 | 8.4e-1 | - | 0.0014 |
| clash: energy | 22 | 15 | 7 | 1.3e-1 | - | 5.99e-4 |
| clash: impulse | 22 | 15 | 7 | 1.3e-1 | - | 2.52e-4 |
| focus: time | 14 | 2 | 12 | 1.3e-2 | - | -0.0018 |
| bump: energy | 13 | 7 | 6 | 1.0e+0 | - | 8.52e-4 |
| bump: impulse | 13 | 7 | 6 | 1.0e+0 | - | 4.94e-4 |
| bump: speed | 13 | 7 | 6 | 1.0e+0 | - | 3.58e-4 |
| pinBroken: time | 9 | 2 | 7 | 1.8e-1 | - | -0.0068 |

Site groups: 24 disarmed: time,point[]; 18 disarmed: point[]; 14 focus: time; 13 blocked: strikerDeltaV*,strikerShare*; 13 clash: energy,impulse,along[],normal[],point[],slide[]

A1 (before the first difference, differing / identical): state down->rising 75% / 0%; pinning 72% / 0%; held 66% / 0%; state up->down 83% / 26%; fell 61% / 9%; finisher 70% / 27%

A2 (first differing step, 178 jobs, against all steps): a man rising 76% / 2%; a man down 16% / 4%; a man out 2% / 1%; a blow in flight 14% / 61%; a stagger 16% / 4%; a crawl 18% / 1%; a pin 60% / 2%; phases events 2, step 176

The state ledger's first difference: 63 rising->down at another time (later 13, sooner 50); 31 rising->up at another time (later 2, sooner 29); 14 down->rising at another time (later 6, sooner 8); 3 up->out at another time (later 1, sooner 2)

Gate: 0 not covered; one-way sites not declared: none; readings not declared: none

### M6: another seed set (1001 to 1032), no change

NOT JUDGED: mode other, 1056 jobs paired by cell and seed rank (C, the bench, is slice O2-3's; until its mutation matrix is green no verdict is given); B passes: p 0.9284, max|t| 3.03, 1281 tests judged, 669 not (fewer than 8 non-zero differences)

Largest |t|: row longsword | n.beatenThrough 3.03 (adjusted p 0.9284); pair doppelsoeldner/plate | wounds.stab -2.96 (adjusted p 0.9594); row spear | mind.firstBlowMet 2.84 (adjusted p 0.9855); staff parrying/2.1m | mind.blowsPerSecond 2.76 (adjusted p 0.9948)

### M7: `weapons.js:PUNCTURE.joules*0.3` at seeds 1001 to 1032

NOT JUDGED: mode other, 1056 jobs paired by cell and seed rank (C, the bench, is slice O2-3's; until its mutation matrix is green no verdict is given); B FAILS: p 1.00e-4, max|t| 12.40, 1278 tests judged, 672 not (fewer than 8 non-zero differences)

Largest |t|: col samurai | point.through 12.40 (adjusted p 1.00e-4); duels | point.goesArmoured 12.34 (adjusted p 1.00e-4); col samurai | point.goesArmoured 11.17 (adjusted p 1.00e-4); col samurai | wounds.stab 10.76 (adjusted p 1.00e-4)

### M8: `weapons.js:PUNCTURE.joules*1.000000001`, no row

FAIL: 141 of 528 jobs differ; 9 site(s) moved one way of 9 (9 of 6+ jobs tested); B passes (p 0.0103, 150 tests judged, 1801 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| landed: pierce | 97 | 0 | 97 | 1.3e-29 | down | -4.31e-10 |
| landed: pointGoes | 97 | 0 | 97 | 1.3e-29 | down | -1.15e-9 |
| landed: harm | 93 | 93 | 0 | 2.0e-28 | up | 5.81e-10 |
| landed: harmDeltaV | 54 | 54 | 0 | 1.1e-16 | up | 5.66e-10 |
| landed: transferred | 48 | 48 | 0 | 7.1e-15 | up | 6.77e-10 |
| blocked: pierce | 44 | 0 | 44 | 1.1e-13 | down | -2.31e-9 |
| blocked: pointGoes | 44 | 0 | 44 | 1.1e-13 | down | -2.31e-9 |
| blocked: harm | 42 | 42 | 0 | 4.5e-13 | up | 6.02e-10 |

Site groups: 41 landed: harm,harmDeltaV,pierce,pointGoes; 39 blocked: harm,pierce,pointGoes,transferred; 31 landed: harm,pierce,pointGoes,transferred; 13 landed: harm,harmDeltaV,pierce,pointGoes,transferred; 8 landed: harm,pierce,pointGoes

A1 (before the first difference, differing / identical): finisher 41% / 25%; state up->down 42% / 27%; fell 25% / 15%; surge 77% / 72%; focus 100% / 96%; strategy 100% / 96%

A2 (first differing step, 141 jobs, against all steps): a man rising 1% / 2%; a man down 39% / 4%; a man out 1% / 1%; a blow in flight 99% / 61%; a stagger 6% / 5%; a crawl 3% / 1%; a pin 1% / 3%; phases events 59, step 82

The state ledger's first difference: 8 up->out at another time (later 1, sooner 7); 4 up->out against none; 4 up->out against up->down; 4 up->down against none

Gate: 141 not covered; one-way sites not declared: landed: pierce; landed: pointGoes; landed: harm; landed: harmDeltaV; landed: transferred; blocked: pierce; blocked: pointGoes; blocked: harm; blocked: transferred; readings not declared: none

### M8r: M8 declared by a row "any site, under 1e-6" (`mutation-rows/m8-float`)

PASS: 141 of 528 jobs differ; 9 site(s) moved one way of 9 (9 of 6+ jobs tested); B passes (p 0.0103, 150 tests judged, 1801 not); every difference declared by 1 row(s)

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| landed: pierce | 97 | 0 | 97 | 1.3e-29 | down | -4.31e-10 |
| landed: pointGoes | 97 | 0 | 97 | 1.3e-29 | down | -1.15e-9 |
| landed: harm | 93 | 93 | 0 | 2.0e-28 | up | 5.81e-10 |
| landed: harmDeltaV | 54 | 54 | 0 | 1.1e-16 | up | 5.66e-10 |
| landed: transferred | 48 | 48 | 0 | 7.1e-15 | up | 6.77e-10 |
| blocked: pierce | 44 | 0 | 44 | 1.1e-13 | down | -2.31e-9 |
| blocked: pointGoes | 44 | 0 | 44 | 1.1e-13 | down | -2.31e-9 |
| blocked: harm | 42 | 42 | 0 | 4.5e-13 | up | 6.02e-10 |

Site groups: 41 landed: harm,harmDeltaV,pierce,pointGoes; 39 blocked: harm,pierce,pointGoes,transferred; 31 landed: harm,pierce,pointGoes,transferred; 13 landed: harm,harmDeltaV,pierce,pointGoes,transferred; 8 landed: harm,pierce,pointGoes

A1 (before the first difference, differing / identical): finisher 41% / 25%; state up->down 42% / 27%; fell 25% / 15%; surge 77% / 72%; focus 100% / 96%; strategy 100% / 96%

A2 (first differing step, 141 jobs, against all steps): a man rising 1% / 2%; a man down 39% / 4%; a man out 1% / 1%; a blow in flight 99% / 61%; a stagger 6% / 5%; a crawl 3% / 1%; a pin 1% / 3%; phases events 59, step 82

The state ledger's first difference: 8 up->out at another time (later 1, sooner 7); 4 up->out against none; 4 up->out against up->down; 4 up->down against none

Gate: 0 not covered; one-way sites not declared: none; readings not declared: none

### M9: masking: M1 under M5's row (M1's candidate against the old source, judged with `mutation-rows/m5-move`)

FAIL: 419 of 1056 jobs differ; 9 site(s) moved one way of 66 (18 of 6+ jobs tested); B passes (p 0.8888, 543 tests judged, 1410 not); 168 job(s) not covered, 9 one-way site(s) not declared, 0 moved reading(s) not declared

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| landed: pierce | 183 | 0 | 183 | 1.6e-55 | down | -0.0267 |
| landed: pointGoes | 183 | 0 | 183 | 1.6e-55 | down | -0.0597 |
| landed: harm | 179 | 178 | 1 | 4.7e-52 | up | 0.0283 |
| landed: transferred | 104 | 103 | 1 | 1.0e-29 | up | 0.0320 |
| landed: harmDeltaV | 98 | 98 | 0 | 6.3e-30 | up | 0.0280 |
| blocked: pierce | 73 | 0 | 73 | 2.1e-22 | down | -0.1008 |
| blocked: pointGoes | 73 | 0 | 73 | 2.1e-22 | down | -0.1012 |
| blocked: harm | 69 | 69 | 0 | 3.4e-21 | up | 0.0279 |

Site groups: 72 landed: harm,harmDeltaV,pierce,pointGoes; 56 landed: harm,pierce,pointGoes,transferred; 53 blocked: harm,pierce,pointGoes,transferred; 23 landed: harm,harmDeltaV,pierce,pointGoes,transferred; 23 disarmed: time,point[]

A1 (before the first difference, differing / identical): state up->down 53% / 15%; finisher 48% / 15%; fell 35% / 4%; state down->rising 27% / 1%; pinning 25% / 1%; held 24% / 0%

A2 (first differing step, 419 jobs, against all steps): a man rising 28% / 2%; a man down 28% / 4%; a man out 1% / 1%; a blow in flight 68% / 61%; a stagger 9% / 4%; a crawl 6% / 1%; a pin 22% / 2%; both up, no blow 0% / 31%; phases events 100, step 317, think 2

The state ledger's first difference: 62 rising->down at another time (later 12, sooner 50); 26 up->out at another time (later 14, sooner 12); 25 rising->up at another time (later 1, sooner 24); 20 up->out against up->down

Gate: 168 not covered; one-way sites not declared: landed: pierce; landed: pointGoes; landed: harm; landed: transferred; landed: harmDeltaV; blocked: pierce; blocked: pointGoes; blocked: harm; blocked: transferred; readings not declared: none

### M13: `weapons.js:WEAPONS.staff.contactSeconds*0.95` (the 64 staff jobs: the staff contact time, read where it lands; its mass moves the settle before the smash, every job in its first second, which mode same refuses)

FAIL: 56 of 64 jobs differ; 2 site(s) moved one way of 4 (3 of 6+ jobs tested); B FAILS (p 2.00e-4, 4 tests judged, 401 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| landed: force | 47 | 47 | 0 | 1.4e-14 | up | 0.0383 |
| landed: harmDeltaV | 45 | 45 | 0 | 5.7e-14 | up | 0.0260 |
| blocked: force | 7 | 7 | 0 | 1.6e-2 | - | 0.0396 |
| staggered: seconds | 2 | 2 | 0 | - | - | 0.0408 |

Site groups: 45 landed: force,harmDeltaV; 7 blocked: force; 2 landed: force; 1 staggered: seconds; 1 staggered: seconds,effects*

A1 (before the first difference, differing / identical): accessory 75% / 0%; parry 7% / 0%; abandoned 2% / 0%; lodged 2% / 0%; heavy 5% / 13%; disarmed 2% / 13%

A2 (first differing step, 56 jobs, against all steps): a blow in flight 100% / 71%; phases events 56

The state ledger's first difference: 1 none against up->out

Gate: 56 not covered; one-way sites not declared: landed: force; landed: harmDeltaV; readings not declared: staff | blunt.peakForce; staff standing/1.5m | blunt.peakForce; staff standing/2.1m | blunt.peakForce

### M10: `physics/ballistics.js:BALLISTICS.air.density*0.95` (x1: a ballistic constant)

FAIL: 32 of 440 jobs differ; 0 site(s) moved one way of 10 (2 of 6+ jobs tested); B FAILS (p 0.0083, 42 tests judged, 2398 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| shot: energy | 8 | 8 | 0 | 7.8e-3 | - | 6.52e-4 |
| shot: harm | 8 | 0 | 8 | 7.8e-3 | - | -0.0011 |
| arrow: harm | 4 | 4 | 0 | - | - | 0.0014 |
| arrow: pierce | 4 | 4 | 0 | - | - | 0.0014 |
| clash: energy | 4 | 2 | 2 | - | - | 6.99e-6 |
| clash: impulse | 4 | 2 | 2 | - | - | 3.41e-6 |
| bladeBlock: cut | 1 | 0 | 1 | - | - | -3.47e-5 |
| bladeBlock: energy | 1 | 0 | 1 | - | - | -3.66e-5 |

Site groups: 8 shot: energy,harm,normal[],point[],to[]; 8 cannon: dir[],point[]; 7 arrow: normal[],point[]; 4 arrow: harm,pierce,normal[],point[]; 4 clash: energy,impulse,along[],normal[],point[],slide[]

A1 (before the first difference, differing / identical): loosed 50% / 0%; strategy 100% / 73%; focus 100% / 76%; alight 0% / 0%; died 0% / 0%; smothered 0% / 0%

A2 (first differing step, 32 jobs, against all steps): a blow in flight 25% / 50%; both up, no blow 75% / 35%; phases step 24, events 8

The state ledger's first difference: 3 down->rising at another time (later 3, sooner 0); 2 up->down against none; 2 down->out at another time (later 1, sooner 1); 2 rising->up at another time (later 1, sooner 1)

Gate: 32 not covered; one-way sites not declared: none; readings not declared: set x1 | shot.range; cell mech/gun | shot.range; cell mech/gun | shot.energy

### M11: `physics/config.js:WORLD.mount.avoid.swerve*0.95` (x1: WORLD.mount, friendlyAvoid's swerve)

FAIL: 6 of 440 jobs differ; 0 site(s) moved one way of 25 (0 of 6+ jobs tested); B passes (p 1.0000, 0 tests judged, 2440 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| blocked: along | 1 | 1 | 0 | - | - | 0.0103 |
| blocked: at | 1 | 1 | 0 | - | - | 2.40e-4 |
| blocked: bluntMix | 1 | 0 | 1 | - | - | -1.55e-7 |
| blocked: edgeShare | 1 | 0 | 1 | - | - | -7.60e-5 |
| blocked: energy | 1 | 1 | 0 | - | - | 0.0029 |
| blocked: force | 1 | 1 | 0 | - | - | 0.0014 |
| blocked: harm | 1 | 0 | 1 | - | - | -2.59e-5 |
| blocked: impulse | 1 | 1 | 0 | - | - | 0.0012 |

Site groups: 2 (the hashes, the end or the out only); 1 landed: along,edgeShare,energy,force,impulse,pointJoules,speed,square,strikeMass,transferred,edge[],normal[],point[],travel[]; 1 blocked: along,at,bluntMix,edgeShare,energy,force,harm,impulse,speed,square,strikeMass,through,transferred,edge[],normal[],point[],travel[]; 1 glance: normal[],point[]; 1 dazed: seconds,time,effects*

A1 (before the first difference, differing / identical): horseCrash 100% / 4%; weaponBroke 67% / 1%; drew 83% / 29%; unhorsed 50% / 3%; trampled 33% / 2%; impact 33% / 5%

A2 (first differing step, 6 jobs, against all steps): a man down 17% / 8%; a blow in flight 33% / 50%; a stagger 17% / 4%; both up, no blow 33% / 35%; phases step 6

Gate: 6 not covered; one-way sites not declared: none; readings not declared: none

### M12: `physics/flame.js:FLAME.man.trunk*0.95` (x1: the flame's table, the burn on a man's trunk; FLAME.torch.power is the view's only, flameview.js:559, and FLAME.man.burn, the fuel burnt off, moved no x1 job either, EQUAL 440 of 440)

FAIL: 4 of 440 jobs differ; 0 site(s) moved one way of 3 (0 of 6+ jobs tested); B passes (p 1.0000, 0 tests judged, 2440 not); no deviation row: any difference fails

| site | jobs | up | down | p | one way | median rel |
|---|---|---|---|---|---|---|
| bladeBlock: energy | 1 | 1 | 0 | - | - | 3.60e-6 |
| bladeBlock: impulse | 1 | 1 | 0 | - | - | 1.81e-6 |
| bladeBlock: speed | 1 | 1 | 0 | - | - | 1.79e-6 |

Site groups: 3 (the hashes, the end or the out only); 1 bladeBlock: energy,impulse,speed,normal[],point[]

A1 (before the first difference, differing / identical): panic 100% / 20%; drew 75% / 29%; alight 25% / 0%; dazed 25% / 6%; disarmed 75% / 65%; died 0% / 0%

A2 (first differing step, 4 jobs, against all steps): a blow in flight 25% / 50%; both up, no blow 75% / 35%; phases step 4

Gate: 4 not covered; one-way sites not declared: none; readings not declared: none

