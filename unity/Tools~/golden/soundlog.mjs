// Golden data for slice AUD-a: src/audio/log.js's eight readers (coveringAt, armourOf, shieldCovering, limbStriker, weaponStriker, weaponPart,
// voiceOf, particleAt) and its module tables:
//   node unity/Tools~/golden/soundlog.mjs           -> unity/Assets/Hacs/Sim/Tests/Golden/soundlog.json
//   node unity/Tools~/golden/soundlog.mjs --check   builds it again and compares it with the file (exit 1 if it differs)
//
// No world record: every object a reader reads is made here by the source's own maker, and what the reader reads of it is written as plain data
// (the C# test builds its objects from that).
// - tables: ARMOUR_COVERING, HELM_COVERING, KIT_ARMOUR, MOVING_ARMOUR (entries in order), MAP_WIDE_SHOTS and WEAPON_STRIKERS (members in
//   order), and the module's numbers: what Tools~/gen-soundlog.mjs writes, as the source holds it.
// - fighters: every roster warrior (roster.js WARRIORS), made by physics.js createWorld alone on the default floor (seed 1): his body's inputs
//   (outfits-fns.mjs's encoding, less `dropped`: the keys the C#'s BodyInputs has no field for, which change no answer here: checked by
//   building his body again without them), his id and particles; coveringAt on each of his capsule keys (physics.js capsules), armourOf,
//   voiceOf (with what it reads: heightM, bodyMassKg, massKg, id, the inputs' sex and age) and particleAt on every particle. The C# builds
//   his body by the port's buildBody from the inputs (body.json proves it on every warrior) for coveringAt and armourOf, and his voice's and
//   particles' reads from the plain data.
// - voices: voiceOf on bodies no maker of the pack makes (a body without bodyMassKg: the `?? massKg`; a body without inputs), marked so.
// - shields: every shield of the pack (weapons.js SHIELDS) as armFighter makes it (physics.js:326 `{ kind, spec, strain, wear }`), and null.
// - limbs: every move's limb (moves.js MOVES; a move with none throws, as the source's `undefined.endsWith`), and limbs no move has (a
//   headbutt's head, ...), marked so.
// - mixes: a grid of harm mixes (cut, pierce, blunt each of 0, 0.1, 0.2, 0.3, 0.5, 1: every branch and both ties), NaN in each place, and
//   weapons.js harmMix of every weapon, swing and thrust, at three alignments and two places on the blade.
// - parts: every weapon of the pack (createWeapon) at `along` = strikeFrom less 5 cm, strikeFrom, halfway to the tip, the tip and +Infinity.
// Each row carries the return it reached, by the source's own conditions in its order; `returns` counts them (maker rows and marked rows
// apart), every return of each function listed, so one no row reaches shows 0.
//
// Every number is f64 "<JS text> <bits hex>" (run.mjs); undefined {"u":0}; null null; strings themselves.

import { join } from 'node:path';
import { writeGeneratedFile } from '../genfile.mjs';
import { moduleConst } from '../srctables.mjs';
import { f64, load, root } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`soundlog golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const LOG = 'src/audio/log.js';
const PH = await load('src/physics.js');
const L = await load(LOG);
const { WARRIORS } = await load('src/roster.js');
const { PARTICLES, buildBody } = await load('src/body.js');
const { outfitOf, HELMETS } = await load('src/outfits.js');
const { WEAPONS, SHIELDS, createWeapon, harmMix, buildOf } = await load('src/weapons.js');
const { MOVES } = await load('src/moves.js');
const { WORLD } = await load('src/physics/config.js');

const mod = (name) => moduleConst(LOG, name).value;
const { ARMOUR_COVERING, HELM_COVERING, SOUND_RING } = L;
const KIT_ARMOUR = mod('KIT_ARMOUR');
const MOVING_ARMOUR = mod('MOVING_ARMOUR');
const BARE_BELOW = mod('BARE_BELOW');

// ---- encoding ---------------------------------------------------------------------------------------------------------------------------------
const F64 = /^\S+ [0-9a-f]{16}$/;
/** outfits-fns.mjs's encoding of a fresh value (no object here is a table's by reference: the inputs are the roster's own clones). */
function enc(x, path = '') {
  if (x === undefined) return { u: 0 };
  if (x === null) return null;
  switch (typeof x) {
    case 'number': return f64(x);
    case 'boolean': return x;
    case 'string':
      if (F64.test(x)) throw new Error(`${path}: a string that reads as a number: ${x}`);
      return x;
    case 'object':
      if (Array.isArray(x)) return x.map((each, i) => enc(each, `${path}[${i}]`));
      if (Object.getPrototypeOf(x) !== Object.prototype) throw new Error(`${path}: not plain data`);
      return { o: Object.fromEntries(Object.keys(x).map((key) => [key, enc(x[key], `${path}.${key}`)])) };
    default: throw new Error(`${path}: a ${typeof x}`);
  }
}

// ---- the returns -----------------------------------------------------------------------------------------------------------------------------
/** Each function's returns, in the source's order (a return with two sources, `a ?? b`, is counted by its source). */
const RETURNS = {
  coveringAt: ['flesh', 'head:HELM_COVERING', 'head:helmet deflects', 'head:padded', 'kit', 'deflects', 'padded'],
  armourOf: ['MOVING_ARMOUR', 'KIT_ARMOUR'],
  shieldCovering: ['steel', 'wood', 'no shield'],
  limbStriker: ['fist', 'foot', 'knee', 'elbow', 'body', 'throws'],
  weaponStriker: ['blunt', 'blunt (tie)', 'point', 'blade (tie)', 'blade'],
  weaponPart: ['wooden', 'staff', 'short:haft', 'short:blunt', 'head:blade', 'head:blunt'],
  voiceOf: ['bodyMassKg', 'massKg'],
  particleAt: ['particle'],
};
const counts = Object.fromEntries(Object.entries(RETURNS).map(([fn, list]) => [fn, Object.fromEntries(list.map((ret) => [ret, { maker: 0, marked: 0 }]))]));
const count = (fn, ret, marked = false) => {
  const slot = counts[fn][ret];
  if (!slot) throw new Error(`${fn}: no return ${ret}`);
  slot[marked ? 'marked' : 'maker'] += 1;
  return ret;
};

/** coveringAt's return (log.js:105-113), by the source's conditions in its order. */
function coveringReturn(fighter, part) {
  const guard = PH.protectionAt(fighter.body.gear, part);
  if (Math.max(guard.blunt ?? 0, guard.cut ?? 0) < BARE_BELOW) return 'flesh';
  const { look } = outfitOf(fighter.body.inputs);
  if (part === 'head') return (HELM_COVERING[look.head?.kind] ?? null) !== null ? 'head:HELM_COVERING' : HELMETS[look.head?.kind] && guard.deflects ? 'head:helmet deflects' : 'head:padded';
  if (ARMOUR_COVERING[look.armor?.kind]) return 'kit';
  return guard.deflects ? 'deflects' : 'padded';
}

/** armourOf's source (log.js:125). */
const armourReturn = (fighter) => ((MOVING_ARMOUR[outfitOf(fighter.body.inputs).look.armor?.kind] ?? null) !== null ? 'MOVING_ARMOUR' : 'KIT_ARMOUR');

/** shieldCovering's return (log.js:130). */
const shieldReturn = (shield) => (shield == null ? 'no shield' : shield.spec.look === 'steel' ? 'steel' : 'wood');

/** limbStriker's return (log.js:135-139). */
const limbReturn = (limb) => (limb.endsWith('Hand') ? 'fist' : limb.endsWith('Foot') ? 'foot' : limb.endsWith('Knee') ? 'knee' : limb.endsWith('Elbow') ? 'elbow' : 'body');

/** weaponStriker's return (log.js:144-145), the ties apart. */
function mixReturn(mix) {
  if (mix.cut + mix.pierce <= mix.blunt) return mix.cut + mix.pierce === mix.blunt ? 'blunt (tie)' : 'blunt';
  if (mix.pierce > mix.cut) return 'point';
  return mix.pierce === mix.cut ? 'blade (tie)' : 'blade';
}

/** weaponPart's return (log.js:157-162). */
function partReturn(spec, along) {
  const build = buildOf(spec, WORLD.wear.shaftFrom);
  if (spec.build?.wooden) return 'wooden';
  if (build.shaft && !build.edge && spec.strikeFrom < 0) return 'staff';
  if (along < spec.strikeFrom) return build.shaft || spec.ranged || spec.bow ? 'short:haft' : 'short:blunt';
  const harm = spec.harm ?? {};
  return (harm.swing?.cut ?? 0) > 0 || (harm.thrust?.pierce ?? 0) > 0 || (harm.thrust?.cut ?? 0) > 0 ? 'head:blade' : 'head:blunt';
}

/** The answer a return implies, where it implies one (a check that the labels follow the source). */
function checkLabel(fn, ret, answer, where) {
  const implied = {
    coveringAt: { flesh: 'flesh', 'head:helmet deflects': 'plate', 'head:padded': 'padded', deflects: 'plate', padded: 'padded' },
    shieldCovering: { steel: 'shieldmetal', wood: 'wood', 'no shield': 'wood' },
    limbStriker: { fist: 'fist', foot: 'foot', knee: 'knee', elbow: 'elbow', body: 'body' },
    weaponStriker: { blunt: 'blunt', 'blunt (tie)': 'blunt', point: 'point', 'blade (tie)': 'blade', blade: 'blade' },
    weaponPart: { wooden: 'haft', staff: 'haft', 'short:haft': 'haft', 'short:blunt': 'blunt', 'head:blade': 'blade', 'head:blunt': 'blunt' },
  }[fn]?.[ret];
  if (implied !== undefined && implied !== answer) throw new Error(`${where}: ${fn} answered ${answer}, but its return ${ret} answers ${implied}`);
}

// ---- tables --------------------------------------------------------------------------------------------------------------------------------
const entries = (table) => Object.keys(table).map((key) => [key, table[key]]);
const NUMBERS = ['BARE_BELOW', 'STRUCK_FULL', 'CUT_FULL', 'CRY_FROM', 'FALL_FROM', 'FALL_AGAIN', 'SWING_FROM', 'PUNCH_SWING_LEAST'];
const tables = {
  ARMOUR_COVERING: entries(ARMOUR_COVERING),
  HELM_COVERING: entries(HELM_COVERING),
  KIT_ARMOUR: entries(KIT_ARMOUR),
  MOVING_ARMOUR: entries(MOVING_ARMOUR),
  MAP_WIDE_SHOTS: [...mod('MAP_WIDE_SHOTS')],
  WEAPON_STRIKERS: [...mod('WEAPON_STRIKERS')],
  SOUND_RING: f64(SOUND_RING),
  ...Object.fromEntries(NUMBERS.map((name) => [name, f64(mod(name))])),
};

// ---- fighters -------------------------------------------------------------------------------------------------------------------------------
// The keys BodyInputs holds (golden/body.mjs's HELD: gen-body's census of the inputs); any other key of his inputs the C# cannot carry.
const HELD = new Set(['name', 'sex', 'heightCm', 'frame', 'age', 'exercise', 'calories', 'style', 'skill', 'look', 'outfit', 'accessories', 'undealt', 'hero', 'sidearm',
  'standardColour', 'leads', 'charging', 'build', 'noPrize', 'mounted', 'training', 'bodyFat', 'aptitude', 'rankUnit', 'polity', 'simple', 'rosterKey', 'footStyle', 'arms',
  // A6b: the keys the world-0 corpus carries, declared by gen-body.mjs (scratchpad needs/c7-1-world0-body-keys.md).
  'makes', 'aerobic', 'pistol', 'pod', 'facialHair', 'relentless', 'helmetOffOnDeath', 'temperament']);
if (new Set(WARRIORS.map((w) => w.key)).size !== WARRIORS.length) throw new Error('WARRIORS keys are not unique');

/** What voiceOf reads (log.js:167), as plain data: the body's heightM, bodyMassKg and massKg, the fighter's id, and his inputs' sex and age (or none). */
const voiceReads = (fighter) => ({
  heightM: enc(fighter.body.heightM), bodyMassKg: enc(fighter.body.bodyMassKg), massKg: enc(fighter.body.massKg), id: enc(fighter.id),
  inputs: fighter.body.inputs === undefined ? { u: 0 } : { o: { sex: enc(fighter.body.inputs.sex), age: enc(fighter.body.inputs.age) } },
});
const voiceAnswer = (fighter) => Object.entries(L.voiceOf(fighter)).map(([key, value]) => [key, enc(value)]);
const voiceReturn = (fighter) => (fighter.body.bodyMassKg ?? null) !== null ? 'bodyMassKg' : 'massKg';

const fighters = WARRIORS.map((warrior) => {
  const world = PH.createWorld([{ inputs: structuredClone(warrior.inputs), corner: 'red' }], { seed: 1 });
  const fighter = world.fighters[0];
  const parts = [...new Set(PH.capsules(fighter).map((capsule) => capsule.key))];
  const inputs = fighter.body.inputs;
  const dropped = Object.keys(inputs).filter((key) => !HELD.has(key));
  const covering = parts.map((part) => {
    const answer = L.coveringAt(fighter, part);
    const ret = count('coveringAt', coveringReturn(fighter, part));
    checkLabel('coveringAt', ret, answer, `${warrior.key} ${part}`);
    return [part, answer, ret];
  });
  const armour = [L.armourOf(fighter), count('armourOf', armourReturn(fighter))];
  // His body built again from his inputs less the dropped keys (what the C# builds): the same answers, or the golden stops here.
  const lean = structuredClone(inputs);
  for (const key of dropped) delete lean[key];
  const twin = { body: buildBody(lean) };
  for (const [part, answer] of covering) if (L.coveringAt(twin, part) !== answer) throw new Error(`${warrior.key} ${part}: coveringAt on his body built again (less ${dropped.join(', ') || 'nothing'}) is ${L.coveringAt(twin, part)}, not ${answer}`);
  if (L.armourOf(twin) !== armour[0]) throw new Error(`${warrior.key}: armourOf on his body built again is ${L.armourOf(twin)}, not ${armour[0]}`);
  const particles = PARTICLES.map((_, index) => {
    count('particleAt', 'particle');
    return L.particleAt(fighter, index).map(f64);
  });
  return {
    key: warrior.key,
    inputs: enc(inputs, `${warrior.key}.inputs`),
    dropped,
    id: enc(fighter.id),
    x: Array.from(fighter.x, f64),
    covering,
    armour,
    voice: { reads: voiceReads(fighter), answer: voiceAnswer(fighter), ret: count('voiceOf', voiceReturn(fighter)) },
    particles,
  };
});

// Bodies no maker of the pack makes (buildBody always sets bodyMassKg and inputs): what voiceOf answers for them.
const MARKED_VOICES = [
  ['a body without bodyMassKg (massKg only)', { id: 7, body: { heightM: 1.8, massKg: 92.5, inputs: { sex: 'male', age: 30 } } }],
  ['a body without inputs', { id: 8, body: { heightM: 1.62, bodyMassKg: 55.25, massKg: 71 } }],
  ['a body with neither height nor mass, its inputs null-aged', { id: 9, body: { inputs: { sex: 'female', age: null } } }],
];
const voices = MARKED_VOICES.map(([name, fighter]) => ({ name, reads: voiceReads(fighter), answer: voiceAnswer(fighter), ret: count('voiceOf', voiceReturn(fighter), true) }));

// ---- shields ----------------------------------------------------------------------------------------------------------------------------------
const shields = Object.keys(SHIELDS).map((kind) => {
  const shield = { kind, spec: SHIELDS[kind], strain: undefined, wear: undefined };
  const answer = L.shieldCovering(shield);
  const ret = count('shieldCovering', shieldReturn(shield));
  checkLabel('shieldCovering', ret, answer, `shield ${kind}`);
  return [kind, answer, ret];
});
{
  const answer = L.shieldCovering(null);
  const ret = count('shieldCovering', shieldReturn(null));
  checkLabel('shieldCovering', ret, answer, 'shield null');
  shields.push([null, answer, ret]);
}

// ---- limbs --------------------------------------------------------------------------------------------------------------------------------------
const limbRow = (name, limb, marked) => {
  if (typeof limb !== 'string') {
    let threw = null;
    try {
      L.limbStriker(limb);
    } catch (error) {
      threw = error.constructor.name;
    }
    if (threw === null) throw new Error(`${name}: limbStriker(${String(limb)}) did not throw`);
    count('limbStriker', 'throws', marked);
    return { name, limb: enc(limb), threw, ret: 'throws', ...(marked ? { marked } : {}) };
  }
  const answer = L.limbStriker(limb);
  const ret = count('limbStriker', limbReturn(limb), marked);
  checkLabel('limbStriker', ret, answer, name);
  return { name, limb, answer, ret, ...(marked ? { marked } : {}) };
};
const limbs = Object.keys(MOVES).map((key) => limbRow(key, MOVES[key].limb, false));
// Limbs no move has: a headbutt's head, the trunk, a name no part ends with, an empty one, a part's word alone, one in other case.
for (const limb of ['head', 'trunk', 'pelvis', '', 'Hand', 'rhand', 'lFootball']) limbs.push(limbRow(`(no move) ${JSON.stringify(limb)}`, limb, true));

// ---- mixes ----------------------------------------------------------------------------------------------------------------------------------------
const mixes = [];
const mixRow = (from, mix) => {
  const answer = L.weaponStriker(mix);
  const ret = count('weaponStriker', mixReturn(mix), from === 'grid' || from === 'NaN');
  checkLabel('weaponStriker', ret, answer, from);
  mixes.push([from, f64(mix.cut), f64(mix.pierce), f64(mix.blunt), answer, ret]);
};
const GRID = [0, 0.1, 0.2, 0.3, 0.5, 1];
for (const cut of GRID) for (const pierce of GRID) for (const blunt of GRID) mixRow('grid', { blunt, cut, pierce });
for (const [cut, pierce, blunt] of [[NaN, 0, 0], [0, NaN, 0], [0, 0, NaN], [0.5, 0.5, NaN]]) mixRow('NaN', { blunt, cut, pierce });
let harmless = 0;
for (const kind of Object.keys(WEAPONS)) {
  for (const mode of ['swing', 'thrust']) {
    for (const along of [0, 0.6, 1]) {
      for (const at of [0.3, 1]) {
        let mix;
        try {
          mix = harmMix(WEAPONS[kind], mode, along, at);
        } catch {
          harmless += 1;
          continue;
        }
        mixRow(`harmMix ${kind} ${mode} ${along} ${at}`, mix);
      }
    }
  }
}

// ---- parts ----------------------------------------------------------------------------------------------------------------------------------------
const parts = [];
for (const kind of Object.keys(WEAPONS)) {
  const weapon = createWeapon(kind);
  const { strikeFrom, length } = weapon.spec;
  for (const [label, along] of [['before', strikeFrom - 0.05], ['at', strikeFrom], ['mid', (strikeFrom + length) / 2], ['tip', length], ['beyond', Infinity]]) {
    const answer = L.weaponPart(weapon, along);
    const ret = count('weaponPart', partReturn(weapon.spec, along));
    checkLabel('weaponPart', ret, answer, `${kind} ${label}`);
    parts.push([kind, label, f64(along), answer, ret]);
  }
}

// ---- out ------------------------------------------------------------------------------------------------------------------------------------------
/** JSON as run.mjs writes a golden (2-space indent), but an array of scalars on one line: the rows stay readable (golden/surface.mjs's). */
function stringify(value, indent = '') {
  if (value === null || typeof value !== 'object') return JSON.stringify(value);
  const inner = `${indent}  `;
  if (Array.isArray(value)) {
    if (value.length === 0) return '[]';
    if (value.every((item) => item === null || typeof item !== 'object')) return `[${value.map((item) => JSON.stringify(item)).join(', ')}]`;
    return `[\n${value.map((item) => inner + stringify(item, inner)).join(',\n')}\n${indent}]`;
  }
  const keys = Object.keys(value);
  if (keys.length === 0) return '{}';
  return `{\n${keys.map((key) => `${inner}${JSON.stringify(key)}: ${stringify(value[key], inner)}`).join(',\n')}\n${indent}}`;
}

const returns = counts;
const data = { version: 1, source: 'unity/Tools~/golden/soundlog.mjs', tables: { tables, fighters, voices, shields, limbs, mixes, parts, returns } };
const out = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Golden', 'soundlog.json');
const ok = writeGeneratedFile(out, `${stringify(data)}\n`, { generator: 'golden/soundlog.mjs', label: 'soundlog.json' });
for (const [fn, by] of Object.entries(counts)) {
  const text = Object.entries(by).map(([ret, { maker, marked }]) => `${ret} ${maker}${marked ? `+${marked} marked` : ''}`).join(', ');
  console.log(`${fn}: ${text}`);
}
console.log(`soundlog.json: fighters ${fighters.length}, voices ${voices.length}, shields ${shields.length}, limbs ${limbs.length}, mixes ${mixes.length} (harmMix threw for ${harmless}), parts ${parts.length}; ${ok ? 'up to date' : 'DIFFERENT or missing'}`);
process.exit(ok ? 0 : 1);
