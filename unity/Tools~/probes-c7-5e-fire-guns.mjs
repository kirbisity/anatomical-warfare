// Slice C7.5e's phase probes (fire, guns and the table duel): the boundaries of the two phases it ports, Artillery (physics.js:5230) and
// Flame (:5232), dumped by stepdump.mjs from the smallest corpus level, into unity/Assets/Hacs/Sim/Tests/Probes~/c7-5e-fire-guns.
//
//   node unity/Tools~/probes-c7-5e-fire-guns.mjs           write the fixtures (stepdump's output as it is)
//   node unity/Tools~/probes-c7-5e-fire-guns.mjs --check   dump again into a temporary folder and compare with the committed fixtures, byte for
//                                                         byte (a text file's CRLF, from a Windows checkout, read as LF); exit 1 if any differs
//
// The level: scenario-pride (two men, the smallest of the 33 scenarios.js levels), steps 1 and 2. No level of the corpus has a gun, a
// flamethrower or a lit torch (none sets `artillery`, none makes `world.flame`): stepWorld's guards (`if (world.artillery)`, `if (world.flame)`)
// skip both phases in every corpus fight, so this parity is the guards' (the world untouched). The phases' own work is checked by
// Tools~/golden/fire-guns.mjs until the corpus has a fight with guns and fire (scratchpad needs/c7-5e-fire-guns.md).

import { execFileSync } from 'node:child_process';
import { mkdtempSync, readdirSync, readFileSync, rmSync, statSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const FIXTURES = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-5e-fire-guns');
const FIGHT = 'scenario-pride';
const STEPS = '1,2';
const ONLY = ['before:step:artillery', 'after:step:artillery', 'before:step:flame', 'after:step:flame'].join(',');

const dump = (out) => execFileSync(process.execPath, [join(HERE, 'stepdump.mjs'), '--fight', FIGHT, '--steps', STEPS, '--out', out, '--only', ONLY], { cwd: ROOT, stdio: 'inherit' });

/** Every file under `dir`, as paths relative to it (sorted). */
function files(dir) {
  const out = [];
  const walk = (at) => {
    for (const name of readdirSync(at).sort()) {
      const path = join(at, name);
      if (statSync(path).isDirectory()) walk(path);
      else out.push(relative(dir, path).replace(/\\/g, '/'));
    }
  };
  walk(dir);
  return out;
}

const text = (path) => readFileSync(path, 'utf8').replace(/\r\n/g, '\n');

if (process.argv.includes('--check')) {
  const out = mkdtempSync(join(tmpdir(), 'probes-c7-5e-'));
  try {
    dump(out);
    const fresh = files(out);
    const committed = files(FIXTURES);
    const differ = [];
    for (const file of new Set([...fresh, ...committed])) {
      if (!fresh.includes(file)) differ.push(`${file}: committed, not dumped`);
      else if (!committed.includes(file)) differ.push(`${file}: dumped, not committed`);
      else if (text(join(out, file)) !== text(join(FIXTURES, file))) differ.push(`${file}: differs`);
    }
    if (differ.length) {
      console.error(`probes-c7-5e-fire-guns: ${differ.length} of ${fresh.length} files differ:\n  ${differ.join('\n  ')}`);
      process.exit(1);
    }
    console.log(`probes-c7-5e-fire-guns: ${fresh.length} files up to date`);
  } finally {
    rmSync(out, { recursive: true, force: true });
  }
} else {
  dump(FIXTURES);
  console.log(`probes-c7-5e-fire-guns: wrote ${files(FIXTURES).length} files into ${relative(ROOT, FIXTURES)}`);
}
