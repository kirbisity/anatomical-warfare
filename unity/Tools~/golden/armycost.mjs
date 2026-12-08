// Golden data for src/armycost.js as createWorld reads it (slice C9m): node unity/Tools~/golden/armycost.mjs [--check]
//   -> unity/Assets/Hacs/Sim/Tests/Golden/armycost.json
// With --check the file is made again in memory and compared byte for byte with the one on disk (run.mjs writeGolden).
//
// What the live source gives, for Content/Cost/ArmyCost.cs and the ported cases of test/armycost.test.js (Tests/ArmyCostTests.cs):
//   - `men`: a man's inputs (as the caller hands them to manCost) and, run on a clone of them, manCost's five figures, kitLevel, eraOf and
//     buyingPower: every roster entry (roster.js WARRIORS, `structuredClone(entry.inputs)` as the test's warrior() takes it, named
//     "warrior:<key>"), every body.js PRESETS entry ("preset:<key>"), every army rank's man in each of its styles as the source test makes
//     him (scenarios.js ARMIES[army].ranks[rank].make(seededRandom(3), style): "rank:<army>.<rank>.<style>"; the C# has no ARMIES, so the
//     man is data here and his cost the C#'s own), and the test's own variants of a roster man ("case:<name>").
//   - `weaponKind`: weaponKind(key) of every WEAPONS key, then of undefined, null and an unknown key.
//   - `generals`: sidegeneral.js defaultGeneralIndex(team) of teams of those men (a man of one, a pair each way, a side of several, a tie
//     within KIT_LEVEL_SLACK broken by age, one who leads, none), each named by its men.
//   - `armies`: armyCost(cast) of casts of those men.
// A man whose figures throw is recorded with `threw` (the error's class).
//
// Encoding (body.mjs's): a number is "<JS text> <bits hex>" (run.mjs f64); a string itself; true/false; null; undefined {"u":0}; an array a
// JSON array; an object {"o":{...}} in Object.keys order.

import { f64, load, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`armycost golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const C = await load('src/armycost.js');
const { WARRIORS } = await load('src/roster.js');
const { PRESETS } = await load('src/body.js');
const { WEAPONS } = await load('src/weapons.js');
const { firstDesignOf } = await load('src/outfits.js');
const { seededRandom } = await load('src/physics.js');
const { ARMIES } = await load('src/scenarios.js');
const { defaultGeneralIndex } = await load('src/sidegeneral.js');

const F64 = /^\S+ [0-9a-f]{16}$/;
function enc(x) {
  if (x === undefined) return { u: 0 };
  if (x === null) return null;
  switch (typeof x) {
    case 'number': return f64(x);
    case 'boolean': return x;
    case 'string':
      if (F64.test(x)) throw new Error(`armycost: a string that reads as a number: ${x}`);
      return x;
    case 'object':
      if (Array.isArray(x)) return x.map(enc);
      return { o: Object.fromEntries(Object.keys(x).map((key) => [key, enc(x[key])])) };
    default: throw new Error(`armycost: a ${typeof x} in a man's inputs`);
  }
}

const run = (fn) => {
  try {
    return { r: enc(fn()) };
  } catch (error) {
    return { threw: error.constructor.name };
  }
};

// ---- the men ----------------------------------------------------------------------------------------------------------------------------------
const men = [];
const byName = new Map();
function add(name, inputs) {
  if (byName.has(name)) throw new Error(`armycost: ${name} twice`);
  byName.set(name, inputs);
  const encoded = enc(inputs);
  const cost = run(() => {
    const { kit, food, wage, total, nominal } = C.manCost(structuredClone(inputs));
    return { kit, food, wage, total, nominal };
  });
  men.push({
    name,
    inputs: encoded,
    manCost: cost,
    kitLevel: run(() => C.kitLevel(structuredClone(inputs))),
    eraOf: run(() => C.eraOf(structuredClone(inputs))),
    buyingPower: run(() => C.buyingPower(structuredClone(inputs))),
  });
}
const warrior = (key) => structuredClone(WARRIORS.find((each) => each.key === key).inputs);

for (const each of WARRIORS) add(`warrior:${each.key}`, structuredClone(each.inputs));
for (const key of Object.keys(PRESETS)) add(`preset:${key}`, structuredClone(PRESETS[key]));
for (const [army, { ranks }] of Object.entries(ARMIES)) {
  for (const [rank, spec] of Object.entries(ranks)) for (const style of spec.styles) add(`rank:${army}.${rank}.${style}`, spec.make(seededRandom(3), style));
}
// The test's variants (test/armycost.test.js), made by its own expressions.
add('case:starvedFed', { ...warrior('starved'), calories: 3600 });
const dressed = (kind, set) => ({ ...warrior('footSpear'), outfit: { kind, design: set ? firstDesignOf(kind, set) : 0 } });
add('case:footSpearKnight', dressed('knight'));
add('case:footSpearMail', dressed('footman', 'mail'));
add('case:footSpearCommoner', dressed('commoner'));
add('case:plateMounted', { ...warrior('plate'), mounted: true });
add('case:ashigaruSpear3000', { ...warrior('ashigaruSpear'), calories: 3000 });
add('case:footSpear3000', { ...warrior('footSpear'), calories: 3000 });
add('case:footSpear2800', { ...warrior('footSpear'), calories: 2800 });
add('case:footSpear4300', { ...warrior('footSpear'), calories: 4300 });

// ---- weaponKind ---------------------------------------------------------------------------------------------------------------------------------
const weaponKind = Object.keys(WEAPONS).map((key) => ({ key, kind: run(() => C.weaponKind(key)) }));
weaponKind.push({ key: { u: 0 }, kind: run(() => C.weaponKind(undefined)) }, { key: null, kind: run(() => C.weaponKind(null)) }, { key: 'noSuchWeapon', kind: run(() => C.weaponKind('noSuchWeapon')) });

// ---- defaultGeneralIndex and armyCost over teams of those men ----------------------------------------------------------------------------------
const of = (name) => {
  if (!byName.has(name)) throw new Error(`armycost: no man ${name}`);
  return structuredClone(byName.get(name));
};
const TEAMS = [
  ['warrior:plate'],
  ['warrior:tosei'],
  ['warrior:murmillo'],
  ['warrior:retiarius'],
  ['warrior:plate', 'warrior:tosei'],
  ['warrior:tosei', 'warrior:plate'],
  ['warrior:murmillo', 'warrior:retiarius'],
  ['warrior:retiarius', 'warrior:murmillo'],
  ['warrior:footSpear', 'warrior:plate', 'warrior:starved', 'warrior:ashigaruSpear', 'warrior:tosei'],
  ['warrior:legionary', 'warrior:centurion', 'warrior:hanCrossbow', 'warrior:greenStandard'],
  ['case:footSpearKnight', 'case:footSpearMail', 'case:footSpearCommoner', 'case:plateMounted'],
  ['rank:legion.legionary.legionary', 'rank:lords.knight.longsword', 'warrior:footSpear'],
];
// Each team's men by name, with the change the team makes to one (`age`: `{ ...man, age }`; `leads`: `{ ...man, leads: true }`).
const manOf = ({ name, age, leads }) => ({ ...of(name), ...(age !== undefined ? { age } : {}), ...(leads ? { leads: true } : {}) });
const team = (members) => ({ men: members, kitLevels: members.map((man) => enc(C.kitLevel(manOf(man)))), index: defaultGeneralIndex(members.map(manOf)) });
const generals = TEAMS.map((names) => team(names.map((name) => ({ name }))));
// A tie within KIT_LEVEL_SLACK: the same man three times, the eldest the second; then one who leads, last; then no one.
generals.push(team([{ name: 'warrior:footSpear', age: 30 }, { name: 'warrior:footSpear', age: 44 }, { name: 'warrior:footSpear', age: 44 }]));
generals.push(team([{ name: 'warrior:plate' }, { name: 'warrior:tosei' }, { name: 'warrior:starved', leads: true }]));
generals.push(team([]));

const CASTS = [[], ['warrior:legionary', 'warrior:centurion'], ['warrior:plate', 'warrior:tosei', 'warrior:murmillo', 'warrior:retiarius'], TEAMS[8]];
const armies = CASTS.map((names) => ({ cast: names, armyCost: run(() => C.armyCost(names.map(of))) }));

writeGolden('armycost', { men, weaponKind, generals, armies });
if (!process.argv.includes('--check')) console.log(`armycost.json: ${men.length} men (${men.filter((m) => m.manCost.threw).length} threw), ${weaponKind.length} weapon kinds, ${generals.length} teams, ${armies.length} casts`);
