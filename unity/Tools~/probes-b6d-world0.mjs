// World 0 of custom battles as the game makes them (slice B6d): for each battle of BATTLES (custombattle.js: a first visit's, and three
// set up by hand: units on foot and horse, allies and a unit's edits, the man played on blue) and each seed 1 and 2, the battle itself
// (settled, its JSON), the createWorld call sim.js createSim makes from the game's own setup, as probe/world0.mjs records it, and world 0's
// worldHash. CustomWorld0Tests (Tests/Content) makes the same battle and call in C# (CustomBattles, SimSetup.SimLevel, WorldCallOf,
// SimWorld.CreateWorld) and compares.
//
//   node unity/Tools~/probes-b6d-world0.mjs           writes unity/Assets/Hacs/Sim/Tests/Probes~/b6d-world0/
//   node unity/Tools~/probes-b6d-world0.mjs --check   records again into a temporary folder; exit 1 unless byte for byte the same
//   node unity/Tools~/probes-b6d-world0.mjs --battle <key> --seed <n> --out <dir>   one battle at one seed, in this process
//
// The setup is main.js's for a custom battle, line for line (the setup screen's Fight: main.js:6087 `enterLevel(CUSTOM_BATTLE.key,
// customSetup(battle))`):
//   - main.js:4296 a setup that chose the man played plays his side (`playSide`); :4002 `state.muster` the setup; :4003 `state.lead` its
//     lead's index on his side, 0 elsewhere;
//   - main.js:4005 the level (battleNamed: custombattle.js customLevel of the setup's battle); :4007 the rosters a structuredClone of the
//     setup's cast; :4011 each side at its own size; :4013 the other side's lead its general (sidegeneral.js defaultGeneralIndex);
//   - main.js:598-599 `{ mode: 'level', scenario: 'custom', muster: setup }` and sim.js simLevel (customLevel, then musterLevel);
//   - main.js:603 the entries, red then blue; :605-612 a name used twice gets a number; :616 `place` the level's scene; :619 `general`
//     { corner: playSide, index: its lead }; :623 `battleMode` (no stage); :625 `simQuality` 'high' here; `largeBattle` not given;
//   - main.js:631 `createSim(setup, scenario)`.
// Each battle and seed runs in a process of its own (the engine state and memos a fresh process's, as C#'s are). Files are written and
// removed one by one (no folder is removed whole).
//
// Written, under OUT:
//   - `<battle>/args-0.json`, `argsrec-0.json`, `lie-0.json`: seed 1's createWorld call (probe/world0.mjs; World0Args reads them);
//   - `digest.json`: per battle, its settled JSON; per battle and seed, the sha256 of each file probe/world0.mjs wrote (world0-0.json
//     included, not committed), the sha256 of the call's canonical text (probes-b6-world0.mjs canonicalCall), world 0's worldHash, createSim's
//     world's worldHash (after armGenerals: B6b's), the setup's general and the men a side.

import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmdirSync, statSync, unlinkSync, writeFileSync } from 'node:fs';
import { register } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { canonicalCall } from './probes-b6-world0.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b6d-world0');
const SEEDS = [1, 2];
const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};
const lf = (text) => text.replace(/\r\n/g, '\n');
const sha256 = (text) => createHash('sha256').update(lf(text), 'utf8').digest('hex');

const men = (unit, count, at) => Array.from({ length: count }, () => ({ unit, at }));

/**
 * The battles, each made by custombattle.js from plain data (CustomWorld0Tests makes the same in C#): `first` a first visit's
 * (firstBattle: a random army each side, the enemy costing as much); `set` knights on foot and one on his horse against ashigaru spears,
 * the rider played; `allies` Rome with the Huns against the Mongols on the Sengoku valley's ground, the legionaries' unit edited (fed,
 * women), the man played on blue; `storage` custombattle.test.js's kept battle (Ottomans against the Ming in Cajamarca's square).
 */
export const BATTLES = {
  first: (C) => C.firstBattle(),
  set: (C) => C.settleBattle({ map: 'field', factions: { red: 'knights', blue: 'japanese' }, sides: { red: { men: [...men('plate', 3, [-6, 0]), { unit: 'plate.horse', at: [-12, 8] }] }, blue: { men: men('ashigaruSpear', 4, [7, -3]) } }, lead: { corner: 'red', index: 3 } }),
  allies: (C) => C.settleBattle({ map: 'sengoku', factions: { red: 'romans', blue: 'steppe' }, allies: { red: ['huns'] }, sides: { red: { men: [...men('legionary', 6, [-8, 1]), ...men('huns.rider.steppeBow', 2, [-10, 6])], edits: { legionary: { fed: 0.8, women: 0.5 } } }, blue: { men: men('steppeArcher.horse', 4, [9, -2]) } }, lead: { corner: 'blue', index: 1 } }),
  storage: (C) => C.settleBattle({ map: 'cajamarca', factions: { red: 'ottomans', blue: 'chinese' }, sides: { red: { men: men('janissary', 5, [-5, 2]), formation: 'wedge' }, blue: { men: men('mingSpear', 7, [6, -1]), formation: 'hand' } }, lead: { corner: 'blue', index: 2 } }),
};

/** main.js's setup for a custom battle (the head names each line). */
export function customBattleSetup(S, battle, seed) {
  const muster = S.custom.customSetup(battle);
  // main.js:4296, :190
  const playSide = muster.lead ? muster.lead.corner : 'red';
  // main.js:4002-4003
  const lead = { red: 0, blue: 0, ...(muster.lead ? { [muster.lead.corner]: muster.lead.index } : {}) };
  // main.js:4005 (battleNamed), :4007, :4011
  const scenario = S.custom.customLevel(muster.battle);
  const rosters = { red: structuredClone(muster.cast.red), blue: structuredClone(muster.cast.blue) };
  const teamSizes = { red: rosters.red.length, blue: rosters.blue.length };
  // main.js:4013
  if (scenario.cast && !scenario.stage) for (const corner of ['red', 'blue']) if (muster.lead?.corner !== corner) lead[corner] = Math.max(0, S.defaultGeneralIndex(rosters[corner].slice(0, teamSizes[corner])));
  // main.js:598-599
  const setup = { mode: 'level', scenario: S.custom.CUSTOM_BATTLE.key, muster };
  const level = S.sim.simLevel(setup);
  // main.js:603 (teamFor: ensureRoster adds no one), :605-612
  const sides = ['red', 'blue'].map((corner) => rosters[corner].slice(0, teamSizes[corner]).map((inputs) => ({ inputs, corner })));
  const names = new Map();
  for (const entry of [...sides[0], ...sides[1]]) {
    const count = (names.get(entry.inputs.name) ?? 0) + 1;
    names.set(entry.inputs.name, count);
    if (count > 1) entry.inputs = { ...entry.inputs, name: `${entry.inputs.name.split(' ')[0]} ${count}` };
  }
  // main.js:616, :619, :623, :625
  const place = level.scene;
  const general = { corner: playSide, index: lead[playSide] ?? 0 };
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
  const S = {
    sim: await import('../../src/sim.js'),
    custom: await import('../../src/custombattle.js'),
    snapshotWorld: (await import('../../src/simsnapshot.js')).snapshotWorld,
    defaultGeneralIndex: (await import('../../src/sidegeneral.js')).defaultGeneralIndex,
  };
  const FIELDS = readProbeFields();
  const PATHS = await tablePaths();
  const record = (world) => JSON.stringify(S.snapshotWorld(withTables(probeRoot(world, 'between', undefined, FIELDS), PATHS)));
  mkdirSync(dir, { recursive: true });
  const battle = BATTLES[key](S.custom);
  const texts = {};
  const { listener, calls } = await world0Listener({ record, label: `unity/Tools~/probes-b6d-world0.mjs: ${key} seed ${seed}`, write: (name, text) => { texts[name] = text; writeFileSync(join(dir, name), text); } });
  let worldHash = null;
  globalThis.__hacsWorld0 = (edge, args, made) => {
    listener(edge, args, made);
    // World 0: createWorld's world as it returns, before createSim touches it (armGenerals, largeBattle, simQuality).
    if (edge === 'after' && worldHash === null) worldHash = S.sim.worldHash(made);
  };
  const { setup, level } = customBattleSetup(S, battle, seed);
  const world = S.sim.createSim(setup, level);
  globalThis.__hacsWorld0 = undefined;
  if (calls() !== 1) throw new Error(`probes-b6d-world0: ${key} seed ${seed}: ${calls()} createWorld calls, expected 1`);
  const files = Object.fromEntries(Object.keys(texts).sort().map((name) => [name, sha256(texts[name])]));
  const summary = {
    battle: JSON.stringify(battle),
    men: { red: setup.entries.filter((e) => e.corner === 'red').length, blue: setup.entries.filter((e) => e.corner === 'blue').length },
    general: setup.general, battleMode: setup.battleMode, files,
    call: sha256(canonicalCall(texts['args-0.json'], texts['argsrec-0.json'], texts['lie-0.json'] ?? null)),
    worldHash, simHash: S.sim.worldHash(world),
  };
  writeFileSync(join(dir, 'summary.json'), `${JSON.stringify(summary, null, 1)}\n`);
}

/** Every file under `dir`, relative, sorted. */
function files(dir, under = dir) {
  if (!existsSync(dir)) return [];
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? files(path, under) : [relative(under, path).replace(/\\/g, '/')];
  }).sort();
}

/** `dir` emptied file by file, then its folders, deepest first (each rmdir of an empty folder). */
function clear(dir) {
  if (!existsSync(dir)) return;
  for (const file of files(dir)) unlinkSync(join(dir, file));
  const folders = (at) => readdirSync(at).filter((name) => statSync(join(at, name)).isDirectory()).flatMap((name) => [...folders(join(at, name)), join(at, name)]);
  for (const folder of folders(dir)) rmdirSync(folder);
}

/** Every battle and seed recorded under `into` (`<battle>/seed-<n>/`), then OUT's layout made in `<into>/out`. */
function recordAll(into) {
  const battles = {};
  for (const key of Object.keys(BATTLES)) {
    battles[key] = { seeds: {} };
    for (const seed of SEEDS) {
      const dir = join(into, key, `seed-${seed}`);
      execFileSync(process.execPath, [fileURLToPath(import.meta.url), '--battle', key, '--seed', String(seed), '--out', dir], { stdio: ['ignore', 'inherit', 'inherit'] });
      const summary = JSON.parse(readFileSync(join(dir, 'summary.json'), 'utf8'));
      if (battles[key].battle !== undefined && battles[key].battle !== summary.battle) throw new Error(`probes-b6d-world0: ${key}: the battle differs between seeds`);
      battles[key].battle = summary.battle;
      delete summary.battle;
      battles[key].seeds[seed] = summary;
      console.log(`${key} seed ${seed}: ${summary.men.red}+${summary.men.blue} men, worldHash ${summary.worldHash}`);
    }
  }
  const out = join(into, 'out');
  mkdirSync(out, { recursive: true });
  for (const key of Object.keys(battles)) {
    mkdirSync(join(out, key), { recursive: true });
    for (const name of ['args-0.json', 'argsrec-0.json', 'lie-0.json']) {
      const from = join(into, key, 'seed-1', name);
      if (existsSync(from)) copyFileSync(from, join(out, key, name));
    }
  }
  const digest = { version: 1, source: 'unity/Tools~/probes-b6d-world0.mjs', seeds: SEEDS, battles };
  writeFileSync(join(out, 'digest.json'), `${JSON.stringify(digest, null, 1)}\n`);
  return out;
}

function main() {
  const battle = argument('--battle');
  if (battle) return recordOne(battle, Number(argument('--seed')), argument('--out'));
  const scratch = mkdtempSync(join(tmpdir(), 'probes-b6d-world0-'));
  try {
    const made = recordAll(scratch);
    if (process.argv.includes('--check')) {
      const want = files(made);
      const have = files(OUT);
      let same = JSON.stringify(want) === JSON.stringify(have);
      if (!same) console.error(`probes-b6d-world0 --check: the files differ: made ${want.length}, committed ${have.length}`);
      for (const file of want) {
        if (!have.includes(file)) continue;
        if (lf(readFileSync(join(made, file), 'utf8')) !== lf(readFileSync(join(OUT, file), 'utf8'))) {
          console.error(`probes-b6d-world0 --check: ${file} differs`);
          same = false;
        }
      }
      console.log(same ? 'probes-b6d-world0: up to date' : 'probes-b6d-world0: OUT OF DATE (run node unity/Tools~/probes-b6d-world0.mjs)');
      process.exitCode = same ? 0 : 1;
      return undefined;
    }
    clear(OUT);
    for (const file of files(made)) {
      mkdirSync(dirname(join(OUT, file)), { recursive: true });
      copyFileSync(join(made, file), join(OUT, file));
    }
    console.log(`probes-b6d-world0: ${files(OUT).length} files in ${relative(ROOT, OUT)}`);
  } finally {
    clear(scratch);
    rmdirSync(scratch);
  }
  return undefined;
}

if (process.argv[1] && resolve(process.argv[1]).toLowerCase() === fileURLToPath(import.meta.url).toLowerCase()) await main();
