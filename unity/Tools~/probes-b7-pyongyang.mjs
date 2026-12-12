// Slice B7: Battle Mode's Pyongyang (scenarios.js:2510) from C#'s own world 0, its fixture and its runs. Node 22. Each fight is recorded by ORC's
// recorder (unity/Tools~/live/orc.mjs: probe/corpus.mjs scenario:pyongyang at a seed, think then step at 1/60 s to a side's win or 1800 steps)
// in a process of its own, as unity/Tools~/probes-b10-whole.mjs records a level's row.
//
//   node unity/Tools~/probes-b7-pyongyang.mjs            writes unity/Assets/Hacs/Sim/Tests/Probes~/b7-pyongyang/<fight>/ for the fight at
//        seed 1 (B10's row) and at seed 3 (test/groundplan.test.js:94's scenarioWorld('pyongyang', 3)): its createWorld call
//        (world0/args-0.json, argsrec-0.json, lie-0.json) and its dense index (index.json: every step's two worldHashes and the verdict, to its
//        end), which Tests/Places/PyongyangRunTests.cs and PyongyangPortedTests.cs read
//   node unity/Tools~/probes-b7-pyongyang.mjs --check    records again into a temporary folder; exit 1 unless byte for byte the same
//   node unity/Tools~/probes-b7-pyongyang.mjs --runs [--seeds 1,2,...] [--scratch DIR] [--keep] [--no-build]
//        each seed (default 1 to 8) recorded whole by the JS (its createWorld call, step 1's records, every step's hashes, to its end) into a
//        scratch folder, then run by the C# from its own world 0 (PyongyangRunTests.Rows: BattleWhole.Run with the places' Tables, as B10's
//        table runs a row: world 0 against step 1's think.json, the steps equal, to a win or 1800 steps or the first stop); the rows printed
//        as a table with the JS's own end beside each (its winner, the step it ended at).
// The index is cut to what the test reads: the dense lines' step, hash, over, verdict and winner (the events and kinds are the recorder's).

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b7-pyongyang');
const ORC = join(HERE, 'live', 'orc.mjs');
const TESTS = join(ROOT, 'unity', 'dotnet-sim');
const FIGHT = 'corpus-scenario-pyongyang';
/** probe/corpus.mjs BATTLE_STEPS (B10's CORPUS_STEPS): a level runs to a side's win or this many steps. */
const STEPS = 1800;
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};
const fightAt = (seed) => (seed === 1 ? FIGHT : `${FIGHT}@${seed}`);
/** The seeds the committed fixture holds: 1 (B10's row; wings.test.js:157 scenarioWorld('pyongyang', 1)) and 3 (groundplan.test.js:94). */
const FIXTURE_SEEDS = [1, 3];

function dotnet() {
  const candidates = [process.env.DOTNET, 'C:/Program Files/dotnet/dotnet.exe', 'dotnet'].filter(Boolean);
  return candidates.find((path) => path === 'dotnet' || existsSync(path));
}

/** The fight recorded whole into `dir/<fight>`: its createWorld call, step 1's records, every step's hashes to its end (orc.mjs stops at a win). */
function record(fight, dir) {
  execFileSync(process.execPath, [ORC, '--fight', fight, '--steps', `1,${STEPS}`, '--dense-record', '--every', '100000', '--out', dir, '--json'], { stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 1 << 26 });
}

/** The committed fixture, from a whole recording in `made`, into `out`. */
function writeFixture(fight, made, out) {
  const index = JSON.parse(readFileSync(join(made, 'index.json'), 'utf8'));
  const calls = readdirSync(join(made, 'world0')).filter((name) => /^world0-\d+\.json$/.test(name)).length;
  if (calls !== 1) throw new Error(`probes-b7-pyongyang: ${fight} made ${calls} worlds; the fight makes one`);
  mkdirSync(join(out, 'world0'), { recursive: true });
  for (const name of ['args-0.json', 'argsrec-0.json', 'lie-0.json']) writeFileSync(join(out, 'world0', name), readFileSync(join(made, 'world0', name)));
  const cut = {
    version: index.version,
    source: `unity/Tools~/probes-b7-pyongyang.mjs: ${fight} (unity/Tools~/live/orc.mjs, its dense recording)`,
    fight: index.fight,
    driver: index.driver,
    dt: index.dt,
    dense: index.dense.map(({ step, hash, over, verdict, winner }) => ({ step, hash, over, verdict, winner })),
  };
  writeFileSync(join(out, 'index.json'), `{\n${Object.entries(cut).filter(([key]) => key !== 'dense').map(([key, value]) => ` ${JSON.stringify(key)}: ${JSON.stringify(value)}`).join(',\n')},\n "dense": [\n${cut.dense.map((line) => `  ${JSON.stringify(line)}`).join(',\n')}\n ]\n}\n`);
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

function fixture(check) {
  const scratch = mkdtempSync(join(tmpdir(), 'probes-b7-'));
  try {
    const out = check ? join(scratch, 'out') : OUT;
    for (const seed of FIXTURE_SEEDS) {
      const fight = fightAt(seed);
      record(fight, scratch);
      writeFixture(fight, join(scratch, fight), join(out, fight));
    }
    if (!check) {
      console.log(`probes-b7-pyongyang: ${relative(ROOT, OUT)} written (${FIXTURE_SEEDS.map(fightAt).join(', ')})`);
      return 0;
    }
    const want = files(OUT);
    const made = files(out);
    let differs = JSON.stringify(want) !== JSON.stringify(made) ? `the files: ${want.join(' ')} against ${made.join(' ')}` : null;
    for (const name of made) if (!differs && lf(readFileSync(join(out, name), 'utf8')) !== lf(readFileSync(join(OUT, name), 'utf8'))) differs = name;
    console.log(differs ? `probes-b7-pyongyang --check: ${differs} differs` : 'probes-b7-pyongyang --check: the same');
    return differs ? 1 : 0;
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}

/** The JS's own end in a whole recording: the step it ended at, its winner ('none' for none). */
function jsEnd(made) {
  const index = JSON.parse(readFileSync(join(made, 'index.json'), 'utf8'));
  const last = index.dense[index.dense.length - 1];
  return { steps: index.dense.length, seconds: index.dense.length * index.dt, winner: last.winner ?? 'none' };
}

function runs() {
  const seeds = (argument('--seeds') ?? '1,2,3,4,5,6,7,8').split(',').map(Number);
  const scratch = argument('--scratch') ?? mkdtempSync(join(tmpdir(), 'probes-b7-runs-'));
  mkdirSync(scratch, { recursive: true });
  const ends = new Map();
  for (const seed of seeds) {
    const fight = fightAt(seed);
    const started = Date.now();
    record(fight, scratch);
    ends.set(fight, jsEnd(join(scratch, fight)));
    console.error(`probes-b7-pyongyang: ${fight} recorded (${((Date.now() - started) / 1000).toFixed(1)} s)`);
  }
  if (!process.argv.includes('--no-build')) execFileSync(dotnet(), ['build', TESTS], { stdio: ['ignore', 'ignore', 'inherit'] });
  execFileSync(dotnet(), ['test', TESTS, '--no-build', '--filter', 'FullyQualifiedName~PyongyangRunTests.Rows'], { stdio: ['ignore', 'ignore', 'inherit'], env: { ...process.env, B7_FIGHTS: scratch } });
  const rows = readFileSync(join(scratch, 'results.jsonl'), 'utf8').split('\n').filter(Boolean).map((line) => JSON.parse(line));
  const lines = ['| Fight | Men | C#: outcome | world 0 | steps equal | C#: winner, s | down red/blue | JS: winner, s | stop |', '|---|---:|---|---|---:|---|---|---|---|'];
  for (const row of rows) {
    const js = ends.get(row.fight);
    lines.push(`| ${row.fight} | ${row.men} | ${row.outcome} | ${row.world0 ?? 'equal'} | ${row.equal} | ${row.winner ?? 'none'}, ${row.seconds.toFixed(2)} | ${row.down ? row.down.join('/') : ''} | ${js ? `${js.winner}, ${js.seconds.toFixed(2)}` : ''} | ${row.stop ? `${row.stop} @ ${row.site}` : ''} |`);
  }
  const text = `${lines.join('\n')}\n`;
  writeFileSync(join(scratch, 'table.md'), text);
  console.log(text);
  if (!process.argv.includes('--keep')) for (const seed of seeds) rmSync(join(scratch, fightAt(seed)), { recursive: true, force: true });
  return 0;
}

process.exitCode = process.argv.includes('--runs') ? runs() : fixture(process.argv.includes('--check'));
