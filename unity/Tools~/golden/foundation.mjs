// Golden data for the foundation (slice C0): node unity/Tools~/golden/foundation.mjs
// Every expectation is computed by the JS here (the source's own functions where it has them, the language's where it is
// a JS semantic); nothing is typed in. Doubles are `bits` (hex), see run.mjs.

import { bits, load, privateFunction, writeGolden } from './run.mjs';

const { seededRandom } = await load('src/physics.js');
const hashOf = privateFunction('src/armythemes.js', 'hashOf');
const pieceDraw = privateFunction('src/physics/wear.js', 'pieceDraw');

// ---- Rng: three seeds (the ends of uint32 and one ordinary), 1000 draws each
const rng = [0, 0xffffffff, 20240229].map((seed) => {
  const next = seededRandom(seed);
  return { seed, draws: Array.from({ length: 1000 }, () => bits(next())) };
});

// ---- Fnv: ASCII, the empty string, a lone surrogate, a pair, CJK, accents, a long string
const strings = ['', 'a', 'abc', 'Hacs', 'longsword|steel|3', 'Ashigaru|spear|0|172', 'é', '中文名字', '\u{1F600}', '\ud83d', 'a\u0000b', '日本 – ·', 'x'.repeat(500)];
const fnv = strings.map((text) => ({ text, hash: hashOf(text), draw: bits(pieceDraw(text)) }));

// ---- Js.Round: the halves, the neighbours of a half, -0, the limits of the exact range, non-finite
const roundInputs = [0, -0, 0.5, -0.5, 1.5, -1.5, 2.5, -2.5, 0.49999999999999994, -0.49999999999999994, 0.5000000000000001, -0.5000000000000001,
  1e-300, -1e-300, 5e-324, 0.1, -0.1, 0.9, -0.9, 4503599627370495.5, 4503599627370496, 4503599627370497, -4503599627370495.5, 9007199254740991, 1e21, -1e21,
  1.7976931348623157e308, Infinity, -Infinity, NaN, 123.456, -123.456, 99.5, -99.5];
const round = roundInputs.map((x) => ({ x: bits(x), expect: bits(Math.round(x)) }));

// ---- Js.ToFixed: ties that are not ties in binary, true ties, signs, -0, the 1e21 switch, tiny, long digits, non-finite
const fixedInputs = [[1.005, 2], [2.5, 0], [-2.5, 0], [0.5, 0], [1.5, 0], [-0.5, 0], [1.45, 1], [8.345, 2], [10.235, 2], [1.255, 2], [99.995, 2], [0.125, 2], [0.375, 2],
  [0, 2], [-0, 2], [0, 0], [-0.0001, 2], [-0.0001, 0], [0.0001, 2], [123.456, 0], [123.456, 1], [123.456, 5], [1 / 3, 10], [2 / 3, 3], [0.1, 20], [0.3, 17], [1.1, 100],
  [5e-324, 100], [1e-7, 2], [1e-7, 10], [0.000001, 7], [1e20, 2], [123456789012345680000, 2], [999999999999999900000, 0], [1e21, 2], [-1e21, 2], [1.5e300, 0], [1.2345e25, 3],
  [4503599627370497, 1], [9007199254740993, 0], [NaN, 2], [Infinity, 2], [-Infinity, 2], [0.5, 1], [1e21 - 1e5, 0], [35.855, 2], [-1.005, 2]];
const toFixed = fixedInputs.map(([x, digits]) => ({ x: bits(x), digits, expect: x.toFixed(digits) }));

// ---- Js.StableSort: arrays of keys with many ties; `order` is the indices as the JS sort puts them
const sortCase = (keys, descending) => {
  const order = keys.map((_, index) => index).sort(descending ? (a, b) => keys[b] - keys[a] : (a, b) => keys[a] - keys[b]);
  return { keys, descending, order };
};
let lcg = 12345;
const lcgKeys = (n, range) => Array.from({ length: n }, () => ((lcg = (Math.imul(lcg, 1103515245) + 12345) >>> 0) >>> 16) % range);
const sort = [sortCase([], false), sortCase([7], false), sortCase([2, 1], false), sortCase([1, 1, 1, 1], false), sortCase([3, 1, 2, 1, 3, 2, 1], false), sortCase([3, 1, 2, 1, 3, 2, 1], true),
  sortCase([5, 4, 3, 2, 1, 0, 0, 1], false), sortCase(lcgKeys(17, 3), false), sortCase(lcgKeys(100, 5), false), sortCase(lcgKeys(100, 5), true), sortCase(lcgKeys(1000, 10), false)];

// ---- OrderedMap: an operation list replayed on a JS Map; `expect` is the Map's entries in order after each `check`
const ops = [['set', 'a', 1], ['set', 'b', 2], ['set', 'c', 3], ['set', 'a', 10], ['check'], ['delete', 'a'], ['check'], ['set', 'a', 11], ['check'], ['delete', 'zz'], ['delete', 'b'], ['set', 'b', 5], ['check'],
  ...Array.from({ length: 60 }, (_, i) => ['set', `k${i % 7}`, i]), ['check'], ...Array.from({ length: 40 }, (_, i) => [i % 3 === 0 ? 'delete' : 'set', `k${i % 11}`, i]), ['check'], ['clear'], ['set', 'x', 1], ['check']];
const replay = new Map();
const orderedMap = ops.map((op) => {
  if (op[0] === 'set') replay.set(op[1], op[2]);
  else if (op[0] === 'delete') replay.delete(op[1]);
  else if (op[0] === 'clear') replay.clear();
  return op[0] === 'check' ? { op, expect: [...replay].map(([key, value]) => `${key}=${value}`) } : { op };
});

// ---- Number text as the data files write it, read back: the bits JS parses
const numberTexts = ['0', '-0', '0.1', '0.30000000000000004', '1e21', '1e-7', '5e-324', '1.7976931348623157e+308', '2.2250738585072014e-308', '123456789.123456789', '4.35', '9007199254740993',
  '0.000001', '1.005', '-123.456e2', '3.141592653589793', '0.07', '2.5e-5', '1E3', '8.345'];
const numbers = numberTexts.map((text) => ({ text, bits: bits(Number(text)) }));

writeGolden('foundation', { rng, fnv, round, toFixed, sort, orderedMap: { ops, steps: orderedMap }, numbers });
