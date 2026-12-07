// B2's harness (the frame producer, FP: unity/Docs~/lead/ENGINE-ROADMAP.md 3.1): for chosen frames of the eight replays (replay.mjs REPLAYS), the
// world at that frame in ORC's form (the probe root between steps: what the C# codec loads, live/orc.mjs) and the records replay.mjs's encoder
// (hrpl.mjs createEncoder) writes for that frame, byte for byte, with the encoder's own state before the frame, so a C# producer given that world
// and that state must write the same bytes. The C# side is Sim/Tests/Frames (FrameRecordTests). Node 22, no change to src/ or to the encoder:
// the fight is run as replay.mjs record() runs it (make, then think and step at 1/60 s, collect then writeFrame each frame), and what the
// encoder keeps between frames is read from outside (the arms views it hands to updateArms, the face states it makes with createExpression, the
// channels decoded from the bytes it wrote) or kept beside it (the weapon and shield tables' keys, each checked against the encoder's own).
//
//   node unity/Tools~/golden/frames.mjs            every replay, into unity/Assets/Hacs/Sim/Tests/Probes~/b2-frames (each fight in a process of its own)
//   node unity/Tools~/golden/frames.mjs --check    the same into a temporary directory, compared with the committed files (exit 1 if one differs)
//   node unity/Tools~/golden/frames.mjs --fight duel [--out DIR]    one fight
//
// Per fight, <fight>/frames.json.gz:
//   { version, fight, stride, frames (the fight's frame count), fighters, men (EXPR men), layout: per fighter the channel counts of its sections
//     [particles 45, held 12 (main tail tip, off tail tip), shield 3, horse, arms 22],
//     header: { bytes (base64: "HRPL" .. FIGHTERS, as writeHeader writes it after the last frame), tablesAt, blocks: [{ fighter, kind, at, length }] },
//     chosen: [{ frame, world (the file), time, state (the encoder's before collect(frame)), bytes (what it wrote for the frame), events, feel, look }] }
// and <fight>/frame<k>.world.json.gz: the probe root at that frame (ORC's form: snapshotWorld of { world, engine, memo } between steps).
// Every double of the encoder's state is its float64 bits as 16 hex digits (`#` first), so -Infinity, -0 and NaN keep their bits.

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..', '..');
const SELF = fileURLToPath(import.meta.url);
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b2-frames');
// (the data format's version, which the C# reader (Foundation's Data.Parse) holds at 1 for every data file: not the harness's own edition)
export const FRAMES_VERSION = 1;
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

// ---- Exact values ------------------------------------------------------------------------------------------------------------------

const bitsView = new DataView(new ArrayBuffer(8));
const hex = (value) => {
  bitsView.setFloat64(0, value);
  return `#${bitsView.getBigUint64(0).toString(16).padStart(16, '0')}`;
};

/** A plain value with every number as its bits; functions and three.js meshes left out (`skip` names keys not to follow). */
function exact(value, skip = new Set()) {
  if (typeof value === 'number') return hex(value);
  if (value === null || value === undefined) return null;
  if (typeof value === 'string') {
    if (value.startsWith('#')) throw new Error(`frames: a string starting with # in the state: ${value}`);
    return value;
  }
  if (typeof value === 'boolean') return value;
  if (typeof value === 'function') return undefined;
  if (Array.isArray(value) || ArrayBuffer.isView(value)) return Array.from(value, (item) => exact(item, skip));
  const out = {};
  for (const [key, item] of Object.entries(value)) {
    if (skip.has(key)) continue;
    const written = exact(item, skip);
    if (written !== undefined) out[key] = written;
  }
  return out;
}

const b64 = (bytes) => Buffer.from(bytes).toString('base64');

// ---- One fight, in this process -------------------------------------------------------------------------------------------------------

/**
 * The frames recorded of a fight of `frames` frames whose kept events first show at `firsts`: the start, spread, each kind's first (some),
 * and every frame whose writing grew the weapon or shield table (`tableFirsts`), so the header's WEAPONS and SHIELDS blocks are made by the
 * C# from the weapons and shields themselves, each where it was first seen (part 2).
 */
export function chooseFrames(frames, firsts, battle, tableFirsts = []) {
  const spread = battle ? [0, 1, Math.floor(frames / 2), frames - 1] : [0, 1, 2, Math.floor(frames / 4), Math.floor(frames / 2), Math.floor((3 * frames) / 4), frames - 1];
  const extra = firsts.filter((frame) => !spread.includes(frame)).slice(0, battle ? 2 : 6);
  return [...new Set([...spread, ...extra, ...tableFirsts])].filter((frame) => frame >= 0 && frame < frames).sort((a, b) => a - b);
}

async function runOne(fight, outDir, scout) {
  await import('../probe/register.mjs');
  const hrpl = await import('../hrpl.mjs');
  const { createEncoder, loadSource, STEP_HZ, Writer, writeEventRecord, writeWeaponEntry, writeShieldEntry, woundLog, writeWoundEvent, ARMS_CHANNELS, KEPT } = hrpl;
  const S = await loadSource();
  const { fights } = await import('../replay.mjs');
  const { writeFace } = await import('../facerecord.mjs');
  const { writeTack } = await import('../horsetackrecord.mjs');
  const { writeCrowd, baseScalars } = await import('../bodyrecord.mjs');
  const { writeImpacts } = await import('../impactrecord.mjs');
  const { feelRecord } = await import('../live/feel.mjs');
  const { lookBlow } = await import('../live/look.mjs');
  const { bloodMl } = await import('../../../src/maiming.js');
  const { HITFEEL } = await import('../../../src/hitfeel.js');
  const spec = fights(S)[fight];
  if (!spec) throw new Error(`frames: no fight ${fight}`);

  // What the encoder keeps between frames, seen from outside: the arms view of each man (as it is handed to updateArms) and the face states (as made).
  const armsViews = new Map();
  const updateArms = S.arms.updateArms;
  S.arms = { ...S.arms, updateArms: (page, view, time) => { armsViews.set(view.fighter, view); return updateArms(page, view, time); } };
  const exprStates = [];
  const createExpression = S.expr.createExpression;
  S.expr = { ...S.expr, createExpression: (seed) => { const state = createExpression(seed); exprStates.push(state); return state; } };

  const { world, think } = spec.make();
  const total = spec.steps;
  const frames = total + 1;
  const encoder = createEncoder(S, world, { title: spec.title, key: fight, place: spec.place, stride: 1, golden: null });
  const wounds = woundLog(world, bloodMl, { keep: false });
  const horses = encoder.horses;
  // (the mount each man was given as the fight was made, as an index in world.horses: who rides is fixed at the start)
  const mounts = horses.map((horse) => (horse ? world.horses.indexOf(horse) : -1));
  const layout = world.fighters.map((_, index) => [45, 12, 3, horses[index] ? horses[index].shape.parts.length * 6 + horses[index].shape.legs.length * 9 + 16 : 0, ARMS_CHANNELS]);
  const counts = layout.map((sections) => sections.reduce((a, b) => a + b, 0));
  const exprMen = encoder.exprMen;

  // The tables' keys, kept beside the encoder's as hrpl.mjs weaponIndex and shieldIndex make them (checked against its entries after each frame).
  const weaponKeys = [];
  const shieldKeys = [];
  const keepTables = () => {
    for (const fighter of world.fighters) {
      for (const weapon of [fighter.weapon, fighter.offWeapon]) {
        if (!(weapon?.held && weapon.dir)) continue;
        const key = `${weapon.kind}:${weapon.colour ?? ''}`;
        if (!weaponKeys.includes(key)) weaponKeys.push(key);
      }
      const view = armsViews.get(fighter);
      if (fighter.shield && view?.arms?.shield) {
        const { kind, spec: shieldSpec } = fighter.shield;
        const painted = shieldSpec.look === 'oval' || shieldSpec.look === 'germanic';
        const paint = painted ? S.outfitOf(fighter.body.inputs).look.armor?.cloth ?? null : null;
        const key = `${kind}:${paint ?? ''}`;
        if (!shieldKeys.includes(key)) shieldKeys.push(key);
      }
    }
    if (weaponKeys.length !== encoder.weapons.length || shieldKeys.length !== encoder.shields.length) throw new Error(`frames: ${fight}: the tables kept beside the encoder's differ (${weaponKeys.length}/${encoder.weapons.length} weapons, ${shieldKeys.length}/${encoder.shields.length} shields)`);
    weaponKeys.forEach((key, index) => { if (!key.startsWith(`${encoder.weapons[index].kind}:`)) throw new Error(`frames: ${fight}: weapon ${index} is ${encoder.weapons[index].kind}, kept ${key}`); });
  };

  // The channels as they stand after each frame (decoded from the bytes the encoder wrote): the deltas' base.
  let previous = null;
  const decode = (bytes, frame) => {
    const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
    let at = 0;
    const now = [];
    const records = [];
    world.fighters.forEach((_, index) => {
      const start = at;
      at += 11;
      const channels = [];
      for (let i = 0; i < counts[index]; i += 1) {
        if (frame === 0) { channels.push(view.getInt32(at, true)); at += 4; }
        else { channels.push(previous[index][i] + view.getInt16(at, true)); at += 2; }
      }
      now.push(channels);
      records.push({ at: start, length: at - start });
    });
    const expr = { at, length: exprMen.length * 15 };
    at += expr.length;
    if (at !== bytes.length) throw new Error(`frames: ${fight} frame ${frame}: decoded ${at} of ${bytes.length} bytes`);
    return { now, records, expr };
  };

  const kept = new Map();
  const armsState = (fighter) => {
    const view = armsViews.get(fighter);
    const slot = (arms) => (arms ? { weapon: Boolean(arms.weapon), edge: arms.edge ? exact([arms.edge.x, arms.edge.y, arms.edge.z]) : null, edgeAt: arms.edgeAt === undefined ? null : exact(arms.edgeAt) } : null);
    if (!view) return { made: false };
    return { made: true, stale: view.stale, frames: exact(view.frames), main: slot(view.arms), off: slot(view.arms?.second), shield: Boolean(view.arms?.shield) };
  };

  const firsts = [];
  const tableFirsts = [];
  const seenKinds = new Set();
  const chosen = scout ? new Set() : new Set(JSON.parse(argument('--frames') ?? '[]'));
  const fightDir = outDir ? join(outDir, fight) : null;
  if (fightDir && !scout) {
    rmSync(fightDir, { recursive: true, force: true });
    mkdirSync(fightDir, { recursive: true });
  }
  let probe = null;
  if (!scout) {
    const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
    const { tablePaths, withTables } = await import('../probe/identity.mjs');
    const FIELDS = readProbeFields();
    const PATHS = await tablePaths();
    probe = () => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'between', undefined, FIELDS), PATHS)));
  }
  let eventsSeen = 0;
  for (let frame = 0; frame < frames; frame += 1) {
    if (frame > 0) {
      think(world, 1 / STEP_HZ);
      S.step(world, 1 / STEP_HZ);
    }
    const wanted = chosen.has(frame);
    const state = wanted ? {
      weapons: weaponKeys.slice(), shields: shieldKeys.slice(),
      previous: previous ? previous.map((channels) => channels.slice()) : null,
      arms: world.fighters.map(armsState),
      expr: exprStates.map((expression) => exact(expression)),
      kinds: encoder.kinds.slice(), texts: encoder.texts.slice(), seen: eventsSeen,
    } : null;
    const from = encoder.collect(frame);
    const out = new Writer(1 << 14);
    const tablesBefore = encoder.weapons.length + encoder.shields.length;
    encoder.writeFrame(frame, out);
    if (encoder.weapons.length + encoder.shields.length > tablesBefore) tableFirsts.push(frame);
    const bytes = out.done().slice();
    const decoded = decode(bytes, frame);
    const fresh = world.events.slice(eventsSeen);
    for (const event of fresh) {
      if (KEPT.has(event.kind) && !seenKinds.has(event.kind)) { seenKinds.add(event.kind); firsts.push(frame); }
    }
    const woundFrame = wounds.frame(frame);
    if (wanted) {
      const eventOut = new Writer(256);
      for (const event of encoder.events.slice(from)) writeEventRecord(eventOut, event);
      const impactOut = new Writer(256);
      writeImpacts(impactOut, encoder.impacts.slice(from));
      const woundOut = new Writer(256);
      for (const detail of woundFrame.events) writeWoundEvent(woundOut, detail);
      const file = `frame${frame}.world.json.gz`;
      writeFileSync(join(fightDir, file), gzipSync(Buffer.from(probe(), 'utf8'), { level: 9 }));
      kept.set(frame, {
        frame, world: file, time: exact(world.time), state,
        bytes: {
          frame: b64(bytes), records: decoded.records, expr: decoded.expr,
          events: b64(eventOut.done()), eventCount: encoder.events.length - from, impacts: b64(impactOut.done()),
          wounds: b64(woundOut.done()), woundCount: woundFrame.events.length, lost: exact(woundFrame.lost),
        },
        feel: fresh.map((event) => { const record = feelRecord(event); return record ? JSON.stringify(record) : null; }),
        look: fresh.map((event) => { const record = lookBlow(event); return record ? JSON.stringify(record) : null; }),
      });
    }
    eventsSeen = world.events.length;
    previous = decoded.now;
    keepTables();
  }
  if (scout) return { fight, frames, firsts, tableFirsts, battle: world.fighters.length > 8 };

  // The header as the recorder writes it after the last frame (the tables as they stand), and each fighter's blocks found in it.
  const header = new Writer(1 << 16);
  const tablesAt = encoder.writeHeader(header, frames);
  const headerBytes = header.done().slice();
  const blocks = [];
  const mine = new Writer(1 << 16);
  mine.bytes(headerBytes.subarray(0, tablesAt));
  blocks.push({ fighter: -1, kind: 'ARENA', at: 0, length: tablesAt });
  const block = (fighter, kind, write) => { const at = mine.at; write(); blocks.push({ fighter, kind, at, length: mine.at - at }); };
  block(-1, 'WEAPONS', () => { mine.u8(encoder.weapons.length); for (const entry of encoder.weapons) writeWeaponEntry(mine, entry); });
  block(-1, 'SHIELDS', () => { mine.u8(encoder.shields.length); for (const entry of encoder.shields) writeShieldEntry(mine, entry); });
  block(-1, 'COUNT', () => mine.u16(encoder.infos.length));
  encoder.infos.forEach((info, index) => {
    // (writeHeader's per-fighter part, cut where one record ends and the next begins: the whole is checked against the encoder's bytes below)
    block(index, 'FIGHTER', () => {
      mine.str(info.name); mine.str(info.style); mine.u8(info.corner);
      for (const colour of [info.cornerColour, info.skin, info.cloth, info.legs, info.armour, info.helm]) mine.u32(colour);
      for (const r of info.radii) mine.f32(r);
      if (info.horse) { mine.u8(1); mine.u32(info.horse.coat); mine.f32(info.horse.withers); mine.u8(info.horse.capsules); mine.u8(info.horse.legs); for (const r of info.horse.radii) mine.f32(r); } else mine.u8(0);
    });
    block(index, 'BODY', () => { const b = info.body; mine.u8(b.flags); mine.u16(info.template); for (const v of [...b.breastplate, b.heightM, b.neckIndex, ...b.lengths, ...b.segments.flat()]) mine.f64(v); });
    block(index, 'BASE', () => { if (info.base) { mine.u8(1); for (const v of [...baseScalars(info.base), ...info.base.rings]) mine.f64(v); } else mine.u8(0); });
    if (info.horse) block(index, 'HORSE', () => { const h = info.horse.record; mine.u16(h.id); mine.str(h.breed); mine.str(h.barding); mine.str(h.coat); mine.u8(h.caparison); mine.u8(h.robot); mine.f32(h.gallop); });
    block(index, 'OUTFIT', () => mine.bytes(info.dress));
    block(index, 'FACE', () => writeFace(mine, info.face));
    if (info.horse) block(index, 'TACK', () => writeTack(mine, info.horse.tack));
    block(index, 'CROWD', () => writeCrowd(mine, info.colouring, info.crowdBase));
  });
  if (!Buffer.from(mine.done()).equals(Buffer.from(headerBytes))) throw new Error(`frames: ${fight}: the header cut into records is not the encoder's header`);

  // (part 2: the page's constants the header's records read, which the C# producer holds typed: bodyrecord.mjs's LOFT and ARMOR_KINDS parts,
  // sculpt.js SCULPT's traits, crowdview.js CROWD_VIEW's steps, skintones.js SKIN_TONES)
  const R = S.bodyRecord;
  const { SCULPT } = S.baseSource;
  const { CROWD_VIEW } = await import('../../../src/crowdview.js');
  const { SKIN_TONES } = await import('../../../src/skintones.js');
  const armour = {};
  for (const [kind, kit] of Object.entries(R.ARMOR_KINDS)) if (kit.cinch || kit.rigidBreastplate) armour[kind] = { cinch: Boolean(kit.cinch), rigidBreastplate: kit.rigidBreastplate ?? null };
  const sculpt = {};
  for (const name of ['boneFatBelow', 'boneFatSpan', 'leanFatFrom', 'leanFatSpan', 'bulkFromMuscle', 'bulkFromTraining', 'smiThin', 'smiHuge', 'womanBulk']) sculpt[name] = SCULPT[name];
  // (the hair tables the crowd's keys read: hairmass.js HAIR_SHAPES' length, scalp and stubble, HAIR_ALIASES; haircustoms.js HAIR_CUSTOMS,
  // KIT_HAIR, FACTION_HAIR)
  const { HAIR_SHAPES, HAIR_ALIASES } = await import('../../../src/hairmass.js');
  const { HAIR_CUSTOMS, KIT_HAIR, FACTION_HAIR } = await import('../../../src/haircustoms.js');
  const shapes = {};
  for (const [style, shape] of Object.entries(HAIR_SHAPES)) shapes[style] = { length: shape.length ?? null, scalp: shape.scalp ?? null, stubble: shape.stubble ?? null };
  const hair = { shapes, aliases: HAIR_ALIASES, customs: HAIR_CUSTOMS, kit: KIT_HAIR, faction: FACTION_HAIR };
  // (the face's, which EXPR reads: faceexpr.js FACE_EXPRESSION and EXPRESSION_CHANNELS, exprrecord.mjs FACE, ai.js AI.panic.perKnockdown:
  // hurtShare's)
  const { AI } = await import('../../../src/ai.js');
  const { FACE } = await import('../exprrecord.mjs');
  const face = { expression: S.expr.FACE_EXPRESSION, channels: S.expr.EXPRESSION_CHANNELS, rig: FACE, perKnockdown: AI.panic.perKnockdown };
  const result = {
    version: FRAMES_VERSION, fight, stride: 1, frames, fighters: world.fighters.length, men: exprMen, mounts, layout,
    // (part 2: what the encoder is given beside the world: createEncoder's spec)
    spec: { title: spec.title, key: fight, place: spec.place ?? null },
    header: { bytes: b64(headerBytes), tablesAt, blocks, weapons: weaponKeys, shields: shieldKeys },
    // (the page's constants the producer keeps, so a change in the source shows here: impactrecord.mjs steelOnSteel's parts)
    constants: {
      steel: HITFEEL.sparks.steel, impulse: HITFEEL.impulse, energy: HITFEEL.energy,
      plateBreastplate: R.LOFT.plateBreastplate, ribFrom: R.LOFT.ribBand.from, armour, sculpt,
      crowd: { heightStep: CROWD_VIEW.heightStep, bmiStep: CROWD_VIEW.bmiStep }, skinTones: SKIN_TONES, hair, face,
    },
    chosen: [...kept.values()],
  };
  writeFileSync(join(fightDir, 'frames.json.gz'), gzipSync(Buffer.from(`${JSON.stringify(result)}\n`, 'utf8'), { level: 9 }));
  return { fight, frames, chosen: [...kept.keys()] };
}

// ---- The command line ---------------------------------------------------------------------------------------------------------------

const node = (args) => execFileSync(process.execPath, [SELF, ...args], { encoding: 'utf8', maxBuffer: 1 << 28, stdio: ['ignore', 'pipe', 'inherit'] });

function recordAll(outDir, only) {
  mkdirSync(outDir, { recursive: true });
  const list = [];
  for (const fight of only) {
    const scout = JSON.parse(node(['--one', fight, '--scout']));
    const frames = chooseFrames(scout.frames, scout.firsts, scout.battle, scout.tableFirsts);
    const done = JSON.parse(node(['--one', fight, '--out', outDir, '--frames', JSON.stringify(frames)]));
    list.push({ fight, frames: done.frames, chosen: done.chosen });
    console.error(`frames: ${fight}: ${done.frames} frames, recorded ${done.chosen.join(',')}`);
  }
  writeFileSync(join(outDir, 'index.json'), `${JSON.stringify({ version: FRAMES_VERSION, fights: list }, null, 1)}\n`);
}

/** Every file under `dir`, relative, gzip files by their content (gzip's own bytes may differ by zlib's build). */
function contents(dir) {
  const out = new Map();
  const walk = (at, rel) => {
    for (const name of readdirSync(at, { withFileTypes: true })) {
      const path = join(at, name.name);
      const key = rel ? `${rel}/${name.name}` : name.name;
      if (name.isDirectory()) walk(path, key);
      else out.set(key, name.name.endsWith('.gz') ? gunzipSync(readFileSync(path)) : readFileSync(path));
    }
  };
  if (existsSync(dir)) walk(dir, '');
  return out;
}

async function main() {
  if (argument('--one')) {
    const result = await runOne(argument('--one'), argument('--out') ? resolve(argument('--out')) : null, process.argv.includes('--scout'));
    process.stdout.write(JSON.stringify(result));
    return;
  }
  const { REPLAYS } = await import('../replay.mjs');
  const only = argument('--fight') ? [argument('--fight')] : REPLAYS;
  if (process.argv.includes('--check')) {
    const temp = mkdtempSync(join(tmpdir(), 'hacs-b2-frames-'));
    recordAll(temp, only);
    const made = contents(temp);
    const committed = contents(OUT);
    let bad = 0;
    for (const [name, bytes] of made) {
      if (!argument('--fight') && name === 'index.json') { if (!committed.get(name)?.equals(bytes)) { bad += 1; console.log(`${name}: DIFFERENT`); } continue; }
      if (name === 'index.json') continue;
      const same = committed.get(name)?.equals(bytes) ?? false;
      if (!same) { bad += 1; console.log(`${name}: ${committed.has(name) ? 'DIFFERENT' : 'missing'}`); }
    }
    for (const name of committed.keys()) if (!made.has(name) && (!argument('--fight') || name.startsWith(`${argument('--fight')}/`))) { bad += 1; console.log(`${name}: no longer made`); }
    rmSync(temp, { recursive: true, force: true });
    console.log(bad ? `frames --check: ${bad} files differ` : `frames --check: every file the same (${made.size})`);
    process.exit(bad ? 1 : 0);
  }
  recordAll(resolve(argument('--out') ?? OUT), only);
}

if (process.argv[1] && resolve(process.argv[1]) === SELF) await main();
