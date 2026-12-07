// Golden data for Foundation/JsJson.cs (the engine director's review 1, F5): node unity/Tools~/golden/jsjson.mjs
// JSON.stringify itself is the truth: every string escape (each control character, `"` and `\`, a lone surrogate either half, a pair kept,
// characters that pass as they are), the numbers' text (NaN and the infinities null, -0 as 0, exponents both ways, the extremes), and whole
// documents (objects, arrays, nesting, empty ones, keys that need escapes). Strings are written as their UTF-16 code units, so a lone surrogate
// survives the golden file; a number as an f64 string (run.mjs). A document is given as the writer's calls that make it, walked from the value.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, writeGolden } from './run.mjs';

const units = (text) => Array.from({ length: text.length }, (_, at) => text.charCodeAt(at));

const controls = Array.from({ length: 0x20 }, (_, code) => String.fromCharCode(code));
const strings = [
  '', 'a', 'plain words', ...controls, `all of them: ${controls.join('')}`, 'a"b', 'back\\slash', '"\\"', '/', '\u007f', '\u0080', ' ', '  ',
  'é', '中文名字', '\u{1F600}', 'x\u{1F600}y', '\ud83d', '\ude00', '\ude00\ud83d', 'x\ud800y', 'end\udbff', '\udc00start', '\ud83d😀', '￾￿',
];
const numbers = [0, -0, 1, -1, 0.1, -0.1, 1 / 3, 123.456, 100, 1e20, 1e21, 1.5e21, 1e-6, 1e-7, 1.5e-7, 5e-324, Number.MAX_VALUE, -Number.MAX_VALUE, 2 ** 53, 2 ** 53 + 2,
  123456789.123, NaN, Infinity, -Infinity];

/** The writer's calls that make `value`, as JsJson's methods are named: [op, argument?]. */
function calls(value, out = []) {
  if (value === null) out.push(['null']);
  else if (Array.isArray(value)) {
    out.push(['openArray']);
    for (const item of value) calls(item, out);
    out.push(['closeArray']);
  } else if (typeof value === 'object') {
    out.push(['open']);
    for (const [key, item] of Object.entries(value)) {
      out.push(['key', units(key)]);
      calls(item, out);
    }
    out.push(['close']);
  } else if (typeof value === 'string') out.push(['string', units(value)]);
  else if (typeof value === 'number') out.push(['number', f64(value)]);
  else if (typeof value === 'boolean') out.push(['bool', value]);
  else throw new Error(`jsjson: ${typeof value} is not a JSON value`);
  return out;
}

const documents = [
  {}, [], [[[]]], [{}, {}], { a: {} }, { a: [] },
  { kind: 'landed', time: 1.25, attacker: 0, defender: -1, plate: true, nothing: null, impulse: [1, -0, 2.5] },
  { a: 1, b: 'x', c: [1, 'two', true, false, null, { d: -0 }], e: {}, f: [], g: { h: NaN, i: Infinity, j: -Infinity } },
  { '': '', 'k\n"': 1, 'é\ud83d': '\u0001' },
  [12, 'twelve', [null, [true, [1e21]]], { deep: { deeper: { deepest: [] } } }],
  [3, 34, 3, 'medium', { outfit: { kind: 'plate', design: 0 }, look: { skinTone: 'light', hairPaint: 'short||' } }],
];

writeGolden('jsjson', {
  strings: strings.map((text) => ({ units: units(text), expect: units(JSON.stringify(text)) })),
  numbers: numbers.map((x) => ({ x: f64(x), expect: JSON.stringify(x) })),
  documents: documents.map((value) => ({ calls: calls(value), expect: units(JSON.stringify(value)) })),
});
