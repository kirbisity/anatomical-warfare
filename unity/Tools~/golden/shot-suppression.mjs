// Golden for physics/suppression.js (slice C7.5c) on the fighters of real probe states, as golden/down-up.mjs (C7.5a) does:
//   node unity/Tools~/golden/shot-suppression.mjs -> unity/Assets/Hacs/Sim/Tests/Golden/shot-suppression.json
//
// The states are committed probe records of slice C7.5c (Tests/Probes~/c7-5c, Tools~/probes-c7-5c.mjs): the fight is run again under the
// probe hooks to the record's boundary, the state there is checked to be the record (the sha256 of the same text), and the source's
// functions are called on the live world. The C# test loads the record and calls the C# functions on the same fighters.
//   pure:   per man, the functions that change nothing (steadyUnderFire, suppressionLevel, volleyShockLevel, volleyShockFelt,
//           volleyShockShare, suppressedShare, underFireSpread, flinchShare, nearMissable where it reaches no hostile, missOf on two
//           paths by him), and steadyUnderFire with one thing about him changed and put back (as the source's test changes skill,
//           running, courage, a machine; and adrenaline, fear, his side's discipline), a machine's feelNearMiss, feelHit and
//           addVolleyShock (nothing). The state after them is the record again (checked).
//   groups: chains of ops, each from the record's state afresh: one per man (feelNearMiss with its `at`, `dir`, `speed`, `miss`, `by`;
//           a volley of eight; flinchPose; addVolleyShock; feelHit for an arrow, a ball, an arrow spared, a ball on his left guard with
//           no event; half a VOLLEY_SHOCK.halfLife on, his levels), and one of the world (feelPasses: a ball from the first man toward
//           the others, an arrow from nowhere; last, a ball on the first standing man's right guard with its event: reelBy, C7.4b).
//           Each op: its result, what it wrote (`writes`: every changed value of the fields suppression.js writes, by key), and the
//           sha256 of the record of the world after it. The C# compares the result and the writes (1e-12 relative where the number
//           went through `**` or Math.exp: System.Math's last ulp is not V8's, counted), puts the JS's bits into what it wrote, and
//           then its save must hash the same: nothing else written, nothing else differs.
// Numbers are f64 (run.mjs): "<JS text> <bits>"; undefined is "u".
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`shot-suppression golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const PROBES = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-5c');
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');

/** The states: probes-c7-5c.mjs's records (fight, step, the step phase it is before). */
const SITES = [
  { fight: 'archers', step: 100, phase: 'arrows', record: 'archers/step100/232-before-arrows.json' },
  { fight: 'port', step: 100, phase: 'thrown', record: 'port/step100/236-before-thrown.json' },
];

await import('../probe/register.mjs');
const { loadSource } = await import('../probe/corpus.mjs');
const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
const { tablePaths, withTables } = await import('../probe/identity.mjs');
const S = await loadSource();
const FIELDS = readProbeFields();
const PATHS = await tablePaths();
const SUP = await load('src/physics/suppression.js');
const { ARROW, ARROW_MOMENTUM, MATCHLOCK } = await load('src/weapons.js');
const { P } = await load('src/body.js');

const N = (x) => (x === undefined ? 'u' : x === null ? null : f64(x));
const V = (x) => (x === undefined ? 'u' : x === null ? null : Array.from(x, N));

/**
 * Run the site's fight to its record's boundary, check the state is the record, and work there. Once a process: the engine's module state
 * (physics.js stepStamp, the steps of every world run) is in the record, so each run is a child process of its own.
 */
function atSite(site, work) {
  // (stepdump.mjs's fights, as probes-c7-5c.mjs makes them: think then step, 1/60 s.)
  const world = site.fight === 'archers' ? S.cases.duel('steppeArcher', 'steppeArcher', 1) : S.scenarioWorld('port', 1);
  const want = sha(readFileSync(join(PROBES, site.record), 'utf8'));
  const STOP = new Error('shot-suppression: done');
  let step = 0;
  let reached = false;
  let result;
  globalThis.__hacsProbe = (edge, level, phase, probed, locals) => {
    if (probed !== world) return;
    if (edge === 'before' && level === 'step' && phase === 'begin') step += 1;
    if (step !== site.step || edge !== 'before' || level !== 'step' || phase !== site.phase) return;
    globalThis.__hacsProbe = undefined;
    const at = locals?.();
    const record = () => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, level, at, FIELDS), PATHS)));
    if (sha(record()) !== want) throw new Error(`shot-suppression: ${site.record} is not the state the run reaches (run probes-c7-5c.mjs --check)`);
    result = work(world, record, want);
    reached = true;
    throw STOP;
  };
  try {
    for (let at = 0; at < site.step; at += 1) {
      S.thinkAll(world, DT);
      S.step(world, DT);
    }
  } catch (error) {
    if (error !== STOP) throw error;
  } finally {
    globalThis.__hacsProbe = undefined;
  }
  if (!reached) throw new Error(`shot-suppression: ${site.record}: the boundary was never reached`);
  return result;
}

const at3 = (x, index) => [x[index * 3], x[index * 3 + 1], x[index * 3 + 2]];
const add3 = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];

// ---- pure --------------------------------------------------------------------------------------------------------------------------------------

/** One thing about him changed (and put back after): [name, change(world, fighter)]. */
const VARIANTS = [
  ['skill', (world, f) => [[f.body, 'skill', 0.9]]],
  ['running', (world, f) => [[f, 'running', true], [f, 'move', 1]]],
  ['runningStill', (world, f) => [[f, 'running', true], [f, 'move', 0]]],
  ['courage', (world, f) => [[f.body.gear, 'courage', 0.5]]],
  ['adrenaline', (world, f) => [[f, 'adrenaline', 1.7]]],
  ['fear', (world, f) => [[f, 'fear', 0.5]]],
  ['discipline', (world, f) => [[world.discipline, f.corner, 0.6]]],
  ['machine', (world, f) => [[f.body.gear, 'machine', true]]],
];

/** The two paths by a man (from, to: from his hips): across his front at the chest, and over his head. */
const PATHS_BY = [
  [[-6, 0.5, 0.4], [6, 0.9, -0.3]],
  [[0.2, 2.6, -5], [0.4, 2.2, 5]],
];

function pure(world, record, want) {
  const entries = [];
  for (const f of world.fighters) {
    const add = (fn, args, out) => entries.push({ fn, fighter: f.id, ...args, out });
    add('steadyUnderFire', {}, N(SUP.steadyUnderFire(world, f)));
    add('suppressionLevel', {}, N(SUP.suppressionLevel(world, f)));
    add('volleyShockLevel', {}, N(SUP.volleyShockLevel(world, f)));
    add('volleyShockFelt', {}, N(SUP.volleyShockFelt(world, f)));
    add('volleyShockShare', {}, N(SUP.volleyShockShare(world, f)));
    add('suppressedShare', {}, N(SUP.suppressedShare(world, f)));
    add('underFireSpread', {}, N(SUP.underFireSpread(world, f)));
    add('flinchShare', {}, N(SUP.flinchShare(f)));
    // (nearMissable without a shooter, or with himself as it: no hostile, C7.3b.)
    add('nearMissable', { shooter: null }, SUP.nearMissable(null, f));
    add('nearMissable', { shooter: f.id }, SUP.nearMissable(f, f));
    const hips = at3(f.x, P.pelvis);
    for (const [a, b] of PATHS_BY) {
      const from = add3(hips, a);
      const to = add3(hips, b);
      const miss = SUP.missOf(f, from, to);
      add('missOf', { from: V(from), to: V(to) }, { miss: N(miss.miss), s: N(miss.s), point: V(miss.point), on: V(miss.on) });
    }
    for (const [name, change] of VARIANTS) {
      const sets = change(world, f);
      const kept = sets.map(([object, key]) => [object, key, Object.hasOwn(object, key), object[key]]);
      for (const [object, key, value] of sets) object[key] = value;
      add('steadyUnderFire', { variant: name }, N(SUP.steadyUnderFire(world, f)));
      if (name === 'machine') {
        add('feelNearMiss', { variant: name, weight: N(5) }, N(SUP.feelNearMiss(world, f, 5)));
        add('feelHit', { variant: name, joules: N(1000), momentum: N(5) }, N(SUP.feelHit(world, f, { joules: 1000, momentum: 5 })));
        add('addVolleyShock', { variant: name, weight: N(1) }, N(SUP.addVolleyShock(world, f, 1)));
      }
      for (const [object, key, had, value] of kept) {
        if (had) object[key] = value;
        else delete object[key];
      }
    }
  }
  if (sha(record()) !== want) throw new Error('shot-suppression: the pure calls changed the state');
  return entries;
}

// ---- groups of ops -------------------------------------------------------------------------------------------------------------------------------

const FIGHTER_KEYS = ['suppressed', 'suppressedAt', 'volleyShock', 'volleyShockAt', 'underFireAt', 'flinch', 'flinchFor'];

/** Every value suppression.js writes, by key: each man's, his intent's dip and lean, the clock, world.underFire, world.nearMisses, the nearMiss events. */
function capture(world) {
  const values = new Map();
  for (const f of world.fighters) {
    for (const key of FIGHTER_KEYS) values.set(`f${f.id}.${key}`, f[key]);
    values.set(`f${f.id}.intent.dip`, f.intent?.dip);
    values.set(`f${f.id}.intent.lean`, f.intent?.lean);
  }
  values.set('time', world.time);
  for (const [corner, time] of Object.entries(world.underFire ?? {})) values.set(`underFire.${corner}`, time);
  values.set('nearMisses.flinches', world.nearMisses?.flinches);
  values.set('nearMisses.seconds', world.nearMisses?.seconds);
  values.set('events', world.events.length);
  world.events.forEach((event, index) => {
    if (event.kind !== 'nearMiss') return;
    for (const key of ['time', 'fighter', 'attacker', 'seconds', 'strength', 'speed']) values.set(`events.${index}.${key}`, event[key]);
    values.set(`events.${index}.normal`, event.normal);
    values.set(`events.${index}.point`, event.point);
  });
  return values;
}

/** What changed from `before` to `after` (a key new in `after` is a change), encoded. */
function writes(before, after) {
  const out = {};
  for (const [key, value] of after) {
    const was = before.get(key);
    const same = Array.isArray(value) || ArrayBuffer.isView(value) ? Array.isArray(was) && was.length === value.length && was.every((x, i) => Object.is(x, value[i])) : Object.is(was, value);
    if (!same || !before.has(key)) out[key] = Array.isArray(value) || ArrayBuffer.isView(value) ? V(value) : typeof value === 'number' || value === undefined ? N(value) : value;
  }
  for (const key of before.keys()) if (!after.has(key)) throw new Error(`shot-suppression: ${key} went away`);
  return out;
}

function chain(world, record) {
  const ops = [];
  const op = (fn, args, run) => {
    const before = capture(world);
    const out = run();
    ops.push({ fn, ...args, out, writes: writes(before, capture(world)), after: sha(record()) });
  };
  return { ops, op };
}

const BALL = { speed: MATCHLOCK.projectile.velocity, joules: MATCHLOCK.energy, momentum: MATCHLOCK.impulse };
const HITS = [
  { name: 'arrow', joules: ARROW.joules, momentum: ARROW_MOMENTUM, spared: false, guard: null, event: true },
  { name: 'ball', joules: BALL.joules, momentum: BALL.momentum, spared: false, guard: null, event: true },
  { name: 'arrowSpared', joules: ARROW.joules, momentum: ARROW_MOMENTUM, spared: true, guard: null, event: true },
  { name: 'ballOnLeftGuard', joules: BALL.joules, momentum: BALL.momentum, spared: false, guard: 'l', event: false },
];

/** A man's chain: near misses, the hunch, volley shock, hits, and half a half-life on. */
function manGroup(id) {
  return (world, record) => {
    const f = world.fighters[id];
    const { ops, op } = chain(world, record);
    const stray = SUP.passWeight(BALL.speed, BALL.joules) * SUP.passFalloff(1.0);
    const close = SUP.passWeight(BALL.speed, BALL.joules) * SUP.passFalloff(0.5);
    const head = at3(f.x, P.head);
    const at = add3(head, [0.4, 0.1, 0.9]);
    const length = Math.hypot(0.4, 0.1, 0.9);
    const dir = [0.4 / length, 0.1 / length, 0.9 / length];
    const by = world.fighters.find((other) => other !== f).id;
    op('feelNearMiss', { weight: N(stray), at: V(at), dir: V(dir), speed: N(BALL.speed), miss: N(1), by }, () => N(SUP.feelNearMiss(world, f, stray, { at, dir, speed: BALL.speed, miss: 1, by })));
    op('feelNearMisses', { weight: N(close), times: 8 }, () => Array.from({ length: 8 }, () => N(SUP.feelNearMiss(world, f, close))));
    op('flinchPose', {}, () => {
      SUP.flinchPose(f, f.intent);
      return null;
    });
    op('addVolleyShock', { weight: N(0.7) }, () => N(SUP.addVolleyShock(world, f, 0.7)));
    for (const hit of HITS) {
      op('feelHit', { hit: hit.name, joules: N(hit.joules), momentum: N(hit.momentum), spared: hit.spared, guard: hit.guard, event: hit.event }, () => {
        const event = hit.event ? { effects: [] } : null;
        const seconds = SUP.feelHit(world, f, { joules: hit.joules, momentum: hit.momentum, spared: hit.spared, guard: hit.guard, event });
        // (His flinch put back to none, as the source's test does between hits.)
        f.flinch = 0;
        return { seconds: N(seconds), effects: event ? event.effects.slice() : null };
      });
    }
    op('halfLifeOn', { by: N(SUP.VOLLEY_SHOCK.halfLife) }, () => {
      world.time += SUP.VOLLEY_SHOCK.halfLife;
      return {
        volleyShockLevel: N(SUP.volleyShockLevel(world, f)),
        suppressionLevel: N(SUP.suppressionLevel(world, f)),
        suppressedShare: N(SUP.suppressedShare(world, f)),
        volleyShockShare: N(SUP.volleyShockShare(world, f)),
        underFireSpread: N(SUP.underFireSpread(world, f)),
        flinchShare: N(SUP.flinchShare(f)),
      };
    });
    return ops;
  };
}

/** The passes of a missile from `from` to `to` by every man but `shooter`, nearest first noted (ranged.js notePass, without hostile). */
function passesBy(world, shooter, from, to, speed, joules) {
  const passed = new Map();
  for (const other of world.fighters) {
    if (other === shooter) continue;
    passed.set(other.id, { fighter: other, ...SUP.missOf(other, from, to), speed, joules });
  }
  return passed;
}

/** Toward the middle of the men but `from`'s own, 60 m on. */
function lineThrough(world, fromMan) {
  const from = at3(fromMan.x, P.head);
  const others = world.fighters.filter((other) => other !== fromMan);
  const middle = [0, 0, 0];
  for (const other of others) for (let k = 0; k < 3; k += 1) middle[k] += other.x[P.pelvis * 3 + k] / others.length;
  const way = [middle[0] - from[0], middle[1] + 0.9 - from[1], middle[2] - from[2]];
  const length = Math.hypot(way[0], way[1], way[2]);
  return [from, [from[0] + (way[0] / length) * 60, from[1] + (way[1] / length) * 60, from[2] + (way[2] / length) * 60]];
}

/** The world's chain: a ball's passes from the first man, an arrow's from nowhere; last, a ball on a guard with its event (reelBy). */
function worldGroup(world, record) {
  const { ops, op } = chain(world, record);
  const first = world.fighters[0];
  const [from, to] = lineThrough(world, first);
  const passed = passesBy(world, first, from, to, BALL.speed, BALL.joules);
  const list = (map) => [...map.values()].map((pass) => ({ fighter: pass.fighter.id, miss: N(pass.miss), s: N(pass.s), point: V(pass.point), on: V(pass.on) }));
  op('feelPasses', { shooter: first.id, from: V(from), to: V(to), speed: N(BALL.speed), joules: N(BALL.joules), passed: list(passed) }, () => SUP.feelPasses(world, first, passed));
  const last = world.fighters[world.fighters.length - 1];
  const [from2, to2] = lineThrough(world, last);
  const passed2 = passesBy(world, last, from2, to2, 55, ARROW.joules);
  op('feelPasses', { shooter: null, from: V(from2), to: V(to2), speed: N(55), joules: N(ARROW.joules), passed: list(passed2) }, () => SUP.feelPasses(world, null, passed2));
  // Last (its reel is C7.4b's in the C#, which stops there): a ball on the first standing man's right guard, with its event.
  const man = world.fighters.find((f) => f.state === 'up');
  const event = { effects: [] };
  const seconds = SUP.feelHit(world, man, { joules: BALL.joules, momentum: BALL.momentum, guard: 'r', event });
  ops.push({ fn: 'feelHit', hit: 'ballOnRightGuard', fighter: man.id, joules: N(BALL.joules), momentum: N(BALL.momentum), guard: 'r', event: true, out: { seconds: N(seconds), effects: event.effects.slice() }, reels: event.effects.some((effect) => effect.startsWith('reels')) });
  return ops;
}

// ---- the golden -----------------------------------------------------------------------------------------------------------------------------------

// The parent: a child process for each run (`--run <site> pure|world|f<id>`), its result as JSON on stdout.
const RUN = process.argv.indexOf('--run');
if (RUN >= 0) {
  const site = SITES[Number(process.argv[RUN + 1])];
  const group = process.argv[RUN + 2];
  const work =
    group === 'pure'
      ? (world, record, want) => ({ men: world.fighters.map((f) => ({ id: f.id, corner: f.corner, state: f.state })), entries: pure(world, record, want) })
      : group === 'world'
        ? worldGroup
        : manGroup(Number(group.slice(1)));
  process.stdout.write(JSON.stringify(atSite(site, work)));
} else {
  const child = (index, group) => JSON.parse(execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--run', String(index), group], { encoding: 'utf8', maxBuffer: 1 << 28, cwd: root }));
  const sites = [];
  const pures = [];
  const groups = [];
  for (let index = 0; index < SITES.length; index += 1) {
    const site = SITES[index];
    const { men, entries } = child(index, 'pure');
    sites.push({ ...site, sha: sha(readFileSync(join(PROBES, site.record), 'utf8')), men });
    for (const entry of entries) pures.push({ site: index, ...entry });
    for (const man of men) groups.push({ site: index, name: `f${man.id}`, fighter: man.id, ops: child(index, `f${man.id}`) });
    groups.push({ site: index, name: 'world', fighter: null, ops: child(index, 'world') });
  }
  writeGolden('shot-suppression', { sites, pure: pures, groups });
  console.log(`shot-suppression: ${sites.length} states, ${pures.length} pure calls, ${groups.length} groups, ${groups.reduce((n, group) => n + group.ops.length, 0)} ops`);
}
