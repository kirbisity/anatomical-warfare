// Golden data for the leaf physics maths (slice C3a): node unity/Tools~/golden/leafmaths.mjs
// src/physics/terrain.js, ballistics.js, overdraft.js, press.js: the JS is run on a seeded spread of inputs (normal and edge: 0, -0, huge, NaN,
// +-Infinity where reachable) and every input and every result is written (a number as `f64`: text and float64 bits), so the C# test builds the
// same inputs from the file and compares. Each op carries `tol`: true where the result goes through a transcendental (sin, cos, atan2, exp,
// pow, cbrt, atan: V8's fdlibm and .NET's System.Math can differ in the last ulp), compared at 1e-9 relative; false is compared by bits.
// The inputs are the only typed values; the seed is fixed: a re-run on the same source is byte-identical.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, writeGolden } from './run.mjs';

const terrainJs = await load('src/physics/terrain.js');
const ballisticsJs = await load('src/physics/ballistics.js');
const overdraftJs = await load('src/physics/overdraft.js');
const pressJs = await load('src/physics/press.js');
const { WORLD } = await load('src/physics/config.js');
const { WEAPONS, MATCHLOCK, GUN, RIFLE, THREE_EYED, CROSSBOW, ARROW } = await load('src/weapons.js');

const { createTerrain, floorAt, terrainLand, awayFromEdges, ceilingAt, pushOut, feelers, rayBlocked, sweepReach, solidAt, clearOfSolids, terrainWorld, fieldHeight } = terrainJs;
const { slabOf, rampOf, stairsOf, wallOf, ceilingOf, fieldOf, wallLine, windingStairs, windingTread } = terrainJs;

// ---- encoding: a number is "<text> <bits>", undefined and null are null, an object keeps its defined keys
const enc = (v) => {
  if (v === undefined || v === null) return null;
  if (typeof v === 'number') return f64(v);
  if (typeof v === 'boolean') return v;
  if (typeof v === 'string') return v;
  if (Array.isArray(v)) return v.map(enc);
  return Object.fromEntries(Object.entries(v).filter(([, x]) => x !== undefined).map(([k, x]) => [k, enc(x)]));
};

// ---- the seed: mulberry32, written here (the inputs' own stream, not the sim's)
function stream(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const EDGE = [0, -0, 1e300, -1e300, NaN, Infinity, -Infinity, 1e-300, 5e-324, 0.5, -0.5];

// ======================================================================== terrain
const cellSize = WORLD.terrain.cell;
const yawed = (specs) => specs.some((s) => s.yaw !== undefined && s.yaw !== 0);

const scenes = [
  { name: 'slab', solids: [slabOf([10, 5], [4, 2], 1.5), slabOf([-3, 4], [5, 5], 0.4, { bottom: -2, id: 'pad' })] },
  { name: 'slab-yaw', solids: [slabOf([0, 0], [6, 1], 2, { yaw: Math.PI / 2 }), slabOf([9, 0], [6, 1], 2, { yaw: Math.PI / 4 }), slabOf([-8, 5], [3, 7], 1, { yaw: -2.4, bottom: 0.2 })] },
  { name: 'ramp', solids: [rampOf([0, 0], [4, 2], 0, 1), rampOf([8, 3], [6, 3], 2, -1, { yaw: 0.7, bottom: -3 }), rampOf([-6, -4], [5, 2], 0, 1.5, { yaw: -1.1 })] },
  { name: 'stairs', solids: [stairsOf([0, 0], [3, 1], 10, 2, 0.2), stairsOf([4, 4], [3, 2], 8, 0, 0.2, { yaw: 0.6 }), stairsOf([-6, 2], [2, 2], 2.4, 0, 0.5, { yaw: 2 }), stairsOf([-6, -6], [2, 2], 0.2, 1, 0.3)] },
  { name: 'winding', solids: windingStairs({ at: [5, 5], inner: 0.5, outer: 2, start: 0, turn: Math.PI, steps: 12, from: 0, rise: 0.2 }) },
  { name: 'winding-full', solids: [slabOf([0, 0], [30, 30], 0), ...windingStairs({ at: [8, -7], inner: 0.4, outer: 1.8, steps: 16, rise: 0.15, turn: Math.PI * 1.5 })] },
  { name: 'vault', solids: [slabOf([0, 0], [10, 10], 0), slabOf([0, 0], [4, 4], 3, { bottom: 2.5 }), wallOf([6, 0], [0.4, 8], 0, 2.5), ceilingOf([-4, -4], [4, 4], 3), ceilingOf([-4, -4], [2, 2], 5, { top: 7 })] },
  { name: 'ledge', solids: [slabOf([0, 0], [20, 20], 0), slabOf([5, 0], [2, 4], 3, { bottom: 0 }), slabOf([-5, 0], [4, 4], 0.25, { bottom: 0 }), slabOf([0, 8], [4, 4], 1, { bottom: 0 })] },
  { name: 'mixed', solids: [slabOf([0, 0], [30, 30], 0), stairsOf([4, 4], [3, 2], 8, 0, 0.2, { yaw: 0.6 }), rampOf([-6, 3], [5, 2], 0, 1.5, { yaw: -1.1 }), slabOf([-5, -6], [6, 4], 2.4, { yaw: 2.2, bottom: 1 }), ...windingStairs({ at: [8, -7], inner: 0.4, outer: 1.8, steps: 16, rise: 0.15, turn: Math.PI * 1.5 })] },
  { name: 'walls', solids: [wallLine([0, -5], [0, 5], 0.4, 0, 2, { id: 'gate' }), wallOf([10, 0], [0.4, 10], 0, 0.5), { ...wallOf([4, 7], [6, 0.3], 0, 1.1), style: 'fence' }, wallLine([-8, -8], [-3, -2], 0.5, 0, 1.2, { id: 'gate' }), wallOf([-4, 6], [2, 2], 0.5, 1.3), slabOf([0, 0], [40, 40], 0)], seeThrough: [[], ['gate'], ['other'], ['gate', 'pad']] },
  { name: 'field', solids: [], field: true },
  { name: 'sea', solids: [], sea: -7 },
  { name: 'one-sea', solids: [slabOf([0, 0], [20, 20], 0)], sea: -30 },
  { name: 'cell-edges', solids: [slabOf([cellSize * 3, -cellSize * 2], [cellSize * 2, cellSize * 2], 1), wallOf([-cellSize * 5, cellSize], [cellSize * 4, 0.5], 0, 2), rampOf([cellSize * 0.5, cellSize * 6.5], [cellSize * 2, cellSize], 0, 2), ceilingOf([-cellSize * 8, -cellSize * 8], [cellSize * 2, cellSize * 2], 1.5)] },
  { name: 'far', solids: [slabOf([1e5, -1e5], [20, 20], 3), stairsOf([1e5 + 30, -1e5], [4, 2], 6, 0, 0.3, { yaw: 0.2 }), wallOf([-1e5, 1e5], [10, 0.5], 0, 3)], far: [1e5, -1e5] },
  // (valid but odd: rounding of steps, a ceiling's top, low walls, a field of one cell)
  { name: 'compile-edge', solids: [stairsOf([0, 0], [4, 2], 0.4, 0, 0.5), stairsOf([6, 0], [4, 2], 2.5, 1, 0.5), stairsOf([12, 0], [4, 2], -3, 1, 0.5), stairsOf([18, 0], [4, 2], 3, 0, -0.5), wallOf([0, 6], [2, 2], 0, 1.3), wallOf([4, 6], [2, 2], 0, 1.3000001), { ...wallOf([8, 6], [2, 2], 0, 1), style: 'fence' }, ceilingOf([12, 6], [2, 2], 2), ceilingOf([16, 6], [2, 2], 2, { top: 4 }), fieldOf([0, 12], [4, 4], [1, 1], [0, 1, 2, 3]), slabOf([10, 12], [0, 0], 1), slabOf([14, 12], [4, 0], 1), rampOf([20, 12], [0, 4], 0, 1)] },
];

// A field scene: a hill over a 20 x 10 m field of 10 x 5 cells, and a coarse sloped one turned by yaw.
{
  const field = scenes.find((s) => s.field);
  const cells = [10, 5];
  const hill = (x, z) => 3 * Math.exp(-((x - 4) ** 2 + (z + 3) ** 2) / 18);
  const heights = [];
  for (let j = 0; j <= cells[1]; j += 1) for (let i = 0; i <= cells[0]; i += 1) heights.push(hill(4 - 10 + i * 2, -3 - 5 + j * 2));
  const rough = stream(99);
  const bumps = Array.from({ length: 4 * 3 }, () => (rough() - 0.5) * 2);
  field.solids = [fieldOf([4, -3], [20, 10], cells, heights), fieldOf([-20, 12], [8, 6], [3, 2], bumps, { yaw: 0.9, bottom: -10, id: 'bank' }), slabOf([-20, 12], [1, 1], 0.5, { bottom: -1 })];
}

const heightsToTry = [undefined, undefined, 0, 0.1, 1, 2.4, 3.05, -Infinity, Infinity, NaN, -0];

function extent(solids) {
  let x0 = Infinity;
  let x1 = -Infinity;
  let z0 = Infinity;
  let z1 = -Infinity;
  for (const s of solids) {
    const r = Math.hypot(s.size[0], s.size[1]) / 2;
    x0 = Math.min(x0, s.at[0] - r);
    x1 = Math.max(x1, s.at[0] + r);
    z0 = Math.min(z0, s.at[1] - r);
    z1 = Math.max(z1, s.at[1] + r);
  }
  return solids.length ? [x0 - 3, x1 + 3, z0 - 3, z1 + 3] : [-10, 10, -10, 10];
}

const sceneData = [];
for (const [sceneIndex, scene] of scenes.entries()) {
  if (process.env.TRACE) console.error('scene', scene.name);
  const random = stream(1000 + sceneIndex);
  const terrain = createTerrain(scene.solids, scene.sea === undefined ? {} : { sea: scene.sea });
  const turned = yawed(scene.solids);
  const [x0, x1, z0, z1] = scene.far ? [scene.far[0] - 25, scene.far[0] + 40, scene.far[1] - 25, scene.far[1] + 25] : extent(scene.solids);
  const between = (lo, hi) => lo + (hi - lo) * random();
  const px = () => between(x0, x1);
  const pz = () => between(z0, z1);
  const pick = (list) => list[Math.floor(random() * list.length)];
  // A point: random, or on a solid's centre or edge, or on a cell boundary, or an edge value.
  const point = () => {
    const kind = random();
    if (kind < 0.55 || scene.solids.length === 0) return [px(), pz()];
    if (kind < 0.7) {
      const s = pick(scene.solids);
      return [s.at[0], s.at[1]];
    }
    if (kind < 0.8) {
      const s = pick(scene.solids);
      return [s.at[0] + s.size[0] / 2 * (random() < 0.5 ? 1 : -1), s.at[1] + (random() - 0.5) * s.size[1]];
    }
    if (kind < 0.9) return [Math.round(px() / cellSize) * cellSize, Math.round(pz() / cellSize) * cellSize];
    return [pick(EDGE), pick(EDGE)];
  };
  const ops = [];
  const record = (op, args, run, tol) => {
    const encoded = enc(args);
    const result = run();
    ops.push({ op, args: encoded, result: enc(result), tol });
  };
  const count = scene.solids.length > 12 ? 42 : 30;
  for (let n = 0; n < count; n += 1) {
    const [x, z] = point();
    const y = pick(heightsToTry);
    const tolerance = random() < 0.2 ? pick([0, 0.15, 0.5, NaN]) : undefined;
    record('floorAt', [x, z, y, tolerance], () => floorAt(terrain, x, z, y, tolerance), turned);
    if (n % 2 === 0) record('terrainLand', [x, z], () => terrainLand(terrain, x, z), turned);
    if (n % 2 === 1) {
      const above = pick([0, 1, 2.4, 3.5, 6, -Infinity, NaN]);
      record('ceilingAt', [x, z, above], () => ceilingAt(terrain, x, z, above), turned);
    }
    if (n % 3 === 0) {
      const margin = random() < 0.3 ? pick([0.05, 0.2, 0, NaN]) : undefined;
      const foot = pick([0, 0.5, 3, 6, Infinity]);
      record('awayFromEdges', [x, z, foot, margin, tolerance], () => {
        const at = [x, z];
        awayFromEdges(terrain, at, foot, margin, tolerance);
        return at;
      }, turned);
    }
    if (n % 2 === 0) {
      const radius = pick([0.05, 0.1, 0.2, 0.3, 0.6, 0]);
      const low = pick([0, 0.05, 0.3, 1, 2.1, -1]);
      const high = low + pick([0.2, 0.4, 1.7, 0]);
      const stepUp = random() < 0.5 ? undefined : pick([0.2, 0.45, 1, 0, NaN]);
      const wallLow = random() < 0.7 ? undefined : pick([0, 0.6, 1.2, 3]);
      const wallExtra = random() < 0.7 ? undefined : pick([0, 0.1, 0.4]);
      record('pushOut', [x, z, radius, low, high, stepUp, wallLow, wallExtra], () => {
        const at = [x, z];
        terrain.normal[0] = 0;
        terrain.normal[1] = 0;
        const moved = pushOut(terrain, at, radius, low, high, stepUp, wallLow, wallExtra);
        return { moved, at, normal: [terrain.normal[0], terrain.normal[1]] };
      }, turned);
    }
    if (n % 5 === 0) {
      const heading = [between(-1, 1), between(-1, 1)];
      const lift = pick([0, 0.5, 2, 3]);
      const angles = [0, Math.PI / 2, -Math.PI / 2, Math.PI, 0.7, -2.2];
      const options = random() < 0.5 ? undefined : { reach: pick([0.6, 1.4, 3]), step: pick([0.1, 0.15, 0.3]), drop: pick([0.3, 0.9]), wallLow: pick([0.1, 1, 5]) };
      record('feelers', [x, z, heading[0], heading[1], lift, angles, options], () => feelers(terrain, [x, z], heading, lift, angles, options), true);
    }
    if (n % 2 === 1) {
      // (the far end is a finite point, or NaN: a segment of infinite length is a loop of infinite samples, in the source too)
      const [ax, az] = Number.isFinite(x) && Math.abs(x) < 1e6 && Number.isFinite(z) && Math.abs(z) < 1e6 ? [x, z] : [px(), pz()];
      const [bx, bz] = random() < 0.05 ? [NaN, 0] : [px(), pz()];
      const height = pick([1.5, 0.3, 2.5, 1.7, 0, 3.5]);
      const heightB = random() < 0.5 ? undefined : pick([0, 1.5, 3, 0.5]);
      const through = scene.seeThrough && random() < 0.7 ? pick(scene.seeThrough) : null;
      record('rayBlocked', [ax, az, bx, bz, height, heightB, through], () => rayBlocked(terrain, [ax, az], [bx, bz], height, heightB, through ? new Set(through) : null), turned);
    }
    if (n % 3 === 1) {
      const from = [x, pick([0.3, 1.2, 2, 5]), z];
      const dir = [between(-1, 1), between(-0.3, 0.3), between(-1, 1)];
      const norm = Math.hypot(...dir);
      const unit = dir.map((d) => d / norm);
      const length = pick([1, 4, 10, 30]);
      const radius = random() < 0.5 ? undefined : pick([0.1, 0.3, 0.55]);
      record('sweepReach', [...from, ...unit, length, radius], () => sweepReach(terrain, from, unit, length, radius), turned);
      record('twReach', [...from, ...unit, length, radius], () => terrainWorld(terrain).reach(from, unit, length, radius), turned);
    }
    if (n % 3 === 2) {
      const y3 = pick([0.1, 0.9, 1.5, 3.2, 6]);
      const grow = random() < 0.5 ? undefined : pick([0, 0.3, 1]);
      record('solidAt', [x, y3, z, grow], () => terrain.solids.indexOf(solidAt(terrain, x, y3, z, grow)), turned);
      const radius = random() < 0.5 ? undefined : pick([0.1, 0.3, 0.8]);
      record('clearOfSolids', [x, y3, z, radius], () => clearOfSolids(terrain, [x, y3, z], radius), turned);
      record('twPivot', [x, y3, z, radius], () => terrainWorld(terrain).pivot([x, y3, z], radius), turned);
      record('twFree', [x, y3, z, radius], () => terrainWorld(terrain).free([x, y3, z], radius), turned);
    }
  }
  const parts = terrain.solids.map((p) => ({ id: p.id, shape: p.shape, cx: p.cx, cz: p.cz, hu: p.hu, hv: p.hv, cos: p.cos, sin: p.sin, bottom: p.bottom, top: p.top, lo: p.lo, hi: p.hi, steps: p.steps, rise: p.rise, ex: p.ex, ez: p.ez, low: p.low, rail: p.rail, nu: p.nu, nv: p.nv }));
  const grid = [...terrain.grid].map(([key, list]) => [key, list.map((p) => terrain.solids.indexOf(p))]);
  sceneData.push({ name: scene.name, tol: turned, solids: enc(scene.solids), sea: scene.sea === undefined ? null : f64(scene.sea), parts: enc(parts), cell: f64(terrain.cell), ceilings: terrain.ceilings, grid: enc(grid), ops });
}

// Specs createTerrain refuses (the message is compared), and kinds it takes.
const refused = [
  { kind: 'plinth', at: [0, 0], size: [1, 1] }, { at: [0, 0], size: [1, 1], top: 1 }, { kind: 'slab', size: [1, 1], top: 1 }, { kind: 'slab', at: [0, 0, 0], size: [1, 1], top: 1 },
  { kind: 'slab', at: [0, NaN], size: [1, 1], top: 1 }, { kind: 'slab', at: [0, 0], size: [Infinity, 1], top: 1 }, { kind: 'slab', at: [0, 0], size: [1], top: 1 }, { kind: 'slab', at: [0, 0], size: [1, 1], id: 'noTop' },
  { kind: 'slab', at: [0, 0], size: [1, 1], top: NaN, id: 'nanTop' }, { kind: 'ramp', at: [0, 0], size: [1, 1], from: 0 }, { kind: 'ramp', at: [0, 0], size: [1, 1], to: 1 }, { kind: 'stairs', at: [0, 0], size: [1, 1], steps: 3, from: 0 },
  { kind: 'stairs', at: [0, 0], size: [1, 1], steps: NaN, from: 0, rise: 1 }, { kind: 'field', at: [0, 0], size: [4, 4], heights: [0, 0, 0, 0] }, { kind: 'field', at: [0, 0], size: [4, 4], cells: [2, 2], heights: [0, 0, 0] },
  { kind: 'field', at: [0, 0], size: [4, 4], cells: [2, 2], heights: [0, 0, 0, 0, 0, 0, 0, 0, Infinity], id: 'bad' }, { kind: 'field', at: [0, 0], size: [4, 4], cells: [0, 2], heights: [] }, { kind: 'field', at: [0, 0], size: [4, 4], cells: [2], heights: [0, 0, 0] },
  { kind: 'field', at: [0, 0], size: [4, 4], cells: [2, 2] }, { kind: 'field', at: [0, 0], size: [4, 4], cells: [NaN, 2], heights: [0] }, { kind: 'wall', at: [0, 0], size: [1, 1], bottom: 0 }, { kind: 'wall', at: [0, 0], size: [1, 1], top: 1 }, { kind: 'ceiling', at: [0, 0], size: [1, 1] },
  { kind: 'ceiling', at: [0, 0], size: [1, 1], bottom: Infinity, id: 'inf' },
];
const refusals = refused.map((spec) => {
  let message = null;
  try {
    createTerrain([spec]);
  } catch (error) {
    message = error.message;
  }
  return { spec: enc(spec), message };
});

// fieldHeight on its own: grids of a few shapes, the point over and beyond the field.
const fieldCases = [];
{
  const random = stream(77);
  const shapes = [[1, 1], [2, 3], [10, 5], [4, 1], [1, 6]];
  for (const [nu, nv] of shapes) {
    const heights = Array.from({ length: (nu + 1) * (nv + 1) }, () => (random() - 0.4) * 5);
    for (let n = 0; n < 14; n += 1) {
      const su = n < 4 ? [0, 1, 0.5, -0][n] : n < 8 ? [-0.5, 1.5, NaN, Infinity][n - 4] : random();
      const sv = n < 4 ? [1, 0, 0.5, 0][n] : n < 8 ? [0.2, NaN, -Infinity, 1][n - 4] : random();
      fieldCases.push({ heights: enc(heights), nu: f64(nu), nv: f64(nv), su: f64(su), sv: f64(sv), result: f64(fieldHeight(heights, nu, nv, su, sv)) });
    }
  }
  // a fractional cell count and heights too short for it: the holes of JS's array (undefined), NaN in the sums
  fieldCases.push({ heights: enc([0, 1, 2, 3, 4, 5, 6, 7, 8]), nu: f64(1.5), nv: f64(1), su: f64(0.5), sv: f64(0.2), result: f64(fieldHeight([0, 1, 2, 3, 4, 5, 6, 7, 8], 1.5, 1, 0.5, 0.2)) });
  fieldCases.push({ heights: enc([0, 1, 2, 3]), nu: f64(3), nv: f64(1), su: f64(0.9), sv: f64(0.9), result: f64(fieldHeight([0, 1, 2, 3], 3, 1, 0.9, 0.9)) });
}

// The builders (tol: they go through cos, sin and atan2).
const builders = [];
{
  const spec = { at: [5, 5], inner: 0.5, outer: 2, start: 0.25, turn: Math.PI * 1.3, steps: 7, from: 0.5, rise: 0.2, bottom: -1, id: 'wind' };
  builders.push({ fn: 'windingStairs', spec: enc(spec), result: enc(windingStairs(spec)) });
  const minimal = { at: [-2, 3], inner: 1, outer: 3, steps: 5, rise: 0.1 };
  builders.push({ fn: 'windingStairs', spec: enc(minimal), result: enc(windingStairs(minimal)) });
  for (const [step, radius] of [[0, undefined], [3, undefined], [6, 1.55], [2, 0]]) builders.push({ fn: 'windingTread', spec: enc(spec), step: f64(step), radius: radius === undefined ? null : f64(radius), result: enc(windingTread(spec, step, radius)) });
  for (const [a, b, thickness] of [[[0, -5], [0, 5], 0.4], [[-3, 2], [4, 7], 0.25], [[1, 1], [1, 1], 0.5], [[0, 0], [-6, 0], 1]]) builders.push({ fn: 'wallLine', a: enc(a), b: enc(b), thickness: f64(thickness), result: enc(wallLine(a, b, thickness, 0, 2, { id: 'w' })) });
}

if (process.env.TRACE) console.error('ballistics');
// ======================================================================== ballistics
const { BALLISTICS, BALL_GUN, dragCoefficient, dragRate, projectileSize, flightStep, traceFlight, rangeTable, atRange, holdover, ballBore, ballGunVelocity, ballGunSpread, muzzleEnergy, judgedShare, flatFall } = ballisticsJs;

const flat = (value, path = '') => Object.entries(value).flatMap(([key, v]) => (typeof v === 'number' ? [{ path: path + key, value: f64(v) }] : Array.isArray(v) ? [{ path: path + key, value: enc(v) }] : flat(v, `${path}${key}.`)));
const spec = { ballistics: flat(BALLISTICS), ballGun: flat(BALL_GUN) };

// Projectiles: the weapons' own, and hand-made ones for each curve kind and each way the shape is given.
const projectiles = [];
const seen = new Set();
const addProjectile = (name, p) => {
  if (seen.has(p)) return;
  seen.add(p);
  projectiles.push({ name, p });
};
for (const [key, weapon] of Object.entries(WEAPONS)) if (weapon?.projectile) addProjectile(`weapon:${key}`, weapon.projectile);
for (const [key, weapon] of Object.entries({ MATCHLOCK, GUN, RIFLE, THREE_EYED })) if (weapon?.projectile) addProjectile(`export:${key}`, weapon.projectile);
addProjectile('ball450', { kg: 0.025, velocity: 454, curve: 'sphere' });
addProjectile('ball-default-curve', { kg: 0.013, velocity: 392 });
addProjectile('arrow-cd', { kg: 0.095, velocity: 60, curve: ARROW.flight.cd, calibre: ARROW.flight.shaft });
addProjectile('bolt-cd', { kg: 0.16, velocity: 75, curve: 1.9, calibre: 0.01 });
addProjectile('g1-bc', { kg: 0.004, velocity: 935, curve: 'g1', bc: 0.304, calibre: 0.00556 });
addProjectile('g7-bc', { kg: 0.0125, velocity: 880, curve: 'g7', bc: 0.55, calibre: 0.00762 });
addProjectile('area-density', { kg: 0.02, velocity: 300, curve: 'sphere', area: 0.0001, density: 7800 });
addProjectile('bc-zero', { kg: 0.01, velocity: 500, curve: 'g1', bc: 0, calibre: 0.008 });
addProjectile('fast', { kg: 0.01, velocity: 1500, curve: 'g7', bc: 0.4, calibre: 0.008 });

const projectileJson = (p) => enc({ kg: p.kg, velocity: p.velocity, calibre: p.calibre, area: p.area, density: p.density, bc: p.bc, curve: typeof p.curve === 'number' ? undefined : p.curve, curveCd: typeof p.curve === 'number' ? p.curve : undefined });

const FULL = new Set(['ball450', 'g7-bc']);
const ballisticsOps = [];
{
  const random = stream(4242);
  const recordB = (op, args, result, tol) => ballisticsOps.push({ op, args: enc(args), result: enc(result), tol });
  // drag coefficient on each curve and a constant
  const machs = [0, -0, -1, 0.25, 0.5, 0.55, 0.6, 0.95, 1, 1.05, 1.5, 2.2, 3, 5, 100, Infinity, NaN, -Infinity];
  for (const curve of ['sphere', 'g1', 'g7']) for (const m of machs) recordB('dragCoefficient', [curve, m], dragCoefficient(BALLISTICS.curves[curve], m), false);
  for (const cd of [1.9, 0, 0.47]) for (const m of [0, 1, 3, NaN]) recordB('dragCoefficientNumber', [cd, m], dragCoefficient(cd, m), false);
  for (const { name, p } of projectiles) {
    const tol = p.calibre === undefined && p.area === undefined;
    const toleranceCalibre = p.calibre === undefined;
    for (const speed of [0, -0, 1, 40, 150, 337.4, 450, 935, 1500, 1e6, NaN, Infinity]) recordB('dragRate', [name, speed], dragRate(p, speed), toleranceCalibre);
    recordB('projectileSize', [name], projectileSize(p), toleranceCalibre);
    for (const dt of [0.001, 0.025, 1, 100, 0, -0.001]) {
      const v = [random() * 400 - 100, random() * 50 - 25, random() * 200 - 100];
      const before = [...v];
      const kept = flightStep(p, v, dt);
      recordB('flightStep', [name, before, dt], { kept, v }, toleranceCalibre);
    }
    // a zero velocity and one already reversed
    for (const v0 of [[0, 0, 0], [-300, 0, 0], [NaN, 0, 0]]) {
      const v = [...v0];
      const kept = flightStep(p, v, 0.001);
      recordB('flightStep', [name, v0, 0.001], { kept, v }, toleranceCalibre);
    }
    const muzzle = [0, 1.4, 0];
    const launches = [[p.velocity, 0, 0], [p.velocity * 0.9, p.velocity * 0.1, 0.5], [p.velocity * 0.5, p.velocity * 0.7, -3], [0, p.velocity, 0]];
    for (const [index, v0] of launches.entries()) {
      const options = index === 1 ? { floor: 0, within: { halfX: 40, halfZ: 10 } } : index === 2 ? { floor: 1.4 } : index === 3 ? {} : undefined;
      const chords = traceFlight(p, muzzle, v0, options);
      // (every chord for three of them; for the rest their number and the first and last, which carry the whole drift)
      if (FULL.has(name) && index < 2) recordB('traceFlight', [name, muzzle, v0, options], chords, toleranceCalibre);
      else recordB('traceFlightEnds', [name, muzzle, v0, options], { count: chords.length, first: chords[0], last: chords.at(-1) }, toleranceCalibre);
    }
    const table = rangeTable(p);
    if (FULL.has(name)) recordB('rangeTable', [name], table, toleranceCalibre);
    else recordB('rangeTableSample', [name], { length: table.speed.length, rows: [1, 2, 10, 50, 100, 200, 400, table.speed.length - 1].filter((m) => m < table.speed.length).map((m) => ({ metre: m, speed: table.speed[m], drop: table.drop[m], time: table.time[m] })) }, toleranceCalibre);
    for (const d of [0, -0, -5, 0.5, 1, 10.25, 24, 60, 100, 119.999, 150, 300, 599.9, 700, 1e9, Infinity, NaN]) {
      recordB('atRange', [name, d], atRange(p, d) ?? null, toleranceCalibre);
      recordB('holdover', [name, d], holdover(p, d), true);
    }
    recordB('muzzleEnergy', [name], muzzleEnergy(p), false);
  }
  for (const [barrel, kg, charge] of [[1, 0.013, 0.5], [0.5, 0.013, 0.25], [1.4, 0.02, 0.6], [0.8, 0.0035, 1], [0, 0.013, 0.5], [1, 0.013, 0], [1, 0, 0.5], [NaN, 0.013, 0.5]]) recordB('ballGunVelocity', [barrel, kg, charge], ballGunVelocity({ barrel, kg, charge }), true);
  for (const kg of [0.013, 0.0035, 0, 1, -1, NaN]) recordB('ballBore', [kg], ballBore(kg), true);
  for (const input of [{ barrel: 1 }, { barrel: 0.5, hold: 'hip' }, { barrel: 0.5, hold: 'hip', piece: 1.3 }, { barrel: 0.5, hold: 'cheek', piece: 9 }, { barrel: 0 }, { barrel: 0, hold: 'hip' }, { barrel: NaN }, { barrel: 1, hold: 'other' }]) recordB('ballGunSpread', [input.barrel, input.hold, input.piece], ballGunSpread(input), false);
  for (const skill of [undefined, 0, 1, 0.5, -1, 2, NaN, -0, 0.25]) for (const gauss of [undefined, 0, 1, -1, 2.5, -4, NaN]) recordB('judgedShare', [skill, gauss], judgedShare(skill, gauss), false);
  for (const k of [0, 1e-5, 0.001, 0.01, 0.1, -0.01, NaN, 1e300]) for (const angle of [0, 0.1, 0.5, 1.2, 1.5707963267948966, -0.3, 3, NaN]) for (const out of [0, 1e-3, 10, 60, 600, -5]) recordB('flatFall', [k, angle, out], flatFall(k, angle, out), true);
}
const ballisticsProjectiles = projectiles.map(({ name, p }) => ({ name, projectile: projectileJson(p) }));

if (process.env.TRACE) console.error('overdraft');
// ======================================================================== overdraft
const { overdraws, overdraftDepth, fatigueScale, drawStamina, takeWind, recoveryShare, overdraftScreen, fadeOf, staminaBar } = overdraftJs;
const overdraftOps = [];
{
  const recordO = (op, args, result, tol) => overdraftOps.push({ op, args: enc(args), result: enc(result), tol });
  const staminas = [1, 0.9, 0.5, 0.1, 1e-9, 0, -0, -1e-9, -0.0001, -0.1, -0.25, -0.5, -0.8, -0.999999, -1, -1.0000001, -3, 2, 1e300, -1e300, NaN, Infinity, -Infinity];
  for (const s of staminas) {
    recordO('overdraftDepth', [s], overdraftDepth(s), false);
    recordO('fatigueScale', [s], fatigueScale(s), false);
    recordO('recoveryShare', [s], recoveryShare(s), false);
    recordO('overdraftScreen', [s], overdraftScreen(s), true);
    recordO('staminaBar', [s], staminaBar(s), false);
    for (const blackout of [undefined, 0, 0.6, 1, NaN]) recordO('fadeOf', [s, blackout], fadeOf({ stamina: s, blackout }), true);
  }
  for (const [player, overdraw] of [[false, false], [true, false], [false, true], [true, true], [undefined, undefined], [0, 1]]) recordO('overdraws', [player ?? null, overdraw ?? null], overdraws({ player, overdraw }), false);
  // draws: the flags, the stamina, the grace
  for (const [player, overdraw] of [[false, false], [true, false], [false, true]]) {
    for (const stamina of [1, 0.2, 0, -0, -0.5, -0.99, -1, NaN]) {
      for (const amount of [0, 0.1, 0.5, 2, -0.3, NaN, 10]) {
        for (const faintGrace of [undefined, 0, 5, NaN, -1]) {
          const fighter = { player, overdraw, stamina, faintGrace };
          drawStamina(fighter, amount);
          recordO('drawStamina', [player, overdraw, stamina, amount, faintGrace], { stamina: fighter.stamina, faintDue: fighter.faintDue === true }, false);
        }
      }
    }
  }
  for (const stamina of [1, 0.9, 0.5, 0.26, 0.25, 0.1, 0, -0.5, NaN]) {
    for (const demand of [0, 0.02, 0.1, 1, 5, 1e6, -0.1, NaN]) {
      for (const push of [false, true]) {
        for (const windDebt of [undefined, 0.2]) {
          const fighter = { stamina, windDebt };
          takeWind(fighter, demand, push);
          recordO('takeWind', [stamina, demand, push, windDebt], { stamina: fighter.stamina, windDebt: fighter.windDebt }, true);
        }
      }
    }
  }
}

if (process.env.TRACE) console.error('press');
// ======================================================================== press
const { pressRecord, recordContact, slopeOf, gripOf, slopeFall, slopeHold, solvePress, setDrive, blockStep, carried, hemmed } = pressJs;
const pressOps = [];
const pressScenarios = [];
{
  const random = stream(31337);
  const between = (lo, hi) => lo + (hi - lo) * random();
  const pick = (list) => list[Math.floor(random() * list.length)];
  const recordP = (op, args, result) => pressOps.push({ op, args: enc(args), result: enc(result), tol: false });
  const bare = (id, extra = {}) => ({ id, state: 'up', body: { massKg: 80 }, knock: [0, 0, 0], press: undefined, rootVelocity: [0, 0], groundSlope: undefined, ...extra });

  // the slope functions on men with a slope, or none
  for (const slope of [undefined, [0, 0], [-0, 0], [-0.2, 0], [0.2, 0], [0.1, -0.3], [0, 0.5], [1e-9, 0], [NaN, 0], [3, 4], [-0.2, 0.2]]) {
    for (const [ux, uz] of [[1, 0], [-1, 0], [0, 1], [0.6, 0.8], [0, 0], [NaN, 1]]) {
      const man = bare(0, { groundSlope: slope, body: { massKg: pick([50, 80, 120]) } });
      recordP('slopeFall', [slope, ux, uz], slopeFall(man, ux, uz));
      recordP('slopeHold', [slope, ux, uz], slopeHold(man, ux, uz));
    }
    for (const footing of [1, 0.6, 0, 1.4, NaN]) {
      const man = bare(0, { groundSlope: slope, body: { massKg: 77.5 } });
      recordP('gripOf', [slope, 77.5, footing], gripOf(man, footing));
    }
    recordP('slopeOf', [slope], slopeOf(bare(0, { groundSlope: slope })));
  }

  // packs: n men, random contacts (repeats, either order, zero and NaN normals), drives, slopes, some not standing
  for (let scenario = 0; scenario < 14; scenario += 1) {
    const n = 2 + Math.floor(random() * 7);
    const ids = Array.from({ length: n }, (_, i) => (scenario % 3 === 0 ? i : Math.floor(random() * 1000) + i * 1000));
    const men = ids.map((id, i) => {
      const extra = { body: { massKg: pick([55, 70, 80, 95, 120]) }, groundSlope: scenario % 2 === 1 && random() < 0.6 ? [between(-0.4, 0.4), between(-0.4, 0.4)] : undefined };
      if (random() < 0.12) extra.state = pick(['down', 'out', 'rising']);
      if (random() < 0.05) extra.mount = {};
      if (random() < 0.05) extra.crawling = true;
      if (random() < 0.05) extra.air = true;
      if (random() < 0.05) extra.dormant = true;
      if (i === 1 && scenario === 5) extra.rootVelocity = [0.4, -0.2];
      else extra.rootVelocity = random() < 0.5 ? [between(-2, 2), between(-2, 2)] : undefined;
      return bare(id, extra);
    });
    const footings = men.map(() => pick([1, 0.8, 0.6, 1.2]));
    const steps = 3 + Math.floor(random() * 4);
    const plan = [];
    const world = { fighters: men };
    const dt = pick([1 / 60, 1 / 120, 0.05]);
    const decay = Math.exp(-WORLD.balance.absorbPerSecond * dt);
    for (let step = 0; step < steps; step += 1) {
      const contacts = [];
      const pairs = 1 + Math.floor(random() * n * 1.5);
      for (let c = 0; c < pairs; c += 1) {
        let a = Math.floor(random() * n);
        let b = Math.floor(random() * n);
        if (a === b) b = (a + 1) % n;
        const flatNormal = random() < 0.85;
        const normal = flatNormal ? (() => { const t = random() * 6.2832; return [Math.cos(t), pick([0, 0.2, -0.3]), Math.sin(t)]; })() : pick([[0, 1, 0], [1e-7, 0, 0], [0, 0, 0], [NaN, 0, 1], [3, 0, 4]]);
        contacts.push({ a, b, normal, depth: pick([0.01, 0.02, 0.05, 0.005, 0, NaN]) });
        if (random() < 0.15) contacts.push({ a, b, normal: [-normal[0], normal[1], -normal[2]], depth: between(0, 0.1) });
      }
      const drives = men.map(() => (random() < 0.6 ? { wanted: [between(-1.5, 1.5), between(-1.5, 1.5)], pace: pick([1, 2, 0.5, 0, -1]) } : random() < 0.5 ? { wanted: [0, 0], pace: 1 } : null));
      const result = [];
      for (const { a, b, normal, depth } of contacts) recordContact(world, men[a], men[b], normal, depth);
      const worldAfterRecord = { pairs: world.press.pairs.size, list: world.press.list.length };
      drives.forEach((drive, i) => { if (drive) setDrive(men[i], drive.wanted, drive.pace); });
      solvePress(world, dt, (man) => footings[men.indexOf(man)]);
      for (const man of men) {
        const p = man.press;
        result.push({ press: p ? { load: p.load, count: p.count, others: p.others.map((o) => men.indexOf(o)), nx: [...p.nx], nz: [...p.nz], fx: p.fx, fz: p.fz, tx: p.tx, tz: p.tz, dx: p.dx, dz: p.dz, knock: p.knock } : null, knock: [...man.knock], carried: carried(man), hemmed: hemmed(man) });
      }
      for (const man of men) man.knock = man.knock.map((value) => value * decay);
      plan.push({ contacts, drives, worldAfterRecord, afterPairs: world.press.pairs.size, afterList: world.press.list.length, result });
    }
    // blockStep on each man after the last step: a few wanted vectors and facings
    const blocks = [];
    for (let i = 0; i < n; i += 1) {
      for (let t = 0; t < 3; t += 1) {
        const wanted = [between(-1.5, 1.5), between(-1.5, 1.5)];
        const facing = [pick([1, -1, 0, 0.6]), 0, pick([0, 1, -1, 0.8])];
        const copy = [...wanted];
        blockStep(men[i], copy, facing);
        blocks.push({ man: i, wanted, facing, result: copy });
      }
    }
    pressScenarios.push({
      men: enc(men.map((m, i) => ({ id: m.id, state: m.state, massKg: m.body.massKg, groundSlope: m.groundSlope ?? null, mount: m.mount !== undefined, crawling: m.crawling === true, air: m.air === true, dormant: m.dormant === true, rootVelocity: m.rootVelocity ?? null, footing: footings[i] }))),
      dt: f64(dt),
      decay: f64(decay),
      steps: enc(plan),
      blocks: enc(blocks),
    });
  }
}

writeGolden('leafmaths', {
  world: { terrain: enc({ cell: WORLD.terrain.cell, margin: WORLD.terrain.margin, stepUp: WORLD.terrain.stepUp }) },
  terrain: { scenes: sceneData, refusals, fieldCases, builders },
  ballistics: { spec, projectiles: ballisticsProjectiles, ops: ballisticsOps },
  overdraft: { ops: overdraftOps },
  press: { ops: pressOps, scenarios: pressScenarios },
});
