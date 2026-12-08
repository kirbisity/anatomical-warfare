// Golden data for slice C9a (content goes vertical: the two flagship duels' setups):
//   node unity/Tools~/golden/flagship-setups.mjs [--check]  -> unity/Assets/Hacs/Sim/Tests/Golden/flagship-setups.json
// With --check the file is made again in memory and compared byte for byte with the one on disk (genfile.mjs; line endings aside).
//
// What the duels reach, from the live source:
//   - `warriors`: the roster entries the duels name (src/roster.js WARRIORS: warrior() and unitNamed over body.js PRESETS), in WARRIORS'
//     order: key, title, inputs; and whether the inputs share any object with PRESETS (structuredClone: they must not).
//   - `setups`: tools/livesim.mjs NAMED's two setups (its lines 53-74, the same expressions: tools/simcases.js WARRIOR, structuredClone), each
//     with the level createSim fights (src/sim.js simLevel), what createSim hands createWorld (sim.js:78-80's own expressions on the live
//     level and PLACE_ARENAS: the floor as a reference to its table entry, and its values), and the world the live createSim makes: its
//     place, largeBattle, simQuality, rules, its floor's size and whether its floor is the table's object, its men's corners and names, and
//     its keys in Object.keys order (A5a-null-2: createSim adds largeBattle and simQuality last, sim.js:88, :91).
//
// Encoding: a number is {"n":"<JS text> <bits hex>"} (run.mjs f64); a string itself; true/false; null; undefined {"u":0}; an array a JSON
// array; an object {"o":{...}} in Object.keys order; an object handed out by reference {"=":"<table path>"}.

import { join } from 'node:path';
import { CHECK, writeGeneratedFile } from '../genfile.mjs';
import { f64, load, root } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`flagship-setups golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const B = await load('src/body.js');
const { WARRIORS } = await load('src/roster.js');
const { WARRIOR } = await load('tools/simcases.js');
const { PLACE_ARENAS } = await load('src/props/arenasize.js');
const { createSim, simLevel } = await load('src/sim.js');

const isPlain = (v) => v !== null && typeof v === 'object' && !Array.isArray(v);
function enc(value) {
  if (value === undefined) return { u: 0 };
  if (value === null || typeof value === 'string' || typeof value === 'boolean') return value;
  if (typeof value === 'number') return { n: f64(value) };
  if (Array.isArray(value)) return value.map(enc);
  if (isPlain(value)) return { o: Object.fromEntries(Object.keys(value).map((key) => [key, enc(value[key])])) };
  throw new Error(`flagship-setups: ${typeof value} is not setup data`);
}

/** Every object and array reachable from a value. */
function reachable(value, into = new Set()) {
  if (value === null || typeof value !== 'object' || into.has(value)) return into;
  into.add(value);
  for (const key of Object.keys(value)) reachable(value[key], into);
  return into;
}
const inPresets = reachable(B.PRESETS);
const sharesWith = (value, pool) => [...reachable(value)].some((object) => pool.has(object));

// ---- the roster entries the duels name -----------------------------------------------------------------------------------------------
const DUEL_KEYS = ['plate', 'tosei', 'murmillo', 'retiarius'];
const warriors = WARRIORS.filter((entry) => DUEL_KEYS.includes(entry.key)).map((entry) => ({
  key: entry.key,
  title: entry.title,
  inputs: enc(entry.inputs),
  sharesWithPresets: sharesWith(entry.inputs, inPresets),
}));
if (warriors.map((w) => w.key).join() !== DUEL_KEYS.join()) throw new Error('flagship-setups: WARRIORS lists the duels\' units in another order');

// ---- the two named setups (tools/livesim.mjs:53-74 NAMED, seed as given: none) -------------------------------------------------------
const NAMED = {
  'duel-sengoku': (seed) => ({
    mode: 'sandbox', scenario: null, muster: null,
    entries: [{ inputs: structuredClone(WARRIOR.get('plate')), corner: 'red' }, { inputs: structuredClone(WARRIOR.get('tosei')), corner: 'blue' }],
    seed: seed ?? 7, place: 'sengoku', general: null, battleMode: false, simQuality: 'high',
  }),
  'duel-colosseum': (seed) => ({
    mode: 'sandbox', scenario: null, muster: null,
    entries: [{ inputs: structuredClone(WARRIOR.get('murmillo')), corner: 'red' }, { inputs: structuredClone(WARRIOR.get('retiarius')), corner: 'blue' }],
    seed: seed ?? 152, place: 'colosseum', general: null, battleMode: false, simQuality: 'high',
  }),
};
const placeRef = (arena) => {
  const key = Object.keys(PLACE_ARENAS).find((place) => PLACE_ARENAS[place] === arena);
  return key === undefined ? enc(arena) : { '=': `PLACE_ARENAS.${key}` };
};
const inRoster = reachable(WARRIORS);

const setups = Object.entries(NAMED).map(([fight, make]) => {
  const setup = make(undefined);
  const level = simLevel(setup);
  // sim.js:78-80, the same expressions on the live level and table.
  const arena = level?.arena ?? PLACE_ARENAS[setup.place];
  const rules = level?.rules ?? (setup.posts ? { noStandards: true } : undefined);
  const call = { seed: setup.seed, arena, rules, formation: level?.formation, place: setup.place, climate: level?.climate, general: setup.general ?? null };
  const world = createSim(make(undefined));
  return {
    fight,
    setup: enc({ ...setup, entries: setup.entries.map((entry) => ({ inputs: entry.inputs, corner: entry.corner })) }),
    entriesShareWithRoster: setup.entries.some((entry) => sharesWith(entry.inputs, inRoster)),
    entriesShareWithPresets: setup.entries.some((entry) => sharesWith(entry.inputs, inPresets)),
    level: enc(level),
    call: { ...Object.fromEntries(Object.entries(call).map(([key, value]) => [key, key === 'arena' ? placeRef(value) : enc(value)])), arenaValue: enc(arena), keys: Object.keys(call) },
    world: {
      place: world.place,
      largeBattle: world.largeBattle,
      simQuality: world.simQuality,
      rules: enc(world.rules),
      arenaHalf: [enc(world.arena.halfX), enc(world.arena.halfZ)],
      arenaIsTheTables: world.arena === arena,
      men: world.fighters.map((fighter) => ({ corner: fighter.corner, name: fighter.body?.inputs?.name ?? null })),
      keys: Object.keys(world),
    },
  };
});

const out = { warriors, setups };
const file = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Golden', 'flagship-setups.json');
const text = `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/flagship-setups.mjs', tables: out }, null, 2)}\n`;
const fresh = writeGeneratedFile(file, text, { generator: 'golden/flagship-setups.mjs', label: 'flagship-setups.json' });
if (CHECK) {
  if (!fresh) {
    console.log('flagship-setups.json: OUT OF DATE (rerun without --check)');
    process.exit(1);
  }
  console.log('flagship-setups.json: up to date');
} else {
  console.log(`flagship-setups.json: ${warriors.length} warriors, ${setups.length} setups`);
}
