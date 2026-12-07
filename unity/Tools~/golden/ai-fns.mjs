// Golden data for the AI cluster's tables and its functions of tables and plain values (slice C8a, census class (a)):
//   node unity/Tools~/golden/ai-fns.mjs -> unity/Assets/Hacs/Sim/Tests/Golden/ai-fns.json (a rerun is byte-identical)
// Tables: every table of ai.js, command.js, formation.js, finisher.js, fearmap.js, finalcharge.js, battlegeneral.js, parrykeen.js, movefit.js,
// riding.js (the machinery's, gen-ai.mjs) and of doctrine.js, lastgate.js (its data, Tools~/lastgate-tables.mjs) and matchups.js (the content's,
// gen-aicontent.mjs), walked leaf by leaf in Object.keys order with the identity map per module (the walk of horses-robotdogs.mjs).
// Functions: each the module's own (a private one handed out by ai-fns-hooks.mjs as the module loads, its source hash-checked; nothing
// written to src/), run over the inputs its callers pass (the tables' own moves, weapons, styles, shapes, levels) and over edges (0, negative,
// NaN, absent keys). A function that draws (`random`) is run on physics.js seededRandom(seed), and the draw after it is kept: the C# must
// draw as often.
//
// Encoding (as horses-robotdogs.mjs): a number is f64 "<JS text> <bits hex>"; a string itself; true/false; null; undefined {"u":0}; an array a
// JSON array; an object {"o":{key: value}} in Object.keys order.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, root, writeGolden } from './run.mjs';
import { register } from 'node:module';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

if (process.version !== 'v22.23.5') throw new Error(`ai-fns golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const PRIVATE = {};
globalThis.__aiFnsExpose = (module, fns) => {
  PRIVATE[module] = fns;
};
register('./ai-fns-hooks.mjs', import.meta.url, { data: { repoRoot: root } });

const ai = await load('src/ai.js');
const command = await load('src/command.js');
const formation = await load('src/formation.js');
const finisher = await load('src/finisher.js');
const fearmap = await load('src/fearmap.js');
const finalcharge = await load('src/finalcharge.js');
const battlegeneral = await load('src/battlegeneral.js');
const parrykeen = await load('src/parrykeen.js');
const movefit = await load('src/movefit.js');
const riding = await load('src/riding.js');
const doctrine = await load('src/doctrine.js');
const lastgate = await load('src/lastgate.js');
const lastgateTables = await load('unity/Tools~/lastgate-tables.mjs');
const matchups = await load('src/matchups.js');
const { seededRandom } = await load('src/physics.js');
const { MOVES, STYLES } = await load('src/moves.js');
const { WEAPONS } = await load('src/weapons.js');
const { SPACING } = await load('src/physics/config.js');
for (const module of ['ai', 'command', 'formation', 'finisher', 'riding', 'doctrine', 'lastgate']) if (!PRIVATE[module]) throw new Error(`ai-fns: ${module}.js was loaded without its hook`);
const P = PRIVATE;

// ---- tables ------------------------------------------------------------------------------------------------------------------------------------
function walkInto(walked, seen, value, path) {
  const walk = (v, p) => walkInto(walked, seen, v, p);
  if (value === undefined) walked.push(['u', path]);
  else if (value === null) walked.push(['z', path]);
  else if (typeof value === 'number') walked.push(['n', path, f64(value)]);
  else if (typeof value === 'string') walked.push(['s', path, value]);
  else if (typeof value === 'boolean') walked.push(['b', path, value]);
  else if (typeof value === 'function') throw new Error(`${path}: a function in a table`);
  else if (seen.has(value)) walked.push(['=', path, seen.get(value)]);
  else {
    seen.set(value, path);
    if (Array.isArray(value)) {
      walked.push(['a', path, value.length]);
      value.forEach((item, index) => walk(item, `${path}[${index}]`));
    } else {
      const keys = Object.keys(value);
      walked.push(['o', path, keys]);
      for (const key of keys) walk(value[key], `${path}.${key}`);
    }
  }
}
// [name, the file the tables are declared in (their order), the module holding them]. lastgate: lastgate-tables.mjs, the source's tables but
// for its input builders (code); its order is the shim's own.
const MODULES = [
  ['ai', 'src/ai.js', ai],
  ['command', 'src/command.js', command],
  ['formation', 'src/formation.js', formation],
  ['finisher', 'src/finisher.js', finisher],
  ['fearmap', 'src/fearmap.js', fearmap],
  ['finalcharge', 'src/finalcharge.js', finalcharge],
  ['battlegeneral', 'src/battlegeneral.js', battlegeneral],
  ['parrykeen', 'src/parrykeen.js', parrykeen],
  ['movefit', 'src/movefit.js', movefit],
  ['riding', 'src/riding.js', riding],
  ['doctrine', 'src/doctrine.js', doctrine],
  ['lastgate', 'unity/Tools~/lastgate-tables.mjs', lastgateTables],
  ['matchups', 'src/matchups.js', matchups],
];
const tables = [];
const walks = {};
for (const [name, path, module] of MODULES) {
  const text = readFileSync(join(root, path), 'utf8').replace(/\r\n/g, '\n');
  const at = (table) => text.search(new RegExp(`^export const ${table}\\b`, 'm'));
  const names = Object.keys(module).filter((key) => typeof module[key] !== 'function').sort((a, b) => at(a) - at(b));
  for (const table of names) if (at(table) < 0) throw new Error(`${path}: ${table} is not declared there`);
  tables.push({ module: name, tables: names });
  const walked = [];
  const seen = new Map();
  for (const table of names) walkInto(walked, seen, module[table], `${name}.${table}`);
  walks[name] = walked;
}
// The live LAST_GATE_MODES's levels are the shim's but for the builders, every other value the same object.
for (const key of Object.keys(lastgate.LAST_GATE_MODES)) {
  for (const [name, value] of Object.entries(lastgateTables.LAST_GATE_MODES[key])) if (lastgate.LAST_GATE_MODES[key][name] !== value) throw new Error(`lastgate ${key}.${name}`);
}

// ---- encoding ----------------------------------------------------------------------------------------------------------------------------------
const F64 = /^\S+ [0-9a-f]{16}$/;
function enc(x) {
  if (x === undefined) return { u: 0 };
  if (x === null) return null;
  switch (typeof x) {
    case 'number': return f64(x);
    case 'boolean': return x;
    case 'string':
      if (F64.test(x)) throw new Error(`a string that reads as a number: ${x}`);
      return x;
    case 'object':
      if (Array.isArray(x)) return x.map(enc);
      return { o: Object.fromEntries(Object.keys(x).map((key) => [key, enc(x[key])])) };
    default: throw new Error(`a ${typeof x} in a result`);
  }
}
// A result, or the error the source throws ({ threw: its constructor's name }).
const run = (fn) => {
  try {
    return { r: enc(fn()) };
  } catch (error) {
    return { threw: error.constructor.name };
  }
};
// A little generator of inputs (its own, fixed: the golden's inputs, not the fight's draws).
let sow = 0x2545f491;
const draw = () => {
  sow = (sow + 0x6d2b79f5) | 0;
  let t = Math.imul(sow ^ (sow >>> 15), 1 | sow);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};
const among = (list) => list[Math.floor(draw() * list.length)];
const span = (low, high) => low + (high - low) * draw();
// A seeded run: the function's result and the generator's next draw (how many draws it took).
const seeded = (seed, fn) => {
  const random = seededRandom(seed);
  const r = fn(random);
  return { seed, r: enc(r), after: f64(random()) };
};
const EDGES = [0, -0, 1, -1, 0.5, 2, 1e-9, -1e-9, 1e300, NaN, Infinity, -Infinity];

const out = { tables, walks };

// ---- ai.js -------------------------------------------------------------------------------------------------------------------------------------
const WEIGHTS = [
  { a: 1, b: 2, c: 0 },
  { a: 0, b: -1 },
  {},
  { x: 0.5 },
  { a: 1e-300, b: 1 },
  { a: NaN, b: 1, c: 3 },
  { press: 0.6, wait: 0.25, feint: 0.15 },
  { a: Infinity, b: 1 },
];
for (let index = 0; index < 12; index += 1) {
  const w = {};
  const n = 1 + Math.floor(draw() * 6);
  for (let k = 0; k < n; k += 1) w[`k${k}`] = among([0, -0.5, span(0, 3), span(0, 1), 1]);
  WEIGHTS.push(w);
}
out.pickWeighted = [];
out.weightedPick = [];
WEIGHTS.forEach((weights, at) => {
  for (const seed of [1, 7, 42, 1234, 99991]) {
    out.pickWeighted.push({ weights: enc(weights), ...seeded(seed + at, (random) => P.ai.pickWeighted(weights, random)) });
    out.weightedPick.push({ weights: enc(weights), ...seeded(seed + at, (random) => P.riding.weightedPick(weights, random)) });
  }
});

out.levelGap = [];
for (let index = 0; index < 300; index += 1) {
  const a = [span(-20, 20), span(-20, 20)];
  const b = among([[span(-20, 20), span(-20, 20)], a, [a[0] + 1e-7, a[1]], [a[0], a[1] + 1e-6]]);
  const p = among([[span(-20, 20), span(-20, 20)], a, b]);
  const args = [p[0], p[1], a[0], a[1], b[0], b[1]];
  out.levelGap.push({ a: enc(args), r: enc(P.ai.levelGap(...args)) });
}
for (const edge of [NaN, Infinity]) out.levelGap.push({ a: enc([edge, 0, 0, 0, 1, 1]), r: enc(P.ai.levelGap(edge, 0, 0, 0, 1, 1)) });

out.trait = [];
out.phaseLength = [];
for (let seed = 1; seed <= 60; seed += 1) {
  out.trait.push(seeded(seed * 31, (random) => P.ai.trait(random)));
  const mean = among([0.3, 1, 2.5, 0, 7]);
  out.phaseLength.push({ mean: f64(mean), ...seeded(seed * 17, (random) => P.ai.phaseLength(random, mean)) });
}

// chokedLead over every weapon and every style (and none): the weapons, the styles and each pair whose lead is not null.
const WEAPON_KEYS = Object.keys(WEAPONS);
const STYLE_KEYS = Object.keys(STYLES);
out.chokedLead = { weapons: WEAPON_KEYS, styles: STYLE_KEYS, leads: [] };
WEAPON_KEYS.forEach((weapon, w) => {
  [...STYLE_KEYS, undefined].forEach((style, s) => {
    const lead = ai.chokedLead(WEAPONS[weapon], style === undefined ? undefined : STYLES[style]);
    if (lead !== null) out.chokedLead.leads.push([w, s, f64(lead)]);
  });
});
out.chokedLead.none = enc([ai.chokedLead(undefined, STYLES[STYLE_KEYS[0]]), ai.chokedLead(null, undefined)]);

out.strikesWithHead = [...Object.keys(MOVES), 'nope', ''].map((name) => ({ name, r: P.ai.strikesWithHead(name) }));

out.capKnot = [];
for (const strength of [0, 1, 3.5, 12, 80, NaN]) for (const heads of [0, 1, 5, 8, 9, 12, 40, 200, NaN]) out.capKnot.push({ a: enc([strength, heads]), r: enc(P.ai.capKnot(strength, heads)) });

out.standingWeighed = [];
for (let index = 0; index < 200; index += 1) {
  const args = [among([0, span(0.1, 30), span(0, 5), NaN]), among([0, span(0.1, 30), span(0, 5), NaN]), among([span(0, 40), 0, 100, span(5, 20)])];
  out.standingWeighed.push({ a: enc(args), r: enc(P.ai.standingWeighed(...args)) });
}
for (const ours of [1, 2, 0.5]) for (const theirs of [1, 2, 0.5, -1]) out.standingWeighed.push({ a: enc([ours, theirs, 3]), r: enc(P.ai.standingWeighed(ours, theirs, 3)) });

out.lungeReach = Object.keys(MOVES).map((name) => ({ name, r: f64(P.ai.lungeReach(MOVES[name])) }));

if (P.ai.ARMOUR_DRAWS.length !== 3) throw new Error('ARMOUR_DRAWS');
out.armourDraws = P.ai.ARMOUR_DRAWS.map(f64);
const MIXES = [{ blunt: 1 }, { cut: 1, blunt: 0.2 }, { pierce: 1, blunt: 0.1 }, { cut: 0.5, pierce: 0.5, blunt: 0.3 }, { cut: 0, pierce: 0, blunt: 0 }];
for (const weapon of WEAPON_KEYS) {
  const harm = WEAPONS[weapon].harm;
  if (harm?.swing) MIXES.push(harm.swing);
  if (harm?.thrust) MIXES.push(harm.thrust);
}
const ONS = [{}, { cut: 0, pierce: 0, blunt: 0 }];
for (let index = 0; index < 40; index += 1) {
  const on = {};
  for (const key of ['cut', 'pierce', 'blunt']) {
    const value = among([undefined, 0, span(0, 1), span(0, 1), 1, 0.95]);
    if (value !== undefined) on[key] = value;
  }
  const deflects = among([undefined, true, false]);
  if (deflects !== undefined) on.deflects = deflects;
  ONS.push(on);
}
out.blowThrough = [];
for (let index = 0; index < 2500; index += 1) {
  const mix = index < MIXES.length ? MIXES[index] : among(MIXES);
  const on = among(ONS);
  const crush = among([0, span(0, 1), 1]);
  const joules = among([span(1, 200), 40, 0.5, 300]);
  const width = among([undefined, null, 0, span(0.001, 0.05), 0.02]);
  out.blowThrough.push({ mix: enc(mix), on: enc(on), crush: f64(crush), joules: f64(joules), width: enc(width), r: enc(P.ai.blowThrough(mix, on, crush, joules, width)) });
}

// halfGuards over every weapon's half-sword grip: each guard named by where it is in the grip (the grip's own object, not a copy).
out.halfGuards = [];
for (const weapon of WEAPON_KEYS) {
  const grip = WEAPONS[weapon].halfSword;
  if (!grip) continue;
  const guards = P.ai.halfGuards(grip).map(([name, guard, move]) => [name, guard === grip.guard ? 'guard' : guard === grip.low?.guard ? 'low.guard' : 'another', move]);
  out.halfGuards.push({ weapon, r: guards });
}

out.sensedWorth = [];
for (const through of [0, 0.2, 1, 3, NaN]) for (const mean of [0, 1e-7, 0.5, 2]) for (const power of [0, -1, 0.5, 1, 2.5, NaN]) out.sensedWorth.push({ a: enc([through, mean, power]), r: enc(P.ai.sensedWorth(through, mean, power)) });

// ---- command.js --------------------------------------------------------------------------------------------------------------------------------
const POINTS2 = () => [span(-30, 30), span(-30, 30)];
out.commandApart = [];
for (let index = 0; index < 50; index += 1) {
  const [a, b] = [POINTS2(), POINTS2()];
  out.commandApart.push({ a: enc([a, b]), r: f64(P.command.commandApart(a, b)) });
}
out.blockSizes = [];
for (const count of [...Array.from({ length: 131 }, (_, i) => i), 7.5, 50.5, -1, NaN, Infinity, 1e-9]) out.blockSizes.push({ count: f64(count), ...run(() => command.blockSizes(count)) });
const SCALES = [SPACING.foot, SPACING.horse, 1, 0.75];
out.shapeRoom = SCALES.map((scale) => ({ scale: f64(scale), r: enc(command.shapeRoom(scale)) }));
out.shapeRoomDefault = enc(command.shapeRoom());
out.shapeLayout = [];
for (const kind of [...command.ORDER_SHAPES, 'nope']) {
  for (const count of [0, 1, 2, 3, 4, 5, 7, 8, 12, 19, 20, 37, 50, 51, 75, 101, 110, 150]) {
    for (const scale of [SPACING.foot, 1.6]) out.shapeLayout.push({ kind, count: f64(count), scale: f64(scale), r: enc(command.shapeLayout(kind, count, scale)) });
  }
  for (const count of [2.5, -3, NaN]) out.shapeLayout.push({ kind, count: f64(count), scale: f64(SPACING.foot), r: enc(command.shapeLayout(kind, count, SPACING.foot)) });
}
out.shapeLayoutDefault = enc(command.shapeLayout('wedge', 12));
out.oneShape = [];
for (const kind of ['wedge', 'square', 'crescent']) for (const count of [60, 120]) out.oneShape.push({ kind, count: f64(count), scale: f64(1.3), r: enc(P.command.oneShape(kind, count, 1.3)) });
out.crescentShape = [];
for (const count of [0, 1, 2, 9, 30, 64, 200]) out.crescentShape.push({ count: f64(count), scale: f64(1.1), r: enc(P.command.crescentShape(count, 1.1)) });
out.meanOf = [[], [[1, 2]], [[1, 2], [3, -4], [0.1, 0.7]]];
for (let index = 0; index < 20; index += 1) out.meanOf.push(Array.from({ length: 1 + Math.floor(draw() * 9) }, POINTS2));
out.meanOf = out.meanOf.map((points) => ({ points: enc(points), r: enc(P.command.meanOf(points)) }));
out.turnedToward = [];
for (let index = 0; index < 200; index += 1) {
  const a = span(-Math.PI, Math.PI);
  const b = span(-Math.PI, Math.PI);
  const way = [Math.cos(a), Math.sin(a)];
  const want = among([[Math.cos(b), Math.sin(b)], way, [-way[0], -way[1]], [0, 0]]);
  const most = among([0, span(0, 0.5), Math.PI, 0.05]);
  out.turnedToward.push({ a: enc([way, want, most]), r: enc(P.command.turnedToward(way, want, most)) });
}

// ---- formation.js, finisher.js, fearmap.js, battlegeneral.js, movefit.js -------------------------------------------------------------------
out.dot = [];
for (let index = 0; index < 30; index += 1) {
  const [a, b] = [POINTS2(), POINTS2()];
  out.dot.push({ a: enc([a, b]), r: f64(P.formation.dot(a, b)) });
}
out.rankOf = [];
for (let index = 0; index < 100; index += 1) {
  const ranks = Array.from({ length: Math.floor(draw() * 6) }, () => among([span(-10, 2), 0, -1.3, -2.6]));
  const slot = { ahead: among([span(-10, 2), 0, -1.3, -0.65, NaN]), across: span(-5, 5) };
  out.rankOf.push({ ranks: enc(ranks), slot: enc(slot), r: P.formation.rankOf(ranks, slot) });
}

out.handFrom = [];
for (let index = 0; index < 100; index += 1) {
  const place = [span(-10, 10), span(0, 1), span(-10, 10)];
  const aim = among([[span(-10, 10), span(0, 1.5), span(-10, 10)], [place[0], 0.3, place[2]], [place[0] + 0.2, 0.1, place[2] - 0.1]]);
  out.handFrom.push({ a: enc([place, aim]), r: enc(P.finisher.handFrom(place, aim)) });
}
out.swingAcross = Object.keys(MOVES).map((name) => ({ name, r: f64(P.finisher.swingAcross(MOVES[name])) }));
out.scaleHarm = [];
for (const harm of [...MIXES.slice(0, 12), undefined, null, {}]) for (const share of [0, 0.5, 1, NaN]) out.scaleHarm.push({ harm: enc(harm), share: f64(share), r: enc(P.finisher.scaleHarm(harm, share)) });

out.readMap = [];
for (let index = 0; index < 40; index += 1) {
  const map = { originX: span(-30, -10), originZ: span(-20, -5), nx: 2 + Math.floor(draw() * 8), nz: 2 + Math.floor(draw() * 8), cell: among([2, 2.5, span(1, 4)]) };
  const grid = Float32Array.from({ length: map.nx * map.nz }, () => span(0, 3));
  const reads = [];
  for (let k = 0; k < 12; k += 1) {
    const x = among([span(-40, 40), map.originX, map.originX + map.cell * (map.nx - 1), span(map.originX, map.originX + map.cell * map.nx), NaN]);
    const z = among([span(-30, 30), map.originZ, span(map.originZ, map.originZ + map.cell * map.nz)]);
    reads.push({ x: f64(x), z: f64(z), r: f64(fearmap.readMap(map, grid, x, z)) });
  }
  out.readMap.push({ map: enc(map), grid: Array.from(grid, f64), reads });
}

out.guardCount = [0, 1, 7, 8, 15, 16, 17, 31, 32, 33, 63, 64, 100, 127, 128, 200, 256, 500, 1000, 5000, NaN, -4, 23.7].map((men) => ({ men: f64(men), r: f64(battlegeneral.guardCount(men)) }));
out.guardSlot = [];
for (let index = 0; index < 120; index += 1) {
  const at = POINTS2();
  const yaw = span(-Math.PI, Math.PI);
  const ring = among([undefined, 2, span(1, 5)]);
  const slot = Math.floor(draw() * 20);
  out.guardSlot.push({ a: enc([at, yaw, slot, ring]), r: enc(battlegeneral.guardSlot(at, yaw, slot, ring)) });
}

out.moveFit = [];
const SENSES = [{ inLine: false, guardHigh: false }, { inLine: true, guardHigh: false }, { inLine: false, guardHigh: true }, { inLine: true, guardHigh: true }, {}];
for (const name of Object.keys(MOVES)) {
  if (!MOVES[name].fits && draw() > 0.1) continue;
  for (const sense of SENSES) for (const [distance, reach] of [[0.5, 2], [1, 2], [3, 2], [2.4, 2.2], [0, 0], [NaN, 1]]) out.moveFit.push({ name, sense: enc(sense), distance: f64(distance), reach: f64(reach), r: f64(movefit.moveFit(MOVES[name], sense, distance, reach)) });
}

// ---- riding.js, doctrine.js --------------------------------------------------------------------------------------------------------------------
out.ringHeading = [];
for (let index = 0; index < 200; index += 1) {
  const args = [span(-Math.PI, Math.PI), among([span(0, 60), 0, 15, 45]), among([span(3, 20), 15, 0])];
  const options = among([undefined, {}, { turn: -1 }, { turn: 1, inward: 0.2 }, { approach: Infinity }, { inward: 0, approach: 1.5, turn: -1 }]);
  out.ringHeading.push({ a: enc(args), options: enc(options), r: f64(riding.ringHeading(...args, options)) });
}
out.yaws = [...EDGES, Math.PI, -Math.PI / 2, 2.5].concat(Array.from({ length: 30 }, () => span(-7, 7))).map((yaw) => ({ yaw: f64(yaw), ahead: enc(P.riding.aheadOf(yaw)), leftward: enc(P.riding.leftwardOf(yaw)) }));
out.headingOf = [];
for (let index = 0; index < 60; index += 1) {
  const [x, z] = among([POINTS2(), [0, 0], [-0, 0], [0, -0], [-1, -0], [-1, 0], [NaN, 1]]);
  out.headingOf.push({ a: enc([x, z]), r: f64(P.riding.headingOf(x, z)), doc: f64(P.doctrine.docHeading(x, z)) });
}
out.bearing = [];
for (let index = 0; index < 60; index += 1) {
  const from = [span(-20, 20), span(0, 2), span(-20, 20)];
  const to = among([[span(-20, 20), span(0, 2), span(-20, 20)], from]);
  out.bearing.push({ a: enc([from, to]), r: enc(P.riding.bearing(from, to)) });
}
out.docApart = [];
for (let index = 0; index < 30; index += 1) {
  const [a, b] = [POINTS2(), POINTS2()];
  out.docApart.push({ a: enc([a, b]), r: f64(P.doctrine.docApart(a, b)), lg: f64(P.lastgate.lgApart(a, b)) });
}

// ---- lastgate.js (content: its data, AiContentData) --------------------------------------------------------------------------------------------
const MODE_KEYS = [...lastgate.LAST_GATE_MODE_KEYS, 'nope'];
out.lgRamp = [];
for (let index = 0; index < 200; index += 1) {
  const ramp = among([[1, 0.5, 1], [1, 0.5, 1, 0, 3], [2, -0.1, -0.3, 0.4], [0, 1, 2, -Infinity, 10], [5, 0, 0], [1, 2]]);
  const pressure = among([1, span(1, 12), 0.5, NaN, 30]);
  const steepFrom = among([4, span(1, 10), 1]);
  out.lgRamp.push({ a: enc([ramp, pressure, steepFrom]), r: f64(lastgate.lgRamp(ramp, pressure, steepFrom)) });
}
out.lgMode = MODE_KEYS.map((key) => ({ key, r: Object.keys(lastgate.LAST_GATE_MODES).find((k) => lastgate.LAST_GATE_MODES[k] === P.lastgate.lgMode(key)) }));
out.lastGatePressure = [0, 5, 10, 10.5, 30, 60, 125.25, 600, -5, NaN].map((seconds) => ({ seconds: f64(seconds), r: f64(lastgate.lastGatePressure(seconds)) }));
out.lastGateStream = [];
for (const mode of MODE_KEYS) {
  for (const pressure of [1, 1.5, 3, 4, 6.25, 10, 20, NaN]) {
    const knobs = {};
    for (const knob of ['alive', 'every', 'pace', 'run', 'skill']) knobs[knob] = enc(lastgate.lastGateStreamValue(mode, knob, pressure));
    const rung = lastgate.lastGateRung(pressure, mode);
    const kinds = [0, 0.25, 0.5, 0.999, 1].map((roll) => enc(lastgate.lastGateRebelKind(pressure, roll, mode)));
    out.lastGateStream.push({ mode, pressure: f64(pressure), knobs: { o: knobs }, alive: f64(lastgate.lastGateAlive(mode, pressure)), rung: f64(rung), kinds });
  }
}
out.lastGateDefaults = { rung: f64(lastgate.lastGateRung(3.5)), kind: enc(lastgate.lastGateRebelKind(3.5, 0.4)) };
out.lastGateZone = enc(lastgate.lastGateZone());
out.intoLastGateZone = [];
for (let index = 0; index < 40; index += 1) {
  const place = among([[span(-40, 40), span(-30, 30)], [0, 0], [NaN, 1]]);
  out.intoLastGateZone.push({ place: enc(place), r: enc(lastgate.intoLastGateZone(place)) });
}
out.lastGateDefaultPlaces = [];
for (const count of [0, 1, 3, 5, 6, 7, 10]) for (const rides of [false, true]) out.lastGateDefaultPlaces.push({ count: f64(count), rides, r: enc(lastgate.lastGateDefaultPlaces(count, rides)) });
out.lastGateDefaultPlacesDefault = enc(lastgate.lastGateDefaultPlaces(2));
out.lastGateClock = [0, 0.4, 0.5, 1.5, 59.4, 59.5, 60, 61, 119.99, 222, 3600, 3725.5, -3, NaN, -0.4].map((seconds) => ({ seconds: f64(seconds), r: lastgate.lastGateClock(seconds) }));

writeGolden('ai-fns', out);
const rows = Object.entries(out).filter(([key]) => key !== 'tables' && key !== 'walks').map(([key, value]) => `${key} ${Array.isArray(value) ? value.length : '-'}`);
console.log(`ai-fns: ${tables.reduce((sum, m) => sum + m.tables.length, 0)} tables; ${rows.join(', ')}`);
