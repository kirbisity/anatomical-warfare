// Phase probes for slice C7.2 (the solver): the states before and after the substep phases Select, Integrate, Constraints, Finish and
// Impulses (Stepping.cs) at a few substeps of the duel and the 2v2, by stepdump.mjs, into unity/Assets/Hacs/Sim/Tests/Probes~/c7-2.
// One stepdump run per case, each into its own directory (stepdump clears <out>/<fight> as it starts). Node 22, no change to src/.
//
//   node unity/Tools~/probes-c7-2.mjs           write the fixtures
//   node unity/Tools~/probes-c7-2.mjs --check   rerun into a temporary directory and compare byte for byte (line endings aside)

import { execFileSync } from 'node:child_process';
import { mkdtempSync, readdirSync, readFileSync, rmSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const FIXTURES = join(HERE, '..', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-2');
const CHECK = process.argv.includes('--check');

// Each case: one step of a fight, and the phases (at a substep) whose two edges are dumped there. An `after` and the next phase's
// `before` are one state (one file), so a run of phases costs one file more than its length. Every file is ~0.4 MB: the set is the
// fewest that reach each branch the corpus reaches.
const CASES = [
  // Both men up, a weapon in one hand and one in two; two pushes delivered at substep 0. (Select here changes nothing: below.)
  { name: 'duel-97', fight: 'duel', step: 97, phases: [['integrate', 0], ['constraints', 0], ['finish', 0], ['impulses', 0]] },
  // Man 1, knocked out at step 1104, lies limp, his joints held at their limits (atLimits); at substep 1 he is still enough to sleep
  // (settleWhenStill), so at substep 2 select leaves him out and finish holds him still (asleep).
  { name: 'duel-1210', fight: 'duel', step: 1210, phases: [['constraints', 1], ['finish', 1], ['select', 2], ['finish', 2]] },
];

const boundaries = (entry) => entry.phases.flatMap(([phase, substep]) => [`before:substep:${phase}@${substep}`, `after:substep:${phase}@${substep}`]);

function run(out) {
  for (const entry of CASES) {
    execFileSync(process.execPath, [join(HERE, 'stepdump.mjs'), '--fight', entry.fight, '--steps', String(entry.step), '--out', join(out, entry.name), '--only', boundaries(entry).join(',')], { stdio: 'inherit' });
  }
}

function files(dir) {
  const found = [];
  const walk = (at) => {
    for (const name of readdirSync(at).sort()) {
      const path = join(at, name);
      if (statSync(path).isDirectory()) walk(path);
      else found.push(relative(dir, path));
    }
  };
  walk(dir);
  return found;
}

const lf = (text) => text.replace(/\r\n/g, '\n');

if (CHECK) {
  const temp = mkdtempSync(join(tmpdir(), 'probes-c7-2-'));
  try {
    run(temp);
    const made = files(temp);
    const committed = files(FIXTURES);
    const differ = [];
    for (const file of new Set([...made, ...committed])) {
      if (!made.includes(file) || !committed.includes(file)) differ.push(`${file}: ${made.includes(file) ? 'not committed' : 'not made'}`);
      else if (lf(readFileSync(join(temp, file), 'utf8')) !== lf(readFileSync(join(FIXTURES, file), 'utf8'))) differ.push(`${file}: differs`);
    }
    for (const line of differ) console.error(`probes-c7-2.mjs --check: ${line}`);
    console.log(differ.length ? `probes-c7-2.mjs --check: ${differ.length} files out of date` : `probes-c7-2.mjs --check: ${made.length} files up to date`);
    process.exitCode = differ.length ? 1 : 0;
  } finally {
    rmSync(temp, { recursive: true, force: true });
  }
} else {
  // The directory is this script's: a case dropped from CASES goes with it.
  rmSync(FIXTURES, { recursive: true, force: true });
  run(FIXTURES);
}
