// The golden of slice G8 (the places of the pilot fights, unity/Assets/Hacs/Viewer/Place): what the JS page draws in the ring (duel, staff,
// 2v2), on the open field (mounted) and at Sarhu (sarhu60), as numbers. Node 22, no change to src/.
//
//   node unity/Tools~/golden/arena.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/arena.json
//   node unity/Tools~/golden/arena.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// The page draws these places with the classic ('toon') look's own builders (render.js buildRing, buildField, buildOpenPlain: scenery.js
// `current`); the realistic look's open air (env/) draws the field and Sarhu from its own land, sky, grass and trees, and is not ported (the
// report says so). What is run, all read from the source's own text (placegeom.mjs) so a change there changes this file:
//   - PLACE_LIGHT, PLACE_WEATHER, CORNER_COLORS, OPEN_PLAINS, the light rig's own lines (createScene);
//   - scatterRandom and fieldSpots (render.js) for the litter's tufts and stones; ruralRandom (props/rural.js) for the field's rail;
//   - the day sky's gradient stops (daySky).
// Where the source calls three.js the arithmetic is written out (placegeom.mjs): the ring's Euler, the field rail's layout, SphereGeometry.
// The places and arenas are those of the five recorded pilots (unity/Assets/Hacs/Viewer/Replays/*.bytes, HRPL v3). What cannot be run here:
// the painted canvas textures (the ground's speckle, the sky's cloud) use Math.random and a 2D canvas, and the far hills' radii and heights
// use Math.random: the C# paints and draws them from a seeded generator (the pixels are matched by eye, the stripes' recipe is the source's).

import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { root } from './run.mjs';
import { writeGeneratedFile } from '../genfile.mjs';
import * as G from '../placegeom.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'arena.json');
const REPLAYS = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Replays');
const PILOTS = ['duel', 'staff', '2v2', 'mounted', 'sarhu60'];
/** The seed the C# draws the far hills' radii and heights from (the JS's are Math.random). */
const HILL_SEED = 1;

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values));
const u32s = (values) => b64(Uint32Array.from(values));

/** The header of a pilot replay: its place and arena (replay.mjs documents the format). */
function header(key) {
  const raw = gunzipSync(readFileSync(join(REPLAYS, `${key}.bytes`)));
  let at = 4;
  const version = raw.readUInt16LE(at); at += 4 + 4 + 2 + 4 + 4;
  const str = () => { const n = raw[at]; const s = raw.toString('utf8', at + 1, at + 1 + n); at += 1 + n; return s; };
  str(); str();
  const halfX = raw.readFloatLE(at); const halfZ = raw.readFloatLE(at + 4); const ring = raw[at + 8] !== 0;
  at += 4 + 4 + 1 + 4 + 4 + 4;
  const features = raw.readUInt16LE(at); at += 2 + features * (1 + 12 + 12 + 4 + 4);
  const place = version >= 5 ? str() : null;
  return { key, version, halfX, halfZ, ring, features, place };
}

function sphereJson(radius, w, h, phiStart, phiLength, thetaStart, thetaLength) {
  const s = G.sphere(radius, w, h, phiStart, phiLength, thetaStart, thetaLength);
  return { radius, w, h, thetaLength, positions: f64s(s.positions), uvs: f64s(s.uvs), indices: u32s(s.indices) };
}

/** daySky's gradient stops, read from the source's text: [position, colour] a stop. */
function daySkyStops() {
  const text = G.renderText();
  const at = text.indexOf('function daySky()');
  const body = text.slice(at, at + text.slice(at).search(/\r?\n\}\r?\n/));
  const stops = [...body.matchAll(/gradient\.addColorStop\(([0-9.]+), '#([0-9a-f]{6})'\)/g)].map((m) => [Number(m[1]), parseInt(m[2], 16)]);
  const radius = Number(/SphereGeometry\((\d+), 32, 16\)/.exec(body)[1]);
  return { stopAt: stops.map((s) => s[0]), stopColour: stops.map((s) => s[1]), radius };
}

const litterJson = (seed, keep, litter, half) => {
  const spots = G.litterSpots(seed, keep, { tufts: litter.tufts, stones: litter.stones, half });
  return {
    seed, tufts: litter.tufts, stones: litter.stones, grass: litter.grass, stone: litter.stone, half,
    tuftSpots: f64s(spots.tufts.flat()), stoneSpots: f64s(spots.stones.flat()),
  };
};

function make() {
  const pilots = PILOTS.map(header);
  const lights = G.PILOT_PLACES.map((place) => ({ place, ...G.lightOf(place) }));
  const ring = G.ringParts();
  const parts = {
    kinds: ring.map((p) => p.kind), pos: f64s(ring.flatMap((p) => p.p)), size: f64s(ring.flatMap((p) => p.size)), radius: f64s(ring.map((p) => p.radius)),
    axis: f64s(ring.flatMap((p) => p.axis)), colour: ring.map((p) => p.colour), metal: f64s(ring.map((p) => p.metal)),
  };

  // The field of the mounted pilot and the Sarhu of the battle: built as setPlace builds them, for the arena the pilot is fought on.
  const mounted = pilots.find((p) => p.key === 'mounted');
  const fieldArena = { halfX: mounted.halfX, halfZ: mounted.halfZ };
  const field = G.fieldOf(fieldArena);
  const rail = G.railOf(fieldArena);
  const sarhuPilot = pilots.find((p) => p.key === 'sarhu60');
  const sarhuArena = { halfX: sarhuPilot.halfX, halfZ: sarhuPilot.halfZ };
  const plain = G.plainOf('sarhu', sarhuArena);
  const ridge = G.ridgeOf(sarhuArena);
  const hillsOf = (spots) => ({ spots: f64s(spots.flat()) });

  return {
    version: 1,
    source: 'unity/Tools~/golden/arena.mjs',
    hillSeed: HILL_SEED,
    pilots,
    rig: G.RIG,
    lights,
    ring: { half: G.WORLD_RING_HALF + 0.2, parts },
    sky: { ...daySkyStops(), dome: sphereJson(52, 32, 16, 0, Math.PI * 2, 0, Math.PI) },
    hemisphere: sphereJson(1, 32, 10, 0, Math.PI * 2, 0, Math.PI / 2),
    hillSphere: sphereJson(1, 16, 8, 0, Math.PI * 2, 0, Math.PI / 2),
    field: {
      arena: fieldArena, planeX: field.planeX, planeZ: field.planeZ, trackX: field.trackX, trackZ: field.trackZ, base: field.ground.base, strokes: field.ground.strokes, repeat: field.ground.repeat,
      litter: litterJson(field.litterSeed, fieldArena, field.litter, field.litterHalf),
      hills: hillsOf(G.fieldHillSpots(fieldArena, G.scatterRandom(HILL_SEED))),
      rail: {
        posts: f64s(rail.posts.flatMap((p) => [p.x, p.z, p.yaw, p.tiltX, p.tiltZ, p.grey])),
        sticks: f64s(rail.sticks.flatMap((s) => [...s.a, ...s.b, s.roll, s.grey])),
      },
    },
    sarhu: {
      arena: sarhuArena, outX: plain.outX, outZ: plain.outZ, planeX: plain.planeX, planeZ: plain.planeZ, base: plain.ground.base, speckle: plain.ground.speckle.flat(), strokes: plain.ground.strokes, repeat: plain.ground.repeat,
      hillColour: plain.hills.colour, hillCount: plain.hills.count,
      litter: litterJson(plain.litterSeed, sarhuArena, plain.litter, plain.litterHalf),
      hills: hillsOf(G.hillSpots(plain.hills, plain.outX, plain.outZ, G.scatterRandom(HILL_SEED))),
      ridge: { scale: ridge.scale, p: ridge.p, colour: ridge.colour },
    },
  };
}

const json = make();
const text = `${JSON.stringify(json, null, 1)}\n`;
const ok = writeGeneratedFile(OUT, text, { generator: 'golden/arena.mjs', label: 'arena.json' });
if (!existsSync(OUT) && !ok) process.exit(1);
console.log(`arena.json: ${text.length} bytes, ${ok ? 'up to date' : 'DIFFERENT or missing'}`);
process.exit(ok ? 0 : 1);
