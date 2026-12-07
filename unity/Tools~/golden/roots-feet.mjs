// Golden data for slice C7.3a's pure helpers (src/physics/gait.js, heat.js with kitHeat under a pack, footing.js; physics.js capsules,
// capsuleEnds, helmetSlip, outsideBase): node unity/Tools~/golden/roots-feet.mjs -> unity/Assets/Hacs/Sim/Tests/Golden/roots-feet.json
// On the two men of the duel the step probes record (stepdump.mjs `duel`: cases.duel('plate', 'tosei', 7)) as they stand at step 300's
// start: the world is fought here as the probe fought it (think then step, 1/60 s; the 300th think), checked against the probe's own
// world.json, and the C# test loads that probe (Probes~/duel/step300/000-before-begin.json). Only what the slice's C# runs without a
// placeholder: no limbShares (C7.2) behind it (walkStride, cornering and the run's speeds need it), no afflictions (C7.5a).
// Encoding: a number is `f64` ("<JS text> <bits hex>"), a boolean is itself, null is null. Calls in the order listed (gaitKind keeps
// `gaitRun` on the man; capsules caches on him).
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, privateFunction, root, writeGolden } from './run.mjs';

if (process.version !== 'v22.23.5') throw new Error(`roots-feet golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const { loadSource } = await load('unity/Tools~/probe/corpus.mjs');
const S = await loadSource();
const { WORLD } = await load('src/physics/config.js');
const { FLAME } = await load('src/physics/flame.js');
const gait = await load('src/physics/gait.js');
const heat = await load('src/physics/heat.js');
const footing = await load('src/physics/footing.js');
const { P } = await load('src/body.js');
const outsideBase = privateFunction('src/physics.js', 'outsideBase');

// ---- the duel at step 300's start, as the probe has it ----
const world = S.cases.duel('plate', 'tosei', 7);
for (let index = 0; index < 299; index += 1) {
  S.thinkAll(world, 1 / 60);
  S.step(world, 1 / 60);
}
S.thinkAll(world, 1 / 60);
const recorded = readFileSync(join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Tests', 'Probes~', 'duel', 'step300', 'world.json'), 'utf8');
if (JSON.stringify(S.snapshotWorld(world)) !== recorded) throw new Error('roots-feet golden: the duel at step 300 is not the probe\'s world.json');

const num = (x) => f64(x);
const vec = (v) => v.map(num);

// ---- gait.js: the body's gait, the walk-run switch (gaitKind keeps `gaitRun`), the push-off, the track ----
const PACES = [0, 0.5, 1.5, 1.9, 2, 2.1, 2.3, 4, 1];
const gaits = world.fighters.map((fighter) => {
  const body = gait.gaitBody(fighter.body);
  return {
    body: { power: num(body.power), quickness: num(body.quickness), legLength: num(body.legLength), top: num(body.top), accel: num(body.accel), brake: num(body.brake), runShare: num(body.runShare) },
    footworkQuickness: num(gait.footworkQuickness(fighter)),
    hipHeight: num(gait.hipHeightOf(fighter)),
    walkRunSpeed: num(gait.walkRunSpeed(fighter)),
    gaitKind: PACES.map((pace) => ({ pace: num(pace), run: gait.gaitKind(fighter, pace) })),
    pushOff: num(gait.pushOff(fighter)),
    halfTrack: [0, 0.5, 1].map((share) => ({ share: num(share), half: num(gait.halfTrack(fighter, share)) })),
    cornerPaceStraight: num(gait.cornerPace(fighter, 0)),
  };
});

// ---- heat.js: a fresh heat, the climates' air, sweat, strain and the load's watts on each man ----
const climates = [...Object.keys(WORLD.heat.climates), 'nowhere'].map((place) => {
  const climate = heat.climateOf(place);
  return { place, temperate: climate === WORLD.heat.climates.temperate, evaporation: num(heat.evaporationShare(climate)) };
});
const fresh = heat.freshHeat();
const heats = {
  fresh: { core: num(fresh.core), last: num(fresh.last), debt: num(fresh.debt), kit: fresh.kit, toSweat: num(fresh.toSweat) },
  climates,
  sweat: [36, 37, 37.5, 38, 38.5, 39, 40, 42].map((core) => ({ core: num(core), watts: num(heat.sweatWatts(core)) })),
  men: world.fighters.map((fighter) => ({ strain: num(heat.heatStrain(fighter)), loadWatts: num(heat.loadWatts(fighter)) })),
};

// ---- footing.js footingOn (footing.test.js's body under the sole, and a spread), partUnder round each man ----
const under = (offset, velocity, mass, height, radius) => {
  const R = 0.17;
  const rise = Math.sqrt(Math.max(0, R * R - offset * offset));
  return { fighter: { body: { massKg: mass } }, height, radius, normal: [0, rise / R, offset / R], velocity };
};
const footings = [];
for (const offset of [0, 0.05, 0.1, 0.14, 0.169]) {
  for (const velocity of [[0, 0, 0], [0.6, 0, 0], [0, 0, -1.2]]) {
    for (const [legVelocity, mass, flattened] of [[[0, 0, 0], 80, false], [[1.3, 0, 0], 60, false], [[4, 0, 0.5], 130, false], [[1.3, 0, 0], 130, true]]) {
      for (const leg of [[0, -1, 0], [0.3, -0.95, 0.1]]) {
        const body = under(offset, velocity, 110, 0.6, 0.12);
        const found = footing.footingOn(body, { leg, velocity: legVelocity, legLength: 0.9, mass, flattened });
        footings.push({
          under: { mass: num(110), height: num(0.6), radius: num(0.12), normal: vec(body.normal), velocity: vec(velocity) },
          leg: vec(leg), velocity: vec(legVelocity), legLength: num(0.9), mass: num(mass), flattened,
          found: { knock: vec(found.knock), slipped: found.slipped, height: num(found.height), size: num(found.size) },
        });
      }
    }
  }
}
const parts = [];
for (const [index, fighter] of world.fighters.entries()) {
  const at = [fighter.x[P.pelvis * 3], fighter.x[P.pelvis * 3 + 2]];
  for (const [dx, dz] of [[0, 0], [0.1, 0.05], [-0.2, 0.1], [0.35, -0.3], [1.5, 0]]) {
    for (const sole of [0.05, 0.12]) {
      for (const legLength of [Infinity, 0.9]) {
        const found = footing.partUnder(world.fighters, null, at[0] + dx, at[1] + dz, sole, (other) => other === world.fighters[1 - index], legLength);
        parts.push({
          man: index, x: num(at[0] + dx), z: num(at[1] + dz), sole: num(sole), legLength: num(legLength),
          found: found && { fighter: world.fighters.indexOf(found.fighter), key: found.key, height: num(found.height), normal: vec(found.normal), point: vec(found.point), radius: num(found.radius), bottom: num(found.bottom), velocity: vec(found.velocity) },
        });
      }
    }
  }
}

// ---- physics.js: capsules and their ends, the helmet's slip under a blow, outsideBase ----
const capsules = world.fighters.map((fighter) => S.capsules(fighter).map((capsule) => ({
  key: capsule.key, a: capsule.a, b: capsule.b, radius: num(capsule.radius), bLength: capsule.bLength === undefined ? null : num(capsule.bLength), leg: capsule.leg ?? null,
  ends: S.capsuleEnds(fighter, capsule).map(vec),
})));
const slips = [];
for (const [index, fighter] of world.fighters.entries()) {
  const head = [fighter.x[P.head * 3], fighter.x[P.head * 3 + 1], fighter.x[P.head * 3 + 2]];
  for (const [dx, dy, dz] of [[0.1, 0, 0], [0, 0.11, 0], [0.08, 0.05, 0.02], [0, -0.1, 0.03], [0, 0, 0]]) {
    for (const headDeltaV of [0, 1.5, 4, 9]) {
      const slip = S.helmetSlip(fighter, { point: [head[0] + dx, head[1] + dy, head[2] + dz], headDeltaV });
      slips.push({ man: index, point: vec([head[0] + dx, head[1] + dy, head[2] + dz]), headDeltaV: num(headDeltaV), slip: slip && { energy: num(slip.energy), joules: num(slip.joules), hold: slip.hold, h: num(slip.h), caught: num(slip.caught) } });
    }
  }
}
const bases = [];
for (const at of [[0, 1, 0], [0.3, 1, 0.1], [-0.4, 1, 0.5], [2, 0, -1]]) {
  for (const [first, second] of [[[0, 0, 0], [0.5, 0, 0]], [[-0.2, 0, 0.1], [0.2, 0, -0.1]], [[0.1, 0, 0.1], [0.1, 0, 0.1]], [[0, 0, 0], [0, 0, 1e-5]]]) {
    bases.push({ at: vec(at), first: vec(first), second: vec(second), outside: num(outsideBase(at, first, second)) });
  }
}

// ---- heat.js kitHeat without a pack, with a light one, and with flame.js withTanks's (`outfit.packKg = FLAME.tanksKg`, more than the
// duel's armour: armourKg 0): last, as it changes the men ----
const kits = [];
for (const [index, fighter] of world.fighters.entries()) {
  for (const packKg of [undefined, 10, FLAME.tanksKg]) {
    if (packKg === undefined) delete fighter.body.inputs.outfit.packKg;
    else fighter.body.inputs.outfit.packKg = packKg;
    fighter.heat.kit = null;
    const kit = heat.kitHeat(fighter);
    kits.push({
      man: index, packKg: packKg === undefined ? null : num(packKg),
      kit: { key: kit.key, cover: num(kit.cover), area: num(kit.area), conductance: num(kit.conductance), breath: num(kit.breath), armourKg: num(kit.armourKg), carriedKg: num(kit.carriedKg), tissue: num(kit.tissue) },
    });
  }
}

writeGolden('roots-feet', { gait: gaits, heat: heats, footingOn: footings, partUnder: parts, capsules, helmetSlip: slips, outsideBase: bases, kitHeat: kits });
