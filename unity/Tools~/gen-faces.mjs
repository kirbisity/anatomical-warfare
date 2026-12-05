// Converts the head model's data (slice G5a, the Unity viewer's heads and photo faces) into what the viewer loads. Node 22, no change to
// src/. Never edited by hand.
//
//   node unity/Tools~/gen-faces.mjs            writes unity/Assets/Hacs/Viewer/Resources/hacs-faces.bytes and copies the face maps
//   node unity/Tools~/gen-faces.mjs --check    builds the data again and compares it with the file on disk, and compares each map with
//                                              its copy byte for byte (exit 1 if one differs or is missing)
//
// The data: src/headgrid-data.js (the five base heads' half lattices and hair ground tables, a sex at a time), src/faceheads-data.js
// (the PCA basis and each of the 232 faces' coefficients), src/facebases-data.js (each face set's shares of the base heads),
// src/headrings-data.js (the jaw line's rings: basebody.js headJawLine) and assets/faces/manifest.json (the faces, in the manifest's
// order: id, set, sex, and the 32 x 16 thumbnail a crowd's head is painted from). All numbers at the JS's own precision.
//
// Format (gzip of), little-endian: "HFAC" u32 version(1), then
//   GRID   f64 skull[3], f64 scale, u32 polars, u32 azimuths, then per sex (male, female): u32 columns, f64 dus[columns], u32 rows,
//          f64 rows[rows], u8 bases, per base: str name, i16 nodes[rows * columns * 3], u16 table[(polars + 1) * azimuths]
//   BASES  u8 count, str names[count] (facebases.js FACE_BASES), u16 sets, per set: str id, then per sex (male, female): u8 n, per
//          entry: u8 base (index in names), f64 share, in the data's own key order
//   HEADS  u32 count, u32 rows, u32 columns, i16 basis[count * rows * columns * 3], u16 faces, per face: str id, f64 coefficients[count]
//   RINGS  per sex (male, female), per ring (jaw, throat, above): u32 n, f64 values[n]
//   MANIFEST f64 neutral, u8 thumbWidth, u8 thumbHeight, u16 faces, per face (the manifest's order): str id, str set, u8 sex (0 male,
//          1 female), u8 thumb[width * height * 3]
//
// The maps: assets/faces/<face>-albedo.jpg and -normal.jpg (a face's colour and fine relief), relief-<sex>-<base>.png (the head model's
// relief, baked in its lattice's own tangents), rough.png, pores.png, detail.png and wrinkles.png, copied byte for byte into
// unity/Assets/Hacs/Viewer/Resources/Faces/ (git stores identical files once).

import { copyFileSync, existsSync, mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Resources', 'hacs-faces.bytes');
const MAPS_OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Resources', 'Faces');
const MAPS_IN = join(ROOT, 'assets', 'faces');
const load = (path) => import(pathToFileURL(join(ROOT, path)).href);

class Writer {
  constructor() { this.parts = []; }
  u8(v) { this.parts.push(Buffer.from([v & 255])); }
  u16(v) { const b = Buffer.alloc(2); b.writeUInt16LE(v); this.parts.push(b); }
  u32(v) { const b = Buffer.alloc(4); b.writeUInt32LE(v); this.parts.push(b); }
  f64(v) { const b = Buffer.alloc(8); b.writeDoubleLE(v); this.parts.push(b); }
  str(s) { const bytes = Buffer.from(s, 'utf8'); if (bytes.length > 255) throw new Error('string too long'); this.u8(bytes.length); this.parts.push(bytes); }
  bytes(buffer) { this.parts.push(Buffer.from(buffer)); }
  done() { return Buffer.concat(this.parts); }
}
const base64 = (text) => Buffer.from(text, 'base64');

export async function build() {
  const grid = (await load('src/headgrid-data.js')).HEAD_GRID_DATA;
  const heads = (await load('src/faceheads-data.js')).FACE_HEAD_DATA;
  const bases = (await load('src/facebases-data.js')).FACE_BASE_DATA;
  const rings = (await load('src/headrings-data.js')).HEAD_RINGS;
  const manifest = JSON.parse(readFileSync(join(MAPS_IN, 'manifest.json'), 'utf8'));
  const w = new Writer();
  w.bytes(Buffer.from('HFAC'));
  w.u32(1);
  // GRID
  for (const v of grid.skull) w.f64(v);
  w.f64(grid.scale);
  w.u32(grid.polars);
  w.u32(grid.azimuths);
  for (const sex of ['male', 'female']) {
    const { dus, rows, bases: each } = grid[sex];
    w.u32(dus.length);
    for (const v of dus) w.f64(v);
    w.u32(rows.length);
    for (const v of rows) w.f64(v);
    const names = Object.keys(each);
    w.u8(names.length);
    for (const name of names) {
      w.str(name);
      const nodes = base64(each[name].nodes);
      if (nodes.length !== rows.length * dus.length * 3 * 2) throw new Error(`gen-faces: ${sex} ${name}: ${nodes.length} node bytes`);
      w.bytes(nodes);
      const table = base64(each[name].table);
      if (table.length !== (grid.polars + 1) * grid.azimuths * 2) throw new Error(`gen-faces: ${sex} ${name}: ${table.length} table bytes`);
      w.bytes(table);
    }
  }
  // BASES
  w.u8(bases.bases.length);
  for (const name of bases.bases) w.str(name);
  const setIds = Object.keys(bases.sets);
  w.u16(setIds.length);
  for (const id of setIds) {
    w.str(id);
    for (const sex of ['male', 'female']) {
      const entries = Object.entries(bases.sets[id][sex] ?? {});
      w.u8(entries.length);
      for (const [name, share] of entries) {
        const index = bases.bases.indexOf(name);
        if (index < 0) throw new Error(`gen-faces: set ${id}: base ${name}`);
        w.u8(index);
        w.f64(share);
      }
    }
  }
  // HEADS
  w.u32(heads.count);
  w.u32(heads.rows);
  w.u32(heads.columns);
  const basis = base64(heads.basis);
  if (basis.length !== heads.count * heads.rows * heads.columns * 3 * 2) throw new Error(`gen-faces: ${basis.length} basis bytes`);
  w.bytes(basis);
  const ids = Object.keys(heads.faces);
  w.u16(ids.length);
  for (const id of ids) {
    w.str(id);
    if (heads.faces[id].length !== heads.count) throw new Error(`gen-faces: face ${id}: ${heads.faces[id].length} coefficients`);
    for (const v of heads.faces[id]) w.f64(v);
  }
  // RINGS
  for (const sex of ['male', 'female']) {
    for (const ring of ['jaw', 'throat', 'above']) {
      w.u32(rings[sex][ring].length);
      for (const v of rings[sex][ring]) w.f64(v);
    }
  }
  // MANIFEST
  w.f64(manifest.neutral);
  w.u8(manifest.thumb[0]);
  w.u8(manifest.thumb[1]);
  const keys = Object.keys(manifest.faces);
  w.u16(keys.length);
  for (const key of keys) {
    const face = manifest.faces[key];
    w.str(key);
    w.str(face.set);
    w.u8(face.sex === 'female' ? 1 : 0);
    const thumb = base64(face.thumb);
    if (thumb.length !== manifest.thumb[0] * manifest.thumb[1] * 3) throw new Error(`gen-faces: face ${key}: ${thumb.length} thumbnail bytes`);
    w.bytes(thumb);
  }
  return gzipSync(w.done(), { level: 9 });
}

/** The maps to copy: file names. */
function mapFiles() {
  return readdirSync(MAPS_IN).filter((name) => /-albedo\.jpg$|-normal\.jpg$|^relief-.*\.png$|^(rough|pores|detail|wrinkles)\.png$/.test(name)).sort();
}

if (process.argv[1] && pathToFileURL(process.argv[1]).href === import.meta.url) {
  const bytes = await build();
  if (process.argv.includes('--check')) {
    let bad = 0;
    const same = existsSync(OUT) && Buffer.compare(gunzipSync(readFileSync(OUT)), gunzipSync(bytes)) === 0;
    if (!same) bad += 1;
    console.log(`hacs-faces.bytes: ${bytes.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
    let differ = 0;
    const files = mapFiles();
    for (const name of files) {
      const copy = join(MAPS_OUT, name);
      if (!existsSync(copy) || Buffer.compare(readFileSync(join(MAPS_IN, name)), readFileSync(copy)) !== 0) differ += 1;
    }
    if (differ) bad += 1;
    console.log(`maps: ${files.length}, ${differ ? `${differ} DIFFERENT or missing` : 'each the same as its copy'}`);
    process.exit(bad ? 1 : 0);
  }
  mkdirSync(dirname(OUT), { recursive: true });
  writeFileSync(OUT, bytes);
  console.log(`hacs-faces.bytes: ${bytes.length} bytes (${gunzipSync(bytes).length} inflated)`);
  mkdirSync(MAPS_OUT, { recursive: true });
  const files = mapFiles();
  for (const name of files) copyFileSync(join(MAPS_IN, name), join(MAPS_OUT, name));
  console.log(`maps: ${files.length} copied to ${MAPS_OUT}`);
}
