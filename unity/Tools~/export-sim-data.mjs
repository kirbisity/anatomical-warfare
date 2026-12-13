// Writes the simulation's data tables to unity/Assets/Hacs/Sim/Data/ (Node 22): node unity/Tools~/export-sim-data.mjs
// The tables, the modules and the encoding are tools/exportdata.js's (data/SCHEMA.md), read from the live source: this script
// takes TABLES from that file's text (importing it would rewrite data/) and ports its encodeTable, with two additions that file's
// JSON.stringify loses: negative zero is { "$number": "-0" } (it would be 0), and a non-finite or negative-zero element of a typed
// array is a { "$number": ... } (it would be null or 0). A table key starting with "$" would collide with the encoding: refused.
// Proof on every run, or it throws: with the additions off, this encoder's text for every file equals tools/exportdata.js run as it is (patched only to run on Windows)
// byte for byte; with them on, the only differences are those spots, which are printed.
// manifest.json is the reference run's (its hashes are of the plain text). If data/ is behind the source, that is reported (the Sim data follows the source). A rerun is byte-identical; a Sim/Data file not written is removed.
// K-PACK (PARITY D57, CONTENT-PACK.md section 6): weapons.json, outfits.json and horses.json are the content pack's now (tables/*.json, hand-owned
// data): their encoding is still checked against exportdata.js, but they are not written and their rows leave manifest.json, so a rerun cannot bring them back.
// SRC-MOVE-4: each file is written as every generator writes (genfile.mjs): in the line endings the working file has (the index keeps LF; a
// core.autocrlf checkout has CRLF), so a rerun that changes nothing leaves git clean (SRC-MOVE-2's finding: 23 files modified by LF alone).

import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { writeGeneratedFile } from './genfile.mjs';

const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const source = join(root, 'data');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Data');
const lf = (text) => text.replace(/\r\n/g, '\n');
/** The files the content pack owns since K-PACK: never written to Sim/Data. */
const PACK_OWNED = new Set(['weapons.json', 'outfits.json', 'horses.json']);

const exporter = lf(readFileSync(join(root, 'tools', 'exportdata.js'), 'utf8'));
const tablesStart = exporter.indexOf('export const TABLES = {');
const tablesEnd = exporter.indexOf('\n};', tablesStart);
const TABLES = new Function(`return (${exporter.slice(tablesStart + 'export const TABLES = '.length, tablesEnd + 2)});`)();
const DATA_VERSION = Number(/export const DATA_VERSION = (\d+);/.exec(exporter)[1]);

/** tools/exportdata.js encodeTable; `extended` adds the -0 and typed-array spots. */
function encode(value, extended, path, stack = new Set()) {
  if (value === undefined) return undefined;
  if (typeof value === 'function') return undefined;
  if (typeof value === 'number') {
    if (Number.isFinite(value)) return extended && Object.is(value, -0) ? { $number: '-0' } : value;
    return { $number: String(value) };
  }
  if (value === null || typeof value !== 'object') return value;
  if (stack.has(value)) return undefined;
  if (value instanceof Set || value instanceof Map || ArrayBuffer.isView(value) || value instanceof RegExp) {
    if (value instanceof Set) return { $set: [...value].map((entry, index) => encode(entry, extended, `${path}{${index}}`, stack)) };
    if (ArrayBuffer.isView(value)) return Array.from(value).map((entry) => (extended ? encode(entry, extended, path, stack) : entry));
    return undefined;
  }
  stack.add(value);
  let result;
  if (Array.isArray(value)) result = value.map((entry, index) => encode(entry, extended, `${path}[${index}]`, stack) ?? null);
  else {
    result = {};
    for (const key of Object.keys(value)) {
      if (key.startsWith('$')) throw new Error(`${path}.${key}: a key starting with "$" would collide with the data encoding`);
      if (Object.getOwnPropertyDescriptor(value, key).get) continue;
      const entry = encode(value[key], extended, `${path}.${key}`, stack);
      if (entry !== undefined) result[key] = entry;
    }
  }
  stack.delete(value);
  return result;
}

/** The paths where the extended tree differs from the plain one; throws on any difference that is not a -0 or a non-finite typed-array element. */
function differences(plain, extended, path, found) {
  if (extended !== null && typeof extended === 'object' && !Array.isArray(extended) && '$number' in extended && Object.keys(extended).length === 1 && !(plain !== null && typeof plain === 'object')) {
    const reading = plain === 0 && extended.$number === '-0' ? '-0' : plain === null ? extended.$number : null;
    if (reading === null) throw new Error(`${path}: ${JSON.stringify(plain)} became ${JSON.stringify(extended)}`);
    found.push(`${path} (${reading})`);
    return;
  }
  if (plain === null || typeof plain !== 'object') {
    if (plain !== extended) throw new Error(`${path}: ${JSON.stringify(plain)} became ${JSON.stringify(extended)}`);
    return;
  }
  const keys = Object.keys(plain);
  if (keys.join() !== Object.keys(extended).join()) throw new Error(`${path}: keys differ`);
  for (const key of keys) differences(plain[key], extended[key], Array.isArray(plain) ? `${path}[${key}]` : `${path}.${key}`, found);
}


// The reference: tools/exportdata.js itself, run from a temporary copy with three edits so it runs on Windows and writes elsewhere
// (the file is not modified). Its output is what data/ should hold; this encoder's plain output must equal it.
const scratch = mkdtempSync(join(tmpdir(), 'hacs-exportdata-'));
const patched = exporter
  .replace("const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..');", `const ROOT = ${JSON.stringify(root)};`)
  .replace("const OUT = join(ROOT, 'data');", `const OUT = ${JSON.stringify(scratch)};`)
  .replace('await import(join(ROOT, \'src\', module))', "await import(pathToFileURL(join(ROOT, 'src', module)).href)");
if (patched === exporter) throw new Error('exportdata.js is not what this script patches');
writeFileSync(join(scratch, 'exportdata.mjs'), `import { pathToFileURL } from 'node:url';\n${patched}`);
execFileSync(process.execPath, [join(scratch, 'exportdata.mjs')], { stdio: 'pipe' });

mkdirSync(out, { recursive: true });
const written = [];
const spots = [];
for (const [module, names] of Object.entries(TABLES)) {
  const loaded = await import(pathToFileURL(join(root, 'src', module)).href);
  const file = `${module.replace(/\.js$/, '').replace(/\//g, '-')}.json`;
  const tables = (extended) => Object.fromEntries(names.map((name) => [name, encode(loaded[name], extended, name)]));
  const text = (extended) => `${JSON.stringify({ version: DATA_VERSION, source: `src/${module}`, tables: tables(extended) }, null, 1)}\n`;
  if (text(false) !== readFileSync(join(scratch, file), 'utf8')) throw new Error(`${file}: this encoder's plain output is not exportdata.js's`);
  const found = [];
  differences(tables(false), tables(true), file, found);
  spots.push(...found);
  if (PACK_OWNED.has(file)) continue;
  writeGeneratedFile(join(out, file), text(true), { generator: 'export-sim-data.mjs' });
  written.push(file);
}
const manifest = JSON.parse(readFileSync(join(scratch, 'manifest.json'), 'utf8'));
for (const file of PACK_OWNED) delete manifest.files[file];
writeGeneratedFile(join(out, 'manifest.json'), `${JSON.stringify(manifest, null, 1)}\n`, { generator: 'export-sim-data.mjs' });
written.push('manifest.json');
for (const name of readdirSync(out).filter((n) => n.endsWith('.json'))) if (!written.includes(name)) rmSync(join(out, name));
const stale = written.filter((name) => lf(readFileSync(join(scratch, name), 'utf8')) !== lf(readFileSync(join(source, name), 'utf8')));
rmSync(scratch, { recursive: true });
console.log(`${written.length} files -> ${out}`);
console.log(`data/ differs from what exportdata.js makes now (stale) in ${stale.length} files: ${stale.join(', ')}`);
console.log(`${spots.length} spots where the output differs from exportdata.js's (the only differences):`);
for (const spot of spots) console.log(`  ${spot}`);
