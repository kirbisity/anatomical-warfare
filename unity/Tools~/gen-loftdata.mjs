// Converts the data tables the lofted armour reads (slice G4-W1a) into the file the Unity viewer builds it from:
// unity/Assets/Hacs/Viewer/Resources/hacs-loftdata.bytes. Node 22, no change to src/. Never edited by hand.
//
//   node unity/Tools~/gen-loftdata.mjs            writes the file
//   node unity/Tools~/gen-loftdata.mjs --check    builds it again and compares it with the file on disk (exit 1 if it differs)
//
// What is in it: one object of the live modules' tables, each as the JS holds it (key order kept, every number a double, a Set as an array):
//   from src/loftbody.js     LOFT, TOPS, FILLET
//   from src/armourkinds.js  MAIL, SPLINTED_SHIN, SPLINTED_SLEEVE (ARMOR_KINDS: from the Unity data, below)
//   from src/detailmaps.js   every exported table (DETAIL_ARMOUR, ARMOUR_TILES, ARMOUR_EDGES, ARMOUR_COVERAGE, CLOTH_*, DRAPE_RULE, HELMET_*,
//                            MACHINE_TILES, MOULDED_TILES, INTERFACED_ROLES, DETAIL_MAPS, ...), in the module's export order
//   from src/clothwear.js    OUTFIT_STATION, STATION_WEAR, CLOTH_WEAR (the worn colours' tables)
// It is the lofted armour's one copy of the page's tables, its build's and its paint's (G4-W1e: the paint read detailmaps.js's and
// clothwear.js's from a JSON text gen-painttables.mjs wrote, PaintTables.g.cs, before).
// ARMOR_KINDS is read from unity/Assets/Hacs/Sim/Data/armourkinds.json (the sim's, Unity-owned), not from src/armourkinds.js.
// Unity-owned additions to the other tables (a top kind the web never had, its cloth) are merged over them from
// unity/Assets/Hacs/Viewer/Armour/Loft/loftunity.json.
// The encoding is the dress record's value tree (unity/Tools~/dressrecord.mjs; Viewer/Frames/DressRecord.cs DressValue), the file being
// "HLFT" u32 version(1), then one value: u8 tag, then
//   0 null | 1 false | 2 true | 3 f64 | 4 string: u16 length, UTF-8 | 5 array: u16 count, values | 6 object: u16 count, each: u8 length, key, value
// (gzip of all that). Read by Viewer/Armour/Loft/LoftData.cs. A value the encoding can't hold (a function, -0, NaN, an infinity, a class
// instance, undefined in an array) makes this throw: the tables are pure data today, and a change that breaks that is for a person to see.

import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { gunzipSync, gzipSync } from 'node:zlib';

const HERE = dirname(fileURLToPath(import.meta.url));
const ROOT = join(HERE, '..', '..');
const OUT = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Resources', 'hacs-loftdata.bytes');
const SIM_KINDS = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Data', 'armourkinds.json');

const { loadSource } = await import(pathToFileURL(join(HERE, 'probe', 'corpus.mjs')).href);
await loadSource();
const { load } = await import(pathToFileURL(join(HERE, 'golden', 'run.mjs')).href);
const loft = await load('src/loftbody.js');
const kinds = await load('src/armourkinds.js');
const detail = await load('src/detailmaps.js');
const wear = await load('src/clothwear.js');

const TABLES = {};
for (const name of ['LOFT', 'TOPS', 'FILLET']) TABLES[name] = loft[name];
for (const name of ['ARMOR_KINDS', 'MAIL', 'SPLINTED_SHIN', 'SPLINTED_SLEEVE']) TABLES[name] = kinds[name];
for (const name of Object.keys(detail)) if (typeof detail[name] !== 'function') TABLES[name] = detail[name];
for (const name of ['OUTFIT_STATION', 'STATION_WEAR', 'CLOTH_WEAR']) {
  if (name in TABLES) throw new Error(`clothwear.js ${name}: a table of that name is read already`);
  TABLES[name] = wear[name];
}

// ARMOR_KINDS is Unity's own (D57: content is Unity-owned, the web frozen): the sim's Sim/Data/armourkinds.json, not src/armourkinds.js, so a
// kit the Unity data changes (the Ming regulars' vest without skirt or arm pieces, lane 26a205d1b) is the kit the loft builds. The web's table is
// only the reference it started from; the kinds the Unity data has not touched are the same objects either way. MAIL and the splinted tables
// stay the module's (the data holds them inside ARMOR_KINDS, not on their own).
TABLES.ARMOR_KINDS = JSON.parse(readFileSync(SIM_KINDS, 'utf8')).tables.ARMOR_KINDS;

// The Unity-owned additions to the other tables (a Ming soldier's long robe in TOPS, its cloth in CLOTH_GARMENTS): Viewer/Armour/Loft/loftunity.json,
// merged over the web's tables (an object key by key, anything else replaced), so content the web never had is the Unity data's, not src/'s.
const UNITY_TABLES = join(ROOT, 'unity', 'Assets', 'Hacs', 'Viewer', 'Armour', 'Loft', 'loftunity.json');
const isObject = (v) => v !== null && typeof v === 'object' && !Array.isArray(v) && !(v instanceof Set);
function mergeOver(into, from, path) {
  for (const [key, value] of Object.entries(from)) {
    if (isObject(value) && isObject(into[key])) mergeOver(into[key], value, `${path}.${key}`);
    else if (isObject(value) && key in into) throw new Error(`${path}.${key}: an object over a value that is not one`);
    else into[key] = value;
  }
}
mergeOver(TABLES, JSON.parse(readFileSync(UNITY_TABLES, 'utf8')).tables, 'tables');

const parts = [];
const tag = (t) => parts.push(Buffer.from([t]));
const u16 = (v, what) => {
  if (v > 65535) throw new Error(`${what}: ${v} is over 65535`);
  const b = Buffer.alloc(2);
  b.writeUInt16LE(v, 0);
  parts.push(b);
};
function encode(value, path) {
  if (value === null) return tag(0);
  if (value === true) return tag(2);
  if (value === false) return tag(1);
  if (typeof value === 'number') {
    if (!Number.isFinite(value) || Object.is(value, -0)) throw new Error(`${path}: ${value} is not held`);
    tag(3);
    const b = Buffer.alloc(8);
    b.writeDoubleLE(value, 0);
    return parts.push(b);
  }
  if (typeof value === 'string') {
    const bytes = Buffer.from(value, 'utf8');
    tag(4);
    u16(bytes.length, path);
    return parts.push(bytes);
  }
  if (value instanceof Set) return encode([...value], path);
  if (Array.isArray(value)) {
    tag(5);
    u16(value.length, path);
    value.forEach((item, at) => {
      if (item === undefined) throw new Error(`${path}[${at}]: undefined in an array`);
      encode(item, `${path}[${at}]`);
    });
    return undefined;
  }
  if (typeof value === 'object' && Object.getPrototypeOf(value) === Object.prototype) {
    const entries = Object.entries(value).filter(([, v]) => v !== undefined);
    tag(6);
    u16(entries.length, path);
    for (const [key, v] of entries) {
      const bytes = Buffer.from(key, 'utf8');
      if (bytes.length > 255) throw new Error(`${path}.${key}: a key over 255 bytes`);
      parts.push(Buffer.from([bytes.length]), bytes);
      encode(v, `${path}.${key}`);
    }
    return undefined;
  }
  throw new Error(`${path}: a ${Object.prototype.toString.call(value)} is not table data`);
}
encode(TABLES, 'tables');
const head = Buffer.alloc(8);
head.write('HLFT', 0, 'latin1');
head.writeUInt32LE(1, 4);
// (gzip's header has an OS byte and an mtime: fixed, so a rerun is the same bytes.)
const bytes = gzipSync(Buffer.concat([head, ...parts]), { level: 9 });
bytes.writeUInt32LE(0, 4);
bytes[9] = 255;

if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && Buffer.compare(readFileSync(OUT), bytes) === 0;
  console.log(`hacs-loftdata.bytes: ${bytes.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
mkdirSync(dirname(OUT), { recursive: true });
writeFileSync(OUT, bytes);
console.log(`hacs-loftdata.bytes: ${bytes.length} bytes (${gunzipSync(bytes).length} raw), ${Object.keys(TABLES).length} tables`);
