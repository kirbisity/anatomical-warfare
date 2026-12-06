// The golden of slice P1's Sekigahara camps (unity/Assets/Hacs/Viewer/Showcase/Camps): what the JS page lays out for the camps of the sengoku place, as numbers. Node 22, no change to src/.
//
//   node unity/Tools~/golden/camps.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/camps.json
//   node unity/Tools~/golden/camps.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// What is run, the source's own code: props/rural.js ruralSengokuCamps, called as render.js buildSengoku calls it (lines 1503-1513) for the duel-sengoku arena (PLACE_ARENAS.sengoku, 11 by 7 m),
// on threelite.mjs (the recorder's three.js) with one method it lacks (Matrix4.makeRotationFromQuaternion = compose(0, q, 1), Box3.getSize: three's own). Every rod (a bamboo pole, a rope's
// link, a palisade cane or rail, a nobori's pole and crossbar) and every box (a cord lashing, a nobori's loop) the call makes is recorded as it is left (the cylinders' and boxes' constructors are
// wrapped to keep them): the rods by their two ends, radii and sides, the boxes by size, centre and axes, both with the colour tint painted on them; the cloth grids (the curtains' and the
// nobori's) as the page's grid function leaves them, before the curtain's turn and the nobori's matrix are put on. The frames: a curtain's grid is in the curtain's own (its length along x; the
// page turns it a quarter about y and puts it at x = side * curtainX), a nobori's grid, loops are in the nobori's own (pole up y at its origin, cloth out along -x; the page puts it at
// (x, 0, z) turned about y by PI / 2 + side * 0.25), and every rod is in the place's frame. Nothing here is random: the page seeds every one of these (ruralRandom(77), (900 + ...)).

import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { createHash } from 'node:crypto';
import { root } from './run.mjs';
import { CHECK, writeGeneratedFile } from '../genfile.mjs';

const lite = await import(pathToFileURL(join(root, 'unity', 'Tools~', 'threelite.mjs')).href);
const three = lite.makeThree();
globalThis.THREE = three;
globalThis.document = lite.makeDocument();
lite.restoreNodeMath();
three.Matrix4.prototype.makeRotationFromQuaternion ??= function (q) { return this.compose(new three.Vector3(), q, new three.Vector3(1, 1, 1)); };
three.Box3.prototype.getSize ??= function (target) { return target.set(this.max.x - this.min.x, this.max.y - this.min.y, this.max.z - this.min.z); };

// the recording: every cylinder and box made, and every grid (an indexed BufferGeometry that has its normals computed), in the order made
const cylinders = [];
const boxes = [];
const grids = [];
const BaseCylinder = three.CylinderGeometry;
const BaseBox = three.BoxGeometry;
three.CylinderGeometry = class extends BaseCylinder { constructor(...args) { super(...args); this.made = args; cylinders.push(this); } };
three.BoxGeometry = class extends BaseBox { constructor(...args) { super(...args); this.made = args; boxes.push(this); } };
const computeNormals = three.BufferGeometry.prototype.computeVertexNormals;
three.BufferGeometry.prototype.computeVertexNormals = function () {
  if (this.constructor === three.BufferGeometry && this.index && !this.gridSeen) { this.gridSeen = true; grids.push(this); }
  return computeNormals.call(this);
};

const { ruralSengokuCamps } = await import(pathToFileURL(join(root, 'src', 'props', 'rural.js')).href);

// render.js buildSengoku :1503-1513 for the floor fought on (the sengoku place's own, 11 by 7 m)
const arena = { halfX: 11, halfZ: 7 };
const art = () => ({ image: {}, isTexture: true });
const sides = [[-1, '#b3161b'], [1, '#1f3f8a']];
const banners = (side) => Array.from({ length: 7 }, (_, index) => [side * (arena.halfX + 1.4 + (index % 2) * 0.8), (index - 3) * (arena.halfZ + 2) / 3]);
const args = { sides, curtainX: arena.halfX + 3.5, curtainArt: art, bannerArt: art, banners, palisadeZ: [-(arena.halfZ + 2.5), arena.halfZ + 2.5], curtainLength: 2 * arena.halfZ, palisadeSpan: arena.halfX };
const group = ruralSengokuCamps(args);

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const sha = (typed) => createHash('sha256').update(Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength)).digest('hex');
const colourOf = (geometry) => {
  const c = geometry.attributes.color;
  return c ? [c.getX(0), c.getY(0), c.getZ(0)] : [1, 1, 1];
};
const centroid = (position, from, count) => {
  const sum = [0, 0, 0];
  for (let i = from; i < from + count; i += 1) { sum[0] += position.getX(i); sum[1] += position.getY(i); sum[2] += position.getZ(i); }
  return sum.map((v) => v / count);
};

// a rod: its two ends (the cylinder's first ring is its top, the next its bottom: three's CylinderGeometry; the page builds the rod with its a at the bottom and its b at the top)
const rods = [];
for (const cylinder of cylinders) {
  const [radiusTop, radiusBottom, , sides] = cylinder.made;
  const p = cylinder.attributes.position;
  const top = centroid(p, 0, sides);
  const bottom = centroid(p, sides + 1, sides);
  rods.push(...bottom, ...top, radiusTop, radiusBottom, sides, ...colourOf(cylinder));
}
// a box: size, centre, the axes its x, y and z have been turned to (the normals of its +x, +y and +z faces), its tint
const boxRows = [];
for (const box of boxes) {
  const p = box.attributes.position;
  const n = box.attributes.normal;
  boxRows.push(...box.made.slice(0, 3), ...centroid(p, 0, p.count), n.getX(0), n.getY(0), n.getZ(0), n.getX(8), n.getY(8), n.getZ(8), n.getX(16), n.getY(16), n.getZ(16), ...colourOf(box));
}
const gridOf = (g) => ({ count: g.attributes.position.count, sha: sha(g.attributes.position.array), positions: b64(Float32Array.from(g.attributes.position.array)) });
const noborisPerSide = 7;
const curtains = [];
const noboris = [];
let at = 0;
for (const [side] of sides) {
  const curtain = group.children.find((c) => c.position.x === side * args.curtainX && Math.abs(c.rotation.y - Math.PI / 2) < 1e-12);
  const g = grids[at++];
  curtains.push({ side, x: curtain.position.x, turn: curtain.rotation.y, columns: Math.ceil(args.curtainLength / 0.2), rows: 8, ...gridOf(g) });
  banners(side).forEach(([x, z], index) => {
    const n = grids[at++];
    noboris.push({ side, index, x, z, turn: Math.PI / 2 + side * 0.25, columns: 6, rows: 16, ...gridOf(n) });
  });
}
if (at !== grids.length) throw new Error(`camps golden: ${grids.length} grids, ${at} expected`);

const golden = {
  version: 1,
  halfX: arena.halfX, halfZ: arena.halfZ, curtainX: args.curtainX, curtainLength: args.curtainLength, palisadeSpan: args.palisadeSpan, palisadeZ: args.palisadeZ,
  poleGaps: Math.max(2, Math.round(args.curtainLength / 3.5)),
  curtains, noboris,
  rodCount: cylinders.length, rods: b64(Float64Array.from(rods)), rodsSha: sha(Float64Array.from(rods)),
  boxCount: boxes.length, boxes: b64(Float64Array.from(boxRows)), boxesSha: sha(Float64Array.from(boxRows)),
  noborisPerSide,
  note: 'rods: 12 doubles each (bottom end a xyz, top end b xyz, radius at the top, radius at the bottom, sides, tint rgb); boxes: 18 each (size xyz, centre xyz, +x axis, +y axis, +z axis, tint rgb); grids: float32 positions xyz, rows of columns+1, from j = 0 (the bottom)',
};
const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'camps.json');
const ok = writeGeneratedFile(OUT, JSON.stringify(golden) + '\n', { generator: 'golden/camps.mjs', label: OUT });
if (CHECK && !ok) process.exit(1);
if (!CHECK) console.log(`camps: ${cylinders.length} rods, ${boxes.length} boxes, ${grids.length} grids`);
