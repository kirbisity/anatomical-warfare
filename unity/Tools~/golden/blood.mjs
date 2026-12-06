// The golden of slice FX-B (blood and the marks of harm, unity/Assets/Hacs/Viewer/Showcase/Fx/Blood): the page's own bloodview.js, weaponview.js
// (woundBlood, spawnBlood, updateBlood) and markview.js (markOfBlow, markSpatter, markAdd, marksPose), run frame after frame on what the Unity
// viewer has of a recorded fight: the replay's particles as the C# reader has them (float32), the wounds file's blood lost, blows and severed
// pieces (woundrecord.mjs). Node 22, no change to src/.
//
//   node unity/Tools~/golden/blood.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/blood.json
//   node unity/Tools~/golden/blood.mjs --check   builds it again and compares (ignoring line endings; exit 1 if it differs)
//
// What is the page's and what is this tool's:
//   - The blood (drops, their flight, landing, stains and pools, the stores' recycling, the bodies' bleeding laid down where it leaves them, the
//     stump's beats and the jets) is bloodview.js and weaponview.js run as they are, on threelite's three (the meshes only hold arrays here).
//   - Math.random is the page's source of scatter: here it is mulberry32 seeded per fight (the C# draws the same stream in the same order), so
//     the run is reproducible. The page's own drops are not (its Math.random is unseeded): their count, place, speed and volume follow these
//     rules; which drop goes where is the seed's.
//   - A frame is the page at a steady 60 fps: the frame's events first (main.js consumeEvents :2402: woundBlood, markOfBlow, markSpatter, the
//     bladeBlock's wound, severView), then updateBlood(view, world, 1/60) (main.js :2347). A man's velocity (fighter.v, which the replay lacks)
//     is his particles' move over the last frame, as the C# derives it.
//   - severView's blood (weaponview.js :2758-2772: bloodSite at the stump, the stump's mark, the piece's emitter, the 40 drops at the cut, and
//     for a neck its burst and jet) is transcribed here: the rest of severView lifts the drawn limb, which is not this slice's. The piece is the
//     wounds file's debris (x, q, cut) at each frame.
//   - The ground: flat (floorUnder of an arena with no works is 0) and of the place's surface (surfaceAt of the place: the ring's wood is
//     hard, Sekigahara's earth soaks). The camera: still, at CAMERA (bloodview.js throws drops only within the tier's `far` of it).
//   - The marks: markOfBlow on the struck man's bone frames from the record (rig.js boneFrames and coherentFrames, every frame from 0, as the
//     viewer poses him), at world.time = frame / 60; the stump's mark at the severed event's own time ((frame - 1) / 60).

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { f64, load, root } from './run.mjs';
import { skipDress } from '../dressrecord.mjs';
import { readWounds, WOUNDS_DIR, WOUND_FLAG } from '../woundrecord.mjs';

const lite = await import('../threelite.mjs');
Object.assign(globalThis, { THREE: lite.makeThree(), document: lite.makeDocument() });
lite.restoreNodeMath();
// (bloodCreate's stores: three r128's BufferAttribute and InstancedBufferAttribute keep the array they are given; threelite has neither, so
// both are an attribute over the array as it is)
class KeptAttribute {
  constructor(array, itemSize) { this.array = array; this.itemSize = itemSize; this.count = array.length / itemSize; }
  setXYZ(i, x, y, z) { const k = i * this.itemSize; this.array[k] = x; this.array[k + 1] = y; this.array[k + 2] = z; return this; }
  setXY(i, x, y) { const k = i * this.itemSize; this.array[k] = x; this.array[k + 1] = y; return this; }
}
globalThis.THREE.BufferAttribute = KeptAttribute;
globalThis.THREE.InstancedBufferAttribute = KeptAttribute;

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'blood.json');
const REPLAYS = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Replays');
const DT = 1 / 60;
const CAMERA = { x: 2, y: 1.6, z: 6 };

const weaponview = await load('src/weaponview.js');
const bloodview = await load('src/bloodview.js');
const markview = await load('src/markview.js');
const rig = await load('src/rig.js');
const physics = await load('src/physics.js');
const { P } = await load('src/body.js');
const { bloodMl } = await load('src/maiming.js');
const { surfaceAt } = await load('src/audio/surface.js');
const { loadSource } = await import('../probe/corpus.mjs');
const { fights } = await import('../replay.mjs');
const S = await loadSource();

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');

/** mulberry32: the scatter's stream (the C# BloodRandom). */
function mulberry(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

// ---- The replay's particles, as the C# reader has them (golden/loftbody.mjs readReplay, v2 to v11) ---------------------------------

function skipFace(raw, at) {
  const str = () => { const n = raw[at]; at += 1 + n; };
  str(); at += 1 + 6 * 8;
  if (raw[at++]) { at += 2 + 12 + 3 * 8 + 6 * 8 + 8; str(); str(); str(); str(); at += 8; }
  return at;
}
function skipTack(raw, at) {
  at += 1 + raw[at];
  if (!raw[at++]) return at;
  at += 1 + raw[at];
  for (let k = 0; k < 4; k += 1) { const tag = raw[at++]; if (tag === 1) at += 8; else if (tag === 2) at += 1 + raw[at]; }
  return at;
}
function skipCrowd(raw, at) {
  at += 2;
  if (raw[at++]) at += (28 + 1950) * 8;
  return at;
}

function readReplay(name) {
  const raw = gunzipSync(readFileSync(join(REPLAYS, `${name}.bytes`)));
  let at = 4;
  const u8 = () => raw.readUInt8(at++);
  const u16 = () => { const v = raw.readUInt16LE(at); at += 2; return v; };
  const u32 = () => { const v = raw.readUInt32LE(at); at += 4; return v; };
  const i16 = () => { const v = raw.readInt16LE(at); at += 2; return v; };
  const i32 = () => { const v = raw.readInt32LE(at); at += 4; return v; };
  const f32r = () => { const v = raw.readFloatLE(at); at += 4; return v; };
  const str = () => { const n = u8(); const s = raw.toString('utf8', at, at + n); at += n; return s; };
  const version = u16();
  if (version < 11 || version > 12) throw new Error(`${name}: HRPL v${version}, this reads v11 and v12 (v12 adds an IMPACT block after the string table, past the frames, which this reader never reaches)`);
  u16(); f32r(); u16();
  const frames = u32();
  const quantum = f32r();
  str(); str();
  at += 4 + 4 + 1 + 4 + 4 + 4;
  const features = u16();
  at += features * (1 + 12 + 12 + 4 + 4);
  const place = str();
  const weapons = u8();
  for (let i = 0; i < weapons; i += 1) { str(); at += 12; }
  const shields = u8();
  for (let i = 0; i < shields; i += 1) { str(); at += 4; }
  const count = u16();
  const channels = [];
  let exprMen = 0;
  for (let i = 0; i < count; i += 1) {
    str(); str(); u8();
    at += 6 * 4 + 9 * 4;
    let horse = 0;
    if (u8()) { at += 8; const capsules = u8(); const legs = u8(); at += capsules * 4; horse = capsules * 6 + legs * 9 + 16; }
    at += 1 + 2 + (2 + 2 + 10 + 36) * 8;
    if (u8()) { at += (28 + 1950) * 8; exprMen += 1; }
    if (horse) { at += 2; str(); str(); str(); at += 1 + 1 + 4; }
    at = skipDress(raw, at);
    at = skipFace(raw, at);
    if (horse) at = skipTack(raw, at);
    at = skipCrowd(raw, at);
    channels.push(45 + 6 + 6 + 3 + horse + 22);
  }
  const q = Math.fround(quantum);
  const state = channels.map((n) => new Int32Array(n));
  const particles = [];
  for (let frame = 0; frame < frames; frame += 1) {
    const row = [];
    for (let f = 0; f < count; f += 1) {
      at += 11;
      for (let c = 0; c < channels[f]; c += 1) state[f][c] = frame === 0 ? i32() : state[f][c] + i16();
      // (the JS axes: the C# reader's float, its z negated back, exact)
      const x = new Float64Array(45);
      for (let k = 0; k < 45; k += 1) x[k] = Math.fround(Math.fround(state[f][k]) * q);
      row.push(x);
    }
    particles.push(row);
    at += exprMen * 15;
  }
  return { frames, count, particles, place };
}

// ---- One fight ---------------------------------------------------------------------------------------------------------------------

const STUMP_BONE = { elbow: 'UpperArm', wrist: 'Forearm', knee: 'Thigh', ankle: 'Shin' };
const PROXIMAL = { shoulder: 'Shoulder', elbow: 'Shoulder', wrist: 'Elbow', hip: 'Hip', knee: 'Hip', ankle: 'Knee' };
const SAMPLE_EVERY = 75;

/** The page's event object from a wounds file's record (what consumeEvents and severView read of it). */
function eventOf(d) {
  const has = (flag) => (d.flags & flag) !== 0;
  const n = (value) => (Number.isNaN(value) ? undefined : value);
  const [cut, pierce, energy, harm, impulse, speed, edgeShare] = d.numbers;
  const effects = [];
  if (has(WOUND_FLAG.bone)) effects.push('the bone cut into');
  if (has(WOUND_FLAG.deepCut)) effects.push('deep cut');
  const severed = d.kind === 'severed';
  return {
    kind: d.kind, point: d.point, effects,
    attacker: severed ? undefined : d.a, defender: severed ? undefined : d.b, fighter: severed ? d.a : undefined,
    weapon: has(WOUND_FLAG.weapon) ? 'weapon' : undefined, bleeds: has(WOUND_FLAG.bleeds) || undefined, severed: has(WOUND_FLAG.severed) ? 'part' : undefined,
    haft: has(WOUND_FLAG.haft) || undefined, target: d.target || undefined,
    cut: n(cut), pierce: n(pierce), energy: n(energy), harm: n(harm), impulse: n(impulse), speed: n(speed), edgeShare: n(edgeShare),
    normal: d.normal ?? undefined, edge: d.edge ?? undefined, travel: d.travel ?? undefined,
    joint: d.joint, side: d.side, debris: d.debris, trunk: has(WOUND_FLAG.trunk) || undefined,
  };
}

function run(name, seed) {
  const replay = readReplay(name);
  const wounds = readWounds(readFileSync(join(WOUNDS_DIR, `${name}.wounds.bytes`)));
  if (wounds.frames !== replay.frames) throw new Error(`${name}: the wounds file has ${wounds.frames} frames, the replay ${replay.frames}`);
  const made = fights(S)[name].make().world;
  const fighters = made.fighters.map((fighter, index) => {
    if (bloodMl(fighter) !== wounds.fighters[index].ml) throw new Error(`${name}: fighter ${index}'s blood is not the recorded`);
    return { id: index, body: fighter.body, x: new Float64Array(45), v: new Float64Array(45), bloodLost: 0, state: 'up' };
  });
  const world = { fighters, arena: { halfX: made.arena.halfX, halfZ: made.arena.halfZ, ring: made.arena.ring }, place: replay.place || made.place, debris: [], time: 0 };
  const hard = bloodview.BLOOD_VIEW.hard.includes(surfaceAt(world, 0, 0, 0));
  const view = { scene: { add() {} }, camera: { position: CAMERA }, clock: 0 };
  const random = mulberry(seed);
  const pageRandom = Math.random;
  Math.random = random;
  const out = { name, seed, frames: replay.frames, fighters: fighters.length, hard, camera: [CAMERA.x, CAMERA.y, CAMERA.z], counts: [], pools: [], samples: [], marks: [], poses: [] };
  // each man's bones, as the viewer poses him from frame 0 (rig.js)
  const bodies = made.fighters.map((fighter) => fighter.body);
  const frames = fighters.map(() => null);
  const pieces = new Map(wounds.pieces.map((piece) => [piece.id, piece]));
  try {
    for (let frame = 0; frame < replay.frames; frame += 1) {
      world.time = frame * DT;
      fighters.forEach((fighter, index) => {
        const now = replay.particles[frame][index];
        const before = replay.particles[Math.max(0, frame - 1)][index];
        for (let k = 0; k < 45; k += 1) {
          fighter.x[k] = now[k];
          fighter.v[k] = frame === 0 ? 0 : (now[k] - before[k]) / DT;
        }
        fighter.bloodLost = wounds.fighters[index].lost[frame];
        const points = Array.from({ length: 15 }, (_, p) => [now[p * 3], now[p * 3 + 1], now[p * 3 + 2]]);
        frames[index] = rig.coherentFrames(rig.boneFrames(points, bodies[index]), frames[index]);
      });
      world.debris = [];
      for (const piece of pieces.values()) {
        const k = frame - piece.first;
        if (k < 0) continue;
        const row = piece.at[Math.min(k, piece.at.length - 1)];
        // (One object a piece for its life, moved in place each frame as the physics moves its debris: a stump's emitter holds it and follows it.)
        const debris = piece.debris ?? (piece.debris = { kind: 'piece', x: [0, 0, 0], q: [0, 0, 0, 1], cut: piece.cut, radius: piece.radius });
        for (let k3 = 0; k3 < 3; k3 += 1) debris.x[k3] = row[k3];
        for (let k4 = 0; k4 < 4; k4 += 1) debris.q[k4] = row[3 + k4];
        world.debris[piece.id] = debris;
      }
      for (const d of wounds.events) {
        if (d.frame !== frame) continue;
        const event = eventOf(d);
        // main.js consumeEvents :2421-2423, :2425-2434, :2457, :2465-2468
        if (event.weapon && (event.kind === 'landed' || event.kind === 'blocked')) weaponview.woundBlood(view, event);
        if (event.kind === 'landed' && event.point && event.target) {
          const struck = fighters[event.defender];
          const markedBefore = markview.marksOf(struck)?.count ?? 0;
          markview.markOfBlow(struck, frames[event.defender], event, world.time);
          if (event.weapon && (event.cut ?? 0) + (event.pierce ?? 0) > 4) {
            if (event.bleeds && (event.cut ?? 0) > 20) markview.markSpatter(fighters[event.attacker], frames[event.attacker], event, world.time);
          }
          out.marks.push({ frame, event: wounds.events.indexOf(d), man: event.defender, before: markedBefore });
        }
        if (event.kind === 'bladeBlock' && (event.cut ?? 0) > 1) weaponview.woundBlood(view, event);
        if (event.kind === 'severed') sever(view, world, fighters, frames, event, d, frame);
      }
      weaponview.updateBlood(view, world, DT);
      const blood = view.blood;
      let ml = 0;
      let active = 0;
      for (const pool of blood.pools) if (pool.active) { active += 1; ml += pool.ml; }
      // (flat, five a frame: JsonUtility reads no arrays of arrays)
      out.counts.push(blood.dropCount, blood.stainMesh.count, blood.stainNext, active, blood.emitters.length);
      out.pools.push(f64(ml));
      if (frame % SAMPLE_EVERY === 0 || frame === replay.frames - 1) out.samples.push(sample(blood, frame));
      if (frame % 150 === 0 || frame === replay.frames - 1) {
        fighters.forEach((fighter, index) => {
          const store = markview.marksOf(fighter);
          if (!store?.count) return;
          const uniforms = markview.markUniforms();
          markview.marksPose(fighter, frames[index], uniforms, world.time, true);
          out.poses.push({ frame, man: index, count: uniforms.uMarkCount.value, data: b64(store.data.slice(0, store.count * 18)), A: b64(uniforms.uMarkA.value), B: b64(uniforms.uMarkB.value), C: b64(uniforms.uMarkC.value), D: b64(uniforms.uMarkD.value) });
        });
      }
    }
  } finally {
    Math.random = pageRandom;
  }
  return out;
}

/** severView's blood (weaponview.js :2746-2772), on the record: the stump's site and mark, the piece's emitter, the drops at the cut, a neck's burst and jet. */
function sever(view, world, fighters, frames, event, d, frame) {
  const fighter = fighters[event.fighter];
  const joint = event.joint;
  const part = physics.SEVER_PARTS[joint];
  if (!part || part.trunk) return;
  const ends = joint === 'neck' ? { base: P.head, from: P.neck } : { base: P[`${event.side}${part.base}`], from: P[`${event.side}${PROXIMAL[joint]}`] };
  const debris = world.debris[event.debris];
  if (!debris) return;
  const blood = view.blood ?? (weaponview.spawnBlood(view, event.point, [0, 1, 0], 0), view.blood);
  bloodview.bloodSite(blood, fighter.id, ends.base, ends.from);
  const stays = rig.BONE[`${event.side}${STUMP_BONE[joint]}`] ?? (joint === 'hip' ? rig.BONE.pelvis : rig.BONE.chest);
  const time = (frame - 1) * DT;
  if (frames[fighter.id]?.[stays]) markview.markAdd(fighter, stays, frames[fighter.id][stays], event.point, null, null, { kind: markview.MARK_KIND.wound, width: 0, reach: Math.min(0.07, debris.radius * 0.7 + 0.015), strength: 0 }, time);
  const head = joint === 'neck';
  blood.emitters.push({ kind: 'piece', debris, start: view.clock ?? 0, seconds: head ? weaponview.GORE.headSeconds : weaponview.GORE.pieceSeconds, strength: head ? 1.6 : 1 });
  weaponview.spawnBlood(view, event.point, [0, 1, 0], 40, 3.2);
  if (head) throw new Error('blood golden: a neck cut is not in the fights here (its burst and jet are transcribed only when one is)');
}

function sample(blood, frame) {
  const drops = blood.drops.slice(0, blood.dropCount * 7);
  const stains = blood.stainMesh.count;
  const pools = blood.pools.filter((pool) => pool.active).map((pool) => ({
    slot: pool.slot, x: f64(pool.x), y: f64(pool.y), z: f64(pool.z), ml: f64(pool.ml), drawn: f64(pool.drawn), radius: f64(pool.radius), soak: pool.soak, fedAt: f64(pool.fedAt), seed: f64(pool.seed), weights: b64(pool.weights),
  }));
  return {
    frame, clock: f64(blood.clock), drops: b64(drops), stainMatrix: b64(blood.stainMesh.instanceMatrix.array.slice(0, stains * 16)), stainInfo: b64(blood.stainInfo.array.slice(0, stains * 4)),
    lost: b64(blood.lost.slice(0, 8)), owed: b64(blood.owed.slice(0, 8)), site: Array.from(blood.site.slice(0, 8)), inward: Array.from(blood.inward.slice(0, 8)), pools,
  };
}

const golden = {
  note: 'blood.mjs: the page\'s bloodview.js, weaponview.js and markview.js on the record, the scatter mulberry32 seeded',
  view: { budgets: bloodview.BLOOD_VIEW.budgets.high, dropMl: bloodview.BLOOD_VIEW.dropMl },
  gash: [0, 1, 8, 45, 123.406, 200].flatMap((joules) => [f64(joules), f64(markview.gashHalf(joules))]),
  fights: [run('duel-sengoku', 20261205), run('duel', 7)],
};
const text = `${JSON.stringify(golden)}\n`;
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text;
  console.log(`blood.json: ${same ? 'the same' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text);
console.log(`wrote ${OUT} (${text.length} bytes)`);
for (const fight of golden.fights) {
  const last = fight.counts.slice(-5);
  console.log(`${fight.name}: hard ${fight.hard}; at the end ${last[0]} drops, ${last[1]} stains (${last[2]} laid), ${last[3]} pools of ${Number(fight.pools.at(-1).split(' ')[0]).toFixed(1)} ml; ${fight.marks.length} blows marked, ${fight.poses.length} poses`);
  console.log('  most drops in the air', Math.max(...fight.counts.filter((_, k) => k % 5 === 0)));
}
