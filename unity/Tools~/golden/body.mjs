// Golden data for slice C6b.3 (src/body.js:200-1380 buildBody and what it calls; src/pose.js but vec and the yaw helpers):
//   node unity/Tools~/golden/body.mjs [--check]  -> unity/Assets/Hacs/Sim/Tests/Golden/body.json
// With --check the file is made again in memory and compared byte for byte with the one on disk, line endings aside (genfile.mjs: a
// checkout with core.autocrlf has CRLF): "body.json: up to date", or exit 1.
//
// buildBody over every PRESETS body (the table object itself as the raw inputs) and every WARRIORS entry's inputs (roster.js), and over
// edge inputs; on each body restPose, desiredPose for a fixed set of intents that between them take every branch of the pose (the stance's
// spread and guard, stagger, even and weight; a lean into a turn carrying hands, elbows and blades; a checked kick; knees and elbows given;
// a polearm's hands cleared of the trunk and carried forward, drawn back, across a deeply bladed trunk; a rider's reach; a shield arm; a
// runner's arms; two blades), unleaned, lockedHead, restArmAngle and armClearance; normaliseInputs and boneStrength on edges; twoBoneIK,
// tiltToward, clampReach and elbowClearOfTrunk (on several builds) directly; every key the source's tables' raw inputs carry.
//
// The PRESETS bodies are built before roster.js is loaded: roster.js:172 (unitNamed) writes a unit's name into the PRESETS entry it was made
// from (`base.name = unit`), so in a process that has loaded the roster 89 presets carry other names than body.js's (data/body.json's, the
// C#'s tables').
//
// Encoding (outfits-fns.mjs's): a number is f64 "<JS text> <bits hex>"; a string itself; true/false; null; undefined {"u":0}; an array a JSON
// array; a fresh object {"o":{...}} in Object.keys order; an object handed out by reference {"=":"<name>"}: an outfits table's or memo's
// by outfits-fns.mjs's names (the same registry, built the same way: OutfitsFixture.Resolve), or one of the raw inputs' own objects as
// "raw/<key>" (buildBody's inputs keep the raw's outfit, build, accessories ... by reference). A pose is its 15 points; `alias` lists the
// points that are the intent's own arrays ([index, key]).

import { join } from 'node:path';
import { CHECK, writeGeneratedFile } from '../genfile.mjs';
import { f64, load, root } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`body golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const O = await load('src/outfits.js');
const S = await load('src/outfitsets.js');
const { ARMOR_KINDS } = await load('src/armourkinds.js');
const B = await load('src/body.js');
const POSE = await load('src/pose.js');
const { P } = B;

// ---- outfits-fns.mjs's registry of the objects outfits.js hands out by reference (its lines 38-90, the same order) -----------------------
const KINDS = O.OUTFIT_KEYS;
const designsOf = (kind) => O.OUTFITS[kind].designs.map((_, index) => index);
for (const kind of KINDS) for (const set of O.outfitSets(kind)) O.setSpec(kind, set.key);
for (const kind of KINDS) for (const design of designsOf(kind)) O.armPieceOf(kind, design);
const HELMS = O.helmChoices();
const ARMS = O.armChoices();
const NO_HELMET = O.gearTraits({ outfit: { kind: 'knight', design: 0, bareHead: true } }).helmet;
const armOpen = KINDS.find((kind) => O.armSlotOpen(kind, 0));
const NO_ARMS = O.armSlotPieces({ outfit: { kind: armOpen, design: 0, bareArms: true } }).worn;
const NO_PROTECTION_BULLET = O.gearTraits({ outfit: { kind: 'boxing', design: 0 } }).protection.bullet;
const NAMES = new Map();
const VALUE_ONLY = new Set();
(function byValue(x) {
  if (x === null || typeof x !== 'object' || VALUE_ONLY.has(x)) return;
  VALUE_ONLY.add(x);
  for (const key of Object.keys(x)) byValue(x[key]);
})(ARMOR_KINDS);
function walk(name, x) {
  if (x === null || typeof x !== 'object' || VALUE_ONLY.has(x) || NAMES.has(x)) return;
  NAMES.set(x, name);
  for (const key of Object.keys(x)) {
    if (key.includes('/')) throw new Error(`a key with a slash: ${name} ${key}`);
    walk(`${name}/${key}`, x[key]);
  }
}
const ROOTS = {
  OUTFITS: O.OUTFITS, HELMETS: O.HELMETS, UNDER_ARMOUR: O.UNDER_ARMOUR, HAND_COVERS: O.HAND_COVERS, FOOT_COVERS: O.FOOT_COVERS, MOVEMENT: O.MOVEMENT,
  HEADGEAR: O.HEADGEAR, FACTIONS: O.FACTIONS, ARMOUR_METALS: O.ARMOUR_METALS, STEEL_FINISHES: O.STEEL_FINISHES, ARMOUR_DECOR: O.ARMOUR_DECOR, RAGS: O.RAGS,
  ARM_SLOT: O.ARM_SLOT, ARMOUR_TIERS: O.ARMOUR_TIERS, OUTFIT_KEYS: O.OUTFIT_KEYS, PICKABLE_OUTFIT_KEYS: O.PICKABLE_OUTFIT_KEYS, FACTION_KEYS: O.FACTION_KEYS,
  CLOTH_COLORS: O.CLOTH_COLORS, OUTFIT_SETS: S.OUTFIT_SETS, OUTFIT_BLURBS: S.OUTFIT_BLURBS, HELM_NAMES: S.HELM_NAMES, ARM_NAMES: S.ARM_NAMES,
};
for (const [name, table] of Object.entries(ROOTS)) walk(name, table);
const memo = (name, x) => {
  if (!NAMES.has(x)) walk(name, x);
};
for (const kind of KINDS) memo(`sets:${kind}`, O.outfitSets(kind));
for (const kind of KINDS) for (const set of O.outfitSets(kind)) memo(`spec:${kind}/${set.key}`, O.setSpec(kind, set.key));
for (const kind of KINDS) for (const design of designsOf(kind)) memo(`arm:${kind}/${design}`, O.armPieceOf(kind, design));
memo('helmChoices', HELMS);
memo('armChoices', ARMS);
memo('NO_HELMET', NO_HELMET);
memo('NO_ARMS', NO_ARMS);
memo('NO_PROTECTION/bullet', NO_PROTECTION_BULLET);

// ---- encoding ---------------------------------------------------------------------------------------------------------------------------
const F64 = /^\S+ [0-9a-f]{16}$/;
function enc(x, own = null) {
  if (x === undefined) return { u: 0 };
  if (x === null) return null;
  switch (typeof x) {
    case 'number': return f64(x);
    case 'boolean': return x;
    case 'string':
      if (F64.test(x)) throw new Error(`a string that reads as a number: ${x}`);
      return x;
    case 'object': {
      const mine = own?.get(x);
      if (mine !== undefined) return { '=': mine };
      const name = NAMES.get(x);
      if (name !== undefined) return { '=': name };
      if (Array.isArray(x)) return x.map((each) => enc(each, own));
      return { o: Object.fromEntries(Object.keys(x).map((key) => [key, enc(x[key], own)])) };
    }
    default: throw new Error(`a ${typeof x} in a result`);
  }
}
// The raw inputs' own objects (its top-level values), by name "raw/<key>".
const ownOf = (raw) => {
  const own = new Map();
  if (raw && typeof raw === 'object') for (const key of Object.keys(raw)) if (raw[key] !== null && typeof raw[key] === 'object') own.set(raw[key], `raw/${key}`);
  return own;
};
const run = (fn, own = null) => {
  try {
    return { r: enc(fn(), own) };
  } catch (error) {
    return { threw: error.constructor.name };
  }
};

// ---- the intents --------------------------------------------------------------------------------------------------------------------------
const INTENTS = [
  ['stance', {
    stance: { blade: 0.3, crouch: 0.05, width: 1.2, lean: 0.2, guardHeight: 0.02, stagger: 0.5, even: 0.5, weight: 0.4, guard: { lead: [0.15, -0.08, 0.05], rear: [0.05, -0.06, -0.07] } },
    twist: 0.2, dip: 0.03, hipYaw: 0.1, hipRoll: 0.15, lean: 0.05, roll: 0.1, headOffset: [0.02, -0.03, 0.01], shift: 0.04, sway: 0.03, kneeOut: 0.2,
    guardTight: true, guardOffset: { l: [0.01, 0.02, 0.03], r: [-0.01, 0, 0.02] },
  }],
  ['catStance', { stance: { crouch: null, weight: -0.4, stagger: null, even: undefined }, guardOffset: { r: [0.02, 0.01, 0] } }],
  ['bankBlades', {
    bank: 0.35, lHand: [0.35, 1.3, 0.15], rHand: [0.3, 1.2, -0.2], bladeDir: [0.5, -1, 0], offBladeDir: [0.4, -1, 0.1],
    weaponArms: ['r', 'l'], offArm: 'l', swinging: true, twist: -0.3,
  }],
  ['polearm', { weaponArms: ['l', 'r'], lHand: [0.5, 1.1, 0.05], rHand: [0.05, 0.95, -0.12], polearmRear: 'r', bladeDir: [1, 0, 0], weaponReach: 0.15 }],
  ['polearmDrawn', { weaponArms: ['l', 'r'], lHand: [0.1, 1.0, 0.02], rHand: [0.02, 0.9, -0.05], polearmRear: 'l', windingUp: true, offBladeDir: [0, -1, 0] }],
  ['checkElbows', { check: true, rKnee: [0.3, 0.7, -0.1], lElbow: [0.3, 1.4, 0.2], rElbow: [0.2, 1.3, -0.2], rHand: [0.1, 1.5, -0.1] }],
  ['reachShield', {
    reachOut: { tilt: 0.3, toward: [0.6, 0, 0.8] }, shieldArm: 'l', weaponArms: ['r'], rHand: [0.4, 1.4, -0.1], offArm: 'r', offWindingUp: true,
    runArms: 0.6, lFoot: [0.2, 0.05, 0.12], lKnee: [0.25, 0.5, 0.1], headOffset: [0, 0.02, -0.02],
  }],
  ['run', { stance: { stagger: 0, even: 1 }, runArms: 1, kneeOut: 0, bank: -0.2, lean: 0.1, rFoot: [-0.3, 0.2, -0.1] }],
  // A polearm held across a trunk bladed past ~1 rad: the trunk's front points out over the rear side (axes.forward[0] under 0.5), so
  // polearmForward's floor (`Math.max(0.5, axes.forward[0])`) sets how far the hands go forward.
  ['polearmBladed', { stance: { blade: 1.3 }, weaponArms: ['l', 'r'], lHand: [0.45, 1.1, 0.1], rHand: [0, 1, 0.2], polearmRear: 'r', bladeDir: [1, 0, 0] }],
];
const ALIAS_KEYS = ['lHand', 'rHand', 'lElbow', 'rElbow', 'lFoot', 'rFoot', 'lKnee', 'rKnee'];
const aliasOf = (out, intent) => {
  const alias = [];
  out.forEach((point, index) => {
    for (const key of ALIAS_KEYS) if (intent[key] !== undefined && point === intent[key]) alias.push([index, key]);
  });
  return alias;
};

// ---- a body and its poses -------------------------------------------------------------------------------------------------------------------
const bodyRow = (name, raw, rawOut, dropped = []) => {
  const own = ownOf(raw);
  const row = { name, raw: rawOut, dropped };
  let body;
  try {
    body = B.buildBody(raw);
  } catch (error) {
    return { ...row, threw: error.constructor.name };
  }
  row.body = enc(body, own);
  row.restArmAngle = f64(POSE.restArmAngle(body));
  row.armClearance = enc(POSE.armClearance(body));
  row.lockedHead = enc(POSE.lockedHead(body, [0.01, 1.4, -0.02], [0.1, 0.99, 0], [0.99, -0.1, 0], 0.14));
  const rest = POSE.restPose(body);
  row.rest = enc(rest);
  row.poses = INTENTS.map(([intentName, intent]) => {
    const out = POSE.desiredPose(body, intent);
    const pose = { intent: intentName, out: enc(out), alias: aliasOf(out, intent) };
    if (intent.bank) pose.unleaned = enc(out.map(POSE.unleaned(body, intent.bank, out)));
    return pose;
  });
  return row;
};

const out = {};
out.intents = INTENTS.map(([name, intent]) => ({ name, intent: enc(intent) }));

// Every PRESETS body, from the table object itself, before the roster renames any (see the head).
out.presets = Object.keys(B.PRESETS).map((key) => bodyRow(`p:${key}`, B.PRESETS[key], key));
// Every WARRIORS entry's inputs (keys the C# BodyInputs lacks are listed, `dropped`: census needs).
const HELD = new Set(['name', 'sex', 'heightCm', 'frame', 'age', 'exercise', 'calories', 'style', 'skill', 'look', 'outfit', 'accessories', 'undealt', 'hero', 'sidearm',
  'standardColour', 'leads', 'charging', 'build', 'noPrize', 'mounted', 'training', 'bodyFat', 'aptitude', 'rankUnit', 'polity', 'simple', 'rosterKey', 'footStyle', 'arms',
  // A6b: the keys the world-0 corpus carries, declared by gen-body.mjs (scratchpad needs/c7-1-world0-body-keys.md).
  'makes', 'aerobic', 'pistol', 'pod', 'facialHair', 'relentless', 'helmetOffOnDeath', 'temperament']);
const { WARRIORS } = await load('src/roster.js');
if (new Set(WARRIORS.map((w) => w.key)).size !== WARRIORS.length) throw new Error('WARRIORS keys are not unique');
out.warriors = WARRIORS.map((w) => bodyRow(`w:${w.key}`, w.inputs, enc(w.inputs), Object.keys(w.inputs).filter((key) => !HELD.has(key))));

// Edges: buildBody of inputs a caller can pass.
const EDGES = [
  ['undefined', undefined], ['empty', {}], ['woman', { sex: 'female', heightCm: 160 }], ['old', { age: 75, exercise: 0.9 }], ['starved', { calories: 1200 }],
  ['fed', { calories: 9000 }], ['smallIdle', { frame: 'small', exercise: 0 }], ['drilled', { exercise: 1 }], ['tall', { heightCm: 210, frame: 'large' }],
  ['packed', { outfit: { kind: 'knight', design: 0, packKg: 20 } }], ['aptitude', { aptitude: 0.5, skill: 0.9 }], ['unknownFrame', { frame: 'huge' }],
  ['oldFile', { training: 0.7, bodyFat: 0.25, frame: 'large' }], ['hero', { hero: true, outfit: { kind: 'samurai', design: 0 } }],
  ['samuraiWoman', { sex: 'female', outfit: { kind: 'samurai', design: 0 } }],
  ['ownBuild', { heightCm: 150, build: { massKg: 60, bodyFat: 0.1, strength: 1.3, bulk: 2, bones: 1.2, lengths: { upperArm: 0.2, forearmToFist: 0.22, neckToHead: 0.1 }, muscle: { upperArm: 1.5, forearm: 1.2, thigh: 0.9 }, rigid: true, aerobic: 0.8, brain: 1.5, fast: 1.1 } }],
  ['buildNoFat', { build: { massKg: 40, strength: 1, lengths: { upperArm: 0.18, forearmToFist: 0.2 }, muscle: { upperArm: 1, forearm: 1 } } }],
  // A head bolted to the breast (the tournament harness's stechhelm: gear.headLocked) on a woman's lengths, posed under the leaning
  // intents too (pose.js:315, :328), beside PRESETS.maximilian's.
  ['jousting', { sex: 'female', heightCm: 165, outfit: { kind: 'tournament', design: 2 } }],
];
out.edges = EDGES.map(([name, raw]) => bodyRow(`e:${name}`, raw, enc(raw)));

// normaliseInputs on edges (a file's or a caller's inputs).
const NORMALISE = [
  ['undefined', undefined], ['empty', {}], ['oldFile', { training: 0.7, bodyFat: 0.2 }], ['exerciseUndefined', { exercise: undefined, training: 0.3 }],
  ['exerciseNull', { exercise: null }], ['hero', { hero: true }], ['heroOwnSkill', { hero: true, skill: 0.2 }], ['skillNull', { skill: null }],
  ['samurai', { outfit: { kind: 'samurai', design: 0 } }], ['samuraiWoman', { outfit: { kind: 'samurai', design: 0 }, sex: 'female' }],
  ['fatLarge', { calories: undefined, bodyFat: 0.3, frame: 'large' }], ['unknownFrame', { frame: 'huge' }], ['partialLook', { look: { hairStyle: 'buzz' } }],
  ['caloriesNull', { calories: null }], ['unknownKit', { outfit: { kind: 'nope', design: 0 } }], ['lookNull', { look: null, name: 'x' }],
];
out.normalise = NORMALISE.map(([name, raw]) => ({ name, raw: enc(raw), ...run(() => B.normaliseInputs(raw === undefined ? undefined : structuredClone(raw)), null) }));

// boneStrength on edges: (normalised inputs, tScore, frame key, build preset key or null).
const BONE = [];
for (const [name, raw] of [['man', {}], ['woman', { sex: 'female', heightCm: 165 }], ['old', { age: 90 }], ['ageNull', { age: null }], ['tall', { heightCm: 200 }]]) {
  for (const tScore of [0, -1.5, -7, 2]) for (const frame of ['small', 'medium', 'large']) BONE.push({ name, raw, tScore, frame, build: null });
}
for (const build of Object.keys(B.PRESETS).filter((key) => B.PRESETS[key].build)) BONE.push({ name: 'build', raw: {}, tScore: 0, frame: 'large', build });
out.boneStrength = BONE.map(({ name, raw, tScore, frame, build }) => {
  const inputs = { ...raw, heightCm: raw.heightCm ?? 180 };
  return { name, inputs: enc(inputs), tScore: f64(tScore), frame, build, ...run(() => B.boneStrength(inputs, tScore, B.FRAMES[frame], build ? B.PRESETS[build].build : null)) };
});

// The helpers on their own.
const V = [[0, 0, 0], [0.3, 1.2, -0.1], [0.5, 0.5, 0.5], [1, 0, 0], [0, -1, 0], [NaN, 0, 0], [0.05, 1.45, 0.2]];
out.twoBoneIK = [];
for (const root of V.slice(0, 3)) for (const target of V) for (const pole of [[0, -1, 0], [1, 0, 0], [0.3, -1, 0.5], [0, 0, 0]]) {
  for (const [upper, lower] of [[0.3, 0.28], [0.45, 0.45]]) out.twoBoneIK.push({ root: enc(root), target: enc(target), upper: f64(upper), lower: f64(lower), pole: enc(pole), ...run(() => POSE.twoBoneIK(root, target, upper, lower, pole)) });
}
out.tiltToward = [];
for (const v of V) for (const toward of [[1, 0, 0], [0.6, 0, 0.8], [0, 0, -1]]) for (const angle of [0, 0.3, -0.7, NaN, Math.PI]) {
  out.tiltToward.push({ v: enc(v), toward: enc(toward), angle: f64(angle), same: POSE.tiltToward(v, toward, angle) === v, ...run(() => POSE.tiltToward(v, toward, angle)) });
}
out.clampReach = [];
for (const shoulder of V.slice(0, 3)) for (const target of V) for (const reach of [0.1, 0.6, 2, NaN]) {
  out.clampReach.push({ shoulder: enc(shoulder), target: enc(target), reach: f64(reach), same: POSE.clampReach(shoulder, target, reach) === target, ...run(() => POSE.clampReach(shoulder, target, reach)) });
}
// elbowClearOfTrunk on bodies of several builds (PRESETS: a heavyweight, a lightweight, a fat man, a woman, an old man, a robot dog's
// fixed build) and each one's rest pose's shoulders' axes, the elbow in and out of his trunk (his rest elbow; fixed points; his own
// pelvis-to-shoulder middle and beside it); no axes.
const { trunkAxes } = await load('src/joints.js');
const ELBOW_BODIES = ['heavy', 'light', 'sumo', 'saber', 'veteran', 'dogGo2'];
out.elbowClear = [];
for (const key of ELBOW_BODIES) {
  const body = B.buildBody(B.PRESETS[key]);
  const rest = POSE.restPose(body);
  const axes = trunkAxes(rest[P.pelvis], rest[P.neck], rest[P.lShoulder], rest[P.rShoulder]);
  const mid = rest[P.pelvis].map((x, i) => (x + rest[P.lShoulder][i]) / 2);
  const ELBOWS = [rest[P.lElbow], [0.02, 1.1, 0.05], [0.1, 1.15, 0.15], [-0.05, 1.05, -0.02], [0.0, 1.0, 0.3], mid, [mid[0] + 0.05, mid[1], mid[2] + 0.1]];
  const HANDS = [rest[P.lHand], [0.1, 0.9, 0.1], rest[P.lShoulder]];
  for (const elbow of ELBOWS) for (const hand of HANDS) for (const withAxes of [true, false]) {
    const r = POSE.elbowClearOfTrunk(body, withAxes ? axes : null, rest[P.pelvis], rest[P.lShoulder], elbow, hand);
    out.elbowClear.push({ body: key, elbow: enc(elbow), hand: enc(hand), axes: withAxes, same: r === elbow, r: enc(r) });
  }
}
// unleaned with no lean: the point itself.
const heavy = B.buildBody(B.PRESETS.heavy);
const heavyRest = POSE.restPose(heavy);
out.unleanedNone = [0, undefined, null, NaN].map((bank) => ({ bank: enc(bank), same: POSE.unleaned(heavy, bank, heavyRest)(heavyRest[P.head]) === heavyRest[P.head] }));

// Every key a raw input in the source's tables carries (PRESETS, WARRIORS' inputs, levelmode/presets.js LEVEL_PRESETS), with the tables
// that carry it: BodyInputs has a field for each, or the C# lists it as a known gap (BodyGoldenTests). (Last: the level presets load
// body.js only; PRESETS' keys are the same before and after the roster renames them.)
const { LEVEL_PRESETS } = await load('src/levelmode/presets.js');
const keysIn = new Map();
const noteKeys = (table, raw) => {
  for (const key of Object.keys(raw)) {
    if (!keysIn.has(key)) keysIn.set(key, new Set());
    keysIn.get(key).add(table);
  }
};
for (const raw of Object.values(B.PRESETS)) noteKeys('PRESETS', raw);
for (const w of WARRIORS) noteKeys('WARRIORS', w.inputs);
for (const raw of Object.values(LEVEL_PRESETS)) noteKeys('LEVEL_PRESETS', raw);
out.inputKeys = Object.fromEntries([...keysIn.keys()].sort().map((key) => [key, [...keysIn.get(key)]]));

// ---- write, or check (genfile.mjs: the file's own line endings kept; --check compares line endings aside) ---------------------------------
const file = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Golden', 'body.json');
const text = `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/body.mjs', tables: out }, null, 2)}\n`;
const fresh = writeGeneratedFile(file, text, { generator: 'golden/body.mjs', label: 'body.json' });
if (CHECK) {
  if (!fresh) {
    console.log('body.json: OUT OF DATE (rerun without --check)');
    process.exit(1);
  }
  console.log('body.json: up to date');
} else {
  console.log(`body.json: ${out.presets.length} presets, ${out.warriors.length} warriors, ${out.edges.length} edges, ${(text.length / 1e6).toFixed(1)} MB`);
}
