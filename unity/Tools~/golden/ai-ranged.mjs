// Golden for slice C8m (the ranged block, A10): ai.js:4120-4409 (switchArms :4120 ... spareTheBurning :4399) and physics/display.js:46
// displayMoves on their real calls in real fights, each with the state it was made in (arms.mjs's way, ai-feet.mjs's tool).
//
//   node unity/Tools~/golden/ai-ranged.mjs           -> unity/Assets/Hacs/Sim/Tests/Golden/ai-ranged.json and Tests/Probes~/c8m-ranged/ (a
//                                                      rerun is byte-identical; git status on them is the evidence)
//   node unity/Tools~/golden/ai-ranged.mjs --check   writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//   node unity/Tools~/golden/ai-ranged.mjs --survey <fight>,...   pass 1 alone: each function's sorts (what its calls met and did), by fight
//
// How: each fight of FIGHTS runs three times, each in a child process of its own under the probe hooks (probe/register.mjs):
//  0. plain: without this golden's hook; the fight's end, worldHash and the sha256 of its snapshot (simsnapshot.js), is the reference;
//  1. pass 1, under ai-ranged-hooks.mjs (ai.js and display.js hash-checked, each covered function rebound to a wrapper in memory; nothing
//     written to src/): every call is sorted by a kind (KIND: what it meets, read off its arguments before it runs) and what it did (the
//     fighter's keys it changed, the result's shape, the generator drawn, the events made); the first call of each sort is kept;
//  2. the choice: a sort reached by no call kept so far (any fight), at most CAP per function per fight and CAP.all over all fights; pass 2
//     runs the fight again and at each chosen call keeps the probe record of the whole state as the call is entered (gzipped, named by the
//     sha256 of its text), its arguments (tagged: {f: id} a man, {w: 0} the world, {style: key} a STYLES entry, {ranged: key} the `ranged`
//     of one, {weaponOf: id} a man's weapon, {lane: {f, along, side}} comradeInLane's answer, an options object {plain: ...}), the
//     generator's state before and after, the result, and the sha256 of the probe record as it returns.
// The fight's end under passes 1 and 2 must be the plain run's (the hooks and the recording are inert): the tool fails otherwise.
// The C# test (AiRangedGoldenTests) loads each record, makes the call on it, and must give the result, the generator's state and the record
// after.
//
// Encoding (as arms.mjs): a number is f64 "<JS text> <bits hex>"; a string itself; true/false; null; undefined {"u":0}; an array a JSON array;
// an object {"o": [[key, value], ...]} in Object.keys order.

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';
import { f64, root } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`ai-ranged golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const TESTS = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests');
const RECORDS = 'c8m-ranged';
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/**
 * The fights (probe/corpus.mjs's, each as the corpus makes and drives it): target (a)'s five of them (c8b3/think-corpus: duel-sengoku and
 * duel-colosseum are the corpus' mirrors and pairs, the 2v2, the staff) for the castAside every man's think makes, Sarhu's sixty (archers and
 * gunners in the ranks), and the corpus' fights with missiles and displays (SURVEYED below).
 */
const FIGHTS = (process.env.HACS_RANGED_FIGHTS ?? 'team:2v2,staff:1.5:true,battle:sarhu60,preset:rifle,flame:douse,pistol:beta:knight,pair:gorilla:humanoid').split(',');
/** Sorts kept per function: in one fight (the battles' records are large: fewer), and over all of them. */
const CAP = { fight: 4, big: 3, all: 16 };
const BIG = (fight) => fight.startsWith('battle:') || fight.startsWith('scenario:') || fight.startsWith('story:');

/** The fighter keys a ranged function may write: those that changed name what the call did. */
const KEYS = ['move', 'strafe', 'running', 'aimAt', 'reloading', 'goTo', 'aiEscape', 'aiEscapeAge', 'aiFleeing', 'aiFleeSince', 'aiStandUntil', 'focus',
  'cooldown', 'holdingShot', 'clearMarkKept', 'lean', 'style', 'faceAt', 'mountedSince'];

// ---- the fights --------------------------------------------------------------------------------------------------------------------------

async function source(hooked) {
  await import('../probe/register.mjs');
  if (hooked) register('./ai-ranged-hooks.mjs', import.meta.url, { data: { repoRoot: root } });
  const corpus = await import('../probe/corpus.mjs');
  return { ...(await corpus.loadSource()), corpus };
}

/** Runs one corpus fight (its own make and drive, TABLE_DUEL as the corpus sets it) with every covered call on its world handed to `listen`. */
function runFight(S, key, listen) {
  const fight = S.corpus.corpus(S, key)[0];
  if (!fight) throw new Error(`ai-ranged: no corpus fight ${key}`);
  let world = null;
  const ours = (args) => args.includes(world) || world.fighters.includes(args[0]) || world.fighters.some((man) => man.weapon && man.weapon === args[0]);
  globalThis.__hacsRanged = listen ? (name, fn, args) => (world && ours(args) ? listen(name, fn, args, world) : fn(...args)) : undefined;
  try {
    world = S.corpus.runFight(S, fight, (made) => { world = made; });
  } finally {
    globalThis.__hacsRanged = undefined;
  }
  return { hash: S.worldHash(world), snapshot: sha(JSON.stringify(S.snapshotWorld(world))) };
}

// ---- pass 1: the sorts -------------------------------------------------------------------------------------------------------------------

const manOf = (name, args, world) => (name === 'leanForLane' ? args[0] : name === 'effectiveRange' ? world.fighters.find((man) => man.weapon === args[0]) : args[1]);
const keysOf = (f) => [...KEYS.map((key) => JSON.stringify(f[key]) ?? 'u'), `${f.weapon?.kind}/${f.weapon?.held}/${f.weapon?.spent}`, f.punch?.type ?? '-'];
const KEY_NAMES = [...KEYS, 'weapon', 'punch'];

/** What a call meets, read off its arguments before it runs. */
function kindOf(name, args, world) {
  const f = manOf(name, args, world);
  const w = f?.weapon;
  const on = (x) => (x ? 1 : 0);
  switch (name) {
    case 'switchArms': return `sw${on(args[2]?.switches)}|p${on(f.punch)}|${w?.spec.mounted ? 'forearm' : w?.held ? 'held' : 'none'}`;
    case 'castAside': {
      const style = args[2];
      return `r${on(style?.ranged)}|h${on(w?.held)}|s${on(w?.spent)}|rw${on(w?.spec.ranged)}|m${on(w?.spec.mounted)}|e${on(style?.emptyStyle)}`;
    }
    case 'shotFouled': return `${args[3]?.overHeads ? 'over' : 'flat'}|${w?.spec.bow ? 'bow' : 'gun'}|st${on(world.stage)}`;
    case 'laneFouled': return `${w?.spec.shot?.spread === undefined ? 'gunSpread' : 'ownSpread'}`;
    case 'clearLane': return `w${Math.round(args[2])}`;
    case 'clearMark': case 'findClearMark': return `${args[2]?.overHeads ? 'over' : 'flat'}|u${on(f.unperceived)}|k${on(f.clearMarkKept)}|m${on(world.companyMarks)}|l${on(world.largeBattle)}`;
    case 'heldTooLong': return `${args[2] ?? 'null'}|${f.holdingShot === undefined ? 'u' : 'held'}|m${on(w?.spec.mounted)}`;
    case 'leanForLane': return `${args[1]?.side}|${f.lean === undefined ? 'u' : 'l'}`;
    case 'effectiveRange': return `${w?.spec.shot?.spread === undefined ? 'gunSpread' : 'ownSpread'}`;
    case 'gunfight': {
      const gun = args[4];
      return [w.spec.shot && !w.loaded ? 'reload' : 'loaded', `works${on(world.arena.works)}`, `flee${on(f.aiFleeing)}`, `hold${on(gun.holdGround)}`,
        `reach${on(gun.reach)}`, `spare${on(gun.spareAlight !== undefined)}`, `holdFire${on(gun.holdFire)}`, `p${on(f.punch)}`, `c${on(f.cooldown > 0)}`,
        `t${on(w.spec.turret)}`, `bow${on(w.spec.bow)}`, `esc${on(f.aiEscape)}`].join('|');
    }
    case 'spareTheBurning': return `alight${on((args[2].burning?.heat ?? 0) >= args[4].spareAlight)}|${args[2].state}`;
    case 'displayMoves': return `${f.display?.kind}|${f.display && f.display.t > f.display.seconds / 2 ? 'back' : 'out'}`;
    default: return `${f?.state}`;
  }
}

/** The result's shape. */
function shapeOf(result) {
  if (result === undefined) return 'u';
  if (result === null) return 'n';
  if (typeof result === 'boolean' || typeof result === 'string') return String(result);
  if (typeof result === 'number') return result === 0 ? '0' : result > 0 ? '+' : result < 0 ? '-' : 'nan';
  if (result.fighter && typeof result.side === 'number') return `lane${result.side}`;
  if (result.body && result.corner) return 'man';
  return typeof result;
}

/** What a call did: the fighter's keys it changed, the result's shape, the draws and the events. */
function didOf(before, after, result, drew, events, marks) {
  const changed = KEY_NAMES.filter((key, i) => before[i] !== after[i]).join(',');
  return `${changed}|${shapeOf(result)}|${drew ? 'drew' : ''}|${events}|${marks}`;
}

async function pass1(key, out) {
  const S = await source(true);
  const sorts = {};
  const counts = {};
  const end = runFight(S, key, (name, fn, args, world) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    const f = manOf(name, args, world);
    const kind = kindOf(name, args, world);
    const before = keysOf(f);
    const rng = world.rng.state;
    const eventsBefore = world.events.length;
    const marksBefore = world.companyMarks?.size ?? -1;
    let result;
    let threw = null;
    try {
      result = fn(...args);
    } catch (error) {
      threw = error;
    }
    const did = threw ? `threw ${threw.message}` : didOf(before, keysOf(f), result, world.rng.state !== rng, world.events.slice(eventsBefore).map((event) => event.kind).join(','), (world.companyMarks?.size ?? -1) === marksBefore ? '' : 'marks');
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
  const { STYLES } = S.moves;
  const enc = (x) => {
    if (x === undefined) return { u: 0 };
    if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
    if (typeof x === 'number') return f64(x);
    if (Array.isArray(x)) return x.map(enc);
    if (typeof x !== 'object') throw new Error(`ai-ranged: a ${typeof x}`);
    if (world.fighters.includes(x) || x === world) throw new Error('ai-ranged: a man or the world inside a plain object');
    return { o: Object.keys(x).map((key) => [key, enc(x[key])]) };
  };
  const tag = (x) => {
    if (x === world) return { w: 0 };
    if (x === undefined || x === null || typeof x !== 'object') return enc(x);
    if (Array.isArray(x)) return x.map((item) => tag(item));
    const f = world.fighters.find((man) => man === x);
    if (f) return { f: f.id };
    const style = Object.keys(STYLES).find((name) => STYLES[name] === x);
    if (style) return { style };
    const ranged = Object.keys(STYLES).find((name) => STYLES[name]?.ranged === x);
    if (ranged) return { ranged };
    const armed = world.fighters.find((man) => man.weapon === x);
    if (armed) return { weaponOf: armed.id };
    // (comradeInLane's answer: `{ fighter, along, side }`, the man by his id.)
    if (world.fighters.includes(x.fighter) && Object.keys(x).join(',') === 'fighter,along,side') return { lane: { f: x.fighter.id, along: enc(x.along), side: enc(x.side) } };
    return { plain: enc(x) };
  };
  return { enc, tag };
}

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
    const { tag } = encoder(world, { moves });
    // (ai.js's `headcount`: thinkEach's cache, a module let no ranged function reads; null at every boundary. A call made inside thinkEach is
    // recorded with it null, as between steps, and says so: `inThink`, as arms.mjs and ai-feet.mjs do.)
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
    const tagged = args.map((arg) => tag(arg));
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
    // (For a bisect, not the golden: HACS_RANGED_AFTER_DIR set, each kept call's record after is written there too, for the C# test to diff its
    // save against: AiRangedGoldenTests reads the same variable.)
    if (process.env.HACS_RANGED_AFTER_DIR && after !== text) writeFileSync(join(process.env.HACS_RANGED_AFTER_DIR, `${fileOf(key)}-${name}-${n}.json`), after);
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

const fileOf = (key) => key.replace(/:/g, '_');

function survey(keys, dir) {
  return keys.map((key) => {
    const file = join(dir, `${fileOf(key)}.pass1.json`);
    child(['--pass1', key, '--out', file]);
    return JSON.parse(readFileSync(file, 'utf8'));
  });
}

function choose(found) {
  const taken = new Set();
  const all = {};
  return found.map(({ fight, sorts }) => {
    const want = {};
    const cap = BIG(fight) ? CAP.big : CAP.fight;
    for (const [name, list] of Object.entries(sorts)) {
      let kept = 0;
      for (const { sort, n } of list) {
        // (A sort is the call's kind and what it did; one already kept in an earlier fight is no news.)
        if (kept >= cap || (all[name] ?? 0) >= CAP.all || taken.has(`${name}#${sort}`)) continue;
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

function makeInto(dir) {
  const scratch = mkdtempSync(join(tmpdir(), 'ai-ranged-'));
  try {
    const found = survey(FIGHTS, scratch);
    const chosen = choose(found);
    const calls = [];
    const ends = [];
    for (const [index, { fight, want }] of chosen.entries()) {
      const plainFile = join(scratch, `${fileOf(fight)}.plain.json`);
      child(['--plain', fight, '--out', plainFile]);
      const plain = JSON.parse(readFileSync(plainFile, 'utf8')).end;
      const wantFile = join(scratch, `${fileOf(fight)}.want.json`);
      writeFileSync(wantFile, JSON.stringify(want));
      const out = join(scratch, `${fileOf(fight)}.pass2.json`);
      child(['--pass2', fight, '--want', wantFile, '--records', join(dir, 'Probes~', RECORDS, fileOf(fight)), '--out', out]);
      const made = JSON.parse(readFileSync(out, 'utf8'));
      // The hooks and the recording are inert: the fight ends as it does without them.
      if (!sameEnd(plain, found[index].end) || !sameEnd(plain, made.end)) {
        throw new Error(`ai-ranged: ${fight} ends otherwise under the hooks (plain ${JSON.stringify(plain)}, pass 1 ${JSON.stringify(found[index].end)}, pass 2 ${JSON.stringify(made.end)})`);
      }
      ends.push({ fight, worldHash: plain.hash, snapshot: plain.snapshot });
      calls.push(...made.calls.map((call) => ({ fight, ...call })));
    }
    return { calls, ends, sorts: found.map(({ fight, counts, sorts }) => ({ fight, counts, sorts })) };
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}

function golden(dir) {
  const { calls, ends, sorts } = makeInto(dir);
  mkdirSync(join(dir, 'Golden'), { recursive: true });
  writeFileSync(join(dir, 'Golden', 'ai-ranged.json'), `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/ai-ranged.mjs', tables: { fights: FIGHTS, inert: ends, calls } }, null, 1)}\n`);
  writeFileSync(join(dir, 'sorts.json'), `${JSON.stringify(sorts, null, 1)}\n`);
  const byFn = {};
  for (const call of calls) byFn[call.fn] = (byFn[call.fn] ?? 0) + 1;
  console.log(`ai-ranged: ${calls.length} calls (${Object.entries(byFn).map(([fn, n]) => `${fn} ${n}`).join(', ')}); inert on ${ends.length} fights`);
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
  if (argument('--plain')) return plainRun(argument('--plain'), argument('--out'));
  if (argument('--pass2')) return pass2(argument('--pass2'), JSON.parse(readFileSync(argument('--want'), 'utf8')), argument('--records'), argument('--out'));
  if (argument('--survey')) {
    const dir = mkdtempSync(join(tmpdir(), 'ai-ranged-survey-'));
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
  const sortsOut = argument('--sorts');
  const fresh = mkdtempSync(join(tmpdir(), 'ai-ranged-'));
  try {
    golden(fresh);
    if (sortsOut) writeFileSync(sortsOut, readFileSync(join(fresh, 'sorts.json')));
    const made = [...files(join(fresh, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-ranged.json'];
    if (check) {
      const have = [...files(join(TESTS, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-ranged.json'];
      let same = JSON.stringify(made) === JSON.stringify(have);
      if (!same) console.error('ai-ranged --check: the files differ');
      for (const file of made) {
        if (!have.includes(file) || !existsSync(join(TESTS, file))) continue;
        if (!readFileSync(join(fresh, file)).equals(readFileSync(join(TESTS, file)))) {
          console.error(`ai-ranged --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'ai-ranged: up to date' : 'ai-ranged: OUT OF DATE (run node unity/Tools~/golden/ai-ranged.mjs)');
      process.exitCode = same ? 0 : 1;
      return;
    }
    rmSync(join(TESTS, 'Probes~', RECORDS), { recursive: true, force: true });
    renameSync(join(fresh, 'Probes~', RECORDS), join(TESTS, 'Probes~', RECORDS));
    writeFileSync(join(TESTS, 'Golden', 'ai-ranged.json'), readFileSync(join(fresh, 'Golden', 'ai-ranged.json')));
  } finally {
    rmSync(fresh, { recursive: true, force: true });
  }
}

await main();
