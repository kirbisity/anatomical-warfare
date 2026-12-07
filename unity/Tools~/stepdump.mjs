// Phase probes of the JS engine (unity/ENGINE-DESIGN.md 4.4, slice E0). Node 22, no change to src/: the probe hooks
// (probe/hooks.mjs) patch physics.js and the modules with step-time state as Node loads them, after checking each file's hash.
//
//   node unity/Tools~/stepdump.mjs --fight duel --steps 1,300 --out <dir> [--only <boundary>,...]
//       the probe root `{ world, engine, memo }` (probe/root.mjs) at every phase boundary of the chosen steps, one
//       JSON.stringify(snapshotWorld(root)) file each, plus `index.json` (what each file is, the events so far) and, for each step,
//       `world.json`: snapshotWorld(world) at the step's start (the source's own format). A boundary between two phases of one
//       level is one state: written once, both edges listed. Fights: duel, 2v2 (tools/snapshot.js's), staff (tools/oracle.js's
//       smash, parried), sarhu60 (tools/oracle.js BATTLES), scenario-<key> (every level of scenarios.js, scenarioWorld), animals
//       (gorilla against humanoid: fixed builds), battle-<key> (tools/oracle.js BATTLES at full size, TABLE_DUEL as the oracle sets it),
//       corpus-<key> (E4a: every fight of the census corpus, probe/corpus.mjs, its key's `:` as `-`: corpus-ride-knight, corpus-story-ulsan),
//       mech-<key> (B8: a fight per mechanism, probe/mechanisms.mjs: mech-gun, mech-cannon, mech-torch, mech-ladder, mech-brush).
//       A probe record's root is `{ world, engine, memo, tables }`: `tables` lists the rows that ARE table objects, with their paths
//       (probe/identity.mjs, slice E2), so the C# codec binds exactly those to its Tables. world.json has no such list (the source's format).
//   node unity/Tools~/stepdump.mjs --fixtures
//       the committed set: a few boundaries of the duel's steps 2 and 300 into unity/Assets/Hacs/Sim/Tests/Probes~/duel, and
//       Tests/Golden/step-order.json (the phases one real step fired, in order). Byte-identical on a rerun.
//   node unity/Tools~/stepdump.mjs --inert
//       the hooks change nothing: the duel and the 2v2 fought 300 steps unhooked, hooked with no probe, and hooked with a probe
//       snapshotting at every boundary all end with the same worldHash and the same snapshot (sha256). Exit 1 if not.
//
// Boundary names: `<edge>:<level>:<phase>`, edge before|after, level step|substep, phase StepPhase/SubstepPhase with a small first
// letter (Stepping.cs). The engine fields a record holds are those whose [Lives] lifetime the boundary dumps (probe-fields.json).

import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { writeGeneratedFile } from './genfile.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};
const sha = (text) => createHash('sha256').update(text).digest('hex');

/**
 * The fights, as their tools set them up; `drive` runs `steps` steps (think then step, 1/60 s) after any set piece. `wanted`: the fight asked
 * for (a corpus fight is built only when it is the one).
 */
function fights(S, wanted = '') {
  const loop = (world, steps) => {
    for (let index = 0; index < steps; index += 1) {
      S.thinkAll(world, 1 / 60);
      S.step(world, 1 / 60);
    }
  };
  // E1: every level as scenarios.js scenarioWorld builds it (`--fight scenario-carrhae`: the name is a directory), and an animal
  // against a robot.
  const levels = Object.fromEntries(Object.keys(S.SCENARIOS).map((key) => [`scenario-${key}`,{ make: () => S.scenarioWorld(key, 1), drive: loop }]));
  // E2: the oracle's battles as tools/oracle.js:178-186 runs them (TABLE_DUEL on for a table battle, while it is made and fought).
  const battle = (spec) => ({
    make: () => {
      S.TABLE_DUEL.enabled = spec.table;
      return S.cases.scaledBattle(spec.battle, spec.men, 1);
    },
    drive: (world, steps) => {
      try {
        loop(world, steps);
      } finally {
        S.TABLE_DUEL.enabled = false;
      }
    },
  });
  const battles = Object.fromEntries(S.oracle.BATTLES.map((spec) => [`battle-${spec.key}`, battle(spec)]));
  // E4a: every fight of the census corpus (probe/corpus.mjs), `corpus-<key>` with the key's `:` as `-` (`corpus-ride-knight`), made and
  // driven as the census runs it (its own driver: think and step, the page's stepSim, a set piece), cut short after the last step asked for.
  const corpusKey = wanted.startsWith('corpus-') ? wanted.slice('corpus-'.length).replace(/-/g, ':') : null;
  const corpusFights = Object.fromEntries((corpusKey ? S.corpus(S, corpusKey) : []).map((fight) => [`corpus-${fight.key.replace(/:/g, '-')}`, {
    make: () => {
      S.TABLE_DUEL.enabled = Boolean(fight.table);
      return fight.make();
    },
    drive: (world) => {
      try {
        fight.drive(world);
      } catch (error) {
        if (error !== CUT) throw error;
      } finally {
        S.TABLE_DUEL.enabled = false;
      }
    },
    cut: true,
  }]));
  // B8: a fight per mechanism (probe/mechanisms.mjs), `mech-<key>` (`mech-ladder`), driven as ORC drives it, cut short alike.
  const mechKey = wanted.startsWith('mech-') ? wanted.slice('mech-'.length) : null;
  const mechFights = Object.fromEntries((mechKey ? S.mechanisms(S, mechKey) : []).map((fight) => [`mech-${fight.key}`, {
    make: () => fight.make(),
    drive: (world) => {
      try {
        fight.drive(world);
      } catch (error) {
        if (error !== CUT) throw error;
      }
    },
    cut: true,
  }]));
  return {
    ...levels,
    ...battles,
    ...corpusFights,
    ...mechFights,
    animals: { make: () => S.cases.duel('gorilla', 'humanoid', 1), drive: loop },
    duel: { make: () => S.cases.duel('plate', 'tosei', 7), drive: loop },
    '2v2': { make: () => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7), drive: loop },
    sarhu60: { make: () => S.cases.scaledBattle('sarhu', 60, 1), drive: loop },
    staff: {
      make: () => S.cases.duel(S.oracle.STAFF_SMASH.monk, S.oracle.STAFF_SMASH.knight, 1),
      drive: (world, steps) => {
        // tools/oracle.js:156-165 (gap 1.5, the knight parrying), then steps of the same think.
        const [monk] = world.fighters;
        const think = (current, dt) => S.thinkAll(current, dt, new Set([monk.id]));
        S.placeFighter(world.fighters[0], -0.75, 0);
        S.placeFighter(world.fighters[1], 0.75, 0);
        S.advance(world, 0.3, think);
        monk.cooldown = 9;
        S.throwPunch(world, monk, 'staffSmash', 'head');
        for (let index = 0; index < steps; index += 1) {
          think(world, 1 / 60);
          S.step(world, 1 / 60);
        }
      },
    },
  };
}

/** Thrown from the probe after the last step a corpus fight is dumped at: its driver runs on to its own length otherwise. */
const CUT = Symbol('stepdump: the last step asked for is done');

async function source(wanted = '') {
  const { corpus, loadSource } = await import('./probe/corpus.mjs');
  const S = { ...(await loadSource()), corpus };
  // (B8's fights, probe/mechanisms.mjs: their own modules loaded only for one of them)
  if (wanted.startsWith('mech-')) {
    const { mechanisms, mechanismModules } = await import('./probe/mechanisms.mjs');
    Object.assign(S, { mechanisms, mech: await mechanismModules() });
  }
  return S;
}

/** Dump the chosen steps' boundaries of one fight into `dir`. `only`: boundary names to keep (all if absent). */
async function dump({ fight, steps, dir, only }) {
  await import('./probe/register.mjs');
  const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
  const { tablePaths, withTables } = await import('./probe/identity.mjs');
  const S = await source(fight);
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const setup = fights(S, fight)[fight];
  if (!setup) throw new Error(`stepdump: no fight ${fight}`);
  const world = setup.make();
  const wanted = new Set(steps);
  const last = Math.max(...steps);
  const index = [];
  const order = [];
  let step = 0;
  let substep = -1;
  let previous = null;
  let seq = 0;
  // A boundary name, or the name at one substep (`after:substep:contacts@0`).
  const keep = (name, at) => !only || only.has(name) || only.has(`${name}@${at}`);
  // index.json is text (the snapshot files are one line each): written again in the line endings it had (a clean rerun leaves git clean).
  const indexFile = join(dir, fight, 'index.json');
  const indexCrlf = existsSync(indexFile) && readFileSync(indexFile, 'utf8').includes('\r\n');
  rmSync(join(dir, fight), { recursive: true, force: true });
  globalThis.__hacsProbe = (edge, level, phase, probed, locals) => {
    if (probed !== world) return;
    if (edge === 'before' && level === 'step' && phase === 'begin') {
      step += 1;
      seq = 0;
      previous = null;
      if (wanted.has(step)) {
        mkdirSync(join(dir, fight, `step${step}`), { recursive: true });
        writeFileSync(join(dir, fight, `step${step}`, 'world.json'), JSON.stringify(S.snapshotWorld(world)));
      }
    }
    if (level === 'substep' && edge === 'before' && phase === 'horses') substep = locals().substep;
    if (level === 'step') substep = -1;
    const name = `${edge}:${level}:${phase}`;
    if (step === 1) order.push({ name, substep });
    if (!wanted.has(step)) return;
    const entry = { step, substep, boundary: name, events: world.events.length };
    // An `after` then a `before` of the same level with nothing between them are one state.
    if (previous?.file && edge === 'before' && previous.edge === 'after' && previous.level === level) entry.file = previous.file;
    else if (keep(name, substep)) {
      const file = `step${step}/${String(seq).padStart(3, '0')}-${substep >= 0 ? `sub${substep}-` : ''}${edge}-${phase}.json`;
      writeFileSync(join(dir, fight, file), JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, level, locals?.(), FIELDS), PATHS))));
      entry.file = file;
      entry.from = level === 'substep' ? 'Substep' : 'Step';
    }
    seq += 1;
    previous = { edge, level, file: entry.file };
    if (entry.file && keep(name, substep)) index.push(entry);
    if (setup.cut && step === last && edge === 'after' && level === 'step' && phase === 'end') throw CUT;
  };
  setup.drive(world, last);
  globalThis.__hacsProbe = undefined;
  const indexText = `${JSON.stringify({ fight, steps, records: index }, null, 1)}\n`;
  writeFileSync(indexFile, indexCrlf ? indexText.replace(/\n/g, '\r\n') : indexText);
  return order;
}

/** The phases one real step fired, in order: the step's, and one substep's (the first). */
function stepOrder(order) {
  const step = order.filter((entry) => entry.name.startsWith('before:step:')).map((entry) => entry.name.split(':')[2]);
  const substep = order.filter((entry) => entry.name.startsWith('before:substep:') && entry.substep === 0).map((entry) => entry.name.split(':')[2]);
  const substeps = new Set(order.filter((entry) => entry.substep >= 0).map((entry) => entry.substep)).size;
  for (const name of order.map((entry) => entry.name)) {
    const [edge, level, phase] = name.split(':');
    if (edge === 'after' && !(level === 'step' ? step : substep).includes(phase)) throw new Error(`stepdump: ${name} without a before`);
  }
  return { step, substep, substeps, fired: order.length };
}

// The committed fixture set (unity/Assets/Hacs/Sim/Tests/Probes~): small enough to commit, wide enough to bind every step-time
// engine field and the substep's: the whole-step edges, a step phase, the substep edges of the first and last substeps.
const FIXTURE_BOUNDARIES = [
  'before:step:begin', 'after:step:physicalMen', 'before:substep:horses@0', 'after:substep:contacts@0', 'after:substep:crashQueue@7', 'after:step:end',
];

async function fixtures() {
  const dir = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~');
  const order = await dump({ fight: 'duel', steps: [2, 300], dir, only: new Set(FIXTURE_BOUNDARIES) });
  // The golden harness's file shape (golden/run.mjs writeGolden), with this script as its source.
  const golden = { version: 1, source: 'unity/Tools~/stepdump.mjs --fixtures', tables: stepOrder(order) };
  writeGeneratedFile(join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Golden', 'step-order.json'), `${JSON.stringify(golden, null, 2)}\n`, { generator: 'stepdump.mjs --fixtures' });
}

/** worldHash and the snapshot's sha256 after `steps`, in this process, as `mode` says: plain | hooked | probed. */
async function inertRun(fight, steps, mode) {
  if (mode !== 'plain') await import('./probe/register.mjs');
  const S = await source();
  const world = fights(S, fight)[fight].make();
  let boundaries = 0;
  if (mode === 'probed') {
    const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
    const { tablePaths, withTables } = await import('./probe/identity.mjs');
    const FIELDS = readProbeFields();
    const PATHS = await tablePaths();
    globalThis.__hacsProbe = (edge, level, phase, probed, locals) => {
      boundaries += 1;
      JSON.stringify(S.snapshotWorld(withTables(probeRoot(probed, level, locals?.(), FIELDS), PATHS)));
    };
  }
  fights(S, fight)[fight].drive(world, steps);
  return { hash: S.worldHash(world), snapshot: sha(JSON.stringify(S.snapshotWorld(world))), boundaries, hooked: Boolean(globalThis.__hacsState) };
}

async function inert() {
  let same = true;
  for (const [fight, steps] of [['duel', 300], ['2v2', 300]]) {
    const runs = {};
    for (const mode of ['plain', 'hooked', 'probed']) {
      runs[mode] = JSON.parse(execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--inert-run', fight, String(steps), mode], { encoding: 'utf8', maxBuffer: 1 << 26 }));
    }
    const ok = runs.plain.hash === runs.hooked.hash && runs.plain.hash === runs.probed.hash && runs.plain.snapshot === runs.hooked.snapshot && runs.plain.snapshot === runs.probed.snapshot
      && !runs.plain.hooked && runs.hooked.hooked && runs.probed.boundaries > 0;
    same &&= ok;
    console.log(`${fight} ${steps} steps: plain ${runs.plain.hash} ${runs.plain.snapshot.slice(0, 12)}; hooked ${runs.hooked.hash} ${runs.hooked.snapshot.slice(0, 12)}; probed at ${runs.probed.boundaries} boundaries ${runs.probed.hash} ${runs.probed.snapshot.slice(0, 12)}: ${ok ? 'SAME' : 'DIFFERENT'}`);
  }
  process.exit(same ? 0 : 1);
}

if (process.argv.includes('--inert-run')) {
  const at = process.argv.indexOf('--inert-run');
  const [fight, steps, mode] = process.argv.slice(at + 1);
  console.log(JSON.stringify(await inertRun(fight, Number(steps), mode)));
} else if (process.argv.includes('--inert')) await inert();
else if (process.argv.includes('--fixtures')) await fixtures();
else {
  const fight = argument('--fight') ?? 'duel';
  const steps = (argument('--steps') ?? '1').split(',').map(Number);
  const dir = argument('--out');
  if (!dir) throw new Error('stepdump: --out <dir> (the committed fixtures are --fixtures)');
  const only = argument('--only') ? new Set(argument('--only').split(',')) : null;
  const order = await dump({ fight, steps, dir, only });
  writeFileSync(join(dir, fight, 'step-order.json'), `${JSON.stringify(stepOrder(order), null, 1)}\n`);
}
