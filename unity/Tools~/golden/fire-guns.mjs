// Golden data for src/physics/flame.js, src/physics/artillery.js and src/tableduel.js (slice C7.5e): node unity/Tools~/golden/fire-guns.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/fire-guns.json
// Tables: FLAME, ARTILLERY and TABLE_DUEL walked leaf by leaf in Object.keys order (a number f64, a string or boolean itself, an object its
// key list, an array its length); strengthTables' `strengths` (tableduel.js:92) entry by entry.
// Functions: each run by the real module over fixed inputs, the private ones (ballShape, ballReferenceLoss, gunMuzzle, gunInArc, crewFit,
// gunCrewAt, gunProjectile, ballGroundOnPath, ballGraze; fireExposure, machineHeating, warmed; strengthTables) compiled from the module's own
// text with the module constants they read bound to the module's own objects. Only the paths that reach no other slice's code (the C# port
// throws NotPortedException there): ballGroundOnPath and ballGraze without works, ghostStill off its beat, keepTable and joinTable short of
// ghostNow, fightingStrength from the man's kept strength.
// Encoding: a number is f64 "<JS text> <bits hex>"; undefined is {"u":0}; strings, booleans, null, arrays and objects as JSON.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, root, writeGolden } from './run.mjs';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

if (process.version !== 'v22.23.5') throw new Error(`fire-guns golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const flame = await load('src/physics/flame.js');
const artillery = await load('src/physics/artillery.js');
const tableduel = await load('src/tableduel.js');
const { WORLD } = await load('src/physics/config.js');
const { WEAPONS, MATCHLOCK } = await load('src/weapons.js');
const { OUTFITS } = await load('src/outfits.js');
const { rngStepper } = await load('src/physics.js');
const { RATINGS } = await load('src/ratings.js');
const { vec } = await load('src/pose.js');
const { reliefAt } = await load('src/physics/fieldworks.js');
const { FLAME } = flame;
const { ARTILLERY } = artillery;
const { TABLE_DUEL } = tableduel;

/** A top-level `function name(` or one-line `const name = ...;` of a module, compiled alone with `bindings` as the module names it reads. */
function privateWith(path, name, bindings) {
  const text = readFileSync(join(root, path), 'utf8').replace(/\r\n/g, '\n');
  let start = text.indexOf(`\nfunction ${name}(`);
  let body;
  if (start >= 0) body = text.slice(start + 1, text.indexOf('\n}\n', start) + 2);
  else {
    start = text.indexOf(`\nconst ${name} = `);
    if (start < 0) throw new Error(`${path}: no top-level ${name}`);
    body = text.slice(start + 1, text.indexOf(';\n', start) + 1);
  }
  const keys = Object.keys(bindings);
  return new Function(...keys, `"use strict";\n${body}\nreturn ${name};`)(...keys.map((key) => bindings[key]));
}

const enc = (v) => {
  if (typeof v === 'number') return f64(v);
  if (v === undefined) return { u: 0 };
  if (v === null || typeof v === 'string' || typeof v === 'boolean') return v;
  if (Array.isArray(v) || ArrayBuffer.isView(v)) return Array.from(v, enc);
  if (v instanceof Set) return { set: [...v].map(enc) };
  return Object.fromEntries(Object.entries(v).map(([key, value]) => [key, enc(value)]));
};

// ---- tables ------------------------------------------------------------------------------------------------------------------------------------
function walk(out, value, path) {
  if (typeof value === 'number') out.push([path, f64(value)]);
  else if (typeof value === 'string' || typeof value === 'boolean') out.push([path, value]);
  else if (Array.isArray(value)) {
    out.push([path, { length: value.length }]);
    value.forEach((item, index) => walk(out, item, `${path}[${index}]`));
  } else {
    out.push([path, { keys: Object.keys(value) }]);
    for (const key of Object.keys(value)) walk(out, value[key], `${path}.${key}`);
  }
}
const tables = [];
walk(tables, FLAME, 'FLAME');
walk(tables, ARTILLERY, 'ARTILLERY');
walk(tables, TABLE_DUEL, 'TABLE_DUEL');

const strengthTables = privateWith('src/tableduel.js', 'strengthTables', { RATINGS, strengths: null });
const strengths = strengthTables();
const strengthsOut = {
  byType: [...strengths.byType].map(([key, value]) => [key, f64(value)]),
  centre: f64(strengths.centre),
  ofStyle: [...strengths.ofStyle].map(([key, value]) => [key, f64(value)]),
  ofKind: [...strengths.ofKind].map(([key, value]) => [key, f64(value)]),
};

// ---- flame.js ----------------------------------------------------------------------------------------------------------------------------------
const aimJet = [];
for (const distance of [0, 0.5, 1, 3, 8, 13, 15, 20, 25, 29, 35, 200]) for (const rise of [-3, -1, 0, 0.7, 2, 6]) aimJet.push([distance, rise]);
for (const [speed, drag, gravity] of [[10, undefined, undefined], [30, 0.1, undefined], [23, 1, 3.7], [undefined, undefined, 1.62], [0, undefined, undefined], [undefined, 0, undefined]]) {
  for (const distance of [3, 15, 40]) aimJet.push([distance, 0.5, speed, drag, gravity]);
}
for (const edge of [[NaN, 0], [5, NaN], [-5, 0], [Infinity, 0], [-0, -0], [1e-300, 0]]) aimJet.push(edge);
const aimJetOut = aimJet.map((args) => ({ args: enc(args.concat([undefined, undefined, undefined]).slice(0, 5)), out: f64(flame.aimJet(...args)) }));

const patchReach = [-0.1, 0, 0.1, 0.3, 0.45, 0.5, 2, NaN, -0].map((fuel) => ({ fuel: f64(fuel), out: f64(flame.patchReach({ fuel })) }));

const torchKinds = Object.keys(WEAPONS).filter((kind) => WEAPONS[kind].torch || ['katana', 'dao', 'spear', 'handgun'].includes(kind));
const torchFlameHeight = torchKinds.map((kind) => ({ kind, out: f64(flame.torchFlameHeight(WEAPONS[kind])) }));

const suits = Object.keys(OUTFITS).filter((kind) => OUTFITS[kind].fireproof).map((kind) => {
  const suit = OUTFITS[kind].fireproof;
  return { kind, budget: f64(flame.suitBudget(suit)), through: [-1, 0, 0.5, 1, 1.1, 1.25, 1.5, 2, 3, NaN, Infinity].map((spent) => [f64(spent), f64(flame.suitThrough(suit, spent))]) };
});

const fireExposure = privateWith('src/physics/flame.js', 'fireExposure', { FLAME });
const machineHeating = privateWith('src/physics/flame.js', 'machineHeating', { FLAME });
const warmed = privateWith('src/physics/flame.js', 'warmed', { FLAME });
const exposure = [true, false].map((cutProof) => ({ cutProof, out: f64(fireExposure({ body: { gear: { cutProof } } })) }));
const heating = [0, 0.01, 0.3, 1, 1.5, NaN, -0].map((heat) => [f64(heat), f64(machineHeating(heat))]);
const warmedOut = [];
for (const heatC of [undefined, 0, 10, 59.9, 80]) {
  for (const watts of [0, 53750, 1e5]) for (const capacity of [72000, 540000, 0]) for (const dt of [1 / 60, 0.5]) warmedOut.push({ args: enc([heatC, watts, capacity, dt]), out: f64(warmed(heatC, watts, capacity, dt)) });
}

// struckHorse: two horses (one down), capsules as mounted.js keeps them ({ a, b, radius } in the world).
const horses = [
  { state: 'up', at: [2, 1], withers: 1.5, capsules: [{ a: [1.2, 1.3, 1], b: [2.8, 1.3, 1], radius: 0.4 }, { a: [2.8, 1.3, 1], b: [3.3, 2, 1.1], radius: 0.18 }] },
  { state: 'down', at: [-2, 0], withers: 1.5, capsules: [{ a: [-3, 0.4, 0], b: [-1, 0.4, 0], radius: 0.5 }] },
  { state: 'up', at: [10, 10], withers: 0.6, capsules: [{ a: [10, 0.5, 10], b: [10, 0.5, 10], radius: 0.3 }] },
];
const points = [[2, 1.3, 1], [2, 1.75, 1], [2, 1.71, 1.05], [3.3, 2, 1.1], [3.5, 2.1, 1.2], [-2, 0.4, 0], [10, 0.5, 10.2], [10, 0.5, 10.31], [6, 1, 1], [1.2, 1.3, 1.4]];
const struckHorse = points.map((at) => {
  const horse = flame.struckHorse({ horses }, at);
  return { at: enc(at), out: horse ? horses.indexOf(horse) : null };
});

// litTorch, torchFire: a man's 15 particles, a torch in each hand or not.
const xOf = (seed) => Array.from({ length: 45 }, (_, i) => Math.sin(seed * 7.3 + i * 1.7) * 1.4 + (i % 3 === 1 ? 1 : 0));
const weaponOf = (kind, held, lit, main, dir) => ({ kind, spec: WEAPONS[kind], held, lit, main, dir });
const lit = [
  { weapon: null, offWeapon: null },
  { weapon: weaponOf('torch', true, true, 'r', [1, 0, 0]), offWeapon: null },
  { weapon: weaponOf('torch', false, true, 'r', [1, 0, 0]), offWeapon: weaponOf('torch', true, true, 'l', [0, 1, 0]) },
  { weapon: weaponOf('katana', true, true, 'r', [1, 0, 0]), offWeapon: weaponOf('torch', true, false, 'l', [0, 1, 0]) },
  { weapon: weaponOf('torch', true, false, 'r', [1, 0, 0]), offWeapon: weaponOf('torch', true, true, 'l', [0.6, 0.8, 0]) },
].map((fighter) => {
  const first = flame.litTorch(fighter);
  const second = flame.litTorch(fighter, true);
  const name = (w) => (w === null ? null : w === fighter.weapon ? 'weapon' : 'offWeapon');
  return { weapon: enc(fighter.weapon && { kind: fighter.weapon.kind, held: fighter.weapon.held, lit: fighter.weapon.lit }), offWeapon: enc(fighter.offWeapon && { kind: fighter.offWeapon.kind, held: fighter.offWeapon.held, lit: fighter.offWeapon.lit }), first: name(first), second: name(second) };
});
const torchFire = [[1, 'l', [0, 1, 0]], [2, 'r', [0.6, 0.8, 0]], [3, 'l', [0.3, -0.2, 0.93]]].map(([seed, main, dir]) => {
  const fighter = { x: xOf(seed) };
  const out = { base: [0, 0, 0], tip: [0, 0, 0], top: [0, 0, 0] };
  flame.torchFire(fighter, weaponOf('torch', true, true, main, dir), out);
  return { seed, main, dir: enc(dir), x: enc(fighter.x), out: enc(out) };
});

// ---- artillery.js ------------------------------------------------------------------------------------------------------------------------------
const tissueLoss = [];
for (const [kg, area] of [[0.025, 2.05e-4], [5, 9e-3], [0.7, 1.5e-3], [0.014, 1e-4]]) for (const joules of [0, 1000, 270000]) for (const path of [0, 0.25, 0.5, 2]) {
  const loss = artillery.tissueLoss(kg, area, joules, path);
  tissueLoss.push({ args: enc([kg, area, joules, path]), left: f64(loss.left), kept: f64(loss.kept) });
}
const ballShape = privateWith('src/physics/artillery.js', 'ballShape', { ARTILLERY });
const ballShapeOut = [];
for (const kg of [0.014, 0.025, 0.7, 5, 0, NaN]) for (const density of [undefined, 11340, 7870]) {
  const shape = ballShape(kg, density);
  ballShapeOut.push({ args: enc([kg, density]), radius: f64(shape.radius), area: f64(shape.area) });
}
const ballReferenceLoss = privateWith('src/physics/artillery.js', 'ballReferenceLoss', { ARTILLERY, ballShape, tissueLoss: artillery.tissueLoss, MATCHLOCK });
const referenceLoss = [0, 0.1, 0.25, 0.5, 1].map((path) => [f64(path), f64(ballReferenceLoss(path))]);

// createArtillery over a world of five men (ids 0-4).
const corners = ['red', 'red', 'blue', 'blue', 'grey'];
const createCases = [
  [{ kind: 'folangji', at: [-12, 0], facing: [1, 0], crew: [0, 1, 9], load: 'ball' }, { kind: 'dajiangjun', at: [30, -4], corner: 'blue', rounds: 20 }],
  [{ kind: 'dajiangjun', at: [0, 5], facing: [0, -1], arc: 0.6, crew: [3, 2], load: 'canister' }],
  [{ kind: 'folangji', at: [1, 1], facing: [-1, 1], crew: [] }],
];
const created = createCases.map((orders) => {
  const world = { fighters: corners.map((corner, id) => ({ id, corner })) };
  const made = artillery.createArtillery(world, structuredClone(orders));
  return {
    orders: enc(orders),
    pieces: made.pieces.map((piece) => enc({ ...piece, spec: Object.keys(ARTILLERY.pieces).find((kind) => ARTILLERY.pieces[kind] === piece.spec) })),
    balls: made.balls.length,
    gunCrew: enc(world.fighters.map((fighter) => fighter.gunCrew)),
  };
});
const createdNone = [artillery.createArtillery({ fighters: [] }, []), artillery.createArtillery({ fighters: [] }, undefined)];

// postOf: a piece's crew and bearing; men at every slot and one not of the crew.
const postOf = [];
for (const bearing of [0, 0.7, Math.PI, -2.1]) for (const id of [4, 7, 1, 9, 3, 12]) {
  const piece = { at: [3, -2], bearing, crew: [4, 7, 1, 9, 3] };
  postOf.push({ bearing: f64(bearing), id, out: enc(artillery.postOf(piece, { id })) });
}

const gunMuzzle = privateWith('src/physics/artillery.js', 'gunMuzzle', {});
const gunMuzzleOut = [];
for (const kind of ['folangji', 'dajiangjun']) for (const ground of [undefined, 0, 1.25]) for (const [bearing, elevation] of [[0, 0], [1.1, 0.05], [-2.5, -0.1]]) {
  const piece = { at: [4, -6], bearing, elevation, spec: ARTILLERY.pieces[kind], ...(ground === undefined ? {} : { ground }) };
  gunMuzzleOut.push({ kind, ground: enc(ground), bearing: f64(bearing), elevation: f64(elevation), out: enc(gunMuzzle(piece)), laid: enc(gunMuzzle(piece, 0.4, 0.2)) });
}
const gunInArc = privateWith('src/physics/artillery.js', 'gunInArc', {});
const gunInArcOut = [];
for (const [facing, arc] of [[0, Math.PI], [0, 0.6], [2.5, 0.3], [-3, 1]]) for (const bearing of [0, 0.6, 0.61, -0.6, 2.8, 3.2, -3.2, 6.2]) gunInArcOut.push({ args: enc([facing, arc, bearing]), out: gunInArc({ facing, arc }, bearing) });

const crewFit = privateWith('src/physics/artillery.js', 'crewFit', {});
const fitCases = [
  { state: 'up' }, { state: 'down' }, { state: 'up', panicked: true }, { state: 'up', fled: true }, { state: 'up', crawling: true }, { state: 'out' },
  { state: 'up', panicked: false, fled: false, crawling: false },
];
const crewFitOut = fitCases.map((fighter) => ({ fighter: enc(fighter), out: Boolean(crewFit(fighter)) })).concat([{ fighter: null, out: Boolean(crewFit(undefined)) }]);

// gunCrewAt, atGun, serveGun: a gun with its crew about it, enemies near and far.
const crewWorld = () => {
  const piece = { at: [0, 0], bearing: 0.3, crew: [0, 1, 2, 3], rounds: 4, ready: 0, seated: true };
  const fighters = [
    { id: 0, corner: 'red', state: 'up', root: artillery.postOf(piece, { id: 0 }) },
    { id: 1, corner: 'red', state: 'up', root: [artillery.postOf(piece, { id: 1 })[0] + 1.3, artillery.postOf(piece, { id: 1 })[1]] },
    { id: 2, corner: 'red', state: 'up', panicked: true, root: artillery.postOf(piece, { id: 2 }) },
    { id: 3, corner: 'red', state: 'up', root: [artillery.postOf(piece, { id: 3 })[0], artillery.postOf(piece, { id: 3 })[1] + 0.5] },
    { id: 4, corner: 'blue', state: 'up', root: [9, 9] },
    { id: 5, corner: 'grey', state: 'up', root: [0, 0] },
  ];
  for (const fighter of fighters) if (piece.crew.includes(fighter.id)) fighter.gunCrew = 0;
  return { time: 12, fighters, artillery: { pieces: [piece], balls: [] } };
};
const gunCrewAt = privateWith('src/physics/artillery.js', 'gunCrewAt', { crewFit, postOf: artillery.postOf, ARTILLERY });
const gunCrewAtOut = (() => {
  const world = crewWorld();
  return { time: f64(world.time), world: enc(world.fighters), piece: enc(world.artillery.pieces[0]), out: gunCrewAt(world, world.artillery.pieces[0]).map((fighter) => fighter.id) };
})();
const atGunCases = [];
for (const [enemyAt, rounds, ready, seated, enemyState, enemyFled] of [
  [[9, 9], 4, 0, true, 'up', undefined], [[1, 0.5], 4, 0, true, 'up', undefined], [[1, 0.5], 4, 0, true, 'down', undefined], [[1, 0.5], 4, 0, true, 'up', true],
  [[9, 9], 0, 0, false, 'up', undefined], [[9, 9], 0, 0, true, 'up', undefined], [[9, 9], -1, 1, false, 'up', undefined], [[2.7, 0], 4, 0, true, 'up', undefined],
]) {
  const world = crewWorld();
  Object.assign(world.artillery.pieces[0], { rounds, ready, seated });
  Object.assign(world.fighters[4], { root: enemyAt, state: enemyState, ...(enemyFled === undefined ? {} : { fled: enemyFled }) });
  atGunCases.push({ enemy: enc(world.fighters[4]), rounds: f64(rounds), ready: f64(ready), seated, out: [0, 1, 3, 4].map((id) => artillery.atGun(world, world.fighters[id])) });
}
const noGun = artillery.atGun({ fighters: [] }, { gunCrew: 0 });
const serveCases = [];
for (const [id, root] of [[0, null], [1, null], [3, [5, 5]], [0, [-0.4, 0.2]], [4, null]]) {
  const world = crewWorld();
  const fighter = world.fighters[id];
  if (root) fighter.root = root;
  fighter.punch = { kind: 'cut' };
  const served = artillery.serveGun(world, fighter);
  // (What he was told, if he serves: a man who does not is left as he was.)
  const told = served ? enc({ goTo: fighter.goTo, move: fighter.move, running: fighter.running, faceAt: fighter.faceAt }) : null;
  serveCases.push({ id, root: enc(fighter.root), out: served, punch: fighter.punch === null ? null : 'kept', told });
}

const GUN_PROJECTILES = {};
const gunProjectile = privateWith('src/physics/artillery.js', 'gunProjectile', { GUN_PROJECTILES, ballShape });
const projectiles = [];
for (const kind of ['folangji', 'dajiangjun']) for (const load of ['ball', 'canister']) {
  const piece = { kind, spec: ARTILLERY.pieces[kind] };
  const made = gunProjectile(piece, load);
  projectiles.push({ kind, load, keys: Object.keys(made), out: enc(made), same: gunProjectile({ kind, spec: ARTILLERY.pieces[kind] }, load) === made });
}

const ballGroundOnPath = privateWith('src/physics/artillery.js', 'ballGroundOnPath', { reliefAt, vec });
const groundCases = [
  [[0, 1, 0], [1, 0.5, 0]], [[0, 1, 0], [1, -0.5, 0]], [[0, 0, 0], [1, -1, 0]], [[0, -0.2, 0], [1, 1, 0]], [[0, 0.3, 0], [2, -0.3, 1]],
  [[0, 2, 0], [0, -6, 0]], [[0, 1e-9, 0], [0, -1, 0]], [[5, 0.01, 5], [6, -0.0001, 5]], [[0, -0, 0], [1, 0, 0]],
];
const groundOut = groundCases.map(([from, to]) => ({ from: enc(from), to: enc(to), out: enc(ballGroundOnPath(null, from, to)) }));
const ballGraze = privateWith('src/physics/artillery.js', 'ballGraze', { ARTILLERY, reliefAt });
const grazeOut = [[300, -20, 10], [300, -60, 0], [30, -2, 0], [80, -5, 60], [200, 0, -30], [-150, -10, 0]].map((v) => {
  const ball = { v: [...v], x: [0, 0, 0], done: false };
  const at = [3, 0.02, -1];
  ballGraze(ball, at, null);
  return { v: enc(v), done: ball.done, vAfter: enc(ball.v), x: enc(ball.x), sameAt: ball.x === at };
});

// ---- tableduel.js ------------------------------------------------------------------------------------------------------------------------------
// TABLE_DUEL's switches as the oracle sets them (tools/oracle.js: `TABLE_DUEL.enabled = ...`), put back after.
const withTable = (patch, f) => {
  const before = { ...TABLE_DUEL };
  Object.assign(TABLE_DUEL, patch);
  try { return f(); } finally { Object.assign(TABLE_DUEL, before); }
};
const tableOn = [];
for (const enabled of [false, true]) for (const largeBattle of [undefined, false, true]) tableOn.push({ enabled, largeBattle: enc(largeBattle), out: withTable({ enabled }, () => tableduel.tableOn({ largeBattle })) });
const largeBattle = [0, 1, 70, 71, 600].map((length) => ({ length, out: tableduel.largeBattleOf({ fighters: { length } }) }));
const circle = tableduel.fullCircle({});
const fullCircle = { far: f64(circle.far), inFull: f64(circle.inFull), watch: f64(circle.watch) };

const hipsX = (x, z) => {
  const out = new Array(45).fill(0);
  out[8 * 3] = x;
  out[8 * 3 + 1] = 1;
  out[8 * 3 + 2] = z;
  return out;
};
const man = (id, x, z, more = {}) => ({ id, corner: 'red', state: 'up', unperceived: true, x: hipsX(x, z), ...more });
const watchCases = [
  [undefined, []], [null, [man(0, 1, 2)]], [0, [man(0, 1, 2)]], [0, [man(0, 1, 2, { state: 'out' })]], [0, [man(0, 1, 2, { fled: true })]], [5, [man(0, 1, 2)]],
];
const watchPlace = [];
for (const largeBattle of [undefined, true]) for (const [perceiver, fighters] of watchCases) {
  watchPlace.push({ largeBattle: enc(largeBattle), perceiver: enc(perceiver), fighters: enc(fighters), out: enc(tableduel.watchPlace({ perceiver, fighters, largeBattle })) });
}

// tableEligible, ghostable: a man far from the man played (0 at the origin), then one thing at a time made otherwise.
const eligibleBase = () => [man(0, 0, 0, { unperceived: false }), man(1, 20, 5, { style: 'boxing' })];
const eligibleChanges = [
  {}, { x: hipsX(5, 5) }, { x: hipsX(11.99, 0) }, { x: hipsX(12, 0) }, { mount: { state: 'up' } }, { mount: { state: 'down' } }, { player: true }, { state: 'down' },
  { unperceived: false }, { unperceived: undefined }, { climbing: true }, { caught: true }, { holding: 3 }, { holding: null }, { clinch: {} }, { pin: {} }, { finisher: {} },
  { netted: true }, { crawling: true }, { fled: true }, { dormant: true }, { hidden: true }, { style: 'handgun' }, { style: 'nope' }, { style: 'yumi' },
];
const eligible = [];
for (const perceiver of [0, undefined]) for (const change of eligibleChanges) {
  const fighters = eligibleBase();
  Object.assign(fighters[1], change);
  const world = { perceiver, fighters };
  eligible.push({ perceiver: enc(perceiver), change: enc(change), fighters: enc(fighters), eligible: tableduel.tableEligible(world, fighters[1]), ghostable: tableduel.ghostable(world, fighters[1]) });
}

const ghostStill = [];
for (const [steps, id] of [[undefined, 1], [3, 1], [7, 4], [10, 3], [0, 5]]) for (const [ghost, state, unperceived] of [[true, 'up', true], [undefined, 'up', true], [true, 'down', true], [true, 'up', undefined], [false, 'up', true]]) {
  if ((((steps ?? 0) + id) % TABLE_DUEL.ghostCheck) === 0) throw new Error('ghostStill golden: on the beat (ghostNow) is not covered');
  const fighter = man(id, 30, 30, { ghost, state, unperceived });
  // (Its value as the source returns it: off the beat, `fighter.unperceived` itself, so undefined where he has none; ai.js:1034 reads its truth.)
  ghostStill.push({ steps: enc(steps), fighter: enc(fighter), out: enc(tableduel.ghostStill({ steps, fighters: [] }, fighter)) });
}

// keepTable short of ghostNow (time before checkAt), with the strengths kept on the men; joinTable short of ghostNow.
const keepCases = [];
const keepSetups = [
  { name: 'none', setup: (w, a) => { a.tableDuel = undefined; } },
  { name: 'foe gone', setup: (w, a) => { a.tableDuel = { foe: 9, since: 0, checkAt: 20 }; } },
  { name: 'foe down', setup: (w, a, b) => { b.state = 'down'; } },
  { name: 'him out', setup: (w, a) => { a.state = 'out'; } },
  { name: 'foe struck', setup: (w, a, b) => { b.tableStruck = true; } },
  { name: 'held', setup: () => {}, dt: 1 / 60 },
  { name: 'held, struck', setup: () => {}, dt: 100 },
  { name: 'held, struck, other seed', setup: () => {}, dt: 100, seed: 11 },
  { name: 'held, struck, foe on another', setup: (w, a, b) => { b.tableDuel = { foe: 2, since: 0, checkAt: 20 }; }, dt: 100, seed: 5 },
  { name: 'held, struck, downed before', setup: (w) => { w.tableDowned = { blue: 2 }; }, dt: 100, seed: 8 },
  { name: 'held, struck, the weaker', setup: (w, a) => { a.tableStrength.value = 40; }, dt: 100, seed: 3 },
];
for (const { name, setup, dt = 1 / 60, seed = 3 } of keepSetups) {
  const rng = { state: seed >>> 0 };
  const a = man(0, 40, 40, { style: 'zweihander', tableStrength: { style: 'zweihander', value: 140 }, tableDuel: { foe: 1, since: 0, checkAt: 20 }, move: 1, running: true, goTo: [1, 0, 1], focus: 1 });
  const b = man(1, 41, 40, { corner: 'blue', style: 'spear', tableStrength: { style: 'spear', value: 90 }, tableDuel: { foe: 0, since: 0, checkAt: 20 }, move: 1, running: true, goTo: [2, 0, 2], focus: 0 });
  const world = { time: 10, fighters: [a, b, man(2, 50, 50)], random: rngStepper(rng) };
  setup(world, a, b);
  const before = { time: f64(world.time), fighters: enc(world.fighters), tableDowned: enc(world.tableDowned) };
  const struck = [];
  const out = tableduel.keepTable(world, a, dt, { strike: (loser, seconds, winner) => struck.push([loser.id, f64(seconds), winner.id]) });
  const state = (f) => enc({ move: f.move, running: f.running, goTo: f.goTo, focus: f.focus, faceFoe: f.faceFoe, tableDuel: f.tableDuel, tableStruck: f.tableStruck });
  keepCases.push({ name, before, dt: f64(dt), seed, out, struck, a: state(a), b: state(b), tableDowned: enc(world.tableDowned), rng: rng.state });
}
const joinCases = [];
for (const [name, change] of [
  ['at the table', (a) => { a.tableDuel = { foe: 1, since: 0, checkAt: 1 }; }], ['no man', (a) => { a.focus = undefined; }], ['man gone', (a) => { a.focus = 7; }],
  ['struck', (a) => { a.tableStruck = true; }], ['foe struck', (a, b) => { b.tableStruck = true; }], ['too far', (a, b) => { b.x = hipsX(43, 40); }],
]) {
  const a = man(0, 40, 40, { focus: 1 });
  const b = man(1, 41, 40, { corner: 'blue' });
  change(a, b);
  const before = a.tableDuel;
  const fighters = enc([a, b]);
  tableduel.joinTable({ time: 3, fighters: [a, b] }, a);
  joinCases.push({ name, fighters, focus: enc(a.focus), tableDuel: enc(a.tableDuel), same: a.tableDuel === before });
}

// keptInFull: twenty men about the field, some out, dormant, riding; the view's man, eye and engaged; kept last think.
const keptFighters = Array.from({ length: 20 }, (_, id) => man(id, Math.cos(id * 2.1) * (3 + id * 2.7), Math.sin(id * 1.3) * (2 + id * 1.9), {
  ...(id === 4 ? { state: 'out' } : {}), ...(id === 7 ? { dormant: true } : {}), ...(id === 11 ? { mount: { state: 'up' } } : {}),
}));
const keptCases = [];
for (const inFull of [60, 6, 0]) for (const [atView, eye, engaged, before, perceivedMod] of [
  [[0, 0], [0, -10], new Set([13]), undefined, 3], [[5, 5], [30, 30], undefined, new Set([16, 17, 18]), 2], [[0, 0], [0, 0], new Set(), new Set([1, 2]), 1],
  [[20, -20], [-20, 20], undefined, new Set([19, 3, 5]), 1],
]) {
  const world = { fighters: keptFighters, ...(before ? { inFull: before } : {}) };
  const view = { at: atView, eye, ...(engaged ? { engaged } : {}) };
  const kept = withTable({ inFull }, () => tableduel.keptInFull(world, view, (fighter) => fighter.id % perceivedMod !== 0 || perceivedMod === 1));
  keptCases.push({ inFull, at: enc(atView), eye: enc(eye), engaged: engaged ? [...engaged] : null, before: before ? [...before] : null, perceivedMod, out: [...kept], same: world.inFull === kept });
}
const keptWorld = enc(keptFighters);

const kept = tableduel.fightingStrength({ style: 'zweihander', tableStrength: { style: 'zweihander', value: 140 } });

writeGolden('fire-guns', {
  tables,
  strengths: strengthsOut,
  aimJet: aimJetOut,
  patchReach,
  torchFlameHeight,
  suits,
  fireExposure: exposure,
  machineHeating: heating,
  warmed: warmedOut,
  struckHorse: { horses: enc(horses), cases: struckHorse },
  litTorch: lit,
  torchFire,
  tissueLoss,
  ballShape: ballShapeOut,
  ballReferenceLoss: referenceLoss,
  createArtillery: { corners, cases: created, none: enc(createdNone) },
  postOf,
  gunMuzzle: gunMuzzleOut,
  gunInArc: gunInArcOut,
  crewFit: crewFitOut,
  gunCrewAt: gunCrewAtOut,
  atGun: { cases: atGunCases, noGun },
  serveGun: serveCases,
  gunProjectile: projectiles,
  ballGroundOnPath: groundOut,
  ballGraze: grazeOut,
  tableOn,
  largeBattleOf: largeBattle,
  fullCircle,
  watchPlace,
  tableEligible: eligible,
  ghostStill,
  keepTable: keepCases,
  joinTable: joinCases,
  keptInFull: { fighters: keptWorld, cases: keptCases },
  fightingStrength: { kept: f64(kept) },
});
