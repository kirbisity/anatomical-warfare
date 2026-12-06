// The golden of slice G7 (the horses, unity/Assets/Hacs/Viewer/Horse): the JS horse as the page draws it, on the horses of the `mounted` pilot
// fight and one of each breed, at bind pose and posed. Node 22, no change to src/.
//
//   node unity/Tools~/golden/horses.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/horses.json
//   node unity/Tools~/golden/horses.mjs --check   builds it again and compares it with the file, ignoring line endings (exit 1 if it differs)
//
// What is run (all the source's own functions unless it says so):
//   - src/horsemesh.js horseCoat, on every coat type and seeds 1..12; buildHorseModel(spec with `base`) of every horse below: its `rig`
//     (neck pivot, poll, the pieces' lengths) and its coat; HORSE_BUILD's rows are not asserted (the model's own use of them is: coat, rig);
//   - src/horsebase.js horseBaseMesh, horseBaseFit: the model's surfaces (bodyFn, neckFn, headFn at a grid of places), its landmarks;
//   - src/physics/mounted.js poseHorse (the synthetic stances' legs, bob, pitch, rock), src/pose.js twoBoneIK and vec;
//   - the user's horse as the view builds it (horseview.js buildBaseHorse: positions, uvs, triangles, skin, normals, bone inverses;
//     baseHorseColours) and poses it (updateHorseView, updateBaseHorse, layHorsePart, baseHorseFrame): horseview.js loads three.js as a global
//     (it is not in Node), so those functions are written out here from the source line by line, and three's arithmetic as three.js r128 has it:
//     Matrix4.invert / multiplyMatrices / makeScale / makeBasis / compose / applyMatrix4, Quaternion.setFromEuler (XYZ, YXZ) and
//     setFromRotationMatrix, Vector3.normalize (times 1 / length), computeVertexNormals (float32 accumulation), Skeleton.update (float32 skin matrices),
//     skinning_vertex and skinnormal_vertex (doubles from the float32 inputs). horseSeed and horseCaparison (horseview.js, unexported) likewise.
// The poses: synthetic stances (a stand, the four paces, a horse falling, a lame leg, a horse in reverse, a banked turn: legs from
// the source's poseHorse, exact doubles) and the recorded `mounted` fight's frames (HRPL v3 as the C# reader has them: the file's integers
// times the float32 quantum, in float32; the withers and gallop as the file's float32).
// Buffers are base64 of little-endian typed arrays; a double the C# must hit exactly is "<text> <bits>" (golden/run.mjs f64).

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { f64, load, root } from './run.mjs';
import { POSE_QUANTUM } from '../horserecord.mjs';
import { skipDress } from '../dressrecord.mjs';
import { skipTack } from '../horsetackrecord.mjs';
import { skipCrowd } from '../bodyrecord.mjs';
import { skipFace } from '../facerecord.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'horses.json');
const REPLAYS = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Replays');

const hm = await load('src/horsemesh.js');
const hb = await load('src/horsebase.js');
const mounted = await load('src/physics/mounted.js');
const posejs = await load('src/pose.js');
const { HORSES } = await load('src/horses.js');
const { vec, twoBoneIK } = posejs;
const { HORSE_SHAPE, poseHorse } = mounted;

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f32 = (values) => b64(Float32Array.from(values));
const f64s = (values) => b64(Float64Array.from(values));
const fr = Math.fround;

// ---- three.js (r128) arithmetic, column-major 16 numbers -----------------------------------------------------------------------------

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
const makeTranslation = (x, y, z) => [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, x, y, z, 1];
const makeBasis = (x, y, z) => [x[0], x[1], x[2], 0, y[0], y[1], y[2], 0, z[0], z[1], z[2], 0, 0, 0, 0, 1];

/** Vector3.normalize: divideScalar(length || 1) = multiplyScalar(1 / length). */
function normalize(v) {
  const length = Math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]) || 1;
  const s = 1 / length;
  return [v[0] * s, v[1] * s, v[2] * s];
}

const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];

function quaternionOfEuler(x, y, z, order) {
  const c1 = Math.cos(x / 2);
  const c2 = Math.cos(y / 2);
  const c3 = Math.cos(z / 2);
  const s1 = Math.sin(x / 2);
  const s2 = Math.sin(y / 2);
  const s3 = Math.sin(z / 2);
  if (order === 'XYZ') return [s1 * c2 * c3 + c1 * s2 * s3, c1 * s2 * c3 - s1 * c2 * s3, c1 * c2 * s3 + s1 * s2 * c3, c1 * c2 * c3 - s1 * s2 * s3];
  if (order === 'YXZ') return [s1 * c2 * c3 + c1 * s2 * s3, c1 * s2 * c3 - s1 * c2 * s3, c1 * c2 * s3 - s1 * s2 * c3, c1 * c2 * c3 + s1 * s2 * s3];
  throw new Error(`no order ${order}`);
}

function quaternionOfMatrix(te) {
  const [m11, m12, m13, m21, m22, m23, m31, m32, m33] = [te[0], te[4], te[8], te[1], te[5], te[9], te[2], te[6], te[10]];
  const trace = m11 + m22 + m33;
  if (trace > 0) {
    const s = 0.5 / Math.sqrt(trace + 1.0);
    return [(m32 - m23) * s, (m13 - m31) * s, (m21 - m12) * s, 0.25 / s];
  }
  if (m11 > m22 && m11 > m33) {
    const s = 2.0 * Math.sqrt(1.0 + m11 - m22 - m33);
    return [0.25 * s, (m12 + m21) / s, (m13 + m31) / s, (m32 - m23) / s];
  }
  if (m22 > m33) {
    const s = 2.0 * Math.sqrt(1.0 + m22 - m11 - m33);
    return [(m12 + m21) / s, 0.25 * s, (m23 + m32) / s, (m13 - m31) / s];
  }
  const s = 2.0 * Math.sqrt(1.0 + m33 - m11 - m22);
  return [(m13 + m31) / s, (m23 + m32) / s, 0.25 * s, (m21 - m12) / s];
}

function compose(position, [x, y, z, w]) {
  const x2 = x + x;
  const y2 = y + y;
  const z2 = z + z;
  const xx = x * x2;
  const xy = x * y2;
  const xz = x * z2;
  const yy = y * y2;
  const yz = y * z2;
  const zz = z * z2;
  const wx = w * x2;
  const wy = w * y2;
  const wz = w * z2;
  return [1 - (yy + zz), xy + wz, xz - wy, 0, xy - wz, 1 - (xx + zz), yz + wx, 0, xz + wy, yz - wx, 1 - (xx + yy), 0, position[0], position[1], position[2], 1];
}

/** A node's world matrix: its parent's world times its local (compose of position and the quaternion of its Euler). */
const node = (parentWorld, position, [x, y, z], order = 'XYZ') => {
  const local = compose(position, quaternionOfEuler(x, y, z, order));
  return parentWorld ? multiply(parentWorld, local) : local;
};

const applyMatrix4 = (p, e) => {
  const w = 1 / (e[3] * p[0] + e[7] * p[1] + e[11] * p[2] + e[15]);
  return [(e[0] * p[0] + e[4] * p[1] + e[8] * p[2] + e[12]) * w, (e[1] * p[0] + e[5] * p[1] + e[9] * p[2] + e[13]) * w, (e[2] * p[0] + e[6] * p[1] + e[10] * p[2] + e[14]) * w];
};

// ---- horseview.js, written out ---------------------------------------------------------------------------------------------------------

const VARIETY = 12;

/** horseview.js horseSeed. */
function horseSeed(horse) {
  let hash = (horse.id ?? 0) * 7 + 3;
  for (const char of `${horse.breed}${horse.coat}`) hash = (hash * 31 + char.charCodeAt(0)) >>> 0;
  return 1 + (hash % VARIETY);
}

/** horseview.js horseCaparison. */
function horseCaparison(horse, seed) {
  if (horse.caparison !== undefined) return Boolean(horse.caparison);
  return (horse.breed === 'destrier' || horse.breed === 'warhorse') && (horse.barding ?? 'bare') === 'bare' && seed % 2 === 0;
}

const hexRgb = (hex) => parseInt(hex.replace('#', ''), 16);

/** horseview.js baseHorseFrame: the matrix of a frame from `from` to `to` (y along it, x towards `forward`). */
function baseHorseFrame(from, to, forward) {
  const y = normalize([to[0] - from[0], to[1] - from[1], to[2] - from[2]]);
  let x = [forward[0], forward[1], forward[2]];
  const d = -(x[0] * y[0] + x[1] * y[1] + x[2] * y[2]);
  x = [x[0] + y[0] * d, x[1] + y[1] * d, x[2] + y[2] * d];
  x = normalize(x);
  const z = cross(x, y);
  const m = makeBasis(x, y, z);
  m[12] = from[0];
  m[13] = from[1];
  m[14] = from[2];
  return m;
}

/** horseview.js baseHorseColours. */
function baseHorseColours(mesh, fit, coat) {
  const { points, weights, parts, joints } = mesh;
  const count = points.length / 3;
  const colours = new Float32Array(count * 3);
  const smooth = (t) => {
    const c = Math.max(0, Math.min(1, t));
    return c * c * (3 - 2 * c);
  };
  const mix = (a, b, t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];
  const legKeys = ['lFore', 'rFore', 'lHind', 'rHind'];
  const white = [0.93, 0.91, 0.86];
  const horn = [0.72, 0.66, 0.58];
  const headAxis = [fit.muzzle[0] - fit.poll[0], fit.muzzle[1] - fit.poll[1]];
  const headSquared = headAxis[0] * headAxis[0] + headAxis[1] * headAxis[1] || 1;
  for (let v = 0; v < count; v += 1) {
    const [x, y] = [points[v * 3], points[v * 3 + 1]];
    const part = parts[weights[v * 3]];
    let colour = coat.body;
    if (part === 'body' && mesh.dock[v]) colour = coat.mane;
    else if (part === 'body') {
      const top = fit.bodyFn(x, Math.PI / 2)[1];
      const bottom = fit.bodyFn(x, -Math.PI / 2)[1];
      const down = ((top + bottom) / 2 - y) / ((top - bottom) / 2);
      colour = mix(colour, coat.belly, smooth(down * 1.4 - 0.3));
    } else if (part === 'head') {
      const along = ((x - fit.poll[0]) * headAxis[0] + (y - fit.poll[1]) * headAxis[1]) / headSquared;
      if (coat.type === 'bay' || coat.type === 'dun') colour = mix(colour, coat.points, smooth((along - 0.33) / 0.54) * 0.4);
      colour = mix(colour, coat.muzzle, smooth((along - 0.77) / 0.14));
    } else if (part !== 'neck') {
      const key = part.split('.')[0];
      const root = joints[key].root[1];
      const global = Math.max(0, Math.min(1, (root - y) / root));
      const sock = coat.socks[legKeys.indexOf(key)];
      if (coat.type !== 'chestnut') colour = mix(colour, coat.points, smooth((global - 0.3) / 0.2) * (coat.type === 'grey' ? 0.5 : 1));
      if (sock && global > (sock === 3 ? 0.58 : 0.82)) colour = white;
      if (global > 0.94) colour = sock ? horn : coat.hoof;
    }
    colours.set(colour, v * 3);
  }
  return colours;
}

/** three.js BufferGeometry.computeVertexNormals on an indexed geometry (float32 accumulation, then normalised). */
function computeVertexNormals(positions, index) {
  const normals = new Float32Array(positions.length);
  for (let i = 0; i < index.length; i += 3) {
    const [a, b, c] = [index[i], index[i + 1], index[i + 2]];
    const pA = [positions[a * 3], positions[a * 3 + 1], positions[a * 3 + 2]];
    const pB = [positions[b * 3], positions[b * 3 + 1], positions[b * 3 + 2]];
    const pC = [positions[c * 3], positions[c * 3 + 1], positions[c * 3 + 2]];
    const cb = [pC[0] - pB[0], pC[1] - pB[1], pC[2] - pB[2]];
    const ab = [pA[0] - pB[0], pA[1] - pB[1], pA[2] - pB[2]];
    const n = cross(cb, ab);
    for (const v of [a, b, c]) for (let k = 0; k < 3; k += 1) normals[v * 3 + k] = normals[v * 3 + k] + n[k];
  }
  for (let v = 0; v < normals.length / 3; v += 1) {
    const n = normalize([normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]]);
    normals.set(n, v * 3);
  }
  return normals;
}

/** horseview.js buildBaseHorse: what the skinned mesh is made of, at withers `W` for `rig` (horsemesh.js buildHorseModel). */
function buildBase(rig, W) {
  const mesh = hb.horseBaseMesh();
  const fit = hb.horseBaseFit();
  const count = mesh.points.length / 3;
  const positions = new Float32Array(count * 3);
  const tip = mesh.joints.dock[1];
  for (let vertex = 0; vertex < count; vertex += 1) {
    const fold = mesh.tail[vertex];
    for (let axis = 0; axis < 3; axis += 1) positions[vertex * 3 + axis] = (mesh.points[vertex * 3 + axis] * (1 - fold) + tip[axis] * fold) * W;
  }
  const skinIndex = new Uint16Array(count * 4);
  const skinWeight = new Float32Array(count * 4);
  for (let vertex = 0; vertex < count; vertex += 1) {
    const first = mesh.weights[vertex * 3 + 2] / 255;
    skinIndex[vertex * 4] = mesh.weights[vertex * 3];
    skinIndex[vertex * 4 + 1] = mesh.weights[vertex * 3 + 1];
    skinWeight[vertex * 4] = first;
    skinWeight[vertex * 4 + 1] = 1 - first;
  }
  const colours = baseHorseColours(mesh, fit, rig.coat);
  const normals = computeVertexNormals(positions, mesh.triangles);
  const joints = mesh.joints;
  const at = (point) => point.map((value) => value * W);
  const lengths = rig.lengths;
  const inverses = [new Array(16).fill(0).map((_, i) => (i % 5 === 0 ? 1 : 0))];
  inverses.push(invert(makeTranslation(...rig.neckPivot)));
  inverses.push(invert(makeTranslation(rig.neckPivot[0] + rig.poll[0], rig.neckPivot[1] + rig.poll[1], rig.neckPivot[2] + rig.poll[2])));
  for (const key of ['lFore', 'rFore', 'lHind', 'rHind']) {
    const j = joints[key];
    const pieces = [[j.root, j.knee, lengths.upper], [j.knee, j.fetlock, lengths.cannon], [j.fetlock, j.hoof, lengths.pastern + lengths.hoof]];
    for (const [from, to, length] of pieces) {
      const frame = baseHorseFrame(at(from), at(to), [1, 0, 0]);
      const modelled = vec.length(vec.sub(at(to), at(from))) || 1e-6;
      inverses.push(multiply(makeScale(1, length / modelled, 1), invert(frame)));
    }
  }
  const roots = Object.fromEntries(['lFore', 'rFore', 'lHind', 'rHind'].map((key) => [key, at(joints[key].root)]));
  return { mesh, positions, normals, colours, skinIndex, skinWeight, inverses, roots, upper: lengths.upper };
}

/** horseview.js layHorsePart's matrix: a piece from `from` to `to`, its x towards `forward`. */
function layHorsePart(from, to, forward) {
  let y = normalize([to[0] - from[0], to[1] - from[1], to[2] - from[2]]);
  let x = [forward[0], forward[1], forward[2]];
  const d = -(x[0] * y[0] + x[1] * y[1] + x[2] * y[2]);
  x = [x[0] + y[0] * d, x[1] + y[1] * d, x[2] + y[2] * d];
  if (x[0] * x[0] + x[1] * x[1] + x[2] * x[2] < 1e-6) {
    x = [0, 0, 1];
    const e = -y[2];
    x = [x[0] + y[0] * e, x[1] + y[1] * e, x[2] + y[2] * e];
  }
  x = normalize(x);
  const z = cross(x, y);
  return compose(from, quaternionOfMatrix(makeBasis(x, y, z)));
}

const LEGS = ['lFore', 'rFore', 'lHind', 'rHind'];
const horseDown = [0, -1, 0];

/**
 * horseview.js updateHorseView and updateBaseHorse, the hide's part: the bones' world matrices (15, each 16) of a horse in state `s`
 * (at, yaw, speed, stride, up, roll, fall, bank, bob, pitch, rock, sunk, dead, lame (a leg's key), id, time, gallop, withers) with the physics' `legs`
 * ({ key: { root, knee, hoof } }), for the rig `rig`.
 */
function poseBones(rig, s, legs, base) {
  const W = s.withers;
  const up = s.up;
  const speed = Math.abs(s.speed);
  const pace = Math.min(1, speed / (s.gallop ?? 10));
  const cycle = s.stride;
  const fall = s.fall ?? 0;
  const moving = up ? Math.min(1, speed / 1.5) : 0;
  const nod = Math.sin(cycle * Math.PI * 2 * (speed > 2.4 && speed < 4.6 ? 2 : 1) + 0.6) * moving;
  const idle = Math.sin(s.time * 0.7 + (s.id ?? 0)) * 0.025 * (1 - moving);
  const pivot = 0.76 * W;
  const group = node(null, [s.at[0], (s.bob ?? 0) - (s.sunk ?? 0), s.at[1]], [s.bank ?? 0, s.yaw, 0], 'YXZ');
  const body = node(group, [0, 0.76 * W - fall * (0.76 * W - 0.21 * W), 0], [(s.roll ?? 0) + (s.rock ?? 0), 0, s.pitch ?? 0]);
  const frame = node(body, [0, -pivot, 0], [0, 0, 0]);
  const pitchAmp = speed < 2.4 ? 0.07 : speed < 4.6 ? 0.025 : 0.06;
  const neckZ = -0.22 * pace - pitchAmp * nod * 0.6 + idle - fall * 0.5 + (s.dead ? -0.1 * fall : 0);
  const neckY = up ? Math.sin(cycle * Math.PI * 2) * 0.05 * moving : 0;
  const neck = node(frame, rig.neckPivot, [0, neckY, neckZ]);
  const head = node(neck, rig.poll, [0, 0, 0.12 * pace + pitchAmp * nod * 0.9 - idle * 0.6 - fall * 0.1]);
  const forward = [Math.cos(s.yaw), 0, -Math.sin(s.yaw)];
  const back = [-forward[0], 0, -forward[2]];
  const lengths = rig.lengths;
  const holders = {};
  const kneesAt = {};
  for (const key of LEGS) {
    const leg = legs[key];
    const root = leg.root;
    let knee = leg.knee;
    let hoof = leg.hoof;
    if (key === s.lame) {
      const swing = Math.sin(s.time * 3.1) * 0.03 * W;
      hoof = [root[0] + swing, root[1] - 0.26 * W, root[2]];
      const mid = [(root[0] + hoof[0]) / 2, (root[1] + hoof[1]) / 2, (root[2] + hoof[2]) / 2];
      knee = twoBoneIK(root, hoof, HORSE_SHAPE.upperLeg * W, HORSE_SHAPE.lowerLeg * W, vec.sub(leg.knee, mid));
    }
    const lifted = key === s.lame ? 1 : Math.min(1, Math.max(0, (hoof[1] - 0.04 * W) / (0.05 * W)));
    const sole = [hoof[0], Math.max(0, hoof[1] - 0.03 * W), hoof[2]];
    const hoofHeight = lengths.hoof;
    let coronet = [sole[0], sole[1] + hoofHeight, sole[2]];
    coronet = vec.lerp(coronet, knee, 0.12 * lifted);
    let fetlock = twoBoneIK(knee, coronet, lengths.cannon, lengths.pastern, back);
    const axisDown = vec.normalize(vec.lerp(horseDown, vec.normalize(vec.sub(coronet, fetlock)), lifted));
    coronet = vec.sub(sole, vec.scale(axisDown, hoofHeight));
    if (lifted < 0.01) coronet = [sole[0], sole[1] + hoofHeight, sole[2]];
    fetlock = twoBoneIK(knee, coronet, lengths.cannon, lengths.pastern, back);
    const lower = vec.add(knee, vec.scale(vec.normalize(vec.sub(fetlock, knee)), lengths.cannon));
    holders[key] = { upper: layHorsePart(root, knee, forward), cannon: layHorsePart(knee, lower, forward), pastern: layHorsePart(fetlock, coronet, forward) };
    kneesAt[key] = knee;
  }
  const bones = [frame, neck, head];
  const e = frame;
  const baseForward = normalize([e[0], e[1], e[2]]);
  LEGS.forEach((key) => {
    const h = holders[key];
    const knee = [h.cannon[12], h.cannon[13], h.cannon[14]];
    const root = applyMatrix4(base.roots[key], frame);
    const upper = multiply(baseHorseFrame(root, knee, baseForward), makeScale(1, Math.sqrt((root[0] - knee[0]) ** 2 + (root[1] - knee[1]) ** 2 + (root[2] - knee[2]) ** 2) / base.upper, 1));
    bones.push(upper, h.cannon, h.pastern);
  });
  return { bones, knees: LEGS.map((key) => kneesAt[key]) };
}

/** Skeleton.update's float32 skin matrices, and the skin posed (skinning_vertex, skinnormal_vertex). */
function posed(base, bones) {
  const matrices = bones.map((bone, i) => Float32Array.from(multiply(bone, base.inverses[i])));
  const count = base.positions.length / 3;
  const positions = new Float32Array(count * 3);
  const normals = new Float32Array(count * 3);
  for (let vertex = 0; vertex < count; vertex += 1) {
    const p = [base.positions[vertex * 3], base.positions[vertex * 3 + 1], base.positions[vertex * 3 + 2]];
    const n = [base.normals[vertex * 3], base.normals[vertex * 3 + 1], base.normals[vertex * 3 + 2]];
    const out = [0, 0, 0];
    const turned = [0, 0, 0];
    for (let slot = 0; slot < 4; slot += 1) {
      const w = base.skinWeight[vertex * 4 + slot];
      const m = matrices[base.skinIndex[vertex * 4 + slot]];
      for (let axis = 0; axis < 3; axis += 1) {
        out[axis] += (m[axis] * p[0] + m[4 + axis] * p[1] + m[8 + axis] * p[2] + m[12 + axis]) * w;
        turned[axis] += (w * m[axis]) * n[0] + (w * m[4 + axis]) * n[1] + (w * m[8 + axis]) * n[2];
      }
    }
    const length = Math.hypot(...turned) || 1;
    positions.set(out, vertex * 3);
    normals.set(turned.map((value) => value / length), vertex * 3);
  }
  return { positions, normals, matrices };
}

// ---- A recorded fight (HRPL v4, as the C# reader has it) ----------------------------------------------------------------------------------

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
  if (version < 5 || version > 12) throw new Error(`${name}: HRPL v${version}, this reads v5 to v12 (v12: an IMPACT block after the string table, past the frames)`);
  u16();
  f32r();
  u16();
  const frames = u32();
  const quantum = fr(f32r());
  str();
  str();
  at += 4 + 4 + 1 + 4 + 4 + 4;
  const features = u16();
  at += features * (1 + 12 + 12 + 4 + 4);
  if (version >= 5) str();
  const weapons = u8();
  for (let i = 0; i < weapons; i += 1) { str(); at += 12; }
  if (version >= 6) { const shields = u8(); for (let i = 0; i < shields; i += 1) { str(); at += 4; } } // (v6, G6: the SHIELDS table)
  const count = u16();
  const fighters = [];
  let exprMen = 0;
  for (let i = 0; i < count; i += 1) {
    str(); str(); u8();
    at += 6 * 4 + 9 * 4;
    const f = { horse: null, channels: 45 + 6 + 6 + 3 + (version >= 6 ? 22 : 0) }; // (v6: the 22 ARMS channels, after the horse's)
    if (u8()) {
      at += 4;
      const withers = f32r();
      const capsules = u8();
      const legs = u8();
      at += capsules * 4;
      f.horse = { withers, capsules, legs, points: capsules * 6 + legs * 9 };
      f.channels += f.horse.points + 16;
    }
    at += 1 + 2 + (2 + 2 + 10 + 36) * 8;
    if (u8()) { at += (28 + 1950) * 8; exprMen += 1; } // BASE (v3); (v8, G5c: a man with one has an EXPR record of 15 bytes in each frame, skipped below)
    if (f.horse) {
      f.horse.id = u16();
      f.horse.breed = str();
      f.horse.barding = str();
      f.horse.coat = str();
      f.horse.caparison = u8();
      f.horse.robot = u8();
      f.horse.gallop = f32r();
    }
    if (version >= 7) at = skipDress(raw, at); // OUTFIT (v7, G4-W0: dressrecord.mjs)
    if (version >= 9) at = skipFace(raw, at); // FACE (v9, G5a: facerecord.mjs)
    if (version >= 10 && f.horse) at = skipTack(raw, at); // TACK (v10, G7b: horsetackrecord.mjs)
    if (version >= 11) at = skipCrowd(raw, at); // CROWD (v11, G9a: bodyrecord.mjs)
    fighters.push(f);
  }
  const state = fighters.map((f) => new Int32Array(f.channels));
  const flags = [];
  const horses = [];
  for (let frame = 0; frame < frames; frame += 1) {
    const rowFlags = [];
    const row = [];
    for (let f = 0; f < count; f += 1) {
      rowFlags.push(raw.readUInt8(at));
      at += 11;
      for (let c = 0; c < fighters[f].channels; c += 1) state[f][c] = frame === 0 ? i32() : state[f][c] + i16();
      const h = fighters[f].horse;
      row.push(h ? { points: Array.from(state[f].subarray(60, 60 + h.points)), pose: Array.from(state[f].subarray(60 + h.points, 60 + h.points + 16)) } : null);
    }
    flags.push(rowFlags);
    if (version >= 8) at += exprMen * 15;
    horses.push(row);
  }
  return { frames, fighters, quantum, flags, horses };
}

/** What the C# reader gives of a horse at a frame: the legs in the JS axes (the integers times the float32 quantum, in float32) and the pose floats. */
function horseOfFrame(replay, fighter, frame) {
  const info = replay.fighters[fighter].horse;
  const record = replay.horses[frame][fighter];
  const q = replay.quantum;
  const pq = fr(POSE_QUANTUM);
  const point = (i) => fr(fr(record.points[i]) * q);
  const legs = {};
  LEGS.forEach((key, leg) => {
    const at = info.capsules * 6 + leg * 9;
    legs[key] = { root: [point(at), point(at + 1), point(at + 2)], knee: [point(at + 3), point(at + 4), point(at + 5)], hoof: [point(at + 6), point(at + 7), point(at + 8)] };
  });
  const p = record.pose.map((value, k) => (k < 13 ? fr(fr(value) * pq) : value));
  const lame = Math.round(p[13]) - 1;
  return {
    legs,
    state: {
      at: [p[0], p[1]], yaw: Math.atan2(p[3], p[2]), speed: p[4], stride: p[5], roll: p[6], fall: p[7], bank: p[8], bob: p[9], pitch: p[10], rock: p[11], sunk: p[12],
      up: (replay.flags[frame][fighter] & 128) === 0, dead: p[14] > 0.5, lame: lame >= 0 ? LEGS[lame] : null, id: info.id, time: frame / 60, gallop: info.gallop, withers: info.withers,
    },
  };
}

// ---- The cases -----------------------------------------------------------------------------------------------------------------------

const specOf = (horse, seed, withers) => ({ breed: horse.breed, barding: horse.barding, style: null, coat: horse.coat, seed, caparison: horseCaparison(horse, seed), detail: 'full', withers, corner: horse.corner, base: true });

// The models: the `mounted` pilot's two horses (withers as the replay holds them: float32) and the breeds, each in a coat or two (every coat type).
const REPLAY_NAME = 'mounted';
const PILOTS = [
  { key: 'mounted/0', fighter: 0, id: 0, breed: 'turkoman', barding: 'bare', coat: '#c8b89a', corner: 'red', withers: 1.53 },
  { key: 'mounted/1', fighter: 1, id: 1, breed: 'steppe', barding: 'bare', coat: '#8a6a42', corner: 'blue', withers: 1.3 },
];
const BREEDS = [
  { breed: 'destrier', coat: 0, id: 3 }, { breed: 'warhorse', coat: 0, id: 4 }, { breed: 'arabian', coat: 0, id: 5 }, { breed: 'arabian', coat: 1, id: 6 },
  { breed: 'turkoman', coat: 0, id: 7 }, { breed: 'steppe', coat: 2, id: 8 }, { breed: 'mingBorder', coat: 4, id: 9 }, { breed: 'manchu', coat: 1, id: 10 },
  { breed: 'japanese', coat: 2, id: 11 }, { breed: 'destrier', coat: 3, id: 12 }, { breed: 'warhorse', coat: 3, id: 13 },
];

function modelEntry(key, horse, withers) {
  const seed = horseSeed(horse);
  const spec = specOf(horse, seed, withers);
  const built = hm.buildHorseModel(spec);
  const rig = built.rig;
  const base = buildBase(rig, withers);
  const coat = rig.coat;
  const entry = {
    key, breed: horse.breed, id: horse.id, coatText: horse.coat, coatRgb: hexRgb(horse.coat), withers: f64(withers), seed, caparison: spec.caparison ? 1 : 0,
    rig: { neckPivot: rig.neckPivot.map(f64), poll: rig.poll.map(f64), lengths: [rig.lengths.upper, rig.lengths.cannon, rig.lengths.pastern, rig.lengths.hoof].map(f64) },
    coat: coatJson(coat),
    vertices: base.positions.length / 3,
    triangles: base.mesh.triangles.length / 3,
    positions: f32(base.positions), normals: f32(base.normals), colors: f32(base.colours), uvs: f32(base.mesh.uvs),
    indices: b64(Uint16Array.from(base.mesh.triangles)),
    skinIndex: b64(Uint8Array.from(base.skinIndex)), skinWeight: f32(base.skinWeight),
    inverses: f64s(base.inverses.flat()),
  };
  return { entry, rig, base, withers };
}

function coatJson(coat) {
  return { type: coat.type, body: coat.body.map(f64), points: coat.points.map(f64), mane: coat.mane.map(f64), belly: coat.belly.map(f64), muzzle: coat.muzzle.map(f64), hoof: coat.hoof.map(f64), blaze: coat.blaze, socks: coat.socks, dapple: f64(coat.dapple), stripe: coat.stripe ? 1 : 0, bars: coat.bars ? 1 : 0 };
}

/** A synthetic stance: the source's own poseHorse on a horse of breed `breed` at `speed`, in `state`, to give the legs, bob, pitch and rock. */
function stance(name, breed, speed, stride, withers, extra = {}) {
  const gallop = HORSES[breed].gallop ?? 12;
  const horse = { withers, at: [3.25, -1.5], yaw: 0.9, speed, stride, state: 'up', roll: 0, fall: 0, bank: 0, sunk: 0, capsules: [], legs: {}, shape: HORSE_SHAPE, paces: { gallop }, ...extra };
  poseHorse(horse);
  const dead = horse.state !== 'up' && Boolean(extra.dead);
  return {
    name, breed, horse,
    state: { at: horse.at, yaw: horse.yaw, speed: horse.speed, stride: horse.stride, up: horse.state === 'up', roll: horse.roll, fall: horse.fall, bank: horse.bank, bob: horse.bob, pitch: horse.pitch, rock: horse.rock, sunk: horse.sunk, dead, lame: extra.lameKey ?? null, id: extra.id ?? 5, time: extra.time ?? 12.3456, gallop, withers },
  };
}

const STANCES = [
  { model: 'mounted/0', name: 'stand', make: (W) => stance('stand', 'turkoman', 0, 0.3, W) },
  { model: 'mounted/0', name: 'walk', make: (W) => stance('walk', 'turkoman', 1.5, 0.35, W) },
  { model: 'mounted/0', name: 'trot', make: (W) => stance('trot', 'turkoman', 3.5, 0.62, W, { bank: 0.04 }) },
  { model: 'mounted/1', name: 'canter', make: (W) => stance('canter', 'steppe', 6.5, 0.8, W, { bank: -0.08 }) },
  { model: 'mounted/1', name: 'gallop', make: (W) => stance('gallop', 'steppe', 11.5, 0.15, W, { sunk: 0.03 }) },
  { model: 'mounted/1', name: 'reverse', make: (W) => stance('reverse', 'steppe', -1.0, 0.45, W) },
  { model: 'mounted/0', name: 'falling', make: (W) => stance('falling', 'turkoman', 2.0, 0.5, W, { state: 'falling', fall: 0.55, roll: 0.9, bank: 0 }) },
  { model: 'mounted/1', name: 'down', make: (W) => stance('down', 'steppe', 0, 0.5, W, { state: 'down', fall: 1, roll: -Math.PI / 2, dead: true }) },
  { model: 'mounted/0', name: 'lame', make: (W) => stance('lame', 'turkoman', 2.0, 0.4, W, { lameKey: 'rHind' }) },
];

// The recorded frames posed: fighter 0 and 1's horses.
const REPLAY_FRAMES = [0, 120, 300, 520, 900];

function make() {
  // coats: every type, seeds 1..12
  const coatHexes = ['#3a2a1e', '#2a2420', '#5a3a22', '#8a6a42', '#8a8a86', '#c8b89a', '#d8d2c6', '#6a3a1c', '#b08a52'];
  const coats = [];
  for (const hex of coatHexes) {
    for (let seed = 1; seed <= VARIETY; seed += 1) coats.push({ hex, rgb: hexRgb(hex), seed, ...coatJson(hm.horseCoat(hex, seed)) });
  }
  // seeds: the hash and the caparison rule
  const seeds = [];
  for (const [id, breed, coat] of [[0, 'turkoman', '#c8b89a'], [1, 'steppe', '#8a6a42'], [2, 'destrier', '#3a2a1e'], [37, 'warhorse', '#6a3a1c'], [255, 'arabian', '#d8d2c6'], [4000, 'japanese', '#3a2a1e']]) {
    const horse = { id, breed, coat };
    seeds.push({ id, breed, coat, seed: horseSeed(horse), caparison: horseCaparison(horse, horseSeed(horse)) ? 1 : 0 });
    const barded = { id, breed, coat, barding: 'plate' };
    seeds.push({ id, breed, coat, barding: 'plate', seed: horseSeed(barded), caparison: horseCaparison(barded, horseSeed(barded)) ? 1 : 0 });
    const said = { id, breed, coat, caparison: true };
    seeds.push({ id, breed, coat, explicitly: 1, seed: horseSeed(said), caparison: horseCaparison(said, horseSeed(said)) ? 1 : 0 });
  }

  const models = [];
  const kept = new Map();
  const replay = readReplay(REPLAY_NAME);
  for (const pilot of PILOTS) {
    // (the replay holds the withers as float32)
    const withers = replay.fighters[pilot.fighter].horse.withers;
    if (Math.abs(withers - pilot.withers) > 1e-6) throw new Error(`${pilot.key}: the replay's withers ${withers}`);
    const made = modelEntry(pilot.key, { id: replay.fighters[pilot.fighter].horse.id, breed: replay.fighters[pilot.fighter].horse.breed, barding: replay.fighters[pilot.fighter].horse.barding, coat: replay.fighters[pilot.fighter].horse.coat, corner: pilot.corner }, withers);
    models.push(made.entry);
    kept.set(pilot.key, made);
  }
  for (const spec of BREEDS) {
    const breed = HORSES[spec.breed];
    const horse = { id: spec.id, breed: spec.breed, barding: 'bare', coat: (breed.coats ?? breed.coat)[spec.coat], corner: 'red' };
    const made = modelEntry(`${spec.breed}/${spec.coat}`, horse, breed.withers);
    models.push(made.entry);
    kept.set(made.entry.key, made);
  }

  const poseJson = (made, state, legs) => {
    const { bones, knees } = poseBones(made.rig, state, legs, made.base);
    const skin = posed(made.base, bones);
    return {
      bones: f64s(bones.flat()), knees: f64s(knees.flat()), matrices: b64(Float32Array.from(skin.matrices.flatMap((m) => [...m]))), positions: f32(skin.positions), normals: f32(skin.normals),
    };
  };
  const stateJson = (s) => ({
    at: s.at.map(f64), yaw: f64(s.yaw), speed: f64(s.speed), stride: f64(s.stride), up: s.up ? 1 : 0, roll: f64(s.roll ?? 0), fall: f64(s.fall ?? 0), bank: f64(s.bank ?? 0), bob: f64(s.bob ?? 0), pitch: f64(s.pitch ?? 0), rock: f64(s.rock ?? 0),
    sunk: f64(s.sunk ?? 0), dead: s.dead ? 1 : 0, lame: s.lame ? LEGS.indexOf(s.lame) : -1, id: s.id ?? 0, time: f64(s.time), gallop: f64(s.gallop), withers: f64(s.withers),
  });
  const legsJson = (legs) => f64s(LEGS.flatMap((key) => [...legs[key].root, ...legs[key].knee, ...legs[key].hoof]));

  const stances = [];
  for (const spec of STANCES) {
    const made = kept.get(spec.model);
    // (a stance is of the model's own withers: the source's poseHorse poses its legs)
    const s = spec.make(made.withers);
    stances.push({ model: spec.model, name: spec.name, state: stateJson(s.state), legs: legsJson(s.horse.legs), ...poseJson(made, s.state, s.horse.legs) });
  }
  const replayPoses = [];
  for (const pilot of PILOTS) {
    for (const frame of REPLAY_FRAMES) {
      const { legs, state } = horseOfFrame(replay, pilot.fighter, frame);
      replayPoses.push({ model: pilot.key, replay: REPLAY_NAME, fighter: pilot.fighter, frame, state: stateJson(state), legs: legsJson(legs), ...poseJson(kept.get(pilot.key), state, legs) });
    }
  }

  // The fit: the surfaces at a grid of places.
  const fit = hb.horseBaseFit();
  const samples = (fn, ts) => {
    const out = [];
    for (const t of ts) for (const a of [-Math.PI / 2, -1, 0, 0.7, Math.PI / 2, 2.4, Math.PI, 5.2]) for (const d of [0, 0.012]) out.push(t, a, d, ...fn(t, a, d));
    return f64s(out);
  };
  const fitJson = {
    trunk: fit.trunk.map(f64), poll: fit.poll.map(f64), neckPivot: fit.neckPivot.map(f64), muzzle: fit.muzzle.map(f64), headLength: f64(fit.headLength), headAngle: f64(fit.headAngle), tailRoot: fit.tailRoot.map(f64),
    // (bodyFn also past the trunk's ends: its round caps)
    body: samples(fit.bodyFn, [-0.6, -0.5, -0.45, -0.3, -0.1, 0, 0.2, 0.35, 0.42, 0.5, 0.56]),
    neck: samples(fit.neckFn, [0, 0.13, 0.5, 0.77, 1]),
    head: samples(fit.headFn, [0, 0.1, 0.33, 0.6, 0.95, 1]),
  };
  const json = { version: 1, source: 'unity/Tools~/golden/horses.mjs', quantum: f64(POSE_QUANTUM), coats, seeds, fit: fitJson, models, stances, replayPoses };
  return `${JSON.stringify(json, null, 1)}\n`;
}

const text = make();
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text;
  console.log(`horses.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`horses.json: ${text.length} bytes`);
