// Golden: the level modules' data by value (slice B3-T), against which StageDefsGoldenTests checks the objects Content/Levels makes from
// StagesTables.g.cs (gen-stages.mjs) and LevelModeTables.g.cs (gen-levelmode.mjs). From the LIVE modules (the stages as their builders,
// landform.js and terrain.js made them):
//   - every `export const` of the eleven identity level modules that is data, and stages.js STAGES: its canonical text's sha256 (below);
//   - each stage of STAGES: every key of its definition but `sections`, and each section's every key (its bounds, its terrain: the solids, its
//     portals, spawns, items, rest, and its mechanisms: levers, gates, ladders, seals), each as its canonical sha256 and, for an array, its
//     length; with each section's spawns' ids and presets and its mechanisms' ids, to read.
// The canonical text: a value's kind and value with nothing left to the writer: `n<String(x)>` (`n-0` for -0), `s<length>:<text>`, `t`/`f`,
// `z` for null or undefined in an array, `[a,b]`, and an object `{k=v,...}` its keys sorted (UTF-16 order) as `s<length>:<key>`, a key that holds
// null or undefined left out (the engine's classes hold no difference between absent, null and undefined but by a key log, which no level
// class has). It is the same text the C# test writes of the made objects.
//   node unity/Tools~/golden/stage-defs.mjs -> unity/Assets/Hacs/Sim/Tests/Golden/stage-defs.json (a rerun is byte-identical)
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden;
// the gate reruns a golden tool that names this flag).

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { load, root, writeGolden } from './run.mjs';

const MODULES = ['levelmode/awareness.js', 'levelmode/presets.js', 'levelmode/stages/dnbuild.js', 'levelmode/stages/dunnottar-sewer.js', 'levelmode/stages/dunnottar-chapel.js',
  'levelmode/stages/dunnottar-vault.js', 'levelmode/stages/dunnottar-light.js', 'levelmode/stages/dunnottar.js', 'levelmode/stages/pyongyang-night.js',
  'levelmode/stages/testyard-vault.js', 'levelmode/stages/testyard.js', 'levelmode/stages.js'];

export function canon(value) {
  if (value === null || value === undefined) return 'z';
  if (typeof value === 'number') return `n${Object.is(value, -0) ? '-0' : String(value)}`;
  if (typeof value === 'string') return `s${value.length}:${value}`;
  if (typeof value === 'boolean') return value ? 't' : 'f';
  if (Array.isArray(value)) return `[${value.map(canon).join(',')}]`;
  if (typeof value === 'object' && Object.getPrototypeOf(value) === Object.prototype) {
    const keys = Object.keys(value).filter((key) => value[key] !== null && value[key] !== undefined).sort();
    return `{${keys.map((key) => `s${key.length}:${key}=${canon(value[key])}`).join(',')}}`;
  }
  throw new Error(`canon: a ${typeof value} is not level data`);
}

const sha = (value) => createHash('sha256').update(canon(value), 'utf8').digest('hex');
const entry = (value) => (Array.isArray(value) ? { n: value.length, sha: sha(value) } : { sha: sha(value) });
const ids = (list) => (list ?? []).map((item) => item.id ?? null);

// A module's own data: its `export const`s that are no functions (probe/identity.mjs exportedTables' rule; dunnottar.js's `export { DN_Y, ... }
// from './dnbuild.js'` are dnbuild.js's).
const exportsOut = {};
const live = {};
for (const file of MODULES) {
  live[file] = await load(`src/${file}`);
  const text = readFileSync(join(root, 'src', file), 'utf8').replace(/\r\n/g, '\n');
  const at = (name) => text.search(new RegExp(`^export const ${name}\\b`, 'm'));
  const names = Object.keys(live[file]).filter((name) => at(name) >= 0 && typeof live[file][name] !== 'function').sort((a, b) => at(a) - at(b));
  for (const name of names) exportsOut[`${file}:${name}`] = sha(live[file][name]);
}

const stages = {};
for (const [key, def] of Object.entries(live['levelmode/stages.js'].STAGES)) {
  const keys = {};
  for (const name of Object.keys(def)) if (name !== 'sections' && def[name] !== null && def[name] !== undefined) keys[name] = entry(def[name]);
  stages[key] = {
    sha: sha(def),
    keys,
    sections: def.sections.map((section) => {
      const out = { id: section.id, keys: {} };
      for (const name of Object.keys(section)) if (section[name] !== null && section[name] !== undefined) out.keys[name] = entry(section[name]);
      out.solids = (section.terrain ?? []).length;
      out.spawns = (section.spawns ?? []).map((spawn) => `${spawn.id ?? ''} ${spawn.preset ?? ''}`.trim());
      out.mechanisms = { levers: ids(section.levers), gates: ids(section.gates), ladders: ids(section.ladders), seals: ids(section.seals) };
      return out;
    }),
  };
}

// Level Mode's constant tables (gen-levelmode.mjs's, through levelmode-tables.mjs: LEVEL_CONFIG, CUTSCENE, ENDING_WAIT, TWIST, WATER,
// BATTLE_WATER, STENCH, SEAL), each its canonical sha256.
const levelmode = {};
for (const [name, value] of Object.entries(await load('unity/Tools~/levelmode-tables.mjs'))) levelmode[name] = sha(value);

// presets.js:259 levelPreset(key) of every preset: `normaliseInputs(structuredClone(LEVEL_PRESETS[key]))` (body.js), its canonical sha256.
const presets = live['levelmode/presets.js'];
const levelPresets = {};
for (const key of Object.keys(presets.LEVEL_PRESETS)) levelPresets[key] = sha(presets.levelPreset(key));

writeGolden('stage-defs', { exports: exportsOut, stages, levelmode, levelPresets });
console.log(`stage-defs: ${Object.keys(exportsOut).length} exports, ${Object.keys(stages).length} stages, ${Object.values(stages).reduce((n, s) => n + s.sections.length, 0)} sections`);
