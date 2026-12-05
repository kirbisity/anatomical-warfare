// The JS kinds another generator owns (slice E1), as gen-shape.mjs sees them: the classes the table generators wrote (gen-tables-lib.mjs and its
// users, gen-moves.mjs) read back from their C# output, key by key ([Js("key")], or the field's name in camelCase where a hand-written partial
// declares it), with each field's C# type. gen-shape types a census place it lists in OWNED_ELSEWHERE (shape-overrides.mjs) as the owner's
// class, and checks that every key the census saw there, at every depth, is a key of the owner's class (subset check): else it fails, naming
// the key and the generator that owns the kind. Node 22.

import { readFileSync } from 'node:fs';
import { join } from 'node:path';

/** C# fields of every `partial class` in the files (partials of one name merged), as { name: { ns, keys: Map(key -> { field, type, any }) } }. */
export function readOwnedClasses(coreDir, files) {
  const classes = new Map();
  // E2: the enums the files declare (C3a's SolidShape): a field of one holds its member's JS string (parseType's `enums`).
  classes.enums = new Set();
  for (const file of files) {
    const text = readFileSync(join(coreDir, file), 'utf8').replace(/\r\n/g, '\n');
    for (const match of text.matchAll(/\bpublic enum (\w+)/g)) classes.enums.add(match[1]);
    const ns = /\bnamespace\s+([\w.]+)/.exec(text)?.[1];
    const lines = text.split('\n');
    for (let i = 0; i < lines.length; i++) {
      const head = /^(\s*)public sealed partial class (\w+)\b/.exec(lines[i]);
      if (!head) continue;
      const indent = head[1];
      const name = head[2];
      if (!classes.has(name)) classes.set(name, { name, ns, files: [], keys: new Map() });
      const cls = classes.get(name);
      if (cls.ns !== ns) throw new Error(`owned: ${name} is declared in ${cls.ns} and ${ns}`);
      cls.files.push(file);
      for (i += 1; i < lines.length && lines[i] !== `${indent}}`; i++) {
        const line = lines[i].trim();
        if (/\[(?:Engine\.)?NotInSnapshot\]/.test(line)) continue;
        const field = /^((?:\[(?:[^[\]]|\[\])*\]\s*)*)public (?:readonly )?([\w.<>,\s[\]?]+?) (\w+)(?: = [^;]+)?;(?:\s*\/\/.*)?$/.exec(line);
        if (!field || /\bstatic\b|\bconst\b/.test(line)) continue;
        const attrs = field[1];
        const key = /\[Js\("([^"]+)"/.exec(attrs)?.[1] ?? field[3][0].toLowerCase() + field[3].slice(1);
        const any = [...attrs.matchAll(/typeof\(([^)]+)\)/g)].map((m) => m[1]);
        cls.keys.set(key, { field: field[3], type: field[2].replace(/\s+/g, ' ').trim(), any: /\[JsAny\(/.test(attrs) ? any : [] });
      }
    }
  }
  return classes;
}

/**
 * A C# type as a tree: { kind: 'class'|'array'|'list'|'map'|'tablemap'|'jsvalue'|'scalar', name, of, any }. `enums`: names of enums (a
 * scalar `enum`, which holds a string: the snapshot codec writes a member as its name, first letter small).
 */
export function parseType(type, any = [], enums = new Set()) {
  type = type.trim();
  const inner = (text) => parseType(text, [], enums);
  if (type.endsWith('?')) return { ...parseType(type.slice(0, -1), any, enums), nullable: true };
  if (type.endsWith('[]')) return { kind: 'array', of: inner(type.slice(0, -2)) };
  const generic = /^([\w.]+)<(.*)>$/.exec(type);
  if (generic) {
    const args = splitArgs(generic[2]);
    if (generic[1] === 'TableMap') return { kind: 'tablemap', of: inner(args[0]) };
    if (generic[1] === 'List') return { kind: 'list', of: inner(args[0]) };
    if (generic[1] === 'OrderedMap') return { kind: 'map', key: inner(args[0]), of: inner(args[1]) };
    if (generic[1] === 'OrderedSet') return { kind: 'set', of: inner(args[0]) };
    if (generic[1] === 'Sided') return { kind: 'sided', of: inner(args[0]) };
    throw new Error(`owned: unknown generic ${type}`);
  }
  if (type === 'JsValue') return { kind: 'jsvalue', any: any.map((t) => inner(t)) };
  if (enums.has(type.split('.').at(-1))) return { kind: 'scalar', name: 'enum' };
  if (['double', 'int', 'bool', 'string', 'float', 'byte', 'uint', 'short', 'ushort', 'sbyte', 'JsFunction'].includes(type)) return { kind: 'scalar', name: type };
  return { kind: 'class', name: type.split('.').at(-1) };
}

function splitArgs(text) {
  const out = [];
  let depth = 0;
  let start = 0;
  for (let i = 0; i < text.length; i++) {
    if (text[i] === '<') depth++;
    else if (text[i] === '>') depth--;
    else if (text[i] === ',' && depth === 0) {
      out.push(text.slice(start, i));
      start = i + 1;
    }
  }
  out.push(text.slice(start));
  return out.map((s) => s.trim());
}

/** Whether a scalar C# type holds a JS primitive kind the census saw ('number', 'string', 'boolean'). */
export function holds(type, prim) {
  if (type.kind === 'jsvalue') return true;
  if (type.kind !== 'scalar') return false;
  if (prim === 'number') return ['double', 'int', 'float', 'byte', 'uint', 'short', 'ushort', 'sbyte'].includes(type.name);
  if (prim === 'string') return type.name === 'string' || type.name === 'enum';
  if (prim === 'boolean') return type.name === 'bool';
  if (prim === 'function') return type.name === 'JsFunction';
  return false;
}
