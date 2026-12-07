// The HRPL encoder (slice LS1), lifted out of replay.mjs record() so the recorder and the live sidecar (live/livesim.mjs) write a fight
// with one and the same code: replay.mjs and woundrecord.mjs are thin shells over it, and their files stay byte for byte what they were
// (replay.mjs --check, woundrecord.mjs --check). The format itself is documented at the top of replay.mjs (HRPL v12) and woundrecord.mjs
// (WNDS v1); nothing here changes it.
//
// No `node:` import and no Buffer: the writer is a Uint8Array and a DataView, the strings TextEncoder's UTF-8, so the encoder runs on any
// JS engine. (The recorders it reads through `S` are loaded by loadSource below, which is Node's: bodyrecord.mjs patches loftbody.js in a
// temp file, facerecord.mjs reads the faces' manifest. gzip is the shells' own, node:zlib.)
//
//   createEncoder(S, world, spec)   the fight's encoder, made from the world as made (its header records are taken then)
//     .collect(frame)               the world's new events (the kept ones) given to `frame`, the frame that first shows them
//     .writeFrame(frame, out, opts) the world now, as frame `frame`, into a Writer (frame 0, or a keyframe: absolute)
//     .writeHeader(out, frames)     "HRPL" .. the FIGHTERS block, with the tables as they stand
//     .writeTrailer(out)            EVENTS, the kinds, the strings, IMPACT
//   woundLog(world, bloodMl)        the WNDS side file's log, frame by frame (woundrecord.mjs)

import { baseRecord, baseRecordSource, baseScalars, bodyRecord, bodyRecordSource, CROWD_DRAWING, crowdColourings, crowdTemplates, drawnInFull, writeCrowd } from './bodyrecord.mjs';
import { DRESS_EVENTS, dressEventText, dressRecord, dressRecordSource, encodeDress } from './dressrecord.mjs';
import { horsePose, horseRecord } from './horserecord.mjs';
import { tackRecord, writeTack } from './horsetackrecord.mjs';
import { faceRecordSource, faceRecords, writeFace } from './facerecord.mjs';
import { exprBytes, exprFrame, exprRecordSource, newExpression, writeExpr } from './exprrecord.mjs';
import { impactOf, IMPACT_BYTES, writeImpacts } from './impactrecord.mjs';

export const HRPL_VERSION = 12;
/** The channels a fighter has past his particles, weapons, shield centre and horse (v6): main weapon 9, off-hand weapon 9, shield 4. */
export const ARMS_CHANNELS = 22;
// G8: the places the viewer draws as the page does (unity/Assets/Hacs/Viewer/Place; placegeom.mjs says where each comes from in render.js).
export const PLACES_DRAWN = new Set(['ring', 'field', 'sarhu', 'sengoku']);
export const STEP_HZ = 60;
export const QUANTUM = 0.001;
const CORNER_COLOURS = { red: 0xc8262c, blue: 0x2457c5 };
export const KEPT = new Set(['landed', 'blocked', 'parry', 'deflect', 'glance', 'clash', 'bladeBlock', 'killed', 'disarmed', 'unhorsed', 'horseDown', 'crash', 'trod', 'staggered', 'shieldBroke', 'weaponBroke', 'legSevered', ...DRESS_EVENTS]);
export const STATES = { up: 0, rising: 0, down: 1, out: 2 };
/** Bytes of an EVENTS record (u32 frame, u8 kind, i16 a, i16 b, u16 text, i32 point[3]) and of its IMPACT record. */
export const EVENT_BYTES = 4 + 1 + 2 + 2 + 2 + 12;
export { IMPACT_BYTES };

// ---- A little-endian writer (as Node's Buffer writes: the same bytes, the same range errors) ----------------------------------------

const utf8 = new TextEncoder();

function inRange(value, min, max, name) {
  if (value > max || value < min) throw new RangeError(`hrpl: ${name} ${value} is out of range (${min} to ${max})`);
}

export class Writer {
  constructor(size = 1 << 16) {
    this.array = new Uint8Array(size);
    this.view = new DataView(this.array.buffer);
    this.at = 0;
  }
  room(bytes) {
    if (this.at + bytes <= this.array.length) return;
    const next = new Uint8Array(Math.max(this.array.length * 2, this.at + bytes));
    next.set(this.array.subarray(0, this.at));
    this.array = next;
    this.view = new DataView(next.buffer);
  }
  u8(v) { inRange(v, 0, 0xff, 'u8'); this.room(1); this.view.setUint8(this.at, v); this.at += 1; }
  i8(v) { inRange(v, -0x80, 0x7f, 'i8'); this.room(1); this.view.setInt8(this.at, v); this.at += 1; }
  u16(v) { inRange(v, 0, 0xffff, 'u16'); this.room(2); this.view.setUint16(this.at, v, true); this.at += 2; }
  i16(v) { inRange(v, -0x8000, 0x7fff, 'i16'); this.room(2); this.view.setInt16(this.at, v, true); this.at += 2; }
  u32(v) { this.room(4); this.view.setUint32(this.at, v >>> 0, true); this.at += 4; }
  i32(v) { inRange(v, -0x80000000, 0x7fffffff, 'i32'); this.room(4); this.view.setInt32(this.at, v, true); this.at += 4; }
  f32(v) { this.room(4); this.view.setFloat32(this.at, v, true); this.at += 4; }
  f64(v) { this.room(8); this.view.setFloat64(this.at, v, true); this.at += 8; }
  bytes(b) { this.room(b.length); this.array.set(b, this.at); this.at += b.length; }
  /** Characters 0-255 as single bytes (the magic words). */
  latin1(s) { this.room(s.length); for (let i = 0; i < s.length; i += 1) this.array[this.at + i] = s.charCodeAt(i) & 0xff; this.at += s.length; }
  /** str: u8 length, UTF-8 (cut at 255 bytes). */
  str(s) {
    const bytes = utf8.encode(String(s ?? '')).subarray(0, 255);
    this.u8(bytes.length);
    this.bytes(bytes);
  }
  done() { return this.array.subarray(0, this.at); }
  reset() { this.at = 0; return this; }
}

// ---- The source, loaded once (the recorders' modules and the page's globals they want) ---------------------------------------------

export async function loadSource() {
  const { loadSource: load } = await import('./probe/corpus.mjs');
  const S = await load();
  const outfits = await import('../../src/outfits.js');
  const skin = await import('../../src/skintones.js');
  const body = await import('../../src/body.js');
  const record = await bodyRecordSource((path) => import(new URL(`../../${path}`, import.meta.url).href));
  const dressSource = await dressRecordSource((path) => import(new URL(`../../${path}`, import.meta.url).href));
  const baseSource = await baseRecordSource((path) => import(new URL(`../../${path}`, import.meta.url).href));
  // (G6: weaponview.js updateArms, run for the weapon's and the shield's matrices. It is view code and wants three.js and a page: the part of
  // three it calls is threelite.mjs, and the globals are in place only while it is imported and called, never while the fight steps.)
  const arms = await withPage(async () => {
    const weaponview = await import('../../src/weaponview.js');
    const rig = await import('../../src/rig.js');
    return { updateArms: weaponview.updateArms, boneFrames: rig.boneFrames, coherentFrames: rig.coherentFrames, PARTICLES: body.PARTICLES };
  });
  // (G5a: the photo faces' cast and what the heads need: facerecord.mjs. It wants the page's globals while it imports and while it runs.)
  const faceSource = await withPage(() => faceRecordSource((path) => import(new URL(`../../${path}`, import.meta.url).href)));
  const expr = await exprRecordSource((path) => import(new URL(`../../${path}`, import.meta.url).href));
  return { ...S, outfitOf: outfits.outfitOf, lookSkinHex: skin.lookSkinHex, P: body.P, bodyRecord: record, baseSource, dressSource, arms, expr, faceSource };
}

const lite = await import('./threelite.mjs');
const pageGlobals = { THREE: lite.makeThree(), document: lite.makeDocument() };
// (makeThree installs the page's correctly rounded sin and cos, which a mesh build wants and this recorder does not: the simulation steps on
// Node's own, and updateArms' matrices are stored to a quantum far above an ulp. Slow, too.)
lite.restoreNodeMath();

/** Run `run` with THREE and `document` the page's globals (threelite.mjs), and take them away again. */
export async function withPage(run) {
  const had = { THREE: globalThis.THREE, document: globalThis.document };
  Object.assign(globalThis, pageGlobals);
  try {
    return await run();
  } finally {
    for (const [name, value] of Object.entries(had)) {
      if (value === undefined) delete globalThis[name];
      else globalThis[name] = value;
    }
  }
}

export function withPageSync(run) {
  const had = { THREE: globalThis.THREE, document: globalThis.document };
  Object.assign(globalThis, pageGlobals);
  try {
    return run();
  } finally {
    for (const [name, value] of Object.entries(had)) {
      if (value === undefined) delete globalThis[name];
      else globalThis[name] = value;
    }
  }
}

// ---- What is drawn --------------------------------------------------------------------------------------------------------------

const argb = (hex) => (typeof hex === 'string' && /^#[0-9a-f]{6}$/i.test(hex) ? (0xff000000 | parseInt(hex.slice(1), 16)) >>> 0 : typeof hex === 'number' ? (0xff000000 | hex) >>> 0 : 0);
const quantise = (v) => Math.round(v / QUANTUM);

/** The seeded random of the scenery's scatter: mulberry32. */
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

/** OPEN_PLAINS lives in render.js, which needs three.js in a page: its four ground colours and hills are copied here from render.js:1121-1146. */
const OPEN_PLAINS = {
  mobei: { ground: { base: '#857a5e' }, hills: { count: 12, radius: [14, 24], height: [0.12, 0.26], colour: 0x6e664e, distance: [58, 54] } },
  catalaunian: { ground: { base: '#7c8a44' }, hills: { count: 9, radius: [16, 26], height: [0.14, 0.3], colour: 0x6f8444, distance: [62, 60] } },
  sarhu: { ground: { base: '#8a7e52' }, hills: { count: 10, radius: [16, 26], height: [0.18, 0.36], colour: 0x5e6a44, distance: [62, 58] } },
  carrhae: { ground: { base: '#c2ac84' }, hills: { count: 7, radius: [12, 20], height: [0.1, 0.2], colour: 0xa8906a, distance: [70, 66] } },
};

/** The arena the viewer shows: the ring of the duel levels (render.js buildRing), or the plain of a battle's scene. */
function arenaOf(world, seed) {
  const { halfX, halfZ } = world.arena;
  const features = [];
  const arena = { halfX, halfZ, ring: Boolean(world.arena.ring), groundY: 0, ground: 0xff8a7e52, sky: 0xff9db8d8, features };
  if (arena.ring) {
    // render.js:2380-2430: a canvas box, four corner posts (the corners red, white, blue, white), three ropes a side.
    arena.groundY = -1.5;
    arena.ground = 0xff0e1018;
    arena.sky = 0xff0b0d14;
    const half = halfX;
    features.push({ kind: 2, p0: [0, -0.2, 0], p1: [half + 0.3, 0.2, half + 0.3], radius: 0, colour: 0xff9aa7b8 });
    features.push({ kind: 2, p0: [0, -0.95, 0], p1: [half + 0.35, 0.55, half + 0.35], radius: 0, colour: 0xff171a24 });
    const corners = [[half, half, 0xffd8d8d8], [-half, half, 0xff000000 | CORNER_COLOURS.red], [-half, -half, 0xffd8d8d8], [half, -half, 0xff000000 | CORNER_COLOURS.blue]];
    for (const [x, z, colour] of corners) {
      features.push({ kind: 1, p0: [x, 0, z], p1: [x, 1.45, z], radius: 0.06, colour: 0xff9ea3ad });
      features.push({ kind: 2, p0: [x * 0.985, 0.85, z * 0.985], p1: [0.08, 0.525, 0.08], radius: 0, colour });
    }
    for (const height of [0.42, 0.82, 1.22]) {
      for (let side = 0; side < 4; side += 1) {
        const [ax, az] = corners[side];
        const [bx, bz] = corners[(side + 1) % 4];
        features.push({ kind: 1, p0: [ax, height, az], p1: [bx, height, bz], radius: 0.022, colour: 0xffeeeeee });
      }
    }
    return arena;
  }
  const plain = OPEN_PLAINS[world.place];
  if (plain) {
    // render.js OPEN_PLAINS: the ground's base colour, the far hills (domes on a ring round the floor).
    arena.ground = argb(plain.ground.base);
    const random = mulberry(seed);
    const { count, radius, height, colour, distance } = plain.hills;
    for (let index = 0; index < count; index += 1) {
      const angle = ((index + random() * 0.6) / count) * Math.PI * 2;
      const r = radius[0] + random() * (radius[1] - radius[0]);
      const h = (height[0] + random() * (height[1] - height[0])) * r;
      features.push({ kind: 0, p0: [Math.cos(angle) * (halfX + distance[0]), 0, Math.sin(angle) * (halfZ + distance[1])], p1: [0, h, 0], radius: r, colour: argb(colour) });
    }
  } else arena.ground = 0xff6e7a4a;
  return arena;
}

/** The static record of a fighter and (if he rides) his horse; `template` his crowd template (bodyrecord.mjs). */
function fighterInfo(S, fighter, horse, template, full, colouring, index, kit = false) {
  const { body } = fighter;
  const inputs = body.inputs;
  const look = S.outfitOf(inputs).look ?? {};
  const seg = body.segments;
  const radii = [body.lengths.headRadius, seg.trunk.skinRadius, seg.lUpperArm.skinRadius, seg.lForearm.skinRadius, seg.lThigh.skinRadius, seg.lShank.skinRadius, fighter.radius[S.P.lHand], fighter.radius[S.P.lFoot], 0.045];
  return {
    name: inputs.name ?? `fighter ${fighter.id}`,
    style: inputs.style ?? '',
    corner: fighter.corner === 'red' ? 0 : 1,
    cornerColour: 0xff000000 | (CORNER_COLOURS[fighter.corner] ?? 0x888888),
    skin: 0xff000000 | S.lookSkinHex(inputs.look),
    cloth: argb(look.top?.color),
    legs: argb(look.bottom?.color),
    armour: argb(look.armor?.color),
    helm: argb(look.head?.color),
    radii,
    horse: horse ? { coat: argb(horse.coat), withers: horse.withers, capsules: horse.shape.parts.length, legs: horse.shape.legs.length, radii: horse.shape.parts.map((part) => part.radius * horse.withers), record: horseRecord(horse), tack: tackRecord(horse) } : null,
    body: bodyRecord(S.bodyRecord, body),
    // (encoded now, as the fight is made: the block is what the man wore at the start, whatever the fight does to his inputs)
    dress: encodeDress(dressRecord(S.dressSource, body)),
    // (slice P1b, `kit`: the first man of a crowd colouring carries his full base record too, so the viewer can build his colouring's kit on it)
    base: full || (kit && colouring === index) ? baseRecord(S.baseSource, body) : null,
    template,
    // (G9a, v11: a crowd man the first of his crowdKey carries the crowd mesh's record; the rest are cut from his.)
    colouring,
    crowdBase: !full && colouring === index ? baseRecord(S.baseSource, body, true) : null,
  };
}

/** The weapon table: one entry per kind (and colour) any fighter holds, in the order first seen. */
function weaponIndex(table, weapon) {
  const key = `${weapon.kind}:${weapon.colour ?? ''}`;
  let at = table.keys.indexOf(key);
  if (at < 0) {
    at = table.keys.length;
    table.keys.push(key);
    table.entries.push({ kind: weapon.kind, radius: weapon.spec.radius ?? 0.012, length: weapon.spec.length ?? 1, colour: weapon.colour ? argb(weapon.colour) : 0 });
  }
  return at;
}

/** The shield table's entry for what a fighter holds: its kind and the paint it takes from his cloth (weaponview.js drawMounted), by index + 1. */
function shieldIndex(S, table, fighter) {
  const { kind, spec } = fighter.shield;
  const painted = spec.look === 'oval' || spec.look === 'germanic';
  const paint = painted ? S.outfitOf(fighter.body.inputs).look.armor?.cloth ?? null : null;
  const key = `${kind}:${paint ?? ''}`;
  let at = table.keys.indexOf(key);
  if (at < 0) {
    at = table.keys.length;
    table.keys.push(key);
    table.entries.push({ kind, paint: paint ? argb(paint) : 0 });
  }
  return at + 1;
}

const unit8 = (v) => Math.max(-127, Math.min(127, Math.round(v * 127)));

/** What updateArms reads of the page's view: no steel reflection, no camera light (so no glint of the blade). */
const pageView = { steelEnv: null, camera: { position: { x: 0, y: 0, z: 0 } }, battleFx: null };

/**
 * One fighter's drawing state as updateArms keeps it (`fighterView`): no scene, only what updateArms reads (his bones' frames, the layer that
 * shows him, a group to add the weapon to), and what it writes (`arms`: the weapon's matrix, the shield's).
 */
function armsView(fighter) {
  return { fighter, layers: { skin: { visible: true } }, group: { add() {}, remove() {} }, frames: null, stale: true, arms: undefined, baked: false };
}

// ---- The table entries, one by one (the header writes them in a row; the live stream sends each as it is first seen) ---------------

export function writeWeaponEntry(out, entry) {
  out.str(entry.kind);
  out.f32(entry.radius);
  out.f32(entry.length);
  out.u32(entry.colour);
}

export function writeShieldEntry(out, entry) {
  out.str(entry.kind);
  out.u32(entry.paint);
}

export function writeEventRecord(out, event) {
  out.u32(event.frame);
  out.u8(event.kind);
  out.i16(event.a);
  out.i16(event.b);
  out.u16(event.text);
  for (const v of event.point) out.i32(v);
}

// ---- The encoder ------------------------------------------------------------------------------------------------------------------

/**
 * The encoder of one fight, made from its world as made (before any step). `spec`: { title, key, place (the place the page draws it in, if
 * the spec names one), stride (source steps a frame: 1), live (a delta that does not fit makes the frame a keyframe instead of an error),
 * golden: { frames } (replay.mjs's golden and EXPR log: the sampled frames' integers and the faces' exact numbers) }.
 */
export function createEncoder(S, world, { title, key, place = undefined, stride = 1, live = false, golden = null, kit = false }) {
  const arena = arenaOf(world, 1);
  // (G8, v5: the place the page draws, for the places the viewer draws as the page does; their features are not recorded then.)
  arena.place = place ?? world.place ?? (world.arena.ring ? 'ring' : '');
  if (!PLACES_DRAWN.has(arena.place)) arena.place = '';
  else arena.features = [];
  // Who rides (and his horse) is fixed at the start: a rider thrown still has a horse, drawn riderless.
  const horses = world.fighters.map((fighter) => world.horses.find((horse) => horse.rider === fighter.id) ?? null);
  const templates = crowdTemplates(S.bodyRecord, world.fighters);
  const full = drawnInFull(S.bodyRecord, world.fighters);
  const colourings = crowdColourings(S.bodyRecord, world.fighters);
  const infos = world.fighters.map((fighter, index) => fighterInfo(S, fighter, horses[index], templates[index], full[index], colourings[index], index, kit));
  // (G5a, v7: each man's FACE record, cast in the page's order: main.js rebuildViews. facerecord.mjs.)
  const leads = new Set(['red', 'blue'].map((corner) => S.bodyRecord.leadOf(world.fighters, corner, 0)?.id));
  const faces = withPageSync(() => faceRecords(S.faceSource, world.fighters, { crowd: world.fighters.length > CROWD_DRAWING, leads }));
  faces.forEach((face, index) => { infos[index].face = face; });
  const table = { keys: [], entries: [] };
  // the shields held (a kind and the paint it takes: weaponview.js drawMounted), in the order first seen
  const shields = { keys: [], entries: [] };
  const armViews = world.fighters.map((fighter) => armsView(fighter));
  // (v8, G5c: each man drawn in full has his face's state, created as main.js does, from his id: the viewer derives `fearParts` from the id, which is his index.)
  // (the men with a base record: those drawn in full, and with `kit` the first of each crowd colouring; the reader gives a man an EXPR slot by his base record)
  const exprMen = world.fighters.map((_, index) => index).filter((index) => Boolean(infos[index].base));
  for (const index of exprMen) if (world.fighters[index].id !== index) throw new Error(`replay: fighter ${index} has id ${world.fighters[index].id}; the EXPR block's seeds are the indices`);
  const exprStates = exprMen.map((index) => newExpression(S.expr, world.fighters[index]));
  const exprBytesLog = [];
  const exprExact = [];

  /** The ARMS channels of a fighter now (the format's): updateArms run on him, its matrices read. */
  const armsChannels = (fighter, view, time) => {
    const points = S.arms.PARTICLES.map((_, index) => S.point(fighter.x, index));
    view.frames = S.arms.coherentFrames(S.arms.boneFrames(points, fighter.body), view.stale ? null : view.frames);
    view.stale = false;
    withPageSync(() => S.arms.updateArms(pageView, view, time));
    const out = [];
    const matrix = (object) => {
      // (none held: its origin at the right hand, as the tail and tip are; a jump across the arena would not fit a delta)
      if (!object) { for (let axis = 0; axis < 3; axis += 1) out.push(quantise(fighter.x[S.P.rHand * 3 + axis])); for (let i = 0; i < 6; i += 1) out.push(0); return; }
      const e = object.matrix.elements;
      for (const at of [12, 13, 14, 4, 5, 6, 8, 9, 10]) out.push(quantise(e[at]));
    };
    matrix(view.arms?.weapon);
    matrix(view.arms?.second?.weapon);
    const shield = view.arms?.shield;
    // (the shield's drawing is kept while he holds it: drawMounted drops it when he has none)
    if (fighter.shield && shield) {
      const e = shield.matrix.elements;
      for (const at of [8, 9, 10]) out.push(quantise(e[at]));
      out.push(shieldIndex(S, shields, fighter));
    } else out.push(0, 0, 0, 0);
    // (what the JS had, unquantised, for the tests: the golden file lists it with the sampled frames)
    if (golden) view.exact = { main: view.arms?.weapon ? [...view.arms.weapon.matrix.elements] : null, off: view.arms?.second?.weapon ? [...view.arms.second.weapon.matrix.elements] : null, shield: fighter.shield && shield ? [...shield.matrix.elements] : null };
    return out;
  };

  const previous = world.fighters.map((_, index) => new Int32Array(45 + 6 + 6 + 3 + (horses[index] ? horses[index].shape.parts.length * 6 + horses[index].shape.legs.length * 9 + 16 : 0) + ARMS_CHANNELS));
  const events = [];
  const impacts = [];
  const kinds = [];
  const texts = [''];
  const kindOf = (kind) => (kinds.includes(kind) ? kinds.indexOf(kind) : kinds.push(kind) - 1);
  const textOf = (text) => (texts.includes(text) ? texts.indexOf(text) : texts.push(text) - 1);
  let seen = 0;
  // the golden: the exact integers the JS had, at a few frames, for the C# reader's test (a round trip of the encoding)
  const sampleFrames = golden ? new Map([0, Math.floor((golden.frames - 1) / 3), golden.frames - 1].map((frame) => [frame, []])) : new Map();
  // (each fighter's record of the frame being written: flags, kinds, shield, channels)
  const rows = world.fighters.map(() => ({ flags: 0, main: 255, off: 255, shield: null, channel: null }));

  /** The world now as frame `frame` into `out`. Frame 0 and a keyframe (`key`, or, live, a delta that does not fit) are absolute. */
  const writeFrame = (frame, out, { key = false } = {}) => {
    world.fighters.forEach((fighter, index) => {
      const horse = horses[index];
      const channel = [];
      for (let i = 0; i < 45; i += 1) channel.push(quantise(fighter.x[i]));
      let flags = STATES[fighter.state] ?? 2;
      const held = (weapon) => weapon?.held && weapon.dir;
      const kindsAt = [255, 255];
      [fighter.weapon, fighter.offWeapon].forEach((weapon, slot) => {
        if (held(weapon)) {
          flags |= slot === 0 ? 4 : 8;
          kindsAt[slot] = weaponIndex(table, weapon);
          const hand = [0, 1, 2].map((axis) => fighter.x[S.P[`${weapon.main}Hand`] * 3 + axis]);
          const handle = typeof weapon.spec.handle === 'number' ? weapon.spec.handle : 0.12;
          const straight = [0, 1, 2].map((axis) => hand[axis] + weapon.dir[axis] * weapon.spec.length);
          // the physics' tip (a flexing staff bends), unless it is stale (a weapon not yet stepped holds the origin)
          const tip = weapon.tip && Math.hypot(weapon.tip[0] - straight[0], weapon.tip[1] - straight[1], weapon.tip[2] - straight[2]) < weapon.spec.length ? weapon.tip : straight;
          for (let axis = 0; axis < 3; axis += 1) channel.push(quantise(hand[axis] - weapon.dir[axis] * handle));
          for (let axis = 0; axis < 3; axis += 1) channel.push(quantise(tip[axis]));
        } else for (let i = 0; i < 6; i += 1) channel.push(quantise(fighter.x[S.P.rHand * 3 + (i % 3)]));
      });
      let shield = null;
      if (fighter.shield) {
        flags |= 16;
        const disc = S.shieldDisc(fighter);
        const sp = fighter.shield.spec;
        shield = { disc, hw: sp.shape ? sp.width / 2 : disc.radius, hh: sp.shape ? sp.height / 2 : disc.radius };
        if (sp.shape) flags |= 32;
        for (let axis = 0; axis < 3; axis += 1) channel.push(quantise(disc.centre[axis]));
      } else for (let i = 0; i < 3; i += 1) channel.push(quantise(fighter.x[S.P.lHand * 3 + i]));
      if (horse) {
        if (fighter.mount === horse) flags |= 64;
        if (horse.state !== 'up') flags |= 128;
        for (const capsule of horse.capsules.slice(0, horse.shape.parts.length)) for (const end of [capsule.a, capsule.b]) for (let axis = 0; axis < 3; axis += 1) channel.push(quantise(end[axis]));
        for (const leg of horse.shape.legs) for (const joint of ['root', 'knee', 'hoof']) for (let axis = 0; axis < 3; axis += 1) channel.push(quantise(horse.legs[leg.key][joint][axis]));
        // (v3: the horse's pose, horserecord.mjs)
        channel.push(...horsePose(horse));
      }
      // (v3: where the weapons and the shield are drawn)
      channel.push(...armsChannels(fighter, armViews[index], world.time));
      sampleFrames.get(frame)?.push({ flags, main: kindsAt[0], off: kindsAt[1], channels: channel.slice(), arms: armViews[index].exact });
      if (channel.length !== previous[index].length) throw new Error(`replay: fighter ${index} has ${channel.length} channels, expected ${previous[index].length}`);
      Object.assign(rows[index], { flags, main: kindsAt[0], off: kindsAt[1], shield, channel });
    });
    // Absolute (frame 0, a keyframe), or deltas: a delta that does not fit an i16 is an error in a file, a keyframe live.
    let absolute = frame === 0 || key;
    if (!absolute) {
      for (let index = 0; index < rows.length && !absolute; index += 1) {
        const { channel } = rows[index];
        for (let i = 0; i < channel.length; i += 1) {
          const delta = channel[i] - previous[index][i];
          if (delta <= 32767 && delta >= -32768) continue;
          if (!live) throw new Error(`replay: frame ${frame} fighter ${index} channel ${i} moved ${delta * QUANTUM} m in one frame`);
          absolute = true;
          break;
        }
      }
    }
    rows.forEach(({ flags, main, off, shield, channel }, index) => {
      out.u8(flags);
      out.u8(main);
      out.u8(off);
      if (shield) {
        for (let axis = 0; axis < 3; axis += 1) out.i8(unit8(shield.disc.normal[axis]));
        for (let axis = 0; axis < 3; axis += 1) out.i8(unit8(shield.disc.up[axis]));
        out.u8(Math.min(255, Math.round(shield.hw * 100)));
        out.u8(Math.min(255, Math.round(shield.hh * 100)));
      } else for (let i = 0; i < 8; i += 1) out.u8(0);
      const last = previous[index];
      for (let i = 0; i < channel.length; i += 1) {
        if (absolute) out.i32(channel[i]);
        else out.i16(channel[i] - last[i]);
        last[i] = channel[i];
      }
    });
    // (v8: the EXPR block, after the last fighter. Frame 0 is the state as created; each later frame steps the face by the frame's own time.)
    const exact = [];
    exprMen.forEach((index, at) => {
      const frameValues = exprFrame(S.expr, exprStates[at], world.fighters[index], world, frame === 0 ? 0 : stride / STEP_HZ);
      writeExpr(out, frameValues);
      if (golden) {
        exprBytesLog.push(...exprBytes(frameValues));
        exact.push({ weights: frameValues.weights.slice(), rig: { ...frameValues.rig } });
      }
    });
    if (golden && (frame % 10 === 0 || frame === golden.frames - 1)) exprExact.push({ frame, men: exact });
    return absolute;
  };

  /** The world's new events since the last call, the kept ones logged as first shown by `frame`; returns the index of the first new one. */
  const collect = (frame) => {
    const from = events.length;
    for (; seen < world.events.length; seen += 1) {
      const event = world.events[seen];
      if (!KEPT.has(event.kind)) continue;
      // (v7: a dress event is about the man it happened to, `fighter`; his attacker, if any, is not recorded)
      const dress = DRESS_EVENTS.has(event.kind);
      const a = dress ? event.fighter ?? -1 : event.attacker ?? event.fighter ?? -1;
      const b = dress ? -1 : event.defender ?? event.other ?? -1;
      const effect = dress ? dressEventText(event) : event.effects?.[0] ?? event.target ?? '';
      const point = event.point ?? [0, 0, 0];
      events.push({ frame, kind: kindOf(event.kind), a, b, text: textOf(String(effect)), point: point.map(quantise) });
      impacts.push(impactOf(event));
    }
    return from;
  };

  /** "HRPL" to the end of the FIGHTERS block, `frames` the frame count, the tables as they stand now. Returns where WEAPONS' count is. */
  const writeHeader = (out, frames) => {
    out.latin1('HRPL');
    out.u16(HRPL_VERSION);
    out.u16(0);
    out.f32(STEP_HZ);
    out.u16(stride);
    out.u32(frames);
    out.f32(QUANTUM);
    out.str(title);
    out.str(key);
    out.f32(arena.halfX);
    out.f32(arena.halfZ);
    out.u8(arena.ring ? 1 : 0);
    out.f32(arena.groundY);
    out.u32(arena.ground);
    out.u32(arena.sky);
    out.u16(arena.features.length);
    for (const feature of arena.features) {
      out.u8(feature.kind);
      for (const v of feature.p0) out.f32(v);
      for (const v of feature.p1) out.f32(v);
      out.f32(feature.radius);
      out.u32(feature.colour);
    }
    out.str(arena.place);
    const tablesAt = out.at;
    out.u8(table.entries.length);
    for (const entry of table.entries) writeWeaponEntry(out, entry);
    out.u8(shields.entries.length);
    for (const entry of shields.entries) writeShieldEntry(out, entry);
    out.u16(infos.length);
    for (const info of infos) {
      out.str(info.name);
      out.str(info.style);
      out.u8(info.corner);
      for (const colour of [info.cornerColour, info.skin, info.cloth, info.legs, info.armour, info.helm]) out.u32(colour);
      for (const r of info.radii) out.f32(r);
      if (info.horse) {
        out.u8(1);
        out.u32(info.horse.coat);
        out.f32(info.horse.withers);
        out.u8(info.horse.capsules);
        out.u8(info.horse.legs);
        for (const r of info.horse.radii) out.f32(r);
      } else out.u8(0);
      // BODY (v2)
      const { body: b } = info;
      out.u8(b.flags);
      out.u16(info.template);
      for (const v of [...b.breastplate, b.heightM, b.neckIndex, ...b.lengths, ...b.segments.flat()]) out.f64(v);
      // BASE (v3)
      if (info.base) {
        out.u8(1);
        for (const v of [...baseScalars(info.base), ...info.base.rings]) out.f64(v);
      } else out.u8(0);
      // HORSE (v4, horserecord.mjs)
      if (info.horse) {
        const h = info.horse.record;
        out.u16(h.id);
        out.str(h.breed);
        out.str(h.barding);
        out.str(h.coat);
        out.u8(h.caparison);
        out.u8(h.robot);
        out.f32(h.gallop);
      }
      // OUTFIT (v7, dressrecord.mjs)
      out.bytes(info.dress);
      // FACE (v9, facerecord.mjs)
      writeFace(out, info.face);
      // TACK (v10, horsetackrecord.mjs): after FACE
      if (info.horse) writeTack(out, info.horse.tack);
      // CROWD (v11, bodyrecord.mjs writeCrowd): the last of the header
      writeCrowd(out, info.colouring, info.crowdBase);
    }
    return tablesAt;
  };

  /** EVENTS, the kinds, the strings, IMPACT (v12, impactrecord.mjs: one record for each event, in its order). */
  const writeTrailer = (out) => {
    out.u32(events.length);
    for (const event of events) writeEventRecord(out, event);
    out.u8(kinds.length);
    for (const kind of kinds) out.str(kind);
    out.u16(texts.length);
    for (const text of texts) out.str(text);
    writeImpacts(out, impacts);
  };

  return {
    title, key, arena, infos, horses, exprMen,
    weapons: table.entries, shields: shields.entries, kinds, texts, events, impacts,
    collect, writeFrame, writeHeader, writeTrailer,
    golden: (frames) => ({
      key, frames, fighters: infos.length, quantum: QUANTUM, stride,
      weapons: table.entries.map((entry) => entry.kind),
      events: events.map((event) => ({ frame: event.frame, kind: kinds[event.kind], a: event.a, b: event.b, text: texts[event.text], point: event.point })),
      samples: [...sampleFrames].map(([frame, list]) => ({ frame, fighters: list })),
    }),
    // (what the JS had for the EXPR blocks, for golden/faceexpr.mjs: every frame's bytes, and the exact numbers every tenth frame)
    expr: (frames, bytesOf) => ({ men: exprMen, frames, bytes: bytesOf(exprBytesLog.map((v) => v & 255)), exact: exprExact }),
  };
}

// ---- The wounds side file (WNDS v1: woundrecord.mjs documents it) -------------------------------------------------------------------

export const WOUNDS_MAGIC = 'WNDS';
export const WOUNDS_VERSION = 1;
/** The events whose numbers are kept (consumeEvents reads them for blood and marks). */
export const WOUND_EVENTS = new Set(['landed', 'blocked', 'bladeBlock', 'severed']);
export const WOUND_FLAG = { weapon: 1, bleeds: 2, severed: 4, haft: 8, bone: 16, deepCut: 32, trunk: 64 };

const num = (value) => (typeof value === 'number' ? value : NaN);

/** The numbers of one event of WOUND_EVENTS (null for another), its frame and its men as the replay keeps them (replay.mjs collect). */
export function woundDetail(event, frame) {
  if (!WOUND_EVENTS.has(event.kind)) return null;
  const effects = event.effects ?? [];
  const severed = event.kind === 'severed';
  let flags = 0;
  if (event.weapon) flags |= WOUND_FLAG.weapon;
  if (event.bleeds) flags |= WOUND_FLAG.bleeds;
  if (event.severed && !severed) flags |= WOUND_FLAG.severed;
  if (event.haft) flags |= WOUND_FLAG.haft;
  if (event.lodged?.bone || effects.includes('the bone cut into')) flags |= WOUND_FLAG.bone;
  if (effects.includes('deep cut')) flags |= WOUND_FLAG.deepCut;
  if (severed && event.trunk) flags |= WOUND_FLAG.trunk;
  const vector = (v) => (Array.isArray(v) && v.length === 3 ? v.map(Number) : null);
  return {
    frame,
    kind: event.kind,
    a: severed ? event.fighter ?? -1 : event.attacker ?? event.fighter ?? -1,
    b: severed ? -1 : event.defender ?? event.other ?? -1,
    point: vector(event.point) ?? [0, 0, 0],
    flags,
    target: severed ? '' : String(event.target ?? ''),
    numbers: [event.cut, event.pierce, event.energy, event.harm, event.impulse, event.speed, event.edgeShare].map(num),
    normal: vector(event.normal),
    edge: vector(event.edge),
    travel: vector(event.travel),
    joint: severed ? String(event.joint ?? '') : '',
    side: severed ? String(event.side ?? '') : '',
    debris: severed && typeof event.debris === 'number' ? event.debris : 65535,
  };
}

/** One WNDS event record (the file's and the live wounds packet's). */
export function writeWoundEvent(out, d) {
  out.u32(d.frame);
  out.str(d.kind);
  out.i16(d.a);
  out.i16(d.b);
  for (const value of d.point) out.f64(value);
  out.u8(d.flags);
  out.str(d.target);
  for (const value of d.numbers) out.f64(value);
  out.u8((d.normal ? 1 : 0) | (d.edge ? 2 : 0) | (d.travel ? 4 : 0));
  for (const v of [d.normal, d.edge, d.travel]) if (v) for (const value of v) out.f64(value);
  if (d.kind === 'severed') {
    out.str(d.joint);
    out.str(d.side);
    out.u16(d.debris);
  }
}

/** A severed piece's static record (WNDS' piece before its `first` and its rows). */
export function writePieceStatic(out, piece) {
  out.u16(piece.id);
  out.u16(piece.owner);
  out.str(piece.joint);
  out.str(piece.side);
  out.f64(piece.radius);
  for (const value of piece.cut) out.f64(value);
}

/**
 * The log of a run: frame(frame) after each frame's steps (frame 0: the world as made), which also returns what the frame added (the live
 * wounds packet's: { events, lost, pieces: [{ piece, row, fresh }] }); `keep: false` keeps nothing for a file (the live sidecar's).
 */
export function woundLog(world, bloodMl, { keep = true } = {}) {
  const fighters = world.fighters.map((fighter) => ({ ml: bloodMl(fighter), lost: [] }));
  const events = [];
  const pieces = new Map();
  let seen = 0;
  return {
    frames: 0,
    fighters,
    frame(frame) {
      const fresh = [];
      for (; seen < world.events.length; seen += 1) {
        const detail = woundDetail(world.events[seen], frame);
        if (!detail) continue;
        fresh.push(detail);
        if (keep) events.push(detail);
      }
      const lost = world.fighters.map((fighter) => fighter.bloodLost ?? 0);
      if (keep) lost.forEach((value, index) => fighters[index].lost.push(value));
      const rows = [];
      for (const debris of world.debris ?? []) {
        if (debris.kind !== 'piece') continue;
        let piece = pieces.get(debris.id);
        const isNew = !piece;
        if (!piece) pieces.set(debris.id, (piece = { id: debris.id, owner: debris.owner ?? 0, joint: debris.joint ?? '', side: debris.side ?? '', radius: debris.radius, cut: debris.cut.slice(), first: frame, at: [] }));
        const row = [...debris.x, ...debris.q];
        if (keep) piece.at.push(row);
        rows.push({ piece, row, fresh: isNew });
      }
      this.frames = frame + 1;
      return { frame, events: fresh, lost, pieces: rows };
    },
    /** The WNDS file's bytes, raw (woundrecord.mjs gzips them). */
    raw(key) {
      const out = new Writer(1 << 16);
      out.latin1(WOUNDS_MAGIC);
      out.u16(WOUNDS_VERSION);
      out.str(key);
      out.u32(this.frames);
      out.u16(fighters.length);
      for (const fighter of fighters) {
        out.f64(fighter.ml);
        const bleeds = fighter.lost.some((value) => value !== 0);
        out.u8(bleeds ? 1 : 0);
        if (bleeds) for (const value of fighter.lost) out.f64(value);
      }
      out.u32(events.length);
      for (const d of events) writeWoundEvent(out, d);
      out.u16(pieces.size);
      for (const piece of pieces.values()) {
        writePieceStatic(out, piece);
        out.u32(piece.first);
        out.u32(piece.at.length);
        for (const row of piece.at) for (const value of row) out.f64(value);
      }
      return out.done();
    },
  };
}
