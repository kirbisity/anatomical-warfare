// Golden for slice C8d (the feet, A10): ai.js's ranks, cadence, room and ground fight (holdRank :1519 ... groundFight :4502) on their real
// calls in real fights, each with the state it was made in (arms.mjs's way, for ai.js).
//
//   node unity/Tools~/golden/ai-feet.mjs           -> unity/Assets/Hacs/Sim/Tests/Golden/ai-feet.json and Tests/Probes~/c8d-feet/ (a rerun is
//                                                    byte-identical; git status on them is the evidence)
//   node unity/Tools~/golden/ai-feet.mjs --check   writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//   node unity/Tools~/golden/ai-feet.mjs --survey <fight>,...   pass 1 alone: each function's sorts (what its calls met and did), by fight
//
// How: each fight of FIGHTS runs three times, each in a child process of its own under the probe hooks (probe/register.mjs):
//  0. plain: without this golden's hook; the fight's end, worldHash and the sha256 of its snapshot (simsnapshot.js), is the reference;
//  1. pass 1, under ai-feet-hooks.mjs (ai.js hash-checked, each covered function rebound to a wrapper in memory; nothing written to src/):
//     every call is sorted by a kind (KIND: what it meets, read off its arguments before it runs) and what it did (the fighter's keys it
//     changed, his `move` (kept, eased, forward, back, stopped), the result's shape, the generator drawn, the events made); the first call of
//     each sort is kept;
//  2. the choice: a sort reached by no call kept so far (any fight), at most CAP per function per fight and CAP.all over all fights; pass 2
//     runs the fight again and at each chosen call keeps the probe record of the whole state as the call is entered (gzipped, named by the
//     sha256 of its text), its arguments (tagged: {f: id} a man, {w: 0} the world, {style: key} a STYLES entry, {plan: key} a STRATEGIES one,
//     cadenceStep's options object as {opts: [[key, value], ...]} in its own key order (an absent key is absent, an undefined one {u: 0}),
//     cadenceOf's result {plain: ...}), the generator's state before and after, the result, and the sha256 of the probe record as it returns.
// The fight's end under passes 1 and 2 must be the plain run's (the hooks and the recording are inert): the tool fails otherwise.
// The C# test (AiFeetGoldenTests) loads each record, makes the call on it, and must give the result, the generator's state and the record after.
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

if (process.version !== 'v22.23.5') throw new Error(`ai-feet golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const TESTS = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests');
const RECORDS = 'c8d-feet';
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/** The fights: target (a)'s five (scratchpad c8b3/think-corpus), Sarhu's sixty (ranks), the riders (a couched lance), a man set alight. */
const FIGHTS = ['duel-sengoku', 'duel-colosseum', 'duel-field', '2v2', 'staff', 'sarhu60', 'riders', 'douse'];
/** Sorts kept per function: in one fight (sarhu60's records are large: fewer), and over all of them. */
const CAP = { fight: 3, big: 2, all: 12 };

/** The fighter keys a feet function may write: those that changed name what the call did. */
const KEYS = ['move', 'strafe', 'running', 'aiCadence', 'aiBreather', 'aiBurst', 'aiGive', 'aiRoom', 'hesitant', 'aiLastGap', 'cooldown', 'goTo',
  'focus', 'punch', 'pickup', 'aiPickupFor', 'aiCombo', 'aiEscape', 'aiEscapeAge', 'aiCrawlTo', 'aiCrawlAge', 'lean', 'reloading', 'couched',
  'groundFight', 'crawlChosen', 'aiConfidence', 'pin', 'defence', 'crawling', 'aiUnpinned'];

// ---- the fights --------------------------------------------------------------------------------------------------------------------------

async function source(hooked) {
  await import('../probe/register.mjs');
  if (hooked) register('./ai-feet-hooks.mjs', import.meta.url, { data: { repoRoot: root } });
  const { corpus, loadSource } = await import('../probe/corpus.mjs');
  return { ...(await loadSource()), corpus };
}

/** A fight: { make() -> { world, think }, steps } (replay.mjs's fights, made here without its page; the riders as ai-think.mjs's). */
function fightOf(S, key) {
  const plain = (make, steps) => ({ make: () => ({ world: make(), think: (world, dt) => S.thinkAll(world, dt) }), steps });
  const duel = (red, blue, seed, halfX, halfZ, place) => () => S.createWorld([
    { inputs: structuredClone(S.cases.WARRIOR.get(red)), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get(blue)), corner: 'blue' },
  ], { seed, arena: { halfX, halfZ }, place });
  switch (key) {
    case 'duel-sengoku': return plain(duel('plate', 'tosei', 7, 11, 7, 'sengoku'), 900);
    case 'duel-colosseum': return plain(duel('murmillo', 'retiarius', 152, 13, 8, 'colosseum'), 1140);
    case 'duel-field': return plain(duel('plate', 'tosei', 7, 40, 24, 'field'), 900);
    case '2v2': return plain(() => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7), 1500);
    case 'sarhu60': return plain(() => S.cases.scaledBattle('sarhu', 60, 1), 1200);
    case 'riders': return plain(() => S.createWorld([
      { inputs: { ...structuredClone(S.body.PRESETS.knight), mounted: true }, corner: 'red' },
      { inputs: { ...structuredClone(S.body.PRESETS.saladin), mounted: true }, corner: 'blue' },
    ], { seed: 21, arena: { halfX: 30, halfZ: 20 } }), 900);
    case 'staff': return {
      steps: 300,
      // (replay.mjs staff, tools/oracle.js:156-165: placed, settled 0.3 s, the smash thrown; the monk's own think left out.)
      make: () => {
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
    };
    case 'douse': {
      // probe/corpus.mjs flame:douse (test/flame.test.js:38-55), its man thinking: the flamethrower's valve open at him the first 0.6 s.
      const fight = S.corpus(S, 'flame:douse')[0];
      return {
        steps: 360,
        make: () => {
          const world = fight.make();
          const [shooter] = world.fighters;
          return { world, think: (current, dt) => { if (current.time < 0.6) S.flame.flamePulse(current, shooter, shooter.weapon); S.thinkAll(current, dt); } };
        },
      };
    }
    default: throw new Error(`ai-feet: no fight ${key}`);
  }
}

/** Runs one fight (think, then step, at 1/60 s) with every covered call on its world handed to `listen(name, fn, args, world)`. */
function runFight(S, key, listen) {
  const setup = fightOf(S, key);
  const { world, think } = setup.make();
  globalThis.__hacsFeet = listen ? (name, fn, args) => (args.includes(world) || world.fighters.includes(args[0]) ? listen(name, fn, args, world) : fn(...args)) : undefined;
  try {
    for (let step = 0; step < setup.steps; step += 1) {
      think(world, DT);
      S.step(world, DT);
    }
  } finally {
    globalThis.__hacsFeet = undefined;
  }
  return { hash: S.worldHash(world), snapshot: sha(JSON.stringify(S.snapshotWorld(world))) };
}

// ---- pass 1: the sorts -------------------------------------------------------------------------------------------------------------------

const manOf = (name, args) => (name === 'comingAt' ? args[2] : name === 'plantNearPoint' || name === 'pointGap' ? args[0] : args[1]);
const keysOf = (f) => KEYS.map((key) => JSON.stringify(f[key]) ?? 'u');

/** What a call meets, read off its arguments before it runs. */
function kindOf(name, args, world) {
  const f = manOf(name, args);
  const o = name === 'pointGap' || name === 'plantNearPoint' ? args[1] : name === 'comingAt' ? args[1] : args[2];
  const phase = f.aiCadence?.name ?? '-';
  switch (name) {
    case 'cadenceStep': {
      const opts = args[3];
      return `${phase}|w${opts.wary ? 1 : 0}|p${opts.pressing === undefined ? 'u' : opts.pressing ? 1 : 0}|b${f.aiBreather ? 1 : 0}|c${o.caught ? 1 : 0}|${f.weapon?.held ? 'armed' : 'bare'}`;
    }
    case 'holdShort': return `${f.hesitant ? (f.hesitant.stalled ? 'stalled' : 'going') : '-'}|${(world.sides?.[f.corner]?.men ?? 0) > 0 ? 'side' : 'none'}`;
    case 'holdRank': return `${f.slot ? 'slot' : '-'}|${f.weapon?.held && f.weapon.spec.ranged ? 'ranged' : 'hand'}|${f.inFront ? 'front' : 'rank'}`;
    case 'holdTheRange': return `${f.aiBurst ? 'burst' : '-'}|${o.aiCadence?.name ?? '-'}`;
    case 'catchBreath': return `${f.aiBreather ? 'b' : '-'}`;
    case 'makeRoom': return `${f.aiRoom ? 'kept' : '-'}|${f.slot ? 'slot' : '-'}`;
    case 'nextGap': return `${phase}|${f.aiCadence?.burstLeft > 0 ? 'inBurst' : '-'}`;
    case 'goForWeapon': return `${f.pickup ? 'pickup' : '-'}|${f.aiPickupFor ?? '-'}|${f.weapon?.held ? 'armed' : 'bare'}`;
    case 'plantNearPoint': return `${f.punch ? f.punch.type : '-'}`;
    default: return `${f.state}`;
  }
}

/** What a call did: the fighter's keys it changed, his move's change, the result's shape, the draws and the events. */
function didOf(before, after, result, f, moveBefore, drew, events) {
  const changed = KEYS.filter((key, i) => before[i] !== after[i]).join(',');
  const move = f.move === moveBefore ? '=' : f.move === moveBefore * Math.exp(-DT * 4) ? 'e' : f.move > 0 ? '+' : f.move < 0 ? '-' : '0';
  const shape = result === undefined ? 'u' : result === null ? 'n' : typeof result === 'boolean' ? String(result) : typeof result === 'number' ? (result === 0 ? '0' : result > 0 ? '+' : result < 0 ? '-' : 'nan') : Array.isArray(result) ? 'a' : typeof result;
  return `${changed}|${move}|${shape}|${drew ? 'drew' : ''}|${events}`;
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
    const moveBefore = f.move;
    const rng = world.rng.state;
    const eventsBefore = world.events.length;
    let result;
    let threw = null;
    try {
      result = fn(...args);
    } catch (error) {
      threw = error;
    }
    const did = threw ? `threw ${threw.message}` : didOf(before, keysOf(f), result, f, moveBefore, world.rng.state !== rng, world.events.slice(eventsBefore).map((event) => event.kind).join(','));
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
  const { STYLES, STRATEGIES } = S.moves;
  const enc = (x) => {
    if (x === undefined) return { u: 0 };
    if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
    if (typeof x === 'number') return f64(x);
    if (Array.isArray(x)) return x.map(enc);
    if (typeof x !== 'object') throw new Error(`ai-feet: a ${typeof x}`);
    return { o: Object.keys(x).map((key) => [key, enc(x[key])]) };
  };
  const tag = (x, at) => {
    if (x === world) return { w: 0 };
    if (x === undefined || x === null || typeof x !== 'object') return enc(x);
    if (Array.isArray(x)) return x.map((item) => tag(item));
    const f = world.fighters.find((man) => man === x);
    if (f) return { f: f.id };
    const style = Object.keys(STYLES).find((name) => STYLES[name] === x);
    if (style) return { style };
    const plan = Object.keys(STRATEGIES).find((name) => STRATEGIES[name] === x);
    if (plan) return { plan };
    // (cadenceStep's options object, key by key as passed.)
    if (at === 'opts') return { opts: Object.keys(x).map((key) => [key, key === 'cadence' ? { plain: enc(x[key]) } : tag(x[key])]) };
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
    // (ai.js's `headcount`: thinkEach's cache, a module let no feet function reads; null at every boundary and kept by no codec field. A call
    // made inside thinkEach is recorded with it null, as between steps, and says so: `inThink`, as arms.mjs does.)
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
    const tagged = args.map((arg, i) => tag(arg, name === 'cadenceStep' && i === 3 ? 'opts' : undefined));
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
    calls.push({
      fn: name, n, step: world.steps, record: `${key}/${file}`, args: tagged, rng: [rngBefore, rngAfter],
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
    const file = join(dir, `${key}.pass1.json`);
    child(['--pass1', key, '--out', file]);
    return JSON.parse(readFileSync(file, 'utf8'));
  });
}

function choose(found) {
  const taken = new Set();
  const all = {};
  return found.map(({ fight, sorts }) => {
    const want = {};
    const cap = fight === 'sarhu60' ? CAP.big : CAP.fight;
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
  const scratch = mkdtempSync(join(tmpdir(), 'ai-feet-'));
  try {
    const found = survey(FIGHTS, scratch);
    const chosen = choose(found);
    const calls = [];
    const ends = [];
    for (const [index, { fight, want }] of chosen.entries()) {
      const plainFile = join(scratch, `${fight}.plain.json`);
      child(['--plain', fight, '--out', plainFile]);
      const plain = JSON.parse(readFileSync(plainFile, 'utf8')).end;
      const wantFile = join(scratch, `${fight}.want.json`);
      writeFileSync(wantFile, JSON.stringify(want));
      const out = join(scratch, `${fight}.pass2.json`);
      child(['--pass2', fight, '--want', wantFile, '--records', join(dir, 'Probes~', RECORDS, fight), '--out', out]);
      const made = JSON.parse(readFileSync(out, 'utf8'));
      // The hooks and the recording are inert: the fight ends as it does without them.
      if (!sameEnd(plain, found[index].end) || !sameEnd(plain, made.end)) {
        throw new Error(`ai-feet: ${fight} ends otherwise under the hooks (plain ${JSON.stringify(plain)}, pass 1 ${JSON.stringify(found[index].end)}, pass 2 ${JSON.stringify(made.end)})`);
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
  writeFileSync(join(dir, 'Golden', 'ai-feet.json'), `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/ai-feet.mjs', tables: { fights: FIGHTS, inert: ends, calls } }, null, 1)}\n`);
  writeFileSync(join(dir, 'sorts.json'), `${JSON.stringify(sorts, null, 1)}\n`);
  const byFn = {};
  for (const call of calls) byFn[call.fn] = (byFn[call.fn] ?? 0) + 1;
  console.log(`ai-feet: ${calls.length} calls (${Object.entries(byFn).map(([fn, n]) => `${fn} ${n}`).join(', ')}); inert on ${ends.length} fights`);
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
    const dir = mkdtempSync(join(tmpdir(), 'ai-feet-survey-'));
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
  const fresh = mkdtempSync(join(tmpdir(), 'ai-feet-'));
  try {
    golden(fresh);
    if (sortsOut) writeFileSync(sortsOut, readFileSync(join(fresh, 'sorts.json')));
    const made = [...files(join(fresh, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-feet.json'];
    if (check) {
      const have = [...files(join(TESTS, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-feet.json'];
      let same = JSON.stringify(made) === JSON.stringify(have);
      if (!same) console.error('ai-feet --check: the files differ');
      for (const file of made) {
        if (!have.includes(file) || !existsSync(join(TESTS, file))) continue;
        if (!readFileSync(join(fresh, file)).equals(readFileSync(join(TESTS, file)))) {
          console.error(`ai-feet --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'ai-feet: up to date' : 'ai-feet: OUT OF DATE (run node unity/Tools~/golden/ai-feet.mjs)');
      process.exitCode = same ? 0 : 1;
      return;
    }
    rmSync(join(TESTS, 'Probes~', RECORDS), { recursive: true, force: true });
    renameSync(join(fresh, 'Probes~', RECORDS), join(TESTS, 'Probes~', RECORDS));
    writeFileSync(join(TESTS, 'Golden', 'ai-feet.json'), readFileSync(join(fresh, 'Golden', 'ai-feet.json')));
  } finally {
    rmSync(fresh, { recursive: true, force: true });
  }
}

await main();
