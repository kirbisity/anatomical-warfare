// Slice C7.4a's phase probes (contacts: physics.js:7973-9696 collideFighters ..., press.js solvePress): the boundaries around
// the step phase `press` and the substep phase `contacts`, at steps where each does real work, written by stepdump.mjs into
// unity/Assets/Hacs/Sim/Tests/Probes~/c7-4a/<phase>/<fight>/ (stepdump's own layout: index.json, step<N>/NNN-....json). Node 22.
//
//   node unity/Tools~/probes-c7-4a.mjs            write them
//   node unity/Tools~/probes-c7-4a.mjs --check    write them again into a temporary directory and compare byte for byte (index.json
//                                                 line endings aside, as genfile.mjs); exit 1 on any difference
//
// The steps (found by stepping the fights with the probe hooks and reading world.press and world.events around the phases):
//  - press, duel 243: the press list holds a pair of standing men (solvePress's members, their footing, the sweeps, the knock);
//    duel 244: the list empty, last step's records reset (count, others, nx, nz, load, knock); 2v2 581: the same with four men.
//    The staff never presses (its men never stand body to body in 138 steps).
//  - contacts, duel 242 substep 1: the men's bodies meet (pushApart: a bump, a press pair recorded); staff 45 substep 5: the monk's
//    staffSmash meets the knight's guard (a blocked blow).

import { execFileSync } from 'node:child_process';
import { mkdtempSync, readdirSync, readFileSync, rmSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const OUT = join(HERE, '..', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-4a');
const STEPDUMP = join(HERE, 'stepdump.mjs');

const around = (level, phase, substep) => [`before:${level}:${phase}`, `after:${level}:${phase}`].map((name) => (substep === undefined ? name : `${name}@${substep}`));
const SETS = [
  { phase: 'press', fight: 'duel', steps: [243, 244], only: around('step', 'press') },
  { phase: 'press', fight: '2v2', steps: [581], only: around('step', 'press') },
  { phase: 'contacts', fight: 'duel', steps: [242], only: around('substep', 'contacts', 1) },
  { phase: 'contacts', fight: 'staff', steps: [45], only: around('substep', 'contacts', 5) },
];

/** Every set dumped under `root`; stepdump's world.json (the step's start) and step-order.json are not kept. */
function write(root) {
  for (const set of SETS) {
    const dir = join(root, set.phase);
    execFileSync(process.execPath, [STEPDUMP, '--fight', set.fight, '--steps', set.steps.join(','), '--out', dir, '--only', set.only.join(',')], { stdio: 'inherit' });
    rmSync(join(dir, set.fight, 'step-order.json'), { force: true });
    for (const step of set.steps) rmSync(join(dir, set.fight, `step${step}`, 'world.json'), { force: true });
  }
}

/** The files under `root`, relative, sorted. */
function files(root) {
  const found = [];
  const walk = (dir) => {
    for (const name of readdirSync(dir)) {
      const path = join(dir, name);
      if (statSync(path).isDirectory()) walk(path);
      else found.push(relative(root, path).replace(/\\/g, '/'));
    }
  };
  walk(root);
  return found.sort();
}

if (process.argv.includes('--check')) {
  const fresh = mkdtempSync(join(tmpdir(), 'probes-c7-4a-'));
  try {
    write(fresh);
    const want = files(fresh);
    const have = files(OUT);
    const lf = (text) => text.replace(/\r\n/g, '\n');
    const differs = [];
    for (const name of new Set([...want, ...have])) {
      if (!want.includes(name) || !have.includes(name)) differs.push(`${name}: ${want.includes(name) ? 'missing' : 'not made'}`);
      else {
        const a = readFileSync(join(fresh, name));
        const b = readFileSync(join(OUT, name));
        const same = name.endsWith('index.json') ? lf(a.toString('utf8')) === lf(b.toString('utf8')) : a.equals(b);
        if (!same) differs.push(`${name}: differs`);
      }
    }
    for (const line of differs) console.error(`probes-c7-4a --check: ${line}`);
    console.log(differs.length ? `probes-c7-4a: ${differs.length} of ${want.length} files out of date` : `probes-c7-4a: ${want.length} files up to date`);
    process.exitCode = differs.length ? 1 : 0;
  } finally {
    rmSync(fresh, { recursive: true, force: true });
  }
} else {
  write(OUT);
  console.log(`probes-c7-4a: ${files(OUT).length} files in ${relative(join(HERE, '..', '..'), OUT)}`);
}
