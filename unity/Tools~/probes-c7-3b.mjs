// Phase probes for slice C7.3b (intent): the JS engine's state before and after its step phases ChooseDetail (physics.js:5119), PhysicalMen
// (:5120-5123), Proxies (:5195-5207) and Blocks (:5236), as stepdump.mjs records them, and before and after one man's updateIntent (:3350, the
// Prelude's intent stage, by this tool's own load hook, probes-c7-3b-hooks.mjs), for IntentPhaseTests (load the before, run it, compare).
//
//   node unity/Tools~/probes-c7-3b.mjs           writes unity/Assets/Hacs/Sim/Tests/Probes~/c7-3b/
//   node unity/Tools~/probes-c7-3b.mjs --check   writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//   node unity/Tools~/probes-c7-3b.mjs --intent <dir>   the updateIntent stage records only, into <dir> (what the modes above run, in a process of its own)
//   node unity/Tools~/probes-c7-3b.mjs --stages <dir> --fight <duel|2v2|staff|riders>   part 2's stage records of one fight (throwPunch,
//       perform, holdGuard, applyDefence, runCarry: recordStages), into <dir>/<fight>/stages (each fight a process of its own)
//   node unity/Tools~/probes-c7-3b.mjs --aimed <dir> --fight <duel|2v2|staff> [--pick <json>]   the aimed throwPunch records of one fight
//       (recordAimed), into <dir>/<fight>/aimed (each blow made again in a process of its own: --pick)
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
  for (const fight of Object.keys(STAGES)) execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--stages', dir, '--fight', fight], { stdio: 'inherit' });
  for (const fight of Object.keys(AIMED)) execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--aimed', dir, '--fight', fight], { stdio: 'inherit' });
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

/**
 * Part 2's stage records: per fight, the first call of each stage that does its work (a top-level call: one the AI or the source makes, not
 * one inside another of these), its JS state before (whole) and the sha256 of after, and its arguments (numbers by their bits).
 *   throwPunch  a strike begun (made true)          perform    a defence or move begun (made true)
 *   holdGuard   the guard put up or re-aimed         applyDefence  a defence under way (fighter.defence set), on updateIntent's intent
 *   runCarry    the free hands swung (carry >= 0.02 after), on updateIntent's intent
 * A pose's record holds the intent being built at fighter.intent (put there for the record only, then the man's own put back): the C# test
 * runs the pose on the loaded fighter.intent.
 */
const STAGES = {
  duel: { steps: 600, stages: ['throwPunch', 'perform', 'holdGuard', 'applyDefence'] },
  '2v2': { steps: 400, stages: ['perform', 'applyDefence'] },
  staff: { steps: 120, stages: ['throwPunch'] },
  riders: { steps: 240, stages: ['runCarry'] },
};
const FIELD = { halfX: 30, halfZ: 20 };

/** The fights as stepdump.mjs makes and drives them (riders: probes-c7-5b.mjs's, test/mounted.test.js:376 at seed 21). */
function stageFight(S, PRESETS, fight) {
  const loop = (world, steps, think = (current, dt) => S.thinkAll(current, dt)) => {
    for (let index = 0; index < steps; index += 1) {
      think(world, 1 / 60);
      S.step(world, 1 / 60);
    }
  };
  const rider = (key) => ({ ...structuredClone(PRESETS[key]), mounted: true });
  if (fight === 'duel') return { make: () => S.cases.duel('plate', 'tosei', 7), drive: (world, steps) => loop(world, steps) };
  if (fight === '2v2') return { make: () => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7), drive: (world, steps) => loop(world, steps) };
  if (fight === 'riders') {
    return { make: () => S.createWorld([{ inputs: rider('knight'), corner: 'red' }, { inputs: rider('saladin'), corner: 'blue' }], { seed: 21, arena: FIELD }), drive: (world, steps) => loop(world, steps) };
  }
  if (fight === 'staff') {
    return {
      make: () => S.cases.duel(S.oracle.STAFF_SMASH.monk, S.oracle.STAFF_SMASH.knight, 1),
      drive: (world, steps) => {
        const [monk] = world.fighters;
        const think = (current, dt) => S.thinkAll(current, dt, new Set([monk.id]));
        S.placeFighter(world.fighters[0], -0.75, 0);
        S.placeFighter(world.fighters[1], 0.75, 0);
        S.advance(world, 0.3, think);
        monk.cooldown = 9;
        S.throwPunch(world, monk, 'staffSmash', 'head');
        loop(world, steps, think);
      },
    };
  }
  throw new Error(`probes-c7-3b: no stage fight ${fight}`);
}

const bitsOrNull = (x) => (typeof x === 'number' ? bitsOf(x) : null);

/** The arguments of a stage call as the C# test reads them (a man by his id, a number by its bits). */
function stageArgs(stage, args) {
  if (stage === 'throwPunch') {
    const o = args.options ?? {};
    return { type: args.type, zone: args.zone ?? null, heavy: Boolean(o.heavy), at: o.at ? o.at.map(bitsOf) : null, riposte: Boolean(o.riposte), coil: bitsOf(o.coil ?? 0), gap: Boolean(o.gap), man: o.man?.id ?? null };
  }
  if (stage === 'perform') {
    const o = args.options ?? {};
    return { name: args.name, side: bitsOrNull(o.side), from: o.from ?? null, held: Boolean(o.held) };
  }
  return { striker: args.striker?.id ?? null };
}

/** The stage records of one fight, in this process: the probe hooks, then this tool's, then the source. */
async function recordStages(dir, fight) {
  await import('./probe/register.mjs');
  register('./probes-c7-3b-hooks.mjs', import.meta.url, { data: { repoRoot: ROOT } });
  const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
  const { tablePaths, withTables } = await import('./probe/identity.mjs');
  const { corpus, loadSource } = await import('./probe/corpus.mjs');
  const { PRESETS } = await import('../../src/body.js');
  const S = { ...(await loadSource()), corpus };
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const record = (world) => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'step', undefined, FIELDS), PATHS)));
  const placed = (world, fighter, intent) => {
    const own = fighter.intent;
    fighter.intent = intent;
    try {
      return record(world);
    } finally {
      fighter.intent = own;
    }
  };
  const { steps, stages } = STAGES[fight];
  const wanted = new Set(stages);
  const out = join(dir, fight, 'stages');
  mkdirSync(out, { recursive: true });
  const index = [];
  const keep = (entry, before, after) => {
    const file = `${entry.stage}-step${entry.step}-fighter${entry.fighter}-before.json`;
    writeFileSync(join(out, file), before);
    index.push({ ...entry, before: file, after: sha(after) });
    // (HACS_C73B_RECORDS=DIR: the record after too, for a failing C# row to be read against: IntentPhaseTests, the same variable.)
    if (process.env.HACS_C73B_RECORDS) {
      mkdirSync(process.env.HACS_C73B_RECORDS, { recursive: true });
      writeFileSync(join(process.env.HACS_C73B_RECORDS, `${fight}-${file.replace('-before.json', '-after.json')}`), after);
    }
    wanted.delete(entry.stage);
  };
  let depth = 0;
  const open = [];
  globalThis.__hacsStage = (edge, stage, world, fighter, args, made) => {
    if (edge === 'before') {
      depth += 1;
      open.push(depth === 1 && wanted.has(stage) ? { before: record(world), defence: fighter.defence } : null);
      return;
    }
    depth -= 1;
    const pending = open.pop();
    if (!pending || !wanted.has(stage)) return;
    const worked = stage === 'holdGuard' ? fighter.defence !== pending.defence : made === true;
    if (!worked) return;
    keep({ stage, step: world.steps ?? 0, fighter: fighter.id, args: stageArgs(stage, args), made: made ?? null }, pending.before, record(world));
  };
  let pose = null;
  globalThis.__hacsPose = (edge, stage, world, fighter, intent, dt) => {
    if (!wanted.has(stage)) return;
    if (edge === 'before') {
      pose = stage === 'applyDefence' && !fighter.defence ? null : placed(world, fighter, intent);
      return;
    }
    const before = pose;
    pose = null;
    if (before === null || (stage === 'runCarry' && !(fighter.carry >= 0.02))) return;
    keep({ stage, step: world.steps ?? 0, fighter: fighter.id, dt: bitsOf(dt) }, before, placed(world, fighter, intent));
  };
  const setup = stageFight(S, PRESETS, fight);
  const world = setup.make();
  setup.drive(world, steps);
  globalThis.__hacsStage = undefined;
  globalThis.__hacsPose = undefined;
  if (wanted.size > 0) console.error(`probes-c7-3b: ${fight}: no call found in ${steps} steps for ${[...wanted].join(', ')}`);
  const doc = { version: 1, source: `unity/Tools~/probes-c7-3b.mjs: ${fight}, the stages`, tables: { records: index } };
  writeFileSync(join(out, 'index.json'), `${JSON.stringify(doc, null, 2)}\n`);
}

/**
 * The aimed stage (C7.3b's fix round, REVIEW-2 D1): throwPunch with `at` given, the one path of it that runs in the C# today (its man is
 * manNear's, its mark the place: neither opponentFor nor aimPoint, TA7's). No call in these fights gives `at` (the player's, a finisher's,
 * a low strike's, a weapon art's into the air), and the AI's own calls are made inside thinkAll, whose record the C# cannot load
 * (engine.ai.headcount: needs/c7-3b.md). So each blow the AI begins (a top-level throwPunch, made true) is found in a first run, and
 * made again: the fight run afresh in a process of its own to the start of that blow's think (no headcount), its state recorded, and
 * throwPunch called with the blow's own type, zone and options and `at` the place it aims at (aimPoint of his man at the zone, as the
 * source's own call would). Kept per fight: the first blow of each move, up to AIMED.picks of them; its before record, its arguments,
 * made, the man's stamina before and after, punch.drain, rng.state before and after (by bits), and the sha256 of the after record.
 */
const AIMED = {
  duel: { steps: 600, picks: 2 },
  '2v2': { steps: 400, picks: 2 },
  staff: { steps: 120, picks: 2 },
};
/** The line a --pick process prints its index entry on (after anything the source prints). */
const AIMED_ENTRY = 'aimed entry: ';

/** The source, its hooks and the record of a world, in this process (the probe hooks, then this tool's, then the source). */
async function hooked() {
  await import('./probe/register.mjs');
  register('./probes-c7-3b-hooks.mjs', import.meta.url, { data: { repoRoot: ROOT } });
  const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
  const { tablePaths, withTables } = await import('./probe/identity.mjs');
  const { corpus, loadSource } = await import('./probe/corpus.mjs');
  const { PRESETS } = await import('../../src/body.js');
  const S = { ...(await loadSource()), corpus };
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const record = (world) => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'step', undefined, FIELDS), PATHS)));
  return { S, PRESETS, record };
}

/** The fight driven with its thinkAll counted (`tick`: the calls so far); `stopAt`: thrown out of at the start of that tick's think. */
const STOP = Symbol('stop');
function countedFight(S, PRESETS, fight, counter, stopAt = null) {
  const thinkAll = (world, dt, playerIds) => {
    if (counter.tick + 1 === stopAt) throw STOP;
    counter.tick += 1;
    counter.thinking = true;
    try {
      return S.thinkAll(world, dt, playerIds);
    } finally {
      counter.thinking = false;
    }
  };
  return stageFight({ ...S, thinkAll }, PRESETS, fight);
}

/** The blows to make again: the first top-level throwPunch begun inside the think, of each move, up to AIMED.picks. */
async function recordAimed(dir, fight) {
  const { S, PRESETS } = await hooked();
  const counter = { tick: 0, thinking: false };
  const picks = [];
  let depth = 0;
  globalThis.__hacsStage = (edge, stage, world, fighter, args, made) => {
    depth += edge === 'before' ? 1 : -1;
    if (edge !== 'after' || depth !== 0 || stage !== 'throwPunch' || made !== true || !counter.thinking) return;
    if (picks.length >= AIMED[fight].picks || picks.some((pick) => pick.type === args.type)) return;
    const o = args.options ?? {};
    if (o.at || o.man) return;
    picks.push({ tick: counter.tick, fighter: fighter.id, target: fighter.punch.target, type: args.type, zone: args.zone ?? null, heavy: Boolean(o.heavy), riposte: Boolean(o.riposte), coil: o.coil ?? 0, gap: Boolean(o.gap) });
  };
  const setup = countedFight(S, PRESETS, fight, counter);
  setup.drive(setup.make(), AIMED[fight].steps);
  globalThis.__hacsStage = undefined;
  if (picks.length === 0) throw new Error(`probes-c7-3b: ${fight}: no blow begun in the think in ${AIMED[fight].steps} steps`);
  const out = join(dir, fight, 'aimed');
  mkdirSync(out, { recursive: true });
  const made = (pick) => execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--aimed', dir, '--fight', fight, '--pick', JSON.stringify(pick)], { encoding: 'utf8' });
  const index = picks.map((pick) => JSON.parse(made(pick).split('\n').find((line) => line.startsWith(AIMED_ENTRY)).slice(AIMED_ENTRY.length)));
  const doc = { version: 1, source: `unity/Tools~/probes-c7-3b.mjs: ${fight}, throwPunch with \`at\` given`, tables: { records: index } };
  writeFileSync(join(out, 'index.json'), `${JSON.stringify(doc, null, 2)}\n`);
}

/** One blow made again (recordAimed): its before record written, its index entry printed. */
async function recordAimedPick(dir, fight, pick) {
  const { S, PRESETS, record } = await hooked();
  const counter = { tick: 0, thinking: false };
  const setup = countedFight(S, PRESETS, fight, counter, pick.tick);
  const world = setup.make();
  try {
    setup.drive(world, AIMED[fight].steps);
    throw new Error(`probes-c7-3b: ${fight}: tick ${pick.tick} never came`);
  } catch (stop) {
    if (stop !== STOP) throw stop;
  }
  const man = world.fighters[pick.fighter];
  const spec = S.PUNCHES[pick.type];
  const at = S.aimPoint(world.fighters[pick.target], spec.zones.includes(pick.zone) ? pick.zone : spec.zones[0], spec);
  const options = { heavy: pick.heavy, at, riposte: pick.riposte, coil: pick.coil, gap: pick.gap };
  const before = record(world);
  const stamina = man.stamina;
  const rng = world.rng.state;
  const made = S.throwPunch(world, man, pick.type, pick.zone, options);
  const after = record(world);
  const file = `throwPunch-tick${pick.tick}-fighter${pick.fighter}-before.json`;
  writeFileSync(join(dir, fight, 'aimed', file), before);
  const entry = {
    stage: 'throwPunch', tick: pick.tick, step: world.steps ?? 0, fighter: pick.fighter, args: stageArgs('throwPunch', { type: pick.type, zone: pick.zone, options }), made,
    stamina: { before: bitsOf(stamina), after: bitsOf(man.stamina) }, drain: made ? bitsOf(man.punch.drain) : null, rng: { before: rng, after: world.rng.state },
    before: file, after: sha(after),
  };
  process.stdout.write(`\n${AIMED_ENTRY}${JSON.stringify(entry)}\n`);
}

const lf = (text) => text.replace(/\r\n/g, '\n');

async function main() {
  const intent = argument('--intent');
  if (intent) {
    await recordIntent(intent);
    return;
  }
  const aimed = argument('--aimed');
  if (aimed) {
    const pick = argument('--pick');
    if (pick) await recordAimedPick(aimed, argument('--fight'), JSON.parse(pick));
    else await recordAimed(aimed, argument('--fight'));
    return;
  }
  const stages = argument('--stages');
  if (stages) {
    await recordStages(stages, argument('--fight'));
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
