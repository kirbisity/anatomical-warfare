// Phase probes for slice C7.4b (wounds): the JS engine's state before and after its two step phases, Debris (moveDebris, physics.js:5226)
// and Lodged (carryStuck, :5235), as stepdump.mjs records them, for WoundsPhaseTests (load the before, run the phase, compare with the after).
//
//   node unity/Tools~/probes-c7-4b.mjs           writes unity/Assets/Hacs/Sim/Tests/Probes~/c7-4b/<fight>/ (stepN/*.json)
//   node unity/Tools~/probes-c7-4b.mjs --check   writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//
// Fights and steps (found by running each of stepdump's fights and asking which steps the phase does work in): the 2v2 at step 310, a
// weapon falling; the duel at step 750, a severed piece tumbling; Sarhu's 60 at step 600, a shield (a plate) falling among weapons; the
// wokou level at step 820, a weapon left in a body riding it (the only small world with one: ronin47's is cut in two before then, which
// simsnapshot cannot write; its Debris phase is not kept, the 2v2's, the duel's and Sarhu's being enough). The step's start (world.json)
// and stepdump's step-order.json are not kept.

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-4b');
const CHECK = process.argv.includes('--check');
const RUNS = [
  { fight: '2v2', steps: 310, phases: ['debris'] },
  { fight: 'duel', steps: 750, phases: ['debris'] },
  { fight: 'battle-sarhu60', steps: 600, phases: ['debris'] },
  { fight: 'scenario-wokou', steps: 820, phases: ['lodged'] },
];

// Kept: stepdump's index.json and each phase's `before` record whole; each `after` record as the sha256 of its text (after.json, in the
// data-file shape, as probes-c7-5e-fire-guns.mjs keeps them), which the C# test compares with the sha256 of its own save (a record round
// trips byte for byte). So the folder holds half the bytes.
function dumpInto(dir) {
  for (const { fight, steps, phases } of RUNS) {
    const only = phases.flatMap((phase) => [`before:step:${phase}`, `after:step:${phase}`]).join(',');
    execFileSync(process.execPath, [join(HERE, 'stepdump.mjs'), '--fight', fight, '--steps', String(steps), '--out', dir, '--only', only], { stdio: 'inherit' });
    rmSync(join(dir, fight, 'step-order.json'), { force: true });
    rmSync(join(dir, fight, `step${steps}`, 'world.json'), { force: true });
    const after = {};
    for (const file of files(join(dir, fight))) {
      if (!file.includes('-after-')) continue;
      after[file] = createHash('sha256').update(readFileSync(join(dir, fight, file))).digest('hex');
      rmSync(join(dir, fight, file));
    }
    if (Object.keys(after).length !== phases.length) throw new Error(`probes-c7-4b: ${fight}: ${Object.keys(after).length} after records, expected ${phases.length}`);
    const doc = { version: 1, source: 'unity/Tools~/probes-c7-4b.mjs', tables: { after } };
    writeFileSync(join(dir, fight, 'after.json'), `${JSON.stringify(doc, null, 2)}\n`);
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

if (CHECK) {
  const fresh = mkdtempSync(join(tmpdir(), 'probes-c7-4b-'));
  try {
    dumpInto(fresh);
    const want = files(fresh);
    const have = files(OUT);
    let same = JSON.stringify(want) === JSON.stringify(have);
    if (!same) console.error(`probes-c7-4b --check: the files differ: made ${want.join(', ')}; committed ${have.join(', ')}`);
    for (const file of want) {
      if (!have.includes(file)) continue;
      if (lf(readFileSync(join(fresh, file), 'utf8')) !== lf(readFileSync(join(OUT, file), 'utf8'))) {
        console.error(`probes-c7-4b --check: ${file} differs`);
        same = false;
      }
    }
    console.log(same ? 'probes-c7-4b: up to date' : 'probes-c7-4b: OUT OF DATE (run node unity/Tools~/probes-c7-4b.mjs)');
    process.exitCode = same ? 0 : 1;
  } finally {
    rmSync(fresh, { recursive: true, force: true });
  }
} else {
  const made = mkdtempSync(join(tmpdir(), 'probes-c7-4b-'));
  dumpInto(made);
  rmSync(OUT, { recursive: true, force: true });
  renameSync(made, OUT);
  console.log(`probes-c7-4b: ${files(OUT).length} files in ${relative(ROOT, OUT)}`);
}
