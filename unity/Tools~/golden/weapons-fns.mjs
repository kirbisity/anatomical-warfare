// Golden data for the functions of src/weapons.js and src/loadout.js (slice C6b.1): node unity/Tools~/golden/weapons-fns.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/weapons-fns.json
// Every export (and through them the private measureSide, shieldSide, shaftFlexShare, punctureOdds), run by the real modules over every
// table entry it applies to (every weapon and every make spread over it as physics.js madeSpec does, every shield, outfit, move, style,
// kit) and over the edges a JS caller can pass (undefined, null, 0, -0, NaN, the infinities, unknown keys). The module's private tables
// the port writes out by hand (SHAFT_FLEX, NO_BUILD, DRAWN_STYLE) are read here from the source text and compared too.
// Encoding: a number is `f64` ("<JS text> <bits hex>"), undefined is "u", null is null. A weapon spec is named "w:<kind>" or
// "m:<kind>:<make>" (its make spread over it); a move "k:<key>". Identity is recorded as booleans (`same`: the result is the input's or
// the table's own object). The expectations are the JS's own results.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`weapons-fns golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const W = await load('src/weapons.js');
const L = await load('src/loadout.js');
const { MOVES, STYLES } = await load('src/moves.js');
const { OUTFITS } = await load('src/outfits.js');
const { PRESETS, buildBody, normaliseInputs } = await load('src/body.js');
const { WORLD } = await load('src/physics/config.js');
const { vec } = await load('src/pose.js');

// ---- a seeded generator (mulberry32), local to this script ------------------------------------------------------------------------------------
let state = 7062512;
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
const S = (x) => (x === undefined ? 'u' : x);

// The source's private tables the port spells out (read from the text, evaluated alone).
const weaponsText = readFileSync(join(root, 'src', 'weapons.js'), 'utf8').replace(/\r\n/g, '\n');
const loadoutText = readFileSync(join(root, 'src', 'loadout.js'), 'utf8').replace(/\r\n/g, '\n');
function privateConst(text, name) {
  const match = text.match(new RegExp(`^const ${name} = (.*);$`, 'm'));
  if (!match) throw new Error(`no one-line const ${name}`);
  return new Function(`"use strict"; return (${match[1]});`)();
}
const SHAFT_FLEX = privateConst(weaponsText, 'SHAFT_FLEX');
const NO_BUILD = privateConst(weaponsText, 'NO_BUILD');
const DRAWN_STYLE = privateConst(loadoutText, 'DRAWN_STYLE');

// ---- the specs: every weapon, then every make spread over its weapon (physics.js madeSpec) ----------------------------------------------------
const SPECS = [];
for (const [kind, spec] of Object.entries(W.WEAPONS)) SPECS.push([`w:${kind}`, spec]);
for (const [kind, spec] of Object.entries(W.WEAPONS)) for (const make of Object.keys(spec.makes ?? {})) SPECS.push([`m:${kind}:${make}`, { ...spec, ...spec.makes[make] }]);
const MOVE_KEYS = Object.keys(MOVES);
const EDGE = [0, -0, NaN, Infinity, -Infinity, 1, -1, 0.5, 1e-9, 1e300];
const num = (low, high) => (next() < 0.12 ? pick(EDGE) : between(low, high));
const unit = () => vec.normalize([between(-1, 1), between(-1, 1), between(-1, 1)]);
const point = (spread) => [between(-spread, spread), between(-spread, spread), between(-spread, spread)];
const out = {};
const tryIt = (fn) => {
  try {
    return { value: fn() };
  } catch (error) {
    return { threw: error.constructor.name };
  }
};

out.constants = {
  shaftFlex: { pulse: N(SHAFT_FLEX.pulse), defaultSeconds: N(SHAFT_FLEX.defaultSeconds), keys: Object.keys(SHAFT_FLEX) },
  noBuild: { keys: Object.keys(NO_BUILD), edge: NO_BUILD.edge, blade: NO_BUILD.blade, shaft: NO_BUILD.shaft, shaftRadius: N(NO_BUILD.shaftRadius), langets: N(NO_BUILD.langets), section: NO_BUILD.section },
  drawnStyle: Object.entries(DRAWN_STYLE),
  shaftFrom: N(WORLD.wear.shaftFrom),
  sqrt1_2: N(Math.SQRT1_2),
};

// ---- cartridgeRecoil ----------------------------------------------------------------------------------------------------------------------------
out.cartridgeRecoil = [];
for (let i = 0; i < 120; i += 1) {
  const args = { bulletKg: num(0.002, 0.05), muzzle: num(100, 1000), chargeKg: num(0.0005, 0.01) };
  if (i % 3 === 1) args.gasSpeed = num(1, 2);
  if (i % 4 === 2) args.gasShare = num(0, 1);
  if (i % 17 === 5) delete args.chargeKg;
  out.cartridgeRecoil.push({ bulletKg: N(args.bulletKg), muzzle: N(args.muzzle), chargeKg: N(args.chargeKg), gasSpeed: N(args.gasSpeed), gasShare: N(args.gasShare), out: N(W.cartridgeRecoil(args)) });
}

// ---- bowCast --------------------------------------------------------------------------------------------------------------------------------------
const castOut = (c) => ({ stroke: N(c.stroke), stored: N(c.stored), efficiency: N(c.efficiency), joules: N(c.joules), kg: N(c.kg), speed: N(c.speed) });
out.bowCast = [];
for (const [name, spec] of [...SPECS, ['u', undefined], ['null', null]]) {
  for (const share of [undefined, 1, 0.5, 0, NaN, 2, 0.3]) out.bowCast.push({ spec: name, share: N(share), arrowKg: 'u', out: castOut(W.bowCast(spec, share)) });
  for (const arrowKg of [0.05, 0.08, 0, NaN]) {
    const share = pick([undefined, 0.7, 1]);
    out.bowCast.push({ spec: name, share: N(share), arrowKg: N(arrowKg), out: castOut(W.bowCast(spec, share, arrowKg)) });
  }
}

// ---- buildOf, freeShaft ---------------------------------------------------------------------------------------------------------------------
const buildOut = (spec, b) => ({
  noBuild: b === W.buildOf({ ranged: true }, 0), edge: b.edge, blade: b.blade, shaft: b.shaft, shaftRadius: N(b.shaftRadius), langets: N(b.langets),
  section: b.section === null ? null : b.section === spec.build?.section ? 'own' : V(b.section),
});
out.buildOf = [];
out.freeShaft = [];
for (const [name, spec] of SPECS) {
  for (const shaftFrom of [WORLD.wear.shaftFrom, 0, 0.3, NaN, Infinity, -1, 1]) out.buildOf.push({ spec: name, shaftFrom: N(shaftFrom), out: buildOut(spec, W.buildOf(spec, shaftFrom)) });
  const build = W.buildOf(spec, WORLD.wear.shaftFrom);
  out.freeShaft.push({ spec: name, build: 'world', out: N(W.freeShaft(spec, build)) });
  for (const langets of [0, 0.2, NaN, 5]) out.freeShaft.push({ spec: name, build: N(langets), out: N(W.freeShaft(spec, { ...build, langets })) });
}

// ---- shields: shieldReach, shieldClosest, behindShield, shieldContact ---------------------------------------------------------------------------
out.shieldReach = Object.entries(W.SHIELDS).map(([key, spec]) => ({ shield: key, out: N(W.shieldReach(spec)) }));
out.shieldGeometry = [];
for (const key of [...Object.keys(W.SHIELDS), 'none']) {
  const spec = key === 'none' ? undefined : W.SHIELDS[key];
  for (let i = 0; i < 48; i += 1) {
    const normal = unit();
    let up = vec.sub([0, 1, 0], vec.scale(normal, normal[1]));
    up = vec.length(up) > 1e-6 ? vec.normalize(up) : [0, 1, 0];
    const across = vec.cross(up, normal);
    const centre = point(1);
    const radius = spec ? W.shieldReach(spec) : 0.3;
    const shield = { centre, normal, up, across, radius, spec };
    // Points and segments around it: near its face, through it, past its rim, behind it; some degenerate.
    const p = i % 16 === 3 ? [NaN, 0, 0] : vec.add(centre, point(0.6));
    const a = vec.add(vec.add(centre, vec.scale(normal, between(-0.3, 0.3))), point(0.4));
    let b = i % 16 === 0 ? a.slice() : i % 16 === 1 ? vec.add(a, [1e-7, 0, 0]) : i % 16 === 2 ? vec.add(a, vec.scale(normal, -between(0.1, 0.6))) : vec.add(a, point(0.8));
    if (i % 16 === 4) b = vec.add(a, [40, 0, 3]);
    if (i % 16 === 5) b = [NaN, 1, 1];
    const r = i % 16 === 6 ? 0 : between(0.01, 0.08);
    const hit = W.shieldContact(a, b, shield, r);
    out.shieldGeometry.push({
      shield: key, centre: V(centre), normal: V(normal), up: V(up), across: V(across), radius: N(radius), p: V(p), a: V(a), b: V(b), r: N(r),
      closest: V(W.shieldClosest(p, shield)), behind: W.behindShield(p, shield), behindA: W.behindShield(a, shield),
      contact: hit === null ? null : { depth: N(hit.depth), point: V(hit.point), along: N(hit.along), from: V(hit.from), away: V(hit.away), awayIsNormal: hit.away === normal, keys: Object.keys(hit) },
    });
  }
}

// ---- bleeding, bullets ------------------------------------------------------------------------------------------------------------------------
out.bleedRate = [];
for (const kind of ['cut', 'pierce', 'bite']) for (const zone of ['head', 'trunk', 'limb', 'neck']) for (let i = 0; i < 8; i += 1) {
  const joules = num(0, 400);
  out.bleedRate.push({ kind, zone, joules: N(joules), out: N(W.bleedRate(kind, joules, zone)) });
}
out.bleedToLose = [];
for (let i = 0; i < 80; i += 1) {
  const left = num(-0.1, 0.5);
  const seconds = num(0, 200);
  out.bleedToLose.push({ left: N(left), seconds: N(seconds), out: N(W.bleedToLose(left, seconds)) });
}
out.bulletRatingAt = [];
for (const key of [...Object.keys(OUTFITS), 'u']) for (const region of ['head', 'torso', 'limb', 'arm']) {
  out.bulletRatingAt.push({ outfit: key, region, out: N(W.bulletRatingAt(key === 'u' ? undefined : OUTFITS[key], region)) });
}
out.bulletProof = [];
for (const rating of [undefined, null, 0, 100, 512, 1000, 3000, NaN, Infinity]) for (const energy of [undefined, 512, 1000, 3000, 100, 0, NaN, Infinity]) {
  out.bulletProof.push({ rating: N(rating), energy: N(energy), out: N(W.bulletProof(rating, energy)) });
}
out.bulletRegion = ['head', 'trunk', 'lUpperArm', 'rThigh', '', 'u'].map((key) => ({ key: S(key === 'u' ? undefined : key), out: W.bulletRegion(key === 'u' ? undefined : key) }));

// ---- offHandAlong ---------------------------------------------------------------------------------------------------------------------------------
const offMoves = ['u', 'null', ...MOVE_KEYS.filter((key) => MOVES[key].offAlong !== undefined), 'k:kesagiri', 'k:tsuki'].map((m) => (m.startsWith('k:') || m === 'u' || m === 'null' ? m : `k:${m}`));
const moveOf = (name) => (name === 'u' ? undefined : name === 'null' ? null : MOVES[name.slice(2)]);
out.offHandAlong = [];
for (const [name, spec] of SPECS) for (const half of [false, true]) for (const move of offMoves) {
  out.offHandAlong.push({ spec: name, half, move, out: N(W.offHandAlong(spec, half, moveOf(move))) });
}
out.offHandAlongDefault = SPECS.map(([name, spec]) => ({ spec: name, out: N(W.offHandAlong(spec)) }));

// ---- segmentToDisc --------------------------------------------------------------------------------------------------------------------------------
out.segmentToDisc = [];
for (let i = 0; i < 160; i += 1) {
  const centre = point(1);
  const normal = unit();
  const radius = i % 20 === 0 ? 0 : between(0.1, 0.4);
  const a = vec.add(centre, point(0.6));
  const b = i % 20 === 1 ? a.slice() : i % 20 === 2 ? [NaN, 0, 0] : vec.add(a, point(0.8));
  const samples = i % 7 === 0 ? 4 : i % 7 === 1 ? 0 : i % 7 === 2 ? 1 : i % 7 === 3 ? 3.5 : undefined;
  const best = W.segmentToDisc(a, b, centre, normal, radius, samples);
  out.segmentToDisc.push({
    a: V(a), b: V(b), centre: V(centre), normal: V(normal), radius: N(radius), samples: N(samples),
    out: { distance: N(best.distance), point: V(best.point), pointIsCentre: best.point === centre, along: N(best.along), from: V(best.from), keys: Object.keys(best) },
  });
}

// ---- createWeapon, handShares ---------------------------------------------------------------------------------------------------------------
const valueOut = (v) => (v === undefined ? 'u' : v === null ? null : typeof v === 'number' ? N(v) : Array.isArray(v) ? V(v) : typeof v === 'object' ? '<object>' : v);
out.createWeapon = [];
for (const kind of [...Object.keys(W.WEAPONS), 'nope', 'u']) {
  const weapon = W.createWeapon(kind === 'u' ? undefined : kind);
  out.createWeapon.push({
    kind: S(kind === 'u' ? undefined : kind),
    out: weapon === null ? null : { keys: Object.keys(weapon), values: Object.keys(weapon).map((key) => (key === 'spec' ? (weapon.spec === W.WEAPONS[kind] ? 'table' : 'other') : valueOut(weapon[key]))) },
  });
}
out.handShares = SPECS.map(([name, spec]) => {
  const shares = W.handShares(spec);
  return { spec: name, keys: Object.keys(shares), main: N(shares.main), off: N(shares.off) };
});

// ---- shaftFlexOf, effectiveMassAt -------------------------------------------------------------------------------------------------------------
out.shaftFlexOf = SPECS.map(([name, spec]) => {
  const flex = W.shaftFlexOf(spec);
  return { spec: name, reach: N(flex.reach), wood: N(flex.wood), keys: Object.keys(flex), again: W.shaftFlexOf(spec) === flex };
});
out.effectiveMassAt = [];
for (const [name, spec] of SPECS) for (let i = 0; i < 10; i += 1) {
  const armMass = i === 0 ? 0 : num(0, 12);
  const distance = i === 1 ? -0.3 : num(-0.5, (spec.length ?? 1) + 0.3);
  const armLength = i % 3 === 0 ? undefined : num(0.4, 0.8);
  const along = i % 4 === 0 ? undefined : num(0, 1);
  const held = i % 5 === 0 ? undefined : next() < 0.5;
  out.effectiveMassAt.push({ spec: name, armMass: N(armMass), distance: N(distance), armLength: N(armLength), along: N(along), held: held === undefined ? 'u' : held, out: N(W.effectiveMassAt(spec, armMass, distance, armLength, along, held)) });
}

// ---- pointFirst, stoppedBlunt, harmMix ------------------------------------------------------------------------------------------------------------
out.pointFirst = [];
for (const [name, spec] of SPECS) for (let i = 0; i < 6; i += 1) {
  const along = i === 0 ? 0.5 : num(0, 1);
  const at = i === 1 ? spec.pointFrom ?? W.BLADES.pointShare : num(0, 1);
  out.pointFirst.push({ spec: name, along: N(along), at: N(at), out: W.pointFirst(spec, along, at) });
}
out.stoppedBlunt = [];
for (let i = 0; i < 80; i += 1) {
  const blunt = num(0, 1.2);
  const stopped = num(0, 1);
  out.stoppedBlunt.push({ blunt: N(blunt), stopped: N(stopped), out: N(W.stoppedBlunt(blunt, stopped)) });
}
out.harmMix = [];
for (const [name, spec] of SPECS) for (const mode of ['swing', 'thrust', 'chop', 'u']) for (let i = 0; i < 5; i += 1) {
  const along = i === 0 ? 0.98 : i === 1 ? 1.5 : num(0, 1);
  const at = i === 0 ? 1 : num(0, 1);
  const mix = W.harmMix(spec, mode === 'u' ? undefined : mode, along, at);
  out.harmMix.push({ spec: name, mode, along: N(along), at: N(at), keys: Object.keys(mix), blunt: N(mix.blunt), cut: N(mix.cut), pierce: N(mix.pierce) });
}

// ---- edges and points against armour --------------------------------------------------------------------------------------------------------
const OPT = [undefined, null];
out.cutOfEdgeProof = [];
for (let i = 0; i < 80; i += 1) {
  const joules = i < 2 ? OPT[i] : num(0, 600);
  out.cutOfEdgeProof.push({ joules: N(joules), out: N(W.cutOfEdgeProof(joules)) });
}
out.edgeProofOf = [];
for (let i = 0; i < 100; i += 1) {
  const cut = i < 2 ? OPT[i] : num(-0.2, 1.1);
  const roll = i % 5 === 0 ? undefined : num(0, 1);
  out.edgeProofOf.push({ cut: N(cut), roll: N(roll), out: N(W.edgeProofOf(cut, roll)) });
}
out.edgeThrough = [];
for (let i = 0; i < 100; i += 1) {
  const cut = i < 2 ? OPT[i] : num(-0.2, 1.1);
  const past = i === 2 ? undefined : num(-10, 400);
  out.edgeThrough.push({ cut: N(cut), past: N(past), out: N(W.edgeThrough(cut, past)) });
}
out.pierceOfPuncture = [];
for (let i = 0; i < 100; i += 1) {
  const joules = i < 2 ? OPT[i] : num(0, 1500);
  const width = i % 4 === 0 ? undefined : num(0.004, 0.05);
  out.pierceOfPuncture.push({ joules: N(joules), width: N(width), out: N(W.pierceOfPuncture(joules, width)) });
}
out.punctureOf = [];
for (let i = 0; i < 100; i += 1) {
  const pierce = i < 2 ? OPT[i] : num(-0.2, 1.1);
  const width = i % 4 === 0 ? undefined : num(0.004, 0.05);
  out.punctureOf.push({ pierce: N(pierce), width: N(width), out: N(W.punctureOf(pierce, width)) });
}
out.pointWidthOf = SPECS.map(([name, spec]) => ({ spec: name, out: N(W.pointWidthOf(spec)) }));
out.cuttingWidth = [];
for (let i = 0; i < 100; i += 1) {
  const width = i === 0 ? undefined : i === 1 ? W.PUNCTURE.width : num(0, 0.06);
  const cutProof = i % 6 === 2 ? undefined : i % 6 === 3 ? null : num(-0.2, 1.2);
  out.cuttingWidth.push({ width: N(width), cutProof: N(cutProof), out: N(W.cuttingWidth(width, cutProof)) });
}
out.pointThrough = [];
for (let i = 0; i < 160; i += 1) {
  const joules = i === 0 ? undefined : num(0, 1500);
  const pierce = i % 7 === 1 ? undefined : i % 7 === 2 ? null : num(-0.2, 1.1);
  const roll = i % 5 === 0 ? undefined : num(0, 1);
  const width = i % 3 === 0 ? undefined : num(0.004, 0.05);
  out.pointThrough.push({ joules: N(joules), pierce: N(pierce), roll: N(roll), width: N(width), out: N(W.pointThrough(joules, pierce, roll, width)) });
}

// ---- sliceGain, edgeSlide -----------------------------------------------------------------------------------------------------------------
const PROTECTIONS = ['u', 'empty', 0.3, 0.95, 'nullCut', 0.7];
const protectionOf = (p) => (p === 'u' ? undefined : p === 'empty' ? {} : p === 'nullCut' ? { cut: null } : { cut: p });
out.sliceGain = [];
for (const [name, spec] of SPECS) for (let i = 0; i < 6; i += 1) {
  const relative = i === 0 ? [0, 0, 0] : point(12);
  const dir = i === 1 ? relative.slice() : unit();
  const distance = i === 2 ? -0.1 : num(0, (spec.length ?? 1) * 1.2);
  const protection = PROTECTIONS[i];
  const slide = W.edgeSlide(spec, relative, dir, distance);
  out.sliceGain.push({
    spec: name, relative: V(relative), dir: V(dir), distance: N(distance), protection: protection === 'u' || protection === 'empty' || protection === 'nullCut' ? protection : N(protection),
    out: N(W.sliceGain(spec, relative, dir, distance, protectionOf(protection))),
    slide: { keys: Object.keys(slide), slide: N(slide.slide), press: N(slide.press), chord: N(slide.chord), across: N(slide.across) },
  });
}

// ---- slerpDir ---------------------------------------------------------------------------------------------------------------------------------
out.slerpDir = [];
for (let i = 0; i < 200; i += 1) {
  const a = unit();
  let b = unit();
  if (i % 10 === 0) b = a.slice();
  if (i % 10 === 1) b = vec.scale(a, -1);
  if (i % 10 === 2) b = vec.normalize(vec.add(vec.scale(a, -1), [1e-6, 0, 0]));
  if (i % 10 === 3) b = vec.normalize(vec.add(a, [0.01, 0, 0]));
  const special = i % 40 === 4 ? [0, 1, 0] : i % 40 === 5 ? [0, -1, 0] : null;
  const from = special ?? a;
  const to = special ? vec.scale(special, -1) : b;
  const t = i % 9 === 0 ? 0 : i % 9 === 1 ? 1 : i % 9 === 2 ? 0.5 : i % 9 === 3 ? 0.25 : between(0, 1);
  out.slerpDir.push({ a: V(from), b: V(to), t: N(t), out: V(W.slerpDir(from, to, t)) });
}

// ---- guardTargets, contactShare, levelCut, bladeTargets ---------------------------------------------------------------------------------
const BODIES = ['contender', 'samurai', 'knight'].map((preset) => {
  const body = buildBody(normaliseInputs(structuredClone(PRESETS[preset])));
  return { preset, heightM: body.heightM, lengths: { ankle: body.lengths.ankle, shank: body.lengths.shank, thigh: body.lengths.thigh, trunk: body.lengths.trunk } };
});
out.bodies = BODIES.map((b) => ({ preset: b.preset, heightM: N(b.heightM), ankle: N(b.lengths.ankle), shank: N(b.lengths.shank), thigh: N(b.lengths.thigh), trunk: N(b.lengths.trunk) }));
out.guardTargets = [];
for (const [key, style] of Object.entries(STYLES)) {
  if (!style.weaponGuard) continue;
  for (let b = 0; b < BODIES.length; b += 1) {
    const guard = W.guardTargets(style, BODIES[b]);
    out.guardTargets.push({ style: key, body: b, keys: Object.keys(guard), hand: V(guard.hand), dir: V(guard.dir), dirIsTable: guard.dir === style.weaponGuard.dir, handIsTable: guard.hand === style.weaponGuard.hand });
  }
}
out.contactShare = [];
for (const key of MOVE_KEYS) {
  const specs = MOVES[key].sweetSpot ? SPECS : [pick(SPECS), pick(SPECS)];
  for (const [name, spec] of specs) out.contactShare.push({ move: `k:${key}`, spec: name, out: N(W.contactShare(MOVES[key], spec)) });
}
out.levelCut = [...MOVE_KEYS.map((key) => ({ move: `k:${key}`, out: W.levelCut(MOVES[key]), again: W.levelCut(MOVES[key]) })), { move: 'u', out: W.levelCut(undefined), again: W.levelCut(undefined) }, { move: 'null', out: W.levelCut(null), again: W.levelCut(null) }];
out.bladeTargets = [];
for (const key of MOVE_KEYS) {
  const move = MOVES[key];
  if (move.path !== 'blade') continue;
  for (let i = 0; i < 7; i += 1) {
    const [name, spec] = pick(SPECS);
    const b = i % BODIES.length;
    const windup = move.windup;
    const t = i === 0 ? 0 : i === 1 ? windup : i === 2 ? (windup + move.extendUntil) / 2 : i === 3 ? move.extendUntil + 0.1 : i === 4 ? (move.windup + (move.meet ?? 0.5) * (move.extendUntil - move.windup)) : between(0, move.duration ?? 1);
    const aim = [between(0.3, 1.4), between(0.2, 1.9), between(-0.5, 0.5)];
    const reachShare = i === 5 ? 0.8 : undefined;
    const got = tryIt(() => W.bladeTargets(move, t, aim, BODIES[b], spec, reachShare));
    out.bladeTargets.push({
      move: `k:${key}`, t: N(t), aim: V(aim), body: b, spec: name, reachShare: N(reachShare),
      out: got.threw ? { threw: got.threw } : { keys: Object.keys(got.value), hand: V(got.value.hand), dir: V(got.value.dir) },
    });
  }
}

// ---- loadout --------------------------------------------------------------------------------------------------------------------------------
out.carriedAs = [...Object.keys(W.WEAPONS), ...Object.keys(STYLES), 'nope', '', 'u'].map((kind) => ({ kind: S(kind === 'u' ? undefined : kind), out: L.carriedAs(kind === 'u' ? undefined : kind) }));
out.drawnStyle = [...Object.keys(W.WEAPONS), ...Object.keys(STYLES), 'nope', '', 'u', 'null'].map((kind) => {
  const k = kind === 'u' ? undefined : kind === 'null' ? null : kind;
  return { kind: k === undefined ? 'u' : k, out: L.drawnStyle(k) };
});

// An input as loadout.js reads it: style, outfit.kind, rideWith, mounted, arms.{second, third}, sidearm (undefined: "u").
const inputOut = (inputs) => (inputs === undefined ? 'u' : {
  style: S(inputs.style), outfitKind: inputs.outfit === undefined ? 'u' : S(inputs.outfit.kind), rideWith: S(inputs.rideWith), mounted: inputs.mounted === undefined ? 'u' : inputs.mounted,
  arms: inputs.arms === undefined ? 'u' : { second: S(inputs.arms.second), third: S(inputs.arms.third) }, sidearm: S(inputs.sidearm),
});
const kitKeys = [...new Set([...Object.keys(L.KIT_ARMS), ...Object.keys(L.KIT_FIRST), ...Object.keys(L.KIT_RIDE), 'ring', 'casual'])];
const styleKeys = Object.keys(STYLES);
const weaponKeys = Object.keys(W.WEAPONS);
const CASES = [];
for (const kit of [...kitKeys, 'u']) {
  const styles = [...new Set([...(L.KIT_FIRST[kit] ?? []), pick(styleKeys), pick(styleKeys), pick(styleKeys), L.KIT_RIDE[kit], 'u', 'nope'].filter((s) => s !== undefined))];
  for (const style of styles) for (const mounted of ['u', false, true]) {
    const inputs = { name: 'x' };
    if (style !== 'u') inputs.style = style;
    if (kit !== 'u') inputs.outfit = { kind: kit, design: 0 };
    if (mounted !== 'u') inputs.mounted = mounted;
    const arms = L.KIT_ARMS[kit];
    const r = next();
    if (r < 0.45) {
      const choice = () => pick([undefined, 'none', ...(arms?.second ?? []), ...(arms?.third ?? []), 'katana', 'longbow', 'nope', '']);
      inputs.arms = {};
      const second = choice();
      const third = choice();
      if (second !== undefined) inputs.arms.second = second;
      if (third !== undefined) inputs.arms.third = third;
    }
    const s = next();
    if (s < 0.3) inputs.sidearm = pick([...styleKeys.slice(0, 40), ...weaponKeys.slice(0, 30), 'nope', '']);
    const w = next();
    if (w < 0.25) inputs.rideWith = pick(['own', 'lance', '']);
    CASES.push(inputs);
  }
}
for (const preset of Object.keys(PRESETS)) {
  const inputs = normaliseInputs(structuredClone(PRESETS[preset]));
  CASES.push(inputs);
  CASES.push({ ...inputs, mounted: true });
}
CASES.push(undefined);
out.loadout = CASES.map((inputs) => {
  const riding = L.ridingInputs(inputs);
  const resolved = L.resolveArms(inputs);
  const options = L.thirdOptions(inputs);
  return {
    inputs: inputOut(inputs),
    riding: riding === inputs ? 'same' : { keys: Object.keys(riding), style: S(riding.style), footStyle: S(riding.footStyle) },
    firstOptions: L.firstOptions(inputs),
    firstWeapon: L.firstWeapon(inputs),
    secondOptions: L.secondOptions(inputs),
    thirdOptions: options,
    secondFor: L.secondFor(inputs),
    thirdFor: L.thirdFor(inputs),
    thirdForNull: L.thirdFor(inputs, null),
    thirdForFirst: options.length ? L.thirdFor(inputs, options[0]) : 'none',
    resolveArms: { keys: Object.keys(resolved), first: resolved.first, second: resolved.second, third: resolved.third },
  };
});
// The presets as normaliseInputs leaves them, the fields loadout.js reads (the ported tests start from these).
out.presetInputs = Object.keys(PRESETS).map((preset) => ({ preset, inputs: inputOut(normaliseInputs(structuredClone(PRESETS[preset]))) }));

writeGolden('weapons-fns', out);
