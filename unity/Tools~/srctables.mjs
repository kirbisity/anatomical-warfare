// The shared reading and writing of the hand-typed tables' generators (slice GT2): gen-downup.mjs, gen-fieldtables.mjs, gen-bodyconsts.mjs,
// gen-intenttables.mjs, gen-physicsconsts.mjs. Not a generator itself (no gen- prefix: the gate's loop runs every gen-*.mjs with --check).
// Each generator reads a live module's table (or a module's private `const NAME = ...;`, compiled alone from the module's own text) and writes
// it as C# with the class names, field names, field order and modifiers the hand-typed class had, so no caller changes. Nothing is typed by
// hand: a value is read where the source keeps it. A table is read leaf by leaf through a Source, which counts what was taken: a leaf taken
// twice or never (unless listed with why it is not written) throws, so a key added to the source stops the generator.
// `--root <dir>`: read src/ from <dir> (a copy of the repo's src/ there) instead of this checkout's; the output stays this checkout's. For the
// mutation proof, never for a real run.

import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { root } from './golden/run.mjs';

const rootAt = process.argv.indexOf('--root');
export const srcRoot = rootAt >= 0 ? resolve(process.argv[rootAt + 1]) : root;
export const loadSrc = (path) => import(pathToFileURL(join(srcRoot, path)).href);
export const srcText = (path) => readFileSync(join(srcRoot, path), 'utf8').replace(/\r\n/g, '\n');
export const coreDir = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core');

// ---- what a value is written as -------------------------------------------------------------------------------------------------------------

/** A double as a C# literal that parses to the same bits (String(x) is the shortest round trip; a whole number gets `.0`). */
export function num(x) {
  if (typeof x !== 'number' || !Number.isFinite(x) || Object.is(x, -0)) throw new Error(`cannot write ${String(x)} as a double literal`);
  const t = String(x);
  return /^-?\d+$/.test(t) ? `${t}.0` : t;
}

/** A whole number as a C# int literal (a count, an index: the hand-typed field was an int). */
export function int(x) {
  if (!Number.isInteger(x) || Object.is(x, -0) || Math.abs(x) > 2 ** 31 - 1) throw new Error(`cannot write ${String(x)} as an int literal`);
  return String(x);
}

export function str(s) {
  if (typeof s !== 'string' || !/^[A-Za-z0-9_ ]*$/.test(s)) throw new Error(`cannot write ${JSON.stringify(s)} as a plain string literal`);
  return `"${s}"`;
}

export const bool = (b) => {
  if (typeof b !== 'boolean') throw new Error(`cannot write ${JSON.stringify(b)} as a bool`);
  return b ? 'true' : 'false';
};

export const pascal = (key) => key[0].toUpperCase() + key.slice(1);

/** A path under a class's base as one field name: `shell.fat.k` -> `ShellFatK`. */
export const flat = (rel) => rel.split('.').map(pascal).join('');

const isPlain = (v) => v !== null && typeof v === 'object' && !Array.isArray(v) && Object.getPrototypeOf(v) === Object.prototype;

// ---- where a value is read ------------------------------------------------------------------------------------------------------------------

/** The line `declaration` stands on in a module's text (the cited source line). */
export function lineOf(path, declaration) {
  const lines = srcText(path).split('\n');
  const at = lines.findIndex((line) => line.startsWith(declaration));
  if (at < 0) throw new Error(`${path}: no line starting ${JSON.stringify(declaration)}`);
  return at + 1;
}

/** The end (index past the `;`) of a top-level statement starting at `start`, brackets, strings and comments skipped. */
function statementEnd(text, start) {
  let depth = 0;
  for (let i = start; i < text.length; i++) {
    const c = text[i];
    if (c === '/' && text[i + 1] === '/') i = text.indexOf('\n', i) - 1;
    else if (c === '/' && text[i + 1] === '*') i = text.indexOf('*/', i) + 1;
    else if (c === "'" || c === '"' || c === '`') {
      for (i++; text[i] !== c; i++) if (text[i] === '\\') i++;
    } else if (c === '{' || c === '[' || c === '(') depth++;
    else if (c === '}' || c === ']' || c === ')') depth--;
    else if (c === ';' && depth === 0) return i + 1;
  }
  throw new Error('no end to the statement');
}

/**
 * A module's top-level `const NAME = ...;` (exported or not), compiled alone from the module's own text with `bindings` as the module names
 * its value reads (`{ WORLD }`): the source's value, not a copy. Returns { value, line }.
 */
export function moduleConst(path, name, bindings = {}) {
  const text = srcText(path);
  const match = new RegExp(`\\n(export )?const ${name} = `).exec(text);
  if (!match) throw new Error(`${path}: no top-level \`const ${name} = \``);
  const start = match.index + 1;
  const body = text.slice(start + (match[1] ? match[1].length : 0), statementEnd(text, start));
  const keys = Object.keys(bindings);
  const value = new Function(...keys, `"use strict";\n${body}\nreturn ${name};`)(...keys.map((key) => bindings[key]));
  return { value, line: text.slice(0, start).split('\n').length };
}

/**
 * A table read leaf by leaf (a leaf: a number, a string or a boolean; an array's elements are leaves `path[i]`). `get` takes one; `done`
 * throws for a leaf taken twice or never, unless a prefix of its path is listed in `skip` (with why the C# holds no copy of it).
 */
export class Source {
  constructor(label, value) {
    this.label = label;
    this.value = value;
    this.leaves = new Map();
    const walk = (v, path) => {
      if (typeof v === 'number' || typeof v === 'string' || typeof v === 'boolean') this.leaves.set(path, 0);
      else if (Array.isArray(v)) v.forEach((item, i) => walk(item, `${path}[${i}]`));
      else if (isPlain(v)) for (const key of Object.keys(v)) walk(v[key], path ? `${path}.${key}` : key);
      else throw new Error(`${label}${path ? `.${path}` : ''}: cannot read ${v === null ? 'null' : typeof v} as table data`);
    };
    walk(value, '');
  }

  /** The value at a path under the table (`a.b`, `a[1]`, `a[1][0]`; '' the table itself), a leaf counted as taken. */
  get(path) {
    const parts = path === '' ? [] : path.replace(/\[(\d+)\]/g, '.$1').split('.');
    let v = this.value;
    for (const part of parts) {
      if (v === null || typeof v !== 'object' || !Object.prototype.hasOwnProperty.call(v, part)) throw new Error(`${this.label}.${path}: no such key`);
      v = v[part];
    }
    if (this.leaves.has(path)) {
      if (this.leaves.get(path) > 0) throw new Error(`${this.label}.${path}: taken twice (a value is written once)`);
      this.leaves.set(path, 1);
    }
    return v;
  }

  /** Whether the table holds a key at `path` (nothing taken). */
  has(path) {
    try {
      const parts = path.replace(/\[(\d+)\]/g, '.$1').split('.');
      let v = this.value;
      for (const part of parts) {
        if (v === null || typeof v !== 'object' || !Object.prototype.hasOwnProperty.call(v, part)) return false;
        v = v[part];
      }
      return true;
    } catch {
      return false;
    }
  }

  /** The keys of the object at a path, in order (nothing taken). */
  keys(path) {
    const parts = path === '' ? [] : path.replace(/\[(\d+)\]/g, '.$1').split('.');
    let v = this.value;
    for (const part of parts) v = v[part];
    if (!isPlain(v) && !Array.isArray(v)) throw new Error(`${this.label}.${path}: not an object`);
    return Array.isArray(v) ? v.map((_, i) => String(i)) : Object.keys(v);
  }

  /** The leaves under a path (itself if a leaf), in key order, as paths. */
  under(path) {
    return [...this.leaves.keys()].filter((leaf) => path === '' || leaf === path || leaf.startsWith(`${path}.`) || leaf.startsWith(`${path}[`));
  }

  num(path) { return num(this.get(path)); }
  int(path) { return int(this.get(path)); }
  bool(path) { return bool(this.get(path)); }
  str(path) { return str(this.get(path)); }

  /** A leaf as the C# type named: 'double', 'int', 'bool', 'string'. */
  as(type, path) {
    switch (type) {
      case 'double': return this.num(path);
      case 'int': return this.int(path);
      case 'bool': return this.bool(path);
      case 'string': return this.str(path);
      default: throw new Error(`no literal for the C# type ${type}`);
    }
  }

  done(skip = {}) {
    for (const [path, taken] of this.leaves) {
      if (taken === 1) continue;
      if (Object.keys(skip).some((prefix) => path === prefix || path.startsWith(`${prefix}.`) || path.startsWith(`${prefix}[`))) continue;
      throw new Error(`${this.label}.${path}: no C# home (a key the source has and the generator writes nowhere: name where it goes, or why not)`);
    }
    for (const prefix of Object.keys(skip)) if (!this.has(prefix)) throw new Error(`${this.label}.${prefix}: listed as not written, but the source has no such key`);
  }
}

/** The C# type of a leaf: `ints` lists the paths the hand-typed class kept as int. */
export const typeOf = (value, path, ints = []) =>
  ints.includes(path) ? 'int' : typeof value === 'boolean' ? 'bool' : typeof value === 'string' ? 'string' : 'double';

/**
 * The fields of a class of constants: every leaf under `base` (in key order, depth first; `base` itself if it is a leaf) but those under
 * `except`, named by `flat` of its path under `from` (the class's own base: `base` unless given; a leaf at `from` is named by its key)
 * unless `names` gives one, typed by `typeOf` (`ints`, `names`: by that same relative path). Returns [{ name, type, literal, path }] and
 * takes each leaf.
 */
export function constFields(src, base, { names = {}, ints = [], except = [], from = base } = {}) {
  const out = [];
  for (const path of src.under(base)) {
    if (except.some((prefix) => path === prefix || path.startsWith(`${prefix}.`) || path.startsWith(`${prefix}[`))) continue;
    const rel = from === '' ? path : path === from ? path.split('.').pop() : path.slice(from.length + 1);
    const name = names[rel] ?? (/\[/.test(rel) ? null : flat(rel));
    if (!name) throw new Error(`${src.label}.${path}: an array's element needs a name (names)`);
    const value = src.get(path);
    const type = typeOf(value, rel, ints);
    out.push({ name, type, literal: { double: num, int, bool, string: str }[type](value), path });
  }
  return out;
}

// ---- writing ---------------------------------------------------------------------------------------------------------------------------------

/** A line collector: `w('text')`, `w()` for a blank line; `w.lines`. */
export function writer() {
  const lines = [];
  const w = (t = '') => lines.push(t);
  w.lines = lines;
  return w;
}

/** Writes (or, under --check, compares) one generated file under Core/; returns whether it is up to date. */
export function emit(generator, relOut, lines) {
  const ok = writeGeneratedFile(join(coreDir, relOut), `${lines.join('\n')}\n`, { generator, label: relOut });
  if (ok) console.log(`${generator}: ${relOut}${CHECK ? ' (check: up to date)' : ''}`);
  return ok;
}

/**
 * A `switch` read by a string key: `case "key": return <literal>;` for each, `default:` the source's absent value (`absent`: the C# of
 * undefined there: `null`, `double.NaN`, a throw).
 */
export function stringSwitch(w, indent, on, cases, absent) {
  w(`${indent}switch (${on})`);
  w(`${indent}{`);
  for (const [key, literal] of cases) {
    if (!/^[A-Za-z0-9_]+$/.test(key)) throw new Error(`cannot write the key ${JSON.stringify(key)} as a case`);
    w(`${indent}    case "${key}": return ${literal};`);
  }
  w(`${indent}    default: ${absent}`);
  w(`${indent}}`);
}

/** A `switch` read by an index: `case i: return <literal>;`, `default:` the source's past-the-end (as stringSwitch's `absent`). */
export function indexSwitch(w, indent, on, literals, absent) {
  w(`${indent}switch (${on})`);
  w(`${indent}{`);
  literals.forEach((literal, i) => w(`${indent}    case ${i}: return ${literal};`));
  w(`${indent}    default: ${absent}`);
  w(`${indent}}`);
}

export const header = (generator, from) =>
  `// <auto-generated> by unity/Tools~/${generator} from ${from}: do not edit; run the script. </auto-generated>`;
