// The golden of slice L2 (the official look's land: unity/Assets/Hacs/Viewer/Land): the pure parts of src/env/noise.js, lie.js and terrain.js,
// run by the source itself on the places the pilot fights are fought in. Node 22, no change to src/.
//
//   node unity/Tools~/golden/land.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/land.json
//   node unity/Tools~/golden/land.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// What is run (the module's own functions, not copies): envRandom, envValueNoise, envFbm, envNoiseValues, envNoiseAt; envLieHeight, envLieRoll,
// envLieField, envLieFieldAt, envLieOf (with and without the battle's soft ground); envHeightField, envWoodsAt, envSunPast; envBuildNearMap
// (the 512x512 map's float values and the cover bytes) and envBuildTerrain (the disc's arrays). trees.js plants the trees and rocks that give
// the near map its real shadows (envPlantTrees, envPlantRocks, envTreeShadows, envRockShadows): they are inputs here, L3's to check.
// Where the JS calls three.js (envBuildNearMap and envBuildTerrain build textures and a mesh) a stand-in takes what they hand it: the
// float values go to DataUtils.toHalfFloat one by one (recorded as they are, before the half), the arrays go to BufferAttribute. Nothing
// of three's arithmetic is used. The inputs are the source's: the sun from air.js envSunWay(envKeyOf(place)) (the clear evening both
// places have in a sandbox or custom fight), keepOut as index.js envFillSteps makes it from scenery.js PLACE_SCENERY and the arena.
// Big arrays are written as the sha256 of their little-endian bytes and a decimated sample of them.

import { createHash } from 'node:crypto';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { pathToFileURL } from 'node:url';
import { root } from './run.mjs';
import { writeGeneratedFile } from '../genfile.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'land.json');
const REPLAYS = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Replays');

// ---- three.js stand-in ------------------------------------------------------------------------------------------------------------
const grab = { floats: [], attrs: {}, index: null, textures: [] };
class Plain { constructor(...args) { this.args = args; } set() { return this; } fromArray() { return this; } }
class BufferAttribute { constructor(array, size) { this.array = array; this.size = size; } }
class BufferGeometry { setAttribute(name, a) { grab.attrs[name] = a.array; } setIndex(a) { grab.index = a.array; } computeBoundingSphere() {} }
class DataTexture { constructor(...args) { this.args = args; grab.textures.push(this); } }
globalThis.THREE = new Proxy({
  BufferAttribute, BufferGeometry, DataTexture,
  Mesh: class { constructor(g, m) { this.geometry = g; this.material = m; this.userData = {}; } },
  ShaderMaterial: class { constructor(o) { Object.assign(this, o); } },
  UniformsUtils: { clone: () => ({}) }, UniformsLib: { lights: {} },
  DataUtils: { toHalfFloat: (value) => { grab.floats.push(value); return 0; } },
}, { get: (target, key) => (key in target ? target[key] : typeof key === 'symbol' ? undefined : typeof key === 'string' && /^[A-Z]/.test(key) && !/^[A-Z_]+$/.test(key) ? Plain : 1) });

const src = (path) => import(pathToFileURL(join(root, 'src', path)).href);
const { envRandom, envValueNoise, envFbm, envNoiseValues, envNoiseAt, ENV_NOISE_SIZE } = await src('env/noise.js');
const lie = await src('env/lie.js');
const terrain = await src('env/terrain.js');
const air = await src('env/air.js');
const trees = await src('env/trees.js');
const { ENV, PLACE_ENV } = await src('env/config.js');
const { PLACE_SCENERY } = await src('scenery.js');

// ---- encodings --------------------------------------------------------------------------------------------------------------------
const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values, (v) => (v === undefined || v === null ? NaN : v)));
const f32s = (values) => b64(Float32Array.from(values));
const sha = (typed) => createHash('sha256').update(Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength)).digest('hex');

/** The pilots' arenas (their replays' headers: replay.mjs documents the format). */
function arenaOfPilot(key) {
  const raw = gunzipSync(readFileSync(join(REPLAYS, `${key}.bytes`)));
  let at = 4 + 4 + 4 + 2 + 4 + 4;
  const str = () => { const n = raw[at]; at += 1 + n; };
  str(); str();
  return { halfX: raw.readFloatLE(at), halfZ: raw.readFloatLE(at + 4) };
}

/** A fixed-seed spread of points: `count` of them within +-`extent` of the origin, from the source's own generator. */
function spread(seed, count, extent) {
  const random = envRandom(seed);
  const out = [];
  for (let at = 0; at < count; at += 1) out.push([(random() * 2 - 1) * extent, (random() * 2 - 1) * extent]);
  return out;
}

// ---- noise ------------------------------------------------------------------------------------------------------------------------
function noiseGolden() {
  const random = [0, 1, 23, 37, 4242, 90210, 0xffffffff, 2147483648].map((seed) => {
    const next = envRandom(seed);
    return { seed, values: f64s(Array.from({ length: 32 }, () => next())) };
  });
  const points = [...spread(11, 300, 40), ...spread(12, 100, 3000), [0, 0], [-0.5, -0.5], [16, 16], [-16.0001, 15.9999]];
  const seeds = points.map((_, at) => [5, 71, 13, 29, 77, 78, 79, 123, 901, -3][at % 10]);
  const wraps = points.map((_, at) => (at % 3 === 0 ? 16 : 0));
  const octaves = points.map((_, at) => 1 + (at % 5));
  const ridge = points.map((_, at) => at % 2);
  const sample = Array.from({ length: 1024 }, (_, at) => (at * 257) % (ENV_NOISE_SIZE * ENV_NOISE_SIZE * 4));
  const table = envNoiseValues();
  const reads = spread(13, 200, 3);
  return {
    random,
    points: f64s(points.flat()), seeds, wraps, octaves, ridge,
    value: f64s(points.map(([x, z], at) => envValueNoise(x, z, seeds[at], wraps[at]))),
    fbm: f64s(points.map(([x, z], at) => envFbm(x, z, seeds[at], octaves[at], ridge[at] === 1, wraps[at]))),
    tableSize: table.length, tableSha: sha(table), sample, sampled: f32s(sample.map((at) => table[at])),
    reads: f64s(reads.flat()), readChannels: reads.map((_, at) => at % 4), read: f64s(reads.map(([u, v], at) => envNoiseAt(u, v, at % 4))),
  };
}

// ---- lie --------------------------------------------------------------------------------------------------------------------------
const arenaKey = (a) => `${a.halfX}x${a.halfZ}${a.ring ? 'r' : ''}${a.works ? 's' : ''}`;

function lieGolden(arenas) {
  const cases = [];
  const SOFT = { soft: [{ x: [-20, 20], z: [-10, 10], depth: 0.2 }] };
  const wanted = [];
  for (const [name, own] of Object.entries(PLACE_ENV)) {
    if (own.own || !own.terrain?.layers) continue;
    for (const arena of arenas) wanted.push({ name, arena });
  }
  wanted.push({ name: 'field', arena: { ...arenas[0], works: SOFT } }, { name: 'field', arena: { ...arenas[0], ring: true } });
  for (const { name, arena } of wanted) {
    const own = PLACE_ENV[name];
    const field = lie.envLieOf(name, arena);
    const points = spread(100 + cases.length, 200, Math.max(arena.halfX, arena.halfZ) + 6);
    // (The lie of the terrain whether or not it is stood on: the whole fought ground's height and each near roll's.)
    const rolls = own.terrain.layers.map((layer, index) => f64s(points.map(([x, z]) => lie.envLieRoll(own.terrain, layer, index, x, z))));
    const entry = {
      place: name, halfX: arena.halfX, halfZ: arena.halfZ, ring: Boolean(arena.ring), soft: Boolean(arena.works?.soft?.some((area) => !area.bare)),
      has: Boolean(field), points: f64s(points.flat()), height: f64s(points.map(([x, z]) => lie.envLieHeight(own.terrain, x, z))), rolls,
    };
    if (field) {
      const full = cases.filter((c) => c.has).length < 5;
      Object.assign(entry, {
        size: field.size, cells: field.cells, base: field.base, heightsSha: sha(Float64Array.from(field.heights)), heightCount: field.heights.length,
        heights: full ? f64s(field.heights) : '',
        at: f64s(points.map(([x, z]) => lie.envLieFieldAt(field, x, z))), atNull: points.map(([x, z]) => (lie.envLieFieldAt(field, x, z) === null ? 1 : 0)),
      });
    }
    cases.push(entry);
  }
  return cases;
}

// ---- the land ---------------------------------------------------------------------------------------------------------------------
/** keepOut as index.js envFillSteps makes it. */
const keepOutOf = (place, arena) => [Math.max(PLACE_SCENERY[place].keepOut[0], arena.halfX + 2), Math.max(PLACE_SCENERY[place].keepOut[1], arena.halfZ + 2)];
const sunOf = (place) => air.envSunWay(air.envKeyOf(PLACE_ENV[place]));

function heightGolden(arenas) {
  const names = ['field', 'sarhu', 'sengoku', ...Object.keys(PLACE_ENV).filter((name) => PLACE_ENV[name].terrain?.fall).slice(0, 1)];
  const cases = [];
  for (const place of names) {
    if (!PLACE_SCENERY[place]) continue;
    for (const arena of arenas) {
      for (const lieOn of [true, false]) {
        const own = PLACE_ENV[place];
        const keepOut = keepOutOf(place, arena);
        const field = lieOn ? lie.envLieOf(place, arena) : null;
        if (!lieOn && !lie.envLieOf(place, arena)) continue;
        const height = terrain.envHeightField(own.terrain, keepOut, field);
        const points = [...spread(200 + cases.length, 150, keepOut[0] + 12), ...spread(300 + cases.length, 150, 400),
          ...Array.from({ length: 120 }, (_, at) => { const r = 40 * (9000 / 40) ** (at / 119); const a = at * 2.399963; return [Math.cos(a) * r, Math.sin(a) * r]; })];
        cases.push({
          place, halfX: arena.halfX, halfZ: arena.halfZ, lie: lieOn && Boolean(field), keepOut, points: f64s(points.flat()),
          heights: f64s(points.map(([x, z]) => height(x, z))),
          woods: f64s(points.map(([x, z], at) => terrain.envWoodsAt(x, z, own.terrain.seed + at % 3))), woodsSeedStep: 3,
        });
      }
    }
  }
  return cases;
}

function sunGolden() {
  const out = [];
  for (const place of ['field', 'sarhu', 'sengoku']) {
    const own = PLACE_ENV[place];
    const arena = { halfX: 40, halfZ: 24 };
    const keepOut = keepOutOf(place, arena);
    const height = terrain.envHeightField(own.terrain, keepOut, lie.envLieOf(place, arena));
    // (Suns of several heights, the place's own first, and one standing straight over: no ray.)
    const unit = (s) => { const l = Math.hypot(...s); return s.map((c) => c / l); };
    const suns = [sunOf(place), unit([-0.5, 0.3, 0.8124]), unit([0.9, 0.05, -0.43]), [0, 1, 0], [1e-4, 0.99999, 0]];
    const points = spread(400 + out.length, 120, 150);
    const entries = [];
    for (const sun of suns) entries.push({ sun, lit: f64s(points.map(([x, z]) => terrain.envSunPast(height, sun, x, height(x, z) + 0.3, z))) });
    out.push({ place, halfX: arena.halfX, halfZ: arena.halfZ, points: f64s(points.flat()), entries });
  }
  return out;
}

/** A shadow list entry as numbers (NaN: not given): kind 0 round, 1 trunk band. */
const shadowRow = (s) => (s.half
  ? [1, s.x, s.z, NaN, NaN, NaN, NaN, NaN, 0, NaN, NaN, NaN, s.toX, s.toZ, s.half, s.tall]
  : [0, s.x, s.z, s.radius, s.depth, s.sunX, s.sunZ, s.stretch, s.over ? 1 : 0, s.over?.x, s.over?.z, s.over?.radius, NaN, NaN, NaN, NaN]);

const FOOTPRINTS = [{ x: 10, z: -5, halfX: 1.5, halfZ: 0.6 }, { x: -30, z: 20, halfX: 6, halfZ: 6 }, { x: 189, z: -190, halfX: 3, halfZ: 2 }];
/** Round and band shadows with fields left out, which the near map reads with defaults. */
const SYNTHETIC = [
  { x: 4, z: 3, radius: 2.5, depth: 0.5 },
  { x: -12, z: 8, radius: 1.2, depth: 0.7, sunX: 0, sunZ: 1, stretch: 3, over: { x: -12.5, z: 7.4, radius: 0.6 } },
  { x: 20, z: -15, toX: 26, toZ: -9, half: 0.3 },
  { x: -50, z: -40, toX: -50, toZ: -40, half: 0.2, tall: 3 },
  { x: 190, z: 190, radius: 4, depth: 0.5, sunX: -0.7, sunZ: -0.7, stretch: 2 },
];

function nearGolden(arena, name, keepFootprints, count) {
  const own = PLACE_ENV[name];
  const keepOut = keepOutOf(name, arena);
  const sun = sunOf(name);
  const height = terrain.envHeightField(own.terrain, keepOut, lie.envLieOf(name, arena));
  const planted = trees.envPlantTrees({ place: own, height, sun, keepOut, footprints: [] });
  const rocks = trees.envPlantRocks({ place: own, height, sun, keepOut, footprints: [] });
  let shadows = trees.envTreeShadows(planted, sun).concat(trees.envRockShadows(rocks, sun));
  if (count) shadows = shadows.slice(0, count);
  shadows = shadows.concat(SYNTHETIC);
  const footprints = keepFootprints ? FOOTPRINTS : [];
  grab.floats = [];
  grab.textures = [];
  const map = terrain.envBuildNearMap({ place: own, height, sun, keepOut, floor: [arena.halfX, arena.halfZ], shadows, footprints });
  const values = Float32Array.from(grab.floats);
  const cover = map.envCover.args[0];
  const fine = map.envCover.args[1];
  const size = ENV.terrain.mapSize;
  const sample = [];
  for (let row = 4; row < size; row += 8) for (let column = 4; column < size; column += 8) sample.push((row * size + column) * 4);
  const coverSample = [];
  for (let row = 8; row < fine; row += 16) for (let column = 8; column < fine; column += 16) coverSample.push((row * fine + column) * 4);
  const sums = [0, 0, 0, 0];
  for (let at = 0; at < values.length; at += 1) sums[at % 4] += values[at];
  const coverSums = [0, 0, 0, 0];
  for (let at = 0; at < cover.length; at += 1) coverSums[at % 4] += cover[at];
  return {
    place: name, halfX: arena.halfX, halfZ: arena.halfZ, keepOut, sun, footprints: f64s(footprints.flatMap((p) => [p.x, p.z, p.halfX, p.halfZ])), footprintCount: footprints.length,
    shadowCount: shadows.length, shadows: f64s(shadows.flatMap(shadowRow)),
    valueCount: values.length, valuesSha: sha(values), sample: sample.map((at) => at / 4), sampled: f32s(sample.flatMap((at) => [values[at], values[at + 1], values[at + 2], values[at + 3]])), sums: f64s(sums),
    fine, coverSha: sha(cover), coverSample: coverSample.map((at) => at / 4), coverSampled: b64(Uint8Array.from(coverSample.flatMap((at) => [cover[at], cover[at + 1], cover[at + 2], cover[at + 3]]))), coverSums: f64s(coverSums),
  };
}

function meshGolden(arena, name) {
  const own = PLACE_ENV[name];
  const keepOut = keepOutOf(name, arena);
  const sun = sunOf(name);
  const height = terrain.envHeightField(own.terrain, keepOut, lie.envLieOf(name, arena));
  grab.attrs = {};
  grab.index = null;
  terrain.envBuildTerrain({ place: own, height, sun, map: { value: { cover: null } } });
  const { position, normal, aShade: shade, aWoods: woods } = grab.attrs;
  const count = shade.length;
  const picked = [];
  for (let at = 0; at < count; at += 11) picked.push(at);
  picked.push(count - 1);
  const pickedIndex = [];
  for (let at = 0; at < grab.index.length; at += 997) pickedIndex.push(at);
  return {
    place: name, halfX: arena.halfX, halfZ: arena.halfZ, keepOut, sun, vertexCount: count, indexCount: grab.index.length,
    positionSha: sha(position), normalSha: sha(normal), shadeSha: sha(shade), woodsSha: sha(woods), indexSha: sha(grab.index),
    picked, position: f32s(picked.flatMap((at) => [position[at * 3], position[at * 3 + 1], position[at * 3 + 2]])),
    normal: f32s(picked.flatMap((at) => [normal[at * 3], normal[at * 3 + 1], normal[at * 3 + 2]])),
    shade: f32s(picked.map((at) => shade[at])), woods: f32s(picked.map((at) => woods[at])),
    pickedIndex, index: b64(Uint32Array.from(pickedIndex.map((at) => grab.index[at]))),
  };
}

function make() {
  const mounted = arenaOfPilot('mounted');
  const sarhu = arenaOfPilot('sarhu60');
  const placeArenas = [{ halfX: mounted.halfX, halfZ: mounted.halfZ }, { halfX: 45, halfZ: 30 }, { halfX: sarhu.halfX, halfZ: sarhu.halfZ }];
  return {
    version: 1,
    source: 'unity/Tools~/golden/land.mjs',
    mapHalf: ENV.terrain.mapHalf, mapSize: ENV.terrain.mapSize,
    noise: noiseGolden(),
    lie: lieGolden(placeArenas),
    heights: heightGolden(placeArenas),
    sunPast: sunGolden(),
    near: [nearGolden(mounted, 'field', true, 0), nearGolden(sarhu, 'sarhu', false, 0), nearGolden({ halfX: 40, halfZ: 24 }, 'sengoku', true, 300)],
    mesh: [meshGolden(mounted, 'field'), meshGolden(sarhu, 'sarhu')],
  };
}

const json = make();
const text = `${JSON.stringify(json, null, 1)}\n`;
const ok = writeGeneratedFile(OUT, text, { generator: 'golden/land.mjs', label: 'land.json' });
if (!existsSync(OUT) && !ok) process.exit(1);
console.log(`land.json: ${text.length} bytes, ${ok ? 'up to date' : 'DIFFERENT or missing'}`);
process.exit(ok ? 0 : 1);
