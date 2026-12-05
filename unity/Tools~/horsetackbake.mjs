// The horse's tack and bard, baked (slice G7b). The page builds them once per look (horsemesh.js buildHorseModel, with the user's horse model: `base`)
// and moves them (horseview.js: the mane, the tail, the stirrups, the reins). This runs the page's own builders, unchanged, on the horses a fight has
// and writes what the Unity viewer draws: `Resources/hacs-horsetack.bytes`, format HHTK. horseview.js loads three.js as a global and is not importable
// in Node, so its functions are taken from its text (`grab`) and run on threelite.mjs (the part of r128 the builders call) with a few stand-ins for what
// the page's scene gives them (an Object3D's worldToLocal and the like, written out as r128 has them, `FrameNode`).
//
// HHTK (little-endian):
//   "HHTK" u32 version(=1) u32 models
//   a model: u16 keyLength, key (utf8), u8 flags (1 mane hidden, 2 trapper, 4 caparison), u16 numbers, f64 numbers[] (NUMBERS below),
//            u16 pieces, then each piece: u8 part (PARTS), u8 kind (0 soft, 1 metal, 2 detail), u8 tileLength, tile (utf8), u32 vertices, u32 indices,
//            u8 hasUv, f32 positions[v * 3], f32 normals[v * 3], f32 colours[v * 3], (hasUv) f32 uvs[v * 2], u16 indices[i]
//   Pieces are in each part's own frame (horsemesh.js finishPart: its origin taken off, times the withers): body in the frame's, neck in the neck pivot's,
//   head in the poll's, ear in the frame's (the model's ears are its own: none). The stirrup pieces (horseview.js horseStirrups): the iron's ring
//   and tread in the holder's frame, the leather a unit box (y 0..1) laid by layStrap.

import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import * as T from './threelite.mjs';

export const root = join(new URL('.', import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'), '..', '..');
const load = (path) => import(pathToFileURL(join(root, path)).href);

export const PARTS = ['body', 'neck', 'head', 'ear', 'stirrupRing', 'stirrupTread', 'stirrupLeather'];
export const KINDS = ['soft', 'metal', 'detail'];

// ---- The page's functions, from its text ---------------------------------------------------------------------------------------

const viewText = readFileSync(join(root, 'src', 'horseview.js'), 'utf8').replace(/\r\n/g, '\n');

/** A top-level `function name(...) { ... }` of horseview.js, as text. */
export function grabFunction(name, text = viewText) {
  const start = text.indexOf(`function ${name}(`);
  if (start < 0) throw new Error(`horseview.js: no function ${name}`);
  const end = text.indexOf('\n}\n', start);
  return text.slice(start, end + 3);
}

/** A top-level `const name = ...;` (one line, or an object ending with `};` at the line's start) of horseview.js. */
export function grabConst(name, text = viewText) {
  const start = text.indexOf(`const ${name} = `);
  if (start < 0) throw new Error(`horseview.js: no const ${name}`);
  const line = text.indexOf('\n', start);
  if (text.slice(start, line).trimEnd().endsWith(';')) return text.slice(start, line + 1);
  const end = text.indexOf('\n};\n', start);
  return text.slice(start, end + 4);
}

/** The module-level scratch objects of horseview.js (horseUp .. horseVector). */
export function grabScratch() {
  const start = viewText.indexOf('const horseUp = ');
  const end = viewText.indexOf('const horseVector = ');
  return viewText.slice(start, viewText.indexOf('\n', end) + 1);
}

// ---- r128's Object3D, as far as the view's update functions use it ----------------------------------------------------------------

const scratchMatrix = new T.Matrix4();

/** r128 Matrix4.decompose's rotation: the matrix's columns' lengths taken out (a negative determinant flips x), then setFromRotationMatrix. */
function decomposeQuaternion(matrix, target) {
  const te = matrix.elements;
  let sx = Math.sqrt(te[0] * te[0] + te[1] * te[1] + te[2] * te[2]);
  const sy = Math.sqrt(te[4] * te[4] + te[5] * te[5] + te[6] * te[6]);
  const sz = Math.sqrt(te[8] * te[8] + te[9] * te[9] + te[10] * te[10]);
  if (matrix.determinant() < 0) sx = -sx;
  scratchMatrix.copy(matrix);
  const m = scratchMatrix.elements;
  const invSX = 1 / sx;
  const invSY = 1 / sy;
  const invSZ = 1 / sz;
  m[0] *= invSX; m[1] *= invSX; m[2] *= invSX;
  m[4] *= invSY; m[5] *= invSY; m[6] *= invSY;
  m[8] *= invSZ; m[9] *= invSZ; m[10] *= invSZ;
  target.setFromRotationMatrix(scratchMatrix);
  return target;
}

/** A node whose world matrix is set from outside (the horse's frame and head): r128 Object3D's worldToLocal, localToWorld and getWorldQuaternion. */
export class FrameNode extends T.Group {
  updateWorldMatrix() {}
  worldToLocal(vector) { return vector.applyMatrix4(new T.Matrix4().copy(this.matrixWorld).invert()); }
  localToWorld(vector) { return vector.applyMatrix4(this.matrixWorld); }
  getWorldQuaternion(target) { return decomposeQuaternion(this.matrixWorld, target); }
}

class LineSegments extends T.Mesh {}

/** The THREE the page's functions see. */
export function shim() {
  return { ...T, BufferAttribute: T.Float32BufferAttribute, LineSegments };
}

/** The page's functions (horseview.js text) compiled with `THREE` the shim and `P`, `hairChain`, `stepHair` as the page imports them. */
export async function pageFunctions() {
  const { P } = await load('src/body.js');
  const { hairChain, stepHair } = await load('src/horsehair.js');
  const names = ['horseSideNormals', 'horseManeGeometry', 'horseHairMesh', 'horseMane', 'updateMane', 'horseTail', 'horseToWorld', 'updateTail', 'horsePainted', 'layStrap', 'horseStirrups', 'updateStirrups', 'horseReins', 'updateReins', 'horseSeed', 'horseCaparison'];
  const source = [
    grabScratch(), grabConst('HORSE_LOOK'), grabConst('HORSE_TAIL'), grabConst('HORSE_REIN_POINTS'),
    ...names.map((name) => grabFunction(name)),
    `return { ${names.join(', ')}, HORSE_LOOK, HORSE_TAIL, HORSE_REIN_POINTS };`,
  ].join('\n');
  return new Function('THREE', 'P', 'hairChain', 'stepHair', source)(shim(), P, hairChain, stepHair);
}

// ---- The models --------------------------------------------------------------------------------------------------------------------

/** The `horse` the page's horsemesh.js and horseview.js see, from the HORSE block's record and the TACK block's (horsetackrecord.mjs horseOf). */
export function specOf(page, horse, withers) {
  const seed = page.horseSeed(horse);
  // horseview.js horseModelFor's own lines
  const style = horse.barding === 'plate' ? horse.finish?.style ?? 'plain' : null;
  return { breed: horse.breed, barding: horse.barding, style, coat: horse.coat, seed, caparison: page.horseCaparison(horse, seed), detail: 'full', withers, corner: horse.corner, base: page.HORSE_LOOK.base };
}

/** What a model carries beyond its parts: the numbers the mane, tail, stirrups and reins are moved by (rig), in the order the reader reads them. */
export function numbersOf(rig) {
  const out = [rig.withers, ...rig.neckPivot, ...rig.poll, rig.tailRoot[0], rig.tailRoot[1], rig.tailLength, rig.tailLift, ...rig.tailCarriage, ...rig.bit, ...rig.saddle.bar, ...rig.saddle.pommel, rig.stirrupDrop];
  out.push(rig.mane.side, rig.mane.upright, ...rig.mane.color, ...rig.coat.mane, rig.mane.tufts.length);
  for (const t of rig.mane.tufts) out.push(t.base[0], t.base[1], t.t, t.hw, t.depth, t.length, t.width, t.phase);
  return out;
}

/** The stirrup's own geometry as horseview.js horseStirrups makes it, as pieces. */
function stirrupPieces(page, rig) {
  const frame = new FrameNode();
  const hang = page.horseStirrups(frame, rig, { metal: 'metal', soft: 'soft' }, []);
  const holder = hang[0].holder;
  const piece = (part, kind, mesh) => {
    const g = mesh.geometry;
    return { part: PARTS.indexOf(part), kind: KINDS.indexOf(kind), tile: '', positions: g.attributes.position.array, normals: g.attributes.normal.array, colours: g.attributes.color.array, uvs: null, indices: Uint16Array.from(g.index.array) };
  };
  return [piece('stirrupRing', 'metal', holder.children[0]), piece('stirrupTread', 'metal', holder.children[1]), piece('stirrupLeather', 'soft', hang[0].leather)];
}

/** A built model (horsemesh.js buildHorseModel) as pieces. */
export function piecesOf(model, page) {
  const pieces = [];
  for (const name of ['body', 'neck', 'head', 'ear']) {
    const part = model.parts[name];
    const add = (kind, tile, g) => pieces.push({ part: PARTS.indexOf(name), kind: KINDS.indexOf(kind), tile, positions: g.positions, normals: g.normals, colours: g.colors, uvs: g.uvs, indices: g.indices });
    if (part.soft) add('soft', '', part.soft);
    if (part.metal) add('metal', '', part.metal);
    for (const [tile, g] of Object.entries(part.detail)) add('detail', tile, g);
  }
  return [...pieces, ...stirrupPieces(page, model.rig)];
}

/** Build the model of a horse (the page's own builder). */
export function buildModel(page, hm, horse, withers) {
  const spec = specOf(page, horse, withers);
  const model = hm.buildHorseModel(spec);
  return { key: model.key, spec, model, pieces: piecesOf(model, page), numbers: numbersOf(model.rig) };
}

/** HHTK bytes of models ([{ key, model, pieces, numbers }], in order, a key once). */
export function encode(models) {
  const chunks = [];
  const u8 = (v) => Buffer.from([v]);
  const u16 = (v) => { const b = Buffer.alloc(2); b.writeUInt16LE(v); return b; };
  const u32 = (v) => { const b = Buffer.alloc(4); b.writeUInt32LE(v); return b; };
  const f64s = (values) => { const b = Buffer.alloc(values.length * 8); values.forEach((v, k) => b.writeDoubleLE(v, k * 8)); return b; };
  const typed = (array) => Buffer.from(array.buffer, array.byteOffset, array.byteLength);
  chunks.push(Buffer.from('HHTK', 'latin1'), u32(1), u32(models.length));
  for (const m of models) {
    const key = Buffer.from(m.key, 'utf8');
    const flags = (m.model.rig.maneHidden ? 1 : 0) | (m.model.rig.trapper ? 2 : 0) | (m.spec.caparison ? 4 : 0);
    chunks.push(u16(key.length), key, u8(flags), u16(m.numbers.length), f64s(m.numbers), u16(m.pieces.length));
    for (const p of m.pieces) {
      const tile = Buffer.from(p.tile, 'utf8');
      const vertices = p.positions.length / 3;
      if (vertices > 65535) throw new Error(`${m.key}: a piece of ${vertices} vertices`);
      chunks.push(u8(p.part), u8(p.kind), u8(tile.length), tile, u32(vertices), u32(p.indices.length), u8(p.uvs ? 1 : 0), typed(Float32Array.from(p.positions)), typed(Float32Array.from(p.normals)), typed(Float32Array.from(p.colours)));
      if (p.uvs) chunks.push(typed(Float32Array.from(p.uvs)));
      chunks.push(typed(Uint16Array.from(p.indices)));
    }
  }
  return Buffer.concat(chunks);
}

export const sha = (typed) => createHash('sha256').update(Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength)).digest('hex');
