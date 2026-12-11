// C7: a kick's rebound (BLUNT.rebound, physics.js:9384 kickRebound, night-r2's mechanism; FIX-1's Q2 and Q3 by prescribed input). The
// contender (Muay Thai) and a man of a kit `gap` m apart, settled 0.6 s with no think; the kick thrown at its zone (a check raised first
// where the target is `check`: test/styles.test.js lowKickInto, jobs-x1.mjs kick/checked); 0.8 s watched with no think. Read: the kick's
// landing (or block): its force, harm, the rebound's share and the striker's speed change, its words; the kicker's leg damage and broken
// joints (a shin broken on the kick); the target's state.

import { brokenOf, inputsOf, num, words } from './common.mjs';

const KICKS = [['lowKick', 'legs'], ['roundhouse', 'body'], ['knee', 'body']];
const TARGETS = { flesh: ['light', null], mail: ['amateur', 'templar'], plate: ['knight', null], check: ['light', null] };
const GAPS = [0.75, 0.9];

export const PROBE = {
  id: 'C7',
  name: "a kick's rebound",
  why: "BLUNT.rebound, night-r2's new mechanism: Q2 and Q3 by prescribed input, where the corpus reached neither",
  cells: () => KICKS.flatMap(([move, zone]) => Object.keys(TARGETS).flatMap((target) => GAPS.map((gap) => ({ id: `C7/${move}/${target}/${gap}`, move, zone, target, gap })))),
  world: (S, cell) => {
    const [preset, outfit] = TARGETS[cell.target];
    return { entries: [{ inputs: inputsOf(S, 'contender', { style: 'muayThai' }), corner: 'red' }, { inputs: inputsOf(S, preset, { outfit }), corner: 'blue' }], options: { seed: 1 } };
  },
  drive: (S, cell, world) => {
    const [kicker, target] = world.fighters;
    S.placeFighter(kicker, -cell.gap / 2);
    S.placeFighter(target, cell.gap / 2);
    S.advance(world, 0.6);
    if (cell.target === 'check') S.perform(world, target, 'check');
    const from = world.events.length;
    const thrown = Boolean(S.throwPunch(world, kicker, cell.move, cell.zone));
    S.advance(world, 0.8);
    const hit = world.events.slice(from).find((event) => event.attacker === kicker.id && event.defender === target.id && (event.kind === 'landed' || event.kind === 'blocked'));
    return {
      thrown,
      hit: hit?.kind ?? null,
      target: hit?.target ?? null,
      force: num(hit?.force),
      harm: num(hit?.harm),
      strikerShare: num(hit?.strikerShare),
      strikerDeltaV: num(hit?.strikerDeltaV),
      effects: words(hit),
      legL: kicker.legDamage.l,
      legR: kicker.legDamage.r,
      kickerBroken: brokenOf(kicker),
      targetState: target.state,
    };
  },
};
