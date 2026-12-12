// B10d's golden (the review of B10b, finding 2: a part of a man cut through the trunk reads him live, physics.js:10074 Object.create(defender)):
// node unity/Tools~/golden/trunk-ledge.mjs -> unity/Assets/Hacs/Sim/Tests/Golden/trunk-ledge.json
// A man cut through at the waist (physics.js cutOff, severTrunk) at the edge of a ledge 4 m high, his legs pushed off it, stepped 120 steps
// (advance, stepHalves). Each step: his `air` (groundStance writes it on him), the lower part's (read through its prototype, him), whether the
// part is clear of the ledge's face and the ground (every particle that meets a floor: its phantoms meet none, TRUNK_HALF.noFloor), and the
// part's centre of mass's upward speed (all its particles, by mass) after the step: WoundsSeverTrunkTests.
// APartReadsHisAirLiveItsFallOffALedgeIsDampedAsABodyInTheAir runs the same and compares each by its bits.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`trunk-ledge golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const { PARTICLES, PRESETS } = await load('src/body.js');
const { advance, createWorld, cutOff, placeOnFloor } = await load('src/physics.js');
const { createTerrain, slabOf } = await load('src/physics/terrain.js');

const terrain = createTerrain([slabOf([0, 0], [80, 40], 0), slabOf([-20, 0], [40, 40], 4, { bottom: 0 })], { sea: -30 });
const entries = ['red', 'blue'].map((corner) => ({ inputs: { ...PRESETS.contender, style: 'katana' }, corner }));
const world = createWorld(entries, { seed: 3, arena: { halfX: 5000, halfZ: 5000, open: true, terrain } });
const [man, foe] = world.fighters;
placeOnFloor(man, -0.6, 0, 4, Math.PI);
placeOnFloor(foe, -2.4, 0, 4, 0);
advance(world, 0.2);
const cutAs = { state: man.state, air: String(man.air) };
cutOff(world, man, { joint: 'waist', travel: [8, 0, 0] }, foe);
const lower = man.halves[0];
for (const index of lower.real) {
  man.v[index * 3] += 4;
  man.v[index * 3 + 1] += 2;
}
const rise = (half) => {
  let mass = 0;
  let momentum = 0;
  for (let index = 0; index < PARTICLES.length; index += 1) {
    const kg = 1 / half.invMass[index];
    mass += kg;
    momentum += kg * half.v[index * 3 + 1];
  }
  return momentum / mass;
};
const clear = (half) => PARTICLES.every((_, index) => half.radius[index] < 0 || (half.x[index * 3] > 0.3 && half.x[index * 3 + 1] - half.radius[index] > 0.3));
const steps = [];
for (let step = 0; step < 120; step += 1) {
  advance(world, 1 / 60);
  steps.push({ air: String(man.air), partAir: String(lower.air), clear: clear(lower), rise: f64(rise(lower)) });
}
writeGolden('trunk-ledge', { cut: [{ state: cutAs.state, air: cutAs.air, upper: lower.upper, real: lower.real }], steps });
