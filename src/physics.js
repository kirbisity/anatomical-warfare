// The fight world: each fighter is a particle skeleton held together by XPBD
// distance constraints and joint limits, driven by muscles modelled as
// spring-dampers whose force is capped by the muscle's strength. Mass gives
// every movement inertia; the cap decides how hard a muscle can fight back.
// A landed punch hands its momentum to the struck part, which flies until
// the fighter's muscles, after a reflex delay, catch it.

import { drawnStyle, ridingInputs } from './loadout.js';
import { BODY, buildBody, P, PARTICLES, SEGMENTS } from './body.js';
import { idleMotion, lifePhases } from './life.js';
import { armHold, fitStance, freshShare, kickCeiling, stanceAbility } from './stancefit.js';
import { blowSide, DEFENCES, MOVES, STYLES, strikeTargets } from './moves.js';
import { factionOf, FACTIONS, gearTraits, glovedFists, HEADGEAR, headgearOptions, helmetNameOf, outfitOf } from './outfits.js';
import { ARMOUR_COVER, COVERED_STUFF, EDGE_TURNS, coverageKnown, coverageOf, coveredShare, mostStuff, piecesAt } from './coverage.js';
import { BLADES, edgeProofOf, edgeThrough, bleedRate, bleedToLose, bulletRegion, SHIELDS, WEAPONS, bladeTargets, contactShare, slerpDir, createWeapon, effectiveMassAt, guardTargets, pointFirst, handShares, harmMix, pointThrough, pointWidthOf, cuttingWidth, freeShaft, PUNCTURE, stoppedBlunt, sliceGain, levelCut, LEAD_GRIP, offHandAlong, behindShield, shieldContact, shieldReach, NET } from './weapons.js';
import { desiredPose, lockedHead, POSE, restArmAngle, restPose, twoBoneIK, unleaned, vec, yawCos, yawRotate, yawSin } from './pose.js';
import { SPACING, WORLD } from './physics/config.js';
import { gapChance, gapExposure, gapsOf, gapUnder, gapZoneAt, hungOff, rigidAt } from './physics/gaps.js';
import { armourSpotAt, armourWornAt, wearArmour, wearWork } from './physics/armourwear.js';
import { limbTwist, shoulderBehindLimit, shoulderRangeOf, swivelIntoRange, trunkAxes, turnAbout, twistExcess } from './joints.js';
import { aimTargets, CYLINDER_LOAD, drawBow, emptied, fire, flyArrows, loadStop, LONG_GUN, MAGAZINE_CHANGE, raisedAim, reload, reloadKind, sightsOn, SUPPORT_GRIP, TUBE_LOAD } from './physics/ranged.js';
import { clinchGrip, countPin, drive, grappleEdge, grapplingOf, holdClinch, holdPin, neckLow, pinnedBy, pinPoints, shootable, shootStep, startPin } from './physics/grappling.js';
import { flyNets } from './physics/net.js';
import { carriedThrowable, flyThrown, stepThrow, throwPose } from './physics/throwable.js';
import { carriedPistol, pistolPose, stepPistol } from './physics/beltpistol.js';
import { createArtillery, stepArtillery } from './physics/artillery.js';
import { climbLadder, createLadders, LADDERS, ladderPose, stepLadders } from './physics/ladders.js';
import { brushKeepsOff, brushTouch, caughtBlade, holdBrushes, pinnedByBrush, tangled } from './physics/brush.js';
import { carryStuck, executionLodges, lodgeBlade, lodgeDepth, skullLeft } from './physics/lodge.js';
import { offHandSide, slidingHandAlong, stepPoleGrip } from './physics/polegrip.js';
import { braceForbids, bracePose, braceTurn, stepBrace } from './physics/setpoint.js';
import { artTurn, beakMix, coiledTwist, hiltCrush, hiltKnob, hiltMix, hookPull, rangeDrive, rangeOff, retreatDrive, strikeSpan, turningMass, turnsWithBlow } from './physics/arts.js';
import { footingOn, lyingLow, partUnder, treadOn } from './physics/footing.js';
import { clearHeight, clearStep, planCrossing, STEPOVER } from './physics/stepover.js';
import { armourHardness, bluntEdge, drivePoint, dullEdge, hackShield, partHardness, shieldHardness, stopIn, strainBlade, strikeShaft } from './physics/wear.js';
import { blockStep, carried, recordContact, setDrive, slopeFall, slopeHold, solvePress } from './physics/press.js';
import { beginRise, restedToRise, riseMargins, riseTarget, standWobble, supportLimit, updateRise } from './physics/rising.js';
import { diveRollTarget, startDiveRoll, updateDiveRoll, wantsDiveRoll } from './physics/diveroll.js';
import { bankOf, cornerPace, cornerShare, cornering, footworkQuickness, gaitArm, gaitPose, halfTrack, limpOf, pushOff, runChange, runLean, runSpeed, stillHead, strideOf, turnRateMost, walkChange } from './physics/gait.js';
import { handsBase, quadBearing, quadPose, quadRunSpeed, quadRush, styledCharge } from './physics/quadruped.js';
import { displayPose, stepDisplay } from './physics/display.js';
import { awayFromEdges, ceilingAt, floorAt, pushOut, solidAt } from './physics/terrain.js';
import { overdraftDepth, drawStamina, overdraws, takeWind, fatigueScale, recoveryShare } from './physics/overdraft.js';
import { climateOf, freshHeat, heatMark, heatRecovery, heatStrength, stepHeat } from './physics/heat.js';
import { frozenToDeath, recoverUnder, stepNausea } from './physics/afflictions.js';
import { bowShotCost, strokeHeft, swingEffort } from './physics/effort.js';
import { bigDeflect, breakOpen, deflecting, deflectsWith, deflectWindow, guardHold, noteGuard } from './physics/deflect.js';
import { gatheredPast, guardCatch, guardShelters } from './physics/hilt.js';
import { jumpBlocked, jumpLanding, jumpOf } from './physics/jump.js';
import { bendShare, BLUNT, bluntFlesh, bluntPart, faceThrough, fleshStretch, guardGives, guardMeets } from './physics/blunt.js';
import { formUp, placeWings, WINGS } from './formation.js';
import { recordStartPlaces } from './command.js';
import { handling } from './handling.js';
import { ARM_CUTS, brokenLevel, feelShock, LEG_CUTS, MAIMING, openArtery, playerStun, shockOf, stepVessels } from './maiming.js';
import { painShare, stepWhips, whipDrive } from './physics/whip.js';
import { flinchPose, flinchShare, NEAR_MISS } from './physics/suppression.js';
import { isMounted } from './horses.js';
import { defaultGeneralIndex, SIDE_GENERAL } from './sidegeneral.js';
import { kindleTorches, stepFlame } from './physics/flame.js';
import { envLieOf } from './env/lie.js';
import { crowdNearest, withCrowdGrid } from './crowdgrid.js';
import { fullCircle, TABLE_DUEL, tableOn, watchPlace } from './tableduel.js';
import { wayOnFoot } from './physics/groundplan.js';
import { collideWorks, faceBetween, faceOutside, FIELDWORKS, floorFor, footSink, keepRootOff, looseFloor, mireStep, reliefAt, slogCost, spentPace, stepOnWorks, worksOf } from './physics/fieldworks.js';
import { chooseHorseDetail, collideHorses, createHorse, mountFootprint, goalFromFootwork, horseTimers, keepSeat, unhorse, loseHorse, mountedBehind, riderFacing, ridingLean, saddleReach, mountJump, mountJumpBlocked, mountJumpOf, seatMass, seatRider, SEATED_PARTICLES, stepHorse, stepTurret, strikeHorses, turnCarried } from './physics/mounted.js';
import { cutSeverity, limbStriker, particleAt, shieldCovering, soundDown, soundEvent, soundHit, soundStep, soundVoice, soundWound, trackPunchSwing, trackSwing, weaponPart, weaponStriker } from './audio/log.js';
export { SPACING, WORLD } from './physics/config.js';
export { pinnedBy } from './physics/grappling.js';

// Every attack and its data live in moves.js; the old name stays for callers.
export const PUNCHES = MOVES;

const BRACES = [
  ['lShoulder', 'rShoulder', 'braceCompliance'], ['lHip', 'rHip', 'braceCompliance'],
  ['lShoulder', 'lHip', 'braceCompliance'], ['rShoulder', 'rHip', 'braceCompliance'],
  ['lShoulder', 'rHip', 'diagonalCompliance'], ['rShoulder', 'lHip', 'diagonalCompliance'],
  ['neck', 'lHip', 'diagonalCompliance'], ['neck', 'rHip', 'diagonalCompliance'],
];
const BONE_LINKS = [
  ['neck', 'head'], ['neck', 'lShoulder'], ['neck', 'rShoulder'], ['lShoulder', 'lElbow'], ['rShoulder', 'rElbow'],
  ['lElbow', 'lHand'], ['rElbow', 'rHand'], ['pelvis', 'neck'], ['pelvis', 'lHip'], ['pelvis', 'rHip'],
  ['lHip', 'lKnee'], ['rHip', 'rKnee'], ['lKnee', 'lFoot'], ['rKnee', 'rFoot'],
];
// Each motor chases its target relative to an anchor's actual position, so a
// head knocked sideways is pulled back by the neck, not by the world. Knees
// are placed by IK between the actual hip and the foot's target instead.
const ANCHOR = {
  head: 'neck', neck: 'pelvis', lShoulder: 'pelvis', rShoulder: 'pelvis', lHip: 'pelvis', rHip: 'pelvis',
  lElbow: 'lShoulder', rElbow: 'rShoulder', lHand: 'lShoulder', rHand: 'rShoulder', lKnee: null, rKnee: null,
  pelvis: null, lFoot: null, rFoot: null,
};
const MOTOR_GROUP = {
  head: 'head', neck: 'trunk', lShoulder: 'trunk', rShoulder: 'trunk', lHip: 'trunk', rHip: 'trunk',
  lElbow: 'elbow', rElbow: 'elbow', lHand: 'hand', rHand: 'hand', lKnee: 'knee', rKnee: 'knee',
  pelvis: 'pelvis', lFoot: 'foot', rFoot: 'foot',
};
// Each particle, described once: its name, side, what kind of part it is,
// its muscle group and its anchor (read every substep by the integrator).
const PARTICLE_INFO = PARTICLES.map((name, index) => ({
  index, name, side: name[0],
  arm: name.endsWith('Hand') || name.endsWith('Elbow'),
  foot: name.endsWith('Foot'), knee: name.endsWith('Knee'),
  leg: name.endsWith('Foot') || name.endsWith('Knee'),
  hip: P[`${name[0]}Hip`],
  anchor: ANCHOR[name] === null ? null : P[ANCHOR[name]],
  motorGroup: MOTOR_GROUP[name],
  upperArm: `${name[0]}UpperArm`, forearm: `${name[0]}Forearm`,
}));
export const TRUNK_PARTICLES = ['pelvis', 'lHip', 'rHip', 'neck', 'lShoulder', 'rShoulder'].map((name) => P[name]);
const STRUCK = ['head', 'trunk', 'lForearm', 'rForearm', 'lUpperArm', 'rUpperArm', 'lThigh', 'rThigh', 'lShank', 'rShank'];
export const BLOCKING = new Set(['lForearm', 'rForearm', 'lUpperArm', 'rUpperArm']);
// The chain each striking limb pulls on, and how much each link shares the recoil.
const RECOIL = {
  Hand: [['Hand', 1], ['Elbow', 0.7], ['Shoulder', 0.35]],
  Elbow: [['Elbow', 1], ['Shoulder', 0.5]],
  Knee: [['Knee', 1], ['Hip', 0.6]],
  Foot: [['Foot', 1], ['Knee', 0.7], ['Hip', 0.35]],
};

/** Small deterministic generator so a seed replays a bout exactly. */
export function seededRandom(seed) {
  return rngStepper({ state: seed >>> 0 });
}

/**
 * The generator's draw over a state kept as plain data (`rng.state`, a uint32: mulberry32), not in a closure: a world's
 * generator is `world.rng`, so a snapshot of the world carries it as a number and a restore picks the sequence up where it
 * was (sim.js). The function holds nothing of its own; any number of steppers over one `rng` draw the one sequence.
 */
export function rngStepper(rng) {
  return () => {
    rng.state = (rng.state + 0x6d2b79f5) >>> 0;
    let t = rng.state;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** Contact radius of each particle: the flesh around it, so a body lies on the canvas at its real thickness. */
function particleRadii(body) {
  const segments = body.segments;
  return PARTICLES.map((name) => {
    const side = name[0];
    if (name === 'head') return body.lengths.headRadius;
    if (name === 'neck') return segments.trunk.skinRadius * 0.45;
    if (name === 'pelvis') return segments.trunk.skinRadius * 0.7;
    if (name.endsWith('Shoulder')) return segments[`${side}UpperArm`].skinRadius * 1.2;
    if (name.endsWith('Elbow')) return segments[`${side}Forearm`].skinRadius;
    if (name.endsWith('Hand')) return fistsOf(body).radius;
    if (name.endsWith('Hip')) return segments[`${side}Thigh`].skinRadius;
    if (name.endsWith('Knee')) return segments[`${side}Shank`].skinRadius;
    // The ankle: on the floor through the foot, or through a heel under it.
    return 0.045 + (body.gear?.heelLift ?? 0);
  });
}

export function createFighter(inputs, { id, corner, x, facing, random }) {
  const body = buildBody(inputs);
  const rest = restPose(body);
  const count = PARTICLES.length;
  const fighter = {
    id, corner, body,
    x: new Float64Array(count * 3), v: new Float64Array(count * 3), prev: new Float64Array(count * 3),
    invMass: body.masses.map((mass) => 1 / mass),
    radius: particleRadii(body),
    constraints: [],
    root: [x, 0], rootVelocity: [0, 0], yaw: facing, move: 0,
    intent: {}, desired: rest, targets: rest.map((point) => [...point]),
    feet: null,
    hitAt: new Float64Array(count).fill(-1e9),
    life: lifePhases(random),
    state: 'up', motorScale: 1, stun: 0, stagger: 0, staggerFor: 0, dazed: 0, dazedFor: 0, downTimer: 0,
    stamina: 1, bank: 0, concussion: 0, knockdowns: 0, injuries: [],
    // A mixed fighter starts in one of his styles and switches as he goes.
    mixed: STYLES[inputs.style]?.mix ? inputs.style : null,
    // The style he fights in on foot when he rides with another (loadout.js ridingInputs: the knight's longsword under his lance).
    footStyle: inputs.footStyle ?? null,
    style: STYLES[inputs.style]?.mix ? STYLES[inputs.style].mix[Math.floor((random ?? Math.random)() * STYLES[inputs.style].mix.length)] : STYLES[inputs.style] ? inputs.style : 'boxing',
    punch: null, cooldown: 0, guardHigh: 0, slip: 0, defence: null, rush: null, clinch: null,
    legDamage: { l: 0, r: 0 },
    // Damage per body segment (0 fresh, 1 seriously hurt), for the record
    // and for the view; broken joints and the particles they leave limp.
    damage: {}, damageVersion: 0, broken: new Set(), limp: new Set(),
    // Velocity blows and collisions have put into the trunk, which the legs
    // must absorb; what topples a fighter is this, not their own movement.
    knock: [0, 0, 0],
    stats: { thrown: 0, landed: 0, blocked: 0, struckHorse: 0, maxHandSpeed: 0, lastHandSpeed: 0, knockdownsScored: 0 },
    contacts: new Set(),
    // What the fight adds later, named here (unset) so that every fighter has the
    // one shape: fighters that gain fields in their own order each get their own,
    // and the engine reading them all (a hundred men, a hundred shapes) slows to a crawl.
    shield: undefined, weapon: undefined, offWeapon: undefined, arena: undefined, slot: undefined, formation: undefined, inFront: undefined, wing: undefined,
    shieldPose: undefined, shieldOpen: undefined, strafe: undefined, running: undefined, aimAt: undefined, focus: undefined, goTo: undefined,
    nearestFoe: undefined, committed: undefined, holdFire: undefined, heldAnnounced: undefined, pinClock: undefined, hurt: undefined, hurtFor: undefined,
    weave: undefined, carry: undefined, detail: undefined, unposedAt: undefined, poseVelocity: undefined, poseOverlapAt: undefined, capsuleCache: undefined, limitStep: undefined, reachBound: undefined, crashDv: undefined,
    underStyle: undefined, runsUnder: undefined,
    stillFor: undefined, outFor: undefined, atLimits: undefined, strain: undefined, trauma: undefined, traumaDue: undefined, lastHitBy: undefined, lastWoundedBy: undefined,
    bleed: undefined, bloodLost: undefined, gunshot: undefined, swappedAt: undefined, relievedAt: undefined, lean: undefined, burning: undefined, flameFright: undefined,
    loosed: undefined, reloading: undefined, pickup: undefined, pin: undefined, finisher: undefined, lowStrike: undefined, focusAny: undefined, rise: undefined, triedRise: undefined, riseBudget: undefined,
    restAt: undefined, restFor: undefined, temperament: undefined, seenPunch: undefined, reactAt: undefined, reacted: undefined,
    // stowed: his bow (or crossbow, or gun) slung for his sidearm (swapSidearm), with the style he shot it in.
    stowed: null,
    sidearmDrawn: undefined, saddleDrawn: undefined, bladeMet: undefined, severed: undefined, severedCapsules: undefined, stumbleUntil: undefined, pendingArm: undefined,
    // A limb lost (maiming.js): the great vessels opened, the shock of it and when, the parts an edge has cut (a limb they
    // ruin bleeds as torn open), whether he fights on from the ground with a leg gone, and when he died of the blood lost.
    vessels: undefined, maimShock: undefined, maimShockAt: undefined, maimFeltAt: undefined, cutParts: undefined, limbCuts: undefined, trunkCut: undefined, halves: undefined, fractured: undefined, groundFight: undefined, diedAt: undefined,
    mixFor: undefined, slipSide: undefined, crawling: undefined, crawlPhase: undefined, crawlTurn: undefined, wornStandard: undefined,
    panicked: undefined, panics: undefined, goneAt: undefined, calmFor: undefined, shakyUntil: undefined, steadyUntil: undefined, paired: undefined, couched: undefined, net: undefined, netted: undefined, caught: undefined, holding: undefined, fellIn: undefined,
    aiOwed: undefined, aiEventCursor: undefined, aiPickupFor: undefined, aiConfidence: undefined, adrenaline: undefined, fear: undefined, artEventCursor: undefined,
    // The player's weapon art banked (weaponarts.js: charged at his blood's height, kept till he makes it).
    artCharged: undefined,
    // A hand grenade carried (physics/throwable.js: { kind, left }, from his kit) and the throw under way ({ kind, hand, t, mark, lit, released }).
    throwable: undefined, throwing: undefined, beltPistol: undefined, pistolling: undefined,
    // A gun's crew man (physics/artillery.js: the index of the gun he serves), and how much of him the enemy can get at where
    // he stands (physics/cover.js exposureOf: { at, value }).
    gunCrew: undefined, exposure: undefined,
    // On a scaling ladder (physics/ladders.js: { ladder (its index), up (m climbed), top (his hands free over the walk's
    // edge) }), and the place at a lying ladder's foot he is sent to raise it from ({ ladder, at: [x, z] }).
    climbing: undefined, ladderPost: undefined,
    // An order just given (command.js giveOrder: { since, until }, s): his weapon raised overhead till then (rallyPose).
    rally: undefined,
    aiRetargetAt: undefined, aiCombo: undefined, aiComboStep: undefined, aiComboZone: undefined, aiStrategy: undefined, aiStrategyFor: undefined,
    aiStrategySince: undefined, aiPressure: undefined, aiCadence: undefined, aiBreather: undefined, aiLastGap: undefined, aiLastHit: undefined, aiBurst: undefined, aiRoom: null, aiGuardSeen: undefined, aiPunished: undefined,
    aiFelt: undefined, aiDealt: undefined, aiCrawlAge: undefined, aiCrawlTo: undefined, aiEscapeAge: undefined, aiEscape: undefined,
    // What he has left to shoot (physics/ranged.js ammoLeft: arrows, or bolts and charges), and since when he has held a shot his own men foul (ai.js).
    arrows: undefined, rounds: undefined, holdingShot: undefined,
    aiFleeing: undefined, aiFleeSince: undefined, aiCharge: undefined,
    mount: undefined, quad: undefined, display: undefined, displayAt: undefined, rideYaw: undefined, lift: undefined, carrier: undefined, faceAt: undefined, handsDown: undefined, pain: undefined, cuts: undefined,
    // A story scene's standing at ease (story/scenes/stage.js: the hands, the weapon's carry, the feet and the trunk; easePose).
    ease: undefined,
    // Level mode (terrain.js, levelmode/stage.js): dormant (his section is not active: he is not simulated, thought for or drawn), air (off the ground, falling), landedAt (the last hard landing), spawn (his post in the stage).
    dormant: undefined, air: undefined, landedAt: undefined, spawn: undefined,
    // A jump (physics/jump.js: startJump): jump (the one under way: { phase, t, ... }), jumpReadyAt (when he can jump again), jumpBody (his body's jump, cached),
    // jumpLandedAt (when he last came down from one: WORLD.jump.land.grace), landBruise ({ l, r }: the landing's bruise of his legDamage, healing).
    jump: undefined, jumpReadyAt: undefined, jumpBody: undefined, jumpLandedAt: undefined, landBruise: undefined,
    // A man lying in his way (physics/stepover.js planCrossing): crossing (what lies there, whether he has seen it, what he means to do), crossed (what a foot has yet to come over), crossingOwed (his beat).
    crossing: undefined, crossed: undefined, crossingOwed: undefined,
    // Level mode (levelmode/level.js): hands at a wound while a bandage goes on ({ t, seconds }).
    tending: undefined,
    // His side come in worn (WORLD.worn, 0..1), or taken by surprise (WORLD.surprise: unaware till this time, ai.js).
    worn: undefined, unawareUntil: undefined,
    // The player's stamina overdraft (physics/overdraft.js): player (the man played), faintDue (a cost would pass the floor), fainted (down in a faint), blackout (the screen's black, 0..1), faintGrace (s after waking).
    player: undefined, overdraw: undefined, underFireAt: undefined, faintDue: undefined, fainted: undefined, blackout: undefined, faintGrace: undefined,
    // A near miss (physics/suppression.js): his suppression (`suppressed`, as of `suppressedAt`) and the flinch it gave him (`flinch` s left of `flinchFor`).
    suppressed: undefined, suppressedAt: undefined, flinch: undefined, flinchFor: undefined,
    // His nerve shaken by fire (physics/suppression.js VOLLEY_SHOCK): the level, as of `volleyShockAt`.
    volleyShock: undefined, volleyShockAt: undefined,
    // Getting up (physics/rising.js): riseTries (failed tries since he was last up), floored (given up trying for now: out of the
    // fight until he rises), crawlWeak (crawling because he could not stand; he tries again at crawlRetryAt), wobble (unsteady
    // for a moment once up: { t, seconds, size }).
    riseTries: undefined, floored: undefined, crawlWeak: undefined, crawlRetryAt: undefined, wobble: undefined,
    // His helmet knocked off (helmetSlip): { time, hold, name }; bare-headed for the rest of the fight.
    helmetOff: undefined,
    // Flinching from a comrade cut down beside him until this time (ai.js AI.recoil).
    recoilUntil: undefined,
    // The press of a crowd (physics/press.js): what bears on him from the bodies touching him, and his drive into them;
    // groundSlope: the floor's rise per metre under him along x and z (on terrain; set each step by moveRoot).
    press: undefined, groundSlope: undefined,
    // Short of contact (ai.js AI.hesitation): hesitant ({ since, stalled }) while in the band before the enemy's reach;
    // contactAt, when he was last at grips. In a rage at the man who cut down a comrade (AI.rage): rage ({ until, target }).
    hesitant: undefined, contactAt: undefined, rage: undefined,
    // On his knees by his own choice (the player's crawl, or a man fighting on from the ground: physics.js fightFromGround).
    crawlChosen: undefined,
    // Running (physics/gait.js; everyone's run): runPose (the run's look, 0..1), runSlope (the slope under his run),
    // turn and yawWas (the heading's rate in a run), gaitBody (his body's gait, cached), gaitAlong and gaitAccel (his
    // speed along his way and its rate, for the lean). runMode is the player's sprint (control.js).
    // gaitCarry: running, or carried on from a run until braked to his footwork's pace.
    runMode: undefined, runPose: undefined, runSlope: undefined, turn: undefined, yawWas: undefined, gaitBody: undefined, gaitAlong: undefined, gaitAccel: undefined, gaitCarry: undefined,
    // The walk (physics/gait.js): runPose is the gait's look at any pace, a walk's too. walkSpeed: the pace (m/s) the player has
    // chosen for a free walk (control.js), carried as a run's pace is; gaitWanted, the pace his legs are set for. gaitRun: his legs running (a flight) or walking; gaitRunShare,
    // the pose's share of the run's look; gaitSway and gaitList, the hips out over the stance foot and tipped; gaitHead, the head's
    // spring; gaitLanded, when a foot last came down (a walk's double support is timed from it).
    walkSpeed: undefined, gaitWanted: undefined, gaitRun: undefined, gaitRunShare: undefined, gaitSway: undefined, gaitList: undefined, gaitHead: undefined, gaitLanded: undefined,
    // guardHeld: his guard held up (the player's button, control.js; an AI's, ai.js keepGuard): it costs breath and he recovers
    // less (WORLD.guardHeld). guardUntil: when an AI's held guard comes down with no blow at him (WORLD.guardRead.linger).
    // blowRead: how his block reads the blow it is made against ({ punch, point, at, off }: blowRead, WORLD.guardRead).
    guardHeld: undefined, guardUntil: undefined, guardLinger: undefined, blowRead: undefined,
    // windDebt: the wind blows knocked out of him, coming back (WORLD.wind.returnSeconds).
    windDebt: 0,
    // His body heat (physics/heat.js, WORLD.heat): core (°C), what the bar was as it left the last step (last, debt), his kit's
    // heat traits worked out once (kit).
    heat: freshHeat(),
    // limbCache: limbShares worked out this step.
    limbCache: undefined,
  };
  for (let index = 0; index < count; index += 1) setPoint(fighter.x, index, toWorld(fighter, rest[index]));
  fighter.prev.set(fighter.x);
  plantFeet(fighter);
  for (const [a, b] of BONE_LINKS) addConstraint(fighter, a, b, 0);
  for (const [a, b, key] of BRACES) addConstraint(fighter, a, b, WORLD[key]);
  armFighter(fighter, fighter.style, { random: random ?? Math.random });
  fighter.throwable = carriedThrowable(body.gear);
  fighter.beltPistol = carriedPistol(body.gear);
  return fighter;
}

// ---- Weapons in hand ----------------------------------------------------------

function addParticleMass(fighter, index, kg) {
  fighter.body.masses[index] += kg;
  fighter.invMass[index] = 1 / fighter.body.masses[index];
}

/**
 * Take up a style: its weapon goes into the hands (its mass with it) and
 * its shield onto the off forearm. A style without a weapon leaves the
 * hands empty.
 */
function armFighter(fighter, styleKey, { random = Math.random, shield = true, make = undefined } = {}) {
  // His people's own spear for the spear (a style's `own`, moves.js), unless he took this one up as it was made (`make`).
  if (make === undefined) styleKey = ownStyle(styleKey, fighter.body.inputs);
  // Mixed: one of its styles now, switching as he goes.
  if (STYLES[styleKey]?.mix) {
    fighter.mixed = styleKey;
    fighter.style = STYLES[styleKey].mix[Math.floor(random() * STYLES[styleKey].mix.length)];
    return;
  }
  const style = STYLES[styleKey] ?? STYLES.boxing;
  fighter.style = STYLES[styleKey] ? styleKey : 'boxing';
  if (style.weapon) fighter.mixed = null;
  // (Not onto an arm he has lost.)
  if (shield && style.shield && !fighter.shield && !armGone(fighter, 'l')) {
    const kind = shieldMakeFor(style.shield, fighter.body.inputs);
    const spec = SHIELDS[kind];
    fighter.shield = { kind, spec, strain: undefined, wear: undefined };
    addParticleMass(fighter, P.lHand, spec.mass * 0.6);
    addParticleMass(fighter, P.lElbow, spec.mass * 0.4);
  }
  if (style.net && !fighter.net) fighter.net = { held: true };
  if (!style.weapon) return;
  // A style may hold its weapon otherwise than it is made to be held (`grip`:
  // a katana in one hand, the other holding a second blade).
  // Made where his people made it (a weapon's `makes`, weapons.js: the Ming bird gun), or as the one he took up was made (`make`).
  const madeBy = make !== undefined ? make : weaponMakeFor(style.weapon, fighter.body.inputs);
  const spec = gripSpec(style.weapon, style.grip, madeBy);
  // Too heavy for him to hold out (handling.js): he fights without it.
  const handled = handling(fighter.body, spec);
  if (!handled.canHold) {
    fighter.cannotWield = style.weapon;
    // (Two blades too much for one hand: the one in both hands, if the style says.)
    const instead = style.offWeapon ? style.single : style.fallback;
    if (instead && instead !== styleKey) armFighter(fighter, instead, { random, shield: false });
    return;
  }
  // Not into a hand he has lost (maiming.js): the hand it is held in gone, nothing is taken up.
  if (armGone(fighter, spec.hand === 'l' ? 'l' : 'r')) return;
  const weapon = createWeapon(style.weapon);
  weapon.spec = spec;
  weapon.make = madeBy;
  weapon.twoHanded = spec.hands !== 'one';
  weapon.handling = handled;
  const shares = handShares(weapon.spec);
  // A forearm weapon (`mounted`) weighs as part of the body already (its kit's mass).
  if (!weapon.spec.mounted) {
    addParticleMass(fighter, P[`${weapon.main}Hand`], weapon.spec.mass * shares.main);
    if (shares.off) addParticleMass(fighter, P[`${weapon.off}Hand`], weapon.spec.mass * shares.off);
  }
  const guard = guardTargets(style, fighter.body);
  weapon.dir = yawRotate(guard.dir, fighter.yaw);
  weapon.tip = vec.add(point(fighter.x, P[`${weapon.main}Hand`]), vec.scale(weapon.dir, weapon.spec.length));
  fighter.weapon = weapon;
  if (style.offWeapon && !fighter.offWeapon) armOffHand(fighter, style);
}

/** A weapon's spec as a style holds it: its own, or with `hands` as the style's `grip` says. */
function gripSpec(kind, grip, make = null) {
  const spec = madeSpec(kind, make);
  return grip && grip !== spec.hands ? { ...spec, hands: grip } : spec;
}

/** The style a man fights a style with: his kit's own (a style's `own`: by his kit, else his faction), else that style. */
export function ownStyle(key, inputs) {
  const own = STYLES[key]?.own;
  if (!own || !inputs) return key;
  const kit = inputs.outfit?.kind;
  const pick = (kit && own[kit]) ?? own[factionOf(inputs)];
  return pick && STYLES[pick] ? pick : key;
}

/** Whose make of a weapon a man carries: his people's (his kit's faction, a key of the weapon's `makes`), or null for the weapon as listed. */
/** The shield a style's `shield` is in this man's hands (its `makes`: by his kit, else his faction), else that shield. */
function shieldMakeFor(kind, inputs) {
  const makes = SHIELDS[kind]?.makes;
  if (!makes || !inputs) return kind;
  const own = makes[inputs.outfit?.kind] ?? makes[factionOf(inputs)];
  return own && SHIELDS[own] ? own : kind;
}

function weaponMakeFor(kind, inputs) {
  const makes = WEAPONS[kind]?.makes;
  if (!makes || !inputs) return null;
  // (The man's own make first, `inputs.makes` by weapon: cast.js orderMan's Plumb Line arquebus.)
  const mine = inputs.makes?.[kind];
  if (mine && makes[mine]) return mine;
  // (A kit's own make first, as a shield's: shieldMakeFor; then his people's.)
  const kit = inputs.outfit?.kind;
  if (kit && makes[kit]) return kit;
  const faction = factionOf(inputs);
  return makes[faction] ? faction : null;
}

const madeSpecs = new Map();
/** A weapon as one people made it (its `makes`: what differs, merged over it), kept so it is the same object each time. */
function madeSpec(kind, make) {
  const spec = WEAPONS[kind];
  const own = make && spec.makes?.[make];
  if (!own) return spec;
  const id = `${kind}/${make}`;
  if (!madeSpecs.has(id)) madeSpecs.set(id, { ...spec, ...own });
  return madeSpecs.get(id);
}

/**
 * Two blades (a style's `offWeapon`): a second weapon in the off hand, held
 * and moved on its own (its own direction, spin and point), its weight in
 * that hand. It strikes, blocks, is jarred and is lost like the first. A kit
 * whose sidearm it is wears it drawn: there is no other to draw.
 */
function armOffHand(fighter, style) {
  const spec = WEAPONS[style.offWeapon];
  const handled = handling(fighter.body, spec);
  if (!handled.canHold) return;
  const weapon = createWeapon(style.offWeapon);
  weapon.main = 'l';
  weapon.off = 'r';
  weapon.twoHanded = false;
  weapon.handling = handled;
  addParticleMass(fighter, P.lHand, spec.mass);
  const guard = offGuardTargets(style, fighter.body);
  weapon.dir = yawRotate(guard.dir, fighter.yaw);
  weapon.tip = vec.add(point(fighter.x, P.lHand), vec.scale(weapon.dir, spec.length));
  fighter.offWeapon = weapon;
  if (fighter.body.gear?.sidearm === style.offWeapon) fighter.sidearmDrawn = true;
}

/** Where the off hand's blade rests in the guard (a style's `offGuard`, in heights, local). */
function offGuardTargets(style, body) {
  const guard = style.offGuard ?? { hand: [0.2, 0.6, 0.1], dir: [0.8, 0.6, 0] };
  return { hand: vec.scale(guard.hand, body.heightM), dir: vec.normalize(guard.dir) };
}

/** The blades in his hands, held: the weapon and the off hand's (two blades). */
export function heldBlades(fighter) {
  const main = fighter.weapon?.held ? fighter.weapon : null;
  const off = fighter.offWeapon?.held ? fighter.offWeapon : null;
  return off ? (main ? [main, off] : [off]) : main ? [main] : NO_BLADES;
}
const NO_BLADES = [];

/** The weapon a move is made with: the off hand's blade for a blade move of that hand, else the weapon. */
export function bladeFor(fighter, spec) {
  const off = fighter.offWeapon;
  return off?.held && spec?.path === 'blade' && spec.limb[0] === off.main ? off : fighter.weapon;
}

/**
 * The stroke a blade is making now, or null: the strike in flight if it is
 * that blade's, or the second blade's half of a two-bladed move (`with`).
 * Each carries its own time, aim, and what it has hit.
 */
export function strokeOf(fighter, weapon) {
  const punch = fighter.punch;
  if (!punch || punch.spec.path !== 'blade' || !weapon?.held) return null;
  if (bladeFor(fighter, punch.spec) === weapon) return punch;
  const second = punch.with;
  return second && bladeFor(fighter, second.spec) === weapon ? second : null;
}

/**
 * Let go of the weapon: it falls (or flies, knocked away) as a loose thing
 * on the floor, and the fighter fights on in the style that follows (a
 * hoplomachus draws his gladius; anyone else boxes).
 */
/**
 * He lets his weapon fall (and the second blade, if he has one) and goes to grips with his hands (STYLES.ringen: the shove, the
 * hold, the throw): the man played by his choice, an AI man when his weapon cannot hurt his man (ai.js goesToGrips). His shield
 * stays on his arm. False if he has nothing held to let go (or it is part of his arm).
 */
export function goToGrips(world, fighter) {
  const weapon = fighter.weapon;
  if (!weapon?.held || weapon.spec.mounted || fighter.state !== 'up' || fighter.mount) return false;
  releaseWeapon(world, fighter, 'lets his weapon fall to wrestle', [0, 0, 0]);
  if (fighter.offWeapon?.held) {
    releaseWeapon(world, fighter, 'lets it fall', [0, 0, 0], fighter.offWeapon);
    fighter.offWeapon = null;
  }
  fighter.weapon = null;
  fighter.punch = null;
  armFighter(fighter, 'ringen', { random: world.random, shield: false });
  world.events.push({ time: world.time, kind: 'grips', fighter: fighter.id, effects: ['lets his weapon fall and goes to grips'] });
  return true;
}

/**
 * On his feet with a weapon made for the saddle (a lance, a kontos: `saddleOnly`): he lets it go and takes up the one he fights
 * with on foot (`footStyle`: the knight's longsword, the hammer knight's hammer), or, with none of his own, draws as from a
 * weapon lost (rearm).
 */
export function afoot(world, fighter) {
  const weapon = fighter.weapon;
  if (!weapon?.held || !weapon.spec.saddleOnly) return;
  const foot = fighter.footStyle && STYLES[fighter.footStyle] ? fighter.footStyle : null;
  if (!foot) {
    dropWeapon(world, fighter, 'too long to fight with on foot');
    return;
  }
  releaseWeapon(world, fighter, 'too long to fight with on foot', [0, 0, 0]);
  fighter.weapon = null;
  fighter.style = foot;
  if (fighter.state === 'down') {
    fighter.pendingArm = foot;
    return;
  }
  armFighter(fighter, foot, { random: world.random });
  if (fighter.weapon) world.events.push({ time: world.time, kind: 'drew', fighter: fighter.id, weapon: fighter.weapon.kind, effects: [`takes up the ${fighter.weapon.spec.label.toLowerCase()}`] });
}

export function dropWeapon(world, fighter, reason, push = [0, 0, 0]) {
  const weapon = fighter.weapon;
  // A forearm weapon is the arm: it cannot be let go or knocked away.
  if (!weapon?.held || weapon.spec.mounted) {
    if (fighter.state === 'out') dropOffWeapon(world, fighter, reason);
    return;
  }
  releaseWeapon(world, fighter, reason, push);
  if (fighter.state === 'out') {
    dropOffWeapon(world, fighter, reason);
    return;
  }
  // Two blades, the long one gone: the short one is all he has, and it goes to his sword hand.
  if (fighter.offWeapon?.held) {
    changeHands(world, fighter);
    return;
  }
  rearm(world, fighter, weapon);
}

/**
 * The off hand's blade lost (knocked away, let fall, the hand cut off): it
 * falls as a loose thing; he fights on with the one he has, as the style
 * says for one blade (`single`: the katana in both hands again).
 */
export function dropOffWeapon(world, fighter, reason, push = [0, 0, 0]) {
  const weapon = fighter.offWeapon;
  if (!weapon?.held) return;
  releaseWeapon(world, fighter, reason, push, weapon);
  fighter.offWeapon = null;
  const single = STYLES[fighter.style]?.single;
  if (fighter.state === 'out' || !single || !fighter.weapon?.held) return;
  regrip(fighter, single);
}

/** Take up another style with the weapon already in hand, held as it holds it (its `grip`): the weight shared again between the hands. */
function regrip(fighter, styleKey) {
  const weapon = fighter.weapon;
  const before = handShares(weapon.spec);
  const spec = gripSpec(weapon.kind, STYLES[styleKey].grip, weapon.make);
  const after = handShares(spec);
  addParticleMass(fighter, P[`${weapon.main}Hand`], weapon.spec.mass * (after.main - before.main));
  addParticleMass(fighter, P[`${weapon.off}Hand`], weapon.spec.mass * (after.off - before.off));
  weapon.spec = spec;
  weapon.twoHanded = spec.hands !== 'one';
  weapon.handling = handling(fighter.body, spec);
  fighter.style = styleKey;
}

/**
 * A sword whose hilt one hand can wield (a weapon's `oneHand`, or a hand-and-a-half grip, `hands` hybrid) is held in the
 * one hand from the saddle, the other on the reins, and in both again once he is off the horse: the mounted samurai's
 * tachi, then his katana, was a one-handed horseman's sword (the Heiji and Mōko scrolls' riders cut with the bow or the
 * reins in the other hand), and the knight's long sword was ridden with in one (Liechtenauer's Roßfechten, Ringeck's
 * gloss: the left hand at the reins, the sword in the right). A two-hander made for both hands (the ōdachi, the
 * zweihänder) stays in both. Held so it is a one-handed weapon of its weight (handling.js): its pace and its blows
 * have one arm behind them. Once a step, as cheap as a look when nothing changes.
 */
export function fitToSaddle(world, fighter) {
  const weapon = fighter.weapon;
  if (!weapon?.held || weapon.spec.mounted) return;
  if (fighter.mount && !weapon.saddled) {
    const spec = weapon.spec;
    if (spec.hands === 'one' || !(spec.oneHand || spec.hands === 'hybrid')) return;
    const one = { ...spec, hands: 'one' };
    const handled = handling(fighter.body, one);
    if (!handled.canHold) return;
    weapon.saddled = { spec, handling: weapon.handling };
    shareAgain(fighter, weapon, spec, one);
    weapon.spec = one;
    weapon.twoHanded = false;
    weapon.handling = handled;
  } else if (!fighter.mount && weapon.saddled) {
    const { spec, handling: handled } = weapon.saddled;
    weapon.saddled = undefined;
    shareAgain(fighter, weapon, weapon.spec, spec);
    weapon.spec = spec;
    weapon.twoHanded = spec.hands !== 'one';
    weapon.handling = handled;
    // (A hand lost while he rode: in the one he has, if he can.)
    fitToHands(world, fighter);
  }
}

/** A weapon's weight shared again between the hands, from one grip of it (`from`, a spec) to another (`to`). */
function shareAgain(fighter, weapon, from, to) {
  const before = handShares(from);
  const after = handShares(to);
  addParticleMass(fighter, P[`${weapon.main}Hand`], weapon.spec.mass * (after.main - before.main));
  addParticleMass(fighter, P[`${weapon.off}Hand`], weapon.spec.mass * (after.off - before.off));
}

/**
 * What is in his hands, fitted to the hands he has left (a hand or an arm cut off, an elbow broken: maiming.js). The
 * weapon of a hand gone falls (the next drawn only into a hand he still has: rearm); the off hand's blade of a hand gone,
 * and the shield of an arm gone, too. A weapon of both hands with one gone he holds in the other alone if that hand can
 * hold it (handling.js: a katana, a short spear; not a pike or a great axe), and poorly: the other arm's mass no longer
 * behind its blows, its handling a one-handed weapon's of its weight. Else it falls.
 */
export function fitToHands(world, fighter) {
  if (fighter.shield && armGone(fighter, 'l')) dropShield(world, fighter, 'dropped');
  if (fighter.offWeapon?.held && armGone(fighter, fighter.offWeapon.main)) dropOffWeapon(world, fighter, 'dropped');
  const weapon = fighter.weapon;
  if (!weapon?.held || weapon.spec.mounted) return;
  if (armGone(fighter, weapon.main)) {
    dropWeapon(world, fighter, 'dropped');
    return;
  }
  if (!weapon.twoHanded || !armGone(fighter, weapon.off)) return;
  const spec = { ...weapon.spec, hands: 'one' };
  const handled = handling(fighter.body, spec);
  if (!handled.canHold) {
    dropWeapon(world, fighter, 'dropped');
    return;
  }
  const before = handShares(weapon.spec);
  addParticleMass(fighter, P[`${weapon.main}Hand`], weapon.spec.mass * (1 - before.main));
  addParticleMass(fighter, P[`${weapon.off}Hand`], -weapon.spec.mass * before.off);
  weapon.spec = spec;
  weapon.twoHanded = false;
  weapon.handling = handled;
  world.events.push({ time: world.time, kind: 'drew', fighter: fighter.id, weapon: weapon.kind, effects: [`holds the ${spec.label.toLowerCase()} in one hand`] });
}

/**
 * The long blade lost with the short one still in his off hand: he takes it
 * into his sword hand (its weight goes with it) and fights in its style.
 */
function changeHands(world, fighter) {
  const off = fighter.offWeapon;
  addParticleMass(fighter, P[`${off.main}Hand`], -off.spec.mass);
  fighter.offWeapon = null;
  fighter.weapon = null;
  fighter.sidearmDrawn = true;
  if (fighter.punch && fighter.punch.spec.path === 'blade') fighter.punch = null;
  const next = styleForWeapon(off.kind) ?? 'mix';
  const effects = [`takes the ${off.spec.label.toLowerCase()} in his sword hand`];
  if (fighter.state === 'down') {
    fighter.style = next;
    fighter.pendingArm = next;
    return;
  }
  armFighter(fighter, next, { random: world.random, shield: false });
  if (fighter.weapon) {
    fighter.weapon.strain = off.strain;
    world.events.push({ time: world.time, kind: 'drew', fighter: fighter.id, weapon: fighter.weapon.kind, effects });
  }
}

/** The weapon (or the off hand's blade) leaves his hands and falls as a loose thing (no other drawn in its place). */
function releaseWeapon(world, fighter, reason, push, weapon = fighter.weapon) {
  if (weapon.spec.mounted) return;
  const second = weapon === fighter.offWeapon;
  weapon.held = false;
  // A whip let go: its thong is no longer swung (it lies with the handle).
  weapon.rope = null;
  const shares = handShares(weapon.spec);
  addParticleMass(fighter, P[`${weapon.main}Hand`], -weapon.spec.mass * shares.main);
  if (shares.off) addParticleMass(fighter, P[`${weapon.off}Hand`], -weapon.spec.mass * shares.off);
  const hand = point(fighter.x, P[`${weapon.main}Hand`]);
  const spec = weapon.spec;
  const centre = vec.add(hand, vec.scale(weapon.dir, (spec.length - spec.handle) / 2));
  const random = world.random;
  // Shattered (a lance on plate) or broken (physics/wear.js): splinters, nothing whole left to pick up (breakWeapon throws the pieces).
  if (reason !== 'shattered' && reason !== 'broken') world.debris.push({
    id: world.debris.length, kind: 'weapon', weapon: weapon.kind, owner: fighter.id, x: centre, loaded: weapon.loaded, charges: weapon.charges,
    make: weapon.make ?? null, colour: weapon.colour, wear: weapon.wear, v: vec.add(vec.add(point(fighter.v, P[`${weapon.main}Hand`]), push), [0, 0.6, 0]), q: quatFromTo([0, 1, 0], weapon.dir),
    spin: [0, 1, 2].map(() => (random() < 0.5 ? -1 : 1) * (3 + random() * 6)), radius: spec.radius * 1.6, axis: [0, 1, 0], half: (spec.length + spec.handle) / 2, resting: false,
  });
  // The stroke it was making ends; with two blades, only its own.
  if (!second && (fighter.punch?.spec.path === 'blade' || fighter.punch?.spec.path === 'aim')) fighter.punch = null;
  else if (second && fighter.punch) {
    if (fighter.punch.with && bladeFor(fighter, fighter.punch.with.spec) === weapon) fighter.punch.with = null;
    else if (bladeFor(fighter, fighter.punch.spec) === weapon) fighter.punch = null;
  }
  world.events.push({ time: world.time, kind: 'disarmed', fighter: fighter.id, weapon: weapon.kind, off: second || undefined, point: hand, effects: [reason === 'disarmed' ? `${spec.label} knocked away` : reason === 'shattered' ? `${spec.label} shattered` : reason === 'broken' ? `${spec.label} broken` : reason === 'lodged' ? `${spec.label} left in the wound` : `${spec.label} dropped`] });
}

/** After losing a weapon, the next: a backup, his kit's sidearm, or his bare hands. */
export function rearm(world, fighter, weapon) {
  // A backup weapon if he carries one: the hoplomachus's gladius, or his
  // kit's sidearm (a knight's dagger, a samurai's wakizashi), drawn once;
  // else he fights mixed.
  // A man whose sidearm is the weapon he just lost (a Ming soldier's dao) has his kit's spare.
  const gear = fighter.body.gear;
  // His second (loadout.js slot 2) if not yet drawn; else, in the saddle, his third (slot 3) if not yet drawn.
  const second = fighter.sidearmDrawn ? null : gear.sidearm !== weapon.kind ? gear.sidearm : gear.spare ?? null;
  const third = !second && fighter.mount && !fighter.saddleDrawn && gear.saddle && gear.saddle !== weapon.kind ? gear.saddle : null;
  const sidearmKind = second ?? third;
  // A kit names its sidearm by style; a weapon kind is fought in the style it is drawn in (loadout.js drawnStyle: no shield with it).
  const sidearm = sidearmKind && !STYLES[sidearmKind] ? drawnStyle(sidearmKind) ?? styleForWeapon(sidearmKind) ?? null : sidearmKind;
  const fallback = STYLES[fighter.style]?.fallback;
  // His sword hand gone (maiming.js): nothing to draw into it; he fights with what he has left.
  const next = armGone(fighter, 'r') ? 'mix' : fallback && fallback !== 'mix' ? fallback : sidearm ?? fallback ?? 'mix';
  if (next === sidearm && second) fighter.sidearmDrawn = true;
  if (next === sidearm && third) fighter.saddleDrawn = true;
  fighter.weapon = null;
  if (fighter.state === 'down') {
    // Down, he draws the next weapon (if any) as he gets up.
    fighter.style = next;
    fighter.pendingArm = next;
    return;
  }
  // (A sword drawn brings no shield with it: one he has stays on his arm.)
  armFighter(fighter, next, { random: world.random, shield: next !== sidearm });
  if (fighter.weapon) world.events.push({ time: world.time, kind: 'drew', fighter: fighter.id, weapon: fighter.weapon.kind, effects: [`draws the ${fighter.weapon.spec.label.toLowerCase()}`] });
}

/** Going down shakes the grip: sometimes the weapon goes with the fall. */
export function shakenLoose(world, fighter) {
  // (A weapon on a hose to his back, `tethered`: a flamethrower's wand, hanging there, taken up again as he rises.)
  if (fighter.weapon?.held && !fighter.weapon.spec.tethered && world.random() < WORLD.weapons.dropOnFall) dropWeapon(world, fighter, 'dropped');
  if (fighter.offWeapon?.held && world.random() < WORLD.weapons.dropOnFall) dropOffWeapon(world, fighter, 'dropped');
  if (fighter.shield && world.random() < WORLD.shield.dropOnFall) dropShield(world, fighter, 'dropped');
}

/** A rotation (x, y, z, w) taking the unit axes to these three (a right-handed basis). */
function quatFromBasis(x, y, z) {
  const trace = x[0] + y[1] + z[2];
  let q;
  if (trace > 0) {
    const s = 0.5 / Math.sqrt(trace + 1);
    q = [(y[2] - z[1]) * s, (z[0] - x[2]) * s, (x[1] - y[0]) * s, 0.25 / s];
  } else if (x[0] > y[1] && x[0] > z[2]) {
    const s = 2 * Math.sqrt(1 + x[0] - y[1] - z[2]);
    q = [0.25 * s, (y[0] + x[1]) / s, (z[0] + x[2]) / s, (y[2] - z[1]) / s];
  } else if (y[1] > z[2]) {
    const s = 2 * Math.sqrt(1 + y[1] - x[0] - z[2]);
    q = [(y[0] + x[1]) / s, 0.25 * s, (z[1] + y[2]) / s, (z[0] - x[2]) / s];
  } else {
    const s = 2 * Math.sqrt(1 + z[2] - x[0] - y[1]);
    q = [(z[0] + x[2]) / s, (z[1] + y[2]) / s, 0.25 * s, (x[1] - y[0]) / s];
  }
  const length = Math.hypot(...q);
  return q.map((value) => value / length);
}

/**
 * The shield leaves his arm: its weight off the arm, and it falls (or flies,
 * wrenched) as a plate of its own, to tumble and lie on its face or back.
 */
export function dropShield(world, fighter, reason, push = [0, 0, 0]) {
  if (!fighter.shield) return;
  const shield = shieldDisc(fighter);
  const spec = fighter.shield.spec;
  addParticleMass(fighter, P.lHand, -spec.mass * 0.6);
  addParticleMass(fighter, P.lElbow, -spec.mass * 0.4);
  const random = world.random;
  // Shattered (a lance on plate) or split (physics/wear.js): splinters, nothing whole left to pick up.
  if (reason !== 'shattered' && reason !== 'split') world.debris.push({
    id: world.debris.length, kind: 'shield', shield: fighter.shield.kind, owner: fighter.id, x: shield.centre, plate: true, wear: fighter.shield.wear,
    v: vec.add(vec.add(point(fighter.v, P.lHand), push), [0, 0.4, 0]), q: quatFromBasis(shield.across, shield.up, shield.normal),
    spin: [0, 1, 2].map(() => (random() < 0.5 ? -1 : 1) * (1 + random() * 3)), radius: shieldReach(spec), axis: [0, 0, 1], half: 0.02, resting: false,
  });
  fighter.shield = null;
  world.events.push({ time: world.time, kind: 'disarmed', fighter: fighter.id, point: shield.centre, effects: [`${spec.label.toLowerCase()} ${reason === 'wrenched' ? 'torn from his arm' : reason === 'split' ? 'split apart' : 'dropped'}`] });
}

/**
 * Take up another forearm weapon (a style whose weapon is `mounted`): the
 * one in use goes back to its arm, the other is in use at once (no draw: it
 * is the arm). Its weight is the body's either way.
 */
export function useMounted(world, fighter, styleKey) {
  if (fighter.weapon && !fighter.weapon.spec.mounted) return false;
  fighter.weapon = null;
  fighter.aimAt = undefined;
  armFighter(fighter, styleKey, { random: world.random, shield: false });
  fighter.mountedSince = fighter.stats.thrown;
  return true;
}

/** Which style a weapon picked up off the floor is fought in. */
export function styleForWeapon(kind) {
  return STYLE_KEYS_ALL.find((key) => STYLES[key].weapon === kind && !STYLES[key].hidden) ?? STYLE_KEYS_ALL.find((key) => STYLES[key].weapon === kind);
}
const STYLE_KEYS_ALL = Object.keys(STYLES);
const WEAPON_LABEL = (kind) => WEAPONS[kind].label.toLowerCase();

/** A blade in the hands (or the off hand's) leaves them without falling: its weight off the hands it rode on. */
function unloadBlade(fighter, weapon) {
  if (!weapon?.held || weapon.spec.mounted) return;
  const shares = handShares(weapon.spec);
  addParticleMass(fighter, P[`${weapon.main}Hand`], -weapon.spec.mass * shares.main);
  if (shares.off) addParticleMass(fighter, P[`${weapon.off}Hand`], -weapon.spec.mass * shares.off);
}

/** The same blade back in the hands. */
function reloadBlade(fighter, weapon) {
  if (!weapon?.held || weapon.spec.mounted) return;
  const shares = handShares(weapon.spec);
  addParticleMass(fighter, P[`${weapon.main}Hand`], weapon.spec.mass * shares.main);
  if (shares.off) addParticleMass(fighter, P[`${weapon.off}Hand`], weapon.spec.mass * shares.off);
}

/**
 * The finisher's dagger (finisher.js): `kind` goes into his sword hand, and what he held before is put by (kept, not dropped; its
 * weight comes off his hands) to be taken up again by `restoreAfterFinisher`. Returns what was put by, or null if he could not hold
 * the blade (nothing is changed then).
 */
export function drawForFinisher(world, fighter, kind) {
  const keep = { weapon: fighter.weapon, offWeapon: fighter.offWeapon, style: fighter.style, mixed: fighter.mixed, sidearmDrawn: fighter.sidearmDrawn };
  unloadBlade(fighter, fighter.weapon);
  unloadBlade(fighter, fighter.offWeapon);
  fighter.weapon = null;
  fighter.offWeapon = null;
  armFighter(fighter, styleForWeapon(kind), { random: world.random, shield: false, make: null });
  if (fighter.weapon?.held) return keep;
  restoreAfterFinisher(fighter, keep);
  return null;
}

/** The blade put by for the finisher, back in his hands; the finisher's own (if still in them) away. */
export function restoreAfterFinisher(fighter, keep) {
  if (fighter.weapon?.held) unloadBlade(fighter, fighter.weapon);
  fighter.weapon = keep.weapon;
  fighter.offWeapon = keep.offWeapon;
  fighter.style = keep.style;
  fighter.mixed = keep.mixed;
  fighter.sidearmDrawn = keep.sidearmDrawn;
  reloadBlade(fighter, fighter.weapon);
  reloadBlade(fighter, fighter.offWeapon);
}

/**
 * The sidearm a man with a bow, a crossbow or a gun draws in its place (his kit's; for a bow or a crossbow without one, a
 * dagger: an archer never went without a knife), as a weapon kind; null if none.
 */
export function sidearmKindOf(fighter) {
  const named = fighter.body.gear.sidearm;
  if (named) return WEAPONS[named] ? named : STYLES[named]?.weapon ?? null;
  const spec = fighter.weapon?.spec;
  return spec?.ranged && (!spec.shot || spec.shot.bolt) ? 'dagger' : null;
}

/** Whether he can put his missile weapon by for his sidearm now, or take it up again (swapSidearm). */
export function sidearmSwapReady(fighter) {
  if (fighter.state !== 'up' || fighter.punch || fighter.pickup || fighter.crawling || fighter.clinch || fighter.reloading) return false;
  if (fighter.stowed) return true;
  return Boolean(fighter.weapon?.held && fighter.weapon.spec.ranged && !fighter.weapon.spec.mounted && sidearmKindOf(fighter));
}

/**
 * The bow (or crossbow, or gun) slung on his back and his sidearm drawn, on foot or in the saddle (kept, as the finisher's blade
 * puts by what he held: drawForFinisher); pressed again, the sidearm back in its sheath and the bow taken up. False if not now.
 */
export function swapSidearm(world, fighter) {
  if (!sidearmSwapReady(fighter)) return false;
  if (fighter.stowed) {
    const bow = fighter.stowed;
    fighter.stowed = null;
    restoreAfterFinisher(fighter, bow);
    world.events.push({ time: world.time, kind: 'drew', fighter: fighter.id, weapon: fighter.weapon?.kind, effects: [`takes up the ${fighter.weapon?.spec.label.toLowerCase()} again`] });
    return true;
  }
  const kept = drawForFinisher(world, fighter, sidearmKindOf(fighter));
  if (!kept) return false;
  fighter.stowed = kept;
  world.events.push({ time: world.time, kind: 'drew', fighter: fighter.id, weapon: fighter.weapon.kind, effects: [`slings the ${kept.weapon.spec.label.toLowerCase()} and draws the ${fighter.weapon.spec.label.toLowerCase()}`] });
  return true;
}

/** Stoop for a weapon on the floor: he crouches and reaches for it. */
export function startPickup(world, fighter, debris, { swap = false } = {}) {
  // The standard is taken up whatever is in the hands: that is let fall.
  const standard = WEAPONS[debris.weapon]?.flag;
  // A shield is taken up on the other arm, whatever is in the hand.
  const shield = debris.kind === 'shield';
  // `swap` (level mode, looting a body): what he holds of that kind is let fall for it, as for a standard.
  if (shield && fighter.shield && !swap) return false;
  if (fighter.state !== 'up' || (fighter.weapon?.held && !standard && !shield && !swap) || fighter.punch || fighter.pickup || debris.taken || !debris.resting) return false;
  if (swap && shield && fighter.shield) dropShield(world, fighter, 'dropped');
  if (swap && !shield && !standard && fighter.weapon?.held) putAway(world, fighter);
  // Stooping for a standard, he lets go of what is in his hands first: a two-handed grip would keep the hand from it.
  if (standard && fighter.weapon?.held) releaseWeapon(world, fighter, 'dropped', [0, 0, 0]);
  fighter.pickup = { debris: debris.id, t: 0 };
  fighter.clinch = null;
  return true;
}

/**
 * What is in his hand put away for a weapon he stoops for: the kit's sidearm he drew when his weapon was lost goes back in
 * its sheath (he has it still, to draw again: rearm); anything else is let fall.
 */
function putAway(world, fighter) {
  const weapon = fighter.weapon;
  if (!fighter.sidearmDrawn || weapon.spec.mounted) {
    releaseWeapon(world, fighter, 'dropped', [0, 0, 0]);
    return;
  }
  weapon.held = false;
  const shares = handShares(weapon.spec);
  addParticleMass(fighter, P[`${weapon.main}Hand`], -weapon.spec.mass * shares.main);
  if (shares.off) addParticleMass(fighter, P[`${weapon.off}Hand`], -weapon.spec.mass * shares.off);
  if (fighter.punch?.spec.path === 'blade') fighter.punch = null;
  fighter.sidearmDrawn = false;
  world.events.push({ time: world.time, kind: 'sheathed', fighter: fighter.id, weapon: weapon.kind, effects: [`sheathes the ${weapon.spec.label.toLowerCase()}`] });
}

/** Each frame of a pickup: once stooped with the hand on it, the weapon is his. */
function updatePickup(world, fighter, dt) {
  const pickup = fighter.pickup;
  if (!pickup) return;
  const debris = world.debris[pickup.debris];
  pickup.t += dt;
  if (!debris || debris.taken || fighter.state !== 'up' || pickup.t > WORLD.weapons.pickupGiveUp) {
    fighter.pickup = null;
    return;
  }
  const reach = vec.length(vec.sub(point(fighter.x, debris.kind === 'shield' ? P.lHand : P.rHand), debris.x));
  if (pickup.t < WORLD.weapons.pickupSeconds || reach > WORLD.weapons.pickupReach) return;
  debris.taken = true;
  fighter.pickup = null;
  if (debris.kind === 'shield') {
    const spec = SHIELDS[debris.shield];
    fighter.shield = { kind: debris.shield, spec, strain: undefined, wear: debris.wear };
    addParticleMass(fighter, P.lHand, spec.mass * 0.6);
    addParticleMass(fighter, P.lElbow, spec.mass * 0.4);
    world.events.push({ time: world.time, kind: 'pickup', fighter: fighter.id, effects: [`takes up the ${spec.label.toLowerCase()}`] });
    if (world.ear) soundEvent(world, 'mech', { at: debris.x, kind: 'pickup', state: 'open', id: `debris${pickup.debris}` });
    return;
  }
  if (fighter.weapon?.held) releaseWeapon(world, fighter, 'dropped', [0, 0, 0]);
  armFighter(fighter, styleForWeapon(debris.weapon), { random: world.random, shield: false, make: debris.make ?? null });
  // (A hand lost: a weapon of both hands taken up in the one he has, if he can: fitToHands.)
  fitToHands(world, fighter);
  if (debris.colour && fighter.weapon) fighter.weapon.colour = debris.colour;
  // Worn as it was dropped: its edge as dull, its shaft as hacked (physics/wear.js).
  if (debris.wear && fighter.weapon?.kind === debris.weapon) fighter.weapon.wear = debris.wear;
  // A gun picked up is as it was dropped: its rounds left, and fired out, empty.
  if (fighter.weapon?.spec.shot && debris.charges !== undefined) fighter.weapon.charges = debris.charges;
  if (fighter.weapon?.spec.shot && debris.loaded === false) {
    fighter.weapon.loaded = false;
    if (!fighter.weapon.spec.keepsLoading) emptied(world, fighter);
  }
  world.events.push({ time: world.time, kind: 'pickup', fighter: fighter.id, weapon: debris.weapon, effects: [`picks up the ${WEAPON_LABEL(debris.weapon)}`] });
  // Heard: a weapon taken up off the floor (its `state` says only that it is done).
  if (world.ear) soundEvent(world, 'mech', { at: debris.x, kind: 'pickup', state: 'open', id: `debris${pickup.debris}` });
}

/**
 * What a fighter's kit stops where it struck (`along`: how far along the struck part, physics.js capsules' a to b: the trunk
 * from the hips to the neck, a limb from its upper joint; none, for a reckoning of the part as a whole): its protection, with
 * what it says for that region (`regions`: a part by name, Forearm; or head, torso, limb) over it, where the armour is drawn
 * over that place (coverage.js). A part the kit names has its own figures. One it does not name takes the kit's only where a
 * piece of armour is drawn over it, and a piece of another stuff than the kit's own (mail sleeves under a breastplate) that
 * stuff's (COVERED_STUFF); where none is, what is under (a mail shirt, UNDER_ARMOUR) or nothing: a hand or a foot past its
 * sleeve or greave (the foot what its shoe stops, outfits.js FOOT_COVERS), the arm out of a sleeveless coat, a leg below a short skirt. Medieval armour covers the whole man alike;
 * a modern vest guards the torso alone.
 */
export function protectionAt(gear, capsuleKey, along = null) {
  const guard = guardAt(gear, capsuleKey, along);
  // What it is made of there (coverage.js: the piece over the place; `stuff`), where coverage is known: rigid armour has gaps,
  // mail and cloth none (physics/gaps.js rigidAt).
  const stuff = stuffAt(gear, capsuleKey, along);
  if (stuff === undefined) return guard;
  // Whether it turns an edge is its piece's (coverage.js EDGE_TURNS), not the kit's whole `deflects` a region without its own
  // took (a samurai's dō of solid lames, a breastplate's tassets, a vambrace on a mail or lamellar kit did not glance an edge,
  // 2026-12-02). A figure the kit says is worn where the table draws no armour (`worn`: a gladiator's manica, drawn by
  // arenaview.js over what the table calls cloth or skin) is its own piece, and keeps what it says.
  // (The part as a whole, where it is reckoned covered: what most of it is covered by, a mail sleeve under a breastplate kit,
  // the greaves of a mail one.)
  const piece = along == null && stuff !== 'bare' ? wholeStuffAt(gear, capsuleKey) ?? stuff : stuff;
  const turns = guard.worn && !ARMOUR_COVER.armour.includes(piece) ? undefined : EDGE_TURNS[piece];
  return turns === undefined || Boolean(guard.deflects) === turns ? { ...guard, stuff } : { ...guard, stuff, deflects: turns };
}

/** What most of a part (the trunk or a limb, not its hand or its foot) is covered by (coverage.js mostStuff); null where not known or no armour is drawn on it. */
function wholeStuffAt(gear, capsuleKey) {
  const part = capsuleKey.replace(/^[lr](?=[A-Z])/, '');
  if (part === 'head' || part === 'Hand') return null;
  const side = /^[lr](?=[A-Z])/.test(capsuleKey) ? capsuleKey[0] : 'l';
  const cover = armourCoverOf(gear)?.[side];
  const name = part === 'trunk' ? 'trunk' : part[0].toLowerCase() + part.slice(1);
  return cover?.[name] ? mostStuff(cover, name) : null;
}

/** What a kit is made of at a place on him: the armour piece over it (its material), 'bare' where none, undefined where coverage is not known (or the head). */
function stuffAt(gear, capsuleKey, along) {
  const part = capsuleKey.replace(/^[lr](?=[A-Z])/, '');
  if (part === 'head') return undefined;
  const side = /^[lr](?=[A-Z])/.test(capsuleKey) ? capsuleKey[0] : 'l';
  const cover = armourCoverOf(gear)?.[side];
  if (!cover) return undefined;
  if (part === 'Hand' || (part === 'Forearm' && along != null && along >= ARMOUR_COVER.handFrom)) return cover.hand ?? 'bare';
  if (part === 'Shank' && along != null && along >= ARMOUR_COVER.footFrom) return cover.foot ?? 'bare';
  const name = part === 'trunk' ? 'trunk' : part[0].toLowerCase() + part.slice(1);
  if (!cover[name]) return undefined;
  if (along == null) return coveredShare(cover, name) >= 0.5 ? cover.main : 'bare';
  const over = piecesAt(cover, name, along).find((piece) => ARMOUR_COVER.armour.includes(piece.material) || (cover.quilted && piece.material === 'cloth'));
  return over?.material ?? 'bare';
}

/**
 * The armour piece drawn outermost at a place on him (coverage.js: its `slot` and `material`), for what wears there
 * (physics/armourwear.js); null where coverage is not known or nothing of armour is drawn there.
 */
export function armourPieceAt(gear, capsuleKey, along) {
  const part = capsuleKey.replace(/^[lr](?=[A-Z])/, '');
  if (part === 'head' || part === 'Hand' || along == null) return null;
  const side = /^[lr](?=[A-Z])/.test(capsuleKey) ? capsuleKey[0] : 'l';
  const cover = armourCoverOf(gear)?.[side];
  const name = part === 'trunk' ? 'trunk' : part[0].toLowerCase() + part.slice(1);
  if (!cover?.[name]) return null;
  return piecesAt(cover, name, along).find((piece) => ARMOUR_COVER.armour.includes(piece.material) || (cover.quilted && piece.material === 'cloth')) ?? null;
}

function guardAt(gear, capsuleKey, along = null) {
  const guard = kitGuardAt(gear, capsuleKey, along);
  // The foot (the far end of the shank): what the shoe itself stops (outfits.js FOOT_COVERS), where that is more than the kit
  // has over it, figure by figure. A sabaton has none of its own (the harness's figures, as they were).
  const shoe = gear.footCover;
  if (!shoe || along == null || along < ARMOUR_COVER.footFrom || !/^[lr]?Shank$/.test(capsuleKey)) return guard;
  if (shoe.blunt <= (guard.blunt ?? 0) && shoe.cut <= (guard.cut ?? 0) && shoe.pierce <= (guard.pierce ?? 0)) return guard;
  return { ...guard, blunt: Math.max(guard.blunt ?? 0, shoe.blunt), cut: Math.max(guard.cut ?? 0, shoe.cut), pierce: Math.max(guard.pierce ?? 0, shoe.pierce) };
}

function kitGuardAt(gear, capsuleKey, along = null) {
  const regions = gear.protection.regions;
  const part = capsuleKey.replace(/^[lr](?=[A-Z])/, '');
  // The hand: its own key (a fist), or the far end of the forearm; the foot, the far end of the shank.
  const atHand = part === 'Hand' || (part === 'Forearm' && along != null && along >= ARMOUR_COVER.handFrom);
  const atFoot = part === 'Shank' && along != null && along >= ARMOUR_COVER.footFrom;
  const handKey = capsuleKey.replace('Forearm', 'Hand');
  let named = regions && (atHand ? regions[handKey] ?? regions.Hand : regions[capsuleKey] ?? regions[part]);
  if (atHand && !named && gear.handCover) return { ...gear.protection, deflects: false, bites: undefined, ...gear.handCover };
  const side = /^[lr](?=[A-Z])/.test(capsuleKey) ? capsuleKey[0] : 'l';
  const cover = armourCoverOf(gear)?.[side] ?? null;
  // A part's `worn` figures, where they are the clothes on it (breeches, a quilted sleeve): where a piece of armour is drawn
  // over the place and guards it better (the kit's own figures, or its stuff's: mail), the armour guards it as at a place the
  // kit does not name, not the clothes under it (a conquistador's tassets and mail skirt over his breeches, the Ming
  // regular's lamellar sleeves over his quilted ones). A worn figure that is the armour itself (a gladiator's greave, drawn by
  // arenaview.js) stands.
  if (named?.worn && cover && along != null && !atHand && !atFoot && part !== 'head' && part !== 'trunk') {
    const name = part[0].toLowerCase() + part.slice(1);
    const over = cover[name] ? piecesAt(cover, name, along).find((piece) => ARMOUR_COVER.armour.includes(piece.material)) : null;
    const guard = over ? (over.material !== cover.main && COVERED_STUFF[over.material]) || gear.protection : null;
    if (guard && (guard.cut ?? 0) > (named.cut ?? 0)) named = null;
  }
  // A part the kit names keeps its figures where anything is drawn over it, or where the region says it is worn though the
  // table does not draw it (`worn`: boots, a quilted sleeve, a gladiator's manica drawn by arenaview.js); else it is bare.
  if (named && cover && part !== 'head' && part !== 'trunk' && !named.worn && !atHand) {
    const name = part[0].toLowerCase() + part.slice(1);
    const drawn = along == null ? coveredShare(cover, name, { any: true }) >= 0.5 : piecesAt(cover, name, along).length > 0;
    if (cover[name] && !drawn) return uncovered(gear, part);
  }
  if (!named && cover && part !== 'head') {
    if (atFoot && !cover.foot) return uncovered(gear, part);
    const name = part === 'trunk' ? 'trunk' : part[0].toLowerCase() + part.slice(1);
    if (!atHand && !atFoot && cover[name]) {
      const over = along == null ? (coveredShare(cover, name) >= 0.5 ? { material: cover.main } : null) : piecesAt(cover, name, along).find((piece) => ARMOUR_COVER.armour.includes(piece.material) || (cover.quilted && piece.material === 'cloth'));
      if (!over) return uncovered(gear, part);
      const stuff = over.material !== cover.main && COVERED_STUFF[over.material];
      if (stuff) return { ...gear.protection, deflects: false, bites: undefined, ...stuff };
    }
  }
  const own = named ?? (regions && regions[bulletRegion(capsuleKey)]);
  if (!own) return gear.deflects === undefined ? gear.protection : { ...gear.protection, deflects: gear.deflects };
  // (A kit's `bites`, its plates' own glancing of a point, is the plates'; a region of other stuff says its own.)
  return { ...gear.protection, deflects: gear.deflects, bites: undefined, ...own };
}


/**
 * The armour at a place as the blows it has taken there left it (physics/armourwear.js armourWornAt): its proof against an edge
 * and a point by `keep`, against a blunt blow by the root of it; a piece gone, what is under it (as where nothing is drawn).
 */
function wornProtection(gear, capsuleKey, protection, worn) {
  if (worn.keep >= 1 && !worn.gone) return protection;
  const part = capsuleKey.replace(/^[lr](?=[A-Z])/, '');
  if (worn.gone) return part === 'head' ? { ...protection, cut: 0, pierce: 0, blunt: (protection.blunt ?? 0) * 0.5, deflects: false } : { ...uncovered(gear, part === 'trunk' ? 'trunk' : part), stuff: 'bare' };
  const soft = Math.sqrt(worn.keep);
  return { ...protection, cut: (protection.cut ?? 0) * worn.keep, pierce: (protection.pierce ?? 0) * worn.keep, blunt: (protection.blunt ?? 0) * soft, deflects: worn.keep > 0.9 ? protection.deflects : false };
}

/** Where nothing of the armour is over a place: the layer under it where it reaches (UNDER_ARMOUR `covers`), else nothing. */
function uncovered(gear, part) {
  const under = gear.under;
  const zone = part === 'trunk' ? 'torso' : part;
  const bare = { ...gear.protection, blunt: 0, cut: 0, pierce: 0, deflects: false, bites: undefined, regions: undefined };
  return under?.covers?.includes(zone) ? { ...bare, ...(under.regions?.[zone] ?? under.guard) } : bare;
}

/** What covers each place on him (coverage.js), read once from his kit's armour as drawn; null where it is not known (a kit drawn otherwise). */
function armourCoverOf(gear) {
  if (gear.coverCache !== undefined) return gear.coverCache;
  const worn = gear.cover;
  let cover = null;
  if ((worn?.armor || worn?.also || worn?.arms) && coverageKnown(worn.armor, worn.also, worn.arms)) {
    cover = {};
    for (const side of ['l', 'r']) {
      const each = coverageOf(worn.armor, { ...worn, side });
      // The kit's own stuff: its trunk's outermost armour (its figures are that stuff's); a kit of quilting alone (an escaupil,
      // a gambeson: no armour stuff anywhere) counts its cloth as its armour.
      const armour = each.trunk.filter((piece) => ARMOUR_COVER.armour.includes(piece.material));
      each.main = armour.length ? armour[armour.length - 1].material : 'cloth';
      each.quilted = !['trunk', 'upperArm', 'forearm', 'thigh', 'shank'].some((name) => each[name].some((piece) => ARMOUR_COVER.armour.includes(piece.material)));
      cover[side] = each;
    }
  }
  Object.defineProperty(gear, 'coverCache', { value: cover, enumerable: false, writable: true });
  return cover;
}

/** How far along a struck part (0 at its a, 1 at its b) a point on him is: where a blow or an arrow met it. */
export function alongPart(fighter, key, at) {
  const capsule = capsules(fighter).find((each) => each.key === key);
  if (!capsule || capsule.a === capsule.b) return null;
  const a = point(fighter.x, capsule.a);
  const run = vec.sub(point(fighter.x, capsule.b), a);
  const length = vec.dot(run, run);
  return length ? Math.max(0, Math.min(1, vec.dot(vec.sub(at, a), run) / length)) : null;
}

/** A brittle edge (obsidian) loses part of its cut: on armour, a shield or a steel blade. */
function chip(world, fighter) {
  const weapon = fighter.weapon;
  if (!weapon?.spec.brittle) return;
  weapon.edge = (weapon.edge ?? 1) * weapon.spec.brittle;
  if (weapon.edge < 0.25 && !weapon.dulled) {
    weapon.dulled = true;
    world.events.push({ time: world.time, kind: 'chipped', fighter: fighter.id, effects: ['the obsidian edge is gone'] });
  }
}

/**
 * A weapon breaks in his hands (physics/wear.js: a blade bent or snapped, a shaft snapped or hacked through): a
 * `weaponBroke` event, the pieces thrown off as splinters (a shaft's: the head end and the butt; a blade's: the point end),
 * and it is gone from his hands as a weapon knocked away is (he draws his sidearm, or fights on bare-handed, or stoops for
 * another: rearm, the AI's pickup).
 */
export function breakWeapon(world, fighter, weapon, part, reason, at = weapon.tip) {
  if (!weapon?.held) return;
  const spec = weapon.spec;
  const hand = point(fighter.x, P[`${weapon.main}Hand`]);
  // Where it went: at the blow; or (`at` null) where it bowed driven on its point, a shaft halfway along its free wood
  // ahead of the hand (weapons.js freeShaft), leaving its stump in his hands to be dropped; a blade a little below the middle.
  const free = part === 'shaft' && weapon.wear?.build ? freeShaft(spec, weapon.wear.build) : null;
  const along = Math.max(0.1, Math.min(spec.length - 0.05, at ? vec.dot(vec.sub(at, hand), weapon.dir) : free ? free / 2 : spec.length * 0.6));
  const wood = part === 'shaft';
  const radius = wood ? Math.min(spec.radius, weapon.wear?.build?.shaftRadius ?? spec.radius) : Math.min(spec.radius, 0.012);
  const tossed = point(fighter.v, P[`${weapon.main}Hand`]);
  const random = world.random;
  const piece = (from, to, kick) => world.debris.push({
    id: world.debris.length, kind: 'splinter', wood, owner: fighter.id, x: vec.add(hand, vec.scale(weapon.dir, (from + to) / 2)),
    v: vec.add(tossed, [kick[0], 1 + kick[1], kick[2]]), q: quatFromTo([0, 1, 0], weapon.dir),
    spin: [0, 1, 2].map(() => (random() < 0.5 ? -1 : 1) * (4 + random() * 6)), radius, axis: [0, 1, 0], half: Math.max(0.03, (to - from) / 2), resting: false,
  });
  piece(along, spec.length, [random() - 0.5, 0.5, random() - 0.5]);
  if (wood) piece(-spec.handle, along, [(random() - 0.5) * 0.5, 0, (random() - 0.5) * 0.5]);
  const off = weapon === fighter.offWeapon;
  world.events.push({ time: world.time, kind: 'weaponBroke', fighter: fighter.id, weapon: weapon.kind, part, reason, off: off || undefined, point: vec.add(hand, vec.scale(weapon.dir, along)), effects: [`the ${spec.label.toLowerCase()}'s ${part} ${reason}`] });
  if (off) dropOffWeapon(world, fighter, 'broken');
  else dropWeapon(world, fighter, 'broken');
}

/** A shield's board splits apart on his arm (physics/wear.js): a `shieldBroke` event, its halves thrown off, the shield gone. */
export function breakShield(world, fighter) {
  if (!fighter.shield) return;
  const shield = shieldDisc(fighter);
  const spec = fighter.shield.spec;
  const random = world.random;
  // Each half: as tall as the shield, half as wide.
  const half = shieldReach(spec);
  for (const side of [-1, 1]) world.debris.push({
    id: world.debris.length, kind: 'splinter', wood: true, board: true, owner: fighter.id, x: vec.add(shield.centre, vec.scale(shield.across, side * half * 0.5)),
    v: vec.add(point(fighter.v, P.lHand), [side * shield.across[0] * 1.2, 0.8, side * shield.across[2] * 1.2]), q: quatFromBasis(shield.across, shield.up, shield.normal),
    spin: [0, 1, 2].map(() => (random() < 0.5 ? -1 : 1) * (2 + random() * 4)), radius: 0.02, axis: [0, 1, 0], half, resting: false, width: half,
  });
  world.events.push({ time: world.time, kind: 'shieldBroke', fighter: fighter.id, shield: fighter.shield.kind, reason: 'split', blows: fighter.shield.wear?.blows, point: shield.centre, effects: [`the ${spec.label.toLowerCase()} splits apart`] });
  dropShield(world, fighter, 'split');
}

/**
 * How hard a knock on a held weapon at `along` m from the main hand bears on the grip, against a knock on a one-hand sword
 * met mid-blade (1: BLADES.gripLever). Two grip points `span` apart hold it: the nearer takes J (1/2 + r / span), r the
 * knock's distance from the middle of the grip. In two hands they are the hands, where they are on the weapon now (the
 * off hand behind on the grip, up on a ricasso or round the blade at the half-sword: wherever it holds), each with its
 * whole grip (strikeForce); in one hand the two sides of the fist, a palm's breadth apart, each with half the hand's.
 */
function gripLoad(fighter, weapon, along) {
  const { palm, reference } = BLADES.gripLever;
  const mainForce = fighter.body.strikeForce[P[`${weapon.main}Hand`]];
  const oneHand = (0.5 + reference / palm) / (mainForce / 2);
  if (!weapon.twoHanded) return (0.5 + Math.abs(along) / palm) / (mainForce / 2) / oneHand;
  const off = vec.dot(vec.sub(point(fighter.x, P[`${weapon.off}Hand`]), point(fighter.x, P[`${weapon.main}Hand`])), weapon.dir);
  const span = Math.max(palm, Math.abs(off));
  const middle = off / 2;
  // (The hand on the knock's side of the middle takes the push and the twist together.)
  const nearer = (along - middle) * off > 0 ? weapon.off : weapon.main;
  return (0.5 + Math.abs(along - middle) / span) / fighter.body.strikeForce[P[`${nearer}Hand`]] / oneHand;
}

/** A blow jars the grip (of the weapon, or of the off hand's blade); strained past what the hand can hold, it goes. */
export function strainGrip(world, fighter, impulse, push = [0, 0, 0], weapon = fighter.weapon, along = null) {
  if (!weapon?.held || impulse <= 0) return;
  // A long lever off the hands is easier to tear away (`grip` < 1); the weapon's own mass soaks its share (BLADES.gripHold).
  const limbs = fighter.body.limbKg;
  const hands = BLADES.gripHold * (limbs[`${weapon.main}Arm`] + (weapon.twoHanded ? limbs[`${weapon.off}Arm`] : 0));
  const handShare = hands / (hands + (weapon.spec.mass ?? 0));
  // Met on the weapon (`along`, m from the main hand): what of it twists the grip, against the hands holding it (gripLoad).
  const lever = along === null ? 1 : gripLoad(fighter, weapon, along);
  weapon.strain += (impulse * handShare * lever) / (BLADES.gripImpulsePerNewton * (weapon.spec.grip ?? 1) * fighter.body.strikeForce[P[`${weapon.main}Hand`]]);
  if (weapon.strain < 1) return;
  // Torn from his hands, a weapon on a hose to his back (`tethered`) is not knocked away: it swings on the hose and he has it again.
  if (weapon.spec.tethered) {
    weapon.strain = 0;
    return;
  }
  if (weapon === fighter.offWeapon) dropOffWeapon(world, fighter, 'disarmed', push);
  else dropWeapon(world, fighter, 'disarmed', push);
}

/** The weapon's targets for this frame: guard, block or the move in flight, and how many hands hold it. */
/**
 * The blow a defence is made against (its striker: `defence.from`): where he reads it to be (`threat`: the blade's striking part,
 * with two the one striking, else the limb, as blowRead has it) and the part of him it is aimed at (`mine`: the head, or the
 * chest). Null if none comes, or he does not read it (yet): the block stays where it is.
 */
function blowComing(world, fighter) {
  const attacker = world.fighters[fighter.defence?.from];
  const punch = attacker?.punch;
  if (!punch) return null;
  const coming = punch.spec.path === 'blade' ? bladeFor(attacker, punch.spec) : null;
  const threat = blowRead(world, fighter, punch, coming?.held
    ? vec.add(point(attacker.x, P[`${coming.main}Hand`]), vec.scale(coming.dir, coming.spec.length * 0.7))
    : point(attacker.x, P[punch.spec.limb]));
  if (!threat) return null;
  const mine = punch.zone === 'head' ? point(fighter.x, P.head) : vec.lerp(point(fighter.x, P.pelvis), point(fighter.x, P.neck), 0.6);
  return { attacker, punch, threat, mine };
}

/** How well he reads a blow (WORLD.guardRead), 0 to 1 by his skill; null untrained: he does not read it at all. */
export function guardReading(fighter) {
  const below = WORLD.guardRead.untrainedBelow;
  const skill = fighter.body.skill ?? 0.5;
  return skill < below ? null : Math.min(1, (skill - below) / (1 - below));
}

/**
 * Where his block takes a blow to be (WORLD.guardRead), from where it is (`threat`): nowhere until `delay` after it starts to
 * move; then where it was, trailing it by `lag`, off its line by his `error` (a new miss each blow). Null if not read.
 */
function blowRead(world, fighter, punch, threat) {
  // (A weapon's guard held past its deflect window gives as it is held, to nothing: WORLD.deflect holdFor.)
  const hold = guardHold(fighter, world.time);
  // The man played, his deflect fresh and in its window (physics/deflect.js): the reading is his own (the press is it), and
  // his blade goes straight onto the blow: no delay, no miss, no trailing. His character's skill reads for him after.
  if (fighter.player && deflecting(fighter, world.time)) {
    fighter.blowRead = { punch, point: threat, at: world.time, off: [0, 0, 0] };
    return threat;
  }
  const read = guardReading(fighter);
  if (read === null || hold <= 0) return null;
  const share = read * hold;
  const spec = WORLD.guardRead;
  const by = ([novice, master]) => novice + (master - novice) * share;
  const art = punch.spec.art ? spec.art : null;
  const thrust = punch.spec.mode === 'thrust' ? spec.thrust : null;
  if ((punch.age ?? punch.t) < by(spec.delay) + (art?.delay ?? 0) + (thrust?.delay ?? 0)) return null;
  const reading = fighter.blowRead;
  if (reading?.punch !== punch) {
    const error = by(spec.error) * (art?.error ?? 1) * (thrust?.error ?? 1) * fighter.body.heightM;
    fighter.blowRead = { punch, point: threat, at: world.time, off: [0, 1, 2].map(() => (world.random() * 2 - 1) * error) };
  } else {
    reading.point = vec.lerp(reading.point, threat, 1 - Math.exp(-(world.time - reading.at) / (by(spec.lag) * (art?.lag ?? 1) * (thrust?.lag ?? 1))));
    reading.at = world.time;
  }
  return vec.add(fighter.blowRead.point, fighter.blowRead.off);
}

/**
 * The guard up against a blow and watching it (`defence.from`: the player's guard button, an AI's block) with nothing in his
 * hands to meet it (the plain 'guard'): the forearm on the side the blow comes from is put onto its line as he reads it
 * (blowComing), WORLD.guardCover.out of his height out from what it is aimed at, so the blow comes into the arm (BLOCKING) and
 * not round or under the gloves. A weapon's or a shield's arm is set after this (weaponIntent) and keeps its own place.
 */
function coverArms(world, fighter, intent) {
  if (fighter.defence?.name !== 'guard' || fighter.punch) return;
  const blow = blowComing(world, fighter);
  if (!blow) return;
  const line = vec.sub(blow.threat, blow.mine);
  const length = vec.length(line);
  if (length < 1e-3) return;
  const meet = vec.add(blow.mine, vec.scale(line, Math.min(1, (WORLD.guardCover.out * fighter.body.heightM) / length)));
  // A blow coming up at the body (a kick, an uppercut to the ribs) is covered with the elbow dropped onto its line and the hand
  // kept up, not with the hand reached down to it: the forearm stands along the ribs, where the blow meets it.
  if (blow.punch.zone !== 'head') meet[1] = Math.max(meet[1], blow.mine[1]);
  const local = toLocal(fighter, meet);
  // (His left is +z in his own frame.)
  // (The arm is chosen once for the blow, by the side it first comes from: his left is +z in his own frame. Chosen again each
  // step, a blow straight down the middle had the two arms trading places and neither there.)
  fighter.defence.cover ??= local[2] >= 0 ? 'lHand' : 'rHand';
  intent[fighter.defence.cover] = local;
}

/**
 * A block that goes to meet the strike: the blade set across the line from
 * the strike to what it aims at, halfway along it, the edge towards it —
 * a fist or a shin that comes on runs into the edge. Tracks the strike as
 * it comes. Null if there is nothing to meet.
 */
function interceptBlock(world, fighter, weapon = fighter.weapon) {
  const blow = blowComing(world, fighter);
  if (!blow) return null;
  const { threat, mine } = blow;
  const line = vec.sub(threat, mine);
  if (vec.length(line) < 1e-3) return null;
  const toward = vec.normalize(line);
  // Driven out through the meeting point, towards the strike: the edge goes into whatever comes.
  const meet = vec.add(mine, vec.scale(line, Math.min(0.5, (weapon.spec.length * 0.6) / vec.length(line)) + WORLD.fendDrive));
  // Across the line, tilted up; pointed to whichever side the strike is not coming round from.
  let across = vec.cross(toward, [0, 1, 0]);
  if (vec.length(across) < 1e-3) across = yawRotate([0, 0, 1], fighter.yaw);
  // The off hand's blade is held from its own side: the hand on the left of the line.
  if (weapon === fighter.offWeapon) across = vec.scale(across, -1);
  across = vec.normalize(vec.add(vec.normalize(across), [0, 0.6, 0]));
  // (A staff meets it between its hands, held across in both: the hands either side of the meeting point, LEAD_GRIP.)
  const along = weapon.gripBase ? 0 : weapon.spec.length * (weapon === fighter.offWeapon ? WORLD.offMeetAlong : WORLD.meetAlong);
  const hand = vec.sub(meet, vec.scale(across, along));
  return { hand: toLocal(fighter, hand), dir: yawRotate(across, -fighter.yaw) };
}

/**
 * A long point (WORLD.longPoint) coming at a man: true for a couched lance,
 * or a thrust with a weapon that long.
 */
export function longPoint(striker, punch) {
  if (!punch) return false;
  if (punch.spec.couched) return true;
  if (punch.spec.mode !== 'thrust' || punch.spec.path !== 'blade') return false;
  const blade = bladeFor(striker, punch.spec);
  return Boolean(blade?.held) && blade.spec.length + blade.spec.handle >= WORLD.longPoint;
}

/**
 * Where (local) the shield hand goes to put the shield on the line of the blow it is raised against (a long point's: its tip),
 * held out as far as a block, as he reads it (blowComing). Null if none, or not read.
 */
function shieldOnLine(world, fighter, guard) {
  const blow = blowComing(world, fighter);
  if (!blow) return null;
  const { attacker, punch, mine } = blow;
  const long = longPoint(attacker, punch);
  const line = vec.sub(long ? bladeFor(attacker, punch.spec).tip : blow.threat, mine);
  if (vec.length(line) < 1e-3) return null;
  return toLocal(fighter, vec.add(mine, vec.scale(vec.normalize(line), (guard[0] + 0.1) * fighter.body.heightM)));
}

/**
 * How a weapon is carried in a run (WORLD.runMode.carry): 'waist' (a short one, in one hand at the side of the waist),
 * 'pole' (a spear or polearm, at the ready, forward and up) or 'shoulder' (a long gun, a flag, a long bow, a heavy two-hander).
 */
export function carryKind(spec) {
  const carry = WORLD.runMode.carry;
  const overall = spec.length + (spec.handle ?? 0);
  if (spec.flag || spec.longGun) return 'shoulder';
  if (spec.bow) return overall > carry.bowFrom ? 'shoulder' : 'waist';
  if ((spec.leadAhead || overall > carry.poleFrom) && !spec.ranged) return 'pole';
  if (spec.hands === 'one') return 'waist';
  return overall <= carry.small.length && spec.mass <= carry.small.mass ? 'waist' : 'shoulder';
}

/**
 * Running (`fighter.runPose`, 0 to 1): the weapon is carried, not held ready. `target` (where the guard has it) is eased to the
 * carry (carryKind): a short weapon at the side of his waist, the blade down along the thigh; a spear at the ready, forward and
 * up; a long gun or a flag up on the shoulder.
 */
function carriedTargets(fighter, weapon, target) {
  const spec = WORLD.runMode.carry;
  const kind = carryKind(weapon.spec);
  const side = weapon.main === 'l' ? 1 : -1;
  const H = fighter.body.heightM;
  let hand;
  let dir;
  if (kind === 'waist') {
    // (In a hand that swings a little with the stride, the blade a little with it.)
    hand = runHand(fighter, 'weapon', weapon.main);
    const swing = side * runGait(fighter).swing * WORLD.runMode.arms.tilt * spec.waist.swing;
    dir = [spec.dir[0] - swing, spec.dir[1], side * spec.dir[2]];
  } else if (kind === 'pole') {
    // (From his shoulder, in his trunk's frame: as he leans into the run, the spear goes with him.)
    const { shoulder, spine, front } = runTrunk(fighter, weapon.main);
    const [forward, down, inward] = spec.pole.hand;
    hand = vec.add(vec.add(shoulder, vec.scale(front, forward * H)), vec.add(vec.scale(spine, -down * H), [0, 0, -side * inward * H]));
    dir = [spec.pole.dir[0], spec.pole.dir[1], side * spec.pole.dir[2]];
  } else {
    hand = [spec.longHand[0] * H, spec.longHand[1] * H, side * spec.longHand[2] * H];
    dir = spec.longDir;
  }
  const share = fighter.runPose;
  return { hand: vec.lerp(target.hand, hand, share), dir: vec.normalize(vec.lerp(target.dir, vec.normalize(dir), share)) };
}

/**
 * The stride of a run, read from his legs: `swing` from -1 to 1, positive with the right knee ahead of the left (so the left arm
 * forward: the arms go against the legs), full with the knees `WORLD.runMode.arms.span` of a thigh apart fore and aft; and
 * `spread` (0..1) how far apart the feet are fore and aft (full at half his height): widest as one lands and the other
 * leaves, together as they pass.
 */
function runGait(fighter) {
  const forward = yawRotate([1, 0, 0], fighter.yaw);
  const x = fighter.x;
  const ahead = (index) => (x[index * 3] - x[P.pelvis * 3]) * forward[0] + (x[index * 3 + 2] - x[P.pelvis * 3 + 2]) * forward[2];
  const swing = Math.max(-1, Math.min(1, (ahead(P.rKnee) - ahead(P.lKnee)) / (WORLD.runMode.arms.span * fighter.body.lengths.thigh)));
  const spread = Math.min(1, Math.abs(ahead(P.rFoot) - ahead(P.lFoot)) / (0.5 * fighter.body.heightM));
  return { swing, spread };
}

/**
 * The trunk as the pose has it (local): the shoulder on `side`, and the trunk's own axes: up its spine, forward square to it.
 */
function runTrunk(fighter, side) {
  const desired = fighter.desired;
  // (Before the lean into a turn: the arms are laid out in his upright frame and leaned with the rest, once, by the pose.)
  const level = desired ? unleaned(fighter.body, fighter.intent?.bank, desired) : null;
  const shoulder = desired ? level(desired[P[`${side}Shoulder`]]) : [0, fighter.body.heightM * 0.8, (side === 'l' ? 1 : -1) * fighter.body.lengths.shoulderSpan / 2];
  const spine = desired ? vec.normalize(vec.sub(level(desired[P.neck]), level(desired[P.pelvis]))) : [0, 1, 0];
  const front = vec.normalize(vec.sub([1, 0, 0], vec.scale(spine, spine[0])));
  return { shoulder, spine, front };
}

/**
 * A hand carried in the run (kind 'free', 'shield' or 'weapon'; WORLD.runMode.arms and .carry): where a runner's arm puts it,
 * from his shoulder: the upper arm swung fore and aft against the legs (more the faster he goes), out from his side a little,
 * the elbow bent about a right angle (more as it comes forward). A weapon hand (a short weapon at his waist) and a shield arm
 * swing less, as their own numbers say. A local point, in metres.
 */
function runHand(fighter, kind, side) {
  const arms = WORLD.runMode.arms;
  const carry = WORLD.runMode.carry;
  const L = fighter.body.lengths;
  const sign = side === 'l' ? 1 : -1;
  const { shoulder, spine, front } = runTrunk(fighter, side);
  const out = [0, 0, sign];
  const speed = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
  const amplitude = Math.min(arms.most, arms.swing + arms.swingPerSpeed * speed);
  const own = kind === 'weapon' ? carry.waist : kind === 'shield' ? carry.shield : null;
  // (A free arm swings with the opposite thigh, a walker's or a runner's arm by the gait's share: gait.js gaitArm.)
  const free = own ? null : gaitArm(fighter, side, fighter.gaitRunShare ?? 1);
  const forward = free ? free.forward : sign * runGait(fighter).swing * own.swing;
  const flex = free ? free.flex : own.flex + amplitude * forward;
  const elbow = free ? free.elbow : own.elbow;
  const abduct = free ? free.abduct : own.abduct;
  const along = (angle) => vec.add(vec.scale(spine, -Math.cos(angle)), vec.scale(front, Math.sin(angle)));
  const upper = vec.normalize(vec.add(along(flex), vec.scale(out, Math.sin(abduct))));
  const elbowAt = vec.add(shoulder, vec.scale(upper, L.upperArm));
  const hand = vec.add(elbowAt, vec.scale(along(flex + elbow), L.forearmToFist));
  // (Across towards the middle as it comes up in front.)
  if (!own) hand[2] -= sign * arms.inward * fighter.body.heightM * Math.max(0, forward);
  return hand;
}

/**
 * The run pose's share, eased towards 1 while he runs with nothing else in his hands to do, back to 0 after
 * (WORLD.runMode.ease): the player in his run mode; any other man running (at more than a crawl of a pace) with no
 * enemy within his guard's distance (WORLD.runCarry.guardFrom: near one, he runs with his guard up).
 */
function easeRunPose(fighter, dt) {
  const running = fighter.runMode || (fighter.running && !fighter.rush && fighter.move > 0.3 && (fighter.nearestFoe ?? Infinity) > WORLD.runCarry.guardFrom) || walksFree(fighter) || brakesFromGait(fighter);
  if (!running && !fighter.runPose) return 0;
  const free = running && !fighter.punch && !fighter.defence && !fighter.clinch && !fighter.pin && !fighter.pickup && !fighter.crawling && !fighter.mount && fighter.state === 'up';
  const rate = Math.min(1, WORLD.runMode.ease * dt);
  const next = (fighter.runPose ?? 0) + ((free ? 1 : 0) - (fighter.runPose ?? 0)) * rate;
  fighter.runPose = next < 0.01 ? 0 : next;
  return fighter.runPose;
}

/**
 * Walking where no enemy is near (beyond WORLD.runCarry.relaxFrom), forward, on his feet with nothing else to do: the walk's
 * gait, not the guard's shuffle (the player's walk mode always). Faster than `walk.slowest` × `walkFrom` along his heading.
 */
function walksFree(fighter) {
  if (fighter.rush || fighter.crawling || fighter.mount || fighter.state !== 'up' || fighter.strafe) return false;
  const speed = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
  const along = fighter.rootVelocity[0] * Math.cos(fighter.yaw) - fighter.rootVelocity[1] * Math.sin(fighter.yaw);
  const moving = along > WORLD.gait.walk.slowest * WORLD.runCarry.walkFrom && along > 0.85 * speed && fighter.move > 0;
  return moving && (fighter.walking || (fighter.nearestFoe ?? Infinity) > WORLD.runCarry.relaxFrom);
}

/** Still carried by a walk's or a run's speed, his legs braking it (the stop's sit-back is the gait's, not the guard's). */
function brakesFromGait(fighter) {
  if (!fighter.runPose || !fighter.gaitCarry || fighter.rush || fighter.state !== 'up') return false;
  return Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]) > WORLD.gait.walk.slowest * WORLD.runCarry.walkFrom;
}

/** Two stances blended: `share` of `to`. */
function blendStance(from, to, share) {
  const out = { ...from };
  for (const key of Object.keys(to)) out[key] = (from[key] ?? (key === 'stagger' ? 1 : to[key])) * (1 - share) + to[key] * share;
  return out;
}

/**
 * Whether his off hand holds his weapon at the half-sword (weapons.js `halfSword`): a weapon that can be so held, his main one,
 * and either a half-sword move of his under way (moves.js `half`) or his mind set on the half-sword (`fighter.halfSword`: ai.js
 * AI.halfSword, the player's art after it).
 */
export function halfGripped(fighter, weapon = fighter.weapon) {
  if (!weapon?.held || weapon !== fighter.weapon || !weapon.spec.halfSword) return false;
  // (A blow with the hilt from it, the mordschlag (moves.js `hilt`): swung from the grip in this model, the hands back on it.)
  if (fighter.punch?.spec.hilt) return false;
  return Boolean(fighter.punch?.spec.half) || Boolean(fighter.halfSword);
}

/**
 * The half-sword's guard between thrusts (weapons.js `halfSword.guard`): the hilt over his head, the point down at his man;
 * or the low guard (`halfSword.low`, the hilt at the hip and the point rising) when his mind is on it (`fighter.halfSword.guard`,
 * ai.js halfGuardFor).
 */
function halfGuard(fighter, weapon) {
  const grip = weapon.spec.halfSword;
  const guard = fighter.halfSword?.guard === 'low' && grip.low ? grip.low.guard : grip.guard;
  return { hand: vec.scale(guard.hand, fighter.body.heightM), dir: vec.normalize(guard.dir) };
}

function weaponIntent(world, fighter, intent) {
  const style = STYLES[fighter.style];
  const H = fighter.body.heightM;
  const punch = fighter.punch;
  if (fighter.shield && !(punch && punch.spec.limb.startsWith('l'))) {
    // The shield arm before the chest, punched out to meet a strike.
    const blocking = fighter.defence?.name === 'shieldBlock';
    const guard = style.shieldGuard ?? [0.3, 0.72, 0.05];
    // A long point comes on a line, not round: the shield goes onto that line, held out before him.
    const lineBlock = blocking ? shieldOnLine(world, fighter, guard) : null;
    // In a testudo the shield is the formation's: a wall before him or a roof over him.
    const pose = !blocking && fighter.shieldPose ? WORLD.shield[fighter.shieldPose] : null;
    intent.lHand = lineBlock ?? vec.scale(pose ?? (blocking ? [guard[0] + 0.1, guard[1] + 0.1, guard[2] - 0.03] : guard), H);
    // Knocked out of line, the arm goes with the blow until he has it back.
    if (fighter.shieldOpen > world.time) intent.lHand = toLocal(fighter, point(fighter.x, P.lHand));
    intent.shieldArm = 'l';
    // Running: the shield hangs at his side.
    if (fighter.runPose > 0 && !blocking && !punch) intent.lHand = vec.lerp(intent.lHand, runHand(fighter, 'shield', 'l'), fighter.runPose);
  }
  // The net held out in the off hand, ready to throw.
  if (fighter.net?.held && style.netGuard && !fighter.shield) intent.lHand = vec.scale(style.netGuard, H);
  const weapon = fighter.weapon;
  intent.bladeDir = null;
  intent.weaponArms = null;
  intent.offArm = null;
  if (!weapon?.held || !style.weaponGuard) return;
  // Two blades: each strikes on its own (strokeOf); a block is made with
  // whichever is not striking, the short one first — the one meets his blade
  // while the other cuts.
  const off = fighter.offWeapon?.held ? fighter.offWeapon : null;
  const stroke = strokeOf(fighter, weapon);
  const offStroke = off ? strokeOf(fighter, off) : null;
  // (A couched point is held out on its line to the end of the move: the run carries it on.)
  const extending = (s) => s && s.t <= (s.spec.couched ? s.spec.duration : s.spec.extendUntil);
  const blocking = fighter.defence?.name === 'weaponBlock';
  const blocker = !blocking ? null : off && !extending(offStroke) ? off : !extending(stroke) ? weapon : null;
  let target;
  if (extending(stroke)) target = strokeTargets(fighter, weapon, stroke);
  else if (blocker === weapon) {
    // Blade across the strike's line, meeting it; or across before the head.
    target = interceptBlock(world, fighter) ?? { hand: vec.scale([0.2, 0.8, -0.08], H), dir: vec.normalize([0.15, 0.3, 1]) };
  } else if (weapon.spec.ranged && (punch?.spec.path === 'aim' || fighter.aimAt !== undefined)) {
    // Engaging, the gun stays up on him between shots; a shot raises it from wherever it is.
    const held = fighter.aimAt !== undefined && world.fighters[fighter.aimAt] ? raisedAim(fighter, toLocal(fighter, aimPoint(world.fighters[fighter.aimAt], 'body'))) : guardTargets(style, fighter.body);
    target = punch?.spec.path === 'aim' ? aimTargets(world, fighter, punch, held) : held;
  } else target = halfGripped(fighter, weapon) ? halfGuard(fighter, weapon) : guardTargets(style, fighter.body);
  if (fighter.runPose > 0 && !punch && !blocking) target = carriedTargets(fighter, weapon, target);
  const main = weapon.main;
  // A pistol up and aimed is held in both hands: the support hand wraps the
  // gun hand from below and behind, its elbow bent — the Chapman triangle.
  if (weapon.spec.ranged && (punch?.spec.path === 'aim' || fighter.aimAt !== undefined)) {
    if (weapon.spec.bow) target = drawBow(world, fighter, punch, target, intent);
    // A forearm gun is aimed with its own arm alone: the other is a weapon too, kept at its guard.
    else if (weapon.spec.mounted) intent.twoHanded = false;
    // The duellist: one hand on the gun, the other at the small of his back.
    else if (style.oneHandAim) intent[`${weapon.off}Hand`] = vec.scale([-0.14, 0.52, weapon.off === 'l' ? 0.06 : -0.06], H);
    else intent[`${weapon.off}Hand`] = vec.add(target.hand, vec.scale(SUPPORT_GRIP, H));
  } else if (weapon.spec.bow) weapon.draw = 0;
  if (weapon.spec.leadAhead) target = { ...target, hand: vec.sub(target.hand, vec.scale(target.dir, weapon.spec.spacing * LEAD_GRIP.rearShare * offHandSide(weapon))) };
  intent[`${main}Hand`] = target.hand;
  intent.bladeDir = target.dir;
  // A turret on a robot's back (a weapon's `turret`) is laid on the mark itself, by its motors (physics/mounted.js
  // stepTurret): the man it shoots at where he is now (its sight tracks him, as the robot under it moves and turns), kept
  // for each substep; the rider's gun hand is where its receiver is.
  if (weapon.spec.turret) {
    const aiming = weapon.spec.ranged && (punch?.spec.path === 'aim' || fighter.aimAt !== undefined);
    const shotAt = punch?.spec.path === 'aim' ? world.fighters[punch.target] : null;
    const aimedAt = shotAt ? aimPoint(shotAt, punch.zone) : punch?.spec.path === 'aim' && punch.aim ? toWorld(fighter, punch.aim) : world.fighters[fighter.aimAt] ? aimPoint(world.fighters[fighter.aimAt], 'body') : null;
    weapon.turretMark = aiming ? aimedAt : null;
    if (weapon.turret?.receiver) intent[`${main}Hand`] = toLocal(fighter, weapon.turret.receiver);
  }
  // (Carried at his waist in a run, a short two-hander is in the one hand: the other runs free.)
  const atWaist = fighter.runPose > 0.5 && !punch && !blocking && carryKind(weapon.spec) === 'waist';
  const oneHanded = atWaist || weapon.spec.hands === 'one' || (weapon.spec.hands === 'hybrid' && (fighter.net?.held || (punch?.spec.path === 'blade' && punch.spec.grip === 'one' && punch.t <= punch.spec.extendUntil)));
  intent.twoHanded = !oneHanded;
  // (At the half-sword, physics.js halfGripped: the off hand on the middle of the blade, where it lies now.)
  weapon.half = !oneHanded && halfGripped(fighter, weapon);
  if (!oneHanded) intent[`${weapon.off}Hand`] = vec.add(target.hand, vec.scale(target.dir, offHandAlong(weapon.spec, weapon.half, stroke?.spec) * offHandSide(weapon)));
  const alone = oneHanded && !off && !fighter.shield && !fighter.net?.held && !weapon.spec.ranged;
  if (alone) heldOut(fighter, weapon, intent, style, stroke, blocker === weapon);
  // A lunge: the free arm flung back behind him as a counterweight, out and back with the stroke.
  const counter = punch?.spec.counterArm;
  if (counter && oneHanded && !off && !fighter.shield && !fighter.net?.held && punch.t < punch.spec.duration) {
    const spec = punch.spec;
    const out = punch.t < spec.extendUntil ? Math.min(1, punch.t / spec.extendUntil) : 1 - (punch.t - spec.extendUntil) / (spec.duration - spec.extendUntil);
    const flung = vec.scale([counter[0], counter[1], weapon.off === 'l' ? counter[2] : -counter[2]], H);
    const off = `${weapon.off}Hand`;
    intent[off] = intent[off] ? vec.lerp(intent[off], flung, Math.sin(out * Math.PI * 0.5)) : flung;
  }
  if (fighter.reloading && weapon.spec.shot && !weapon.loaded && !punch) {
    const kind = reloadKind(weapon.spec.shot);
    const stroke = 0.5 - 0.5 * Math.cos(2 * Math.PI * LONG_GUN.ramPerSecond * (weapon.reloaded ?? 0));
    if (kind === 'magazine' || kind === 'tube') {
      // A magazine changed whole, or a tube fed shell by shell: the gun held
      // before him as the load says, the support hand from stop to stop
      // (physics/ranged.js MAGAZINE_CHANGE, TUBE_LOAD), the magazine over the
      // whole reload, a shell over each round's share of it.
      const load = kind === 'magazine' ? MAGAZINE_CHANGE : TUBE_LOAD;
      const shot = weapon.spec.shot;
      const done = weapon.reloaded ?? 0;
      const phase = kind === 'magazine' ? Math.min(1, done / shot.reloadSeconds) : (done / (shot.reloadSeconds / (shot.rounds ?? 1))) % 1;
      target = { hand: vec.scale(load.hand, H), dir: vec.normalize(load.dir) };
      intent[`${weapon.off}Hand`] = loadStop(load, phase, target.hand, target.dir, weapon.off === 'l' ? 1 : -1, H);
    } else if (kind === 'span') {
      // Spanning a crossbow: its nose down before his feet, the hand on the
      // tiller, the other drawing the string up the stock to the nut.
      target = { hand: vec.scale(LONG_GUN.spanHand, H), dir: vec.normalize(LONG_GUN.spanDir) };
      intent[`${weapon.off}Hand`] = vec.add(target.hand, vec.scale(target.dir, LONG_GUN.spanFrom - LONG_GUN.spanStroke * stroke));
    } else if (kind === 'cylinder') {
      // A revolver: held low, muzzle down; for each chamber the support hand
      // to the pouch, to the chamber's mouth, then down on the rammer lever.
      const load = CYLINDER_LOAD;
      target = { hand: vec.scale(load.hand, H), dir: vec.normalize(load.dir) };
      const perChamber = weapon.spec.shot.reloadSeconds / (weapon.spec.shot.rounds ?? 1);
      const phase = ((weapon.reloaded ?? 0) / perChamber) % 1;
      const pouch = vec.scale(load.pouch, H);
      const mouth = vec.add(vec.add(target.hand, vec.scale(target.dir, load.mouth[0])), [0, load.mouth[1], 0]);
      const rammer = vec.add(vec.add(target.hand, vec.scale(target.dir, load.rammer[0])), [0, load.rammer[1], 0]);
      const ease = (value) => value * value * (3 - 2 * value);
      const [toMouth, toRammer, back] = load.phases;
      const offHand = phase < toMouth ? vec.lerp(pouch, mouth, ease(phase / toMouth))
        : phase < toRammer ? vec.lerp(mouth, rammer, ease((phase - toMouth) / (toRammer - toMouth)))
          : phase < back ? rammer
            : vec.lerp(rammer, pouch, ease((phase - back) / (1 - back)));
      intent[`${weapon.off}Hand`] = offHand;
    } else {
      // Reloading: the gun upright, the support hand ramming the ball home (a pistol held up before the chest, its short rod).
      const pistol = weapon.spec.hands === 'one';
      target = { hand: vec.scale(pistol ? LONG_GUN.pistolReloadHand : LONG_GUN.reloadHand, H), dir: [0.08, 1, 0] };
      const rod = pistol ? weapon.spec.length / LONG_GUN.ramFrom : 1;
      intent[`${weapon.off}Hand`] = vec.add(target.hand, vec.scale(target.dir, (LONG_GUN.ramFrom + LONG_GUN.ramStroke * stroke) * rod));
    }
    intent[`${main}Hand`] = target.hand;
    intent.bladeDir = target.dir;
    // The support hand is off the gun, on the ramrod.
    intent.twoHanded = false;
    intent.weaponArms = [main];
    intent.polearmRear = null;
    intent.weaponReach = null;
    intent.windingUp = false;
    return;
  }
  intent.weaponArms = oneHanded ? [main] : [main, weapon.off];
  intent.weaponReach = style.weaponGuard.reach ?? null;
  // Running, the hand is not held out before the shoulder: it swings back past it.
  if (fighter.runPose > 0 && !punch && !blocking) intent.weaponReach = (intent.weaponReach ?? POSE.weaponReach) * (1 - fighter.runPose) + WORLD.runMode.carry.reach * fighter.runPose;
  intent.polearmRear = weapon.spec.leadAhead && !oneHanded ? main : null;
  intent.windingUp = Boolean(stroke) && (stroke.load > 0 || stroke.t < stroke.spec.windup);
  // Swinging through, the arm goes as the stroke throws it (pose.js).
  intent.swinging = Boolean(stroke) && !intent.windingUp && stroke.t <= stroke.spec.extendUntil;
  if (off) offBladeIntent(world, fighter, intent, off, offStroke, blocker === off);
}

/**
 * A one-handed blade held out alone (no shield, no second blade), as this body holds it. The sword arm held out at its guard is
 * the shoulder holding the arm and the blade at the end of a long lever: what he cannot hold of it (stancefit.js armHold, his
 * arm's force against the weight, tired or fresh) the hand comes back in and down towards his hip (WORLD.heldOut.rest), the
 * point dropping. The free hand has its style's own guard (`offGuard.hand`, local in heights: the jian's sword-finger, jian zhi,
 * raised behind the head), held as high as his arm can keep it; and as the sword hand goes out from its guard the free hand
 * goes the other way, `offGuard.counter` of its distance (a counterweight, the arms turning against each other about the
 * shoulders so the trunk need not), back to its guard as the blade returns.
 */
function heldOut(fighter, weapon, intent, style, stroke, blocking) {
  const H = fighter.body.heightM;
  const spec = WORLD.heldOut;
  const main = `${weapon.main}Hand`;
  const guard = guardTargets(style, fighter.body);
  const steady = !stroke && !blocking && !fighter.runPose;
  const swordHold = armHold(fighter.body, weapon.spec.mass, fighter.stamina);
  if (steady && swordHold < 1) {
    const sign = weapon.main === 'l' ? 1 : -1;
    const rest = vec.scale([spec.rest[0], spec.rest[1], spec.rest[2] * sign], H);
    intent[main] = vec.lerp(rest, intent[main], swordHold);
    intent.bladeDir = vec.normalize(vec.lerp(spec.restDir, intent.bladeDir, swordHold));
  }
  const offGuard = style.offGuard;
  if (!offGuard || fighter.runPose > 0.5) return;
  const sign = weapon.off === 'l' ? 1 : -1;
  const own = vec.scale([offGuard.hand[0], offGuard.hand[1], offGuard.hand[2] * sign], H);
  const rest = vec.scale([spec.offRest[0], spec.offRest[1], spec.offRest[2] * sign], H);
  const hold = armHold(fighter.body, 0, fighter.stamina);
  let hand = vec.lerp(rest, own, hold);
  // (The counterweight: against the sword hand's travel out from its guard, fore and aft and across.)
  if (intent[main]) {
    const out = vec.sub(intent[main], guard.hand);
    hand = vec.add(hand, vec.scale([out[0], 0, out[2]], -(offGuard.counter ?? 0)));
  }
  intent[`${weapon.off}Hand`] = hand;
}

/** The hand and blade direction (local) a stroke wants now: along its path; a thrust's point steered at the mark from where the hand really is. */
function strokeTargets(fighter, weapon, stroke) {
  const t = stroke.load > 0 ? 0 : Math.max(0, stroke.t);
  // Leaning out of the saddle to his man (physics/mounted.js saddleReach), the stroke is the one he would make sitting up,
  // carried out and down with his shoulder (`shift`, his frame): its mark is where it is, the rest of it goes with him.
  // Bent to a man low before him (lowstrike.js), the same: the stroke he would make upright, carried down and out with his shoulder.
  const low = !fighter.mount && stroke.low && fighter.lowStrike ? stoopShift(fighter, fighter.lowStrike.stoop) : null;
  const shift = fighter.mount && !stroke.spec.couched ? fighter.seated?.reach?.shift ?? null : low;
  // From the saddle a cut goes down to a man below: the whole swing pitched down about the shoulder. (On foot, at a man low before him.)
  if ((fighter.mount || stroke.low) && stroke.spec.mode !== 'thrust') return pitchedSwing(fighter, weapon, stroke, t, shift);
  const target = bladeTargets(stroke.spec, t, shift ? vec.sub(stroke.aim, shift) : stroke.aim, fighter.body, weapon.spec);
  if (shift) target.hand = vec.add(target.hand, shift);
  // A thrust's point is steered at the target from wherever the hand really is (a couched one's line is held as it was set).
  if (stroke.spec.mode === 'thrust' && t >= stroke.spec.windup) {
    const line = vec.normalize(vec.sub(stroke.aim, toLocal(fighter, point(fighter.x, P[`${weapon.main}Hand`]))));
    // Couched, the point is kept on him while it is carried in, and its line held once it is driven.
    if (stroke.spec.couched) {
      // (On foot the hands angle it only so far across him; a rider keeps it on his man as the horse carries it.)
      if (!stroke.driven || !stroke.line || fighter.mount) stroke.line = fighter.mount ? line : withinSwing(line, stroke.spec.couched.swing);
      target.dir = stroke.line;
    } else target.dir = stroke.spec.hilt ? vec.scale(line, -1) : line;
  }
  return target;
}

/**
 * A swing at a mark further below the shoulder than a man on foot meets
 * one (a rider's cut down at a man on foot, or at a horse): the stroke made
 * as at a mark at the usual angle below the shoulder (WORLD.mount.swingPitch),
 * and the whole swing turned down about the shoulder to the real mark. From
 * the saddle at a man nearer than the cut is made at (closeCut), its path
 * drawn in toward him.
 */
function pitchedSwing(fighter, weapon, stroke, t, shift = null) {
  // (Leaning out, `shift`: the swing made from his shoulder sitting up, then carried out with it.)
  const moved = shift ?? [0, 0, 0];
  const shoulder = vec.sub(fighter.desired[P[`${weapon.main}Shoulder`]], moved);
  const aim = vec.sub(stroke.aim, moved);
  const toAim = vec.sub(aim, shoulder);
  const level = Math.hypot(toAim[0], toAim[2]);
  const delta = Math.atan2(-toAim[1], level) - WORLD.mount.swingPitch;
  if (delta <= 0 || level < 1e-6) {
    const flat = bladeTargets(closeCut(fighter, weapon, stroke.spec, aim, vec.length(toAim)), t, aim, fighter.body, weapon.spec);
    return { ...flat, hand: vec.add(flat.hand, moved) };
  }
  const axis = vec.cross([0, 1, 0], [toAim[0] / level, 0, toAim[2] / level]);
  const turn = (v, angle) => vec.scale(rotateAbout(v, axis, angle), vec.length(v));
  const virtualAim = vec.add(shoulder, turn(toAim, -delta));
  const target = bladeTargets(closeCut(fighter, weapon, stroke.spec, virtualAim, vec.length(toAim)), t, virtualAim, fighter.body, weapon.spec);
  return { ...target, hand: vec.add(vec.add(shoulder, turn(vec.sub(target.hand, shoulder), delta)), moved), dir: turn(target.dir, delta) };
}

/**
 * A cut from the saddle at a man nearer his shoulder (`distance` m to the mark) than a cut from the saddle is made at
 * (physics/mounted.js strokeDistance: the arm `easy` out and the blade's contact share), a man pressed against the
 * horse's flank: the swing's whole path, its windup and its follow-through, drawn in toward the place it meets him
 * (`aim`, his frame) by as much as he is nearer, no tighter than WORLD.mount.closeCut `least` of it. The arm makes a
 * short cut it can follow at a man beside the knee, where the wide one, laid for a man a blade's length out, comes round
 * late and over him (the hand cannot follow so tight a curve in the time the stroke has, and cuts across inside it). The
 * move as it is otherwise, and on foot.
 */
function closeCut(fighter, weapon, move, aim, distance) {
  if (!fighter.mount) return move;
  const spec = weapon.spec;
  const L = fighter.body.lengths;
  const share = contactShare(move, spec);
  const made = WORLD.mount.reach.easy * (L.upperArm + L.forearmToFist) + spec.length * share;
  const near = Math.max(WORLD.mount.closeCut.least, distance / made);
  if (near >= 1) return move;
  const H = fighter.body.heightM;
  const middleDir = move.mid ? vec.normalize(move.mid) : slerpDir(vec.normalize(move.from.dir), vec.normalize(move.to.dir), 0.5);
  // (Where the hand is as the blade meets him, in heights, as bladeTargets lays it.)
  const middle = vec.scale(vec.sub(aim, vec.scale(middleDir, spec.length * share)), 1 / H);
  const pull = (hand) => vec.add(middle, vec.scale(vec.sub(hand, middle), near));
  return { ...move, from: { ...move.from, hand: pull(move.from.hand) }, to: { ...move.to, hand: pull(move.to.hand) } };
}

/**
 * A couched line kept within `swing` rad either side of straight ahead: the
 * shaft runs back under the arm along the body, and with the heading held
 * (holdHeading) the hands can only angle it so far across him.
 */
function withinSwing(line, swing) {
  const yaw = Math.atan2(line[2], line[0]);
  if (Math.abs(yaw) <= swing) return line;
  const level = Math.hypot(line[0], line[2]);
  const held = Math.sign(yaw) * swing;
  return [Math.cos(held) * level, line[1], Math.sin(held) * level];
}

/**
 * The off hand's blade (two blades): along its own stroke, across the line
 * of a strike to meet it, or at its guard. Its arm is a weapon arm with its
 * own blade direction and swing (pose.js `offArm`).
 */
function offBladeIntent(world, fighter, intent, off, stroke, blocking) {
  const H = fighter.body.heightM;
  // (A stroke held on its man, a move's `holds`: kept out on him to its end, not brought back to the guard once it is out.)
  const extending = stroke && (stroke.t <= stroke.spec.extendUntil || (stroke.spec.holds && stroke.t <= stroke.spec.duration));
  let target;
  if (extending) target = strokeTargets(fighter, off, stroke);
  else if (blocking) target = interceptBlock(world, fighter, off) ?? { hand: vec.scale([0.2, 0.8, 0.08], H), dir: vec.normalize([0.15, 0.3, -1]) };
  else target = offGuardTargets(STYLES[fighter.style], fighter.body);
  intent[`${off.main}Hand`] = target.hand;
  intent.offArm = off.main;
  intent.offBladeDir = target.dir;
  intent.weaponArms = [...intent.weaponArms, off.main];
  intent.offWindingUp = Boolean(extending) && (stroke.load > 0 || stroke.t < stroke.spec.windup);
  intent.offSwinging = Boolean(extending) && !intent.offWindingUp;
}

/**
 * A second forearm gun fired with the first (a style's `paired`: { weapon,
 * within, every, settled, arc }): while the gun in use is up on a man, the
 * other arm takes its own: the nearest other man of the other side up
 * within `within` m and within `arc` rad of where the body faces (the arm
 * swings out no further), else the same man if he is within `within`. It
 * comes up on him (straight out from the shoulder), each arm aimed on its
 * own, and fires down that forearm's line as it points, a shot every
 * `every` s, once it is within `settled` rad of him. Its own spread, kick and
 * recoil as fire() gives any gun; no hands are needed (it is the arm).
 */
function pairedGun(world, fighter, intent, dt) {
  const paired = STYLES[fighter.style]?.paired;
  if (!paired) return;
  if (fighter.paired?.weapon.kind !== paired.weapon) fighter.paired = { weapon: createWeapon(paired.weapon), wait: paired.every / 2 };
  const gun = fighter.paired;
  gun.wait = Math.max(0, gun.wait - dt);
  gun.target = undefined;
  const weapon = fighter.weapon;
  const punch = fighter.punch;
  const aiming = weapon?.held && weapon.spec.ranged && (punch?.spec.path === 'aim' || fighter.aimAt !== undefined);
  const first = aiming ? world.fighters[punch?.spec.path === 'aim' ? punch.target : fighter.aimAt] : null;
  if (!first || first.state === 'out' || fighter.state !== 'up') return;
  const from = point(fighter.x, P.pelvis);
  const facing = yawRotate([1, 0, 0], fighter.yaw);
  const away = (other) => {
    const to = point(other.x, P.pelvis);
    return [to[0] - from[0], to[2] - from[2]];
  };
  const inReach = (other) => {
    const [x, z] = away(other);
    const distance = Math.hypot(x, z);
    return distance <= paired.within && (facing[0] * x + facing[2] * z) / Math.max(1e-6, distance) >= Math.cos(paired.arc ?? Math.PI);
  };
  let target = null;
  for (const other of world.fighters) {
    if (other === first || other.corner === fighter.corner || other.state !== 'up' || !inReach(other)) continue;
    if (!target || Math.hypot(...away(other)) < Math.hypot(...away(target))) target = other;
  }
  target ??= inReach(first) ? first : null;
  if (!target) return;
  gun.target = target.id;
  const mark = aimPoint(target, 'body');
  const side = gun.weapon.main;
  intent[`${side}Hand`] = raisedAim(fighter, toLocal(fighter, mark), gun.weapon).hand;
  const hand = point(fighter.x, P[`${side}Hand`]);
  gun.weapon.dir = vec.normalize(vec.sub(hand, point(fighter.x, P[`${side}Elbow`])));
  if (gun.wait > 0 || vec.dot(gun.weapon.dir, vec.normalize(vec.sub(mark, hand))) < Math.cos(paired.settled)) return;
  fire(world, fighter, gun.weapon, mark, target.id);
  gun.wait = paired.every;
}

/**
 * The fastest a weapon turns about the hand (rad/s): WORLD.weaponTurnLimit, and less the greater its moment of inertia
 * there (its mass × the gyration the swing's sag uses: a rod of its whole reach and its balance out from the hand), by
 * WORLD.weaponTurn's power law (Cross & Bower 2006). A light blade is the wrists' limit; a polearm, a great club, a
 * hammer on its haft, its own.
 */
export function turnLimit(spec) {
  const reach = spec.length + spec.handle;
  const inertia = spec.mass * ((reach * reach) / 12 + spec.balance * spec.balance);
  const turn = WORLD.weaponTurn;
  return Math.min(WORLD.weaponTurnLimit, turn.rate * (turn.inertia / Math.max(1e-6, inertia)) ** turn.power);
}

/**
 * Move the weapon with the hands, each substep. The wrists turn it towards
 * where the move points it, a spring as fast as its inertia allows (stiffer
 * with both hands on it), while its own weight pulls the point down. In two
 * hands, the off hand is held to the handle a grip behind the main one.
 */
function updateWeapon(fighter, h, weapon = fighter.weapon) {
  // (A staff's hands slide along it and either end strikes: physics/polegrip.js.)
  if (weapon.spec.slides || weapon.gripBase || weapon.braceLead !== undefined || weapon.chokeLead !== undefined) stepPoleGrip(fighter, weapon, strokeOf(fighter, weapon), STYLES[fighter.style], h);
  const spec = weapon.spec;
  if (spec.turret && fighter.mount) {
    stepTurret(fighter, weapon, weapon.turretMark ?? null, h);
    return;
  }
  const main = P[`${weapon.main}Hand`];
  const off = P[`${weapon.off}Hand`];
  const previous = weapon.dir;
  const able = fighter.state === 'up' || fighter.state === 'rising';
  // The off hand's blade (two blades) turns as its own intent says, in its one hand.
  const second = weapon === fighter.offWeapon;
  const bladeDir = second ? fighter.intent.offBladeDir : fighter.intent.bladeDir;
  let twoHands = false;
  if (fighter.intent.twoHanded && able && !second) {
    const gap = vec.length(vec.sub(point(fighter.x, main), point(fighter.x, off)));
    twoHands = gap < spec.spacing * 2.5;
    // (A hand changing its hold, to the half-sword or back off it, `gripAlong` where it held: on the weapon again only once it
    // has come to its new place, WORLD.halfGrip; till then the sword is in the one hand. Held there, it is held as any grip
    // is, the arms' lag taken up by the grip below.)
    if (spec.halfSword) {
      const wanted = offHandAlong(spec, weapon.half);
      const place = vec.add(point(fighter.x, main), vec.scale(previous, wanted));
      const from = vec.length(vec.sub(point(fighter.x, off), place));
      // (At the half-sword the hands are apart by the half blade: held while the off hand stays near its place, as near as an
      // ordinary grip's hands must be to each other.)
      if ((weapon.gripAlong ?? offHandAlong(spec)) !== wanted) twoHands = from < WORLD.halfGrip.retake;
      else if (weapon.half) twoHands = from < spec.spacing * 2.5;
      if (twoHands) weapon.gripAlong = wanted;
    }
  }
  const want = bladeDir && able ? yawRotate(bladeDir, fighter.yaw) : previous;
  const axis = vec.cross(previous, want);
  const sin = vec.length(axis);
  const angle = Math.atan2(sin, vec.dot(previous, want));
  const unit = sin > 1e-6 ? vec.scale(axis, 1 / sin) : [0, 0, 0];
  // As fast as his arms turn it (handling.js: a heavy weapon slowly in weak hands).
  const omega = spec.wrist.omega * (twoHands ? WORLD.twoHandWrist : 1) * (weapon.handling?.speed ?? 1);
  const zeta = spec.wrist.zeta;
  const strength = Math.max(0, fighter.motorScale);
  const reach = spec.length + spec.handle;
  const gyration = (reach * reach) / 12 + spec.balance * spec.balance;
  const sag = vec.scale(vec.cross(previous, [0, -1, 0]), (WORLD.gravity * spec.balance) / gyration);
  const drive = vec.scale(unit, omega * omega * strength * angle);
  const brake = vec.scale(weapon.spin, 2 * zeta * omega * Math.max(0.3, strength));
  weapon.spin = vec.add(weapon.spin, vec.scale(vec.add(vec.sub(drive, brake), sag), h));
  // Wrists turn a weapon no faster than this (rad/s), and a weapon heavier in the swing slower (turnLimit).
  const turnRate = vec.length(weapon.spin);
  const limit = turnLimit(spec);
  if (turnRate > limit) weapon.spin = vec.scale(weapon.spin, limit / turnRate);
  // Held to its limit, the weapon is behind where the stroke would have it: the stroke takes as long as the turn does.
  // Its pace (the stroke's clock, intentFor) is the limit over the turn the wrists would give it to close the angle
  // still left (ω × angle, the spring's own pace), at the most 1; it is 1 whenever the weapon keeps up.
  weapon.turnPace = turnRate > limit ? Math.min(1, Math.max(WORLD.weaponTurn.slowest, limit / Math.max(1e-6, omega * angle))) : 1;
  let dir = rotateAbout(previous, weapon.spin, h);
  if (able) {
    // The wrist bends only so far: a blade cannot point back into the
    // forearm holding it. Turned that far, the wrist stops it.
    const forearm = vec.normalize(vec.sub(point(fighter.x, main), point(fighter.x, P[`${weapon.main}Elbow`])));
    const back = Math.acos(Math.max(-1, Math.min(1, vec.dot(dir, forearm))));
    const across = vec.cross(forearm, dir);
    if (back > WORLD.limbTwist.wristBack && vec.length(across) > 1e-6) {
      const axisBack = vec.normalize(across);
      dir = turnAbout(forearm, axisBack, WORLD.limbTwist.wristBack);
      const further = vec.dot(weapon.spin, axisBack);
      if (further > 0) weapon.spin = vec.sub(weapon.spin, vec.scale(axisBack, further));
    }
  }
  if (twoHands) {
    // The off hand on the handle, shared by the hands' inverse masses.
    // A sword's hands keep their places on the grip. On a polearm the shaft
    // slides through the front hand: it holds the line wherever along the
    // shaft it is (short of the head), so a thrust driven by the rear hand
    // is not dragged back by a front arm that cannot reach any further.
    // (A move with the off hand up on the ricasso keeps it there while it lasts: weapons.js offHandAlong.)
    let along = offHandAlong(spec, weapon.half, strokeOf(fighter, weapon)?.spec);
    if (spec.leadAhead) {
      const reached = vec.dot(vec.sub(point(fighter.x, off), point(fighter.x, main)), dir);
      // (A staff is all shaft, both ends free: the front hand on whichever side of the other it is, short of either end.)
      along = weapon.gripBase ? slidingHandAlong(weapon, reached, spec.spacing * WORLD.grip.shortest, WORLD.grip.headClear) : Math.min(spec.strikeFrom - WORLD.grip.headClear, Math.max(spec.spacing * WORLD.grip.shortest, reached));
    }
    const handle = vec.add(point(fighter.x, main), vec.scale(dir, along));
    let offset = vec.sub(point(fighter.x, off), handle);
    // Drawn together a little each substep, never snapped: a big correction
    // here becomes speed, and speed fed back each substep explodes the arm.
    const gap = vec.length(offset);
    if (gap > WORLD.gripStep) offset = vec.scale(offset, WORLD.gripStep / gap);
    const wMain = fighter.invMass[main];
    const wOff = fighter.invMass[off];
    // Moved, not pushed: the previous positions move too, so a grip held
    // against the arms every substep adds no speed (a steady correction
    // otherwise becomes a huge, unbounded force on the hands).
    for (let index = 0; index < 3; index += 1) {
      const offShift = -offset[index] * (wOff / (wMain + wOff));
      const mainShift = offset[index] * (wMain / (wMain + wOff));
      fighter.x[off * 3 + index] += offShift;
      fighter.prev[off * 3 + index] += offShift;
      fighter.x[main * 3 + index] += mainShift;
      fighter.prev[main * 3 + index] += mainShift;
    }
  }
  weapon.twoHanded = twoHands;
  weapon.dir = dir;
  const tip = vec.add(point(fighter.x, main), vec.scale(dir, spec.length));
  // The hand's speed plus the blade turning about it (not a difference of
  // positions, which would count every contact correction as speed).
  weapon.tipVelocity = vec.add(handVelocityOf(fighter, main), vec.cross(weapon.spin, vec.scale(dir, spec.length)));
  weapon.tip = tip;
}

/**
 * The hand's own speed for a weapon contact: no faster than its muscles can
 * drive it. Contact corrections from bodies pressed together add apparent
 * speed to the particle that no blade really has. The cap is on the arm's
 * own speed, over what carries it (a horse, or his own body's run: a blow
 * struck running carries the run's speed on top of the arm's).
 */
export function handVelocityOf(fighter, index) {
  const velocity = point(fighter.v, index);
  const limit = fighter.body.topSpeed[index] * 1.15;
  // On a horse, the arm's own speed is capped and the horse's added: the blade moves with both. On foot, the body's over the ground.
  const carrier = fighter.carrier ?? (fighter.rootVelocity ? [fighter.rootVelocity[0], 0, fighter.rootVelocity[1]] : null);
  if (carrier) {
    const own = vec.sub(velocity, carrier);
    const ownSpeed = vec.length(own);
    return vec.add(carrier, ownSpeed > limit ? vec.scale(own, limit / ownSpeed) : own);
  }
  const speed = vec.length(velocity);
  return speed > limit ? vec.scale(velocity, limit / speed) : velocity;
}

/** Turn a unit vector by angular velocity × time (Rodrigues). */
function rotateAbout(v, angular, time) {
  const rate = vec.length(angular);
  const angle = rate * time;
  if (angle < 1e-9) return v;
  const k = vec.scale(angular, 1 / rate);
  const cos = Math.cos(angle);
  const sin = Math.sin(angle);
  const turned = vec.add(vec.add(vec.scale(v, cos), vec.scale(vec.cross(k, v), sin)), vec.scale(k, vec.dot(k, v) * (1 - cos)));
  return vec.normalize(turned);
}

/** The quaternion [x, y, z, w] turning unit vector a onto b. */
export function quatFromTo(a, b) {
  const d = vec.dot(a, b);
  if (d < -0.999999) {
    const axis = vec.normalize(Math.abs(a[0]) < 0.9 ? vec.cross([1, 0, 0], a) : vec.cross([0, 1, 0], a));
    return [axis[0], axis[1], axis[2], 0];
  }
  const c = vec.cross(a, b);
  const q = [c[0], c[1], c[2], 1 + d];
  const length = Math.hypot(...q);
  return q.map((value) => value / length);
}

function quatMultiply(a, b) {
  return [
    a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
    a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
    a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3],
    a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2],
  ];
}

export function quatRotate(q, v) {
  const u = [q[0], q[1], q[2]];
  const t = vec.scale(vec.cross(u, v), 2);
  return vec.add(vec.add(v, vec.scale(t, q[3])), vec.cross(u, t));
}

/** The shield's disc now: centre, facing and radius, off the forearm towards where the fighter faces. */
export function shieldDisc(fighter) {
  const spec = fighter.shield.spec;
  const elbow = point(fighter.x, P.lElbow);
  const hand = point(fighter.x, P.lHand);
  const forearm = vec.normalize(vec.sub(hand, elbow));
  const forward = yawRotate([1, 0, 0], fighter.yaw);
  let normal = vec.sub(forward, vec.scale(forearm, vec.dot(forward, forearm)));
  normal = vec.length(normal) > 1e-6 ? vec.normalize(normal) : forward;
  // Upright (a shaped shield is held so), and across it: the frame it is drawn and struck in.
  let up = vec.sub([0, 1, 0], vec.scale(normal, normal[1]));
  up = vec.length(up) > 1e-6 ? vec.normalize(up) : [0, 1, 0];
  // Locked in a wall (a testudo's front): square to the front, upright.
  if (fighter.shieldPose === 'wall' && fighter.defence?.name !== 'shieldBlock') {
    normal = forward;
    up = [0, 1, 0];
  }
  // Raised as a roof (a testudo): facing up, leaning forward; its length runs forward.
  if (fighter.shieldPose === 'roof' && fighter.defence?.name !== 'shieldBlock') {
    normal = vec.normalize(vec.add([0, 1, 0], vec.scale(forward, WORLD.shield.roofTilt)));
    up = vec.normalize(vec.sub(forward, vec.scale(normal, vec.dot(forward, normal))));
  }
  const across = vec.cross(up, normal);
  // A shaped shield is gripped at its middle; a round one rides the forearm.
  const centre = spec.shape ? vec.add(hand, vec.scale(normal, spec.offset)) : vec.add(vec.lerp(elbow, hand, 0.55), vec.scale(normal, spec.offset));
  return { centre, normal, up, across, radius: shieldReach(spec), spec };
}

/** Move a fighter bodily to stand with its root at (x, z), feet replanted. */
export function placeFighter(fighter, x, z = fighter.root[1]) {
  const dx = x - fighter.root[0];
  const dz = z - fighter.root[1];
  fighter.root = [x, z];
  for (let index = 0; index < fighter.x.length; index += 3) {
    for (const array of [fighter.x, fighter.prev]) {
      array[index] += dx;
      array[index + 2] += dz;
    }
  }
  plantFeet(fighter);
}

/**
 * Stand a fighter on terrain (an arena's `terrain`): at (x, z), facing `yaw`, on the floor
 * at height `floor` (the stance lifted to it, every part moved up by as much).
 */
export function placeOnFloor(fighter, x, z, floor, yaw) {
  placeFighter(fighter, x, z);
  const rise = floor - (fighter.lift ?? 0);
  for (let index = 1; index < fighter.x.length; index += 3) {
    fighter.x[index] += rise;
    fighter.prev[index] += rise;
  }
  fighter.lift = floor;
  fighter.yaw = yaw;
  plantFeet(fighter);
}

/**
 * Each man drawn up inside a solid (a house, a wall, a terrace's side) moved to the nearest open ground at the street's level
 * (within MUSTER_OPEN.rise of the floor where the line was drawn up), out to MUSTER_OPEN.reach m and inside the arena; a rider
 * with his horse's room about him (MUSTER_OPEN.rider), a man on foot his own (MUSTER_OPEN.foot); each a step clear of every
 * other man (MUSTER_OPEN.apart; riders `horses` apart), so that the men of one house do not all come out on one spot, and
 * none further toward the enemy than his place in the line (`ahead`).
 */
const MUSTER_OPEN = { reach: 16, step: 0.5, rise: 0.6, foot: 0.4, rider: 1.4, apart: 0.9, horses: 2.2, ahead: 0.3 };
function onOpenGround(fighters, arena, riding) {
  const terrain = arena.terrain;
  // (A spot moved to keeps a step clear of every other man, a rider a horse's room clear of every other rider.)
  const clearOfMen = (x, z, self, rider) => fighters.every((other) => other === self || Math.hypot(x - other.root[0], z - other.root[1]) >= (rider && riding(other.body.inputs) ? MUSTER_OPEN.horses : MUSTER_OPEN.apart));
  const open = (x, z, room) => {
    if (Math.abs(x) > arena.halfX - room || Math.abs(z) > arena.halfZ - room) return false;
    const floor = floorAt(terrain, x, z, MUSTER_OPEN.rise + 0.5);
    if (floor === null || floor === undefined || floor > MUSTER_OPEN.rise || floor < -MUSTER_OPEN.rise) return false;
    // (Asked above the floor by more than the room, or the ground he stands on is itself the solid he is in.)
    if (solidAt(terrain, x, floor + room + 0.1, z, room) || solidAt(terrain, x, floor + room + 1, z, room)) return false;
    return true;
  };
  for (const fighter of fighters) {
    const room = riding(fighter.body.inputs) ? MUSTER_OPEN.rider : MUSTER_OPEN.foot;
    const [x, z] = fighter.root;
    if (open(x, z, room)) continue;
    let spot = null;
    for (let reach = MUSTER_OPEN.step; reach <= MUSTER_OPEN.reach && !spot; reach += MUSTER_OPEN.step) {
      const around = Math.max(8, Math.ceil((2 * Math.PI * reach) / MUSTER_OPEN.step));
      for (let k = 0; k < around; k += 1) {
        const angle = (k / around) * 2 * Math.PI;
        const [sx, sz] = [x + Math.cos(angle) * reach, z + Math.sin(angle) * reach];
        // (Aside or back from his place, never toward the enemy: red faces +x.)
        const forward = fighter.corner === 'red' ? sx - x : x - sx;
        if (forward <= MUSTER_OPEN.ahead && open(sx, sz, room) && clearOfMen(sx, sz, fighter, room === MUSTER_OPEN.rider)) {
          spot = [sx, sz];
          break;
        }
      }
    }
    if (!spot) continue;
    placeOnFloor(fighter, spot[0], spot[1], floorAt(terrain, spot[0], spot[1], MUSTER_OPEN.rise + 0.5) ?? 0, fighter.yaw);
  }
}

// ---- Level mode: a man made over in place -------------------------------------------------

/** The headgear props a fighter's inputs ask for (worn, on his head). */
function wornProps(fighter) {
  return (fighter.body.inputs.accessories ?? []).filter((kind) => headgearOptions(outfitOf(fighter.body.inputs).kind).includes(kind)).map((kind) => ({ kind, owner: fighter.id, attached: true, x: point(fighter.x, P.head), v: [0, 0, 0], spin: [0, 0, 0], turn: [0, 0, 0], resting: false }));
}

/** His headgear props replaced by those his inputs now ask for, worn again. */
function refreshProps(world, fighter) {
  world.props = (world.props ?? []).filter((prop) => prop.owner !== fighter.id);
  world.props.push(...wornProps(fighter));
}

/**
 * Level mode: put a fighter in other clothes (a dead man's outfit, a helm taken off) where he stands.
 * His body is built again from `inputs` (masses, radii, gear: armour, helm, footing) and the weight of
 * what he holds put back on it; everything that has happened to him (wounds, blood, bones, stamina,
 * his weapon and where it points, his place and pose) is left as it is. The caller redraws him.
 */
export function reclothe(world, fighter, inputs) {
  const body = buildBody(inputs);
  fighter.body = body;
  fighter.invMass = body.masses.map((mass) => 1 / mass);
  fighter.radius = particleRadii(body);
  for (const weapon of [fighter.weapon, fighter.offWeapon]) {
    if (!weapon?.held || weapon.spec.mounted) continue;
    const second = weapon === fighter.offWeapon;
    if (second) addParticleMass(fighter, P.lHand, weapon.spec.mass);
    else {
      const shares = handShares(weapon.spec);
      addParticleMass(fighter, P[`${weapon.main}Hand`], weapon.spec.mass * shares.main);
      if (shares.off) addParticleMass(fighter, P[`${weapon.off}Hand`], weapon.spec.mass * shares.off);
    }
    weapon.handling = handling(body, weapon.spec);
  }
  if (fighter.shield) {
    addParticleMass(fighter, P.lHand, fighter.shield.spec.mass * 0.6);
    addParticleMass(fighter, P.lElbow, fighter.shield.spec.mass * 0.4);
  }
  fighter.capsuleCache = undefined;
  fighter.damageVersion += 1;
  // (Other armour: none of its wear, physics/armourwear.js.)
  fighter.armourWear = null;
  // (Other clothes keep heat in, and cost breath to move in, as they do: worked out again.)
  fighter.heat.kit = null;
  refreshProps(world, fighter);
}

/**
 * Level mode: a fighter made new where he is, as the same object (his id, corner, section and
 * arena kept): a body built from `inputs` with nothing wrong with it, standing at `at` = [x, y, z]
 * facing `yaw`. `shield`: undefined for what his style gives, null for none, or a shield kind.
 * What he had dropped lies no more; his headgear is on his head. The caller redraws him.
 */
export function reviveFighter(world, fighter, inputs, { at, yaw = fighter.yaw, shield } = {}) {
  const { id, corner, arena, spawn, dormant, walking, player } = fighter;
  const fresh = createFighter(inputs, { id, corner, x: at[0], facing: yaw, random: world.random });
  if (shield !== undefined && fresh.shield && fresh.shield.kind !== shield) {
    addParticleMass(fresh, P.lHand, -fresh.shield.spec.mass * 0.6);
    addParticleMass(fresh, P.lElbow, -fresh.shield.spec.mass * 0.4);
    fresh.shield = null;
  }
  if (shield && !fresh.shield) {
    const spec = SHIELDS[shield];
    fresh.shield = { kind: shield, spec, strain: undefined, wear: undefined };
    addParticleMass(fresh, P.lHand, spec.mass * 0.6);
    addParticleMass(fresh, P.lElbow, spec.mass * 0.4);
  }
  for (const key of Object.keys(fighter)) if (!(key in fresh)) delete fighter[key];
  Object.assign(fighter, fresh, { arena, spawn, dormant, walking, player });
  placeOnFloor(fighter, at[0], at[2], at[1], yaw);
  for (const piece of world.debris) if (piece.owner === id && !piece.taken) piece.taken = true;
  refreshProps(world, fighter);
}

/**
 * A man added to a world already made (Battle Mode's guards, battlegeneral.js armGenerals): built from `inputs` as
 * createWorld builds its men (the saddle weapon for a rider, his horse under him, his headgear on his head), the next id
 * on `corner`, standing at `at` = [x, z] facing `yaw`: on the relief where the field has some, on open ground where it has
 * buildings, hidden with his side if it lies in ambush. Returns him.
 */
export function joinWorld(world, inputs, { corner, at, yaw }) {
  const arena = world.arena;
  const riding = isMounted(inputs);
  const fighter = createFighter(riding ? ridingInputs(inputs) : inputs, { id: world.fighters.length, corner, x: at[0], facing: yaw, random: world.random });
  placeFighter(fighter, Math.max(-(arena.halfX - 0.4), Math.min(arena.halfX - 0.4, at[0])), Math.max(-(arena.halfZ - 0.4), Math.min(arena.halfZ - 0.4, at[1])));
  fighter.arena = arena;
  world.fighters.push(fighter);
  if (arena.terrain) onOpenGround([fighter], arena, isMounted);
  const works = worksOf(arena);
  const ground = works?.relief ? reliefAt(works, fighter.root[0], fighter.root[1]) : 0;
  if (ground !== 0 && !riding) placeOnFloor(fighter, fighter.root[0], fighter.root[1], ground, fighter.yaw);
  if (riding) world.horses.push(createHorse(fighter, world.horses.length, world.random));
  if (world.ambush?.corner === corner && !world.ambush.sprung) fighter.hidden = true;
  refreshProps(world, fighter);
  kindleTorches(world);
  return fighter;
}

function addConstraint(fighter, a, b, compliance) {
  const i = P[a];
  const j = P[b];
  const rest = vec.length(vec.sub(fighter.desired[i], fighter.desired[j]));
  fighter.constraints.push({ i, j, rest, compliance });
}

/** Gloved unless the fighter's inputs say otherwise. */
export function fistsOf(body) {
  return glovedFists(body.inputs) ? WORLD.fists.gloved : WORLD.fists.bare;
}

/**
 * @param arena half-sizes of the floor fighters can use, in x and z
 * (a ring is square; a subway platform long and narrow).
 */
const arenasOnGround = new WeakMap();

/**
 * An open-air place's floor as the land lies there (env/lie.js: the place's own near rolls, gentler where men fight),
 * as fieldworks `ground`: the arena with it added, the same object for the same arena and place (its works are
 * compiled once). An arena that already has ground of its own, a ring, or a place with no lie, is as it was.
 */
function arenaOnItsGround(arena, place) {
  if (!place || arena?.works?.ground) return arena;
  const field = envLieOf(place, arena);
  if (!field) return arena;
  let byPlace = arenasOnGround.get(arena);
  if (!byPlace) arenasOnGround.set(arena, (byPlace = new Map()));
  if (!byPlace.has(place)) byPlace.set(place, { ...arena, works: { ...(arena.works ?? {}), ground: [field] } });
  return byPlace.get(place);
}

/**
 * Whether a style makes a man a missile troop (a bowman, a gunner: drawn up and fought as shot), not a man of the line who
 * throws once before the lines meet (`ranged.line`: the legionary's pilum) and is drawn up with the foot.
 */
export function missileTroop(style) {
  return Boolean(style?.ranged) && !style.ranged.line;
}

export function createWorld(fighterInputs, { seed = 1, arena = { halfX: WORLD.ringHalf, halfZ: WORLD.ringHalf, ring: true }, rules = {}, formation = {}, place = null, climate = null, artillery = null, timeLimit = null, general = null } = {}) {
  arena = arenaOnItsGround(arena, place);
  // (The generator's state is a field of the world, `world.rng`: rngStepper.)
  const rng = { state: seed >>> 0 };
  const random = rngStepper(rng);
  const sides = fighterInputs.map((entry, index) => ({ inputs: entry.inputs ?? entry, corner: entry.corner ?? (index % 2 === 0 ? 'red' : 'blue') }));
  // With a gun in the fight, they start further apart: room for the gun to work, and to close.
  const gunFight = sides.some((side) => missileTroop(STYLES[side.inputs.style]));
  // A fight starts out of reach: a pair at least just beyond the longer weapon's reach (a lance's point does not start in a man's chest).
  const longest = Math.max(0, ...sides.map((side) => {
    const spec = WEAPONS[STYLES[ownStyle(side.inputs.style, side.inputs)]?.weapon];
    return spec && !spec.ranged ? spec.length + spec.handle * 0.5 : 0;
  }));
  // Mounted (`inputs.mounted`, for a man who rides, or bolted to his mount: horses.js isMounted), they start far enough apart to charge.
  const riding = isMounted;
  const mounted = sides.some((side) => riding(side.inputs));
  const apart = mounted ? Math.min(WORLD.mount.startApart, arena.halfX - 3) : Math.min(gunFight ? WORLD.gunStartApart : Math.max(WORLD.startApart, (longest + WORLD.startBeyondReach) / 2), arena.halfX - 0.6);
  const fighters = sides.map((side, index) => {
    const onRed = side.corner === 'red';
    const x = (onRed ? -1 : 1) * apart;
    // A rider with a short weapon takes his kit's saddle weapon (loadout.js ridingInputs: the knight's lance).
    return createFighter(riding(side.inputs) ? ridingInputs(side.inputs) : side.inputs, { id: index, corner: side.corner, x, facing: onRed ? 0 : Math.PI, random });
  });
  // Sides line up in rows facing each other: as many abreast as the floor
  // is wide, the rest in rows behind. The sides need not be the same size.
  // A level's `formation` per side: `front` (m from the centre to the first
  // row), `spacing` (m apart in a row), `rowSpacing`, `perRow`, and `loose` (m: each
  // stands up to this far off his place, a crowd rather than a rank).
  // `shootersFront` (m): the bows and guns form the front rows, the rest
  // behind them this far back (a gap to shoot over and fall back through).
  let wingOrder = null;
  for (const corner of ['red', 'blue']) {
    const everyone = fighters.filter((fighter) => fighter.corner === corner);
    const order = formation[corner];
    if (everyone.length < 2 && !order) continue;
    // `wings`: the riders stand on the flanks of the line, held, not in its rows (formation.js placeWings).
    // An army set up by the player (`placed`: muster.js) has a place in its `layout` for every man, riders
    // too: they wait where he put them, held all the same.
    // (A wing of some of its riders only, `wings.styles`: Surena's cataphracts held back while his horse archers ride and shoot.)
    const riders = order?.wings ? everyone.filter((fighter) => riding(fighter.body.inputs) && (!order.wings.styles || order.wings.styles.includes(fighter.body.inputs.style))) : [];
    const team = riders.length && !order.placed ? everyone.filter((fighter) => !riders.includes(fighter)) : everyone;
    // With riders in the fight, every team lines up at the charging distance: the foot in rows, the riders on their flanks.
    if (mounted && !order) {
      lineUpMounted(team, corner === 'red' ? -1 : 1, apart, arena, (fighter) => riding(fighter.body.inputs));
      continue;
    }
    // Teams line up closer than a pair: a crowd that runs in from further bunches and hits its own.
    const front = order?.front ?? (gunFight ? apart : WORLD.teamStartApart);
    const room = spacedRoom(team.map((fighter) => fighter.body.inputs), order, arena, front, riding);
    const spacing = (order?.spacing ?? WORLD.teamSpacing) * room.across;
    const rowSpacing = (order?.rowSpacing ?? WORLD.teamRowSpacing) * room.deep;
    const perRow = order?.perRow ?? Math.max(1, Math.floor((2 * (arena.halfZ - 0.5)) / spacing) + 1);
    const sign = corner === 'red' ? -1 : 1;
    const placeRows = (group, back) => group.forEach((fighter, index) => {
      const row = Math.floor(index / perRow);
      const inRow = Math.min(perRow, group.length - row * perRow);
      // A team with no order of its own (the sandbox's) stands with its lead in the middle of the line, the rest out from him.
      const slot = order ? index % perRow : centreOut(index % perRow, inRow);
      let across = (slot - (inRow - 1) / 2) * spacing;
      let x = sign * Math.min(arena.halfX - 0.4, front + back + row * rowSpacing);
      if (order?.loose) {
        across += (random() * 2 - 1) * order.loose;
        x += (random() * 2 - 1) * order.loose;
      }
      placeFighter(fighter, Math.max(-(arena.halfX - 0.4), Math.min(arena.halfX - 0.4, x)), Math.max(-(arena.halfZ - 0.4), Math.min(arena.halfZ - 0.4, across)));
    });
    // `layout`: each man's own place, [back, across] (m behind the front row, m across the field), in the
    // order the side was cast: a unit drawn up as it fought (the mandarin-duck squad), not rows of the same.
    if (order?.layout) {
      team.forEach((fighter, index) => {
        const [laidBack, laidAcross] = order.layout[index] ?? [order.layout.length, 0];
        const back = laidBack * room.deep;
        const across = laidAcross * room.across;
        const jitter = () => (order.loose ? (random() * 2 - 1) * order.loose : 0);
        const x = sign * (front + back) + jitter();
        placeFighter(fighter, Math.max(-(arena.halfX - 0.4), Math.min(arena.halfX - 0.4, x)), Math.max(-(arena.halfZ - 0.4), Math.min(arena.halfZ - 0.4, sign * across + jitter())));
      });
    } else if (order?.shootersFront !== undefined) {
      const shooting = (fighter) => missileTroop(STYLES[fighter.style]);
      const shooters = team.filter(shooting);
      const rest = team.filter((fighter) => !shooting(fighter));
      placeRows(shooters, 0);
      placeRows(rest, shooters.length ? Math.ceil(shooters.length / perRow) * rowSpacing + order.shootersFront : 0);
    } else placeRows(team, 0);
    if (riders.length) {
      // The foot line's width: its widest row, or, drawn up by a `layout`, as wide as its men's places reach across.
      const widest = Math.min(perRow, team.length);
      const width = order.layout ? 2 * room.across * Math.max(0, ...team.map((_, index) => Math.abs(order.layout[index]?.[1] ?? 0))) : (widest - 1) * spacing;
      // The most ground any one of the wing's horses needs (physics/mounted.js mountFootprint), and a knee's room beside it.
      const feet = riders.map((fighter) => mountFootprint(fighter.body.inputs));
      const horse = { length: Math.max(...feet.map((foot) => foot.length)), width: Math.max(WORLD.mount.avoid.clear, ...feet.map((foot) => foot.width)) };
      if (order.placed) for (const fighter of riders) fighter.wing = { held: true, side: Math.sign(fighter.x[P.pelvis * 3 + 2]) || 1 };
      else placeWings(riders, sign, order, { front, width }, arena, (fighter, x, z) => placeFighter(fighter, x, z), horse);
      wingOrder ??= order.wings;
    }
  }
  // Each side's general (sidegeneral.js: the man who leads, else its best equipped, as the cast gives him) at the middle of
  // its rear (rearGeneral); the man played, where the player chose another, in the middle of his own arm (centreGeneral).
  const inputsOf = (fighter) => sides[fighter.id].inputs;
  const generalOf = (corner) => {
    const team = fighters.filter((fighter) => fighter.corner === corner);
    return team[defaultGeneralIndex(team.map(inputsOf))] ?? null;
  };
  const played = general ? fighters.filter((fighter) => fighter.corner === general.corner)[general.index] ?? null : null;
  if (!rules.noStandards) {
    for (const corner of ['red', 'blue']) {
      const own = generalOf(corner);
      if (own && (!played || played.corner !== corner || played === own)) rearGeneral(fighters, own, formation[corner], arena, riding);
    }
  }
  if (general && !(played && !rules.noStandards && played === generalOf(general.corner))) centreGeneral(fighters, general, formation[general.corner], riding);
  for (const fighter of fighters) fighter.arena = arena;
  // A battle fought among buildings (`arena.terrain`: a town's houses, walls and terraces as solids): a man whose place in
  // the line falls where a house stands musters on the nearest open ground instead (onOpenGround).
  if (arena.terrain) onOpenGround(fighters, arena, riding);
  // On fieldworks with relief (a bank, a rampart, a hill: physics/fieldworks.js ditches), each man stood on the ground where he is
  // placed, not at y = 0 inside it (the stance snaps to the relief on the first step, and a body sunk a metre in is flung out).
  const works = worksOf(arena);
  if (works?.relief) {
    for (const fighter of fighters) {
      const ground = reliefAt(works, fighter.root[0], fighter.root[1]);
      if (ground !== 0 && !riding(fighter.body.inputs)) placeOnFloor(fighter, fighter.root[0], fighter.root[1], ground, fighter.yaw);
    }
  }
  // Headgear the outfit allows (a crest needs a kabuto; a headset no helmet).
  const props = fighters.flatMap((fighter) => (fighter.body.inputs.accessories ?? []).filter((kind) => headgearOptions(outfitOf(fighter.body.inputs).kind).includes(kind)).map((kind) => ({ kind, owner: fighter.id, attached: true, x: point(fighter.x, P.head), v: [0, 0, 0], spin: [0, 0, 0], turn: [0, 0, 0], resting: false })));
  // (`rules.noStandards`, level mode: no side raises a standard or forms up on a leader.)
  const standards = rules.noStandards ? {} : raiseStandards(fighters, random, inputsOf);
  // `rules`: a level's own (noPins: a man down gets up again; nobody holds him there).
  // Each rider's horse under him (physics/mounted.js).
  const horses = [];
  if (mounted) for (const fighter of fighters) if (riding(fighter.body.inputs)) horses.push(createHorse(fighter, horses.length, random));
  // The air of the place (`place`: its scene's key; WORLD.heat.climates): how fast a man sheds the heat of the fight there.
  // A battle fought in a scene another season shares (`climate`: its own key, the story's Liaodong battles on the Sarhu hills) gives its own air.
  // Its ground, by the place (`world.place`: audio/surface.js PLACE_SURFACE, what a step, a man down in the cold or a flame meets on the
  // flat): the world's own from its making, never the view's, so it plays out the same drawn or headless, heard or not.
  const world = { time: 0, fighters, events: [], rng, random, over: false, pendingImpulses: [], lastDt: 1 / 60, arena, props, debris: [], arrows: [], clashing: new Set(), rules, standards, horses, climate: climateOf(climate ?? place), place, screened: 0 };
  // A fight with weapons in it: someone came armed (a weapon in hand or a sidearm in his kit). A bout of bare hands (the ring, the
  // cage, a brawl) is not one, and no one in it draws a knife on a man who is down (finisher.js).
  world.armed = fighters.some((fighter) => fighter.weapon || fighter.body.gear.sidearm);
  // Wings of horse held on the flanks (formation.js moveWings): released when the foot lines close.
  if (wingOrder) world.wings = { release: wingOrder.release ?? WINGS.release, by: wingOrder.by ?? WINGS.by, review: 0 };
  // A side's baggage train on the field (`formation[corner].train`: { back }, m in from its own end of the floor, on the
  // middle line): where its horse archers go for fresh arrows when their quivers are empty (riding.js resupply).
  for (const corner of ['red', 'blue']) {
    const train = formation[corner]?.train;
    if (!train) continue;
    world.trains ??= {};
    world.trains[corner] = { at: [(corner === 'red' ? -1 : 1) * Math.max(0, arena.halfX - (train.back ?? 2)), train.across ?? 0] };
  }
  // Drilled men form up on their side's leader (formation.js).
  // A side drilled as a whole by the level's order (`formation[corner].drill`: Qi Jiguang's squads) forms up so too.
  if (!rules.noStandards) formUp(world, (corner) => (standards[corner] ? fighters[standards[corner].leader] : null), formation);
  // A side's discipline (`formation[corner].discipline`, 0..1): a fact about that army, set by the level (ai.js AI.morale).
  world.discipline = Object.fromEntries(['red', 'blue'].map((corner) => [corner, formation[corner]?.discipline ?? 0]));
  // A side's quarter (`formation[corner].quarter`, 0..1): how often its men spare an enemy who yields or lies helpless once
  // the fight has gone out of him (ai.js AI.quarter); unset, ai.js's default (most men spared). A fact about that army.
  world.quarter = Object.fromEntries(['red', 'blue'].map((corner) => [corner, formation[corner]?.quarter]));
  // A side lying in ambush (`formation[corner].ambush`: { signal } s; Cajamarca's Spaniards in the halls' doorways): its
  // men hidden (`hidden`: unseen by the other side, waiting) until the signal or until one of them strikes (ai.js springAmbush).
  for (const corner of ['red', 'blue']) {
    const ambush = formation[corner]?.ambush;
    if (!ambush) continue;
    world.ambush = { corner, signal: ambush.signal ?? 0, sprung: false, cursor: 0 };
    for (const fighter of fighters) if (fighter.corner === corner) fighter.hidden = true;
  }
  // A side that has already come a long way over the same ground before the floor begins (`formation[corner].marched`:
  // { metres, pace } m/s): Agincourt's French had crossed ~250 m of soaked plough before they reached the English, of which
  // the floor holds the last few dozen. Each man on foot arrives as that walk left him: its slog through the mud where he
  // stands (fieldworks.js slogCost: the work of drawing his legs out at every step, his armour's weight in it), his armour's
  // cost to move in and the heat it keeps in (physics/heat.js stepHeat: a closed visor, a breastplate on his breathing), and
  // what he got back as he went (his recovery, hampered as it is in that kit). The same physics as the walk on the floor,
  // run for the ground that is off it; nothing set by hand.
  for (const fighter of fighters) {
    const march = formation[fighter.corner]?.marched;
    if (march && !fighter.mount) marchBefore(world, fighter, march);
  }
  // A side come in worn (WORLD.worn: `formation[corner].worn`, thirst, the march, no sleep): his bar short at the start, his
  // recovery (physics/heat.js heatRecovery) and his reading of blows (ai.js) slowed. A side taken by surprise
  // (`formation[corner].surprised` s, WORLD.surprise): each man unaware till his own moment within it (by his place in the
  // side's order, the golden ratio's spread: no draw), or till struck or come close to (ai.js thinkAll).
  const order = { red: 0, blue: 0 };
  for (const fighter of fighters) {
    const side = formation[fighter.corner];
    const nth = order[fighter.corner] ?? 0;
    if (fighter.corner in order) order[fighter.corner] += 1;
    if (side?.worn > 0) {
      fighter.worn = Math.min(1, side.worn);
      fighter.stamina *= 1 - WORLD.worn.stamina * fighter.worn;
    }
    if (side?.surprised > 0) fighter.unawareUntil = side.surprised * ((nth * 0.6180339887) % 1);
  }
  // The guns standing on the field, each with its crew (`artillery`: physics/artillery.js), and a wall's scaling ladders as
  // things that stand, are pushed off and are raised (physics/ladders.js), from the arena's works.
  world.artillery = createArtillery(world, artillery);
  world.siegeLadders = createLadders(world, arena);
  // A battle's own length (s) before it is judged on the strength each side has left (battleend.js BATTLE_END.timeLimit):
  // one fought after a long approach across the field has that walk and the fight's own time.
  world.timeLimit = timeLimit;
  // Each side's starting formation, kept for the Original order (command.js).
  recordStartPlaces(world);
  // A torch carried lit: the fire's state, so its touch is stepped (physics/flame.js searClothes).
  kindleTorches(world);
  return world;
}

/** A walk of `metres` at `pace` m/s over the ground where he stands, before the fight: what it costs him (formation `marched`). */
function marchBefore(world, fighter, { metres, pace }) {
  const works = worksOf(world.arena);
  const sunk = works ? footSink(works, fighter, fighter.root[0], fighter.root[1]) : 0;
  const kept = [...fighter.rootVelocity];
  fighter.rootVelocity = [pace, 0];
  const step = 0.5;
  heatMark(fighter);
  for (let time = 0; time < metres / pace; time += step) {
    if (sunk > 0) fighter.stamina = Math.max(0, fighter.stamina - slogCost(fighter, sunk) * step);
    stepHeat(world, fighter, step);
    fighter.stamina = Math.min(1, fighter.stamina + WORLD.staminaRecovery * fighter.body.aerobic * heatRecovery(fighter) * recoveryShare(fighter.stamina) * step);
    heatMark(fighter);
  }
  fighter.rootVelocity = kept;
}

/**
 * How much wider (`across`) and deeper (`deep`) than its order says a side (`team`: its men's inputs, `riding(inputs)` one
 * who rides) stands at the start (SPACING; muster.js drawUp draws the level's order up by it too): `foot`, or `horse`
 * for a side mostly of riders, but no wider nor deeper than its floor holds (`arena`: its ranks or its layout's places within
 * the floor's sides, its rear rank short of its end, `front` m from the middle): squeezed, a factor down to 1, the order as
 * written (a scene of little room, a town's street or a fort's beach, keeps its men on its floor). A side the player placed
 * man by man (`placed`: muster.js, its places already spaced there) stands where he put it, and an ambush where it was laid
 * (Cajamarca's halls: scenarios.js drawnApart leaves it too).
 */
export function spacedRoom(team, order, arena, front, riding) {
  if (order?.placed || order?.ambush || !team.length) return { across: 1, deep: 1 };
  const riders = team.filter(riding).length;
  const scale = riders * 2 > team.length ? SPACING.horse : SPACING.foot;
  const fits = (wanted, room) => (wanted > 1e-6 ? Math.min(scale, Math.max(1, room / wanted)) : scale);
  // (A horse needs a length's room from the floor's edge: formation.js placeWings keeps its wings 1-1.2 m in.)
  const margin = riders ? 1.2 : 0.6;
  const sideRoom = arena.halfZ - margin;
  const endRoom = arena.halfX - margin - front;
  if (order?.layout) {
    const laid = team.map((_, index) => order.layout[index] ?? [order.layout.length, 0]);
    return { across: fits(Math.max(...laid.map(([, across]) => Math.abs(across))), sideRoom), deep: fits(Math.max(...laid.map(([back]) => back)), endRoom) };
  }
  const spacing = order?.spacing ?? WORLD.teamSpacing;
  const rowSpacing = order?.rowSpacing ?? WORLD.teamRowSpacing;
  const across = order?.perRow ? fits(((Math.min(order.perRow, team.length) - 1) * spacing) / 2, sideRoom) : scale;
  const perRow = order?.perRow ?? Math.max(1, Math.floor((2 * sideRoom) / (spacing * across)) + 1);
  // (Its rows as createWorld lays them: the shooters' first where they stand before the rest, `shootersFront` m between.)
  const shooters = order?.shootersFront === undefined ? 0 : team.filter((inputs) => missileTroop(STYLES[inputs.style])).length;
  const rows = Math.ceil(shooters / perRow) + Math.ceil((team.length - shooters) / perRow);
  const gap = shooters && shooters < team.length ? order.shootersFront : 0;
  return { across, deep: fits((rows - 1) * rowSpacing, endRoom - gap) };
}

/**
 * The place (0 at one end of a line of `count`) of the `index`th man of a team that forms on its lead: the lead in the
 * middle, then one on either side in turn, outward. Six stand 6 4 2 1 3 5; five 4 2 1 3 5.
 */
export function centreOut(index, count) {
  const middle = Math.floor(count / 2);
  return index % 2 ? middle - (index + 1) / 2 : middle + index / 2;
}

/**
 * A team in a fight with riders in it, in one line `apart` m from the middle (`sign`: -1 for red):
 * the men on foot abreast at the team spacing, rows behind at the row spacing; the riders on the
 * flanks, alternating sides outward; those who do not fit across the field in a rank behind the
 * foot. A team of riders only is a line abreast, further ranks behind (WORLD.mount.line).
 */
function lineUpMounted(team, sign, apart, arena, rides) {
  // (Each at its room, SPACING: the riders' a horse's, the foot's a man's.)
  const { margin } = WORLD.mount.line;
  const spacing = WORLD.mount.line.spacing * SPACING.horse;
  const rankBack = WORLD.mount.line.rankBack * SPACING.horse;
  const footSpacing = WORLD.teamSpacing * SPACING.foot;
  const footRowSpacing = WORLD.teamRowSpacing * SPACING.foot;
  const foot = team.filter((fighter) => !rides(fighter));
  const riders = team.filter(rides);
  const across = arena.halfZ - margin;
  const at = (fighter, back, z) => placeFighter(fighter, sign * Math.min(arena.halfX - 0.4, apart + back), Math.max(-across, Math.min(across, z)));
  // The foot: as many abreast as the field is wide, the rest in rows behind.
  const perRow = Math.max(1, Math.floor((2 * (arena.halfZ - 0.5)) / footSpacing) + 1);
  foot.forEach((fighter, index) => {
    const row = Math.floor(index / perRow);
    const inRow = Math.min(perRow, foot.length - row * perRow);
    at(fighter, row * footRowSpacing, (centreOut(index % perRow, inRow) - (inRow - 1) / 2) * footSpacing);
  });
  const width = foot.length ? (Math.min(perRow, foot.length) - 1) * footSpacing : 0;
  const rows = Math.ceil(foot.length / perRow);
  const flanks = [];
  if (foot.length) {
    for (let step = 1; (width / 2 + step * spacing) <= across; step += 1) flanks.push(-(width / 2 + step * spacing), width / 2 + step * spacing);
  }
  // Left and right in turn, the inner places first; the rest behind.
  const wings = riders.slice(0, flanks.length);
  wings.forEach((fighter, index) => at(fighter, 0, flanks[index]));
  const behind = riders.slice(wings.length);
  const perRank = Math.max(1, Math.floor((2 * across) / spacing) + 1);
  const wanted = foot.length ? Math.max(0, rows - 1) * footRowSpacing + rankBack : 0;
  // Ranks that do not fit on the floor behind close up (to a horse's length nose to tail: physics/mounted.js mountFootprint),
  // and only then does the first come forward; never two horses on one spot against the floor's end.
  const ranks = Math.ceil(behind.length / perRank);
  const deepest = arena.halfX - 0.4 - apart;
  const length = Math.max(0, ...behind.map((fighter) => mountFootprint(fighter.body.inputs).length));
  const along = ranks > 1 ? Math.max(length, Math.min(rankBack, (deepest - wanted) / (ranks - 1))) : rankBack;
  const firstRank = Math.min(wanted, deepest - (ranks - 1) * along);
  behind.forEach((fighter, index) => {
    const rank = Math.floor(index / perRank);
    const inRank = Math.min(perRank, behind.length - rank * perRank);
    at(fighter, firstRank + rank * along, ((index % perRank) - (inRank - 1) / 2) * spacing);
  });
}

/**
 * The man played as his side's general (`general`: { corner, index }, the
 * index'th of that side) stands in the middle of his own arm, as a general
 * led from among his men (AI.general: not before them, nor off on a flank):
 * he changes places with the man of his arm (the horse, the shot or the foot)
 * nearest its middle. Not for a side too small to have a general, nor one
 * drawn up man by man (a `layout`: each place a man's part in his squad).
 */
function centreGeneral(fighters, general, order, riding) {
  const team = fighters.filter((fighter) => fighter.corner === general.corner);
  const me = team[general.index];
  if (!me || team.length < WORLD.standard.minSide || order?.layout) return;
  const armOf = (fighter) => (riding(fighter.body.inputs) ? 'horse' : missileTroop(STYLES[fighter.style]) ? 'shot' : 'foot');
  const arm = team.filter((fighter) => armOf(fighter) === armOf(me));
  const middle = [0, 0];
  for (const fighter of arm) {
    middle[0] += fighter.root[0] / arm.length;
    middle[1] += fighter.root[1] / arm.length;
  }
  const fromMiddle = (fighter) => Math.hypot(fighter.root[0] - middle[0], fighter.root[1] - middle[1]);
  const centre = arm.reduce((best, fighter) => (fromMiddle(fighter) < fromMiddle(best) ? fighter : best));
  if (centre === me) return;
  const [mine, theirs] = [[...me.root], [...centre.root]];
  placeFighter(me, theirs[0], theirs[1]);
  placeFighter(centre, mine[0], mine[1]);
  [me.wing, centre.wing] = [centre.wing, me.wing];
}

/**
 * A side's general (sidegeneral.js) at the middle of its rear: SIDE_GENERAL `behind` m behind its rearmost man (its wings of
 * horse aside), across from its middle, as a general kept back from the press to see and command. Not on a side too small to
 * have a general, nor one drawn up man by man (a `layout`: each man's place the battle's own, or the player's). Where the
 * floor ends before that spot, he changes places with the man of his arm nearest it. Off a wing, he is held there no longer.
 */
function rearGeneral(fighters, me, order, arena, riding) {
  const team = fighters.filter((fighter) => fighter.corner === me.corner);
  if (team.length < WORLD.standard.minSide || order?.layout) return;
  const others = team.filter((fighter) => fighter !== me);
  const body = others.filter((fighter) => !fighter.wing);
  const men = body.length ? body : others;
  const enemies = fighters.filter((fighter) => fighter.corner !== me.corner);
  if (!men.length) return;
  const mean = (list) => list.reduce((sum, fighter) => [sum[0] + fighter.root[0] / list.length, sum[1] + fighter.root[1] / list.length], [0, 0]);
  const middle = mean(men);
  const ahead = me.corner === 'red' ? [1, 0] : [-1, 0];
  const theirs = enemies.length && order?.facing !== 'ahead' ? mean(enemies) : [middle[0] + ahead[0], middle[1] + ahead[1]];
  const length = Math.hypot(theirs[0] - middle[0], theirs[1] - middle[1]) || 1;
  const forward = [(theirs[0] - middle[0]) / length, (theirs[1] - middle[1]) / length];
  const rear = Math.min(...men.map((fighter) => (fighter.root[0] - middle[0]) * forward[0] + (fighter.root[1] - middle[1]) * forward[1]));
  const back = rear - SIDE_GENERAL.behind - (riding(me.body.inputs) ? SIDE_GENERAL.mounted : 0);
  const spot = [middle[0] + forward[0] * back, middle[1] + forward[1] * back];
  // (A horse a length in from the floor's edge, as the wings stand: formation.js placeWings.)
  const edge = riding(me.body.inputs) ? 1.2 : 0.4;
  const room = [arena.halfX - edge, arena.halfZ - edge];
  const inside = [Math.max(-room[0], Math.min(room[0], spot[0])), Math.max(-room[1], Math.min(room[1], spot[1]))];
  const wing = me.wing;
  me.wing = undefined;
  // (Where the floor ends nearer, as far back as it lets him: a pace behind his rear rank at the least, a horse's length more.)
  const clear = rear - ((inside[0] - middle[0]) * forward[0] + (inside[1] - middle[1]) * forward[1]);
  if (clear >= SIDE_GENERAL.least + (riding(me.body.inputs) ? SIDE_GENERAL.mounted : 0)) {
    placeFighter(me, inside[0], inside[1]);
    return;
  }
  // (No room behind his men: the man of his arm nearest the spot gives him his place and takes the general's.)
  const arm = men.filter((fighter) => riding(fighter.body.inputs) === riding(me.body.inputs));
  if (!arm.length) {
    placeFighter(me, inside[0], inside[1]);
    return;
  }
  const near = (fighter) => Math.hypot(fighter.root[0] - spot[0], fighter.root[1] - spot[1]);
  const partner = arm.reduce((best, fighter) => (near(fighter) < near(best) ? fighter : best));
  const [mine, theirsAt] = [[...me.root], [...partner.root]];
  placeFighter(me, theirsAt[0], theirsAt[1]);
  placeFighter(partner, mine[0], mine[1]);
  partner.wing = wing;
}

/**
 * Each side big enough has a leader: one who leads (`inputs.leads`), else
 * its best-equipped man (sidegeneral.js). Where his
 * faction has a standard, he bears it, in his hands in place of his weapon or
 * worn on his back. Returns { corner: { leader, kind, colour } }.
 */
function raiseStandards(fighters, random, inputsOf = (fighter) => fighter.body.inputs) {
  const standards = {};
  for (const corner of ['red', 'blue']) {
    const team = fighters.filter((fighter) => fighter.corner === corner);
    if (team.length < WORLD.standard.minSide) continue;
    // One who led in life leads here, and bears the standard (Joan her banner); else the best equipped (sidegeneral.js).
    const leader = team[defaultGeneralIndex(team.map(inputsOf))];
    standards[corner] = { leader: leader.id };
  }
  // Each flag in its own colour where both sides have one and they differ; else each side's banner, or its corner's.
  const colours = Object.fromEntries(Object.entries(standards).map(([corner, { leader }]) => [corner, FACTIONS[factionOf(fighters[leader].body.inputs)]?.standard?.colour]));
  const ownColours = Boolean(colours.red && colours.blue && colours.red !== colours.blue);
  for (const [corner, entry] of Object.entries(standards)) {
    const leader = fighters[entry.leader];
    const standard = FACTIONS[factionOf(leader.body.inputs)]?.standard;
    const colour = leader.body.inputs.standardColour ?? leader.body.inputs.outfit?.banner ?? (ownColours ? colours[corner] : undefined) ?? WORLD.standard.colours[corner];
    Object.assign(entry, { kind: standard?.weapon ?? null, colour });
    if (!standard) continue;
    // A shooter leading men who mostly shoot (horse archers, a line of crossbows) fights as they do: his bow kept in his
    // hands, the standard worn up his back (WORLD.standard.shooters). Given it to hold, he would have no way to fight
    // but to ride or walk at them with its pole.
    const team = fighters.filter((fighter) => fighter.corner === corner && fighter !== leader);
    const shoots = (fighter) => missileTroop(STYLES[fighter.style]);
    const shootersLed = shoots(leader) && team.filter(shoots).length > WORLD.standard.shooters * team.length;
    if (standard.worn || shootersLed) {
      leader.wornStandard = { kind: standard.weapon, colour };
      continue;
    }
    if (leader.weapon) {
      const shares = handShares(leader.weapon.spec);
      addParticleMass(leader, P[`${leader.weapon.main}Hand`], -leader.weapon.spec.mass * shares.main);
      if (shares.off) addParticleMass(leader, P[`${leader.weapon.off}Hand`], -leader.weapon.spec.mass * shares.off);
      leader.weapon = null;
    }
    // (Two blades: the short one put away; the standard takes both hands.)
    if (leader.offWeapon) {
      addParticleMass(leader, P[`${leader.offWeapon.main}Hand`], -leader.offWeapon.spec.mass);
      leader.offWeapon = null;
    }
    armFighter(leader, standard.weapon, { random, shield: false });
    leader.weapon.colour = colour;
  }
  return standards;
}

/**
 * A worn standard comes loose from a fallen leader's back and lies where he
 * fell, to be taken up in the hands.
 */
export function shedStandard(world, fighter) {
  const worn = fighter.wornStandard;
  if (!worn || worn.shed) return null;
  worn.shed = true;
  const spec = WEAPONS[worn.kind];
  const debris = {
    id: world.debris.length, kind: 'weapon', weapon: worn.kind, owner: fighter.id, colour: worn.colour, x: vec.add(point(fighter.x, P.neck), [0, 0.2, 0]),
    v: [...point(fighter.v, P.neck)], q: quatFromTo([0, 1, 0], [0, 1, 0]), spin: [1.5, 0, 1], radius: spec.radius * 1.6, axis: [0, 1, 0], half: (spec.length + spec.handle) / 2, resting: false,
  };
  world.debris.push(debris);
  world.events.push({ time: world.time, kind: 'disarmed', fighter: fighter.id, weapon: worn.kind, point: debris.x, effects: [`the ${spec.label.toLowerCase()} falls`] });
  return debris;
}

/**
 * A weapon laid on the floor by no one (the training yard's bow): dropped from a little above `at` = [x, z] (m) so that it
 * settles as any loose weapon does, to be taken up. `offered`: it is there to be taken, so the special button offers it
 * whatever is in his hands (control.js looseNearby). Returns the debris.
 */
export function layWeapon(world, kind, at, { offered = false, height = 0.25, yaw = 0 } = {}) {
  const spec = WEAPONS[kind];
  const floor = world.arena?.terrain ? floorAt(world.arena.terrain, at[0], at[1], 5) : 0;
  const debris = {
    id: world.debris.length, kind: 'weapon', weapon: kind, owner: null, x: [at[0], (Number.isFinite(floor) ? floor : 0) + height, at[1]],
    v: [0, 0, 0], q: quatFromTo([0, 1, 0], [Math.cos(yaw), 0, -Math.sin(yaw)]), spin: [0, 0, 0], radius: spec.radius * 1.6, axis: [0, 1, 0],
    half: (spec.length + spec.handle) / 2, resting: false, offered: offered || undefined,
  };
  world.debris.push(debris);
  return debris;
}

// ---- Frames -------------------------------------------------------------

export function point(array, index) {
  return [array[index * 3], array[index * 3 + 1], array[index * 3 + 2]];
}
/** point, written into `into`. */
function pointInto(into, array, index) {
  into[0] = array[index * 3];
  into[1] = array[index * 3 + 1];
  into[2] = array[index * 3 + 2];
}
function setPoint(array, index, value) {
  array[index * 3] = value[0];
  array[index * 3 + 1] = value[1];
  array[index * 3 + 2] = value[2];
}
export function toWorld(fighter, local) {
  const turned = yawRotate(local, fighter.yaw);
  // On horseback his stance is lifted to the saddle (`lift`, physics/mounted.js).
  return [fighter.root[0] + turned[0], turned[1] + (fighter.lift ?? 0), fighter.root[1] + turned[2]];
}
export function toLocal(fighter, world) {
  return yawRotate([world[0] - fighter.root[0], world[1] - (fighter.lift ?? 0), world[2] - fighter.root[1]], -fighter.yaw);
}

/**
 * Who this fighter is fighting: the one it has chosen to focus on (an AI's
 * pick in a team fight), or else the nearest opponent still in it.
 */
export function opponentFor(world, fighter) {
  const focus = fighter.focus === undefined ? null : world.fighters[fighter.focus];
  // (The player locked on a man who is no enemy, a civilian or an ally: `focusAny`, control.js.)
  if (focus && (hostile(focus, fighter) || fighter.focusAny) && inFight(focus)) return focus;
  return nearestOpponent(world, fighter);
}

export function nearestOpponent(world, fighter) {
  // In a step, from its grid (crowdgrid.js): the same man a walk over everyone finds, from among those near him.
  const at = point(fighter.x, P.pelvis);
  const gridded = crowdNearest(world, at[0], at[2], (other) => (hostile(other, fighter) && inFight(other) ? vec.length(vec.sub(point(other.x, P.pelvis), at)) : Infinity));
  if (gridded !== undefined) return gridded;
  let best = null;
  let bestDistance = Infinity;
  for (const other of world.fighters) {
    if (!hostile(other, fighter) || !inFight(other)) continue;
    const distance = vec.length(vec.sub(point(other.x, P.pelvis), point(fighter.x, P.pelvis)));
    if (distance < bestDistance) {
      best = other;
      bestDistance = distance;
    }
  }
  return best;
}

// ---- Commands -----------------------------------------------------------

/** Where on the target a strike aims: the head, the body, or the lead thigh. */
export function aimPoint(target, zone, spec = null) {
  if (zone === 'head') return point(target.x, P.head);
  // His horse: its chest (the part that comes first), if he is mounted.
  if (zone === 'horse' && target.mount) return vec.lerp(target.mount.capsules[0].a, target.mount.capsules[0].b, 0.6);
  // His blade (a beat at it, to knock it off the line): its middle; empty-handed, his body.
  if (zone === 'blade' && target.weapon?.held && !target.weapon.spec.mounted) {
    return vec.add(point(target.x, P[`${target.weapon.main}Hand`]), vec.scale(target.weapon.dir, target.weapon.spec.length * 0.5));
  }
  if (zone === 'legs') return vec.lerp(point(target.x, P.lHip), point(target.x, P.lKnee), 0.55);
  // The places a weapon art is laid on (weaponarts.js chooseArt): his throat (under the chin, between the neck and the head); his
  // weapon hand (else his right); his left armpit (high on his side under the arm, at the edge of his chest, where the plates
  // part: physics/gaps.js); his shield's face (else his legs); his shins (a sweep at the feet).
  if (zone === 'throat') return vec.lerp(point(target.x, P.neck), point(target.x, P.head), 0.35);
  // (His sights: the front of his head at his eyes, where a closed helm's slits are, an open helmet's face; physics/gaps.js visor.)
  if (zone === 'sights') return vec.add(point(target.x, P.head), vec.scale(yawRotate([1, 0, 0], target.yaw), target.body.lengths.headRadius * 0.8));
  if (zone === 'hand') return point(target.x, P[`${target.weapon?.held ? target.weapon.main : 'r'}Hand`]);
  // (His groin: between his hips at their height and out at the front of his belly, under the fauld; the inside of his left
  // thigh, high on it and turned to the other leg: the half-sword's low marks, physics/gaps.js groin.)
  if (zone === 'groin') return vec.add(vec.lerp(point(target.x, P.lHip), point(target.x, P.rHip), 0.5), vec.scale(yawRotate([1, 0, 0], target.yaw), target.body.segments.trunk.skinRadius * 0.7));
  if (zone === 'thigh') {
    const high = vec.lerp(point(target.x, P.lHip), point(target.x, P.lKnee), 0.15);
    const inward = vec.sub(point(target.x, P.rHip), point(target.x, P.lHip));
    const width = vec.length(inward);
    return width > 1e-6 ? vec.add(high, vec.scale(inward, (target.body.segments.lThigh.skinRadius * 0.9) / width)) : high;
  }
  if (zone === 'armpit') {
    const side = vec.sub(point(target.x, P.lShoulder), point(target.x, P.rShoulder));
    const width = vec.length(side);
    const chest = vec.lerp(point(target.x, P.pelvis), point(target.x, P.neck), 0.8);
    return width > 1e-6 ? vec.add(chest, vec.scale(side, (target.body.segments.trunk.skinRadius * 0.85) / width)) : chest;
  }
  if (zone === 'shield') return target.shield ? shieldDisc(target).centre : aimPoint(target, 'legs');
  if (zone === 'shins') return vec.lerp(point(target.x, P.lKnee), point(target.x, P.lFoot), 0.45);
  // (The body: the chest, `bodyAt` of the way from his hips to his neck, unless the move cuts lower: a wheel's flat arc at his waist;
  // a level cut (levelCut) across his belly, between his hips and his ribs, where the trunk cut's waist is softest
  // (BLADES.trunkCut waistLow..waistHigh): the do of kenjutsu, the Fechtbücher's Mittelhau to the flank, the naginata's sweep.)
  const waist = BLADES.trunkCut;
  return vec.lerp(point(target.x, P.pelvis), point(target.x, P.neck), spec?.bodyAt ?? (levelCut(spec) ? (waist.waistLow + waist.waistHigh) / 2 : 0.6));
}

/** How far (m) a couched point is from its man's front, along the lance (Infinity with no man or no lance). */
export function couchedGap(world, fighter, punch) {
  const target = punch.target === null ? null : world.fighters[punch.target];
  const weapon = fighter.weapon;
  if (!target || !weapon?.held) return Infinity;
  return vec.dot(vec.sub(aimPoint(target, punch.zone), weapon.tip), weapon.dir) - target.body.segments.trunk.skinRadius;
}

/**
 * A couched point near enough its man to drive it home: the gap from the
 * point to his front, along the lance, no more than `couched.lead` of what
 * the drive closes (the hand's `drive` and the two closing on each other
 * for the drive's time), so the point meets him well into the drive, as
 * it goes fastest. With no man to carry it at, it is driven at once.
 */
function couchedNear(world, fighter, punch) {
  const target = punch.target === null ? null : world.fighters[punch.target];
  const weapon = fighter.weapon;
  if (!target || !weapon?.held) return true;
  const spec = punch.spec;
  const gap = couchedGap(world, fighter, punch);
  const closing = (fighter.rootVelocity[0] - target.rootVelocity[0]) * weapon.dir[0] + (fighter.rootVelocity[1] - target.rootVelocity[1]) * weapon.dir[2];
  return gap <= spec.couched.lead * (spec.couched.drive + Math.max(0, closing) * (spec.extendUntil - spec.windup));
}

/**
 * Throw a strike (any attack in MOVES) at the opponent. The zone defaults to
 * the move's first. Returns false if the fighter cannot throw it now.
 */
/**
 * Whether a place ([x, y, z]) is before a man in the saddle: within WORLD.mount.arc of his horse's line, where he can
 * strike and guard (behind him, or square beside him, his arm and eye cannot come round); on the side of the arm he
 * strikes or guards with (`hand`, 'r' or 'l': his weapon's, by default; null: neither, what is before him), out to
 * WORLD.mount.armSide, square beside him and a little past. A man on foot: anywhere.
 */
export function inRiderArc(fighter, at, hand = fighter.weapon?.held ? fighter.weapon.main : 'r') {
  const horse = fighter.mount;
  if (!horse) return true;
  const dx = at[0] - horse.at[0];
  const dz = at[2] - horse.at[1];
  const length = Math.hypot(dx, dz);
  // (So near the horse's middle he is over it, not beside it: let be.)
  if (length < 0.3) return true;
  // (His right: the horse's yawRotate of [0, 0, -1].)
  const right = -Math.sin(horse.yaw) * dx - Math.cos(horse.yaw) * dz;
  const armSide = hand === 'l' ? right < 0 : hand === 'r' ? right > 0 : false;
  return (Math.cos(horse.yaw) * dx - Math.sin(horse.yaw) * dz) / length >= Math.cos(armSide ? WORLD.mount.armSide : WORLD.mount.arc);
}

export function throwPunch(world, fighter, type, zone = null, { heavy = false, at = null, riposte = false, coil = 0, gap = false, man = null } = {}) {
  const spec = MOVES[type];
  if (spec?.kind === 'rush' || spec?.kind === 'clinch' || spec?.kind === 'shoot') return perform(world, fighter, type);
  // Set for horse: only a short jab (physics/setpoint.js).
  if (fighter.brace && braceForbids(fighter, spec)) return false;
  // Thrown at a place (`at`, the player's aim): at whoever stands there, or at the empty air. At a place on a man named (`man`:
  // the finisher's, a place on the man on the floor), at him: a comrade's hips nearer the place than the fallen man's are not
  // what the point is put to (finisher.js).
  const target = man ?? (at ? manNear(world, fighter, at, WORLD.aimedAtWithin) : opponentFor(world, fighter));
  // The blade it is struck with (two blades: the one in the striking hand).
  const blade = spec?.path === 'blade' ? bladeFor(fighter, spec) : null;
  // The weapon's own work in the stroke (physics/effort.js: its inertia or mass against the move's reference weapon), and raising
  // one heavier than heavyFrom is work in proportion to its mass, whichever is more.
  // (and the harder, the weaker he is for it: handling.js)
  const lift = blade?.held ? Math.max(blade.spec.mass / WORLD.weapons.heavyFrom, swingEffort(blade.spec, fighter.body.reach, spec)) / (blade.handling?.speed ?? 1) : 1;
  // A bow's draw is what the bow stores at the draw he makes (physics/effort.js bowShotCost), not the move's one price.
  const bow = spec?.path === 'aim' && fighter.weapon?.held && fighter.weapon.spec.drawN ? fighter.weapon : null;
  // (A weapon art draws none: the surge it spends pays for it, weaponarts.js.)
  const cost = spec && !spec.art ? (bow ? bowShotCost(bow.spec, bow.handling?.drawEnergy) : spec.cost * (heavy ? WORLD.heavy.costFactor : 1) * lift) : 0;
  // An empty gun is not fired: the same button starts loading it (no mark needed).
  if (spec?.path === 'aim' && fighter.weapon?.held && fighter.weapon.spec.shot && !fighter.weapon.loaded) {
    if (fighter.state === 'up' && !fighter.punch) fighter.reloading = true;
    return false;
  }
  const drain = cost / fighter.body.aerobic;
  // On his knees by his own choice (the player's crawl), or fighting on from the ground with a leg gone (fightFromGround), a
  // blow of the hand is still his: low and weak (WORLD.crawl.strike).
  const fromKnees = fighter.crawling && (fighter.player || fighter.groundFight) && spec?.kind === 'strike' && spec.limb?.endsWith('Hand') && spec.path !== 'aim';
  // Nothing with a limb he has lost (a hand or an arm cut off or broken, a leg gone: maiming.js).
  if (spec?.kind === 'strike' && limbGone(fighter, spec.limb)) return false;
  // On a ladder his hands are on its rungs: he strikes only from its head, over the walk's edge (physics/ladders.js).
  if (fighter.climbing && !fighter.climbing.top) return false;
  // (Told to hold his fire, command.js giveFireOrder, or the fight's first seconds, command.js keepOrders `openingHoldUntil`: no arrow, bolt or ball
  // loosed; the man played is his own master.)
  if (spec?.path === 'aim' && (fighter.holdFire || world.time < (world.openingHoldUntil ?? 0)) && !fighter.player) return false;
  // Flinching from a near miss (physics/suppression.js): no blow begun and no shot, until it passes (the man played: his own master).
  if (fighter.flinch > 0 && !fighter.player) return false;
  if (!spec || spec.kind !== 'strike' || (!target && !at) || fighter.punch || fighter.committed > 0 || fighter.throwing || fighter.pistolling || fighter.state !== 'up' || (fighter.crawling && !fromKnees) || fighter.netted || fighter.pain || (fighter.stamina < drain && !overdraws(fighter)) || (spec.bash && !fighter.shield)) return false;
  // From the saddle only what is before him (WORLD.mount.arc: inRiderArc): nothing behind, nor square beside him.
  if (fighter.mount && !inRiderArc(fighter, at ?? point(target.x, P.pelvis), spec.limb?.[0])) return false;
  // A blade caught in a wolf-brush's branches strikes nothing until it is free (physics/brush.js).
  if (blade && fighter.caught && blade === caughtBlade(fighter)) return false;
  const aimZone = fromKnees ? 'legs' : spec.zones.includes(zone) ? zone : spec.zones[0];
  // A wild swinger's aim wanders off the mark.
  // A heavy weapon is hard to steer: past heavyFrom its blows wander (`heavyAimJitter` m per unit of mass over).
  // (Couched, the body carries it: only `couched.wander` of that, the point bobbing with his stride.)
  const heft = blade?.held ? Math.max(0, blade.spec.mass / WORLD.weapons.heavyFrom - 1) * (spec?.couched ? spec.couched.wander : 1) : 0;
  // His skill: how near the mark his blow goes (a point needs it most; a gun aims by its own spread).
  const laid = skillScatter(fighter, spec, (STYLES[fighter.style]?.aimJitter ?? 0) + WORLD.weapons.heavyAimJitter * heft) * (spec?.art ? WORLD.skill.artScatter : 1);
  // A point thrust by hand at a man on his feet goes `fightScatter` of a novice's way off however skilled the hand: he moves
  // in the instant it travels (a couched lance has its own wander; a man down, or a weapon art laid with care, keeps still).
  const moving = blade?.held && spec.mode === 'thrust' && !spec.couched && !spec.art && target?.state === 'up' ? WORLD.skill.aimError.point * WORLD.skill.fightScatter : 0;
  const jitter = Math.max(laid, moving);
  // What of it is the weapon's weight, and its reach: the hands set the weapon's line to within an angle (WORLD.skill
  // `holdAngle`), and its point is off by that angle times how far out of the hand it is, as his scatter narrows with
  // skill (skillScatter). A point that wanders so finds a gap in armour the less (BLADES.gaps.size): a dagger's point,
  // a hand's breadth out, goes where it is put; a sword's a metre out a little off; a polearm's or a spear's, two to
  // four metres out, more (the user's call, 2026-11-11: the gap found by a physical quantity, not by the weapon). (A point
  // laid in by a hand on the blade or on the man, a move's `placed`: the half-sword's, the stab from the hold: none, the
  // hand is by the point.)
  const reach = blade?.held && spec.placed === undefined ? WORLD.skill.holdAngle * blade.spec.length * Math.min(1, 2 * (1 - (fighter.body.skill ?? 0.5))) : 0;
  const wander = (heft > 0 ? skillScatter(fighter, spec, WORLD.weapons.heavyAimJitter * heft) : 0) + reach;
  // (`gap`: a point laid for where his armour parts at that zone, BLADES.gaps.aimFor: the armpit, the throat.)
  const gapMark = gap && spec.mode === 'thrust' ? BLADES.gaps.aimFor[aimZone] : null;
  const mark = at ?? aimPoint(target, gapMark ?? aimZone, spec);
  const aimed = jitter > 0 ? vec.add(mark, [0, 1, 2].map(() => (world.random() * 2 - 1) * jitter)) : mark;
  fighter.punch = {
    type, spec, zone: aimZone, t: 0, age: 0, aim: toLocal(fighter, aimed), target: target?.id ?? null, landed: false, peakSpeed: 0, limb: P[spec.limb],
    heavy, load: heavy ? WORLD.heavy.loadSeconds : 0,
    // Made without the lunge's step (ai.js AI.pointRoom: his man already about the point).
    planted: false,
    // A place in the world: the strike follows it as he turns to it.
    at: at ? aimed : null,
    // How far off his mark it went (a couched point carried in keeps it as it follows him).
    miss: vec.sub(aimed, mark),
    // How far an untrained hand turns the blade off true (rad): the edge meeting at a slant, the point off its line.
    edgeTilt: edgeTilt(world, fighter, spec),
    wander,
    // What the stroke gains as it goes, named here (unset) so that every stroke has one shape.
    riposte: undefined, finisher: undefined, with: undefined, burst: undefined, drove: undefined, stopped: undefined, through: undefined, driven: undefined,
    fired: undefined, drawn: undefined, hits: undefined, line: undefined, quick: undefined, rideOffset: undefined, low: undefined, rangeOff: undefined,
    // From his knees (the player's crawl: WORLD.crawl.strike): the blow's mass behind it is this share.
    weak: undefined,
    // Beaten through a lighter blade's parry (beatenThrough): the share of its speed it kept, the mass behind it so much less.
    beaten: undefined,
    // The share of its turn the trunk is wound back first (`coil`: a weapon art's, or the player's blow from a side, control.js).
    coil: coil || spec.coil || undefined,
    // What the stroke cost him (a miss costs a share of it again to brake: WORLD.miss).
    drain,
  };
  // A riposte: struck as the other blade (or the guard) takes his.
  if (riposte) fighter.punch.riposte = true;
  if (fromKnees) fighter.punch.weak = WORLD.crawl.strike;
  // Two blades at once (`with`: the other hand's move, `withDelay` s behind):
  // its own stroke, aimed at its own zone, the same scatter off the mark.
  const second = spec.with ? MOVES[spec.with] : null;
  if (second && fighter.offWeapon?.held && bladeFor(fighter, second) !== blade) {
    const secondZone = second.zones[0];
    const secondMark = at ?? aimPoint(target, secondZone);
    const secondAim = vec.add(secondMark, vec.sub(aimed, mark));
    fighter.punch.with = { type: spec.with, spec: second, zone: secondZone, t: -(spec.withDelay ?? 0), age: 0, aim: toLocal(fighter, secondAim), target: target?.id ?? null, landed: false, load: 0, at: at ? secondAim : null, edgeTilt: fighter.punch.edgeTilt, heavy: false, beaten: undefined };
    fighter.stats.dual = (fighter.stats.dual ?? 0) + 1;
  }
  if (blade && blade === fighter.offWeapon) fighter.stats.offStrikes = (fighter.stats.offStrikes ?? 0) + 1;
  drawStamina(fighter, drain);
  fighter.stats.thrown += 1;
  if (heavy) world.events.push({ time: world.time, kind: 'heavy', attacker: fighter.id, punch: type, effects: [] });
  // Heard: a blow loaded with everything he has (a heavy one) comes with a grunt.
  if (heavy && world.ear) soundVoice(world, fighter, 'effort', 1);
  return true;
}

/**
 * How far off the mark (m, each way) a blow of this kind goes in his hands,
 * from the scatter it has anyway (`scatter`: a wild swinger's, a heavy
 * weapon's) and his skill: as it is at an ordinary 0.5, narrowing to none at
 * 1; below 0.5 a novice's error is added, up to WORLD.skill.aimError at 0 (a
 * point, a thrust with a spear or a rapier, wants the most precision). A
 * gun's spread answers to skill where it is fired (ranged.js).
 */
export function skillScatter(fighter, spec, scatter) {
  if (!spec || spec.path === 'aim') return scatter;
  const skill = fighter.body.skill ?? 0.5;
  const blade = spec.path === 'blade' ? bladeFor(fighter, spec) : null;
  const held = blade?.held ? blade.spec : null;
  const kind = !held ? 'hand' : spec.mode === 'thrust' ? 'point' : held.harm?.swing?.cut ? 'blade' : 'blunt';
  return scatter * Math.min(1, 2 * (1 - skill)) + WORLD.skill.aimError[kind] * Math.max(0, 1 - 2 * skill);
}

/**
 * An untrained hand turns a blade in the stroke: the edge meets at a slant
 * and slaps with the flat, the point arrives off its line and skids. Below
 * an ordinary skill (0.5) each blow's edge is this far off true (rad), up
 * to WORLD.skill.edgeTilt at 0 (a few degrees short of flat); at 0.5 and
 * above the edge runs true. Drawn per blow, only for the untrained.
 */
function edgeTilt(world, fighter, spec) {
  const untrained = Math.max(0, 1 - 2 * (fighter.body.skill ?? 0.5));
  if (!untrained || spec?.path !== 'blade' || !fighter.weapon?.held) return 0;
  const [least, most] = WORLD.skill.edgeTilt;
  return untrained * (least + (most - least) * world.random());
}

/**
 * Whoever stands nearest a place the player aims at, within `within` m of it (on the floor), or null: an enemy first
 * (a man of the other side who is in the fight), then anyone else (a civilian, a prisoner, a team-mate, a man lying
 * crawling or out), who is a little further for it (`WORLD.aimedAtOthers` m). A player can strike at anything.
 */
export function manNear(world, fighter, at, within) {
  let best = null;
  let bestScore = Infinity;
  for (const other of world.fighters) {
    if (other === fighter || other.dormant || other.fled) continue;
    const distance = Math.hypot(other.x[P.pelvis * 3] - at[0], other.x[P.pelvis * 3 + 2] - at[2]);
    const score = distance + (hostile(other, fighter) && inFight(other) ? 0 : WORLD.aimedAtOthers);
    if (distance <= within && score < bestScore) {
      best = other;
      bestScore = score;
    }
  }
  return best;
}

/** The man nearest this one within `range` m, enemy or not (a civilian, a prisoner, a team-mate), awake or lying; null if none. */
export function nearestAnyone(world, fighter, range) {
  let best = null;
  let bestScore = Infinity;
  for (const other of world.fighters) {
    if (other === fighter || other.dormant || other.fled || other.state === 'out') continue;
    const distance = Math.hypot(other.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], other.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]);
    // An enemy before a bystander at about the same distance.
    const score = distance + (hostile(other, fighter) ? 0 : WORLD.aimedAtOthers);
    if (distance <= range && score < bestScore) {
      best = other;
      bestScore = score;
    }
  }
  return best;
}

/** The blocks a guard is held with. */
export const BLOCKS = new Set(['guard', 'weaponBlock', 'shieldBlock']);

/** The block he holds: his shield, his weapon across, or his arms. */
export function blockFor(fighter) {
  if (fighter.shield) return 'shieldBlock';
  if (fighter.weapon?.held && STYLES[fighter.style]?.defences?.weaponBlock) return 'weaponBlock';
  return 'guard';
}

/**
 * The guard held (WORLD.guardHeld; the player's button, an AI's keepGuard): the block stays up, put back as each one runs out
 * (not over a strike he is throwing), set to meet the blow coming at him from `striker` (as he reads it: WORLD.guardRead) while
 * he has the breath (`spentBelow`), else held where it is.
 */
export function holdGuard(world, fighter, striker) {
  // A weapon held up in the line past WORLD.deflect holdFor: his arms come down, however he means to keep it there.
  if (guardHold(fighter, world.time) <= 0) {
    if (BLOCKS.has(fighter.defence?.name) || fighter.defence?.name === 'parry') fighter.defence = null;
    return;
  }
  const from = striker && fighter.stamina >= WORLD.guardHeld.spentBelow ? striker.id : null;
  if (!fighter.punch && !fighter.defence) perform(world, fighter, blockFor(fighter), { from, held: true });
  // (A blow begun while the block was already up: the block goes to meet it.)
  else if (BLOCKS.has(fighter.defence?.name) && from !== null && fighter.defence.from !== from) {
    fighter.defence.from = from;
    fighter.defence.cover = undefined;
  }
}

/**
 * Whether the stroke `attacker` is making at `defender` cannot be deflected (WORLD.deflect; the red mark over him, perilmark.js):
 * a weapon's blow too heavy for the defender's blade to stop where they would meet (beatenThrough: its effective mass out
 * near its head, at `strikeAt` of its length, against his blade's at its middle, braced), or a lance couched on a horse
 * (the horse's weight behind it). Only against a man whose guard is a deflect; a shot or an arrow is never one at all.
 */
export function undeflectable(attacker, defender) {
  const punch = attacker.punch;
  if (!punch || punch.landed || punch.target !== defender.id) return false;
  return tooHeavyToDeflect(attacker, punch, defender);
}

/**
 * Whether a weapon's blow landing on the man played is deflected all the same (registerWeaponImpact): his deflect fresh and in
 * its window, the striker within WORLD.deflect `arc` of where he faces, and the stroke not too heavy for his blade.
 */
function assistedDeflect(world, attacker, punch, defender) {
  if (!defender.player || !deflecting(defender, world.time) || tooHeavyToDeflect(attacker, punch, defender)) return false;
  const dx = attacker.x[P.pelvis * 3] - defender.x[P.pelvis * 3];
  const dz = attacker.x[P.pelvis * 3 + 2] - defender.x[P.pelvis * 3 + 2];
  const off = Math.atan2(-dz, dx) - defender.yaw;
  return Math.abs(Math.atan2(Math.sin(off), Math.cos(off))) <= WORLD.deflect.arc;
}

/** The rule of undeflectable for a stroke (whatever its state): also what a clash asks before it calls a meeting a deflect. */
function tooHeavyToDeflect(attacker, punch, defender) {
  if (punch.spec.path !== 'blade' || !deflectsWith(defender)) return false;
  const blade = bladeFor(attacker, punch.spec);
  if (!blade?.held) return false;
  if (punch.spec.couched && attacker.mount) return true;
  const arm = (fighter) => fighter.body.lengths.upperArm + fighter.body.lengths.forearmToFist;
  const theirs = effectiveMassAt(blade.spec, attacker.body.limbKg[`${blade.main}Arm`] * 0.6, blade.spec.length * WORLD.deflect.strikeAt, arm(attacker));
  const mine = effectiveMassAt(defender.weapon.spec, defender.body.limbKg[`${defender.weapon.main}Arm`] * 0.6, defender.weapon.spec.length * 0.5, arm(defender));
  return beatenThrough(theirs, mine) > 0;
}

/**
 * A weapon stroke that met nothing (WORLD.miss): the weapon carries on and he must brake it himself, committed the longer
 * the heavier it swings, and out of breath by a share of the stroke's cost again.
 */
function overswing(fighter, punch) {
  const spec = punch.spec;
  if (spec.path !== 'blade' || punch.landed || punch.stopped || punch.beaten || spec.couched) return;
  const blade = bladeFor(fighter, spec);
  if (!blade?.held) return;
  const rule = WORLD.miss;
  // (Against the katana whatever the move's own reference: a hammer's move is measured against a hammer for its cost.)
  const heft = Math.min(rule.cap, strokeHeft(blade.spec, fighter.body.reach, { mode: spec.mode }));
  const seconds = rule.seconds * Math.sqrt(Math.max(0, heft)) * (spec.mode === 'thrust' ? rule.thrust : 1);
  fighter.committed = Math.max(fighter.committed ?? 0, seconds);
  drawStamina(fighter, (punch.drain ?? 0) * rule.breath);
}

/**
 * The share of its speed a blow keeps through a blade met across its line (its striking `mass` and the parrying blade's, both
 * effective there: the one-dimensional collision, the parrier's side braced by BLADES.beatThrough.braced), if it beats through
 * (keeps `from` or more); else 0, and the blade stops it.
 */
function beatenThrough(mass, against) {
  const rule = BLADES.beatThrough;
  const braced = against * rule.braced;
  const kept = (mass - BLADES.clashRestitution * braced) / (mass + braced);
  return kept >= rule.from ? kept : 0;
}

/** Whether an event is a blow taken on a block of his: on his arms or shield, fended off by his blade, or parried by it. */
function blockerOf(event) {
  if (event.kind === 'blocked') return event.defender;
  if (event.kind === 'bladeBlock') return event.attacker;
  if (event.kind === 'parry' || event.kind === 'beatenThrough') return event.fighter;
  // A deflect's meeting is paid by the man deflected, not the man who deflected it (WORLD.deflect).
  if (event.kind === 'deflect') return event.attacker;
  return undefined;
}

/** Each blow taken on a block this step, anyone's, costs its blocker stamina by its energy (WORLD.guardHeld.perJoule). */
function payForBlocks(world) {
  const events = world.events;
  if ((world.blockCursor ?? 0) > events.length) world.blockCursor = events.length;
  for (let index = world.blockCursor ?? 0; index < events.length; index += 1) {
    const event = events[index];
    const blocker = world.fighters[blockerOf(event)];
    if (!blocker || blocker.body.gear.machine) continue;
    // (A shield's block has its impulse and closing speed: the energy is half their product over 1 + restitution.)
    const energy = event.energy ?? 0.5 * (event.impulse ?? 0) * (event.speed ?? 0) / (1 + WORLD.restitution);
    if (energy > 0) drawStamina(blocker, energy * WORLD.guardHeld.perJoule / blocker.body.aerobic);
  }
  world.blockCursor = events.length;
}

/** Start a whole-body move (rush, clinch) or a defence. */
export function perform(world, fighter, name, { side = world.random() < 0.5 ? 1 : -1, from = null, held = false } = {}) {
  if (fighter.state !== 'up' || fighter.netted) return false;
  // Gathering for a leap over a man on the floor, or in its flight: neither a blow nor a guard (physics/stepover.js).
  if (fighter.jump?.over !== undefined && fighter.jump.phase !== 'land') return false;
  // His shield lost, he covers up with his arms.
  if (name === 'shieldBlock' && !fighter.shield) name = 'guard';
  // His shield knocked out of line: it cannot be brought to meet this one.
  if (name === 'shieldBlock' && fighter.shieldOpen > world.time) return false;
  // His blade caught in a wolf-brush (physics/brush.js): it cannot be brought across to meet a blow.
  if ((name === 'weaponBlock' || name === 'parry') && fighter.caught) return false;
  // Set for horse: no dodge, no guard, no blow but a short jab (physics/setpoint.js).
  if (fighter.brace && braceForbids(fighter, MOVES[name], Boolean(DEFENCES[name]))) return false;
  if (DEFENCES[name]) {
    // The player's dodge or block takes breath (the plain guard held up does not); he may go into the overdraft for it.
    // (`held`: a block kept up as a held guard, paid for by the second instead: WORLD.guardHeld.)
    if (fighter.player && name !== 'guard' && !held) drawStamina(fighter, WORLD.overdraft.defenceCost / fighter.body.aerobic);
    // `from`: who the strike comes from, for a block that goes to meet it.
    // (`cover`: the arm a held guard puts on the blow's line, coverArms.)
    fighter.defence = { name, t: 0, seconds: DEFENCES[name].seconds, side, from, cover: undefined };
    if (name === 'guard') fighter.guardHigh = DEFENCES.guard.seconds;
    if (name === 'slip') {
      fighter.slip = DEFENCES.slip.seconds;
      fighter.slipSide = fighter.defence.side;
    }
    return true;
  }
  if (name === 'pin') return startPin(world, fighter);
  const spec = MOVES[name];
  const target = opponentFor(world, fighter);
  if (!spec || !target || fighter.punch || fighter.rush || (fighter.stamina < spec.cost / fighter.body.aerobic && !fighter.player)) return false;
  if (spec.kind === 'rush') {
    fighter.rush = { t: 0, duration: spec.duration, hit: false };
    // (Heard: a charge goes in with the whole of him, and he shouts it.)
    if (world.ear) soundVoice(world, fighter, 'effort', 1);
  } else if (spec.kind === 'shoot') {
    // A shot at his legs: the level change and the drive in at his hips, decided when it gets there (grappling.js shootStep).
    if (!shootable(fighter, target)) return false;
    fighter.rush = { t: 0, duration: spec.duration, hit: false, shoot: target.id };
    world.events.push({ time: world.time, kind: 'shoot', attacker: fighter.id, defender: target.id, effects: [] });
  } else if (spec.kind === 'clinch') {
    // (A small animal reaches for what of him it can: grappling.js clinchGrip; from its shoulder, not its neck.)
    const held = clinchGrip(fighter, target).index;
    const distance = vec.length(vec.sub(point(target.x, held), point(fighter.x, held === P.neck ? P.neck : P.lShoulder)));
    if (distance > fighter.body.reach * WORLD.clinch.range) return false;
    // Who holds on longer is a contest of grip and arm strength.
    // (And of knowing how to hold: the grips fought for and the posture kept, grappling.js grapplingOf.)
    const grip = (who) => (who.body.strikeForce[P.lHand] + who.body.strikeForce[P.rHand]) * (0.5 + grapplingOf(who));
    const share = grip(fighter) / (grip(fighter) + grip(target));
    fighter.clinch = { target: target.id, t: 0, duration: spec.duration * (0.5 + share), hands: spec.hands ?? ['l', 'r'] };
    world.events.push({ time: world.time, kind: 'clinch', attacker: fighter.id, defender: target.id, effects: [] });
  } else return false;
  // (A weapon art draws none: the surge it spends pays for it, weaponarts.js.)
  if (!spec.art) drawStamina(fighter, spec.cost / fighter.body.aerobic);
  return true;
}

/**
 * The turn of a run (WORLD.runMode.turn): `fighter.turn`, the heading's rate (rad/s, positive turning to his right), smoothed over what a
 * runner takes to feel it; of his path, once he is going (the way his speed points: it lags his facing), else of his facing.
 */
function turnOf(fighter, dt) {
  const spec = WORLD.runMode.turn;
  const speed = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
  const heading = speed > spec.pathFrom ? Math.atan2(-fighter.rootVelocity[1], fighter.rootVelocity[0]) : fighter.yaw;
  if (fighter.yawWas === undefined || dt <= 0) fighter.turn = 0;
  else {
    const rate = Math.atan2(Math.sin(heading - fighter.yawWas), Math.cos(heading - fighter.yawWas)) / dt;
    fighter.turn = (fighter.turn ?? 0) + (rate - (fighter.turn ?? 0)) * (1 - Math.exp(-dt / spec.smooth));
  }
  fighter.yawWas = heading;
  return fighter.turn;
}

/**
 * The lean into a turn, `fighter.bank` (rad, positive to his left; pose.js bank): what the turn asks of the floor (gait.js bankOf:
 * atan(v × turn / g), no more than he can hold; walking, less what his track carries) reached by his own lag (`lag` s) as he leans
 * in after the turn begins, and lost the same way when it ends; none standing still. A man not in the gait's footwork has none to reach.
 */
function leanIntoTurn(fighter, dt, cornering) {
  const speed = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
  // (Walking, by the walk's share, the stance foot out on his track carries some of it: gait.js bankOf.)
  const walkShare = fighter.runPose > 0 ? 1 - (fighter.gaitRunShare ?? 1) : 0;
  const wanted = cornering ? bankOf(fighter, speed, fighter.turn ?? 0, walkShare * halfTrack(fighter, 0)) : 0;
  const bank = fighter.bank ?? 0;
  const next = bank + (wanted - bank) * (1 - Math.exp(-dt / WORLD.runMode.turn.lag));
  fighter.bank = Math.abs(next) < 1e-4 && !wanted ? 0 : next;
  return fighter.bank;
}

/**
 * The pose of a turn in the run pose (WORLD.runMode.turn): the shoulders led into the turn and the hips lagging it (`twist`, `hipYaw`),
 * from `fighter.turn`, the run pose's share. A straight run, and a man not running, have none.
 */
function runTurnPose(fighter, intent) {
  const spec = WORLD.runMode.turn;
  const share = fighter.runPose;
  const cap = (value, most) => Math.max(-most, Math.min(most, value));
  return {
    // (A positive rate turns him to his right, local +z is his left: the leads are the other way.)
    twist: intent.twist + cap(fighter.turn * spec.lead, spec.leadMax) * share,
    hipYaw: (intent.hipYaw ?? 0) - cap(fighter.turn * spec.hipLag, spec.hipLagMax) * share,
  };
}

function updateIntent(world, fighter, dt) {
  const H = fighter.body.heightM;
  const style = STYLES[fighter.style];
  const idle = idleMotion(fighter, world.time);
  const walking = fighter.walking && !fighter.punch && !fighter.defence && !fighter.clinch;
  const runPose = easeRunPose(fighter, dt);
  const intent = {
    // (The style's stance as his body holds it, tired or fresh: stancefit.js.)
    stance: runPose > 0 ? blendStance(walking ? WORLD.walk.stance : style.stance, WORLD.runMode.stance, runPose) : walking ? WORLD.walk.stance : fitStance(style.stance, fighter.body, fighter.stamina),
    twist: walking ? 0 : idle.twist, lean: walking ? 0 : idle.lean, dip: walking ? 0 : idle.dip, shift: walking ? 0 : idle.shift,
    headOffset: vec.scale(idle.headOffset, H), guardOffset: idle.guardOffset, guardTight: fighter.guardHigh > 0,
  };
  if (runPose > 0) {
    // Running: the guard's sway gives way to the run's lean into the stride (physics/gait.js: more the faster, forward
    // gathering speed, back braking, hunched when spent).
    // Walking, the same pose by the walk's share (gait.js gaitPose): his track, the hips vaulting over the stance leg and out over
    // the stance foot, the swinging hip dropping, the pelvis turning with the legs and the shoulders against it, the head on its spring.
    const spec = WORLD.runMode;
    const gait = gaitPose(fighter, dt);
    intent.stance = blendStance(walking ? WORLD.walk.stance : style.stance, { ...WORLD.runMode.stance, width: gait.width }, runPose);
    intent.twist = intent.twist * (1 - runPose) + gait.twist * runPose;
    intent.lean = intent.lean * (1 - runPose) + runLean(fighter, dt) * runPose;
    intent.dip = intent.dip * (1 - runPose) + gait.dip * runPose;
    intent.shift *= 1 - runPose;
    intent.sway = gait.sway * runPose;
    intent.hipRoll = gait.hipRoll * runPose;
    // (The twist's own share of the hips, pose.js 0.3, taken back: the pelvis turns with the legs, the shoulders against it.)
    intent.hipYaw = (gait.hipYaw - 0.3 * gait.twist) * runPose;
    intent.headOffset = vec.add(intent.headOffset, vec.scale(gait.head, runPose));
    // Knees straight fore and aft, elbows back by his sides running (WORLD.runMode.kneeOut, POSE.runElbow), hanging walking.
    intent.kneeOut = POSE.kneeOut + (spec.kneeOut - POSE.kneeOut) * runPose;
    intent.runArms = runPose * (fighter.gaitRunShare ?? 1);
  } else if (fighter.gaitAccel !== undefined || fighter.gaitHead) {
    fighter.gaitAlong = undefined;
    fighter.gaitAccel = 0;
    fighter.gaitRunShare = undefined;
    fighter.gaitSway = 0;
    fighter.gaitList = 0;
    stillHead(fighter);
  }
  // The turn of a run, and the lean into it (a man striding on a guard's pose leans too: the lean is the floor's, not the pose's).
  const cornering = !fighter.mount && (runPose > 0 || striding(fighter));
  if (cornering) turnOf(fighter, dt);
  else if (fighter.turn !== undefined) {
    fighter.turn = 0;
    fighter.yawWas = undefined;
  }
  if (cornering || fighter.bank) {
    intent.bank = leanIntoTurn(fighter, dt, cornering);
    if (runPose > 0) Object.assign(intent, runTurnPose(fighter, intent));
  }
  // An old back stoops (aging.js).
  intent.lean += fighter.body.stoop ?? 0;
  // A sword one hand can wield in one from the saddle, the other on the reins; in both again on foot (fitToSaddle).
  fitToSaddle(world, fighter);
  // On horseback his trunk rides the horse's gait: leaned with its speed, rocked and swayed with its stride (physics/mounted.js).
  if (fighter.mount) {
    const sit = ridingLean(fighter, dt);
    intent.lean += sit.lean;
    intent.roll = sit.roll;
    // And through a blow, leaned out of the saddle to his man as far as the blade needs (physics/mounted.js saddleReach).
    const reach = saddleReach(fighter, dt);
    if (reach) intent.reachOut = { tilt: reach.tilt, toward: reach.toward };
  }
  // Just up off the floor: unsteady for a moment, the trunk and hips swaying as his legs find their balance (physics/rising.js standWobble).
  if (fighter.wobble) {
    const wobble = fighter.wobble;
    wobble.t += dt;
    if (wobble.t >= wobble.seconds || fighter.state !== 'up' || fighter.crawling) fighter.wobble = null;
    else {
      const [first, second] = WORLD.rise.wobble.hz;
      const fade = (1 - wobble.t / wobble.seconds) ** 2;
      const size = wobble.size * fade;
      const phase = fighter.id * 1.3;
      intent.lean += size * Math.sin(wobble.t * Math.PI * 2 * first + phase);
      intent.roll = (intent.roll ?? 0) + size * 0.7 * Math.sin(wobble.t * Math.PI * 2 * second + phase * 2);
      intent.shift += size * 0.4 * Math.sin(wobble.t * Math.PI * 2 * second + phase + 1);
      intent.dip += size * 0.15;
    }
  }
  // Dazed: the head lolls and he sways, unsteady, his guard pulled in.
  const dazed = dazedShare(fighter);
  if (dazed > 0) {
    const sway = WORLD.daze.sway * dazed;
    intent.headOffset = vec.add(intent.headOffset, [0, -sway * H, Math.sin(world.time * 3.1 + fighter.id) * sway * H]);
    intent.lean += Math.sin(world.time * 2.3 + fighter.id) * sway * 2;
    intent.shift += Math.sin(world.time * 1.7) * sway;
    intent.guardTight = true;
  }
  // Told to hold his fire (command.js giveFireOrder) with a shot already drawn or levelled: he lets the bow down or the gun
  // fall from his shoulder, unfired.
  if (fighter.punch?.spec.path === 'aim' && !fighter.punch.fired && fighter.holdFire && !fighter.player) fighter.punch = null;
  if (fighter.punch?.load > 0) {
    // Loading a heavy attack: sit down on the legs, turn away from it.
    const punch = fighter.punch;
    punch.age += dt;
    punch.load -= dt;
    const loaded = 1 - Math.max(0, punch.load) / WORLD.heavy.loadSeconds;
    intent.twist -= punch.spec.twist * WORLD.heavy.loadTwist * loaded;
    intent.dip += WORLD.heavy.loadDip * loaded;
  } else if (fighter.punch) {
    const punch = fighter.punch;
    // A heavy weapon is slow to raise and slow to bring back; the blow between is the muscles'.
    const blade = punch.spec.path === 'blade' ? bladeFor(fighter, punch.spec) : null;
    const heavy = blade?.held ? Math.max(1, Math.sqrt(blade.spec.mass / WORLD.weapons.heavyFrom)) : 1;
    // The stroke at the pace his arms give the weapon; a bow drawn as fast as he can pull it (handling.js).
    const held = punch.spec.path === 'blade' ? (blade?.held ? blade : null) : fighter.weapon?.held ? fighter.weapon : null;
    // (In the drive, no faster than the weapon turns: a polearm or a club held to its turn limit takes the longer, updateWeapon.)
    const pace = held && (punch.spec.path === 'blade' || held.spec.bow) ? (held.handling?.speed ?? 1) * (punch.t >= punch.spec.windup && punch.t <= punch.spec.extendUntil ? held.turnPace ?? 1 : 1) : 1;
    // Heard: a bow (not a crossbow) bending as its string is drawn, from the draw's first instant to the loose (the release is the `shot`).
    if (!punch.drawn && punch.spec.path === 'aim' && held?.spec.bow && !held.spent) {
      punch.drawn = true;
      if (world.ear) soundEvent(world, 'draw', { at: particleAt(fighter, P[`${held.main}Hand`]), seconds: (punch.quick ? punch.spec.quickFireAt : punch.spec.fireAt) / Math.max(0.2, pace * (fighter.wading?.act ?? 1)), who: fighter.id });
    }
    // (Waist-deep in sludge: slower, a little. Levelmode/level.js wadeGear; nothing in a battle.)
    punch.t += (punch.t < punch.spec.windup || punch.t > punch.spec.extendUntil ? dt / heavy : dt) * pace * (fighter.wading?.act ?? 1);
    punch.age += dt;
    // From the saddle the lancer keeps his point on the man all the way in (the horse carries it on its own line, not the lance's).
    if (punch.spec.couched && punch.driven && fighter.mount && punch.target !== null && !punch.at) punch.aim = toLocal(fighter, vec.add(aimPoint(world.fighters[punch.target], punch.zone), punch.miss ?? [0, 0, 0]));
    // A stroke held on its man once it is on him (a move's `holds`: a torch pressed to him, moves.js torchThrust) is laid again each
    // step on where he is now, as the couched point is: the hand follows him as far as the arm reaches and its muscles bring it.
    if (punch.spec.holds && punch.landed && punch.target !== null && !punch.at && world.fighters[punch.target].state !== 'out') punch.aim = toLocal(fighter, vec.add(aimPoint(world.fighters[punch.target], punch.zone), punch.miss ?? [0, 0, 0]));
    if (punch.spec.couched && !punch.driven && punch.t >= punch.spec.windup) {
      // Couched, the point is carried in (the run brings it) and driven only once it is near him.
      if (couchedNear(world, fighter, punch) || punch.age >= punch.spec.windup + punch.spec.couched.carry) punch.driven = true;
      else {
        punch.t = punch.spec.windup;
        const target = punch.target === null ? null : world.fighters[punch.target];
        if (target && !punch.at) punch.aim = toLocal(fighter, vec.add(aimPoint(target, punch.zone), punch.miss ?? [0, 0, 0]));
      }
    }
    // The other blade's half of a two-bladed move keeps the same time, `withDelay` behind.
    if (punch.with) {
      punch.with.t = punch.t - (punch.spec.withDelay ?? 0);
      punch.with.age = punch.age;
      if (punch.with.at) punch.with.aim = toLocal(fighter, punch.with.at);
    }
    // (A turret's fire control never looses unlaid: physics/mounted.js turretLaid.)
    if (punch.spec.path === 'aim' && !punch.fired && punch.t >= (punch.quick ? punch.spec.quickFireAt : punch.spec.fireAt) && (sightsOn(fighter) || (punch.t >= punch.spec.extendUntil && !held?.spec.turret))) fire(world, fighter);
    // Automatic fire: the trigger held, a round at the gun's cyclic rate until the burst is spent (or the gun).
    const automatic = punch.spec.path === 'aim' && fighter.weapon?.held ? fighter.weapon.spec.shot?.automatic : null;
    if (automatic && punch.fired) {
      punch.burst ??= { left: automatic.burst[0] + Math.floor(world.random() * (automatic.burst[1] - automatic.burst[0] + 1)) - 1, next: 1 / automatic.rate };
      if (punch.burst.left > 0 && fighter.weapon.loaded) {
        // The stroke is held at full aim while the rounds go.
        punch.t = Math.min(punch.t, punch.spec.extendUntil);
        punch.burst.next -= dt;
        if (punch.burst.next <= 0) {
          fire(world, fighter);
          punch.burst.left -= 1;
          punch.burst.next += 1 / automatic.rate;
        }
      }
    }
    if (punch.heavy) intent.dip += WORLD.heavy.loadDip * Math.max(0, 1 - punch.t / punch.spec.extendUntil);
    const spec = punch.spec;
    // The kinetic chain: hips and shoulders turn first and have finished
    // turning by the time the strike is halfway there.
    // (Couched, he runs in upright and throws the body in behind the point only as it is driven home.)
    const phase = spec.couched ? Math.max(0, Math.min(1, (punch.t - spec.windup) / (spec.extendUntil - spec.windup))) : Math.min(1, punch.t / (spec.extendUntil * WORLD.rotationLead));
    const shape = punch.t < spec.extendUntil ? Math.sin(phase * Math.PI * 0.5) : Math.max(0, 1 - (punch.t - spec.extendUntil) / (spec.duration - spec.extendUntil));
    // (A weapon art's coil: the hips wound the other way first, then turned through: physics/arts.js.)
    // (A stroke not begun by throwPunch has no `coil` of its own: its move's.)
    const coil = punch.coil ?? spec.coil;
    intent.twist += spec.twist * (coil ? coiledTwist(spec, punch.t, coil) : shape);
    intent.dip += (spec.dip ?? 0) * shape;
    intent.lean += (spec.lean ?? 0.12) * shape;
    intent.shift += (spec.shift ?? 0) * shape;
    // A stroke that carries the body in (its `shift`) ends in the style's lunging stance (`stance.lunge`: a bow stance, the
    // weight onto the bent front leg, the rear leg driven straight), as deep as his legs hold it, and comes back out of it.
    if (style.stance?.lunge && !walking && runPose === 0 && spec.shift > 0) {
      const share = shape * Math.min(1, spec.shift / WORLD.lungeStance.fullShift);
      intent.stance = fitStance(blendStance(style.stance, style.stance.lunge, share), fighter.body, fighter.stamina);
      // (And the body carried out over the front foot no further than those legs hold it: a weak or stiff man's lunge is a
      // step and a reach, not the long low one.)
      const hold = Math.min(1, stanceAbility(fighter.body).legs * freshShare(fighter.stamina));
      intent.shift -= spec.shift * shape * (1 - hold);
      intent.lean -= (spec.lean ?? 0.12) * shape * (1 - hold) * WORLD.lungeStance.leanKept;
    }
    // A kicking style (its `kick`): the guard drawn in tight about the head while a leg is up (`tuck`), the leg chambered.
    const kicking = spec.reach === 'leg';
    if (kicking && style.kick?.tuck) intent.guardTight = true;
    if (punch.at) punch.aim = toLocal(fighter, punch.at);
    // A weapon art measured to its distance (`range`, physics/arts.js): through the wind-up the stroke is laid for where his man
    // stands now, in the frame squared to him (as it will be when the blow lands: the art's own turn away is undone by then),
    // and how far off its distance he is, kept.
    const measured = spec.range && punch.t < spec.windup && punch.target !== null && !punch.at ? world.fighters[punch.target] : null;
    if (measured?.state === 'up') {
      const mark = vec.add(aimPoint(measured, punch.zone, spec), punch.miss);
      const square = Math.atan2(-(measured.x[P.pelvis * 3 + 2] - fighter.root[1]), measured.x[P.pelvis * 3] - fighter.root[0]);
      punch.aim = yawRotate([mark[0] - fighter.root[0], mark[1] - (fighter.lift ?? 0), mark[2] - fighter.root[1]], -square);
      punch.rangeOff = rangeOff(spec, punch.aim, fighter.body, bladeFor(fighter, spec).spec);
    }
    // (A kick no higher than his hips let it, chambered as his style kicks: stancefit.js kickCeiling, STYLES `kick`.)
    const form = kicking ? { ceiling: kickCeiling(fighter.body), kneeCeiling: kickCeiling(fighter.body, fighter.body.lengths.thigh), chamber: style.kick?.chamber ?? 0 } : null;
    if (punch.t < spec.extendUntil) Object.assign(intent, strikeTargets(spec, punch.t, punch.aim, fighter.body, WORLD.followThrough, form));
    else if (spec.limb.endsWith('Foot') || spec.limb.endsWith('Knee')) {
      // Recovering a kick: the leg comes back down under the hip.
      const s = spec.limb[0];
      const local = toLocal(fighter, point(fighter.x, P[`${s}Foot`]));
      intent[`${s}Foot`] = vec.lerp(local, [0.05 * H * (s === 'l' ? 1 : -1), fighter.body.lengths.ankle, 0.06 * H * (s === 'l' ? 1 : -1)], Math.min(1, (punch.t - spec.extendUntil) / (spec.duration - spec.extendUntil)));
    }
    // A weapon art made of two blows (`then`: the shield's boss, then the blade): the second begun as the first is done (`thenAt`).
    if (spec.then && punch.t >= (spec.thenAt ?? spec.duration)) {
      fighter.punch = null;
      const next = MOVES[spec.then];
      const man = punch.target === null ? null : world.fighters[punch.target];
      throwPunch(world, fighter, spec.then, next.zones[0], man?.state === 'up' ? {} : { at: punch.at ?? toWorld(fighter, punch.aim) });
    } else if (punch.t >= spec.duration) {
      if (punch.heavy) fighter.committed = WORLD.heavy.committedSeconds;
      overswing(fighter, punch);
      fighter.punch = null;
    }
  }
  applyDefence(fighter, intent, dt);
  coverArms(world, fighter, intent);
  weaponIntent(world, fighter, intent);
  pairedGun(world, fighter, intent, dt);
  weaveHead(world, fighter, intent, dt);
  // (A body on all fours charges on them: physics/quadruped.js quadPose.)
  const charge = fighter.rush && styledCharge(fighter) && STYLES[fighter.style].charge;
  if (charge) {
    // An ape's charge (a style's `charge`): low over its arms, square on, the hands down and forward as if on its knuckles.
    intent.lean += charge.lean;
    intent.dip += charge.dip;
    intent.twist = 0;
    for (const [side, sign] of [['l', 1], ['r', -1]]) intent[`${side}Hand`] = vec.scale([charge.hands[0], charge.hands[1], sign * charge.hands[2]], H);
  } else if (fighter.rush && !quadBearing(fighter)) {
    // Charging: head down, shoulder first, hands up.
    intent.lean += 0.28;
    intent.dip += 0.04;
    intent.twist += 0.35;
    intent.guardTight = true;
  }
  if (fighter.clinch) {
    const target = world.fighters[fighter.clinch.target];
    // The holding hands behind the opponent's neck, pulling it down.
    const held = clinchGrip(fighter, target);
    const neck = vec.add(point(target.x, held.index), [0, -held.drop, 0]);
    for (const [side, sign] of [['l', 1], ['r', -1]]) if ((fighter.clinch.hands ?? ['l', 'r']).includes(side)) intent[`${side}Hand`] = vec.add(toLocal(fighter, neck), [0.05, 0.04, sign * 0.07]);
    intent.lean += 0.08;
  }
  if (fighter.pickup) {
    // Stooping for it: down on the legs, leaning over, the hand to the grip.
    const debris = world.debris[fighter.pickup.debris];
    intent.dip += 0.3;
    intent.lean += 0.6;
    // Just above the grip, never into the floor (the floor and the muscle would fight over the hand);
    // a shield with the left hand, the arm it goes on.
    const hand = debris?.kind === 'shield' ? 'lHand' : 'rHand';
    if (debris) intent[hand] = toLocal(fighter, [debris.x[0], Math.max(debris.x[1], fighter.radius[P[hand]]) + 0.05, debris.x[2]]);
  }
  if (fighter.pin) {
    // Kneeling beside him, leaning over, hands on his chest and his hips.
    const target = world.fighters[fighter.pin.target];
    intent.dip += WORLD.pin.dip;
    intent.lean += WORLD.pin.lean;
    intent.twist = 0;
    intent.twoHanded = false;
    intent.bladeDir = null;
    intent.offBladeDir = null;
    const [chest, hips] = pinPoints(target);
    intent.lHand = toLocal(fighter, chest);
    intent.rHand = toLocal(fighter, hips);
    // Both knees down on the floor before him, shins back, feet behind.
    const L = fighter.body.lengths;
    const H = fighter.body.heightM;
    for (const [side, sign] of [['l', 1], ['r', -1]]) {
      intent[`${side}Knee`] = [0.06 * H, L.ankle + 0.02, sign * 0.1 * H];
      intent[`${side}Foot`] = [0.06 * H - L.shank * 0.95, L.ankle, sign * 0.11 * H];
    }
  }
  // Throwing a grenade: the throwing arm's pin, wind and release (physics/throwable.js).
  if (fighter.throwing) throwPose(fighter, intent);
  // A belt pistol drawn and pointed (physics/beltpistol.js).
  if (fighter.pistolling) pistolPose(fighter, intent);
  if (fighter.finisher?.kneeling) finisherPose(fighter, intent);
  if (fighter.lowStrike?.stoop > 0) stoopPose(fighter, intent);
  if (fighter.kneel) kneelPose(fighter, intent);
  if (fighter.crawling) crawlPose(fighter, intent, dt);
  if (fighter.pain) painPose(fighter, intent);
  // Flinching from a near miss (physics/suppression.js): hunched, his head down.
  if (fighter.flinch > 0) flinchPose(fighter, intent);
  if (fighter.tending) tendingPose(fighter, intent);
  if (fighter.netted) {
    // Bound: the arms pinned in close to the chest, the weapon with them.
    for (const [side, sign] of [['l', 1], ['r', -1]]) intent[`${side}Hand`] = [0.16 * H, 0.62 * H, sign * 0.1 * H];
    intent.bladeDir = null;
    intent.offBladeDir = null;
  }
  // His blade caught in a wolf-brush: his weapon hand dragged to where it is held (physics/brush.js).
  if (fighter.caught) pinnedByBrush(world, fighter, intent);
  runCarry(world, fighter, intent, dt);
  // On a scaling ladder: square to it, leaned along it, his hands on its rungs (physics/ladders.js).
  if (fighter.climbing) ladderPose(world, fighter, intent);
  // (Broken open by a big deflect, physics/deflect.js breakOpen: his arms fallen to his sides, his blade off the line, his face open.)
  if (fighter.handsDown || fighter.brokenOpen > 0) {
    // Hands at the sides, for portraits and design sheets.
    // (Hanging at the angle that just clears his trunk's side, thin close in, fat out: pose.js restArmAngle.)
    const hang = restArmAngle(fighter.body);
    const L = fighter.body.lengths;
    // ('behind': clasped at the small of his back, out of the way of what comes at his front: tools/armour-durability.js's unguarded man.)
    for (const [side, sign] of [['l', 1], ['r', -1]]) intent[`${side}Hand`] = fighter.handsDown === 'behind' ? [-0.13 * H, 0.5 * H, sign * 0.05 * H] : [0.03 * H, 0.47 * H, sign * (L.shoulderSpan / 2 + (L.upperArm + L.forearmToFist) * Math.sin(hang))];
    // Two blades held at his sides: both points down and forward, clear of his legs.
    if (fighter.offWeapon?.held) {
      intent.bladeDir = [0.45, -1, -0.1];
      intent.offBladeDir = [0.45, -1, 0.1];
    }
  }
  if (fighter.ease && fighter.state === 'up' && !fighter.punch && !fighter.kneel) easePose(fighter, intent);
  // An order given: his weapon raised overhead a moment, rallying his men (command.js giveOrder).
  if (fighter.rally) rallyPose(world, fighter, intent);
  if (fighter.slip > 0) {
    // Aimed past where the head ends up: the muscles drive harder towards a
    // far target, and a slip must clear head and glove (~18 cm) in ~0.1 s.
    const slip = WORLD.headMovement.slip;
    intent.headOffset = vec.add(intent.headOffset, [-0.02 * H, -slip.down * H, (fighter.slipSide ?? 1) * slip.across * H]);
    intent.lean -= 0.05;
  }
  // Set for horse: the lunge, the butt to the ground, the point at the horse's breast (physics/setpoint.js).
  if (fighter.brace) bracePose(fighter, intent);
  if (fighter.player && fighter.stamina < 0) slumpPose(world, fighter, intent, runPose);
  // A display before the fight (physics/display.js): the chest-beat reared up.
  stepDisplay(fighter, dt);
  displayPose(fighter, intent);
  // On all fours, a body built to go so (physics/quadruped.js): its rearing up and down, and the pose blended by how far down it is.
  quadPose(world, fighter, intent, dt);
  fighter.intent = intent;
  fighter.desired = desiredPose(fighter.body, intent);
}

/**
 * A story scene's man standing at ease (story/scenes/stage.js sets `fighter.ease`; nothing else does): nobody near him is
 * fighting, so the guard is let go. In his own frame (shares of his height): `hands` { l, r } where each hand is held (a hand
 * not named is left as it was: a walker's swing), the weapon pointed `bladeDir` (and a second blade `offBladeDir`) in its one
 * hand, no arm forced out to a weapon's reach; `stance` (the feet), and the trunk's `lean`, `roll`, `twist`, `hipYaw` and
 * `headOffset` added to what he had.
 */
function easePose(fighter, intent) {
  const ease = fighter.ease;
  const H = fighter.body.heightM;
  if (ease.stance) {
    // (No guard's bounce or sway: a man standing at ease has his own, below.)
    intent.stance = { ...intent.stance, ...ease.stance };
    intent.dip = 0;
    intent.shift = 0;
    intent.twist = 0;
  }
  intent.lean += ease.lean ?? 0;
  intent.twist += ease.twist ?? 0;
  if (ease.roll) intent.roll = (intent.roll ?? 0) + ease.roll;
  if (ease.hipYaw) intent.hipYaw = (intent.hipYaw ?? 0) + ease.hipYaw;
  if (ease.headOffset) intent.headOffset = vec.add(intent.headOffset ?? [0, 0, 0], vec.scale(ease.headOffset, H));
  for (const side of ['l', 'r']) if (ease.hands?.[side]) intent[`${side}Hand`] = vec.scale(ease.hands[side], H);
  if (ease.bladeDir) intent.bladeDir = ease.bladeDir;
  if (ease.offBladeDir) intent.offBladeDir = ease.offBladeDir;
  if (ease.hands) {
    intent.twoHanded = false;
    intent.weaponArms = null;
    intent.offArm = null;
    intent.guardTight = false;
  }
}

/**
 * The rallying gesture (`fighter.rally`, set as he gives an order: command.js giveOrder): his weapon raised overhead, the hand
 * over his shoulder near the arm's full length and a little before it, the blade pointed up (WORLD.rally); a two-hander in
 * both hands, the grip over the middle of his head where both arms reach it and the off hand on it as at his guard; with no
 * weapon, his fist. Eased up from his guard and back down to it. Not made at all while he strikes, defends, holds or is held,
 * stoops, crawls, reloads or is down: the order goes out the same, the gesture only is not seen. From the saddle the same: the
 * hand goes from where his shoulder is (`desired`, the pose he was last given), whatever the horse lifts him to.
 */
function rallyPose(world, fighter, intent) {
  const spec = WORLD.rally;
  const rally = fighter.rally;
  if (world.time >= rally.until) {
    fighter.rally = null;
    return;
  }
  const busy = fighter.punch || fighter.defence || fighter.crawling || fighter.clinch || fighter.pickup || fighter.pin || fighter.throwing || fighter.netted || fighter.caught || fighter.climbing || fighter.kneel || fighter.reloading || fighter.finisher;
  if (fighter.state !== 'up' || busy || !fighter.desired) return;
  const rising = (world.time - rally.since) / spec.rise;
  const falling = (rally.until - world.time) / spec.fall;
  const linear = Math.max(0, Math.min(1, rising, falling));
  const share = linear * linear * (3 - 2 * linear);
  const weapon = fighter.weapon?.held ? fighter.weapon : null;
  const side = weapon?.main ?? 'r';
  const both = Boolean(weapon) && intent.twoHanded;
  const L = fighter.body.lengths;
  const arm = (L.upperArm + L.forearmToFist) * spec.reach;
  const shoulder = fighter.desired[P[`${side}Shoulder`]];
  const ahead = spec.ahead * arm;
  const across = both ? -shoulder[2] : 0;
  const raised = [shoulder[0] + ahead, shoulder[1] + Math.sqrt(Math.max(0, arm * arm - ahead * ahead - across * across)), shoulder[2] + across];
  const key = `${side}Hand`;
  intent[key] = intent[key] ? vec.lerp(intent[key], raised, share) : raised;
  if (!weapon) return;
  const up = vec.normalize(spec.dir);
  intent.bladeDir = intent.bladeDir ? vec.normalize(vec.lerp(intent.bladeDir, up, share)) : up;
  // (A polearm's rear hand is not pushed out before him: that is for its guard and its thrust.)
  intent.polearmRear = null;
  if (both) intent[`${weapon.off}Hand`] = vec.add(intent[key], vec.scale(intent.bladeDir, offHandAlong(weapon.spec, weapon.half) * offHandSide(weapon)));
}

/**
 * The player in the overdraft (WORLD.overdraft): the deeper he is, the more the guard and the walk give way to a slump: the stance
 * blended towards a leaning, crouched one with the hands low, the trunk hunched and the head sunk forward, the hands and weapon
 * sagging; near the floor (`stagger.from` of the depth on) he sways on his legs. A run (he cannot run in debt) keeps its own pose.
 */
function slumpPose(world, fighter, intent, runPose) {
  if (fighter.state !== 'up' || fighter.mount || fighter.crawling || fighter.pin || fighter.finisher) return;
  const depth = overdraftDepth(fighter.stamina) * (1 - runPose);
  if (depth <= 0) return;
  const spec = WORLD.overdraft;
  const post = spec.posture;
  const H = fighter.body.heightM;
  intent.stance = blendStance({ lean: POSE.forwardLean, crouch: POSE.crouch, guardHeight: 0, ...intent.stance }, post.stance, depth);
  intent.lean += post.hunch * depth;
  intent.dip += post.dip * depth;
  intent.headOffset = vec.add(intent.headOffset, [post.headForward * H * depth, -post.headDrop * H * depth, 0]);
  // Hands set by a weapon or a shield sag too, unless a blow or a hold has them.
  if (!fighter.punch && !fighter.clinch && !fighter.pickup && !fighter.pain && !fighter.tending && !fighter.netted) {
    for (const side of ['l', 'r']) if (intent[`${side}Hand`]) intent[`${side}Hand`] = vec.add(intent[`${side}Hand`], [0, -post.handDrop * H * depth, 0]);
  }
  const stagger = Math.max(0, (depth - spec.stagger.from) / (1 - spec.stagger.from));
  if (stagger > 0) {
    const time = world.time * Math.PI * 2;
    const slow = Math.sin(time * spec.stagger.hz[0] + fighter.id * 1.3);
    const quick = Math.sin(time * spec.stagger.hz[1] + fighter.id * 2.6);
    intent.shift += spec.stagger.shift * stagger * slow;
    intent.headOffset = vec.add(intent.headOffset, [0, 0, spec.stagger.head * H * stagger * quick]);
    intent.roll = (intent.roll ?? 0) + spec.stagger.roll * stagger * quick;
  }
}

/**
 * On his knees: both down, shins back along the floor, the body low and
 * forward over the hands on the floor before him. Each step a knee and the
 * opposite hand go forward together, as far as his pace carries him; a leg
 * whose joint is broken has no muscle and drags.
 */
/**
 * Level mode: tending a wound (a bandage going on). Stooped a little over it, both hands at his
 * side, the weapon pointed down out of the way; eased in over the first quarter second.
 */
function tendingPose(fighter, intent) {
  const share = Math.min(1, fighter.tending.t / 0.25);
  const H = fighter.body.heightM;
  intent.dip += WORLD.tend.dip * share;
  intent.lean += WORLD.tend.lean * share;
  intent.lHand = vec.lerp(intent.lHand ?? [0.2 * H, 0.6 * H, 0.12 * H], [0.16 * H, 0.56 * H, 0.1 * H], share);
  intent.rHand = vec.lerp(intent.rHand ?? [0.2 * H, 0.6 * H, -0.12 * H], [0.12 * H, 0.6 * H, -0.04 * H], share);
  intent.bladeDir = [0.3, -1, 0];
  intent.offBladeDir = null;
}

/**
 * On his knees with the pain (a lash): the hips down, the trunk bowed over a
 * little, the free hand pressed to where it struck, the weapon hand low;
 * down quickly and up again as painShare says.
 */
function painPose(fighter, intent) {
  const share = painShare(fighter);
  if (share <= 0) return;
  const H = fighter.body.heightM;
  const L = fighter.body.lengths;
  const spec = WORLD.pain;
  intent.dip += spec.dip * share;
  intent.lean += spec.lean * share;
  intent.twist = 0;
  intent.guardTight = false;
  // Knees to the floor once well down; up through a crouch on the way back.
  if (share > 0.5) {
    for (const [side, sign] of [['l', 1], ['r', -1]]) {
      intent[`${side}Knee`] = [0.08 * H, L.ankle + 0.02, sign * 0.1 * H];
      intent[`${side}Foot`] = [0.08 * H - L.shank * 0.95, L.ankle, sign * 0.11 * H];
    }
  }
  // The free hand to the hurt: where the lash landed, as he stands.
  const free = fighter.weapon?.held ? (fighter.weapon.main === 'r' ? 'l' : 'r') : 'l';
  const capsule = capsules(fighter).find((entry) => entry.key === fighter.pain.key) ?? capsules(fighter).find((entry) => entry.key === 'trunk');
  const [a, b] = capsuleEnds(fighter, capsule);
  const hurt = toLocal(fighter, vec.lerp(a, b, 0.5));
  intent[`${free}Hand`] = vec.lerp(intent[`${free}Hand`] ?? hurt, hurt, share);
  if (fighter.weapon?.held) intent.bladeDir = [0.4, -1, 0];
  if (fighter.offWeapon?.held) intent.offBladeDir = [0.4, -1, 0];
}

/**
 * The finisher's kneel (finisher.js): down on both knees beside the man on the floor, bowed over him, the weight forward over
 * the dagger hand. Eased in as `kneeling` goes 0 to 1; the thrust itself is an ordinary blade stroke from here.
 */
function finisherPose(fighter, intent) {
  const share = fighter.finisher.kneeling;
  intent.dip += WORLD.pin.dip * share;
  intent.lean += WORLD.pin.lean * share;
  intent.guardTight = false;
  kneelLegs(fighter, intent);
}

/** Both knees down on the floor before him, shins back, feet behind (the finisher's kneel, a scene's, a low blow's). */
function kneelLegs(fighter, intent) {
  const H = fighter.body.heightM;
  const L = fighter.body.lengths;
  for (const [side, sign] of [['l', 1], ['r', -1]]) {
    intent[`${side}Knee`] = [0.06 * H, L.ankle + 0.02, sign * 0.1 * H];
    intent[`${side}Foot`] = [0.06 * H - L.shank * 0.95, L.ankle, sign * 0.11 * H];
  }
}

/** Down on his knees (the finisher's kneel, a scene's, a blow at a man on the floor that takes him to his knees): the legs go where the kneel puts them. */
function onKnees(fighter) {
  return Boolean(fighter.finisher?.kneeling || fighter.kneel || (fighter.lowStrike?.kneels && fighter.lowStrike.stoop > 0));
}

/**
 * Bent to a man low before him (lowstrike.js: `fighter.lowStrike.stoop`, 0 to 1 of WORLD.lowStrike's deepest bend): the hips
 * down, the trunk forward over them, and past `kneelFrom` of it down on his knees as the finisher kneels.
 */
function stoopPose(fighter, intent) {
  const state = fighter.lowStrike;
  const spec = WORLD.lowStrike;
  intent.dip += spec.dip * state.stoop;
  intent.lean += spec.lean * state.stoop;
  if (state.kneels) kneelLegs(fighter, intent);
}

/**
 * How far (local m: forward, up) his shoulder is carried by a bend of `stoop` (0 to 1 of WORLD.lowStrike's deepest): the hips
 * down by the dip, the trunk turned forward about them by the lean from his stance's own.
 */
export function stoopShift(fighter, stoop) {
  const spec = WORLD.lowStrike;
  const trunk = fighter.body.lengths.trunk;
  const upright = STYLES[fighter.style]?.stance?.lean ?? POSE.forwardLean;
  const bent = upright + spec.lean * stoop;
  return [trunk * (Math.sin(bent) - Math.sin(upright)), -spec.dip * stoop * fighter.body.heightM + trunk * (Math.cos(bent) - Math.cos(upright)), 0];
}

/**
 * A scene's kneel (level mode, levelmode/ending.js: `fighter.kneel` { share, lean?, hands? }): down on both knees as the finisher kneels, `share`
 * (0 to 1) of the way, bowed `lean` more; the hands where the scene puts them (`hands`: [left, right] world points: round a dead man's chest and
 * neck, a helm lifted to the head), the blade let hang. Nothing else sets it.
 */
function kneelPose(fighter, intent) {
  const kneel = fighter.kneel;
  const share = kneel.share ?? 1;
  intent.dip += WORLD.pin.dip * share;
  intent.lean += (WORLD.pin.lean + (kneel.lean ?? 0)) * share;
  intent.guardTight = false;
  kneelLegs(fighter, intent);
  if (!kneel.hands) return;
  intent.lHand = toLocal(fighter, kneel.hands[0]);
  intent.rHand = toLocal(fighter, kneel.hands[1]);
  intent.twist = 0;
  intent.twoHanded = false;
  // (The blade let hang back and out to his right, away from what the hands hold.)
  intent.bladeDir = [-0.5, -1, -0.6];
  intent.offBladeDir = null;
}

function crawlPose(fighter, intent, dt) {
  const spec = WORLD.crawl;
  const H = fighter.body.heightM;
  const L = fighter.body.lengths;
  // Turning keeps the knees stepping even where he stands.
  const turning = Math.max(-1, Math.min(1, fighter.crawlTurn ?? 0));
  const pace = Math.max(Math.min(1, Math.hypot(...fighter.rootVelocity) / (spec.speed * WORLD.footSpeed)), Math.abs(turning) * spec.turnOnSpot * 2);
  fighter.crawlPhase = ((fighter.crawlPhase ?? 0) + Math.PI * 2 * spec.strideHz * pace * dt) % (Math.PI * 2);
  const swing = Math.sin(fighter.crawlPhase) * spec.stride * H;
  // Up off the floor while it comes forward, down while it bears.
  const lift = Math.max(0, Math.cos(fighter.crawlPhase)) * 0.03 * H * pace;
  intent.dip += spec.dip;
  intent.lean += spec.lean;
  intent.twist = 0;
  intent.twoHanded = false;
  // A blow from his knees (the player's crawl): the striking hand and its blade go where the blow puts them.
  const striking = fighter.punch?.weak !== undefined ? PARTICLES[fighter.punch.limb][0] : null;
  if (striking !== 'r') intent.bladeDir = null;
  if (striking !== 'l') intent.offBladeDir = null;
  intent.guardTight = false;
  const { knee, foot, hand } = crawlStance(fighter.body);
  for (const [side, sign] of [['l', 1], ['r', -1]]) {
    // Turning right (yaw growing), the left knee is on the outside: its stride the longer.
    const step = sign * swing * (1 + sign * turning * spec.turnStride);
    intent[`${side}Knee`] = [0.02 * H + step, L.ankle + 0.02 + (sign > 0 ? lift : 0), sign * knee];
    intent[`${side}Foot`] = [0.02 * H + step - L.shank * 0.95, L.ankle, sign * foot];
    if (side !== striking) intent[`${side}Hand`] = [0.3 * H - step, 0.05 * H + (sign < 0 ? lift : 0), sign * hand];
  }
}

/**
 * How far out from his middle (m) his knees, feet and hands go on all fours,
 * by his build: the knees under the hip joints, pushed apart by the thickness
 * of his thighs (a thin man's nearly together, a heavy man's well apart);
 * the hands under the shoulders, out by the thickness of his arms.
 */
export function crawlStance(body) {
  const spec = WORLD.crawl;
  const thigh = body.segments.lThigh.skinRadius;
  const arm = body.segments.lUpperArm.skinRadius;
  const knee = body.lengths.hipSpan / 2 + Math.max(0, thigh - spec.leanThigh) * spec.thighApart;
  return { knee, foot: knee + spec.footOut * body.heightM, hand: body.lengths.shoulderSpan / 2 + arm * spec.armApart };
}

/**
 * Down on his knees to crawl away: what is in his hands is let go (they are
 * on the floor now), and he is out of the fight. `reason` for the log.
 */
export function startCrawl(world, fighter, reason, { keep = false } = {}) {
  if (fighter.crawling || fighter.state === 'out') return false;
  fighter.crawling = true;
  fighter.punch = null;
  fighter.rush = null;
  fighter.clinch = null;
  fighter.pin = null;
  fighter.pickup = null;
  fighter.defence = null;
  fighter.running = false;
  // (Down by his own choice, the player keeps hold of his weapon: `keep`; put down on his knees, the player still holds on to
  // what he had, to swing it low and weak from there: throwPunch fromKnees.)
  if (fighter.weapon?.held && !keep && !fighter.player) releaseWeapon(world, fighter, 'dropped', [0, 0, 0]);
  world.events.push({ time: world.time, kind: 'crawl', fighter: fighter.id, effects: [reason] });
  return true;
}

/** Crawling away (out of the fight on his knees), not crawling by his own choice (the player's crawl, which is still fighting). */
export function crawlingAway(fighter) {
  return Boolean(fighter.crawling && !fighter.crawlChosen);
}

/** Still in the fight: not out, and not crawling away. */
export function inFight(fighter) {
  // A player walking about on his knees (walk mode), or crawling by choice, has not left it; a man who fled the field has.
  return fighter.state !== 'out' && !fighter.fled && !fighter.dormant && !fighter.floored && !(fighter.crawling && !fighter.walking && !fighter.crawlChosen);
}

/**
 * Whether two men are enemies: of different corners, neither in the neutral corner ('grey': the
 * civilians and prisoners of level mode, whom nobody targets and who target nobody).
 */
export function hostile(first, second) {
  return first.corner !== second.corner && first.corner !== 'grey' && second.corner !== 'grey';
}

/** A leg that will not bear him: a knee or hip broken, or the leg (or the foot) cut off. */
export function legBroken(fighter) {
  return ['lKnee', 'rKnee', 'lHip', 'rHip'].some((joint) => fighter.broken.has(joint)) || Boolean(fighter.severed?.some((cut) => LEG_CUTS.has(cut.joint)));
}

/** An arm he cannot use (`side` 'l' or 'r'): the hand, the forearm or the arm cut off, or the elbow broken. */
export function armGone(fighter, side) {
  return Boolean(fighter.broken?.has(`${side}Elbow`)) || Boolean(fighter.severed?.some((cut) => cut.side === side && ARM_CUTS.has(cut.joint)));
}

/** A leg gone (`side`): broken at the knee or hip, or cut off. */
export function legGone(fighter, side) {
  return fighter.broken.has(`${side}Knee`) || fighter.broken.has(`${side}Hip`) || Boolean(fighter.severed?.some((cut) => cut.side === side && LEG_CUTS.has(cut.joint)));
}

/** Whether the limb a move is made with (a move's `limb`: rHand, lFoot, rKnee, ...) is gone. */
export function limbGone(fighter, limb) {
  if (!limb || (limb[0] !== 'l' && limb[0] !== 'r')) return false;
  if (/Hand|Elbow|Shoulder/.test(limb)) return armGone(fighter, limb[0]);
  if (/Foot|Knee|Hip/.test(limb)) return legGone(fighter, limb[0]);
  return false;
}

/**
 * Running with nobody near (a charge from afar, a flight, a man going to his
 * place): the hands come down from the guard and swing with the stride; a
 * weapon or shield hand stays on its weapon. Back into the guard as an
 * enemy comes near, or for any strike, hold or charge.
 */
function runCarry(world, fighter, intent, dt) {
  const spec = WORLD.runCarry;
  const speed = Math.hypot(...(fighter.rootVelocity ?? [0, 0]));
  const nearest = fighter.nearestFoe ?? Infinity;
  const busy = fighter.punch || fighter.clinch || fighter.pin || fighter.pickup || fighter.defence || fighter.crawling || fighter.kneel || fighter.state !== 'up';
  const running = (fighter.running || speed > spec.runningSpeed) && !busy;
  // Walking about, the guard is down whoever is near.
  const want = (fighter.walking || fighter.runPose > 0.5) && !busy ? 1 : running && nearest > spec.guardFrom ? Math.min(1, (nearest - spec.guardFrom) / (spec.relaxFrom - spec.guardFrom)) : 0;
  fighter.carry = (fighter.carry ?? 0) + (want - (fighter.carry ?? 0)) * Math.min(1, spec.ease * dt);
  if (fighter.carry < 0.02) return;
  const H = fighter.body.heightM;
  const held = new Set(intent.weaponArms ?? []);
  if (fighter.shield) held.add('l');
  // The arms swing with the stride: walking, slower and smaller, and still when he stands.
  const pace = fighter.walking ? Math.min(1, speed / WORLD.footSpeed) : 1;
  let guard = null;
  const stride = pace * Math.sin(world.time * Math.PI * 2 * (fighter.walking && !running ? WORLD.walk.strideHz : WORLD.walk.runStrideHz) + fighter.id);
  for (const [side, sign] of [['l', 1], ['r', -1]]) {
    if (held.has(side)) continue;
    // Elbows bent, hands by the hips, swinging opposite to the legs; from
    // wherever the hand was meant to be (the guard, if nothing else).
    const swinging = fighter.runPose > 0 ? runHand(fighter, 'free', side) : [0.04 * H + sign * stride * spec.swing * H, 0.52 * H, sign * 0.19 * H];
    guard ??= desiredPose(fighter.body, { stance: intent.stance });
    intent[`${side}Hand`] = vec.lerp(intent[`${side}Hand`] ?? guard[P[`${side}Hand`]], swinging, fighter.carry);
  }
  intent.guardTight = intent.guardTight && fighter.carry < 0.5;
}

/**
 * Head movement in range: the head never rests on the centre line but
 * weaves side to side, dipping as it crosses, at an uneven rhythm. It eases
 * in as the opponent comes within reach and stops while punching.
 */
function weaveHead(world, fighter, intent, dt) {
  const amount = STYLES[fighter.style].headMovement ?? 0;
  const opponent = opponentFor(world, fighter);
  if (!amount || !opponent) return;
  const distance = vec.length(vec.sub(point(opponent.x, P.pelvis), point(fighter.x, P.pelvis)));
  const engaged = distance < fighter.body.reach + opponent.body.reach + WORLD.weave.range && !fighter.punch && !fighter.clinch && !fighter.rush;
  fighter.weave = (fighter.weave ?? 0) + ((engaged ? 1 : 0) - (fighter.weave ?? 0)) * Math.min(1, WORLD.weave.easeRate * dt);
  if (fighter.weave < 0.01) return;
  const H = fighter.body.heightM;
  const time = world.time * Math.PI * 2;
  const phase = fighter.id * 1.7;
  // Two rhythms summed, so it does not settle into a beat a puncher can time;
  // tanh holds it off centre and makes it cross quickly.
  const wave = Math.sin(time * WORLD.weave.hz + phase) + 0.45 * Math.sin(time * WORLD.weave.hz * 2.3 + phase * 2);
  const across = Math.tanh(2.2 * wave);
  const size = amount * WORLD.weave.size * H * fighter.weave * (0.4 + 0.6 * fighter.body.inputs.exercise) * (0.5 + 0.5 * fighter.stamina);
  intent.headOffset = vec.add(intent.headOffset, [0, -size * 0.6 * (1 - across * across), size * across]);
  intent.dip += WORLD.weave.kneeDip * amount * fighter.weave * (1 - across * across);
}

/** A defence's posture over its few tenths of a second. */
function applyDefence(fighter, intent, dt) {
  const defence = fighter.defence;
  if (!defence) return;
  defence.t += dt * (fighter.wading?.act ?? 1);
  const H = fighter.body.heightM;
  const u = Math.min(1, defence.t / defence.seconds);
  const arc = Math.sin(Math.PI * u);
  if (defence.name === 'roll') {
    // Down under the punch and across: a U through the hips and knees.
    intent.dip += 0.07 * arc;
    const roll = WORLD.headMovement.roll;
    intent.headOffset = vec.add(intent.headOffset, [0, -roll.down * H * arc, defence.side * roll.across * H * Math.cos(Math.PI * u)]);
  } else if (defence.name === 'parry' && !fighter.punch) {
    // The lead hand slaps across the line of the incoming punch.
    intent.lHand = vec.add(desiredPose(fighter.body, { stance: intent.stance })[P.lHand], [0.06 * H * arc, -0.02 * H, -0.1 * H * arc]);
  } else if (defence.name === 'leanBack') {
    intent.lean -= 0.35 * arc;
    intent.shift -= 0.04 * arc;
  } else if (defence.name === 'check' && !fighter.punch) {
    intent.check = arc > 0.2;
  } else if (defence.name === 'stepBack') {
    fighter.move = -1;
  } else if (defence.name === 'sidestep') {
    // Off the line, not along it (moveRoot drives the step).
    fighter.move = 0;
    fighter.strafe = 0;
  } else if (defence.name === 'evade') {
    // Step out (startEvade): the feet are moveRoot's; the body goes low and away with them.
    const rule = WORLD.evade;
    fighter.move = 0;
    fighter.strafe = 0;
    // The body goes first, thrown off the line at once (full by `snap` of the way through), the feet after it; eased back at the end.
    const thrown = Math.min(1, u / rule.snap);
    const arc = Math.sin((Math.PI / 2) * thrown) * (u > 0.7 ? Math.max(0, (1 - u) / 0.3) : 1);
    if (defence.kind === 'duck') {
      intent.dip += rule.duck.dip * arc;
      intent.lean += rule.duck.lean * arc;
      intent.headOffset = vec.add(intent.headOffset, [0, -rule.duck.head * H * arc, defence.side * rule.duck.across * H * arc]);
    } else {
      // Aside and back: the knees bent into the step, the trunk leaning out of the line.
      intent.dip += rule.step.dip * arc;
      intent.headOffset = vec.add(intent.headOffset, [defence.kind === 'back' ? -rule.step.lean * H * arc : 0, -rule.step.lower * H * arc, defence.kind === 'aside' ? defence.side * rule.step.lean * H * arc : 0]);
    }
  }
  if (defence.t >= defence.seconds) {
    if (defence.name === 'stepBack' || defence.name === 'sidestep' || defence.name === 'evade') fighter.move = 0;
    fighter.defence = null;
  }
}

// ---- Footwork -------------------------------------------------------------

export function plantFeet(fighter) {
  fighter.feet = {};
  for (const side of ['l', 'r']) {
    const index = P[`${side}Foot`];
    fighter.feet[side] = { index, planted: point(fighter.x, index), step: null, floor: undefined };
  }
}

/** Feet stay planted while the stance drifts, then step to catch up, one at a time. */
function updateFeet(world, fighter, dt) {
  // In the stirrups: no steps. On a scaling ladder, its rungs take his feet (physics/ladders.js climbLadder).
  if (fighter.mount || fighter.climbing) return;
  if (fighter.state !== 'up' && fighter.state !== 'rising') {
    plantFeet(fighter);
    return;
  }
  // Getting up, he stands up off the feet where he put them; he steps once up.
  if (fighter.state === 'rising') return;
  // A man lying in his way: seen or not, and what he means to do about it (physics/stepover.js).
  keepCrossing(world, fighter, dt);
  // Running (anyone at a run's pace, or in the run's pose): longer steps, the next foot away before the last has landed, laid out for
  // his speed and body (physics/gait.js strideOf). On a stair (or a steep slope) the stride is the short quick step of the stair, a foot
  // to a tread, not the leaping stride of the flat.
  const stair = fighter.runSlope > WORLD.runMode.stairs.slope;
  const run = striding(fighter) ? (stair ? WORLD.runMode.stairs.step : strideOf(fighter, Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]))) : null;
  const spec = run ? { ...WORLD.step, ...run } : WORLD.step;
  const feet = Object.values(fighter.feet);
  for (const [side, foot] of Object.entries(fighter.feet)) {
    // A kicking, kneeing or checking leg is off the floor; when it comes
    // down it is planted where it lands.
    const lifted = !!(fighter.intent[`${side}Foot`] || fighter.intent[`${side}Knee`] || (fighter.intent.check && side === 'l'));
    if (foot.lifted && !lifted) foot.planted = [fighter.x[foot.index * 3], fighter.desired[foot.index][1], fighter.x[foot.index * 3 + 2]];
    foot.lifted = lifted;
    if (lifted) foot.step = null;
  }
  // (A walk's next foot goes once both have been down `rest` s since the last landing: the double support. gait.js walkStride.)
  const resting = run?.rest !== undefined && world.time - (fighter.gaitLanded ?? -Infinity) < run.rest;
  const stepping = resting || feet.some((foot) => (foot.step && !(run && foot.step.t >= run.overlap)) || foot.lifted);
  let worst = null;
  let worstDrift = spec.threshold;
  for (const foot of feet) {
    const desired = toWorld(fighter, fighter.desired[foot.index]);
    foot.desired = desired;
    const drift = Math.hypot(desired[0] - foot.planted[0], desired[2] - foot.planted[2]);
    if (!foot.step && drift > worstDrift) {
      worst = foot;
      worstDrift = drift;
    }
  }
  // Running, a foot left as far behind his hips as his leg reaches (gait.js pushOff) goes now, the other in the air or not:
  // it is off the toe, not dragged on behind him (the flight is longer by the moment).
  const overReach = worst && run && !run.walk && !stair && !worst.lifted && runBehind(fighter, worst) > pushOff(fighter);
  if (worst && (!stepping || overReach)) {
    // Step to where the stance will be, not where it is: lead the motion. (On a hurt leg he hobbles: limpOf.)
    const own = run && !stair ? limped(fighter, worst, spec) : spec;
    const to = landingOf(fighter, worst, own, run ? 1 : null, 0);
    // (floorFrom, floorTo: the floor under the foot at each end of the step, set on terrain: groundStance.)
    // (A run's long stride is aimed again as it goes, while the foot is in the air: `retarget`.)
    // (A run's foot comes up behind him at once, the heel towards the seat, and is highest a third of the way through its swing: `early`.)
    // (A run's swing is laid out about the stance, from where the foot leaves it: `rel`, the take-off from the stance's root; runSwing.)
    worst.step = { from: [...worst.planted], to, t: 0, floorFrom: undefined, floorTo: undefined, seconds: own.seconds, lift: run ? spec.lift : undefined, retarget: Boolean(run) && !stair, early: Boolean(run) && !stair, rel: run && !stair ? [worst.planted[0] - fighter.root[0], worst.planted[2] - fighter.root[1]] : undefined };
    // Over a man he has seen lying there: the step lifted and lengthened to clear him (stepover.js clearStep).
    stepOverBody(world, fighter, worst.step, run);
  }
  for (const foot of feet) {
    if (!foot.step) continue;
    foot.step.t += dt / foot.step.seconds;
    if (foot.step.retarget) {
      if (foot.step.t < WORLD.runMode.settle && run) {
        foot.step.to = landingOf(fighter, foot, { ...limped(fighter, foot, spec), seconds: foot.step.seconds }, 1, foot.step.t);
        stepOverBody(world, fighter, foot.step, run);
      } else foot.step.retarget = false;
    }
    if (foot.step.t >= 1) {
      // Heard: the foot coming down, where it lands, at the pace he is going.
      if (world.ear) soundStep(world, fighter, foot.index === P.lFoot ? 'l' : 'r', [foot.step.to[0], fighter.x[foot.index * 3 + 1], foot.step.to[2]], Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]));
      foot.planted = foot.step.to;
      foot.step = null;
      fighter.gaitLanded = world.time;
      footDown(world, fighter, foot);
    }
  }
}

/** What lies in his way and what he means to do about it, kept each step (physics/stepover.js planCrossing; the leap is startJump's). */
function keepCrossing(world, fighter, dt) {
  if (fighter.mount) return;
  const fighters = world.fighters;
  // (The men near him: in a big fight the contact grid's, as footDown; none listed yet, nothing is looked for.)
  const near = fighters.length <= WORLD.tiers.full ? null : world.contactCache?.count === fighters.length ? world.contactCache.near[fighter.id] : undefined;
  if (near === undefined || (near && !near.length)) {
    fighter.crossing = null;
    fighter.crossed = null;
    return;
  }
  crossingTools.near = near;
  planCrossing(world, fighter, dt, crossingTools);
}
const crossingTools = { near: null, legsOf: (fighter) => limbShares(fighter).leg, jumpNow, startLeap: (world, fighter, leap, crossing) => startJump(world, fighter, { leap: { ...leap, over: crossing.id } }) };

/** A step just aimed (`step.to`), by a man who has seen a body in his way: moved off it and lifted over it (stepover.js clearStep). */
function stepOverBody(world, fighter, step, run) {
  if (!fighter.crossing?.seen && !fighter.crossed?.seen) return;
  let clear = clearStep(fighter, step.from, step.to, run ? Math.hypot(step.to[0] - step.from[0], step.to[2] - step.from[2]) : 0);
  if (!clear) return;
  // A fighter's quick step is too quick for a step over a body: it takes a walking step's swing (a run's stride keeps its own
  // time), and so is aimed again at where his stance will be when that longer swing lands (WORLD.runMode.step's lead, a
  // walking stride's: the foot comes down ahead of his hips), and cleared from there.
  if (!run && clear.seconds > step.seconds) {
    const more = WORLD.runMode.step.lead * clear.seconds - WORLD.step.lead * step.seconds;
    step.seconds = clear.seconds;
    step.to = [step.to[0] + fighter.rootVelocity[0] * more, step.to[1], step.to[2] + fighter.rootVelocity[1] * more];
    clear = clearStep(fighter, step.from, step.to) ?? { ...clear, to: step.to };
  }
  step.to = clear.to;
  // The foot rises over him for as much of the swing as it is above him (`clear`: rawFootTarget), whatever the step's own arc.
  step.clear = clear;
  // (Counted once a body, for the tools: world.crossings.)
  const crossing = fighter.crossing?.seen ? fighter.crossing : fighter.crossed;
  if (!crossing.told) {
    crossing.told = true;
    (world.crossings ??= { step: 0, leap: 0 }).step += 1;
  }
}

/**
 * A running man's stride meeting a man lying on the floor (WORLD.bodyFooting.kick): his swinging foot, at `swing` times his
 * pace, runs into the part under it. The leg (its mass) against that part (its standing mass): their reduced mass times the
 * closing speed is a blunt kick to it (crashHarm, through his armour), shoves him along, and checks the runner by that impulse
 * over his own mass: stumbling or over only past what his legs hold (WORLD.balance.speed, as any knock).
 */
function kickLying(world, fighter, under, side) {
  const lying = under.fighter;
  const pace = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
  if (pace < 1e-3) return;
  const way = [fighter.rootVelocity[0] / pace, 0, fighter.rootVelocity[1] / pace];
  const closing = pace * WORLD.bodyFooting.kick.swing;
  const leg = fighter.body.limbKg[`${side}Leg`];
  const part = struckMassOf(lying, { key: under.key });
  const crash = crashOf(leg, part, closing);
  const harm = crashHarm(world, lying, under.key, { impulse: crash.impulse, mass: part, closing, energy: crash.energy, point: under.point, normal: vec.scale(way, -1), source: lying.corner === fighter.corner ? null : fighter, hard: crashHardness(protectionAt(fighter.body.gear, `${side}Shank`).blunt) });
  const shares = under.key === 'head' ? [[P.head, 1]] : TRUNK_PARTICLES.map((index) => [index, 1]);
  pushCrash(world, { fighter: lying, shares, direction: way, impulse: crash.impulse, braced: 0 });
  // The runner checked by the kick: his speed change against what his legs hold.
  const check = crash.impulse / (WORLD.balance.massShare * fighter.body.massKg);
  const limit = WORLD.balance.speed * balanceFooting(fighter);
  const effects = ['kicks him in passing'];
  if (harm) effects.push(`hurts his ${under.key}`);
  if (check > limit) {
    fighter.knock = [0, 0, 0];
    fall(world, fighter, 'trips over a man underfoot');
    effects.push('falls');
  } else {
    for (const axis of [0, 2]) fighter.knock[axis] -= way[axis] * check;
    if (check > WORLD.stagger.startAt * limit) {
      fighter.wobble = standWobble(fighter);
      effects.push('stumbles');
    }
  }
  world.events.push({ time: world.time, kind: 'trodden', attacker: fighter.id, defender: lying.id, part: under.key, impulse: crash.impulse, kicked: true, harmed: Boolean(harm), fell: effects.includes('falls'), effects });
}

/**
 * A foot come down on a man on the floor (physics/footing.js, WORLD.bodyFooting): the man under it trodden on (his leg and
 * WORLD.trod `legDrive` of his weight behind it, at the speed the foot came down), and his own footing on the body (a
 * slip, the step met high, the body moving under him): put over past what his legs hold, stumbling near it. Looked for
 * among the men near him (in a big fight, the contact grid's: collideCrowd).
 */
function footDown(world, fighter, foot, landing = false) {
  if (fighter.mount || fighter.crawling || fighter.air || (fighter.jump && !landing) || fighter.state !== 'up') return;
  const fighters = world.fighters;
  const near = fighters.length <= WORLD.tiers.full ? null : world.contactCache?.count === fighters.length ? world.contactCache.near[fighter.id] : undefined;
  if (near === undefined || (near && !near.length)) return;
  const legLength = fighter.body.lengths.thigh + fighter.body.lengths.shank;
  const under = partUnder(fighters, near, foot.planted[0], foot.planted[2], fighter.radius[foot.index], (other) => other === fighter, legLength);
  if (!under) return;
  // Not hurrying, nor broken: he sees a man lying low where he goes and steps over him (WORLD.bodyFooting.stepOver; a crawler,
  // moving under him, is met as before).
  // Carried in a press (physics/press.js carried), he does not choose where his feet go: he treads on him.
  const over = WORLD.bodyFooting.stepOver;
  const pressed = carried(fighter);
  const pace = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
  if (!pressed && !fighter.panicked && !under.fighter.crawling && pace < over.below && under.height <= over.height * legLength) return;
  const side = foot.index === P.lFoot ? 'l' : 'r';
  const lying = under.fighter;
  // Going too fast to step over a man lying on the floor (or broken and fleeing): his stride kicks into him (kickLying).
  if (!lying.crawling && !(pressed && pace < over.below)) {
    kickLying(world, fighter, under, side);
    return;
  }
  const speed = Math.max(0, -fighter.v[foot.index * 3 + 1]);
  const tread = treadOn(world, under, {
    mass: fighter.body.limbKg[`${side}Leg`] + WORLD.trod.legDrive * fighter.body.massKg, speed, weight: fighter.body.massKg * WORLD.gravity,
    source: lying.corner === fighter.corner ? null : fighter, hard: crashHardness(protectionAt(fighter.body.gear, `${side}Shank`).blunt), reason: 'knocked flat by a man treading on him',
  });
  const leg = vec.normalize(vec.sub(under.point, point(fighter.x, P[`${side}Hip`])));
  const footing = footingOn(under, { leg, velocity: [fighter.rootVelocity[0], 0, fighter.rootVelocity[1]], legLength, mass: fighter.body.massKg, flattened: tread.flattened });
  const limit = WORLD.balance.speed * balanceFooting(fighter);
  const effects = [];
  if (tread.flattened) effects.push('knocked him flat');
  if (tread.harm) effects.push(`hurts his ${under.key}`);
  if (footing.size > limit) {
    fighter.knock = [0, 0, 0];
    fall(world, fighter, footing.slipped ? 'slips off a man underfoot' : 'loses his footing on a man underfoot');
    effects.push('falls');
  } else {
    for (const axis of [0, 2]) fighter.knock[axis] += footing.knock[axis];
    if (footing.size > WORLD.stagger.startAt * limit) {
      fighter.wobble = standWobble(fighter);
      effects.push('stumbles');
    }
  }
  if (footing.slipped) effects.push('his foot slips');
  world.events.push({ time: world.time, kind: 'trodden', attacker: fighter.id, defender: lying.id, part: under.key, height: footing.height, speed, impulse: tread.impulse, knock: footing.size, slipped: footing.slipped, flattened: tread.flattened, harmed: Boolean(tread.harm), fell: effects.includes('falls'), effects: effects.length ? effects : ['steps on a man on the floor'] });
}

/** How far (m) a foot's planted place is behind where his stance has that foot, along his facing. */
function runBehind(fighter, foot) {
  const forward = yawRotate([1, 0, 0], fighter.yaw);
  return (foot.desired[0] - foot.planted[0]) * forward[0] + (foot.desired[2] - foot.planted[2]) * forward[2];
}

/** Is he striding (a run's footwork): in the run's pose, or running (or carried on from a run) faster than a run's pace (WORLD.gait.runFrom)? */
function striding(fighter) {
  if (fighter.crawling || fighter.pin || onKnees(fighter) || fighter.rush) return false;
  return fighter.runPose > 0.3 || (fighter.gaitCarry && Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]) > WORLD.gait.runFrom);
}

/** A run's step for this foot on a hurt leg (physics/gait.js limpOf): the swing off the bad leg quicker, the step shorter. */
function limped(fighter, foot, spec) {
  if (fighter.legDamage.l + fighter.legDamage.r <= 0 && fighter.stamina > 0) return spec;
  const limp = limpOf(fighter, foot.index === P.lFoot ? 'l' : 'r');
  if (limp.seconds >= 1 && limp.length >= 1) return spec;
  return { ...spec, seconds: spec.seconds * limp.seconds, lead: 1 + (spec.lead - 1) * limp.length };
}

/**
 * Where a foot's step is to land: where the stance will be when it does, `ahead` (a stride's lead, WORLD.step.lead, with the swing `done` share
 * gone) of his speed on. A run (`run` set) goes by the chord of the arc he is turning on, and the sprint turn's footwork (turnedStep).
 */
function landingOf(fighter, foot, spec, run, done) {
  const time = done === 0 ? spec.lead * spec.seconds : spec.seconds * (1 - done) + (spec.lead - 1) * spec.seconds;
  let [vx, vz] = fighter.rootVelocity;
  if (run && fighter.turn) {
    const half = (-fighter.turn * time) / 2;
    const chord = Math.abs(half) > 1e-3 ? Math.sin(half) / half : 1;
    [vx, vz] = [(vx * Math.cos(half) - vz * Math.sin(half)) * chord, (vx * Math.sin(half) + vz * Math.cos(half)) * chord];
  }
  const to = [foot.desired[0] + vx * time, foot.desired[1], foot.desired[2] + vz * time];
  if (run) turnedStep(fighter, foot, to);
  return to;
}

/**
 * A step in a turn at a run (WORLD.runMode.turn): the landing `to` is moved in place so that the foot lands in the direction of travel
 * (the stance is turned to the facing, the travel lags it) and on its own side of the other foot, not across it (`gap`). The feet are out to
 * the outside of his centre of mass already, as far as the lean puts them (pose.js); and each foot goes round the curve on its own radius:
 * its step is as much longer or shorter than the centre's as its radius is (the outer foot goes the longer way round the same angle), the
 * radius being the one the turn is on (the speed over the rate of turning) and the foot's distance in or out of it. Nothing at a straight
 * run (no turn, no change).
 */
function turnedStep(fighter, foot, to) {
  const spec = WORLD.runMode.turn;
  const speed = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
  const turn = fighter.turn ?? 0;
  if (Math.abs(turn) < spec.full || speed < 0.5) return;
  const H = fighter.body.heightM;
  const ux = fighter.rootVelocity[0] / speed;
  const uz = fighter.rootVelocity[1] / speed;
  // (Where he will be when it lands: the stance's own place for the foot, from him, is the same.)
  const dx = foot.desired[0] - fighter.root[0];
  const dz = foot.desired[2] - fighter.root[1];
  const across = -dx * uz + dz * ux;
  const along = dx * ux + dz * uz;
  // Left of the line of travel is +, as the foot index says: the left foot is on that side. The middle of his two feet, across (the lean
  // has put it out to the outside of his centre of mass): a foot lands to its own side of that, at least `gap` from it.
  const side = foot.index === P.lFoot ? 1 : -1;
  const middle = (fighter.desired[P.lFoot][2] + fighter.desired[P.rFoot][2]) / 2;
  let wanted = middle + side * Math.max(side * (across - middle), spec.gap * H);
  // ...and to its own side of where the other foot is (planted, or coming down), where he will have gone to when this one lands.
  const other = fighter.feet[side === 1 ? 'r' : 'l'];
  const there = other.step ? other.step.to : other.planted;
  const gone = [to[0] - foot.desired[0], to[2] - foot.desired[2]];
  const otherAcross = -(there[0] - fighter.root[0] - gone[0]) * uz + (there[2] - fighter.root[1] - gone[1]) * ux;
  if (side * (wanted - otherAcross) < spec.gap * H) wanted = otherAcross + side * spec.gap * H;
  // The centre of the curve is to his right in a right turn (turn > 0), his left in a left one: `out`, how far outside the centre's radius
  // (speed over rate) the foot is. Its step round the same angle is that much longer than the centre's.
  const out = Math.sign(turn) * across;
  const length = along * (1 + (Math.abs(turn) * out) / speed);
  to[0] += (length - along) * ux - (wanted - across) * uz;
  to[2] += (length - along) * uz + (wanted - across) * ux;
}

function footTarget(fighter, foot) {
  return onTheFloor(fighter, rawFootTarget(fighter, foot));
}

/**
 * A foot is never aimed past the edge of the floor: the edge holds it
 * there, and a target beyond would set the two fighting every substep.
 */
function onTheFloor(fighter, target) {
  const arena = fighter.arena;
  if (!arena) return target;
  const margin = fighter.radius[P.lFoot] + 0.01;
  // Toward a drop edge, the floor runs on to the edge itself.
  const outer = arena.drop ? arena.drop.at - margin : arena.halfZ - margin;
  return [Math.max(-(arena.halfX - margin), Math.min(arena.halfX - margin, target[0])), target[1], Math.max(-(arena.halfZ - margin), Math.min(outer, target[2]))];
}

function rawFootTarget(fighter, foot) {
  if (foot.lifted) return toWorld(fighter, fighter.desired[foot.index]);
  if (!foot.step) {
    const base = foot.floor === undefined ? fighter.desired[foot.index][1] : fighter.desired[foot.index][1] + foot.floor;
    return [foot.planted[0], base + heelRise(fighter, foot, base), foot.planted[2]];
  }
  const t = foot.step.t;
  const ease = t * t * (3 - 2 * t);
  const along = vec.lerp(foot.step.from, foot.step.to, ease);
  if (foot.step.rel) {
    const swing = runSwing(fighter, foot.step);
    along[0] = swing.at[0];
    along[2] = swing.at[1];
  }
  // On terrain the foot rises to the next tread early (and drops to a lower one late), and clears the edge.
  const arc = Math.sin(Math.PI * (foot.step.early ? t ** WORLD.gait.heelUp : t));
  // (A step over a man he has seen lying there, stepOverBody: up over him for as long as the foot is above him.)
  const lifted = Math.max((foot.step.lift ?? WORLD.step.lift) * arc, foot.step.clear ? clearHeight(foot.step.clear, t) : 0);
  if (foot.step.floorFrom !== undefined) return [along[0], fighter.desired[foot.index][1] + lifted + stepHeight(foot.step, t), along[2]];
  return [along[0], fighter.desired[foot.index][1] + lifted, along[2]];
}

/**
 * Running, how far a planted foot's ankle rises off the floor as his hips go on past it (WORLD.runMode.heel): up on the ball of
 * the foot, the heel lifting, so that the leg pushing off behind him is no longer than it is (`reach` of its length, the knee
 * still a little bent). Held flat to the floor, a foot left 0.5 m behind his hips could be reached only by his hips coming down
 * to it: the stride's push-off dragged him into a crouch. No higher than `most` of his height (the heel up, the toes down).
 */
function heelRise(fighter, foot, base) {
  if (!(fighter.runPose > 0) || fighter.state !== 'up') return 0;
  const spec = WORLD.runMode.heel;
  const side = foot.index === P.lFoot ? 'l' : 'r';
  // (Where the pose has his hip, not where it has sagged to: the foot rises for the hips the pose wants.)
  const hip = toWorld(fighter, fighter.desired[P[`${side}Hip`]]);
  const behind = (hip[0] - foot.planted[0]) * Math.cos(fighter.yaw) - (hip[2] - foot.planted[2]) * Math.sin(fighter.yaw);
  if (behind <= 0) return 0;
  const reach = spec.reach * (fighter.body.lengths.thigh + fighter.body.lengths.shank);
  const flat = Math.hypot(hip[0] - foot.planted[0], hip[2] - foot.planted[2]);
  const ankle = hip[1] - Math.sqrt(Math.max(0, reach * reach - flat * flat));
  return Math.min(spec.most * fighter.body.heightM, Math.max(0, ankle - base)) * fighter.runPose;
}

/**
 * How fast a run's swinging foot is meant to go (the swing's own rate along its path, horizontally): its muscles drive it with
 * its target, not against it (at a sprint the foot comes through at twice the body's speed). Nothing for any other step: a
 * guard's quick step is placed, a planted foot stands.
 */
function swingVelocity(fighter, foot) {
  const step = foot.step;
  if (!step?.early || foot.lifted) return [0, 0, 0];
  if (step.rel) {
    // (Up and down too, as the arc rises and falls: held to no speed upwards, the foot lagged its arc and came down late.)
    const { velocity } = runSwing(fighter, step);
    const t = Math.min(1, Math.max(1e-3, step.t));
    const h = WORLD.gait.heelUp;
    const rise = step.lift ? (step.lift * Math.cos(Math.PI * t ** h) * Math.PI * h * t ** (h - 1)) / step.seconds : 0;
    return [velocity[0], rise, velocity[1]];
  }
  const t = step.t;
  const rate = (6 * t * (1 - t)) / step.seconds;
  return [(step.to[0] - step.from[0]) * rate, 0, (step.to[2] - step.from[2]) * rate];
}

/**
 * Where a run's swinging foot is on the floor's plane now, and how fast it goes ([x, z] each): on a cubic (Hermite) path in the
 * frame that goes with his stance, from the take-off (`step.rel`, from the stance's root) to the landing (`step.to`, from
 * where the stance will be when it lands), leaving with a little more travel back (WORLD.runMode.swing.back: off the toe
 * the foot goes on back a moment as it rises, the heel to the seat) and landing swept back under him (`pull`). It does not
 * trail far behind him and then reach far ahead, as a straight line from floor to floor did: the leg folds under him.
 */
function runSwing(fighter, step) {
  const spec = WORLD.runMode.swing;
  const t = Math.min(1, step.t);
  const T = step.seconds;
  const [vx, vz] = fighter.rootVelocity;
  const root = [fighter.root[0], fighter.root[1]];
  // From the stance where it will be as the foot lands.
  const left = (1 - t) * T;
  const end = [step.to[0] - (root[0] + vx * left), step.to[2] - (root[1] + vz * left)];
  const start = step.rel;
  // Tangents (per unit of the swing's share): back along his way.
  const back = [-vx * T * spec.back, -vz * T * spec.back];
  const pull = [-vx * T * spec.pull, -vz * T * spec.pull];
  const t2 = t * t;
  const t3 = t2 * t;
  const h00 = 2 * t3 - 3 * t2 + 1;
  const h10 = t3 - 2 * t2 + t;
  const h01 = -2 * t3 + 3 * t2;
  const h11 = t3 - t2;
  const d00 = 6 * t2 - 6 * t;
  const d10 = 3 * t2 - 4 * t + 1;
  const d01 = -6 * t2 + 6 * t;
  const d11 = 3 * t2 - 2 * t;
  const at = [0, 1].map((k) => root[k] + h00 * start[k] + h10 * back[k] + h01 * end[k] + h11 * pull[k]);
  const velocity = [vx, vz].map((v, k) => v + (d00 * start[k] + d10 * back[k] + d01 * end[k] + d11 * pull[k]) / T);
  return { at, velocity };
}

/** The floor height under a foot a share `t` of the way through a step onto terrain, and the clearance it needs over the edge. */
function stepHeight(step, t) {
  return stepBase(step.floorFrom, step.floorTo, t) + Math.max(0, step.floorTo - step.floorFrom) * 0.25 * Math.sin(Math.PI * t);
}

/** The floor height a foot a share `t` through a step from one floor to another has come to (it rises early, drops late). */
function stepBase(from, to, t) {
  const change = to - from;
  const early = Math.min(1, t * 1.7);
  const late = Math.min(1, Math.max(0, t * 1.5 - 0.4));
  return from + change * (change > 0 ? early * early * (3 - 2 * early) : late * late * (3 - 2 * late));
}

/**
 * On terrain, each step: the floor under each foot, and the height the stance
 * stands at: that of the lower foot (his legs are straight when standing: the hips cannot be higher than
 * the lower foot can reach, and the higher foot's knee bends). A foot that can reach its floor (within a
 * step up and WORLD.terrain.stepDown down of the stance) plants there; one that cannot dangles a step below; with neither on a floor he is
 * in the air and the stance falls with him. Not on his feet (down, rising, kneeling), the
 * stance's floor is the one under his hips, and fixed while he rises.
 */
function groundStance(fighter, dt) {
  const terrain = fighter.arena.terrain;
  const spec = WORLD.terrain;
  const lift = fighter.lift ?? 0;
  const pelvis = P.pelvis * 3;
  const feet = fighter.feet;
  if (!(fighter.state === 'up' && !fighter.mount && !fighter.crawling && !fighter.pin && !onKnees(fighter))) {
    fighter.air = false;
    if (fighter.state !== 'rising') {
      const under = floorAt(terrain, fighter.x[pelvis], fighter.x[pelvis + 2], fighter.x[pelvis + 1] + spec.stepUp);
      if (under > -Infinity) fighter.lift = under;
      // Well clear of the floor (thrown, fallen, knocked off a ledge): falling.
      fighter.air = fighter.x[pelvis + 1] - (under > -Infinity ? under : -Infinity) > spec.airborne;
    }
    feet.l.floor = feet.r.floor = fighter.lift ?? 0;
    return;
  }
  const reach = lift - spec.reachDown;
  const sides = ['l', 'r'];
  const real = [-Infinity, -Infinity];
  let bearing = 0;
  let lowest = Infinity;
  for (let k = 0; k < 2; k += 1) {
    const foot = feet[sides[k]];
    if (foot.lifted) continue;
    // A step just begun is aimed to land on one floor, not astride the edge of two, and no
    // more than a stride up: where the tread it points at is too high, it is cut short.
    if (foot.step && (foot.step.floorFrom === undefined || foot.step.retarget)) {
      const { from, to } = foot.step;
      let share = 1;
      while (share > 0.2 && floorAt(terrain, from[0] + (to[0] - from[0]) * share, from[2] + (to[2] - from[2]) * share, lift + spec.stepUp + 0.6) > lift + spec.sag + spec.stepUp) share -= 0.2;
      const aim = awayFromEdges(terrain, [from[0] + (to[0] - from[0]) * share, from[2] + (to[2] - from[2]) * share], lift + spec.stepUp);
      foot.step.to = [aim[0], to[1], aim[1]];
    }
    const at = foot.step ? foot.step.to : foot.planted;
    // (As far above the stance as the aim above allows: the stance is held `sag` under the lower foot's floor.)
    real[k] = floorAt(terrain, at[0], at[2], lift + spec.sag + spec.stepUp);
    if (real[k] >= reach) {
      bearing += 1;
      // The stance rises with the foot, not ahead of it: a foot part way through a step has come that far.
      lowest = Math.min(lowest, foot.step ? stepBase(foot.step.floorFrom ?? foot.floor ?? real[k], real[k], foot.step.t) : real[k]);
    }
  }
  let now = lift;
  const falling = fighter.air === true && fighter.v[pelvis + 1] < -spec.fallingSpeed;
  fighter.air = bearing === 0;
  // Coming down fast, he is in the air until a foot is on the floor (not caught by his legs in mid-air).
  if (falling && !fighter.air) {
    let touching = false;
    for (const side of sides) {
      const foot = feet[side];
      const y = fighter.x[foot.index * 3 + 1] - fighter.radius[foot.index];
      if (y - floorAt(terrain, fighter.x[foot.index * 3], fighter.x[foot.index * 3 + 2], y + spec.stepUp) < spec.touching) touching = true;
    }
    fighter.air = !touching;
  }
  if (fighter.air) {
    // Nothing under his feet: the stance goes down with him, the feet hanging under it.
    now = Math.min(lift, fighter.x[pelvis + 1] - fighter.desired[P.pelvis][1]);
    for (const side of sides) {
      const foot = feet[side];
      if (foot.step) foot.planted = foot.step.to;
      foot.step = null;
      if (!foot.lifted) foot.planted = [fighter.x[foot.index * 3], fighter.desired[foot.index][1], fighter.x[foot.index * 3 + 2]];
    }
  } else now = lift + (lowest - spec.sag - lift) * Math.min(1, dt * spec.liftRate);
  fighter.lift = now;
  for (let k = 0; k < 2; k += 1) {
    const foot = feet[sides[k]];
    if (foot.lifted) continue;
    const floor = fighter.air ? now - spec.airReach : real[k] >= reach ? real[k] : now - spec.stepDown;
    if (foot.step) {
      foot.step.floorFrom ??= foot.floor ?? floor;
      foot.step.floorTo = floor;
    } else foot.floor = floor;
  }
}

/** How long (s) the fighter was in the air (off every floor) in the spell that is on now, or ended no more than `together` ago; 0 if none. */
function airSpell(world, fighter) {
  if (fighter.airEnd === undefined || world.time - fighter.airEnd > WORLD.terrain.fall.together) return 0;
  return fighter.airEnd - fighter.airSince;
}

/** On terrain, note when each spell in the air begins and ends (a landing is hurt only after a real one: airSpell). */
function trackAir(fighter, time) {
  if (fighter.air) {
    if (!fighter.airWas) fighter.airSince = time;
    fighter.airEnd = time;
  }
  fighter.airWas = fighter.air === true;
}

// ---- Jumping (physics/jump.js: the body's numbers; WORLD.jump) ------------------------------

/** The jump he could make now: jump.js's takeoff with his legs as sound and fresh as they are, and why he cannot (null if he can). */
export function jumpNow(world, fighter) {
  // (On a robot dog's back: the robot's jump, physics/mounted.js.)
  if (fighter?.mount?.spec?.legs) return { ...mountJumpOf(world, fighter.mount), blocked: fighter.state !== 'up' ? 'down' : mountJumpBlocked(world, fighter.mount) };
  const model = jumpOf(fighter, { legs: limbShares(fighter).leg, strength: fighter.motorScale ?? 1 });
  let blocked = jumpBlocked(fighter, world.time);
  if (!blocked && legBroken(fighter)) blocked = 'hurt';
  if (!blocked && !model.can) blocked = 'weak';
  // (Anyone but the man played stops at empty: he cannot pay for it. The player can, into his overdraft.)
  if (!blocked && !fighter.player && fighter.stamina < model.cost) blocked = 'spent';
  return { ...model, blocked };
}

/**
 * Jump: he gathers (the hips dip `crouch.depth` of the push), then goes up at the speed his body gives (jumpNow), carrying the
 * way he was going (and `forward` of the takeoff along it); the flight is the body's own; he lands on his legs (landJump). It
 * costs stamina by the work. False if he cannot jump now.
 */
export function startJump(world, fighter, { hop = null, leap = null } = {}) {
  // On a robot dog's back (robotdogs.js `legs`), the robot jumps (physics/mounted.js mountJump): on the move, a leap the way it
  // is going; standing, straight up.
  const robot = fighter?.mount?.spec?.legs ? fighter.mount : null;
  if (robot) {
    if (fighter.state !== 'up') return false;
    const moving = Math.abs(robot.speed) > 0.3 || robot.goal.speed > 0.3;
    return mountJump(world, robot, { kind: moving ? 'leap' : 'up', heading: moving ? robot.goal.heading : robot.yaw });
  }
  const model = jumpNow(world, fighter);
  if (model.blocked) return false;
  const running = Math.max(WORLD.jump.crouch.running, 1 - Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]) / WORLD.jump.crouch.fast);
  // (A hop out of a blow, startEvade: paid for there, gathered in a flick, low, and away.)
  // (A leap over a man lying in his way, physics/stepover.js leapOver: the share of his jump that clears him, paid for as that
  // share of its work, gathered as a running take-off is, and carried on at the speed he has.)
  if (leap) {
    drawStamina(fighter, leap.cost);
    hop = { crouch: STEPOVER.leap.crouch, up: leap.up, away: [fighter.rootVelocity[0], fighter.rootVelocity[1]] };
    fighter.punch = null;
    fighter.guardHeld = false;
  } else if (!hop) drawStamina(fighter, model.cost);
  fighter.defence = null;
  fighter.rush = null;
  fighter.jump = {
    // (Gathered quicker and shallower on the run: a running takeoff has little dip.)
    phase: 'crouch', t: 0, model, base: fighter.lift, standing: fighter.lift ?? 0, depth: WORLD.jump.crouch.depth * model.push * running,
    crouch: hop ? hop.crouch : WORLD.jump.crouch.seconds * running,
    from: fighter.x[P.pelvis * 3 + 1], apex: -Infinity, takeoff: 0, ground: 0, landing: null, bumped: false,
    // (`away`: a hop's own push off the floor, m/s on the ground, [x, z]; `up` its share of his full jump's speed.)
    away: hop?.away ?? null, up: hop?.up ?? 1,
    // (`over`: the man he leaps, by id; in that flight the knees come up further and the feet part fore and aft: jumpStance.)
    over: leap ? leap.over : undefined,
  };
  if (hop) fighter.jump.depth *= hop.up;
  if (leap) (world.crossings ??= { step: 0, leap: 0 }).leap += 1;
  world.events.push({ time: world.time, kind: 'jump', fighter: fighter.id, height: leap ? leap.rise : model.height, leap: leap ? leap.over : undefined, effects: ['jumps'] });
  return true;
}

/**
 * How to get out of the blow coming at him (WORLD.evade), by where it comes: a cut swung low at the legs is hopped back out
 * of; one swung level at the head is ducked under; one swung level at the body is stepped back out of its arc; one from
 * above, a thrust, or nothing yet, is stepped aside from, far, off its line.
 */
export function evadeKind(punch) {
  const spec = punch?.spec;
  if (!spec || spec.kind !== 'strike') return 'aside';
  if (punch.zone === 'legs' || punch.zone === 'shins') return 'hop';
  if (spec.mode === 'thrust' || spec.path === 'aim') return 'aside';
  const level = blowSide(spec) !== 0 || spec.path === 'hook';
  if (!level) return 'aside';
  return punch.zone === 'head' ? 'duck' : 'back';
}

/**
 * Step out (the player's button, control.js): a whole-body evasion, larger than any defence, as the blow coming at him asks
 * (evadeKind). It costs `costJumps` of what his own jump would (physics/jump.js: the work of his body and gear), and he cannot
 * while carried on by a stroke of his own (overswing), on a horse, in the air or on his knees. Aside, he goes away from the
 * side the striker's weapon is on.
 */
export function startEvade(world, fighter) {
  if (fighter.state !== 'up' || fighter.netted || fighter.mount || fighter.jump || fighter.crawling || fighter.committed > 0) return false;
  const rule = WORLD.evade;
  const striker = world.fighters.find((other) => other.corner !== fighter.corner && other.punch?.target === fighter.id && !other.punch.landed) ?? null;
  // Going forward faster than a step can catch, the step out is a dive into a forward roll (physics/diveroll.js).
  if (wantsDiveRoll(world, fighter, striker)) return startDiveRoll(world, fighter, { reason: striker ? 'dives under the blow into a roll' : 'dives into a roll' });
  const kind = evadeKind(striker?.punch);
  const model = jumpOf(fighter, { legs: limbShares(fighter).leg, strength: fighter.motorScale ?? 1 });
  const cost = rule.costJumps * model.cost;
  if (!fighter.player && fighter.stamina < cost) return false;
  // Away from the weapon's side (his left +1), else either way.
  const blade = striker?.punch?.spec.path === 'blade' ? bladeFor(striker, striker.punch.spec) : null;
  const across = striker ? toLocal(fighter, point(striker.x, P[`${blade?.main ?? 'r'}Hand`]))[2] : 0;
  const side = Math.abs(across) > 0.05 ? -Math.sign(across) : world.random() < 0.5 ? 1 : -1;
  // A low cut is hopped out of if his legs can (the jump he has now: jumpNow); else stepped back from.
  const hop = kind === 'hop' && !jumpNow(world, fighter).blocked;
  drawStamina(fighter, cost);
  fighter.punch = null;
  fighter.guardHeld = false;
  fighter.defence = { name: 'evade', kind: kind === 'hop' && !hop ? 'back' : kind, t: 0, seconds: rule.seconds[kind] ?? rule.seconds.aside, side, from: striker?.id ?? null, cover: undefined };
  if (hop) {
    const away = vec.add(yawRotate([-rule.hop.back, 0, 0], fighter.yaw), yawRotate([0, 0, side * rule.hop.aside], fighter.yaw));
    fighter.defence = null;
    startJump(world, fighter, { hop: { crouch: rule.hop.crouch, up: rule.hop.up, away: [away[0], away[2]] } });
  }
  world.events.push({ time: world.time, kind: 'evade', fighter: fighter.id, how: kind, from: striker?.id ?? null, effects: [`steps out (${kind})`] });
  return true;
}

/** The floor under a foot (or any part) at (x, z), a stride above y: the terrain's, or the flat floor's. */
function floorBelow(fighter, x, y, z) {
  const terrain = fighter.arena.terrain;
  if (terrain) return floorAt(terrain, x, z, y + WORLD.terrain.stepUp);
  return floorUnder(fighter.arena, z);
}

/** A landing's bruise heals at WORLD.jump.land.heal (leg damage per s); a broken leg's does not matter. */
function healLandBruise(fighter, dt) {
  const bruise = fighter.landBruise;
  let left = 0;
  for (const side of ['l', 'r']) {
    const heal = Math.min(bruise[side], WORLD.jump.land.heal * dt);
    bruise[side] -= heal;
    fighter.legDamage[side] = Math.max(0, fighter.legDamage[side] - heal);
    left += bruise[side];
  }
  if (left <= 0) fighter.landBruise = undefined;
}

/** A jump's end: the stance his again (the floor's on terrain, the flat floor's lift otherwise), the flight over. */
function endJump(fighter) {
  const jump = fighter.jump;
  if (!jump) return;
  fighter.jump = null;
  fighter.air = false;
  if (fighter.arena.terrain) return;
  fighter.lift = jump.base;
  for (const foot of Object.values(fighter.feet)) foot.floor = undefined;
}

/** Each step of a jump: the crouch, the flight (the stance following the hips, the feet tucked, a ceiling stopping him) and the landing's dip. */
function jumpStance(world, fighter, dt) {
  const jump = fighter.jump;
  // Knocked down, mounted or on his knees in the meantime: the jump is over (a man falling is the floor's).
  if (fighter.state !== 'up' || fighter.mount || fighter.crawling) {
    endJump(fighter);
    return;
  }
  const spec = WORLD.jump;
  const pelvis = P.pelvis * 3;
  jump.t += dt;
  if (jump.phase === 'crouch') {
    const share = Math.min(1, jump.t / jump.crouch);
    fighter.lift = jump.standing - jump.depth * share * share * (3 - 2 * share);
    // (Run off the edge while gathering: he goes from the last foot down, not on over the drop.)
    if (share >= 1 || overTheDrop(fighter, jump.standing)) launch(world, fighter);
    return;
  }
  const feet = fighter.feet;
  if (jump.phase === 'air') {
    fighter.air = true;
    const y = fighter.x[pelvis + 1];
    const vy = fighter.v[pelvis + 1];
    jump.apex = Math.max(jump.apex, y);
    // The knees come up as he rises and go down again to meet the floor. The stance is where his feet are: over the hips'
    // standing height by the tuck (its floor is what a ledge's face is measured from: keepClearOfSolids), under the hips as they fly.
    const leaping = jump.over !== undefined;
    const tuck = (leaping ? STEPOVER.leap.tuck : spec.tuck) * jumpLegLength(fighter) * Math.max(0, Math.min(1, 1 + vy / (0.35 * Math.max(0.5, jump.model.v))));
    // (Over a body, one leg leads and the other trails, widest at the top of the flight, together again as he comes down.)
    const split = leaping ? STEPOVER.leap.split * jumpLegLength(fighter) * Math.max(0, Math.min(1, 1 - Math.abs(vy) / Math.max(0.5, jump.model.v * jump.up))) : 0;
    const pace = split ? Math.hypot(fighter.v[pelvis], fighter.v[pelvis + 2]) : 0;
    fighter.lift = y - fighter.desired[P.pelvis][1] + tuck;
    const turned = yawRotate(fighter.desired[P.pelvis], fighter.yaw);
    fighter.root[0] = fighter.x[pelvis] - turned[0];
    fighter.root[1] = fighter.x[pelvis + 2] - turned[2];
    fighter.rootVelocity[0] = fighter.v[pelvis];
    fighter.rootVelocity[1] = fighter.v[pelvis + 2];
    for (const foot of Object.values(feet)) {
      if (foot.step) foot.planted = foot.step.to;
      foot.step = null;
      if (!foot.lifted) {
        const under = toWorld(fighter, fighter.desired[foot.index]);
        foot.planted = [under[0], fighter.desired[foot.index][1], under[2]];
        if (pace > 0.3) {
          const lead = foot.index === P.lFoot ? 1 : -1;
          foot.planted[0] += (lead * split * fighter.v[pelvis]) / pace;
          foot.planted[2] += (lead * split * fighter.v[pelvis + 2]) / pace;
        }
      }
      foot.floor = fighter.lift;
    }
    // Come to rest across a ledge on his hips or his belly, his feet hanging under its edge: the jump fell short. He slides
    // back off it and goes down (a ledge is got onto on the feet, not scrambled up).
    if (jump.t > 0.15 && Math.abs(vy) < 0.05) {
      const hips = floorBelow(fighter, fighter.x[pelvis], y - fighter.radius[P.pelvis], fighter.x[pelvis + 2]);
      if (y - fighter.radius[P.pelvis] - hips < 0.03) {
        endJump(fighter);
        fighter.knock = [0, 0, 0];
        const back = yawRotate([-WORLD.jump.slideBack, 0, 0], fighter.yaw);
        for (let index = 0; index < fighter.v.length; index += 3) {
          fighter.v[index] += back[0];
          fighter.v[index + 2] += back[2];
        }
        fall(world, fighter, 'falls short of the ledge');
        return;
      }
    }
    // Headroom: rising into a ceiling, his head stops there and so does he.
    const terrain = fighter.arena.terrain;
    if (terrain?.ceilings && vy > 0) {
      const head = P.head * 3;
      const radius = fighter.radius[P.head];
      const ceiling = ceilingAt(terrain, fighter.x[head], fighter.x[head + 2], fighter.x[head + 1] - radius);
      if (fighter.x[head + 1] + radius >= ceiling - 0.03) {
        for (let index = 1; index < fighter.v.length; index += 3) fighter.v[index] = Math.min(0, fighter.v[index]);
        if (!jump.bumped) world.events.push({ time: world.time, kind: 'impact', fighter: fighter.id, target: 'head', speed: vy, effects: ['head against the ceiling'] });
        jump.bumped = true;
      }
    }
    // Coming down (or come to rest on a ledge): the first foot on a floor is the landing. (A flight cannot last: 3 s is down.)
    if ((vy < 0.2 && jump.t > 0.1) || jump.t > 3) {
      let floor = -Infinity;
      let touched = false;
      for (const foot of Object.values(feet)) {
        const at = foot.index * 3;
        const bottom = fighter.x[at + 1] - fighter.radius[foot.index];
        const under = floorBelow(fighter, fighter.x[at], bottom, fighter.x[at + 2]);
        floor = Math.max(floor, under);
        // (A step ahead at the speed he falls: met the step before, not a step into the floor at full speed.)
        if (bottom - under < WORLD.terrain.touching + 0.02 + Math.max(0, -fighter.v[at + 1]) * dt) touched = true;
      }
      // (Or the hips are down to standing height over that floor: the legs, reaching down, are on it.)
      if (y - floor <= fighter.desired[P.pelvis][1] - WORLD.terrain.sag || jump.t > 3) touched = true;
      if (touched) landJump(world, fighter, -vy, floor);
    }
    return;
  }
  // The landing: the knees give and come back.
  const landing = jump.landing;
  const share = Math.min(1, jump.t / landing.seconds);
  const dip = landing.dip * (share < 0.3 ? Math.sin((share / 0.3) * Math.PI * 0.5) : 0.5 + 0.5 * Math.cos(((share - 0.3) / 0.7) * Math.PI));
  fighter.lift = jump.ground - dip;
  if (share >= 1) {
    fighter.lift = fighter.arena.terrain ? jump.ground : jump.base;
    endJump(fighter);
  }
}

const jumpLegLength = (fighter) => fighter.body.lengths.thigh + fighter.body.lengths.shank;

/** Whether both feet are over a floor well under the one he gathered on (he has run off its edge). */
function overTheDrop(fighter, standing) {
  for (const foot of Object.values(fighter.feet)) {
    const at = foot.index * 3;
    if (floorBelow(fighter, fighter.x[at], fighter.x[at + 1] - fighter.radius[foot.index], fighter.x[at + 2]) > standing - WORLD.terrain.reachDown) return false;
  }
  return true;
}

/** Off the floor: every part given the takeoff speed (enough, from the crouch, to lift the hips `height` over where he stood). */
function launch(world, fighter) {
  const jump = fighter.jump;
  const spec = WORLD.jump;
  const pelvis = P.pelvis * 3;
  const standingY = jump.standing + fighter.desired[P.pelvis][1];
  const below = Math.max(0, standingY - fighter.x[pelvis + 1]);
  const up = Math.sqrt((jump.model.v * jump.up) ** 2 + 2 * WORLD.gravity * below);
  // A hop out of a blow (startEvade) is pushed away off the floor as much as up.
  if (jump.away) {
    fighter.rootVelocity[0] = jump.away[0];
    fighter.rootVelocity[1] = jump.away[1];
    for (let index = 0; index < fighter.v.length; index += 3) {
      fighter.v[index] = jump.away[0];
      fighter.v[index + 1] = up;
      fighter.v[index + 2] = jump.away[1];
    }
    jump.phase = 'air';
    jump.t = 0;
    jump.takeoff = world.time;
    fighter.air = true;
    return;
  }
  // Moving, the jump goes along his way.
  const speed = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
  const along = speed > 0.3 ? [fighter.rootVelocity[0] / speed, fighter.rootVelocity[1] / speed] : [0, 0];
  const push = spec.forward * jump.model.v;
  fighter.rootVelocity[0] += along[0] * push;
  fighter.rootVelocity[1] += along[1] * push;
  for (let index = 0; index < fighter.v.length; index += 3) {
    fighter.v[index] += along[0] * push;
    fighter.v[index + 1] = up;
    fighter.v[index + 2] += along[1] * push;
  }
  jump.phase = 'air';
  jump.t = 0;
  jump.takeoff = world.time;
  fighter.air = true;
}

/**
 * Down on his feet at `speed` m/s onto the floor at `floor`: his legs take it (jump.js jumpLanding), and only they (the fall's
 * landOnFeet and the legs' joint strain stand aside: WORLD.jump.land.grace). A soft landing is a dip of the knees; a hard one buckles
 * them (stamina), past `stumble` he is unsteady and his legs bruised (healing), past `fall` he goes over, past his bones' threshold
 * a knee may break. He can jump again after `recover`.
 */
function landJump(world, fighter, speed, floor) {
  const jump = fighter.jump;
  const landing = jumpLanding(fighter, speed, { legs: limbShares(fighter).leg, strength: fighter.motorScale ?? 1 });
  if (world.ear) soundDown(world, fighter, 'land', particleAt(fighter, P.lFoot), speed);
  jump.phase = 'land';
  jump.t = 0;
  jump.landing = landing;
  fighter.air = false;
  const terrain = fighter.arena.terrain;
  jump.ground = terrain ? floor - WORLD.terrain.sag : 0;
  const hips = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  for (const foot of Object.values(fighter.feet)) {
    if (foot.lifted) continue;
    const at = foot.index * 3;
    foot.planted = [fighter.x[at], fighter.desired[foot.index][1], fighter.x[at + 2]];
    foot.floor = terrain ? floorBelow(fighter, fighter.x[at], fighter.x[at + 1] - fighter.radius[foot.index], fighter.x[at + 2]) : undefined;
    // Come down with one foot on a ledge and the other over the floor below: that foot is brought in onto the ledge (toward
    // his hips), not left to drag the stance down off it.
    if (terrain && foot.floor < floor - 0.04) {
      const toward = [hips[0] - fighter.x[at], hips[1] - fighter.x[at + 2]];
      const reach = Math.hypot(toward[0], toward[1]) || 1;
      for (let along = 0.05; along <= 0.6; along += 0.05) {
        const place = [fighter.x[at] + (toward[0] / reach) * along, fighter.x[at + 2] + (toward[1] / reach) * along];
        if (Math.abs(floorAt(terrain, place[0], place[1], floor + WORLD.terrain.stepUp) - floor) > 0.04) continue;
        awayFromEdges(terrain, place, floor + WORLD.terrain.stepUp, 0.08);
        foot.planted = [place[0], fighter.desired[foot.index][1], place[1]];
        foot.floor = floor;
        break;
      }
    }
  }
  // Come down on a ledge near its edge: the stance is brought on over it (along his way), so that neither foot's place under
  // it is off the edge (the stance stands on the lower foot: a foot left over the drop would take him back down it).
  if (terrain) settleOnLedge(fighter, terrain, floor);
  // (A leap over a man is a long stride: he can bound again once his legs are back under him, the dip over.)
  fighter.jumpReadyAt = world.time + landing.seconds + (jump.over !== undefined ? 0 : landing.recover);
  fighter.jumpLandedAt = world.time;
  // His legs take the fall: the body's way down is stopped by them (the dip is the stance's), not by the floor meeting each
  // part at full speed in one substep (a spike the joints and the floor's own fall rules would read as a far worse landing).
  for (let index = 1; index < fighter.v.length; index += 3) fighter.v[index] = Math.max(0, fighter.v[index]);
  if (landing.stamina > 0) drawStamina(fighter, landing.stamina);
  const effects = [landing.fall ? 'lands hard and goes over' : landing.stumble ? 'stumbles as he lands' : landing.buckle ? 'knees buckle' : 'lands lightly'];
  if (landing.bruise > 0) {
    // A bruise, healing (updateTimers): his legs a little weaker for some seconds.
    const bruise = (fighter.landBruise ??= { l: 0, r: 0 });
    for (const side of ['l', 'r']) {
      fighter.legDamage[side] += landing.bruise;
      bruise[side] += landing.bruise;
    }
    effects.push('legs jarred by the landing');
  }
  if (landing.fracture > 0 && world.random() < landing.fracture) {
    const side = world.random() < 0.5 ? 'l' : 'r';
    fighter.legDamage[side] += landing.legDamage - landing.bruise;
    effects.push('a leg broken by the landing');
    world.events.push({ time: world.time, kind: 'land', fighter: fighter.id, speed, ratio: landing.ratio, height: jump.apex - jump.from, effects });
    breakJoint(world, fighter, `${side}Knee`);
    endJump(fighter);
    return;
  }
  if (landing.trunk > 0) addDamage(fighter, 'trunk', landing.trunk, false);
  world.events.push({ time: world.time, kind: 'land', fighter: fighter.id, speed, ratio: landing.ratio, height: jump.apex - jump.from, effects });
  if (landing.fall) {
    endJump(fighter);
    fighter.knock = [0, 0, 0];
    // Coming down going forward faster than his feet can catch, and pressing on, he rolls it out instead (physics/diveroll.js).
    if (wantsDiveRoll(world, fighter)) startDiveRoll(world, fighter, { gathered: true, reason: 'lands and rolls it out' });
    else fall(world, fighter, 'lands hard');
    return;
  }
  if (landing.stumble) fighter.wobble = standWobble(fighter);
  // A leap over a man that came down short, or on the next man: the foot's footing on him, as any step's (footDown).
  if (jump.over !== undefined) for (const foot of Object.values(fighter.feet)) if (fighter.state === 'up' && !foot.lifted) footDown(world, fighter, foot, true);
}

/**
 * After a landing on terrain at `floor`: if the stance's root or either foot's place in his stance (the pose's, from the root)
 * is over a lower floor, the root is moved on along his way (his speed's, else his facing) by as little as puts all of them
 * on the landing floor, at most WORLD.jump.settle m; the feet are planted there.
 */
function settleOnLedge(fighter, terrain, floor) {
  const stepUp = WORLD.terrain.stepUp;
  const onIt = (x, z) => Math.abs(floorAt(terrain, x, z, floor + stepUp) - floor) <= 0.04;
  const places = (dx, dz) => [[fighter.root[0] + dx, fighter.root[1] + dz], ...['l', 'r'].map((side) => {
    const at = toWorld(fighter, fighter.desired[fighter.feet[side].index]);
    return [at[0] + dx, at[2] + dz];
  })];
  if (places(0, 0).every(([x, z]) => onIt(x, z))) return;
  const speed = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
  const way = speed > 0.2 ? [fighter.rootVelocity[0] / speed, fighter.rootVelocity[1] / speed] : [Math.cos(fighter.yaw), -Math.sin(fighter.yaw)];
  for (let along = 0.05; along <= WORLD.jump.settle + 1e-9; along += 0.05) {
    const dx = way[0] * along;
    const dz = way[1] * along;
    if (!places(dx, dz).every(([x, z]) => onIt(x, z))) continue;
    fighter.root[0] += dx;
    fighter.root[1] += dz;
    for (const side of ['l', 'r']) {
      const foot = fighter.feet[side];
      if (foot.lifted) continue;
      const at = toWorld(fighter, fighter.desired[foot.index]);
      foot.step = null;
      foot.planted = [at[0], fighter.desired[foot.index][1], at[2]];
      foot.floor = floor;
    }
    return;
  }
}

// ---- Stepping -------------------------------------------------------------

// The fighters stepping this substep, refilled each substep (not reallocated).
const moving = [];
// Counts outer steps (any world's): what a fighter's per-step caches are stamped with (limbShares).
let stepStamp = 0;

/** Advance the world by `dt` seconds (one outer step, several substeps). */
export function step(world, dt) {
  // The men's hips in a grid for the step's looks round a man (crowdgrid.js: nearestOpponent's, the same answers).
  return withCrowdGrid('step', world, () => stepWorld(world, dt));
}

function stepWorld(world, dt) {
  stepStamp += 1;
  measureNearestFoes(world);
  world.steps = (world.steps ?? 0) + 1;
  // The press of the bodies that touched last step (physics/press.js): what bears on each man, and the knock where it is not held.
  solvePress(world, dt, balanceFooting);
  // Fieldworks and soft ground (an arena's `works`: physics/fieldworks.js): how deep each man stands, how the mud holds his legs, who is smothering.
  if (world.arena.works) mireStep(world, dt);
  for (const fighter of world.fighters) {
    if (fighter.state === 'out') fighter.outFor = (fighter.outFor ?? 0) + dt;
    if (gone(fighter)) {
      // (Left lying, he bleeds on.)
      if (!fighter.dormant) bleedOn(world, fighter, dt);
      continue;
    }
    if (fighter.mount) goalFromFootwork(world, fighter, dt);
    // Set for horse, or getting into it or out of it (physics/setpoint.js).
    if (fighter.brace) stepBrace(fighter, dt);
    moveRoot(world, fighter, dt);
    // With the table on, a pose on foot has his timers run on his own beat, for the time since (TABLE_DUEL poseBeat); a man come
    // out of the poses has what is owed him run with his step. (Walked every step still: walked on the beat, Sarhu's poses came
    // to grips the later, and fewer went down.)
    const owed = (fighter.poseOwed ?? 0) + dt;
    if (tableOn(world) && TABLE_DUEL.poseBeat && fighter.detail === 'proxy' && !fighter.mount) {
      fighter.poseOwed = owed;
      if (!proxyBeat(world, fighter)) continue;
    }
    fighter.poseOwed = 0;
    updateTimers(world, fighter, owed);
    // A pose (a proxy) is worked out on its own beat, every WORLD.tiers.proxyEvery steps, for that long.
    if (fighter.detail === 'proxy' && !proxyBeat(world, fighter)) continue;
    const span = fighter.detail === 'proxy' ? dt * proxyEveryOf(fighter) : dt;
    updateIntent(world, fighter, span);
    updateFeet(world, fighter, span);
    // A jump under way holds the stance itself (crouch, flight, landing); otherwise, on terrain, the floor does.
    if (fighter.jump) jumpStance(world, fighter, span);
    if (fighter.arena.terrain) {
      if (!fighter.jump && !fighter.climbing) groundStance(fighter, span);
      trackAir(fighter, world.time);
    }
  }
  chooseDetail(world);
  const h = dt / WORLD.substeps;
  const stride = coarseStride(world);
  // The men the substeps have anything to do for, and each one's rate, once a step (physicalMen): a big battle is mostly poses.
  const bodies = physicalMen(world, stride);
  for (let substep = 0; substep < WORLD.substeps; substep += 1) {
    const time = world.time + substep * h;
    // Horses move on their own (rigid bodies), and carry their riders. A coarse horse (chooseHorseDetail) steps with the coarse men.
    for (const horse of world.horses) {
      horse.stepped = horse.detail !== 'coarse' || substep % stride === stride - 1;
      if (horse.stepped) stepHorse(world, horse, horse.detail === 'coarse' ? stride * h : h);
    }
    moving.length = 0;
    movingSpan.length = 0;
    // (A man cut through the trunk is two limp bodies, stepped below: stepHalves.)
    for (let at = 0; at < bodies.length; at += 1) {
      const fighter = bodies[at];
      const every = stepEvery[bodyIndex[at]];
      if (every === 0 || substep % every !== every - 1 || fighter.halves || asleep(fighter)) continue;
      moving.push(fighter);
      movingSpan.push(every === 1 ? h : every * h);
    }
    for (let at = 0; at < moving.length; at += 1) {
      const fighter = moving[at];
      const own = movingSpan[at];
      if (isLimp(fighter)) relaxedTone(fighter, own);
      integrate(fighter, own, time);
      if (fighter.mount) seatRider(fighter, own);
    }
    for (let at = 0; at < moving.length; at += 1) {
      const fighter = moving[at];
      const own = movingSpan[at];
      solveConstraints(fighter, own);
      solveJointLimits(world, fighter, own);
      if (fighter.weapon?.held) updateWeapon(fighter, own);
      if (fighter.offWeapon?.held) updateWeapon(fighter, own, fighter.offWeapon);
    }
    for (let at = 0; at < bodies.length; at += 1) if (bodies[at].clinch) holdClinch(world, bodies[at]);
    for (let at = 0; at < bodies.length; at += 1) if (bodies[at].rush?.shoot !== undefined) shootStep(world, bodies[at]);
    for (let at = 0; at < bodies.length; at += 1) if (bodies[at].pin) holdPin(world, bodies[at], h);
    collideFighters(world, h, time, substep);
    if (world.horses.length) {
      strikeHorses(world, time);
      collideHorses(world, h);
    }
    stepWhips(world, h);
    for (let at = 0; at < bodies.length; at += 1) {
      const fighter = bodies[at];
      if (fighter.halves) {
        if (!fighter.dormant) stepHalves(world, fighter, h, time);
        continue;
      }
      if (posed[bodyIndex[at]]) continue;
      if (asleep(fighter)) {
        fighter.prev.set(fighter.x);
        fighter.v.fill(0);
        continue;
      }
      const every = stepEvery[bodyIndex[at]];
      if (every === 0 || substep % every !== every - 1) continue;
      const own = every === 1 ? h : every * h;
      collideGround(world, fighter, own, world.arena);
      for (let index = 0; index < fighter.v.length; index += 1) fighter.v[index] = (fighter.x[index] - fighter.prev[index]) / own;
      if (fighter.poseVelocity) holdPoseVelocity(world, fighter, own);
      stopAtLimits(fighter);
      resistLimbTwist(world, fighter);
      settleWhenStill(fighter, own);
      if (fighter.mount) seatRider(fighter, own);
    }
    for (const impulse of world.pendingImpulses) deliverImpulse(impulse);
    world.pendingImpulses = [];
    if (world.crashQueued) {
      for (const fighter of world.crashQueued) fighter.crashDv = null;
      world.crashQueued.length = 0;
    }
  }
  for (const fighter of world.fighters) {
    if (fighter.detail !== 'proxy' || fighter.dormant || fighter.halves) continue;
    if (fighter.mount) carryProxyRider(world, fighter, dt);
    else if (proxyBeat(world, fighter)) {
      // The pose he is leaving, and when: drawn between it and the new one until the next beat (main.js smoothProxies), so on
      // screen he moves every frame though he is posed every `proxyEvery` steps.
      (fighter.proxyFrom ??= new Float32Array(fighter.x.length)).set(fighter.x);
      fighter.proxyDirs = [fighter.weapon?.dir?.slice() ?? null, fighter.offWeapon?.dir?.slice() ?? null];
      fighter.proxyAt = world.steps;
      fighter.proxyEvery = proxyEveryOf(fighter);
      poseProxy(fighter, dt * fighter.proxyEvery);
    }
  }
  for (const horse of world.horses) {
    horseTimers(world, horse, dt);
    if (horse.rider === null) loseHorse(world, horse);
  }
  for (const fighter of world.fighters) {
    if (fighter.dormant) continue;
    trackHandSpeed(fighter);
    // Heard: a weapon's stroke whooshing through the air, at its fastest.
    if (world.ear) {
      for (const weapon of heldBlades(fighter)) trackSwing(world, fighter, weapon, strokeOf(fighter, weapon));
      trackPunchSwing(world, fighter);
    }
    if (fighter.mount) keepSeat(world, fighter);
    else checkBalance(world, fighter);
    if (fighter.state !== 'up' && fighter.state !== 'rising') knockOff(world, fighter, null);
    if (world.arena.terrain) lostToSea(world, fighter);
  }
  moveProps(world, dt);
  moveDebris(world, dt);
  if (world.arrows.length) flyArrows(world, dt);
  if (world.nets?.length) flyNets(world, dt);
  if (world.thrown?.length) flyThrown(world, dt);
  if (world.artillery) stepArtillery(world, dt);
  if (world.siegeLadders) stepLadders(world, dt);
  if (world.flame) stepFlame(world, dt);
  if (world.brushTouches) holdBrushes(world, dt);
  // Weapons left in bodies ride the parts they are in (physics/lodge.js).
  if (world.lodging && world.debris.length) carryStuck(world);
  payForBlocks(world);
  world.time += dt;
  world.lastDt = dt;
}

// The step's men as flat arrays by man (his place in world.fighters), filled once a step after chooseDetail (physicalMen) and
// read by every substep, in place of asking each man's `detail` by name eight times a step in each of the substep's loops:
// - `stepEvery`: the substeps between his steps, each that many substeps long: 1 a man in full, WORLD.tiers.unseen.stride an
//   unseen one (an exchange the player does not perceive), the fight's coarse stride a coarse one; 0 one the substeps do not
//   move (a pose; a dormant man of a level whose detail was never chosen). He steps on the last substep of each `stepEvery`.
// - `posed`: 1 a pose (a proxy): out of the contacts, not stepped, not put to sleep.
// - `bodies` and `bodyIndex`: the men the substeps have anything to do for, in the order of world.fighters, and each one's
//   place there: every man not a pose, and any pose holding, held or cut in two (his hold and his halves are still worked).
// (A native port's shape: NativeArray<byte> by man and a NativeList<int> of the active, filled by the tier job.)
let stepEvery = new Uint8Array(0);
let posed = new Uint8Array(0);
const bodies = [];
const bodyIndex = [];
const movingSpan = [];

/** The substeps between a man's steps by his detail (see stepEvery): what steppingNow and spanOf answered man by man. */
function stepEveryOf(detail, stride) {
  return detail === 'full' ? 1 : detail === 'coarse' ? stride : detail === 'unseen' ? WORLD.tiers.unseen.stride : 0;
}

/** Fill the step's flat arrays (stepEvery, posed, bodies) from each man's detail as chooseDetail left it; returns `bodies`. */
function physicalMen(world, stride) {
  const fighters = world.fighters;
  const count = fighters.length;
  if (stepEvery.length < count) {
    stepEvery = new Uint8Array(count * 2);
    posed = new Uint8Array(count * 2);
  }
  bodies.length = 0;
  bodyIndex.length = 0;
  // The step's counts, for the cost model (detailload.js modelledCost): how many men of each rate, how many horses of each.
  const load = (world.stepLoad ??= { full: 0, unseen: 0, coarse: 0, pose: 0, horseFull: 0, horseCoarse: 0 });
  load.full = 0;
  load.unseen = 0;
  load.coarse = 0;
  load.pose = 0;
  load.horseFull = 0;
  load.horseCoarse = 0;
  for (const horse of world.horses) {
    if (horse.detail === 'coarse') load.horseCoarse += 1;
    else if (horse.state !== 'down') load.horseFull += 1;
  }
  for (let index = 0; index < count; index += 1) {
    const fighter = fighters[index];
    const pose = fighter.detail === 'proxy';
    posed[index] = pose ? 1 : 0;
    stepEvery[index] = stepEveryOf(fighter.detail, stride);
    // (A man left lying, or of a level's sleeping section, costs nothing.)
    if (!gone(fighter)) {
      if (pose) load.pose += 1;
      else if (fighter.detail === 'full') load.full += 1;
      else if (fighter.detail === 'unseen') load.unseen += 1;
      else load.coarse += 1;
    }
    // (The contacts' lists of a man not among the bodies are left empty: collideCrowd fills only the bodies'.)
    if (crowdNeighbours[index]) crowdNeighbours[index].length = 0;
    if (pose && !fighter.halves && !fighter.clinch && !fighter.pin) continue;
    bodies.push(fighter);
    bodyIndex.push(index);
  }
  return bodies;
}

/**
 * Balance. A fighter whose hips are knocked moving faster than they meant to
 * move, or are carried too far outside the feet, goes over: down, not
 * counted, and up again after a moment. Strong legs hold more.
 */
function checkBalance(world, fighter) {
  // Kneeling over a man held down is a base of its own, not a fall.
  if (fighter.state !== 'up' || fighter.handsDown || fighter.pin || fighter.crawling || onKnees(fighter)) return;
  // Gathering for a jump or in the air, his feet are no base (the landing is his legs': landJump).
  if (fighter.jump && fighter.jump.phase !== 'land') return;
  const legRatio = fighter.body.motorForce[P.pelvis] / (fighter.body.massKg * WORLD.gravity);
  // Worn joints step less sharply (aging.js).
  const legs = Math.max(0.5, Math.min(1.3, legRatio / WORLD.legStrengthTypical)) * (WORLD.jointFootwork + (1 - WORLD.jointFootwork) * (fighter.body.joints ?? 1)) * (1 - WORLD.balance.legDamageCost * Math.min(1, (fighter.legDamage.l + fighter.legDamage.r) / (2 * legCapacity())));
  const knock = Math.hypot(fighter.knock[0], fighter.knock[2]);
  // The legs soak the knock up over a few tenths of a second, stepping.
  const decay = Math.exp(-WORLD.balance.absorbPerSecond * world.lastDt);
  fighter.knock = fighter.knock.map((value) => value * decay);
  // Carried outside a two-footed base counts too (one foot up is a kick).
  // The base is the ground between the feet: hips over the front foot of a
  // long lunge are on it; what counts is how far outside it they are.
  const planted = Object.values(fighter.feet).every((foot) => !foot.lifted);
  // (A runner's hips are never over a base: they are carried from one foot to the other.)
  // (An animal running on all fours: a style's `charge.fours`: its base runs from its feet to its hands.)
  // (And a body on its knuckles, physics/quadruped.js: its base runs from its feet to its hands, charging or not.)
  const fours = (fighter.rush && STYLES[fighter.style]?.charge?.fours) || quadBearing(fighter);
  const between = (a, b) => vec.scale(vec.add(point(fighter.x, a), point(fighter.x, b)), 0.5);
  const outside = fours ? outsideBase(point(fighter.x, P.pelvis), between(P.lFoot, P.rFoot), handsBase(fighter)) : planted && !striding(fighter) ? outsideBase(point(fighter.x, P.pelvis), point(fighter.x, P.lFoot), point(fighter.x, P.rFoot)) : 0;
  const legLength = fighter.body.lengths.thigh + fighter.body.lengths.shank;
  // Heels make it easy to go over; riot gear's wide stance and weight, hard.
  // (Wet clay under him, fieldworks.js `mired`: a shove puts him down sooner.)
  // (On a ladder his hands are on its rails as well as his feet on a rung: LADDERS.climb.hold.)
  // (Spent, his legs hold him up less, as they lift him less off the floor: limbShares' leg fatigue, WORLD.rise.legFatigue.)
  const tired = 1 - WORLD.rise.legFatigue * (1 - fatigueScale(fighter.stamina) * heatStrength(fighter));
  const footing = legs * tired * fighter.body.gear.balance * (fighter.netted ? NET.footing : 1) * (fighter.mired?.footing ?? 1) * (fighter.climbing ? LADDERS.climb.hold : 1);
  // Knocked about in armour: reeling, not falling, unless it is too much.
  const pushed = knock / (WORLD.balance.speed * footing);
  const overreached = outside / (WORLD.balance.reach * legLength * footing);
  if (pushed > 1 || overreached > 1) {
    // Driven past his feet by a blow (not by his own lunge): in armour he
    // stumbles and reels, getting his feet back under him, if it was not too much.
    const struck = Math.max(...fighter.hitAt) > world.time - WORLD.stagger.hitWithin;
    if (world.time < (fighter.stumbleUntil ?? -1)) return;
    // His poise takes the blow's share of it: in heavy armour a step catches him without his reeling.
    const severity = Math.max(pushed, overreached) / poiseOf(fighter);
    if (struck && severity < WORLD.stagger.startAt && armoured(fighter)) {
      fighter.knock = [0, 0, 0];
      fighter.stumbleUntil = world.time + WORLD.stagger.catchSeconds;
      return;
    }
    if (struck && staggerInstead(world, fighter, severity, null)) {
      fighter.knock = [0, 0, 0];
      fighter.stumbleUntil = world.time + WORLD.stagger.catchSeconds;
      return;
    }
  } else stagger(world, fighter, pushed, null);
  if (knock > WORLD.balance.speed * footing || outside > WORLD.balance.reach * legLength * footing) {
    fighter.knock = [0, 0, 0];
    // (Driven by the press this step, physics/press.js: borne down by the men pushing.)
    const reason = knock > WORLD.balance.speed * footing ? (fighter.press?.knock > 0 ? 'borne down by the press' : 'knocked off balance') : 'overreached';
    fall(world, fighter, reason, !planted);
  }
}

/** Over he goes (not counted as a knockdown): the muscles let go, and up again after a moment. */
export function fall(world, fighter, reason, onOneFoot = false) {
  fighter.state = 'down';
  shakenLoose(world, fighter);
  fighter.punch = null;
  fighter.rush = null;
  fighter.clinch = null;
  fighter.downTimer = WORLD.balance.fallSeconds;
  world.events.push({ time: world.time, kind: 'fell', fighter: fighter.id, onOneFoot, effects: [reason] });
}

/**
 * The player's overdraft, each step (physics/overdraft.js): a cost that would pass the floor has made him faint (`faintDue`); the
 * grace after waking runs down; the screen's black is held while he lies in the faint and clears once he is getting up.
 */
function overdraftStep(world, fighter, dt) {
  const spec = WORLD.overdraft;
  fighter.faintGrace = Math.max(0, (fighter.faintGrace ?? 0) - dt);
  if (fighter.faintDue) {
    fighter.faintDue = false;
    // (Not on a horse: the saddle holds him; not already down or getting up.)
    if (fighter.state === 'up' && !fighter.mount) faintAway(world, fighter);
  }
  if (fighter.fainted && fighter.state === 'down') fighter.blackout = 1;
  else if (fighter.blackout > 0) fighter.blackout = Math.max(0, fighter.blackout - dt / spec.clearSeconds);
}

/** Out of breath at the floor: down like any fall, not counted as a knockdown and no knockout, for `faintSeconds` at least. */
function faintAway(world, fighter) {
  fall(world, fighter, 'fainted');
  fighter.downTimer = WORLD.overdraft.faintSeconds;
  fighter.fainted = true;
  fighter.blackout = 1;
}

/** He starts to get up from a faint: breath enough to stand in a daze (the screen still dim), and no second faint for a while. */
function wakeFromFaint(fighter) {
  fighter.fainted = false;
  fighter.stamina = WORLD.overdraft.wakeStamina;
  fighter.windDebt = 0;
  fighter.faintGrace = WORLD.overdraft.graceSeconds;
}

/** How far a point is outside the base between two feet (m, on the floor): from the nearest point on the line joining them. */
function outsideBase(at, first, second) {
  const across = [second[0] - first[0], second[2] - first[2]];
  const lengthSquared = across[0] * across[0] + across[1] * across[1];
  const share = lengthSquared > 1e-9 ? Math.max(0, Math.min(1, ((at[0] - first[0]) * across[0] + (at[2] - first[2]) * across[1]) / lengthSquared)) : 0;
  return Math.hypot(at[0] - (first[0] + across[0] * share), at[2] - (first[2] + across[1] * share));
}

/** Advance by any number of seconds at the fixed step: the manual test hook. */
export function advance(world, seconds, think = null, stepSeconds = 1 / 60) {
  let left = seconds;
  while (left > 1e-9) {
    const dt = Math.min(stepSeconds, left);
    if (think) think(world, dt);
    step(world, dt);
    left -= dt;
  }
}

function moveRoot(world, fighter, dt) {
  const opponent = opponentFor(world, fighter);
  if (fighter.mount) {
    // In the saddle: the horse carries him (seatRider); he turns his shoulders to his man or his mark.
    const facing = fighter.faceAt && world.time < fighter.faceAt.until ? fighter.faceAt.at : null;
    riderFacing(fighter, fighter.punch?.at ?? facing ?? (opponent ? aimPoint(opponent, 'body') : null), dt);
    return;
  }
  if (fighter.state !== 'up') {
    fighter.rootVelocity = [0, 0];
    return;
  }
  // On a scaling ladder: it carries his stance, up its rungs at a climb's pace (physics/ladders.js).
  if (fighter.climbing && climbLadder(world, fighter, dt)) return;
  // Facing his man, or the place he is going (a weapon on the floor).
  // A place he means to strike (faceAt, for a moment) first; then where he is going; then his man.
  const facing = fighter.faceAt && world.time < fighter.faceAt.until ? fighter.faceAt.at : null;
  // (The player's `faceFoe`, set by control.js: false, he keeps his own heading while his man is far and he is not locked on.)
  let facePoint = facing ?? fighter.goTo ?? (opponent && fighter.faceFoe !== false ? point(opponent.x, P.pelvis) : null);
  // Among buildings (a battle's terrain: physics/groundplan.js), a man going for his man or a place he cannot walk to straight
  // (a house, a yard wall between) makes for the corner or the gate on the way round it, not into the wall; facing it as he
  // goes, until the way is straight again. Not the man played (his way is his own), nor a blow's aim (`facing`).
  if (!facing && facePoint && !fighter.player && (fighter.move > 0 || fighter.running) && world.arena.terrain && !world.stage) facePoint = wayOnFoot(world, fighter, facePoint, fighter.goTo ? null : opponent) ?? facePoint;
  // (How far round he has yet to turn to face it, rad: a runner slows for a turn he has begun, below.)
  let toTurn = 0;
  if (facePoint) {
    const from = point(fighter.x, P.pelvis);
    const to = facePoint;
    // (A weapon art that turns the whole body away and back through the blow, `turn`: physics/arts.js artTurn.)
    const desiredYaw = Math.atan2(-(to[2] - from[2]), to[0] - from[0]) + artTurn(fighter.punch);
    let turn = desiredYaw - fighter.yaw;
    turn = Math.atan2(Math.sin(turn), Math.cos(turn));
    toTurn = Math.abs(turn);
    // A man who cannot turn his head turns his whole body to follow, slowly.
    let change = turn * Math.min(1, dt * WORLD.footing.turnRate * (fighter.body.gear.headLocked ? WORLD.headLock.turn : 1) * (fighter.wading?.act ?? 1));
    if (fighter.crawling) {
      // On his knees he turns only as fast as his steps carry him round.
      const spec = WORLD.crawl;
      const pace = Math.min(1, Math.hypot(...fighter.rootVelocity) / (spec.speed * WORLD.footSpeed));
      const most = spec.turnSpeed * Math.max(spec.turnOnSpot, pace) * dt;
      change = Math.max(-most, Math.min(most, change));
      fighter.crawlTurn = change / Math.max(dt, 1e-6) / spec.turnSpeed;
    }
    // A blow aimed by the line he runs (a couched lance: `holdHeading`) is not turned once it is going: the point would sweep sideways.
    if (fighter.punch?.spec.holdHeading && fighter.punch.t >= fighter.punch.spec.windup) change = 0;
    // A blow launched (past its wind-up, till it is out) keeps its line: the body is thrown into it, and turns after a man
    // stepping off that line only `strikeTurn` as fast (WORLD.evade), so a man who gets out of the way in time is missed.
    else if (fighter.punch && fighter.punch.spec.kind === 'strike' && fighter.punch.spec.path !== 'aim' && fighter.punch.t >= fighter.punch.spec.windup && fighter.punch.t <= fighter.punch.spec.extendUntil && !artTurn(fighter.punch)) change *= WORLD.evade.strikeTurn;
    // Running, his heading turns no faster than the floor can carry his path round (gait.js turnRateMost: v × rate = what the foot
    // gives sideways): faster than that and he would face one way while the run went on another, dragged round sideways.
    if (fighter.running && !fighter.rush && !fighter.crawling && !fighter.air || fighter.gaitCarry) {
      const most = turnRateMost(fighter, Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1])) * dt;
      change = Math.max(-most, Math.min(most, change));
    }
    // Set for horse, the butt in the ground: he turns it by shifting his feet round it, slowly (physics/setpoint.js).
    if (fighter.brace) change = braceTurn(fighter, change);
    fighter.yaw += change;
  }
  // Footwork has inertia: the stance accelerates and brakes at what the legs
  // can push, rather than starting and stopping dead.
  // (And in the fight's footwork as quick as his leg muscle is: gait.js footworkQuickness. Not walking: a walk's pace is
  // chosen, well inside what any man's legs do.)
  const legRatio = fighter.body.motorForce[P.pelvis] / (fighter.body.massKg * WORLD.gravity);
  const legs = Math.max(0.5, Math.min(1.3, legRatio / WORLD.legStrengthTypical)) * (WORLD.jointFootwork + (1 - WORLD.jointFootwork) * (fighter.body.joints ?? 1)) * (fighter.walking ? 1 : footworkQuickness(fighter));
  const forward = yawRotate([1, 0, 0], fighter.yaw);
  let drive = fighter.move;
  // A lunge: the legs drive the body in behind the point while it travels.
  const punch = fighter.punch;
  // (Not kneeling over a man: the stab is driven down from where he kneels. Nor at a man low before him: lowstrike.js stepped
  // him to where the blow meets him, and bent him to it; a lunge on from there carries it past. Nor a thrust made `planted`, his
  // man already about the point: a lunge would carry the point past him and put the haft on him, ai.js AI.pointRoom.)
  if (punch?.spec.step && !(punch.load > 0) && !onKnees(fighter) && !punch.low && !punch.planted && punch.t >= punch.spec.windup - (punch.spec.stepLead ?? 0) && punch.t <= punch.spec.extendUntil) drive = Math.max(drive, punch.spec.step);
  // A weapon art that steps back first (the spear's: physics/arts.js retreatDrive), through its wind-up.
  // A whip stroke at a man drawing out of the thong's reach: he steps in after him (physics/whip.js).
  drive = retreatDrive(punch) ?? rangeDrive(punch) ?? whipDrive(world, fighter) ?? drive;
  // Running: as fast as his body runs (physics/gait.js): flat out in the player's run mode, a run's pace else, at the share asked.
  let runPace = null;
  if (fighter.running && !fighter.rush && !fighter.crawling) {
    // (On all fours, the four-legged pace: physics/quadruped.js.)
    runPace = Math.max(0, fighter.move) * (quadRunSpeed(fighter, Boolean(fighter.runMode)) ?? runSpeed(fighter, Boolean(fighter.runMode)));
    // A turn still to make slows him to the pace at which his grip carries him round it in `room` m (gait.js cornerPace).
    // (Running to a place nearer than that, the room is the distance to it: he must be round the turn by there, or he circles it, never arriving.)
    const room = fighter.goTo ? Math.max(WORLD.gait.corner.roomLeast, Math.min(WORLD.gait.corner.room, Math.hypot(fighter.goTo[0] - fighter.root[0], fighter.goTo[2] - fighter.root[1]))) : WORLD.gait.corner.room;
    runPace = Math.min(runPace, cornerPace(fighter, toTurn, room));
    // Running to a place (an AI man's goTo; the player's is only a way, a little ahead of him): no faster than he can stop there.
    if (fighter.goTo && !fighter.runMode) runPace = Math.min(runPace, arrivalSpeed(fighter, Math.hypot(fighter.goTo[0] - fighter.root[0], fighter.goTo[2] - fighter.root[1])));
  } else if (fighter.walkSpeed > 0 && !fighter.rush && !fighter.crawling && !fighter.punch && !fighter.defence) {
    // A walk at the pace the player chose (control.js walkPace): gathered and eased off as a walk is (gait.js walkChange), round a turn
    // no faster than the floor carries him.
    runPace = Math.min(fighter.walkSpeed, cornerPace(fighter, toTurn));
  }
  // (The pace his legs are set for, a run's or a walk's: gait.js gaitKind.)
  fighter.gaitWanted = runPace ?? 0;
  // On his knees: slow, and no faster for trying.
  if (fighter.crawling) drive = Math.max(-0.3, Math.min(1, fighter.move)) * WORLD.crawl.speed;
  // In the net: short steps, stumbling.
  if (fighter.netted) drive *= NET.step;
  if (fighter.netted && runPace !== null) runPace *= NET.step;
  // Set for horse (or getting into it or out of it): his feet are set, he takes no step (physics/setpoint.js).
  if (fighter.brace) {
    drive = 0;
    runPace = null;
  }
  // Flinching from a near miss (physics/suppression.js): he does not go forward at its start, then by less as it passes. (The
  // man played goes where he is told: his body only hunches.)
  if (fighter.flinch > 0 && !fighter.player) {
    const held = 1 - NEAR_MISS.halt * flinchShare(fighter);
    if (drive > 0) drive *= held;
    if (runPace !== null) runPace *= held;
  }
  if (fighter.rush) {
    // A charge (the bull rush of a bout, from a step or two away): at what the legs can reach in it.
    fighter.rush.t += dt;
    drive = WORLD.rush.speedFactor;
    // (On all fours, a gallop at the body's own pace: physics/quadruped.js quadRush, as a share of the footwork's speed below.)
    const galloping = quadRush(fighter);
    if (galloping) drive = galloping.speed / (WORLD.footSpeed * legs * fighter.body.gear.foot);
    if (fighter.rush.t >= fighter.rush.duration) fighter.rush = null;
  }
  // A sidestep (+ to the left), slower than stepping in or out.
  const left = yawRotate([0, 0, 1], fighter.yaw);
  let side = fighter.rush ? 0 : (fighter.strafe ?? 0) * WORLD.sidestepShare * (fighter.crawling ? WORLD.crawl.speed : 1) * (fighter.netted ? NET.step : 1);
  // Off the line (a sidestep defence): one quick step to the side, as fast as his legs and gear let him.
  if (fighter.defence?.name === 'sidestep' && !fighter.rush && !fighter.crawling) side = fighter.defence.side * DEFENCES.sidestep.step * (fighter.netted ? NET.step : 1);
  // Step out (startEvade): a burst of the legs, hardest at its start, aside or back (a duck takes half a step back under it).
  if (fighter.defence?.name === 'evade' && !fighter.rush) {
    const evading = fighter.defence;
    // (Full drive through most of it, eased off at the end to stand again.)
    const share = evading.t / evading.seconds;
    const burst = share < 0.6 ? 1 : Math.max(0, (1 - share) / 0.4);
    const rule = WORLD.evade;
    if (evading.kind === 'aside') { side = evading.side * rule.aside.step * burst; drive = -rule.aside.back * burst; }
    else if (evading.kind === 'back') { drive = -rule.back.step * burst; side = evading.side * rule.back.aside * burst; }
    else if (evading.kind === 'duck') drive = -rule.duck.back * burst;
  }
  // Footwork in this outfit: free in trunks, stiff in a suit or in plate.
  const gear = fighter.body.gear;
  const footwork = WORLD.footSpeed * legs * gear.foot;
  const wanted = runPace === null
    ? [(forward[0] * drive + left[0] * side) * WORLD.footSpeed * legs * gear.foot, (forward[2] * drive + left[2] * side) * WORLD.footSpeed * legs * gear.foot]
    : [forward[0] * runPace + left[0] * side * footwork, forward[2] * runPace + left[2] * side * footwork];
  // Spent (nothing left in his bar) in mud (or sludge), he goes no faster than his breathing pays for (fieldworks.js spentPace): the
  // slog of every step must come out of what he draws in as he goes. (Firm ground asks little of a walk: there he is not held.)
  if (fighter.stamina <= 0 && !overdraws(fighter) && (fighter.mired?.sunk > 0 || fighter.wading?.mud || fighter.mired?.byWater) && !fighter.rush) {
    const sunk = fighter.mired?.sunk > 0 ? fighter.mired.sunk : fighter.wading?.drag ? WORLD.spent.wadeSunk : 0;
    const most = spentPace(fighter, sunk, WORLD.staminaRecovery * fighter.body.aerobic * heatRecovery(fighter));
    const asked = Math.hypot(wanted[0], wanted[1]);
    if (asked > most) {
      wanted[0] *= most / asked;
      wanted[1] *= most / asked;
    }
  }
  // Flat out (a charge, a run), the slope's pull adds to his legs' drive down it and takes from it up it (downhillPull).
  // (Its accelerations: the charge's, as below; the run's at a standstill, gait.js runChange.) Up it, that and the climb's
  // own limit (climbShare: the rate his legs lift him) are one limit, the work of lifting him: the lesser holds, not both;
  // and up a grade steeper than a run takes (WORLD.runMode.stairs `slope`: he steps it, as a stair) the climb's alone.
  let downhill = 0;
  let uphill = 1;
  if (world.arena.terrain) {
    fighter.groundSlope = slopeUnder(fighter, fighter.groundSlope);
    if (fighter.rush || runPace !== null) {
      const accel = fighter.rush ? WORLD.footAcceleration * legs * gear.accel * 1.6 : runChange(fighter, 0, 1, 1);
      downhill = downhillPull(fighter, wanted);
      const share = Math.max(WORLD.gait.least, 1 + downhill / accel);
      if (share >= 1) {
        wanted[0] *= share;
        wanted[1] *= share;
      } else uphill = share;
    }
  }
  // On a stair or a steep slope he goes only as fast as his feet can climb (up or down) it.
  if (world.arena.terrain) {
    const slowed = Math.min(climbShare(fighter, wanted), uphill, leashShare(fighter));
    wanted[0] *= slowed;
    wanted[1] *= slowed;
  }
  // Held to a pen (level mode: his spawn's `pen`, a boss who keeps to his hall, a gate's men who hold their line): his steps stop at its edge.
  if (fighter.spawn?.pen) keepToPen(fighter.spawn.pen, fighter, wanted, footwork);
  // On fieldworks: a ditch's slope slows him as it is steep, and a step into a palisade or a wood's edge goes along it.
  const works = worksOf(world.arena);
  if (works) [wanted[0], wanted[1]] = stepOnWorks(works, fighter, wanted, world);
  // His blade caught in a wolf-brush: its branches in his face, he does not get in on its bearer (physics/brush.js).
  if (fighter.caught) [wanted[0], wanted[1]] = brushKeepsOff(world, fighter, wanted);
  // In a press (physics/press.js): the way he wants to go is his drive into the bodies before him, and he cannot step back into one bearing on him.
  setDrive(fighter, wanted, footwork);
  blockStep(fighter, wanted, forward);
  const change = [wanted[0] - fighter.rootVelocity[0], wanted[1] - fighter.rootVelocity[1]];
  const size = Math.hypot(change[0], change[1]);
  const speedNow = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
  // (A run let go carries on at a run's pace until he has braked to his footwork's; a surge or a lunge of the guard's footwork is not a run.)
  fighter.gaitCarry = runPace !== null || (fighter.gaitCarry && speedNow > footwork * 1.05);
  if (fighter.gaitCarry && !fighter.rush && !fighter.crawling && !fighter.air) {
    // Running, or carried on from a run: he gathers speed and brakes as his body can (gait.js runChange), and turns no
    // sharper than his brake allows across his way.
    runTowards(fighter, wanted, speedNow, dt);
    // (The run's own gathering eases off near his top, gait.js runChange: the slope's pull goes on, to the top it lets him reach.)
    if (downhill && speedNow > 0.1 && !fighter.air) {
      fighter.rootVelocity[0] += (fighter.rootVelocity[0] / speedNow) * downhill * dt;
      fighter.rootVelocity[1] += (fighter.rootVelocity[1] / speedNow) * downhill * dt;
      const now = Math.hypot(fighter.rootVelocity[0], fighter.rootVelocity[1]);
      const most = Math.hypot(wanted[0], wanted[1]);
      if (now > most && now > 1e-6) for (const axis of [0, 1]) fighter.rootVelocity[axis] *= most / now;
    }
  } else {
    // (A step out, startEvade, is the legs thrown into it as a charge is, harder still: WORLD.evade `accel`.)
    const galloping = fighter.rush ? quadRush(fighter) : null;
    const limit = galloping ? galloping.accel * dt : WORLD.footAcceleration * legs * gear.accel * (fighter.rush ? 1.6 : fighter.crawling ? WORLD.crawl.accel : fighter.defence?.name === 'evade' ? WORLD.evade.accel : 1) * dt;
    // (Off the ground, the legs push on nothing.)
    const scale = fighter.air ? 0 : size > limit ? limit / size : 1;
    fighter.rootVelocity[0] += change[0] * scale;
    fighter.rootVelocity[1] += change[1] * scale;
  }
  const { halfX, halfZ, drop } = world.arena;
  const margin = WORLD.footing.edgeMargin;
  const walkedFrom = fighter.root[1];
  const stoodAt = [fighter.root[0], fighter.root[1]];
  fighter.root[0] += fighter.rootVelocity[0] * dt;
  fighter.root[1] += fighter.rootVelocity[1] * dt;
  // Toward a drop edge his own steps never take him past the floor's edge (he keeps off it, as at any edge).
  if (drop) fighter.root[1] = Math.min(fighter.root[1], Math.max(halfZ - margin, walkedFrom));
  // His own steps do not take him up or down a face of the works (FIELDWORKS.face: a wall's stone): he goes along it
  // as far as it lets him (each way on the floor in turn), his way into it given up.
  if (works && faceBetween(works, stoodAt, fighter.root)) {
    const alongX = [fighter.root[0], stoodAt[1]];
    const alongZ = [stoodAt[0], fighter.root[1]];
    const kept = !faceBetween(works, stoodAt, alongX) ? alongX : !faceBetween(works, stoodAt, alongZ) ? alongZ : stoodAt;
    fighter.rootVelocity = [(kept[0] - stoodAt[0]) / Math.max(dt, 1e-9), (kept[1] - stoodAt[1]) / Math.max(dt, 1e-9)];
    fighter.root = [...kept];
  }
  const walked = [fighter.root[0], fighter.root[1]];
  // A shove moves the stance too: the root drifts to where the pelvis was pushed.
  const pelvis = point(fighter.x, P.pelvis);
  const rootPelvis = toWorld(fighter, fighter.desired[P.pelvis]);
  const follow = Math.min(1, dt * WORLD.footing.followPushed);
  fighter.root[0] += (pelvis[0] - rootPelvis[0]) * follow;
  fighter.root[1] += (pelvis[2] - rootPelvis[2]) * follow;
  // ... a shove neither up a face (he is pressed against it) nor down one, unless the ground beyond is a fall below him (off
  // a wall-walk's edge in a ladder's gap: he goes over and falls; the last centimetres of the face's foot only hold him).
  const shoved = works ? faceBetween(works, walked, fighter.root) : 0;
  if (shoved) {
    const way = [fighter.root[0] - walked[0], fighter.root[1] - walked[1]];
    const size = Math.hypot(way[0], way[1]) || 1;
    const reach = FIELDWORKS.face.reach / size;
    const beyond = reliefAt(works, fighter.root[0] + way[0] * reach, fighter.root[1] + way[1] * reach);
    if (shoved < 0 && fighter.lift - beyond > FIELDWORKS.face.drop) {
      fall(world, fighter, 'pushed off the edge');
      return;
    }
    fighter.root = walked;
  }
  fighter.root[0] = Math.max(-(halfX - margin), Math.min(halfX - margin, fighter.root[0]));
  // ... but a shove can: out across the strip to the edge and over it.
  fighter.root[1] = Math.max(-(halfZ - margin), Math.min(drop ? drop.at + WORLD.drop.footing : halfZ - margin, fighter.root[1]));
  if (world.arena.terrain) keepClearOfSolids(world.arena.terrain, fighter, operativeOf(world, fighter));
  if (works) keepRootOff(works, fighter, world);
}

/**
 * A man's wanted stance velocity kept to his pen (a box { at: [x, z], size: [w, d] } on the floor), axis by axis: inside, no faster toward an edge than
 * reaches it in PEN_LOOK s (he stops at it, whatever the fight AI or a lunge would have); outside it (shoved, or carried by a blow), at least `pace` x
 * PEN_BACK back in. He still turns to face his man: a boss at his hall's door watches the player go.
 */
const PEN_LOOK = 0.25;
const PEN_BACK = 0.7;
function keepToPen(pen, fighter, wanted, pace) {
  for (const axis of [0, 1]) {
    const low = pen.at[axis] - pen.size[axis] / 2;
    const high = pen.at[axis] + pen.size[axis] / 2;
    const at = fighter.root[axis];
    if (at < low) wanted[axis] = Math.max(wanted[axis], pace * PEN_BACK);
    else if (at > high) wanted[axis] = Math.min(wanted[axis], -pace * PEN_BACK);
    else wanted[axis] = Math.max((low - at) / PEN_LOOK, Math.min((high - at) / PEN_LOOK, wanted[axis]));
  }
}

/** The speed (m/s) from which a runner stops in `distance` m, at his brake (physics/gait.js: `arrive` of it, and never under a walk). */
function arrivalSpeed(fighter, distance) {
  return Math.max(WORLD.footSpeed, Math.sqrt(2 * WORLD.gait.arrive * runChange(fighter, 1, 0, 1) * Math.max(0, distance)));
}

/**
 * The stance's velocity changed towards `wanted` as a runner's can: along his way, gathering speed at his start and
 * braking at his brake (physics/gait.js runChange); across it (a turn), at what his grip and leg give a corner (gait.js cornering).
 */
function runTowards(fighter, wanted, speed, dt) {
  const velocity = fighter.rootVelocity;
  const wantedSpeed = Math.hypot(wanted[0], wanted[1]);
  if (speed < 0.1) {
    const change = [wanted[0] - velocity[0], wanted[1] - velocity[1]];
    const size = Math.hypot(change[0], change[1]);
    const limit = (fighter.walkSpeed > 0 ? walkChange : runChange)(fighter, speed, wantedSpeed, dt);
    const scale = size > limit ? limit / size : 1;
    velocity[0] += change[0] * scale;
    velocity[1] += change[1] * scale;
    return;
  }
  const ux = velocity[0] / speed;
  const uz = velocity[1] / speed;
  const change = [wanted[0] - velocity[0], wanted[1] - velocity[1]];
  const along = change[0] * ux + change[1] * uz;
  const across = [change[0] - along * ux, change[1] - along * uz];
  // Across his way (a turn) the floor gives what the foot and the leg hold (gait.js cornering); along it he gathers speed at his start
  // and brakes at his brake, a gathering the less the more of the grip the turn he is on has used.
  const acrossMost = cornering(fighter).accel * dt;
  const acrossSize = Math.hypot(across[0], across[1]);
  const acrossScale = acrossSize > acrossMost ? acrossMost / acrossSize : 1;
  // (The turn it is on, not this step's correction: a runner's velocity is nudged a little every step, and that is not a corner.)
  const alongMost = (fighter.walkSpeed > 0 ? walkChange : runChange)(fighter, speed, speed + along, dt) * (along > 0 ? cornerShare(fighter, speed * (fighter.turn ?? 0)) : 1);
  const alongDone = Math.max(-alongMost, Math.min(alongMost, along));
  velocity[0] += alongDone * ux + across[0] * acrossScale;
  velocity[1] += alongDone * uz + across[1] * acrossScale;
}

/**
 * On terrain, the share of the speed he wants that his feet can follow: his hips outside the base of his feet by more than
 * WORLD.terrain.leash.from of what throws him (checkBalance's reach) slow him, to a stop at leash.to: the stance must not
 * outrun the steps, as it does up a flight taken fast in heavy gear, or a man who has not the legs for it goes over.
 * A run in the run's pose, which carries the hips over the feet and is not thrown by it, is not held.
 */
function leashShare(fighter) {
  if (fighter.air || fighter.runPose > 0.5 || !fighter.feet || fighter.feet.l.lifted || fighter.feet.r.lifted) return 1;
  const outside = outsideBase(point(fighter.x, P.pelvis), point(fighter.x, P.lFoot), point(fighter.x, P.rFoot));
  const reach = WORLD.balance.reach * (fighter.body.lengths.thigh + fighter.body.lengths.shank) * balanceFooting(fighter);
  const leash = WORLD.terrain.leash;
  const used = outside / reach;
  return used <= leash.from ? 1 : Math.max(0, 1 - (used - leash.from) / (leash.to - leash.from));
}

/**
 * The floor's slope under his stance (rise per metre along x and z), over WORLD.terrain.slopeSpan each side; a face higher than
 * slopeMost there (a ledge, a tread's riser) is no slope. Written into `into` (made if missing).
 */
function slopeUnder(fighter, into = [0, 0]) {
  const terrain = fighter.arena.terrain;
  const spec = WORLD.terrain;
  const y = (fighter.lift ?? 0) + spec.stepUp + spec.slopeHeadroom;
  const [x, z] = fighter.root;
  const span = spec.slopeSpan;
  const grade = (ax, az, bx, bz) => {
    const a = floorAt(terrain, ax, az, y);
    const b = floorAt(terrain, bx, bz, y);
    return Math.abs(a - b) <= spec.slopeMost ? (a - b) / (2 * span) : 0;
  };
  into[0] = grade(x + span, z, x - span, z);
  into[1] = grade(x, z + span, x, z - span);
  return into;
}

/**
 * The slope's pull along the way he wants to go (`wanted`, level m/s): g sin θ of the grade that way (m/s², + down it). Flat
 * out, a man's legs gather speed at A (1 - v / top) (gait.js runChange) and the pull adds to it, so his top goes to
 * top × (1 + pull / A): a run down a 5% grade ~6% faster, up it ~6% slower (downhill sprinting's +5-7% at -5%), a charge
 * down a 20% hill ~15% faster. A man walking at his chosen pace keeps it (his legs brake or push the difference).
 */
function downhillPull(fighter, wanted) {
  const speed = Math.hypot(wanted[0], wanted[1]);
  const slope = fighter.groundSlope;
  if (speed < 1e-6 || !slope) return 0;
  // (Up a grade a run is stepped at, no more of it than that grade's: the climb past it is climbShare's.)
  const grade = Math.max(-WORLD.runMode.stairs.slope, -(slope[0] * wanted[0] + slope[1] * wanted[1]) / speed);
  return (WORLD.gravity * grade) / Math.sqrt(1 + grade * grade);
}

/** How well his legs hold him (checkBalance's footing): strong legs, sound joints and legs, gear made for it, no net. */
export function balanceFooting(fighter) {
  const legRatio = fighter.body.motorForce[P.pelvis] / (fighter.body.massKg * WORLD.gravity);
  const legs = Math.max(0.5, Math.min(1.3, legRatio / WORLD.legStrengthTypical)) * (WORLD.jointFootwork + (1 - WORLD.jointFootwork) * (fighter.body.joints ?? 1)) * (1 - WORLD.balance.legDamageCost * Math.min(1, (fighter.legDamage.l + fighter.legDamage.r) / (2 * legCapacity())));
  return legs * fighter.body.gear.balance * (fighter.netted ? NET.footing : 1) * (fighter.mired?.footing ?? 1);
}

/** The turns (rad) from his way at which the floor's slope is looked at. */
const SLOPE_FAN = [0, 0.6, -0.6];

/**
 * On terrain, the share of the speed he wants that his feet can climb: the floor's slope along his way (over
 * WORLD.terrain.slopeSpan m each side of him, none if it changes by more than slopeMost there: a ledge; a flight of treads is a slope of rise over tread) times his speed
 * is the rate he must rise or sink (m/s), and past WORLD.terrain.climb he is held to it. The stance cannot
 * outrun the steps: a man running a flight at flat-ground speed has his feet left behind.
 */
function climbShare(fighter, wanted) {
  const speed = Math.hypot(wanted[0], wanted[1]);
  if (speed < 1e-6 || fighter.air) return 1;
  const terrain = fighter.arena.terrain;
  const spec = WORLD.terrain;
  const y = (fighter.lift ?? 0) + spec.stepUp + spec.slopeHeadroom;
  const here = floorAt(terrain, fighter.root[0], fighter.root[1], y);
  // (Along his way, and a little to each side of it: a winding stair turns under him.)
  let steepest = 0;
  for (const turn of SLOPE_FAN) {
    const cos = Math.cos(turn);
    const sin = Math.sin(turn);
    const ux = (wanted[0] * cos - wanted[1] * sin) / speed;
    const uz = (wanted[0] * sin + wanted[1] * cos) / speed;
    const ahead = floorAt(terrain, fighter.root[0] + ux * spec.slopeSpan, fighter.root[1] + uz * spec.slopeSpan, y);
    const behind = floorAt(terrain, fighter.root[0] - ux * spec.slopeSpan, fighter.root[1] - uz * spec.slopeSpan, y);
    // (No floor one side, or a face of a ledge's height: not a slope. He walks to the edge, and off it.)
    if (!(Math.abs(ahead - here) <= spec.slopeMost) || !(Math.abs(here - behind) <= spec.slopeMost)) continue;
    steepest = Math.max(steepest, Math.abs(ahead - behind) / (2 * spec.slopeSpan));
  }
  // (The run's step reads the slope: a stair is stepped, a flat is leapt along: updateFeet.)
  fighter.runSlope = steepest;
  const rate = steepest * speed;
  return rate > spec.climb ? spec.climb / rate : 1;
}

/**
 * The height of the highest floor a man's feet are planted on or stepping to (never below the stance's own `lift`,
 * which trails the lower foot): what a wall or a ledge's face is measured from. With one foot on a tread and the
 * other a tread down, the face of the next is a stride above the higher, and he is not stopped by a low wall
 * (the sill of a doorway at the head of a flight) that his lead foot is already above.
 */
function standingOn(fighter) {
  let height = fighter.lift ?? 0;
  if (fighter.air || !fighter.feet) return height;
  for (const side of ['l', 'r']) {
    const foot = fighter.feet[side];
    const floor = foot.step ? foot.step.floorTo : foot.floor;
    if (floor !== undefined && floor > height) height = floor;
  }
  return height;
}

/** Whether this is the man played: marked by the screen (`player`), or in a stage the operative, its first fighter (a world with no screen to mark him). */
const operativeOf = (world, fighter) => Boolean(fighter.player) || (Boolean(world.stage) && fighter === world.fighters[0]);

/**
 * On terrain, the stance's root is kept out of the walls and ledge faces, the speed into them gone:
 * the feet are aimed from the root, and a root inside a wall would set them fighting it.
 */
function keepClearOfSolids(terrain, fighter, played = false) {
  const spec = WORLD.terrain;
  // (The man played stands off the stone by more than the others: WORLD.terrain.playerClearance.)
  const clearance = played ? spec.playerClearance : 0;
  const radius = spec.bodyRadius;
  const lift = fighter.lift ?? 0;
  const at = [fighter.root[0], fighter.root[1]];
  // A face a foot can be put on (stepUp) is not a wall to him; in a jump's flight, only one his feet are nearly over (WORLD.jump.clear).
  const stepUp = fighter.jump?.phase === 'air' ? WORLD.jump.clear : spec.stepUp;
  if (!pushOut(terrain, at, radius, lift + spec.sag, lift + spec.sag + spec.bodyHeight, stepUp, standingOn(fighter) + spec.sag, clearance)) return;
  fighter.root[0] = at[0];
  fighter.root[1] = at[1];
  const into = fighter.rootVelocity[0] * terrain.normal[0] + fighter.rootVelocity[1] * terrain.normal[1];
  if (into < 0) {
    fighter.rootVelocity[0] -= into * terrain.normal[0];
    fighter.rootVelocity[1] -= into * terrain.normal[1];
  }
}

// ---- Detail by the size of the fight ----------------------------------------------

/** Substeps a coarse fighter takes as one: more, the bigger the fight. */
function coarseStride(world) {
  return WORLD.tiers.stride[fightTier(world)] ?? 1;
}

/** Which tier of detail the fight is in, by its size: 1 (a one-on-one's) to 4. */
export function fightTier(world) {
  // In a level, only the men awake count (world.awake, kept by levelmode/stage.js).
  const count = world.awake ?? world.fighters.length;
  const tiers = WORLD.tiers;
  return count <= tiers.full ? 1 : count <= tiers.grid ? 2 : count <= tiers.coarse ? 3 : 4;
}

/**
 * Each fighter's detail this step. In a big fight (tier 3) anyone not in an
 * exchange — not striking, struck at, just hit, holding or held, rising or
 * played — steps at fewer substeps ('coarse', see WORLD.tiers); in a very big one
 * (tier 4) such a one with no enemy near him, standing, is a 'proxy' (a
 * pose, no physics), as is a man standing in the ranks behind the front
 * (in tier 3 too). Everyone else is in 'full'.
 */
// What chooseDetail works with, kept from step to step rather than made anew: each one's detail as the step began, the
// grid of hips it looks for enemies in, and who is struck at.
const detailBefore = [];
const detailGrid = floorGrid();
const targetedIds = new Set();

function chooseDetail(world) {
  const tier = fightTier(world);
  const previous = detailBefore;
  previous.length = 0;
  for (const fighter of world.fighters) previous.push(fighter.detail);
  if (tier < 3) {
    for (const fighter of world.fighters) fighter.detail = 'full';
  } else {
    const grid = fillGrid(detailGrid, world.fighters, WORLD.tiers.engageRange);
    const targeted = targetedIds;
    targeted.clear();
    // Played as one man (ai.js AI.perceive sets each man's `unperceived` at his think): the exchanges he perceives.
    // (Or watched, in a large battle, from what the camera looks at: tableduel.js watchPlace.)
    const played = watchPlace(world) !== null;
    if (played) markSeenExchanges(world);
    // A large battle's shots from afar (TABLE_DUEL shotPose): see farShot.
    const shotPose = played && tableOn(world) && TABLE_DUEL.shotPose;
    for (const fighter of world.fighters) {
      if (!fighter.punch) continue;
      // (A man shot at from afar whom the player does not perceive is struck at by nothing yet: the arrow strikes him where
      // he stands, pose or not, physics/ranged.js flyArrows, and from the hit he is in the physics, `hitMemory`.)
      if (shotPose && fighter.punch.spec.path === 'aim' && world.fighters[fighter.punch.target]?.unperceived === true) continue;
      targeted.add(fighter.punch.target);
    }
    for (let index = 0; index < world.fighters.length; index += 1) {
      const fighter = world.fighters[index];
      if (fighter.dormant) continue;
      if (gone(fighter)) {
        fighter.detail = 'coarse';
        continue;
      }
      // An exchange decided by the table, and a ghost (tableduel.js): poses.
      if (fighter.tableDuel || fighter.ghost) {
        fighter.detail = 'proxy';
        continue;
      }
      let lastHit = -Infinity;
      for (const at of fighter.hitAt) lastHit = Math.max(lastHit, at);
      // In an exchange now: striking, struck at, just hit, holding or held, getting up.
      const exchanging = world.keepFull?.has(fighter.id) || (fighter.punch && !(shotPose && farShot(fighter))) || fighter.rush || fighter.clinch || fighter.pin || fighter.pickup
        || targeted.has(fighter.id) || lastHit > world.time - WORLD.tiers.hitMemory || fighter.state === 'rising';
      // (A rider whose horse is going down or is in the air is in full: he may be thrown.)
      const unsteady = fighter.mount && (fighter.mount.state !== 'up' || fighter.mount.air);
      // An exchange at hand neither man of which the player perceives, or perceives within WORLD.tiers.unseen.far of him, is
      // stepped at the coarser rate (WORLD.tiers.unseen).
      if (exchanging || unsteady) fighter.detail = played && !unsteady && unseenExchange(world, fighter) ? 'unseen' : 'full';
      // A man standing in the ranks behind the front (formation.js) is only a pose, enemy near or not.
      else if (fighter.slot && !fighter.inFront && fighter.state === 'up' && world.formations?.[fighter.formation]) fighter.detail = 'proxy';
      else if (tier === 3 || fighter.state !== 'up') fighter.detail = 'coarse';
      else if (fighter.mount) fighter.detail = foeWithin(world, grid, index, WORLD.tiers.engageRange + WORLD.tiers.riderLead * Math.abs(fighter.mount.speed)) ? 'coarse' : 'proxy';
      else fighter.detail = enemyNear(world, gridNear(grid, index), fighter) ? 'coarse' : 'proxy';
    }
  }
  // A dormant man is a pose that is never worked out: out of the contacts like any proxy, and not drawn.
  if (world.awake !== undefined) for (const fighter of world.fighters) if (fighter.dormant) fighter.detail = 'proxy';
  // A large battle played as one man (the table on): a pose on foot the player does not perceive is worked out on the ghosts'
  // beat (TABLE_DUEL `poseFar`; proxyEveryOf), and a horse he does not watch close to steps with the coarse men whatever is
  // near it (`horseFar`; physics/mounted.js chooseHorseDetail).
  const lean = tier >= 3 && tableOn(world) && watchPlace(world) !== null;
  for (const fighter of world.fighters) fighter.poseFar = (lean && TABLE_DUEL.poseFar && fighter.detail === 'proxy' && fighter.unperceived === true && !fighter.mount) || undefined;
  // (The horses after their riders: a horse goes by its rider's detail, and by the enemy near it.)
  if (world.horses.length) chooseHorseDetail(world, tier, lean && TABLE_DUEL.horseFar ? horseWatched : null);
  // Back into the physics from a pose: moving as the pose was. (A pose touches no one: a man may have walked into it. This
  // step that overlap is put right as a placement, not a speed: pushApart.)
  for (let index = 0; index < world.fighters.length; index += 1) {
    const fighter = world.fighters[index];
    if (previous[index] === 'proxy' && fighter.detail !== 'proxy') {
      const h = (world.lastDt ?? 1 / 60) / WORLD.substeps;
      for (let at = 0; at < fighter.x.length; at += 1) fighter.prev[at] = fighter.x[at] - fighter.v[at] * h;
      fighter.unposedAt = world.steps;
      fighter.poseVelocity = Float32Array.from(fighter.v);
    }
  }
}

/**
 * The step a man comes back into the physics from a pose (chooseDetail) inside another man (pushApart `poseOverlapAt`), from
 * that touch on whatever moves his parts is a placement, not a speed: he goes on as the pose was moving. A pose touches no one,
 * so it is often left inside another man (finishers knelt round the men on the floor); pushApart puts the parts that touch
 * apart as a placement, but his bones then drag the rest of him after them, and a kneeling man's head and neck, put back 2-5 cm
 * in a substep of 2 ms, were left going at 10-45 m/s: two such heads met as a crash, and a pursuit's finishers knocked one
 * another out cold. A man come back clear of everyone moves as he always has. (A push delivered to him that step, a blow's or
 * a crash's, is a speed all the same: deliverImpulse adds it to the pose's.)
 */
function holdPoseVelocity(world, fighter, span) {
  const pose = fighter.poseVelocity;
  if (fighter.unposedAt !== world.steps) {
    fighter.poseVelocity = null;
    return;
  }
  if (fighter.poseOverlapAt !== world.steps) return;
  for (let index = 0; index < fighter.v.length; index += 1) {
    fighter.v[index] = pose[index];
    fighter.prev[index] = fighter.x[index] - pose[index] * span;
  }
}

/**
 * Whether a man's stroke is a shot the player does not watch close to (a large battle played as one man: TABLE_DUEL
 * `shotPose`): on foot, an aimed shot (a bow drawn, a gun levelled), himself not watched (not perceived, or past
 * WORLD.tiers.unseen.far of the man played). A shot is no exchange of contacts: nothing of it meets a body but the missile,
 * which is flown on its own (physics/ranged.js). So the shooter is not kept in the physics for it: he is whatever a man not
 * striking would be where he stands, a pose with no enemy near him (his body eased to the aim his muscles want, the bow
 * drawn and loosed on the pose's own beat, the arrow leaving the hand where the pose has it) and a coarse man with one near.
 * (Measured, the custom battle of 110 men, the general standing: eleven of the sixteen men stepped at 240 Hz were bowmen and
 * gunners shooting from past 15 m.)
 */
function farShot(fighter) {
  return fighter.punch.spec.path === 'aim' && !fighter.mount && !watched(fighter);
}

// The men who must be stepped in full for whom they are in an exchange with (markSeenExchanges): kept from step to step.
const seenExchanges = new Set();

// The player's hips (x, z) as markSeenExchanges last found them: a man WORLD.tiers.unseen.far or more from there is far.
let watchX = 0;
let watchZ = 0;
let watchFar = Infinity;

/**
 * Whether the player watches a man close to: perceives him (ai.js AI.perceive: `unperceived` unset, as the player's own and
 * a man not thought for, counts as perceived) and he is within WORLD.tiers.unseen.far of him (markSeenExchanges).
 */
function watched(fighter) {
  if (fighter.unperceived === true) return false;
  const pelvis = P.pelvis * 3;
  return (fighter.x[pelvis] - watchX) ** 2 + (fighter.x[pelvis + 2] - watchZ) ** 2 < watchFar * watchFar;
}

/**
 * Who must be stepped in full for the man he is in an exchange with: whom a man the player watches close to (watched:
 * perceived and within WORLD.tiers.unseen.far of him) strikes at or has picked out
 * within reach of him, and a man within reach striking at or picking out one perceived; and any man held (a hold pulls him
 * every substep: physics/grappling.js). An exchange at hand is seen or unseen as a whole: the player who sees one man of it
 * sees the blows go both ways, and how the other man takes them. One beyond reach is not: of a shot at a man he sees, or a
 * man coming on him from out of his view, what he sees is the arrow or ball (flown as ever: flyArrows) and the man when
 * he comes into it; the shooter or the man coming on, unseen, is stepped so. (A shot at an unseen man by one perceived
 * strikes him where his body is, however he is stepped.)
 */
function markSeenExchanges(world) {
  seenExchanges.clear();
  const fighters = world.fighters;
  // (Where he stands, or what the camera looks at with nobody in the fight to stand: tableduel.js watchPlace.)
  const place = watchPlace(world);
  // (In a large battle the reach he watches exchanges within shrinks with the circle of men in full: tableduel.js fullCircle.)
  watchFar = place ? (tableOn(world) ? fullCircle(world).watch : WORLD.tiers.unseen.far) : Infinity;
  if (place) {
    watchX = place[0];
    watchZ = place[1];
  }
  for (const fighter of fighters) {
    if (fighter.punch) markExchange(fighters, fighter, fighter.punch.target);
    markExchange(fighters, fighter, fighter.focus);
    if (fighter.clinch) seenExchanges.add(fighter.clinch.target);
    if (fighter.pin) seenExchanges.add(fighter.pin.target);
  }
}

/**
 * One pair in an exchange (markSeenExchanges): within reach of each other, each in full if the other is watched. Within
 * reach as the contacts have it (collideCrowd): hips within WORLD.contactRange, more what a weapon reaches past a body, more
 * WORLD.contactMargin (what two men close in a step, as the contacts' grid allows for).
 */
function markExchange(fighters, fighter, other) {
  if (other === undefined || other === null || !fighters[other]) return;
  const them = fighters[other];
  const reach = WORLD.contactRange + WORLD.contactMargin + beyondBody(fighter) + beyondBody(them);
  const pelvis = P.pelvis * 3;
  if ((fighter.x[pelvis] - them.x[pelvis]) ** 2 + (fighter.x[pelvis + 2] - them.x[pelvis + 2]) ** 2 > reach * reach) return;
  if (watched(fighter)) seenExchanges.add(other);
  if (watched(them)) seenExchanges.add(fighter.id);
}

/**
 * Whether a man in an exchange is in one the player does not perceive, or perceives only far off (WORLD.tiers.unseen): not
 * watched close to himself (watched), nor any man he is in it with (markSeenExchanges), and stepping as an unseen man can:
 * on his feet or getting up, not on a horse, not holding or picking something up, not the player's own.
 */
function unseenExchange(world, fighter) {
  return !watched(fighter) && (fighter.state === 'up' || fighter.state === 'rising') && !fighter.mount && !fighter.clinch
    && !fighter.pin && !fighter.pickup && !world.keepFull?.has(fighter.id) && !seenExchanges.has(fighter.id);
}

/** Whether any of `near` (indices) is an enemy of the fighter's corner still in it. */
function enemyNear(world, near, fighter) {
  for (let k = 0; k < near.length; k += 1) {
    const other = world.fighters[near[k]];
    if (other.corner !== fighter.corner && other.state !== 'out') return true;
  }
  return false;
}

/** Whether a man not of his side and not out is within `range` m of fighter `index` (his hips as the floorGrid holds them). */
function foeWithin(world, grid, index, range) {
  const fighter = world.fighters[index];
  const x = grid.x[index];
  const z = grid.z[index];
  for (let at = 0; at < world.fighters.length; at += 1) {
    const other = world.fighters[at];
    if (other.corner !== fighter.corner && other.state !== 'out' && (grid.x[at] - x) ** 2 + (grid.z[at] - z) ** 2 < range * range) return true;
  }
  return false;
}

/**
 * A rider who is a pose (a proxy), once a step: carried by his horse. His seat goes where the saddle is
 * (seatRider), the rest of him and his weapons with it as one piece; on his beat his pose is worked out
 * there (poseProxy) and he is set back in the saddle. All of him moves at the saddle's speed, so that
 * back in the physics (chooseDetail sets each part's previous place from it) he goes on with the horse.
 */
function carryProxyRider(world, fighter, dt) {
  const pelvis = P.pelvis * 3;
  const before = [fighter.x[pelvis], fighter.x[pelvis + 1], fighter.x[pelvis + 2]];
  seatRider(fighter, dt);
  const shift = [fighter.x[pelvis] - before[0], fighter.x[pelvis + 1] - before[1], fighter.x[pelvis + 2] - before[2]];
  for (let index = 0; index < PARTICLES.length; index += 1) {
    if (SEATED_PARTICLES.has(index)) continue;
    for (let axis = 0; axis < 3; axis += 1) fighter.x[index * 3 + axis] += shift[axis];
  }
  for (const weapon of [fighter.weapon, fighter.offWeapon]) if (weapon?.held && weapon.tip) weapon.tip = vec.add(weapon.tip, shift);
  if (proxyBeat(world, fighter)) {
    poseProxy(fighter, dt * WORLD.tiers.proxyEvery);
    seatRider(fighter, dt);
  }
  const carrier = fighter.carrier;
  for (let index = 0; index < PARTICLES.length; index += 1) {
    for (let axis = 0; axis < 3; axis += 1) {
      fighter.v[index * 3 + axis] = carrier[axis];
      fighter.prev[index * 3 + axis] = fighter.x[index * 3 + axis] - carrier[axis] * dt;
    }
  }
  for (const weapon of [fighter.weapon, fighter.offWeapon]) if (weapon?.held) weapon.tipVelocity = carrier;
}

/** Whether this step is a proxy's beat (each on his own, spread by his id). */
function proxyBeat(world, fighter) {
  return (world.steps + fighter.id) % proxyEveryOf(fighter) === 0;
}

/**
 * How many steps apart a proxy is posed: WORLD.tiers.proxyEvery; a ghost on foot (tableduel.js), and in a large battle any
 * pose on foot the player does not perceive (`poseFar`, chooseDetail), `ghostEvery`.
 */
function proxyEveryOf(fighter) {
  return (fighter.ghost || fighter.poseFar) && !fighter.mount ? WORLD.tiers.ghostEvery : WORLD.tiers.proxyEvery;
}

/**
 * Whether the player watches a horse close to (chooseHorseDetail's `watched`): its rider perceived and within
 * WORLD.tiers.unseen.far of the man played (watched), or, loose, the horse itself within that of him (markSeenExchanges
 * left where he stands).
 */
function horseWatched(world, horse) {
  const rider = horse.rider === null ? null : world.fighters[horse.rider];
  if (rider?.mount === horse) return watched(rider);
  return (horse.at[0] - watchX) ** 2 + (horse.at[1] - watchZ) ** 2 < watchFar * watchFar;
}

/**
 * A proxy's body: each part set where its muscles would take it (the stance
 * and the moves the AI asks for), with no dynamics; the weapon follows.
 */
function poseProxy(fighter, dt) {
  // Eased towards the pose, not snapped to it: he came from wherever the
  // physics left him.
  const follow = Math.min(1, dt * WORLD.tiers.proxyFollow);
  for (let index = 0; index < PARTICLES.length; index += 1) {
    motorTarget(fighter, index);
    const target = fighter.targets[index];
    copy3(target, motorAim);
    for (let axis = 0; axis < 3; axis += 1) {
      const at = index * 3 + axis;
      fighter.prev[at] = fighter.x[at];
      fighter.x[at] += (target[axis] - fighter.x[at]) * follow;
      fighter.v[at] = (fighter.x[at] - fighter.prev[at]) / dt;
    }
  }
  solveConstraints(fighter, dt);
  // On relief his feet are not left under the ground: eased after his pose, he lags it up a slope. Only a lag (the ground
  // within a step over the foot): a foot against a face (a rampart's, a bank's) is not lifted up it.
  const works = worksOf(fighter.arena);
  if (works?.relief) {
    for (const index of [P.lFoot, P.rFoot]) {
      const floor = fighter.radius[index] + reliefAt(works, fighter.x[index * 3], fighter.x[index * 3 + 2]);
      const under = floor - fighter.x[index * 3 + 1];
      if (under > 0 && under < WORLD.terrain.stepUp) fighter.x[index * 3 + 1] = floor;
    }
  }
  if (fighter.weapon?.held) updateWeapon(fighter, dt);
  if (fighter.offWeapon?.held) updateWeapon(fighter, dt, fighter.offWeapon);
}

/**
 * Each running fighter's distance to the nearest enemy not out (nor dormant: his section asleep)
 * (`nearestFoe`, m), as far as WORLD.runCarry.relaxFrom; beyond it, or not
 * running, Infinity (all a running man's arms need to know). A grid, not every pair: a big battle has
 * thousands of pairs.
 */
function measureNearestFoes(world) {
  const fighters = world.fighters;
  const reach = WORLD.runCarry.relaxFrom;
  if (fighters.length <= WORLD.tiers.full) {
    for (const fighter of fighters) {
      let nearest = Infinity;
      for (const other of fighters) {
        if (!hostile(other, fighter) || other.state === 'out' || other.dormant) continue;
        nearest = Math.min(nearest, Math.hypot(other.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], other.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]));
      }
      fighter.nearestFoe = nearest;
    }
    return;
  }
  const grid = fillGrid(foeGrid, fighters, reach);
  for (let index = 0; index < fighters.length; index += 1) {
    const fighter = fighters[index];
    let nearest = Infinity;
    // Only a running or walking man's arms ask (see runCarry, walksFree).
    const rootVelocity = fighter.rootVelocity;
    // (And a walking man's: his walk is the gait's with nobody near, gait.js. A man standing or shuffling asks nothing.)
    if (!fighter.running && (rootVelocity ? Math.hypot(rootVelocity[0], rootVelocity[1]) : 0) <= WORLD.gait.walk.slowest * WORLD.runCarry.walkFrom) {
      fighter.nearestFoe = Infinity;
      continue;
    }
    const near = gridNear(grid, index);
    for (let k = 0; k < near.length; k += 1) {
      const foe = fighters[near[k]];
      if (!hostile(foe, fighter) || foe.state === 'out' || foe.dormant) continue;
      nearest = Math.min(nearest, Math.hypot(foe.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], foe.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]));
    }
    fighter.nearestFoe = nearest;
  }
}
const foeGrid = floorGrid();

/**
 * Points on the floor binned into square cells of `cell` m: `near(index)`
 * gives every other point within `cell` of a point, in index order.
 */
export function spatialGrid(points, cell) {
  const cells = new Map();
  const keyOf = (cx, cz) => cx * 4096 + cz;
  points.forEach(([x, z], index) => {
    const key = keyOf(Math.floor(x / cell), Math.floor(z / cell));
    if (!cells.has(key)) cells.set(key, []);
    cells.get(key).push(index);
  });
  return {
    near(index) {
      const [x, z] = points[index];
      const cx = Math.floor(x / cell);
      const cz = Math.floor(z / cell);
      const found = [];
      for (let dx = -1; dx <= 1; dx += 1) {
        for (let dz = -1; dz <= 1; dz += 1) {
          for (const other of cells.get(keyOf(cx + dx, cz + dz)) ?? []) {
            if (other !== index && (points[other][0] - x) ** 2 + (points[other][1] - z) ** 2 < cell * cell) found.push(other);
          }
        }
      }
      return found.sort((a, b) => a - b);
    },
  };
}

/**
 * spatialGrid over fighters' hips, kept and refilled each step rather than made anew (a big fight's step made three):
 * the same cells, and `gridNear` gives the same indices in the same order, into a list it reuses (read it before asking again).
 */
export function floorGrid() {
  return { cell: 1, count: 0, x: new Float64Array(0), z: new Float64Array(0), cells: new Map(), found: [] };
}

/** Fill a floorGrid with the fighters' hips (x, z), in cells of `cell` m. */
export function fillGrid(grid, fighters, cell) {
  const count = fighters.length;
  if (grid.x.length < count) {
    grid.x = new Float64Array(count * 2);
    grid.z = new Float64Array(count * 2);
  }
  grid.cell = cell;
  grid.count = count;
  for (const list of grid.cells.values()) list.length = 0;
  for (let index = 0; index < count; index += 1) {
    const x = fighters[index].x[P.pelvis * 3];
    const z = fighters[index].x[P.pelvis * 3 + 2];
    grid.x[index] = x;
    grid.z[index] = z;
    const key = Math.floor(x / cell) * 4096 + Math.floor(z / cell);
    let list = grid.cells.get(key);
    if (!list) grid.cells.set(key, (list = []));
    list.push(index);
  }
  return grid;
}

const byIndex = (a, b) => a - b;

/**
 * Every fighter (index) in the cells that a square `radius` m each way round (x, z) touches: all those within `radius` of
 * it and some beyond (the caller measures). In index order, unless `sorted` is false (for a count, which needs none).
 * Into the grid's own list unless given one.
 */
export function gridAround(grid, x, z, radius, sorted = true, found = grid.found) {
  const cell = grid.cell;
  found.length = 0;
  const fromX = Math.floor((x - radius) / cell);
  const toX = Math.floor((x + radius) / cell);
  const fromZ = Math.floor((z - radius) / cell);
  const toZ = Math.floor((z + radius) / cell);
  for (let cx = fromX; cx <= toX; cx += 1) {
    for (let cz = fromZ; cz <= toZ; cz += 1) {
      const list = grid.cells.get(cx * 4096 + cz);
      if (!list) continue;
      for (let k = 0; k < list.length; k += 1) found.push(list[k]);
    }
  }
  return sorted ? found.sort(byIndex) : found;
}

/** Every other fighter within the grid's cell of fighter `index`, in index order (the grid's own list: copy it to keep it). */
export function gridNear(grid, index, found = grid.found) {
  const cell = grid.cell;
  const x = grid.x[index];
  const z = grid.z[index];
  const cx = Math.floor(x / cell);
  const cz = Math.floor(z / cell);
  found.length = 0;
  for (let dx = -1; dx <= 1; dx += 1) {
    for (let dz = -1; dz <= 1; dz += 1) {
      const list = grid.cells.get((cx + dx) * 4096 + (cz + dz));
      if (!list) continue;
      for (let k = 0; k < list.length; k += 1) {
        const other = list[k];
        if (other !== index && (grid.x[other] - x) ** 2 + (grid.z[other] - z) ** 2 < cell * cell) found.push(other);
      }
    }
  }
  return found.sort(byIndex);
}

/**
 * Blood lost over `dt`: wounds bleed, easing as they clot, and a great vessel opened by a limb lost (maiming.js) bleeds
 * as it closes. Lose enough and you go down (bledOut: in a battle, finished there, battletally.js); lose more and you
 * die of it (died), down or not: a body left lying unsimulated (gone) still bleeds.
 */
function bleedOn(world, fighter, dt) {
  // A machine (gear.machine: a robot) has no blood: what would open a wound in a man opens nothing that
  // bleeds, and it is never weakened or dropped by blood loss; only broken (its injuries, below) or knocked out.
  if (fighter.body.gear.machine) fighter.bleed = 0;
  if (fighter.bleed > 0 || fighter.vessels) {
    fighter.bloodLost = (fighter.bloodLost ?? 0) + Math.max(0, fighter.bleed ?? 0) * dt + stepVessels(fighter, dt);
    if (fighter.bleed > 0) fighter.bleed *= Math.exp(-dt / BLADES.clotSeconds);
    if (fighter.state !== 'out' && fighter.bloodLost >= collapseAt()) {
      const event = { time: world.time, kind: 'bled', attacker: fighter.lastWoundedBy ?? fighter.id, effects: [] };
      knockOut(world, fighter, event, 'collapsed from blood loss', 'bledOut');
    }
    if (fighter.diedAt === undefined && fighter.bloodLost >= deathAt()) {
      fighter.diedAt = world.time;
      world.events.push({ time: world.time, kind: 'died', fighter: fighter.id, attacker: fighter.lastWoundedBy ?? fighter.id, effects: ['dies of blood loss'] });
    }
  }
}

function updateTimers(world, fighter, dt) {
  if (fighter.landBruise) healLandBruise(fighter, dt);
  if (fighter.weapon?.held) fighter.weapon.strain = Math.max(0, fighter.weapon.strain - BLADES.gripLeak * dt);
  if (fighter.offWeapon?.held) fighter.offWeapon.strain = Math.max(0, fighter.offWeapon.strain - BLADES.gripLeak * dt);
  if (fighter.shield?.strain) fighter.shield.strain = Math.max(0, fighter.shield.strain - WORLD.shield.strainLeak * dt);
  // On his knees with the pain (physics/whip.js): until he is up again.
  if (fighter.pain) {
    fighter.pain.t += dt;
    if (fighter.state !== 'up' || painShare(fighter) <= 0 && fighter.pain.t > 0.3) fighter.pain = null;
  }
  reload(world, fighter, dt);
  // A grenade on its way out of his hand (physics/throwable.js).
  if (fighter.throwing) stepThrow(world, fighter, dt);
  // A belt pistol drawn (physics/beltpistol.js).
  if (fighter.pistolling) stepPistol(world, fighter, dt);
  bleedOn(world, fighter, dt);
  drainInjury(fighter, dt);
  if (fighter.trauma && fighter.state !== 'out') sufferInjuries(world, fighter);
  overTheEdge(world, fighter);
  fighter.cooldown = Math.max(0, fighter.cooldown - dt);
  fighter.guardHigh = Math.max(0, fighter.guardHigh - dt);
  fighter.slip = Math.max(0, fighter.slip - dt);
  fighter.committed = Math.max(0, (fighter.committed ?? 0) - dt);
  fighter.stun = Math.max(0, fighter.stun - dt);
  fighter.stagger = Math.max(0, (fighter.stagger ?? 0) - dt);
  if (fighter.flinch > 0) fighter.flinch = Math.max(0, fighter.flinch - dt);
  // Broken open by a big deflect (physics/deflect.js breakOpen): no guard held, no stroke begun, while it lasts.
  if (fighter.brokenOpen > 0) {
    fighter.brokenOpen = Math.max(0, fighter.brokenOpen - dt);
    fighter.guardHeld = false;
    if (fighter.punch && !fighter.player) fighter.punch = null;
  }
  fighter.dazed = Math.max(0, (fighter.dazed ?? 0) - dt);
  if (fighter.clinch) {
    fighter.clinch.t += dt;
    const target = world.fighters[fighter.clinch.target];
    if (fighter.clinch.t >= fighter.clinch.duration || fighter.state !== 'up' || target.state !== 'up') fighter.clinch = null;
  }
  if (fighter.pin) {
    const target = world.fighters[fighter.pin.target];
    if (fighter.state !== 'up' || target.state === 'out' || target.state === 'up') fighter.pin = null;
  }
  countPin(world, fighter, dt);
  updatePickup(world, fighter, dt);
  const winded = 1 - WORLD.hurt.staminaPerTrunkDamage * (fighter.damage.trunk ?? 0);
  // (Anyone in the overdraft or fainted from it: the man played, or a man who drove himself past his breath, ai.js.)
  if (fighter.player || fighter.stamina < 0 || fighter.faintDue || fighter.fainted) overdraftStep(world, fighter, dt);
  // His heat: what he has drawn warms him, his armour costs breath to move in (physics/heat.js).
  stepHeat(world, fighter, dt);
  // Frozen to death: lying or crawling in the snow, the cold's harm at its fatal mark (physics/afflictions.js).
  // (No one's blow: nobody scores it, he least of all.)
  if (fighter.state !== 'out' && frozenToDeath(fighter)) knockOut(world, fighter, { time: world.time, kind: 'cold', attacker: -1, effects: [] }, 'froze to death', 'killed');
  // Filth smelt and stood in (physics/afflictions.js: its ceiling on his stamina, a heave now and then).
  stepNausea(world, fighter, dt);
  // A machine (gear.machine: a robot) does not tire: what an attack or a run costs a man costs it nothing.
  if (fighter.body.gear.machine) fighter.stamina = 1;
  else {
    // His guard held up: a steady draw (WORLD.guardHeld), never past empty.
    if (fighter.guardHeld) fighter.stamina = Math.max(Math.min(0, fighter.stamina), fighter.stamina - WORLD.guardHeld.staminaPerSecond * dt / fighter.body.aerobic);
    // He breathes through a blow of his own too, only less (WORLD.strikeRecovery).
    // Hot, or breathing behind a breastplate or a visor, he gets it back slower (WORLD.heat strainFrom, breath).
    // (Sick, not past the ceiling his nausea puts on the bar: physics/afflictions.js.)
    // (Ribs broken: every breath hurts and the chest is splinted, his breath comes back the slower: WORLD.injury.ribBreath.)
    const ribs = fighter.injuries.some((injury) => injury.kind === 'rib') ? WORLD.injury.ribBreath : 1;
    fighter.stamina = recoverUnder(fighter, WORLD.staminaRecovery * fighter.body.aerobic * winded * ribs * heatRecovery(fighter) * (fighter.punch ? WORLD.strikeRecovery : 1) * (fighter.runMode ? WORLD.runMode.recovery : 1) * (fighter.guardHeld ? WORLD.guardHeld.recovery : 1) * recoveryShare(fighter.stamina) * dt);
    // The wind a blow knocked out of him comes back on its own in a few seconds (WORLD.wind.returnSeconds).
    if (fighter.windDebt > 0) {
      const back = fighter.windDebt * (1 - Math.exp(-dt / WORLD.wind.returnSeconds));
      fighter.windDebt -= back;
      fighter.stamina = Math.min(1, fighter.stamina + back);
    }
  }
  heatMark(fighter);
  fighter.hurt = Math.max(0, (fighter.hurt ?? 0) - dt);
  // When his guard went up, and whether fresh (the deflect's window: physics/deflect.js).
  noteGuard(world, fighter);
  // Put down or out by anything while in a roll (a blow, a joint, a faint), the roll is over.
  if (fighter.diveRoll && fighter.state !== 'rising') fighter.diveRoll = null;
  if (fighter.state === 'out') {
    fighter.motorScale = 0;
  } else if (fighter.state === 'down') {
    fighter.motorScale = 0;
    fighter.downTimer -= dt;
    // Up only once he has come to rest: a man still tumbling does not try.
    if (fighter.downTimer <= 0 && restedToRise(fighter, dt)) {
      // A leg broken or cut off will not stand him up. A man still conscious and not broken (ai.js panic) fights on from
      // the ground with what is in his hands; a broken one drags himself off on his knees.
      if (legBroken(fighter) && !fighter.broken.has('neck') && !fighter.crawling) {
        if (fighter.panicked) startCrawl(world, fighter, 'drags himself away on his knees');
        else fightFromGround(world, fighter);
      }
      if (fighter.knockdowns >= WORLD.knockdownsToStop && !fighter.crawling) {
        fighter.state = 'out';
        world.events.push({ time: world.time, kind: 'stopped', fighter: fighter.id });
      } else {
        fighter.state = 'rising';
        if (fighter.fainted) wakeFromFaint(fighter);
        // Crawling, his hands are on the floor: nothing drawn.
        if (fighter.pendingArm && !fighter.crawling) {
          armFighter(fighter, fighter.pendingArm, { random: world.random });
          fitToHands(world, fighter);
          if (fighter.weapon) world.events.push({ time: world.time, kind: 'drew', fighter: fighter.id, weapon: fighter.weapon.kind, effects: [`draws the ${fighter.weapon.spec.label.toLowerCase()}`] });
          fighter.pendingArm = null;
        }
        // Get up the way he lies, in stages (physics/rising.js).
        beginRise(fighter);
        // Hurt by the fall, coming back from the first try on: a man who
        // sank back and tries again is no more hurt than he was.
        if (!fighter.triedRise) {
          fighter.hurt = WORLD.hurt.hurtSeconds + WORLD.hurt.hurtPerKnockdown * fighter.knockdowns;
          fighter.hurtFor = fighter.hurt;
        }
        fighter.triedRise = false;
        plantFeet(fighter);
      }
    }
  } else if (fighter.state === 'rising' && fighter.diveRoll) {
    // In a forward roll (physics/diveroll.js): it runs on until his feet are under him (then rising.js's stand) or it is lost (down).
    updateDiveRoll(world, fighter, dt);
  } else if (fighter.state === 'rising') {
    const stage = fighter.rise?.stage;
    let result = fighter.rise ? updateRise(fighter, dt) : 'stood';
    if (fighter.rise?.stage === 'stand' && stage !== 'stand') {
      // Standing up from his knees, his feet are where the kneel put them.
      plantFeet(fighter);
      // Held, he stands only if his legs drive up harder than the weight
      // the men on him bear down with; then no hold from the floor keeps him.
      const holders = pinnedBy(world, fighter);
      // (Their weight as well or as badly put on him as their grappling passes his: grappling.js grappleEdge.)
      const bearing = holders.reduce((sum, holder) => sum + grappleEdge(holder, fighter) * WORLD.pin.weightShare * holder.body.massKg * WORLD.gravity, 0);
      if (holders.length && fighter.body.motorForce[P.pelvis] * fighter.motorScale < bearing) result = 'beaten';
      else for (const holder of holders) holder.pin = null;
    }
    // Held down, if the hold kept his trunk low he did not get up; nor did
    // he if his limbs could not lift him. He sinks back and tries again in a moment.
    const held = (result === 'beaten' || result === 'stood') && pinnedBy(world, fighter).length > 0;
    if (result === 'beaten' || (result === 'stood' && held && neckLow(fighter))) {
      const pushed = fighter.rise?.pushed;
      fighter.state = 'down';
      fighter.motorScale = 0;
      fighter.restFor = 0;
      fighter.rise = null;
      fighter.triedRise = true;
      // Held, he struggles again at once; beaten by his own weight, he lies and gets his breath first, longer each time.
      fighter.downTimer = WORLD.pin.retry;
      if (!held) failedRise(world, fighter, pushed);
    } else if (result === 'stood') {
      // On his feet: any hold on him is broken, and he starts square, unsteady for a moment.
      fighter.wobble = fighter.crawling ? null : standWobble(fighter);
      fighter.state = 'up';
      fighter.rise = null;
      fighter.knock = [0, 0, 0];
      if (!fighter.crawling) Object.assign(fighter, { riseTries: 0, floored: false, crawlWeak: false });
      for (const holder of world.fighters) if (holder.pin?.target === fighter.id) holder.pin = null;
    }
  } else if (fighter.state === 'up') {
    // Crawling because he could not stand: when his strength is back enough, he tries again from his knees.
    if (fighter.crawlWeak && fighter.crawling && world.time >= fighter.crawlRetryAt) retryFromKnees(world, fighter);
    // Hurt after a knockdown: the legs and arms come back over seconds.
    const recovering = fighter.hurt > 0 ? 1 - (1 - WORLD.hurt.hurtStrength) * (fighter.hurt / fighter.hurtFor) : 1;
    // Blood loss: weaker the more is gone.
    const shock = 1 - (1 - BLADES.shockStrength) * Math.min(1, (fighter.bloodLost ?? 0) / collapseAt()) ** 2;
    // A battered trunk saps him as blood loss does.
    const battered = 1 - (1 - WORLD.injury.shockStrength) * Math.min(1, (fighter.trauma?.trunk ?? 0) / WORLD.injury.trunkFatal) ** 2;
    fighter.motorScale = (fighter.stun > 0 ? 0.55 : 1) * recovering * shock * battered * staggerShare(fighter, WORLD.stagger.strength) * (1 - WORLD.daze.strength * dazedShare(fighter));
  }
}

/**
 * He could not get up (not held: his own weight beat him). He lies and gets his breath back first, the longer the more
 * tries he has made and the less his wind (WORLD.rise.rest). After `crawlAfter` tries he gives it up for now: if he got
 * as far as his hands and knees (`pushed`), he crawls (out of the fight on his knees, trying to stand again now and then);
 * if not, he lies (`floored`: out of the fight until he rises), trying again after the longest rest.
 */
function failedRise(world, fighter, pushed) {
  const spec = WORLD.rise.rest;
  fighter.riseTries = (fighter.riseTries ?? 0) + 1;
  const tries = fighter.riseTries;
  fighter.downTimer = Math.min(spec.most, spec.seconds * (1 + spec.perTry * (tries - 1)) / Math.max(0.3, fighter.body.aerobic));
  if (tries < spec.crawlAfter) return;
  if (pushed && !fighter.broken.has('neck')) {
    fighter.crawlWeak = true;
    fighter.crawlRetryAt = world.time + spec.most;
    startCrawl(world, fighter, 'cannot get up: crawls');
  } else if (!fighter.floored) {
    fighter.floored = true;
    world.events.push({ time: world.time, kind: 'floored', fighter: fighter.id, effects: ['cannot get up'] });
  }
}

/**
 * Crawling because he could not stand: if his legs (as strong as he is now) could stand him, with his hands on his knee if
 * need be, he tries, from his knees: a foot brought through, then up. If not, he crawls on and tries again later.
 * Returns whether he tries (the player asking to stand from such a crawl: control.js playerCrawl).
 */
export function retryFromKnees(world, fighter) {
  fighter.crawlRetryAt = world.time + WORLD.rise.rest.most;
  if (legBroken(fighter) || fighter.netted || fighter.mount || fighter.state !== 'up' || !fighter.crawling) return false;
  const recovering = fighter.hurt > 0 && fighter.hurtFor ? 1 - (1 - WORLD.hurt.hurtStrength) * (fighter.hurt / fighter.hurtFor) : 1;
  if (riseMargins(fighter, recovering).stand < WORLD.rise.retryMargin) return false;
  fighter.crawling = false;
  fighter.crawlWeak = false;
  fighter.crawlChosen = false;
  fighter.state = 'rising';
  fighter.move = 0;
  fighter.strafe = 0;
  beginRise(fighter, { fromKnees: true });
  fighter.triedRise = true;
  return true;
}

/** Share of a muscle's force available `elapsed` seconds after its part was hit. */
function reflexShare(fighter, elapsed) {
  const reflex = WORLD.reflex;
  const braced = fighter.guardHigh > 0 || fighter.slip > 0;
  const latency = reflex.latency - reflex.trainedSaving * fighter.body.inputs.training - (braced ? reflex.bracedSaving : 0);
  if (elapsed < latency) return reflex.floor;
  if (elapsed < latency + reflex.ramp) return reflex.floor + (1 - reflex.floor) * ((elapsed - latency) / reflex.ramp);
  return 1;
}

// A part's muscle target and the velocity it is driven at, as motorTarget writes them for the one particle being driven
// (read before the next is asked for: the hot path allocates nothing).
const motorAim = [0, 0, 0];
const motorVelocity = [0, 0, 0];

/** Getting up, the parts go where its stage puts them (physics/rising.js); otherwise where he stands. Into motorAim and motorVelocity. */
function motorTarget(fighter, index) {
  // In a forward roll, the parts go where its model puts them (physics/diveroll.js).
  if (fighter.state === 'rising' && fighter.diveRoll) {
    const { target, velocity } = diveRollTarget(fighter, index);
    copy3(motorAim, target);
    copy3(motorVelocity, velocity);
    return;
  }
  if (fighter.state === 'rising' && fighter.rise) {
    const { target, velocity } = riseTarget(fighter, index);
    copy3(motorAim, target);
    copy3(motorVelocity, velocity);
    return;
  }
  standingTargetInto(fighter, index, motorAim, motorVelocity);
}

function copy3(into, from) {
  into[0] = from[0];
  into[1] = from[1];
  into[2] = from[2];
}

function set3(into, x, y, z) {
  into[0] = x;
  into[1] = y;
  into[2] = z;
}

/** toWorld, written into `into` (the same sums, in the same order). */
function toWorldInto(fighter, local, into) {
  const cos = yawCos(fighter.yaw);
  const sin = yawSin(fighter.yaw);
  set3(into, fighter.root[0] + (local[0] * cos + local[2] * sin), local[1] + (fighter.lift ?? 0), fighter.root[1] + (-local[0] * sin + local[2] * cos));
}

/** A standing part's muscle target: { target, velocity }. */
export function standingTarget(fighter, index) {
  const target = [0, 0, 0];
  const velocity = [0, 0, 0];
  standingTargetInto(fighter, index, target, velocity);
  return { target, velocity };
}

function standingTargetInto(fighter, index, target, velocity) {
  const info = PARTICLE_INFO[index];
  const desired = fighter.desired[index];
  // Kneeling to hold a man down, the legs go where the kneel puts them.
  if ((fighter.pin || fighter.crawling || onKnees(fighter)) && info.leg) {
    toWorldInto(fighter, desired, target);
    set3(velocity, 0, 0, 0);
    return;
  }
  // (In a jump's flight the feet go with the hips, under them.)
  if (info.foot) {
    copy3(target, footTarget(fighter, fighter.feet[info.side]));
    if (fighter.jump?.phase === 'air') pointInto(velocity, fighter.v, P.pelvis);
    else copy3(velocity, swingVelocity(fighter, fighter.feet[info.side]));
    return;
  }
  if (info.knee) {
    const side = info.side;
    if (fighter.feet[side].lifted) {
      toWorldInto(fighter, desired, target);
      pointInto(velocity, fighter.v, info.hip);
      return;
    }
    const hip = point(fighter.x, info.hip);
    const foot = footTarget(fighter, fighter.feet[side]);
    const out = fighter.runPose > 0 ? POSE.kneeOut + (WORLD.runMode.kneeOut - POSE.kneeOut) * fighter.runPose : POSE.kneeOut;
    const pole = yawRotate([1, 0, side === 'l' ? out : -out], fighter.yaw);
    const L = fighter.body.lengths;
    const knee = twoBoneIK(hip, foot, L.thigh, L.shank, pole);
    // Where the hips have turned the knee further than they can, it comes round.
    const axes = trunkAxes(point(fighter.x, P.pelvis), point(fighter.x, P.neck), point(fighter.x, P.lHip), point(fighter.x, P.rHip));
    copy3(target, swivelIntoRange(axes, 'leg', side, hip, knee, foot, { margin: WORLD.limbTwist.softBand }));
    pointInto(velocity, fighter.v, info.hip);
    return;
  }
  if (info.anchor === null) {
    toWorldInto(fighter, desired, target);
    set3(velocity, fighter.rootVelocity[0], 0, fighter.rootVelocity[1]);
    return;
  }
  // Most parts: where the pose puts it from its anchor, turned to the way he faces, from where the anchor is.
  const anchor = info.anchor;
  const from = fighter.desired[anchor];
  const cos = yawCos(fighter.yaw);
  const sin = yawSin(fighter.yaw);
  const x = fighter.x;
  const at = anchor * 3;
  const dx = desired[0] - from[0];
  const dz = desired[2] - from[2];
  set3(target, x[at] + (dx * cos + dz * sin), x[at + 1] + (desired[1] - from[1]), x[at + 2] + (-dx * sin + dz * cos));
  pointInto(velocity, fighter.v, anchor);
}

// Scratch for the integrator's muscle drive (one particle at a time), and
// every particle's acceleration this substep.
const want = [0, 0, 0];
const accelerations = new Float64Array(PARTICLES.length * 3);

function integrate(fighter, h, time) {
  // (Past WORLD.heat.weakFrom the heat weakens him too: heatStrength.)
  const fatigue = fatigueScale(fighter.stamina) * heatStrength(fighter);
  const alive = fighter.state === 'up' || fighter.state === 'rising';
  // (In a forward roll his muscles carry him as they do on his feet, against gravity through the model's own fall and flight:
  // physics/diveroll.js. Getting up off the floor, only what touches it lifts him.)
  const rising = fighter.state === 'rising' && !fighter.diveRoll;
  const damping = Math.exp(-h * (fighter.air ? WORLD.terrain.airDamping : alive ? WORLD.damping.up : WORLD.damping.down));
  // A hand's health is the same for both its particles: once per side.
  const leftHand = fatigue * handHealth(fighter, 'l');
  const rightHand = fatigue * handHealth(fighter, 'r');
  // The muscles hold each part up against gravity, except in the air (terrain): a man off a ledge falls.
  const holding = fighter.air ? 0 : WORLD.gravity;
  const ballistic = fighter.jump?.phase === 'air';
  // In the saddle through a turn: what his lean into it carries of its push across (physics/mounted.js turnCarried).
  const carried = fighter.mount ? turnCarried(fighter) : null;
  for (let index = 0; index < PARTICLES.length; index += 1) {
    const info = PARTICLE_INFO[index];
    const base = index * 3;
    motorTarget(fighter, index);
    const target = fighter.targets[index];
    copy3(target, motorAim);
    const velocity = motorVelocity;
    // In the air the muscles keep the pose but do not brake the fall.
    if (fighter.air) velocity[1] = fighter.v[base + 1];
    let ax = 0;
    let ay = -WORLD.gravity;
    let az = 0;
    const scale = fighter.motorScale * (info.arm ? (info.side === 'l' ? leftHand : rightHand) : 1) * reflexShare(fighter, time - fighter.hitAt[index]);
    if (scale > 0.01) {
      const { omega, zeta } = WORLD.motor[info.motorGroup];
      for (let axis = 0; axis < 3; axis += 1) {
        // Spring towards the target, damper towards its velocity, and hold
        // the part up against gravity — all within the muscle's force.
        want[axis] = omega * omega * (target[axis] - fighter.x[base + axis]) + 2 * zeta * omega * (velocity[axis] - fighter.v[base + axis]) + (axis === 1 ? holding : 0);
      }
      if (carried) for (let axis = 0; axis < 3; axis += 1) want[axis] += carried[axis];
      // In a jump's flight the hips go as they were thrown: the stance follows them (jumpStance), the muscles only keep the pose.
      if (ballistic && info.anchor === null) want[1] = 0;
      const size = vec.length(want);
      let cap = motorForceNow(fighter, index, info) * scale * fighter.invMass[index];
      const top = fighter.body.topSpeed[index];
      if (top < Infinity && size > 0) {
        // Hill: the faster the limb already moves the way it is being driven,
        // the less force its muscle has left to give.
        const along = ((fighter.v[base] - velocity[0]) * want[0] + (fighter.v[base + 1] - velocity[1]) * want[1] + (fighter.v[base + 2] - velocity[2]) * want[2]) / size;
        if (along > 0) cap *= Math.max(0.02, (1 - along / top) / (1 + along / (BODY.hillCurvature * top)));
      }
      const limit = size > cap ? cap / size : 1;
      ax += want[0] * limit;
      ay += want[1] * limit;
      az += want[2] * limit;
    }
    accelerations[base] = ax;
    accelerations[base + 1] = ay;
    accelerations[base + 2] = az;
    // Each part moves as soon as it is driven (the next one's target reads
    // it); getting up, all wait for what the floor allows them together.
    if (!rising) moveParticle(fighter, index, h, damping);
  }
  if (!rising) return;
  // Getting up, only the floor lifts him.
  supportLimit(fighter, accelerations);
  for (let index = 0; index < PARTICLES.length; index += 1) moveParticle(fighter, index, h, damping);
}

function moveParticle(fighter, index, h, damping) {
  const base = index * 3;
  // Carried on a horse, the body's own losses are of its motion on the horse, not over the ground.
  const carrier = fighter.carrier;
  if (carrier) {
    for (let axis = 0; axis < 3; axis += 1) {
      fighter.v[base + axis] = (fighter.v[base + axis] - carrier[axis] + accelerations[base + axis] * h) * damping + carrier[axis];
      fighter.prev[base + axis] = fighter.x[base + axis];
      fighter.x[base + axis] += fighter.v[base + axis] * h;
    }
    return;
  }
  for (let axis = 0; axis < 3; axis += 1) {
    fighter.v[base + axis] = (fighter.v[base + axis] + accelerations[base + axis] * h) * damping;
    fighter.prev[base + axis] = fighter.x[base + axis];
    fighter.x[base + axis] += fighter.v[base + axis] * h;
  }
}

/**
 * The force a particle's muscles can apply now: a striking or lifted limb
 * uses the force that drives strikes; damaged legs lose some of theirs.
 */
function motorForceNow(fighter, index, info) {
  if (fighter.limp.has(index)) return 0;
  const body = fighter.body;
  let force = body.motorForce[index];
  const punch = fighter.punch;
  const side = info.side;
  const legPart = info.leg;
  if (punch && (punch.limb === index || (legPart && punch.spec.limb.startsWith(side) && (punch.spec.limb.includes('Foot') || punch.spec.limb.includes('Knee'))))) force = Math.max(force, body.strikeForce[index]);
  else if (legPart && fighter.feet[side].lifted) force = body.strikeForce[index];
  if (legPart || info.name === 'pelvis') {
    const damage = info.name === 'pelvis' ? (fighter.legDamage.l + fighter.legDamage.r) / 2 : fighter.legDamage[side];
    force *= 1 - 0.6 * Math.min(1, damage / legCapacity());
  }
  return force;
}

const ARM_PARTS = { l: ['lUpperArm', 'lForearm'], r: ['rUpperArm', 'rForearm'] };

function handHealth(fighter, side) {
  const beaten = Math.max(fighter.damage[ARM_PARTS[side][0]] ?? 0, fighter.damage[ARM_PARTS[side][1]] ?? 0);
  const broken = fighter.injuries.some((injury) => injury.kind === 'hand' && injury.side === side) ? 0.6 : 1;
  return broken * (1 - WORLD.hurt.armForcePerDamage * beaten);
}

/**
 * How much of each limb's own strength he has now (0..1), as integrate drives it: nothing through a limb hanging limp
 * (a broken elbow, knee or hip); an arm as sound as its hand and as fresh as his stamina (fatigueScale), a leg less
 * the damage it has taken, and tired by `WORLD.rise.legFatigue` of what tires the arms (the legs hold out better).
 */
export function limbShares(fighter) {
  // (Asked several times a step by the run and the rise: worked out once a step, and again if his stamina, legs or limp limbs change.)
  const cache = fighter.limbCache;
  if (cache && cache.stamp === stepStamp && cache.stamina === fighter.stamina && cache.left === fighter.legDamage.l && cache.right === fighter.legDamage.r && cache.limp === fighter.limp.size) return cache.shares;
  const fatigue = fatigueScale(fighter.stamina) * heatStrength(fighter);
  const legFatigue = 1 - WORLD.rise.legFatigue * (1 - fatigue);
  const capacity = legCapacity();
  const shares = {
    arm: { l: fighter.limp.has(P.lHand) ? 0 : fatigue * handHealth(fighter, 'l'), r: fighter.limp.has(P.rHand) ? 0 : fatigue * handHealth(fighter, 'r') },
    leg: { l: fighter.limp.has(P.lFoot) ? 0 : legFatigue * (1 - 0.6 * Math.min(1, fighter.legDamage.l / capacity)), r: fighter.limp.has(P.rFoot) ? 0 : legFatigue * (1 - 0.6 * Math.min(1, fighter.legDamage.r / capacity)) },
  };
  fighter.limbCache = { stamp: stepStamp, stamina: fighter.stamina, left: fighter.legDamage.l, right: fighter.legDamage.r, limp: fighter.limp.size, shares };
  return shares;
}

function solveConstraints(fighter, h, reposition = false) {
  const x = fighter.x;
  const constraints = fighter.constraints;
  for (let k = 0; k < constraints.length; k += 1) {
    const { i, j, rest, compliance } = constraints[k];
    // (In numbers, not vectors: every constraint, every substep, for every man.)
    const ox = x[i * 3] - x[j * 3];
    const oy = x[i * 3 + 1] - x[j * 3 + 1];
    const oz = x[i * 3 + 2] - x[j * 3 + 2];
    const distance = Math.sqrt(ox * ox + oy * oy + oz * oz) || 1e-9;
    const error = distance - rest;
    const weight = fighter.invMass[i] + fighter.invMass[j] + compliance / (h * h);
    const lambda = -error / weight;
    const inverse = 1 / distance;
    for (let axis = 0; axis < 3; axis += 1) {
      const normal = (axis === 0 ? ox : axis === 1 ? oy : oz) * inverse;
      x[i * 3 + axis] += normal * lambda * fighter.invMass[i];
      x[j * 3 + axis] -= normal * lambda * fighter.invMass[j];
      if (!reposition) continue;
      fighter.prev[i * 3 + axis] += normal * lambda * fighter.invMass[i];
      fighter.prev[j * 3 + axis] -= normal * lambda * fighter.invMass[j];
    }
  }
}

/**
 * Correct a joint by moving `index` by `delta` and the bones it hangs from
 * the opposite way, shared by inverse mass so momentum is kept. The step is
 * capped: a limit that yanks a particle far in one substep turns into a
 * velocity on the next and pumps energy into a resting body.
 */
function correctJoint(fighter, index, others, delta) {
  const size = vec.length(delta);
  if (size < 1e-9) return;
  // A limp body has no kick to protect: its limits hold as firmly as
  // ligaments do. Upright, they give a little, so a locked-out limb
  // is not snapped back.
  const step = fighter.state === 'up' ? WORLD.limitStep : WORLD.limitStepLimp;
  const capped = size > step ? vec.scale(delta, step / size) : delta;
  const weights = [fighter.invMass[index], ...others.map((other) => fighter.invMass[other] / others.length)];
  const total = weights.reduce((sum, weight) => sum + weight, 0);
  // A limp body's limits only reposition: limits that disagree would
  // otherwise turn each other's corrections into speed and set it thrashing.
  // Getting up too: a body unfolding from a heap breaks several limits at once.
  const arrays = isLimp(fighter) || fighter.state === 'rising' ? [fighter.x, fighter.prev] : [fighter.x];
  for (const array of arrays) {
    for (let axis = 0; axis < 3; axis += 1) array[index * 3 + axis] += capped[axis] * (weights[0] / total);
    others.forEach((other, order) => {
      for (let axis = 0; axis < 3; axis += 1) array[other * 3 + axis] -= capped[axis] * (weights[order + 1] / total);
    });
  }
  // ...and, repositioned, its motion into the limit is kept: noted here, it
  // is stopped once the substep's speeds are known (stopAtLimits).
  if (arrays.length === 2) (fighter.atLimits ??= []).push({ index, others, normal: vec.scale(capped, 1 / vec.length(capped)) });
}

/**
 * The limits a limp or rising body met this substep stop what is coming to
 * rest against them, as the floor stops what lies on it: the joint's parts'
 * speed against each other into the limit is taken away (shared by mass, so
 * the body's own motion goes on), all of it near rest and less the faster
 * they close (WORLD.ragdoll.restAgainst). Repositioning alone kept that speed
 * and gravity fed it back every substep: a limb lay against its limit at a
 * speed it never moved by (a knee at −1.4 m/s indefinitely), and the body
 * never came to rest. Stopping a falling body's every contact as hard made
 * straight limbs under it props it sank onto slowly. Called once the
 * substep's speeds are known; it only takes speed away.
 */
function stopAtLimits(fighter) {
  const engaged = fighter.atLimits;
  if (!engaged?.length) return;
  for (const { index, others, normal } of engaged) {
    const along = (particle) => fighter.v[particle * 3] * normal[0] + fighter.v[particle * 3 + 1] * normal[1] + fighter.v[particle * 3 + 2] * normal[2];
    let othersMass = 0;
    let othersAlong = 0;
    for (const other of others) {
      const kg = 1 / fighter.invMass[other];
      othersMass += kg;
      othersAlong += along(other) * kg;
    }
    const closing = along(index) - (othersMass > 0 ? othersAlong / othersMass : 0);
    const resting = WORLD.ragdoll.restAgainst;
    if (closing >= 0 || -closing > resting) continue;
    // Equal and opposite impulses that bring the closing speed to nothing.
    const reduced = 1 / (fighter.invMass[index] + (othersMass > 0 ? 1 / othersMass : 0));
    // All of it when it has all but come to rest there; less the faster it
    // comes, none from a blow (the limit repositions that, as it always has).
    const impulse = -closing * reduced * (1 + closing / resting);
    for (let axis = 0; axis < 3; axis += 1) {
      fighter.v[index * 3 + axis] += normal[axis] * impulse * fighter.invMass[index];
      for (const other of others) fighter.v[other * 3 + axis] -= (normal[axis] * impulse) / othersMass;
    }
  }
  engaged.length = 0;
}

/**
 * Hinges and cones, so a body folds the way a body folds. A joint forced well
 * past its range breaks: from then on it has no limit and its limb no muscle.
 */
function solveJointLimits(world, fighter, h) {
  // Strain leaks away every step, whether or not the joint is still over its
  // range (strain() only adds to it while it is); `h` is this fighter's own
  // step, longer for a coarse fighter.
  fighter.limitStep = h;
  if (fighter.strain) for (const joint in fighter.strain) fighter.strain[joint] *= Math.exp(-WORLD.joint.strainLeak * h);
  const limp = isLimp(fighter);
  const pelvis = point(fighter.x, P.pelvis);
  const neck = point(fighter.x, P.neck);
  const trunkUp = vec.normalize(vec.sub(neck, pelvis));
  const across = vec.sub(point(fighter.x, P.lHip), point(fighter.x, P.rHip));
  const leftward = vec.normalize(vec.sub(point(fighter.x, P.lShoulder), point(fighter.x, P.rShoulder)));
  // Local axes are x forward, y up, z left, so forward = up × left. When the
  // hips are edge-on to the trunk there is no forward to bend towards.
  const forwardRaw = vec.cross(trunkUp, across);
  const hingeDefined = vec.length(forwardRaw) > 0.3 * vec.length(across);
  const forward = vec.normalize(forwardRaw);
  const L = fighter.body.lengths;
  // Running, a knee bends forward along his way: a runner's thigh is turned in its hip to the way he runs, whatever turn his
  // swinging legs give his pelvis (the knee's hinge goes with the thigh, not the pelvis). Held to the pelvis's front, a pelvis
  // swung 30-50 degrees by the stride pushed every straightened knee out sideways: the knees flew wide.
  const kneeForward = fighter.runPose > 0 ? vec.normalize(vec.lerp(forward, runForward(fighter, trunkUp), fighter.runPose)) : forward;
  // The shoulders' own frame (their line, not the hips'): the upper arm's range is measured in it.
  const shoulderAxes = limp ? null : trunkAxes(pelvis, neck, point(fighter.x, P.lShoulder), point(fighter.x, P.rShoulder));
  const shoulderRange = shoulderRangeOf(fighter.body);

  for (const side of ['l', 'r']) {
    const sign = side === 'l' ? 1 : -1;
    // Knees bend only forward.
    if (hingeDefined) hinge(world, fighter, `${side}Knee`, P[`${side}Hip`], P[`${side}Knee`], P[`${side}Foot`], kneeForward, L.shank);
    // Elbows bend only towards their natural side: down, back and out from
    // the shoulder–hand line, as the guard holds them.
    // An arm on a weapon bends down and out, never back: it is held forward.
    const weaponArm = fighter.intent.weaponArms?.includes(side);
    const elbowSide = vec.normalize(vec.add(vec.add(vec.scale(forward, weaponArm ? 0.15 : -0.4), vec.scale(trunkUp, -1)), vec.scale(leftward, 0.5 * sign)));
    if (hingeDefined) hinge(world, fighter, `${side}Elbow`, P[`${side}Shoulder`], P[`${side}Elbow`], P[`${side}Hand`], elbowSide, L.forearmToFist);
    // Hips: the thigh swings within a cone about straight down.
    coneLimit(world, fighter, `${side}Hip`, P[`${side}Hip`], P[`${side}Knee`], vec.scale(trunkUp, -1), limp ? WORLD.ragdoll.hipCone : WORLD.joint.hipCone);
    if (limp) coneLimit(world, fighter, null, P[`${side}Shoulder`], P[`${side}Elbow`], vec.scale(trunkUp, -1), WORLD.ragdoll.shoulderCone);
    else if (shoulderAxes) holdShoulder(fighter, side, shoulderAxes, shoulderRange);
    foldLimit(fighter, P[`${side}Hip`], P[`${side}Foot`], WORLD.minFold.leg);
    foldLimit(fighter, P[`${side}Shoulder`], P[`${side}Hand`], WORLD.minFold.arm);
  }
  if (fighter.body.gear.headLocked) lockHead(fighter, trunkUp, leftward);
  else coneLimit(world, fighter, 'neck', P.neck, P.head, trunkUp, limp ? WORLD.ragdoll.headCone : WORLD.headCone);
  twistLimit(fighter, trunkUp, limp ? WORLD.ragdoll.spineTwist : WORLD.spineTwist);
  // Getting up, a body still unfolding from the floor keeps all its limbs
  // out of its trunk as a limp one does.
  if (limp) holdLimbTwist(fighter);
  // A limp body's limits reposition its parts; the bones they stretched are
  // set back the same way, or next substep's pull would hand the stretch
  // back as speed (limits that disagree pumped a lying body). Its limbs are
  // then kept out of its trunk, last, so nothing pulls them back in.
  if (limp) solveConstraints(fighter, h, true);
  if (limp || fighter.state === 'rising') keepOutOfTrunk(fighter);
  else keepArmsOffRibs(fighter);
}

/**
 * The shoulder's range on his feet (WORLD.joint.shoulder): an upper arm
 * pointing further behind the trunk than the joint goes (a two-handed grip
 * dragged round by a turning trunk, a blow on the arm, a weapon's swing) is
 * turned forward about the shoulder to the edge of its range, the forearm
 * carried with it so the elbow's bend is kept. Shared with the trunk by mass
 * and capped per substep, as the other limits are (correctJoint).
 */
function holdShoulder(fighter, side, axes, range) {
  const shoulder = point(fighter.x, P[`${side}Shoulder`]);
  const upper = vec.sub(point(fighter.x, P[`${side}Elbow`]), shoulder);
  const length = vec.length(upper);
  if (length < 1e-6) return;
  const along = vec.dot(upper, axes.forward) / length;
  const elevation = Math.asin(Math.max(-1, Math.min(1, vec.dot(upper, axes.up) / length)));
  const limit = shoulderBehindLimit(range, elevation);
  if (Math.asin(Math.max(-1, Math.min(1, -along))) <= limit) return;
  // The same way out from the trunk (up and across kept in proportion), brought forward to the limit.
  const rest = vec.sub(upper, vec.scale(axes.forward, along * length));
  if (vec.length(rest) < 1e-6) return;
  const limited = vec.scale(vec.add(vec.scale(axes.forward, -Math.sin(limit)), vec.scale(vec.normalize(rest), Math.cos(limit))), length);
  // The turn that takes the upper arm there, given to the forearm too.
  const axis = vec.cross(upper, limited);
  const sin = vec.length(axis) / (length * length);
  if (sin < 1e-6) return;
  const angle = Math.atan2(sin, vec.dot(upper, limited) / (length * length));
  const unit = vec.normalize(axis);
  const hand = P[`${side}Hand`];
  const lower = vec.sub(point(fighter.x, hand), point(fighter.x, P[`${side}Elbow`]));
  correctJoint(fighter, P[`${side}Elbow`], [P[`${side}Shoulder`]], vec.sub(limited, upper));
  const elbow = point(fighter.x, P[`${side}Elbow`]);
  correctJoint(fighter, hand, [], vec.sub(vec.add(elbow, turnAbout(lower, unit, angle)), point(fighter.x, hand)));
}

/**
 * Standing, a tucked elbow rests against the ribs, not in them: elbows and
 * hands stay outside the lean trunk by half the arm's own thickness.
 */
function keepArmsOffRibs(fighter) {
  const pelvis = point(fighter.x, P.pelvis);
  const axis = vec.sub(point(fighter.x, P.neck), pelvis);
  const length = vec.length(axis);
  const segments = fighter.body.segments;
  const radius = segments.trunk.muscleRadius + 0.5 * segments.lUpperArm.skinRadius;
  for (const name of ['lElbow', 'rElbow', 'lHand', 'rHand']) {
    const index = P[name];
    const offset = vec.sub(point(fighter.x, index), pelvis);
    const along = vec.dot(offset, axis) / length;
    if (along < 0.04 || along > length - 0.04) continue;
    const radial = vec.sub(offset, vec.scale(axis, along / length));
    const distance = vec.length(radial);
    if (distance >= radius || distance < 1e-6) continue;
    correctJoint(fighter, index, [P.pelvis, P.neck], vec.scale(radial, (radius - distance) / distance));
  }
}

/** Down or out: the muscles have let go. */
function isLimp(fighter) {
  return fighter.state === 'down' || fighter.state === 'out';
}

/**
 * Relaxed muscle still resists being stretched quickly: damp each bone's two
 * ends towards moving together, keeping their shared momentum. The body moves
 * as a body and loses its energy smoothly instead of rattling at its joints.
 */
function relaxedTone(fighter, h) {
  const share = 1 - Math.exp(-WORLD.ragdoll.toneDamping * h);
  for (const { i, j } of fighter.constraints) {
    const total = fighter.invMass[i] + fighter.invMass[j];
    for (let axis = 0; axis < 3; axis += 1) {
      const relative = fighter.v[i * 3 + axis] - fighter.v[j * 3 + axis];
      const change = relative * share;
      fighter.v[i * 3 + axis] -= change * (fighter.invMass[i] / total);
      fighter.v[j * 3 + axis] += change * (fighter.invMass[j] / total);
    }
  }
}

/** A limp body lying still stays still, until something moves it. */
function settleWhenStill(fighter, h) {
  if (!isLimp(fighter)) {
    fighter.stillFor = 0;
    return;
  }
  let fastest = 0;
  for (let index = 0; index < PARTICLES.length; index += 1) fastest = Math.max(fastest, Math.hypot(fighter.v[index * 3], fighter.v[index * 3 + 1], fighter.v[index * 3 + 2]));
  fighter.stillFor = fastest < WORLD.ragdoll.sleepSpeed ? (fighter.stillFor ?? 0) + h : 0;
}

/** Lying still long enough to stop simulating it, until it is touched or gets up. */
function asleep(fighter) {
  return gone(fighter) || (isLimp(fighter) && (fighter.stillFor ?? 0) > WORLD.ragdoll.sleepSeconds);
}

/** Out of the fight long enough (`WORLD.goneSeconds`) that his body is left lying, unsimulated; or dormant (his section of a level is not active: kept as he is). */
function gone(fighter) {
  return fighter.dormant === true || (fighter.state === 'out' && (fighter.outFor ?? 0) > WORLD.goneSeconds);
}

/** Hips and shoulders turn against each other about the trunk by at most `limit`. */
function twistLimit(fighter, trunkUp, limit) {
  const flat = (left, right) => {
    const across = vec.sub(point(fighter.x, left), point(fighter.x, right));
    return vec.sub(across, vec.scale(trunkUp, vec.dot(across, trunkUp)));
  };
  const hips = flat(P.lHip, P.rHip);
  const shoulders = flat(P.lShoulder, P.rShoulder);
  if (vec.length(hips) < 1e-6 || vec.length(shoulders) < 1e-6) return;
  const angle = Math.atan2(vec.dot(vec.cross(vec.normalize(hips), vec.normalize(shoulders)), trunkUp), vec.dot(vec.normalize(hips), vec.normalize(shoulders)));
  const excess = Math.abs(angle) - limit;
  if (excess <= 0) return;
  // Turn each end half the excess towards the other, about its own centre.
  const turn = (left, right, centre, amount) => {
    for (const index of [left, right]) {
      const offset = vec.sub(point(fighter.x, index), point(fighter.x, centre));
      const radial = vec.sub(offset, vec.scale(trunkUp, vec.dot(offset, trunkUp)));
      // Turned, not pushed along the tangent: a push lengthens the hips and
      // shoulders, and the bones' pull back is speed (it pumped a limp body).
      correctJoint(fighter, index, [centre], vec.sub(turnAbout(radial, trunkUp, amount), radial));
    }
  };
  const sign = Math.sign(angle);
  turn(P.lHip, P.rHip, P.pelvis, (sign * excess) / 2);
  turn(P.lShoulder, P.rShoulder, P.neck, (-sign * excess) / 2);
}

/** Hands, elbows, knees, feet and head lie against the trunk, not inside it. */
function keepOutOfTrunk(fighter) {
  const pelvis = point(fighter.x, P.pelvis);
  const neck = point(fighter.x, P.neck);
  const axis = vec.sub(neck, pelvis);
  const length = vec.length(axis);
  const radius = fighter.body.segments.trunk.skinRadius * WORLD.ragdoll.bodyClearance;
  for (const name of ['head', 'lElbow', 'rElbow', 'lHand', 'rHand', 'lKnee', 'rKnee', 'lFoot', 'rFoot']) {
    const index = P[name];
    const offset = vec.sub(point(fighter.x, index), pelvis);
    const along = vec.dot(offset, axis) / length;
    if (along < 0.04 || along > length - 0.04) continue;
    const radial = vec.sub(offset, vec.scale(axis, along / length));
    const distance = vec.length(radial);
    if (distance >= radius || distance < 1e-6) continue;
    correctJoint(fighter, index, [P.pelvis, P.neck], vec.scale(radial, (radius - distance) / distance));
  }
}

/** His way (the facing), square to his trunk: the front of a runner's knees. */
function runForward(fighter, trunkUp) {
  const ahead = yawRotate([1, 0, 0], fighter.yaw);
  return vec.normalize(vec.sub(ahead, vec.scale(trunkUp, vec.dot(ahead, trunkUp))));
}

/**
 * A hinge: the middle joint may not cross the root–end line to the wrong
 * side. `bendSide` is the side it bends to; `lever` the outer bone's length.
 */
function hinge(world, fighter, joint, root, middle, end, bendSide, lever) {
  if (fighter.broken.has(joint)) return;
  // (In numbers, not small arrays: four hinges a man a substep. vec's arithmetic in its order: the same bend bit for bit.)
  const x = fighter.x;
  const ar = root * 3;
  const br = middle * 3;
  const cr = end * 3;
  const dx = x[cr] - x[ar];
  const dy = x[cr + 1] - x[ar + 1];
  const dz = x[cr + 2] - x[ar + 2];
  const length = Math.sqrt(dx * dx + dy * dy + dz * dz) || 1;
  const ux = dx / length;
  const uy = dy / length;
  const uz = dz / length;
  const along = (x[br] - x[ar]) * ux + (x[br + 1] - x[ar + 1]) * uy + (x[br + 2] - x[ar + 2]) * uz;
  const bend = (x[br] - (x[ar] + ux * along)) * bendSide[0] + (x[br + 1] - (x[ar + 1] + uy * along)) * bendSide[1] + (x[br + 2] - (x[ar + 2] + uz * along)) * bendSide[2];
  // Straight is within range (a kick or a punch locks out); only bending
  // past straight, the wrong way, is held back.
  // Limp, the hinge's bend side comes from the trunk, which says little
  // about a leg lying turned out on the floor: hold only a clear
  // hyperextension, or the limit keeps nudging a straight limb along.
  const tolerance = isLimp(fighter) ? -WORLD.ragdoll.hingeSlack : -WORLD.joint.straightAllowance;
  if (bend >= tolerance) return;
  // The joint bends by about twice the angle its offset makes over one bone.
  const overAngle = 2 * Math.asin(Math.min(1, (tolerance - bend) / lever));
  if (strain(world, fighter, joint, overAngle)) return;
  correctJoint(fighter, middle, [root, end], vec.scale(bendSide, tolerance - bend));
}

// Each limb whose turn about its upper bone is held: kind, side, the three
// particles and the joint that takes the strain.
const TWISTING = ['l', 'r'].flatMap((side) => [
  { kind: 'arm', side, root: P[`${side}Shoulder`], middle: P[`${side}Elbow`], end: P[`${side}Hand`], joint: `${side}Elbow` },
  { kind: 'leg', side, root: P[`${side}Hip`], middle: P[`${side}Knee`], end: P[`${side}Foot`], joint: `${side}Knee` },
]);

/**
 * The shoulders and hips turn the upper bones only so far about their
 * length (joints.js). Past the comfortable range the forearm's or shin's
 * spin about the upper bone further out is resisted, as a torque would: a
 * share of it taken off each substep, growing through the range's last
 * `softBand` to all of it at the limit. Only what carries it out is taken,
 * never more, so the resistance takes energy out and puts none in; past the
 * limit, a limb clear of the floor is eased back (`restoreRate`), one lying
 * on it stays as it lies. Speeds, not positions: a body sat on its own folded
 * leg cannot untwist it, and a positional push would fight the floor every
 * substep. Wrenched on past the limit (still turning out), the elbow or knee
 * strains; lying still in a turned pose, it does not.
 */
function resistLimbTwist(world, fighter) {
  const spec = WORLD.limbTwist;
  // On his feet his muscles keep a limb in range; only its limit's ligaments resist.
  const band = fighter.state === 'up' ? spec.standingBand : spec.softBand;
  const pelvis = point(fighter.x, P.pelvis);
  const neck = point(fighter.x, P.neck);
  const axesFor = {
    arm: trunkAxes(pelvis, neck, point(fighter.x, P.lShoulder), point(fighter.x, P.rShoulder)),
    leg: trunkAxes(pelvis, neck, point(fighter.x, P.lHip), point(fighter.x, P.rHip)),
  };
  for (const limb of TWISTING) {
    const axes = axesFor[limb.kind];
    if (!axes || fighter.broken.has(limb.joint)) continue;
    const a = point(fighter.x, limb.root);
    const b = point(fighter.x, limb.middle);
    const c = point(fighter.x, limb.end);
    const turn = limbTwist(axes, limb.kind, limb.side, a, b, c);
    const excess = twistExcess(limb.kind, turn, band);
    if (!excess) continue;
    const over = Math.abs(excess);
    const axis = vec.normalize(vec.sub(b, a));
    const lower = vec.sub(c, b);
    const radial = vec.sub(lower, vec.scale(axis, vec.dot(lower, axis)));
    const radius = vec.length(radial);
    if (radius < 0.02) continue;
    // Spinning the lower bone about the upper turns the limb one for one:
    // which way round takes it back into range.
    const probed = limbTwist(axes, limb.kind, limb.side, a, b, vec.add(b, turnAbout(lower, axis, 0.05)));
    if (!probed) continue;
    const back = vec.scale(axis, -Math.sign(excess) * (Math.sign(Math.sin(probed.twist - turn.twist)) || 1));
    const tangent = vec.scale(vec.cross(back, radial), 1 / radius);
    // The lower bone's own speed round the upper, back towards range (− out).
    const spin = vec.dot(vec.sub(point(fighter.v, limb.end), point(fighter.v, limb.middle)), tangent);
    // A limb only just bent has little twist to speak of: no step as it
    // straightens, and no strain from a turn the bend barely defines.
    const bent = Math.min(1, (turn.bend - spec.from) / spec.from);
    if (over > band && bent >= 1 && -spin > spec.wrenchSpeed && strain(world, fighter, limb.joint, over - band - spec.breakFurther)) continue;
    let push = Math.max(0, -spin) * Math.min(1, over / band) * bent * spec.resistShare;
    // Past the limit and clear of the floor, eased back at a gentle speed
    // (set, not added) by muscle; a limp limb only stops.
    if (!isLimp(fighter) && over > band && c[1] > fighter.radius[limb.end] + 0.01) {
      push = Math.max(push, Math.min(spec.restoreMax, spec.restoreRate * (over - band)) * bent * radius - spin);
    }
    if (push < 1e-6) continue;
    // On the lower bone alone: the turn's other half is a torque about the
    // upper bone's own length, which its two ends do not feel.
    for (let axisIndex = 0; axisIndex < 3; axisIndex += 1) fighter.v[limb.end * 3 + axisIndex] += tangent[axisIndex] * push;
  }
}

/**
 * A limp limb left turned past its limit (a fall can wrench it there faster
 * than resisting its spin can stop it) is turned back towards it about its
 * upper bone, a little each substep (WORLD.limbTwist.limpHold): a
 * repositioning like the other limits, the lower bone's length kept, so it
 * puts no speed in. All at once, it swung feet into the trunk and fought it.
 */
function holdLimbTwist(fighter) {
  const pelvis = point(fighter.x, P.pelvis);
  const neck = point(fighter.x, P.neck);
  const axesFor = {
    arm: trunkAxes(pelvis, neck, point(fighter.x, P.lShoulder), point(fighter.x, P.rShoulder)),
    leg: trunkAxes(pelvis, neck, point(fighter.x, P.lHip), point(fighter.x, P.rHip)),
  };
  for (const limb of TWISTING) {
    const axes = axesFor[limb.kind];
    if (!axes || fighter.broken.has(limb.joint)) continue;
    const a = point(fighter.x, limb.root);
    const b = point(fighter.x, limb.middle);
    const c = point(fighter.x, limb.end);
    const turn = limbTwist(axes, limb.kind, limb.side, a, b, c);
    const excess = twistExcess(limb.kind, turn, 0);
    if (!excess) continue;
    const bent = Math.min(1, (turn.bend - WORLD.limbTwist.from) / WORLD.limbTwist.from);
    const axis = vec.normalize(vec.sub(b, a));
    const lower = vec.sub(c, b);
    const probed = limbTwist(axes, limb.kind, limb.side, a, b, vec.add(b, turnAbout(lower, axis, 0.05)));
    if (!probed) continue;
    const back = -Math.sign(excess) * (Math.sign(Math.sin(probed.twist - turn.twist)) || 1);
    correctJoint(fighter, limb.end, [], vec.sub(turnAbout(lower, axis, back * Math.min(WORLD.limbTwist.limpHold, Math.abs(excess)) * bent), lower));
  }
}

/**
 * A head locked to the trunk (a jousting helm bolted to the breastplate,
 * OUTFITS headLocked): every substep it is put back where the trunk carries
 * it (pose.js lockedHead), the correction shared by head and upper trunk by
 * their masses, so a blow on the helm moves the man, not his head on his
 * neck. No neck to wrench or break. Limp or rising, only repositioned (as
 * correctJoint does), so it hands back no speed.
 */
function lockHead(fighter, trunkUp, leftward) {
  const neck = point(fighter.x, P.neck);
  const forward = vec.normalize(vec.cross(trunkUp, leftward));
  const restLean = STYLES[fighter.style]?.stance?.lean ?? WORLD.headLock.restLean;
  const delta = vec.sub(lockedHead(fighter.body, neck, trunkUp, forward, restLean), point(fighter.x, P.head));
  if (vec.length(delta) < 1e-9) return;
  const carriers = [P.neck, P.lShoulder, P.rShoulder];
  const headWeight = fighter.invMass[P.head];
  const trunkWeight = 1 / carriers.reduce((sum, index) => sum + 1 / fighter.invMass[index], 0);
  const share = headWeight / (headWeight + trunkWeight);
  const arrays = isLimp(fighter) || fighter.state === 'rising' ? [fighter.x, fighter.prev] : [fighter.x];
  for (const array of arrays) {
    for (let axis = 0; axis < 3; axis += 1) {
      array[P.head * 3 + axis] += delta[axis] * share;
      for (const index of carriers) array[index * 3 + axis] -= delta[axis] * (1 - share);
    }
  }
}

/** A cone: the tip stays within `limit` radians of `axis` about the pivot. */
function coneLimit(world, fighter, joint, pivot, tip, axis, limit) {
  if (joint && fighter.broken.has(joint)) return;
  const origin = point(fighter.x, pivot);
  const offset = vec.sub(point(fighter.x, tip), origin);
  const length = vec.length(offset);
  if (length < 1e-9) return;
  const angle = Math.acos(Math.max(-1, Math.min(1, vec.dot(offset, axis) / length)));
  if (angle <= limit) return;
  if (joint && strain(world, fighter, joint, angle - limit)) return;
  const sideways = vec.normalize(vec.sub(offset, vec.scale(axis, vec.dot(offset, axis))));
  const limited = vec.add(vec.scale(axis, Math.cos(limit) * length), vec.scale(sideways, Math.sin(limit) * length));
  correctJoint(fighter, tip, [pivot], vec.sub(limited, offset));
}

/** How far past its range a joint can be wrenched before it gives. */
function breakAngleFor(joint) {
  return WORLD.joint.breakAngles[joint] ?? WORLD.joint.breakAngle;
}

/**
 * Strain: angle held past the breaking point, times how long, leaking away.
 * A joint gives under a sustained overload, not a single substep's spike
 * (which the limit's own correction can produce). Returns true if it broke.
 */
function strain(world, fighter, joint, overAngle) {
  if (fighter.state === 'rising') return false;
  // Just down from a jump, the legs folding under him (or gone over, until he is up): the landing has said what it did to
  // his bones (jump.js jumpLanding), and a ragdoll's legs folded under it on the floor are no second verdict.
  if (fighter.jumpLandedAt !== undefined && LEG_JOINTS.has(joint)) {
    const since = world.time - fighter.jumpLandedAt;
    if (since < WORLD.jump.land.grace || (fighter.state === 'down' && since < WORLD.jump.land.downGrace)) return false;
  }
  const h = fighter.limitStep;
  const strains = fighter.strain ?? (fighter.strain = {});
  const past = Math.max(0, overAngle - breakAngleFor(joint));
  strains[joint] = (strains[joint] ?? 0) + past * h;
  if (strains[joint] <= WORLD.joint.strainToBreak) return false;
  breakJoint(world, fighter, joint);
  return true;
}

const LEG_JOINTS = new Set(['lKnee', 'rKnee', 'lHip', 'rHip']);

// What hangs off each joint: the particles whose muscles die with it.
const LIMP_BELOW = {
  lElbow: ['lHand'], rElbow: ['rHand'],
  lKnee: ['lFoot'], rKnee: ['rFoot'],
  lHip: ['lKnee', 'lFoot'], rHip: ['rKnee', 'rFoot'],
  neck: ['head'],
};

/**
 * A joint gives: no more limit, no more muscle below it. The neck ends the fight. A limb so ruined is lost to him as
 * one cut off is (maiming.js), but closed: the arm hangs (what it held falls: fitToHands), a leg drops him (on his knees
 * he fights on from the ground, or drags himself off: the rise); the shock of it (less than a limb off), and, where an
 * edge had cut into it, the vessel there torn open.
 */
export function breakJoint(world, fighter, joint, segment = null) {
  fighter.broken.add(joint);
  // The bone broken (the segment's, or the limb's own below the joint): what an edge then has left to cut (limbResistance).
  (fighter.fractured ??= new Set()).add(segment ?? JOINT_SEGMENTS[joint][0]);
  for (const name of LIMP_BELOW[joint]) fighter.limp.add(P[name]);
  fighter.damage[JOINT_SEGMENTS[joint][0]] = Math.max(fighter.damage[JOINT_SEGMENTS[joint][0]] ?? 0, 1);
  const ending = joint === 'neck';
  const event = { time: world.time, kind: 'broken', fighter: fighter.id, joint, effects: [`${jointName(joint)} broken${ending ? ' — cannot continue' : ''}`] };
  world.events.push(event);
  if (world.ear && P[joint] !== undefined) soundWound(world, fighter, 'bone', 1, particleAt(fighter, P[joint]));
  fighter.damageVersion += 1;
  if (ending && fighter.state !== 'out') {
    fighter.state = 'down';
    fighter.punch = null;
    fighter.rush = null;
    fighter.clinch = null;
    fighter.knockdowns = Math.max(fighter.knockdowns, WORLD.knockdownsToStop);
    fighter.downTimer = Math.min(fighter.downTimer || Infinity, WORLD.joint.brokenDownSeconds);
    dropWeapon(world, fighter, 'dropped');
    return;
  }
  // The shield arm broken: it cannot hold it; nor the off hand's blade, nor the weapon of a hand gone.
  fitToHands(world, fighter);
  if (!joint.endsWith('Elbow')) fallMaimed(fighter);
  if (fighter.state === 'out' || fighter.body.gear.machine) return;
  const level = brokenLevel(joint);
  // Cut into by an edge or a point there, then broken: the vessel torn.
  if (JOINT_SEGMENTS[joint].some((key) => fighter.cutParts?.has(key))) {
    openArtery(fighter, level, world.random, { ruin: true });
    event.effects.push('bleeding hard');
  }
  maimShock(world, fighter, shockOf(fighter, level, { broken: true }));
}

/** A leg gone under him (broken, or cut off): down, the blow he was making lost; up again on his knees (the rise). */
function fallMaimed(fighter) {
  if (fighter.mount || (fighter.state !== 'up' && fighter.state !== 'rising')) return;
  fighter.state = 'down';
  fighter.punch = null;
  fighter.rush = null;
  fighter.clinch = null;
  fighter.rise = null;
  fighter.knockdowns += 1;
  fighter.downTimer = Math.min(fighter.downTimer || Infinity, WORLD.joint.brokenDownSeconds);
}

/** The shock of a limb lost (maiming.js): fear for the fear model (ai.js fearTarget); the man played, stunned a moment. */
function maimShock(world, fighter, amount) {
  feelShock(fighter, amount, world.time);
  if (fighter.player) fighter.stun = Math.max(fighter.stun ?? 0, playerStun(fighter, amount));
}

/**
 * A leg gone and his nerve held: on his knees, in the fight (crawlChosen: inFight), what is in his hands kept; the AI
 * turns to the nearest man and strikes low from there (ai.js groundFight; throwPunch fromKnees). If he breaks he crawls away.
 */
export function fightFromGround(world, fighter) {
  fighter.crawlChosen = true;
  fighter.groundFight = true;
  if (!startCrawl(world, fighter, 'fights on from the ground', { keep: true })) {
    fighter.crawlChosen = false;
    fighter.groundFight = false;
  }
}

export const JOINT_SEGMENTS = {
  lElbow: ['lForearm', 'lUpperArm'], rElbow: ['rForearm', 'rUpperArm'],
  lKnee: ['lShank', 'lThigh'], rKnee: ['rShank', 'rThigh'],
  lHip: ['lThigh'], rHip: ['rThigh'], neck: ['head'],
};

function jointName(joint) {
  const side = joint[0] === 'l' ? 'left ' : joint[0] === 'r' ? 'right ' : '';
  return side + joint.replace(/^[lr](?=[A-Z])/, '').toLowerCase();
}

function foldLimit(fighter, rootIndex, endIndex, minimum) {
  const offset = vec.sub(point(fighter.x, endIndex), point(fighter.x, rootIndex));
  const distance = vec.length(offset);
  if (distance >= minimum || distance < 1e-9) return;
  correctJoint(fighter, endIndex, [rootIndex], vec.scale(offset, (minimum - distance) / distance));
}

/**
 * Terrain (physics/terrain.js) for the ground: each part stands on the floor under it (the highest within
 * a step of its lowest point), is pushed out of walls and the faces of ledges with its speed into them
 * gone, and is held under a ceiling. Where there is no floor it falls; below the sea the fighter is lost
 * (lostToSea). Edges of the arena's box apply unless the arena is `open`.
 */
function collideTerrain(world, fighter, h, arena) {
  const terrain = arena.terrain;
  const spec = WORLD.terrain;
  const friction = Math.exp(-WORLD.groundFriction * h);
  const at = [0, 0];
  // In a jump's flight a part comes up onto a ledge only if it is nearly over it (WORLD.jump.clear), not a stride under it.
  const flying = fighter.jump?.phase === 'air';
  for (let index = 0; index < PARTICLES.length; index += 1) {
    const base = index * 3;
    const radius = fighter.radius[index];
    // (Only a foot: a knee or a hand is not put up on a ledge, it is stopped by its face.)
    const stepUp = flying ? (PARTICLE_INFO[index].foot ? WORLD.jump.clear : 0.02) : spec.stepUp;
    at[0] = fighter.x[base];
    at[1] = fighter.x[base + 2];
    if (pushOut(terrain, at, radius, fighter.x[base + 1] - radius, fighter.x[base + 1] + radius, stepUp)) {
      const nx = terrain.normal[0];
      const nz = terrain.normal[1];
      // Its motion this substep, without the part going into the wall.
      let vx = fighter.x[base] - fighter.prev[base];
      let vz = fighter.x[base + 2] - fighter.prev[base + 2];
      const into = vx * nx + vz * nz;
      if (into < 0) {
        vx -= into * nx;
        vz -= into * nz;
      }
      fighter.x[base] = at[0];
      fighter.x[base + 2] = at[1];
      fighter.prev[base] = at[0] - vx;
      fighter.prev[base + 2] = at[1] - vz;
    }
    const floor = radius + floorAt(terrain, fighter.x[base], fighter.x[base + 2], fighter.x[base + 1] - radius + stepUp);
    if (fighter.x[base + 1] < floor) {
      // Arriving this substep (it was clear of the floor): how fast it hit. The part's speed as it fell
      // (not only how far it moved: a joint's correction can push a resting knee down a few centimetres at once).
          if (fighter.prev[base + 1] >= floor - 1e-4) groundImpact(world, fighter, index, Math.min((fighter.prev[base + 1] - fighter.x[base + 1]) / h, WORLD.gravity * h - fighter.v[base + 1]));
      // Run into a higher tread (a knee against the stair ahead) it is lifted a little each substep, not at once:
      // a part snapped up by centimetres throws the limb it is joined to (and the joints pull it back down as a fall
      // at tens of m/s: a man sliding on down a flight has risers of 0.2 m for that). Fallen on the floor, it stops there.
      const lift = floor - fighter.x[base + 1];
      const landed = fighter.prev[base + 1] >= floor - 1e-4;
      const reached = landed ? floor : fighter.x[base + 1] + Math.min(lift, spec.rise * h);
      fighter.x[base + 1] = reached;
      fighter.prev[base + 1] = Math.max(fighter.prev[base + 1], reached);
      fighter.x[base] = fighter.prev[base] + (fighter.x[base] - fighter.prev[base]) * friction;
      fighter.x[base + 2] = fighter.prev[base + 2] + (fighter.x[base + 2] - fighter.prev[base + 2]) * friction;
    }
    if (terrain.ceilings) {
      const ceiling = ceilingAt(terrain, fighter.x[base], fighter.x[base + 2], fighter.x[base + 1] - radius) - radius;
      if (fighter.x[base + 1] > ceiling) {
        fighter.x[base + 1] = ceiling;
        fighter.prev[base + 1] = Math.min(fighter.prev[base + 1], ceiling);
      }
    }
    if (!arena.open) {
      for (const axis of [0, 2]) {
        const limit = axis === 0 ? arena.halfX : arena.halfZ;
        if (fighter.x[base + axis] > limit) {
          fighter.x[base + axis] = limit;
          fighter.prev[base + axis] = Math.min(fighter.prev[base + axis], limit);
        }
        if (fighter.x[base + axis] < -limit) {
          fighter.x[base + axis] = -limit;
          fighter.prev[base + axis] = Math.max(fighter.prev[base + axis], -limit);
        }
      }
    }
  }
}

/** Below the sea level of the terrain a fighter is lost: out, with no count. */
function lostToSea(world, fighter) {
  const sea = world.arena.terrain.sea;
  if (fighter.state === 'out' || fighter.x[P.pelvis * 3 + 1] >= sea) return;
  const event = { time: world.time, kind: 'drowned', attacker: fighter.lastHitBy ?? fighter.lastWoundedBy ?? fighter.id, point: point(fighter.x, P.pelvis), effects: [] };
  knockOut(world, fighter, event, 'lost to the sea', 'drowned');
}

function collideGround(world, fighter, h, arena) {
  if (arena.terrain) {
    collideTerrain(world, fighter, h, arena);
    return;
  }
  const friction = Math.exp(-WORLD.groundFriction * h);
  const drop = arena.drop;
  // Fieldworks (physics/fieldworks.js): the ground's relief, and each part as far into the mud as it bears on it.
  const works = worksOf(arena);
  for (let index = 0; index < PARTICLES.length; index += 1) {
    const base = index * 3;
    // The platform's face: a part gone over the edge and below its top is held off the slab, not lifted back onto it.
    if (drop && fighter.x[base + 1] < 0 && fighter.x[base + 2] < drop.at && fighter.prev[base + 2] >= drop.at) {
      fighter.x[base + 2] = drop.at;
      fighter.prev[base + 2] = Math.max(fighter.prev[base + 2], drop.at);
    }
    let floor = fighter.radius[index] + (works ? floorFor(works, fighter, index, fighter.x[base], fighter.x[base + 2]) : floorUnder(arena, fighter.x[base + 2]));
    // In a face of the works (a wall's sheer stone in a ladder's gap: FIELDWORKS.face), not come down onto it from above,
    // the part is put back out of its side, its motion into it gone and along it kept, as a wall stops it; it is not set
    // up on its top (each substep's lift onto the relief there, the joints pulling the rest after it, flung a man walking
    // into the gap metres into the air).
    if (works && fighter.x[base + 1] < floor && fighter.prev[base + 1] < floor - 1e-4) {
      const out = faceOutside(works, fighter.x[base], fighter.x[base + 2], fighter.x[base + 1] - fighter.radius[index]);
      if (out) {
        pushOutOfFace(fighter, base, out);
        floor = fighter.radius[index] + floorFor(works, fighter, index, fighter.x[base], fighter.x[base + 2]);
      }
    }
    if (fighter.x[base + 1] < floor) {
      // Arriving this substep (it was clear of the floor): how fast it hit. The part's speed as it fell, not only how far it
      // moved: a joint's correction in the same substep can drag a light hand or forearm down centimetres at once, and that
      // read as a speed is tens of m/s ("hand broken in the fall" at 11-15 m/s, where a man falling from his height brings
      // a hand down at ~5). As on terrain (above).
      if (fighter.prev[base + 1] >= floor - 1e-4) groundImpact(world, fighter, index, Math.min((fighter.prev[base + 1] - fighter.x[base + 1]) / h, WORLD.gravity * h - fighter.v[base + 1]));
      fighter.x[base + 1] = floor;
      // Flesh on canvas does not bounce: the push out of the floor must not
      // turn into upward speed, or a falling body springs back up.
      fighter.prev[base + 1] = Math.max(fighter.prev[base + 1], floor);
      fighter.x[base] = fighter.prev[base] + (fighter.x[base] - fighter.prev[base]) * friction;
      fighter.x[base + 2] = fighter.prev[base + 2] + (fighter.x[base + 2] - fighter.prev[base + 2]) * friction;
    }
    // The arena's edge stops a part, as a wall does: held at the edge, and
    // its motion into the wall gone (not turned back into a fling inwards).
    // Past a drop edge the wall is the far one, across the lower floor.
    for (const axis of [0, 2]) {
      const limit = axis === 0 ? arena.halfX : arena.halfZ;
      const far = axis === 2 && drop ? drop.to : limit;
      if (fighter.x[base + axis] > far) {
        fighter.x[base + axis] = far;
        fighter.prev[base + axis] = Math.min(fighter.prev[base + axis], far);
      }
      if (fighter.x[base + axis] < -limit) {
        fighter.x[base + axis] = -limit;
        fighter.prev[base + axis] = Math.max(fighter.prev[base + axis], -limit);
      }
    }
  }
  // The stakes and walls keep his parts out of them.
  if (works) collideWorks(world, fighter);
}

/** A part put at `out` ({ at: [x, z], up: the face's way up on the floor }), its motion up into the face gone. */
function pushOutOfFace(fighter, base, out) {
  let vx = fighter.x[base] - fighter.prev[base];
  let vz = fighter.x[base + 2] - fighter.prev[base + 2];
  const into = vx * out.up[0] + vz * out.up[1];
  if (into > 0) {
    vx -= out.up[0] * into;
    vz -= out.up[1] * into;
  }
  fighter.x[base] = out.at[0];
  fighter.x[base + 2] = out.at[1];
  fighter.prev[base] = out.at[0] - vx;
  fighter.prev[base + 2] = out.at[1] - vz;
}

/**
 * The floor's height at z: 0, or past an arena's drop edge (`arena.drop`, on
 * the +z side: a subway platform's edge over the track bed) the lower floor.
 */
export function floorUnder(arena, z, x = 0, y = 0) {
  // On terrain, the floor under (x, y, z): the highest within a stride of y (the sea level where there is none).
  if (arena?.terrain) {
    const floor = floorAt(arena.terrain, x, z, y + WORLD.terrain.stepUp);
    return floor === -Infinity ? arena.terrain.sea : floor;
  }
  // On fieldworks, the ground's relief there, sunk into its mud as something lying loose on it sinks.
  if (arena?.works) return looseFloor(worksOf(arena), x, z);
  const drop = arena?.drop;
  return drop && z > drop.at ? drop.floor : 0;
}

/**
 * Over a drop edge: a man whose hips have gone past it loses his feet; once
 * they are down below the platform he is off it, and out of the bout (he
 * fell onto the tracks: no climbing back up a 1.1 m face with the other man
 * standing over him).
 */
function overTheEdge(world, fighter) {
  const drop = world.arena.drop;
  if (!drop || fighter.state === 'out') return;
  const pelvis = point(fighter.x, P.pelvis);
  if (pelvis[2] <= drop.at) return;
  if (pelvis[1] < WORLD.drop.outBelow) {
    const event = { time: world.time, kind: 'knockout', attacker: fighter.lastHitBy ?? fighter.lastWoundedBy ?? fighter.id, point: pelvis, effects: [] };
    knockOut(world, fighter, event, drop.reason ?? 'fell off the edge');
    return;
  }
  if ((fighter.state === 'up' || fighter.state === 'rising') && pelvis[2] > drop.at + WORLD.drop.footing) fall(world, fighter, 'steps back into nothing');
}

// The body part a particle meeting the floor bruises; the feet are made for it.
const IMPACT_PART = {
  neck: 'trunk', lShoulder: 'trunk', rShoulder: 'trunk', pelvis: 'trunk', lHip: 'trunk', rHip: 'trunk',
  lElbow: 'lUpperArm', rElbow: 'rUpperArm', lHand: 'lForearm', rHand: 'rForearm', lKnee: 'lThigh', rKnee: 'rThigh',
};
// The joint a hard landing on a particle breaks: an arm thrown out to break
// a fall (the classic fall fracture). A knee drop is bruising, not a break.
const IMPACT_JOINT = { lHand: 'lElbow', rHand: 'rElbow', lElbow: 'lElbow', rElbow: 'rElbow' };

/**
 * A part hits the floor at `speed` (m/s, downwards): the head takes it as a
 * blow (it can stun, drop, knock out); the rest as bruising, worse for
 * fragile bone and less in armour; a hard landing on a hand, elbow or knee
 * can break it. A man already out feels nothing more.
 */
function groundImpact(world, fighter, index, speed) {
  const spec = WORLD.impact;
  // Heard: a body come down on the floor (his hips meeting it), hurt or not: a dead man falls as loud as a live one.
  if (index === P.pelvis && world.ear) soundDown(world, fighter, 'fall', particleAt(fighter, index), speed);
  if (fighter.state === 'out' || speed <= spec.minSpeed) return;
  const name = PARTICLES[index];
  const gear = fighter.body.gear;
  const bone = Math.max(0.4, fighter.body.bone?.impact ?? fighter.body.boneDensity ?? 1);
  // On terrain, a man landing on his feet is hurt through his legs and spine (landOnFeet); anything
  // else hits as hard as it fell: the speed past `bodyFrom` (not the ordinary floor's), times `body`.
  const landing = world.arena.terrain ? WORLD.terrain.fall : null;
  if (landing && PARTICLE_INFO[index].foot) {
    landOnFeet(world, fighter, index, speed);
    return;
  }
  const through = landing ? speed - landing.bodyFrom : speed - spec.minSpeed;
  if (through <= 0) return;
  const scale = landing ? landing.body : 1;
  if (name === 'head') {
    const deltaV = through * spec.head * scale * (1 - (protectionAt(gear, 'head').blunt ?? 0));
    if (deltaV < 0.5) return;
    // Credit for what the floor does goes to whoever put him there.
    const event = { time: world.time, kind: 'impact', attacker: fighter.lastHitBy ?? fighter.lastWoundedBy ?? fighter.id, fighter: fighter.id, defender: fighter.id, target: 'head', speed, headDeltaV: deltaV, harmDeltaV: deltaV, effects: ['head hit the ground'], point: point(fighter.x, index) };
    world.events.push(event);
    applyHeadDamage(world, fighter, event);
    return;
  }
  const part = IMPACT_PART[name];
  if (!part) return;
  const bruise = (through * spec.body * scale * (1 - (protectionAt(gear, part).blunt ?? 0))) / bone;
  addDamage(fighter, part, bruise, false);
  const joint = IMPACT_JOINT[name];
  if (joint && !fighter.broken.has(joint) && speed > landingBreakSpeed(fighter)) {
    breakJoint(world, fighter, joint);
    world.events.push({ time: world.time, kind: 'impact', fighter: fighter.id, target: part, speed, effects: [`${name.slice(1).toLowerCase()} broken in the fall`], point: point(fighter.x, index) });
  }
}

/**
 * How much harder than the reference man's a landing at the same speed loads the limb it comes down on
 * (WORLD.impact.referenceKg): as the root of the mass behind it. The flesh and joints of a hand or a leg meeting the
 * floor give like a spring under the body coming down behind them, and a spring stopping a mass m from speed v
 * peaks at v √(k m) (Chiu & Robinovitch 1998, J Biomech 31: 1169: a fall on the outstretched hand as the body's
 * effective mass on the arm's stiffness). That effective mass is a share of the body's, the same share for every body, so
 * the ratio is his mass over the reference's. With all he wears: a harness comes down with him, and its fall is stopped
 * through the same arm. His bone's strength (body.js boneStrength) is by its section and mineral, not by the weight on it,
 * so nothing is counted twice. (The landing speed alone was the rule before: a 30 kg starving girl's arm was loaded as
 * a 75 kg man's, and an elbow broke in 9 of 16 falls from a hard shove and in all 16 from a gentle one: the night's
 * daughter, 2026-12-04. Now in none; the heaviest, 170-200 kg with their kit, land such falls whole but for the
 * exoskeleton's 202 kg, 1 in 16 from the hard shove.)
 */
function landingLoad(fighter) {
  return Math.sqrt(fighter.body.massKg / WORLD.impact.referenceKg);
}

/** The landing speed (m/s) past which a hand or an elbow coming down on the floor breaks the elbow: as his bone, less as the load behind it grows. */
export function landingBreakSpeed(fighter) {
  const bone = Math.max(0.4, fighter.body.bone?.impact ?? fighter.body.boneDensity ?? 1);
  return (WORLD.impact.fractureSpeed * bone) / landingLoad(fighter);
}

/**
 * A fall landed on the feet (terrain only; WORLD.terrain.fall): a landing past `safe` m/s hurts the legs
 * in proportion to the speed beyond it, may break an ankle (from `ankleFrom`, surely by `ankleTo`),
 * jars the spine past `compressFrom`, and throws him down from `stumble`.
 */
function landOnFeet(world, fighter, index, speed) {
  const spec = WORLD.terrain.fall;
  // A jump's landing is his legs' (landJump: jump.js jumpLanding), not a fall's as well.
  if (fighter.jump || (fighter.jumpLandedAt !== undefined && world.time - fighter.jumpLandedAt < WORLD.jump.land.grace)) return;
  // The man played lands as fast as his body comes down, not as a foot swung down onto the floor goes (or a joint's push on it).
  if (fighter.player) speed = Math.min(speed, Math.max(0, -fighter.v[P.pelvis * 3 + 1]) + spec.footOver);
  const through = speed - spec.safe;
  if (through <= 0) return;
  // A foot that comes down fast onto the next tread of a flight, or the one below a kerb, is a step and not a fall:
  // it lands hard only after a spell in the air (the drop of `airMin` s of falling).
  if (airSpell(world, fighter) < spec.airMin) return;
  const side = PARTICLE_INFO[index].side;
  const bone = Math.max(0.4, fighter.body.bone?.impact ?? fighter.body.boneDensity ?? 1);
  const gear = fighter.body.gear;
  // The first foot down starts the landing; the second, a moment later, is the same fall.
  const first = world.time - (fighter.landedAt ?? -Infinity) > spec.together;
  if (first) fighter.landedAt = world.time;
  // (Heard: a drop come down hard on his feet.)
  if (first && world.ear) soundDown(world, fighter, 'land', particleAt(fighter, index), speed);
  fighter.legDamage[side] += (spec.legs * through * (1 - (protectionAt(gear, `${side}Shank`).blunt ?? 0))) / bone;
  const effects = ['lands hard'];
  const joint = `${side}Knee`;
  // (The ankle by the load behind the landing, as an arm's: landingLoad. `ankleFrom` and `ankleTo` are the reference man's speeds.)
  const loaded = speed * landingLoad(fighter);
  if (first && loaded > spec.ankleFrom && !fighter.broken.has(joint) && world.random() < Math.min(1, (loaded - spec.ankleFrom) / (spec.ankleTo - spec.ankleFrom)) / bone) {
    breakJoint(world, fighter, joint);
    effects.push('ankle broken in the fall');
  }
  if (first && speed > spec.compressFrom) {
    const jar = ((speed - spec.compressFrom) * spec.compress * (1 - (protectionAt(gear, 'trunk').blunt ?? 0))) / bone;
    addDamage(fighter, 'trunk', jar, false);
    effects.push('spine jarred');
  }
  world.events.push({ time: world.time, kind: 'impact', fighter: fighter.id, target: 'legs', speed, effects, point: point(fighter.x, index) });
  if (first && speed > spec.stumble && fighter.state === 'up') {
    fighter.knock = [0, 0, 0];
    fall(world, fighter, 'lands hard');
  }
}

/**
 * The share of a strike's harm that reaches the defender: what his gear
 * stops of this kind of harm (blunt, for fists, feet, knees and elbows),
 * times what the attacker's own gear lets through (a padded glove less).
 */
export function harmShare(attacker, defender, spec, struckKey = 'trunk') {
  const kind = spec.damageType ?? 'blunt';
  const limb = spec.limb.endsWith('Hand') ? 'hand' : 'foot';
  // An open palm pushes more than it hurts (`harm`).
  return (1 - (protectionAt(defender.body.gear, struckKey)[kind] ?? 0)) * (attacker.body.gear.damageDealt[limb] ?? 1) * (spec.harm ?? 1);
}

/** Whether the attacker is outside the defender's field of view. */
function blindside(defender, attacker) {
  const facing = yawRotate([1, 0, 0], defender.yaw);
  const from = vec.sub(point(attacker.x, P.pelvis), point(defender.x, P.pelvis));
  const length = Math.hypot(from[0], from[2]) || 1e-6;
  return (facing[0] * from[0] + facing[2] * from[2]) / length < Math.cos(sightAngle(defender));
}

/** How far off his facing a man sees (rad): a head locked in a jousting helm sees only out of its slit; a hood's visor narrows it. */
export function sightAngle(fighter) {
  return fighter.body.gear.headLocked ? WORLD.headLock.sight : fighter.body.gear.sight ?? WORLD.blindsideAngle;
}

// ---- Props -------------------------------------------------------------------

/**
 * Whatever the fighter wears that comes off, comes off: thrown along the
 * blow with the head's new speed, or simply dropped when he goes down.
 */
function knockOff(world, fighter, event) {
  for (const prop of world.props ?? []) {
    if (prop.owner !== fighter.id || !prop.attached) continue;
    // A blow moves the head hard enough to send it flying, or a fall shakes it off.
    const gear = HEADGEAR[prop.kind] ?? HEADGEAR.headset;
    if (event ? (event.headDeltaV ?? 0) < gear.knock : !gear.falls) continue;
    launchProp(world, fighter, prop, event, event ? event.headDeltaV : 0, `${gear.label.toLowerCase()} knocked off`);
  }
}

/**
 * A blade across the top of the helmet: what is fixed there and can be cut
 * (`HEADGEAR[kind].cutFrom`, J of edge) comes away with the stroke. Only a
 * cut landing high on the head reaches the crest standing above it.
 */
function cutOffHeadgear(world, fighter, event, edgeJoules, contact) {
  const crown = fighter.x[P.head * 3 + 1];
  if (contact[1] < crown) return;
  for (const prop of world.props ?? []) {
    if (prop.owner !== fighter.id || !prop.attached) continue;
    const gear = HEADGEAR[prop.kind];
    if (!gear?.cutFrom || edgeJoules < gear.cutFrom) continue;
    launchProp(world, fighter, prop, event, WORLD.props.cutHeadDeltaV, `${gear.label.toLowerCase()} cut away`);
  }
}

/**
 * What a blow to the head does to the helmet on it (WORLD.helmetOff): the head is snapped along by `headDeltaV` and the
 * helmet slips on it by that times `caught` (more where the blow catches its rim, less on the crown, which drives it
 * down onto the head); `energy` (J) is the helmet's kinetic energy in that slip, `joules` what its hold takes up before it
 * lets go (its class's, over the dial `ease`). Null when nothing on his head can come off (none, a cap, a helm bolted on).
 */
export function helmetSlip(fighter, event) {
  const gear = fighter.body.gear;
  if (!gear.helmetHold || fighter.helmetOff || !event.point || !(event.headDeltaV > 0)) return null;
  const spec = WORLD.helmetOff;
  const off = vec.sub(event.point, point(fighter.x, P.head));
  const h = Math.max(-1, Math.min(1, off[1] / (vec.length(off) || 1)));
  const grip = spec.catch;
  const caught = grip.base + grip.rim * Math.exp(-(((h - grip.rimAt) / grip.rimWidth) ** 2)) - grip.seat * Math.max(0, h - grip.rimAt) + grip.lift * Math.max(0, -h);
  const energy = 0.5 * gear.helmet.mass * (event.headDeltaV * Math.max(0, caught)) ** 2;
  const joules = (spec.holds[gear.helmetHold] * (gear.helmet.mass / spec.refKg) ** spec.fit) / spec.ease;
  return { energy, joules: spec.ease > 0 ? joules : Infinity, hold: gear.helmetHold, h, caught };
}

/**
 * A blow that slips the helmet past what holds it on knocks it off (helmetSlip): it flies from his head as a prop
 * (`kind: 'helmet'`, with the look of it, `head`, for the views to draw), and for the rest of the fight he is bare-headed:
 * no helmet's mass on the head, nor its padding, curve, guard (blunt, cut, pierce, bullet), narrowed sight or closed face
 * (his inputs say `bareHead`, so a view built again draws him so).
 */
function knockHelmetOff(world, fighter, event) {
  const slip = helmetSlip(fighter, event);
  if (!slip) return;
  event.helmetSlip = slip.energy / slip.joules;
  if (slip.energy < slip.joules) return;
  const body = fighter.body;
  const inputs = body.inputs;
  const head = outfitOf(inputs).look.head;
  const name = (helmetNameOf(inputs) ?? 'helmet').toLowerCase();
  const bare = { ...inputs, outfit: { ...inputs.outfit, bareHead: true } };
  const now = gearTraits(bare);
  body.headEffectiveMass -= body.gear.helmet.mass;
  body.gear = { ...body.gear, protection: now.protection, helmet: now.helmet, helmetHold: null, sight: now.sight, headBulk: now.headBulk, helmFace: now.helmFace, gaps: now.gaps };
  body.inputs = bare;
  fighter.helmetOff = { time: world.time, hold: slip.hold, name };
  fighter.damageVersion += 1;
  const prop = { kind: 'helmet', owner: fighter.id, attached: true, head: { ...head }, radius: HELMET_PROP_RADIUS, x: point(fighter.x, P.head), v: [0, 0, 0], spin: [0, 0, 0], turn: [0, 0, 0], resting: false };
  (world.props ??= []).push(prop);
  event.effects.push(`${name} knocked off`);
  launchProp(world, fighter, prop, event, event.headDeltaV, `${name} knocked off`, { item: name, icon: HELMET_ICON, helmet: true, hold: slip.hold });
}

const HELMET_ICON = 'helmet';
// How high a helmet's middle (the head's, as it was worn) stands off the floor it lies on (m).
const HELMET_PROP_RADIUS = 0.05;

/** A prop leaves the head: along the blow (or simply dropped), spinning, with the event that did it. `told`: the event's item and icon, else the headgear's. */
function launchProp(world, fighter, prop, event, headDeltaV, effect, told = null) {
  const gear = HEADGEAR[prop.kind] ?? HEADGEAR.headset;
  const spec = WORLD.props;
  const head = point(fighter.x, P.head);
  prop.attached = false;
  prop.x = vec.add(head, [0, fighter.body.lengths.headRadius * 0.6, 0]);
  const headVelocity = point(fighter.v, P.head);
  if (event) {
    const along = vec.scale(event.normal, -1);
    const speed = spec.flyBase + spec.flySpeedPerHeadDeltaV * headDeltaV;
    prop.v = vec.add(vec.add(headVelocity, vec.scale(along, speed)), [0, spec.flyUp, 0]);
  } else prop.v = vec.add(headVelocity, [0, 0.4, 0]);
  const random = world.random;
  prop.spin = [0, 1, 2].map(() => (random() < 0.5 ? -1 : 1) * (spec.spinMin + random() * spec.spinRange));
  world.events.push({ time: world.time, kind: 'accessory', fighter: fighter.id, item: prop.kind, icon: gear.icon, ...told, effects: [effect] });
}

/** Worn props ride on the head; free ones fly, tumble, bounce and settle. */
function moveProps(world, dt) {
  const spec = WORLD.props;
  for (const prop of world.props ?? []) {
    if (prop.attached) {
      prop.x = point(world.fighters[prop.owner].x, P.head);
      continue;
    }
    if (prop.resting) continue;
    prop.v[1] -= WORLD.gravity * dt;
    prop.x = vec.add(prop.x, vec.scale(prop.v, dt));
    prop.turn = vec.add(prop.turn, vec.scale(prop.spin, dt));
    const propFloor = (prop.radius ?? spec.radius) + floorUnder(world.arena, prop.x[2], prop.x[0], prop.x[1]);
    if (prop.x[1] < propFloor) {
      prop.x[1] = propFloor;
      prop.v = [prop.v[0] * spec.slide, -prop.v[1] * spec.restitution, prop.v[2] * spec.slide];
      prop.spin = vec.scale(prop.spin, spec.slide);
      if (Math.abs(prop.v[1]) < 0.4 && Math.hypot(prop.v[0], prop.v[2]) < 0.15) {
        prop.resting = true;
        // Flat on the floor, the way it fell.
        prop.turn = [0, prop.turn[1], 0];
      }
    }
    const { halfX, halfZ, drop } = world.arena;
    for (const [axis, half, far] of [[0, halfX + 0.3, halfX + 0.3], [2, halfZ + 0.3, drop ? drop.to : halfZ + 0.3]]) {
      if (prop.x[axis] > far || prop.x[axis] < -half) {
        prop.x[axis] = prop.x[axis] > 0 ? far : -half;
        prop.v[axis] *= -spec.restitution;
      }
    }
  }
}

// ---- Contact --------------------------------------------------------------

/** Capsules a glove can hit or a body can lean on. */
export function capsules(fighter) {
  // They depend only on the body (and what has been cut off it): built once, then shared by every contact test.
  const cut = fighter.severedCapsules?.size ?? 0;
  if (fighter.capsuleCache?.body === fighter.body && fighter.capsuleCache.cut === cut) return fighter.capsuleCache.list;
  const list = buildCapsules(fighter).filter((capsule) => !fighter.severedCapsules?.has(capsule.key));
  fighter.capsuleCache = { body: fighter.body, cut, list, byKey: Object.fromEntries(list.map((capsule) => [capsule.key, capsule])), shoulders: undefined, bladeList: undefined };
  return list;
}

/**
 * The parts a weapon can meet: his capsules and his neck. The neck stands between the trunk's capsule (which stops at the
 * collarbones, so it does not cover the chin) and the head's ball (centred at the head, ~9 cm round it): on a man of 1.70 m
 * some 10 cm of it lie in neither, and a blade swept level through it, or coming down across it into the shoulder (the
 * line of the kesa cut, over the side of the neck), met nothing. So he was beheaded only by a blow on the underside of the
 * ball (jointAt), and his head came off once in hundreds of cuts. A real neck is a column ~11-12 cm across (a man's neck
 * girth ~38 cm, ANSUR II; its section here, BLADES.neckCut, neckSection) from the root of the neck to under the skull, and
 * the blows of the swordsmen who took heads fell on it (the kaishakunin's cut at the nape, the headsman's between the
 * vertebrae; the kesa cut down the side of the neck). It is the head's part (struck there, he is struck on the head: its
 * health, its bleeding, what his kit has at the throat), and a cut across it is at the neck (jointAt). A weapon only: a
 * fist, an arrow or a ball goes on finding the head and the trunk as before.
 */
function bladeCapsules(fighter) {
  const list = capsules(fighter);
  const cache = fighter.capsuleCache;
  if (cache.bladeList) return cache.bladeList;
  const head = cache.byKey.head;
  cache.bladeList = head ? [...list, { key: 'head', contact: 'neck', neck: true, a: P.neck, b: P.head, radius: neckRadius(fighter.body) }] : list;
  return cache.bladeList;
}

/** The radius of his neck as a round column (m): its section's area (neckSection's muscle, fat, viscera and vertebra) as a circle. */
function neckRadius(body) {
  const neck = BLADES.neckCut;
  const head = body.segments.head;
  const heightM = body.inputs.heightCm / 100;
  const length = neck.length * heightM;
  const area = (head.tissue.muscle * neck.muscle) / 1060 / length + (head.tissue.fat * neck.fat) / 900 / length + (neck.viscera + neck.bone) * (heightM / 1.75) ** 2;
  return Math.min(body.lengths.headRadius * 0.8, Math.sqrt(area / Math.PI));
}

function buildCapsules(fighter) {
  const segments = fighter.body.segments;
  return STRUCK.map((key) => {
    if (key === 'head') return { key, a: P.head, b: P.head, radius: fighter.body.lengths.headRadius };
    const segment = SEGMENTS[key];
    if (key === 'trunk') {
      // The chest is wider than it is deep; a round capsule as wide as the
      // chest would stick out in front of the face. Use the depth, and stop
      // the top cap at the collarbones so it cannot cover the chin.
      const radius = segments.trunk.skinRadius * 0.78;
      return { key, a: P[segment.from], b: P[segment.to], radius, bLength: 1 - (radius * 0.9) / segments.trunk.length };
    }
    return { key, a: P[segment.from], b: P[segment.to], radius: segments[key].skinRadius, leg: /Thigh|Shank/.test(key) };
  });
}

/** World end points of a capsule (the trunk's top end sits below the neck). */
export function capsuleEnds(fighter, capsule) {
  const a = point(fighter.x, capsule.a);
  const b = point(fighter.x, capsule.b);
  return [a, capsule.bLength ? vec.lerp(a, b, capsule.bLength) : b];
}

/** How far the point (px, py, pz) is from the segment a to b (in numbers rather than vectors: asked of every near pair, every substep). */
function gapToSegment(px, py, pz, ax, ay, az, bx, by, bz) {
  const abx = bx - ax;
  const aby = by - ay;
  const abz = bz - az;
  const lengthSquared = abx * abx + aby * aby + abz * abz;
  const t = lengthSquared < 1e-12 ? 0 : Math.max(0, Math.min(1, ((px - ax) * abx + (py - ay) * aby + (pz - az) * abz) / lengthSquared));
  const dx = ax + abx * t - px;
  const dy = ay + aby * t - py;
  const dz = az + abz * t - pz;
  return Math.sqrt(dx * dx + dy * dy + dz * dz);
}

function collideFighters(world, h, time, substep = 0) {
  const fighters = world.fighters;
  if (fighters.length > WORLD.tiers.full) {
    collideCrowd(world, time, substep);
    return;
  }
  // Two bodies whose hips are further apart than a kick and a body can
  // span cannot touch: skip them. In a crowd most pairs are like that.
  const hips = fighters.map((fighter) => point(fighter.x, P.pelvis));
  for (const fighter of fighters) fighter.reachBound = reachBound(fighter);
  // A weapon reaching past what a body can (a lance's point, ~2.8 m out) widens the range by as much:
  // otherwise its point could never meet a man before he was inside it.
  const beyond = fighters.map((fighter) => (fighter.weapon?.held ? Math.max(0, (fighter.reachBound ?? 0) - REACH_MARGIN - WORLD.bodyReach) : 0));
  const near = (a, b) => !fighters[a].dormant && !fighters[b].dormant && Math.hypot(hips[a][0] - hips[b][0], hips[a][2] - hips[b][2]) < WORLD.contactRange + beyond[a] + beyond[b];
  fighters.forEach((attacker, a) => {
    if (attacker.dormant) return;
    const limbs = strikers(attacker);
    fighters.forEach((defender, d) => {
      if (attacker === defender || !near(a, d)) return;
      // A man's blows meet his own side's men only when aimed at one (the player may strike anyone: control.js attackMark):
      // drilled men in a line cut past each other (a stroke going astray into the man beside him wounded more of a close
      // line than of the enemy: the user's call, 2026-11-23). Bodies still push.
      if (attacker.corner === defender.corner && attacker.punch?.target !== defender.id) return;
      for (const striker of limbs) collideStriker(world, attacker, defender, striker, time);
    });
  });
  for (let first = 0; first < fighters.length; first += 1) {
    for (let second = first + 1; second < fighters.length; second += 1) {
      if (!near(first, second)) continue;
      pushApart(world, fighters[first], fighters[second]);
      if (fighters[first].corner !== fighters[second].corner) clashBlades(world, fighters[first], fighters[second]);
    }
  }
}

// What collideCrowd works from, kept between substeps rather than rebuilt: each fighter's
// hips (x, z) and extra reach as the substep began, and the near fighters among its candidates.
let crowdHipX = new Float64Array(0);
let crowdHipZ = new Float64Array(0);
let crowdBeyond = new Float64Array(0);
const crowdNeighbours = [];
const contactGrid = floorGrid();

/** How far (m) the weapon he holds reaches past what a body can (a lance's point, ~2.8 m out), as his last reachBound has it. */
function beyondBody(fighter) {
  return fighter.weapon?.held ? Math.max(0, (fighter.reachBound ?? 0) - REACH_MARGIN - WORLD.bodyReach) : 0;
}

/**
 * A big fight's contacts: near pairs are found through a grid, in the same
 * order as the all-pairs test of a small one; a proxy (posed, not simulated)
 * touches nothing.
 */
function collideCrowd(world, time, substep) {
  const fighters = world.fighters;
  const count = fighters.length;
  if (crowdHipX.length < count) {
    crowdHipX = new Float64Array(count * 2);
    crowdHipZ = new Float64Array(count * 2);
    crowdBeyond = new Float64Array(count * 2);
  }
  const hipX = crowdHipX;
  const hipZ = crowdHipZ;
  const beyond = crowdBeyond;
  // (Only the bodies': a pose touches nothing, so nothing asks where its hips are or how far it reaches.)
  for (let at = 0; at < bodies.length; at += 1) {
    const index = bodyIndex[at];
    if (posed[index]) continue;
    const fighter = bodies[at];
    hipX[index] = fighter.x[P.pelvis * 3];
    hipZ[index] = fighter.x[P.pelvis * 3 + 2];
    fighter.reachBound = reachBound(fighter);
    // A weapon reaching past what a body can (a lance's point, ~2.8 m out) widens the range by as much:
    // otherwise its point could never meet a man before he was inside it.
    beyond[index] = beyondBody(fighter);
  }
  // Candidates once a step (the grid, its lookups and sorts were a tenth of
  // a big fight's step when made every substep); the exact range each substep.
  if (world.contactCache?.time !== world.time || world.contactCache.count !== count) {
    const grid = fillGrid(contactGrid, fighters, WORLD.contactRange + WORLD.contactMargin);
    // (Its lists kept and refilled: footDown reads them, the step after, as they were left.)
    const cache = (world.contactCache ??= { time: world.time, count, near: [] });
    cache.time = world.time;
    cache.count = count;
    cache.near.length = count;
    for (let index = 0; index < count; index += 1) {
      const list = (cache.near[index] ??= []);
      if (fighters[index].detail === 'proxy') list.length = 0;
      else gridNear(grid, index, list);
    }
  }
  const candidates = world.contactCache.near;
  // Two coarse fighters move only on their substeps: they are tested then.
  const stride = coarseStride(world);
  const coarseSubstep = substep % stride === stride - 1;
  // In a big fight a hand or blade not striking (guarding, hanging) is
  // tested on every other substep; the strike in flight on every one.
  const idleEvery = fightTier(world) >= 3 ? 2 : 1;
  for (let at = 0; at < bodies.length; at += 1) {
    const a = bodyIndex[at];
    const list = (crowdNeighbours[a] ??= []);
    list.length = 0;
    if (posed[a]) continue;
    const mine = candidates[a];
    const everyA = stepEvery[a];
    const steppingA = everyA !== 0 && substep % everyA === everyA - 1;
    // (Among the grid's candidates: a long weapon's extra reach counts out to contactMargin.)
    for (let k = 0; k < mine.length; k += 1) {
      const b = mine[k];
      if (posed[b]) continue;
      if (!((hipX[a] - hipX[b]) ** 2 + (hipZ[a] - hipZ[b]) ** 2 < (WORLD.contactRange + beyond[a] + beyond[b]) ** 2)) continue;
      // (On the substeps either of them moves: two coarse men's, an unseen pair's, every one with a man in full.)
      const everyB = stepEvery[b];
      if (coarseSubstep || steppingA || (everyB !== 0 && substep % everyB === everyB - 1)) list.push(b);
    }
  }
  for (let at = 0; at < bodies.length; at += 1) {
    const a = bodyIndex[at];
    const list = crowdNeighbours[a];
    if (!list.length) continue;
    const attacker = fighters[a];
    const limbs = strikers(attacker);
    // (An unseen man's on the substeps he moves on: one in two already, and not the even ones the others' are tested on.)
    const idleTested = attacker.detail === 'unseen' ? stepEvery[a] !== 0 && substep % stepEvery[a] === stepEvery[a] - 1 : substep % idleEvery === 0;
    for (let k = 0; k < list.length; k += 1) {
      const defender = fighters[list[k]];
      // (His own side's men only when aimed at: as above.)
      if (attacker.corner === defender.corner && attacker.punch?.target !== defender.id) continue;
      // With no strike in flight nothing of his is striking: on a substep the idle ones are not tested, none is.
      if (!idleTested && !attacker.punch) continue;
      for (let index = 0; index < limbs.length; index += 1) {
        const striker = limbs[index];
        // (Whether it strikes is asked only on the substeps it decides anything.)
        if (idleTested || strikingNow(attacker, striker)) collideStriker(world, attacker, defender, striker, time);
      }
    }
  }
  for (let at = 0; at < bodies.length; at += 1) {
    const a = bodyIndex[at];
    const list = crowdNeighbours[a];
    for (let k = 0; k < list.length; k += 1) {
      const b = list[k];
      if (b <= a) continue;
      pushApart(world, fighters[a], fighters[b]);
      if (fighters[a].corner !== fighters[b].corner) clashBlades(world, fighters[a], fighters[b]);
    }
  }
}

/** Whether a striker is the one a strike in flight is made with (a blade's own stroke, or the punch's limb). */
function strikingNow(attacker, striker) {
  return striker.weapon ? Boolean(strokeOf(attacker, striker.weapon)) : attacker.punch?.spec.limb === striker.key;
}

/** A striker with every field set (unset ones undefined), so all strikers share one shape. */
function strikerOf(key, a, b, radius, side, { weapon, haft = false, bash, shin, pa, pb, span } = {}) {
  return { key, weapon, haft, bash, shin, a, b, pa, pb, radius, side, span };
}

/** Whether a weapon has a haft that strikes (WORLD.haft): a shaft at least `shortest` long between the hand and the head. */
export function hasHaft(spec) {
  return !spec.rope && spec.strikeFrom < spec.length && spec.strikeFrom - WORLD.haft.from >= WORLD.haft.shortest;
}

/** How far along a weapon (m from the main hand) a weapon striker is touched at `s` (0..1) of it: its haft, or its head. */
function strikerDistance(striker, s) {
  const spec = striker.weapon.spec;
  if (striker.haft) return WORLD.haft.from + s * (spec.strikeFrom - WORLD.haft.from);
  // (Its striking span: the head to the tip, or the pommel behind the hand for a blow with the hilt, physics/arts.js strikeSpan.)
  const [from, to] = striker.span ?? [spec.strikeFrom, spec.length];
  return from + s * (to - from);
}

// The two hands as strikers, by fist radius (gloved or bare): nothing in them changes, so they are made once.
const handStrikerCache = new Map();
function handStrikers(fist) {
  let hands = handStrikerCache.get(fist);
  if (!hands) {
    hands = ['l', 'r'].map((side) => strikerOf(`${side}Hand`, P[`${side}Hand`], P[`${side}Hand`], fist, side));
    handStrikerCache.set(fist, hands);
  }
  return hands;
}

/**
 * What of the attacker can hit: both gloves always (they block and push),
 * and the limb of a strike in flight — an elbow or knee as a ball, a kick as
 * the shin from knee to foot.
 */
function strikers(fighter) {
  const fist = fistsOf(fighter.body).radius;
  const list = handStrikers(fist).slice();
  // A shield bash: the left hand's blow lands with the shield's face, a broad capsule up its middle.
  if (fighter.punch?.spec.bash && fighter.shield) {
    const shield = shieldDisc(fighter);
    const spec = fighter.shield.spec;
    const reach = (spec.shape ? spec.height / 2 : spec.radius) * 0.75;
    const face = vec.add(shield.centre, vec.scale(shield.normal, 0.02));
    list[0] = strikerOf('lHand', P.lHand, P.lHand, spec.shape ? spec.width * 0.4 : spec.radius * 0.75, 'l', { bash: true, pa: vec.sub(face, vec.scale(shield.up, reach)), pb: vec.add(face, vec.scale(shield.up, reach)) });
  }
  // Each blade in his hands (two blades: the off hand's too, `offWeapon`).
  for (const weapon of heldBlades(fighter)) {
    // (A whip's handle strikes nothing: its thong's tip does, in physics/whip.js.)
    if (weapon.spec.rope) continue;
    // The weapon, from where it starts to strike to its tip.
    const hand = P[`${weapon.main}Hand`];
    const key = weapon === fighter.weapon ? 'weapon' : 'offWeapon';
    const grip = point(fighter.x, hand);
    // (A blow with the hilt strikes with the pommel behind the hand: physics/arts.js strikeSpan.)
    const span = strikeSpan(weapon, strokeOf(fighter, weapon));
    const head = vec.add(grip, vec.scale(weapon.dir, span[0]));
    const end = span[1] === weapon.spec.length ? weapon.tip : vec.add(grip, vec.scale(weapon.dir, span[1]));
    // (The pommel is a knob of its own size, not the blade's: ART_MECHANICS.hilt.knob.)
    list.push(strikerOf(key, hand, hand, span[0] < 0 ? Math.max(weapon.spec.radius, hiltKnob()) : weapon.spec.radius, weapon.main, { weapon, pa: head, pb: end, span }));
    // Its haft, short of the head (WORLD.haft): a man inside the head meets the wood (not when the pommel is what strikes).
    if (hasHaft(weapon.spec) && span[0] > WORLD.haft.from) list.push(strikerOf(`${key}Haft`, hand, hand, Math.min(WORLD.haft.radius, weapon.spec.radius), weapon.main, { weapon, haft: true, pa: vec.add(grip, vec.scale(weapon.dir, WORLD.haft.from)), pb: head }));
  }
  const punch = fighter.punch;
  if (!punch || punch.t > punch.spec.extendUntil + 0.06) return list;
  const limb = punch.spec.limb;
  const side = limb[0];
  if (limb.endsWith('Elbow')) list.push(strikerOf(limb, P[limb], P[limb], 0.05, side));
  else if (limb.endsWith('Knee')) list.push(strikerOf(limb, P[limb], P[limb], 0.07, side));
  else if (limb.endsWith('Foot')) list.push(strikerOf(limb, P[`${side}Knee`], P[limb], 0.05, side, { shin: true }));
  return list;
}

// Two segments, p1 to q1 and p2 to q2, as twelve numbers: what segmentsGap reads.
const segmentPair = new Float64Array(12);

/** The end points of a capsule's axis (capsuleEnds' arithmetic) written into `into` at `at`. */
function writeCapsuleEnds(into, at, fighter, capsule) {
  const x = fighter.x;
  const aAt = capsule.a * 3;
  const bAt = capsule.b * 3;
  const ax = x[aAt];
  const ay = x[aAt + 1];
  const az = x[aAt + 2];
  into[at] = ax;
  into[at + 1] = ay;
  into[at + 2] = az;
  if (capsule.bLength) {
    const along = capsule.bLength;
    into[at + 3] = ax + (x[bAt] - ax) * along;
    into[at + 4] = ay + (x[bAt + 1] - ay) * along;
    into[at + 5] = az + (x[bAt + 2] - az) * along;
  } else {
    into[at + 3] = x[bAt];
    into[at + 4] = x[bAt + 1];
    into[at + 5] = x[bAt + 2];
  }
}

/**
 * The distance between the segments in `segmentPair`: the length of
 * closestBetween's onFirst minus onSecond, in numbers rather than vectors (a
 * crowd asks it of thousands of pairs a substep, nearly all of them clear).
 */
function segmentsGap() {
  const pair = segmentPair;
  const d1x = pair[3] - pair[0];
  const d1y = pair[4] - pair[1];
  const d1z = pair[5] - pair[2];
  const d2x = pair[9] - pair[6];
  const d2y = pair[10] - pair[7];
  const d2z = pair[11] - pair[8];
  const rx = pair[0] - pair[6];
  const ry = pair[1] - pair[7];
  const rz = pair[2] - pair[8];
  const a = d1x * d1x + d1y * d1y + d1z * d1z;
  const e = d2x * d2x + d2y * d2y + d2z * d2z;
  const f = d2x * rx + d2y * ry + d2z * rz;
  let s;
  let t;
  if (a < 1e-12 && e < 1e-12) {
    s = 0;
    t = 0;
  } else if (a < 1e-12) {
    s = 0;
    t = Math.max(0, Math.min(1, f / e));
  } else {
    const c = d1x * rx + d1y * ry + d1z * rz;
    if (e < 1e-12) {
      t = 0;
      s = Math.max(0, Math.min(1, -c / a));
    } else {
      const b = d1x * d2x + d1y * d2y + d1z * d2z;
      const denominator = a * e - b * b;
      s = denominator > 1e-12 ? Math.max(0, Math.min(1, (b * f - c * e) / denominator)) : 0;
      t = (b * s + f) / e;
      if (t < 0) {
        t = 0;
        s = Math.max(0, Math.min(1, -c / a));
      } else if (t > 1) {
        t = 1;
        s = Math.max(0, Math.min(1, (b - c) / a));
      }
    }
  }
  const ox = pair[0] + d1x * s - (pair[6] + d2x * t);
  const oy = pair[1] + d1y * s - (pair[7] + d2y * t);
  const oz = pair[2] + d1z * s - (pair[8] + d2z * t);
  return Math.sqrt(ox * ox + oy * oy + oz * oz);
}

/** Closest points between two segments: parameters s on the first, t on the second. */
export function closestBetween(p1, q1, p2, q2) {
  // (The segments' directions and offset in numbers: only the two closest points are made.)
  const d1x = q1[0] - p1[0];
  const d1y = q1[1] - p1[1];
  const d1z = q1[2] - p1[2];
  const d2x = q2[0] - p2[0];
  const d2y = q2[1] - p2[1];
  const d2z = q2[2] - p2[2];
  const rx = p1[0] - p2[0];
  const ry = p1[1] - p2[1];
  const rz = p1[2] - p2[2];
  const a = d1x * d1x + d1y * d1y + d1z * d1z;
  const e = d2x * d2x + d2y * d2y + d2z * d2z;
  const f = d2x * rx + d2y * ry + d2z * rz;
  let s;
  let t;
  if (a < 1e-12 && e < 1e-12) {
    s = 0;
    t = 0;
  } else if (a < 1e-12) {
    s = 0;
    t = clampShare(f / e);
  } else {
    const c = d1x * rx + d1y * ry + d1z * rz;
    if (e < 1e-12) {
      t = 0;
      s = clampShare(-c / a);
    } else {
      const b = d1x * d2x + d1y * d2y + d1z * d2z;
      const denominator = a * e - b * b;
      s = denominator > 1e-12 ? clampShare((b * f - c * e) / denominator) : 0;
      t = (b * s + f) / e;
      if (t < 0) {
        t = 0;
        s = clampShare(-c / a);
      } else if (t > 1) {
        t = 1;
        s = clampShare((b - c) / a);
      }
    }
  }
  return { s, t, onFirst: [p1[0] + d1x * s, p1[1] + d1y * s, p1[2] + d1z * s], onSecond: [p2[0] + d2x * t, p2[1] + d2y * t, p2[2] + d2z * t] };
}

function clampShare(value) {
  return Math.max(0, Math.min(1, value));
}

/**
 * How far from his hips anything of a fighter a strike can meet reaches:
 * his body, his shield, his blade. Taken once a substep, with room for the
 * pushes the substep's contacts can give him.
 */
function reachBound(fighter) {
  const hips = point(fighter.x, P.pelvis);
  const from = (at) => vec.length(vec.sub(at, hips));
  // His body as it lies now: its furthest particle, and the fattest capsule
  // round it (a standing man reaches far less than bodyReach allows).
  let furthest = 0;
  for (let index = 0; index < fighter.x.length / 3; index += 1) {
    const dx = fighter.x[index * 3] - hips[0];
    const dy = fighter.x[index * 3 + 1] - hips[1];
    const dz = fighter.x[index * 3 + 2] - hips[2];
    furthest = Math.max(furthest, dx * dx + dy * dy + dz * dz);
  }
  let fattest = 0;
  for (const capsule of capsules(fighter)) fattest = Math.max(fattest, capsule.radius);
  let bound = Math.min(WORLD.bodyReach, Math.sqrt(furthest) + fattest);
  if (fighter.shield && fighter.state !== 'out') {
    const disc = shieldDisc(fighter);
    bound = Math.max(bound, from(disc.centre) + disc.radius + 0.012);
  }
  if (fighter.state === 'up') {
    for (const weapon of heldBlades(fighter)) {
      const hilt = vec.add(point(fighter.x, P[`${weapon.main}Hand`]), vec.scale(weapon.dir, weapon.spec.strikeFrom));
      bound = Math.max(bound, Math.max(from(hilt), from(weapon.tip)) + weapon.spec.radius);
    }
  }
  return bound + REACH_MARGIN;
}

// m: what a defender can be pushed in one substep's contacts, and more.
const REACH_MARGIN = 0.1;

/** The contact key for a defender's blade met by a limb: `blade`, or `offBlade` for the off hand's. */
function bladeKeyOf(defender, weapon) {
  return weapon === defender.offWeapon ? 'offBlade' : 'blade';
}

/** Whether a contact key is with something held before the body (a shield or a blade), not the body. */
function guardKey(key) {
  return key.endsWith(':shield') || key.endsWith(':blade') || key.endsWith(':offBlade');
}

function collideStriker(world, attacker, defender, striker, time) {
  // A haft among his own side's men is carried past them (over a shoulder, between files): the ranks are not drawn man by man.
  if (striker.haft && attacker.corner === defender.corner) return;
  const from = striker.pa;
  const to = striker.pb;
  // Out of reach of all of him, shield and blade too (most pairs in a
  // crowd): nothing to test, only contacts to forget, as below.
  if (defender.reachBound !== undefined) {
    const ends = attacker.x;
    const aAt = striker.a * 3;
    const bAt = striker.b * 3;
    const hipsAt = P.pelvis * 3;
    const gap = gapToSegment(
      defender.x[hipsAt], defender.x[hipsAt + 1], defender.x[hipsAt + 2],
      from ? from[0] : ends[aAt], from ? from[1] : ends[aAt + 1], from ? from[2] : ends[aAt + 2],
      to ? to[0] : ends[bAt], to ? to[1] : ends[bAt + 1], to ? to[2] : ends[bAt + 2],
    );
    if (gap - striker.radius > defender.reachBound) {
      if (attacker.contacts.size) {
        const prefix = `${defender.id}:${striker.key}:`;
        if (defender.shield && defender.state !== 'out') attacker.contacts.delete(`${prefix}shield`);
        const shieldArm = attacker.shield && (striker.key === 'lHand' || striker.key === 'lForearm');
        if (!striker.weapon && !shieldArm && defender.state === 'up') for (const weapon of heldBlades(defender)) attacker.contacts.delete(`${prefix}${bladeKeyOf(defender, weapon)}`);
        for (const key of attacker.contacts) if (key.startsWith(prefix) && !guardKey(key)) attacker.contacts.delete(key);
      }
      return;
    }
  }
  const sa = from ?? point(attacker.x, striker.a);
  const sb = to ?? point(attacker.x, striker.b);
  // Whether he has any contact with this limb to forget: the keys are only
  // built when he does (most tests touch nothing and remember nothing).
  const prefix = `${defender.id}:${striker.key}:`;
  let touching = false;
  for (const key of attacker.contacts) {
    if (key.startsWith(prefix)) {
      touching = true;
      break;
    }
  }
  // The stroke this striker is making (a blade's own, with two), if any.
  const stroke = striker.weapon ? strokeOf(attacker, striker.weapon) : attacker.punch?.spec.limb === striker.key ? attacker.punch : null;
  const striking = Boolean(stroke);
  // A haft not striking gives: the hands let the shaft slide and turn as a man comes onto it (a held
  // polearm is not braced against every touch), so it neither shoves him nor is jammed back into its holder.
  // So too once its blow is struck (or the stroke is spent): the weapon is drawn back, not leant on him.
  if (striker.haft && (!striking || stroke.landed || stroke.stopped || stroke.t > strikeLiveUntil(stroke.spec))) {
    if (touching) for (const key of attacker.contacts) if (key.startsWith(prefix) && !guardKey(key)) attacker.contacts.delete(key);
    return;
  }
  // A shield the strike has met: what lies behind its face is out of reach.
  let shadow = null;
  if (defender.shield && defender.state !== 'out') {
    const disc = shieldDisc(defender);
    const hit = shieldContact(sa, sb, disc, striker.radius + 0.012);
    const shieldKey = `${prefix}shield`;
    if (hit) {
      const away = hit.away;
      if (!attacker.contacts.has(shieldKey)) {
        attacker.contacts.add(shieldKey);
        registerShieldImpact(world, attacker, defender, striker, disc, hit, away);
      } else if (striking && stroke.drove && !stroke.stopped && vec.length(vec.sub(strikerVelocity(attacker, striker, hit.along), point(defender.v, P.lHand))) < WORLD.minImpactSpeed) {
        // A blow that drove on into a shield that gave is spent once it comes to rest on it.
        stroke.landed = true;
        stroke.stopped = true;
        if (stroke.t < stroke.spec.extendUntil) stroke.t = stroke.spec.extendUntil;
      }
      pressOnShield(attacker, defender, striker, hit, away, hit.depth);
      // A shield in the way takes the blow: nothing behind is touched. A blow
      // that glanced off its face goes on, round the rim if it was going there.
      if (!striking || stroke.stopped) return;
      shadow = disc;
    } else if (touching) attacker.contacts.delete(shieldKey);
  }
  // The hand and forearm in a shield's grip are behind it: a blade meets the shield.
  const shieldArm = attacker.shield && (striker.key === 'lHand' || striker.key === 'lForearm');
  if (!striker.weapon && !shieldArm && defender.state === 'up') {
    // A blade in the way (either of two): a fist, shin, elbow or knee that comes on meets its edge.
    for (const weapon of heldBlades(defender)) {
      const hilt = vec.add(point(defender.x, P[`${weapon.main}Hand`]), vec.scale(weapon.dir, weapon.spec.strikeFrom));
      const closest = closestBetween(sa, sb, hilt, weapon.tip);
      const offset = vec.sub(closest.onFirst, closest.onSecond);
      const distance = vec.length(offset);
      const bladeKey = `${prefix}${bladeKeyOf(defender, weapon)}`;
      if (distance < striker.radius + weapon.spec.radius) {
        const away = distance > 1e-6 ? vec.scale(offset, 1 / distance) : yawRotate([-1, 0, 0], defender.yaw);
        if (!attacker.contacts.has(bladeKey)) {
          attacker.contacts.add(bladeKey);
          registerBladeBlock(world, attacker, defender, striker, closest, away, weapon);
        }
        const push = Math.min(striker.radius + weapon.spec.radius - distance, WORLD.contactStep);
        for (const index of new Set([striker.a, striker.b])) for (let axis = 0; axis < 3; axis += 1) attacker.x[index * 3 + axis] += away[axis] * push;
        return;
      }
      if (touching) attacker.contacts.delete(bladeKey);
    }
  }
  // Nowhere near him: no part of his body can be touched (a crowd is mostly
  // this). Forget any contact with him, so the next real one counts.
  const hips = point(defender.x, P.pelvis);
  if (gapToSegment(hips[0], hips[1], hips[2], sa[0], sa[1], sa[2], sb[0], sb[1], sb[2]) > WORLD.bodyReach + striker.radius) {
    if (touching) {
      for (const key of attacker.contacts) if (key.startsWith(prefix) && !guardKey(key)) attacker.contacts.delete(key);
    }
    return;
  }
  // One push out of the body per substep, however many parts it touches
  // (a long weapon can lie across several at once).
  let pushBudget = WORLD.contactStep;
  // The striker as a ball round its middle: a part further than both
  // half-lengths and the reach from it cannot be touched (the closest test skipped).
  const middleX = (sa[0] + sb[0]) / 2;
  const middleY = (sa[1] + sb[1]) / 2;
  const middleZ = (sa[2] + sb[2]) / 2;
  const strikerHalf = vec.length(vec.sub(sb, sa)) / 2;
  for (const capsule of striker.weapon ? bladeCapsules(defender) : capsules(defender)) {
    // Kicks and weapons hit legs and bodies; gloves only collide above the waist.
    if (!striker.shin && capsule.leg && !striking) continue;
    const reach = capsule.radius + striker.radius;
    // Whether the part is clear is worked in numbers; the vectors are made only for one in reach.
    const pair = segmentPair;
    pair[0] = sa[0];
    pair[1] = sa[1];
    pair[2] = sa[2];
    pair[3] = sb[0];
    pair[4] = sb[1];
    pair[5] = sb[2];
    writeCapsuleEnds(pair, 6, defender, capsule);
    const offsetX = (pair[6] + pair[9]) / 2 - middleX;
    const offsetY = (pair[7] + pair[10]) / 2 - middleY;
    const offsetZ = (pair[8] + pair[11]) / 2 - middleZ;
    const apart = Math.sqrt(offsetX * offsetX + offsetY * offsetY + offsetZ * offsetZ);
    const lengthX = pair[9] - pair[6];
    const lengthY = pair[10] - pair[7];
    const lengthZ = pair[11] - pair[8];
    const out = apart - strikerHalf - Math.sqrt(lengthX * lengthX + lengthY * lengthY + lengthZ * lengthZ) / 2 >= reach;
    if ((out ? Infinity : segmentsGap()) >= reach) {
      if (touching) {
        const contactKey = `${prefix}${capsule.contact ?? capsule.key}`;
        attacker.contacts.delete(contactKey);
        attacker.contacts.delete(`${contactKey}:through`);
      }
      continue;
    }
    const [a, b] = capsuleEnds(defender, capsule);
    const closest = closestBetween(sa, sb, a, b);
    closest.t *= capsule.bLength ?? 1;
    const offset = vec.sub(closest.onFirst, closest.onSecond);
    const distance = vec.length(offset);
    // Past a shield's rim the blow finds him; through its face it does not.
    if (shadow && behindShield(closest.onFirst, shadow)) continue;
    // A blade come onto the hand that holds a sword meets the sword's guard first where the guard reaches it (physics/hilt.js
    // guardShelters): the clash finds it there (clashWeapons), not the fingers.
    if (striker.weapon && hiltShelters(defender, capsule, closest.t, sa, sb, striker.radius)) continue;
    const contactKey = `${prefix}${capsule.contact ?? capsule.key}`;
    const normal = distance > 1e-9 ? vec.scale(offset, 1 / distance) : [0, 1, 0];
    if (!attacker.contacts.has(contactKey)) {
      attacker.contacts.add(contactKey);
      if (striker.weapon) {
        const landed = registerWeaponImpact(world, attacker, defender, striker, closest, capsule, normal, time);
        if (landed) attacker.contacts.add(`${contactKey}:through`);
        // Touching him before the blow is struck (its windup), or too slowly to count yet (a point laid on
        // him as the drive begins): not a blow, so not remembered as one, and tested again while it stays.
        else if (landed === null) attacker.contacts.delete(contactKey);
      } else registerImpact(world, attacker, defender, striker, closest, capsule, normal, time);
    }
    // A blade that went through is not held back by what it cut.
    if (attacker.contacts.has(`${contactKey}:through`)) continue;
    // A sumo push: while the palms are on his trunk, the legs keep driving.
    const pushing = attacker.punch?.spec.shove && !striker.weapon && striker.key.endsWith('Hand') && attacker.punch.t <= attacker.punch.spec.extendUntil + 0.1;
    if (pushing && capsule.key === 'trunk') drive(world, attacker, defender, vec.scale(normal, -1), attacker.punch.spec.shove);
    // Separate them, sharing the push by inverse mass; a limb that starts a
    // strike already inside a body is eased out over a few substeps, not
    // thrown clear in one.
    const penetration = Math.min(reach - distance, pushBudget);
    pushBudget -= penetration;
    if (penetration <= 0) continue;
    const shares = [
      [attacker, striker.a, striker.a === striker.b ? 1 : 1 - closest.s, 1],
      [attacker, striker.b, striker.a === striker.b ? 0 : closest.s, 1],
      [defender, capsule.a, capsule.a === capsule.b ? 1 : 1 - closest.t, -1],
      [defender, capsule.b, capsule.a === capsule.b ? 0 : closest.t, -1],
    ].filter(([, , share]) => share > 0);
    const total = shares.reduce((sum, [fighter, index, share]) => sum + fighter.invMass[index] * share, 0);
    // (Only once the stroke has landed: its blow reckoned, the weapon carried on into him by the rest of the stroke. A
    // weapon held against him with no stroke going, or a point laid on him before its drive, parts them as bodies do.)
    const struck = Boolean(striker.weapon && attacker.punch?.landed);
    for (const [fighter, index, share, sign] of shares) {
      const amount = (penetration * fighter.invMass[index] * share) / total;
      for (let axis = 0; axis < 3; axis += 1) {
        fighter.x[index * 3 + axis] += sign * normal[axis] * amount;
        // A weapon resting in a body is held off it at the hand, far from
        // where it touches: move the hand without making that a speed, or
        // the push repeated each substep winds the arm up into a fling.
        // Nor, once the stroke has landed (`struck`), the man it is carried on into: the blow's momentum was his once, at the
        // impact (registerWeaponImpact, pushBack), and the club or haft going on after it is kept out of him, not struck
        // again each substep. (Made a speed, the push
        // repeated 240 times a second drove a man a kanabo had dropped into the floor at 10-17 m/s, faster than the club
        // itself was going: his shoulders and hands hit the ground at a fall's three times, "hand broken in the fall".)
        if (striker.weapon && (fighter === attacker || struck)) fighter.prev[index * 3 + axis] += sign * normal[axis] * amount;
      }
    }
  }
}

/**
 * Bodies meet: trunks, shoulders and heads cannot overlap. The push is shared
 * by inverse mass, so a heavy fighter moves a light one; and a charge that
 * arrives fast hands its momentum over in a collision. The body is its trunk
 * (pelvis to collarbones, as deep as the chest) and the breadth of its
 * shoulders (joint to joint, as thick as the deltoid over them): a man
 * running between two men standing a shoulder's width apart meets both on
 * his shoulders, where the trunk alone (a third of that breadth) slipped
 * through untouched. Whichever of them touch, a pair's bodies are one crash
 * (at the deepest touch): a shoulder and a chest meeting together are not two.
 */
const PUSH_PAIRS = [['trunk', 'trunk'], ['head', 'head'], ['head', 'trunk'], ['trunk', 'head'], ['shoulders', 'trunk'], ['trunk', 'shoulders'], ['shoulders', 'shoulders']];
const BODY_PARTS = new Set(['trunk', 'shoulders']);
// An animal small enough to run under a man's trunk (a style's `bite.low`) meets
// his legs: its trunk and head are kept out of his thighs and shins (pushed apart only; no crash is reckoned there).
const UNDER_LEGS = ['lThigh', 'rThigh', 'lShank', 'rShank'];
const UNDER_LEG_PAIRS = ['trunk', 'head'].flatMap((part) => UNDER_LEGS.flatMap((leg) => [[part, leg], [leg, part]]));
const UNDER_LEG_KEYS = new Set(UNDER_LEGS);
// Asked of every pair pushed apart, every substep: kept on the fighter, for the style it was read for (a style changes with a weapon).
function runsUnder(fighter) {
  if (fighter.underStyle !== fighter.style) {
    fighter.underStyle = fighter.style;
    fighter.runsUnder = Boolean(STYLES[fighter.style]?.bite?.low);
  }
  return fighter.runsUnder;
}
const PUSH_AND_LEG_PAIRS = [...PUSH_PAIRS, ...UNDER_LEG_PAIRS];
const UNDER_LEG_EASE = 1.5;

/** A small animal's charge that runs into a man's legs ends there: it takes hold of him (a clinch, grappling.js clinchGrip). */
function leapOn(world, animal, man) {
  if (!animal.rush || !runsUnder(animal) || animal.clinch || animal.state !== 'up' || !hostile(animal, man)) return;
  animal.rush = null;
  perform(world, animal, 'clinch');
}

/** The breadth of a man's shoulders as a capsule, joint to joint, as thick as the deltoid over them (kept with his capsules). */
function shoulderCapsule(fighter) {
  const cache = fighter.capsuleCache;
  cache.shoulders ??= { key: 'shoulders', a: P.lShoulder, b: P.rShoulder, radius: fighter.body.segments.lUpperArm.skinRadius };
  return cache.shoulders;
}

function pushApart(world, first, second) {
  capsules(first);
  capsules(second);
  const firstCapsules = first.capsuleCache.byKey;
  const secondCapsules = second.capsuleCache.byKey;
  let body = null;
  // One of them just back from a pose (chooseDetail), which touched no one: the overlap it was left in is undone as a
  // placement (prev moved with x), not turned into a speed. Two trunks 0.2 m into each other, put apart in one substep, met
  // at 30 m/s and knocked each other cold.
  const placed = first.unposedAt === world.steps || second.unposedAt === world.steps;
  const pairs = runsUnder(first) || runsUnder(second) ? PUSH_AND_LEG_PAIRS : PUSH_PAIRS;
  for (const [firstKey, secondKey] of pairs) {
    const one = firstKey === 'shoulders' ? shoulderCapsule(first) : firstCapsules[firstKey];
    const two = secondKey === 'shoulders' ? shoulderCapsule(second) : secondCapsules[secondKey];
    // A part cut off no longer meets anything.
    if (!one || !two) continue;
    // Clear of each other is told in numbers; the vectors are made only for parts that touch.
    writeCapsuleEnds(segmentPair, 0, first, one);
    writeCapsuleEnds(segmentPair, 6, second, two);
    const distance = segmentsGap();
    // A head meets another in whatever it wears (a great helm is a can well wider than the head).
    const reach = one.radius * (firstKey === 'head' ? first.body.gear.headBulk ?? 1 : 1) + two.radius * (secondKey === 'head' ? second.body.gear.headBulk ?? 1 : 1);
    if (distance >= reach || distance < 1e-9) continue;
    if (placed) {
      if (first.unposedAt === world.steps) first.poseOverlapAt = world.steps;
      if (second.unposedAt === world.steps) second.poseOverlapAt = world.steps;
    }
    const [a1, b1] = capsuleEnds(first, one);
    const [a2, b2] = capsuleEnds(second, two);
    const closest = closestBetween(a1, b1, a2, b2);
    const offset = vec.sub(closest.onFirst, closest.onSecond);
    const normal = vec.scale(offset, 1 / distance);
    // Body against body (trunk or shoulders, the trunk's mass either way): the deepest touch is the crash, after the loop.
    if (BODY_PARTS.has(firstKey) && BODY_PARTS.has(secondKey)) {
      if (!body || reach - distance > body.depth) body = { depth: reach - distance, normal };
    } else if (!UNDER_LEG_KEYS.has(firstKey) && !UNDER_LEG_KEYS.has(secondKey)) crashBodies(world, first, second, firstKey, secondKey, normal);
    else leapOn(world, UNDER_LEG_KEYS.has(firstKey) ? second : first, UNDER_LEG_KEYS.has(firstKey) ? first : second);
    const shares = [
      [first, one.a, one.a === one.b ? 1 : 1 - closest.s, 1], [first, one.b, one.a === one.b ? 0 : closest.s, 1],
      [second, two.a, two.a === two.b ? 1 : 1 - closest.t, -1], [second, two.b, two.a === two.b ? 0 : closest.t, -1],
    ].filter(([, , share]) => share > 0);
    const total = shares.reduce((sum, [fighter, index, share]) => sum + fighter.invMass[index] * share, 0);
    // (A small body against a leg is eased out, no faster than UNDER_LEG_EASE m/s: put out of a deep overlap in one substep it would fly.)
    const depth = UNDER_LEG_KEYS.has(firstKey) || UNDER_LEG_KEYS.has(secondKey) ? Math.min(reach - distance, UNDER_LEG_EASE * world.lastDt / WORLD.substeps) : reach - distance;
    for (const [fighter, index, share, sign] of shares) {
      const amount = (depth * fighter.invMass[index] * share) / total;
      for (let axis = 0; axis < 3; axis += 1) {
        fighter.x[index * 3 + axis] += sign * normal[axis] * amount;
        if (placed) fighter.prev[index * 3 + axis] += sign * normal[axis] * amount;
      }
    }
  }
  if (body) {
    crashBodies(world, first, second, 'trunk', 'trunk', body.normal);
    // (Kept for the step's press: physics/press.js.)
    recordContact(world, first, second, body.normal, body.depth);
  }
  // A shield held in front is what a body running into the man meets first.
  crashIntoShield(world, first, second);
  crashIntoShield(world, second, first);
  // A man on his feet walking into one on the floor.
  trodOver(world, first, second);
  trodOver(world, second, first);
}

const TROD_LEGS = [['lShank', P.lKnee, P.lFoot], ['rShank', P.rKnee, P.rFoot], ['lThigh', P.lHip, P.lKnee], ['rThigh', P.rHip, P.rKnee]];
const TROD_BODY = ['trunk', 'head'];


/**
 * A man on his feet whose leg runs into one on the floor (WORLD.trod): the leg, with `legDrive` of his weight behind it, meets
 * the body there at the speed they close (a collision of the two, `restitution`); the man on the floor holds by the grip of his
 * weight on the ground (WORLD.crash.brace). Past that hold he is shoved, and one on his knees shoved `flatFrom` m/s or more is
 * knocked flat; the leg stopped by `tripFrom` m/s or more (a heavy man on the floor, or one run into) trips the walker over him.
 * Reckoned in a small fight (WORLD.tiers.full fighters or fewer) and, in a big one, only where the player is one of the two.
 */
function trodOver(world, walker, lying) {
  const spec = WORLD.trod;
  if (walker.state !== 'up' || walker.crawling || walker.mount || walker.air || !lyingLow(lying) || lying.mount) return;
  if (world.fighters.length > WORLD.tiers.full && !walker.player && !lying.player) return;
  if (runsUnder(walker) || runsUnder(lying)) return;
  const key = `trod:${walker.id}:${lying.id}`;
  world.bumps ??= new Map();
  if (world.time - (world.bumps.get(key) ?? -Infinity) < WORLD.crash.cooldown) return;
  const legs = walker.capsuleCache.byKey;
  const body = lying.capsuleCache.byKey;
  for (const [legKey, top, bottom] of TROD_LEGS) {
    const leg = legs[legKey];
    if (!leg) continue;
    for (const partKey of TROD_BODY) {
      const part = body[partKey];
      if (!part) continue;
      const [a1, b1] = capsuleEnds(walker, leg);
      const [a2, b2] = capsuleEnds(lying, part);
      const closest = closestBetween(a1, b1, a2, b2);
      const offset = vec.sub(closest.onSecond, closest.onFirst);
      const distance = vec.length(offset);
      if (distance >= leg.radius + part.radius || distance < 1e-9) continue;
      // (Level: what the leg drives into him along the ground.)
      const along = [offset[0], 0, offset[2]];
      const flat = vec.length(along);
      if (flat < 1e-6) continue;
      const direction = vec.scale(along, 1 / flat);
      const legVelocity = vec.lerp(point(walker.v, top), point(walker.v, bottom), closest.s);
      const closing = vec.dot(vec.sub(legVelocity, crashVelocity(lying, 'trunk')), direction);
      if (closing < spec.from) continue;
      world.bumps.set(key, world.time);
      const legMass = walker.body.limbKg[`${legKey[0]}Leg`] + spec.legDrive * walker.body.massKg;
      const floorMass = lying.body.massKg;
      const exchanged = ((legMass * floorMass) / (legMass + floorMass)) * closing * (1 + spec.restitution);
      const hold = WORLD.crash.brace.grip * floorMass * WORLD.gravity * WORLD.crash.brace.seconds;
      // Held, he is as a wall to the leg: it is stopped against him as far as his hold goes.
      const onLeg = exchanged > hold ? exchanged : Math.min(legMass * closing * (1 + spec.restitution), hold);
      const shoved = Math.max(0, exchanged - hold);
      const shovedSpeed = shoved / floorMass;
      const legStopped = onLeg / legMass;
      if (shoved > 0) world.pendingImpulses.push({ fighter: lying, shares: TRUNK_PARTICLES.map((index) => [index, 1]), direction, impulse: shoved });
      world.pendingImpulses.push({ fighter: walker, shares: [[bottom, 1], [top, 0.5]], direction: vec.scale(direction, -1), impulse: onLeg });
      const effects = [];
      if (lying.crawling && lying.state === 'up' && shovedSpeed >= spec.flatFrom) {
        fall(world, lying, 'knocked flat by a man walking into him');
        effects.push('knocked flat');
      }
      if (legStopped >= spec.tripFrom) {
        fall(world, walker, 'tripped over a man on the floor');
        effects.push('tripped');
      }
      world.events.push({ time: world.time, kind: 'trod', attacker: walker.id, defender: lying.id, speed: closing, impulse: onLeg, shoved: shovedSpeed, legStopped, point: closest.onSecond, effects: effects.length ? effects : ['walks into a man on the floor'] });
      return;
    }
  }
}

// ---- Crashes: bodies meeting ---------------------------------------------------
//
// Two bodies meeting (a man's trunk or head against another's, a horse's
// barrel, neck or head against a man or another horse) are two effective
// masses at a closing speed, whatever they are (WORLD.crash). Each part brings
// what is braced behind it standing, as a blow's struck part does, and the
// whole of the body as far as the body is going into the contact: a running
// man's weight is behind his shoulder, a galloping horse's and its rider's
// behind its chest. The impulse is the reduced mass times the closing speed
// (and the rebound), the energy taken up half the reduced mass times the speed
// squared; each is hurt as a blow hurts, by the speed change the impulse gives
// its own part (the lighter takes more, the heavier hits harder), through its
// armour. The same exchange between the bodies' whole masses moves them.

/** A body's velocity as a whole (the mean of its particles, weighted by their masses). */
export function wholeVelocity(fighter) {
  const sum = [0, 0, 0];
  let total = 0;
  fighter.body.masses.forEach((kg, index) => {
    for (let axis = 0; axis < 3; axis += 1) sum[axis] += fighter.v[index * 3 + axis] * kg;
    total += kg;
  });
  return vec.scale(sum, 1 / total);
}

/** The impulse (N·s) and the energy (J) a meeting of masses `a` and `b` (kg) at `closing` (m/s) takes up. */
export function crashOf(a, b, closing, restitution = WORLD.crash.restitution) {
  const reduced = (a * b) / (a + b);
  return { reduced, impulse: reduced * closing * (1 + restitution), energy: 0.5 * reduced * closing * closing };
}

/**
 * The mass (kg) a part brings to a crash: `local`, what is braced behind it
 * standing, and as far as the rest of the body goes into the contact (its speed
 * towards it, against the closing speed) up to `whole`. A body lying on the
 * ground (`supported`) has the ground behind every part of it.
 */
export function crashMass(local, whole, intoSpeed, closing, supported = false) {
  const into = supported ? 1 : closing > 1e-6 ? Math.max(0, Math.min(1, intoSpeed / closing)) : 0;
  return local + into * Math.max(0, whole - local);
}

/**
 * Whether a part of a man down is lying on the floor, the ground behind it: his head, or his trunk
 * from hips to shoulders, within `crash.lying` m of resting on it. A man still on his way down (a
 * moment after he was knocked off his feet) has nothing behind him but his own weight.
 */
export function lyingOnFloor(fighter, key) {
  if (fighter.state === 'up') return false;
  const indices = key === 'head' ? [P.head] : TRUNK_PARTICLES;
  return indices.every((index) => {
    const [x, y, z] = [fighter.x[index * 3], fighter.x[index * 3 + 1], fighter.x[index * 3 + 2]];
    return y - floorUnder(fighter.arena, z, x, y) < fighter.radius[index] + WORLD.crash.lying;
  });
}

/** What a part (trunk, head, a limb) of a fighter brings to a crash: its standing mass, his whole, his motion. */
export function fighterParty(fighter, key) {
  const kg = fighter.mount ? seatMass(fighter) : fighter.body.massKg;
  return { local: struckMassOf(fighter, { key }), whole: WORLD.balance.massShare * kg, velocity: wholeVelocity(fighter), supported: lyingOnFloor(fighter, key) };
}

/**
 * Two parties (`{ local, whole, velocity, supported }`) meeting at `closing`
 * m/s, `toward` the unit vector from the first to the second: the mass each
 * brings, the impulse and energy of the crash, and the impulse between their
 * whole masses that moves them (`motion`, with `bounce`: two men push each
 * other with the engine's usual knockback, WORLD.transferRestitution).
 */
export function crashBetween(first, second, toward, closing, bounce = WORLD.crash.restitution) {
  const into = (party, direction) => Math.max(0, vec.dot(party.velocity, direction));
  const massFirst = crashMass(first.local, first.whole, into(first, toward), closing, first.supported);
  const massSecond = crashMass(second.local, second.whole, into(second, vec.scale(toward, -1)), closing, second.supported);
  return { massFirst, massSecond, ...crashOf(massFirst, massSecond, closing), motion: crashOf(first.whole, second.whole, closing, bounce).impulse };
}

/**
 * A crash's toll on one fighter's part `key`: the speed change the impulse gives
 * the part, through his armour, as a blow's (the head's brain strain and
 * knockout, the trunk's wind, ribs and trauma, a leg's giving). `source` is the fighter who did it, if any (a
 * horse's rider), `hard` how much worse the other's hard armour makes it.
 * Tissue takes a shove unharmed: the energy of the closing speed beyond
 * `crash.tolerance` is what hurts (the impulse is scaled by the root of it).
 * `braced`: he went into it ready (crashBraced), so it does not take his wind.
 * `by`: the striking side's surface ({ body, key, soft }, crashGive; by default a trunk as his own, the general case of two
 * bodies meeting), `face` its radius (m; none, a broad one): a hoof or a horse's knee is a narrow, hard face on the bone
 * under it, as a mace's head is (bluntConsequences: contactStress, bendShare). `reduced` (kg): the two masses' reduced mass
 * in this crash (by default the impulse's, over the closing speed and its rebound).
 */
export function crashHarm(world, victim, key, { impulse: whole, mass, closing, energy: all, point: at, normal, source = null, hard = 1, braced = false, by = null, face = null, reduced = null }) {
  const tolerance = WORLD.crash.tolerance;
  if (victim.state === 'out' || closing <= tolerance) return null;
  const beyond = 1 - (tolerance / closing) ** 2;
  // Met ready (`braced`: moving into it, facing it), it is taken on the shoulder and forearms, drawn out (WORLD.crash.ready).
  const ready = braced ? WORLD.crash.ready : null;
  const impulse = whole * Math.sqrt(beyond) * (ready?.share ?? 1);
  const energy = all * beyond * (ready?.share ?? 1);
  const body = victim.body;
  // (Drawn out by what gives on both sides of the contact: crashSeconds.)
  const meeting = reduced ?? whole / (closing * (1 + WORLD.crash.restitution));
  const striker = by ?? { body, key: 'trunk' };
  const seconds = Math.hypot(crashGive(body, key, meeting), crashGive(striker.body, striker.key, meeting, striker.soft));
  const peakForce = ((Math.PI / 2) * impulse) / (seconds * (ready?.stretch ?? 1));
  const harm = (1 - (protectionAt(body.gear, key).blunt ?? 0)) * hard;
  const event = { time: world.time, kind: 'crash', attacker: source?.id, defender: victim.id, target: key, speed: closing, impulse, energy, force: peakForce, headDeltaV: 0, effects: [], point: at, normal, harm };
  if (source) victim.lastHitBy = source.id;
  // (The head's speed change is the impulse over the mass behind it in this crash, not over its own: a head carried by a charging body is not whipped.)
  const turn = key === 'head' ? (WORLD.crash.rotation * body.headEffectiveMass) / mass : WORLD.crash.rotation;
  bluntConsequences(world, source, victim, { key }, event, { impulse, struckMass: mass, peakForce, harm, blocked: false, rotation: turn, side: 'r', push: true, braced, face });
  world.events.push(event);
  return event;
}

/**
 * How long one side of a crash gives (s), its part `key` of `body` (none: a part that is no man's, a horse's), in a crash of
 * `reduced` kg reduced mass. A trunk (`soft`), the chest wall springing in over a few centimetres: WORLD.crash.contactSeconds
 * is two trunks meeting, each giving half the compliance (× √½), whatever the masses (the chest's give is set by its own
 * damping, Kroell's pendulums). A part with its bone under the skin (a head, a limb, a horse's knee or hoof) is a spring:
 * bone meeting bone through skin as a bare fist's knuckles meet a skull (WORLD.fists.bare, half the compliance each side),
 * its contact longer as the root of the mass it has to stop (π √(m / k)), from the bare cross's (`boneMass`). Either drawn
 * out by the flesh over it on this body (physics/blunt.js bluntPart `stretch`). The two sides are springs in series: the
 * contact's time is the root of the sum of their squares (crashHarm). So a chest meeting a chest is as it always was, and a
 * horse's knee on a shin, bone on bone, is three times shorter than its breast on the man's chest: what breaks the leg.
 */
export function crashGive(body, key, reduced, soft = key === 'trunk') {
  const spec = WORLD.crash;
  const own = soft ? spec.contactSeconds : WORLD.fists.bare.contactSeconds * Math.sqrt(Math.max(1e-3, reduced) / spec.boneMass);
  return own * Math.SQRT1_2 * (body ? bluntPart(body, key).stretch : 1);
}

/** How much worse a crash is for what runs into hard armour (a blunt protection of `blunt`, 0..1): 1 plus `crash.hard` per unit of it. */
export function crashHardness(blunt) {
  return 1 + WORLD.crash.hard * (blunt ?? 0);
}

/** The velocity of a fighter's trunk or head. */
function partVelocity(fighter, key) {
  if (key === 'head') return point(fighter.v, P.head);
  const kg = TRUNK_PARTICLES.reduce((sum, index) => sum + fighter.body.masses[index], 0);
  return vec.scale(TRUNK_PARTICLES.reduce((sum, index) => vec.add(sum, vec.scale(point(fighter.v, index), fighter.body.masses[index])), [0, 0, 0]), 1 / kg);
}

/**
 * A part's velocity as the crashes already met this substep leave it: its own, and the speed change each
 * crash queued for the body (pushCrash) over the mass the crash moved (WORLD.balance.massShare of him). The
 * crashes of one substep are taken one after another, each from where the last left the bodies, so a man
 * running into three at once shares his momentum among them rather than handing each the whole of it.
 */
function crashVelocity(fighter, key) {
  const own = partVelocity(fighter, key);
  return fighter.crashDv ? vec.add(own, fighter.crashDv) : own;
}

/** A crash's momentum for a body, queued for the end of the substep (deliverImpulse), and its speed change counted at once for the next crash (crashVelocity). */
export function pushCrash(world, impulse) {
  const fighter = impulse.fighter;
  world.pendingImpulses.push(impulse);
  const kg = WORLD.balance.massShare * (fighter.mount ? seatMass(fighter) : fighter.body.massKg);
  if (!fighter.crashDv) {
    fighter.crashDv = [0, 0, 0];
    (world.crashQueued ??= []).push(fighter);
  }
  for (let axis = 0; axis < 3; axis += 1) fighter.crashDv[axis] += (impulse.direction[axis] * impulse.impulse) / kg;
}

/**
 * The speed change (m/s) a man standing can hold against a body crash pushing him along `direction` with his
 * feet, beyond what his mass takes: the most the ground gives a planted sole sideways is its grip times his
 * weight (WORLD.crash.brace `grip`), for as long as the crash is shoving him (`seconds`; on a set shield,
 * `shieldSeconds`, the board and the arm behind it giving under the blow). Met front-on he leans into it
 * off his back foot; from the side or behind only `sideOn` of that. Nothing in his feet to brace with: off
 * them, in the saddle, running (one foot in the air), or in a blow (his legs are driving it). Already knocked
 * moving, his feet are busy catching that: the more of what puts him over he carries (WORLD.balance.speed),
 * the less is left. Soft footing (mired) grips less.
 */
export function groundBrace(fighter, direction, set = false) {
  if (fighter.state !== 'up' || fighter.mount || fighter.air || fighter.jump || fighter.crawling || fighter.rush) return 0;
  if (Object.values(fighter.feet).some((foot) => foot.lifted) || striding(fighter)) return 0;
  if (fighter.punch && fighter.punch.t <= fighter.punch.spec.extendUntil) return 0;
  const spec = WORLD.crash.brace;
  const facing = yawRotate([1, 0, 0], fighter.yaw);
  const front = Math.max(0, -(facing[0] * direction[0] + facing[2] * direction[2]));
  const lean = spec.sideOn + (1 - spec.sideOn) * front;
  const spent = Math.max(0, 1 - Math.hypot(fighter.knock[0], fighter.knock[2]) / WORLD.balance.speed);
  // On a slope his grip holds his own weight's pull along it too: a shove down the hill is held the less (physics/press.js slopeHold).
  const level = Math.hypot(direction[0], direction[2]);
  const slope = level > 1e-6 ? slopeHold(fighter, direction[0] / level, direction[2] / level) : 1;
  // (Set for horse, the lunge's long base and bent front knee give under it over longer: WORLD.mount.setPoint `hold`.)
  const seconds = Math.max(set ? spec.shieldSeconds : spec.seconds, fighter.brace?.set ? WORLD.mount.setPoint.hold : 0);
  return spec.grip * (fighter.mired?.footing ?? 1) * WORLD.gravity * seconds * lean * spent * slope;
}

/**
 * What a man standing holds against a charge (m/s): his brace (groundBrace) less the charger's drive. The charger's feet
 * are on the same ground for the same shove, driving him on with the same grip on his own weight, and that drive moves
 * the man he hits by the ratio of their weights. A heavier man's charge overpowers the brace of a lighter one; a
 * lighter man's charge is held, in part, by a heavier one's feet.
 */
function braceAgainstCharge(fighter, direction, charger) {
  const spec = WORLD.crash.brace;
  // (Down a slope his weight's pull along it drives him on with his feet, sin θ of it: up one, it holds him back.)
  const level = Math.hypot(direction[0], direction[2]);
  const fallen = level > 1e-6 ? slopeFall(charger, direction[0] / level, direction[2] / level) : 0;
  const drive = (spec.grip * (charger.mired?.footing ?? 1) + fallen) * WORLD.gravity * spec.seconds * (charger.body.massKg / fighter.body.massKg);
  return Math.max(0, groundBrace(fighter, direction) - drive);
}

/** How fast a fighter's part (trunk or head) is going into a contact that pushes him along `direction` (m/s; none standing or backing off). */
function speedInto(fighter, part, direction) {
  return Math.max(0, -vec.dot(partVelocity(fighter, part), direction));
}

/**
 * Whether a man meets a crash ready for it: on his feet, going into it himself (his part carries at
 * least half the closing speed towards the other) with the other in front of him (not backing into
 * him). He leads with his shoulder, braced, as a charge does: the crash bruises him by the speed
 * change it gives his part (his whole running weight behind it, crashMass), but it does not knock the
 * wind out of him; the man it runs into, caught standing, takes it on a slack belly.
 */
export function crashBraced(fighter, part, direction, closing, other) {
  if (fighter.state !== 'up' || speedInto(fighter, part, direction) < 0.5 * closing) return false;
  const facing = yawRotate([1, 0, 0], fighter.yaw);
  const from = vec.sub(point(other.x, P.pelvis), point(fighter.x, P.pelvis));
  return facing[0] * from[0] + facing[2] * from[2] > 0;
}

/**
 * Two fighters' parts (trunk or head) meeting, `normal` pointing from the second to the first: the
 * general crash. Both are hurt by it. A man charging (`rush`) leads with his head and shoulders:
 * what they meet a chest with is the body behind them, hurt at that first touch at its speed;
 * the charge lands when the trunks meet (the push, as it has always been), meant as he is to be
 * moving: the part of the impulse that only cancels his own run is braking, not a knock. Two men
 * that only run into each other are hurt, and their trunks hand over momentum as a charge's do (the
 * whole masses' exchange, WORLD.transferRestitution): the lighter is driven back, the heavier slows by
 * his share, and what only checks a man's own run is no knock to him either. A pair is one meeting
 * every `crash.cooldown` s.
 */
function crashBodies(world, first, second, partFirst, partSecond, normal) {
  const spec = WORLD.crash;
  const leads = (fighter) => Boolean(fighter.rush && !fighter.rush.hit);
  const leading = partFirst === 'head' && partSecond === 'trunk' && leads(first) ? first : partSecond === 'head' && partFirst === 'trunk' && leads(second) ? second : null;
  const firstKey = leading === first ? 'trunk' : partFirst;
  const secondKey = leading === second ? 'trunk' : partSecond;
  const bodies = firstKey === 'trunk' && secondKey === 'trunk';
  const charger = leading ?? (bodies ? (leads(first) ? first : leads(second) ? second : null) : null);
  // Normal points from second to first; closing speed is how fast they meet (as each is moving after the crashes
  // already taken this substep: crashVelocity).
  const closing = vec.dot(vec.sub(crashVelocity(second, secondKey), crashVelocity(first, firstKey)), normal);
  // (A head whips about on its neck: only a head that is really driven into another body is a crash.)
  if (closing < (bodies ? spec.from : spec.fromHead) || (leading && leading.rush.struck?.has((leading === first ? second : first).id))) return;
  const key = `${Math.min(first.id, second.id)}:${Math.max(first.id, second.id)}:${firstKey}${secondKey}`;
  world.bumps ??= new Map();
  if (!charger && world.time - (world.bumps.get(key) ?? -Infinity) < spec.cooldown) return;
  world.bumps.set(key, world.time);
  const pushing = charger && !leading;
  if (pushing) {
    charger.rush.hit = true;
    charger.rush.t = Math.max(charger.rush.t, charger.rush.duration - 0.15);
  }
  const crash = crashBetween(fighterParty(first, firstKey), fighterParty(second, secondKey), vec.scale(normal, -1), closing, WORLD.transferRestitution);
  const struck = charger === first ? second : first;
  const at = point(struck.x, P.neck);
  if (pushing) {
    const everywhere = (part) => (part === 'head' ? [[P.head, 1]] : TRUNK_PARTICLES.map((index) => [index, 1]));
    // The charger goes in braced by his own run; the man he hits by what his feet can hold against the ground, less the
    // charger's own drive (braceAgainstCharge).
    const braced = (fighter, part, direction) => (fighter === charger ? Math.max(0, vec.dot(partVelocity(fighter, part), vec.scale(direction, -1))) : braceAgainstCharge(fighter, direction, charger));
    pushCrash(world, { fighter: first, shares: everywhere(firstKey), direction: normal, impulse: crash.motion, braced: braced(first, firstKey, normal) });
    pushCrash(world, { fighter: second, shares: everywhere(secondKey), direction: vec.scale(normal, -1), impulse: crash.motion, braced: braced(second, secondKey, vec.scale(normal, -1)) });
    world.events.push({ time: world.time, kind: 'collision', attacker: charger.id, defender: struck.id, punch: 'rush', target: 'trunk', speed: closing, impulse: crash.impulse, energy: crash.energy, force: 0, headDeltaV: 0, effects: [], point: at, normal });
  } else if (!charger) {
    world.events.push({ time: world.time, kind: 'bump', attacker: first.id, defender: second.id, speed: closing, impulse: crash.impulse, energy: crash.energy, effects: [] });
    if (bodies) {
      const trunk = TRUNK_PARTICLES.map((index) => [index, 1]);
      pushCrash(world, { fighter: first, shares: trunk, direction: normal, impulse: crash.motion, braced: speedInto(first, 'trunk', normal) + groundBrace(first, normal) });
      pushCrash(world, { fighter: second, shares: trunk, direction: vec.scale(normal, -1), impulse: crash.motion, braced: speedInto(second, 'trunk', vec.scale(normal, -1)) + groundBrace(second, vec.scale(normal, -1)) });
    }
  }
  // Heard: the bodies meeting, on the one run into (the charger's, or of two that ran together, the first).
  if (world.ear) {
    const other = struck === first ? second : first;
    const struckKey = struck === first ? firstKey : secondKey;
    const into = struck === first ? normal : vec.scale(normal, -1);
    soundHit(world, struck, other, struckKey, at, { energy: crash.energy, impulse: crash.impulse, striker: 'body', braced: crashBraced(struck, struckKey, into, closing, other) });
  }
  // The harm at the first touch on each man (a charge that has hurt a man at its head and shoulders does not hurt him again
  // when the trunks meet; a second man it meets in the same rush is hurt all the same).
  if (charger) {
    charger.rush.struck ??= new Set();
    if (charger.rush.struck.has(struck.id)) return;
    charger.rush.struck.add(struck.id);
  }
  // (Each against what of the other met him: a chest gives, a head is bone: crashGive.)
  const harmed = (victim, part, mass, direction, source, by) => crashHarm(world, victim, part, { impulse: crash.impulse, mass, closing, energy: crash.energy, point: at, normal: direction, source, hard: crashHardness(source.body.gear.protection.blunt), braced: crashBraced(victim, part, direction, closing, source), by: { body: source.body, key: by } });
  harmed(first, firstKey, crash.massFirst, normal, second, secondKey);
  harmed(second, secondKey, crash.massSecond, vec.scale(normal, -1), first, firstKey);
}

/** What a man's shield brings to a crash: the board, his arm behind it and part of him braced against it. */
export function shieldParty(bearer) {
  const body = bearer.body;
  const braced = bearer.shield.spec.mass + body.segments.lForearm.mass + body.segments.lUpperArm.mass + body.massKg * 0.3;
  return { local: braced, whole: WORLD.balance.massShare * (bearer.mount ? seatMass(bearer) : body.massKg), velocity: wholeVelocity(bearer), supported: false };
}

/**
 * What a crash into a man's shield did to him: the shield arm takes the blow (as a blow on the
 * shield does: blocked harm to the forearm, a share of it through to the chest, the arm giving if
 * the moment is more than it holds, the shield wrenched from his hand if it strains past what its
 * grip bears). `normal` points out from the shield towards what struck it.
 */
export function shieldHarm(world, bearer, { crash, closing, at, normal, offCentre, source }) {
  const body = bearer.body;
  const shield = bearer.shield;
  shieldArmTakes(bearer, crash.impulse, crash.massSecond);
  const event = crashHarm(world, bearer, 'trunk', { impulse: crash.impulse, mass: crash.massSecond, closing, energy: crash.energy, point: at, normal, source, hard: WORLD.blockedDamageShare }) ?? { effects: [] };
  event.effects.push('taken on the shield');
  shieldArmGives(world, bearer, at, vec.scale(normal, -1), crash.impulse, event);
  const hold = WORLD.shield.wrench * (shield.spec.hold ?? 1) * (body.motorForce[P.lHand] / WORLD.recoil.reference);
  shield.strain = (shield.strain ?? 0) + (crash.impulse * (1 + offCentre)) / hold;
  const armHarm = shield.spec.armHarm;
  if (shield.strain >= 1) dropShield(world, bearer, 'wrenched', vec.scale(normal, (-crash.impulse * 0.3) / shield.spec.mass));
  shieldArmBreaks(world, bearer, crash.impulse, armHarm, WORLD.crash.contactSeconds, event);
}

/** The shield arm's bruise from a blow on the board (its `armHarm` share of the speed change, as a blow blocked), by the arm it is on this body (bluntPart). */
function shieldArmTakes(bearer, impulse, braced) {
  addDamage(bearer, 'lForearm', (impulse / braced) * bearer.shield.spec.armHarm * bluntPart(bearer.body, 'lForearm').toll, true);
}

/**
 * The forearm behind a shield broken by a blow on the board: the board spreads the blow, and the arm bears `armHarm` (the
 * shield's, SHIELDS) of its peak force (the impulse over `seconds` of contact, through the arm's own flesh and what it wears);
 * past what this body's forearm bears (body.fracture), it breaks, as a forearm put up bare does, and the shield falls from it.
 */
function shieldArmBreaks(world, bearer, impulse, armHarm, seconds, event) {
  const body = bearer.body;
  if (bearer.broken.has('lElbow') || !body.fracture.Forearm) return;
  const load = (((Math.PI / 2) * impulse) / (seconds * bluntPart(body, 'lForearm').stretch)) * armHarm * (1 - (protectionAt(body.gear, 'lForearm').blunt ?? 0));
  if (load <= body.fracture.Forearm) return;
  breakJoint(world, bearer, 'lElbow', 'lForearm');
  event.effects.push('shield arm broken');
}

/**
 * A man's trunk against another's shield, which is what a body running into him meets first: if it
 * is running into it (`crash.from`), the board stops it (the two are eased apart, the lighter
 * further) and it is a crash with the shield arm and the man braced behind it (shieldHarm); a
 * charge is driven into the board and spent there. The momentum the bearer takes goes to him
 * through the shield arm, a charge's or a plain run-in's alike (a man running into a shield
 * drives its bearer back as he would drive the man without it).
 */
function crashIntoShield(world, mover, bearer) {
  if (!bearer.shield || bearer.state === 'out') return;
  // Level mode: a man left lying is no one charging a shield (stooping over a body to loot it must not knock the shield off).
  if (world.stage && mover.state === 'out') return;
  const disc = shieldDisc(bearer);
  const hit = shieldContact(point(mover.x, P.pelvis), point(mover.x, P.neck), disc, mover.body.segments.trunk.skinRadius);
  if (!hit) return;
  const away = flatOf(hit.away);
  const closing = vec.dot(vec.sub(wholeVelocity(bearer), partVelocity(mover, 'trunk')), away);
  if (closing < WORLD.crash.from) return;
  // The board stops him: eased apart along the way out, the heavier giving less.
  const m = mover.body.massKg;
  const b = bearer.body.massKg;
  for (const [fighter, sign, share] of [[mover, 1, b / (m + b)], [bearer, -1, m / (m + b)]]) {
    const move = Math.min(hit.depth, 0.05) * share * sign;
    for (let index = 0; index < fighter.x.length / 3; index += 1) {
      for (const axis of [0, 2]) {
        fighter.x[index * 3 + axis] += away[axis] * move;
        fighter.prev[index * 3 + axis] += away[axis] * move;
      }
    }
    fighter.root[0] += away[0] * move;
    fighter.root[1] += away[2] * move;
  }
  const charging = mover.rush && !mover.rush.hit;
  world.bumps ??= new Map();
  const key = `${mover.id}:${bearer.id}:shield`;
  if (!charging && world.time - (world.bumps.get(key) ?? -Infinity) < WORLD.crash.cooldown) return;
  // (Measured again as the crashes already met this substep leave the two: crashVelocity.)
  const bearerVelocity = bearer.crashDv ? vec.add(wholeVelocity(bearer), bearer.crashDv) : wholeVelocity(bearer);
  const met = vec.dot(vec.sub(bearerVelocity, crashVelocity(mover, 'trunk')), away);
  if (met < WORLD.crash.from) return;
  world.bumps.set(key, world.time);
  const crash = crashBetween(fighterParty(mover, 'trunk'), shieldParty(bearer), vec.scale(away, -1), met, WORLD.transferRestitution);
  if (charging) {
    mover.rush.hit = true;
    mover.rush.t = Math.max(mover.rush.t, mover.rush.duration - 0.15);
    world.events.push({ time: world.time, kind: 'collision', attacker: mover.id, defender: bearer.id, punch: 'rush', target: 'shield', speed: met, impulse: crash.impulse, energy: crash.energy, force: 0, headDeltaV: 0, effects: [], point: hit.point, normal: away });
  }
  // The momentum, a charge's or a man's running into the board alike: the mover checked (braced by his own run), the bearer
  // driven back through his shield arm, held by his feet as he can (groundBrace: the longer, the shield set).
  const set = bearer.defence?.name === 'shieldBlock' || bearer.shieldPose === 'wall';
  pushCrash(world, { fighter: mover, shares: TRUNK_PARTICLES.map((index) => [index, 1]), direction: away, impulse: crash.motion, braced: Math.max(0, vec.dot(partVelocity(mover, 'trunk'), vec.scale(away, -1))) + groundBrace(mover, away) });
  pushCrash(world, { fighter: bearer, shares: [[P.lHand, 1], [P.lElbow, 0.8], [P.lShoulder, 0.5], [P.neck, 0.3], [P.pelvis, 0.2]], direction: vec.scale(away, -1), impulse: crash.motion, braced: groundBrace(bearer, vec.scale(away, -1), set) });
  // Heard: a body against the board.
  if (world.ear) soundHit(world, bearer, mover, 'shield', hit.point, { energy: crash.energy, impulse: crash.impulse, striker: 'body', covering: shieldCovering(bearer.shield), braced: bearer.defence?.name === 'shieldBlock' });
  crashHarm(world, mover, 'trunk', { impulse: crash.impulse, mass: crash.massFirst, closing: met, energy: crash.energy, point: hit.point, normal: away, source: bearer, braced: crashBraced(mover, 'trunk', away, met, bearer) });
  shieldHarm(world, bearer, { crash, closing: met, at: hit.point, normal: away, offCentre: vec.length(vec.sub(hit.point, disc.centre)) / disc.radius, source: mover });
}

/** Which of the struck fighter's particles take the blow, and in what share. */
function struckParticles(defender, capsule, closest, contactPoint, push) {
  if (capsule.key === 'head') return [[P.head, 1]];
  if (capsule.key === 'trunk') {
    // A push moves the whole trunk; a strike, the trunk near where it landed.
    return TRUNK_PARTICLES.map((index) => {
      const distance = vec.length(vec.sub(point(defender.x, index), contactPoint));
      return [index, push ? 1 : Math.exp(-((distance / 0.22) ** 2))];
    });
  }
  const side = capsule.key[0];
  if (capsule.key.match(/Thigh|Shank/)) return [[capsule.a, 1 - closest.t], [capsule.b, closest.t], [P[`${side}Hip`], 0.25]];
  // A guard is braced against the head and shoulders: a blocked strike is
  // taken by the arm and the trunk behind it, not the forearm alone.
  return [[capsule.a, 1 - closest.t], [capsule.b, closest.t], [P[`${side}Shoulder`], 0.8], [P.neck, 0.5], [P.pelvis, 0.3]];
}

/**
 * A blow on a curved helmet (HELMETS `curve`) that is not square to it:
 * the bowl's surface tilts away from it, so it skids, and only part of its
 * closing speed goes in (`share`); and smooth steel lets the sideways part
 * slide where skin would grip, so it twists the head round less (`twist`,
 * on the blow's rotational factor). `square` is the cosine between the
 * blow and the surface normal: a blow square on lands in full. Off the head,
 * or bare-headed, nothing changes.
 */
function helmetGlance(defender, capsule, relative, closing) {
  const curve = surfaceCurve(defender, capsule.key);
  if (!(curve > 0)) return { share: 1, twist: 1 };
  const speed = vec.length(relative);
  const square = speed > 1e-6 ? Math.min(1, Math.max(0, closing / speed)) : 1;
  const off = curve * (1 - square);
  return { share: Math.max(0, 1 - WORLD.helmet.glance * off), twist: Math.max(0, 1 - WORLD.helmet.slide * off) };
}

/** How curved the hard surface a blow meets on this part is: his helmet on the head, a plate breastplate on the trunk. */
export function surfaceCurve(defender, key) {
  const gear = defender.body.gear;
  if (key === 'head') return gear.helmet?.curve ?? 0;
  if (key === 'trunk') return gear.breastplate ?? 0;
  return 0;
}

/** Of a blow along `dir` meeting a surface of this `curve` with outward `normal`, the share that goes in (the rest skids off). */
export function glanceShare(curve, dir, normal) {
  if (!(curve > 0)) return 1;
  const square = Math.min(1, Math.max(0, -vec.dot(dir, normal)));
  return Math.max(0, 1 - WORLD.helmet.glance * curve * (1 - square));
}

/** The mass a struck part brings to a collision: the part, and what is braced behind it. */
/**
 * The head's speed change for each unit of impulse on the neck `t` of the way up it (struckMassOf's rod: the trunk's mass at
 * its root, the head's at its top): what the rod's push and turn about their common centre give its top end.
 */
function neckHeadShare(body, t) {
  const trunk = body.massKg * 0.35;
  const head = body.headEffectiveMass;
  const whole = trunk + head;
  const centre = head / whole;
  const inertia = trunk * centre * centre + head * (1 - centre) * (1 - centre);
  return Math.max(0, 1 / whole + ((t - centre) * (1 - centre)) / inertia);
}

function struckMassOf(defender, capsule, t = 1) {
  const body = defender.body;
  // (His neck, bladeCapsules: a column between the head and the trunk, met `t` of the way up it. Struck there it moves both,
  // each by how near it is, as a light rod joining two masses: the head's effective mass at its top, the trunk's at its root.)
  if (capsule.neck) return 1 / ((1 - t) ** 2 / (body.massKg * 0.35) + t ** 2 / body.headEffectiveMass);
  if (capsule.key === 'head') return body.headEffectiveMass;
  if (capsule.key === 'trunk') return body.massKg * 0.35;
  if (/Thigh|Shank/.test(capsule.key)) return body.segments[capsule.key].mass + body.massKg * (capsule.key.includes('Thigh') ? 0.12 : 0.06);
  return body.segments[capsule.key].mass + body.segments.trunk.mass * 0.25;
}

/**
 * The mass a blow meets on a part (its own, `local`: struckMassOf), with the floor behind it: a man lying there (his head or
 * his trunk resting on it, lyingOnFloor) is caught between the blow and the ground, and what comes down on him is stopped by
 * the floor as well as by his part's mass (treadOn, crashMass's `supported`, the same for a crash). Of a blow whose line is
 * at `normal` (the struck surface's outward normal, towards the striker), the share along the vertical goes into the floor
 * and is stopped there: the effective mass along the blow is the part's over 1 - cos² of the angle (rigid along the
 * vertical, free across it), to as much of him as moves as one (WORLD.balance `massShare`: the flesh under him gives). A man
 * on his feet, on his hands and knees, or still falling has nothing behind him but his weight.
 */
export function backedMass(defender, capsule, normal, local) {
  if (defender.state === 'up' || !lyingOnFloor(defender, capsule.key === 'head' ? 'head' : 'trunk')) return local;
  const down = Math.max(0, normal[1]);
  return Math.max(local, Math.min(WORLD.balance.massShare * defender.body.massKg, local / Math.max(1e-6, 1 - down * down)));
}

function registerImpact(world, attacker, defender, striker, closest, capsule, normal, time) {
  const punch = attacker.punch;
  // A weapon move lands with the weapon, not the fist that holds it.
  if (!punch || punch.spec.path === 'blade' || punch.spec.limb !== striker.key || punch.landed || punch.t > punch.spec.extendUntil + 0.06) return;
  const spec = punch.spec;
  const strikeVelocity = vec.lerp(point(attacker.v, striker.a), point(attacker.v, striker.b), closest.s);
  const struckVelocity = vec.lerp(point(defender.v, capsule.a), point(defender.v, capsule.b), closest.t);
  const closing = -vec.dot(vec.sub(strikeVelocity, struckVelocity), normal);
  if (closing < WORLD.minImpactSpeed) return;
  punch.landed = true;
  const glance = helmetGlance(defender, capsule, vec.sub(strikeVelocity, struckVelocity), closing);

  const body = defender.body;
  const side = striker.side;
  const onLeg = /Thigh|Shank/.test(capsule.key);
  const checked = onLeg && defender.intent.check && capsule.key[0] === 'l';
  const blocked = BLOCKING.has(capsule.key) || checked;
  // Untrained hands put less of the body behind a blow.
  const technique = attacker.body.technique * (STYLES[attacker.style]?.technique ?? 1);
  const limbs = attacker.body.limbKg;
  // Heavy boots put weight behind a kick or a knee.
  const kicking = /Foot|Knee/.test(spec.limb);
  // A bash carries the shield's own weight in front of the arm and body.
  const shieldMass = striker.bash && attacker.shield ? attacker.shield.spec.mass : 0;
  const strikeMass = (((spec.mass.arm ?? 0) * limbs[`${side}Arm`] + (spec.mass.leg ?? 0) * limbs[`${side}Leg`] + (spec.mass.body ?? 0) * attacker.body.massKg) * technique * (punch.heavy ? WORLD.heavy.massFactor : 1) * (kicking ? attacker.body.gear.kick : 1) + shieldMass) * staggerShare(attacker, WORLD.stagger.harm) * (punch.weak ?? 1);
  // (The part's own mass, and with the floor behind it if he lies there: backedMass.)
  const partMass = struckMassOf(defender, capsule);
  const struckMass = backedMass(defender, capsule, normal, partMass);
  // A collision of two effective masses; flesh and padding make it largely
  // inelastic, so the impulse is the reduced mass times the closing speed.
  const reducedMass = (strikeMass * struckMass) / (strikeMass + struckMass);
  const impulse = reducedMass * closing * glance.share * (1 + WORLD.restitution);
  // Gloved strikes spread over the glove's contact time; kicks, knees and
  // elbows over the general one; bare fists over their own short one.
  const fists = fistsOf(attacker.body);
  const contactSeconds = spec.contactSeconds ?? (spec.limb.endsWith('Hand') ? fists.contactSeconds : WORLD.contactSeconds);
  // (Drawn out by what the blow meets there on this body, physics/blunt.js guardMeets: the flesh over the part, a forearm's
  // edge or its belly, the glove or the fist at its end; and by a helmet's padding or a rigid shell's, shellStretch.)
  const contactPoint = vec.add(closest.onSecond, vec.scale(normal, capsule.radius));
  const meets = bluntAt(defender, capsule, contactPoint, normal);
  const peakForce = ((Math.PI / 2) * impulse) / (contactSeconds * meets.stretch * shellStretch(body.gear, capsule.key, protectionAt(body.gear, capsule.key)));
  const event = {
    time: world.time, kind: blocked ? 'blocked' : 'landed', attacker: attacker.id, defender: defender.id,
    punch: punch.type, target: capsule.key, speed: closing, impulse, force: peakForce, headDeltaV: 0, effects: [],
    point: contactPoint, normal,
  };
  if (checked) event.effects.push('checked');
  if (glance.share < WORLD.helmet.glancedBelow) event.effects.push('glanced off the helmet');
  // Harm, apart from physics: what the defender wears takes some of it, and
  // a padded glove gives less. The impulse and the knockback are untouched.
  const harm = harmShare(attacker, defender, spec, capsule.key);
  event.harm = harm;
  // (Pressed into the floor, the part takes the whole impulse: its own speed change is the blow's harm.)
  bluntConsequences(world, attacker, defender, capsule, event, { impulse, struckMass: partMass, peakForce, harm, blocked, checked, rotation: spec.rotation * glance.twist, cuts: spec.cuts, cutForce: spec.limb.endsWith('Hand') ? fists.cutForce : Infinity, side, push: spec.push, face: spec.limb.endsWith('Hand') && !striker.bash ? fists.radius : null, meets });
  if (kicking) kickRebound(world, attacker, defender, capsule, spec, closest.s, closing * glance.share, strikeMass, struckMass, peakForce, meets, event);
  else if (!striker.bash) strikerRecoil(attacker, defender, capsule, spec.limb, closing * glance.share, strikeMass, struckMass, event);
  // (A fist breaks on what is hard: the peak force is already the higher on an elbow or a skull than in a belly, by the flesh
  // over each (bluntPart). It was 0.8 of the hand's load on any blocked blow.)
  if (spec.limb.endsWith('Hand') && !striker.bash && peakForce > attacker.body.fracture.hand * fists.handFracture && !attacker.injuries.some((injury) => injury.kind === 'hand' && injury.side === side)) {
    attacker.injuries.push({ kind: 'hand', side, time: world.time });
    event.effects.push(`${attacker.body.inputs.name}: broken hand`);
  }
  // A blow to the arm that holds a weapon jars the grip.
  if (BLOCKING.has(capsule.key)) for (const held of heldBlades(defender)) if (capsule.key.startsWith(held.main)) strainGrip(world, defender, impulse * BLADES.armHitShare, vec.scale(normal, -1), held);
  pushBack(world, attacker, defender, capsule, closest, contactPoint, normal, impulse, harm, blocked, spec, RECOIL[spec.limb.slice(1)].map(([part, share]) => [P[`${side}${part}`], share]), time, event);
  world.events.push(event);
  // Heard: the energy the collision took up (half the reduced mass times the closing speed squared, as a weapon's), on what it met.
  if (world.ear) soundHit(world, defender, attacker, capsule.key, contactPoint, { energy: 0.5 * reducedMass * (closing * glance.share) ** 2, impulse, striker: striker.bash ? 'shield' : limbStriker(spec.limb), deltaV: blocked ? 0 : impulse / partMass });
}

// The bone a striking part loads: a fist the forearm's, an elbow the upper arm's, a kick the shin's, a knee the thigh's.
const STRIKER_BONE = { Hand: 'Forearm', Elbow: 'UpperArm', Foot: 'Shank', Knee: 'Thigh' };

/**
 * The blow's toll on the limb that throws it. The same impulse stops the
 * striking part as moves the part struck; how hard it is stopped depends on
 * what it meets. Against a man of his own size that is what his limbs are
 * built for and costs nothing; against a much heavier body (a bigger,
 * denser part braced behind it) the limb is stopped harder than that, and
 * the excess (WORLD.strikerRecoil) wears its bone: a light man hammering a
 * giant can break his own hand or shin before he hurts him. Padding on the
 * limb (a glove, a greave) takes some of it; armour struck adds to it.
 */
function strikerRecoil(attacker, defender, capsule, limb, closing, strikeMass, struckMass, event) {
  const spec = WORLD.strikerRecoil;
  const bone = STRIKER_BONE[limb.slice(1)];
  if (!bone) return;
  const stopped = (mass) => (closing * (1 + WORLD.restitution) * mass) / (strikeMass + mass);
  const asOwnSize = struckMass * (attacker.body.massKg / defender.body.massKg);
  const excess = stopped(struckMass) - stopped(asOwnSize);
  if (excess <= 0) return;
  const key = `${limb[0]}${bone}`;
  const padded = limb.endsWith('Hand') && glovedFists(attacker.body.inputs) ? spec.gloved : 1 - (protectionAt(attacker.body.gear, key).blunt ?? 0);
  const hard = 1 + spec.armour * (protectionAt(defender.body.gear, capsule.key).blunt ?? 0);
  const deltaV = excess * spec.share * padded * hard;
  event.strikerDeltaV = deltaV;
  addDamage(attacker, key, deltaV, false);
}

/**
 * A kick's or a knee's toll on the leg that throws it (BLUNT.rebound): one rule for a teep into a belly, a roundhouse into an
 * elbow, a shin into a checking shin or a breastplate. The collision is two soft layers in series between two hard ones: his
 * own flesh where he lands (the shin's thin skin, the instep's tendons, the sole's fat pad, the kneecap's skin) and what he
 * meets (the struck part's flesh over its bone, bluntAt's `meets.depth`; none on rigid armour). The same force goes through
 * both, so each layer is pressed by as much as it gives (compliance, as BLUNT.give has it, by its depth): of the striking
 * part's stop, his own flesh takes his depth over the two together. A leg is made for, and conditioned by, the stop it
 * meets in a man's muscle (his own thigh's flesh: the low kick's target, the heavy bag's), and costs nothing there; what he
 * takes beyond that share (a forearm's edge, a shin, a skull, steel) is his part's hurt, at WORLD.strikerRecoil `share` and
 * through what his own kit has over the place he lands with (a greave, a boot: protectionAt along the shank). A shin is
 * bent by the force as a struck one is (bendShare, contactStress, his own fracture load), the struck bone's face pressed into
 * his flesh and his own: a broken shin only when what it meets is hard, bone or armour (a soft part spares it above). The foot's small bones are loaded through the ankle,
 * which gives: not bent as a long bone. A man of another size meets more or less mass behind the part (`struckMass`).
 */
function kickRebound(world, attacker, defender, capsule, spec, along, closing, strikeMass, struckMass, peakForce, meets, event) {
  const rule = BLUNT.rebound;
  const limb = spec.limb;
  const side = limb[0];
  const knee = limb.endsWith('Knee');
  const key = `${side}${knee ? 'Thigh' : 'Shank'}`;
  const body = attacker.body;
  // Where on his leg it lands: the foot (from ARMOUR_COVER.footFrom along knee to foot), the sole for a push kick; the shin.
  const atFoot = !knee && along >= ARMOUR_COVER.footFrom;
  const own = knee ? rule.kneecap : atFoot ? (spec.push ? rule.sole : rule.instep) : bluntFlesh(body, key);
  const at = knee ? 1 : Math.min(1, Math.max(0, along));
  // What he meets: the struck man's flesh there, or nothing that gives where rigid armour covers it.
  const struckCover = protectionAt(defender.body.gear, capsule.key);
  const rigid = ARMOUR_COVER.armour.includes(struckCover.stuff) && struckCover.stuff !== 'pad';
  // (A check meets him with the raised shin and knee, whichever of the leg's capsules the contact found.)
  const theirs = rigid ? 0 : event.effects.includes('checked') ? bluntFlesh(defender.body, `${capsule.key[0]}Shank`) : meets.depth;
  const conditioned = bluntFlesh(body, `${side}Thigh`);
  const share = own / Math.max(1e-6, own + theirs) - own / Math.max(1e-6, own + conditioned);
  if (share <= 0) return;
  const stopped = (closing * (1 + WORLD.restitution) * struckMass) / (strikeMass + struckMass);
  // His own kit where he lands: a greave on the shin, the shoe on the foot.
  const covered = 1 - (protectionAt(body.gear, `${side}Shank`, knee ? 0 : at).blunt ?? 0);
  const deltaV = stopped * share * WORLD.strikerRecoil.share * covered;
  event.strikerDeltaV = deltaV;
  event.strikerShare = share;
  addDamage(attacker, key, deltaV, false);
  // The leg's bruise, as a struck leg's (bluntConsequences): it weakens his kicking and his standing on it.
  attacker.legDamage[side] += deltaV * bluntPart(body, key).pad;
  if (atFoot || knee) return;
  // The shin bent by the force, by the struck man's bone rule: a broad face (as his rule takes a shin's), the peak through
  // both men's flesh in series (fleshStretch of the two depths together, against the struck flesh's alone that `peakForce` has).
  const through = fleshStretch(theirs) / fleshStretch(theirs + own);
  const bending = peakForce * through * covered * bendShare(body, key, null, own);
  if (bending > body.fracture.Shank && !attacker.broken.has(`${side}Knee`)) {
    breakJoint(world, attacker, `${side}Knee`, key);
    event.effects.push(`${body.inputs.name}: shin broken on the kick`);
  }
}

/**
 * What a blow meets where it lands on this man (physics/blunt.js guardMeets): on a forearm, by where along it (the fist or
 * the glove at its end, or the arm) and how it faces the blow (the ulna's edge or the muscle); elsewhere the part's own
 * flesh (bluntPart). `normal`: out of the part toward what struck it.
 */
function bluntAt(defender, capsule, contactPoint, normal) {
  const body = defender.body;
  if (body.segments[capsule.key]?.kind !== 'forearm') return bluntPart(body, capsule.key);
  const side = capsule.key[0];
  const arm = { elbow: point(defender.x, P[`${side}Elbow`]), hand: point(defender.x, P[`${side}Hand`]), shoulder: point(defender.x, P[`${side}Shoulder`]) };
  return guardMeets(body, capsule.key, contactPoint, normal, arm, glovedFists(body.inputs), WORLD.fists.gloved.contactSeconds / WORLD.fists.bare.contactSeconds, ARMOUR_COVER.handFrom);
}

/**
 * What a blunt blow does to the body, apart from the push: damage to the
 * part struck, the head shaken (knockdowns, knockouts), cuts opened, faces
 * and ribs broken, legs worn down; a checked kick hurts the kicker.
 */
function bluntConsequences(world, attacker, defender, capsule, event, { impulse, joules = Infinity, struckMass, peakForce, harm, brainHarm = harm, blocked, checked = false, rotation, cuts = false, cutForce = Infinity, side, push = false, concentration = 1, braced = false, crushing = 0, face = null, meets = null }) {
  const body = defender.body;
  const onLeg = /Thigh|Shank/.test(capsule.key);
  // The part's speed change (a guard's forearm takes a share of it), or what a weapon's hard head crushes under it
  // (`crushing`, BLADES.crushTrauma: a forearm put in the way of a hammer is no glove's guard), whichever is worse.
  const shaken = (impulse / struckMass) * harm;
  // This body's part under the blow (physics/blunt.js bluntPart): the flesh over the bone there, and how much of a blow's
  // harm the part takes on him (`toll`: his padding and his bone's toughness against the reference man's; a crushing head's
  // energy besides through the part's own size). Where on a forearm it landed, what it met there (`meets`, guardMeets).
  const part = meets ?? bluntPart(body, capsule.key);
  // The tissue's injury of it, by the stress of a striking face of radius `face` (m; WORLD.contactStress).
  const stressed = shaken * contactStress(face) * part.toll;
  const crushed = (crushing * part.toll) / part.size;
  // The bone under it is loaded by the blow's peak force, pressed in as the striking face presses through the flesh over it
  // (the flesh spreads a narrow face by its own depth, faceThrough: a mace's flange on a shin is a flange, in a fat belly a fist).
  const boneLoad = peakForce * harm * contactStress(faceThrough(face, part.depth));
  // An arm in the blow's way is a guard (BLOCKING): held there by its owner, it gives to what it cannot hold (armGuard), and
  // of the blow's momentum `through` goes on, on his own arm, into what the arm covered.
  const guarding = blocked && !checked && BLOCKING.has(capsule.key);
  const guard = guarding ? armGuard(defender, capsule.key, impulse, event.point, attacker?.punch ? (attacker.punch.zone === 'head' ? 'head' : 'trunk') : null) : null;
  let through = guard ? guard.through : blocked ? 0 : 1;
  // A long bone broken by the blow's force where it lands (body.fracture by bone on this body: a hammer's or a mace's blow
  // breaks it, a kick or a fist seldom), a guarding forearm's as any other (the parry fracture); the arm broken, the guard is
  // gone with it, and what force the bone did not bear goes on.
  const bone = capsule.key.replace(/^[lr](?=[A-Z])/, '');
  const joint = BREAKS_AT[bone] && `${capsule.key[0]}${BREAKS_AT[bone]}`;
  // (Across the bone it bends it, the less for a face broad against the bone's length: physics/blunt.js bendShare.)
  // (A blow on the fist or the glove loads the forearm through the wrist, which gives: it bends the hand's bones, not the
  // forearm's, BLUNT.meets.)
  const onHand = part.region === 'hand';
  const bending = joint && !onHand ? boneLoad * bendShare(body, capsule.key, face, part.depth) : 0;
  const breaks = joint && body.fracture[bone] && bending > body.fracture[bone] && !defender.broken.has(joint);
  if (onHand && boneLoad > body.fracture.hand && !defender.injuries.some((injury) => injury.kind === 'hand' && injury.side === capsule.key[0])) {
    defender.injuries.push({ kind: 'hand', side: capsule.key[0], time: world.time });
    event.effects.push(`${body.inputs.name}: broken hand`);
  }
  if (meets?.region && meets.region !== 'part') event.meets = meets.region === 'hand' ? 'hand' : meets.edge > 0.7 ? 'edge' : 'flat';
  if (breaks && guard) through = Math.max(through, 1 - body.fracture[bone] / bending);
  // The part's own hurt: a blow met on a guard that holds is taken on the muscle and rolled with (WORLD.blockedDamageShare of
  // it), and in full as far as the guard is beaten in.
  const met = !blocked ? 1 : WORLD.blockedDamageShare + (guard ? (1 - WORLD.blockedDamageShare) * through : 0);
  addDamage(defender, capsule.key, Math.max(crushed, stressed * met), false);
  if (breaks) {
    breakJoint(world, defender, joint, capsule.key);
    if (guard) event.effects.push('guarding arm broken');
  }
  if (blocked) {
    if (attacker) attacker.stats.blocked += 1;
    event.through = through;
    // (What the guard covered on the blow's line: his head, his trunk, or nothing.)
    if (guard) event.covered = guard.behind;
    // (Kicking into a checked shin hurts the kicker's shin: kickRebound, as any kick into bone.)
    if (guard?.behind && through > 0) guardBeaten(world, attacker, defender, event, guard, impulse * through, push, braced);
    return;
  }
  // (A crash has no attacker to credit when it is a horse with no rider.)
  if (attacker) attacker.stats.landed += 1;
  if (capsule.key === 'head') {
    // Rotational strikes turn the head as well as pushing it, and rotation
    // is what knocks people out (Ommaya; Viano 2005).
    // (A blow on his neck, bladeCapsules, moves his head only by the head's share of it: neckHeadShare.)
    event.headDeltaV = impulse * (capsule.neck ? neckHeadShare(body, event.struckAt ?? 0.5) : 1 / body.headEffectiveMass) * rotation;
    // Unseen, unbraced: a blow from well off where he faces finds the neck
    // slack, and the head snaps further — the blindside shot of a brawl.
    if (attacker && blindside(defender, attacker)) {
      event.headDeltaV *= WORLD.blindsideFactor;
      event.effects.push('blindsided');
    }
    // A hard weapon's blow lands over a shorter contact: the same speed change
    // with a sharper peak, which is what strains the brain. A helmet's
    // padding draws any blow out longer (HELMETS `padding`): the peak falls
    // as the square root of the contact time, as `concentration` does.
    // (`brainHarm`: of the blow, the share the brain feels through what is on the head: brainShare.)
    const padded = 1 + WORLD.helmet.paddingStretch * (body.gear.helmet?.padding ?? 0);
    event.harmDeltaV = (event.headDeltaV * brainHarm * concentration) / Math.sqrt(padded);
    applyHeadDamage(world, defender, event);
    knockOff(world, defender, event);
    knockHelmetOff(world, defender, event);
    const cutting = peakForce * (1 - protectionAt(defender.body.gear, 'head').cut);
    if ((cuts && cutting > WORLD.head.cutForce) || cutting > cutForce) {
      defender.cuts = (defender.cuts ?? 0) + 1;
      event.effects.push('cut opened');
    }
    if (peakForce * harm > body.fracture.face && !defender.injuries.some((injury) => injury.kind === 'face')) {
      defender.injuries.push({ kind: 'face', time: world.time });
      event.effects.push('facial fracture');
      // (Its severity: the force over what breaks the face, half at the threshold.)
      if (world.ear) soundWound(world, defender, 'bone', Math.min(1, (0.5 * peakForce * harm) / body.fracture.face), event.point);
    }
  } else if (capsule.key === 'trunk') {
    // The wind is knocked out of a belly caught slack; a man who went into the crash ready met it on his shoulder, braced (crashBraced).
    // (Through the belly's own fat and muscle, `pad`; unseen, the belly is slack: the blindside's share more, as the neck's.)
    const slack = attacker && blindside(defender, attacker) ? WORLD.blindsideFactor : 1;
    if (!braced) takeWind(defender, ((impulse / (body.massKg * 0.6)) / body.aerobic) * harm * part.pad * slack, push);
    event.effects.push(braced ? 'braced for it' : push ? 'pushed back' : 'body: wind taken');
    // (Pressed in as its striking face presses through the flesh, as a long bone is above.)
    const ribLoad = boneLoad;
    if (ribLoad > body.fracture.rib) {
      // Ribs broken: an injury to the trunk, more by how far past what breaks them, and as deep as the blow that reached the
      // chest drove it in (`joules` past the armour, against WORLD.injury.chestJoules; a crash's, its force alone).
      // (On this body: the flesh over the ribs takes up its share first, the energy reaching them as the square of the force
      // it lets through, `pad`; and a bigger chest is driven in less far by the same energy, `size`.)
      const driven = Math.min(1, (joules * part.pad * part.pad) / part.size / (WORLD.injury.chestJoules * BODY.toughness));
      // (And as this body's trunk takes any blow's harm, `toll`: what the broken ribs are driven into is as padded and as
      // brittle as the rest of him.)
      injure(defender, 'trunk', WORLD.injury.fractured * (1 + Math.log(ribLoad / body.fracture.rib)) * driven * part.toll);
    }
    if (ribLoad > body.fracture.rib && !defender.injuries.some((injury) => injury.kind === 'rib')) {
      defender.injuries.push({ kind: 'rib', time: world.time });
      event.effects.push('rib fracture');
      if (world.ear) soundWound(world, defender, 'bone', Math.min(1, (0.5 * peakForce * harm) / body.fracture.rib), event.point);
    }
  } else if (onLeg) {
    const legSide = capsule.key[0];
    // The defender's own leg takes the blow: its speed change is the damage (or what a weapon's head crushes, above).
    const before = defender.legDamage[legSide];
    // (The muscle's bruise, by the flesh on it: `pad`, and a crushing head's through the leg's size.)
    defender.legDamage[legSide] += Math.max(shaken * part.pad, (crushing * part.pad) / part.size);
    event.effects.push('leg struck');
    const buckles = (damage) => (damage < legCapacity() ? 0 : 1 + Math.floor((damage / legCapacity() - 1) / WORLD.legGivesAgainEvery));
    if (buckles(defender.legDamage[legSide]) > buckles(before) && defender.state === 'up') {
      knockDown(world, defender, event, 'knockdown (leg gave way)');
    }
  }
}

/**
 * An arm in a blow's way as a guard (physics/blunt.js BLUNT.guard, guardGives): the forearm, its glove and a share of the
 * upper arm are set moving by the blow's `impulse` (N·s) and stopped by the arm's muscles over the gap from where the blow
 * met it (`at`) to what it covers: what the blow was `aimed` at, his head or his trunk (guardCovers). The arm resists with a multiple of its
 * striking force: all of it when the guard was put up (a block of his), less for an arm that only happened to be there; less
 * as he is stunned or reeling (motorScale), out of breath (fatigueScale) and as the arm itself is hurt (partHealth: broken,
 * nothing). Returns the share of the blow's momentum that comes through (`through`), what is `behind`, and the arm's `mass`.
 */
export function armGuard(defender, key, impulse, at = null, aimed = null) {
  const body = defender.body;
  const side = key[0];
  const spec = BLUNT.guard;
  const mass = body.segments[`${side}Forearm`].mass + BODY.gloveKg + spec.upperArm * body.segments[`${side}UpperArm`].mass;
  const covered = guardCovers(defender, at ?? point(defender.x, P[`${side}Hand`]), aimed);
  const force = spec.hold * body.strikeForce[P[`${side}Hand`]] * guardSet(defender) * partHealth(defender, key);
  return { ...guardGives(impulse, mass, force, covered.gap), behind: covered.behind, mass };
}

/**
 * What of him a guard met at `where` covers, and the gap (m) from there to its surface: the part the blow was `aimed` at (his
 * head, or his trunk), if the guard is within an arm's length of it (else nothing: `behind` null, a guard driven back there
 * meets nothing of him); the nearer of the two when no aim is given.
 */
function guardCovers(defender, where, aimed = null) {
  const toHead = vec.length(vec.sub(where, point(defender.x, P.head))) - defender.radius[P.head];
  const toTrunk = vec.length(vec.sub(where, closestBetween(where, where, point(defender.x, P.pelvis), point(defender.x, P.neck)).onSecond)) - defender.body.segments.trunk.skinRadius;
  const behind = aimed ?? (toHead < toTrunk ? 'head' : 'trunk');
  const gap = behind === 'head' ? toHead : toTrunk;
  return gap > defender.body.reach ? { gap, behind: null } : { gap, behind };
}

/** How much of his strength is in his guard now: all of it in a block he put up, BLUNT.guard.unset otherwise; less stunned or reeling (motorScale) and out of breath (fatigueScale). */
function guardSet(defender) {
  const set = BLOCKS.has(defender.defence?.name) || defender.defence?.name === 'parry' ? 1 : BLUNT.guard.unset;
  return set * Math.max(0.2, defender.motorScale ?? 1) * fatigueScale(defender.stamina);
}

/**
 * A blade put in a blow's way as a guard (BLUNT.guard, guardGives): the blade where it was met (`bladeMass`, kg, effective
 * there) and the arms behind it are set moving by the meeting's `impulse` and stopped by the arms (both, on a weapon held in
 * two hands) over the gap from the meeting (`at`) to his head or his trunk. The share of the blow's momentum his arms could
 * not stop (0: the parry held).
 */
export function parryGives(parrier, blade, impulse, at, bladeMass) {
  const body = parrier.body;
  const hands = [blade.main, ...(blade.twoHanded ? [blade.off] : [])];
  const mass = bladeMass + 0.6 * hands.reduce((sum, hand) => sum + body.limbKg[`${hand}Arm`], 0);
  const force = BLUNT.guard.hold * hands.reduce((sum, hand) => sum + body.strikeForce[P[`${hand}Hand`]] * partHealth(parrier, `${hand}Forearm`), 0) * guardSet(parrier);
  return guardGives(impulse, mass, force, guardCovers(parrier, at).gap).through;
}

/**
 * A guard beaten in: his own arm carries `momentum` (N·s) of the blow on into what it covered (guard.behind). His head is
 * moved by it with the arm's mass added to its own, a broad soft blow that pushes more than it twists; his trunk takes it as
 * a body blow through the arm (its wind, its bruise), spread too wide to break a rib.
 */
function guardBeaten(world, attacker, defender, event, guard, momentum, push, braced) {
  const body = defender.body;
  if (guard.behind === 'head') {
    if (guard.through >= BLUNT.guard.shown) event.effects.push('guard beaten in');
    const under = protectionAt(body.gear, 'head');
    const deltaV = momentum / (body.headEffectiveMass + guard.mass);
    event.headDeltaV = deltaV;
    // (A helmet's padding draws it out, as any blow: bluntConsequences.)
    event.harmDeltaV = deltaV / Math.sqrt(1 + WORLD.helmet.paddingStretch * (body.gear.helmet?.padding ?? 0));
    addDamage(defender, 'head', deltaV * (1 - (under.blunt ?? 0)) * bluntPart(body, 'head').toll, false);
    applyHeadDamage(world, defender, event);
    return;
  }
  const trunk = bluntPart(body, 'trunk');
  const harm = 1 - (protectionAt(body.gear, 'trunk').blunt ?? 0);
  // (An arm lying on his ribs is no guard beaten: it is the body blow it would have been, through an arm.)
  if (guard.through >= BLUNT.guard.shown) event.effects.push('driven through the arm');
  addDamage(defender, 'trunk', (momentum / (body.massKg * 0.35 + guard.mass)) * harm * trunk.toll, false);
  if (!braced) takeWind(defender, ((momentum / (body.massKg * 0.6)) / body.aerobic) * harm * trunk.pad, push);
}

/**
 * Of a weapon's blow on the head (its blunt share `blunt`, with what of its edge and point the armour stopped), the share
 * the brain feels: the head's speed change (headDeltaV) is the blow's whole momentum on head and helmet, and the brain
 * strains by how fast that comes (event.harmDeltaV: the contact's `concentration`, the padding's stretch); the harm
 * table's blunt over 1 (a mace's 1.5, a hammer's 1.6: how its hard head crushes the tissue under it, BLADES.crushTrauma)
 * is no more speed change, so here it is 1 at most. What is on the head spreads the blow over the skull (its `blunt`:
 * the skull's and the scalp's harm, the bone broken under it), but spreading the same push over more of the head does
 * not move the head less: the brain is spared only by the push coming slower, the padding's stretch (bluntConsequences),
 * which is counted there. So a rigid shell (`rigid`: rigidHelmet) passes the brain the blow's whole speed change, drawn
 * out by its padding; it dents locally and takes up a little, and still moves as one onto its padding with the whole head
 * under it. Soft headgear (a coif, a quilted cap, a turban's cloth) is itself the padding, and a heavy narrow head's
 * `crush` (a flange, a hammer's face) presses it flat under that face: of the padding's stretch (`padding`, HELMETS) only
 * (1 − crush) is left, so this returns the share of the stretch that blow loses back (√ of the stretch kept over the
 * stretch counted). (It was 1 − the helmet's blunt, on top of the padding: a padded helmet counted twice, and under a
 * knight's bascinet a flanged mace's 80 J overhead (1.6 m/s to the head) reached the brain at 0.6, under the 1.2 m/s from
 * which strain builds: no number of mace blows dazed, stunned or knocked down a helmeted man, 2026-11-17.)
 */
export function brainShare(blunt, rigid, crush, padding = 0) {
  if (rigid || !(padding > 0)) return Math.min(1, blunt);
  const stretch = WORLD.helmet.paddingStretch;
  return Math.min(1, blunt) * Math.sqrt((1 + stretch * padding) / (1 + stretch * padding * (1 - Math.min(1, crush))));
}

/**
 * Whether what is on his head (where a blow meets it, `protection`) is a rigid shell: plate that turns a blade
 * (`deflects`), or a helmet of hard, smooth stuff (HELMETS `curve` over 0: steel, bronze, a lacquered or aramid shell; a
 * cap, a hood or a wrap of cloth or fur has none) proof against an edge as rigid armour is (BLADES.gaps.rigidFrom): the
 * kettle hat, the morion, the spangenhelm, a riot helmet. Not a mail coif, a turban's cloth, a quilted cap.
 */
export function rigidHelmet(gear, protection) {
  return Boolean(protection.deflects) || ((gear.helmet?.curve ?? 0) > 0 && (protection.cut ?? 0) >= BLADES.gaps.rigidFrom);
}

/**
 * Whether a weapon strikes with a blunt head (a mace, a club, a hammer, a bat, a baton, a staff): every stroke of it more blunt than
 * edge and point (a spear swung is its shaft, and it is a point; a sword's flat is a blade's), and made to strike so: not a gun or
 * a bow swung for want of better, nor a standard's pole or a whip's lash, unless it has an iron head on it to crush with (`crush`:
 * the three-eyed gun's barrels, the arm shotgun's mace).
 */
export function bluntHeaded(wspec) {
  const strokes = Object.values(wspec.harm ?? {});
  if (!strokes.length || !strokes.every((mix) => (mix.blunt ?? 0) > (mix.cut ?? 0) + (mix.pierce ?? 0))) return false;
  return wspec.crush !== undefined || !(wspec.ranged || wspec.flag || wspec.rope);
}

/**
 * How much a striking face of radius `face` (m) hurts the tissue under it (WORLD.contactStress), over what a face of radius
 * `reference` did where the measure was set: the glove's for the speed change, the pendulum's for a head's crush
 * (BLADES.crushFace). 1 for none given or a broader face; at most `most`.
 */
export function contactStress(face, reference = WORLD.contactStress.radius) {
  if (!(face > 0)) return 1;
  return Math.min(WORLD.contactStress.most, Math.max(1, Math.sqrt(reference / face)));
}

/**
 * A weapon's peak force (N) on what it meets: its knock and the push behind it. Only the weapon is rigid: it knocks over its
 * own contact (`knockSeconds`, its `contactSeconds` as softened by the flesh and drawn out by armour), with its share of the
 * blow's `impulse`. The arms, the body leaning into a thrust and the horse under a couched lance (`behind`, the whole
 * striking mass, kg) join through the wrists, elbows, shoulders and saddle, which give: a mass on a spring
 * (WORLD.joints.stiffness), whose peak is its speed × √(mass × stiffness), lasting ~0.1 s, not a few ms. A two-handed
 * spear thrust is a hard shove, a hammer swung (all head, little behind it) a knock.
 */
export function blowPeak(impulse, speed, knockSeconds, rigid, behind, struck) {
  const reduced = (mass) => (mass * struck) / (mass + struck);
  const all = reduced(behind);
  const knocked = rigid > 0 ? Math.min(1, reduced(rigid) / all) : 1;
  const knock = ((Math.PI / 2) * impulse * knocked) / knockSeconds;
  const push = speed * Math.sqrt(Math.max(0, all - reduced(rigid)) * WORLD.joints.stiffness);
  return knock + push;
}

/**
 * How much longer a blow's contact is drawn out by what it lands on (WORLD.helmet.paddingStretch): on the head the helmet's
 * padding (HELMETS), on the body a rigid shell's (WORLD.shell, `deflects`) unless the blow is in a gap of it; else 1. The
 * same momentum over a longer contact: a lower peak force on the bone under it.
 */
export function shellStretch(gear, capsuleKey, protection) {
  if (capsuleKey === 'head') return 1 + WORLD.helmet.paddingStretch * (gear.helmet?.padding ?? 0);
  return protection.deflects ? 1 + WORLD.helmet.paddingStretch * WORLD.shell.padding : 1;
}

/**
 * Poise: how much a fighter's armour keeps a blow from moving him (1 for a
 * man in his clothes). Its weight against his own, and how rigidly its shell
 * and padding spread a blow over him (WORLD.poise).
 */
export function poiseOf(fighter) {
  const body = fighter.body;
  const share = body.bodyMassKg > 0 ? (body.gearKg ?? 0) / body.bodyMassKg : 0;
  // A load (tanks, a frame, a battery) is not armour: its weight counts at the plain rate.
  const carried = Math.min(share, (body.gear.carriedShare ?? 0) + (body.bodyMassKg > 0 ? (body.inputs?.outfit?.packKg ?? 0) / body.bodyMassKg : 0));
  return 1 + WORLD.poise.mass * (share - carried) + WORLD.poise.carried * carried + WORLD.poise.shell * (protectionAt(body.gear, 'trunk').blunt ?? 0) + (body.gear.poise ?? 0);
}

/**
 * Momentum is conserved: the struck part takes the impulse, the striking
 * limb takes it back. Both sides' muscles there are caught off guard for a
 * reflex delay, so the part flies before it is caught. A blow too big for
 * the whole body's mass throws it, and out.
 */
function pushBack(world, attacker, defender, capsule, closest, contactPoint, normal, impulse, harm, blocked, spec, recoil, time, event, share = 1) {
  const body = defender.body;
  const poise = poiseOf(defender);
  const struck = struckParticles(defender, capsule, closest, contactPoint, spec.push);
  // A rigid shell carries a blow on the trunk to the whole trunk: the same momentum, less of a fling where it landed.
  if (poise > 1 && capsule.key === 'trunk') for (const entry of struck) entry[1] += (poise - 1) / poise;
  // A weapon hands over momentum by what meets the body: an edge sinks in, a hard head rebounds.
  const bounce = event.edgeShare === undefined ? WORLD.transferRestitution : WORLD.weaponTransferRestitution.blunt + (WORLD.weaponTransferRestitution.edge - WORLD.weaponTransferRestitution.blunt) * event.edgeShare;
  // An edge or point that went in spent its blow cutting: only the tissue's resistance pushed him.
  const goneIn = event.energy > 0 ? Math.min(1, ((event.cut ?? 0) + (event.pierce ?? 0)) / event.energy) : 0;
  const carriedOn = WORLD.edgeCarriesOn * goneIn * (event.edgeShare ?? 0);
  const transferred = ((impulse * (1 + bounce)) / (1 + WORLD.restitution)) * share * (1 - carriedOn);
  event.transferred = transferred;
  // A heavy blunt blow on armour: he reels. Its blunt peak force is what
  // tells a hammer from a glove (a cut's sharp force is no shove); his poise spreads it.
  if (event.force) stagger(world, defender, (event.force * Math.min(1, event.bluntMix ?? 1) * share) / WORLD.stagger.force / poise, event);
  const bodyDeltaV = transferred / body.massKg / poise;
  // (Through a guard, what of it the guard let through: bluntConsequences `through`; into a trunk as padded as his: bluntPart.)
  const reaches = (blocked ? event.through ?? 0 : 1) * bluntPart(body, 'trunk').pad;
  // (What of it only stops his own coming on into it, walking onto a foot put out, is braking, not a knock: as a charge's,
  // crashBodies. He is stopped, not thrown.)
  const thrown = Math.max(0, bodyDeltaV - Math.max(0, vec.dot(wholeVelocity(defender), normal)));
  if (defender.state === 'up' && thrown * harm * reaches > WORLD.knockout.bodyDeltaV * BODY.toughness) {
    knockOut(world, defender, event, `knocked out (the blow moved his whole body ${bodyDeltaV.toFixed(1)} m/s)`);
  }
  world.pendingImpulses.push({ fighter: defender, shares: struck, direction: vec.scale(normal, -1), impulse: transferred, massShare: WORLD.balance.strikeMassShare * poise });
  world.pendingImpulses.push({ fighter: attacker, shares: recoil, direction: normal, impulse: transferred });
  for (const [index, weight] of struck) if (weight > 0.2) defender.hitAt[index] = time;
  if (capsule.key === 'head') defender.hitAt[P.neck] = time;
}

// ---- Blades and points ---------------------------------------------------------

// What comes off when a limb is cut through at each joint: the particles
// beyond it (left in the simulation, limp and drawn no more), the rig bones
// whose skin goes with it, the capsules that can no longer be struck, and
// what worn piece rides on it.
export const SEVER_PARTS = {
  shoulder: { base: 'Shoulder', particles: ['Elbow', 'Hand'], bones: ['UpperArm', 'Forearm'], capsules: ['UpperArm', 'Forearm'], attach: 'hand', label: 'arm cut off at the shoulder' },
  elbow: { base: 'Elbow', particles: ['Hand'], bones: ['Forearm'], capsules: ['Forearm'], attach: 'hand', label: 'forearm cut off' },
  wrist: { base: 'Hand', particles: [], bones: [], capsules: [], attach: 'hand', label: 'hand cut off' },
  hip: { base: 'Hip', particles: ['Knee', 'Foot'], bones: ['Thigh', 'Shin', 'Foot'], capsules: ['Thigh', 'Shank'], attach: 'foot', label: 'leg cut off at the hip' },
  knee: { base: 'Knee', particles: ['Foot'], bones: ['Shin', 'Foot'], capsules: ['Shank'], attach: 'foot', label: 'leg cut off at the knee' },
  ankle: { base: 'Foot', particles: [], bones: ['Foot'], capsules: [], attach: 'foot', label: 'foot cut off' },
  neck: { base: 'neck', particles: ['head'], bones: ['head'], capsules: ['head'], attach: 'head', label: 'beheaded' },
  // The trunk cut through (`trunk`: severTrunk): what goes with each part is told by the cut's own plane (fighter.trunkCut,
  // fighter.halves), not by a list; both parts stay his, each a limp body. `waist`: below the ribs; `chest`: through them.
  waist: { trunk: true, base: 'pelvis', particles: [], bones: [], capsules: [], attach: null, label: 'cut in two at the waist' },
  chest: { trunk: true, base: 'pelvis', particles: [], bones: [], capsules: [], attach: null, label: 'cut in two through the chest' },
};
const JOINT_AT_START = { UpperArm: 'shoulder', Forearm: 'elbow', Thigh: 'hip', Shank: 'knee' };
const JOINT_AT_END = { UpperArm: 'elbow', Forearm: 'wrist', Thigh: 'knee', Shank: 'ankle' };
// The segment left on him that ends at a joint cut through (its stump): the upper arm under a forearm cut off at the elbow.
// (Through the shoulder or the hip, the trunk is what is behind it, met as itself.)
const STUMP_OF = Object.fromEntries(Object.entries(JOINT_AT_END).map(([segment, joint]) => [joint, segment]));

/** The joint a cut lands at, if it is near one: { joint, side } or null. */
function jointAt(defender, capsule, t, contactPoint) {
  // (The neck's own column, bladeCapsules: a cut on it is at the neck wherever it lands.)
  if (capsule.neck) return { joint: 'neck', side: '' };
  if (capsule.key === 'head') {
    const head = point(defender.x, P.head);
    return contactPoint[1] < head[1] - 0.25 * defender.body.lengths.headRadius ? { joint: 'neck', side: '' } : null;
  }
  const segment = capsule.key.slice(1);
  if (t < BLADES.zone && JOINT_AT_START[segment]) return { joint: JOINT_AT_START[segment], side: capsule.key[0] };
  if (t > 1 - BLADES.zone && JOINT_AT_END[segment]) return { joint: JOINT_AT_END[segment], side: capsule.key[0] };
  return null;
}

/**
 * What is left of a limb to cut through at a joint ({ joint, side }), in J, as it is now (BLADES.sever, BLADES.limbCut):
 * `flesh` and `bone`, each its share of what goes through a whole limb of this thickness (more for a thicker limb), less
 * the flesh an earlier cut parted where this one cuts (`reopen` of fighter.limbCuts[key].flesh) and the bone it notched;
 * a broken bone (fighter.fractured) only `fractured` of its own. `key`: the segment struck (its wounds); `boneWhole`, the
 * bone's share whole. The neck is its own section (neckSection).
 */
export function limbResistance(defender, where, key = null) {
  // (The trunk: a section, not a joint. trunkResistance.)
  if (where.along !== undefined) return trunkResistance(defender, where);
  const { joint, side } = where;
  const [segment, fleshThere, boneThere] = BLADES.limbs[joint];
  const spec = BLADES.limbCut;
  const section = tissueSection(defender.body, segment === 'neck' ? 'neck' : `${side}${segment}`);
  const done = defender.limbCuts?.[key ?? (segment === 'neck' ? 'neck' : `${side}${segment}`)];
  const fleshWhole = section.flesh * fleshThere;
  const boneWhole = section.bone * boneThere;
  const notched = spec.reopen * (done?.bone ?? 0);
  const broken = Boolean(defender.fractured?.has(key ?? `${side}${segment}`));
  return { flesh: Math.max(0, fleshWhole - spec.reopen * (done?.flesh ?? 0)), bone: boneWhole * (broken ? spec.fractured : 1 - notched), boneWhole, notched, broken };
}

/**
 * What a segment's mean section takes to cut through on this body (BLADES.tissueCut), J: `flesh`, its muscle and `soft` of
 * the rest (fat outside, organs and the like among the muscle), and `bone`, its bone's section at this body's material
 * (body.js boneStrength: toughness over section, mineral and years). The trunk's section is trunkResistance's, from this.
 */
export function tissueSection(body, key, muscleThere = 1) {
  const spec = BLADES.tissueCut;
  if (key === 'neck') return neckSection(body);
  const segment = body.segments[key];
  const boneArea = Math.PI * segment.boneRadius ** 2;
  const lean = Math.PI * Math.max(0, segment.muscleRadius ** 2 - segment.boneRadius ** 2);
  const fat = Math.PI * Math.max(0, segment.skinRadius ** 2 - segment.muscleRadius ** 2);
  const muscle = segment.tissue.muscle / Math.max(1e-9, segment.tissue.muscle + segment.tissue.other);
  const material = body.bone ? Math.max(spec.materialFloor, body.bone.toughness / Math.max(1e-6, body.bone.section)) : 1;
  return { flesh: spec.fleshJ * (lean * muscle * muscleThere + spec.soft * (lean * (1 - muscle) + fat)), bone: spec.boneJ * boneArea * material, boneArea, material };
}

/**
 * The neck's section on this body (BLADES.neckCut): its muscle (the head segment's muscle is the neck's but for the face's),
 * its fat, the airway, gullet and vessels, over the cervical spine's length, and a cervical vertebra's bone at this body's
 * size and material (body.js boneStrength: its toughness, section and years in it), J as tissueSection's.
 */
function neckSection(body) {
  const spec = BLADES.tissueCut;
  const neck = BLADES.neckCut;
  const head = body.segments.head;
  const heightM = body.inputs.heightCm / 100;
  const length = neck.length * heightM;
  const scale = (heightM / 1.75) ** 2;
  const muscle = (head.tissue.muscle * neck.muscle) / 1060 / length;
  const fat = (head.tissue.fat * neck.fat) / 900 / length;
  const material = body.bone ? Math.max(spec.materialFloor, body.bone.toughness) : 1;
  // (A vertebra cuts as the trunk's spine does, by its cortical bone: a cancellous body in a thin shell, its arch and processes,
  // BLADES.trunkCut `cortical`. It was a limb's figure, area for area, as if the cervical vertebra were a long bone's cortex.)
  return { flesh: spec.fleshJ * (muscle + spec.soft * (fat + neck.viscera * scale)), bone: spec.boneJ * neck.bone * BLADES.trunkCut.cortical * material * (body.bone ? 1 : scale), boneArea: neck.bone, material };
}

/** Joules of cut it takes to go through this joint of this body now (limbResistance: the flesh and the bone left). */
function severThreshold(defender, where, key = null, across = 1) {
  const left = limbResistance(defender, where, key);
  return left.flesh + left.bone / Math.max(1e-3, across);
}

/** The joint whose section a cut anywhere along a limb's segment goes through: the nearer end's (its bone's thickness there). */
function limbSection(capsule, t) {
  const segment = capsule.key.slice(1);
  return { joint: t < 0.5 ? JOINT_AT_START[segment] : JOINT_AT_END[segment], side: capsule.key[0] };
}

/**
 * An edge `cleaving` J into a limb (capsule `key`) that did not take it off: it parts the flesh it reaches and goes into the
 * bone with what is left of it, as much as came square across (`square`, BLADES.bone grazeShare for a graze); into the bone
 * `splits` of its section or more, the bone breaks (breakJoint, at the joint the limb gives at: BREAKS_AT). What it parted
 * and notched stays (fighter.limbCuts), for the next edge there (limbResistance). Returns whether it broke the bone.
 */
export function cutIntoLimb(world, defender, capsule, t, cleaving, square, event) {
  const spec = BLADES.limbCut;
  const key = capsule.key;
  const left = limbResistance(defender, limbSection(capsule, t), key);
  const done = ((defender.limbCuts ??= {})[key] ??= { flesh: 0, bone: 0 });
  done.flesh += Math.min(cleaving, left.flesh);
  if (left.broken || left.boneWhole <= 0) return false;
  // (Reaching the bone through the near half of the flesh, physics/lodge.js lodgeDepth: as much of the edge's energy as
  // came square across the limb.)
  const reach = BLADES.bone.grazeShare + (1 - BLADES.bone.grazeShare) * square;
  const notch = left.notched + Math.max(0, cleaving * reach - left.flesh / 2) / left.boneWhole;
  done.bone = Math.max(done.bone, notch);
  if (notch < spec.splits) return false;
  event.effects.push('the bone cut into');
  const joint = `${key[0]}${BREAKS_AT[key.slice(1)]}`;
  if (defender.broken.has(joint)) (defender.fractured ??= new Set()).add(key);
  else breakJoint(world, defender, joint, key);
  return true;
}

/** The trunk's own frame from a body's particles (`x`): up its pelvis-to-neck line, left by its shoulders, forward square to both. */
export function trunkFrameOf(x) {
  const pelvis = point(x, P.pelvis);
  const span = vec.sub(point(x, P.neck), pelvis);
  const length = vec.length(span) || 1e-9;
  const up = vec.scale(span, 1 / length);
  const across = vec.sub(point(x, P.lShoulder), point(x, P.rShoulder));
  const flat = vec.sub(across, vec.scale(up, vec.dot(across, up)));
  const left = vec.length(flat) > 1e-6 ? vec.normalize(flat) : vec.normalize(vec.cross(Math.abs(up[1]) < 0.9 ? [0, 1, 0] : [1, 0, 0], up));
  return { pelvis, up, left, forward: vec.cross(up, left), length };
}

/**
 * The section an edge takes through the trunk (BLADES.trunkCut): the plane the blade sweeps (its line `bladeDir` and its
 * travel `travel`, against him) through where it met him. `along`: where that plane meets the pelvis-to-neck line (0..1);
 * `cos`: of its lean from square across the trunk; `lo`..`hi`: the heights it spans on him; `normal`: the plane's normal in
 * the trunk's frame ([forward, up, left], pointing to the upper part); `joint`: 'waist' below the ribs, 'chest' through
 * them. Null when it is no cut across him: a thrust (the blade travelling along its own line), a cut down the body, one
 * off either end, a blade too short for the section (`edge`), or a trunk already cut through.
 */
export function trunkSection(defender, contactPoint, bladeDir, travel, edgeLength = Infinity) {
  if (defender.trunkCut) return null;
  const spec = BLADES.trunkCut;
  const frame = trunkFrameOf(defender.x);
  let normal = vec.cross(bladeDir, travel);
  const size = vec.length(normal);
  if (size < 0.5 * vec.length(travel) * vec.length(bladeDir) || size < 1e-9) return null;
  normal = vec.scale(normal, 1 / size);
  let lean = vec.dot(normal, frame.up);
  if (lean < 0) {
    normal = vec.scale(normal, -1);
    lean = -lean;
  }
  if (lean < spec.steepest) return null;
  const along = vec.dot(vec.sub(contactPoint, frame.pelvis), normal) / (lean * frame.length);
  if (along < spec.from || along > spec.to) return null;
  const radius = defender.body.segments.trunk.skinRadius;
  if (edgeLength < spec.edge * 2 * radius / lean) return null;
  const reach = (radius * Math.sqrt(1 - lean * lean)) / lean / frame.length;
  return {
    joint: along < spec.cage[0] ? 'waist' : 'chest', side: '', along, cos: lean, lo: along - reach, hi: along + reach,
    normal: [vec.dot(normal, frame.forward), lean, vec.dot(normal, frame.left)],
  };
}

/** The level section of the trunk at the height a blow met it (a cut that took no section of its own: down the body). */
function trunkLevelAt(defender, contactPoint) {
  const frame = trunkFrameOf(defender.x);
  const along = Math.min(1, Math.max(0, vec.dot(vec.sub(contactPoint, frame.pelvis), frame.up) / frame.length));
  return { joint: along < BLADES.trunkCut.cage[0] ? 'waist' : 'chest', side: '', along, cos: 1, lo: along, hi: along };
}

/**
 * Whether a point driven along `dir` into `capsule` at `at` (`normal` out of its surface there) meets a bone under the
 * flesh square enough to be stopped on it, and if it does, the bone: how
 * far it stops the point in (`stop`, m: the flesh in front of it there, physics/blunt.js bluntPart, and the bone's own give,
 * WORLD.wear.stop.bone) and the force it holds against before the point breaks into it (`holds`, N:
 * WORLD.wear.bones). The head is its skull. The chest is its ribs: over the cage's height (BLADES.trunkCut.cage) the
 * point meets a rib or the space between two by where it lands (WORLD.wear.ribs). A limb is its long bone: met when the
 * point's line passes over the bone's crown (WORLD.wear.crown of its radius from the limb's axis). A point that comes in slant
 * skids off a bone's curve as off a breastplate's (BLADES.bite) and goes on beside it. Null where it goes into flesh:
 * between the ribs, the belly, beside the bone, off its curve, and a machine's shell.
 */
function pointOnBone(defender, capsule, at, normal, dir) {
  const body = defender.body;
  const segment = body.segments[capsule.key];
  if (!segment || body.inputs?.build?.rigid || Math.abs(vec.dot(dir, normal)) < BLADES.bite) return null;
  const stop = bluntPart(body, capsule.key).depth + WORLD.wear.stop.bone;
  const holds = WORLD.wear.bones;
  if (segment.kind === 'head') return { stop, holds: holds.skull };
  if (segment.kind === 'trunk') {
    const level = trunkLevelAt(defender, at);
    const [low, high] = BLADES.trunkCut.cage;
    if (level.along < low || level.along > high) return null;
    const ribs = WORLD.wear.ribs;
    const height = level.along * trunkFrameOf(defender.x).length;
    return height - Math.floor(height / ribs.pitch) * ribs.pitch < ribs.broad ? { stop, holds: holds.rib } : null;
  }
  const [from, to] = capsuleEnds(defender, capsule);
  const axis = vec.sub(to, from);
  const across = vec.cross(dir, axis);
  const off = vec.sub(at, from);
  // (The line's nearest pass by the axis; a point driven along the limb's own length runs down it at its distance.)
  const miss = vec.length(across) > 1e-6 * vec.length(axis)
    ? Math.abs(vec.dot(off, across)) / vec.length(across)
    : vec.length(vec.sub(off, vec.scale(axis, vec.dot(off, axis) / Math.max(1e-9, vec.dot(axis, axis)))));
  return miss < segment.boneRadius * WORLD.wear.crown ? { stop, holds: holds.long } : null;
}

/** Which half of the trunk a section's wounds are kept by (fighter.limbCuts): below the ribs or through them. */
const trunkCutKey = (section) => (section.along < BLADES.trunkCut.cage[0] ? 'trunkLow' : 'trunkHigh');

/**
 * What is left of the trunk to cut through at a section (trunkSection), in J, as limbResistance tells a limb's: the
 * `flesh` (the muscle of the section, and `soft` of its viscera and fat, from the body's own tissue and girth) and the
 * `bone` it meets (the spine; the ribs, by the height of cage it crosses; a shoulder's girdle; the pelvis), each over the
 * cosine of its lean, less what earlier cuts there parted and notched. BLADES.trunkCut holds the figures and their sources.
 */
export function trunkResistance(defender, section) {
  const spec = BLADES.trunkCut;
  // (The muscle at that level: less at the waist, BLADES.trunkCut `waist`.)
  const ramp = (from, to) => Math.min(1, Math.max(0, (section.along - from) / (to - from)));
  const waisted = 1 - (1 - spec.waist) * Math.min(ramp(spec.waistFrom, spec.waistLow), 1 - ramp(spec.waistHigh, spec.waistTo));
  const tissue = tissueSection(defender.body, 'trunk', waisted);
  const fleshWhole = tissue.flesh / section.cos;
  const [cageFrom, cageTo] = spec.cage;
  const crossed = Math.max(0, Math.min(section.hi, cageTo) - Math.max(section.lo, cageFrom));
  const inCage = section.along >= cageFrom && section.along <= cageTo ? 1 : 0;
  // (An iliac wing by how far below its crest the section meets it: BLADES.trunkCut `pelvisFull`.)
  const wing = (height) => Math.min(1, Math.max(0, (spec.pelvisTo - height) / (spec.pelvisTo - spec.pelvisFull)));
  const share = spec.spine / section.cos
    + (inCage || crossed > 0 ? spec.ribs * (inCage + crossed / spec.ribsPer) : 0)
    + spec.girdle * ((section.hi > spec.girdleFrom ? 1 : 0) + (section.lo > spec.girdleFrom ? 1 : 0))
    + spec.pelvis * (wing(section.lo) + wing(section.hi));
  // (Notched `splits` of the way, the rest cracks across: BLADES.trunkCut `cracks`.)
  const boneWhole = tissue.bone * share * spec.cortical * (BLADES.limbCut.splits + (1 - BLADES.limbCut.splits) * spec.cracks);
  const done = defender.limbCuts?.[trunkCutKey(section)];
  const notched = Math.min(1, BLADES.limbCut.reopen * (done?.bone ?? 0));
  return { flesh: Math.max(0, fleshWhole - BLADES.limbCut.reopen * (done?.flesh ?? 0)), bone: boneWhole * (1 - notched), boneWhole, notched, broken: false };
}

/** An edge `cleaving` J into the trunk that did not part it: the flesh it went through and the bone it notched stay (fighter.limbCuts), as a limb's do. */
function cutIntoTrunk(defender, section, cleaving) {
  const left = trunkResistance(defender, section);
  const done = ((defender.limbCuts ??= {})[trunkCutKey(section)] ??= { flesh: 0, bone: 0 });
  done.flesh += Math.min(cleaving, left.flesh);
  if (left.boneWhole > 0) done.bone = Math.max(done.bone, Math.min(1, (done.bone ?? 0) + Math.max(0, cleaving - left.flesh) / left.boneWhole));
}

// The particles that go with the neck's end of the trunk and with the pelvis's, and each one's root on the trunk.
const TRUNK_ROOT = {
  head: 'neck', neck: 'neck', lShoulder: 'lShoulder', rShoulder: 'rShoulder', lElbow: 'lShoulder', rElbow: 'rShoulder', lHand: 'lShoulder', rHand: 'rShoulder',
  pelvis: 'pelvis', lHip: 'lHip', rHip: 'rHip', lKnee: 'lHip', rKnee: 'rHip', lFoot: 'lHip', rFoot: 'rHip',
};
const NECK_END = new Set(['head', 'neck', 'lShoulder', 'rShoulder', 'lElbow', 'rElbow', 'lHand', 'rHand'].map((name) => P[name]));
const TRUNK_PARTICLES_ALL = ['pelvis', 'neck', 'lShoulder', 'rShoulder', 'lHip', 'rHip'].map((name) => P[name]);
// A part's missing end, kept only so that its joints and its drawn bones have their whole frame: `phantom` of its mass
// (nothing to the part), and no floor under it (a radius far below any floor). The cut end itself (`stub`: the pelvis of
// the upper part, the neck of the lower, brought to where the cut crossed the spine) is real: it bears on the floor with
// `stubRadius` of the trunk's girth and carries `stubMass` of the part's trunk.
const TRUNK_HALF = { phantom: 0.004, stubMass: 0.25, stubRadius: 0.6, noFloor: -1e3 };

/**
 * Which side of a trunk cut's plane each particle is on: true for the upper part. The pelvis is the lower's and the
 * neck the upper's; a shoulder or a hip by where it is across the plane now; a limb and the head with their root.
 */
export function trunkSides(x, section) {
  const frame = trunkFrameOf(x);
  const origin = vec.add(frame.pelvis, vec.scale(frame.up, section.along * frame.length));
  const [f, u, l] = section.normal;
  const normal = vec.add(vec.add(vec.scale(frame.forward, f), vec.scale(frame.up, u)), vec.scale(frame.left, l));
  const above = (name) => (name === 'pelvis' ? false : name === 'neck' ? true : vec.dot(vec.sub(point(x, P[name]), origin), normal) > 0);
  return { upper: PARTICLES.map((name) => above(TRUNK_ROOT[name])), origin, normal, frame };
}

/**
 * One part of a man cut through the trunk, as a limp body of its own: his whole skeleton again (so every joint's limit and
 * every drawn bone keeps its frame), with the particles of the other part made phantoms (TRUNK_HALF) and the cut end's
 * particle (`stub`) brought to the cut. Its own particles are his (`real`: read from him and written back each substep,
 * stepHalves); `rebuild` says how the trunk's whole line is told again from the stub for drawing (halfPoints).
 */
function trunkHalf(defender, sides, upper) {
  const half = Object.create(defender);
  half.x = defender.x.slice();
  half.v = defender.v.slice();
  half.prev = defender.prev.slice();
  half.invMass = defender.invMass.slice();
  half.radius = defender.radius.slice();
  half.limp = new Set(PARTICLES.map((_, index) => index));
  half.motorScale = 0;
  half.stillFor = 0;
  half.atLimits = [];
  half.strain = {};
  half.limbCache = undefined;
  half.upper = upper;
  half.real = PARTICLES.map((_, index) => index).filter((index) => sides.upper[index] === upper);
  const mine = new Set(half.real);
  const stub = upper ? P.pelvis : P.neck;
  const anchor = upper ? P.neck : P.pelvis;
  // The other end's phantoms go with the stub to the cut; a phantom at this part's own end (the other shoulder of a
  // shoulder-to-hip cut) stays where it is.
  const shift = vec.sub(sides.origin, point(defender.x, stub));
  const moved = PARTICLES.map((_, index) => index).filter((index) => !mine.has(index) && NECK_END.has(index) === NECK_END.has(stub));
  const before = defender.x;
  for (const index of moved) for (let axis = 0; axis < 3; axis += 1) {
    half.x[index * 3 + axis] += shift[axis];
    half.prev[index * 3 + axis] += shift[axis];
  }
  // The bones and braces as they were, those between a moved particle and one that stayed as long as they are now.
  const gap = (x, i, j) => Math.hypot(x[i * 3] - x[j * 3], x[i * 3 + 1] - x[j * 3 + 1], x[i * 3 + 2] - x[j * 3 + 2]);
  const isMoved = new Set(moved);
  half.constraints = defender.constraints.map((constraint) => {
    if (isMoved.has(constraint.i) === isMoved.has(constraint.j)) return constraint;
    const was = gap(before, constraint.i, constraint.j);
    return { ...constraint, rest: was > 1e-6 ? (constraint.rest * gap(half.x, constraint.i, constraint.j)) / was : constraint.rest };
  });
  let trunkMass = 0;
  for (const index of TRUNK_PARTICLES_ALL) if (mine.has(index)) trunkMass += 1 / defender.invMass[index];
  for (let index = 0; index < PARTICLES.length; index += 1) {
    if (mine.has(index)) {
      if (TRUNK_PARTICLES_ALL.includes(index)) half.invMass[index] /= 1 - TRUNK_HALF.stubMass;
      continue;
    }
    half.invMass[index] /= TRUNK_HALF.phantom;
    half.radius[index] = TRUNK_HALF.noFloor;
  }
  half.invMass[stub] = 1 / Math.max(1e-3, TRUNK_HALF.stubMass * trunkMass);
  half.radius[stub] = defender.body.segments.trunk.skinRadius * TRUNK_HALF.stubRadius;
  const whole = upper ? 1 - defender.trunkCut.along : defender.trunkCut.along;
  half.rebuild = { stub, anchor, scale: 1 / whole, moved };
  return half;
}

/**
 * A cut man's part (fighter.halves) as a whole body's points again, for the bones drawn on it (rig.js boneFrames): the
 * trunk's line told on from the cut end to its whole length, the phantoms that came to the cut with it set back as far.
 */
export function halfPoints(half) {
  const { stub, anchor, scale, moved } = half.rebuild;
  const points = PARTICLES.map((_, index) => point(half.x, index));
  const out = vec.scale(vec.sub(points[stub], points[anchor]), scale - 1);
  for (const index of moved) points[index] = vec.add(points[index], out);
  return points;
}

/**
 * Cut through the trunk (BLADES.trunkCut; `section`: trunkSection): he is dead at once, and what is above the cut (with the
 * arms and head on that side, and all they wear) and what is below become two limp bodies that fall as bodies fall
 * (fighter.halves: trunkHalf, stepHalves), still his own particles. Nothing of him is struck or stood against after
 * (as a part cut off is not); the great vessels of the trunk empty him in `bleedSeconds`.
 */
function severTrunk(world, defender, section, event, bladeVelocity) {
  const part = SEVER_PARTS[section.joint];
  (defender.severed ??= []).push({ joint: section.joint, side: '', trunk: true });
  // Out of the saddle first: a part of him is no rider (physics/mounted.js).
  if (defender.mount) unhorse(world, defender, 'cut from the saddle', false);
  const sides = trunkSides(defender.x, section);
  defender.trunkCut = { joint: section.joint, along: section.along, cos: section.cos, normal: section.normal, upper: sides.upper, time: world.time };
  defender.severedCapsules ??= new Set();
  for (const capsule of buildCapsules(defender)) defender.severedCapsules.add(capsule.key);
  const attacker = world.fighters[event.attacker] ?? defender;
  event.severed = section.joint;
  const severed = { time: world.time, kind: 'severed', fighter: defender.id, attacker: event.attacker, joint: section.joint, side: '', trunk: true, along: section.along, normal: sides.normal, travel: vec.normalize(bladeVelocity), point: sides.origin, effects: [part.label] };
  world.events.push(severed);
  if (world.ear) soundWound(world, defender, 'cut', 1, sides.origin);
  defender.diedAt ??= world.time;
  defender.damage.trunk = 1;
  defender.damageVersion += 1;
  // A machine (gear.machine) has no blood.
  if (!defender.body.gear.machine) openVessel(defender, BLADES.trunkCut.bleedSeconds, attacker);
  knockOut(world, defender, event, `${part.label}: dead`, 'killed');
  defender.clinch = null;
  defender.climbing = null;
  defender.halves = [trunkHalf(defender, sides, false), trunkHalf(defender, sides, true)];
  // The blade's push goes on into the part it drove before it: the upper, with what of the blade's motion its mass takes.
  const upper = defender.halves[1];
  let mass = 0;
  for (const index of upper.real) mass += 1 / upper.invMass[index];
  const push = vec.scale(bladeVelocity, Math.min(0.2, (BLADES.trunkCut.carry * (event.strikeMass ?? 1)) / Math.max(1, mass)));
  for (const index of upper.real) for (let axis = 0; axis < 3; axis += 1) defender.v[index * 3 + axis] += push[axis];
}

/**
 * The two parts of a man cut through the trunk (fighter.halves), each stepped as any limp body is (its muscles let go, its
 * bones and joint limits, the floor), on its own skeleton; what is really his in each is read from him first (so a push on
 * him is felt) and written back after, and a part lying still is left so.
 */
function stepHalves(world, fighter, h, time) {
  for (const half of fighter.halves) {
    let pushed = false;
    for (const index of half.real) {
      for (let axis = 0; axis < 3; axis += 1) {
        const at = index * 3 + axis;
        if (half.v[at] !== fighter.v[at]) pushed = true;
        half.v[at] = fighter.v[at];
      }
    }
    if (pushed) half.stillFor = 0;
    if ((half.stillFor ?? 0) > WORLD.ragdoll.sleepSeconds) {
      for (const index of half.real) for (let axis = 0; axis < 3; axis += 1) fighter.v[index * 3 + axis] = half.v[index * 3 + axis] = 0;
      half.prev.set(half.x);
      continue;
    }
    relaxedTone(half, h);
    integrate(half, h, time);
    solveConstraints(half, h);
    solveJointLimits(world, half, h);
    collideGround(world, half, h, world.arena);
    for (let index = 0; index < half.v.length; index += 1) half.v[index] = (half.x[index] - half.prev[index]) / h;
    stopAtLimits(half);
    // (Still by its own parts: a phantom swinging under the floor does not keep it awake.)
    let fastest = 0;
    for (const index of half.real) fastest = Math.max(fastest, Math.hypot(half.v[index * 3], half.v[index * 3 + 1], half.v[index * 3 + 2]));
    half.stillFor = fastest < WORLD.ragdoll.sleepSpeed ? (half.stillFor ?? 0) + h : 0;
    for (const index of half.real) {
      for (let axis = 0; axis < 3; axis += 1) {
        const at = index * 3 + axis;
        fighter.x[at] = half.x[at];
        fighter.v[at] = half.v[at];
        fighter.prev[at] = half.prev[at];
      }
    }
  }
}

/** Into the chest or the head: where a deep stab kills. */
function vital(defender, capsule, contactPoint) {
  if (capsule.key === 'head') return true;
  if (capsule.key !== 'trunk') return false;
  const pelvis = point(defender.x, P.pelvis);
  const neck = point(defender.x, P.neck);
  const along = vec.dot(vec.sub(contactPoint, pelvis), vec.normalize(vec.sub(neck, pelvis))) / vec.length(vec.sub(neck, pelvis));
  return along > 0.45;
}

/**
 * An edge or a point in the flesh, `joules` past the armour: it bleeds only if
 * it went deep (BLADES.bleed, bleedRate). Returns the bleeding it opened (a
 * share of his blood a second; 0 for most blows).
 */
export function wound(defender, kind, joules, key, attacker) {
  const rate = bleedRate(kind, joules, key === 'head' ? 'head' : key === 'trunk' ? 'trunk' : 'limb');
  if (rate <= 0) return 0;
  defender.bleed = (defender.bleed ?? 0) + rate;
  defender.lastWoundedBy = attacker.id;
  return rate;
}

// The segments a great artery runs down by the bone: the femoral in the thigh, the brachial in the upper arm.
const ARTERY_SEGMENTS = new Set(['Thigh', 'UpperArm']);

/** A great vessel opened: he bleeds on top of what he does, to collapse in `seconds` s if nothing else drops him. */
export function openVessel(defender, seconds, attacker) {
  defender.bleed = (defender.bleed ?? 0) + bleedToLose(collapseAt() - (defender.bloodLost ?? 0), seconds);
  defender.lastWoundedBy = attacker.id;
}

/**
 * Cut through at a joint: the part beyond comes away as a loose piece with
 * the blade's push in it. The head off, he is dead (battletally.js counts him
 * so). A limb off is not death by itself (maiming.js): the stump bleeds from
 * the vessel cut there, he loses what that hand held (fitToHands), a leg gone
 * drops him, and the shock of it goes to the fear model, which says whether he
 * fights on with what is left or breaks and crawls away.
 */
function sever(world, defender, where, event, bladeVelocity) {
  const part = SEVER_PARTS[where.joint];
  const name = (piece) => (where.joint === 'neck' ? piece : `${where.side}${piece}`);
  defender.severed ??= [];
  if (defender.severed.some((done) => done.side === where.side && done.joint === where.joint)) return;
  defender.severed.push({ joint: where.joint, side: where.side });
  if (where.side === 'l' && ['wrist', 'elbow', 'shoulder'].includes(where.joint)) dropShield(world, defender, 'dropped');
  // The hand that held the off blade gone: the blade with it.
  if (defender.offWeapon?.held && where.side === defender.offWeapon.main && ['wrist', 'elbow', 'shoulder'].includes(where.joint)) dropOffWeapon(world, defender, 'dropped');
  defender.severedCapsules ??= new Set();
  for (const capsule of part.capsules) defender.severedCapsules.add(name(capsule));
  const members = part.particles.length ? part.particles.map((piece) => P[name(piece)]) : [P[name(part.base)]];
  for (const index of part.particles.map((piece) => P[name(piece)])) defender.limp.add(index);
  const base = point(defender.x, P[name(part.base)]);
  const memberPoints = members.map((index) => point(defender.x, index));
  const centre = vec.scale(memberPoints.reduce((sum, p) => vec.add(sum, p), part.particles.length ? base : [0, 0, 0]), 1 / (memberPoints.length + (part.particles.length ? 1 : 0)));
  const far = memberPoints.at(-1);
  const axis = vec.length(vec.sub(far, base)) > 1e-4 ? vec.normalize(vec.sub(far, base)) : [0, -1, 0];
  const velocity = vec.add(vec.scale(members.reduce((sum, index) => vec.add(sum, point(defender.v, index)), [0, 0, 0]), 1 / members.length), vec.scale(bladeVelocity, 0.3));
  const random = world.random;
  const segmentKey = part.capsules[0] ? name(part.capsules[0]) : null;
  const radius = where.joint === 'neck' ? defender.body.lengths.headRadius : segmentKey ? defender.body.segments[segmentKey].skinRadius : 0.04;
  const spin = vec.add(vec.scale(vec.cross(vec.normalize(bladeVelocity), axis), 6 + random() * 6), [random() - 0.5, random() - 0.5, random() - 0.5]);
  const debris = {
    id: world.debris.length, kind: 'piece', owner: defender.id, joint: where.joint, side: where.side, x: centre, v: velocity,
    q: [0, 0, 0, 1], spin, radius, axis, half: Math.max(radius, vec.length(vec.sub(far, base)) / 2), cut: vec.sub(base, centre), origin: centre, resting: false,
  };
  world.debris.push(debris);
  const attacker = world.fighters[event.attacker] ?? defender;
  event.severed = where.joint;
  const severed = { time: world.time, kind: 'severed', fighter: defender.id, attacker: event.attacker, joint: where.joint, side: where.side, debris: debris.id, point: base, travel: vec.normalize(bladeVelocity), effects: [part.label] };
  world.events.push(severed);
  // (Heard: the worst cut there is, through the bone.)
  if (world.ear) soundWound(world, defender, 'cut', 1, base);
  if (where.joint === 'neck') {
    // Dead on the instant, as a man cut in two is (severTrunk): the brain cut off from its blood and the spinal cord severed,
    // he falls where he stands; logged as a kill (it was 'out', a man who "cannot go on", which the fight's words passed over).
    defender.diedAt ??= world.time;
    defender.damage.head = 1;
    defender.damageVersion += 1;
    // (Both carotids and the jugulars cut across: he empties as fast as a trunk cut through does, BLADES.trunkCut.bleedSeconds.
    // It was the limb artery's 90 s: a dead man's blood only, nothing in the fight reads it.)
    openVessel(defender, BLADES.trunkCut.bleedSeconds, attacker);
    knockOut(world, defender, event, `${part.label}: dead`, 'killed');
    return;
  }
  fitToHands(world, defender);
  if (LEG_CUTS.has(where.joint)) fallMaimed(defender);
  // A machine (gear.machine) has no blood and no fear: it goes on with what is left of it.
  if (defender.body.gear.machine || defender.state === 'out') return;
  const vessel = openArtery(defender, where.joint, world.random);
  defender.lastWoundedBy = attacker.id;
  if (vessel.clamped) severed.effects.push('the artery clamps');
  maimShock(world, defender, shockOf(defender, where.joint));
}

/**
 * A limb (or the head) cut off by `attacker` as a blade's blow does it (sever), with the bleeding of the cut itself
 * (wound: an edge of `joules` through the flesh): for the tools and the tests (tools/maiming.js).
 * `where`: { joint, side } ('neck' with side '').
 */
export function cutOff(world, fighter, where, attacker, joules = 0) {
  const event = { time: world.time, kind: 'landed', attacker: attacker.id, defender: fighter.id, effects: [] };
  // (The trunk: `where.along` up the pelvis-to-neck line, by a plane of `where.normal` in the trunk's frame, level unless
  // given; the blade's travel `where.travel`.)
  if (SEVER_PARTS[where.joint].trunk) {
    if (fighter.trunkCut) return null;
    const normal = vec.normalize(where.normal ?? [0, 1, 0]);
    const along = where.along ?? (where.joint === 'waist' ? 0.3 : 0.6);
    const reach = (fighter.body.segments.trunk.skinRadius * Math.sqrt(1 - normal[1] ** 2)) / normal[1] / fighter.body.lengths.trunk;
    severTrunk(world, fighter, { joint: where.joint, side: '', along, cos: normal[1], lo: along - reach, hi: along + reach, normal }, event, where.travel ?? [0, -1, -3]);
    return world.events.findLast((found) => found.kind === 'severed');
  }
  if (joules > 0) wound(fighter, 'cut', joules, where.joint === 'neck' ? 'head' : 'limb', attacker);
  sever(world, fighter, where, event, [0, -1, -3]);
  return world.events.at(-1);
}

/**
 * Until when (the move's time) a weapon's blow can land: a little past its
 * extension; a couched point to the end of the move, held out braced while
 * the run still carries it on.
 */
/**
 * The work (J) a finisher's point is driven in with past the blow itself (finisher.js FINISHER.profile): a man kneeling
 * bowed over the man on the floor leans `lean` of his weight onto the hilt and pushes with his arm (its strike force) the
 * whole way in, `depth` m, the point held there: a sustained force, which the collision's energy (a thrown point's, spent
 * on meeting him) does not count.
 */
function finisherPress(attacker, weapon, finisher) {
  const push = finisher.lean * attacker.body.massKg * WORLD.gravity + attacker.body.strikeForce[P[`${weapon.main}Hand`]];
  return push * finisher.depth;
}

/**
 * The effective mass a blade strikes with at `distance` along it, moving
 * `relative` to what it meets: the weapon and the arm (and the body, as the
 * move puts it behind the blow) at that point; `along`, how nearly the
 * blow runs along the blade (a thrust). From the saddle the rider's body
 * and, through the saddle, a share of the horse are behind the blow as
 * rigidly as the weapon is coupled to them (mounted.js mountedBehind).
 */
export function bladeStrike(attacker, weapon, punch, relative, distance, at = null) {
  const spec = punch.spec;
  const wspec = weapon.spec;
  const limbs = attacker.body.limbKg;
  const arms = limbs[`${weapon.main}Arm`] + (weapon.twoHanded ? limbs[`${weapon.off}Arm`] : 0);
  // (A finisher's thrust is driven down with the whole weight of the kneeling man behind the dagger: finisher.js.)
  const share = attacker.body.technique * (punch.heavy ? WORLD.heavy.massFactor : 1) * staggerShare(attacker, WORLD.stagger.harm) * (punch.weak ?? 1) * (punch.beaten ?? 1);
  // (On a thrust, no more than his arms' segments bring at their own speeds: armsPaced.)
  const armsKg = Math.min((spec.mass.arm ?? 0) * arms, armsPaced(attacker, weapon, spec, relative)) * share;
  // (His own body's mass, not what he wears: the arms couple the man to the shaft, and the men the share is measured on
  // were unarmoured, WORLD.thrustBody; a harness moves with him but is not driven harder by his arms.)
  // (On a thrust, only as fast as his trunk comes on with the point: bodyPace.)
  const bodyKg = (punch.finisher?.body ?? thrustBodyShare(attacker, weapon, spec) * bodyPace(attacker, spec, relative)) * (attacker.body.bodyMassKg ?? attacker.body.massKg) * share;
  const speed = vec.length(relative);
  const along = speed > 1e-6 ? Math.abs(vec.dot(relative, weapon.dir)) / speed : 0;
  const armLength = attacker.body.lengths.upperArm + attacker.body.lengths.forearmToFist;
  // (Whichever way the blade turns about the grip, what the weapon is coupled to goes with the point.)
  const carried = attacker.mount ? mountedBehind(attacker, spec, relative) * staggerShare(attacker, WORLD.stagger.harm) : 0;
  // A thrust's point that goes in (`at`, how far along the blade it met him) is held there: stopped along the shaft by
  // all that drives it, across it by the shaft turning (weapons.js effectiveMassAt `held`). (From the saddle, what is
  // behind the point is mounted.js's.)
  const held = spec.mode === 'thrust' && at != null && !attacker.mount && pointFirst(wspec, along, at);
  const struck = effectiveMassAt(wspec, armsKg + bodyKg, distance, armLength, along, held);
  // (A weapon art turning the whole body through the blow, `turn`: all of it turns about the spine: physics/arts.js.)
  const turned = turnsWithBlow(spec) ? turningMass(wspec, armsKg, bodyKg, distance, armLength, attacker.body.lengths.shoulderSpan / 2, along) : 0;
  // What strikes rigidly: the weapon alone; the arms, the body and the horse behind it join through joints that give
  // (blowPeak).
  const total = Math.max(struck, turned) + carried;
  return { strikeMass: total, rigidMass: Math.min(effectiveMassAt(wspec, 0, distance, armLength, along, held), total), along };
}

/**
 * The share of his body's mass behind a blow along the weapon (`mass.body` of the move): for a thrust on foot,
 * at least what his step and the grip couple to the point (WORLD.thrustBody): two hands on the shaft lock it to the
 * trunk, one arm alone much less; a short step drives in less of it than a full lunge. From the saddle the rider's
 * body is its own (mounted.js mountedBehind).
 */
function thrustBodyShare(attacker, weapon, spec) {
  const own = spec.mass.body ?? 0;
  if (spec.mode !== 'thrust' || attacker.mount) return own;
  const body = WORLD.thrustBody;
  const step = Math.min(1, (spec.step ?? 0) / body.fullStep);
  return Math.max(own, (weapon.twoHanded ? body.twoHands : body.oneHand) * step);
}

/**
 * Of the body's share behind a thrust (thrustBodyShare), what strikes as if it moved with the point: the trunk comes on at
 * its own pace (the step's, the lunge's), not the hands'. The hands and the shaft meet him at the point's closing speed v,
 * but the trunk at its own speed u along the same line, and it brings only its own kinetic energy, ½·m·u²: as a mass at
 * v it counts (u / v)² of itself (0 for a trunk standing or going back, 1 for one coming on as fast as the point: a rider,
 * whose seat moves at the horse's pace as his lance does). A lunge's centre of mass reaches ~2-3 m/s (fencing lunge
 * kinematics: Gholipour, Tabrizi & Farahmand 2008, J. Sports Sci. 26: 1121-1127; Bottoms, Greenhalgh & Sinclair 2013,
 * J. Sports Sci. Med. 12: 72-77), where a two-handed point lands at 3-7 m/s (Milks et al. 2016: 2.8-6.3): the body's
 * fifth of a man (WORLD.thrustBody) puts ~10-50 J into a thrust, not the ~150-300 J it did when taken to move at the
 * point's own speed (a heavy spear's thrust on foot at 7 m/s measured 280-370 J, a naginata's 470 J; the user's call,
 * 2026-11-11: tens of joules to ~100+ J on foot). His speed against the ground: the man struck stands or steps in a
 * fight's pace, well under the point's.
 */
/**
 * What a thrust's arms bring to the point (kg, as a mass at its closing speed v): each arm's segments at their own speeds
 * along the line of the thrust, as the trunk's are (bodyPace): an arm extending has its shoulder at the trunk's pace, its
 * hand at the point's, its elbow between, and the upper arm's and forearm's masses move as the midpoints of their two
 * ends do: Σ m (u / v)² (each clamped 0..1). An arm thrusting from a still trunk brings ~a third of its mass (the
 * upper arm ~0.25 v, the forearm and hand ~0.75 v: Dempster's segment masses, 1955), where the move's `mass.arm`
 * (0.6-0.75) is how much of it is locked to the shaft at the instant of a blow: it can lock no more than it carries.
 * A hand that only guides the shaft as it slides through it (the front hand of a spear's thrust) brings little. A swing
 * is not paced so (its arms turn with the weapon, effectiveMassAt): Infinity.
 */
function armsPaced(attacker, weapon, spec, relative) {
  const speed = vec.length(relative);
  if (spec.mode !== 'thrust' || speed < 1e-6) return Infinity;
  const pace = (name) => Math.min(1, Math.max(0, vec.dot(point(attacker.v, P[name]), relative) / (speed * speed)));
  const arm = (side) => {
    const [shoulder, elbow, hand] = [pace(`${side}Shoulder`), pace(`${side}Elbow`), pace(`${side}Hand`)];
    return attacker.body.segments[`${side}UpperArm`].mass * ((shoulder + elbow) / 2) ** 2 + attacker.body.segments[`${side}Forearm`].mass * ((elbow + hand) / 2) ** 2;
  };
  return arm(weapon.main) + (weapon.twoHanded ? arm(weapon.off) : 0);
}

function bodyPace(attacker, spec, relative) {
  const speed = vec.length(relative);
  if (spec.mode !== 'thrust' || speed < 1e-6) return 1;
  const trunk = vec.scale(vec.add(point(attacker.v, P.pelvis), point(attacker.v, P.neck)), 0.5);
  return Math.min(1, Math.max(0, vec.dot(trunk, relative) / (speed * speed))) ** 2;
}

export function strikeLiveUntil(spec) {
  return spec.couched ? spec.duration : spec.extendUntil + 0.06;
}

/**
 * How much more an edge brings to its cut than its closing speed alone tells, struck into a part that has a length (a limb,
 * the neck, the trunk), × the energy of the collision. The collision's energy is the blade's closing on the surface it met
 * (its motion along the surface's normal), which is what a blow spends on a part. But an edge, once in, goes on along its own
 * motion across its line, and the part resists it in every direction of that motion, the part along its own length too (a
 * limb or a neck is held at its root, a trunk on its legs): a cut slanting down across a neck or a forearm goes through it
 * by the slanting section its plane takes (the longer, by 1/cos of the slant), with all of the motion square to the edge
 * behind it, as a tameshigiri cutter's kesa stroke through a tatami roll on its stand or the Edo testers' o-kesa (shoulder
 * to hip) through a body (BLADES.trunkCut). The section is already reckoned so: the trunk's by its own slant (trunkSection,
 * over cos(tilt)), a limb's and the neck's bone by how squarely it came (`across`, grazeShare + (1 - grazeShare) x into x
 * crossing, within a tenth of 1/cos(tilt) for every slant from square to near the limb's length). Only the closing was
 * short: a slant of 45 degrees cut with half its energy into half again the section, a third of what it brings in truth;
 * so a diagonal cut, the one that meets the neck and the shoulder, all but never went through. Counted here: the part of
 * the motion square to the edge along the part's length, which the closing left out. The motion round the part (a blade
 * that skims its side) is not: that is the chord a graze takes (`into`). A ball (the head) has no length; a point driven
 * along its line, a haft, none of it.
 */
function edgeAlongPart(defender, capsule, relative, dir, normal) {
  const gain = edgeSlant(defender, capsule, relative, dir, normal);
  // (Steeper than the steepest slant that still parts a trunk, BLADES.trunkCut `steepest`, the blade runs down along the part
  // and out of it, a long shallow gash: its slide along the part is not cut but carried on past it, and only the closing cuts.)
  return gain <= 1 / BLADES.trunkCut.steepest ** 2 ? gain : 1;
}

/** 1 / cos² of the slant an edge comes in at along a part's length (edgeAlongPart): 1 square across it, more the more it runs along it. */
function edgeSlant(defender, capsule, relative, dir, normal) {
  if (capsule.a === capsule.b) return 1;
  const [from, to] = capsuleEnds(defender, capsule);
  const span = vec.sub(to, from);
  if (vec.length(span) < 1e-6) return 1;
  // (Along the part's length as it runs past the surface met: at an end's cap the length goes into the surface, and is the closing.)
  const lengthwise = vec.sub(span, vec.scale(normal, vec.dot(span, normal)));
  if (vec.length(lengthwise) < 1e-6) return 1;
  const along = vec.normalize(lengthwise);
  const square = vec.sub(relative, vec.scale(dir, vec.dot(relative, dir)));
  const closing = -vec.dot(square, normal);
  if (closing <= 1e-6) return Infinity;
  const slide = vec.dot(square, along);
  return 1 + (slide * slide) / (closing * closing);
}

/**
 * A weapon lands. The physics is any strike's: an impulse between the
 * effective mass of weapon and arm at the point of contact and the part
 * struck, the push and recoil from it. The harm splits by what the contact
 * was — blunt, cut (edge across), pierce (point first) — and the armour
 * answers each its own way; plate turns a blade aside. Its haft (WORLD.haft)
 * strikes the same way, slower and lighter where it is, round wood: blunt.
 * Returns whether it cut through (the blade then carries on); null if it did
 * not strike yet (before the drive, or touching too slowly), to be tried again.
 */
function registerWeaponImpact(world, attacker, defender, striker, closest, capsule, normal, time) {
  // The blade that met him, and the stroke it is making (with two blades, each its own).
  const weapon = striker.weapon;
  const punch = strokeOf(attacker, weapon);
  if (!punch) return false;
  const spec = punch.spec;
  if (punch.t > strikeLiveUntil(spec)) return false;
  if (punch.load > 0 || punch.t < spec.windup) return null;
  punch.hits ??= new Set();
  // The haft's blows are its own (`haftHits`): a shaft driven along its length that knocks against him
  // slides on past, and does not stop the head (below).
  const haft = striker.haft;
  const struck = haft ? (punch.haftHits ??= new Set()) : punch.hits;
  // A sweep carries on through what it cuts, but not through a shield or a blade that stopped it.
  // (Any edge that has just cut through a part of him, a hand or an arm at a joint, goes on into what of him is behind it, his
  // trunk under the arm, with what the parting left it: `punch.through`, below. It went on through him as through air.)
  // (Out through a man's trunk or neck, `clear`, it goes on into the next man it meets as it would into his own trunk.)
  const onThrough = !haft && Boolean(punch.through) && (punch.through.id === defender.id || (punch.through.clear && !struck.has(defender.id)));
  if (punch.stopped || (!onThrough && (struck.has(defender.id) || (punch.landed && !spec.sweep)))) return false;
  // (The stump of the limb it parted, its cut end on the blade's own plane, is passed, not met again: STUMP_OF.)
  if (onThrough && capsule.key === punch.through.past) return true;
  const wspec = weapon.spec;
  const main = P[`${weapon.main}Hand`];
  const distance = strikerDistance(striker, closest.s);
  const bladeVelocity = vec.lerp(handVelocityOf(attacker, main), weapon.tipVelocity, distance / wspec.length);
  const struckVelocity = vec.lerp(point(defender.v, capsule.a), point(defender.v, capsule.b), closest.t);
  const relative = vec.sub(bladeVelocity, struckVelocity);
  const closing = -vec.dot(relative, normal);
  if (closing < WORLD.minImpactSpeed) return null;
  // A blade running down along his neck, steeper than a cut that parts it (edgeAlongPart), slides down it onto his shoulder,
  // which it meets the next moment: the blow is the shoulder's (the trunk's), not a graze of the neck's side that spends it.
  if (capsule.neck && !haft && edgeSlant(defender, capsule, relative, weapon.dir, normal) > 1 / BLADES.trunkCut.steepest ** 2) return null;
  struck.add(defender.id);
  // On a curved helmet a blow not square to it skids: less of it goes in, edge and point and weight alike.
  // (An execution's point put to the sights, finisher.js `zone`: put into the slit, not met on the curve of the helm.)
  // (His neck, bladeCapsules, is under the helmet's rim, not its curve.)
  const glance = (punch.finisher?.zone && capsule.key === 'head') || capsule.neck ? { share: 1, twist: 1 } : helmetGlance(defender, capsule, relative, closing);
  // (A finisher's point is driven down with his weight: never slower than `finisher.drive` m/s, however the arm slowed at the floor.)
  const goingIn = Math.max(closing, punch.finisher?.drive ?? 0) * glance.share * (onThrough ? punch.through.keep : 1);

  const body = defender.body;
  const { strikeMass, rigidMass, along } = bladeStrike(attacker, weapon, punch, relative, distance, haft ? null : closest.s);
  // Met across, the weapon is stopped there, head and all, as by any blow; a haft running along its length (a thrust) slides on.
  if (!haft || along < WORLD.haft.slides) punch.landed = true;
  // (A man lying on the floor: it is behind the part, backedMass.)
  const partMass = struckMassOf(defender, capsule, closest.t);
  const struckMass = backedMass(defender, capsule, normal, partMass);
  const reducedMass = (strikeMass * struckMass) / (strikeMass + struckMass);
  const impulse = reducedMass * goingIn * (1 + WORLD.restitution);
  // The energy the collision takes up: what an edge or a point spends going in.
  const energy = 0.5 * reducedMass * goingIn * goingIn;
  // The man played, his deflect fresh and in its window (physics/deflect.js), the blow coming at his front and light enough for
  // his blade: it is deflected, though his blade had not yet come all the way onto it (the press is the parry; the arm's
  // travel is the animation's). Not the AI's: its blade must meet the blow (the clash, bladeClash).
  if (assistedDeflect(world, attacker, punch, defender)) {
    punch.stopped = true;
    const big = bigDeflect(defender, world.time);
    const event = { time: world.time, kind: 'deflect', fighter: defender.id, byPlayer: Boolean(defender.player), attacker: attacker.id, punch: punch.type, weapon: defender.weapon.kind, point: closest.onFirst, normal, impulse, energy, parts: ['blade', weaponPart(weapon, distance)], slide: relative, assisted: true, effects: [`deflected with the ${defender.weapon.spec.label.toLowerCase()}`] };
    world.pendingImpulses.push({ fighter: attacker, shares: [[main, 1], [P[`${weapon.main}Elbow`], 0.5]], direction: normal, impulse });
    reel(world, attacker, energy, event);
    if (big) throwDownOpen(world, attacker, event);
    world.events.push(event);
    if (world.ear) soundEvent(world, 'clash', { at: closest.onFirst, speed: goingIn, a: 'blade', b: weaponPart(weapon, distance), mass: Math.max(wspec.mass ?? 1, defender.weapon.spec.mass ?? 1), deflect: true, byPlayer: Boolean(defender.player), big, energy });
    return false;
  }
  // The haft: round wood, no edge and no point; the pommel: all blunt.
  // (A war hammer swung beak first, `beak`: its spike behind the head leads, the weapon's `beak` mix, physics/arts.js beakMix.)
  const beak = !haft && spec.beak && wspec.beak ? beakMix(wspec) : null;
  const mix = haft ? { blunt: WORLD.haft.blunt, cut: 0, pierce: 0 } : spec.hilt ? hiltMix() : beak ?? harmMix(wspec, spec.mode, along, closest.s);
  const contactSeconds = haft ? WORLD.haft.contactSeconds : wspec.contactSeconds;
  // A dagger driven into a man lying helpless: all point, little blunt (finisher.js).
  if (punch.finisher) mix.blunt *= punch.finisher.blunt;
  // An edge or point turned off true (punch.edgeTilt) bites as much as it is square: the rest lands as the flat.
  // A trained hand draws the edge through the cut and drives the point straight (WORLD.skill.draw: ± at skill 1 and 0).
  const drawn = 1 + WORLD.skill.draw * 2 * ((attacker.body.skill ?? 0.5) - 0.5);
  mix.cut *= drawn;
  mix.pierce *= drawn;
  const trueEdge = Math.cos(punch.edgeTilt ?? 0) ** 2;
  if (trueEdge < 1) {
    const lost = (mix.cut + mix.pierce) * (1 - trueEdge);
    mix.cut *= trueEdge;
    mix.pierce *= trueEdge;
    mix.blunt = stoppedBlunt(mix.blunt, lost * WORLD.skill.flatBlunt);
  }
  // A dull edge is a wider one: it parts less of what it meets, the rest lands as the flat (physics/wear.js bluntEdge).
  if (!haft) bluntEdge(weapon, mix);
  // (Armour hung beside a raised arm, the sode, has swung off it: physics/gaps.js hungOff.)
  const hung = hungOff(defender, capsule.key);
  const swungOff = hung && world.random() < hung.share;
  const contactPoint = vec.add(closest.onSecond, vec.scale(normal, capsule.radius));
  // What the armour there has left from the blows it has taken at that spot (physics/armourwear.js): laces cut, rings split, a
  // piece fallen. (Not the armour hung off a raised arm: the blow meets what is under it.)
  const wornSpot = swungOff ? null : armourSpotAt(defender, capsule.key, closest.t, normal, armourPieceAt(body.gear, capsule.key, closest.t), capsule.radius);
  const worn = armourWornAt(defender, wornSpot);
  const covered = swungOff ? hung.under : wornProtection(body.gear, capsule.key, protectionAt(body.gear, capsule.key, closest.t), worn);
  // Into a gap in rigid armour (BLADES.gaps): only where there is one (physics/gaps.js gapZoneAt: the armpit, the groin, the
  // throat, the sights, the bend of a joint; never the middle of the breast, the back or the crown), then only what is under it, and no glance.
  const rigid = rigidAt(covered, body.gear) && mix.cut + mix.pierce > 0.2;
  // (An execution's point, placed through the sights of the helm of a man standing broken open before him: finisher.js `zone`,
  // the sights wherever on the helm it is first met, as the hand puts it there.)
  // (His neck, bladeCapsules, is the neck's gap wherever on it the blow lands, found as any gap is; missing it, the blow meets
  // what rides with the helmet over the neck, the shikoro, the aventail, the bevor and gorget, as the helmet's own.)
  const neckGap = capsule.neck && !gapsOf(body.gear).closed?.includes('neck') ? 'neck' : null;
  const gapZone = rigid ? (capsule.neck ? neckGap : punch.finisher?.zone && capsule.key === 'head' ? punch.finisher.zone : gapZoneAt(defender, capsule.key, contactPoint, normal)) : null;
  // A heavy point that wanders (punch.wander, m) is put into a gap the less often: a gap is a hand's breadth (`size`).
  const placed = BLADES.gaps.size / (BLADES.gaps.size + (punch.wander ?? 0));
  // (A finisher's point is placed, not thrown in a fight: put where the plates part, the visor, the armpit, the throat, it finds
  // the gap `finisher.gap` of the time; put to the middle of the breast, where plate is plate, never.)
  // (A point laid in by a hand on the blade or on the man, `placed`: a weapon art's half-sword or its stab from the hold, as a
  // finisher's is: so often, where a gap is.)
  // (An open face is not found but met: as often as it is bare, whoever strikes it: BLADES.gaps.zones `open`.)
  const bareFace = Boolean(gapZone && BLADES.gaps.zones[gapZone]?.open);
  const gapFound = !gapZone ? 0 : bareFace ? gapChance(body.gear, gapZone, spec.mode) : (punch.finisher ? punch.finisher.gap : spec.placed ?? gapChance(body.gear, gapZone, spec.mode)) * placed;
  // (A gap his own raised arm has opened is met, not found: physics/gaps.js gapExposure. An edge only where an edge goes.)
  const opened = gapZone && !bareFace && (spec.mode === 'thrust' || BLADES.gaps.zones[gapZone]?.edge) ? gapExposure(defender, capsule.key, gapZone, contactPoint) : 0;
  const found = gapFound > 0 ? (bareFace ? gapFound : gapFound * attacker.body.technique * (0.5 + (attacker.body.skill ?? 0.5))) : 0;
  const intoGap = (found > 0 || opened > 0) && world.random() < opened + (1 - opened) * found;
  // (A row gaping where its laces are cut, or plates shifted: an opening there, met as often as it gapes, as a gap in the lacing.)
  const intoGape = !intoGap && worn.gape > 0 && mix.cut + mix.pierce > 0.2 && world.random() < worn.gape;
  const protection = intoGap ? { ...gapUnder(body.gear, gapZone, covered), deflects: false } : intoGape ? { ...gapUnder(body.gear, 'lacing', covered), deflects: false } : covered;
  const blocked = BLOCKING.has(capsule.key);
  // A brittle edge (obsidian) cuts only as well as it is still sharp.
  const sharp = weapon.edge ?? 1;
  // A point on plate bites only if it meets it near square (BLADES.bite: the cosine of the steepest
  // slant it holds at); slanting, it skids off the curve of the plate (a rounded breastplate, its
  // ridge) and goes in nowhere: it is a shove.
  // (A beak swung into him leads square to the haft: it meets the plate along its own swing, not the weapon's line.)
  const pointLed = spec.mode === 'thrust' || Boolean(beak);
  const facing = beak ? Math.abs(vec.dot(vec.normalize(relative), normal)) : Math.abs(vec.dot(weapon.dir, normal));
  // (A finisher's point is driven square down onto him: it does not skid.) Hard plates under a cloth face that do not
  // turn a blade as bare plate does may still turn a slanting point, within their own `bites` (outfits.js BRIGANDINE_MAKES).
  const bites = protection.deflects ? BLADES.bite : protection.bites;
  const skids = bites > 0 && pointLed && mix.pierce > 0 && facing < bites && !punch.finisher;
  // (The point's share as it came: what of it the armour stops lands as a blow, BLADES.stopped, below.)
  const pointShare = mix.pierce;
  if (skids) {
    // (The impulse is already only what the point brings square to the plate.)
    mix.cut = 0;
    mix.pierce = 0;
  }
  // (The armour's draws, as they come below: the edge's proof, then the point's puncture.)
  const edgeDraw = energy * mix.cut > 0 ? world.random() : 0;
  const pointDraw = mix.pierce > 0 ? world.random() : 0;
  const pointWidth = mix.cut > 0 ? cuttingWidth(pointWidthOf(wspec), protection.cut) : pointWidthOf(wspec);
  // A finisher's point is leaned on as it goes in (finisherPress): the work of that push, as well as the blow's.
  const press = punch.finisher && mix.pierce > 0 ? finisherPress(attacker, weapon, punch.finisher) : 0;
  // A point thrust home loads what carries it along its length, its shaft or its blade (a beak swung in loads the haft
  // across, not along): stopped harder than that carries (in flesh over a hand's depth; on plate it cannot go into, or on
  // a bone under the flesh, within a few cm), it snaps there and drives in only what it bore (physics/wear.js drivePoint).
  // A point that goes through the plate is not stopped on it: the shaft holds while it goes in, and all of it goes (the
  // user's call, 2026-11-09).
  // In past what covers him, it may meet a bone under the flesh (pointOnBone) and be stopped on it.
  const throughPlate = mix.pierce > 0 && pointThrough(energy + press, protection.pierce, pointDraw, pointWidth) > 0;
  const onBone = throughPlate ? pointOnBone(defender, capsule, contactPoint, normal, weapon.dir) : null;
  const stop = throughPlate ? WORLD.wear.stop.flesh : stopIn(protection);
  const driven = !haft && spec.mode === 'thrust' && mix.pierce > 0 ? drivePoint(weapon, attacker, world.time, energy, stop, onBone) : null;
  const goes = driven ? driven.carried : energy;
  // A curved edge slides as it goes in and draws a longer cut through flesh and cloth (weapons.js sliceGain: none through mail or plate).
  const slice = mix.cut > 0 && !haft ? sliceGain(wspec, relative, weapon.dir, distance, protection) : 1;
  // An edge cuts only with what it brings past the armour's proof against it (weapons.js EDGE_PROOF), and of that its share; the
  // rest the armour stopped (below: a blow).
  // (Into a part with a length, a limb, the neck or the trunk, an edge once in cuts along its own motion: edgeAlongPart.)
  const edgeJoules = goes * mix.cut * (driven || haft ? 1 : edgeAlongPart(defender, capsule, relative, weapon.dir, normal));
  const edgeProof = edgeJoules > 0 ? edgeProofOf(protection.cut, edgeDraw) : 0;
  const edgePast = Math.max(0, edgeJoules - edgeProof);
  const cut = edgeThrough(protection.cut, edgePast) * sharp * slice;
  // The point goes through only what it brings past the armour's puncture (weapons.js PUNCTURE, pointThrough): a hand thrust
  // stops on a breastplate, a lance at the gallop goes through it. Stopped, it lands only as its blow (its blunt share, spread
  // as the armour spreads any blow, and its impulse): the shove of a thrust on plate, the jolt of a lance that unhorses.
  const pointJoules = mix.pierce > 0 ? goes + press : 0;
  const pointGoes = pointThrough(pointJoules, protection.pierce, pointDraw, pointWidth);
  // (The press is a push, not a blow: what bursts the rings or the plate is the blow and the push together, but once the
  // point is through he is still leaning on it, and drives it on with all of the push, only the armour's hold on it taken.)
  const pressGoes = pointGoes > 0 ? 1 - PUNCTURE.after * Math.min(PUNCTURE.most, protection.pierce ?? 0) : 0;
  // A shaft or a blade that broke on its point carries into him as a blow only what it bore before it went; the rest of
  // the collision went into breaking it, as a jouster's lance was made to.
  const borne = driven?.snapped ? Math.min(1, driven.carried / energy) : 1;
  const blowJoules = energy * borne;
  const blowImpulse = impulse * Math.sqrt(borne);
  // (Drawn out by a helmet's padding or a rigid shell's, shellStretch.)
  // (The weapon's knock and the push of what is behind it through the joints, blowPeak; drawn out by a helmet's padding
  // or a rigid shell's, shellStretch.)
  // (And by what it meets there on this body: physics/blunt.js guardMeets.)
  const meets = bluntAt(defender, capsule, contactPoint, normal);
  const knockSeconds = contactSeconds * meets.stretch * shellStretch(body.gear, capsule.key, protection);
  const peakForce = blowPeak(blowImpulse, goingIn * Math.sqrt(borne), knockSeconds, rigidMass, strikeMass, struckMass);
  const pierce = (goes * mix.pierce * pointGoes + press * pressGoes) * sharp;
  // A heavy hard head drives part of its blow through armour (`crush`).
  // (Swung cross first, the mordhau's: the quillon's narrow steel end drives through as a hammer's face does, hiltCrush.)
  // (And the point stopped on the armour, skidding or short of going through: a blow on it, BLADES.stopped.)
  const pointStopped = pointShare * (1 - pointGoes) * BLADES.stopped;
  // (And an edge stopped on armour that does not turn it: mail, lamellar, cloth take the blow under it, as a point stopped
  // does; plate turns it, and it glances. So does a rigid helmet (rigidHelmet: a kabuto, a sallet, a morion) whatever the
  // kit's body armour: its steel bowl turns an edge as plate does, though the lamellar or mail under it does not. It took
  // the kit's `deflects`, and an edge stopped on a samurai's kabuto landed as up to a hammer's blow on the brain, 2026-12-02.)
  const turnsEdge = Boolean(protection.deflects) || (capsule.key === 'head' && !capsule.neck && !intoGap && !intoGape && rigidHelmet(body.gear, protection));
  const edgeStopped = !turnsEdge && edgeJoules > 0 ? mix.cut * (Math.min(edgeJoules, edgeProof) / edgeJoules) * BLADES.stopped : 0;
  // (Together no more than a bar's blow, BLADES.stoppedMost: weapons.js stoppedBlunt.)
  const landsBlunt = stoppedBlunt(mix.blunt, pointStopped + edgeStopped);
  const bluntShare = landsBlunt * (1 - (protection.blunt ?? 0) * (1 - (haft ? 0 : spec.hilt === 'cross' ? hiltCrush() : wspec.crush ?? 0)));
  // (An edge always glances off plate; a point that bites square does not.)
  const glanced = skids || (turnsEdge && mix.cut + mix.pierce > 0.2 && !(pointLed && mix.pierce > 0));
  // Glass on steel or hard armour chips.
  if (wspec.brittle && (protection.cut ?? 0) >= BLADES.chipsOn && mix.cut + mix.pierce > 0.2) chip(world, attacker);
  // An edge dulls on what is harder than flesh (its share of the blow, against the armour's hardness), and the blade takes
  // the jar of a blow on armour across it (physics/wear.js).
  let broke = driven?.snapped ? { part: driven.part, reason: driven.reason, driven: true } : null;
  if (!haft) {
    const hardness = armourHardness(protection);
    const edgeShare = mix.cut / Math.max(1e-6, mix.blunt + mix.cut + mix.pierce);
    dullEdge(weapon, attacker, world.time, energy * edgeShare, hardness);
    // (A point that skids off the plate is not driven along its length but bent across at the point: the blade takes the
    // blow as an edge's, the shaft as a blow across it, as a lance that glanced off a breastplate was bent and often broke.)
    const bent = pointLed && !skids ? null : strainBlade(weapon, attacker, world.time, energy * hardness);
    if (bent && !broke) broke = { part: 'blade', reason: bent };
    const bowed = skids && !broke ? strikeShaft(weapon, attacker, world.time, energy) : null;
    if (bowed) broke = { part: 'shaft', reason: bowed };
  }
  // Whether he was already out when it came (a man lying dead is not cut apart): before this blow's own consequences, so the
  // blow that knocks him cold or breaks his skull with its weight (bluntConsequences, below) still cuts with its edge. (It was
  // asked after them: a cut on the neck heavy enough to stun took the head off only if it did not also knock him out.)
  const wasOut = defender.state === 'out';
  const event = {
    time: world.time, kind: blocked ? 'blocked' : 'landed', attacker: attacker.id, defender: defender.id, weapon: weapon.kind, mode: spec.mode,
    off: weapon === attacker.offWeapon || undefined, riposte: attacker.punch?.riposte || undefined,
    punch: punch.type, target: capsule.key, neck: capsule.neck || undefined, speed: closing, impulse, force: peakForce, headDeltaV: 0, effects: [],
    point: contactPoint, normal, edge: [weapon.dir[0], weapon.dir[1], weapon.dir[2]], travel: relative, harm: bluntShare, cut, pierce, pointJoules, pointGoes, energy, along, at: closest.s, strikeMass, bluntMix: mix.blunt, slice: slice === 1 ? undefined : slice,
    edgeShare: (mix.cut + mix.pierce) / Math.max(1e-6, mix.blunt + mix.cut + mix.pierce), haft: haft || undefined,
    gapZone: gapZone ?? undefined,
    // (How far along the part it met him: past coverage.js ARMOUR_COVER.handFrom of a forearm, his hand.)
    struckAt: closest.t,
  };
  if (intoGape) event.gapZone = 'lacing';
  // Where the last blow met him (drawing: the hung armour near it is knocked swinging, armourwearview.js).
  defender.blowAt = { time: world.time, point: contactPoint, travel: relative, impulse };
  // What the blow did to the armour at that spot (not where it went into a gap past it, the armpit, the throat; into the lacing
  // it went through the laces): an edge on the cords, a point, the jar.
  if (wornSpot && !(intoGap && gapZone !== 'lacing') && !worn.gone) {
    const work = wearWork(wornSpot.construction, { edge: edgeJoules, point: pointJoules, blunt: blowJoules * mix.blunt, travel: relative, up: vec.normalize(vec.sub(point(defender.x, P.neck), point(defender.x, P.pelvis))) });
    wearArmour(world, defender, wornSpot, work, { point: contactPoint, velocity: struckVelocity, along: relative });
  }
  // A cut on the helmet takes what is fixed on it (a crest) away, whatever the helmet turns.
  if (capsule.key === 'head') cutOffHeadgear(world, defender, event, energy * mix.cut, contactPoint);
  const concentration = Math.sqrt(WORLD.contactSeconds / contactSeconds);
  // (A blunt head's face: a club's, a mace's; an edge's flat or a haft is no striking face of its own.)
  // (On the head under a rigid shell, none: the helmet meets the face and spreads it over the skull through its padding, as
  // a pendulum's broad face would, rigidHelmet. A dent passes on only its `crush` share, bluntShare.)
  const shelled = capsule.key === 'head' && rigidHelmet(body.gear, protection);
  const face = !haft && !shelled && mix.blunt >= mix.cut + mix.pierce ? wspec.face ?? wspec.radius : null;
  // What its head crushes under it (BLADES.crushTrauma), by how its face presses in against the pendulum's (BLADES.crushFace):
  // a blunt weapon's head (bluntHeaded: a mace, a club, a hammer, a bat); a blade's flat or a spear's shaft crushes as before.
  const crushing = blowJoules * bluntShare * BLADES.crushTrauma * (bluntHeaded(wspec) ? contactStress(face, BLADES.crushFace) : 1);
  const brainHarm = capsule.key === 'head' ? brainShare(landsBlunt, shelled, haft ? 0 : spec.hilt === 'cross' ? hiltCrush() : wspec.crush ?? 0, body.gear.helmet?.padding ?? 0) : bluntShare;
  bluntConsequences(world, attacker, defender, capsule, event, { impulse: blowImpulse, joules: blowJoules * bluntShare, struckMass: partMass, peakForce, harm: bluntShare, brainHarm, blocked, rotation: wspec.rotation * glance.twist, side: weapon.main, concentration, crushing, face, meets });
  if (glanced) {
    // Off the plate: the blade is turned along it.
    const across = vec.sub(relative, vec.scale(normal, vec.dot(relative, normal)));
    if (vec.length(across) > 1e-6) world.pendingImpulses.push({ fighter: attacker, shares: [[main, 1]], direction: vec.normalize(across), impulse: impulse * BLADES.glanceShare });
    event.effects.push('glanced off the plate');
    world.events.push({ time: world.time, kind: 'glance', fighter: defender.id, point: contactPoint, normal });
  }
  if (intoGap) event.effects.push('into a gap in the armour');
  // (Which gap, and whether his own raised arm opened it: physics/gaps.js gapExposure.)
  if (intoGap) Object.assign(event, { gap: gapZone, opened: opened > 0 });
  if (glance.share < WORLD.helmet.glancedBelow) event.effects.push('glanced off the helmet');
  // An edge or a point that gets through the armour injures the part it is in (addDamage: the part's health; the head's
  // and the trunk's are his life). On a limb the flesh it cuts weakens it (BLADES.bone.flesh of it) and the bone, as far
  // as it reaches it (BLADES.bone: by its force, and by how squarely across the limb it came), breaks it. Only a deep
  // one bleeds (wound: BLADES.bleed), and slowly; one to the bone of the thigh or the upper arm opens the artery there.
  const limb = capsule.key !== 'head' && capsule.key !== 'trunk';
  // How squarely it came, one measure for every rule that asks (severing, notching and breaking the bone, the limb's
  // weakening, the artery): an edge by how straight into the part it was moving (its motion against the surface's
  // normal) times how straight across the part's length the plane it sweeps lies; a point by how straight its own line
  // goes into the part. A glancing edge takes a chord of the section, the flesh and the side of the bone; one drawn along
  // the limb opens it lengthwise; a point skidding along the surface goes in under the skin, not to the bone. (It was the
  // blade's distance from the part's axis at the first touch, where the blade is at the surface: ~0 for nearly every
  // blow, so every cut and every thrust counted as a graze, BLADES.bone grazeShare.)
  const [axisFrom, axisTo] = capsuleEnds(defender, capsule);
  const axis = vec.length(vec.sub(axisTo, axisFrom)) > 1e-6 ? vec.normalize(vec.sub(axisTo, axisFrom)) : [0, 1, 0];
  const speed = vec.length(relative);
  const into = speed > 1e-6 ? Math.max(0, -vec.dot(relative, normal) / speed) : 0;
  const sweep = vec.cross(weapon.dir, relative);
  const crossing = vec.length(sweep) > 1e-9 ? Math.abs(vec.dot(vec.normalize(sweep), axis)) : 0;
  const squarely = into * crossing;
  const pointSquarely = Math.max(0, -vec.dot(weapon.dir, normal));
  event.square = squarely;
  // (What of the limb's flesh lies between the skin and the bone where it went in: half its section's, physics/lodge.js
  // lodgeDepth.)
  const limbLeft = limb && !defender.severedCapsules?.has(capsule.key) ? limbResistance(defender, limbSection(capsule, closest.t), capsule.key) : null;
  const near = limbLeft ? limbLeft.flesh / 2 : null;
  const flesh = BLADES.bone.flesh;
  const toBone = (joules, square) => (limb ? flesh + (1 - flesh) * boneShare(joules, square, near) : 1);
  // An edge that cannot bite deep (`cleave`: obsidian flakes in a wooden groove) opens the flesh but takes less of the bone.
  const cleaving = cut * (wspec.cleave ?? 1);
  let bleeds = 0;
  // (A limb an edge or a point has gone into: broken later, its vessel is torn, not cut clean: breakJoint.)
  if (limb && (cut > 0.5 || pierce > 0.5)) (defender.cutParts ??= new Set()).add(capsule.key);
  if (cut > 0.5) {
    bleeds += wound(defender, 'cut', cut, capsule.key, attacker);
    addDamage(defender, capsule.key, cut / 6, false, toBone(cleaving, squarely));
    event.effects.push(cut > 40 ? 'deep cut' : 'cut');
  }
  if (pierce > 0.5) {
    bleeds += wound(defender, 'pierce', pierce, capsule.key, attacker);
    addDamage(defender, capsule.key, pierce * (limb ? 0.25 : BLADES.pierceTrauma), false, toBone(pierce, pointSquarely));
    event.effects.push(pierce > 25 ? 'run through' : 'stabbed');
  }
  let through = false;
  // (The trunk: the section the blade's sweep takes through it, trunkSection; a limb or the neck: the joint it is at.)
  const joint = !wasOut && cut > 0 ? (capsule.key === 'trunk' ? trunkSection(defender, contactPoint, weapon.dir, relative, wspec.length) : jointAt(defender, capsule, closest.t, contactPoint)) : null;
  // (Through a limb's or the neck's bone only as much of the edge's energy as came square across it: `squarely`, above.
  // The trunk by its own section.)
  const across = (limb || joint?.joint === 'neck') && joint ? BLADES.bone.grazeShare + (1 - BLADES.bone.grazeShare) * squarely : 1;
  const needs = joint ? severThreshold(defender, joint, limb ? capsule.key : null, across) : Infinity;
  const severs = Boolean(joint && cleaving > needs && !defender.severed?.some((done) => done.side === joint.side && done.joint === joint.joint));
  // (What parting it there took, J, and the section it was: for the log and the tools.)
  if (joint) Object.assign(event, { sectionJ: needs, section: joint.along !== undefined ? `${joint.along.toFixed(2)}/${joint.cos.toFixed(2)}` : joint.joint });
  // (A limb cut off opens its vessel as the stump: sever, maiming.js.)
  const artery = BLADES.bleed.artery;
  if (!severs && limbLeft && ARTERY_SEGMENTS.has(capsule.key.slice(1)) && reachesArtery(defender, capsule, closest, contactPoint, normal, weapon.dir, limbLeft, cleaving * (BLADES.bone.grazeShare + (1 - BLADES.bone.grazeShare) * squarely), pierce * pointSquarely)) {
    openVessel(defender, artery.seconds, attacker);
    bleeds += 1;
    event.effects.push(capsule.key.endsWith('Thigh') ? 'the femoral artery opened' : 'the brachial artery opened');
  }
  // (Whether this blow opened a wound that bleeds: most do not.)
  event.bleeds = bleeds > 0 || severs;
  // What the section it went into had left to give, before this blow: how deep it is in if it stops there (physics/lodge.js).
  const sectionLeft = severs || glanced || blocked || haft || wasOut || defender.halves || (cut <= 0.5 && pierce <= 0.5) ? null
    : capsule.key === 'trunk' ? trunkResistance(defender, joint?.along !== undefined ? joint : trunkLevelAt(defender, contactPoint))
    : limb ? (defender.severedCapsules?.has(capsule.key) ? null : limbResistance(defender, limbSection(capsule, closest.t), capsule.key)) : skullLeft(BODY.toughness);
  if (!wasOut) {
    // An edge in a limb that does not take it off: into the flesh, and the bone as far as it reaches (cutIntoLimb).
    if (!severs && limb && cleaving > 0.5 && !defender.severedCapsules?.has(capsule.key)) cutIntoLimb(world, defender, capsule, closest.t, cleaving, squarely, event);
    // (And in the trunk: what it parted of the section stays, cutIntoTrunk.)
    if (!severs && joint?.along !== undefined && cleaving > 0.5) cutIntoTrunk(defender, joint, cleaving);
    if (!severs && capsule.key === 'trunk' && cleaving > 0.5) {
      // Short of parting him, it is in him as deep as it went (physics/lodge.js lodgeDepth, from what the section had):
      // into the spine, it has passed the great vessels that lie along it (the aorta and the vena cava on the lumbar and
      // thoracic bodies), which bleed him as a point through them does (BLADES.vital.seconds).
      if (sectionLeft) {
        const trunk = defender.body.segments.trunk;
        const went = lodgeDepth(sectionLeft, trunk.skinRadius * 0.78, trunk.boneRadius, cleaving, 0);
        event.depth = went.depth;
        if (went.bone > 0) {
          event.effects.push('the bone cut into');
          if (!defender.body.gear.machine) {
            openVessel(defender, BLADES.vital.seconds, attacker);
            event.bleeds = true;
          }
        }
      }
    }
    if (severs) {
      if (joint.along !== undefined) severTrunk(world, defender, joint, event, bladeVelocity);
      else sever(world, defender, joint, event, bladeVelocity);
      through = true;
    } else if (pierce > BLADES.lethalPierce * BODY.toughness && vital(defender, capsule, contactPoint)) {
      if (capsule.key === 'head') {
        // Through the brain: the head's fatal injury (its health with it, as the skull broken is: sufferInjuries).
        defender.trauma ??= {};
        defender.trauma.head = Math.max(defender.trauma.head ?? 0, WORLD.injury.headFatal);
        defender.damage.head = 1;
        defender.damageVersion += 1;
        knockOut(world, defender, event, 'stabbed through the head', 'killed');
      } else {
        // Through the heart or the great vessels: most of the chest's health gone at once (it kills, with what he has
        // taken there already or the next blow), and the vessels bleed him to collapse in BLADES.vital.seconds.
        injure(defender, 'trunk', BLADES.vital.organ * WORLD.injury.trunkFatal);
        defender.damage.trunk = 1;
        defender.damageVersion += 1;
        openVessel(defender, BLADES.vital.seconds, attacker);
        event.bleeds = true;
        event.effects.push('stabbed through the chest');
      }
    }
  }
  if (BLOCKING.has(capsule.key)) for (const held of heldBlades(defender)) if (capsule.key.startsWith(held.main)) strainGrip(world, defender, impulse * BLADES.armHitShare, vec.scale(normal, -1), held);
  // A weapon is jarred by what it hit (least when it cut straight through); one held fast, a couched lance, takes it along
  // its shaft into the arm and the body.
  if (!wspec.heldFast && !broke) strainGrip(world, attacker, impulse * (through ? 0.05 : glanced ? 0.3 : 0.15), [0, 0, 0], weapon);
  const recoil = [[main, 1], [P[`${weapon.main}Elbow`], 0.7], [P[`${weapon.main}Shoulder`], 0.35]];
  if (weapon.twoHanded) recoil.push([P[`${weapon.off}Hand`], 0.8]);
  pushBack(world, attacker, defender, capsule, closest, contactPoint, normal, blowImpulse, bluntShare, blocked, spec, recoil, time, event, through ? 0.4 : 1);
  // A weapon art's hook or reap (`hook`) caught on his leg: drawn on with the arms (physics/arts.js hookPull).
  if (spec.hook && (!haft || spec.hook === 'reap') && /Thigh|Shank/.test(capsule.key)) hookLeg(world, attacker, defender, capsule.key[0], spec.hook === 'reap' ? relative : null, event);
  if (broke) event.effects.push(`the ${wspec.label.toLowerCase()}'s ${broke.part} ${broke.reason}`);
  world.events.push(event);
  // An edge or a point that went in and stopped is held in the wound, and he loses it there (physics/lodge.js): the stroke
  // ends with it.
  // (An execution's point home in the gap is left in him: lodge.js executionLodges.)
  const executed = executionLodges(attacker, punch, weapon, capsule, pierce, cleaving);
  if (sectionLeft && !broke && lodgeBlade(world, attacker, defender, weapon, capsule, closest.t, contactPoint, { left: sectionLeft, cleaving, pierce, distance, travel: relative, event, force: executed })) punch.stopped = true;
  // (Broken on its point, it went where it bowed: breakWeapon's `at` null.)
  if (broke) breakWeapon(world, attacker, weapon, broke.part, broke.reason, broke.driven ? null : contactPoint);
  // Cut through, the blade goes on into him (above) at the speed its energy less the work of the parting (`needs`) and of the
  // armour it cut on the way in leaves it: of the edge's energy as it came (`edgeFull`, what it would have cut with in bare
  // flesh), the share still unspent (cleaving - needs), the speed by its root. (It was the parting's work against the
  // collision's energy alone, without the edge's own gains, edgeAlongPart and the draw, that `cleaving` and `needs` are
  // counted with: a cut that took an arm off at the shoulder with three quarters of its edge to spare went on into the
  // trunk with a quarter of its speed.) Through the trunk or the neck it is out of him on the far side (`clear`): it goes on
  // along its way into whatever is next there, another man, as through a limb into the trunk behind it (the Edo testers'
  // futatsu-dō and mitsu-dō, two and three bodies at a cut).
  if (!haft) {
    const edgeFull = edgeJoules * sharp * slice * (wspec.cleave ?? 1);
    punch.through = through ? {
      id: defender.id, keep: Math.sqrt(Math.min(1, Math.max(0, cleaving - needs) / Math.max(1e-6, edgeFull))) * (onThrough ? punch.through.keep : 1),
      past: STUMP_OF[joint.joint] ? `${joint.side}${STUMP_OF[joint.joint]}` : undefined,
      clear: joint.along !== undefined || joint.joint === 'neck',
    } : undefined;
  }
  if (world.ear) {
    soundHit(world, defender, attacker, capsule.key, contactPoint, { energy, impulse, striker: weaponStriker(mix), deltaV: blocked ? 0 : impulse / partMass });
    // (A cut through at a joint is logged by sever; a point's severity is how near it came to running him through.)
    if (cut > 0.5 && !through) soundWound(world, defender, 'cut', cutSeverity(cut), contactPoint);
    if (pierce > 0.5) soundWound(world, defender, 'stab', Math.min(1, pierce / (BLADES.lethalPierce * BODY.toughness)), contactPoint);
  }
  return through;
}

// What part of the striker a blade meets, by striker: the segment it cuts,
// and the joint it can take off near each end of the striker (a = start, b = end).
const BLADE_MEETS = {
  Hand: { segment: 'Forearm', at: 1, joint: 'wrist' },
  Elbow: { segment: 'Forearm', at: 0, joint: 'elbow' },
  Knee: { segment: 'Thigh', at: 1, joint: 'knee' },
};

/**
 * A fist, foot, elbow or knee runs into a blade held in its way. The strike
 * is stopped; how hard it drove in, against the blade and the arm behind
 * it, is the collision; an edge met across cuts as deep as that, and a hand
 * or foot driven onto it can come off. The blade's owner has fended it off.
 */
function registerBladeBlock(world, attacker, defender, striker, closest, away, weapon = defender.weapon) {
  const punch = attacker.punch;
  const striking = punch && punch.spec.path !== 'blade' && punch.spec.limb === striker.key && !punch.landed && punch.t <= punch.spec.extendUntil + 0.06;
  const along = weapon.spec.strikeFrom + closest.t * (weapon.spec.length - weapon.spec.strikeFrom);
  const strikeVelocity = vec.lerp(point(attacker.v, striker.a), point(attacker.v, striker.b), closest.s);
  const bladeVelocity = vec.lerp(handVelocityOf(defender, P[`${weapon.main}Hand`]), weapon.tipVelocity, along / weapon.spec.length);
  const relative = vec.sub(strikeVelocity, bladeVelocity);
  const closing = -vec.dot(relative, away);
  if (closing < WORLD.minImpactSpeed) return;
  // Both fists, a forearm and a weapon can touch one blade in the same instant: that is one meeting, not several.
  const pairKey = `${defender.id}`;
  attacker.bladeMet ??= {};
  if (world.time - (attacker.bladeMet[pairKey] ?? -Infinity) < 0.15) return;
  attacker.bladeMet[pairKey] = world.time;
  const side = striker.side;
  const limbs = attacker.body.limbKg;
  const strikeMass = striking
    ? (punch.spec.mass.arm ?? 0) * limbs[`${side}Arm`] + (punch.spec.mass.leg ?? 0) * limbs[`${side}Leg`] + (punch.spec.mass.body ?? 0) * attacker.body.massKg
    : striker.shin ? limbs[`${side}Leg`] * 0.4 : limbs[`${side}Arm`] * 0.4;
  const armLength = defender.body.lengths.upperArm + defender.body.lengths.forearmToFist;
  const bladeMass = effectiveMassAt(weapon.spec, defender.body.limbKg[`${weapon.main}Arm`] * 0.6, along, armLength);
  const reduced = (strikeMass * bladeMass) / (strikeMass + bladeMass);
  const impulse = reduced * closing * (1 + WORLD.restitution);
  const energy = 0.5 * reduced * closing * closing;
  const speed = vec.length(relative);
  // (A dull edge parts less: physics/wear.js bluntEdge.)
  const mix = bluntEdge(weapon, harmMix(weapon.spec, 'swing', speed > 1e-6 ? Math.abs(vec.dot(relative, weapon.dir)) / speed : 0, closest.t));
  // A padded glove takes some of an edge.
  const padded = striker.key.endsWith('Hand') && glovedFists(attacker.body.inputs) ? 0.6 : 1;
  const meets = striker.shin ? { segment: 'Shank', at: closest.s, joint: closest.s > 0.6 ? 'ankle' : 'knee' } : BLADE_MEETS[striker.key.slice(1)];
  const limbKey = `${side}${meets.segment}`;
  const cut = energy * mix.cut * padded * (1 - (protectionAt(attacker.body.gear, limbKey).cut ?? 0));
  const contactPoint = closest.onSecond;
  const event = {
    time: world.time, kind: 'bladeBlock', attacker: defender.id, defender: attacker.id, punch: punch?.type, target: limbKey, weapon: weapon.kind,
    speed: closing, impulse, force: 0, headDeltaV: 0, cut, pierce: 0, energy, effects: [], point: contactPoint, normal: vec.scale(away, -1),
  };
  if (striking) {
    punch.landed = true;
    punch.stopped = true;
    event.effects.push('fended off');
  }
  if (cut > 0.5) {
    wound(attacker, 'cut', cut, limbKey, defender);
    addDamage(attacker, limbKey, cut / 6, false);
    event.effects.push(cut > 25 ? 'deep cut' : 'cut');
    if (attacker.state !== 'out' && cut * (weapon.spec.cleave ?? 1) > severThreshold(attacker, { joint: meets.joint, side })) sever(world, attacker, { joint: meets.joint, side }, event, vec.scale(relative, -1));
  }
  const chain = striker.shin ? [[P[`${side}Foot`], 1], [P[`${side}Knee`], 0.7]] : (RECOIL[striker.key.slice(1)] ?? RECOIL.Hand).map(([part, share]) => [P[`${side}${part}`], share]);
  world.pendingImpulses.push({ fighter: attacker, shares: chain, direction: away, impulse });
  world.pendingImpulses.push({ fighter: defender, shares: [[P[`${weapon.main}Hand`], 1], [P[`${weapon.main}Elbow`], 0.6]], direction: vec.scale(away, -1), impulse });
  strainGrip(world, defender, impulse * 0.3, [0, 0, 0], weapon, along);
  world.events.push(event);
  // Heard: the limb driven onto the blade (the blade is what strikes it), and the cut it took.
  if (world.ear) {
    soundHit(world, attacker, defender, limbKey, contactPoint, { energy, impulse, striker: 'blade' });
    if (cut > 0.5) soundWound(world, attacker, 'cut', cutSeverity(cut), contactPoint);
  }
}

/**
 * A strike meets a shield: stopped there. The momentum goes into the shield
 * arm and the body braced behind it; the arm takes a little of the harm.
 */
function registerShieldImpact(world, attacker, defender, striker, disc, hit, away) {
  // A blade's own stroke (with two blades, each its own); a limb's, the strike if it is that limb's.
  const punch = striker.weapon ? strokeOf(attacker, striker.weapon) : attacker.punch;
  const weaponStrike = Boolean(striker.weapon && punch);
  if (!punch || punch.landed || (!striker.weapon && punch.spec.path === 'blade') || (!weaponStrike && punch.spec.limb !== striker.key) || (weaponStrike ? punch.t > strikeLiveUntil(punch.spec) : punch.t > punch.spec.extendUntil + 0.06) || (weaponStrike && punch.t < punch.spec.windup)) return;
  // Obsidian on a steel shield chips.
  if (weaponStrike && defender.shield?.spec.look === 'steel') chip(world, attacker);
  const spec = punch.spec;
  let strikeMass;
  const strikeVelocity = strikerVelocity(attacker, striker, hit.along);
  if (striker.weapon) {
    const weapon = striker.weapon;
    const distance = strikerDistance(striker, hit.along);
    const arms = attacker.body.limbKg[`${weapon.main}Arm`] + (weapon.twoHanded ? attacker.body.limbKg[`${weapon.off}Arm`] : 0);
    const armMass = ((spec.mass.arm ?? 0) * arms + thrustBodyShare(attacker, weapon, spec) * bodyPace(attacker, spec, vec.sub(strikeVelocity, point(defender.v, P.lHand))) * attacker.body.massKg) * attacker.body.technique * (punch.heavy ? WORLD.heavy.massFactor : 1) * staggerShare(attacker, WORLD.stagger.harm) * (punch.weak ?? 1);
    const moving = vec.sub(strikeVelocity, point(defender.v, P.lHand));
    const speed = vec.length(moving);
    const along = speed > 1e-6 ? Math.abs(vec.dot(moving, weapon.dir)) / speed : 0;
    strikeMass = effectiveMassAt(weapon.spec, armMass, distance, attacker.body.lengths.upperArm + attacker.body.lengths.forearmToFist, along);
  } else {
    const side = striker.side;
    strikeMass = (spec.mass.arm ?? 0) * attacker.body.limbKg[`${side}Arm`] + (spec.mass.leg ?? 0) * attacker.body.limbKg[`${side}Leg`] + (spec.mass.body ?? 0) * attacker.body.massKg;
  }
  const relative = vec.sub(strikeVelocity, point(defender.v, P.lHand));
  const closing = -vec.dot(relative, away);
  // Too slow to count, or meeting the face at a slant: it glances along it and goes on.
  if (closing < WORLD.minImpactSpeed || closing < WORLD.shield.glance * vec.length(relative)) return;
  const body = defender.body;
  const braced = defender.shield.spec.mass + body.segments.lForearm.mass + body.segments.lUpperArm.mass + body.massKg * 0.3;
  const reduced = (strikeMass * braced) / (strikeMass + braced);
  const impulse = reduced * closing * (1 + WORLD.restitution);
  // (What the meeting takes up, J: what the board and the arm behind it soak.)
  const energy = 0.5 * reduced * closing * closing;
  shieldArmTakes(defender, impulse, braced);
  attacker.stats.blocked += 1;
  const event = {
    time: world.time, kind: 'blocked', attacker: attacker.id, defender: defender.id, punch: punch.type, target: 'shield', speed: closing, impulse, force: 0, headDeltaV: 0,
    effects: ['taken on the shield'], point: hit.point, normal: away, weapon: striker.weapon ? striker.weapon.kind : undefined, energy,
  };
  // The blow wears both (physics/wear.js): the weapon's edge dulls on the shield's face, a point driven into the board loads
  // its shaft (stopped there in a few cm), and the board is hacked by what the blow carries, until it splits.
  const blowMix = weaponStrike ? harmMix(striker.weapon.spec, spec.mode, Math.abs(vec.dot(vec.normalize(relative), striker.weapon.dir)), hit.along) : { blunt: 1, cut: 0, pierce: 0 };
  let broke = null;
  if (weaponStrike) {
    const weapon = striker.weapon;
    dullEdge(weapon, attacker, world.time, energy * blowMix.cut / Math.max(1e-6, blowMix.blunt + blowMix.cut + blowMix.pierce), shieldHardness(defender.shield));
    const driven = spec.mode === 'thrust' && blowMix.pierce > 0 ? drivePoint(weapon, attacker, world.time, energy, WORLD.wear.stop.shield) : null;
    if (driven?.snapped) broke = { part: driven.part, reason: driven.reason };
  }
  const split = hackShield(defender.shield, defender, world.time, energy, blowMix);
  if (broke) event.effects.push(`the ${striker.weapon.spec.label.toLowerCase()}'s ${broke.part} ${broke.reason}`);
  if (split) event.effects.push(`the ${defender.shield.spec.label.toLowerCase()} split`);
  world.pendingImpulses.push({ fighter: defender, shares: [[P.lHand, 1], [P.lElbow, 0.8], [P.lShoulder, 0.5], [P.neck, 0.3], [P.pelvis, 0.2]], direction: vec.scale(away, -1), impulse });
  // Held in line, the shield stops the blow and the stroke ends there (no
  // more driving into it; the arm comes back). If the shield arm gives, the
  // blow drives it aside and goes on, thrown back only by what the arm held.
  let gives = shieldArmGives(world, defender, hit.point, vec.scale(away, -1), impulse, event);
  // A weapon art's hook (`hook`) caught on the rim: the shield drawn aside to him with his arms (physics/arts.js hookPull).
  if (weaponStrike && spec.hook === 'pull') gives = Math.max(gives, hookShield(world, attacker, defender, hit.point, event));
  // A couched point met square on the board does not go through it: if the arm gives, the point goes aside with the shield.
  if (gives === 0 || (weaponStrike && spec.couched)) {
    punch.landed = true;
    punch.stopped = true;
    if (punch.t < spec.extendUntil) punch.t = spec.extendUntil;
  } else punch.drove = true;
  // A block that has met its blow is done: the shield is drawn back to the guard, not pressed after the blade.
  if (defender.defence?.name === 'shieldBlock') defender.defence = null;
  const recoil = striker.weapon ? [[P[`${striker.weapon.main}Hand`], 1], [P[`${striker.weapon.main}Elbow`], 0.6]] : (RECOIL[spec.limb.slice(1)] ?? RECOIL.Hand).map(([part, share]) => [P[`${striker.side}${part}`], share]);
  world.pendingImpulses.push({ fighter: attacker, shares: recoil, direction: away, impulse: impulse * (1 - gives) });
  // (A weapon held fast, a couched lance, takes the jar along its shaft.)
  if (striker.weapon && !striker.weapon.spec.heldFast && !broke) strainGrip(world, attacker, impulse * 0.25, [0, 0, 0], striker.weapon);
  world.events.push(event);
  // (`parts`, `slide`: as the weapons' clash, for the picture: a steel edge on a board throws no sparks.)
  if (striker.weapon) world.events.push({ time: world.time, kind: 'clash', fighter: defender.id, point: hit.point, normal: away, impulse, parts: [weaponPart(striker.weapon, Infinity), shieldCovering(defender.shield)], slide: relative });
  if (broke) breakWeapon(world, attacker, striker.weapon, broke.part, broke.reason, null);
  // Heard: the blow on the shield's face, braced behind it when he meant the block.
  if (world.ear) {
    const strikerKind = striker.weapon ? (spec.mode === 'thrust' && (striker.weapon.spec.harm?.thrust?.pierce ?? 0) > 0 ? 'point' : weaponPart(striker.weapon, Infinity)) : striker.bash ? 'shield' : limbStriker(spec.limb);
    soundHit(world, defender, attacker, 'shield', hit.point, { energy, impulse, striker: strikerKind, covering: shieldCovering(defender.shield), braced: defender.defence?.name === 'shieldBlock' });
  }
  // Hacked apart, the board is gone from his arm.
  if (split) {
    breakShield(world, defender);
    return;
  }
  // Each blow strains the shield's hold on his arm, the more the further
  // from the grip it lands (it twists the shield there); past it, it is torn off.
  const shield = defender.shield;
  const offCentre = vec.length(vec.sub(hit.point, disc.centre)) / disc.radius;
  const hold = WORLD.shield.wrench * (shield.spec.hold ?? 1) * (body.motorForce[P.lHand] / WORLD.recoil.reference);
  shield.strain = (shield.strain ?? 0) + (impulse * (1 + offCentre)) / hold;
  const armHarm = shield.spec.armHarm;
  if (shield.strain >= 1) dropShield(world, defender, 'wrenched', vec.scale(away, (-impulse * 0.3) / shield.spec.mass));
  // (The arm behind the board, by the bone rule of any forearm: shieldArmBreaks.)
  shieldArmBreaks(world, defender, impulse, armHarm, striker.weapon ? striker.weapon.spec.contactSeconds ?? WORLD.contactSeconds : WORLD.contactSeconds, event);
}

/** The speed of a striking limb or blade at a point along it (`along`, 0-1 of its striking length). */
function strikerVelocity(attacker, striker, along) {
  if (!striker.weapon) return vec.lerp(point(attacker.v, striker.a), point(attacker.v, striker.b), along);
  const weapon = striker.weapon;
  const distance = strikerDistance(striker, along);
  return vec.lerp(handVelocityOf(attacker, P[`${weapon.main}Hand`]), weapon.tipVelocity, distance / weapon.spec.length);
}

/**
 * A blow on the shield turns the shield arm about the shoulder. The arm holds
 * the shield in line against up to its force at the hand × its length for the
 * moment the blow takes; past that it gives: the rest of the blow throws the
 * shield arm out of line, and the guard is open until he has it back. The
 * share of the blow the arm could not hold (0 if it held).
 */
export function shieldArmGives(world, defender, at, direction, impulse, event) {
  const body = defender.body;
  const lever = vec.length(vec.cross(vec.sub(at, point(defender.x, P.lShoulder)), direction));
  const moment = impulse * lever;
  // Braced for it (a block he means), the arm holds with its full strength; in his guard, with what he has ready.
  const braced = defender.defence?.name === 'shieldBlock' ? 1 : WORLD.shield.unbraced;
  const held = body.strikeForce[P.lHand] * (body.lengths.upperArm + body.lengths.forearmToFist) * WORLD.shield.holdSeconds * braced * Math.max(0.2, defender.motorScale);
  if (moment <= held) return 0;
  const gives = 1 - held / moment;
  world.pendingImpulses.push({ fighter: defender, shares: [[P.lHand, 1], [P.lElbow, 0.5]], direction, impulse: impulse * gives });
  defender.shieldOpen = world.time + WORLD.shield.open * Math.min(1, 2 * gives);
  event.effects.push('shield knocked aside');
  return gives;
}

/** The way (flat, unit) from a man to another's hips: toward the one who pulls. */
function towardHips(from, to) {
  const flat = [to.x[P.pelvis * 3] - from.x[P.pelvis * 3], 0, to.x[P.pelvis * 3 + 2] - from.x[P.pelvis * 3 + 2]];
  return vec.length(flat) > 1e-6 ? vec.normalize(flat) : yawRotate([-1, 0, 0], from.yaw);
}

/**
 * A weapon art's hook on his leg (`hook`): the head caught behind his knee or ankle and the arms' pull (hookPull) on it, back
 * to the puller's hips ('pull'), or on along the sweep (`along`: the striking part's motion, a spear shaft reaping the feet): the
 * foot taken from under him. Whether he goes down is his balance's to decide.
 */
function hookLeg(world, attacker, defender, side, along, event) {
  const pull = hookPull(attacker);
  const flat = along ? [along[0], 0, along[2]] : null;
  const direction = flat && vec.length(flat) > 1e-6 ? vec.normalize(flat) : towardHips(defender, attacker);
  world.pendingImpulses.push({ fighter: defender, shares: [[P[`${side}Foot`], 1], [P[`${side}Knee`], 0.6]], direction, impulse: pull, massShare: WORLD.balance.massShare });
  event.effects.push(along ? 'legs swept' : 'leg hooked');
}

/** A weapon art's hook on his shield's rim: the arms' pull (hookPull) drawing it to the puller; what the arm could not hold (shieldArmGives). */
function hookShield(world, attacker, defender, at, event) {
  const gives = shieldArmGives(world, defender, at, towardHips(defender, attacker), hookPull(attacker), event);
  event.effects.push('shield hooked');
  return gives;
}

/**
 * A strike pressed on a shield is pushed back off its face, a little each
 * substep: shared between the striking limb (a blade turning about the hand
 * that holds it, as far as its inertia lets it), and the shield arm, by
 * their inverse masses. Moved, not flung: the previous positions move too, and
 * any speed into the contact is taken out (the blow's rebound is the impact's
 * impulse), so a blade resting on a shield slides off or lies on it, never
 * held in it. The bodies move at most `contactStep` a substep; the blade's
 * turn (no particle: its spin is corrected, so no speed is made) takes its
 * share of the whole depth at once, up to `turnStep` rad, so a blade that
 * crossed the thin plate within a substep is back at its face, not left in it.
 */
function pressOnShield(attacker, defender, striker, hit, away, depth) {
  if (depth <= 0) return;
  const push = Math.min(depth, WORLD.contactStep);
  const parts = striker.a === striker.b ? [striker.a] : [striker.a, striker.b];
  let own = 0;
  for (const index of parts) own += attacker.invMass[index] / parts.length;
  const weapon = striker.weapon || null;
  let turn = 0;
  let lever = 0;
  let pivot = null;
  if (weapon) {
    const spec = weapon.spec;
    lever = spec.strikeFrom + hit.along * (spec.length - spec.strikeFrom);
    pivot = vec.cross(weapon.dir, away);
    const reach = spec.length + spec.handle;
    const inertia = spec.mass * ((reach * reach) / 12 + spec.balance * spec.balance);
    // Only the part of the push across the blade can turn it.
    turn = ((lever * lever) / inertia) * vec.dot(pivot, pivot);
  }
  const shieldArm = defender.invMass[P.lHand];
  const total = own + turn + shieldArm;
  const shift = (fighter, index, normal, amount) => {
    let into = 0;
    for (let axis = 0; axis < 3; axis += 1) {
      fighter.x[index * 3 + axis] += normal[axis] * amount;
      fighter.prev[index * 3 + axis] += normal[axis] * amount;
      into += normal[axis] * (fighter.x[index * 3 + axis] - fighter.prev[index * 3 + axis]);
    }
    if (into < 0) for (let axis = 0; axis < 3; axis += 1) fighter.prev[index * 3 + axis] += normal[axis] * into;
  };
  for (const index of parts) shift(attacker, index, away, (push * own) / total);
  const back = vec.scale(away, -1);
  shift(defender, P.lHand, back, (push * shieldArm) / total);
  shift(defender, P.lElbow, back, (push * shieldArm) / total / 2);
  if (turn > 0) {
    const across = vec.dot(pivot, pivot);
    const axis = vec.scale(pivot, 1 / Math.sqrt(across));
    weapon.dir = rotateAbout(weapon.dir, axis, Math.min(WORLD.shield.turnStep, (depth * turn) / total / lever));
    // The blade's own turning into the face stops there; along it, it slides on.
    const into = lever * vec.dot(weapon.spin, pivot);
    if (into < 0) weapon.spin = vec.sub(weapon.spin, vec.scale(pivot, into / (lever * across)));
    weapon.tip = vec.add(point(attacker.x, P[`${weapon.main}Hand`]), vec.scale(weapon.dir, weapon.spec.length));
  }
}

/** Every blade of one man against every blade of the other (two blades: up to four pairs). */
function clashBlades(world, first, second) {
  // (An execution: the blade of the man broken open is knocked wide and meets nothing of the man putting the point in: finisher.js.)
  if ((first.brokenOpen > 0 && second.finisher?.execution) || (second.brokenOpen > 0 && first.finisher?.execution)) return;
  if (!first.weapon?.held && !first.offWeapon?.held) return;
  if (!second.weapon?.held && !second.offWeapon?.held) return;
  for (const a of heldBlades(first)) {
    for (const b of heldBlades(second)) {
      // A blade lost in an earlier clash this substep meets nothing more.
      if (a.held && b.held) clashWeapons(world, first, second, a, b);
    }
  }
}

/**
 * Whether a blade (the segment `from`-`to`, its `radius`) come onto a man's forearm `capsule` at `along` meets the guard of the
 * sword in that hand first (physics/hilt.js guardShelters): only at the hand itself (past ARMOUR_COVER.handFrom), only a held
 * weapon with a guard.
 */
function hiltShelters(fighter, capsule, along, from, to, radius) {
  if (along < ARMOUR_COVER.handFrom || !capsule.key.endsWith('Forearm')) return false;
  for (const weapon of heldBlades(fighter)) {
    if (!weapon.spec.crossGuard || !capsule.key.startsWith(weapon.main)) continue;
    if (guardShelters(weapon.spec, point(fighter.x, P[`${weapon.main}Hand`]), weapon.dir, from, to, radius)) return true;
  }
  return false;
}

/**
 * A blade (`other`'s segment, `from`-`to`, its `radius`) caught on a weapon's guard (physics/hilt.js guardCatch), as the
 * meeting clashWeapons would have found along the lines: the closest points, their parameters on the two segments it uses
 * (the guarded blade's from half its striking start, so the bar's `s` is below 0), the offset, distance and reach.
 * `second`: the guarded weapon is the clash's second blade, so the pair is reported the other way round.
 */
function hiltMeeting(fighter, weapon, from, to, radius, second) {
  if (!weapon.spec.crossGuard) return null;
  const caught = guardCatch(weapon.spec, point(fighter.x, P[`${weapon.main}Hand`]), weapon.dir, from, to, radius);
  if (!caught) return null;
  const start = weapon.spec.strikeFrom * 0.5;
  const s = (caught.along - start) / Math.max(1e-6, weapon.spec.length - start);
  const closest = second ? { onFirst: caught.onSecond, onSecond: caught.onFirst, s: caught.t, t: s } : { onFirst: caught.onFirst, onSecond: caught.onSecond, s, t: caught.t };
  return { closest, offset: vec.sub(closest.onFirst, closest.onSecond), distance: caught.distance, reach: caught.reach, of: fighter.id };
}

/**
 * Two weapons meet. They cannot pass through each other; met hard enough,
 * they bang apart, each strike stopped where it was, each grip jarred. A
 * blade that was not striking stopping one that was has parried it (a
 * `parry` event: with the off hand's blade, `off`).
 */
function clashWeapons(world, first, second, a = first.weapon, b = second.weapon) {
  // Glass against steel: the brittle one chips at each clash.
  const chipOnSteel = () => {
    if (a.spec.brittle && !b.spec.brittle) chip(world, first);
    if (b.spec.brittle && !a.spec.brittle) chip(world, second);
  };
  const ends = (fighter, weapon) => {
    const hand = point(fighter.x, P[`${weapon.main}Hand`]);
    return [vec.add(hand, vec.scale(weapon.dir, weapon.spec.strikeFrom * 0.5)), weapon.tip];
  };
  const [a1, a2] = ends(first, a);
  const [b1, b2] = ends(second, b);
  let closest = closestBetween(a1, a2, b1, b2);
  let offset = vec.sub(closest.onFirst, closest.onSecond);
  let distance = vec.length(offset);
  let reach = a.spec.radius + b.spec.radius;
  let caught = null;
  // Missed along their lines, one may still be caught on the other's cross or hooks near the hands (physics/hilt.js).
  if (distance >= reach) {
    // (A sword being gathered for its blow or brought back after it, hilt and blade, is steered round the other man's, close by
    // his hands as they pass at a fencing distance: a guard catches a blow in its live part, or a blade held still, and only
    // while its own sword is not being gathered either: physics/hilt.js gatheredPast.)
    const steered = gatheredPast(strokeOf(first, a), strikeLiveUntil) || gatheredPast(strokeOf(second, b), strikeLiveUntil);
    if (!steered) caught = hiltMeeting(first, a, b1, b2, b.spec.radius, false) ?? hiltMeeting(second, b, a1, a2, a.spec.radius, true);
    if (caught) ({ closest, offset, distance, reach } = caught);
  }
  const key = `${first.id}${a === first.offWeapon ? 'o' : ''}:${second.id}${b === second.offWeapon ? 'o' : ''}`;
  // (A wolf-brush's branches against a blade: apart, a touch to come is a new one; physics/brush.js.)
  const brush = a.spec.brush || b.spec.brush;
  if (distance >= reach || distance < 1e-9) {
    world.clashing.delete(key);
    if (brush) brushTouch(world, first, second, a, b, 0, 0, false);
    return;
  }
  const normal = vec.scale(offset, 1 / distance);
  const at = (fighter, weapon, s) => {
    const along = (weapon.spec.strikeFrom * 0.5 + s * (weapon.spec.length - weapon.spec.strikeFrom * 0.5));
    return { along, velocity: vec.lerp(handVelocityOf(fighter, P[`${weapon.main}Hand`]), weapon.tipVelocity, along / weapon.spec.length) };
  };
  const one = at(first, a, closest.s);
  const two = at(second, b, closest.t);
  // A blade in among a wolf-brush's branches may be caught there; caught, the two are tangled and move together (physics/brush.js).
  if (brush) {
    brushTouch(world, first, second, a, b, one.along, two.along, true, one.velocity, two.velocity);
    if (tangled(first, second, a, b)) return;
  }
  // Apart, shared by the hands' inverse masses.
  const mainA = P[`${a.main}Hand`];
  const mainB = P[`${b.main}Hand`];
  const wA = first.invMass[mainA];
  const wB = second.invMass[mainB];
  const penetration = Math.min(reach - distance, WORLD.contactStep);
  for (let axis = 0; axis < 3; axis += 1) {
    first.x[mainA * 3 + axis] += normal[axis] * penetration * (wA / (wA + wB));
    second.x[mainB * 3 + axis] -= normal[axis] * penetration * (wB / (wA + wB));
  }
  const closing = -vec.dot(vec.sub(one.velocity, two.velocity), normal);
  // Each blade's own stroke is stopped where it met the other.
  const strokeA = strokeOf(first, a);
  const strokeB = strokeOf(second, b);
  const cutting = (stroke) => stroke && !stroke.landed && stroke.t >= stroke.spec.windup && stroke.t <= strikeLiveUntil(stroke.spec);
  // A thrust runs along its own shaft, so it hardly closes on a blade held across its line; but
  // the point cannot go through it: it is turned aside along the blade (a bind), the more easily the
  // further out on a long shaft it is met. A blade brought across to meet it (weaponBlock) wards it off.
  const warding = (fighter, stroke, other) => cutting(stroke) && stroke.spec.mode === 'thrust' && !strokeOf(other.fighter, other.blade) && other.fighter.defence?.name === 'weaponBlock';
  const bind = warding(first, strokeA, { fighter: second, blade: b }) || warding(second, strokeB, { fighter: first, blade: a });
  if (world.clashing.has(key) || (closing < BLADES.clashSpeed && !bind)) return;
  world.clashing.add(key);
  const massA = effectiveMassAt(a.spec, first.body.limbKg[`${a.main}Arm`] * 0.6, one.along, first.body.lengths.upperArm + first.body.lengths.forearmToFist);
  const massB = effectiveMassAt(b.spec, second.body.limbKg[`${b.main}Arm`] * 0.6, two.along, second.body.lengths.upperArm + second.body.lengths.forearmToFist);
  const impulse = ((massA * massB) / (massA + massB)) * Math.max(0, closing) * (1 + BLADES.clashRestitution);
  world.pendingImpulses.push({ fighter: first, shares: [[mainA, 1], [P[`${a.main}Elbow`], 0.5]], direction: normal, impulse });
  world.pendingImpulses.push({ fighter: second, shares: [[mainB, 1], [P[`${b.main}Elbow`], 0.5]], direction: vec.scale(normal, -1), impulse });
  const parried = cutting(strokeA) && !strokeB ? [second, b, first, strokeA] : cutting(strokeB) && !strokeA ? [first, a, second, strokeB] : null;
  // (Both blades met in their strokes, one of them live and the other's under way too (in its wind-up, its blow or coming
  // back): a clash of two blows, not a parry of one by a blade held still. Who had the strong of it is read off where each
  // was met, `along`, ai.js AI.halfSword clash.)
  const struck = Boolean(strokeA && strokeB) && (cutting(strokeA) || cutting(strokeB));
  // A blow met by a much lighter blade is not stopped by it: what speed the meeting leaves it (its effective mass against the
  // blade's, braced: BLADES.beatThrough) it goes on with, the parrying blade driven back before it and his block broken.
  let beaten = parried && beatenThrough(parried[2] === first ? massA : massB, parried[2] === first ? massB : massA);
  // Or met by a blade heavy enough whose owner's arms cannot hold it there (parryGives): the blade is driven back on him and
  // the blow goes on with what speed the blade and his arms, carried along, leave it (BLUNT.guard.beaten or more of it). Not a
  // deflect: met on time the blow is turned, not stopped (WORLD.deflect), whoever is the stronger.
  if (parried && !beaten && !deflecting(parried[0], world.time)) {
    const [parrier, blade, striker] = parried;
    const theirs = striker === first ? massA : massB;
    const mine = striker === first ? massB : massA;
    const kept = (parryGives(parrier, blade, impulse, vec.lerp(closest.onFirst, closest.onSecond, 0.5), mine) * theirs) / (theirs + mine);
    if (kept >= BLUNT.guard.beaten) beaten = kept;
  }
  for (const stroke of [strokeA, strokeB]) {
    if (!stroke) continue;
    if (beaten && stroke === parried[3]) {
      stroke.beaten = Math.min(stroke.beaten ?? 1, beaten);
      continue;
    }
    stroke.landed = true;
    stroke.stopped = true;
  }
  const met = vec.lerp(closest.onFirst, closest.onSecond, 0.5);
  // Met on time by a blade put up fresh (WORLD.deflect): a deflect.
  // (Not a stroke too heavy to deflect, its red mark: undeflectable. Met near his hilt, his blade may still stop it: a parry.)
  const deflected = parried && !beaten && deflecting(parried[0], world.time) && !tooHeavyToDeflect(parried[2], parried[3], parried[0]);
  // (For the picture, main.js: what of each met, an edge, a head or a haft (`parts`), and how the faster of the two was moving
  // across the other as they met (`slide`, m/s: the way its edge scrapes, and the sparks it tears off fly). Read by nothing here.)
  const parts = [weaponPart(a, one.along), weaponPart(b, two.along)];
  const slide = vec.length(one.velocity) >= vec.length(two.velocity) ? vec.sub(one.velocity, two.velocity) : vec.sub(two.velocity, one.velocity);
  world.events.push({ time: world.time, kind: 'clash', fighter: first.id, other: second.id, point: met, normal, impulse, parts, slide, deflect: deflected || undefined, hilt: caught ? true : undefined, hiltOf: caught?.of, struck: struck || undefined, along: [one.along, two.along], energy: 0.5 * ((massA * massB) / (massA + massB)) * Math.max(0, closing) ** 2, effects: ['blades meet'] });
  // Heard: how fast they met, what of each (an edge, a haft, a head), and whether a point was turned along the blade (a scrape).
  // (The man played's deflect, and whether big: WORLD.deflect.big; its own sound, audio/sfx/sampled.js.)
  const deflectedBy = deflected ? parried[0] : null;
  const big = Boolean(deflectedBy && bigDeflect(deflectedBy, world.time));
  if (world.ear) soundEvent(world, 'clash', { at: met, speed: Math.abs(closing), a: weaponPart(a, one.along), b: weaponPart(b, two.along), slide: Boolean(bind) && closing < BLADES.clashSpeed, mass: Math.max(a.spec.mass ?? 1, b.spec.mass ?? 1), deflect: deflected || undefined, byPlayer: Boolean(deflectedBy?.player) || undefined, big: big || undefined, energy: 0.5 * ((massA * massB) / (massA + massB)) * Math.max(0, closing) ** 2 });
  if (beaten) {
    const [parrier, blade, striker, stroke] = parried;
    if (BLOCKS.has(parrier.defence?.name) || parrier.defence?.name === 'parry') parrier.defence = null;
    const energy = 0.5 * ((massA * massB) / (massA + massB)) * Math.max(0, closing) ** 2;
    world.events.push({ time: world.time, kind: 'beatenThrough', fighter: parrier.id, attacker: striker.id, punch: stroke.type, weapon: blade.kind, point: met, impulse, energy, kept: beaten, effects: [`beats through the ${blade.spec.label.toLowerCase()}`] });
  } else if (deflected) {
    const [parrier, blade, striker, stroke] = parried;
    const energy = 0.5 * ((massA * massB) / (massA + massB)) * Math.max(0, closing) ** 2;
    // (As a parry's: which of his blades, and whether his other was cutting as it did.)
    const answering = parrier.punch && strokeOf(parrier, blade) === null && parrier.punch.t <= parrier.punch.spec.extendUntil;
    const event = { time: world.time, kind: 'deflect', fighter: parrier.id, byPlayer: Boolean(parrier.player), attacker: striker.id, punch: stroke.type, weapon: blade.kind, off: blade === parrier.offWeapon || undefined, answering: answering || undefined, point: met, normal, impulse, energy, parts, slide, effects: [`deflected with the ${blade.spec.label.toLowerCase()}`] };
    reel(world, striker, energy, event);
    if (big) throwDownOpen(world, striker, event);
    world.events.push(event);
  } else if (parried) {
    const [parrier, blade, striker, stroke] = parried;
    // Parried while his other blade is on its way in: the parry and the cut together.
    const answering = parrier.punch && strokeOf(parrier, blade) === null && parrier.punch.t <= parrier.punch.spec.extendUntil;
    // (`energy`: what the meeting took up, J, between the two blades' effective masses: what the parrier's arms soaked.)
    const energy = 0.5 * ((massA * massB) / (massA + massB)) * Math.max(0, closing) ** 2;
    world.events.push({ time: world.time, kind: 'parry', fighter: parrier.id, attacker: striker.id, punch: stroke.type, weapon: blade.kind, off: blade === parrier.offWeapon || undefined, answering: answering || undefined, point: met, impulse, energy, effects: [`parried with the ${blade.spec.label.toLowerCase()}`] });
  }
  chipOnSteel();
  // Each weapon is worn by the other (physics/wear.js): an edge dulls on what it met, as hard as that is; a metal blade takes
  // the blow across it; a shaft is bent by it and, met on the wood by an edge, hacked.
  const taken = 0.5 * ((massA * massB) / (massA + massB)) * Math.max(0, closing) ** 2;
  const broken = [];
  if (taken > 0) {
    const sides = [[first, a, one.along, strokeA, second, b, two.along, strokeB], [second, b, two.along, strokeB, first, a, one.along, strokeA]];
    for (const [owner, blade, along, stroke, other, against, otherAlong, otherStroke] of sides) {
      const part = weaponPart(blade, along);
      const otherPart = weaponPart(against, otherAlong);
      if (part === 'blade') dullEdge(blade, owner, world.time, taken, partHardness(against, otherPart, other, world.time));
      const bent = part === 'haft' ? null : strainBlade(blade, owner, world.time, taken);
      // An edge's share of the other's blow (its stroke's harm, or its swing's held still) hacks into the wood.
      const table = against.spec.harm?.[otherStroke?.spec.mode ?? 'swing'] ?? against.spec.harm?.swing ?? {};
      const onWood = part === 'haft' || blade.spec.strikeFrom < 0;
      const edgeOn = otherPart === 'blade' && onWood ? (table.cut ?? 0) / Math.max(1e-6, (table.cut ?? 0) + (table.blunt ?? 0) + (table.pierce ?? 0)) : 0;
      const snapped = strikeShaft(blade, owner, world.time, taken, taken * edgeOn);
      if (bent) broken.push([owner, blade, 'blade', bent]);
      else if (snapped) broken.push([owner, blade, 'shaft', snapped]);
    }
  }
  // (Each grip jarred by the meeting where it came on that blade: at its cross, beside the hands, it hardly twists them.)
  if (!broken.some(([owner]) => owner === first)) strainGrip(world, first, impulse, normal, a, one.along);
  if (!broken.some(([owner]) => owner === second)) strainGrip(world, second, impulse, vec.scale(normal, -1), b, two.along);
  for (const [owner, blade, part, reason] of broken) breakWeapon(world, owner, blade, part, reason, met);
}

/** Loose things — dropped weapons, severed parts — fall, tumble, bounce and come to rest lying flat. */
// A dropped weapon meeting the floor slower than this (m/s) makes no clatter.
const CLATTER_FROM = 1.2;
function moveDebris(world, dt) {
  const spec = WORLD.props;
  for (const piece of world.debris) {
    // (One left in a body rides it: physics/lodge.js carryStuck.)
    if (piece.resting || piece.taken || piece.stuck) continue;
    piece.v[1] -= WORLD.gravity * dt;
    piece.x = vec.add(piece.x, vec.scale(piece.v, dt));
    const rate = vec.length(piece.spin);
    if (rate > 1e-6) {
      const half = (rate * dt) / 2;
      const k = vec.scale(piece.spin, Math.sin(half) / rate);
      piece.q = quatMultiply([k[0], k[1], k[2], Math.cos(half)], piece.q);
      const length = Math.hypot(...piece.q);
      piece.q = piece.q.map((value) => value / length);
    }
    const axis = quatRotate(piece.q, piece.axis);
    // A rod's lowest point is an end; a plate's (a shield) the rim, as far down as its face allows.
    const lowest = piece.plate
      ? piece.x[1] - piece.radius * Math.sqrt(Math.max(0, 1 - axis[1] * axis[1])) - piece.half * Math.abs(axis[1])
      : Math.min(piece.x[1] + axis[1] * piece.half, piece.x[1] - axis[1] * piece.half) - piece.radius;
    const ground = floorUnder(world.arena, piece.x[2], piece.x[0], piece.x[1]);
    if (lowest < ground && piece.plate) {
      piece.x[1] += ground - lowest;
      piece.v = [piece.v[0] * spec.slide, Math.abs(piece.v[1]) * spec.restitution * 0.5, piece.v[2] * spec.slide];
      piece.spin = vec.scale(piece.spin, spec.slide);
      // On its rim it falls over onto its face or its back, whichever it leans to.
      const down = axis[1] >= 0 ? [0, 1, 0] : [0, -1, 0];
      piece.q = quatMultiply(quatFromTo(axis, vec.normalize(vec.lerp(axis, down, 0.3))), piece.q);
      if (Math.abs(piece.v[1]) < 0.35 && Math.hypot(piece.v[0], piece.v[2]) < 0.15) {
        piece.q = quatMultiply(quatFromTo(quatRotate(piece.q, piece.axis), down), piece.q);
        piece.x[1] = ground + piece.half;
        piece.resting = true;
      }
    } else if (lowest < ground) {
      // A weapon coming down hard on the floor clatters (each bounce while it still falls fast).
      if (world.ear && piece.kind === 'weapon' && piece.v[1] < -CLATTER_FROM) soundEvent(world, 'clatter', { at: [...piece.x], speed: -piece.v[1], mass: WEAPONS[piece.weapon]?.mass ?? 1 });
      piece.x[1] += ground - lowest;
      piece.v = [piece.v[0] * spec.slide, Math.abs(piece.v[1]) * spec.restitution, piece.v[2] * spec.slide];
      piece.spin = vec.scale(piece.spin, spec.slide);
      // On the floor it topples flat.
      piece.q = quatMultiply(quatFromTo(axis, vec.normalize(vec.lerp(axis, flatOf(axis), 0.35))), piece.q);
      if (Math.abs(piece.v[1]) < 0.35 && Math.hypot(piece.v[0], piece.v[2]) < 0.15) {
        piece.q = quatMultiply(quatFromTo(axis, flatOf(axis)), piece.q);
        piece.x[1] = ground + piece.radius;
        piece.resting = true;
      }
    }
    const { halfX, halfZ, drop } = world.arena;
    for (const [index, limit, far] of [[0, halfX + 0.3, halfX + 0.3], [2, halfZ + 0.3, drop ? drop.to : halfZ + 0.3]]) {
      if (piece.x[index] > far || piece.x[index] < -limit) {
        piece.x[index] = piece.x[index] > 0 ? far : -limit;
        piece.v[index] *= -spec.restitution;
      }
    }
  }
}

function flatOf(axis) {
  const flat = [axis[0], 0, axis[2]];
  return vec.length(flat) > 1e-4 ? vec.normalize(flat) : [1, 0, 0];
}

/** Strike one particle of a fighter as a landed blow would: impulse, then a reflex delay. */
export function hitParticle(world, fighter, index, direction, impulse) {
  deliverImpulse({ fighter, shares: [[index, 1]], direction: vec.normalize(direction), impulse });
  fighter.hitAt[index] = world.time;
}

/**
 * Give `impulse` (N·s) along `direction` to a set of particles, weighted by
 * share: each moves with the same velocity change scaled by its share, and
 * the momentum added sums to exactly the impulse.
 */
export function deliverImpulse({ fighter, shares, direction, impulse, braced = 0, massShare = WORLD.balance.massShare, holding = false }) {
  fighter.stillFor = 0;
  // In a forward roll the whole of it is his roll's to answer (physics/diveroll.js): no feet to brace it with.
  if (fighter.diveRoll) for (let axis = 0; axis < 3; axis += 1) fighter.diveRoll.impulse[axis] += direction[axis] * impulse;
  let weightedMass = 0;
  for (const [index, share] of shares) weightedMass += share * fighter.body.masses[index];
  if (weightedMass <= 0) return;
  // A hold presses and pulls a man who is already down: it moves him, but it
  // is no knock his legs must take.
  if (holding) {
    for (const [index, share] of shares) {
      const deltaV = (impulse * share) / weightedMass;
      for (let axis = 0; axis < 3; axis += 1) fighter.v[index * 3 + axis] += direction[axis] * deltaV;
      if (fighter.poseVelocity) for (let axis = 0; axis < 3; axis += 1) fighter.poseVelocity[index * 3 + axis] += direction[axis] * deltaV;
    }
    return;
  }
  // The trunk's share of the push, as a velocity of the whole body: the
  // feet are planted, so all of the body's mass resists being moved.
  const trunkShare = shares.filter(([index]) => TRUNK_PARTICLES.includes(index)).reduce((sum, [index, share]) => sum + share * fighter.body.masses[index], 0);
  if (trunkShare > 0) {
    // In the saddle, the seat couples a share of the horse to him (physics/mounted.js seatMass).
    const resisting = fighter.mount ? seatMass(fighter) : fighter.body.massKg;
    const bodyDeltaV = Math.max(0, (impulse * (trunkShare / weightedMass)) / (resisting * massShare) - braced);
    for (let axis = 0; axis < 3; axis += 1) fighter.knock[axis] += direction[axis] * bodyDeltaV;
  }
  for (const [index, share] of shares) {
    const deltaV = (impulse * share) / weightedMass;
    for (let axis = 0; axis < 3; axis += 1) fighter.v[index * 3 + axis] += direction[axis] * deltaV;
    // (Just back from a pose, his speed is the pose's this step: holdPoseVelocity.)
    if (fighter.poseVelocity) for (let axis = 0; axis < 3; axis += 1) fighter.poseVelocity[index * 3 + axis] += direction[axis] * deltaV;
  }
}

export function applyHeadDamage(world, defender, event) {
  const body = defender.body;
  // The harm a helmet lets through, not the head's physical speed change.
  const deltaV = event.harmDeltaV ?? event.headDeltaV;
  // Brain strain grows faster than linearly with head speed change; small
  // touches add almost nothing, hard shots add a lot.
  defender.concussion += Math.max(0, deltaV - 1.2) ** 2;
  defender.stun = Math.max(defender.stun, WORLD.hurt.stunPerDeltaV * deltaV);
  const chin = chinNow(defender);
  const capacity = concussionCapacity(defender);
  if (defender.state === 'up' && deltaV > chin * WORLD.knockout.overChin) {
    knockOut(world, defender, event, `knocked out cold (head Δv ${(deltaV / chin).toFixed(1)}× the chin)`);
  } else if (defender.state === 'up' && (deltaV > chin || defender.concussion > capacity)) {
    // A clean shot on armour may only stagger; brain strain built up drops him regardless.
    if (!(deltaV > chin && staggerInstead(world, defender, deltaV / chin, event))) knockDown(world, defender, event, deltaV > chin ? 'knockdown (one clean shot)' : 'knockdown (accumulated)');
  } else stagger(world, defender, deltaV / chin, event);
  // Short of being dropped, a hard one to the head leaves anyone dazed (and it adds to the strain above, so dazes pile up to a knockdown).
  if (defender.state === 'up' && deltaV > chin * WORLD.daze.from) daze(world, defender, (deltaV / chin - WORLD.daze.from) / (WORLD.knockout.overChin - WORLD.daze.from), event);
}

/**
 * Dazed by a blow to the head: for a few seconds (more the nearer the blow
 * came to dropping him, `share` 0..1) slower to react, weaker, covering up,
 * readier to reel, the head lolling. Everyone, armoured or not.
 */
export function daze(world, fighter, share, event = null) {
  const spec = WORLD.daze;
  const seconds = spec.minSeconds + (spec.maxSeconds - spec.minSeconds) * Math.min(1, Math.max(0, share));
  if (seconds <= (fighter.dazed ?? 0)) return;
  const fresh = !(fighter.dazed > 0);
  fighter.dazed = seconds;
  fighter.dazedFor = seconds;
  if (fresh) world.events.push({ time: world.time, kind: 'dazed', fighter: fighter.id, seconds, effects: [`dazed for ${seconds.toFixed(0)} s`] });
  event?.effects.push('dazed');
}

/** How dazed he still is: 1 at the blow, falling to 0 as it wears off. */
export function dazedShare(fighter) {
  return fighter.dazed > 0 && fighter.dazedFor > 0 ? fighter.dazed / fighter.dazedFor : 0;
}

// ---- Stagger ------------------------------------------------------------------

/** Whether a fighter's gear spreads blows enough to reel from them rather than drop. */
export function armoured(fighter) {
  return (fighter.body.gear.protection.blunt ?? 0) >= WORLD.stagger.armouredFrom;
}

/**
 * What remains while staggered: `floor` at the blow, back to 1 as it wears
 * off (1 when not staggered).
 */
export function staggerShare(fighter, floor) {
  if (!(fighter.stagger > 0)) return 1;
  return 1 - (1 - floor) * (fighter.stagger / fighter.staggerFor);
}

/**
 * Stagger an armoured fighter for a blow of `severity` (1 is what would put
 * him down). A harder blow while already reeling lengthens it. True if he reels.
 */
export function stagger(world, fighter, severity, event, anyone = false) {
  const spec = WORLD.stagger;
  // Dazed, a lesser blow sets him reeling.
  severity *= 1 + WORLD.daze.staggerMore * dazedShare(fighter);
  if ((!anyone && !armoured(fighter)) || fighter.state !== 'up' || severity < spec.startAt) return false;
  const share = Math.min(1, (severity - spec.startAt) / (spec.overwhelm - spec.startAt));
  const seconds = spec.minSeconds + (spec.maxSeconds - spec.minSeconds) * share;
  if (seconds <= fighter.stagger) return true;
  const fresh = !(fighter.stagger > 0);
  fighter.stagger = seconds;
  fighter.staggerFor = seconds;
  if (fresh) {
    // Reeling: whatever he was throwing is gone, and he stumbles to catch his feet.
    fighter.punch = null;
    fighter.rush = null;
    fighter.stumbleUntil = world.time + spec.catchSeconds;
    world.events.push({ time: world.time, kind: 'staggered', fighter: fighter.id, seconds, effects: [`reeling for ${seconds.toFixed(0)} s`] });
  }
  event?.effects.push(`staggered (${seconds.toFixed(0)} s)`);
  return true;
}

/**
 * A deflected man's arm jarred back (WORLD.deflect reel): he reels for a beat, longer the harder his blow met the blade
 * (its energy over `reelJoules`), his stroke gone; not a stagger's seconds, and no stumble.
 */
/**
 * A big deflect's striker (WORLD.deflect.big): broken open (physics/deflect.js breakOpen), standing helpless `open` s, his to be
 * executed by the man played (`executableUntil`: finisher.js, standing before him, puts the point through his sights).
 */
function throwDownOpen(world, fighter, event) {
  breakOpen(world, fighter, event);
  // On his feet, his head up and his face (the sights of his helm) to the man before him: thrown down, he lay on his face and
  // the point had nowhere to go.
  if (fighter.state === 'up' && !fighter.mount) fighter.executableUntil = world.time + WORLD.deflect.big.open;
}

function reel(world, fighter, energy, event) {
  reelBy(world, fighter, Math.min(1, energy / WORLD.deflect.reelJoules), event);
}

/**
 * His arm jarred out of line (the deflect's reel, WORLD.deflect `reel`): `share` 0..1 of the way from its fewest seconds to
 * its most; his stroke and his rush gone, his guard down with it as a stagger's (staggerShare) for those seconds. A blade met
 * (reel) or a missile in his shield or guarding arm (physics/suppression.js feelHit).
 */
export function reelBy(world, fighter, share, event) {
  const spec = WORLD.deflect;
  if (fighter.state !== 'up') return;
  const seconds = spec.reel[0] + (spec.reel[1] - spec.reel[0]) * share;
  fighter.punch = null;
  fighter.rush = null;
  if (seconds > (fighter.stagger ?? 0)) {
    fighter.stagger = seconds;
    fighter.staggerFor = seconds;
  }
  event.effects.push(`reels (${seconds.toFixed(1)} s)`);
}

/** A blow that would drop an armoured man staggers him instead, unless it is overwhelming or he already reels. */
function staggerInstead(world, fighter, severity, event) {
  if (!armoured(fighter) || fighter.stagger > 0 || severity >= WORLD.stagger.overwhelm) return false;
  return stagger(world, fighter, severity, event);
}

/**
 * How much of the blow `attacker` is throwing at `defender` would come through the defender's block (0: his guard holds it;
 * towards 1: it comes through as if nothing were there), as a fighter weighing it up would judge it: the blow's momentum
 * from the striker's own mass and speed (a clean one: WORLD.threatSpeedShare of the speed his limb's striking force gives its
 * mass, and a weapon's with it, over his reach; a swung weapon's head faster by its lever), against what the defender's guard holds now by the same rules the blows use: his arms (armGuard), his blade
 * (beatenThrough, parryGives), or his shield arm (shieldArmGives' moment).
 */
export function guardOverrun(attacker, defender) {
  const punch = attacker.punch;
  if (!punch) return 0;
  const spec = punch.spec;
  const body = attacker.body;
  const mine = defender.body;
  const side = spec.limb[0];
  const blade = spec.path === 'blade' ? bladeFor(attacker, spec) : null;
  const armLength = (fighter) => fighter.body.lengths.upperArm + fighter.body.lengths.forearmToFist;
  const heavy = punch.heavy ? WORLD.heavy.massFactor : 1;
  const leg = /Foot|Knee/.test(spec.limb);
  const limbKg = body.limbKg[`${side}${leg ? 'Leg' : 'Arm'}`];
  const driven = (carried) => WORLD.threatSpeedShare * Math.min(body.topSpeed[P[spec.limb]], Math.sqrt((2 * body.strikeForce[P[spec.limb]] * (leg ? body.lengths.thigh + body.lengths.shank : armLength(attacker))) / (limbKg + carried)));
  let mass;
  let speed;
  const block = blockFor(defender);
  if (blade?.held) {
    if (spec.couched && attacker.mount) return 1;
    const along = blade.spec.length * WORLD.deflect.strikeAt;
    mass = effectiveMassAt(blade.spec, body.limbKg[`${blade.main}Arm`] * 0.6, along, armLength(attacker)) * heavy;
    // (The head of a swung weapon goes faster than the hand by its lever; a thrust comes at the hand's speed.)
    speed = driven(blade.spec.mass ?? 0) * (spec.mode === 'thrust' ? 1 : (armLength(attacker) + along) / armLength(attacker));
  } else {
    // (A fist or a foot on a blade held across is fended off by it, whoever throws it: registerBladeBlock.)
    if (block === 'weaponBlock') return 0;
    mass = ((spec.mass.arm ?? 0) * body.limbKg[`${side}Arm`] + (spec.mass.leg ?? 0) * body.limbKg[`${side}Leg`] + (spec.mass.body ?? 0) * body.massKg) * body.technique * heavy * (leg ? body.gear.kick : 1);
    speed = driven(0);
  }
  if (block === 'shieldBlock') {
    const braced = defender.shield.spec.mass + mine.segments.lForearm.mass + mine.segments.lUpperArm.mass + mine.massKg * 0.3;
    const impulse = ((mass * braced) / (mass + braced)) * speed * (1 + WORLD.restitution);
    // (Met at the board's middle, an arm's bend out from the shoulder: half the arm's length of lever.)
    const moment = impulse * 0.5 * armLength(defender);
    const held = mine.strikeForce[P.lHand] * armLength(defender) * WORLD.shield.holdSeconds * Math.max(0.2, defender.motorScale ?? 1);
    return moment > held ? 1 - held / moment : 0;
  }
  if (block === 'weaponBlock') {
    const weapon = defender.weapon;
    const against = effectiveMassAt(weapon.spec, mine.limbKg[`${weapon.main}Arm`] * 0.6, weapon.spec.length * 0.5, armLength(defender));
    if (beatenThrough(mass, against) > 0) return 1;
    const impulse = ((mass * against) / (mass + against)) * speed * (1 + BLADES.clashRestitution);
    return parryGives(defender, weapon, impulse, vec.add(point(defender.x, P.neck), vec.scale(yawRotate([1, 0, 0], defender.yaw), WORLD.guardCover.out * mine.heightM + mine.segments.trunk.skinRadius)), against);
  }
  // His arms: the sounder one, put up WORLD.guardCover.out of his height before what the blow is aimed at.
  const key = partHealth(defender, 'lForearm') >= partHealth(defender, 'rForearm') ? 'lForearm' : 'rForearm';
  const struck = mine.segments[key].mass + mine.segments.trunk.mass * 0.25;
  const impulse = ((mass * struck) / (mass + struck)) * speed * (1 + WORLD.restitution);
  const rule = BLUNT.guard;
  const armMass = mine.segments[key].mass + BODY.gloveKg + rule.upperArm * mine.segments[`${key[0]}UpperArm`].mass;
  // (As a block put up would hold it: he is judging whether to put one up.)
  const force = rule.hold * mine.strikeForce[P[`${key[0]}Hand`]] * Math.max(0.2, defender.motorScale ?? 1) * fatigueScale(defender.stamina) * partHealth(defender, key);
  return guardGives(impulse, armMass, force, WORLD.guardCover.out * mine.heightM).through;
}

/**
 * How hard one fighter can hurt another, as a fighter sizing him up would
 * judge it: the head speed change of a good clean power shot (a cross, or a
 * head kick from a kicking style), over the defender's chin. Built from the
 * same strike mass, impact speed and head mass the impacts use; above 1, one
 * such shot drops him.
 */
export function strikeThreat(attacker, defender) {
  const body = attacker.body;
  const head = defender.body.headEffectiveMass;
  const landing = (mass, speed, rotation) => {
    const reduced = (mass * head) / (mass + head);
    return ((reduced * speed * (1 + WORLD.restitution)) / head) * rotation;
  };
  const technique = body.technique * (STYLES[attacker.style]?.technique ?? 1);
  const cross = landing((0.6 * body.limbKg.rArm + 0.012 * body.massKg) * technique, WORLD.threatSpeedShare * body.topSpeed[P.rHand], 1);
  const kicks = (STYLES[attacker.style]?.attacks.roundhouse ?? 0) > 0.1;
  const kick = kicks ? 0.45 * landing((0.55 * body.limbKg.rLeg + 0.025 * body.massKg) * technique, WORLD.threatSpeedShare * body.topSpeed[P.rFoot], 1.45) : 0;
  // A weapon in hand is a threat of another order: a cut or a stab ends it.
  const weapon = attacker.weapon?.held ? attacker.weapon.spec.threat : 1;
  return (Math.max(cross, kick) * weapon) / chinNow(defender);
}

/** How far a fighter's attacks reach: the arm, and whatever is in the hand. */
export function reachOf(fighter) {
  if (!fighter.weapon?.held) return fighter.body.reach;
  // A whip reaches with its thong.
  const spec = fullSpec(fighter.weapon);
  return fighter.body.reach + (spec.reach ?? spec.length * 0.75);
}

/**
 * A weapon's spec at its own grip: a headed one choked up on a man inside its head (ai.js AI.chokeUp) or sliding back out
 * from it (physics/polegrip.js) is still the long weapon it is; a staff's sliding grip and one set for horse are as held.
 */
export function fullSpec(weapon) {
  return weapon.gripBase && !weapon.gripBase.slides && weapon.braceLead === undefined ? weapon.gripBase : weapon.spec;
}

/** Total brain strain that puts this fighter down, given knockdowns so far. */
export function concussionCapacity(fighter) {
  return WORLD.concussionCapacity * fighter.body.chin * (1 + WORLD.concussionAfterKnockdown * fighter.knockdowns);
}

/** The head speed change (m/s) that drops this fighter now: less as the head is hurt and after each knockdown. */
export function chinNow(fighter) {
  const hurt = WORLD.hurt;
  return fighter.body.chin * (1 - hurt.chinPerHeadDamage * (fighter.damage.head ?? 0)) * Math.max(0.5, 1 - hurt.chinPerKnockdown * fighter.knockdowns);
}

/**
 * Damage to a body segment, 0 to 1: the speed each blow gave it, summed
 * against what that tissue takes before it is seriously hurt. Blocked blows
 * count for a little. The view reddens a segment as this rises.
 */
export function addDamage(fighter, key, deltaV, blocked, toBone = 1) {
  const capacity = (WORLD.damageCapacity[key.replace(/^[lr](?=[A-Z])/, '')] ?? 20) * BODY.toughness;
  const share = (deltaV * (blocked ? WORLD.blockedDamageShare : 1)) / capacity;
  fighter.damage[key] = Math.min(1, (fighter.damage[key] ?? 0) + share);
  fighter.damageVersion += 1;
  // The injury itself, uncapped (in the part's capacities): the part's health (partHealth), what breaks a limb or kills.
  // `toBone`: of a cut or a stab in a limb, the share that counts (the flesh's share, and all that reaches the bone).
  if (toBone <= 0) return;
  injure(fighter, key, share * toBone);
}

/**
 * A part's injury from a blow (in its capacities, as fighter.trauma). A limb's is his at once: a bone breaks as it is struck.
 * The head's and the trunk's, what kill him, come due (fighter.traumaDue) and are felt over the seconds after it
 * (drainInjury): a man mortally hurt lives a few seconds more, as the wounded do, and his health falls to its mark.
 * (Destruction of the brain, a point through it, is at once: registerWeaponImpact sets it outright.)
 */
export function injure(fighter, key, amount) {
  if (!(amount > 0)) return;
  if (key === 'head' || key === 'trunk') {
    fighter.traumaDue ??= {};
    fighter.traumaDue[key] = (fighter.traumaDue[key] ?? 0) + amount;
    return;
  }
  fighter.trauma ??= {};
  fighter.trauma[key] = (fighter.trauma[key] ?? 0) + amount;
}

/** A part's whole injury from the blows he has taken: what is felt (fighter.trauma) and what is still to be (injure). */
export function injuryOf(fighter, key) {
  return (fighter.trauma?.[key] ?? 0) + (fighter.traumaDue?.[key] ?? 0);
}

/**
 * The injury come due to the head and the trunk (injure) felt, over `dt`: the whole of what kills (injuryMark) in
 * WORLD.injury.drainSeconds, or all that is due in that time if it is more: a wound just mortal drops him that long after
 * it, one twice as deep in half of it (more torn, more bleeding, the faster the collapse), a lesser one is felt in less.
 */
function drainInjury(fighter, dt) {
  const due = fighter.traumaDue;
  if (!due) return;
  fighter.trauma ??= {};
  for (const key of Object.keys(due)) {
    const felt = Math.min(due[key], (Math.max(due[key], injuryMark(key)) / WORLD.injury.drainSeconds) * dt);
    if (!(felt > 0)) continue;
    due[key] -= felt;
    fighter.trauma[key] = (fighter.trauma[key] ?? 0) + felt;
  }
}

/** Of a limb wound of `joules` (past the armour), the share that reaches the bone; `square` 0 (a graze) to 1 (across the axis). */
export function boneShare(joules, square, near = null) {
  const spec = BLADES.bone;
  const reach = spec.grazeShare + (1 - spec.grazeShare) * square;
  // (On a man's limb, by the flesh it has to go through to the bone there, `near` J; without it, BLADES.bone's
  // fleshJ and fullJ.)
  if (near !== null) return Math.max(0, Math.min(1, (joules * reach) / Math.max(1e-6, near)));
  return Math.max(0, Math.min(1, (joules - spec.fleshJ) / (spec.fullJ - spec.fleshJ))) * reach;
}

/**
 * Whether an edge or a point in a thigh or an upper arm has opened its artery (BLADES.bleed.artery): the femoral and the
 * brachial run on the inner side of the bone (the thigh's toward the other leg, the arm's toward the body), `vessel` of
 * the way out from the bone to the muscle's edge. An edge cuts it if it went as deep as the vessel lies from where it came
 * in (from the inner side, a little less than the bone; from the outer side, past the bone, which it does not go through);
 * a point if its line passes within `channel` m of it, as far in as it went. `edge` and `point`: the joules of each, as
 * much as came square (`squarely`).
 */
export function reachesArtery(defender, capsule, closest, contactPoint, normal, dir, left, edge, point0) {
  const spec = BLADES.bleed.artery;
  const segment = defender.body.segments[capsule.key];
  const side = capsule.key[0];
  const other = side === 'l' ? 'r' : 'l';
  const [from, to] = capsuleEnds(defender, capsule);
  const axis = vec.normalize(vec.sub(to, from));
  const centre = vec.add(from, vec.scale(vec.sub(to, from), Math.max(0, Math.min(1, closest.t))));
  const toward = vec.sub(point(defender.x, P[capsule.key.endsWith('Thigh') ? `${other}Hip` : `${other}Shoulder`]), centre);
  const inward = vec.sub(toward, vec.scale(axis, vec.dot(toward, axis)));
  if (vec.length(inward) < 1e-6) return false;
  const vessel = vec.add(centre, vec.scale(vec.normalize(inward), segment.boneRadius + spec.vessel * Math.max(0, segment.muscleRadius - segment.boneRadius)));
  const radius = capsule.radius;
  const went = lodgeDepth(left, radius, segment.boneRadius, edge, point0);
  if (went.thrust) {
    const off = vec.sub(vessel, contactPoint);
    const along = vec.dot(off, dir);
    return along > 0 && along <= went.depth && vec.length(vec.sub(off, vec.scale(dir, along))) <= spec.channel;
  }
  // (Its depth from the skin where the edge came in, along the way in; deeper than the part's middle, the bone is between,
  // and an edge that has not gone through the bone has not reached it.)
  const below = vec.dot(vec.sub(contactPoint, vessel), normal);
  return went.depth >= below && (below <= radius || went.bone >= 1.8 * segment.boneRadius);
}

// The joint that goes when a segment is broken: the arm hangs from the elbow, the leg gives at the knee or hip.
const BREAKS_AT = { Forearm: 'Elbow', UpperArm: 'Elbow', Shank: 'Knee', Thigh: 'Hip' };

/**
 * Injury piled up past what a part can take: a limb breaks; the trunk or
 * the skull past the fatal mark, and he dies of it. Each happens once.
 */
function sufferInjuries(world, fighter) {
  const spec = WORLD.injury;
  const trauma = fighter.trauma;
  const credit = { time: world.time, kind: 'injuries', attacker: fighter.lastHitBy ?? fighter.lastWoundedBy ?? fighter.id, effects: [] };
  // (Heard: the chest or the skull stove in.)
  if ((trauma.trunk ?? 0) >= spec.trunkFatal) {
    if (world.ear) soundWound(world, fighter, 'crush', 1, particleAt(fighter, P.neck));
    return knockOut(world, fighter, credit, 'died of his injuries', 'killed');
  }
  if ((trauma.head ?? 0) >= spec.headFatal) {
    if (world.ear) soundWound(world, fighter, 'crush', 1, particleAt(fighter, P.head));
    return knockOut(world, fighter, credit, 'skull broken', 'killed');
  }
  for (const [key, amount] of Object.entries(trauma)) {
    const segment = key.replace(/^[lr](?=[A-Z])/, '');
    const joint = BREAKS_AT[segment] && `${key[0]}${BREAKS_AT[segment]}`;
    if (joint && amount >= spec.limbBreak && !fighter.broken.has(joint)) breakJoint(world, fighter, joint, key);
  }
}

/** Leg damage (summed m/s) that makes a leg give way, for everyone's toughness. */
function legCapacity() {
  return WORLD.legCapacity * BODY.toughness;
}

/** How far gone his legs are, 0..1: the worse leg's damage against what gives way, and 1 if one is broken. */
export function legShare(fighter) {
  if (legBroken(fighter)) return 1;
  return Math.min(1, Math.max(fighter.legDamage.l, fighter.legDamage.r) / legCapacity());
}

/** Share of blood lost that collapses a man. */
export function collapseAt() {
  return BLADES.collapseAt * BODY.toughness;
}

/** Share of blood lost that kills him (maiming.js deathOver times what collapses him). */
export function deathAt() {
  return collapseAt() * MAIMING.deathOver;
}

// The four limbs, each by its segments (a limb is as far gone as its worse one).
const LIMBS = [['lUpperArm', 'lForearm'], ['rUpperArm', 'rForearm'], ['lThigh', 'lShank'], ['rThigh', 'rShank']];

/** The injury (fighter.trauma) a part takes before it is gone: the head's and the trunk's kill him, a limb's breaks it. */
function injuryMark(key) {
  const spec = WORLD.injury;
  return key === 'head' ? spec.headFatal : key === 'trunk' ? spec.trunkFatal : spec.limbBreak;
}

/** A body part's health, 1 (whole) to 0 (the head or trunk past what kills, a limb broken or off): its injury against its mark. */
export function partHealth(fighter, key, due = false) {
  if (fighter.severedCapsules?.has(key)) return 0;
  for (const joint of fighter.broken ?? []) if (JOINT_SEGMENTS[joint]?.includes(key) && joint !== 'neck') return 0;
  // (`due`: with the injury still to be felt counted, injure: where his health is falling to.)
  const coming = due ? fighter.traumaDue?.[key] ?? 0 : 0;
  return Math.max(0, 1 - ((fighter.trauma?.[key] ?? 0) + coming) / injuryMark(key));
}

/** One limb's weight on his health: cut off, the share of him that went with it (WORLD.injury.severed); else its worst part's hurt × limbWeight. */
function limbLoss(fighter, segments) {
  const side = segments[0][0];
  const joints = segments[0].endsWith('Arm') ? ARM_CUT_JOINTS : LEG_CUT_JOINTS;
  const spec = WORLD.injury.severed;
  let lost = 0;
  for (const cut of fighter.severed ?? []) if (cut.side === side && joints.includes(cut.joint)) lost = Math.max(lost, spec.share[cut.joint]);
  if (lost > 0) return spec.base + spec.perMass * lost;
  return WORLD.injury.limbWeight * (1 - Math.min(...segments.map((key) => partHealth(fighter, key))));
}
const ARM_CUT_JOINTS = ['wrist', 'elbow', 'shoulder'];
const LEG_CUT_JOINTS = ['ankle', 'knee', 'hip'];

/**
 * How hurt the body is, 0 (fresh) to 1 (spent) — what the health bar shows: the
 * injury to the head and the trunk above all (either at its mark, he is dead),
 * the limbs a little each (WORLD.injury.limbWeight: he lives without one), the
 * blood lost against what collapses him and gunshot wounds, each taking its
 * share of what the others leave; or the brain's strain, if that is worse.
 */
export function bodyHarm(fighter, due = false) {
  // (`due`: where it is falling to, the injury still to be felt counted: partHealth; the health bar's ghost.)
  const vital = partHealth(fighter, 'head', due) * partHealth(fighter, 'trunk', due);
  // A limb hurt or broken weighs `limbWeight`; one cut off, by the share of him that went with it (WORLD.injury.severed).
  const limbs = LIMBS.reduce((sum, segments) => sum + limbLoss(fighter, segments), 0);
  const blood = Math.min(1, (fighter.bloodLost ?? 0) / collapseAt());
  // (And frostbite, unannounced: physics/afflictions.js.)
  const injured = 1 - vital * (1 - Math.min(1, limbs)) * (1 - blood) * (1 - Math.min(1, fighter.gunshot ?? 0)) * (1 - (fighter.coldHarm ?? 0));
  return Math.min(1, Math.max(fighter.concussion / concussionCapacity(fighter), injured));
}

/** Out on the spot: the bout is over, no count. */
export function knockOut(world, defender, event, reason, kind = 'knockout') {
  const standing = defender.state === 'up' || defender.state === 'rising';
  defender.state = 'out';
  // (Dead of it: no later death of the blood lost to log, bleedOn.)
  if (kind === 'killed' || kind === 'drowned') defender.diedAt ??= world.time;
  dropWeapon(world, defender, 'dropped');
  dropShield(world, defender, 'dropped');
  // Finished off where he lay, he was already counted down.
  if (standing) defender.knockdowns += 1;
  defender.punch = null;
  defender.rush = null;
  defender.clinch = null;
  event.effects.push(reason);
  event.knockout = true;
  if (standing && world.fighters[event.attacker]) world.fighters[event.attacker].stats.knockdownsScored += 1;
  world.events.push({ time: world.time, kind, fighter: defender.id, attacker: event.attacker, punch: event.punch, point: event.point, effects: [reason] });
  // Heard: a man killed, bled out, drowned or cut down past going on dies aloud; one knocked cold goes silent.
  if (world.ear && kind !== 'knockout') soundVoice(world, defender, 'death', 1);
}

/** Down, counted: the muscles let go and the count begins. */
function knockDown(world, defender, event, reason) {
  defender.state = 'down';
  defender.stagger = 0;
  shakenLoose(world, defender);
  defender.knockdowns += 1;
  defender.punch = null;
  defender.rush = null;
  defender.clinch = null;
  // A man little hurt is up sooner (WORLD.rise.freshDown of the count when fresh).
  const harmed = WORLD.rise.freshDown + (1 - WORLD.rise.freshDown) * bodyHarm(defender);
  defender.downTimer = (WORLD.downSecondsMin + world.random() * WORLD.downSecondsRange) * harmed + defender.knockdowns;
  event.effects.push(reason);
  if (world.fighters[event.attacker]) world.fighters[event.attacker].stats.knockdownsScored += 1;
}

function trackHandSpeed(fighter) {
  // Only the punch on its way in: after contact the glove's speed is rebound.
  if (!fighter.punch || fighter.punch.landed || fighter.punch.t > fighter.punch.spec.extendUntil) return;
  const hand = fighter.punch.limb;
  const speed = vec.length(point(fighter.v, hand));
  fighter.punch.peakSpeed = Math.max(fighter.punch.peakSpeed, speed);
  fighter.stats.lastHandSpeed = fighter.punch.peakSpeed;
  fighter.stats.maxHandSpeed = Math.max(fighter.stats.maxHandSpeed, speed);
}

/** The winning corner once the other has no fighter able to continue. */
export function boutWinner(world) {
  const alive = (corner) => world.fighters.some((fighter) => fighter.corner === corner && inFight(fighter));
  if (!alive('red')) return 'blue';
  if (!alive('blue')) return 'red';
  return null;
}
