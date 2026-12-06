// The golden of slice G2 (the lofted body, unity/Assets/Hacs/Viewer/Body): the JS loft's skin on real bodies, the crowd's far body
// made from it, and the skin posed by the recorded fights. Node 22, no change to src/.
//
//   node unity/Tools~/golden/loftbody.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/loftbody.json
//   node unity/Tools~/golden/loftbody.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// What is run (all the source's own functions):
//   - src/loftbody.js buildLoftBody(body) and buildLoftBody(body, { lowDetail: true }): the body style 'lofted' (bodystyles.js) a man
//     drawn in full is drawn in, and the crowd's body (render.js detailedView `simple`); of the mesh, the skin alone (its `regions`
//     'skin': the trunk, neck, arms and legs lofted with a `part`) and the triangles all of whose corners are skin, renumbered in order;
//   - src/crowdview.js simplifyTemplate on the crowd body's skin (the far body, CROWD_VIEW.farCell): the skin coloured one colour
//     (the replay's skin colour, its bytes / 255), each point bare skin (render.js skinParts `vertexSegment`: its strongest bone's segment);
//   - src/rig.js bindPoints, boneFrames, coherentFrames, frameMatrix: the bones of a man frame by frame from frame 0 of a recorded
//     fight (unity/Assets/Hacs/Viewer/Replays/*.bytes, HRPL v2; each particle as the C# reader has it, the file's integer times its
//     float32 quantum, rounded to float32), and the skin posed by them as three.js skins (below);
//   - src/crowdview.js stretchedInverses for a crowd man drawn on another man's template (its THREE.Matrix4 arithmetic below).
// three.js is not in Node (the page loads it as a global), so its arithmetic is written out here, as three.js r15x has it:
//   Matrix4.invert (the cofactor inverse), multiplyMatrices, makeScale; a bone's skinning matrix `boneMatrices[k]` =
//   bone.matrixWorld x boneInverses[k] in doubles, stored as float32 (Skeleton.update); the vertex shader (skinning_vertex,
//   skinnormal_vertex): position = sum of w_k (M_k p), normal = (sum of w_k M_k) n (here in doubles from the float32 inputs; the GPU
//   does it in float32, a few 1e-7 m away).
// Buffers are base64 of little-endian typed arrays (f32: Float32Array, f64: Float64Array, u16, u8); a record's doubles are
// "<text> <bits>" (golden/run.mjs f64). Deterministic: a rerun writes the same bytes.

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { f64, load, root } from './run.mjs';
import { bodyRecord, bodyRecordSource, crowdTemplates, skipCrowd } from '../bodyrecord.mjs';
import { skipDress } from '../dressrecord.mjs';
import { skipTack } from '../horsetackrecord.mjs';
import { skipFace } from '../facerecord.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'loftbody.json');
const REPLAYS = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Replays');

const { loadSource } = await import('../probe/corpus.mjs');
const S = await loadSource();
const L = await load('src/loftbody.js');
const rig = await load('src/rig.js');
const crowd = await load('src/crowdview.js');
const { buildBody } = await load('src/body.js');
const R = await bodyRecordSource(load);

// ---- Buffers ------------------------------------------------------------------------------------------------------------------

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f32 = (values) => b64(Float32Array.from(values));
const f64s = (values) => b64(Float64Array.from(values));

// ---- three.js's matrix arithmetic (r15x Matrix4), column-major 16 doubles --------------------------------------------------------

function invert(m) {
  const [n11, n21, n31, n41, n12, n22, n32, n42, n13, n23, n33, n43, n14, n24, n34, n44] = m;
  const t11 = n23 * n34 * n42 - n24 * n33 * n42 + n24 * n32 * n43 - n22 * n34 * n43 - n23 * n32 * n44 + n22 * n33 * n44;
  const t12 = n14 * n33 * n42 - n13 * n34 * n42 - n14 * n32 * n43 + n12 * n34 * n43 + n13 * n32 * n44 - n12 * n33 * n44;
  const t13 = n13 * n24 * n42 - n14 * n23 * n42 + n14 * n22 * n43 - n12 * n24 * n43 - n13 * n22 * n44 + n12 * n23 * n44;
  const t14 = n14 * n23 * n32 - n13 * n24 * n32 - n14 * n22 * n33 + n12 * n24 * n33 + n13 * n22 * n34 - n12 * n23 * n34;
  const det = n11 * t11 + n21 * t12 + n31 * t13 + n41 * t14;
  if (det === 0) return new Array(16).fill(0);
  const d = 1 / det;
  return [
    t11 * d,
    (n24 * n33 * n41 - n23 * n34 * n41 - n24 * n31 * n43 + n21 * n34 * n43 + n23 * n31 * n44 - n21 * n33 * n44) * d,
    (n22 * n34 * n41 - n24 * n32 * n41 + n24 * n31 * n42 - n21 * n34 * n42 - n22 * n31 * n44 + n21 * n32 * n44) * d,
    (n23 * n32 * n41 - n22 * n33 * n41 - n23 * n31 * n42 + n21 * n33 * n42 + n22 * n31 * n43 - n21 * n32 * n43) * d,
    t12 * d,
    (n13 * n34 * n41 - n14 * n33 * n41 + n14 * n31 * n43 - n11 * n34 * n43 - n13 * n31 * n44 + n11 * n33 * n44) * d,
    (n14 * n32 * n41 - n12 * n34 * n41 - n14 * n31 * n42 + n11 * n34 * n42 + n12 * n31 * n44 - n11 * n32 * n44) * d,
    (n12 * n33 * n41 - n13 * n32 * n41 + n13 * n31 * n42 - n11 * n33 * n42 - n12 * n31 * n43 + n11 * n32 * n43) * d,
    t13 * d,
    (n14 * n23 * n41 - n13 * n24 * n41 - n14 * n21 * n43 + n11 * n24 * n43 + n13 * n21 * n44 - n11 * n23 * n44) * d,
    (n12 * n24 * n41 - n14 * n22 * n41 + n14 * n21 * n42 - n11 * n24 * n42 - n12 * n21 * n44 + n11 * n22 * n44) * d,
    (n13 * n22 * n41 - n12 * n23 * n41 - n13 * n21 * n42 + n11 * n23 * n42 + n12 * n21 * n43 - n11 * n22 * n43) * d,
    t14 * d,
    (n13 * n24 * n31 - n14 * n23 * n31 + n14 * n21 * n33 - n11 * n24 * n33 - n13 * n21 * n34 + n11 * n23 * n34) * d,
    (n14 * n22 * n31 - n12 * n24 * n31 - n14 * n21 * n32 + n11 * n24 * n32 + n12 * n21 * n34 - n11 * n22 * n34) * d,
    (n12 * n23 * n31 - n13 * n22 * n31 + n13 * n21 * n32 - n11 * n23 * n32 - n12 * n21 * n33 + n11 * n22 * n33) * d,
  ];
}

function multiply(a, b) {
  const out = new Array(16);
  for (let row = 0; row < 4; row += 1) {
    for (let column = 0; column < 4; column += 1) {
      out[column * 4 + row] = a[row] * b[column * 4] + a[4 + row] * b[column * 4 + 1] + a[8 + row] * b[column * 4 + 2] + a[12 + row] * b[column * 4 + 3];
    }
  }
  return out;
}

const makeScale = (x, y, z) => [x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0, 0, 0, 0, 1];

/** crowdview.js stretchedInverses, its THREE.Matrix4 calls written out. */
function stretchedInverses(templateFrames, ownFrames, headScale) {
  const length = (frame) => (frame.end ? Math.hypot(...frame.end.map((value, axis) => value - frame.origin[axis])) : 0);
  return rig.BONES.map((_, bone) => {
    const inverse = invert(rig.frameMatrix(templateFrames[bone]));
    const from = length(templateFrames[bone]);
    const along = from > 1e-6 ? length(ownFrames[bone]) / from : 1;
    const scale = bone === rig.BONE.head ? makeScale(headScale, headScale, headScale) : makeScale(1, along, 1);
    return multiply(scale, inverse);
  });
}

// ---- A recorded fight's particles (HRPL v2, as the C# reader has them) ----------------------------------------------------------------

function readReplay(name) {
  const raw = gunzipSync(readFileSync(join(REPLAYS, `${name}.bytes`)));
  let at = 0;
  const u8 = () => raw.readUInt8(at++);
  const u16 = () => { const v = raw.readUInt16LE(at); at += 2; return v; };
  const u32 = () => { const v = raw.readUInt32LE(at); at += 4; return v; };
  const i16 = () => { const v = raw.readInt16LE(at); at += 2; return v; };
  const i32 = () => { const v = raw.readInt32LE(at); at += 4; return v; };
  const f32r = () => { const v = raw.readFloatLE(at); at += 4; return v; };
  const str = () => { const n = u8(); const s = raw.toString('utf8', at, at + n); at += n; return s; };
  if (raw.toString('latin1', 0, 4) !== 'HRPL') throw new Error(`${name}: not HRPL`);
  at = 4;
  const version = u16();
  // (v6, slice G6: a SHIELDS table after the weapons, 22 ARMS channels a man; the particles and the body blocks are as before)
  // (v8, slice G5c: an EXPR block of 15 bytes a man drawn in full at the end of each frame; skipped below)
  if (version < 2 || version > 12) throw new Error(`${name}: HRPL v${version}, this reads v2 to v12 (v12: an IMPACT block after the string table, past the frames)`);
  u16();
  f32r();
  u16();
  const frames = u32();
  const quantum = f32r();
  str();
  str();
  at += 4 + 4 + 1 + 4 + 4 + 4;
  const features = u16();
  at += features * (1 + 12 + 12 + 4 + 4);
  if (version >= 5) str();
  const weapons = u8();
  for (let i = 0; i < weapons; i += 1) { str(); at += 12; }
  if (version >= 6) { const shields = u8(); for (let i = 0; i < shields; i += 1) { str(); at += 4; } }
  const count = u16();
  const channels = [];
  let exprMen = 0;
  for (let i = 0; i < count; i += 1) {
    str(); str(); u8();
    at += 6 * 4 + 9 * 4;
    let horse = 0;
    if (u8()) {
      at += 4 + 4;
      const capsules = u8();
      const legs = u8();
      at += capsules * 4;
      horse = capsules * 6 + legs * 9 + (version >= 4 ? 16 : 0);
    }
    at += 1 + 2 + (2 + 2 + 10 + 36) * 8;
    // (v3's BASE block, slice G3: u8 present, then 28 scalars and 1950 ring values, doubles)
    if (version >= 3 && u8()) { at += (28 + 1950) * 8; exprMen += 1; }
    // (v4's HORSE block, slice G7)
    if (version >= 4 && horse) { at += 2; str(); str(); str(); at += 1 + 1 + 4; }
    // (v7, G4-W0: the OUTFIT block, dressrecord.mjs; none of the body's)
    if (version >= 7) at = skipDress(raw, at);
    if (version >= 9) at = skipFace(raw, at); // FACE (v9, G5a: facerecord.mjs)
    // (v10, slice G7b: the TACK block of a man who rides, horsetackrecord.mjs)
    if (version >= 10 && horse) at = skipTack(raw, at);
    if (version >= 11) at = skipCrowd(raw, at); // CROWD (v11, G9a: bodyrecord.mjs)
    // (v6, slice G6: 22 ARMS channels a man)
    channels.push(45 + 6 + 6 + 3 + horse + (version >= 6 ? 22 : 0));
  }
  // Each frame's particles of each fighter, as the reader's floats: the absolute integer times the float32 quantum, in float32.
  const q = Math.fround(quantum);
  const state = channels.map((n) => new Int32Array(n));
  const particles = [];
  for (let frame = 0; frame < frames; frame += 1) {
    const row = [];
    for (let f = 0; f < count; f += 1) {
      at += 11;
      for (let c = 0; c < channels[f]; c += 1) state[f][c] = frame === 0 ? i32() : state[f][c] + i16();
      row.push(Array.from({ length: 15 }, (_, p) => [0, 1, 2].map((axis) => Math.fround(Math.fround(state[f][p * 3 + axis]) * q))));
    }
    particles.push(row);
    if (version >= 8) at += exprMen * 15;
  }
  return { frames, count, particles };
}

// ---- The skin --------------------------------------------------------------------------------------------------------------

/** The skin of a built loft: its 'skin' points, and the triangles all of whose corners are skin, renumbered. */
function skinOf(built) {
  const count = built.positions.length / 3;
  const to = new Int32Array(count).fill(-1);
  let next = 0;
  for (let vertex = 0; vertex < count; vertex += 1) if (built.regions[vertex] === 'skin') to[vertex] = next++;
  const pick = (array, width) => {
    const out = new array.constructor(next * width);
    for (let vertex = 0; vertex < count; vertex += 1) if (to[vertex] >= 0) for (let k = 0; k < width; k += 1) out[to[vertex] * width + k] = array[vertex * width + k];
    return out;
  };
  const indices = [];
  for (let corner = 0; corner < built.indices.length; corner += 3) {
    const [a, b, c] = [to[built.indices[corner]], to[built.indices[corner + 1]], to[built.indices[corner + 2]]];
    if (a >= 0 && b >= 0 && c >= 0) indices.push(a, b, c);
  }
  return { positions: pick(built.positions, 3), normals: pick(built.normals, 3), skinIndex: pick(built.skinIndex, 4), skinWeight: pick(built.skinWeight, 4), indices: Uint32Array.from(indices), vertices: next };
}

const meshJson = (skin) => ({
  vertices: skin.vertices,
  triangles: skin.indices.length / 3,
  positions: b64(skin.positions),
  normals: b64(skin.normals),
  indices: b64(Uint16Array.from(skin.indices)),
  skinIndex: b64(Uint8Array.from(skin.skinIndex)),
  skinWeight: b64(skin.skinWeight),
});

const SEGMENT_OF = { pelvis: 'trunk', spine: 'trunk', chest: 'trunk', neck: 'head', head: 'head', lClavicle: 'trunk', rClavicle: 'trunk', lUpperArm: 'lUpperArm', rUpperArm: 'rUpperArm', lForearm: 'lForearm', rForearm: 'rForearm', lThigh: 'lThigh', rThigh: 'rThigh', lShin: 'lShank', rShin: 'rShank', lFoot: 'lShank', rFoot: 'rShank' };

/** The far body of a crowd skin (crowdview.js simplifyTemplate), the skin one colour. */
function farOf(skin, colour) {
  const colors = new Float32Array(skin.vertices * 3);
  for (let vertex = 0; vertex < skin.vertices; vertex += 1) colors.set(colour, vertex * 3);
  const template = {
    attributes: { position: { array: skin.positions }, normal: { array: skin.normals }, skinIndex: { array: skin.skinIndex }, skinWeight: { array: skin.skinWeight } },
    colors,
    variant: null,
    // (render.js skinParts: bare skin's segment by its strongest bone, render.js BONE_SEGMENT; never null on the skin.)
    vertexSegment: Array.from({ length: skin.vertices }, (_, vertex) => SEGMENT_OF[rig.BONES[skin.skinIndex[vertex * 4]]]),
    bodyIndex: skin.indices,
    steelIndex: new Uint32Array(0),
    bodyOutlineIndex: new Uint32Array(0),
    steelOutlineIndex: new Uint32Array(0),
  };
  const far = crowd.simplifyTemplate(template);
  return {
    colour: f32(colour),
    vertices: far.vertices,
    triangles: far.bodyIndex.length / 3,
    positions: b64(far.position),
    normals: b64(far.normal),
    indices: b64(Uint16Array.from(far.bodyIndex)),
    skinIndex: b64(Uint8Array.from(far.skinIndex)),
    skinWeight: b64(far.skinWeight),
    colors: b64(far.colors),
    clusterOf: b64(Uint16Array.from(far.clusterOf)),
  };
}

// ---- Posing --------------------------------------------------------------------------------------------------------------------

const frameDoubles = (frames) => f64s(frames.flatMap((frame) => [...frame.origin, ...frame.x, ...frame.y, ...frame.z, ...frame.end]));

/** The skin `skin` posed by `frames` with the bones' inverses `inverses`, as three.js skins: positions and unit normals (f32). */
function posed(skin, frames, inverses) {
  const matrices = frames.map((frame, bone) => Float32Array.from(multiply(rig.frameMatrix(frame), inverses[bone])));
  const positions = new Float32Array(skin.vertices * 3);
  const normals = new Float32Array(skin.vertices * 3);
  for (let vertex = 0; vertex < skin.vertices; vertex += 1) {
    const p = [skin.positions[vertex * 3], skin.positions[vertex * 3 + 1], skin.positions[vertex * 3 + 2]];
    const n = [skin.normals[vertex * 3], skin.normals[vertex * 3 + 1], skin.normals[vertex * 3 + 2]];
    const out = [0, 0, 0];
    const turned = [0, 0, 0];
    for (let slot = 0; slot < 4; slot += 1) {
      const w = skin.skinWeight[vertex * 4 + slot];
      const m = matrices[skin.skinIndex[vertex * 4 + slot]];
      for (let axis = 0; axis < 3; axis += 1) {
        out[axis] += (m[axis] * p[0] + m[4 + axis] * p[1] + m[8 + axis] * p[2] + m[12 + axis]) * w;
        turned[axis] += (w * m[axis]) * n[0] + (w * m[4 + axis]) * n[1] + (w * m[8 + axis]) * n[2];
      }
    }
    const length = Math.hypot(...turned) || 1;
    positions.set(out, vertex * 3);
    normals.set(turned.map((value) => value / length), vertex * 3);
  }
  return { positions: b64(positions), normals: b64(normals), matrices: b64(Float32Array.from(matrices.flatMap((m) => [...m]))) };
}

// ---- The cases ---------------------------------------------------------------------------------------------------------------------

const worlds = {
  duel: () => S.cases.duel('plate', 'tosei', 7),
  '2v2': () => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7),
  sarhu60: () => S.cases.scaledBattle('sarhu', 60, 1),
};

// Bodies of the recorded fights (`fight`, `fighter`), and roster men of other builds (`roster`: tools/simcases.js WARRIOR, body.js
// buildBody): the fattest (sumo, his belly hanging as an apron), a woman in a corset (ladyAshford), a big boxer in gloves, a gloved
// woman (muayThai), the starved man (the plain loft's rib rings). `full`, `crowd`: which of the two lofts (and the far body) are kept.
const BODIES = [
  { key: 'duel/0', fight: 'duel', fighter: 0, full: true },
  { key: 'duel/1', fight: 'duel', fighter: 1, full: true },
  { key: '2v2/1', fight: '2v2', fighter: 1, full: true },
  { key: '2v2/3', fight: '2v2', fighter: 3, full: true },
  { key: 'sarhu60/0', fight: 'sarhu60', fighter: 0, full: true },
  { key: 'sarhu60/1', fight: 'sarhu60', fighter: 1, crowd: true },
  { key: 'sarhu60/59', fight: 'sarhu60', fighter: 59, crowd: true },
  { key: 'sumo', roster: 'sumo', full: true, crowd: true },
  { key: 'ladyAshford', roster: 'ladyAshford', full: true, crowd: true },
  { key: 'boxer', roster: 'boxer', full: true },
  { key: 'muayThai', roster: 'muayThai', full: true },
  { key: 'starved', roster: 'starved', full: true, crowd: true },
];

// The poses: a body (`body`), its loft (`mesh`: full or crowd), posed by fighter `fighter` of the recorded fight `replay` from frame 0
// to each of `frames`, every frame (rig.js coherentFrames carries each bone's twist over from the frame before). The 2v2's plate man
// and tosei samurai have the duel's bodies (the same roster men). Roster bodies are posed by the duel's knight's particles.
const POSES = [
  { body: 'duel/0', mesh: 'full', replay: 'duel', fighter: 0, frames: [0, 150, 420] },
  { body: 'duel/1', mesh: 'full', replay: 'duel', fighter: 1, frames: [0, 150, 420] },
  { body: 'duel/0', mesh: 'full', replay: '2v2', fighter: 0, frames: [300] },
  { body: '2v2/1', mesh: 'full', replay: '2v2', fighter: 1, frames: [300] },
  { body: 'duel/1', mesh: 'full', replay: '2v2', fighter: 2, frames: [300] },
  { body: '2v2/3', mesh: 'full', replay: '2v2', fighter: 3, frames: [300] },
  { body: 'sarhu60/0', mesh: 'full', replay: 'sarhu60', fighter: 0, frames: [420] },
  { body: 'sarhu60/1', mesh: 'crowd', replay: 'sarhu60', fighter: 1, frames: [420] },
  { body: 'sarhu60/59', mesh: 'crowd', replay: 'sarhu60', fighter: 59, frames: [420] },
  { body: 'sumo', mesh: 'full', replay: 'duel', fighter: 0, frames: [150] },
  { body: 'ladyAshford', mesh: 'crowd', replay: 'duel', fighter: 0, frames: [150] },
];

// A crowd man drawn on another man's body: sarhu60's man 59 on sumo's crowd body, his bones' inverses stretched (crowdview.js
// stretchedInverses), as a man of the same shape key would be. (Sarhu's own sixty men are sixty shapes: each his own template.)
const STRETCHED = [{ body: 'sarhu60/59', template: 'sumo', replay: 'sarhu60', fighter: 59, frames: [420] }];

function make() {
  const built = new Map();
  const fightWorlds = {};
  const bodies = [];
  for (const spec of BODIES) {
    let body;
    let template;
    if (spec.fight) {
      fightWorlds[spec.fight] ??= worlds[spec.fight]();
      const world = fightWorlds[spec.fight];
      body = world.fighters[spec.fighter].body;
      template = crowdTemplates(R, world.fighters)[spec.fighter];
    } else {
      body = buildBody(structuredClone(S.cases.WARRIOR.get(spec.roster)));
      template = 0;
    }
    const skinHex = skinTones.lookSkinHex(body.inputs.look);
    const colour = [((skinHex >> 16) & 255) / 255, ((skinHex >> 8) & 255) / 255, (skinHex & 255) / 255];
    const record = bodyRecord(R, body);
    const entry = {
      key: spec.key,
      source: spec.fight ? `${spec.fight} fighter ${spec.fighter} (${body.inputs.name})` : `roster ${spec.roster} (${body.inputs.name})`,
      // (`segments` flat, four a segment: JsonUtility reads no arrays of arrays.)
      record: { flags: record.flags, template, breastplate: record.breastplate.map(f64), heightM: f64(record.heightM), neckIndex: f64(record.neckIndex), lengths: record.lengths.map(f64), segments: record.segments.flat().map(f64) },
    };
    const full = L.buildLoftBody(body);
    entry.bindPoints = f64s(rig.bindPoints(body).flat());
    entry.bindFrames = frameDoubles(full.bindFrames);
    const kept = { body, bindFrames: full.bindFrames };
    if (spec.full) {
      kept.full = skinOf(full);
      entry.full = meshJson(kept.full);
    }
    if (spec.crowd) {
      kept.crowd = skinOf(L.buildLoftBody(body, { lowDetail: true }));
      entry.crowd = meshJson(kept.crowd);
      entry.far = farOf(kept.crowd, colour);
    }
    built.set(spec.key, kept);
    bodies.push(entry);
  }
  const replays = {};
  const poses = [];
  const pose = (spec, skinOfBody, inverses, body) => {
    replays[spec.replay] ??= readReplay(spec.replay);
    const { particles } = replays[spec.replay];
    const last = Math.max(...spec.frames);
    let previous = null;
    const out = [];
    for (let frame = 0; frame <= last; frame += 1) {
      const frames = rig.coherentFrames(rig.boneFrames(particles[frame][spec.fighter], body), previous);
      previous = frames;
      if (!spec.frames.includes(frame)) continue;
      out.push({ frame, particles: f64s(particles[frame][spec.fighter].flat()), bones: frameDoubles(frames), ...posed(skinOfBody, frames, inverses) });
    }
    return out;
  };
  for (const spec of POSES) {
    const kept = built.get(spec.body);
    const inverses = kept.bindFrames.map((frame) => invert(rig.frameMatrix(frame)));
    poses.push({ body: spec.body, mesh: spec.mesh, replay: spec.replay, fighter: spec.fighter, frames: pose(spec, kept[spec.mesh], inverses, kept.body) });
  }
  const stretched = [];
  for (const spec of STRETCHED) {
    const own = built.get(spec.body);
    const template = built.get(spec.template);
    const inverses = stretchedInverses(template.bindFrames, rig.boneFrames(rig.bindPoints(own.body), own.body), own.body.lengths.headRadius / template.body.lengths.headRadius);
    stretched.push({ body: spec.body, template: spec.template, replay: spec.replay, fighter: spec.fighter, inverses: f64s(inverses.flat()), frames: pose(spec, template.crowd, inverses, own.body) });
  }
  const json = { version: 1, source: 'unity/Tools~/golden/loftbody.mjs', bodies, poses, stretched };
  return `${JSON.stringify(json, null, 1)}\n`;
}

// (The skin colour the replay records: replay.mjs fighterInfo, skintones.js lookSkinHex of the look.)
const skinTones = await load('src/skintones.js');
const text = make();
if (process.argv.includes('--check')) {
  // (Ignoring line endings: the repo checks out CRLF on Windows, as genfile.mjs does.)
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text.replace(/\r\n/g, '\n');
  console.log(`loftbody.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`loftbody.json: ${text.length} bytes, ${BODIES.length} bodies, ${POSES.length + STRETCHED.length} poses`);
