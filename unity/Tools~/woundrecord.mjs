// What the Unity port's blood and wounds (slice FX-B: unity/Assets/Hacs/Viewer/Showcase/Fx/Blood) need of a recorded fight that the replay
// does not hold, written beside each replay as unity/Assets/Hacs/Viewer/Showcase/Fx/Blood/Wounds/<fight>.wounds.bytes (one gzip stream).
// The fight is run as replay.mjs runs it (its own `fights`, think then step at 1/60 s, nothing else), so the file is of the replay's own run;
// --check runs it again and compares, and checks that the frames match the replay's. Node 22, no change to src/.
//
//   node unity/Tools~/woundrecord.mjs               every replay the recorder keeps
//   node unity/Tools~/woundrecord.mjs --fight duel  one
//   node unity/Tools~/woundrecord.mjs --check       each built again and compared byte for byte with the file (exit 1 if one differs)
//
// (A side file, not an HRPL block: HRPL v12 would fail the tests that pin the pilots at v11, which this slice may not change. The lead may
// fold it into HRPL at merge: the layout below is a block as it stands.)
//
// The page draws blood and the marks of harm from three things the simulation keeps (main.js consumeEvents :2402-2482, weaponview.js
// woundBlood :3569, severView :2758-2772, updateBlood :3593; bloodview.js bloodBodies :523; markview.js markOfBlow :325, markSpatter :369):
//   1. each man's blood lost, a share of his blood (fighter.bloodLost), and how much blood he has (maiming.js bloodMl(fighter), ml);
//   2. what each blow did: its cut, pierce and energy, whether it bleeds, where it struck (target), its contact's normal, the edge's line and
//      the blade's travel (the replay's events keep only the kind, the two men, the first effect and the point);
//   3. a severed part's piece (world.debris 'piece'): where it flies and lies (x, q), its cut face (`cut`, the piece's own vector to its cut
//      end; `radius`), which spurts as it flies (weaponview.js updateBlood's 'piece' emitter).
//
// The layout (little-endian):
//   "WNDS" u16 version (1), str key, u32 frames, u16 fighters
//   for each fighter: f64 bloodMl, u8 bleeds (0: bloodLost is 0 at every frame, nothing follows), then f64 bloodLost for every frame
//   u32 events, each (every landed, blocked, bladeBlock and severed event of the world, in its order):
//     u32 frame (the replay's: the frame that first shows it), str kind, i16 a, i16 b (as the replay keeps them: replay.mjs collect), f64 point[3]
//     u8 flags   1 weapon, 2 bleeds, 4 severed (a part came off with this blow), 8 haft, 16 the bone reached (event.lodged.bone, or its effects
//                say 'the bone cut into'), 32 its effects say 'deep cut', 64 a trunk cut through (a 'severed' event's `trunk`)
//     str target (the capsule struck: 'trunk', 'head', 'lUpperArm', ...; a severed event's: '')
//     f64 cut, pierce, energy, harm, impulse, speed, edgeShare (NaN: the event has none)
//     u8 vectors (1 normal, 2 edge, 4 travel), then f64[3] of each present, in that order
//     (severed only) str joint, str side, u16 debris (its id; 65535: none)
//   u16 pieces (the 'piece' debris), each: u16 id, u16 owner, str joint, str side, f64 radius, f64 cut[3], u32 first (the frame that first
//     shows it), u32 frames, then for each frame f64 x[3], f64 q[4] (x y z w)
// Every number is the JS's own double, in the JS's axes.

import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';

export const WOUNDS_MAGIC = 'WNDS';
export const WOUNDS_VERSION = 1;
/** The events whose numbers are kept (consumeEvents reads them for blood and marks). */
export const WOUND_EVENTS = new Set(['landed', 'blocked', 'bladeBlock', 'severed']);
export const WOUND_FLAG = { weapon: 1, bleeds: 2, severed: 4, haft: 8, bone: 16, deepCut: 32, trunk: 64 };

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
export const WOUNDS_DIR = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Showcase', 'Fx', 'Blood', 'Wounds');
const STEP_HZ = 60;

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

/** The log of a run: frame(frame) after each frame's steps (frame 0: the world as made). */
export function woundLog(world, bloodMl) {
  const fighters = world.fighters.map((fighter) => ({ ml: bloodMl(fighter), lost: [] }));
  const events = [];
  const pieces = new Map();
  let seen = 0;
  return {
    frames: 0,
    frame(frame) {
      for (; seen < world.events.length; seen += 1) {
        const detail = woundDetail(world.events[seen], frame);
        if (detail) events.push(detail);
      }
      world.fighters.forEach((fighter, index) => fighters[index].lost.push(fighter.bloodLost ?? 0));
      for (const debris of world.debris ?? []) {
        if (debris.kind !== 'piece') continue;
        let piece = pieces.get(debris.id);
        if (!piece) pieces.set(debris.id, (piece = { id: debris.id, owner: debris.owner ?? 0, joint: debris.joint ?? '', side: debris.side ?? '', radius: debris.radius, cut: debris.cut.slice(), first: frame, at: [] }));
        piece.at.push([...debris.x, ...debris.q]);
      }
      this.frames = frame + 1;
    },
    bytes(key) {
      const parts = [];
      const b = (n, write) => { const buffer = Buffer.alloc(n); write(buffer); parts.push(buffer); };
      const u8 = (v) => b(1, (x) => x.writeUInt8(v));
      const u16 = (v) => b(2, (x) => x.writeUInt16LE(v));
      const i16 = (v) => b(2, (x) => x.writeInt16LE(v));
      const u32 = (v) => b(4, (x) => x.writeUInt32LE(v >>> 0));
      const f64 = (v) => b(8, (x) => x.writeDoubleLE(v));
      const str = (s) => { const bytes = Buffer.from(String(s), 'utf8').subarray(0, 255); u8(bytes.length); parts.push(bytes); };
      parts.push(Buffer.from(WOUNDS_MAGIC, 'latin1'));
      u16(WOUNDS_VERSION);
      str(key);
      u32(this.frames);
      u16(fighters.length);
      for (const fighter of fighters) {
        f64(fighter.ml);
        const bleeds = fighter.lost.some((value) => value !== 0);
        u8(bleeds ? 1 : 0);
        if (bleeds) for (const value of fighter.lost) f64(value);
      }
      u32(events.length);
      for (const d of events) {
        u32(d.frame);
        str(d.kind);
        i16(d.a);
        i16(d.b);
        for (const value of d.point) f64(value);
        u8(d.flags);
        str(d.target);
        for (const value of d.numbers) f64(value);
        u8((d.normal ? 1 : 0) | (d.edge ? 2 : 0) | (d.travel ? 4 : 0));
        for (const v of [d.normal, d.edge, d.travel]) if (v) for (const value of v) f64(value);
        if (d.kind === 'severed') {
          str(d.joint);
          str(d.side);
          u16(d.debris);
        }
      }
      u16(pieces.size);
      for (const piece of pieces.values()) {
        u16(piece.id);
        u16(piece.owner);
        str(piece.joint);
        str(piece.side);
        f64(piece.radius);
        for (const value of piece.cut) f64(value);
        u32(piece.first);
        u32(piece.at.length);
        for (const row of piece.at) for (const value of row) f64(value);
      }
      return gzipSync(Buffer.concat(parts), { level: 9 });
    },
  };
}

/** A wounds file read back (for the golden tool): as written. */
export function readWounds(file) {
  const raw = gunzipSync(file);
  let at = 0;
  const f64 = () => { const v = raw.readDoubleLE(at); at += 8; return v; };
  const u8 = () => raw.readUInt8(at++);
  const u16 = () => { const v = raw.readUInt16LE(at); at += 2; return v; };
  const i16 = () => { const v = raw.readInt16LE(at); at += 2; return v; };
  const u32 = () => { const v = raw.readUInt32LE(at); at += 4; return v; };
  const str = () => { const n = u8(); const s = raw.toString('utf8', at, at + n); at += n; return s; };
  if (raw.toString('latin1', 0, 4) !== WOUNDS_MAGIC) throw new Error('woundrecord: not a wounds file');
  at = 4;
  if (u16() !== WOUNDS_VERSION) throw new Error('woundrecord: another version');
  const key = str();
  const frames = u32();
  const fighters = [];
  for (let n = u16(), i = 0; i < n; i += 1) {
    const ml = f64();
    const lost = new Float64Array(frames);
    if (u8()) for (let k = 0; k < frames; k += 1) lost[k] = f64();
    fighters.push({ ml, lost });
  }
  const events = [];
  for (let n = u32(), i = 0; i < n; i += 1) {
    const d = { frame: u32(), kind: str(), a: i16(), b: i16(), point: [f64(), f64(), f64()], flags: u8(), target: str(), numbers: [f64(), f64(), f64(), f64(), f64(), f64(), f64()] };
    const has = u8();
    d.normal = has & 1 ? [f64(), f64(), f64()] : null;
    d.edge = has & 2 ? [f64(), f64(), f64()] : null;
    d.travel = has & 4 ? [f64(), f64(), f64()] : null;
    if (d.kind === 'severed') { d.joint = str(); d.side = str(); d.debris = u16(); }
    events.push(d);
  }
  const pieces = [];
  for (let n = u16(), i = 0; i < n; i += 1) {
    const piece = { id: u16(), owner: u16(), joint: str(), side: str(), radius: f64(), cut: [f64(), f64(), f64()], first: u32() };
    const length = u32();
    piece.at = [];
    for (let k = 0; k < length; k += 1) piece.at.push([f64(), f64(), f64(), f64(), f64(), f64(), f64()]);
    pieces.push(piece);
  }
  return { key, frames, fighters, events, pieces };
}

/** One fight's wounds file, run as replay.mjs record() runs it (its spec's make, think then step at 1/60 s, stride 1). */
export function woundsOf(S, bloodMl, spec, key) {
  const { world, think } = spec.make();
  const log = woundLog(world, bloodMl);
  log.frame(0);
  for (let frame = 1; frame <= spec.steps; frame += 1) {
    think(world, 1 / STEP_HZ);
    S.step(world, 1 / STEP_HZ);
    log.frame(frame);
  }
  return log.bytes(key);
}

async function main() {
  const { fights, loadSource, REPLAYS } = await import('./replay.mjs');
  const S = await loadSource();
  const { bloodMl } = await import('../../src/maiming.js');
  const at = process.argv.indexOf('--fight');
  const keys = at >= 0 ? [process.argv[at + 1]] : REPLAYS;
  const check = process.argv.includes('--check');
  let bad = 0;
  mkdirSync(WOUNDS_DIR, { recursive: true });
  for (const key of keys) {
    const bytes = woundsOf(S, bloodMl, fights(S)[key], key);
    const file = join(WOUNDS_DIR, `${key}.wounds.bytes`);
    if (check) {
      const same = existsSync(file) && readFileSync(file).equals(bytes);
      if (!same) bad += 1;
      console.log(`${key}: ${bytes.length} bytes, ${same ? 'same as the file on disk' : 'DIFFERENT or missing'}`);
    } else {
      writeFileSync(file, bytes);
      const read = readWounds(bytes);
      console.log(`${key}: ${read.frames} frames, ${read.events.length} wound events, ${read.fighters.filter((f) => f.lost.some((v) => v)).length} bleeding, ${read.pieces.length} pieces, ${bytes.length} bytes`);
    }
  }
  if (check) process.exit(bad ? 1 : 0);
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) await main();
