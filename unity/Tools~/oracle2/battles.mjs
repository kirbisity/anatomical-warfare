// ORACLE-2 (slice O2-3, part A): battle outcomes over seeds, in the JS and in the C#, for the judge in mode `other` (battlejudge.mjs). D47
// (PARITY, the owner): after b1 a battle is proven by the distribution of its outcomes over seeds, not by step equality; this tool writes the
// per-seed outcome rows each side gives, and the judge says whether the two distributions hold.
//
// The fights: every scenario level (src/scenarios.js SCENARIOS, probe/corpus.mjs `scenario:<key>`, scenarioWorld(key, seed), 1800 steps of
// think then step, stepOut: to a side's win or the steps) and the oracle's battles (tools/oracle.js BATTLES, corpus `battle:<key>`,
// scaledBattle(battle, men, seed), the table duel as BATTLES sets it, 1800 steps), each at the seeds asked.
// - JS: one fresh process a run (`--one`): the corpus's own make and drive (probe/corpus.mjs corpus, runFight), its step counted.
// - C#: the fight's createWorld call recorded by ORC (unity/Tools~/live/orc.mjs `--fight corpus-<key>@<seed> --steps 1 --dense-record`, as
//   probes-b10-whole.mjs records a level at seeds 2 to 4; kept in --scratch and reused), then the bench's `whole` (Tests/Orc/BattleWhole.cs:
//   OrcFights.Made from the call, think then step to a side's win or the steps) from that world 0, as B10-TABLE.md runs it.
// A row: { fight, seed, side, men, outcome, winner, down: [red, blue], ran, steps, curve, seconds, stop, ms }. `outcome`: `ends` (run to its
// end: a winner or the steps), `stop` (the C#'s NotPortedException), `throws`, `not made` (world 0 not made), `not run` (the tool could not
// run it). `down`: each side's men not up (tools/oracle.js's battle count), `ran`: the steps to the verdict (the steps asked where no side
// won), `curve`: `down` every 600 steps (10, 20, 30 s), a fight won sooner padded with its end (tools/oracle.js's battle curve).
//
//   node unity/Tools~/oracle2/battles.mjs --side js|cs --out FILE [--seeds 1-8] [--only scenario:legion,battle:sarhu60] [--workers 3]
//        [--perturb 'module.js:TABLE.key*k'] [--scratch DIR] [--no-build] [--resume]
//        one side's rows over the seeds; --resume keeps the rows FILE holds and runs the others. --perturb: JS, one number of a src/ table
//        scaled in the run's process (tools/oracle.js --perturb); C#, the same number scaled in a copy of the C#'s data (unity/Assets/Hacs/Sim/
//        Data, the file whose `source` is src/<module> and whose `tables` hold the path) beside a copy of the bench, so the build in the tree
//        is never touched (the C# reads its tables from that data: SimFiles finds the Data folder above the bench's own folder).
//   node unity/Tools~/oracle2/battles.mjs --outcomes --js FILE --cs FILE [--perms 9999]
//        the two sides judged (battlejudge.mjs) and unity/Docs~/lead/B10-OUTCOMES.json written: the verdict (PASS, FAIL or INCOMPLETE),
//        the coverage (the fights not judged, every run left out with its seed and why), per fight the two sides' outcomes over the seeds,
//        and every row; exit 0 PASS, 1 FAIL, 2 INCOMPLETE
//   node unity/Tools~/oracle2/battles.mjs --one --fight scenario:legion --seed 3 [--perturb SPEC]     a child: one JS run, its row as JSON

import { execFile, execFileSync } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const SELF = fileURLToPath(import.meta.url);
const HERE = dirname(SELF);
export const REPO = resolve(HERE, '..', '..', '..');
const ORC = join(REPO, 'unity', 'Tools~', 'live', 'orc.mjs');
const BENCH = join(REPO, 'unity', 'bench', 'Hacs.Sim.Bench.csproj');
const BENCH_BIN = join(REPO, 'unity', 'bench', 'bin', 'Release', 'net10.0');
const DATA = join(REPO, 'unity', 'Assets', 'Hacs', 'Sim', 'Data');
export const OUTCOMES = join(REPO, 'unity', 'Docs~', 'lead', 'B10-OUTCOMES.json');
export const SCHEMA = 'hacs-oracle2-battles/1';

/** The steps a scenario level and an oracle battle run, at most (probe/corpus.mjs BATTLE_STEPS; tools/oracle.js BATTLES' 30 s). */
export const STEPS = 1800;
/** The curve's spacing (tools/oracle.js's battle curve: down at 10, 20 and 30 s). */
export const CURVE_EVERY = 600;

const argument = (name, fallback) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : fallback;
};

/** "1-8", "9-16" or "1,2,5": the seeds. */
export function seedsOf(text) {
  const seeds = [];
  for (const part of String(text).split(',')) {
    const [from, to] = part.split('-').map(Number);
    if (!Number.isInteger(from) || (to !== undefined && !Number.isInteger(to))) throw new Error(`battles: --seeds ${text}: expected 1-8 or 1,2,3`);
    for (let seed = from; seed <= (to ?? from); seed += 1) seeds.push(seed);
  }
  return seeds;
}

/** The fights, in order: the scenario levels (SCENARIOS' order, read from the source) and the oracle's battles. */
export async function fightsOf() {
  const { SCENARIOS } = await import(pathToFileURL(join(REPO, 'src', 'scenarios.js')).href);
  const { BATTLES } = await import(pathToFileURL(join(REPO, 'tools', 'oracle.js')).href);
  return [...Object.keys(SCENARIOS).map((key) => `scenario:${key}`), ...BATTLES.map((battle) => `battle:${battle.key}`)];
}

/** ORC's name for a corpus fight at a seed (orc.mjs: the key's `:` as `-`, `@<seed>`). */
export const orcName = (fight, seed) => `corpus-${fight.replace(/:/g, '-')}@${seed}`;

/** `down` padded to the fight's length every CURVE_EVERY steps with the end's (tools/oracle.js: a fight won sooner keeps its count). */
export function padCurve(curve, down, steps = STEPS) {
  const out = (curve ?? []).map((point) => [...point]);
  while (out.length < Math.round(steps / CURVE_EVERY)) out.push([...down]);
  return out;
}

// ---- The JS: one run a process --------------------------------------------------------------------------------------------------------

/** One number of a src/ table scaled in this process (tools/oracle.js perturb). */
async function perturbJs(spec) {
  const [, file, path, factor] = spec.match(/^([\w/.-]+\.js):([\w.$]+)\*([-\d.e]+)$/) ?? [];
  if (!file) throw new Error(`--perturb ${spec}: expected module.js:TABLE.key.key*factor`);
  const keys = path.split('.');
  let holder = await import(pathToFileURL(join(REPO, 'src', file)).href);
  for (const key of keys.slice(0, -1)) holder = holder[key];
  const last = keys.at(-1);
  if (typeof holder?.[last] !== 'number') throw new Error(`--perturb ${spec}: not a number`);
  holder[last] *= Number(factor);
}

/** The JS run of one fight at one seed: the corpus's make and drive (runFight), each step counted and the curve read every 600th. */
async function oneJs(fight, seed, spec) {
  const started = Date.now();
  if (spec) await perturbJs(spec);
  const { loadSource, corpus, runFight } = await import(pathToFileURL(join(REPO, 'unity', 'Tools~', 'probe', 'corpus.mjs')).href);
  const S = await loadSource();
  let ran = 0;
  const curve = [];
  const down = (world) => ['red', 'blue'].map((corner) => world.fighters.filter((fighter) => fighter.corner === corner && fighter.state !== 'up').length);
  const counted = {
    ...S,
    step: (world, dt) => {
      const result = S.step(world, dt);
      ran += 1;
      if (ran % CURVE_EVERY === 0) curve.push(down(world));
      return result;
    },
  };
  const [made] = corpus(counted, fight, seed).filter((one) => one.key === fight);
  if (!made) throw new Error(`battles: no corpus fight ${fight}`);
  const row = { fight, seed, side: 'js', men: null, outcome: 'ends', winner: null, down: null, ran: 0, steps: STEPS, curve: [], seconds: null, stop: null };
  let world = null;
  try {
    world = runFight(counted, made, (made0) => { world = made0; });
  } catch (error) {
    row.outcome = 'throws';
    row.stop = String(error?.message ?? error).split('\n')[0];
  }
  if (world) {
    row.men = world.fighters.length;
    row.winner = S.boutWinner(world) ?? null;
    row.down = down(world);
    row.ran = ran;
    row.seconds = world.time;
    row.curve = padCurve(curve, row.down);
  }
  row.ms = Date.now() - started;
  return row;
}

// ---- The C#: the recorded call, then the bench's `whole` ----------------------------------------------------------------------------

const dotnet = () => [process.env.DOTNET, 'C:/Program Files/dotnet/dotnet.exe'].filter(Boolean).find((path) => existsSync(path)) ?? 'dotnet';

const run = (file, args, options = {}) => new Promise((resolveRun) => {
  execFile(file, args, { maxBuffer: 1 << 26, windowsHide: true, ...options }, (error, stdout, stderr) => resolveRun({ error, stdout: String(stdout ?? ''), stderr: String(stderr ?? '') }));
});

/** The fight's createWorld call recorded by ORC into `scratch/rec/<orc name>` (its index.json and world0/), once; step 1's records dropped. */
async function recorded(fight, seed, scratch) {
  const name = orcName(fight, seed);
  const dir = join(scratch, 'rec', name);
  if (existsSync(join(dir, 'index.json')) && existsSync(join(dir, 'world0', 'args-0.json'))) return dir;
  rmSync(dir, { recursive: true, force: true });
  mkdirSync(join(scratch, 'rec'), { recursive: true });
  const { error, stderr } = await run(process.execPath, [ORC, '--fight', name, '--steps', '1', '--dense-record', '--every', '100000', '--out', join(scratch, 'rec'), '--json']);
  if (error) {
    const told = stderr.split(/\r?\n/).find((line) => /Error/.test(line)) ?? String(error.message).split('\n')[0];
    throw new Error(`the JS recorder: ${told.trim()}`);
  }
  // (the C# compares its world 0 with step 1's think.json when it is there: B10-TABLE.md's check, not this tool's)
  rmSync(join(dir, 'step1'), { recursive: true, force: true });
  return dir;
}

/** The C#'s run from the recorded call: the bench's JSON line, as a row. */
async function oneCs(fight, seed, scratch, benchDir) {
  const started = Date.now();
  const row = { fight, seed, side: 'cs', men: null, outcome: 'not run', winner: null, down: null, ran: 0, steps: STEPS, curve: [], seconds: null, stop: null };
  try {
    const dir = await recorded(fight, seed, scratch);
    const { error, stdout, stderr } = await run(dotnet(), [join(benchDir, 'Hacs.Sim.Bench.dll'), 'whole', '--fight', dir, '--until', String(STEPS)]);
    const line = stdout.trim().split(/\r?\n/).pop();
    if (error && !line?.startsWith('{')) throw new Error(`the C# bench: ${(stderr.trim().split(/\r?\n/).pop() ?? error.message).slice(0, 300)}`);
    const made = JSON.parse(line);
    // (`whole`, `verdict`, `ends`: run to its end with no stop, B10-TABLE.md's three; the others as the bench names them)
    row.outcome = ['whole', 'verdict', 'ends'].includes(made.outcome) ? 'ends' : made.outcome;
    row.men = made.men;
    row.winner = made.winner ?? null;
    row.down = made.down ?? null;
    row.ran = made.ran;
    row.seconds = made.seconds;
    row.curve = row.down ? padCurve(made.curve, row.down) : [];
    if (row.outcome !== 'ends') row.stop = `${made.stopType ? `${made.stopType}: ` : ''}${made.stop ?? ''}${made.site ? ` @ ${made.site}` : ''}`;
  } catch (error) {
    row.stop = String(error?.message ?? error).split('\n')[0];
  }
  row.ms = Date.now() - started;
  return row;
}

/**
 * A copy of the bench's build and of the C#'s data with one number scaled (`module.js:PATH*k`: the data file whose `source` is src/<module>
 * and whose `tables` hold PATH): `scratch/cs-perturbed/bin`, beside `scratch/cs-perturbed/Assets/Hacs/Sim/Data`, which SimFiles finds first.
 */
function perturbedBench(spec, scratch) {
  const [, file, path, factor] = spec.match(/^([\w/.-]+\.js):([\w.$]+)\*([-\d.e]+)$/) ?? [];
  if (!file) throw new Error(`--perturb ${spec}: expected module.js:TABLE.key.key*factor`);
  const root = join(scratch, 'cs-perturbed');
  rmSync(root, { recursive: true, force: true });
  cpSync(BENCH_BIN, join(root, 'bin'), { recursive: true });
  const data = join(root, 'Assets', 'Hacs', 'Sim', 'Data');
  cpSync(DATA, data, { recursive: true });
  const keys = path.split('.');
  const hits = [];
  for (const name of readdirSync(data).filter((one) => one.endsWith('.json'))) {
    const text = readFileSync(join(data, name), 'utf8');
    const json = JSON.parse(text);
    if (json.source !== `src/${file}`) continue;
    let holder = json.tables;
    for (const key of keys.slice(0, -1)) holder = holder?.[key];
    if (typeof holder?.[keys.at(-1)] !== 'number') continue;
    holder[keys.at(-1)] *= Number(factor);
    writeFileSync(join(data, name), `${JSON.stringify(json, null, 1)}\n`);
    hits.push(name);
  }
  if (hits.length !== 1) throw new Error(`--perturb ${spec}: ${hits.length} data files hold it (${hits.join(', ') || 'none'}); one must`);
  return { benchDir: join(root, 'bin'), file: hits[0] };
}

// ---- Many runs --------------------------------------------------------------------------------------------------------------------------

/** The rows file: { schema, side, seeds, perturb, fights, rows }. */
export function readRows(file) {
  const rows = JSON.parse(readFileSync(file, 'utf8'));
  if (rows.schema !== SCHEMA) throw new Error(`battles: ${file} is not a ${SCHEMA} file`);
  return rows;
}

function writeRows(file, head, rows) {
  const order = new Map(head.fights.map((fight, index) => [fight, index]));
  const sorted = [...rows].sort((a, b) => order.get(a.fight) - order.get(b.fight) || a.seed - b.seed);
  writeFileSync(file, `${JSON.stringify({ ...head, rows: sorted }, null, 1)}\n`);
}

async function side() {
  const which = argument('--side');
  if (which !== 'js' && which !== 'cs') throw new Error('battles: --side js|cs');
  const out = resolve(argument('--out') ?? join(tmpdir(), `hacs-battles-${which}.json`));
  const seeds = seedsOf(argument('--seeds', '1-8'));
  const all = await fightsOf();
  const only = argument('--only')?.split(',') ?? null;
  for (const fight of only ?? []) if (!all.includes(fight)) throw new Error(`battles: no fight ${fight} (scenario:<key>, battle:<key>)`);
  const fights = only ? all.filter((fight) => only.includes(fight)) : all;
  const workers = Number(argument('--workers', 3));
  const spec = argument('--perturb', null);
  const scratch = resolve(argument('--scratch') ?? join(tmpdir(), 'hacs-battles'));
  mkdirSync(scratch, { recursive: true });
  let benchDir = BENCH_BIN;
  let perturbedFile = null;
  if (which === 'cs') {
    if (!process.argv.includes('--no-build')) execFileSync(dotnet(), ['build', '-c', 'Release', BENCH], { stdio: ['ignore', 'ignore', 'inherit'] });
    if (spec) ({ benchDir, file: perturbedFile } = perturbedBench(spec, scratch));
  }
  const head = { schema: SCHEMA, side: which, seeds, steps: STEPS, perturb: spec, perturbedFile, fights, source: `unity/Tools~/oracle2/battles.mjs --side ${which}` };
  const kept = process.argv.includes('--resume') && existsSync(out) ? readRows(out).rows.filter((row) => fights.includes(row.fight) && seeds.includes(row.seed)) : [];
  const done = new Set(kept.map((row) => `${row.fight}@${row.seed}`));
  const jobs = fights.flatMap((fight) => seeds.map((seed) => ({ fight, seed }))).filter(({ fight, seed }) => !done.has(`${fight}@${seed}`));
  const rows = [...kept];
  const started = Date.now();
  let next = 0;
  const oneJob = async ({ fight, seed }) => {
    if (which === 'cs') return oneCs(fight, seed, scratch, benchDir);
    const { error, stdout } = await run(process.execPath, [SELF, '--one', '--fight', fight, '--seed', String(seed), ...(spec ? ['--perturb', spec] : [])]);
    const line = stdout.trim().split(/\r?\n/).pop();
    if (line?.startsWith('{')) return JSON.parse(line);
    return { fight, seed, side: 'js', outcome: 'not run', stop: String(error?.message ?? 'no row').split('\n')[0], steps: STEPS, down: null, curve: [], ran: 0 };
  };
  await Promise.all(Array.from({ length: Math.min(workers, jobs.length) }, async () => {
    while (next < jobs.length) {
      const job = jobs[next];
      next += 1;
      const row = await oneJob(job);
      rows.push(row);
      writeRows(out, head, rows);
      const told = row.outcome === 'ends' ? `winner ${row.winner ?? 'none'} at step ${row.ran}, down ${row.down.join('/')}` : `${row.outcome}: ${row.stop}`;
      process.stderr.write(`battles ${which}: ${job.fight}@${job.seed}: ${told} (${(row.ms / 1000).toFixed(1)} s; ${rows.length - kept.length}/${jobs.length}, ${((Date.now() - started) / 1000).toFixed(0)} s)\n`);
    }
  }));
  writeRows(out, head, rows);
  const ends = rows.filter((row) => row.outcome === 'ends').length;
  console.log(`battles ${which}: ${rows.length} runs (${fights.length} fights x seeds ${seeds[0]}-${seeds.at(-1)}), ${ends} to their end, ${rows.length - ends} not; ${((Date.now() - started) / 1000).toFixed(0)} s on ${workers} workers; ${relative(process.cwd(), out)}`);
}

// ---- B10-OUTCOMES.json -------------------------------------------------------------------------------------------------------------

async function outcomes() {
  const { exitCodeOf, judgeBattles, reportLines } = await import('./battlejudge.mjs');
  const js = readRows(resolve(argument('--js')));
  const cs = readRows(resolve(argument('--cs')));
  const report = judgeBattles(js, cs, { perms: Number(argument('--perms', 9999)), seed: argument('--seed', 'oracle2-battles') });
  const lines = reportLines(report);
  console.log(lines.join('\n'));
  const file = {
    version: 3,
    source: 'unity/Tools~/oracle2/battles.mjs --outcomes (O2-3, D47): each battle over seeds in the JS (reference) and the C# (candidate), '
      + 'judged in mode other by battlejudge.mjs; down = men not up [red, blue]; curve every 600 steps; ran = steps to the verdict (1800 where no side won)',
    first: report.first,
    verdict: report.verdict,
    judge: {
      alpha: report.alpha,
      perms: report.perms,
      seed: report.seed,
      fightsJudged: report.fightsJudged,
      notJudged: report.notJudged,
      fightsNotJudged: report.fightsNotJudged,
      runsLeftOut: report.runsLeftOut,
      tests: report.tests,
      judged: report.judged,
      testsNoSpread: report.testsNoSpread,
      moved: report.moved,
      pooled: report.pooled,
      null99: report.null99,
    },
    fights: report.fights.map(({ fight, ref, cand, tests, notJudged }) => ({ fight, notJudged, js: ref, cs: cand, tests })),
    js: { seeds: js.seeds, perturb: js.perturb, rows: js.rows },
    cs: { seeds: cs.seeds, perturb: cs.perturb, rows: cs.rows },
  };
  mkdirSync(dirname(OUTCOMES), { recursive: true });
  writeFileSync(OUTCOMES, `${JSON.stringify(file, null, 1)}\n`);
  console.log(`\nbattles: ${relative(REPO, OUTCOMES)} written`);
  process.exitCode = exitCodeOf(report.verdict);
}

async function main() {
  if (process.argv.includes('--one')) {
    const row = await oneJs(argument('--fight'), Number(argument('--seed')), argument('--perturb', null));
    console.log(JSON.stringify(row));
    return;
  }
  if (process.argv.includes('--outcomes')) {
    await outcomes();
    return;
  }
  await side();
}

if (process.argv[1] && resolve(process.argv[1]) === SELF) await main();
