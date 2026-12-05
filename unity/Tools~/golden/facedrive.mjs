// The golden of slice G5c phase 2 (the face's life drawn, unity/Assets/Hacs/Viewer/FaceLife/HeadFace.cs): the head's per-frame deformation on the men of the pilot
// fights, from the recorded EXPR block, as the page's face.js drives it. Node 22, no change to src/.
//
//   node unity/Tools~/golden/facedrive.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/facedrive.json
//   node unity/Tools~/golden/facedrive.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)
//
// What is run: the man's head as G5a's golden builds it (headlattice.js buildLatticeHead on his cast and his body's morph), src/facecustom/solver.js headExpressions
// on it (face.js setExpression :835-:849, the rig's three added to the ten channels as :845 adds them, fearParts from createExpression), frame after frame from frame 0
// over the replay's EXPR bytes (exprrecord.mjs: the bytes are read as the C# reads them, /255 and the brow's signed byte /127), with the rig's easing written out as
// face.js update has it (:723-:727, :774-:776; as golden/faceexpr.mjs: a blink and the gaze's wander are Math.random's, the page's own and not reproducible, so they are
// off here). At the frames where the face moves (the peaks of pain, shout, fear, fury and the mouth's opening, and the frames the captures show): the rig, the mixed
// weights, the mouth's numbers and the head's offsets (every fifth point whole, the sum, the sum of magnitudes and the count of points moved over all of them).
// `wrote` for every frame is the string of 0 and 1 of set()'s return: the C# must write at the same frames.

import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root } from './run.mjs';
import { EXPR_BYTES, FACE, exprRecordSource } from '../exprrecord.mjs';

const lite = await import('../threelite.mjs');
Object.assign(globalThis, { THREE: lite.makeThree(), document: lite.makeDocument() });

const { faceRecordSource, faceRecords } = await import('../facerecord.mjs');
const { CROWD_DRAWING, bodyRecordSource } = await import('../bodyrecord.mjs');
const { loadSource } = await import('../probe/corpus.mjs');

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'facedrive.json');
const REPLAY = join(root, 'unity', 'Tools~', 'replay.mjs');

const S = await loadSource();
const R = await bodyRecordSource(load);
const F = await faceRecordSource(load);
const E = await exprRecordSource(load);
const solver = await load('src/facecustom/solver.js');
const morphJs = await load('src/facemorph.js');
const basesJs = await load('src/facebases.js');
const headsJs = await load('src/faceheads.js');
const { buildLatticeHead } = await load('src/headlattice.js');
const { HEAD_GRID_DATA } = await load('src/headgrid-data.js');
const { PHOTO_ATLAS } = await load('src/photoface.js');
const manifest = JSON.parse(readFileSync(join(root, 'assets', 'faces', 'manifest.json'), 'utf8'));

const SKULL = [0.94, 1.06, 0.86];
const DT = 1 / 30;
const STEP = 5;
const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values));
const f32s = (values) => b64(Float32Array.from(values));

const worlds = {
  duel: () => S.cases.duel('plate', 'tosei', 7),
  sarhu60: () => S.cases.scaledBattle('sarhu', 60, 1),
};
// the men: [fight, fighter index, frames the captures show]
const MEN = [['duel', 0, [150, 420]], ['duel', 1, [150, 420]], ['sarhu60', 0, []]];

const runs = {};
for (const fight of new Set(MEN.map((m) => m[0]))) {
  const world = worlds[fight]();
  const leads = new Set(['red', 'blue'].map((corner) => R.leadOf(world.fighters, corner, 0)?.id));
  const records = faceRecords(F, world.fighters, { crowd: world.fighters.length > CROWD_DRAWING, leads });
  const expr = JSON.parse(execFileSync(process.execPath, [REPLAY, '--fight', fight, '--expr'], { maxBuffer: 1 << 29 }).toString());
  runs[fight] = { world, records, expr, bytes: Buffer.from(expr.bytes, 'base64') };
}

function headOf(fighter, record) {
  const cast = record.cast;
  const female = fighter.body.inputs.sex === 'female';
  const shape = basesJs.shapeForCast({ set: manifest.faces[cast.faceId].set, faceId: cast.faceId, sex: female ? 'female' : 'male' });
  const residual = shape.residual && headsJs.hasFaceHead(shape.residual) ? headsJs.faceHeadResidual(shape.residual) : null;
  const morph = morphJs.faceMorphWeights(fighter.body);
  const radius = fighter.body.lengths.headRadius;
  const head = buildLatticeHead({
    data: HEAD_GRID_DATA, radius, skull: SKULL, shape: { morph: { gaunt: morph.gaunt, full: morph.full, defined: morph.defined, square: morph.square, sag: morph.sag, female } },
    atlas: PHOTO_ATLAS, weights: Object.fromEntries(basesJs.FACE_BASES.map((base) => [base, shape.weights[base]])), residual,
    jitter: { width: cast.jitter[0], eyeRow: cast.jitter[1], mouthRow: cast.jitter[2] }, coarse: false, female,
  });
  return { head, radius };
}

const byte = (v) => v / 255;
const ease = (target, current, speed, dt) => current + (target - current) * Math.min(1, dt * speed);

/** Run a man's frames from 0 as the page does (blink and gaze off), calling `each` after every frame's set(). */
function run([fight, index], each) {
  const { world, records, expr, bytes } = runs[fight];
  const fighter = world.fighters[index];
  const slot = expr.men.indexOf(index);
  if (slot < 0) throw new Error(`facedrive golden: ${fight}/${index} has no EXPR record`);
  const { head, radius } = headOf(fighter, records[index]);
  const expressions = solver.headExpressions(head, SKULL.map((value) => value * radius));
  const fearParts = E.createExpression(fighter.id).fearParts;
  const rig = { lid: 0, mouth: 0, brow: 0, flush: 0 };
  for (let frame = 0; frame < expr.frames; frame += 1) {
    const base = (frame * expr.men.length + slot) * EXPR_BYTES;
    const channels = Array.from({ length: 10 }, (_, k) => byte(bytes[base + k]));
    const target = { lid: byte(bytes[base + 10]), mouth: byte(bytes[base + 11]), brow: ((bytes[base + 12] << 24) >> 24) / 127, flush: byte(bytes[base + 13]), damage: byte(bytes[base + 14]) };
    const dt = frame === 0 ? 0 : DT;
    rig.lid = ease(Math.max(FACE.lidWidest, Math.min(1, target.lid)), rig.lid, 14, dt);
    rig.mouth = ease(target.mouth, rig.mouth, 12, dt);
    rig.brow = ease(target.brow, rig.brow, 10, dt);
    rig.flush = ease(target.flush, rig.flush, 2, dt);
    const rigged = { jawOpen: 0.6 * rig.mouth, browDown: 0.8 * Math.max(0, rig.brow), browUp: 0.8 * Math.max(0, -rig.brow) };
    const weights = Object.fromEntries(E.EXPRESSION_CHANNELS.map((name, k) => [name, channels[k]]));
    weights.fearParts = fearParts;
    for (const name in rigged) weights[name] = Math.min(1, (weights[name] ?? 0) + rigged[name]);
    const wrote = expressions.set(weights);
    each({ frame, channels, rig, rigged, bruise: target.damage * FACE.bruiseShare, wrote, expressions });
  }
  return { slot, frames: expr.frames, fearParts, points: head.positions.length / 3 };
}

function snapshot({ frame, channels, rig, rigged, bruise, expressions }) {
  const mouth = expressions.mouth({});
  const offsets = expressions.offsets;
  const sample = [];
  let nonzero = 0, sum = 0, sumAbs = 0;
  for (let v = 0; v < offsets.length / 3; v += 1) {
    if (offsets[v * 3] !== 0 || offsets[v * 3 + 1] !== 0 || offsets[v * 3 + 2] !== 0) nonzero += 1;
    if (v % STEP === 0) sample.push(offsets[v * 3], offsets[v * 3 + 1], offsets[v * 3 + 2]);
  }
  for (let k = 0; k < offsets.length; k += 1) { sum += offsets[k]; sumAbs += Math.abs(offsets[k]); }
  return {
    frame, rig: f64s([rig.lid, rig.mouth, rig.brow, rig.flush, bruise]),
    mixed: f64s([...channels, Math.min(1, rigged.jawOpen), Math.min(1, rigged.browDown), Math.min(1, rigged.browUp)]),
    mouth: [mouth.parted, mouth.jaw, mouth.upper, mouth.lower, mouth.rest].map(f64), movedPoints: nonzero, sum: f64(sum), sumAbs: f64(sumAbs), sample: f32s(sample),
  };
}

const men = MEN.map((spec) => {
  // first pass: the frames' flags and trace, and where the face moves most
  const flags = [];
  const trace = [];
  const peaks = { pain: [0, 0], shout: [0, 0], fear: [0, 0], fury: [0, 0], mouth: [0, 0], frown: [0, 0], press: [0, 0], effort: [0, 0] };
  const first = run(spec, ({ frame, channels, rig, bruise, wrote }) => {
    flags.push(wrote ? 1 : 0);
    trace.push(rig.lid, rig.mouth, rig.brow, rig.flush, bruise);
    for (const [name, value] of [['pain', channels[3]], ['shout', channels[2]], ['fear', channels[1]], ['fury', channels[0]], ['mouth', rig.mouth], ['frown', channels[5]], ['press', channels[6]], ['effort', channels[0] + channels[1] + channels[2] + channels[3] + channels[5] + channels[6]]]) if (value > peaks[name][0]) peaks[name] = [value, frame];
  });
  const wanted = [...new Set([...spec[2], ...Object.values(peaks).filter(([value]) => value > 0.02).map(([, frame]) => frame)])].sort((a, b) => a - b);
  // second pass: the snapshots at those frames
  const snapshots = [];
  run(spec, (state) => { if (wanted.includes(state.frame)) snapshots.push(snapshot(state)); });
  console.log(`${spec[0]}/${spec[1]}: ${first.frames} frames, wrote on ${flags.reduce((a, b) => a + b, 0)}, peaks ${Object.entries(peaks).map(([name, [value, frame]]) => `${name} ${value.toFixed(2)}@${frame}`).join(' ')}; frames ${wanted.join(',')}`);
  return {
    fight: spec[0], index: spec[1], slot: first.slot, frames: first.frames, fearParts: first.fearParts, dt: f64(DT), step: STEP, points: first.points,
    wrote: flags.join(''), trace: f64s(trace),
    peaks: Object.entries(peaks).map(([name, [value, frame]]) => ({ name, value: f64(value), frame })),
    snapshots,
  };
});

const text = `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/facedrive.mjs', men })}\n`;
const clean = (s) => s.replace(/\r\n/g, '\n');
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && clean(readFileSync(OUT, 'utf8')) === text;
  console.log(`facedrive.json: ${same ? 'same as the file on disk' : 'DIFFERENT or missing'} (${text.length} bytes)`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`facedrive.json: ${text.length} bytes`);
