// The golden harness's shared runner (Node 22). A module's golden script imports this, runs the JS source on fixed inputs
// and calls `writeGolden(name, data)`: the result is unity/Assets/Hacs/Sim/Tests/Golden/<name>.json, which the C# tests compare against.
// The file has the data files' shape ({ version, source, tables }) so the C# tests read it with the Sim data loader. Stable output (2-space indent, LF, trailing newline): a re-run on the same source is byte-identical.

import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

export const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const outDir = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Golden');

/** Imports a source module by its repo path: `await load('src/physics.js')`. */
export const load = (path) => import(pathToFileURL(join(root, path)).href);

/**
 * A function the module does not export, taken from its source text and compiled alone (so it is the source's own code, not
 * a copy). Only for a plain top-level `function name(...) { ... }` that calls nothing but globals.
 */
export function privateFunction(path, name) {
  const text = readFileSync(join(root, path), 'utf8').replace(/\r\n/g, '\n');
  const start = text.indexOf(`function ${name}(`);
  const end = text.indexOf('\n}\n', start);
  if (start < 0 || end < 0) throw new Error(`${path}: no top-level function ${name}`);
  return new Function(`"use strict";\n${text.slice(start, end + 2)}\nreturn ${name};`)();
}

/** A double as its 16 hex digits of IEEE 754 bits: exact for -0, NaN and the infinities, which JSON cannot hold. */
export function bits(x) {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, x);
  return view.getBigUint64(0).toString(16).padStart(16, '0');
}

/**
 * A double for a golden file: one string "<JS text> <bits>" (the text is String(x), "-0" for negative zero; the bits are the
 * truth). The C# test compares the bits, and the text too, which proves the runtime parses the text to the same double.
 */
export const f64 = (x) => `${Object.is(x, -0) ? '-0' : String(x)} ${bits(x)}`;

export function writeGolden(name, data) {
  mkdirSync(outDir, { recursive: true });
  writeFileSync(join(outDir, `${name}.json`), `${JSON.stringify({ version: 1, source: `unity/Tools~/golden/${name}.mjs`, tables: data }, null, 2)}\n`, { encoding: 'utf8' });
}
