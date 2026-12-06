// The set battles a live bout may name (slice P1, the Pyongyang flagship): a battle's setup as the page makes it for Battle Mode, with
// the one thing the page leaves to chance, its cast, drawn from the bout's seed instead.
//
// The page (src/main.js): chooseLevelSteps 3998-4020 casts the battle (`scenario.cast(Math.random)`), sizes each side to its cast and
// picks each side's general (sidegeneral.js defaultGeneralIndex); newBoutSteps 591-631 numbers a name used twice (606-611), takes the
// battle's own scene as the place (616), the man played's side and index as `general` (619), `battleMode` for a set battle (623) and the
// picture tier as the simulation's budget tier (627), and makes the world (sim.js createSim). Here the cast is `cast(seededRandom(seed))`,
// as the game's own tools cast a battle for a seed (tools/simcases.js scaledBattle: physics.js seededRandom), so a seed names one battle;
// the player's side is the page's first ('red', main.js state.playSide) and the tier the desktop's ('high').

import { battleOf } from '../../../src/scenarios.js';
import { seededRandom } from '../../../src/physics.js';
import { defaultGeneralIndex } from '../../../src/sidegeneral.js';

/** The setup createSim takes for the set battle `key` at `seed` (plain data), with its title, its place and the level it is made from. */
export function battleSetup(key, seed) {
  const level = battleOf(key);
  const cast = level.cast(seededRandom(seed));
  const sides = ['red', 'blue'].map((corner) => cast[corner].map((inputs) => ({ inputs, corner })));
  const names = new Map();
  for (const entry of [...sides[0], ...sides[1]]) {
    const count = (names.get(entry.inputs.name) ?? 0) + 1;
    names.set(entry.inputs.name, count);
    if (count > 1) entry.inputs = { ...entry.inputs, name: `${entry.inputs.name.split(' ')[0]} ${count}` };
  }
  const general = { corner: 'red', index: Math.max(0, defaultGeneralIndex(cast.red)) };
  const setup = { mode: 'level', scenario: key, muster: null, entries: structuredClone([...sides[0], ...sides[1]]), seed, place: level.scene, general, battleMode: true, simQuality: 'high' };
  return { setup, title: `${level.title}: ${level.place}`, place: level.scene, level };
}

/** The flagship battles by their live key: the battle and the seed a watch of it starts from. */
export const BATTLES = {
  // The third flagship (the owner, 2026-12-06): Pyongyang, 8 February 1593, the Ming against Konishi's men in the town's broad street.
  'battle-pyongyang': { scenario: 'pyongyang', seed: 1593 },
};
