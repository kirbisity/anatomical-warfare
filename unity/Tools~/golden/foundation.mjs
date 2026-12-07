// Golden data for the foundation (slice C0): node unity/Tools~/golden/foundation.mjs
// Every expectation is computed by the JS here (the source's own functions where it has them, the language's where it is
// a JS semantic); nothing is typed in but the inputs. Doubles are `f64` strings (text and bits), see run.mjs.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, privateFunction, root, writeGolden } from './run.mjs';

const { seededRandom, rngStepper } = await load('src/physics.js');
const hashOf = privateFunction('src/armythemes.js', 'hashOf');
const pieceDraw = privateFunction('src/physics/wear.js', 'pieceDraw');

// ---- Rng: three seeds (the ends of uint32 and one ordinary), 1000 draws each; seeds that are not uint32 as the source passes `seed >>> 0`
// (the cast's stream, seededRandom) and the world's own stream built as createWorld builds it (physics.js:2324) must agree
const rngDraws = (next) => Array.from({ length: 1000 }, () => f64(next()));
const rng = [0, 0xffffffff, 20240229, -1, 2 ** 32 + 5, 1.9, NaN].map((seed) => {
  const state = seed >>> 0;
  const world = { state };
  const draws = rngDraws(seededRandom(seed));
  const fromWorld = rngDraws(rngStepper({ state: seed >>> 0 }));
  if (draws.join() !== fromWorld.join()) throw new Error(`seededRandom and the world's stream differ for ${seed}`);
  rngStepper(world)();
  return { seed: f64(seed), state, draws, stateAfterOne: world.state };
});

// ---- Fnv: ASCII, the empty string, a lone surrogate, a pair, CJK, accents, a long string
const strings = ['', 'a', 'abc', 'Hacs', 'longsword|steel|3', 'Ashigaru|spear|0|172', 'é', '中文名字', '\u{1F600}', '\ud83d', 'a\u0000b', '日本 – ·', 'x'.repeat(500)];
const fnv = strings.map((text) => ({ text, hash: hashOf(text), draw: f64(pieceDraw(text)) }));

// ---- Js.Round: the halves, the neighbours of a half, -0, the limits of the exact range, non-finite
const roundInputs = [0, -0, 0.5, -0.5, 1.5, -1.5, 2.5, -2.5, 0.49999999999999994, -0.49999999999999994, 0.5000000000000001, -0.5000000000000001,
  1e-300, -1e-300, 5e-324, 0.1, -0.1, 0.9, -0.9, 2 ** 52 - 0.5, 2 ** 52 + 0.5, 2 ** 52, 2 ** 52 + 1, -(2 ** 52) - 0.5, 2 ** 53 - 1, 2 ** 53, 2 ** 53 + 1, 2 ** 53 + 2, 1e21, -1e21,
  Number.MAX_VALUE, Infinity, -Infinity, NaN, 123.456, -123.456, 99.5, -99.5];
const round = roundInputs.map((x) => ({ x: f64(x), expect: f64(Math.round(x)) }));

// ---- Js.ToFixed: ties that are not ties in binary, true ties, signs, -0, the 1e21 switch, tiny, long digits, non-finite
const fixedInputs = [[1.005, 2], [2.5, 0], [-2.5, 0], [0.5, 0], [1.5, 0], [-0.5, 0], [1.45, 1], [8.345, 2], [10.235, 2], [1.255, 2], [99.995, 2], [0.125, 2], [0.375, 2],
  [0, 2], [-0, 2], [0, 0], [-0.0001, 2], [-0.0001, 0], [0.0001, 2], [123.456, 0], [123.456, 1], [123.456, 5], [1 / 3, 10], [2 / 3, 3], [0.1, 20], [0.3, 17], [1.1, 100],
  [5e-324, 100], [1e-7, 2], [1e-7, 10], [0.000001, 7], [1e20, 2], [123456789012345680000, 2], [999999999999999900000, 0], [1e21, 2], [-1e21, 2], [1.5e300, 0], [1.2345e25, 3],
  [2 ** 52 + 1, 1], [2 ** 53 + 2, 0], [NaN, 2], [Infinity, 2], [-Infinity, 2], [0.5, 1], [1e21 - 1e5, 0], [35.855, 2], [-1.005, 2]];
// the exponent form of toFixed at 1e21 and above (shortest round-trip digits: 16 and 17 digit cases, powers of two) and 400 random doubles over the range
fixedInputs.push([1.2345678901234567e21, 2], [2 ** 70, 2], [2 ** 100, 0], [2 ** 1023, 2], [1.7976931348623157e308, 2], [1.0000000000000001e22, 0], [9.999999999999999e22, 2], [1e23, 2], [123456789012345680000000, 2], [-(2 ** 80), 1]);
{
  const view = new DataView(new ArrayBuffer(8));
  let state = 99;
  const word = () => (state = (Math.imul(state, 1103515245) + 12345) >>> 0);
  for (let i = 0; i < 400; i += 1) {
    view.setUint32(0, (0x444 + (word() >>> 16) % 0x3ba) * 0x100000 + (word() & 0xfffff)); // exponent 0x444..0x7fd: 2^69 .. 2^1022
    view.setUint32(4, word());
    fixedInputs.push([view.getFloat64(0), 2]);
  }
}
const toFixed = fixedInputs.map(([x, digits]) => ({ x: f64(x), digits, expect: x.toFixed(digits) }));

// ---- Js.StableSort: arrays of keys with many ties; `order` is the indices as the JS sort puts them
const sortCase = (keys, descending) => {
  const order = keys.map((_, index) => index).sort(descending ? (a, b) => keys[b] - keys[a] : (a, b) => keys[a] - keys[b]);
  return { keys, descending, order };
};
let lcg = 12345;
const lcgKeys = (n, range) => Array.from({ length: n }, () => ((lcg = (Math.imul(lcg, 1103515245) + 12345) >>> 0) >>> 16) % range);
const sort = [sortCase([], false), sortCase([7], false), sortCase([2, 1], false), sortCase([1, 1, 1, 1], false), sortCase([3, 1, 2, 1, 3, 2, 1], false), sortCase([3, 1, 2, 1, 3, 2, 1], true),
  sortCase([5, 4, 3, 2, 1, 0, 0, 1], false), sortCase(lcgKeys(17, 3), false), sortCase(lcgKeys(100, 5), false), sortCase(lcgKeys(100, 5), true), sortCase(lcgKeys(1000, 10), false)];

// ---- OrderedMap as a Map, and as an Object (`object: true`: Object.keys order, integer-like keys first); `expect` is the order after each `check`
const mapOps = [['set', 'a', 1], ['set', 'b', 2], ['set', 'c', 3], ['set', 'a', 10], ['check'], ['delete', 'a'], ['check'], ['set', 'a', 11], ['check'], ['delete', 'zz'], ['delete', 'b'], ['set', 'b', 5], ['check'],
  ...Array.from({ length: 60 }, (_, i) => ['set', `k${i % 7}`, i]), ['check'], ...Array.from({ length: 40 }, (_, i) => [i % 3 === 0 ? 'delete' : 'set', `k${i % 11}`, i]), ['check'], ['clear'], ['set', 'x', 1], ['check']];
const objectOps = [['set', 'b', 1], ['set', '10', 2], ['set', 'a', 3], ['set', '2', 4], ['set', '-1', 5], ['set', '01', 6], ['set', '1.5', 7], ['set', '0', 8], ['check'], ['set', '4294967294', 9], ['set', '4294967295', 10],
  ['set', '4294967296', 11], ['set', '9007199254740991', 12], ['set', '', 13], ['check'], ['delete', '2'], ['delete', 'b'], ['set', '2', 14], ['set', 'b', 15], ['set', '10', 16], ['check'],
  ...Array.from({ length: 40 }, (_, i) => ['set', `${(i * 7) % 13}`, i]), ...Array.from({ length: 30 }, (_, i) => [i % 4 === 0 ? 'delete' : 'set', i % 2 ? `${i % 9}` : `s${i % 5}`, i]), ['check'], ['clear'], ['set', 'x', 1], ['set', '3', 2], ['check']];
const replayMap = (ops, object) => {
  const map = object ? {} : new Map();
  return ops.map((op) => {
    if (object) {
      if (op[0] === 'set') map[op[1]] = op[2];
      else if (op[0] === 'delete') delete map[op[1]];
      else if (op[0] === 'clear') for (const key of Object.keys(map)) delete map[key];
      return op[0] === 'check' ? { op, expect: Object.keys(map).map((key) => `${key}=${map[key]}`) } : { op };
    }
    if (op[0] === 'set') map.set(op[1], op[2]);
    else if (op[0] === 'delete') map.delete(op[1]);
    else if (op[0] === 'clear') map.clear();
    return op[0] === 'check' ? { op, expect: [...map].map(([key, value]) => `${key}=${value}`) } : { op };
  });
};
const orderedMap = [{ object: false, steps: replayMap(mapOps, false) }, { object: true, steps: replayMap(objectOps, true) }];

// ---- Js.Or / Js.Coalesce: `x || 7`, `x ?? 7` (null stands for absent); and the string forms with "fallback"
const orInputs = [null, 0, -0, NaN, 1, -5, 0.1, Infinity, -Infinity];
const or = orInputs.map((x) => ({ x: x === null ? null : f64(x), or: f64(x || 7), coalesce: f64(x ?? 7) }));
const orStrings = [null, '', '0', 'a', ' '].map((text) => ({ text, or: text || 'fallback', coalesce: text ?? 'fallback' }));

// ---- Js.ToUint32: `x >>> 0`
const uintInputs = [0, -0, 1, -1, 1.9, -1.9, 2 ** 32, 2 ** 32 + 5, -(2 ** 32) - 5, 2 ** 31, 2 ** 53, -(2 ** 53), 1e21, 1e300, NaN, Infinity, -Infinity, 4294967295.5];
const toUint32 = uintInputs.map((x) => ({ x: f64(x), expect: x >>> 0, int32: x | 0 }));

// ---- Number text as the data files write it, read back: the bits JS parses
const numberTexts = ['0', '-0', '0.1', '0.30000000000000004', '1e21', '1e-7', '5e-324', '1.7976931348623157e+308', '2.2250738585072014e-308', '123456789.123456789', '4.35', '9007199254740993',
  '0.000001', '1.005', '-123.456e2', '3.141592653589793', '0.07', '2.5e-5', '1E3', '8.345'];
// plus the ties and limits of the double range, 2000 random doubles written in their shortest form (17 digits: not the exact fast path),
// and the long or exponent-form number tokens of data/*.json (the live tables)
numberTexts.push('2.2250738585072011e-308', '4.9406564584124654e-324', '2.4703282292062327e-324', '2.4703282292062328e-324', '1.7976931348623158e308', '1.7976931348623159e308', '1e400', '1e-400',
  '123456789012345678901234567890', '0.000000000000000000000000000001234567890123456789', '9007199254740992.5', '9007199254740993.5', '0.1e1', '100e-2', '1.0');
const view = new DataView(new ArrayBuffer(8));
for (let i = 0; i < 2000; i += 1) {
  view.setUint32(0, (lcg = (Math.imul(lcg, 1103515245) + 12345) >>> 0));
  view.setUint32(4, (lcg = (Math.imul(lcg, 1103515245) + 12345) >>> 0));
  const x = view.getFloat64(0);
  if (Number.isFinite(x)) numberTexts.push(String(x));
}
const dataTokens = new Set();
for (const file of readdirSync(join(root, 'data')).filter((name) => name.endsWith('.json')).sort()) {
  for (const token of readFileSync(join(root, 'data', file), 'utf8').match(/(?<=[:\s\[,])-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?(?=[,\s\]}]|$)/g) ?? []) {
    if (token.replace(/\D/g, '').length > 15 || /e/i.test(token)) dataTokens.add(token);
  }
}
numberTexts.push(...[...dataTokens].sort());
const numbers = numberTexts.map((text) => ({ text, expect: f64(Number(text)) }));

// ---- Js.StableSort with a numeric comparator (a - b): fractional differences, Infinity sentinels (Infinity - Infinity is NaN: a tie)
const sortNumbers = (keys) => ({ keys: keys.map(f64), order: keys.map((_, index) => index).sort((a, b) => keys[a] - keys[b]) });
const fraction = () => ((lcg = (Math.imul(lcg, 1103515245) + 12345) >>> 0) >>> 8) / 2 ** 24;
const sortDouble = [sortNumbers([0.5, 0.25, 0.75, 0.25, 0.5]), sortNumbers([1e-9, 2e-9, 1e-9, 0, -0, -1e-9]), sortNumbers([Infinity, 1, Infinity, -Infinity, 3, -Infinity, Infinity, 0]),
  sortNumbers([Infinity, Infinity, Infinity]), sortNumbers(Array.from({ length: 300 }, () => Math.round(fraction() * 8) / 8)), sortNumbers(Array.from({ length: 300 }, () => (fraction() < 0.1 ? Infinity : Math.round(fraction() * 5) / 4)))];

// ---- Js.Max / Js.Min / Js.Sign over the edge values
const edges = [0, -0, 1, -1, 0.5, -0.5, NaN, Infinity, -Infinity, 5e-324, -5e-324, 2 ** 53];
const maxMin = edges.flatMap((a) => edges.map((b) => ({ a: f64(a), b: f64(b), max: f64(Math.max(a, b)), min: f64(Math.min(a, b)) })));
const sign = edges.map((x) => ({ x: f64(x), expect: f64(Math.sign(x)) }));

// ---- JsMath.Hypot (V8's algorithm, so bit-exact): edges (infinity beside NaN, zeros, overflow and underflow ranges), then 1500 spread pairs and 1500 triples
const hypotEdges = [0, -0, 1, -3, 4, NaN, Infinity, -Infinity, 1e200, -1e200, 1e-200, 5e-324, 1.7976931348623157e308, 0.1, 1e154, 3e-170];
const hypot = [];
for (const a of hypotEdges) for (const b of hypotEdges) hypot.push({ args: [f64(a), f64(b)], expect: f64(Math.hypot(a, b)) });
for (const a of [1, 0, NaN, Infinity, 1e200, 3]) for (const b of [2, -0, NaN, -Infinity, 1e200]) for (const c of [3, 0, NaN, 1e200, 4]) hypot.push({ args: [f64(a), f64(b), f64(c)], expect: f64(Math.hypot(a, b, c)) });
const spread = () => (fraction() - 0.5) * 10 ** (Math.floor(fraction() * 40) - 20);
for (let i = 0; i < 1500; i += 1) { const a = spread(), b = spread(); hypot.push({ args: [f64(a), f64(b)], expect: f64(Math.hypot(a, b)) }); }
for (let i = 0; i < 1500; i += 1) { const a = spread(), b = spread(), c = spread(); hypot.push({ args: [f64(a), f64(b), f64(c)], expect: f64(Math.hypot(a, b, c)) }); }

// ---- Live enumeration while the collection changes (for...of on a Map and a Set, for...in on an Object): what is visited, in what order,
// with what value. `actions[key]` run once, the first time the loop is at that key.
const applyOp = (target, op) => {
  const set = target instanceof Set;
  if (op[0] === 'set') (set ? target.add(op[1]) : target instanceof Map ? target.set(op[1], op[2]) : (target[op[1]] = op[2]));
  else if (op[0] === 'delete') (target instanceof Map || set ? target.delete(op[1]) : delete target[op[1]]);
  else if (op[0] === 'clear') (target instanceof Map || set ? target.clear() : Object.keys(target).forEach((key) => delete target[key]));
};
const manyKeys = Array.from({ length: 40 }, (_, i) => [`k${i}`, i]);
const scenarios = [
  ['set a later value', [['a', 1], ['b', 2], ['c', 3]], { a: [['set', 'b', 20]] }],
  ['add a key', [['a', 1], ['b', 2]], { a: [['set', 'd', 4]] }],
  ['delete a later key', [['a', 1], ['b', 2], ['c', 3]], { a: [['delete', 'b']] }],
  ['delete and re-add the current key', [['a', 1], ['b', 2]], { a: [['delete', 'a'], ['set', 'a', 9]] }],
  ['delete and re-add an earlier key', [['a', 1], ['b', 2], ['c', 3]], { b: [['delete', 'a'], ['set', 'a', 7]] }],
  ['re-add a deleted later key goes last', [['a', 1], ['b', 2], ['c', 3]], { a: [['delete', 'b'], ['set', 'b', 8]] }],
  ['set the current key', [['a', 1], ['b', 2]], { a: [['set', 'a', 5]] }],
  ['clear then add', [['a', 1], ['b', 2], ['c', 3]], { a: [['clear'], ['set', 'x', 4]] }],
  ['clear', [['a', 1], ['b', 2], ['c', 3]], { b: [['clear']] }],
  ['delete many and add many', manyKeys, { k0: [...manyKeys.slice(1, 36).map(([key]) => ['delete', key]), ...Array.from({ length: 40 }, (_, i) => ['set', `n${i}`, 100 + i])] }],
  ['integer-like keys', [['b', 1], ['2', 2], ['1', 3], ['a', 4], ['10', 5]], { b: [['set', '0', 9], ['delete', '1'], ['set', 'c', 6]] }],
];
const visit = (kind, init, actions) => {
  const seen = [];
  const done = new Set();
  const after = (key, target) => { if (actions[key] && !done.has(key)) { done.add(key); for (const op of actions[key]) applyOp(target, op); } };
  if (kind === 'map') {
    const map = new Map(init);
    for (const [key, value] of map) { seen.push(`${key}=${value}`); after(key, map); }
  } else if (kind === 'set') {
    const set = new Set(init.map(([key]) => key));
    for (const key of set) { seen.push(key); after(key, set); }
  } else {
    const object = Object.fromEntries(init);
    for (const key in object) { seen.push(`${key}=${object[key]}`); after(key, object); }
  }
  return seen;
};
const iteration = ['map', 'set', 'object'].flatMap((kind) => scenarios.map(([name, init, actions]) => ({ kind, name, init, actions, expect: visit(kind, init, actions) })));

// ---- A loop that deletes each visited key and adds a new one (5000 entries, 7000 additions in all): JS keeps iterating, in this order
const churn = (() => {
  const map = new Map(Array.from({ length: 5000 }, (_, i) => [`a${i}`, i]));
  const visited = [];
  let added = 0;
  for (const [key] of map) {
    visited.push(key);
    map.delete(key);
    if (added < 7000) { map.set(`b${added}`, added); added += 1; }
  }
  return { start: 5000, additions: 7000, visited, left: map.size };
})();

writeGolden('foundation', { churn, rng, fnv, round, toFixed, sort, sortDouble, maxMin, sign, hypot, iteration, orderedMap, or, orStrings, toUint32, numbers });
