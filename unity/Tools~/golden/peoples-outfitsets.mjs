// Golden data for the two leaf modules of slice C4c: node unity/Tools~/golden/peoples-outfitsets.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/peoples-outfitsets.json
// Every table of src/outfitsets.js (OUTFIT_SETS, OUTFIT_BLURBS, HELM_NAMES, ARM_NAMES) and src/peoples.js (PEOPLES) walked leaf by leaf in
// Object.keys order, with the identity map (an object or array met again is written as the path it was first met at) and the keys that hold
// undefined (the walk of bodytypes.mjs, same entry kinds); peopleBuilds() on the real PEOPLES, every build dumped key for key (key order, the
// numbers by bits, `ages` and `mix` with whether the array is the table's own); and peopleBuilds on the inputs a JS caller can pass: undefined,
// a people whose `of` is no people, no ranks, an `of` chain (a base that has no figures), rounding edges, key orders, an empty `mix`, and the
// Object.prototype names ('constructor': the one place the port deviates, recorded with JS's own result).
// Every number is `f64` (text and bits). The expectations are the JS's own results.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, root, writeGolden } from './run.mjs';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

if (process.version !== 'v22.23.5') throw new Error(`peoples-outfitsets golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const outfitsets = await load('src/outfitsets.js');
const peoples = await load('src/peoples.js');

// ---- tables: the walk of bodytypes.mjs --------------------------------------------------------------------------------------------------------
const seen = new Map();
const walked = [];
function walk(value, path) {
  if (value === undefined) walked.push(['u', path]);
  else if (value === null) walked.push(['z', path]);
  else if (typeof value === 'number') walked.push(['n', path, f64(value)]);
  else if (typeof value === 'string') walked.push(['s', path, value]);
  else if (typeof value === 'boolean') walked.push(['b', path, value]);
  else if (seen.has(value)) walked.push(['=', path, seen.get(value)]);
  else {
    seen.set(value, path);
    if (Array.isArray(value)) {
      walked.push(['a', path, value.length]);
      value.forEach((item, index) => walk(item, `${path}[${index}]`));
    } else {
      const keys = Object.keys(value);
      walked.push(['o', path, keys]);
      for (const key of keys) walk(value[key], `${path}.${key}`);
    }
  }
}
const MODULES = [['outfitsets', 'src/outfitsets.js', outfitsets], ['peoples', 'src/peoples.js', peoples]];
const tableOrder = [];
for (const [name, path, module] of MODULES) {
  const text = readFileSync(join(root, path), 'utf8').replace(/\r\n/g, '\n');
  const at = (table) => text.search(new RegExp(`^export const ${table}\\b`, 'm'));
  const tables = Object.keys(module).filter((key) => typeof module[key] !== 'function').sort((a, b) => at(a) - at(b));
  tableOrder.push({ module: name, tables });
  for (const table of tables) walk(module[table], `${name}.${table}`);
}

// ---- peopleBuilds -----------------------------------------------------------------------------------------------------------------------------
/** A build as the C# test compares it: its keys in order, each figure by bits, `ages` and `mix` (a mix's kinds dumped the same way). */
function dumpBuild(build, source) {
  const out = { keys: Object.keys(build), heightCm: f64(build.heightCm), weightKg: f64(build.weightKg), exercise: f64(build.exercise) };
  if ('skill' in build) out.skill = f64(build.skill);
  if ('spread' in build) out.spread = f64(build.spread);
  if ('ages' in build) out.ages = { rows: build.ages.map((row) => row.map(f64)), table: build.ages === source?.ages };
  if ('mix' in build) out.mix = build.mix.map(([share, kind], i) => [f64(share), dumpBuild(kind, source.mix[i][1])]);
  return out;
}
function dumpBuilds(builds, peoplesIn) {
  const out = [];
  for (const [name, ranks] of Object.entries(builds)) {
    const people = peoplesIn[name];
    out.push([name, Object.entries(ranks).map(([rank, build]) => [rank, dumpBuild(build, people.ranks[rank])])]);
  }
  return out;
}
const real = dumpBuilds(peoples.peopleBuilds(), peoples.PEOPLES);
const viaUndefined = dumpBuilds(peoples.peopleBuilds(undefined), peoples.PEOPLES);
if (JSON.stringify(real) !== JSON.stringify(viaUndefined)) throw new Error('peopleBuilds(undefined) differs from peopleBuilds()');

const base = { heightCm: 170, weightKg: 60, exercise: 0.5 };
const EDGES = [
  ['an `of` that is no people, one rank', { x: { of: 'nope', ranks: { a: {} } } }],
  ['an `of` that is no people, no rank', { x: { of: 'nope', ranks: {} } }],
  ['an empty table', {}],
  ['no ranks', { x: { ...base } }],
  ['an `of` chain: a base with no figures', { a: { ...base, ranks: {} }, b: { of: 'a', ranks: { r: { heightCm: 1 } } }, c: { of: 'b', ranks: { r: { heightCm: 1, skill: 0.5 } } } }],
  ['an `of` named later than its people', { c: { of: 'a', ranks: { r: { heightCm: 2, weightKg: 3, exercise: 0.25 } } }, a: { ...base, ranks: { r: {} } } }],
  ['an empty `of` is no `of`', { a: { ...base, of: '', ranks: { r: { heightCm: 1 } } } }],
  ['rounding: heights to the unit, weights to a tenth, training to a thousandth', {
    a: { heightCm: 170.5, weightKg: 60.05, exercise: 0.0005, ranks: { r: { heightCm: 0.5, weightKg: 0.05, exercise: 0.0005 }, s: { heightCm: -0.5, weightKg: -0.15, exercise: -0.0015 }, t: {}, u: { heightCm: -171, weightKg: -61, exercise: -0.5 }, v: { heightCm: 0.49999999999999994, weightKg: 1e21, exercise: 1e-9 } } },
  }],
  ['sums that land off the figure', { a: { heightCm: 168, weightKg: 66, exercise: 0.5, ranks: { r: { exercise: 0.18 }, s: { weightKg: 0.1 }, t: { exercise: 0.35 }, u: { exercise: 0.07 } } } }],
  ['key orders: rest keys first, in the difference\'s order', { a: { ...base, ranks: { r: { skill: 1, heightCm: 2 }, s: { heightCm: 2, skill: 1 }, t: { exercise: 0.1, spread: 1.5, weightKg: 1, ages: [[1, 16, 60]] }, u: { ages: [], skill: 0 } } } }],
  ['a mix: empty; one kind; kinds with ages and skill; mix before the figures', {
    a: { ...base, ranks: {
      r: { heightCm: 1, mix: [] },
      s: { mix: [[1, {}]] },
      t: { mix: [[0.4, { ages: [[1, 22, 40]] }], [0.6, { heightCm: -6, weightKg: -9, exercise: -0.15, skill: 0.15 }]], heightCm: 3, skill: 0.2, spread: 1.5 },
    } },
  }],
  ['a people of an `of` with a mix on a base that has no figures', { a: { ranks: {} }, b: { of: 'a', ranks: { r: { mix: [[1, { heightCm: 1 }]] } } } }],
  ['`of` names an Object.prototype key (JS reads a function: every figure NaN; the port throws)', { x: { of: 'constructor', ranks: { a: { heightCm: 1 } } } }, 'prototype'],
];
const edges = EDGES.map(([label, input, kind]) => {
  const json = JSON.stringify(input);
  const entry = { label, input: json, kind: kind ?? 'plain' };
  try {
    const parsed = JSON.parse(json);
    entry.result = dumpBuilds(peoples.peopleBuilds(parsed), parsed);
  } catch (error) {
    entry.throws = error.constructor.name;
  }
  return entry;
});

writeGolden('peoples-outfitsets', {
  tableOrder,
  tables: walked,
  builds: real,
  edges,
});
