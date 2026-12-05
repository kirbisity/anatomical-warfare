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

/** The modules whose exported tables the C# Tables hold as records (SnapshotTables.cs TableModules: the same list, the same order). */
export const TABLE_MODULES = ['weapons', 'loadout', 'outfits', 'body', 'pose', 'outfitsets', 'peoples'];

const isPlain = (value) => value !== null && typeof value === 'object' && (Array.isArray(value) || Object.getPrototypeOf(value) === Object.prototype);

/** Map(table object -> its path), over TABLE_MODULES. */
export async function tablePaths() {
  const paths = new Map();
  const walk = (value, path) => {
    if (!isPlain(value) || paths.has(value)) return;
    paths.set(value, path);
    if (Array.isArray(value)) value.forEach((entry, at) => walk(entry, `${path}[${at}]`));
    else for (const key of Object.keys(value)) walk(value[key], `${path}.${key}`);
  };
  for (const name of TABLE_MODULES) {
    const url = new URL(`../../../src/${name}.js`, import.meta.url);
    const live = await import(url.href);
    const text = readFileSync(url, 'utf8');
    const at = (exported) => text.search(new RegExp(`^export const ${exported}\\b`, 'm'));
    const tables = Object.keys(live).filter((exported) => isPlain(live[exported]) && at(exported) >= 0).sort((a, b) => at(a) - at(b));
    for (const exported of tables) walk(live[exported], `${name}.js:${exported}`);
  }
  return paths;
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
