// World-0 probes for slice C7.1 (physics.js createWorld and createFighter): for each createWorld call a fight's setup makes, what went
// in and the world that came out, for World0ParityTests (C#: load the arguments, Sim.CreateWorld, save, compare byte for byte).
//
//   node unity/Tools~/probes-c7-1.mjs                 writes unity/Assets/Hacs/Sim/Tests/Probes~/c7-1/<fight>/ for the fights in FIXTURES
//   node unity/Tools~/probes-c7-1.mjs --check         writes them again into a temporary folder and fails (exit 1) unless byte for byte the same
//   node unity/Tools~/probes-c7-1.mjs --corpus <dir> [--jobs n] [--only <key>,...]
//                                                     every fight of the census corpus (probe/corpus.mjs) and the flagship duels, into <dir>
//                                                     (not committed: World0ParityTests reads it under HACS_WORLD0_DIR), plus <dir>/index.json
//   node unity/Tools~/probes-c7-1.mjs --fight <key> --out <dir>   one fight, in this process (what the modes above run per fight)
//
// Per call k of a fight (a setup may make more than one world), in <dir>/<fight with ':' as '-'>/:
// - `args-k.json`: createWorld's plain arguments (a data file's shape: `{ version, source, tables }`, the arguments its `tables`). `options`: the keys of its options object in their order; each given option as JSON
//   (seed, place, climate, timeLimit, general, formation, artillery); `corners`: each entry's own corner or null; `kitLevels`: armycost.js
//   kitLevel(inputs) of each entry's inputs (the content's measure sidegeneral.js defaultGeneralIndex reads), as "<JS text> <bits hex>".
// - `argsrec-k.json`: the objects among the arguments, as a probe record (snapshotWorld of `{ world, engine, memo, tables }`, the step dumps'
//   format) taken as createWorld is entered: `world.fighters[i].body.inputs` each entry's inputs, `world.arena` and `world.rules` the options'
//   (absent where not given), and the process' engine state and identity memos then (a process keeps them across worlds: D7).
// - `lie-k.json` (where the call names a `place`): the content createWorld reads for it (arenaOnItsGround: env/lie.js envLieOf), PLACE_ENV[place]
//   as `{ place, entry }`, `entry` null for none, else `{ own, terrain: { seed, layers: [{ from, length, height, shape }] } }` (an absent
//   key as null).
// - `world0-k.json`: the world createWorld returned, as the same probe record, taken before its caller touches it.
// Each fight runs in a process of its own, as the census and the step dumps run them (the module memos are the process').

import { execFileSync, spawn } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'c7-1');
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};

/**
 * The committed set: small fights, one of each way createWorld is reached (a pair, a team, a rider, the flagship duels through createSim),
 * and (F5, REVIEW-2) the smallest corpus fight of two ways a battle's setup goes that no small fight reaches: a side `marched` onto the
 * field (physics.js:2496 marchBefore: Agincourt's, the smaller of the two), and a side drilled by its level's order (:2473 formUp's body over
 * `formation[corner].drill`: Qi Jiguang's squads, the smallest of the 22 that form up). The third, a town's terrain (:2435 onOpenGround:
 * Pyongyang's, the only one), waits: its record holds world.arena.terrain by reference as SCENARIOS.pyongyang.arena.terrain (a getter over
 * places/pyongyang.js pyongyangTownTerrain), which the C# Tables do not hold, so the codec cannot load it.
 */
const FIXTURES = ['pair-doppelsoeldner-plate', 'team-2v2', 'ride-knight', 'duel-sengoku', 'duel-colosseum', 'scenario-agincourt', 'scenario-qiJiguang'];

/** The flagship duels as tools/livesim.mjs NAMED sets them up (createSim's setup, main.js newBoutSteps' shape). */
const FLAGSHIP = {
  'duel-sengoku': ['plate', 'tosei', 7, 'sengoku'],
  'duel-colosseum': ['murmillo', 'retiarius', 152, 'colosseum'],
};

const dirOf = (key) => key.replace(/:/g, '-');

const bitsOf = (x) => {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, x);
  return `${String(x)} ${view.getBigUint64(0).toString(16).padStart(16, '0')}`;
};

/** One fight in this process: its createWorld calls written into `dir`. */
async function recordFight(key, dir) {
  await import('./probe/register.mjs');
  register('./probes-c7-1-hooks.mjs', import.meta.url, { data: { repoRoot: ROOT } });
  const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
  const { tablePaths, withTables } = await import('./probe/identity.mjs');
  const { corpus, loadSource } = await import('./probe/corpus.mjs');
  const S = { ...(await loadSource()), corpus };
  const { kitLevel } = await import('../../src/armycost.js');
  const { PLACE_ENV } = await import('../../src/env/config.js');
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const record = (world) => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'between', undefined, FIELDS), PATHS)));
  const out = join(dir, dirOf(key));
  mkdirSync(out, { recursive: true });
  let call = 0;
  globalThis.__hacsWorld0 = (edge, args, made) => {
    const [fighterInputs, options] = args;
    const entries = fighterInputs.map((entry) => ({ inputs: entry.inputs ?? entry, corner: entry.corner ?? null }));
    if (edge === 'before') {
      const given = options ?? {};
      const plain = { options: Object.keys(given) };
      for (const name of ['seed', 'place', 'climate', 'timeLimit', 'general', 'formation', 'artillery']) if (name in given && given[name] !== undefined) plain[name] = given[name];
      plain.corners = entries.map((entry) => entry.corner);
      plain.kitLevels = entries.map((entry) => bitsOf(kitLevel(entry.inputs)));
      const file = { version: 1, source: `unity/Tools~/probes-c7-1.mjs: ${key}, createWorld call ${call}`, tables: plain };
      writeFileSync(join(out, `args-${call}.json`), `${JSON.stringify(file, null, 1)}\n`);
      const world = { fighters: entries.map((entry) => ({ body: { inputs: entry.inputs } })) };
      if (given.arena !== undefined) world.arena = given.arena;
      if (given.rules !== undefined) world.rules = given.rules;
      writeFileSync(join(out, `argsrec-${call}.json`), record(world));
      if (typeof given.place === 'string' && given.place) {
        // The content createWorld reads for a place (arenaOnItsGround: env/lie.js envLieOf reads PLACE_ENV[place]'s own and terrain).
        const own = PLACE_ENV[given.place];
        const terrain = own?.terrain;
        const layers = terrain?.layers?.map((layer) => ({ from: layer.from ?? null, length: layer.length, height: layer.height, shape: layer.shape ?? null }));
        const entry = own ? { own: Boolean(own.own), terrain: terrain ? { seed: terrain.seed, layers: layers ?? null } : null } : null;
        const lie = { version: 1, source: `unity/Tools~/probes-c7-1.mjs: ${key}, createWorld call ${call}`, tables: { place: given.place, entry } };
        writeFileSync(join(out, `lie-${call}.json`), `${JSON.stringify(lie, null, 1)}\n`);
      }
      return;
    }
    writeFileSync(join(out, `world0-${call}.json`), record(made));
    call += 1;
  };
  if (FLAGSHIP[key]) {
    const [red, blue, seed, place] = FLAGSHIP[key];
    S.sim.createSim({
      mode: 'sandbox', scenario: null, muster: null,
      entries: [{ inputs: structuredClone(S.cases.WARRIOR.get(red)), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get(blue)), corner: 'blue' }],
      seed, place, general: null, battleMode: false, simQuality: 'high',
    });
  } else {
    const fight = S.corpus(S, key)[0];
    if (!fight) throw new Error(`probes-c7-1: no fight ${key}`);
    S.TABLE_DUEL.enabled = Boolean(fight.table);
    try {
      fight.make();
    } finally {
      S.TABLE_DUEL.enabled = false;
    }
  }
  globalThis.__hacsWorld0 = undefined;
  if (call === 0) writeFileSync(join(out, 'none.json'), '{"createWorld":0}\n');
}

/** The fights' keys: the fixtures' (their corpus keys), or every corpus fight and the flagship duels. */
async function corpusKeys() {
  const { corpus, loadSource } = await import('./probe/corpus.mjs');
  const S = { ...(await loadSource()), corpus };
  return [...S.corpus(S).map((fight) => fight.key), ...Object.keys(FLAGSHIP)];
}

const keyOfDir = (name) => (FLAGSHIP[name] ? name : name.replace(/-/, ':').replace(/-/, ':'));

function runOne(key, dir) {
  execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--fight', key, '--out', dir], { stdio: 'inherit' });
}

/** Every file under `dir`, relative, sorted. */
function files(dir, under = dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? files(path, under) : [relative(under, path).replace(/\\/g, '/')];
  }).sort();
}

const lf = (text) => text.replace(/\r\n/g, '\n');

async function fixturesInto(dir, keys) {
  for (const key of keys) runOne(key, dir);
}

async function main() {
  const fight = argument('--fight');
  if (fight) {
    await recordFight(fight, argument('--out'));
    return;
  }
  const corpusDir = argument('--corpus');
  if (corpusDir) {
    const only = argument('--only');
    const keys = only ? only.split(',') : await corpusKeys();
    const jobs = Number(argument('--jobs') ?? 1);
    mkdirSync(corpusDir, { recursive: true });
    const failed = [];
    let next = 0;
    const worker = async () => {
      while (next < keys.length) {
        const key = keys[next];
        next += 1;
        const code = await new Promise((done) => {
          const child = spawn(process.execPath, [fileURLToPath(import.meta.url), '--fight', key, '--out', corpusDir], { stdio: ['ignore', 'ignore', 'pipe'] });
          let errors = '';
          child.stderr.on('data', (chunk) => { errors += chunk; });
          child.on('close', (status) => {
            if (status !== 0) failed.push({ key, error: errors.split('\n').slice(0, 6).join(' | ') });
            done(status);
          });
        });
        console.log(`${code === 0 ? 'ok  ' : 'FAIL'} ${key}`);
      }
    };
    await Promise.all(Array.from({ length: jobs }, worker));
    writeFileSync(join(corpusDir, 'index.json'), `${JSON.stringify({ fights: keys.map(dirOf), failed }, null, 1)}\n`);
    console.log(`probes-c7-1 --corpus: ${keys.length - failed.length}/${keys.length} fights recorded in ${corpusDir}`);
    return;
  }
  const keys = FIXTURES.map(keyOfDir);
  if (process.argv.includes('--check')) {
    const fresh = mkdtempSync(join(tmpdir(), 'probes-c7-1-'));
    try {
      await fixturesInto(fresh, keys);
      const want = files(fresh);
      const have = files(OUT);
      let same = JSON.stringify(want) === JSON.stringify(have);
      if (!same) console.error(`probes-c7-1 --check: the files differ: made ${want.join(', ')}; committed ${have.join(', ')}`);
      for (const file of want) {
        if (!have.includes(file)) continue;
        if (lf(readFileSync(join(fresh, file), 'utf8')) !== lf(readFileSync(join(OUT, file), 'utf8'))) {
          console.error(`probes-c7-1 --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'probes-c7-1: up to date' : 'probes-c7-1: OUT OF DATE (run node unity/Tools~/probes-c7-1.mjs)');
      process.exitCode = same ? 0 : 1;
    } finally {
      rmSync(fresh, { recursive: true, force: true });
    }
    return;
  }
  const made = mkdtempSync(join(tmpdir(), 'probes-c7-1-'));
  await fixturesInto(made, keys);
  rmSync(OUT, { recursive: true, force: true });
  renameSync(made, OUT);
  console.log(`probes-c7-1: ${files(OUT).length} files in ${relative(ROOT, OUT)}`);
}

await main();
