// Golden data for the solver's helpers (slice C7.2) that its phase parity does not reach: node unity/Tools~/golden/solver-helpers.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/solver-helpers.json
// physics.js's weapon pose maths (quatFromTo, quatMultiply, quatRotate, rotateAbout, turnLimit over every weapon), handVelocityOf,
// shieldDisc over every shield, floorUnder (no arena, a flat one, a drop edge), sightAngle and blindside, jointName, and the knocks'
// shares (dazedShare, staggerShare, armoured): each on fixed edge cases and a fixed-seed spread, run by the real module (a private
// function: its own source text, compiled alone with the module's bindings it names). Encoding: a number is `f64`, undefined "u", null null.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root, writeGolden } from './run.mjs';

const physics = await load('src/physics.js');
const { vec, yawRotate } = await load('src/pose.js');
const { P } = await load('src/body.js');
const { WORLD } = await load('src/physics/config.js');
const { SHIELDS, WEAPONS } = await load('src/weapons.js');

/** A top-level `function name(...)` of physics.js the module does not export, compiled alone with the bindings it reads. */
function privateWith(name, bindings) {
  const text = readFileSync(join(root, 'src/physics.js'), 'utf8').replace(/\r\n/g, '\n');
  const start = text.indexOf(`\nfunction ${name}(`) + 1;
  const end = text.indexOf('\n}\n', start);
  if (start <= 0 || end < 0) throw new Error(`physics.js: no top-level function ${name}`);
  const names = Object.keys(bindings);
  return new Function(...names, `"use strict";\n${text.slice(start, end + 2)}\nreturn ${name};`)(...names.map((key) => bindings[key]));
}

const { point } = physics;
const quatMultiply = privateWith('quatMultiply', {});
const rotateAbout = privateWith('rotateAbout', { vec });
const jointName = privateWith('jointName', {});
const blindside = privateWith('blindside', { yawRotate, vec, point, P, sightAngle: physics.sightAngle });

// A fixed-seed spread (mulberry32): the same numbers on every run.
let seed = 0x2c72;
const random = () => {
  seed = (seed + 0x6d2b79f5) | 0;
  let t = seed;
  t = Math.imul(t ^ (t >>> 15), t | 1);
  t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};
const between = (lo, hi) => lo + (hi - lo) * random();
const unit = () => vec.normalize([between(-1, 1), between(-1, 1), between(-1, 1)]);
const spread = (n, lo, hi) => Array.from({ length: n }, () => between(lo, hi));
// A body's 15 particles (x or v), 0 but at the ones given ({ index: [x, y, z] }): only those are read, and only those are written here.
const body = (at) => {
  const array = new Array(45).fill(0);
  for (const index of Object.keys(at)) array.splice(Number(index) * 3, 3, ...at[index]);
  return array;
};
const enc = (value) => (value === undefined ? 'u' : value === null ? null : typeof value === 'number' ? f64(value) : Array.isArray(value) || ArrayBuffer.isView(value) ? Array.from(value, enc) : value);

// ---- weapon pose maths ----
const quatFromTo = [];
const pairs = [
  [[1, 0, 0], [1, 0, 0]],
  [[1, 0, 0], [-1, 0, 0]],
  [[0, 1, 0], [0, -1, 0]],
  [[0, 0, 1], [0, 0, -1]],
  [vec.normalize([0.95, 0.3, 0]), vec.normalize([-0.95, -0.3, 0])],
  [[1, 0, 0], vec.normalize([-1, 1e-3, 0])],
  [[0, 1, 0], [1, 0, 0]],
];
for (let index = 0; index < 16; index += 1) pairs.push([unit(), unit()]);
for (const [a, b] of pairs) quatFromTo.push({ a: enc(a), b: enc(b), out: enc(physics.quatFromTo(a, b)) });

const quats = [];
for (let index = 0; index < 10; index += 1) quats.push(physics.quatFromTo(unit(), unit()));
const quatMultiplyCases = [];
for (let index = 0; index < 10; index += 1) quatMultiplyCases.push({ a: enc(quats[index]), b: enc(quats[(index + 3) % 10]), out: enc(quatMultiply(quats[index], quats[(index + 3) % 10])) });
quatMultiplyCases.push({ a: enc([0, 0, 0, 1]), b: enc(quats[0]), out: enc(quatMultiply([0, 0, 0, 1], quats[0])) });

const quatRotateCases = [];
for (let index = 0; index < 10; index += 1) {
  const v = [between(-2, 2), between(-2, 2), between(-2, 2)];
  quatRotateCases.push({ q: enc(quats[index]), v: enc(v), out: enc(physics.quatRotate(quats[index], v)) });
}

const rotateAboutCases = [];
const turns = [
  [[1, 0, 0], [0, 0, 0], 0.01],
  [[1, 0, 0], [0, 1e-8, 0], 0.01],
  [[0, 1, 0], [0, 0, 30], 1 / 480],
  [[1, 0, 0], [0, 25, 0], 1 / 480],
];
for (let index = 0; index < 12; index += 1) turns.push([unit(), [between(-30, 30), between(-30, 30), between(-30, 30)], between(0, 1 / 60)]);
for (const [v, angular, time] of turns) rotateAboutCases.push({ v: enc(v), angular: enc(angular), time: enc(time), out: enc(rotateAbout(v, angular, time)) });

const turnLimit = Object.keys(WEAPONS).map((kind) => ({ kind, out: enc(physics.turnLimit(WEAPONS[kind])) }));

// ---- handVelocityOf: the hand's speed capped at its top speed (x 1.15), over what carries it ----
const handVelocity = [];
const topSpeed = spread(15, 4, 14);
const carriers = [undefined, null, [3, 0.1, -2], 'run'];
for (let index = 0; index < 16; index += 1) {
  const hand = index % 2 ? P.rHand : P.lHand;
  const speed = spread(3, -25, 25);
  const carried = carriers[index % 4];
  const fighter = { v: body({ [hand]: speed }), body: { topSpeed } };
  if (carried === 'run') fighter.rootVelocity = [between(-6, 6), between(-6, 6)];
  else if (carried !== undefined) fighter.carrier = carried;
  handVelocity.push({ index: hand, v: enc(speed), carrier: enc(fighter.carrier), rootVelocity: enc(fighter.rootVelocity), out: enc(physics.handVelocityOf(fighter, hand)) });
}

// ---- shieldDisc: every shield, held at the forearm, square, in a wall and as a roof ----
const shieldDisc = [];
const poses = [[undefined, null], ['wall', null], ['roof', null], ['wall', { name: 'shieldBlock' }], ['roof', { name: 'parry' }]];
const disc = (kind, elbow, hand, yaw, shieldPose, defence) => {
  const out = physics.shieldDisc({ shield: { spec: SHIELDS[kind] }, x: body({ [P.lElbow]: elbow, [P.lHand]: hand }), yaw, shieldPose, defence });
  return { kind, elbow: enc(elbow), hand: enc(hand), yaw: enc(yaw), shieldPose: enc(shieldPose), defence: defence?.name ?? null, centre: enc(out.centre), normal: enc(out.normal), up: enc(out.up), across: enc(out.across), radius: enc(out.radius) };
};
const kinds = Object.keys(SHIELDS);
for (const kind of kinds) shieldDisc.push(disc(kind, spread(3, -1, 2), spread(3, -1, 2), between(-Math.PI, Math.PI), undefined, null));
for (let index = 0; index < poses.length; index += 1) {
  const [shieldPose, defence] = poses[index];
  shieldDisc.push(disc(kinds[index % kinds.length], spread(3, -1, 2), spread(3, -1, 2), between(-Math.PI, Math.PI), shieldPose, defence));
}
// The forearm along the facing: no normal off it (the facing is the normal).
shieldDisc.push(disc(kinds[0], [0, 1.2, 0], [0.3, 1.2, 0], 0, undefined, null));

// ---- the floor: no arena, a flat one, a drop edge ----
const floorUnder = [];
const arenas = [undefined, null, { halfX: 5, halfZ: 5 }, { halfX: 5, halfZ: 5, drop: { at: 1.5, floor: -1.1 } }];
for (const arena of arenas) {
  for (const z of [-2, 0, 1.5, 1.5000000000000002, 3]) {
    floorUnder.push({ arena: arena === undefined ? 'u' : arena === null ? null : arena.drop ? { at: enc(arena.drop.at), floor: enc(arena.drop.floor) } : {}, z: enc(z), out: enc(physics.floorUnder(arena, z)) });
  }
}

// ---- sight: a locked helm's slit, a visor's own angle, the default; and who stands outside it ----
const gears = [{ headLocked: true }, { headLocked: true, sight: 0.4 }, { headLocked: false, sight: 0.6 }, { headLocked: false, sight: null }, { headLocked: false }];
const sightAngle = gears.map((gear) => ({ headLocked: gear.headLocked, sight: enc(gear.sight), out: enc(physics.sightAngle({ body: { gear } })) }));
const blindsideCases = [];
for (let index = 0; index < 20; index += 1) {
  const gear = gears[index % gears.length];
  const from = spread(3, -3, 3);
  // (The first: one stands on the other's spot, no way between them.)
  const to = index === 0 ? [from[0], 1, from[2]] : spread(3, -3, 3);
  const defender = { x: body({ [P.pelvis]: from }), yaw: between(-Math.PI, Math.PI), body: { gear } };
  const attacker = { x: body({ [P.pelvis]: to }) };
  blindsideCases.push({ headLocked: gear.headLocked, sight: enc(gear.sight), defender: enc(from), yaw: enc(defender.yaw), attacker: enc(to), out: blindside(defender, attacker) });
}

// ---- joint names, as breakJoint writes them ----
const jointNames = ['lShoulder', 'rShoulder', 'lElbow', 'rElbow', 'lWrist', 'rWrist', 'lHip', 'rHip', 'lKnee', 'rKnee', 'lAnkle', 'rAnkle', 'neck', 'spine', 'left', 'l', 'lr', 'rX', ''];
const jointNameCases = jointNames.map((joint) => ({ joint, out: jointName(joint) }));

// ---- the knocks' shares ----
const dazedShare = [];
for (const [dazed, dazedFor] of [[0, 0], [1, 0], [0, 2], [1.5, 3], [3, 3], [-1, 2], [2, -1], [NaN, 2], [1, NaN]]) dazedShare.push({ dazed: enc(dazed), dazedFor: enc(dazedFor), out: enc(physics.dazedShare({ dazed, dazedFor })) });
const staggerShare = [];
for (const [stagger, staggerFor, floor] of [[0, 0, 0.4], [0.5, 1, 0.4], [1, 1, 0.25], [0.3, 1.7, 0], [-1, 1, 0.5], [0.2, 0, 0.5], [NaN, 1, 0.5]]) staggerShare.push({ stagger: enc(stagger), staggerFor: enc(staggerFor), floor: enc(floor), out: enc(physics.staggerShare({ stagger, staggerFor }, floor)) });
const armoured = [];
for (const blunt of [0, WORLD.stagger.armouredFrom - 1e-9, WORLD.stagger.armouredFrom, 0.9, NaN]) armoured.push({ blunt: enc(blunt), out: physics.armoured({ body: { gear: { protection: { blunt } } } }) });

// ---- deliverImpulse: a push spread over its shares; the trunk's knocks the whole body; a pose's speed (a Float32Array) kept with it ----
const deliverImpulse = [];
const masses = spread(15, 2, 12);
const pushes = [
  { shares: [[P.pelvis, 1], [P.lHip, 0.5], [P.rHip, 0.5]], pose: true },
  { shares: [[P.neck, 1], [P.lShoulder, 0.7], [P.head, 0.4]], pose: true, braced: 0.3, massShare: 0.9 },
  { shares: [[P.rHand, 1], [P.rElbow, 0.5]], pose: true },
  { shares: [[P.lHand, 1]], pose: true, holding: true },
  { shares: [[P.pelvis, 1], [P.rKnee, 0.5]], pose: false, braced: 10 },
  { shares: [[P.lFoot, 0]], pose: true },
];
for (const push of pushes) {
  const v = spread(45, -3, 3);
  const pose = push.pose ? Float32Array.from(spread(45, -3, 3)) : null;
  const knock = spread(3, -1, 1);
  const fighter = { stillFor: 0.4, body: { masses, massKg: 78.5 }, knock: [...knock], v: Float64Array.from(v), poseVelocity: pose ? Float32Array.from(pose) : undefined };
  const direction = unit();
  const impulse = between(5, 60);
  const args = { fighter, shares: push.shares, direction, impulse };
  if (push.braced !== undefined) args.braced = push.braced;
  if (push.massShare !== undefined) args.massShare = push.massShare;
  if (push.holding !== undefined) args.holding = push.holding;
  physics.deliverImpulse(args);
  deliverImpulse.push({
    shares: push.shares.map(([index, share]) => [index, enc(share)]), direction: enc(direction), impulse: enc(impulse), braced: enc(push.braced), massShare: enc(push.massShare), holding: enc(push.holding),
    v: enc(v), poseVelocity: enc(pose), knock: enc(knock),
    outV: enc(fighter.v), outPoseVelocity: enc(fighter.poseVelocity), outKnock: enc(fighter.knock), outStillFor: enc(fighter.stillFor),
  });
}

writeGolden('solver-helpers', {
  impulseMasses: enc(masses),
  deliverImpulse,
  quatFromTo,
  quatMultiply: quatMultiplyCases,
  quatRotate: quatRotateCases,
  rotateAbout: rotateAboutCases,
  turnLimit,
  handTopSpeed: enc(topSpeed),
  handVelocityOf: handVelocity,
  shieldDisc,
  floorUnder,
  sightAngle,
  blindside: blindsideCases,
  jointName: jointNameCases,
  dazedShare,
  staggerShare,
  armoured,
});
