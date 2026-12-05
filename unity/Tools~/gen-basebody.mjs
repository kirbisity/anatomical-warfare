// Converts the base meshes (src/basebody-data.js, made by tools/blender/basebody.py) into the file the Unity viewer's base body is built
// from (slice G3): unity/Assets/Hacs/Viewer/Resources/hacs-basebody.bytes. Node 22, no change to src/. Never edited by hand.
//
//   node unity/Tools~/gen-basebody.mjs            writes the file
//   node unity/Tools~/gen-basebody.mjs --check    builds it again and compares it with the file on disk (exit 1 if it differs)
//
// What is in it. src/basebody.js decodes each sex's mesh (baseBodyMesh), closes its slits (closeSlits), lowers its arms
// (rebindArmsDown, BASE_BODY.shoulder 'D'), and measures it once per sex against the reference body's loft (measureBaseBody, by
// loftbody.js baseRigOf). That measure is a function of the data file and the reference man alone, the same for every fighter, and
// it reads the loft's ring makers (sculpt.js, skinrules.js: not ported). So it is run here, in the JS, and its answer is the file:
// per sex, what placeBaseBody and baseBindJoints read of it (basebody.js :563-803), at the JS's own precision (doubles as doubles,
// Float32Arrays as float32), and the bone names the model's bone-heat weights use. Everything per fighter (the placing, the joints,
// the weights, the normals) is the C#'s (Body/BaseBody.cs).
//
// Format (gzip of): "HBBD" u32 version(2; 1: the fighter's two meshes only) u32 meshes(4: male, female, then (v2) the crowd's male, female;
// the crowd's has no family: u8 builds 0, and no bone-heat weights: heat counts 0), then per mesh:
//   f64 height, f64 spacing (1 for a fighter's mesh, about 1.78 for a crowd's), u8 parts, [10] f64 spans[2], f64 refRows[10][65][3], u8 joints(15) in JOINTS' order then
//   f64 joints[15][3], f64 refJoints[15][3], u32 sources, u8 part[], u8 part2[], f32 blend[], f32 coords[12 * n], f32 starved[],
//   f32 facing[6 * n], u8 builds(7), f32 builds[7][6 * n], heat per source: u8 count, (u8 bone, f64 weight)..., u32 renders,
//   i32 source[], u8 part[], f32 t[], f32 angle[], f32 u[], u32 triangles(corners), u32 index[], i32 ranges[10][2],
//   u8 heatBones, i8 heatBone[] (the rig.js BONE index of the bone, -1 for the model's one trunk bone)

import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Resources', 'hacs-basebody.bytes');
const load = (path) => import(pathToFileURL(join(ROOT, path)).href);

const loft = await load('src/loftbody.js');
const base = await load('src/basebody.js');
const data = await load('src/basebody-data.js');
const rigjs = await load('src/rig.js');
const { P } = await load('src/body.js');

/** The 15 joints of body.js P the base rig names, in the file's order (= the order of body.js P). */
export const JOINTS = Object.keys(P);

class Writer {
  constructor() { this.parts = []; }
  u8(v) { this.parts.push(Buffer.from([v & 255])); }
  u32(v) { const b = Buffer.alloc(4); b.writeUInt32LE(v); this.parts.push(b); }
  i8(v) { const b = Buffer.alloc(1); b.writeInt8(v); this.parts.push(b); }
  f64(v) { const b = Buffer.alloc(8); b.writeDoubleLE(v); this.parts.push(b); }
  typed(array) { this.parts.push(Buffer.from(array.buffer, array.byteOffset, array.byteLength)); }
  bytes() { return Buffer.concat(this.parts); }
}

export function build() {
  const w = new Writer();
  for (const ch of 'HBBD') w.u8(ch.charCodeAt(0));
  w.u32(2);
  w.u32(4);
  const bones = base.baseHeatBones();
  // (The fighter's mesh of each sex, then the crowd's: loftbody.js baseRigOf(sex, crowd).)
  for (const [sex, crowd] of [['male', false], ['female', false], ['male', true], ['female', true]]) {
    const rig = loft.baseRigOf(sex, crowd);
    const n = rig.sources.count;
    w.f64(rig.height);
    w.f64(rig.spacing);
    w.u8(rig.names.length);
    for (const name of rig.names) for (const v of rig.spans[name]) w.f64(v);
    for (const name of rig.names) for (const row of rig.refRows[name]) for (const v of row) w.f64(v);
    w.u8(JOINTS.length);
    for (const name of JOINTS) for (const v of rig.joints[name]) w.f64(v);
    for (const name of JOINTS) for (const v of rig.refJoints[name]) w.f64(v);
    w.u32(n);
    w.typed(Uint8Array.from(rig.sources.part));
    w.typed(Uint8Array.from(rig.sources.part2));
    w.typed(Float32Array.from(rig.sources.blend));
    w.typed(Float32Array.from(rig.sources.coords));
    w.typed(Float32Array.from(rig.sources.starved));
    w.typed(Float32Array.from(rig.sources.facing));
    // (A crowd's mesh has no family of builds and no bone-heat weights: 0 builds, and every source's heat count 0.)
    const builds = rig.sources.builds ?? [];
    w.u8(builds.length);
    for (const b of builds) w.typed(Float32Array.from(b));
    for (const heat of rig.sources.heat) {
      w.u8(heat ? heat.size : 0);
      if (heat) for (const [bone, weight] of heat) { w.u8(bone); w.f64(weight); }
    }
    w.u32(rig.render.count);
    w.typed(Int32Array.from(rig.render.source));
    w.typed(Uint8Array.from(rig.render.part));
    w.typed(Float32Array.from(rig.render.t));
    w.typed(Float32Array.from(rig.render.angle));
    w.typed(Float32Array.from(rig.render.u));
    w.u32(rig.triangles.length);
    w.typed(Uint32Array.from(rig.triangles));
    for (const name of rig.names) for (const v of rig.ranges[name]) { const b = Buffer.alloc(4); b.writeInt32LE(v); w.parts.push(b); }
    w.u8(bones.length);
    for (const name of bones) w.i8(name === 'trunk' ? -1 : rigjs.BONE[name]);
  }
  return gzipSync(w.bytes(), { level: 9 });
}

if (process.argv[1] && pathToFileURL(process.argv[1]).href === import.meta.url) {
  const bytes = build();
  if (process.argv.includes('--check')) {
    // (Compared as the inflated bytes: gzip's own header is the library's.)
    const same = existsSync(OUT) && Buffer.compare(gunzipSync(readFileSync(OUT)), gunzipSync(bytes)) === 0;
    console.log(`hacs-basebody.bytes: ${bytes.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
    process.exit(same ? 0 : 1);
  }
  mkdirSync(dirname(OUT), { recursive: true });
  writeFileSync(OUT, bytes);
  console.log(`hacs-basebody.bytes: ${bytes.length} bytes (${gunzipSync(bytes).length} inflated)`);
}
