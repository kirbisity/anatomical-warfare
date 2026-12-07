// Golden data for src/physics/{effort,hilt,polegrip,jump}.js (slice C3b): node unity/Tools~/golden/physics-helpers.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/physics-helpers.json
// Every export, run by the real modules (1) over every weapon and make (spread over its weapon as physics.js madeSpec does), every guard part,
// move and preset body they apply to, and the edges a JS caller can pass (undefined, null, 0, -0, NaN, the infinities, unknown keys); and
// (2) as the simulation calls them: short fights (a staff, spears, two-handers, a team, a battle, jumps and drops as tools/jump.js makes
// them) run with every exported function wrapped (physics-helpers-hooks.mjs, nothing written to src/), each outermost call's arguments
// and result recorded at call time (stepPoleGrip and slidingHandAlong: the weapon's fields before and after), deduplicated, a few hundred
// a function.
// Encoding: a number is `f64` ("<JS text> <bits hex>"), undefined is "u", null is null. A weapon spec is "w:<kind>", "m:<kind>:<make>"
// (its make spread over it), "h:<hands>:<spec>" (physics.js gripSpec's `{ ...spec, hands }`), "g:<key>:<base spec>" (polegrip.js's grip
// spec of that key over that base: rebuilt by poleGripSpec from the key). Identity is recorded as indices of first sight (`same`).
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { register } from 'node:module';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`physics-helpers golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

// ---- the recorder: every exported function of the four modules wrapped (physics-helpers-hooks.mjs) -----------------------------------
let recording = false;
let depth = 0;
const capture = {};
const seen = {};
const records = {};
// At most CAP distinct records a function in each fight (`perFight`, reset as each fight starts); of a function called every substep
// (STRIDE), every 7th distinct call, so the records spread over the fight rather than its first moments.
const CAP = 40;
const STRIDE = { stepPoleGrip: 7, guardCatch: 7, guardShelters: 7, gatheredPast: 7, slidingHandAlong: 7 };
let perFight = {};
let distinct = {};
globalThis.__helpersWrap = (name, fn) =>
  function wrapped(...args) {
    if (!recording || depth > 0 || !capture[name]) {
      depth += 1;
      try {
        return fn.apply(this, args);
      } finally {
        depth -= 1;
      }
    }
    const before = capture[name].before?.(...args);
    depth += 1;
    let result;
    try {
      result = fn.apply(this, args);
    } finally {
      depth -= 1;
    }
    const entry = capture[name].entry(before, result, ...args);
    if (entry !== null) {
      const key = JSON.stringify(entry);
      seen[name] ??= new Set();
      records[name] ??= [];
      if (!seen[name].has(key)) {
        seen[name].add(key);
        distinct[name] = (distinct[name] ?? 0) + 1;
        if ((perFight[name] ?? 0) < CAP && distinct[name] % (STRIDE[name] ?? 1) === 0) {
          perFight[name] = (perFight[name] ?? 0) + 1;
          records[name].push(entry);
        }
      }
    }
    return result;
  };
register('./physics-helpers-hooks.mjs', import.meta.url, { data: { repoRoot: root } });

const Ef = await load('src/physics/effort.js');
const H = await load('src/physics/hilt.js');
const PG = await load('src/physics/polegrip.js');
const J = await load('src/physics/jump.js');
const { WEAPONS } = await load('src/weapons.js');
const { MOVES, STYLES } = await load('src/moves.js');
const { PRESETS, normaliseInputs } = await load('src/body.js');
const { WORLD } = await load('src/physics/config.js');
const { vec } = await load('src/pose.js');
const physics = await load('src/physics.js');
const { thinkAll } = await load('src/ai.js');
const cases = await load('tools/simcases.js');
const jumpTool = await load('tools/jump.js');
const poleSpecs = globalThis.__helpersPoleSpecs;

// ---- a seeded generator (mulberry32), local to this script ------------------------------------------------------------------------------------
let state = 3113217;
const next = () => {
  state = (state + 0x6d2b79f5) >>> 0;
  let t = state;
  t = Math.imul(t ^ (t >>> 15), t | 1);
  t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};
const between = (low, high) => low + (high - low) * next();
const pick = (list) => list[Math.floor(next() * list.length)];

// ---- encoding -----------------------------------------------------------------------------------------------------------------------------------
const N = (x) => (x === undefined ? 'u' : x === null ? null : f64(x));
const V = (x) => (x === undefined ? 'u' : x === null ? null : Array.from(x, N));
const tryIt = (fn) => {
  try {
    return { value: fn() };
  } catch (error) {
    return { threw: error.constructor.name };
  }
};
const unit = () => vec.normalize([between(-1, 1), between(-1, 1), between(-1, 1)]);
const point = (spread) => [between(-spread, spread), between(-spread, spread), between(-spread, spread)];

// ---- naming the specs ---------------------------------------------------------------------------------------------------------------------------
const SPECS = [];
const named = new Map();
for (const [kind, spec] of Object.entries(WEAPONS)) {
  SPECS.push([`w:${kind}`, spec]);
  named.set(spec, `w:${kind}`);
}
const MADE = [];
for (const [kind, spec] of Object.entries(WEAPONS)) for (const make of Object.keys(spec.makes ?? {})) MADE.push([`m:${kind}:${make}`, { ...spec, ...spec.makes[make] }]);
SPECS.push(...MADE);
const shallowSame = (a, b) => {
  const ka = Object.keys(a);
  const kb = Object.keys(b);
  return ka.length === kb.length && ka.every((key, index) => key === kb[index] && a[key] === b[key]);
};
/** A spec's name (see the header); "x" for one this script cannot rebuild. */
function specName(spec) {
  if (spec === undefined) return 'u';
  if (spec === null) return null;
  if (named.has(spec)) return named.get(spec);
  let name = 'x';
  if (spec.gripOf) {
    const byGrip = poleSpecs.get(spec.gripOf);
    for (const [key, made] of byGrip ?? []) if (made === spec) name = `g:${key}:${specName(spec.gripOf)}`;
  } else {
    for (const [made, candidate] of MADE) if (shallowSame(spec, candidate)) name = made;
    if (name === 'x') {
      for (const [base, candidate] of [...SPECS]) {
        if (spec.hands !== candidate.hands && shallowSame(spec, { ...candidate, hands: spec.hands })) name = `h:${spec.hands}:${base}`;
      }
    }
  }
  named.set(spec, name);
  return name;
}
const moveOut = (move) => (move === undefined ? 'u' : move === null ? null : { refWeapon: move.refWeapon ?? 'u', mode: move.mode ?? 'u' });

const out = {};
const G_TEXT = readFileSync(join(root, 'src', 'physics', 'jump.js'), 'utf8').replace(/\r\n/g, '\n').match(/^const G = (.*);$/m)[1];
out.constants = {
  hiltPlane: N(H.HILT.plane),
  hiltKeys: Object.keys(H.HILT),
  poleGrip: { slide: N(PG.POLE_GRIP.slide), endClear: N(PG.POLE_GRIP.endClear), quantum: N(PG.POLE_GRIP.quantum) },
  poleGripKeys: Object.keys(PG.POLE_GRIP),
  G: N(Number(G_TEXT)),
};

// ---- effort.js ----------------------------------------------------------------------------------------------------------------------------------
const REACHES = [...new Set(Object.values(PRESETS).slice(0, 30).map((inputs) => physics.createWorld([{ inputs: normaliseInputs(structuredClone(inputs)), corner: 'red' }], { seed: 1 }).fighters[0].body.reach))];
const reachOf = () => (next() < 0.1 ? pick([0, -0, NaN, Infinity, -1, 2.5]) : pick(REACHES));
out.weaponInertia = [];
for (const [name, spec] of SPECS) for (let i = 0; i < 4; i += 1) {
  const reach = reachOf();
  out.weaponInertia.push([name, N(reach), N(Ef.weaponInertia(spec, reach))]);
}
const MOVE_SHAPES = [undefined, null, {}, { mode: 'thrust' }, { mode: 'swing' }, { mode: 'cut' }];
for (const move of Object.values(MOVES)) {
  const shape = { refWeapon: move.refWeapon, mode: move.mode };
  if (!MOVE_SHAPES.some((s) => s && s.refWeapon === shape.refWeapon && s.mode === shape.mode)) MOVE_SHAPES.push(shape);
}
MOVE_SHAPES.push({ refWeapon: 'noSuchWeapon', mode: 'swing' }, { refWeapon: 'noSuchWeapon', mode: 'thrust' });
const asMove = (shape) => (shape === undefined || shape === null ? shape : { ...(shape.refWeapon !== undefined ? { refWeapon: shape.refWeapon } : {}), ...(shape.mode !== undefined ? { mode: shape.mode } : {}) });
out.strokeHeft = [];
out.swingEffort = [];
for (const [name, spec] of SPECS) for (const shape of MOVE_SHAPES) {
  const reach = reachOf();
  const move = asMove(shape);
  const heft = tryIt(() => Ef.strokeHeft(spec, reach, move));
  const effort = tryIt(() => Ef.swingEffort(spec, reach, move));
  out.strokeHeft.push([name, N(reach), moveOut(move), heft.threw ? { threw: heft.threw } : N(heft.value)]);
  out.swingEffort.push([name, N(reach), moveOut(move), effort.threw ? { threw: effort.threw } : N(effort.value)]);
}
out.bowShotCost = [];
for (const [name, spec] of SPECS) for (const draw of [undefined, 1, 0.37, 0, NaN, between(0.2, 1.4)]) out.bowShotCost.push([name, N(draw), N(Ef.bowShotCost(spec, draw))]);

// ---- hilt.js ------------------------------------------------------------------------------------------------------------------------------------
out.guardPartReach = { table: [], literal: [] };
for (const [kind, spec] of Object.entries(WEAPONS)) for (const [part, value] of Object.entries(spec.crossGuard ?? {})) out.guardPartReach.table.push([kind, part, N(H.guardPartReach(value))]);
for (const part of [{ half: 0.12 }, { half: 0.03, flat: 0.04 }, { round: true, radius: 0.04 }, { round: true }, {}, { round: false, half: 0.1, radius: 0.3 }, { flat: 0.05 }, { at: 0.1, half: 0, flat: 0 }, { half: 1e300, flat: 1e300 }, { half: -0.2 }])
  out.guardPartReach.literal.push([JSON.stringify(part), N(H.guardPartReach(part))]);
out.guardBars = [['u', []], [null, []]];
for (const [name, spec] of SPECS) out.guardBars.push([name, H.guardBars(spec).map((bar) => [N(bar.at), N(bar.reach)])]);
const catchOut = (c) => (c === null ? null : { along: N(c.along), onFirst: V(c.onFirst), onSecond: V(c.onSecond), t: N(c.t), distance: N(c.distance), reach: N(c.reach) });
out.guardCatch = [];
const guarded = SPECS.filter(([, spec]) => spec.crossGuard);
const unguarded = SPECS.filter(([, spec]) => !spec.crossGuard).slice(0, 6);
const geometry = () => {
  const hand = point(1.5);
  const dir = unit();
  const centre = vec.add(hand, vec.scale(dir, between(-0.1, 0.45)));
  const across = vec.normalize(vec.sub(unit(), vec.scale(dir, 0)));
  const near = vec.add(centre, vec.scale(across, between(0, 0.3)));
  const line = unit();
  const length = between(0, 1.2);
  const from = vec.add(near, vec.scale(line, -length * between(0, 1)));
  const to = vec.add(from, vec.scale(line, length));
  return { hand, dir, from, to, radius: pick([0.012, 0, between(0, 0.05)]) };
};
for (const [name, spec] of [...guarded, ...unguarded]) for (let i = 0; i < 24; i += 1) {
  const g = geometry();
  out.guardCatch.push([name, V(g.hand), V(g.dir), V(g.from), V(g.to), N(g.radius), catchOut(H.guardCatch(spec, g.hand, g.dir, g.from, g.to, g.radius)), H.guardShelters(spec, g.hand, g.dir, g.from, g.to, g.radius)]);
}
// The tests' geometry (test/guards.test.js, test/zweihander.test.js) and the edges: a zero-length segment, NaN, no spec.
{
  const hand = [0, 1.2, 0];
  const dir = [1, 0, 0];
  const across = (outward, side) => [[outward, 1.6, side], [outward, 0.8, side]];
  const fixed = [
    ['w:longsword', ...across(0.04, 0.08)], ['w:katana', ...across(0.03, 0.08)], ['w:katana', ...across(0.03, 0.03)], ['w:katana', [0.03, 1.23, -0.4], [0.03, 1.23, 0.4]],
    ['w:longsword', ...across(0.04, 0.15)], ['w:longsword', ...across(0.4, 0.1)], ['w:rapier', [-0.02, 1.25, -0.4], [-0.02, 1.25, 0.4]], ['w:katana', [-0.02, 1.25, -0.4], [-0.02, 1.25, 0.4]],
    ['w:zweihander', [0.03, 1.6, 0.14], [0.03, 0.8, 0.14]], ['w:zweihander', [0.03, 1.6, 0.4], [0.03, 0.8, 0.4]], ['w:halberd', [0.03, 1.6, 0.14], [0.03, 0.8, 0.14]],
    ['w:longsword', [0.05, 1.25, 0], [0.05, 1.25, 0]], ['w:longsword', [0.05, 1.2, 0], [0.05, 1.2, 0]], ['w:longsword', [NaN, 1.6, 0.1], [0.04, 0.8, 0.1]], ['u', [0, 1.6, 0], [0, 0.8, 0]],
  ];
  for (const [name, from, to] of fixed) {
    const spec = name === 'u' ? undefined : SPECS.find(([n]) => n === name)[1];
    out.guardCatch.push([name, V(hand), V(dir), V(from), V(to), N(0.012), catchOut(H.guardCatch(spec, hand, dir, from, to, 0.012)), H.guardShelters(spec, hand, dir, from, to, 0.012)]);
  }
}
out.gatheredPast = [];
for (const [key, move] of Object.entries(MOVES)) {
  const live = physics.strikeLiveUntil(move);
  for (const t of [0, (move.windup ?? 0) - 1e-9, move.windup, between(0, move.duration ?? 1), live, live + 1e-9, move.duration, NaN]) {
    const stroke = t === undefined ? { spec: move } : { t, spec: move };
    out.gatheredPast.push([key, N(t), N(live), H.gatheredPast(stroke, physics.strikeLiveUntil)]);
  }
}
out.gatheredPastNull = [H.gatheredPast(null, physics.strikeLiveUntil), H.gatheredPast(undefined, physics.strikeLiveUntil)];

// ---- polegrip.js --------------------------------------------------------------------------------------------------------------------------------
const gripOut = (spec, base) => ({
  keys: Object.keys(spec),
  length: N(spec.length),
  handle: N(spec.handle),
  strikeFrom: N(spec.strikeFrom),
  balance: N(spec.balance),
  pointFrom: 'pointFrom' in spec ? N(spec.pointFrom) : 'absent',
  gripOf: spec.gripOf === base,
});
out.poleGripSpec = [];
{
  const firstSeen = new Map();
  let index = 0;
  for (const [name, spec] of SPECS) {
    const length = spec.length ?? 1;
    for (const lead of [length, length * 0.5, 0.06, length + 0.004, length - 0.0049, 1.15, -0.3, 0, -0, NaN, 2e21]) for (const flipped of [false, true]) {
      const made = PG.poleGripSpec(spec, lead, flipped);
      const same = firstSeen.has(made) ? firstSeen.get(made) : -1;
      if (!firstSeen.has(made)) firstSeen.set(made, index);
      out.poleGripSpec.push([name, N(lead), flipped, same, same === -1 ? gripOut(made, spec) : null]);
      index += 1;
    }
  }
}

// stepPoleGrip, as a man's substeps call it: scenarios of steps, each step's inputs and the weapon after it.
const weaponOut = (weapon, strokes) => weapon === undefined ? 'u' : weapon === null ? null : {
  spec: specName(weapon.spec),
  gripBase: specName(weapon.gripBase),
  gripSpec: specName(weapon.gripSpec),
  grip: weapon.grip === undefined ? 'u' : { lead: N(weapon.grip.lead), flipped: weapon.grip.flipped },
  dir: V(weapon.dir),
  offSide: N(weapon.offSide),
  braceLead: N(weapon.braceLead),
  chokeLead: N(weapon.chokeLead),
  gripStroke: weapon.gripStroke === undefined ? 'u' : strokes.indexOf(weapon.gripStroke),
};
const STAFF_MOVES = Object.keys(MOVES).filter((key) => MOVES[key].lead !== undefined);
const OTHER_MOVES = ['oberhau', 'staffThrust', 'zwerchhau', 'kesagiri'].filter((key) => MOVES[key]);
const H_STEP = 1 / 60 / WORLD.substeps;
const scenarios = [
  { name: 'staff', spec: 'w:staff', style: 'staff', steps: 160, moves: STAFF_MOVES, brace: false, choke: false },
  { name: 'staffNoStyle', spec: 'w:staff', style: null, steps: 90, moves: STAFF_MOVES, brace: false, choke: false },
  { name: 'staffOffSide', spec: 'w:staff', style: 'staff', steps: 120, moves: STAFF_MOVES, brace: false, choke: false, offSide: -1 },
  { name: 'longSpearBrace', spec: 'w:longSpear', style: 'spear', steps: 140, moves: OTHER_MOVES, brace: true, choke: false },
  { name: 'pikeBrace', spec: 'w:pike', style: 'pike', steps: 140, moves: OTHER_MOVES, brace: true, choke: false },
  { name: 'spearChoke', spec: 'w:spear', style: 'spear', steps: 140, moves: OTHER_MOVES, brace: false, choke: true },
  { name: 'qiangBoth', spec: 'w:qiang', style: 'spear', steps: 160, moves: OTHER_MOVES, brace: true, choke: true },
  { name: 'katanaNothing', spec: 'w:katana', style: 'katana', steps: 20, moves: OTHER_MOVES, brace: false, choke: false },
];
out.stepPoleGrip = [];
for (const scenario of scenarios) {
  const base = SPECS.find(([n]) => n === scenario.spec)[1];
  const style = scenario.style && STYLES[scenario.style] ? STYLES[scenario.style] : scenario.style === null ? undefined : STYLES[Object.keys(STYLES)[0]];
  const styleName = scenario.style && STYLES[scenario.style] ? scenario.style : scenario.style === null ? 'u' : Object.keys(STYLES)[0];
  const weapon = { spec: base, dir: unit() };
  if (scenario.offSide !== undefined) weapon.offSide = scenario.offSide;
  const fighter = { yaw: between(-3, 3) };
  const strokes = [];
  const steps = [];
  let stroke = null;
  for (let i = 0; i < scenario.steps; i += 1) {
    const input = {};
    const roll = next();
    if (roll < 0.06) {
      stroke = { t: 0, spec: MOVES[pick(scenario.moves)] };
      strokes.push(stroke);
    } else if (roll < 0.1) stroke = null;
    else if (stroke) stroke.t += between(0, 0.08);
    if (next() < 0.05) fighter.yaw = between(-3.2, 3.2);
    if (next() < 0.05) weapon.dir = unit();
    if (scenario.brace && next() < 0.04) weapon.braceLead = weapon.braceLead === undefined ? between(0.4, 4) : undefined;
    if (scenario.choke && next() < 0.04) weapon.chokeLead = weapon.chokeLead === undefined ? between(0.2, 2) : undefined;
    // Now and then the spec is set from outside (a weapon picked up, physics.js arm): a new base is taken.
    if (next() < 0.01) weapon.spec = base;
    const h = next() < 0.05 ? pick([0, 1, -H_STEP, H_STEP * 3]) : H_STEP;
    input.stroke = stroke ? strokes.indexOf(stroke) : null;
    input.t = stroke ? N(stroke.t) : null;
    input.move = stroke ? Object.keys(MOVES).find((key) => MOVES[key] === stroke.spec) : null;
    input.yaw = N(fighter.yaw);
    input.weapon = weaponOut(weapon, strokes);
    input.h = N(h);
    PG.stepPoleGrip(fighter, weapon, stroke, style, h);
    input.after = weaponOut(weapon, strokes);
    steps.push(input);
  }
  out.stepPoleGrip.push({ name: scenario.name, base: scenario.spec, style: styleName, steps });
}
out.stepPoleGripNothing = [];
for (const weapon of [undefined, null, {}, { spec: WEAPONS.katana }, { spec: WEAPONS.spear, braceLead: undefined, chokeLead: undefined }]) {
  const before = JSON.stringify(weapon ?? null);
  PG.stepPoleGrip({ yaw: 0 }, weapon, null, undefined, H_STEP);
  out.stepPoleGripNothing.push(before === JSON.stringify(weapon ?? null));
}

out.slidingHandAlong = [];
{
  const specs = [['w:staff', WEAPONS.staff], ...['a0', 'a6', 'a115', 'a160', 'a204', 'b30', 'b100'].map((key) => [`g:${key}:w:staff`, PG.poleGripSpec(WEAPONS.staff, Number(key.slice(1)) * 0.01, key[0] === 'b')]),
    ['w:spear', WEAPONS.spear], ['w:longSpear', WEAPONS.longSpear]];
  for (const [name, spec] of specs) for (const offSide of [undefined, 1, -1]) for (let i = 0; i < 8; i += 1) {
    const reached = next() < 0.25 ? pick([0, -0, 1e-3, -1e-3, 1.0001e-3, NaN, 5, -5]) : between(-1.2, 1.2);
    const shortest = pick([0.2, 0.33, between(0, 0.6), 0, 3]);
    const clear = pick([0.08, WORLD.grip.headClear, 0]);
    const weapon = { spec, offSide };
    const result = PG.slidingHandAlong(weapon, reached, shortest, clear);
    out.slidingHandAlong.push([name, N(offSide), N(reached), N(shortest), N(clear), N(result), N(weapon.offSide)]);
  }
}
out.offHandSide = [];
for (const gripBase of ['u', 'w:staff']) for (const offSide of [undefined, 1, -1, 0, NaN]) {
  out.offHandSide.push([gripBase, N(offSide), N(PG.offHandSide({ gripBase: gripBase === 'u' ? undefined : WEAPONS.staff, offSide }))]);
}
out.offHandSideNull = [N(PG.offHandSide(undefined)), N(PG.offHandSide(null))];
out.gripDrawing = [];
for (const [name, base] of [['w:staff', WEAPONS.staff], ['w:longSpear', WEAPONS.longSpear], ['w:pike', WEAPONS.pike]]) for (const flipped of [false, true]) for (const lead of [0.06, 0.5, 1.15, base.length, 2.3, NaN]) {
  const drawing = PG.gripDrawing({ gripBase: base, grip: { lead, flipped } });
  out.gripDrawing.push([name, N(lead), flipped, drawing.flipped, N(drawing.shift)]);
}
out.gripDrawingNone = [PG.gripDrawing(undefined), PG.gripDrawing(null), PG.gripDrawing({ spec: WEAPONS.staff })];

// ---- jump.js ------------------------------------------------------------------------------------------------------------------------------------
const BODIES = [];
const bodyIndex = new Map();
const bodyOut = (body) => ({
  muscleForce: V(body.muscleForce), motorForce: V(body.motorForce), masses: V(body.masses), topSpeed: V(body.topSpeed), thigh: N(body.lengths.thigh), shank: N(body.lengths.shank),
  joints: N(body.joints), gearFoot: N(body.gear?.foot), aerobic: N(body.aerobic), boneDensity: N(body.boneDensity),
});
/** The index of a body's fields as they are now in BODIES (equal records shared). */
function bodyRef(body) {
  const record = bodyOut(body);
  const key = JSON.stringify(record);
  if (!bodyIndex.has(key)) {
    bodyIndex.set(key, BODIES.length);
    BODIES.push(record);
  }
  return bodyIndex.get(key);
}
const cacheOut = (cache) => ({ legForce: N(cache.legForce), shortening: N(cache.shortening), legLength: N(cache.legLength), massKg: N(cache.massKg), joints: N(cache.joints), foot: N(cache.foot) });
const modelOut = (m) => ({ v: N(m.v), height: N(m.height), flight: N(m.flight), force: N(m.force), push: N(m.push), cost: N(m.cost), can: m.can });
const LANDING_KEYS = ['speed', 'force', 'kN', 'ratio', 'dip', 'seconds', 'buckle', 'stumble', 'fall', 'legDamage', 'bruise', 'fracture', 'fractureFrom', 'trunk', 'stamina', 'recover'];
const landingOut = (l) => {
  if (Object.keys(l).join() !== LANDING_KEYS.join()) throw new Error('jumpLanding keys changed');
  return Object.fromEntries(LANDING_KEYS.map((key) => [key, typeof l[key] === 'boolean' ? l[key] : N(l[key])]));
};
const legsOut = (legs) => (legs === undefined ? 'u' : { l: N(legs.l), r: N(legs.r) });
const wadingOut = (fighter) => (!fighter?.wading ? 'u' : { jump: typeof fighter.wading.jump === 'number' ? N(fighter.wading.jump) : 'u' });
/** The fighter as jumpOf and jumpLanding read it: his body (BODIES), his cache if it is of this body (else 'u': made again), his wading. */
const jumpFighterOut = (fighter) => ({
  body: bodyRef(fighter.body),
  cache: fighter.jumpBody && fighter.jumpBody.body === fighter.body ? cacheOut(fighter.jumpBody) : 'u',
  wading: wadingOut(fighter),
});
const builds = [];
for (const key of Object.keys(PRESETS)) builds.push([key, {}]);
for (const [preset, change] of [['light', { age: 75 }], ['light', { age: 45 }], ['street', { bodyFat: 0.35 }], ['street', { bodyFat: 0.12 }], ['light', { age: 90 }]]) builds.push([preset, change]);
const built = builds.map(([preset, change]) => {
  const raw = { ...structuredClone(PRESETS[preset]), ...change };
  if (change.bodyFat !== undefined) delete raw.calories;
  return physics.createWorld([{ inputs: normaliseInputs(raw), corner: 'red' }], { seed: 1 }).fighters[0];
});
out.jumpBody = built.map((fighter) => [bodyRef(fighter.body), cacheOut(J.jumpBody(fighter.body))]);
// A body with no muscleForce (motorForce read), no joints, no gear, no aerobic, no bone density.
{
  const b = built[1].body;
  const bare = { motorForce: b.motorForce, masses: b.masses, topSpeed: b.topSpeed, lengths: { thigh: b.lengths.thigh, shank: b.lengths.shank } };
  out.jumpBody.push([bodyRef(bare), cacheOut(J.jumpBody(bare))]);
  built.push({ body: bare });
}
const LEGS = [undefined, { l: 1, r: 1 }, { l: 0, r: 0 }, { l: 1, r: 0 }, { l: 0.5, r: 0.75 }, { l: -0.5, r: 0.2 }, { l: 1.4, r: 1.2 }, { l: NaN, r: 1 }];
out.jumpOf = [];
out.jumpLanding = [];
for (const fighter of built) {
  for (let i = 0; i < 12; i += 1) {
    const legs = i === 0 ? undefined : pick(LEGS);
    const strength = i === 0 ? undefined : pick([undefined, 1, 0.6, 0, -1, 2]);
    const wade = i === 0 ? undefined : pick([undefined, WORLD.jump.wade, 0.3]);
    const subject = { body: fighter.body };
    if (next() < 0.25) subject.wading = pick([{ gear: {} }, { jump: 0.3 }, { jump: NaN }, { jump: '0.4' }]);
    const options = {};
    if (legs !== undefined) options.legs = legs;
    if (strength !== undefined) options.strength = strength;
    if (wade !== undefined) options.wade = wade;
    const before = jumpFighterOut(subject);
    const omit = next() < 0.05;
    const model = omit ? J.jumpOf(subject) : J.jumpOf(subject, options);
    out.jumpOf.push([before, omit ? 'u' : legsOut(legs), omit ? 'u' : N(strength), omit ? 'u' : N(wade), modelOut(model)]);
  }
  for (let i = 0; i < 12; i += 1) {
    const legs = i === 0 ? undefined : pick(LEGS);
    const strength = i === 0 ? undefined : pick([undefined, 1, 0.6, 0.01]);
    const speed = pick([0, 1, 3, 4.43, 6.26, 8, 20, -2, NaN, between(0, 12)]);
    const subject = { body: fighter.body };
    const options = {};
    if (legs !== undefined) options.legs = legs;
    if (strength !== undefined) options.strength = strength;
    const before = jumpFighterOut(subject);
    out.jumpLanding.push([before, N(speed), legsOut(legs), N(strength), landingOut(J.jumpLanding(subject, speed, options))]);
  }
}
// The cache: kept while his body is the same object (even where its numbers have changed since), made again for another body.
out.jumpCache = [];
{
  const fighter = { body: built[0].body };
  const first = J.jumpOf(fighter);
  const cache = fighter.jumpBody;
  fighter.jumpBody = { ...cache, legForce: cache.legForce * 0.5 };
  const kept = J.jumpOf(fighter);
  const keptCache = fighter.jumpBody;
  fighter.jumpBody = { ...cache, body: built[2].body };
  const remade = J.jumpOf(fighter);
  out.jumpCache.push({ body: bodyRef(built[0].body), first: modelOut(first), cache: cacheOut(cache), kept: modelOut(kept), keptSame: keptCache.legForce === cache.legForce * 0.5, remade: modelOut(remade), remadeOfBody: fighter.jumpBody.body === built[0].body });
}
out.wadeFactor = [
  ['null', N(J.wadeFactor(null))], ['undefined', N(J.wadeFactor(undefined))], ['{}', N(J.wadeFactor({}))], ['gear', N(J.wadeFactor({ wading: { gear: {} } }))],
  ['0.3', N(J.wadeFactor({ wading: { jump: 0.3 } }))], ['NaN', N(J.wadeFactor({ wading: { jump: NaN } }))], ['string', N(J.wadeFactor({ wading: { jump: '0.3' } }))], ['0', N(J.wadeFactor({ wading: { jump: 0 } }))],
];
const BLOCK_FLAGS = ['jump', 'air', 'crawling', 'mount', 'netted', 'pain', 'clinch', 'pin', 'pickup', 'finisher', 'kneel', 'tending', 'punch'];
const blockOut = (fighter) => (fighter === undefined || fighter === null ? 'u' : {
  state: fighter.state ?? 'u',
  flags: BLOCK_FLAGS.filter((flag) => Boolean(fighter[flag])),
  stagger: N(fighter.stagger), dazed: N(fighter.dazed), jumpReadyAt: N(fighter.jumpReadyAt),
});
out.jumpBlocked = [];
for (const fighter of [undefined, null]) out.jumpBlocked.push([blockOut(fighter), N(0), J.jumpBlocked(fighter, 0)]);
for (let i = 0; i < 300; i += 1) {
  const fighter = { state: next() < 0.85 ? 'up' : pick(['down', 'out', 'u']) };
  if (fighter.state === 'u') delete fighter.state;
  for (const flag of BLOCK_FLAGS) if (next() < 0.06) fighter[flag] = pick([{}, 1, true, 'x']);
  if (next() < 0.15) fighter.stagger = pick([0, 0.2, -1, NaN]);
  if (next() < 0.15) fighter.dazed = pick([0, 0.5, NaN]);
  if (next() < 0.4) fighter.jumpReadyAt = pick([0, 1.5, 3, -Infinity, NaN]);
  const time = pick([0, 1, 2, 5]);
  out.jumpBlocked.push([blockOut(fighter), N(time), J.jumpBlocked(fighter, time)]);
}

// ---- the simulation's own calls: fights with the recorder on ------------------------------------------------------------------------------
const strokeIds = new Map();
const strokeId = (stroke) => {
  if (!strokeIds.has(stroke)) strokeIds.set(stroke, strokeIds.size);
  return strokeIds.get(stroke);
};
const poleStrokeOut = (stroke) => (stroke === undefined || stroke === null ? null : { t: N(stroke.t), duration: N(stroke.spec.duration), lead: N(stroke.spec.lead), fromDir: V(stroke.spec.from?.dir) });
const fightWeapon = (weapon, stroke) => weapon === undefined || weapon === null ? 'u' : {
  spec: specName(weapon.spec), gripBase: specName(weapon.gripBase), gripSpec: specName(weapon.gripSpec),
  grip: weapon.grip === undefined ? 'u' : { lead: N(weapon.grip.lead), flipped: weapon.grip.flipped },
  dir: V(weapon.dir), offSide: N(weapon.offSide), braceLead: N(weapon.braceLead), chokeLead: N(weapon.chokeLead),
  gripStroke: weapon.gripStroke === undefined ? 'u' : weapon.gripStroke === stroke ? 'same' : 'other',
};
const usable = (...names) => names.every((name) => name !== 'x');
Object.assign(capture, {
  weaponInertia: { entry: (_, result, spec, reach) => (usable(specName(spec)) ? [specName(spec), N(reach), N(result)] : null) },
  strokeHeft: { entry: (_, result, spec, reach, move) => (usable(specName(spec)) ? [specName(spec), N(reach), moveOut(move), N(result)] : null) },
  swingEffort: { entry: (_, result, spec, reach, move) => (usable(specName(spec)) ? [specName(spec), N(reach), moveOut(move), N(result)] : null) },
  bowShotCost: { entry: (_, result, spec, draw) => (usable(specName(spec)) ? [specName(spec), N(draw), N(result)] : null) },
  guardCatch: { entry: (_, result, spec, hand, dir, from, to, radius) => (usable(specName(spec)) ? [specName(spec), V(hand), V(dir), V(from), V(to), N(radius), catchOut(result)] : null) },
  guardShelters: { entry: (_, result, spec, hand, dir, from, to, radius) => (usable(specName(spec)) ? [specName(spec), V(hand), V(dir), V(from), V(to), N(radius), result] : null) },
  gatheredPast: { entry: (_, result, stroke, liveUntil) => [stroke ? { t: N(stroke.t), windup: N(stroke.spec.windup), live: N(liveUntil(stroke.spec)) } : null, result] },
  jumpOf: {
    before: (fighter) => jumpFighterOut(fighter),
    entry: (before, result, fighter, options) => [before, legsOut(options?.legs), N(options?.strength), N(options?.wade), modelOut(result)],
  },
  jumpLanding: {
    before: (fighter) => jumpFighterOut(fighter),
    entry: (before, result, fighter, speed, options) => [before, N(speed), legsOut(options?.legs), N(options?.strength), landingOut(result)],
  },
  jumpBlocked: { entry: (_, result, fighter, time) => [blockOut(fighter), N(time), result] },
  stepPoleGrip: {
    before: (fighter, weapon, stroke, style) => ({ yaw: N(fighter.yaw), weapon: fightWeapon(weapon, stroke), stroke: poleStrokeOut(stroke), guardLead: N(style?.weaponGuard?.lead), style: style === undefined ? 'u' : 'o' }),
    entry: (before, _, fighter, weapon, stroke, style, h) => (JSON.stringify(before).includes('"x"') ? null : [before, N(h), fightWeapon(weapon, stroke)]),
  },
  slidingHandAlong: {
    before: (weapon) => ({ spec: specName(weapon.spec), offSide: N(weapon.offSide) }),
    entry: (before, result, weapon, reached, shortest, clear) => (usable(before.spec) ? [before, N(reached), N(shortest), N(clear), N(result), N(weapon.offSide)] : null),
  },
  offHandSide: { entry: (_, result, weapon) => [weapon?.gripBase ? 'base' : 'u', N(weapon?.offSide), N(result)] },
});

const FIGHT_SECONDS = 12;
const fightOut = (world, seconds) => {
  for (let second = 0; second < seconds && !physics.boutWinner(world); second += 1) physics.advance(world, 1, (current, dt) => thinkAll(current, dt));
};
const fightsRun = [];
const fight = (name, make, drive) => {
  perFight = {};
  distinct = {};
  recording = true;
  try {
    const world = make();
    drive(world);
  } finally {
    recording = false;
  }
  fightsRun.push(name);
};
fight('pair:shaolin:plate', () => cases.duel('shaolin', 'plate', 1), (world) => fightOut(world, FIGHT_SECONDS));
fight('staff:1.5:parrying', () => cases.duel('shaolin', 'plate', 1), (world) => {
  const [monk, knight] = world.fighters;
  physics.placeFighter(monk, -0.75, 0);
  physics.placeFighter(knight, 0.75, 0);
  const think = (current, dt) => thinkAll(current, dt, new Set([monk.id]));
  physics.advance(world, 0.3, think);
  monk.cooldown = 9;
  physics.throwPunch(world, monk, 'staffSmash', 'head');
  physics.advance(world, 1.4, think);
});
fight('matrix:staff:footman', () => cases.kitDuel({ style: 'staff', outfit: 'footman' }, { style: 'longsword', outfit: 'footman' }, 1), (world) => fightOut(world, FIGHT_SECONDS));
fight('matrix:spear:knight', () => cases.kitDuel({ style: 'spear', outfit: 'knight' }, { style: 'longsword', outfit: 'knight' }, 1), (world) => fightOut(world, FIGHT_SECONDS));
fight('matrix:zweihander:samurai', () => cases.kitDuel({ style: 'zweihander', outfit: 'samurai' }, { style: 'longsword', outfit: 'samurai' }, 1), (world) => fightOut(world, FIGHT_SECONDS));
fight('matrix:katana:commoner', () => cases.kitDuel({ style: 'katana', outfit: 'commoner' }, { style: 'longsword', outfit: 'commoner' }, 1), (world) => fightOut(world, FIGHT_SECONDS));
fight('pair:doppelsoeldner:footSpear', () => cases.duel('doppelsoeldner', 'footSpear', 1), (world) => fightOut(world, FIGHT_SECONDS));
fight('pair:doppelsoeldner:halberdier', () => cases.duel('doppelsoeldner', 'halberdier', 1), (world) => fightOut(world, FIGHT_SECONDS));
fight('pair:hammer:plate', () => cases.duel('hammer', 'plate', 1), (world) => fightOut(world, FIGHT_SECONDS));
fight('team:2v2', () => cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7), (world) => {
  for (let index = 0; index < 900 && !physics.boutWinner(world); index += 1) {
    thinkAll(world, 1 / 60);
    physics.step(world, 1 / 60);
  }
});
fight('battle:sarhu60', () => cases.scaledBattle('sarhu', 60, 1), (world) => {
  for (let index = 0; index < 600; index += 1) {
    thinkAll(world, 1 / 60);
    physics.step(world, 1 / 60);
  }
});
for (const preset of ['light', 'knight', 'sumo', 'starved']) {
  fight(`jump:${preset}`, () => jumpTool.jumper({ preset }).world, (world) => jumpTool.measureJump(world, world.fighters[0]));
  for (const metres of [1, 2.5]) fight(`drop:${preset}:${metres}`, () => null, () => jumpTool.dropOff(preset, metres, {}, 1));
}
out.fights = { run: fightsRun };
for (const name of Object.keys(capture)) out.fights[name] = records[name] ?? [];
out.bodies = BODIES;

writeGolden('physics-helpers', out);
console.log(Object.entries(out.fights).map(([k, v]) => `${k} ${v.length}`).join(', '));
