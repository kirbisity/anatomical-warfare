// Golden data for the leaf body modules (slice C4a): node unity/Tools~/golden/leafbody.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/leafbody.json
// src/aging.js, src/physiology.js, src/maiming.js, src/armourkinds.js, src/coverage.js: every table (every leaf by its float64 bits, the keys of every object in
// Object.keys order) and every exported function (plus the private ageCurve) on a fixed-seed spread of inputs with the edges (undefined members, NaN, +-Infinity,
// out-of-range values, unknown names). Every number is `f64` (text and bits); an input member that is undefined is left out of its object.
// The expectations are the JS's own results. Which groups the C# test holds to the bits and which to 1e-9 relative (a transcendental in the path) is in the test.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, privateFunction, writeGolden } from './run.mjs';

// The golden is the JS engine's own numbers (Math.pow, log, exp), so it is made on the pinned baseline Node only.
if (process.version !== 'v22.23.5') throw new Error(`leafbody golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const aging = await load('src/aging.js');
const physiology = await load('src/physiology.js');
const maiming = await load('src/maiming.js');
const armourkinds = await load('src/armourkinds.js');
const coverage = await load('src/coverage.js');
const outfits = await load('src/outfits.js');

// ---- a seeded generator (mulberry32), local to this script ------------------------------------------------------------------------------------
let state = 20261205;
const next = () => {
  state = (state + 0x6d2b79f5) >>> 0;
  let t = state;
  t = Math.imul(t ^ (t >>> 15), t | 1);
  t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};
const between = (low, high) => low + (high - low) * next();
const pick = (list) => list[Math.floor(next() * list.length)];

// ---- tables -------------------------------------------------------------------------------------------------------------------------------------
const leaves = [];
const objects = [];
const arrays = [];
function walk(value, path) {
  if (typeof value === 'number') leaves.push({ path, kind: 'num', value: f64(value) });
  else if (typeof value === 'string') leaves.push({ path, kind: 'str', value });
  else if (typeof value === 'boolean') leaves.push({ path, kind: 'bool', value });
  else if (value === null) leaves.push({ path, kind: 'null' });
  else if (value instanceof Set) walk([...value], path);
  else if (Array.isArray(value)) {
    if (value.every((x) => typeof x === 'number')) leaves.push({ path, kind: 'arr', value: value.map(f64) });
    else {
      arrays.push({ path, length: value.length });
      value.forEach((item, index) => walk(item, `${path}[${index}]`));
    }
  } else {
    objects.push({ path, keys: Object.keys(value) });
    for (const key of Object.keys(value)) walk(value[key], `${path}.${key}`);
  }
}
const TABLES = {
  AGEING: aging.AGEING, GREYING: aging.GREYING, PHYSIOLOGY: physiology.PHYSIOLOGY, STATS: physiology.STATS, REFERENCE_PROFILES: physiology.REFERENCE_PROFILES,
  MAIMING: maiming.MAIMING, ARM_CUTS: maiming.ARM_CUTS, LEG_CUTS: maiming.LEG_CUTS, ARMOR_KINDS: armourkinds.ARMOR_KINDS,
  ARMOUR_COVER: coverage.ARMOUR_COVER, EDGE_TURNS: coverage.EDGE_TURNS, COVERED_STUFF: coverage.COVERED_STUFF,
};
for (const [name, value] of Object.entries(TABLES)) walk(value, name);

// ---- encoders -----------------------------------------------------------------------------------------------------------------------------------
/** An input object: numbers as f64, the rest as they are; undefined members left out. */
const enc = (object) => {
  const out = {};
  for (const [key, value] of Object.entries(object)) {
    if (value === undefined) continue;
    out[key] = typeof value === 'number' ? f64(value) : value && typeof value === 'object' && !Array.isArray(value) ? enc(value) : value;
  }
  return out;
};
const edgeNumbers = [0, -0, NaN, Infinity, -Infinity];

// ---- aging --------------------------------------------------------------------------------------------------------------------------------------
const ageCurve = privateFunction('src/aging.js', 'ageCurve');
const ageAt = [undefined, 0, -5, 17.9, 18, 25, 27, 30, 35, 40, 49.999, 50, 57, 60, 70, 80, 90, 99.5, 100, 130, NaN, Infinity, -Infinity];
const exerciseAt = [undefined, 0, -0, 0.25, 0.5, 0.75, 1, 1.5, -1, NaN];
const ageing = [];
const ageingInputs = () => ({ sex: pick(['male', 'female', undefined, 'other']), age: next() < 0.7 ? pick(ageAt) : between(10, 110), exercise: next() < 0.6 ? pick(exerciseAt) : next() });
for (let i = 0; i < 240; i += 1) {
  const inputs = ageingInputs();
  const opts = {};
  const mode = i % 4;
  if (mode >= 1) opts.bodyFat = next() < 0.5 ? pick([0, 0.15, 0.3, 0.45, 0.8, -0.1, NaN]) : next();
  if (mode >= 2) opts.starving = next() < 0.5 ? pick([0, 0.5, 1, 1.5, -0.2, NaN]) : next();
  const result = mode === 0 ? aging.ageing(inputs) : mode === 3 ? aging.ageing(inputs, opts) : aging.ageing(inputs, opts);
  ageing.push({ inputs: enc(inputs), opts: enc(opts), result: Object.fromEntries(Object.entries(result).map(([key, value]) => [key, f64(value)])) });
}
const curves = [];
for (const key of Object.keys(aging.AGEING)) {
  const points = aging.AGEING[key];
  const lists = Array.isArray(points) ? [[key, points]] : Object.keys(points).filter((k) => Array.isArray(points[k]) && Array.isArray(points[k][0])).map((k) => [`${key}.${k}`, points[k]]);
  for (const [name, list] of lists) {
    for (const age of ageAt.filter((x) => x !== undefined).concat(Array.from({ length: 6 }, () => between(0, 120)))) {
      for (const exercise of [0, 0.4, 1, NaN]) curves.push({ table: name, age: f64(age), exercise: f64(exercise), value: f64(ageCurve(list, age, exercise)) });
    }
  }
}
// a curve of other shapes: one point, a repeated age (a zero span), unsorted
const oddCurves = [
  [[5, 0.5, 0.7]], [[18, 1, 1], [18, 0.5, 0.25], [30, 0.1, 0.2]], [[30, 1, 0.5], [20, 2, 3]], [[0, 0, 1], [10, 1, 0]],
];
const odd = [];
for (const points of oddCurves) for (const age of [-1, 0, 5, 10, 18, 19, 25, 30, 31, NaN]) for (const exercise of [0, 0.3, 1]) odd.push({ points: points.map((p) => p.map(f64)), age: f64(age), exercise: f64(exercise), value: f64(ageCurve(points, age, exercise)) });

const greyAges = [-Infinity, NaN, -1, 0, 18, 33.99999999999999, 34, 34.0000001, 40, 49.5, 50, 50.5, 65, 79.99999999999999, 80, 100, Infinity];
for (let i = 0; i < 160; i += 1) greyAges.push(between(10, 110));
const greyShare = greyAges.map((age) => ({ age: f64(age), value: f64(aging.greyShare(age)) }));
const hexOf = () => `#${Array.from({ length: 6 }, () => '0123456789abcdefABCDEF'[Math.floor(next() * 22)]).join('')}`;
const naturals = ['#000000', '#120d0a', '#ffffff', '#FFFFFF', '#aBc123', '#d6d4ce', 'red', '', '#12345', '#1234567', '#12345g', '123456', '#12 456', ...Array.from({ length: 30 }, hexOf)];
const hairAges = [NaN, -1, 30, 33, 34, 35, 42, 50, 58.5, 65, 79, 80, 90, Infinity, -Infinity];
const greyedHair = [];
for (const natural of naturals) for (const age of next() < 2 ? hairAges.filter(() => next() < 0.5) : hairAges) greyedHair.push({ natural, age: f64(age), value: aging.greyedHair(natural, age) });

// ---- physiology ---------------------------------------------------------------------------------------------------------------------------------
const heights = [undefined, 150, 160, 175, 180, 190, 205, 128];
const sexes = ['male', 'female', 'other', undefined];
const calorieAt = [undefined, 300, 800, 1200, 1500, 2200, 3000, 4000, 6000, 9000, 20000, NaN];
const frameAt = [undefined, 0.9, 1, 1.1];
function bodyInputs(over = {}) {
  return {
    sex: next() < 0.45 ? 'male' : next() < 0.8 ? 'female' : pick(sexes),
    heightCm: next() < 0.8 ? between(145, 200) : pick(heights),
    age: next() < 0.3 ? undefined : next() < 0.5 ? pick([18, 27, 40, 59, 60, 61, 75, 100]) : between(18, 95),
    exercise: next() < 0.15 ? pick(exerciseAt) : next(),
    calories: next() < 0.1 ? pick(calorieAt) : between(1000, 6500),
    ...over,
  };
}
const exerciseHours = [...[undefined, ...edgeNumbers, 0.1, 0.5, 1, 1.5, -2, 1e-12].map((x) => x), ...Array.from({ length: 40 }, () => between(-0.2, 1.2))].map((level) => ({ level: f64(level ?? NaN), undefinedLevel: level === undefined, value: f64(physiology.exerciseHours(level)) }));
const baselineLean = [];
for (let i = 0; i < 160; i += 1) {
  const inputs = bodyInputs();
  const frameLean = pick(frameAt);
  baselineLean.push({ inputs: enc(inputs), frameLean: frameLean === undefined ? null : f64(frameLean), value: f64(frameLean === undefined ? physiology.baselineLean(inputs) : physiology.baselineLean(inputs, frameLean)) });
}
const leanFat = [];
for (let i = 0; i < 120; i += 1) {
  const lean = next() < 0.15 ? pick([0, -5, NaN, 1e-9, 200]) : between(10, 120);
  const fat = next() < 0.15 ? pick([0, -1, NaN, 500]) : between(0, 100);
  leanFat.push({ lean: f64(lean), fat: f64(fat), rmr: f64(physiology.restingMetabolism(lean, fat)) });
}
const metabolicAge = [undefined, ...edgeNumbers, 0, 18, 27, 59, 60, 61, 75, 100, 130, ...Array.from({ length: 20 }, () => between(0, 110))].map((age) => ({ age: age === undefined ? null : f64(age), value: f64(age === undefined ? physiology.metabolicAge() : physiology.metabolicAge(age)) }));
const dailyExpenditure = [];
for (let i = 0; i < 120; i += 1) {
  const inputs = bodyInputs();
  const lean = between(20, 90), fat = between(3, 60);
  dailyExpenditure.push({ inputs: enc(inputs), lean: f64(lean), fat: f64(fat), value: f64(physiology.dailyExpenditure(inputs, lean, fat)) });
}
const settle = [];
const settleOf = (inputs, frameLean) => {
  const body = frameLean === undefined ? physiology.settleComposition(inputs) : physiology.settleComposition(inputs, frameLean);
  return { lean: f64(body.lean), fat: f64(body.fat), weight: f64(body.weight), bodyFat: f64(body.bodyFat), bmi: f64(body.bmi), rmr: f64(body.rmr), tdee: f64(body.tdee), weeks: f64(body.weeks), capped: body.capped };
};
const BASE = { sex: 'male', heightCm: 180, frame: 'medium', age: 28 };
for (const sex of ['male', 'female']) for (const exercise of [0, 0.3, 0.8, 1]) for (const calories of [1500, 2200, 3000, 4000, 6000]) {
  const inputs = { ...BASE, sex, exercise, calories };
  settle.push({ inputs: enc(inputs), frameLean: null, result: settleOf(inputs) });
}
for (const [over, frameLean] of [
  [{ calories: 300 }, 1], [{ calories: 700, exercise: 0.5 }, 1], [{ calories: 20000, exercise: 0.2 }, 1], [{ calories: 20000, sex: 'female' }, 0.9], [{ calories: undefined }, 1],
  [{ exercise: undefined }, 1], [{ sex: 'other', calories: 2500 }, 1], [{ sex: undefined, calories: 2500 }, 1.1], [{ heightCm: 150, calories: 1800, sex: 'female' }, 0.9],
  [{ heightCm: 205, calories: 3500 }, 1.1], [{ age: 18, calories: 3000, exercise: 0.9 }, 1], [{ age: 60, calories: 2200 }, 1], [{ age: 85, calories: 1800, exercise: 0.1 }, 1],
  [{ age: undefined, calories: 2600 }, 1], [{ age: 100, calories: 1500, sex: 'female' }, 1], [{ calories: 5000, exercise: 1 }, 1.1], [{ calories: 900, exercise: 1 }, 0.9],
  [{ calories: NaN }, 1], [{ heightCm: undefined }, 1],
]) {
  const inputs = { ...BASE, exercise: 0.3, calories: 2500, ...over };
  settle.push({ inputs: enc(inputs), frameLean: frameLean === undefined ? null : f64(frameLean), result: settleOf(inputs, frameLean) });
}
for (let i = 0; i < 40; i += 1) {
  const inputs = bodyInputs({ sex: pick(['male', 'female']), heightCm: between(145, 200) });
  const frameLean = pick([undefined, 0.9, 1, 1.1]);
  settle.push({ inputs: enc(inputs), frameLean: frameLean === undefined ? null : f64(frameLean), result: settleOf(inputs, frameLean) });
}
const caloriesForWeight = [];
const caloriesForBodyFat = [];
const calorieRange = [];
const bone = [];
for (let i = 0; i < 50; i += 1) {
  const inputs = bodyInputs({ sex: pick(['male', 'female', 'male', 'female', 'other']), heightCm: between(145, 200) });
  const frameLean = pick(frameAt);
  const weight = next() < 0.1 ? pick([10, 30, 300, NaN]) : between(35, 180);
  caloriesForWeight.push({ inputs: enc(inputs), weight: f64(weight), frameLean: frameLean === undefined ? null : f64(frameLean), value: f64(frameLean === undefined ? physiology.caloriesForWeight(inputs, weight) : physiology.caloriesForWeight(inputs, weight, frameLean)) });
  const bodyFat = next() < 0.1 ? pick([0, 0.001, 0.9, NaN]) : between(0.03, 0.5);
  caloriesForBodyFat.push({ inputs: enc(inputs), bodyFat: f64(bodyFat), frameLean: frameLean === undefined ? null : f64(frameLean), value: f64(frameLean === undefined ? physiology.caloriesForBodyFat(inputs, bodyFat) : physiology.caloriesForBodyFat(inputs, bodyFat, frameLean)) });
  if (i < 24) calorieRange.push({ inputs: enc(inputs), frameLean: frameLean === undefined ? null : f64(frameLean), value: (frameLean === undefined ? physiology.calorieRange(inputs) : physiology.calorieRange(inputs, frameLean)).map(f64) });
  const boneWeight = next() < 0.1 ? pick([0, -3, NaN, 400]) : between(30, 160);
  const boneFat = next() < 0.15 ? pick([0, 0.02, 0.17, 0.9, -0.1, NaN]) : between(0.02, 0.5);
  bone.push({ inputs: enc(inputs), weight: f64(boneWeight), bodyFat: f64(boneFat), value: f64(physiology.boneTScore(inputs, boneWeight, boneFat)) });
}
const starvation = [];
for (let i = 0; i < 40; i += 1) {
  const inputs = { sex: pick(sexes) };
  const bodyFat = next() < 0.2 ? pick([0, 0.08, 0.15, 0.17, 1, NaN, -1]) : between(0, 0.5);
  starvation.push({ inputs: enc(inputs), bodyFat: f64(bodyFat), value: f64(physiology.starvation(inputs, bodyFat)) });
}
const sprintTime = [];
for (let i = 0; i < 90; i += 1) {
  const mass = next() < 0.1 ? pick([0, NaN, 1e-9]) : between(20, 200);
  const topSpeed = next() < 0.1 ? pick([0, -3, NaN, Infinity, 1e-6]) : between(3, 13);
  const maxForce = next() < 0.12 ? pick([0, NaN, Infinity, -5]) : mass * between(0.1, 14) + (next() < 0.5 ? 0 : between(-50, 4000));
  sprintTime.push({ maxForce: f64(maxForce), topSpeed: f64(topSpeed), mass: f64(mass), value: f64(physiology.sprintTime(maxForce, topSpeed, mass)) });
}
const segmentKeys = ['lThigh', 'rThigh', 'lShank', 'rShank', 'lUpperArm', 'rUpperArm', 'lForearm', 'rForearm', 'trunk'];
const deriveStats = [];
for (let i = 0; i < 50; i += 1) {
  const inputs = bodyInputs({ sex: pick(['male', 'female', 'male', 'female', 'other']), heightCm: between(150, 200), calories: between(900, 6500) });
  if (i % 10 === 9) inputs.build = { fixed: true };
  const composition = physiology.settleComposition(inputs);
  const segments = Object.fromEntries(segmentKeys.map((key) => [key, { tissue: { muscle: between(0.4, 9) * (key === 'trunk' ? 3 : 1), fat: between(0.1, 14) }, skinRadius: between(0.025, 0.09) }]));
  const massKg = composition.weight * between(0.97, 1.05);
  const body = {
    inputs, segments, fatKg: composition.fat, tScore: between(-4, 3), composition: { ...composition }, muscleKg: between(8, 60),
    lengths: { thigh: between(0.3, 0.5), shank: between(0.3, 0.5) }, statureM: inputs.heightCm / 100,
  };
  if (i % 3 === 0) body.bodyMassKg = massKg;
  else body.massKg = massKg;
  if (i % 4 === 0) body.ageQuality = between(0.5, 1);
  if (i % 17 === 0) { body.bodyMassKg = undefined; body.massKg = undefined; }
  let stats;
  try { stats = physiology.deriveStats(body); } catch (error) { stats = null; }
  const encodedBody = {
    inputs: enc(inputs), hasBuild: Boolean(inputs.build), fatKg: f64(body.fatKg), tScore: f64(body.tScore), muscleKg: f64(body.muscleKg), statureM: f64(body.statureM), thigh: f64(body.lengths.thigh), shank: f64(body.lengths.shank),
    composition: Object.fromEntries(['lean', 'fat', 'weight', 'bodyFat', 'bmi', 'rmr', 'tdee'].map((key) => [key, f64(composition[key])])),
    segments: Object.fromEntries(segmentKeys.map((key) => [key, { muscle: f64(segments[key].tissue.muscle), fat: f64(segments[key].tissue.fat), skinRadius: f64(segments[key].skinRadius) }])),
  };
  if (body.bodyMassKg !== undefined) encodedBody.bodyMassKg = f64(body.bodyMassKg);
  if (body.massKg !== undefined) encodedBody.massKg = f64(body.massKg);
  if (body.ageQuality !== undefined) encodedBody.ageQuality = f64(body.ageQuality);
  deriveStats.push({ body: encodedBody, result: stats && Object.fromEntries(Object.entries(stats).map(([key, value]) => [key, f64(value ?? NaN)])) });
}
const inputsForProfile = [];
for (const profile of physiology.REFERENCE_PROFILES) {
  for (const [height, frameLean] of [[undefined, undefined], [175, 1], [160, 0.9], [190, 1.1], [150, 0.95]]) {
    const args = height === undefined ? [profile] : [profile, height, frameLean];
    const result = physiology.inputsForProfile(...args);
    inputsForProfile.push({ profile: profile.key, height: height === undefined ? null : f64(height), frameLean: frameLean === undefined ? null : f64(frameLean), result: enc(result) });
  }
}

// ---- maiming ------------------------------------------------------------------------------------------------------------------------------------
const levels = ['wrist', 'elbow', 'shoulder', 'ankle', 'knee', 'hip'];
const fighterOf = (spec) => ({
  body: { bodyMassKg: spec.bodyMassKg, massKg: spec.massKg, skill: spec.skill, gear: { courage: spec.courage } },
  bleed: spec.bleed, adrenaline: spec.adrenaline, state: spec.state, maimShock: spec.maimShock, maimShockAt: spec.maimShockAt,
  vessels: spec.vessels ? spec.vessels.map((v) => ({ ...v })) : undefined,
});
const randomFighterSpec = () => ({
  bodyMassKg: next() < 0.5 ? between(40, 140) : undefined, massKg: next() < 0.7 ? between(40, 140) : undefined,
  skill: next() < 0.5 ? pick([0, 0.1, 0.5, 0.85, 1, 1.5, NaN]) : undefined, courage: next() < 0.5 ? pick([0, 0.2, 0.5, 1, NaN]) : undefined,
  bleed: next() < 0.5 ? pick([0, 0.0005, 0.002, 0.01, NaN]) : undefined, adrenaline: next() < 0.5 ? pick([0, 0.3, 0.8, 1, 2, -1, NaN]) : undefined,
  state: pick(['up', 'out', 'down', undefined]), maimShock: next() < 0.6 ? pick([0, 0.4, 1.2, NaN, -0.3]) : undefined, maimShockAt: next() < 0.8 ? between(0, 100) : undefined,
  vessels: next() < 0.4 ? Array.from({ length: Math.floor(next() * 3) }, () => ({ level: pick(levels), rate: between(0, 0.05), clot: between(30, 300), clamped: next() < 0.5 })) : undefined,
});
const encFighter = (spec) => enc({ ...spec, vessels: undefined, ...(spec.vessels ? { vessels: spec.vessels.map((v) => enc(v)) } : {}) });
const encVessel = (v) => ({ level: v.level, rate: f64(v.rate), clot: f64(v.clot), clamped: v.clamped });
const brokenLevel = ['lElbow', 'rElbow', 'lKnee', 'rKnee', 'lHip', 'rHip', 'lWrist', 'lShoulder', 'rAnkle', 'Elbow', 'elbow', 'l', '', 'xHip', 'lhip', 'neck'].map((joint) => ({ joint, value: maiming.brokenLevel(joint) }));
const bloodMl = Array.from({ length: 30 }, () => { const spec = randomFighterSpec(); return { fighter: encFighter(spec), value: f64(maiming.bloodMl(fighterOf(spec))) }; });
const openArtery = [];
const draws = [0, 0.0499999, 0.05, 0.1, 0.15, 0.2, 0.28, 0.5, 0.999];
for (let i = 0; i < 160; i += 1) {
  const spec = randomFighterSpec();
  if (i % 5 === 0) { spec.bodyMassKg = undefined; spec.massKg = undefined; }
  const level = i % 29 === 28 ? 'nonesuch' : pick(levels);
  const draw = pick(draws);
  const ruin = next() < 0.3;
  const fighter = fighterOf(spec);
  let calls = 0;
  let result;
  try {
    const vessel = ruin || next() < 0.5 ? maiming.openArtery(fighter, level, () => { calls += 1; return draw; }, { ruin }) : maiming.openArtery(fighter, level, () => { calls += 1; return draw; });
    result = { vessel: encVessel(vessel), vessels: fighter.vessels.map(encVessel) };
  } catch (error) { result = { throws: true }; }
  openArtery.push({ fighter: encFighter(spec), level, draw: f64(draw), ruin, calls, result });
}
// stepping: vessels opened on a fighter, then stepped with a run of dt, recording the blood lost, the vessels' rates and how fast he bleeds
const stepVessels = [];
for (let i = 0; i < 40; i += 1) {
  const spec = randomFighterSpec();
  spec.vessels = Array.from({ length: Math.floor(next() * 4) }, () => ({ level: pick(levels), rate: between(0, 0.05), clot: pick([30, 90, 240, between(10, 300), 0, Infinity]), clamped: next() < 0.5 }));
  if (i % 7 === 0) spec.vessels = undefined;
  const fighter = fighterOf(spec);
  const steps = [];
  for (let s = 0; s < 6; s += 1) {
    const dt = pick([0, 1 / 60, 0.5, 1, 5, -0.5, NaN, between(0, 3)]);
    const lost = maiming.stepVessels(fighter, dt);
    steps.push({ dt: f64(dt), lost: f64(lost), rates: (fighter.vessels ?? []).map((v) => f64(v.rate)), now: f64(maiming.bleedingNow(fighter)), fast: maiming.bleedingFast(fighter) });
  }
  stepVessels.push({ fighter: encFighter(spec), steps });
}
const bleeding = Array.from({ length: 60 }, () => {
  const spec = randomFighterSpec();
  const fighter = fighterOf(spec);
  return { fighter: encFighter(spec), now: f64(maiming.bleedingNow(fighter)), fast: maiming.bleedingFast(fighter) };
});
const shockOf = [];
for (let i = 0; i < 90; i += 1) {
  const spec = randomFighterSpec();
  const level = i % 23 === 22 ? 'nonesuch' : pick(levels);
  const broken = next() < 0.4;
  const fighter = fighterOf(spec);
  shockOf.push({ fighter: encFighter(spec), level, broken: i % 3 === 0 ? null : broken, value: f64(i % 3 === 0 ? maiming.shockOf(fighter, level) : maiming.shockOf(fighter, level, { broken })) });
}
const shock = [];
for (let i = 0; i < 50; i += 1) {
  const spec = randomFighterSpec();
  const fighter = fighterOf(spec);
  const time = pick([0, 1, 12.5, 100, NaN, between(0, 200)]);
  const before = f64(maiming.maimFear(fighter, time));
  const amount = pick([0, 0.4, 1, -0.2, NaN, between(0, 2)]);
  maiming.feelShock(fighter, amount, time);
  shock.push({ fighter: encFighter(spec), time: f64(time), amount: f64(amount), before, afterShock: fighter.maimShock === undefined ? null : f64(fighter.maimShock), afterAt: fighter.maimShockAt === undefined ? null : f64(fighter.maimShockAt), later: f64(maiming.maimFear(fighter, time + 25)), muchLater: f64(maiming.maimFear(fighter, time + 60)) });
}
const playerStun = [];
for (let i = 0; i < 60; i += 1) {
  const spec = randomFighterSpec();
  const amount = pick([0, 0.3, 1, 2, -1, NaN, between(0, 1.5)]);
  playerStun.push({ fighter: encFighter(spec), amount: f64(amount), value: f64(maiming.playerStun(fighterOf(spec), amount)) });
}

// ---- armourkinds: pieceMaterial -----------------------------------------------------------------------------------------------------------------
const paints = [];
const seenPaint = new Set();
const addPaint = (paint) => {
  const key = paint === undefined ? 'undefined' : JSON.stringify(paint);
  if (seenPaint.has(key)) return;
  seenPaint.add(key);
  paints.push({ ...(paint === undefined ? {} : { paint }), value: armourkinds.pieceMaterial(paint) });
};
// every paint the table holds: the fourth member of any array that opens with three numbers
const collect = (value) => {
  if (Array.isArray(value)) {
    if (value.length >= 3 && value.slice(0, 3).every((x) => typeof x === 'number')) addPaint(value[3]);
    value.forEach(collect);
  } else if (value && typeof value === 'object') Object.values(value).forEach(collect);
};
collect(armourkinds.ARMOR_KINDS);
const synthetic = [
  undefined, null, '', 0, 1, true, false, 'steel', 'steel2', 'gold', 'mail', 'armor', 'pad', 'cloth', 'leather', 'top', [], [1, 2], {}, { mail: true }, { mail: 0 }, { mail: 'yes', scales: true },
  { lamellae: true }, { lamellae: true, pointDown: true }, { lamellae: 1, pointDown: 0 }, { scales: true }, { kozane: true }, { kozane: true, rows: ['steel', 'lace'] }, { studded: 12 }, { studded: 0, base: 'cloth' },
  { rivets: 4 }, { rivets: 4, base: 'cloth' }, { rivets: 4, base: 'steel' }, { rivets: 0, base: 'cloth' }, { lames: 6 }, { lames: 0 }, { lames: 3, base: 'steel2' }, { boning: true }, { boning: 1, rows: ['steel'] },
  { rows: ['steel', 'steel', 'steel2'] }, { rows: ['steel', 'lace'] }, { rows: ['pad', 'kit'] }, { rows: ['armor', 'gold'] }, { rows: ['armor', 'lace'] }, { rows: ['gold'] }, { rows: ['mail'] }, { rows: ['mail', 'mail'] },
  { rows: ['steel', 'steel2', 'mail'] }, { rows: ['gold', 'gold'] }, { rows: [] }, { rows: [], base: 'steel' }, { rows: [], base: 'armor' }, { rows: [], base: 'cloth' }, { base: 'mail' }, { base: 'gold' }, { base: 'top' },
  { base: 'steel2', front: 0.7 }, { mon: [0.68, 0.07, 'gold'], base: 'armor' }, { mon: [0.68, 0.07, 'gold'] }, { mon: [1, 2, 'steel'], base: 'steel' }, { mon: [1, 2, 'cloth'] }, { mon: [1, 2] }, { mon: 5 }, { mon: [] },
  { rows: ['steel'], base: 'gold', mon: [0, 0, 'armor'] }, { rows: ['steel', 5] }, { splints: 5, base: 'top' }, { stuff: 'mail' }, { panel: [0, 0.94, 0.995, 'cloth2'], base: 'cloth' }, { slashes: { count: 5 }, base: 'cloth' }, { back: [-0.12, 0.8, 'armor'], base: 'cloth' },
];
synthetic.forEach(addPaint);

// ---- coverage -----------------------------------------------------------------------------------------------------------------------------------
const encCover = (cover) => ({
  ...Object.fromEntries(['trunk', 'upperArm', 'forearm', 'thigh', 'shank'].map((part) => [part, cover[part].map((piece) => [f64(piece.from), f64(piece.to), piece.material, piece.slot])])),
  hand: cover.hand, foot: cover.foot,
});
const kindNames = Object.keys(armourkinds.ARMOR_KINDS);
const FULLY = { fists: 'gauntlet', hands: 'tekko', feet: 'sabaton' };
const covers = [];
const coverList = []; // the covers the part queries run on
function addCover(armorKind, opts, label) {
  const cover = opts === undefined ? coverage.coverageOf(armorKind) : coverage.coverageOf(armorKind, opts);
  const entry = { kind: armorKind === undefined ? null : armorKind, options: opts === undefined ? null : opts, cover: encCover(cover), label };
  covers.push(entry);
  return { cover, entry };
}
const allKinds = [...kindNames, 'plate', 'nonesuch', undefined];
for (const kind of allKinds) {
  for (const side of ['l', 'r']) {
    addCover(kind, { side }, 'plain');
    const full = addCover(kind, { ...FULLY, side }, 'full');
    if (side === 'l') coverList.push(full);
  }
}
for (const [fists, hands, feet] of [[null, 'tekko', null], ['gauntlet', null, 'shoe'], ['fist', 'tekko', 'sabaton'], [undefined, undefined, undefined]]) addCover('toseiDo', { fists, hands, feet }, 'options');
addCover('toseiDo', undefined, 'default');
// a kit's coverAlso: the real ones in outfits.js, on kinds with and without their own pieces
const alsoSeen = new Map();
const findAlso = (value) => {
  if (value && typeof value === 'object') for (const key of Object.keys(value)) { if (key === 'coverAlso') alsoSeen.set(JSON.stringify(value[key]), value[key]); findAlso(value[key]); }
};
findAlso(outfits.OUTFITS);
const alsos = [...alsoSeen.values()].filter((value) => typeof value === 'object');
const syntheticAlsos = [
  { trunk: [] }, { skirt: [] }, { knee: [[0.2, 1.4, 'steel']] }, { forearm: [[0.1, -0.1, 'mail']] }, { skirt: [[0.5, 'mail'], [1.3, 'steel']], thigh: [[0, 0.7, 'pad']] }, {}, { shank: [[0, 1, 'scales']], hand: [] },
  { upperArm: [[-0.5, 2, 'kozane']], trunk: [[0, 1, 'studded']] },
];
const alsoKinds = ['toseiDo', 'nanbanDo', 'plate', 'nonesuch', 'commodus', 'thraex', 'scissor', 'huque'];
for (const also of [...alsos, ...syntheticAlsos]) for (const kind of alsoKinds) for (const side of ['l', 'r']) addCover(kind, { also, side }, 'also');
addCover('toseiDo', { also: 'whole', ...FULLY }, 'whole');
addCover('nonesuch', { also: 'whole', feet: 'sabaton' }, 'whole');
addCover('plate', { also: 'whole' }, 'whole');
// arms: the other kit's sleeves (outfits.js armPieceOf), the real ones and a few of the table's own
const tables = new Map();
for (const [kind, spec] of Object.entries(outfits.OUTFITS)) {
  for (let design = 0; design < (spec.designs?.length ?? 0); design += 1) {
    try { const piece = outfits.armPieceOf(kind, design); tables.set(JSON.stringify(piece.table), piece.table); } catch (error) { /* a kit with no arm piece */ }
  }
}
const sleeves = [...tables.values()];
sleeves.push({ upperArm: undefined, forearm: undefined }, { upperArm: null, forearm: { l: [-0.1, 0.6, 1.3, 'steel'], r: null } }, { upperArm: { l: [[-0.2, 0.4, 1.2, 'mail'], [0.3, 0.9, 1.3, 'steel']], r: [-0.2, 0.8, 1.2, { rows: ['steel', 'lace'], kozane: true }] }, forearm: [-0.04, -0.04, 1.3, { splints: 5, base: 'top' }] });
for (const arms of sleeves) for (const kind of ['toseiDo', 'nonesuch', 'scissor']) for (const side of ['l', 'r']) addCover(kind, { arms, side, ...(side === 'l' ? {} : FULLY) }, 'arms');
addCover('toseiDo', { arms: sleeves[sleeves.length - 1], also: alsos[0], side: 'r' }, 'arms-also');
// a cover built by hand for the queries: overlapping pieces, cloth, edges
const handmade = {
  trunk: [{ from: 0, to: 1, material: 'cloth', slot: 'trunk' }, { from: 0.1, to: 0.6, material: 'steel', slot: 'trunk' }, { from: 0.5, to: 0.9, material: 'mail', slot: 'trunk' }],
  upperArm: [{ from: 0.2, to: 0.2, material: 'kozane', slot: 'upperArm' }], forearm: [], thigh: [{ from: 0, to: 0.5, material: 'cloth', slot: 'skirt' }, { from: 0.25, to: 0.75, material: 'cloth', slot: 'knee' }],
  shank: [{ from: NaN, to: 0.5, material: 'steel', slot: 'knee' }, { from: 0.1, to: NaN, material: 'steel', slot: 'knee' }, { from: 0, to: 1, material: 'pad', slot: 'skirt' }], hand: null, foot: null,
};
const cleanHandmade = JSON.parse(JSON.stringify({ ...handmade, shank: [] }));
const queryCovers = [...coverList.map(({ cover }) => ({ cover, source: 'kind' })), { cover: handmade, source: 'handmade' }, { cover: cleanHandmade, source: 'handmade2' }];
const queries = [];
const ts = [0, 0.0125, 0.2, 0.25, 0.5, 0.5000001, 0.75, 0.85, 0.94, 0.98, 1, 1.0000001, -0.5, NaN];
for (const [index, { cover, source }] of queryCovers.entries()) {
  const entry = { cover: encCover(cover), source, parts: {} };
  for (const part of ['trunk', 'upperArm', 'forearm', 'thigh', 'shank', 'hand', 'foot', 'nonesuch']) {
    // (the hand and the foot hold a material, not a list: where it is one, the source's `.filter` throws a TypeError)
    let out;
    try {
      out = { most: [], share: [], at: [] };
      for (const quilted of [false, true]) {
        const target = { ...cover, quilted };
        out.most.push(coverage.mostStuff(target, part));
      }
      out.share = [coverage.coveredShare(cover, part), coverage.coveredShare(cover, part, { any: true }), coverage.coveredShare(cover, part, { any: false })].map(f64);
      const list = cover?.[part];
      for (const t of ts) out.at.push(coverage.piecesAt(cover, part, t).map((piece) => (Array.isArray(list) ? list.indexOf(piece) : -1)));
    } catch (error) {
      if (!(error instanceof TypeError)) throw error;
      out = { throws: true };
    }
    entry.parts[part] = out;
  }
  queries.push(entry);
}
const piecesAtNull = { null: coverage.piecesAt(null, 'trunk', 0.5).length, undefined: coverage.piecesAt(undefined, 'hand', 0.5).length, mostNullCover: (() => { try { return coverage.mostStuff(null, 'trunk'); } catch (error) { return 'throws'; } })(), shareNull: f64(coverage.coveredShare(null, 'trunk')) };
const known = [];
// ('constructor', 'toString': inherited from Object.prototype, a name ARMOR_KINDS[...] finds in JS; not a kind, and not looked up here)
for (const kind of [...kindNames.slice(0, 5), 'plate', 'nonesuch', undefined]) {
  for (const [also, arms] of [[null, null], ['whole', null], [{ trunk: [] }, null], [null, { upperArm: null }], [null, null]]) known.push({ kind: kind === undefined ? null : kind, also: also === null ? null : also, arms: arms === null ? null : arms, value: coverage.coverageKnown(kind, also, arms) });
}
const lookups = ['toseiDo', 'plate', 'nonesuch', 'commodus', undefined].map((kind) => ({ kind: kind ?? null, has: kind !== undefined && Object.hasOwn(armourkinds.ARMOR_KINDS, kind) }));

writeGolden('leafbody', {
  tables: { leaves, objects, arrays },
  ageing, ageCurve: curves, oddCurves: odd, greyShare, greyedHair,
  exerciseHours, baselineLean, restingMetabolism: leanFat, metabolicAge, dailyExpenditure, settleComposition: settle, caloriesForWeight, caloriesForBodyFat, calorieRange, boneTScore: bone,
  starvation, sprintTime, deriveStats, inputsForProfile,
  brokenLevel, bloodMl, openArtery, stepVessels, bleeding, shockOf, feelShock: shock, playerStun,
  pieceMaterial: paints, coverageOf: covers, coverQueries: queries, piecesAtNull, coverageKnown: known, kindLookups: lookups,
});
