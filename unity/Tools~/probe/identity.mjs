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
 * The modules whose exported tables a world holds by reference (SnapshotTables.cs TableObjects: the same list, the same order): as records,
 * and (E4a) ARMOR_KINDS as the data nodes of its JSON export (NODE_MODULES). The engine's own modules first (TableObjects.EngineModules),
 * then the content pack's, which the pack registers with the Tables at Load (Content/HacsPack.cs).
 * - E2's seven and E4a's armourkinds (the pilot's eight).
 * - A4 (E4b part 2, PARITY D34): every module of A4c's by-reference census (unity/Tools~/census-byref.json, 384 fights: 30 modules, 3 of
 *   them above), appended in the census' order (its section 6.1): a module comes before any module that nests one of its objects, since
 *   tablePaths gives a shared object the path of the first module listed that reaches it (props/arenasize SUBWAY_ARENA is also
 *   SCENARIOS.subway.arena; places/pyongyang's weather is also PYONGYANG_NIGHT's; presets before testyard-vault before testyard; the
 *   Dunnottar parts before dunnottar). A record's bytes depend on this list alone: what the C# binds of each module can grow later with
 *   no fixture touched, and a module the C# has no table for yet loads unfit (a new object, listed again on save), reported.
 */
export const TABLE_MODULES = [
  'weapons', 'loadout', 'outfits', 'body', 'pose', 'outfitsets', 'peoples', 'armourkinds',
  'robotdogs', 'horses', 'physics/mounted', 'moves', 'physics/config', 'finisher', 'physics/artillery',
  'armythemes', 'props/arenasize', 'levelmode/awareness', 'levelmode/presets', 'places/pyongyang', 'scenarios',
  'story/battles/01-suppression', 'story/battles/02-wokou', 'story/battles/04-byeokjegwan', 'story/battles/06-liaodong', 'story/battles/08-hunriver',
  'levelmode/stages/dnbuild', 'levelmode/stages/dunnottar-sewer', 'levelmode/stages/dunnottar-chapel', 'levelmode/stages/dunnottar-vault',
  'levelmode/stages/dunnottar-light', 'levelmode/stages/dunnottar', 'levelmode/stages/pyongyang-night', 'levelmode/stages/testyard-vault',
  'levelmode/stages/testyard',
];

/**
 * E4a: the modules of TABLE_MODULES the C# Tables hold as a data file's tree of nodes (Foundation DataNode), which has no sharing: an object
 * the JS table holds at two paths (`MAIL` in every mailed sleeve) is two nodes there. tableAliases() lists each such object's paths, so the
 * codec takes the nodes at them for one (gen-tablealiases.mjs writes the list into C#).
 * A4: scenarios too (Content/HacsPack.cs holds SCENARIOS as scenarios.json's nodes, E4b part 2), whose exports share objects with SCENARIOS
 * (LEGION.arena is SCENARIOS.legion.arena, WEATHER_MIST.wokou is SCENARIOS.wokou.weather.fog ...): a record lists such an object at its
 * first path, which the data file has no node at. No other module of TABLE_MODULES is held as data nodes. The list moves no record (a
 * record's bytes depend on TABLE_MODULES alone): it writes TableAliases.g.cs, so it can grow with the module that comes to need it.
 */
export const NODE_MODULES = ['armourkinds', 'scenarios'];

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
