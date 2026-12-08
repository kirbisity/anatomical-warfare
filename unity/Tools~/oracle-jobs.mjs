// ORACLE-CS: the behaviour oracle's duel and reference fights (tools/oracle.js MATRIX, PAIRS, STAFF_SMASH: 768 + 224 + 64 = 1,056 at the
// baseline's 32 seeds), each fought here as tools/oracle.js runJob fights it (:139-175; tools/ is the source's and is not edited), one fresh
// process a job, with what the oracle's own record lacks: sim.js worldHash of world 0, after each whole second and at the end, the step
// count, world.time, world.over and boutWinner. The C# runner (unity/dotnet-sim/oracle, Sim/Tests/Oracle/OracleRunner.cs) fights the same
// jobs and is compared with this file job by job: `out` key for key and number for number, the hashes second by second.
//
// Its own check: every job's `out` is equal to the `out` the committed baseline holds for that job (unity/oracle/baseline-515af919-s32.json,
// `fights[]`, fought by tools/oracle.js itself at the frozen source), as JSON text; exit 1 if any differs. So what is hashed here is the
// oracle's fight and not a copy's.
//
//   node unity/Tools~/oracle-jobs.mjs [--workers 4]            fights the jobs, checks each `out` against the baseline, writes
//                                                              unity/oracle/jobs-515af919-s32.json
//   node unity/Tools~/oracle-jobs.mjs --check [--workers 4]    fights them again; writes nothing; exit 1 unless the file is what it makes
//   node unity/Tools~/oracle-jobs.mjs --dense ID [--out FILE]  one job in this process, sim.js worldHash after every think and every step
//                                                              (the pair of each step, in the order fought), for the C# runner's
//                                                              `--dense ID --against FILE`: the first step and half that differs
//   node unity/Tools~/oracle-jobs.mjs --list                   the jobs' ids
//
// A job's id: matrix/<weapon>/<armour>/<seed>, pair/<a>/<b>/<seed>, staff/<standing|parrying>/<gap>m/<seed>.
//
// The file: { version, schema, source, baseline, corpus (the baseline's, the battles left out), roster (the inputs of the roster's men the jobs
// name, roster.js WARRIORS', as simcases.js inputsOf reads them: the C# makes its men from these), jobs: [{ id, job, out, steps, time, over,
// winner, hash0, hashes, end }] }. `hashes`: a duel's after each `advance(world, 1, think)` of fightOut; the staff smash's after the 0.3 s
// settled, after the smash is thrown, after the 1.4 s watched. `end`: the last.

import { fork } from 'node:child_process';
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { writeGeneratedFile } from './genfile.mjs';

const SELF = fileURLToPath(import.meta.url);
const ROOT = join(dirname(SELF), '..', '..');
const BASELINE = 'unity/oracle/baseline-515af919-s32.json';
const OUT = 'unity/oracle/jobs-515af919-s32.json';
const argument = (name, fallback) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : fallback;
};

export const idOf = (job) => (job.type === 'matrix' ? `matrix/${job.weapon}/${job.armour}/${job.seed}`
  : job.type === 'pair' ? `pair/${job.a}/${job.b}/${job.seed}`
    : `staff/${job.parrying ? 'parrying' : 'standing'}/${job.gap}m/${job.seed}`);

/** The duel and reference jobs in tools/oracle.js jobsFor's order (before its sort by cost), at the baseline's seeds. */
function jobsOf(oracle, { seeds, seedBase }) {
  const { MATRIX, PAIRS, STAFF_SMASH } = oracle;
  const seedList = (count) => Array.from({ length: count }, (_, index) => seedBase + index);
  const jobs = [];
  for (const weapon of MATRIX.weapons) for (const armour of MATRIX.armours) for (const seed of seedList(seeds)) jobs.push({ type: 'matrix', weapon, armour, seed });
  for (const [a, b] of PAIRS) for (const seed of seedList(seeds)) jobs.push({ type: 'pair', a, b, seed });
  for (const parrying of STAFF_SMASH.parrying) for (const gap of STAFF_SMASH.gaps) for (const seed of seedList(Math.max(3, Math.ceil(seeds / 2)))) jobs.push({ type: 'staff', parrying, gap, seed });
  return jobs;
}

/** tools/oracle.js:71-98 readBout, line for line (it is not exported): the record of one fight from `me`'s side. */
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
 * One job as tools/oracle.js runJob fights it (:117-166: matrix, pair, staff), in this process. `dense`: an array that takes each step's
 * [worldHash after the think, worldHash after the step] (the think wrapped: the hash as a think begins is the hash after the step before).
 */
export async function fight(job, dense = null) {
  const oracle = await import('../../tools/oracle.js');
  const { MATRIX, STAFF_SMASH, WOUND_KINDS } = oracle;
  const pairSeconds = JSON.parse(readFileSync(join(ROOT, BASELINE), 'utf8')).corpus.pairSeconds;
  const { thinkAll } = await import('../../src/ai.js');
  const { advance, boutWinner, placeFighter, throwPunch } = await import('../../src/physics.js');
  const cases = await import('../../tools/simcases.js');
  const { TABLE_DUEL } = await import('../../src/tableduel.js');
  const { worldHash } = await import('../../src/sim.js');
  TABLE_DUEL.enabled = false;
  const hashes = [];
  let world = null;
  // (dense: a step's second half is closed by the next think's start, or by `close` after an advance)
  let open = null;
  const close = () => {
    if (open) dense.push([open, worldHash(world)]);
    open = null;
  };
  const watched = (think) => (!dense ? think : (current, dt) => {
    close();
    think(current, dt);
    open = worldHash(current);
  });
  const fightOut = (seconds) => {
    const think = watched((current, dt) => thinkAll(current, dt));
    for (let second = 0; second < seconds && !boutWinner(world); second += 1) {
      advance(world, 1, think);
      if (dense) close();
      hashes.push(worldHash(world));
    }
  };
  const told = (out, hash0) => ({ id: idOf(job), job, out, steps: world.steps ?? null, time: world.time, over: Boolean(world.over), winner: boutWinner(world) ?? null, hash0, hashes, end: worldHash(world) });
  if (job.type === 'matrix') {
    const mine = { style: job.weapon, outfit: job.armour };
    const theirs = { style: MATRIX.foe, outfit: job.armour };
    const meRed = job.seed % 2 === 1;
    world = cases.kitDuel(meRed ? mine : theirs, meRed ? theirs : mine, job.seed, MATRIX.body);
    const hash0 = worldHash(world);
    fightOut(MATRIX.seconds);
    return told(readBout(WOUND_KINDS, world, meRed ? 0 : 1, meRed ? 1 : 0, boutWinner), hash0);
  }
  if (job.type === 'pair') {
    const meRed = job.seed % 2 === 1;
    world = meRed ? cases.duel(job.a, job.b, job.seed) : cases.duel(job.b, job.a, job.seed);
    const hash0 = worldHash(world);
    fightOut(pairSeconds);
    return told(readBout(WOUND_KINDS, world, meRed ? 0 : 1, meRed ? 1 : 0, boutWinner), hash0);
  }
  if (job.type === 'staff') {
    world = cases.duel(STAFF_SMASH.monk, STAFF_SMASH.knight, job.seed);
    const hash0 = worldHash(world);
    const [monk, knight] = world.fighters;
    placeFighter(monk, -job.gap / 2, 0);
    placeFighter(knight, job.gap / 2, 0);
    const think = watched((current, dt) => { if (job.parrying) thinkAll(current, dt, new Set([monk.id])); });
    advance(world, 0.3, think);
    if (dense) close();
    hashes.push(worldHash(world));
    monk.cooldown = 9;
    if (!job.parrying) knight.cooldown = 9;
    const thrown = Boolean(throwPunch(world, monk, 'staffSmash', 'head'));
    hashes.push(worldHash(world));
    const from = world.events.length;
    advance(world, STAFF_SMASH.seconds, think);
    if (dense) close();
    hashes.push(worldHash(world));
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
    return told({ thrown: thrown ? 1 : 0, landed, speed: landed ? speed : null, clash, broke }, hash0);
  }
  throw new Error(`oracle-jobs: unknown job ${job.type}`);
}

/** Each job in a fresh process (tools/oracle.js fightOne: a fight must not depend on what its process fought before), `workers` at once. */
async function fightAll(jobs, workers) {
  const results = new Array(jobs.length);
  const started = Date.now();
  let next = 0;
  let done = 0;
  const one = (index) => new Promise((resolve, reject) => {
    const worker = fork(SELF, ['job-worker']);
    worker.on('message', ({ result, error }) => {
      if (error) return reject(new Error(`${idOf(jobs[index])}: ${error}`));
      results[index] = result;
      done += 1;
      if (done % 100 === 0) process.stderr.write(`${done}/${jobs.length} jobs, ${((Date.now() - started) / 1000).toFixed(0)} s\n`);
    });
    worker.on('exit', (code) => (code ? reject(new Error(`${idOf(jobs[index])}: worker exited ${code}`)) : resolve()));
    worker.on('error', reject);
    worker.send({ job: jobs[index] });
  });
  await Promise.all(Array.from({ length: Math.min(workers, jobs.length) }, async () => {
    while (next < jobs.length) {
      const index = next;
      next += 1;
      await one(index);
    }
  }));
  return { results, seconds: (Date.now() - started) / 1000 };
}

async function main() {
  const oracle = await import('../../tools/oracle.js');
  const baseline = JSON.parse(readFileSync(join(ROOT, BASELINE), 'utf8'));
  const jobs = jobsOf(oracle, baseline.producer);
  if (process.argv.includes('--list')) {
    for (const job of jobs) console.log(idOf(job));
    return;
  }
  const dense = argument('--dense');
  if (dense) {
    const job = jobs.find((candidate) => idOf(candidate) === dense);
    if (!job) throw new Error(`oracle-jobs: no job ${dense} (--list)`);
    const steps = [];
    const result = await fight(job, steps);
    const text = `${JSON.stringify({ version: 1, schema: 'hacs-oracle-dense/1', source: 'unity/Tools~/oracle-jobs.mjs --dense', ...result, dense: steps })}\n`;
    const out = argument('--out');
    if (out) writeFileSync(out, text);
    else process.stdout.write(text);
    return;
  }
  const { results, seconds } = await fightAll(jobs, Number(argument('--workers', 4)));
  // The tool's own check: each `out` the baseline's own record of that job.
  const kept = new Map(baseline.fights.map(({ job, out }) => [JSON.stringify(job), JSON.stringify(out)]));
  const differing = [];
  results.forEach((result, index) => {
    const theirs = kept.get(JSON.stringify(jobs[index]));
    if (theirs === undefined) differing.push(`${result.id}: the baseline holds no such job`);
    else if (theirs !== JSON.stringify(result.out)) differing.push(`${result.id}: ${JSON.stringify(result.out)} against the baseline's ${theirs}`);
  });
  const counts = {};
  for (const job of jobs) counts[job.type] = (counts[job.type] ?? 0) + 1;
  console.log(`oracle-jobs: ${jobs.length} jobs (${Object.entries(counts).map(([type, n]) => `${type} ${n}`).join(', ')}) in ${seconds.toFixed(0)} s; ${jobs.length - differing.length} of ${jobs.length} \`out\` equal to ${BASELINE}'s`);
  if (differing.length) {
    for (const line of differing.slice(0, 20)) console.error(line);
    console.error(`oracle-jobs: ${differing.length} job(s) differ from the baseline: nothing written`);
    process.exitCode = 1;
    return;
  }
  const { battles, ...corpus } = baseline.corpus;
  const { WARRIORS } = await import('../../src/roster.js');
  const names = new Set([oracle.MATRIX.body, ...oracle.PAIRS.flat(), oracle.STAFF_SMASH.monk, oracle.STAFF_SMASH.knight]);
  const roster = {};
  for (const warrior of WARRIORS) if (names.has(warrior.key)) roster[warrior.key] = warrior.inputs;
  for (const name of names) if (!roster[name]) throw new Error(`oracle-jobs: no roster warrior '${name}'`);
  // (a value JSON cannot keep would be lost silently: an undefined, a NaN)
  const lossy = [];
  JSON.stringify(roster, (key, value) => {
    if (value === undefined || (typeof value === 'number' && !Number.isFinite(value)) || typeof value === 'function') lossy.push(key);
    return value;
  });
  if (lossy.length) throw new Error(`oracle-jobs: roster inputs JSON cannot keep: ${lossy.join(', ')}`);
  const head = { version: 1, schema: 'hacs-oracle-jobs/1', source: 'unity/Tools~/oracle-jobs.mjs', baseline: BASELINE, baselineProducer: { commit: baseline.producer.commit, srcTree: baseline.producer.srcTree, node: baseline.producer.node, seeds: baseline.producer.seeds, seedBase: baseline.producer.seedBase }, corpus, roster };
  const text = `${JSON.stringify(head, null, 1).slice(0, -2)},\n "jobs": [\n${results.map((result) => `  ${JSON.stringify(result)}`).join(',\n')}\n ]\n}\n`;
  JSON.parse(text);
  if (!writeGeneratedFile(join(ROOT, OUT), text, { generator: 'oracle-jobs.mjs', label: OUT })) process.exitCode = 1;
  else console.log(`oracle-jobs: ${process.argv.includes('--check') ? 'checked' : 'wrote'} ${OUT}`);
}

if (process.argv[2] === 'job-worker') {
  // One job, then gone (tools/oracle.js's worker).
  process.once('message', async ({ job }) => {
    try {
      process.send({ result: await fight(job) }, () => process.exit(0));
    } catch (error) {
      process.send({ error: String(error?.stack ?? error) }, () => process.exit(0));
    }
  });
} else if (process.argv[1] === SELF) await main();
