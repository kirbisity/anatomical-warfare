// The golden of slice G5c (the face's life, unity/Assets/Hacs/Viewer/FaceLife): the battle expression's own hash and state, the stock rig's offsets,
// the head's expressions worked out on heads the JS builds (headlattice.js buildLatticeHead), the face rig's easing, and what the recorder wrote
// for the pilots' men. Node 22, no change to src/.
//
//   node unity/Tools~/golden/faceexpr.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/faceexpr.json
//   node unity/Tools~/golden/faceexpr.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)
//
// What is run (the source's own functions): src/faceexpr.js expressionHash, createExpression, stockOffsets (and the constants the C# restates: STOCK_RIG,
// EXPRESSION_CHANNELS); src/facecustom/solver.js faceLandmarks (through headMarks), headMarks, jawShares, lipShares, compileExpressions, blendExpressions,
// headExpressions (its set, parted and mouth), the tables FACE_BONES, FACE_LANDMARK_PLACES, FACE_EXPRESSIONS, FACE_COUPLING (couplingMatrix), FACE_EXPRESSION_BLEND,
// FACE_MOUTH, FACE_FLOW; on three heads from src/headlattice.js buildLatticeHead as face.js buildHead builds a photo head's (headgrid-data, a reference face's
// own head on its set's mix of the bases, his proportions' jitter, and in one the body's face morph). stepExpression is run by the recorder
// (unity/Tools~/exprrecord.mjs, replay.mjs --expr) on the pilots' men: each frame's bytes, and the exact doubles every tenth frame.
// Where the page's own code is a closure, it is written out here as the page has it (and says so): the rig's easing (face.js update :723-:727, :774-:776).
// Buffers are base64 of little-endian typed arrays; a double the C# must hit exactly is "<text> <bits>" (golden/run.mjs f64).

import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { f64, load, root } from './run.mjs';
import { EXPR_BYTES, FACE, exprRecordSource } from '../exprrecord.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'faceexpr.json');
const REPLAY = join(root, 'unity', 'Tools~', 'replay.mjs');

// (The face and head modules want a THREE and a document where they are imported; threelite is the page's three, written out.)
const lite = await import('../threelite.mjs');
globalThis.THREE = lite.makeThree();
globalThis.document = lite.makeDocument();
lite.restoreNodeMath();

const E = await exprRecordSource(load);
const solver = await load('src/facecustom/solver.js');
const { buildLatticeHead } = await load('src/headlattice.js');
const { HEAD_GRID_DATA } = await load('src/headgrid-data.js');
const { shapeForCast } = await load('src/facebases.js');
const { faceHeadResidual } = await load('src/faceheads.js');
const { PHOTO_ATLAS } = await load('src/photoface.js');

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f32 = (values) => b64(Float32Array.from(values));
const f64s = (values) => b64(Float64Array.from(values));
const u32 = (values) => b64(Uint32Array.from(values));

// ---- Tables the C# restates ----------------------------------------------------------------------------------------------------

const changeOf = (change) => ({
  bone: change.bone, kind: change.kind, by: (change.by ?? [0, 0, 0]).map(f64), axis: change.axis ?? '', angle: f64(change.angle ?? 0), about: change.about ?? '', side: change.side ?? '',
});

const tables = {
  channels: E.EXPRESSION_CHANNELS,
  bones: Object.entries(solver.FACE_BONES).map(([name, bone]) => ({ name, at: bone.at, reach: bone.reach.map(f64), paired: Boolean(bone.paired) })),
  places: Object.entries(solver.FACE_LANDMARK_PLACES).map(([name, [du, row]]) => ({ name, du: f64(du), row: f64(row) })),
  shapes: Object.entries(solver.FACE_EXPRESSIONS).map(([name, changes]) => ({ name, changes: changes.map(changeOf) })),
  coupling: solver.FACE_COUPLING.map(({ from, to, weight, mutual }) => ({ from, to, weight: f64(weight), mutual })),
  couplingMost: f64(solver.FACE_COUPLING_MOST),
  blend: { least: f64(solver.FACE_EXPRESSION_BLEND.least), still: f64(solver.FACE_EXPRESSION_BLEND.still), gain: f64(solver.FACE_EXPRESSION_BLEND.gain), fearMouth: f64(solver.FACE_EXPRESSION_BLEND.fearMouth) },
  mouth: { span: f64(solver.FACE_MOUTH.span), lens: f64(solver.FACE_MOUTH.lens) },
  flow: { front0: f64(solver.FACE_FLOW.front[0]), front1: f64(solver.FACE_FLOW.front[1]), cut: f64(solver.FACE_FLOW.cut) },
  atlas: { eyeU: f64(PHOTO_ATLAS.eyeU), eyeRow: f64(PHOTO_ATLAS.eyeRow), mouthRow: f64(PHOTO_ATLAS.mouthRow) },
  stockRig: Object.entries(E.STOCK_RIG).map(([channel, rig]) => ({ channel, keys: Object.keys(rig), values: Object.values(rig).map(f64) })),
  rig: { winceSeconds: f64(FACE.winceSeconds), bruiseShare: f64(FACE.bruiseShare), lidWidest: f64(FACE.lidWidest), riggedMouth: f64(0.6), riggedBrow: f64(0.8) },
};
{
  const { ids, matrix } = solver.couplingMatrix();
  tables.couplingIds = ids;
  tables.couplingMatrix = f64s(matrix.flat());
}

// ---- The expression's own hash and state -----------------------------------------------------------------------------------------

const hashPairs = [];
for (const seed of [0, 1, 2, 3, 7, 59, 60, 599, -1, -5, 123456789, 2147483647, -2147483648, 0x9e3779b9]) for (const counter of [0, 1, 2, 21, 22, 100, 4096]) hashPairs.push([seed, counter]);
const hashes = hashPairs.map(([seed, counter]) => ({ seed, counter, value: f64(E.expressionHash(seed, counter)) }));

const creates = [0, 1, 2, 3, 4, 5, 7, 11, 59, 60, 99, 250, 599, 1000].map((seed) => {
  const state = E.createExpression(seed);
  const channels = ['frown', 'press', 'smirk', 'jawLeft', 'jawRight'];
  return {
    seed, draws: state.draws, microIn: f64(state.microIn), fearParts: state.fearParts,
    periods: channels.flatMap((channel) => state.waves[channel].map((wave) => f64(wave.period))),
    phases: channels.flatMap((channel) => state.waves[channel].map((wave) => f64(wave.phase))),
  };
});

// stockOffsets: the weights of a fight's faces (each channel a number, fearParts a flag), and none
const stockCases = [];
{
  const names = E.EXPRESSION_CHANNELS;
  const make = (values, fearParts) => Object.assign(Object.fromEntries(names.map((name, index) => [name, values[index]])), { fearParts });
  const sets = [
    [0, 0, 0, 0, 1, 0, 0, 0, 0, 0],
    [0.6, 0, 0, 0, 0.2, 0, 0, 0, 0, 0],
    [0, 0.55, 0, 0, 0.1, 0, 0, 0, 0, 0],
    [0, 0, 0.8, 0, 0, 0, 0, 0, 0, 0],
    [0, 0, 0, 0.55, 0.3, 0, 0, 0, 0, 0],
    [0.1, 0.4, 0.2, 0.3, 0.5, 0.07, 0.06, 0.05, 0.035, 0.04],
    [0, 0, 0, 0, 0.9, 0.3, 0.4, 0.45, 0.2, 0.25],
    [1, 1, 1, 1, 1, 1, 1, 1, 1, 1],
  ];
  for (const values of sets) for (const fearParts of [true, false]) {
    const out = E.stockOffsets(make(values, fearParts));
    stockCases.push({ weights: values.map(f64), fearParts, out: [out.lid, out.mouth, out.brow, out.flush, out.width, out.shift, out.tilt].map(f64) });
  }
  const none = E.stockOffsets(null);
  stockCases.push({ weights: values0(), fearParts: false, none: true, out: [none.lid, none.mouth, none.brow, none.flush, none.width, none.shift, none.tilt].map(f64) });
}
function values0() { return new Array(10).fill(0).map(f64); }

// ---- Heads -------------------------------------------------------------------------------------------------------------------------

const SKULL = [0.94, 1.06, 0.86];
const HEADS = [
  { key: 'british-m1', cast: { set: 'british', faceId: 'british-m1', sex: 'male' }, radius: 0.097, jitter: { width: 0.02, eyeRow: 0.004, mouthRow: -0.006 }, morph: null, wholeRaw: true, wholeCompiled: true, wholeSets: [1, 8], wholeBlends: true },
  { key: 'japanese-w2', cast: { set: 'japanese', faceId: 'japanese-w2', sex: 'female' }, radius: 0.089, jitter: { width: -0.03, eyeRow: -0.003, mouthRow: 0.008 }, morph: null, wholeRaw: false, wholeCompiled: true, wholeSets: [5, 8], wholeBlends: false },
  { key: 'westAfrican-m3-morph', cast: { set: 'westAfrican', faceId: 'westAfrican-m3', sex: 'male' }, radius: 0.102, jitter: { width: 0, eyeRow: 0, mouthRow: 0 }, morph: { gaunt: 0.1, full: 0.5, defined: 0.2, square: 0.7, sag: 0.3, female: false }, wholeRaw: false, wholeCompiled: false, wholeSets: [8], wholeBlends: false },
];

/** The weights the page gives a head, in the order it builds them (main.js's state.weights, then face.js setExpression's `mixed`): see FaceExpressions.Set. */
const WEIGHT_SETS = [
  { name: 'rest', channels: [0, 0, 0, 0, 1, 0.05, 0.02, 0.03, 0.01, 0.02], fearParts: true, rigged: [0, 0, 0] },
  { name: 'shout', channels: [0, 0, 0.8, 0, 0.2, 0, 0, 0, 0, 0], fearParts: true, rigged: [0, 0, 0] },
  { name: 'fury', channels: [0.6, 0, 0, 0, 0.4, 0, 0, 0, 0, 0], fearParts: false, rigged: [0, 0, 0] },
  { name: 'fear parts', channels: [0, 0.55, 0, 0, 0.45, 0, 0, 0, 0, 0], fearParts: true, rigged: [0, 0, 0] },
  { name: 'fear pressed', channels: [0, 0.55, 0, 0, 0.45, 0, 0.1, 0, 0, 0], fearParts: false, rigged: [0, 0, 0] },
  { name: 'pain + rig', channels: [0, 0, 0, 0.55, 0.3, 0.07, 0, 0, 0.035, 0], fearParts: true, rigged: [0.36, 0.4, 0] },
  { name: 'smirk and jaw', channels: [0, 0, 0, 0, 0.7, 0, 0, 0.45, 0, 0.3], fearParts: true, rigged: [0, 0, 0.6] },
  { name: 'same again within still', channels: [0, 0, 0, 0, 0.7, 0, 0, 0.452, 0, 0.3], fearParts: true, rigged: [0, 0, 0.6] },
  { name: 'all', channels: [0.5, 0.4, 0.7, 0.3, 0.6, 0.2, 0.1, 0.3, 0.2, 0.1], fearParts: true, rigged: [0.5, 0.3, 0.2] },
  { name: 'back to none', channels: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0], fearParts: true, rigged: [0, 0, 0] },
  { name: 'none again', channels: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0], fearParts: true, rigged: [0, 0, 0] },
  { name: 'shout again', channels: [0, 0, 0.8, 0, 0.2, 0, 0, 0, 0, 0], fearParts: true, rigged: [0, 0, 0] },
];

/** The weights as main.js and face.js setExpression hand them to the head's set(): channels in order, `fearParts`, then the rig's three (always). */
function weightsObject(entry) {
  const weights = Object.fromEntries(E.EXPRESSION_CHANNELS.map((name, index) => [name, entry.channels[index]]));
  weights.fearParts = entry.fearParts;
  const rigged = { jawOpen: entry.rigged[0], browDown: entry.rigged[1], browUp: entry.rigged[2] };
  for (const name in rigged) weights[name] = Math.min(1, (weights[name] ?? 0) + rigged[name]);
  return weights;
}

// (Every head here is the same lattice's: its texture coordinates are the one set, written with the first head; the others must be the same.)
let firstUvs = null;
function sameUvs(uvs) {
  if (uvs.length !== firstUvs.length || uvs.some((value, index) => value !== firstUvs[index])) throw new Error('faceexpr golden: the heads\' uvs differ');
  return '';
}

function headRecord(spec) {
  const shape = shapeForCast(spec.cast);
  const residual = shape.residual ? faceHeadResidual(shape.residual) : null;
  if (spec.cast.sex !== 'female' && residual === null) throw new Error(`faceexpr golden: no residual for ${spec.cast.faceId}`);
  const head = buildLatticeHead({
    data: HEAD_GRID_DATA, radius: spec.radius, skull: SKULL, shape: { morph: spec.morph }, atlas: PHOTO_ATLAS, weights: shape.weights, residual, jitter: spec.jitter, coarse: false, female: spec.cast.sex === 'female',
  });
  const { rowCount, stride, lidRow, rows } = head.grid;
  firstUvs ??= head.uvs;
  const unit = new Float32Array(head.unit.length * 3);
  head.unit.forEach((p, vertex) => unit.set(p, vertex * 3));
  const marks = solver.headMarks(head);
  const jaw = solver.jawShares(unit, head.uvs, marks, rows, stride);
  const lips = solver.lipShares(head.uvs, rows, stride);
  const raw = solver.compileExpressions(unit, marks, { jaw, lips });
  const record = {
    key: spec.key, rowCount, stride, lidRow, 
    rows: f64s(rows), unit: f32(unit), uvs: spec === HEADS[0] ? f64s(head.uvs) : sameUvs(head.uvs), scale: SKULL.map((value) => f64(value * spec.radius)),
    marks: Object.entries(marks).map(([name, value]) => ({ name, v: value.map(f64) })),
    jaw: f32(jaw), lipUpper: f32(lips.lipUpper), lipLower: f32(lips.lipLower),
    // compileExpressions' own (before the lid's skirt is carried along)
    raw: Object.entries(raw).map(([name, shape]) => shapeRecord(name, shape, spec.wholeRaw)),
  };
  const scale = SKULL.map((value) => value * spec.radius);
  const expressions = solver.headExpressions(head, scale);
  record.compiled = Object.entries(expressions.compiled).map(([name, shape]) => shapeRecord(name, shape, spec.wholeCompiled));
  record.lipRest = f64(expressions.lipRest);
  record.lips = expressions.lips.map(f64);
  // set(): a sequence of weights, the offsets after each (whole for a few, else counted and summed)
  record.sets = WEIGHT_SETS.map((entry, at) => {
    const wrote = expressions.set(weightsObject(entry));
    const mouth = expressions.mouth({});
    const offsets = expressions.offsets;
    let nonzero = 0;
    let sum = 0;
    let sumAbs = 0;
    for (let index = 0; index < offsets.length; index += 1) {
      if (offsets[index] !== 0) nonzero += 1;
      sum += offsets[index];
      sumAbs += Math.abs(offsets[index]);
    }
    const whole = (spec.wholeSets ?? []).includes(at);
    return {
      name: entry.name, channels: entry.channels.map(f64), fearParts: entry.fearParts, rigged: entry.rigged.map(f64), wrote, parted: f64(expressions.parted()),
      mouth: [mouth.parted, mouth.jaw, mouth.upper, mouth.lower, mouth.rest].map(f64), nonzero, sum: f64(sum), sumAbs: f64(sumAbs), offsets: whole ? f32(offsets) : '',
    };
  });
  // blendExpressions on its own: the weights as an object (a name the head has not, a tiny weight, a negative), onto the compiled shapes
  record.blends = [
    { names: ['fury', 'calm', 'jawOpen'], weights: [0.6, 0.4, 0.25] },
    { names: ['shout', 'nothing', 'pain', 'smirk', 'frown'], weights: [0.8, 0.7, 5e-5, 0.3, -0.4] },
  ].map(({ names, weights }) => {
    const out = new Float32Array(unit.length);
    out.fill(7);
    const any = solver.blendExpressions(expressions.compiled, Object.fromEntries(names.map((name, index) => [name, weights[index]])), out, scale);
    return { names, weights: weights.map(f64), any, out: spec.wholeBlends ? f32(out) : '', sum: f64(out.reduce((total, value) => total + value, 0)) };
  });
  return record;
}

function shapeRecord(name, shape, whole) {
  let sum = 0;
  for (const value of shape.delta) sum += value;
  return { name, count: shape.index.length, swing: f64(shape.swing), indexSum: f64(shape.index.reduce((total, value) => total + value, 0)), deltaSum: f64(sum), index: whole ? u32(shape.index) : '', delta: whole ? f32(shape.delta) : '' };
}

const heads = HEADS.map(headRecord);

// ---- The rig's easing (face.js update :723-:727 and :774-:776, written out; the page's `update` is a closure inside buildHead) --------------------------------

function rigRun(steps, dt) {
  const face = { lid: 0, mouth: 0, brow: 0, flush: 0 };
  const ease = (target, current, speed) => current + (target - current) * Math.min(1, dt * speed);
  const out = [];
  for (const target of steps) {
    // (no blink: face.blinking is 0 here)
    face.lid = ease(Math.max(FACE.lidWidest, Math.min(1, target.lid)), face.lid, 14);
    face.mouth = ease(target.mouth, face.mouth, 12);
    face.brow = ease(target.brow, face.brow, 10);
    face.flush = ease(target.flush, face.flush, 2);
    const rigged = { jawOpen: 0.6 * face.mouth, browDown: 0.8 * Math.max(0, face.brow), browUp: 0.8 * Math.max(0, -face.brow) };
    out.push([face.lid, face.mouth, face.brow, face.flush, Math.max(0, face.lid), rigged.jawOpen, rigged.browDown, rigged.browUp, target.damage * FACE.bruiseShare]);
  }
  return out;
}
const rigSteps = Array.from({ length: 240 }, (_, step) => {
  const wave = (period, phase) => 0.5 + 0.5 * Math.sin((step / period) * Math.PI * 2 + phase);
  return { lid: step % 80 < 20 ? 0.75 * wave(30, 0) : step % 80 < 30 ? 1 : 0.1 * wave(20, 1), mouth: wave(50, 2) * (step > 100 ? 1 : 0.2), brow: Math.sin((step / 70) * Math.PI * 2), flush: Math.min(1, step / 200), damage: Math.min(1, step / 300) };
});
const rig = {
  dt: f64(1 / 60),
  targets: f64s(rigSteps.flatMap((s) => [s.lid, s.mouth, s.brow, s.flush, s.damage])),
  out: f64s(rigRun(rigSteps, 1 / 60).flat()),
  dtBig: f64(0.5),
  outBig: f64s(rigRun(rigSteps, 0.5).flat()),
};

// ---- What the recorder wrote for the pilots' men ------------------------------------------------------------------------------------

const pilots = ['duel', 'staff', '2v2', 'mounted', 'sarhu60'].map((key) => {
  const run = JSON.parse(execFileSync(process.execPath, [REPLAY, '--fight', key, '--expr'], { maxBuffer: 1 << 29 }).toString());
  const bytes = Buffer.from(run.bytes, 'base64');
  if (bytes.length !== run.frames * run.men.length * EXPR_BYTES) throw new Error(`faceexpr golden: ${key} has ${bytes.length} bytes`);
  return {
    key, men: run.men, frames: run.frames, bytes: run.bytes,
    exactFrames: run.exact.map((sample) => sample.frame),
    // per sampled frame, per man: 10 weights, then lid mouth brow flush damage
    exact: f64s(run.exact.flatMap((sample) => sample.men.flatMap((man) => [...man.weights, man.rig.lid, man.rig.mouth, man.rig.brow, man.rig.flush, man.rig.damage]))),
  };
});

// ---- The file ------------------------------------------------------------------------------------------------------------------------

const text = `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/faceexpr.mjs', tables, hashes, creates, stock: stockCases, heads, rig, pilots })}\n`;
const clean = (s) => s.replace(/\r\n/g, '\n');
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && clean(readFileSync(OUT, 'utf8')) === text;
  console.log(`faceexpr.json: ${same ? 'same as the file on disk' : 'DIFFERENT or missing'} (${text.length} bytes)`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`faceexpr.json: ${text.length} bytes; heads ${heads.map((head) => `${head.key} ${head.rowCount}x${head.stride}`).join(', ')}; pilots ${pilots.map((p) => `${p.key} ${p.men.length}x${p.frames}`).join(', ')}`);
