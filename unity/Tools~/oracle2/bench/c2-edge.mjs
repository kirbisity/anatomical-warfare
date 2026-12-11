// C2: an edge against armour (weapons.js EDGE_PROOF, edgeThrough; physics.js: an edge cuts only with what it brings past the armour's
// proof). C3's set-up with a sword: a veteran with a katana and an amateur boxer in a kit (a commoner's, a footman's, a samurai's, a
// knight's) placed `gap` apart, settled 0.6 s with no think, a cut thrown at a place on him (throwPunch's `at`: his head, his chest, his left
// thigh) and watched for the move's duration and 0.25 s. Read: the katana's first blow that met him (landed or blocked), its part, harm,
// the energy it brought and the cut, its words; that part's damage, his bleeding, his broken joints and his state.

import { brokenOf, inputsOf, num, words } from './common.mjs';

/** The cuts: the diagonal (kesagiri) and the level (yokogiri), each at two gaps (m). */
const CUTS = [['kesagiri', [1.2, 1.5]], ['yokogiri', [1.2, 1.5]]];
const ARMOURS = ['commoner', 'footman', 'samurai', 'knight'];
const lerp = (a, b, t) => a.map((value, index) => value + (b[index] - value) * t);
const at = (S, fighter, name) => S.point(fighter.x, S.body.P[name]);
const AIMS = {
  head: (S, man) => at(S, man, 'head'),
  chest: (S, man) => lerp(at(S, man, 'pelvis'), at(S, man, 'neck'), 0.55),
  thigh: (S, man) => lerp(at(S, man, 'lHip'), at(S, man, 'lKnee'), 0.5),
};

export const PROBE = {
  id: 'C2',
  name: 'an edge against armour',
  why: 'EDGE_PROOF: the cut an edge brings past the armour (M3: x0.95 moved 188 of 528 ledger jobs; no prescribed cut measured it)',
  cells: () => CUTS.flatMap(([move, gaps]) => Object.keys(AIMS).flatMap((aim) => ARMOURS.flatMap((armour) => gaps.map((gap) => ({ id: `C2/${move}/${aim}/${armour}/${gap}`, move, aim, armour, gap }))))),
  world: (S, cell) => ({
    entries: [{ inputs: inputsOf(S, 'veteran', { style: 'katana' }), corner: 'red' }, { inputs: inputsOf(S, 'amateur', { style: 'boxing', outfit: cell.armour }), corner: 'blue' }],
    options: { seed: 1 },
  }),
  drive: (S, cell, world) => {
    const [me, him] = world.fighters;
    S.placeFighter(me, -cell.gap / 2, 0);
    S.placeFighter(him, cell.gap / 2, 0);
    S.advance(world, 0.6);
    const from = world.events.length;
    const thrown = Boolean(S.throwPunch(world, me, cell.move, null, { at: AIMS[cell.aim](S, him) }));
    S.advance(world, S.moves.MOVES[cell.move].duration + 0.25);
    const hit = world.events.slice(from).find((event) => event.attacker === me.id && event.defender === him.id && (event.kind === 'landed' || event.kind === 'blocked'));
    const part = hit?.target ?? null;
    return {
      thrown,
      hit: hit?.kind ?? null,
      target: part,
      harm: num(hit?.harm),
      energy: num(hit?.energy),
      cut: num(hit?.cut),
      effects: words(hit),
      damage: part ? num(him.damage[part]) : null,
      bleed: num(him.bleed),
      broken: brokenOf(him),
      state: him.state,
    };
  },
};
