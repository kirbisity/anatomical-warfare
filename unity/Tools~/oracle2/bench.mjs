// ORACLE-2 (slice O2-3, part B): the bench (PLAN-b2 section 4, C). Mechanisms answered by prescribed input, one at a time: each probe
// (bench/c*.mjs) sets its input on a world of its own making and writes numbers. It takes no shared random stream (only the world's own,
// seeded), so the port must give the same numbers, number for number (Tests/Oracle/OracleBench.cs runs every cell in the C# from the same
// createWorld call and compares), and RACE 2 later a band around them (the band is the owner's).
//
// The matrix proves each probe: every number of the named tables (MATRIX_TABLES) scaled by 0.95, one at a time, in a fresh process, and
// every cell run again; a probe is counted only if some constant moves it (a cell's out not the base's), and a constant no probe sees is
// listed by name. (A number a module copied out at its load is out of the perturbation's reach and shows as unseen: tools/oracle.js
// --perturb's own limit.)
//
//   node unity/Tools~/oracle2/bench.mjs                  every probe's cells in the JS, written to unity/oracle2/bench/: index.json (per
//                                                        cell its probe, its input, its createWorld call's arguments and record file, and
//                                                        its numbers `out`) and the record files (<probe>/argsrec-<n>.json)
//   node unity/Tools~/oracle2/bench.mjs --check          the cells again, in order and in reverse order (a cell is its own: no state
//                                                        carried from one to the next); exit 1 unless both are the committed bytes
//   node unity/Tools~/oracle2/bench.mjs --matrix [--workers 3] [--only C1,C4]
//                                                        the matrix; writes unity/oracle2/BENCH.md and unity/oracle2/bench-matrix.json
//   node unity/Tools~/oracle2/bench.mjs --run [--perturb 'module.js:TABLE.key*k'] [--reverse] [--only C1] [--record]   (a child: the
//                                                        cells' outs, and with --record their createWorld calls, as JSON on stdout)
// The C#'s run: `dotnet run -c Release --project unity/dotnet-sim/oracle -- --bench` (OracleBench.Cli: every cell made and driven again,
// its out against the JS's, exit 1 on any difference), and the test OracleBenchTests.EveryCellIsTheJs.

import { execFile } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const SELF = fileURLToPath(import.meta.url);
const HERE = dirname(SELF);
const REPO = resolve(HERE, '..', '..', '..');
const OUT = join(REPO, 'unity', 'oracle2', 'bench');
const BENCH_MD = join(REPO, 'unity', 'oracle2', 'BENCH.md');
const MATRIX_JSON = join(REPO, 'unity', 'oracle2', 'bench-matrix.json');
export const FACTOR = 0.95;

/** The probes, in order (PLAN-b2 section 4's C1 to C10; those not yet built are named in BENCH.md). */
export const PROBE_FILES = ['c1-point.mjs', 'c3-blunt.mjs', 'c4-drop.mjs', 'c7-kick.mjs'];
const NOT_BUILT = [
  ['C2', 'an edge against armour (EDGE_PROOF: a staged cut, the measured energy)'],
  ['C5', 'the rise (WORLD.rise: prone and supine, stamina, a leg hurt, bare and plate)'],
  ['C6', 'a blow on the helmet (WORLD.helmet: the glance, the helmet off)'],
  ['C8', 'a couched lance (the couched form, WEAPONS.lance: energy delivered, unhorsed, broken)'],
  ['C9', 'a shot at range (BALLISTICS: energy at range, drop, through or stopped)'],
  ['C10', "the staff smash (WEAPONS.staff: the oracle's 64 jobs' set-up)"],
];

/**
 * The named tables (PLAN-b2 section 4's matrix): `module.js:PATH`, every number under it a constant. WORLD.terrain.fall and
 * WORLD.strikerRecoil, WORLD.restitution are the landing's and the rebound's own numbers (C4's and C7's), beside the plan's list.
 */
export const MATRIX_TABLES = [
  'weapons.js:PUNCTURE',
  'weapons.js:EDGE_PROOF',
  'physics/blunt.js:BLUNT',
  'physics/config.js:WORLD.impact',
  'physics/config.js:WORLD.terrain.fall',
  'physics/config.js:WORLD.helmet',
  'physics/config.js:WORLD.rise',
  'physics/config.js:WORLD.strikerRecoil',
  'physics/config.js:WORLD.restitution',
  'physics/config.js:WORLD.mount.coupling',
  'weapons.js:WEAPONS.lance',
  'physics/ballistics.js:BALLISTICS',
  'weapons.js:WEAPONS.staff',
];

const argument = (name, fallback) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : fallback;
};

async function probes(only = null) {
  const list = [];
  for (const file of PROBE_FILES) {
    const { PROBE } = await import(pathToFileURL(join(HERE, 'bench', file)).href);
    if (!only || only.includes(PROBE.id)) list.push(PROBE);
  }
  return list;
}

/** Every number under a table, as `module.js:PATH.key...` (arrays by index), in the table's own order. */
export async function constantsOf(table) {
  const [file, path] = table.split(':');
  let holder = await import(pathToFileURL(join(REPO, 'src', file)).href);
  for (const key of path.split('.')) holder = holder?.[key];
  const out = [];
  const walk = (value, at) => {
    if (typeof value === 'number') out.push(`${file}:${at}`);
    else if (value && typeof value === 'object') for (const [key, inner] of Object.entries(value)) walk(inner, `${at}.${key}`);
  };
  walk(holder, path);
  return out;
}

// ---- A run (one process) ------------------------------------------------------------------------------------------------------------

async function runCells() {
  const { benchSource, perturb, world0Recorder } = await import('./bench/common.mjs');
  const spec = argument('--perturb', null);
  if (spec) await perturb(spec);
  const S = await benchSource();
  const record = process.argv.includes('--record') ? await world0Recorder() : null;
  const only = argument('--only', null)?.split(',') ?? null;
  const cells = [];
  for (const probe of await probes(only)) for (const cell of probe.cells()) cells.push({ probe, cell });
  if (process.argv.includes('--reverse')) cells.reverse();
  const results = [];
  for (const { probe, cell } of cells) {
    const { entries, options } = probe.world(S, cell);
    const made = record ? record(entries, options) : null;
    let out;
    try {
      out = probe.drive(S, cell, S.createWorld(entries, options));
    } catch (error) {
      out = { threw: String(error?.message ?? error).split('\n')[0] };
    }
    results.push({ id: cell.id, probe: probe.id, cell, ...(made ? { args: made.args, rec: made.rec } : {}), out });
  }
  if (process.argv.includes('--reverse')) results.reverse();
  process.stdout.write(`${JSON.stringify(results)}\n`);
}

const run = (args) => new Promise((resolveRun, reject) => {
  execFile(process.execPath, [SELF, '--run', ...args], { maxBuffer: 1 << 28, windowsHide: true }, (error, stdout, stderr) => {
    if (error) return reject(new Error(`bench --run ${args.join(' ')}: ${String(stderr).trim().split('\n').pop() ?? error.message}`));
    resolveRun(JSON.parse(String(stdout).trim().split('\n').pop()));
  });
});

// ---- The committed bench ------------------------------------------------------------------------------------------------------------

/** The files of the bench: index.json and the record files (each probe's distinct records, numbered in the cells' order). */
function benchFiles(results) {
  const files = new Map();
  const records = new Map();
  const cells = results.map(({ id, probe, cell, args, rec, out }) => {
    const mine = records.get(probe) ?? new Map();
    records.set(probe, mine);
    if (!mine.has(rec)) {
      const name = `${probe}/argsrec-${mine.size}.json`;
      mine.set(rec, name);
      files.set(name, `${rec}\n`);
    }
    return { id, probe, cell, args, rec: mine.get(rec), out };
  });
  const index = {
    version: 1,
    source: 'unity/Tools~/oracle2/bench.mjs (O2-3): each probe cell\'s prescribed input, its createWorld call (args, and rec: the record file of the objects among its arguments) and its numbers (out), from the JS at 515af919; Tests/Oracle/OracleBench.cs makes and drives each again in the C#',
    cells,
  };
  files.set('index.json', `${JSON.stringify(index, null, 1)}\n`);
  return files;
}

async function write(check) {
  const forward = await run(['--record']);
  const files = benchFiles(forward);
  if (!check) {
    rmSync(OUT, { recursive: true, force: true });
    for (const [name, text] of files) {
      mkdirSync(dirname(join(OUT, name)), { recursive: true });
      writeFileSync(join(OUT, name), text);
    }
    console.log(`bench: ${forward.length} cells of ${new Set(forward.map((one) => one.probe)).size} probes written to unity/oracle2/bench (${files.size} files)`);
    return;
  }
  const backward = benchFiles(await run(['--record', '--reverse']));
  const lf = (text) => text.replace(/\r\n/g, '\n');
  let same = true;
  for (const [name, text] of files) {
    const path = join(OUT, name);
    if (!existsSync(path) || lf(readFileSync(path, 'utf8')) !== text) {
      console.error(`bench --check: ${name} is not the committed bytes`);
      same = false;
    }
    if (backward.get(name) !== text) {
      console.error(`bench --check: ${name} differs when the cells are run in reverse order`);
      same = false;
    }
  }
  console.log(same ? `bench: up to date (${forward.length} cells, in order and in reverse)` : 'bench: OUT OF DATE (node unity/Tools~/oracle2/bench.mjs)');
  process.exitCode = same ? 0 : 1;
}

// ---- The matrix --------------------------------------------------------------------------------------------------------------------

async function matrix() {
  const only = argument('--only', null);
  const workers = Number(argument('--workers', 3));
  const extra = only ? ['--only', only] : [];
  const base = await run(extra);
  const baseOut = new Map(base.map((result) => [result.id, JSON.stringify(result.out)]));
  const probeIds = [...new Set(base.map((result) => result.probe))];
  const constants = [];
  for (const table of MATRIX_TABLES) for (const constant of await constantsOf(table)) constants.push({ table, constant });
  const rows = new Array(constants.length);
  let next = 0;
  const started = Date.now();
  await Promise.all(Array.from({ length: Math.min(workers, constants.length) }, async () => {
    while (next < constants.length) {
      const index = next;
      next += 1;
      const { table, constant } = constants[index];
      const spec = `${constant}*${FACTOR}`;
      let moved = {};
      let error = null;
      try {
        for (const result of await run(['--perturb', spec, ...extra])) if (JSON.stringify(result.out) !== baseOut.get(result.id)) moved[result.probe] = (moved[result.probe] ?? 0) + 1;
      } catch (failure) {
        error = String(failure.message).slice(0, 300);
        moved = {};
      }
      rows[index] = { table, constant, moved, error };
      if ((index + 1) % 10 === 0) process.stderr.write(`bench --matrix: ${index + 1}/${constants.length} constants, ${((Date.now() - started) / 1000).toFixed(0)} s\n`);
    }
  }));
  const cellsOf = Object.fromEntries(probeIds.map((id) => [id, base.filter((result) => result.probe === id).length]));
  const byProbe = Object.fromEntries(probeIds.map((id) => [id, rows.filter((row) => row.moved[id]).map((row) => row.constant)]));
  const unseen = rows.filter((row) => !Object.keys(row.moved).length && !row.error).map((row) => row.constant);
  const failed = rows.filter((row) => row.error);
  const counted = probeIds.filter((id) => byProbe[id].length);
  const dropped = probeIds.filter((id) => !byProbe[id].length);
  const json = { version: 1, source: 'unity/Tools~/oracle2/bench.mjs --matrix (O2-3)', factor: FACTOR, tables: MATRIX_TABLES, cells: cellsOf, constants: rows, byProbe, counted, dropped, unseen };
  if (!only) writeFileSync(MATRIX_JSON, `${JSON.stringify(json, null, 1)}\n`);
  const md = [];
  md.push('# ORACLE-2: the bench and its matrix (written by unity/Tools~/oracle2/bench.mjs --matrix; do not edit by hand)');
  md.push('');
  md.push(`The bench (PLAN-b2 section 4, C): each probe sets its input on a world of its own making, with no think and no shared random stream, and writes numbers; the C# makes and drives every cell again and must give the same numbers (Tests/Oracle/OracleBench.cs). The matrix: each of the ${rows.length} numbers of the named tables (${MATRIX_TABLES.join(', ')}) x${FACTOR}, one at a time, every cell run again in a fresh process; a cell moves when its numbers are not the base's. A probe counts only if the matrix moves it; a constant no probe sees is listed.`);
  md.push('');
  md.push(`**${counted.length} of ${probeIds.length} probes counted (moved by the matrix)${dropped.length ? `; dropped, moved by nothing: ${dropped.join(', ')}` : ''}. ${rows.length - unseen.length - failed.length} of ${rows.length} constants seen by a probe; ${unseen.length} seen by none${failed.length ? `; ${failed.length} not run (the perturbed source threw)` : ''}.**`);
  md.push('');
  md.push('| probe | cells | constants that move it |');
  md.push('|---|---:|---|');
  for (const id of probeIds) md.push(`| ${id} | ${cellsOf[id]} | ${byProbe[id].length}: ${byProbe[id].map((name) => name.replace(/^[^:]+:/, '')).join(', ') || '-'} |`);
  for (const [id, what] of NOT_BUILT) md.push(`| ${id} | - | not built yet: ${what} |`);
  md.push('');
  md.push('## Per constant: the probes it moves (cells moved)');
  md.push('');
  md.push('| constant | moves |');
  md.push('|---|---|');
  for (const row of rows) md.push(`| ${row.constant} | ${row.error ? `not run: ${row.error}` : Object.entries(row.moved).map(([id, count]) => `${id} (${count})`).join(', ') || '**none**'} |`);
  md.push('');
  md.push('## Constants no probe sees');
  md.push('');
  for (const table of MATRIX_TABLES) {
    const names = unseen.filter((name) => name.startsWith(`${table}.`) || name === table).map((name) => name.slice(table.length + 1) || name);
    if (names.length) md.push(`- ${table}: ${names.join(', ')}`);
  }
  md.push('');
  if (!only) writeFileSync(BENCH_MD, `${md.join('\n')}\n`);
  console.log(md.slice(0, 6 + probeIds.length + NOT_BUILT.length + 4).join('\n'));
  console.log(`bench --matrix: ${rows.length} constants in ${((Date.now() - started) / 1000).toFixed(0)} s on ${workers} workers${only ? ' (--only: nothing written)' : '; unity/oracle2/BENCH.md and bench-matrix.json written'}`);
}

async function main() {
  if (process.argv.includes('--run')) return runCells();
  if (process.argv.includes('--matrix')) return matrix();
  return write(process.argv.includes('--check'));
}

if (process.argv[1] && resolve(process.argv[1]) === SELF) await main();
