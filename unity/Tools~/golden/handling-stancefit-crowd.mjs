// Golden data for src/handling.js, src/stancefit.js and src/crowdgrid.js (slice C4b): node unity/Tools~/golden/handling-stancefit-crowd.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/handling-stancefit-crowd.json
// Every export of the three modules, run by the real modules.
//  handling: every weapon and every make spread over it (physics.js madeSpec) against 24 real bodies (presets, the stancefit test's three, two fights' men)
//    and the edges (undefined and null spec, flagged spec, bows and crossbows over pulls: 0, -0, NaN, the infinities, tiny, huge), with HANDLING as it is and
//    with it perturbed (the oracle's --perturb on a table); drawShares and crossbowSpan alone over pulls.
//  stancefit: the bodies as stancefit reads them (see `view`): real ones (every preset, the test's young/old/heavy, a fight's men) and made-up ones with fields
//    missing, NaN, 0, short rows; stanceAbility (and that a second call returns the one object, even if the body changed), freshShare, armHold, fitStance over
//    every distinct stance of STYLES (and each lunge spread over its stance as the test does) and edge stances, kickCeiling.
//  crowdgrid: the calls physics.js, ai.js, finisher.js, mounted.js and tableduel.js make (crowdNear points and segments, crowdEach, crowdAnyAlong, crowdFirst,
//    crowdNearest, withCrowdGrid nested, off, throwing) over the real hips of two fights (a world's fighters at its start and after a fight), a seeded crowd of 500
//    and edge crowds (empty, one, all the same spot, men with no place, men added after the fill, men moved since). The radii and widths are the callers' own
//    constants (AI, FINISHER, TABLE_DUEL, WORLD); the arguments are the real men's hips. Each call records what it returned and the order it put its men
//    to the callbacks.
// Encoding: a number is `f64` ("<JS text> <bits hex>"), undefined is "u", null is null. A weapon spec is "w:<kind>" or "m:<kind>:<make>"; undefined "u", null "null".
// The expectations are the JS's own results.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`handling-stancefit-crowd golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const H = await load('src/handling.js');
const SF = await load('src/stancefit.js');
const CG = await load('src/crowdgrid.js');
const { WEAPONS } = await load('src/weapons.js');
const { STYLES } = await load('src/moves.js');
const { PRESETS, buildBody, FRAMES, P } = await load('src/body.js');
const { caloriesForBodyFat } = await load('src/physiology.js');
const { scenarioWorld } = await load('src/scenarios.js');
const { advance } = await load('src/physics.js');
const { thinkAll, AI } = await load('src/ai.js');
const { FINISHER } = await load('src/finisher.js');
const { TABLE_DUEL } = await load('src/tableduel.js');
const { WORLD } = await load('src/physics/config.js');

// ---- a seeded generator (mulberry32), local to this script ----------------------------------------------------------------------------------
let state = 4120457;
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
const V = (x) => (x === undefined ? 'u' : x === null ? null : x.map(N));
// A row of values in one string (the golden stays small): numbers as f64 text, `u` undefined, `n` null, booleans 1/0.
const pk = (...parts) => parts.map((part) => (part === null ? 'n' : part === true ? '1' : part === false ? '0' : String(part))).join('|');
const tryIt = (fn) => {
  try {
    return { value: fn() };
  } catch (error) {
    return { threw: error.constructor.name };
  }
};
const EDGE = [0, -0, NaN, Infinity, -Infinity, 1, -1, 0.5, 1e-9, 1e300];

const out = {};

// ============================================================================================================================================
// bodies
// ============================================================================================================================================
const manOf = (inputs, bodyFat) => buildBody({ ...PRESETS.taekwondo, ...inputs, calories: Math.round(caloriesForBodyFat({ ...PRESETS.taekwondo, ...inputs }, bodyFat, FRAMES[inputs.frame ?? 'small'].lean)) });
const BODIES = new Map(); // name -> body object
for (const key of Object.keys(PRESETS)) BODIES.set(`preset:${key}`, buildBody(PRESETS[key]));
BODIES.set('test:young', buildBody(PRESETS.taekwondo));
BODIES.set('test:old', manOf({ age: 80, heightCm: 170, frame: 'medium', exercise: 0.35 }, 0.24));
BODIES.set('test:heavy', manOf({ age: 38, heightCm: 176, frame: 'large', exercise: 0.35 }, 0.33));
for (const [age, exercise, frame] of [[20, 0.9, 'small'], [45, 0.2, 'medium'], [60, 0.5, 'large'], [90, 0.1, 'medium']]) BODIES.set(`aged:${age}:${exercise}:${frame}`, manOf({ age, exercise, frame, heightCm: 168 }, 0.2));
// two real fights' men (the bodies their fighters hold at the start)
const fights = {};
for (const [key, seconds] of [['sarhu', 0], ['wokou', 0]]) {
  const world = scenarioWorld(key, 2);
  if (seconds) advance(world, seconds, (current, dt) => thinkAll(current, dt));
  fights[key] = world;
  for (let index = 0; index < world.fighters.length; index += 7) BODIES.set(`${key}:${index}`, world.fighters[index].body);
}

// made-up bodies: only what the module reads (nested as the source's body), with fields missing, NaN, 0, a short row
const row = (value) => Array.from({ length: 15 }, (_, index) => value + index);
const FAKES = {
  'fake:full': { muscleForce: row(300), strikeForce: row(100), massKg: 75, joints: 0.9, inputs: { training: 0.7 }, segments: { rUpperArm: { mass: 2.1 }, rForearm: { mass: 1.4 } }, lengths: { ankle: 0.08, shank: 0.42, thigh: 0.45 }, reach: 0.7 },
  'fake:bare': { massKg: 70, lengths: { ankle: 0.08, shank: 0.4, thigh: 0.4 } },
  'fake:nolengths': { muscleForce: row(300), massKg: 75, strikeForce: row(100), reach: 0.7 },
  'fake:zeromass': { muscleForce: row(300), massKg: 0, lengths: { ankle: 0.08, shank: 0.4, thigh: 0.4 }, strikeForce: row(100), reach: 0.7 },
  'fake:nanjoints': { muscleForce: row(300), massKg: 75, joints: NaN, inputs: { training: NaN }, segments: { rUpperArm: { mass: NaN }, rForearm: {} }, lengths: { ankle: 0.08, shank: 0.4, thigh: 0.4 } },
  'fake:zerojoints': { muscleForce: row(300), massKg: 75, joints: 0, inputs: { training: 0 }, segments: { rUpperArm: { mass: 0 }, rForearm: { mass: 0 } }, lengths: { ankle: 0.08, shank: 0.4, thigh: 0.4 } },
  'fake:shortrow': { muscleForce: [100, 200, 300], strikeForce: [1, 2, 3], massKg: 75, lengths: { ankle: 0.08, shank: 0.4, thigh: 0.4 }, reach: 0.7 },
  'fake:strong': { muscleForce: row(2000), strikeForce: row(900), massKg: 60, joints: 1, inputs: { training: 1 }, segments: { rUpperArm: { mass: 1 }, rForearm: { mass: 1 } }, lengths: { ankle: 0.08, shank: 0.45, thigh: 0.5 }, reach: 0.8 },
  'fake:weak': { muscleForce: row(10), strikeForce: row(5), massKg: 120, joints: 0.3, inputs: { training: 0 }, lengths: { ankle: 0.08, shank: 0.4, thigh: 0.4 }, reach: 0.5 },
  'fake:inf': { muscleForce: row(Infinity), strikeForce: row(Infinity), massKg: Infinity, joints: Infinity, lengths: { ankle: Infinity, shank: 0, thigh: -1 }, reach: Infinity },
};
for (const [name, body] of Object.entries(FAKES)) BODIES.set(name, body);

/** What the C# seams read of a body, as the source's own `?.` and `??` read it (undefined: "u"). */
const view = (body) => ({
  muscleForce: V(body.muscleForce),
  strikeForce: V(body.strikeForce),
  massKg: N(body.massKg),
  joints: N(body.joints),
  training: N(body.inputs?.training),
  upperArm: N(body.segments?.rUpperArm?.mass),
  forearm: N(body.segments?.rForearm?.mass),
  ankle: N(body.lengths?.ankle),
  shank: N(body.lengths?.shank),
  thigh: N(body.lengths?.thigh),
  hasLengths: body.lengths !== undefined && body.lengths !== null,
  headRadius: N(body.lengths?.headRadius),
  reach: N(body.reach),
  heightM: N(body.heightM),
});
// real bodies can hold numbers where the seam says number: the view keeps them as they are
out.bodies = {};
for (const [name, body] of BODIES) out.bodies[name] = view(body);

// ============================================================================================================================================
// handling.js
// ============================================================================================================================================
const SPECS = new Map();
for (const [kind, spec] of Object.entries(WEAPONS)) SPECS.set(`w:${kind}`, spec);
for (const [kind, spec] of Object.entries(WEAPONS)) for (const make of Object.keys(spec.makes ?? {})) SPECS.set(`m:${kind}:${make}`, { ...spec, ...spec.makes[make] });
const specOf = (name) => (name === 'u' ? undefined : name === 'null' ? null : SPECS.get(name));
const HANDLING_BODIES = ['test:young', 'test:old', 'test:heavy', 'aged:20:0.9:small', 'aged:90:0.1:medium', 'fake:full', 'fake:shortrow', 'fake:strong', 'fake:weak', 'fake:nolengths', 'fake:zeromass', 'fake:inf']
  .concat(['preset:heavy', 'preset:light', 'preset:sumo', 'preset:longbow', 'preset:crossbow', 'preset:hanCrossbow', 'preset:pike', 'preset:knight', 'preset:samurai', 'preset:staff', 'sarhu:7', 'wokou:7']);
// handling needs strikeForce and reach: the real ones and the fakes that have them
const keyOf = (result) => {
  const keys = Object.keys(result).join(',');
  if (keys === 'canHold,holdLoad,speed,draw,drawTime') return 'plain';
  if (keys === 'canHold,holdLoad,speed,draw,drawEnergy,drawTime') return 'bow';
  if (keys === 'canHold,holdLoad,speed,draw,drawTime,canSpan,reloadSeconds') return 'span';
  throw new Error(`handling keys ${keys}`);
};
const handled = (result) => pk(keyOf(result), result.canHold, N(result.holdLoad), N(result.speed), N(result.draw), N(result.drawEnergy), N(result.drawTime), result.canSpan === undefined ? 'u' : result.canSpan, N(result.reloadSeconds));
const specNames = [...SPECS.keys(), 'u', 'null'];
out.handling = {};
out.handling.table = Object.fromEntries(Object.entries(H.HANDLING).map(([key, value]) => [key, N(value)]));
out.handling.keys = Object.keys(H.HANDLING);
out.handling.cases = {};
for (const bodyName of HANDLING_BODIES) {
  const body = BODIES.get(bodyName);
  const list = {};
  for (const specName of specNames) {
    const run = tryIt(() => handled(H.handling(body, specOf(specName))));
    list[specName] = run.threw ? `threw:${run.threw}` : run.value;
  }
  out.handling.cases[bodyName] = list;
}
// HANDLING perturbed as the oracle does (a table's key times a factor), then put back
out.handling.perturbed = [];
for (const [key, factor] of [['referenceArmN', 1.3], ['drawPerArmN', 0.7], ['inertiaWeight', 2], ['holdLever', 1.1], ['minSpeed', 2], ['spanQuickest', 0.5], ['referencePullN', 1.5], ['drawEase', 0.9]]) {
  const before = H.HANDLING[key];
  H.HANDLING[key] = before * factor;
  try {
    const list = {};
    for (const bodyName of ['test:young', 'test:old', 'fake:weak']) {
      list[bodyName] = {};
      for (const specName of specNames) {
        const run = tryIt(() => handled(H.handling(BODIES.get(bodyName), specOf(specName))));
        list[bodyName][specName] = run.threw ? `threw:${run.threw}` : run.value;
      }
    }
    out.handling.perturbed.push({ key, value: N(H.HANDLING[key]), cases: list });
  } finally {
    H.HANDLING[key] = before;
  }
}
const PULLS = [0, -0, NaN, Infinity, -Infinity, 1e-9, 1e-7, 1, 50, 150, 300, 500, 580, 600, 900, 1500, 1e6, -5, 2.5e-6];
out.handling.drawShares = {};
for (const specName of [...SPECS.keys()].filter((name) => SPECS.get(name).drawN || SPECS.get(name).bow || name === 'w:pike')) {
  out.handling.drawShares[specName] = PULLS.map((pull) => { const run = tryIt(() => H.drawShares(SPECS.get(specName), pull)); return run.threw ? `threw:${run.threw}` : pk(N(run.value.draw), N(run.value.drawEnergy), Object.keys(run.value).join(',')); });
}
out.handling.drawSharesPulls = PULLS.map(N);
out.handling.crossbowSpan = {};
for (const specName of SPECS.keys()) {
  const spec = SPECS.get(specName);
  if (!spec.shot) continue;
  out.handling.crossbowSpan[specName] = PULLS.map((pull) => { const run = tryIt(() => H.crossbowSpan(spec.shot, pull)); return run.threw ? `threw:${run.threw}` : pk(run.value.canSpan, N(run.value.reloadSeconds), Object.keys(run.value).join(',')); });
}

// ============================================================================================================================================
// stancefit.js
// ============================================================================================================================================
const STAMINAS = [undefined, 0, 0.3, 0.5, 1, 1.5, -1, NaN];
const HELD = [undefined, 0, 0.9, 3, NaN];
out.stancefit = {};
out.stancefit.table = {
  legs: Object.fromEntries(Object.entries(SF.STANCE_FIT.legs).map(([key, value]) => [key, N(value)])),
  jointPower: N(SF.STANCE_FIT.jointPower),
  arms: { full: N(SF.STANCE_FIT.arms.full) },
  guardDrop: N(SF.STANCE_FIT.guardDrop),
  spent: N(SF.STANCE_FIT.spent),
  kick: { lift: N(SF.STANCE_FIT.kick.lift), trained: SF.STANCE_FIT.kick.trained.map(N), legsFull: N(SF.STANCE_FIT.kick.legsFull), least: N(SF.STANCE_FIT.kick.least) },
};
out.stancefit.staminas = STAMINAS.map(N);
out.stancefit.held = HELD.map(N);
out.stancefit.freshShare = STAMINAS.map((stamina) => N(SF.freshShare(stamina)));
// stances: every distinct stance of STYLES, the lunge of the two that have one spread over its stance (the test's `lunge`), and edges
const STANCE_FIELDS = ['blade', 'crouch', 'width', 'lean', 'guardHeight', 'weight'];
const stanceView = (stance) => (stance === undefined ? 'u' : stance === null ? null : { ...Object.fromEntries(STANCE_FIELDS.map((key) => [key, N(stance[key])])), hasGuard: stance.guard !== undefined, hasLunge: stance.lunge !== undefined });
const STANCES = new Map();
const seen = new Map();
const addStance = (name, stance) => {
  const text = JSON.stringify(stance, (key, value) => (typeof value === 'number' && !Number.isFinite(value) ? String(value) : value));
  if (seen.has(text)) return;
  seen.set(text, name);
  STANCES.set(name, stance);
};
for (const [key, style] of Object.entries(STYLES)) {
  if (!style.stance) continue;
  addStance(`style:${key}`, style.stance);
  if (style.stance.lunge) addStance(`lunge:${key}`, { ...style.stance, ...style.stance.lunge });
}
const EDGE_STANCES = {
  'edge:empty': {},
  'edge:crouch': { crouch: 0.3 },
  'edge:crouchfree': { crouch: 0.04 },
  'edge:crouchbelow': { crouch: 0.01 },
  'edge:weight': { weight: 0.4 },
  'edge:weightneg': { weight: -0.4 },
  'edge:weightzero': { weight: 0 },
  'edge:guardheight': { guardHeight: 0.2 },
  'edge:all': { crouch: 0.3, weight: 0.5, guardHeight: 0.1, lean: 0.1, width: 0.5, blade: 0.2 },
  'edge:nan': { crouch: NaN, weight: NaN, guardHeight: NaN },
  'edge:inf': { crouch: Infinity, weight: -Infinity, guardHeight: Infinity },
};
for (const [name, stance] of Object.entries(EDGE_STANCES)) STANCES.set(name, stance);
out.stancefit.stances = Object.fromEntries([...STANCES].map(([name, stance]) => [name, stanceView(stance)]));
out.stancefit.cases = {};
const STANCE_BODIES = [...BODIES.keys()].filter((name) => name.startsWith('fake:') || name.startsWith('test:') || name.startsWith('aged:') || (name.startsWith('preset:') && Object.keys(PRESETS).indexOf(name.slice(7)) % 20 === 0) || name === 'sarhu:7' || name === 'wokou:14');
out.stancefit.fitBodies = STANCE_BODIES;
for (const name of BODIES.keys()) {
  const body = BODIES.get(name);
  // (A second body object of the same fields, for the call that reads a body nobody has asked about: the memo is per object.)
  const copy = (() => {
    if (FAKES[name]) return structuredClone(FAKES[name]);
    return body;
  })();
  const record = {};
  const ability = tryIt(() => SF.stanceAbility(copy));
  record.ability = ability.threw ? `threw:${ability.threw}` : pk(N(ability.value.legs), N(ability.value.armForce), N(ability.value.armKg), N(ability.value.kick), Object.keys(ability.value).join(','));
  record.again = ability.threw ? 'threw' : SF.stanceAbility(copy) === ability.value;
  record.armHold = HELD.map((held) => pk(...STAMINAS.map((stamina) => { const run = tryIt(() => (held === undefined ? SF.armHold(copy, undefined, stamina) : SF.armHold(copy, held, stamina))); return run.threw ? `threw:${run.threw}` : N(run.value); })));
  record.kick = pk(...[undefined, 0, 0.45, NaN, -1, Infinity].map((length) => { const run = tryIt(() => SF.kickCeiling(copy, length)); return run.threw ? `threw:${run.threw}` : N(run.value); }));
  if (STANCE_BODIES.includes(name)) {
    record.fit = {};
    for (const [stanceName, stance] of STANCES) {
      record.fit[stanceName] = STAMINAS.map((stamina) => {
        const run = tryIt(() => SF.fitStance(stance, copy, stamina));
        if (run.threw) return `threw:${run.threw}`;
        const result = run.value;
        return pk(result === stance, N(result.crouch), N(result.weight), N(result.guardHeight), result.guard === stance.guard, result.lunge === stance.lunge, result === stance ? '' : Object.keys(result).join(','));
      });
    }
  }
  out.stancefit.cases[name] = record;
}
// fitStance with no stance (undefined, null): returned as it is
out.stancefit.noStance = [undefined, null].map((stance) => { const result = SF.fitStance(stance, BODIES.get('test:young')); return result === stance ? (stance === null ? 'null' : 'u') : 'other'; });
// the memo is the first reading: change the body after it and the fit is the same object, with the first values
{
  const body = structuredClone(FAKES['fake:full']);
  const first = SF.stanceAbility(body);
  const firstValues = [first.legs, first.armForce, first.armKg, first.kick].map(N);
  body.massKg = 200;
  body.muscleForce = row(5);
  const second = SF.stanceAbility(body);
  out.stancefit.memo = { same: first === second, values: firstValues, laterArmHold: N(SF.armHold(body, 0.9, 1)), laterKick: N(SF.kickCeiling(body)) };
}

// ============================================================================================================================================
// crowdgrid.js
// ============================================================================================================================================
out.crowd = {};
out.crowd.table = { enabled: CG.CROWD_GRID.enabled, slack: N(CG.CROWD_GRID.slack), cell: N(CG.CROWD_GRID.cell), keys: Object.keys(CG.CROWD_GRID).join(',') };
const hipLength = P.pelvis * 3 + 3;
// A man as the grid reads him: hips (x, z); 'short' a row too short to have hips, 'u' the same.
const manAt = (spec, id) => {
  const x = new Float64Array(spec === 'short' ? 3 : hipLength);
  if (spec !== 'short') {
    x[P.pelvis * 3] = spec[0];
    x[P.pelvis * 3 + 2] = spec[1];
  }
  return { id, x };
};
const hipsOf = (world) => world.fighters.map((man) => (man.x.length < hipLength ? 'short' : [man.x[P.pelvis * 3], man.x[P.pelvis * 3 + 2]]));
const encodeHips = (hips) => hips.map((spec) => (spec === 'short' ? 'short' : [N(spec[0]), N(spec[1])]));

/** Run a scenario's ops on a fresh world of those men; each op's answer and the order it put its men to the callbacks, as the source gives them. */
function runScenario(scenario) {
  const world = { fighters: scenario.hips.map(manAt) };
  const other = { fighters: world.fighters };
  const saved = { ...CG.CROWD_GRID };
  Object.assign(CG.CROWD_GRID, scenario.table ?? {});
  const log = [];
  const ids = (men) => (men === null ? null : men.map((man) => man.id));
  const idOf = (man) => (man === undefined ? 'u' : man === null ? null : man.id);
  const floorFrom = (man, x, z) => Math.hypot(man.x[P.pelvis * 3] - x, man.x[P.pelvis * 3 + 2] - z);
  function exec(op) {
    switch (op.op) {
      case 'near': {
        const found = CG.crowdNear(op.world === 'other' ? other : world, op.points, op.segments);
        return { ids: ids(found), distinct: found === null ? 'u' : found.length === new Set(ids(found)).size };
      }
      case 'each': {
        const visited = [];
        let grown = 0;
        const ret = CG.crowdEach(world, op.x, op.z, op.radius, (man) => {
          visited.push(man.id);
          if (op.grow && grown < op.grow) {
            grown += 1;
            world.fighters.push(manAt([op.x, op.z], world.fighters.length));
          }
        });
        return { ret, visited };
      }
      case 'any': {
        const tested = [];
        const hit = new Set(op.hits);
        const ret = CG.crowdAnyAlong(world, op.ax, op.az, op.bx, op.bz, op.width, (man) => { tested.push(man.id); return hit.has(man.id); });
        return { ret: ret === undefined ? 'u' : ret, tested };
      }
      case 'first': {
        const counted = [];
        const accepted = [];
        const counts = new Set(op.counts);
        const accept = new Set(op.accept);
        const ret = CG.crowdFirst(world, op.x, op.z, op.within, (man) => { counted.push(man.id); return counts.has(man.id); }, (man) => { accepted.push(man.id); return accept.has(man.id); });
        return { ret: idOf(ret), counted, accepted };
      }
      case 'nearest': {
        const measured = [];
        const ok = new Set(op.ok);
        const ret = CG.crowdNearest(world, op.x, op.z, (man) => { measured.push(man.id); return ok.has(man.id) ? floorFrom(man, op.x, op.z) + op.extra[man.id % op.extra.length] : Infinity; });
        return { ret: idOf(ret), measured };
      }
      case 'add':
        world.fighters.push(manAt([op.x, op.z], world.fighters.length));
        return {};
      case 'move':
        world.fighters[op.id].x[P.pelvis * 3] = op.x;
        world.fighters[op.id].x[P.pelvis * 3 + 2] = op.z;
        return {};
      case 'nest': {
        const inner = [];
        const ret = CG.withCrowdGrid(op.kind, world, () => { for (const sub of op.ops) inner.push(exec(sub)); return op.returns; });
        return { ret, inner };
      }
      case 'throw': {
        const inner = [];
        let thrown = false;
        try {
          CG.withCrowdGrid(op.kind, world, () => {
            for (const sub of op.ops) inner.push(exec(sub));
            throw new Error('stop');
          });
        } catch (error) {
          thrown = error.message === 'stop';
        }
        return { thrown, inner };
      }
      default:
        throw new Error(op.op);
    }
  }
  const run = (ops, into) => { for (const op of ops) into.push(exec(op)); };
  let returned;
  if (scenario.kind) returned = CG.withCrowdGrid(scenario.kind, world, () => { run(scenario.ops, log); return 'body'; });
  else run(scenario.ops, log);
  const after = [];
  run(scenario.after ?? [], after);
  Object.assign(CG.CROWD_GRID, saved);
  return { returned: returned === undefined ? 'u' : returned, log, after };
}

// ---- the encoding of an op: numbers as f64 ----
const E = (list) => list.map(N);
const encodeOp = (op) => {
  switch (op.op) {
    case 'near': return { op: 'near', world: op.world ?? 'same', points: op.points.map(E), segments: op.segments.map(E) };
    case 'each': return { op: 'each', x: N(op.x), z: N(op.z), radius: N(op.radius), grow: op.grow ?? 0 };
    case 'any': return { op: 'any', ax: N(op.ax), az: N(op.az), bx: N(op.bx), bz: N(op.bz), width: N(op.width), hits: op.hits };
    case 'first': return { op: 'first', x: N(op.x), z: N(op.z), within: N(op.within), counts: op.counts, accept: op.accept };
    case 'nearest': return { op: 'nearest', x: N(op.x), z: N(op.z), extra: E(op.extra), ok: op.ok };
    case 'add': return { op: 'add', x: N(op.x), z: N(op.z) };
    case 'move': return { op: 'move', id: op.id, x: N(op.x), z: N(op.z) };
    case 'nest': return { op: 'nest', kind: op.kind, returns: op.returns, ops: op.ops.map(encodeOp) };
    case 'throw': return { op: 'throw', kind: op.kind, ops: op.ops.map(encodeOp) };
    default: throw new Error(op.op);
  }
};
const encodeResult = (result) => {
  const one = (entry) => {
    const copy = { ...entry };
    if (entry.inner) copy.inner = entry.inner.map(one);
    return copy;
  };
  return { returned: result.returned, log: result.log.map(one), after: result.after.map(one) };
};

// ---- the ops a scenario runs, from a world's men: the callers' calls ----
const subset = (count, take) => Array.from({ length: take }, () => Math.floor(next() * count));
function opsFor(hips, rounds) {
  const placed = hips.filter((spec) => spec !== 'short' && Number.isFinite(spec[0]) && Number.isFinite(spec[1]));
  const at = () => (placed.length ? pick(placed) : [0, 0]);
  const ops = [];
  const count = hips.length;
  // the callers' radii and widths (ai.js, finisher.js, mounted.js, tableduel.js, physics.js)
  const radii = [AI.mateSpacing, AI.kickClearance, AI.markWithin, FINISHER.execute.reach, FINISHER.threat, TABLE_DUEL.near, WORLD.bodyReach * Math.SQRT2, 0.5, 1.6, 3, 8, 30, 120].filter((r) => r !== undefined);
  for (let round = 0; round < rounds; round += 1) {
    const [x, z] = at();
    const [x2, z2] = at();
    ops.push({ op: 'near', points: [[x, z, pick(radii)]], segments: [] });
    ops.push({ op: 'near', points: [[x, z, pick(radii)]], segments: [[x, z, x2, z2, pick([0.3, 0.8, 1.5, 3])]] });
    ops.push({ op: 'near', points: [[x, z, pick(radii)], [x2, z2, pick(radii)]], segments: [[x2, z2, x + 1, z - 1, 1]] });
    ops.push({ op: 'each', x, z, radius: pick(radii) });
    ops.push({ op: 'any', ax: x, az: z, bx: x2, bz: z2, width: pick([0.3, 0.8, 1.5]), hits: subset(count, Math.floor(next() * 3)) });
    ops.push({ op: 'first', x, z, within: pick([5, 12, 40, 80]), counts: subset(count, Math.ceil(count * 0.7)), accept: subset(count, Math.ceil(count * 0.3)) });
    ops.push({ op: 'nearest', x, z, extra: [0, 0.2, 0.5, 0], ok: subset(count, Math.ceil(count * 0.8)) });
  }
  return ops;
}

const scenarios = {};
const addScenario = (name, scenario) => {
  const { hips, kind, table, ops, after } = scenario;
  const result = runScenario(scenario);
  scenarios[name] = { hips: encodeHips(hips), kind: kind ?? null, table: table ? Object.fromEntries(Object.entries(table).map(([key, value]) => [key, typeof value === 'number' ? N(value) : value])) : null, ops: ops.map(encodeOp), after: (after ?? []).map(encodeOp), result: encodeResult(result) };
};
const randomHips = (count, spread, extra = []) => [...Array.from({ length: count }, () => [(next() - 0.5) * spread, (next() - 0.5) * spread]), ...extra];

// the real fights: every man's hips at the start; and after seconds of fighting (the think under the step's grid)
const sarhuHips = hipsOf(fights.sarhu);
const wokouWorld = scenarioWorld('wokou', 2);
advance(wokouWorld, 6, (current, dt) => thinkAll(current, dt));
const wokouHips = hipsOf(wokouWorld);
addScenario('sarhu-think', { hips: sarhuHips, kind: 'think', ops: opsFor(sarhuHips, 25), after: [{ op: 'near', points: [[0, 0, 5]], segments: [] }, { op: 'nearest', x: 0, z: 0, extra: [0], ok: [0] }, { op: 'first', x: 0, z: 0, within: 9, counts: [0], accept: [0] }, { op: 'any', ax: 0, az: 0, bx: 1, bz: 1, width: 1, hits: [] }, { op: 'each', x: 0, z: 0, radius: 3 }] });
addScenario('wokou-step', { hips: wokouHips, kind: 'step', ops: opsFor(wokouHips, 25) });
const crowd500 = randomHips(500, 80);
addScenario('crowd500-step', { hips: crowd500, kind: 'step', ops: opsFor(crowd500, 20) });
// men with no place, a short row, men added after the fill and men moved since
const oddHips = randomHips(120, 50, [[NaN, 3], [4, NaN], 'short', [Infinity, 0], [0, -Infinity], [NaN, NaN]]);
addScenario('odd-men', { hips: oddHips, kind: 'think', ops: [...opsFor(oddHips, 12), { op: 'add', x: 1, z: 1 }, { op: 'add', x: 500, z: -500 }, { op: 'move', id: 3, x: 40, z: 40 }, { op: 'move', id: 5, x: -30, z: 2 }, ...opsFor(oddHips, 12), { op: 'each', x: 1, z: 1, radius: 4, grow: 3 }, ...opsFor(oddHips, 4)] });
const allNaN = [[NaN, NaN], [NaN, 1], [1, NaN], 'short'];
addScenario('all-placeless', { hips: allNaN, kind: 'think', ops: opsFor(allNaN, 5).concat([{ op: 'near', points: [[0, 0, 1]], segments: [] }]) });
addScenario('empty', { hips: [], kind: 'step', ops: opsFor([], 4).concat([{ op: 'add', x: 2, z: 2 }, { op: 'near', points: [[2, 2, 1]], segments: [] }, { op: 'first', x: 2, z: 2, within: 5, counts: [0], accept: [0] }, { op: 'nearest', x: 2, z: 2, extra: [0], ok: [0] }]) });
addScenario('one-man', { hips: [[3, 4]], kind: 'step', ops: opsFor([[3, 4]], 6) });
const same = Array.from({ length: 30 }, () => [7, -7]);
addScenario('same-spot', { hips: same, kind: 'think', ops: opsFor(same, 8).concat([{ op: 'nearest', x: 7, z: -7, extra: [0], ok: Array.from({ length: 30 }, (_, i) => i) }, { op: 'first', x: 7, z: -7, within: 5, counts: Array.from({ length: 30 }, (_, i) => i), accept: [4, 9, 20] }]) });
const line = Array.from({ length: 40 }, (_, i) => [i * 1.7, 0]);
addScenario('line', { hips: line, kind: 'step', ops: opsFor(line, 14) });
// ties: two men on one spot, equal distances
const ties = [[0, 0], [10, 0], [-10, 0], [0, 10], [0, -10], [10, 0], [0, 0]];
addScenario('ties', { hips: ties, kind: 'step', ops: [{ op: 'nearest', x: 0, z: 0, extra: [0], ok: [0, 1, 2, 3, 4, 5, 6] }, { op: 'nearest', x: 5, z: 0, extra: [0, 0, 0, 0], ok: [1, 2, 3, 4, 5, 6] }, { op: 'first', x: 0, z: 0, within: 20, counts: [0, 1, 2, 3, 4, 5, 6], accept: [5, 6, 2] }, { op: 'first', x: 0, z: 0, within: 20, counts: [0, 1, 2, 3, 4, 5, 6], accept: [] }, { op: 'first', x: 100, z: 100, within: 1e9, counts: [0, 1, 2, 3, 4, 5, 6], accept: [3] }] });
// the table: other cells and slack, switched off
for (const [name, table] of [['cell1', { cell: 1 }], ['cell10', { cell: 10 }], ['cell0.5-slack0', { cell: 0.5, slack: 0 }], ['slack5', { slack: 5 }], ['slack-neg', { slack: -1 }]]) {
  const hips = randomHips(150, 40);
  addScenario(`table-${name}`, { hips, kind: 'think', table, ops: opsFor(hips, 12) });
}
{
  const hips = randomHips(30, 20);
  addScenario('off', { hips, kind: 'step', table: { enabled: false }, ops: opsFor(hips, 4) });
}
// bad arguments
{
  const hips = randomHips(60, 30);
  const bad = [];
  for (const a of [NaN, Infinity, -Infinity, 0, -0, -3, 1e300]) {
    bad.push({ op: 'near', points: [[a, 0, 2]], segments: [] }, { op: 'near', points: [[0, 0, a]], segments: [] }, { op: 'near', points: [], segments: [[a, 0, 3, 3, 1]] }, { op: 'near', points: [], segments: [[0, 0, 3, 3, a]] });
    bad.push({ op: 'each', x: a, z: 0, radius: 3 }, { op: 'each', x: 0, z: 0, radius: a });
    // (crowdAnyAlong walks a sample every half cell along the segment, crowdFirst and crowdNearest a ring of cells round the point until the bound
    // passes: an infinite or huge position, or a segment, is a loop that does not end in the source, so these take the finite ones.)
    const tame = Number.isFinite(a) && Math.abs(a) < 1e6;
    bad.push({ op: 'any', ax: tame ? a : NaN, az: 0, bx: 3, bz: 3, width: 1, hits: [] }, { op: 'any', ax: 0, az: 0, bx: 3, bz: 3, width: tame ? a : NaN, hits: [2] });
    bad.push({ op: 'first', x: tame ? a : NaN, z: 0, within: 20, counts: [0, 1, 2], accept: [1] }, { op: 'first', x: 0, z: 0, within: a, counts: [0, 1, 2, 3, 4, 5], accept: [1, 4] });
    bad.push({ op: 'nearest', x: tame ? a : NaN, z: 0, extra: [0], ok: [0, 1] }, { op: 'nearest', x: 0, z: 0, extra: [a], ok: [0, 1] });
  }
  bad.push({ op: 'near', points: [[1, 2]], segments: [[1, 2, 3]] }, { op: 'near', points: [[]], segments: [[]] }, { op: 'near', points: [[0, 0, 5]], segments: [[2, 2, 2, 2, 1]] });
  addScenario('bad-arguments', { hips, kind: 'think', ops: bad });
}
// withCrowdGrid: nested, the same kind inside itself, another world's, a throw
{
  const hips = randomHips(80, 30);
  const probe = [{ op: 'near', points: [[0, 0, 6]], segments: [] }, { op: 'each', x: 0, z: 0, radius: 6 }, { op: 'nearest', x: 0, z: 0, extra: [0], ok: [1, 2, 3, 4, 5, 6, 7] }];
  addScenario('nested', {
    hips,
    kind: 'step',
    ops: [...probe, { op: 'nest', kind: 'think', returns: 7, ops: [...probe, { op: 'add', x: 0, z: 0 }, ...probe] }, ...probe, { op: 'nest', kind: 'step', returns: 8, ops: probe }, ...probe, { op: 'throw', kind: 'think', ops: probe }, ...probe, { op: 'near', world: 'other', points: [[0, 0, 6]], segments: [] }],
    after: probe,
  });
  addScenario('nested-no-outer', { hips, ops: [...probe, { op: 'nest', kind: 'think', returns: 'a', ops: probe }, ...probe, { op: 'throw', kind: 'step', ops: probe }, ...probe], after: probe });
  addScenario('throw-outer-same-kind', { hips, ops: [{ op: 'nest', kind: 'step', returns: 1, ops: [{ op: 'nest', kind: 'step', returns: 2, ops: probe }, ...probe] }, ...probe] });
}
out.crowd.scenarios = scenarios;
// A body that is not a kind
out.crowd.badKind = (() => {
  try {
    CG.withCrowdGrid('thunk', { fighters: [] }, () => 1);
    return 'no throw';
  } catch (error) {
    return error.constructor.name;
  }
})();

writeGolden('handling-stancefit-crowd', out);
