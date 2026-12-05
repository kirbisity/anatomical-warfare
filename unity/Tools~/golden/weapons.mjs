// The golden of slice G6 (weapons and shields, unity/Assets/Hacs/Viewer/Weapons and Render/WeaponRenderer.cs): the page's meshes of every weapon kind in
// WEAPONS and every shield in SHIELDS, built by the source's own builders (src/weaponview.js buildWeaponMesh, buildShieldMesh; src/arenaview.js
// buildArenaWeapon, buildArenaShield), and the data file the viewer draws them from. Node 22, no change to src/.
//
//   node unity/Tools~/golden/weapons.mjs           writes unity/Assets/Hacs/Viewer/Weapons/weaponmeshes.bytes and Tests/Golden/weapons.json
//   node unity/Tools~/golden/weapons.mjs --check   builds both again and compares them with the files (exit 1 if one differs)
//
// What is run: the builders unchanged, with THREE the part of three.js r128 written out in unity/Tools~/threelite.mjs (the page loads three from a
// CDN and Node has none: BoxGeometry, CylinderGeometry, ConeGeometry, SphereGeometry, TorusGeometry, LatheGeometry, TubeGeometry, PlaneGeometry,
// RingGeometry, ShapeGeometry, ExtrudeGeometry (earcut 2.2 as r128 embeds it; a bevel is NOT built), CatmullRomCurve3, QuadraticBezierCurve3,
// BufferGeometry.computeVertexNormals / applyMatrix4, Matrix4, Quaternion, Euler, Object3D.lookAt). Each tree of meshes is flattened to one mesh a kind
// by unity/Tools~/weaponbake.mjs (the grip at the origin, +y to the point, +z the edge; a shield facing +z).
// The file holds, for EVERY kind: its counts, its box, and the sha256 of its mesh's bytes as the data file stores them (the C# test checks the data file
// against it, kind by kind), and for the kinds the pilot fights draw and the kinds that use each of the harder primitives (an extruded flat piece, a lathe,
// a tube, an instanced mesh, a canvas-painted cloth) the whole mesh: positions, normals (f32), albedo, smoothness, metalness, indices (u16).
// `placements`: each pilot fight's sampled frames, the matrices updateArms gave (replay.mjs records them; here their unquantised doubles), for the C#
// placement test (the replay's quantised channels are all the viewer has).
// Buffers are base64 of little-endian typed arrays. Deterministic: a rerun writes the same bytes.

import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { root } from './run.mjs';
import { bakeAll, encode } from '../weaponbake.mjs';
import { BoxGeometry, ConeGeometry, CylinderGeometry, LatheGeometry, SphereGeometry, TorusGeometry, TubeGeometry, CatmullRomCurve3, Vector2, Vector3 } from '../threelite.mjs';

const MESHES = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Weapons', 'weaponmeshes.bytes');
const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'weapons.json');
const REPLAYS = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Replays');
const PILOTS = ['duel', 'staff', '2v2', 'mounted', 'sarhu60'];
// the harder primitives: an extruded flat piece (warhammer, halberd, halberdEtched, sica), a lathe (lance, the vamplate), tubes (katana's grip, yumi, the
// bows, crossbow, dangpa), instanced meshes (kanabo, langya), canvas cloth (nobori, vexillum, pamitl), a cone with no ends (qiang), partial spheres and
// tori (rapier, adams, turs, scissores), the painted shields (oval, germanic) and the ones with a canvas texture (kalkan)
const EDGE_KINDS = ['warhammer', 'halberd', 'halberdEtched', 'sica', 'lance', 'katana', 'yumi', 'longbow', 'crossbow', 'dangpa', 'kanabo', 'langya', 'nobori', 'vexillum', 'pamitl', 'qiang', 'rapier', 'adams', 'zweihander', 'clava'];
const EDGE_SHIELDS = ['turs', 'oval', 'germanic', 'kalkan', 'scissores', 'rodela', 'chimalli', 'scutum'];

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');

/** The weapon kinds and shield kinds a pilot fight's replay lists (HRPL v3's WEAPONS and SHIELDS tables, replay.mjs). */
function replayKinds(name) {
  const raw = gunzipSync(readFileSync(join(REPLAYS, `${name}.bytes`)));
  let at = 4;
  const u8 = () => raw.readUInt8(at++);
  const u16 = () => { const v = raw.readUInt16LE(at); at += 2; return v; };
  const str = () => { const n = u8(); const s = raw.toString('utf8', at, at + n); at += n; return s; };
  const version = u16();
  if (version < 6) throw new Error(`${name}: HRPL v${version} has no SHIELDS table: run unity/Tools~/replay.mjs`);
  at += 2 + 4 + 2 + 4 + 4;
  str(); str();
  at += 4 + 4 + 1 + 4 + 4 + 4;
  const features = u16();
  at += features * (1 + 12 + 12 + 4 + 4);
  str(); // (v5, G8: the place)
  const weapons = [];
  for (let i = u8(); i > 0; i -= 1) { weapons.push(str()); at += 12; }
  const shields = [];
  for (let i = u8(); i > 0; i -= 1) { shields.push(str()); at += 4; }
  return { weapons, shields };
}

/** The share of a mesh's triangles whose winding agrees with their vertices' normals (a flipped winding or normal would show here). */
function agreement(mesh) {
  let agree = 0;
  let total = 0;
  const p = mesh.positions;
  const n = mesh.normals;
  for (let t = 0; t < mesh.indices.length; t += 3) {
    const [a, b, c] = [mesh.indices[t], mesh.indices[t + 1], mesh.indices[t + 2]];
    const u = [p[b * 3] - p[a * 3], p[b * 3 + 1] - p[a * 3 + 1], p[b * 3 + 2] - p[a * 3 + 2]];
    const v = [p[c * 3] - p[a * 3], p[c * 3 + 1] - p[a * 3 + 1], p[c * 3 + 2] - p[a * 3 + 2]];
    const cross = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]];
    const length = Math.hypot(...cross);
    if (length < 1e-12) continue;
    const mean = [0, 1, 2].map((k) => n[a * 3 + k] + n[b * 3 + k] + n[c * 3 + k]);
    total += 1;
    if (cross[0] * mean[0] + cross[1] * mean[1] + cross[2] * mean[2] > 0) agree += 1;
  }
  return total ? agree / total : 1;
}

/** three's own counts of what its primitives make (r128 formulas), checked against threelite's: a wrong grid would show here before anything is baked. */
function checkPrimitives() {
  const fail = (what) => { throw new Error(`threelite: ${what}`); };
  const count = (geometry) => [geometry.attributes.position.count, geometry.index ? geometry.index.array.length : geometry.attributes.position.count];
  const eq = (name, got, want) => { if (got[0] !== want[0] || got[1] !== want[1]) fail(`${name} made ${got}, r128 makes ${want}`); };
  eq('Box', count(new BoxGeometry(1, 2, 3)), [24, 36]);
  eq('Box 2x3x4', count(new BoxGeometry(1, 1, 1, 2, 3, 4)), [94, 312]);
  eq('Cylinder 8', count(new CylinderGeometry(1, 1, 1, 8)), [2 * 9 + 2 * (8 + 9), 8 * 6 + 2 * 8 * 3]);
  eq('Cone 6 open', count(new ConeGeometry(1, 1, 6, 1, true)), [2 * 7, 6 * 6]);
  eq('Sphere 12x10', count(new SphereGeometry(1, 12, 10)), [13 * 11, 12 * (10 - 1) * 6]);
  eq('Sphere half', count(new SphereGeometry(1, 14, 8, 0, Math.PI * 2, 0, Math.PI / 2)), [15 * 9, 14 * 8 * 6 - 14 * 3]);
  eq('Torus 6x12', count(new TorusGeometry(1, 0.1, 6, 12)), [7 * 13, 6 * 12 * 6]);
  eq('Lathe', count(new LatheGeometry([new Vector2(1, 0), new Vector2(2, 1), new Vector2(1, 2)], 10)), [11 * 3, 10 * 2 * 6]);
  eq('Tube', count(new TubeGeometry(new CatmullRomCurve3([new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 2, 0)]), 8, 0.1, 5)), [9 * 6, 8 * 5 * 6]);
}

async function make() {
  checkPrimitives();
  const meshes = await bakeAll();
  const file = encode(meshes);
  const used = { weapons: new Set(), shields: new Set() };
  const pilots = {};
  for (const name of PILOTS) {
    const kinds = replayKinds(name);
    pilots[name] = kinds;
    for (const k of kinds.weapons) used.weapons.add(k);
    for (const k of kinds.shields) used.shields.add(k);
  }
  const wanted = new Set([...used.weapons].map((k) => `w:${k}`).concat([...used.shields].map((k) => `s:${k}`), EDGE_KINDS.map((k) => `w:${k}`), EDGE_SHIELDS.map((k) => `s:${k}`)));
  const entries = meshes.map((mesh) => {
    const p = mesh.positions;
    const box = [Infinity, Infinity, Infinity, -Infinity, -Infinity, -Infinity];
    for (let i = 0; i < p.length; i += 3) for (let k = 0; k < 3; k += 1) { box[k] = Math.min(box[k], p[i + k]); box[3 + k] = Math.max(box[3 + k], p[i + k]); }
    const wide = p.length / 3 > 65535;
    const body = Buffer.concat([
      Buffer.from(Float32Array.from(mesh.positions).buffer), Buffer.from(Float32Array.from(mesh.normals).buffer), Buffer.from(Uint8Array.from(mesh.colours).buffer),
      Buffer.from(Uint8Array.from(mesh.smooth).buffer), Buffer.from(Uint8Array.from(mesh.metal).buffer), Buffer.from((wide ? Uint32Array : Uint16Array).from(mesh.indices).buffer),
    ]);
    const entry = {
      key: mesh.key,
      kind: mesh.kind,
      vertices: p.length / 3,
      triangles: mesh.indices.length / 3,
      defaultTint: mesh.defaultTint,
      box: box.map((v) => (Number.isFinite(v) ? v : 0)),
      agree: Math.round(agreement(mesh) * 10000) / 10000,
      sha256: createHash('sha256').update(body).digest('hex'),
    };
    if (wanted.has(`${mesh.kind ? 's' : 'w'}:${mesh.key}`)) {
      entry.full = {
        positions: b64(Float32Array.from(mesh.positions)),
        normals: b64(Float32Array.from(mesh.normals)),
        rgba: b64(Uint8Array.from(mesh.colours)),
        smooth: b64(Uint8Array.from(mesh.smooth)),
        metal: b64(Uint8Array.from(mesh.metal)),
        indices: b64(Uint16Array.from(mesh.indices)),
      };
    }
    return entry;
  });
  // placements: what updateArms gave at the frames replay.mjs sampled (its golden files, written with the replays)
  const placements = [];
  for (const name of PILOTS) {
    const path = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', `${name}.json`);
    if (!existsSync(path)) continue;
    const golden = JSON.parse(readFileSync(path, 'utf8'));
    for (const sample of golden.samples) {
      sample.fighters.forEach((fighter, index) => {
        const { main, off, shield } = fighter.arms ?? {};
        if (!main && !off && !shield) return;
        placements.push({ replay: name, frame: sample.frame, fighter: index, main: main ?? [], off: off ?? [], shield: shield ?? [] });
      });
    }
  }
  const json = { version: 1, source: 'unity/Tools~/golden/weapons.mjs', pilots: Object.entries(pilots).map(([replay, kinds]) => ({ replay, weapons: kinds.weapons, shields: kinds.shields })), meshes: entries, placements };
  return { file, text: `${JSON.stringify(json, null, 1)}\n` };
}

const { file, text } = await make();
if (process.argv.includes('--check')) {
  const sameFile = existsSync(MESHES) && readFileSync(MESHES).equals(file);
  const sameJson = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text;
  console.log(`weaponmeshes.bytes: ${file.length} bytes, ${sameFile ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  console.log(`weapons.json: ${text.length} bytes, ${sameJson ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(sameFile && sameJson ? 0 : 1);
}
mkdirSync(dirname(MESHES), { recursive: true });
writeFileSync(MESHES, file);
writeFileSync(OUT, text, 'utf8');
console.log(`weaponmeshes.bytes: ${file.length} bytes; weapons.json: ${text.length} bytes`);
