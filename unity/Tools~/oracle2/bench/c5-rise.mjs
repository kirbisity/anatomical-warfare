// C5: the rise (physics/rising.js; WORLD.rise). tools/getting-up.js riseAlone's trial: a man of a build and kit beside a light man 4 m off
// (neither thinks), settled 0.5 s, shoved over by an impulse of 3.5 times his mass (N s) at his neck, shoulders and pelvis, along
// [cos a, 0.1, sin a]; once he is down, spent (his stamina set to 0) or fresh; then 1/60 s at a time for 15 s or until he stands. Read:
// when he fell, how many tries, the seconds in each stage of the rise (gather, roll, push, step, kneel, stand), the stalls, whether he braced
// or crawled, when he stood (from the shove and from the start of the rise that stood), his state.

import { inputsOf } from './common.mjs';

const BUILDS = ['light', 'heavy'];
const KITS = { bare: null, plate: 'knight' };
/** riseAlone's angles for its seeds 0 and 1 (seed x 2.4 rad). */
const ANGLES = [0, 2.4];
const CONDITIONS = ['fresh', 'spent'];
const STAGES = ['gather', 'roll', 'push', 'step', 'kneel', 'stand'];
const SECONDS = 15;

export const PROBE = {
  id: 'C5',
  name: 'the rise',
  why: 'WORLD.rise (67 numbers): prone and supine, fresh and spent, bare and in plate (PLAN-b2 section 4)',
  cells: () => BUILDS.flatMap((build) => Object.keys(KITS).flatMap((kit) => ANGLES.flatMap((angle) => CONDITIONS.map((condition) => ({ id: `C5/${build}/${kit}/${angle}/${condition}`, build, kit, angle, condition }))))),
  world: (S, cell) => ({
    entries: [{ inputs: inputsOf(S, cell.build, { outfit: KITS[cell.kit] }), corner: 'red' }, { inputs: inputsOf(S, 'light'), corner: 'blue' }],
    options: { seed: 1 },
  }),
  drive: (S, cell, world) => {
    const [man, other] = world.fighters;
    const { P } = S.body;
    S.placeFighter(other, 4);
    S.advance(world, 0.5);
    const shove = man.body.masses.reduce((sum, mass) => sum + mass, 0) * 3.5;
    S.deliverImpulse({ fighter: man, shares: [[P.neck, 1], [P.lShoulder, 0.5], [P.rShoulder, 0.5], [P.pelvis, 0.3]], direction: [Math.cos(cell.angle), 0.1, Math.sin(cell.angle)], impulse: shove });
    const seconds = Object.fromEntries(STAGES.map((name) => [name, 0]));
    let fellAt = null;
    let started = null;
    let stage = null;
    let tries = 0;
    let stalls = 0;
    let set = false;
    let braced = false;
    let crawled = false;
    let stoodAt = null;
    let riseTime = null;
    for (let elapsed = 0; elapsed < SECONDS; elapsed += 1 / 60) {
      S.advance(world, 1 / 60);
      if (man.state === 'down') fellAt ??= elapsed;
      if (fellAt !== null && !set) {
        if (cell.condition === 'spent') man.stamina = 0;
        set = true;
      }
      if (man.state === 'rising' && man.rise) {
        if (stage === null) tries += 1;
        started ??= elapsed;
        stage = man.rise.stage;
        if (!(stage in seconds)) throw new Error(`C5: a stage of the rise the probe does not know: ${stage}`);
        seconds[stage] += 1 / 60;
        if (man.rise.braced) braced = true;
      } else if (stage !== null) {
        if (man.state === 'up' && !man.crawling) {
          stoodAt = elapsed;
          riseTime = elapsed - started;
          break;
        }
        if (man.crawling) crawled = true;
        stalls += 1;
        stage = null;
      }
    }
    return {
      fellAt,
      tries,
      ...seconds,
      stalls,
      braced,
      crawled,
      stoodAt,
      riseTime,
      stamina: man.stamina,
      state: man.state,
    };
  },
};
