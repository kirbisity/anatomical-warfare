// The golden of slice G7b (the horse's mane, tail, tack and bard, unity/Assets/Hacs/Viewer/Horse): the page's own builders run in Node, on the horses of the pilot
// fights (HRPL v10's TACK block) and a showcase of the barded ones. Node 22, no change to src/.
//
//   node unity/Tools~/golden/horsetack.mjs           writes Resources/hacs-horsetack.bytes and Tests/Golden/horsetack.json
//   node unity/Tools~/golden/horsetack.mjs --check   builds both again and compares them with the files on disk, ignoring line endings (exit 1 if they differ)
//
// What is run (the source's own functions; horseview.js loads three.js as a global and is not importable, so its functions are cut out of its text and run on
// threelite.mjs, r128's arithmetic, with Object3D's worldToLocal, localToWorld and getWorldQuaternion written out as r128 has them: horsetackbake.mjs):
//   - src/horsemesh.js buildHorseModel (with `base`, as the page builds the user's horse), the bard (src/horsebard.js), the tack, the ridge, the forelock: every
//     piece's counts, boxes and sha256 of its bytes; the whole arrays of the pilots' own horses. The bake `hacs-horsetack.bytes` is these pieces.
//   - horseview.js horseMane and updateMane (the tufts' strips, each from the horse's motion), horseTail and updateTail (src/horsehair.js stepHair on the
//     frame's matrix, frame after frame), horseStirrups and updateStirrups (with a rider: the iron hung from his foot; without: swinging on its leather),
//     horseReins and updateReins (from the bit to his left hand, or fallen to the pommel), horsePainted and layStrap.
//   - The horse's frame, neck and head are posed as horses.mjs (G7) poses them: its group, body, frame, neck and head nodes (copied from there: that tool runs
//     at import). The recorded `mounted` fight's frames 0 to 299, one a step (dt 1/60, as the viewer steps), the riders' particles as the C# reader has them.
// Doubles the C# must hit exactly are "<text> <bits>" (run.mjs f64); buffers are base64 of little-endian typed arrays.

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { f64, load, root } from './run.mjs';
import { skipDress } from '../dressrecord.mjs';
import { skipFace } from '../facerecord.mjs';
import { skipCrowd } from '../bodyrecord.mjs';
import { horseOf, readTack } from '../horsetackrecord.mjs';
import * as T from '../threelite.mjs';
import { FrameNode, buildModel, encode, pageFunctions, PARTS, KINDS, sha } from '../horsetackbake.mjs';

const BAKE = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Resources', 'hacs-horsetack.bytes');
const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'horsetack.json');
const REPLAYS = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Replays');

const hm = await load('src/horsemesh.js');
const { P } = await load('src/body.js');
const { HORSES } = await load('src/horses.js');
const page = await pageFunctions();

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f32 = (values) => b64(Float32Array.from(values));
const f64s = (values) => b64(Float64Array.from(values));
const fr = Math.fround;

// ---- three.js nodes (horses.mjs, G7) ---------------------------------------------------------------------------------------------------

function multiply(a, b) {
  const out = new Array(16);
  for (let row = 0; row < 4; row += 1) for (let column = 0; column < 4; column += 1) out[column * 4 + row] = a[row] * b[column * 4] + a[4 + row] * b[column * 4 + 1] + a[8 + row] * b[column * 4 + 2] + a[12 + row] * b[column * 4 + 3];
  return out;
}

function quaternionOfEuler(x, y, z, order) {
  const c1 = Math.cos(x / 2);
  const c2 = Math.cos(y / 2);
  const c3 = Math.cos(z / 2);
  const s1 = Math.sin(x / 2);
  const s2 = Math.sin(y / 2);
  const s3 = Math.sin(z / 2);
  if (order === 'XYZ') return [s1 * c2 * c3 + c1 * s2 * s3, c1 * s2 * c3 - s1 * c2 * s3, c1 * c2 * s3 + s1 * s2 * c3, c1 * c2 * c3 - s1 * s2 * s3];
  return [s1 * c2 * c3 + c1 * s2 * s3, c1 * s2 * c3 - s1 * c2 * s3, c1 * c2 * s3 - s1 * s2 * c3, c1 * c2 * c3 + s1 * s2 * s3];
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

const node = (parentWorld, position, [x, y, z], order = 'XYZ') => {
  const local = compose(position, quaternionOfEuler(x, y, z, order));
  return parentWorld ? multiply(parentWorld, local) : local;
};

/** horseview.js updateHorseView's nodes (the frame, the neck, the head) and the motion the hair is moved by, of a horse in state `s`. */
function poseNodes(rig, s) {
  const W = s.withers;
  const speed = Math.abs(s.speed);
  const pace = Math.min(1, speed / (s.gallop ?? 10));
  const cycle = s.stride;
  const fall = s.fall ?? 0;
  const moving = s.up ? Math.min(1, speed / 1.5) : 0;
  const nod = Math.sin(cycle * Math.PI * 2 * (speed > 2.4 && speed < 4.6 ? 2 : 1) + 0.6) * moving;
  const idle = Math.sin(s.time * 0.7 + (s.id ?? 0)) * 0.025 * (1 - moving);
  const pivot = 0.76 * W;
  const group = node(null, [s.at[0], (s.bob ?? 0) - (s.sunk ?? 0), s.at[1]], [s.bank ?? 0, s.yaw, 0], 'YXZ');
  const body = node(group, [0, 0.76 * W - fall * (0.76 * W - 0.21 * W), 0], [(s.roll ?? 0) + (s.rock ?? 0), 0, s.pitch ?? 0]);
  const frame = node(body, [0, -pivot, 0], [0, 0, 0]);
  const pitchAmp = speed < 2.4 ? 0.07 : speed < 4.6 ? 0.025 : 0.06;
  const neckZ = -0.22 * pace - pitchAmp * nod * 0.6 + idle - fall * 0.5 + (s.dead ? -0.1 * fall : 0);
  const neckY = s.up ? Math.sin(cycle * Math.PI * 2) * 0.05 * moving : 0;
  const neck = node(frame, rig.neckPivot, [0, neckY, neckZ]);
  const head = node(neck, rig.poll, [0, 0, 0.12 * pace + pitchAmp * nod * 0.9 - idle * 0.6 - fall * 0.1]);
  // (horseview.js :956-958)
  const motion = { cycle, time: s.time, sway: 0.09 * moving + 0.03, stream: 0.5 * pace + 0.05 * (1 - moving), pace };
  return { frame, neck, head, motion };
}

// ---- A recorded fight (HRPL v10) ---------------------------------------------------------------------------------------------------------------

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
  if (version < 10) throw new Error(`${name}: HRPL v${version} has no TACK block: run unity/Tools~/replay.mjs`);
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
  str();
  const weapons = u8();
  for (let i = 0; i < weapons; i += 1) { str(); at += 12; }
  const shields = u8();
  for (let i = 0; i < shields; i += 1) { str(); at += 4; }
  const count = u16();
  const fighters = [];
  let exprMen = 0;
  for (let i = 0; i < count; i += 1) {
    str(); str(); u8();
    at += 6 * 4 + 9 * 4;
    const f = { horse: null, channels: 45 + 6 + 6 + 3 + 22 };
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
    if (u8()) { at += (28 + 1950) * 8; exprMen += 1; }
    if (f.horse) {
      f.horse.id = u16();
      f.horse.breed = str();
      f.horse.barding = str();
      f.horse.coat = str();
      f.horse.caparison = u8();
      f.horse.robot = u8();
      f.horse.gallop = f32r();
    }
    at = skipDress(raw, at);
    at = skipFace(raw, at);
    if (f.horse) {
      const read = readTack(raw, at);
      f.horse.tack = read.tack;
      at = read.at;
    }
    if (version >= 11) at = skipCrowd(raw, at); // CROWD (v11, G9a: bodyrecord.mjs)
    fighters.push(f);
  }
  const state = fighters.map((f) => new Int32Array(f.channels));
  const flags = [];
  const rows = [];
  for (let frame = 0; frame < frames; frame += 1) {
    const rowFlags = [];
    const row = [];
    for (let f = 0; f < count; f += 1) {
      rowFlags.push(raw.readUInt8(at));
      at += 11;
      for (let c = 0; c < fighters[f].channels; c += 1) state[f][c] = frame === 0 ? i32() : state[f][c] + i16();
      const h = fighters[f].horse;
      row.push({ particles: Array.from(state[f].subarray(0, 45)), pose: h ? Array.from(state[f].subarray(60 + h.points, 60 + h.points + 16)) : null });
    }
    flags.push(rowFlags);
    at += exprMen * 15;
    rows.push(row);
  }
  return { frames, fighters, quantum, flags, rows };
}

/** The horse's state and its rider's particles at a frame, as the C# reader gives them (the integers times the float32 quantum, in float32). */
function frameOf(replay, fighter, frame) {
  const info = replay.fighters[fighter].horse;
  const record = replay.rows[frame][fighter];
  const q = replay.quantum;
  const pq = fr(0.001);
  const p = record.pose.map((value, k) => (k < 13 ? fr(fr(value) * pq) : value));
  const x = new Float64Array(45);
  for (let k = 0; k < 45; k += 1) x[k] = fr(fr(record.particles[k]) * q);
  const lame = Math.round(p[13]) - 1;
  return {
    state: {
      at: [p[0], p[1]], yaw: Math.atan2(p[3], p[2]), speed: p[4], stride: p[5], roll: p[6], fall: p[7], bank: p[8], bob: p[9], pitch: p[10], rock: p[11], sunk: p[12],
      up: (replay.flags[frame][fighter] & 128) === 0, dead: p[14] > 0.5, lame: lame >= 0 ? lame : null, id: info.id, time: frame / 60, gallop: info.gallop, withers: info.withers,
    },
    mounted: (replay.flags[frame][fighter] & 64) !== 0,
    rider: { x },
  };
}

// ---- The models -----------------------------------------------------------------------------------------------------------------------------

/** The page's horse of a recorded one. */
const recordedHorse = (info) => horseOf({ id: info.id, breed: info.breed, barding: info.barding, coat: info.coat, caparison: info.caparison }, info.tack);

// Showcase horses (barded and cloth-trapped: none the pilots have, but ones the page draws): record-shaped.
const FINISH = (style, extra = {}) => ({ finished: 1, style, values: [extra.steel ?? null, extra.lace ?? null, extra.cloth ?? null, extra.gold ?? null] });
const SHOWCASE = [
  { id: 20, breed: 'destrier', barding: 'plate', coat: HORSES.destrier.coats[0], corner: 'red', tack: FINISH('fluted'), withers: HORSES.destrier.withers },
  { id: 21, breed: 'warhorse', barding: 'plate', coat: HORSES.warhorse.coats?.[1] ?? HORSES.warhorse.coat?.[1], corner: 'blue', tack: FINISH('etched'), withers: HORSES.warhorse.withers },
  { id: 22, breed: 'steppe', barding: 'lamellar', coat: HORSES.steppe.coats?.[0] ?? HORSES.steppe.coat?.[0], corner: 'red', tack: FINISH('plain', { lace: '#6a1a14' }), withers: HORSES.steppe.withers },
  { id: 23, breed: 'mingBorder', barding: 'mingFront', coat: HORSES.mingBorder.coats?.[0] ?? HORSES.mingBorder.coat?.[0], corner: 'blue', tack: FINISH('plain'), withers: HORSES.mingBorder.withers },
  { id: 24, breed: 'destrier', barding: 'bare', coat: HORSES.destrier.coats[1], corner: 'red', tack: FINISH('plain'), withers: HORSES.destrier.withers, caparison: 1 },
];

function make() {
  const pilots = [];
  for (const name of ['mounted', 'sarhu60']) {
    const replay = readReplay(name);
    replay.fighters.forEach((f, index) => {
      if (f.horse && !f.horse.robot) pilots.push({ replay: name, fighter: index, info: f.horse, horse: recordedHorse(f.horse), withers: f.horse.withers });
    });
  }
  const entries = [];
  const keys = new Set();
  const add = (label, horse, withers) => {
    const built = buildModel(page, hm, horse, withers);
    if (keys.has(built.key)) return null;
    keys.add(built.key);
    built.label = label;
    entries.push(built);
    return built;
  };
  for (const p of pilots) p.built = add(`${p.replay}/${p.fighter}`, p.horse, p.withers);
  for (const s of SHOWCASE) {
    const horse = horseOf({ id: s.id, breed: s.breed, barding: s.barding, coat: s.coat, caparison: s.caparison ?? 255 }, { corner: s.corner, ...s.tack });
    add(`showcase/${s.id}`, horse, s.withers);
  }
  const bake = encode(entries);

  const pieceJson = (p, whole) => {
    const box = [Infinity, Infinity, Infinity, -Infinity, -Infinity, -Infinity];
    for (let k = 0; k < p.positions.length; k += 3) for (let a = 0; a < 3; a += 1) { box[a] = Math.min(box[a], p.positions[k + a]); box[3 + a] = Math.max(box[3 + a], p.positions[k + a]); }
    const json = {
      part: PARTS[p.part], kind: KINDS[p.kind], tile: p.tile, vertices: p.positions.length / 3, indices: p.indices.length, uv: p.uvs ? 1 : 0, box: box.map((v) => f64(v)),
      sha: { positions: sha(p.positions), normals: sha(p.normals), colours: sha(p.colours), uvs: p.uvs ? sha(p.uvs) : '', indices: sha(Uint16Array.from(p.indices)) },
    };
    if (whole) Object.assign(json, { positions: f32(p.positions), normals: f32(p.normals), colours: f32(p.colours), uvs: p.uvs ? f32(p.uvs) : '', indexData: b64(Uint16Array.from(p.indices)) });
    return json;
  };
  const wholeLabels = new Set(pilots.map((p) => p.built?.label).filter(Boolean));
  const models = entries.map((m) => ({
    label: m.label, key: m.key, flags: (m.model.rig.maneHidden ? 1 : 0) | (m.model.rig.trapper ? 2 : 0) | (m.spec.caparison ? 4 : 0), numbers: m.numbers.map((v) => f64(v)),
    pieces: m.pieces.map((p) => pieceJson(p, wholeLabels.has(m.label))),
  }));

  // ---- The hair, the stirrups and the reins, moved ---------------------------------------------------------------------------------------
  const replays = { mounted: readReplay('mounted') };
  const CHECK = [0, 1, 2, 30, 100, 200, 299];
  const sequences = [];
  for (const p of pilots.filter((q) => q.replay === 'mounted' && q.built)) {
    const rig = p.built.model.rig;
    const W = rig.withers;
    for (const withRider of [true, false]) {
      // the page's meshes and hair, built as horseview.js buildHorseView builds them (full detail: hair, stirrups, reins)
      const neck = new FrameNode();
      const frame = new FrameNode();
      const head = new FrameNode();
      const materials = { hair: 'hair', soft: 'soft', metal: 'metal', rein: 'rein' };
      const owned = [];
      const mane = rig.maneHidden ? null : page.horseMane(neck, rig, materials, owned);
      const tail = page.horseTail(frame, rig, materials, owned);
      const stirrups = page.horseStirrups(frame, rig, materials, owned);
      const scene = new T.Group();
      const reins = page.horseReins(scene, materials, owned);
      const built = {
        mane: mane ? { tufts: rig.mane.tufts.length, indices: b64(Uint16Array.from(mane.mesh.geometry.index.array)), colours: f32(mane.mesh.geometry.attributes.color.array), normals: f32(mane.mesh.geometry.attributes.normal.array) } : null,
        tail: { indices: b64(Uint16Array.from(tail.mesh.geometry.index.array)), colours: f32(tail.mesh.geometry.attributes.color.array), normals: f32(tail.mesh.geometry.attributes.normal.array) },
        reinPoints: page.HORSE_REIN_POINTS,
      };
      const frames = [];
      const replay = replays.mounted;
      for (let step = 0; step < 300; step += 1) {
        const { state, mounted, rider } = frameOf(replay, p.fighter, step);
        const nodes = poseNodes(rig, state);
        frame.matrixWorld.fromArray(nodes.frame);
        neck.matrixWorld.fromArray(nodes.neck);
        head.matrixWorld.fromArray(nodes.head);
        const dt = step === 0 ? 0 : 1 / 60;
        const man = withRider && mounted ? rider : null;
        if (mane) page.updateMane(mane, rig, nodes.motion);
        page.updateTail(tail, rig, frame, nodes.motion, dt);
        page.updateStirrups(stirrups, rig, frame, null, man, dt);
        page.updateReins(reins, rig, head, frame, null, man);
        if (!CHECK.includes(step)) continue;
        frames.push({
          frame: step, rider: man ? 1 : 0, nodes: f64s([...nodes.frame, ...nodes.neck, ...nodes.head]), state: { at: state.at.map(f64), yaw: f64(state.yaw), speed: f64(state.speed), stride: f64(state.stride), time: f64(state.time) },
          particles: man ? f64s(rider.x) : '',
          motion: f64s([nodes.motion.cycle, nodes.motion.time, nodes.motion.sway, nodes.motion.stream, nodes.motion.pace]),
          mane: mane ? f32(mane.mesh.geometry.attributes.position.array) : '',
          tail: f32(tail.mesh.geometry.attributes.position.array), chain: f64s(tail.chain.p), chainBefore: f64s(tail.chain.q),
          stirrups: f64s(stirrups.flatMap((s) => [s.holder.position.x, s.holder.position.y, s.holder.position.z, s.leather.position.x, s.leather.position.y, s.leather.position.z, s.leather.scale.x, s.leather.scale.y, s.leather.scale.z, s.leather.quaternion.x, s.leather.quaternion.y, s.leather.quaternion.z, s.leather.quaternion.w])),
          reins: f32(reins.lines.geometry.attributes.position.array),
        });
      }
      sequences.push({ model: p.built.label, withRider: withRider ? 1 : 0, withers: f64(W), built, frames });
    }
  }
  const json = { version: 1, source: 'unity/Tools~/golden/horsetack.mjs', parts: PARTS, kinds: KINDS, models, sequences };
  return { text: `${JSON.stringify(json, null, 1)}\n`, bake };
}

const { text, bake } = make();
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text;
  const bakeSame = existsSync(BAKE) && Buffer.compare(readFileSync(BAKE), bake) === 0;
  console.log(`horsetack.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}; hacs-horsetack.bytes: ${bake.length} bytes, ${bakeSame ? 'the same' : 'DIFFERENT or missing'}`);
  process.exit(same && bakeSame ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
writeFileSync(BAKE, bake);
console.log(`horsetack.json: ${text.length} bytes; hacs-horsetack.bytes: ${bake.length} bytes`);
