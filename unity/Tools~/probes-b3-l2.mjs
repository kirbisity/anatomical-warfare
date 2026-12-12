// Slice B3-L2's fixtures (levelmode/stage.js, water.js, the level tests' harness), from the source at 515af919, for Tests/Level:
//   - `def-<stage>.json`: a level stage's def (TESTYARD, DUNNOTTAR) as a snapshot (simsnapshot.js snapshotWorld of `{ stage: { def } }`), each
//     object written once (the stage modules share arrays between their decor and solids: the census' types hold each as one class, so the
//     copy is unshared; the data, its keys and their order are the stage's). SnapshotCodec.Load reads it into the census' Def. B3-T's tables
//     take these files' place when they merge.
//   - `extras.json`: what the tests read of the stage modules besides the defs (DN_Y, DN_RAVINE, DN_ARCH_BAR, DN_PATH, DN_FACE, DN_CESSPOOL, the
//     routes, shortcuts and branches; LEVEL_PRESETS' keys; dnPropSolid's answer for each prop) as plain JSON.
//   - `goldens.json`: the pure functions on these defs, by value (a number as "<text> <float64 bits>"): regionContains, activeSections,
//     mechanismsOf, checkStage, activeSolids and stageTerrain (with floorAt), interiorAt, the water functions, the harness's findPath, floodFill,
//     stairsOfStage and doorways; and createStageWorld with `awareness: false` (the awareness is B3-A's) stepped through updateStage,
//     setMechanism and pullLever on the quiet test yard.
//
//   node unity/Tools~/probes-b3-l2.mjs           writes unity/Assets/Hacs/Sim/Tests/Probes~/b3-l2/
//   node unity/Tools~/probes-b3-l2.mjs --check   writes into a temporary folder; exit 1 unless byte for byte the same

import { mkdtempSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'b3-l2');
const src = (path) => import(pathToFileURL(join(ROOT, 'src', path)).href);
const tool = (path) => import(pathToFileURL(join(ROOT, path)).href);

/** A number as its JS text and its float64 bits: "<text> <bits hex>". */
function bits(x) {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, x);
  return `${String(x)} ${view.getBigUint64(0).toString(16).padStart(16, '0')}`;
}
const B = (list) => list.map(bits);
/** Every object and array copied once (no sharing), keys and undefined values kept. */
const unshare = (v) => (Array.isArray(v) ? v.map(unshare) : v && typeof v === 'object' ? Object.fromEntries(Object.keys(v).map((k) => [k, unshare(v[k])])) : v);
/** Plain JSON with the numbers JSON cannot hold as strings. */
const plain = (v) => JSON.parse(JSON.stringify(v, (key, value) => (typeof value === 'number' && !Number.isFinite(value) ? String(value) : value)));

async function record(out) {
  const { snapshotWorld } = await src('simsnapshot.js');
  const { P, PRESETS } = await src('body.js');
  const { placeOnFloor } = await src('physics.js');
  const { floorAt } = await src('physics/terrain.js');
  const stage = await src('levelmode/stage.js');
  const water = await src('levelmode/water.js');
  const { LEVEL_PRESETS } = await src('levelmode/presets.js');
  const { TESTYARD } = await src('levelmode/stages/testyard.js');
  const dn = await src('levelmode/stages/dunnottar.js');
  const { DN_CESSPOOL } = await src('levelmode/stages/dunnottar-sewer.js');
  const { findPath, standable } = await tool('tools/botnav.js');
  const { stairsOfStage } = await tool('tools/stairs.js');
  const { floodFill } = await tool('test/edges.js');
  const { doorways } = await tool('test/entrances.js');
  const { DUNNOTTAR } = dn;
  mkdirSync(out, { recursive: true });
  const write = (name, value) => writeFileSync(join(out, name), `${JSON.stringify(value, null, 1)}\n`);
  for (const [name, def] of [['testyard', TESTYARD], ['dunnottar', DUNNOTTAR]]) writeFileSync(join(out, `def-${name}.json`), `${JSON.stringify(snapshotWorld({ stage: { def: unshare(def) } }))}\n`);

  // ---- extras -----------------------------------------------------------------------------------------------------------------------------
  const propSolids = DUNNOTTAR.sections.map((section) => (section.decor ?? []).map((decor) => (decor.kind === 'prop' ? (dn.dnPropSolid(decor) ? plain(dn.dnPropSolid(decor)) : null) : null)));
  write('extras.json', {
    version: 1, source: 'unity/Tools~/probes-b3-l2.mjs',
    tables: plain({
      levelPresets: Object.keys(LEVEL_PRESETS),
      DN_Y: dn.DN_Y, DN_RAVINE: dn.DN_RAVINE, DN_ARCH_BAR: dn.DN_ARCH_BAR, DN_PATH: dn.DN_PATH, DN_FACE: dn.DN_FACE, DN_CESSPOOL,
      team: dn.DN_TEAM.map((spawn) => spawn.id), route: dn.DUNNOTTAR_ROUTE, sewerRoute: dn.DUNNOTTAR_SEWER_ROUTE, shortcuts: dn.DUNNOTTAR_SHORTCUTS, branches: dn.DUNNOTTAR_BRANCHES, propSolids,
    }),
  });

  // ---- goldens ----------------------------------------------------------------------------------------------------------------------------
  const QUIET = (() => {
    const s = structuredClone(TESTYARD);
    s.sections = s.sections.filter((section) => section.id !== 'vault');
    for (const section of s.sections) section.portals = section.portals.filter((portal) => portal.to !== 'vault');
    s.sections[0].spawns = [];
    s.sections[0].ladders = [];
    s.aware = { ...s.aware, chase: false };
    return s;
  })();
  const stages = { testyard: TESTYARD, dunnottar: DUNNOTTAR };
  const g = {};
  // A grid of points over each stage's extent, at the heights of its floors.
  const extent = (s) => {
    let x0 = Infinity, x1 = -Infinity, z0 = Infinity, z1 = -Infinity;
    for (const section of s.sections) for (const entry of [section.bounds].flat()) { x0 = Math.min(x0, entry.at[0] - entry.size[0] / 2); x1 = Math.max(x1, entry.at[0] + entry.size[0] / 2); z0 = Math.min(z0, entry.at[1] - entry.size[1] / 2); z1 = Math.max(z1, entry.at[1] + entry.size[1] / 2); }
    return [x0 - 2, x1 + 2, z0 - 2, z1 + 2];
  };
  const heights = { testyard: [0, 0.9, 3.2, -2.5], dunnottar: [...dn.DN_LEVELS.map((y) => y + 0.9), 15] };
  g.active = {};
  g.regions = {};
  g.interior = {};
  g.floors = {};
  for (const [name, s] of Object.entries(stages)) {
    const [x0, x1, z0, z1] = extent(s);
    const step = name === 'dunnottar' ? 4.7 : 1.9;
    const rows = [];
    for (let x = x0; x <= x1; x += step) for (let z = z0; z <= z1; z += step) {
      rows.push([bits(x), bits(z), stage.activeSections(s, [x, z]), ...heights[name].map((y) => stage.activeSections(s, [x, y, z]))]);
    }
    g.active[name] = { heights: B(heights[name]), rows };
    // regionContains on every section's bounds and every portal's area, at each point (as a bit string per region).
    const regions = s.sections.flatMap((section) => [section.bounds, ...(section.portals ?? []).map((portal) => portal.area)]);
    g.regions[name] = rows.map(([xb, zb]) => {
      const x = Number(xb.split(' ')[0]); const z = Number(zb.split(' ')[0]);
      return [(r) => stage.regionContains(r, x, z), ...heights[name].map((y) => (r) => stage.regionContains(r, x, z, y))].map((test) => regions.map((r) => (test(r) ? '1' : '0')).join(''));
    });
    // (The rooms' specs are shared objects in the module (one spec for several rooms), and the recorded def is unshared: the label is the first
    // room holding the same object, and `interiorGroups` says, for each room and each section's interior, which room that is (-1: none).)
    if (name === 'dunnottar') {
      const rooms = s.interiors ?? [];
      g.interiorGroups = { rooms: rooms.map((room) => rooms.findIndex((entry) => entry.spec === room.spec)), sections: s.sections.map((section) => (section.interior ? rooms.findIndex((entry) => entry.spec === section.interior) : null)) };
    }
    if (name === 'dunnottar') g.interior[name] = rows.map(([xb, zb]) => heights[name].map((y) => { const spec = stage.interiorAt(s, Number(xb.split(' ')[0]), y, Number(zb.split(' ')[0])); if (!spec) return null; const room = (s.interiors ?? []).findIndex((entry) => entry.spec === spec); return room >= 0 ? `room ${room}` : `section ${s.sections.find((section) => section.interior === spec).id}`; }));
    // The terrains: every section awake in the start states and with every mechanism turned; the solids' count and the floor at the grid.
    const mechanisms = stage.mechanismsOf(s);
    const configs = [['start', Object.fromEntries(mechanisms.map((m) => [m.id, m.state]))], ['turned', Object.fromEntries(mechanisms.map((m) => [m.id, Object.keys(m.states).find((state) => state !== m.state) ?? m.state]))]];
    g.floors[name] = configs.map(([label, states]) => {
      const solids = stage.activeSolids(s, s.sections.map((section) => section.id), states);
      const terrain = stage.stageTerrain(s, s.sections.map((section) => section.id), states);
      return { label, states, solids: solids.length, parts: terrain.solids.length, sea: bits(terrain.sea), floors: rows.map(([xb, zb]) => heights[name].map((y) => bits(floorAt(terrain, Number(xb.split(' ')[0]), Number(zb.split(' ')[0]), y)))) };
    });
  }
  g.mechanisms = Object.fromEntries(Object.entries({ ...stages, quiet: QUIET }).map(([name, s]) => [name, stage.mechanismsOf(s).map((m) => [m.id, m.section, m.state, Object.keys(m.states), m.heldBy ?? null])]));
  // checkStage: the sound stages, and the test's broken yard (stage.test.js:48) and some more of the same kind.
  const broken = [];
  const breakers = [
    (s) => { s.sections[1].id = 'yard'; s.sections[0].portals[0].to = 'cellar'; s.sections[0].levers[0].target = 'drawbridge'; s.sections[1].spawns[0].role = 'king'; s.sections[1].spawns[1].preset = 'nobody'; s.sections[1].spawns[2].post = [1, 2]; s.start.section = 'moat'; },
    (s) => { s.sections[0].ladders[0].state = 'sideways'; s.sections[1].spawns[0].id = s.sections[1].spawns[1].id; delete s.sections[2].bounds; },
    (s) => { s.sections[0].gates.push({ ...s.sections[0].gates[0] }); s.sections[1].spawns[3].preset = 'knight'; s.sections[1].spawns[4].post = undefined; },
  ];
  for (const brk of breakers) { const s = structuredClone(TESTYARD); brk(s); broken.push(stage.checkStage(s)); }
  g.check = { testyard: stage.checkStage(TESTYARD), quiet: stage.checkStage(QUIET), dunnottar: stage.checkStage(DUNNOTTAR), broken };
  // stage.test.js:62 regions, made in code (a turned rectangle, a polygon, heights, a union): a grid.
  const made = [{ at: [0, 0], size: [4, 2], yaw: Math.PI / 2 }, { polygon: [[0, 0], [10, 0], [0, 10]] }, { at: [0, 0], size: [10, 10], y: [-4, 1] }, { at: [1, -2], size: [6, 3], yaw: 0.7, y: [0, 2] }, { polygon: [[-3, -3], [4, -1], [6, 5], [0, 7], [-4, 2]], y: [-1, 1] }];
  g.made = { regions: plain(made), rows: [] };
  for (let x = -6; x <= 11; x += 0.7) for (let z = -6; z <= 11; z += 0.7) g.made.rows.push([bits(x), bits(z), made.map((r) => (stage.regionContains(r, x, z) ? '1' : '0')).join(''), made.map((r) => (stage.regionContains(r, x, z, 0.5) ? '1' : '0')).join(''), made.map((r) => (stage.regionContains(r, x, z, 3) ? '1' : '0')).join(''), stage.regionContains(made.slice(0, 2), x, z) ? 1 : 0]);

  // ---- water ------------------------------------------------------------------------------------------------------------------------------
  const waters = water.stageWaters(DUNNOTTAR);
  g.waters = { list: plain(waters.map((w) => ({ id: w.id, section: w.section, keys: Object.keys(w), depth: bits(water.waterDepth(w)), stench: bits(water.waterStench(w)), viscosity: bits(water.waterViscosity(w)) }))), at: [] };
  for (const w of waters) {
    for (let k = 0; k < 40; k += 1) {
      const a = (k * 2.399) % (Math.PI * 2);
      const r = (k / 40) * Math.max(w.size[0], w.size[1]) * 0.8;
      const x = w.at[0] + Math.cos(a) * r; const z = w.at[2] + Math.sin(a) * r;
      for (const y of [w.bed - 0.4, w.bed - 0.1, w.at[1] - 0.2, w.at[1] + 0.05, w.at[1] + 0.07, w.at[1] + 1.6]) g.waters.at.push([bits(x), bits(y), bits(z), water.waterAt(waters, x, y, z)?.id ?? null, bits(water.stenchAt(waters, x, y, z)), water.waterContains(w, x, z) ? 1 : 0]);
    }
  }
  // Ripples: a pool filled past its size and aged; rings over time.
  const pool = water.newRipples(5);
  const added = [];
  for (let k = 0; k < 9; k += 1) added.push(water.addRipple(pool, { x: k, z: -k, born: (k * 7) % 5 + k * 0.1, amp: 0.3 + k * 0.05, water: 'w' }));
  g.ripples = { pool: pool.list.map((r) => [r.x, bits(r.born)]), aged: water.ageRipples({ list: [...pool.list], max: 5 }, 4.5).list.map((r) => r.x), rings: [] };
  for (const t of [-1, 0, 0.3, 1.2, 2.5, 2.6, 3]) for (const config of [water.WATER, water.BATTLE_WATER]) { const ring = water.rippleRing({ x: 0, z: 0, born: 0, amp: 0.8, water: null }, t, config); g.ripples.rings.push(ring ? [bits(ring.radius), bits(ring.strength)] : null); }
  // waterSources: two men walking, running and dropping into the cesspool's water, frame by frame.
  const sludge = waters.find((w) => w.murk === 'sludge') ?? waters[0];
  const memory = new Map();
  g.sources = { water: sludge.id, frames: [] };
  for (let f = 0; f < 90; f += 1) {
    const time = f / 30 + (f === 40 ? 0.5 : 0);
    const cx = sludge.at[0]; const cz = sludge.at[2]; const top = sludge.at[1];
    const men = [
      { id: 1, hips: [cx - 1 + f * 0.03, top + 0.6, cz], feet: [[cx - 1 + f * 0.03 + Math.sin(f) * 0.2, top - 0.3 + (f % 6 < 3 ? 0.2 : 0), cz - 0.1], [cx - 1 + f * 0.03 - Math.sin(f) * 0.2, top - 0.3, cz + 0.1]] },
      { id: 2, hips: [cx + 0.5, top + (f < 20 ? 3 - f * 0.12 : 0.5), cz + 0.5 - f * 0.1], feet: [[cx + 0.5, top + (f < 20 ? 2.2 - f * 0.12 : -0.2), cz + 0.4 - f * 0.1], [cx + 0.6, top + (f < 20 ? 2.2 - f * 0.12 : -0.2), cz + 0.6 - f * 0.1]] },
    ];
    for (const config of [water.WATER]) {
      const made2 = water.waterSources(waters, men, memory, time, config);
      g.sources.frames.push({ time: bits(time), men: men.map((m) => ({ hips: B(m.hips), feet: m.feet.map(B) })), ripples: made2.ripples.map((r) => [bits(r.x), bits(r.z), bits(r.born), bits(r.amp), r.water]), splashes: made2.splashes.map((s) => [B(s.at), s.count, bits(s.speed), s.water]) });
    }
  }

  // ---- the harness ------------------------------------------------------------------------------------------------------------------------
  const startStates = Object.fromEntries(stage.mechanismsOf(DUNNOTTAR).map((m) => [m.id, m.state]));
  const dnTerrain = stage.stageTerrain(DUNNOTTAR, DUNNOTTAR.sections.map((section) => section.id), startStates);
  const path = (p) => (p ? p.map(([x, z, y]) => [bits(x), bits(z), bits(y)]) : null);
  const Y = dn.DN_Y;
  g.paths = [
    ['mouth to door', { x: 17, z: 4.4, y: Y.quad }, [5.7, -1.4], { reach: 60, maxNodes: 200000 }],
    ['bands', { x: 20, z: 3.6, y: Y.quad }, [20, -3.2], { reach: 60, maxNodes: 200000 }],
    ['alley', { x: 15, z: -8, y: Y.quad }, [15, -30], { reach: 40, maxNodes: 100000 }],
    ['shelf across', { x: -44, z: 44.4, y: Y.gorge }, [-44, 53.4], { reach: 40, maxNodes: 100000 }],
    ['to the stair head', { x: -58, z: 40, y: Y.gorge }, [-28.2, 57.6], { reach: 50, maxNodes: 100000 }],
  ].map(([label, from, to, options]) => ({ label, from: plain(from), to, options, path: path(findPath(dnTerrain, from, to, options)) }));
  g.standable = [];
  for (const [x, z, y, r] of [[20, 0.8, Y.quad, 0.45], [25, -28, Y.quad, 0.45], [-44, 48.8, Y.gorge, 0.45], [10, 10, Y.quad, 0.3], [-58, 40, Y.gorge, 0.3], [6.6, -26.3, 6, 0.5]]) g.standable.push([x, z, y, r, standable(dnTerrain, x, z, y, r)]);
  g.flood = {};
  for (const [label, s, states] of [['testyard', TESTYARD, Object.fromEntries(stage.mechanismsOf(TESTYARD).map((m) => [m.id, m.state]))], ['dunnottar', DUNNOTTAR, startStates]]) {
    const terrain = stage.stageTerrain(s, s.sections.map((section) => section.id), states);
    const flood = floodFill(terrain, s.start.at);
    g.flood[label] = { standing: flood.standing, truncated: flood.truncated, edges: flood.edges.map((e) => [bits(e.at[0]), bits(e.at[1]), bits(e.floor), e.toward]) };
  }
  g.stairs = Object.fromEntries(Object.entries(stages).map(([name, s]) => [name, stairsOfStage(s).map((st) => ({ name: st.name, section: st.section, route: st.route.map(B), floor: bits(st.floor), top: bits(st.top), steps: st.steps, rise: bits(st.rise), winding: st.winding ?? false }))]));
  g.doorways = doorways(DUNNOTTAR).map((d) => [d.label, d.section, d.face, B(d.centre), B(d.half), B(d.y)]);

  // ---- a stage world with no awareness: createStageWorld, updateStage, the mechanisms -------------------------------------------------------
  const world = stage.createStageWorld(QUIET, structuredClone(PRESETS.ronin), { seed: 3, awareness: false });
  const facts = (w) => ({
    time: bits(w.time), active: [...w.stage.active], awake: w.awake ?? null, solidKey: w.stage.solidKey ?? null, mechanisms: { ...w.stage.mechanisms }, parts: w.arena.terrain.solids.length,
    dormant: w.fighters.map((f) => (f.dormant ? 1 : 0)).join(''), sections: w.fighters.map((f) => f.spawn?.section ?? null),
    events: w.events.filter((e) => e.kind === 'mechanism').map((e) => `${e.mechanism} ${e.state}`),
  });
  g.world = {
    corners: world.fighters.map((f) => f.corner), spawns: world.fighters.map((f) => (f.spawn ? plain(f.spawn) : null)), walking: world.fighters[0].walking,
    roots: world.fighters.map((f) => B(f.root)), pelvis: world.fighters.map((f) => B(Array.from(f.x.slice(P.pelvis * 3, P.pelvis * 3 + 3)))), homeGround: world.homeGround, groundChill: world.groundChill,
    steps: [],
  };
  g.world.steps.push(['made', facts(world)]);
  const me = world.fighters[0];
  for (const [label, act] of [
    ['stand', () => stage.updateStage(world)],
    ['to the hall', () => { placeOnFloor(me, 40, 0, 0, 0); return stage.updateStage(world); }],
    ['in the portal', () => { placeOnFloor(me, 26, 0, 0, 0); return stage.updateStage(world); }],
    ['lever', () => stage.pullLever(world, 'lever1')],
    ['gate again', () => stage.setMechanism(world, 'gate1', 'open')],
    ['ajar', () => stage.setMechanism(world, 'gate1', 'ajar')],
    ['none', () => stage.setMechanism(world, 'drawbridge', 'open')],
    ['nothing', () => stage.pullLever(world, 'nothing')],
    ['back', () => { placeOnFloor(me, -10, -3, 0, 0); return stage.updateStage(world); }],
    ['shut', () => stage.setMechanism(world, 'gate1', 'closed')],
    ['outside', () => { placeOnFloor(me, 90, 0, 0, 0); return stage.updateStage(world); }],
    ['forced', () => stage.updateStage(world, true)],
  ]) {
    const result = act();
    g.world.steps.push([label, result, facts(world)]);
  }
  write('goldens.json', { version: 1, source: 'unity/Tools~/probes-b3-l2.mjs', tables: g });
}

const check = process.argv.includes('--check');
if (check) {
  const dir = mkdtempSync(join(tmpdir(), 'b3-l2-'));
  await record(dir);
  let same = true;
  for (const name of ['def-testyard.json', 'def-dunnottar.json', 'extras.json', 'goldens.json']) {
    const a = readFileSync(join(OUT, name), 'utf8');
    const b = readFileSync(join(dir, name), 'utf8');
    if (a !== b) { console.log(`${name}: differs`); same = false; }
  }
  console.log(same ? `b3-l2 fixtures: the same (recorded again in ${dir})` : `b3-l2 fixtures: differ (recorded again in ${dir})`);
  process.exit(same ? 0 : 1);
} else {
  await record(OUT);
  console.log(`b3-l2 fixtures written to ${OUT}`);
}
