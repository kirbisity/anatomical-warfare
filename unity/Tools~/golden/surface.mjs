// Golden data for slice SURF: src/audio/surface.js surfaceUnder and surfaceAt, and its module-private partTop, partStyles and floorPart:
//   node unity/Tools~/golden/surface.mjs           -> unity/Assets/Hacs/Sim/Tests/Golden/surface.json
//   node unity/Tools~/golden/surface.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// No world record: every world is made here by the source's own maker, and what the lookup reads of it is written as plain data (the C# test
// builds its World from that), so nothing here is a snapshot (outside A4's re-recording).
// - places: each place of the pack with an arena (props/arenasize.js PLACE_ARENAS), its bout's world as sim.js createSim makes it (two
//   boxers, seed 1; physics.js createWorld lays a place's lie of the land into its works: arenaOnItsGround).
// - works: each kind of field work, in the worlds that have it: the scenario levels with works or a terrain (scenarios.js scenarioWorld,
//   seed 1: Agincourt's mud, woods and stakes, Cerignola's and Qi Jiguang's ditches, Pavia's hedges, Nagashino's fence and stream,
//   Byeokjegwan's paddy, Rhodes' and Malta's breaches, Pyongyang's terrain), every story battle (story/battles, as the census corpus makes
//   them: storyNorthLife, storyBattleWorld: ramparts, ladders, screens, mud, the lie of the land), the Last Gate (lastgate.js createLastGate:
//   its puddles, ellipses), and the two FireGuns fights whose phases read the lookup (probe/mechanisms.mjs's mech-cannon world, the
//   corpus' flame:douse: a floor with no place).
//   For each world: a grid over its floor and past it, seeded points, and points on and about each soft place's edges and across each
//   ditch's box; at two heights (a foot and a pelvis less 0.9, as flame.js asks: the flat lookup reads no height). Each row: surfaceUnder's
//   surface and depth, surfaceAt, and the return it reached (by the source's own conditions in its order, surface.js:105-126).
// - floors: each level-mode stage (levelmode/stages.js STAGES, as the corpus makes them: createLevelWorld), its terrain as made, with every
//   section awake, then with every gate and ladder in its other state (stage.js setMechanism; a stage with none, not), and the terrain as
//   made read with every section awake (partStyles' "no styles" where the sections woken add solids): the stage's sections (each solid's
//   spec as createTerrain reads it, and its style), the run's active sections and mechanisms, partStyles by part, partTop of each floor
//   part at seven u's, and at each part's middle (heights a hand either side of a stride below its top, and above it) and on a grid at
//   five heights: floorPart's index and the stage branch's dry floor, `STYLE_SURFACE[partStyles(world).get(part)] ?? 'stone'`, and the
//   return the source's own surfaceUnder reaches there (water, with its depth, or the floor, checked to be that dry floor; the C# throws
//   for a stage until IStage brings levelmode/water.js).
//
// Every number is f64 "<JS text> <bits hex>" (run.mjs); null is null; strings are themselves.

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { writeGeneratedFile } from '../genfile.mjs';
import { f64, load, root } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`surface golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const SURFACE = 'src/audio/surface.js';
const { surfaceUnder, surfaceAt, PLACE_SURFACE } = await load(SURFACE);
const { softAt, reliefAt, worksOf } = await load('src/physics/fieldworks.js');
const { stageWaters, waterAt, waterDepth } = await load('src/levelmode/water.js');
const { PLACE_ARENAS } = await load('src/props/arenasize.js');
const { createSim } = await load('src/sim.js');
const { createWorld, placeFighter, seededRandom } = await load('src/physics.js');
const { PRESETS } = await load('src/body.js');
const cast = await load('src/cast.js');
const { withTanks } = await load('src/physics/flame.js');
const { scenarioWorld } = await load('src/scenarios.js');
const story = { ...(await load('src/story/battles/index.js')), ...(await load('src/story/runner.js')), ...(await load('tools/storynorth.js')) };
const { createLastGate } = await load('src/lastgate.js');
const { createLevelWorld } = await load('src/levelmode/level.js');
const { levelPreset } = await load('src/levelmode/presets.js');
const { STAGES } = await load('src/levelmode/stages.js');
const { NIGHT_CAST } = await load('src/levelmode/stages/pyongyang-night.js');
const { stageTerrain, setMechanism } = await load('src/levelmode/stage.js');

// The module's private code, from `const watersOf` to the end of floorPart, compiled alone (the module's WeakMaps are the closure's), and
// WADE_FROM: the source's text, not a copy.
const text = readFileSync(join(root, SURFACE), 'utf8').replace(/\r\n/g, '\n');
const PRIVATE = (() => {
  const start = text.indexOf('const watersOf = new WeakMap();');
  const floor = text.indexOf('function floorPart(');
  const end = text.indexOf('\n}\n', floor);
  if (start < 0 || floor < start || end < 0) throw new Error('surface.js: partTop, partStyles and floorPart are not where they were');
  return new Function(`"use strict";\n${text.slice(start, end + 2)}\nreturn { partTop, partStyles, floorPart };`)();
})();
const WADE_FROM = (() => {
  const match = /\nconst WADE_FROM = ([0-9.]+);\n/.exec(text);
  if (!match) throw new Error('surface.js: no `const WADE_FROM = <number>;`');
  return Number(match[1]);
})();

/** mulberry32: the golden's own seeded numbers in [0, 1). */
function seeded(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
const F = (xs) => xs.map(f64);

/** A plain value as golden data: numbers f64, strings and booleans themselves, null null, undefined keys left out; anything else stops. */
function plain(value, path) {
  if (value === null) return null;
  if (typeof value === 'number') return f64(value);
  if (typeof value === 'string' || typeof value === 'boolean') return value;
  if (Array.isArray(value)) return value.map((item, i) => plain(item, `${path}[${i}]`));
  if (typeof value === 'object' && Object.getPrototypeOf(value) === Object.prototype) {
    const out = {};
    for (const [key, item] of Object.entries(value)) if (item !== undefined) out[key] = plain(item, `${path}.${key}`);
    return out;
  }
  throw new Error(`${path}: ${typeof value} is not plain data`);
}

/**
 * The return of surfaceUnder a point reaches, by the source's own conditions in its order (surface.js:105-126): `stage-water`, `stage-floor`,
 * `terrain`, `soft`, `relief`, and the last return's four sources: `place` (PLACE_SURFACE), `ring`, `drop`, `earth`.
 */
function returnOf(world, x, y, z) {
  const run = world.stage;
  const terrain = world.arena?.terrain;
  if (run?.def && terrain) {
    const waters = stageWaters(run.def);
    const water = waters.length ? waterAt(waters, x, y, z) : null;
    return water && waterDepth(water) > WADE_FROM ? 'stage-water' : 'stage-floor';
  }
  if (terrain) return 'terrain';
  const arena = world.arena ?? {};
  if (arena.works && softAt(worksOf(arena), x, z)) return 'soft';
  if (arena.works && reliefAt(worksOf(arena), x, z) !== 0) return 'relief';
  if (PLACE_SURFACE[world.place] !== undefined) return 'place';
  return arena.ring ? 'ring' : arena.drop ? 'drop' : 'earth';
}

/** What surfaceUnder reads of a world on the flat: its place and its arena's halfX, halfZ, ring, drop, terrain (a count: any terrain is stone) and works. */
function flatWorld(world) {
  const a = world.arena;
  return {
    place: world.place ?? null,
    stage: Boolean(world.stage),
    arena: {
      halfX: f64(a.halfX), halfZ: f64(a.halfZ),
      ...(a.ring !== undefined ? { ring: a.ring } : {}),
      ...(a.drop ? { drop: plain(a.drop, 'arena.drop') } : {}),
      ...(a.terrain ? { terrain: a.terrain.solids.length } : {}),
      ...(a.works ? { works: plain(a.works, 'arena.works') } : {}),
    },
  };
}

const HEIGHTS = [0, 0.11];

/** The points a world on the flat is asked at: a grid over its floor and past it, seeded points, each soft place's edges, each ditch's box. */
function flatPoints(world, seed) {
  const { halfX: hx, halfZ: hz } = world.arena;
  const points = [];
  for (let i = 0; i <= 10; i += 1) for (let j = 0; j <= 6; j += 1) points.push([(-1.1 + (2.2 * i) / 10) * hx, (-1.1 + (2.2 * j) / 6) * hz]);
  const random = seeded(seed);
  for (let k = 0; k < 40; k += 1) points.push([(random() * 2 - 1) * hx * 1.05, (random() * 2 - 1) * hz * 1.05]);
  const works = world.arena.works ? worksOf(world.arena) : null;
  for (const area of works?.soft ?? []) {
    const cx = (area.x[0] + area.x[1]) / 2;
    const cz = (area.z[0] + area.z[1]) / 2;
    const edge = area.edge ?? 0.1;
    points.push([cx, cz]);
    for (const d of [-0.05, 0.01, edge / 2, edge * 1.5]) points.push([area.x[0] + d, cz], [area.x[1] - d, cz], [cx, area.z[0] + d], [cx, area.z[1] - d]);
  }
  for (const ditch of works?.ditches ?? []) {
    const [x0, x1] = ditch.box.x;
    const [z0, z1] = ditch.box.z;
    for (let k = 0; k <= 8; k += 1) points.push([x0 + ((x1 - x0) * k) / 8, (z0 + z1) / 2], [(x0 + x1) / 2, z0 + ((z1 - z0) * k) / 8]);
  }
  return points;
}

/** A world on the flat, as golden rows: per point, per height, [surface, depth, the return]; and surfaceAt checked to be surfaceUnder's surface. */
function flatEntry(name, world, seed) {
  const points = flatPoints(world, seed);
  const rows = points.map(([x, z]) => HEIGHTS.map((y) => {
    const under = surfaceUnder(world, x, y, z);
    if (surfaceAt(world, x, y, z) !== under.surface) throw new Error(`${name}: surfaceAt is not surfaceUnder's surface at ${x}, ${y}, ${z}`);
    return [under.surface ?? null, f64(under.depth), returnOf(world, x, y, z)];
  }));
  return { name, ...flatWorld(world), points: points.map(F), heights: F(HEIGHTS), rows };
}

// ---- places ------------------------------------------------------------------------------------------------------------------------------
const pair = () => [{ inputs: structuredClone(PRESETS.boxer), corner: 'red' }, { inputs: structuredClone(PRESETS.boxer), corner: 'blue' }];
const places = Object.keys(PLACE_ARENAS).map((place, n) => flatEntry(place, createSim({ entries: pair(), seed: 1, place }), 1000 + n));
// Floors with no place: a bout with none (createSim: physics.js createWorld's own floor, a ring), the character creator's preview (main.js:5495
// preview: a place's floor, the place not given), and the subway's floor so given (SUBWAY_ARENA, the one floor with a drop; no maker of the
// pack makes it without its place: the last return's `drop` is reached by this world alone).
places.push(flatEntry('(no place)', createSim({ entries: pair(), seed: 1 }), 1100));
for (const place of ['ring', 'colosseum']) places.push(flatEntry(`preview:${place}`, createWorld([{ inputs: structuredClone(PRESETS.boxer), corner: 'red' }], { seed: 3, arena: PLACE_ARENAS[place] }), 1101));
places.push(flatEntry('subway floor, no place', createWorld(pair(), { seed: 1, arena: PLACE_ARENAS.subway }), 1103));

// ---- works -------------------------------------------------------------------------------------------------------------------------------
const WORKS_SCENARIOS = ['agincourt', 'cerignola', 'pavia', 'nagashino', 'pyongyang', 'byeokjegwan', 'rhodes', 'malta', 'qiJiguang'];
const worksWorlds = [];
for (const key of WORKS_SCENARIOS) worksWorlds.push([`scenario:${key}`, () => scenarioWorld(key, 1)]);
for (const id of Object.keys(story.STORY_BATTLES)) {
  worksWorlds.push([`story:${id}`, () => {
    const battle = story.STORY_BATTLES[id];
    const life = story.storyNorthLife(battle, { rank: 'soldier', place: 'front' });
    return story.storyBattleWorld(battle.setup(life, 1), life);
  }]);
}
worksWorlds.push(['lastgate', () => createLastGate('samurai', { seed: 1 })]);
// probe/mechanisms.mjs `cannon` (test/artillery.test.js's canister): a folangji, its gunner and nine ashigaru on a floor of 80 by 24 m.
worksWorlds.push(['mech-cannon', () => {
  const random = seededRandom(4);
  const men = [{ inputs: cast.mingSoldier(random, 'dao', 'brigandine'), corner: 'red' }];
  for (let k = 0; k < 9; k += 1) men.push({ inputs: cast.sengokuWarrior(random, { tint: {} }, 'yari', 'ashigaru'), corner: 'blue' });
  return createWorld(men, { seed: 4, arena: { halfX: 40, halfZ: 12 }, artillery: [{ kind: 'folangji', at: [-12, 0], facing: [1, 0], crew: [0], load: 'canister' }] });
}]);
// probe/corpus.mjs `flame:douse` (test/flame.test.js:38-55): the flamethrower and the man he burns, on 40 by 40 m.
worksWorlds.push(['flame:douse', () => {
  const world = createWorld([
    { inputs: withTanks({ ...structuredClone(PRESETS.rifle), style: 'flamethrower' }), corner: 'red' },
    { inputs: structuredClone(PRESETS.swordShield), corner: 'blue' },
  ], { seed: 3, arena: { halfX: 20, halfZ: 20 } });
  placeFighter(world.fighters[0], -3, 0);
  placeFighter(world.fighters[1], 3, 0);
  return world;
}]);
const works = worksWorlds.map(([name, make], n) => flatEntry(name, make(), 2000 + n));

// ---- floors ------------------------------------------------------------------------------------------------------------------------------
const SPEC_KEYS = ['kind', 'at', 'size', 'yaw', 'top', 'bottom', 'from', 'to', 'steps', 'rise', 'cells', 'heights', 'id', 'style'];
/** A solid as createTerrain reads it (terrain.js compile), and its drawn style. */
const specOf = (solid, path) => plain(Object.fromEntries(SPEC_KEYS.filter((key) => solid[key] !== undefined).map((key) => [key, solid[key]])), path);

/** A stage's sections as partStyles and activeSolids read them: each section's terrain, gates and ladders (their solids by state). */
function sectionsOf(def) {
  return def.sections.map((section, s) => {
    const mechanism = (kind) => (section[kind] ?? []).map((m, k) => ({
      id: m.id,
      states: Object.fromEntries(Object.entries(m.states).map(([state, solids]) => [state, solids.map((solid, i) => specOf(solid, `sections[${s}].${kind}[${k}].states.${state}[${i}]`))])),
    }));
    return {
      id: section.id,
      ...(section.terrain ? { terrain: section.terrain.map((solid, i) => specOf(solid, `sections[${s}].terrain[${i}]`)) } : {}),
      ...(section.gates ? { gates: mechanism('gates') } : {}),
      ...(section.ladders ? { ladders: mechanism('ladders') } : {}),
    };
  });
}

const FLOOR_HEIGHTS = [-2, 0, 1.5, 4, 9];

/** One terrain of a stage world: partStyles, partTop, floorPart and the dry floor at its parts' middles and on a grid, and surfaceUnder there. */
function floorConfig(name, world, built) {
  const run = world.stage;
  const terrain = world.arena.terrain;
  const styles = PRIVATE.partStyles(world);
  const parts = terrain.solids;
  const tops = parts.map((part) => (part.shape === 'wall' || part.shape === 'ceiling' ? null : [-1.25, -1, -0.5, 0, 0.375, 1, 1.25].map((k) => f64(PRIVATE.partTop(part, k * part.hu)))));
  const asked = [];
  for (const part of parts) {
    if (part.shape === 'wall' || part.shape === 'ceiling') continue;
    const top = PRIVATE.partTop(part, 0);
    asked.push([part.cx, part.cz, [top - 0.31, top - 0.29, top + 0.5]]);
  }
  let x0 = Infinity;
  let x1 = -Infinity;
  let z0 = Infinity;
  let z1 = -Infinity;
  for (const part of parts) {
    x0 = Math.min(x0, part.cx - part.ex);
    x1 = Math.max(x1, part.cx + part.ex);
    z0 = Math.min(z0, part.cz - part.ez);
    z1 = Math.max(z1, part.cz + part.ez);
  }
  for (let i = 0; i <= 16; i += 1) for (let j = 0; j <= 16; j += 1) asked.push([x0 + ((x1 - x0) * i) / 16, z0 + ((z1 - z0) * j) / 16, FLOOR_HEIGHTS]);
  const rows = asked.map(([x, z, heights]) => [f64(x), f64(z), heights.map((y) => {
    const part = PRIVATE.floorPart(terrain, x, y, z);
    const dry = STYLE(styles.get(part)) ?? 'stone';
    const ret = returnOf(world, x, y, z);
    const under = surfaceUnder(world, x, y, z);
    if (ret === 'stage-floor' && (under.surface !== dry || under.depth !== 0)) throw new Error(`${name}: surfaceUnder's floor is not the dry floor at ${x}, ${y}, ${z}`);
    if (ret === 'stage-water' && under.surface !== 'water') throw new Error(`${name}: surfaceUnder's water is not water at ${x}, ${y}, ${z}`);
    // (On the floor the source's answer is the dry floor, checked above; in water, its depth.)
    return [f64(y), part ? parts.indexOf(part) : -1, dry, ret, ...(ret === 'stage-water' ? [f64(under.depth)] : [])];
  })]);
  return {
    name,
    built: { active: built.active, mechanisms: built.mechanisms, count: parts.length },
    active: [...run.active],
    mechanisms: { ...run.mechanisms },
    styles: parts.map((part) => (styles.has(part) ? styles.get(part) ?? null : null)),
    tops,
    rows,
  };
}

const { STYLE_SURFACE } = await load(SURFACE);
const STYLE = (style) => STYLE_SURFACE[style];

const floors = [];
for (const key of Object.keys(STAGES)) {
  const hero = key === 'pyongyangNight' ? NIGHT_CAST.father : 'forger';
  const world = createLevelWorld(STAGES[key], levelPreset(hero), { seed: STAGES[key].seed ?? 1 });
  const run = world.stage;
  const def = run.def;
  const configs = [];
  const asMade = { active: [...run.active], mechanisms: { ...run.mechanisms } };
  configs.push(floorConfig('as made', world, asMade));
  // Every section awake (setMechanism's own remaking: stageTerrain(run.def, run.active, run.mechanisms)).
  run.active = def.sections.map((section) => section.id);
  world.arena.terrain = stageTerrain(def, run.active, run.mechanisms);
  configs.push(floorConfig('every section', world, { active: [...run.active], mechanisms: { ...run.mechanisms } }));
  // Every gate and ladder in its other state (a stage with none has no such terrain).
  let turned = 0;
  for (const section of def.sections) {
    for (const mechanism of [...(section.gates ?? []), ...(section.ladders ?? [])]) {
      const other = Object.keys(mechanism.states).find((state) => state !== run.mechanisms[mechanism.id]);
      if (other !== undefined && setMechanism(world, mechanism.id, other, { force: true })) turned += 1;
    }
  }
  if (turned > 0) configs.push(floorConfig('every mechanism turned', world, { active: [...run.active], mechanisms: { ...run.mechanisms } }));
  // A terrain made for the active set as made, read with every section awake: partStyles' "no styles" (its sources outnumber the parts).
  world.arena.terrain = stageTerrain(def, asMade.active, asMade.mechanisms);
  configs.push(floorConfig('made before the active set changed', world, asMade));
  floors.push({ stage: key, sea: def.sea === undefined ? null : f64(def.sea), waters: stageWaters(def).length, sections: sectionsOf(def), configs });
}

/** JSON as run.mjs writes a golden (2-space indent), but an array of scalars on one line: the rows stay readable, the file a third the size. */
function stringify(value, indent = '') {
  if (value === null || typeof value !== 'object') return JSON.stringify(value);
  const inner = `${indent}  `;
  if (Array.isArray(value)) {
    if (value.length === 0) return '[]';
    if (value.every((item) => item === null || typeof item !== 'object')) return `[${value.map((item) => JSON.stringify(item)).join(', ')}]`;
    return `[\n${value.map((item) => inner + stringify(item, inner)).join(',\n')}\n${indent}]`;
  }
  const keys = Object.keys(value);
  if (keys.length === 0) return '{}';
  return `{\n${keys.map((key) => `${inner}${JSON.stringify(key)}: ${stringify(value[key], inner)}`).join(',\n')}\n${indent}}`;
}

const data = { version: 1, source: 'unity/Tools~/golden/surface.mjs', tables: { places, works, floors } };
const out = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Golden', 'surface.json');
const ok = writeGeneratedFile(out, `${stringify(data)}\n`, { generator: 'golden/surface.mjs', label: 'surface.json' });
const count = (entries) => {
  const by = {};
  for (const entry of entries) for (const point of entry.rows) for (const row of point) by[row[2]] = (by[row[2]] ?? 0) + 1;
  return JSON.stringify(by);
};
console.log(`surface.json: places ${places.length} (${count(places)}), works ${works.length} (${count(works)}), floors ${floors.length}; ${ok ? 'up to date' : 'DIFFERENT or missing'}`);
process.exit(ok ? 0 : 1);
