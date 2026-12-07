// Golden data for src/robotdogs.js and src/horses.js (slice C4d): node unity/Tools~/golden/horses-robotdogs.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/horses-robotdogs.json
// Tables: every table of the two modules walked leaf by leaf in Object.keys order, with the identity map (an object or array met again is written
// as the path it was first met at, per module) and the keys that hold undefined (the walk of peoples-outfitsets.mjs).
// Functions (horses.js; robotdogs.js has none exported): each run by the real module over the inputs callers pass (physics.js, mounted.js,
// armycost.js, custombattle.js, main.js, menu.js, muster.js, randomarmy.js: a man's inputs, a barding key, a part, a height, the horse's withers
// and a facing; a roster; a side-level `mounted`; a setup file) and over edges (undefined, null, unknown keys, NaN).
//
// Encoding (as outfits-fns.mjs): a number is f64 "<JS text> <bits hex>"; a string is itself; true/false; null; undefined is {"u":0}; an array is a JSON
// array; a fresh object is {"o":{key: value}} in Object.keys order; an object the module hands out by reference is {"=":"<path>"}: the path of a table
// object from an exported table ("HORSES/destrier", "BARDING/plate/parts/head"; the first path a walk finds).
// Every number is `f64`. The expectations are the JS's own results.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, root, writeGolden } from './run.mjs';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

if (process.version !== 'v22.23.5') throw new Error(`horses-robotdogs golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const robotdogs = await load('src/robotdogs.js');
const horses = await load('src/horses.js');
const { OUTFITS, FACTIONS } = await load('src/outfits.js');
const { PRESETS, normaliseInputs } = await load('src/body.js');
const H = horses;

// ---- tables ------------------------------------------------------------------------------------------------------------------------------------
function walkInto(walked, seen, value, path) {
  const walk = (v, p) => walkInto(walked, seen, v, p);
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
const MODULES = [['robotdogs', 'src/robotdogs.js', robotdogs], ['horses', 'src/horses.js', horses]];
const tables = [];
const walks = {};
for (const [name, path, module] of MODULES) {
  const text = readFileSync(join(root, path), 'utf8').replace(/\r\n/g, '\n');
  const at = (table) => text.search(new RegExp(`^export const ${table}\\b`, 'm'));
  const names = Object.keys(module).filter((key) => typeof module[key] !== 'function').sort((a, b) => at(a) - at(b));
  tables.push({ module: name, tables: names });
  const walked = [];
  const seen = new Map(); // per module: BARDING.robotShell is ROBOT_SHELL in JS (one object), met in each module's own walk
  for (const table of names) walkInto(walked, seen, module[table], `${name}.${table}`);
  walks[name] = walked;
}

// ---- encoding of values the functions take and give --------------------------------------------------------------------------------------------
// Names of the table objects a function may hand out: the first path of a walk of HORSES, ROBOT_DOGS and BARDING in this order.
const NAMES = new Map();
function nameWalk(value, path) {
  if (value === null || typeof value !== 'object' || NAMES.has(value)) return;
  NAMES.set(value, path);
  if (Array.isArray(value)) value.forEach((each, index) => nameWalk(each, `${path}/${index}`));
  else for (const key of Object.keys(value)) nameWalk(value[key], `${path}/${key}`);
}
nameWalk(H.HORSES, 'HORSES');
nameWalk(robotdogs.ROBOT_DOGS, 'ROBOT_DOGS');
nameWalk(H.BARDING, 'BARDING');

const F64 = /^\S+ [0-9a-f]{16}$/;
function enc(x) {
  if (x === undefined) return { u: 0 };
  if (x === null) return null;
  switch (typeof x) {
    case 'number': return f64(x);
    case 'boolean': return x;
    case 'string':
      if (F64.test(x)) throw new Error(`a string that reads as a number: ${x}`);
      return x;
    case 'object': {
      const name = NAMES.get(x);
      if (name !== undefined) return { '=': name };
      if (Array.isArray(x)) return x.map(enc);
      return { o: Object.fromEntries(Object.keys(x).map((key) => [key, enc(x[key])])) };
    }
    default: throw new Error(`a ${typeof x} in a result`);
  }
}
const run = (fn) => {
  try {
    return { r: enc(fn()) };
  } catch (error) {
    return { threw: error.constructor.name };
  }
};
const clone = (x) => (x === undefined ? undefined : structuredClone(x));

const out = { tables, walks };

// ---- breedOf -----------------------------------------------------------------------------------------------------------------------------------
const BREEDS = [...Object.keys(H.HORSES), ...Object.keys(robotdogs.ROBOT_DOGS)];
out.breedOf = [...BREEDS, 'nope', '', 'Destrier', ' go2', undefined, null].map((key) => ({ key: enc(key), ...run(() => H.breedOf(key)) }));

// ---- bardingAt ---------------------------------------------------------------------------------------------------------------------------------
const BARDINGS = [...Object.keys(H.BARDING), 'nope', undefined, null, ''];
const PARTS = ['head', 'neck', 'chest', 'body', 'legs', 'nope', 'tail', undefined];
const FROMS = [0.6, 0.56, 0.55];
const HEIGHTS = [undefined, Infinity, -1, 0, 0.3, 0.5, 0.75 * 1.58, 1, 1.5, 2, NaN, -Infinity];
for (const from of FROMS) for (const withers of [1.5, 1.3, 1.58]) HEIGHTS.push(from * withers, from * withers - 1e-12, from * withers + 1e-12, Math.fround(from * withers));
const WITHERS = [undefined, 1.5, 1.3, 1.58, 1.55, 0.33, 0, NaN];
const FACINGS = [undefined, null];
for (const yaw of [0, 0.5, Math.PI / 2, -1, Math.PI, 2.2, 0.3]) {
  for (const normal of [[1, 0, 0], [0, 1, 0], [-1, 0, 0], [0, 0, 1], [0.6, -0.8, 0], [0.3, 0.5, 0.8], [0, -1, 0], [0.7, 0.2, -0.6], [0, 0, -1]]) FACINGS.push({ normal, yaw });
}
// (A caller omits the trailing arguments it does not need: height alone, height and withers, all four. The real bardings' real parts get every
// height, withers and facing; the rest a few.)
const cases = [];
const FEW = [undefined, Infinity, 0, 1];
const FEW_FACINGS = [undefined, null, FACINGS[2], FACINGS[6]];
for (const barding of BARDINGS) for (const part of PARTS) {
  const real = ['chest', 'body', 'neck', 'head'].includes(part) && ['plate', 'lamellar', 'brigandine', 'mingFront', 'bare', 'robotShell'].includes(barding);
  for (const height of real ? HEIGHTS : FEW) for (const withers of real ? [undefined, 1.5, 1.3] : [undefined, 1.5]) cases.push([barding, part, height, withers, undefined]);
  if (real) for (const withers of WITHERS) cases.push([barding, part, undefined, withers, undefined]);
  for (const facing of real && ['neck', 'chest', 'head'].includes(part) ? FACINGS : FEW_FACINGS) for (const height of real ? [undefined, 2, 0.1, 1.2] : [undefined]) cases.push([barding, part, height, 1.5, facing]);
}
// Every distinct result by name, once: a table of the distinct names and indices into it; the arguments by pools.
const distinct = [];
const distinctAt = new Map();
const pool = () => {
  const at = new Map();
  const values = [];
  return {
    values,
    of: (x) => {
      const key = JSON.stringify(enc(x));
      if (!at.has(key)) {
        at.set(key, values.length);
        values.push(enc(x));
      }
      return at.get(key);
    },
  };
};
const heights = pool();
const withersPool = pool();
const facings = pool();
out.bardingAt = cases.map(([barding, part, height, withers, facing]) => {
  const result = H.bardingAt(barding, part, height, withers, facing);
  const name = NAMES.get(result);
  if (name === undefined) throw new Error('bardingAt gave an object that is no table object');
  if (!distinctAt.has(name)) {
    distinctAt.set(name, distinct.length);
    distinct.push(name);
  }
  return [enc(barding), enc(part), heights.of(height), withersPool.of(withers), facings.of(facing), distinctAt.get(name)];
});
out.bardingPools = { heights: heights.values, withers: withersPool.values, facings: facings.values };
out.bardingNames = distinct;
// A caller's own: horse.barding of every breed's kit, a capsule's part and its tip's height.
// NONE is the module's own object, which is BARDING's every `NONE`: its first path.
out.noneName = NAMES.get(H.bardingAt('bare', 'head'));

// ---- the inputs --------------------------------------------------------------------------------------------------------------------------------
const CASES = [];
const add = (name, inputs) => CASES.push({ name, inputs });
const KINDS = Object.keys(OUTFITS);
for (const kind of KINDS) for (let design = 0; design < OUTFITS[kind].designs.length; design += 1) add(`d:${kind}:${design}`, { outfit: { kind, design } });
for (const kind of KINDS) for (const horse of ['destrier', 'steppe', 'mingBorder', 'go2', 'vision60', 'nope', '']) add(`h:${kind}:${horse}`, { outfit: { kind, design: 0, horse } });
for (const kind of KINDS) add(`m:${kind}`, { outfit: { kind, design: 0 }, mounted: true });
for (const kind of KINDS) add(`f:${kind}`, { outfit: { kind, design: 0 }, faction: 'steppe', mounted: false });
for (const preset of Object.keys(PRESETS)) {
  add(`p:${preset}`, normaliseInputs(structuredClone(PRESETS[preset])));
  add(`pm:${preset}`, { ...normaliseInputs(structuredClone(PRESETS[preset])), mounted: true });
  add(`pn:${preset}`, structuredClone(PRESETS[preset]));
}
for (const faction of Object.keys(FACTIONS)) add(`faction:${faction}`, { outfit: { kind: 'knight', design: 0 }, faction });
// A kit name as peopleHorse reads it (`inputs.outfit.kind`, not the resolved kind): unknown, odd, with digits, upper case, empty.
for (const kind of ['nope', 'Knight', '', '123', 'a1', 'knightX', 'ming', 'mingX', 'han', 'xiongnu2', 'z', 'ming Brigandine', '_ming']) add(`kind:${kind}`, { outfit: { kind, design: 0 } });
for (const kind of ['nope', 'Knight', 'ming', 'han']) add(`kindf:${kind}`, { outfit: { kind, design: 0 }, faction: 'chinese' });
for (const mounted of [true, false, null, 0, 1, '', 'yes', NaN, undefined]) add(`mounted:${String(mounted)}:knight`, { outfit: { kind: 'knight', design: 0 }, mounted });
for (const mounted of [true, false, null, 0, 1, '', 'yes', undefined]) add(`mounted:${String(mounted)}:dog`, { outfit: { kind: 'go2Dog', design: 0 }, mounted });
for (const mounted of [true, false, undefined]) add(`mounted:${String(mounted)}:silverback`, { outfit: { kind: 'silverback', design: 0 }, mounted });
add('edge:noOutfit', {});
add('edge:nullOutfit', { outfit: null });
add('edge:unknownKind', { outfit: { kind: 'nope', design: 2 } });
add('edge:noKind', { outfit: { design: 0 } });
add('edge:horseOnNoOutfit', { outfit: { horse: 'destrier' } });
add('edge:undefined', undefined);
add('edge:null', null);
out.inputs = CASES.map(({ name, inputs }) => ({ name, inputs: enc(inputs) }));

// What the module reads of each: the single-input functions.
out.byInputs = CASES.map(({ name, inputs }) => ({
  name,
  breedKeyOf: run(() => H.breedKeyOf(clone(inputs))),
  canRide: run(() => H.canRide(clone(inputs))),
  kitRides: run(() => H.kitRides(clone(inputs))),
  mountOf: run(() => H.mountOf(clone(inputs))),
  boltedOn: run(() => H.boltedOn(clone(inputs))),
  isMounted: run(() => H.isMounted(clone(inputs))),
}));

// ---- mountAll ----------------------------------------------------------------------------------------------------------------------------------
const byName = (name) => CASES.find((c) => c.name === name).inputs;
const ROSTERS = [
  ['dogs', ['m:go2Dog', 'm:spotDog', 'm:vision60Dog']],
  ['mixed', ['m:knight', 'm:silverback', 'm:samurai', 'm:go2Dog']],
  ['unmounted', ['d:knight:0', 'd:silverback:0', 'd:samurai:0', 'd:go2Dog:0']],
  ['flagged', ['mounted:false:knight', 'mounted:null:knight', 'mounted:0:knight', 'mounted:yes:knight', 'mounted:undefined:knight']],
  ['presets', Object.keys(PRESETS).map((key) => `p:${key}`)],
  ['empty', []],
];
out.mountAll = ROSTERS.flatMap(([rosterName, names]) => [true, false].map((on) => {
  const roster = names.map((name) => clone(byName(name)));
  const riders = H.mountAll(roster, on);
  return { roster: rosterName, names, on, riders: f64(riders), after: roster.map((inputs) => (inputs === undefined ? enc(undefined) : 'mounted' in inputs ? enc(inputs.mounted) : { u: 0 })), has: roster.map((inputs) => 'mounted' in inputs) };
}));

// ---- sidesMounted ------------------------------------------------------------------------------------------------------------------------------
const SIDES = [
  'both', true, 'red', 'blue', 'green', 'RED', 'Both', false, null, undefined, 0, 1, '', 'x', NaN, [], ['red'], [{ red: true }],
  {}, { red: true }, { blue: 1 }, { red: true, blue: true }, { red: 0, blue: 'x' }, { red: '', blue: null }, { blue: true, red: false }, { red: {}, blue: [] }, { red: NaN, blue: -1 }, { green: true }, { RED: true },
];
out.sidesMounted = SIDES.map((value) => ({ value: enc(value), ...run(() => H.sidesMounted(value)) }));

// ---- mountedTeams ------------------------------------------------------------------------------------------------------------------------------
// A setup file is { <top keys>, teams: { red, blue, <teams keys> } }; its fighters are cases of `inputs` by name (the same objects as the cases').
const PRESET_KEYS = Object.keys(PRESETS);
const TEAM_SETS = {
  mix: { red: ['d:knight:0', 'd:silverback:0', 'm:samurai', 'mounted:false:knight', 'mounted:null:knight', 'mounted:undefined:knight'], blue: ['d:templar:0', 'd:knight:0', 'd:go2Dog:0'] },
  presets: { red: PRESET_KEYS.slice(0, 12).map((key) => `p:${key}`), blue: PRESET_KEYS.slice(12, 24).map((key) => `pm:${key}`) },
  none: { red: [], blue: [] },
  beasts: { red: ['d:silverback:0'], blue: ['d:go2Dog:0'] },
};
out.teamSets = TEAM_SETS;
// spec: { top: { key: value }, teams: undefined (no `teams` key) | { set, omit: [corner], extra: { key: value } } }
const SPECS = [];
const SIDE_VALUES = ['red', 'blue', 'both', true, false, null, {}, { red: true }, { blue: true, red: false }, '', 0];
for (const set of Object.keys(TEAM_SETS)) {
  SPECS.push([`${set}`, { top: {}, teams: { set, omit: [], extra: {} } }]);
  for (const mounted of SIDE_VALUES) {
    SPECS.push([`${set}:mounted=${JSON.stringify(mounted)}`, { top: { mounted }, teams: { set, omit: [], extra: {} } }]);
    SPECS.push([`${set}:mountedSides=${JSON.stringify(mounted)}`, { top: { mountedSides: mounted }, teams: { set, omit: [], extra: {} } }]);
    SPECS.push([`${set}:teams.mounted=${JSON.stringify(mounted)}`, { top: {}, teams: { set, omit: [], extra: { mounted } } }]);
    SPECS.push([`${set}:teams.mountedSides=${JSON.stringify(mounted)}`, { top: {}, teams: { set, omit: [], extra: { mountedSides: mounted } } }]);
  }
  // `??` takes the first that is not null or undefined, a false or '' one included.
  SPECS.push([`${set}:mounted false, sides red`, { top: { mounted: false, mountedSides: 'red' }, teams: { set, omit: [], extra: {} } }]);
  SPECS.push([`${set}:mounted null, sides red`, { top: { mounted: null, mountedSides: 'red' }, teams: { set, omit: [], extra: {} } }]);
  SPECS.push([`${set}:mounted undefined, teams red`, { top: { mounted: undefined }, teams: { set, omit: [], extra: { mounted: 'red' } } }]);
  SPECS.push([`${set}:all four`, { top: { mounted: 'blue', mountedSides: 'red' }, teams: { set, omit: [], extra: { mounted: 'both', mountedSides: 'both' } } }]);
}
SPECS.push(['no teams', { top: {}, teams: undefined }]);
SPECS.push(['no teams, mounted both', { top: { mounted: 'both' }, teams: undefined }]);
SPECS.push(['no blue', { top: {}, teams: { set: 'mix', omit: ['blue'], extra: {} } }]);
SPECS.push(['no red', { top: {}, teams: { set: 'mix', omit: ['red'], extra: {} } }]);
const fileOf = ({ top, teams }) => {
  const file = { ...top };
  if (teams) {
    file.teams = { ...Object.fromEntries(['red', 'blue'].filter((corner) => !teams.omit.includes(corner)).map((corner) => [corner, TEAM_SETS[teams.set][corner].map((name) => clone(byName(name)))])), ...teams.extra };
  }
  return file;
};
out.mountedTeams = SPECS.map(([name, spec]) => {
  const file = fileOf(spec);
  const before = JSON.stringify(file);
  let row;
  try {
    const result = H.mountedTeams(file);
    const dump = (list) => list.map((inputs) => ('mounted' in inputs ? enc(inputs.mounted) : { u: 0 }));
    const originals = [...(file.teams?.red ?? []), ...(file.teams?.blue ?? [])];
    row = { r: { red: dump(result.red), blue: dump(result.blue), copies: [...result.red, ...result.blue].every((inputs) => !originals.includes(inputs)) } };
  } catch (error) {
    row = { threw: error.constructor.name };
  }
  // The file's own fighters are untouched.
  return { name, top: enc(spec.top), teams: spec.teams === undefined ? null : { set: spec.teams.set, omit: spec.teams.omit, extra: enc(spec.teams.extra) }, ...row, fileUntouched: JSON.stringify(file) === before };
});

writeGolden('horses-robotdogs', out);
