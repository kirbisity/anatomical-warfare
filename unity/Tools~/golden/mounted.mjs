// Golden data for src/physics/mounted.js (slice C7.5b): node unity/Tools~/golden/mounted.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/mounted.json
// The module's tables (HORSE_SHAPE; GAITS through gaitAt, which hands out its entries) and its pure exports, run by the real module over
// the values its callers pass and over edges: gaitAt over speeds (the changes, either side of them, -0, NaN, the infinities); a spread of
// horses (every breed, standing, walking, galloping, backing, falling, down, banked, rolled, sunk, shoved, lame, bleeding; as stepHorse,
// poseHorse and createHorse leave a horse's keys) through turnRadius, yawAccelOf, turnAhead, horsePoint, horseMotion, horseVelocityAt,
// hoofSpeed (its own gait and each of GAITS), horseTiring, horseHealth and turretLine; horseLoadTiring over burdens; barded over every
// barding's every part, energies, blows (cut, thrust, blunt, mixed) and the options hitHorse passes; mountFootprint over every breed and
// robot dog a kit can name. The phases (stepHorse, strikeHorses, collideHorses, horseTimers) are checked by phase parity instead.
//
// Encoding: a number is `f64` ("<JS text> <bits hex>"); a string is itself; true/false; null; undefined is {"u":0}; an array is a JSON
// array; an object is {"o":{key: value}} in Object.keys order. A horse is written as its keys (`spec` as its breed's key: createHorse's
// spec is the breed's table object). The spread is a fixed-seed mulberry32: the same file on every run.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`mounted golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const M = await load('src/physics/mounted.js');
const { HORSES, BARDING } = await load('src/horses.js');

function enc(x) {
  if (x === undefined) return { u: 0 };
  if (x === null) return null;
  if (typeof x === 'number') return f64(x);
  if (typeof x === 'string' || typeof x === 'boolean') return x;
  if (Array.isArray(x)) return x.map(enc);
  return { o: Object.fromEntries(Object.keys(x).map((key) => [key, enc(x[key])])) };
}

function mulberry32(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
const random = mulberry32(7505);
const between = (low, high) => low + (high - low) * random();

const out = {};

// ---- the tables ----------------------------------------------------------------------------------------------------------------------------
const S = M.HORSE_SHAPE;
out.shape = {
  keys: Object.keys(S),
  parts: S.parts.map((p) => [Object.keys(p), p.key, p.part, enc(p.a), enc(p.b), f64(p.radius), f64(p.mass)]),
  legs: S.legs.map((l) => [Object.keys(l), l.key, l.fore, enc(l.root), f64(l.mass)]),
  legRadius: f64(S.legRadius),
  brain: [Object.keys(S.brain), enc(S.brain.at), f64(S.brain.radius)],
  upperLeg: f64(S.upperLeg),
  lowerLeg: f64(S.lowerLeg),
  seat: enc(S.seat),
};
// GAITS is not exported: gaitAt hands out its entries, each once, in order of `upTo`.
const GAITS = [];
for (const speed of [0, 1, 3, 6, 100]) GAITS.push(M.gaitAt(speed));
out.gaits = GAITS.map((g) => [Object.keys(g), g.name, f64(g.upTo), f64(g.hz), f64(g.duty), Object.keys(g.phase), Object.keys(g.phase).map((key) => f64(g.phase[key]))]);

// ---- gaitAt ----------------------------------------------------------------------------------------------------------------------------------
const SPEEDS = [0, -0, 0.1, 0.3, 0.30000000000000004, 2.4, 2.4000000000000004, 4.6, 4.6000000000000005, 7.5, 7.500000000000001, 12, 1e9, Infinity, -Infinity, NaN, -0.3, -1, -7.6, 5e-324];
for (let i = 0; i < 20; i += 1) SPEEDS.push(between(-3, 16));
out.gaitAt = SPEEDS.map((speed) => [f64(speed), M.gaitAt(speed)?.name ?? null]);

// ---- horses ----------------------------------------------------------------------------------------------------------------------------------
const BREEDS = Object.keys(HORSES);
const STATES = ['up', 'up', 'up', 'up', 'falling', 'down'];
const PACES = [0, 0.2, 1.5, 3.5, 6, 9, null, -1.2, 2.4, 7.5];
const horses = [];
for (let i = 0; i < 60; i += 1) {
  const breed = BREEDS[i % BREEDS.length];
  const spec = HORSES[breed];
  const pace = PACES[i % PACES.length];
  const state = STATES[i % STATES.length];
  const horse = {
    spec,
    withers: spec.withers,
    burden: between(0.1, 0.7),
    tire: i % 9 === 0 ? 0 : between(0, 1),
    paces: { gallop: spec.gallop * between(0.7, 1), canter: spec.canter, trot: spec.trot, walk: spec.walk },
    at: [between(-25, 25), between(-15, 15)],
    yaw: between(-Math.PI, Math.PI),
    speed: pace === null ? spec.gallop * between(0.8, 1) : pace,
    yawRate: i % 4 === 0 ? 0 : between(-1.2, 1.2),
    shove: i % 3 === 0 ? [0, 0] : [between(-1, 1), between(-1, 1)],
    stride: between(0, 1),
    state,
    fall: state === 'up' ? 0 : between(0, 1),
    roll: state === 'up' ? 0 : between(-1.6, 1.6),
    bleed: i % 5 === 0 ? 0 : between(0, 0.01),
    bloodLost: i % 7 === 0 ? 0 : between(0, 0.3),
    trauma: i % 6 === 0 ? 0 : between(0, 4000),
    bob: between(-0.03, 0.03),
    pitch: i % 2 === 0 ? 0 : between(-0.06, 0.06),
    rock: i % 3 === 1 ? 0 : between(-0.04, 0.04),
  };
  if (i % 4 !== 3) horse.yawWant = between(-1.2, 1.2);
  if (i % 5 !== 4) {
    horse.bankRate = between(-0.8, 0.8);
    horse.bank = i % 5 === 1 ? 0 : between(-0.3, 0.3);
  }
  if (i % 6 === 2) horse.sunk = between(0, 0.25);
  if (i % 8 === 5) horse.lame = true;
  horses.push(horse);
}
const LOCALS = [[0, 0, 0], [1, 0, 0], [0, 1, 0], [0, 0, 1], [0.5, 0.9, -0.2], [-0.4, 1.1, 0.15], [0.84, 0.92, 0]];
const TURNS = [0, 0.05, 0.1, 1, 5, 10, -10, 30];
const AHEAD = [0, 1 / 480, 0.05, 0.2, 1];
const TIRING = [[1, 1 / 480], [0.5, 0.1], [0, 1], [1, 10], [0.3, 1 / 60]];
const TURRET = [[0, 0], [0.5, 0.2], [-1, -0.3], [Math.PI, 0.7]];
const horseIn = (horse) => {
  const keys = {};
  for (const key of Object.keys(horse)) keys[key] = key === 'spec' ? Object.keys(HORSES).find((name) => HORSES[name] === horse.spec) : horse[key];
  return enc(keys);
};
out.horses = horses.map((horse) => {
  const W = horse.withers;
  return {
    horse: horseIn(horse),
    turnRadius: TURNS.map((speed) => [f64(speed), f64(M.turnRadius(horse, speed))]),
    yawAccel: f64(M.yawAccelOf(horse)),
    turnAhead: AHEAD.map((seconds) => [f64(seconds), f64(M.turnAhead(horse, seconds))]),
    horsePoint: LOCALS.map((local) => {
      const at = local.map((v) => v * W);
      return [enc(at), enc(M.horsePoint(horse, at))];
    }),
    motion: enc(M.horseMotion(horse)),
    velocityAt: [[horse.at[0], 0, horse.at[1]], [horse.at[0] + 1, 1.2, horse.at[1] - 0.5], [horse.at[0] - 0.7, 0.4, horse.at[1] + 0.9]].map((at) => [enc(at), enc(M.horseVelocityAt(horse, at))]),
    hoofSpeed: f64(M.hoofSpeed(horse)),
    hoofSpeedByGait: GAITS.map((gait) => [gait.name, f64(M.hoofSpeed(horse, gait))]),
    tiring: TIRING.map(([pace, h]) => [f64(pace), f64(h), f64(M.horseTiring(horse, pace, h))]),
    health: enc(M.horseHealth(horse)),
    turretLine: TURRET.map(([pan, tilt]) => [f64(pan), f64(tilt), enc(M.turretLine(horse, pan, tilt))]),
  };
});
out.healthOfNull = enc(M.horseHealth(null));

// ---- horseLoadTiring -------------------------------------------------------------------------------------------------------------------------
const BURDENS = [0, 0.15, 0.2, 0.25, 0.3, 0.55, 1, 2, -1, 0.15000000000000002];
for (let i = 0; i < 10; i += 1) BURDENS.push(between(0, 1));
out.horseLoadTiring = BURDENS.map((burden) => [f64(burden), f64(M.horseLoadTiring(burden))]);

// ---- barded -------------------------------------------------------------------------------------------------------------------------------------
const MIXES = [{ cut: 0.85, pierce: 0, blunt: 0.15 }, { cut: 0, pierce: 0.9, blunt: 0.1 }, { cut: 0, pierce: 0, blunt: 1 }, { cut: 0.4, pierce: 0.4, blunt: 0.2 }, { cut: 0.8, pierce: 0, blunt: 0.2 }];
const OPTIONS = [undefined, { edgeDraw: 0.5 }, { pointShare: 0.3, sharp: 0.8, slice: 1.2, width: 0.004, edgeDraw: 0.2, pointDraw: 0.9, crush: 0.3 }, { pointShare: 0, sharp: 1, slice: 1, edgeDraw: 1, pointDraw: 0, crush: 1 }];
const ENERGIES = [0, 40, 120, 300, 1500];
out.barded = [];
for (const kit of Object.keys(BARDING)) {
  for (const part of Object.keys(BARDING[kit].parts)) {
    for (const energy of ENERGIES) {
      for (let m = 0; m < MIXES.length; m += 1) {
        for (let o = 0; o < OPTIONS.length; o += 1) {
          const result = M.barded(BARDING[kit].parts[part], energy, MIXES[m], OPTIONS[o]);
          out.barded.push([kit, part, f64(energy), m, o, enc(result)]);
        }
      }
    }
  }
}
out.bardedMixes = MIXES.map(enc);
out.bardedOptions = OPTIONS.map(enc);

// ---- harmHorse ------------------------------------------------------------------------------------------------------------------------------------
// Successive blows on one part of a horse (the wound summed left to right, :1558), each below what draws world.random (a point past the heart's
// or the brain's depth) or brings it down (a broken leg, a stunning blow to the head, the blows past trunkFatal): its wounds, bleed, trauma and
// the event's effects after each. The world is a stand-in that throws if harmHorse draws or brings the horse down.
const HURT = [['chest', 'chest'], ['body', 'body'], ['neck', 'neck'], ['head', 'head'], ['lFore', 'legs'], ['rHind', 'legs'], ['rFore', 'legs']];
const world = { time: 0, events: [], fighters: [], random: () => { throw new Error('mounted golden: harmHorse drew world.random'); } };
// (A draw of all 53 bits: `between`'s 32 leave sums of a few of them exact in either order.)
const fine = (low, high) => low + (high - low) * (random() + random() / 4294967296);
let reordered = 0;
out.harmHorse = [];
for (let i = 0; i < 28; i += 1) {
  const breed = BREEDS[i % BREEDS.length];
  const [key, part] = HURT[i % HURT.length];
  const horse = { spec: HORSES[breed], mass: HORSES[breed].mass + fine(0, 40), state: 'up', bleed: 0, bloodLost: 0, trauma: 0, wounds: {}, brain: null };
  if (i % 4 === 3) horse.wounds = { body: fine(0, 30), [key]: fine(0, 30) };
  const before = horseIn({ spec: horse.spec, mass: horse.mass, wounds: { ...horse.wounds } });
  const capsule = { key, part, radius: fine(0.05, 0.2) };
  const hits = [];
  for (let k = 0; k < 3; k += 1) {
    const harm = { blunt: k === 1 && i % 3 === 0 ? 0 : fine(0, 60), cut: i % 5 === 1 ? 0 : fine(0, 70), pierce: k === 2 && i % 2 === 0 ? 0 : fine(0, 40) };
    const was = horse.wounds[key] ?? 0;
    if ((was + harm.cut + harm.pierce + harm.blunt) !== (was + (harm.cut + harm.pierce + harm.blunt))) reordered += 1;
    const event = { effects: [] };
    M.harmHorse(world, horse, capsule, harm, event);
    if (horse.state !== 'up' || world.events.length) throw new Error('mounted golden: harmHorse brought the horse down');
    hits.push({ harm: enc(harm), wounds: enc(horse.wounds), bleed: f64(horse.bleed), trauma: f64(horse.trauma), lame: enc(horse.lame), effects: event.effects });
  }
  out.harmHorse.push({ horse: before, capsule: enc(capsule), hits });
}
// (The cases must tell the two orders apart, or they prove nothing about it.)
if (reordered < 10) throw new Error(`mounted golden: only ${reordered} hits where the wound's order of addition matters`);
out.harmHorseReordered = reordered;

// ---- mountFootprint -----------------------------------------------------------------------------------------------------------------------------
const MOUNTS = [...BREEDS, 'go2', 'vision60'];
out.mountFootprint = MOUNTS.map((horse) => {
  const inputs = { outfit: { kind: 'knight', design: 0, horse }, mounted: true };
  return [enc(inputs), enc(M.mountFootprint(inputs))];
});

writeGolden('mounted', out);
