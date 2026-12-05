// Phase probes for slice C7.3a (roots, timers, feet): the JS engine's state before and after each of its step phases (Begin, Prelude,
// Aftermath, Props), as stepdump.mjs records them, for RootsFeetPhaseTests (load the before, run the phase, compare with the after).
//
//   node unity/Tools~/probes-c7-3a.mjs           writes unity/Assets/Hacs/Sim/Tests/Probes~/c7-3a/<fight>/ (index.json, stepN/*.json)
//   node unity/Tools~/probes-c7-3a.mjs --check   writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//
// Fights: the duel and the 2v2 at step 300, the staff's smash at step 40 (stepdump.mjs's fights), each phase's two boundaries (RUNS). The
// step's start (world.json) and stepdump's step-order.json are not kept: the phase tests read the boundaries only.

import { execFileSync } from 'node:child_process';
import { existsSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-3a');
const CHECK = process.argv.includes('--check');
// (Prelude and Aftermath reach other slices' placeholders on every path today: the duel's alone are kept for them, the files being big.)
const RUNS = [
  { fight: 'duel', steps: 300, phases: ['begin', 'prelude', 'aftermath', 'props'] },
  { fight: '2v2', steps: 300, phases: ['begin', 'props'] },
  { fight: 'staff', steps: 40, phases: ['begin', 'props'] },
];

function dumpInto(dir) {
  for (const { fight, steps, phases } of RUNS) {
    const only = phases.flatMap((phase) => [`before:step:${phase}`, `after:step:${phase}`]).join(',');
    execFileSync(process.execPath, [join(HERE, 'stepdump.mjs'), '--fight', fight, '--steps', String(steps), '--out', dir, '--only', only], { stdio: 'inherit' });
    rmSync(join(dir, fight, 'step-order.json'), { force: true });
    rmSync(join(dir, fight, `step${steps}`, 'world.json'), { force: true });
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
  const fresh = mkdtempSync(join(tmpdir(), 'probes-c7-3a-'));
  try {
    dumpInto(fresh);
    const want = files(fresh);
    const have = files(OUT);
    let same = JSON.stringify(want) === JSON.stringify(have);
    if (!same) console.error(`probes-c7-3a --check: the files differ: made ${want.join(', ')}; committed ${have.join(', ')}`);
    for (const file of want) {
      if (!have.includes(file)) continue;
      if (lf(readFileSync(join(fresh, file), 'utf8')) !== lf(readFileSync(join(OUT, file), 'utf8'))) {
        console.error(`probes-c7-3a --check: ${file} differs`);
        same = false;
      }
    }
    console.log(same ? 'probes-c7-3a: up to date' : 'probes-c7-3a: OUT OF DATE (run node unity/Tools~/probes-c7-3a.mjs)');
    process.exitCode = same ? 0 : 1;
  } finally {
    rmSync(fresh, { recursive: true, force: true });
  }
} else {
  const made = mkdtempSync(join(tmpdir(), 'probes-c7-3a-'));
  dumpInto(made);
  rmSync(OUT, { recursive: true, force: true });
  renameSync(made, OUT);
  console.log(`probes-c7-3a: ${files(OUT).length} files in ${relative(ROOT, OUT)}`);
}
