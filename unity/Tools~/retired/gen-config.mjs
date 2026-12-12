// Generates the typed config classes (slice C1) from src/physics/config.js: node unity/Tools~/gen-config.mjs
// -> unity/Assets/Hacs/Sim/Core/Physics/ConfigTypes.g.cs
// Nothing is typed by hand: the shape of WORLD (every key, its type, JS key order) is read from the live module, the values of WORLD come at
// run time from Sim/Data/physics-config.json (tools/exportdata.js), and SPACING (not in the data export) is written here as the module's own values.
// Derived values: the two `Math.PI / n` of config.js are found in the source text (any other `Math.` in code stops the script) and generated as code that computes them.
// Refuses what it cannot represent: a key that is not an identifier or an index, a function, a null, an array of anything but numbers.
// KINDS (engine-review RULING-6): a node the source holds by reference where the state's census class is another (world.climate is
// WORLD.heat.climates[place] itself), or spreads into an object of that class, is read into the census class (gen-shape's, Engine/*.Fields.g.cs)
// instead of a Cfg class of its own: the Tables then hold the very object the field declares. Its Read, Clone and Scale lines are written
// from the node's own keys; it is reached by ConfigObject.Held (Obj gives null for it: it is not a ConfigObject); the C# compiler and the
// check below (each key a number field of the census class) are the subset check.

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { CHECK, writeGeneratedFile } from '../genfile.mjs';
import { load, root } from '../golden/run.mjs';
import { readOwnedClasses } from '../owned.mjs';

const { WORLD, SPACING } = await load('src/physics/config.js');
const coreDir = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core');
const out = join(coreDir, 'Physics', 'ConfigTypes.g.cs');

// ---- kinds: config path ('*' any key) -> the census class that is the JS kind's one class, and why the source holds it there (RULING-6 R6.2)
const KINDS = [
  { path: 'WORLD.heat.climates.*', cls: 'Climate', why: 'src/physics.js:2457 createWorld `climate: climateOf(climate ?? place)`, src/physics/heat.js:24-27 climateOf: `climates[place] ?? climates.temperate` itself' },
  { path: 'WORLD.walk.stance', cls: 'Stance', why: 'src/physics.js:3358 updateIntent `intent.stance = ... walking ? WORLD.walk.stance : ...` itself, and blendStance\'s `from` there and at :3369' },
  { path: 'WORLD.runMode.stance', cls: 'Stance', why: 'src/physics.js:3358 blendStance(from, WORLD.runMode.stance, runPose) and :3369 `{ ...WORLD.runMode.stance, width: gait.width }`: a Stance, or its spread' },
];
// The census files that declare the kinds' classes (gen-shape.mjs's output: read only).
const CENSUS_FILES = ['Engine/World.Fields.g.cs', 'Engine/Fighter.Fields.g.cs'];
const census = readOwnedClasses(coreDir, CENSUS_FILES);
// The classes whose objects carry their JS key log (Engine/JsKeyLog.cs, E4b; RULING-6 R6.3): a kind node of one logs its own keys, in its order.
const LOGGED = new Set([...readFileSync(join(coreDir, 'Engine', 'JsKeyLog.cs'), 'utf8').matchAll(/public sealed partial class (\w+) : IJsKeyLogged\b/g)].map((m) => m[1]));
const keysFrom = (target, f) => (LOGGED.has(f.type) ? [`${target}.JsKeysFrom(${f.leaves.map((l) => JSON.stringify(l.key)).join(', ')});`] : []);
const kindAt = (path) => {
  const steps = path.split('.');
  return KINDS.find((kind) => {
    const pattern = kind.path.split('.');
    return pattern.length === steps.length && pattern.every((step, i) => step === '*' || step === steps[i]);
  });
};
const usedKinds = new Set();

// ---- derived values: `key: Math.PI / n` in code
const derived = new Map(); // key -> n
const source = readFileSync(join(root, 'src', 'physics', 'config.js'), 'utf8').replace(/\r\n/g, '\n').split('\n');
for (const line of source) {
  const code = line.split('//')[0];
  if (!code.includes('Math.')) continue;
  const match = /(\w+):\s*Math\.PI\s*\/\s*(\d+)\s*,/.exec(code);
  if (!match || code.replace(match[0], '').includes('Math.')) throw new Error(`config.js has computed code the generator does not know: ${line.trim()}`);
  if (derived.has(match[1])) throw new Error(`two derived values named ${match[1]}`);
  derived.set(match[1], Number(match[2]));
}

const RESERVED = new Set(['Keys', 'Num', 'Arr', 'Str', 'Obj', 'Held', 'Clone', 'Read', 'Scale', 'Source', 'ToString', 'Equals', 'GetType', 'GetHashCode', 'MemberwiseClone', 'Finalize']);
const ident = (key) => {
  if (/^[A-Za-z][A-Za-z0-9]*$/.test(key)) return key[0].toUpperCase() + key.slice(1);
  if (/^\d+$/.test(key)) return `K${key}`;
  throw new Error(`key ${key} cannot be a C# identifier by the generator's rules`);
};
const literal = (x) => {
  if (!Number.isFinite(x) || Object.is(x, -0)) throw new Error(`cannot write ${x} as a literal`);
  const text = String(x);
  return /^-?\d+$/.test(text) ? `${text}.0` : text;
};

const classes = []; // { name, lines }
const names = new Set();
const usedDerived = new Set();

/** A kind node's own keys in its order, each a number field of the census class (else the generator stops): [{ key, field, derived }]. */
function kindLeaves(kind, value, path) {
  const cls = census.get(kind.cls);
  if (!cls) throw new Error(`${path}: KINDS names ${kind.cls}, which ${CENSUS_FILES.join(' and ')} do not declare`);
  return Object.keys(value).map((key) => {
    const field = cls.keys.get(key);
    if (!field) throw new Error(`${path}.${key}: the census ${kind.cls} has no such key (RULING-6: the kind's one class holds every key of the kind; its census must see it)`);
    if (typeof value[key] !== 'number') throw new Error(`${path}.${key}: a ${typeof value[key]}; the generator reads only numbers into a census class`);
    if (field.type !== 'double' && field.type !== 'double?') throw new Error(`${path}.${key}: a number, where the census ${kind.cls}.${field.field} is ${field.type}`);
    const n = derived.get(key);
    const isDerived = n !== undefined && value[key] === Math.PI / n;
    if (isDerived) usedDerived.add(key);
    return { key, field: field.field, derived: isDerived ? n : null };
  });
}

function describe(name, value, path) {
  if (names.has(name)) throw new Error(`class name ${name} twice`);
  names.add(name);
  const keys = Object.keys(value);
  const fields = []; // { key, id, kind, type }
  const ids = new Set();
  for (const key of keys) {
    const id = ident(key);
    if (RESERVED.has(id) || ids.has(id)) throw new Error(`${path}.${key}: member name ${id} is taken`);
    ids.add(id);
    const v = value[key];
    if (typeof v === 'number') fields.push({ key, id, kind: 'num', type: 'double' });
    else if (typeof v === 'string') fields.push({ key, id, kind: 'str', type: 'string' });
    else if (Array.isArray(v)) {
      if (!v.every((x) => typeof x === 'number')) throw new Error(`${path}.${key}: an array that is not all numbers`);
      fields.push({ key, id, kind: 'arr', type: 'double[]' });
    } else if (v !== null && typeof v === 'object' && Object.getPrototypeOf(v) === Object.prototype) {
      const kind = kindAt(`${path}.${key}`);
      if (kind) {
        // (A node of a census kind: no Cfg class; the census class, built from this node's own keys.)
        fields.push({ key, id, kind: 'kind', type: kind.cls, leaves: kindLeaves(kind, v, `${path}.${key}`) });
        usedKinds.add(kind);
        continue;
      }
      const child = name + id;
      describe(child, v, `${path}.${key}`);
      fields.push({ key, id, kind: 'obj', type: child });
    } else throw new Error(`${path}.${key}: ${typeof v} is not representable`);
  }
  const L = [];
  L.push(`    /// <summary>${path} of src/physics/config.js.</summary>`);
  L.push(`    public sealed class ${name} : ConfigObject`);
  L.push('    {');
  for (const f of fields) L.push(`        public ${f.type} ${f.id};`);
  L.push('');
  L.push(`        public static ${name} Read(DataNode n)`);
  L.push('        {');
  L.push(`            if (n.Count != ${fields.length}) throw new FormatException(n.Path + " has " + n.Count + " keys, expected ${fields.length}");`);
  L.push(`            var r = new ${name}();`);
  for (const f of fields) {
    const k = JSON.stringify(f.key);
    if (f.kind === 'num' && derived.has(f.key) && value[f.key] === Math.PI / derived.get(f.key)) {
      usedDerived.add(f.key);
      L.push(`            r.${f.id} = Math.PI / ${derived.get(f.key)};`);
    } else if (f.kind === 'num') L.push(`            r.${f.id} = n[${k}].Number();`);
    else if (f.kind === 'str') L.push(`            r.${f.id} = n[${k}].Text();`);
    else if (f.kind === 'arr') L.push(`            r.${f.id} = ReadNumbers(n[${k}]);`);
    else if (f.kind === 'kind') {
      L.push('            {');
      L.push(`                DataNode k = n[${k}];`);
      L.push(`                if (k.Count != ${f.leaves.length}) throw new FormatException(k.Path + " has " + k.Count + " keys, expected ${f.leaves.length}");`);
      L.push(`                r.${f.id} = new ${f.type} { ${f.leaves.map((l) => `${l.field} = ${l.derived ? `Math.PI / ${l.derived}` : `k[${JSON.stringify(l.key)}].Number()`}`).join(', ')} };`);
      for (const line of keysFrom(`r.${f.id}`, f)) L.push(`                ${line}`);
      L.push('            }');
    } else L.push(`            r.${f.id} = ${f.type}.Read(n[${k}]);`);
  }
  L.push('            return r;');
  L.push('        }');
  L.push('');
  L.push(`        public ${name} Clone()`);
  L.push('        {');
  L.push(`            var c = (${name})MemberwiseClone();`);
  for (const f of fields) {
    if (f.kind === 'arr') L.push(`            c.${f.id} = (double[])${f.id}.Clone();`);
    else if (f.kind === 'obj') L.push(`            c.${f.id} = ${f.id}.Clone();`);
    else if (f.kind === 'kind') {
      L.push(`            c.${f.id} = new ${f.type} { ${f.leaves.map((l) => `${l.field} = ${f.id}.${l.field}`).join(', ')} };`);
      for (const line of keysFrom(`c.${f.id}`, f)) L.push(`            ${line}`);
    }
  }
  L.push('            return c;');
  L.push('        }');
  L.push('');
  L.push(`        public override string[] Keys() => new[] { ${keys.map((k) => JSON.stringify(k)).join(', ')} };`);
  for (const [method, kind, type, fallback] of [['Num', 'num', 'double?', 'null'], ['Arr', 'arr', 'double[]', 'null'], ['Str', 'str', 'string', 'null'], ['Obj', 'obj', 'ConfigObject', 'null']]) {
    const mine = fields.filter((f) => f.kind === kind);
    L.push('');
    if (mine.length === 0) { L.push(`        public override ${type} ${method}(string key) => ${fallback};`); continue; }
    L.push(`        public override ${type} ${method}(string key)`);
    L.push('        {');
    L.push('            switch (key)');
    L.push('            {');
    for (const f of mine) L.push(`                case ${JSON.stringify(f.key)}: return ${f.id};`);
    L.push(`                default: return ${fallback};`);
    L.push('            }');
    L.push('        }');
  }
  const kinds = fields.filter((f) => f.kind === 'kind');
  if (kinds.length > 0) {
    L.push('');
    L.push('        public override object Held(string key)');
    L.push('        {');
    L.push('            switch (key)');
    L.push('            {');
    for (const f of kinds) L.push(`                case ${JSON.stringify(f.key)}: return ${f.id};`);
    L.push('                default: return base.Held(key);');
    L.push('            }');
    L.push('        }');
  }
  L.push('');
  L.push('        public override void Scale(string[] path, int at, double k)');
  L.push('        {');
  L.push('            switch (path[at])');
  L.push('            {');
  for (const f of fields) {
    L.push(`                case ${JSON.stringify(f.key)}:`);
    if (f.kind === 'num') L.push(`                    if (at + 1 != path.Length) break;`, `                    ${f.id} *= k;`, '                    return;');
    else if (f.kind === 'arr') L.push(`                    ScaleElement(${f.id}, path, at, k);`, '                    return;');
    else if (f.kind === 'obj') L.push(`                    if (at + 1 == path.Length) break;`, `                    ${f.id}.Scale(path, at + 1, k);`, '                    return;');
    else if (f.kind === 'kind') {
      L.push('                    if (at + 2 != path.Length) break;', '                    switch (path[at + 1])', '                    {');
      for (const l of f.leaves) L.push(`                        case ${JSON.stringify(l.key)}: ${f.id}.${l.field} *= k; return;`);
      L.push('                    }', '                    break;');
    } else L.push('                    break;');
  }
  L.push('            }');
  L.push('            throw new ArgumentException(string.Join(".", path) + " is not a number of the table");');
  L.push('        }');
  L.push('    }');
  classes.push(L);
}

describe('CfgWorld', WORLD, 'WORLD');
describe('CfgSpacing', SPACING, 'SPACING');
for (const key of derived.keys()) if (!usedDerived.has(key)) throw new Error(`derived value ${key} not matched to a leaf equal to Math.PI / n`);
for (const kind of KINDS) if (!usedKinds.has(kind)) throw new Error(`KINDS: ${kind.path} matched no node of config.js (remove it, or fix the path)`);

// SPACING is not in the data export: its source values, generated as literals.
const spacingKeys = Object.keys(SPACING);
if (!spacingKeys.every((key) => typeof SPACING[key] === 'number')) throw new Error('SPACING is not flat numbers');
const spacing = [
  '        /// <summary>SPACING of src/physics/config.js, as the module wrote it (it is not in the data export).</summary>',
  '        public static CfgSpacing Source() => new CfgSpacing',
  '        {',
  ...spacingKeys.map((key) => `            ${ident(key)} = ${literal(SPACING[key])},`),
  '        };',
  '',
];
const spacingClass = classes.pop();
spacingClass.splice(spacingClass.findIndex((line) => line.includes('public static CfgSpacing Read')), 0, ...spacing);

const text = [
  '// <auto-generated>',
  '// Generated by unity/Tools~/gen-config.mjs from src/physics/config.js (frozen source commit): do not edit; rerun the script.',
  '// WORLD\'s values are read from Sim/Data/physics-config.json at load; SPACING\'s are the source\'s, written below; `Math.PI / n` is computed.',
  `// A node of a census kind (${KINDS.map((kind) => `${kind.path} -> ${kind.cls}`).join(', ')}) is read into that census class (engine-review RULING-6).`,
  '// </auto-generated>',
  'using System;',
  'using Hacs.Sim.Engine;',
  'using Hacs.Sim.Foundation;',
  '',
  'namespace Hacs.Sim.Physics',
  '{',
  [...classes, spacingClass].map((lines) => lines.join('\n')).join('\n\n'),
  '}',
  '',
].join('\n');
// The file's own line endings; --check writes nothing and exits 1 when the committed file differs (genfile.mjs, E1).
if (!writeGeneratedFile(out, text, { generator: 'gen-config.mjs', label: 'Physics/ConfigTypes.g.cs' })) process.exit(1);
console.log(`gen-config.mjs: Physics/ConfigTypes.g.cs: ${classes.length + 1} classes${CHECK ? ' (check: up to date)' : ''}`);
