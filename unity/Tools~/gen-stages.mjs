// The level stages' tables as data (slice B3-T): node unity/Tools~/gen-stages.mjs [--check] -> Core/Content/Levels/StagesTables.g.cs.
//
// What a level world holds by reference of the level modules, and the stage definitions the level code reads, from the LIVE modules (never typed
// by hand): every `export const` of the eleven level modules of probe/identity.mjs TABLE_MODULES (levelmode/awareness.js, levelmode/presets.js and
// the nine levelmode/stages/ modules, in that order) that is data, and levelmode/stages.js STAGES (no identity module: a world never lists it;
// its stages are the modules' own objects). A stage is built by code at load (dnbuild.js's builders, landform.js's heights, terrain.js's solids,
// places/pyongyang.js's plan): the data is what the module holds once loaded, so landform.js and the builders run here, at generation time.
//
// The data is one snapshot (src/simsnapshot.js snapshotWorld) of `{ <file>: { <EXPORT>: value } }`: each JS object once, a reference to its row
// wherever it is met again, so what the modules share stays shared (TESTYARD.sections[2] is testVault, DUNNOTTAR's parts are the Dunnottar
// modules' own, a spawn's inputs is LEVEL_PRESETS' object), as the codec needs to bind a record's rows to the very objects (SnapshotTables.cs
// BindListed). Content/Levels/LevelObjects.cs reads it into the engine's classes: the census' class of the place a world holds each object at
// (`Places`, below), the rest as the codec makes an untyped row.
//
// Places: the census' answer (unity/Tools~/census-byref.json, A4c), for each object of these modules that a corpus world holds, every place it
// is held at (`world.stage.def`, `world.stage.aware.config.hear` ...): the outermost of them, and those held somewhere their holder's place does not
// lead (an object held inside a held one, and nowhere else, is typed by its holder's field). TypedAs: the exports typed as a place they are not held at, each with why (the class must take every key).
//
// Foreign: the objects of the level data that are another identity module's (contentlive.mjs foreignObjects' rule: probe/identity.mjs
// tablePaths gives each the path of the first module of TABLE_MODULES that reaches it): pyongyang-night.js's town weather holds
// places/pyongyang.js's fog and mist, its town section's terrain the heights of the place's floor (scenarios.js SCENARIOS.pyongyang.arena's
// getter, pyongyangTownTerrain()). LevelObjects takes each from that module as the Tables hold it (HacsPack: the places'), so the level holds
// the very object, as the JS's does.
//
// Refuses what is not data: a function inside a table, a getter, a Map, a Set, a typed array or a class instance (the modules hold none; the
// exports that are functions, dnbuild's builders, are code, left to the slices that port them). `--check`: writes nothing, exits 1 if the file
// differs. A rerun is byte-identical.

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { CHECK, writeGeneratedFile } from './genfile.mjs';
import { root } from './golden/run.mjs';
import { TABLE_MODULES, tablePaths } from './probe/identity.mjs';

const lf = (text) => text.replace(/\r\n/g, '\n');
/** The level modules a world holds objects of, in TABLE_MODULES' order; stages.js after them (no identity module). */
const IDENTITY = TABLE_MODULES.filter((name) => name.startsWith('levelmode/')).map((name) => `${name}.js`);
const EXPECTED = ['levelmode/awareness.js', 'levelmode/presets.js', 'levelmode/stages/dnbuild.js', 'levelmode/stages/dunnottar-sewer.js', 'levelmode/stages/dunnottar-chapel.js',
  'levelmode/stages/dunnottar-vault.js', 'levelmode/stages/dunnottar-light.js', 'levelmode/stages/dunnottar.js', 'levelmode/stages/pyongyang-night.js',
  'levelmode/stages/testyard-vault.js', 'levelmode/stages/testyard.js'];
if (JSON.stringify(IDENTITY) !== JSON.stringify(EXPECTED)) throw new Error(`gen-stages.mjs: identity.mjs TABLE_MODULES' level modules are ${IDENTITY.join(', ')}`);
const MODULES = [...IDENTITY, 'levelmode/stages.js'];
/** Exports typed as a place they are not held at (LevelObjects tries it; where a key has no field, the export stays untyped). */
const TYPED_AS = {
  // awareness.js:313 `config: { ...AWARE, ...(run.def?.aware ?? {}), ...config }` and :550 sightStanceOf(fighter, config = AWARE): AWARE is
  // a config, read as one (the census' world.stage.aware.config has its 53 keys and no other).
  'levelmode/awareness.js:AWARE': 'world.stage.aware.config',
};

const { snapshotWorld } = await import(pathToFileURL(join(root, 'src', 'simsnapshot.js')).href);

/** gen-tables-lib.mjs `camel` (SnapshotTables.cs FieldOfExport): DN_CESSPOOL_REGION -> DnCesspoolRegion, testVault -> Testvault. */
const fieldOf = (exported) => exported.toLowerCase().replace(/_(.)/g, (m, c) => c.toUpperCase()).replace(/^./, (c) => c.toUpperCase());
/** levelmode/stages/dunnottar-sewer.js -> DunnottarSewerModule. */
const classOf = (file) => `${file.split('/').pop().replace(/\.js$/, '').split('-').map((part) => part[0].toUpperCase() + part.slice(1)).join('')}Module`;

const isPlain = (v) => v !== null && typeof v === 'object' && (Array.isArray(v) || Object.getPrototypeOf(v) === Object.prototype);

/** Throws on anything in `value` that is not data, naming its path. */
function checkData(value, path, stack = new Set()) {
  if (value === undefined || value === null || typeof value === 'number' || typeof value === 'string' || typeof value === 'boolean') return;
  if (typeof value === 'function') throw new Error(`${path}: a function inside a table`);
  if (typeof value !== 'object') throw new Error(`${path}: a ${typeof value} is not data`);
  if (!isPlain(value)) throw new Error(`${path}: a ${value.constructor?.name ?? 'null-prototype object'} is not data`);
  if (stack.has(value)) throw new Error(`${path}: a cycle`);
  stack.add(value);
  if (Array.isArray(value)) value.forEach((item, index) => checkData(item, `${path}[${index}]`, stack));
  else {
    for (const key of Object.keys(value)) {
      const descriptor = Object.getOwnPropertyDescriptor(value, key);
      if (descriptor.get || descriptor.set) throw new Error(`${path}.${key}: a getter`);
      checkData(descriptor.value, `${path}.${key}`, stack);
    }
  }
  stack.delete(value);
}

const data = {};
const modules = [];
for (const file of MODULES) {
  const live = await import(pathToFileURL(join(root, 'src', file)).href);
  const text = lf(readFileSync(join(root, 'src', file), 'utf8'));
  const at = (name) => text.search(new RegExp(`^export const ${name}\\b`, 'm'));
  // Every export is one of: `export const NAME` (data, or a function value: code), `export function` / `export class` (code), or a name an
  // `export { ... } from` re-exports (another module's: identity.mjs exportedTables' rule, dunnottar.js's DN_Y). Any other form (`export let`,
  // `var`, `default`, a destructured `export const {`, a local `export { x }`) would be skipped by the rule above: thrown instead.
  const reexported = new Set();
  for (const match of text.matchAll(/^export\s*\{([^}]*)\}\s*from\s/gm)) for (const part of match[1].split(',')) if (part.trim()) reexported.add(part.trim().split(/\s+as\s+/).pop());
  for (const name of Object.keys(live)) {
    if (at(name) >= 0 || reexported.has(name)) continue;
    if (new RegExp(`^export (?:async\\s+)?(?:function\\s*\\*?|class)\\s*${name}\\b`, 'm').test(text) && typeof live[name] === 'function') continue;
    throw new Error(`${file}: export ${name} is neither \`export const\` nor code nor a re-export (gen-stages.mjs reads \`export const\` only)`);
  }
  const names = Object.keys(live).filter((name) => at(name) >= 0 && typeof live[name] !== 'function').sort((a, b) => at(a) - at(b));
  const exports = {};
  const fields = [];
  for (const name of names) {
    const value = live[name];
    checkData(value, `${file}:${name}`);
    exports[name] = value;
    const line = text.slice(0, at(name)).split('\n').length;
    const kind = isPlain(value) ? 'object' : typeof value;
    if (!['object', 'number', 'string', 'boolean'].includes(kind)) throw new Error(`${file}:${name}: a ${kind} export`);
    fields.push({ name, field: fieldOf(name), kind, line });
  }
  const taken = new Set();
  for (const { field, name } of fields) {
    if (taken.has(field)) throw new Error(`${file}: two exports are the field ${field} (${name})`);
    taken.add(field);
  }
  data[file] = exports;
  modules.push({ file, cls: classOf(file), fields });
}
const doc = snapshotWorld(data);
const docText = JSON.stringify(doc);

// Foreign (the file's head): each as a level path (the first a walk of MODULES meets it at, depth first, keys in Object.keys order) TAB the
// path tablePaths gives it; nothing below it is the level's. Every level export object must be one tablePaths reaches (the same modules).
const listedAt = await tablePaths();
for (const file of IDENTITY) {
  for (const [name, value] of Object.entries(data[file])) {
    if (isPlain(value) && listedAt.get(value) === undefined) throw new Error(`${file}:${name}: probe/identity.mjs tablePaths does not reach it (another instance of the module?)`);
  }
}
const foreign = [];
{
  const seen = new Set();
  const walk = (value, at) => {
    if (!isPlain(value) || seen.has(value)) return;
    seen.add(value);
    const listed = listedAt.get(value);
    if (listed !== undefined && !IDENTITY.includes(listed.slice(0, listed.indexOf(':')))) {
      foreign.push([at, listed]);
      return;
    }
    if (Array.isArray(value)) value.forEach((item, index) => walk(item, `${at}[${index}]`));
    else for (const key of Object.keys(value)) walk(value[key], `${at}.${key}`);
  };
  for (const file of MODULES) for (const [name, value] of Object.entries(data[file])) walk(value, `${file}:${name}`);
}

// presets.js again as plain JSON, for levelPreset (LevelPresets.Preset reads a preset as body inputs, BodyInputs.Read of a data node, as body.js
// PRESETS are read): LEVEL_PRESETS and LEVEL_PRESET_KEYS, which hold no undefined and no number JSON lacks (checked).
const presets = data['levelmode/presets.js'];
const presetsJson = JSON.stringify(presets, (key, value) => {
  if (value === undefined) throw new Error(`presets.js: undefined at ${key}`);
  if (typeof value === 'number' && (!Number.isFinite(value) || Object.is(value, -0))) throw new Error(`presets.js: ${value} at ${key}`);
  return value;
});

// stages.js STAGES: each stage by its key, and the identity path of its object (the first module of TABLE_MODULES exporting it), which the
// codec resolves in a Tables with HACS's pack (LevelTables.Stage).
const stagePaths = Object.entries(data['levelmode/stages.js'].STAGES).map(([key, stage]) => {
  for (const file of IDENTITY) for (const [name, value] of Object.entries(data[file])) if (value === stage) return [key, `${file}:${name}`];
  throw new Error(`STAGES.${key} is no identity module's export`);
});

// The census' places: each node of these modules with every place a world held it at, where they say what its class is: an outermost node (no
// census node above it), and a node held somewhere its holders' places do not lead (world.stage.level.waters[].size is a decor water's own
// `size` array: a place the walk from world.stage.def never reaches). The deepest first: such a node is made as its places' class before the
// walk from its holder meets it (LevelObjects).
const census = JSON.parse(readFileSync(join(root, 'unity', 'Tools~', 'census-byref.json'), 'utf8'));
const places = [];
const parentOf = (path) => {
  const cut = Math.max(path.lastIndexOf('.'), path.lastIndexOf('['));
  return cut > path.indexOf(':') ? path.slice(0, cut) : null;
};
const depthOf = (path) => (path.match(/[.[]/g) ?? []).length;
for (const file of IDENTITY) {
  const module = census.modules.find((m) => m.module === file);
  if (!module) throw new Error(`census-byref.json has no module ${file}`);
  const heldAt = new Map();
  for (const exported of module.exports) for (const node of exported.nodes) heldAt.set(node.path, node.held.map((h) => h.at));
  for (const [path, ats] of heldAt) {
    // The places the walk from a census node above reaches it at: that node's place, then the steps between, an index as `[]`.
    const derived = new Set();
    let outermost = true;
    for (let up = parentOf(path); up !== null; up = parentOf(up)) {
      if (!heldAt.has(up)) continue;
      outermost = false;
      const steps = path.slice(up.length).replace(/\[\d+\]/g, '[]');
      for (const at of heldAt.get(up)) derived.add(`${at}${steps}`);
    }
    if (outermost || ats.some((at) => !derived.has(at))) places.push([path, ats]);
  }
}
places.sort((a, b) => depthOf(b[0]) - depthOf(a[0]));
for (const path of Object.keys(TYPED_AS)) if (!(path.slice(path.indexOf(':') + 1) in data[path.slice(0, path.indexOf(':'))])) throw new Error(`TYPED_AS names ${path}, which is no export`);

const verbatim = (text) => text.replace(/"/g, '""');
const lines = [
  '// <auto-generated>',
  '// Generated by unity/Tools~/gen-stages.mjs from the live src/levelmode modules (frozen source commit) and unity/Tools~/census-byref.json: do not',
  '// edit; rerun the script. The modules\' exports are their own values once loaded (the stages as their builders, landform.js and terrain.js made',
  '// them), as one snapshot (simsnapshot.js snapshotWorld) that keeps what they share; LevelObjects.cs reads it into the engine\'s classes.',
  `// ${doc.rows.length} rows; ${places.length} census nodes placed; ${Object.keys(TYPED_AS).length} typed-as; ${foreign.length} foreign.`,
  '// </auto-generated>',
  'namespace Hacs.Content',
  '{',
  '    /// <summary>The level modules\' exports as data (gen-stages.mjs), for <see cref="LevelObjects"/>.</summary>',
  '    public static class StagesTables',
  '    {',
  "        /// <summary>The modules, one a line: the identity modules in probe/identity.mjs TABLE_MODULES' order, then levelmode/stages.js.</summary>",
  `        public const string Modules = "${MODULES.join('\\n')}";`,
  '',
  "        /// <summary>The census' nodes that say a class (census-byref.json; gen-stages.mjs), the deepest first, one a line: `<module>.js:<EXPORT>...` TAB each place a world held it at (`world....`).</summary>",
  `        public const string Places = "${places.map(([path, ats]) => [path, ...ats].join("\\t")).join('\\n')}";`,
  '',
  '        /// <summary>The exports typed as a place they are not held at (gen-stages.mjs TYPED_AS, each with why), as <see cref="Places"/>.</summary>',
  `        public const string TypedAs = "${Object.entries(TYPED_AS).map(([path, at]) => `${path}\\t${at}`).join('\\n')}";`,
  '',
  "        /// <summary>The level data's objects that are another identity module's (gen-stages.mjs Foreign), one a line: the level path TAB that module's path.</summary>",
  `        public const string Foreign = "${foreign.map(([at, listed]) => `${at}\\t${listed}`).join('\\n')}";`,
  '',
  '        /// <summary>levelmode/stages.js STAGES, one a line: the key TAB the identity path of its stage (the first module exporting it).</summary>',
  `        public const string Stages = "${stagePaths.map(([key, path]) => `${key}\\t${path}`).join('\\n')}";`,
  '',
  "        /// <summary>presets.js's exports (LEVEL_PRESETS, LEVEL_PRESET_KEYS) as plain JSON, a data file's encoding, for LevelPresets.Preset.</summary>",
  `        public const string Presets = @"${verbatim(presetsJson)}";`,
  '',
  '        /// <summary>`snapshotWorld({ <file>: { <EXPORT>: value } })` over <see cref="Modules"/>, every `export const` that is data, in the text\'s order.</summary>',
  `        public const string Doc = @"${verbatim(docText)}";`,
  '    }',
];
for (const { file, cls, fields } of modules) {
  const short = file.split('/').pop();
  lines.push('');
  lines.push(`    /// <summary>${file}'s exported data, a field per \`export const\` in the module's order, named as SnapshotTables.cs FieldOfExport names it.</summary>`);
  lines.push(`    public sealed partial class ${cls}`);
  lines.push('    {');
  for (const { name, field, kind, line } of fields) {
    const type = kind === 'object' ? 'object' : kind === 'number' ? 'double' : kind === 'string' ? 'string' : 'bool';
    lines.push(`        /// <summary>${short}:${line} \`${name}\`.</summary>`);
    lines.push(`        public readonly ${type} ${field};`);
  }
  lines.push('');
  lines.push(`        public ${cls}(LevelObjects objects)`);
  lines.push('        {');
  for (const { name, field, kind } of fields) {
    const read = kind === 'object' ? 'Export' : kind === 'number' ? 'Number' : kind === 'string' ? 'Text' : 'Flag';
    lines.push(`            ${field} = objects.${read}("${file}", "${name}");`);
  }
  lines.push('        }');
  lines.push('    }');
}
lines.push('}');
lines.push('');
const out = 'Content/Levels/StagesTables.g.cs';
const ok = writeGeneratedFile(join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', out), lines.join('\n'), { generator: 'gen-stages.mjs', label: out });
console.log(`gen-stages.mjs: ${MODULES.length} modules, ${modules.reduce((n, m) => n + m.fields.length, 0)} exports, ${doc.rows.length} rows, ${places.length} places, ${foreign.length} foreign${CHECK ? (ok ? ' (up to date)' : ' (OUT OF DATE)') : ''}`);
if (CHECK && !ok) process.exitCode = 1;
