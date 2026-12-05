// Slice C7.5e's phase probes (fire, guns and the table duel): the boundaries of the two phases it ports, Artillery (physics.js:5230) and
// Flame (:5232), dumped by stepdump.mjs from the smallest corpus level, into unity/Assets/Hacs/Sim/Tests/Probes~/c7-5e-fire-guns.
//
//   node unity/Tools~/probes-c7-5e-fire-guns.mjs           write the fixtures
//   node unity/Tools~/probes-c7-5e-fire-guns.mjs --check   make them again in a temporary folder and compare with the committed ones, byte for
//                                                         byte (a text file's CRLF, from a Windows checkout, read as LF); exit 1 if any differs
//
// The level: scenario-pride (two men, the smallest of the 33 scenarios.js levels), step 1. No level of the corpus has a gun, a flamethrower
// or a lit torch (none sets `artillery`, none makes `world.flame`): stepWorld's guards (`if (world.artillery)`, `if (world.flame)`) skip both
// phases in every corpus fight, so this parity is the guards' (the world untouched). The phases' own work is checked by
// Tools~/golden/fire-guns.mjs until the corpus has a fight with guns and fire (scratchpad needs/c7-5e-fire-guns.md).
// Kept: stepdump's index.json and each phase's `before` record whole; each `after` record as the sha256 of its text (after.json, in the
// data-file shape), which the C# test compares with the sha256 of its own save (a record round trips byte for byte). So the folder holds two
// records, not four (a guard's before and after are the same text).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const FIXTURES = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-5e-fire-guns');
const FIGHT = 'scenario-pride';
const PHASES = ['artillery', 'flame'];
const ONLY = PHASES.flatMap((phase) => [`before:step:${phase}`, `after:step:${phase}`]).join(',');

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

/** stepdump's step 1 of the level, made into the fixture set in `out`. */
function make(out) {
  const dump = mkdtempSync(join(tmpdir(), 'probes-c7-5e-dump-'));
  try {
    execFileSync(process.execPath, [join(HERE, 'stepdump.mjs'), '--fight', FIGHT, '--steps', '1', '--out', dump, '--only', ONLY], { cwd: ROOT, stdio: 'inherit' });
    const from = join(dump, FIGHT);
    const to = join(out, FIGHT);
    rmSync(to, { recursive: true, force: true });
    mkdirSync(join(to, 'step1'), { recursive: true });
    writeFileSync(join(to, 'index.json'), text(join(from, 'index.json')));
    const after = {};
    for (const file of files(from)) {
      const phase = PHASES.find((name) => file.startsWith('step1/') && file.endsWith(`-${name}.json`));
      if (!phase) continue;
      if (file.includes('-before-')) writeFileSync(join(to, file), readFileSync(join(from, file)));
      else after[file] = createHash('sha256').update(readFileSync(join(from, file))).digest('hex');
    }
    if (Object.keys(after).length !== PHASES.length) throw new Error(`probes-c7-5e-fire-guns: ${Object.keys(after).length} after records, expected ${PHASES.length}`);
    const doc = { version: 1, source: 'unity/Tools~/probes-c7-5e-fire-guns.mjs', tables: { after } };
    writeFileSync(join(to, 'after.json'), `${JSON.stringify(doc, null, 2)}\n`);
  } finally {
    rmSync(dump, { recursive: true, force: true });
  }
}

if (process.argv.includes('--check')) {
  const out = mkdtempSync(join(tmpdir(), 'probes-c7-5e-'));
  try {
    make(out);
    const fresh = files(out);
    const committed = files(FIXTURES);
    const differ = [];
    for (const file of new Set([...fresh, ...committed])) {
      if (!fresh.includes(file)) differ.push(`${file}: committed, not made`);
      else if (!committed.includes(file)) differ.push(`${file}: made, not committed`);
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
  make(FIXTURES);
  console.log(`probes-c7-5e-fire-guns: wrote ${files(FIXTURES).length} files into ${relative(ROOT, FIXTURES)}`);
}
