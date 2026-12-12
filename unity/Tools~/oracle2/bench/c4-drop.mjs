// C4: a drop by height (physics.js landOnFeet, groundImpact; WORLD.terrain.fall and WORLD.impact with landingLoad, the mass behind the
// landing: M4's blind spot, and what night-r2 changed). tools/jump.js dropOff's ledge (a slab `height` m high whose edge is at x = 2, the
// ground beyond it at 0), a man of a build and kit stood on it at x = 1 (placeOnFloor), settled 0.5 s; then he walks off it, his only
// order each step to go to x = 8 at a walk (no think: the order set as jobs-x1.mjs's mech/ladder sets it), 4 s. Read: the landing (the
// first impact's speed and words: lands hard, an ankle broken, the spine jarred), the hardest impact, his leg damage, his trunk's and
// thighs' damage, his broken joints and his state (a fall).

import { brokenOf, inputsOf, num, words } from './common.mjs';

const HEIGHTS = [0.5, 1, 1.5, 2, 2.5, 3, 3.5, 4];
/** Three body masses (the light man 75 kg, the heavy 118, the sumo 171), bare and in a knight's plate. */
const BUILDS = ['light', 'heavy', 'sumo'];
const KITS = { bare: null, plate: 'knight' };

export const PROBE = {
  id: 'C4',
  name: 'a drop by height',
  why: "WORLD.impact and landingLoad: M4's blind spot (1 job of 528), and what night-r2 changed",
  cells: () => BUILDS.flatMap((build) => Object.keys(KITS).flatMap((kit) => HEIGHTS.map((height) => ({ id: `C4/${build}/${kit}/${height}`, build, kit, height })))),
  world: (S, cell) => ({
    entries: [{ inputs: inputsOf(S, cell.build, { outfit: KITS[cell.kit] }), corner: 'red' }],
    options: { seed: 1, arena: { halfX: 30, halfZ: 30, open: true, terrain: S.terrain.createTerrain([S.terrain.slabOf([-10, 0], [24, 10], cell.height), S.terrain.slabOf([12, 0], [20, 20], 0)], { sea: -20 }) } },
  }),
  drive: (S, cell, world) => {
    const me = world.fighters[0];
    S.placeOnFloor(me, 1, 0, cell.height, 0);
    S.advance(world, 0.5);
    const from = world.events.length;
    S.advance(world, 4, () => {
      me.goTo = [8, 0, 0];
      me.move = 1;
    });
    const impacts = world.events.slice(from).filter((event) => event.kind === 'impact' && event.fighter === me.id);
    const first = impacts[0];
    return {
      impacts: impacts.length,
      speed: num(first?.speed),
      effects: words(first),
      hardest: impacts.reduce((most, event) => Math.max(most, event.speed ?? 0), 0),
      legL: me.legDamage.l,
      legR: me.legDamage.r,
      trunk: num(me.damage.trunk),
      lThigh: num(me.damage.lThigh),
      rThigh: num(me.damage.rThigh),
      broken: brokenOf(me),
      state: me.state,
      x: me.x[0],
    };
  },
};
