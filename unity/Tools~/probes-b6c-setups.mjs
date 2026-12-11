// The muster and the armies' ranks as the JS makes them (slice B6c): node unity/Tools~/probes-b6c-setups.mjs [--check]
//   -> unity/Assets/Hacs/Sim/Tests/Probes~/b6c-setups/setups.json
// - makes: every rank of scenarios.js ARMIES in each of its styles, `make(seededRandom(seed), style)` at seeds 1 and 2, each man written as
//   deepEqual weighs him (his own keys in order, a key holding undefined as `undefined`; JsPlain in the C#).
// - battles: every level with a cast (the muster test's BATTLES), each side: its zone, its units (id, faction, label, mounted, shoots), its
//   own cast at seed 7 counted by unit, its army discipline, each of MUSTER.formations' drawUp places (null for a side with riders: their
//   places are formation.js placeWings', not ported), the level mustered with that side placed by the line (its formation, JSON), and
//   two boxes filled (boxFill) with its first unit and its first rider unit.
// SetupsTests (Tests/Content) makes the same through the C# port and compares each by value. `--check` writes nothing and exits 1 where the
// committed file differs.

import { join } from 'node:path';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { load, root } from './golden/run.mjs';

const { ARMIES, battleOf, SCENARIOS } = await load('src/scenarios.js');
const { armyDiscipline, boxFill, countUnits, drawUp, MUSTER, musterLevel, unitsOf, zoneOf } = await load('src/muster.js');
const { seededRandom } = await load('src/physics.js');
const { isMounted } = await load('src/horses.js');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b6c-setups', 'setups.json');

/** A value as deepEqual weighs it: own keys in order, undefined written, numbers as String writes them. */
const plain = (v) => {
  if (v === undefined) return 'undefined';
  if (v === null) return 'null';
  if (typeof v === 'string') return `"${v.replace(/\\/g, '\\\\').replace(/"/g, '\\"')}"`;
  if (typeof v === 'boolean' || typeof v === 'number') return String(v);
  if (Array.isArray(v) || ArrayBuffer.isView(v)) return `[${[...v].map(plain).join(',')}]`;
  return `{${Object.keys(v).map((key) => `${key}:${plain(v[key])}`).join(',')}}`;
};

const makes = {};
for (const [army, { ranks }] of Object.entries(ARMIES)) {
  for (const [rank, spec] of Object.entries(ranks)) {
    for (const style of spec.styles) makes[`${army}.${rank}.${style}`] = [1, 2].map((seed) => plain(spec.make(seededRandom(seed), style)));
  }
}

const SHAPES = Object.keys(MUSTER.formations);
const battles = {};
for (const key of Object.keys(SCENARIOS).filter((name) => SCENARIOS[name].cast)) {
  const level = battleOf(key);
  const cast = level.cast(seededRandom(7));
  const sides = {};
  for (const corner of ['red', 'blue']) {
    const units = unitsOf(level, corner);
    const men = cast[corner];
    const riders = men.some(isMounted);
    const drawn = Object.fromEntries(SHAPES.map((shape) => [shape, riders ? null : drawUp(level, corner, men, shape)]));
    const zone = zoneOf(level, corner);
    const box = (unit) => (unit ? boxFill(level, corner, [zone.x[0], zone.z[0]], [zone.x[0] + 6, zone.z[0] + 9], unit, { red: 3, blue: 5 }) : null);
    sides[corner] = {
      zone,
      units: units.map((unit) => ({ id: unit.id, faction: unit.faction, label: unit.label, mounted: unit.mounted, shoots: unit.shoots })),
      counts: plain(countUnits(units, men)),
      discipline: armyDiscipline(level, corner, men),
      drawn,
      mustered: riders ? null : JSON.stringify(musterLevel(level, { cast, places: { [corner]: drawn.line } }).formation),
      boxFoot: box(units.find((unit) => !unit.mounted)),
      boxRider: box(units.find((unit) => unit.mounted)),
    };
  }
  battles[key] = { kept: JSON.stringify(musterLevel(level, { cast, places: {} }).formation), sides };
}

const text = `${JSON.stringify({ version: 1, source: 'unity/Tools~/probes-b6c-setups.mjs: scenarios.js ARMIES ranks make, muster.js', makes, battles })}\n`;
if (!writeGeneratedFile(out, text, { generator: 'probes-b6c-setups.mjs', label: 'Tests/Probes~/b6c-setups/setups.json' })) process.exit(1);
console.log(`probes-b6c-setups${CHECK ? ' --check' : ''}: setups.json ${CHECK ? 'up to date' : 'written'} (${Object.keys(makes).length} units made, ${Object.keys(battles).length} battles)`);
