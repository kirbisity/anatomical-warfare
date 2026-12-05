// Slice C7.5a's committed probe fixtures (Assets/Hacs/Sim/Tests/Probes~/c7-5a): the Pins phase (grappling.js holdPin, physics.js:5158)
// before and after, at the first substep of steps of the two fights that hold a man down. Written by stepdump.mjs (the probe hooks; no
// change to src/). Node 22.
//
//   node unity/Tools~/probes-c7-5a.mjs           write them
//   node unity/Tools~/probes-c7-5a.mjs --check   write them again into a temporary directory and compare byte for byte (exit 1 if not)
//
// scenario-subway (2 men): a man pinned from step 598 to 790, rising under it (roll at 700, the foot brought through at 760).
// animals (gorilla against humanoid): the gorilla pins from step 400 to 661 (its bite comes `first` s after the hold).
// The golden script golden/down-up.mjs reads its inputs from the `before` records (it checks it reaches the same state, by hash).

import { execFileSync } from 'node:child_process';
import { mkdtempSync, readdirSync, readFileSync, rmSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-5a');
const BOUNDARIES = 'before:substep:pins@0,after:substep:pins@0';

export const FIXTURES = [
  { fight: 'scenario-subway', steps: [600, 700, 760] },
  { fight: 'animals', steps: [450] },
];

function write(dir) {
  for (const { fight, steps } of FIXTURES) {
    execFileSync(process.execPath, [join(HERE, 'stepdump.mjs'), '--fight', fight, '--steps', steps.join(','), '--out', dir, '--only', BOUNDARIES], { stdio: 'inherit', cwd: ROOT });
    // (stepdump writes the step order of the run beside it, and each step's world.json: not part of the fixtures.)
    rmSync(join(dir, fight, 'step-order.json'), { force: true });
    for (const step of steps) rmSync(join(dir, fight, `step${step}`, 'world.json'), { force: true });
  }
}

function files(dir) {
  const found = [];
  const walk = (at) => {
    for (const name of readdirSync(at)) {
      const path = join(at, name);
      if (statSync(path).isDirectory()) walk(path);
      else found.push(relative(dir, path).replace(/\\/g, '/'));
    }
  };
  walk(dir);
  return found.sort();
}

if (process.argv.includes('--check')) {
  const temp = mkdtempSync(join(tmpdir(), 'probes-c7-5a-'));
  try {
    write(temp);
    const want = files(OUT);
    const got = files(temp);
    const differ = [];
    if (want.join('\n') !== got.join('\n')) differ.push(`file lists differ: committed ${want.length}, rerun ${got.length}`);
    for (const name of want) {
      if (!got.includes(name)) continue;
      if (!readFileSync(join(OUT, name)).equals(readFileSync(join(temp, name)))) differ.push(name);
    }
    if (differ.length) {
      console.log(`probes-c7-5a: NOT up to date:\n  ${differ.join('\n  ')}`);
      process.exitCode = 1;
    } else console.log(`probes-c7-5a: ${want.length} files up to date`);
  } finally {
    rmSync(temp, { recursive: true, force: true });
  }
} else {
  write(OUT);
  console.log(`probes-c7-5a: ${files(OUT).length} files in ${relative(ROOT, OUT)}`);
}
