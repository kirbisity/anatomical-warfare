// What the Unity viewer draws a weapon or a shield with (slice G6): the JS page's own meshes, built once here and written as one data file.
// src/weaponview.js buildWeaponMesh and buildShieldMesh (with src/arenaview.js buildArenaWeapon and buildArenaShield) run unchanged, with
// THREE the part of three.js r128 written out in threelite.mjs (the page loads three from a CDN, Node has none). What each builder returns
// is a tree of meshes (a mesh a piece, each with its own position, turn and scale, its own material); it is flattened here to ONE mesh a
// kind, in the weapon's own frame (the grip at the origin, +y towards the point, the edge towards +z; a shield faces +z, centred): every
// mesh's vertices carried to the root by its world matrix (positions, and normals by the inverse transpose), an InstancedMesh expanded
// into its instances, a piece's material kept as per-vertex albedo, smoothness and metalness; a double-sided material drawn as two
// single-sided sets of triangles (the back one reversed, its normals turned), because the Unity shader culls the back.
//
// Not carried: a canvas texture's painting (a material with a map keeps the canvas' first fill colour: the standards' cloth, the shields' paint),
// the ink outlines (`userData.outline`: outlineFor), the glint and blood of the blade, the bow's string and nocked arrow as lines (the string is
// baked at rest as a hair-thin tube), meshes not visible (the nocked arrow), `envMap` (the steel's reflection).
// Tint: a material that is the side's colour (a standard's cloth, a painted shield's field) is built here in white and marked (alpha 255 of the
// vertex colour); the viewer multiplies it by the colour the replay gives (WEAPONS' colour, a shield's paint).
//
// File format (little endian, one gzip stream, mtime 0): "HWMB" u16 version(1) u16 meshes; each mesh: str key (u8 length, UTF-8), u8 kind (0 weapon,
// 1 shield), u32 default tint ARGB (0: none; what a painted shield is painted in when its wearer gives no colour), u32 vertices, u32 indices (a
// multiple of 3), then f32 positions[3n], f32 normals[3n], u8 rgba[4n] (albedo sRGB bytes; a 255: tinted), u8 smoothness[n], u8 metallic[n],
// u16 or u32 indices (u16 while n <= 65535). All in the JS world's axes, z not mirrored (the viewer mirrors it, as it does every JS mesh).

import { gzipSync } from 'node:zlib';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { makeDocument, makeThree, Matrix4, state, Vector3 } from './threelite.mjs';

const ROOT = join(import.meta.dirname, '..', '..');
export const MESH_VERSION = 1;
const WHITE = '#ffffff';

let source = null;
async function loadSource() {
  if (source) return source;
  globalThis.THREE = makeThree();
  globalThis.document = makeDocument();
  const W = await import(pathToFileURL(join(ROOT, 'src', 'weaponview.js')).href);
  const weapons = await import(pathToFileURL(join(ROOT, 'src', 'weapons.js')).href);
  source = { buildWeaponMesh: W.buildWeaponMesh, buildShieldMesh: W.buildShieldMesh, WEAPONS: weapons.WEAPONS, SHIELDS: weapons.SHIELDS };
  return source;
}

const f32 = Math.fround;
const byte = (v) => Math.max(0, Math.min(255, Math.round(v)));

/** A material as its albedo (0xRRGGBB), whether it is the side's colour, its smoothness and metalness (0..1), whether it is drawn both sides. */
function materialOf(material, tintHex) {
  let hex = material.color.getHex();
  let tinted = false;
  if (material.map) {
    const fill = material.map.userData.fill;
    hex = typeof fill === 'string' && /^#[0-9a-f]{6}$/i.test(fill) ? parseInt(fill.slice(1), 16) : 0xb0a090;
  }
  if (tintHex !== null && hex === tintHex) tinted = true;
  const roughness = material.isMeshToonMaterial ? material.userData.wetRough ?? 0.6 : material.roughness;
  return { hex, tinted, smooth: 1 - roughness, metal: material.metalness ?? 0, double: material.side === 2, fill: material.map?.userData.fill ?? null };
}

/** The triangles of a mesh's geometry, as [start, count, materialIndex] runs (the groups, or all of it as material 0). */
function runsOf(geometry, total) {
  if (geometry.groups?.length) return geometry.groups.map((g) => [g.start, Math.min(g.count, total - g.start), g.materialIndex ?? 0]);
  return [[0, total, 0]];
}

/** Flatten a built object (updateMatrixWorld done) into the arrays. `visit` is called for each flattened piece's materials (the default tint). */
function flatten(root, tintHex) {
  root.updateMatrixWorld();
  const positions = [], normals = [], colours = [], smooth = [], metal = [], indices = [];
  const fills = [];
  const emit = (geometry, matrixWorld, materials, instance) => {
    const matrix = instance ? new Matrix4().multiplyMatrices(matrixWorld, instance) : matrixWorld;
    const e = matrix.elements;
    // the normal matrix: the inverse transpose of the upper 3x3
    const a = e[0], b = e[4], c = e[8], d = e[1], f = e[5], g = e[9], h = e[2], i = e[6], j = e[10];
    const det = a * (f * j - g * i) - b * (d * j - g * h) + c * (d * i - f * h);
    const inv = det === 0 ? 0 : 1 / det;
    const n = [(f * j - g * i) * inv, (g * h - d * j) * inv, (d * i - f * h) * inv, (c * i - b * j) * inv, (a * j - c * h) * inv, (b * h - a * i) * inv, (b * g - c * f) * inv, (c * d - a * g) * inv, (a * f - b * d) * inv];
    // (n holds the inverse's columns: n[0..2] = inverse column 0, so the normal matrix's rows are n[0..2], n[3..5], n[6..8])
    const position = geometry.attributes.position, normal = geometry.attributes.normal;
    const count = position.count;
    const v = new Vector3();
    const base = positions.length / 3;
    const mats = materials.map((m) => materialOf(m, tintHex));
    for (const m of mats) fills.push(m);
    // one set of vertices per (material, side) used by a run: simplest is a copy of the geometry's vertices per material that uses them
    const copies = new Map();
    const copy = (materialIndex, back) => {
      const key = materialIndex * 2 + (back ? 1 : 0);
      if (copies.has(key)) return copies.get(key);
      const m = mats[Math.min(materialIndex, mats.length - 1)];
      const at = positions.length / 3;
      for (let k = 0; k < count; k += 1) {
        v.set(position.getX(k), position.getY(k), position.getZ(k)).applyMatrix4(matrix);
        positions.push(f32(v.x), f32(v.y), f32(v.z));
        const nx = normal.getX(k), ny = normal.getY(k), nz = normal.getZ(k);
        let x = n[0] * nx + n[1] * ny + n[2] * nz, y = n[3] * nx + n[4] * ny + n[5] * nz, z = n[6] * nx + n[7] * ny + n[8] * nz;
        const l = Math.sqrt(x * x + y * y + z * z) || 1;
        x /= l; y /= l; z /= l;
        if (back) { x = -x; y = -y; z = -z; }
        normals.push(f32(x), f32(y), f32(z));
        const albedo = m.tinted ? 0xffffff : m.hex;
        colours.push((albedo >> 16) & 255, (albedo >> 8) & 255, albedo & 255, m.tinted ? 255 : 0);
        smooth.push(byte(m.smooth * 255));
        metal.push(byte(m.metal * 255));
      }
      copies.set(key, at);
      return at;
    };
    void base;
    const index = geometry.index ? geometry.index.array : null;
    const total = index ? index.length : count;
    const mirrored = det < 0;
    for (const [start, runCount, groupMaterial] of runsOf(geometry, total)) {
      // (a geometry's groups may name more materials than the mesh has: the last one is used, as three's renderer skips none it lacks)
      const materialIndex = Math.min(groupMaterial, mats.length - 1);
      const m = mats[materialIndex];
      const sides = m.double ? [false, true] : [false];
      for (const back of sides) {
        const at = copy(materialIndex, back);
        for (let t = start; t + 2 < start + runCount; t += 3) {
          const tri = index ? [index[t], index[t + 1], index[t + 2]] : [t, t + 1, t + 2];
          // a matrix that mirrors (a negative scale) turns faces inside out; the back set is the other way round again
          const flip = back !== mirrored;
          indices.push(at + tri[0], at + (flip ? tri[2] : tri[1]), at + (flip ? tri[1] : tri[2]));
        }
      }
    }
  };
  root.traverse((object) => {
    if (!object.isMesh || object.userData.outline) return;
    // (a mesh or any parent of it that is not visible is not drawn: the bow's nocked arrow)
    for (let p = object; p; p = p.parent) if (p.visible === false) return;
    const materials = [].concat(object.material ?? []);
    if (object.isInstancedMesh) {
      for (let k = 0; k < object.count; k += 1) emit(object.geometry, object.matrixWorld, materials, new Matrix4().fromArray(object.instanceMatrix.array, k * 16));
    } else emit(object.geometry, object.matrixWorld, materials, null);
  });
  return { positions, normals, colours, smooth, metal, indices, fills };
}

/** The bow's string at rest, a hair-thin tube from tip to the rest point to tip (the page draws a line, and moves it with the draw). */
function bowString(THREE, group) {
  const bow = group.userData.bow;
  if (!bow) return;
  const material = new THREE.MeshBasicMaterial({ color: 0xe8e2d2 });
  const pts = [bow.tips[0], bow.rest, bow.tips[1]];
  for (let k = 0; k < 2; k += 1) {
    const a = pts[k], b = pts[k + 1];
    const length = a.distanceTo(b);
    const tube = new THREE.Mesh(new THREE.CylinderGeometry(0.0012, 0.0012, length, 4), material);
    tube.position.copy(a).add(b).multiplyScalar(0.5);
    tube.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), b.clone().sub(a).normalize());
    group.add(tube);
  }
}

function build(kind, builder, tintHex) {
  state.building = true;
  try {
    const THREE = globalThis.THREE;
    const object = builder();
    if (kind === 'weapon') bowString(THREE, object);
    return flatten(object, tintHex);
  } finally {
    state.building = false;
  }
}

/** Every weapon kind and every shield kind, as flat meshes (key order: the tables'). */
export async function bakeAll() {
  const { buildWeaponMesh, buildShieldMesh, WEAPONS, SHIELDS } = await loadSource();
  const meshes = [];
  const tint = parseInt(WHITE.slice(1), 16);
  for (const key of Object.keys(WEAPONS)) {
    const spec = WEAPONS[key];
    // a standard's colour is its cloth: built white, tinted by the viewer; the rest of the weapons take none
    const mesh = build('weapon', () => buildWeaponMesh(key, null, WHITE), spec.flag ? tint : null);
    meshes.push({ key, kind: 0, defaultTint: 0, ...mesh });
  }
  for (const key of Object.keys(SHIELDS)) {
    const spec = SHIELDS[key];
    const painted = spec.look === 'oval' || spec.look === 'germanic';
    const mesh = build('shield', () => buildShieldMesh(spec, null, painted ? WHITE : null), painted ? tint : null);
    let defaultTint = 0;
    if (painted) {
      // what it is painted in when its wearer gives none: the first fill of the same material, built with no paint
      const plain = build('shield', () => buildShieldMesh(spec, null, null), null);
      const at = mesh.fills.findIndex((m) => m.tinted);
      const fill = at >= 0 ? plain.fills[at]?.fill : null;
      if (typeof fill === 'string' && /^#[0-9a-f]{6}$/i.test(fill)) defaultTint = (0xff000000 | parseInt(fill.slice(1), 16)) >>> 0;
    }
    meshes.push({ key, kind: 1, defaultTint, ...mesh });
  }
  return meshes;
}

/** The data file's bytes (gzip). */
export function encode(meshes) {
  const parts = [];
  const header = Buffer.alloc(8);
  header.write('HWMB', 0, 'latin1');
  header.writeUInt16LE(MESH_VERSION, 4);
  header.writeUInt16LE(meshes.length, 6);
  parts.push(header);
  for (const mesh of meshes) {
    const key = Buffer.from(mesh.key, 'utf8');
    const n = mesh.positions.length / 3;
    const wide = n > 65535;
    const head = Buffer.alloc(1 + key.length + 1 + 4 + 4 + 4);
    let at = 0;
    head.writeUInt8(key.length, at); at += 1;
    key.copy(head, at); at += key.length;
    head.writeUInt8(mesh.kind, at); at += 1;
    head.writeUInt32LE(mesh.defaultTint >>> 0, at); at += 4;
    head.writeUInt32LE(n, at); at += 4;
    head.writeUInt32LE(mesh.indices.length, at);
    parts.push(head);
    parts.push(Buffer.from(Float32Array.from(mesh.positions).buffer));
    parts.push(Buffer.from(Float32Array.from(mesh.normals).buffer));
    parts.push(Buffer.from(Uint8Array.from(mesh.colours).buffer));
    parts.push(Buffer.from(Uint8Array.from(mesh.smooth).buffer));
    parts.push(Buffer.from(Uint8Array.from(mesh.metal).buffer));
    parts.push(Buffer.from((wide ? Uint32Array : Uint16Array).from(mesh.indices).buffer));
  }
  return gzipSync(Buffer.concat(parts), { level: 9 });
}
