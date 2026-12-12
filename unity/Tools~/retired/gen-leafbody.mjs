// Generates the typed tables of the leaf body modules (slice C4a): node unity/Tools~/gen-leafbody.mjs
// -> unity/Assets/Hacs/Sim/Core/Body/LeafTables.g.cs
// Nothing is typed by hand: every table is read from the live JS module (its shape: every key, its type, JS key order; its values) and written as an
// immutable C# class (readonly members, one constructor) with `Source()`, the module's own values as literals. The tables that tools/exportdata.js
// exports (MAIMING) are generated with `Read(DataNode)` instead and are loaded from Sim/Data/maiming.json; ARMOR_KINDS (a table of mixed shapes) is
// not generated at all: it is read as a DataNode tree (Armour/ArmourKinds.cs).
// Refuses what it cannot represent: a key that is not an identifier, a function, a null, an array of mixed things, an object array of unlike objects.

import { join } from 'node:path';
import { CHECK, writeGeneratedFile } from '../genfile.mjs';
import { load, root } from '../golden/run.mjs';

const aging = await load('src/aging.js');
const physiology = await load('src/physiology.js');
const maiming = await load('src/maiming.js');
const coverage = await load('src/coverage.js');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', 'Body', 'LeafTables.g.cs');

// [export name, class name, value, module, read from the data file?]
const ROOTS = [
  ['AGEING', 'AgeingTable', aging.AGEING, 'src/aging.js', false],
  ['GREYING', 'GreyingTable', aging.GREYING, 'src/aging.js', false],
  ['PHYSIOLOGY', 'PhysiologyTable', physiology.PHYSIOLOGY, 'src/physiology.js', false],
  ['STATS', 'StatsTable', physiology.STATS, 'src/physiology.js', false],
  ['MAIMING', 'MaimingTable', maiming.MAIMING, 'src/maiming.js', true],
  ['ARMOUR_COVER', 'ArmourCoverTable', coverage.ARMOUR_COVER, 'src/coverage.js', false],
  ['EDGE_TURNS', 'EdgeTurnsTable', coverage.EDGE_TURNS, 'src/coverage.js', false],
  ['COVERED_STUFF', 'CoveredStuffTable', coverage.COVERED_STUFF, 'src/coverage.js', false],
];
const PROFILES = physiology.REFERENCE_PROFILES;
const CUTS = { ArmCuts: [...maiming.ARM_CUTS], LegCuts: [...maiming.LEG_CUTS] };

const RESERVED = new Set(['Keys', 'Num', 'Str', 'Bool', 'Arr', 'Arr2', 'StrArr', 'Obj', 'Objs', 'NumOrNaN', 'Read', 'Source', 'ToString', 'Equals', 'GetType', 'GetHashCode', 'MemberwiseClone', 'Finalize']);
const ident = (key) => {
  if (/^[A-Za-z][A-Za-z0-9]*$/.test(key)) return key[0].toUpperCase() + key.slice(1);
  throw new Error(`key ${key} cannot be a C# identifier by the generator's rules`);
};
const number = (x) => {
  if (Number.isNaN(x)) return 'double.NaN';
  if (x === Infinity) return 'double.PositiveInfinity';
  if (x === -Infinity) return 'double.NegativeInfinity';
  if (Object.is(x, -0)) return '-0.0';
  const text = String(x);
  return /^-?\d+$/.test(text) ? `${text}.0` : text;
};
const str = (s) => JSON.stringify(s);

const isNumbers = (v) => Array.isArray(v) && v.every((x) => typeof x === 'number');
const isPlain = (v) => v !== null && typeof v === 'object' && !Array.isArray(v) && Object.getPrototypeOf(v) === Object.prototype;

function kindOf(v, path) {
  if (typeof v === 'number') return 'num';
  if (typeof v === 'string') return 'str';
  if (typeof v === 'boolean') return 'bool';
  if (Array.isArray(v)) {
    if (v.length && v.every((x) => typeof x === 'string')) return 'strarr';
    if (isNumbers(v)) return 'arr';
    if (v.length && v.every(isNumbers)) return 'arr2';
    if (v.length && v.every(isPlain)) return 'objs';
    throw new Error(`${path}: an array that is not numbers, strings, number arrays or objects`);
  }
  if (isPlain(v)) return 'obj';
  throw new Error(`${path}: ${typeof v} is not representable`);
}

const classes = []; // the lines of each class
const shapes = new Map(); // class name -> its fields
const names = new Set();

/** Describes an object (or the like objects of an array): its fields in key order, and the class that holds it. */
function describe(name, v, path, read) {
  if (names.has(name)) throw new Error(`class name ${name} twice`);
  names.add(name);
  const fields = [];
  const ids = new Set();
  for (const key of Object.keys(v)) {
    const id = ident(key);
    if (RESERVED.has(id) || ids.has(id)) throw new Error(`${path}.${key}: member name ${id} is taken`);
    ids.add(id);
    const kind = kindOf(v[key], `${path}.${key}`);
    const field = { key, id, kind, type: { num: 'double', str: 'string', bool: 'bool', arr: 'double[]', arr2: 'double[][]', strarr: 'string[]' }[kind] };
    if (kind === 'obj') {
      field.child = name + id;
      field.type = field.child;
      describe(field.child, v[key], `${path}.${key}`, read);
    } else if (kind === 'objs') {
      field.child = name + id + 'Item';
      field.type = `${field.child}[]`;
      const shapes = new Set(v[key].map((o) => JSON.stringify(Object.keys(o).map((k) => [k, kindOf(o[k], `${path}.${key}.${k}`)]))));
      if (shapes.size !== 1) throw new Error(`${path}.${key}: objects of unlike shapes`);
      describe(field.child, v[key][0], `${path}.${key}[]`, read);
    }
    fields.push(field);
  }
  const param = (f) => `a${f.id}`;
  const L = [];
  L.push(`    /// <summary>${path} of the source (immutable).</summary>`);
  L.push(`    public sealed class ${name} : TableObject`);
  L.push('    {');
  for (const f of fields) L.push(`        public readonly ${f.type} ${f.id};`);
  L.push('');
  L.push(`        public ${name}(${fields.map((f) => `${f.type} ${param(f)}`).join(', ')})`);
  L.push('        {');
  for (const f of fields) L.push(`            ${f.id} = ${param(f)};`);
  L.push('        }');
  if (read) {
    L.push('');
    L.push(`        public static ${name} Read(DataNode n)`);
    L.push('        {');
    L.push(`            if (n.Count != ${fields.length}) throw new FormatException(n.Path + " has " + n.Count + " keys, expected ${fields.length}");`);
    for (const f of fields) {
      const k = str(f.key);
      const expr = {
        num: `n[${k}].Number()`, str: `n[${k}].Text()`, bool: `n[${k}].Bool()`, arr: `TableReading.Numbers(n[${k}])`, arr2: `TableReading.NumberRows(n[${k}])`, strarr: `TableReading.Texts(n[${k}])`,
        obj: `${f.child}.Read(n[${k}])`, objs: `TableReading.Items(n[${k}], ${f.child}.Read)`,
      }[f.kind];
      L.push(`            ${f.type} ${param(f)} = ${expr};`);
    }
    L.push(`            return new ${name}(${fields.map(param).join(', ')});`);
    L.push('        }');
  }
  L.push('');
  L.push(`        public override string[] Keys() => new[] { ${fields.map((f) => str(f.key)).join(', ')} };`);
  for (const [method, kind, type] of [['Num', 'num', 'double?'], ['Str', 'str', 'string'], ['Bool', 'bool', 'bool?'], ['Arr', 'arr', 'double[]'], ['Arr2', 'arr2', 'double[][]'], ['StrArr', 'strarr', 'string[]'], ['Obj', 'obj', 'TableObject'], ['Objs', 'objs', 'TableObject[]']]) {
    const mine = fields.filter((f) => f.kind === kind);
    L.push('');
    if (mine.length === 0) { L.push(`        public override ${type} ${method}(string key) => null;`); continue; }
    L.push(`        public override ${type} ${method}(string key)`);
    L.push('        {');
    L.push('            switch (key)');
    L.push('            {');
    for (const f of mine) L.push(`                case ${str(f.key)}: return ${kind === 'objs' ? `(TableObject[])${f.id}` : f.id};`);
    L.push('                default: return null;');
    L.push('            }');
    L.push('        }');
  }
  L.push('    }');
  classes.push(L);
  shapes.set(name, fields);
  return fields;
}

/** The C# expression that builds `v` as the class `name`, with every value a literal. */
function literal(name, v, fields) {
  const parts = fields.map((f) => {
    const x = v[f.key];
    const sub = {
      num: () => number(x), str: () => str(x), bool: () => String(x),
      arr: () => `new double[] { ${x.map(number).join(', ')} }`,
      arr2: () => `new double[][] { ${x.map((row) => `new double[] { ${row.map(number).join(', ')} }`).join(', ')} }`,
      strarr: () => `new string[] { ${x.map(str).join(', ')} }`,
      obj: () => literal(f.child, x, shapes.get(f.child)),
      objs: () => `new ${f.child}[] { ${x.map((o) => literal(f.child, o, shapes.get(f.child))).join(', ')} }`,
    }[f.kind];
    return `a${f.id}: ${sub()}`;
  });
  return `new ${name}(${parts.join(', ')})`;
}

const rootFields = new Map();
for (const [, name, value, , read] of ROOTS) rootFields.set(name, describe(name, value, name, read));
const profileFields = describe('ReferenceProfile', PROFILES[0], 'REFERENCE_PROFILES[]', false);
if (!PROFILES.every((p) => JSON.stringify(Object.keys(p)) === JSON.stringify(Object.keys(PROFILES[0])))) throw new Error('REFERENCE_PROFILES of unlike shapes');

const sources = [];
for (const [exportName, name, value, , read] of ROOTS) {
  if (read) continue;
  sources.push(`        /// <summary>${exportName} of the module as written (it is not in the data export).</summary>`, `        public static ${name} ${ident(exportName.toLowerCase().replace(/_(.)/g, (m, c) => c.toUpperCase()))}Source() =>`, `            ${literal(name, value, rootFields.get(name))};`, '');
}
sources.push('        /// <summary>REFERENCE_PROFILES of physiology.js as written.</summary>', '        public static ReferenceProfile[] ReferenceProfilesSource() => new ReferenceProfile[]', '        {', ...PROFILES.map((p) => `            ${literal('ReferenceProfile', p, profileFields)},`), '        };', '');
sources.push('        /// <summary>ARM_CUTS of maiming.js: the joints an arm comes off at, in Set order.</summary>', `        public static string[] ArmCuts() => new string[] { ${CUTS.ArmCuts.map(str).join(', ')} };`, '', '        /// <summary>LEG_CUTS of maiming.js, in Set order.</summary>', `        public static string[] LegCuts() => new string[] { ${CUTS.LegCuts.map(str).join(', ')} };`);

const text = [
  '// <auto-generated>',
  '// Generated by unity/Tools~/gen-leafbody.mjs from src/aging.js, src/physiology.js, src/maiming.js and src/coverage.js (frozen source commit): do not edit; rerun the script.',
  '// MAIMING\'s values are read from Sim/Data/maiming.json at load (Read); every other table is the source\'s own values as literals (LeafSources.*Source), not being in the data export.',
  '// </auto-generated>',
  'using System;',
  'using System.Collections.Generic;',
  'using Hacs.Sim.Foundation;',
  '',
  'namespace Hacs.Sim.Body',
  '{',
  classes.map((lines) => lines.join('\n')).join('\n\n'),
  '',
  '    /// <summary>The source\'s own values of the tables that are not in the data export, as literals.</summary>',
  '    public static class LeafSources',
  '    {',
  sources.join('\n'),
  '    }',
  '',
  '    /// <summary>Readers of the data nodes the generated classes share.</summary>',
  '    internal static class TableReading',
  '    {',
  '        public static double[] Numbers(DataNode n)',
  '        {',
  '            var a = new double[n.Count];',
  '            for (int i = 0; i < a.Length; i++) a[i] = n[i].Number();',
  '            return a;',
  '        }',
  '',
  '        public static double[][] NumberRows(DataNode n)',
  '        {',
  '            var a = new double[n.Count][];',
  '            for (int i = 0; i < a.Length; i++) a[i] = Numbers(n[i]);',
  '            return a;',
  '        }',
  '',
  '        public static string[] Texts(DataNode n)',
  '        {',
  '            var a = new string[n.Count];',
  '            for (int i = 0; i < a.Length; i++) a[i] = n[i].Text();',
  '            return a;',
  '        }',
  '',
  '        public static T[] Items<T>(DataNode n, Func<DataNode, T> read)',
  '        {',
  '            var a = new T[n.Count];',
  '            for (int i = 0; i < a.Length; i++) a[i] = read(n[i]);',
  '            return a;',
  '        }',
  '    }',
  '}',
  '',
].join('\n');
// The file's own line endings; --check writes nothing and exits 1 when the committed file differs (genfile.mjs, E1).
if (!writeGeneratedFile(out, text, { generator: 'gen-leafbody.mjs', label: 'Body/LeafTables.g.cs' })) process.exit(1);
console.log(`gen-leafbody.mjs: Body/LeafTables.g.cs: ${classes.length} classes${CHECK ? ' (check: up to date)' : ''}`);
