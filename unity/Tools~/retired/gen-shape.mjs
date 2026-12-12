// The field census and the C# declarations generated from it (unity/ENGINE-DESIGN.md 5.1, slice E0). Node 22, no change to src/:
//
//   node unity/Tools~/gen-shape.mjs            census over the corpus (~4 min), then writes
//     unity/Tools~/probe-fields.json                       the probes' dump list, from EngineState.cs's [Lives] and [Memo]
//     unity/Assets/Hacs/Sim/Core/Engine/shape.json         the census: every class, its fields, what each held; the lists to review
//     unity/Assets/Hacs/Sim/Core/Engine/*.Fields.g.cs      the declarations (World, Fighter, SimEvent, Engine, Memo groups)
//   --only <prefix>[,<prefix>...]  only the corpus fights whose key starts so (a quick look; writes to --out, never over the committed files)
//   --jobs <n>       how many fights run at once (default 3: each fight's process takes up to 4 GB; REVIEW-3 G7)
//   --out <dir>      where to write (default: the paths above)
//   --save-census <file>, --census <file>   keep the census and generate from a kept one (development: needs --out)
//
// The census (probe/census.mjs) walks the probe root `{ world, engine, memo }` (probe/root.mjs) as the corpus fights (probe/corpus.mjs)
// run under the probe hooks, each in a process of its own (probe/censusrun.mjs: at the start and end, every so many steps by the
// fight's size, at phase boundaries, wherever a transient list holds something, and where the world first holds something new).
// Decisions it cannot make are in shape-overrides.mjs (reviewed). What it cannot type is never
// defaulted: a field never seen holding a value, or holding values of more than one kind, is a JsValue (any JS value, lossless) and
// is listed in shape.json (`undecided`, `mixed`) and on stderr. A rerun is byte-identical (the fights are seeded; no dates).

import './probe/register.mjs';
import { fork } from 'node:child_process';
import { existsSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { Census } from '../probe/census.mjs';
import { corpus, loadSource } from '../probe/corpus.mjs';
import { probeFields } from '../probe/probefields.mjs';
import { CHECK, writeGeneratedFile } from '../genfile.mjs';
import { FUNCTION, MIXED, TYPED, anyAttribute, arrayType, assertFixedLength, boolType, dictType, mapType, nullishFlags, numberType, oneKind, setType, sidedType, stringType } from '../jskinds.mjs';
import { holds, parseType, readOwnedClasses } from '../owned.mjs';
import * as OVERRIDES from '../shape-overrides.mjs';

const HERE = join(dirname(fileURLToPath(import.meta.url)), '..'); // (retired/: the paths below are Tools~'s)
const ROOT = join(HERE, '..', '..');
const ENGINE = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', 'Engine');

const argument = (name) => {
  const at = process.argv.indexOf(name);
  return at >= 0 ? process.argv[at + 1] : undefined;
};
const only = argument('--only');
const fromCensus = argument('--census');
const saveCensus = argument('--save-census');
const outDir = argument('--out');
if (only && !outDir) throw new Error('--only writes a partial census: give --out <dir> (the committed files are the whole corpus\'s)');
if (fromCensus && !outDir && !CHECK) throw new Error('--census generates from a kept census: give --out <dir>, or --check (compares with the committed files)');
const out = (...parts) => (outDir ? join(outDir, parts.at(-1)) : join(...parts));
// In the file's own line endings; under --check nothing is written and a stale file fails the run (genfile.mjs).
let stale = false;
const write = (path, text) => {
  if (!writeGeneratedFile(path, text, { generator: 'gen-shape.mjs', label: path.slice(ROOT.length + 1).replace(/\\/g, '/') })) stale = true;
};

// ---- 1. the dump list, from the C# attributes -----------------------------------------------------------------------------------

const FIELDS = probeFields(join(ENGINE, 'EngineState.cs'));
write(out(HERE, 'probe-fields.json'), `${JSON.stringify(FIELDS, null, 2)}\n`);

// ---- 2. the census --------------------------------------------------------------------------------------------------------------

// E4a: each corpus fight runs in a process of its own (probe/censusrun.mjs: what it walks and when), as the oracle forks one per fight,
// `--jobs` at a time (default 3: a process takes up to 4 GB, E4c), the armies first (the longest); the censuses are merged in corpus order
// (Census.merge), so a rerun is byte-identical whatever order the processes end in.
const census = fromCensus ? Census.fromJSON(JSON.parse(readFileSync(fromCensus, 'utf8'))) : new Census();
const ran = [];
if (!fromCensus) {
  const S = await loadSource();
  const fights = corpus(S).filter((fight) => !only || only.split(',').some((prefix) => fight.key.startsWith(prefix)));
  const jobs = Number(argument('--jobs') ?? 3);
  const army = (fight) => (/^(story|battle|scenario|level|custom):/.test(fight.key) ? 0 : 1);
  const order = fights.map((fight, at) => at).sort((a, b) => army(fights[a]) - army(fights[b]) || a - b);
  const results = new Array(fights.length);
  let next = 0;
  let merged = 0;
  const started = Date.now();
  const runOne = (at) => new Promise((resolve, reject) => {
    const child = fork(join(HERE, 'probe', 'censusrun.mjs'), [], { execArgv: ['--max-old-space-size=4096'], stdio: ['ignore', 'inherit', 'inherit', 'ipc'] });
    let answer = null;
    child.on('message', (message) => { answer = message; });
    child.on('error', reject);
    child.on('exit', (code) => (answer ? resolve(answer) : reject(new Error(`census: ${fights[at].key} ended (exit ${code}) without a census`))));
    child.send({ fight: fights[at].key, fields: FIELDS });
  });
  const mergeReady = () => {
    for (; merged < fights.length && results[merged]; merged += 1) {
      const { census: text, ran: one, ms } = results[merged];
      results[merged] = true;
      census.merge(Census.fromJSON(JSON.parse(text)));
      ran.push(one);
      process.stderr.write(`census: ${one.fight} ${one.steps} steps, ${one.walks} walks${one.skippedWalks ? ` (${one.skippedWalks} skipped: a man cut in halves)` : ''}, ${(ms / 1000).toFixed(1)} s [${merged + 1}/${fights.length}, ${Math.round((Date.now() - started) / 1000)} s]\n`);
    }
  };
  const worker = async () => {
    while (next < fights.length) {
      const at = order[next++];
      results[at] = await runOne(at);
      mergeReady();
    }
  };
  await Promise.all(Array.from({ length: Math.min(jobs, fights.length) }, worker));
}

if (fromCensus) ran.push(...JSON.parse(readFileSync(fromCensus, 'utf8')).ran);
if (saveCensus) writeFileSync(saveCensus, JSON.stringify({ ...census.toJSON(), ran }));

// ---- 3. classes: merges, dictionaries, sided ------------------------------------------------------------------------------------

const CORNERS = new Set(['red', 'blue', 'grey']);
const IDENTIFIER = /^[A-Za-z_][A-Za-z0-9_]*$/;
const labelSet = (cls) => new Set(cls.labels);
const hasLabel = (cls, list) => cls.labels.some((label) => list.includes(label));

function rootsByKind(kind) {
  return census.classes().filter((cls) => cls.kind === kind);
}

for (const [a, b] of OVERRIDES.MERGE) {
  const one = rootsByKind('o').find((cls) => labelSet(cls).has(a));
  const two = rootsByKind('o').find((cls) => labelSet(cls).has(b));
  if (!one || !two) {
    if (only) continue;
    throw new Error(`overrides MERGE: ${!one ? a : b} not in the census`);
  }
  census.union(one, two);
}

/** 'hand' | 'dict' | 'sided' | 'record', and why. */
function decide(cls) {
  const hand = cls.labels.find((label) => label in OVERRIDES.HAND_WRITTEN);
  if (hand !== undefined) return { as: 'hand', name: OVERRIDES.HAND_WRITTEN[hand] };
  if (hasLabel(cls, OVERRIDES.RECORDS)) return { as: 'record', why: 'override' };
  if (hasLabel(cls, OVERRIDES.DICTS)) return { as: 'dict', why: 'override' };
  const keys = [...cls.keys.keys()];
  if (keys.some((key) => !IDENTIFIER.test(key))) return { as: 'dict', why: 'a key that is not an identifier' };
  if (keys.length && keys.every((key) => CORNERS.has(key))) return { as: 'dict', why: 'every key a corner' };
  if (keys.length === 2 && cls.keys.has('l') && cls.keys.has('r')) return { as: 'sided', why: 'keys l and r' };
  return { as: 'record' };
}

for (let pass = 0; ; pass += 1) {
  if (pass > 100) throw new Error('census: dictionary merging does not settle');
  const before = census.merges;
  for (const cls of rootsByKind('o')) {
    const verdict = decide(cls);
    if (verdict.as !== 'dict' && verdict.as !== 'sided') continue;
    const slots = [...census.find(cls).keys.values()];
    for (let at = 1; at < slots.length; at += 1) census.mergeSlots(slots[0], slots[at]);
  }
  if (census.merges === before) break;
}

// ---- 4. names, by the structure from the root (breadth first) -------------------------------------------------------------------

const decisions = new Map();
const classInfo = (cls) => {
  cls = census.find(cls);
  if (!decisions.has(cls)) decisions.set(cls, decide(cls));
  return decisions.get(cls);
};
const valueSlotOf = (cls) => census.slot([...cls.keys.values()][0]);

const singular = (word) => (/ies$/.test(word) ? `${word.slice(0, -3)}y` : /(ss|us|is)$/.test(word) ? word : /(x|ch|sh)es$/.test(word) ? word.slice(0, -2) : /s$/.test(word) && word.length > 3 ? word.slice(0, -1) : word);
const pascal = (word) => word.replace(/^[^A-Za-z]+/, '').replace(/^./, (c) => c.toUpperCase());

const names = new Map();
const nameOwner = new Map();
const spaths = new Map();
const owners = new Map();
for (const name of OVERRIDES.RESERVED) nameOwner.set(name, null);
// Every type the hand-written files of Sim/Core declare (a generated class must not take its name: two types of one name in
// two namespaces are ambiguous where both are used), but the Engine partials the generator fills, which only Core/Engine may declare.
const PARTIAL_FILLED = new Set(Object.values(OVERRIDES.NAMES));
const CORE = join(ENGINE, '..');
const clashes = [];
// A5a-null-2b (DECISION-SETTER-LOG): the classes a hand-written partial declares IJsKeyLogged (Engine/JsKeyLog.cs, Engine/WorldOptions.cs),
// each with whether its KeyLog setter hands a new log to KeyMaskFrom (the presence mask rebuilt at attach): their optional fields are generated
// as a storage field and a setter-logged property (section 6).
const keyLogged = new Map();
// (E0's provisional spec types, Specs.Fields.g.cs, are gone in E1: the kinds the table generators own are theirs, OWNED_ELSEWHERE.)
for (const file of readdirSync(CORE, { recursive: true }).filter((name) => name.endsWith('.cs') && !name.endsWith('.Fields.g.cs'))) {
  const text = readFileSync(join(CORE, file), 'utf8');
  for (const match of text.matchAll(/\bpartial\s+class\s+(\w+)\s*:[^{]*\bIJsKeyLogged\b[^{]*\{/g)) {
    const next = text.indexOf('partial class', match.index + match[0].length);
    const body = text.slice(match.index, next < 0 ? text.length : next);
    keyLogged.set(match[1], { file: file.replace(/\\/g, '/'), attaches: /set\s*\{\s*_keyLog\s*=\s*value;\s*KeyMaskFrom\(value\);\s*\}/.test(body) && /partial\s+void\s+KeyMaskFrom\(JsKeyLog\s+log\);/.test(body) });
  }
  const engine = file.startsWith(`Engine${sep}`);
  for (const match of text.matchAll(/\b(?:class|struct|enum|interface|delegate\s+\w+)\s+(\w+)/g)) {
    const bodyModel = match[1] === 'BodyModel' && file.startsWith(`Body${sep}BodyModel`);
    if (PARTIAL_FILLED.has(match[1]) && !engine && !bodyModel) clashes.push(`${match[1]} (Core/${file.replace(/\\/g, '/')})`);
    if (!PARTIAL_FILLED.has(match[1])) nameOwner.set(match[1], null);
  }
}
if (clashes.length) throw new Error(`gen-shape: NAMES gives names other Core files declare (two types of one name): ${clashes.join(', ')}`);
for (const name of Object.values(OVERRIDES.NAMES)) nameOwner.set(name, 'override');
for (const [label, name] of Object.entries(OVERRIDES.HAND_WRITTEN)) nameOwner.set(name, label);

// ---- 4b. kinds another generator owns (OWNED_ELSEWHERE): typed as the owner's class, every key the census saw there checked ----------

const ownerClasses = readOwnedClasses(CORE, Object.values(OVERRIDES.OWNER_FILES).flat());
/** census class -> the owner's C# class name (every class reached from an OWNED_ELSEWHERE place). */
const ownedType = new Map();
/** Every census class at or below an OWNED_ELSEWHERE place (its owner's, so not generated here). */
const owned = new Set();
/** OWNED_ELSEWHERE `like` places: the owner's field (its C# type and [JsAny] hints). */
const ownedLike = new Map();
const ownedFailures = [];
const PATH_TOKENS = /\.([A-Za-z_$][\w$]*)|^([A-Za-z_$][\w$]*)|(\[\])|(<>)|(\{\})|(<key>)/g;
/** The slot a census path names (`world.fighters[].weapon.spec`), from the root; null where the census never went. */
function slotAt(path) {
  let slot = census.root;
  slot = census.slot(slot);
  const rootCls = slot.cls.o && census.find(slot.cls.o);
  let cls = rootCls;
  for (const m of path.matchAll(PATH_TOKENS)) {
    const key = m[1] ?? m[2];
    if (key !== undefined) {
      if (!cls || !cls.keys.has(key)) return null;
      slot = census.slot(cls.keys.get(key));
    } else if (m[3] || m[5]) {
      const holder = census.find(slot.cls[m[3] ? 'a' : 's'] ?? {});
      if (!holder?.elem) return null;
      slot = census.slot(holder.elem);
    } else if (m[4]) {
      const map = slot.cls.m && census.find(slot.cls.m);
      if (map?.mval) slot = census.slot(map.mval);
      else if (slot.cls.o && census.find(slot.cls.o).keys.size) slot = valueSlotOf(census.find(slot.cls.o));
      else return null;
    } else return null;
    cls = slot.cls.o ? census.find(slot.cls.o) : null;
  }
  return slot;
}
// (A face of several classes, ownedUnions, is in the namespace of its classes.)
const nsOf = (owner) => ownerClasses.get(ownedUnions.get(owner)?.[0] ?? owner).ns;
const csName = (owner) => (nsOf(owner) === 'Hacs.Sim' || nsOf(owner) === 'Hacs.Sim.Engine' ? owner : `${nsOf(owner)}.${owner}`);
function checkSlot(slot, type, path, generator, seen) {
  slot = census.slot(slot);
  for (const prim of slot.prims) {
    if (prim === 'null' || prim === 'undefined') {
      if (type.kind === 'scalar' && !type.nullable && type.name !== 'string' && type.name !== 'JsFunction') ownedFailures.push(`${path}: the census saw ${prim}; the owner's ${type.name} (${generator}) cannot hold it`);
      continue;
    }
    if (!holds(type, prim)) ownedFailures.push(`${path}: the census saw a ${prim}; the owner's type (${generator}) is ${JSON.stringify(type)}`);
  }
  for (const [kind, raw] of Object.entries(slot.cls)) {
    const cls = census.find(raw);
    owned.add(cls);
    let as = type;
    if (as.kind === 'jsvalue') {
      const want = kind === 'o' ? ['class', 'tablemap'] : kind === 'a' ? ['array', 'list'] : [];
      as = as.any.find((t) => want.includes(t.kind));
      if (!as) continue; // a JsValue holds any value losslessly (a List<JsValue> or a dictionary of JsValue where no hint names a type)
    }
    if (kind === 'o' && as.kind === 'class') checkClass(cls, as.name, path, generator, seen);
    else if (kind === 'o' && (as.kind === 'tablemap' || as.kind === 'map')) for (const [key, s] of cls.keys) checkSlot(s, as.of, `${path}.${key}`, generator, seen);
    else if ((kind === 'a' && (as.kind === 'array' || as.kind === 'list')) || (kind === 't' && as.kind === 'array')) {
      if (cls.elem && kind === 'a') checkSlot(cls.elem, as.of, `${path}[]`, generator, seen);
    } else if (kind === 'm' && as.kind === 'map' && as.key) {
      // A JS Map (E2: a terrain's grid, cell key -> solids): its keys and values against the owner's OrderedMap<K, V>.
      if (cls.mkey) checkSlot(cls.mkey, as.key, `${path}<key>`, generator, seen);
      if (cls.mval) checkSlot(cls.mval, as.of, `${path}<>`, generator, seen);
    } else ownedFailures.push(`${path}: the census saw a${kind === 'o' ? 'n object' : ` ${{ a: 'n array', t: ' typed array', s: ' Set', m: ' Map' }[kind]}`}; the owner's type (${generator}) is ${JSON.stringify(as)}`);
  }
}
/** E4a: OWNED_ELSEWHERE `{ type, of }` places: the owners' face (an interface) -> its classes, each a table generator's, in [JsAny] order. */
const ownedUnions = new Map();
function checkClass(cls, owner, path, generator, seen) {
  cls = census.find(cls);
  const known = ownedType.get(cls);
  if (known && known !== owner) ownedFailures.push(`${path}: one census class is the owners' ${known} and ${owner}`);
  ownedType.set(cls, owner);
  if (seen.has(`${cls.id}:${owner}`)) return;
  seen.add(`${cls.id}:${owner}`);
  // A face of several owner classes (IBreed: HorseBreed or RobotDog): each key is the first class's that has it.
  const theirs = ownedUnions.has(owner) ? ownedUnions.get(owner).map((name) => ownerClasses.get(name)) : [ownerClasses.get(owner)];
  if (theirs.some((c) => !c)) {
    ownedFailures.push(`${path}: no class ${owner} in ${generator}'s output`);
    return;
  }
  for (const [key, slot] of cls.keys) {
    const field = theirs.map((c) => c.keys.get(key)).find(Boolean);
    if (!field) {
      ownedFailures.push(`${path}.${key}: the census saw this key; ${owner} (${generator}) has no such key`);
      continue;
    }
    checkSlot(slot, parseType(field.type, field.any, ownerClasses.enums), `${path}.${key}`, generator, seen);
  }
}
for (const [path, owned] of Object.entries(OVERRIDES.OWNED_ELSEWHERE)) {
  const slot = slotAt(path);
  if (!slot) {
    if (only) continue;
    throw new Error(`OWNED_ELSEWHERE: ${path} is not in the census`);
  }
  const seen = new Set();
  if (owned.like) {
    const [owner, key] = owned.like.split('.');
    const field = ownerClasses.get(owner)?.keys.get(key);
    if (!field) throw new Error(`OWNED_ELSEWHERE ${path}: no ${owned.like} in ${owned.generator}'s output`);
    ownedLike.set(path, field);
    checkSlot(slot, parseType(field.type, field.any, ownerClasses.enums), path, owned.generator, seen);
    continue;
  }
  if (owned.of) ownedUnions.set(owned.type, owned.of);
  checkSlot(slot, { kind: 'class', name: owned.type }, path, owned.generator, seen);
}
// E4a: a failure OWNER_GAPS lists (reviewed: the owner's generator does not declare it yet) is kept for the review, not thrown; a listed gap
// the census no longer shows (the owner declared it) must be taken out of the list.
const ownerGaps = [];
const gapOf = (failure) => failure.slice(0, failure.indexOf(':'));
for (const failure of ownedFailures.splice(0)) {
  if (gapOf(failure) in OVERRIDES.OWNER_GAPS) ownerGaps.push({ path: gapOf(failure), failure: failure.slice(gapOf(failure).length + 2), why: OVERRIDES.OWNER_GAPS[gapOf(failure)] });
  else ownedFailures.push(failure);
}
if (!only) for (const path of Object.keys(OVERRIDES.OWNER_GAPS)) if (!ownerGaps.some((gap) => gap.path === path)) ownedFailures.push(`${path}: listed in OWNER_GAPS, but the owner's type holds what the census saw (take it out of the list)`);
if (ownedFailures.length) throw new Error(`gen-shape: OWNED_ELSEWHERE subset check: ${ownedFailures.length} census keys or values the owners' types do not hold:\n  ${ownedFailures.join('\n  ')}`);
for (const gap of ownerGaps) process.stderr.write(`gen-shape: owner gap (OWNER_GAPS): ${gap.path}: ${gap.failure}\n`);
for (const [cls, owner] of ownedType) names.set(cls, csName(owner));

// Breadth first within each of the root's subtrees, world's first, then engine's, then memo's: a type the world holds is named
// (and grouped) by its place in the world, not by a memo table keyed by it.
const RANK = { world: 0, engine: 1, memo: 2 };
const queues = [[{ slot: census.root, path: '', owner: null, last: '' }], [], [], []];
const queue = { push: (item) => queues[item.path === '' ? 0 : RANK[item.path.split(/[.<[{]/)[0]] ?? 3].push(item) };
const visitedSlots = new Set();
const order = [];
while (queues.some((q) => q.length)) {
  const { slot: rawSlot, path, owner, last, element } = queues.find((q) => q.length).shift();
  const slot = census.slot(rawSlot);
  if (visitedSlots.has(slot)) continue;
  visitedSlots.add(slot);
  for (const kind of ['o', 'a', 't', 's', 'm']) {
    if (!slot.cls[kind]) continue;
    const cls = census.find(slot.cls[kind]);
    if (spaths.has(cls) || owned.has(cls)) continue;
    spaths.set(cls, path);
    owners.set(cls, owner);
    order.push(cls);
    if (kind === 'o') {
      const info = classInfo(cls);
      if (info.as === 'dict' || info.as === 'sided') {
        if (cls.keys.size) queue.push({ slot: valueSlotOf(cls), path: `${path}<>`, owner, last, element: true });
        continue;
      }
      for (const [key, child] of cls.keys) queue.push({ slot: child, path: path ? `${path}.${key}` : key, owner: cls, last: key });
      continue;
    }
    if (cls.elem) queue.push({ slot: cls.elem, path: `${path}${kind === 's' ? '{}' : '[]'}`, owner, last, element: true });
    if (cls.mkey) queue.push({ slot: cls.mkey, path: `${path}<key>`, owner, last, element: true });
    if (cls.mval) queue.push({ slot: cls.mval, path: `${path}<>`, owner, last, element: true });
  }
  if (slot.cls.o) {
    const cls = census.find(slot.cls.o);
    const info = classInfo(cls);
    if (info.as !== 'record' || names.has(cls) || owned.has(cls)) continue;
    const override = [path, ...cls.labels].map((label) => OVERRIDES.NAMES[label]).find(Boolean);
    let name = override ?? pascal(element ? singular(last) : last);
    if (!override && (nameOwner.has(name) || !name)) {
      const parent = owner ? names.get(census.find(owner)) ?? '' : '';
      name = `${parent}${name}`;
      for (let n = 2; nameOwner.has(name); n += 1) name = `${parent}${pascal(element ? singular(last) : last)}${n}`;
    }
    if (override && nameOwner.get(name) !== 'override') throw new Error(`overrides NAMES: ${name} given twice (${path})`);
    names.set(cls, name);
    nameOwner.set(name, path);
  }
}

for (const cls of order) if (cls.kind === 'o' && classInfo(cls).as === 'hand') names.set(cls, classInfo(cls).name);

// ---- 5. C# types --------------------------------------------------------------------------------------------------------------

// THE RULES (JS kind -> C# type) are jskinds.mjs's, owner 'state': one module with the table generators, so a kind is one type.
const undecided = [];
const mixed = [];
const bothNulls = [];
const typedNotes = [];

const seenOf = (slot) => {
  slot = census.slot(slot);
  const parts = [...slot.prims].sort().map((prim) => (prim === 'number' && slot.integer ? 'number(int)' : prim));
  for (const kind of ['o', 'a', 't', 's', 'm']) {
    if (!slot.cls[kind]) continue;
    const cls = census.find(slot.cls[kind]);
    parts.push(kind === 't' ? [...cls.typed].sort().join('|') : kind === 'o' ? `object:${names.get(cls) ?? classInfo(cls).as}` : { a: 'array', s: 'Set', m: 'Map' }[kind]);
  }
  return parts.join('|');
};

/** The C# type of what a slot holds. `nullable`: the value may be null (an element, or a field seen absent / nullish). */
function typeOf(slot, path, nullable, flags) {
  slot = census.slot(slot);
  const prims = [...slot.prims].filter((prim) => prim !== 'null' && prim !== 'undefined');
  const kinds = Object.keys(slot.cls);
  const nullish = slot.prims.has('null') || slot.prims.has('undefined');
  const maybe = nullable || nullish;
  if (slot.prims.has('null') && slot.prims.has('undefined')) bothNulls.push(path);
  const all = [...prims, ...kinds];
  if (all.length === 0) {
    undecided.push({ path, seen: seenOf(slot) || 'nothing' });
    // Seen only as null: a C#-made object starts null there as the JS does (a JsValue's default is undefined).
    if (slot.prims.has('null') && !slot.prims.has('undefined')) flags.startsNull = true;
    return MIXED;
  }
  if (oneKind(all) === 'mixed') {
    mixed.push({ path, seen: seenOf(slot) });
    for (const kind of kinds) {
      const held = census.find(slot.cls[kind]);
      if (kind === 'o' && names.has(held)) flags.any.add(names.get(held));
    }
    return MIXED;
  }
  const only = all[0];
  if (only === 'function') return FUNCTION;
  if (only === 'number') {
    const int = OVERRIDES.INTS.includes(path);
    if (int && !slot.integer) throw new Error(`overrides INTS: ${path} held a fraction`);
    return numberType({ owner: 'state', nullable: maybe, int }).cs;
  }
  if (only === 'string') return stringType().cs;
  if (only === 'boolean') return boolType({ nullable: maybe }).cs;
  const cls = census.find(slot.cls[only]);
  if (only === 'o') {
    if (owned.has(cls)) {
      if (!names.has(cls)) throw new Error(`gen-shape: ${path} holds a class OWNED_ELSEWHERE gives no type to (list the place, or a \`like\`)`);
      return names.get(cls);
    }
    const info = classInfo(cls);
    if (info.as === 'dict') return dictType(cls.keys.size ? typeOf(valueSlotOf(cls), `${path}<>`, false, flags) : undecidedValue(`${path}<>`), { owner: 'state' });
    if (info.as === 'sided') return sidedType(typeOf(valueSlotOf(cls), `${path}<>`, false, flags));
    return names.get(cls);
  }
  if (only === 't') {
    const typed = [...cls.typed];
    if (typed.length > 1) {
      mixed.push({ path, seen: typed.sort().join('|') });
      return MIXED;
    }
    if (typed[0] === 'Float64Array') flags.f64 = true;
    if (typed[0] === 'Float32Array') flags.f32 = true;
    if (typed[0] === 'Uint8ClampedArray') typedNotes.push(`${path}: Uint8ClampedArray held as byte[] (a loaded one keeps its kind)`);
    return TYPED[typed[0]];
  }
  const element = (part, suffix) => (cls[part] ? typeOf(cls[part], `${path}${suffix}`, false, flags) : undecidedValue(`${path}${suffix}`));
  if (only === 'a') {
    const cs = arrayType(element('elem', '[]'), { owner: 'state', lengthChanged: cls.lengthChanged });
    assertFixedLength(cs, cls.lengthChanged, path);
    return cs;
  }
  if (only === 's') return setType(element('elem', '{}'));
  if (only === 'm') return mapType(element('mkey', '<key>'), element('mval', '<>'));
  throw new Error(`census: unknown kind ${only} at ${path}`);
}

function undecidedValue(path) {
  undecided.push({ path, seen: 'always empty' });
  return MIXED;
}

const addedKeys = [];
const addedOrders = [];
/** A key of shape-overrides ADDED as a field: optional, unless the source's literal always writes it (`present`, E4c). */
const addedField = (key, added) => ({ key, name: pascal(key), type: added.type, attrs: added.present ? [] : ['Js(Optional = true)'], js: added.present ? [] : ['Optional = true'], optional: !added.present, seen: `never (ADDED: ${added.why})`, integer: false, init: '', note: 'COMPILE-ONLY (ADDED): never in the census, so no round trip has checked it' });
/** The LATER and PLACE_TYPES paths the classes below met (one met by none is stale: the run fails). */
const placesMet = new Set();
// E2: the classes seen in more than one key order that their first-seen order does not hold (sourceOrder).
const keyOrderReview = [];
const camel = (name) => name[0].toLowerCase() + name.slice(1);
const classes = [];
for (const cls of order) {
  if (cls.kind !== 'o') continue;
  const info = classInfo(cls);
  if (info.as !== 'record') continue;
  const name = names.get(cls);
  const path = spaths.get(cls);
  const fields = [];
  const used = new Set([name]);
  for (const [key, rawSlot] of cls.keys) {
    const slot = census.slot(rawSlot);
    const fieldPath = path ? `${path}.${key}` : key;
    // (shape-overrides LATER: a key the source adds after making the object, though every object seen had it.)
    const later = fieldPath in OVERRIDES.LATER;
    if (later && slot.present < cls.visits && !only) throw new Error(`overrides LATER: ${fieldPath} is absent in the census now: drop it`);
    const absent = slot.present < cls.visits || later;
    if (later || fieldPath in OVERRIDES.PLACE_TYPES) placesMet.add(fieldPath);
    const flags = { f64: false, f32: false, any: new Set(), startsNull: false };
    // A place OWNED_ELSEWHERE types `like` an owner's field: that field's type and hints; else the census' type by the rules.
    const like = ownedLike.get(fieldPath);
    // (shape-overrides PLACE_TYPES: a place no owner gives one class: its reviewed type.)
    const placed = OVERRIDES.PLACE_TYPES[fieldPath];
    // (probe/census.mjs IDENTITY_PLACES: a by-identity place's objects are held, not classed: PLACE_TYPES types it, and nothing walked there.)
    if (slot.prims.has('held') && !placed) throw new Error(`gen-shape: ${fieldPath} is a by-identity place (census IDENTITY_PLACES): type it in shape-overrides PLACE_TYPES`);
    if (slot.prims.has('held') && Object.keys(slot.cls).length) throw new Error(`gen-shape: ${fieldPath} is a by-identity place, but the census walked a class there (${seenOf(slot)})`);
    let type = placed ? placed.type : like ? like.type : typeOf(slot, fieldPath, absent, flags);
    if (like) for (const t of like.any) flags.any.add(t);
    // (E4c: a PLACE_TYPES JsValue whose objects are a census class: `any` names it, so the codec makes the class, as for a mixed place.)
    if (placed?.any) for (const t of placed.any) flags.any.add(t);
    // A face of several owner classes (IBreed): [JsAny] lists them, so the codec makes the one that binds a row's every key.
    const face = type.replace(/^List<(.*)>$/, '$1');
    if (ownedUnions.has(face)) for (const t of ownedUnions.get(face)) flags.any.add(t);
    // A value the source can leave undefined where the census saw one always (shape-overrides UNDEFINED): nullable, written {u:1}.
    const undefinedToo = OVERRIDES.UNDEFINED[fieldPath];
    if (undefinedToo && !type.endsWith('?') && ['double', 'bool', 'int'].includes(type)) type = `${type}?`;
    let fieldName = OVERRIDES.FIELD_NAMES[fieldPath] ?? pascal(key);
    // A field named as a type would hide the type in the class's own code, but where it is of that type (C#'s Color Color).
    if ((OVERRIDES.RESERVED.includes(fieldName) && type !== fieldName) || used.has(fieldName)) fieldName = `${fieldName}Value`;
    if (flags.f32) {
      if (type !== 'float[]') throw new Error(`gen-shape: a Float32Array inside a collection at ${fieldPath}: not supported by the F32 naming rule`);
      fieldName = `${fieldName}F32`;
    }
    used.add(fieldName);
    const attrs = [];
    const js = [];
    if (camel(fieldName) !== key) js.push(JSON.stringify(key));
    const nulls = [...slot.prims].filter((prim) => prim === 'null' || prim === 'undefined');
    if (undefinedToo && !nulls.includes('undefined')) nulls.push('undefined');
    const nullish = nullishFlags({ absent, nulls });
    if (nullish.optional) js.push('Optional = true');
    if (nullish.undefined) js.push('Undefined = true');
    if (js.length) attrs.push(`Js(${js.join(', ')})`);
    if (flags.f64) attrs.push('F64');
    if (flags.f32) attrs.push('F32');
    if (flags.any.size) attrs.push(anyAttribute([...flags.any]));
    fields.push({ key, name: fieldName, type, attrs, js, optional: nullish.optional, init: flags.startsNull && !absent ? ' = JsValue.Null' : '', seen: seenOf(slot) + (absent ? '|absent' : '') + (undefinedToo ? `|undefined (UNDEFINED: ${undefinedToo})` : ''), integer: slot.prims.has('number') && slot.integer });
  }
  // Keys the corpus never showed there but the source puts there (reviewed, shape-overrides ADDED): optional, of the owner's type.
  for (const [key, added] of Object.entries(OVERRIDES.ADDED[path] ?? {})) {
    if (cls.keys.has(key)) throw new Error(`overrides ADDED: ${path}.${key} is in the census now: drop it from ADDED`);
    // Compile-only: declared so the ported code that reads it compiles; no corpus record holds it, so no round trip has checked it.
    const field = addedField(key, added);
    const at = added.after ? fields.findIndex((f) => f.key === added.after) : fields.length - 1;
    if (at < 0) throw new Error(`overrides ADDED: ${path}.${key} after ${added.after}: no such key`);
    fields.splice(at + 1, 0, field);
    addedKeys.push({ path: `${path}.${key}`, type: added.type, why: added.why, compileOnly: 'until the census sees it' });
  }
  // The declaration order, and [JsKeyOrders]: per kind for KEY_ORDERS classes (events), per shape where the shape gives the order.
  const sourced = OVERRIDES.KEY_ORDERS[path] ? { fields } : sourceOrder(cls, name, path, fields);
  classes.push({ name, path, labels: cls.labels, instances: cls.visits, fields: sourced.fields, orders: keyOrdersOf(cls, path, fields, sourced.byShape) });
}
if (!only) for (const path of [...Object.keys(OVERRIDES.LATER), ...Object.keys(OVERRIDES.PLACE_TYPES)]) if (!placesMet.has(path)) throw new Error(`overrides LATER/PLACE_TYPES: ${path} is no field the census saw (a class's path and key)`);

/**
 * E2: the declaration order ([JsKeys]: the order a new object writes its keys in) for a class whose objects the census saw in more than
 * one key order. Every order seen says each of its keys comes before the ones after it; where no two orders disagree on a pair, one
 * order holds every order seen as a subsequence (the pairs' topological order, ties by first seen): a new object of any shape then writes
 * the source's order (handling.js:87 a bow's `draw, drawEnergy, drawTime`, where :96, met first, has no drawEnergy). Where two orders
 * disagree but each key set (shape) was seen in one order only, the shape gives the order: [JsKeyOrders("")] lists them (`byShape`).
 * Where one key set was seen in two orders, the order is the object's history (the keys set during the fight, in the order they were
 * set), which no declaration can give: the first-seen order stays, and the class is listed for the slice that makes such objects
 * (insertion order kept at run time, as TableRecord.SetKey does). Every class handled here is in review.keyOrders. KEY_ORDERS classes
 * (events) are ordered per kind instead. Returns { fields, byShape }.
 */
function sourceOrder(cls, name, path, fields) {
  const orders = new Map();
  for (const byKind of cls.orders?.values() ?? []) for (const [order, count] of byKind.orders) if (order !== '') orders.set(order, (orders.get(order) ?? 0) + count);
  if (orders.size < 2) return { fields };
  const rank = new Map(fields.map((field, at) => [field.key, at]));
  const held = (order) => order.split(',').every((key, at, keys) => at === 0 || rank.get(keys[at - 1]) < rank.get(key));
  if ([...orders.keys()].every(held)) return { fields };
  // Each key's successors over every order seen; a pair seen both ways is a conflict.
  const after = new Map(fields.map((field) => [field.key, new Set()]));
  for (const order of orders.keys()) {
    const keys = order.split(',');
    for (let i = 0; i < keys.length; i += 1) for (let j = i + 1; j < keys.length; j += 1) after.get(keys[i]).add(keys[j]);
  }
  let conflicts = 0;
  for (const [key, later] of after) for (const other of later) if (after.get(other).has(key)) conflicts += 1;
  const sets = new Map();
  for (const order of orders.keys()) {
    const set = order.split(',').sort().join(',');
    sets.set(set, (sets.get(set) ?? 0) + 1);
  }
  const entry = { name, path, orders: orders.size, keySets: sets.size, keySetsInTwoOrders: [...sets.values()].filter((n) => n > 1).length };
  if (conflicts && entry.keySetsInTwoOrders === 0) {
    keyOrderReview.push({ ...entry, conflictingPairs: conflicts / 2, declared: 'first seen; a new object writes the order of its shape ([JsKeyOrders(""), ...])' });
    return { fields, byShape: true };
  }
  if (conflicts) {
    keyOrderReview.push({ ...entry, conflictingPairs: conflicts / 2, declared: 'first seen (the order is the object\'s history: kept at run time by the slice that makes one)' });
    return { fields };
  }
  const before = new Map(fields.map((field) => [field.key, 0]));
  for (const later of after.values()) for (const key of later) before.set(key, before.get(key) + 1);
  const out = [];
  const left = [...fields];
  while (left.length) {
    const at = left.findIndex((field) => before.get(field.key) === 0);
    const [next] = left.splice(at, 1);
    out.push(next);
    for (const key of after.get(next.key)) before.set(key, before.get(key) - 1);
  }
  keyOrderReview.push({ ...entry, conflictingPairs: 0, declared: 'every order seen, as one (no two disagree)' });
  return { fields: out };
}

/**
 * A class whose key order the source picks by a key's value (shape-overrides KEY_ORDERS: an event's `kind`): per value, every order
 * the census saw, most seen first, each key marked as the source wrote it nullish there (`:u` undefined, `:n` null, `:b` either);
 * [JsKeyOrders] (SnapshotCodec: a new object writes its kind's order). `byShape` (sourceOrder): every order of the class under the kind
 * '' (by no key). Null for any other class.
 */
function keyOrdersOf(cls, path, fields, byShape) {
  const by = OVERRIDES.KEY_ORDERS[path];
  if (!by && !byShape) return null;
  if (!cls.orders) throw new Error(`gen-shape: ${path}: the census has no key orders there (rerun the census)`);
  const marked = (order, nullish) => order.split(',').map((key) => (nullish[key] ? `${key}:${nullish[key][0]}` : key)).join(',');
  const mostSeenFirst = (orders) => [...orders].sort((a, b) => b[1] - a[1] || (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0));
  if (!by) {
    const orders = new Map();
    const nullish = {};
    for (const byKind of cls.orders.values()) {
      for (const [order, count] of byKind.orders) if (order !== '') orders.set(order, (orders.get(order) ?? 0) + count);
      for (const [key, seenAs] of Object.entries(byKind.nullish)) nullish[key] = nullish[key] && nullish[key] !== seenAs ? 'both' : seenAs;
    }
    const out = [];
    for (const [order] of mostSeenFirst(orders)) out.push('', marked(order, nullish));
    return { by: '', pairs: out };
  }
  if (!fields.some((field) => field.key === by)) throw new Error(`gen-shape: KEY_ORDERS ${path} by ${by}: no such key`);
  // E4a: the orders of kinds the corpus never made, from the source's literal (shape-overrides ADDED_KEY_ORDERS), after the census' own.
  const added = OVERRIDES.ADDED_KEY_ORDERS[path] ?? {};
  const out = [];
  for (const kind of [...new Set([...cls.orders.keys(), ...Object.keys(added)])].sort()) {
    const seen = [];
    if (cls.orders.has(kind)) {
      const { orders } = cls.orders.get(kind);
      const nullish = { ...cls.orders.get(kind).nullish };
      // B10b (shape-overrides KIND_UNDEFINED): a key the source can write undefined where the census saw a value only.
      for (const key of Object.keys(OVERRIDES.KIND_UNDEFINED[path]?.[kind] ?? {})) {
        if (nullish[key] === 'undefined' || nullish[key] === 'both') throw new Error(`overrides KIND_UNDEFINED: ${path} ${kind}.${key} is undefined in the census now: drop it`);
        nullish[key] = nullish[key] ? 'both' : 'undefined';
      }
      for (const [order] of mostSeenFirst(orders)) seen.push(marked(order, nullish));
    }
    for (const [order, why] of added[kind] ?? []) {
      const bare = order.replace(/:[unb]/g, '');
      if (seen.some((one) => one.replace(/:[unb]/g, '') === bare)) throw new Error(`overrides ADDED_KEY_ORDERS: ${path} ${kind} ${bare} is in the census now: drop it`);
      seen.push(order);
      addedOrders.push({ path, kind, order, why, compileOnly: 'until the census sees it' });
    }
    for (const order of seen) out.push(kind, order);
  }
  return { by, pairs: out };
}

// A named class the corpus never showed one object of: declared without fields (the hand-written Engine types refer to it), listed
// in review.unseen, and the codec throws on any key it meets in one. A name override that is neither seen nor UNSEEN is an error.
// E4c: an UNSEEN class's keys the source's literal gives (shape-overrides ADDED by its label), in the literal's order: compile-only.
const unseen = [];
const namedSeen = new Set(names.values());
for (const [label, name] of Object.entries(OVERRIDES.NAMES)) {
  if (namedSeen.has(name)) continue;
  const why = OVERRIDES.UNSEEN[label];
  if (!why && !only) throw new Error(`gen-shape: NAMES ${label} (${name}) never seen in the census; say why in shape-overrides UNSEEN, or drop it`);
  process.stderr.write(`gen-shape: ${name} (${label}) never seen: declared without fields (${why})\n`);
  unseen.push({ name, path: label, why });
  const fields = Object.entries(OVERRIDES.ADDED[label] ?? {}).map(([key, added]) => {
    addedKeys.push({ path: `${label}.${key}`, type: added.type, why: added.why, compileOnly: 'until the census sees it' });
    return addedField(key, added);
  });
  classes.push({ name, path: label, labels: [label], instances: 0, fields, unseen: why });
}

// ---- 5b. setter-logged fields (A5a-null-2b, DECISION-SETTER-LOG) ----------------------------------------------------------------
//
// A JS `o.k = v` adds k, last, when o lacks it. A key-logged class's optional field (its key comes with the fight's history) is generated as
// a storage field `Stored<Name>` (the codec binds it by its [Js] key; Copy and the loaders write it) and a property `<Name>` whose setter, on
// a value that is not nullish, logs the key when the presence mask says the log lacks it: the mechanism for every value first write, where
// a hand JsSet beside each was the rule broken twice (W2a's eight keys, A5a-null's 286). Null, `= undefined`, `delete` and the making
// literals stay by hand (JsSet, JsSetUndefined, JsDelete, JsKeysFrom); an object with no key log never logs. The mask follows the log:
// rebuilt when a log is attached (the class's KeyLog setter calls KeyMaskFrom, Engine/JsKeyLog.cs), a bit set where JsSet or
// JsSetUndefined adds the key and cleared where JsDelete removes it (IJsKeyMasked.KeyPresent). shape-overrides SETTER_OPT_OUTS lists the
// key-logged classes left as plain fields, each with its reason.
const STORED = 'Stored';
function setterFields(cls) {
  if (!keyLogged.has(cls.name) || cls.name in OVERRIDES.SETTER_OPT_OUTS) return [];
  return cls.fields.filter((field) => field.optional);
}
for (const cls of classes) {
  const masked = setterFields(cls);
  if (!masked.length) continue;
  const declared = keyLogged.get(cls.name);
  if (!declared.attaches) throw new Error(`gen-shape: ${cls.name} (Core/${declared.file}) is IJsKeyLogged with optional fields: its KeyLog setter must be \`set { _keyLog = value; KeyMaskFrom(value); }\` beside \`partial void KeyMaskFrom(JsKeyLog log);\` (the presence mask follows an attached log), or list it in shape-overrides SETTER_OPT_OUTS`);
  const names = new Set(cls.fields.map((field) => field.name));
  for (const field of masked) if (names.has(`${STORED}${field.name}`)) throw new Error(`gen-shape: ${cls.name}.${field.name}: its storage ${STORED}${field.name} is another field's name`);
}
for (const [name, why] of Object.entries(OVERRIDES.SETTER_OPT_OUTS)) {
  if (!why) throw new Error(`overrides SETTER_OPT_OUTS: ${name} gives no reason`);
  if (!only && !classes.some((cls) => cls.name === name && keyLogged.has(name))) throw new Error(`overrides SETTER_OPT_OUTS: ${name} is no generated key-logged class: drop it`);
}

// ---- 6. output ----------------------------------------------------------------------------------------------------------------

// BodyModel is declared only in Core/Body/BodyModel*.cs (Foundation/RULES.md, the source scan); its namespace stays the stub's.
const BODY = join(ROOT, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', 'Body');
// (E0's provisional Specs.Fields.g.cs is gone: the spec kinds are their table generators', OWNED_ELSEWHERE.)
const GROUPS = [
  { file: 'BodyModel.Fields.g.cs', dir: BODY, match: (path) => path === 'world.fighters[].body' },
  { file: 'Fighter.Fields.g.cs', match: (path) => path.startsWith('world.fighters[]') },
  { file: 'SimEvent.Fields.g.cs', match: (path) => path.startsWith('world.events[]') },
  { file: 'World.Fields.g.cs', match: (path) => path === 'world' || path.startsWith('world.') },
  { file: 'Engine.Fields.g.cs', match: (path) => path.startsWith('engine') },
  { file: 'Memo.Fields.g.cs', match: (path) => path.startsWith('memo') },
];

const fileOf = (cls) => GROUPS.find((group) => group.match(cls.path))?.file ?? (() => { throw new Error(`gen-shape: no file for ${cls.path}`); })();
const xml = (text) => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
for (const group of GROUPS) {
  const lines = [
    '// <auto-generated> by unity/Tools~/gen-shape.mjs from the field census (shape.json, beside this file); decisions in',
    '// unity/Tools~/shape-overrides.mjs. Do not edit: rerun the generator. Each class is a partial: hand-written members go in',
    '// a file of their own (unity/ENGINE-DESIGN.md 5.1). A field\'s type follows design 4.2 from what the census saw there.',
    'using System.Collections.Generic;',
    'using Hacs.Sim.Foundation;',
    '',
    'namespace Hacs.Sim.Engine',
    '{',
  ];
  const members = classes.filter((cls) => fileOf(cls) === group.file);
  members.forEach((cls, index) => {
    if (index > 0) lines.push('');
    const also = cls.labels.filter((label) => label !== cls.path).slice(0, 3);
    if (cls.unseen) lines.push(`    /// <summary>${xml(cls.path)}: never seen in the corpus (${xml(cls.unseen)}). ${cls.fields.length ? `${cls.fields.length} keys from the source's literal (ADDED).` : 'No fields: the codec throws on any key.'}</summary>`);
    else lines.push(`    /// <summary>${xml(cls.path || '(root)')}${also.length ? ` (also ${xml(also.join(', '))})` : ''}: ${cls.fields.length} keys.</summary>`);
    if (OVERRIDES.PROVISIONAL[cls.name]) lines.push(`    // PROVISIONAL until slice E1: ${OVERRIDES.PROVISIONAL[cls.name]}. Only Core/Engine and the tests may name it (ArchitectureTests).`);
    // The order a new object writes its keys in: the census' (SnapshotCodec; partials' declaration order is not defined).
    for (const field of cls.fields) if (!/^[\w$]+$/.test(field.key)) throw new Error(`gen-shape: ${cls.path}.${field.key}: a record key that [JsKeys] cannot list`);
    if (cls.fields.length) lines.push(`    [JsKeys("${cls.fields.map((field) => field.key).join(',')}")]`);
    if (cls.orders) {
      lines.push(`    [JsKeyOrders("${cls.orders.by}",`);
      for (let i = 0; i < cls.orders.pairs.length; i += 2) lines.push(`        "${cls.orders.pairs[i]}", "${cls.orders.pairs[i + 1]}"${i + 2 < cls.orders.pairs.length ? ',' : ')]'}`);
    }
    const masked = setterFields(cls);
    lines.push(`    public sealed partial class ${cls.name}${masked.length ? ' : IJsKeyMasked' : ''}`);
    lines.push('    {');
    for (const field of cls.fields) {
      if (field.note) lines.push(`        // ${field.note}`);
      const at = masked.indexOf(field);
      if (at < 0) {
        lines.push(`        ${field.attrs.length ? `[${field.attrs.join(', ')}] ` : ''}public ${field.type} ${field.name}${field.init};`);
        continue;
      }
      // The storage (the codec's, Copy's and the loaders', keylog-scan forbids it elsewhere): its [Js] names the key, as the field it was did.
      const attrs = field.attrs.map((attr) => (/^Js\(/.test(attr) ? `Js(${[JSON.stringify(field.key), ...field.js.filter((part) => !part.startsWith('"'))].join(', ')})` : attr));
      const mask = `_jsKeyMask${at >> 5}`;
      const bit = `0x${((1 << (at & 31)) >>> 0).toString(16).padStart(8, '0')}u`;
      const valued = field.type === 'JsValue' ? '!value.IsNullish' : 'value is not null';
      lines.push(`        [${attrs.join(', ')}] public ${field.type} ${STORED}${field.name}${field.init};`);
      lines.push(`        public ${field.type} ${field.name} { get => ${STORED}${field.name}; set { ${STORED}${field.name} = value; if (${valued} && (${mask} & ${bit}) == 0) JsKeyAdded(ref ${mask}, ${bit}, "${field.key}"); } }`);
    }
    if (masked.length) {
      const words = Array.from({ length: (masked.length + 31) >> 5 }, (_, w) => `_jsKeyMask${w}`);
      lines.push('');
      lines.push(`        // The presence mask (DECISION-SETTER-LOG): bit i of word i / 32 is the i-th optional key above, set while the key log holds it.`);
      lines.push(`        private uint ${words.join(', ')};`);
      lines.push('');
      lines.push('        partial void KeyMaskFrom(JsKeyLog log)');
      lines.push('        {');
      lines.push(`            ${words.map((word) => `${word} = 0;`).join(' ')}`);
      lines.push('            if (log == null) return;');
      lines.push('            for (int i = 0; i < log.Count; i++) ((IJsKeyMasked)this).KeyPresent(log.KeyAt(i), true);');
      lines.push('        }');
      lines.push('');
      lines.push('        void IJsKeyMasked.KeyPresent(string key, bool present)');
      lines.push('        {');
      lines.push('            switch (key)');
      lines.push('            {');
      masked.forEach((field, at) => {
        const mask = `_jsKeyMask${at >> 5}`;
        const bit = `0x${((1 << (at & 31)) >>> 0).toString(16).padStart(8, '0')}u`;
        lines.push(`                case "${field.key}": if (present) ${mask} |= ${bit}; else ${mask} &= ~${bit}; return;`);
      });
      lines.push('            }');
      lines.push('        }');
      lines.push('');
      lines.push('        private void JsKeyAdded(ref uint mask, uint bit, string key)');
      lines.push('        {');
      lines.push('            if (_keyLog == null) return;');
      lines.push('            _keyLog.Added(key);');
      lines.push('            mask |= bit;');
      lines.push('        }');
    }
    lines.push('    }');
  });
  lines.push('}', '');
  write(out(group.dir ?? ENGINE, group.file), lines.join('\n'));
}

const sharedList = [...census.shared].map(([places, refs]) => ({ places, refs })).sort((a, b) => (a.places < b.places ? -1 : a.places > b.places ? 1 : 0));
const fieldCount = classes.reduce((sum, cls) => sum + cls.fields.length, 0);
const typeCounts = {};
for (const cls of classes) for (const field of cls.fields) typeCounts[field.type] = (typeCounts[field.type] ?? 0) + 1;
// Provisional types (a generated stand-in for a type another slice owns, shape-overrides PROVISIONAL): no file outside Core/Engine
// and the tests may name one (ArchitectureTests reads this list). E1 left none: the spec kinds are their owners'.
const provisional = classes.filter((cls) => OVERRIDES.PROVISIONAL[cls.name]).map((cls) => cls.name);
const shape = {
  version: 1,
  provisional: { types: provisional, owners: {} },
  source: 'unity/Tools~/gen-shape.mjs (census of the probe root over the corpus; decisions in unity/Tools~/shape-overrides.mjs)',
  frozen: '515af919',
  corpus: ran,
  totals: {
    walks: census.walks,
    objectsInTheLargestWalk: census.objectsPerWalk,
    generatedClasses: classes.length,
    fields: fieldCount,
    dictionaries: order.filter((cls) => cls.kind === 'o' && classInfo(cls).as === 'dict').length,
    sided: order.filter((cls) => cls.kind === 'o' && classInfo(cls).as === 'sided').length,
    undecided: undecided.length,
    mixed: mixed.length,
    nullAndUndefined: bothNulls.length,
    unseen: unseen.length,
    added: addedKeys.length,
    sharedPlaces: sharedList.length,
    fieldTypes: Object.fromEntries(Object.entries(typeCounts).sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0))),
  },
  review: {
    undecided,
    mixed,
    nullAndUndefined: bothNulls,
    typed: typedNotes,
    dictionaries: order.filter((cls) => cls.kind === 'o' && classInfo(cls).as === 'dict').map((cls) => ({ path: spaths.get(cls), why: classInfo(cls).why, keysSeen: cls.keys.size })),
    emptyRecords: classes.filter((cls) => cls.fields.length === 0 && !cls.unseen).map((cls) => cls.path),
    unseen,
    added: addedKeys,
    addedKeyOrders: addedOrders,
    later: Object.entries(OVERRIDES.LATER).map(([path, why]) => ({ path, why })),
    placeTypes: Object.entries(OVERRIDES.PLACE_TYPES).map(([path, placed]) => ({ path, type: placed.type, why: placed.why })),
    // The places typed by the kinds' owners (the subset check passed: every key the census saw there is the owner's).
    ownedElsewhere: Object.entries(OVERRIDES.OWNED_ELSEWHERE).map(([path, owned]) => ({ path, owner: owned.type ?? owned.like, generator: owned.generator, why: owned.why })),
    ownerGaps,
    // E2: the classes seen in key orders their first-seen order does not hold: declared in one order holding them all, or (pairs seen both
    // ways) left first-seen, the order being the object's history (sourceOrder).
    keyOrders: keyOrderReview,
    // The walks the census skipped: a man cut through the trunk is two halves, each Object.create(him) (physics.js:9996), which no
    // snapshot holds (simsnapshot.js:60 throws; PARITY source findings). What the halves hold is not in the census.
    halved: ran.filter((fight) => fight.skippedWalks).map((fight) => ({ fight: fight.fight, skippedWalks: fight.skippedWalks, why: 'a man cut in halves (physics.js:9996 trunkHalf, Object.create)' })),
  },
  shared: sharedList,
  classes: classes.map((cls) => ({ name: cls.name, path: cls.path, labels: cls.labels.slice(0, 8), instances: cls.instances, fields: cls.fields.map((field) => ({ key: field.key, name: field.name, type: field.type, seen: field.seen })) })),
};
write(out(ENGINE, 'shape.json'), `${JSON.stringify(shape, null, 1)}\n`);
process.stderr.write(`gen-shape: ${classes.length} classes, ${fieldCount} fields; ${undecided.length} undecided and ${mixed.length} mixed (JsValue, listed in shape.json review); ${bothNulls.length} seen both null and undefined; ${sharedList.length} shared places; ${owned.size} census classes owned elsewhere${CHECK ? (stale ? ' (check: OUT OF DATE)' : ' (check: up to date)') : ''}\n`);
// A generated file of this run's that no group writes any more (E0's Specs.Fields.g.cs): deleted, or under --check a failure.
for (const gone of ['Specs.Fields.g.cs']) {
  const path = out(ENGINE, gone);
  if (!existsSync(path)) continue;
  if (CHECK) {
    console.error(`gen-shape.mjs --check: ${gone} is no longer generated (run node unity/Tools~/gen-shape.mjs)`);
    stale = true;
  } else {
    rmSync(path);
    if (existsSync(`${path}.meta`)) rmSync(`${path}.meta`);
  }
}
if (stale) process.exit(1);
