// The golden of unity/Assets/Hacs/Viewer/Armour/Loft/V8Math.cs: Math.sin, Math.cos, Math.atan, Math.atan2 and Math.hypot (the last for JsMath.Hypot) as this Node (V8, fdlibm) computes them,
// for arguments of the kinds the loft's fit meets (angles round a ring, angles of atan2, ring-sized sines, ties on the axes). Node 22.
//
//   node unity/Tools~/golden/v8math.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/v8math.json
//   node unity/Tools~/golden/v8math.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { root } from './run.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'v8math.json');
const b64 = (values) => { const typed = Float64Array.from(values); return Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64'); };

// mulberry32: a fixed seed, so a rerun writes the same bytes
let state = 0x9e3779b9;
const random = () => {
  state = (state + 0x6d2b79f5) | 0;
  let t = Math.imul(state ^ (state >>> 15), 1 | state);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};

const angles = [];
for (let i = 0; i < 4000; i += 1) angles.push((random() * 2 - 1) * 8);
for (const sides of [8, 11, 16, 18, 20, 24, 32, 36, 48, 64, 128]) for (let step = -sides; step <= 2 * sides; step += 1) angles.push((step / sides) * Math.PI * 2, (step / sides) * Math.PI);
for (let k = -40; k <= 40; k += 1) angles.push((k * Math.PI) / 2, (k * Math.PI) / 4, (k * Math.PI) / 2 + 1e-12, (k * Math.PI) / 2 - 1e-12);
for (const x of [0, -0, 1e-9, 0.5, 1, Math.PI / 20, Math.PI / 24, Math.PI / 36, Math.PI / 18]) angles.push(x, -x);
const pairs = [];
for (let i = 0; i < 4000; i += 1) pairs.push([(random() * 2 - 1) * 0.3, (random() * 2 - 1) * 0.3]);
for (let i = 0; i < 200; i += 1) pairs.push([(random() * 2 - 1) * 0.3, 0], [0, (random() * 2 - 1) * 0.3], [0.1, 0.1], [-0.1, 0.1], [0.1, -0.1], [-0.1, -0.1], [1e-18, 0.2], [0.2, 1e-18]);
pairs.push([0, 0], [-0, 0], [0, -0], [-0, -0], [1, 1], [1, 0], [0, 1], [Infinity, 1], [1, Infinity]);
const atans = pairs.map(([y, x]) => y / (x || 1)).filter(Number.isFinite);

const json = {
  version: 1,
  source: 'unity/Tools~/golden/v8math.mjs',
  angles: b64(angles), sin: b64(angles.map(Math.sin)), cos: b64(angles.map(Math.cos)),
  y: b64(pairs.map((p) => p[0])), x: b64(pairs.map((p) => p[1])), atan2: b64(pairs.map(([y, x]) => Math.atan2(y, x))),
  atanIn: b64(atans), atan: b64(atans.map(Math.atan)),
  hypot: b64(pairs.map(([y, x]) => Math.hypot(y, x))),
};
const text = `${JSON.stringify(json, null, 1)}\n`;
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text;
  console.log(`v8math.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`v8math.json: ${text.length} bytes, ${angles.length} angles, ${pairs.length} pairs`);
