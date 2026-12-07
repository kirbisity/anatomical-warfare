// Golden for slice C8f (the finisher, A10): finisher.js's unported rest (the functions ai-finisher-hooks.mjs wraps) on its real calls in real
// fights, each with the state it was made in, and sweeps of its geometry on worlds the source made where a man lies helpless.
//
//   node unity/Tools~/golden/ai-finisher.mjs           -> unity/Assets/Hacs/Sim/Tests/Golden/ai-finisher.json and Tests/Probes~/c8f-finisher/ (a
//                                                        rerun is byte-identical; git status on them is the evidence)
//   node unity/Tools~/golden/ai-finisher.mjs --check   writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//   node unity/Tools~/golden/ai-finisher.mjs --scout <fight> [--steps N]   what the finisher meets in a fight (no file written)
//
// How (ai-blade.mjs's way, copied): each fight of FIGHTS (replay.mjs's, think then step at 1/60 s, to its STEPS) runs three times, each in a
// child process of its own:
//  0. plain, under the probe hooks alone: the world's hash and the sha256 of its snapshot at the end;
//  1. under the probe hooks and ai-finisher-hooks.mjs (finisher.js hash-checked, each covered function rebound in memory to a wrapper; nothing
//     written to src/): every call on the fight's world sorted by a kind (KIND: what it meets, read off its arguments before it runs) and what it
//     did (DID: its result's shape, the events it made, the generator drawn, the state it left), the first of each sort kept; the steps at which
//     a man lies helpless (the sweeps' worlds); and V8's block coverage of finisher.js over the whole fight (which of its returns any call reached);
//  2. again, at each chosen call: the probe record of the whole state as the call is entered (gzipped, named by the sha256 of its text), its
//     arguments (tagged: {f: id} a man, {w: 0} the world, {gear: id}, {finisherOf: id} his finisher's state, {lastAimOf: id} its lastAim, {spare: 0}
//     the caller's `spare` closure ...), the generator's state before and after, the result, the sha256 of the record as it returns, the calls of
//     `spare` made inside it (each: the man, the answer, the generator and the man's `spared` before and after), and the returns of the function
//     it reached (V8 block coverage, taken as the call enters and returns); and the sweeps on the first world of each helpless span. A call that
//     leaves a man a punch he did not have keeps the record after it too (named by its sha256, as the `after` of the row): the C# save of a punch
//     thrown there holds the move's spec as the codec writes a table MoveSpec, so the test needs the source's record to say where they differ.
// The `spare` closures decide hands finishTarget and startFinisher (ai.js:4675) are wrapped where they are passed (finishTarget's and
// startFinisher's options) in passes 1 and 2 alike, so every call of one is seen, including brokenOff's of a finisher started earlier.
// The hooks are inert: the end state of passes 1 and 2 must be pass 0's (hash and snapshot), checked on every run.
// Rows: every call of finishTarget, startFinisher and updateFinisher in EVERY (the fight with the kneeling execution), else by novelty (a sort not
// kept before), CAP a function per fight and over all.
//
// Encoding (as ai-blade.mjs): a number is f64 "<JS text> <bits hex>"; a string itself; true/false; null; undefined {"u":0}; an array a JSON array;
// a plain object {"o": [[key, value], ...]} in Object.keys order.

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import inspector from 'node:inspector';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';
import { f64, root } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`ai-finisher golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const TESTS = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests');
const RECORDS = 'c8f-finisher';
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/**
 * The fights and their lengths (steps). The scout (--scout, 3600 steps each; sarhu60 2400): a man lies helpless and is finished in duel-field
 * (the plate knight kneels over the Tosei samurai from step 1680 to 1816: the duel's kneeling execution; in duel-sengoku, the same duel in the
 * clearing, nobody goes down in 3600 steps) and in sarhu60 (man 38 over man 1, steps 642 to 751, a knife drawn); in duel-sengoku, duel-colosseum,
 * 2v2 and staff only finishTarget, engaged and claimedNear are called (nobody helpless), kept for their sorts.
 */
const FIGHTS = { 'duel-field': 1820, sarhu60: 1200, 'duel-sengoku': 600, 'duel-colosseum': 600, '2v2': 600, staff: 300 };
/**
 * The fight of the kneeling execution: its startFinisher and updateFinisher kept on every call, and finishTarget on every call made while a man
 * lies helpless (the calls whose answer can be a man; the rest, thousands with nobody on the floor, by their sorts: a record each is too large).
 */
const EVERY = 'duel-field';
const EVERY_FNS = ['finishTarget', 'startFinisher', 'updateFinisher'];
/** Sorts kept per function in one fight and over all; the battle's records are large, so fewer there. */
const CAP = { fight: 4, all: 12, battle: 3 };
/** Sweep worlds a fight at most (the first step of each helpless span, in order), and nested calls kept by novelty in each. */
const SWEEP = { worlds: 3, nested: 4, firstMet: 60 };

const FINISHER_FILE = join(root, 'src', 'finisher.js');

// ---- coverage: V8's block counts of finisher.js, each `return` of it by line --------------------------------------------------------------

let session = null;

function post(method, params) {
  let out = null;
  session.post(method, params, (error, result) => {
    if (error) throw error;
    out = result;
  });
  return out;
}

/** Starts V8's precise block coverage (before the source is loaded: functions compiled earlier would not be counted). */
function startCoverage() {
  session = new inspector.Session();
  session.connect();
  post('Profiler.enable');
  post('Profiler.startPreciseCoverage', { callCount: true, detailed: true });
}

/** finisher.js's `return`s: offset, line, and the function (of FUNCTIONS) whose head they are under, by the text (LF). */
function returnsOf() {
  const text = readFileSync(FINISHER_FILE, 'utf8').replace(/\r\n/g, '\n');
  const lines = text.split('\n');
  const list = [];
  let offset = 0;
  let inBlock = false;
  let fn = null;
  for (let index = 0; index < lines.length; index += 1) {
    const line = lines[index];
    const head = line.match(/^(?:export )?function (\w+)\(/);
    if (head) fn = head[1];
    let code = '';
    for (let at = 0; at < line.length; at += 1) {
      if (inBlock) {
        if (line.startsWith('*/', at)) {
          inBlock = false;
          at += 1;
        }
        code += ' ';
        continue;
      }
      if (line.startsWith('/*', at)) {
        inBlock = true;
        code += ' ';
        at += 1;
        code += ' ';
        continue;
      }
      if (line.startsWith('//', at)) break;
      code += line[at];
    }
    for (const match of code.matchAll(/\breturn\b/g)) list.push({ offset: offset + match.index, line: index + 1, fn });
    offset += line.length + 1;
  }
  return { text, list };
}

/** Block counts since the last take, as a function `count(offset)` (the innermost range holding it), for finisher.js's own text. */
function takeCounts(length) {
  const result = post('Profiler.takePreciseCoverage').result;
  const script = result.find((entry) => entry.url.replace(/\\/g, '/').toLowerCase().endsWith('/src/finisher.js'));
  const ranges = script ? script.functions.flatMap((fn) => fn.ranges).filter((range) => range.startOffset < length) : [];
  return (offset) => {
    let best = null;
    for (const range of ranges) {
      if (range.startOffset <= offset && offset < range.endOffset && (!best || range.endOffset - range.startOffset <= best.endOffset - best.startOffset)) best = range;
    }
    return best ? best.count : 0;
  };
}

// ---- one fight, in this process ------------------------------------------------------------------------------------------------------------

let loaded = null;

/** The source under the probe hooks (and, `hooked`, ai-finisher-hooks.mjs), loaded once a process, before any other import of src/. */
async function source(hooked) {
  if (loaded) {
    if (loaded.hooked !== hooked) throw new Error('ai-finisher: the source loaded hooked and unhooked in one process');
    return loaded;
  }
  await import('../probe/register.mjs');
  if (hooked) register('./ai-finisher-hooks.mjs', import.meta.url, { data: { repoRoot: root } });
  const { loadSource } = await import('../probe/corpus.mjs');
  const S = await loadSource();
  const { fights } = await import('../replay.mjs');
  const finisher = await import('../../../src/finisher.js');
  loaded = { S, fights, finisher, hooked };
  return loaded;
}

/** Whether a call is on the fight's own world (its men): a call on another world is passed through uncounted, in every pass. */
function onWorld(name, args, world) {
  const first = args[0];
  if (first === world) return true;
  if (world.fighters.includes(first)) return true;
  // (stopsIn and executionThrough take a kit: one of the fight's men's.)
  return world.fighters.some((man) => man.body.gear === first);
}

/** The options of a call that may hold decide's `spare` (finishTarget's third argument, startFinisher's fourth). */
const SPARE_AT = { finishTarget: 2, startFinisher: 3 };

/**
 * Runs one fight to its last step, `listen(name, fn, args, world, step)` handed each wrapped call on its world (it calls through); `spared` handed
 * each call of a wrapped `spare` (it calls through). `between(world, step)` runs after each step, the hook unset (its calls are its own).
 */
async function runFight(key, hooked, listen, spared = null, between = null) {
  const { S, fights, finisher } = await source(hooked);
  const spec = fights(S)[key];
  if (!spec) throw new Error(`ai-finisher: no fight ${key}`);
  const { world, think } = spec.make();
  const length = FIGHTS[key] ?? spec.steps;
  const at = { step: 0 };
  const wrap = (spare) => {
    if (typeof spare !== 'function' || spare.__wrapped) return spare;
    const wrapped = (man) => (spared ? spared(spare, man, world) : spare(man));
    wrapped.__wrapped = true;
    return wrapped;
  };
  const hook = (name, fn, args) => {
    if (!onWorld(name, args, world)) return fn(...args);
    const index = SPARE_AT[name];
    if (index !== undefined && args[index]?.spare) args[index] = { ...args[index], spare: wrap(args[index].spare) };
    return listen ? listen(name, fn, args, world, at.step, S) : fn(...args);
  };
  if (hooked) globalThis.__hacsFinisher = hook;
  try {
    for (let step = 1; step <= length; step += 1) {
      at.step = step;
      think(world, DT);
      S.step(world, DT);
      if (between) {
        globalThis.__hacsFinisher = undefined;
        await between(world, step, S, finisher);
        if (hooked) globalThis.__hacsFinisher = hook;
      }
    }
  } finally {
    globalThis.__hacsFinisher = undefined;
  }
  return { S, world, finisher, end: { hash: S.worldHash(world), snapshot: sha(JSON.stringify(S.snapshotWorld(world))), steps: length } };
}

const held = (weapon) => (weapon?.held ? 1 : 0);

/** What a call meets, read off its arguments before it runs. */
function kindOf(name, a, finisher) {
  switch (name) {
    case 'regionPoint': return `${a[1]}|${a[3] ?? '-'}`;
    case 'stops': return `${a[1].region}|${a[0].body.gear.helmFace ?? '-'}`;
    case 'stopsIn': return `${a[1]}|${a[2] ?? '-'}`;
    case 'firstMet': return `${a[0].shield ? 1 : 0}`;
    case 'lineIn': case 'lineFrom': return `${a[3] === false ? 'nogap' : 'gap'}`;
    case 'planFinisher': return `${a[2]?.kneeling ? 'kneeling' : 'coming'}|${a[2]?.current ? 'current' : '-'}|${a[2]?.sides?.length ?? 0}`;
    case 'nearerShoulder': case 'bodyFrame': case 'claimedNear': case 'executeSteps': case 'lineClear': case 'stepTowards': case 'turned': return '-';
    case 'leastProtected': return `${a[0].body.gear.helmFace ?? '-'}`;
    case 'executable': return `${a[1].state}|${a[1].brokenOpen > 0 ? 1 : 0}`;
    case 'executionOffered': return `${a[1]?.player ? 1 : 0}`;
    case 'executionThrough': return `${a[1].region}|${a[2]}`;
    case 'executionBlow': return `${held(a[0].weapon)}`;
    case 'startExecution': return `${a[1]?.player ? 1 : 0}|${a[3]?.asked ? 1 : 0}`;
    case 'engaged': return `${a[2] ? 1 : 0}`;
    case 'finishTarget': return `${finisher.canFinish(a[1]) ? 1 : 0}|${a[2]?.unclaimed ? 1 : 0}|${a[2]?.spare ? 1 : 0}`;
    case 'kneelingPlace': return `${a[3]?.along ?? 'n'}|${a[3]?.side === undefined ? 'n' : 's'}`;
    case 'standingPlace': return `${a[2] ?? '-'}`;
    case 'startFinisher': return `${a[3]?.region ? 1 : 0}|${a[3]?.spare ? 1 : 0}|${a[1].player ? 1 : 0}`;
    case 'settleAim': return `${a[3] ? 1 : 0}|${a[2].shifted ? 1 : 0}`;
    case 'endFinisher': return `${a[2]}`;
    case 'updateFinisher': return `${a[1].finisher?.phase ?? 'none'}|${a[1].finisher?.standing ? 1 : 0}|${a[1].finisher?.thrustAt ? 1 : 0}`;
    default: throw new Error(`ai-finisher: no kind for ${name}`);
  }
}

/** What a call did: its result's shape, the events it made, whether it drew, the spare calls, and for the run, the state after. */
function didOf(name, args, result, before, world, spares) {
  const shape = result === null || result === undefined ? String(result)
    : typeof result === 'boolean' || typeof result === 'string' ? String(result)
      : typeof result === 'number' ? (result === 0 ? '0' : result === 1 ? '1' : Number.isNaN(result) ? 'NaN' : 'n')
        : world.fighters.includes(result) ? 'man' : Array.isArray(result) ? `[${result.length}]` : Object.keys(result).join(',');
  const fighter = args[1];
  const state = name === 'updateFinisher' || name === 'startFinisher' || name === 'endFinisher' ? `|${fighter.finisher?.phase ?? 'none'}` : '';
  return `${shape}|${world.events.length - before.events}|${world.rng.state !== before.rng ? 'drew' : ''}|${spares > 0 ? 'spare' : ''}${state}`;
}

async function pass1(key, out) {
  startCoverage();
  const { list, text } = returnsOf();
  const sorts = {};
  const counts = {};
  const helpless = [];
  const everyFinish = [];
  let spares = 0;
  const { end } = await runFight(key, true, (name, fn, args, world, step, S) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    if (key === EVERY && name === 'finishTarget' && world.fighters.some((man) => loaded.finisher.helplessOnFloor(man))) everyFinish.push(n);
    const kind = kindOf(name, args, loaded.finisher);
    const before = { events: world.events.length, rng: world.rng.state };
    const spareBefore = spares;
    const result = fn(...args);
    const sort = `${kind}#${didOf(name, args, result, before, world, spares - spareBefore)}`;
    const kept = (sorts[name] ??= []);
    if (!kept.some((entry) => entry.sort === sort)) kept.push({ sort, n });
    return result;
  }, (spare, man) => {
    spares += 1;
    return spare(man);
  }, (world, step, S, finisher) => {
    if (world.fighters.some((man) => finisher.helplessOnFloor(man))) helpless.push(step);
  });
  const count = takeCounts(text.length);
  const reached = list.map((entry) => ({ ...entry, count: count(entry.offset) }));
  writeFileSync(out, `${JSON.stringify({ fight: key, counts, sorts, helpless, everyFinish, reached, end })}\n`);
}

async function plain(key, out) {
  const { end } = await runFight(key, false, null);
  writeFileSync(out, `${JSON.stringify({ fight: key, end })}\n`);
}

// ---- pass 2: the chosen calls' records, and the sweeps ---------------------------------------------------------------------------------

function encoder(world) {
  const enc = (x) => {
    if (x === undefined) return { u: 0 };
    if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
    if (typeof x === 'number') return f64(x);
    if (Array.isArray(x)) return x.map(enc);
    if (typeof x !== 'object') throw new Error(`ai-finisher: a ${typeof x}`);
    return { o: Object.keys(x).map((key) => [key, enc(x[key])]) };
  };
  const tag = (x) => {
    if (x === world) return { w: 0 };
    if (typeof x === 'function') {
      if (x.__wrapped) return { spare: 0 };
      throw new Error('ai-finisher: a function argument other than decide\'s spare');
    }
    if (x === undefined || x === null || typeof x !== 'object') return enc(x);
    const f = world.fighters.find((man) => man === x);
    if (f) return { f: f.id };
    for (const man of world.fighters) {
      if (x === man.body.gear) return { gear: man.id };
      if (man.finisher && x === man.finisher) return { finisherOf: man.id };
      if (man.finisher?.lastAim && x === man.finisher.lastAim) return { lastAimOf: man.id };
    }
    if (Array.isArray(x)) return x.map(tag);
    return { o: Object.keys(x).map((key) => [key, tag(x[key])]) };
  };
  return { enc, tag };
}

/** The novelty filter of the sweeps' nested calls: the first SWEEP.nested of each (fn, did) in a world (firstMet: SWEEP.firstMet of all). */
function sweepWorld(world, finisher, record, recordsDir, text, count, list) {
  const { tag } = encoder(world);
  const file = `${sha(record).slice(0, 16)}.json.gz`;
  if (!existsSync(join(recordsDir, file))) writeFileSync(join(recordsDir, file), gzipSync(Buffer.from(record, 'utf8'), { level: 9 }));
  const rngBefore = world.rng.state;
  const calls = [];
  const seen = {};
  let firstMets = 0;
  let depth = 0;
  // (Each top call of the sweep is kept; a nested one (planFinisher's lineIn, firstMet ...) by novelty.)
  globalThis.__hacsFinisher = (name, fn, args) => {
    depth += 1;
    try {
      const tagged = depth === 1 ? args.map(tag) : null;
      const nestedArgs = depth > 1 ? args.map(tag) : null;
      const result = fn(...args);
      if (depth === 1) calls.push({ fn: name, args: tagged, result: tag(result) });
      else {
        const did = `${name}#${result === null ? 'null' : typeof result === 'object' && !Array.isArray(result) ? (result.key ?? Object.keys(result).join(',')) : typeof result}`;
        seen[did] = (seen[did] ?? 0) + 1;
        if (name === 'firstMet' ? firstMets < SWEEP.firstMet : seen[did] <= SWEEP.nested) {
          if (name === 'firstMet') firstMets += 1;
          calls.push({ fn: name, args: nestedArgs, result: tag(result), nested: 1 });
        }
      }
      return result;
    } finally {
      depth -= 1;
    }
  };
  try {
    const hips = (man) => [man.x[0 + 8 * 3], man.x[1 + 8 * 3], man.x[2 + 8 * 3]];
    for (const man of world.fighters) finisher.leastProtected(man);
    for (const target of world.fighters) {
      if (!finisher.helplessOnFloor(target)) continue;
      for (const fighter of world.fighters) {
        // (A man on his feet within the farthest startFinisher takes a man from: FINISHER.tapReach, doubled by `force`.)
        if (fighter === target || fighter.state !== 'up' || Math.hypot(fighter.x[24] - target.x[24], fighter.x[26] - target.x[26]) > 2 * finisher.FINISHER.tapReach) continue;
        for (const region of ['throat', 'face', 'armpit', 'breast', 'groin']) finisher.regionPoint(target, region, hips(fighter));
        finisher.regionPoint(target, 'armpit', hips(fighter), 'l');
        finisher.regionPoint(target, 'armpit', hips(fighter), 'r');
        finisher.planFinisher(fighter, target);
        for (const side of [1, -1]) for (const along of [null, 0, 0.6]) finisher.planFinisher(fighter, target, { places: [along], sides: [side] });
        finisher.planFinisher(fighter, target, { places: [null], sides: [1, -1], kneeling: hips(fighter) });
        if (fighter.finisher) finisher.planFinisher(fighter, target, { places: [null], sides: [1, -1], kneeling: hips(fighter), current: fighter.finisher });
      }
    }
  } finally {
    globalThis.__hacsFinisher = undefined;
  }
  const counted = count(text.length);
  const reached = list.filter((entry) => counted(entry.offset) > 0).map((entry) => `${entry.fn}:${entry.line}`);
  return { file, rng: rngBefore, rngAfter: world.rng.state, calls, reached };
}

async function pass2(key, want, sweepSteps, recordsDir, out) {
  startCoverage();
  const { list, text } = returnsOf();
  // (The probe hooks first: a module of src/ loaded before them is not hooked.)
  await source(true);
  const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const counts = {};
  const calls = [];
  const sweeps = [];
  mkdirSync(recordsDir, { recursive: true });
  // (A stack of the calls being recorded, innermost last: a spare call and the coverage taken go to every one of them.)
  const open = [];
  const take = () => {
    const counted = takeCounts(text.length);
    for (const row of open) for (const entry of list) if (counted(entry.offset) > 0) row.returns.add(`${entry.fn}:${entry.line}`);
  };
  const recordOf = (world, S) => {
    // (thinkEach's `headcount`: held by no field the codec keeps; a call inside the think is recorded with it null, and says so: `inThink`.)
    const at = probeRoot(world, 'step', undefined, FIELDS);
    let inThink = false;
    if (at.engine.ai?.headcount != null) {
      at.engine.ai.headcount = null;
      inThink = true;
    }
    return { text: JSON.stringify(S.snapshotWorld(withTables(at, PATHS))), inThink };
  };
  const { end } = await runFight(key, true, (name, fn, args, world, step, S) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    if (!want[name]?.includes(n)) return fn(...args);
    const { tag } = encoder(world);
    const before = recordOf(world, S);
    const file = `${sha(before.text).slice(0, 16)}.json.gz`;
    if (!existsSync(join(recordsDir, file))) writeFileSync(join(recordsDir, file), gzipSync(Buffer.from(before.text, 'utf8'), { level: 9 }));
    const tagged = args.map(tag);
    const rngBefore = world.rng.state;
    take();
    const row = { returns: new Set(), spares: [] };
    const punches = world.fighters.map((man) => man.punch);
    open.push(row);
    let result;
    try {
      result = fn(...args);
      take();
    } finally {
      open.pop();
    }
    const rngAfter = world.rng.state;
    const after = recordOf(world, S).text;
    if (after !== before.text && world.fighters.some((man, index) => man.punch && man.punch !== punches[index])) {
      const kept = `${sha(after).slice(0, 16)}.json.gz`;
      if (!existsSync(join(recordsDir, kept))) writeFileSync(join(recordsDir, kept), gzipSync(Buffer.from(after, 'utf8'), { level: 9 }));
    }
    calls.push({
      fn: name, n, step, record: `${key}/${file}`, args: tagged, rng: [rngBefore, rngAfter], result: tag(result), after: after === before.text ? 'same' : sha(after),
      spare: row.spares, returns: [...row.returns].filter((label) => label.startsWith(`${name}:`)).sort(),
      ...(before.inThink ? { inThink: true } : {}),
    });
    return result;
  }, (spare, man, world) => {
    const entry = { f: man.id, rng: [world.rng.state], spared: [man.spared === undefined ? { u: 0 } : man.spared] };
    const answer = spare(man);
    entry.result = answer;
    entry.rng.push(world.rng.state);
    entry.spared.push(man.spared === undefined ? { u: 0 } : man.spared);
    for (const row of open) row.spares.push(entry);
    return answer;
  }, async (world, step, S, finisher) => {
    if (!sweepSteps.includes(step)) return;
    take();
    const record = recordOf(world, S).text;
    const swept = sweepWorld(world, finisher, record, recordsDir, text, takeCounts, list);
    const after = recordOf(world, S).text;
    sweeps.push({ step, record: `${key}/${swept.file}`, rng: [swept.rng, swept.rngAfter], calls: swept.calls, reached: swept.reached, after: after === record ? 'same' : sha(after) });
  });
  writeFileSync(out, `${JSON.stringify({ fight: key, calls, sweeps, end })}\n`);
}

// ---- the parent: the passes over FIGHTS, the choice, the golden ---------------------------------------------------------------------------

function child(args) {
  execFileSync(process.execPath, [ME, ...args], { stdio: 'inherit' });
}

function choose(found) {
  const taken = new Set();
  const all = {};
  return found.map(({ fight, sorts, counts, helpless, everyFinish }) => {
    const want = {};
    const battle = fight.startsWith('sarhu');
    for (const [name, list] of Object.entries(sorts)) {
      const perFight = battle ? CAP.battle : CAP.fight;
      let kept = 0;
      for (const { sort, n } of list) {
        if (kept >= perFight || (all[name] ?? 0) >= CAP.all || taken.has(`${name}#${sort}`)) continue;
        taken.add(`${name}#${sort}`);
        (want[name] ??= []).push(n);
        kept += 1;
        all[name] = (all[name] ?? 0) + 1;
      }
    }
    if (fight === EVERY) {
      for (const name of ['startFinisher', 'updateFinisher']) want[name] = Array.from({ length: counts[name] ?? 0 }, (_, n) => n);
      want.finishTarget = [...(want.finishTarget ?? []), ...everyFinish];
    }
    for (const name of Object.keys(want)) want[name] = [...new Set(want[name])].sort((a, b) => a - b);
    // (The sweeps: the first step of each helpless span, SWEEP.worlds of them.)
    const starts = helpless.filter((step, index) => index === 0 || helpless[index - 1] !== step - 1).slice(0, SWEEP.worlds);
    return { fight, want, sweeps: starts };
  });
}

function makeInto(dir) {
  const scratch = mkdtempSync(join(tmpdir(), 'ai-finisher-golden-'));
  try {
    const found = [];
    const ends = {};
    for (const fight of Object.keys(FIGHTS)) {
      const plainFile = join(scratch, `${fight}.plain.json`);
      child(['--plain', fight, '--out', plainFile]);
      const file = join(scratch, `${fight}.pass1.json`);
      child(['--pass1', fight, '--out', file]);
      const first = JSON.parse(readFileSync(file, 'utf8'));
      ends[fight] = JSON.parse(readFileSync(plainFile, 'utf8')).end;
      if (JSON.stringify(first.end) !== JSON.stringify(ends[fight])) throw new Error(`ai-finisher: the hooks are not inert in ${fight}: ${JSON.stringify(first.end)} against ${JSON.stringify(ends[fight])}`);
      found.push(first);
    }
    const chosen = choose(found);
    const calls = [];
    const sweeps = {};
    for (const { fight, want, sweeps: steps } of chosen) {
      const wantFile = join(scratch, `${fight}.want.json`);
      writeFileSync(wantFile, JSON.stringify({ want, sweeps: steps }));
      const out = join(scratch, `${fight}.pass2.json`);
      child(['--pass2', fight, '--want', wantFile, '--records', join(dir, 'Probes~', RECORDS, fight), '--out', out]);
      const second = JSON.parse(readFileSync(out, 'utf8'));
      if (JSON.stringify(second.end) !== JSON.stringify(ends[fight])) throw new Error(`ai-finisher: recording moved ${fight}: ${JSON.stringify(second.end)} against ${JSON.stringify(ends[fight])}`);
      calls.push(...second.calls.map((call) => ({ fight, ...call })));
      if (second.sweeps.length) sweeps[fight] = second.sweeps;
    }
    const counts = Object.fromEntries(found.map(({ fight, counts: c }) => [fight, c]));
    const sorted = Object.fromEntries(found.map(({ fight, sorts }) => [fight, Object.fromEntries(Object.entries(sorts).map(([name, list]) => [name, list.map((entry) => entry.sort)]))]));
    // (Each return of finisher.js: how many calls of the fights reached it (pass 1's coverage), how many rows, and how many sweeps.)
    const { list } = returnsOf();
    const returns = list.map(({ fn, line, offset }) => {
      const label = `${fn}:${line}`;
      const fights = found.reduce((sum, { reached }) => sum + (reached.find((entry) => entry.offset === offset)?.count ?? 0), 0);
      const rows = calls.filter((call) => call.returns.includes(label)).length;
      const swept = Object.values(sweeps).flat().filter((sweep) => sweep.reached.includes(label)).length;
      return `${label} ${fights} ${rows} ${swept}`;
    });
    const everyFinish = found.find(({ fight }) => fight === EVERY).everyFinish;
    return { calls, ends, counts, sorted, sweeps, returns, everyFinish };
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}

function golden(dir) {
  const { calls, ends, counts, sorted, sweeps, returns, everyFinish } = makeInto(dir);
  const tables = { fights: FIGHTS, every: EVERY, everyFns: EVERY_FNS, everyFinishTarget: everyFinish, ends, counts, sorted, returns, calls, sweeps };
  mkdirSync(join(dir, 'Golden'), { recursive: true });
  writeFileSync(join(dir, 'Golden', 'ai-finisher.json'), `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/ai-finisher.mjs', tables }, null, 1)}\n`);
  const byFn = {};
  for (const call of calls) byFn[call.fn] = (byFn[call.fn] ?? 0) + 1;
  const swept = Object.values(sweeps).flat();
  console.log(`ai-finisher: ${calls.length} calls (${Object.entries(byFn).map(([fn, n]) => `${fn} ${n}`).join(', ')}); ${swept.length} sweeps, ${swept.reduce((sum, s) => sum + s.calls.length, 0)} swept calls; inert in ${Object.keys(FIGHTS).length} fights`);
  console.log(`returns no row and no sweep reached: ${returns.filter((entry) => / 0 0$/.test(entry)).join('; ')}`);
}

/** Every file under `dir`, relative, sorted. */
function files(dir, under = dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? files(path, under) : [relative(under, path).replace(/\\/g, '/')];
  }).sort();
}

// ---- the scout ------------------------------------------------------------------------------------------------------------------------------

async function scout(key, steps) {
  const counts = {};
  const firsts = {};
  const helpless = {};
  const holding = {};
  let now = 0;
  const { world } = await runFight(key, true, (name, fn, args, w, step) => {
    counts[name] = (counts[name] ?? 0) + 1;
    firsts[name] ??= step;
    return fn(...args);
  }, null, (w, step, S, finisher) => {
    now = step;
    for (const man of w.fighters) {
      if (finisher.helplessOnFloor(man)) (helpless[man.id] ??= []).push(step);
      if (man.finisher) (holding[man.id] ??= []).push(`${step}:${man.finisher.phase}`);
    }
    if (steps && step >= steps) throw new Error('stop');
  }).catch((error) => {
    if (error.message !== 'stop') throw error;
    return { world: null };
  });
  const span = (list) => (list.length ? `${list[0]}..${list[list.length - 1]} (${list.length})` : '-');
  console.log(JSON.stringify({ fight: key, upto: now, counts, firsts, helpless: Object.fromEntries(Object.entries(helpless).map(([id, l]) => [id, span(l)])), holding: Object.fromEntries(Object.entries(holding).map(([id, l]) => [id, `${l[0]} .. ${l[l.length - 1]} (${l.length})`])), events: world ? world.events.filter((e) => /^(finisher|execution)/.test(e.kind)).map((e) => `${e.time.toFixed(3)} ${e.kind} ${e.attacker} ${e.defender ?? e.fighter} ${JSON.stringify(e.effects)}`) : [] }, null, 1));
}

async function main() {
  if (argument('--scout')) {
    if (argument('--steps')) FIGHTS[argument('--scout')] = Number(argument('--steps'));
    return scout(argument('--scout'));
  }
  if (argument('--plain')) return plain(argument('--plain'), argument('--out'));
  if (argument('--pass1')) return pass1(argument('--pass1'), argument('--out'));
  if (argument('--pass2')) {
    const { want, sweeps } = JSON.parse(readFileSync(argument('--want'), 'utf8'));
    return pass2(argument('--pass2'), want, sweeps, argument('--records'), argument('--out'));
  }
  const check = process.argv.includes('--check');
  const fresh = mkdtempSync(join(tmpdir(), 'ai-finisher-'));
  try {
    golden(fresh);
    const made = [...files(join(fresh, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-finisher.json'];
    if (check) {
      const have = [...files(join(TESTS, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-finisher.json'];
      let same = JSON.stringify(made) === JSON.stringify(have);
      if (!same) console.error('ai-finisher --check: the files differ');
      for (const file of made) {
        if (!have.includes(file) || !existsSync(join(TESTS, file))) continue;
        if (!readFileSync(join(fresh, file)).equals(readFileSync(join(TESTS, file)))) {
          console.error(`ai-finisher --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'ai-finisher: up to date' : 'ai-finisher: OUT OF DATE (run node unity/Tools~/golden/ai-finisher.mjs)');
      process.exitCode = same ? 0 : 1;
      return;
    }
    rmSync(join(TESTS, 'Probes~', RECORDS), { recursive: true, force: true });
    mkdirSync(join(TESTS, 'Probes~'), { recursive: true });
    if (existsSync(join(fresh, 'Probes~', RECORDS))) renameSync(join(fresh, 'Probes~', RECORDS), join(TESTS, 'Probes~', RECORDS));
    writeFileSync(join(TESTS, 'Golden', 'ai-finisher.json'), readFileSync(join(fresh, 'Golden', 'ai-finisher.json')));
  } finally {
    rmSync(fresh, { recursive: true, force: true });
  }
}

await main();
