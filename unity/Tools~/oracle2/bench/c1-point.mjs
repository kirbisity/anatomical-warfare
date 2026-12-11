// C1: a point against armour (weapons.js PUNCTURE, pointThrough; physics/ranged.js arrowHit). An archer 4 m from a knight-built man in a kit, settled
// 0.3 s with no think; an arrow of E joules (E over ARROW.joules: arrowHit's `energy`) meets him from behind at a place on him (the back of
// his head, of his chest, of his left thigh): the path from 2 m behind the place to 0.5 m past it (ranged.js firstHit: the part it meets
// first), and arrowHit with its own bounce and momentum (ARROW.bounce, ARROW_MOMENTUM). Read: the part met, whether it glanced, the harm, the pierce, the region and
// the words (stopped by the armour, through it, through a gap); the man's bleeding, his shot wounds' pool and his state.

import { inputsOf, num, words } from './common.mjs';

const ENERGIES = Array.from({ length: 12 }, (_, index) => Math.round(20 + (380 * index) / 11));
const ARMOURS = ['commoner', 'footman', 'samurai', 'knight'];
const lerp = (a, b, t) => a.map((value, index) => value + (b[index] - value) * t);
const at = (S, fighter, name) => S.point(fighter.x, S.body.P[name]);
const AIMS = {
  head: (S, man) => at(S, man, 'head'),
  chest: (S, man) => lerp(at(S, man, 'pelvis'), at(S, man, 'neck'), 0.55),
  thigh: (S, man) => lerp(at(S, man, 'lHip'), at(S, man, 'lKnee'), 0.5),
};

export const PROBE = {
  id: 'C1',
  name: 'a point against armour',
  why: "PUNCTURE is the table realism is fitted to (mail about 95 J, plate about 300 J); M1's and M7's target, which B could not resolve below x0.7",
  cells: () => ARMOURS.flatMap((armour) => Object.keys(AIMS).flatMap((aim) => ENERGIES.map((joules) => ({ id: `C1/${armour}/${aim}/${joules}`, armour, aim, joules })))),
  world: (S, cell) => ({
    entries: [{ inputs: inputsOf(S, 'veteran', { style: 'bow' }), corner: 'red' }, { inputs: inputsOf(S, 'knight', { outfit: cell.armour }), corner: 'blue' }],
    options: { seed: 1 },
  }),
  drive: (S, cell, world) => {
    const [shooter, man] = world.fighters;
    S.placeFighter(shooter, -2, 0);
    S.placeFighter(man, 2, 0);
    S.advance(world, 0.3);
    const place = AIMS[cell.aim](S, man);
    // (behind him: against the way he faces, his yaw's forward)
    const facing = S.pose.yawRotate([1, 0, 0], man.yaw);
    const from = place.map((value, index) => value - 2 * facing[index]);
    const to = place.map((value, index) => value + 0.5 * facing[index]);
    const hit = S.ranged.firstHit(world, shooter, from, to);
    const dir = S.pose.vec.normalize(S.pose.vec.sub(to, from));
    const before = world.events.length;
    if (hit) S.ranged.arrowHit(world, shooter, hit, dir, cell.joules / S.weapons.ARROW.joules);
    const event = world.events.slice(before).find((one) => one.kind === 'arrow');
    return {
      met: hit ? hit.target : null,
      bounced: Boolean(event?.bounced),
      harm: num(event?.harm),
      pierce: num(event?.pierce),
      region: event?.region ?? null,
      effects: words(event),
      bleed: num(man.bleed),
      gunshot: num(man.gunshot),
      state: man.state,
    };
  },
};
