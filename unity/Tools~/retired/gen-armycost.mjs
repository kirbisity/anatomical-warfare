// The prices a man's kit level is read from (slice C9m): node unity/Tools~/gen-armycost.mjs [--check]
//   -> unity/Assets/Hacs/Sim/Core/Content/Cost/ArmyCostTables.g.cs
// physics.js createWorld picks each side's general by sidegeneral.js defaultGeneralIndex, which reads armycost.js kitLevel (manCost's `kit`).
// The prices are HACS's content (Hacs.Content; the engine takes the measure as WorldOptions.KitLevel), ported in Content/Cost/ArmyCost.cs over
// these tables:
//   - armycost.js's exported tables (ARMY_COST, ERA_PRICES, KIT_LEVEL_SLACK), read from the LIVE module;
//   - its module-private tables (METAL_GRADE, CLOTH_CUT, BREED_WORTH, KIT_ERA, STATUS, MACHINE_KITS), evaluated from the module's own text
//     (each a literal that names nothing: evaluated alone, as run.mjs privateFunction compiles a function);
//   - what eraOf reads of factions.js (pricesOfPeople, polityKey): each POLITIES entry's `prices` and FACTION_ALIASES, from the live module.
// Nothing is typed by hand. Refuses what it cannot represent: an export or a top-level binding of armycost.js that is neither a function nor
// a table listed below (a new one must be placed), a value of another kind than its table's (a number, a string, a map of either), a key a
// record has in one entry that is not a number. `--check`: writes nothing, exits 1 if the committed file differs. A rerun is byte-identical.
// Node 22.

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { CHECK, writeGeneratedFile } from '../genfile.mjs';
import { load, root } from '../golden/run.mjs';

const MODULE = 'src/armycost.js';
const cost = await load(MODULE);
const { POLITIES, FACTION_ALIASES } = await load('src/factions.js');
const out = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', 'Content', 'Cost', 'ArmyCostTables.g.cs');

// ---- armycost.js's tables: each named, with its kind ----------------------------------------------------------------------------------------
// kind: 'number'; 'record' (an object of numbers: a class of its own); 'numbers' and 'strings' (a map of numbers, of strings); 'records' (a map
// of records of numbers, `maps` naming the keys that are themselves maps of numbers).
const TABLES = [
  { name: 'ARMY_COST', exported: true, kind: 'record', cls: 'ArmyCostTable', field: 'ArmyCost' },
  { name: 'METAL_GRADE', exported: false, kind: 'numbers', field: 'MetalGrade' },
  { name: 'CLOTH_CUT', exported: false, kind: 'number', field: 'ClothCut' },
  { name: 'BREED_WORTH', exported: false, kind: 'numbers', field: 'BreedWorth' },
  { name: 'ERA_PRICES', exported: true, kind: 'records', cls: 'EraPricesEntry', maps: ['weapons'], field: 'EraPrices' },
  { name: 'KIT_ERA', exported: false, kind: 'strings', field: 'KitEra' },
  { name: 'STATUS', exported: false, kind: 'numbers', field: 'Status' },
  { name: 'MACHINE_KITS', exported: false, kind: 'numbers', field: 'MachineKits' },
  { name: 'KIT_LEVEL_SLACK', exported: true, kind: 'number', field: 'KitLevelSlack' },
];

const text = readFileSync(join(root, MODULE), 'utf8').replace(/\r\n/g, '\n');

/** Every top-level `const`/`let`/`var` of the module's text, exported or not, with its initializer's text (to the `;` at depth 0). */
function topLevelBindings(source) {
  const found = [];
  const head = /^(export\s+)?(const|let|var)\s+([A-Za-z_$][\w$]*)\s*=\s*/gm;
  let match;
  while ((match = head.exec(source)) !== null) {
    let at = head.lastIndex;
    let depth = 0;
    const start = at;
    for (; at < source.length; at++) {
      const c = source[at];
      if (c === '/' && source[at + 1] === '/') { at = source.indexOf('\n', at); if (at < 0) at = source.length; continue; }
      if (c === '/' && source[at + 1] === '*') { at = source.indexOf('*/', at + 2) + 1; continue; }
      if (c === '\'' || c === '"' || c === '`') {
        for (at++; at < source.length && source[at] !== c; at++) if (source[at] === '\\') at++;
        continue;
      }
      if (c === '{' || c === '[' || c === '(') depth++;
      else if (c === '}' || c === ']' || c === ')') depth--;
      else if (c === ';' && depth === 0) break;
    }
    found.push({ name: match[3], exported: Boolean(match[1]), init: source.slice(start, at) });
    head.lastIndex = at;
  }
  return found;
}

const bindings = topLevelBindings(text);
const isFunctionText = (init) => /^(\([^)]*\)|[A-Za-z_$][\w$]*)\s*=>/.test(init) || /^function\b/.test(init);
for (const binding of bindings) {
  if (isFunctionText(binding.init)) continue;
  const table = TABLES.find((each) => each.name === binding.name);
  if (!table) throw new Error(`gen-armycost: ${MODULE} binds ${binding.name}, which TABLES does not place: add it (its kind and field) or say why it is skipped`);
  if (table.exported !== binding.exported) throw new Error(`gen-armycost: ${binding.name} is ${binding.exported ? '' : 'not '}exported, TABLES says otherwise`);
}
for (const name of Object.keys(cost)) {
  if (typeof cost[name] === 'function') continue;
  if (!TABLES.some((each) => each.name === name && each.exported)) throw new Error(`gen-armycost: ${MODULE} exports ${name}, which TABLES does not hold`);
}

/** A table's value: the live export, or the module's own literal evaluated alone. */
function valueOf(table) {
  if (table.exported) return cost[table.name];
  const binding = bindings.find((each) => each.name === table.name);
  if (!binding) throw new Error(`gen-armycost: ${MODULE} has no top-level ${table.name}`);
  return new Function(`"use strict";\nreturn (${binding.init});`)();
}

// ---- C# text --------------------------------------------------------------------------------------------------------------------------------
const finite = (x, where) => {
  if (typeof x !== 'number' || !Number.isFinite(x) || Object.is(x, -0)) throw new Error(`gen-armycost: ${where} is ${String(x)}, not a finite number`);
  return x;
};
const lit = (x, where) => {
  const t = String(finite(x, where));
  return /^-?\d+$/.test(t) ? `${t}.0` : t;
};
const str = (s, where) => {
  if (typeof s !== 'string') throw new Error(`gen-armycost: ${where} is ${String(s)}, not a string`);
  return JSON.stringify(s);
};
const pascal = (key) => key[0].toUpperCase() + key.slice(1);
const plain = (v, where) => {
  if (v === null || typeof v !== 'object' || Array.isArray(v) || Object.getPrototypeOf(v) !== Object.prototype) throw new Error(`gen-armycost: ${where} is not a plain object`);
  return v;
};
const numbers = (m, where) => `Numbers(${Object.keys(plain(m, where)).map((key) => `(${str(key, where)}, ${lit(m[key], `${where}.${key}`)})`).join(', ')})`;
const strings = (m, where) => `Strings(${Object.keys(plain(m, where)).map((key) => `(${str(key, where)}, ${m[key] === null ? 'null' : str(m[key], `${where}.${key}`)})`).join(', ')})`;

const classes = [];
const fields = [];
const assigns = [];

for (const table of TABLES) {
  const value = valueOf(table);
  const where = `armycost.js ${table.name}`;
  const doc = `        /// <summary>${where}${table.exported ? '' : ' (not exported: from the module\'s text)'}.</summary>`;
  if (table.kind === 'number') {
    fields.push(doc, `        public readonly double ${table.field};`);
    assigns.push(`            ${table.field} = ${lit(value, where)};`);
  } else if (table.kind === 'numbers') {
    fields.push(doc, `        public readonly OrderedMap<string, double> ${table.field};`);
    assigns.push(`            ${table.field} = ${numbers(value, where)};`);
  } else if (table.kind === 'strings') {
    fields.push(doc, `        public readonly OrderedMap<string, string> ${table.field};`);
    assigns.push(`            ${table.field} = ${strings(value, where)};`);
  } else if (table.kind === 'record') {
    const keys = Object.keys(plain(value, where));
    classes.push(recordClass(table.cls, where, keys.map((key) => ({ key, type: 'double' }))));
    fields.push(doc, `        public readonly ${table.cls} ${table.field};`);
    assigns.push(`            ${table.field} = new ${table.cls}(${keys.map((key) => lit(value[key], `${where}.${key}`)).join(', ')});`);
  } else if (table.kind === 'records') {
    const entries = Object.keys(plain(value, where));
    // The record's keys: the union over the entries, in first-met order; a key every entry holds is a number (`double`), one some lack `double?`.
    const keys = [];
    for (const entry of entries) for (const key of Object.keys(plain(value[entry], `${where}.${entry}`))) if (!keys.includes(key)) keys.push(key);
    const members = keys.map((key) => {
      const map = (table.maps ?? []).includes(key);
      const everywhere = entries.every((entry) => key in value[entry]);
      return { key, type: map ? 'OrderedMap<string, double>' : everywhere ? 'double' : 'double?' };
    });
    classes.push(recordClass(table.cls, `${where}.*`, members));
    fields.push(doc, `        public readonly OrderedMap<string, ${table.cls}> ${table.field};`);
    const made = entries.map((entry) => {
      const record = value[entry];
      const args = members.map(({ key, type }) => {
        const at = `${where}.${entry}.${key}`;
        if (!(key in record)) return 'null';
        if (type.startsWith('OrderedMap')) return numbers(record[key], at);
        return lit(record[key], at);
      });
      return `                (${str(entry, where)}, new ${table.cls}(${args.join(', ')}))`;
    });
    // (A call's arguments, so no comma after the last.)
    assigns.push(`            ${table.field} = Records(\n${made.join(',\n')});`);
  } else throw new Error(`gen-armycost: ${table.name}: no kind ${table.kind}`);
}

/** A record class: a readonly field per key (the JS key in its doc), made by a constructor taking them in the key order. */
function recordClass(cls, where, members) {
  const params = members.map(({ key, type }) => `${type} @${key}`).join(', ');
  return `    /// <summary>${where}: a field per key, in the key order.</summary>
    public sealed class ${cls}
    {
${members.map(({ key, type }) => `        /// <summary>\`${key}\`${type.endsWith('?') ? ' (null where the entry has none)' : ''}.</summary>\n        public readonly ${type} ${pascal(key)};`).join('\n')}

        public ${cls}(${params})
        {
${members.map(({ key }) => `            ${pascal(key)} = @${key};`).join('\n')}
        }
    }`;
}

// ---- factions.js: what eraOf reads (pricesOfPeople, polityKey) ------------------------------------------------------------------------------
const polityPrices = Object.fromEntries(Object.keys(plain(POLITIES, 'factions.js POLITIES')).map((key) => [key, POLITIES[key].prices ?? null]));
fields.push(
  '        /// <summary>factions.js POLITIES: each faction\'s `prices` (an ERA_PRICES key; null where it has none), in POLITIES\' order (pricesOfPeople).</summary>',
  '        public readonly OrderedMap<string, string> PolityPrices;',
  '        /// <summary>factions.js FACTION_ALIASES (polityKey): an old faction key to the faction it stands for now.</summary>',
  '        public readonly OrderedMap<string, string> FactionAliases;',
);
assigns.push(`            PolityPrices = ${strings(polityPrices, 'factions.js POLITIES[].prices')};`);
assigns.push(`            FactionAliases = ${strings(FACTION_ALIASES, 'factions.js FACTION_ALIASES')};`);

const recordsClass = TABLES.find((each) => each.kind === 'records').cls;
const cs = `// <auto-generated>
// Generated by unity/Tools~/gen-armycost.mjs from the live src/armycost.js and src/factions.js (frozen source commit): do not edit; rerun the script.
// armycost.js's tables (its module-private ones from its text), and each POLITIES entry's \`prices\` with FACTION_ALIASES (factions.js), as
// Content/Cost/ArmyCost.cs reads them. A null is a key the entry does not hold (JS undefined).
// </auto-generated>
using Hacs.Sim.Foundation;

namespace Hacs.Content
{
    public sealed partial class ArmyCostTables
    {
${fields.join('\n')}

        private ArmyCostTables()
        {
${assigns.join('\n')}
        }

        /// <summary>The tables (the values above are the source's own; nothing is read at run time).</summary>
        public static ArmyCostTables Load() => new ArmyCostTables();

        private static OrderedMap<string, double> Numbers(params (string Key, double Value)[] entries)
        {
            var map = new OrderedMap<string, double>();
            for (int i = 0; i < entries.Length; i++) map[entries[i].Key] = entries[i].Value;
            return map;
        }

        private static OrderedMap<string, string> Strings(params (string Key, string Value)[] entries)
        {
            var map = new OrderedMap<string, string>();
            for (int i = 0; i < entries.Length; i++) map[entries[i].Key] = entries[i].Value;
            return map;
        }

        private static OrderedMap<string, ${recordsClass}> Records(params (string Key, ${recordsClass} Value)[] entries)
        {
            var map = new OrderedMap<string, ${recordsClass}>();
            for (int i = 0; i < entries.Length; i++) map[entries[i].Key] = entries[i].Value;
            return map;
        }
    }

${classes.join('\n\n')}
}
`;

const ok = writeGeneratedFile(out, cs, { generator: 'gen-armycost.mjs', label: 'Content/Cost/ArmyCostTables.g.cs' });
if (!ok) process.exit(1);
console.log(`gen-armycost${CHECK ? ' --check' : ''}: Content/Cost/ArmyCostTables.g.cs ${CHECK ? 'up to date' : 'written'} (${TABLES.length} armycost.js tables, ${Object.keys(polityPrices).length} factions' prices, ${Object.keys(FACTION_ALIASES).length} aliases)`);
