// Phase probes of slice C7.5c (the shot modules): the step's `arrows`, `nets`, `thrown` phases (physics.js:5227-5229) and the substep's
// `whips` (:5164), at the boundaries of a few steps of the smallest fights that hold each: probe records as Tools~/stepdump.mjs writes them
// (the same hooks, probe root and table list: probe/register.mjs, probe/root.mjs, probe/identity.mjs), into
// unity/Assets/Hacs/Sim/Tests/Probes~/c7-5c/<fight>/step<N>/NNN-[subK-]edge-phase.json with an index.json each. Tests/ShotPhaseTests.cs
// runs each phase from its `before` record and compares with its `after`.
//
//   node unity/Tools~/probes-c7-5c.mjs           write the fixtures
//   node unity/Tools~/probes-c7-5c.mjs --check   write them again into a scratch directory and compare byte for byte; exit 1 if any differs
//
// The fights (stepdump's own drive: think then step, 1/60 s):
//   archers   tools/simcases.js duel('steppeArcher', 'steppeArcher', 1): two horse archers on foot. Step 34: two arrows in the air,
//             one near the other archer; step 50: one arrow in free flight, 15 m from any man (steps 39-95 are all such); step 100:
//             one arrow on the ground (aging, 0 s), the rest done, and no net and no whip (the nets and whips phases do nothing);
//             step 300: that arrow 3.33 s on the ground, past half of ARROW.stays (6 s) and short of it; step 460: it goes done.
//   port      scenarios.js scenarioWorld('port', 1): the level with grenades. Step 100: a grenade in the air. (Step 160, both gone off and
//             the thrown phase doing nothing, is not written: step 100 runs that phase in earnest, and the set stays under 5 MiB.)
// A boundary's `after` and the next phase's `before` with nothing between are one state, one file (as stepdump writes them).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-5c');

// A phase the C# runs to the end has its `before` and `after`; one that stops at another slice's placeholder (the test names which) has
// its `before` alone, to keep the set small: add the `after` and rerun this script when that slice lands. A boundary named with a `#`
// (`after:step:arrows#`) is kept as the sha256 of its record's text (.sha256), not the record. Two fights are named here and
// not written, the set being small (under 5 MiB): the whip in hand stops at once (whip.js stepWhips' first `point`, C7.1), and the net in
// the air is `world.nets`, a key the census never saw (no C# world loads it). Add them back when those land:
//   { name: 'lorarius', make: (S) => S.cases.duel('lorarius', 'unskilled', 1), steps: { 2: ['before:substep:whips@0', 'after:substep:whips@0'] } },
//   { name: 'retiarius', make: (S) => S.cases.duel('retiarius', 'unskilled', 1), steps: { 250: ['before:step:nets', 'after:step:nets'] } },
const FIGHTS = [
  {
    name: 'archers', make: (S) => S.cases.duel('steppeArcher', 'steppeArcher', 1),
    steps: {
      34: ['before:step:arrows'],
      50: ['before:step:arrows'],
      100: ['before:step:arrows', 'after:step:arrows', 'before:step:nets', 'after:step:nets', 'before:substep:whips@0', 'after:substep:whips@0'],
      300: ['before:step:arrows', 'after:step:arrows#'],
      460: ['before:step:arrows', 'after:step:arrows'],
    },
  },
  { name: 'port', make: (S) => S.scenarioWorld('port', 1), steps: { 100: ['before:step:thrown', 'after:step:thrown'] } },
];

/** One fight's records into `dir/<name>`: the wanted boundaries of its wanted steps, and index.json. */
function dump(S, fight, dir, probeRoot, FIELDS, withTables, PATHS) {
  const world = fight.make(S);
  const wanted = new Map(Object.entries(fight.steps).map(([step, names]) => [Number(step), new Set(names)]));
  const last = Math.max(...wanted.keys());
  const records = [];
  let step = 0;
  let substep = -1;
  let seq = 0;
  let previous = null;
  rmSync(join(dir, fight.name), { recursive: true, force: true });
  globalThis.__hacsProbe = (edge, level, phase, probed, locals) => {
    if (probed !== world) return;
    if (edge === 'before' && level === 'step' && phase === 'begin') {
      step += 1;
      seq = 0;
      previous = null;
    }
    if (level === 'substep' && edge === 'before' && phase === 'horses') substep = locals().substep;
    if (level === 'step') substep = -1;
    const keep = wanted.get(step);
    if (!keep) return;
    const name = `${edge}:${level}:${phase}`;
    const at = level === 'substep' ? `${name}@${substep}` : name;
    // (`<boundary>#`: the record kept as the sha256 of its text, NNN-...-<phase>.sha256: the C# hashes its own save, which round trips byte
    // for byte. For an `after` whose pair is checked exact, to keep the set small.)
    const hashed = keep.has(`${at}#`);
    const entry = { step, substep, boundary: name, events: world.events.length };
    if (previous?.file && edge === 'before' && previous.edge === 'after' && previous.level === level) entry.file = previous.file;
    else if (keep.has(at) || hashed) {
      mkdirSync(join(dir, fight.name, `step${step}`), { recursive: true });
      const file = `step${step}/${String(seq).padStart(3, '0')}-${substep >= 0 ? `sub${substep}-` : ''}${edge}-${phase}.${hashed ? 'sha256' : 'json'}`;
      const text = JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, level, locals?.(), FIELDS), PATHS)));
      writeFileSync(join(dir, fight.name, file), hashed ? createHash('sha256').update(text).digest('hex') : text);
      entry.file = file;
      entry.from = level === 'substep' ? 'Substep' : 'Step';
    }
    seq += 1;
    // (A hash is no state the next boundary can share.)
    previous = { edge, level, file: hashed ? null : entry.file };
    if (entry.file && (keep.has(at) || hashed)) records.push(entry);
  };
  try {
    for (let index = 0; index < last; index += 1) {
      S.thinkAll(world, 1 / 60);
      S.step(world, 1 / 60);
    }
  } finally {
    globalThis.__hacsProbe = undefined;
  }
  writeFileSync(join(dir, fight.name, 'index.json'), `${JSON.stringify({ fight: fight.name, steps: [...wanted.keys()], records }, null, 1)}\n`);
}

/** One fight's records, in this process (a child's: `--fight <name> --out <dir>`). */
async function writeFight(name, dir) {
  await import('./probe/register.mjs');
  const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
  const { tablePaths, withTables } = await import('./probe/identity.mjs');
  const { loadSource } = await import('./probe/corpus.mjs');
  const S = await loadSource();
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  dump(S, FIGHTS.find((fight) => fight.name === name), dir, probeRoot, FIELDS, withTables, PATHS);
}

/**
 * Each fight in a process of its own: the engine's module state (physics.js stepStamp, the steps of every world run in the process) is in
 * the records, so a fight's records are its own run's from a fresh start, whatever else is written (golden/shot-suppression.mjs runs to them).
 */
async function writeAll(dir) {
  for (const fight of FIGHTS) execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--fight', fight.name, '--out', dir], { cwd: ROOT, stdio: 'inherit' });
}

/** Every file under `dir`, relative, sorted. */
function files(dir) {
  const out = [];
  const walk = (at) => {
    for (const name of readdirSync(at)) {
      const path = join(at, name);
      if (statSync(path).isDirectory()) walk(path);
      else out.push(relative(dir, path).replace(/\\/g, '/'));
    }
  };
  if (existsSync(dir)) walk(dir);
  return out.sort();
}

if (process.argv.includes('--fight')) {
  await writeFight(process.argv[process.argv.indexOf('--fight') + 1], process.argv[process.argv.indexOf('--out') + 1]);
} else if (process.argv.includes('--check')) {
  const scratch = mkdtempSync(join(tmpdir(), 'probes-c7-5c-'));
  try {
    await writeAll(scratch);
    const made = files(scratch);
    const kept = files(OUT);
    let same = made.length === kept.length && made.every((name, index) => name === kept[index]);
    for (const name of made) {
      if (!kept.includes(name)) continue;
      // index.json is text: compared with its line endings normalised (git may check it out with CRLF).
      const a = readFileSync(join(scratch, name));
      const b = readFileSync(join(OUT, name));
      const equal = name.endsWith('index.json') ? a.toString('utf8').replace(/\r\n/g, '\n') === b.toString('utf8').replace(/\r\n/g, '\n') : a.equals(b);
      if (!equal) {
        same = false;
        console.log(`differs: ${name}`);
      }
    }
    console.log(same ? `probes-c7-5c: ${made.length} files, byte for byte the same` : 'probes-c7-5c: NOT the same');
    process.exitCode = same ? 0 : 1;
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
} else {
  rmSync(OUT, { recursive: true, force: true });
  await writeAll(OUT);
  let bytes = 0;
  for (const name of files(OUT)) bytes += statSync(join(OUT, name)).size;
  console.log(`probes-c7-5c: ${files(OUT).length} files, ${(bytes / 1048576).toFixed(2)} MB in ${relative(ROOT, OUT)}`);
}
