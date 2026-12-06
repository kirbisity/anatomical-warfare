// The golden of unity/Assets/Hacs/Sim/Core/Foundation/V8Ieee754.cs and JsMath (slice M1): every Math function JsMath exposes, as this Node
// (22.23.5, V8 12.4) computes it, bit for bit. Three parts, all in Tests/Golden/v8ieee.json:
//   edges   named edge cases (+-0, subnormals, +-Infinity, NaN, near multiples of pi/2, huge arguments, each function's thresholds, pow's and
//           atan2's special pairs), arguments and results written out as float64 (base64);
//   spread  a seeded spread of 1,048,576 arguments per function (4 families of 262,144: everyday, random bits, magnitudes, the function's hard
//           cases), written as recipes (the C# test draws the same arguments with the same mulberry32) and a 64-bit hash of the results per
//           chunk of 65,536 (NaN as one value: JS cannot see a payload);
//   fights  the arguments the pilot fights feed each function, from v8ieee-fights.mjs (the source's own run, hooked in memory: see there).
//           All of them are ~30 M distinct tuples (~360 MB gzipped), too many to commit: Tests/Golden/v8ieee-fights.bin.gz holds a sample,
//           every k-th distinct tuple of each function in first-seen order (at most 32,768 each), its results hashed per chunk here; --full
//           writes all of them, with their hashes, to a folder, which the C# test checks when HACS_V8IEEE_FULL names it.
//
//   node unity/Tools~/golden/v8ieee.mjs                 writes both files (runs the fights: a few minutes)
//   node unity/Tools~/golden/v8ieee.mjs --check         builds them again and compares them with the files (exit 1 if one differs)
//   node unity/Tools~/golden/v8ieee.mjs --full <dir>    also writes every distinct argument of the fights and their hashes into <dir>
//   node unity/Tools~/golden/v8ieee.mjs --dump <fn> spread <family> <chunk> | fights <chunk> [full file]
//                                                       prints that chunk's arguments and Node's results, one line per index (hex bits), so a
//                                                       chunk the C# test reports can be searched for its first differing index

import { execFileSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { gunzipSync, gzipSync } from 'node:zlib';
import { root } from './run.mjs';

const GOLDEN = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Golden');
const OUT = join(GOLDEN, 'v8ieee.json');
const FIGHTS = join(GOLDEN, 'v8ieee-fights.bin.gz');
const FAMILY = 262144;
const CHUNK = 65536;

// ---- the functions, as JsMath names them; each takes its arguments from an array ----
const FNS = {
  sin: { arity: 1, f: (a) => Math.sin(a[0]) },
  cos: { arity: 1, f: (a) => Math.cos(a[0]) },
  tan: { arity: 1, f: (a) => Math.tan(a[0]) },
  asin: { arity: 1, f: (a) => Math.asin(a[0]) },
  acos: { arity: 1, f: (a) => Math.acos(a[0]) },
  atan: { arity: 1, f: (a) => Math.atan(a[0]) },
  atan2: { arity: 2, f: (a) => Math.atan2(a[0], a[1]) },
  exp: { arity: 1, f: (a) => Math.exp(a[0]) },
  log: { arity: 1, f: (a) => Math.log(a[0]) },
  log2: { arity: 1, f: (a) => Math.log2(a[0]) },
  log10: { arity: 1, f: (a) => Math.log10(a[0]) },
  cbrt: { arity: 1, f: (a) => Math.cbrt(a[0]) },
  tanh: { arity: 1, f: (a) => Math.tanh(a[0]) },
  // `**` and Math.pow are one function (Number::exponentiate); checked equal on every argument below.
  pow: { arity: 2, f: (a) => { const r = a[0] ** a[1]; if (!Object.is(r, Math.pow(a[0], a[1])) && !(Number.isNaN(r) && Number.isNaN(Math.pow(a[0], a[1])))) throw new Error(`** and Math.pow differ at ${a}`); return r; } },
  sqrt: { arity: 1, f: (a) => Math.sqrt(a[0]) },
  fround: { arity: 1, f: (a) => Math.fround(a[0]) },
  hypot2: { arity: 2, f: (a) => Math.hypot(a[0], a[1]) },
  hypot3: { arity: 3, f: (a) => Math.hypot(a[0], a[1], a[2]) },
  hypot4: { arity: 4, f: (a) => Math.hypot(a[0], a[1], a[2], a[3]) },
};

// ---- float64 bits ----
const buf = new ArrayBuffer(8);
const F = new Float64Array(buf);
const U = new Uint32Array(buf); // little-endian: U[0] low word, U[1] high word
const fromWords = (hi, lo) => { U[1] = hi >>> 0; U[0] = lo >>> 0; return F[0]; };
const hiOf = (x) => { F[0] = x; return U[1]; };
const loOf = (x) => { F[0] = x; return U[0]; };
/** x moved by `ulps` steps of its bit pattern (sign and magnitude: the bits as an integer). */
const nudge = (x, ulps) => {
  F[0] = x;
  let lo = U[0] + ulps;
  let hi = U[1];
  while (lo >= 4294967296) { lo -= 4294967296; hi += 1; }
  while (lo < 0) { lo += 4294967296; hi -= 1; }
  U[0] = lo; U[1] = hi >>> 0;
  return F[0];
};

// ---- the 64-bit chunk hash (two 32-bit lanes: FNV-1a over the 8 bytes, a murmur3 step over the 2 words), NaN as one value ----
const rotl = (x, r) => ((x << r) | (x >>> (32 - r))) >>> 0;
function hasher() {
  let h1 = 0x811c9dc5;
  let h2 = 0x9747b28c;
  const word = (w) => {
    for (let b = 0; b < 4; b += 1) h1 = Math.imul(h1 ^ ((w >>> (8 * b)) & 0xff), 0x01000193) >>> 0;
    let k = Math.imul(w, 0xcc9e2d51) >>> 0;
    k = rotl(k, 15);
    k = Math.imul(k, 0x1b873593) >>> 0;
    h2 = (h2 ^ k) >>> 0;
    h2 = rotl(h2, 13);
    h2 = (Math.imul(h2, 5) + 0xe6546b64) >>> 0;
  };
  return {
    add(x) {
      if (Number.isNaN(x)) { word(0); word(0x7ff80000); return; }
      F[0] = x;
      const lo = U[0];
      const hi = U[1];
      word(lo);
      word(hi);
    },
    hex: () => h1.toString(16).padStart(8, '0') + h2.toString(16).padStart(8, '0'),
  };
}

// ---- the spread: mulberry32 draws turned into arguments by recipes (V8Ieee754GoldenTests.cs Draw has the same) ----
function mulberry(seed) {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) >>> 0;
    let t = Math.imul(state ^ (state >>> 15), 1 | state);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return (t ^ (t >>> 14)) >>> 0;
  };
}

const PIO2 = Math.PI / 2;
/**
 * One argument from a recipe:
 *   ['uniform', a, b]       a + (b - a) * u, u = draw / 2^32                                          1 draw
 *   ['bits']                the double of two draws (high word, low word)                             2 draws
 *   ['log', lo, hi, signed] 2^e * 1.m, e uniform in [lo, hi] (draw % n), m from two draws; signed: a draw's low bit is the sign   4 draws
 *   ['near', [bases], ulps] a base (draw % n), nudged by draw % (2 ulps + 1) - ulps steps, negated if a draw's low bit is set     3 draws
 *   ['pio2', kmax, ulps]    k * (pi/2), k = 1 + draw % kmax, nudged and signed as 'near'               3 draws
 *   ['int', lo, hi]         lo + draw % (hi - lo + 1)                                                 1 draw
 *   ['subnormal']           high word draw & 0x800FFFFF, low word a draw: a subnormal or +-0          2 draws
 */
function drawArg(recipe, next) {
  switch (recipe[0]) {
    case 'uniform': return recipe[1] + (recipe[2] - recipe[1]) * (next() / 4294967296);
    case 'bits': { const hi = next(); const lo = next(); return fromWords(hi, lo); }
    case 'log': {
      const sign = next() & 1;
      const e = recipe[1] + (next() % (recipe[2] - recipe[1] + 1));
      const mh = next() & 0xfffff;
      const ml = next();
      return fromWords(((recipe[3] && sign ? 0x80000000 : 0) | ((e + 1023) << 20) | mh) >>> 0, ml);
    }
    case 'near': case 'pio2': {
      const d = next();
      const base = recipe[0] === 'near' ? recipe[1][d % recipe[1].length] : (1 + (d % recipe[1])) * PIO2;
      const off = (next() % (2 * recipe[2] + 1)) - recipe[2];
      const sign = next() & 1;
      const x = nudge(base, off);
      return sign ? -x : x;
    }
    case 'int': return recipe[1] + (next() % (recipe[2] - recipe[1] + 1));
    case 'subnormal': { const hi = next() & 0x800fffff; const lo = next(); return fromWords(hi, lo); }
    default: throw new Error(`v8ieee: no recipe ${recipe[0]}`);
  }
}

const LN2 = Math.LN2;
const TEN = [1]; for (let i = 1; i <= 22; i += 1) TEN.push(TEN[i - 1] * 10); // exact powers of ten
const TWO = []; for (let e = -60; e <= 60; e += 1) TWO.push(2 ** e);
/** Per function, its four families; a family is one recipe per argument. */
const SPREAD = {
  sin: [[['uniform', -30, 30]], [['bits']], [['log', -40, 40, true]], [['pio2', 4294967296, 64]]],
  tan: [[['uniform', -30, 30]], [['bits']], [['log', -40, 40, true]], [['pio2', 1048576, 64]]],
  asin: [[['uniform', -1, 1]], [['bits']], [['log', -60, 1, true]], [['near', [0.5, 0.975, 1, 2 ** -27, 2 ** -57, 0.4999999999999999], 1 << 20]]],
  atan: [[['uniform', -10, 10]], [['bits']], [['log', -70, 70, true]], [['near', [0.4375, 0.6875, 1.1875, 2.4375, 2 ** 66, 2 ** -27, 1], 1 << 16]]],
  atan2: [[['uniform', -10, 10], ['uniform', -10, 10]], [['bits'], ['bits']], [['log', -80, 80, true], ['log', -80, 80, true]], [['log', -300, 300, true], ['log', -300, 300, true]]],
  exp: [[['uniform', -50, 50]], [['bits']], [['log', -60, 10, true]], [['near', [709.782712893384, 745.1332191019411, 708.3964185322641, 0.5 * LN2, 1.5 * LN2, 1, 2 ** -28, 56 * LN2], 1 << 16]]],
  log: [[['uniform', 0, 100]], [['bits']], [['log', -1022, 1023, false]], [['near', [1, ...TWO, ...TEN], 1 << 12]]],
  cbrt: [[['uniform', -1000, 1000]], [['bits']], [['log', -1022, 1023, true]], [['subnormal']]],
  tanh: [[['uniform', -25, 25]], [['bits']], [['log', -60, 6, true]], [['near', [22, 1, 2 ** -28, 0.5 * LN2, 1.5 * LN2, 2 ** -54], 1 << 16]]],
  pow: [[['uniform', 0, 10], ['uniform', -10, 10]], [['bits'], ['bits']], [['log', -30, 30, true], ['int', -64, 64]], [['near', [1, 0.5, 2, 10, 0.9], 1 << 20], ['log', -4, 70, true]]],
  sqrt: [[['uniform', 0, 1000]], [['bits']], [['log', -1022, 1023, true]], [['subnormal']]],
  fround: [[['uniform', -1000, 1000]], [['bits']], [['log', -160, 140, true]], [['near', [1, 3.4028234663852886e38, 1.1754943508222875e-38, 1.401298464324817e-45, 0.1], 1 << 24]]],
  hypot2: [[['uniform', -10, 10], ['uniform', -10, 10]], [['bits'], ['bits']], [['log', -500, 500, true], ['log', -500, 500, true]], [['log', -1022, 1023, true], ['log', -1022, 1023, true]]],
};
SPREAD.cos = SPREAD.sin;
SPREAD.acos = SPREAD.asin;
SPREAD.log2 = SPREAD.log;
SPREAD.log10 = SPREAD.log;
SPREAD.hypot3 = SPREAD.hypot2.map((family) => [...family, family[0]]);
SPREAD.hypot4 = SPREAD.hypot2.map((family) => [...family, ...family]);

const seedOf = (name, family) => { let h = 0x811c9dc5; for (const c of `${name}/${family}`) h = Math.imul(h ^ c.charCodeAt(0), 0x01000193) >>> 0; return h; };

/** Calls `each(args, result)` for every argument tuple of a function's family, in order. */
function runFamily(name, family, each) {
  const recipes = SPREAD[name][family];
  const next = mulberry(seedOf(name, family));
  const args = new Array(recipes.length);
  const f = FNS[name].f;
  for (let i = 0; i < FAMILY; i += 1) {
    for (let a = 0; a < recipes.length; a += 1) args[a] = drawArg(recipes[a], next);
    each(args, f(args));
  }
}

function spread() {
  const out = {};
  for (const name of Object.keys(FNS)) {
    const families = [];
    for (let family = 0; family < 4; family += 1) {
      const hashes = [];
      let h = hasher();
      let at = 0;
      runFamily(name, family, (args, r) => {
        h.add(r);
        at += 1;
        if (at % CHUNK === 0) { hashes.push(h.hex()); h = hasher(); }
      });
      families.push({ seed: seedOf(name, family), recipes: SPREAD[name][family], hashes });
    }
    out[name] = families;
  }
  return out;
}

// ---- the edges ----
const b64 = (values) => { const typed = Float64Array.from(values); return Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64'); };
const around = (x, n = 2) => { const out = []; for (let d = -n; d <= n; d += 1) out.push(nudge(x, d)); return out; };
const signed = (list) => list.flatMap((x) => [x, -x]);
const SPECIAL = [0, -0, Infinity, -Infinity, NaN, ...signed([5e-324, 1e-323, 2.225073858507201e-308, 2.2250738585072014e-308, Number.MAX_VALUE, 1, 0.5, 2, 3, 1e-300, 1e300,
  2 ** -28, 2 ** -27, 2 ** -54, 2 ** -1022, 2 ** 1023, Math.PI, Math.PI / 2, Math.PI / 4, Math.E, 1e22, 0.1, 10, 100, 1e-10, 1 - 2 ** -53, 1 + 2 ** -52])];

function unaryEdges(name) {
  const xs = [...SPECIAL];
  const push = (...values) => { for (const v of values) xs.push(v); };
  if (name === 'sin' || name === 'cos' || name === 'tan') {
    for (let k = -100; k <= 100; k += 1) push(...around((k * Math.PI) / 2, 3), ...around((k * Math.PI) / 4, 1));
    for (const k of [1e3, 1e4, 1e5, 1e6, 1e7, 524287, 524288, 524289, 2 ** 26, 2 ** 30, 2 ** 40, 2 ** 52]) push(...signed(around(k * PIO2, 2)));
    push(...signed([3 * Math.PI / 4, 2 ** 19 * PIO2, fromWords(0x413921fb, 0xffffffff), fromWords(0x41392200, 0), 1e10, 1e15, 1e20, 1e100, 1e200, 2 ** 60, 2 ** 100, 2 ** 500,
      2 ** 1000, 6381956970095103 * 2 ** 797, 5.319372648326541e255, 1.4148635303134124e166, 3.7714355640725455e17]));
    push(...signed(around(fromWords(0x3fe921fb, 0x54442d18), 3)), ...signed(around(fromWords(0x4002d97c, 0), 2)), ...signed(around(0.6744, 2)), ...signed(around(fromWords(0x3fe59428, 0), 2)));
    push(...signed(around(0.3, 2)), ...signed(around(0.78125, 2)), ...signed(around(2 ** -27, 1)), ...signed(around(2 ** -28, 1)));
  }
  if (name === 'asin' || name === 'acos') push(...signed([...around(0.5, 3), ...around(0.975, 3), ...around(fromWords(0x3fef3333, 0), 2), ...around(1, 3), ...around(2 ** -57, 1), ...around(2 ** -27, 1)]));
  if (name === 'atan') push(...signed([...around(0.4375, 2), ...around(0.6875, 2), ...around(1.1875, 2), ...around(2.4375, 2), ...around(2 ** 66, 2), ...around(2 ** -27, 1), ...around(2 ** -29, 1)]));
  if (name === 'exp' || name === 'tanh') {
    push(...signed([...around(709.782712893384, 3), ...around(745.1332191019411, 3), ...around(708.3964185322641, 2), ...around(0.5 * LN2, 2), ...around(1.5 * LN2, 2), ...around(56 * LN2, 2),
      ...around(22, 2), ...around(1, 2), 2 ** -28, 2 ** -54, 1024 * LN2, 1022 * LN2, 1021 * LN2]));
    for (let k = -1100; k <= 1030; k += 7) push(k * LN2);
  }
  if (name === 'log' || name === 'log2' || name === 'log10') {
    for (let e = -1074; e <= 1023; e += 1) push(2 ** e);
    for (let n = -323; n <= 308; n += 1) push(Number(`1e${n}`));
    push(...around(1, 5), ...around(2, 3), ...around(Math.E, 2), ...around(0.5, 2));
  }
  if (name === 'cbrt') { for (let n = -100; n <= 100; n += 1) push(n * n * n, (n * n * n) / 8); for (let e = -1074; e <= 1023; e += 3) push(2 ** e, -(2 ** e)); }
  if (name === 'sqrt') for (let n = 0; n <= 200; n += 1) push(n * n, n, nudge(n * n, 1));
  if (name === 'fround') push(...signed([...around(3.4028234663852886e38, 2), 3.4028235677973366e38, ...around(1.1754943508222875e-38, 2), ...around(1.401298464324817e-45, 2), 7.006492321624085e-46, 7.006492321624087e-46, 0.1, 1 / 3, 16777217, 16777219]));
  return xs.map((x) => [x]);
}

function binaryEdges(name) {
  const pairs = [];
  const grid = [0, -0, Infinity, -Infinity, NaN, ...signed([5e-324, 2.2250738585072014e-308, Number.MAX_VALUE, 1, 0.5, 2, 3, 1e-300, 1e300, 1 - 2 ** -53, 1 + 2 ** -52, 0.1])];
  if (name === 'pow') {
    const exps = [0, -0, Infinity, -Infinity, NaN, ...signed([1, 2, 3, 0.5, 1.5, 1 / 3, 1e-300, 1e300, 2 ** 31, 2 ** 31 + 1, 2 ** 52 + 1, 2 ** 53, 2 ** 53 + 2, 2 ** 64, 2 ** 64 + 2 ** 12, 1001, 1023,
      1024, 1074, 1075, 1076, 1074.5, 0.25, 0.75, 2 / 3, 4, 10, 1e10, 5e-324])];
    for (const x of grid) for (const y of exps) pairs.push([x, y]);
    for (const x of [2, 10, 0.5, 1.5, Math.E, 7]) for (const y of [1023, 1023.9999999999999, 1024, -1022, -1073, -1074, -1074.5, -1075, -1076, 308, 309, -307, -323, -324, 0.5, -0.5]) pairs.push([x, y], [-x, y]);
    for (let n = -40; n <= 40; n += 1) pairs.push([-2, n], [-3, n], [-0.5, n], [-1, n], [-10, n], [10, n]);
    for (const x of around(1, 4)) for (const y of [2 ** 31, 2 ** 40, 2 ** 52, 2 ** 60, 2 ** 64, 2 ** 70]) pairs.push([x, y], [x, -y], [-x, y]);
    for (const x of [0.25, 1.5, 3, 9.75]) for (const y of [0.25, 0.75, 2 / 3, 1.5, 2.5, 3]) pairs.push([x, y]);
  }
  if (name === 'atan2') {
    for (const y of grid) for (const x of grid) pairs.push([y, x]);
    for (const r of [2 ** 60, 2 ** 61, 2 ** 62, 2 ** -60, 2 ** -61, 2 ** -62]) for (const x of [1, -1, 3, -3]) pairs.push([x * r, x], [-x * r, x]);
    for (let k = -16; k <= 16; k += 1) pairs.push([Math.sin(k / 3), Math.cos(k / 3)], [k, 1], [1, k]);
  }
  if (name === 'hypot2') for (const a of grid) for (const b of grid) pairs.push([a, b]);
  return pairs;
}

function edges() {
  const out = {};
  for (const [name, fn] of Object.entries(FNS)) {
    let tuples;
    if (fn.arity === 1) tuples = unaryEdges(name);
    else if (fn.arity === 2) tuples = binaryEdges(name);
    else {
      const list = [0, -0, Infinity, -Infinity, NaN, 1, -2, 3e-300, 4e300, 5e-324];
      tuples = [];
      for (const a of list) for (const b of list) for (const c of list) tuples.push(fn.arity === 3 ? [a, b, c] : [a, b, c, 1]);
    }
    const entry = { count: tuples.length };
    for (let a = 0; a < fn.arity; a += 1) entry[`arg${a}`] = b64(tuples.map((t) => t[a]));
    entry.result = b64(tuples.map((t) => fn.f(t)));
    out[name] = entry;
  }
  return out;
}

// ---- the fights' arguments (v8ieee-fights.mjs, in processes of their own: the source's modules loaded there with the logging hooks) ----
/** { name -> { arity, count, values } } from the binary: per function, u8 name length, name, u8 arity, u32 count, count * arity f64 (LE). */
function readFights(gz) {
  const raw = gunzipSync(gz);
  const out = {};
  let at = 0;
  while (at < raw.length) {
    const length = raw[at]; at += 1;
    const name = raw.subarray(at, at + length).toString('latin1'); at += length;
    const arity = raw[at]; at += 1;
    const count = raw.readUInt32LE(at); at += 4;
    const values = new Float64Array(raw.buffer.slice(raw.byteOffset + at, raw.byteOffset + at + count * arity * 8));
    at += count * arity * 8;
    out[name] = { arity, count, values };
  }
  return out;
}

function encodeFights(fights) {
  const parts = [];
  for (const [name, { arity, count, values }] of Object.entries(fights)) {
    const head = Buffer.alloc(1 + name.length + 1 + 4);
    head[0] = name.length;
    head.write(name, 1, 'latin1');
    head[1 + name.length] = arity;
    head.writeUInt32LE(count, 2 + name.length);
    parts.push(head, Buffer.from(values.buffer, values.byteOffset, count * arity * 8));
  }
  return gzipSync(Buffer.concat(parts), { level: 9 });
}

/** The committed sample: per function every `stride`-th distinct tuple (first-seen order), stride = ceil(count / SAMPLE). */
const SAMPLE = 32768;
function sampleOf(full) {
  const out = {};
  for (const [name, { arity, count, values }] of Object.entries(full)) {
    const stride = Math.ceil(count / SAMPLE);
    const n = Math.ceil(count / stride);
    const picked = new Float64Array(n * arity);
    for (let i = 0; i < n; i += 1) for (let a = 0; a < arity; a += 1) picked[i * arity + a] = values[i * stride * arity + a];
    out[name] = { arity, count: n, values: picked, total: count, stride };
  }
  return out;
}

function fightHashes(fights) {
  const out = {};
  for (const [name, { arity, count, values, total, stride }] of Object.entries(fights)) {
    const fn = FNS[name];
    if (!fn || fn.arity !== arity) throw new Error(`v8ieee: fights logged ${name}/${arity}, which JsMath does not have`);
    const hashes = [];
    let h = hasher();
    const args = new Array(arity);
    for (let i = 0; i < count; i += 1) {
      for (let a = 0; a < arity; a += 1) args[a] = values[i * arity + a];
      h.add(fn.f(args));
      if ((i + 1) % CHUNK === 0 || i + 1 === count) { hashes.push(h.hex()); h = hasher(); }
    }
    out[name] = total === undefined ? { count, hashes } : { count, distinctInFights: total, stride, hashes };
  }
  return out;
}

const json = (tables) => `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/v8ieee.mjs', tables }, null, 1)}\n`;

function runFights(file) {
  execFileSync(process.execPath, [join(root, 'unity', 'Tools~', 'golden', 'v8ieee-fights.mjs'), file], { stdio: ['ignore', 'ignore', 'inherit'] });
  return readFileSync(file);
}

function dump(argv) {
  const [name, part, ...rest] = argv;
  const fn = FNS[name];
  const hex = (x) => { F[0] = x; return U[1].toString(16).padStart(8, '0') + U[0].toString(16).padStart(8, '0'); };
  let index = 0;
  const line = (args, r) => console.log(`${index++} ${args.map(hex).join(' ')} -> ${hex(r)}`);
  if (part === 'spread') {
    const [family, chunk] = rest.map(Number);
    let at = 0;
    index = chunk * CHUNK;
    runFamily(name, family, (args, r) => { if (Math.floor(at / CHUNK) === chunk) line(args, r); at += 1; });
  } else {
    // fights <chunk> [file]: the committed sample, or a full set written by --full
    const chunk = Number(rest[0]);
    const { arity, count, values } = readFights(readFileSync(rest[1] ?? FIGHTS))[name];
    index = chunk * CHUNK;
    for (let i = chunk * CHUNK; i < Math.min(count, (chunk + 1) * CHUNK); i += 1) { const args = Array.from(values.subarray(i * arity, (i + 1) * arity)); line(args, fn.f(args)); }
  }
}

if (process.argv[2] === '--dump') {
  dump(process.argv.slice(3));
} else {
  const fullAt = process.argv.indexOf('--full');
  const dir = fullAt > 0 ? process.argv[fullAt + 1] : mkdtempSync(join(tmpdir(), 'v8ieee-'));
  try {
    const fullFile = join(dir, 'v8ieee-fights-full.bin.gz');
    const full = readFights(runFights(fullFile));
    const sample = sampleOf(full);
    const sampleBytes = encodeFights(sample);
    const text = json({ node: process.version, v8: process.versions.v8, family: FAMILY, chunk: CHUNK, edges: edges(), spread: spread(), fights: fightHashes(sample) });
    if (fullAt > 0) {
      // (Not committed: every distinct argument of the pilot fights, ~360 MB; V8Ieee754GoldenTests reads it when HACS_V8IEEE_FULL names this folder.)
      writeFileSync(join(dir, 'v8ieee-fights-full.json'), json({ node: process.version, v8: process.versions.v8, chunk: CHUNK, fights: fightHashes(full) }));
      console.log(`${dir}: v8ieee-fights-full.bin.gz and .json, ${Object.values(full).reduce((s, f) => s + f.count, 0)} distinct argument tuples`);
    }
    if (process.argv.includes('--check')) {
      const sameJson = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text;
      const sameFights = existsSync(FIGHTS) && readFileSync(FIGHTS).equals(sampleBytes);
      console.log(`v8ieee.json: ${text.length} bytes, ${sameJson ? 'the same as the file on disk' : 'DIFFERENT or missing'}; v8ieee-fights.bin.gz: ${sampleBytes.length} bytes, ${sameFights ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
      process.exitCode = sameJson && sameFights ? 0 : 1;
    } else {
      writeFileSync(OUT, text, 'utf8');
      writeFileSync(FIGHTS, sampleBytes);
      console.log(`v8ieee.json: ${text.length} bytes; v8ieee-fights.bin.gz: ${sampleBytes.length} bytes`);
    }
  } finally {
    if (fullAt < 0) rmSync(dir, { recursive: true, force: true });
  }
}
