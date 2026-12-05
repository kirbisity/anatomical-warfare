// Golden for src/moves.js (slice C2): node unity/Tools~/golden/moves.mjs -> Assets/Hacs/Sim/Tests/Golden/moves.json
// Every table (MOVES, STYLES, DEFENCES, STRATEGIES, TAP_SIDES, STYLE_KEYS, CUSTOM_STYLE_KEYS, TAP_MOVES) as leaves with float64 bits (-0 kept), and every function
// (movesFor, tapAttacks, strikeTargets, moveRange, blowSide, pointRoomOf, and the module's private mirrored, tapMirror, tapAngled, tapFellows) over fixed inputs.
// The private functions are the source's own text: moves.js has no imports, so a copy of it with one export line appended is imported from a temp file.
//
// A leaf is one string "path|kind|value": kind n (number: "<JS text> <bits hex>"), s (string), b (boolean), o ("{}": an empty object), a ("[]": an empty array).
// Object keys give ".key", array elements "[i]"; keys with undefined values are not there (as JSON drops them).

import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { f64, root, writeGolden } from './run.mjs';

const text = readFileSync(join(root, 'src', 'moves.js'), 'utf8');
const scratch = mkdtempSync(join(tmpdir(), 'hacs-moves-'));
writeFileSync(join(scratch, 'moves.mjs'), `${text}\nexport { mirrored, tapMirror, tapAngled, tapFellows };\n`);
const M = await import(pathToFileURL(join(scratch, 'moves.mjs')).href);
rmSync(scratch, { recursive: true });
const { MOVES, STYLES, DEFENCES, STRATEGIES, STYLE_KEYS, CUSTOM_STYLE_KEYS, TAP_MOVES, TAP_SIDES, POINT_ROOM, movesFor, tapAttacks, strikeTargets, moveRange, blowSide, pointRoomOf, mirrored, tapMirror, tapAngled, tapFellows } = M;

function leaves(value, path = '', out = []) {
  const at = (rest) => `${path}${rest}`;
  if (typeof value === 'number') out.push(`${path}|n|${f64(value)}`);
  else if (typeof value === 'string') out.push(`${path}|s|${value}`);
  else if (typeof value === 'boolean') out.push(`${path}|b|${value}`);
  else if (value instanceof Set) [...value].forEach((entry, i) => leaves(entry, at(`{${i}}`), out));
  else if (Array.isArray(value)) {
    if (!value.length) out.push(`${path}|a|[]`);
    value.forEach((entry, i) => leaves(entry, at(`[${i}]`), out));
  } else if (value !== null && typeof value === 'object') {
    const keys = Object.keys(value).filter((key) => value[key] !== undefined);
    if (!keys.length) out.push(`${path}|o|{}`);
    for (const key of keys) {
      if (key.includes('|')) throw new Error(`key ${key} has a |`);
      leaves(value[key], at(`.${key}`), out);
    }
  } else throw new Error(`${path}: ${value}`);
  return out;
}
const leavesOf = (table) => Object.fromEntries(Object.entries(table).map(([name, spec]) => [name, leaves(spec)]));
const shown = (targets) => Object.keys(targets).map((key) => `${key}=${targets[key].map(f64).join(',')}`).join(';');
const tell = (x) => (x === null ? 'null' : f64(x));

const moveNames = Object.keys(MOVES);
const styleNames = Object.keys(STYLES);

// ---- strikeTargets
const bodies = [
  { heightM: 1.8, reach: 0.75, lengths: { ankle: 0.08, shank: 0.43, thigh: 0.46, headRadius: 0.1 } },
  { heightM: 1.55, reach: 0.64, lengths: { ankle: 0.07, shank: 0.38, thigh: 0.4, headRadius: 0.09 } },
];
const forms = [null, { ceiling: 1.1 }, { ceiling: 1.4, kneeCeiling: 0.8, chamber: 0.6 }, { chamber: 1 }, { ceiling: 0 }, { kneeCeiling: 0.5, chamber: 0.3 }];
const aims = [[0.9, 1.5, 0.05], [1.1, 0.4, -0.2], [0.7, 1, 0], [0.8, -0, 0.1]];
const follows = [0.1, 0.35, 0];
const strikes = [];
let n = 0;
const strikeRow = (move, label, t) => {
  const aim = aims[n % aims.length];
  const body = n % bodies.length;
  const form = n % forms.length;
  const follow = n % follows.length;
  n += 1;
  strikes.push(`${label}|${f64(t)}|${n % aims.length === 0 ? aims.length - 1 : (n - 1) % aims.length}|${body}|${form}|${follow}|${shown(strikeTargets(move, t, aim, bodies[body], follows[follow], forms[form]))}`);
};
for (const name of moveNames) {
  const move = MOVES[name];
  if (!move.limb) continue;
  const w = move.windup ?? 0;
  for (const t of [0, w / 2, w * 0.999, w, w + 0.0001, move.duration]) strikeRow(move, name, t);
}
const synthetic = [];
for (const path of ['straight', 'hook', 'upper', 'club', 'swipe', 'elbow', 'upElbow', 'knee', 'roundhouse', 'pushBoth', 'teep', 'blade', 'nothing'])
  for (const limb of ['lHand', 'rFoot'])
    for (const reach of [undefined, 'leg'])
      for (const windup of [undefined, 0.1]) {
        const move = { limb, path, reach, windup };
        const label = `${limb}/${path}/${reach ?? '-'}/${windup === undefined ? '-' : f64(windup)}`;
        synthetic.push(label);
        for (const t of [0, 0.05, 0.1, 0.2]) strikeRow(move, label, t);
      }

// ---- moveRange
const weapons = [null, { reach: 1.2 }, { length: 1.5 }, { length: 1, halfSword: { along: 0.3 } }, { reach: 0, length: 0.9 }, { length: 1.2, reach: 0.8, halfSword: { along: 0.5 } }, {}];
const rangeMoves = [{}, { reach: 'gun' }, { reach: 'weapon', lead: 0.5, mode: 'thrust' }, { reach: 'weapon', lunge: 0.2 }, { reach: 'weapon', mode: 'swing', lunge: 0.1, lead: 0 }, { half: true }, { half: true, reach: 'leg' }, { half: true, reach: 'weapon' }, { reach: 'leg' }, { reach: 'close' }];
const ranges = [];
moveNames.forEach((name, i) => weapons.forEach((weapon, w) => ranges.push(`${name}|${w}|${(i + w) % 2}|${f64(moveRange(MOVES[name], bodies[(i + w) % 2], weapon))}`)));
rangeMoves.forEach((move, i) => weapons.forEach((weapon, w) => ranges.push(`#${i}|${w}|${(i + w) % 2}|${f64(moveRange(move, bodies[(i + w) % 2], weapon))}`)));

// ---- blowSide
const sides = [
  { kind: 'strike', path: 'blade', mode: 'thrust', angled: 1 },
  { kind: 'strike', path: 'blade', mode: 'thrust' },
  { kind: 'strike', path: 'blade', mode: 'swing' },
  { kind: 'strike', path: 'blade', mode: 'swing', from: { hand: [0, 1, 0.2], dir: [1, 0, 0] }, to: { hand: [0, 1, 0.08], dir: [1, 0, 0] } },
  { kind: 'strike', path: 'blade', mode: 'swing', from: { hand: [0, 1, 0.2], dir: [1, 0, 0] }, to: { hand: [0, 1, 0.08], dir: [1, 0, 0] }, angled: -1 },
  { kind: 'strike', path: 'blade', mode: 'swing', from: { hand: [0, 1, 0.08], dir: [1, 0, 0] }, to: { hand: [0, 1, 0.2], dir: [1, 0, 0] } },
  { kind: 'strike', path: 'blade', mode: 'swing', from: { hand: [0, 1, 0.12], dir: [1, 0, 0] }, to: { hand: [0, 1, 0], dir: [1, 0, 0] } },
  { kind: 'strike', path: 'blade', mode: 'swing', from: { hand: [0, 1, 0], dir: [1, 0, 0] }, to: { hand: [0, 1, 0.12], dir: [1, 0, 0] } },
  { kind: 'strike', path: 'hook', limb: 'lHand' },
  { kind: 'strike', path: 'hook', limb: 'rHand' },
  { kind: 'strike', path: 'roundhouse', limb: 'rFoot' },
  { kind: 'strike', path: 'club' },
  { kind: 'strike', path: 'straight', limb: 'lHand' },
  { kind: 'strike', path: 'upper', limb: 'rHand' },
  { kind: 'rush', path: 'hook', limb: 'lHand' },
  { path: 'hook', limb: 'lHand' },
  {},
];
const blowSides = [...moveNames.map((name) => `${name}|${tell(blowSide(MOVES[name]))}`), ...sides.map((spec, i) => `#${i}|${tell(blowSide(spec))}`), `null|${tell(blowSide(null))}`, `undefined|${tell(blowSide(undefined))}`];

// ---- pointRoomOf
const pointRooms = [
  [{ body: { reach: 0.7 } }, { body: { lengths: { headRadius: 0.1 } } }],
  [{ weapon: { held: false, spec: { strikeFrom: 1 } }, body: { reach: 0.7 } }, { body: { lengths: { headRadius: 0.1 } } }],
  [{ weapon: { held: true, spec: { ranged: true, strikeFrom: 1 } }, body: { reach: 0.7 } }, { body: { lengths: { headRadius: 0.1 } } }],
  [{ weapon: { held: true, spec: { strikeFrom: 0.3 } }, body: { reach: 0.7 } }, { body: { lengths: { headRadius: 0.1 } } }],
  [{ weapon: { held: true, spec: { strikeFrom: 0.5 } }, body: { reach: 0.7 } }, { body: { lengths: { headRadius: 0.1 } } }],
  [{ weapon: { held: true, spec: { strikeFrom: 1.25 } }, body: { reach: 0.7 } }, { body: { lengths: { headRadius: 0.1 } } }],
  [{ weapon: { held: true, spec: {} }, body: { reach: 0.7 } }, { body: { lengths: { headRadius: 0.1 } } }],
  [{ weapon: { held: true, spec: { strikeFrom: 0 } }, body: { reach: 0.7 } }, { body: { lengths: { headRadius: 0.1 } } }],
];

// ---- the private functions
const strikeNames = moveNames.filter((name) => MOVES[name].kind === 'strike' && MOVES[name].limb);
const mirrorNames = strikeNames.filter((_, i) => i % 4 === 0);
const mirrorChanges = [
  ['kataKesa', { windup: 0.08, extendUntil: 0.26, duration: 0.5, cost: 0.018, twist: 0.3 }],
  ['kataTsuki', { windup: 0.05, extendUntil: 0.25, duration: 0.46, step: 1.4, cost: 0.017 }],
  ['kataTsuki', { windup: 0.06, extendUntil: 0.28, duration: 0.95, depth: 0.15, step: 0.5, cost: 0.02, zones: ['body'], holds: true }],
  ['maceOverhead', {}],
  ['maceSide', {}],
  ['hook', {}],
  ['spearThrust', { windup: 0.2 }],
];
const thrusts = moveNames.filter((name) => MOVES[name].path === 'blade' && MOVES[name].mode === 'thrust' && MOVES[name].from).slice(0, 24);
const fellowNames = strikeNames.filter((_, i) => i % 3 === 0);
const fellows = fellowNames.map((a) => fellowNames.map((b) => { try { return tapFellows(MOVES[a], MOVES[b]) ? '1' : '0'; } catch { return 'x'; } }).join(''));
const mirroredOf = (name) => { try { return leaves(tapMirror(name, MOVES[name])); } catch { return ['throws']; } };

writeGolden('moves', {
  moves: leavesOf(MOVES),
  defences: leavesOf(DEFENCES),
  styles: leavesOf(STYLES),
  strategies: leavesOf(STRATEGIES),
  styleKeys: STYLE_KEYS,
  customStyleKeys: CUSTOM_STYLE_KEYS,
  tapMoves: TAP_MOVES,
  tapSides: leaves(TAP_SIDES),
  pointRoom: f64(POINT_ROOM.deadFrom),
  movesFor: [...styleNames, 'nonesuch', ''].map((style) => ({ style, out: movesFor(style) })),
  tapAttacks: [...styleNames, 'nonesuch', ''].map((style) => ({ style, out: tapAttacks(style) })),
  strikeInputs: { bodies: bodies.map((body) => leaves(body)), forms: forms.map((form) => (form === null ? [] : leaves(form))), aims: aims.map((aim) => aim.map(f64)), follows: follows.map(f64), synthetic },
  strikeTargets: strikes,
  rangeInputs: { weapons: weapons.map((weapon) => (weapon === null ? null : leaves(weapon))), moves: rangeMoves.map((move) => leaves(move)) },
  moveRange: ranges,
  blowSideInputs: sides.map((spec) => leaves(spec)),
  blowSide: blowSides,
  pointRoomInputs: pointRooms.map(([fighter, man]) => ({ fighter: leaves(fighter), man: leaves(man) })),
  pointRoomOf: pointRooms.map(([fighter, man]) => tell(pointRoomOf(fighter, man))),
  mirrored: mirrorChanges.map(([base, change]) => ({ base, change: leaves(change), out: leaves(mirrored(MOVES[base], change)) })),
  tapMirror: Object.fromEntries(mirrorNames.map((name) => [name, mirroredOf(name)])),
  tapAngled: Object.fromEntries(thrusts.flatMap((name) => [1, -1].map((side) => [`${name}/${side}`, leaves(tapAngled(name, MOVES[name], side))]))),
  fellowNames,
  tapFellows: fellows,
});
