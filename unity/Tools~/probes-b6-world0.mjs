// World 0 of the scenario levels as the game makes them (slice B6a): for each level of scenarios.js SCENARIOS (pyongyang among them since
// B7: its floor's terrain is places/pyongyang.js's, PlacesPack in the C#) and each seed 1 to 4, the createWorld call sim.js createSim makes from the game's own
// setup, as probe/world0.mjs records it, and world 0's worldHash. LevelWorld0Tests (Tests/Content) makes the same call in C# from the same
// setup (SimSetup.SimLevel, WorldCallOf, SimWorld.CreateWorld) and compares.
//
//   node unity/Tools~/probes-b6-world0.mjs           writes unity/Assets/Hacs/Sim/Tests/Probes~/b6-world0/
//   node unity/Tools~/probes-b6-world0.mjs --check   records again into a temporary folder; exit 1 unless byte for byte the same
//   node unity/Tools~/probes-b6-world0.mjs --level <key> --seed <n> --out <dir>   one level at one seed, in this process
//
// The setup is main.js's for a level (the game's Battle Mode), line for line, with one change: the cast is drawn from the seeded stream
// at the bout's seed (scenarios.js:2789 scenarioWorld, `scenario.cast(seededRandom(seed))`), where main.js:4008 draws it from
// Math.random. So:
//   - main.js:598 `{ mode: state.game, scenario, muster: null }`, mode 'level'; :599 the level is sim.js simLevel(setup);
//   - main.js:4008-4009 the rosters: the level's cast, else scenarioFighters' men one a side; :4011 a cast's sides at their own sizes,
//     else main.js:219's `teamSizes` (1 a side, so no crew is added: :530 ensureRoster);
//   - main.js:4002, :4013 each side's lead: its general by sidegeneral.js defaultGeneralIndex for a cast that is no stage, else 0;
//   - main.js:603 the entries, red then blue; :605-612 a name used twice gets a number;
//   - main.js:616 `place` the level's scene; :619 `general` { corner: state.playSide ('red', main.js:190), index: the red lead };
//     :623 `battleMode` (a level that is no stage); :625 `simQuality` the device's tier: 'high' here; `largeBattle` not given;
//   - main.js:631 `createSim(setup, scenario)`.
// Each level and seed runs in a process of its own (the engine state and memos a fresh process's, as C#'s are).
//
// Written, under OUT:
//   - `<level>/args-0.json`, `argsrec-0.json`, `lie-0.json`: seed 1's createWorld call (probe/world0.mjs; World0Args reads them);
//   - `digest.json`: per level and seed, the sha256 of each file probe/world0.mjs wrote (world0-0.json included, not committed), the
//     sha256 of the call's canonical text (`canonicalCall` below: LevelWorld0Tests makes the same text from the C# call), world 0's
//     worldHash (createWorld's world as it returns), createSim's world's worldHash (after Battle Mode's generals, armGenerals: B6b's),
//     the setup's general and the men a side; and the levels left out, with why.

import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmdirSync, statSync, unlinkSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b6-world0');
const SEEDS = [1, 2, 3, 4];
/** The levels left out, each with why (the brief: listed as waiting, never skipped as a pass). */
export const WAITING = {};
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};
const lf = (text) => text.replace(/\r\n/g, '\n');
const sha256 = (text) => createHash('sha256').update(lf(text), 'utf8').digest('hex');

// ---- The canonical text of a createWorld call ----------------------------------------------------------------------------------------
// One text for one call by value, made alike from the JS's files and from the C# call (LevelCall.Canonical): `{"args":…,"lie":…,"world":…}`,
// where `args` is args-k.json's tables, `lie` lie-k.json's tables (null where no place is named) and `world` the probe record's `world`
// (argsrec-k.json) with its references followed, taken as { fighters: [{ body: { inputs } }], arena, rules } (each where present). Every
// object's keys sorted (by UTF-16 code unit), arrays in order; numbers as JSON.stringify writes them; the record's tags kept as written
// ({ u: 1 } undefined, { n: 'NaN' } a number JSON cannot hold, { f: 1 } code); a typed array as { t, v }, a Set as { s }, a Map as { m }; the arena's
// terrain (a place's floor) by terrainPlain: its solids once, its grid's cells as indices into them.

/**
 * The record's value `value` with its references followed (rows of `doc`); the row `terrain` (the arena's terrain, where it holds one) as
 * terrainPlain writes it.
 */
function plainOf(doc, value, depth = 0, terrain = null) {
  if (depth > 200) throw new Error('canonicalCall: a record nested past 200 levels (a cycle?)');
  if (value === null || typeof value !== 'object') return value;
  if (Array.isArray(value)) throw new Error('canonicalCall: a bare array in a record');
  if (!('r' in value)) return value;
  if (value.r === terrain) return terrainPlain(doc, value.r);
  const row = doc.rows[value.r];
  if (row.o) return Object.fromEntries(Object.entries(row.o).map(([key, v]) => [key, plainOf(doc, v, depth + 1, terrain)]));
  if (row.a) return row.a.map((v) => plainOf(doc, v, depth + 1, terrain));
  if (row.t) return { t: row.t, v: row.v.map((v) => plainOf(doc, v, depth + 1, terrain)) };
  if (row.s) return { s: row.s.map((v) => plainOf(doc, v, depth + 1, terrain)) };
  if (row.m) return { m: row.m.map(([k, v]) => [plainOf(doc, k, depth + 1, terrain), plainOf(doc, v, depth + 1, terrain)]) };
  throw new Error(`canonicalCall: row ${value.r} of no kind`);
}

/** The row of the call's arena's terrain (physics/terrain.js createTerrain's: a place's floor), null where it holds none. */
function terrainRowOf(doc, world) {
  const arena = doc.rows[world.r]?.o?.arena;
  if (!arena || typeof arena !== 'object' || !('r' in arena)) return null;
  const terrain = doc.rows[arena.r]?.o?.terrain;
  return terrain && typeof terrain === 'object' && 'r' in terrain ? terrain.r : null;
}

/**
 * A terrain by value, once: its keys followed as plainOf follows them, but its `grid` (a Map of cell to the solids in it, each a reference
 * to one of `solids`) as each cell's solids' indices in `solids`. (Followed whole, pyongyang's 931 solids in 47,144 cells are 61,264 copies:
 * past the length a string may have.) LevelCanonical.TerrainOf (the C#) writes the same from the C# world's record.
 */
function terrainPlain(doc, r) {
  const row = doc.rows[r].o;
  const solids = doc.rows[row.solids.r].a;
  const indexOf = new Map(solids.map((solid, index) => [solid.r, index]));
  const index = (solid) => {
    if (!indexOf.has(solid.r)) throw new Error(`canonicalCall: the terrain's grid holds row ${solid.r}, not one of its solids`);
    return indexOf.get(solid.r);
  };
  return Object.fromEntries(Object.entries(row).map(([key, v]) => [key, key === 'grid'
    ? { m: doc.rows[v.r].m.map(([cell, list]) => [plainOf(doc, cell), doc.rows[list.r].a.map(index)]) }
    : plainOf(doc, v)]));
}

/** JSON with every object's keys sorted. */
export function canonicalJson(value) {
  if (value === null || typeof value !== 'object') return JSON.stringify(value);
  if (Array.isArray(value)) return `[${value.map(canonicalJson).join(',')}]`;
  return `{${Object.keys(value).sort().map((key) => `${JSON.stringify(key)}:${canonicalJson(value[key])}`).join(',')}}`;
}

/** The call's canonical text from the texts of args-k.json, argsrec-k.json and lie-k.json (null: none written). */
export function canonicalCall(argsText, argsrecText, lieText) {
  const args = JSON.parse(argsText).tables;
  const doc = JSON.parse(argsrecText);
  const root = doc.rows[doc.root].o;
  const given = plainOf(doc, root.world, 0, terrainRowOf(doc, root.world));
  const world = { fighters: given.fighters.map((fighter) => ({ body: { inputs: fighter.body.inputs } })) };
  if ('arena' in given) world.arena = given.arena;
  if ('rules' in given) world.rules = given.rules;
  return canonicalJson({ args, lie: lieText === null ? null : JSON.parse(lieText).tables, world });
}

// ---- One level at one seed, in this process -------------------------------------------------------------------------------------------

/** main.js's setup for a level (the head names each line), its cast from the seeded stream at `seed`. */
export function levelSetup(S, key, seed) {
  // main.js:598-599
  const setup = { mode: 'level', scenario: key, muster: null };
  const level = S.sim.simLevel(setup);
  // main.js:4008-4009 (chooseLevelSteps, its own battleNamed(key) as simLevel's: battleOf makes the same level each call)
  const rosters = level.cast ? level.cast(S.seededRandom(seed)) : Object.fromEntries(S.scenarioFighters(level).map(({ inputs, corner }) => [corner, [inputs]]));
  // main.js:4011 (a cast's sides at their sizes), main.js:219 (1 a side)
  const teamSizes = level.cast ? { red: rosters.red.length, blue: rosters.blue.length } : { red: 1, blue: 1 };
  // main.js:4002, :4013
  const lead = { red: 0, blue: 0 };
  if (level.cast && !level.stage) for (const corner of ['red', 'blue']) lead[corner] = Math.max(0, S.defaultGeneralIndex(rosters[corner].slice(0, teamSizes[corner])));
  // main.js:603 (teamFor: ensureRoster adds no one, every side is at its size), :605-612
  const sides = ['red', 'blue'].map((corner) => rosters[corner].slice(0, teamSizes[corner]).map((inputs) => ({ inputs, corner })));
  const names = new Map();
  for (const entry of [...sides[0], ...sides[1]]) {
    const count = (names.get(entry.inputs.name) ?? 0) + 1;
    names.set(entry.inputs.name, count);
    if (count > 1) entry.inputs = { ...entry.inputs, name: `${entry.inputs.name.split(' ')[0]} ${count}` };
  }
  // main.js:616 (a level's scene), :619, :623, :625
  const place = level.scene;
  const general = { corner: 'red', index: lead.red ?? 0 };
  const battleMode = Boolean(level) && !level.stage;
  Object.assign(setup, { entries: [...sides[0], ...sides[1]], seed, place, general, battleMode, simQuality: 'high' });
  return { setup, level };
}

async function recordOne(key, seed, dir) {
  await import('./probe/register.mjs');
  register('./probes-c7-1-hooks.mjs', import.meta.url, { data: { repoRoot: ROOT } });
  const { probeRoot, readProbeFields } = await import('./probe/root.mjs');
  const { tablePaths, withTables } = await import('./probe/identity.mjs');
  const { world0Listener } = await import('./probe/world0.mjs');
  const physics = await import('../../src/physics.js');
  const S = {
    seededRandom: physics.seededRandom,
    sim: await import('../../src/sim.js'),
    snapshotWorld: (await import('../../src/simsnapshot.js')).snapshotWorld,
    scenarioFighters: (await import('../../src/scenarios.js')).scenarioFighters,
    defaultGeneralIndex: (await import('../../src/sidegeneral.js')).defaultGeneralIndex,
  };
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const record = (world) => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'between', undefined, FIELDS), PATHS)));
  mkdirSync(dir, { recursive: true });
  const texts = {};
  const { listener, calls } = await world0Listener({ record, label: `unity/Tools~/probes-b6-world0.mjs: ${key} seed ${seed}`, write: (name, text) => { texts[name] = text; writeFileSync(join(dir, name), text); } });
  let worldHash = null;
  globalThis.__hacsWorld0 = (edge, args, made) => {
    listener(edge, args, made);
    // World 0: createWorld's world as it returns, before createSim touches it (armGenerals, largeBattle, simQuality).
    if (edge === 'after' && worldHash === null) worldHash = S.sim.worldHash(made);
  };
  const { setup, level } = levelSetup(S, key, seed);
  const world = S.sim.createSim(setup, level);
  globalThis.__hacsWorld0 = undefined;
  if (calls() !== 1) throw new Error(`probes-b6-world0: ${key} seed ${seed}: ${calls()} createWorld calls, expected 1`);
  const files = Object.fromEntries(Object.keys(texts).sort().map((name) => [name, sha256(texts[name])]));
  const summary = {
    level: key, seed, men: { red: setup.entries.filter((e) => e.corner === 'red').length, blue: setup.entries.filter((e) => e.corner === 'blue').length },
    general: setup.general, battleMode: setup.battleMode, files,
    call: sha256(canonicalCall(texts['args-0.json'], texts['argsrec-0.json'], texts['lie-0.json'] ?? null)),
    worldHash, simHash: S.sim.worldHash(world),
  };
  writeFileSync(join(dir, 'summary.json'), `${JSON.stringify(summary, null, 1)}\n`);
}

// ---- Every level and seed --------------------------------------------------------------------------------------------------------------

async function levelKeys() {
  const { SCENARIOS } = await import('../../src/scenarios.js');
  return Object.keys(SCENARIOS);
}

/** Every level and seed recorded under `into` (`<level>/seed-<n>/`), then OUT's layout made there in `<into>/out`. */
async function recordAll(into) {
  const keys = await levelKeys();
  const levels = {};
  for (const key of keys) {
    if (WAITING[key]) continue;
    levels[key] = {};
    for (const seed of SEEDS) {
      const dir = join(into, key, `seed-${seed}`);
      execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--level', key, '--seed', String(seed), '--out', dir], { stdio: ['ignore', 'inherit', 'inherit'] });
      const summary = JSON.parse(readFileSync(join(dir, 'summary.json'), 'utf8'));
      delete summary.level;
      delete summary.seed;
      levels[key][seed] = summary;
      console.log(`${key} seed ${seed}: ${summary.men.red}+${summary.men.blue} men, worldHash ${summary.worldHash}`);
    }
  }
  const out = join(into, 'out');
  mkdirSync(out, { recursive: true });
  for (const key of Object.keys(levels)) {
    mkdirSync(join(out, key), { recursive: true });
    for (const name of ['args-0.json', 'argsrec-0.json', 'lie-0.json']) {
      const from = join(into, key, 'seed-1', name);
      if (existsSync(from)) cpSync(from, join(out, key, name));
    }
  }
  const digest = { version: 1, source: 'unity/Tools~/probes-b6-world0.mjs', seeds: SEEDS, waiting: WAITING, levels };
  writeFileSync(join(out, 'digest.json'), `${JSON.stringify(digest, null, 1)}\n`);
  return out;
}

/** Every file under `dir`, relative, sorted. */
function files(dir, under = dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? files(path, under) : [relative(under, path).replace(/\\/g, '/')];
  }).sort();
}

/** Empties `dir` file by file, then its folders deepest first (no recursive removal: the lanes' brief); `dir` itself is left. */
function clear(dir) {
  if (!existsSync(dir)) return;
  for (const file of files(dir)) unlinkSync(join(dir, file));
  const folders = (at) => readdirSync(at).filter((name) => statSync(join(at, name)).isDirectory()).flatMap((name) => [...folders(join(at, name)), join(at, name)]);
  for (const folder of folders(dir)) rmdirSync(folder);
}

async function main() {
  const level = argument('--level');
  if (level) {
    await recordOne(level, Number(argument('--seed')), argument('--out'));
    return;
  }
  const scratch = mkdtempSync(join(tmpdir(), 'probes-b6-world0-'));
  try {
    const made = await recordAll(scratch);
    if (process.argv.includes('--check')) {
      const want = files(made);
      const have = files(OUT);
      let same = JSON.stringify(want) === JSON.stringify(have);
      if (!same) console.error(`probes-b6-world0 --check: the files differ: made ${want.length}, committed ${have.length}`);
      for (const file of want) {
        if (!have.includes(file)) continue;
        if (lf(readFileSync(join(made, file), 'utf8')) !== lf(readFileSync(join(OUT, file), 'utf8'))) {
          console.error(`probes-b6-world0 --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'probes-b6-world0: up to date' : 'probes-b6-world0: OUT OF DATE (run node unity/Tools~/probes-b6-world0.mjs)');
      process.exitCode = same ? 0 : 1;
      return;
    }
    clear(OUT);
    mkdirSync(OUT, { recursive: true });
    cpSync(made, OUT, { recursive: true });
    console.log(`probes-b6-world0: ${files(OUT).length} files in ${relative(ROOT, OUT)}`);
  } finally {
    clear(scratch);
    rmdirSync(scratch);
  }
}

if (process.argv[1] && resolve(process.argv[1]).toLowerCase() === fileURLToPath(import.meta.url).toLowerCase()) await main();
