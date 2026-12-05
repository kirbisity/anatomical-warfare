// G4-W1: test vectors for threelite.mjs's R128Color (three.js r128 `Color`): 120 vectors per method, deterministic.
// Writes unity/Assets/Hacs/Viewer/Tests/Golden/threelite-w1.json; `--check` compares without writing.
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const { R128Color } = await import(pathToFileURL(join(here, '..', 'threelite.mjs')).href);
const out = join(here, '..', '..', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'threelite-w1.json');

let s = 12345;
const rnd = () => ((s = (Math.imul(s, 1664525) + 1013904223) >>> 0) / 4294967296);
const N = 120;
const bitsOf = (x) => { const v = new DataView(new ArrayBuffer(8)); v.setFloat64(0, x); return v.getBigUint64(0).toString(16).padStart(16, '0'); };
const rgb = (c) => [bitsOf(c.r), bitsOf(c.g), bitsOf(c.b)];

const vec = { setHex: [], setRGB: [], setStyle: [], getHex: [], getHexString: [], multiplyScalar: [], lerp: [], equals: [], setScalar: [] };
for (let i = 0; i < N; i++) {
  const hex = i < 4 ? [0, 0xffffff, 0xc8262c, 0x2457c5][i] : Math.floor(rnd() * 0x1000000);
  const c = new R128Color().setHex(hex);
  vec.setHex.push({ hex, rgb: rgb(c) });
  vec.getHex.push({ rgb: rgb(c), hex: c.getHex() });
  vec.getHexString.push({ rgb: rgb(c), text: c.getHexString() });
  const r = rnd(), g = rnd(), b = rnd();
  vec.setRGB.push({ in: [bitsOf(r), bitsOf(g), bitsOf(b)], rgb: rgb(new R128Color().setRGB(r, g, b)) });
  const sc = rnd();
  vec.setScalar.push({ in: bitsOf(sc), rgb: rgb(new R128Color().setScalar(sc)) });
  const f = rnd() * 3 - 0.5;
  const m = new R128Color().setHex(hex).multiplyScalar(f);
  vec.multiplyScalar.push({ hex, f: bitsOf(f), rgb: rgb(m) });
  const h2 = Math.floor(rnd() * 0x1000000), a = rnd();
  const l = new R128Color().setHex(hex).lerp(new R128Color().setHex(h2), a);
  vec.lerp.push({ hex, hex2: h2, alpha: bitsOf(a), rgb: rgb(l) });
  vec.equals.push({ hex, hex2: i % 3 === 0 ? hex : h2, equal: new R128Color().setHex(hex).equals(new R128Color().setHex(i % 3 === 0 ? hex : h2)) });
  const style = i % 3 === 0 ? '#' + hex.toString(16).padStart(6, '0')
    : i % 3 === 1 ? `rgb(${hex >> 16}, ${(hex >> 8) & 255}, ${hex & 255})`
    : '#' + ((hex >> 12) & 15).toString(16) + ((hex >> 8) & 15).toString(16) + ((hex >> 4) & 15).toString(16);
  vec.setStyle.push({ style, rgb: rgb(new R128Color().setStyle(style)) });
}
const text = JSON.stringify({ version: 1, source: 'unity/Tools~/threelite.mjs R128Color (three.js r128 Color)', vectors: vec }, null, 1) + '\n';
if (process.argv.includes('--check')) {
  const have = readFileSync(out, 'utf8').replace(/\r\n/g, '\n');
  if (have !== text) { console.error('threelite-w1.json is stale'); process.exit(1); }
  console.log('threelite-w1.json up to date');
} else { writeFileSync(out, text); console.log('wrote', out, text.length); }
