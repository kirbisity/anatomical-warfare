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
export const SCHEMA = 'hacs-oracle2-ledger/1';
export const DENSE_SCHEMA = 'hacs-oracle2-dense/1';

// ---- The jobs ------------------------------------------------------------------------------------------------------------------------

export const idOf = (job) => (job.type === 'matrix' ? `matrix/${job.weapon}/${job.armour}/${job.seed}`
  : job.type === 'pair' ? `pair/${job.a}/${job.b}/${job.seed}`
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

/** The flags the ledger follows (each man's, after every step); `punch` by identity (a new blow of the same type is a new blow). */
const FLAGS = ['jump', 'stagger', 'crawling', 'clinch', 'pin', 'rise'];
const flagValue = (fighter, flag) => (flag === 'rise' ? (fighter.rise ? fighter.rise.stage ?? true : null) : Boolean(fighter[flag]));
const flagStart = (flag) => (flag === 'rise' ? null : false);

/**
 * One job as tools/oracle.js runJob fights it (:117-166), from the tree at `root`, with its ledger kept. `dense`: { from } (the index of the
 * `advance` whose steps are recorded; the fight stops after it). Returns { id, text (the ledger line), outText, check } or, dense, the
 * dense record.
 */
export async function fightJob({ root, job, perturbSpec = null, dense = null }) {
  const at = (path) => pathToFileURL(join(root, path)).href;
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
  } else throw new Error(`ledger: unknown job ${job.type}`);
  const id = idOf(job);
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
export async function fightAll(jobs, { root, perturbSpec, workers, reverse = false, dense = null, log = true }) {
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
    worker.send({ root, job: jobs[index], perturbSpec, dense: dense ? dense(jobs[index]) : null });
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
  const only = argument('--only', 'duel,reference').split(',');
  const out = argument('--out', null);
  const reverse = process.argv.includes('--reverse');
  const sameTree = root === REPO;
  if ((digest || check) && (!sameTree || perturbSpec || seeds !== 32 || seedBase !== 1 || only.join(',') !== 'duel,reference')) {
    throw new Error('ledger: --digest and --check are the committed corpus only (no --root, --perturb, --seeds, --seed-base or --only)');
  }
  const oracle = await import(pathToFileURL(join(root, 'tools/oracle.js')).href);
  let jobs = jobsOf(oracle, { seeds, seedBase, only });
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
      const job = jobFromId(id);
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
  const againstBaseline = argument('--against-baseline', sameTree && !perturbSpec ? BASELINE : null);
  const againstJobs = argument('--against-jobs', sameTree && !perturbSpec ? JOBS_FILE : null);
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
    const head = { schema: SCHEMA, source: 'unity/Tools~/oracle2/ledger.mjs', root: sameTree ? '.' : root, perturb: perturbSpec, seeds, seedBase, only, jobs: jobs.length, node: process.version };
    writeFileSync(resolve(out), `${canonical(head)}\n${results.map((result) => result.text).join('\n')}\n`);
    console.log(`ledger: wrote ${out}`);
  }
  if (digest || check) {
    const { writeGeneratedFile } = await import('../genfile.mjs');
    const lines = results.map((result) => `  ${JSON.stringify(result.id)}: ${JSON.stringify(sha256(result.text))}`);
    const text = `{\n "version": 1,\n "schema": "hacs-oracle2-ledger-digest/1",\n "source": "unity/Tools~/oracle2/ledger.mjs --digest",\n "ledger": ${JSON.stringify(SCHEMA)},\n "seeds": ${seeds},\n "seedBase": ${seedBase},\n "jobs": ${jobs.length},\n "digests": {\n${lines.join(',\n')}\n }\n}\n`;
    JSON.parse(text);
    if (differing.length) console.error(`ledger: ${DIGEST} not ${check ? 'checked' : 'written'}: the check above failed`);
    else if (!writeGeneratedFile(join(REPO, DIGEST), text, { generator: 'oracle2/ledger.mjs', label: DIGEST })) process.exitCode = 1;
    else console.log(`ledger: ${check ? 'checked' : 'wrote'} ${DIGEST} (${jobs.length} digests)`);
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
  process.once('message', async ({ root, job, perturbSpec, dense }) => {
    try {
      const result = await fightJob({ root, job, perturbSpec, dense });
      process.send({ result, maxRssKb: process.resourceUsage().maxRSS }, () => process.exit(0));
    } catch (error) {
      process.send({ error: String(error?.stack ?? error) }, () => process.exit(0));
    }
  });
} else if (process.argv[1] && resolve(process.argv[1]) === SELF) await main();
