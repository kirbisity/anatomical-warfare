// C6: a blow on the helmet (physics.js the glance off a helmet's curve and the padding's stretch of the blow: WORLD.helmet; the helmet
// knocked off: WORLD.helmetOff). C3's set-up aimed at the head alone: an attacker of a style and an amateur boxer in a helmeted kit (a
// knight's, a footman's, a samurai's) placed `gap` apart, settled 0.6 s with no think, the blow thrown at his head (throwPunch's `at`)
// and watched for the move's duration and 0.25 s. Read: the attacker's first blow that met him (landed or blocked), its part, harm, force
// and the head's change of speed, its words (glanced off the helmet, dazed), the head's damage, whether his helmet came off, his state.

import { inputsOf, num, words } from './common.mjs';

/** The blows: [style, the attacker's preset, the move, the gaps (m)]: from above, from the side, a staff's chop, a fist's hook. */
const BLOWS = [
  ['warhammer', 'veteran', 'hammerOverhead', [1.1, 1.3]],
  ['warhammer', 'veteran', 'hammerSide', [1.0, 1.2]],
  ['staff', 'veteran', 'staffChop', [1.6, 1.9]],
  ['street', 'street', 'hook', [0.55, 0.7]],
];
const HELMETS = ['knight', 'footman', 'samurai'];

export const PROBE = {
  id: 'C6',
  name: 'a blow on the helmet',
  why: 'WORLD.helmet: the glance and the padding, and the helmet knocked off (PLAN-b2 section 4)',
  cells: () => BLOWS.flatMap(([style, attacker, move, gaps]) => HELMETS.flatMap((helmet) => gaps.map((gap) => ({ id: `C6/${move}/${helmet}/${gap}`, style, attacker, move, helmet, gap })))),
  world: (S, cell) => ({
    entries: [{ inputs: inputsOf(S, cell.attacker, { style: cell.style }), corner: 'red' }, { inputs: inputsOf(S, 'amateur', { style: 'boxing', outfit: cell.helmet }), corner: 'blue' }],
    options: { seed: 1 },
  }),
  drive: (S, cell, world) => {
    const [me, him] = world.fighters;
    S.placeFighter(me, -cell.gap / 2, 0);
    S.placeFighter(him, cell.gap / 2, 0);
    S.advance(world, 0.6);
    const from = world.events.length;
    const thrown = Boolean(S.throwPunch(world, me, cell.move, null, { at: S.point(him.x, S.body.P.head) }));
    S.advance(world, S.moves.MOVES[cell.move].duration + 0.25);
    const hit = world.events.slice(from).find((event) => event.attacker === me.id && event.defender === him.id && (event.kind === 'landed' || event.kind === 'blocked'));
    return {
      thrown,
      hit: hit?.kind ?? null,
      target: hit?.target ?? null,
      harm: num(hit?.harm),
      force: num(hit?.force),
      headDeltaV: num(hit?.headDeltaV),
      effects: words(hit),
      head: num(him.damage.head),
      helmetOff: Boolean(him.helmetOff),
      state: him.state,
    };
  },
};
