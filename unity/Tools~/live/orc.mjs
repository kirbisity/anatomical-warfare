// ORC's recorder (slice ORC, the whole-step parity gate): the JS world around chosen steps of a real fight, written as probe records for the
// C# step runner (unity/dotnet-sim/orc, Sim/Tests/Orc). Node 22, no change to src/. The probe hooks (../probe/hooks.mjs: the frozen source's
// file hashes checked, a call at every phase boundary of stepWorld) must be registered before the source loads: `node --import
// ./unity/Tools~/probe/register.mjs ...`, or this file's CLI, which registers them itself.
//
// For each chosen step k (the k-th stepWorld of the fight's world, counted from the moment the recorder is armed, 1-based):
//   step<k>/think.json             the world before the think (the probe root at Carried: what C8's think parity starts from); written by
//                                  the driver's think wrapper or livesim's hook, absent where the driver thinks inside the source (stepSim)
//   step<k>/000-before-begin.json  the probe root { world, engine, memo, tables } at before:step:begin (the Step lifetime and up): the
//                                  world after the think, the C# step's input
//   step<k>/NNN-after-end.json     the same at after:step:end: what the C# step must make, bit for bit
//   step<k>/NNN-<edge>-<phase>.json  with `walk`: every step-level boundary between (an `after` and the next `before` are one state, one file),
//                                  so the runner can name the first phase whose world differs, and run each phase alone from the JS's world
// and <fight>/index.json: the fight, its driver, dt, and per step its files, events before and after, the new events' kinds, worldHash before
// and after (sim.js worldHash).
//
//   node unity/Tools~/live/orc.mjs --fight duel-sengoku --steps 1,2,300 --out DIR [--walk | --walk-steps 1,300]   record one fight (here)
//   node unity/Tools~/live/orc.mjs --scout --fight duel-sengoku                               its steps and the events of each, as JSON
//   node unity/Tools~/live/orc.mjs --corpus --out DIR [--walk] [--only a,b]                   the ORC corpus: each fight scouted, its steps
//                                                                                             chosen (early, every Nth, each event kind's first,
//                                                                                             the end), recorded, each in a process of its own
//   node unity/Tools~/live/orc.mjs --inert                                                    the recorder changes nothing (exit 1 if it does)
//   node unity/Tools~/live/orc.mjs --live --fight duel-sengoku --steps ... --out DIR          records through the sidecar (livesim.mjs's `probe`
//                                                                                             start field; the hooks by --import), as Unity drives
//                                                                                             it, into DIR/live-<fight>; run twice, with and without
//                                                                                             the probe, and the recordings' hashes compared (exit 1)
//   node unity/Tools~/live/orc.mjs --table --out DIR [--walk]                                  corpus, then the C# runner, then TABLE.md
//   node unity/Tools~/live/orc.mjs --check --out DIR [--only a,b]                              the recorded corpus in DIR (its corpus.json) recorded
//                                                                                             again, each fight at its steps and walk, and every
//                                                                                             file compared byte for byte (exit 1 if any differs)
//   node unity/Tools~/live/orc.mjs --counts [--only a,b] [--length 600] [--counts-out FILE]    B8: the mechanism modules' calls in each fight's
//                                                                                             first steps (probe/counts.mjs: how often each
//                                                                                             function ran, from which step), and the same
//                                                                                             fight's hash without the counters (exit 1 if not
//                                                                                             the same); MECHANISMS by default
//
// Module API (importable alone, after the hooks are registered; C8's think parity builds on it):
//   orcRecorder(S, { dir, fight, steps, walk, cut, driver }) -> { arm(world), think(world), step, log, done() }   S: hrpl.mjs loadSource()
//   liveOrc(S) -> (probe, world, key) => recorder | null      (livesim's hook)
//   chooseSteps(log, { every, most }), CORPUS, CUT
//
// Fights: the replays' setups (replay.mjs fights: duel, staff, 2v2, mounted, sarhu60, duel-field, duel-sengoku, duel-colosseum: made as the
// recorder makes them, then think and step at 1/60 s), the census corpus's (probe/corpus.mjs, `corpus-<key>` with the key's `:` as `-`,
// driven by its own driver and cut after the last step asked for), and B8's mechanisms (probe/mechanisms.mjs, `mech-<key>`, the same way).

import { execFileSync, spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..', '..');
const SELF = fileURLToPath(import.meta.url);
const sha = (text) => createHash('sha256').update(text).digest('hex');

/** Thrown from the probe after the last step asked for: a corpus fight's driver runs on to its own length otherwise. */
export const CUT = Symbol('orc: the last step asked for is done');

/**
 * The recorder. `S`: the source (hrpl.mjs loadSource); `dir`: where `<fight>/` goes; `steps`: the steps to write (none: only count and log
 * events, the scout); `walk`: every step-level boundary too; `cut`: throw CUT after the last step's end. Arm it with the fight's world;
 * `think(world)` before each think; `done()` writes index.json and lets the probe go.
 */
export async function orcRecorder(S, options) {
  return recorderOf(await orcContext(S), options);
}

/** What every record needs, read once: the probe root's fields, the table objects' paths. Needs the hooks. */
async function orcContext(S) {
  if (!globalThis.__hacsState) throw new Error('orc: the probe hooks are not registered (node --import ./unity/Tools~/probe/register.mjs, before the source loads)');
  const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
  const { tablePaths, withTables } = await import('../probe/identity.mjs');
  return { S, probeRoot, withTables, FIELDS: readProbeFields(), PATHS: await tablePaths() };
}

function recorderOf({ S, probeRoot, withTables, FIELDS, PATHS }, { dir = null, fight, steps = [], walk = false, cut = false, driver = 'replay', dt = 1 / 60 }) {
  const wanted = new Set(steps);
  // (`walk`: true for every step written, or a list of the steps whose every boundary is written: a battle's records are large)
  const walked = walk === true ? wanted : new Set(walk || []);
  const last = steps.length ? Math.max(...steps) : Infinity;
  const record = (world, level, locals) => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, level, locals, FIELDS), PATHS)));
  const fightDir = dir ? join(dir, fight) : null;
  if (fightDir) rmSync(fightDir, { recursive: true, force: true });
  const log = [];
  const index = [];
  let world = null;
  let step = 0;
  let entry = null;
  let seq = 0;
  let previous = null;
  const write = (file, text) => {
    mkdirSync(dirname(join(fightDir, file)), { recursive: true });
    writeFileSync(join(fightDir, file), text);
  };
  const probe = (edge, level, phase, probed, locals) => {
    if (probed !== world || level !== 'step') return;
    if (edge === 'before' && phase === 'begin') {
      step += 1;
      seq = 0;
      previous = null;
      entry = { step, events: [world.events.length], hash: [S.worldHash(world)], time: world.time };
      if (wanted.has(step)) {
        entry.think = existsSync(join(fightDir, `step${step}`, 'think.json')) ? `step${step}/think.json` : null;
        entry.boundaries = [];
      }
    }
    if (wanted.has(step)) {
      const name = `${edge}:${level}:${phase}`;
      const ends = (edge === 'before' && phase === 'begin') || (edge === 'after' && phase === 'end');
      if (walked.has(step) || ends) {
        // An `after` and the next `before` with nothing between are one state: one file, both names.
        let file;
        if (walked.has(step) && previous && edge === 'before' && previous.edge === 'after') file = previous.file;
        else {
          file = `step${step}/${String(seq).padStart(3, '0')}-${edge}-${phase}.json`;
          write(file, record(world, level, locals?.()));
          seq += 1;
        }
        entry.boundaries.push({ boundary: name, file });
        if (edge === 'before' && phase === 'begin') entry.before = file;
        if (edge === 'after' && phase === 'end') entry.after = file;
        previous = { edge, file };
      }
    }
    if (edge === 'after' && phase === 'end') {
      entry.events.push(world.events.length);
      entry.hash.push(S.worldHash(world));
      entry.dt = world.lastDt;
      entry.worldSteps = world.steps;
      entry.kinds = [...new Set(world.events.slice(entry.events[0]).map((event) => event.kind))];
      log.push({ step, kinds: entry.kinds, verdict: Boolean(world.verdict), winner: S.boutWinner?.(world) ?? null });
      if (wanted.has(step)) index.push(entry);
      entry = null;
      if (cut && step >= last) throw CUT;
    }
  };
  return {
    arm(made) {
      world = made;
      globalThis.__hacsProbe = probe;
    },
    /** Before the think of the next step: the world as the think finds it (Carried: what lives between steps). */
    think(thinking) {
      if (thinking !== world || !fightDir || !wanted.has(step + 1)) return;
      write(`step${step + 1}/think.json`, record(world, 'between', undefined));
    },
    get step() { return step; },
    log,
    done() {
      globalThis.__hacsProbe = undefined;
      if (fightDir) writeFileSync(join(fightDir, 'index.json'), `${JSON.stringify({ version: 1, fight, driver, dt, walk, steps: index }, null, 1)}\n`);
      return { log, index };
    },
  };
}

/**
 * Livesim's hook, made once at its load when the hooks are registered: `(probe, world, key)` -> a recorder armed on the bout's world for a
 * start's `probe: { dir, steps, walk, fight }`, or null when the start asks for none.
 */
export async function liveOrc(S) {
  const context = await orcContext(S);
  return (probe, world, key) => {
    if (!probe) return null;
    const recorder = recorderOf(context, { dir: probe.dir, fight: probe.fight ?? key, steps: probe.steps ?? [], walk: Boolean(probe.walk), driver: 'live' });
    recorder.arm(world);
    return recorder;
  };
}

// ---- The fights -------------------------------------------------------------------------------------------------------------------

/**
 * B8: a fight per mechanism the rest barely reach (probe/mechanisms.mjs, and the census corpus' flamethrower): a handgun's round that lands,
 * a gun's canister, a flamethrower burning a man, a lit torch held and let fall, a siege ladder raised and climbed, a blade in a wolf-brush.
 */
export const MECHANISMS = ['mech-gun', 'mech-cannon', 'corpus-flame-douse', 'mech-torch', 'mech-ladder', 'mech-brush'];

/** ORC's corpus: the flagship duels, the other replays' setups, a few census corpus fights (a gun, fire, an animal, riders, a played man), B8's. */
export const CORPUS = [
  'duel-sengoku', 'duel-colosseum', 'duel-field', 'duel', '2v2', 'staff', 'mounted', 'sarhu60',
  'corpus-riders-knight-saladin', 'corpus-pair-gorilla-humanoid', 'corpus-torch-pyFather', 'corpus-artillery-file', 'corpus-played-duel',
  ...MECHANISMS,
];

/** The fights also recorded through the sidecar (livesim.mjs, its named fights), as `live-<fight>`. */
export const LIVE = ['duel-sengoku'];

/**
 * A fight: { make(S) -> world, drive(world, S, recorder, steps) }. Replays: replay.mjs's own setups (made, a set piece included, before the
 * recorder is armed), then think and step. Corpus fights: their driver, with a source whose thinkAll tells the recorder first.
 */
async function fightOf(S, key) {
  if (key.startsWith('mech-')) {
    // B8's (probe/mechanisms.mjs): made, then driven by their own driver with a source whose thinkAll tells the recorder first, cut after the
    // last step asked for.
    const { mechanisms, mechanismModules } = await import('../probe/mechanisms.mjs');
    S.mech ??= await mechanismModules();
    const name = key.slice('mech-'.length);
    const [fight] = mechanisms(S, name);
    if (!fight) throw new Error(`orc: no mechanism fight ${key}`);
    return {
      driver: 'mechanism',
      cut: true,
      make: () => fight.make(),
      drive: (world, recorder) => {
        const thinking = { ...S, thinkAll: (current, ...rest) => { recorder.think(current); return S.thinkAll(current, ...rest); } };
        const [again] = mechanisms(thinking, name);
        try {
          again.drive(world);
        } catch (error) {
          if (error !== CUT) throw error;
        }
      },
    };
  }
  if (key.startsWith('corpus-')) {
    const { corpus } = await import('../probe/corpus.mjs');
    // (the key's `-` as `:`, as stepdump.mjs names corpus fights; only that fight built: the whole list would warm the outfits memos)
    const corpusKey = key.slice('corpus-'.length).replace(/-/g, ':');
    const [fight] = corpus(S, corpusKey).filter((candidate) => candidate.key === corpusKey);
    if (!fight) throw new Error(`orc: no corpus fight ${key}`);
    return {
      driver: 'corpus',
      cut: true,
      make: () => {
        S.TABLE_DUEL.enabled = Boolean(fight.table);
        return fight.make();
      },
      drive: (world, recorder) => {
        // (the driver's own think calls go through this source: the recorder writes think.json first)
        const thinking = { ...S, thinkAll: (current, ...rest) => { recorder.think(current); return S.thinkAll(current, ...rest); } };
        const [again] = corpus(thinking, fight.key).filter((candidate) => candidate.key === fight.key);
        try {
          again.drive(world);
        } catch (error) {
          if (error !== CUT) throw error;
        } finally {
          S.TABLE_DUEL.enabled = false;
        }
      },
    };
  }
  const { fights } = await import('../replay.mjs');
  const spec = fights(S)[key];
  if (!spec) throw new Error(`orc: no fight ${key}`);
  let think = null;
  return {
    driver: 'replay',
    cut: false,
    length: spec.steps,
    make: () => {
      const made = spec.make();
      think = made.think;
      return made.world;
    },
    drive: (world, recorder, steps) => {
      for (let index = 0; index < steps; index += 1) {
        recorder.think(world);
        think(world, 1 / 60);
        S.step(world, 1 / 60);
      }
    },
  };
}

async function source() {
  await import('../probe/register.mjs');
  const { loadSource } = await import('../hrpl.mjs');
  return loadSource();
}

/** Record (or with no steps, scout) one fight in this process. */
async function runOne({ fight, steps, out, walk }) {
  const S = await source();
  const setup = await fightOf(S, fight);
  const world = setup.make();
  const recorder = await orcRecorder(S, { dir: out, fight, steps, walk, cut: setup.cut && steps.length > 0, driver: setup.driver });
  recorder.arm(world);
  const length = steps.length ? Math.max(...steps) : setup.length;
  setup.drive(world, recorder, length);
  const result = recorder.done();
  return { fight, driver: setup.driver, length: recorder.step, hash: S.worldHash(world), log: result.log, recorded: result.index.length };
}

/**
 * The steps recorded: 1 and 2 (the start), every `every` steps, the first step of each event kind (contact, a knockdown, a death ...), and the
 * fight's last step; at most `most`, the evenly spaced ones dropped first.
 */
export function chooseSteps(log, { every, most = 32 }) {
  const firsts = new Set();
  const seen = new Set();
  for (const { step, kinds } of log) {
    for (const kind of kinds) {
      if (seen.has(kind)) continue;
      seen.add(kind);
      firsts.add(step);
    }
  }
  const length = log.length;
  const fixed = new Set([1, 2, length, ...firsts].filter((step) => step >= 1 && step <= length));
  const spaced = [];
  for (let step = every; step < length; step += every) if (!fixed.has(step)) spaced.push(step);
  let chosen = [...fixed, ...spaced];
  while (chosen.length > most && spaced.length) {
    spaced.splice(Math.floor(spaced.length / 2), 1);
    chosen = [...fixed, ...spaced];
  }
  return chosen.sort((a, b) => a - b);
}

const node = (args, options = {}) => execFileSync(process.execPath, [SELF, ...args], { encoding: 'utf8', maxBuffer: 1 << 28, stdio: ['ignore', 'pipe', 'inherit'], ...options });

/** The corpus: each fight scouted then recorded, each run in a process of its own (no module state carried from one to the next). */
function recordCorpus({ out, walk, only }) {
  mkdirSync(out, { recursive: true });
  const fights = only ?? CORPUS;
  const list = [];
  for (const fight of fights) {
    const started = Date.now();
    const scout = JSON.parse(node(['--scout', '--fight', fight]));
    // A battle: fewer steps, and the walk on three of them (sixty men's records are ~20 times a duel's).
    const battle = fight === 'sarhu60';
    const steps = chooseSteps(scout.log, { every: battle ? 300 : 100, most: battle ? 12 : 32 });
    const walkSteps = battle ? [steps[0], steps[Math.floor(steps.length / 2)], steps[steps.length - 1]] : steps;
    const recorded = JSON.parse(node(['--fight', fight, '--steps', steps.join(','), '--out', out, ...(walk ? ['--walk-steps', walkSteps.join(',')] : []), '--json']));
    list.push({ fight, driver: recorded.driver, length: scout.length, steps, walk: walk ? walkSteps : [], ms: Date.now() - started });
    console.error(`orc: ${fight}: ${scout.length} steps, recorded ${steps.length} (${steps.join(',')}) in ${((Date.now() - started) / 1000).toFixed(1)} s`);
  }
  // The flagship through the sidecar itself (its own world: createSim's, the sound's ear on), at the steps chosen for it in process; run twice,
  // with and without the probe, the recordings' hashes compared (exit 1 if they differ).
  for (const fight of (only ? [] : LIVE)) {
    const started = Date.now();
    const steps = list.find((entry) => entry.fight === fight)?.steps ?? [1, 2];
    console.error(`orc: ${node(['--live', '--fight', fight, '--steps', steps.join(','), '--out', out, ...(walk ? ['--walk'] : [])]).trim()} (${((Date.now() - started) / 1000).toFixed(1)} s)`);
    list.push({ fight: `live-${fight}`, driver: 'live', length: Math.max(...steps), steps, walk: walk ? steps : [], ms: Date.now() - started });
  }
  writeFileSync(join(out, 'corpus.json'), `${JSON.stringify({ version: 1, fights: list }, null, 1)}\n`);
  return list;
}

// ---- Inertness ---------------------------------------------------------------------------------------------------------------------

/** worldHash and the snapshot's sha256 after `steps`, as `mode` says: plain (no hooks) | hooked (hooks, no probe) | probed (the recorder writing). */
async function inertRun(fight, steps, mode, out) {
  let S;
  if (mode === 'plain') {
    const { loadSource } = await import('../hrpl.mjs');
    S = await loadSource();
  } else S = await source();
  const setup = await fightOf(S, fight);
  const world = setup.make();
  const counter = { think() {} };
  if (mode === 'probed') {
    const chosen = [1, 2, Math.floor(steps / 3), Math.floor(steps / 2), steps];
    const recorder = await orcRecorder(S, { dir: out, fight, steps: chosen, walk: true, driver: setup.driver });
    recorder.arm(world);
    setup.drive(world, recorder, steps);
    recorder.done();
  } else setup.drive(world, counter, steps);
  return { hash: S.worldHash(world), snapshot: sha(JSON.stringify(S.snapshotWorld(world))), hooked: Boolean(globalThis.__hacsState) };
}

function inert(out) {
  let same = true;
  for (const [fight, steps] of [['duel-sengoku', 300], ['duel-colosseum', 300], ['2v2', 300], ['staff', 120]]) {
    const runs = {};
    for (const mode of ['plain', 'hooked', 'probed']) runs[mode] = JSON.parse(node(['--inert-run', fight, String(steps), mode, out]));
    const ok = runs.plain.hash === runs.hooked.hash && runs.plain.hash === runs.probed.hash && runs.plain.snapshot === runs.hooked.snapshot
      && runs.plain.snapshot === runs.probed.snapshot && !runs.plain.hooked && runs.hooked.hooked && runs.probed.hooked;
    same &&= ok;
    console.log(`${fight} ${steps} steps: plain ${runs.plain.hash} ${runs.plain.snapshot.slice(0, 12)}; hooked ${runs.hooked.hash} ${runs.hooked.snapshot.slice(0, 12)}; recorded (5 steps, every step boundary) ${runs.probed.hash} ${runs.probed.snapshot.slice(0, 12)}: ${ok ? 'SAME' : 'DIFFERENT'}`);
  }
  return same;
}

// ---- The call counts (B8) ---------------------------------------------------------------------------------------------------------

/**
 * One fight, `length` steps (or its own, if shorter), in this process: with `counted`, the mechanism modules' functions counted
 * (probe/counts.mjs: { '<module>:<name>': { calls, first } }, `first` the step it first ran in) and each event kind's first step; and its
 * worldHash, which must be the same with the counters and without them.
 */
async function countRun(fight, length, counted) {
  await import('../probe/register.mjs');
  if (counted) (await import('../probe/counts.mjs')).registerCounts();
  const { loadSource } = await import('../hrpl.mjs');
  const S = await loadSource();
  const setup = await fightOf(S, fight);
  const world = setup.make();
  const calls = {};
  const first = {};
  const kinds = {};
  let step = 0;
  let seen = 0;
  globalThis.__hacsCalls = counted ? calls : undefined;
  globalThis.__hacsProbe = (edge, level, phase, probed) => {
    if (probed !== world || level !== 'step' || edge !== 'after' || phase !== 'end') return;
    step += 1;
    for (const key in calls) first[key] ??= step;
    for (; seen < world.events.length; seen += 1) kinds[world.events[seen].kind] ??= step;
    if (step >= length) throw CUT;
  };
  try {
    setup.drive(world, { think() {} }, length);
  } catch (error) {
    if (error !== CUT) throw error;
  }
  globalThis.__hacsProbe = undefined;
  globalThis.__hacsCalls = undefined;
  const counts = Object.fromEntries(Object.keys(calls).sort().map((key) => [key, { calls: calls[key], first: first[key] }]));
  return { fight, steps: step, hash: S.worldHash(world), counts, kinds };
}

/** Each fight counted, and run again without the counters (each in a process of its own): the hashes must agree (exit 1 if not). */
function countCorpus({ fights, length, out }) {
  const list = [];
  let same = true;
  for (const fight of fights) {
    const counted = JSON.parse(node(['--count-run', fight, String(length), 'counted']));
    const plain = JSON.parse(node(['--count-run', fight, String(length), 'hooked']));
    counted.inert = counted.hash === plain.hash && counted.steps === plain.steps;
    same &&= counted.inert;
    list.push(counted);
    const names = Object.entries(counted.counts).map(([key, { calls, first }]) => `${key} ${calls} (from ${first})`);
    console.error(`orc counts: ${fight}: ${counted.steps} steps, ${counted.inert ? 'the same hash without the counters' : `DIFFERENT without the counters (${plain.hash})`}; ${names.join(', ')}`);
  }
  if (out) writeFileSync(out, `${JSON.stringify({ version: 1, length, fights: list }, null, 1)}\n`);
  return same;
}

// ---- The check: a corpus recorded again, byte for byte -------------------------------------------------------------------------

/** Every file under `dir` (relative paths, sorted). */
function filesUnder(dir) {
  const out = [];
  const walk = (at, prefix) => {
    for (const name of readdirSync(at).sort()) {
      const path = join(at, name);
      if (statSync(path).isDirectory()) walk(path, `${prefix}${name}/`);
      else out.push(`${prefix}${name}`);
    }
  };
  if (existsSync(dir)) walk(dir, '');
  return out;
}

/**
 * The fights of a recorded corpus (its corpus.json; `only` some of them) recorded again into a scratch folder, each at the same steps and
 * walk, and every file compared with the corpus's byte for byte. Exit 1 if any differs.
 */
function checkCorpus({ out, only }) {
  const { fights } = JSON.parse(readFileSync(join(out, 'corpus.json'), 'utf8'));
  const scratch = mkdtempSync(join(tmpdir(), 'orc-check-'));
  let same = true;
  try {
    for (const entry of fights.filter((each) => !only || only.includes(each.fight))) {
      const live = entry.driver === 'live';
      const fight = live ? entry.fight.slice('live-'.length) : entry.fight;
      const walk = entry.walk?.length ? (live ? ['--walk'] : ['--walk-steps', entry.walk.join(',')]) : [];
      node([...(live ? ['--live'] : []), '--fight', fight, '--steps', entry.steps.join(','), '--out', scratch, ...walk, ...(live ? [] : ['--json'])]);
      const fresh = filesUnder(join(scratch, entry.fight));
      const kept = filesUnder(join(out, entry.fight));
      const differ = [];
      for (const file of [...new Set([...fresh, ...kept])].sort()) {
        if (!fresh.includes(file)) differ.push(`${file}: recorded before, not now`);
        else if (!kept.includes(file)) differ.push(`${file}: recorded now, not before`);
        else if (Buffer.compare(readFileSync(join(scratch, entry.fight, file)), readFileSync(join(out, entry.fight, file))) !== 0) differ.push(`${file}: differs`);
      }
      same &&= differ.length === 0 && fresh.length > 0;
      console.log(`orc check: ${entry.fight}: ${fresh.length} files, ${differ.length ? `${differ.length} DIFFER:\n  ${differ.slice(0, 20).join('\n  ')}` : 'byte-equal'}`);
      rmSync(join(scratch, entry.fight), { recursive: true, force: true });
    }
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
  return same;
}

// ---- Through the sidecar ----------------------------------------------------------------------------------------------------------

/**
 * The fight stepped by livesim.mjs as Unity steps it (a child process, packets on its stdio, one tick in flight), its `start` asking for the
 * records (or not: `steps` empty), to `last` steps: { hashes: the recording's (sim.js createRecorder, every 60 steps), frames }.
 */
async function liveRun({ fight, steps, out, walk, last }) {
  const { IN, OUT, begin, end, packetReader, textOf, textPacket, tickPacket, Writer, Cursor } = await import('./protocol.mjs');
  const register = pathToFileURL(join(ROOT, 'unity', 'Tools~', 'probe', 'register.mjs')).href;
  const child = spawn(process.execPath, ['--import', register, join(HERE, 'livesim.mjs')], { stdio: ['pipe', 'pipe', 'inherit'] });
  const packets = [];
  let wake = null;
  const reader = packetReader((kind, payload) => {
    packets.push({ kind, payload: Buffer.from(payload) });
    wake?.();
  });
  child.stdout.on('data', (chunk) => reader.push(chunk));
  const next = async (kind) => {
    for (;;) {
      const at = packets.findIndex((packet) => packet.kind === kind || packet.kind === OUT.error);
      if (at >= 0) {
        const [packet] = packets.splice(0, at + 1).slice(-1);
        if (packet.kind === OUT.error) throw new Error(`livesim: ${textOf(packet.payload)}`);
        return packet;
      }
      await new Promise((resolve) => { wake = resolve; });
    }
  };
  const send = (write) => {
    const w = new Writer(1 << 12);
    write(w);
    child.stdin.write(Buffer.from(w.done()));
  };
  await next(OUT.hello);
  // (named live-<fight>: the sidecar's world is createSim's, with its sound's ear and the page's keys, not the replay's own setup)
  const probe = steps.length ? { dir: out, steps, walk, fight: `live-${fight}` } : undefined;
  send((w) => textPacket(w, IN.start, JSON.stringify({ fight, probe, hashEvery: 60 })));
  let frames = 0;
  // (the status's frame count: frame 0 is the world as made, so frames - 1 steps are done)
  const framesOf = (packet) => new Cursor(packet.payload).u32();
  frames = framesOf(await next(OUT.status));
  while (frames - 1 < last) {
    const owed = Math.min(4, last - (frames - 1));
    send((w) => tickPacket(w, { dt: (owed + 0.5) / 60, speed: 1, realNow: 0 }));
    frames = framesOf(await next(OUT.status));
  }
  send((w) => end(w, begin(w, IN.stop)));
  const recording = JSON.parse(textOf((await next(OUT.recording)).payload));
  child.stdin.end();
  return { frames, recording };
}

// ---- The table ---------------------------------------------------------------------------------------------------------------------

function dotnet() {
  const candidates = [process.env.DOTNET, 'C:/Program Files/dotnet/dotnet.exe', 'dotnet'].filter(Boolean);
  return candidates.find((path) => path === 'dotnet' || existsSync(path));
}

// ---- Main --------------------------------------------------------------------------------------------------------------------------

const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

async function main() {
  const out = argument('--out') ? resolve(argument('--out')) : null;
  // (--walk: every recorded step walked; --walk-steps a,b: those only)
  const walk = argument('--walk-steps') ? argument('--walk-steps').split(',').map(Number) : process.argv.includes('--walk');
  const fight = argument('--fight');
  const steps = argument('--steps') ? argument('--steps').split(',').map(Number) : [];
  if (process.argv.includes('--inert-run')) {
    const at = process.argv.indexOf('--inert-run');
    const [name, count, mode, dir] = process.argv.slice(at + 1);
    console.log(JSON.stringify(await inertRun(name, Number(count), mode, dir)));
    return;
  }
  if (process.argv.includes('--inert')) {
    const dir = out ?? join(ROOT, '..', 'orc-inert');
    const same = inert(dir);
    process.exit(same ? 0 : 1);
  }
  if (process.argv.includes('--count-run')) {
    const at = process.argv.indexOf('--count-run');
    const [name, length, mode] = process.argv.slice(at + 1);
    console.log(JSON.stringify(await countRun(name, Number(length), mode === 'counted')));
    return;
  }
  if (process.argv.includes('--counts')) {
    const fights = argument('--only') ? argument('--only').split(',') : fight ? [fight] : MECHANISMS;
    const same = countCorpus({ fights, length: Number(argument('--length') ?? 600), out: argument('--counts-out') });
    process.exit(same ? 0 : 1);
  }
  if (process.argv.includes('--check')) {
    if (!out) throw new Error('orc --check: --out <a recorded corpus>');
    const same = checkCorpus({ out, only: argument('--only') ? argument('--only').split(',') : null });
    process.exit(same ? 0 : 1);
  }
  if (process.argv.includes('--scout')) {
    console.log(JSON.stringify(await runOne({ fight, steps: [], out: null, walk: false })));
    return;
  }
  if (process.argv.includes('--live')) {
    if (!out) throw new Error('orc --live: --out <dir>');
    const last = Math.max(...steps);
    const plain = await liveRun({ fight, steps: [], out, walk, last });
    const probed = await liveRun({ fight, steps, out, walk, last });
    // (the recording's hashes: every 60 steps, and at its end: sim.js createRecorder)
    const hashes = ({ recording }) => [...recording.stream.filter((entry) => entry.h !== undefined).map((entry) => entry.h), `${recording.steps}:${recording.hash}`];
    const same = JSON.stringify(hashes(plain)) === JSON.stringify(hashes(probed));
    console.log(`${fight} through livesim, ${plain.recording.steps} steps: recording hashes ${hashes(plain).join(' ')} plain, ${same ? 'the SAME' : `DIFFERENT ${hashes(probed).join(' ')}`} with the probe writing ${steps.length} steps`);
    process.exit(same ? 0 : 1);
  }
  if (process.argv.includes('--corpus') || process.argv.includes('--table')) {
    if (!out) throw new Error('orc: --out <dir>');
    const only = argument('--only') ? argument('--only').split(',') : null;
    if (!process.argv.includes('--no-record')) recordCorpus({ out, walk, only });
    if (process.argv.includes('--table')) {
      const project = join(ROOT, 'unity', 'dotnet-sim', 'orc', 'Hacs.Orc.csproj');
      const table = argument('--table-out') ?? join(out, 'TABLE.md');
      // (the table names the command that made it)
      const command = `node unity/Tools~/live/orc.mjs ${process.argv.slice(2).join(' ')}`;
      execFileSync(dotnet(), ['run', '-c', 'Release', '--project', project, '--', '--corpus', out, '--table', table, '--json', join(out, 'results.json'), '--command', command], { stdio: 'inherit' });
    }
    return;
  }
  if (!fight || !out || !steps.length) throw new Error('orc: --fight <name> --steps 1,2,... --out <dir> (or --scout, --corpus, --table, --inert, --live)');
  const result = await runOne({ fight, steps, out, walk });
  if (process.argv.includes('--json')) console.log(JSON.stringify({ fight: result.fight, driver: result.driver, length: result.length, recorded: result.recorded }));
  else console.log(`${fight}: ${result.recorded} steps recorded into ${join(out, fight)}`);
}

if (process.argv[1] && resolve(process.argv[1]) === SELF) await main();
