// Golden data for the functions of src/outfits.js (slice C6b.2): node unity/Tools~/golden/outfits-fns.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/outfits-fns.json
// Every export (and through them the private wornHelm, helmPiece, ownHelmet, gapsWithHelm, helmetHoldOf, helmFaceOf, armedBy,
// gapsWithArms, armedCard, paintedLook, finishedLook, tempered, patchedProtection ...), run by the real module over every table entry it
// applies to (every outfit and design, every set, every helm and arm choice, every preset's inputs) and over the edges a JS caller can
// pass (undefined, null, unknown kinds and keys, designs out of range or not whole, a slot naming no kit).
//
// Encoding (generic, so every returned object's keys are checked in order):
//   a number is f64 "<JS text> <bits hex>"; a string is itself (none in the data looks like an f64); true/false; null;
//   undefined is {"u":0}; an array is a JSON array; a fresh object is {"o":{key: value, ...}} in Object.keys order;
//   an object the module hands out by reference is {"=":"<name>"}: a table object by its path from an exported table
//   ("OUTFITS/knight/designs/0/head"; the first path a walk of the tables in ROOTS order finds), or a per-process object of the
//   module by its memo's name ("spec:<kind>/<key>" setSpec, "sets:<kind>" outfitSets, "arm:<kind>/<design>" armPieceOf,
//   "helmChoices", "armChoices", "NO_HELMET", "NO_ARMS", "NO_PROTECTION/bullet", and the paths under them). The C# resolves the name and
//   compares by reference.
// The memos' own contents are written out once (`memo`), each by value down to the objects it holds of another's.
// ARMOR_KINDS's pieces (an arm piece's `table`) are by value: the C# holds them as data nodes.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`outfits-fns golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const O = await load('src/outfits.js');
const S = await load('src/outfitsets.js');
const { ARMOR_KINDS } = await load('src/armourkinds.js');
const { PRESETS, normaliseInputs } = await load('src/body.js');
const { seededRandom } = await load('src/physics.js');

const outfitsText = readFileSync(join(root, 'src', 'outfits.js'), 'utf8').replace(/\r\n/g, '\n');
function privateConst(name) {
  const match = outfitsText.match(new RegExp(`^const ${name} = (.*);$`, 'm'));
  if (!match) throw new Error(`no one-line const ${name}`);
  return new Function(`"use strict"; return (${match[1]});`)();
}

// ---- the per-process objects, made first (the memos fill as the functions run) ----------------------------------------------------------
const KINDS = O.OUTFIT_KEYS;
const designsOf = (kind) => O.OUTFITS[kind].designs.map((_, index) => index);
for (const kind of KINDS) for (const set of O.outfitSets(kind)) O.setSpec(kind, set.key);
for (const kind of KINDS) for (const design of designsOf(kind)) O.armPieceOf(kind, design);
const HELMS = O.helmChoices();
const ARMS = O.armChoices();
const NO_HELMET = O.gearTraits({ outfit: { kind: 'knight', design: 0, bareHead: true } }).helmet;
const armOpen = KINDS.find((kind) => O.armSlotOpen(kind, 0));
const NO_ARMS = O.armSlotPieces({ outfit: { kind: armOpen, design: 0, bareArms: true } }).worn;
// NO_PROTECTION's `bullet` goes out by reference wherever a kit with no protection of its own (or none naming a bullet) is spread over it
// (`{ ...NO_PROTECTION, ...spec.protection }`): the one object in every such result.
const NO_PROTECTION_BULLET = O.gearTraits({ outfit: { kind: 'boxing', design: 0 } }).protection.bullet;
if (NO_PROTECTION_BULLET !== O.gearTraits({ outfit: { kind: 'casual', design: 0 } }).protection.bullet
  || JSON.stringify(NO_PROTECTION_BULLET) !== JSON.stringify(privateConst('NO_PROTECTION').bullet)) throw new Error('NO_PROTECTION.bullet not found');

// ---- the registry: every object the module may hand out by reference, by name ------------------------------------------------------------
const NAMES = new Map();
const VALUE_ONLY = new Set();
(function byValue(x) {
  if (x === null || typeof x !== 'object' || VALUE_ONLY.has(x)) return;
  VALUE_ONLY.add(x);
  for (const key of Object.keys(x)) byValue(x[key]);
})(ARMOR_KINDS);
function walk(name, x) {
  if (x === null || typeof x !== 'object' || VALUE_ONLY.has(x) || NAMES.has(x)) return;
  NAMES.set(x, name);
  for (const key of Object.keys(x)) {
    if (key.includes('/')) throw new Error(`a key with a slash: ${name} ${key}`);
    walk(`${name}/${key}`, x[key]);
  }
}
const ROOTS = {
  OUTFITS: O.OUTFITS, HELMETS: O.HELMETS, UNDER_ARMOUR: O.UNDER_ARMOUR, HAND_COVERS: O.HAND_COVERS, FOOT_COVERS: O.FOOT_COVERS, MOVEMENT: O.MOVEMENT,
  HEADGEAR: O.HEADGEAR, FACTIONS: O.FACTIONS, ARMOUR_METALS: O.ARMOUR_METALS, STEEL_FINISHES: O.STEEL_FINISHES, ARMOUR_DECOR: O.ARMOUR_DECOR, RAGS: O.RAGS,
  ARM_SLOT: O.ARM_SLOT, ARMOUR_TIERS: O.ARMOUR_TIERS, OUTFIT_KEYS: O.OUTFIT_KEYS, PICKABLE_OUTFIT_KEYS: O.PICKABLE_OUTFIT_KEYS, FACTION_KEYS: O.FACTION_KEYS,
  CLOTH_COLORS: O.CLOTH_COLORS, OUTFIT_SETS: S.OUTFIT_SETS, OUTFIT_BLURBS: S.OUTFIT_BLURBS, HELM_NAMES: S.HELM_NAMES, ARM_NAMES: S.ARM_NAMES,
};
for (const [name, table] of Object.entries(ROOTS)) walk(name, table);
const MEMO = [];
const memo = (name, x) => {
  if (NAMES.has(x)) return;
  MEMO.push([name, x]);
  walk(name, x);
};
for (const kind of KINDS) memo(`sets:${kind}`, O.outfitSets(kind));
for (const kind of KINDS) for (const set of O.outfitSets(kind)) memo(`spec:${kind}/${set.key}`, O.setSpec(kind, set.key));
for (const kind of KINDS) for (const design of designsOf(kind)) memo(`arm:${kind}/${design}`, O.armPieceOf(kind, design));
memo('helmChoices', HELMS);
memo('armChoices', ARMS);
memo('NO_HELMET', NO_HELMET);
memo('NO_ARMS', NO_ARMS);
memo('NO_PROTECTION/bullet', NO_PROTECTION_BULLET);

// ---- encoding -----------------------------------------------------------------------------------------------------------------------------
const F64 = /^\S+ [0-9a-f]{16}$/;
function enc(x, owner = null) {
  if (x === undefined) return { u: 0 };
  if (x === null) return null;
  switch (typeof x) {
    case 'number': return f64(x);
    case 'boolean': return x;
    case 'string':
      if (F64.test(x)) throw new Error(`a string that reads as a number: ${x}`);
      return x;
    case 'object': {
      const name = NAMES.get(x);
      if (name !== undefined && !(owner !== null && (name === owner || name.startsWith(`${owner}/`)))) return { '=': name };
      if (Array.isArray(x)) return x.map((each) => enc(each, owner));
      return { o: Object.fromEntries(Object.keys(x).map((key) => [key, enc(x[key], owner)])) };
    }
    default: throw new Error(`a ${typeof x} in a result`);
  }
}
const run = (fn) => {
  try {
    return { r: enc(fn()) };
  } catch (error) {
    return { threw: error.constructor.name };
  }
};
// Inputs are written as they are (a plain object), so the C# builds the same.
const inputsOut = (inputs) => enc(inputs);

const out = {};
out.memo = MEMO.map(([name, x]) => ({ name, value: enc(x, name) }));
out.constants = {
  gauntlets: Object.entries(privateConst('GAUNTLETS')),
  helmSlotMinKg: f64(privateConst('HELM_SLOT_MIN_KG')),
  helmSlotBodyKg: f64(privateConst('HELM_SLOT_BODY_KG')),
  heelSoleBelowAnkle: f64(privateConst('HEEL_SOLE_BELOW_ANKLE')),
  footPerMetre: f64(privateConst('FOOT_PER_METRE')),
  noProtection: enc(privateConst('NO_PROTECTION')),
  noHelmet: enc(privateConst('NO_HELMET')),
};

// ---- the inputs: every design, worn by a man and a woman; every preset; every helm and arm in the slots; the finishes, paint, layers,
// a man's own figures, and the edges --------------------------------------------------------------------------------------------------------
const CASES = [];
const add = (name, inputs) => CASES.push({ name, inputs });
for (const kind of KINDS) for (const design of designsOf(kind)) add(`d:${kind}:${design}`, { outfit: { kind, design } });
for (const kind of KINDS) for (const design of designsOf(kind)) add(`f:${kind}:${design}`, { outfit: { kind, design }, sex: 'female', heightCm: 162 });
for (const preset of Object.keys(PRESETS)) add(`p:${preset}`, normaliseInputs(structuredClone(PRESETS[preset])));
const SLOT_KINDS = ['knight', 'boxing', 'samurai', 'ashigaru', 'mingBrigandine', 'hoplomachus', 'gothicKnight', 'robot', 'janissary', 'bayara', armOpen]
  .filter((kind, index, list) => O.OUTFITS[kind] && list.indexOf(kind) === index);
for (const kind of SLOT_KINDS) {
  for (const key of ['own', 'none', ...HELMS.map((each) => each.key), 'nope']) {
    const inputs = { outfit: { kind, design: 0 } };
    O.setHelmSlot(inputs, key);
    add(`h:${kind}:${key}`, inputs);
  }
  for (const key of ['own', 'none', ...ARMS.map((each) => each.key), 'nope']) {
    const inputs = { outfit: { kind, design: 0 } };
    O.setArmSlot(inputs, key);
    add(`a:${kind}:${key}`, inputs);
  }
  add(`ha:${kind}`, { outfit: { kind, design: 0, helm: { kind: HELMS[3].kind, design: HELMS[3].design }, arms: { kind: ARMS[2].kind, design: ARMS[2].design } } });
  add(`bb:${kind}`, { outfit: { kind, design: 0, bareHead: true, bareArms: true } });
  for (const under of ['mail', 'kikko', 'nope']) add(`u:${kind}:${under}`, { outfit: { kind, design: 0, under } });
}
for (const kind of KINDS) {
  const finishes = O.OUTFITS[kind].finishes;
  if (!finishes) continue;
  for (const steel of [...finishes.steels, 'own', 'nope']) add(`s:${kind}:${steel}`, { outfit: { kind, design: 0, steel } });
  for (const decor of [...finishes.decors, 'none']) add(`c:${kind}:${decor}`, { outfit: { kind, design: designsOf(kind).length - 1, decor, steel: finishes.steels[0] } });
}
const PAINT = { 'top.color': '#112233', 'armor.color': '#445566', 'head.plume.color': '#778899', 'head.color': '#aabbcc', 'feet.kind': 'x', 'top': '#000000', 'nope.color': '#ffffff', 'head.crest.color.deep': '#123456' };
for (const kind of ['knight', 'samurai', 'boxing', 'mingBrigandine', 'gothicKnight']) if (O.OUTFITS[kind]) {
  add(`paint:${kind}`, { outfit: { kind, design: 0, paint: PAINT } });
  add(`paintHelm:${kind}`, { outfit: { kind, design: 0, paint: PAINT, helm: { kind: HELMS[0].kind, design: HELMS[0].design } } });
}
// (E3) The army themes' own targets (armythemes.js `paint`: a kit's cloth, its second cloth, cord and lace, a helmet's tassel, coif and trim),
// over every design of the kits the themes paint so.
const PAINT_ARMY = { 'armor.cloth': '#203040', 'armor.cloth2': '#304050', 'armor.cord': '#405060', 'armor.lace': '#506070', 'head.tassel': '#607080', 'head.coif': '#708090', 'head.trim': '#8090a0' };
for (const kind of ['mingBrigandine', 'mingIronLamellar', 'incaUncu', 'bayara', 'bannerArmour', 'janissary', 'conquistadorQuilted']) if (O.OUTFITS[kind]) {
  for (const design of designsOf(kind)) add(`paintArmy:${kind}:${design}`, { outfit: { kind, design, paint: PAINT_ARMY } });
}
add('own:figures', { outfit: { kind: 'knight', design: 0, balance: 1.4, extraMass: 0.05, carriedShare: 0.2, poise: 0.3, courage: 0.9, frenzy: true }, faction: 'japanese', sidearm: 'dagger', throwable: 'frag', pistol: 'wheellockPistol', gloves: false, endlessAmmo: true, heightCm: 200 });
add('own:nulls', { outfit: { kind: 'knight', design: 0, frenzy: false, extraMass: null }, faction: 'nope', throwable: null, pistol: null, gloves: true, sidearm: null });
add('own:gloves', { outfit: { kind: 'boxing', design: 0 }, gloves: 'yes' });
add('own:gloves0', { outfit: { kind: 'mma', design: 0 }, gloves: 0 });
add('own:mounted', { outfit: { kind: 'bayara', design: 0 }, mounted: true, style: 'saber' });
add('edge:noOutfit', {});
add('edge:nullOutfit', { outfit: null });
add('edge:unknownKind', { outfit: { kind: 'nope', design: 2 } });
add('edge:noDesign', { outfit: { kind: 'samurai' } });
add('edge:design999', { outfit: { kind: 'knight', design: 999 } });
add('edge:designNeg', { outfit: { kind: 'knight', design: -5 } });
add('edge:designHalf', { outfit: { kind: 'knight', design: 0.5 } });
add('edge:designNaN', { outfit: { kind: 'knight', design: NaN } });
add('edge:helmUnknown', { outfit: { kind: 'knight', design: 0, helm: { kind: 'nope', design: 0 } } });
add('edge:helmNoDesign', { outfit: { kind: 'boxing', design: 0, helm: { kind: 'samurai' } } });
add('edge:helm999', { outfit: { kind: 'boxing', design: 0, helm: { kind: 'samurai', design: 999 } } });
add('edge:helmBare', { outfit: { kind: 'boxing', design: 0, helm: { kind: 'boxing', design: 0 } } });
add('edge:bareAndHelm', { outfit: { kind: 'samurai', design: 0, bareHead: true, helm: { kind: 'knight', design: 0 } } });
add('edge:armsUnknown', { outfit: { kind: armOpen, design: 0, arms: { kind: 'nope' } } });
add('edge:armsNoDesign', { outfit: { kind: armOpen, design: 0, arms: { kind: ARMS[0].kind } } });
add('edge:armsOnClosed', { outfit: { kind: 'knight', design: 0, arms: { kind: ARMS[0].kind, design: ARMS[0].design } } });
add('edge:bareAndArms', { outfit: { kind: armOpen, design: 0, bareArms: true, arms: { kind: ARMS[0].kind, design: ARMS[0].design } } });
add('edge:undefined', undefined);
out.inputs = CASES.map(({ name, inputs }) => ({ name, inputs: inputsOut(inputs) }));

// ---- the functions over every input ------------------------------------------------------------------------------------------------------
const clone = (inputs) => (inputs === undefined ? undefined : structuredClone(inputs));
// (A woman's case is one of a man's with `sex` and `heightCm`: only what reads them, outfitOf and gearTraits, and wornCard at a
// body weight other than 75 kg only off the plain designs.)
out.byInputs = CASES.map(({ name, inputs }) => {
  const woman = name.startsWith('f:');
  const row = { name, outfitOf: run(() => O.outfitOf(clone(inputs))), gearTraits: run(() => O.gearTraits(clone(inputs))) };
  if (woman) return row;
  return {
    ...row,
    factionOf: run(() => O.factionOf(clone(inputs))),
    helmSlotOf: run(() => O.helmSlotOf(clone(inputs))),
    helmCardOf: run(() => O.helmCardOf(clone(inputs))),
    wornCard: run(() => O.wornCard(clone(inputs))),
    ...(name.startsWith('d:') ? {} : { wornCard90: run(() => O.wornCard(clone(inputs), 90)) }),
    armSlotPieces: run(() => O.armSlotPieces(clone(inputs))),
    armSlotOf: run(() => O.armSlotOf(clone(inputs))),
    helmetNameOf: run(() => O.helmetNameOf(clone(inputs))),
    underArmourOf: run(() => O.underArmourOf(clone(inputs))),
    glovedFists: run(() => O.glovedFists(clone(inputs))),
  };
});
// `outfit.helm` naming any design of any kit, not only the helms the slot offers (helmChoices: a set's first design): Level Mode puts a
// dead man's own helm on the man who takes it up, whatever his design (levelmode/ending.js:478). Over a bare-headed kit.
out.helmEvery = KINDS.flatMap((kind) => designsOf(kind).map((design) => {
  const inputs = { outfit: { kind: 'boxing', design: 0, helm: { kind, design } } };
  return {
    kind, design: f64(design),
    outfitOf: run(() => O.outfitOf(clone(inputs))),
    gearTraits: run(() => O.gearTraits(clone(inputs))),
    helmSlotOf: run(() => O.helmSlotOf(clone(inputs))),
    helmCardOf: run(() => O.helmCardOf(clone(inputs))),
    helmetNameOf: run(() => O.helmetNameOf(clone(inputs))),
    wornCard: run(() => O.wornCard(clone(inputs))),
  };
}));
// setHelmSlot and setArmSlot: what they leave of the inputs' outfit.
const SLOT_BASES = [['knight', { outfit: { kind: 'knight', design: 0, helm: { kind: 'samurai', design: 0 }, bareArms: true, steel: 'blued' } }], ['boxing', { outfit: { kind: 'boxing', design: 0 } }], ['none', {}], ['nullOutfit', { outfit: null }]];
const slotRun = (base, set, key) => {
  const inputs = clone(base);
  try {
    set(inputs, key);
    return { outfit: enc(inputs.outfit) };
  } catch (error) {
    return { threw: error.constructor.name };
  }
};
out.setHelmSlot = SLOT_BASES.flatMap(([base, inputs]) => ['own', 'none', ...HELMS.map((each) => each.key), 'nope', undefined].map((key) => ({ base, key: enc(key), ...slotRun(inputs, O.setHelmSlot, key) })));
out.setArmSlot = SLOT_BASES.flatMap(([base, inputs]) => ['own', 'none', ...ARMS.map((each) => each.key), 'nope', undefined].map((key) => ({ base, key: enc(key), ...slotRun(inputs, O.setArmSlot, key) })));
out.slotBases = SLOT_BASES.map(([name, inputs]) => ({ name, inputs: inputsOut(inputs) }));

// ---- by kind, set and design ----------------------------------------------------------------------------------------------------------
const KIND_EDGES = [...KINDS, 'nope', undefined, null];
out.byKind = KIND_EDGES.map((kind) => ({
  kind: enc(kind),
  finishOptions: run(() => O.finishOptions(kind)),
  headgearOptions: run(() => O.headgearOptions(kind)),
  defaultHeadgear: run(() => O.defaultHeadgear(kind)),
  outfitSets: run(() => O.outfitSets(kind)),
  outfitSetsSame: kind === undefined || kind === null || !O.OUTFITS[kind] ? null : O.outfitSets(kind) === O.outfitSets(kind),
}));
const DESIGN_EDGES = (kind) => [...designsOf(kind), -1, designsOf(kind).length, 0.5, NaN];
out.byDesign = KINDS.flatMap((kind) => DESIGN_EDGES(kind).map((design) => ({
  kind, design: f64(design),
  setOfDesign: run(() => O.setOfDesign(kind, design)),
  armPieceOf: run(() => O.armPieceOf(kind, design)),
  armPieceSame: (() => {
    try {
      return O.armPieceOf(kind, design) === O.armPieceOf(kind, design);
    } catch {
      return null;
    }
  })(),
  armSlotOpen: run(() => O.armSlotOpen(kind, design)),
  gauntletOf: run(() => O.gauntletOf(O.OUTFITS[kind].designs[design])),
})));
out.bySet = KINDS.flatMap((kind) => [...O.outfitSets(kind).map((set) => set.key), 'nope', undefined].map((key) => ({
  kind, key: enc(key),
  setSpec: run(() => O.setSpec(kind, key)),
  firstDesignOf: run(() => O.firstDesignOf(kind, key)),
  setCard: run(() => O.setCard(kind, key)),
  setCard60: run(() => O.setCard(kind, key, 60)),
})));
out.setSpecUnknownKind = run(() => O.setSpec('nope', 'own'));
out.pickableSets = run(() => O.pickableSets());
out.helmChoices = run(() => O.helmChoices());
out.armChoices = run(() => O.armChoices());
out.choicesSame = { helm: O.helmChoices() === O.helmChoices(), arm: O.armChoices() === O.armChoices() };
out.helmChoicesByTier = run(() => O.helmChoicesByTier());
out.armChoicesByTier = run(() => O.armChoicesByTier());

// ---- familyKinds, randomColors, randomDesign ----------------------------------------------------------------------------------------------
const FAMILIES = [...new Set(KINDS.map((kind) => O.OUTFITS[kind].family).filter((family) => family !== undefined)), 'nope', undefined];
out.familyKinds = FAMILIES.map((family) => ({ family: enc(family), r: run(() => O.familyKinds(family)).r }));
out.random = [...KINDS, 'nope'].flatMap((kind) => [1, 2, 3, 99].map((seed) => {
  const colours = seededRandom(seed);
  const c = run(() => O.randomColors(kind, colours));
  const designs = [null, 'male', 'female'].map((sex) => {
    const random = seededRandom(seed);
    const r = run(() => O.randomDesign(kind, random, sex));
    return { sex, ...r, after: f64(random()) };
  });
  return { kind, seed: f64(seed), colours: c, coloursAfter: f64(colours()), designs };
}));

// ---- footCoverOf, withFinish, heelLift, heelFooting, armourTier, layeredProtection, resolveColor ----------------------------------------
const FEET = new Set(Object.keys(O.FOOT_COVERS));
for (const kind of KINDS) for (const design of O.OUTFITS[kind].designs) for (const feet of [design.feet, design.femaleFeet]) if (feet?.kind) FEET.add(feet.kind);
out.footCoverOf = [...FEET, 'nope', undefined, null].map((kind) => ({ kind: enc(kind), ...run(() => O.footCoverOf(kind)) }));
const OUTFIT_FINISH = [undefined, null, {}, { kind: 'knight', design: 1 }, { kind: 'knight', steel: 'blued', decor: 'etched', design: 2 }, { steel: 'own', kind: 'x' }];
out.withFinish = OUTFIT_FINISH.flatMap((outfit) => ['steel', 'decor', 'kind'].flatMap((field) => ['own', 'none', 'bright', 'etched', undefined].map((value) => {
  const given = clone(outfit);
  const r = run(() => O.withFinish(given, field, value));
  return { outfit: enc(outfit), field, value: enc(value), ...r, inputKept: JSON.stringify(given) === JSON.stringify(outfit) };
})));
const HEELS = [];
const heelsSeen = new Set();
for (const kind of KINDS) for (const design of O.OUTFITS[kind].designs) for (const feet of [design.feet, design.femaleFeet]) {
  const heels = feet?.heels;
  if (heels && !heelsSeen.has(heels)) {
    heelsSeen.add(heels);
    HEELS.push(heels);
  }
}
HEELS.push(undefined, null, { pitch: 0.3, point: 0.1 }, { pitch: 0, point: 0, platform: 0.02 }, { pitch: 2, point: 1 });
out.heels = HEELS.map((heels) => ({
  heels: enc(heels),
  footing: run(() => O.heelFooting(heels)),
  lift: [1.5, 1.75, 2, 0, NaN].map((height) => ({ height: f64(height), ...run(() => O.heelLift(heels, height)) })),
}));
const CUTS = [-1, 0, 0.05, 0.06, 0.3, 0.49, 0.5, 0.79, 0.8, 0.94, 0.95, 1, NaN, undefined];
out.armourTier = [];
for (const cut of CUTS) for (const deflects of [true, false, undefined]) for (const stuff of [null, 'mail', 'plate', undefined]) {
  const guard = cut === undefined && deflects === undefined ? {} : { cut, deflects };
  out.armourTier.push({ guard: enc(guard), stuff: enc(stuff), ...run(() => O.armourTier(guard, { stuff })) });
}
for (const guard of [undefined, null]) out.armourTier.push({ guard: enc(guard), stuff: null, ...run(() => O.armourTier(guard)) });
for (const each of [...HELMS, ...ARMS]) out.armourTier.push({ choice: each.key, r: enc(each.tier) });
out.layered = [];
for (const kind of KINDS) for (const set of O.outfitSets(kind)) {
  const spec = O.setSpec(kind, set.key);
  for (const layer of [null, 'mail', 'kikko']) {
    out.layered.push({ kind, key: set.key, layer, spread: false, ...run(() => O.layeredProtection(spec.protection, O.UNDER_ARMOUR[layer] ?? null)) });
    out.layered.push({ kind, key: set.key, layer, spread: true, ...run(() => O.layeredProtection({ ...privateConst('NO_PROTECTION'), ...spec.protection }, O.UNDER_ARMOUR[layer] ?? null)) });
  }
}
out.resolveColor = ['corner', '#123456', null, 'Corner'].flatMap((value) => ['#abcdef', null].map((corner) => ({ value, corner, r: enc(O.resolveColor(value, corner)) })));

// ---- the rags -------------------------------------------------------------------------------------------------------------------------
const TEARS = [undefined, {}, { tear: { seed: 3 } }, { tear: { seed: 7, amount: 0.3, sleeve: 'both' } }, { tear: { amount: 1, sleeve: 'r' } }, { tear: { sleeve: 'none', seed: 12.5, amount: 0.65 } }];
const bitsOf = (fn) => {
  let s = '';
  for (let i = 0; i <= 20; i += 1) for (let j = 0; j <= 24; j += 1) s += fn(i / 20, -Math.PI + (j * 2 * Math.PI) / 24) ? '1' : '0';
  return s;
};
out.rags = TEARS.map((outfit) => {
  const tear = O.ragTear(outfit);
  return {
    outfit: enc(outfit),
    tear: enc(tear),
    torn: bitsOf((u, angle) => O.ragTorn(tear, u, angle)),
    sleeve: ['l', 'r'].map((side) => bitsOf((t, angle) => O.ragSleeveTorn(tear, side, t, angle))),
    hem: ['l', 'r'].map((side) => bitsOf((t, angle) => O.ragHemTorn(tear, side, t, angle))),
    strips: enc(O.ragStrips(tear)),
  };
});

writeGolden('outfits-fns', out);
