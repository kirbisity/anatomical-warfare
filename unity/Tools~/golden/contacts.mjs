// Golden data for src/physics.js:7973-9696, the contacts (slice C7.4a): node unity/Tools~/golden/contacts.mjs
// -> unity/Assets/Hacs/Sim/Tests/Golden/contacts.json
// The range's functions that run without another slice's code, by the real source: the exported ones as imported, segmentsGap and
// strikerDistance compiled from the source text with the module state they read passed in (segmentPair, WORLD). Over fixed edges
// (degenerate segments, parallel and crossing ones, zero, NaN, the infinities, undefined options) and a fixed-seed spread; every
// weapon spec for hasHaft, strikerDistance and bluntHeaded; every helmet for rigidHelmet and shellStretch.
// Encoding: a number is f64 "<JS text> <bits hex>"; undefined is "u"; a weapon is its WEAPONS key; a helmet its HELMETS key.
// Every expectation is the JS's own result.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`contacts golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const physics = await load('src/physics.js');
const { WORLD } = await load('src/physics/config.js');
const { WEAPONS } = await load('src/weapons.js');
const { HELMETS } = await load('src/outfits.js');

// A top-level function of physics.js compiled from its own text, with the module-level names it reads given as arguments.
function sourceFunction(name, globals) {
  const text = readFileSync(join(root, 'src/physics.js'), 'utf8').replace(/\r\n/g, '\n');
  const start = text.indexOf(`\nfunction ${name}(`) + 1;
  const end = text.indexOf('\n}\n', start);
  if (start <= 0 || end < 0) throw new Error(`physics.js: no top-level function ${name}`);
  const names = Object.keys(globals);
  return new Function(...names, `"use strict";\n${text.slice(start, end + 2)}\nreturn ${name};`)(...names.map((key) => globals[key]));
}
const segmentPair = new Float64Array(12);
const segmentsGap = sourceFunction('segmentsGap', { segmentPair });
const strikerDistance = sourceFunction('strikerDistance', { WORLD });

// The inputs' own stream (the LCG of test/terrain.test.js).
let seed = 20261205;
const next = () => {
  seed = (seed * 1103515245 + 12345) % 2147483648;
  return seed / 2147483648;
};
const spread = (scale) => (next() - 0.5) * 2 * scale;
const v3 = (scale) => [spread(scale), spread(scale), spread(scale)];
const num = (x) => (x === undefined ? 'u' : f64(x));
const nums = (list) => list.map(num);

// ---- segments: closestBetween and segmentsGap on the same pairs ------------------------------------------------------------
const pairs = [
  [[0, 0, 0], [0, 0, 0], [0, 0, 0], [0, 0, 0]],
  [[0, 0, 0], [0, 0, 0], [1, 0, 0], [1, 2, 0]],
  [[1, 0, 0], [1, 2, 0], [0, 0, 0], [0, 0, 0]],
  [[0, 0, 0], [1, 0, 0], [0, 1, 0], [1, 1, 0]],
  [[0, 0, 0], [1, 0, 0], [2, 1, 0], [3, 1, 0]],
  [[0, 0, 0], [1, 0, 0], [-3, 1, 0], [-2, 1, 0]],
  [[0, 0, 0], [1, 0, 0], [0.5, -1, 0.2], [0.5, 1, 0.2]],
  [[0, 0, 0], [1, 1, 1], [1, 0, 0], [0, 1, 1]],
  [[0, 0, 0], [0, 1e-7, 0], [0, 0, 1], [1e-7, 0, 1]],
  [[-0, 0, -0], [1, -0, 0], [0.5, 0, 0], [0.5, 0, 0]],
  [[0, 0, 0], [2, 0, 0], [3, 0, 0], [5, 0, 0]],
  [[0, 0, 0], [NaN, 0, 0], [1, 1, 1], [2, 2, 2]],
  [[0, 0, 0], [Infinity, 0, 0], [1, 1, 1], [2, 2, 2]],
];
for (let i = 0; i < 400; i += 1) pairs.push([v3(1.5), v3(1.5), v3(1.5), v3(1.5)]);
for (let i = 0; i < 40; i += 1) {
  const p = v3(1);
  pairs.push([p, p, v3(1), v3(1)]);
}
const segments = pairs.map(([p1, q1, p2, q2]) => {
  const closest = physics.closestBetween(p1, q1, p2, q2);
  segmentPair.set([...p1, ...q1, ...p2, ...q2]);
  return { in: [nums(p1), nums(q1), nums(p2), nums(q2)], s: f64(closest.s), t: f64(closest.t), onFirst: nums(closest.onFirst), onSecond: nums(closest.onSecond), gap: f64(segmentsGap()) };
});

// ---- weapons: hasHaft, bluntHeaded, strikerDistance --------------------------------------------------------------------------
const weapons = Object.keys(WEAPONS).map((kind) => {
  const spec = WEAPONS[kind];
  const distances = [];
  for (const haft of [false, true]) {
    for (const span of [undefined, [-0.12, -0.02], [0.3, 0.9]]) {
      for (const s of [0, 0.25, 1]) distances.push({ haft, span: span ? nums(span) : 'u', s: f64(s), at: f64(strikerDistance({ weapon: { spec }, haft, span }, s)) });
    }
  }
  return { kind, hasHaft: physics.hasHaft(spec), bluntHeaded: physics.bluntHeaded(spec), distances };
});

// ---- crashes ------------------------------------------------------------------------------------------------------------------
const masses = [0, 1e-9, 0.5, 3, 28, 80, 450, Infinity, NaN];
const closings = [0, -1, 1e-7, 1e-6, 0.4, 2.5, 9, NaN];
const crashOf = [];
for (const a of masses) for (const b of masses) for (const closing of [0, 2.5, -1, NaN]) for (const restitution of [undefined, 0, 0.35]) {
  const r = physics.crashOf(a, b, closing, restitution);
  crashOf.push({ in: [f64(a), f64(b), f64(closing), num(restitution)], reduced: f64(r.reduced), impulse: f64(r.impulse), energy: f64(r.energy) });
}
const crashMass = [];
for (const local of [0, 4.5, 28, NaN]) for (const whole of [0, 28, 60, Infinity]) for (const into of [-1, 0, 1.2, 3, NaN]) for (const closing of closings) for (const supported of [undefined, false, true]) {
  crashMass.push({ in: [f64(local), f64(whole), f64(into), f64(closing), supported === undefined ? 'u' : supported], out: f64(physics.crashMass(local, whole, into, closing, supported)) });
}
const party = () => ({ local: 1 + next() * 40, whole: 20 + next() * 60, velocity: v3(4), supported: next() < 0.2 });
const crashBetween = [];
for (let i = 0; i < 200; i += 1) {
  const first = party();
  const second = party();
  const d = v3(1);
  const length = Math.sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]) || 1;
  const toward = [d[0] / length, d[1] / length, d[2] / length];
  const closing = next() * 8;
  const bounce = i % 3 === 0 ? undefined : next() * 0.5;
  const c = physics.crashBetween(first, second, toward, closing, bounce);
  const p = (x) => ({ local: f64(x.local), whole: f64(x.whole), velocity: nums(x.velocity), supported: x.supported });
  crashBetween.push({ first: p(first), second: p(second), toward: nums(toward), closing: f64(closing), bounce: num(bounce), massFirst: f64(c.massFirst), massSecond: f64(c.massSecond), reduced: f64(c.reduced), impulse: f64(c.impulse), energy: f64(c.energy), motion: f64(c.motion) });
}
const crashGive = [];
for (const key of ['trunk', 'head', 'lShank', 'rForearm']) for (const reduced of [0, 1e-4, 0.5, 6, 40, NaN]) for (const soft of [undefined, true, false]) {
  crashGive.push({ key, reduced: f64(reduced), soft: soft === undefined ? 'u' : soft, out: f64(physics.crashGive(null, key, reduced, soft)) });
}
const crashHardness = [undefined, null, 0, 0.3, 1, NaN].map((blunt) => ({ blunt: blunt === null ? null : num(blunt), out: f64(physics.crashHardness(blunt)) }));
const wholeVelocity = [];
for (let i = 0; i < 40; i += 1) {
  const count = 15;
  const kg = [];
  const v = [];
  for (let k = 0; k < count; k += 1) {
    kg.push(i === 0 ? 0 : 0.5 + next() * 12);
    v.push(...v3(5));
  }
  wholeVelocity.push({ masses: nums(kg), v: nums(v), out: nums(physics.wholeVelocity({ body: { masses: kg }, v })) });
}

// ---- blows ----------------------------------------------------------------------------------------------------------------------
const glanceShare = [];
for (const curve of [undefined, 0, -0.2, 0.4, 1, NaN]) for (let i = 0; i < 12; i += 1) {
  const dir = v3(1);
  const normal = v3(1);
  glanceShare.push({ curve: num(curve), dir: nums(dir), normal: nums(normal), out: f64(physics.glanceShare(curve, dir, normal)) });
}
const brainShare = [];
for (const blunt of [0, 0.4, 1, 1.6, NaN]) for (const rigid of [false, true]) for (const crush of [0, 0.5, 1, 2, NaN]) for (const padding of [undefined, 0, 0.3, 0.65, NaN]) {
  brainShare.push({ in: [f64(blunt), rigid, f64(crush), num(padding)], out: f64(physics.brainShare(blunt, rigid, crush, padding)) });
}
const contactStress = [];
for (const face of [undefined, null, 0, -0.01, 0.002, 0.01, 0.03, 0.2, Infinity, NaN]) for (const reference of [undefined, 0.04, 0.001]) {
  contactStress.push({ face: face === null ? null : num(face), reference: num(reference), out: f64(physics.contactStress(face, reference)) });
}
const blowPeak = [];
for (let i = 0; i < 120; i += 1) {
  const args = [next() * 60, next() * 12, 0.002 + next() * 0.02, i % 5 === 0 ? 0 : next() * 6, next() * 20, 1 + next() * 40];
  blowPeak.push({ in: nums(args), out: f64(physics.blowPeak(...args)) });
}
for (const args of [[0, 0, 0.004, 0, 0, 28], [10, 4, 0.008, 1.5, 1.5, 28], [10, 4, 0.008, 3, 1.5, 28], [10, 4, 0, 1, 2, 3], [NaN, 1, 0.01, 1, 2, 3]]) blowPeak.push({ in: nums(args), out: f64(physics.blowPeak(...args)) });
const helmets = Object.keys(HELMETS);
const shellStretch = [];
for (const helmet of [null, ...helmets]) for (const key of ['head', 'trunk', 'lForearm']) for (const deflects of [undefined, false, true]) {
  const gear = { helmet: helmet ? HELMETS[helmet] : undefined };
  shellStretch.push({ helmet, key, deflects: deflects === undefined ? 'u' : deflects, out: f64(physics.shellStretch(gear, key, deflects === undefined ? {} : { deflects })) });
}
const rigidHelmet = [];
for (const helmet of [null, ...helmets]) for (const deflects of [undefined, false, true]) for (const cut of [undefined, 0, 0.3, 0.6, 0.9]) {
  const gear = { helmet: helmet ? HELMETS[helmet] : undefined };
  const protection = {};
  if (deflects !== undefined) protection.deflects = deflects;
  if (cut !== undefined) protection.cut = cut;
  rigidHelmet.push({ helmet, deflects: deflects === undefined ? 'u' : deflects, cut: num(cut), out: physics.rigidHelmet(gear, protection) });
}
const surfaceCurve = [];
for (const helmet of [null, ...helmets]) for (const breastplate of [0, 0.5]) for (const key of ['head', 'trunk', 'lShank']) {
  surfaceCurve.push({ helmet, breastplate: f64(breastplate), key, out: f64(physics.surfaceCurve({ body: { gear: { helmet: helmet ? HELMETS[helmet] : undefined, breastplate } } }, key)) });
}

writeGolden('contacts', { segments, weapons, crashOf, crashMass, crashBetween, crashGive, crashHardness, wholeVelocity, glanceShare, brainShare, contactStress, blowPeak, shellStretch, rigidHelmet, surfaceCurve });
console.log(`contacts golden: ${segments.length} segment pairs, ${weapons.length} weapons, ${helmets.length} helmets`);
