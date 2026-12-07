// Golden for slice C8c, the mind (src/ai.js 2321-2364, 3191-3483, 3718-4065: fear, rout, nerve and quarter): the functions' real calls in
// real fights, each with the whole state it was made in (THINK-COMMON rule 5).
//
//   node unity/Tools~/golden/ai-mind.mjs            -> unity/Assets/Hacs/Sim/Tests/Golden/ai-mind.json and Tests/Probes~/c8c-mind/ (a rerun is
//                                                     byte-identical; git status on them is the evidence)
//   node unity/Tools~/golden/ai-mind.mjs --check    writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//   node unity/Tools~/golden/ai-mind.mjs --survey <fight>,...   pass 1 alone: each function's calls by sort, and the events of the fight
//
// How: each fight of FIGHTS runs in child processes of its own under the probe hooks (probe/register.mjs) and this golden's load hook
// (ai-mind-hooks.mjs: ai.js hash-checked, the head of each function wrapped in memory; nothing written to src/).
//  1. Pass 1 sorts every call by what it met and did (SORT: read off its arguments and the state before, its result, the events it made,
//     whether it drew), and keeps the first call of each sort.
//  2. The choice: every feelFear call of the five foot fights at the think corpus's steps (scratchpad c8b3/think-corpus, ai-thinkparity.mjs:
//     step 1, every 30th to 600 and the steps whose think changed a decision), and over all fights the first call of each sort no kept call
//     reached (novelty, not "the first N"); in a battle only at its RECORD steps, which bounds the records. Pass 2 runs the fight again (it is
//     deterministic) and at each chosen call keeps the probe record as the call is entered, its arguments (tagged: {f: id} a man, {w: 0} the
//     world), the generator's state before and after, the result, and the sha256 of the probe record as the call returns.
//  3. Inert: a third child runs the fight with no hooks at all; its worldHash and snapshot at the end must be pass 2's (checked every run).
//
// The records: one file per fight, Probes~/c8c-mind/<fight>.chain.gz, a line per chosen call in the order the calls were made. A line is a
// header (JSON: the record's sha256, its root, its row count and `runs`), a tab, and a snapshot document of the rows it does not take from
// the line before. A run [i, n] takes n rows from row i of the record before (the same objects, their content unchanged, their references
// renumbered); [-1, n] is n rows of the document in order; [-2 - i, 1] one row of the document that is row i's object before (changed): a
// reference to row i of the record before is to it. The first line is all [-1, n]. The C# test rebuilds each record and checks its sha256.
// (Each record whole would be about 60 kB gzipped for a duel, and there are some 800.)
//
// Encoding of the golden (as arms.mjs): a number is f64 "<JS text> <bits hex>"; a string itself; true/false; null; undefined {"u":0}; an
// array a JSON array; an object {"o": [[key, value], ...]} in Object.keys order.

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';
import { f64, root } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`ai-mind golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const TESTS = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests');
const RECORDS = 'c8c-mind';
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/** The think corpus's steps (scratchpad c8b3/think-corpus/<fight>/index.json, made by ai-thinkparity.mjs on the base of the five lanes). */
const CORPUS = {
  'duel-sengoku': [1, 30, 39, 43, 48, 60, 74, 80, 90, 92, 120, 127, 137, 150, 158, 180, 210, 227, 235, 236, 240, 249, 256, 270, 298, 300, 330, 360, 363, 368, 388, 390, 420, 442, 448, 449, 450, 477, 480, 504, 510, 540, 570, 600],
  'duel-colosseum': [1, 25, 30, 31, 45, 49, 60, 74, 76, 77, 90, 109, 120, 139, 150, 171, 178, 180, 182, 192, 210, 222, 238, 240, 257, 270, 281, 286, 290, 300, 307, 309, 330, 332, 335, 339, 360, 371, 378, 390, 399, 402, 419, 420, 426, 433, 448, 450, 463, 477, 480, 487, 505, 510, 511, 533, 540, 561, 570, 589, 600],
  'duel-field': [1, 30, 40, 47, 48, 60, 75, 80, 90, 120, 144, 150, 152, 180, 186, 196, 210, 214, 240, 241, 242, 247, 270, 300, 321, 327, 328, 330, 356, 360, 363, 390, 400, 420, 446, 450, 478, 480, 482, 487, 496, 510, 531, 538, 539, 540, 570, 575, 578, 594, 600],
  '2v2': [1, 9, 17, 19, 30, 39, 45, 60, 76, 82, 90, 114, 120, 121, 127, 150, 151, 153, 169, 179, 180, 193, 194, 195, 210, 212, 219, 226, 237, 240, 269, 270, 276, 278, 281, 300, 303, 330, 332, 360, 390, 411, 420, 425, 450, 462, 467, 468, 474, 480, 490, 510, 535, 539, 540, 570, 590, 595, 596, 598, 600],
  staff: [1, 8, 30, 60, 64, 90, 107, 120, 142, 150, 180, 210, 228, 240, 270, 300],
};

/**
 * The fights: the five foot fights of target (a) (replay.mjs fights(S), their setups copied so this tool needs no page), Sarhu's sixty (a
 * formation; tools/oracle.js BATTLES sarhu60, the table off as there), the same with the table on (its fear map: standingFearMapped, as the
 * oracle's sarhu600 has it), and the rout of test/rout.test.js:36 (six heavy against six light, seed 5, blue broken after the first think:
 * the runners, the edge, the rally, the yield), and its yield made by hand by a man with a shield. `steps`: the think steps driven;
 * `record`: the steps whose calls may be kept (all, when absent); `corpus`: the steps at which every feelFear call is kept; `after`: what is
 * done once they are driven.
 */
const FIGHTS = {
  'duel-sengoku': { steps: 600, corpus: CORPUS['duel-sengoku'], make: (S) => fieldDuel(S, 'plate', 'tosei', 7, { halfX: 11, halfZ: 7 }, 'sengoku') },
  'duel-colosseum': { steps: 600, corpus: CORPUS['duel-colosseum'], make: (S) => fieldDuel(S, 'murmillo', 'retiarius', 152, { halfX: 13, halfZ: 8 }, 'colosseum') },
  'duel-field': { steps: 600, corpus: CORPUS['duel-field'], make: (S) => fieldDuel(S, 'plate', 'tosei', 7, { halfX: 40, halfZ: 24 }, 'field') },
  '2v2': { steps: 600, corpus: CORPUS['2v2'], make: (S) => plain(S, S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7)) },
  staff: {
    steps: 300,
    corpus: CORPUS.staff,
    make: (S) => {
      const world = S.cases.duel(S.oracle.STAFF_SMASH.monk, S.oracle.STAFF_SMASH.knight, 1);
      const [monk] = world.fighters;
      const think = (current, dt) => S.thinkAll(current, dt, new Set([monk.id]));
      S.placeFighter(world.fighters[0], -0.75, 0);
      S.placeFighter(world.fighters[1], 0.75, 0);
      S.advance(world, 0.3, think);
      monk.cooldown = 9;
      S.throwPunch(world, monk, 'staffSmash', 'head');
      return { world, think };
    },
  },
  sarhu60: { steps: 900, record: [300, 734, 814], make: (S) => plain(S, S.cases.scaledBattle('sarhu', 60, 1)) },
  'sarhu60-table': { steps: 300, record: [300], table: true, make: (S) => plain(S, S.cases.scaledBattle('sarhu', 60, 1)) },
  rout6: {
    steps: 720,
    make: (S) => {
      const men = (count, corner, preset) => Array.from({ length: count }, () => ({ inputs: structuredClone(S.body.PRESETS[preset]), corner }));
      const world = S.createWorld([...men(6, 'red', 'heavy'), ...men(6, 'blue', 'light')], { seed: 5, arena: { halfX: 9, halfZ: 6 } });
      S.thinkAll(world, DT);
      for (const man of world.fighters.filter((fighter) => fighter.corner === 'blue')) man.panicked = true;
      return { world, think: (current, dt) => S.thinkAll(current, dt), advance: 0.25 };
    },
  },
  // test/rout.test.js:212's yield, made by hand after the first think, by a man with a shield and nothing in his hand (a templar, blue:
  // heater; his arming sword and each sidearm he drew let fall first) to the red man: the shield thrown down, dropShield's draws after
  // grantsQuarter's. (Disarmed first: on C8c's base yieldTo's dropWeapon reached physics.js releaseWeapon, A2's, and proved nothing past it.)
  'yield-shield': {
    steps: 1,
    make: (S) => plain(S, S.createWorld([{ inputs: structuredClone(S.cases.WARRIOR.get('plate')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('templar')), corner: 'blue' }], { seed: 7 })),
    after: (S, world) => {
      const man = world.fighters.find((fighter) => fighter.corner === 'blue' && fighter.shield);
      for (let k = 0; k < 4 && man?.weapon?.held; k += 1) S.dropWeapon(world, man, 'dropped');
      if (!man || man.weapon?.held) throw new Error('ai-mind: yield-shield: no blue man with a shield and his hand empty');
      S.mind.yieldTo(world, man, world.fighters.find((fighter) => fighter.corner === 'red'));
    },
  },
};

function plain(S, world) {
  return { world, think: (current, dt) => S.thinkAll(current, dt) };
}

function fieldDuel(S, red, blue, seed, arena, place) {
  return plain(S, S.createWorld([{ inputs: structuredClone(S.cases.WARRIOR.get(red)), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get(blue)), corner: 'blue' }], { seed, arena, place }));
}

/** Makes and drives a fight, `onStep(step)` before each think step (1, 2, ...). The table is on only for a fight that asks it. */
function driveFight(S, key, hooked) {
  const spec = FIGHTS[key];
  S.TABLE_DUEL.enabled = Boolean(spec.table);
  try {
    const { world, think, advance } = spec.make(S);
    let step = 0;
    const counted = (current, dt) => {
      step += 1;
      hooked.step(step);
      think(current, dt);
    };
    hooked.begin(world);
    if (advance) {
      // (test/rout.test.js: whole quarters of a second of advance with the think, to the fight's length.)
      while (step < spec.steps) S.advance(world, advance, counted);
    } else {
      for (let at = 0; at < spec.steps; at += 1) {
        counted(world, DT);
        S.step(world, DT);
      }
    }
    spec.after?.(S, world);
    return world;
  } finally {
    S.TABLE_DUEL.enabled = false;
  }
}

const endOf = (S, world) => ({ hash: S.worldHash(world), snapshot: sha(JSON.stringify(S.snapshotWorld(world))) });

// ---- one fight, in this process ----------------------------------------------------------------------------------------------------------

async function source(hooks) {
  if (hooks) {
    await import('../probe/register.mjs');
    register('./ai-mind-hooks.mjs', import.meta.url, { data: { repoRoot: root } });
  }
  const { loadSource } = await import('../probe/corpus.mjs');
  // (`mind`: ai.js itself, the module loadSource's thinkAll is from, for a setup that calls a function of the mind by hand.)
  return { ...(await loadSource()), mind: await import('../../../src/ai.js') };
}

/** What a call met and did (pass 1's sort): read off its arguments and the state before, and its result, events and draws after. */
function sortOf(name, args, result, before, world, S) {
  const shape = (x) => {
    if (x === undefined) return 'u';
    if (x === null) return 'n';
    if (typeof x === 'boolean') return x ? 't' : 'f';
    if (typeof x === 'number') return Number.isNaN(x) ? 'NaN' : x === 0 ? '0' : x === 1 ? '1' : x === -1 ? '-1' : x === Infinity ? 'inf' : x > 0 ? '+' : '-';
    if (typeof x === 'object' && 'share' in x) return `${shape(x.share)}${x.captor ? 'c' : '-'}`;
    return typeof x;
  };
  const events = world.events.slice(before.events).map((event) => `${event.kind}:${event.effects?.[0] ?? ''}`).join(',');
  const drew = world.rng.state !== before.rng ? 'drew' : '';
  const did = `${shape(result)}|${events}|${drew}`;
  const f = args[1];
  const sideOf = (man) => {
    const side = world.sides?.[man?.corner];
    return !side ? 'none' : side.men >= 4 ? 'big' : 'small';
  };
  switch (name) {
    case 'confidence': return `${args[0].aiDealt?.count ? 1 : 0}${args[0].aiFelt?.count ? 1 : 0}${args[2] ? 'w' : '-'}#${did}`;
    case 'numbersNerve': return `${world.sides?.[args[1]]?.fighting ? 1 : 0}${world.sides?.[args[2]]?.fighting ? 1 : 0}#${did}`;
    case 'routFear': case 'exchangeFear': return `${sideOf(f)}|${before.inThink ? 'think' : '-'}#${did}`;
    case 'companyFear': return `${sideOf(f)}|${before.inThink ? 'think' : '-'}|${before.formed ? 'formed' : ''}#${did}`;
    case 'sideBeaten': case 'rallyChanceNow': case 'nearestFoeAt': case 'knotEnemy': case 'standingFearMapped': case 'crawlShare': case 'trappedShare': return `#${did}`;
    case 'pastFighting': return `${args[0].crawling ? 1 : 0}${args[0].yielded ? 1 : 0}${args[0].spared ? 1 : 0}#${did}`;
    case 'standingFear': return `${before.inThink ? (before.mapped ? 'mapped' : 'near') : 'full'}|${world.arena.works ? 'works' : '-'}#${did}`;
    case 'standingFearNear': return `${world.arena.works ? 'works' : '-'}#${did}`;
    case 'rout': return `${world.arena.open ? 'open' : '-'}|${sideOf(f)}|${args[2] ? 'o' : '-'}#${did}|${f.goTo ? 'goTo' : ''}`;
    case 'givesUp': return `${f.mount ? 'm' : ''}${f.crawling ? 'c' : ''}${f.state}|${args[2] ? 'dt' : '-'}#${did}`;
    case 'yieldTo': return `${before.spared ?? '-'}|${before.held ? 'w' : '-'}${before.shield ? 's' : '-'}#${did}`;
    case 'fearTarget': return `${args[3] ? 'o' : '-'}|${before.ring ? 'ring' : ''}|${f.slot ? 'slot' : ''}|${world.discipline?.[f.corner] ? 'disc' : ''}#${did}`;
    case 'fieldFelt': return `${f.unperceived ? 'unseen' : 'seen'}|${before.kept ? 'had' : '-'}#${did}|${f.fieldFear === before.kept ? 'kept' : 'fresh'}`;
    case 'feelFear': return `${f.body.gear.machine ? 'machine' : ''}|${before.panicked ? 'panicked' : '-'}|${f.fled ? 'fled' : ''}|${args[4] ? 'o' : '-'}#${did}|${f.panicked ? 'panicked' : '-'}|${f.crawling ? 'crawl' : ''}`;
    default: throw new Error(`ai-mind: no sort for ${name}`);
  }
}

/** The state a sort reads before the call. */
function beforeOf(name, args, world, S, ai) {
  const f = args[1];
  const before = { events: world.events.length, rng: world.rng.state, inThink: ai().fieldSeen === world };
  if (name === 'companyFear') before.formed = world.fighters.some((other) => other.corner !== f.corner && other.corner !== 'grey' && other.slot && world.formations?.[other.formation] && Math.hypot(other.x[0] - f.x[0], other.x[2] - f.x[2]) < 6);
  if (name === 'standingFear') before.mapped = Boolean(ai().fieldMap && f.unperceived && ai().fieldMap.sides[f.corner]);
  if (name === 'yieldTo') Object.assign(before, { spared: f.spared, held: Boolean(f.weapon?.held), shield: Boolean(f.shield) });
  if (name === 'fearTarget') before.ring = Boolean(world.arena.ring);
  if (name === 'fieldFelt') before.kept = f.fieldFear;
  if (name === 'feelFear') before.panicked = Boolean(f.panicked);
  return before;
}

/**
 * Runs one fight with every wrapped call on its world (an argument is the world or one of its men) handed to `listen(name, fn, args, world,
 * step)`, which calls through; a call made while the fight is set up (before `begin`) passes through uncounted, in every pass.
 */
function runFight(S, key, listen) {
  let world = null;
  let step = 0;
  const ours = (args) => world !== null && args.some((arg) => arg === world || world.fighters.includes(arg));
  globalThis.__hacsMind = (name, fn, args) => (ours(args) ? listen(name, fn, args, world, step) : fn(...args));
  try {
    return driveFight(S, key, {
      begin: (made) => {
        world = made;
      },
      step: (at) => {
        step = at;
      },
    });
  } finally {
    globalThis.__hacsMind = undefined;
  }
}

async function pass1(key, out) {
  const S = await source(true);
  const ai = () => globalThis.__hacsState.ai();
  const sorts = {};
  const counts = {};
  const corpus = new Set(FIGHTS[key].corpus ?? []);
  const record = FIGHTS[key].record ? new Set(FIGHTS[key].record) : null;
  const all = [];
  const world = runFight(S, key, (name, fn, args, world, step) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    const before = beforeOf(name, args, world, S, ai);
    const result = fn(...args);
    if (name === 'feelFear' && corpus.has(step)) all.push(n);
    if (record && !record.has(step)) return result;
    const sort = sortOf(name, args, result, before, world, S);
    const list = (sorts[name] ??= []);
    if (!list.some((entry) => entry.sort === sort)) list.push({ sort, n, step });
    return result;
  });
  const kinds = {};
  const marks = [];
  for (const event of world.events) {
    kinds[event.kind] = (kinds[event.kind] ?? 0) + 1;
    // (At the think of step s the clock reads (s - 1) dt: the step the event was made in.)
    if (['panic', 'yield', 'fled', 'rally', 'crawl'].includes(event.kind)) marks.push(`${event.kind}@${Math.round(event.time / DT) + 1}`);
  }
  writeFileSync(out, `${JSON.stringify({ fight: key, counts, sorts, corpusFeelFear: all, kinds, marks }, null, 1)}\n`);
}

// ---- pass 2: the chosen calls' records -------------------------------------------------------------------------------------------------

/** snapshotWorld (simsnapshot.js:39), walked again to keep each row's object and first path (for the chain); checked against the source's. */
function rowsOf(value0) {
  const rows = [];
  const objs = [];
  const paths = [];
  const rowOf = new Map();
  const numberOut = (v) => (Number.isNaN(v) ? { n: 'NaN' } : v === Infinity ? { n: 'Inf' } : v === -Infinity ? { n: '-Inf' } : Object.is(v, -0) ? { n: '-0' } : v);
  const enc = (value, path) => {
    if (value === undefined) return { u: 1 };
    if (value === null || typeof value === 'boolean' || typeof value === 'string') return value;
    if (typeof value === 'number') return numberOut(value);
    if (typeof value === 'function') return { f: 1 };
    if (rowOf.has(value)) return { r: rowOf.get(value) };
    const index = rows.length;
    rowOf.set(value, index);
    rows.push(null);
    objs.push(value);
    paths.push(path);
    let row;
    if (ArrayBuffer.isView(value)) row = { t: value.constructor.name, v: Array.from(value, numberOut) };
    else if (Array.isArray(value)) row = { a: Array.from(value, (entry, at) => enc(entry, `${path}[${at}]`)) };
    else if (value instanceof Set) row = { s: [...value].map((entry, at) => enc(entry, `${path}{${at}}`)) };
    else if (value instanceof Map) row = { m: [...value].map(([k, e], at) => [enc(k, `${path}<k${at}>`), enc(e, `${path}<${at}>`)]) };
    else {
      const fields = {};
      for (const key of Object.keys(value)) fields[key] = enc(value[key], `${path}.${key}`);
      row = { o: fields };
    }
    rows[index] = row;
    return { r: index };
  };
  const top = enc(value0, '').r;
  return { root: top, rows: rows.map((row) => JSON.stringify(row)), objs, paths, rowOf };
}

/** One line of the chain: the record `now` against the record before (`was`, or null for the first). */
function chainLine(now, was, recordSha) {
  const header = { sha: recordSha, root: now.root, n: now.rows.length, runs: [] };
  const fresh = [];
  const byPath = was ? new Map(was.paths.map((path, index) => [path, index])) : null;
  // Each row of now: its row before (the same object, else the object first met at the same path), if any.
  const match = now.objs.map((obj, k) => {
    if (!was) return -1;
    const same = was.rowOf.get(obj);
    if (same !== undefined) return same;
    const there = byPath.get(now.paths[k]);
    return there !== undefined && !now.rowOf.has(was.objs[there]) ? there : -1;
  });
  const toNow = new Map();
  match.forEach((i, k) => {
    if (i >= 0) toNow.set(i, k);
  });
  const push = (v) => {
    const last = header.runs[header.runs.length - 1];
    if (last && ((v >= 0 && last[0] >= 0 && last[0] + last[1] === v) || (v === -1 && last[0] === -1))) last[1] += 1;
    else header.runs.push([v, 1]);
  };
  for (let k = 0; k < now.rows.length; k += 1) {
    const i = match[k];
    if (i < 0) {
      push(-1);
      fresh.push(now.rows[k]);
      continue;
    }
    const renumbered = was.rows[i].replace(/\{"r":(\d+)\}/g, (_, n) => {
      const there = toNow.get(Number(n));
      return there === undefined ? '{"r":-1}' : `{"r":${there}}`;
    });
    if (renumbered === now.rows[k]) push(i);
    else {
      header.runs.push([-2 - i, 1]);
      fresh.push(now.rows[k]);
    }
  }
  return `${JSON.stringify(header)}\t${fresh.length ? `{"version":1,"root":0,"rows":[${fresh.join(',')}]}` : ''}`;
}

async function pass2(key, want, out, chainFile) {
  const S = await source(true);
  const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const counts = {};
  const calls = [];
  const lines = [];
  let was = null;
  const world = runFight(S, key, (name, fn, args, world, step) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    if (!want[name]?.includes(n)) return fn(...args);
    // (ai.js's `headcount`, thinkEach's count of the sides, is a module let the codec keeps nothing of (Engine.Fields.g.cs Headcount): a call
    // inside thinkEach is recorded with it null, as arms.mjs records one, and says so (`inThink`). No function of this golden reads it but
    // standingOf (C8b6's), through numbersNerve, whose rows stop at its placeholder.)
    let inThink = false;
    const record = () => {
      const at = probeRoot(world, 'step', undefined, FIELDS);
      if (at.engine.ai?.headcount != null) {
        at.engine.ai.headcount = null;
        inThink = true;
      }
      return withTables(at, PATHS);
    };
    const top = record();
    const now = rowsOf(top);
    const text = `{"version":1,"root":${now.root},"rows":[${now.rows.join(',')}]}`;
    if (text !== JSON.stringify(S.snapshotWorld(top))) throw new Error(`ai-mind: ${key} ${name} #${n}: the chain's walk is not snapshotWorld's`);
    lines.push(chainLine(now, was, sha(text)));
    was = now;
    const tag = (x) => {
      if (x === world) return { w: 0 };
      // (standingFearMapped's `map`: ai.js's fieldMap, the sides' fear map thinkEach made; in the record at engine.ai.fieldMap.)
      if (x != null && x === globalThis.__hacsState.ai().fieldMap) return { fieldMap: 0 };
      if (x === undefined) return { u: 0 };
      if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
      if (typeof x === 'number') return f64(x);
      if (Array.isArray(x)) return x.map(tag);
      if (world.fighters.includes(x)) return { f: x.id };
      if (typeof x === 'object' && Object.getPrototypeOf(x) === Object.prototype) return { o: Object.keys(x).map((k) => [k, tag(x[k])]) };
      throw new Error(`ai-mind: ${name}: an argument or result of class ${x?.constructor?.name}`);
    };
    // (The call's row goes in as the call is entered, in the chain's order: a call it makes is recorded inside it, after it.)
    const call = { fn: name, n, step, rec: lines.length - 1, args: args.map(tag), rng: [world.rng.state, null], result: null, after: null, ...(inThink ? { inThink } : {}) };
    calls.push(call);
    const result = fn(...args);
    call.rng[1] = world.rng.state;
    call.result = tag(result);
    const afterText = JSON.stringify(S.snapshotWorld(record()));
    // (HACS_AI_AFTER=DIR: the record after too, as <fn>-<fight>-<n>.json, for a failing C# row to be read against; the tests read the same
    // variable. The golden keeps its sha256 only.)
    if (process.env.HACS_AI_AFTER) {
      mkdirSync(process.env.HACS_AI_AFTER, { recursive: true });
      writeFileSync(join(process.env.HACS_AI_AFTER, `${name}-${key}-${n}.json`), afterText);
    }
    call.after = afterText === text ? 'same' : sha(afterText);
    return result;
  });
  writeFileSync(chainFile, gzipSync(Buffer.from(`${lines.join('\n')}\n`, 'utf8'), { level: 9 }));
  writeFileSync(out, `${JSON.stringify({ fight: key, calls, end: endOf(S, world) })}\n`);
}

async function plainRun(key, out) {
  const S = await source(false);
  const world = driveFight(S, key, { begin: () => {}, step: () => {} });
  writeFileSync(out, `${JSON.stringify(endOf(S, world))}\n`);
}

// ---- the parent: the passes over FIGHTS, the choice, the golden -----------------------------------------------------------------------

function child(args) {
  execFileSync(process.execPath, [ME, ...args], { stdio: 'inherit', maxBuffer: 1 << 28 });
}

function survey(keys, dir) {
  return keys.map((key) => {
    const file = join(dir, `${key}.pass1.json`);
    child(['--pass1', key, '--out', file]);
    return JSON.parse(readFileSync(file, 'utf8'));
  });
}

/** Every feelFear call at the corpus's steps; then, over the fights in order, the first call of each sort of each function. */
function choose(found) {
  const taken = new Set();
  return found.map(({ fight, sorts, corpusFeelFear }) => {
    const want = {};
    if (corpusFeelFear.length) want.feelFear = [...corpusFeelFear];
    for (const [name, list] of Object.entries(sorts)) {
      for (const { sort, n } of list) {
        if (taken.has(`${name}#${sort}`)) continue;
        taken.add(`${name}#${sort}`);
        (want[name] ??= []).push(n);
      }
    }
    for (const name of Object.keys(want)) want[name] = [...new Set(want[name])].sort((a, b) => a - b);
    return { fight, want };
  });
}

function makeInto(dir) {
  const scratch = mkdtempSync(join(tmpdir(), 'ai-mind-'));
  try {
    const keys = Object.keys(FIGHTS);
    const chosen = choose(survey(keys, scratch));
    const calls = [];
    const fights = [];
    const records = join(dir, 'Probes~', RECORDS);
    mkdirSync(records, { recursive: true });
    for (const { fight, want } of chosen) {
      const wantFile = join(scratch, `${fight}.want.json`);
      writeFileSync(wantFile, JSON.stringify(want));
      const out = join(scratch, `${fight}.pass2.json`);
      child(['--pass2', fight, '--want', wantFile, '--out', out, '--chain', join(records, `${fight}.chain.gz`)]);
      const plainOut = join(scratch, `${fight}.plain.json`);
      child(['--plain', fight, '--out', plainOut]);
      const made = JSON.parse(readFileSync(out, 'utf8'));
      const bare = JSON.parse(readFileSync(plainOut, 'utf8'));
      if (made.end.hash !== bare.hash || made.end.snapshot !== bare.snapshot) {
        throw new Error(`ai-mind: ${fight}: not inert (hooked and recorded: ${JSON.stringify(made.end)}; no hooks: ${JSON.stringify(bare)})`);
      }
      fights.push({ fight, steps: FIGHTS[fight].steps, corpus: FIGHTS[fight].corpus ?? null, record: FIGHTS[fight].record ?? null, table: Boolean(FIGHTS[fight].table), end: made.end });
      calls.push(...made.calls.map((call) => ({ fight, ...call })));
    }
    return { fights, calls };
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}

function golden(dir) {
  const { fights, calls } = makeInto(dir);
  mkdirSync(join(dir, 'Golden'), { recursive: true });
  writeFileSync(join(dir, 'Golden', 'ai-mind.json'), `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/ai-mind.mjs', tables: { fights, calls } }, null, 1)}\n`);
  const byFn = {};
  for (const call of calls) byFn[call.fn] = (byFn[call.fn] ?? 0) + 1;
  console.log(`ai-mind: ${calls.length} calls (${Object.entries(byFn).map(([fn, n]) => `${fn} ${n}`).join(', ')}); inert in all ${fights.length} fights`);
}

const files = (dir) => (existsSync(dir) ? readdirSync(dir).sort() : []);

async function main() {
  if (argument('--pass1')) return pass1(argument('--pass1'), argument('--out'));
  if (argument('--pass2')) return pass2(argument('--pass2'), JSON.parse(readFileSync(argument('--want'), 'utf8')), argument('--out'), argument('--chain'));
  if (argument('--plain')) return plainRun(argument('--plain'), argument('--out'));
  if (argument('--survey')) {
    const dir = mkdtempSync(join(tmpdir(), 'ai-mind-survey-'));
    try {
      for (const found of survey(argument('--survey').split(','), dir)) {
        console.log(`== ${found.fight}: events ${JSON.stringify(found.kinds)}; feelFear at the corpus's steps ${found.corpusFeelFear.length}; ${found.marks.join(' ')}`);
        for (const [name, list] of Object.entries(found.sorts)) console.log(`  ${name} ${found.counts[name]}: ${list.map((entry) => `${entry.sort}@${entry.step}`).join(' ; ')}`);
      }
    } finally {
      rmSync(dir, { recursive: true, force: true });
    }
    return;
  }
  const check = process.argv.includes('--check');
  const fresh = mkdtempSync(join(tmpdir(), 'ai-mind-'));
  try {
    golden(fresh);
    const made = [...files(join(fresh, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-mind.json'];
    if (check) {
      const have = [...files(join(TESTS, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-mind.json'];
      let same = JSON.stringify(made) === JSON.stringify(have);
      if (!same) console.error('ai-mind --check: the files differ');
      for (const file of made) {
        if (!have.includes(file) || !existsSync(join(TESTS, file))) continue;
        if (!readFileSync(join(fresh, file)).equals(readFileSync(join(TESTS, file)))) {
          console.error(`ai-mind --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'ai-mind: up to date' : 'ai-mind: OUT OF DATE (run node unity/Tools~/golden/ai-mind.mjs)');
      process.exitCode = same ? 0 : 1;
      return;
    }
    rmSync(join(TESTS, 'Probes~', RECORDS), { recursive: true, force: true });
    renameSync(join(fresh, 'Probes~', RECORDS), join(TESTS, 'Probes~', RECORDS));
    writeFileSync(join(TESTS, 'Golden', 'ai-mind.json'), readFileSync(join(fresh, 'Golden', 'ai-mind.json')));
  } finally {
    rmSync(fresh, { recursive: true, force: true });
  }
}

await main();
