// Slice G10's JS side: a battle the JS game fights, to its own verdict, recorded as the viewer's replay (hrpl.mjs, as replay.mjs records),
// beside the same battle fought by the C# (Program.cs `record`). One run gives both halves their start:
//   <out>/world0/   the fight's createWorld call (probe/world0.mjs: args-0.json, argsrec-0.json, lie-0.json, world0-0.json), from which the
//                   C# makes its own world 0 (`record --world0 <out>/world0`), as orc.mjs's dense recorder writes it for a replay fight;
//   <out>/js.bytes  the JS's replay (HRPL v12, gzip);
//   <out>/js.json   its men and sides, steps, frames, the verdict (winner, how, the step it came at), what stopped it, and worldHash after
//                   every step (sim.js worldHash), so the C#'s record says how long the two stayed equal (`record --js <out>/js.json`).
//
//   node unity/Tools~/battles/jsbattle.mjs --fight sarhu60 --out DIR [--steps N | --max-steps N] [--tail S] [--stride K] [--no-judge] [--no-world0]
//
// Fights: replay.mjs's (duel, staff, 2v2, mounted, sarhu60, duel-field, duel-sengoku, duel-colosseum: made and thought as the recorder makes
// them) and the census corpus's (probe/corpus.mjs, `corpus-<key>` with the key's `:` as `-`, as orc.mjs names them: corpus-scenario-legion is
// scenarios.js scenarioWorld('legion', 1)), thought by thinkAll. Each step: the think, the step (physics.js step, 1/60 s), then battleend.js
// judgeBattle as the page judges after a tick (main.js:1496, simworker.js:72: never on a stage); to the verdict and `--tail` seconds on (3),
// or `--steps` exactly. Node 22, no change to src/: the source is loaded with the probe hooks as orc.mjs loads it (probe/register.mjs, and
// probes-c7-1-hooks.mjs around createWorld for the world0 files).

import { mkdirSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..', '..');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/** The fight's make and think: a replay fight's as replay.mjs has it, a corpus fight's as orc.mjs makes it (TABLE_DUEL as the fight sets it). */
async function setupOf(S, key) {
  if (key.startsWith('corpus-')) {
    const { corpus } = await import('../probe/corpus.mjs');
    const corpusKey = key.slice('corpus-'.length).replace(/-/g, ':');
    const [fight] = corpus(S, corpusKey).filter((candidate) => candidate.key === corpusKey);
    if (!fight) throw new Error(`jsbattle: no corpus fight ${key}`);
    const level = corpusKey.startsWith('scenario:') ? S.SCENARIOS[corpusKey.slice('scenario:'.length)] : null;
    return {
      title: level ? `${level.title ?? corpusKey}: the JS, seed 1` : `${corpusKey}: the JS, seed 1`,
      place: undefined,
      make: () => {
        S.TABLE_DUEL.enabled = Boolean(fight.table);
        return { world: fight.make(), think: (world, dt) => S.thinkAll(world, dt) };
      },
    };
  }
  const { fights } = await import('../replay.mjs');
  const spec = fights(S)[key];
  if (!spec) throw new Error(`jsbattle: no fight ${key} (replay.mjs: ${Object.keys(fights(S)).join(', ')}; or corpus-<key>)`);
  return { title: spec.title, place: spec.place, make: spec.make };
}

async function main() {
  const fight = argument('--fight');
  if (!fight) throw new Error('jsbattle: --fight F --out DIR');
  const out = resolve(argument('--out'));
  const steps = argument('--steps') ? Number(argument('--steps')) : 0;
  const maxSteps = Number(argument('--max-steps') ?? 54000);
  const tail = Number(argument('--tail') ?? 3);
  const stride = Number(argument('--stride') ?? 1);
  const judge = !process.argv.includes('--no-judge');
  const world0 = !process.argv.includes('--no-world0');

  await import('../probe/register.mjs');
  if (world0) register('../probes-c7-1-hooks.mjs', import.meta.url, { data: { repoRoot: ROOT } });
  const { loadSource, createEncoder, STEP_HZ, Writer } = await import('../hrpl.mjs');
  const S = await loadSource();
  const setup = await setupOf(S, fight);
  mkdirSync(out, { recursive: true });

  // world 0, its createWorld call written for the C# (orc.mjs world0Of's way: the probe root's fields and the tables' paths read first)
  let made;
  if (world0) {
    const { probeRoot, readProbeFields } = await import('../probe/root.mjs');
    const { tablePaths, withTables } = await import('../probe/identity.mjs');
    const { world0Listener } = await import('../probe/world0.mjs');
    const FIELDS = readProbeFields();
    const PATHS = await tablePaths();
    const files = [];
    const record = (world) => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'between', undefined, FIELDS), PATHS)));
    const { listener } = await world0Listener({ record, label: `unity/Tools~/battles/jsbattle.mjs: ${fight}`, write: (name, text) => files.push([name, text]) });
    globalThis.__hacsWorld0 = listener;
    try {
      made = setup.make();
    } finally {
      globalThis.__hacsWorld0 = undefined;
    }
    mkdirSync(join(out, 'world0'), { recursive: true });
    for (const [name, text] of files) writeFileSync(join(out, 'world0', name), text);
  } else made = setup.make();
  const { world, think } = made;

  const judgeBattle = S.e4c.battleend.judgeBattle;
  const encoder = createEncoder(S, world, { title: setup.title, key: fight, place: setup.place, stride });
  const body = new Writer(1 << 20);
  encoder.collect(0);
  encoder.writeFrame(0, body);
  const hashes = [];
  const tailSteps = Math.round(tail * STEP_HZ);
  let step = 0;
  let verdictStep = 0;
  let stop = null;
  let frame = 1;
  const started = performance.now();
  for (; ; frame += 1) {
    if (steps ? step >= steps : verdictStep ? step >= verdictStep + tailSteps : step >= maxSteps) break;
    try {
      for (let s = 0; s < stride; s += 1) {
        think(world, 1 / STEP_HZ);
        S.step(world, 1 / STEP_HZ);
        step += 1;
        if (judge && !verdictStep && !world.stage && judgeBattle(world)) verdictStep = step;
        hashes.push(S.worldHash(world));
        if (step % 1800 === 0) console.error(`jsbattle: ${fight}: step ${step}`);
      }
    } catch (error) {
      stop = { type: error?.constructor?.name ?? 'Error', message: String(error?.message ?? error), step: step + 1 };
      break;
    }
    encoder.collect(frame);
    encoder.writeFrame(frame, body);
  }
  const ms = performance.now() - started;
  const file = new Writer(1 << 20);
  encoder.writeHeader(file, frame);
  file.bytes(body.done());
  encoder.writeTrailer(file);
  const raw = file.done();
  const gz = gzipSync(raw, { level: 9 });
  writeFileSync(join(out, 'js.bytes'), gz);
  const corners = world.fighters.map((fighter) => fighter.corner);
  const verdict = world.verdict ? { winner: world.verdict.winner ?? null, how: world.verdict.how, since: world.verdict.since, time: world.verdict.time, step: verdictStep } : null;
  const summary = {
    fight, title: setup.title, place: setup.place ?? null, runtime: `node ${process.version}`,
    men: world.fighters.length, red: corners.filter((c) => c === 'red').length, blue: corners.filter((c) => c === 'blue').length,
    steps: step, frames: frame, stride, events: encoder.events.length, rawBytes: raw.length, fileBytes: gz.length,
    verdict, over: Boolean(world.over), stop, ms: Math.round(ms), msAStep: step ? Math.round((ms / step) * 1000) / 1000 : 0, hashes,
  };
  writeFileSync(join(out, 'js.json'), `${JSON.stringify(summary)}\n`);
  const { hashes: _, ...said } = summary;
  console.log(JSON.stringify(said));
}

await main();
