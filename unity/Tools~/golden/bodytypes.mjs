// Golden data for the body cycle's types and leaves (slice C6a): node unity/Tools~/golden/bodytypes.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/bodytypes.json
// src/pose.js vec and yawCos/yawSin/yawRotate on a seeded spread with the edges (0, -0, NaN, +-Infinity, huge, subnormal); every export of
// src/joints.js on seeded limbs with the degenerate cases; and every table of weapons.js, loadout.js, outfits.js, body.js and pose.js walked
// leaf by leaf in Object.keys order, with the identity map (an object or array met again is written as the path it was first met at) and the
// keys that hold undefined; then every weapon's make spread over it as physics.js madeSpec does (`{ ...spec, ...own }`), walked on with
// the same identity map (so a spread is a new object holding the table's own nested objects).
// Every number is `f64` (text and bits). The expectations are the JS's own results.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`bodytypes golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const pose = await load('src/pose.js');
const joints = await load('src/joints.js');
const weapons = await load('src/weapons.js');
const loadout = await load('src/loadout.js');
const outfits = await load('src/outfits.js');
const body = await load('src/body.js');
const { readFileSync } = await import('node:fs');
const { join } = await import('node:path');
const { root } = await import('./run.mjs');

// ---- a seeded generator (mulberry32), local to this script ------------------------------------------------------------------------------------
let state = 6061205;
const next = () => {
  state = (state + 0x6d2b79f5) >>> 0;
  let t = state;
  t = Math.imul(t ^ (t >>> 15), t | 1);
  t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};
const between = (low, high) => low + (high - low) * next();
const pick = (list) => list[Math.floor(next() * list.length)];
const v3 = (x) => x.map(f64);
const opt = (x) => (x === null ? null : v3(x));

// ---- tables: the walk ---------------------------------------------------------------------------------------------------------------------------
// ['u', path] undefined, ['z', path] null, ['n', path, f64], ['s', path, text], ['b', path, bool], ['o', path, keys], ['a', path, length],
// ['=', path, firstPath] (the object or array first met at firstPath).
const seen = new Map();
const walked = [];
function walk(value, path) {
  if (value === undefined) walked.push(['u', path]);
  else if (value === null) walked.push(['z', path]);
  else if (typeof value === 'number') walked.push(['n', path, f64(value)]);
  else if (typeof value === 'string') walked.push(['s', path, value]);
  else if (typeof value === 'boolean') walked.push(['b', path, value]);
  else if (seen.has(value)) walked.push(['=', path, seen.get(value)]);
  else {
    seen.set(value, path);
    if (Array.isArray(value)) {
      walked.push(['a', path, value.length]);
      value.forEach((item, index) => walk(item, `${path}[${index}]`));
    } else {
      const keys = Object.keys(value);
      walked.push(['o', path, keys]);
      for (const key of keys) walk(value[key], `${path}.${key}`);
    }
  }
}
// The tables of each module, in the order it declares them (as its generator builds them), the chain's order across modules.
const MODULES = [
  ['weapons', 'src/weapons.js', weapons, []],
  ['loadout', 'src/loadout.js', loadout, []],
  ['outfits', 'src/outfits.js', outfits, []],
  ['body', 'src/body.js', body, ['P']],
  ['pose', 'src/pose.js', pose, ['vec']],
];
const tableOrder = [];
for (const [name, path, module, skip] of MODULES) {
  const text = readFileSync(join(root, path), 'utf8').replace(/\r\n/g, '\n');
  const at = (table) => text.search(new RegExp(`^export const ${table}\\b`, 'm'));
  const tables = Object.keys(module).filter((key) => typeof module[key] !== 'function' && !skip.includes(key)).sort((a, b) => at(a) - at(b));
  tableOrder.push({ module: name, tables });
  for (const table of tables) walk(module[table], `${name}.${table}`);
}
const tableCount = walked.length;
// physics.js madeSpec (:404-412): `{ ...spec, ...own }` for every weapon and make.
const spreads = [];
for (const [kind, spec] of Object.entries(weapons.WEAPONS)) {
  for (const make of Object.keys(spec.makes ?? {})) {
    spreads.push([kind, make]);
    walk({ ...spec, ...spec.makes[make] }, `made.${kind}.${make}`);
  }
}

// ---- vec ----------------------------------------------------------------------------------------------------------------------------------------
const EDGES = [0, -0, NaN, Infinity, -Infinity, 1e308, -1e308, 5e-324, -5e-324, 1, -1, 0.1, 2 ** 53, 1e-200];
const component = () => (next() < 0.25 ? pick(EDGES) : next() < 0.5 ? between(-2, 2) : between(-1e6, 1e6));
const vector = () => [component(), component(), component()];
const vecCases = [];
for (let i = 0; i < 600; i += 1) {
  const a = i < 3 ? [0, 0, 0] : vector();
  const b = i === 1 ? [-0, -0, -0] : vector();
  const s = component();
  vecCases.push({
    a: v3(a), b: v3(b), s: f64(s),
    add: v3(pose.vec.add(a, b)), sub: v3(pose.vec.sub(a, b)), scale: v3(pose.vec.scale(a, s)), dot: f64(pose.vec.dot(a, b)),
    cross: v3(pose.vec.cross(a, b)), length: f64(pose.vec.length(a)), normalize: v3(pose.vec.normalize(a)), lerp: v3(pose.vec.lerp(a, b, s)),
  });
}

// ---- yaw ----------------------------------------------------------------------------------------------------------------------------------------
const ANGLES = [0, -0, NaN, Infinity, -Infinity, Math.PI, -Math.PI, Math.PI / 2, 1e-300, 1e300, 2 * Math.PI, 0.5];
const yawCases = [];
for (let i = 0; i < 400; i += 1) {
  const angle = i < ANGLES.length ? ANGLES[i] : next() < 0.1 ? pick(ANGLES) : between(-20, 20);
  const point = vector();
  // In the source's order (rotate, cos, sin): its cache is keyed on the last angle; the results do not depend on it.
  const rotate = pose.yawRotate(point, angle);
  yawCases.push({ angle: f64(angle), point: v3(point), rotate: v3(rotate), cos: f64(pose.yawCos(angle)), sin: f64(pose.yawSin(angle)) });
}

// ---- joints -------------------------------------------------------------------------------------------------------------------------------------
const axesOut = (axes) => (axes ? { up: v3(axes.up), left: v3(axes.left), forward: v3(axes.forward) } : null);
const turnOut = (turn) => (turn ? { twist: f64(turn.twist), elevation: f64(turn.elevation), bend: f64(turn.bend) } : null);
const near = (p, spread) => [p[0] + between(-spread, spread), p[1] + between(-spread, spread), p[2] + between(-spread, spread)];
/** A trunk: pelvis, neck, left and right shoulders (or hips), a standing man's turned and leant at random; some degenerate. */
function trunk(i) {
  const yaw = between(-Math.PI, Math.PI);
  const lean = between(-0.6, 0.6);
  const pelvis = [between(-3, 3), between(0.8, 1.1), between(-3, 3)];
  const neck = [pelvis[0] + Math.sin(lean) * 0.5, pelvis[1] + Math.cos(lean) * 0.5, pelvis[2]];
  const half = [Math.sin(yaw) * 0.2, 0, Math.cos(yaw) * 0.2];
  const left = [neck[0] + half[0], neck[1] - 0.05, neck[2] + half[2]];
  const right = [neck[0] - half[0], neck[1] - 0.05, neck[2] - half[2]];
  if (i % 50 === 0) return { pelvis, neck: pelvis.slice(), left, right }; // no spine: up is (0, 0, 0)/1
  if (i % 50 === 1) return { pelvis, neck, left: neck.slice(), right: neck.slice() }; // no shoulders: null
  if (i % 50 === 2) return { pelvis, neck, left: [NaN, 0, 0], right }; // NaN: size < 1e-6 is false, NaN axes
  return { pelvis, neck, left: near(left, 0.02), right: near(right, 0.02) };
}
/** A limb from `root`: a middle and an end anywhere in reach (degenerate now and then). */
function limb(rootPoint, i) {
  const middle = near(rootPoint, 0.35);
  const end = i % 40 === 0 ? middle.slice() : i % 40 === 1 ? near(middle, 1e-8) : near(middle, 0.35);
  return { root: rootPoint, middle: i % 40 === 2 ? rootPoint.slice() : middle, end };
}
const trunkCases = [];
const limbCases = [];
const KINDS = ['arm', 'leg'];
const SIDES = ['l', 'r'];
for (let i = 0; i < 400; i += 1) {
  const t = trunk(i);
  const axes = joints.trunkAxes(t.pelvis, t.neck, t.left, t.right);
  trunkCases.push({ pelvis: v3(t.pelvis), neck: v3(t.neck), left: v3(t.left), right: v3(t.right), axes: axesOut(axes) });
  for (const kind of KINDS) {
    for (const side of SIDES) {
      const l = limb(side === 'l' ? t.left : t.right, i + limbCases.length);
      const turn = joints.limbTwist(axes, kind, side, l.root, l.middle, l.end);
      const margin = pick([0, 0, 0.1, 0.3, -0.2]);
      limbCases.push({
        trunk: i, kind, side, root: v3(l.root), middle: v3(l.middle), end: v3(l.end), margin: f64(margin),
        turn: turnOut(turn), excess: f64(joints.twistExcess(kind, turn, margin)),
      });
    }
  }
}
// limbTwist with no axes.
limbCases.push({ trunk: -1, kind: 'arm', side: 'l', root: v3([0, 1.4, 0.2]), middle: v3([0.1, 1.1, 0.25]), end: v3([0.3, 1.1, 0.25]), margin: f64(0), turn: turnOut(joints.limbTwist(null, 'arm', 'l', [0, 1.4, 0.2], [0.1, 1.1, 0.25], [0.3, 1.1, 0.25])), excess: f64(joints.twistExcess('arm', null, 0)) });

const turnAboutCases = [];
for (let i = 0; i < 300; i += 1) {
  const v = i < 5 ? pick([[0, 0, 0], [1, 0, 0], [NaN, 1, 0]]) : vector();
  const axis = pose.vec.normalize([between(-1, 1), between(-1, 1), between(-1, 1)]);
  const angle = i < ANGLES.length ? ANGLES[i] : between(-7, 7);
  turnAboutCases.push({ v: v3(v), axis: v3(axis), angle: f64(angle), out: v3(joints.turnAbout(v, axis, angle)) });
}
const rangeCases = [];
const ELEVATIONS = [-Math.PI / 2, -1, -0.5, 0, -0, 0.5, 1, Math.PI / 2, NaN, Infinity, -Infinity];
for (let i = 0; i < 200; i += 1) {
  const kind = KINDS[i % 2];
  const elevation = i < ELEVATIONS.length * 2 ? ELEVATIONS[i >> 1] : between(-2, 2);
  const range = joints.twistRange(kind, elevation);
  const twist = i % 7 === 0 ? pick([NaN, 0, -0, Infinity]) : between(-3, 3);
  const margin = pick([0, 0.1, -0.1, 0.5]);
  rangeCases.push({ kind, elevation: f64(elevation), inward: f64(range.inward), outward: f64(range.outward), twist: f64(twist), margin: f64(margin), excess: f64(joints.twistExcess(kind, { twist, elevation, bend: 1 }, margin)) });
}
const wristCases = [];
for (let i = 0; i < 300; i += 1) {
  const elbow = vector();
  const hand = i % 30 === 0 ? elbow.slice() : near(elbow, 0.3);
  const blade = i % 30 === 1 ? [0, 0, 0] : i % 30 === 2 ? [NaN, 0, 1] : [between(-1, 1), between(-1, 1), between(-1, 1)];
  wristCases.push({ elbow: v3(elbow), hand: v3(hand), blade: v3(blade), out: f64(joints.wristAngle(elbow, hand, blade)) });
}
// shoulderRangeOf: no body, no inputs, no build, a build without shoulders, a build's own (some keys, null, undefined), every preset.
// A build is given as its JSON with the keys that hold undefined listed apart (name, index in its key order).
const rangeOut = (range) => ({ keys: Object.keys(range), values: Object.keys(range).map((key) => (range[key] === undefined ? 'undefined' : range[key] === null ? 'null' : f64(range[key]))), world: range === joints.shoulderRangeOf(null) });
const shoulderCases = [];
const BUILD_SHOULDERS = [undefined, null, {}, { hanging: 0.5 }, { level: 0.2, overhead: 0.1 }, { overhead: 0.05, hanging: 1.2, level: 0.7 }, { hanging: undefined }, { level: null, hanging: -0 }, { hanging: NaN, overhead: Infinity }];
for (const shoulder of BUILD_SHOULDERS) {
  const build = shoulder === undefined ? {} : { shoulder };
  const undefinedKeys = shoulder ? Object.keys(shoulder).flatMap((key, index) => (shoulder[key] === undefined ? [[key, index]] : [])) : [];
  const encode = (o) => (o === null ? null : Object.fromEntries(Object.entries(o).filter(([, v]) => v !== undefined).map(([k, v]) => [k, typeof v === 'number' ? f64(v) : v])));
  shoulderCases.push({ case: 'build', shoulder: shoulder === undefined ? 'absent' : encode(shoulder), undefinedKeys, out: rangeOut(joints.shoulderRangeOf({ inputs: { build } })) });
}
shoulderCases.push({ case: 'nothing', out: rangeOut(joints.shoulderRangeOf(undefined)) });
shoulderCases.push({ case: 'no inputs', out: rangeOut(joints.shoulderRangeOf({})) });
for (const preset of Object.keys(body.PRESETS)) shoulderCases.push({ case: 'preset', preset, out: rangeOut(joints.shoulderRangeOf({ inputs: body.PRESETS[preset] })) });
const behindCases = [];
const worldRange = joints.shoulderRangeOf(null);
const ranges = [worldRange, { hanging: 0.5, level: 0.2, overhead: 0.1 }, { hanging: NaN, level: 0, overhead: -0 }];
for (let i = 0; i < 200; i += 1) {
  const range = ranges[i % ranges.length];
  const elevation = i < ELEVATIONS.length ? ELEVATIONS[i] : between(-2.5, 2.5);
  behindCases.push({ range: i % ranges.length, elevation: f64(elevation), out: f64(joints.shoulderBehindLimit(range, elevation)) });
}
const shoulderExcessCases = [];
for (let i = 0; i < 400; i += 1) {
  const t = trunk(i + 3);
  const axes = i % 60 === 0 ? null : joints.trunkAxes(t.pelvis, t.neck, t.left, t.right);
  const range = i % 60 === 1 ? null : ranges[i % 2];
  const elbow = i % 60 === 2 ? t.left.slice() : near(t.left, 0.35);
  shoulderExcessCases.push({ pelvis: v3(t.pelvis), neck: v3(t.neck), left: v3(t.left), right: v3(t.right), range: range === null ? -1 : i % 2, elbow: v3(elbow), out: f64(joints.shoulderExcess(axes, range, t.left, elbow)) });
}
const swivelCases = [];
for (let i = 0; i < 400; i += 1) {
  const t = trunk(i + 3);
  const axes = i % 80 === 0 ? null : joints.trunkAxes(t.pelvis, t.neck, t.left, t.right);
  const kind = KINDS[i % 2];
  const side = SIDES[(i >> 1) % 2];
  const l = limb(side === 'l' ? t.left : t.right, i + 3);
  const options = {};
  if (next() < 0.4) options.bladeDir = [between(-1, 1), between(-1, 1), between(-1, 1)];
  if (next() < 0.4) options.margin = pick([0, 0.05, 0.2]);
  if (next() < 0.3) options.samples = pick([8, 12, 24, 36, 7]);
  if (next() < 0.4) options.shoulder = ranges[i % 2];
  if (next() < 0.2) options.twist = false;
  const out = joints.swivelIntoRange(axes, kind, side, l.root, l.middle, l.end, options);
  swivelCases.push({
    pelvis: v3(t.pelvis), neck: v3(t.neck), left: v3(t.left), right: v3(t.right), noAxes: axes === null, kind, side,
    root: v3(l.root), middle: v3(l.middle), end: v3(l.end),
    bladeDir: options.bladeDir ? v3(options.bladeDir) : null, margin: f64(options.margin ?? 0), samples: f64(options.samples ?? 24),
    shoulder: options.shoulder ? ranges.indexOf(options.shoulder) : -1, twist: options.twist ?? true,
    out: v3(out), same: out === l.middle,
  });
}

writeGolden('bodytypes', {
  tableOrder,
  tables: walked.slice(0, tableCount),
  spreads,
  made: walked.slice(tableCount),
  vec: vecCases,
  yaw: yawCases,
  trunkAxes: trunkCases,
  limbTwist: limbCases,
  turnAbout: turnAboutCases,
  twistRange: rangeCases,
  wristAngle: wristCases,
  shoulderRangeOf: shoulderCases,
  ranges: ranges.slice(1).map((r) => ({ hanging: f64(r.hanging), level: f64(r.level), overhead: f64(r.overhead) })),
  shoulderBehindLimit: behindCases,
  shoulderExcess: shoulderExcessCases,
  swivelIntoRange: swivelCases,
});
