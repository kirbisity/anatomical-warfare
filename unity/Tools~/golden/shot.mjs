// Golden data for the shot modules (slice C7.5c: physics/ranged.js, suppression.js, cover.js, net.js, throwable.js, beltpistol.js, whip.js):
//   node unity/Tools~/golden/shot.mjs -> unity/Assets/Hacs/Sim/Tests/Golden/shot.json
// - tables: every module table the port writes out by hand (Physics/ShotTables.cs), leaf by leaf in Object.keys order, from the live modules
//   (the exported ones) and from the source text evaluated alone (the private ones: FAR_OFF_LINE, NEAR_OFF_LINE, CATCHES, WHOLE_BODY,
//   THROW_KEYS, DRAWN_FROM, POINTED).
// - the functions that need no world, run by the real modules over the tables' every entry they apply to and the edges a caller can pass:
//   passWeight, passFalloff, flinchShare, painShare, missileOf, reloadKind, loadStop, reloadProps, arrowProjectile (and its memo: one object
//   for each speed, mass and kind), heldOver, gunFlight, spentShot (private), carriedThrowable, carriedPistol, lobVelocity, byDistance (private).
// Encoding: a number is `f64` ("<JS text> <bits hex>"), undefined is "u", null is null. A weapon spec is named by its WEAPONS key.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, privateFunction, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`shot golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const R = await load('src/physics/ranged.js');
const S = await load('src/physics/suppression.js');
const C = await load('src/physics/cover.js');
const Th = await load('src/physics/throwable.js');
const B = await load('src/physics/beltpistol.js');
const Wh = await load('src/physics/whip.js');
const W = await load('src/weapons.js');
const { PARTICLES } = await load('src/body.js');

// ---- a seeded generator (mulberry32), local to this script ------------------------------------------------------------------------------------
let state = 7505030;
const next = () => {
  state = (state + 0x6d2b79f5) >>> 0;
  let t = state;
  t = Math.imul(t ^ (t >>> 15), t | 1);
  t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};
const between = (low, high) => low + (high - low) * next();

// ---- encoding -----------------------------------------------------------------------------------------------------------------------------------
const N = (x) => (x === undefined ? 'u' : x === null ? null : f64(x));
const V = (x) => (x === undefined ? 'u' : x === null ? null : x.map(N));
const EDGE = [0, -0, NaN, Infinity, -Infinity];

// ---- the tables -----------------------------------------------------------------------------------------------------------------------------------
const text = (file) => readFileSync(join(root, 'src', 'physics', file), 'utf8').replace(/\r\n/g, '\n');
/** A private `const NAME = ...;` of a module, its expression evaluated alone with `scope` (the module's imports it reads). */
function privateConst(file, name, scope = {}) {
  const source = text(file);
  const start = source.indexOf(`\nconst ${name} = `);
  if (start < 0) throw new Error(`${file}: no const ${name}`);
  const from = start + `\nconst ${name} = `.length;
  // One line (`...;` at its end), or a bracketed block closed at a line's start (`\n];`, `\n};`).
  const firstLine = source.slice(from, source.indexOf('\n', from));
  const end = firstLine.endsWith(';') ? from + firstLine.length - 1 : source.indexOf(`\n${firstLine[0] === '[' ? ']' : '}'};`, from) + 2;
  const expression = source.slice(from, end);
  return new Function(...Object.keys(scope), `"use strict"; return (${expression});`)(...Object.values(scope));
}

const leaves = [];
function walk(path, value) {
  if (value instanceof Set) {
    leaves.push([path, 'set', [...value]]);
    return;
  }
  if (Array.isArray(value)) {
    leaves.push([path, 'length', value.length]);
    value.forEach((entry, index) => walk(`${path}[${index}]`, entry));
    return;
  }
  if (value !== null && typeof value === 'object') {
    leaves.push([path, 'keys', Object.keys(value)]);
    for (const key of Object.keys(value)) walk(`${path}.${key}`, value[key]);
    return;
  }
  if (typeof value === 'number') leaves.push([path, 'n', f64(value)]);
  else if (typeof value === 'string') leaves.push([path, 's', value]);
  else if (typeof value === 'boolean') leaves.push([path, 'b', value]);
  else throw new Error(`${path}: a ${typeof value}`);
}
// In the modules' order: suppression.js, cover.js, ranged.js, net.js, throwable.js, beltpistol.js.
walk('VOLLEY_SHOCK', S.VOLLEY_SHOCK);
walk('NEAR_MISS', S.NEAR_MISS);
walk('MISSILE_HIT', S.MISSILE_HIT);
walk('COVER', C.COVER);
walk('SUPPORT_GRIP', R.SUPPORT_GRIP);
walk('SADDLE_SPREAD', R.SADDLE_SPREAD);
walk('LONG_GUN', R.LONG_GUN);
walk('CYLINDER_LOAD', R.CYLINDER_LOAD);
walk('MAGAZINE_CHANGE', R.MAGAZINE_CHANGE);
walk('TUBE_LOAD', R.TUBE_LOAD);
walk('FAR_OFF_LINE', privateConst('ranged.js', 'FAR_OFF_LINE'));
walk('NEAR_OFF_LINE', privateConst('ranged.js', 'NEAR_OFF_LINE', { NEAR_MISS: S.NEAR_MISS }));
walk('ARROW_PATH', R.ARROW_PATH);
walk('FIRE_LANE', R.FIRE_LANE);
walk('BULLET_JOINT', R.BULLET_JOINT);
walk('CATCHES', privateConst('net.js', 'CATCHES'));
walk('WHOLE_BODY', privateConst('throwable.js', 'WHOLE_BODY', { PARTICLES }));
walk('THROW_KEYS', privateConst('throwable.js', 'THROW_KEYS', { THROW: W.THROW }));
walk('DRAWN_FROM', privateConst('beltpistol.js', 'DRAWN_FROM'));
walk('POINTED', privateConst('beltpistol.js', 'POINTED'));

const out = { tables: leaves };

// ---- suppression.js -------------------------------------------------------------------------------------------------------------------------------
const SPEEDS = [...EDGE, 1, 55, 119.9, 120, 200, 342.99999999999994, 343, 343.00000000000006, 400, 900, -55];
const JOULES = [...EDGE, 1, 100, 650, 999, 1000, 1001, 2500, 1e6, -100];
out.passWeight = [];
for (const speed of SPEEDS) for (const joules of JOULES) out.passWeight.push([N(speed), N(joules), N(S.passWeight(speed, joules))]);
for (let index = 0; index < 60; index += 1) {
  const speed = between(0, 1000);
  const joules = between(0, 5000);
  out.passWeight.push([N(speed), N(joules), N(S.passWeight(speed, joules))]);
}
out.passFalloff = [...EDGE, -1, 0.1, 0.3, 0.30000000000000004, 0.29999999999999993, 0.6, 1, 1.4, 1.5999999999999999, 1.6, 2, ...Array.from({ length: 40 }, () => between(0, 2))]
  .map((miss) => [N(miss), N(S.passFalloff(miss))]);
// flinchShare(fighter): `flinch`, `flinchFor` each undefined, 0, or a value.
const MAYBE = [undefined, 0, -0.5, 0.25, 1, NaN];
out.flinchShare = [];
for (const flinch of MAYBE) for (const flinchFor of MAYBE) out.flinchShare.push([N(flinch), N(flinchFor), N(S.flinchShare({ flinch, flinchFor }))]);

// ---- whip.js painShare: `pain` undefined or { t } ------------------------------------------------------------------------------------------------
out.painShare = [[undefined], ...[-1, 0, 0.1, 0.25, 0.5, W.WHIP.kneelSeconds - 1e-9, W.WHIP.kneelSeconds, W.WHIP.kneelSeconds + 0.5, W.WHIP.kneelSeconds + W.WHIP.riseSeconds, 100, NaN].map((t) => [t])]
  .map(([t]) => [N(t), N(Wh.painShare({ pain: t === undefined ? undefined : { t } }))]);

// ---- cover.js missileOf: every weapon (and none) --------------------------------------------------------------------------------------------------
out.missileOf = [];
for (const kind of [null, ...Object.keys(W.WEAPONS)]) {
  for (const energy of [0, 0.75, 100]) {
    const missile = C.missileOf(kind ? W.WEAPONS[kind] : null, energy);
    out.missileOf.push([kind, N(energy), N(missile.area), N(missile.joules)]);
  }
}

// ---- ranged.js ------------------------------------------------------------------------------------------------------------------------------------
const SHOTS = Object.keys(W.WEAPONS).filter((kind) => W.WEAPONS[kind].shot);
out.reloadKind = [[null, R.reloadKind(undefined)], ...SHOTS.map((kind) => [kind, R.reloadKind(W.WEAPONS[kind].shot)])];

out.loadStop = [];
for (const [name, staged] of [['MAGAZINE_CHANGE', R.MAGAZINE_CHANGE], ['TUBE_LOAD', R.TUBE_LOAD]]) {
  for (const H of [1.6, 1.8, 1.93]) {
    const hand = staged.hand.map((v) => v * H);
    for (const side of [1, -1]) {
      for (const phase of [-0.1, 0, 0.05, 0.1, 0.2, 0.34, 0.42, 0.5, 0.56, 0.62, 0.66, 0.7, 0.8, 0.95, 1, 1.2, NaN, between(0, 1), between(0, 1)]) {
        out.loadStop.push([name, N(H), N(side), N(phase), V(R.loadStop(staged, phase, hand, staged.dir, side, H))]);
      }
    }
  }
}

// reloadProps(fighter, weapon): every weapon with a shot, reloading or not, loaded or not, over its reload.
const props = (result) => (result === null ? null : [result.kind, N(result.phase), result.onGun, result.inHand, N(result.dropAge)]);
out.reloadProps = [];
for (const kind of SHOTS) {
  const shot = W.WEAPONS[kind].shot;
  for (const reloading of [true, false]) {
    for (const loaded of [false, true]) {
      for (const share of [0, 0.05, 0.08, 0.2, 0.34, 0.5, 0.66, 0.9, 1, 1.5, between(0, 1)]) {
        const reloaded = share * shot.reloadSeconds;
        out.reloadProps.push([kind, reloading, loaded, N(reloaded), props(R.reloadProps({ reloading }, { spec: W.WEAPONS[kind], loaded, reloaded }))]);
      }
    }
  }
}

// arrowProjectile: every bow's arrow, every bolt; asked twice, the same object (ARROW_PROJECTILES).
const arrow = (projectile) => [N(projectile.kg), N(projectile.velocity), N(projectile.curve), N(projectile.calibre)];
out.arrowProjectile = [];
for (const kind of Object.keys(W.WEAPONS).filter((key) => W.WEAPONS[key].bow)) {
  const first = R.arrowProjectile({ spec: W.WEAPONS[kind] });
  out.arrowProjectile.push(['bow', kind, ...arrow(first), R.arrowProjectile({ spec: W.WEAPONS[kind] }) === first]);
}
for (const kind of SHOTS.filter((key) => W.WEAPONS[key].shot.bolt)) {
  const first = R.arrowProjectile(null, W.WEAPONS[kind].shot);
  out.arrowProjectile.push(['bolt', kind, ...arrow(first), R.arrowProjectile(null, W.WEAPONS[kind].shot) === first]);
}

// heldOver and gunFlight: every gun's own projectile (and GUN's, a shot without one) over sighted lines and distances.
const GUNS = SHOTS.filter((kind) => !W.WEAPONS[kind].shot.bolt && !W.WEAPONS[kind].shot.thrown);
const projectileOf = (kind) => (kind ? W.WEAPONS[kind].shot.projectile ?? W.GUN.projectile : W.GUN.projectile);
const unit = (v) => {
  const length = Math.hypot(...v);
  return v.map((x) => x / length);
};
const SIGHTED = [[1, 0, 0], unit([1, 0.1, 0.2]), unit([0.6, -0.3, -0.7]), unit([0, 1, 1e-9]), [0, 1, 0], [0, -1, 0]];
out.heldOver = [];
for (const kind of [null, ...GUNS]) {
  for (const sighted of SIGHTED) {
    for (const distance of [0, 3, 10, 50, 100, 250]) out.heldOver.push([kind, V(sighted), N(distance), V(R.heldOver(sighted, projectileOf(kind), distance))]);
  }
}
const chords = (list) => list.map((chord) => [V(chord.from), V(chord.to), V(chord.speeds), N(chord.time), N(chord.path)]);
out.gunFlight = [];
for (const kind of [null, 'matchlock', 'rifle', 'threeEyed']) {
  for (const [arena, from, dir] of [
    [null, [0, 1.4, 0], [1, 0, 0]],
    [{ halfX: 40, halfZ: 10 }, [-30, 1.5, 0], unit([1, 0.02, 0.05])],
    [{ halfX: 12, halfZ: 6 }, [0, 1.3, 0], unit([0.3, -0.2, 1])],
  ]) {
    out.gunFlight.push([kind, arena ? [N(arena.halfX), N(arena.halfZ)] : null, V(from), V(dir), chords(R.gunFlight({ arena }, projectileOf(kind), from, dir))]);
  }
}

// spentShot (private: `{ ...shot, energy, lethal, bleed, impulse }`), compiled from the source with GUN, every gun's shot.
const spentShot = new Function('GUN', `"use strict";\n${(() => {
  const source = text('ranged.js');
  const start = source.indexOf('function spentShot(');
  return source.slice(start, source.indexOf('\n}\n', start) + 2);
})()}\nreturn spentShot;`)(W.GUN);
const regions = (table) => [Object.keys(table), ...Object.values(table).map(N)];
out.spentShot = [];
for (const kind of GUNS) {
  for (const [share, wound] of [[1, 1], [0.5, 0.6], [0.013, 1], [0, 0.25]]) {
    const spent = spentShot(W.WEAPONS[kind].shot, share, wound);
    out.spentShot.push([kind, N(share), N(wound), N(spent.energy), regions(spent.lethal), regions(spent.bleed), N(spent.impulse), N(spent.limbBreak)]);
  }
}

// ---- throwable.js, beltpistol.js ------------------------------------------------------------------------------------------------------------------
const carried = (result) => (result === undefined ? 'u' : [result.kind, N(result.left)]);
out.carriedThrowable = [[null, carried(Th.carriedThrowable(null))], ['u', carried(Th.carriedThrowable({}))], ...[...Object.keys(W.THROWABLES), 'none', 'sword'].map((kind) => [kind, carried(Th.carriedThrowable({ throwable: kind }))])];
out.carriedPistol = [[null, carried(B.carriedPistol(null))], ['u', carried(B.carriedPistol({}))], ...Object.keys(W.WEAPONS).map((kind) => [kind, carried(B.carriedPistol({ pistol: kind }))]), ['none', carried(B.carriedPistol({ pistol: 'none' }))]];

out.lobVelocity = [];
const LOBS = [
  [[0, 1.5, 0], [0, 1.5, 0]],
  [[0, 1.5, 0], [0.0005, 0, 0]],
  [[0, 1.5, 0], [10, 0, 0]],
  [[0, 1.5, 0], [0, 0, -20]],
  [[0, 1.5, 0], [60, 0, 30]],
  [[0, 1.5, 0], [3, 8, 0]],
  [[2, 0.4, -1], [-7, 2.2, 12]],
];
for (let index = 0; index < 40; index += 1) LOBS.push([[between(-20, 20), between(0.5, 2), between(-20, 20)], [between(-40, 40), between(-1, 4), between(-40, 40)]]);
for (const [from, to] of LOBS) out.lobVelocity.push([V(from), V(to), V(Th.lobVelocity(from, to))]);

const byDistance = privateFunction('src/physics/throwable.js', 'byDistance');
out.byDistance = [];
const ROWS = [...Object.values(W.THROWABLES).filter((spec) => spec.flash).map((spec) => spec.flash.stun), [[0, 1], [2, 0.5]], [[1, 6]]];
for (const rows of ROWS) {
  for (const distance of [-1, 0, 0.5, 1, 2, 3, 4.2, 5, 8, 12, 14.999, 15, 16, NaN, Infinity, between(0, 16)]) out.byDistance.push([rows.map(V), N(distance), N(byDistance(rows, distance))]);
}

writeGolden('shot', out);
