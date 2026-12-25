// Writes the game's own jointed hands in what they wear, closed on a handle, for a set's cuffs and forearm plates to be tested and drawn against.
// In the forearm's frame at the hand point (rig.js: y along the forearm), a body of 1.742 m. Reads the game's source, changes nothing.
//   node dump_hands.mjs <repo root> <out.json> <wear: gothic, mitten, bare ...> [turns about the forearm, rad, comma-separated]
import { pathToFileURL } from 'node:url';
import { writeFileSync } from 'node:fs';

const [, , root, out, cover = 'gothic', turns = '0'] = process.argv;
const { handParts, handPose } = await import(pathToFileURL(`${root}/src/handform.js`));
const heel = 0.0617;
// (the forearm's end as the standard body has it: handform.js wristFit)
const fit = { heel, near: { a: 0.022, b: 0.022, x: -0.021, z: -0.002 }, far: { a: 0.025, b: 0.025, x: -0.018, z: -0.001 }, outerA: 0.036, outerB: 0.034 };
const result = {};
for (const side of ['l', 'r']) {
  for (const turn of turns.split(',').map(Number)) {
    const { parts } = handParts(handPose({ hold: 'grip', radius: 0.016, slant: 0 }, { heel }), { side, cover, turn, fit });
    result[`${side}/${turn}`] = Object.fromEntries(Object.entries(parts).map(([role, { positions, indices }]) => [role, { positions: Array.from(positions, (x) => +x.toFixed(5)), indices: Array.from(indices) }]));
  }
}
writeFileSync(out, JSON.stringify(result));
