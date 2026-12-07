// Golden data for slice C7.4b's pure functions (the wounds): node unity/Tools~/golden/wounds.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/wounds.json
// Those of src/physics/{lodge,blunt,wear,armourwear}.js and src/physics.js:9697-11937 that read only numbers and the tables: lodgeDepth,
// lodgeHold, skullLeft; fleshStretch, faceThrough, guardGives; keenness, bluntEdge, armourHardness, stopIn; armourStageAt, wearWork,
// wearFrom over every construction; boneShare, collapseAt, deathAt, strikeLiveUntil over every move (MOVES). Over fixed edges (zero,
// the halves, NaN, the infinities, undefined) and a fixed-seed spread. Every expectation is the JS's own result.
// Encoding: a number is f64 "<JS text> <bits hex>"; undefined is "u"; null is "n".
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`wounds golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const physics = await load('src/physics.js');
const lodge = await load('src/physics/lodge.js');
const blunt = await load('src/physics/blunt.js');
const wear = await load('src/physics/wear.js');
const armourwear = await load('src/physics/armourwear.js');
const { MOVES } = await load('src/moves.js');
const { harmMix, WEAPONS } = await load('src/weapons.js');

// The inputs' own stream (the LCG of test/terrain.test.js).
let seed = 20261205;
const next = () => {
  seed = (seed * 1103515245 + 12345) % 2147483648;
  return seed / 2147483648;
};
const num = (x) => (x === undefined ? 'u' : x === null ? 'n' : f64(x));
const edges = [0, -0, 0.5, 1, 2, 1e-7, 1e6, NaN, Infinity, -Infinity, -1];

// ---- lodge.js ------------------------------------------------------------------------------------------------------------------
const lodgeDepth = [];
const lefts = [{ flesh: 0, bone: 0 }, { flesh: 40, bone: 0 }, { flesh: 40, bone: 300 }, { flesh: 1e-9, bone: 1e-9 }, { flesh: 120, bone: 900 }];
for (const left of lefts) {
  for (const [cleaving, pierce] of [[0, 0], [10, 0], [20, 0], [60, 0], [500, 0], [5000, 0], [0, 30], [30, 30], [10, 400], [NaN, 0], [Infinity, 0]]) {
    for (const reach of [undefined, 0.02, Infinity]) {
      const radius = 0.05 + next() * 0.1;
      const boneRadius = next() * 0.04;
      const got = lodge.lodgeDepth(left, radius, boneRadius, cleaving, pierce, reach);
      lodgeDepth.push({ in: [num(left.flesh), num(left.bone), num(radius), num(boneRadius), num(cleaving), num(pierce), num(reach)], depth: num(got.depth), bone: num(got.bone), thrust: got.thrust });
    }
  }
}
for (let i = 0; i < 120; i += 1) {
  const left = { flesh: next() * 200, bone: next() < 0.2 ? 0 : next() * 1500 };
  const radius = 0.03 + next() * 0.15;
  const boneRadius = next() * 0.05;
  const cleaving = next() * 900;
  const pierce = next() < 0.5 ? 0 : next() * 900;
  const got = lodge.lodgeDepth(left, radius, boneRadius, cleaving, pierce);
  lodgeDepth.push({ in: [num(left.flesh), num(left.bone), num(radius), num(boneRadius), num(cleaving), num(pierce), 'u'], depth: num(got.depth), bone: num(got.bone), thrust: got.thrust });
}

const lodgeHold = [];
for (const depth of [0, 0.01, 0.05, 0.2]) {
  for (const bone of [0, 0.005, 0.02, 0.1]) {
    for (const [engaged, pinched, barbed, wall, firm] of [[0.002, false, false, undefined, undefined], [0.05, true, false, Infinity, 1], [0.1, false, true, 0.0065, 0.5], [0.3, true, true, 0.01, 2]]) {
      lodgeHold.push({ in: [num(depth), num(bone), num(engaged), pinched, barbed, num(wall), num(firm)], hold: num(lodge.lodgeHold({ depth, bone }, engaged, pinched, barbed, wall, firm)) });
    }
  }
}
for (let i = 0; i < 60; i += 1) {
  const depth = next() * 0.3;
  const bone = next() * 0.1;
  const engaged = next() * 0.4;
  lodgeHold.push({ in: [num(depth), num(bone), num(engaged), false, false, 'u', 'u'], hold: num(lodge.lodgeHold({ depth, bone }, engaged)) });
}

const skullLeft = [...edges, 0.7, 1.3].map((toughness) => {
  const got = lodge.skullLeft(toughness);
  return { in: num(toughness), flesh: num(got.flesh), bone: num(got.bone) };
});

// ---- blunt.js ------------------------------------------------------------------------------------------------------------------
const fleshStretch = [...edges, 0.003, 0.02, 0.07].map((depth) => ({ in: num(depth), out: num(blunt.fleshStretch(depth)) }));
const faceThrough = [];
for (const face of [undefined, null, 0, -0.01, 0.01, 0.03, NaN]) for (const depth of [0, 0.02, 0.1]) faceThrough.push({ in: [num(face), num(depth)], out: num(blunt.faceThrough(face, depth)) });
const guardGives = [];
for (const [impulse, mass, force, gap] of [[0, 0, 0, 0], [10, 3, 400, 0.1], [30, 3, 400, 0.01], [30, 0, 400, 0.1], [5, 6, -10, 0.2], [NaN, 3, 400, 0.1], [Infinity, 3, 400, 0.1]]) {
  const got = blunt.guardGives(impulse, mass, force, gap);
  guardGives.push({ in: [num(impulse), num(mass), num(force), num(gap)], through: num(got.through), holds: num(got.holds), taken: num(got.taken) });
}
for (let i = 0; i < 80; i += 1) {
  const impulse = next() * 60;
  const mass = 0.5 + next() * 8;
  const force = next() * 900;
  const gap = next() * 0.3;
  const got = blunt.guardGives(impulse, mass, force, gap);
  guardGives.push({ in: [num(impulse), num(mass), num(force), num(gap)], through: num(got.through), holds: num(got.holds), taken: num(got.taken) });
}

// ---- wear.js -------------------------------------------------------------------------------------------------------------------
// (A weapon as keenness reads it: its wear's `edge` width, absent where it has no wear.)
const keenness = [undefined, 0.5, 1, 1.5, 3, 20, NaN, Infinity].map((edge) => ({ in: num(edge), out: num(wear.keenness(edge === undefined ? {} : { wear: { edge } })) }));
const bluntEdge = [];
for (const kind of Object.keys(WEAPONS).sort()) {
  const spec = WEAPONS[kind];
  if (!spec.harm?.swing) continue;
  for (const edge of [undefined, 1, 2.5, 8]) {
    const mix = harmMix(spec, 'swing', next(), next());
    const before = [mix.blunt, mix.cut, mix.pierce];
    wear.bluntEdge(edge === undefined ? {} : { wear: { edge } }, mix);
    bluntEdge.push({ weapon: kind, edge: num(edge), in: before.map(num), blunt: num(mix.blunt), cut: num(mix.cut), pierce: num(mix.pierce) });
  }
}
const armourHardness = [undefined, null, 0, 0.1, 0.5, 0.9, 1, NaN].map((cut) => ({ in: num(cut), out: num(wear.armourHardness(cut === null ? null : { cut })) }));
const stopIn = [];
for (const deflects of [undefined, false, true]) for (const pierce of [undefined, 0, 0.3, 0.6, 0.9, 1]) stopIn.push({ in: [deflects ?? 'u', num(pierce)], out: num(wear.stopIn({ deflects, pierce })) });

// ---- armourwear.js -------------------------------------------------------------------------------------------------------------
const constructions = Object.keys(armourwear.ARMOUR_WEAR.constructions);
const armourStageAt = [];
const wearWork = [];
const wearFrom = [];
for (const construction of [...constructions, 'none']) {
  for (const w of [0, 0.25, 0.5, 0.99, 1, 1.5, 2, 3, NaN]) armourStageAt.push({ construction, in: num(w), stage: armourwear.armourStageAt(construction, w)?.name ?? 'n' });
  for (const [edge, point, blunt, travel, up] of [[0, 0, 0, null, null], [120, 0, 0, null, null], [0, 80, 0, [0, 1, 0], [0, 1, 0]], [0, 80, 0, [0, -1, 0], [0, 1, 0]], [30, 40, 600, [0.3, 0.5, 0.1], [0, 1, 0]], [0, 80, 0, [0, 0, 0], [0, 1, 0]]]) {
    wearWork.push({ construction, in: [num(edge), num(point), num(blunt), travel ? travel.map(num) : 'n', up ? up.map(num) : 'n'], out: num(armourwear.wearWork(construction, { edge, point, blunt, travel, up })) });
  }
  for (const work of [0, 10, 30, 31, 70, 150, 400, 5000, NaN, Infinity]) wearFrom.push({ construction, in: num(work), out: num(armourwear.wearFrom(construction, work)) });
}

// ---- physics.js ----------------------------------------------------------------------------------------------------------------
const boneShare = [];
for (const joules of [0, 10, 50, 200, 1000, NaN]) {
  for (const square of [0, 0.5, 1]) for (const near of [undefined, null, 0, 20, 300]) boneShare.push({ in: [num(joules), num(square), num(near)], out: num(physics.boneShare(joules, square, near)) });
}
for (let i = 0; i < 60; i += 1) {
  const joules = next() * 800;
  const square = next();
  const near = next() < 0.5 ? undefined : next() * 400;
  boneShare.push({ in: [num(joules), num(square), num(near)], out: num(physics.boneShare(joules, square, near)) });
}
const strikeLiveUntil = [];
for (const move of Object.keys(MOVES).sort()) strikeLiveUntil.push({ move, out: num(physics.strikeLiveUntil(MOVES[move])) });

writeGolden('wounds', {
  lodgeDepth, lodgeHold, skullLeft, fleshStretch, faceThrough, guardGives, keenness, bluntEdge, armourHardness, stopIn,
  armourStageAt, wearWork, wearFrom, boneShare, limits: { collapseAt: num(physics.collapseAt()), deathAt: num(physics.deathAt()) }, strikeLiveUntil,
});
