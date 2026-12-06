// Phase probes for slice C7.3b (intent): the JS engine's state before and after its step phases ChooseDetail (physics.js:5119), PhysicalMen
// (:5120-5123), Proxies (:5195-5207) and Blocks (:5236), as stepdump.mjs records them, and before and after one man's updateIntent (:3350, the
// Prelude's intent stage, by this tool's own load hook, probes-c7-3b-hooks.mjs), for IntentPhaseTests (load the before, run it, compare).
//
//   node unity/Tools~/probes-c7-3b.mjs           writes unity/Assets/Hacs/Sim/Tests/Probes~/c7-3b/
//   node unity/Tools~/probes-c7-3b.mjs --check   writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//   node unity/Tools~/probes-c7-3b.mjs --intent <dir>   the updateIntent stage records only, into <dir> (what the modes above run, in a process of its own)
//
// Fights and steps (found by running each fight and asking which steps the phase does work in): the duel at step 97 (a blow blocked:
// payForBlocks draws), 185 (a parry) and 300 (chooseDetail's tier 1, physicalMen); Sarhu's 60 (tier 4: chooseDetail's grid, exchanges and
// poses, the proxies posed) at STEP_SARHU. Kept: stepdump's index.json and each phase's `before` record whole; each `after` record as the
// sha256 of its text (after.json, as probes-c7-4b.mjs keeps them). The intent stage: <fight>/intent/index.json and its before records.

import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-3b');
const STEP_SARHU = 101;
const RUNS = [
  { fight: 'duel', steps: 97, phases: ['blocks'] },
  { fight: 'duel', steps: 185, phases: ['blocks'] },
  { fight: 'duel', steps: 300, phases: ['physicalMen'] },
  { fight: 'sarhu60', steps: STEP_SARHU, phases: ['chooseDetail', 'proxies'] },
];
/** The updateIntent stage: the duel's two men at step 300. */
const INTENT = { fight: 'duel', step: 300, fighters: [0, 1] };

const sha = (text) => createHash('sha256').update(text).digest('hex');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};
const bitsOf = (x) => {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, x);
  return `${String(x)} ${view.getBigUint64(0).toString(16).padStart(16, '0')}`;
};

/** Every file under `dir`, relative, sorted. */
function files(dir, under = dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? files(path, under) : [relative(under, path).replace(/\\/g, '/')];
  }).sort();
}

function dumpInto(dir) {
  const after = {};
  for (const { fight, steps, phases } of RUNS) {
    const only = phases.flatMap((phase) => [`before:step:${phase}`, `after:step:${phase}`]).join(',');
    const scratch = mkdtempSync(join(tmpdir(), 'probes-c7-3b-run-'));
    try {
      execFileSync(process.execPath, [join(HERE, 'stepdump.mjs'), '--fight', fight, '--steps', String(steps), '--out', scratch, '--only', only], { stdio: 'inherit' });
      const into = join(dir, fight, `step${steps}`);
      mkdirSync(into, { recursive: true });
      for (const file of files(join(scratch, fight, `step${steps}`))) {
        if (file === 'world.json') continue;
        const text = readFileSync(join(scratch, fight, `step${steps}`, file));
        if (file.includes('-after-')) (after[fight] ??= {})[`step${steps}/${file}`] = sha(text);
        else writeFileSync(join(into, file), text);
      }
      writeFileSync(join(dir, fight, `step${steps}`, 'index.json'), readFileSync(join(scratch, fight, 'index.json')));
    } finally {
      rmSync(scratch, { recursive: true, force: true });
    }
  }
  for (const [fight, records] of Object.entries(after)) {
    const doc = { version: 1, source: 'unity/Tools~/probes-c7-3b.mjs', tables: { after: records } };
    writeFileSync(join(dir, fight, 'after.json'), `${JSON.stringify(doc, null, 2)}\n`);
  }
  execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--intent', dir], { stdio: 'inherit' });
}

/** The updateIntent stage records, in this process: the probe hooks, then this tool's, then the source. */
async function recordIntent(dir) {
  await import('./probe/register.mjs');
  register('./probes-c7-3b-hooks.mjs', import.meta.url, { data: { repoRoot: ROOT } });
  const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
  const { tablePaths, withTables } = await import('./probe/identity.mjs');
  const { corpus, loadSource } = await import('./probe/corpus.mjs');
  const S = { ...(await loadSource()), corpus };
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const record = (world) => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'step', undefined, FIELDS), PATHS)));
  const out = join(dir, INTENT.fight, 'intent');
  mkdirSync(out, { recursive: true });
  const index = [];
  let current = null;
  globalThis.__hacsIntent = (edge, world, fighter, dt) => {
    if (world.steps !== INTENT.step || !INTENT.fighters.includes(fighter.id)) return;
    if (edge === 'before') {
      const file = `step${INTENT.step}-fighter${fighter.id}-before.json`;
      writeFileSync(join(out, file), record(world));
      current = { step: INTENT.step, fighter: fighter.id, dt: bitsOf(dt), before: file };
      return;
    }
    current.after = sha(record(world));
    index.push(current);
    current = null;
  };
  const world = S.cases.duel('plate', 'tosei', 7);
  for (let step = 0; step < INTENT.step; step += 1) {
    S.thinkAll(world, 1 / 60);
    S.step(world, 1 / 60);
  }
  globalThis.__hacsIntent = undefined;
  const doc = { version: 1, source: 'unity/Tools~/probes-c7-3b.mjs: the duel, updateIntent', tables: { records: index } };
  writeFileSync(join(out, 'index.json'), `${JSON.stringify(doc, null, 2)}\n`);
}

const lf = (text) => text.replace(/\r\n/g, '\n');

async function main() {
  const intent = argument('--intent');
  if (intent) {
    await recordIntent(intent);
    return;
  }
  if (process.argv.includes('--check')) {
    const fresh = mkdtempSync(join(tmpdir(), 'probes-c7-3b-'));
    try {
      dumpInto(fresh);
      const want = files(fresh);
      const have = files(OUT);
      let same = JSON.stringify(want) === JSON.stringify(have);
      if (!same) console.error(`probes-c7-3b --check: the files differ: made ${want.join(', ')}; committed ${have.join(', ')}`);
      for (const file of want) {
        if (!have.includes(file)) continue;
        if (lf(readFileSync(join(fresh, file), 'utf8')) !== lf(readFileSync(join(OUT, file), 'utf8'))) {
          console.error(`probes-c7-3b --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'probes-c7-3b: up to date' : 'probes-c7-3b: OUT OF DATE (run node unity/Tools~/probes-c7-3b.mjs)');
      process.exitCode = same ? 0 : 1;
    } finally {
      rmSync(fresh, { recursive: true, force: true });
    }
    return;
  }
  const made = mkdtempSync(join(tmpdir(), 'probes-c7-3b-'));
  dumpInto(made);
  rmSync(OUT, { recursive: true, force: true });
  renameSync(made, OUT);
  console.log(`probes-c7-3b: ${files(OUT).length} files in ${relative(ROOT, OUT)}`);
}

await main();
