// The golden of slice L3 (grass, trees and rocks of the official look, unity/Assets/Hacs/Viewer/Env/Plants): what the JS page plants and builds, as numbers.
// Node 22, no change to src/.
//
//   node unity/Tools~/golden/plants.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/plants.json
//   node unity/Tools~/golden/plants.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// It runs the source's own functions (src/env/trees.js, grass.js, terrain.js, lie.js, noise.js, config.js are imported as they are) on the places of the
// pilot fights and a few more:
//   - fieldClear: the field (the mounted pilot's arena, 40 x 24) under its own evening (sun 7 degrees up);
//   - sarhuClear / sarhuMist: Sarhu (the battle's arena, 34.25 x 15) under the field's evening, and under the level's mist (the place's `other` day: the
//     sun 34 degrees up: index.js envPlaceDay);
//   - fieldPrints: the field again with three things standing on the ground (footprints), which the page reads off the built place;
//   - meadow (outcrops and a falling land) and sengoku (a ride and its standards, mist and a low sun), small arenas of their own.
// For each: the trees and rocks planted (envPlantTrees, envPlantRocks), each tree's crown (envTreeCrown), the shadows laid on the near map
// (envTreeShadows, envRockShadows), the skyline strip (envBuildSkyline), a battle's wood edges (envPlantWoodEdges, on synthetic walls), and what
// is built from them: the cards and wood of the trees by band (envBuildTrees), the rocks' mesh (envBuildRocks), and the grass rings' roots (envBuildGrass).
// Where the JS calls three.js the arithmetic is written out (plantsthree.mjs: Color, the instanced attributes, IcosahedronGeometry as r128's
// PolyhedronGeometry has it; threelite.mjs's CylinderGeometry and BufferGeometry), and Math.sin and Math.cos are rounded as Chrome's are (installPageMath).
// Not here: the leaf atlas (painted on a canvas: the page bakes it, see the L3 report), and the height field's near-map use (L2).

import { createHash } from 'node:crypto';
import { join } from 'node:path';
import { root, load, f64 } from './run.mjs';
import { writeGeneratedFile } from '../genfile.mjs';
import { makeDocument, makeThree } from '../plantsthree.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'plants.json');

globalThis.THREE = makeThree();
globalThis.document = makeDocument();

const { ENV, ENV_TREES, PLACE_ENV } = await load('src/env/config.js');
const trees = await load('src/env/trees.js');
const grass = await load('src/env/grass.js');
const terrain = await load('src/env/terrain.js');
const lie = await load('src/env/lie.js');
const noise = await load('src/env/noise.js');
const air = await load('src/env/air.js');

const kindNames = Object.keys(ENV_TREES);
const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values));
const sha = (typed) => createHash('sha256').update(Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength)).digest('hex');

// An instance array of the build: its length, a digest of its bytes, the whole of it when it is small, else its head and a stride's worth.
const SAMPLE_STRIDE = 251;
function array(typed, whole) {
  const out = { n: typed.length, sha: sha(typed) };
  if (whole) out.all = b64(typed);
  else {
    out.head = b64(typed.subarray(0, 2048));
    const picks = [];
    for (let at = 7; at < typed.length; at += SAMPLE_STRIDE) picks.push(typed[at]);
    out.sample = b64(Float32Array.from(picks));
  }
  return out;
}

// A list of records of `per` values: the whole of it when it is under LIST_WHOLE bytes, else its digest, its first HEAD records and its last TAIL records.
const LIST_WHOLE = 300000;
const HEAD = 300;
const TAIL = 150;
function list(typed, per) {
  if (typed.byteLength <= LIST_WHOLE) return { per, all: b64(typed) };
  const records = typed.length / per;
  return { per, records, sha: sha(typed), head: b64(typed.subarray(0, HEAD * per)), tail: b64(typed.subarray((records - TAIL) * per)) };
}

const HALF = (half) => ({ halfX: half[0], halfZ: half[1] });

// The cases. `keep` is the place's scenery keepOut (src/scenery.js PLACE_SCENERY), whose floor-wide version index.js makes: max(keepOut, floor + 2).
const CASES = [
  { name: 'fieldClear', place: 'field', half: [40, 24], keep: [32, 22], day: null, build: true, grass: true },
  { name: 'sarhuClear', place: 'sarhu', half: [34.25, 15], keep: [32, 22], day: null, build: true },
  { name: 'sarhuMist', place: 'sarhu', half: [34.25, 15], keep: [32, 22], day: 'other', build: false },
  {
    name: 'fieldPrints', place: 'field', half: [40, 24], keep: [32, 22], day: null, build: false,
    prints: [{ x: 60, z: 10, halfX: 2, halfZ: 3, top: 2.5 }, { x: -80, z: -40, halfX: 1, halfZ: 1, top: 4 }, { x: 130, z: 5, halfX: 6, halfZ: 4, top: 7 }],
  },
  { name: 'meadow', place: 'meadow', half: [9, 7], keep: [13, 11], day: null, build: false },
  { name: 'sengoku', place: 'sengoku', half: [11, 7], keep: [20, 12.5], day: null, build: true },
];

// The walls of a battle's wood edge, as fieldworks gives them (a, b, u, length), for envPlantWoodEdges.
const WALLS = [
  { kind: 'wood', a: [-30, 40], b: [30, 40], u: [1, 0], length: 60 },
  { kind: 'wood', a: [50, -20], b: [50, 20], u: [0, 1], length: 40 },
  { kind: 'wood', a: [-45, 30], b: [-45, -10], u: [0, -1], length: 40 },
];

function sunOf(own) {
  const key = own.night?.moon ?? own.sun;
  return air.envSunWay(key);
}

function probesFor(name, own, keepOut) {
  // A few points of each pure function the planting calls, so a mismatch is found at the function and not only in a list of trees.
  const points = [];
  for (let i = 0; i < 12; i += 1) {
    const angle = i * 0.7;
    const radius = 3 + i * i * 6.5;
    points.push([Math.cos(angle) * radius, Math.sin(angle) * radius]);
  }
  points.push([0, 0], [keepOut[0] - 0.5, 0], [keepOut[0] + 2.9, 0], [keepOut[0] + 3.1, 0], [0, keepOut[1] + 20], [-keepOut[0] - 40, keepOut[1] + 6], [1500, 1500], [-2600, 400], [4000, -3500]);
  return points;
}

function make() {
  const cases = [];
  for (const spec of CASES) {
    const base = PLACE_ENV[spec.place];
    const own = spec.day === 'other' ? { ...base, ...base.other } : base;
    const arena = HALF(spec.half);
    const keepOut = [Math.max(spec.keep[0], arena.halfX + 2), Math.max(spec.keep[1], arena.halfZ + 2)];
    const field = lie.envLieOf(spec.place, arena);
    const height = terrain.envHeightField(own.terrain, keepOut, field);
    const sun = sunOf(own);
    const prints = spec.prints ?? [];
    const planted = trees.envPlantTrees({ place: own, height, sun, keepOut, footprints: prints });
    const rocks = trees.envPlantRocks({ place: own, height, sun, keepOut, footprints: prints });
    const crowns = planted.map((tree) => trees.envTreeCrown(tree));
    const treeShadows = trees.envTreeShadows(planted, sun);
    const rockShadows = trees.envRockShadows(rocks, sun);
    const shadowRecord = (shadow) => [
      shadow.radius === undefined ? 0 : 1, shadow.x, shadow.z, shadow.toX ?? 0, shadow.toZ ?? 0, shadow.half ?? 0, shadow.tall ?? 0,
      shadow.radius ?? 0, shadow.depth ?? 0, shadow.sunX ?? 0, shadow.sunZ ?? 0, shadow.stretch ?? 0,
      shadow.over ? 1 : 0, shadow.over?.x ?? 0, shadow.over?.z ?? 0, shadow.over?.radius ?? 0,
    ];
    const skyline = trees.envBuildSkyline(planted, prints);
    const skylineBytes = skyline.args[0];
    const edges = trees.envPlantWoodEdges({ place: own, walls: WALLS, height, sun });

    const probes = probesFor(spec.name, own, keepOut);
    const record = {
      name: spec.name,
      place: spec.place,
      day: spec.day ?? 'own',
      halfX: arena.halfX,
      halfZ: arena.halfZ,
      keepOut,
      sunAzimuth: (own.night?.moon ?? own.sun).azimuth,
      sunElevation: (own.night?.moon ?? own.sun).elevation,
      sun: f64s(sun),
      footprints: f64s(prints.flatMap((p) => [p.x, p.z, p.halfX, p.halfZ, p.top])),
      probes: f64s(probes.flat()),
      heights: f64s(probes.map(([x, z]) => height(x, z))),
      woods: f64s(probes.map(([x, z]) => terrain.envWoodsAt(x, z, own.terrain.seed))),
      sunPast: f64s(probes.map(([x, z]) => terrain.envSunPast(height, sun, x, height(x, z) + 6, z))),
      lieCells: field ? field.cells : [0, 0],
      lieBase: f64(field ? field.base : 0),
      trees: {
        count: planted.length,
        kind: list(Uint8Array.from(planted.map((tree) => kindNames.indexOf(tree.kind))), 1),
        data: list(Float64Array.from(planted.flatMap((tree) => [tree.x, tree.y, tree.z, tree.height, tree.lit])), 5),
        crown: list(Float64Array.from(crowns.flatMap((crown) => [crown.wide, crown.tall, crown.at, crown.taper])), 4),
      },
      rocks: {
        count: rocks.length,
        form: list(Uint8Array.from(rocks.map((rock) => rock.form)), 1),
        data: list(Float64Array.from(rocks.flatMap((rock) => [rock.x, rock.y, rock.z, rock.size, rock.turn, rock.lit])), 6),
      },
      treeShadows: { count: treeShadows.length, data: list(Float64Array.from(treeShadows.flatMap(shadowRecord)), 16) },
      rockShadows: { count: rockShadows.length, data: list(Float64Array.from(rockShadows.flatMap(shadowRecord)), 16) },
      skyline: b64(skylineBytes),
      edges: {
        count: edges.length,
        kind: list(Uint8Array.from(edges.map((tree) => kindNames.indexOf(tree.kind))), 1),
        data: list(Float64Array.from(edges.flatMap((tree) => [tree.x, tree.y, tree.z, tree.height, tree.lit])), 5),
      },
    };

    if (spec.build) {
      // The page binds trees to bands by their distance, and builds one crown mesh a non-empty band, with a trunk mesh after it where the band draws wood.
      const group = trees.envBuildTrees({ place: own, trees: planted });
      const bandSpec = ENV.trees.bands;
      const filled = bandSpec.map((band, order) => ({ order, band, has: planted.some((tree) => bandSpec.findIndex((entry) => Math.hypot(tree.x, tree.z) <= entry.to) === order) })).filter((entry) => entry.has);
      let mesh = 0;
      record.bands = filled.map(({ order, band }) => {
        const crowns_ = group.children[mesh++];
        const attributes = crowns_.geometry.attributes;
        const entry = {
          order,
          cards: crowns_.userData.envFull,
          grow: f64(crowns_.userData.envCard),
          aTree: array(attributes.aTree.array),
          aCard: array(attributes.aCard.array),
          aShell: array(attributes.aShell.array),
          aTint: array(attributes.aTint.array),
        };
        if (band.trunk) {
          const wood = group.children[mesh++];
          const w = wood.geometry.attributes;
          entry.woods = wood.geometry.instanceCount;
          entry.bTree = array(w.aTree.array);
          entry.bFrom = array(w.aFrom.array);
          entry.bTo = array(w.aTo.array);
          entry.bBark = array(w.aBark.array);
          entry.tubePosition = array(wood.geometry.attributes.position.array, true);
          entry.tubeIndex = b64(Uint32Array.from(wood.geometry.index.array));
        }
        return entry;
      });
      if (mesh !== group.children.length) throw new Error(`${spec.name}: ${group.children.length} meshes built, ${mesh} accounted for`);
      // The masses of each tree (set by the build): the first trees', to pin envCrownMasses itself.
      record.masses = f64s(planted.slice(0, 40).flatMap((tree) => (tree.masses ? [tree.masses.length, ...tree.masses.flatMap((m) => [m.x, m.y, m.z, m.radius, m.flat, ...m.from])] : [0])));
      record.massesTrees = Math.min(40, planted.length);

      const rockMesh = trees.envBuildRocks({ place: own, rocks, height });
      const g = rockMesh.geometry.attributes;
      record.rockMesh = {
        vertices: g.position.array.length / 3,
        position: array(g.position.array),
        aRock: array(g.aRock.array),
        aUp: array(g.aUp.array),
        normal: array(g.normal.array),
      };
    }

    if (spec.grass) {
      const group = grass.envBuildGrass({ place: own, map: { value: null, cover: null } });
      record.grass = group.children.map((mesh) => ({
        count: mesh.userData.envFull,
        width: mesh.userData.envWidth,
        roots: array(mesh.geometry.attributes.aRoot.array),
        blade: array(mesh.geometry.attributes.aBlade.array, true),
        index: b64(Uint32Array.from(mesh.geometry.index.array)),
      }));
    }
    cases.push(record);
  }

  // The random and the noise they stand on, for each seed the planting uses.
  const randoms = [23 * 977 + 3, 23 * 1553 + 11, 23 * 131 + 7, 4242, 0, 1].map((seed) => {
    const draw = noise.envRandom(seed);
    return { seed, draws: f64s(Array.from({ length: 16 }, () => draw())) };
  });
  const lattice = [];
  for (let i = 0; i < 24; i += 1) lattice.push([i * 3.17 - 20.3, i * -1.93 + 8.1]);
  const noises = {
    xz: f64s(lattice.flat()),
    value: f64s(lattice.map(([x, z]) => noise.envValueNoise(x, z, 923))),
    fbm: f64s(lattice.map(([x, z]) => noise.envFbm(x / 7, z / 7, 913, 3, false))),
    ridge: f64s(lattice.map(([x, z]) => noise.envFbm(x / 9, z / 9, 37, 5, true))),
  };

  // Math.sin as the page gives it (correctly rounded), at the hash of envTreeCrown's kind of argument and elsewhere.
  const sinAt = [];
  for (let i = 0; i < 40; i += 1) sinAt.push((i % 2 ? -1 : 1) * (i * 977.31 + 3.7 + i * i * 0.113));
  sinAt.push(0.5, 1, 2, 3, 7.5, -0.6853981633974483, 1e-5, 12345.678, 64000.123, 1.5707963267948966, 3.141592653589793, 4.71238898038469);
  const sins = { at: f64s(sinAt), value: f64s(sinAt.map((x) => Math.sin(x))), cos: f64s(sinAt.map((x) => Math.cos(x))) };

  return {
    version: 1,
    sins,
    source: 'unity/Tools~/golden/plants.mjs',
    kinds: kindNames,
    randoms,
    noises,
    atlas: { atlas: ENV.trees.atlas, tile: ENV.trees.tile, leaves: ENV.trees.leaves },
    cases,
  };
}

const text = `${JSON.stringify(make(), null, 1)}\n`;
const ok = writeGeneratedFile(OUT, text, { generator: 'golden/plants.mjs', label: 'plants.json' });
console.log(`plants.json: ${text.length} bytes, ${ok ? 'up to date' : 'DIFFERENT or missing'}`);
process.exit(ok ? 0 : 1);
