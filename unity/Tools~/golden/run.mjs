// The golden harness's shared runner (Node 22). A module's golden script imports this, runs the JS source on fixed inputs
// and calls `writeGolden(name, data)`: the result is unity/Assets/Hacs/Sim/Tests/Golden/<name>.json, which the C# tests compare against.
// The file has the data files' shape ({ version, source, tables }) so the C# tests read it with the Sim data loader. Stable output (2-space indent, LF, trailing newline): a re-run on the same source is byte-identical.
// With --check (genfile.mjs's CHECK, the flag every generator reads) `writeGolden` writes nothing: it compares the text it would write with the
// committed file byte for byte (the Golden folder is -text, so a checkout keeps the bytes as written) and the script ends on "<name>.json: up to
// date", or "OUT OF DATE: <file>" and exit 1 (GATE-CHECK: the gate reruns every golden tool with --check).

import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, relative } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { CHECK } from '../genfile.mjs';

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
  const text = `${JSON.stringify({ version: 1, source: `unity/Tools~/golden/${name}.mjs`, tables: data }, null, 2)}\n`;
  if (CHECK) return checkGolden(name, text);
  mkdirSync(outDir, { recursive: true });
  writeFileSync(join(outDir, `${name}.json`), text, { encoding: 'utf8' });
}

// ---- --check: the text writeGolden would write, against the committed file; the verdict printed at exit, so it is the script's last line
// (the gate reads the last line) after the summary a script prints once the golden is written ----
const checked = [];

function checkGolden(name, text) {
  const file = join(outDir, `${name}.json`);
  const built = Buffer.from(text, 'utf8');
  let have = null;
  try {
    have = readFileSync(file);
  } catch {
    // (No committed file: out of date.)
  }
  const same = have !== null && have.equals(built);
  let why = '';
  if (have === null) why = 'missing';
  else if (!same) why = `committed ${have.length} bytes, built ${built.length}, first difference on line ${lineOf(built, firstDifference(have, built))}`;
  checked.push({ name, same, why, file: relative(root, file).replace(/\\/g, '/') });
  if (!same) process.exitCode = 1;
  if (checked.length === 1) {
    process.once('exit', (code) => {
      const stale = checked.filter((c) => !c.same);
      // (A script that failed after its check says so itself: no "up to date" under its error.)
      if (code !== 0 && stale.length === 0) return;
      for (const c of checked) console.log(c.same ? `${c.name}.json: up to date` : `OUT OF DATE: ${c.file} (${c.why})`);
      if (stale.length > 0) process.exitCode = 1;
    });
  }
}

function firstDifference(a, b) {
  const n = Math.min(a.length, b.length);
  for (let i = 0; i < n; i += 1) if (a[i] !== b[i]) return i;
  return n;
}

function lineOf(buffer, at) {
  let line = 1;
  for (let i = 0; i < at && i < buffer.length; i += 1) if (buffer[i] === 0x0a) line += 1;
  return line;
}
