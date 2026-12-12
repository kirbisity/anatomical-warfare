// C3: a blunt blow (physics/blunt.js BLUNT; tools/wounds.js's blunt section, its pair and blowAt). A man of the style (a brawler's bare
// fist; a veteran's war hammer and staff) and a man standing in his boxing guard in a kit, `gap` m apart, settled 0.6 s with no think; one
// blow of the move aimed at a place on him (his head, his chest, his left thigh: wounds.js's aims; standing in his guard he takes many on a
// forearm or upper arm, so a cell is named by its aim, `at-<aim>`, and the part met is read), the move's length and 0.25 s watched
// with no think. Read: the blow's landing (or block): the part, force, harm, energy, the head's speed change, its words (a fracture, a
// concussion); the struck man's damage and trauma at that part, his broken joints and his state.

import { brokenOf, inputsOf, num, words } from './common.mjs';

/** The blows: [style, the attacker's preset, the move, the gaps (m) its head reaches him at]. */
const BLOWS = [['street', 'street', 'cross', [0.6, 0.75]], ['warhammer', 'veteran', 'hammerSide', [1.1, 1.3]], ['staff', 'veteran', 'staffChop', [1.5, 1.8]]];
const ARMOURS = ['commoner', 'footman', 'samurai', 'knight'];
const lerp = (a, b, t) => a.map((value, index) => value + (b[index] - value) * t);
const at = (S, fighter, name) => S.point(fighter.x, S.body.P[name]);
/** wounds.js's aims: the head, the chest (0.55 of the way from the hips to the neck), the left thigh's middle. */
const AIMS = {
  head: (S, man) => at(S, man, 'head'),
  chest: (S, man) => lerp(at(S, man, 'pelvis'), at(S, man, 'neck'), 0.55),
  thigh: (S, man) => lerp(at(S, man, 'lHip'), at(S, man, 'lKnee'), 0.5),
};

export const PROBE = {
  id: 'C3',
  name: 'a blunt blow',
  why: 'BLUNT: armour turns an edge and still passes the blow; 68 of 91 readings were moved by no mutation, the blunt ones first',
  cells: () => BLOWS.flatMap(([style, attacker, move, gaps]) => Object.keys(AIMS).flatMap((aim) => ARMOURS.flatMap((armour) => gaps.map((gap) => ({ id: `C3/${style}/at-${aim}/${armour}/${gap}`, style, attacker, move, aim, armour, gap }))))),
  world: (S, cell) => ({
    entries: [{ inputs: inputsOf(S, cell.attacker, { style: cell.style }), corner: 'red' }, { inputs: inputsOf(S, 'amateur', { style: 'boxing', outfit: cell.armour }), corner: 'blue' }],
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
      haft: Boolean(hit?.haft),
      force: num(hit?.force),
      harm: num(hit?.harm),
      energy: num(hit?.energy),
      headDeltaV: num(hit?.headDeltaV),
      effects: words(hit),
      damage: part ? num(him.damage[part]) : null,
      trauma: part ? num(him.trauma?.[part]) : null,
      broken: brokenOf(him),
      state: him.state,
    };
  },
};
