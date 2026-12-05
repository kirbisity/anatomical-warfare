// Golden data for src/physics/config.js (slice C1): node unity/Tools~/golden/config.mjs
// config.js exports two tables (WORLD, SPACING) and no function: every value is dumped (a number as `f64`: text and float64 bits; Infinity and
// the computed `Math.PI / n` leaves included), with the keys of every object in Object.keys order, and the perturbations the oracle's
// --perturb makes (tools/oracle.js:107, run here on a fresh copy of the module with that function's own steps).

import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { f64, load, root, writeGolden } from './run.mjs';

const { WORLD, SPACING } = await load('src/physics/config.js');

const leaves = [];
const objects = [];
function walk(value, path) {
  if (typeof value === 'number') leaves.push({ path, kind: 'num', value: f64(value) });
  else if (typeof value === 'string') leaves.push({ path, kind: 'str', value });
  else if (Array.isArray(value)) leaves.push({ path, kind: 'arr', value: value.map(f64) });
  else {
    objects.push({ path, keys: Object.keys(value) });
    for (const key of Object.keys(value)) walk(value[key], `${path}.${key}`);
  }
}
walk(WORLD, 'WORLD');
walk(SPACING, 'SPACING');

// The oracle's perturb, on a fresh module instance (`?n` makes the module graph a new one); returns the new value of the leaf.
const specs = [
  ['WORLD.gravity', 0.5], ['WORLD.substeps', 2], ['WORLD.fists.bare.radius', 1.2], ['WORLD.fists.gloved.cutForce', 0.5], ['WORLD.blindsideAngle', 1.1],
  ['WORLD.skill.edgeTilt.1', 0.7], ['WORLD.heldOut.rest.2', -1], ['WORLD.tiers.stride.4', 3], ['SPACING.foot', 0.9], ['SPACING.horse', 1.0000000000000002], ['WORLD.headLock.sight', 1e-3],
  ['WORLD.mount.motion.walk.bob.0', 2.5],
];
const perturbed = [];
for (const [path, factor] of specs) {
  const tables = await import(`${pathToFileURL(join(root, 'src', 'physics', 'config.js')).href}?perturb=${perturbed.length}`);
  const keys = path.split('.');
  let holder = tables;
  for (const key of keys.slice(0, -1)) holder = holder[key];
  const last = keys.at(-1);
  if (typeof holder?.[last] !== 'number') throw new Error(`${path}: not a number`);
  holder[last] *= Number(factor);
  perturbed.push({ spec: `physics/config.js:${path}*${factor}`, path, factor: f64(factor), value: f64(holder[last]) });
}

// Paths the oracle refuses (not a number, or absent): the port must refuse them too.
const refused = ['WORLD', 'WORLD.fists', 'WORLD.fists.nothing', 'WORLD.standard.colours.red', 'WORLD.skill.edgeTilt', 'WORLD.skill.edgeTilt.2', 'WORLD.skill.edgeTilt.01', 'SPACING', 'WORLD.gravity.x'];
for (const path of refused) {
  let holder = { WORLD, SPACING };
  for (const key of path.split('.')) holder = holder?.[key];
  if (typeof holder === 'number') throw new Error(`${path} is a number: not a refusal`);
}

writeGolden('config', { leaves, objects, perturbed, refused });
