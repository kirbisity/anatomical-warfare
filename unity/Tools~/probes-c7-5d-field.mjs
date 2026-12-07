// Phase probes for slice C7.5d (fieldworks, ladders, brush: the step phases Mire, Ladders, Brushes), Node 22:
//
//   node unity/Tools~/probes-c7-5d-field.mjs           writes unity/Assets/Hacs/Sim/Tests/Probes~/c7-5d-field
//   node unity/Tools~/probes-c7-5d-field.mjs --check   reruns stepdump and compares every record byte for byte (exit 1 if not)
//
// Each fight is dumped by stepdump.mjs (--only the boundaries below) into a scratch directory; its records (not world.json,
// index.json or step-order.json) are kept gzipped (level 9), as <fight>/step<N>/<record>.json.gz: a scenario level's record is
// ~2-3 MB of JSON and ~0.4-0.5 MB gzipped. The check compares the JSON inside each .gz with the fresh record, byte for byte,
// and the set of files.
//
// The fights: the smallest that make each phase do its work (every scenario level has 50-75 men; the duel, 2v2 and staff
// have no works):
// - scenario-agincourt step 8: Mire on soft ground, walls and stakes; the men sink (mired.sunk), and wading starts this step.
// - scenario-qiJiguang step 20: Mire on ditches (the smother clock runs; nobody sinks), and Ladders and Brushes on a level
//   with wolf-brushes: no world loads with siegeLadders (no level makes them) or brushTouches (no brush touches a blade in
//   300 steps of any level), so both guards (physics.js:5231, :5233) are false and the phases leave the world as it was.
// - B8's mech-ladder and mech-brush (probe/mechanisms.mjs, stepdump's `mech-<key>`): Ladders and Brushes at work (FIGHTS, below).

import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-5d-field');
const STEPDUMP = join(HERE, 'stepdump.mjs');

const FIGHTS = [
  { fight: 'scenario-agincourt', steps: [8], only: ['before:step:mire', 'after:step:mire'] },
  {
    fight: 'scenario-qiJiguang',
    steps: [20],
    only: ['before:step:mire', 'after:step:mire', 'before:step:ladders', 'after:step:ladders', 'before:step:brushes', 'after:step:brushes'],
  },
  // B8 (probe/mechanisms.mjs): the phases at work (each record's after differs from its before). mech-ladder: Mire on the wall's works, and
  // Ladders with the ladder being raised by the two men at its foot (300), stood (643), a man put onto it (688). mech-brush: a swordsman's
  // blade caught in the wolf-brush and held (40), then wrenched free (90).
  { fight: 'mech-ladder', steps: [300, 643, 688], only: ['before:step:mire', 'after:step:mire', 'before:step:ladders', 'after:step:ladders'] },
  { fight: 'mech-brush', steps: [40, 90], only: ['before:step:brushes', 'after:step:brushes'] },
];

/** Every record stepdump wrote for one fight: { 'step8/004-before-mire.json': Buffer }. */
function dumpFight({ fight, steps, only }, scratch) {
  execFileSync(process.execPath, [STEPDUMP, '--fight', fight, '--steps', steps.join(','), '--out', scratch, '--only', only.join(',')], { stdio: 'inherit' });
  const records = {};
  const dir = join(scratch, fight);
  for (const step of readdirSync(dir).filter((name) => name.startsWith('step') && !name.endsWith('.json')).sort()) {
    for (const file of readdirSync(join(dir, step)).filter((name) => name !== 'world.json').sort()) records[`${step}/${file}`] = readFileSync(join(dir, step, file));
  }
  return records;
}

/** The committed records of one fight, unzipped: { 'step8/004-before-mire.json': Buffer }. */
function committed(fight) {
  const records = {};
  const dir = join(OUT, fight);
  if (!existsSync(dir)) return records;
  for (const step of readdirSync(dir).sort()) {
    for (const file of readdirSync(join(dir, step)).sort()) records[`${step}/${file.replace(/\.gz$/, '')}`] = gunzipSync(readFileSync(join(dir, step, file)));
  }
  return records;
}

const check = process.argv.includes('--check');
const scratch = mkdtempSync(join(tmpdir(), 'hacs-probes-c7-5d-'));
let same = true;
try {
  if (!check) rmSync(OUT, { recursive: true, force: true });
  for (const spec of FIGHTS) {
    const fresh = dumpFight(spec, scratch);
    if (check) {
      const old = committed(spec.fight);
      const names = [...new Set([...Object.keys(fresh), ...Object.keys(old)])].sort();
      for (const name of names) {
        const ok = fresh[name] && old[name] && Buffer.compare(fresh[name], old[name]) === 0;
        if (!ok) {
          same = false;
          console.log(`DIFFERENT: ${spec.fight}/${name} (${fresh[name] ? 'fresh' : 'not dumped'}, ${old[name] ? 'committed' : 'not committed'})`);
        }
      }
      continue;
    }
    for (const [name, text] of Object.entries(fresh)) {
      const file = join(OUT, spec.fight, `${name}.gz`);
      mkdirSync(dirname(file), { recursive: true });
      writeFileSync(file, gzipSync(text, { level: 9 }));
    }
    console.log(`${spec.fight}: ${Object.keys(fresh).length} records`);
  }
} finally {
  rmSync(scratch, { recursive: true, force: true });
}
if (check) {
  console.log(same ? 'c7-5d-field probes: up to date' : 'c7-5d-field probes: NOT up to date');
  process.exit(same ? 0 : 1);
}
