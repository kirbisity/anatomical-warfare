// Golden for slice C8e (the blade, A10): ai.js's choice of whom to fight, the answers to a blow, what gets through a man's kit, where a blow is
// put and the half-sword, and movefit.js fitSense and parrykeen.js timedParryAt (the functions ai-blade-hooks.mjs wraps), on their real calls in
// real fights, each with the state it was made in.
//
//   node unity/Tools~/golden/ai-blade.mjs           -> unity/Assets/Hacs/Sim/Tests/Golden/ai-blade.json and Tests/Probes~/c8e-blade/ (a rerun is
//                                                     byte-identical; git status on them is the evidence)
//   node unity/Tools~/golden/ai-blade.mjs --check   writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//
// How (arms.mjs's way, copied): each fight of FIGHTS (the five of the think corpus, c8b3/think-corpus: replay.mjs's fights as ORC drives them,
// think then step at 1/60 s, to UPTO steps; and sarhu60 for the functions that need ranks) runs three times, each in a child process of its own:
//  0. plain, under the probe hooks alone: the world's hash and the sha256 of its snapshot at the end;
//  1. under the probe hooks and ai-blade-hooks.mjs (ai.js hash-checked, each covered function's head wrapped in memory; nothing written to src/):
//     every call on the fight's world sorted by a kind (KIND: what the call meets, read off its arguments before it runs) and what it did (DID:
//     its result's shape, events made, the generator drawn), the first call of each sort kept;
//  2. again, at each chosen call: the probe record of the whole state as the call is entered (gzipped, named by the sha256 of its text), its
//     arguments (tagged: {f: id} a man, {w: 0} the world, {random: 0} world.random, {punch: id} his stroke, {move: name}, {style: key} ...),
//     the generator's state before and after, the result, and the sha256 of the probe record as the call returns.
// The hooks are inert: the end state of passes 1 and 2 must be pass 0's (hash and snapshot), checked on every run.
// The choice keeps a call when its sort is new (by novelty, not the first N), CAP of them a function per fight and over all; chooseDefence on
// the two flagship duels is kept on every call at the corpus's steps (ai-thinkparity.mjs --scout's choice, rerun here), and harmThrough by
// every (man's kit, zone, mode) it meets in each fight. Two sweeps on the world after step 1 of the five fights of SWEPT (sweep): harmThrough on
// every zone of every kit, and fitSense for every man seeing every other (no fight calls fitSense).
//
// Encoding (as arms.mjs): a number is f64 "<JS text> <bits hex>"; a string itself; true/false; null; undefined {"u":0}; an array a JSON array;
// a plain object {"o": [[key, value], ...]} in Object.keys order.

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';
import { f64, root } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`ai-blade golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const ME = fileURLToPath(import.meta.url);
const TESTS = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests');
const RECORDS = 'c8e-blade';
const DT = 1 / 60;
const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/** The think corpus's five fights (c8b3/think-corpus) and a battle with ranks. */
const FIGHTS = ['duel-sengoku', 'duel-colosseum', 'duel-field', '2v2', 'staff', 'sarhu60'];
/** The flagship duels: chooseDefence kept on every call at the corpus's steps. */
const FLAGSHIP = ['duel-sengoku', 'duel-colosseum'];
/** The five fights whose kits harmThrough is swept on, every zone (sweep). */
const SWEPT = ['duel-sengoku', 'duel-colosseum', 'duel-field', '2v2', 'staff'];
const UPTO = 600;
/** Sorts kept per function in one fight and over all; harmThrough's by kit and zone; the battle's records are large, so fewer there. */
const CAP = { fight: 3, all: 10, battle: 2, harm: { fight: 40, all: 160 } };

// ---- one fight, in this process ------------------------------------------------------------------------------------------------------------

let loaded = null;

/** The source under the probe hooks (and, `hooked`, ai-blade-hooks.mjs), loaded once a process, before any other import of src/. */
async function source(hooked) {
  if (loaded) {
    if (loaded.hooked !== hooked) throw new Error('ai-blade: the source loaded hooked and unhooked in one process');
    return loaded;
  }
  await import('../probe/register.mjs');
  if (hooked) register('./ai-blade-hooks.mjs', import.meta.url, { data: { repoRoot: root } });
  const { loadSource } = await import('../probe/corpus.mjs');
  const S = await loadSource();
  const { fights } = await import('../replay.mjs');
  loaded = { S, fights, hooked };
  return loaded;
}

/** Whether a call is on the fight's own world (its men, its events): a call on another world is passed through uncounted, in every pass. */
function onWorld(name, args, world) {
  const first = args[0];
  if (first === world) return true;
  if (name === 'clashStrength') return world.events.includes(first);
  return world.fighters.includes(first);
}

/**
 * Runs one fight to its last step, `listen(name, fn, args, world, step)` handed each wrapped call on its world (it calls through);
 * `first(world, S)`, if given, is run on the world after its first step (between steps, the hook unset: its calls are its own).
 */
async function runFight(key, hooked, listen, first = null) {
  const { S, fights } = await source(hooked);
  const spec = fights(S)[key];
  if (!spec) throw new Error(`ai-blade: no fight ${key}`);
  const { world, think } = spec.make();
  const length = Math.min(UPTO, spec.steps);
  const at = { step: 0 };
  const hook = (name, fn, args) => (onWorld(name, args, world) ? listen(name, fn, args, world, at.step, S) : fn(...args));
  if (hooked) globalThis.__hacsBlade = hook;
  try {
    for (let step = 1; step <= length; step += 1) {
      at.step = step;
      think(world, DT);
      S.step(world, DT);
      if (step === 1 && first) {
        globalThis.__hacsBlade = undefined;
        await first(world, S);
        if (hooked) globalThis.__hacsBlade = hook;
      }
    }
  } finally {
    globalThis.__hacsBlade = undefined;
  }
  return { S, world, end: { hash: S.worldHash(world), snapshot: sha(JSON.stringify(S.snapshotWorld(world))), steps: length } };
}

const held = (weapon) => (weapon?.held ? 1 : 0);

/** What a call meets, read off its arguments before it runs. */
function kindOf(name, a, world) {
  switch (name) {
    case 'chooseDefence': return `${a[3].spec.path}|${a[3].zone}|${a[3].spec.limb}|${a[3].heavy ? 1 : 0}|${held(a[1].weapon)}`;
    case 'diveUnder': return `${a[3].heavy ? 1 : 0}|${held(a[2].weapon)}`;
    case 'grappleUnder': return `${held(a[1].weapon)}|${a[1].clinch ? 1 : 0}`;
    case 'shotCounter': return `${a[1].punch ? 1 : 0}|${held(a[1].weapon)}`;
    case 'heaviness': return `${a[2] ? 1 : 0}|${a[1].spec.path}|${a[1].heavy ? 1 : 0}|${held(a[0].weapon)}`;
    case 'foeOf': return `${a[0].corner === a[1].corner ? 'mate' : 'foe'}|${a[1].dormant ? 1 : 0}|${a[1].hidden ? 1 : 0}`;
    case 'chooseFocus': return `${(a[1].aiEventCursor ?? 0) < world.events.length ? 'events' : 'none'}|${a[1].focus === undefined ? 'free' : 'on'}|${a[1].slot ? 'rank' : '-'}`;
    case 'holdWithBrush': return `${a[1].holding === undefined ? '-' : 'holds'}`;
    case 'closerAtHand': return `${world.time < (a[1].aiRetargetAt ?? 0) ? 'wait' : 'look'}`;
    case 'strikeFouled': return `${a[2]?.kind}|${a[2]?.reach}|${a[2]?.limb?.replace(/^[lr]/, '')}`;
    case 'stopThrust': return `${a[3].cramped ? 1 : 0}|${a[1].clinch ? 1 : 0}|${held(a[1].weapon)}|${a[1].aiStop ? 1 : 0}`;
    case 'keepGuard': return `${a[1].guardHeld ? 1 : 0}|${a[1].state}`;
    case 'riposte': return `${a[3].riposte ? 1 : 0}`;
    case 'harmThrough': return `${a[1].id}|${a[3]}|${a[2].mode}|${a[4]?.laid ? 1 : 0}|${a[2].placed !== undefined ? 1 : 0}|${a[2].hilt ? 1 : 0}|${a[2].path}`;
    case 'goesToGrips': return `${held(a[1].weapon)}|${a[2].state}`;
    case 'bestHarmThrough': return `${a[0].id}|${a[1].id}`;
    case 'guardWill': case 'byReading': return `${a[0].body.skill ?? '-'}`;
    case 'waitsOut': return `${(a[2].age ?? a[2].t) >= a[2].spec.extendUntil ? 'back' : 'out'}|${a[2].landed ? 1 : 0}|${a[0].waitsFor?.punch === a[2] ? 'known' : 'new'}`;
    case 'guardWorth': return `${a[0].id}|${a[2].zone}|${a[2].spec.mode}`;
    case 'zoneWeights': return `${a[2].zones?.length ?? 0}|${a[3] > 0 ? 1 : 0}|${a[1]?.body?.gear ? 1 : 0}`;
    case 'senseArmour': return `${Object.keys(a[2]).length}`;
    case 'aimZone': return `${a[2].placed !== undefined && a[2].half ? 'half' : 'drilled'}|${a[2].zones?.length ?? 0}`;
    case 'halfSwordPays': case 'halfLineClear': case 'halfMarkWorth': return `${a[3] ?? '-'}`;
    case 'halfGuardFor': return `${a[3] ?? '-'}`;
    case 'clashStrength': return `${a[0].along ? 1 : 0}|${a[0].fighter === a[1] ? 'mine' : a[0].other === a[1] ? 'his' : '-'}`;
    case 'keepHalfSword': return `${a[1].weapon?.spec.halfSword ? 1 : 0}|${a[1].aiBind ? (a[1].aiBind.weighed ? 'weighed' : 'fresh') : '-'}|${a[1].halfSword ? 1 : 0}`;
    case 'aimsForGap': return `${a[2]?.mode}|${a[3]}`;
    case 'fitSense': return `${held(a[1].weapon)}|${a[1].weapon?.tip ? 1 : 0}|${a[1].weapon?.spec.ranged ? 1 : 0}`;
    case 'timedParryAt': return `${a[4]?.held ? 1 : 0}|${a[1].guardUp ? 1 : 0}|${held(a[1].weapon)}|${a[1].shield ? 1 : 0}|${a[1].body.skill ?? '-'}`;
    default: throw new Error(`ai-blade: no kind for ${name}`);
  }
}

/** What a call did: its result's shape, the events it made, whether it drew. */
function didOf(result, before, world) {
  const shape = result === null || result === undefined ? String(result)
    : typeof result === 'boolean' || typeof result === 'string' ? String(result)
      : typeof result === 'number' ? (result === 0 ? '0' : result === 1 ? '1' : Number.isNaN(result) ? 'NaN' : 'n')
        : typeof result === 'function' ? 'fn' : world.fighters.includes(result) ? 'man'
          : 'inLine' in result ? `inLine ${result.inLine},guardHigh ${result.guardHigh}` : Object.keys(result).join(',');
  return `${shape}|${world.events.length - before.events}|${world.rng.state !== before.rng ? 'drew' : ''}`;
}

async function pass1(key, out) {
  const sorts = {};
  const counts = {};
  const defences = [];
  const { end } = await runFight(key, true, (name, fn, args, world, step) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    const kind = kindOf(name, args, world);
    const before = { events: world.events.length, rng: world.rng.state };
    const result = fn(...args);
    const sort = `${kind}#${didOf(result, before, world)}`;
    const list = (sorts[name] ??= []);
    if (!list.some((entry) => entry.sort === sort)) list.push({ sort, n });
    if (name === 'chooseDefence') defences.push({ n, step });
    return result;
  });
  writeFileSync(out, `${JSON.stringify({ fight: key, counts, sorts, defences, end })}\n`);
}

async function plain(key, out) {
  const { end } = await runFight(key, false, null);
  writeFileSync(out, `${JSON.stringify({ fight: key, end })}\n`);
}

// ---- pass 2: the chosen calls' records -------------------------------------------------------------------------------------------------

function encoder(world, S) {
  const { MOVES, STYLES, STRATEGIES } = S.moves;
  const enc = (x) => {
    if (x === undefined) return { u: 0 };
    if (x === null || typeof x === 'string' || typeof x === 'boolean') return x;
    if (typeof x === 'number') return f64(x);
    if (Array.isArray(x)) return x.map(enc);
    if (typeof x !== 'object') throw new Error(`ai-blade: a ${typeof x}`);
    return { o: Object.keys(x).map((key) => [key, enc(x[key])]) };
  };
  const tag = (x) => {
    if (x === world) return { w: 0 };
    if (x === world.random) return { random: 0 };
    if (x === undefined || x === null || (typeof x !== 'object' && typeof x !== 'function')) return enc(x);
    if (typeof x === 'function') throw new Error('ai-blade: a function argument other than world.random');
    if (Array.isArray(x)) return x.map(tag);
    const f = world.fighters.find((man) => man === x);
    if (f) return { f: f.id };
    for (const man of world.fighters) {
      if (x === man.weapon) return { weapon: man.id };
      if (x === man.offWeapon) return { offWeapon: man.id };
      if (x === man.body.gear) return { gear: man.id };
      if (x === man.punch) return { punch: man.id };
      if (man.weapon && x === man.weapon.spec.halfSword) return { halfSwordOf: man.id };
    }
    const event = world.events.indexOf(x);
    if (event >= 0) return { event };
    const move = Object.keys(MOVES).find((name) => MOVES[name] === x);
    if (move) return { move };
    const from = Object.keys(MOVES).find((name) => MOVES[name].from === x);
    if (from) return { moveFrom: from };
    // (A stroke's own spec that is no move of MOVES: a copy the physics made.)
    const striking = world.fighters.find((man) => man.punch && x === man.punch.spec);
    if (striking) return { punchSpec: striking.id };
    const style = Object.keys(STYLES).find((name) => STYLES[name] === x);
    if (style) return { style };
    const plan = Object.keys(STRATEGIES).find((name) => STRATEGIES[name] === x);
    if (plan) return { plan };
    return { o: Object.keys(x).map((key) => [key, tag(x[key])]) };
  };
  return { enc, tag };
}

/** The zones harmThrough reads (ai.js ZONE_PART's keys, in its order), each swept on every kit. */
const ZONES = ['head', 'body', 'legs', 'throat', 'armpit', 'sights', 'groin', 'thigh'];

/**
 * harmThrough on every zone of the fight's kits, on the world after its first step (the brief's extra proof): for each man's kit, from each other man,
 * every strike of that man's style at every zone (ZONES), and a thrust laid for the gap too ({ laid: true }). harmThrough draws nothing
 * and writes nothing (checked: the generator and the record after are the record before's). One record; each row a line of text,
 * "attacker defender move zone laid result".
 */
async function sweep(world, S, recordsDir, record) {
  const { MOVES, STYLES } = await import('../../../src/moves.js');
  const ai = await import('../../../src/ai.js');
  const text = record(world, S).text;
  const file = `${sha(text).slice(0, 16)}.json.gz`;
  if (!existsSync(join(recordsDir, file))) writeFileSync(join(recordsDir, file), gzipSync(Buffer.from(text, 'utf8'), { level: 9 }));
  const rngBefore = world.rng.state;
  const rows = [];
  for (const defender of world.fighters) {
    for (const attacker of world.fighters) {
      if (attacker === defender) continue;
      for (const name of Object.keys(STYLES[attacker.style]?.attacks ?? {})) {
        const move = MOVES[name];
        if (move?.kind !== 'strike') continue;
        for (const zone of ZONES) {
          for (const laid of move.mode === 'thrust' ? [false, true] : [false]) {
            const value = laid ? ai.harmThrough(attacker, defender, move, zone, { laid }) : ai.harmThrough(attacker, defender, move, zone);
            rows.push(`${attacker.id} ${defender.id} ${name} ${zone} ${laid ? 1 : 0} ${f64(value)}`);
          }
        }
      }
    }
  }
  // fitSense (movefit.js:29) on the same world, each man seeing each other man: no fight's think calls it in these six fights (decide's
  // moveFit reaches it only for a move with `fits`), so this is its proof. Each row "fighter opponent inLine guardHigh", 1 or 0.
  const { fitSense } = await import('../../../src/movefit.js');
  const fit = [];
  for (const fighter of world.fighters) {
    for (const opponent of world.fighters) {
      if (opponent === fighter) continue;
      const sense = fitSense(fighter, opponent);
      fit.push(`${fighter.id} ${opponent.id} ${sense.inLine ? 1 : 0} ${sense.guardHigh ? 1 : 0}`);
    }
  }
  const after = record(world, S).text;
  if (world.rng.state !== rngBefore || after !== text) throw new Error('ai-blade: harmThrough or fitSense drew or wrote in the sweep');
  return { record: file, rng: rngBefore, rows, fit };
}

async function pass2(key, want, recordsDir, out, swept) {
  // (The probe hooks first: a module of src/ loaded before them, as moves.js and identity.mjs's tables would be, is not hooked.)
  await source(true);
  const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  const moves = await import('../../../src/moves.js');
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const counts = {};
  const calls = [];
  mkdirSync(recordsDir, { recursive: true });
  const plainRecord = (world, S) => ({ text: JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'step', undefined, FIELDS), PATHS))) });
  let harm = null;
  const first = swept ? async (world, S) => { harm = await sweep(world, S, recordsDir, plainRecord); } : null;
  const { end } = await runFight(key, true, (name, fn, args, world, step, S) => {
    const n = counts[name] ?? 0;
    counts[name] = n + 1;
    if (!want[name]?.includes(n)) return fn(...args);
    const { tag } = encoder(world, { moves });
    // (thinkEach's `headcount`: a cache the think makes as it starts and clears as it ends (ai.js:1005, :969), held by no field the codec
    // keeps; a call made inside the think is recorded with it null, as between steps, and says so: `inThink`. arms.mjs does the same.)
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
    // (HACS_AI_AFTER=DIR: the record after too, as <fn>-<fight>-<n>.json, for a failing C# row to be read against; the tests read the same
    // variable. The golden keeps its sha256 only.)
    if (process.env.HACS_AI_AFTER) {
      mkdirSync(process.env.HACS_AI_AFTER, { recursive: true });
      writeFileSync(join(process.env.HACS_AI_AFTER, `${name}-${key}-${n}.json`), after);
    }
    // (senseArmour returns its `worth`: kept as its value for each of the choices, which it weighed in place: their values after, too.)
    const kept = typeof result === 'function'
      ? { worth: Object.keys(args[2]).map((choice) => [choice, tag(result(choice))]), choices: tag(args[2]) }
      : tag(result);
    calls.push({ fn: name, n, step, record: `${key}/${file}`, args: tagged, rng: [rngBefore, rngAfter], result: kept, after: after === text ? 'same' : sha(after), ...(inThink ? { inThink } : {}) });
    return result;
  }, first);
  writeFileSync(out, `${JSON.stringify({ fight: key, calls, harm: harm && { ...harm, record: `${key}/${harm.record}` }, end })}\n`);
}

// ---- the parent: the passes over FIGHTS, the choice, the golden ---------------------------------------------------------------------------

function child(args) {
  execFileSync(process.execPath, [ME, ...args], { stdio: 'inherit' });
}

/** The corpus's steps of a fight: ai-thinkparity.mjs's own choice (its --scout), rerun. */
function corpusSteps(fight) {
  const text = execFileSync(process.execPath, [join(root, 'unity', 'Tools~', 'golden', 'ai-thinkparity.mjs'), '--scout', fight, '--most', '40'], { encoding: 'utf8', maxBuffer: 1 << 26, cwd: root });
  return JSON.parse(text).steps;
}

function choose(found, steps) {
  const taken = new Set();
  const all = {};
  return found.map(({ fight, sorts, defences }) => {
    const want = {};
    const battle = fight.startsWith('sarhu');
    for (const [name, list] of Object.entries(sorts)) {
      const harm = name === 'harmThrough';
      const perFight = harm ? CAP.harm.fight : battle ? CAP.battle : CAP.fight;
      const overall = harm ? CAP.harm.all : CAP.all;
      let kept = 0;
      for (const { sort, n } of list) {
        if (kept >= perFight || (all[name] ?? 0) >= overall || taken.has(`${name}#${sort}`)) continue;
        taken.add(`${name}#${sort}`);
        (want[name] ??= []).push(n);
        kept += 1;
        all[name] = (all[name] ?? 0) + 1;
      }
    }
    if (FLAGSHIP.includes(fight)) {
      const at = new Set(steps[fight]);
      for (const { n, step } of defences) if (at.has(step) && !(want.chooseDefence ?? []).includes(n)) (want.chooseDefence ??= []).push(n);
    }
    for (const name of Object.keys(want)) want[name].sort((a, b) => a - b);
    return { fight, want };
  });
}

function makeInto(dir) {
  const scratch = mkdtempSync(join(tmpdir(), 'ai-blade-golden-'));
  try {
    const found = [];
    const ends = {};
    const harm = {};
    for (const fight of FIGHTS) {
      const plainFile = join(scratch, `${fight}.plain.json`);
      child(['--plain', fight, '--out', plainFile]);
      const file = join(scratch, `${fight}.pass1.json`);
      child(['--pass1', fight, '--out', file]);
      const first = JSON.parse(readFileSync(file, 'utf8'));
      ends[fight] = JSON.parse(readFileSync(plainFile, 'utf8')).end;
      if (JSON.stringify(first.end) !== JSON.stringify(ends[fight])) throw new Error(`ai-blade: the hooks are not inert in ${fight}: ${JSON.stringify(first.end)} against ${JSON.stringify(ends[fight])}`);
      found.push(first);
    }
    const steps = {};
    for (const fight of FLAGSHIP) steps[fight] = corpusSteps(fight);
    const chosen = choose(found, steps);
    const calls = [];
    for (const { fight, want } of chosen) {
      const wantFile = join(scratch, `${fight}.want.json`);
      writeFileSync(wantFile, JSON.stringify(want));
      const out = join(scratch, `${fight}.pass2.json`);
      child(['--pass2', fight, '--want', wantFile, '--records', join(dir, 'Probes~', RECORDS, fight), '--out', out, ...(SWEPT.includes(fight) ? ['--sweep'] : [])]);
      const second = JSON.parse(readFileSync(out, 'utf8'));
      if (JSON.stringify(second.end) !== JSON.stringify(ends[fight])) throw new Error(`ai-blade: recording moved ${fight}: ${JSON.stringify(second.end)} against ${JSON.stringify(ends[fight])}`);
      calls.push(...second.calls.map((call) => ({ fight, ...call })));
      if (second.harm) harm[fight] = second.harm;
    }
    const counts = Object.fromEntries(found.map(({ fight, counts: c }) => [fight, c]));
    const reached = Object.fromEntries(found.map(({ fight, sorts }) => [fight, Object.fromEntries(Object.entries(sorts).map(([name, list]) => [name, list.map((entry) => entry.sort)]))]));
    return { calls, ends, steps, counts, reached, harm };
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}

function golden(dir) {
  const { calls, ends, steps, counts, reached, harm } = makeInto(dir);
  const tables = { fights: FIGHTS, upto: UPTO, flagship: FLAGSHIP, corpusSteps: steps, ends, counts, reached, calls, harmSweep: harm };
  mkdirSync(join(dir, 'Golden'), { recursive: true });
  writeFileSync(join(dir, 'Golden', 'ai-blade.json'), `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/ai-blade.mjs', tables }, null, 1)}\n`);
  const byFn = {};
  for (const call of calls) byFn[call.fn] = (byFn[call.fn] ?? 0) + 1;
  const swept = Object.values(harm).reduce((sum, entry) => sum + entry.rows.length, 0);
  const fits = Object.values(harm).flatMap((entry) => entry.fit);
  const fitTally = ['1 0', '0 1', '1 1'].map((bits) => `${bits} ${fits.filter((row) => row.endsWith(` ${bits}`)).length}`).join(', ');
  console.log(`ai-blade: ${calls.length} calls (${Object.entries(byFn).map(([fn, n]) => `${fn} ${n}`).join(', ')}); harmThrough swept ${swept} times; fitSense ${fits.length} (inLine guardHigh: ${fitTally}); inert in ${FIGHTS.length} fights`);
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
  if (argument('--plain')) return plain(argument('--plain'), argument('--out'));
  if (argument('--pass1')) return pass1(argument('--pass1'), argument('--out'));
  if (argument('--pass2')) return pass2(argument('--pass2'), JSON.parse(readFileSync(argument('--want'), 'utf8')), argument('--records'), argument('--out'), process.argv.includes('--sweep'));
  const check = process.argv.includes('--check');
  const fresh = mkdtempSync(join(tmpdir(), 'ai-blade-'));
  try {
    golden(fresh);
    const made = [...files(join(fresh, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-blade.json'];
    if (check) {
      const have = [...files(join(TESTS, 'Probes~', RECORDS)).map((file) => `Probes~/${RECORDS}/${file}`), 'Golden/ai-blade.json'];
      let same = JSON.stringify(made) === JSON.stringify(have);
      if (!same) console.error('ai-blade --check: the files differ');
      for (const file of made) {
        if (!have.includes(file) || !existsSync(join(TESTS, file))) continue;
        if (!readFileSync(join(fresh, file)).equals(readFileSync(join(TESTS, file)))) {
          console.error(`ai-blade --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'ai-blade: up to date' : 'ai-blade: OUT OF DATE (run node unity/Tools~/golden/ai-blade.mjs)');
      process.exitCode = same ? 0 : 1;
      return;
    }
    rmSync(join(TESTS, 'Probes~', RECORDS), { recursive: true, force: true });
    mkdirSync(join(TESTS, 'Probes~'), { recursive: true });
    if (existsSync(join(fresh, 'Probes~', RECORDS))) renameSync(join(fresh, 'Probes~', RECORDS), join(TESTS, 'Probes~', RECORDS));
    writeFileSync(join(TESTS, 'Golden', 'ai-blade.json'), readFileSync(join(fresh, 'Golden', 'ai-blade.json')));
  } finally {
    rmSync(fresh, { recursive: true, force: true });
  }
}

await main();
