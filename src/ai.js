// Fight AI: reads only what a fighter can see (distance, the opponent's strike
// starting, its own stamina) and issues the same commands a player would,
// choosing from its style's moves those that reach from where it stands.

import { fitSense, moveFit } from './movefit.js';
import { finishTarget, startFinisher, updateFinisher } from './finisher.js';
import { startLowStrike, updateLowStrike } from './lowstrike.js';
import { CROWD_GRID, crowdAnyAlong, crowdEach, crowdFirst, crowdNear, withCrowdGrid } from './crowdgrid.js';
import { ghostStill, joinTable, keepTable, keptInFull, TABLE_DUEL, tableEligible, tableOn } from './tableduel.js';
import { keepFearMap, nearestOnMap, readMap } from './fearmap.js';
import { aheadOfSlot, DRILL, fallIn, fromSlot, moveFormations, moveWings, volleyCalled, volleyDue, walkToSlot, WINGS } from './formation.js';
import { keepOrders, obeyOrder, orderedFocus, orderKeepsPlace } from './command.js';
import { DOCTRINE, doctrineFocus, doctrineKeepsPlace, doctrineMove, doctrineRide, keepDoctrine, sideDoctrine } from './doctrine.js';
import { finalChargeNerve } from './finalcharge.js';
import { BATTLE_GENERAL, guardSlot, isCommander, keepCommanders } from './battlegeneral.js';
import { P } from './body.js';
import { MOVES, pointRoomOf, POINT_ROOM, STRATEGIES, STYLES, moveRange } from './moves.js';
import { MAIMING, maimFear } from './maiming.js';
import { parryWilling, timedParryAt } from './parrykeen.js';
import { aimPoint, armGone, openVessel, inRiderArc, bladeFor, blockFor, bodyHarm, chinNow, couchedGap, crawlingAway, dazedShare, dropShield, dropWeapon, fightTier, guardReading, holdGuard, hostile, fillGrid, floorGrid, gridAround, inFight, legGone, legShare, limbGone, longPoint, nearestOpponent, perform, point, protectionAt, reachOf, goToGrips, shedStandard, sightAngle, staggerShare, startCrawl, startPickup, strikeThreat, throwPunch, toLocal, useMounted, WORLD, undeflectable, guardOverrun, fullSpec } from './physics.js';
import { vec, yawRotate } from './pose.js';
import { BLADES, cuttingWidth, edgeProofOf, edgeThrough, GUN, offHandAlong, pointThrough, pointWidthOf, stoppedBlunt, WEAPONS } from './weapons.js';
import { FACTIONS, factionOf } from './outfits.js';
import { castNet } from './physics/net.js';
import { diveRollOutlook, startDiveRoll, wantsDiveRoll } from './physics/diveroll.js';
import { STEPOVER } from './physics/stepover.js';
import { startThrow, throwChoice } from './physics/throwable.js';
import { pistolChoice, startPistol } from './physics/beltpistol.js';
import { BRUSH, brushScreens, heldOffAt } from './physics/brush.js';
import { expectedGap, gapChance, gapsOf, gapUnder, markGap, rigidAt } from './physics/gaps.js';
import { closestBetween, SPACING, toWorld } from './physics.js';
import { grapplingOf, shootable } from './physics/grappling.js';
import { hiltCrush, hiltMix } from './physics/arts.js';
import { handling } from './handling.js';
import { holdWing, reinFrom, ride, standToRider } from './riding.js';
import { askBrace, braceWanted, canSetForHorse } from './physics/setpoint.js';
import { slogCost, walkingDistance } from './physics/fieldworks.js';
import { nearestWalk, WALKFIELD } from './physics/walkfield.js';
import { atGun, serveGun } from './physics/artillery.js';
import { ladderApproach, raiseLadder } from './physics/ladders.js';
import { exposureOf } from './physics/cover.js';
import { heatStrain } from './physics/heat.js';
import { ammoLeft, bowArcFouled, comradeInLane, emptied, sightFrom } from './physics/ranged.js';
import { rayBlocked } from './physics/terrain.js';
import { addVolleyShock, flinchShare, NEAR_MISS, VOLLEY_SHOCK, volleyShockFelt, volleyShockShare } from './physics/suppression.js';
import { dismount, dismountReady, horseHealth, turretLaid } from './physics/mounted.js';
import { displayMoves, startDisplay } from './physics/display.js';

export const AI = {
  // Against a gun: close in (to `within` m, then fight), weaving (rad/s),
  // and charge from `chargeFrom` m, this often a second.
  gunRush: { within: 1.1, weave: 5, chargeFrom: 3, chargePerSecond: 1.5 },
  // Held in a collar tie, how soon a brawler ties up back (per second).
  tieBackPerSecond: 3,
  // In a big fight, how often (s) a fighter with nothing happening near him thinks.
  idleThinkEvery: 0.1,
  // Perception: in a big fight (WORLD.tiers: three or more), played as one man (`world.perceiver`: the man played, and
  // `world.view`, the camera that shows him, where there is one), the men the player can see deciding are thought for in
  // full; the rest, still in the physics as ever, decide at a slower beat and read the field round them less often. What
  // nobody perceives closely needs no more fidelity than its effect on what is seen. (No man played: everyone in full.)
  // A man is perceived:
  // - within `close` m of the man played, wherever he looks: near enough to be heard and felt, a few strides from being on
  //   him (the edge of Hall's "public distance", 7.6 m: Hall, The Hidden Dimension, 1966);
  // - within `sharp` m and in the view: the camera's frame (its horizontal field of view, `frameSlack` rad wider, for a man
  //   half in it as it turns), or, with no camera (headless), his own eyes' `side` rad either side of his facing (the edge of
  //   mid-peripheral vision, ~60°, where a body's form is still told: Strasburger, Rentschler & Jüttner, J. Vision 2011).
  //   25 m: how far an expert reads another man's movement for what he is about to do (a tennis receiver reads the server's
  //   arm and racket across the 23.8 m court: Abernethy & Russell, J. Sport Psychology 1987);
  // - within `sharp` m and fighting him (behind him too): his man, or a man after him or striking at him.
  // A man not perceived:
  // - in an exchange (WORLD.tiers' 'full'), still thinks every step: his answer to a blow and the next blow of a combination
  //   go by the step. (Thought for every other step, the far fights at Pyongyang's ladders went measurably slower: the
  //   battle decided 20-35 s later over three seeds. What is decided blow by blow is not thinned.)
  // - otherwise (coming on, holding his place, waiting his turn) thinks every `idleEvery` s: a choice among several takes a
  //   man 0.2-0.5 s (Hick, Q. J. Exp. Psychology 1952; Hyman, J. Exp. Psychology 1953), so a fifth of a second loses nothing
  //   he would have done;
  // - reads the field round him (fearTarget's: his side's state, the men round him, the strength before him, his general,
  //   the shock of a charge) every `appraiseEvery` s, not at every think: a look round. His fear settles toward it over
  //   AI.panic.settle (2 s) as ever.
  perceive: { close: 8, sharp: 25, side: Math.PI / 3, frameSlack: 0.15, idleEvery: 0.2, appraiseEvery: 0.3 },
  // Cohesion in a group fight (a side of WORLD.standard.minSide or more):
  // each fighter, deciding for himself as ever, leans slightly towards his
  // side's standard (see keepLeaders). Within `radius` m, plus `radiusPerSqrt`
  // × √(men standing), no pull; beyond it a pull growing to full over `ramp`
  // m: a sideways lean towards him (`strafe`, of a full sidestep) and, run
  // out ahead of him, an easing of the advance (`holdBack`, share of the
  // forward step given up). Never within `engaged` m of reach of his man:
  // the exchange decides then. Choosing whom to fight, a man near my leader
  // counts as `focus` m nearer for each m he is nearer him. (`radiusPerSqrt`: the radius of the ground a body of men keeps
  // grows as his spacing times √men: 1.8 m at AI.elbowRoom's ~2.7 m apart, three times the 0.6 of a knot ~1 m apart.) A shooter running
  // for room weighs each m a spot lies beyond that ground as `escape` m less
  // distance from his pursuer: the run away still wins, but bends homeward.
  // The retiarius's net: thrown from `from` to `to` m, at `rate` a second while there.
  net: { from: 1.3, to: 3.2, rate: 1.2 },
  // A grenade carried (physics/throwable.js throwChoice; where and at whom: the throwable's own `ai`): looked for at `rate` a
  // second (a man takes a moment to see his chance, not the first frame it comes), never with an enemy within `melee` m (locked
  // in a fight, he fights); while he throws he stands.
  throwable: { rate: 0.8, melee: 3 },
  // A man going to take up his fallen standard runs to it from further than `runFor` m.
  // Weighted heavily: a man keeps with his leader (and picks men near him) before going off on his own fight.
  cohesion: { radius: 1.6, radiusPerSqrt: 1.8, ramp: 2.5, strafe: 0.8, holdBack: 0.9, engaged: 0.8, focus: 0.6, escape: 0.5, runFor: 1.5 },
  // A side's leader (its standard's bearer, its general), when the AI has him and he has no place in the ranks (a rider,
  // a man of a loose army), keeps with the body of his men rather than going on at the enemy ahead of them
  // (keepWithHisMen): he goes no nearer the enemy than the man of them a `body` share of the way out from the
  // nearest (each man's distance to his own nearest enemy; 0.5, the middle one: at the main body, not before it),
  // give or take `slack` m. Held there, on foot he does not step forward; on a horse he rides on across the way to
  // them and not into it (riding.js reinFrom), reckoned from where his horse will be `foresee` s on at the pace it
  // closes with them (a horse at the gallop, 9 m/s, needs a second and more to be turned off its line: measured at
  // Pyongyang, a general held from the moment he was level with his men's middle still rode 7 m past it). The enemy come to him, within both reaches and `engaged` m (the
  // cohesion's), he fights where he is; and as his men close, the line he may come to closes with them, so he comes
  // to hand-to-hand when they do. Only with `minMen` of his men or more on their feet (fewer are not a body to keep
  // with). A general led from among his men, not before them: the chanyu among his riders, Surena with his horse
  // archers; the commander who rode out ahead of his own was the one cut off (Publius Crassus at Carrhae).
  // (His kit is his men's way of fighting too: a shooter leading shooters keeps his bow, WORLD.standard.shooters.)
  // (These are AI.general's `body`, `slack`, `foresee`, `engaged` and `minMen`, set with the rest of it below.)
  // Passive: runs from anyone nearer than `safeDistance` m, at a run while stamina is over `runWhile`.
  passive: { safeDistance: 3.5, runWhile: 0.2 },
  // A gunman running for room: points `stride` m away in `directions`
  // directions, scored by distance from him, room to the edge (weighted)
  // and not running past him (weighted); a fresh choice every `rethink` s.
  gunKite: { stride: 2.5, directions: 16, wallMargin: 0.7, roomWeight: 0.8, pastWeight: 2.5, rethink: 0.4 },
  bodyShotShare: 0.2,
  // The share of a weapon's thrusts at the body laid at the thigh instead (moves.js, aimZone), before he reads the kit: at
  // an unarmoured man a few (the body is the bigger mark and the surer kill); at one whose breast and head turn the point
  // and whose thighs do not, the armour sense weights it up (an elite's thrusts at a dō over bare thighs go mostly low).
  thighShare: 0.1,
  // Armour sense: a trained man fights the kit in front of him as well as his drill. What of a move's harm gets through that
  // man's kit where it is aimed (harmThrough) is reckoned as the physics meets it: an edge past the armour's proof, a point
  // past its puncture (weapons.js EDGE_PROOF, PUNCTURE) for a blow of `joules` (a hand weapon's cut ~100-170 J, its thrust
  // ~20-65 J: tools/weapon-strikes.js), an edge or point the armour stops landing as a blow (BLADES.stopped), a point's chance
  // of a gap in rigid armour. A move (or a place to aim it) that gets plainly less through than his drilled mix is made the
  // less, its share of that mix's mean raised to `power` × his sense (sensedWorth); none below `from` (WORLD.guardRead's
  // untrained: he swings as drilled), all of it from `full` (an elite: OUTFITS' tiers). Never raised past the drill: the drill
  // weighs what this reckoning cannot (a cut's two or three times a thrust's joules, how surely it lands). On a knight the
  // rising cut at the breastplate goes; on a samurai, whose lamellar takes a cut as a blow, he cuts as drilled; on an
  // unarmoured man every move gets through alike. (His own kit every man feels, read or not: a blow his harness turns he
  // takes on it rather than spend breath meeting it, guardWorth, AI.guardIntent.) (It was `power` 3 against the best move, under a linear reckoning of
  // the armour: a samurai at a samurai thrust 80% of the time at the thigh, and one who read nothing beat him ×2.7.)
  armourSense: { from: 0.3, full: 0.7, power: 1, joules: { swing: 120, thrust: 50 } },
  // `gapAim`: the share of his thrusts at a man in rigid armour (cut proof from BLADES.gaps.rigidFrom, at that zone) a man
  // who fully reads armour (armourSense 1) lays for where it parts (BLADES.gaps.aimFor: the armpit, the throat), not the
  // middle of the plate; the rest at the man, to drive him and open him (the user's call, 2026-11-09: a spear that always
  // struck the breastplate was no weapon against armour). Laid there, the point finds the opening as any point in a gap
  // does (physics/gaps.js: the kit's openings, his technique and skill); laid there only where that gets more through than
  // the point driven at the man (aimsForGap: not where a hand thrust stops in the mail under the gap as on the plate).
  gapAim: 0.5,
  // Seconds between attacks; pros throw ~40–60 strikes a round, in bursts.
  restMin: 0.9,
  restRange: 2.0,
  rangeSlack: 0.12,
  // Pelvis-to-pelvis distance beyond arm reach the AI stands at: the lead
  // hand then lands near full extension, when it is fastest.
  rangeExtra: 0.2,
  // Closing into range: full pace until this far (m) beyond his working range, then easing to `approachFloor` of it.
  approachBrake: 1.0,
  approachFloor: 0.35,
  // Kickers hold a little further out than punchers.
  kickerExtra: 0.15,
  // Charges per second at range, per unit of the style's rush weight: at
  // 0.006 about one every two minutes, more for the charging styles.
  rushPerWeight: 1.5,
  // A display (physics/display.js) is made at a man no further than this (m) beyond where it may begin: past it he would not see it.
  display: { within: 6 },
  // A charge after the bow (ranged.charge) runs until he is within this share of the sword's reach.
  chargeInto: 1.1,
  // A man who charges (inputs.charging) runs in from this far (m) beyond his reach.
  charging: { runFrom: 1.5 },
  // Pressure spells: how long one lasts, and how often they start per
  // second per unit of the style's pressure share.
  pressureSeconds: 4,
  pressureSpellsPerShare: 0.25,
  // Seeing a strike start and moving: ~0.2 s for an untrained man, ~0.1 s
  // for an elite boxer, who reads the shoulder before the glove moves.
  // How quickly he reads it is trained perception first (his skill: the anticipation drilled into him), his fitness second (a
  // fit man's eyes and nerves are no slower for the fight), and the wind gone out of him last (`tired` s more at no stamina):
  // `read` = `base` + skill × `skill` + exercise × (1 − `skill`) (an ordinary skill of 0.5 and a fighter's fitness read as the
  // fitness alone used to: ~0.8), and reactionTrained s off it (readingOf).
  reactionSeconds: 0.15,
  reactionTrained: 0.08,
  reactionJitter: 0.04,
  reading: { base: 0.25, skill: 0.75, tired: 0.04 },
  // A grappler and a blow (grappleUnder): he answers it going under it to his man `under` × his grappling (grapplingOf) of the
  // time he answers at all, with his style's way in (a shot, the clinch); a shot is chosen `whileStriking` times as readily
  // while his man has a blow out (the shot timed under the punch).
  // A shot seen coming is met with a blow down into the head `counter` × his reading of the time (shotCounter), an upward blow
  // (uppercut, knee, rising elbow) `upward` times as readily as his others.
  grapple: { under: 0.45, whileStriking: 3, counter: 0.8, upward: 4 },
  // Breaking off his own blow for one seen coming home first (ai.js breakOff): `chance` × his reading of blows (physics.js
  // guardReading) ^ `power`, times what the blow would do through his kit (guardWorth); judged home `meet` of each blow's
  // extension, misjudged by up to `error` s (a novice's to a master's). The masters' "strike first, but never into his
  // blow": a sword saint does not trade cuts with a rōnin (he took his thrust square through his own, 2026-12-02).
  breakOff: { chance: 0.9, power: 2, meet: 0.8, error: [0.12, 0.03] },
  // Guarding on two axes (the user's design, 2026-12-02): how much he MEANS to guard is his kit's, how WELL his skill's.
  // - Intent: a blow is met with the guard (WORLD.guardRead chance) as much as it would get through his kit (guardWorth), to
  //   `power`, felt by every man in his own harness: a bare man wants his guard up, a man in plate puts his breath into his own
  //   blows and takes theirs on the steel. A man who cannot read a blow still means to guard: `untrained` of a master's will
  //   to (his reading ^ WORLD.guardRead power lifts it to all), and gets a guard that does not follow the blow (physics.js
  //   blowRead: null) for it.
  // - Quality: his reading (physics.js blowRead) puts the guard on the line; a master re-times a held guard to each blow
  //   (parrykeen.js timedParryAt `held`: fresh again, the deflect's window, no staleness) where a novice holds it up `linger`
  //   s ([novice, master], by his reading) after the last blow, going stale in his arms (WORLD.deflect holdFor, guardHold).
  // - Rhythm: a blow turned on his blade is his opening: his next blow within `counter` s ([novice, master], by his reading)
  //   (the parry-riposte; the kendō oji-waza).
  guardIntent: { power: 1, untrained: 0.5, linger: [1.6, 0.35], counter: [0.35, 0.03] },
  // A weapon art (the player's: weaponarts.js) comes disguised: seen `readLate` s later than a plain blow, and met with the
  // guard (WORLD.guardRead's chance) `guardRead` times as often; its read once guarded is physics.js blowRead's.
  art: { readLate: 0.12, guardRead: 0.5 },
  // A couched point carried in at a run is watched, not answered, until it
  // is within `couchedWatch` m of him (its gap, physics couchedGap): from then
  // the reaction runs as to any blow starting.
  couchedWatch: 0.6,
  // A long point (physics longPoint: a couched lance; a thrust with a weapon WORLD.longPoint m long or more) is answered off
  // its line: a sidestep (weight `sidestep` among the style's defences), a straight step back
  // (`stepBack` of its weight) and the guard (`guard`) far less. And while a couched point comes at
  // him he does not walk onto it: he holds his ground, watching it, until he steps off its line.
  offLine: { sidestep: 1.2, stepBack: 0.15, guard: 0.3 },
  // How much more often a straight punch to the head is slipped than the
  // style's overall mix says (the mix includes body shots, which cannot be).
  slipPreference: 3,
  // A heavy blow (a weapon of `heavyMass` kg or more counts as fully heavy;
  // a loaded heavy strike as `loaded`) is seen and got out of the way of:
  // up to `defend` more likely to be answered, and answered by moving (slip,
  // lean back, step back; weighted up to `move` times, and open to anyone)
  // rather than by blocking (weighted down to `block` of itself).
  evadeHeavy: { heavyMass: 4, loaded: 0.6, defend: 0.6, move: 3, block: 0.4 },
  // Going in on a man whose blow is heavy (heaviness `heavy` or more: a great weapon, a loaded stroke, one that would beat his
  // guard), a fighter already coming forward too fast to stop may dive under it into a forward roll (physics/diveroll.js), now
  // and then (`chance` of such answers, × his training), only if his own body would roll it cleanly (diveRollOutlook), and off
  // the line by `aside` rad, away from the weapon, so as to come up past the man and not into him.
  diveRoll: { heavy: 0.5, chance: 0.3, aside: 0.5 },
  // A guard held up is let go for a blow that would come through it by this share or more (physics.js guardOverrun: the blow's
  // momentum against what his arms, his blade or his shield arm hold): he gets out of its way instead, as from any heavy blow.
  guardFails: 0.5,
  // Driving himself on past his breath (decide: physics/overdraft.js `overdraw`): while his side has been shot into within
  // `underFire` s and his man is more than `short` m beyond both their reaches, and only for a push he can finish: the slog of
  // the ground still to cover (physics/fieldworks.js slogCost, at his walk) no more than the breath he has left above the
  // overdraft's floor (WORLD.overdraft). Further off than that in deep mud, driving himself on would only drop him in a faint
  // halfway (and a man in plate rises slowly from the plough): he goes on as fast as his breath pays (physics.js spentPace)
  // and drives himself for the last stretch. (On firm ground the walk asks little: there he drives himself all the way.)
  overdraw: { underFire: 5, short: 1 },
  // Going to grips (goesToGrips): his man within both their reaches and `within` m, his best blow getting less than `through` of its
  // harm through the man's kit, at `rate` a second.
  grips: { within: 1, through: 0.25, spent: 0.25, footing: 0.85, rate: 0.5 },
  // To the half-sword (keepHalfSword; a weapon with a `halfSword` grip, weapons.js: the long sword): the bind won, his man's blade
  // parried or deflected off him (physics.js 'parry', 'deflect'), he lets go of the grip with his left hand, takes his blade by
  // the middle and goes in for a gap, as the armoured fight of Liechtenauer's tradition (Ringeck, Talhoffer) has it, if:
  // - his man is still out of line for `change` s or more (reeling from the deflect, physics.js reel; his parried stroke
  //   still coming back; broken open): the time it takes to change the grip and step in (the left hand off the grip and
  //   onto the blade and the hilt up, ~0.3-0.4 s in fencers in harness: three or four frames at ten a second), so a weak
  //   parry that leaves the other man his guard is no opening for it and a strong deflect is;
  // - he weighed the bind within `fresh` s of it (he decides on it, not a second later);
  // - his man is within his reach and `within` m (a step);
  // - his man's kit turns his ordinary blows: the half-sword's point, laid at the throat or the armpit (harmThrough, `placed`),
  //   gets `gain` times or more of its harm through that man's kit than the best of his ordinary cuts and thrusts does (on a
  //   knight in plate and a closed helm ~0.31 against ~0.13; on a samurai in his harness ~0.68 against ~0.43; on a man with
  //   his face or his body bare the two are alike and he fights on with the edge and the long point, as a man does who can
  //   reach flesh);
  // - and then `take` × his armour sense of the time (armourSense: a man who does not read kit fights as drilled).
  // Once at it he stays close (`closeShare` of the thrust's reach) and thrusts for the gaps, the grip taken first, for `hold` s
  // after the last bind he won, until his man gets more than `leave` m beyond his reach.
  halfSword: { change: 0.35, fresh: 0.25, within: 0.6, gain: 1.5, take: 0.85, closeShare: 0.85, hold: 5, leave: 0.9,
    // A clash (physics.js clashWeapons `struck`: both blades met mid-stroke, neither a parry) is a bind too, the half-sword's
    // way in for the man who has the stronger of it (the user's call, 2026-11-26): the blades pressed on each other at the
    // meeting, the same force on both, each man's hands hold it at the lever out to where his blade is met (`along`), so the
    // one met nearer his hands has the strong of his blade on the other's weak (Liechtenauer's stark and schwach, Ringeck's
    // gloss of the Fühlen). He goes on from it only when the other man's lever is `strong` × his or more (met in the first
    // half of his blade against the other's second: the strong on the weak, not two blades met alike), and only when the
    // time is there for it: his man's stroke still coming back as long as his own and `change` s or more (outOfLine).
    clash: { strong: 1.5 },
    // Which guard of the half-sword (weapons.js `halfSword`, its `low`: Ringeck's four, high and low here) he stands in, by
    // the gap that is open from it (halfGuardFor): each guard's thrust at each of its marks, as much of it as gets through
    // the man's kit there (harmThrough), × `covered` where the line from his point in that guard to the mark passes within
    // `clear` m of the man's blade or his hands (his guard lies across it: a point laid there is put on his blade, not in the
    // gap). Not by chance. He changes guard only for one `keep` × the better (the arms take time going from one to the other).
    guard: { covered: 0.25, clear: 0.06, keep: 1.2 },
    // The murder-stroke (moves.js `mordschlag`, the hilt swung onto his helm) is weighed beside the half-sword's thrust from
    // the same bind, its prior `murder` against the thrust's 1: then as any blow is, by how much of each gets through the
    // man's kit (senseArmour, harmThrough of the cross's blow on the helm against the point at the gaps): on a closed helm
    // the blow's blunt through the padding against a point that finds the sights or glances off the visor.
    murder: 1 },
  // A game plan lasts this long (s, plus up to `strategyRange`) before a rethink.
  strategySeconds: 20,
  strategyRange: 20,
  strategyMinimum: 6, // s a new plan is kept before hurt or finishing may change it
  // Heavy attacks: extra share when the opponent is hurt and there to be finished.
  finishingHeavy: 0.15,
  neutralDistance: 1.8, // m kept from an opponent who is down or rising
  // The longer weapon: hold this far (m) inside my reach and outside his;
  // he is coming in when the gap closes faster than `closingSpeed` (m/s);
  // then a burst of `burstMin` + up to `burstRange` × burstiness attacks.
  range: { inside: 0.12, outside: 0.25, closingSpeed: 0.4, burstMin: 2, burstRange: 2 },
  // A long weapon's room (moves.js pointRoomOf, as the player's: control.js CONTROL.spacing): his man inside where its
  // striking part begins, he gives ground at `pace` of his footwork (blade.retreatSpeed's: at 1 a sword's surge, 1.8, ran him
  // down) and strikes nothing with the weapon's head until the man is `room` m past that line again. A man he cannot shake off
  // in `patience` s (a wall behind, a faster man pressing) is struck all the same, haft and all: it outlasts a sword's surge
  // (blade.surgeSeconds); at 1 s he struck haft-first at the end of nearly every one. Not looked at for `forget` s (his man
  // down, a spell elsewhere), the patience starts again. A blow begun with his man within `lungeFrom` m beyond the line is
  // made planted (physics.js: no lunge's step, which carried the point past him). Spear v dao, 16 bouts: thrusts that touched
  // with the haft alone 53 of 112 before, 10 of 67 after; pierce a thrust 5.1 J to 9.5. In the ranks he gives at most
  // `rankGive` m behind his place (formation.js; files ~1.2 m apart: into the room of the rank behind, not through it), then
  // stands and strikes from there.
  pointRoom: { pace: 1.4, room: 0.15, patience: 2, deep: 0.7, deepPatience: 0.5, forget: 0.25, lungeFrom: 0.5, rankGive: 0.5 },
  // Point in line (stopThrust): a man whose weapon outreaches his man's (by more than blade.outreachedBy) and whose style
  // thrusts with its head, his man coming in on him at `closing` m/s or more, thrusts to meet him: thrown when the gap
  // they will have closed to as it comes out (closing speed × its extendUntil) lies between where its striking part
  // begins (pointRoomOf; his hand for a short weapon) and its reach, his step with it included. Thrown whatever his rest
  // after his last blow (the point held in line is no effort), while he has `wind` of his stamina. Each man coming in is read in time once (for `memory` s) as often
  // as readingOf × `read`: a levy throws too soon or too late, a master meets him on the point. Spear v sword, the sword
  // man surging in from outside the spear's reach: met at the point, not let in to stand inside it.
  stopThrust: { closing: 0.6, wind: 0.15, read: 1.1, memory: 0.6 },
  // A point held in line (pointInLine): a man wary of a longer weapon whose point is on him (a thrusting weapon outreaching
  // his by blade.outreachedBy, its point toward him, no blow of it out or coming back) does not surge onto it when his
  // wait is up: he edges to `draw` m inside where its head reaches to draw the thrust, and goes in the moment it is out
  // and missed or beaten off the line (the openings: recovering). As often as his reading × `wait` (a master waits for
  // the point to be displaced, a levy rushes it and is met on it, AI.stopThrust); no longer than `most` s past his wait.
  // (Yari v katana, the sword man surging at a point in line on his timer: run onto it, or let in to the shaft, by chance.)
  pointInLine: { wait: 1, draw: 0.15, most: 6 },
  // Choking up (chokeUp): a man with a two-handed thrusting weapon no longer than `longest` m overall (a spear, a yari, a
  // naginata, a halberd; not a pike, a lance or a kontos, too long to work in hand), his man come `inside` m within where
  // its head begins to strike, slides his hands up the shaft (physics/polegrip.js, as fast as a hand runs along a rail):
  // the main hand to `keep` of the haft behind the head, and never so near that the leading hand would sit on it (its
  // spacing, and WORLD.grip headClear), the butt run out behind him. A short thrust from there, the point where the man
  // is; less reach, the lunge planted (AI.pointRoom lungeFrom). Slid back out once the man is `room` m beyond the long
  // grip's line again. (The spearman shortening his grip on a man who has passed the point: Japanese sōjutsu and the
  // European half-staff alike.)
  // Only for a style that fights mostly with the point (`thrusts` of its head blows' weights or more: the spear, the yari, the
  // halberd; not the naginata or the guandao, cutting weapons whose sweeps a short grip only cramps: naginata v katana
  // 11–9 before, 4–16 choked).
  // (`longest` 3.65: the war spear's 2.6 m, the yari's 2.7, the qiang's 2.9 and the horseman's qiang's 3.6 are choked; Qi's
  // long spear's 4.8, the ashigaru's long pole's 5.4 and the pike's 5, held a third of the way up, are not: a man inside
  // them is the files' to meet.)
  chokeUp: { keep: 0.35, longest: 3.65, inside: 0.1, room: 0.05, thrusts: 0.5 },
  // Giving ground with the longer weapon (holdTheRange, makeRoom; open ground only, not from a place in the ranks): back
  // and off the line, at `offLine` of his footwork sideways (× his skill, 0.5 + it), the side kept while he gives; with
  // the edge of the floor or a wall within `wallProbe` m behind him, along it to whichever side is clear for `sideProbe`
  // m, backing no more than `alongBack` of his footwork. (Straight back, a spearman in a 6 m ring was in its corner
  // inside two of a sword man's surges, and stood there under the sword.)
  giveGround: { offLine: 0.8, wallProbe: 1.2, sideProbe: 1.4, alongBack: 0.2 },
  // Picking a weapon up: as far as he will go for one (m); it must be this
  // much nearer him than any of them (unless it is at his feet), and not
  // with a blow coming at him; he stoops for it this near (hips to weapon, m), and
  // when it lies no deeper than `reachDown` m below his feet (a hand stooping reaches the ground he stands on, not
  // the bottom of a ditch: he goes down to it first).
  // `eagerness`: chance per second, when one is there for the taking, that he goes for it.
  pickup: { enabled: true, maxDistance: 3.5, margin: 0.3, atFeet: 0.7, stoopAt: 0.55, eagerness: 1.5, shieldClear: 2.5, reachDown: 0.3 },
  // A mixed fighter's spells in one style (s, give or take half).
  mix: { seconds: 10 },
  // Holding the last man down: how near his chest (m, hips to chest) to kneel, and how many hold at once.
  pin: { reach: 0.55, pinners: 2 },
  // Fear and confidence: how much stronger one side's shots are than the
  // other's (ratio of threats) makes for full confidence or full fear;
  // how many clean shots felt before experience weighs as much as the look
  // of the man; and what confidence (+1) or fear (−1) does to the fight.
  confidenceRatio: 2.5,
  // Fear, panic and adrenaline. `fear` 0..1 follows (over `settle` s) a
  // target made of feeling outmatched (`outmatched` × fear from nerve) and
  // of being hurt (`hurt` × the worst of brain strain, blood lost, gunshot
  // harm and knockdowns, `perKnockdown` each), less the armour's courage.
  // Past `breakAt` he may break (`rate`/s at full fear) into the passive
  // style — unless adrenaline is over `adrenalineHolds`. He comes out once
  // fear is under `calmAt` for `calmSeconds`, or adrenaline surges.
  // Crawling away: a panicked man hurt past `from` (his worst of hurtShare
  // and his legs' damage) goes down on his knees at up to `rate` a second
  // (scaled by how far past), much less with adrenaline in him (`adrenaline`:
  // the share it takes away at full). Crawling, he keeps going away from the
  // nearest enemy, `away` m at a time.
  // He keeps the way he chose for `rethink` s, or till within `arrived` m of it.
  // At a wall he crawls along it only with an enemy within `pressed` m.
  // A broken limb alone (an arm, a leg that will not bear him; `limbFrom` of
  // legShare and `perArm` for each broken arm) puts a man on his knees too,
  // panicked or not, at up to `limbRate` a second.
  crawl: { from: 0.45, rate: 0.8, adrenaline: 0.9, away: 3, rethink: 1.5, arrived: 0.6, pressed: 2, limbFrom: 0.45, limbRate: 0.5, perArm: 0.6 },
  // `standardDown`: fear, for every man of a side, while its standard lies
  // fallen (or, without one, for `leaderLostFor` s after its leader falls).
  // `brokenArm` / `brokenLeg`: fear for each arm or leg of his broken.
  // A weapon is fear in itself, the more the deadlier (WEAPONS threat:
  // fists 1, a knife 2.2, a sword 3–4.9, a gun 5–7): `armed` at full for one
  // `lethalSpan` deadlier than what he holds himself (his own counted at
  // `ownWeapon`: a sword in your hand is comfort against a sword, not
  // against a rifle). Being outmatched — by size and strength (nerve) or by
  // the weapon — multiplies the rest: × (1 + `mismatch` × how outmatched).
  // The weapon is feared at full within `dreadNear` m of its reach, fading
  // out over `dreadFade` m beyond; a bow or gun beyond that is still
  // `dreadAtRange` of it (men stood under volleys; few broke at the first).
  // Until he has felt it (`proven` clean blows taken), a weapon is feared at
  // `unproven` of that, and the mismatch multiplier at `unprovenMismatch`:
  // a man does not break at the sight of a sword before a blow has landed,
  // as often he does after one.
  // In the ring, unarmed (a sport, a referee, a bell), fear is `ring` of it.
  // A drilled man still in his ranks (gear.drill, a slot) fears `drilled` of
  // it: the files at his shoulders, and the training (legions broke seldom).
  // A man who has broken once breaks the easier: `breakAt` falls by
  // `brokeBefore` each time, to `breakAtLeast`.
  // `felt`: all a man's fear, whatever its cause, × this (set lower on the user's call, 2026-11-05: men a little steadier everywhere).
  panic: {
    felt: 0.85, settle: 2, outmatched: 0.5, hurt: 0.9, perKnockdown: 0.22, breakAt: 0.86, rate: 0.42, adrenalineHolds: 0.55, calmAt: 0.4, calmSeconds: 3, standardDown: 0.35, leaderLostFor: 6,
    brokenArm: 0.2, brokenLeg: 0.3, armed: 0.35, lethalSpan: 4, ownWeapon: 0.92, dreadNear: 1.5, dreadFade: 5, dreadAtRange: 0.3, drilled: 0.7, unproven: 0.4, unprovenMismatch: 0.75, proven: 2, mismatch: 0.7, ring: 0.45, brokeBefore: 0.06, breakAtLeast: 0.5,
  },
  // Routs. Few battles are fought to the last man: as a side's men fall
  // and crawl off, fear runs through the rest. In a side of at least
  // `minSide`, each man fears `losses` at full as the share of his side down
  // goes from `lossesFrom` to `lossesFull` (down: out or crawling off; the
  // broken are not counted lost while they are on the field, for they may
  // rally, and men who see them run feel it through contagion, not through
  // the side's tally: else each man breaking anywhere frightens every man
  // everywhere, and a side goes all at once with few of it hurt), and `contagion` for each of his
  // own he sees broken within `within` m (up to `contagionMost`). The share
  // lost is of the side's strength, not its heads (each man as much as he
  // was worth at the start, AI.strength): the best of a side going down takes
  // more of its heart than as many of the rest. A broken
  // man of such a side runs for his own rear; at the field's edge (within
  // `edge` m) with no enemy within `clearOf` m he has fled: out of the battle,
  // and he does not come back. History has most battles end so.
  // Contagion: a comrade breaking and running is the most frightening thing
  // a man in a line can see. Each broken man of his own within `within` m
  // counts in full within `close` m, fading to nothing at `within`; one well
  // behind him (more than `behindFrom` m back, by his side's front) he hardly
  // sees, `behind` of it (a man running back through the ranks is in front of
  // those behind him, and is seen: the rear feels a front that breaks).
  // `follow`: a man beside a runner (within `beside` m) may go with him: a
  // chance a second of `rate` at full fear for each runner beside him (up to
  // `followMost` of them), from fear `from` (a steady man does not run because
  // his neighbour does; a frightened one does), less discipline's `discipline`
  // share of it at full (Qi's law: the squad of a man who ran died with him).
  // So a weak line that starts to go, goes all at once: the domino.
  // How the broken go (in a battle on a closed field: not level mode, whose
  // stages have their own rout). A man who breaks goes one of two ways,
  // decided as he breaks:
  // - `crawl`: down on his hands and knees, crawling away (out of the fight:
  //   a man on his knees is no longer a soldier). The chance is `share`, and
  //   `hurt` more at full hurt (hurtShare, his legs'), `tired` more with his
  //   stamina spent, `afraid` more as far past breaking as his fear goes, up
  //   to `most`: the wounded and the spent go down, the merely frightened run.
  //   A crawler who reaches the edge with nobody within `clearOf` m has
  //   crawled off the field.
  // - else he runs, and a broken man's flight is no charge: a stumbling jog,
  //   looking back, at `pace` of the run he would charge at (fear takes the
  //   legs: men who ran from a field ran badly, and were cut down from behind).
  // `rally`: a runner who gets clear (at the field's edge, nobody within
  // `clearOf` m) does not stand there. Often he finds his nerve and comes
  // back: a chance of `chance`, less `hurt` of it at full hurt, `again` of
  // that for each time he has come back already, never more than `most`
  // times (so a battle still ends: each man comes back at most twice, and
  // breaks the easier each time, AI.panic brokeBefore). Else he goes, off the
  // field and out of the battle (not drawn: gone, as men who fled were).
  // A man who comes back comes back with his fear at `nerve`, felt `steadied`
  // less for `steadyFor` s (he has talked himself into it); and for `shaky` s
  // he is hesitant: he goes in at `pace` of his steps and never at a run,
  // hangs back as a man `hesitant` afraid would (morale hesitate) and covers
  // up `guard` less (his mind is on the way out). Broken again, he runs
  // again: scared, run, return, scared, his back to the enemy half the time —
  // a side that has started to go fights badly, and does not stand at the
  // edge of the field in a line doing nothing.
  // A side beaten (battleend.js: its defeat called, world.verdictPending, or
  // the verdict against it) knows it: each of its men fears `beaten` more,
  // and a runner of it comes back `rally.beaten` as often. So a broken army
  // streams away rather than trickling back in, and a rally is rare.
  rout: {
    minSide: 4, losses: 0.35, lossesFrom: 0.3, lossesFull: 0.75, beaten: 0.3, contagion: 0.1, contagionMost: 0.3, within: 5, close: 1.5, behind: 0.35, behindFrom: 1, edge: 1.6, clearOf: 4,
    follow: { beside: 3, rate: 1.3, followMost: 2, from: 0.3, discipline: 0.9 },
    pace: 0.7,
    // A man who breaks gives up defending: no guard held, no block, and (`shieldDrop` of the time) the shield thrown
    // away to run the faster (the Greeks' rhipsaspis, the 'shield-thrower'); struck from behind as he runs.
    flight: { shieldDrop: 0.7 },
    crawl: { share: 0.15, hurt: 0.9, tired: 0.35, afraid: 0.4, most: 0.85 },
    rally: { chance: 0.65, beaten: 0.25, hurt: 1, again: 0.5, most: 2, nerve: 0.35, steadied: 0.35, steadyFor: 8, shaky: 10, pace: 0.6, hesitant: 0.7, guard: 0.5 },
  },
  // How much fight there is in a man, as another sizes him up at a glance
  // (strengthOf): his weapon's harm, its reach, his armour, a horse under
  // him, his training and his size, and the state he is in. Each a factor,
  // 1 for a bare-handed, fit, ordinary man on foot, unhurt and unarmoured:
  // - `weapon`: what he holds, WEAPONS threat (fists 1, a knife 2.2, a sword
  //   3–4.9, a gun 5–7) to this power: a sword makes a man about twice as
  //   much to face as bare hands; a gun a little more again;
  // - `reach`: per metre of reach past his bare arm (a spear keeps a sword off);
  // - `armour`: × (1 + `armour` × his kit's protection, the mean of blunt, cut
  //   and pierce): plate (0.8) about double, brigandine 1.9, a hemp vest 1.1;
  // - `mounted`: on a horse: above you, ten times your weight, and fast. Men
  //   on foot dreaded horse, the more so men who had never seen one;
  // - `skill`: × (1 + `skill` × (his skill − 0.5)): a samurai (0.7–0.85) over a levy (0.25);
  // - `size`: his muscle over `muscleKg` (a fit 70 kg man's), to this power:
  //   strength, not weight (armour is counted above; age and want show here:
  //   a thin old levy has three quarters of a young raider's);
  // - `hurt`: × (1 − `hurt` × how hurt he is, hurtShare);
  // - `broken`: a man broken and running is this share of what he was (nobody fears a back);
  //   one down on his knees or crawling, `down` of it.
  strength: { weapon: 0.6, reach: 0.3, armour: 1.2, mounted: 2.5, skill: 1.2, size: 1, muscleKg: 28, hurt: 0.8, broken: 0.2, down: 0.1 },
  // Perceived relative strength (standingFear): each man weighs the knot of
  // enemies before him (those round the nearest of them) against himself and
  // the comrades round him, every man by strengthOf, each counted in full
  // within `group` m of the middle of his own knot and fading out over
  // `groupFade` m more. The log of their strength over ours is the gap: within
  // `parity` of even (e^0.25: a quarter stronger either way) it is nothing, and
  // morale is as it would be; past it, fear grows to `fear` over `span` more
  // (e^0.9: ×2.5), and the stronger side is steadied as much, down to
  // −`steady` (a samurai among frightened levies is sure of himself; the
  // levies are not). It is felt as they come: in full with the nearest of them
  // within `near` m (a few strides: a charge that close is upon him), fading
  // to nothing at `sight` m (a charge seen coming across a square frightens
  // before it lands: men broke at the sight of it). The same weighing in a duel, one
  // against many and a battle: only who is there differs. Heads count only so
  // far: no more than `most` men of a knot can get at a man at once (the places
  // round him at striking distance: waitingTurn), so a knot of more is
  // weighed as `most` of its average man. Three on one is three times one man's
  // strength; thirty on one is not ten times that, and a knot of elites is not
  // outweighed by a crowd of levies for being a crowd.
  standing: { group: 3, groupFade: 3, near: 6, sight: 16, parity: 0.25, span: 0.9, fear: 0.5, steady: 0.25, most: 4 },
  // m: how far a man may have moved from where the think's grids hold him (thinkAll: companyFear, standingFear look for the
  // men round him there) while the men think: a rider getting down steps WORLD.mount.dismount `beside` (0.9 m) off his
  // horse's side, his hips from the saddle; twice that, for room. Each look reaches this much further into the grid.
  fieldSlack: 2,
  // m: how far a rider's hips may be, on the floor, from his horse's middle (`mount.at`), a seat well forward or back and leaning.
  seatSlack: 1.5,
  // How the fight is going (exchangeFear): in a battle (a side of `rout.minSide` or more), what most frightens a man is not
  // how many they are but how the killing goes: his side's men going down against theirs. Each side's men down (out,
  // crawling off: not the broken, who may rally, and not the fled), each by what he was worth (AI.strength), counted as
  // they go and forgotten with a half-life of `halfLife` s (a side that has stopped losing men takes heart again). The
  // exchange is the log of his side's recent loss over theirs, each with `prior` average men added (the first man down
  // is not yet a trend): within `parity` of even (e^0.2: a fifth more either way) nothing; past it, fear grows to
  // `fear` over `span` more (e^1.4: four to one at full), and a side cutting the other down is steadied the same way,
  // to −`steady`. Felt by every man of the side (word goes down a line fast: the cry that the left is broken),
  // and the men near the killing feel it again, nearer (AI.morale fallen, felled). A side many times the other's number
  // that loses four men for each of theirs is near breaking; one that trades evenly is not, whatever the heads.
  exchange: { halfLife: 30, prior: 2, parity: 0.2, span: 1.2, fear: 0.5, steady: 0.15 },
  // Numbers (numbersNerve): what the heads on each side do to a man's nerve, a little. Each doubling of theirs over ours
  // counts, but less each time: `most` × d / (d + `half`), d the doublings (two to one: 0.15 of nerve, which runs −1..1;
  // ten to one, 0.23; never more than `most`). And only as much as the men of the many are a match for the men
  // of the few (their average strength over the few's, at most one: a knot of armoured knights hardly counts a crowd
  // of peasants, and the peasants take little heart from being many). Strength is weighed man against man where they
  // meet (standingFear); the exchange (exchangeFear) says how it goes. The same for the side that outnumbers: bolder, a little.
  numbers: { most: 0.3, half: 1 },
  // The general (keepGenerals): each side of at least `minSide` men (a
  // company or more; a handful of men, who all see each other, fight as one
  // knot round the standard and its leader, as before) has one man in command: the man played, while he fights (the player
  // leads his side); else its leader (the standard's: one who led in life, or
  // the man at its middle). His side forms on him: the rallying point the
  // loose men keep near (AI.cohesion) is where he stands, the standard beside
  // him; drilled men keep their places in the ranks (formation.js) and are
  // not drawn off. When an enemy still fighting comes within `threat` m of
  // him, the `guards` men of his own nearest him (loose men, within `guardFrom`
  // m: his household, his retinue) go for that man first: they put themselves
  // between him and the blow, as a lord's men did. Men within `heartWithin` m
  // who see him still on his feet take heart, `heart` off their fear (the
  // general in the thick of it). If he falls (out, fled, crawling off, or
  // broken and running), his whole side feels it, `fell` and `saw` more for
  // a man within `sawWithin` m of where he went down, fading over `fellFor`
  // s (armies broke at the cry that the king was dead: Hastings, Bosworth);
  // and command passes at once to the strongest man still fighting within
  // `successorWithin` m of where he fell (strengthOf: the best-armed, the
  // best-trained, the knight among the levies), else the nearest of them.
  general: { minSide: 8, threat: 5, guards: 3, guardFrom: 10, heartWithin: 8, heart: 0.06, fell: 0.2, saw: 0.15, sawWithin: 10, fellFor: 8, successorWithin: 8, body: 0.5, slack: 1, foresee: 1.2, engaged: 0.8, minMen: 3 },
  // Morale in a battle (a side of at least `rout.minSide`): what the men
  // round a man do to his fear, whoever they are. Within `near` m of him:
  // - no man of his own standing there (`alone`): fear; each who stands
  //   with him takes `support` off, up to `supportMost` (the files at his
  //   shoulders: men stood in a line who would have run alone);
  // - (more of them than of his own, and stronger: AI.standing, by strength, not heads);
  // - men of the other side in their places in a drilled body (formation.js):
  //   `formed` each, up to `formedMost` (a line that holds is frightening to run at);
  // - the killing round him, the exchange where he stands: his own falling
  //   (out, crawling off) against theirs. Each man down counts in full
  //   within `fallenNear` m, fading to nothing at `fallenWithin`, and in full
  //   when he goes, fading to nothing over `fallenFor` s; each by what he was
  //   worth to his side (AI.strength) against its average, from `worthLeast`
  //   to `worthMost` of an ordinary man (the samurai who led the rush cut down
  //   before you is worth three of the boys beside him: it is losing your best
  //   that breaks a side). More of his own down than of theirs: `fallen` for
  //   each more, up to `fallenMost`; more of theirs: `felled` off his fear for
  //   each, up to `felledMost` (men who see the enemy go down before them
  //   press on). Even, nothing: a line that trades blow for blow holds.
  // Afraid but not broken (fear 0..1), a man hesitates: he stands `hesitate.range`
  // m further off at full fear, presses `pressure` less, waits `tempo` longer between
  // attacks (most men in a melee hang back; the bold and the desperate do the fighting).
  // Discipline (a side's `discipline`, 0..1, set by its level: a fact about
  // that army — Qi Jiguang's law and drill; a coast garrison's none): his
  // fear is taken down by `discipline` of it at full, and he breaks the
  // later, `breakLater` of the way from breakAt to 1 at full (a man who
  // knows his squad will be put to death if he runs does not run).
  morale: { near: 2.5, alone: 0.12, support: 0.04, supportMost: 0.12, worthLeast: 0.5, worthMost: 3, formed: 0.1, formedMost: 0.4, fallen: 0.15, fallenMost: 0.45, felled: 0.1, felledMost: 0.3, fallenNear: 2, fallenWithin: 8, fallenFor: 12, shock: 0.4, shockFull: 0.3, shockFor: 10, hesitate: { range: 0.8, pressure: 0.8, tempo: 2 }, discipline: 0.6, breakLater: 0.6 },
  // Shock: what frightens beyond the harm it does (shockFear). Any man, any side.
  // - A gun going off near him (a 'shot': the powder's bang and flash and
  //   smoke): each heard startles him by `blast`, in full within `blastNear` m
  //   of the muzzle and fading to nothing at `blastFar` (the enemy's guns:
  //   his own he expects, and they fire away from him); the startle adds up
  //   and dies away with a half-life of `halfLife` s, and frightens him up to
  //   `blastMost`. Small for men used to it: a soldier who has stood in a line
  //   of guns flinches and goes on (men stood under volleys; few broke at the first).
  // - A horse coming at him (a rider of the other side at more than
  //   `horseSpeed` m/s, heading within `horseCone` (cosine) of straight at
  //   him): `horse` in full within `horseNear` m, fading to nothing at
  //   `horseFar` (half a tonne at a gallop: men on foot have always given way
  //   before it). Only the nearest such horse counts.
  // - `strange`: to a people who had never met it (FACTIONS `strangers`: the
  //   Inca, the Mexica: the Americas had no horse and no powder), each of
  //   these is `strange` times the shock. Why three: the Spaniards and the Inca
  //   tell alike how the first guns and horses struck the Andes. The Inca
  //   called the gun illapa, the thunder; at Cajamarca the crowd, thousands
  //   strong, ran from a few dozen horse and a falconet's shot until they threw
  //   down a wall in the crush, which no account has a European army do at a
  //   handful of shots. Within four years (Sacsayhuamán, 1536) the same people
  //   fought horse with pits and bolas: it was the strangeness, not the
  //   strength. Three makes a blast or a charge a frightening thing to them
  //   (near a third of the way to breaking alone) and leaves it a flinch to
  //   others; relative strength (AI.standing) already counts the horse's and
  //   the steel's real advantage, for everyone alike.
  // A rider's horse failing under him (mounted.js horseHealth): past `at` of the way down (or past `bleeding` while it bleeds fast)
  // he reins it in and gets down onto his feet before it falls with him; a lame horse is no less. Thrown off by a blow, as ever.
  dismount: { at: 0.7, bleeding: 0.5 },
  // Set for horse (physics/setpoint.js; keepBraces): a horse of the other side ridden faster than `speed` m/s, a man on foot with a
  // weapon that sets ahead of it within `within` m and `width` m of its line, and it upon him within `seconds` s at that speed
  // (time enough to set the point: WORLD.mount.setPoint `into`, and more): the front of them, the men within `depth` m of the
  // nearest (the first two ranks), set their points and face it; they stand up out of it `hold` s after no horse comes at them.
  // A horse coming on at `charge` m/s or more (a canter) they let come onto the point, no jab of theirs (it would lift the point
  // off the ground); slower, milling before them, they jab at it and its rider as the stance lets them. Looked again every `every` s.
  brace: { speed: 2.5, charge: 5, within: 30, width: 3, seconds: 3.5, depth: 2.2, hold: 1.5, every: 0.2 },
  // The flinch at a comrade cut down beside him (keepShock, think): a man who sees one of his own, within `within` m (in full
  // within `near`), lose a limb or his head (`severed`) or be killed outright (`killed`, of that), steps back with his guard up
  // and holds his blows for up to `seconds` s, then fights on: the startle of combat, not flight (the fear model and the rout
  // see to that). How long by how steady he is: × (1 - his kit's courage) × (1 - his side's discipline) × (1 - his skill); a
  // spell shorter than `least` s is none. A machine or a relentless man does not flinch, and nor does the man played.
  recoil: { within: 4, near: 2, seconds: 2, severed: 1, killed: 0.8, least: 0.3, backOff: 0.7 },
  // Getting his wind (catchBreath): a man blown, with no blow coming at him and not held, steps back out of his man's reach and
  // stands off, guard up, until he has it back: no timer, his own stamina and heat say when. Two men both blown stand off from
  // each other and the fight pauses (the lulls of a real fight: a few to tens of seconds of circling apart, then at it again);
  // a fresh man goes after a blown one, and is met if he comes into reach. In a battle's ranks the spent are relieved by the
  // man behind them instead (formation.js DRILL.spentBelow).
  // - below: stamina under this, he is spent (a quarter-to-a-third of the bar: the point where a man is breathing too hard to
  //   go on trading and his arms are already down to ~70% of their force: fatigueScale).
  // - hot: × his heat strain (physics/heat.js heatStrain, 0..1) added to `below`: a man hot past ~38.5 °C feels spent sooner
  //   (perceived exertion climbs with core temperature at the same work: Nybo & Nielsen 2001).
  // - until: he goes back in once his stamina is back to this (most of the bar: a man rests until he can go again, not just off empty).
  // - margin: m beyond his man's reach he stands off (a step's room: the other must close a stride to strike).
  // - pace: his footwork's share backing out (a measured step back, not a run: guard up, facing him).
  breather: { below: 0.3, hot: 0.4, until: 0.7, margin: 0.4, pace: 0.8 },
  // Hesitation before contact (holdShort): real lines of foot slowed and stalled a few paces short of the enemy and stood
  // glaring, shuffling, feinting, until somebody went in (Thucydides on hoplites drifting right; Napoleonic and ACW
  // accounts of lines halting at 30-50 paces to trade volleys rather than close; Goldsworthy's Roman lines pausing short of
  // contact; Keegan, The Face of Battle). Men in front went in first, the rest followed; trained men and fanatics did not
  // stall. A battle only (a side of rout.minSide or more), and only before he has been at grips (or `afterContact` s after).
  hesitation: {
    on: true,
    // The band: from the nearer of his working range and the other's reach, out `band` m more (two paces and a bit: the
    // gap the accounts give for lines halted face to face). He holds `holdOff` m outside reach (a long stride: he can step in or back).
    band: 2.5, holdOff: 1.1, slack: 0.25,
    // Quality, 0 (a levy) to 1 (an elite): his skill from `levy` (0.25: weeks of drill) to `elite` (0.7: OUTFITS' elite tier),
    // joined with his side's discipline (either alone makes a man go in). Hesitancy goes with (1 - quality) to `power`:
    // a regular (skill 0.5) stalls about a third as readily as a levy, an elite hardly at all.
    quality: { levy: 0.25, elite: 0.7, power: 1.5 },
    // How readily he stalls (0..1, the chance as he comes into the band): `base` for an untrained man at even odds (most of
    // a levy line stops short); + `fear` × his fear; + `odds` × the log of the other man's strength over his own (strengthOf:
    // armour, weapon, size) over `oddsSpan` (×2.7), either way (a peasant before a knight stalls; before a peasant less);
    // − `support` for each comrade within `beside` m (up to `supportMost`: the files at his shoulders); − `formed` in his
    // place in a drilled body; − `led` with his leader or general within `leaderWithin` m. All × (1 - his kit's courage).
    base: 0.9, fear: 0.6, odds: 0.25, oddsSpan: 1, support: 0.06, supportMost: 3, beside: 2.5, formed: 0.15, led: 0.12, leaderWithin: 6,
    // Stalled, he goes in at a chance a second of `go` × (1 - hesitancy) + `goLeast` (alone with his nerve: a levy at
    // hesitancy 0.9 waits ~8 s), + `push` with his leader near him (the officer behind the line), + `follow` once a comrade
    // within `beside` m has gone in (within `followFresh` s: men followed the first man in, they did not lead), less
    // `followTimid` of it at full hesitancy (a levy line follows its bold men in by ones and twos, not all at once). No
    // stall lasts past `longest` s (the press of the rear ranks pushed the front in at last).
    go: 0.3, goLeast: 0.04, push: 0.1, follow: 0.4, followTimid: 0.8, followFresh: 1.5, longest: 14, afterContact: 15,
    // Come at: any enemy in his band coming on at him at `metAt` m/s or more (a steady walk's half) ends it at once. The stall
    // is two lines each waiting for the other; a man who does not wait (an elite, a fanatic) is met where he arrives,
    // stepped in to as any man steps in to a blow he cannot stand still under, not waited for at the edge of reach.
    metAt: 0.6,
    // How he waits: shuffling up at `shuffle` of his pace to his holding distance; there, feints (a half step in and
    // back, `feint` of his pace, `feintRate` a second) and sways along the line (`sway` of his sideways pace).
    shuffle: 0.35, feint: 0.4, feintRate: 0.6, sway: 0.3,
  },
  // Rage instead of the flinch (recoilFrom): rarely, a man who sees a comrade cut down beside him does not step back but goes
  // for the killer, past fear, guard cut, every blow committed (the hero of the sagas and the furor of the chroniclers is
  // the exception the accounts name because it was rare). Only an elite (skill `skillFrom` or more: OUTFITS' elite tier) or a
  // frenzied man (gear.frenzy), only with his blood up (adrenaline `adrenalineFrom` or more: a knockdown scored or a hard
  // blow survived), and then at a chance of `chance` × how well he saw it (AI.recoil near/within). For `seconds` s he
  // knows no fear (knowsNoFear), goes for the killer whoever else is near, guards `guard` less, rests `tempo` as long
  // between blows, presses `pressure` times as often, stands `closer` m closer and loads up `heavy` more.
  rage: { skillFrom: 0.6, adrenalineFrom: 0.35, chance: 0.4, seconds: 6, guard: 0.6, tempo: 0.5, pressure: 2, closer: 0.2, heavy: 0.3 },
  shock: { blast: 0.06, blastMost: 0.15, blastNear: 4, blastFar: 16, halfLife: 5, horse: 0.1, horseNear: 3, horseFar: 10, horseSpeed: 3, horseCone: 0.7, strange: 3 },
  // An ambush (a side's `ambush`, physics.js createWorld: hidden men) is
  // sprung at its signal, when one of its men strikes, or when one of the
  // other side comes within `spotted` m of one (he is found out).
  ambush: { spotted: 1.5 },
  // Adrenaline 0..1: a surge on knocking a man down (`knockdown`) or on a
  // very hard blow survived (`hardHit` per unit of severity over `hardFrom`),
  // fading with `halfLife` s; how much a body surges depends on age, size
  // and sex (see adrenalineGain), and it takes away `nerve` of his fear in
  // an even fight, down to `nerveOutmatched` when hopelessly outmatched (no
  // rush of blood makes a man unafraid of a rifle). It holds him from
  // breaking over `holds` in an even fight, `holdsOutmatched` outmatched.
  adrenaline: { knockdown: 0.45, hardHit: 0.35, hardFrom: 0.6, halfLife: 35, nerve: 0.85, nerveOutmatched: 0.3, holdsOutmatched: 0.85 },
  // Fear per metre of reach the other has on me.
  reachFear: 0.6,
  // His weapon is out of line when it points this far off me (cosine).
  openingAngle: 0.5,
  experienceShots: 3,
  // `cadence`: a confident man works longer and moves less between, fear the reverse.
  confidence: { closer: 0.15, pressure: 1.0, tempo: 0.45, defend: 0.45, heavy: 0.08, cadence: 0.5 },
  // Team fights: a fighter facing an opponent already taken on by this many
  // team-mates looks for another, all else near equal (m of extra distance each).
  // Keeping to the man in front: every `every` s, a man of the other side `margin` m and `ratio` nearer than his own is taken instead;
  // a shooter who hits him draws him only from within `shooterWithin` m.
  retarget: { every: 0.3, margin: 1, ratio: 0.67, shooterWithin: 3 },
  crowdPenalty: 0.7,
  // The pursuit, in a battle: a broken man running is chased by those near him
  // (within `within` m), `chasers` of them at most; the rest let him go and
  // turn to whoever still stands to fight. A whole army did not run down one
  // fugitive: the winners kept their ground, and a few rode or ran after the runners.
  // (Within 14 m, three after one man: the winners went after the routed, and most of a battle's dead fell in the rout.)
  // How far a man goes after a runner is his wind's and his legs': `within` m fresh, less as his stamina falls, nothing at
  // `spent` (winners blown by the fight let the runners go: the chase ends of itself, not on a clock); a rider `mounted` times
  // as far (horse did most of the killing in a rout, and ran men down who could not outrun it); a man on foot after a runner
  // on a horse `outpaced` of it.
  pursuit: { within: 14, chasers: 3, spent: 0.2, mounted: 3, outpaced: 0.25 },
  // Yielding, in a battle: a broken man running on foot with an enemy within `cornered` m may give himself up, a chance a
  // second of `rate` times the most he is trapped by: `least` for being caught at all; his wind gone (stamina under
  // `spent`, in full at none); his hurt (`hurt` × hurtShare or his legs'); the field's edge at his back, a rider on him, or
  // `crowd` enemies about him (each in full: no way out). He throws down what he holds and stands, hands empty; whether the
  // man on him spares him is that man's army's quarter (AI.quarter). A man spared is left alone, a prisoner at the end; one
  // refused stands there and is cut down.
  yield: { cornered: 2.2, rate: 1.2, least: 0.35, spent: 0.3, hurt: 1, crowd: 2 },
  // Quarter: how often an army spared a man who had given up the fight (yielded, or lay helpless, crawling off broken or
  // down once his side was beaten), 0..1, by the side's own `quarter` (world.quarter: the level's or the setup's), else
  // `spare`. Most armies took prisoners (for ransom, labour, or because killing a man on his knees is hard); some did not.
  // Decided once for each man (fighter.spared), the first time it is asked.
  quarter: { spare: 0.8 },
  // Team-mates keep this far apart (m), and treat one within this far of
  // the line to their man as in the line of fire. `mateSpacing` is a man's in a formation's ranks (his place there is
  // the drill's: DRILL, muster.js). Out of the ranks, `elbowRoom` (keepElbowRoom, after every decision): a man keeps
  // his comrades `room` m off as he goes in and as he fights, sidestepping from each nearer than that (`push` of a full
  // sidestep for one at his side, less the further off) and, one before him, easing his advance (`hold`, the share of
  // the step given up for one at his back) rather than treading on his heels. Polybius (18.30): a legionary fighting
  // with the sword needed 3 ft clear to each side and behind, 6 Roman ft (~1.8 m) a man, against the phalanx's 3 ft:
  // room to swing and to give ground. That is a man's minimum in a held line; a fight out of the ranks, each man for
  // himself and nobody dressing on him, is looser still (Vegetius 3.14-15 asks 3 ft a file and 6 ft between the ranks of
  // a drawn-up line, a man's own ground ~1.8 m deep; out of the line he keeps that ground on every side): a loose fight
  // spreads out so; it does not pack into a knot. (`room` is what he keeps clear; the going in and the cohesion's pull
  // close it some: at 3.3 m the median man of Sekigahara, Rhodes and Agincourt's loose men stood 2.2-2.4 m from his
  // nearest comrade over their first 30 s, 2.5-2.7 once out of the drill's spacing (at 2.2 m, 1.7-1.8 and 1.8-2.0 m; 1.0
  // m before elbow room: tools/surround.js --spacing). `push` and `hold` are shares of a step, scale-free: a comrade's
  // nearness is counted as a share of `room`. A band pressed into a corner still packs: the press, physics/press.js.)
  mateSpacing: 1.0,
  elbowRoom: { room: 3.3, push: 2.5, hold: 0.9, queue: 8 },
  lineOfFire: 0.4,
  // m: in level mode a shooter holds his shot with a team-mate (the player among them) this near the line to his man: a shaft or a ball
  // does not fly true and the man moves as it comes. (Battles keep `lineOfFire`: their fingerprints.)
  shotLineOfFire: 0.9,
  // m: a heavy gun holds its shot at a man with a comrade this near him (and any bow or gun at a man at grips with ours).
  gunCrowd: 1.2,
  // s: a shooter who has held his shot this long for his own men in the way, his mark at grips with them, lets the bow
  // or the gun go and draws his sidearm to join them (heldTooLong): his shooting is done where the lines have met.
  holdShot: 4,
  // m: an arrow's drop and its spread at a long mark (and the mark on the move) want more room round him than a ball's.
  arrowCrowd: 2,
  // m: a comrade nearer than this on the line is not shot over (the man beside him, when the mark is off to that side:
  // the arrow cannot rise over his head so soon), nor a comrade on a horse at any range (physics/ranged.js overHeads
  // lifts over men on foot only). The man in the rank before him (DRILL's ~1.2 m) is shot over.
  overHeadsFrom: 1,
  // m: how far off a shooter looks for another mark when his own is fouled (clearMark).
  markWithin: 60,
  // A man holding his fire (a style's `ranged.holdFire`) walks on to his gun's effective range at this share of a full step.
  holdFireWalk: 0.6,
  pastTarget: 0.45, // m: a team-mate this close behind my man is in the line too
  kickClearance: 1.3, // m: no kicks or knees with a team-mate this close, beside or ahead
  // The crowd (physics/press.js). `leanWithin` (m, hips to hips): a comrade this near before him on the line to his man, and no way
  // round him (wayRound: no clear place at his shoulder), he closes on his back and leans in to get at the enemy, driving him on (the ranks behind bearing on the front: Agincourt, the
  // Roman centre at Cannae), rather than circling round a man he cannot pass (a body's depth ~0.3 m and an arm's bend).
  // `highGround`: circling his man, his circling's pace is weighted toward the higher side by this times the slope's fall
  // across his line (sin θ): on a 20% slope a man circling uphill goes ~1.3 times his pace, one circling down ~0.7, so the
  // pair drift round until he has the upper side. A little ground, taken when it costs nothing (the man above reaches down
  // onto the head and is the harder to shove: physics.js groundBrace, physics/press.js slopeHold).
  crowd: { leanWithin: 0.9, highGround: 1.5 },
  // Facing a longer reach (a sword, a baton, a spear) or a blade: keep out of
  // it, then surge. Outreached by this much (m) or facing an edge or a point
  // with nothing as long in hand, a fighter holds `margin` beyond the other's
  // reach, circling; after a wait (shorter when confident, at once when the
  // other has just thrown and is recovering) he surges in at `surgeSpeed`
  // × footwork, throws a burst of a few quick attacks, and retreats.
  blade: {
    outreachedBy: 0.25, margin: 0.3, slack: 0.12,
    surgeSpeed: 1.8, retreatSpeed: 1.4, surgeSeconds: 1.4,
    stepBackChance: 0.65,
  },
  // Cadence: every fighter alternates spells of moving (circling, nothing
  // thrown but into an opening) and of working (attacking, much of it in
  // quick bursts). Mean spell lengths (s) before the style, plan, temper
  // and nerve stretch them; how widely each fighter's temperament varies
  // (e^±spread on each trait); the gap between attacks in a burst (s); and
  // how readily a moving fighter jumps on an opponent recovering from a miss.
  cadence: { workSeconds: 4.5, moveSeconds: 1.6, spread: 0.45, burstGap: 0.1, openingChance: 0.7 },
  // A machine (`gear.machine`: a robot) never tires (physics.js: its stamina stays full), so it has no
  // reason to pause: no circling between flurries, no surge-and-retreat against a longer reach, one
  // attack after another as fast as its motors reset (`rest`: this share of a fresh man's pause after an attack).
  machine: { rest: 0.35 },
  // Pressing the fight (every AI fighter, against the player or another AI, in a bout or a battle): the old pace waited
  // ~1-3 s between blows and circled between spells, which a man at the pad (a blow tapped every few tenths of a second,
  // walking straight in) beat by simply attacking first and more often. A man who means to win: game plans weighted by
  // `plans`; his rest after a blow × `tempo`; spells of working × `work`, of circling × `move`; a man who walks into his
  // range is met at once, not circled (`meet`); a blow that misses (seen a reaction's time after it turns back), or a heavy
  // one he is committed to, is struck into within `punish` s (his cooldown cut to it); a man who gives ground is gone after at `chase` of his footwork (a surge's pace)
  // within `chaseWithin` m of his range; a guard held up against him for `guardFor` s is pressed: `guardHeavy` more of his
  // blows loaded (each blow on a guard costs it more breath: WORLD.guardHeld) and his rest × `guardTempo`; a lunging blow
  // (a move's `step`) is thrown from as far as `lunge` of what its step carries him in while it comes out; and a blow is
  // timed to where the two of them will be when it is out (`timing` of the speed they close at over its reach, when they
  // close faster than `timedFrom` m/s: a man coming in, not the in-and-out of footwork). Behaviour only:
  // nothing of his body, weapon or blows is changed, and every blow costs him its breath as ever. Gloves in a ring (a sport
  // paced over its rounds: ringBout) keep the sport's own pace, spells and timing (`tempo`, `work`, `move`, `timing`). `on`
  // false: the old AI.
  press: {
    on: true,
    plans: { outboxer: 0.5, pressure: 2, counter: 0.5, brawler: 1.5 },
    tempo: 0.75, work: 1.6, move: 0.35, meet: true, punish: 0.25, lunge: 0.8, timing: 0.6, timedFrom: 1,
    chase: 1.5, chaseWithin: 1.2, guardFor: 0.8, guardHeavy: 0.25, guardTempo: 0.7,
  },

  // A relentless man (`inputs.relentless`: a boss, Dunnottar's Noname and Lord Vaelen) knows no fear and gives no ground: he works without
  // the spells of circling, never steps back to keep his distance, retreats from no longer reach and makes no room for his own long weapon;
  // a blow at him is met with his guard, not a step back. `rest`: this share of a fresh man's pause after an attack (his wind is his body's,
  // body.js `inputs.aerobic`). Backed against a wall or the edge of his pen with his man before him, he steps out along it toward open ground
  // and the man: a wall within `wallProbe` m behind him (on the line from his man through him), a side clear for `sideProbe` m, at `outPace`
  // of his footwork forward while he goes. Never standing: his feet drive him on into his man at `drive` of his footwork at the least (a man
  // leaning into another, who is not shoved back by the other walking into him).
  relentless: { rest: 0.45, wallProbe: 1.0, sideProbe: 1.6, outPace: 0.6, drive: 1 },
  // A squad's men pick the man their own are on, up to this many of them (below).
  engageSlots: 3,
  // How many get at one man at once (waitingTurn): as many as there are places round him at striking distance, each man
  // a fighting `frontage` m from the next: ⌊2π × (his reach + the man's head) ÷ frontage⌋, `most` at the very most,
  // whatever the press of men behind. Men closing on one man fight shoulder to shoulder at the frontage a man fights in,
  // not at the loose elbow room he keeps from his comrades on the move (AI.elbowRoom room, 3.3 m): Polybius (18.30)
  // gives a legionary fighting with the sword 6 Roman ft (~1.8 m), room to swing and to give ground, the least a
  // swordsman fights in. So a katana's ~1.3 m holds four places, a yari's or a naginata's ~2.0 m five, a pike's five:
  // the long weapons strike from a second ring, between and over the swords' shoulders, and are counted with them, so
  // four swords in first leave a spear one place and five spears leave a sword none. A man surrounded is fought by a
  // few at a time: the rest cannot get at him for their own comrades' arms and blades (the old observation of one
  // against many, that no more than four or five can come at a man at once without fouling one another). The rest
  // hold `waitingDistance` m outside his reach and theirs, still and facing him (giving ground to a comrade before them:
  // AI.elbowRoom queue), until a place frees: the man ahead of them falls, is driven back past them, or turns to
  // another. Whoever is nearest his striking distance has the place. (A shooter at range is not at close quarters: not
  // counted, not held. `longest`, m: the longest reach looked for among the men ahead of him.)
  attackRing: { frontage: 1.8, most: 5, longest: 4.5 },
  // Men of a squad (formation.js, a drill with `squad`: Qi Jiguang's) pick the enemy their own are already on: each of them already
  // on him counts as `together` m nearer, up to engageSlots (several on one: the squad's local superiority).
  // A raider held off by one of their wolf-brushes (physics/brush.js) within `held` m (a stride or two) beyond a man's own reach is his to
  // strike, whoever he was on, if his weapon reaches `longFrom` m or more (a spear, a guandao): the langxian guards, the
  // spear kills (the Jixiao xinshu's order of the squad). The short arms (the shields' and the swords') leave him to
  // them while there is another raider to face, and keep the front against the rest: crowding in on him, they would
  // only stand in the spears' way (teamSpacing: no thrust through a comrade).
  // Going out to him, a man walks up to `strikeAt` of his reach (where a point lands: STYLES keepPoint) and strikes.
  squad: { together: 1, held: 2.5, longFrom: 1.6, strikeAt: 0.9 },
  // A wolf-brush's bearer holding a man (holdWithBrush): within `band` m of the distance it holds him at he stands; off
  // it, he steps in or gives ground at `give` of his footwork, the brush kept on him.
  // Held `thrustAfter` s (time for the squad's spears, ~0.6 s a thrust, to strike twice or three times: the Jixiao xinshu's
  // order, the langxian holds and the spears kill), he follows up with the steel head at the face (`thrust`, the style's
  // long thrust): the brush comes off him with it (physics/brush.js holdBrushes frees him), so once a hold.
  brush: { band: 0.25, give: 0.5, thrustAfter: 1.5, thrust: 'spearThrust' },
  waitingDistance: 0.5,
  // How often (per second) a waiting fighter looks for a less crowded man.
  refocusRate: 0.6,
};

/**
 * The game plan for now: survive when hurt, finish when the opponent is,
 * otherwise a weighted pick that holds for a while.
 */
function chooseStrategy(world, fighter, opponent, dt) {
  // Hurt means after a knockdown, not a passing stun: a plan is held, not flipped.
  const hurt = fighter.hurt > 0;
  const finishing = opponent.hurt > 0 || opponent.state === 'rising';
  fighter.aiStrategyFor = (fighter.aiStrategyFor ?? 0) - dt;
  // A new plan is kept at least `strategyMinimum` s before it can be flipped.
  const held = world.time - (fighter.aiStrategySince ?? -Infinity) < AI.strategyMinimum;
  let next = null;
  if (hurt && fighter.aiStrategy !== 'outboxer' && !held) next = 'outboxer';
  else if (!hurt && finishing && !['pressure', 'brawler'].includes(fighter.aiStrategy) && !held) next = world.random() < 0.5 ? 'pressure' : 'brawler';
  else if (!fighter.aiStrategy || fighter.aiStrategyFor <= 0) {
    const pressed = AI.press.on ? AI.press.plans : {};
    next = pickWeighted(Object.fromEntries(Object.entries(STRATEGIES).map(([key, plan]) => [key, plan.weight * (STYLES[fighter.style].plans?.[key] ?? 1) * (pressed[key] ?? 1)])), world.random);
  }
  if (next) {
    if (next !== fighter.aiStrategy) world.events.push({ time: world.time, kind: 'strategy', fighter: fighter.id, strategy: next, effects: [] });
    fighter.aiStrategy = next;
    fighter.aiStrategyFor = AI.strategySeconds + world.random() * AI.strategyRange;
    fighter.aiStrategySince = world.time;
  }
  return STRATEGIES[fighter.aiStrategy];
}

function pickWeighted(weights, random) {
  const entries = Object.entries(weights).filter(([, weight]) => weight > 0);
  let roll = random() * entries.reduce((sum, [, weight]) => sum + weight, 0);
  for (const [key, weight] of entries) {
    roll -= weight;
    if (roll <= 0) return key;
  }
  return entries[0]?.[0] ?? null;
}

/** One AI decision tick for every fighter not driven by the player. */
export function thinkAll(world, dt, playerIds = new Set()) {
  seeingField(world, () => thinkEach(world, dt, playerIds));
}

// The field as this think finds it: every man's hips in two grids (cells of a knot's reach, AI.standing group and
// groupFade, and of a man's sight, AI.standing sight), so that what a man sees round him (companyFear, standingFear) is
// looked for among the men near him rather than all of them, every man, every think (a battle's thousands of pairs).
// Only while thinkAll runs (`fieldSeen` its world): nothing moves while the men think.
const nearGrid = floorGrid();
const sightGrid = floorGrid();
let fieldSeen = null;
// The corners of the men in it (a side's walk field is asked for by its corner).
let fieldCorners = [];

/** Run `think` with the field as it is now held in the grids (thinkAll's think; a test's). */
export function seeingField(world, think) {
  try {
    fieldSeen = world;
    fieldCorners = [...new Set(world.fighters.map((fighter) => fighter.corner))];
    fillGrid(nearGrid, world.fighters, AI.standing.group + AI.standing.groupFade);
    fillGrid(sightGrid, world.fighters, AI.standing.sight);
    // And the crowd grid (crowdgrid.js) for the looks along a line and round a point: teamSpacing, shotFouled, finishTarget.
    return withCrowdGrid('think', world, think);
  } finally {
    fieldSeen = null;
  }
}

/** The men (indices) who may be within `radius` m of (x, z), from this think's grids (in index order if `sorted`); or null outside a think. */
function menAround(world, grid, x, z, radius, sorted = true) {
  return fieldSeen === world ? gridAround(grid, x, z, radius + AI.fieldSlack, sorted) : null;
}

// Each side's men still in the fight (inFight), counted once a think rather than by every man who weighs the odds (confidence):
// what each man was when counted (`was`, by id), and the man thinking now (`thinking`), the only one whose standing his own think
// can change (a man going down on his knees, a man fleeing the field), counted as he is now. Only while thinkEach's men think.
let headcount = null;

function countHeads(world) {
  const counts = new Map();
  const was = new Uint8Array(world.fighters.length);
  for (const other of world.fighters) {
    if (!inFight(other)) continue;
    was[other.id] = 1;
    counts.set(other.corner, (counts.get(other.corner) ?? 0) + 1);
  }
  return { world, counts, was, thinking: null };
}

/** After a man's think: his standing as it is now. */
function recountHead(fighter) {
  const now = inFight(fighter) ? 1 : 0;
  const before = headcount.was[fighter.id];
  if (now !== before) headcount.counts.set(fighter.corner, (headcount.counts.get(fighter.corner) ?? 0) + now - before);
  headcount.was[fighter.id] = now;
  headcount.thinking = null;
}

/** How many of a side still fight: from the think's count, or by counting. */
function standingOf(world, corner) {
  if (headcount?.world !== world || headcount.was.length !== world.fighters.length) return world.fighters.filter((other) => other.corner === corner && inFight(other)).length;
  let count = headcount.counts.get(corner) ?? 0;
  const man = headcount.thinking;
  if (man && man.corner === corner) count += (inFight(man) ? 1 : 0) - headcount.was[man.id];
  return count;
}

function thinkEach(world, dt, playerIds) {
  try {
    // With the table on, the sides' strength over the field (fearmap.js), for the men the player does not perceive.
    fieldMap = tableOn(world) && TABLE_DUEL.fearMap ? keepFearMap(world, AI.standing, strengthNow, inFight) : null;
    return thinkEachMan(world, dt, playerIds);
  } finally {
    headcount = null;
    fieldMap = null;
  }
}

// This think's map of the sides (fearmap.js), or null: the table off, works on the field, more than two sides.
let fieldMap = null;

/**
 * Whether a man not perceived is far from the fighting, by the map: no enemy in the fight within TABLE_DUEL `foeFrom` m of him.
 * False with no map, or for a man perceived (he is thought for in full).
 */
function farFromFoes(world, fighter) {
  if (!fieldMap || !fighter.unperceived) return false;
  const enemy = fieldMap.corners.find((corner) => corner !== fighter.corner);
  const found = nearestOnMap(world, fieldMap, enemy, fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2], (other) => knotEnemy(other, fighter) && other.state === 'up');
  return !found || found.apart > TABLE_DUEL.foeFrom;
}

function thinkEachMan(world, dt, playerIds) {
  keepGenerals(world, playerIds);
  keepLeaders(world);
  keepSides(world);
  springAmbush(world);
  keepShock(world, dt);
  keepBraces(world, playerIds);
  moveFormations(world, dt, hurtShare);
  moveWings(world, dt);
  // The player's orders to his side (command.js).
  keepOrders(world, dt);
  // A side that fights by doctrine: its picture of the field, for its pods (doctrine.js).
  keepDoctrine(world);
  // In a big fight, a fighter with nothing happening near him thinks ten
  // times a second (each on his own beat) rather than every step; and one the player cannot see deciding, less (AI.perceive).
  const staggered = fightTier(world) >= 3;
  const view = staggered ? perceptionOf(world) : null;
  headcount = CROWD_GRID.enabled && world.fighters.every((other, index) => other.id === index) ? countHeads(world) : null;
  // With the table on, only the most telling of the men he perceives are thought for and stepped in full (tableduel.js keptInFull).
  const inFull = tableOn(world) && view ? keptInFull(world, view, (fighter) => perceivedBy(view, fighter)) : null;
  for (const fighter of world.fighters) {
    if (playerIds.has(fighter.id)) continue;
    // Level mode: a dormant man (his section is not active) is not thought for; nor is a neutral one (corner 'grey': civilians, prisoners), nor one levelmode drives itself (`driven`: unaware, searching, following; levelmode/awareness.js).
    if (fighter.dormant || fighter.corner === 'grey' || fighter.driven) continue;
    // A man lying in ambush waits where he is, unseen, for the signal (springAmbush).
    if (fighter.hidden) continue;
    // Taken by surprise (WORLD.surprise): not yet awake to the fight, he stands where he was.
    if (fighter.unawareUntil !== undefined && unaware(world, fighter)) continue;
    // Broken open by a big deflect (physics/deflect.js breakOpen): he decides nothing, no guard, no block, no stroke, until it passes.
    if (fighter.brokenOpen > 0) {
      fighter.guardHeld = false;
      fighter.defence = null;
      continue;
    }
    const seen = perceivedBy(view, fighter) && (!inFull || inFull.has(fighter.id));
    fighter.unperceived = !seen;
    // An exchange far off and unperceived, decided by the table (tableduel.js): held to his man, no think step by step.
    if (tableOn(world) && keepTable(world, fighter, dt, { strike: openVessel })) {
      if (headcount) recountHead(fighter);
      continue;
    }
    // (A rider thinks every step, whatever his detail: a step his AI sets no goal for his horse, it goes by his footwork,
    // physics/mounted.js goalFromFootwork.)
    // (An exchange the player does not perceive, 'unseen' in the physics, is an exchange all the same: physics.js chooseDetail.)
    // A ghost (tableduel.js): a man on foot with no missile, unperceived and far off, is a pose (physics.js chooseDetail), thinks
    // on a slow beat, and fights by the table once at grips.
    fighter.ghost = (tableOn(world) && staggered && ghostStill(world, fighter)) || undefined;
    const exchanging = !fighter.ghost && (fighter.detail === 'full' || fighter.detail === 'unseen' || fighter.detail === undefined);
    const shooter = tableOn(world) && TABLE_DUEL.shooterEvery > 0 && staggered && !exchanging && !fighter.mount && STYLES[fighter.style]?.ranged && tableEligible(world, fighter);
    // (And far from the fighting, on foot with no missile: on a slower beat still, TABLE_DUEL farEvery.)
    const far = !fighter.ghost && !shooter && staggered && !exchanging && !seen && !fighter.mount && !STYLES[fighter.style]?.ranged && farFromFoes(world, fighter);
    // (And in an exchange the player does not perceive, on foot, with the table on: on TABLE_DUEL `unseenEvery`.)
    const unseen = tableOn(world) && staggered && fighter.detail === 'unseen' && !fighter.ghost && !fighter.mount ? TABLE_DUEL.unseenEvery : 0;
    const every = fighter.ghost && !fighter.mount ? TABLE_DUEL.ghostEvery : shooter ? TABLE_DUEL.shooterEvery : !staggered || fighter.mount || exchanging ? unseen : seen ? AI.idleThinkEvery : far ? TABLE_DUEL.farEvery : AI.perceive.idleEvery;
    if (every === 0) {
      // Cleared, so that once he is staggered he takes up his own beat, in his slot (owedBeforeSlot).
      fighter.aiOwed = undefined;
      if (headcount) headcount.thinking = fighter;
      think(world, fighter, dt);
      keepPlace(world, fighter);
      if (tableOn(world)) joinTable(world, fighter);
      if (headcount) recountHead(fighter);
      continue;
    }
    // Each on his own beat, in his own slot of it (thinkSlot), so each step thinks for its share of the men on each beat.
    // Come from thinking every step, he is owed as if his last think had been a beat before his slot (his first think on the
    // beat is over a whole beat, as ever); from another beat, what he was owed carries over.
    fighter.aiOwed = (fighter.aiOwed ?? owedBeforeSlot(world, fighter, every, dt)) + dt;
    if (!thinkSlot(world, fighter, every, dt) && fighter.aiOwed < every - 1e-9) continue;
    if (headcount) headcount.thinking = fighter;
    think(world, fighter, fighter.aiOwed);
    keepPlace(world, fighter);
    if (tableOn(world)) joinTable(world, fighter);
    if (headcount) recountHead(fighter);
    fighter.aiOwed = 0;
  }
}

/**
 * Whether a man of a side taken by surprise (physics.js createWorld `unawareUntil`, WORLD.surprise) is still unaware: till his
 * moment, unless struck (any part hit since the start) or an enemy on his feet comes within `near` m. Once awake, for good.
 */
function unaware(world, fighter) {
  const roused = world.time >= fighter.unawareUntil || fighter.hitAt.some((at) => at >= 0) || fighter.underFireAt !== undefined || world.fighters.some((other) => hostile(other, fighter) && other.state === 'up' && Math.hypot(other.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], other.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]) < WORLD.surprise.near);
  if (roused) fighter.unawareUntil = undefined;
  return !roused;
}

/**
 * Whether this step is his slot on a beat of `every` s: the steps of the beat are dealt out among the men by id, the same slot
 * whichever beat he comes from, so a step thinks for its share of each beat's men however many change beat together (a
 * company going to the ghosts on one look, a line coming within reach). Where a man's next think counted from his last (as
 * it did), the men who changed beat on one step kept thinking on one step: Sarhu at 600 men had steps with two dozen ghosts'
 * thinks and steps with none, 3 to 13 ms of think on a 0.5 s beat. (A man come from a slower beat, late for this one, thinks
 * at once, then keeps his slot.)
 */
function thinkSlot(world, fighter, every, dt) {
  const steps = Math.max(1, Math.round(every / dt));
  return ((world.steps ?? 0) + fighter.id) % steps === 0;
}

/** What a man taking up a beat now is owed: a beat, less a step, less the steps to his slot (so at his slot he is owed the beat). */
function owedBeforeSlot(world, fighter, every, dt) {
  const steps = Math.max(1, Math.round(every / dt));
  return (((world.steps ?? 0) + fighter.id + steps - 1) % steps) * dt;
}

/**
 * What the player perceives this think (AI.perceive): the man played (`world.perceiver`) where he stands, the view (the
 * camera's, `world.view` { eye: [x, z], ahead: [x, z], half: rad }, or his own eyes'), and the men he is fighting. Null
 * with nobody played, or him out of it, and no large battle's camera to go by: then every man is thought for in full.
 */
const NOBODY_ENGAGED = new Set();

function perceptionOf(world) {
  const id = world.perceiver;
  const man = id === undefined || id === null ? null : world.fighters[id];
  const spec = AI.perceive;
  if (!man || man.state === 'out' || man.fled) {
    // A large battle watched, or gone on with after the man played fell (tableduel.js watchPlace): what the camera takes in,
    // about the place it looks at; nobody is fighting the watcher.
    const camera = world.view;
    if (!tableOn(world) || !camera?.at) return null;
    return { id: -1, at: camera.at, eye: camera.eye, ahead: camera.ahead, cos: Math.cos(Math.min(Math.PI, camera.half + spec.frameSlack)), engaged: NOBODY_ENGAGED };
  }
  const at = [man.x[P.pelvis * 3], man.x[P.pelvis * 3 + 2]];
  const facing = yawRotate([1, 0, 0], man.yaw);
  const camera = world.view;
  const eye = camera ? camera.eye : at;
  const ahead = camera ? camera.ahead : [facing[0], facing[2]];
  const half = camera ? camera.half + spec.frameSlack : spec.side;
  // Fighting him: his man and whom he strikes at, and whoever is after him or striking at him.
  const engaged = new Set();
  if (man.focus !== undefined) engaged.add(man.focus);
  if (man.punch) engaged.add(man.punch.target);
  for (const other of world.fighters) if (other.focus === man.id || other.punch?.target === man.id) engaged.add(other.id);
  return { id: man.id, at, eye, ahead, cos: Math.cos(Math.min(Math.PI, half)), engaged };
}

/** Whether the player perceives this man deciding (AI.perceive); every man, with no perception (perceptionOf null). */
function perceivedBy(view, fighter) {
  if (!view || fighter.id === view.id) return true;
  const spec = AI.perceive;
  const x = fighter.x[P.pelvis * 3];
  const z = fighter.x[P.pelvis * 3 + 2];
  const apart = (x - view.at[0]) ** 2 + (z - view.at[1]) ** 2;
  if (apart <= spec.close * spec.close) return true;
  // (A man across the field who has picked him out is not yet fighting him.)
  if (apart > spec.sharp * spec.sharp) return false;
  if (view.engaged.has(fighter.id)) return true;
  const dx = x - view.eye[0];
  const dz = z - view.eye[1];
  return dx * view.ahead[0] + dz * view.ahead[1] >= view.cos * Math.hypot(dx, dz);
}

/**
 * Each side's rallying point (world.leaders), from its standard: the man
 * bearing it (in his hands or on his back), or, fallen, the standard where
 * it lies, and the man nearest it, whose first care is to take it up. A
 * side without a standard follows a leader; when he is out, the man nearest
 * where he fell takes over. Only sides big enough have one (world.standards).
 */
function keepLeaders(world) {
  world.leaders = {};
  for (const [corner, standard] of Object.entries(world.standards ?? {})) {
    const side = world.fighters.filter((fighter) => fighter.corner === corner && inFight(fighter));
    if (!side.length) continue;
    const leader = world.fighters[standard.leader];
    let bearer = null;
    let lying = null;
    if (standard.kind) {
      // A fallen leader lets the standard go: from his hands, or off his back.
      if (leader.state === 'out' && leader.weapon?.held && leader.weapon.spec.flag) dropWeapon(world, leader, 'dropped');
      if (leader.state === 'out' && leader.wornStandard && !leader.wornStandard.shed) shedStandard(world, leader);
      bearer = side.find((fighter) => (fighter.weapon?.held && fighter.weapon.kind === standard.kind) || (fighter.wornStandard && !fighter.wornStandard.shed)) ?? null;
      if (!bearer) {
        lying = world.debris.find((debris) => debris.weapon === standard.kind && !debris.taken && world.fighters[debris.owner]?.corner === corner) ?? null;
        // Lost altogether (it never is, but): the leader as without one.
        if (!lying) standard.kind = null;
      }
    }
    // The side's general (keepGenerals), while he fights: the man it forms on.
    const general = generalOf(world, corner);
    if (!standard.kind) {
      // No flag: the general is the leader; his fall is felt as a general's (generalFear), not twice.
      bearer = general ?? (leader.state === 'out' ? nearestTo(side.filter((fighter) => fighter.state === 'up'), point(leader.x, P.pelvis)) ?? leader : leader);
      if (bearer !== leader && !general) standard.lostAt = world.time;
    }
    if (bearer) standard.leader = bearer.id;
    // Where they rally: the standard where it lies (taking it up comes first), else the general, the standard beside him.
    // A side that fights by doctrine has nobody to form on (doctrine.js): its men keep with each other, on the middle of its
    // foot, so the line goes forward as one and not back to a leader in the reserve.
    const drilled = sideDoctrine(world, corner) && DOCTRINE.line.together ? doctrineMiddle(side) : null;
    const at = drilled ?? (lying ? lying.x : general ? point(general.x, P.pelvis) : point(bearer.x, P.pelvis));
    // The man going for it keeps going while he can, rather than two turning back and forth.
    // (Not a man crawling, nor one without the hand to carry it: maiming.js.)
    const able = side.filter((fighter) => fighter.state === 'up' && !fighter.panicked && !fighter.clinch && !fighter.pin && !fighter.crawling && !armGone(fighter, 'r'));
    const going = lying && able.find((fighter) => fighter.id === standard.taker);
    const taker = lying ? going ?? nearestTo(able, at) : null;
    standard.taker = taker?.id;
    // (A side that fights by doctrine never looked to a leader: his fall shakes nobody, doctrine.js.)
    const shaken = Boolean(lying) || (!sideDoctrine(world, corner) && world.time - (standard.lostAt ?? -Infinity) < AI.panic.leaderLostFor);
    world.leaders[corner] = { leader: bearer, general, at: [at[0], at[2]], standing: side.length, lying, taker, shaken };
  }
}

/** The middle ([x, y, z]) of a side's men up on foot (else of all its men up), or null. */
function doctrineMiddle(side) {
  const up = side.filter((fighter) => fighter.state === 'up' && !fighter.panicked);
  const foot = up.filter((fighter) => !fighter.mount);
  const men = foot.length ? foot : up;
  if (!men.length) return null;
  const sum = [0, 0, 0];
  for (const man of men) for (let axis = 0; axis < 3; axis += 1) sum[axis] += man.x[P.pelvis * 3 + axis];
  return sum.map((value) => value / men.length);
}

/** A side's general (AI.general), if he is still fighting (stillFighting; the man played while he is in the fight); else null. */
export function generalOf(world, corner) {
  const id = world.generals?.[corner]?.id;
  const general = id === null || id === undefined ? null : world.fighters[id];
  return general && (general.player ? inFight(general) : stillFighting(general)) ? general : null;
}

/** Fallen from command: out, fled, crawling off, or broken and running (the man played never breaks: only down or gone). */
const fallenFromCommand = (fighter) => !inFight(fighter) || fighter.crawling || (fighter.panicked && !fighter.player);

/** He takes command of his side (a 'newGeneral' event, for the log). */
function appointGeneral(world, entry, fighter, how) {
  entry.id = fighter?.id ?? null;
  if (fighter) world.events.push({ time: world.time, kind: 'newGeneral', fighter: fighter.id, effects: [how] });
}

/**
 * The man who takes command where the general fell (AI.general): the
 * strongest still fighting within `successorWithin` m, else the nearest;
 * never one of `passed` (ids: in Battle Mode, the man played, who wakes as an
 * ordinary soldier).
 */
export function successorOf(world, corner, where, passed = null) {
  const spec = AI.general;
  const able = world.fighters.filter((fighter) => fighter.corner === corner && stillFighting(fighter) && !passed?.has(fighter.id));
  const apart = (fighter) => Math.hypot(fighter.x[P.pelvis * 3] - where[0], fighter.x[P.pelvis * 3 + 2] - where[1]);
  const near = able.filter((fighter) => apart(fighter) <= spec.successorWithin);
  if (near.length) return near.reduce((best, fighter) => (strengthNow(fighter) > strengthNow(best) ? fighter : best));
  return able.reduce((best, fighter) => (!best || apart(fighter) < apart(best) ? fighter : best), null);
}

/**
 * Each side's general (world.generals: { corner: { id, fellAt, fellWhere,
 * threat, guards } }), on the sides with a standard (world.standards) of
 * AI.general `minSide` men or more: the man played while he fights (in Battle Mode, while he is its commander); else
 * its leader at the start (in Battle Mode, its commander); fallen, the strongest near where he fell (successorOf). And
 * while an enemy is upon him, the men who guard him (AI.general): his own guards in Battle Mode, and the men nearest him.
 */
function keepGenerals(world, playerIds) {
  const spec = AI.general;
  // Battle Mode: a commander fallen is demoted for good, his guards let go (battlegeneral.js); and his command passes to an
  // AI successor, never to the man played (he wakes as an ordinary soldier).
  keepCommanders(world);
  const passed = world.battleMode ? playerIds : null;
  for (const corner of Object.keys(world.standards ?? {})) {
    // (A side that fights by doctrine has no general on the field: doctrine.js.)
    if (sideDoctrine(world, corner)) continue;
    if ((world.sides?.[corner]?.men ?? world.fighters.filter((fighter) => fighter.corner === corner).length) < spec.minSide) continue;
    const generals = (world.generals ??= {});
    // (In Battle Mode the side's commander leads it from the start, played or watched: battlegeneral.js armGenerals.)
    const entry = (generals[corner] ??= { id: world.commanders?.[corner] ?? world.standards[corner].leader, fellAt: null, fellWhere: null, threat: null, guards: [] });
    const general = entry.id === null ? null : world.fighters[entry.id];
    if (general && fallenFromCommand(general)) {
      // Fallen: felt by his side (generalFear), and command passes.
      entry.fellAt = world.time;
      entry.fellWhere = [general.x[P.pelvis * 3], general.x[P.pelvis * 3 + 2]];
      world.events.push({ time: world.time, kind: 'generalFell', fighter: general.id, effects: ['the general has fallen'] });
      appointGeneral(world, entry, successorOf(world, corner, entry.fellWhere, passed), 'takes command');
    } else if (!general) {
      // Nobody was left to take it the last time; someone may be on his feet again.
      const successor = successorOf(world, corner, entry.fellWhere ?? [0, 0], passed);
      if (successor) appointGeneral(world, entry, successor, 'takes command');
    }
    // The man played leads his side while he is in the fight; in Battle Mode only while he is its commander (battlegeneral.js:
    // not a man he plays after his general fell, nor one he chose to play in the ranks).
    const played = world.fighters.find((fighter) => fighter.corner === corner && playerIds.has(fighter.id) && inFight(fighter) && !fighter.crawling);
    if (played && entry.id !== played.id && isCommander(world, played)) appointGeneral(world, entry, played, 'takes command');
    // His guard: the nearest enemy still fighting within `threat` m of him, and the men nearest him to meet that man.
    entry.threat = null;
    entry.guards = [];
    const now = generalOf(world, corner);
    if (!now) continue;
    const at = [now.x[P.pelvis * 3], now.x[P.pelvis * 3 + 2]];
    const apart = (fighter) => Math.hypot(fighter.x[P.pelvis * 3] - at[0], fighter.x[P.pelvis * 3 + 2] - at[1]);
    let threat = null;
    for (const other of world.fighters) {
      if (hostile(other, now) && !other.dormant && stillFighting(other) && apart(other) < spec.threat && (!threat || apart(other) < apart(threat))) threat = other;
    }
    if (!threat) continue;
    entry.threat = threat.id;
    // His own guards first (Battle Mode's, battlegeneral.js: `guardOf` him), wherever they are; then the loose men nearest
    // him. (Loose men only: a man in his place in a drilled body keeps it.)
    const retinue = world.battleMode ? world.fighters.filter((fighter) => fighter.guardOf === now.id && !playerIds.has(fighter.id) && stillFighting(fighter)).map((fighter) => fighter.id) : [];
    entry.guards = [...retinue, ...world.fighters
      .filter((fighter) => fighter.corner === corner && fighter !== now && !playerIds.has(fighter.id) && !fighter.slot && stillFighting(fighter) && apart(fighter) < spec.guardFrom && !retinue.includes(fighter.id))
      .sort((a, b) => apart(a) - apart(b))
      .slice(0, spec.guards)
      .map((fighter) => fighter.id)];
  }
}

/** The enemy he goes for to guard his general (AI.general), if he is one of the guard and that man is still on his feet; else null. */
function guardingAgainst(world, fighter) {
  const entry = world.generals?.[fighter.corner];
  if (!entry || entry.threat === null || !entry.guards.includes(fighter.id)) return null;
  const threat = world.fighters[entry.threat];
  return threat && threat.state === 'up' && !crawlingAway(threat) ? threat : null;
}

/**
 * Fear from his general (AI.general), −heart..fell+saw: heart from seeing
 * him on his feet near by; dread, for a while, when he has fallen. On a side
 * with a general only (a battle: a side big enough to raise a standard).
 */
export function generalFear(world, fighter) {
  const spec = AI.general;
  const entry = world.generals?.[fighter.corner];
  if (!entry) return 0;
  const at = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  let fear = 0;
  const since = entry.fellAt === null ? Infinity : world.time - entry.fellAt;
  if (since < spec.fellFor) {
    const saw = Math.hypot(entry.fellWhere[0] - at[0], entry.fellWhere[1] - at[1]) < spec.sawWithin;
    fear += (1 - since / spec.fellFor) * (spec.fell + (saw ? spec.saw : 0));
  }
  const general = generalOf(world, fighter.corner);
  if (general && general !== fighter && Math.hypot(general.x[P.pelvis * 3] - at[0], general.x[P.pelvis * 3 + 2] - at[1]) < spec.heartWithin) fear -= spec.heart;
  return fear;
}

/** Of these fighters, the one nearest a point. */
function nearestTo(fighters, at) {
  let nearest = null;
  let least = Infinity;
  for (const fighter of fighters) {
    const distance = Math.hypot(fighter.x[P.pelvis * 3] - at[0], fighter.x[P.pelvis * 3 + 2] - at[2]);
    if (distance < least) {
      least = distance;
      nearest = fighter;
    }
  }
  return nearest;
}

/**
 * The standard is down and he is nearest: before anything else, he goes to
 * it and takes it up, his own weapon let fall. Returns whether he is on it.
 */
function takeUpStandard(world, fighter) {
  const side = world.leaders?.[fighter.corner];
  if (!side?.lying || side.taker !== fighter) return false;
  if (fighter.pickup) {
    fighter.move = 0;
    fighter.strafe = 0;
    return true;
  }
  // A blow already on its way is finished first; a shot not yet loosed is given up (the bow or gun lowered) for the standard.
  if (fighter.punch?.spec.path === 'aim' && !fighter.punch.fired) fighter.punch = null;
  if (fighter.punch) return false;
  const debris = side.lying;
  const distance = Math.hypot(debris.x[0] - fighter.x[P.pelvis * 3], debris.x[2] - fighter.x[P.pelvis * 3 + 2]);
  fighter.goTo = debris.x;
  fighter.strafe = 0;
  fighter.aiCombo = null;
  fighter.aimAt = undefined;
  if (distance > AI.pickup.stoopAt) {
    fighter.move = 1;
    fighter.running = distance > AI.cohesion.runFor;
    return true;
  }
  fighter.move = 0;
  // Still tumbling: he waits over it.
  if (debris.resting) startPickup(world, fighter, debris);
  return true;
}

/**
 * After his own decision: a man in the ranks keeps to his slot (not out
 * past his leash after a blow); anyone else keeps near his side's standard.
 */
function keepPlace(world, fighter) {
  // One of a general's standing guard (Battle Mode): by him, before any order or place in the ranks (keepByGeneral).
  if (keepByGeneral(world, fighter)) return;
  // Under an order (command.js), the order says where he stands; at his gun, his post there (physics/artillery.js).
  if (orderKeepsPlace(world, fighter)) return;
  // Or his pod's doctrine (doctrine.js).
  if (doctrineKeepsPlace(world, fighter)) return;
  if (fighter.gunCrew !== undefined && !fighter.panicked && atGun(world, fighter)) return;
  const formation = fighter.slot ? world.formations?.[fighter.formation] : null;
  if (!formation) {
    keepElbowRoom(world, fighter);
    keepWithLeader(world, fighter);
    keepWithHisMen(world, fighter);
    return;
  }
  if (fighter.state !== 'up' || fighter.clinch || fighter.pin || fighter.pickup || fighter.panicked || fighter.crawling) return;
  // Out past his leash (after a man, or carried on by a blow): back to his place,
  // still facing them and free to strike and guard as he goes.
  // (A spear going out to a man held in one of his squad's wolf-brushes goes as far as it takes: AI.squad.held.)
  const opponent = fighter.focus === undefined ? null : world.fighters[fighter.focus];
  const leash = opponent && heldByMyBrush(world, fighter) === opponent ? DRILL.leash + AI.squad.held : DRILL.leash;
  if (aheadOfSlot(fighter, formation) > leash) {
    walkToSlot(fighter, formation, opponent);
    fighter.running = false;
  }
}

/**
 * One of a general's standing guard (Battle Mode: `guardOf`, battlegeneral.js), after his own decision, while that general
 * fights: he keeps by him, in no rank and under no order. An enemy upon the general (AI.general `threat`) is his first
 * (guardingAgainst: his think went for that man), wherever that takes him. When the general charges, or a man is already on
 * the guard, he fights as he chose, but no further than BATTLE_GENERAL `keep` m from the general. Fighting, he keeps his
 * elbow room from his comrades as any loose man does (keepElbowRoom), so the guards closing round a man do not pile onto
 * each other. With nothing to do he goes to his own place round the general (battlegeneral.js guardSlot: each guard his
 * own, a pace or two from him and from each other) and stands there, on foot or on his horse; further than `keep` from
 * the general, he goes back at a run.
 * Returns whether he is on that duty (false for anyone else, and for a guard whose general has fallen).
 */
function keepByGeneral(world, fighter) {
  // (The way back to his place given last time is dropped: given again below if he still needs it.)
  if (fighter.guardWay) {
    if (fighter.goTo === fighter.guardWay) fighter.goTo = null;
    fighter.guardWay = undefined;
  }
  if (fighter.guardOf === undefined || fighter.guardOf === null) return false;
  const general = world.fighters[fighter.guardOf];
  if (!general || !(general.player ? inFight(general) : stillFighting(general))) return false;
  if (fighter.state !== 'up' || fighter.clinch || fighter.pin || fighter.pickup || fighter.panicked || fighter.crawling) return true;
  const spec = BATTLE_GENERAL;
  const where = (man) => (man.mount ? man.mount.at : [man.x[P.pelvis * 3], man.x[P.pelvis * 3 + 2]]);
  const at = where(general);
  const me = where(fighter);
  const apart = Math.hypot(at[0] - me[0], at[1] - me[1]);
  if (guardingAgainst(world, fighter)) {
    keepElbowRoom(world, fighter);
    return true;
  }
  const foe = fighter.focus === undefined ? null : world.fighters[fighter.focus];
  const onMe = Boolean(foe) && foe.state === 'up' && Math.hypot(foe.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], foe.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]) < reachOf(fighter) + reachOf(foe) + AI.general.engaged;
  if ((onMe || generalCharging(world, general)) && apart <= spec.keep) {
    keepElbowRoom(world, fighter);
    return true;
  }
  const horse = fighter.mount;
  const place = guardSlot(at, general.mount ? general.mount.yaw : general.yaw, fighter.guardIndex ?? 0, fighter.guardRing ?? spec.ring);
  const off = Math.hypot(place[0] - me[0], place[1] - me[1]);
  if (off <= (horse ? spec.settleRider : spec.settle)) {
    // At his place with nothing to do: he stands (still facing whoever he would fight).
    fighter.goTo = null;
    fighter.move = 0;
    fighter.strafe = 0;
    fighter.running = false;
    if (horse) {
      horse.goalAt = world.time;
      horse.goal = { heading: horse.yaw, speed: 0 };
    }
    return true;
  }
  if (horse) {
    horse.goalAt = world.time;
    horse.goal = { heading: Math.atan2(-(place[1] - me[1]), place[0] - me[0]), speed: apart > spec.keep ? horse.paces.canter : off > 2 * spec.settleRider ? horse.paces.trot : horse.paces.walk };
    return true;
  }
  fighter.guardWay = [place[0], 0, place[1]];
  fighter.goTo = fighter.guardWay;
  fighter.move = 1;
  fighter.strafe = 0;
  fighter.running = apart > spec.keep;
  return true;
}

/** Whether a general is charging: at a run (or his horse past a trot), or his own Charge standing over his side. */
function generalCharging(world, general) {
  const order = world.commands?.[general.corner];
  if (order?.kind === 'charge' && order.by === general.id) return true;
  if (general.mount) return general.mount.speed > general.mount.paces.trot;
  return Boolean(general.running) && general.move > 0;
}

/**
 * The guns standing before a squad (a drill with `squad`, its guns in its
 * front rank) have one shot each before the rush is on them, and it is held
 * for the squad's volley (DRILL.volley): until the word is given
 * (formation.volleyAt) the gunner stands with it ready, while the man he
 * has laid on is coming on (at a run, DRILL.runIn) too fast for the piece
 * to be loaded again before he arrives. Thrown away at long range, it is
 * the only shot his place gets: the matchlock takes 15 s to load and a rush
 * covers the ground in a few. Guns behind the squad's front (Qi Jiguang's,
 * behind his shields) fire by ranks (formation.js volleyDue), and a line of
 * shooters that relieve each other (the Han crossbowmen) shoots as it likes.
 */
function holdsFire(fighter, formation, distance) {
  const shot = fighter.weapon.spec.shot;
  if (!formation.drill.squad || !shot || !fighter.inFront || formation.volleyAt !== undefined) return false;
  return distance < shot.reloadSeconds * DRILL.runIn;
}

/**
 * A squad's gunner whose volley is fired, with the enemy too near to load
 * again (DRILL.runIn), in a drill with `sidearm` (his guns before his squad): the shot done, he lets the
 * piece fall and draws his kit's sidearm (physics.js dropWeapon: the dao at a
 * brigandine man's belt), is a moment about it (DRILL.volley.draw: no blow
 * before), and falls in at his squad's front (formation.js fallIn). Returns
 * whether he did.
 */
function drawAfterVolley(world, fighter, formation, distance) {
  const weapon = fighter.weapon;
  if (!formation.drill.sidearm || !weapon.spec.shot || weapon.loaded || fighter.punch || fighter.sidearmDrawn || !fighter.body.gear.sidearm) return false;
  if (distance >= weapon.spec.shot.reloadSeconds * DRILL.runIn) return false;
  dropWeapon(world, fighter, 'dropped');
  if (fighter.weapon?.held) {
    fighter.cooldown = Math.max(fighter.cooldown ?? 0, DRILL.volley.draw);
    fallIn(world, fighter, formation);
  }
  return true;
}

/**
 * In the ranks: unless the enemy is on his slot (the front rank's to fight,
 * or anyone's once they are through), he stands in his place facing them.
 * A loaded shooter in the front rank shoots from it; one who has loosed
 * spans again in his place; one with a single slow shot holds it until it
 * is sure (holdsFire). Returns whether that is what he does.
 */
function holdRank(world, fighter, opponent, style, dt) {
  const formation = fighter.slot ? world.formations?.[fighter.formation] : null;
  if (!formation) return false;
  const distance = Math.hypot(opponent.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], opponent.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]);
  const weapon = fighter.weapon;
  const gun = style.ranged && weapon?.held && weapon.spec.ranged && !weapon.spent ? style.ranged : null;
  if (gun) {
    // Close enough to need the sword: the ordinary way (the crossbow let fall, the sidearm drawn).
    if (distance <= gun.close) return false;
    // His volley fired and no time to load: the gun let fall and the sword drawn (a drill with `sidearm`).
    if (drawAfterVolley(world, fighter, formation, distance)) return true;
    const away = walkToSlot(fighter, formation, opponent);
    if (weapon.spec.shot && !weapon.loaded) {
      // His shot fired, back into his place to load (DRILL.lean).
      fighter.lean = 0;
      fighter.reloading = true;
      return true;
    }
    if (fighter.punch || fighter.cooldown > 0 || away > DRILL.leash) return true;
    if (holdsFire(fighter, formation, distance)) return true;
    // A bow shoots from any rank: its arrow goes up over the heads in front (physics/ranged.js overHeads); his own
    // men too near his man, or one too near to shoot over, or in the arrow's way as it would fly (bowArcFouled), it
    // is held (shotFouled); no other man to shoot at clear of them (clearMark), he leans out of his place for a way
    // past the man in it (DRILL.lean), and after a while at a man at grips with them, puts the bow by (heldTooLong).
    if (weapon.spec.bow) {
      const fouled = shotFouled(world, fighter, opponent, { overHeads: true });
      if (fouled) {
        const other = clearMark(world, fighter, { overHeads: true });
        const inWay = !other && fouled === 'line' && bowArcFouled(world, fighter, aimPoint(opponent, 'body'));
        if (other) fighter.focus = other.id;
        else heldTooLong(world, fighter, fouled);
        if (inWay) leanForLane(fighter, inWay, dt);
        return true;
      }
      heldTooLong(world, fighter, null);
    } else {
      // A gun or a crossbow shoots flat, from any rank: between the files of the men before him, down a lane clear of
      // their bodies (physics/ranged.js comradeInLane), and held (drill `holdFire`) until his man is within its
      // effective range (DRILL.holdFire). Fouled, he lays on another man in range whose lane is clear (clearLane), or
      // leans out of his place for one (DRILL.lean), or waits.
      const within = formation.drill.holdFire ? effectiveRange(weapon) : AI.markWithin;
      // His rank's volley called, he fires with it whatever his own man's distance (formation.js volleyCalled).
      if (distance > within && !volleyCalled(world, formation, fighter)) return true;
      const blocked = laneFouled(world, fighter, opponent);
      if (blocked) {
        const other = clearLane(world, fighter, within);
        if (other) fighter.focus = other.id;
        else leanForLane(fighter, blocked, dt);
        return true;
      }
    }
    // A gun or a crossbow fires with its rank's volley (formation.js volleyDue).
    if (!volleyDue(world, formation, fighter)) return true;
    const zone = world.random() < gun.headShare ? 'head' : 'body';
    if (throwPunch(world, fighter, gun.move ?? 'shoot', zone)) {
      fighter.punch.quick = true;
      fighter.cooldown = gun.between[0] + world.random() * gun.between[1];
    }
    return true;
  }
  // Relieved, hurt, by a fresh man (formation.js relieveWounded): back to his place behind, whoever is in front of him.
  if (world.time - (fighter.relievedAt ?? -Infinity) < DRILL.relief) {
    walkToSlot(fighter, formation, opponent);
    if (!fighter.defence && opponent.punch?.target === fighter.id) perform(world, fighter, 'guard');
    return true;
  }
  const reach = reachOf(fighter) + reachOf(opponent);
  const onHim = opponent.state === 'up' && distance < reach + 0.3;
  const onSlot = opponent.state === 'up' && fromSlot(fighter, formation, opponent) < reach + DRILL.engage;
  // A squad (a drill with `squad`: Qi Jiguang's) fights as one: any man of it, not the front rank only, goes for an enemy come within his reach of his place.
  const squad = formation.drill.squad && opponent.state === 'up' && fromSlot(fighter, formation, opponent) < reach + DRILL.squadEngage;
  // (And a man held in one of its wolf-brushes is the spears' to go out to, a stride or two past their places: AI.squad.held.)
  if (onHim || squad || (fighter.inFront && onSlot) || heldByMyBrush(world, fighter) === opponent) return false;
  walkToSlot(fighter, formation, opponent);
  return true;
}

/**
 * Cohesion: after his own decision, a fighter far from his side's standard
 * (or leader) leans a little towards it: a sideways lean, and an easier
 * advance if he has run out ahead of it. Each man decides alone; together a
 * side tends to hold together, its rear not drawn into the front's fight.
 */
/**
 * A man out of the ranks keeps his room (AI.elbowRoom): from each comrade on foot nearer than `room` he sidesteps away,
 * and from one before him he eases his advance, whatever his decision was (it is his feet's, after it). Not a man at
 * grips (a hold, a pin), on a horse, running in panic, going to a spot (goTo, a weapon to pick up), or leaning in on the
 * back of the man before him (the press: he means to be at his back). A man with no one left to fight stands off from
 * his comrades too: a band at rest does not stand in a knot.
 */
function keepElbowRoom(world, fighter) {
  if (fighter.state !== 'up' || fighter.mount || fighter.clinch || fighter.pin || fighter.pickup || fighter.goTo || fighter.panicked || fighter.crawling) return;
  if (fighter.leaning === world.time) return;
  const spec = AI.elbowRoom;
  // His room at a man's spacing (physics/config.js SPACING.foot: the one factor over every spacing).
  const room = spec.room * SPACING.foot;
  const x = fighter.x[P.pelvis * 3];
  const z = fighter.x[P.pelvis * 3 + 2];
  // His feet's frame (physics.js footwork): the move along his facing, the strafe to its left; with a man to fight, toward him.
  const ahead = [Math.cos(fighter.yaw), -Math.sin(fighter.yaw)];
  const left = [Math.sin(fighter.yaw), Math.cos(fighter.yaw)];
  let strafe = 0;
  let hold = 0;
  const near = menAround(world, nearGrid, x, z, room) ?? world.fighters.map((_, index) => index);
  for (const index of near) {
    const mate = world.fighters[index];
    if (mate === fighter || mate.corner !== fighter.corner || mate.state !== 'up' || mate.mount || mate.dormant || mate.hidden) continue;
    const dx = mate.x[P.pelvis * 3] - x;
    const dz = mate.x[P.pelvis * 3 + 2] - z;
    const apart = Math.hypot(dx, dz);
    if (apart >= room) continue;
    const share = 1 - apart / room;
    const across = dx * left[0] + dz * left[1];
    const along = dx * ahead[0] + dz * ahead[1];
    // Dead ahead or behind, a way chosen by who he is (the other, his id the other parity, goes the other way).
    const away = Math.abs(across) > 0.05 ? -Math.sign(across) : fighter.id % 2 ? 1 : -1;
    strafe += away * share;
    if (along > Math.abs(across)) hold = Math.max(hold, share);
  }
  if (strafe === 0 && hold === 0) return;
  fighter.strafe = Math.max(-1, Math.min(1, (fighter.strafe ?? 0) + spec.push * strafe));
  // Waiting his turn (AI.attackRing), he goes no nearer a comrade before him and gives ground to one inside his room
  // (`queue`: his step, a full one forward with the man before him `room` off, is given up by the time he is 1/queue of
  // it nearer, and turns to giving ground nearer still): the men waiting stand in rings round the fight, not in a crush.
  if (fighter.waitingAt === world.time) {
    if (hold > 0) fighter.move = Math.min(fighter.move, Math.max(-1, 1 - spec.queue * hold));
  } else if (fighter.move > 0) fighter.move *= 1 - spec.hold * hold;
}

function keepWithLeader(world, fighter) {
  const spec = AI.cohesion;
  const side = world.leaders?.[fighter.corner];
  if (!side || (side.general ?? side.leader) === fighter || side.taker === fighter || fighter.state !== 'up') return;
  // Busy with something of his own: a hold, a blow, a weapon to pick up, a gun's room to find.
  if (fighter.clinch || fighter.pin || fighter.punch || fighter.pickup || fighter.goTo || fighter.panicked) return;
  const foe = fighter.focus === undefined ? null : world.fighters[fighter.focus];
  if (!foe) return;
  const at = point(fighter.x, P.pelvis);
  const line = [foe.x[P.pelvis * 3] - at[0], 0, foe.x[P.pelvis * 3 + 2] - at[2]];
  const apart = Math.hypot(line[0], line[2]) || 1e-6;
  if (foe.state === 'up' && apart < reachOf(fighter) + reachOf(foe) + spec.engaged) return;
  const offset = [side.at[0] - at[0], 0, side.at[1] - at[2]];
  const distance = Math.hypot(offset[0], offset[2]);
  const pull = Math.min(1, Math.max(0, (distance - spec.radius - spec.radiusPerSqrt * Math.sqrt(side.standing)) / spec.ramp));
  if (pull <= 0) return;
  // His own frame, as he faces his man: the move is along the line, the strafe to its left.
  const forward = [line[0] / apart, 0, line[2] / apart];
  const left = [-forward[2], 0, forward[0]];
  const across = vec.dot(offset, left);
  fighter.strafe = Math.max(-1, Math.min(1, (fighter.strafe ?? 0) + Math.sign(across) * spec.strafe * pull * Math.min(1, Math.abs(across) / distance + 0.2)));
  // Out ahead of the standard, going further: he eases off.
  if (vec.dot(offset, forward) < 0 && fighter.move > 0) fighter.move *= 1 - spec.holdBack * pull;
}

/**
 * A side's leader out of the ranks keeps with the body of his men (AI.general): after his own decision, if he is
 * nearer the enemy than the middle of his men are (each to his nearest), and no enemy is on him, he goes no nearer:
 * no step forward on foot, and on a horse he rides on across the way to them, not into it.
 */
function keepWithHisMen(world, fighter) {
  const spec = AI.general;
  const side = world.leaders?.[fighter.corner];
  if (side?.leader !== fighter || fighter.state !== 'up' || fighter.panicked || fighter.wing?.held) return;
  // A general's is an army's: a side of `minSide` men or more at the start (a skirmish of a few has its leader in it with the rest).
  if (world.fighters.filter((other) => other.corner === fighter.corner).length < spec.minSide) return;
  if (fighter.clinch || fighter.pin || fighter.pickup) return;
  const where = (man) => (man.mount ? man.mount.at : [man.x[P.pelvis * 3], man.x[P.pelvis * 3 + 2]]);
  const foes = world.fighters.filter((other) => hostile(other, fighter) && other.state === 'up' && inFight(other) && !other.hidden);
  const men = world.fighters.filter((other) => other !== fighter && other.corner === fighter.corner && other.state === 'up' && inFight(other) && !other.panicked && !other.hidden);
  if (!foes.length || men.length < spec.minMen) return;
  const nearestFoe = (man) => {
    const at = where(man);
    let best = { foe: null, distance: Infinity };
    for (const foe of foes) {
      const there = where(foe);
      const distance = Math.hypot(there[0] - at[0], there[1] - at[1]);
      if (distance < best.distance) best = { foe, distance };
    }
    return best;
  };
  const theirs = men.map((man) => nearestFoe(man).distance).sort((a, b) => a - b);
  const line = theirs[Math.round(spec.body * (theirs.length - 1))];
  const mine = nearestFoe(fighter);
  const at = where(fighter);
  const there = where(mine.foe);
  const toward = [(there[0] - at[0]) / mine.distance, (there[1] - at[1]) / mine.distance];
  // On a horse, where he will be: a horse going on at them is reckoned `foresee` s further on.
  const going = fighter.mount?.velocity ? Math.max(0, fighter.mount.velocity[0] * toward[0] + fighter.mount.velocity[2] * toward[1]) : 0;
  if (mine.distance - going * spec.foresee >= line - spec.slack) return;
  // The enemy come to him: he fights where he stands.
  if (mine.distance < reachOf(fighter) + reachOf(mine.foe) + spec.engaged) return;
  if (fighter.mount) {
    reinFrom(world, fighter, toward);
    return;
  }
  // (His step is along the line to the man he faces: forward taken away; back and across are left to him.)
  if (fighter.move > 0) fighter.move = 0;
  fighter.running = false;
}

/** How far (m) a spot ([x, z]) lies beyond the ground a fighter keeps near his standard; 0 within it, or out of a group fight. */
function strayFromLeader(world, fighter, at) {
  const spec = AI.cohesion;
  const side = world.leaders?.[fighter.corner];
  if (!side || (side.general ?? side.leader) === fighter) return 0;
  const distance = Math.hypot(side.at[0] - at[0], side.at[1] - at[1]);
  return Math.max(0, distance - spec.radius - spec.radiusPerSqrt * Math.sqrt(side.standing));
}

/** How far a target is from my side's standard (m), in a group fight; 0 otherwise. */
function fromMyLeader(world, fighter, other) {
  const side = world.leaders?.[fighter.corner];
  if (!side || (side.general ?? side.leader) === fighter) return 0;
  return Math.hypot(other.x[P.pelvis * 3] - side.at[0], other.x[P.pelvis * 3 + 2] - side.at[1]);
}

/**
 * The defence that answers this incoming strike, and which way to move:
 * off a straight punch's line, under a hook in the direction it travels,
 * back from an uppercut. Returns { name, side } (side +1 = to the left).
 */
export function chooseDefence(fighter, attacker, style, incoming, random) {
  const spec = incoming.spec;
  // The strike comes from its shoulder (or hip): the head goes to the other
  // side of that line, outside the arm. The glove itself starts too near the
  // attacker's chin to say which side it is on.
  const head = toLocal(fighter, point(fighter.x, P.head));
  const root = spec.limb.replace(/Hand|Elbow/, 'Shoulder').replace(/Foot|Knee/, 'Hip');
  const lateral = toLocal(fighter, point(attacker.x, P[root]))[2] - head[2];
  const away = Math.abs(lateral) > 0.02 ? -Math.sign(lateral) : random() < 0.5 ? 1 : -1;
  // A blow that would beat through his blade (the red mark over him: physics.js undeflectable) is not met with it: he takes
  // his body out of its way, as from any heavy blow, and puts nothing of his weapon in it.
  const beats = undeflectable(attacker, fighter);
  const name = pickDefence(style, incoming, random, heaviness(attacker, incoming, fighter), longPoint(attacker, incoming), beats, parryWilling(fighter));
  // A roll starts on the side the hook comes from and ducks across with it.
  return { name, side: name === 'roll' ? -away : away };
}

/**
 * Dive under a heavy blow into a forward roll (AI.diveRoll): only coming forward faster than a step can catch him (the same
 * physical case as the player's step out with the stick forward: diveroll.js wantsDiveRoll), only if his body would roll it
 * cleanly, now and then; off the line away from the weapon (`side`, the defence's own away). True if he went.
 */
function diveUnder(world, fighter, striker, incoming, side, random) {
  const spec = AI.diveRoll;
  if (heaviness(striker, incoming, fighter) < spec.heavy || !wantsDiveRoll(world, fighter, striker)) return false;
  if (random() >= spec.chance * (0.4 + 0.6 * (fighter.body.inputs.exercise ?? 0.5))) return false;
  if (!diveRollOutlook(fighter, Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1])).clean) return false;
  return startDiveRoll(world, fighter, { aside: side * spec.aside, reason: 'dives under the blow into a roll' });
}

/**
 * A blow coming, a grappler with his hands free goes under it to his man (AI.grapple `under` × his grappling, grapplingOf): his head
 * down off its line (a roll) and in on him with his style's way in, a shot at the legs or the grip of the clinch, as its weights
 * say. True if he went.
 */
function grappleUnder(world, fighter, style, random) {
  const ways = Object.entries(style.attacks ?? {}).filter(([name]) => MOVES[name]?.kind === 'shoot' || (MOVES[name]?.kind === 'clinch' && !MOVES[name].hands));
  if (!ways.length || fighter.weapon?.held || fighter.clinch || random() >= AI.grapple.under * grapplingOf(fighter)) return false;
  const way = pickWeighted(Object.fromEntries(ways), random);
  if (!way || !throwPunch(world, fighter, way)) return false;
  perform(world, fighter, 'roll', { side: random() < 0.5 ? 1 : -1 });
  return true;
}

/**
 * A shot coming in at his legs (physics/grappling.js shootStep), seen: `counter` × his reading (readingOf) of the time, the blow of
 * his style that comes up into a lowered head (the uppercut, the knee: `upward` times the rest) thrown at it, whatever else he was
 * about; the shot's own speed carries the head onto it. Once a shot.
 */
function shotCounter(world, fighter, opponent, style, random) {
  opponent.rush.met = true;
  if (fighter.punch || fighter.committed > 0 || fighter.weapon?.held || random() >= AI.grapple.counter * readingOf(fighter)) return;
  const up = (spec) => spec.path === 'upper' || spec.path === 'knee' || spec.path === 'upElbow';
  const blows = Object.fromEntries(Object.entries(style.attacks ?? {}).filter(([name]) => MOVES[name]?.kind === 'strike' && MOVES[name].zones?.includes('head') && !limbGone(fighter, MOVES[name].limb)).map(([name, weight]) => [name, weight * (up(MOVES[name]) ? AI.grapple.upward : 1)]));
  const blow = pickWeighted(blows, random);
  if (blow) throwPunch(world, fighter, blow, 'head');
}

/** How well he reads a fight, ~0.25 to 1.25: his skill mostly (trained perception and anticipation), his fitness the rest (AI.reading). */
export function readingOf(fighter) {
  const spec = AI.reading;
  return spec.base + spec.skill * (fighter.body.skill ?? 0.5) + (1 - spec.skill) * (fighter.body.inputs.exercise ?? 0.5);
}

/** Seconds from a blow starting to his moving to it, before chance and daze: his reading's (readingOf), slower as he tires. */
export function reactionTime(fighter) {
  // (And his side come in worn, WORLD.worn: a night without sleep, slower.)
  return AI.reactionSeconds - AI.reactionTrained * readingOf(fighter) + AI.reading.tired * (1 - Math.max(0, Math.min(1, fighter.stamina ?? 1))) + WORLD.worn.reaction * (fighter.worn ?? 0);
}

/** How heavy an incoming blow is, 0 (a jab) to 1 (a great club, or a strike loaded up; or one that beats through his blade). */
function heaviness(striker, incoming, defender = null) {
  const spec = AI.evadeHeavy;
  if (defender && undeflectable(striker, defender)) return 1;
  const blade = incoming.spec.path === 'blade' ? bladeFor(striker, incoming.spec) : null;
  const weapon = blade?.held ? blade.spec.mass / spec.heavyMass : 0;
  // (And as heavy as it is for him: the share of it his own block would let through, by his strength against the blow's
  // momentum, physics.js guardOverrun: a big man's right hand is a heavy blow to a small man and a light one to his equal.)
  const overrun = defender ? guardOverrun(striker, defender) : 0;
  return Math.min(1, Math.max(weapon, incoming.heavy ? spec.loaded : 0, overrun));
}

/**
 * Whether he checks this kick: a round kick (low or to the body) that a lifted lead shin meets, answered by a man whose style
 * trains the check (its weight among his style's defences, against its first answer) as often as he reads it (readingOf: his
 * skill, his fitness, his wind), the less reeling. Seen in time is the caller's (his reaction time, reactionTime). The check
 * costs what lifting a leg costs: 0.45 s on one foot (MOVES.check), no blow of his own, his balance on the standing leg.
 */
function checksKick(fighter, style, incoming, reeling, random) {
  const spec = incoming.spec;
  const weight = style.defences?.check ?? 0;
  if (!(weight > 0) || spec.path !== 'roundhouse' || !(incoming.zone === 'legs' || incoming.zone === 'body') || fighter.weapon?.held || fighter.clinch) return false;
  const trained = weight / Math.max(...Object.values(style.defences));
  return random() < Math.min(0.97, trained * readingOf(fighter) * reeling);
}

function pickDefence(style, incoming, random, heavy = 0, long = false, beats = false, willing = 1) {
  const answers = { ...style.defences };
  // (A blade that parries well is put in the way the more readily: parrykeen.js parryWilling.)
  if (answers.weaponBlock) answers.weaponBlock *= willing;
  if (beats) {
    for (const block of ['guard', 'weaponBlock', 'parry']) delete answers[block];
    answers.stepBack ??= 0.25;
  }
  const spec = incoming.spec;
  if (long) {
    // A long point: stepping straight back only keeps him on its line (it comes on faster than he
    // gives ground), and arms raised do not turn it; he steps off the line, or beats the shaft aside.
    const offLine = AI.offLine;
    answers.sidestep = offLine.sidestep;
    if (answers.stepBack) answers.stepBack *= offLine.stepBack;
    if (answers.guard) answers.guard *= offLine.guard;
    delete answers.slip;
    delete answers.roll;
    delete answers.leanBack;
    return pickWeighted(answers, random) ?? 'sidestep';
  }
  if (heavy > 0) {
    // A heavy blow: anyone takes his body out of its way rather than meet it.
    const evade = AI.evadeHeavy;
    answers.stepBack = (answers.stepBack ?? 0.25) * (1 + (evade.move - 1) * heavy);
    if (incoming.zone === 'head') {
      answers.slip = (answers.slip ?? 0.25) * (1 + (evade.move - 1) * heavy);
      answers.leanBack = (answers.leanBack ?? 0.2) * (1 + (evade.move - 1) * heavy);
    }
    for (const block of ['guard', 'weaponBlock', 'parry']) if (answers[block]) answers[block] *= 1 - (1 - evade.block) * heavy;
  }
  if (incoming.zone === 'legs') return answers.check ? 'check' : answers.stepBack ? 'stepBack' : 'guard';
  if (incoming.zone !== 'head') {
    // Head movement does not take a body shot away: elbows and distance do.
    delete answers.slip;
    delete answers.roll;
  } else if (spec.path === 'hook' && answers.roll && random() < 0.8) return 'roll';
  else if (spec.path === 'straight' || spec.path === 'upper') {
    // A straight punch at the head: first choice is to take the head away.
    delete answers.roll;
    if (answers.slip) answers.slip *= AI.slipPreference;
  }
  if (spec.limb.endsWith('Foot')) {
    // Kicks are answered by distance or a high guard; nobody slips a shin.
    delete answers.slip;
    delete answers.roll;
    delete answers.parry;
    delete answers.check;
  } else {
    delete answers.check;
    if (!spec.limb.endsWith('Hand')) delete answers.parry;
  }
  return pickWeighted(answers, random) ?? 'guard';
}

/**
 * Whether `other` is a man `fighter` may fight: of the other side, awake, and, in level mode, not neutral
 * (hostile) and one his awareness allows (`mayTarget`, levelmode/awareness.js: a follower fights only whom
 * the player fights). In a battle, simply the other side.
 */
function foeOf(fighter, other) {
  return hostile(other, fighter) && !other.dormant && !other.hidden && (!fighter.mayTarget || fighter.mayTarget(other));
}

/**
 * Who to fight. Whoever just hit me, if it is not the man I am on; a new man
 * when mine is down; otherwise the one I am on. A new man is the nearest one
 * standing, passing over those my team-mates already have in hand.
 */
function chooseFocus(world, fighter) {
  const events = world.events;
  if ((fighter.aiEventCursor ?? 0) > events.length) fighter.aiEventCursor = events.length;
  let hitBy = null;
  for (let index = fighter.aiEventCursor ?? 0; index < events.length; index += 1) {
    const event = events[index];
    surge(fighter, event);
    // (A bind he won: his man's blow met on his blade and turned off him; weighed for the half-sword, keepHalfSword.)
    if ((event.kind === 'parry' || event.kind === 'deflect') && event.fighter === fighter.id && !event.off) fighter.aiBind = { time: event.time, man: event.attacker, weighed: false };
    // (A blow turned on his blade: his opening, his own blow the sooner the better he reads, AI.guardIntent counter.)
    if ((event.kind === 'parry' || event.kind === 'deflect') && event.fighter === fighter.id && !fighter.player) fighter.cooldown = Math.min(fighter.cooldown, byReading(fighter, AI.guardIntent.counter));
    // (A clash of two strokes he had the strong of: a bind too, weighed with the time it leaves, keepHalfSword.)
    if (event.kind === 'clash' && event.struck) {
      const strong = clashStrength(event, fighter.id);
      if (strong !== null && strong >= AI.halfSword.clash.strong) fighter.aiBind = { time: event.time, man: event.fighter === fighter.id ? event.other : event.fighter, weighed: false, clash: true };
    }
    if (event.kind !== 'landed' && event.kind !== 'blocked' && event.kind !== 'shot' && event.kind !== 'arrow') continue;
    feel(world, fighter, event);
    // Hit from afar (a shot, an arrow): he turns on the shooter only if he is near; a man across the field is not chased through his line.
    const shooter = world.fighters[event.attacker];
    const far = (event.kind === 'shot' || event.kind === 'arrow') && shooter && Math.hypot(shooter.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], shooter.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]) > AI.retarget.shooterWithin;
    if (event.defender === fighter.id && shooter?.corner !== fighter.corner && !far) {
      hitBy = event.attacker;
      if (event.kind !== 'blocked') fighter.aiLastHit = event.time;
    }
  }
  fighter.aiEventCursor = events.length;
  const current = fighter.focus === undefined ? null : world.fighters[fighter.focus];
  // A man crawling away is left to go (not one crawling by his own choice: the player's crawl is still the fight).
  if (hitBy !== null && hitBy !== fighter.focus && world.fighters[hitBy].state === 'up' && !pastFighting(world.fighters[hitBy])) {
    fighter.focus = hitBy;
    return world.fighters[hitBy];
  }
  // A wolf-brush holding a man: its bearer keeps on him (holdWithBrush); his squad's men within reach of him go for him.
  const held = heldByMyBrush(world, fighter);
  if (held) {
    if (held.id !== fighter.focus) world.events.push({ time: world.time, kind: 'focus', fighter: fighter.id, target: held.id, effects: [] });
    fighter.focus = held.id;
    return held;
  }
  // One of his general's guard, an enemy upon the general: that man first (AI.general).
  const threat = guardingAgainst(world, fighter);
  if (threat) {
    if (threat.id !== fighter.focus) world.events.push({ time: world.time, kind: 'focus', fighter: fighter.id, target: threat.id, effects: [] });
    fighter.focus = threat.id;
    return threat;
  }
  // Far from the fighting and not perceived (table on): the man he is going for kept, looked at again only every TABLE_DUEL
  // `focusEvery` s (a blow on him, a brush, his general beset are still answered at once, above).
  if (farFromFoes(world, fighter)) {
    if (current && current.state === 'up' && !pastFighting(current) && world.time < (fighter.focusKeptUntil ?? -Infinity)) return current;
    fighter.focusKeptUntil = world.time + TABLE_DUEL.focusEvery;
  }
  // How many of his side already go for each man: counted once, not per comparison.
  const crowds = new Map();
  for (const mate of world.fighters) {
    if (mate !== fighter && mate.corner === fighter.corner && mate.state === 'up' && mate.focus !== undefined) crowds.set(mate.focus, (crowds.get(mate.focus) ?? 0) + 1);
  }
  const chased = (other) => !pursuedByOthers(world, fighter, other, crowds);
  if (current && current.state === 'up' && !pastFighting(current) && chased(current) && !closerAtHand(world, fighter, current) && !leavesHeld(world, fighter, current)) return current;
  const standing = world.fighters.filter((other) => foeOf(fighter, other) && other.state === 'up' && !pastFighting(other));
  const worth = standing.filter(chased);
  const leftToOthers = worth.length < standing.length;
  // Only runners left, all far off or chased enough: he lets them go and keeps his ground.
  if (standing.length && !worth.length) {
    fighter.focus = undefined;
    return null;
  }
  standing.splice(0, standing.length, ...worth);
  if (!standing.length) {
    fighter.focus = undefined;
    // (Nobody at all in sight: the other side hidden in an ambush. He waits.)
    const nearest = fighter.mayTarget ? null : nearestOpponent(world, fighter);
    // (Nor a man who has given himself up and been spared: AI.yield.)
    return nearest?.hidden || (nearest && pastFighting(nearest)) ? null : nearest;
  }
  const at = point(fighter.x, P.pelvis);
  // Nearest, least crowded, and (in a group fight) nearer my side's leader.
  // A wing of horse rides at the enemy's shooters first (they cannot stand to a charge).
  const shooters = fighter.wing && !fighter.wing.held ? WINGS.shooters : 0;
  // A man of a squad (a drill with `squad`) goes for the man his own already have in hand, up to a gang's worth (AI.squad): one enemy at a time, by several.
  const crowding = (other) => {
    const crowd = crowds.get(other.id) ?? 0;
    return fighter.slot && world.formations?.[fighter.formation]?.drill.squad && crowd < AI.engageSlots ? -AI.squad.together * crowd : AI.crowdPenalty * crowd;
  };
  const score = (other) => vec.length(vec.sub(point(other.x, P.pelvis), at)) + crowding(other) + AI.cohesion.focus * fromMyLeader(world, fighter, other) - (shooters && !other.mount && STYLES[other.style]?.ranged ? shooters : 0);
  // The nearest, least crowded: each scored once (the first of equals kept, as before).
  // (A man held in our wolf-brush is left to the spears by the short arms of a squad while there is another to face.)
  const facing = standing.filter((other) => !leavesHeld(world, fighter, other));
  // Only a man held in our brush left to him, and runners left to others: he leaves that one to the spears too, and keeps his ground.
  if (!facing.length && leftToOthers) {
    fighter.focus = undefined;
    return null;
  }
  const pool = facing.length ? facing : standing;
  let next = pool[0];
  let best = score(next);
  for (let index = 1; index < pool.length; index += 1) {
    const value = score(pool[index]);
    if (value < best) {
      next = pool[index];
      best = value;
    }
  }
  if (next.id !== fighter.focus) world.events.push({ time: world.time, kind: 'focus', fighter: fighter.id, target: next.id, effects: [] });
  fighter.focus = next.id;
  return next;
}

/** A broken man defends nothing: his held guard down, any block he had begun let go (AI.rout flight). */
function giveUpGuard(fighter) {
  fighter.guardHeld = false;
  fighter.guardUntil = undefined;
  fighter.defence = null;
}

/**
 * Whether a broken man running (`other`) is left by `fighter` to others (AI.pursuit): in a battle, he is too far
 * off to chase, or enough of `fighter`'s side are already after him. A man who stands and fights is never left.
 */
function pursuedByOthers(world, fighter, other, crowds) {
  if (!other.panicked || !battleField(world, fighter)) return false;
  const spec = AI.pursuit;
  const apart = Math.hypot(other.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], other.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]);
  // (crowds counts the others of his side on him, not himself.)
  return apart > chaseReach(fighter, other) || (crowds.get(other.id) ?? 0) >= spec.chasers;
}

/**
 * How far (m) `fighter` goes after a runner (AI.pursuit): `within` for a fresh man, less as his wind goes, none at `spent`;
 * a rider `mounted` times as far; a man on foot after a rider `outpaced` of it.
 */
export function chaseReach(fighter, runner) {
  const spec = AI.pursuit;
  const wind = Math.max(0, Math.min(1, ((fighter.stamina ?? 1) - spec.spent) / (1 - spec.spent)));
  const legs = fighter.mount ? spec.mounted : runner?.mount ? spec.outpaced : 1;
  return spec.within * wind * legs;
}

/**
 * The enemy held in a wolf-brush (physics/brush.js) that this man should be on: for its bearer, the man he holds; for
 * a man of a squad (a drill with `squad`), the nearest held by one of his side's brushes within his reach and
 * AI.squad.held m. Null if none.
 */
function heldByMyBrush(world, fighter) {
  if (fighter.holding !== undefined) {
    const man = world.fighters[fighter.holding];
    return man?.caught?.by === fighter.id ? man : null;
  }
  if (!fighter.slot || !world.formations?.[fighter.formation]?.drill.squad || !world.brushTouches || reachOf(fighter) < AI.squad.longFrom) return null;
  const within = reachOf(fighter) + AI.squad.held;
  let best = null;
  let nearest = within;
  for (const other of world.fighters) {
    if (!other.caught || other.state !== 'up' || world.fighters[other.caught.by].corner !== fighter.corner) continue;
    const distance = Math.hypot(other.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], other.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]);
    if (distance < nearest) {
      nearest = distance;
      best = other;
    }
  }
  return best;
}

/** Whether a man of a squad with a short weapon leaves this enemy, held in his side's wolf-brush, to the spears (AI.squad.longFrom). */
function leavesHeld(world, fighter, other) {
  if (!other.caught || !fighter.slot || fighter.holding !== undefined || world.fighters[other.caught.by].corner !== fighter.corner) return false;
  return Boolean(world.formations?.[fighter.formation]?.drill.squad) && reachOf(fighter) < AI.squad.longFrom;
}

/**
 * A wolf-brush holding a man (physics/brush.js): its bearer does not strike (a thrust would take the brush off him)
 * but keeps it steady in his face, standing off at the distance it holds him at (brush.js heldOffAt) while his squad's
 * spears go for him. Returns whether that is what he does.
 */
function holdWithBrush(world, fighter, opponent) {
  if (fighter.holding === undefined || opponent.id !== fighter.holding || opponent.caught?.by !== fighter.id) return false;
  const distance = Math.hypot(opponent.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], opponent.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]);
  const want = heldOffAt(opponent);
  fighter.move = distance < want - AI.brush.band ? -AI.brush.give : distance > want + AI.brush.band ? AI.brush.give : 0;
  fighter.strafe = 0;
  fighter.running = false;
  fighter.aiCombo = null;
  if (opponent.caught.t >= AI.brush.thrustAfter && !fighter.punch) throwPunch(world, fighter, AI.brush.thrust, 'head');
  return true;
}

/**
 * Whether a man of the other side stands clearly nearer than the one he is
 * on (by `AI.retarget.margin` m and `ratio` of the distance), looked at every
 * `every` s: then he takes the man in front of him rather than going through
 * a line to reach his own. One man to fight: never.
 */
function closerAtHand(world, fighter, current) {
  const spec = AI.retarget;
  if (world.time < (fighter.aiRetargetAt ?? 0)) return false;
  fighter.aiRetargetAt = world.time + spec.every;
  const at = point(fighter.x, P.pelvis);
  const away = (other) => Math.hypot(other.x[P.pelvis * 3] - at[0], other.x[P.pelvis * 3 + 2] - at[2]);
  const mine = away(current);
  for (const other of world.fighters) {
    if (other === current || !foeOf(fighter, other) || other.state !== 'up' || pastFighting(other)) continue;
    const distance = away(other);
    if (distance < mine - spec.margin && distance < mine * spec.ratio) return true;
  }
  return false;
}

/**
 * Team-mates: where to sidestep (+ left) to stay apart and keep the line to
 * my man clear, and whether one stands in that line now.
 */
/**
 * Whether a weapon swing (a blade move made `mode: 'swing'`) cannot be made where he stands: its wind-up (the hand at the
 * move's `from`, the blade out along its `dir` the weapon's length: raised behind his head, or drawn back out to his side)
 * passes within WORLD.press `body` of another man on his feet (his hips; his man, whom it is aimed at, aside). From there
 * the blade comes in on its line to his man, which strikeFouled looks along; the follow-through, past where it meets him, is
 * not the room it needs to land. A thrust has no wind-up out of his line.
 */
export function swingFouled(world, fighter, spec, opponent) {
  if (spec?.path !== 'blade' || spec.mode !== 'swing' || !spec.from) return false;
  const weapon = (spec.limb?.[0] === 'l' && fighter.offWeapon?.held ? fighter.offWeapon : fighter.weapon);
  if (!weapon?.held) return false;
  const length = weapon.spec.length;
  const height = fighter.body.heightM;
  const clear = WORLD.press.body;
  const reach = length + fighter.body.reach + clear;
  const hipX = fighter.x[P.pelvis * 3];
  const hipZ = fighter.x[P.pelvis * 3 + 2];
  const pose = spec.from;
  const hx = pose.hand[0] * height;
  const hz = pose.hand[2] * height;
  const size = Math.hypot(...pose.dir) || 1;
  const tx = hx + (pose.dir[0] / size) * length;
  const tz = hz + (pose.dir[2] / size) * length;
  for (const other of world.fighters) {
    if (other === fighter || other === opponent || other.state !== 'up' || other.mount || other.dormant) continue;
    const ox = other.x[P.pelvis * 3];
    const oz = other.x[P.pelvis * 3 + 2];
    if (Math.abs(ox - hipX) > reach || Math.abs(oz - hipZ) > reach) continue;
    const at = toLocal(fighter, [ox, 0, oz]);
    if (levelGap(at[0], at[2], hx, hz, tx, tz) < clear) return true;
  }
  return false;
}

/**
 * Whether a comrade on his feet stands in the way of a blow at his man: the blow goes from the striking limb's root (the
 * shoulder for a hand, an elbow or a blade; the hip for a kick or a knee) to his man's middle (aimPoint 'body'), and a
 * comrade's body (his hips, WORLD.press `body` round them) within that line takes it. A soldier does not strike through his
 * friend, a thrust no more than a cut: he waits for the line to open. (A shot is ranged.js's to judge: comradeInLane.)
 */
export function strikeFouled(world, fighter, spec, opponent) {
  if (!spec || spec.kind !== 'strike' || spec.reach === 'gun' || !spec.limb) return false;
  const side = spec.limb[0] === 'l' ? 'l' : 'r';
  const root = point(fighter.x, /Foot|Knee/.test(spec.limb) ? P[`${side}Hip`] : P[`${side}Shoulder`]);
  const aim = aimPoint(opponent, 'body');
  const clear = WORLD.press.body;
  const span = Math.hypot(aim[0] - root[0], aim[2] - root[2]) + clear;
  for (const other of world.fighters) {
    if (other === fighter || other === opponent || other.corner !== fighter.corner || other.state !== 'up' || other.mount || other.dormant) continue;
    const ox = other.x[P.pelvis * 3];
    const oz = other.x[P.pelvis * 3 + 2];
    if (Math.abs(ox - root[0]) > span || Math.abs(oz - root[2]) > span) continue;
    if (levelGap(ox, oz, root[0], root[2], aim[0], aim[2]) < clear) return true;
  }
  return false;
}

/** How far the level point (px, pz) is from the segment (ax, az) to (bx, bz). */
function levelGap(px, pz, ax, az, bx, bz) {
  const dx = bx - ax;
  const dz = bz - az;
  const span = dx * dx + dz * dz;
  const t = span > 1e-12 ? Math.max(0, Math.min(1, ((px - ax) * dx + (pz - az) * dz) / span)) : 0;
  return Math.hypot(ax + dx * t - px, az + dz * t - pz);
}

/**
 * Circling, the way round his man toward the higher ground (AI.crowd highGround): + to his left. The fall of the slope under
 * him across his line to his man (sin θ), toward the uphill side; 0 on the flat.
 */
function uphillStrafe(fighter, opponent) {
  const slope = fighter.groundSlope;
  if (!slope || (!slope[0] && !slope[1])) return 0;
  const left = yawRotate([0, 0, 1], fighter.yaw);
  const rise = slope[0] * left[0] + slope[1] * left[2];
  return AI.crowd.highGround * (rise / Math.sqrt(1 + rise * rise));
}

/**
 * Whether there is a way round a comrade before him: a place at his shoulder on either side (a man's breadth from his middle,
 * two WORLD.press `body` half-breadths: shoulder to shoulder) on the floor and clear of every other man standing. With one,
 * he steps up beside him; with none (the press closed round, or the edge of the floor), he leans in on his back.
 */
function wayRound(world, fighter, mate, left) {
  const breadth = 2 * WORLD.press.body;
  const mx = mate.x[P.pelvis * 3];
  const mz = mate.x[P.pelvis * 3 + 2];
  const arena = world.arena;
  for (const sign of [1, -1]) {
    const x = mx + sign * left[0] * breadth;
    const z = mz + sign * left[2] * breadth;
    if (!arena.open && (Math.abs(x) > arena.halfX - WORLD.footing.edgeMargin || Math.abs(z) > arena.halfZ - WORLD.footing.edgeMargin)) continue;
    let clear = true;
    for (const other of crowdNear(world, [[x, z, breadth]]) ?? world.fighters) {
      if (other === fighter || other === mate || other.state !== 'up' || other.dormant) continue;
      if (Math.hypot(other.x[P.pelvis * 3] - x, other.x[P.pelvis * 3 + 2] - z) < breadth) {
        clear = false;
        break;
      }
    }
    if (clear) return true;
  }
  return false;
}

function teamSpacing(world, fighter, opponent, lineOfFire = AI.lineOfFire) {
  const at = point(fighter.x, P.pelvis);
  const to = point(opponent.x, P.pelvis);
  const line = vec.sub(to, at);
  const length = vec.length(line) || 1e-6;
  const ahead = vec.scale(line, 1 / length);
  const left = [-ahead[2], 0, ahead[0]];
  let strafe = 0;
  let blocked = false;
  // A comrade at his chest on the line to his man (AI.crowd leanWithin): he leans in behind him.
  let leanOn = false;
  // A kick or knee sweeps wide: it needs a team-mate-free arc beside me too.
  let kickRoom = true;
  // (In a think, only the men who can count: those near him, and those near the line to his man and just past him.)
  const reach = length + AI.pastTarget;
  const near = crowdNear(world, [[at[0], at[2], Math.max(AI.mateSpacing, AI.kickClearance)]], [[at[0], at[2], at[0] + ahead[0] * reach, at[2] + ahead[2] * reach, lineOfFire]]) ?? world.fighters;
  for (const mate of near) {
    if (mate === fighter || mate.corner !== fighter.corner || mate.state === 'out') continue;
    const offset = vec.sub(point(mate.x, P.pelvis), at);
    const along = vec.dot(offset, ahead);
    const across = vec.dot(offset, left);
    const apart = Math.hypot(offset[0], offset[2]);
    // In the way: between me and him, or crowding him, near the line.
    if (along > 0.1 && along < length + AI.pastTarget && Math.abs(across) < lineOfFire) {
      blocked = true;
      strafe += across >= 0 ? -1 : 1;
      if (along < AI.crowd.leanWithin && mate.state === 'up' && !wayRound(world, fighter, mate, left)) leanOn = true;
    } else if (apart < AI.mateSpacing) strafe += (across >= 0 ? -1 : 1) * (1 - apart / AI.mateSpacing);
    if (apart < AI.kickClearance && along > -0.2) kickRoom = false;
  }
  // A man not his to strike (a civilian, a prisoner: no foe of his) close by his man: no lunge, no meeting, no chase past him.
  // (A yes or no: the men may come in any order, crowdgrid.js crowdEach.)
  const bystander = (other) => {
    if (!kickRoom || other === fighter || other === opponent || other.corner === fighter.corner || other.state === 'out' || hostile(other, fighter)) return;
    const offset = vec.sub(point(other.x, P.pelvis), at);
    if (Math.hypot(offset[0], offset[2]) < length + AI.kickClearance && vec.dot(offset, ahead) > -0.2) kickRoom = false;
  };
  if (!crowdEach(world, at[0], at[2], length + AI.kickClearance, bystander)) world.fighters.forEach(bystander);
  // Facing turns the line: the fighter's own left is the line's left.
  return { strafe: Math.max(-1, Math.min(1, strafe)), blocked, kickRoom, leanOn };
}

/**
 * Whether a comrade stands in the way on the line to his man (teamSpacing's `blocked`): between them, or just past his man, near the
 * line. In a think, from the crowd grid walked outward from him (crowdgrid.js crowdAnyAlong: the man before him ends the look).
 */
function lineBlocked(world, fighter, opponent, lineOfFire) {
  const at = point(fighter.x, P.pelvis);
  const to = point(opponent.x, P.pelvis);
  const line = vec.sub(to, at);
  const length = vec.length(line) || 1e-6;
  const ahead = vec.scale(line, 1 / length);
  const left = [-ahead[2], 0, ahead[0]];
  const reach = length + AI.pastTarget;
  const inWay = (mate) => {
    if (mate === fighter || mate.corner !== fighter.corner || mate.state === 'out') return false;
    const offset = vec.sub(point(mate.x, P.pelvis), at);
    const along = vec.dot(offset, ahead);
    return along > 0.1 && along < reach && Math.abs(vec.dot(offset, left)) < lineOfFire;
  };
  const gridded = crowdAnyAlong(world, at[0], at[2], at[0] + ahead[0] * reach, at[2] + ahead[2] * reach, lineOfFire, inWay);
  return gridded ?? teamSpacing(world, fighter, opponent, lineOfFire).blocked;
}

/** The places round `opponent` to strike at him from `fighter`'s striking distance (AI.attackRing). */
export function attackPlaces(fighter, opponent) {
  const striking = reachOf(fighter) + opponent.body.lengths.headRadius;
  return Math.max(1, Math.min(AI.attackRing.most, Math.floor((2 * Math.PI * striking) / AI.attackRing.frontage)));
}

/** Whether a man going for him shoots from range (a bow or a gun in hand, not spent): not at close quarters. */
function shootsAt(man) {
  return Boolean(STYLES[man.style]?.ranged && man.weapon?.held && man.weapon.spec.ranged && !man.weapon.spent);
}

/**
 * Whether team-mates nearer striking distance of my man already fill the places round him (AI.attackRing): each man
 * ranked by how far he stands short of his own reach of him, so the men at him keep their places and the first of the
 * men waiting steps in when one goes.
 */
function waitingTurn(world, fighter, opponent) {
  // A man held in one of our wolf-brushes (physics/brush.js) cannot turn his blade on those who come at him: no one
  // waits his turn at him (the spears thrust past the shields' shoulders at him, as the squad was drawn up to).
  if (opponent.caught && world.fighters[opponent.caught.by].corner === fighter.corner) return false;
  const ox = opponent.x[P.pelvis * 3];
  const oz = opponent.x[P.pelvis * 3 + 2];
  const short = (man) => Math.hypot(man.x[P.pelvis * 3] - ox, man.x[P.pelvis * 3 + 2] - oz) - reachOf(man);
  const mine = short(fighter);
  const places = attackPlaces(fighter, opponent);
  // (A count: the men may come in any order, crowdgrid.js crowdEach. A man shorter of him than I stands within my
  // shortfall plus his reach: the longest weapon's, `longest`.)
  let ahead = 0;
  const count = (mate) => {
    if (mate !== fighter && mate.corner === fighter.corner && mate.state === 'up' && mate.focus === opponent.id && !shootsAt(mate) && short(mate) < mine) ahead += 1;
  };
  if (!crowdEach(world, ox, oz, Math.max(0, mine + AI.attackRing.longest), count)) world.fighters.forEach(count);
  return ahead >= places;
}

/** Clean head shots exchanged, as each side's felt threat: what one blow really did, over the chin. */
function feel(world, fighter, event) {
  if (event.kind !== 'landed' || event.target !== 'head' || !event.headDeltaV) return;
  const blend = (memory, value) => ({ sum: (memory?.sum ?? 0) + value, count: (memory?.count ?? 0) + 1 });
  if (event.defender === fighter.id) fighter.aiFelt = blend(fighter.aiFelt, event.headDeltaV / chinNow(fighter));
  if (event.attacker === fighter.id) fighter.aiDealt = blend(fighter.aiDealt, event.headDeltaV / chinNow(world.fighters[event.defender]));
}

/**
 * Confidence, −1 (afraid) to +1 (sure of himself): his best shot against
 * mine, sized up from the look of the man and corrected by what the shots
 * landed so far have actually done. A man whose punches feel weak is pressed;
 * a man who could end it with one is respected.
 */
export function confidence(fighter, opponent, world = null) {
  const judged = (looks, memory) => {
    if (!memory?.count) return looks;
    const weight = memory.count / (memory.count + AI.experienceShots);
    // A clean shot's average, scaled up to a power shot: the jabs are not the threat.
    return looks * (1 - weight) + Math.max(looks * 0.25, 1.6 * (memory.sum / memory.count)) * weight;
  };
  const mine = judged(strikeThreat(fighter, opponent), fighter.aiDealt);
  const theirs = judged(strikeThreat(opponent, fighter), fighter.aiFelt);
  let nerve = Math.log(mine / theirs) / Math.log(AI.confidenceRatio);
  // Good armour is courage.
  nerve += fighter.body.gear.courage;
  // A longer reach is frightening in itself: he can hit me before I can hit him.
  nerve -= AI.reachFear * Math.max(0, reachOf(opponent) - reachOf(fighter));
  // Outnumbering is courage, a little; being outnumbered, fear (AI.numbers).
  if (world) nerve += numbersNerve(world, fighter.corner, opponent.corner);
  return Math.max(-1, Math.min(1, nerve));
}

/**
 * What the heads on each side do to the nerve of a man of `mine` against `theirs` (AI.numbers): each doubling counting less
 * than the last, to `most` at the very most; as much as the men of the many are a match for the men of the few (their average
 * strength, AI.strength, from world.sides once the men have thought). Positive to the side that outnumbers.
 */
export function numbersNerve(world, mine, theirs) {
  const spec = AI.numbers;
  const ours = Math.max(1, standingOf(world, mine));
  const others = Math.max(1, standingOf(world, theirs));
  if (ours === others) return 0;
  const doublings = Math.abs(Math.log2(ours / others));
  const mean = (corner) => {
    const side = world.sides?.[corner];
    return side?.fighting ? side.strength / side.fighting : null;
  };
  const [many, few] = ours > others ? [mine, theirs] : [theirs, mine];
  const match = mean(many) && mean(few) ? Math.min(1, mean(many) / mean(few)) : 1;
  return Math.sign(ours - others) * spec.most * (doublings / (doublings + spec.half)) * match;
}

/**
 * Whether this fighter must keep out of his opponent's reach: outreached
 * (a sword against fists, a spear against a sword) or facing an edge or a
 * point with nothing as long in his own hands.
 */
export function outreached(fighter, opponent) {
  // His blade caught in a wolf-brush (physics/brush.js) reaches no one: he is gone in on, not held off.
  if (opponent.caught) return false;
  const theirs = opponent.weapon?.held ? fullSpec(opponent.weapon) : null;
  const mine = fighter.weapon?.held ? fullSpec(fighter.weapon) : null;
  if (reachOf(opponent) - reachOf(fighter) > AI.blade.outreachedBy) return true;
  const sharp = theirs && Object.values(theirs.harm).some((mix) => (mix.cut ?? 0) + (mix.pierce ?? 0) > 0.3);
  return Boolean(sharp && !(mine && mine.length >= theirs.length - 0.1));
}

/**
 * A weapon lying loose, and nothing in my hands: go and get it, if it is
 * nearer me than any of them and no one stands close enough to hit me
 * while I stoop (or it is at my feet). Walk to it, stoop, take it.
 * Returns whether this fighter is on it.
 */
function goForWeapon(world, fighter, opponent, dt) {
  if (fighter.pickup) {
    fighter.move = 0;
    fighter.strafe = 0;
    return true;
  }
  // A man of a shield style who has lost his wants it back, whatever is in his hand.
  const wantsShield = Boolean(STYLES[fighter.style]?.shield) && !fighter.shield && !armGone(fighter, 'l');
  // A beast (`unarmed` kit) takes up no weapon; nor a man with no hand to hold it in (maiming.js).
  // (Nor a man who let his own fall to wrestle (physics.js goToGrips) while his man is still on his feet before him.)
  const wrestling = fighter.style === 'ringen' && opponent?.state === 'up';
  const wantsWeapon = !fighter.weapon?.held && !wrestling && !fighter.body.gear.unarmed && !(armGone(fighter, 'l') && armGone(fighter, 'r'));
  // Nothing loose on the floor he wants (the usual case): no thought, and no draw on the bout's randomness.
  const loose = world.debris?.some((debris) => !debris.taken && debris.resting && ((debris.kind === 'weapon' && wantsWeapon) || (debris.kind === 'shield' && wantsShield)));
  if (!loose || fighter.clinch || fighter.pin || fighter.punch || !AI.pickup.enabled) {
    fighter.aiPickupFor = null;
    return false;
  }
  const at = point(fighter.x, P.pelvis);
  const flat = (a, b) => Math.hypot(a[0] - b[0], a[2] - b[2]);
  const enemies = world.fighters.filter((other) => foeOf(fighter, other) && other.state === 'up');
  const attackingMe = enemies.some((other) => other.punch?.target === fighter.id);
  // Still worth it: loose, on the floor, and nearer me than any of them.
  const worth = (debris) => {
    // A standard is taken up only by its own side's chosen man (takeUpStandard).
    if (!debris || debris.taken || !debris.resting) return null;
    if (debris.kind === 'shield' ? !wantsShield : debris.kind !== 'weapon' || !wantsWeapon || WEAPONS[debris.weapon]?.flag) return null;
    // Not a weapon he cannot lift (handling.js), nor one for a hand he has lost.
    if (debris.kind === 'weapon' && !handling(fighter.body, WEAPONS[debris.weapon]).canHold) return null;
    if (debris.kind === 'weapon' && armGone(fighter, WEAPONS[debris.weapon].hand === 'l' ? 'l' : 'r')) return null;
    // Nor a bow or a gun he has nothing left to shoot from (physics/ranged.js ammoLeft).
    if (debris.kind === 'weapon' && WEAPONS[debris.weapon]?.ranged && ammoLeft(fighter, { spec: WEAPONS[debris.weapon] }) <= 0) return null;
    const mine = flat(debris.x, at);
    const theirs = enemies.reduce((least, other) => Math.min(least, flat(debris.x, point(other.x, P.pelvis))), Infinity);
    if (mine > AI.pickup.maxDistance || (mine > AI.pickup.atFeet && mine > theirs - AI.pickup.margin)) return null;
    // A gun is no use with him on top of you: only with room to raise it.
    const nearest = enemies.reduce((least, other) => Math.min(least, flat(at, point(other.x, P.pelvis))), Infinity);
    if (WEAPONS[debris.weapon]?.ranged && nearest < (STYLES.handgun.ranged.flee ?? 2.4)) return null;
    // A shield only when there is time for it: nobody within `shieldClear` m,
    // no blow coming, and a weapon in his hand (a weapon on the floor first).
    if (debris.kind === 'shield' && (nearest < AI.pickup.shieldClear || attackingMe || wantsWeapon)) return null;
    return mine;
  };
  let target = world.debris?.[fighter.aiPickupFor];
  let mine = worth(target);
  if (mine === null) {
    fighter.aiPickupFor = null;
    target = null;
    // Not while a blow is coming at me; then, now and then, when one is there for the taking.
    if (attackingMe || world.random() > AI.pickup.eagerness * dt) return false;
    for (const debris of world.debris ?? []) {
      const distance = worth(debris);
      if (distance !== null && (mine === null || distance < mine)) {
        mine = distance;
        target = debris;
      }
    }
    if (!target) return false;
    fighter.aiPickupFor = target.id;
  }
  fighter.goTo = target.x;
  fighter.strafe = 0;
  fighter.aiCombo = null;
  const below = Math.min(fighter.x[P.lFoot * 3 + 1], fighter.x[P.rFoot * 3 + 1]) - target.x[1];
  if (mine > AI.pickup.stoopAt || below > AI.pickup.reachDown) {
    fighter.move = Math.min(1.4, 0.6 + mine);
    return true;
  }
  fighter.move = 0;
  startPickup(world, fighter, target);
  return true;
}

/**
 * A mixed fighter changes style now and then, between strikes, never to a
 * weapon style: a spell of boxing, then of kicking, of clinching, of pushing.
 */
function switchMix(world, fighter, dt) {
  const mix = STYLES[fighter.mixed]?.mix;
  if (!mix || fighter.punch || fighter.clinch || fighter.weapon?.held) return;
  fighter.mixFor = (fighter.mixFor ?? AI.mix.seconds * (0.5 + world.random())) - dt;
  if (fighter.mixFor > 0) return;
  const others = mix.filter((key) => key !== fighter.style);
  const next = others[Math.floor(world.random() * others.length)];
  fighter.style = next;
  fighter.mixFor = AI.mix.seconds * (0.5 + world.random());
  fighter.aiCombo = null;
  world.events.push({ time: world.time, kind: 'styleSwitch', fighter: fighter.id, style: next, effects: [`switches to ${STYLES[next].label}`] });
}

/** Spread of one temperament trait round 1: e^(±spread). */
function trait(random) {
  return Math.exp((random() * 2 - 1) * AI.cadence.spread);
}

/**
 * A fighter's own cadence for now: how long he moves and how long he works,
 * how much of his work comes in bursts and how far he circles. From his
 * style, his game plan, his own temperament (drawn once, his for the
 * bout) and his nerve: confidence works longer and waits less.
 */
function cadenceOf(world, fighter, style, plan, nerve) {
  fighter.temperament ??= { work: trait(world.random), move: trait(world.random), burst: trait(world.random), mobility: trait(world.random) };
  const own = fighter.temperament;
  const base = { work: 1, move: 1, burst: 0.5, mobility: 0.5, ...style.cadence };
  const tilt = plan.cadence ?? {};
  return {
    work: AI.cadence.workSeconds * base.work * (tilt.work ?? 1) * own.work * Math.exp(AI.confidence.cadence * nerve),
    move: AI.cadence.moveSeconds * base.move * (tilt.move ?? 1) * own.move * Math.exp(-AI.confidence.cadence * nerve),
    burst: Math.min(1, base.burst * (tilt.burst ?? 1) * own.burst),
    mobility: Math.min(1, base.mobility * (tilt.mobility ?? 1) * own.mobility),
    opening: AI.cadence.openingChance * (tilt.opening ?? 1),
    nerve,
  };
}

/** Draw how long a phase lasts: around its mean, never instant. */
function phaseLength(random, mean) {
  return mean * (0.4 + 1.2 * random());
}

/**
 * Move or work. Moving, a fighter circles at his distance and throws
 * nothing unless an opening shows; working, he attacks, much of it in
 * bursts. Facing a longer reach or a blade (`wary`), moving means holding
 * outside that reach, working means a surge in for one burst, and a
 * retreat follows. Sets the fighter's footwork; returns whether he may
 * start an attack now.
 */
/** His quality as a soldier, 0 (a levy) to 1 (an elite) (AI.hesitation quality): his training, or his side's discipline. */
export function troopQuality(world, fighter) {
  const spec = AI.hesitation.quality;
  const trained = Math.max(0, Math.min(1, ((fighter.body.skill ?? 0.5) - spec.levy) / (spec.elite - spec.levy)));
  return 1 - (1 - trained) * (1 - disciplineOf(world, fighter));
}

/**
 * How readily he stalls short of contact with `opponent`, 0..1 (AI.hesitation): his quality above all, then his fear, the
 * other man's strength against his own, the comrades at his shoulders, his place in the ranks and his leader near him.
 * A frenzied man (gear.frenzy) never does.
 */
export function hesitancy(world, fighter, opponent) {
  const spec = AI.hesitation;
  if (fighter.body.gear.frenzy) return 0;
  const at = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  const apart = (other) => Math.hypot(other.x[P.pelvis * 3] - at[0], other.x[P.pelvis * 3 + 2] - at[1]);
  const beside = world.fighters.filter((other) => other !== fighter && other.corner === fighter.corner && other.state === 'up' && !other.panicked && !other.crawling && apart(other) <= spec.beside).length;
  const formed = fighter.slot && world.formations?.[fighter.formation] ? 1 : 0;
  const odds = Math.max(-1, Math.min(1, Math.log(Math.max(1e-6, strengthOf(opponent)) / Math.max(1e-6, strengthOf(fighter))) / spec.oddsSpan));
  const nerve = spec.base + spec.fear * (fighter.fear ?? 0) + spec.odds * odds - spec.support * Math.min(beside, spec.supportMost) - spec.formed * formed - spec.led * (ledNear(world, fighter) ? 1 : 0);
  return Math.max(0, Math.min(1, (1 - troopQuality(world, fighter)) ** spec.quality.power * (1 - fighter.body.gear.courage) * nerve));
}

/** His side's leader or general on his feet within AI.hesitation `leaderWithin` m of him (not himself). */
function ledNear(world, fighter) {
  const side = world.leaders?.[fighter.corner];
  const leader = side?.general ?? side?.leader;
  if (!leader || leader === fighter || leader.state !== 'up' || leader.panicked) return false;
  return Math.hypot(leader.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], leader.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]) <= AI.hesitation.leaderWithin;
}

/** A comrade within AI.hesitation `beside` m of him gone in to grips the last `followFresh` s: he follows him in. */
function comradeWentIn(world, fighter) {
  const spec = AI.hesitation;
  return world.fighters.some((other) => other !== fighter && other.corner === fighter.corner && other.state === 'up' && world.time - (other.contactAt ?? -Infinity) <= spec.followFresh
    && Math.hypot(other.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], other.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]) <= spec.beside);
}

/**
 * Whether `other` is coming at `fighter` from within `within` m (AI.hesitation metAt): an enemy on his feet who goes in,
 * closing on him at a walk's half or more. Any man who never stalls (a charger, an elite, a fanatic: a line of them coming
 * on is met all along it); and his own man (`opponent`) once he has made up his mind in his own band. Not another
 * stalled man's shuffling and feints, nor a man still walking up who will stall at his own band, nor one going in at
 * the man beside him (that one his neighbour meets; he follows, AI.hesitation follow).
 */
function comingAt(world, other, fighter, within, opponent) {
  if (!foeOf(fighter, other) || other.state !== 'up' || other.panicked || other.hesitant?.stalled) return false;
  const toMe = [fighter.x[P.pelvis * 3] - other.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2] - other.x[P.pelvis * 3 + 2]];
  const apart = Math.hypot(toMe[0], toMe[1]);
  if (apart > within) return false;
  const his = other.rootVelocity ?? [0, 0];
  if ((his[0] * toMe[0] + his[1] * toMe[1]) / Math.max(1e-6, apart) < AI.hesitation.metAt) return false;
  return (other === opponent && Boolean(other.hesitant)) || (other.body.inputs.charging ?? 1) > 1 || hesitancy(world, other, fighter) === 0;
}

/**
 * Hesitation before contact (AI.hesitation): coming into the band a few paces short of the enemy's reach, he may stall
 * there (hesitancy, decided once as he comes into it), shuffling, feinting and swaying, until his nerve comes, his leader
 * pushes him or a comrade beside him goes in; or until the other man comes to him. True while he holds short (his feet
 * set here); false and he closes as ever.
 */
function holdShort(world, fighter, opponent, distance, range, dt) {
  const spec = AI.hesitation;
  const near = Math.max(range, reachOf(opponent) + fighter.body.lengths.headRadius);
  const battle = (world.sides?.[fighter.corner]?.men ?? 0) >= AI.rout.minSide;
  const exempt = !spec.on || !battle || fighter.player || opponent.state !== 'up' || knowsNoFear(world, fighter) || (fighter.body.inputs.charging ?? 1) > 1;
  const fought = world.time - (fighter.contactAt ?? -Infinity) < spec.afterContact;
  if (exempt || fought || distance <= range + AI.rangeSlack || distance > near + spec.band) {
    fighter.hesitant = null;
    return false;
  }
  const hesitant = hesitancy(world, fighter, opponent);
  fighter.hesitant ??= { since: world.time, stalled: hesitant > 0 && world.random() < hesitant };
  const state = fighter.hesitant;
  if (!state.stalled) return false;
  const rate = spec.go * (1 - hesitant) + spec.goLeast + (ledNear(world, fighter) ? spec.push : 0) + (comradeWentIn(world, fighter) ? spec.follow * (1 - spec.followTimid * hesitant) : 0);
  const comeAt = world.fighters.some((other) => comingAt(world, other, fighter, near + spec.band, opponent));
  if (comeAt || world.time - state.since > spec.longest || world.random() < rate * dt) {
    state.stalled = false;
    return false;
  }
  const hold = near + spec.holdOff;
  const sway = Math.sin(world.time * spec.feintRate * Math.PI * 2 + fighter.id * 1.7);
  if (distance > hold + spec.slack) fighter.move = spec.shuffle;
  // (Come at by a bolder man, he stands and lets him come: the stall gives no ground, it only goes no further.)
  else if (distance < hold - spec.slack) fighter.move = 0;
  else fighter.move = spec.feint * sway;
  fighter.running = false;
  fighter.strafe = Math.max(-1, Math.min(1, fighter.strafe + spec.sway * Math.cos(world.time * spec.feintRate * Math.PI + fighter.id)));
  return true;
}

function cadenceStep(world, fighter, opponent, { distance, range, wary, cadence, dt, pressing = false }) {
  const random = world.random;
  const blade = AI.blade;
  const safe = reachOf(opponent) + fighter.body.lengths.headRadius + blade.margin;
  const myRange = reachOf(fighter) + opponent.body.lengths.headRadius;
  let phase = fighter.aiCadence;
  // A man held in one of my side's wolf-brushes (physics/brush.js) cannot come at me: there is nothing to wait for or
  // keep out of. Up to where my point lands (AI.squad.strikeAt of my reach), and strike. A long weapon's head strikes only
  // past its dead length (AI.pointRoom): he stands midway between there and as far as its blows reach, the point on him.
  if (heldByMine(world, fighter, opponent)) {
    const line = pointRoomOf(fighter, opponent);
    if (line === null) {
      const at = myRange * AI.squad.strikeAt;
      fighter.move = distance > at + AI.rangeSlack ? 1 : distance < at - AI.rangeSlack * 2 ? -0.5 : 0;
    } else {
      const far = Math.max(line, headReach(fighter, opponent));
      const at = (line + far) / 2;
      const band = (far - line) / 4;
      fighter.move = distance > at + band ? 1 : distance < at - band ? -0.5 : 0;
    }
    return true;
  }
  // Blown, and safe to: out of his reach to get his wind back (AI.breather). He strikes only at a man who comes into his reach.
  if (catchBreath(world, fighter, opponent, distance, dt)) return distance <= myRange + AI.rangeSlack;
  // The longer weapon: hold at the edge of his reach, inside mine; answer
  // whoever steps in with a burst; step back when pressed.
  const outreaching = !wary && !relentless(fighter) && fighter.weapon?.held && reachOf(fighter) - reachOf(opponent) > blade.outreachedBy;
  if (outreaching) return holdTheRange(world, fighter, opponent, distance, cadence, dt);
  const start = (name, length) => {
    phase = fighter.aiCadence = { name, t: 0, length, thrownAtStart: fighter.stats.thrown, burstLeft: 0 };
    if (name === 'work' && wary) world.events.push({ time: world.time, kind: 'surge', fighter: fighter.id, style: fighter.style, effects: [] });
  };
  // A machine works without a pause, and wary of nothing (AI.machine); so does a relentless man (AI.relentless).
  if (fighter.body.gear.machine || relentless(fighter)) {
    wary = false;
    if (phase?.name !== 'work') start('work', Infinity);
  }
  // (Wary of a longer reach or an edge, he opens by sizing it up out of its reach, not by running onto it.)
  if (!phase) start(wary ? 'move' : 'work', phaseLength(random, wary ? cadence.move : cadence.work));
  phase.t += dt;
  // Openings: he is recovering from a blow, committed, giving ground, or
  // his weapon's point is off the line to me.
  const offLine = opponent.weapon?.held && (() => {
    const toMe = vec.normalize(vec.sub(point(fighter.x, P.pelvis), point(opponent.x, P.pelvis)));
    const d = opponent.weapon.dir;
    return (d[0] * toMe[0] + d[2] * toMe[2]) / (Math.hypot(d[0], d[2]) || 1) < AI.openingAngle;
  })();
  const recovering = (opponent.punch && opponent.punch.t > opponent.punch.spec.extendUntil) || opponent.committed > 0 || opponent.defence?.name === 'stepBack' || offLine;
  // Afraid, he lets the distance open rather than walk back into range.
  const approach = Math.max(0.3, 1 + Math.min(0, cadence.nerve) * AI.confidence.pressure * 0.5);
  if (phase.name === 'move') {
    // A point in line: not rushed when his wait is up, drawn out at its reach instead (AI.pointInLine).
    const drawing = wary && phase.t > phase.length && !recovering && waitsOnPoint(world, fighter, opponent, phase);
    // Circle at my distance (out of his reach if he outreaches me).
    const hold = wary ? (drawing ? headReach(opponent, fighter) - AI.pointInLine.draw : safe) : range;
    if (distance < hold - blade.slack) fighter.move = wary ? -1 : -0.7;
    else if (distance > hold + blade.slack) fighter.move = (wary ? 0.6 : 1) * approach;
    else fighter.move *= Math.exp(-dt * 4);
    fighter.strafe = Math.max(-1, Math.min(1, fighter.strafe + (fighter.id % 2 ? 1 : -1) * cadence.mobility + uphillStrafe(fighter, opponent) * cadence.mobility));
    // Pressing (AI.press): a man who walks into his range, or misses, is met at once.
    const met = pressing && AI.press.meet && (recovering || distance <= (wary ? myRange : range) + AI.rangeSlack);
    // (Waiting on the point, its miss or its beat is what he waited for: he goes at once.)
    const opening = met || (recovering && (phase.onPoint || random() < cadence.opening * dt * 10));
    if (((phase.t > phase.length && !drawing) || opening) && fighter.stamina > (wary ? 0.3 : 0.15)) start('work', wary ? blade.surgeSeconds : phaseLength(random, cadence.work));
    return false;
  }
  if (phase.name === 'retreat') {
    fighter.move = -blade.retreatSpeed;
    if (distance > safe || !wary) start('move', phaseLength(random, cadence.move));
    return false;
  }
  // Working.
  if (wary) {
    fighter.move = distance > myRange * 0.85 ? blade.surgeSpeed : 0.4;
    fighter.strafe = 0;
    const thrown = fighter.stats.thrown - phase.thrownAtStart;
    const hit = (fighter.aiLastHit ?? -Infinity) > world.time - phase.t;
    if (!phase.burstSize) phase.burstSize = 1 + Math.floor(random() * (1 + 3 * cadence.burst));
    if ((thrown >= phase.burstSize && !fighter.punch) || phase.t > phase.length || hit) start('retreat', 0);
    fighter.cooldown = Math.min(fighter.cooldown, AI.cadence.burstGap);
    return true;
  }
  // Sure of himself, he works from closer still: he walks his man down.
  const workRange = range - AI.confidence.closer * Math.max(0, cadence.nerve);
  // Coming into his range he checks his pace (AI.approachBrake m out, down to approachFloor): he arrives set, not walking onto the other man's fist.
  if (distance > workRange + AI.rangeSlack) fighter.move = approach * Math.min(1, AI.approachFloor + (distance - workRange) / AI.approachBrake);
  else if (distance < workRange - AI.rangeSlack * 2 && !fighter.clinch) fighter.move = relentless(fighter) ? 0 : -0.7;
  else fighter.move *= Math.exp(-dt * 4);
  // Pressing (AI.press): a man giving ground just beyond his range is gone after at a surge, not followed at a walk.
  const away = [opponent.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], opponent.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]];
  const giving = ((opponent.rootVelocity?.[0] ?? 0) * away[0] + (opponent.rootVelocity?.[1] ?? 0) * away[1]) / Math.max(1e-6, distance) > 0.2;
  if (pressing && giving && distance > workRange + AI.rangeSlack && distance < workRange + AI.press.chaseWithin) fighter.move = Math.max(fighter.move, AI.press.chase * approach);
  if (fighter.stamina < 0.25 && distance < range + 0.4 && !relentless(fighter)) fighter.move = -0.6;
  if (phase.t > phase.length && !fighter.punch && !fighter.aiCombo?.length) start('move', phaseLength(random, cadence.move));
  return true;
}

/**
 * A point held in line on him (AI.pointInLine): his man's weapon a thrusting one that outreaches his, held toward him (the
 * caller has seen no blow of it out or coming back). Whether he waits on it rather than surge: decided once for each spell
 * (by his reading), and only for `most` s past the spell's end.
 */
function waitsOnPoint(world, fighter, opponent, phase) {
  const spec = AI.pointInLine;
  if (fighter.player || opponent.state !== 'up' || opponent.clinch || !opponent.weapon?.held || phase.t - phase.length > spec.most) return false;
  if (reachOf(opponent) - reachOf(fighter) <= AI.blade.outreachedBy) return false;
  const thrusts = Object.keys((STYLES[opponent.style] ?? STYLES.mix).attacks).some((name) => MOVES[name]?.mode === 'thrust' && strikesWithHead(name));
  if (!thrusts) return false;
  phase.onPoint ??= world.random() < readingOf(fighter) * spec.wait;
  return phase.onPoint;
}

/**
 * Getting his wind (AI.breather): blown (his stamina under `below`, the sooner the hotter he is), with no blow of his man's coming
 * at him and not held in a clinch, he steps back out of his man's reach and stands off there, facing him, until his stamina is
 * back to `until`. Returns whether he is getting it now (his footwork set). A machine never tires; a relentless man never steps
 * back; the player decides for himself.
 */
function catchBreath(world, fighter, opponent, distance, dt) {
  if (fighter.body.gear.machine || relentless(fighter) || fighter.player) return false;
  const spec = AI.breather;
  if (fighter.aiBreather && fighter.stamina >= spec.until) {
    fighter.aiBreather = null;
    // Back in: a spell of work begins from here.
    fighter.aiCadence = null;
    return false;
  }
  if (!fighter.aiBreather) {
    const spent = fighter.stamina < spec.below + spec.hot * heatStrain(fighter);
    const danger = opponent.punch?.target === fighter.id || fighter.clinch || opponent.clinch?.target === fighter.id;
    if (!spent || danger) return false;
    fighter.aiBreather = { since: world.time };
  }
  const safe = reachOf(opponent) + fighter.body.lengths.headRadius + spec.margin;
  if (distance < safe - AI.blade.slack) fighter.move = -spec.pace;
  else if (distance > safe + AI.blade.slack) fighter.move = 0.3;
  else fighter.move *= Math.exp(-dt * 4);
  fighter.strafe = 0;
  fighter.running = false;
  return true;
}

/**
 * Footwork with the longer weapon: stand just outside his reach and well
 * inside my own, so he must come through my range to reach me. When he
 * steps in (or surges), meet him with a quick burst; when he is inside
 * his own range, give ground. Attacks are thrown whenever he is in reach.
 */
function holdTheRange(world, fighter, opponent, distance, cadence, dt) {
  const spec = AI.range;
  const mine = reachOf(fighter) + opponent.body.lengths.headRadius;
  const his = reachOf(opponent) + fighter.body.lengths.headRadius;
  const style = STYLES[fighter.style];
  // A point weapon (`keepPoint`) is held off where its point, not its shaft, arrives: at that share of my reach.
  const hold = Math.max(Math.min(mine - (style?.rangeInside ?? spec.inside), Math.max(his + spec.outside, mine * 0.6)), mine * (style?.keepPoint ?? 0));
  if (distance < his) fighter.move = -1;
  else if (distance < hold - AI.blade.slack) fighter.move = -0.6;
  else if (distance > hold + AI.blade.slack) fighter.move = 0.8;
  else fighter.move *= Math.exp(-dt * 4);
  fighter.strafe = Math.max(-1, Math.min(1, fighter.strafe + ((fighter.id % 2 ? 1 : -1) + uphillStrafe(fighter, opponent)) * cadence.mobility * 0.5));
  // Backing: off the line, and along a wall rather than into it (AI.giveGround).
  if (distance < hold - AI.blade.slack) giveGround(world, fighter, opponent);
  // Coming in: the moment to strike, and to keep striking.
  const closing = (fighter.aiLastGap ?? distance) - distance;
  fighter.aiLastGap = distance;
  const comingIn = distance < mine && (closing > spec.closingSpeed * dt || opponent.aiCadence?.name === 'work');
  // A style that tires fast (a heavy lance) meets him with a burst only while it has the wind for one (`burstAbove`, stamina).
  if (comingIn && !fighter.punch && !fighter.aiBurst && fighter.stamina > (style?.burstAbove ?? 0)) {
    fighter.aiBurst = { left: spec.burstMin + Math.floor(world.random() * (1 + spec.burstRange * cadence.burst)) };
  }
  if (fighter.aiBurst) {
    fighter.cooldown = Math.min(fighter.cooldown, AI.cadence.burstGap);
    if (fighter.aiBurst.thrown === undefined) fighter.aiBurst.thrown = fighter.stats.thrown;
    if (fighter.stats.thrown - fighter.aiBurst.thrown >= fighter.aiBurst.left || distance > mine + 0.3) fighter.aiBurst = null;
  }
  return true;
}

/** Whether his man is held in one of his own side's wolf-brushes (physics/brush.js): he cannot come at anyone. */
const heldByMine = (world, fighter, man) => Boolean(man.caught) && world.fighters[man.caught.by].corner === fighter.corner;

/** As far (m, hips to hips) as the furthest-reaching blow of his weapon's head lands on his man. */
function headReach(fighter, opponent) {
  const weapon = fighter.weapon?.held ? fighter.weapon.spec : null;
  const attacks = Object.keys((STYLES[fighter.style] ?? STYLES.mix).attacks).filter(strikesWithHead);
  return Math.max(0, ...attacks.map((name) => moveRange(MOVES[name], fighter.body, weapon))) + opponent.body.lengths.headRadius;
}

/** How far (m) his man stands beyond where his long weapon begins to strike (moves.js pointRoomOf); null for a short one. */
function pointGap(fighter, opponent) {
  const line = pointRoomOf(fighter, opponent);
  if (line === null) return null;
  return Math.hypot(opponent.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], opponent.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]) - line;
}

/**
 * A relentless man's footwork (AI.relentless): never back from his man; and with a wall (or his pen's edge, or the arena's) close at his back on
 * the line from his man, a step out along it to whichever side is clear (toward the man and open ground), going forward as he does, so that he
 * is never pinned in a corner.
 */
/** Whether the way from `at` (his hips) `far` m along (dx, dz) runs into a wall, the edge of his pen or of the floor. */
function wayBlocked(world, fighter, at, dx, dz, far) {
  const to = [at[0] + dx * far, at[2] + dz * far];
  const terrain = world.arena.terrain;
  if (terrain && rayBlocked(terrain, [at[0], at[2]], to, (fighter.lift ?? 0) + 0.6)) return true;
  const pen = fighter.spawn?.pen;
  if (pen && (Math.abs(to[0] - pen.at[0]) > pen.size[0] / 2 || Math.abs(to[1] - pen.at[1]) > pen.size[1] / 2)) return true;
  const { halfX, halfZ, open } = world.arena;
  return !open && (Math.abs(to[0]) > halfX || Math.abs(to[1]) > halfZ);
}

/**
 * Giving ground with the longer weapon (AI.giveGround): back and off his man's line, the same side while he gives; his back
 * to a wall or the floor's edge, along it to the open side. Open ground only: a man in the ranks gives straight back (makeRoom).
 */
function giveGround(world, fighter, opponent) {
  const spec = AI.giveGround;
  if (fighter.slot || fighter.clinch || fighter.move >= 0) return;
  const at = point(fighter.x, P.pelvis);
  const away = [at[0] - opponent.x[P.pelvis * 3], at[2] - opponent.x[P.pelvis * 3 + 2]];
  const length = Math.hypot(away[0], away[1]) || 1;
  const back = [away[0] / length, away[1] / length];
  const left = yawRotate([0, 0, 1], fighter.yaw);
  const recent = fighter.aiGive && world.time - fighter.aiGive.seen < 0.5 ? fighter.aiGive : null;
  let sign = recent?.sign ?? (fighter.id % 2 ? 1 : -1);
  const offLine = spec.offLine * (0.5 + (fighter.body.skill ?? 0.5));
  if (wayBlocked(world, fighter, at, back[0], back[1], spec.wallProbe)) {
    const clear = [sign, -sign].filter((side) => !wayBlocked(world, fighter, at, left[0] * side, left[2] * side, spec.sideProbe));
    if (clear.length) sign = clear[0];
    fighter.move = Math.max(fighter.move, -spec.alongBack);
    fighter.strafe = sign;
  } else {
    fighter.strafe = Math.max(-1, Math.min(1, sign * offLine));
  }
  fighter.aiGive = { sign, seen: world.time };
}

function pressOn(world, fighter, opponent) {
  const spec = AI.relentless;
  if (fighter.move < 0) fighter.move = 0;
  if (fighter.clinch || opponent.state !== 'up') return;
  fighter.move = Math.max(fighter.move, spec.drive);
  const at = point(fighter.x, P.pelvis);
  const away = [at[0] - opponent.x[P.pelvis * 3], at[2] - opponent.x[P.pelvis * 3 + 2]];
  const length = Math.hypot(away[0], away[1]) || 1;
  const back = [away[0] / length, away[1] / length];
  const blocked = (dx, dz, far) => wayBlocked(world, fighter, at, dx, dz, far);
  if (!blocked(back[0], back[1], spec.wallProbe)) return;
  // His left, as he faces (physics.js strafe: + to the left).
  const left = yawRotate([0, 0, 1], fighter.yaw);
  const sides = [1, -1].filter((sign) => !blocked(left[0] * sign, left[2] * sign, spec.sideProbe));
  if (!sides.length) return;
  // (Both clear: the side the wall leans from, the one whose way out goes less back toward the wall.)
  const sign = sides.length === 1 ? sides[0] : (left[0] * back[0] + left[2] * back[1] <= 0 ? 1 : -1);
  fighter.strafe = sign;
  fighter.move = Math.max(fighter.move, spec.outPace);
  fighter.aiUnpinned = world.time;
}

/**
 * A long weapon's room (AI.pointRoom): his man nearer than where its striking part begins, he gives ground, and until the
 * man is `room` past that line again (or `patience` has run out, or his place in the ranks lets him give no more) the
 * weapon's head is not struck with. Returns whether he holds those blows.
 */
function makeRoom(world, fighter, opponent) {
  const spec = AI.pointRoom;
  const gap = opponent.state === 'up' && !fighter.clinch && !fighter.mount ? pointGap(fighter, opponent) : null;
  // (Kept only while it is looked at each step: a spell away from him, the patience starts again.)
  const kept = fighter.aiRoom && world.time - fighter.aiRoom.seen <= spec.forget ? fighter.aiRoom : null;
  // (A man held in his side's wolf-brush does not press in after him: once out past the line, the point is on him.)
  if (gap === null || gap >= (kept && !heldByMine(world, fighter, opponent) ? spec.room : 0)) {
    fighter.aiRoom = null;
    return false;
  }
  fighter.aiRoom = { since: kept?.since ?? world.time, seen: world.time };
  const formation = fighter.slot ? world.formations?.[fighter.formation] : null;
  if (formation && -aheadOfSlot(fighter, formation) >= spec.rankGive) return false;
  fighter.move = Math.min(fighter.move, -spec.pace);
  fighter.running = false;
  giveGround(world, fighter, opponent);
  return world.time - fighter.aiRoom.since < (gap < -spec.deep ? spec.deepPatience : spec.patience);
}

/**
 * The grip a weapon is choked up to (AI.chokeUp): m of it ahead of the main hand; null for one that is not choked (one
 * hand, a sliding staff, a gun, a short weapon, one too long overall, or a style with no thrust of its head).
 */
export function chokedLead(spec, style) {
  const choke = AI.chokeUp;
  if (!spec || spec.slides || spec.ranged || spec.longGun || spec.hands === 'one' || spec.strikeFrom < POINT_ROOM.deadFrom || spec.length + spec.handle > choke.longest) return null;
  const head = Object.entries(style?.attacks ?? {}).filter(([name]) => strikesWithHead(name));
  const all = head.reduce((sum, [, weight]) => sum + weight, 0);
  const thrust = head.reduce((sum, [name, weight]) => sum + (MOVES[name].mode === 'thrust' ? weight : 0), 0);
  if (!(all > 0) || thrust / all < choke.thrusts) return null;
  const point = spec.length - spec.strikeFrom;
  return Math.min(spec.length, point + Math.max(choke.keep * spec.strikeFrom, (spec.spacing ?? 0) + WORLD.grip.headClear));
}

/** His hands slid up the shaft on a man inside its head, and back out when he is clear again (AI.chokeUp). */
function chokeUp(fighter, opponent, distance) {
  const spec = AI.chokeUp;
  const weapon = fighter.weapon;
  if (!weapon) return;
  const base = weapon.gripBase ?? weapon.spec;
  const lead = weapon.held && weapon.braceLead === undefined && opponent.state === 'up' ? chokedLead(base, STYLES[fighter.style]) : null;
  if (lead === null) {
    weapon.chokeLead = undefined;
    return;
  }
  const line = fighter.body.reach + base.strikeFrom + opponent.body.lengths.headRadius;
  if (distance < line - spec.inside) weapon.chokeLead = lead;
  else if (distance > line + spec.room) weapon.chokeLead = undefined;
}

/** Whether a move strikes with the weapon's head: one a man inside the head meets only the haft of. */
const strikesWithHead = (name) => MOVES[name]?.reach === 'weapon';

/** A blow of the weapon's head just begun with his man within `lungeFrom` of where it starts to strike: made planted (AI.pointRoom). */
function plantNearPoint(fighter, opponent) {
  if (!fighter.punch || !strikesWithHead(fighter.punch.type)) return;
  const gap = pointGap(fighter, opponent);
  if (gap !== null && gap < AI.pointRoom.lungeFrom) fighter.punch.planted = true;
}

/**
 * The rest after an attack: in a burst, hardly any; between bursts the
 * style's rest, stretched so that a bursty fighter throws about as much
 * over a round as an even one, only bunched.
 */
function nextGap(world, fighter, style, plan, cadence) {
  const random = world.random;
  const phase = fighter.aiCadence;
  if (fighter.body.gear.machine) return restAfterAttack(fighter, style, random) * AI.machine.rest;
  if (relentless(fighter)) return restAfterAttack(fighter, style, random) * AI.relentless.rest;
  if (phase?.burstLeft > 0) {
    phase.burstLeft -= 1;
    return AI.cadence.burstGap;
  }
  const size = random() < cadence.burst ? 1 + Math.floor(random() * (1 + 3 * cadence.burst)) : 0;
  if (phase) phase.burstLeft = size;
  return restAfterAttack(fighter, style, random) * plan.tempo * (1 + size * 0.6);
}

/**
 * The last man of his side is down: kneel over him and hold him there. Go
 * to his side, level with his chest, and take hold once there. Returns
 * whether this fighter is on it (false: stand off as usual).
 */
function holdDown(world, fighter, opponent) {
  if (fighter.pin) {
    fighter.move = 0;
    fighter.strafe = 0;
    return true;
  }
  if (world.rules?.noPins) return false;
  // Nobody takes hold of a man on fire; a style that covers a man down from where it stands (`ranged.coverDown`: the flamethrower,
  // his wand on him) does not go in to hold him while it has something to shoot.
  if (opponent.burning?.heat > 0.05) return false;
  if (STYLES[fighter.style]?.ranged?.coverDown && fighter.weapon?.held && !fighter.weapon.spent) return false;
  const lastOfSide = world.fighters.filter((other) => other.corner === opponent.corner && inFight(other)).length === 1;
  if (!lastOfSide || (opponent.state !== 'down' && opponent.state !== 'rising')) return false;
  const holding = world.fighters.filter((other) => other.pin?.target === opponent.id).length;
  if (holding >= AI.pin.pinners) return false;
  // Beside his chest, a forearm's length off the line of his body.
  const chest = vec.lerp(point(opponent.x, P.pelvis), point(opponent.x, P.neck), 0.6);
  const at = point(fighter.x, P.pelvis);
  const apart = Math.hypot(chest[0] - at[0], chest[2] - at[2]);
  fighter.strafe = 0;
  if (apart > AI.pin.reach) {
    fighter.move = Math.min(1, (apart - AI.pin.reach) * 2 + 0.3);
    return true;
  }
  fighter.move = 0;
  perform(world, fighter, 'pin');
  return true;
}

// ---- Fear, panic and adrenaline -------------------------------------------------

/** How much a body surges with adrenaline: young, big and male more; old less. */
export function adrenalineGain(fighter) {
  const inputs = fighter.body.inputs;
  const age = Math.max(0.45, Math.min(1.2, 1.15 - 0.013 * (inputs.age - 25)));
  const size = ((fighter.body.bodyMassKg ?? fighter.body.massKg) / 75) ** 0.25;
  return age * size * (inputs.sex === 'female' ? 0.8 : 1);
}

/** Adrenaline from what just happened to him: a man put down, or a hard blow survived. */
export function surge(fighter, event) {
  const spec = AI.adrenaline;
  let rise = 0;
  const putDown = event.kind === 'knockout' || ((event.kind === 'landed' || event.kind === 'blocked') && event.effects?.some((effect) => effect.startsWith('knockdown')));
  if (putDown && event.attacker === fighter.id) rise = spec.knockdown;
  if (event.defender === fighter.id && fighter.state === 'up') {
    const severity = event.kind === 'shot' || event.kind === 'arrow' ? (event.harm ?? 0) * 2 : event.kind === 'landed' && event.target === 'head' ? (event.harmDeltaV ?? event.headDeltaV ?? 0) / chinNow(fighter) : 0;
    if (severity > spec.hardFrom) rise = Math.max(rise, spec.hardHit * Math.min(2, severity - spec.hardFrom + 0.5));
  }
  if (event.kind === 'staggered' && event.fighter === fighter.id) rise = Math.max(rise, spec.hardHit);
  // A limb of his cut off or broken (maiming.js): the body's alarm at its worst.
  if ((event.kind === 'severed' || event.kind === 'broken') && event.fighter === fighter.id && event.joint !== 'neck') rise = Math.max(rise, MAIMING.adrenaline);
  if (rise > 0) fighter.adrenaline = Math.min(1, (fighter.adrenaline ?? 0) + rise * adrenalineGain(fighter));
}

/** How hurt he is, 0 (fresh) to 1 (about to drop): the worst of everything that puts a man down. */
export function hurtShare(fighter) {
  return Math.min(1, Math.max(bodyHarm(fighter), AI.panic.perKnockdown * fighter.knockdowns));
}

/** Where his hurt is going (hurtShare with the injury still to be felt: physics.js injure): the health bar's ghost. */
export function hurtDueShare(fighter) {
  return Math.min(1, Math.max(bodyHarm(fighter, true), AI.panic.perKnockdown * fighter.knockdowns));
}

/**
 * The couched charge: true while it has the fighter (running in, or the
 * blow under way). Once its blow is over the lance is kept (it breaks mostly
 * on plate it cannot go into: physics/wear.js driveShaft, the sidearm drawn then as for any
 * lost weapon) and fought with at the point, as the style says.
 */
function couchedCharge(world, fighter, opponent, style, distance) {
  const charge = style.couchedCharge;
  // (A spear couched only from the saddle, `saddleOnly`: on foot it is fought at the point as the style's attacks say.)
  if (charge.saddleOnly && !fighter.mount) return false;
  if (fighter.couched === 'done' || !fighter.weapon?.held || fighter.weapon.kind !== style.weapon) return false;
  const punch = fighter.punch;
  if (fighter.couched === 'striking') {
    if (punch?.type === charge.move) {
      fighter.move = 1;
      fighter.running = true;
      return true;
    }
    fighter.couched = 'done';
    return false;
  }
  if (punch || fighter.clinch || fighter.slot) return false;
  const reach = moveRange(MOVES[charge.move], fighter.body, fighter.weapon.spec) + opponent.body.lengths.headRadius;
  fighter.couched ??= { backUntil: world.time + charge.backFor };
  // Inside the point (he came on, `pointBand` m inside the lance's reach): back off for room, a while at most, then couch it anyway.
  if (distance < reach - charge.pointBand && world.time < fighter.couched.backUntil) {
    fighter.move = -1;
    fighter.strafe = 0;
    return true;
  }
  fighter.move = 1;
  fighter.running = true;
  fighter.strafe = 0;
  // Within `couchFrom` m beyond the reach the lance is couched on the line to his middle and carried in at the run;
  // the move drives it home when the point is near him (MOVES couched).
  if (distance <= reach + charge.couchFrom && throwPunch(world, fighter, charge.move, 'body')) fighter.couched = 'striking';
  return true;
}

/** How many of his arms are lost to him, broken or cut off (0, 1 or 2). */
const brokenArms = (fighter) => (armGone(fighter, 'l') ? 1 : 0) + (armGone(fighter, 'r') ? 1 : 0);

/**
 * A broken limb puts a man on his knees, panicked or not: a leg that will
 * barely bear him, or both arms gone (nothing left to fight with). Less likely
 * with adrenaline in him. One arm lost is the fear model's (maiming.js: the
 * shock of it), not this: he fights on with the other, or breaks.
 */
function crawlOnBrokenLimb(world, fighter, dt) {
  const crawl = AI.crawl;
  if (fighter.state !== 'up' || fighter.crawling || fighter.mount) return;
  const limbs = Math.min(1, Math.max(legShare(fighter), Math.max(0, brokenArms(fighter) - 1) * crawl.perArm * 2));
  if (limbs <= crawl.limbFrom) return;
  const rate = crawl.limbRate * ((limbs - crawl.limbFrom) / (1 - crawl.limbFrom)) * (1 - crawl.adrenaline * fighter.adrenaline);
  if (world.random() < rate * dt) startCrawl(world, fighter, 'goes down on his knees, the limb broken');
}

/**
 * How much fight there is in a man, as another sizes him up (AI.strength):
 * his weapon's harm and reach, his armour, a horse under him, his training,
 * his strength, and the state he is in now. 1 for a bare-handed, unarmoured,
 * fit, ordinary man on foot. Nothing to fear in a man out of the fight.
 */
export function strengthOf(fighter) {
  if (!inFight(fighter)) return 0;
  const spec = AI.strength;
  const { protection } = fighter.body.gear;
  const armour = ((protection.blunt ?? 0) + (protection.cut ?? 0) + (protection.pierce ?? 0)) / 3;
  const reach = Math.max(0, reachOf(fighter) - fighter.body.reach);
  let strength = lethality(fighter) ** spec.weapon * (1 + spec.reach * reach) * (1 + spec.armour * armour);
  strength *= (fighter.mount ? spec.mounted : 1) * Math.max(0.2, 1 + spec.skill * ((fighter.body.skill ?? 0.5) - 0.5));
  strength *= (fighter.body.muscleKg / spec.muscleKg) ** spec.size * (1 - spec.hurt * hurtShare(fighter));
  if (fighter.panicked) strength *= spec.broken;
  else if (fighter.state !== 'up' || fighter.crawling) strength *= spec.down;
  return strength;
}

/**
 * Still fighting: in the fight (inFight), on his feet (or getting up), not
 * broken and not crawling off. What a side has left to fight with, as the men
 * of both sides weigh it (numbersNerve) and as a battle is decided (battleend.js).
 */
export function stillFighting(fighter) {
  return inFight(fighter) && !fighter.panicked && !fighter.yielded && !fighter.crawling && (fighter.state === 'up' || fighter.state === 'rising');
}

/** A man's strength as of this think (kept by keepSides), or reckoned now. */
const strengthNow = (fighter) => fighter.aiStrength ?? strengthOf(fighter);

/**
 * Each side's state for the rout (world.sides): its men at the start, what
 * they were worth (each man's strength as he came to the field), the share
 * of that lost (out, crawling off, broken or fled), where the broken stand,
 * and the way to its rear (away from the other side, as they stood at the start).
 */
function keepSides(world) {
  const sides = (world.sides ??= {});
  for (const fighter of world.fighters) {
    fighter.aiStrength = strengthOf(fighter);
    // What he was worth to his side, fresh: who he was (his arms, his kit, his horse), not how he fares.
    if (fighter.aiWorth === undefined && fighter.aiStrength > 0) fighter.aiWorth = fighter.aiStrength;
  }
  for (const corner of ['red', 'blue']) {
    // (Each sum over his side's men in the order they stand in world.fighters, as a filter and a reduce made them.)
    let count = 0;
    let worthSum = 0;
    for (const fighter of world.fighters) {
      if (fighter.corner !== corner) continue;
      count += 1;
      worthSum += fighter.aiWorth ?? 1;
    }
    if (!count) continue;
    const side = (sides[corner] ??= { men: count, rear: null });
    side.worth = worthSum;
    // A man down (out, or crawling off) counts whole, each by what he was worth; one broken but still on the field, or fled,
    // not (AI.rout losses: his flight is seen by the men near him, contagion, not counted against the whole side).
    let lost = 0;
    let fighting = 0;
    let strength = 0;
    const broken = [];
    for (const fighter of world.fighters) {
      if (fighter.corner !== corner) continue;
      // (A man who has given himself up is lost to his side as surely as one down: AI.yield.)
      const inIt = inFight(fighter) && !fighter.yielded;
      if (!inIt && !fighter.fled) lost += fighter.aiWorth ?? 1;
      // Its men still fighting, and their strength (numbersNerve: how its men match theirs; battleend.js: a battle decided).
      if (stillFighting(fighter)) {
        fighting += 1;
        strength += fighter.aiStrength;
      }
      if (fighter.panicked && inIt) broken.push([fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]]);
      // Where his own fell (out, or crawling off), and when: seen by the men near him for a while (AI.morale).
      if (fighter.goneAt === undefined && !inIt && !fighter.fled) fighter.goneAt = world.time;
    }
    side.lost = lost / side.worth;
    // The worth it has had go down lately (AI.exchange): what went down since the last look, the rest forgotten by half every halfLife s.
    const since = Math.max(0, world.time - (side.downAt ?? world.time));
    side.recentDown = (side.recentDown ?? 0) * 0.5 ** (since / AI.exchange.halfLife) + Math.max(0, lost - (side.downWas ?? 0));
    side.downWas = lost;
    side.downAt = world.time;
    // How much of it went in the last few seconds (AI.morale shock): kept as a short history.
    // (Kept in the order of time: what has gone past shockFor is the oldest, at its front.)
    const history = (side.history ??= []);
    while (history.length && !(world.time - history[0][0] <= AI.morale.shockFor)) history.shift();
    history.push([world.time, side.lost]);
    side.shock = Math.max(0, side.lost - history[0][1]);
    side.fighting = fighting;
    side.strength = strength;
    side.broken = broken;
    // ...and what each fallen man was worth against the side's average.
    const average = side.worth / count;
    const fallen = [];
    for (const fighter of world.fighters) {
      if (fighter.corner !== corner || fighter.goneAt === undefined || !(world.time - fighter.goneAt < AI.morale.fallenFor)) continue;
      fallen.push([fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2], Math.max(AI.morale.worthLeast, Math.min(AI.morale.worthMost, (fighter.aiWorth ?? average) / average)), fighter.goneAt]);
    }
    side.fallen = fallen;
  }
  for (const [corner, other] of [['red', 'blue'], ['blue', 'red']]) {
    if (!sides[corner] || !sides[other] || sides[corner].rear) continue;
    const middle = (side) => {
      const men = world.fighters.filter((fighter) => fighter.corner === side);
      return [men.reduce((sum, fighter) => sum + fighter.x[P.pelvis * 3], 0) / men.length, men.reduce((sum, fighter) => sum + fighter.x[P.pelvis * 3 + 2], 0) / men.length];
    };
    const [mine, theirs] = [middle(corner), middle(other)];
    const length = Math.hypot(mine[0] - theirs[0], mine[1] - theirs[1]) || 1;
    sides[corner].rear = [(mine[0] - theirs[0]) / length, (mine[1] - theirs[1]) / length];
  }
}

/**
 * The runners of his own he sees, 0.. (AI.rout): each broken man within
 * `within` m, in full within `close` m and fading beyond; one well behind
 * him (by his side's front) hardly. `within` overrides how far he looks.
 */
export function runnersSeen(world, fighter, within = AI.rout.within) {
  const spec = AI.rout;
  const side = world.sides?.[fighter.corner];
  if (!side?.broken?.length) return 0;
  const at = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  const front = side.rear ? [-side.rear[0], -side.rear[1]] : null;
  let seen = 0;
  for (const other of side.broken) {
    const off = [other[0] - at[0], other[1] - at[1]];
    const apart = Math.hypot(off[0], off[1]);
    // (Himself, if he is one of them.)
    if (apart < 1e-6 || apart > within) continue;
    const near = apart <= spec.close ? 1 : 1 - (apart - spec.close) / (within - spec.close);
    const behind = front && off[0] * front[0] + off[1] * front[1] < -spec.behindFrom;
    seen += near * (behind ? spec.behind : 1);
  }
  return seen;
}

/** Fear from how his side goes: its men down, and his own broken near him. Only in a side big enough. */
export function routFear(world, fighter) {
  const spec = AI.rout;
  const side = world.sides?.[fighter.corner];
  if (!side || side.men < spec.minSide) return 0;
  const losses = spec.losses * Math.max(0, Math.min(1, (side.lost - spec.lossesFrom) / (spec.lossesFull - spec.lossesFrom)));
  const shock = AI.morale.shock * Math.min(1, (side.shock ?? 0) / AI.morale.shockFull);
  const beaten = sideBeaten(world, fighter.corner) ? spec.beaten : 0;
  return losses + shock + beaten + Math.min(spec.contagionMost, spec.contagion * runnersSeen(world, fighter));
}

/**
 * Whether `corner`'s side is beaten (AI.rout beaten): the battle's defeat called against it (battleend.js
 * world.verdictPending), or its verdict, with the other side the winner (a draw beats nobody).
 */
export function sideBeaten(world, corner) {
  const call = world.verdict ?? world.verdictPending;
  return Boolean(call?.winner) && call.winner !== corner && (corner === 'red' || corner === 'blue');
}

/** The share of the time `corner`'s men spare a man who has given up the fight (AI.quarter): its army's, else the default. */
export function quarterOf(world, corner) {
  return world.quarter?.[corner] ?? AI.quarter.spare;
}

/**
 * Whether `man` is spared by the other side (AI.quarter): decided once for him, the first time it is asked, by the
 * quarter of the army he gave himself up to (`captorCorner`).
 */
export function grantsQuarter(world, captorCorner, man) {
  man.spared ??= world.random() < quarterOf(world, captorCorner);
  return man.spared;
}

/** Past fighting, left alone by the enemy: crawling away, or yielded and spared (AI.yield, AI.quarter). */
export const pastFighting = (fighter) => crawlingAway(fighter) || Boolean(fighter.yielded && fighter.spared);

/**
 * Fear from the men round him (AI.morale): alone or among his own, before a
 * drilled body of theirs, the killing round him (his own going down against
 * theirs, the best of them the most); in a battle (a side of rout.minSide or
 * more). Not his side's whole state (routFear, exchangeFear) but what he sees
 * within a few strides.
 */
export function companyFear(world, fighter) {
  const spec = AI.morale;
  const side = world.sides?.[fighter.corner];
  if (!side || side.men < AI.rout.minSide) return 0;
  const at = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  let friends = 0;
  let formed = 0;
  // (Within a think, only the men in the grid's cells round him can be within `near`.)
  const around = menAround(world, nearGrid, at[0], at[1], spec.near, false);
  const count = around ? around.length : world.fighters.length;
  for (let k = 0; k < count; k += 1) {
    const other = world.fighters[around ? around[k] : k];
    if (other === fighter || other.state !== 'up' || other.crawling || other.fled || other.dormant || other.hidden) continue;
    if (Math.hypot(other.x[P.pelvis * 3] - at[0], other.x[P.pelvis * 3 + 2] - at[1]) > spec.near) continue;
    if (other.corner === fighter.corner) friends += other.panicked ? 0 : 1;
    // Men in their places in a drilled body before him: a wall of them that does not give way.
    else if (hostile(other, fighter) && !other.panicked && other.slot && world.formations?.[other.formation]) formed += 1;
  }
  let fear = friends ? -Math.min(spec.supportMost, spec.support * friends) : spec.alone;
  fear += Math.min(spec.formedMost, spec.formed * formed);
  // The exchange where he stands: his own down round him, lately, against theirs.
  const net = fallenSeen(world, side.fallen, at) - fallenSeen(world, world.sides[fighter.corner === 'red' ? 'blue' : 'red']?.fallen, at);
  return fear + (net > 0 ? Math.min(spec.fallenMost, spec.fallen * net) : -Math.min(spec.felledMost, spec.felled * -net));
}

/** How many men down (a side's `fallen`: [x, z, worth, when]) he sees round `at` (AI.morale): by worth, the nearer and the fresher the more. */
function fallenSeen(world, fallen, at) {
  const spec = AI.morale;
  let sum = 0;
  for (const [x, z, worth = 1, when] of fallen ?? []) {
    const apart = Math.hypot(x - at[0], z - at[1]);
    if (apart >= spec.fallenWithin) continue;
    const near = apart <= spec.fallenNear ? 1 : 1 - (apart - spec.fallenNear) / (spec.fallenWithin - spec.fallenNear);
    const fresh = when === undefined ? 1 : Math.max(0, 1 - (world.time - when) / spec.fallenFor);
    sum += worth * near * fresh;
  }
  return sum;
}

/**
 * Fear from how the fight is going (AI.exchange): his side's men gone down lately against theirs, each by his worth, as the
 * log of the one over the other; past `parity`, fear to `fear` (losing) or steadiness to −`steady` (winning). In a battle only
 * (a side of rout.minSide or more): a duel or a brawl is the men before him (standingFear).
 */
export function exchangeFear(world, fighter) {
  const spec = AI.exchange;
  const side = world.sides?.[fighter.corner];
  const other = world.sides?.[fighter.corner === 'red' ? 'blue' : 'red'];
  if (!side || !other || side.men < AI.rout.minSide) return 0;
  const prior = (spec.prior * (side.worth / side.men + other.worth / other.men)) / 2;
  const gap = Math.log(((side.recentDown ?? 0) + prior) / ((other.recentDown ?? 0) + prior));
  const past = (value) => Math.max(0, Math.min(1, (value - spec.parity) / spec.span));
  return spec.fear * past(gap) - spec.steady * past(-gap);
}

/**
 * Perceived relative strength (AI.standing), −steady..fear: the knot of
 * enemies round the nearest of them against himself and his own round him,
 * each man by strengthOf; felt the more the nearer they are. Near even,
 * nothing; much stronger than us, fear; much weaker, steadiness. The same in
 * a duel, one against many and a battle.
 */
export function standingFear(world, fighter) {
  const spec = AI.standing;
  // Within a think: the same weighing, among the men the grids hold near him, the nearest enemy over the works read off
  // their side's walk field (standingFearNear).
  if (fieldSeen === world) return fieldMap && fighter.unperceived && fieldMap.sides[fighter.corner] ? standingFearMapped(world, fighter, fieldMap) : standingFearNear(world, fighter);
  const where = (other) => [other.x[P.pelvis * 3], other.x[P.pelvis * 3 + 2]];
  const at = where(fighter);
  const enemies = world.fighters.filter((other) => hostile(other, fighter) && !other.dormant && !other.hidden && inFight(other));
  let nearest = null;
  let nearestApart = Infinity;
  // (Behind a palisade or a ditch, an enemy is as far as he would have to walk to get at him: physics/fieldworks.js walkingDistance.)
  const works = Boolean(world.arena.works);
  for (const enemy of enemies) {
    const straight = Math.hypot(where(enemy)[0] - at[0], where(enemy)[1] - at[1]);
    // (The walk is never shorter than the straight line, so a man as far as the nearest yet, or past sight, cannot be the
    // nearest that counts: his walk over the works, sampled along every ditch it crosses, is not worked out. The same man is
    // found: only the walks that could not have won are skipped, in the same order.)
    if (works && (straight >= nearestApart || straight >= spec.sight)) continue;
    const apart = works ? walkingDistance(world, where(enemy), at) : straight;
    if (apart < nearestApart) [nearest, nearestApart] = [enemy, apart];
  }
  if (!nearest || nearestApart >= spec.sight) return 0;
  const middle = where(nearest);
  const weight = (other, from) => {
    const apart = Math.hypot(where(other)[0] - from[0], where(other)[1] - from[1]);
    return Math.max(0, Math.min(1, 1 - (apart - spec.group) / spec.groupFade));
  };
  const ours = new Knot();
  ours.add(1, strengthNow(fighter));
  for (const other of world.fighters) if (other !== fighter && other.corner === fighter.corner && !other.dormant) ours.add(weight(other, at), strengthNow(other));
  const theirs = new Knot();
  for (const enemy of enemies) theirs.add(weight(enemy, middle), strengthNow(enemy));
  // (As much of theirs as can get at him where he stands, on the works: physics/cover.js exposureOf.)
  return standingWeighed(ours.weighed(), theirs.weighed() * exposureOf(world, fighter, strengthNow), nearestApart);
}

/** A knot's strength as standingFear weighs it (AI.standing): its men's, by how fully each counts; past `most` heads, `most` of its average man. */
class Knot {
  constructor() {
    this.strength = 0;
    this.heads = 0;
  }

  add(share, strength) {
    if (!(share > 0) || !(strength > 0)) return;
    this.strength += share * strength;
    this.heads += share;
  }

  weighed() {
    return capKnot(this.strength, this.heads);
  }
}

/** A knot of `strength` over `heads` men, as many of them as can get at a man at once (AI.standing `most`). */
const capKnot = (strength, heads) => (heads > AI.standing.most ? (strength * AI.standing.most) / heads : strength);

/** standingFear from the two knots' strengths and how far the nearest of theirs is (AI.standing). */
function standingWeighed(ours, theirs, apart) {
  const spec = AI.standing;
  if (!theirs || !ours) return 0;
  const gap = Math.log(theirs / ours);
  const past = (value) => Math.max(0, Math.min(1, (value - spec.parity) / spec.span));
  const coming = Math.min(1, 1 - (apart - spec.near) / (spec.sight - spec.near));
  return coming * (spec.fear * past(gap) - spec.steady * past(-gap));
}

/**
 * standingFear within a think: the nearest enemy looked for among the men within his sight's cells, each knot's strength
 * among the men within its reach's cells. Every man left out is one standingFear would find no nearer than `sight` or weigh
 * at nothing (beyond group + groupFade m), and the rest are taken in the same order: on open ground, the same sums. Over
 * works, the nearest is the one with the shortest walk to him, read off the enemy side's walk field (physics/walkfield.js:
 * to within a cell of fieldworks.js walkingDistance), not every enemy's walk worked out in turn.
 */
function standingFearNear(world, fighter) {
  const spec = AI.standing;
  const fighters = world.fighters;
  const x = fighter.x[P.pelvis * 3];
  const z = fighter.x[P.pelvis * 3 + 2];
  // The nearest enemy: of those as near, the first in world.fighters (as standingFear's scan in order finds him).
  let nearest = null;
  let nearestIndex = -1;
  let nearestApart = Infinity;
  const works = Boolean(world.arena.works);
  let walked = false;
  if (works) {
    for (const corner of fieldCorners) {
      if (corner === fighter.corner || corner === 'grey') continue;
      const walk = nearestWalk(world, corner, x, z);
      if (!walk) continue;
      walked = true;
      if (walk.walk < nearestApart && knotEnemy(fighters[walk.who], fighter)) [nearest, nearestApart] = [fighters[walk.who], walk.walk];
    }
  }
  const seen = walked ? [] : menAround(world, sightGrid, x, z, spec.sight, false);
  for (let k = 0; k < seen.length; k += 1) {
    const enemy = fighters[seen[k]];
    if (!knotEnemy(enemy, fighter)) continue;
    const apart = Math.hypot(enemy.x[P.pelvis * 3] - x, enemy.x[P.pelvis * 3 + 2] - z);
    if (apart < nearestApart || (apart === nearestApart && seen[k] < nearestIndex)) {
      nearest = enemy;
      nearestIndex = seen[k];
      nearestApart = apart;
    }
  }
  if (!nearest || nearestApart >= spec.sight) return 0;
  const middleX = nearest.x[P.pelvis * 3];
  const middleZ = nearest.x[P.pelvis * 3 + 2];
  const reach = spec.group + spec.groupFade;
  const ours = new Knot();
  ours.add(1, strengthNow(fighter));
  const mine = menAround(world, nearGrid, x, z, reach);
  for (let k = 0; k < mine.length; k += 1) {
    const other = fighters[mine[k]];
    if (other !== fighter && other.corner === fighter.corner && !other.dormant) ours.add(knotWeight(other, x, z), strengthNow(other));
  }
  const theirs = new Knot();
  const knot = menAround(world, nearGrid, middleX, middleZ, reach);
  for (let k = 0; k < knot.length; k += 1) {
    const enemy = fighters[knot[k]];
    if (knotEnemy(enemy, fighter)) theirs.add(knotWeight(enemy, middleX, middleZ), strengthNow(enemy));
  }
  // (As much of theirs as can get at him where he stands, on the works: physics/cover.js exposureOf.)
  return standingWeighed(ours.weighed(), theirs.weighed() * (works ? exposureOf(world, fighter, strengthNow) : 1), nearestApart);
}

/**
 * standingFear for a man the player does not perceive, with the table on: the nearest enemy in the fight and the two knots' strengths
 * read off the sides' map (fearmap.js) as it was made, at most FEAR_MAP `every` s ago; the same weighing.
 */
function standingFearMapped(world, fighter, map) {
  const spec = AI.standing;
  const x = fighter.x[P.pelvis * 3];
  const z = fighter.x[P.pelvis * 3 + 2];
  const enemy = map.corners.find((corner) => corner !== fighter.corner);
  const found = nearestOnMap(world, map, enemy, x, z, (other) => knotEnemy(other, fighter));
  if (!found || found.apart >= spec.sight) return 0;
  const nearest = world.fighters[found.who];
  const [nx, nz] = [nearest.x[P.pelvis * 3], nearest.x[P.pelvis * 3 + 2]];
  const ours = capKnot(readMap(map, map.sides[fighter.corner].own, x, z), readMap(map, map.sides[fighter.corner].ownHeads, x, z));
  const theirs = capKnot(readMap(map, map.sides[enemy].knot, nx, nz), readMap(map, map.sides[enemy].knotHeads, nx, nz));
  if (!(theirs > 0) || !(ours > 0)) return 0;
  return standingWeighed(ours, theirs, found.apart);
}

/** An enemy standingFear weighs: hostile, awake, seen and in the fight. */
function knotEnemy(other, fighter) {
  return hostile(other, fighter) && !other.dormant && !other.hidden && inFight(other);
}

/** How fully a man counts in a knot round (x, z) (AI.standing): in full within `group` m, fading out over `groupFade` more. */
function knotWeight(other, x, z) {
  const spec = AI.standing;
  const apart = Math.hypot(other.x[P.pelvis * 3] - x, other.x[P.pelvis * 3 + 2] - z);
  return Math.max(0, Math.min(1, 1 - (apart - spec.group) / spec.groupFade));
}

/** How many times the shock of a thing (`what`: 'gun', 'horse') is to him: AI.shock `strange` if his people had never met it (FACTIONS `strangers`), else 1. */
export function strangeness(fighter, what) {
  return FACTIONS[factionOf(fighter.body.inputs)]?.strangers?.includes(what) ? AI.shock.strange : 1;
}

/**
 * The ambush (world.ambush, a side's men `hidden`: physics.js createWorld) is
 * sprung at its signal, or the moment one of them strikes (the player may go
 * early), or one of the other side comes on one of them (AI.ambush `spotted`):
 * from then they are seen, and fight.
 */
function springAmbush(world) {
  const ambush = world.ambush;
  if (!ambush || ambush.sprung) return;
  const hidden = world.fighters.filter((fighter) => fighter.hidden);
  let sprung = world.time >= ambush.signal || !hidden.length;
  for (let index = Math.min(ambush.cursor, world.events.length); index < world.events.length && !sprung; index += 1) {
    const event = world.events[index];
    if (event.attacker !== undefined && world.fighters[event.attacker]?.hidden) sprung = true;
  }
  ambush.cursor = world.events.length;
  for (const fighter of hidden) {
    if (sprung) break;
    const at = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
    sprung = world.fighters.some((other) => hostile(other, fighter) && inFight(other) && Math.hypot(other.x[P.pelvis * 3] - at[0], other.x[P.pelvis * 3 + 2] - at[1]) < AI.ambush.spotted);
  }
  if (!sprung) return;
  ambush.sprung = true;
  ambush.at = world.time;
  for (const fighter of hidden) fighter.hidden = false;
  world.events.push({ time: world.time, kind: 'ambush', corner: ambush.corner, effects: ['the signal: the ambush is sprung'] });
}

/**
 * The men who set their points for horse (AI.brace; physics/setpoint.js): for each horse of the other side coming on at a pace,
 * the front of the men before it whose weapons set (the nearest along its line and those within `depth` behind them) set theirs
 * and face it; a man no horse has come at for `hold` s stands up out of it. The man played sets his own (control.js).
 */
function keepBraces(world, playerIds) {
  const spec = AI.brace;
  if (!world.horses?.length) return;
  if (world.time - (world.braceLooked ?? -Infinity) < spec.every && world.time >= (world.braceLooked ?? -Infinity)) return;
  world.braceLooked = world.time;
  const charged = new Set();
  for (const horse of world.horses) {
    if (horse.state !== 'up' || horse.rider === null || horse.rider === undefined || horse.speed < spec.speed) continue;
    const rider = world.fighters[horse.rider];
    if (!rider || rider.mount !== horse) continue;
    const ahead = [Math.cos(horse.yaw), -Math.sin(horse.yaw)];
    const reach = Math.min(spec.within, horse.speed * spec.seconds);
    const centre = [horse.at[0] + ahead[0] * reach / 2, horse.at[1] + ahead[1] * reach / 2];
    const near = menAround(world, nearGrid, centre[0], centre[1], reach / 2 + spec.width, false);
    const before = [];
    for (const index of near ?? world.fighters.keys()) {
      const man = world.fighters[index];
      if (!man || man.mount || man.state !== 'up' || man.panicked || man.fled || playerIds.has(man.id) || !foeOf(man, rider) || !canSetForHorse(man)) continue;
      const dx = man.root[0] - horse.at[0];
      const dz = man.root[1] - horse.at[1];
      const along = dx * ahead[0] + dz * ahead[1];
      if (along <= 0 || along > reach || Math.abs(dx * -ahead[1] + dz * ahead[0]) > spec.width) continue;
      before.push([man, along]);
    }
    if (!before.length) continue;
    const nearest = Math.min(...before.map(([, along]) => along));
    for (const [man, along] of before) {
      if (along > nearest + spec.depth) continue;
      man.braceThreat = world.time + spec.hold;
      if (horse.speed >= spec.charge) charged.add(man);
      man.faceAt = { at: [horse.at[0], 0, horse.at[1]], until: world.time + spec.every * 1.5 };
      // (His point laid on its breast: physics/setpoint.js braceLines.)
      man.braceAim = [horse.at[0] + ahead[0] * horse.withers * 0.6, 0, horse.at[1] + ahead[1] * horse.withers * 0.6];
    }
  }
  for (const man of world.fighters) {
    if (man.braceThreat === undefined || playerIds.has(man.id)) continue;
    man.braceCharged = charged.has(man) || undefined;
    if (world.time < man.braceThreat) {
      if (!braceWanted(man)) askBrace(man, true);
    } else {
      askBrace(man, false);
      man.braceThreat = undefined;
      man.braceAim = undefined;
    }
  }
}

/**
 * Each man's startle from the guns (AI.shock): every gun fired since the last
 * look ('shot' events, one to a man's firing however many balls or pellets)
 * startles the other side's men near its muzzle, the more the nearer, `strange` times a
 * man whose people had never heard one; the startle dies away.
 */
function keepShock(world, dt) {
  const spec = AI.shock;
  const events = world.events;
  if ((world.shockCursor ?? 0) > events.length) world.shockCursor = events.length;
  const blasts = [];
  const fired = new Set();
  const fallen = [];
  const hit = new Set();
  for (let index = world.shockCursor ?? 0; index < events.length; index += 1) {
    const event = events[index];
    // A man of a side cut down: a limb or the head off, or killed outright (AI.recoil).
    const share = event.kind === 'severed' ? AI.recoil.severed : event.kind === 'killed' ? AI.recoil.killed : 0;
    if (share > 0 && world.fighters[event.fighter]) fallen.push([world.fighters[event.fighter], share, world.fighters[event.attacker]]);
    // A man hit by a missile (an arrow, a ball, a gun's shot), each man once a look: his comrades round him shaken (VOLLEY_SHOCK).
    if ((event.kind === 'shot' || event.kind === 'arrow') && event.defender !== undefined && world.fighters[event.defender]) hit.add(event.defender);
    if (event.kind !== 'shot' || !event.from || fired.has(`${event.attacker}:${event.time}`)) continue;
    fired.add(`${event.attacker}:${event.time}`);
    blasts.push([event.from[0], event.from[2], world.fighters[event.attacker]]);
  }
  world.shockCursor = events.length;
  for (const [victim, share, killer] of fallen) recoilFrom(world, victim, share, killer);
  if (VOLLEY_SHOCK.on) for (const id of hit) shakeComrades(world, world.fighters[id]);
  const fade = 0.5 ** (dt / spec.halfLife);
  for (const fighter of world.fighters) {
    if (fighter.startle) fighter.startle *= fade;
    if (!blasts.length || fighter.state === 'out') continue;
    const at = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
    for (const [x, z, shooter] of blasts) {
      // His own side's guns are no shock to him: he knew they would fire, and they fire at the others.
      if (shooter && !hostile(shooter, fighter)) continue;
      const heard = Math.max(0, Math.min(1, 1 - (Math.hypot(x - at[0], z - at[1]) - spec.blastNear) / (spec.blastFar - spec.blastNear)));
      if (heard > 0) fighter.startle = (fighter.startle ?? 0) + spec.blast * heard * strangeness(fighter, 'gun');
    }
  }
}

/**
 * A man hit by a missile: each comrade of his on his feet near him shaken (VOLLEY_SHOCK `hit`, in full within `near` m and
 * fading to nothing at `within`). Only the men round him are looked at (crowdgrid.js), once for each man hit.
 */
function shakeComrades(world, victim) {
  const spec = VOLLEY_SHOCK;
  const x = victim.x[P.pelvis * 3];
  const z = victim.x[P.pelvis * 3 + 2];
  const shake = (other) => {
    if (other === victim || other.corner !== victim.corner || other.state !== 'up' || other.fled || other.dormant) return;
    const apart = Math.hypot(other.x[P.pelvis * 3] - x, other.x[P.pelvis * 3 + 2] - z);
    if (apart >= spec.within) return;
    addVolleyShock(world, other, spec.hit * (apart <= spec.near ? 1 : 1 - (apart - spec.near) / (spec.within - spec.near)));
  };
  if (!crowdEach(world, x, z, spec.within, shake)) world.fighters.forEach(shake);
}

/**
 * Fear from his nerve shaken by fire (VOLLEY_SHOCK `fear`): what he feels of it, the less the more skilled he is (his
 * courage, discipline and blood the fear model counts itself, fearTarget).
 */
export function volleyFear(world, fighter) {
  if (!(fighter.volleyShock > 0)) return 0;
  return VOLLEY_SHOCK.fear * volleyShockFelt(world, fighter) * (1 - NEAR_MISS.steady.skill * (fighter.body.skill ?? 0.5));
}

/** Whether a horse is too far gone to stay on (AI.dismount): badly hurt, or bleeding fast and half way, or lame. A machine never. */
function horseFailing(horse) {
  if (horse.spec?.machine) return false;
  const health = horseHealth(horse);
  return Boolean(health && !health.down && (health.harm >= AI.dismount.at || (health.bleeding && health.harm >= AI.dismount.bleeding) || health.lame));
}

/**
 * The men of his side near a man cut down (`share`: how terrible a sight, AI.recoil) flinch from it: back, guard up, a
 * moment. Rarely, an elite or a frenzied man with his blood up goes for the killer instead (AI.rage).
 */
function recoilFrom(world, victim, share, killer = null) {
  const spec = AI.recoil;
  const at = [victim.x[P.pelvis * 3], victim.x[P.pelvis * 3 + 2]];
  const avenged = killer && hostile(killer, victim) && killer.state === 'up' && inFight(killer) ? killer : null;
  for (const fighter of world.fighters) {
    if (fighter === victim || fighter.corner !== victim.corner || fighter.player || !inFight(fighter) || knowsNoFear(world, fighter)) continue;
    const apart = Math.hypot(fighter.x[P.pelvis * 3] - at[0], fighter.x[P.pelvis * 3 + 2] - at[1]);
    if (apart > spec.within) continue;
    const seen = apart <= spec.near ? 1 : 1 - (apart - spec.near) / (spec.within - spec.near);
    if (avenged && fighter.state === 'up' && !fighter.panicked && !fighter.crawling && mayRage(fighter) && world.random() < AI.rage.chance * seen) {
      enrage(world, fighter, avenged);
      continue;
    }
    const steady = (1 - fighter.body.gear.courage) * (1 - disciplineOf(world, fighter)) * (1 - (fighter.body.skill ?? 0.5));
    const seconds = spec.seconds * share * seen * steady;
    if (seconds < spec.least) continue;
    fighter.recoilUntil = Math.max(fighter.recoilUntil ?? 0, world.time + seconds);
  }
}

/** Whether a man may go into a rage (AI.rage): an elite or a frenzied man, his blood up. */
export function mayRage(fighter) {
  const spec = AI.rage;
  return ((fighter.body.skill ?? 0.5) >= spec.skillFrom || Boolean(fighter.body.gear.frenzy)) && (fighter.adrenaline ?? 0) >= spec.adrenalineFrom;
}

/** He goes for the man who cut his comrade down: past fear, no flinch, for AI.rage `seconds`. */
function enrage(world, fighter, killer) {
  fighter.rage = { until: world.time + AI.rage.seconds, target: killer.id };
  fighter.recoilUntil = Math.min(fighter.recoilUntil ?? 0, world.time);
  fighter.hesitant = null;
  fighter.fear = 0;
  fighter.focus = killer.id;
  world.events.push({ time: world.time, kind: 'rage', fighter: fighter.id, target: killer.id, effects: ['goes for the man who cut his comrade down'] });
}

/** The man he is in a rage at (AI.rage), while the rage lasts and that man is on his feet; else null. */
export function rageTarget(world, fighter) {
  const rage = fighter.rage;
  if (!rage || world.time >= rage.until) return null;
  const target = world.fighters[rage.target];
  return target && target.state === 'up' && inFight(target) && !fighter.panicked ? target : null;
}

/**
 * Fear from shock (AI.shock): the startle of guns gone off near him (keepShock),
 * and a horse of theirs coming at him at speed, the nearest such; each the
 * more if his people had never met it (strangeness). In a battle or a duel alike.
 */
export function shockFear(world, fighter) {
  const spec = AI.shock;
  // Fire (physics/flame.js `flameFright`): on him, on a man near him, the stream going past.
  const guns = Math.min(spec.blastMost * strangeness(fighter, 'gun'), fighter.startle ?? 0) + (fighter.flameFright ?? 0);
  if (fighter.mount) return guns;
  const at = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  let horse = 0;
  // (In a think, only the riders near enough: a rider's hips sit over his horse, `seatSlack` m from its middle at most.)
  // (The most of them: the men may come in any order, crowdgrid.js crowdEach.)
  const charging = (other) => {
    const mount = other.mount;
    if (!mount || !hostile(other, fighter) || other.hidden || other.dormant || !inFight(other) || mount.speed < spec.horseSpeed) return;
    const off = [at[0] - mount.at[0], at[1] - mount.at[1]];
    const apart = Math.hypot(off[0], off[1]);
    if (apart >= spec.horseFar) return;
    // Its heading on the floor (yaw 0 runs along +x), against the line to him.
    const heading = [Math.cos(mount.yaw), -Math.sin(mount.yaw)];
    if ((off[0] * heading[0] + off[1] * heading[1]) / Math.max(apart, 1e-6) < spec.horseCone) return;
    horse = Math.max(horse, Math.min(1, 1 - (apart - spec.horseNear) / (spec.horseFar - spec.horseNear)));
  };
  if (!crowdEach(world, at[0], at[1], spec.horseFar + AI.seatSlack, charging)) world.fighters.forEach(charging);
  return guns + spec.horse * horse * (horse > 0 ? strangeness(fighter, 'horse') : 1);
}

/** His side's discipline, 0..1 (world.discipline, set by the level's order for each side). */
const disciplineOf = (world, fighter) => world.discipline?.[fighter.corner] ?? 0;

/** A battle on a closed field (not level mode's open stages): where the broken run, crawl, come back or leave (AI.rout). */
const battleField = (world, fighter) => !world.arena.open && (world.sides?.[fighter.corner]?.men ?? 0) >= AI.rout.minSide;

/** At the field's edge (within rout `edge` m of it). */
function atFieldEdge(world, fighter) {
  const { halfX, halfZ } = world.arena;
  const edge = AI.rout.edge;
  return Math.abs(fighter.x[P.pelvis * 3]) > halfX - edge || Math.abs(fighter.x[P.pelvis * 3 + 2]) > halfZ - edge;
}

/** How far the nearest enemy still up is (m; Infinity if none). */
function nearestFoeAt(world, fighter) {
  let nearest = Infinity;
  for (const other of world.fighters) {
    if (!foeOf(fighter, other) || other.state !== 'up') continue;
    nearest = Math.min(nearest, Math.hypot(other.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], other.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]));
  }
  return nearest;
}

/** Off the field: out of the battle for good, and not drawn or moved (dormant, as a stage's sleeping men are). */
function leaveField(world, fighter, how) {
  fighter.fled = true;
  fighter.dormant = true;
  fighter.goTo = null;
  fighter.move = 0;
  fighter.running = false;
  world.events.push({ time: world.time, kind: 'fled', fighter: fighter.id, effects: [how] });
}

/**
 * The chance a runner who has got clear comes back (AI.rout rally): less the
 * more he is hurt, `again` as much each time he has come back, none past `most`.
 */
export function rallyChance(fighter) {
  const spec = AI.rout.rally;
  const times = fighter.rallies ?? 0;
  if (times >= spec.most) return 0;
  return Math.max(0, spec.chance * (1 - spec.hurt * hurtShare(fighter)) * spec.again ** times);
}

/** rallyChance, a side beaten coming back the less (AI.rout beaten). */
function rallyChanceNow(world, fighter) {
  return rallyChance(fighter) * (sideBeaten(world, fighter.corner) ? AI.rout.rally.beaten : 1);
}

/** He finds his nerve and goes back in, hesitant for a while (AI.rout rally). */
function comeBack(world, fighter) {
  const spec = AI.rout.rally;
  fighter.panicked = false;
  fighter.rallies = (fighter.rallies ?? 0) + 1;
  fighter.fear = Math.min(fighter.fear ?? 0, spec.nerve);
  fighter.calmFor = 0;
  fighter.steadyUntil = world.time + spec.steadyFor;
  fighter.shakyUntil = world.time + spec.shaky;
  fighter.goTo = null;
  world.events.push({ time: world.time, kind: 'rally', fighter: fighter.id, effects: ['comes back to the fight'] });
}

/**
 * The chance a man breaking goes down to crawl rather than run (AI.rout
 * crawl): the hurt, the spent and the most afraid go down. Decided once, as he breaks.
 */
export function crawlShare(fighter, breakAt = AI.panic.breakAt) {
  const spec = AI.rout.crawl;
  const hurt = Math.max(hurtShare(fighter), legShare(fighter));
  const tired = 1 - Math.max(0, Math.min(1, fighter.stamina ?? 1));
  const afraid = Math.max(0, Math.min(1, ((fighter.fear ?? 0) - breakAt) / Math.max(1e-6, 1 - breakAt)));
  return Math.min(spec.most, spec.share + spec.hurt * hurt + spec.tired * tired + spec.afraid * afraid);
}

/**
 * A broken man of a big side runs for its rear, at a broken man's pace (AI.rout
 * `pace`). Once at the edge with no enemy near, he comes back (rallyChance) or
 * leaves the field: never stands there. True while this has him.
 */
function rout(world, fighter, opponent, dt) {
  const spec = AI.rout;
  const side = world.sides?.[fighter.corner];
  // An open arena (level mode: the box is only a far limit, not an edge to flee over) is never fled over: a stage's garrison runs for its section's rear instead (levelmode/awareness.js).
  if (world.arena.open) return world.stage?.rout?.(world, fighter, opponent) ?? false;
  if (!side?.rear || side.men < spec.minSide) return false;
  if (givesUp(world, fighter, dt)) return true;
  const at = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  const { halfX, halfZ } = world.arena;
  const nearest = opponent ? Math.hypot(opponent.x[P.pelvis * 3] - at[0], opponent.x[P.pelvis * 3 + 2] - at[1]) : Infinity;
  if (atFieldEdge(world, fighter) && nearest > spec.clearOf) {
    // Clear of them, the edge of the field before him: back in, or away for good.
    if (world.random() < rallyChanceNow(world, fighter)) {
      comeBack(world, fighter);
      return false;
    }
    leaveField(world, fighter, 'flees the field');
    return true;
  }
  // Pressed close, he first gets clear of the man on him.
  if (nearest < AI.passive.safeDistance) return false;
  const margin = spec.edge * 0.5;
  fighter.goTo = [Math.max(-(halfX - margin), Math.min(halfX - margin, at[0] + side.rear[0] * 30)), 0, Math.max(-(halfZ - margin), Math.min(halfZ - margin, at[1] + side.rear[1] * 30))];
  fighter.move = spec.pace;
  fighter.running = fighter.stamina > AI.passive.runWhile;
  return true;
}

/**
 * How trapped a broken man running is, 0..1 (AI.yield), and the enemy nearest him: nothing with no enemy within `cornered`
 * m; else the most of being caught (`least`), his wind gone, his hurt, the edge at his back, a rider on him, a crowd round him.
 */
export function trappedShare(world, fighter) {
  const spec = AI.yield;
  const at = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  let nearest = null;
  let apart = Infinity;
  let round = 0;
  let rider = false;
  for (const other of world.fighters) {
    if (!foeOf(fighter, other) || other.state !== 'up' || other.panicked || other.yielded || crawlingAway(other) || other.dormant || other.hidden) continue;
    const distance = Math.hypot(other.x[P.pelvis * 3] - at[0], other.x[P.pelvis * 3 + 2] - at[1]);
    if (distance > spec.cornered) continue;
    round += 1;
    if (other.mount) rider = true;
    if (distance < apart) {
      apart = distance;
      nearest = other;
    }
  }
  if (!nearest) return { share: 0, captor: null };
  const tired = Math.max(0, Math.min(1, 1 - (fighter.stamina ?? 1) / spec.spent));
  const hurt = Math.min(1, spec.hurt * Math.max(hurtShare(fighter), legShare(fighter)));
  const noWayOut = atFieldEdge(world, fighter) || rider || round >= spec.crowd ? 1 : 0;
  return { share: Math.max(spec.least, tired, hurt, noWayOut), captor: nearest };
}

/** A broken man running, caught: whether he gives himself up this step (AI.yield), and if so, does. */
function givesUp(world, fighter, dt) {
  if (fighter.mount || fighter.crawling || fighter.state !== 'up' || !dt) return false;
  const { share, captor } = trappedShare(world, fighter);
  if (!captor || world.random() >= AI.yield.rate * share * dt) return false;
  yieldTo(world, fighter, captor);
  return true;
}

/**
 * He gives himself up to `captor` (AI.yield): whatever is in his hands thrown down, his guard dropped, standing still; spared
 * or not by the captor's army's quarter (grantsQuarter), decided now.
 */
export function yieldTo(world, fighter, captor) {
  const spared = grantsQuarter(world, captor.corner, fighter);
  fighter.yielded = { time: world.time, to: captor.id };
  fighter.punch = null;
  fighter.clinch = null;
  if (fighter.weapon?.held) dropWeapon(world, fighter, 'dropped');
  if (fighter.shield) dropShield(world, fighter, 'dropped');
  giveUpGuard(fighter);
  standStill(fighter);
  world.events.push({ time: world.time, kind: 'yield', fighter: fighter.id, attacker: captor.id, effects: [spared ? 'yields, and is taken' : 'yields, and is given no quarter'] });
}

/** Standing where he is, going nowhere (a man yielded). */
function standStill(fighter) {
  fighter.goTo = null;
  fighter.move = 0;
  fighter.strafe = 0;
  fighter.running = false;
}

/** How deadly what he holds is (WEAPONS threat; bare hands 1). */
const lethality = (fighter) => (fighter?.weapon?.held ? fighter.weapon.spec.threat ?? 1 : 1);

/** How much deadlier his weapon is than mine, 0..1 (one `lethalSpan` deadlier: 1), as near as he is. */
export function weaponDread(fighter, opponent) {
  const spec = AI.panic;
  const deadlier = Math.max(0, Math.min(1, (lethality(opponent) - Math.max(1, spec.ownWeapon * lethality(fighter))) / spec.lethalSpan));
  if (!deadlier) return 0;
  const apart = Math.hypot(opponent.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], opponent.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]);
  const near = Math.max(0, Math.min(1, 1 - (apart - reachOf(opponent) - spec.dreadNear) / spec.dreadFade));
  const shoots = opponent.weapon?.held && (opponent.weapon.spec.ranged || opponent.weapon.spec.shot);
  const felt = Math.min(1, (fighter.aiFelt?.count ?? 0) / spec.proven);
  return deadlier * Math.max(near, shoots ? spec.dreadAtRange : 0) * (spec.unproven + (1 - spec.unproven) * felt);
}

/** A ring bout: the ropes, and nobody armed. */
const ringBout = (world, fighter, opponent) => Boolean(world.arena.ring) && !fighter.weapon?.held && !opponent?.weapon?.held;

/**
 * What he fears now, 0..1: being outmatched (`nerve` −1..1: size, strength,
 * skill; `dread`: the weapon), being hurt and broken, his side's state, the
 * strength of the men before him against his own round him (standingFear); all
 * multiplied by how outmatched he is, damped by armour, by adrenaline (most
 * in an even fight) and by the ring.
 */
export function fearTarget(world, fighter, nerve, opponent) {
  const spec = AI.panic;
  const outmatched = Math.max(0, -nerve);
  const dread = opponent ? weaponDread(fighter, opponent) : 0;
  const shaken = world.leaders?.[fighter.corner]?.shaken ? spec.standardDown : 0;
  const legs = (legGone(fighter, 'l') ? 1 : 0) + (legGone(fighter, 'r') ? 1 : 0);
  // A limb broken or cut off: fear while it lasts, and the shock of losing it (maiming.js), fading.
  const broken = brokenArms(fighter) * spec.brokenArm + legs * spec.brokenLeg + maimFear(fighter, world.time);
  // (The field round him read afresh, or, by a man the player does not see deciding, as he last looked round: AI.perceive.)
  const field = fieldFelt(world, fighter);
  let felt = spec.outmatched * outmatched + spec.armed * dread + spec.hurt * hurtShare(fighter) + shaken + broken;
  for (let k = 0; k < field.length; k += 1) felt += field[k];
  // How outmatched he is multiplies the rest, a little less before a blow has landed.
  const blows = Math.min(1, (fighter.aiFelt?.count ?? 0) / spec.proven);
  const mismatch = Math.min(1, outmatched + dread) * (spec.unprovenMismatch + (1 - spec.unprovenMismatch) * blows);
  const rush = AI.adrenaline.nerve + (AI.adrenaline.nerveOutmatched - AI.adrenaline.nerve) * mismatch;
  const ring = opponent && ringBout(world, fighter, opponent) ? spec.ring : 1;
  // In his place in a drilled formation (a slot: his kit's drill, or his side's by its level), the ranks hold him.
  const ranks = fighter.slot && world.formations?.[fighter.formation] ? spec.drilled : 1;
  const discipline = 1 - AI.morale.discipline * disciplineOf(world, fighter);
  return Math.max(0, Math.min(1, spec.felt * felt * (1 + spec.mismatch * mismatch) * (1 - fighter.body.gear.courage) * (1 - rush * (fighter.adrenaline ?? 0)) * ring * ranks * discipline));
}

/**
 * The fear he reads off the field round him (fearTarget's terms: his side's state, the men round him, the strength before
 * him, the general, a charge's shock), kept in `fighter.fieldFear`; a man not perceived (AI.perceive) reads it again only
 * every `appraiseEvery` s.
 */
function fieldFelt(world, fighter) {
  const kept = fighter.fieldFear;
  if (fighter.unperceived && kept && world.time >= kept.at && world.time - kept.at < AI.perceive.appraiseEvery) return kept.terms;
  const terms = [routFear(world, fighter), companyFear(world, fighter), standingFear(world, fighter), exchangeFear(world, fighter), generalFear(world, fighter), shockFear(world, fighter), volleyFear(world, fighter)];
  fighter.fieldFear = { at: world.time, terms };
  return terms;
}

/** A relentless man (`inputs.relentless`: a boss): AI.relentless. */
export const relentless = (fighter) => Boolean(fighter.body.inputs?.relentless);

/**
 * A merciless man (`inputs.merciless`: the Last Night's patrols, levelmode/presets.js demonOdachi and torchSamurai; the user's call,
 * 2026-12-04): he takes no one alive. He never kneels over a fallen man to finish him with a knife (finisher.js) nor holds him down
 * (holdDown): a man down, getting up or crawling is struck where he lies (cutDown), unless the stage spares a man on the floor (its rules'
 * `noPins`, a man given quarter: sparedOnFloor), as it does from the finisher. In a chase he
 * runs his man down and strikes on the run (strikeOnRun; levelmode/awareness.js AWARE.mercilessAway). Behaviour only: nothing of his
 * body, his weapon or his blows is changed.
 */
export const merciless = (fighter) => Boolean(fighter.body.inputs?.merciless);

/**
 * A merciless man's blow at his man low before him: the player's own low strike (lowstrike.js: he steps in, bends to the body as it
 * lies and makes the blow; the move his style picks if it goes down onto him, else the one of his style that goes down best: a cut
 * pitched down, a thrust, the torch held on him, whose touch sets him alight as on his feet, physics/flame.js). Begun within
 * WORLD.lowStrike `within` of him (as far as the player's tap reaches), his rest after the last over (his style's pace between blows,
 * restAfterAttack, his plan's tempo: as at a man on his feet); farther off he closes at his footwork's pace, and between blows he
 * stands over him.
 */
function cutDown(world, fighter, opponent, style, plan, distance) {
  fighter.strafe = 0;
  fighter.move = distance > WORLD.lowStrike.within ? 1 : 0;
  if (fighter.move > 0 || fighter.punch || fighter.cooldown > 0) return;
  const wanted = pickWeighted(Object.fromEntries(Object.entries(style.attacks ?? {}).filter(([name]) => MOVES[name]?.kind === 'strike')), world.random);
  if (wanted && startLowStrike(world, fighter, opponent, wanted)) fighter.cooldown = restAfterAttack(fighter, style, world.random) * plan.tempo;
}

/** The blade or weapon a strike is made with, if he holds it and the limb is whole (strikeOnRun, runStrikeMove, groundFight); null if he cannot make it. */
function strikeHeld(fighter, name) {
  const spec = MOVES[name];
  if (spec?.kind !== 'strike' || spec.path === 'aim' || limbGone(fighter, spec.limb)) return null;
  const blade = spec.path === 'blade' ? bladeFor(fighter, spec) : fighter.weapon;
  const held = blade?.held ? blade.spec : null;
  return spec.reach === 'weapon' && !held ? null : { spec, held };
}

/**
 * The blow a merciless chaser readies in his run (strikeOnRun): by his style's weights among the strikes he can make now (a cut or a
 * thrust; the torch-bearer's torch half of them), as the fight AI picks one; null if he has none.
 */
export function runStrikeMove(world, fighter) {
  const choices = Object.fromEntries(Object.entries(STYLES[fighter.style]?.attacks ?? {}).filter(([name]) => strikeHeld(fighter, name)));
  return Object.keys(choices).length ? pickWeighted(choices, world.random) : null;
}

/**
 * A blow in his run at the man he chases (a merciless man's: levelmode/awareness.js payChases): the move readied (runStrikeMove), made
 * once his man will be within its reach as it comes out (the speed they close at over the move's extendUntil, `timing` of it as the
 * fight AI times a blow at a man coming in: AI.press), the run going on into it: the player's run strike (control.js CONTROL.runStrike),
 * where the blow asked for waits, readied, until it will reach. (Not the first blow to come in reach: closing at a run, that was always
 * the one that reaches farthest, the ōdachi's level sweep.) The next is readied as soon as the last is back: at a fleeing man's back there
 * is no exchange to pace. True if thrown; false while it waits; null if he cannot make it now (his weapon gone, the limb).
 */
export function strikeOnRun(world, fighter, man, move) {
  const reach = runStrikeReach(fighter, man, move);
  if (reach === null) return null;
  if (fighter.punch || fighter.state !== 'up' || fighter.lowStrike || !man || man.state !== 'up') return false;
  const apart = Math.hypot(man.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], man.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]);
  const closing = closingSpeed(fighter, man, apart) * AI.press.timing;
  if (apart > reach + closing * MOVES[move].extendUntil) return false;
  fighter.focus = man.id;
  return throwPunch(world, fighter, move, MOVES[move].zones?.[0] ?? 'body', { man });
}

/** How far (m, hips to hips) a blow reaches `man` (the move's range and his head, as the fight AI's choice of blows); null if he cannot make it. */
export function runStrikeReach(fighter, man, move) {
  const making = strikeHeld(fighter, move);
  return making ? moveRange(making.spec, fighter.body, making.held) + man.body.lengths.headRadius : null;
}

/**
 * Whether he is past fear: a machine (no morale); a relentless man; or a man of a side on its own ground (`world.homeGround[corner]`: a
 * stage's `homeGround`, levelmode/stage.js: the garrison inside its own castle), who has nowhere to run to and no thought of it. He still
 * keeps his distance, steps back from a blow and makes room for a long weapon as his style does: he never breaks. And a man
 * in a rage (AI.rage), while it lasts.
 */
export function knowsNoFear(world, fighter) {
  return Boolean(fighter.body.gear.machine || relentless(fighter) || world.homeGround?.[fighter.corner] || (fighter.rage && world.time < fighter.rage.until));
}

/**
 * Fear, settling towards what he feels now; past breaking point he may
 * break (unless adrenaline holds him), and once calm again he recovers.
 */
function feelFear(world, fighter, nerve, dt, opponent = null) {
  const spec = AI.panic;
  // A machine (`gear.machine`: a robot) has no morale: it is never afraid and never runs; it fights until it is destroyed.
  if (fighter.body.gear.machine) {
    fighter.fear = 0;
    fighter.panicked = false;
    return;
  }
  fighter.adrenaline = (fighter.adrenaline ?? 0) * 0.5 ** (dt / AI.adrenaline.halfLife);
  // On his own ground, or relentless: no fear, no breaking (a broken leg still puts him on his knees).
  if (knowsNoFear(world, fighter)) {
    fighter.fear = 0;
    fighter.panicked = false;
    crawlOnBrokenLimb(world, fighter, dt);
    return;
  }
  // His side's last charge (finalcharge.js): for its first seconds no fear, and the broken still on the field turn and go in
  // with the rest; then it comes back, a share of it at a time (finalChargeNerve).
  const lastCharge = finalChargeNerve(world, fighter.corner);
  if (lastCharge === 0 && !fighter.fled) {
    fighter.fear = 0;
    if (fighter.panicked) {
      fighter.panicked = false;
      fighter.calmFor = 0;
      world.events.push({ time: world.time, kind: 'rally', fighter: fighter.id, effects: ['turns back for the last charge'] });
    }
    crawlOnBrokenLimb(world, fighter, dt);
    return;
  }
  // Come back from a rout, he has talked himself into it: for a while he feels it the less (AI.rout rally).
  const steadied = world.time < (fighter.steadyUntil ?? -Infinity) ? 1 - AI.rout.rally.steadied : 1;
  const target = fearTarget(world, fighter, nerve, opponent) * steadied * lastCharge;
  fighter.fear = (fighter.fear ?? 0) + (target - (fighter.fear ?? 0)) * Math.min(1, dt / spec.settle);
  // The shock of a limb lost (maiming.js) is felt at once, not over `settle` s: whether he breaks is decided in the first moments.
  if (fighter.maimShockAt !== undefined && fighter.maimFeltAt !== fighter.maimShockAt) {
    fighter.maimFeltAt = fighter.maimShockAt;
    fighter.fear = Math.max(fighter.fear, target);
  }
  // Adrenaline holds him from breaking: easily in an even fight, hardly against a much deadlier man.
  const mismatch = Math.min(1, Math.max(0, -nerve) + (opponent ? weaponDread(fighter, opponent) : 0));
  const held = fighter.adrenaline > spec.adrenalineHolds + (AI.adrenaline.holdsOutmatched - spec.adrenalineHolds) * mismatch;
  const shaky = Math.max(spec.breakAtLeast, spec.breakAt - spec.brokeBefore * (fighter.panics ?? 0));
  const breakAt = shaky + (1 - shaky) * AI.morale.breakLater * disciplineOf(world, fighter);
  if (!fighter.panicked) {
    if (!held && (breaks(world, fighter, breakAt, dt) || followsRunners(world, fighter, dt))) {
      fighter.panicked = true;
      fighter.panics = (fighter.panics ?? 0) + 1;
      fighter.calmFor = 0;
      fighter.punch = null;
      fighter.clinch = null;
      // Whatever is in his hands goes: he runs. Most throw the shield too (AI.rout flight).
      if (fighter.weapon?.held) dropWeapon(world, fighter, 'dropped');
      if (fighter.shield && world.random() < AI.rout.flight.shieldDrop) dropShield(world, fighter, 'dropped');
      giveUpGuard(fighter);
      world.events.push({ time: world.time, kind: 'panic', fighter: fighter.id, effects: ['breaks and runs'] });
      fighter.shakyUntil = undefined;
      fighter.steadyUntil = undefined;
      // In a battle the hurt, the spent and the most afraid go down on their knees and crawl; the rest run (AI.rout crawl).
      if (battleField(world, fighter) && !fighter.mount && world.random() < crawlShare(fighter, breakAt)) startCrawl(world, fighter, 'crawls away in the rout');
    }
    crawlOnBrokenLimb(world, fighter, dt);
    return;
  }
  // Badly hurt as well as broken: down on his knees, crawling for safety.
  const crawl = AI.crawl;
  const severity = Math.max(hurtShare(fighter), legShare(fighter));
  if (fighter.state === 'up' && !fighter.crawling && severity > crawl.from) {
    const rate = crawl.rate * ((severity - crawl.from) / (1 - crawl.from)) * (1 - crawl.adrenaline * fighter.adrenaline);
    if (world.random() < rate * dt) startCrawl(world, fighter, 'crawls away');
  }
  crawlOnBrokenLimb(world, fighter, dt);
  // Running, he defends nothing (AI.rout flight).
  giveUpGuard(fighter);
  // Once off the field he stays off.
  if (fighter.fled) return;
  fighter.calmFor = fighter.fear < spec.calmAt ? (fighter.calmFor ?? 0) + dt : 0;
  if (held || fighter.calmFor > spec.calmSeconds) {
    fighter.panicked = false;
    world.events.push({ time: world.time, kind: 'rally', fighter: fighter.id, effects: [held ? 'adrenaline: fights on' : 'steadies'] });
  }
}

/** Past his breaking point, whether he breaks this step: the further past it, the likelier (AI.panic `rate` a second at full fear). */
function breaks(world, fighter, breakAt, dt) {
  return fighter.fear > breakAt && world.random() < AI.panic.rate * ((fighter.fear - breakAt) / (1 - breakAt)) * dt;
}

/**
 * How readily he goes with the runners beside him, a chance a second (AI.rout
 * `follow`): for each of his own broken within `beside` m (seen as
 * runnersSeen sees them), as afraid as he is past `from`, less his side's
 * discipline. In a battle only (a side of rout.minSide or more).
 */
export function followRate(world, fighter) {
  const spec = AI.rout.follow;
  if ((world.sides?.[fighter.corner]?.men ?? 0) < AI.rout.minSide || (fighter.fear ?? 0) <= spec.from) return 0;
  const runners = Math.min(spec.followMost, runnersSeen(world, fighter, spec.beside));
  const afraid = (fighter.fear - spec.from) / (1 - spec.from);
  return spec.rate * runners * afraid * (1 - spec.discipline * disciplineOf(world, fighter));
}

/** Whether he goes with the runners beside him this step (followRate). */
function followsRunners(world, fighter, dt) {
  const rate = followRate(world, fighter);
  return rate > 0 && world.random() < rate * dt;
}

/** Passive: get away from whoever is nearest, covering up when one swings. */
function keepAway(world, fighter, opponent, dt) {
  const at = point(fighter.x, P.pelvis);
  const enemies = world.fighters.filter((other) => foeOf(fighter, other) && other.state === 'up');
  let nearest = opponent;
  let nearestDistance = Infinity;
  for (const enemy of enemies) {
    const distance = Math.hypot(enemy.x[P.pelvis * 3] - at[0], enemy.x[P.pelvis * 3 + 2] - at[2]);
    if (distance < nearestDistance) {
      nearestDistance = distance;
      nearest = enemy;
    }
  }
  if (nearestDistance < AI.passive.safeDistance) {
    fighter.aiEscapeAge = (fighter.aiEscapeAge ?? Infinity) + dt;
    if (!fighter.aiEscape || fighter.aiEscapeAge > AI.gunKite.rethink) {
      fighter.aiEscape = escapePoint(world, fighter, nearest);
      fighter.aiEscapeAge = 0;
    }
    fighter.goTo = fighter.aiEscape;
    // (Broken in a battle: a broken man's jog, AI.rout pace.)
    fighter.move = fighter.panicked && battleField(world, fighter) ? AI.rout.pace : 1;
    fighter.running = fighter.stamina > AI.passive.runWhile;
  } else fighter.move = 0;
  // Hands up whenever someone swings at him; not a broken man running in a battle, his back to them (AI.rout flight).
  if (fighter.panicked && battleField(world, fighter)) return;
  if (!fighter.defence && enemies.some((enemy) => enemy.punch?.target === fighter.id)) perform(world, fighter, 'guard');
}

/** A man on fire runs: for the open ground away from his man (escapePoint), flat out while his wind lasts, at a jog after. */
function runFromFire(world, fighter, opponent, dt) {
  fighter.punch = null;
  fighter.aiEscapeAge = (fighter.aiEscapeAge ?? Infinity) + dt;
  if (!fighter.aiEscape || fighter.aiEscapeAge > AI.gunKite.rethink) {
    fighter.aiEscape = escapePoint(world, fighter, opponent);
    fighter.aiEscapeAge = 0;
  }
  fighter.goTo = fighter.aiEscape;
  fighter.move = 1;
  fighter.strafe = 0;
  fighter.running = fighter.stamina > AI.passive.runWhile;
}

/**
 * A gun keeps away. Closer than `flee` (m), he turns and runs for the most
 * open ground, round him and never into a corner, until he has `flee` plus
 * `rest` again; then he turns, takes the stance, gun up on him in both
 * hands, and fires as he backs away.
 */
/**
 * A style with weapons built into the arms (`switches`: [{ to, within,
 * beyond, strikes }]) takes up the first whose terms are met: the man
 * nearer than `within` m, further than `beyond`, or `strikes` blows thrown
 * with the one in use. Between blows only.
 */
function switchArms(world, fighter, style, distance) {
  if (!style.switches || fighter.punch) return false;
  const thrown = fighter.stats.thrown - (fighter.mountedSince ?? 0);
  const rule = style.switches.find((each) => (each.within === undefined || distance < each.within) && (each.beyond === undefined || distance > each.beyond) && (each.strikes === undefined || thrown >= each.strikes));
  return Boolean(rule) && useMounted(world, fighter, rule.to);
}

/**
 * A bow or a gun with nothing left to shoot (physics/ranged.js ammoLeft, or given up: heldTooLong) is spent: he lets it
 * fall and draws his kit's sidearm (physics.js dropWeapon), and fights as the men of his side's line do, in his
 * place in the ranks or at the man before him; never idle with it, nor off the field. A gun that is also a club
 * (`emptyStyle`, the three-eyed gun) is kept and swung; a forearm gun cannot be let go. Returns the style he fights in.
 */
function castAside(world, fighter, style) {
  const weapon = fighter.weapon;
  if (!style.ranged || !weapon?.held || !weapon.spent || !weapon.spec.ranged || weapon.spec.mounted) return style;
  if (style.emptyStyle) emptied(world, fighter);
  else dropWeapon(world, fighter, 'dropped');
  fighter.aimAt = undefined;
  fighter.reloading = false;
  return STYLES[fighter.style] ?? STYLES.mix;
}

/**
 * Whether a shot at his man now would put his own men in its way, so he holds it: any shot at a man with a comrade
 * within AI.gunCrowd of him (at grips with ours: a miss, or an arrow's drop, finds ours); a flat shot (a gun, a
 * crossbow, or a bow not shooting over heads) with a comrade near the line to him, too (teamSpacing). A bow in the
 * ranks puts its arrow up over the heads before it (physics/ranged.js overHeads), as archers shot over their own lines,
 * and holds it when that arc, traced as it would fly, meets one of his own (bowArcFouled).
 */
function shotFouled(world, fighter, opponent, { overHeads = false } = {}) {
  const lineOfFire = world.stage ? AI.shotLineOfFire : AI.lineOfFire;
  if (!overHeads && lineBlocked(world, fighter, opponent, lineOfFire)) return 'line';
  const at = point(fighter.x, P.pelvis);
  const mark = point(opponent.x, P.pelvis);
  const length = Math.hypot(mark[0] - at[0], mark[2] - at[2]) || 1e-6;
  const ahead = [(mark[0] - at[0]) / length, (mark[2] - at[2]) / length];
  const bow = Boolean(fighter.weapon?.spec.bow);
  const crowd = bow ? AI.arrowCrowd : AI.gunCrowd;
  let fouled = null;
  const near = crowdNear(world, [[mark[0], mark[2], crowd]], overHeads ? [[at[0], at[2], mark[0], mark[2], lineOfFire + 0.5]] : []) ?? world.fighters;
  for (const mate of near) {
    if (mate === fighter || mate.corner !== fighter.corner || mate.state === 'out') continue;
    const there = point(mate.x, P.pelvis);
    if (Math.hypot(there[0] - mark[0], there[2] - mark[2]) < crowd) return 'crowd';
    // Over the heads: not one too near to rise over, nor a rider.
    if (!overHeads) continue;
    const offset = [there[0] - at[0], there[2] - at[2]];
    const along = offset[0] * ahead[0] + offset[1] * ahead[1];
    const across = Math.abs(offset[0] * ahead[1] - offset[1] * ahead[0]);
    if (along > 0.1 && along < length && across < lineOfFire + (mate.mount ? 0.5 : 0) && (mate.mount || along < AI.overHeadsFrom)) fouled = 'line';
  }
  // Shot over the heads, the arrow's own path traced as it would fly: through the head of the man before him (pressed
  // up to his back), or down among his own men, it is held (physics/ranged.js bowArcFouled).
  if (!fouled && overHeads && bow && bowArcFouled(world, fighter, aimPoint(opponent, 'body'))) fouled = 'line';
  return fouled;
}

/**
 * How far (m) a drilled man holding his fire (DRILL.holdFire) lets the enemy come before he fires his gun or crossbow:
 * where one deviation of the weapon's spread is half a man's breadth.
 */
export function effectiveRange(weapon) {
  return DRILL.holdFire.halfBreadth / (weapon.spec.shot?.spread ?? GUN.spread);
}

/**
 * The comrade whose body is in the lane of a flat shot (a gun's, a crossbow's) at his man, laid from his cheek to the
 * man's chest and on past him (physics/ranged.js comradeInLane, FIRE_LANE), or null: the lane clear between the files
 * of the men before him, the shot is his to fire.
 */
export function laneFouled(world, fighter, opponent) {
  const weapon = fighter.weapon;
  return comradeInLane(world, fighter, sightFrom(fighter, weapon), aimPoint(opponent, 'body'), weapon.spec.shot?.spread ?? GUN.spread, { beyond: true });
}

/** Another man within `within` m to lay on, the nearest of them whose lane is clear (laneFouled), or null. */
function clearLane(world, fighter, within) {
  const at = point(fighter.x, P.pelvis);
  // (In a think, nearest first: the lane asked of the few nearest, not of every enemy in range.)
  const gridded = crowdFirst(world, at[0], at[2], within, (other) => foeOf(fighter, other) && other.state === 'up' && !other.fled && !other.hidden, (other) => !laneFouled(world, fighter, other));
  if (gridded !== undefined) return gridded;
  let best = null;
  let nearest = within;
  for (const other of world.fighters) {
    if (!foeOf(fighter, other) || other.state !== 'up' || other.fled || other.hidden) continue;
    const apart = Math.hypot(other.x[P.pelvis * 3] - at[0], other.x[P.pelvis * 3 + 2] - at[2]);
    if (apart >= nearest || laneFouled(world, fighter, other)) continue;
    best = other;
    nearest = apart;
  }
  return best;
}

/** Leaning out of his place, away from the comrade in his lane (`blocked`, comradeInLane), for a clear one (DRILL.lean). */
function leanForLane(fighter, blocked, dt) {
  // (The line's left on the floor is the slot's own `across` when he faces the enemy down the formation's way.)
  const lean = (fighter.lean ?? 0) - blocked.side * DRILL.leanPace * dt;
  fighter.lean = Math.max(-DRILL.lean, Math.min(DRILL.lean, lean));
}

/**
 * Another man to shoot at when his own mark is fouled (shotFouled): the nearest enemy standing within AI.markWithin m
 * with no comrade of his in the way. The rear of their line, the men not yet at grips with ours: where the archers
 * shot once the lines had met. Null when there is none.
 */
function clearMark(world, fighter, options) {
  // Not perceived (table on): the clear mark he or a man of his company found last, while it is fresh and his own line to it
  // is clear, before the lines to the rest are traced (TABLE_DUEL markFor). The volley goes where the company's eyes went.
  if (!tableOn(world) || !fighter.unperceived || !(TABLE_DUEL.markFor > 0)) return findClearMark(world, fighter, options);
  const marks = (world.companyMarks ??= new Map());
  const company = `${fighter.corner}|${fighter.formation ?? ''}|${options?.overHeads ? 'over' : 'level'}`;
  for (const kept of [fighter.clearMarkKept, marks.get(company)]) {
    if (!kept || world.time - kept.at >= TABLE_DUEL.markFor) continue;
    const other = world.fighters[kept.who];
    if (!other || other === fighter || !foeOf(fighter, other) || other.state !== 'up' || other.fled || other.hidden) continue;
    if (Math.hypot(other.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], other.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]) >= AI.markWithin) continue;
    if (!shotFouled(world, fighter, other, options)) return other;
  }
  const found = findClearMark(world, fighter, options);
  if (found) {
    fighter.clearMarkKept = { who: found.id, at: world.time };
    marks.set(company, fighter.clearMarkKept);
  }
  return found;
}

/** clearMark's look along the lines: the nearest enemy standing within AI.markWithin m with his line to him clear; or null. */
function findClearMark(world, fighter, options) {
  const at = point(fighter.x, P.pelvis);
  let best = null;
  // (In a think, nearest first: the line of fire traced to the few nearest, not to every enemy in range.)
  const gridded = crowdFirst(world, at[0], at[2], AI.markWithin, (other) => foeOf(fighter, other) && other.state === 'up' && !other.fled && !other.hidden, (other) => !shotFouled(world, fighter, other, options));
  if (gridded !== undefined) return gridded;
  let nearest = AI.markWithin;
  for (const other of world.fighters) {
    if (!foeOf(fighter, other) || other.state !== 'up' || other.fled || other.hidden) continue;
    const apart = Math.hypot(other.x[P.pelvis * 3] - at[0], other.x[P.pelvis * 3 + 2] - at[2]);
    if (apart >= nearest || shotFouled(world, fighter, other, options)) continue;
    best = other;
    nearest = apart;
  }
  return best;
}

/**
 * A shot held (shotFouled) or not: how long he has been holding it (since his last shot). Past AI.holdShot s, his
 * man at grips with ours (`crowd`) and no other to shoot at (clearMark), he gives up shooting: the weapon is spent and
 * next think he lets it go and draws (castAside). Returns whether he did.
 */
function heldTooLong(world, fighter, fouled) {
  if (!fouled) {
    fighter.holdingShot = undefined;
    return false;
  }
  fighter.holdingShot ??= world.time;
  if (fouled !== 'crowd' || world.time - fighter.holdingShot < AI.holdShot || fighter.weapon.spec.mounted) return false;
  fighter.weapon.spent = true;
  fighter.holdingShot = undefined;
  return true;
}

function gunfight(world, fighter, opponent, distance, gun, dt) {
  // A fired matchlock: loaded only with nobody near; with someone coming,
  // away from him for room to load.
  const weapon = fighter.weapon;
  if (weapon.spec.shot && !weapon.loaded) {
    fighter.aimAt = undefined;
    // (Behind a palisade, how far the enemy would have to walk round it: physics/fieldworks.js walkingDistance.)
    const me = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
    // (Only whether one is within reloadSafe counts, and a walk is never shorter than the straight line: a man further than
    // that in a straight line is not walked round the works for, every step of every gunner reloading. Nor any, when the
    // enemy's walk field has none of them within reloadSafe of him, with room for the grid's error and for how far they may
    // have come since it was made: physics/walkfield.js.)
    const clear = world.arena.works && fieldSeen === world && fieldCorners.every((corner) => {
      if (corner === fighter.corner || corner === 'grey') return true;
      const walk = nearestWalk(world, corner, me[0], me[1]);
      return walk !== null && walk.walk - WALKFIELD.cell * Math.SQRT2 - WALKFIELD.sprint * walk.age > gun.reloadSafe;
    });
    const foes = clear ? [] : world.fighters.filter((other) => foeOf(fighter, other) && other.state === 'up');
    const walkable = world.arena.works ? foes.filter((other) => Math.hypot(other.x[P.pelvis * 3] - me[0], other.x[P.pelvis * 3 + 2] - me[1]) <= gun.reloadSafe) : foes;
    const nearest = Math.min(...walkable.map((other) => (world.arena.works ? walkingDistance(world, [other.x[P.pelvis * 3], other.x[P.pelvis * 3 + 2]], me) : vec.length(vec.sub(point(other.x, P.pelvis), point(fighter.x, P.pelvis))))));
    if (nearest > gun.reloadSafe) {
      fighter.reloading = true;
      fighter.goTo = null;
      fighter.move = 0;
      fighter.strafe = 0;
      fighter.running = false;
      return;
    }
    fighter.reloading = false;
    fighter.aiEscapeAge = (fighter.aiEscapeAge ?? Infinity) + dt;
    if (!fighter.aiEscape || fighter.aiEscapeAge > AI.gunKite.rethink) {
      fighter.aiEscape = escapePoint(world, fighter, opponent);
      fighter.aiEscapeAge = 0;
    }
    fighter.goTo = fighter.aiEscape;
    fighter.move = 1;
    fighter.running = true;
    return;
  }
  fighter.reloading = false;
  // Shoot while there is time for a shot before he arrives; run when there
  // is not. Not for ever: a man as fast as you is never outrun, so after a
  // spell of running, turn and shoot.
  const me = point(fighter.x, P.pelvis);
  const toMe = vec.normalize([me[0] - opponent.x[P.pelvis * 3], 0, me[2] - opponent.x[P.pelvis * 3 + 2]]);
  const theirs = [opponent.rootVelocity[0], 0, opponent.rootVelocity[1]];
  const mine = [fighter.rootVelocity[0], 0, fighter.rootVelocity[1]];
  const closing = Math.max(0.3, vec.dot(vec.sub(theirs, mine), toMe));
  const timeLeft = (distance - gun.close) / closing;
  const standing = world.time < (fighter.aiStandUntil ?? -1);
  // A style that holds its ground (`ranged.holdGround`): shoots where he stands, never runs or backs off.
  if (gun.holdGround) fighter.aiFleeing = false;
  else if (distance < gun.flee && timeLeft < gun.shotSeconds && !standing && !fighter.aiFleeing) {
    fighter.aiFleeing = true;
    fighter.aiFleeSince = world.time;
  } else if (fighter.aiFleeing && (distance > gun.flee + gun.rest || world.time - fighter.aiFleeSince > gun.runFor)) {
    fighter.aiFleeing = false;
    fighter.aiStandUntil = world.time + gun.standFor;
  }
  if (fighter.aiFleeing && !fighter.punch) {
    fighter.aimAt = undefined;
    fighter.aiEscapeAge = (fighter.aiEscapeAge ?? Infinity) + dt;
    if (!fighter.aiEscape || fighter.aiEscapeAge > AI.gunKite.rethink) {
      fighter.aiEscape = escapePoint(world, fighter, opponent);
      fighter.aiEscapeAge = 0;
    }
    fighter.goTo = fighter.aiEscape;
    fighter.move = 1;
    fighter.running = true;
    return;
  }
  // Stood off: the stance, the gun on him, backing away while he can.
  fighter.aimAt = opponent.id;
  // A weapon that does not carry far (`ranged.reach`, m: the flamethrower's stream): beyond it he walks in on him.
  if (gun.reach && distance > gun.reach) {
    fighter.move = 1;
    fighter.strafe = 0;
    return;
  }
  const back = point(fighter.x, P.pelvis);
  const away = [back[0] - opponent.x[P.pelvis * 3], back[2] - opponent.x[P.pelvis * 3 + 2]];
  const roomBehind = room(world, [back[0] + away[0] / distance, back[2] + away[1] / distance]);
  // A style that walks on as it shoots (`ranged.advance`, of a full step) closes the range instead.
  fighter.move = gun.advance ?? (!gun.holdGround && roomBehind > AI.gunKite.wallMargin ? -0.6 : 0);
  fighter.strafe = Math.sin(world.time * 0.8 + fighter.id * 1.7) * 0.4;
  // A weapon that sets men alight (`ranged.spareAlight`, heat 0..1): his man burning that hot, more fuel on him is fuel wasted. The
  // trigger let go and held (another of them in reach and not alight taken instead), unless his man is near and still coming on.
  if (gun.spareAlight !== undefined && spareTheBurning(world, fighter, opponent, distance, gun)) {
    if (fighter.punch?.burst) fighter.punch.burst.left = 0;
    return;
  }
  // A drilled line (`ranged.holdFire`: the flintlock's line infantry) holds his fire until his man is within the gun's
  // effective range (effectiveRange, as a drilled formation's DRILL.holdFire), walking on to it with the gun levelled.
  if (gun.holdFire && !fighter.punch && distance > effectiveRange(weapon)) {
    fighter.move = AI.holdFireWalk;
    return;
  }
  if (fighter.punch || fighter.cooldown > 0) return;
  // His own men in the way: no shot (shotFouled). One on the line, he steps off it for a clear one; his man at grips
  // with ours, he looks for another, and in the end puts the weapon by and goes to them (heldTooLong).
  const fouled = shotFouled(world, fighter, opponent);
  const other = fouled ? clearMark(world, fighter) : null;
  if (!other && heldTooLong(world, fighter, fouled)) return;
  if (other) fighter.focus = other.id;
  if (fouled === 'line') fighter.strafe = teamSpacing(world, fighter, opponent).strafe || fighter.strafe;
  if (fouled) return;
  // A turret (physics/mounted.js) is still being laid onto him, well off its line: not yet (its fire control holds a shot it is not laid for).
  if (weapon.spec.turret && !turretLaid(weapon, weapon.turretMark, weapon.spec.turret.ready)) return;
  const zone = world.random() < gun.headShare ? 'head' : 'body';
  if (throwPunch(world, fighter, gun.move ?? 'shoot', zone)) {
    // From the stance the gun is already up: the shot goes as soon as the sights settle.
    fighter.punch.quick = true;
    fighter.cooldown = gun.between[0] + world.random() * gun.between[1];
  }
}

/** Whether he holds his fire on a man already alight (gunfight `spareAlight`); another of them to burn put in his sights if there is one. */
function spareTheBurning(world, fighter, opponent, distance, gun) {
  const alight = (man) => (man.burning?.heat ?? 0) >= gun.spareAlight;
  if (!alight(opponent)) return false;
  if (distance < gun.flee + gun.rest + 1 && opponent.state === 'up' && !opponent.panicked) return false;
  const at = point(fighter.x, P.pelvis);
  const other = world.fighters.find((man) => foeOf(fighter, man) && man.state === 'up' && !man.fled && !man.hidden && !alight(man) && Math.hypot(man.x[P.pelvis * 3] - at[0], man.x[P.pelvis * 3 + 2] - at[2]) < (gun.reach ?? Infinity));
  if (other) fighter.focus = other.id;
  return true;
}

/** How far a floor point is from the nearest edge of the arena (m). */
function room(world, at) {
  return Math.min(world.arena.halfX - Math.abs(at[0]), world.arena.halfZ - Math.abs(at[1]));
}

/**
 * Where to run: of the points a stride away all round, the one farthest
 * from him, with room behind it, and not past him.
 */
function escapePoint(world, fighter, opponent) {
  // On a stage's terrain: along walkable ground, never over a ledge or into a wall (levelmode/awareness.js).
  const safe = world.stage?.escape?.(world, fighter, opponent);
  if (safe) return safe;
  const kite = AI.gunKite;
  const me = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  const him = [opponent.x[P.pelvis * 3], opponent.x[P.pelvis * 3 + 2]];
  const toHim = vec.normalize([him[0] - me[0], 0, him[1] - me[1]]);
  let best = null;
  let bestScore = -Infinity;
  for (let index = 0; index < kite.directions; index += 1) {
    const angle = (index / kite.directions) * Math.PI * 2;
    const way = [Math.cos(angle), Math.sin(angle)];
    const limitX = world.arena.halfX - kite.wallMargin;
    const limitZ = world.arena.halfZ - kite.wallMargin;
    const at = [Math.max(-limitX, Math.min(limitX, me[0] + way[0] * kite.stride)), Math.max(-limitZ, Math.min(limitZ, me[1] + way[1] * kite.stride))];
    const fromHim = Math.hypot(at[0] - him[0], at[1] - him[1]);
    const toward = way[0] * toHim[0] + way[1] * toHim[2];
    const score = fromHim + kite.roomWeight * Math.min(room(world, at), 2) - kite.pastWeight * Math.max(0, toward) - AI.cohesion.escape * strayFromLeader(world, fighter, at);
    if (score > bestScore) {
      bestScore = score;
      best = [at[0], 0, at[1]];
    }
  }
  return best;
}

/** Crawling: away from the nearest of them, on his knees, as long as he can. */
function crawlAway(world, fighter, dt) {
  fighter.focus = undefined;
  fighter.strafe = 0;
  const at = point(fighter.x, P.pelvis);
  const enemy = nearestOpponent(world, fighter);
  if (!enemy) {
    fighter.goTo = null;
    fighter.move = 0;
    return;
  }
  // A way chosen is kept a while: a crawl is no place for second thoughts.
  fighter.aiCrawlAge = (fighter.aiCrawlAge ?? Infinity) + dt;
  if (!fighter.aiCrawlTo || fighter.aiCrawlAge > AI.crawl.rethink || Math.hypot(fighter.aiCrawlTo[0] - at[0], fighter.aiCrawlTo[2] - at[2]) < AI.crawl.arrived) {
    const away = [at[0] - enemy.x[P.pelvis * 3], at[2] - enemy.x[P.pelvis * 3 + 2]];
    fighter.aiCrawlTo = crawlTarget(world, at, away, Math.hypot(away[0], away[1]) < AI.crawl.pressed);
    fighter.aiCrawlAge = 0;
  }
  if (!fighter.aiCrawlTo) {
    // At the wall with nobody on him, or cornered: he stays as he is, facing the way he was going.
    fighter.goTo = [at[0] + Math.cos(fighter.yaw) * 2, 0, at[2] - Math.sin(fighter.yaw) * 2];
    fighter.move = 0;
    return;
  }
  fighter.goTo = fighter.aiCrawlTo;
  fighter.move = 1;
}

/**
 * Where to crawl: straight away from him; with a wall in the way and him
 * close (`pressed`), along the wall (whichever way has more room); else, or
 * cornered, nowhere (null): he stays at the wall.
 */
function crawlTarget(world, at, away, pressed) {
  const { halfX, halfZ } = world.arena;
  const margin = AI.gunKite.wallMargin;
  const length = Math.hypot(away[0], away[1]) || 1;
  const ahead = [away[0] / length, away[1] / length];
  const clamp = (way) => [Math.max(-(halfX - margin), Math.min(halfX - margin, at[0] + way[0] * AI.crawl.away)), 0, Math.max(-(halfZ - margin), Math.min(halfZ - margin, at[2] + way[1] * AI.crawl.away))];
  const room = (point) => Math.hypot(point[0] - at[0], point[2] - at[2]);
  const straight = clamp(ahead);
  if (room(straight) > AI.crawl.away * 0.5) return straight;
  if (!pressed) return null;
  // Along the wall, whichever way has more room.
  let best = null;
  for (const way of [[-ahead[1], ahead[0]], [ahead[1], -ahead[0]]]) {
    const along = clamp([way[0] * 0.8 + ahead[0] * 0.2, way[1] * 0.8 + ahead[1] * 0.2]);
    if (room(along) > AI.crawl.away * 0.5 && (!best || room(along) > room(best))) best = along;
  }
  return best;
}

/**
 * A leg gone (physics.js fightFromGround), on his knees and not broken: he turns to the nearest enemy and strikes low at
 * him when he is in reach (throwPunch fromKnees), with the hand he has left. Fear goes on as ever (feelFear): broken, he
 * drops what he holds and crawls away (false: crawlAway has him).
 */
function groundFight(world, fighter, dt) {
  // (The fight's events, felt as ever: adrenaline, who hit him.)
  chooseFocus(world, fighter);
  fighter.move = 0;
  fighter.strafe = 0;
  const opponent = nearestOpponent(world, fighter);
  if (opponent) {
    const nerve = confidence(fighter, opponent, world);
    fighter.aiConfidence = nerve;
    feelFear(world, fighter, nerve, dt, opponent);
  }
  if (fighter.panicked) {
    fighter.groundFight = false;
    fighter.crawlChosen = false;
    return false;
  }
  if (!opponent) {
    fighter.goTo = null;
    return true;
  }
  fighter.focus = opponent.id;
  const at = point(fighter.x, P.pelvis);
  const his = point(opponent.x, P.pelvis);
  // Turned to him where he kneels (a goal with no drive turns him: physics).
  fighter.goTo = [his[0], 0, his[2]];
  if (fighter.punch || fighter.cooldown > 0) return true;
  const distance = Math.hypot(his[0] - at[0], his[2] - at[2]);
  const choices = {};
  for (const [name, weight] of Object.entries(STYLES[fighter.style]?.attacks ?? {})) {
    // (His hands only, from his knees.)
    const making = MOVES[name]?.limb?.endsWith('Hand') ? strikeHeld(fighter, name) : null;
    if (making && distance <= moveRange(making.spec, fighter.body, making.held) + opponent.body.lengths.headRadius) choices[name] = weight;
  }
  const move = pickWeighted(choices, world.random);
  if (move && throwPunch(world, fighter, move, 'legs')) fighter.cooldown = AI.restMin + world.random() * AI.restRange;
  return true;
}

export function think(world, fighter, dt) {
  // (A pace the player chose for a walk is the player's: a man the AI steers goes by his own `move`.)
  fighter.walkSpeed = null;
  decide(world, fighter, dt);
  roundFallen(world, fighter);
  // Come back from a rout and not yet over it: he goes in at a hesitant walk, never a run (AI.rout rally).
  if (world.time < (fighter.shakyUntil ?? -Infinity) && !fighter.panicked && !fighter.crawling && fighter.move > 0) {
    fighter.move *= AI.rout.rally.pace;
    fighter.running = false;
  }
}

/**
 * A man he has seen lying in his way (physics/stepover.js: `fighter.crossing`, kept by the physics from what he can see): where
 * a sidestep or so takes him clear of it (STEPOVER.round), his feet bend his way round it, to the side it reaches less far,
 * whatever his decision was (it is his feet's, after it, as his elbow room is). What is wider he steps or leaps over
 * (the physics). A man in the ranks goes round by less (his place is his order's); not a man at grips, mounted or crawling.
 */
function roundFallen(world, fighter) {
  const crossing = fighter.crossing;
  if (!crossing?.seen || !crossing.round || crossing.from <= 0 || crossing.moving) return;
  if (fighter.state !== 'up' || fighter.mount || fighter.clinch || fighter.pin || fighter.crawling) return;
  const ranked = fighter.slot && world.formations?.[fighter.formation];
  if (crossing.round.need > STEPOVER.round * (ranked ? STEPOVER.roundInRank : 1)) return;
  // His feet's frame (physics.js footwork): the strafe is to the left of his facing; the way round, to one side of his way.
  const left = [Math.sin(fighter.yaw), Math.cos(fighter.yaw)];
  const across = crossing.round.side * (-crossing.dz * left[0] + crossing.dx * left[1]);
  fighter.strafe = Math.max(-1, Math.min(1, (fighter.strafe ?? 0) + across));
  // (Counted once a body, for the tools: world.crossings.)
  if (fighter.roundedLast !== crossing.id) {
    fighter.roundedLast = crossing.id;
    const tally = (world.crossings ??= { step: 0, leap: 0 });
    tally.round = (tally.round ?? 0) + 1;
  }
}

/**
 * Whether he begins a display at his man now (physics/display.js): standing off past his reach by `from` m (and not so far that
 * the man would not see it), not lately displayed (`every` s), his man not coming at him with a blow, at `rate` a second;
 * the strut or the chest-beat by their weights.
 */
function showOff(world, fighter, opponent, spec, distance, dt) {
  const near = reachOf(fighter) + spec.from;
  if (distance < near || distance > near + AI.display.within || opponent.punch || opponent.rush) return false;
  if (world.time < (fighter.displayAt ?? -Infinity) + spec.every || world.random() >= spec.rate * dt) return false;
  const kind = pickWeighted({ beat: spec.beat?.weight ?? 0, strut: spec.strut?.weight ?? 0 }, world.random);
  if (!kind || !startDisplay(world, fighter, kind, opponent)) return false;
  fighter.displayAt = world.time;
  displayMoves(world, fighter, opponent);
  return true;
}

/** The breath (stamina) walking `metres` more through the mud he stands in costs him (physics/fieldworks.js slogCost at his walk; 0 on firm ground). */
function pushCost(fighter, metres) {
  const sunk = fighter.mired?.sunk ?? 0;
  if (sunk <= 0 || metres <= 0) return 0;
  const pace = WORLD.footSpeed * fighter.body.gear.foot;
  return (slogCost(fighter, sunk, pace) / pace) * metres;
}

/**
 * Whether `fighter` leaves a helpless man on the floor alive (AI.quarter): one past fighting (crawling off broken) or of a
 * side already beaten (AI.rout beaten) is no danger, and is spared by his captors' quarter (grantsQuarter); a man knocked
 * down while his side still fights may get up again, and is finished as before.
 */
function sparedOnFloor(world, fighter, man) {
  // (A man who gave himself up and was knocked down after: his quarter was settled when he yielded.)
  if (man.yielded) return Boolean(man.spared);
  if (!crawlingAway(man) && !sideBeaten(world, man.corner)) return false;
  return grantsQuarter(world, fighter.corner, man);
}

/** What he does this step (think). */
function decide(world, fighter, dt) {
  const random = world.random;
  keepGuard(world, fighter);
  timedBeat(world, fighter);
  fighter.strafe = 0;
  fighter.running = false;
  fighter.aimAt = undefined;
  // A machine has no morale whatever state it is in, down or dragging itself on a broken leg too (feelFear's rule); nor has a man on his own ground or a relentless one.
  if (knowsNoFear(world, fighter)) {
    fighter.fear = 0;
    fighter.panicked = false;
  }
  if (fighter.state !== 'up') {
    fighter.move = 0;
    // Down with a limb just lost (a leg gone under him: maiming.js): the shock is felt where he lies, and whether he
    // breaks says what he does once on his knees (physics.js: fights on from the ground, or drags himself away).
    if (fighter.state === 'down' && fighter.maimShock && !fighter.panicked && !knowsNoFear(world, fighter)) {
      chooseFocus(world, fighter);
      const opponent = nearestOpponent(world, fighter);
      if (opponent) feelFear(world, fighter, confidence(fighter, opponent, world), dt, opponent);
    }
    return;
  }
  if (fighter.crawling) {
    // A leg gone and his nerve held: he fights on from where he kneels, until he breaks.
    if (fighter.groundFight && groundFight(world, fighter, dt)) return;
    // Crawled to the edge of a battle's field with nobody near: off it (AI.rout crawl).
    if (crawlingAway(fighter) && battleField(world, fighter) && atFieldEdge(world, fighter) && nearestFoeAt(world, fighter) > AI.rout.clearOf) {
      leaveField(world, fighter, 'crawls off the field');
      return;
    }
    crawlAway(world, fighter, dt);
    return;
  }
  // Off the field: he stands well back, out of it.
  if (fighter.fled) {
    fighter.goTo = null;
    fighter.move = 0;
    return;
  }
  // On his knees with the pain: nothing until he is up.
  if (fighter.pain) {
    fighter.move = 0;
    return;
  }
  // Given himself up (AI.yield): he stands where he is, hands empty, and does nothing more.
  if (fighter.yielded) {
    standStill(fighter);
    fighter.punch = null;
    giveUpGuard(fighter);
    return;
  }
  // Bent to a man low before him, his blow going down to him (a merciless man's: cutDown): that holds him until it is made.
  if (fighter.lowStrike && updateLowStrike(world, fighter, dt)) return;
  // An enemy helpless on the floor within his reach, and no enemy on his feet on him: he kneels over him and puts a blade into
  // the gap in his armour (finisher.js, the player's finisher, the same physics: armour turns a point not put in a gap). As
  // Agincourt's archers went among the fallen men-at-arms with daggers and mallets. Not in a bout of rules (`noPins`: held
  // down is not hurt there), and not a man broken by fear. Not a man a comrade is already kneeling over (finishTarget `unclaimed`).
  // Not a merciless man: he cuts him where he lies (cutDown).
  if (fighter.finisher) {
    if (updateFinisher(world, fighter, dt)) return;
  } else if (!world.rules?.noPins && !fighter.panicked && !merciless(fighter)) {
    const spare = (man) => sparedOnFloor(world, fighter, man);
    const prey = finishTarget(world, fighter, { watched: true, unclaimed: true, spare });
    if (prey && startFinisher(world, fighter, prey, { spare }) && updateFinisher(world, fighter, dt)) return;
  }
  // His own choice, or the man the player's order sends him at (command.js); in a rage, the man who cut his comrade down (AI.rage).
  // (Or, on a side that fights by doctrine, the man his pod goes for: doctrine.js.)
  const chosen = doctrineFocus(world, fighter, orderedFocus(world, fighter, chooseFocus(world, fighter)), { fouled: laneFouled });
  const avenging = rageTarget(world, fighter);
  if (avenging) fighter.focus = avenging.id;
  const opponent = avenging ?? chosen;
  fighter.overdraw = false;
  if (!opponent) {
    fighter.move = 0;
    fighter.strafe = 0;
    return;
  }
  // Under fire (an arrow or a ball into his side lately: physics/ranged.js) and still short of his man: he drives himself on
  // past his breath (physics/overdraft.js) rather than stand and be shot, as the men-at-arms did across Agincourt's field, for
  // as much of the way as that breath will carry him (AI.overdraw); at the floor of it he faints where he is. Not a man broken by fear, nor a shooter (he has nothing to close for), nor a rider.
  const shotAt = world.time - (world.underFire?.[fighter.corner] ?? -Infinity) < AI.overdraw.underFire;
  if (shotAt && !fighter.panicked && !fighter.mount && !STYLES[fighter.style]?.ranged) {
    const apart = Math.hypot(opponent.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], opponent.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]);
    const short = apart - reachOf(fighter) - reachOf(opponent);
    fighter.overdraw = short > AI.overdraw.short && pushCost(fighter, short) <= fighter.stamina - WORLD.overdraft.floor;
  }
  // His weapon cannot hurt this man (his blows turned by the plate: harmThrough): he lets it fall and goes to grips with him
  // (physics.js goToGrips, STYLES.ringen), to put him down and finish him on the floor (finisher.js), as the archers did.
  if (goesToGrips(world, fighter, opponent, dt)) goToGrips(world, fighter);
  // A belt pistol (physics/beltpistol.js): drawn at a heavily armoured man coming on, fired close, let fall.
  if (pistolChoice(world, fighter, opponent)) startPistol(world, fighter, opponent);
  // On horseback: the charge (riding.js).
  if (fighter.mount) {
    // His horse failing: reined in and got down from, before it falls with him (AI.dismount).
    if (horseFailing(fighter.mount)) {
      fighter.mount.goal = { heading: fighter.mount.yaw, speed: 0 };
      fighter.mount.goalAt = world.time;
      if (dismountReady(fighter)) dismount(world, fighter);
      return;
    }
    // His pod's doctrine (doctrine.js: the alpha's reserve and cycle charge, the gamma's ride round the flank).
    if (doctrineRide(world, fighter, opponent, STYLES[fighter.style] ?? STYLES.mix, dt, { ride, gunfight })) return;
    // A wing of horse stands on the flank until it is released (formation.js moveWings).
    if (fighter.wing?.held) holdWing(fighter, world.time);
    else ride(world, fighter, opponent, STYLES[fighter.style] ?? STYLES.mix, dt, { gunfight });
    return;
  }
  switchMix(world, fighter, dt);
  // A weapon on the floor, and the chance to get it.
  fighter.goTo = null;
  // The side's standard down, and he nearest it: that first.
  if (takeUpStandard(world, fighter)) return;
  // The net: thrown once he is in range of a man not already in one.
  if (fighter.net?.held && opponent.state === 'up' && !opponent.netted) {
    const apart = Math.hypot(opponent.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], opponent.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]);
    if (apart > AI.net.from && apart < AI.net.to && random() < AI.net.rate * dt) castNet(world, fighter, opponent);
  }
  // A grenade: thrown into a knot of enemies at a throw's distance with none of his own near it (throwChoice); he stands to throw.
  if (fighter.throwable?.left > 0 && random() < AI.throwable.rate * dt) {
    const mark = throwChoice(world, fighter, AI.throwable.melee);
    if (mark) startThrow(world, fighter, mark);
  }
  if (fighter.throwing) {
    fighter.move = 0;
    return;
  }
  if (goForWeapon(world, fighter, opponent, dt)) return;
  // A bow or a gun with nothing left to shoot: let fall, the sidearm drawn (castAside).
  let style = castAside(world, fighter, STYLES[fighter.style]);
  const nerve = confidence(fighter, opponent, world);
  fighter.aiConfidence = nerve;
  // Fear builds and may break him; broken, or passive by choice, he only covers up and gets away.
  feelFear(world, fighter, nerve, dt, opponent);
  // On fire and running (physics/flame.js catchAlight): away from them while it burns, wherever the open ground is.
  if (fighter.burning?.running && fighter.state === 'up') {
    runFromFire(world, fighter, opponent, dt);
    return;
  }
  if (fighter.panicked && rout(world, fighter, opponent, dt)) return;
  // A gun's crew man serves his gun while no enemy is on him (physics/artillery.js).
  if (fighter.gunCrew !== undefined && !fighter.panicked && serveGun(world, fighter)) return;
  // A man sent to raise a scaling ladder goes to its foot and raises it while no enemy is on him (physics/ladders.js).
  if (fighter.ladderPost && !fighter.panicked && raiseLadder(world, fighter)) return;
  if (style.passive || fighter.panicked) {
    fighter.hesitant = null;
    keepAway(world, fighter, opponent, dt);
    return;
  }
  // A man held in his wolf-brush: kept there, not struck at (holdWithBrush).
  if (holdWithBrush(world, fighter, opponent)) return;
  // The player's order (command.js): to him, a charge, a hold; over his place in the ranks.
  const order = obeyOrder(world, fighter, opponent, style, dt) ?? doctrineMove(world, fighter, opponent);
  if (order === 'obeyed') return;
  // Come up to a wall his man stands on (physics/ladders.js ladderApproach): to his place in a ladder's order at its foot,
  // not at the stone. A shooter shoots up at the walk instead.
  const shoots = Boolean(style.ranged && fighter.weapon?.held && !fighter.weapon.spent);
  if (ladderApproach(world, fighter, opponent, { shoots })) return;
  // In the ranks: his place first.
  if (order !== 'fight' && holdRank(world, fighter, opponent, style, dt)) return;
  const bold = AI.confidence;
  const basePlan = chooseStrategy(world, fighter, opponent, dt);
  // Confidence presses: closer, more often inside, quicker to throw, slower
  // to cover up, readier to load up. Fear is the reverse.
  // Afraid but not broken, he hangs back: further off, slower to go in, less pressing (AI.morale hesitate).
  // In a battle (a side of rout.minSide or more): a bout's fear is its own (the ring, the duel).
  // Come back from a rout, he hangs back as a frightened man would, and his guard is poor (AI.rout rally).
  const shaky = world.time < (fighter.shakyUntil ?? -Infinity);
  const afraid = (world.sides?.[fighter.corner]?.men ?? 0) >= AI.rout.minSide ? Math.max(fighter.fear ?? 0, shaky ? AI.rout.rally.hesitant : 0) : 0;
  const hesitate = AI.morale.hesitate;
  const plan = {
    ...basePlan,
    range: basePlan.range - bold.closer * nerve + hesitate.range * afraid,
    pressure: basePlan.pressure * Math.exp(bold.pressure * nerve) * (1 - hesitate.pressure * afraid),
    tempo: basePlan.tempo * Math.exp(-bold.tempo * nerve) * (1 + hesitate.tempo * afraid),
    defend: basePlan.defend * Math.exp(-bold.defend * nerve) * (shaky ? 1 - AI.rout.rally.guard : 1),
    heavy: Math.max(0, basePlan.heavy + bold.heavy * nerve),
  };
  // His nerve shaken by fire (physics/suppression.js VOLLEY_SHOCK): slower to go in, his guard the poorer, standing off
  // and giving ground to a man coming on, each as shaken as he is; it fades over a few seconds.
  const shakenBy = fighter.volleyShock > 0 ? volleyShockShare(world, fighter) : 0;
  if (shakenBy > 0) {
    const spec = VOLLEY_SHOCK;
    plan.pressure *= 1 - spec.attack * shakenBy;
    plan.tempo /= Math.max(0.1, 1 - spec.attack * shakenBy);
    plan.defend *= 1 - spec.guard * shakenBy;
    plan.range += spec.give * shakenBy;
  }
  // In a rage (AI.rage): in on the killer, his guard forgotten, blow after blow, each one loaded.
  if (avenging) {
    const rage = AI.rage;
    plan.defend *= 1 - rage.guard;
    plan.tempo *= rage.tempo;
    plan.pressure *= rage.pressure;
    plan.range -= rage.closer;
    plan.heavy += rage.heavy;
  }
  // Pressing the fight (AI.press): a quicker pace, and a guard held up a while against him pressed.
  const pressing = AI.press.on;
  // (Gloves in a ring are a sport paced over its rounds: the pace and the spells are the sport's own; the rest presses as anywhere.)
  const paced = pressing && ringBout(world, fighter, opponent);
  if (pressing) {
    const spec = AI.press;
    fighter.aiGuardSeen = opponent.guardHeld ? fighter.aiGuardSeen ?? world.time : null;
    const turtled = fighter.aiGuardSeen !== null && world.time - fighter.aiGuardSeen >= spec.guardFor;
    plan.tempo *= (paced ? 1 : spec.tempo) * (turtled ? spec.guardTempo : 1);
    if (turtled) plan.heavy += spec.guardHeavy;
  }
  const distance = vec.length(vec.sub(point(opponent.x, P.pelvis), point(fighter.x, P.pelvis)));
  // A man down or getting up is not hit. The last man of his side, down,
  // is held down; anyone else is given room. A merciless man strikes him where he lies, and a man crawling as well (cutDown): by
  // the man's own posture, not by how low he is to him (a man on his feet down a bank or a stair is fought as a man on his feet);
  // never held down; not where the stage spares a man on the floor (`noPins`, sparedOnFloor), as from the finisher.
  const cuts = merciless(fighter) && !world.rules?.noPins && (opponent.state !== 'up' || opponent.crawling) && !sparedOnFloor(world, fighter, opponent);
  if (opponent.state !== 'up' || cuts) {
    fighter.aiCombo = null;
    if (cuts) {
      cutDown(world, fighter, opponent, style, plan, distance);
      return;
    }
    if (!merciless(fighter) && holdDown(world, fighter, opponent)) return;
    fighter.move = distance < AI.neutralDistance && !relentless(fighter) ? -0.8 : 0;
    return;
  }
  // A couched charge (style.couchedCharge): run at him and drive it home in stride; when that blow is done, hit or
  // miss, the lance is kept and fought with at the point (it breaks only on heavy armour: then the sidearm).
  if (style.couchedCharge && couchedCharge(world, fighter, opponent, style, distance)) return;
  // A comrade cut down beside him (AI.recoil): he flinches back, guard up, his blows held, for a moment.
  if (world.time < (fighter.recoilUntil ?? 0)) {
    if (!fighter.defence && !fighter.punch) perform(world, fighter, 'guard');
    fighter.move = -AI.recoil.backOff;
    fighter.running = false;
    fighter.strafe = 0;
    fighter.cooldown = Math.max(fighter.cooldown, 0.1);
    return;
  }
  if (style.couchedCharge) style = STYLES[fighter.style] ?? STYLES.mix;
  // Forearm weapons (`switches`): the one the distance, or the blows thrown with this one, call for.
  if (switchArms(world, fighter, style, distance)) style = STYLES[fighter.style];
  // A gun: keep away and shoot; once he is in close, drop it and fight mixed.
  const gun = style.ranged && fighter.weapon?.held && !fighter.weapon.spent ? style.ranged : null;
  // A volley style (`ranged.volley`) shoots that many and then goes in, however far he is.
  const volleySpent = Boolean(gun?.volley) && (fighter.loosed ?? 0) >= gun.volley;
  if (gun && distance > gun.close && !volleySpent) {
    gunfight(world, fighter, opponent, distance, gun, dt);
    return;
  }
  if (gun && style.emptyStyle) {
    // A gun that is also a club (the three-eyed gun): a man on him, it is a club now.
    fighter.weapon.spent = true;
    fighter.style = style.emptyStyle;
    fighter.aimAt = undefined;
    style = STYLES[fighter.style];
  } else if (gun) {
    dropWeapon(world, fighter, 'dropped');
    style = STYLES[fighter.style] ?? STYLES.mix;
    // A style that charges in once the bow is down (`ranged.charge` s): straight at him with the sword drawn.
    if (gun.charge) fighter.aiCharge = { until: world.time + gun.charge };
  }
  // A couched point levelled at him and coming: he does not run onto it (AI.offLine), whatever else he meant to do.
  // (Looked for only by a man about to run in: a charger, or one charging in after the bow.)
  const levelled = (fighter.aiCharge || (fighter.body.inputs.charging ?? 1) > 1) && world.fighters.some((other) => foeOf(fighter, other) && other.punch?.spec.couched && other.punch.target === fighter.id && (!fighter.body.gear.headLocked || inSight(fighter, other)));
  // Charging in after the bow: flat out until he is within the sword's reach, then the fight.
  if (fighter.aiCharge && !fighter.slot && !levelled) {
    if (world.time < fighter.aiCharge.until && distance > reachOf(fighter) * AI.chargeInto) {
      fighter.move = 1;
      fighter.running = true;
      fighter.strafe = 0;
      return;
    }
    fighter.aiCharge = null;
  }
  // A man on a horse coming at him: braced with a long weapon, or out of its way (riding.js).
  if (opponent.mount?.state === 'up' && !fighter.slot) {
    standToRider(world, fighter, opponent, style, dt);
    return;
  }
  // Grabbed by the neck, a brawler grabs back: the mutual tie, trading.
  if (style.attacks.collarTie && !fighter.clinch && !fighter.punch && opponent.clinch?.target === fighter.id && world.random() < AI.tieBackPerSecond * dt) perform(world, fighter, 'collarTie');
  // Facing a gun at a distance, standing off is death: close in, weaving,
  // and charge when near enough.
  // (A man in the ranks keeps his place under their shooting: no charge.)
  const facingGun = !gun && !fighter.slot && opponent.weapon?.held && opponent.weapon.spec.ranged && !opponent.weapon.spent && opponent.state === 'up';
  if (facingGun && distance > AI.gunRush.within) {
    fighter.move = 1;
    // Flat out all the way in: every stride slower is another shot.
    fighter.running = true;
    fighter.strafe = Math.sin(world.time * AI.gunRush.weave + fighter.id) * 0.8;
    if (!fighter.punch && !fighter.rush && distance < AI.gunRush.chargeFrom && world.random() < AI.gunRush.chargePerSecond * dt) perform(world, fighter, 'rush');
    return;
  }
  // A man who charges (`inputs.charging`, a raider): from well out, he comes on at a run.
  const charging = fighter.body.inputs.charging ?? 1;
  if (charging > 1 && !fighter.slot && !fighter.clinch && !levelled && distance > reachOf(fighter) + AI.charging.runFrom) {
    fighter.move = 1;
    fighter.running = true;
    fighter.strafe = 0;
    return;
  }
  // A display at his man (a style's `display`, physics/display.js): the strut side-on or the chest-beat, standing off, before the charge.
  if (fighter.display) {
    displayMoves(world, fighter, opponent);
    return;
  }
  if (style.display && !fighter.slot && showOff(world, fighter, opponent, style.display, distance, dt)) return;
  const spacing = teamSpacing(world, fighter, opponent);
  fighter.strafe = spacing.strafe;
  // In a gang, wait my turn: only the nearest few take him on.
  const waiting = !avenging && waitingTurn(world, fighter, opponent);
  if (waiting && random() < AI.refocusRate * dt) fighter.focus = undefined;
  const kicker = (style.attacks.roundhouse ?? 0) + (style.attacks.teep ?? 0) > 0.15;
  // Spells of pressure: for a few seconds the fighter works inside.
  fighter.aiPressure = Math.max(0, (fighter.aiPressure ?? 0) - dt);
  if (fighter.aiPressure === 0 && random() < (style.pressure ?? 0) * plan.pressure * AI.pressureSpellsPerShare * dt) fighter.aiPressure = AI.pressureSeconds;
  const inside = fighter.aiPressure > 0;
  const reach = reachOf(fighter);
  // At the half-sword (keepHalfSword): close in, at the short point's reach.
  const half = keepHalfSword(world, fighter, opponent, distance);
  const halfRange = half ? (moveRange(MOVES[half], fighter.body, fighter.weapon.spec) + opponent.body.lengths.headRadius) * AI.halfSword.closeShare : null;
  const striking = half ? halfRange : inside ? reach * 0.75 : reach + opponent.body.lengths.headRadius + AI.rangeExtra + plan.range + (kicker ? AI.kickerExtra : 0);
  // Waiting his turn (AI.attackRing): outside his own reach of him and his man's of him, still and facing him (only his
  // elbow room moves him: keepElbowRoom), ready to step in.
  const range = waiting ? Math.max(striking, reachOf(opponent) + fighter.body.lengths.headRadius + AI.rangeExtra) + AI.waitingDistance : striking;
  if (waiting) {
    fighter.strafe = 0;
    fighter.waitingAt = world.time;
  }
  // His own cadence: spells of moving and of working, in bursts; against a
  // longer reach or a blade, held off out of reach between surges.
  // A machine that knows no fear (`courage` 1) in plate no edge can cut (`cutProof`) walks in under the longer weapon.
  const fearless = (fighter.body.gear.courage >= 1 && fighter.body.gear.cutProof) || relentless(fighter);
  const wary = !waiting && !fighter.clinch && !fearless && outreached(fighter, opponent);
  const cadence = cadenceOf(world, fighter, style, plan, nerve);
  if (pressing && !paced) {
    cadence.work *= AI.press.work;
    cadence.move *= AI.press.move;
  }
  let mayAttack = true;
  // At grips: in his range, in a clinch, or a blow of his out (AI.hesitation: his comrades follow him in).
  if (fighter.clinch || fighter.punch || distance <= range + AI.rangeSlack) fighter.contactAt = world.time;
  if (fighter.clinch && style.clinchDrive) fighter.move = 1;
  // Short of contact and stalled (AI.hesitation): his feet are holdShort's (a blow only if his man walks onto it).
  else if (!waiting && !fighter.clinch && holdShort(world, fighter, opponent, distance, range, dt)) mayAttack = true;
  else if (waiting || fighter.clinch) {
    if (distance > range + AI.rangeSlack) fighter.move = 1;
    else if (distance < range - AI.rangeSlack * 2 && !fighter.clinch) fighter.move = -0.7;
    else fighter.move *= Math.exp(-dt * 4);
  } else if (!fighter.defence || (fighter.defence.name !== 'stepBack' && fighter.defence.name !== 'sidestep')) {
    mayAttack = cadenceStep(world, fighter, opponent, { distance, range, wary, cadence, dt, pressing: pressing && spacing.kickRoom });
  }
  // A comrade at his chest between him and his man: he leans in on his back and drives him on (AI.crowd leanWithin; the
  // force goes through the man before him: physics/press.js), not round him.
  if (spacing.leanOn && !fighter.clinch) {
    fighter.leaning = world.time;
    fighter.move = 1;
    fighter.strafe = 0;
  }
  // His man inside his long weapon's head: room first, then the point (AI.pointRoom). A relentless man makes none: he strikes from where he stands.
  // His man inside his long weapon's head: his hands up the shaft for a short point (AI.chokeUp).
  chokeUp(fighter, opponent, distance);
  const cramped = relentless(fighter) ? false : makeRoom(world, fighter, opponent);
  // Relentless: never a step back, and out from a wall at his back (AI.relentless).
  if (relentless(fighter)) pressOn(world, fighter, opponent);

  // A shot at his legs, seen a reaction's time after it starts: a blow down into the head that comes in (shotCounter).
  if (opponent.rush?.shoot === fighter.id && !opponent.rush.met && opponent.rush.t >= reactionTime(fighter)) shotCounter(world, fighter, opponent, style, random);
  // React to a strike once it can be seen coming: after a reaction time
  // that training shortens, and only if not busy throwing one.
  // In a crowd, the strike to answer is whichever is coming at me.
  // Only a blow aimed at him: one at a team-mate is not his to answer.
  // A man in a helm bolted to his breast sees only through its slit (sightAngle): a blow from outside it comes unseen.
  // In the saddle he answers only a blow from before him (physics.js inRiderArc): one from behind or square beside him he never meets.
  const striker = world.fighters.find((other) => hostile(other, fighter) && other.punch?.target === fighter.id && (!fighter.body.gear.headLocked || inSight(fighter, other)) && inRiderArc(fighter, point(other.x, P.pelvis)));
  const incoming = striker?.punch;
  if (incoming && fighter.seenPunch !== incoming) {
    fighter.seenPunch = incoming;
    fighter.reactAt = reactionTime(fighter) + (random() - 0.5) * 2 * AI.reactionJitter + (style.reactionSlow ?? 0) + WORLD.daze.reaction * dazedShare(fighter) + (incoming.spec.art ? AI.art.readLate : 0);
    fighter.reacted = false;
  }
  // Seen from when it starts to move, loading included; not while committed.
  // (A couched point carried in at a run: from when it comes within couchedWatch of him.)
  let seenFor = incoming?.age ?? incoming?.t;
  // A couched point levelled at him and coming: he does not walk onto it (AI.offLine).
  if (incoming?.spec.couched && !fighter.defence && fighter.move > 0) fighter.move = 0;
  if (incoming?.spec.couched) {
    if (incoming.watchedFrom === undefined && (incoming.driven || couchedGap(world, striker, incoming) <= AI.couchedWatch)) incoming.watchedFrom = incoming.age;
    seenFor = incoming.watchedFrom === undefined ? 0 : incoming.age - incoming.watchedFrom;
  }
  // His guard held up (keepGuard) is his answer: it goes to meet the blow as well as he reads it.
  // (Not against a blow that would beat through it: he lets it go and steps out of the way, below.)
  // (Nor against one his guard would mostly let through, physics.js guardOverrun: AI.guardFails.)
  if (incoming && !fighter.reacted && fighter.guardHeld && !undeflectable(striker, fighter) && guardOverrun(striker, fighter) < AI.guardFails) {
    fighter.reacted = true;
    // (Re-timed to this blow by a man who reads it, fresh again: parrykeen.js timedParryAt `held`, AI.guardIntent.)
    const beatAt = (fighter.defence?.name === 'weaponBlock' || (!fighter.defence && blockFor(fighter) === 'weaponBlock')) && !fighter.punch ? timedParryAt(world, fighter, incoming, random, { held: true }) : null;
    if (beatAt !== null) fighter.aiBeat = { at: beatAt, punch: incoming, striker };
  }
  // A blow seen coming: a trained man does not strike into it, and breaks off his own if it is coming home first (AI.breakOff).
  const waits = incoming && seenFor >= fighter.reactAt && waitsOut(fighter, striker, incoming, random);
  if (waits && fighter.punch) breakOff(fighter, incoming);
  if (incoming && !fighter.reacted && !fighter.punch && !(fighter.committed > 0) && seenFor >= fighter.reactAt) {
    fighter.reacted = true;
    // Reeling from a blow, he is slow to cover up.
    // Flinching from a near miss (physics/suppression.js): his guard comes up the less, at its start most.
    const reeling = staggerShare(fighter, WORLD.stagger.defend) * (1 - NEAR_MISS.defend * flinchShare(fighter));
    // A round kick at his legs or his body, seen in time: a man trained to it lifts his lead shin into its line (the check).
    if (checksKick(fighter, style, incoming, reeling, random)) {
      perform(world, fighter, 'check', { from: striker.id });
      return;
    }
    // A heavy blow is watched for, and got out of the way of, more than a light one.
    const heavy = 1 + AI.evadeHeavy.defend * heaviness(striker, incoming, fighter);
    // An enemy's wolf-brush between his eyes and the striker: he sees the blow late (physics/brush.js BRUSH.screen).
    const screen = (world.brushBorne ??= world.fighters.some((man) => man.weapon?.spec.brush)) && brushScreens(world, fighter, striker) ? BRUSH.screen : 1;
    if (random() < Math.min(0.97, style.defendChance * plan.defend * (0.6 + 0.6 * readingOf(fighter)) * reeling * heavy * screen)) {
      // A grappler answers a blow by going under it to his man (AI.grapple): the level change, and in on him (grappleUnder).
      if (grappleUnder(world, fighter, style, random)) return;
      let { name, side } = chooseDefence(fighter, striker, style, incoming, random);
      // Closing on a heavy blow too fast to stop: under it, rolling (AI.diveRoll).
      if (diveUnder(world, fighter, striker, incoming, side, random)) return;
      // Two blades: meet it with one and cut with the other.
      if (style.riposte && fighter.offWeapon?.held && riposte(world, fighter, striker, style, distance)) return;
      // A trained man answers with his guard, held up through the blows that follow, as often as he is trained to read them
      // (WORLD.guardRead, keepGuard); a long point he still gets off the line of (AI.offLine).
      // (Short of wind he does not put it up: WORLD.guardHeld willFrom; a thrust is the harder to meet: WORLD.guardRead.thrust.)
      const will = Math.max(0, Math.min(1, (fighter.stamina - WORLD.guardHeld.willFrom) / (WORLD.guardHeld.willFull - WORLD.guardHeld.willFrom)));
      // (And the less the more of the blow his block would let through: a guard that will fail is not what he answers with.)
      // (And the more readily the better his blade parries, unless it is a shield he puts up: parrykeen.js parryWilling.)
      const willing = fighter.shield ? 1 : parryWilling(fighter);
      // (And as much as the blow would do to him: one his own kit turns he takes on it and keeps his breath, guardWorth.)
      const guards = !longPoint(striker, incoming) && random() < WORLD.guardRead.chance.most * guardWill(fighter) * (incoming.spec.art ? AI.art.guardRead : 1) * will * (incoming.spec.mode === 'thrust' ? WORLD.guardRead.thrust.chance : 1) * (1 - guardOverrun(striker, fighter)) * willing * guardWorth(fighter, striker, incoming);
      if (guards) name = blockFor(fighter);
      // (His style's own block too, only as much as the blow is worth meeting: a man in plate lets it come onto the steel and
      // keeps his breath and his hands for his own blow, AI.guardIntent.)
      else if (HAND_BLOCKS.has(name) && random() >= guardWorth(fighter, striker, incoming)) name = null;
      // A blade coming is got away from, not blocked with an arm.
      else if (incoming.spec.path === 'blade' && wary && name !== 'sidestep' && !longPoint(striker, incoming) && random() < AI.blade.stepBackChance) name = 'stepBack';
      // A relentless man gives no ground to a blow: his guard meets it.
      if (relentless(fighter) && name === 'stepBack') name = blockFor(fighter);
      if (name) perform(world, fighter, name, { side, from: striker.id, held: guards });
      if (guards) {
        fighter.guardHeld = true;
        // An afraid man keeps his guard up the longer after the blows stop, a confident one drops it sooner to go in (plan.defend over his style's).
        // (A novice holds it up long after, a master lets it down to re-time it to the next: AI.guardIntent linger.)
        fighter.guardLinger = byReading(fighter, AI.guardIntent.linger) * plan.defend / Math.max(1e-6, basePlan.defend);
        fighter.guardUntil = world.time + fighter.guardLinger;
      }
      // A trained man may time the beat of his blade on the blow, a deflect if he judges it (parrykeen.js timedParryAt).
      const beatAt = name === 'weaponBlock' ? timedParryAt(world, fighter, incoming, random) : null;
      if (beatAt !== null) fighter.aiBeat = { at: beatAt, punch: incoming, striker };
      // Slip and fire back: the counter comes while the attacker's hand is out.
      if ((name === 'slip' || name === 'roll') && random() < Math.min(0.9, (style.counter ?? 0) + plan.counter)) {
        fighter.cooldown = Math.min(fighter.cooldown, 0.12);
        fighter.aiCombo = null;
      }
    }
  }

  // Dazed: he covers up, gives ground a little, and holds his own blows back, the more the more dazed.
  const dazed = dazedShare(fighter);
  if (dazed > 0) {
    if (!fighter.defence && !fighter.punch) perform(world, fighter, 'guard');
    fighter.move *= 1 - 0.5 * dazed;
    if (fighter.cooldown < 0.05 && random() < dazed) fighter.cooldown = 0.3;
  }
  if (fighter.punch || fighter.rush || !mayAttack || waits) return;
  // Never through a team-mate, and not while waiting a turn.
  if (spacing.blocked || waiting) {
    fighter.aiCombo = null;
    return;
  }
  // The rest of a combination follows as soon as the last hand is back.
  if (fighter.aiCombo?.length) {
    if (cramped && strikesWithHead(fighter.aiCombo[0])) return;
    if (swingFouled(world, fighter, MOVES[fighter.aiCombo[0]], opponent) || strikeFouled(world, fighter, MOVES[fighter.aiCombo[0]], opponent)) {
      fighter.aiCombo = null;
      return;
    }
    const next = fighter.aiCombo.shift();
    fighter.aiComboStep += 1;
    if (!throwPunch(world, fighter, next, fighter.aiComboZone)) fighter.aiCombo = null;
    else {
      plantNearPoint(fighter, opponent);
      if (!fighter.aiCombo.length) fighter.cooldown = nextGap(world, fighter, style, plan, cadence);
    }
    return;
  }
  fighter.aiComboStep = 0;
  // Pressing (AI.press): his man's blow missed and coming back, or a heavy one he is committed to: struck into, once for each.
  // (Seen a reaction's time after it turns back, as any blow is seen: AI.reactionSeconds, less for the trained.)
  const seenBack = reactionTime(fighter);
  const whiff = opponent.punch && !opponent.punch.landed && opponent.punch.t > opponent.punch.spec.extendUntil + seenBack ? opponent.punch : null;
  // (And his man in the air over a body on the floor, physics/stepover.js: he can neither strike nor guard until he is down.)
  const opened = whiff ?? (opponent.committed > 0 ? opponent.punch : null) ?? (opponent.jump?.over !== undefined ? opponent.jump : null);
  if (pressing && spacing.kickRoom && opened && fighter.aiPunished !== opened) {
    fighter.aiPunished = opened;
    fighter.cooldown = Math.min(fighter.cooldown, AI.press.punish);
  }
  // His man coming in on his longer point: met on it (AI.stopThrust).
  if (!half && stopThrust(world, fighter, opponent, { style, plan, cadence, distance, cramped })) return;
  if (fighter.cooldown > 0) return;
  // (At the half-sword: not till his left hand has the blade, physics.js updateWeapon.)
  if (half && !halfGripTaken(fighter.weapon)) return;
  // Choose among the moves that reach from here; in the clinch, knees.
  // (Pressing, timed to where the two of them will be when it is out: the speed they close at over its reach, AI.press timing.)
  // (Not with a comrade at his shoulder or ahead, AI.kickClearance: in a press of men he strikes from where he stands, and
  // jumps at no opening past them: the meeting, the chase and the punishing are for open ground too.)
  const reachOut = pressing && spacing.kickRoom;
  const closing = reachOut ? closingSpeed(fighter, opponent, distance) : 0;
  const timed = closing > AI.press.timedFrom && !paced ? closing * AI.press.timing : 0;
  const choices = {};
  let fitSeen = null;
  const fitOf = {};
  for (const [name, weight] of Object.entries(half ? { [half]: 1, ...(MOVES.mordschlag ? { mordschlag: AI.halfSword.murder } : {}) } : style.attacks)) {
    const spec = MOVES[name];
    if (fighter.clinch) {
      if (name === 'knee' && spacing.kickRoom) choices[name] = 1;
      continue;
    }
    if (spec.kind === 'rush') {
      // A charge is its own decision, not a fallback when nothing else reaches.
      // (From as far as the style charges from, `chargeFrom` m past its range: a silverback's charge comes from well out, once it
      // has displayed at him, within its display's `charge` s: the display is the warning, the charge what follows it.)
      const warned = !style.display || world.time - (fighter.displayAt ?? -Infinity) < style.display.charge;
      if (distance > range - 0.1 && distance < range + (style.chargeFrom && warned ? style.chargeFrom : 1.2) && random() < weight * AI.rushPerWeight * (1 + 3 * fighter.body.gear.courage) * charging * dt) {
        if (throwPunch(world, fighter, name)) fighter.cooldown = AI.restMin + random() * AI.restRange;
        return;
      }
      continue;
    }
    if (spec.kind === 'shoot') {
      // A shot at the legs from within its reach (physics/grappling.js shootable), the more readily the more his man throws
      // (AI.grapple `whileStriking`: timed under a blow, a shot is not sprawled on).
      if (shootable(fighter, opponent)) choices[name] = weight * (opponent.punch ? AI.grapple.whileStriking : 1);
      continue;
    }
    if (spec.kind === 'clinch') {
      // Held by the neck, a brawler grabs back: the mutual tie.
      const heldByHim = opponent.clinch?.target === fighter.id && spec.hands;
      if (distance < fighter.body.reach * 1.05) choices[name] = weight * (heldByHim ? 12 : 2);
      continue;
    }
    if (!spacing.kickRoom && spec.limb.match(/Foot|Knee/)) continue;
    // (Not with a limb he has lost.)
    if (limbGone(fighter, spec.limb)) continue;
    const blade = spec.path === 'blade' ? bladeFor(fighter, spec) : fighter.weapon;
    const held = blade?.held ? blade.spec : null;
    if (spec.reach === 'weapon' && !held) continue;
    if (cramped && strikesWithHead(name)) continue;
    // A swing whose wind-up would pass through a man beside or behind him cannot be made where he stands (hemmed in a press);
    // no blow goes through a comrade standing between him and his man.
    if (swingFouled(world, fighter, spec, opponent) || strikeFouled(world, fighter, spec, opponent)) continue;
    // (Pressing, a lunging blow is thrown from as far as its step carries him in: AI.press lunge.)
    const reach = moveRange(spec, fighter.body, held) + opponent.body.lengths.headRadius + (reachOut ? lungeReach(spec) + timed * spec.extendUntil : 0);
    // Close-range moves only when close; long ones only when there is room.
    // (As the moment fits it, a move that says what it is for: movefit.js.)
    if (distance <= reach && (spec.reach !== 'leg' || distance > fighter.body.reach * 0.9)) choices[name] = weight * (fitOf[name] = spec.fits ? moveFit(spec, (fitSeen ??= fitSense(fighter, opponent)), distance, reach) : 1);
  }
  // Holding him by the neck with one hand, the other hammers.
  if (fighter.clinch && style.clinchStrikes) {
    const free = (fighter.clinch.hands ?? ['l', 'r']).length < 2;
    if (free) for (const [name, weight] of Object.entries(style.clinchStrikes)) if (!fighter.clinch.hands.includes(MOVES[name].limb[0])) choices[name] = weight;
  }
  const drilled = { ...choices };
  const worth = senseArmour(fighter, opponent, choices);
  let move = pickWeighted(choices, random);
  if (!move) return;
  // Open a combination that starts with a punch that reaches from here (as often as its moves get through his kit).
  let combo = null;
  // (A combination opens as its first move fits the moment: movefit.js.)
  const openerFit = (sequence) => fitOf[sequence.split(' ')[0]] ?? 1;
  const comboWorth = (sequence) => sequence.split(' ').reduce((sum, name) => sum + worth(name), 0) / sequence.split(' ').length;
  const openers = style.combos && !fighter.clinch ? Object.fromEntries(Object.entries(style.combos).filter(([sequence]) => choices[sequence.split(' ')[0]]).map(([sequence, weight]) => [sequence, weight * comboWorth(sequence) * openerFit(sequence)])) : null;
  // (None open from here: tried as ever, and come to nothing.) As often as its moves are worth what he would throw alone (his
  // drilled choice's worth through the kit, senseArmour): kit that turns all his blows alike does not stop him combining them.
  const strikes = Object.keys(drilled).filter((name) => MOVES[name]?.kind === 'strike');
  const drilledWeight = strikes.reduce((sum, name) => sum + drilled[name], 0);
  const alone = drilledWeight > 0 ? strikes.reduce((sum, name) => sum + drilled[name] * worth(name), 0) / drilledWeight : 1;
  const comboOdds = openers && Object.keys(openers).length ? Math.min(1, Math.max(...Object.keys(openers).map(comboWorth)) / Math.max(1e-6, alone)) : 1;
  if (openers && random() < (style.comboChance ?? 0) * comboOdds) {
    const sequence = pickWeighted(openers, random);
    if (sequence) [move, ...combo] = sequence.split(' ');
  }
  // Now and then, one big shot instead: a power strike loaded up and thrown alone.
  const finishing = opponent.hurt > 0 || opponent.stagger > 0;
  const heavy = !fighter.clinch && !half && random() < plan.heavy + (finishing ? AI.finishingHeavy : 0);
  if (heavy) {
    combo = null;
    if (move === 'jab' && choices.cross) move = 'cross';
    if (move === 'teep' && choices.roundhouse) move = 'roundhouse';
  }
  const spec = MOVES[move];
  const zone = spec.zones ? aimZone(fighter, opponent, spec, random) : null;
  if (throwPunch(world, fighter, move, zone, { heavy, gap: aimsForGap(fighter, opponent, spec, zone, random) })) {
    plantNearPoint(fighter, opponent);
    fighter.aiCombo = combo;
    fighter.aiComboZone = zone;
    fighter.cooldown = combo ? 0 : nextGap(world, fighter, style, plan, cadence);
  }
}

/**
 * Point in line (AI.stopThrust): his weapon the longer, his man coming in on him fast, a thrust of its head thrown to meet
 * him where the point will be when it is out. Returns whether it was thrown.
 */
function stopThrust(world, fighter, opponent, { style, plan, cadence, distance, cramped }) {
  const spec = AI.stopThrust;
  if (cramped || fighter.clinch || fighter.stamina < spec.wind || opponent.state !== 'up' || !fighter.weapon?.held) return false;
  if (reachOf(fighter) - reachOf(opponent) <= AI.blade.outreachedBy) return false;
  const closing = closingSpeed(fighter, opponent, distance);
  if (closing < spec.closing) return false;
  const weapon = fighter.weapon.spec;
  const near = pointRoomOf(fighter, opponent) ?? 0;
  let best = null;
  for (const [name, weight] of Object.entries(style.attacks)) {
    const move = MOVES[name];
    if (move?.mode !== 'thrust' || move.reach !== 'weapon' || move.path !== 'blade' || limbGone(fighter, move.limb)) continue;
    const reach = moveRange(move, fighter.body, weapon) + opponent.body.lengths.headRadius + lungeReach(move);
    const meets = distance - closing * move.extendUntil;
    if (meets < near || meets > reach) continue;
    if (swingFouled(world, fighter, move, opponent) || strikeFouled(world, fighter, move, opponent)) continue;
    if (!best || weight > best.weight) best = { name, weight, move };
  }
  if (!best) return false;
  // (Read in time or not, once for each time he comes in.)
  if (!fighter.aiStop || world.time - fighter.aiStop.seen > spec.memory) fighter.aiStop = { met: world.random() < readingOf(fighter) * spec.read };
  fighter.aiStop.seen = world.time;
  if (!fighter.aiStop.met) return false;
  const zone = best.move.zones ? aimZone(fighter, opponent, best.move, world.random) : null;
  if (!throwPunch(world, fighter, best.name, zone, { gap: aimsForGap(fighter, opponent, best.move, zone, world.random) })) return false;
  plantNearPoint(fighter, opponent);
  fighter.aiCombo = null;
  fighter.aiStop.met = false;
  fighter.cooldown = nextGap(world, fighter, style, plan, cadence);
  return true;
}

/** How fast (m/s) the two close on each other, hips to hips (0 when they part). */
function closingSpeed(fighter, opponent, distance) {
  const to = [opponent.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], opponent.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]];
  const mine = fighter.rootVelocity ?? [0, 0];
  const his = opponent.rootVelocity ?? [0, 0];
  return Math.max(0, ((mine[0] - his[0]) * to[0] + (mine[1] - his[1]) * to[1]) / Math.max(1e-6, distance));
}

/** How far (m) a blow's lunge carries him in while it comes out (its step's drive over its reach), the share AI.press.lunge of it. */
const lungeReach = (spec) => (spec.step ?? 0) * Math.max(0, spec.extendUntil - spec.windup + (spec.stepLead ?? 0)) * AI.press.lunge;

/**
 * A parry timed (parrykeen.js timedParryAt): at its moment his wrist is set and his blade beats onto the blow (physics/deflect.js
 * reckons the deflect window from then, `guardSince`), if the blow is still coming and his guard still up with the blade;
 * forgotten otherwise.
 */
function timedBeat(world, fighter) {
  const timed = fighter.aiBeat;
  if (!timed) return;
  // (A held guard gone stale in his arms, its block let down, holdGuard: the beat raises it again, fresh.)
  const raised = fighter.defence?.name === 'weaponBlock' || (fighter.guardHeld && !fighter.defence);
  if (fighter.state !== 'up' || !fighter.guardUp || !raised || timed.striker.punch !== timed.punch) {
    fighter.aiBeat = null;
    return;
  }
  if (world.time < timed.at) return;
  fighter.aiBeat = null;
  fighter.guardSince = world.time;
}

/**
 * His guard held (as the player's on his button: physics.js holdGuard, WORLD.guardHeld): a block he made against a blow kept up
 * through the blows that follow, each met as well as his skill reads it (WORLD.guardRead), paying for it by the second; let down
 * `linger` s after the last blow at him, or when he is off his feet.
 */
function keepGuard(world, fighter) {
  if (!fighter.guardHeld) return;
  const striker = fighter.state === 'up' ? world.fighters.find((other) => hostile(other, fighter) && other.punch?.target === fighter.id) : null;
  // (Kept up after a blow as long as that blow was worth meeting: one his kit turns, not long, guardWorth.)
  if (striker) fighter.guardUntil = world.time + (fighter.guardLinger ?? WORLD.guardRead.linger) * guardWorth(fighter, striker, striker.punch);
  // (Blown, he lets it down: WORLD.guardHeld willFrom.)
  if (fighter.state !== 'up' || !(world.time < fighter.guardUntil) || fighter.stamina < WORLD.guardHeld.willFrom) {
    fighter.guardHeld = false;
    return;
  }
  holdGuard(world, fighter, striker);
}

/**
 * Parry and riposte with two blades (a style's `riposte`): a share of the
 * strikes he answers (`chance`) are met with one blade (weaponBlock: the blade
 * not striking goes across the line, physics weaponIntent) while the other
 * cuts into the opening at once — the katana's cut while the wakizashi takes
 * his blade, or the wakizashi's thrust while the katana does. Only a riposte
 * that reaches him from here. Returns whether he answered so.
 */
function riposte(world, fighter, striker, style, distance) {
  const random = world.random;
  const answer = style.riposte;
  if (random() >= answer.chance) return false;
  const choices = {};
  for (const [name, weight] of Object.entries(answer.moves)) {
    const spec = MOVES[name];
    const blade = bladeFor(fighter, spec);
    if (blade?.held && distance <= moveRange(spec, fighter.body, blade.spec) + striker.body.lengths.headRadius) choices[name] = weight;
  }
  senseArmour(fighter, striker, choices);
  const move = pickWeighted(choices, random);
  if (!move) return false;
  perform(world, fighter, 'weaponBlock', { from: striker.id });
  const spec = MOVES[move];
  const zone = aimZone(fighter, striker, spec, random);
  if (throwPunch(world, fighter, move, zone, { riposte: true, gap: aimsForGap(fighter, striker, spec, zone, random) })) {
    fighter.stats.ripostes = (fighter.stats.ripostes ?? 0) + 1;
    fighter.aiCombo = null;
  }
  return true;
}

// Where a zone a move is aimed at strikes him, for his kit (protectionAt): the legs by a thigh; the throat (under the chin) as
// the head's lower edge, where a closed helm's gap is the neck; the armpit as the trunk's; the sights (the eyes) as the head's.
const ZONE_PART = { head: 'head', body: 'trunk', legs: 'lThigh', throat: 'head', armpit: 'trunk', sights: 'head', groin: 'trunk', thigh: 'lThigh' };

/** How far this man reads another's kit (AI.armourSense): 0 untrained, 1 an elite. */
export function armourSense(fighter) {
  const { from, full } = AI.armourSense;
  return Math.min(1, Math.max(0, ((fighter.body.skill ?? 0.5) - from) / (full - from)));
}

/**
 * The share of a move's harm that gets through `defender`'s kit at `zone`, against what the same blow does to a bare man
 * (physics registerWeaponImpact, in expectation): its weapon's harm mix for the move's mode (a blow with no weapon: all
 * blunt) against the protection there as the physics meets it, and an edge or point put into a gap in rigid armour as
 * often as this man finds one (physics/gaps.js expectedGap: as often as such blows land where there is one, × his
 * technique and skill), meeting only what is under it (blowThrough).
 */
export function harmThrough(attacker, defender, spec, zone = 'body', { laid = false } = {}) {
  const gear = defender.body?.gear;
  if (!gear?.protection) return 1;
  const armed = spec.path === 'blade' || spec.reach === 'weapon';
  const weapon = armed ? (spec.path === 'blade' ? bladeFor(attacker, spec) : attacker.weapon) : null;
  const wspec = weapon?.held ? weapon.spec : null;
  // (A blow with the hilt, moves.js `hilt`: all blunt, the mordhau's cross driving through as a hammer's face, physics/arts.js.)
  const table = wspec && spec.hilt ? hiltMix() : wspec ? (wspec.harm[spec.mode] ?? wspec.harm.swing ?? { blunt: 1 }) : { blunt: 1 };
  const crush = spec.hilt === 'cross' ? hiltCrush() : spec.hilt ? 0 : wspec?.crush ?? 0;
  const mix = { blunt: table.blunt ?? 0, cut: table.cut ?? 0, pierce: table.pierce ?? 0 };
  const total = mix.blunt + mix.cut + mix.pierce;
  if (total <= 0) return 1;
  const part = ZONE_PART[zone] ?? 'trunk';
  const covered = protectionAt(gear, part);
  const rigid = rigidAt(covered, gear) && mix.cut + mix.pierce > 0.2;
  // (A point laid in by a hand on the blade, `placed` (the half-sword's), at a gap's own place (the throat, the armpit, the
  // sights: BLADES.gaps.marks): found as often as it is placed there, physics.js registerWeaponImpact, not as often as a point
  // thrown at the part lands in a gap.)
  // (`laid`: a thrown point laid for where the armour parts at that zone, aimsForGap, BLADES.gaps.aimFor: met at its mark.)
  const mark = spec.placed !== undefined ? zone : laid && spec.mode === 'thrust' ? BLADES.gaps.aimFor[zone] : null;
  const marked = rigid && mark ? markGap(gear, mark) : null;
  const open = marked && BLADES.gaps.zones[marked].open;
  const gap = marked ? { found: open ? gapChance(gear, marked, spec.mode) : spec.placed ?? gapChance(gear, marked, spec.mode), under: gapUnder(gear, marked, covered), met: Boolean(open) } : rigid ? expectedGap(gear, part, spec.mode, covered) : { found: 0, under: covered };
  const found = Math.min(1, gap.met ? gap.found : gap.found * attacker.body.technique * (0.5 + (attacker.body.skill ?? 0.5)));
  const joules = AI.armourSense.joules[spec.mode === 'thrust' ? 'thrust' : 'swing'];
  const width = wspec ? pointWidthOf(wspec) : null;
  const met = (on) => blowThrough(mix, on, crush, joules, width);
  return ((1 - found) * met(covered) + (found > 0 ? found * met(gap.under) : 0)) / total;
}

// (The armour's draws a blow meets, physics registerWeaponImpact `edgeDraw`, `pointDraw`: its expectation over them.)
const ARMOUR_DRAWS = [1 / 6, 1 / 2, 5 / 6];

/**
 * What of a blow of `joules` and harm `mix` (a weapon's, weapons.js `harm`) gets past protection `on`, in the mix's own units,
 * as physics registerWeaponImpact reckons it: an edge cuts only with what it brings past the armour's proof (EDGE_PROOF, and
 * then its 1 − cut share), a point only past its puncture (PUNCTURE, pointThrough, its width as it opens the armour); an edge
 * or a point the armour stops still lands as a blow, BLADES.stopped of it (an edge only where the armour does not turn it
 * aside: mail, lamellar, cloth, not plate), and the blow through the armour's `blunt` (a heavy head's `crush` driven through).
 * So a sword's cut on lamellar is a blow on it that bruises and stuns, and a hand thrust at a haidate's mail is a shove.
 */
function blowThrough(mix, on, crush, joules, width) {
  let edge = 0;
  let point = 0;
  let stopped = 0;
  for (const draw of ARMOUR_DRAWS) {
    if (mix.cut > 0) {
      const edgeJoules = joules * mix.cut;
      const proof = edgeProofOf(on.cut ?? 0, draw);
      edge += (mix.cut * edgeThrough(on.cut, Math.max(0, edgeJoules - proof))) / edgeJoules;
      if (!on.deflects) stopped += mix.cut * (Math.min(edgeJoules, proof) / edgeJoules) * BLADES.stopped;
    }
    if (mix.pierce > 0) {
      const goes = pointThrough(joules, on.pierce ?? 0, draw, mix.cut > 0 && width ? cuttingWidth(width, on.cut ?? 0) : width ?? undefined);
      point += mix.pierce * goes;
      stopped += mix.pierce * (1 - goes) * BLADES.stopped;
    }
  }
  const blunt = stoppedBlunt(mix.blunt, stopped / ARMOUR_DRAWS.length) * (1 - (on.blunt ?? 0) * (1 - crush));
  return (edge + point) / ARMOUR_DRAWS.length + blunt;
}

/**
 * Whether he lets his weapon fall to wrestle his man (AI.grips): a weapon in hand (not a gun or a bow he is shooting), his man on his
 * feet and near, the best of his blows getting less than `through` of its harm through that man's kit at any place it can be put
 * (harmThrough: plate turns a short sword's edge and point both), and the man easier put down than cut: spent (stamina under
 * `spent`) or on ground that grips him less than `footing` (mud, sludge). Decided over a moment (`rate` a second), not at once. A
 * fresh man in plate on firm ground is fought with the weapon (the half-sword, the hammer), as men-at-arms fought each other.
 */
function goesToGrips(world, fighter, opponent, dt) {
  const spec = AI.grips;
  const weapon = fighter.weapon;
  if (!weapon?.held || weapon.spec.mounted || fighter.mount || fighter.panicked || fighter.clinch || fighter.finisher || opponent.state !== 'up' || opponent.mount) return false;
  if (weapon.spec.shot || (weapon.spec.ranged && !weapon.spent && STYLES[fighter.style]?.ranged)) return false;
  const apart = Math.hypot(opponent.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], opponent.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]);
  if (apart > reachOf(fighter) + reachOf(opponent) + spec.within) return false;
  const unsteady = opponent.stamina < spec.spent || (opponent.mired?.footing ?? 1) < spec.footing;
  return unsteady && bestHarmThrough(fighter, opponent) < spec.through && world.random() < spec.rate * dt;
}

/** The most of its harm any blow of his style (not a shot) gets through his man's kit at any place it can be put (harmThrough). */
export function bestHarmThrough(fighter, opponent) {
  let best = 0;
  for (const name of Object.keys(STYLES[fighter.style]?.attacks ?? {})) {
    const move = MOVES[name];
    if (move?.kind !== 'strike' || move.path === 'aim') continue;
    for (const zone of move.zones ?? ['body']) best = Math.max(best, harmThrough(fighter, opponent, move, zone));
  }
  return best;
}

// The blocks a man makes with his arms or his blade (not a shield's, carried on the arm whatever he wears).
const HAND_BLOCKS = new Set(['guard', 'weaponBlock', 'parry']);

/** His will to meet a blow with his guard, before his kit (AI.guardIntent): `untrained` of it reading nothing, all of it a master. */
function guardWill(fighter) {
  const read = (guardReading(fighter) ?? 0) ** WORLD.guardRead.chance.power;
  return AI.guardIntent.untrained + (1 - AI.guardIntent.untrained) * read;
}

/** A [novice, master] pair at his reading of blows (physics.js guardReading; an untrained man the novice's). */
function byReading(fighter, [novice, master]) {
  return novice + (master - novice) * (guardReading(fighter) ?? 0);
}

/**
 * Whether he waits out a blow seen coming at him rather than strike into it (AI.breakOff): decided once a blow, `chance` × his
 * reading of blows ^ `power` × what it would do to him through his kit (guardWorth). A master reads the exchange and does not
 * trade, an armoured man trades on his harness, an untrained man throws and hopes. Only while it is still going out: one
 * coming back, missed, is his opening (AI.press).
 */
function waitsOut(fighter, striker, incoming, random) {
  if ((incoming.age ?? incoming.t) >= incoming.spec.extendUntil || incoming.landed) return false;
  if (fighter.waitsFor?.punch !== incoming) {
    const spec = AI.breakOff;
    const read = guardReading(fighter) ?? 0;
    // (And how far off he reckons when it comes home: breakOff.)
    const misjudged = (spec.error[0] + (spec.error[1] - spec.error[0]) * read) * (2 * random() - 1);
    fighter.waitsFor = { punch: incoming, misjudged, waits: read > 0 && random() < spec.chance * read ** spec.power * guardWorth(fighter, striker, incoming) };
  }
  return fighter.waitsFor.waits;
}

/**
 * Breaking off his blow (AI.breakOff): his own stroke going and the other's reckoned home before it (each `meet` of its
 * extension from now, misjudged by up to `error` s by his reading), or his own coming back from its reach (a miss, a blow
 * turned), he stops his and meets the other's (his blow gone, the answer to a blow runs: ai.js think). Not a blow he is
 * committed to (a heavy one), nor a shot.
 */
function breakOff(fighter, incoming) {
  const own = fighter.punch;
  if (own.heavy || own.spec.path === 'aim' || own.spec.kind !== 'strike') return;
  const home = (punch) => AI.breakOff.meet * punch.spec.extendUntil - (punch.age ?? punch.t);
  // (His own past its reach and coming back: the way back is to his guard, and it goes there now.)
  const back = (own.age ?? own.t) >= own.spec.extendUntil;
  if (!back && home(incoming) + fighter.waitsFor.misjudged >= home(own)) return;
  fighter.punch = null;
  fighter.aiCombo = null;
}

/**
 * What putting his guard up against a blow is worth to him (1: all it ever was): as much as the blow would get through his
 * own kit where it is coming (harmThrough), to AI.guardIntent's power, felt by every man in his own harness. The guard held
 * costs breath by the second (WORLD.guardHeld); a man in armour takes on his harness the blows it turns, as men-at-arms did,
 * and keeps his breath for his own (a skilled knight who met every cut with his blade was spent first and wrestled down,
 * 2026-12-01); a bare man has nothing else between him and the edge.
 */
function guardWorth(fighter, striker, incoming) {
  if (!fighter.body.gear?.protection) return 1;
  return harmThrough(striker, fighter, incoming.spec, incoming.zone ?? 'body') ** AI.guardIntent.power;
}

/**
 * What reading the kit does to a choice he was drilled to make (AI.armourSense): a blow (or a place to put it) that gets
 * plainly less through this man's kit than his drilled choices do on the whole (`mean`, their drilled mix) is made the less
 * (its share of that mean, to his sense's power); one that gets as much or more stays as drilled. The drill already weighs
 * what the reckoning of armour cannot (a cut brings two or three times a thrust's joules, lands more surely, opens the next
 * blow): reading the kit drops the blows that fail on it, it does not chase the one the reckoning rates best (a samurai who
 * did, all thrusts at the thigh, fought worse than one who read nothing, 2026-12-01).
 */
function sensedWorth(through, mean, power) {
  return power > 0 ? Math.min(1, through / Math.max(1e-6, mean)) ** power : 1;
}

/** The places a move is aimed at (aimZone) and the weight of each: its drilled shares, then his reading of the kit. */
function zoneWeights(fighter, opponent, spec, power) {
  const zones = spec.zones ?? ['body'];
  const thigh = zones.length > 2 && zones[2] === 'legs' ? AI.thighShare : 0;
  const base = [(1 - thigh) * (1 - AI.bodyShotShare), (1 - thigh) * AI.bodyShotShare, thigh];
  const drilled = zones.length === 1 ? [1] : zones.slice(0, 3).map((zone, index) => base[index] ?? 0);
  if (!(power > 0) || !opponent?.body?.gear) return { zones, weights: drilled, through: null };
  const through = drilled.map((weight, index) => harmThrough(fighter, opponent, spec, zones[index]));
  const total = drilled.reduce((sum, weight) => sum + weight, 0);
  const mean = drilled.reduce((sum, weight, index) => sum + weight * through[index], 0) / Math.max(1e-6, total);
  return { zones, weights: drilled.map((weight, index) => weight * sensedWorth(through[index], mean, power)), through };
}

/**
 * Weights the moves he might make (`choices`, in place) by how much of each gets through the kit of the man in front of him,
 * as far as he reads it (AI.armourSense, sensedWorth: each where he would put it, zoneWeights, against his drilled mix of
 * them). Returns each move's worth (1 for all when he reads nothing, or nothing falls short).
 */
export function senseArmour(fighter, opponent, choices) {
  const power = AI.armourSense.power * armourSense(fighter);
  if (power <= 0 || !opponent?.body?.gear) return () => 1;
  // (A grab or a charge harms nothing itself: left as it was.)
  const strike = (name) => MOVES[name]?.kind === 'strike';
  const aimed = (name) => {
    const { weights, through } = zoneWeights(fighter, opponent, MOVES[name], power);
    const total = weights.reduce((sum, weight) => sum + weight, 0);
    return weights.reduce((sum, weight, index) => sum + weight * through[index], 0) / Math.max(1e-6, total);
  };
  const strikes = Object.keys(choices).filter(strike);
  const through = Object.fromEntries(strikes.map((name) => [name, aimed(name)]));
  const total = strikes.reduce((sum, name) => sum + choices[name], 0);
  const mean = total > 0 ? strikes.reduce((sum, name) => sum + choices[name] * through[name], 0) / total : 1;
  const worth = (name) => (strike(name) ? sensedWorth(through[name] ?? aimed(name), mean, power) : 1);
  for (const name of strikes) choices[name] *= worth(name);
  return worth;
}

/**
 * The zone a move is aimed at: its first, or its second `AI.bodyShotShare` of the time (a move's two places), and a
 * weapon thrust's third, the thigh (moves.js: a thrust laid at the body laid lower), `AI.thighShare` of the time; a place
 * that gets plainly less through his kit than the others made the less, as far as the striker reads it (zoneWeights).
 */
function aimZone(fighter, opponent, spec, random) {
  const zones = spec.zones;
  const power = AI.armourSense.power * armourSense(fighter);
  // (A point laid in by the hand on the blade, `placed`, the half-sword's: put on the mark that is open from where it is,
  // halfMarkWorth, each as much as it gets through there; no drilled shares of head and body.)
  if (spec.placed !== undefined && spec.half && opponent && fighter.weapon?.spec.halfSword) return pickWeighted(Object.fromEntries(zones.map((zone) => [zone, halfMarkWorth(fighter, opponent, spec, zone, power)])), random) ?? zones[0];
  const { weights } = zoneWeights(fighter, opponent, spec, power);
  let pick = random() * weights.reduce((sum, weight) => sum + weight, 0);
  for (let index = 0; index < weights.length; index += 1) {
    pick -= weights[index];
    if (pick < 0) return zones[index];
  }
  return zones[0];
}

/**
 * Whether the half-sword gets more of itself through his man's kit than his ordinary blows (AI.halfSword `gain`): the best of
 * its thrusts at the gaps (harmThrough, its point `placed`) against the best of his style's cuts and thrusts anywhere on him
 * (bestHarmThrough). False with a weapon that has no half-sword grip (weapons.js `halfSword`). The player's art weighs it too
 * (weaponarts.js).
 */
export function halfSwordPays(fighter, opponent) {
  const grip = fighter.weapon?.held ? fighter.weapon.spec.halfSword : null;
  if (!grip || !opponent?.body?.gear) return false;
  // (Of its guards' thrusts at their marks, and the murder-stroke from the same bind: the best.)
  const moves = [...halfGuards(grip).map(([, , name]) => MOVES[name]), MOVES.mordschlag].filter(Boolean);
  const half = Math.max(...moves.map((move) => Math.max(...move.zones.map((zone) => harmThrough(fighter, opponent, move, zone)))));
  return half >= bestHarmThrough(fighter, opponent) * AI.halfSword.gain;
}

/** The half-sword's guards of a grip (weapons.js `halfSword`): [name, guard, thrust], the high and, if it has one, the low. */
function halfGuards(grip) {
  return grip.low ? [['high', grip.guard, grip.move], ['low', grip.low.guard, grip.low.move]] : [['high', grip.guard, grip.move]];
}

/**
 * Whether the line from his point (his blade's tip as `guard` holds it, weapons.js `halfSword`) to his man's mark `zone`
 * (aimPoint) is clear of the man's blade and hands (within AI.halfSword.guard `clear` m of them it is covered): 1 clear,
 * `covered` across it.
 */
function halfLineClear(fighter, opponent, guard, zone) {
  const { clear, covered } = AI.halfSword.guard;
  const hand = toWorld(fighter, vec.scale(guard.hand, fighter.body.heightM));
  const tip = vec.add(hand, vec.scale(yawRotate(vec.normalize(guard.dir), fighter.yaw), fighter.weapon.spec.length));
  const mark = aimPoint(opponent, zone);
  const near = (from, to, room) => {
    const met = closestBetween(tip, mark, from, to);
    return vec.length(vec.sub(met.onFirst, met.onSecond)) < room;
  };
  const his = opponent.weapon?.held ? opponent.weapon : null;
  const blade = his ? near(point(opponent.x, P[`${his.main}Hand`]), his.tip, clear + his.spec.radius) : false;
  const hands = ['lHand', 'rHand'].some((name) => near(point(opponent.x, P[name]), point(opponent.x, P[name]), clear));
  return blade || hands ? covered : 1;
}

/** What a half-sword thrust (`spec`) at mark `zone` is worth from its own guard (its `from`): harmThrough^power × the line's clearness. */
function halfMarkWorth(fighter, opponent, spec, zone, power = AI.armourSense.power * armourSense(fighter)) {
  const through = power > 0 ? harmThrough(fighter, opponent, spec, zone) ** power : 1;
  return through * halfLineClear(fighter, opponent, spec.from, zone);
}

/**
 * The half-sword's guard he takes against this man (AI.halfSword `guard`): of the grip's guards (halfGuards), the one whose
 * thrust has the best open mark (halfMarkWorth); the guard he is in kept unless another is `keep` × better.
 */
export function halfGuardFor(fighter, opponent, grip, current = 'high') {
  let best = null;
  let mine = 0;
  for (const [name, , move] of halfGuards(grip)) {
    const spec = MOVES[move];
    const worth = Math.max(...spec.zones.map((zone) => halfMarkWorth(fighter, opponent, spec, zone)));
    if (name === current) mine = worth;
    if (!best || worth > best.worth) best = { name, worth };
  }
  return best && best.name !== current && best.worth > mine * AI.halfSword.guard.keep ? best.name : current;
}

/**
 * Who had the stronger of a clash of two strokes (physics.js clashWeapons `struck`, `along`: where each blade was met, m out
 * from its hands): the other man's lever over this man's (> 1: this man met nearer his hands, the strong of his blade on
 * the other's weak). Null when he was not in it.
 */
function clashStrength(event, id) {
  if (!event.along || (event.fighter !== id && event.other !== id)) return null;
  const [first, second] = event.along;
  const [mine, his] = event.fighter === id ? [first, second] : [second, first];
  return his / Math.max(1e-3, mine);
}

/** How long (s) his man is out of line now: reeling (a deflect), broken open, or his parried stroke still coming back. */
export function outOfLine(man) {
  const stroke = man.punch;
  const coming = stroke?.stopped ? Math.max(0, stroke.spec.duration - stroke.t) : 0;
  return Math.max(man.stagger ?? 0, man.brokenOpen ?? 0, coming);
}

/** Whether his off hand has his weapon at the half-sword (physics.js updateWeapon `gripAlong`, held two-handed there). */
function halfGripTaken(weapon) {
  return Boolean(weapon?.held && weapon.half && weapon.twoHanded && weapon.gripAlong === offHandAlong(weapon.spec, true));
}

/**
 * Whether he goes to (or stays at) the half-sword against this man (AI.halfSword): a bind of his just won (`aiBind`, chooseFocus)
 * weighed once, at his man still out of line long enough to change the grip, near, in kit his ordinary blows glance from;
 * kept while his man stays near and binds keep being won. Sets `fighter.halfSword` (physics.js halfGripped: the grip, the
 * guard); returns the half-sword thrust's name, or null.
 */
function keepHalfSword(world, fighter, opponent, distance) {
  const spec = AI.halfSword;
  const grip = fighter.weapon?.held ? fighter.weapon.spec.halfSword : null;
  if (!grip || fighter.mount || fighter.clinch || opponent.state !== 'up') {
    fighter.halfSword = null;
    return null;
  }
  const bind = fighter.aiBind;
  if (bind && !bind.weighed && bind.man === opponent.id) {
    bind.weighed = true;
    // (From a clash his own stroke is coming back too: the time is his man's beyond his own, outOfLine.)
    const time = bind.clash ? (outOfLine(opponent) >= outOfLine(fighter) ? outOfLine(opponent) : 0) : outOfLine(opponent);
    const open = world.time - bind.time <= spec.fresh && time >= spec.change && distance <= reachOf(fighter) + spec.within;
    if (open && halfSwordPays(fighter, opponent)) {
      if (fighter.halfSword?.man === opponent.id) fighter.halfSword.until = world.time + spec.hold;
      else if (world.random() < spec.take * armourSense(fighter)) {
        fighter.halfSword = { man: opponent.id, since: world.time, until: world.time + spec.hold, guard: halfGuardFor(fighter, opponent, grip), from: bind.clash ? 'clash' : 'bind' };
        fighter.aiCombo = null;
        fighter.cooldown = 0;
        world.events.push({ time: world.time, kind: 'halfSword', fighter: fighter.id, defender: opponent.id, effects: ['takes his blade by the middle'] });
      }
    }
  }
  const half = fighter.halfSword;
  if (half && (half.man !== opponent.id || world.time > half.until || distance > reachOf(fighter) + spec.leave)) fighter.halfSword = null;
  if (!fighter.halfSword) return null;
  // (Between his thrusts, the guard whose gap is open, halfGuardFor; the thrust from it.)
  if (!fighter.punch) fighter.halfSword.guard = halfGuardFor(fighter, opponent, grip, fighter.halfSword.guard ?? 'high');
  return fighter.halfSword.guard === 'low' && grip.low ? grip.low.move : grip.move;
}

/**
 * Whether a thrust at `zone` is laid for where his armour parts there (AI.gapAim): only at rigid armour, as he reads it, and
 * only where it pays: a point laid there gets more through (harmThrough `laid`: as often as he finds the opening, what is under
 * it) than one driven at the man. A hand thrust at an armpit backed with mail is stopped there as on the plate.
 */
function aimsForGap(fighter, opponent, spec, zone, random) {
  if (spec?.mode !== 'thrust' || !opponent || !BLADES.gaps.aimFor[zone]) return false;
  const gear = opponent.body.gear;
  const rigid = rigidAt(protectionAt(gear, zone === 'head' ? 'head' : 'trunk'), gear);
  if (!rigid || !(random() < AI.gapAim * armourSense(fighter))) return false;
  return harmThrough(fighter, opponent, spec, zone, { laid: true }) > harmThrough(fighter, opponent, spec, zone);
}

/** Seconds before the next attack: the style's tempo, slower when tired, quicker in the clinch. */
function restAfterAttack(fighter, style, random) {
  const tired = 1.6 - fighter.stamina * 0.6;
  return (AI.restMin + random() * AI.restRange) * tired * (style.tempo ?? 1) * (fighter.clinch ? 0.4 : 1);
}

/** Whether `other` is within what this man can see ahead of him (physics sightAngle). */
function inSight(fighter, other) {
  const facing = yawRotate([1, 0, 0], fighter.yaw);
  const from = vec.sub(point(other.x, P.pelvis), point(fighter.x, P.pelvis));
  const length = Math.hypot(from[0], from[2]) || 1e-6;
  return (facing[0] * from[0] + facing[2] * from[2]) / length >= Math.cos(sightAngle(fighter));
}
