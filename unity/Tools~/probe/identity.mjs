// Which rows of a probe record ARE table objects (slice E2): the live run's answer, recorded, so the C# codec binds exactly those rows
// to its Tables and never guesses by deep equality (a row made from a table, `{ ...NO_PROTECTION, ...spec.protection }` or an animal's
// copied build, can be equal to a table object key for key and still not be it).
//
// tablePaths(): every plain object and array reachable from the exported tables of the modules the C# Tables hold as records
// (TABLE_MODULES), each by its first path: `<module>.js:<EXPORT>` then `.key` and `[index]`, walked depth first, the exports in their
// declaration order, an object's keys in Object.keys order (first met wins where one object sits at two paths).
// withTables(root, paths): the probe root with `tables` added last: a flat list `[row, path, row, path ...]` of every object the root
// reaches that is a table object, in snapshotWorld's row order (simsnapshot.js encodes depth first, numbering an object at its first
// meeting). The key is last, so every row of world, engine and memo keeps its number; the list's entries are references to them.
// Node 22, no change to src/. Import after the probe hooks are registered (the modules must be the ones the fight runs on).

import { readFileSync } from 'node:fs';

/**
 * The modules whose exported tables the C# Tables hold (SnapshotTables.cs TableObjects: the same list, the same order): as records,
 * and (E4a) ARMOR_KINDS as the data nodes of its JSON export (NODE_MODULES). The engine's own modules first (TableObjects.EngineModules;
 * E4b part 2: a mount's breed, robotdogs and horses, and its shape, physics/mounted HORSE_SHAPE), then the content pack's, which the pack
 * registers with the Tables at Load (Content/HacsPack.cs: scenarios, whose arena and rules a battle's world holds, scenarios.js:2790).
 */
export const TABLE_MODULES = ['weapons', 'loadout', 'outfits', 'body', 'pose', 'outfitsets', 'peoples', 'armourkinds', 'robotdogs', 'horses', 'physics/mounted', 'scenarios'];

/**
 * E4a: the modules of TABLE_MODULES the C# Tables hold as a data file's tree of nodes (Foundation DataNode), which has no sharing: an object
 * the JS table holds at two paths (`MAIL` in every mailed sleeve) is two nodes there. tableAliases() lists each such object's paths, so the
 * codec takes the nodes at them for one (gen-tablealiases.mjs writes the list into C#).
 */
export const NODE_MODULES = ['armourkinds'];

const isPlain = (value) => value !== null && typeof value === 'object' && (Array.isArray(value) || Object.getPrototypeOf(value) === Object.prototype);

/** A module's exported tables, `[name, value]` in declaration order. */
async function exportedTables(name) {
  const url = new URL(`../../../src/${name}.js`, import.meta.url);
  const live = await import(url.href);
  const text = readFileSync(url, 'utf8');
  const at = (exported) => text.search(new RegExp(`^export const ${exported}\\b`, 'm'));
  return Object.keys(live).filter((exported) => isPlain(live[exported]) && at(exported) >= 0).sort((a, b) => at(a) - at(b)).map((exported) => [exported, live[exported]]);
}

/** Map(table object -> its path), over TABLE_MODULES. */
export async function tablePaths() {
  const paths = new Map();
  const walk = (value, path) => {
    if (!isPlain(value) || paths.has(value)) return;
    paths.set(value, path);
    if (Array.isArray(value)) value.forEach((entry, at) => walk(entry, `${path}[${at}]`));
    else for (const key of Object.keys(value)) walk(value[key], `${path}.${key}`);
  };
  for (const name of TABLE_MODULES) for (const [exported, value] of await exportedTables(name)) walk(value, `${name}.js:${exported}`);
  return paths;
}

/**
 * E4a: every object of NODE_MODULES' tables met at more than one path, as its paths: the one tablePaths gives it first (the path a record
 * lists it at), then every other, in the order a walk of every path meets them (exports in declaration order, keys in Object.keys order).
 */
export async function tableAliases() {
  const first = await tablePaths();
  const all = new Map();
  const walk = (value, path) => {
    if (!isPlain(value)) return;
    if (!all.has(value)) all.set(value, []);
    all.get(value).push(path);
    if (Array.isArray(value)) value.forEach((entry, at) => walk(entry, `${path}[${at}]`));
    else for (const key of Object.keys(value)) walk(value[key], `${path}.${key}`);
  };
  for (const name of NODE_MODULES) for (const [exported, value] of await exportedTables(name)) walk(value, `${name}.js:${exported}`);
  const groups = [];
  for (const [value, paths] of all) {
    if (paths.length < 2) continue;
    const listed = first.get(value);
    groups.push([listed, ...paths.filter((path) => path !== listed)]);
  }
  return groups;
}

/** The table objects `root` reaches, as `[object, path, ...]` in snapshotWorld's row order. */
export function tableRows(root, paths) {
  const seen = new Set();
  const out = [];
  const visit = (value) => {
    if (value === null || typeof value !== 'object' || seen.has(value)) return;
    seen.add(value);
    const path = paths.get(value);
    if (path !== undefined) out.push(value, path);
    if (ArrayBuffer.isView(value)) return;
    if (Array.isArray(value)) for (let at = 0; at < value.length; at += 1) visit(value[at]);
    else if (value instanceof Set) for (const entry of value) visit(entry);
    else if (value instanceof Map) for (const [key, entry] of value) { visit(key); visit(entry); }
    else for (const key of Object.keys(value)) visit(value[key]);
  };
  visit(root);
  return out;
}

/** The probe root with its table rows listed (`tables`, the last key). */
export const withTables = (root, paths) => ({ ...root, tables: tableRows(root, paths) });
