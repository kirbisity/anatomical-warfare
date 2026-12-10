// B10a (PLAN-b2 section 3): battles whole in C#, the table and the first whole-fight rows. Each fight is recorded by ORC's dense recorder
// (unity/Tools~/live/orc.mjs: a replay fight, or a census corpus fight that thinks then steps; `--steps 1,N --dense-record --every 100000`: its
// createWorld call in <fight>/world0/, every step's two worldHashes, the records of step 1 and step N alone, never the default spacing) in a
// process of its own, and the C# runs it from its own world 0 (the bench's `whole` mode, Tests/Orc/BattleWhole.cs: OrcFights.Made, then
// think and step to its end, a side's win or the steps asked, its hashes compared while they are the JS's). D47 (2026-12-09): a battle is
// judged by running to its end with no stop, a hash difference logged and not chased; a level at seeds 2 to 4 is `corpus-scenario-<key>@<seed>`.
//
//   node unity/Tools~/probes-b10-whole.mjs --table [--only a,b] [--scratch DIR] [--keep] [--no-build]
//        each fight of FIGHTS recorded into a scratch folder and run by the C#; unity/Docs~/lead/B10-TABLE.md written from the results: per
//        run its seed, men, the steps asked and run by the JS, the first hash not the JS's, world 0 against step 1's think.json, and "to its
//        end" (winner, steps, men down) or the first stop (the NotPorted text and its site); then the stops by how many runs each stops; and
//        unity/Docs~/lead/B10-OUTCOMES.json, each run's outcome (ORACLE-2's statistical judge). (--only: those run, the others kept.)
//   node unity/Tools~/probes-b10-whole.mjs              writes unity/Assets/Hacs/Sim/Tests/Probes~/b10-whole/<fight>/ for the rows: mounted
//        (exact), sarhu60 and each level the committed table shows running to its end at seed 1 (BattleWholeTests runs them)
//   node unity/Tools~/probes-b10-whole.mjs --check      writes them again into a temporary folder; exit 1 unless byte for byte the same
//   node unity/Tools~/probes-b10-whole.mjs --row F --steps N --out DIR [--exact]   one fight's row (what the modes above run per fight)
//
// A row, in <fight>/: `args-0.json`, `argsrec-0.json`, `lie-0.json` (a fight with a place): the fight's createWorld call; a battle's (D47)
// `run.json`: { version, source, fight, dt, steps (the most it runs), table }; an exact row's (as probes-a12-whole.mjs's) `hashes.json`:
// { version, source, fight, dt, steps, still, table, end: { over, verdict, winner } at the last step, hashes: per step [worldHash after the
// think, after the step] } and `last-after-end.json`, the last step's probe record at after:step:end. `still`: the men the driver's think
// leaves out (none here); `table`: the table duel's switch the fight runs with (orc.mjs's index).

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b10-whole');
const TABLE = join(ROOT, 'unity', 'Docs~', 'lead', 'B10-TABLE.md');
const OUTCOMES = join(ROOT, 'unity', 'Docs~', 'lead', 'B10-OUTCOMES.json');
const ORC = join(HERE, 'live', 'orc.mjs');
const BENCH = join(ROOT, 'unity', 'bench', 'Hacs.Sim.Bench.csproj');
const SELF = fileURLToPath(import.meta.url);
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/**
 * How many steps a scenario level and a corpus battle run, at most, to their end (probe/corpus.mjs BATTLE_STEPS and tools/oracle.js BATTLES'
 * 30 s: the driver's own length; a side's win ends a fight sooner). The custom 100 runs its driver's 600.
 */
const CORPUS_STEPS = 1800;
const CUSTOM_STEPS = 600;

/** The seeds each level runs at (PLAN-b2: "each scenario level at seeds 1 to 4"); seed 1 is the census' (its fight has no `@seed`). */
const SEEDS = [1, 2, 3, 4];

/** The scenario levels, in scenarios.js SCENARIOS's order (read from the source, not listed here). */
async function levels() {
  const { SCENARIOS } = await import('../../src/scenarios.js');
  return Object.keys(SCENARIOS);
}

/**
 * The table's fights, in its order: the replay battles (replay.mjs: mounted, sarhu60, custom500, each at its own length), the 33 scenario
 * levels (probe/corpus.mjs scenario:<key>, stepOut) at each of SEEDS, the oracle's large battles and the custom 100 (battle:sarhu600,
 * battle:wokou400, custom:100). `level`, `seed`: a level's. `whole`: the JS recorded to the end (every step's hashes, D47's first difference
 * logged); else its createWorld call and step 1 only (seeds 2 to 4: the C# runs on alone). pyongyang is in it and is not B10a's (parked).
 */
async function fights() {
  const keys = await levels();
  for (const key of keys) if (key.includes('-') || key.includes('@')) throw new Error(`probes-b10-whole: the level ${key} has a '-' or '@', which orc.mjs reads`);
  return [
    { fight: 'mounted', steps: 900, whole: true },
    { fight: 'sarhu60', steps: 1200, whole: true },
    { fight: 'custom500', steps: 600, whole: true },
    ...keys.flatMap((key) => SEEDS.map((seed) => ({ fight: `corpus-scenario-${key}${seed === 1 ? '' : `@${seed}`}`, level: key, seed, steps: CORPUS_STEPS, whole: seed === 1 }))),
    { fight: 'corpus-battle-sarhu600', steps: CORPUS_STEPS, whole: true },
    { fight: 'corpus-battle-wokou400', steps: CORPUS_STEPS, whole: true },
    { fight: 'corpus-custom-100', steps: CUSTOM_STEPS, whole: true },
  ];
}

/** A row that runs to its end with no stop (D47's goal): every step the JS's, or a hash differing on the way (`ends`). */
const ENDS = new Set(['whole', 'verdict', 'ends']);

/**
 * The rows always written: mounted (a duel of riders, held exact: every hash and its last record, D47 leaves the duels exact) and sarhu60
 * (a battle: to its end with no stop); each level the committed table shows running to its end at seed 1 joins sarhu60's kind.
 */
const EXACT = ['mounted'];
const ROWS = ['mounted', 'sarhu60'];

function dotnet() {
  const candidates = [process.env.DOTNET, 'C:/Program Files/dotnet/dotnet.exe', 'dotnet'].filter(Boolean);
  return candidates.find((path) => path === 'dotnet' || existsSync(path));
}

/**
 * One fight recorded densely into `dir` by orc.mjs in a process of its own: two records (step 1 and `steps`) and every step's hashes; or,
 * `whole` false, its createWorld call and step 1 alone.
 */
function record(fight, steps, dir, whole = true) {
  try {
    execFileSync(process.execPath, [ORC, '--fight', fight, '--steps', whole ? `1,${steps}` : '1', '--dense-record', '--every', '100000', '--out', dir, '--json'], { stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 1 << 26 });
  } catch (error) {
    // (the recorder's own error, its first line that names one, not the command line)
    const told = String(error.stderr ?? '').split(/\r?\n/).find((line) => /Error/.test(line)) ?? String(error.message).split('\n')[0];
    throw new Error(`the JS recorder: ${told.trim()}`);
  }
}

/** The C# from the fight's own world 0 to its end (a winner or `steps`) against its dense recording in `dir/<fight>` (the bench's `whole`): its JSON line. */
function csharp(dir, fight, steps) {
  const text = execFileSync(dotnet(), ['run', '--no-build', '-c', 'Release', '--project', BENCH, '--', 'whole', '--fight', join(dir, fight), '--until', String(steps)], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'], maxBuffer: 1 << 26 });
  const line = text.trim().split(/\r?\n/).pop();
  return JSON.parse(line);
}

const cell = (text) => String(text ?? '').replace(/\|/g, '\\|').replace(/\r?\n/g, ' ');

/** A row's end: its winner (none), the steps it ran, each side's men not up. */
const ending = (row) => `winner ${row.winner ?? 'none'} at step ${row.ran}, down ${row.down ? row.down.join('/') : '?'}`;

/** A result's column: to its end with no stop (and how), or what stopped it. */
function outcome(row) {
  const at = `step ${row.at}, ${row.half === 'think' ? 'the think' : 'the step'}`;
  switch (row.outcome) {
    case 'whole': return `to its end, every step the JS's: ${ending(row)}`;
    case 'verdict': return `to its end, every step equal, the verdict not: ${row.verdictDiffers}`;
    case 'ends': return `to its end: ${ending(row)}`;
    case 'differs': return `differs: ${at}`;
    case 'not made': return `world 0 not made: ${row.stopType}: ${row.stop} @ ${row.site}`;
    case 'stop': return `stops: ${at}: ${row.stop} @ ${row.site}`;
    case 'throws': return `throws: ${at}: ${row.stopType}: ${row.stop} @ ${row.site}`;
    default: return `not run: ${row.error ?? row.outcome}`;
  }
}

/** What a stop is grouped by in the summary: the NotPorted text (its site), another exception's type and text, or the differing half. */
function stopKey(row) {
  if (row.outcome === 'stop') return row.stop;
  if (row.outcome === 'throws' || row.outcome === 'not made') return `${row.outcome}: ${row.stopType}: ${row.stop}`;
  if (row.outcome === 'differs') return 'a hash differs (first differing step and half in the row)';
  return ENDS.has(row.outcome) ? null : `not run: ${row.error ?? row.outcome}`;
}

/** The first hash not the JS's (D47: logged, not chased): its step and half, none in the JS's steps, or not compared past step 1. */
function firstDifference(row) {
  if (row.differsAt) return `step ${row.differsAt} (${row.differsHalf})`;
  if (row.jsError) return `not compared past step 1: ${row.jsError}`;
  if (!ENDS.has(row.outcome) && row.outcome !== 'stop' && row.outcome !== 'throws') return '';
  return row.steps > 1 ? `none in ${row.equal}` : `none at step 1 (the JS recorded to 1)`;
}

/** B10-OUTCOMES.json: each run's outcome for ORACLE-2's statistical judge (mode `other`, O2-3), C#'s and, where the JS ran to its end, the JS's winner. */
function outcomes(rows) {
  const runs = rows.filter((row) => row.ran !== undefined).map((row) => ({
    fight: row.fight, level: row.level ?? null, seed: row.seed ?? 1, men: row.men, outcome: row.outcome, steps: row.asked, ran: row.ran, seconds: row.seconds,
    winner: row.winner ?? null, down: row.down, curve: row.curve, jsSteps: row.steps, jsWinner: row.jsWinner ?? null, stop: row.stop ?? null,
  }));
  return `${JSON.stringify({ version: 1, source: 'unity/Tools~/probes-b10-whole.mjs --table (B10a, D47): C# from its own world 0 to a winner or the steps asked; down = men not up [red, blue]; curve every 600 steps', runs }, null, 1)}\n`;
}

/** B10-TABLE.md from the rows (in FIGHTS' order), with its rows as JSON at the end (the row writer reads which fights are whole). */
function tableText(rows, command) {
  const md = [];
  md.push('# B10: each battle from C#\'s own world 0 to its end');
  md.push('');
  md.push(`Written by \`${command}\` (do not edit by hand). D47 (the owner, 2026-12-09): a battle is judged by running to its end in C# with no stop, `
    + 'every mechanism ported, its outcome judged by statistics (ORACLE-2 mode `other`); a hash difference whose cause is no stop, no missing field and no wrong code is '
    + 'logged here (the first differing step), not chased. Each fight recorded by ORC\'s dense recorder (`unity/Tools~/live/orc.mjs --fight F --steps 1,N --dense-record '
    + '--every 100000`: its createWorld call, every step\'s worldHash after the think and after the step; a level at seeds 2 to 4, `corpus-scenario-<key>@<seed>`, its call '
    + 'and step 1 only), then run by the C# from its own world 0 (`dotnet run -c Release --project unity/bench -- whole --fight DIR --until N`, Tests/Orc/BattleWhole.cs: '
    + 'OrcFights.Made from the recorded call and the fight\'s set-up, Think.ThinkAll then Stepping.Step at 1/60 s as probe/corpus.mjs stepOut, to a side\'s win '
    + '(boutWinner) or N steps; both hashes compared while they are the JS\'s). `Down`: each side\'s men not up at the end, red/blue (tools/oracle.js\'s battle count). '
    + '`World 0`: C#\'s world 0 against step 1\'s think.json as documents, exactly. Replay fights (mounted, sarhu60, custom500) at their own length; the levels '
    + `(probe/corpus.mjs scenario:<key>, scenarios.js scenarioWorld) at seeds ${SEEDS.join(', ')} and the oracle's battles (battle:<key>, the table duel as tools/oracle.js `
    + `BATTLES sets it) to ${CORPUS_STEPS} steps; the custom 100 to ${CUSTOM_STEPS}. Each run's outcome is in B10-OUTCOMES.json.`);
  md.push('');
  const ends = rows.filter((row) => ENDS.has(row.outcome));
  const exact = rows.filter((row) => row.outcome === 'whole' && row.steps === row.ran).length;
  const stopping = rows.filter((row) => row.outcome === 'stop' || row.outcome === 'throws' || row.outcome === 'not made').length;
  const unrun = rows.length - ends.length - stopping;
  md.push(`**${rows.length} runs: ${ends.length} to their end with no stop (${exact} of them every step the JS's), ${stopping} stopping${unrun ? `, ${unrun} not run` : ''}.**`);
  const byLevel = new Map();
  for (const row of rows) if (row.level) byLevel.set(row.level, [...(byLevel.get(row.level) ?? []), row]);
  const levelsEnding = [...byLevel.entries()].filter(([, runs]) => runs.every((row) => ENDS.has(row.outcome))).map(([level]) => level);
  const levelsNot = [...byLevel.entries()].filter(([, runs]) => !runs.every((row) => ENDS.has(row.outcome)))
    .map(([level, runs]) => `${level} (${runs.filter((row) => !ENDS.has(row.outcome)).map((row) => `seed ${row.seed}`).join(', ')})`);
  md.push('');
  md.push(`Levels to their end at every seed (${levelsEnding.length} of ${byLevel.size}): ${levelsEnding.join(', ') || 'none'}. Not (${levelsNot.length}): ${levelsNot.join('; ') || 'none'}.`);
  md.push('');
  md.push('| Fight | Seed | Men | Steps (asked / JS) | First hash not the JS\'s | World 0 | Result | C# ms |');
  md.push('|---|---:|---:|---:|---|---|---|---:|');
  for (const row of rows) {
    md.push(`| ${row.fight} | ${row.seed ?? ''} | ${row.men ?? ''} | ${row.asked} / ${row.steps ?? ''} | ${cell(firstDifference(row))} | ${cell(row.men === undefined || row.outcome === 'not made' ? '' : row.world0 ?? 'equal')} | ${cell(outcome(row))} | ${row.ms ?? ''} |`);
  }
  md.push('');
  md.push('## The stops, by how many runs each stops (the order to fix them in)');
  md.push('');
  const groups = new Map();
  for (const row of rows) {
    const key = stopKey(row);
    if (!key) continue;
    if (!groups.has(key)) groups.set(key, { key, site: row.site ?? '', fights: [] });
    groups.get(key).fights.push(row.fight);
  }
  md.push('| Fights | Stop | C# site (the first) | Which |');
  md.push('|---:|---|---|---|');
  for (const group of [...groups.values()].sort((a, b) => b.fights.length - a.fights.length)) {
    md.push(`| ${group.fights.length} | ${cell(group.key)} | ${cell(group.site)} | ${cell(group.fights.join(', '))} |`);
  }
  md.push('');
  // (the rows whole, so a run of some fights (--only) keeps the others' as they were; `--` escaped, as a comment may not hold it)
  md.push(`<!-- b10-table ${JSON.stringify(rows).replace(/--/g, '-\\u002d')} -->`);
  md.push('');
  return md.join('\n');
}

/** The committed table's rows (its JSON comment), or none. */
function tableRows() {
  if (!existsSync(TABLE)) return [];
  const match = /<!-- b10-table (.*) -->/.exec(readFileSync(TABLE, 'utf8'));
  return match ? JSON.parse(match[1]) : [];
}

function build() {
  execFileSync(dotnet(), ['build', '-c', 'Release', BENCH], { stdio: ['ignore', 'ignore', 'inherit'] });
}

/** --table: each fight recorded and run; the table written. */
async function table() {
  const all = await fights();
  const only = argument('--only') ? argument('--only').split(',') : null;
  const scratch = argument('--scratch') ?? mkdtempSync(join(tmpdir(), 'probes-b10-table-'));
  mkdirSync(scratch, { recursive: true });
  if (!process.argv.includes('--no-build')) build();
  const kept = new Map(tableRows().map((row) => [row.fight, row]));
  const rows = [];
  for (const { fight, level, seed, steps, whole } of all) {
    if (only && !only.includes(fight)) {
      rows.push(kept.get(fight) ?? { fight, level, seed, asked: steps, outcome: undefined, error: 'not run yet' });
      continue;
    }
    const started = Date.now();
    let row;
    try {
      // (a JS recorder that cannot record the whole run, a world holding what it cannot write: the call and step 1, and the C# alone after)
      let jsError;
      try {
        record(fight, steps, scratch, whole);
      } catch (error) {
        if (!whole) throw error;
        jsError = String(error.message ?? error).split('\n')[0];
        rmSync(join(scratch, fight), { recursive: true, force: true });
        record(fight, steps, scratch, false);
      }
      row = { ...csharp(scratch, fight, steps), level, seed, asked: steps, ...(jsError ? { jsError } : {}) };
    } catch (error) {
      row = { fight, level, seed, asked: steps, outcome: 'not run', error: String(error.message ?? error).split('\n')[0] };
    }
    if (!process.argv.includes('--keep')) rmSync(join(scratch, fight), { recursive: true, force: true });
    rows.push(row);
    console.error(`probes-b10-whole: ${fight}: ${outcome(row)} (${((Date.now() - started) / 1000).toFixed(1)} s)`);
  }
  const command = `node unity/Tools~/probes-b10-whole.mjs ${process.argv.slice(2).filter((arg, at, list) => arg !== '--keep' && arg !== '--no-build' && arg !== '--scratch' && list[at - 1] !== '--scratch').join(' ')}`.trim();
  mkdirSync(dirname(TABLE), { recursive: true });
  writeFileSync(TABLE, tableText(rows, command));
  writeFileSync(OUTCOMES, outcomes(rows));
  console.log(`probes-b10-whole: ${relative(ROOT, TABLE)} and ${relative(ROOT, OUTCOMES)} written (${rows.filter((row) => ENDS.has(row.outcome)).length} of ${rows.length} to their end with no stop)`);
}

/**
 * The rows: mounted (exact), sarhu60, and each level the committed table shows running to its end with no stop at seed 1 (D47: a battle's
 * row runs to its end with no stop; seeds 2 to 4 are the table's, a gate's time kept to one seed). (The large battles, custom500, sarhu600,
 * wokou400 and the custom 100, stay in the table only.)
 */
async function rowList() {
  const asked = new Map((await fights()).map(({ fight, steps }) => [fight, steps]));
  const ending = tableRows().filter((row) => ENDS.has(row.outcome) && row.level && (row.seed ?? 1) === 1).map((row) => row.fight);
  return [...new Set([...ROWS, ...ending])].map((fight) => ({ fight, steps: asked.get(fight), exact: EXACT.includes(fight) }));
}

/**
 * A battle's row (D47): its createWorld call, recorded in a process of its own (orc.mjs, step 1 alone), and `run.json`: { version, source,
 * fight, dt, steps (the most it runs: to a winner or these), table }.
 */
function writeEndRow(fight, steps, dir) {
  const scratch = mkdtempSync(join(tmpdir(), 'probes-b10-whole-'));
  try {
    record(fight, 1, scratch, false);
    const made = join(scratch, fight);
    const index = JSON.parse(readFileSync(join(made, 'index.json'), 'utf8'));
    const out = join(dir, fight);
    mkdirSync(out, { recursive: true });
    const calls = readdirSync(join(made, 'world0')).filter((name) => /^world0-\d+\.json$/.test(name)).length;
    if (calls !== 1) throw new Error(`probes-b10-whole: ${fight} made ${calls} worlds; the rows make one`);
    for (const name of ['args-0.json', 'argsrec-0.json', 'lie-0.json']) {
      if (existsSync(join(made, 'world0', name))) writeFileSync(join(out, name), readFileSync(join(made, 'world0', name)));
    }
    const head = { version: 1, source: `unity/Tools~/probes-b10-whole.mjs: ${fight} (unity/Tools~/live/orc.mjs, its createWorld call)`, fight, dt: index.dt, steps, table: Boolean(index.table) };
    writeFileSync(join(out, 'run.json'), `${JSON.stringify(head, null, 1)}\n`);
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}

/**
 * One fight's exact row: scouted densely (no file) to `steps` or its end, then recorded densely in a process of its own with its last step's
 * record alone, the fixture cut from that into `dir/<fight>`.
 */
function writeRow(fight, steps, dir) {
  const scratch = mkdtempSync(join(tmpdir(), 'probes-b10-whole-'));
  try {
    // (the scout: the JS's last step, which a fight that ends sooner than `steps` stops at)
    const scout = JSON.parse(execFileSync(process.execPath, [ORC, '--scout', '--dense', '--fight', fight, '--until', String(steps)], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'], maxBuffer: 1 << 28 }));
    const last = scout.dense.length;
    const result = JSON.parse(execFileSync(process.execPath, [ORC, '--fight', fight, '--steps', String(last), '--dense-record', '--every', '100000', '--out', scratch, '--json'], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'], maxBuffer: 1 << 26 }));
    const made = join(scratch, fight);
    const index = JSON.parse(readFileSync(join(made, 'index.json'), 'utf8'));
    const lines = index.dense;
    if (lines.length !== last || result.length !== last) throw new Error(`probes-b10-whole: ${fight} ran ${result.length} steps, its scout ${last}, its index has ${lines.length}`);
    if (JSON.stringify(lines.map((line) => line.hash)) !== JSON.stringify(scout.dense.map((line) => line.hash))) throw new Error(`probes-b10-whole: ${fight}: the recording's hashes are not its scout's`);
    const [entry] = index.steps;
    if (!entry || entry.step !== last || !entry.after) throw new Error(`probes-b10-whole: ${fight}: no record of its last step ${last}`);
    const out = join(dir, fight);
    mkdirSync(out, { recursive: true });
    const calls = readdirSync(join(made, 'world0')).filter((name) => /^world0-\d+\.json$/.test(name)).length;
    if (calls !== 1) throw new Error(`probes-b10-whole: ${fight} made ${calls} worlds; the rows make one`);
    for (const name of ['args-0.json', 'argsrec-0.json', 'lie-0.json']) {
      if (existsSync(join(made, 'world0', name))) writeFileSync(join(out, name), readFileSync(join(made, 'world0', name)));
    }
    const end = lines[lines.length - 1];
    const head = {
      version: 1,
      source: `unity/Tools~/probes-b10-whole.mjs: ${fight} (unity/Tools~/live/orc.mjs, its dense recording)`,
      fight,
      dt: index.dt,
      steps: lines.length,
      still: [],
      table: Boolean(index.table),
      end: { over: end.over, verdict: end.verdict, winner: end.winner },
    };
    const text = JSON.stringify(head, null, 1);
    writeFileSync(join(out, 'hashes.json'), `${text.slice(0, -2)},\n "hashes": [\n${lines.map((line) => `  ${JSON.stringify(line.hash)}`).join(',\n')}\n ]\n}\n`);
    writeFileSync(join(out, 'last-after-end.json'), readFileSync(join(made, entry.after)));
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}

/** Every file under `dir`, relative, sorted. */
function files(dir, under = dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? files(path, under) : [relative(under, path).replace(/\\/g, '/')];
  }).sort();
}

const lf = (text) => text.replace(/\r\n/g, '\n');

async function main() {
  const row = argument('--row');
  if (row) {
    (process.argv.includes('--exact') ? writeRow : writeEndRow)(row, Number(argument('--steps')), argument('--out'));
    return;
  }
  if (process.argv.includes('--table')) {
    await table();
    return;
  }
  const made = mkdtempSync(join(tmpdir(), 'probes-b10-whole-'));
  for (const { fight, steps, exact } of await rowList()) {
    if (!steps) throw new Error(`probes-b10-whole: ${fight} is not a fight of the table`);
    execFileSync(process.execPath, [SELF, '--row', fight, '--steps', String(steps), '--out', made, ...(exact ? ['--exact'] : [])], { stdio: 'inherit' });
  }
  if (process.argv.includes('--check')) {
    try {
      const want = files(made);
      const have = files(OUT);
      let same = JSON.stringify(want) === JSON.stringify(have);
      if (!same) console.error(`probes-b10-whole --check: the files differ: made ${want.join(', ')}; committed ${have.join(', ')}`);
      for (const file of want) {
        if (!have.includes(file)) continue;
        if (lf(readFileSync(join(made, file), 'utf8')) !== lf(readFileSync(join(OUT, file), 'utf8'))) {
          console.error(`probes-b10-whole --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'probes-b10-whole: up to date' : 'probes-b10-whole: OUT OF DATE (run node unity/Tools~/probes-b10-whole.mjs)');
      process.exitCode = same ? 0 : 1;
    } finally {
      rmSync(made, { recursive: true, force: true });
    }
    return;
  }
  rmSync(OUT, { recursive: true, force: true });
  renameSync(made, OUT);
  console.log(`probes-b10-whole: ${files(OUT).length} files in ${relative(ROOT, OUT)}`);
}

await main();
