// Test vectors for what slice G4-W2 added to unity/Tools~/threelite.mjs (the section "SLICE G4-W2" and the r128 Color that replaced the hex-only one): inputs and the outputs
// threelite gives, 100 or more a method, so the lead can run the same inputs through the real three.js r128 in the game page and compare (the outputs are doubles, written
// as JSON numbers, which round-trip exactly). Node 22, no change to src/.
//
//   node unity/Tools~/golden/threelite-w2.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/threelite-w2.json
//   node unity/Tools~/golden/threelite-w2.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// Each entry of `cases` is { method, class, inputs: [...], outputs: [...] } rows; how to replay a row in the page is in `replay`. The generator is a fixed-seed PRNG
// (mulberry32), so a rerun writes the same bytes.

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { root } from './run.mjs';
import { Box3, BufferGeometry, Color, Float32BufferAttribute, Texture, Vector3 } from '../threelite.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'threelite-w2.json');

let seed = 20261205;
function random() {
  seed = (seed + 0x6d2b79f5) | 0;
  let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
}
const between = (a, b) => a + (b - a) * random();
const hexOf = () => Math.floor(random() * 0x1000000);
const N = 120;
const NAMES = ['red', 'white', 'steelblue', 'darkgoldenrod', 'ivory', 'black', 'tomato', 'slategray', 'peru', 'khaki'];

const rgb = (c) => [c.r, c.g, c.b];
const rows = (count, make) => Array.from({ length: count }, make);

const cases = [];
const add = (klass, method, inputs, outputs) => cases.push({ class: klass, method, rows: inputs.map((input, i) => ({ inputs: input, outputs: outputs[i] })) });

// Color
{
  const hexes = rows(N, hexOf);
  add('Color', 'constructor(hex) / getHex / getHexString', hexes.map((h) => [h]), hexes.map((h) => { const c = new Color(h); return [...rgb(c), c.getHex(), c.getHexString()]; }));
  const styles = rows(N, (_, i) => {
    const k = i % 5;
    if (k === 0) return `#${hexOf().toString(16).padStart(6, '0')}`;
    if (k === 1) return `#${Math.floor(random() * 4096).toString(16).padStart(3, '0')}`;
    if (k === 2) return `rgb(${Math.floor(random() * 256)},${Math.floor(random() * 256)},${Math.floor(random() * 256)})`;
    if (k === 3) return `hsl(${Math.floor(random() * 360)},${Math.floor(random() * 101)}%,${Math.floor(random() * 101)}%)`;
    return NAMES[Math.floor(random() * NAMES.length)];
  });
  add('Color', 'constructor(string) (setStyle)', styles.map((s) => [s]), styles.map((s) => { const c = new Color(s); return [...rgb(c), c.getHex()]; }));
  const hsl = rows(N, () => [between(-2, 3), between(-0.2, 1.2), between(-0.2, 1.2)]);
  add('Color', 'setHSL(h, s, l)', hsl, hsl.map(([h, s, l]) => { const c = new Color().setHSL(h, s, l); return rgb(c); }));
  const colours = rows(N, () => [random(), random(), random()]);
  add('Color', 'getHSL(target)', colours, colours.map(([r, g, b]) => { const t = { h: 0, s: 0, l: 0 }; new Color(r, g, b).getHSL(t); return [t.h, t.s, t.l]; }));
  const offsets = rows(N, () => [random(), random(), random(), between(-1, 1), between(-0.5, 0.5), between(-0.5, 0.5)]);
  add('Color', 'offsetHSL(h, s, l)', offsets, offsets.map(([r, g, b, h, s, l]) => rgb(new Color(r, g, b).offsetHSL(h, s, l))));
  const pairs = rows(N, () => [random(), random(), random(), random(), random(), random(), random()]);
  add('Color', 'lerp(color, alpha)', pairs, pairs.map(([r, g, b, r2, g2, b2, a]) => rgb(new Color(r, g, b).lerp(new Color(r2, g2, b2), a))));
  add('Color', 'lerpColors(c1, c2, alpha)', pairs, pairs.map(([r, g, b, r2, g2, b2, a]) => rgb(new Color().lerpColors(new Color(r, g, b), new Color(r2, g2, b2), a))));
  add('Color', 'add(color)', pairs, pairs.map(([r, g, b, r2, g2, b2]) => rgb(new Color(r, g, b).add(new Color(r2, g2, b2)))));
  add('Color', 'sub(color)', pairs, pairs.map(([r, g, b, r2, g2, b2]) => rgb(new Color(r, g, b).sub(new Color(r2, g2, b2)))));
  add('Color', 'multiply(color)', pairs, pairs.map(([r, g, b, r2, g2, b2]) => rgb(new Color(r, g, b).multiply(new Color(r2, g2, b2)))));
  const scalars = rows(N, () => [random(), random(), random(), between(-0.5, 2)]);
  add('Color', 'multiplyScalar(s)', scalars, scalars.map(([r, g, b, s]) => { const c = new Color(r, g, b).multiplyScalar(s); return [...rgb(c), c.getHex()]; }));
  add('Color', 'addScalar(s)', scalars, scalars.map(([r, g, b, s]) => rgb(new Color(r, g, b).addScalar(s))));
}

// Vector3.setScalar
{
  const inputs = rows(N, () => [between(-5, 5), between(-5, 5), between(-5, 5), between(-3, 3)]);
  add('Vector3', 'setScalar(s)', inputs, inputs.map(([x, y, z, s]) => { const v = new Vector3(x, y, z).setScalar(s); return [v.x, v.y, v.z]; }));
}

// BufferGeometry.computeBoundingBox, Box3.setFromBufferAttribute
{
  const clouds = rows(N, () => rows(1 + Math.floor(random() * 12), () => [between(-2, 2), between(-2, 2), between(-2, 2)]).flat());
  add('BufferGeometry', 'computeBoundingBox() on a position attribute (itemSize 3; the inputs are the flat positions, rounded to float32 by the attribute)', clouds, clouds.map((flat) => {
    const geometry = new BufferGeometry();
    geometry.setAttribute('position', new Float32BufferAttribute(flat, 3));
    geometry.computeBoundingBox();
    return [...geometry.boundingBox.min.toArray(), ...geometry.boundingBox.max.toArray()];
  }));
  add('Box3', 'setFromBufferAttribute(attribute)', clouds, clouds.map((flat) => {
    const box = new Box3().setFromBufferAttribute(new Float32BufferAttribute(flat, 3));
    return [...box.min.toArray(), ...box.max.toArray()];
  }));
}

void Texture;
const json = {
  version: 1,
  source: 'unity/Tools~/golden/threelite-w2.mjs',
  replay: 'For each row, build the object from `inputs` as the method name says (Color: new THREE.Color(...) or .set..., rgb outputs are r, g, b; geometry rows: flat positions into a Float32BufferAttribute of itemSize 3) and compare the numbers with `outputs` (exact: ===).',
  cases,
};
const text = `${JSON.stringify(json)}\n`;
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text;
  console.log(`threelite-w2.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`threelite-w2.json: ${text.length} bytes, ${cases.length} methods, ${cases.reduce((n, c) => n + c.rows.length, 0)} rows`);
