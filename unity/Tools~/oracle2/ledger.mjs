// ORACLE-2 (slice O2-1): the ledger. The behaviour oracle's duel and reference jobs (tools/oracle.js MATRIX, PAIRS, STAFF_SMASH: 768 + 224 + 64
// at 32 seeds), each fought as tools/oracle.js runJob fights it (one fresh process a job), with everything the fight wrote kept: the design is
// the ORACLE-2 design's section 4; the judge (judge.mjs) and the readings (readings.mjs) are the only code that reads a ledger.
//
// Per job (one line of the ledger, NDJSON, every object's keys sorted, numbers as JSON writes them, a non-finite number as {"$nonfinite"}):
//   id, job            matrix/<weapon>/<armour>/<seed>, pair/<a>/<b>/<seed>, staff/<standing|parrying>/<gap>m/<seed> (oracle-jobs.mjs idOf)
//   out                the oracle's own record of the fight (tools/oracle.js readBout, or the staff smash's record), as runJob returns it
//   hash0, hashes      sim.js worldHash before the first step and after each `advance` (a duel's each whole second; the staff smash's after
//   hashEnd            the 0.3 s settled, after the smash is thrown, after the 1.4 s watched), and at the end: oracle-jobs.mjs's
//   end                { steps, stepsFought, time, over, winner, men: [{ id, corner, state, health, stamina, blood }] } at the end
//   moves              each man's changes of `state`, sampled after every step: { step, t, fighter, from, to } (step: the steps fought)
//   flags              each man's changes of what he is doing, sampled after every step: { step, t, fighter, flag, to }: flag `punch` (a
//                      new blow begun: `to` its type; ended: null), `jump`, `stagger`, `crawling`, `clinch`, `pin` (true or false) and `rise`
//                      (the rise's stage, or null); a flag set before the first step is written at step 0
//   events             world.events at the end, every event whole: kind, time, who, and every number and word it carries
//
// The tool's own check: with no --perturb and no --root, every job's `out` is the `out` the committed baseline holds for it
// (unity/oracle/baseline-515af919-s32.json, as JSON text) and its hashes, steps, time, over and winner are the ORACLE-CS jobs file's
// (unity/oracle/jobs-515af919-s32.json); exit 1 if any differs. So the ledger is the oracle's fight and not a copy's. (--against-baseline and
// --against-jobs check another source tree the same way: the old source against unity/oracle/*-37c54d48-s32.json.)
//
//   node unity/Tools~/oracle2/ledger.mjs [--out FILE.ndjson] [--workers 6] [--seeds 32] [--seed-base 1] [--only duel,reference|ID-PREFIX,...]
//        [--root DIR] [--perturb 'module.js:TABLE.key*factor'] [--reverse] [--against-baseline FILE --against-jobs FILE]
//   node unity/Tools~/oracle2/ledger.mjs --digest       fights the 1,056 jobs, checks them, writes unity/oracle2/ledger-515af919-s32.digest.json
//   node unity/Tools~/oracle2/ledger.mjs --check        fights them again; writes nothing; exit 1 unless the digests are what it makes
//   (This digest is the JS's. The C#'s own, unity/oracle2/ledger-515af919-s32.cs.digest.json, is written only by digest.mjs from a ledger the
//   C# CLI wrote, after a judge PASS, by a commit naming the deviation row(s) that cause it; see digest.mjs.)
//   node unity/Tools~/oracle2/ledger.mjs --dense JOBS --from SECOND --out FILE.ndjson [--root DIR] [--perturb SPEC]
//        the second pass (A2): for each job (JOBS: ids, comma-separated, each optionally `id@second`, --from the default second) the fight up
//        to the end of that second's `advance`, with every step of it recorded: { i, t, men: [{ state, punch, jump, stagger, crawling, clinch,
//        pin, rise }] as the step began, hashThink (worldHash after the think), hash (after the step), events (written in the step) }
//   node unity/Tools~/oracle2/ledger.mjs --schema FILE.ndjson   every event kind in a ledger: jobs holding it, events, fields and their types
//
// O2-4a: `--set x1` fights the x1 job set instead (jobs-x1.mjs: its pairs and set pieces, the same schema, `job.set` 'x1'); there is no
// baseline for it, so the tool's own check is the digest: `--set x1 --digest` writes unity/oracle2/ledger-515af919-x1.digest.json, `--set x1
// --check` fights again and exits 1 unless the digests are what it makes. (--only, --reverse, --out, --dense and --perturb work as above.)
//   node unity/Tools~/oracle2/ledger.mjs --set x1 --reach FILE.json [--only ...]
//        each job fought with the line counters (reach.mjs) and probe/counts.mjs's beside them: per job the points and calls that ran, and
//        the reach table (jobs-x1.mjs REACH_ROWS: per row, its jobs that ran the line and that hold the event that shows it)
//   node unity/Tools~/oracle2/ledger.mjs --set x1 --world0 DIR
//        each set piece's createWorld call recorded for the C# (Tests/Oracle/OracleX1.cs): DIR/index.json (per job: the plain arguments and
//        the record it reads) and DIR/<cell>/argsrec-<n>.json (the inputs, arena and rules as a probe record with the table objects among
//        them, snapshotWorld's rows; one file per distinct record)
//
// --root: another source tree (src/, tools/ and package.json, e.g. `git archive 37c54d48 src tools package.json` unpacked): its own
// tools/oracle.js corpus and tools/simcases.js are fought. --perturb: as tools/oracle.js has it, one number of a src/ table scaled before
// any fight (applied to the --root tree's module when --root is given). tools/ is the source's: imported, never edited.

import { fork } from 'node:child_process';
import { createHash } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const SELF = fileURLToPath(import.meta.url);
export const REPO = resolve(dirname(SELF), '..', '..', '..');
export const BASELINE = 'unity/oracle/baseline-515af919-s32.json';
export const JOBS_FILE = 'unity/oracle/jobs-515af919-s32.json';
export const DIGEST = 'unity/oracle2/ledger-515af919-s32.digest.json';
export const DIGEST_X1 = 'unity/oracle2/ledger-515af919-x1.digest.json';
export const WORLD0_X1 = 'unity/oracle2/x1-world0';
export const SCHEMA = 'hacs-oracle2-ledger/1';
export const DENSE_SCHEMA = 'hacs-oracle2-dense/1';

// ---- The jobs ------------------------------------------------------------------------------------------------------------------------

export const idOf = (job) => (job.type === 'matrix' ? `matrix/${job.weapon}/${job.armour}/${job.seed}`
  : job.type === 'pair' ? `pair/${job.a}/${job.b}/${job.seed}`
    : job.type === 'x1' ? `${job.cell}/${job.seed}`
      : `staff/${job.parrying ? 'parrying' : 'standing'}/${job.gap}m/${job.seed}`);

/** The job's cell: its id without the seed (the unit a mode-`other` comparison pairs by, seed rank within the cell). */
export const cellOf = (job) => idOf(job).replace(/\/\d+$/, '');

/** The duel and reference jobs in tools/oracle.js jobsFor's order (before its sort by cost); `only`: 'duel', 'reference' or id prefixes. */
export function jobsOf({ MATRIX, PAIRS, STAFF_SMASH }, { seeds, seedBase, only = ['duel', 'reference'] }) {
  const seedList = (count) => Array.from({ length: count }, (_, index) => seedBase + index);
  const jobs = [];
  for (const weapon of MATRIX.weapons) for (const armour of MATRIX.armours) for (const seed of seedList(seeds)) jobs.push({ type: 'matrix', weapon, armour, seed });
  for (const [a, b] of PAIRS) for (const seed of seedList(seeds)) jobs.push({ type: 'pair', a, b, seed });
  for (const parrying of STAFF_SMASH.parrying) for (const gap of STAFF_SMASH.gaps) for (const seed of seedList(Math.max(3, Math.ceil(seeds / 2)))) jobs.push({ type: 'staff', parrying, gap, seed });
  const keep = (job) => only.some((item) => (item === 'duel' ? job.type !== 'staff' : item === 'reference' ? job.type === 'staff' : idOf(job).startsWith(item)));
  return jobs.filter(keep);
}

// ---- Canonical JSON --------------------------------------------------------------------------------------------------------------------

/** JSON with every object's keys sorted, a typed array as an array, a non-finite number as { $nonfinite: 'NaN' | 'Infinity' | '-Infinity' }. */
export function canonical(value) {
  return JSON.stringify(value, (key, item) => {
    if (typeof item === 'number') return Number.isFinite(item) ? item : { $nonfinite: String(item) };
    if (item && typeof item === 'object') {
      if (ArrayBuffer.isView(item)) return Array.from(item);
      if (Array.isArray(item)) return item;
      const sorted = {};
      for (const name of Object.keys(item).sort()) sorted[name] = item[name];
      return sorted;
    }
    return item;
  });
}

export const sha256 = (text) => createHash('sha256').update(text).digest('hex');

// ---- One job, in this process --------------------------------------------------------------------------------------------------------

/** tools/oracle.js perturb (:103-115), against the given tree's src/. */
async function perturb(at, spec) {
  const [, file, path, factor] = spec.match(/^([\w/.-]+\.js):([\w.$]+)\*([-\d.e]+)$/) ?? [];
  if (!file) throw new Error(`--perturb ${spec}: expected module.js:TABLE.key.key*factor`);
  const keys = path.split('.');
  let holder = await import(at(`src/${file}`));
  for (const key of keys.slice(0, -1)) holder = holder[key];
  const last = keys.at(-1);
  if (typeof holder?.[last] !== 'number') throw new Error(`--perturb ${spec}: not a number`);
  holder[last] *= Number(factor);
}

/** tools/oracle.js:71-98 readBout, line for line (it is not exported; oracle-jobs.mjs copies it the same way): one fight from `me`'s side. */
function readBout(WOUND_KINDS, world, me, foe, boutWinner) {
  const winner = boutWinner(world);
  const mine = world.fighters[me];
  const result = winner ? (winner === mine.corner ? 'win' : 'loss') : 'draw';
  const wounds = Object.fromEntries(Object.keys(WOUND_KINDS).map((kind) => [kind, 0]));
  let landed = 0;
  let landedOn = 0;
  const count = { disarmedMe: 0, disarmedFoe: 0, deflectsBy: 0, halfSwordMe: 0, halfSwordFoe: 0, severed: 0, weaponBroke: 0 };
  let ended = null;
  for (const event of world.events) {
    if (event.kind === 'landed' && event.target && event.punch !== 'execute') {
      if (event.attacker === me && event.defender === foe) {
        landed += 1;
        const text = (event.effects ?? []).join('; ');
        for (const [kind, pattern] of Object.entries(WOUND_KINDS)) if (pattern.test(text)) wounds[kind] += 1;
      } else if (event.attacker === foe && event.defender === me) landedOn += 1;
    }
    if (event.kind === 'disarmed') count[event.fighter === me ? 'disarmedMe' : 'disarmedFoe'] += 1;
    if (event.kind === 'deflect' && event.fighter === me) count.deflectsBy += 1;
    if (event.kind === 'halfSword') count[event.fighter === me ? 'halfSwordMe' : 'halfSwordFoe'] += 1;
    if (event.kind === 'severed' && event.fighter === foe) count.severed += 1;
    if (event.kind === 'weaponBroke' && event.fighter === me) count.weaponBroke += 1;
    if (!ended && (event.kind === 'killed' || event.kind === 'knockout' || event.kind === 'bledOut')) ended = { kind: event.kind, time: event.time };
  }
  return { result, seconds: winner ? world.time : null, end: winner ? (ended?.kind ?? 'other') : 'none', landed, landedOn, wounds, ...count };
}

/**
 * --world0: a set piece's createWorld call as the C# makes it again (probe/world0.mjs's files, without the engine state and memos: each
 * job is fought in a fresh process, as each C# job is made with a fresh engine): `args` the plain arguments (seed, artillery, the corners,
 * each man's armycost kitLevel as its text and bits), `rec` the objects among them ({ world: { fighters: [{ body: { inputs } }], arena,
 * rules } }, with the table objects listed: probe/identity.mjs withTables) as snapshotWorld writes them. Taken as createWorld is entered.
 */
async function world0Recorder(at, S) {
  const { kitLevel } = await import(at('src/armycost.js'));
  const { snapshotWorld } = await import(at('src/simsnapshot.js'));
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  const { bitsOf } = await import('../probe/world0.mjs');
  const paths = await tablePaths();
  return (fighterInputs, options = {}) => {
    const entries = fighterInputs.map((entry) => ({ inputs: entry.inputs ?? entry, corner: entry.corner ?? null }));
    const args = { options: Object.keys(options) };
    for (const name of ['seed', 'place', 'climate', 'timeLimit', 'general', 'formation', 'artillery']) if (name in options && options[name] !== undefined) args[name] = options[name];
    args.corners = entries.map((entry) => entry.corner);
    args.kitLevels = entries.map((entry) => bitsOf(kitLevel(entry.inputs)));
    const world = { fighters: entries.map((entry) => ({ body: { inputs: entry.inputs } })) };
    if (options.arena !== undefined) world.arena = options.arena;
    if (options.rules !== undefined) world.rules = options.rules;
    return { args: JSON.parse(JSON.stringify(args)), rec: JSON.stringify(snapshotWorld(withTables({ world }, paths))) };
  };
}

/** What a man was doing as a step began (the dense pass's step record). */
const manAt = (fighter) => ({
  state: fighter.state,
  punch: fighter.punch ? fighter.punch.type ?? true : null,
  jump: Boolean(fighter.jump),
  stagger: Boolean(fighter.stagger),
  crawling: Boolean(fighter.crawling),
  clinch: Boolean(fighter.clinch),
  pin: Boolean(fighter.pin),
  rise: fighter.rise ? fighter.rise.stage ?? true : null,
});

/**
 * The flags the ledger follows (each man's, after every step); `punch` by identity (a new blow of the same type is a new blow). O2-4a:
 * `burning` (a fire on him: flame.js fighter.burning) and `mired` (sunk in the works' soft ground: fieldworks.js fighter.mired.sunk above
 * 0), for the x1 set's burn and works readings; neither is ever set in the 1,056 (no fire, no works), so their lines are as they were.
 */
const FLAGS = ['jump', 'stagger', 'crawling', 'clinch', 'pin', 'rise', 'burning', 'mired'];
const flagValue = (fighter, flag) => (flag === 'rise' ? (fighter.rise ? fighter.rise.stage ?? true : null) : flag === 'mired' ? fighter.mired?.sunk > 0 : Boolean(fighter[flag]));
const flagStart = (flag) => (flag === 'rise' ? null : false);

/**
 * One job as tools/oracle.js runJob fights it (:117-166), from the tree at `root`, with its ledger kept. `dense`: { from } (the index of the
 * `advance` whose steps are recorded; the fight stops after it). Returns { id, text (the ledger line), outText, check } or, dense, the
 * dense record.
 */
export async function fightJob({ root, job, perturbSpec = null, dense = null, reach = false, world0 = false }) {
  const at = (path) => pathToFileURL(join(root, path)).href;
  // (--reach: the counters before the source's first import; each job counted alone, in its own process)
  if (reach) {
    (await import('./reach.mjs')).registerReach();
    (await import('../probe/counts.mjs')).registerCounts();
    globalThis.__hacsReach = {};
    globalThis.__hacsCalls = {};
  }
  if (perturbSpec) await perturb(at, perturbSpec);
  const { MATRIX, STAFF_SMASH, WOUND_KINDS } = await import(at('tools/oracle.js'));
  const { thinkAll } = await import(at('src/ai.js'));
  const { advance, boutWinner, placeFighter, throwPunch } = await import(at('src/physics.js'));
  const cases = await import(at('tools/simcases.js'));
  const { TABLE_DUEL } = await import(at('src/tableduel.js'));
  const { worldHash } = await import(at('src/sim.js'));
  TABLE_DUEL.enabled = false;
  const PAIR_SECONDS = 90; // tools/oracle.js PAIR_SECONDS (not exported; the baseline's corpus.pairSeconds)
  let world = null;
  const hashes = [];
  const moves = [];
  const flags = [];
  let states = null;
  let blows = null;
  let doing = null;
  let steps = 0;
  let call = -1; // the index of the advance under way
  const denseSteps = [];
  let open = null; // the dense record of the step under way
  let eventsFrom = 0;
  // A step is closed by the next think's start or by `close` after an advance: the moves sampled, the dense record finished.
  const close = () => {
    if (!open) return;
    world.fighters.forEach((fighter, index) => {
      if (fighter.state !== states[index]) {
        moves.push({ step: steps, t: world.time, fighter: fighter.id, from: states[index], to: fighter.state });
        states[index] = fighter.state;
      }
      follow(fighter, index);
    });
    if (open.record) {
      open.record.hash = worldHash(world);
      open.record.events = world.events.slice(eventsFrom);
      denseSteps.push(open.record);
    }
    open = null;
  };
  const watched = (think) => (current, dt) => {
    close();
    const record = dense && call === dense.from ? { i: steps, t: current.time, men: current.fighters.map(manAt) } : null;
    if (record) eventsFrom = current.events.length;
    think(current, dt);
    if (record) record.hashThink = worldHash(current);
    steps += 1;
    open = { record };
  };
  const stepped = (seconds, think) => {
    call += 1;
    advance(world, seconds, think);
    close();
    hashes.push(worldHash(world));
    return !(dense && call >= dense.from);
  };
  // A man's flags against what they were after the last step: each change written.
  const follow = (fighter, index) => {
    const punch = fighter.punch ?? null;
    if (punch !== blows[index]) {
      if (punch || blows[index]) flags.push({ step: steps, t: world.time, fighter: fighter.id, flag: 'punch', to: punch ? punch.type ?? true : null });
      blows[index] = punch;
    }
    for (const flag of FLAGS) {
      const value = flagValue(fighter, flag);
      if (value !== doing[index][flag]) {
        flags.push({ step: steps, t: world.time, fighter: fighter.id, flag, to: value });
        doing[index][flag] = value;
      }
    }
  };
  const begin = (made) => {
    world = made;
    states = world.fighters.map((fighter) => fighter.state);
    blows = world.fighters.map(() => null);
    doing = world.fighters.map(() => Object.fromEntries(FLAGS.map((flag) => [flag, flagStart(flag)])));
    world.fighters.forEach(follow);
    return worldHash(world);
  };
  const fightOut = (seconds) => {
    const think = watched((current, dt) => thinkAll(current, dt));
    for (let second = 0; second < seconds && !boutWinner(world); second += 1) if (!stepped(1, think)) return false;
    return true;
  };
  let hash0;
  let out = null;
  let finished = true;
  if (job.type === 'matrix') {
    const mine = { style: job.weapon, outfit: job.armour };
    const theirs = { style: MATRIX.foe, outfit: job.armour };
    const meRed = job.seed % 2 === 1;
    hash0 = begin(cases.kitDuel(meRed ? mine : theirs, meRed ? theirs : mine, job.seed, MATRIX.body));
    finished = fightOut(MATRIX.seconds);
    if (finished) out = readBout(WOUND_KINDS, world, meRed ? 0 : 1, meRed ? 1 : 0, boutWinner);
  } else if (job.type === 'pair') {
    const meRed = job.seed % 2 === 1;
    hash0 = begin(meRed ? cases.duel(job.a, job.b, job.seed) : cases.duel(job.b, job.a, job.seed));
    finished = fightOut(PAIR_SECONDS);
    if (finished) out = readBout(WOUND_KINDS, world, meRed ? 0 : 1, meRed ? 1 : 0, boutWinner);
  } else if (job.type === 'staff') {
    // As test/staffflex.test.js sets it (runJob :144-166): the two placed `gap` apart, settled 0.3 s, the smash thrown, 1.4 s watched.
    hash0 = begin(cases.duel(STAFF_SMASH.monk, STAFF_SMASH.knight, job.seed));
    const [monk, knight] = world.fighters;
    placeFighter(monk, -job.gap / 2, 0);
    placeFighter(knight, job.gap / 2, 0);
    const think = watched((current, dt) => { if (job.parrying) thinkAll(current, dt, new Set([monk.id])); });
    finished = stepped(0.3, think);
    if (finished) {
      monk.cooldown = 9;
      if (!job.parrying) knight.cooldown = 9;
      const thrown = Boolean(throwPunch(world, monk, 'staffSmash', 'head'));
      hashes.push(worldHash(world));
      const from = world.events.length;
      finished = stepped(STAFF_SMASH.seconds, think);
      let landed = 0;
      let speed = 0;
      let clash = 0;
      let broke = 0;
      for (const event of world.events.slice(from)) {
        if (event.kind === 'landed' && event.attacker === monk.id && event.punch === 'staffSmash') {
          landed = 1;
          speed = Math.max(speed, event.speed);
        }
        if (event.kind === 'clash' && (event.fighter === monk.id || event.other === monk.id)) clash = Math.max(clash, event.energy ?? 0);
        if (event.kind === 'weaponBroke' && event.fighter === monk.id) broke = 1;
      }
      out = { thrown: thrown ? 1 : 0, landed, speed: landed ? speed : null, clash, broke };
    }
  } else if (job.type === 'x1') {
    // A set piece of jobs-x1.mjs: its drive makes the world (one createWorld call), arms the watch and fights it; the record is readBout
    // from fighters[0]'s side against fighters[1].
    const { CELL, x1Source } = await import('./jobs-x1.mjs');
    const cell = CELL.get(job.cell);
    if (!cell) throw new Error(`ledger: no x1 cell ${job.cell}`);
    const S = await x1Source(at);
    const recorder = world0 ? await world0Recorder(at, S) : null;
    let recorded = null;
    const stop = {};
    const ctx = {
      createWorld: (entries, options) => {
        if (recorder) recorded = { ...recorder(entries, options), notes: recorded?.notes };
        return S.createWorld(entries, options);
      },
      note: (name, value) => {
        if (recorder) recorded = { ...recorded, notes: { ...recorded?.notes, [name]: value } };
      },
      begin: (made) => {
        if (recorder) throw stop;
        hash0 = begin(made);
        return hash0;
      },
      advance: (seconds, think) => stepped(seconds, watched(think ?? (() => {}))),
    };
    try {
      finished = cell.drive(S, job.seed, ctx) !== false;
    } catch (error) {
      if (error === stop) return { id: idOf(job), world0: recorded };
      throw error;
    }
    if (finished) out = readBout(WOUND_KINDS, world, 0, 1, boutWinner);
  } else throw new Error(`ledger: unknown job ${job.type}`);
  const id = idOf(job);
  if (reach) {
    const { showsOf } = await import('./jobs-x1.mjs');
    return { id, reach: { points: globalThis.__hacsReach, calls: globalThis.__hacsCalls, shows: showsOf(id, world.events), kinds: [...new Set(world.events.map((event) => event.kind))].sort() } };
  }
  if (dense) return { text: canonical({ id, job, from: dense.from, reached: denseSteps.length > 0, steps: denseSteps }) };
  const winner = boutWinner(world) ?? null;
  const men = world.fighters.map((fighter) => ({ id: fighter.id, corner: fighter.corner, state: fighter.state, health: fighter.health, stamina: fighter.stamina, blood: fighter.blood }));
  const end = { steps: world.steps ?? null, stepsFought: steps, time: world.time, over: Boolean(world.over), winner, men };
  const hashEnd = worldHash(world);
  const record = { id, job, out, hash0, hashes, hashEnd, end, moves, flags, events: world.events };
  return {
    id,
    text: canonical(record),
    outText: JSON.stringify(out),
    check: { steps: world.steps ?? null, time: world.time, over: Boolean(world.over), winner, hash0, hashes, end: hashEnd },
  };
}

// ---- Many jobs, a fresh process each ---------------------------------------------------------------------------------------------------

/** Each job in a fresh process (tools/oracle.js fightOne), `workers` at once; the results in the jobs' order whatever order they are fought in. */
export async function fightAll(jobs, { root, perturbSpec, workers, reverse = false, dense = null, log = true, reach = false, world0 = false }) {
  const results = new Array(jobs.length);
  const order = jobs.map((_, index) => index);
  if (reverse) order.reverse();
  const started = Date.now();
  let next = 0;
  let done = 0;
  let maxRss = 0;
  let sumRss = 0;
  const one = (index) => new Promise((resolveOne, reject) => {
    const worker = fork(SELF, ['ledger-worker']);
    worker.on('message', ({ result, error, maxRssKb }) => {
      if (error) return reject(new Error(`${idOf(jobs[index])}: ${error}`));
      results[index] = result;
      maxRss = Math.max(maxRss, maxRssKb);
      sumRss += maxRssKb;
      done += 1;
      if (log && done % 100 === 0) process.stderr.write(`ledger: ${done}/${jobs.length} jobs, ${((Date.now() - started) / 1000).toFixed(0)} s\n`);
    });
    worker.on('exit', (code) => (code ? reject(new Error(`${idOf(jobs[index])}: worker exited ${code}`)) : resolveOne()));
    worker.on('error', reject);
    worker.send({ root, job: jobs[index], perturbSpec, dense: dense ? dense(jobs[index]) : null, reach, world0 });
  });
  await Promise.all(Array.from({ length: Math.min(workers, jobs.length) }, async () => {
    while (next < order.length) {
      const index = order[next];
      next += 1;
      await one(index);
    }
  }));
  return { results, seconds: (Date.now() - started) / 1000, maxRssMb: maxRss / 1024, meanRssMb: jobs.length ? sumRss / jobs.length / 1024 : 0 };
}

// ---- Reading a ledger ------------------------------------------------------------------------------------------------------------------

/** A ledger file: { head, jobs: Map id -> record } (records parsed; `text` kept per id for identity and digests). */
export function readLedger(file) {
  const lines = readFileSync(file, 'utf8').split('\n').filter((line) => line.trim());
  const head = JSON.parse(lines[0]);
  if (head.schema !== SCHEMA && head.schema !== DENSE_SCHEMA) throw new Error(`${file}: schema ${head.schema}, expected ${SCHEMA} or ${DENSE_SCHEMA}`);
  const jobs = new Map();
  for (const line of lines.slice(1)) {
    const record = JSON.parse(line);
    jobs.set(record.id, { record, text: line });
  }
  return { head, jobs };
}

/** Every event kind in a ledger: the jobs that hold it, its events, and each field's types. */
export function schemaOf(ledger) {
  const kinds = new Map();
  for (const { record } of ledger.jobs.values()) {
    const seen = new Set();
    for (const event of record.events) {
      const entry = kinds.get(event.kind) ?? { kind: event.kind, jobs: 0, events: 0, fields: new Map() };
      kinds.set(event.kind, entry);
      entry.events += 1;
      if (!seen.has(event.kind)) {
        seen.add(event.kind);
        entry.jobs += 1;
      }
      for (const [name, value] of Object.entries(event)) {
        const type = value === null ? 'null' : Array.isArray(value) ? `array<${[...new Set(value.map((item) => typeof item))].join('|') || 'empty'}>` : value?.$nonfinite ? 'nonfinite' : typeof value;
        const types = entry.fields.get(name) ?? new Map();
        entry.fields.set(name, types);
        types.set(type, (types.get(type) ?? 0) + 1);
      }
    }
  }
  return [...kinds.values()].sort((a, b) => b.jobs - a.jobs || a.kind.localeCompare(b.kind));
}

// ---- Running ---------------------------------------------------------------------------------------------------------------------------

const argument = (name, fallback) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : fallback;
};

async function main() {
  const schemaFile = argument('--schema');
  if (schemaFile) {
    const ledger = readLedger(resolve(schemaFile));
    console.log(`${ledger.jobs.size} jobs in ${schemaFile}`);
    for (const entry of schemaOf(ledger)) {
      const fields = [...entry.fields.entries()].map(([name, types]) => `${name}:${[...types.keys()].join('|')}`).join(' ');
      console.log(`${entry.kind.padEnd(16)} jobs ${String(entry.jobs).padStart(5)} events ${String(entry.events).padStart(7)}  ${fields}`);
    }
    return;
  }
  const digest = process.argv.includes('--digest');
  const check = process.argv.includes('--check');
  const root = resolve(argument('--root', REPO));
  const perturbSpec = argument('--perturb', null);
  const seeds = Number(argument('--seeds', 32));
  const seedBase = Number(argument('--seed-base', 1));
  const workers = Number(argument('--workers', 6));
  const set = argument('--set', 's32');
  if (set !== 's32' && set !== 'x1') throw new Error(`ledger: --set ${set}: s32 (the 1,056, the default) or x1`);
  const x1 = set === 'x1';
  const onlyArg = argument('--only', null);
  const only = (onlyArg ?? 'duel,reference').split(',');
  const out = argument('--out', null);
  const reverse = process.argv.includes('--reverse');
  const sameTree = root === REPO;
  if ((digest || check) && (!sameTree || perturbSpec || seeds !== 32 || seedBase !== 1 || (x1 ? onlyArg !== null : only.join(',') !== 'duel,reference'))) {
    throw new Error('ledger: --digest and --check are the committed corpus only (no --root, --perturb, --seeds, --seed-base or --only)');
  }
  const oracle = await import(pathToFileURL(join(root, 'tools/oracle.js')).href);
  const x1Tools = x1 ? await import('./jobs-x1.mjs') : null;
  if (x1 && (process.argv.includes('--seeds') || process.argv.includes('--seed-base'))) throw new Error('ledger: --set x1 has its own seeds (jobs-x1.mjs)');
  let jobs = x1 ? x1Tools.x1Jobs({ only: onlyArg ? only : null }) : jobsOf(oracle, { seeds, seedBase, only });
  const reachFile = argument('--reach', null);
  if (reachFile) {
    if (!x1 || !sameTree || perturbSpec) throw new Error('ledger: --reach is the x1 set on this tree (--set x1, no --root or --perturb)');
    const { results, seconds } = await fightAll(jobs, { root, workers, reach: true });
    const byId = Object.fromEntries(results.map((result) => [result.id, result.reach]));
    const table = x1Tools.reachTable(byId);
    writeFileSync(resolve(reachFile), `${JSON.stringify({ version: 1, source: 'unity/Tools~/oracle2/ledger.mjs --set x1 --reach', jobs: byId, rows: table }, null, 1)}\n`);
    console.log(`ledger --reach: ${jobs.length} jobs in ${seconds.toFixed(0)} s -> ${reachFile}`);
    for (const row of table) console.log(`  ${row.verdict.padEnd(5)} ${row.row}: ${row.said}`);
    return;
  }
  const world0Dir = argument('--world0', null);
  if (world0Dir) {
    // The C#'s x1 jobs (Tests/Oracle/OracleX1.cs): DIR/index.json holds the jobs in order, the roster men of the pairs (tools/simcases.js
    // WARRIOR's inputs), the oracle's wound words and the pairs' seconds, and each set piece's createWorld call (`args`, and `rec`: the
    // record file it reads, DIR/<cell>/argsrec-<n>.json, one per distinct record of a cell: most cells' men do not change with the seed).
    if (!x1 || !sameTree || perturbSpec) throw new Error('ledger: --world0 is the x1 set on this tree (--set x1, no --root or --perturb)');
    const pieces = jobs.filter((job) => job.type === 'x1');
    const { results, seconds } = await fightAll(pieces, { root, workers, world0: true, log: false });
    const made = new Map(results.map((result) => [result.id, result.world0]));
    const { WARRIOR } = await import(pathToFileURL(join(root, 'tools/simcases.js')).href);
    const roster = {};
    for (const job of jobs) if (job.type === 'pair') for (const key of [job.a, job.b]) roster[key] ??= WARRIOR.get(key);
    const files = new Map();
    const entries = jobs.map((job) => {
      const id = idOf(job);
      if (job.type !== 'x1') return { id, job };
      const { args, rec, notes } = made.get(id);
      const cell = files.get(job.cell) ?? new Map();
      files.set(job.cell, cell);
      if (!cell.has(rec)) cell.set(rec, `${job.cell}/argsrec-${cell.size}.json`);
      return { id, job, args, rec: cell.get(rec), ...(notes ? { notes } : {}) };
    });
    const index = {
      version: 1,
      source: 'unity/Tools~/oracle2/ledger.mjs --set x1 --world0 (the x1 jobs as the C# fights them: Tests/Oracle/OracleX1.cs)',
      corpus: { pairSeconds: 90, woundKinds: Object.fromEntries(Object.entries(oracle.WOUND_KINDS).map(([kind, pattern]) => [kind, pattern.source])) },
      roster,
      jobs: entries,
    };
    const { mkdirSync } = await import('node:fs');
    let count = 0;
    for (const cell of files.values()) {
      for (const [text, name] of cell) {
        mkdirSync(dirname(resolve(world0Dir, name)), { recursive: true });
        writeFileSync(resolve(world0Dir, name), `${text}\n`);
        count += 1;
      }
    }
    writeFileSync(resolve(world0Dir, 'index.json'), `${JSON.stringify(index, null, 1)}\n`);
    console.log(`ledger --world0: ${jobs.length} jobs (${pieces.length} set pieces, ${count} record files) in ${seconds.toFixed(0)} s -> ${world0Dir}`);
    return;
  }
  const denseArg = argument('--dense', null);
  if (denseArg) {
    if (!out) throw new Error('ledger: --dense needs --out');
    const from = Number(argument('--from', NaN));
    const wanted = new Map(denseArg.split(',').filter(Boolean).map((item) => {
      const [id, second] = item.split('@');
      return [id, second === undefined ? from : Number(second)];
    }));
    for (const [id, second] of wanted) if (!Number.isInteger(second) || second < 0) throw new Error(`ledger: --dense ${id}: no second (give id@second or --from)`);
    jobs = [...wanted.keys()].map((id) => {
      const job = x1 ? x1Tools.x1JobFromId(id) : jobFromId(id);
      if (!job || idOf(job) !== id) throw new Error(`ledger: --dense: no job ${id}`);
      return job;
    });
    const { results, seconds } = await fightAll(jobs, { root, perturbSpec, workers, dense: (job) => ({ from: wanted.get(idOf(job)) }), log: false });
    const head = { schema: DENSE_SCHEMA, source: 'unity/Tools~/oracle2/ledger.mjs --dense', root: sameTree ? '.' : root, perturb: perturbSpec, jobs: jobs.length };
    writeFileSync(resolve(out), `${canonical(head)}\n${results.map((result) => result.text).join('\n')}\n`);
    console.log(`ledger --dense: ${jobs.length} jobs in ${seconds.toFixed(0)} s -> ${out}`);
    return;
  }
  const { results, seconds, maxRssMb, meanRssMb } = await fightAll(jobs, { root, perturbSpec, workers, reverse });
  // The tool's own check: the oracle's own record and the ORACLE-CS hashes, job by job.
  // (x1 has no baseline and no jobs file: its own check is its digest)
  const againstBaseline = argument('--against-baseline', sameTree && !perturbSpec && !x1 ? BASELINE : null);
  const againstJobs = argument('--against-jobs', sameTree && !perturbSpec && !x1 ? JOBS_FILE : null);
  const differing = [];
  let checkedOut = 0;
  let checkedHash = 0;
  if (againstBaseline) {
    const kept = new Map(JSON.parse(readFileSync(resolve(REPO, againstBaseline), 'utf8')).fights.map(({ job, out: record }) => [JSON.stringify(job), JSON.stringify(record)]));
    results.forEach((result, index) => {
      const theirs = kept.get(JSON.stringify(jobs[index]));
      if (theirs === undefined) return;
      checkedOut += 1;
      if (theirs !== result.outText) differing.push(`${result.id}: out ${result.outText} against ${againstBaseline}'s ${theirs}`);
    });
  }
  if (againstJobs) {
    const kept = new Map(JSON.parse(readFileSync(resolve(REPO, againstJobs), 'utf8')).jobs.map((entry) => [entry.id, entry]));
    for (const result of results) {
      const theirs = kept.get(result.id);
      if (!theirs) continue;
      checkedHash += 1;
      for (const field of ['steps', 'time', 'over', 'winner', 'hash0', 'hashes', 'end']) {
        if (JSON.stringify(theirs[field]) !== JSON.stringify(result.check[field])) differing.push(`${result.id}: ${field} ${JSON.stringify(result.check[field])} against ${againstJobs}'s ${JSON.stringify(theirs[field])}`);
      }
    }
  }
  const bytes = results.reduce((sum, result) => sum + result.text.length + 1, 0);
  console.log(`ledger: ${jobs.length} jobs in ${seconds.toFixed(0)} s on ${workers} workers (a worker's peak RSS ${maxRssMb.toFixed(0)} MB, mean ${meanRssMb.toFixed(0)} MB); ${(bytes / 1e6).toFixed(1)} MB; `
    + `${againstBaseline ? `out: ${checkedOut - differing.filter((line) => line.includes(': out ')).length} of ${checkedOut} equal to ${againstBaseline}'s` : 'out: not checked'}; `
    + `${againstJobs ? `hashes: ${checkedHash} jobs against ${againstJobs}` : 'hashes: not checked'}; ${differing.length} differ`);
  // (By default the check is of the committed corpus: other seeds are not in its files, and that is said, not failed. A check asked for by
  // --against-baseline or --against-jobs that finds none of the jobs fails.)
  const asked = process.argv.includes('--against-baseline') || process.argv.includes('--against-jobs');
  if ((againstBaseline && !checkedOut) || (againstJobs && !checkedHash)) {
    console.error(`ledger: the check found none of these jobs in its files${asked ? '' : ' (seeds outside the committed corpus: not checked)'}`);
    if (asked) process.exitCode = 1;
  }
  if (differing.length) {
    for (const line of differing.slice(0, 20)) console.error(line);
    console.error(`ledger: ${differing.length} difference(s) from the oracle's own record: the ledger is not the oracle's fight`);
    process.exitCode = 1;
  }
  if (out) {
    const head = x1
      ? { schema: SCHEMA, source: 'unity/Tools~/oracle2/ledger.mjs --set x1', set, root: sameTree ? '.' : root, perturb: perturbSpec, only: onlyArg ? only : null, jobs: jobs.length, node: process.version }
      : { schema: SCHEMA, source: 'unity/Tools~/oracle2/ledger.mjs', root: sameTree ? '.' : root, perturb: perturbSpec, seeds, seedBase, only, jobs: jobs.length, node: process.version };
    writeFileSync(resolve(out), `${canonical(head)}\n${results.map((result) => result.text).join('\n')}\n`);
    console.log(`ledger: wrote ${out}`);
  }
  if (digest || check) {
    const { writeGeneratedFile } = await import('../genfile.mjs');
    const lines = results.map((result) => `  ${JSON.stringify(result.id)}: ${JSON.stringify(sha256(result.text))}`);
    const file = x1 ? DIGEST_X1 : DIGEST;
    const text = x1
      ? `{\n "version": 1,\n "schema": "hacs-oracle2-ledger-digest/1",\n "source": "unity/Tools~/oracle2/ledger.mjs --set x1 --digest",\n "ledger": ${JSON.stringify(SCHEMA)},\n "set": "x1",\n "jobs": ${jobs.length},\n "digests": {\n${lines.join(',\n')}\n }\n}\n`
      : `{\n "version": 1,\n "schema": "hacs-oracle2-ledger-digest/1",\n "source": "unity/Tools~/oracle2/ledger.mjs --digest",\n "ledger": ${JSON.stringify(SCHEMA)},\n "seeds": ${seeds},\n "seedBase": ${seedBase},\n "jobs": ${jobs.length},\n "digests": {\n${lines.join(',\n')}\n }\n}\n`;
    JSON.parse(text);
    if (differing.length) console.error(`ledger: ${file} not ${check ? 'checked' : 'written'}: the check above failed`);
    else if (!writeGeneratedFile(join(REPO, file), text, { generator: 'oracle2/ledger.mjs', label: file })) process.exitCode = 1;
    else console.log(`ledger: ${check ? 'checked' : 'wrote'} ${file} (${jobs.length} digests)`);
  }
}

/** A job from its id (the inverse of idOf). */
export function jobFromId(id) {
  const parts = id.split('/');
  if (parts[0] === 'matrix' && parts.length === 4) return { type: 'matrix', weapon: parts[1], armour: parts[2], seed: Number(parts[3]) };
  if (parts[0] === 'pair' && parts.length === 4) return { type: 'pair', a: parts[1], b: parts[2], seed: Number(parts[3]) };
  if (parts[0] === 'staff' && parts.length === 4) return { type: 'staff', parrying: parts[1] === 'parrying', gap: Number(parts[2].replace(/m$/, '')), seed: Number(parts[3]) };
  return null;
}

if (process.argv[2] === 'ledger-worker') {
  // One job, then gone. (Not 'worker': tools/oracle.js, imported here, answers a process started with that argument as its own worker.)
  process.once('message', async ({ root, job, perturbSpec, dense, reach, world0 }) => {
    try {
      const result = await fightJob({ root, job, perturbSpec, dense, reach, world0 });
      process.send({ result, maxRssKb: process.resourceUsage().maxRSS }, () => process.exit(0));
    } catch (error) {
      process.send({ error: String(error?.stack ?? error) }, () => process.exit(0));
    }
  });
} else if (process.argv[1] && resolve(process.argv[1]) === SELF) await main();
