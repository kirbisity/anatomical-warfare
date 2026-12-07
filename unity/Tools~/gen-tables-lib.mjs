// The shared engine of the body cycle's table generators (slice C6a): gen-weapons.mjs, gen-loadout.mjs, gen-outfits.mjs, gen-body.mjs and
// gen-pose.mjs each describe one source module and call `generateModule`. Node 22.
//
// What it does, from the LIVE module (never by hand):
//   - every exported table (an object, an array or a number; not a function), in the order the module declares them (its `export const`s);
//   - the shapes: every object is a record class (a typed field per key, the union of the keys of every object of that class, named in
//     PascalCase) or, where the module says so (`maps`), a TableMap (a dictionary: read by a key in a variable, or listed whole). A class
//     is named by where it sits: `<OwnerClass>.<key>`, a map's values `<slot>.*`, an array's elements `<slot>[]`; `names` overrides.
//   - one key, one field, with E0's codec attribute [Js("key")]; its C# type by the rules in csTypeOf (below): a key holding values of
//     several kinds is a JsValue (E0's), as is an array element of several kinds.
//   - identity: an object or array met at a second path is the same object (TableLinks `shared`, by data path, the first path canonical);
//     a key that holds `undefined` (JSON drops it) is listed with its place in the key order (TableLinks `undefined`).
//   - the values: the tables tools/exportdata.js exports are read from Sim/Data/<file> (checked here to equal the live module's table, or
//     this throws: rerun export-sim-data.mjs); the others are written into the generated file as JSON in the same encoding.
// Refuses what it cannot represent: a function, a Set/Map/typed array, a class instance, an integer-like key in a record, a key that is
// not an identifier in a record, undefined in a dictionary or an array, a key whose field name is taken.
// `--check`: writes nothing, exits 1 if the generated file differs. A rerun is byte-identical.

import { readFileSync } from 'node:fs';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { MIXED, anyAttribute, arrayType, boolType, dictType, nullishFlags, numberType, oneKind, stringType } from './jskinds.mjs';
import { holds, parseType, readOwnedClasses } from './owned.mjs';

export const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const coreDir = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core');
const dataDir = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Data');
const lf = (t) => t.replace(/\r\n/g, '\n');
// Whether the tree has E0's JsAttribute (Optional, Undefined) and JsAnyAttribute: the generated attributes follow what compiles.
const E0_ATTRIBUTES = /public bool Optional;/.test(readFileSync(join(coreDir, 'Engine', 'Snapshot.cs'), 'utf8')) && /class JsAnyAttribute\b/.test(readFileSync(join(coreDir, 'Engine', 'Snapshot.cs'), 'utf8'));

const isPlain = (v) => v !== null && typeof v === 'object' && !Array.isArray(v) && Object.getPrototypeOf(v) === Object.prototype;
const isIndexKey = (k) => /^(0|[1-9]\d*)$/.test(k) && Number(k) < 2 ** 32 - 1;
const pascal = (key) => key[0].toUpperCase() + key.slice(1);
const RESERVED = new Set(['Keys', 'Has', 'IsUndefined', 'Get', 'Field', 'Read', 'JsSpread', 'JsFields', 'SetKeys', 'SetSpreadKeys', 'Equals', 'GetType', 'ToString', 'GetHashCode', 'MemberwiseClone', 'Finalize', 'Json', 'Load',
  'IsKey', 'SetKey', 'SetWithKeys', 'MarkUndefined', 'JsWith', 'JsLiteral', 'AfterRow', 'JsDelete']);
// PascalCase names the source scan bans (RULES.md: \bSingle\b, \bRandom\b) or that are C# keywords once capitalised: a Js prefix.
const BANNED_NAMES = new Set(['Single', 'Random']);

/** The exporter's encoding (tools/exportdata.js encodeTable with export-sim-data.mjs's -0): undefined keys dropped, $number for non-finite and -0. */
export function encode(value, path = '') {
  if (typeof value === 'number') return Number.isFinite(value) && !Object.is(value, -0) ? value : { $number: Object.is(value, -0) ? '-0' : String(value) };
  if (value === null || typeof value !== 'object') return value;
  if (Array.isArray(value)) return value.map((v, i) => (v === undefined ? null : encode(v, `${path}[${i}]`)));
  if (!isPlain(value)) throw new Error(`${path}: a ${value.constructor?.name} is not table data`);
  const out = {};
  for (const key of Object.keys(value)) if (value[key] !== undefined) out[key] = encode(value[key], `${path}.${key}`);
  return out;
}

function kindOf(v, path) {
  if (v === undefined) return 'undefined';
  if (v === null) return 'null';
  if (typeof v === 'number' || typeof v === 'string' || typeof v === 'boolean') return typeof v;
  if (Array.isArray(v)) return 'array';
  if (isPlain(v)) return 'object';
  throw new Error(`${path}: ${typeof v === 'function' ? 'a function' : v?.constructor?.name ?? typeof v} is not table data`);
}

/**
 * spec: { module: 'src/weapons.js', moduleClass: 'WeaponsTables', namespace, out: 'Gear/WeaponsTables.g.cs', dataFile: 'weapons.json' | null,
 *   skip: [export names], names: { slot: ClassName }, maps: [slots], samples: { ClassName: { key: value } }, renames: { 'Class.key': Field },
 *   derived: { EXPORT: { type, expr } }, usings: [...], summary: 'doc line', partialClasses: { ClassName: 'base or modifiers' },
 *   (E3, one C# type per JS kind across generators:)
 *   external: [{ generator, file, namespace, classes: [ClassName] }]: classes another generator writes (its C# output `file` under Core/):
 *     an object this module's tables hold at a slot `names` gives one of these is read by that class's own reader, never declared here, and
 *     every key and kind seen in such objects (at any depth) must be one the owner's class holds (the subset check, as gen-shape's; a
 *     number at an integer field must be whole and in its range), or this throws, naming the key and the owner;
 *   codeOnly: { 'Class.key': { type, why } }: a key no table holds that code puts on objects of the class, of a hand-written C# type (an
 *     object the module makes: outfits.js's arm table); optional, and a table holding it throws at load;
 *   widen: { 'Class.key': [values] }: values code puts at a key the tables also hold (a set's `blurb` of '' where its table's is an
 *     object): typed with the tables' values, never in the data;
 *   dispatch: true: the module class gets `RecordWith(record, changes)`, JsWith by a record's runtime class over every class here (no
 *     reflection: the sim's code paths run under IL2CPP's stripping);
 *   (A5a-null, engine-review RULING-6, as gen-config's and gen-moves' KINDS:)
 *   kinds: { slot: { cls, file, why } }: a table object the state holds by reference at a place whose census class is `cls` (gen-shape's,
 *     declared in Core/`file`): the slot's objects are read into that class (a reader in <moduleClass>Kinds, keeping the tables' sharing),
 *     with no class of their own here, so the Tables hold the very object the place declares. Each key must be a number field of the
 *     census class, and a number it holds always (`double`) must be in every object, else this throws. }
 */
export async function generateModule(spec) {
  const live = await import(pathToFileURL(join(root, spec.module)).href);
  const text = lf(readFileSync(join(root, spec.module), 'utf8'));
  const exported = Object.keys(live).filter((name) => typeof live[name] !== 'function' && !(spec.skip ?? []).includes(name) && !(name in (spec.derived ?? {})));
  const at = (name) => {
    const i = text.search(new RegExp(`^export const ${name}\\b`, 'm'));
    if (i < 0) throw new Error(`${spec.module}: no \`export const ${name}\``);
    return i;
  };
  const order = exported.sort((a, b) => at(a) - at(b));
  const dataTables = spec.dataFile ? JSON.parse(readFileSync(join(dataDir, spec.dataFile), 'utf8')).tables : {};
  const own = `${spec.moduleClass}`; // the embedded data's file name in paths
  const pathOf = (name) => (name in dataTables ? `${spec.dataFile}.tables.${name}` : `${own}.tables.${name}`);
  for (const name of Object.keys(dataTables)) {
    if (!order.includes(name)) throw new Error(`${spec.dataFile} has ${name}, which the module does not export as a table`);
    if (JSON.stringify(dataTables[name]) !== JSON.stringify(encode(live[name], name))) throw new Error(`${spec.dataFile} ${name} differs from the live module: rerun node unity/Tools~/export-sim-data.mjs`);
  }

  const maps = new Set(spec.maps ?? []);
  const names = spec.names ?? {};
  const slots = new Map(); // slot id -> { kinds: Map(kind -> count), firstPath }
  const classes = new Map(); // name -> { name, instances, keys: Map(key -> count), paths: [] }
  const seen = new Map(); // object -> { path, slot }
  const shared = [];
  const undefinedKeys = [];
  const base = (owner) => owner.replace(/(Spec|Tables|Table)$/, '');
  const defaultName = (slot) => {
    if (slot.endsWith('.*')) return `${defaultName(slot.slice(0, -2))}Entry`;
    if (slot.endsWith('[]')) return `${defaultName(slot.slice(0, -2))}Item`;
    const dot = slot.lastIndexOf('.');
    const owner = slot.slice(0, dot);
    const key = slot.slice(dot + 1);
    if (owner === spec.moduleClass) return `${pascal(key.toLowerCase().replace(/_(.)/g, (m, c) => c.toUpperCase()))}Table`;
    return base(owner) + pascal(key);
  };
  const classOf = (slot) => names[slot] ?? defaultName(slot);
  const slotOf = (id) => {
    if (!slots.has(id)) slots.set(id, { id, kinds: new Map(), count: 0 });
    return slots.get(id);
  };

  function walk(value, slotId, path) {
    const slot = slotOf(slotId);
    const kind = kindOf(value, path);
    slot.kinds.set(kind, (slot.kinds.get(kind) ?? 0) + 1);
    slot.count++;
    // (For the external check: whether an owner's integer field holds every number here, the first one not a whole number and the range.)
    if (kind === 'number') {
      if (!Number.isInteger(value) || Object.is(value, -0)) slot.notWhole ??= value;
      else {
        slot.least = Math.min(slot.least ?? value, value);
        slot.most = Math.max(slot.most ?? value, value);
      }
    }
    if (kind !== 'object' && kind !== 'array') return;
    if (path !== null && seen.has(value)) {
      const first = seen.get(value);
      if (first.slot !== slotId && !(kind === 'object' && !maps.has(slotId) && !maps.has(first.slot) && classOf(first.slot) === classOf(slotId)))
        throw new Error(`${path} is ${first.path}, but their places are typed apart (${slotId} vs ${first.slot}): give them one class (names)`);
      shared.push([path, first.path]);
      return;
    }
    if (path !== null) seen.set(value, { path, slot: slotId });
    if (kind === 'array') {
      value.forEach((v, i) => {
        if (v === undefined) throw new Error(`${path}[${i}]: undefined in an array`);
        walk(v, `${slotId}[]`, path === null ? null : `${path}[${i}]`);
      });
      return;
    }
    if (maps.has(slotId)) {
      for (const key of Object.keys(value)) {
        if (value[key] === undefined) throw new Error(`${path}.${key}: undefined in a dictionary`);
        if (/[.[\]{]/.test(key)) throw new Error(`${path}: key ${key} would break a data path`);
        walk(value[key], `${slotId}.*`, path === null ? null : `${path}.${key}`);
      }
      return;
    }
    const name = classOf(slotId);
    if (!classes.has(name)) classes.set(name, { name, instances: 0, keys: new Map(), paths: [] });
    const cls = classes.get(name);
    // A sample (path null) is not an object of the tables: its keys are known, never counted (so they are optional).
    const counted = path === null ? 0 : 1;
    cls.instances += counted;
    if (path !== null && cls.paths.length < 3 && !cls.paths.includes(slotId)) cls.paths.push(slotId);
    Object.keys(value).forEach((key, index) => {
      if (!/^[A-Za-z_][A-Za-z0-9_]*$/.test(key) || isIndexKey(key)) throw new Error(`${path}.${key}: not an identifier (a dictionary? add the slot to maps)`);
      cls.keys.set(key, (cls.keys.get(key) ?? 0) + counted);
      if (value[key] === undefined) {
        if (path === null) return;
        undefinedKeys.push([path, key, index]);
        slotOf(`${name}.${key}`).kinds.set('undefined', 1);
        return;
      }
      walk(value[key], `${name}.${key}`, path === null ? null : `${path}.${key}`);
    });
  }

  for (const name of order) walk(live[name], `${spec.moduleClass}.${name}`, pathOf(name));
  // Keys the source reads that no table holds (`samples`): typed from a sample value, optional, never in the data.
  for (const [className, keys] of Object.entries(spec.samples ?? {})) {
    const cls = classes.get(className);
    if (!cls) throw new Error(`samples: no class ${className}`);
    for (const [key, value] of Object.entries(keys)) {
      if (cls.keys.has(key)) throw new Error(`samples: ${className}.${key} is in the data already`);
      cls.keys.set(key, 0);
      walk(value, `${className}.${key}`, null);
    }
  }
  // Values code puts at a key the tables hold (`widen`): their kinds join the slot's, never the data.
  for (const [slotId, values] of Object.entries(spec.widen ?? {})) {
    const [className, key] = slotId.split('.');
    if (!classes.get(className)?.keys.get(key)) throw new Error(`widen: ${slotId} is not a key the tables hold (samples)`);
    for (const value of values) walk(value, slotId, null);
  }
  // Keys code puts on objects of a class, of a hand-written C# type (`codeOnly`): optional, never in the data.
  const codeOnly = spec.codeOnly ?? {};
  for (const slotId of Object.keys(codeOnly)) {
    const [className, key] = slotId.split('.');
    const cls = classes.get(className);
    if (!cls) throw new Error(`codeOnly: no class ${className}`);
    if (cls.keys.has(key)) throw new Error(`codeOnly: ${slotId} is a key the tables or samples hold already`);
    cls.keys.set(key, 0);
  }

  // ---- classes another generator owns (`external`): read by the owner's class; every key and kind seen there is the owner's (subset check)
  const externalOf = new Map(); // class name -> { generator, namespace, owner: { keys } }
  for (const ext of spec.external ?? []) {
    const owners = readOwnedClasses(coreDir, [ext.file]);
    for (const name of ext.classes) {
      const owner = owners.get(name);
      if (!owner) throw new Error(`external: no class ${name} in ${ext.file} (${ext.generator})`);
      externalOf.set(name, { generator: ext.generator, namespace: ext.namespace ?? owner.ns, owner, enums: owners.enums });
    }
  }
  const subsetFailures = [];
  /** The C# integer types a number can be (owned.mjs's scalars), by their ranges. */
  const INTEGER_RANGES = { int: [-2147483648, 2147483647], uint: [0, 4294967295], short: [-32768, 32767], ushort: [0, 65535], byte: [0, 255], sbyte: [-128, 127] };
  /** Whether a slot's values fit the owner's field type (`type`, owned.mjs parseType); failures listed at `where`. */
  function checkSlotFits(slotId, type, where, generator) {
    const slot = slots.get(slotId);
    if (!slot) return;
    for (const kind of slot.kinds.keys()) {
      if (kind === 'undefined') continue;
      if (kind === 'null') {
        if (type.kind === 'scalar' && !type.nullable && type.name !== 'string') subsetFailures.push(`${where}: null; the owner's ${type.name} (${generator}) cannot hold it`);
        continue;
      }
      if (kind === 'number' || kind === 'string' || kind === 'boolean') {
        if (!holds(type, kind)) subsetFailures.push(`${where}: a ${kind}; the owner's type (${generator}) is ${JSON.stringify(type)}`);
        else if (kind === 'number' && type.kind === 'scalar' && INTEGER_RANGES[type.name]) {
          // An integer field holds whole numbers in its range only (the snapshot codec refuses the rest at load, as C# would truncate them).
          const [lo, hi] = INTEGER_RANGES[type.name];
          if (slot.notWhole !== undefined) subsetFailures.push(`${where}: ${Object.is(slot.notWhole, -0) ? '-0' : slot.notWhole}, not a whole number; the owner's ${type.name} (${generator}) cannot hold it`);
          else if (slot.least < lo || slot.most > hi) subsetFailures.push(`${where}: ${slot.least < lo ? slot.least : slot.most}, outside the owner's ${type.name} (${generator})`);
        }
        continue;
      }
      let as = type;
      if (as.kind === 'jsvalue') {
        as = as.any.find((t) => (kind === 'object' ? ['class', 'tablemap'] : ['array']).includes(t.kind));
        if (!as) {
          subsetFailures.push(`${where}: a${kind === 'object' ? 'n object' : 'n array'}; the owner's JsValue (${generator}) names no such type ([JsAny])`);
          continue;
        }
      }
      if (kind === 'array') {
        if (as.kind !== 'array') subsetFailures.push(`${where}: an array; the owner's type (${generator}) is ${JSON.stringify(as)}`);
        else checkSlotFits(`${slotId}[]`, as.of, `${where}[]`, generator);
      } else if (maps.has(slotId)) {
        if (as.kind !== 'tablemap') subsetFailures.push(`${where}: a dictionary; the owner's type (${generator}) is ${JSON.stringify(as)}`);
        else checkSlotFits(`${slotId}.*`, as.of, `${where}.*`, generator);
      } else if (as.kind !== 'class' || as.name !== classOf(slotId)) {
        subsetFailures.push(`${where}: an object of ${classOf(slotId)}; the owner's type (${generator}) is ${JSON.stringify(as)}`);
      } else if (!externalOf.has(as.name)) {
        subsetFailures.push(`${where}: an object of the owner's ${as.name} (${generator}): list it in external too (else it is declared twice)`);
      }
    }
  }
  for (const [name, ext] of externalOf) {
    const cls = classes.get(name);
    if (!cls) continue;
    for (const key of cls.keys.keys()) {
      const field = ext.owner.keys.get(key);
      if (!field) {
        subsetFailures.push(`${name}.${key}: the tables hold this key; ${name} (${ext.generator}) has no such key`);
        continue;
      }
      checkSlotFits(`${name}.${key}`, parseType(field.type, field.any, ext.enums), `${name}.${key}`, ext.generator);
    }
  }
  // ---- census kinds (`kinds`): the slot's class is the census class; its keys checked against it (numbers only, as gen-config's KINDS)
  const LOGGED = new Set([...readFileSync(join(coreDir, 'Engine', 'JsKeyLog.cs'), 'utf8').matchAll(/public sealed partial class (\w+) : IJsKeyLogged\b/g)].map((m) => m[1]));
  const kindOfSlot = new Map(); // slot id -> { cls, ns, cases: [{ key, field }], required: [key], logged, why }
  const kindClasses = new Set(); // the class names classOf gives those slots (never declared here)
  for (const [slotId, kind] of Object.entries(spec.kinds ?? {})) {
    const slot = slots.get(slotId);
    if (!slot || [...slot.kinds.keys()].some((k) => k !== 'object')) throw new Error(`kinds: ${slotId} holds no objects, or not only objects, in ${spec.module}`);
    const owner = readOwnedClasses(coreDir, [kind.file]).get(kind.cls);
    if (!owner) throw new Error(`kinds: no class ${kind.cls} in ${kind.file}`);
    const name = classOf(slotId);
    const cls = classes.get(name);
    const cases = [];
    for (const [key] of cls.keys) {
      const field = owner.keys.get(key);
      if (!field) throw new Error(`kinds: ${slotId}.${key}: the census ${kind.cls} has no such key (RULING-6: the kind's one class holds every key of the kind)`);
      const held = slots.get(`${name}.${key}`);
      if ([...held.kinds.keys()].some((k) => k !== 'number')) throw new Error(`kinds: ${slotId}.${key}: not a number; the generator reads only numbers into a census class`);
      if (field.type !== 'double' && field.type !== 'double?') throw new Error(`kinds: ${slotId}.${key}: a number, where the census ${kind.cls}.${field.field} is ${field.type}`);
      cases.push({ key, field: field.field });
    }
    const required = [...owner.keys].filter(([, f]) => f.type === 'double').map(([key]) => key);
    for (const key of required) if ((cls.keys.get(key) ?? 0) !== cls.instances) throw new Error(`kinds: ${slotId}: an object lacks ${key}, which the census ${kind.cls} holds as a double (never absent in a table object)`);
    kindOfSlot.set(slotId, { cls: kind.cls, ns: owner.ns, cases, required, logged: LOGGED.has(kind.cls), why: kind.why });
    kindClasses.add(name);
  }
  for (const [slotId, slot] of slots) if (kindClasses.has(classOf(slotId)) && !kindOfSlot.has(slotId) && slot.kinds.has('object')) throw new Error(`kinds: ${slotId} is a ${classOf(slotId)} too: list it in kinds`);

  if (subsetFailures.length) throw new Error(`${spec.generator}: external classes: ${subsetFailures.length} keys or values the owners' classes do not hold:\n  ${subsetFailures.join('\n  ')}`);

  // ---- types: THE RULES are jskinds.mjs's (one module with gen-shape.mjs and gen-moves.mjs, slice E1), owner 'table'. Here: a number
  //   always there is double (starting NaN: absent reads NaN, as undefined does in arithmetic), else double?; Infinity, -Infinity, NaN and
  //   -0 are numbers, their bits kept (the data's $number); an array T[]; an object its record class (a TableRecord) or, where the slot is a
  //   dictionary (`maps`), TableMap<V>; several kinds, or nothing but null, a JsValue whose object or array is read as that kind's type at
  //   the slot, with its identity ([JsAny] names those types, so the snapshot codec makes the same);
  //   field   -> the key in PascalCase (a name the source scan bans gets a Js prefix; `renames` for a collision), with [Js("key")]
  //              (Optional where an object of the class lacks the key, Undefined where one holds undefined and none null).
  const valueKinds = (slot) => [...slot.kinds.keys()].filter((k) => k !== 'null' && k !== 'undefined');
  /**
   * The C# type of a slot's values: { cs, init, read(node, links, depth) -> a C# expression }. `alwaysThere`: a record key every object of
   * its class has, never null or undefined. A reader (a Func<DataNode, TableLinks, T>) is `(e<d>, l<d>) => read(e<d>, l<d>, d + 1)`.
   */
  function csTypeOf(slotId, alwaysThere) {
    const slot = slots.get(slotId);
    const kinds = slot ? valueKinds(slot) : [];
    const nullable = !alwaysThere || !slot || slot.kinds.has('null') || slot.kinds.has('undefined');
    if (oneKind(kinds) === 'mixed') {
      const objectRead = (d) => (kinds.includes('object') ? reader(typed(slotId, 'object').read, d) : 'null');
      const arrayRead = (d) => (kinds.includes('array') ? reader(typed(slotId, 'array').read, d) : 'null');
      const any = [...(kinds.includes('object') ? [typed(slotId, 'object').cs] : []), ...(kinds.includes('array') ? [typed(slotId, 'array').cs] : [])];
      return { cs: MIXED, init: '', any, read: (n, l, d) => `TableRead.Value(${n}, ${l}, ${objectRead(d)}, ${arrayRead(d)})` };
    }
    const [kind] = kinds;
    if (kind === 'number') return { ...numberType({ owner: 'table', nullable }), read: nullable ? (n) => `${n}.IsNull ? (double?)null : ${n}.Number()` : (n) => `${n}.Number()` };
    if (kind === 'string') return { ...stringType(), read: (n) => `${n}.IsNull ? null : ${n}.Text()` };
    if (kind === 'boolean') return { ...boolType({ nullable }), read: nullable ? (n) => `${n}.IsNull ? (bool?)null : ${n}.Bool()` : (n) => `${n}.Bool()` };
    return { ...typed(slotId, kind), init: '' };
  }
  const reader = (read, d) => `(e${d}, l${d}) => ${read(`e${d}`, `l${d}`, d + 1)}`;
  /** The type of the object or array kind at a slot: an array of its elements, a TableMap of its values, or its record class. */
  function typed(slotId, kind) {
    if (kind === 'array') {
      const element = csTypeOf(`${slotId}[]`, !slots.get(`${slotId}[]`)?.kinds.has('null'));
      return { cs: arrayType(element.cs, { owner: 'table' }), read: (n, l, d) => `TableRead.Array(${n}, ${l}, ${reader(element.read, d)})` };
    }
    if (maps.has(slotId)) {
      const value = csTypeOf(`${slotId}.*`, !slots.get(`${slotId}.*`)?.kinds.has('null'));
      return { cs: dictType(value.cs, { owner: 'table' }), read: (n, l, d) => `TableMap<${value.cs}>.Read(${n}, ${l}, ${reader(value.read, d)})` };
    }
    const cls = classOf(slotId);
    // A census kind (`kinds`): the census class, read by this module's reader for it.
    const census = kindOfSlot.get(slotId);
    if (census) {
      const plain = spec.namespace === census.ns || spec.namespace.startsWith(`${census.ns}.`);
      return { cs: plain ? census.cls : `global::${census.ns}.${census.cls}`, read: (n, l) => `global::${spec.namespace}.${spec.moduleClass}Kinds.Read${census.cls}(${n}, ${l})` };
    }
    // A class another generator owns (`external`): its own reader; named plainly where its namespace encloses this one's.
    const ext = externalOf.get(cls);
    if (ext) {
      const plain = spec.namespace === ext.namespace || spec.namespace.startsWith(`${ext.namespace}.`);
      return { cs: plain ? cls : `global::${ext.namespace}.${cls}`, read: (n, l) => `global::${ext.namespace}.${cls}.Read(${n}, ${l})` };
    }
    // Qualified: a field can bear its class's name (loadout's KIT_ARMS is a TableMap<KitArms> named KitArms).
    return { cs: cls, read: (n, l) => `global::${spec.namespace}.${cls}.Read(${n}, ${l})` };
  }
  /** The field of a record key. */
  function fieldOf(className, key, everyObject) {
    const slotId = `${className}.${key}`;
    const slot = slots.get(slotId);
    let name = spec.renames?.[slotId] ?? pascal(key);
    if (BANNED_NAMES.has(name)) name = `Js${name}`;
    if (codeOnly[slotId]) {
      // (Made in code only: a table holding it is a table this generator never saw.)
      const attribute = `[Js("${key}"${E0_ATTRIBUTES ? ', Optional = true' : ''})]`;
      return { key, field: name, attribute, cs: codeOnly[slotId].type, init: '', read: `v.IsNull ? (${codeOnly[slotId].type})null : throw new FormatException(v.Path + ": ${key} is made in code only (${codeOnly[slotId].why}): rerun unity/Tools~/${spec.generator}")` };
    }
    const type = csTypeOf(slotId, everyObject && !slot.kinds.has('null') && !slot.kinds.has('undefined'));
    // E0's codec attributes (Snapshot.cs): [Js("key")] always; Optional and Undefined, and [JsAny] (the class an object in a JsValue field
    // is made as), where the tree's JsAttribute has them (E0's does; the one before E0's merge takes the key only: rerun after the merge).
    const flags = nullishFlags({ absent: !everyObject, nulls: [...slot.kinds.keys()].filter((k) => k === 'null' || k === 'undefined') });
    const optional = E0_ATTRIBUTES && flags.optional ? ', Optional = true' : '';
    const undefinedToo = E0_ATTRIBUTES && flags.undefined ? ', Undefined = true' : '';
    const any = E0_ATTRIBUTES && type.cs === MIXED && type.any.length ? `[${anyAttribute(type.any)}] ` : '';
    const attribute = `[Js("${key}"${optional}${undefinedToo})] ${any}`.trimEnd();
    return { key, field: name, attribute, cs: type.cs, init: type.init, read: type.read('v', 'links', 0) };
  }

  const out = [];
  const emit = (line = '') => out.push(line);
  const typeDescriptions = [];
  for (const cls of classes.values()) {
    if (externalOf.has(cls.name) || kindClasses.has(cls.name)) continue;
    const fields = [];
    const memberNames = new Set([cls.name]);
    for (const [key, count] of cls.keys) {
      // (A key only a sample gives, count 0, is optional, even on a class no table holds.)
      const f = fieldOf(cls.name, key, count > 0 && count === cls.instances);
      if (RESERVED.has(f.field) || memberNames.has(f.field)) throw new Error(`${cls.name}.${key}: member name ${f.field} is taken (renames)`);
      memberNames.add(f.field);
      fields.push(f);
    }
    typeDescriptions.push({ cls, fields });
  }

  // ---- the module class: the tables in declaration order
  const camel = (name) => pascal(name.toLowerCase().replace(/_(.)/g, (m, c) => c.toUpperCase()));
  const rootFields = order.map((name) => ({ name, field: camel(name), f: fieldOf(spec.moduleClass, name, true), fromData: name in dataTables }));

  emit('// <auto-generated>');
  emit(`// Generated by unity/Tools~/${spec.generator} from the live ${spec.module} (frozen source commit) with unity/Tools~/gen-tables-lib.mjs: do not edit; rerun the script.`);
  emit(`// ${spec.dataFile ? `The tables in Sim/Data/${spec.dataFile} are read from it; the rest are the module's own values, in Json below.` : "The module's tables are its own values, in Json below."}`);
  emit('// A field is null where the object has no such key, or holds null or undefined there (TableRecord.Has and IsUndefined tell those apart);');
  emit('// [Js("key")] is the JS key the snapshot codec binds the field to.');
  emit('// </auto-generated>');
  emit('using System;');
  for (const u of spec.usings ?? []) emit(`using ${u};`);
  emit('using Hacs.Sim.Engine;');
  emit('using Hacs.Sim.Foundation;');
  emit();
  emit(`namespace ${spec.namespace}`);
  emit('{');
  emit(`    /// <summary>${spec.summary}</summary>`);
  emit(`    public sealed partial class ${spec.moduleClass}`);
  emit('    {');
  for (const r of rootFields) {
    emit(`        /// <summary>${spec.module.replace(/^src\//, '')} ${r.name}.</summary>`);
    emit(`        public readonly ${r.f.cs} ${r.field};`);
    emit();
  }
  for (const [name, d] of Object.entries(spec.derived ?? {})) {
    emit(`        /// <summary>${spec.module.replace(/^src\//, '')} ${name}: ${d.doc}</summary>`);
    emit(`        public readonly ${d.type} ${camel(name)};`);
    emit();
  }
  emit(`        private ${spec.moduleClass}(DataNode data, DataNode own)`);
  emit('        {');
  emit('            var links = new TableLinks(own["links"]);');
  emit('            DataNode mine = own["tables"];');
  if (spec.dataFile) emit('            DataNode exported = data["tables"];');
  emit('            DataNode v;');
  for (const r of rootFields) {
    emit(`            v = ${r.fromData ? 'exported' : 'mine'}["${r.name}"];`);
    emit(`            ${r.field} = ${r.f.read};`);
  }
  for (const [name, d] of Object.entries(spec.derived ?? {})) emit(`            ${camel(name)} = ${d.expr};`);
  emit('        }');
  emit();
  emit(`        /// <summary>Builds the module's tables: <paramref name="readData"/> returns the text of a file of Sim/Data by its name.</summary>`);
  emit(`        public static ${spec.moduleClass} Load(Func<string, string> readData) =>`);
  emit(`            new ${spec.moduleClass}(${spec.dataFile ? `Data.Parse(readData("${spec.dataFile}"), "${spec.dataFile}")` : 'null'}, Data.Parse(Json, "${own}"));`);
  if (spec.dispatch) {
    // E3: JsWith by a record's runtime class (outfits.js paintedLook copies the pieces a path names, of whatever class), with no reflection.
    emit();
    emit('        /// <summary>');
    emit('        /// JS <c>{ ...record, key: value, ... }</c> for a record of any class of this module, by its runtime class (its generated JsWith: no');
    emit('        /// reflection). A value for a key the class holds as a JsValue may be given as the plain value (a string, a number, a bool, an object).');
    emit('        /// </summary>');
    emit('        public static TableRecord RecordWith(TableRecord record, params (string Key, object Value)[] changes)');
    emit('        {');
    emit('            switch (record)');
    emit('            {');
    for (const { cls, fields } of typeDescriptions) {
      const any = fields.filter((f) => f.cs === MIXED).map((f) => `"${f.key}"`);
      emit(`                case ${cls.name} r: return ${cls.name}.JsWith(r, ${any.length ? `AsJsValues(changes, ${any.join(', ')})` : 'changes'});`);
    }
    emit(`                default: throw new ArgumentException("${spec.moduleClass}.RecordWith: a " + (record?.GetType().Name ?? "null") + " is no class of ${spec.module}");`);
    emit('            }');
    emit('        }');
    emit();
    emit('        /// <summary>The changes with each value for one of <paramref name="keys"/> (a JsValue field) as a JsValue.</summary>');
    emit('        private static (string Key, object Value)[] AsJsValues((string Key, object Value)[] changes, params string[] keys)');
    emit('        {');
    emit('            var made = new (string Key, object Value)[changes.Length];');
    emit('            for (int i = 0; i < changes.Length; i++)');
    emit('            {');
    emit('                object v = changes[i].Value;');
    emit('                if (!(v is JsValue) && Array.IndexOf(keys, changes[i].Key) >= 0)');
    emit('                    v = v is string s ? JsValue.Of(s) : v is double d ? JsValue.Of(d) : v is bool b ? JsValue.Of(b) : JsValue.OfObject(v);');
    emit('                made[i] = (changes[i].Key, v);');
    emit('            }');
    emit('            return made;');
    emit('        }');
  }
  emit('    }');

  for (const { cls, fields } of typeDescriptions) {
    emit();
    emit(`    /// <summary>${cls.paths.map((p) => p.replace(`${spec.moduleClass}.`, '')).join(', ')} (${spec.module.replace(/^src\//, '')}).</summary>`);
    emit(`    public sealed partial class ${cls.name} : TableRecord`);
    emit('    {');
    // A mutable class (a runtime object the source also makes and changes, as body inputs): plain fields, a public constructor; the keys
    // another file of the partial class declares are read here, not declared again.
    const mutable = spec.mutable?.[cls.name];
    for (const f of fields) if (!(mutable?.declared && f.key in mutable.declared)) emit(`        ${f.attribute} public ${mutable ? '' : 'readonly '}${f.cs} ${f.field}${f.init};`);
    emit();
    if (mutable) {
      emit('        /// <summary>An object made in code (its key list is empty: Has reads it as having none until the code that makes it says otherwise).</summary>');
      emit(`        public ${cls.name}() { }`);
    } else {
      emit('        /// <summary>For the snapshot codec (a record made from a row, its keys set by SetKeysFromRow).</summary>');
      emit(`        private ${cls.name}() { }`);
    }
    emit();
    emit(`        private ${cls.name}(DataNode n, TableLinks links)`);
    emit('        {');
    emit('            var keys = new string[n.Count];');
    emit('            int i = 0;');
    emit('            foreach (var m in n.Members) // js-for-of');
    emit('            {');
    emit('                DataNode v = m.Value;');
    emit('                switch (m.Key)');
    emit('                {');
    for (const f of fields) {
      const after = spec.afterRead?.[`${cls.name}.${f.key}`] ? ` ${spec.afterRead[`${cls.name}.${f.key}`]}` : '';
      emit(`                    case "${f.key}": ${f.field} = ${f.read};${after} break;`);
    }
    emit(`                    default: throw new FormatException(v.Path + ": unknown key (rerun unity/Tools~/${spec.generator})");`);
    emit('                }');
    emit('                keys[i++] = m.Key;');
    emit('            }');
    emit('            SetKeys(links.KeysOf(n, keys, out string[] undefinedKeys), undefinedKeys);');
    emit('        }');
    emit();
    emit('        /// <summary>JS <c>{ ...a, ...b }</c>: every key of b (an undefined one too) over a\'s, in the spread\'s key order. A new object.</summary>');
    emit(`        private ${cls.name}(${cls.name} a, ${cls.name} b)`);
    emit('        {');
    emit('            SetSpreadKeys(a, b);');
    for (const f of fields) {
      emit(`            ${f.field} = b.Has("${f.key}") ? b.${f.field} : a.${f.field};`);
      if (spec.afterRead?.[`${cls.name}.${f.key}`]) emit(`            ${spec.afterRead[`${cls.name}.${f.key}`]}`);
    }
    emit('        }');
    emit();
    emit(`        /// <summary>Reads the object at <paramref name="n"/> (null for null; the object already read where n is a later path of it).</summary>`);
    emit(`        public static ${cls.name} Read(DataNode n, TableLinks links)`);
    emit('        {');
    emit('            if (n.IsNull) return null;');
    emit(`            if (links.TryShared(n, out ${cls.name} shared)) return shared;`);
    emit(`            return links.Made(n, new ${cls.name}(n, links));`);
    emit('        }');
    emit();
    emit(`        /// <summary>JS <c>{ ...a, ...b }</c> (a new object).</summary>`);
    emit(`        public static ${cls.name} JsSpread(${cls.name} a, ${cls.name} b) => new ${cls.name}(a, b);`);
    emit();
    // E1: objects made in code record their keys. A spread with some keys changed (`{ ...inputs, mounted: true }`) and a literal made in code
    // (`{ kind, spec }`), each value boxed as its field's C# type (a double as double, JsValue.Undefined for a key holding undefined).
    emit('        /// <summary>');
    emit('        /// JS <c>{ ...a, key: value, ... }</c>: a\'s keys keep their places and a key a lacks goes last, in the order given (Object.keys of the');
    emit('        /// result). Each value is its field\'s C# type, boxed (JsValue.Undefined: the key holds undefined). A new object.');
    emit('        /// </summary>');
    emit(`        public static ${cls.name} JsWith(${cls.name} a, params (string Key, object Value)[] changes) => new ${cls.name}(a, changes);`);
    emit();
    emit('        /// <summary>A JS object literal made in code, <c>{ key: value, ... }</c>: its keys in the order given (values as JsWith\'s).</summary>');
    emit(`        public static ${cls.name} JsLiteral(params (string Key, object Value)[] entries) => new ${cls.name}(new ${cls.name}(), entries);`);
    emit();
    // A key another file declares has that file's C# type (mutable.declared: { key: type }); undefined is its absent value.
    const csOf = (f) => (mutable?.declared?.[f.key] ?? f.cs);
    const undefinedOf = (f) => (csOf(f) === 'JsValue' ? 'JsValue.Undefined' : csOf(f) === 'double' ? 'double.NaN' : 'default');
    emit(`        private ${cls.name}(${cls.name} a, (string Key, object Value)[] changes)`);
    emit('        {');
    emit('            SetWithKeys(a, changes);');
    for (const f of fields) emit(`            ${f.field} = a.${f.field};`);
    if (fields.length) {
      emit('            for (int i = 0; i < changes.Length; i++)');
      emit('            {');
      emit('                object v = changes[i].Value;');
      emit('                bool u = v is JsValue jv && jv.Kind == JsKind.Undefined;');
      emit('                switch (changes[i].Key)');
      emit('                {');
      for (const f of fields) emit(`                    case "${f.key}": ${f.field} = u ? ${undefinedOf(f)} : (${csOf(f)})v; break;`);
      emit('                }');
      emit('            }');
    }
    for (const f of fields) if (spec.afterRead?.[`${cls.name}.${f.key}`]) emit(`            ${spec.afterRead[`${cls.name}.${f.key}`]}`);
    emit('        }');
    emit();
    emit('        protected override bool IsKey(string key)');
    emit('        {');
    emit('            switch (key)');
    emit('            {');
    for (const f of fields) emit(`                case "${f.key}":`);
    if (fields.length) emit('                    return true;');
    emit('                default: return false;');
    emit('            }');
    emit('        }');
    emit();
    const after = fields.map((f) => spec.afterRead?.[`${cls.name}.${f.key}`]).filter(Boolean);
    if (after.length) {
      emit('        /// <summary>What reading a key sets besides its field, for an object the snapshot codec made from a row.</summary>');
      emit(`        protected internal override void AfterRow() { ${after.join(' ')} }`);
      emit();
    }
    emit('        protected override object Field(string key)');
    emit('        {');
    emit('            switch (key)');
    emit('            {');
    for (const f of fields) emit(`                case "${f.key}": return ${f.cs === 'JsValue' ? `TableRead.Unwrap(${f.field})` : f.field};`);
    emit('                default: return null;');
    emit('            }');
    emit('        }');
    if (mutable) {
      // E3: `delete o.key` on an object the source changes in place (setHelmSlot's `delete outfit.helm`).
      emit();
      emit('        /// <summary>JS <c>delete o.key</c>: the key leaves Object.keys (the others keep their order) and its field takes its absent value.</summary>');
      emit('        public void JsDelete(string key)');
      emit('        {');
      emit('            if (!Has(key)) return;');
      emit('            var keys = new string[Keys.Count - 1];');
      emit('            int undefinedCount = 0;');
      emit('            for (int i = 0, k = 0; i < Keys.Count; i++)');
      emit('            {');
      emit('                if (Keys[i] == key) continue;');
      emit('                keys[k++] = Keys[i];');
      emit('                if (IsUndefined(Keys[i])) undefinedCount++;');
      emit('            }');
      emit('            var undefinedKeys = new string[undefinedCount];');
      emit('            for (int i = 0, k = 0; i < keys.Length; i++) if (IsUndefined(keys[i])) undefinedKeys[k++] = keys[i];');
      if (fields.length) {
        emit('            switch (key)');
        emit('            {');
        for (const f of fields) emit(`                case "${f.key}": ${f.field} = ${undefinedOf(f)}; break;`);
        emit('            }');
      }
      for (const statement of after) emit(`            ${statement}`);
      emit('            SetKeys(keys, undefinedKeys);');
      emit('        }');
    }
    emit('    }');
  }

  // ---- the embedded data: the tables not in Sim/Data, and the links
  const embedded = { version: 1, source: spec.module, tables: Object.fromEntries(order.filter((n) => !(n in dataTables)).map((n) => [n, encode(live[n], n)])), links: { shared, undefined: undefinedKeys } };
  emit();
  emit(`    public sealed partial class ${spec.moduleClass}`);
  emit('    {');
  emit('        /// <summary>The module\'s tables that Sim/Data does not hold, and the links (TableLinks), in the data files\' encoding.</summary>');
  emit(`        private const string Json = @"${JSON.stringify(embedded).replace(/"/g, '""')}";`);
  emit('    }');
  if (kindOfSlot.size) {
    // The census kinds' readers (`kinds`): one per census class, the object's own keys in its order, shared where the tables share it.
    const readers = new Map();
    for (const [slotId, kind] of kindOfSlot) {
      if (!readers.has(kind.cls)) readers.set(kind.cls, { ...kind, paths: [] });
      readers.get(kind.cls).paths.push(slotId);
    }
    emit();
    emit('    /// <summary>The objects of the tables that are census classes (engine-review RULING-6): read into the class the state declares.</summary>');
    emit(`    internal static class ${spec.moduleClass}Kinds`);
    emit('    {');
    let first = true;
    for (const [cls, kind] of readers) {
      if (!first) emit();
      first = false;
      const name = kind.ns === spec.namespace || spec.namespace.startsWith(`${kind.ns}.`) ? cls : `global::${kind.ns}.${cls}`;
      emit(`        /// <summary>${kind.paths.map((p) => p.replace(`${spec.moduleClass}.`, '')).join(', ')} as the census ${cls} (${kind.why}): an unknown key throws${kind.required.length ? `, as does an object lacking ${kind.required.join(', ')}` : ''}.</summary>`);
      emit(`        public static ${name} Read${cls}(DataNode n, TableLinks links)`);
      emit('        {');
      emit(`            if (links.TryShared(n, out ${name} shared)) return shared;`);
      emit(`            var r = new ${name}();`);
      if (kind.logged) emit("            r.JsKeysFrom(); // (its own keys, in the data's order: its key log, JsKeyLog.cs)");
      emit('            foreach (var m in n.Members) // js-for-of');
      emit('            {');
      emit('                DataNode v = m.Value;');
      emit('                switch (m.Key)');
      emit('                {');
      for (const c of kind.cases) emit(`                    case "${c.key}": r.${c.field} = v.Number(); break;`);
      emit(`                    default: throw new FormatException(v.Path + ": unknown key " + m.Key + " (rerun unity/Tools~/${spec.generator})");`);
      emit('                }');
      if (kind.logged) emit('                r.JsSet(m.Key);');
      emit('            }');
      if (kind.required.length) emit(`            if (${kind.required.map((key) => `!n.Has("${key}")`).join(' || ')}) throw new FormatException(n.Path + ": a ${cls} of the tables holds ${kind.required.join(', ')} (numbers the census holds always)");`);
      emit('            return links.Made(n, r);');
      emit('        }');
    }
    emit('    }');
  }
  emit('}');
  writeGenerated(spec.generator, spec.out, `${out.join('\n')}\n`, `${order.length} tables, ${typeDescriptions.length} classes${externalOf.size ? ` (and ${[...externalOf.keys()].filter((name) => classes.has(name)).length} of another generator's)` : ''}, ${shared.length} shared, ${undefinedKeys.length} undefined`);
}

/** Writes a generated file under Core/ in its own line endings (or with --check, exits 1 if the committed one differs, line endings aside). */
export function writeGenerated(generator, relative, content, note) {
  if (!writeGeneratedFile(join(coreDir, relative), content, { generator, label: relative })) process.exit(1);
  console.log(`${generator}: ${relative}: ${note}${CHECK ? ' (check: up to date)' : ''}`);
}
