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
// and after (sim.js worldHash). A dense recorder (`dense`) adds `every` and `dense`, one line per step of the fight, recorded or not:
// { step, hash: [after the think, after the step], events: [counts before the think, after it, after the step], kinds (the new events' of
// both halves), over (world.over), verdict, winner }; and its createWorld calls as World0ParityTests reads them, in <fight>/world0/
// (probe/world0.mjs: args-k.json, argsrec-k.json, lie-k.json, world0-k.json; A12, W2c: the C# makes the fight's world 0 from them).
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
// Dense (A12, W2b: a replay fight's every step, so the chain names the first step and half that differs, not only a leg's end):
//   node unity/Tools~/live/orc.mjs --dense --out DIR [--only a,b | --fight F] [--every 10]  each fight (DENSE by default) scouted, then recorded
//                                                                                             to its end: index.json's `dense` holds every step's
//                                                                                             worldHash after the think and after the step (no
//                                                                                             file); the full records (think.json, before-begin,
//                                                                                             after-end) at step 1, every 10th step, the last,
//                                                                                             and each step that logs an event (in its think or
//                                                                                             its step); the record's hashes checked against the
//                                                                                             scout's (exit 1 if any differs); DIR/corpus.json
//   node unity/Tools~/live/orc.mjs --dense --fight F --steps 56,57 --out DIR [--walk]         a pair on demand: those steps' records added to the
//                                                                                             dense DIR/F (its index merged, not made afresh),
//                                                                                             the run's every hash checked against it (exit 1)
//   node unity/Tools~/live/orc.mjs --inert --dense [--only a,b] [--out DIR]                   the dense recorder changes no hash: each fight's two
//                                                                                             hashes at every step with no hooks (taken by the
//                                                                                             driver), scouting (hooks, no file) and recording
//                                                                                             densely, and its end (hash, snapshot) with no hooks
//                                                                                             and no hashing at all (exit 1 if any differs)
//   node unity/Tools~/live/orc.mjs --inert --dense --fight F --steps 1,N --every 100000       the same to step N, the records at those steps alone
//                                                                                             (a battle: two records, every hash)
//
// Dense for a corpus fight (B10a): a census corpus fight whose driver thinks then steps (probe/corpus.mjs stepOut: the scenario levels,
// battle:*, custom:100) is recorded densely as a replay is: `--fight corpus-scenario-<key> --steps 1,600 --dense-record --every 100000` writes
// its createWorld calls in <fight>/world0/ and every step's two hashes in index.json, cut after the last step asked for. The recorder holds
// such a fight to think-then-step (`strict`): one thinkAll(world, 1/60) with no man left out before each step, nothing between the think and
// the step (worldHash after the think is the step's at before:step:begin), each step of 1/60 s; any other driver throws. A fight the
// corpus runs with the table duel on (tools/oracle.js BATTLES `table`) has `table: true` in its index. Never record a battle at the default
// spacing (custom500 at 538 records was 24.7 GB): two records (`--steps 1,N`) and every hash.
//
// Module API (importable alone, after the hooks are registered; C8's think parity builds on it):
//   orcRecorder(S, { dir, fight, steps, walk, cut, driver, dense, every }) -> { arm(world), think(world), step, log, done() }
//                                                                                             S: hrpl.mjs loadSource()
//   liveOrc(S) -> (probe, world, key) => recorder | null      (livesim's hook)
//   chooseSteps(log, { every, most }), CORPUS, CUT
//
// Fights: the replays' setups (replay.mjs fights: duel, staff, 2v2, mounted, sarhu60, duel-field, duel-sengoku, duel-colosseum: made as the
// recorder makes them, then think and step at 1/60 s), the census corpus's (probe/corpus.mjs, `corpus-<key>` with the key's `:` as `-`,
// driven by its own driver and cut after the last step asked for), B8's mechanisms (probe/mechanisms.mjs, `mech-<key>`, the same way), and
// ORC's own for coverage (COVER_FIGHTS: `played-overdrawn`, a source test's set-up driven as the test drives it).

import { execFileSync, spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import { cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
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
 * `think(world)` before each think; `done()` writes index.json and lets the probe go. `dense`: every step's line in index.json's `dense`
 * (`every`: the spacing its records were chosen by, kept in the index).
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

function recorderOf({ S, probeRoot, withTables, FIELDS, PATHS }, { dir = null, fight, steps = [], walk = false, cut = false, driver = 'replay', dt = 1 / 60, dense = false, every = null, until = null, strict = false, table = false }) {
  const wanted = new Set(steps);
  // (`walk`: true for every step written, or a list of the steps whose every boundary is written: a battle's records are large)
  const walked = walk === true ? wanted : new Set(walk || []);
  // (`until`: the last step when none is written, a scout cut short)
  const last = steps.length ? Math.max(...steps) : until ?? Infinity;
  // (`strict`: think-then-step held, the thinks since the last step's end and the hash the last think left)
  let thinks = 0;
  let thoughtHash = null;
  const notThinkThenStep = (what) => new Error(`orc --dense: ${fight} (driver ${driver}) is not think-then-step at step ${step}: ${what}`);
  const record = (world, level, locals) => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, level, locals, FIELDS), PATHS)));
  const fightDir = dir ? join(dir, fight) : null;
  if (fightDir) rmSync(fightDir, { recursive: true, force: true });
  const log = [];
  const index = [];
  // (dense: a line per step; `thinking` the events' count as the step's think began, read by think())
  const lines = [];
  let thinking = null;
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
      if (strict) {
        if (thinks !== 1) throw notThinkThenStep(`${thinks} thinks before the step`);
        if (thoughtHash !== entry.hash[0]) throw notThinkThenStep(`the world moved between the think (${thoughtHash}) and the step (${entry.hash[0]})`);
        thinks = 0;
        thoughtHash = null;
      }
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
      if (strict && world.lastDt !== dt) throw notThinkThenStep(`a step of ${world.lastDt} s, not ${dt}`);
      entry.events.push(world.events.length);
      entry.hash.push(S.worldHash(world));
      entry.dt = world.lastDt;
      entry.worldSteps = world.steps;
      entry.kinds = [...new Set(world.events.slice(entry.events[0]).map((event) => event.kind))];
      log.push({ step, kinds: entry.kinds, verdict: Boolean(world.verdict), winner: S.boutWinner?.(world) ?? null });
      if (wanted.has(step)) index.push(entry);
      if (dense) {
        // (the events the think logged count too: a focus, a style switched, a strategy; before the think is where the step before ended
        // where no think() was called)
        const from = thinking ?? entry.events[0];
        lines.push({ step, hash: [...entry.hash], events: [from, ...entry.events], kinds: [...new Set(world.events.slice(from).map((event) => event.kind))], over: world.over, verdict: Boolean(world.verdict), winner: S.boutWinner?.(world) ?? null });
        thinking = null;
      }
      entry = null;
      if (cut && step >= last) throw CUT;
    }
  };
  return {
    arm(made) {
      world = made;
      globalThis.__hacsProbe = probe;
    },
    /**
     * Before the think of the next step: the world as the think finds it (Carried: what lives between steps). `rest`: the think's own
     * arguments after the world (a corpus driver's thinkAll(world, dt, playerIds)), which `strict` holds to (dt, none left out).
     */
    think(thought, ...rest) {
      if (strict && thought === world) {
        thinks += 1;
        const [thinkDt, still] = rest;
        if (thinkDt !== dt) throw notThinkThenStep(`a think of ${thinkDt} s, not ${dt}`);
        if (still !== undefined && !(still instanceof Set && still.size === 0)) throw notThinkThenStep(`a think that leaves men out (${[...still].join(', ')})`);
      }
      if (dense && thought === world) thinking = world.events.length;
      if (thought !== world || !fightDir || !wanted.has(step + 1)) return;
      write(`step${step + 1}/think.json`, record(world, 'between', undefined));
    },
    /** After the think (a corpus driver's thinkAll returned): `strict` takes the world's hash, which the step must begin from. */
    thought(thought) {
      if (strict && thought === world) thoughtHash = S.worldHash(world);
    },
    get step() { return step; },
    log,
    done() {
      globalThis.__hacsProbe = undefined;
      const made = { version: 1, fight, driver, dt, walk, steps: index, ...(table ? { table: true } : {}), ...(dense ? { every, dense: lines } : {}) };
      if (fightDir) writeFileSync(join(fightDir, 'index.json'), indexText(made));
      return { log, index, dense: dense ? lines : null };
    },
  };
}

/** index.json's text: as it always was, and a dense index's `dense` one line per step (1,500 steps of a fight stay ~150 KB). */
function indexText(made) {
  if (!made.dense) return `${JSON.stringify(made, null, 1)}\n`;
  const { dense, ...rest } = made;
  const head = JSON.stringify(rest, null, 1);
  return `${head.slice(0, -2)},\n "dense": [\n${dense.map((line) => `  ${JSON.stringify(line)}`).join(',\n')}\n ]\n}\n`;
}

/** The steps a `walk` value walks: true, every step recorded; else its list. */
const walkedSteps = (walk, steps) => (walk === true ? steps.map((entry) => entry.step) : walk || []);

/**
 * A run's dense index (`made`, a pair recorded on demand) merged into the one kept in `file`: every step both have must have the same
 * line (its hashes, events, kinds, verdict), or it was not the same fight (thrown); this run's lines past the kept ones extend them. The
 * steps recorded are the union (this run's entry where both have one), the walk too.
 */
function mergedIndex(kept, made, file) {
  if (!kept.dense || !made.dense) throw new Error(`orc: ${file} is not a dense index, or this run is not dense: nothing to merge into`);
  const dense = [...kept.dense];
  for (const line of made.dense) {
    if (line.step === dense.length + 1) dense.push(line);
    else if (JSON.stringify(dense[line.step - 1]) !== JSON.stringify(line)) throw new Error(`orc: step ${line.step} ran otherwise than ${file} has it (${JSON.stringify(dense[line.step - 1])}, now ${JSON.stringify(line)}): not the same fight`);
  }
  const steps = new Map(kept.steps.map((entry) => [entry.step, entry]));
  // (a step kept walked keeps its walked entry against one recorded now unwalked: denseOnDemand asks for no such step)
  const keptWalked = new Set(walkedSteps(kept.walk, kept.steps));
  const madeWalked = new Set(walkedSteps(made.walk, made.steps));
  for (const entry of made.steps) if (madeWalked.has(entry.step) || !keptWalked.has(entry.step)) steps.set(entry.step, entry);
  const walk = [...new Set([...keptWalked, ...madeWalked])].sort((a, b) => a - b);
  return { ...kept, walk: walk.length ? walk : false, steps: [...steps.values()].sort((a, b) => a.step - b.step), dense };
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

/**
 * W2b: what no fight above reached (W1 round 2): the lunge's stance (a jian duel: the roster's wuxia against himself) and the slump (a man
 * played, overdrawn: COVER_FIGHTS). Each recorded at some of the steps its mechanism runs in (REACH).
 */
export const COVERAGE = ['corpus-mirror-wuxia', 'played-overdrawn'];

/**
 * ORC's corpus: the flagship duels, the other replays' setups, a few census corpus fights (a gun, fire, an animal, riders, a played man), B8's,
 * the coverage fights.
 */
export const CORPUS = [
  'duel-sengoku', 'duel-colosseum', 'duel-field', 'duel', '2v2', 'staff', 'mounted', 'sarhu60',
  'corpus-riders-knight-saladin', 'corpus-pair-gorilla-humanoid', 'corpus-torch-pyFather', 'corpus-artillery-file', 'corpus-played-duel',
  ...MECHANISMS, ...COVERAGE,
];

/**
 * Coverage no other corpus fight gives (W1 round 2, A12-PLAN.md: no recorded step reached these; their mutations moved no cell): per fight,
 * a test of a man as a step begins that the step runs the mechanism on him. Its scout lists the steps where one does (`reached`), and the
 * corpus records up to REACHED_MOST of them, spread, besides chooseSteps'. `STYLES` is moves.js's.
 */
export const REACH = {
  // physics.js:3522 the lunge's stance: a style with `stance.lunge` (the jian's stance: wuxia, jian) in a stroke that carries the body in
  // (`shift` > 0: every wuxia stroke), not walking (a stroke is never a walk). The roster's wuxia against himself (corpus.mjs mirror:).
  'corpus-mirror-wuxia': ({ STYLES }, fighter) => fighter.state === 'up' && fighter.punch?.spec?.shift > 0 && Boolean(STYLES[fighter.style]?.stance?.lunge),
  // physics.js:3671 the slump (slumpPose, :3759): the man played below empty, up.
  'played-overdrawn': (_, fighter) => Boolean(fighter.player) && fighter.stamina < 0 && fighter.state === 'up',
};

/** The most of a fight's `reached` steps the corpus records. */
const REACHED_MOST = 6;

/** ORC's own fights (for REACH: no replay, census or mechanism fight reaches their mechanism), each a source test's set-up and drive. */
const COVER_FIGHTS = {
  // The man played, overdrawn: the slump (physics.js:3671 slumpPose), its stagger past `stagger.from` of the depth, and the faint at the
  // floor (physics/overdraft.js drawStamina's `faintDue`). test/overdraft.test.js played() (:18-24: the heavy against the sumo, seed 3, red
  // flagged the player as the game flags him, so nobody thinks for him), settled 0.3 s with the other man thinking; his stamina set once
  // deep in the debt (-0.75, past the stagger's 0.7 of the depth; the posture test, :310-332, sets -0.9 once and lets it run), then his
  // blows thrown as the player throws them (throwPunch, as the tests throw them: a hook to the head every 20th step while he is up and
  // free), each drawing him on to the floor. Scouted: slumping and staggering at steps 1-222, fainted at 223. (From empty, as :79-91 starts
  // him, his blows take him no deeper than 0.3 of the debt before the sumo has him down: the slump without its stagger, no faint.)
  'played-overdrawn': async (S) => {
    const { PRESETS } = await import('../../../src/body.js');
    let me = null;
    const think = (current, dt) => S.thinkAll(current, dt, new Set([me.id]));
    return {
      driver: 'cover',
      cut: false,
      length: 900,
      make: () => {
        const world = S.createWorld([{ inputs: structuredClone(PRESETS.heavy), corner: 'red' }, { inputs: structuredClone(PRESETS.sumo), corner: 'blue' }], { seed: 3 });
        [me] = world.fighters;
        me.player = true;
        S.advance(world, 0.3, think);
        me.stamina = -0.75;
        return world;
      },
      drive: (world, recorder, steps) => {
        for (let index = 0; index < steps; index += 1) {
          recorder.think(world);
          think(world, 1 / 60);
          if (index % 20 === 0 && me.state === 'up' && !me.punch) S.throwPunch(world, me, 'hook', 'head');
          S.step(world, 1 / 60);
        }
      },
    };
  },
  // CORE-FIX-1: the oracle's job matrix/katana/footman/24, beside the staff smash: tools/oracle.js runJob's matrix job (:135-142), simcases.js
  // kitDuel of MATRIX.body in the footman's kit, the katana's man against the reference long sword (seed 24, even: the katana's man blue), fought
  // as the oracle fights it (whole seconds of advance, both men thinking, until boutWinner or MATRIX.seconds). Its step 55 is where the first
  // helmet of the oracle's jobs comes off (physics.js:7817 knockHelmetOff): recorded around it, the C# step is held to the record whole.
  'oracle-katana-footman-24': async (S) => {
    const { MATRIX } = S.oracle;
    const job = { weapon: 'katana', armour: 'footman', seed: 24 };
    return {
      driver: 'cover',
      cut: true,
      length: MATRIX.seconds * 60,
      make: () => {
        S.TABLE_DUEL.enabled = false;
        const mine = { style: job.weapon, outfit: job.armour };
        const theirs = { style: MATRIX.foe, outfit: job.armour };
        const meRed = job.seed % 2 === 1;
        return S.cases.kitDuel(meRed ? mine : theirs, meRed ? theirs : mine, job.seed, MATRIX.body);
      },
      drive: (world, recorder) => {
        const think = (current, dt) => {
          recorder.think(current);
          S.thinkAll(current, dt);
        };
        try {
          for (let second = 0; second < MATRIX.seconds && !S.boutWinner(world); second += 1) S.advance(world, 1, think);
        } catch (error) {
          if (error !== CUT) throw error;
        }
      },
    };
  },
  // SRC-MOVE-2: landOnFeet's ankle by the load behind the landing (physics.js:7742, night-r2), whose draw no corpus fight takes where the new
  // test (`speed * landingLoad`) and the old (`speed`) disagree (REACH.md P3.landOnFeet.drawMoved): test/terrain.test.js falls() (:320-347),
  // its set-up as the test has it (a floor and a ledge slab, lone()'s open arena and createWorld, placeOnFloor on the ledge, then each step
  // goTo 3 m on and move 1, advance 1/60 with no think), walked off a 2.5 m ledge by the heavy man (117.7 kg), seed 1 (a height the test
  // does not walk): his first foot lands at 6.33 m/s, under `ankleFrom` (6.8) but 7.93 by the load, so the new rule draws where the old did not.
  // (The arena's half-widths 60 m, not lone()'s 5,000: the probe snapshot cannot encode the world of a 5 km arena, `RangeError: Invalid array length`.)
  'terrain-fall-heavy-2.5': async (S) => {
    const { P, PRESETS } = await import('../../../src/body.js');
    const { placeOnFloor } = await import('../../../src/physics.js');
    const { createTerrain, slabOf } = await import('../../../src/physics/terrain.js');
    const height = 2.5;
    let fighter = null;
    return {
      driver: 'cover',
      cut: false,
      length: 60 * 7,
      make: () => {
        const terrain = createTerrain([slabOf([0, 0], [80, 40], 0), slabOf([-20, 0], [40, 40], height, { bottom: 0 })], { sea: -30 });
        const world = S.createWorld([{ inputs: structuredClone(PRESETS.heavy), corner: 'red' }], { seed: 1, arena: { halfX: 60, halfZ: 60, open: true, terrain } });
        [fighter] = world.fighters;
        placeOnFloor(fighter, -2, 0, height, 0);
        fighter.walking = true;
        return world;
      },
      drive: (world, recorder, steps) => {
        for (let index = 0; index < steps; index += 1) {
          fighter.goTo = [fighter.x[P.pelvis * 3] + 3, 0, fighter.x[P.pelvis * 3 + 2]];
          fighter.move = 1;
          S.step(world, 1 / 60);
        }
      },
    };
  },
  // SRC-MOVE-2: a checked low kick (bluntConsequences' check, physics.js:9472 and :9492, whose `breaks` no longer needs `!checked`; kickRebound
  // against the checking shin, :9384), which no corpus fight but two census mirrors reaches: test/styles.test.js lowKickInto(true) (:87-97) as
  // the test has it (the contender in muay thai against the light man, seed 4, placed 0.9 m apart, 0.6 s with no think, the light man
  // checks, the contender throws a low kick at the legs), then 0.8 s with no think.
  'styles-lowkick-checked': async (S) => {
    const { PRESETS } = await import('../../../src/body.js');
    const { perform, placeFighter, throwPunch } = await import('../../../src/physics.js');
    return {
      driver: 'cover',
      cut: false,
      length: 48,
      make: () => {
        const world = S.createWorld([{ ...PRESETS.contender, style: 'muayThai' }, PRESETS.light], { seed: 4 });
        placeFighter(world.fighters[0], -0.45);
        placeFighter(world.fighters[1], 0.45);
        S.advance(world, 0.6);
        const [kicker, target] = world.fighters;
        perform(world, target, 'check');
        if (!throwPunch(world, kicker, 'lowKick', 'legs')) throw new Error('orc styles-lowkick-checked: the low kick was not thrown');
        return world;
      },
      drive: (world, recorder, steps) => {
        for (let index = 0; index < steps; index += 1) S.step(world, 1 / 60);
      },
    };
  },
  // SRC-MOVE-4 (the director's P6 case): the checked low kick that breaks the checker's leg (bluntConsequences :9472 `breaks`, then
  // breakJoint :9485 inside the blocked blow, and guardBeaten's push on him), which neither the test nor any corpus fight reaches (REACH.md
  // P6.checkedBreaks 0). The set-up above with the kicker the heavy man and the checker of low fracture: an old woman (PRESETS.light, small
  // frame, 155 cm, 85, little exercise and food: fracture.shank 1,004 against the light man's 6,915). Scouted (src-move-4/p6-scout.mjs):
  // checked, and her left hip breaks.
  'styles-lowkick-checked-breaks': async (S) => {
    const { PRESETS } = await import('../../../src/body.js');
    const { perform, placeFighter, throwPunch } = await import('../../../src/physics.js');
    const oldWoman = { ...PRESETS.light, name: 'Old woman', sex: 'female', frame: 'small', heightCm: 155, age: 85, exercise: 0.05, calories: 1100 };
    return {
      driver: 'cover',
      cut: false,
      length: 48,
      make: () => {
        const world = S.createWorld([{ ...PRESETS.heavy, style: 'muayThai' }, oldWoman], { seed: 4 });
        placeFighter(world.fighters[0], -0.45);
        placeFighter(world.fighters[1], 0.45);
        S.advance(world, 0.6);
        const [kicker, target] = world.fighters;
        perform(world, target, 'check');
        if (!throwPunch(world, kicker, 'lowKick', 'legs')) throw new Error('orc styles-lowkick-checked-breaks: the low kick was not thrown');
        return world;
      },
      drive: (world, recorder, steps) => {
        for (let index = 0; index < steps; index += 1) S.step(world, 1 / 60);
      },
    };
  },
  // SRC-MOVE-3: a merciless man over a man down (ai.js cutDown :3977 and its startLowStrike, decide's updateLowStrike :4749, night-r2), which
  // no corpus fight reaches (REACH.md A3, A4): test/merciless.test.js overFallen (:22-47) as the test has it, its cases :58-80 (overFallen).
  'merciless-cutdown': overFallen('demonOdachi'),
  'merciless-not': overFallen('demonOdachi', { merciless: false }),
  'merciless-nopins': overFallen('demonOdachi', { seconds: 4, rules: { noPins: true } }),
  'merciless-spared': overFallen('demonOdachi', { seconds: 4, spared: true }),
  'merciless-torch': overFallen('torchSamurai', { seconds: 5 }),
  // (Not the test's: the two branches its set-up does not take. `cuts` for a man crawling, on his knees and up, not down (ai.js:4910
  // `opponent.crawling`): the father put on his knees by physics.js startCrawl in place of the floor. And cutDown's rest only if the low
  // strike began (:3982): the samurai's ōdachi let fall (physics.js dropWeapon) before the father lies down. Neither reaches its branch, as
  // scouted at 515af919: the crawling father is spared (sparedOnFloor: quarter for a man crawling off), so cutDown is never called; the
  // unarmed samurai's low strike still begins each time it is asked for (startLowStrike at steps 1, 105, 187, 344).)
  'merciless-crawling': overFallen('demonOdachi', { crawl: true }),
  'merciless-unarmed': overFallen('demonOdachi', { unarmed: true }),
};

/**
 * SRC-MOVE-3: test/merciless.test.js overFallen (:22-47) as an ORC cover fight: the father (levelmode/presets.js levelPreset('pyFather'), the
 * source's own preset function) lying 1.4 m before the samurai `preset` (merciless as the preset says, or as `merciless`), red and blue, seed 2,
 * world.armed, `rules` the world's, `spared` his quarter; down (downTimer 60, knockdowns 1); then each step kept on the floor unless out, and
 * advanced 1/60 s with thinkAll leaving him out (`new Set([0])`), as many steps as the test's `for (t = 0; t < seconds; t += STEP)` takes.
 * `crawl` and `unarmed` are not the test's (COVER_FIGHTS says why).
 */
function overFallen(preset, { seconds = 6, merciless, seed = 2, rules, spared = false, crawl = false, unarmed = false } = {}) {
  let length = 0;
  for (let t = 0; t < seconds; t += 1 / 60) length += 1;
  return async (S) => {
    const { levelPreset } = await import('../../../src/levelmode/presets.js');
    let me = null;
    const think = (current, dt) => S.thinkAll(current, dt, new Set([0]));
    return {
      driver: 'cover',
      cut: false,
      length,
      make: () => {
        const samurai = levelPreset(preset);
        if (merciless !== undefined) samurai.merciless = merciless;
        const world = S.createWorld([{ inputs: levelPreset('pyFather'), corner: 'red' }, { inputs: samurai, corner: 'blue' }], { seed });
        world.armed = true;
        if (rules) world.rules = rules;
        const [father, him] = world.fighters;
        me = father;
        if (spared) {
          me.yielded = true;
          me.spared = true;
        }
        S.placeFighter(him, me.root[0] + 1.4, me.root[1]);
        if (unarmed) S.dropWeapon(world, him, 'dropped');
        if (crawl) {
          S.startCrawl(world, me, 'crawls');
          return world;
        }
        me.state = 'down';
        me.downTimer = 60;
        me.knockdowns = 1;
        return world;
      },
      drive: (world, recorder, steps) => {
        for (let index = 0; index < steps; index += 1) {
          if (!crawl && me.state !== 'out') me.state = 'down';
          S.advance(world, 1 / 60, (current, dt) => {
            recorder.think(current);
            think(current, dt);
          });
        }
      },
    };
  };
}

/** The fights also recorded through the sidecar (livesim.mjs, its named fights), as `live-<fight>`. */
export const LIVE = ['duel-sengoku'];

/**
 * A fight: { make(S) -> world, drive(world, S, recorder, steps) }. Replays: replay.mjs's own setups (made, a set piece included, before the
 * recorder is armed), then think and step. Corpus fights: their driver, with a source whose thinkAll tells the recorder first.
 */
async function fightOf(S, key) {
  if (COVER_FIGHTS[key]) return COVER_FIGHTS[key](S);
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
    // (the key's `-` as `:`, as stepdump.mjs names corpus fights; only that fight built: the whole list would warm the outfits memos.
    // `@<seed>` after it: the fight at that seed, corpus.mjs's `seed` (B10a: the levels at seeds 1 to 4); none, the census' seed 1)
    const [named, seedText] = key.split('@');
    const seed = seedText === undefined ? 1 : Number(seedText);
    if (!Number.isInteger(seed)) throw new Error(`orc: ${key}: the seed after @ is no whole number`);
    const corpusKey = named.slice('corpus-'.length).replace(/-/g, ':');
    const [fight] = corpus(S, corpusKey, seed).filter((candidate) => candidate.key === corpusKey);
    if (!fight) throw new Error(`orc: no corpus fight ${key}`);
    return {
      driver: 'corpus',
      cut: true,
      // (the table duel's switch this fight runs with: tools/oracle.js BATTLES `table`, set before the world is made)
      table: Boolean(fight.table),
      make: () => {
        S.TABLE_DUEL.enabled = Boolean(fight.table);
        return fight.make();
      },
      drive: (world, recorder) => {
        // (the driver's own think calls go through this source: the recorder writes think.json first, and is told when the think is done)
        const thinking = {
          ...S,
          thinkAll: (current, ...rest) => {
            recorder.think(current, ...rest);
            const result = S.thinkAll(current, ...rest);
            recorder.thought?.(current);
            return result;
          },
        };
        const [again] = corpus(thinking, fight.key, seed).filter((candidate) => candidate.key === fight.key);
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
    // (`thought`: only --inert --dense's driver-side hashing has one, between the think and the step; a recorder takes it at before:step:begin)
    drive: (world, recorder, steps) => {
      for (let index = 0; index < steps; index += 1) {
        recorder.think(world);
        think(world, 1 / 60);
        recorder.thought?.(world);
        S.step(world, 1 / 60);
      }
    },
  };
}

/**
 * The source with the probe hooks; `world0` (a dense run): physics.js createWorld wrapped too (probes-c7-1-hooks.mjs: each call reported to
 * `globalThis.__hacsWorld0`, a plain call-through with no listener), so its arguments can be recorded.
 */
async function source({ world0 = false } = {}) {
  await import('../probe/register.mjs');
  if (world0) register('../probes-c7-1-hooks.mjs', import.meta.url, { data: { repoRoot: ROOT } });
  const { loadSource } = await import('../hrpl.mjs');
  return loadSource();
}

/**
 * A12 (W2c): the replay fight's createWorld calls as World0ParityTests reads them (probe/world0.mjs: args-k, argsrec-k, lie-k, world0-k), made
 * while `make` runs, so the C# makes the fight's world 0 itself (Tests/Orc/OrcFights.cs). `files()`: [name, text] of each, in order.
 */
async function world0Of(S, fight, make) {
  const { probeRoot, withTables, FIELDS, PATHS } = await orcContext(S);
  const { world0Listener } = await import('../probe/world0.mjs');
  const files = [];
  const record = (world) => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'between', undefined, FIELDS), PATHS)));
  const { listener } = await world0Listener({ record, label: `unity/Tools~/live/orc.mjs: ${fight}`, write: (name, text) => files.push([name, text]) });
  globalThis.__hacsWorld0 = listener;
  try {
    return { world: make(), files };
  } finally {
    globalThis.__hacsWorld0 = undefined;
  }
}

/** The drivers a dense recording takes: a replay's (think then step, replay.mjs), and a corpus fight's held to think-then-step (`strict`). */
const DENSE_DRIVERS = ['replay', 'corpus'];

/**
 * Record (or with no steps, scout) one fight in this process; `dense` (a replay fight, or a corpus fight that thinks then steps): every
 * step's line too, returned and in the index, and (recording) the fight's createWorld calls in `<fight>/world0/` (world0Of). `steps`
 * 'last': the fight's last step alone. `until`: a scout (no steps) cut after that step.
 */
export async function runOne({ fight, steps: asked, out, walk, dense = false, every = null, until = null }) {
  const S = await source({ world0: dense });
  const setup = await fightOf(S, fight);
  if (dense && !DENSE_DRIVERS.includes(setup.driver)) throw new Error(`orc --dense: ${fight} is neither a replay fight nor a corpus fight (its driver: ${setup.driver})`);
  const steps = asked === 'last' ? [setup.length] : asked;
  const made = dense && out ? await world0Of(S, fight, () => setup.make()) : { world: setup.make(), files: [] };
  const { world } = made;
  const strict = dense && setup.driver !== 'replay';
  const recorder = await orcRecorder(S, { dir: out, fight, steps, walk, cut: setup.cut && (steps.length > 0 || until !== null), driver: setup.driver, dense, every, until, strict, table: setup.table });
  // (after the recorder, which makes the fight's folder afresh)
  for (const [name, text] of made.files) {
    mkdirSync(join(out, fight, 'world0'), { recursive: true });
    writeFileSync(join(out, fight, 'world0', name), text);
  }
  recorder.arm(world);
  const reach = REACH[fight];
  const reached = [];
  if (reach && !steps.length) {
    // (the scout of a REACH fight: the steps whose men, as the step begins, the mechanism will move; read after the recorder counted it)
    const context = { STYLES: (await import('../../../src/moves.js')).STYLES };
    const recording = globalThis.__hacsProbe;
    globalThis.__hacsProbe = (edge, level, phase, probed, locals) => {
      recording(edge, level, phase, probed, locals);
      if (probed === world && edge === 'before' && level === 'step' && phase === 'begin' && world.fighters.some((fighter) => reach(context, fighter))) reached.push(recorder.step);
    };
  }
  const length = steps.length ? Math.max(...steps) : until ?? setup.length;
  setup.drive(world, recorder, length);
  const result = recorder.done();
  return { fight, driver: setup.driver, length: recorder.step, hash: S.worldHash(world), log: result.log, recorded: result.index.length, ...(dense ? { dense: result.dense } : {}), ...(reach && !steps.length ? { reached } : {}) };
}

/** Up to `most` of `list`, spread: its first, its last and evenly between. */
function spread(list, most) {
  if (list.length <= most) return [...list];
  return [...new Set(Array.from({ length: most }, (_, at) => list[Math.round((at * (list.length - 1)) / (most - 1))]))];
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
    const chosen = chooseSteps(scout.log, { every: battle ? 300 : 100, most: battle ? 12 : 32 });
    // (a REACH fight: some of the steps its mechanism runs in too)
    const reached = scout.reached ? spread(scout.reached, REACHED_MOST) : [];
    const steps = reached.length ? [...new Set([...chosen, ...reached])].sort((a, b) => a - b) : chosen;
    const walkSteps = battle ? [steps[0], steps[Math.floor(steps.length / 2)], steps[steps.length - 1]] : steps;
    const recorded = JSON.parse(node(['--fight', fight, '--steps', steps.join(','), '--out', out, ...(walk ? ['--walk-steps', walkSteps.join(',')] : []), '--json']));
    list.push({ fight, driver: recorded.driver, length: scout.length, steps, walk: walk ? walkSteps : [], ms: Date.now() - started, ...(scout.reached ? { reached } : {}) });
    console.error(`orc: ${fight}: ${scout.length} steps, recorded ${steps.length} (${steps.join(',')}) in ${((Date.now() - started) / 1000).toFixed(1)} s${scout.reached ? `; the mechanism (REACH) at ${scout.reached.length} steps, these recorded: ${reached.join(',')}` : ''}`);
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

// ---- Dense: a replay fight's every step (A12) ----------------------------------------------------------------------------------------

/** Milestone (a)'s five fights (ENGINE-ROADMAP section 2, PARITY D35): the dense recorder's by default. */
export const DENSE = ['duel-sengoku', 'duel-colosseum', 'duel-field', '2v2', 'staff'];

/** The spacing of a dense fight's full records. */
export const DENSE_EVERY = 10;

/** The steps a dense fight writes whole, from its scout's lines: step 1 (the chain's start), every `every`th, the last, each with an event. */
export function denseSteps(lines, every = DENSE_EVERY) {
  const chosen = new Set([1, lines.length]);
  for (let step = every; step <= lines.length; step += every) chosen.add(step);
  for (const line of lines) if (line.kinds.length) chosen.add(line.step);
  return [...chosen].filter((step) => step >= 1).sort((a, b) => a - b);
}

/** The first step and half where two runs' dense hashes part (null: none), with the steps both ran. */
function hashesPart(a, b) {
  const steps = Math.max(a.length, b.length);
  for (let at = 0; at < steps; at += 1) {
    for (const half of [0, 1]) {
      if (a[at]?.[half] !== b[at]?.[half]) return { step: at + 1, half: half ? 'after the step' : 'after the think', a: a[at]?.[half] ?? null, b: b[at]?.[half] ?? null };
    }
  }
  return null;
}

const bytesUnder = (dir) => filesUnder(dir).reduce((sum, file) => sum + statSync(join(dir, file)).size, 0);

/** DIR/corpus.json's entry for `fight` set (made, or replaced), the others kept: the dense corpus's list, as --check reads it. */
function corpusEntry(out, entry) {
  const file = join(out, 'corpus.json');
  const corpus = existsSync(file) ? JSON.parse(readFileSync(file, 'utf8')) : { version: 1, fights: [] };
  const at = corpus.fights.findIndex((each) => each.fight === entry.fight);
  if (at >= 0) corpus.fights[at] = entry;
  else corpus.fights.push(entry);
  writeFileSync(file, `${JSON.stringify(corpus, null, 1)}\n`);
}

/**
 * Each fight densely, each run in a process of its own: scouted (its lines, no file), the records' steps chosen from them (denseSteps), then
 * recorded to its end; the recording's lines must be the scout's, every step (exit 1 if not: writing records moved the fight).
 */
function denseCorpus({ out, fights, every }) {
  mkdirSync(out, { recursive: true });
  let same = true;
  for (const fight of fights) {
    const started = Date.now();
    const scout = JSON.parse(node(['--scout', '--dense', '--fight', fight]));
    const steps = denseSteps(scout.dense, every);
    node(['--fight', fight, '--steps', steps.join(','), '--out', out, '--dense-record', '--every', String(every), '--json']);
    const index = JSON.parse(readFileSync(join(out, fight, 'index.json'), 'utf8'));
    const part = hashesPart(scout.dense.map((line) => line.hash), index.dense.map((line) => line.hash));
    const lines = JSON.stringify(scout.dense) === JSON.stringify(index.dense);
    same &&= !part && lines;
    const bytes = bytesUnder(join(out, fight));
    const events = scout.dense.filter((line) => line.kinds.length).length;
    corpusEntry(out, { fight, driver: index.driver, length: scout.length, steps, walk: [], every, ms: Date.now() - started, bytes });
    console.error(`orc dense: ${fight}: ${scout.length} steps, ${scout.length * 2} hashes; records at ${steps.length} steps (${events} with an event); ${(bytes / 1e6).toFixed(1)} MB in ${((Date.now() - started) / 1000).toFixed(1)} s; the recording's lines ${lines ? 'the scout\'s' : `NOT the scout's${part ? ` (from step ${part.step}, ${part.half})` : ''}`}`);
  }
  return same;
}

/**
 * A pair (or any steps) on demand: recorded densely into a scratch folder, its lines checked against the dense index kept in `out/fight`
 * (mergedIndex throws if the fight ran otherwise, before anything is copied), then its steps' folders put in place of any kept for them,
 * the index merged, DIR/corpus.json's entry updated. With no index kept, the pair's own dense index (to its last step). A step the index
 * has walked is not recorded again unwalked.
 */
async function denseOnDemand({ fight, steps, out, walk }) {
  const file = join(out, fight, 'index.json');
  const kept = existsSync(file) ? JSON.parse(readFileSync(file, 'utf8')) : null;
  const keptWalked = new Set(kept ? walkedSteps(kept.walk, kept.steps) : []);
  const asked = walk ? steps : steps.filter((step) => !keptWalked.has(step));
  if (!asked.length) return { fight, recorded: 0, note: `${steps.join(',')} already walked in ${file}` };
  const scratch = mkdtempSync(join(tmpdir(), 'orc-pair-'));
  let result;
  try {
    result = await runOne({ fight, steps: asked, out: scratch, walk: walk ? asked : false, dense: true, every: kept?.every ?? DENSE_EVERY });
    const made = JSON.parse(readFileSync(join(scratch, fight, 'index.json'), 'utf8'));
    const index = kept ? mergedIndex(kept, made, file) : made;
    mkdirSync(join(out, fight), { recursive: true });
    // (a step's kept folder replaced whole: walked now and not before, its old after-end record would be left beside the walk's)
    for (const step of asked) {
      rmSync(join(out, fight, `step${step}`), { recursive: true, force: true });
      cpSync(join(scratch, fight, `step${step}`), join(out, fight, `step${step}`), { recursive: true });
    }
    writeFileSync(file, indexText(index));
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
  const index = JSON.parse(readFileSync(file, 'utf8'));
  if (existsSync(join(out, 'corpus.json'))) {
    const corpus = JSON.parse(readFileSync(join(out, 'corpus.json'), 'utf8'));
    const was = corpus.fights.find((each) => each.fight === fight);
    corpusEntry(out, { ...(was ?? { fight, driver: index.driver, length: index.dense.length }), steps: index.steps.map((entry) => entry.step), walk: walkedSteps(index.walk, index.steps), every: index.every, bytes: bytesUnder(join(out, fight)) });
  }
  return { fight, recorded: result.recorded, steps: asked, ran: result.length, file };
}

/**
 * --inert --dense, one fight in this process: `plain`, no hooks, worldHash taken by the driver itself after each think (`thought`) and
 * after each step; `dense`, the hooks and the dense recorder writing its records at `steps` into `out`, its lines' hashes. Each with the
 * end's hash and the snapshot's sha256.
 */
async function inertDenseRun(fight, mode, out, steps, every, until = null) {
  let S;
  if (mode === 'plain') {
    const { loadSource } = await import('../hrpl.mjs');
    S = await loadSource();
  } else S = await source({ world0: true });
  const setup = await fightOf(S, fight);
  if (!DENSE_DRIVERS.includes(setup.driver)) throw new Error(`orc --inert --dense: ${fight} is neither a replay fight nor a corpus fight`);
  // (dense: its createWorld calls recorded as a dense recording records them, the files kept in memory)
  const world = mode === 'dense' ? (await world0Of(S, fight, () => setup.make())).world : setup.make();
  // (`until`: the run cut after that step, as a dense recording of `--steps 1,N` is)
  const length = until ?? setup.length;
  let hashes;
  if (mode === 'dense') {
    const recorder = await orcRecorder(S, { dir: out, fight, steps, cut: setup.cut, driver: setup.driver, dense: true, every, until, strict: setup.driver !== 'replay', table: setup.table });
    recorder.arm(world);
    setup.drive(world, recorder, length);
    hashes = recorder.done().dense.map((line) => line.hash);
  } else {
    hashes = [];
    const hashing = {
      think() {
        if (hashes.length) hashes[hashes.length - 1][1] = S.worldHash(world);
        // (a corpus driver runs to its own length: cut before the think of the step after the last, its CUT caught by the driver)
        if (hashes.length >= length) throw CUT;
      },
      thought() { hashes.push([S.worldHash(world), null]); },
    };
    setup.drive(world, hashing, length);
    hashes[hashes.length - 1][1] = S.worldHash(world);
  }
  return { hashes, hash: S.worldHash(world), snapshot: sha(JSON.stringify(S.snapshotWorld(world))), hooked: Boolean(globalThis.__hacsState) };
}

/**
 * The dense recorder changes no hash: per fight (each run a process of its own) the scout (hooks, the dense lines, no file), the dense
 * recording (its records written into `out`), and the plain run (no hooks, hashed by the driver): their two hashes at every step the same;
 * and the end (hash, snapshot) of those and of a bare run (no hooks, nothing hashed: --inert-run plain) the same. Exit 1 if not.
 */
function inertDense({ out, fights, every, asked = [] }) {
  let same = true;
  // (`asked`: --steps 1,N, the records at those steps alone and every run cut after N: a battle)
  const until = asked.length ? Math.max(...asked) : null;
  const cut = until !== null ? ['--until', String(until)] : [];
  for (const fight of fights) {
    const started = Date.now();
    const scout = JSON.parse(node(['--scout', '--dense', '--fight', fight, ...cut]));
    const steps = asked.length ? asked : denseSteps(scout.dense, every);
    const plain = JSON.parse(node(['--inert-dense-run', fight, 'plain', ...cut]));
    const dense = JSON.parse(node(['--inert-dense-run', fight, 'dense', out, steps.join(','), String(every), ...cut]));
    const bare = JSON.parse(node(['--inert-run', fight, String(scout.length), 'plain', out]));
    const scouted = scout.dense.map((line) => line.hash);
    const parts = [['plain', 'scout', hashesPart(plain.hashes, scouted)], ['plain', 'dense', hashesPart(plain.hashes, dense.hashes)]].filter(([, , part]) => part);
    const ends = new Set([plain, dense, bare].map((run) => `${run.hash} ${run.snapshot}`));
    const hooks = !plain.hooked && !bare.hooked && dense.hooked;
    const ok = parts.length === 0 && plain.hashes.length === scout.length && dense.hashes.length === scout.length && ends.size === 1 && scout.hash === plain.hash && hooks;
    same &&= ok;
    const told = parts.map(([a, b, part]) => `${a} and ${b} part at step ${part.step}, ${part.half} (${part.a}, ${part.b})`).join('; ');
    console.log(`${fight} ${scout.length} steps: ${plain.hashes.length * 2} hashes (after each think and each step) with no hooks, scouting and recording ${steps.length} steps' records: ${parts.length ? told : 'every one the same'}; the end ${[...ends].map((end) => `${end.slice(0, 8)} ${end.slice(9, 21)}`).join(' / ')} (no hooks, hashed by the driver; recorded; bare)${hooks ? '' : ' [HOOKS NOT AS ASKED]'}: ${ok ? 'SAME' : 'DIFFERENT'} (${((Date.now() - started) / 1000).toFixed(1)} s)`);
  }
  return same;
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
  // (a corpus driver runs to its own length: cut before the think of the step after `steps`, its CUT caught by the driver)
  let thinks = 0;
  const counter = { think() { thinks += 1; if (thinks > steps) throw CUT; } };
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
      // (a dense corpus's fight, recorded densely again: its every step's line too)
      const dense = entry.every ? ['--dense-record', '--every', String(entry.every)] : [];
      node([...(live ? ['--live'] : []), '--fight', fight, '--steps', entry.steps.join(','), '--out', scratch, ...walk, ...dense, ...(live ? [] : ['--json'])]);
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
  const only = argument('--only') ? argument('--only').split(',') : null;
  const every = Number(argument('--every') ?? DENSE_EVERY);
  if (process.argv.includes('--inert-dense-run')) {
    const at = process.argv.indexOf('--inert-dense-run');
    const [name, mode, dir, chosen, spacing] = process.argv.slice(at + 1);
    const until = argument('--until') ? Number(argument('--until')) : null;
    console.log(JSON.stringify(await inertDenseRun(name, mode, dir, mode === 'dense' ? chosen.split(',').map(Number) : [], Number(spacing), until)));
    return;
  }
  if (process.argv.includes('--inert')) {
    const dir = out ?? join(ROOT, '..', 'orc-inert');
    const same = process.argv.includes('--dense') ? inertDense({ out: dir, fights: only ?? (fight ? [fight] : DENSE), every, asked: steps }) : inert(dir);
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
    const until = argument('--until') ? Number(argument('--until')) : null;
    console.log(JSON.stringify(await runOne({ fight, steps: [], out: null, walk: false, dense: process.argv.includes('--dense'), until })));
    return;
  }
  if (process.argv.includes('--dense')) {
    if (!out) throw new Error('orc --dense: --out <dir>');
    if (steps.length) {
      // (a pair on demand: --fight F --steps k-1,k)
      if (!fight) throw new Error('orc --dense --steps: --fight <name>');
      const result = await denseOnDemand({ fight, steps, out, walk: walk === true || Array.isArray(walk) });
      console.log(result.recorded ? `${fight}: steps ${result.steps.join(',')} recorded into ${join(out, fight)} (${result.ran} steps run, every line its index's)` : `${fight}: nothing recorded (${result.note})`);
      return;
    }
    const same = denseCorpus({ out, fights: only ?? (fight ? [fight] : DENSE), every });
    process.exit(same ? 0 : 1);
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
  if (!fight || !out || !steps.length) throw new Error('orc: --fight <name> --steps 1,2,... --out <dir> (or --scout, --corpus, --table, --inert, --live, --dense)');
  // (--dense-record: denseCorpus's and --check's recording of a dense fight, made afresh)
  const result = await runOne({ fight, steps, out, walk, ...(process.argv.includes('--dense-record') ? { dense: true, every } : {}) });
  if (process.argv.includes('--json')) console.log(JSON.stringify({ fight: result.fight, driver: result.driver, length: result.length, recorded: result.recorded }));
  else console.log(`${fight}: ${result.recorded} steps recorded into ${join(out, fight)}`);
}

if (process.argv[1] && resolve(process.argv[1]) === SELF) await main();
