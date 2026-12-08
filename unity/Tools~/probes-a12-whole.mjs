// A12's whole-fight rows (WholeFightTests, W2c): milestone (a)'s five fights (orc.mjs DENSE: duel-sengoku, duel-colosseum, duel-field, 2v2,
// the staff smash), each as the C# runs it from its own world 0 to its last step, against the JS's. Each fight is recorded by ORC's dense
// recorder (unity/Tools~/live/orc.mjs runOne, `dense`: its createWorld calls and every step's two worldHashes, the last step's records) in a
// process of its own, and its fixture cut from that recording:
//
//   node unity/Tools~/probes-a12-whole.mjs                 writes unity/Assets/Hacs/Sim/Tests/Probes~/a12-whole/<fight>/ for the five fights
//   node unity/Tools~/probes-a12-whole.mjs --check         writes them again into a temporary folder; exit 1 unless byte for byte the same
//   node unity/Tools~/probes-a12-whole.mjs --fight F --out DIR   one fight, in this process (what the modes above run per fight)
//
// Per fight, in <fight>/:
// - `args-0.json`, `argsrec-0.json`, `lie-0.json` (a fight with a place): the fight's createWorld call as World0ParityTests reads it
//   (probe/world0.mjs); each of the five makes one. The C# makes world 0 from them by Sim.CreateWorld; the staff smash's set-up after it
//   (unity/Tools~/replay.mjs fights: placed, 0.3 s advanced with the think, cooldown 9, the smash thrown) is run by the C# as the source runs it.
// - `hashes.json`: { version, source, fight, dt, steps, still, end: { over, verdict, winner } at the last step, hashes: per step (1-based,
//   from the first step after the set-up) [sim.js worldHash after the think, after the step] } (ORC's dense index, its hashes only).
//   `still`: the men's indices the driver's think leaves out (thinkAll's third argument: the staff smash's monk).
// - `last-after-end.json`: the last step's probe record at after:step:end (Step lifetime and up), the record the C# saves inside its step.

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'a12-whole');
const SELF = fileURLToPath(import.meta.url);
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/** Milestone (a)'s five fights (ENGINE-ROADMAP section 2, PARITY D35): orc.mjs DENSE, in its order. */
const FIGHTS = ['duel-sengoku', 'duel-colosseum', 'duel-field', '2v2', 'staff'];

/** The men (indices in world.fighters) each fight's think leaves out: replay.mjs fights, the staff smash's `new Set([monk.id])`. */
const STILL = { staff: [0] };

/** One fight in this process: recorded densely into a scratch folder, its fixture written into `dir/<fight>`. */
async function recordFight(fight, dir) {
  const { runOne } = await import('./live/orc.mjs');
  const scratch = mkdtempSync(join(tmpdir(), 'probes-a12-whole-'));
  try {
    const result = await runOne({ fight, steps: 'last', out: scratch, walk: false, dense: true, every: null });
    const made = join(scratch, fight);
    const index = JSON.parse(readFileSync(join(made, 'index.json'), 'utf8'));
    const lines = index.dense;
    if (lines.length !== result.length) throw new Error(`probes-a12-whole: ${fight} ran ${result.length} steps and its index has ${lines.length}`);
    const [last] = index.steps;
    if (!last || last.step !== lines.length || !last.after) throw new Error(`probes-a12-whole: ${fight}: no record of its last step ${lines.length}`);
    const out = join(dir, fight);
    mkdirSync(out, { recursive: true });
    const calls = readdirSync(join(made, 'world0')).filter((name) => /^world0-\d+\.json$/.test(name)).length;
    if (calls !== 1) throw new Error(`probes-a12-whole: ${fight} made ${calls} worlds; the rows make one`);
    for (const name of ['args-0.json', 'argsrec-0.json', 'lie-0.json']) {
      if (existsSync(join(made, 'world0', name))) writeFileSync(join(out, name), readFileSync(join(made, 'world0', name)));
    }
    const end = lines[lines.length - 1];
    const head = {
      version: 1,
      source: `unity/Tools~/probes-a12-whole.mjs: ${fight} (unity/Tools~/live/orc.mjs, its dense recording)`,
      fight,
      dt: index.dt,
      steps: lines.length,
      still: STILL[fight] ?? [],
      end: { over: end.over, verdict: end.verdict, winner: end.winner },
    };
    const text = JSON.stringify(head, null, 1);
    writeFileSync(join(out, 'hashes.json'), `${text.slice(0, -2)},\n "hashes": [\n${lines.map((line) => `  ${JSON.stringify(line.hash)}`).join(',\n')}\n ]\n}\n`);
    writeFileSync(join(out, 'last-after-end.json'), readFileSync(join(made, last.after)));
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}

function runOne(fight, dir) {
  execFileSync(process.execPath, [SELF, '--fight', fight, '--out', dir], { stdio: 'inherit' });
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
  const fight = argument('--fight');
  if (fight) {
    await recordFight(fight, argument('--out'));
    return;
  }
  const made = mkdtempSync(join(tmpdir(), 'probes-a12-whole-'));
  for (const each of FIGHTS) runOne(each, made);
  if (process.argv.includes('--check')) {
    try {
      const want = files(made);
      const have = files(OUT);
      let same = JSON.stringify(want) === JSON.stringify(have);
      if (!same) console.error(`probes-a12-whole --check: the files differ: made ${want.join(', ')}; committed ${have.join(', ')}`);
      for (const file of want) {
        if (!have.includes(file)) continue;
        if (lf(readFileSync(join(made, file), 'utf8')) !== lf(readFileSync(join(OUT, file), 'utf8'))) {
          console.error(`probes-a12-whole --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'probes-a12-whole: up to date' : 'probes-a12-whole: OUT OF DATE (run node unity/Tools~/probes-a12-whole.mjs)');
      process.exitCode = same ? 0 : 1;
    } finally {
      rmSync(made, { recursive: true, force: true });
    }
    return;
  }
  rmSync(OUT, { recursive: true, force: true });
  renameSync(made, OUT);
  console.log(`probes-a12-whole: ${files(OUT).length} files in ${relative(ROOT, OUT)}`);
}

await main();
