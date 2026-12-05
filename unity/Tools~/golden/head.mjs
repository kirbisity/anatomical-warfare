// The golden of slice G5a (heads and photo faces, unity/Assets/Hacs/Viewer/Face): the JS page's head model on the men of the recorded
// pilot fights and named edge cases. Node 22, no change to src/.
//
//   node unity/Tools~/golden/head.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/head.json and threelite-color.json
//   node unity/Tools~/golden/head.mjs --check   builds them again and compares them with the files (ignoring line endings; exit 1 if different)
//
// What is run (the source's own functions, on threelite's page globals, the page's correctly rounded sin and cos in place): facemorph.js
// (faceMorphWeights, morphHeadPoint, faceMarks), facebases.js (baseWeightsFor, shapeForCast), faceheads.js (faceHeadResidual), headlattice.js
// (mirrorShares, mirrorLattice, latticeShares, latticeIndices, latticeLipRows, thinnedIndices, gridNormals, gridTangents, groundLift,
// tablePoint, buildLatticeHead), photohair.js (photoScalp, scalpCover), photoface.js (photoFaceFor through facerecord.mjs, paintFromFace),
// basebody.js headJawLine. The neck's join under the head (neckUnderHead) is in basebody.json (golden/basebody.mjs).
// The jaw lines are kept by their key in the JS (a later head of the same key gets the first's line), so the heads are built, and the
// lines read, in one fixed order: the C# test builds them in that order from none.
// Numbers: doubles as base64 of little-endian f64, float32 arrays as base64 f32, counts and indices exact (an index list by its length and
// its FNV-1a hash). A big array is written whole for a few heads and at every `step`-th vertex for the rest (the file stays under 5 MB).
// threelite-color.json: the r128 Color's methods on 200+ vectors (the recorder's casts are made with it).

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root } from './run.mjs';

const lite = await import('../threelite.mjs');
Object.assign(globalThis, { THREE: lite.makeThree(), document: lite.makeDocument() });

const { faceRecordSource, faceRecords, morphInputs } = await import('../facerecord.mjs');
const { CROWD_DRAWING, bodyRecordSource } = await import('../bodyrecord.mjs');
const { loadSource } = await import('../probe/corpus.mjs');

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'head.json');
const OUT_COLOR = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'threelite-color.json');

const S = await loadSource();
const R = await bodyRecordSource(load);
const F = await faceRecordSource(load);
const morphJs = await load('src/facemorph.js');
const basesJs = await load('src/facebases.js');
const headsJs = await load('src/faceheads.js');
const latticeJs = await load('src/headlattice.js');
const hairJs = await load('src/photohair.js');
const { HEAD_GRID_DATA } = await load('src/headgrid-data.js');
const basebody = await load('src/basebody.js');
const { buildBody } = await load('src/body.js');
const hairmass = await load('src/hairmass.js');
const manifest = JSON.parse(readFileSync(join(root, 'assets', 'faces', 'manifest.json'), 'utf8'));

const SKULL = [0.94, 1.06, 0.86];
const PHOTO_ATLAS = (await load('src/photoface.js')).PHOTO_ATLAS;

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values));
const f32s = (values) => b64(Float32Array.from(values));
const fnv = (indices) => {
  let hash = 0x811c9dc5;
  for (const index of indices) {
    for (let shift = 0; shift < 32; shift += 8) {
      hash ^= (index >>> shift) & 255;
      hash = Math.imul(hash, 0x01000193) >>> 0;
    }
  }
  return hash >>> 0;
};
const list = (indices) => ({ count: indices.length, hash: fnv(indices) });

/** A deterministic stream of numbers in [0, 1): the golden's own inputs never change. */
function stream(seed) {
  let state = seed >>> 0;
  return () => {
    state = (Math.imul(state, 1664525) + 1013904223) >>> 0;
    return state / 4294967296;
  };
}

// ---- the men -------------------------------------------------------------------------------------------------------------------

const worlds = {
  duel: () => S.cases.duel('plate', 'tosei', 7),
  staff: () => S.cases.duel(S.oracle.STAFF_SMASH.monk, S.oracle.STAFF_SMASH.knight, 1),
  '2v2': () => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7),
  mounted: () => {
    const ride = (key) => Object.assign(structuredClone(S.cases.WARRIOR.get(key)), { mounted: true });
    return S.createWorld([{ inputs: ride('sipahi'), corner: 'red' }, { inputs: ride('kheshig'), corner: 'blue' }], { seed: 3, arena: { halfX: 40, halfZ: 24 } });
  },
  sarhu60: () => S.cases.scaledBattle('sarhu', 60, 1),
};

/** Every man of the five pilot fights, cast in the page's order (the recorder's: facerecord.mjs), and the named edge men. */
const men = [];
for (const [fight, make] of Object.entries(worlds)) {
  const world = make();
  const leads = new Set(['red', 'blue'].map((corner) => R.leadOf(world.fighters, corner, 0)?.id));
  const records = faceRecords(F, world.fighters, { crowd: world.fighters.length > CROWD_DRAWING, leads });
  world.fighters.forEach((fighter, index) => men.push({ key: `${fight}/${index}`, body: fighter.body, record: records[index] }));
}
for (const roster of ['ladyAshford', 'sumo', 'starved', 'muayThai']) {
  const body = buildBody(structuredClone(S.cases.WARRIOR.get(roster)));
  const fighters = [{ id: roster, body }];
  const [record] = faceRecords(F, fighters, { crowd: false, leads: new Set([roster]) });
  men.push({ key: roster, body, record });
}
const man = (key) => men.find((m) => m.key === key);

const castEntry = ({ key, body, record }) => {
  const c = record.cast;
  return {
    key,
    female: body.inputs.sex === 'female',
    radius: f64(body.lengths.headRadius),
    helm: record.helm.kind,
    helmFlags: record.helm.flags,
    morph: f64s(record.morph),
    hasCast: Boolean(c),
    face: c ? c.face : -1,
    faceId: c ? c.faceId : '',
    colours: c ? [c.skin, c.hair, c.paint] : [0, 0, 0],
    // jitter (3), detail (6), age, hair stubble
    numbers: c ? f64s([...c.jitter, ...c.detail, c.age, c.hairStubble]) : '',
    hairStyle: c ? c.hairStyle : '',
    facialHair: c ? c.facialHair : '',
    hairLength: c ? c.hairLength : '',
    hairScalp: c ? c.hairScalp : '',
  };
};

// ---- facemorph ------------------------------------------------------------------------------------------------------------------

const fakeBody = (sex, bmi, smi, bodyFat, exercise, frame, age) => ({ inputs: { sex, bodyFat, exercise, frame, age }, bodyMassKg: bmi, muscleKg: smi, statureM: 1 });
const weightsOf = (w) => [w.gaunt, w.full, w.defined, w.square, w.sag];
const morphCases = [];
for (const entry of men.filter((m) => !m.key.startsWith('sarhu60/') || m.key.endsWith('/0') || m.key.endsWith('/1') || m.key.endsWith('/59'))) morphCases.push({ key: entry.key, body: entry.body });
const extremes = [
  ['male', 13, 6, 0.04, 1, 'large', 80], ['male', 40, 14, 0.5, 0, 'small', 20], ['female', 13, 5, 0.05, 0, 'medium', 30], ['female', 38, 8, 0.6, 1, 'large', 75],
  ['male', 18.5, 8, 0.16, 0.5, 'medium', 40], ['male', 24, 12.5, 0.2, 1, 'large', 55], ['female', 24, 12.5, 0.28, 0.5, 'small', 40], ['male', 34, 8, 0.44, 0, 'medium', 75],
  ['male', 22, 10, 0.12, 0.3, 'medium', 30],
];
extremes.forEach((e, index) => morphCases.push({ key: `synthetic/${index}`, body: fakeBody(...e) }));
const morphWeightsGolden = morphCases.map(({ key, body }) => ({ key, female: body.inputs.sex === 'female', inputs: f64s(morphInputs(body)), weights: f64s(weightsOf(morphJs.faceMorphWeights(body))) }));
const pointStream = stream(12345);
const morphPoints = [];
for (let k = 0; k < 240; k += 1) morphPoints.push([pointStream() * 2.6 - 1.3, pointStream() * 2.6 - 1.3, pointStream() * 2.6 - 1.3]);
morphPoints.push([0, 0, 0], [0.5, -0.4, 0], [0.5, -0.4, -0], [0.3, 0.2, 1e-12], [0.7, -0.45, 0.68], [0.7, -0.2, -0.68], [1, -0.45, 0.45], [-0.5, 0.1, 0.3]);
const weightSets = [
  { gaunt: 0, full: 0, defined: 0, square: 0, sag: 0 }, { gaunt: 1, full: 0, defined: 0, square: 0, sag: 0 }, { gaunt: 0, full: 1, defined: 0, square: 0, sag: 0 },
  { gaunt: 0, full: 0, defined: 1, square: 0, sag: 0 }, { gaunt: 0, full: 0, defined: 0, square: 1, sag: 0 }, { gaunt: 0, full: 0, defined: 0, square: 0, sag: 1 },
  { gaunt: 1, full: 1, defined: 1, square: 1, sag: 1 }, { gaunt: 0.3, full: 0.6, defined: 0.2, square: 0.7, sag: 0.4 },
  morphJs.faceMorphWeights(man('duel/0').body), morphJs.faceMorphWeights(man('ladyAshford').body), morphJs.faceMorphWeights(man('sumo').body), morphJs.faceMorphWeights(man('starved').body),
];
const morphSets = weightSets.map((w) => ({
  weights: f64s(weightsOf(w)),
  female: Boolean(w.female),
  moved: f64s(morphPoints.flatMap((p) => morphJs.morphHeadPoint(p[0], p[1], p[2], w))),
  marks: f64s(morphPoints.flatMap((p) => morphJs.faceMarks(p[0], p[1], p[2], w))),
}));

// ---- facebases and faceheads ----------------------------------------------------------------------------------------------------

const setIds = [...new Set(Object.values(manifest.faces).map((face) => face.set))];
const baseSets = ['', 'nowhere', ...setIds].flatMap((id) => [false, true].map((female) => ({ id, female, weights: f64s(basesJs.FACE_BASES.map((base) => basesJs.baseWeightsFor(id, female ? 'female' : 'male')[base])) })));
const baseShapes = Object.entries(manifest.faces).map(([faceId, face]) => {
  const shape = basesJs.shapeForCast({ set: face.set, faceId, sex: face.sex });
  return { faceId, set: face.set, female: face.sex === 'female', weights: f64s(basesJs.FACE_BASES.map((base) => shape.weights[base])), residual: shape.residual ?? '', relief: shape.relief };
});
const residualFull = ['british-m1', 'japanese-w2', 'nigerian-m3'].filter((id) => manifest.faces[id]);
const residuals = Object.keys(manifest.faces).map((id) => {
  const residual = headsJs.faceHeadResidual(id);
  const entry = { id, has: Boolean(residual), count: residual ? residual.length : 0, hash: residual ? fnv(new Uint32Array(residual.buffer, residual.byteOffset, residual.length)) : 0, data: '' };
  if (residual && residualFull.includes(id)) entry.data = f32s(residual);
  return entry;
});

// ---- the lattice's functions ----------------------------------------------------------------------------------------------------

const dusOf = HEAD_GRID_DATA.male.dus;
const half = Array.from({ length: 6 }, (_, row) => Array.from({ length: 5 }, (__, column) => [row * 0.31 + column * 0.07, row - column * 0.5 + 0.1, 0.2 * column + 0.01 * row]));
const whole = latticeJs.mirrorLattice(half);
const normalsRows = 7;
const normalsStride = 9;
const gridPoints = [];
{
  const jitter = stream(777);
  for (let row = 0; row < normalsRows; row += 1) {
    for (let column = 0; column < normalsStride; column += 1) {
      const polar = (row / (normalsRows - 1)) * Math.PI;
      const round = (column / (normalsStride - 1)) * Math.PI * 2;
      const wobble = 1 + 0.15 * (jitter() - 0.5);
      // (The seam's two columns are the same place, and a pole's row one place: as a lattice's are.)
      const p = [Math.sin(polar) * Math.cos(round) * wobble, Math.cos(polar) * wobble, Math.sin(polar) * Math.sin(round) * wobble];
      gridPoints.push(column === normalsStride - 1 ? gridPoints[row * normalsStride] : row === 0 || row === normalsRows - 1 ? [p[0] * 0, p[1], p[2] * 0] : p);
    }
  }
}
const gridN = latticeJs.gridNormals(gridPoints, normalsRows, normalsStride);
const gridT = latticeJs.gridTangents(gridPoints, gridN, normalsRows, normalsStride);
const maleLattice = latticeJs.headLattice(HEAD_GRID_DATA, 'male');
const femaleLattice = latticeJs.headLattice(HEAD_GRID_DATA, 'female');
const shareCases = [null, {}, { westEurasian: 1 }, { eastAsian: 0.5, african: 0.25 }, { westEurasian: -1, eastAsian: 2 }, { african: NaN, amerindian: 3 }, { nonsense: 5 },
  { westEurasian: 0.1, eastAsian: 0.2, african: 0.3, southeastAsian: 0.15, amerindian: 0.25 }, { westEurasian: 1e-12 }];
const stride = dusOf.length * 2 - 1;
const lipCases = [0.7, 0.0, 0.5, 0.95, 2, -1].map((mouth) => ({ mouth: f64(mouth), rows: latticeJs.latticeLipRows(maleLattice.rows, mouth) }));
const thinnedCases = [[72, stride, 2, []], [72, stride, 2, [30, 31]], [72, stride, 3, [10]], [10, 13, 2, []], [11, 13, 4, [5]], [9, 7, 1, []]]
  .map(([rows, columns, step, keep]) => ({ rows, stride: columns, step, keep, ...list(latticeJs.thinnedIndices(rows, columns, step, keep)) }));
const thinnedSmall = latticeJs.thinnedIndices(10, 13, 2, [5]);
const indexCases = [[6, 9], [72, stride], [36, 59]].map(([rows, columns]) => ({ rows, stride: columns, ...list(latticeJs.latticeIndices(rows, columns)) }));
// the ground table: a lift from a few points and from many
const liftStream = stream(4242);
const liftCase = (count) => {
  const from = [];
  for (let k = 0; k < count; k += 1) {
    const u = liftStream() * 2 - 1;
    const t = liftStream() * Math.PI * 2;
    const s = Math.sqrt(1 - u * u);
    const radius = 0.9 + liftStream() * 0.2;
    from.push([s * Math.cos(t) * radius, u * radius, s * Math.sin(t) * radius]);
  }
  const to = from.map((p, k) => p.map((v) => v * (1 + 0.03 * Math.sin(k * 0.7))));
  return { from: f64s(from.flat()), to: f64s(to.flat()), count, lift: f32s(latticeJs.groundLift(from, to, HEAD_GRID_DATA.polars, HEAD_GRID_DATA.azimuths)) };
};
const lifts = [liftCase(300), liftCase(12)];
const directionStream = stream(99);
const directions = [];
for (let k = 0; k < 60; k += 1) directions.push([directionStream() * 2 - 1, directionStream() * 2 - 1, directionStream() * 2 - 1]);
directions.push([1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1], [-1, 0, 0], [0, 0, 0], [3, -2, 0.5]);
const tableCases = [['male', 0], ['female', 1], ['male', 4]].map(([sex, base]) => {
  const table = (sex === 'male' ? maleLattice : femaleLattice).bases[base].table;
  return { sex, base, points: f64s(directions.flatMap(([x, y, z]) => latticeJs.tablePoint(table, HEAD_GRID_DATA.polars, HEAD_GRID_DATA.azimuths, x, y, z))) };
});
const latticeGolden = {
  dus: f64s(latticeJs.mirrorShares(dusOf)),
  mirror: { rows: 6, columns: 5, whole: f64s(whole.flat(2)) },
  shares: shareCases.map((weights) => ({
    weights: f64s(basesJs.FACE_BASES.map((base) => (weights && weights[base] !== undefined ? weights[base] : 0))),
    given: Boolean(weights),
    male: f64s(latticeJs.latticeShares(maleLattice, weights)),
    female: f64s(latticeJs.latticeShares(femaleLattice, weights)),
  })),
  lips: lipCases,
  thinned: thinnedCases,
  thinnedSmall: thinnedSmall,
  indices: indexCases,
  indicesSmall: latticeJs.latticeIndices(6, 9),
  grid: { rows: normalsRows, stride: normalsStride, points: f64s(gridPoints.flat()), normals: f32s(gridN), tangents: f32s(gridT) },
  lifts,
  tables: tableCases,
};

// ---- the heads ------------------------------------------------------------------------------------------------------------------

const headCases = [];
const addHead = (key, { entry, female, coarse = false, residual = true, morph = 'own', jitter = null, weights = null, step = 11, full = false, radius = null }) => {
  const cast = entry?.record.cast;
  const shapeOf = cast ? basesJs.shapeForCast({ set: manifest.faces[cast.faceId].set, faceId: cast.faceId, sex: female ? 'female' : 'male' }) : null;
  const w = weights === 'none' ? null : weights ?? (shapeOf ? basesJs.FACE_BASES.map((base) => shapeOf.weights[base]) : null);
  headCases.push({
    key, female, coarse, step: full ? 1 : step,
    radius: radius ?? entry.body.lengths.headRadius,
    jitter: jitter ?? (cast ? [...cast.jitter] : [0, 0, 0]),
    weights: w,
    residual: residual && shapeOf?.residual && headsJs.hasFaceHead(shapeOf.residual) ? shapeOf.residual : '',
    morph: morph === 'own' ? weightsOf(morphJs.faceMorphWeights(entry.body)) : morph,
  });
};
for (const key of ['duel/0', 'duel/1', 'staff/0', 'staff/1', '2v2/1', '2v2/3', 'mounted/0', 'mounted/1', 'sarhu60/0']) {
  const entry = man(key);
  addHead(key, { entry, female: entry.body.inputs.sex === 'female', step: key === 'duel/1' ? 3 : 11 });
}
addHead('ladyAshford', { entry: man('ladyAshford'), female: true, full: true });
addHead('sumo', { entry: man('sumo'), female: false });
addHead('starved', { entry: man('starved'), female: false });
// a crowd man's head: coarse, no residual (a crowd's heads are their sets' mix alone)
addHead('crowd/sarhu60/1', { entry: man('sarhu60/1'), female: false, coarse: true, residual: false, step: 3 });
addHead('crowd/ladyAshford', { entry: man('ladyAshford'), female: true, coarse: true, residual: false, step: 3 });
// edge cases: no morph, no residual, no jitter; every weight at its most and the jitter at its edges; the head of no face (no weights)
addHead('edge/plain', { entry: man('duel/0'), female: false, morph: null, residual: false, jitter: [0, 0, 0] });
addHead('edge/extreme', { entry: man('ladyAshford'), female: true, morph: [1, 1, 1, 1, 1], jitter: [0.5, -0.5, 0.4], radius: 0.13 });
addHead('edge/noface', { entry: man('duel/0'), female: false, morph: [0.3, 0, 0.2, 0.9, 0.6], weights: 'none', residual: false, jitter: [-0.3, 0.2, -0.2], coarse: true, step: 3 });

const buildHead = (c) => latticeJs.buildLatticeHead({
  data: HEAD_GRID_DATA, radius: c.radius, skull: SKULL, shape: { morph: c.morph ? { gaunt: c.morph[0], full: c.morph[1], defined: c.morph[2], square: c.morph[3], sag: c.morph[4], female: c.female } : null },
  atlas: PHOTO_ATLAS, weights: c.weights ? Object.fromEntries(basesJs.FACE_BASES.map((base, index) => [base, c.weights[index]])) : null,
  residual: c.residual ? headsJs.faceHeadResidual(c.residual) : null, jitter: { width: c.jitter[0], eyeRow: c.jitter[1], mouthRow: c.jitter[2] }, coarse: c.coarse, female: c.female,
});
const headsGolden = headCases.map((c) => {
  const head = buildHead(c);
  const count = head.positions.length / 3;
  const at = [];
  for (let vertex = 0; vertex < count; vertex += c.step) at.push(vertex);
  const pick = (array, width) => at.flatMap((vertex) => Array.from(array.slice(vertex * width, vertex * width + width)));
  return {
    key: c.key, female: c.female, coarse: c.coarse, step: c.step,
    radius: f64s([c.radius]), jitter: f64s(c.jitter), hasWeights: Boolean(c.weights), weights: f64s(c.weights ?? [0, 0, 0, 0, 0]), residual: c.residual,
    hasMorph: Boolean(c.morph), morph: f64s(c.morph ?? [0, 0, 0, 0, 0]),
    vertices: count, stride: 0,
    indices: list(head.indices), far: head.farIndices ? list(head.farIndices) : { count: -1, hash: 0 },
    scalars: f64s([head.mouthY, head.earZ]),
    positions: f32s(head.positions),
    uvs: f64s(pick(head.uvs, 2)),
    normals: f32s(pick(head.normals, 3)),
    tangents: f32s(pick(head.tangents, 4)),
    colors: f32s(pick(head.colors, 3)),
  };
});
// (The stride: columns of a row, the whole lattice's.)
headsGolden.forEach((h, index) => { h.stride = headCases[index].coarse ? (Math.ceil((dusOf.length - 1) / 2) + 1) * 2 - 1 : stride; });

// ---- the jaw lines, in the order the heads asked for them, then a few more ----------------------------------------------------------

const ANGLES = [...Array.from({ length: 13 }, (_, k) => (k / 12) * Math.PI), -0.7, 2.9];
const jawSample = (female, morph) => {
  const line = basebody.headJawLine(female, morph);
  return f64s(ANGLES.flatMap((angle) => { const p = line(angle); return [p.y, p.r, p.fill, p.slope, p.wall]; }));
};
// (A morph carries its sex, as faceMorphWeights gives it: the brow's term reads it.)
const jawCalls = headCases.map((c) => ({ female: c.female, morph: c.morph ? { gaunt: c.morph[0], full: c.morph[1], defined: c.morph[2], square: c.morph[3], sag: c.morph[4], female: c.female } : null }));
jawCalls.push(
  { female: false, morph: { gaunt: 0.301, full: 0.5, defined: 0.2, square: 0.4, sag: 0.1, female: false } },
  // (the same key to two places: the line is the first's)
  { female: false, morph: { gaunt: 0.304, full: 0.504, defined: 0.196, square: 0.4, sag: 0.104, female: false } },
  { female: true, morph: { gaunt: 0.9, full: 0, defined: 0.5, square: 0.1, sag: 0.8, female: true } },
  { female: true, morph: null },
  { female: false, morph: { gaunt: 0, full: 0, defined: 0, square: 0, sag: 0, female: false } },
);
const jaw = jawCalls.map((call) => ({
  female: call.female, hasMorph: Boolean(call.morph), morph: f64s(call.morph ? [call.morph.gaunt, call.morph.full, call.morph.defined, call.morph.square, call.morph.sag] : [0, 0, 0, 0, 0]),
  line: jawSample(call.female, call.morph),
}));

// ---- the scalp, the painting -----------------------------------------------------------------------------------------------------

const scalpCases = [];
for (const style of hairmass.HAIR_STYLE_KEYS) {
  for (const [female, age, seed] of [[false, 55, 0.37], [true, 30, 0.81], [false, 25, 0.05]]) {
    const shape = hairmass.hairShapeOf(style);
    let state = Math.floor(seed * 1e4) + 1;
    const random = () => { state = (state * 16807) % 2147483647; return state / 2147483647; };
    const scalp = hairJs.photoScalp(style, female, age, random);
    scalpCases.push({
      style, female, age: f64(age), seed: f64(seed), length: shape?.length ?? 'short', shaved: shape?.scalp ?? '', stubble: f64(shape?.stubble ?? -1),
      scalp: f64s([scalp.hairline, scalp.temple, scalp.sideburn, scalp.nape, scalp.density, scalp.crown, scalp.seed]),
    });
  }
}
const coverStream = stream(31337);
const coverPoints = Array.from({ length: 160 }, () => [coverStream(), coverStream()]);
const coverScalps = scalpCases.filter((_, index) => index % 17 === 0).slice(0, 6).map((c) => {
  let state = Math.floor(Number(c.seed.split(' ')[0]) * 1e4) + 1;
  const random = () => { state = (state * 16807) % 2147483647; return state / 2147483647; };
  const scalp = hairJs.photoScalp(c.style, c.female, Number(c.age.split(' ')[0]), random);
  return { style: c.style, female: c.female, age: c.age, seed: c.seed, cover: f64s(coverPoints.map(([u, v]) => hairJs.scalpCover(u, v, scalp))) };
});

// the painted crowd heads: the colours paintFromFace and face.js :654-662 leave (a crowd man's coarse head): the skull's, whole
const paintedGolden = ['sarhu60/1', 'sarhu60/2', 'ladyAshford', 'duel/1'].map((key) => {
  const entry = man(key);
  const cast = entry.record.cast;
  const female = entry.body.inputs.sex === 'female';
  const shape = basesJs.shapeForCast({ set: manifest.faces[cast.faceId].set, faceId: cast.faceId, sex: female ? 'female' : 'male' });
  const morph = morphJs.faceMorphWeights(entry.body);
  const head = latticeJs.buildLatticeHead({
    data: HEAD_GRID_DATA, radius: entry.body.lengths.headRadius, skull: SKULL, shape: { morph }, atlas: PHOTO_ATLAS, weights: shape.weights, residual: null,
    jitter: { width: cast.jitter[0], eyeRow: cast.jitter[1], mouthRow: cast.jitter[2] }, coarse: true, female,
  });
  const photo = F.photo;
  const bytes = Uint8Array.from(Buffer.from(manifest.faces[cast.faceId].thumb, 'base64'));
  const photoCast = { skin: cast.skin & 0xffffff, face: { thumb: bytes } };
  const uv = Float32Array.from(head.uvs);
  const colour = Float32Array.from(head.colors);
  const geometry = {
    attributes: { uv: { count: uv.length / 2, getX: (i) => uv[i * 2], getY: (i) => uv[i * 2 + 1] }, color: { array: colour } },
    setAttribute(name, attribute) { this.attributes[name] = attribute; },
  };
  photo.paintFromFace(geometry, photoCast);
  const colours = geometry.attributes.color.array;
  let state = Math.floor(cast.detail[0] * 1e4) + 1;
  const random = () => { state = (state * 16807) % 2147483647; return state / 2147483647; };
  const scalp = hairJs.photoScalp(cast.hairStyle, female, cast.age ?? 30, random);
  const hair = new THREE.Color(cast.paint & 0xffffff);
  for (let index = 0; index < uv.length / 2; index += 1) {
    const cover = hairJs.scalpCover(uv[index * 2], uv[index * 2 + 1], scalp);
    [hair.r, hair.g, hair.b].forEach((value, channel) => { colours[index * 3 + channel] = colours[index * 3 + channel] + (value - colours[index * 3 + channel]) * cover; });
  }
  return { key, vertices: uv.length / 2, scalp: f64s([scalp.hairline, scalp.temple, scalp.sideburn, scalp.nape, scalp.density, scalp.crown, scalp.seed]), colours: f32s(colours) };
});

const casts = men.map(castEntry);
const make = () => {
  const json = {
    version: 1, source: 'unity/Tools~/golden/head.mjs',
    morph: { weights: morphWeightsGolden, points: f64s(morphPoints.flat()), sets: morphSets },
    bases: { names: basesJs.FACE_BASES, sets: baseSets, shapes: baseShapes, residuals },
    lattice: latticeGolden,
    heads: headsGolden,
    jaw: { angles: f64s(ANGLES), lines: jaw },
    scalps: scalpCases,
    covers: { points: f64s(coverPoints.flat()), scalps: coverScalps },
    painted: paintedGolden,
    casts,
  };
  return `${JSON.stringify(json, null, 1)}\n`;
};

// ---- threelite-color.json -------------------------------------------------------------------------------------------------------

function colourGolden() {
  const Colour = THREE.Color;
  const pick = stream(2024);
  const hexes = [0x000000, 0xffffff, 0xc8262c, 0x123456, 0xff0000, 0x00ff00, 0x0000ff, 0x808080, 0x7f7f7f, 0xfedcba];
  while (hexes.length < 70) hexes.push(Math.floor(pick() * 0x1000000));
  const entries = [];
  const add = (op, input, output) => entries.push({ op, input, output });
  const rgb = (c) => [c.r, c.g, c.b];
  for (const hex of hexes) {
    const c = new Colour(hex);
    add('hex', String(hex), `${c.getHex()}`);
    add('rgb', String(hex), f64s(rgb(c)));
    const hsl = c.getHSL({});
    add('getHSL', String(hex), f64s([hsl.h, hsl.s, hsl.l]));
    add('hexString', String(hex), c.getHexString());
    const scaled = new Colour(hex).multiplyScalar(0.37);
    add('multiplyScalar', String(hex), f64s(rgb(scaled)));
  }
  for (let k = 0; k < 60; k += 1) {
    const h = pick();
    const s = pick();
    const l = pick();
    const c = new Colour().setHSL(h, s, l);
    add('setHSL', f64s([h, s, l]), f64s(rgb(c)));
  }
  for (let k = 0; k < 40; k += 1) {
    const a = new Colour(hexes[k]);
    const b = new Colour(hexes[k + 20]);
    const t = pick();
    a.lerp(b, t);
    add('lerp', f64s([hexes[k], hexes[k + 20], t]), f64s(rgb(a)));
  }
  for (const text of ['red', 'rebeccapurple', 'goldenrod', 'transparent', '#abc', '#aabbcc', 'rgb(10,20,30)', 'rgb(100%,50%,0%)', 'hsl(120,100%,25%)', 'hsl(0, 0%, 100%)', 'navy', 'whitesmoke', 'AliceBlue']) {
    const c = new Colour().setStyle(text);
    add('setStyle', text, f64s(rgb(c)));
  }
  for (let k = 0; k < 30; k += 1) {
    const r = pick();
    const g = pick();
    const b = pick();
    const c = new Colour(r, g, b);
    add('rgbCtor', f64s([r, g, b]), `${c.getHex()} ${c.getHexString()}`);
    const hsl = c.getHSL({});
    add('hslOf', f64s([r, g, b]), f64s([hsl.h, hsl.s, hsl.l]));
  }
  return `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/head.mjs', count: entries.length, entries }, null, 1)}\n`;
}

const text = make();
const colourText = colourGolden();
const files = [[OUT, text, 'head.json'], [OUT_COLOR, colourText, 'threelite-color.json']];
if (process.argv.includes('--check')) {
  let ok = true;
  for (const [path, content, name] of files) {
    const same = existsSync(path) && readFileSync(path, 'utf8').replace(/\r\n/g, '\n') === content.replace(/\r\n/g, '\n');
    console.log(`${name}: ${content.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
    ok &&= same;
  }
  process.exit(ok ? 0 : 1);
}
for (const [path, content, name] of files) {
  writeFileSync(path, content, 'utf8');
  console.log(`${name}: ${content.length} bytes`);
}
console.log(`${men.length} men, ${headCases.length} heads, ${scalpCases.length} scalps`);
