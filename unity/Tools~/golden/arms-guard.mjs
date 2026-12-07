// Golden for the armour a blow meets (REVIEW-2's F3): physics.js protectionAt :969, armourPieceAt :1016 and wornProtection :1086, pure
// functions of a man's kit, swept over every kit of the pack, every place on him and every state of wear, with no fight.
//
//   node unity/Tools~/golden/arms-guard.mjs   -> unity/Assets/Hacs/Sim/Tests/Golden/arms-guard.json (a rerun is byte-identical)
//
// The sweep:
//  - kits: every OUTFITS design worn by a man (d:kind:design) and by a woman (f:, her feet and height: outfits-fns.mjs's), every roster
//    warrior (p:preset, body.js PRESETS through normaliseInputs), and the helm and arm slots over outfits-fns.mjs's slot kits (h:kind:helm
//    and a:kind:arm for every choice and 'none', ha: a helm and an arm piece, bb: bare head and arms, u:kind:layer for each UNDER_ARMOUR
//    layer): the kits a man can field. (outfits-fns.mjs's 'own' slot is d:kind:0 again, its 'nope' and edge inputs no kit.) Each kit is
//    gearTraits(inputs), made once, and every call below is made on it in this order, as a fight asks a man's one kit (its coverage cached).
//  - places: every capsule key (physics.js STRUCK), each with `along` absent (the part as a whole), 0.1, 0.5 and 0.95 (past the hand's
//    and the foot's start, ARMOUR_COVER handFrom 0.85 and footFrom 0.94).
//  - for each kit, key and along: protectionAt(gear, key[, along]); armourPieceAt(gear, key, along); and wornProtection(gear, key, p, worn)
//    with p that protectionAt's result (as physics.js:10516 passes it) and worn each of WORN (armourWornAt's shape: whole, 0.95 left, 0.5
//    left, the piece gone).
// Nothing is thinned: every call of the product is kept. Results are kept once each (`results`, in the order first met) and each kit's
// calls name theirs by index, cell (key index * 4 + along index) by cell: `protectionAt`, `exit` (the exit of kitGuardAt the call left
// by, an index of `exits`), `armourPieceAt`, and `worn0` .. `worn3` (wornProtection with WORN[i]).
//
// How: physics.js loaded under arms-guard-hooks.mjs (hash-checked; in memory, nothing written to src/): each exit of kitGuardAt names
// itself, and the private wornProtection is handed out, the source's own function.
//
// Encoding (outfits-fns.mjs's, so every result's keys are checked in order): a number is f64 "<JS text> <bits hex>"; a string itself;
// true/false; null; undefined {"u":0}; a fresh object {"o":{key: value, ...}} in Object.keys order; an object of the kit's own by
// reference {"=":"<path>"} (its first path from gearTraits's result, "protection/bullet", "protection/regions"); wornProtection's
// argument handed back {"=":"argument"}. Inputs as outfits-fns.mjs writes them (OutfitInputs.From reads them).
// `counts`: the calls by function and by branch (protectionAt by kitGuardAt's exit, from the hooks; the others read off their arguments
// and the kit's coverage), and the exits no call reached.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { register } from 'node:module';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`arms-guard golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

register('./arms-guard-hooks.mjs', import.meta.url, { data: { repoRoot: root } });
const P = await load('src/physics.js');
const O = await load('src/outfits.js');
const { PRESETS, normaliseInputs } = await load('src/body.js');
const { ARMOUR_COVER } = await load('src/coverage.js');
const { wornProtection } = globalThis.__hacsGuard ?? {};
if (typeof wornProtection !== 'function') throw new Error('arms-guard: the hooks did not hand out wornProtection');

const STRUCK = ['head', 'trunk', 'lForearm', 'rForearm', 'lUpperArm', 'rUpperArm', 'lThigh', 'rThigh', 'lShank', 'rShank'];
const ALONGS = [undefined, 0.1, 0.5, 0.95];
const WORN = [{ keep: 1, gape: 0, gone: false }, { keep: 0.95, gape: 0, gone: false }, { keep: 0.5, gape: 0, gone: false }, { keep: 0, gape: 0, gone: true }];
const EXITS = ['handCover', 'namedUndrawn', 'footBare', 'unarmoured', 'coveredStuff', 'kitItself', 'kitDeflects', 'ownNamed', 'ownRegion'];

// ---- the kits ---------------------------------------------------------------------------------------------------------------------------
const KINDS = O.OUTFIT_KEYS;
const designsOf = (kind) => O.OUTFITS[kind].designs.map((_, index) => index);
const HELMS = O.helmChoices();
const ARMS = O.armChoices();
const armOpen = KINDS.find((kind) => O.armSlotOpen(kind, 0));
const KITS = [];
const add = (name, inputs) => KITS.push({ name, inputs });
for (const kind of KINDS) for (const design of designsOf(kind)) add(`d:${kind}:${design}`, { outfit: { kind, design } });
for (const kind of KINDS) for (const design of designsOf(kind)) add(`f:${kind}:${design}`, { outfit: { kind, design }, sex: 'female', heightCm: 162 });
for (const preset of Object.keys(PRESETS)) add(`p:${preset}`, normaliseInputs(structuredClone(PRESETS[preset])));
// (outfits-fns.mjs's SLOT_KINDS, as it lists them.)
const SLOT_KINDS = ['knight', 'boxing', 'samurai', 'ashigaru', 'mingBrigandine', 'hoplomachus', 'gothicKnight', 'robot', 'janissary', 'bayara', armOpen]
  .filter((kind, index, list) => O.OUTFITS[kind] && list.indexOf(kind) === index);
for (const kind of SLOT_KINDS) {
  for (const key of ['none', ...HELMS.map((each) => each.key)]) {
    const inputs = { outfit: { kind, design: 0 } };
    O.setHelmSlot(inputs, key);
    add(`h:${kind}:${key}`, inputs);
  }
  for (const key of ['none', ...ARMS.map((each) => each.key)]) {
    const inputs = { outfit: { kind, design: 0 } };
    O.setArmSlot(inputs, key);
    add(`a:${kind}:${key}`, inputs);
  }
  add(`ha:${kind}`, { outfit: { kind, design: 0, helm: { kind: HELMS[3].kind, design: HELMS[3].design }, arms: { kind: ARMS[2].kind, design: ARMS[2].design } } });
  add(`bb:${kind}`, { outfit: { kind, design: 0, bareHead: true, bareArms: true } });
  for (const under of Object.keys(O.UNDER_ARMOUR)) add(`u:${kind}:${under}`, { outfit: { kind, design: 0, under } });
}
if (new Set(KITS.map((kit) => kit.name)).size !== KITS.length) throw new Error('arms-guard: two kits of one name');

// ---- encoding ---------------------------------------------------------------------------------------------------------------------------
const F64 = /^\S+ [0-9a-f]{16}$/;

/** Every object of the kit (gearTraits's result) by its first path, breadth first in Object.keys order. */
function pathsOf(gear) {
  const paths = new Map();
  const queue = Object.keys(gear).map((key) => [key, gear[key]]);
  while (queue.length) {
    const [path, x] = queue.shift();
    if (x === null || typeof x !== 'object' || paths.has(x)) continue;
    paths.set(x, path);
    for (const key of Object.keys(x)) queue.push([`${path}/${key}`, x[key]]);
  }
  return paths;
}

function enc(x, paths, argument = null) {
  if (x === undefined) return { u: 0 };
  if (x === null) return null;
  switch (typeof x) {
    case 'number': return f64(x);
    case 'boolean': return x;
    case 'string':
      if (F64.test(x)) throw new Error(`a string that reads as a number: ${x}`);
      return x;
    case 'object': {
      if (argument !== null && x === argument) return { '=': 'argument' };
      const path = paths?.get(x);
      if (path !== undefined) return { '=': path };
      if (Array.isArray(x)) {
        if (paths !== null) throw new Error('arms-guard: an array in a result');
        return x.map((each) => enc(each, null));
      }
      return { o: Object.fromEntries(Object.keys(x).map((key) => [key, enc(x[key], paths)])) };
    }
    default: throw new Error(`a ${typeof x} in a result`);
  }
}

const RESULTS = [];
const RESULT_AT = new Map();
function resultIndex(encoded) {
  const text = JSON.stringify(encoded);
  let at = RESULT_AT.get(text);
  if (at === undefined) {
    at = RESULTS.length;
    RESULTS.push(encoded);
    RESULT_AT.set(text, at);
  }
  return at;
}

// ---- the branches, for the counts -------------------------------------------------------------------------------------------------------
const partOf = (key) => key.replace(/^[lr](?=[A-Z])/, '');
const nameOf = (part) => (part === 'trunk' ? 'trunk' : part[0].toLowerCase() + part.slice(1));
const sideOf = (key) => (/^[lr](?=[A-Z])/.test(key) ? key[0] : 'l');

/** armourPieceAt's branch: its first line, no coverage of the part (unknown, or none of it drawn), a piece, or none over the place. */
function pieceBranch(gear, key, along, piece) {
  const part = partOf(key);
  if (part === 'head' || part === 'Hand' || along == null) return 'early';
  if (!gear.coverCache?.[sideOf(key)]?.[nameOf(part)]) return 'noCover';
  return piece ? 'piece' : 'none';
}

/** wornProtection's branch: the argument handed back, the head's piece gone, a piece gone over the layer under it or over nothing, worn (its edge's glance kept or lost). */
function wornBranch(gear, key, worn) {
  if (worn.keep >= 1 && !worn.gone) return 'argument';
  const part = partOf(key);
  if (worn.gone) {
    if (part === 'head') return 'goneHead';
    return gear.under?.covers?.includes(part === 'trunk' ? 'torso' : part) ? (gear.under.regions?.[part === 'trunk' ? 'torso' : part] ? 'goneUnderRegion' : 'goneUnder') : 'goneBare';
  }
  return worn.keep > 0.9 ? 'wornGlances' : 'wornNoGlance';
}

// ---- the sweep --------------------------------------------------------------------------------------------------------------------------
const counts = { kits: KITS.length, protectionAt: {}, protectionAtStuff: {}, armourPieceAt: {}, wornProtection: {} };
const tally = (group, branch) => (counts[group][branch] = (counts[group][branch] ?? 0) + 1);
for (const name of EXITS) counts.protectionAt[name] = 0;
let exits = [];
globalThis.__hacsGuardExit = (name) => exits.push(name);

const kits = KITS.map(({ name, inputs }) => {
  const gear = O.gearTraits(structuredClone(inputs));
  const paths = pathsOf(gear);
  const row = { name, inputs: enc(inputs, null), protectionAt: [], exit: [], armourPieceAt: [], worn0: [], worn1: [], worn2: [], worn3: [] };
  for (const key of STRUCK) {
    for (const along of ALONGS) {
      exits = [];
      const protection = along === undefined ? P.protectionAt(gear, key) : P.protectionAt(gear, key, along);
      if (exits.length !== 1) throw new Error(`arms-guard: ${name} ${key} ${along}: kitGuardAt left by ${exits.length} exits`);
      row.protectionAt.push(resultIndex(enc(protection, paths)));
      row.exit.push(EXITS.indexOf(exits[0]));
      tally('protectionAt', exits[0]);
      tally('protectionAtStuff', Object.prototype.hasOwnProperty.call(protection, 'stuff') ? 'stuff' : 'noStuff');
      exits = null;
      const piece = along === undefined ? P.armourPieceAt(gear, key) : P.armourPieceAt(gear, key, along);
      row.armourPieceAt.push(resultIndex(enc(piece, paths)));
      tally('armourPieceAt', pieceBranch(gear, key, along, piece));
      WORN.forEach((worn, at) => {
        const left = wornProtection(gear, key, protection, { ...worn });
        row[`worn${at}`].push(resultIndex(enc(left, paths, protection)));
        tally('wornProtection', wornBranch(gear, key, worn));
      });
      exits = [];
    }
  }
  if (Object.keys(gear).includes('coverCache')) throw new Error('arms-guard: coverCache became enumerable');
  return row;
});
counts.unreached = EXITS.filter((name) => counts.protectionAt[name] === 0);

writeGolden('arms-guard', {
  keys: STRUCK,
  alongs: ALONGS.map((along) => enc(along, null)),
  worn: WORN.map((worn) => enc(worn, null)),
  exits: EXITS,
  handFrom: f64(ARMOUR_COVER.handFrom),
  footFrom: f64(ARMOUR_COVER.footFrom),
  counts,
  results: RESULTS,
  kits,
});
console.log(`arms-guard: ${KITS.length} kits, ${KITS.length * STRUCK.length * ALONGS.length} places, ${RESULTS.length} distinct results`);
console.log(JSON.stringify(counts));
