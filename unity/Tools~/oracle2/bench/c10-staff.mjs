// C10: the staff smash (WEAPONS.staff; tools/oracle.js's 64 staff jobs, standing: test/staffflex.test.js's set-up). The roster's shaolin
// monk and a roster man (the plate knight of the oracle's jobs, and the unarmoured tosei) placed `gap` apart, settled 0.3 s with no think,
// both cooldowns set to 9, the smash thrown at a zone (the head, the body) and 1.4 s watched. Read: the oracle's numbers (thrown, landed,
// the fastest landing smash's speed, the hardest clash's energy, the staff broken) and the first smash that landed: its part, harm and
// force, its words; the man's state.

import { num, words } from './common.mjs';

const GAPS = [1.5, 1.7, 1.9, 2.1, 2.3];
const ZONES = ['head', 'body'];
const MEN = ['plate', 'tosei'];

export const PROBE = {
  id: 'C10',
  name: 'the staff smash',
  why: "WEAPONS.staff: the oracle's 64 staff jobs' set-up, standing, by gap and zone",
  cells: () => MEN.flatMap((man) => ZONES.flatMap((zone) => GAPS.map((gap) => ({ id: `C10/${man}/${zone}/${gap}`, man, zone, gap })))),
  world: (S, cell) => {
    const roster = (key) => structuredClone(S.roster.WARRIORS.find((warrior) => warrior.key === key).inputs);
    return { entries: [{ inputs: roster('shaolin'), corner: 'red' }, { inputs: roster(cell.man), corner: 'blue' }], options: { seed: 1 } };
  },
  drive: (S, cell, world) => {
    const [monk, man] = world.fighters;
    S.placeFighter(monk, -cell.gap / 2, 0);
    S.placeFighter(man, cell.gap / 2, 0);
    S.advance(world, 0.3);
    monk.cooldown = 9;
    man.cooldown = 9;
    const thrown = Boolean(S.throwPunch(world, monk, 'staffSmash', cell.zone));
    const from = world.events.length;
    S.advance(world, 1.4);
    let landed = null;
    let speed = 0;
    let clash = 0;
    let broke = false;
    for (const event of world.events.slice(from)) {
      if (event.kind === 'landed' && event.attacker === monk.id && event.punch === 'staffSmash') {
        landed ??= event;
        speed = Math.max(speed, event.speed);
      }
      if (event.kind === 'clash' && (event.fighter === monk.id || event.other === monk.id)) clash = Math.max(clash, event.energy ?? 0);
      if (event.kind === 'weaponBroke' && event.fighter === monk.id) broke = true;
    }
    return {
      thrown,
      landed: Boolean(landed),
      speed: landed ? speed : null,
      clash,
      broke,
      target: landed?.target ?? null,
      harm: num(landed?.harm),
      force: num(landed?.force),
      effects: words(landed),
      state: man.state,
    };
  },
};
