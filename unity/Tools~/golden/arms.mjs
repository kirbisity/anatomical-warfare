// Golden for slice C7.1 part 3, the arms' functions other slices call (physics.js heldBlades :444 ... aimPoint :2856, and BLOCKING :111):
// their real calls in real fights, each with the state it was made in.
//
//   node unity/Tools~/golden/arms.mjs            -> unity/Assets/Hacs/Sim/Tests/Golden/arms.json and Tests/Probes~/c7-1-arms/ (a rerun is
//                                                   byte-identical; git status on them is the evidence)
//   node unity/Tools~/golden/arms.mjs --check    writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//   node unity/Tools~/golden/arms.mjs --survey <key>,...   pass 1 alone over any fights (stepdump's duel and 2v2, or corpus keys): what
//                                                   each function was called with and what it did, by kind, to choose FIGHTS
//
// How: each fight of FIGHTS runs twice, each time in a child process of its own under the probe hooks (probe/register.mjs) and this
// golden's load hook (arms-hooks.mjs: physics.js hash-checked, the head of each function wrapped in memory; nothing written to src/).
//  1. Pass 1 sorts every call by a kind (KIND: what the call meets, read off its arguments before it runs) and what it did (DID: the events
//     and debris it made, the generator drawn, its result's shape), and keeps the first call of each sort.
//  2. The choice (CAP sorts a function per fight, a sort chosen once over all the fights) names calls by their number among that
//     function's calls in the fight; pass 2 runs the fight again (it is deterministic) and at each named call keeps the probe record of
//     the whole state as the call is entered (gzipped, named by the sha256 of its text: one file per state), its arguments (tagged:
//     {f: id} a man, {weapon: id} his weapon, {gear: id} his kit, {w: 0} the world ...), the generator's state before and after, the
//     result (a reader's), and the sha256 of the probe record as the call returns (the touched objects, key order and all).
// The C# test (ArmsGoldenTests) loads each record, makes the call on it and must give the result and reach the record after by its hash.
// BLOCKING (a set) is kept whole.
//
// Encoding (as ai-world.mjs): a number is f64 "<JS text> <bits hex>"; a string itself; true/false; null; undefined {"u":0}; an array a
// JSON array; an object {"o": [[key, value], ...]} in Object.keys order.

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';
import { f64, root } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`arms golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const TESTS = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests');
const RECORDS = 'c7-1-arms';
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/** The fights (stepdump's duel and 2v2 fought LOOP_STEPS; else a corpus fight, probe/corpus.mjs, driven as the census drives it). */
const FIGHTS = ['duel', 'ride-knight', 'mirror-ronin', 'ride-tepoztopilli', 'mirror-steppeShield', 'mirror-hoplomachus', 'preset-macuahuitl', 'mirror-retiarius', 'riders-knight-saladin'];
const LOOP_STEPS = 1800;
/** Sorts kept per function: in one fight, and over all of them (a writer's that did something first). */
const CAP = { fight: 2, reader: 4, writer: 6 };

const WRITERS = new Set(['afoot', 'dropWeapon', 'dropOffWeapon', 'fitToHands', 'rearm', 'shakenLoose', 'dropShield', 'updatePickup', 'chip', 'breakWeapon', 'breakShield', 'strainGrip']);

// ---- one fight, in this process ----------------------------------------------------------------------------------------------------------

async function source() {
  await import('../probe/register.mjs');
  register('./arms-hooks.mjs', import.meta.url, { data: { repoRoot: root } });
  const { corpus, loadSource } = await import('../probe/corpus.mjs');
  return { ...(await loadSource()), corpus };
}

function fightOf(S, key) {
  const loop = (world) => {
    for (let step = 0; step < LOOP_STEPS; step += 1) {
      S.thinkAll(world, DT);
      S.step(world, DT);
    }
  };
  if (key === 'duel') return { make: () => S.cases.duel('plate', 'tosei', 7), drive: loop };
  if (key === '2v2') return { make: () => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7), drive: loop };
  const fight = S.corpus(S, key.replace(/-/g, ':'))[0] ?? S.corpus(S, key)[0];
  if (!fight) throw new Error(`arms: no fight ${key}`);
  return {
    make: () => {
      S.TABLE_DUEL.enabled = Boolean(fight.table);
      return fight.make();
    },
    drive: (world) => {
      try {
        fight.drive(world);
      } finally {
        S.TABLE_DUEL.enabled = false;
      }
    },
  };
}

/**
 * Whether a call is on the fight's own world (its men, their kits): a call on another world (one the source makes and steps on the side, as
 * a look ahead) is passed through uncounted, in both passes.
 */
function onWorld(name, args, world) {
  const first = args[0];
  if (first === world) return true;
  if (name === 'protectionAt' || name === 'armourPieceAt' || name === 'wornProtection') return world.fighters.some((f) => f.body.gear === first);
  if (name === 'fistsOf') return world.fighters.some((f) => f.body === first);
  return world.fighters.includes(first);
}

/** Runs one fight with every wrapped call on its world handed to `listen(name, fn, args, world)`, which calls through. */
async function runFight(S, key, listen) {
  const setup = fightOf(S, key);
  const world = setup.make();
  globalThis.__hacsArms = (name, fn, args) => (onWorld(name, args, world) ? listen(name, fn, args, world, S) : fn(...args));
  try {
    setup.drive(world);
  } finally {
    globalThis.__hacsArms = undefined;
  }
}

const held = (weapon) => (weapon?.held ? 1 : 0);
const slotOf = (f, weapon) => (weapon == null ? '-' : weapon === f.weapon ? 'w' : weapon === f.offWeapon ? 'o' : 'x');

/** What a call meets, read off its arguments before it runs. */
function kindOf(name, args, world, WORLD, STYLES) {
  const a = args;
  switch (name) {
    case 'heldBlades': return `${held(a[0].weapon)}${held(a[0].offWeapon)}`;
    case 'bladeFor': return `${held(a[0].offWeapon)}|${a[1]?.path}|${a[1]?.limb?.[0] === a[0].offWeapon?.main}`;
    case 'strokeOf': return `${a[0].punch ? a[0].punch.spec.path : '-'}|${slotOf(a[0], a[1])}|${held(a[1])}|${a[0].punch?.with ? 1 : 0}`;
    case 'afoot': return `${held(a[1].weapon)}|${a[1].weapon?.spec.saddleOnly ? 1 : 0}|${a[1].footStyle ?? '-'}|${a[1].state}`;
    case 'dropWeapon': return `${a[2]}|${a[1].state}|${held(a[1].weapon)}|${a[1].weapon?.spec.mounted ? 1 : 0}|${held(a[1].offWeapon)}|${a.length}`;
    case 'dropOffWeapon': return `${a[2]}|${a[1].state}|${held(a[1].offWeapon)}|${STYLES[a[1].style]?.single ? 1 : 0}|${a.length}`;
    case 'fitToHands': return `${a[1].shield ? 1 : 0}|${held(a[1].offWeapon)}|${held(a[1].weapon)}|${a[1].weapon?.twoHanded ? 1 : 0}|${a[1].broken?.size ?? 0}|${a[1].severed?.length ?? 0}`;
    case 'rearm': return `${a[1].state}|${a[1].sidearmDrawn ? 1 : 0}|${a[1].mount ? 1 : 0}|${STYLES[a[1].style]?.fallback ?? '-'}`;
    case 'shakenLoose': return `${held(a[1].weapon)}|${held(a[1].offWeapon)}|${a[1].shield ? 1 : 0}`;
    case 'dropShield': return `${a[2]}|${a[1].shield ? 1 : 0}|${a.length}`;
    case 'updatePickup': return a[1].pickup ? `${world.debris[a[1].pickup.debris]?.kind}|${a[1].pickup.t + a[2] >= WORLD.weapons.pickupSeconds ? 'due' : 'stooping'}` : 'none';
    case 'protectionAt': return `${a[1]}|${a[2] == null ? 'whole' : 'at'}`;
    case 'armourPieceAt': return `${a[1].replace(/^[lr](?=[A-Z])/, '')}|${a[2] == null ? 'whole' : 'at'}`;
    case 'wornProtection': return `${a[3].keep >= 1 ? 'whole' : 'worn'}|${a[3].gone ? 1 : 0}|${a[1] === 'head' ? 'head' : 'part'}`;
    case 'alongPart': return a[1];
    case 'chip': return `${a[1].weapon?.spec.brittle ? 1 : 0}|${a[1].weapon?.dulled ? 1 : 0}`;
    case 'breakWeapon': return `${a[3]}|${a[4]}|${a[5] === undefined ? 'tip' : a[5] === null ? 'null' : 'at'}|${slotOf(a[1], a[2])}`;
    case 'breakShield': return `${a[1].shield ? 1 : 0}`;
    case 'strainGrip': {
      const weapon = a[4] ?? a[1].weapon;
      return `${slotOf(a[1], weapon)}|${a[5] == null ? 'none' : 'along'}|${weapon?.twoHanded ? 2 : 1}|${weapon?.spec.tethered ? 't' : ''}|${a.length}`;
    }
    case 'fistsOf': return `${a[0].inputs.gloves}`;
    case 'opponentFor': return a[1].focus === undefined ? 'nofocus' : 'focus';
    case 'aimPoint': return `${a[1]}|${a[2] ? 1 : 0}|${a[1] === 'horse' && a[0].mount ? 'm' : ''}|${a[1] === 'blade' ? held(a[0].weapon) : ''}`;
    default: throw new Error(`arms: no kind for ${name}`);
  }
}

/** What a call did: a writer's events (kinds), debris and draws; a reader's result's shape. */
function didOf(name, args, result, before, world, WORLD) {
  if (WRITERS.has(name)) {
    const kinds = world.events.slice(before.events).map((event) => event.kind).join(',');
    return `${kinds}|${world.debris.length - before.debris}|${world.rng.state !== before.rng ? 'drew' : ''}`;
  }
  if (result === null || result === undefined) return String(result);
  switch (name) {
    case 'heldBlades': return String(result.length);
    case 'bladeFor': return slotOf(args[0], result);
    case 'strokeOf': return result === args[0].punch ? 'punch' : 'with';
    case 'protectionAt': case 'wornProtection': return `${Object.keys(result).join(',')}|${result.deflects}|${result.stuff}`;
    case 'armourPieceAt': return result.material;
    case 'alongPart': return result === 0 || result === 1 ? String(result) : 'mid';
    case 'fistsOf': return result === WORLD.fists.gloved ? 'gloved' : 'bare';
    default: return typeof result;
  }
}

async function pass1(key, out) {
  const S = await source();
  const { WORLD } = await import('../../../src/physics/config.js');
  const { STYLES } = await import('../../../src/moves.js');
  const sorts = {};
  const counts = {};
  await runFight(S, key, (name, fn, args, world) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    const kind = kindOf(name, args, world, WORLD, STYLES);
    const before = { events: world.events.length, debris: world.debris.length, rng: world.rng.state };
    const result = fn(...args);
    const sort = `${kind}#${didOf(name, args, result, before, world, WORLD)}`;
    const list = (sorts[name] ??= []);
    if (!list.some((entry) => entry.sort === sort)) list.push({ sort, n });
    return result;
  });
  writeFileSync(out, `${JSON.stringify({ fight: key, counts, sorts }, null, 1)}\n`);
}

// ---- pass 2: the chosen calls' records -------------------------------------------------------------------------------------------------

function encoder(world, S, last) {
  const { MOVES } = S.moves;
  const fighterOf = (x) => world.fighters.find((f) => f === x);
  const enc = (x) => {
    if (x === undefined) return { u: 0 };
    if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
    if (typeof x === 'number') return f64(x);
    if (Array.isArray(x)) return x.map(enc);
    if (typeof x !== 'object') throw new Error(`arms: a ${typeof x}`);
    return { o: Object.keys(x).map((key) => [key, enc(x[key])]) };
  };
  const tag = (x) => {
    if (x === world) return { w: 0 };
    if (x === undefined || x === null || typeof x !== 'object') return enc(x);
    if (Array.isArray(x)) return x.map(tag);
    const f = fighterOf(x);
    if (f) return { f: f.id };
    for (const man of world.fighters) {
      if (x === man.weapon) return { weapon: man.id };
      if (x === man.offWeapon) return { offWeapon: man.id };
      if (x === man.body.gear) return { gear: man.id };
      if (x === man.body) return { body: man.id };
      if (man.punch && x === man.punch.spec) return { punchSpec: man.id };
      if (man.punch?.with && x === man.punch.with.spec) return { withSpec: man.id };
      if (x === man.punch) return { punch: man.id };
      if (man.punch?.with && x === man.punch.with) return { with: man.id };
    }
    const move = Object.keys(MOVES).find((name) => MOVES[name] === x);
    if (move) return { move };
    if (last.protection && x === last.protection.result) return { protectionAt: last.protection.args.map(tag) };
    if (x === S.WORLD.fists.gloved) return { fists: 'gloved' };
    if (x === S.WORLD.fists.bare) return { fists: 'bare' };
    // Anything else as its data, deep (armourWornAt's `{ keep, gape, gone }`; a guard with its kit's `bullet` and `regions`; a coverage piece).
    return { plain: enc(x) };
  };
  return { enc, tag };
}

async function pass2(key, want, recordsDir, out) {
  const S0 = await source();
  const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const moves = await import('../../../src/moves.js');
  const { WORLD } = await import('../../../src/physics/config.js');
  const counts = {};
  const calls = [];
  const last = { protection: null };
  mkdirSync(recordsDir, { recursive: true });
  await runFight(S0, key, (name, fn, args, world, S) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    if (!want[name]?.includes(n)) {
      const result = fn(...args);
      if (name === 'protectionAt') last.protection = { result, args };
      return result;
    }
    const { enc, tag } = encoder(world, { ...S, moves, WORLD }, last);
    // (ai.js's `headcount`: a cache thinkEach makes as it starts and clears as it ends (ai.js:1005, :969), a module let of ai.js that no
    // arms function can reach; the census has it null at every boundary and the codec keeps nothing of it (Engine.Fields.g.cs Headcount).
    // A call made inside thinkEach is recorded with it null, as between steps, and says so: `inThink`.)
    let inThink = false;
    const record = () => {
      const at = probeRoot(world, 'step', undefined, FIELDS);
      if (at.engine.ai?.headcount != null) {
        at.engine.ai.headcount = null;
        inThink = true;
      }
      return JSON.stringify(S.snapshotWorld(withTables(at, PATHS)));
    };
    const text = record();
    const file = `${sha(text).slice(0, 16)}.json.gz`;
    if (!existsSync(join(recordsDir, file))) writeFileSync(join(recordsDir, file), gzipSync(Buffer.from(text, 'utf8'), { level: 9 }));
    const tagged = args.map(tag);
    const rngBefore = world.rng.state;
    const result = fn(...args);
    const rngAfter = world.rng.state;
    const after = record();
    const reader = !WRITERS.has(name);
    calls.push({
      fn: name, n, step: world.steps, record: `${key}/${file}`, args: tagged, rng: [rngBefore, rngAfter],
      result: reader ? tag(result) : { u: 0 }, after: after === text ? 'same' : sha(after), ...(inThink ? { inThink } : {}),
    });
    if (name === 'protectionAt') last.protection = { result, args };
    return result;
  });
  writeFileSync(out, `${JSON.stringify({ fight: key, calls })}\n`);
}

// ---- the parent: both passes over FIGHTS, the choice, the golden ----------------------------------------------------------------------

function child(args) {
  execFileSync(process.execPath, [ME, ...args], { stdio: 'inherit' });
}

function survey(keys, dir) {
  const found = [];
  for (const key of keys) {
    const file = join(dir, `${key}.pass1.json`);
    child(['--pass1', key, '--out', file]);
    found.push(JSON.parse(readFileSync(file, 'utf8')));
  }
  return found;
}

function choose(found) {
  const taken = new Set();
  const all = {};
  // (A writer's sort that made an event or debris or drew, before one that did nothing.)
  const did = (name, sort) => (WRITERS.has(name) && /#\|0\|$/.test(sort) ? 1 : 0);
  return found.map(({ fight, sorts }) => {
    const want = {};
    for (const [name, list] of Object.entries(sorts)) {
      let kept = 0;
      const ordered = [...list].sort((a, b) => did(name, a.sort) - did(name, b.sort));
      for (const { sort, n } of ordered) {
        if (kept >= CAP.fight || (all[name] ?? 0) >= (WRITERS.has(name) ? CAP.writer : CAP.reader) || taken.has(`${name}#${sort}`)) continue;
        taken.add(`${name}#${sort}`);
        (want[name] ??= []).push(n);
        kept += 1;
        all[name] = (all[name] ?? 0) + 1;
      }
      want[name]?.sort((a, b) => a - b);
    }
    return { fight, want };
  });
}

function makeInto(dir) {
  const scratch = mkdtempSync(join(tmpdir(), 'arms-golden-'));
  try {
    const chosen = choose(survey(FIGHTS, scratch));
    const calls = [];
    for (const { fight, want } of chosen) {
      const wantFile = join(scratch, `${fight}.want.json`);
      writeFileSync(wantFile, JSON.stringify(want));
      const out = join(scratch, `${fight}.pass2.json`);
      child(['--pass2', fight, '--want', wantFile, '--records', join(dir, 'Probes~', RECORDS, fight), '--out', out]);
      calls.push(...JSON.parse(readFileSync(out, 'utf8')).calls.map((call) => ({ fight, ...call })));
    }
    return calls;
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}

async function golden(dir) {
  const calls = makeInto(dir);
  const { BLOCKING } = await import('../../../src/physics.js');
  const tables = { blocking: [...BLOCKING], fights: FIGHTS, calls };
  mkdirSync(join(dir, 'Golden'), { recursive: true });
  writeFileSync(join(dir, 'Golden', 'arms.json'), `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/arms.mjs', tables }, null, 1)}\n`);
  const byFn = {};
  for (const call of calls) byFn[call.fn] = (byFn[call.fn] ?? 0) + 1;
  console.log(`arms: ${calls.length} calls (${Object.entries(byFn).map(([fn, n]) => `${fn} ${n}`).join(', ')})`);
}

/** Every file under `dir`, relative, sorted. */
function files(dir, under = dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? files(path, under) : [relative(under, path).replace(/\\/g, '/')];
  }).sort();
}

async function main() {
  if (argument('--pass1')) return pass1(argument('--pass1'), argument('--out'));
  if (argument('--pass2')) return pass2(argument('--pass2'), JSON.parse(readFileSync(argument('--want'), 'utf8')), argument('--records'), argument('--out'));
  if (argument('--survey')) {
    const dir = mkdtempSync(join(tmpdir(), 'arms-survey-'));
    try {
      for (const found of survey(argument('--survey').split(','), dir)) {
        console.log(`== ${found.fight}`);
        for (const [name, list] of Object.entries(found.sorts)) console.log(`  ${name} ${found.counts[name]}: ${list.map((entry) => entry.sort).join(' ; ')}`);
      }
    } finally {
      rmSync(dir, { recursive: true, force: true });
    }
    return;
  }
  const check = process.argv.includes('--check');
  const fresh = mkdtempSync(join(tmpdir(), 'arms-'));
  try {
    await golden(fresh);
    const made = [...files(join(fresh, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/arms.json'];
    if (check) {
      const have = [...files(join(TESTS, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/arms.json'];
      let same = JSON.stringify(made) === JSON.stringify(have);
      if (!same) console.error('arms --check: the files differ');
      for (const file of made) {
        if (!have.includes(file) || !existsSync(join(TESTS, file))) continue;
        if (!readFileSync(join(fresh, file)).equals(readFileSync(join(TESTS, file)))) {
          console.error(`arms --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'arms: up to date' : 'arms: OUT OF DATE (run node unity/Tools~/golden/arms.mjs)');
      process.exitCode = same ? 0 : 1;
      return;
    }
    rmSync(join(TESTS, 'Probes~', RECORDS), { recursive: true, force: true });
    renameSync(join(fresh, 'Probes~', RECORDS), join(TESTS, 'Probes~', RECORDS));
    writeFileSync(join(TESTS, 'Golden', 'arms.json'), readFileSync(join(fresh, 'Golden', 'arms.json')));
  } finally {
    rmSync(fresh, { recursive: true, force: true });
  }
}

await main();
