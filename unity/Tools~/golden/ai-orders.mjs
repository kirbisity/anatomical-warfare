// Golden for slice C8k (B5's part of decide that a foot fight reaches): command.js's orders (orderedFocus :1034, obeyOrder :1076,
// orderKeepsPlace :1108, placeFor :1114, goToPlace :1130, shootFromPlace :1160) and doctrine.js's pods on foot (doctrineFocus :433, doctrineMove
// :685, doctrineHoldsFire :705, fileBehindPikes :728, unhorsedMove :769, lineMove :783, betaFallsBack :863, doctrineKeepsPlace :904) on their
// real calls in real fights, each with the state it was made in (arms.mjs's way, ai-feet.mjs's tool).
//
//   node unity/Tools~/golden/ai-orders.mjs           -> unity/Assets/Hacs/Sim/Tests/Golden/ai-orders.json and Tests/Probes~/c8k-orders/ (a
//                                                     rerun is byte-identical; git status on them is the evidence)
//   node unity/Tools~/golden/ai-orders.mjs --check   writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//   node unity/Tools~/golden/ai-orders.mjs --survey <fight>,...   pass 1 alone: each function's sorts (what its calls met and did), by fight
//
// The fights: target (a)'s five and Sarhu's sixty (no order, no pods: each function's first lines), a battle of orders (the wokou raiders,
// their lead played and giving Hold, To me and Charge, as tools/orders.js runs one), and two of the Order of the Plumb Line (factions.js
// optimal, doctrine 'pods'): the corpus' beta with his belt pistol against a knight (probe/corpus.mjs pistol:beta:knight) and a battle of
// its pods against the Pavia French (test/doctrine.test.js's battle()).
// How: each fight of FIGHTS runs three times, each in a child process of its own under the probe hooks (probe/register.mjs):
//  0. plain: without this golden's hook; the fight's end, worldHash and the sha256 of its snapshot (simsnapshot.js), is the reference;
//  1. pass 1, under ai-orders-hooks.mjs (command.js and doctrine.js hash-checked, each covered function rebound to a wrapper in memory;
//     nothing written to src/): every call is sorted by a kind (KIND: what it meets, read off its arguments before it runs) and what it did
//     (the fighter's keys it changed, the result, the generator drawn, the events made); the first call of each sort is kept;
//  2. the choice: a sort reached by no call kept so far (any fight), at most CAP per function per fight and CAP.all over all fights; pass 2
//     runs the fight again and at each chosen call keeps the probe record of the whole state as the call is entered (gzipped, named by the
//     sha256 of its text), its arguments (tagged: {f: id} a man, {w: 0} the world, {style: key} a STYLES entry, {pod: id} a man's pod state,
//     {opts: [[key, value], ...]} an options object in its own key order, {fn: name} a function passed, {plain: ...} anything else), the
//     generator's state before and after, the result, and the sha256 of the probe record as it returns.
// The fight's end under passes 1 and 2 must be the plain run's (the hooks and the recording are inert): the tool fails otherwise.
// The C# test (AiOrdersGoldenTests) loads each record, makes the call on it, and must give the result, the generator's state and the record after.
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

if (process.version !== 'v22.23.5') throw new Error(`ai-orders golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const TESTS = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests');
const RECORDS = 'c8k-orders';
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/** The fights (this file's head). */
const FIGHTS = ['duel-sengoku', 'duel-colosseum', 'duel-field', '2v2', 'staff', 'sarhu60', 'orders-wokou', 'pistol-beta', 'pods-pavia'];
/** Sorts kept per function: in one fight (the big ones' records are large: fewer), and over all of them. */
const CAP = { fight: 3, big: 2, all: 12 };
const BIG = new Set(['sarhu60', 'orders-wokou', 'pods-pavia']);

/** The fighter keys these functions may write: those that changed name what the call did. */
const KEYS = ['move', 'strafe', 'running', 'goTo', 'focus', 'pod', 'order', 'ride', 'reloading', 'aimAt', 'cooldown', 'punch'];

// ---- the fights --------------------------------------------------------------------------------------------------------------------------

async function source(hooked) {
  await import('../probe/register.mjs');
  if (hooked) register('./ai-orders-hooks.mjs', import.meta.url, { data: { repoRoot: root } });
  const { corpus, loadSource } = await import('../probe/corpus.mjs');
  const command = await import('../../../src/command.js');
  const randomarmy = await import('../../../src/randomarmy.js');
  const scenarios = await import('../../../src/scenarios.js');
  return { ...(await loadSource()), corpus, command, randomarmy, ARMIES: scenarios.ARMIES };
}

const centre = (S, men) => {
  const P = S.body.P;
  const x = men.reduce((sum, man) => sum + man.x[P.pelvis * 3], 0) / Math.max(1, men.length);
  const z = men.reduce((sum, man) => sum + man.x[P.pelvis * 3 + 2], 0) / Math.max(1, men.length);
  return [x, z];
};

/** A fight: { make() -> { world, think }, steps } (replay.mjs's fights, made here without its page; ai-feet.mjs's the same). */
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
    case 'orders-wokou': return {
      // tools/orders.js orderBattle('wokou', 2) and runOrders: the red lead played (not thought for, standing), giving his side Hold at once,
      // To me at 4 s and Charge at 8 s the way to the enemy's middle (towardEnemy), as test/command.test.js gives them.
      steps: 720,
      make: () => {
        const world = S.scenarioWorld('wokou', 2);
        const player = world.fighters.find((fighter) => fighter.corner === 'red');
        const players = new Set([player.id]);
        const think = (current, dt) => {
          const step = Math.round(current.time / DT);
          if (step === 0) S.command.giveOrder(current, player, 'hold');
          if (step === 240) S.command.giveOrder(current, player, 'rally');
          if (step === 480) {
            const here = centre(S, [player]);
            const there = centre(S, current.fighters.filter((fighter) => fighter.corner !== player.corner));
            const length = Math.hypot(there[0] - here[0], there[1] - here[1]) || 1;
            S.command.giveOrder(current, player, 'charge', { dir: [(there[0] - here[0]) / length, (there[1] - here[1]) / length] });
          }
          S.thinkAll(current, dt, players);
          player.move = 0;
          player.strafe = 0;
        };
        return { world, think };
      },
    };
    case 'pistol-beta': {
      // probe/corpus.mjs pistol:beta:knight (test/beltpistol.test.js closeOn(knight)): a Kirbisity beta, his wheellock at the belt, 4 m from
      // a plate knight, both thinking; 600 steps (its drive).
      const fight = S.corpus(S, 'pistol:beta:knight')[0];
      return { steps: 600, make: () => ({ world: fight.make(), think: (current, dt) => S.thinkAll(current, dt) }) };
    }
    case 'pods-pavia': return plain(() => {
      // test/doctrine.test.js battle(): Kirbisity (red, by rank: every pod) against the Pavia French (blue), drawn up as createWorld sets them.
      const random = S.seededRandom(3);
      const ranks = ['alpha', 'beta', 'beta', 'gamma', 'pike', 'pike', 'pike', 'shot', 'shot', 'shot', 'epsilon', 'epsilon', 'lancer'];
      const foes = [['swiss', 'pike'], ['swiss', 'pike'], ['swiss', 'pike'], ['swiss', 'pike'], ['blackBand', 'pike'], ['blackBand', 'pike'], ['gendarme', 'lance']];
      const red = ranks.map((rank) => S.randomarmy.rankMan('optimal', rank, S.ARMIES.optimal.ranks[rank].styles[0], random));
      const blue = foes.map(([rank, style]) => S.randomarmy.rankMan('france1525', rank, style, random));
      return S.createWorld([...red.map((inputs) => ({ inputs, corner: 'red' })), ...blue.map((inputs) => ({ inputs, corner: 'blue' }))], { seed: 3, arena: { halfX: 80, halfZ: 40 } });
    }, 1500);
    default: throw new Error(`ai-orders: no fight ${key}`);
  }
}

/** Runs one fight (think, then step, at 1/60 s) with every covered call on its world handed to `listen(name, fn, args, world)`. */
function runFight(S, key, listen) {
  const setup = fightOf(S, key);
  const { world, think } = setup.make();
  globalThis.__hacsOrders = listen ? (name, fn, args) => (args.includes(world) || world.fighters.includes(args[0]) ? listen(name, fn, args, world) : fn(...args)) : undefined;
  try {
    for (let step = 0; step < setup.steps; step += 1) {
      think(world, DT);
      S.step(world, DT);
    }
  } finally {
    globalThis.__hacsOrders = undefined;
  }
  return { hash: S.worldHash(world), snapshot: sha(JSON.stringify(S.snapshotWorld(world))) };
}

// ---- pass 1: the sorts -------------------------------------------------------------------------------------------------------------------

const manOf = (name, args) => (name === 'goToPlace' ? args[0] : name === 'placeFor' ? args[2] : args[1]);
const keysOf = (f) => KEYS.map((key) => JSON.stringify(f[key]) ?? 'u');
const podIn = (f) => f.body?.inputs?.pod ?? f.inputs?.pod ?? (f.body?.inputs?.doctrine ? f.body.inputs.rankUnit ?? 'rank' : '-');

/** What a call meets, read off its arguments before it runs. */
function kindOf(name, args, world) {
  const f = manOf(name, args);
  const command = world.groupCommands?.[f.corner] && Object.keys(world.groupCommands[f.corner]).length ? 'arm' : world.commands?.[f.corner]?.kind ?? '-';
  const record = f.order ? `${f.order.halted ? 'halted' : 'rec'}${f.order.ranks ? 'R' : ''}` : '-';
  const held = f.clinch || f.pin || f.pickup ? 'held' : '';
  const weapon = f.weapon?.held && f.weapon.spec.ranged ? `${f.weapon.spent ? 'spent' : f.weapon.loaded ? 'loaded' : 'empty'}` : 'hand';
  const side = world.sideDoctrines?.[f.corner] ?? '-';
  const picture = world.doctrine?.[f.corner];
  const pic = picture ? `${picture.charge ? 'c' : ''}${picture.hold ? 'h' : ''}${picture.horseLoose ? 'l' : ''}` : 'none';
  const doc = `${side}|${podIn(f)}|${f.pod?.phase ?? '-'}|${pic}|${f.mount ? 'm' : 'f'}|${held}|${weapon}`;
  switch (name) {
    case 'orderedFocus': return `${command}|${record}|${args[2] ? 'c' : '-'}`;
    case 'obeyOrder': return `${command}|${record}|${args[2] ? 'o' : '-'}|${held}|${weapon}`;
    case 'orderKeepsPlace': return `${command}|${record}`;
    case 'placeFor': return `${args[1]?.kind}|${args[1]?.offset ? 'march' : '-'}`;
    case 'goToPlace': return `${args[2] ? 'o' : '-'}`;
    case 'shootFromPlace': return `${weapon}|${f.punch ? 'p' : '-'}|${f.cooldown > 0 ? 'cd' : '-'}`;
    case 'doctrineFocus': return `${doc}|${args[2] ? 'c' : '-'}`;
    default: return doc;
  }
}

/** What a call did: the fighter's keys it changed, the result's shape, the draws and the events. */
function didOf(before, after, result, drew, events) {
  const changed = KEYS.filter((key, i) => before[i] !== after[i]).join(',');
  const shape = result === undefined ? 'u' : result === null ? 'n' : typeof result === 'string' ? result : typeof result === 'boolean' ? String(result) : typeof result === 'object' && typeof result.id === 'number' ? 'man' : typeof result;
  return `${changed}|${shape}|${drew ? 'drew' : ''}|${events}`;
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
  const { STYLES } = S.moves;
  const enc = (x) => {
    if (x === undefined) return { u: 0 };
    if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
    if (typeof x === 'number') return f64(x);
    if (Array.isArray(x)) return x.map(enc);
    if (typeof x === 'function') return { fn: x.name };
    if (typeof x !== 'object') throw new Error(`ai-orders: a ${typeof x}`);
    return { o: Object.keys(x).map((key) => [key, enc(x[key])]) };
  };
  const tag = (x, at) => {
    if (x === world) return { w: 0 };
    if (typeof x === 'function') return { fn: x.name };
    if (x === undefined || x === null || typeof x !== 'object') return enc(x);
    if (Array.isArray(x)) return x.map((item) => tag(item));
    const f = world.fighters.find((man) => man === x);
    if (f) return { f: f.id };
    const owner = world.fighters.find((man) => man.pod === x);
    if (owner) return { pod: owner.id };
    const style = Object.keys(STYLES).find((name) => STYLES[name] === x);
    if (style) return { style };
    // (doctrineFocus' options object, key by key as passed.)
    if (at === 'opts') return { opts: Object.keys(x).map((key) => [key, tag(x[key])]) };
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
    // (ai.js's `headcount`: thinkEach's cache, a module let none of these functions reads; null at every boundary and kept by no codec
    // field. A call made inside thinkEach is recorded with it null, as between steps, and says so: `inThink`, as arms.mjs does.)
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
    const tagged = args.map((arg, i) => tag(arg, name === 'doctrineFocus' && i === 3 ? 'opts' : undefined));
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
    const cap = BIG.has(fight) ? CAP.big : CAP.fight;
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
  const scratch = mkdtempSync(join(tmpdir(), 'ai-orders-'));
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
        throw new Error(`ai-orders: ${fight} ends otherwise under the hooks (plain ${JSON.stringify(plain)}, pass 1 ${JSON.stringify(found[index].end)}, pass 2 ${JSON.stringify(made.end)})`);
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
  writeFileSync(join(dir, 'Golden', 'ai-orders.json'), `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/ai-orders.mjs', tables: { fights: FIGHTS, inert: ends, calls } }, null, 1)}\n`);
  writeFileSync(join(dir, 'sorts.json'), `${JSON.stringify(sorts, null, 1)}\n`);
  const byFn = {};
  for (const call of calls) byFn[call.fn] = (byFn[call.fn] ?? 0) + 1;
  console.log(`ai-orders: ${calls.length} calls (${Object.entries(byFn).map(([fn, n]) => `${fn} ${n}`).join(', ')}); inert on ${ends.length} fights`);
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
    const dir = mkdtempSync(join(tmpdir(), 'ai-orders-survey-'));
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
  const fresh = mkdtempSync(join(tmpdir(), 'ai-orders-'));
  try {
    golden(fresh);
    if (sortsOut) writeFileSync(sortsOut, readFileSync(join(fresh, 'sorts.json')));
    const made = [...files(join(fresh, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-orders.json'];
    if (check) {
      const have = [...files(join(TESTS, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-orders.json'];
      let same = JSON.stringify(made) === JSON.stringify(have);
      if (!same) console.error('ai-orders --check: the files differ');
      for (const file of made) {
        if (!have.includes(file) || !existsSync(join(TESTS, file))) continue;
        if (!readFileSync(join(fresh, file)).equals(readFileSync(join(TESTS, file)))) {
          console.error(`ai-orders --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'ai-orders: up to date' : 'ai-orders: OUT OF DATE (run node unity/Tools~/golden/ai-orders.mjs)');
      process.exitCode = same ? 0 : 1;
      return;
    }
    rmSync(join(TESTS, 'Probes~', RECORDS), { recursive: true, force: true });
    renameSync(join(fresh, 'Probes~', RECORDS), join(TESTS, 'Probes~', RECORDS));
    writeFileSync(join(TESTS, 'Golden', 'ai-orders.json'), readFileSync(join(fresh, 'Golden', 'ai-orders.json')));
  } finally {
    rmSync(fresh, { recursive: true, force: true });
  }
}

await main();
