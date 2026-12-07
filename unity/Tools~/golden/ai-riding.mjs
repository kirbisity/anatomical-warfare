// Golden for slice B5 (the riders): riding.js's ride (:593) and standToRider (:1145) with the helpers they call (keepLane :227, contactTime
// :344, steerBlow :359, passWidth :573, robotJumps :746, threatsTo :798, clearShot :859, bodyOf :887, couchLance :1000), and doctrine.js's
// riders (doctrineRide :516, podOf :136, lancerPrey :361, gammaPrey :398) on their real calls in real fights, each with the state it was made
// in (arms.mjs's way, ai-ranged.mjs's tool). blowReach, strikeInPassing, awayFrom, skirmish, resupply, alphaRide and gammaRide are wrapped
// too (their sorts: which branches the fights reach), but take a closure or a spec copy as an argument, so they are proven through ride's rows.
//
//   node unity/Tools~/golden/ai-riding.mjs           -> unity/Assets/Hacs/Sim/Tests/Golden/ai-riding.json and Tests/Probes~/b5-riding/ (a
//                                                      rerun is byte-identical; git status on them is the evidence)
//   node unity/Tools~/golden/ai-riding.mjs --check   writes them again into a fresh temporary folder and fails (exit 1) unless byte for byte the same
//   node unity/Tools~/golden/ai-riding.mjs --survey <fight>,...   pass 1 alone: each function's sorts (what its calls met and did), by fight
//
// How: each fight of FIGHTS runs three times, each in a child process of its own under the probe hooks (probe/register.mjs):
//  0. plain: without this golden's hook; the fight's end, worldHash and the sha256 of its snapshot (simsnapshot.js), is the reference;
//  1. pass 1, under ai-riding-hooks.mjs (riding.js and doctrine.js hash-checked, each covered function rebound to a wrapper in memory; nothing
//     written to src/): every call is sorted by a kind (what it meets, read off its arguments before it runs) and what it did (the fighter's
//     and his horse's keys it changed, the result's shape, the generator drawn, the events made); the first call of each sort is kept;
//  2. the choice: a sort reached by no call kept so far (any fight), at most CAP per function per fight and CAP.all over all fights, of the
//     functions the C# test can call (CALLABLE); pass 2 runs the fight again and at each chosen call keeps the probe record of the whole state
//     as the call is entered (gzipped, named by the sha256 of its text), its arguments (tagged: {f: id} a man, {w: 0} the world, {style: key} a
//     STYLES entry, {move: key} a MOVES entry, {couched: key} a STYLES entry's couchedCharge, {archer: 0} RIDING.archer, {picture: corner}
//     world.doctrine[corner], {opts: [[key, value], ...]} an options object in its own key order, {fn: name} a function passed, {plain: ...}
//     anything else), the generator's state before and after, the result, and the sha256 of the probe record as it returns.
// The fight's end under passes 1 and 2 must be the plain run's (the hooks and the recording are inert): the tool fails otherwise.
// The C# test (AiRidingGoldenTests) loads each record, makes the call on it, and must give the result, the generator's state and the record after.
// No folder is removed whole: a run writes into fresh temporary folders, and a stale record in the test's folder is removed file by file.
//
// Encoding (as arms.mjs): a number is f64 "<JS text> <bits hex>"; a string itself; true/false; null; undefined {"u":0}; an array a JSON array;
// an object {"o": [[key, value], ...]} in Object.keys order (a man inside it {f: id}).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmdirSync, statSync, unlinkSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';
import { f64, root } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`ai-riding golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const TESTS = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests');
const RECORDS = 'b5-riding';
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/**
 * The fights, cheap ones first (a sort is kept from the first fight that reaches it), each as probe/corpus.mjs makes and drives it:
 * - riders:knight:saladin: two riders meeting (test/mounted.test.js 'two alike on horseback'): the charge, past, wheel, the mêlée beside;
 * - ride:<preset>: a rider against a yari footman (test/mounted.test.js): the man on foot's standToRider (braced, off the line, after the
 *   rider), the couched lance (knight), the horse archer (kheshig, tametomo), the three-eyed gun from the saddle (threeEyed), the robot dogs
 *   (dogGo2's ram, dogVision60's turret);
 * - battle:sarhu60: Sarhu's sixty, the Manchu and Ming horse among their foot (roundOwnFoot, keepLane among comrades);
 * - pistol:beta:knight: a Kirbisity beta (a side of pods: podOf, doctrineRide's first lines for a man of a pod on foot).
 */
const FIGHTS = (process.env.HACS_RIDING_FIGHTS ?? 'riders:knight:saladin,ride:knight,ride:kheshig,ride:threeEyed,ride:saladin,ride:tametomo,ride:dogGo2,ride:dogVision60,battle:sarhu60,pistol:beta:knight').split(',');
/** Sorts kept per function: in one fight (the battles' records are large: fewer), and over all of them; ride's, with its many branches, more. */
const CAP = { fight: 3, big: 2, all: 10, ride: { fight: 6, big: 4, all: 24 }, standToRider: { fight: 4, big: 3, all: 12 } };
const BIG = (fight) => fight.startsWith('battle:') || fight.startsWith('scenario:') || fight.startsWith('story:') || fight.startsWith('custom:');
/** The functions the C# test calls (the rest are wrapped for their sorts alone). */
const CALLABLE = new Set(['ride', 'standToRider', 'keepLane', 'contactTime', 'steerBlow', 'passWidth', 'robotJumps', 'threatsTo', 'clearShot', 'bodyOf', 'couchLance', 'doctrineRide', 'podOf', 'lancerPrey', 'gammaPrey']);

/** The fighter keys these functions may write: those that changed name what the call did. */
const KEYS = ['move', 'strafe', 'running', 'goTo', 'focus', 'aimAt', 'cooldown', 'pod'];

// ---- the fights --------------------------------------------------------------------------------------------------------------------------

async function source(hooked) {
  await import('../probe/register.mjs');
  if (hooked) register('./ai-riding-hooks.mjs', import.meta.url, { data: { repoRoot: root } });
  const corpus = await import('../probe/corpus.mjs');
  const riding = await import('../../../src/riding.js');
  return { ...(await corpus.loadSource()), corpus, RIDING: riding.RIDING };
}

/** Runs one fight (a corpus fight by its own make and drive, TABLE_DUEL as the corpus sets it) with every covered call on its world handed to `listen`. */
function runFight(S, key, listen) {
  let world = null;
  const ours = (args) => args.includes(world) || world.fighters.includes(args[0]) || world.fighters.includes(args[1]);
  globalThis.__hacsRiding = listen ? (name, fn, args) => (world && ours(args) ? listen(name, fn, args, world) : fn(...args)) : undefined;
  try {
    const fight = S.corpus.corpus(S, key)[0];
    if (!fight) throw new Error(`ai-riding: no corpus fight ${key}`);
    world = S.corpus.runFight(S, fight, (made) => { world = made; });
  } finally {
    globalThis.__hacsRiding = undefined;
  }
  return { hash: S.worldHash(world), snapshot: sha(JSON.stringify(S.snapshotWorld(world))) };
}

// ---- pass 1: the sorts -------------------------------------------------------------------------------------------------------------------

const ONE = new Set(['steerBlow', 'podOf']);
const manOf = (name, args) => (ONE.has(name) ? args[0] : name === 'contactTime' || name === 'passWidth' ? args[0] : args[1]);
const keysOf = (f) => [...KEYS.map((key) => JSON.stringify(f?.[key]) ?? 'u'), f?.punch?.type ?? '-', f?.ride?.phase ?? '-', f?.mount?.goal ? (f.mount.goal.speed > 0 ? 'go' : 'stand') : '-'];
const KEY_NAMES = [...KEYS, 'punch', 'ride', 'goal'];
const on = (x) => (x ? 1 : 0);

/** What a call meets, read off its arguments before it runs. */
function kindOf(name, args, world) {
  const f = manOf(name, args);
  if (!f || typeof f !== 'object') return '-';
  const w = f.weapon;
  const kit = w?.held ? (w.spec.bow ? 'bow' : w.spec.ranged ? (w.spent ? 'spent' : 'gun') : `${w.kind}`) : 'none';
  const pod = f.body?.inputs?.pod ?? '-';
  switch (name) {
    case 'ride': {
      const opponent = args[2];
      return `${opponent.state}|om${on(opponent.mount)}|${kit}|${f.ride?.phase ?? 'new'}|p${on(f.punch)}|cd${on(f.cooldown > 0)}|legs${on(f.mount?.spec?.legs)}|tr${on(world.trains?.[f.corner])}`;
    }
    case 'standToRider': return `${kit}|p${on(f.punch)}|cd${on(f.cooldown > 0)}|${args[2].mount?.state}`;
    case 'keepLane': return `${world.horses.filter((h) => h.corner === f.corner).length > 1 ? 'friends' : 'alone'}`;
    case 'steerBlow': return `${f.punch?.spec?.path}|at${on(f.punch?.at)}|l${on(f.punch?.load > 0)}`;
    case 'contactTime': return `${args[1]?.path}|${args[1]?.mode}|from${on(args[2])}`;
    case 'passWidth': return `l${on(args[3])}|om${on(args[1]?.mount)}`;
    case 'doctrineRide': return `${world.sideDoctrines?.[f.corner] ?? '-'}|${pod}|${f.pod?.phase ?? '-'}|m${on(f.mount)}`;
    case 'podOf': return `${pod}|${f.body?.inputs?.doctrine ?? '-'}`;
    default: return `${kit}|${pod}`;
  }
}

/** A result's shape, for the sorts. */
function shapeOf(result) {
  if (result === undefined) return 'u';
  if (result === null) return 'n';
  if (typeof result === 'boolean' || typeof result === 'string') return String(result);
  if (typeof result === 'number') return result > 0 ? '+' : result < 0 ? '-' : '0';
  if (Array.isArray(result)) return `a${Math.min(result.length, 2)}`;
  if (typeof result.id === 'number' && result.x) return 'man';
  return 'o';
}

/** What a call did: the fighter's keys it changed, the result's shape, the draws and the events. */
function didOf(before, after, result, drew, events) {
  const changed = KEY_NAMES.filter((key, i) => before[i] !== after[i]).join(',');
  return `${changed}|${shapeOf(result)}|${drew ? 'drew' : ''}|${events}`;
}

async function pass1(key, out) {
  const S = await source(true);
  const sorts = {};
  const counts = {};
  const end = runFight(S, key, (name, fn, args, world) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    const f = manOf(name, args);
    const kind = kindOf(name, args, world);
    const before = keysOf(f);
    const rng = world.rng.state;
    const eventsBefore = world.events.length;
    let result;
    let threw = null;
    try {
      result = fn(...args);
    } catch (error) {
      threw = error;
    }
    const did = threw ? `threw ${threw.message}` : didOf(before, keysOf(f), result, world.rng.state !== rng, world.events.slice(eventsBefore).map((event) => event.kind).join(','));
    const sort = `${kind}#${did}`;
    const list = (sorts[name] ??= []);
    if (!list.some((entry) => entry.sort === sort)) list.push({ sort, n });
    if (threw) throw threw;
    return result;
  });
  writeFileSync(out, `${JSON.stringify({ fight: key, end, counts, sorts }, null, 1)}\n`);
}

async function plainRun(key, out) {
  const S = await source(false);
  writeFileSync(out, JSON.stringify({ fight: key, end: runFight(S, key, null) }));
}

// ---- pass 2: the chosen calls' records -------------------------------------------------------------------------------------------------

function encoder(world, S) {
  const { STYLES, MOVES } = S.moves;
  const enc = (x) => {
    if (x === undefined) return { u: 0 };
    if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
    if (typeof x === 'number') return f64(x);
    if (Array.isArray(x)) return x.map(enc);
    if (typeof x === 'function') return { fn: x.name };
    if (typeof x !== 'object') throw new Error(`ai-riding: a ${typeof x}`);
    return { o: Object.keys(x).map((key) => [key, enc(x[key])]) };
  };
  const tag = (x, at) => {
    if (x === world) return { w: 0 };
    if (typeof x === 'function') return { fn: x.name };
    if (x === undefined || x === null || typeof x !== 'object') return enc(x);
    if (Array.isArray(x)) return x.map((item) => tag(item));
    const f = world.fighters.find((man) => man === x);
    if (f) return { f: f.id };
    const style = Object.keys(STYLES).find((name) => STYLES[name] === x);
    if (style) return { style };
    const move = Object.keys(MOVES).find((name) => MOVES[name] === x);
    if (move) return { move };
    const couched = Object.keys(STYLES).find((name) => STYLES[name].couchedCharge === x);
    if (couched) return { couched };
    if (x === S.RIDING.archer) return { archer: 0 };
    const picture = Object.keys(world.doctrine ?? {}).find((corner) => world.doctrine[corner] === x);
    if (picture) return { picture };
    if (at === 'opts') return { opts: Object.keys(x).map((key) => [key, tag(x[key])]) };
    return { o: Object.keys(x).map((key) => [key, tag(x[key])]) };
  };
  return { enc, tag };
}

/** The options argument's place, by function (ride's { gunfight }, doctrineRide's { ride, gunfight }). */
const OPTS = { ride: 5, doctrineRide: 5 };

async function pass2(key, want, recordsDir, out) {
  const S0 = await source(true);
  const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  const moves = await import('../../../src/moves.js');
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const counts = {};
  const calls = [];
  mkdirSync(recordsDir, { recursive: true });
  const end = runFight(S0, key, (name, fn, args, world) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    if (!want[name]?.includes(n)) return fn(...args);
    const { tag } = encoder(world, { moves, RIDING: S0.RIDING });
    // (ai.js's `headcount`: thinkEach's cache, a module let none of these functions reads; null at every boundary. A call made inside
    // thinkEach is recorded with it null, as between steps, and says so: `inThink`, as arms.mjs and ai-ranged.mjs do.)
    let inThink = false;
    const record = () => {
      const at = probeRoot(world, 'step', undefined, FIELDS);
      if (at.engine.ai?.headcount != null) {
        at.engine.ai.headcount = null;
        inThink = true;
      }
      return JSON.stringify(S0.snapshotWorld(withTables(at, PATHS)));
    };
    const text = record();
    const file = `${sha(text).slice(0, 16)}.json.gz`;
    if (!existsSync(join(recordsDir, file))) writeFileSync(join(recordsDir, file), gzipSync(Buffer.from(text, 'utf8'), { level: 9 }));
    const tagged = args.map((arg, i) => tag(arg, OPTS[name] === i ? 'opts' : undefined));
    const rngBefore = world.rng.state;
    let result;
    let threw = null;
    try {
      result = fn(...args);
    } catch (error) {
      threw = error;
    }
    const rngAfter = world.rng.state;
    const after = record();
    // (A bisect's aid, off by default and writing nothing the golden holds: the source's record after the call, for the C# test to diff its save against.)
    if (process.env.HACS_RIDING_AFTER_DIR) writeFileSync(join(process.env.HACS_RIDING_AFTER_DIR, `${key.replace(/:/g, '_')}-${name}-${n}.json`), after);
    calls.push({
      fn: name, n, step: world.steps, record: `${key.replace(/:/g, '_')}/${file}`, args: tagged, rng: [rngBefore, rngAfter],
      result: threw ? { threw: threw.message } : tag(result), after: after === text ? 'same' : sha(after), ...(inThink ? { inThink } : {}),
    });
    if (threw) throw threw;
    return result;
  });
  writeFileSync(out, `${JSON.stringify({ fight: key, end, calls })}\n`);
}

// ---- the parent: the passes over FIGHTS, the inertness check, the choice, the golden -----------------------------------------------------

function child(args) {
  execFileSync(process.execPath, [ME, ...args], { stdio: 'inherit' });
}

function survey(keys, dir) {
  return keys.map((key) => {
    const file = join(dir, `${key.replace(/:/g, '_')}.pass1.json`);
    child(['--pass1', key, '--out', file]);
    return JSON.parse(readFileSync(file, 'utf8'));
  });
}

function choose(found) {
  const taken = new Set();
  const all = {};
  return found.map(({ fight, sorts }) => {
    const want = {};
    for (const [name, list] of Object.entries(sorts)) {
      if (!CALLABLE.has(name)) continue;
      const cap = CAP[name] ?? CAP;
      const most = BIG(fight) ? cap.big : cap.fight;
      let kept = 0;
      for (const { sort, n } of list) {
        // (A sort is the call's kind and what it did; one already kept in an earlier fight is no news.)
        if (kept >= most || (all[name] ?? 0) >= cap.all || taken.has(`${name}#${sort}`)) continue;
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

const sameEnd = (a, b) => a.hash === b.hash && a.snapshot === b.snapshot;

function makeInto(dir, scratch) {
  const found = survey(FIGHTS, scratch);
  const chosen = choose(found);
  const calls = [];
  const ends = [];
  for (const [index, { fight, want }] of chosen.entries()) {
    const tagged = fight.replace(/:/g, '_');
    const plainFile = join(scratch, `${tagged}.plain.json`);
    child(['--plain', fight, '--out', plainFile]);
    const plain = JSON.parse(readFileSync(plainFile, 'utf8')).end;
    const wantFile = join(scratch, `${tagged}.want.json`);
    writeFileSync(wantFile, JSON.stringify(want));
    const out = join(scratch, `${tagged}.pass2.json`);
    child(['--pass2', fight, '--want', wantFile, '--records', join(dir, 'Probes~', RECORDS, tagged), '--out', out]);
    const made = JSON.parse(readFileSync(out, 'utf8'));
    // The hooks and the recording are inert: the fight ends as it does without them.
    if (!sameEnd(plain, found[index].end) || !sameEnd(plain, made.end)) {
      throw new Error(`ai-riding: ${fight} ends otherwise under the hooks (plain ${JSON.stringify(plain)}, pass 1 ${JSON.stringify(found[index].end)}, pass 2 ${JSON.stringify(made.end)})`);
    }
    ends.push({ fight, worldHash: plain.hash, snapshot: plain.snapshot });
    calls.push(...made.calls.map((call) => ({ fight, ...call })));
  }
  return { calls, ends, sorts: found.map(({ fight, counts, sorts }) => ({ fight, counts, sorts })) };
}

function golden(dir, scratch) {
  const { calls, ends, sorts } = makeInto(dir, scratch);
  mkdirSync(join(dir, 'Golden'), { recursive: true });
  writeFileSync(join(dir, 'Golden', 'ai-riding.json'), `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/ai-riding.mjs', tables: { fights: FIGHTS, inert: ends, calls } }, null, 1)}\n`);
  writeFileSync(join(dir, 'sorts.json'), `${JSON.stringify(sorts, null, 1)}\n`);
  const byFn = {};
  for (const call of calls) byFn[call.fn] = (byFn[call.fn] ?? 0) + 1;
  console.log(`ai-riding: ${calls.length} calls (${Object.entries(byFn).map(([fn, n]) => `${fn} ${n}`).join(', ')}); inert on ${ends.length} fights`);
}

/** Every file under `dir`, relative, sorted. */
function files(dir, under = dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? files(path, under) : [relative(under, path).replace(/\\/g, '/')];
  }).sort();
}

/** Removes the files of `dir` not in `keep` one by one, then any folder left empty (no folder is removed whole). */
function prune(dir, keep) {
  for (const file of files(dir)) if (!keep.has(file)) unlinkSync(join(dir, file));
  const folders = (at) => readdirSync(at).filter((name) => statSync(join(at, name)).isDirectory()).map((name) => join(at, name));
  for (const folder of existsSync(dir) ? folders(dir) : []) if (readdirSync(folder).length === 0) rmdirSync(folder);
}

async function main() {
  if (argument('--pass1')) return pass1(argument('--pass1'), argument('--out'));
  if (argument('--plain')) return plainRun(argument('--plain'), argument('--out'));
  if (argument('--pass2')) return pass2(argument('--pass2'), JSON.parse(readFileSync(argument('--want'), 'utf8')), argument('--records'), argument('--out'));
  if (argument('--survey')) {
    const dir = mkdtempSync(join(tmpdir(), 'ai-riding-survey-'));
    for (const found of survey(argument('--survey').split(','), dir)) {
      console.log(`== ${found.fight}`);
      for (const [name, list] of Object.entries(found.sorts)) console.log(`  ${name} ${found.counts[name]}: ${list.map((entry) => entry.sort).join(' ; ')}`);
    }
    return;
  }
  const check = process.argv.includes('--check');
  const sortsOut = argument('--sorts');
  const fresh = mkdtempSync(join(tmpdir(), 'ai-riding-'));
  const scratch = mkdtempSync(join(tmpdir(), 'ai-riding-passes-'));
  golden(fresh, scratch);
  if (sortsOut) writeFileSync(sortsOut, readFileSync(join(fresh, 'sorts.json')));
  const records = files(join(fresh, 'Probes~', RECORDS));
  const made = [...records.map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-riding.json'];
  if (check) {
    const have = [...files(join(TESTS, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-riding.json'];
    let same = JSON.stringify(made) === JSON.stringify(have);
    if (!same) console.error('ai-riding --check: the files differ');
    for (const file of made) {
      if (!have.includes(file) || !existsSync(join(TESTS, file))) continue;
      if (!readFileSync(join(fresh, file)).equals(readFileSync(join(TESTS, file)))) {
        console.error(`ai-riding --check: ${file} differs`);
        same = false;
      }
    }
    console.log(same ? 'ai-riding: up to date' : 'ai-riding: OUT OF DATE (run node unity/Tools~/golden/ai-riding.mjs)');
    process.exitCode = same ? 0 : 1;
    return;
  }
  // The records: each written where it differs or is new, the stale ones removed file by file; then the golden.
  const target = join(TESTS, 'Probes~', RECORDS);
  for (const file of records) {
    const to = join(target, file);
    const bytes = readFileSync(join(fresh, 'Probes~', RECORDS, file));
    if (existsSync(to) && readFileSync(to).equals(bytes)) continue;
    mkdirSync(dirname(to), { recursive: true });
    writeFileSync(to, bytes);
  }
  prune(target, new Set(records));
  writeFileSync(join(TESTS, 'Golden', 'ai-riding.json'), readFileSync(join(fresh, 'Golden', 'ai-riding.json')));
}

await main();
