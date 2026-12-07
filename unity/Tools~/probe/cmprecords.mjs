// The check of a re-record whose only change is the identity list (slice A4, PARITY D34; from E4b part 2's scratch tool): every committed probe
// fixture and golden, as the working tree (or another tree) holds it, against a git revision (or another tree).
//
// A probe record (`{ version, root, rows }`, its root `{ world, engine, memo, tables }`, probe/identity.mjs withTables) may change in its
// root's `tables` list alone, which may only grow:
// - the row count the same and the list's row the same; every other row byte-equal (as JSON);
// - the old `[row, path]` pairs a subsequence of the new (no old object changed its path);
// - every added pair's path under a module registered since (identity.mjs TABLE_MODULES now, less the list at --since);
// - with --bound, every added module within the census' bound for the fixture's folder (census-byref.json: what its fights hold).
// A world in the source's own format (no probe root: stepdump's world.json) must be byte-equal. Any other JSON (an index, the hashes of
// after records, a golden) and a `.sha256` file must be equal with every sha256 masked, and a record file name's hash with it
// (`<hex>.json`, `<hex>.json.gz`: probes-a2.mjs and golden/arms.mjs name their records by a hash of the bytes). A record renamed so is
// paired through the masked string that named it (the old hash to the deleted file, the new to the added one) and checked as above; a
// deleted or added file that nothing pairs is a failure. `.json.gz` files are read unzipped.
//
//   node unity/Tools~/probe/cmprecords.mjs [--rev <git rev>] [--old <dir>] [--tree <dir>] [--since <git rev>] [--bound <json>] [--only <folder,...>]
//     --rev    the old side as git holds it at this revision (default HEAD, in this script's repository)
//     --old    the old side as a directory holding unity/Assets/Hacs/Sim/Tests (instead of --rev)
//     --tree   the new side (default this script's repository's working tree)
//     --since  the revision whose identity.mjs TABLE_MODULES the old records were written with (default --rev; with --old, give it)
//     --bound  a JSON file { "<folder under Probes~ or Golden/<name>.json>": ["<module>.js", ...] }: the modules a fixture may gain
// Exit 1 on any failure. Node 22, no change to src/.

import { execFileSync } from 'node:child_process';
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gunzipSync } from 'node:zlib';

const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at > 0 ? process.argv[at + 1] : undefined;
};
const REPO = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const TESTS = 'unity/Assets/Hacs/Sim/Tests';
const ROOTS = [`${TESTS}/Probes~`, `${TESTS}/Golden`];
const IDENTITY = 'unity/Tools~/probe/identity.mjs';
const rev = argument('--rev') ?? 'HEAD';
const oldDir = argument('--old');
const tree = resolve(argument('--tree') ?? REPO);
const since = argument('--since') ?? (oldDir ? undefined : rev);
const boundFile = argument('--bound');
const only = argument('--only')?.split(',');
if (oldDir && !since) throw new Error('cmprecords: with --old, give --since <rev> (the revision whose TABLE_MODULES wrote the old records)');

const git = (args, encoding = 'utf8') => execFileSync('git', ['-C', REPO, ...args], { encoding, maxBuffer: 1 << 30 });

// ---- the two sides ------------------------------------------------------------------------------------------------------------------

/** Every file under the roots (relative, `/`), .meta files left out. */
function treeFiles(root) {
  const out = [];
  const walk = (dir) => {
    if (!existsSync(dir)) return;
    for (const name of readdirSync(dir)) {
      const full = join(dir, name);
      if (statSync(full).isDirectory()) walk(full);
      else if (!name.endsWith('.meta')) out.push(relative(root, full).replace(/\\/g, '/'));
    }
  };
  for (const r of ROOTS) walk(join(root, r));
  return out;
}

const oldFiles = oldDir ? treeFiles(resolve(oldDir)) : git(['ls-tree', '-r', '--name-only', rev, '--', ...ROOTS]).split('\n').filter((f) => f && !f.endsWith('.meta'));
const newFiles = treeFiles(tree);
const readOld = (file) => (oldDir ? readFileSync(join(resolve(oldDir), file)) : git(['show', `${rev}:${file}`], 'buffer'));
const readNew = (file) => readFileSync(join(tree, file));
const text = (bytes, file) => (file.endsWith('.gz') ? gunzipSync(bytes) : bytes).toString('utf8');

/** TABLE_MODULES as an identity.mjs text declares it. */
function tableModules(source) {
  const list = source.match(/export const TABLE_MODULES = \[([^\]]*)\];/);
  if (!list) throw new Error('cmprecords: identity.mjs declares no TABLE_MODULES');
  return [...list[1].matchAll(/'([\w/.-]+)'/g)].map((m) => `${m[1]}.js`);
}
const nowModules = tableModules(readFileSync(join(tree, IDENTITY), 'utf8'));
const thenModules = tableModules(git(['show', `${since}:${IDENTITY}`]));
const registered = new Set(nowModules.filter((m) => !thenModules.includes(m)));
const bound = boundFile ? JSON.parse(readFileSync(boundFile, 'utf8')) : null;

// ---- the rules ----------------------------------------------------------------------------------------------------------------------

const bad = [];
const notes = [];
const addedByModule = new Map();
const addedByFolder = new Map();
const tally = { records: 0, recordsSame: 0, recordsGrown: 0, worlds: 0, masked: 0, maskedSame: 0, renamed: 0 };
const count = (map, key, n = 1) => map.set(key, (map.get(key) ?? 0) + n);

/** The fixture a file belongs to: its folder under Probes~ (`c7-3b`, `a2`), or the golden's own name (`Golden/arms.json`). */
function folderOf(file) {
  const under = file.slice(TESTS.length + 1).split('/');
  return under[0] === 'Probes~' ? under[1] : `Golden/${under[1]}`;
}

const isRecord = (doc) => doc && Array.isArray(doc.rows) && typeof doc.root === 'number';
const rootRow = (doc) => doc.rows[doc.root]?.o;
const isProbe = (doc) => isRecord(doc) && rootRow(doc) && 'world' in rootRow(doc);

/** A probe record against its re-record (see the head of the file). */
function compareRecord(file, before, after) {
  tally.records += 1;
  const lb = rootRow(before).tables?.r;
  const la = rootRow(after).tables?.r;
  if (lb === undefined || la === undefined) return bad.push(`${file}: a probe record with no tables list`);
  if (lb !== la || before.rows.length !== after.rows.length) return bad.push(`${file}: rows ${before.rows.length} -> ${after.rows.length}, list row ${lb} -> ${la}`);
  for (let i = 0; i < before.rows.length; i += 1) {
    if (i !== lb && JSON.stringify(before.rows[i]) !== JSON.stringify(after.rows[i])) return bad.push(`${file}: row ${i} differs`);
  }
  const pairs = (list) => {
    const out = [];
    for (let i = 0; i < list.length; i += 2) out.push([list[i].r, list[i + 1]]);
    return out;
  };
  const pb = pairs(before.rows[lb].a);
  const pa = pairs(after.rows[la].a);
  // (Every other row is byte-equal, so a row is the same object on both sides: a row listed at another path is an old path changed, as a
  // swap of two modules that share an object makes it; said so here, before the walk below meets it as a run of added pairs.)
  const oldPath = new Map(pb);
  for (const [row, path] of pa) {
    if (oldPath.has(row) && oldPath.get(row) !== path) return bad.push(`${file}: an old path changed: row ${row} ${oldPath.get(row)} -> ${path}`);
  }
  let j = 0;
  const folder = folderOf(file);
  for (const [row, path] of pa) {
    if (j < pb.length && pb[j][0] === row && pb[j][1] === path) {
      j += 1;
      continue;
    }
    const module = path.slice(0, path.indexOf(':'));
    if (!registered.has(module)) return bad.push(`${file}: an added pair [${row}, ${path}] is under ${module}, not a module registered since ${since}`);
    if (bound && !(bound[folder] ?? []).includes(module)) return bad.push(`${file}: an added pair [${row}, ${path}] is under ${module}, outside the census' bound for ${folder}`);
    count(addedByModule, module);
    if (!addedByFolder.has(folder)) addedByFolder.set(folder, new Map());
    count(addedByFolder.get(folder), module);
  }
  if (j !== pb.length) return bad.push(`${file}: an old pair is gone or moved ([${pb[j]}])`);
  if (pa.length === pb.length) tally.recordsSame += 1;
  else tally.recordsGrown += 1;
  return true;
}

const SHA = /[0-9a-f]{64}/g;
const NAMED = /[0-9a-f]{16,}(?=\.json)/g;
const mask = (s) => s.replace(SHA, '<sha256>').replace(NAMED, '<hash>');
const tokens = (s) => [...s.matchAll(SHA), ...s.matchAll(NAMED)].map((m) => m[0]);

/** Hash -> file, for the files only one side has (a record named by its hash, `<hex>.json` or `<hex>.json.gz`). */
const byHash = (files) => {
  const map = new Map();
  for (const f of files) {
    const hash = f.match(/([0-9a-f]{16,})\.json(\.gz)?$/)?.[1];
    if (hash) map.set(hash, f);
  }
  return map;
};

/** Two JSON values equal with every hash masked; each pair of strings that differs raw goes to `moved`. */
function sameMasked(a, b, moved, at = '') {
  if (typeof a === 'string' && typeof b === 'string') {
    if (mask(a) !== mask(b)) return `${at}: ${JSON.stringify(a).slice(0, 80)} -> ${JSON.stringify(b).slice(0, 80)}`;
    if (a !== b) moved.push([a, b]);
    return null;
  }
  if (Array.isArray(a) && Array.isArray(b)) {
    if (a.length !== b.length) return `${at}: length ${a.length} -> ${b.length}`;
    for (let i = 0; i < a.length; i += 1) {
      const why = sameMasked(a[i], b[i], moved, `${at}[${i}]`);
      if (why) return why;
    }
    return null;
  }
  if (a && b && typeof a === 'object' && typeof b === 'object' && !Array.isArray(a) && !Array.isArray(b)) {
    const ka = Object.keys(a);
    const kb = Object.keys(b);
    if (ka.length !== kb.length || ka.some((k, i) => mask(k) !== mask(kb[i]))) return `${at}: keys differ`;
    for (let i = 0; i < ka.length; i += 1) {
      if (ka[i] !== kb[i]) moved.push([ka[i], kb[i]]);
      const why = sameMasked(a[ka[i]], b[kb[i]], moved, `${at}.${ka[i]}`);
      if (why) return why;
    }
    return null;
  }
  return Object.is(a, b) || JSON.stringify(a) === JSON.stringify(b) ? null : `${at}: ${JSON.stringify(a)} -> ${JSON.stringify(b)}`;
}

// ---- the run ------------------------------------------------------------------------------------------------------------------------

const inScope = (f) => !only || only.includes(folderOf(f));
const oldSet = new Set(oldFiles.filter(inScope));
const newSet = new Set(newFiles.filter(inScope));
const deleted = [...oldSet].filter((f) => !newSet.has(f));
const added = [...newSet].filter((f) => !oldSet.has(f));
const deletedByHash = byHash(deleted);
const addedByHash = byHash(added);
const paired = new Map();

for (const file of [...oldSet].filter((f) => newSet.has(f)).sort()) {
  const ob = readOld(file);
  const nb = readNew(file);
  const isJson = /\.json(\.gz)?$/.test(file);
  if (!isJson) {
    // a .sha256 file (the hash of an after record) or another text: equal with its hashes masked
    if (Buffer.compare(ob, nb) === 0) continue;
    tally.masked += 1;
    if (mask(text(ob, file).replace(/\r\n/g, '\n')) !== mask(text(nb, file).replace(/\r\n/g, '\n'))) bad.push(`${file}: differs beyond its hashes`);
    else tally.maskedSame += 1;
    continue;
  }
  const ot = text(ob, file);
  const nt = text(nb, file);
  const od = JSON.parse(ot);
  const nd = JSON.parse(nt);
  if (isProbe(od) || isProbe(nd)) {
    if (!isProbe(od) || !isProbe(nd)) bad.push(`${file}: a probe record on one side only`);
    else compareRecord(file, od, nd);
    continue;
  }
  if (isRecord(od)) {
    tally.worlds += 1;
    if (ot !== nt) bad.push(`${file}: a world in the source's format (no tables list) changed`);
    continue;
  }
  if (ot === nt) continue;
  tally.masked += 1;
  const moved = [];
  const why = sameMasked(od, nd, moved);
  if (why) {
    bad.push(`${file}: differs beyond its hashes at ${why}`);
    continue;
  }
  tally.maskedSame += 1;
  for (const [a, b] of moved) {
    const ta = tokens(a);
    const tb = tokens(b);
    for (let i = 0; i < Math.min(ta.length, tb.length); i += 1) {
      const from = deletedByHash.get(ta[i]);
      const to = addedByHash.get(tb[i]);
      if (from && to) paired.set(from, to);
    }
  }
  if (/\/index\.json$/.test(file) && Array.isArray(od.tables?.calls)) notes.push(`${file}: ${od.tables.calls.length} rows, the same by every field but their hashes`);
}

for (const [from, to] of [...paired].sort()) {
  tally.renamed += 1;
  const od = JSON.parse(text(readOld(from), from));
  const nd = JSON.parse(text(readNew(to), to));
  if (!isProbe(od) || !isProbe(nd)) bad.push(`${from} -> ${to}: not two probe records`);
  else compareRecord(`${from} -> ${to}`, od, nd);
}
const pairedTo = new Set(paired.values());
for (const f of deleted) if (!paired.has(f)) bad.push(`${f}: deleted, and no index or golden names its re-record`);
for (const f of added) if (!pairedTo.has(f)) bad.push(`${f}: added, and no index or golden names the record it re-records`);

console.log(`cmprecords: ${oldDir ? oldDir : rev} -> ${tree === REPO ? 'the working tree' : tree}; modules registered since ${since}: ${registered.size} (${[...registered].join(', ')})`);
console.log(`  probe records ${tally.records} (list grown ${tally.recordsGrown}, unchanged ${tally.recordsSame}, ${tally.renamed} of them renamed); worlds in the source's format ${tally.worlds}; other files changed ${tally.masked}, equal but for hashes ${tally.maskedSame}`);
for (const [module, n] of addedByModule) console.log(`  added ${module}: ${n} pairs`);
for (const [folder, modules] of [...addedByFolder].sort()) console.log(`  ${folder}: ${[...modules].map(([m, n]) => `${m} ${n}`).join(', ')}`);
for (const line of notes) console.log(`  ${line}`);
for (const line of bad.slice(0, 40)) console.log(`  BAD ${line}`);
if (bad.length > 40) console.log(`  ... and ${bad.length - 40} more`);
console.log(bad.length ? `cmprecords: ${bad.length} failures` : 'cmprecords: every change is the identity list growing');
process.exit(bad.length ? 1 : 0);
