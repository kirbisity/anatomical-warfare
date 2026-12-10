// B10a (PLAN-b2 section 3): battles whole in C#, the table and the first whole-fight rows. Each fight is recorded by ORC's dense recorder
// (unity/Tools~/live/orc.mjs: a replay fight, or a census corpus fight that thinks then steps; `--steps 1,N --dense-record --every 100000`: its
// createWorld call in <fight>/world0/, every step's two worldHashes, the records of step 1 and step N alone, never the default spacing) in a
// process of its own, and the C# runs it from its own world 0 (the bench's `whole` mode, Tests/Orc/BattleWhole.cs: OrcFights.Made, then
// think and step against every step's two hashes, to the last or the first stop).
//
//   node unity/Tools~/probes-b10-whole.mjs --table [--only a,b] [--scratch DIR] [--keep] [--no-build]
//        each fight of FIGHTS recorded into a scratch folder and run by the C#; unity/Docs~/lead/B10-TABLE.md written from the results: per
//        fight its men, the steps asked, the steps the JS ran (a fight that ends sooner is cut there), the steps the C# ran equal, world 0
//        against step 1's think.json, and "whole", or the first stop (the NotPorted text and its site), or the first differing step and half;
//        then the stops by how many fights each stops. (--only: those fights run, the table's other rows kept as they were.)
//   node unity/Tools~/probes-b10-whole.mjs              writes unity/Assets/Hacs/Sim/Tests/Probes~/b10-whole/<fight>/ for the rows: sarhu60,
//        mounted and each level the committed table shows whole (BattleWholeTests runs them)
//   node unity/Tools~/probes-b10-whole.mjs --check      writes them again into a temporary folder; exit 1 unless byte for byte the same
//   node unity/Tools~/probes-b10-whole.mjs --row F --steps N --out DIR   one fight's row (what the modes above run per fight): scouted to N
//        or its end, then recorded with its last step's record alone, each in a process of its own
//
// A row, in <fight>/ (as probes-a12-whole.mjs's): `args-0.json`, `argsrec-0.json`, `lie-0.json` (a fight with a place): the fight's createWorld
// call; `hashes.json`: { version, source, fight, dt, steps, still, table, end: { over, verdict, winner } at the last step, hashes: per step
// [worldHash after the think, after the step] }; `last-after-end.json`: the last step's probe record at after:step:end. `still`: the men the
// driver's think leaves out (none, in every fight here); `table`: the table duel's switch the fight runs with (orc.mjs's index).

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b10-whole');
const TABLE = join(ROOT, 'unity', 'Docs~', 'lead', 'B10-TABLE.md');
const ORC = join(HERE, 'live', 'orc.mjs');
const BENCH = join(ROOT, 'unity', 'bench', 'Hacs.Sim.Bench.csproj');
const SELF = fileURLToPath(import.meta.url);
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/** How many steps of a scenario level, a corpus battle and the custom 100 the table asks for (30 s at 1/60 is the corpus's own length). */
const CORPUS_STEPS = 600;

/** The scenario levels, in scenarios.js SCENARIOS's order (read from the source, not listed here). */
async function levels() {
  const { SCENARIOS } = await import('../../src/scenarios.js');
  return Object.keys(SCENARIOS);
}

/**
 * The table's fights, in its order: the replay battles (replay.mjs: mounted, sarhu60, custom500, each at its own length), the 33 scenario
 * levels (probe/corpus.mjs scenario:<key>, stepOut), the oracle's large battles and the custom 100 (battle:sarhu600, battle:wokou400,
 * custom:100), each at CORPUS_STEPS. pyongyang is in it and is not B10a's to fix (parked).
 */
async function fights() {
  const keys = await levels();
  for (const key of keys) if (key.includes('-')) throw new Error(`probes-b10-whole: the level ${key} has a '-', which orc.mjs reads as ':'`);
  return [
    { fight: 'mounted', steps: 900 },
    { fight: 'sarhu60', steps: 1200 },
    { fight: 'custom500', steps: 600 },
    ...keys.map((key) => ({ fight: `corpus-scenario-${key}`, steps: CORPUS_STEPS })),
    { fight: 'corpus-battle-sarhu600', steps: CORPUS_STEPS },
    { fight: 'corpus-battle-wokou400', steps: CORPUS_STEPS },
    { fight: 'corpus-custom-100', steps: CORPUS_STEPS },
  ];
}

/** The rows always written (milestone b2's first whole battles); the table's whole fights join them. */
const ROWS = ['mounted', 'sarhu60'];

function dotnet() {
  const candidates = [process.env.DOTNET, 'C:/Program Files/dotnet/dotnet.exe', 'dotnet'].filter(Boolean);
  return candidates.find((path) => path === 'dotnet' || existsSync(path));
}

/** One fight recorded densely into `dir` by orc.mjs in a process of its own: two records (step 1 and `steps`) and every step's hashes. */
function record(fight, steps, dir) {
  try {
    execFileSync(process.execPath, [ORC, '--fight', fight, '--steps', `1,${steps}`, '--dense-record', '--every', '100000', '--out', dir, '--json'], { stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 1 << 26 });
  } catch (error) {
    // (the recorder's own error, its first line that names one, not the command line)
    const told = String(error.stderr ?? '').split(/\r?\n/).find((line) => /Error/.test(line)) ?? String(error.message).split('\n')[0];
    throw new Error(`the JS recorder: ${told.trim()}`);
  }
}

/** The C# from the fight's own world 0 against its dense recording in `dir/<fight>` (the bench's `whole`): its JSON line. */
function csharp(dir, fight) {
  const text = execFileSync(dotnet(), ['run', '--no-build', '-c', 'Release', '--project', BENCH, '--', 'whole', '--fight', join(dir, fight)], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'], maxBuffer: 1 << 26 });
  const line = text.trim().split(/\r?\n/).pop();
  return JSON.parse(line);
}

const cell = (text) => String(text ?? '').replace(/\|/g, '\\|').replace(/\r?\n/g, ' ');

/** A result's last column: whole, or what stopped it. */
function outcome(row) {
  const at = `step ${row.at}, ${row.half === 'think' ? 'the think' : 'the step'}`;
  switch (row.outcome) {
    case 'whole': return `whole (${row.verdict})`;
    case 'verdict': return `every step equal; the verdict differs: ${row.verdictDiffers}`;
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
  if (row.outcome === 'verdict') return 'the verdict differs';
  return row.outcome === 'whole' ? null : `not run: ${row.error ?? row.outcome}`;
}

/** B10-TABLE.md from the rows (in FIGHTS' order), with its rows as JSON at the end (the row writer reads which fights are whole). */
function tableText(rows, command) {
  const md = [];
  md.push('# B10: each battle from C#\'s own world 0, as far as it runs equal to the JS');
  md.push('');
  md.push(`Written by \`${command}\` (do not edit by hand). Each fight recorded by ORC's dense recorder (\`unity/Tools~/live/orc.mjs --fight F --steps 1,N --dense-record --every 100000\`: `
    + 'its createWorld call, every step\'s worldHash after the think and after the step, the records of step 1 and step N), then run by the C# from its own world 0 '
    + '(`dotnet run -c Release --project unity/bench -- whole --fight DIR`, Tests/Orc/BattleWhole.cs: OrcFights.Made from the recorded call and the fight\'s set-up, '
    + 'Think.ThinkAll then Stepping.Step at 1/60 s, both hashes compared every step; at the end world.over, world.verdict and boutWinner). No tolerance. '
    + '`Steps`: asked, then run by the JS (a fight whose side wins sooner ends there). `World 0`: C#\'s world 0 saved at Carried and compared with step 1\'s think.json '
    + 'as documents, exactly (no JS record is loaded into a C# world, so a record naming a table object the C# Tables do not hold stops no row; a createWorld call '
    + 'that names one is "world 0 not made"). Replay fights '
    + '(mounted, sarhu60, custom500) at their own length; the scenario levels (probe/corpus.mjs scenario:<key>, scenarios.js scenarioWorld seed 1), '
    + `the oracle's battles (battle:<key>, tools/simcases.js scaledBattle, the table duel as tools/oracle.js BATTLES sets it) and the custom 100 at ${CORPUS_STEPS}.`);
  md.push('');
  const whole = rows.filter((row) => row.outcome === 'whole').length;
  const stopping = rows.filter((row) => row.outcome === 'stop' || row.outcome === 'throws' || row.outcome === 'not made').length;
  const differing = rows.filter((row) => row.outcome === 'differs' || row.outcome === 'verdict').length;
  const unrun = rows.length - whole - stopping - differing;
  md.push(`**${rows.length} fights: ${whole} whole, ${stopping} stopping, ${differing} differing${unrun ? `, ${unrun} not run` : ''}.**`);
  md.push('');
  md.push('| Fight | Men | Steps (asked / JS) | Steps equal | World 0 | Result | C# ms |');
  md.push('|---|---:|---:|---:|---|---|---:|');
  for (const row of rows) {
    md.push(`| ${row.fight} | ${row.men ?? ''} | ${row.asked} / ${row.steps ?? ''} | ${row.equal ?? ''} | ${cell(row.men === undefined || row.outcome === 'not made' ? '' : row.world0 ?? 'equal')} | ${cell(outcome(row))} | ${row.ms ?? ''} |`);
  }
  md.push('');
  md.push('## The stops, by how many fights each stops (the order to fix them in)');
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
  for (const { fight, steps } of all) {
    if (only && !only.includes(fight)) {
      rows.push(kept.get(fight) ?? { fight, asked: steps, outcome: undefined, error: 'not run yet' });
      continue;
    }
    const started = Date.now();
    let row;
    try {
      record(fight, steps, scratch);
      row = { ...csharp(scratch, fight), asked: steps };
    } catch (error) {
      row = { fight, asked: steps, outcome: 'not run', error: String(error.message ?? error).split('\n')[0] };
    }
    if (!process.argv.includes('--keep')) rmSync(join(scratch, fight), { recursive: true, force: true });
    rows.push(row);
    console.error(`probes-b10-whole: ${fight}: ${outcome(row)} (${((Date.now() - started) / 1000).toFixed(1)} s)`);
  }
  const command = `node unity/Tools~/probes-b10-whole.mjs ${process.argv.slice(2).filter((arg, at, list) => arg !== '--keep' && arg !== '--no-build' && arg !== '--scratch' && list[at - 1] !== '--scratch').join(' ')}`.trim();
  mkdirSync(dirname(TABLE), { recursive: true });
  writeFileSync(TABLE, tableText(rows, command));
  console.log(`probes-b10-whole: ${relative(ROOT, TABLE)} written (${rows.filter((row) => row.outcome === 'whole').length} of ${rows.length} whole)`);
}

/**
 * The rows: sarhu60, mounted, and each level the committed table shows whole (at the steps it asked). (The large battles, custom500,
 * sarhu600, wokou400 and the custom 100, stay in the table only: a last record of hundreds of men is too big a fixture.)
 */
async function rowList() {
  const asked = new Map((await fights()).map(({ fight, steps }) => [fight, steps]));
  const whole = tableRows().filter((row) => row.outcome === 'whole' && row.fight.startsWith('corpus-scenario-')).map((row) => row.fight);
  return [...new Set([...ROWS, ...whole])].map((fight) => ({ fight, steps: asked.get(fight) }));
}

/**
 * One fight's row: scouted densely (no file) to `steps` or its end, then recorded densely in a process of its own with its last step's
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
    writeRow(row, Number(argument('--steps')), argument('--out'));
    return;
  }
  if (process.argv.includes('--table')) {
    await table();
    return;
  }
  const made = mkdtempSync(join(tmpdir(), 'probes-b10-whole-'));
  for (const { fight, steps } of await rowList()) {
    if (!steps) throw new Error(`probes-b10-whole: ${fight} is not a fight of the table`);
    execFileSync(process.execPath, [SELF, '--row', fight, '--steps', String(steps), '--out', made], { stdio: 'inherit' });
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
