// Writes the C# record types of src/moves.js (Assets/Hacs/Sim/Core/MovesTypes.g.cs) and its two small tables the data export does not carry
// (MovesTapData.g.cs: POINT_ROOM and TAP_SIDES, from the live module), and the source's own keys of MOVES' entries, which a test holds their
// key logs to (Tests/Golden/moves-keys.json, D37: the live module's, undefined ones too). Node 22: node unity/Tools~/gen-moves.mjs
//
// No number or key is typed here: the shapes are the census of Assets/Hacs/Sim/Data/moves.json (tools/exportdata.js's tables of src/moves.js,
// with -0 kept), the values are read from the data at run time. Rules of the mapping:
//   - a JS object with a fixed set of keys is a class, its fields the union of the keys seen, in first-seen order, named in PascalCase
//     (an absent key is null: `double?`, `bool?`, a reference); a JS object used as a dictionary (MAP_PATHS: read by a key held in a
//     variable) is an OrderedMap<string, number|string>; arrays (of numbers, strings, objects) are T[] (jskinds.mjs: a table's arrays never
//     change length).
//   - a key read as two types (`hilt`: 'cross' | true) is one JsValue field (jskinds.mjs, E1), with typed accessors named in MIXED.
//   - each field carries [Js("key")], the key the snapshot codec binds it to (a fighter's punch.spec is a MoveSpec: shape-overrides).
//   - an unknown key at load throws (the reader's default case), so a regenerated table with a new key cannot be loaded silently wrong.
//   - KINDS (engine-review RULING-6): a table object the state holds by reference at a place whose census class is the JS kind's one class
//     (it has seen every object of the kind: the tables' and the ones code makes from them) is read into that census class (gen-shape's,
//     Engine/*.Fields.g.cs, read here by owned.mjs), and its nested objects into the census classes of its fields, with no class of its own
//     here: a reader in MovesRead per census class. Each key must be a field of the census class (else the script stops), and a number
//     the census holds always (`double`, not `double?`) must be in every object of the tables (the script stops, and the reader throws).
//   - OWN_KEYS (A5a): the classes of MOVES' entries and of the objects in them carry their JS key log (Engine/JsKeyLog.cs), declared here:
//     a reader logs each object's own keys in the data's order, Copy (`{ ...x }`) copies the log, Override (`{ ...this, ...change }`) logs
//     change's keys after this one's. A world holds MOVES' entries themselves, and a record writes each with its own keys only.
//   - SHARING (A5a-null): the source's tables share objects (a spread copies its source's nested objects, `nagaeYari: { ...STYLES.pike, ... }`
//     at moves.js:2321; the mirrored moves keep their originals' `mass` and `zones`, moves.js:410), which moves.json, a tree, does not
//     say: each path read is a new object. The live module is walked as probe/identity.mjs walks it (the exports in their declaration order,
//     each object's keys in Object.keys order, the first path an object is met at its own), and every later path to an object already met is
//     made to hold that object (MovesRead.ShareAsTheSource, called once the tables are read), so a world that holds one holds the source's
//     one object, and a record lists it at the path the source lists it at. And a key the source's object holds as undefined (the mirrored
//     moves' `to: undefined`, `counterArm: undefined`), which the data export drops, is put in the key log of an object whose class keeps
//     one (MovesRead.KeysAsTheSource: the object's keys in Object.keys order, those undefined so), so a record writes it as the source's.
// A rerun is byte-identical.

import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { load, root } from '../golden/run.mjs';
import { writeGeneratedFile } from '../genfile.mjs';
import { MIXED as JS_VALUE, arrayType } from '../jskinds.mjs';
import { readOwnedClasses } from '../owned.mjs';

const coreDir = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core');
const data = JSON.parse(readFileSync(join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Data', 'moves.json'), 'utf8')).tables;

// Dictionaries: JS objects read by a computed key (style.plans[key], style.attacks[name]) or listed whole (Object.keys(style.attacks)).
const MAP_PATHS = new Set(['STYLES.*.attacks', 'STYLES.*.combos', 'STYLES.*.defences', 'STYLES.*.clinchStrikes', 'STYLES.*.riposte.moves', 'STYLES.*.own', 'STYLES.*.plans']);
// One class for several paths (the same shape under two names: a move's `from` and `to`).
const CLASS_NAMES = { 'MOVES.*': 'MoveSpec', 'MOVES.*.from': 'MovePlace', 'MOVES.*.to': 'MovePlace', 'STYLES.*': 'StyleSpec', 'DEFENCES.*': 'DefenceSpec', 'STRATEGIES.*': 'StrategySpec' };
// Keys of two types: key -> [text field, flag field] (a string, or a boolean).
const MIXED = { 'MOVES.*.hilt': ['HiltText', 'HiltFlag'] };
// Census kinds (RULING-6 R6.2): path -> the census class that is the JS kind's one class, and why the state holds the table's object there.
const KINDS = {
  'STYLES.*.stance': { cls: 'Stance', why: 'src/physics.js:3358 updateIntent: intent.stance = style.stance itself where he holds all of it (src/stancefit.js:83 fitStance returns its argument), else a spread of it (fitStance\'s `{ ...stance }`, blendStance\'s `{ ...from }`)' },
};
// The census files that declare those classes (gen-shape.mjs's output: read only).
const CENSUS_FILES = ['Engine/Fighter.Fields.g.cs'];
const census = readOwnedClasses(coreDir, CENSUS_FILES);
// The classes whose objects carry their JS key log (Engine/JsKeyLog.cs, E4b; RULING-6 R6.3): a reader logs each object's own keys, in the data's order.
const LOGGED = new Set([...readFileSync(join(coreDir, 'Engine', 'JsKeyLog.cs'), 'utf8').matchAll(/public sealed partial class (\w+) : IJsKeyLogged\b/g)].map((m) => m[1]));
// A5a: the paths whose classes this script declares IJsKeyLogged (Hacs.Sim's classes, which Engine/JsKeyLog.cs, Hacs.Sim.Engine's alone, cannot
// declare): MOVES' entries and every object in them. A world holds them by reference (physics.js:2946 throwPunch: `punch.spec` is MOVES[type],
// with its mass, zones, from, to, fits, couched: unity/Tools~/census-byref.json), and moves.js is a table module of the records (probe/
// identity.mjs TABLE_MODULES), so a record writes such an object with its own keys in its own order (MOVES.lunge: 19 of MoveSpec's 66), which
// a C# field cannot say: without a log the codec writes every field, the absent ones as null.
const OWN_KEYS = (path) => path === 'MOVES.*' || path.startsWith('MOVES.*.');

// Keys whose PascalCase is a name the source scan bans (`\bSingle\b`: System.Single): the field is JsSingle (STYLES.*.single, a style key).
const FIELD_NAMES = { single: 'JsSingle' };
const pascal = (key) => FIELD_NAMES[key] ?? key[0].toUpperCase() + key.slice(1);
const isNum = (v) => typeof v === 'number' || (v !== null && typeof v === 'object' && !Array.isArray(v) && '$number' in v);
const kindOf = (v) => (isNum(v) ? 'number' : v === null ? 'null' : Array.isArray(v) ? 'array' : typeof v);

const classes = new Map(); // name -> { name, fields: Map(key -> {type, read}) , paths }
const className = (path) => CLASS_NAMES[path] ?? path.replace(/\[\]$/, '').split('.').filter((s) => s !== '*').map((s, i) => (i === 0 ? { MOVES: 'Move', STYLES: 'Style', DEFENCES: 'Defence', STRATEGIES: 'Strategy' }[s] : pascal(s))).join('');

function classFor(path) {
  const name = className(path);
  if (!classes.has(name)) classes.set(name, { name, fields: new Map(), ownKeys: false });
  const cls = classes.get(name);
  if (OWN_KEYS(path)) cls.ownKeys = true;
  if (cls.ownKeys && LOGGED.has(name)) throw new Error(`${path}: ${name} is declared IJsKeyLogged in Engine/JsKeyLog.cs and here (OWN_KEYS): one of the two`);
  return cls;
}

/** The type of a key's values (all the values seen, as a list), by the rules above; registers the nested classes. */
function typeOf(path, values) {
  const kinds = new Set(values.map(kindOf));
  if (kinds.size !== 1) throw new Error(`${path}: mixed kinds ${[...kinds].join(',')} need a MIXED entry`);
  const [kind] = kinds;
  if (kind === 'number') return { type: 'double?', read: (n) => `${n}.Number()` };
  if (kind === 'boolean') return { type: 'bool?', read: (n) => `${n}.Bool()` };
  if (kind === 'string') return { type: 'string', read: (n) => `${n}.Text()` };
  if (kind === 'array') {
    const elements = values.flat();
    const elementKinds = new Set(elements.map(kindOf));
    if (elementKinds.size !== 1) throw new Error(`${path}: array of mixed kinds`);
    const [element] = elementKinds;
    if (element === 'number') return { type: 'double[]', read: (n) => `MovesRead.Numbers(${n})` };
    if (element === 'string') return { type: 'string[]', read: (n) => `MovesRead.Strings(${n})` };
    if (element === 'object') {
      const cls = describe(`${path}[]`, elements);
      return { type: arrayType(cls, { owner: 'table' }), read: (n) => `MovesRead.Array(${n}, ${cls}.Read)` };
    }
    throw new Error(`${path}: array of ${element}`);
  }
  if (kind === 'object') {
    if (KINDS[path]) return kindType(path, values, KINDS[path].cls);
    if (MAP_PATHS.has(path)) {
      const members = values.flatMap((v) => Object.values(v));
      const memberKinds = new Set(members.map(kindOf));
      if (memberKinds.size > 1) throw new Error(`${path}: map of mixed kinds`);
      const [member] = memberKinds.size ? memberKinds : ['number'];
      if (member === 'number') return { type: 'OrderedMap<string, double>', read: (n) => `MovesRead.NumberMap(${n})` };
      if (member === 'string') return { type: 'OrderedMap<string, string>', read: (n) => `MovesRead.StringMap(${n})` };
      throw new Error(`${path}: map of ${member}`);
    }
    const cls = describe(path, values);
    return { type: cls, read: (n) => `${cls}.Read(${n})` };
  }
  throw new Error(`${path}: kind ${kind}`);
}

const kindReaders = new Map(); // census class -> { path, cases: [{ key, field, read }], required: [key] }

/**
 * A path of a census kind (KINDS, or a field of a census class whose type is a census class): its objects are read into the census class
 * (MovesRead.Read<Class>), each key by the census field's type; registers the reader. No class is declared here.
 */
function kindType(path, objects, clsName) {
  const owner = census.get(clsName);
  if (!owner) throw new Error(`${path}: the census class ${clsName} is not declared in ${CENSUS_FILES.join(', ')}`);
  if (kindReaders.has(clsName)) throw new Error(`${path}: the census ${clsName} is read at ${kindReaders.get(clsName).path} already (one reader per class)`);
  const entry = { path, cases: [], required: [] };
  kindReaders.set(clsName, entry);
  const keys = new Map();
  for (const object of objects) for (const [key, value] of Object.entries(object)) {
    if (!keys.has(key)) keys.set(key, []);
    keys.get(key).push(value);
  }
  for (const [key, values] of keys) {
    const at = `${path}.${key}`;
    const field = owner.keys.get(key);
    if (!field) throw new Error(`${at}: the census ${clsName} has no such key (RULING-6: ${clsName} is the kind's one class; its census must see every key the tables hold)`);
    const kinds = new Set(values.map(kindOf));
    if (kinds.size !== 1) throw new Error(`${at}: mixed kinds ${[...kinds].join(',')}`);
    const [kind] = kinds;
    let read;
    if (kind === 'number' && (field.type === 'double' || field.type === 'double?')) read = (n) => `${n}.Number()`;
    else if (kind === 'array' && field.type === 'double[]' && values.flat().every(isNum)) read = (n) => `Numbers(${n})`;
    else if (kind === 'object' && census.has(field.type)) {
      kindType(at, values, field.type);
      read = (n) => `Read${field.type}(${n})`;
    } else throw new Error(`${at}: a ${kind}, where the census ${clsName}.${field.field} is ${field.type}`);
    entry.cases.push({ key, field: field.field, read });
  }
  // A number the census holds always (`double`): a table object cannot lack it (an absent census double is NaN: RULING-6 R6.3).
  for (const [key, field] of owner.keys) {
    if (field.type !== 'double') continue;
    const lacking = objects.filter((object) => !(key in object)).length;
    if (lacking > 0) throw new Error(`${path}: ${lacking} objects lack ${key}, which the census ${clsName} holds as a double (never absent in a table object): RULING-6 is reopened`);
    entry.required.push(key);
  }
  return { type: clsName, read: (n) => `MovesRead.Read${clsName}(${n})` };
}

/** Registers the class of an object path from every object seen there; returns its name. */
function describe(path, objects) {
  const cls = classFor(path);
  const keys = new Map();
  for (const object of objects) for (const [key, value] of Object.entries(object)) {
    if (!keys.has(key)) keys.set(key, []);
    keys.get(key).push(value);
  }
  for (const [key, values] of keys) {
    const at = `${path}.${key}`;
    if (MIXED[at]) {
      const [textField, flagField] = MIXED[at];
      cls.fields.set(key, { field: pascal(key), jsKey: key, type: JS_VALUE, read: (n) => `${n}.IsString ? JsValue.Of(${n}.Text()) : JsValue.Of(${n}.Bool())`, text: textField, flag: flagField });
      continue;
    }
    const type = typeOf(at, values);
    const existing = cls.fields.get(key);
    if (existing && existing.type !== type.type) throw new Error(`${cls.name}.${key}: ${existing.type} vs ${type.type}`);
    cls.fields.set(key, { field: pascal(key), jsKey: key, ...type });
  }
  return cls.name;
}

describe('MOVES.*', Object.values(data.MOVES));
describe('STYLES.*', Object.values(data.STYLES));
describe('DEFENCES.*', Object.values(data.DEFENCES));
describe('STRATEGIES.*', Object.values(data.STRATEGIES));

const out = [];
const emit = (line = '') => out.push(line);
emit('// Generated by unity/Tools~/gen-moves.mjs from Assets/Hacs/Sim/Data/moves.json (the census of src/moves.js\'s tables). Do not edit: rerun the script.');
emit('// A field is null when the source object has no such key (JS `undefined`); a source object read as a dictionary is an OrderedMap in the source\'s key order.');
emit('using System;');
emit('using System.Collections.Generic;');
emit('using Hacs.Sim.Engine;');
emit('using Hacs.Sim.Foundation;');
emit();
emit('namespace Hacs.Sim');
emit('{');
emit('    /// <summary>Readers of the shapes the generated types share.</summary>');
emit('    internal static class MovesRead');
emit('    {');
emit('        public static double[] Numbers(DataNode n)');
emit('        {');
emit('            var r = new double[n.Count];');
emit('            for (int i = 0; i < r.Length; i++) r[i] = n[i].Number();');
emit('            return r;');
emit('        }');
emit();
emit('        public static string[] Strings(DataNode n)');
emit('        {');
emit('            var r = new string[n.Count];');
emit('            for (int i = 0; i < r.Length; i++) r[i] = n[i].Text();');
emit('            return r;');
emit('        }');
emit();
emit('        public static T[] Array<T>(DataNode n, Func<DataNode, T> read)');
emit('        {');
emit('            var r = new T[n.Count];');
emit('            for (int i = 0; i < r.Length; i++) r[i] = read(n[i]);');
emit('            return r;');
emit('        }');
emit();
emit('        public static OrderedMap<string, double> NumberMap(DataNode n)');
emit('        {');
emit('            var r = new OrderedMap<string, double>();');
emit('            foreach (var m in n.Members) r[m.Key] = m.Value.Number(); // js-for-of');
emit('            return r;');
emit('        }');
emit();
emit('        public static OrderedMap<string, string> StringMap(DataNode n)');
emit('        {');
emit('            var r = new OrderedMap<string, string>();');
emit('            foreach (var m in n.Members) r[m.Key] = m.Value.Text(); // js-for-of');
emit('            return r;');
emit('        }');
for (const [cls, entry] of kindReaders) {
  emit();
  emit(`        /// <summary>${entry.path} as the census ${cls}, the JS kind's one class (engine-review RULING-6): an unknown key throws${entry.required.length ? `, as does an object lacking ${entry.required.join(', ')}` : ''}.</summary>`);
  emit(`        public static ${cls} Read${cls}(DataNode n)`);
  emit('        {');
  emit(`            var r = new ${cls}();`);
  if (LOGGED.has(cls)) emit('            r.JsKeysFrom(); // (its own keys, in the data\'s order: its key log, JsKeyLog.cs)');
  emit('            foreach (var m in n.Members) // js-for-of');
  emit('            {');
  emit('                DataNode v = m.Value;');
  emit('                switch (m.Key)');
  emit('                {');
  for (const c of entry.cases) emit(`                    case "${c.key}": r.${c.field} = ${c.read('v')}; break;`);
  emit('                    default: throw new FormatException(v.Path + ": unknown key " + m.Key + " (rerun unity/Tools~/gen-moves.mjs)");');
  emit('                }');
  if (LOGGED.has(cls)) emit('                r.JsSet(m.Key);');
  emit('            }');
  if (entry.required.length) emit(`            if (${entry.required.map((key) => `!n.Has("${key}")`).join(' || ')}) throw new FormatException(n.Path + ": a ${cls} of the tables holds ${entry.required.join(', ')} (numbers the census holds always)");`);
  emit('            return r;');
  emit('        }');
}
// ---- the source's sharing (SHARING above): every later path of an object the walk met already, as a C# place over the read tables
const moves = await load('src/moves.js');
const movesText = readFileSync(join(root, 'src', 'moves.js'), 'utf8');
const declaredAt = (name) => movesText.search(new RegExp(`^export const ${name}\\b`, 'm'));
const isPlainShared = (v) => v !== null && typeof v === 'object' && (Array.isArray(v) || Object.getPrototypeOf(v) === Object.prototype);
const exportsInOrder = Object.keys(moves).filter((name) => isPlainShared(moves[name]) && declaredAt(name) >= 0).sort((a, b) => declaredAt(a) - declaredAt(b));
const firstPath = new Map();
const sharedPaths = []; // [path, first path]
const walkShared = (value, path) => {
  if (!isPlainShared(value)) return;
  if (firstPath.has(value)) {
    sharedPaths.push([path, firstPath.get(value)]);
    return;
  }
  firstPath.set(value, path);
  if (Array.isArray(value)) value.forEach((entry, at) => walkShared(entry, `${path}[${at}]`));
  else for (const key of Object.keys(value)) walkShared(value[key], `${path}.${key}`);
};
for (const name of exportsInOrder) walkShared(moves[name], name);
// The C# places of the exports (Moves.cs): MOVES, DEFENCES, STYLES, STRATEGIES as dictionaries of the classes above; TAP_SIDES the hand-written
// TapSides, whose one object member is `jab` (a MoveSpec). Any other export holding a shared object stops the script.
const ROOTS = { MOVES: { expr: 'm.All', entry: 'MOVES.*' }, DEFENCES: { expr: 'm.Defences', entry: 'DEFENCES.*' }, STYLES: { expr: 'm.Styles', entry: 'STYLES.*' }, STRATEGIES: { expr: 'm.Strategies', entry: 'STRATEGIES.*' } };
const TAP_SIDES_MEMBERS = { jab: { field: 'Jab', type: 'MoveSpec' } };
const typeName = (type) => type.replace(/\?$/, '');
/** The C# expression of a path of the module's tables, and the C# type there. */
function placeOf(path) {
  const steps = [...path.matchAll(/([A-Za-z_$][\w$]*)|\[(\d+)\]/g)].map((m) => (m[1] !== undefined ? { key: m[1] } : { index: Number(m[2]) }));
  const [root, ...rest] = steps;
  let expr;
  let type;
  if (root.key === 'TAP_SIDES') {
    const member = TAP_SIDES_MEMBERS[rest[0]?.key];
    if (!member) throw new Error(`sharing: ${path}: TAP_SIDES' C# TapSides holds no object at ${rest[0]?.key}`);
    expr = `m.TapSides.${member.field}`;
    type = member.type;
    rest.shift();
  } else {
    const at = ROOTS[root.key];
    if (!at || !rest.length || rest[0].key === undefined) throw new Error(`sharing: ${path}: no C# place for ${root.key}`);
    expr = `${at.expr}["${rest[0].key}"]`;
    type = className(at.entry);
    rest.shift();
  }
  for (const step of rest) {
    if (step.index !== undefined) {
      if (!type.endsWith('[]')) throw new Error(`sharing: ${path}: [${step.index}] of a ${type}`);
      expr += `[${step.index}]`;
      type = type.slice(0, -2);
      continue;
    }
    const cls = classes.get(type);
    const kind = kindReaders.get(type);
    let field;
    let next;
    if (cls) {
      const f = cls.fields.get(step.key);
      if (!f) throw new Error(`sharing: ${path}: ${type} has no field for ${step.key}`);
      field = f.field;
      next = typeName(f.type);
    } else if (kind) {
      const c = kind.cases.find((x) => x.key === step.key);
      if (!c) throw new Error(`sharing: ${path}: the census ${type} as read has no ${step.key}`);
      field = c.field;
      next = typeName(census.get(type).keys.get(step.key).type);
    } else throw new Error(`sharing: ${path}: no class ${type} to step into at ${step.key}`);
    expr += `.${field}`;
    type = next;
  }
  return { expr, type };
}
emit();
emit('        /// <summary>');
emit('        /// The source\'s sharing (gen-moves SHARING): every later path of an object the live module holds at an earlier one, made to hold the');
emit(`        /// object read at its first path (${sharedPaths.length} paths, the walk's order). Called once, when the tables are read (Moves.cs).`);
emit('        /// </summary>');
emit('        public static void ShareAsTheSource(Moves m)');
emit('        {');
for (const [path, first] of sharedPaths) {
  const alias = placeOf(path);
  const canonical = placeOf(first);
  if (alias.type !== canonical.type) throw new Error(`sharing: ${path} is a ${alias.type} in C#, ${first} a ${canonical.type}: one object needs one class`);
  emit(`            ${alias.expr} = ${canonical.expr}; // ${path} is ${first}`);
}
emit('            KeysAsTheSource(m);');
emit('        }');
// The keys holding undefined (SHARING above): every object the walk met first that has one, by its first path; written only where its
// C# class keeps a key log (gen-moves' OWN_KEYS classes, a census class Engine/JsKeyLog.cs logs), the others named in the summary.
const undefinedAt = [];
const unlogged = [];
for (const [value, path] of firstPath) {
  if (Array.isArray(value)) continue;
  const keys = Object.keys(value);
  const held = keys.filter((key) => value[key] === undefined);
  if (!held.length) continue;
  const place = placeOf(path);
  const logged = classes.get(place.type)?.ownKeys || LOGGED.has(place.type);
  if (!logged) {
    unlogged.push(`${path} (${held.join(', ')})`);
    continue;
  }
  const fields = classes.get(place.type)?.fields;
  for (const key of keys) if (fields && !fields.has(key)) throw new Error(`undefined keys: ${path}.${key}: ${place.type} has no field for it`);
  undefinedAt.push({ path, expr: place.expr, keys, held });
}
emit();
emit('        /// <summary>');
emit(`        /// The keys the source's objects hold as undefined, which moves.json drops (gen-moves SHARING): ${undefinedAt.length} objects, each`);
emit('        /// logged with its keys in Object.keys order, those undefined so.' + (unlogged.length ? ` Of a class with no key log, not written: ${unlogged.join('; ')}.` : ''));
emit('        /// </summary>');
emit('        private static void KeysAsTheSource(Moves m)');
emit('        {');
for (const { path, expr, keys, held } of undefinedAt) {
  emit(`            ${expr}.JsKeysFrom(${keys.map((key) => JSON.stringify(key)).join(', ')}); // ${path}`);
  for (const key of held) emit(`            ${expr}.JsSetUndefined(${JSON.stringify(key)});`);
}
emit('        }');
emit('    }');
for (const cls of classes.values()) {
  emit();
  emit(`    public sealed partial class ${cls.name}${cls.ownKeys ? ' : IJsKeyLogged' : ''}`);
  emit('    {');
  for (const f of cls.fields.values()) emit(`        [Js("${f.jsKey}")] public ${f.type} ${f.field};`);
  emit();
  if (cls.ownKeys) {
    emit('        /// <summary>');
    emit('        /// Its own keys in their order (Engine/JsKeyLog.cs), which a field cannot say: a table object\'s are its data\'s, and a record writes');
    emit('        /// them so (a world holds MOVES\' entries themselves). Private: the codec binds no key to it.');
    emit('        /// </summary>');
    emit('        private JsKeyLog _keyLog;');
    emit();
    emit('        JsKeyLog IJsKeyLogged.KeyLog { get => _keyLog; set => _keyLog = value; }');
    emit();
  }
  for (const f of cls.fields.values()) {
    if (!f.text) continue;
    emit(`        /// <summary>JS \`${f.jsKey}\` when it is a string, else null.</summary>`);
    emit(`        public string ${f.text} => ${f.field}.Kind == JsKind.String ? ${f.field}.Text : null;`);
    emit();
    emit(`        /// <summary>JS \`${f.jsKey}\` when it is a boolean, else null.</summary>`);
    emit(`        public bool? ${f.flag} => ${f.field}.Kind == JsKind.Bool ? ${f.field}.Bool : (bool?)null;`);
    emit();
  }
  emit(`        public static ${cls.name} Read(DataNode n)`);
  emit('        {');
  emit(`            var r = new ${cls.name}();`);
  if (cls.ownKeys) emit('            r.JsKeysFrom(); // (its own keys, in the data\'s order: its key log, JsKeyLog.cs)');
  emit('            foreach (var m in n.Members) // js-for-of');
  emit('            {');
  emit('                DataNode v = m.Value;');
  emit('                switch (m.Key)');
  emit('                {');
  const byKey = new Map();
  for (const f of cls.fields.values()) { if (!byKey.has(f.jsKey)) byKey.set(f.jsKey, []); byKey.get(f.jsKey).push(f); }
  for (const [jsKey, fs] of byKey) {
    if (fs.length === 1) emit(`                    case "${jsKey}": r.${fs[0].field} = ${fs[0].read('v')}; break;`);
    else emit(`                    case "${jsKey}": if (v.IsString) r.${fs[0].field} = v.Text(); else r.${fs[1].field} = v.Bool(); break;`);
  }
  emit('                    default: throw new FormatException(v.Path + ": unknown key " + m.Key + " (rerun unity/Tools~/gen-moves.mjs)");');
  emit('                }');
  if (cls.ownKeys) emit('                r.JsSet(m.Key);');
  emit('            }');
  emit('            return r;');
  emit('        }');
  emit();
  if (cls.ownKeys) {
    emit(`        /// <summary>A shallow copy, as JS's <c>{ ...x }</c>: nested objects and arrays are shared; its own keys the original's in their order (the key log copied, never shared).</summary>`);
    emit(`        public ${cls.name} Copy()`);
    emit('        {');
    emit(`            var copy = (${cls.name})MemberwiseClone();`);
    emit('            copy._keyLog = _keyLog?.Copy();');
    emit('            return copy;');
    emit('        }');
  } else {
    emit(`        /// <summary>A shallow copy, as JS's <c>{ ...x }</c>: nested objects and arrays are shared.</summary>`);
    emit(`        public ${cls.name} Copy() => (${cls.name})MemberwiseClone();`);
  }
  if (cls.name === 'MoveSpec') {
    emit();
    emit('        /// <summary>');
    emit('        /// JS <c>{ ...this, ...change }</c> on this copy: every key `change` has replaces this one\'s (an absent key of `change` changes nothing);');
    emit('        /// a key new to this one joins its key log last, in `change`\'s order where `change` has a log (else the codec writes it after the');
    emit('        /// logged keys, in the fields\' order).');
    emit('        /// </summary>');
    emit('        public void Override(MoveSpec change)');
    emit('        {');
    for (const f of cls.fields.values()) emit(f.type === JS_VALUE ? `            if (change.${f.field}.Kind != JsKind.Undefined) ${f.field} = change.${f.field};` : f.type.endsWith('?') ? `            if (change.${f.field}.HasValue) ${f.field} = change.${f.field};` : `            if (change.${f.field} != null) ${f.field} = change.${f.field};`);
    if (cls.ownKeys) {
      emit('            if (_keyLog == null || change._keyLog == null) return;');
      emit('            for (int i = 0; i < change._keyLog.Count; i++) if (!change._keyLog.UndefinedAt(i)) _keyLog.Set(change._keyLog.KeyAt(i));');
    }
    emit('        }');
  }
  emit('    }');
}
emit('}');
// --check: write nothing; exit 1 if a committed generated file differs from what the script makes (line endings aside).
const check = process.argv.includes('--check');
let stale = false;
function write(name, content) {
  if (!writeGeneratedFile(join(coreDir, name), content, { generator: 'gen-moves.mjs', label: name })) stale = true;
}
write('MovesTypes.g.cs', `${out.join('\n')}\n`);

// ---- POINT_ROOM and TAP_SIDES: from the live module, in the data files' encoding ($number for -0 / non-finite, $set for a Set)
const { POINT_ROOM, TAP_SIDES } = await load('src/moves.js');
function encode(value) {
  if (typeof value === 'number') return Number.isFinite(value) && !Object.is(value, -0) ? value : { $number: Object.is(value, -0) ? '-0' : String(value) };
  if (value instanceof Set) return { $set: [...value].map(encode) };
  if (Array.isArray(value)) return value.map(encode);
  if (value !== null && typeof value === 'object') return Object.fromEntries(Object.entries(value).filter(([, v]) => v !== undefined).map(([k, v]) => [k, encode(v)]));
  return value;
}
const json = JSON.stringify({ version: 1, source: 'src/moves.js POINT_ROOM, TAP_SIDES', tables: { POINT_ROOM: encode(POINT_ROOM), TAP_SIDES: encode(TAP_SIDES) } });
write('MovesTapData.g.cs', `// Generated by unity/Tools~/gen-moves.mjs from src/moves.js (POINT_ROOM, TAP_SIDES: the data export does not carry them). Do not edit: rerun the script.
namespace Hacs.Sim
{
    internal static class MovesTapData
    {
        public const string Json = @"${json.replace(/"/g, '""')}";
    }
}
`);

// ---- the source's own keys of MOVES (D37), from the live module: each entry's Object.keys and each object's in an entry (mass, from, to,
// fits, couched), in that order, with the keys holding undefined (`undefined`), which moves.json drops (the mirrored moves' `to`, `mid`,
// `counterArm`: moves.js:410). Tests/Golden/moves-keys.json, what Tests/JsKeyLogTests.cs holds a MOVES entry's key log to: the source's,
// never the C#'s own (KeysAsTheSource above writes the log; this file is the expectation).
const isPlainObject = (v) => isPlainShared(v) && !Array.isArray(v);
const ownKeysOf = (object) => {
  const keys = Object.keys(object);
  return { keys, undefined: keys.filter((key) => object[key] === undefined) };
};
const moveKeyLines = Object.keys(moves.MOVES).map((name) => {
  const move = moves.MOVES[name];
  const objects = Object.fromEntries(Object.keys(move).filter((key) => isPlainObject(move[key])).map((key) => [key, ownKeysOf(move[key])]));
  return `   ${JSON.stringify(name)}: ${JSON.stringify({ ...ownKeysOf(move), objects })}`;
});
const movesKeysOf = 'src/moves.js MOVES, the live module: each entry\'s own keys in Object.keys order, and each object\'s in an entry; `undefined`: the keys holding undefined, which moves.json drops';
const movesKeys = `{\n "version": 1,\n "source": "unity/Tools~/gen-moves.mjs",\n "of": ${JSON.stringify(movesKeysOf)},\n "tables": {\n  "MOVES": {\n${moveKeyLines.join(',\n')}\n  }\n }\n}\n`;
if (!writeGeneratedFile(join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Golden', 'moves-keys.json'), movesKeys, { generator: 'gen-moves.mjs', label: 'Tests/Golden/moves-keys.json' })) stale = true;
if (stale) process.exit(1);
console.log(`gen-moves: ${classes.size} classes${check ? ' (check: up to date)' : ''}`);
