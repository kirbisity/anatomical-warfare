// Golden for slice AUD-b: src/audio/log.js's writers (soundEvent, readSounds, soundHit, soundWound, cutSeverity, soundVoice, soundDown,
// soundStep, trackSwing, trackPunchSwing), called on real worlds:
//   node unity/Tools~/golden/soundlog-writers.mjs           -> unity/Assets/Hacs/Sim/Tests/Golden/soundlog-writers.json
//   node unity/Tools~/golden/soundlog-writers.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// Each site is a committed B2 frame (Probes~/b2-frames/<fight>/frame<N>.world.json.gz) that the replay reaches (sha256 of the same text, as
// golden/verdict.mjs reaches it: replay.mjs's fight under the probe hooks, think then step at 1/60 s), in a child process of its own (the
// module's memory, fellAt, swings and punchesHeard, is the process's: the hooks make it plain Maps, which the probe root dumps as
// engine.audiolog). On it a fixed sequence of rows: `call` (the writer, its arguments, its result, and the sha256 of the whole probe record
// after it: the world with world.sounds and soundsCount, and the module's memory), `ear` (world.ear set as the engine sets it: on the first
// man's head, radius 20, as the census' heard:fists), `time` (world.time moved on), `count` (world.soundsCount set: the ring's wrap),
// `state` (a man's state set), `tipv` (a held weapon's tipVelocity set in place, or null, or put back) and `punch` (a man's punch given a
// move of MOVES, its t or its landed: a strike of another limb, as the source makes one). The sequence:
//   no ear   every writer once with world.ear unset (each returns at once);
//   events   soundEvent heard, at the ear's edge, beyond it, at a NaN or infinite x or z (nowhere) and a NaN y (heard), the map-wide shots, flee
//            and thunder far off, a literal holding undefined; readSounds; the ring's wrap from soundsCount 4095; readSounds a ring behind;
//   steps    soundStep each man's left foot (and both of the first two men's), as physics.js:4205 does (the foot, his root's speed);
//   downs    soundDown fall slow, at FALL_FROM, again within FALL_AGAIN, after it, a landing;
//   wounds   soundWound below and at CRY_FROM, of a man out; cutSeverity on a grid;
//   voices   soundVoice plain, struck (energy, covering), a burn's (striker), a far flee and roar;
//   hits     soundHit of each striker kind, on three parts, with and without the blow's deltaV, by none, on a man out;
//   swings   trackSwing on each held blade through its stroke (peak, faster, slower: logged; again: sent; no stroke; slow; no tipVelocity);
//   punches  trackPunchSwing on every man's strike and on a man with none, then strikes of a foot, a knee, an elbow and a grapple (no limb
//            of its own) past their windup, and one landed.
// Each call row carries the return it reached (by the source's own conditions, in its order, read before the call); `returns` counts them.
// A number is f64 "<JS text> <bits hex>" (run.mjs); undefined {"u":0}; a man {"f":id}; a data literal {"o":[[key, value]...]}; a held weapon
// {"w":[id, "weapon"|"offWeapon"]}; strokeOf's answer {"stroke":"strokeOf"}; readSounds' events by their ring slot (or undefined).
// --check: builds it again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync } from 'node:zlib';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`soundlog-writers golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const PROBES = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~');
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

// (A blade duel with both strokes in flight; a battle of sixty with three archers drawing.)
const SITES = [
  { fight: 'duel', frame: 225 },
  { fight: 'sarhu60', frame: 578 },
];

/** Each writer's returns, in the source's order. */
const RETURNS = {
  soundEvent: ['no ear', 'no point', 'out of earshot', 'logged', 'logged map-wide'],
  readSounds: ['none', 'since the cursor', 'the last ring'],
  soundHit: ['no ear', 'logged', 'logged, struck voice'],
  soundWound: ['no ear', 'logged', 'logged, cry'],
  cutSeverity: ['share', 'capped', 'NaN'],
  soundVoice: ['no ear', 'logged'],
  soundDown: ['no ear', 'fall: slow', 'fall: again', 'fall', 'land'],
  soundStep: ['no ear', 'logged'],
  trackSwing: ['no ear', 'no stroke', 'sent', 'no tipVelocity', 'peak', 'slow', 'logged'],
  trackPunchSwing: ['no ear', 'no punch', 'blade', 'landed', 'no limb', 'heard', 'windup', 'logged'],
};

/** A value as the golden keeps it. */
function enc(x) {
  if (x === undefined) return { u: 0 };
  if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
  if (typeof x === 'number') return f64(x);
  if (Array.isArray(x) || ArrayBuffer.isView(x)) return Array.from(x, enc);
  throw new Error(`soundlog-writers: a ${typeof x} in a row`);
}
const literal = (object) => ({ o: Object.entries(object).map(([key, value]) => [key, enc(value)]) });

async function siteRun(index) {
  const site = SITES[index];
  await import('../probe/register.mjs');
  const { loadSource } = await import('../hrpl.mjs');
  const S = await loadSource();
  const { fights } = await import('../replay.mjs');
  const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const L = await load('src/audio/log.js');
  const PH = await load('src/physics.js');
  const { P } = await load('src/body.js');
  const { MOVES } = await load('src/moves.js');
  const memory = () => globalThis.__hacsState.audiolog();
  const { world, think } = fights(S)[site.fight].make();
  const record = () => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'between', undefined, FIELDS), PATHS)));
  for (let frame = 1; frame <= site.frame; frame += 1) {
    think(world, DT);
    S.step(world, DT);
  }
  const file = `b2-frames/${site.fight}/frame${site.frame}.world.json.gz`;
  const want = sha(gunzipSync(readFileSync(join(PROBES, file))).toString('utf8'));
  if (sha(record()) !== want) throw new Error(`soundlog-writers: ${file} is not the state the replay reaches`);

  const rows = [];
  const men = world.fighters;
  const byId = (id) => men.find((man) => man.id === id);
  const at = (man, particle) => L.particleAt(man, particle);
  const call = (fn, args, label, run) => {
    let row;
    try {
      const result = run();
      row = { op: 'call', fn, a: args, ret: label, ...(result === undefined ? {} : { r: result }) };
    } catch (error) {
      row = { op: 'call', fn, a: args, ret: label, threw: error.constructor.name };
    }
    row.sha = sha(record());
    rows.push(row);
  };

  // ---- each writer's return, by the source's conditions in its order, read before the call ----
  const earLabel = () => (world.ear ? null : 'no ear');
  const eventLabel = (type, data) => {
    if (!world.ear) return 'no ear';
    const p = data.at;
    if (!Number.isFinite(p[0]) || !Number.isFinite(p[2])) return 'no point';
    const mapWide = type === 'thunder' || (type === 'shot' && ['matchlock', 'cannon', 'frag', 'flashbang'].includes(data.kind)) || (type === 'voice' && data.kind === 'flee');
    const far = Math.hypot(p[0] - world.ear.x, p[2] - world.ear.z) > world.ear.radius;
    if (far && !mapWide) return 'out of earshot';
    return far ? 'logged map-wide' : 'logged';
  };
  const readLabel = (cursor) => {
    const count = world.soundsCount ?? 0;
    if (Math.max(cursor, count - L.SOUND_RING) >= count) return 'none';
    return cursor < count - L.SOUND_RING ? 'the last ring' : 'since the cursor';
  };

  // ---- the calls, each with its arguments as the golden writes them ----
  const soundEvent = (type, data) => call('soundEvent', [type, literal(data)], eventLabel(type, data), () => L.soundEvent(world, type, data));
  const readSounds = (cursor) => call('readSounds', [enc(cursor)], readLabel(cursor), () => {
    const { events, cursor: next } = L.readSounds(world, cursor);
    return { events: events.map((event) => (event === undefined ? { u: 0 } : f64(world.sounds.indexOf(event)))), cursor: f64(next) };
  });
  const soundHit = (struck, by, part, point, options) => call('soundHit', [{ f: struck.id }, by ? { f: by.id } : null, part, enc(point), literal(options)],
    earLabel() ?? ((options.deltaV ?? 0) > 0 && struck.state !== 'out' ? 'logged, struck voice' : 'logged'),
    () => L.soundHit(world, struck, by, part, point, options));
  const soundWound = (man, kind, severity, point) => call('soundWound', [{ f: man.id }, kind, enc(severity), enc(point)],
    earLabel() ?? (severity >= 0.5 && man.state !== 'out' ? 'logged, cry' : 'logged'), () => L.soundWound(world, man, kind, severity, point));
  const soundVoice = (man, kind, strength, more) => call('soundVoice', [{ f: man.id }, kind, enc(strength), more === undefined ? null : literal(more)],
    earLabel() ?? 'logged', () => L.soundVoice(world, man, kind, strength, more ?? null));
  const soundDown = (man, type, point, speed) => {
    const last = memory().fellAt.get(man) ?? -Infinity;
    const label = earLabel() ?? (type !== 'fall' ? 'land' : speed < 0.8 ? 'fall: slow' : world.time - last < 0.6 ? 'fall: again' : 'fall');
    call('soundDown', [{ f: man.id }, type, enc(point), enc(speed)], label, () => L.soundDown(world, man, type, point, speed));
  };
  const soundStep = (man, side, point, speed) => call('soundStep', [{ f: man.id }, side, enc(point), enc(speed)], earLabel() ?? 'logged',
    () => L.soundStep(world, man, side, point, speed));
  const swingLabel = (weapon, stroke) => {
    if (!world.ear) return 'no ear';
    const before = memory().swings.get(weapon);
    const seen = !before || before.stroke !== stroke ? { stroke, peak: 0, at: null, sent: false } : before;
    if (!stroke) return 'no stroke';
    if (seen.sent) return 'sent';
    if (!weapon.tipVelocity) return 'no tipVelocity';
    const v = weapon.tipVelocity;
    if (Math.hypot(v[0], v[1], v[2]) >= seen.peak) return 'peak';
    return seen.peak < 8 || !seen.at ? 'slow' : 'logged';
  };
  const trackSwing = (man, hand, stroke) => {
    const weapon = man[hand];
    call('trackSwing', [{ f: man.id }, { w: [man.id, hand] }, stroke ? { stroke: 'strokeOf' } : null], swingLabel(weapon, stroke),
      () => L.trackSwing(world, man, weapon, stroke));
  };
  const punchLabel = (man) => {
    if (!world.ear) return 'no ear';
    const punch = man.punch;
    if (!punch) return 'no punch';
    if (punch.spec.path === 'blade') return 'blade';
    if (punch.landed) return 'landed';
    if (punch.limb === undefined) return 'no limb';
    if (memory().punchesHeard.has(punch)) return 'heard';
    return punch.t < (punch.spec.windup ?? 0) ? 'windup' : 'logged';
  };
  const trackPunchSwing = (man) => call('trackPunchSwing', [{ f: man.id }], punchLabel(man), () => L.trackPunchSwing(world, man));
  const cutSeverity = (joules) => call('cutSeverity', [enc(joules)], Number.isNaN(joules / 80) ? 'NaN' : joules / 80 >= 1 ? 'capped' : 'share', () => f64(L.cutSeverity(joules)));

  // ---- the ops ----
  const setTime = (to) => {
    world.time = to;
    rows.push({ op: 'time', to: f64(to) });
  };
  const setCount = (to) => {
    world.soundsCount = to;
    rows.push({ op: 'count', to: f64(to) });
  };
  const setState = (man, value) => {
    man.state = value;
    rows.push({ op: 'state', id: man.id, value });
  };
  const kept = new Map();
  const setTip = (man, hand, v) => {
    const weapon = man[hand];
    if (!kept.has(weapon)) kept.set(weapon, weapon.tipVelocity);
    if (v === 'restore') {
      weapon.tipVelocity = kept.get(weapon);
      rows.push({ op: 'tipv', id: man.id, hand, restore: true });
    } else if (v === null) {
      weapon.tipVelocity = null;
      rows.push({ op: 'tipv', id: man.id, hand, v: null });
    } else {
      for (let k = 0; k < 3; k += 1) weapon.tipVelocity[k] = v[k];
      rows.push({ op: 'tipv', id: man.id, hand, v: v.map(f64) });
    }
  };
  const setPunch = (man, change) => {
    const out = { op: 'punch', id: man.id };
    if (change.spec !== undefined) {
      man.punch.spec = MOVES[change.spec];
      out.spec = change.spec;
    }
    if (change.t !== undefined) {
      man.punch.t = change.t;
      out.t = f64(change.t);
    }
    if (change.landed !== undefined) {
      man.punch.landed = change.landed;
      out.landed = change.landed;
    }
    rows.push(out);
  };

  const [a, b] = men;
  const head = (man) => at(man, P.head);
  const bladesOf = (man) => ['weapon', 'offWeapon'].filter((hand) => man[hand]?.held);
  const punchers = men.filter((man) => man.punch);

  // ---- no ear: every writer once ----
  readSounds(0);
  soundEvent('wound', { at: head(a), kind: 'cut', severity: 0.5, who: a.id });
  soundHit(b, a, 'trunk', at(b, P.pelvis), { energy: 10, impulse: 2, striker: 'blade', deltaV: 1 });
  soundWound(b, 'cut', 0.7, head(b));
  cutSeverity(40);
  soundVoice(a, 'effort', 1);
  soundDown(a, 'fall', at(a, P.pelvis), 2);
  soundStep(a, 'l', at(a, P.lFoot), 1);
  for (const hand of bladesOf(a)) trackSwing(a, hand, PH.strokeOf(a, a[hand]));
  trackPunchSwing(a);

  // ---- the ear on the first man's head (the census' heard:fists) ----
  const ear = head(a);
  world.ear = { x: ear[0], y: ear[1], z: ear[2], radius: 20 };
  rows.push({ op: 'ear', x: f64(ear[0]), y: f64(ear[1]), z: f64(ear[2]), radius: f64(20) });
  const off = (dx, dz) => [ear[0] + dx, ear[1], ear[2] + dz];

  // ---- events ----
  readSounds(0);
  soundEvent('wound', { at: head(b), kind: 'cut', severity: 0.25, who: b.id });
  soundEvent('wound', { at: off(20, 0), kind: 'stab', severity: 0.5, who: b.id });
  soundEvent('wound', { at: off(0, -20.5), kind: 'stab', severity: 0.5, who: b.id });
  soundEvent('wound', { at: off(14.2, 14.2), kind: 'bone', severity: 1, who: a.id });
  soundEvent('wound', { at: [NaN, ear[1], ear[2]], kind: 'bone', severity: 1, who: a.id });
  soundEvent('wound', { at: [ear[0], ear[1], NaN], kind: 'bone', severity: 1, who: a.id });
  soundEvent('wound', { at: [Infinity, ear[1], ear[2]], kind: 'bone', severity: 1, who: a.id });
  soundEvent('wound', { at: [ear[0], NaN, ear[2]], kind: 'crush', severity: 1, who: a.id });
  soundEvent('shot', { at: off(300, 0), kind: 'matchlock', who: b.id });
  soundEvent('shot', { at: off(0, 120), kind: 'cannon', who: -1 });
  soundEvent('shot', { at: off(300, 0), kind: 'bow', who: b.id });
  soundEvent('shot', { at: off(3, 0), kind: 'crossbow', who: b.id });
  soundEvent('voice', { at: off(-80, 5), kind: 'flee', strength: 1, who: b.id });
  soundEvent('voice', { at: off(-80, 5), kind: 'roar', strength: 1, who: b.id });
  soundEvent('thunder', { at: off(900, -400), who: -1 });
  soundEvent('swing', { at: off(1, 1), speed: 9.5, length: undefined, mass: 2, head: 'blunt', who: a.id });
  readSounds(0);
  readSounds(3);
  readSounds(world.soundsCount);
  readSounds(world.soundsCount + 5);
  readSounds(-2);
  readSounds(1.5);
  setCount(4095);
  soundEvent('wound', { at: head(b), kind: 'cut', severity: 0.75, who: b.id });
  soundEvent('wound', { at: head(a), kind: 'stab', severity: 0.125, who: a.id });
  readSounds(0);
  readSounds(4094);
  readSounds(4096);
  setCount(world.soundsCount + 4096 * 2 - 3);
  soundEvent('wound', { at: head(b), kind: 'cut', severity: 0.5, who: b.id });
  readSounds(4096);

  // ---- steps ----
  const rootSpeed = (man) => Math.hypot(man.rootVelocity[0], man.rootVelocity[1]);
  for (const man of men) soundStep(man, 'l', at(man, P.lFoot), rootSpeed(man));
  for (const man of [a, b]) soundStep(man, 'r', at(man, P.rFoot), rootSpeed(man));

  // ---- downs ----
  for (const man of [a, b]) {
    soundDown(man, 'fall', at(man, P.pelvis), 0.5);
    soundDown(man, 'fall', at(man, P.pelvis), 0.8);
    soundDown(man, 'fall', at(man, P.pelvis), 3);
  }
  setTime(world.time + 0.6);
  soundDown(a, 'fall', at(a, P.pelvis), 3);
  setTime(world.time + 0.25);
  soundDown(a, 'fall', at(a, P.pelvis), 1);
  soundDown(b, 'fall', at(b, P.pelvis), 1);
  soundDown(a, 'land', at(a, P.lFoot), 2);
  soundDown(b, 'land', at(b, P.lFoot), 0.1);

  // ---- wounds ----
  soundWound(b, 'cut', 0.3, head(b));
  soundWound(b, 'stab', 0.5, at(b, P.pelvis));
  soundWound(a, 'bone', 1, at(a, P.lKnee));
  soundWound(a, 'cut', L.cutSeverity(52), at(a, P.rElbow));
  const bState = b.state;
  setState(b, 'out');
  soundWound(b, 'crush', 1, at(b, P.neck));
  setState(b, bState);
  for (const joules of [-1, -0, 0, 0.5, 40, 79.99, 80, 80.0001, 1000, Infinity, NaN]) cutSeverity(joules);

  // ---- voices ----
  soundVoice(a, 'effort', 1);
  soundVoice(b, 'struck', 0.4, { energy: 12.5, covering: 'plate' });
  soundVoice(a, 'gag', 0.7);
  soundVoice(b, 'struck', 0.3, { striker: 'burn' });
  soundVoice(a, 'death', 1);
  const far = men.find((man) => Math.hypot(man.x[P.head * 3] - ear[0], man.x[P.head * 3 + 2] - ear[2]) > 20);
  if (far) {
    soundVoice(far, 'flee', 1);
    soundVoice(far, 'roar', 1);
  }

  // ---- hits ----
  const parts = [...new Set(PH.capsules(b).map((capsule) => capsule.key))].slice(0, 3);
  for (const part of parts) {
    soundHit(b, a, part, head(b), { energy: 30, impulse: 4, striker: 'blade', deltaV: 0 });
    soundHit(b, a, part, head(b), { energy: 18, impulse: 3, striker: 'fist', deltaV: 1.5 });
  }
  soundHit(b, a, 'head', head(b), { energy: 45, impulse: 6, striker: 'point', deltaV: 6 });
  soundHit(b, null, 'trunk', at(b, P.pelvis), { energy: 20, impulse: 5, striker: 'blunt', deltaV: 2 });
  soundHit(a, b, 'trunk', at(a, P.pelvis), { energy: 15, impulse: 3.5, striker: 'body', braced: true });
  soundHit(a, b, 'shield', at(a, P.lHand), { energy: 25, impulse: 4, striker: 'shield', covering: 'wood', braced: false, deltaV: 0.5 });
  soundHit(b, a, 'trunk', at(b, P.pelvis), { energy: 8, impulse: 1, striker: 'lash' });
  setState(b, 'out');
  soundHit(b, a, 'head', head(b), { energy: 40, impulse: 5, striker: 'blunt', deltaV: 3 });
  setState(b, bState);

  // ---- swings: each held blade through its stroke ----
  for (const man of men.filter((each) => bladesOf(each).length > 0).slice(0, 4)) {
    for (const hand of bladesOf(man)) {
      const weapon = man[hand];
      if (!weapon.tipVelocity) continue;
      const stroke = PH.strokeOf(man, weapon);
      const v = [...weapon.tipVelocity];
      trackSwing(man, hand, stroke);
      setTip(man, hand, v.map((each) => each * 1.5 + (each === 0 ? 9 : 0)));
      trackSwing(man, hand, stroke);
      setTip(man, hand, v.map((each) => each * 0.5));
      trackSwing(man, hand, stroke);
      trackSwing(man, hand, stroke);
      trackSwing(man, hand, null);
      setTip(man, hand, [1, 0.5, -0.25]);
      trackSwing(man, hand, stroke);
      setTip(man, hand, [0.5, 0, 0]);
      trackSwing(man, hand, stroke);
      trackSwing(man, hand, null);
      setTip(man, hand, null);
      trackSwing(man, hand, stroke);
      setTip(man, hand, 'restore');
      setTip(man, hand, v);
    }
  }

  // ---- punches: every man's strike, then strikes of other limbs past their windup ----
  for (const man of punchers) trackPunchSwing(man);
  const idle = men.find((man) => !man.punch);
  if (idle) trackPunchSwing(idle);
  for (const man of punchers.filter((each) => each.punch.spec.path !== 'blade' && !each.punch.landed)) {
    setPunch(man, { t: (man.punch.spec.windup ?? 0) + 0.02 });
    trackPunchSwing(man);
    trackPunchSwing(man);
  }
  const limbMove = (ends) => Object.keys(MOVES).find((key) => MOVES[key].limb?.endsWith(ends) && MOVES[key].path !== 'blade');
  const grapple = Object.keys(MOVES).find((key) => MOVES[key].limb === undefined && MOVES[key].path !== 'blade');
  const others = [limbMove('Foot'), limbMove('Knee'), limbMove('Elbow'), grapple];
  const unlanded = punchers.filter((each) => each.punch.spec.path === 'blade' && !each.punch.landed);
  const landed = punchers.find((each) => each.punch.landed);
  for (let k = 0; k < Math.min(others.length, unlanded.length); k += 1) {
    const man = unlanded[k];
    setPunch(man, { spec: others[k] });
    trackPunchSwing(man);
    setPunch(man, { t: (MOVES[others[k]].windup ?? 0) + 0.05 });
    trackPunchSwing(man);
  }
  if (landed) {
    setPunch(landed, { spec: others[0] });
    trackPunchSwing(landed);
  }
  if (unlanded.length > 0) {
    setPunch(unlanded[0], { landed: true });
    trackPunchSwing(unlanded[0]);
  }
  return { fight: site.fight, frame: site.frame, record: file, sha: want, rows };
}

if (process.argv.includes('--site')) {
  console.log(JSON.stringify(await siteRun(Number(argument('--site')))));
} else {
  const sites = SITES.map((_, index) => JSON.parse(execFileSync(process.execPath, [ME, '--site', String(index)], { encoding: 'utf8', maxBuffer: 1 << 28, cwd: root })));
  const returns = Object.fromEntries(Object.entries(RETURNS).map(([fn, list]) => [fn, Object.fromEntries(list.map((ret) => [ret, 0]))]));
  for (const site of sites) {
    for (const row of site.rows) {
      if (row.op !== 'call') continue;
      if (returns[row.fn]?.[row.ret] === undefined) throw new Error(`soundlog-writers: ${row.fn} has no return ${row.ret}`);
      returns[row.fn][row.ret] += 1;
    }
  }
  writeGolden('soundlog-writers', { sites, returns });
  const calls = sites.reduce((sum, site) => sum + site.rows.filter((row) => row.op === 'call').length, 0);
  for (const [fn, by] of Object.entries(returns)) console.log(`${fn}: ${Object.entries(by).map(([ret, n]) => `${ret} ${n}`).join(', ')}`);
  console.log(`soundlog-writers: ${sites.length} sites, ${calls} calls`);
}
