// What the JS page draws in the places of the pilot fights (slice G8), as numbers the Unity port is checked against.
// Node 22, no change to src/. render.js needs three.js (a page), so this module does two things:
//   1. it READS the source's own text: the light table (PLACE_LIGHT), the open plains' table (OPEN_PLAINS), the corner colours, and the
//      seeded random and spot functions (scatterRandom, fieldSpots, props/rural.js ruralRandom) are cut out of render.js / rural.js as
//      written and evaluated, so a change in the source shows here;
//   2. where the source calls three.js (a box, a cylinder, an Euler, a sphere's grid) it writes three's arithmetic out by hand (r128/r15x).
// Everything is in the JS world's axes (x forward, y up, z to the left of a man facing +x); the viewer mirrors z.
// golden/arena.mjs writes these into Tests/Golden/arena.json; PlaceGeometry.cs and PlaceTables.cs are ported from the same places.

import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const SRC = join(HERE, '..', '..', 'src');
export const renderText = () => readFileSync(join(SRC, 'render.js'), 'utf8');
export const ruralText = () => readFileSync(join(SRC, 'props', 'rural.js'), 'utf8');
const configText = () => readFileSync(join(SRC, 'physics', 'config.js'), 'utf8');

/** The text from `start` (an index at an opening bracket) to its matching close, strings and comments skipped. */
function balanced(text, start) {
  const open = text[start];
  const close = { '{': '}', '(': ')', '[': ']' }[open];
  let depth = 0;
  for (let at = start; at < text.length; at += 1) {
    const c = text[at];
    if (c === '/' && text[at + 1] === '/') { at = text.indexOf('\n', at); continue; }
    if (c === "'" || c === '"' || c === '`') {
      for (at += 1; text[at] !== c; at += 1) if (text[at] === '\\') at += 1;
      continue;
    }
    if (c === open) depth += 1;
    else if (c === close && (depth -= 1) === 0) return text.slice(start, at + 1);
  }
  throw new Error('placegeom: unbalanced ' + open);
}

/** `const NAME = <literal>;` of the text, evaluated (names the literal mentions, in `stubs`). */
export function literalOf(text, name, stubs = {}) {
  const at = text.indexOf(`const ${name} = `);
  if (at < 0) throw new Error(`placegeom: no const ${name}`);
  const body = balanced(text, text.indexOf('{', at));
  return new Function(...Object.keys(stubs), `return (${body});`)(...Object.values(stubs));
}

/** `function NAME(...) {...}` of the text, evaluated to the function (with the helpers it names, in `stubs`). */
export function functionOf(text, name, stubs = {}) {
  const at = text.search(new RegExp(`(^|\\n)(export )?function ${name}\\(`));
  if (at < 0) throw new Error(`placegeom: no function ${name}`);
  const params = balanced(text, text.indexOf('(', at));
  const body = balanced(text, text.indexOf('{', text.indexOf('(', at) + params.length));
  return new Function(...Object.keys(stubs), `return function ${name}${params} ${body};`)(...Object.values(stubs));
}

// ---- the source's tables, read as written ------------------------------------------------------------------------------------------

const render = renderText();
export const WORLD_RING_HALF = Number(/ringHalf:\s*([0-9.]+)/.exec(configText())[1]);
export const CORNER_COLORS = literalOf(render, 'CORNER_COLORS');
export const PLACE_LIGHT = literalOf(render, 'PLACE_LIGHT', { CANAL_TOWN_LIGHT: null, PYONGYANG_LIGHT: null });
export const OPEN_PLAINS = literalOf(render, 'OPEN_PLAINS', { plainsRidge: null, plainsWagonCamp: null, plainsCamelTrain: null });
export const PLACE_WEATHER = literalOf(render, 'PLACE_WEATHER');
export const scatterRandom = functionOf(render, 'scatterRandom');
export const fieldSpots = functionOf(render, 'fieldSpots');
export const ruralRandom = functionOf(ruralText(), 'ruralRandom');
export const CAMERA_FAR = Number(/const CAMERA_FAR = ([0-9.]+);/.exec(render)[1]);
export const WEATHER_FAR_MARGIN = Number(/const WEATHER_FAR_MARGIN = ([0-9.]+);/.exec(render)[1]);
// (props/arenasize.js is plain data, imported as it is.)
const { PLACE_ARENAS } = await import('../../src/props/arenasize.js');
export const PLACE_ARENAS_HOME = { ring: PLACE_ARENAS.ring, field: PLACE_ARENAS.field, sarhu: PLACE_ARENAS.sarhu };

/**
 * The light rig createScene builds and lightPlace sets (render.js createScene: the hemisphere, the key spot, the rim, the sun). The source's
 * lines are checked as text, so a change there fails the golden's build rather than going unseen.
 */
export const RIG = {
  hemiSky: 0xb8c6e0, hemiGround: 0x3a2e24, hemiIntensity: 0.62,
  key: { position: [0.8, 7.5, 1.2], distance: 20, angle: 0.62, penumbra: 0.45, decay: 1.2 },
  rim: { colour: 0x6f8cff, intensity: 0.35, position: [-4, 3, -5] },
  sun: { colour: 0xfff0d6, position: [6, 11, 4] },
  camera: { fov: 40, ringBackground: 0x0b0d14 },
};
for (const line of [
  'new THREE.HemisphereLight(0xb8c6e0, 0x3a2e24, 0.62)',
  'new THREE.SpotLight(0xfff2e0, 1.2, 20, 0.62, 0.45, 1.2)',
  'key.position.set(0.8, 7.5, 1.2)',
  'new THREE.DirectionalLight(0x6f8cff, 0.35)',
  'rim.position.set(-4, 3, -5)',
  'new THREE.DirectionalLight(0xfff0d6, 0)',
  'sun.position.set(6, 11, 4)',
]) if (!render.includes(line)) throw new Error('placegeom: render.js no longer says ' + line);

/**
 * The light a place has once lightPlace and applyWeather have set it (render.js:404-429, :461-): its own PLACE_LIGHT row, and for a place with
 * weather of its own (PLACE_WEATHER: the field's driven overcast) the fog, the fog's colour (the background), the sun and the sky's opacity
 * as applyWeather puts them.
 */
export function lightOf(place) {
  const own = PLACE_LIGHT[place] ?? PLACE_LIGHT.ring;
  const weather = PLACE_WEATHER[place] ?? null;
  const fog = weather?.fog ?? own.fog;
  const mist = weather?.sky ?? 0;
  return {
    background: weather?.fog && weather.colour !== undefined ? weather.colour : own.background,
    fogNear: fog[0], fogFar: fog[1],
    key: own.key, keyIntensity: own.keyIntensity, rim: own.rim,
    sun: (own.sun ?? 0) * (weather?.sun ?? 1),
    hemi: own.hemi ?? 0.62,
    keyCasts: !own.sun,
    far: weather?.fog ? weather.fog[1] + WEATHER_FAR_MARGIN : own.far ?? CAMERA_FAR,
    skyOpacity: 1 - 0.8 * mist,
  };
}

// ---- the ring (render.js buildRing, :2379-2422) -------------------------------------------------------------------------------------

/** three's Euler 'XYZ' (the default) applied to a vector: R = Rx * Ry * Rz, so z first. */
export function eulerXYZ(v, [ex, ey, ez]) {
  let [x, y, z] = v;
  [x, y] = [x * Math.cos(ez) - y * Math.sin(ez), x * Math.sin(ez) + y * Math.cos(ez)];
  [x, z] = [x * Math.cos(ey) + z * Math.sin(ey), -x * Math.sin(ey) + z * Math.cos(ey)];
  [y, z] = [y * Math.cos(ex) - z * Math.sin(ex), y * Math.sin(ex) + z * Math.cos(ex)];
  return [x, y, z];
}

/**
 * The ring's pieces in the order buildRing adds them. kind 0 box (size), 1 cylinder (radius, length, axis: its y turned by the mesh's rotation),
 * 2 disc (radius, lying flat), 3 plane (size, lying flat). `p` the mesh's position.
 */
export function ringParts() {
  const half = WORLD_RING_HALF + 0.2;
  const parts = [];
  const box = (size, p, colour) => parts.push({ kind: 0, p, size, radius: 0, axis: [0, 1, 0], colour, metal: 0 });
  box([half * 2 + 0.6, 0.4, half * 2 + 0.6], [0, -0.2, 0], 0x9aa7b8);
  parts.push({ kind: 2, p: [0, 0.002, 0], size: [0, 0, 0], radius: 0.9, axis: [0, 1, 0], colour: 0x8592a6, metal: 0 });
  box([half * 2 + 0.7, 1.1, half * 2 + 0.7], [0, -0.95, 0], 0x171a24);
  parts.push({ kind: 3, p: [0, -1.5, 0], size: [40, 40, 0], radius: 0, axis: [0, 1, 0], colour: 0x0e1018, metal: 0 });
  const corners = [[half, half, 0xd8d8d8], [-half, half, CORNER_COLORS.red], [-half, -half, 0xd8d8d8], [half, -half, CORNER_COLORS.blue]];
  for (const [x, z, colour] of corners) {
    parts.push({ kind: 1, p: [x, 0.72, z], size: [0, 1.45, 0], radius: 0.06, axis: [0, 1, 0], colour: 0x9ea3ad, metal: 0.6 });
    box([0.16, 1.05, 0.16], [x * 0.985, 0.85, z * 0.985], colour);
  }
  for (const height of [0.42, 0.82, 1.22]) {
    for (let side = 0; side < 4; side += 1) {
      const [ax, az] = corners[side];
      const [bx, bz] = corners[(side + 1) % 4];
      const length = Math.hypot(bx - ax, bz - az);
      const axis = eulerXYZ([0, 1, 0], [0, Math.atan2(-(bz - az), bx - ax), Math.PI / 2]);
      parts.push({ kind: 1, p: [(ax + bx) / 2, height, (az + bz) / 2], size: [0, length, 0], radius: 0.022, axis, colour: 0xeeeeee, metal: 0 });
    }
  }
  return parts;
}

// ---- the open plains and the field ---------------------------------------------------------------------------------------------------

/** render.js OPEN_PLAINS.sarhu, its home floor and the wider floor's reach (buildOpenPlain, :1148-1189). */
export function plainOf(key, arena) {
  const spec = OPEN_PLAINS[key];
  const home = PLACE_ARENAS_HOME[key];
  const outX = Math.max(0, arena.halfX - home.halfX);
  const outZ = Math.max(0, arena.halfZ - home.halfZ);
  return {
    outX, outZ,
    planeX: 150 + 2 * outX, planeZ: 150 + 2 * outZ,
    ground: spec.ground, hills: spec.hills, litter: spec.litter,
    litterSeed: key.length * 7 + 3,
    litterHalf: [55 + outX, 45 + outZ],
  };
}

/** The field's ground, rail and litter numbers (buildField, :985-1027). */
export function fieldOf(arena) {
  return {
    planeX: 140 + 2 * arena.halfX, planeZ: 140 + 2 * arena.halfZ,
    ground: { base: '#6a8a40', strokes: 22000, repeat: [8, 8] },
    trackX: arena.halfX * 1.7, trackZ: arena.halfZ * 0.9,
    litterSeed: 59, litter: { grass: 0x5e7a3a, stone: 0x6e6a62, tufts: 1400, stones: 90 },
    litterHalf: [arena.halfX + 12, arena.halfZ + 10],
  };
}

/** fieldLitter's spots (render.js:971-982): the tufts' then the stones', one generator. */
export function litterSpots(seed, keep, { tufts, stones, half }) {
  const random = scatterRandom(seed);
  return { tufts: fieldSpots(random, tufts, half, keep, [0.7, 1.3]), stones: fieldSpots(random, stones, half, keep, [0.5, 1.8]) };
}

/** The far hills of a place, one generator given (the JS's is Math.random: unseeded). [x, y, z, radius, scaleY] a hill. */
export function hillSpots(hills, outX, outZ, random) {
  const spots = [];
  for (let index = 0; index < hills.count; index += 1) {
    const angle = ((index + 0.5) / hills.count) * Math.PI * 2;
    const radius = hills.radius[0] + random() * (hills.radius[1] - hills.radius[0]);
    const scaleY = hills.height[0] + random() * (hills.height[1] - hills.height[0]);
    spots.push([Math.cos(angle) * (hills.distance[0] + outX), -0.5, Math.sin(angle) * (hills.distance[1] + outZ), radius, scaleY]);
  }
  return spots;
}

/** buildField's twelve hills (:1018-1025). */
export function fieldHillSpots(arena, random) {
  const spots = [];
  for (let index = 0; index < 12; index += 1) {
    const angle = (index / 12) * Math.PI * 2;
    const radius = 12 + random() * 8;
    const scaleY = 0.22 + random() * 0.18;
    spots.push([Math.cos(angle) * (arena.halfX + 22), -0.5, Math.sin(angle) * (arena.halfZ + 30), radius, scaleY]);
  }
  return spots;
}

/** props/plains.js plainsRidge (:256-267): a half sphere of radius 1 scaled and set beyond -z. */
export function ridgeOf({ halfX, halfZ }) {
  const spec = { rise: 9, back: 26, width: 30, colour: 0x7a8a48 };
  return { scale: [halfX * 1.6 + 40, spec.rise, spec.width], p: [0, -0.3, -(halfZ + spec.back + spec.width * 0.3)], colour: spec.colour };
}

// ---- the field's rail (props/rural.js ruralFieldRail, :1285-1329) ----------------------------------------------------------------------

/**
 * The posts and rails as the source lays them out, with its random calls in its order: each post (x, z, turn, tiltX, tiltZ, grey), each stick
 * (a, b, roll, grey) of the two a rail is cut in.
 */
export function railOf({ halfX, halfZ, spacing = 4, top = 0.9 }) {
  const random = ruralRandom(907);
  const posts = [];
  const sticks = [];
  const sides = [[2 * halfX, 0, -halfZ, 0], [2 * halfX, 0, halfZ, 0], [2 * halfZ, -halfX, 0, Math.PI / 2], [2 * halfZ, halfX, 0, Math.PI / 2]];
  const done = new Set();
  for (const [length, cx, cz, turn] of sides) {
    const here = [];
    for (let at = -length / 2; at <= length / 2 + 1e-6; at += spacing) here.push([cx + (turn ? 0 : at), 0, cz + (turn ? at : 0)]);
    for (const post of here) {
      const key = `${post[0].toFixed(2)},${post[2].toFixed(2)}`;
      if (done.has(key)) continue;
      done.add(key);
      const yaw = turn + (random() < 0.5 ? 0 : Math.PI) + (random() - 0.5) * 0.15;
      const tiltX = (random() - 0.5) * 0.04;
      const tiltZ = (random() - 0.5) * 0.04;
      const grey = 0.85 + random() * 0.25;
      posts.push({ x: post[0], z: post[2], yaw, tiltX, tiltZ, grey });
    }
    for (let k = 0; k < here.length - 1; k += 1) {
      for (const height of [top - 0.43, top]) {
        const a = [...here[k]];
        const b = [...here[k + 1]];
        a[1] = height + (random() - 0.5) * 0.03;
        b[1] = height + (random() - 0.5) * 0.03;
        const d = [b[0] - a[0], b[1] - a[1], b[2] - a[2]];
        const l = Math.hypot(...d);
        const along = d.map((v) => (v / l) * 0.05);
        for (let i = 0; i < 3; i += 1) { a[i] -= along[i]; b[i] += along[i]; }
        const mid = [0, 1, 2].map((i) => a[i] + (b[i] - a[i]) * 0.5);
        mid[1] -= 0.02 + random() * 0.02;
        const grey = 0.9 + random() * 0.2;
        const roll = (random() - 0.5) * 0.2;
        sticks.push({ a, b: mid, roll, grey }, { a: mid, b, roll, grey });
      }
    }
  }
  return { posts, sticks };
}

// ---- three's sphere grid (SphereGeometry), written out ------------------------------------------------------------------------------------

/** SphereGeometry(radius, widthSegments, heightSegments, phiStart, phiLength, thetaStart, thetaLength): positions, uvs, indices (r128 and later alike). */
export function sphere(radius, widthSegments, heightSegments, phiStart = 0, phiLength = Math.PI * 2, thetaStart = 0, thetaLength = Math.PI) {
  const thetaEnd = Math.min(thetaStart + thetaLength, Math.PI);
  const grid = [];
  const positions = [];
  const uvs = [];
  const indices = [];
  let index = 0;
  for (let iy = 0; iy <= heightSegments; iy += 1) {
    const row = [];
    const v = iy / heightSegments;
    let uOffset = 0;
    if (iy === 0 && thetaStart === 0) uOffset = 0.5 / widthSegments;
    else if (iy === heightSegments && thetaEnd === Math.PI) uOffset = -0.5 / widthSegments;
    for (let ix = 0; ix <= widthSegments; ix += 1) {
      const u = ix / widthSegments;
      positions.push(
        -radius * Math.cos(phiStart + u * phiLength) * Math.sin(thetaStart + v * thetaLength),
        radius * Math.cos(thetaStart + v * thetaLength),
        radius * Math.sin(phiStart + u * phiLength) * Math.sin(thetaStart + v * thetaLength),
      );
      uvs.push(u + uOffset, 1 - v);
      row.push(index);
      index += 1;
    }
    grid.push(row);
  }
  for (let iy = 0; iy < heightSegments; iy += 1) {
    for (let ix = 0; ix < widthSegments; ix += 1) {
      const a = grid[iy][ix + 1];
      const b = grid[iy][ix];
      const c = grid[iy + 1][ix];
      const d = grid[iy + 1][ix + 1];
      if (iy !== 0 || thetaStart > 0) indices.push(a, b, d);
      if (iy !== heightSegments - 1 || thetaEnd < Math.PI) indices.push(b, c, d);
    }
  }
  return { positions, uvs, indices };
}

/** The places of the pilots and how the page draws each: the key the replay records, and what to build. */
export const PILOT_PLACES = ['ring', 'field', 'sarhu'];
