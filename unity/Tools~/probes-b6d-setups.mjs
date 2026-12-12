// Random armies, the unit editor and the custom battle as the JS makes them (slice B6d): node unity/Tools~/probes-b6d-setups.mjs [--check]
//   -> unity/Assets/Hacs/Sim/Tests/Probes~/b6d-setups/setups.json
// - armies: eight random armies (randomarmy.js randomArmy: each a faction and its options) at seeds 1 to 8 on the open field (45 x 30 m), red
//   at the odd seeds and blue at the even: each man as deepEqual weighs him (his own keys in order, a key holding undefined as `undefined`;
//   JsPlain in the C#), the places, lead, units, grades, era and core, and the general's first three guards (guardRetainer); a roll the JS
//   throws on is its message.
// - pyramidArmies: Kirbisity's Order (ARMIES.optimal, the one army with a `pyramid`: randomarmy.js pyramidArmy) rolled as `armies` are, four
//   ways at seeds 1 to 4 (kept apart from the eight: the C# cannot make its men until BodyInputs holds `doctrine`, needs/b6d.md).
// - shares: gradeShares at five tiers over six sets of grades present; pyramids: pyramidCounts of ARMIES.optimal.pyramid over a fixed price
//   list, by men and by budget.
// - themes: armythemes.js factionThemes over every ordered pair of factions (POLITY_KEYS), each old key against the first faction both
//   ways, sides of several factions (a faction and its next two) and a side with none or one no theme knows: `red|blue` (a side's factions
//   joined by '+') to the themes.
// - drawn: muster.js drawUp of each side of every level with a cast (its own cast at seed 7, as probes-b6c-setups.mjs) and of the first
//   custom battle's two sides (custombattle.js firstBattle, customLevel), in the level's own order ('level') and each of MUSTER.formations'
//   shapes, riders and all: the places (-0 as -0), or the message the JS throws.
// - women: unitedit.js applyUnitEdit's `women` over twelve legionaries, three unit keys at seven shares (two landing on a half: Math.round's
//   x.5): the indices made women.
// SetupsRollTests (Tests/Content) makes the same through the C# port and compares each by value (the drawn places: MusterLevelOrderTests).
// `--check` writes nothing and exits 1 where the committed file differs.

import { join } from 'node:path';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { load, root } from './golden/run.mjs';

const RA = await load('src/randomarmy.js');
const { factionThemes } = await load('src/armythemes.js');
const { FACTION_ALIASES, POLITY_KEYS } = await load('src/factions.js');
const { ARMIES, battleOf, SCENARIOS } = await load('src/scenarios.js');
const { seededRandom } = await load('src/physics.js');
const { drawUp, MUSTER } = await load('src/muster.js');
const { customLevel, customUnitsOf, firstBattle } = await load('src/custombattle.js');
const { applyUnitEdit } = await load('src/unitedit.js');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b6d-setups', 'setups.json');

/** A value as deepEqual weighs it: own keys in order, undefined written, numbers as String writes them (-0 as -0). */
export const plain = (v) => {
  if (v === undefined) return 'undefined';
  if (v === null) return 'null';
  if (typeof v === 'string') return `"${v.replace(/\\/g, '\\\\').replace(/"/g, '\\"')}"`;
  if (typeof v === 'number') return Object.is(v, -0) ? '-0' : String(v);
  if (typeof v === 'boolean') return String(v);
  if (Array.isArray(v) || ArrayBuffer.isView(v)) return `[${[...v].map(plain).join(',')}]`;
  return `{${Object.keys(v).map((key) => `${key}:${plain(v[key])}`).join(',')}}`;
};

const FIELD = { halfX: 45, halfZ: 30 };
/** The eight armies: each path of the roll once at least (a rolled period and core, the alt general, a period and core asked, all horse, a
 * faction of fighters, a budget, an entry of one rank, plate as the core, an old key, a front of its own). */
export const ROLLS = {
  england: ['england', { men: 30, tier: 0.5 }],
  japanese: ['japanese', { men: 24, tier: 1 }],
  lateMing: ['chinese', { men: 40, tier: 0.8, era: 'lateMing', core: 'ming' }],
  huns: ['huns', { men: 20, tier: 0.3 }],
  gladiators: ['gladiators', { men: 15, tier: 0.6 }],
  jurchenBudget: ['jurchen', { budget: 600, tier: 0.5 }],
  swiss: ['swiss', { men: 12, front: 14 }],
  knightsPlate: ['knights', { men: 60, tier: 1, era: 'hundredYears', core: 'england' }],
};

/** Each roll of `rolls` at seeds 1 to `seeds`, red at the odd and blue at the even: as `armies` holds it. */
const rolled = (rolls, seeds) => {
  const made = {};
  for (const [name, [faction, options]] of Object.entries(rolls)) {
    made[name] = [];
    for (let seed = 1; seed <= seeds; seed += 1) {
      const corner = seed % 2 ? 'red' : 'blue';
      try {
        const army = RA.randomArmy(faction, { ...options, random: seededRandom(seed), mapArena: FIELD, corner });
        const guards = army.lead === null ? [] : [0, 1, 2].map((index) => plain(RA.guardRetainer(army.cast[army.lead], index)));
        made[name].push({ cast: army.cast.map(plain), places: plain(army.places), lead: army.lead, units: plain(army.units), grades: plain(army.grades), era: army.era, core: army.core, guards });
      } catch (error) {
        made[name].push({ error: String(error.message) });
      }
    }
  }
  return made;
};
const armies = rolled(ROLLS, 8);

/** Kirbisity's Order's pyramid: by men (a few and many, the top tier), by a budget, and at the default size and the lowest tier. */
export const PYRAMID_ROLLS = {
  orderFew: ['optimal', { men: 12, tier: 0.5 }],
  orderMany: ['optimal', { men: 30, tier: 1 }],
  orderBudget: ['optimal', { budget: 2000, tier: 0.5 }],
  orderDefault: ['optimal', { tier: 0 }],
};
const pyramidArmies = rolled(PYRAMID_ROLLS, 4);

// factionThemes: `red|blue`, a side's factions joined by '+' (a lone faction given as its key, as custombattle.js passes one).
const themes = {};
const themesOf = (red, blue) => {
  const key = `${[red].flat().join('+')}|${[blue].flat().join('+')}`;
  themes[key] = plain(factionThemes({ red, blue }));
};
for (const red of POLITY_KEYS) for (const blue of POLITY_KEYS) themesOf(red, blue);
for (const old of Object.keys(FACTION_ALIASES)) {
  themesOf(old, POLITY_KEYS[0]);
  themesOf(POLITY_KEYS[0], old);
  themesOf(old, old);
}
POLITY_KEYS.forEach((key, at) => {
  const next = POLITY_KEYS[(at + 1) % POLITY_KEYS.length];
  const after = POLITY_KEYS[(at + 2) % POLITY_KEYS.length];
  themesOf([key, next], [next, after]);
  themesOf([after], [key, next, key]);
});
themesOf([], POLITY_KEYS[0]);
themesOf(POLITY_KEYS[0], ['nobody', POLITY_KEYS[0]]);
themesOf(['nobody'], []);

const PRESENT = [['levy', 'line', 'elite'], ['line', 'elite'], ['levy'], ['elite'], ['levy', 'elite'], []];
const shares = [];
for (const tier of [0, 0.25, 0.5, 0.75, 1, -1, 2]) for (const present of PRESENT) shares.push({ tier, present, shares: plain(RA.gradeShares(tier, new Set(present))) });

const PRICES = { alpha: 520, beta: 300, gamma: 210, pike: 90, shot: 110, epsilon: 70, lancer: 140 };
const pyramids = [];
for (const key of Object.keys(ARMIES.optimal.pyramids)) {
  const pyramid = ARMIES.optimal.pyramids[key];
  for (const men of [1, 5, 11, 12, 20, 36, 57, 100]) pyramids.push({ key, men, budget: null, most: men, counts: plain(RA.pyramidCounts(pyramid, { men, most: men, costOf: (rank) => PRICES[rank] })) });
  for (const budget of [100, 500, 2000, 9000]) pyramids.push({ key, men: null, budget, most: 500, counts: plain(RA.pyramidCounts(pyramid, { budget, most: 500, costOf: (rank) => PRICES[rank] })) });
}

const SHAPES = ['level', ...Object.keys(MUSTER.formations)];
/** Each shape's places for a side, or the message the JS throws. */
const drawnOf = (level, corner, men) => Object.fromEntries(SHAPES.map((shape) => {
  try {
    return [shape, plain(drawUp(level, corner, men, shape))];
  } catch (error) {
    return [shape, { error: String(error.message) }];
  }
}));
const drawn = {};
for (const key of Object.keys(SCENARIOS).filter((name) => SCENARIOS[name].cast)) {
  let level;
  try {
    level = battleOf(key);
  } catch (error) {
    drawn[key] = { error: String(error.message) };
    continue;
  }
  const cast = level.cast(seededRandom(7));
  drawn[key] = Object.fromEntries(['red', 'blue'].map((corner) => [corner, drawnOf(level, corner, cast[corner])]));
}
const custom = customLevel(firstBattle());
const customCast = custom.cast();
drawn['custom:first'] = Object.fromEntries(['red', 'blue'].map((corner) => [corner, drawnOf(custom, corner, customCast[corner])]));

// The women of a unit (unitedit.js applyUnitEdit's `women`, picked by womanRank): which of twelve legionaries (custombattle.js customUnitsOf
// 'romans' 'legionary', make(0..11)) each share makes women, the unit keyed three ways.
const legionary = customUnitsOf('romans').find((unit) => unit.id === 'legionary');
const crowd = Array.from({ length: 12 }, (_, index) => legionary.make(index));
const women = [];
for (const key of ['legionary', 'west.samurai.katana', 'u']) {
  for (const share of [0.1, 0.125, 0.25, 0.375, 0.5, 0.75, 0.9]) {
    const made = applyUnitEdit(crowd, key, { women: share }, () => key);
    women.push({ key, share, women: made.map((man, index) => (man.sex === 'female' ? index : -1)).filter((index) => index >= 0) });
  }
}

const text = `${JSON.stringify({ version: 1, source: 'unity/Tools~/probes-b6d-setups.mjs: randomarmy.js randomArmy, guardRetainer, gradeShares, pyramidCounts; muster.js drawUp; unitedit.js applyUnitEdit women; armythemes.js factionThemes', field: FIELD, rolls: ROLLS, prices: PRICES, armies, pyramidRolls: PYRAMID_ROLLS, pyramidArmies, shares, pyramids, drawn, women, themes })}\n`;
if (!writeGeneratedFile(out, text, { generator: 'probes-b6d-setups.mjs', label: 'Tests/Probes~/b6d-setups/setups.json' })) process.exit(1);
console.log(`probes-b6d-setups${CHECK ? ' --check' : ''}: setups.json ${CHECK ? 'up to date' : 'written'} (${Object.keys(armies).length} armies x 8 seeds, ${Object.keys(drawn).length} levels drawn up)`);
