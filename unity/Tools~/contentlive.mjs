// The shared work of the content table generators (slice B6a): gen-cast.mjs, gen-scenarios.mjs, gen-armythemes.mjs. Not a generator itself
// (no gen- prefix: the gate's loop runs every gen-*.mjs with --check). Node 22.
//
// A content module's data is read from the LIVE module, never typed by hand: every top-level `const` of the module's text (exported or
// not; a private one is exported in memory by a load hook that appends `export { ... }` to the module as Node loads it, nothing else
// changed), each value as the module holds it after it has loaded (a table built by a function at load, as a level's works or a formation's
// layout, is its result). What is not data is listed, never dropped silently:
//   - a function (a level's `cast`, an army rank's `make`): its path in `functions` (ported as a function, its source line cited);
//   - a getter (an accessor property: SCENARIOS.pyongyang's `arena.terrain`): its path in `getters`, not called (nothing is read through it);
//   - a binding the generator is told to leave (`skip`, each with why: a Symbol, a table another module owns).
// The data is written as one JSON text (the data files' encoding: undefined keys dropped and listed in `undefined`, a number JSON cannot hold
// as `{ "$number": "NaN" }`), read in C# as DataNode (Foundation/Data.cs) in the module's own key order. An object met again at a second path
// is written again there (the content reads values, never identity) and listed in `shared`. A Map, a Set, a class instance or a cycle throws.
// `--check`: writes nothing, exits 1 if the file differs.

import { readFileSync } from 'node:fs';
import { register } from 'node:module';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { root } from './golden/run.mjs';

const lf = (text) => text.replace(/\r\n/g, '\n');

/** The top-level `const` names of a module's text, in order, and which of them it exports. */
export function constNames(path) {
  const text = lf(readFileSync(join(root, path), 'utf8'));
  const names = [];
  const exported = new Set();
  for (const match of text.matchAll(/^(export )?const ([A-Za-z_$][\w$]*)\s*=/gm)) {
    names.push(match[2]);
    if (match[1]) exported.add(match[2]);
  }
  return { names, exported };
}

const HOOK = `
let target = null;
let extra = '';
export async function initialize(data) { target = data.url.toLowerCase(); extra = data.extra; }
export async function load(url, context, nextLoad) {
  const result = await nextLoad(url, context);
  if (url.toLowerCase() !== target) return result;
  const source = typeof result.source === 'string' ? result.source : new TextDecoder().decode(result.source);
  return { ...result, source: source + extra };
}`;

/**
 * The module at `path` (from the repo root) loaded live with its private consts exported too: `{ module, names, exported }`. Must be the
 * first load of that module in the process (the hook acts on a module as Node loads it).
 */
export async function liveModule(path) {
  const { names, exported } = constNames(path);
  const url = pathToFileURL(join(root, path)).href;
  const privates = names.filter((name) => !exported.has(name));
  register(`data:text/javascript,${encodeURIComponent(HOOK)}`, { data: { url, extra: privates.length ? `\nexport { ${privates.join(', ')} };\n` : '' } });
  const module = await import(url);
  for (const name of names) if (!(name in module)) throw new Error(`${path}: const ${name} is not reachable after the hook`);
  return { module, names, exported };
}

const isPlain = (v) => v !== null && typeof v === 'object' && !Array.isArray(v) && Object.getPrototypeOf(v) === Object.prototype;

/** `value` as data (the head's rules), with what is not data listed in `notes` ({ functions, getters, undefined, shared }). */
export function dataOf(value, path, notes, seen = new Map(), stack = new Set()) {
  if (typeof value === 'number') return Number.isFinite(value) && !Object.is(value, -0) ? value : { $number: Object.is(value, -0) ? '-0' : String(value) };
  if (value === null || typeof value === 'string' || typeof value === 'boolean') return value;
  if (typeof value === 'function') throw new Error(`${path}: a function where data was expected`);
  if (typeof value !== 'object') throw new Error(`${path}: a ${typeof value} is not data`);
  if (stack.has(value)) throw new Error(`${path}: a cycle`);
  if (seen.has(value)) notes.shared.push([path, seen.get(value)]);
  else seen.set(value, path);
  stack.add(value);
  try {
    if (Array.isArray(value)) {
      return value.map((item, index) => {
        if (item === undefined) throw new Error(`${path}[${index}]: undefined in an array`);
        if (typeof item === 'function') {
          notes.functions.push(`${path}[${index}]`);
          return null;
        }
        return dataOf(item, `${path}[${index}]`, notes, seen, stack);
      });
    }
    if (!isPlain(value)) throw new Error(`${path}: a ${value.constructor?.name ?? 'null-prototype object'} is not data`);
    const out = {};
    for (const key of Object.keys(value)) {
      const at = `${path}.${key}`;
      const descriptor = Object.getOwnPropertyDescriptor(value, key);
      if (descriptor.get || descriptor.set) {
        notes.getters.push(at);
        continue;
      }
      const v = descriptor.value;
      if (v === undefined) {
        notes.undefined.push(at);
        continue;
      }
      if (typeof v === 'function') {
        notes.functions.push(at);
        continue;
      }
      out[key] = dataOf(v, at, notes, seen, stack);
    }
    return out;
  } finally {
    stack.delete(value);
  }
}

/**
 * Writes `Core/<out>`: class `cls` (namespace Hacs.Content) holding `Tables` (each binding of `tables`, an object of name -> live value, as
 * data), `Functions`, `Getters`, `Undefined` (paths) and the skipped bindings with why, all from one JSON text. Returns true when up to date.
 */
export function writeContentTables({ generator, module, cls, out, summary, tables, skipped, extraNotes = [], foreign = [] }) {
  const notes = { functions: [], getters: [], undefined: [], shared: [] };
  const seen = new Map();
  const data = {};
  for (const [name, value] of Object.entries(tables)) data[name] = dataOf(value, name, notes, seen);
  const json = JSON.stringify({ version: 1, source: module, tables: data, functions: notes.functions, getters: notes.getters, undefined: notes.undefined, skipped, foreign });
  const verbatim = json.replace(/"/g, '""');
  const lines = [
    '// <auto-generated>',
    `// Generated by unity/Tools~/${generator} from the live ${module} (frozen source commit) with unity/Tools~/contentlive.mjs: do not edit; rerun the script.`,
    "// The module's data are its own values after it has loaded, in Json below (read as DataNode, in the module's key order). Where code stands",
    '// in them (`Functions`: ported as functions, each citing its line), a getter (`Getters`: not called), a key holding undefined (`Undefined`)',
    "// and a binding left out (`Skipped`, with why) are listed in the same text.",
    ...extraNotes.map((note) => `// ${note}`),
    `// Shared objects (an object written again at a second path; the content reads values, not identity): ${notes.shared.length}.`,
    '// </auto-generated>',
    'using Hacs.Sim.Foundation;',
    '',
    'namespace Hacs.Content',
    '{',
    `    /// <summary>${summary}</summary>`,
    `    public sealed class ${cls}`,
    '    {',
    '        /// <summary>Each top-level binding that is data, by its name.</summary>',
    '        public readonly DataNode Tables;',
    '        /// <summary>The paths where the data holds a function (ported as functions).</summary>',
    '        public readonly DataNode Functions;',
    '        /// <summary>The paths of getters (accessor properties), not called.</summary>',
    '        public readonly DataNode Getters;',
    '        /// <summary>The paths of keys holding undefined (absent here).</summary>',
    '        public readonly DataNode Undefined;',
    '        /// <summary>The bindings left out, each with why.</summary>',
    '        public readonly DataNode Skipped;',
    "        /// <summary>The objects of the data that are another module's table objects, `[path, that module's path]` (contentlive.mjs foreignObjects).</summary>",
    '        public readonly DataNode Foreign;',
    '',
    `        private ${cls}(DataNode root)`,
    '        {',
    '            Tables = root["tables"];',
    '            Functions = root["functions"];',
    '            Getters = root["getters"];',
    '            Undefined = root["undefined"];',
    '            Skipped = root["skipped"];',
    '            Foreign = root["foreign"];',
    '        }',
    '',
    `        /// <summary>The module's data, parsed (once per call: keep one per run, as Tables).</summary>`,
    `        public static ${cls} Load() => new ${cls}(Data.Parse(Json, "${cls}"));`,
    '',
    `        private const string Json = @"${verbatim}";`,
    '    }',
    '}',
    '',
  ];
  const file = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', out);
  const ok = writeGeneratedFile(file, lines.join('\n'), { generator, label: out });
  console.log(`${generator}: ${Object.keys(data).length} tables, ${notes.functions.length} functions, ${notes.getters.length} getters, ${notes.undefined.length} undefined, ${notes.shared.length} shared, ${Object.keys(skipped).length} skipped${CHECK ? (ok ? ' (up to date)' : ' (OUT OF DATE)') : ''}`);
  return ok;
}

/**
 * The objects under `root` (at `path`) that a probe record lists at another module's path: `[path, listed]` for each, `listed` the path
 * probe/identity.mjs tablePaths gives it (the first module of TABLE_MODULES that reaches it; SCENARIOS.subway.arena is props/arenasize.js
 * SUBWAY_ARENA). A world holding one holds that module's object, so the content never claims it at its own path. Getters are not called;
 * below a foreign object nothing more is listed (it is that module's).
 */
export async function foreignObjects(root, path, ownPrefix) {
  const { tablePaths } = await import('./probe/identity.mjs');
  const first = await tablePaths();
  const foreign = [];
  const seen = new Set();
  const walk = (value, at) => {
    if (value === null || typeof value !== 'object' || seen.has(value)) return;
    seen.add(value);
    const listed = first.get(value);
    if (listed !== undefined && !listed.startsWith(ownPrefix)) {
      foreign.push([at, listed]);
      return;
    }
    if (Array.isArray(value)) {
      value.forEach((item, index) => walk(item, `${at}[${index}]`));
      return;
    }
    for (const key of Object.keys(value)) {
      const descriptor = Object.getOwnPropertyDescriptor(value, key);
      if (!descriptor.get && !descriptor.set) walk(descriptor.value, `${at}.${key}`);
    }
  };
  walk(root, path);
  return foreign;
}

/** The module's bindings for writeContentTables: every top-level const that is data, less `skip` (name -> why); a function binding is code. */
export function bindingsOf({ module, names }, skip) {
  const tables = {};
  const skipped = { ...skip };
  for (const name of names) {
    if (skip[name]) continue;
    const value = module[name];
    if (typeof value === 'function') {
      skipped[name] = 'a function (ported as one)';
      continue;
    }
    tables[name] = value;
  }
  for (const name of Object.keys(skip)) if (!names.includes(name)) throw new Error(`skip names ${name}, which the module does not bind`);
  return { tables, skipped };
}
