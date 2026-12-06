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
import * as C from '../../../src/custombattle.js';
import { drawUp, musterLevel } from '../../../src/muster.js';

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

/**
 * The setup createSim takes for a custom battle (slice P1b): the page's custom battle screen's own steps (src/custombattle.js), as the game's tools
 * make one (tools/simcases.js custom()): the ground empty, each side `men / 2` of its faction's units on foot in turn (to the ground's cap), drawn
 * up in the level's formation (muster.js drawUp), the battle settled (settleBattle: its weather the ground's first, which for the Walls of Pyongyang
 * is the story's snow showers), its muster made (customSetup), and the level cast. The cast is the units' own, with no chance in it: the seed is the
 * fight's only.
 */
export function customBattleSetup({ map, factions, men }, seed) {
  const empty = C.customLevel({ map, factions, sides: { red: { men: [] }, blue: { men: [] } } });
  const caps = C.groundCaps(empty);
  const sides = {};
  for (const corner of ['red', 'blue']) {
    const units = C.customUnitsOf(factions[corner]).filter((unit) => !unit.mounted);
    const per = Math.min(Math.floor(men / 2), caps?.[corner] ?? caps?.side ?? 1e9);
    const picked = Array.from({ length: per }, (_, index) => units[index % units.length]);
    const places = drawUp(empty, corner, picked.map((unit) => unit.make()), 'level');
    sides[corner] = { men: picked.map((unit, index) => ({ unit: unit.id, at: places[index] })), formation: 'level' };
  }
  const battle = C.settleBattle({ map, factions, sides, lead: { corner: 'red', index: 0 } });
  const muster = C.customSetup(battle);
  const level = musterLevel(C.customLevel(battle), muster);
  const cast = level.cast();
  const entries = [...cast.red.map((inputs) => ({ inputs, corner: 'red' })), ...cast.blue.map((inputs) => ({ inputs, corner: 'blue' }))];
  const setup = { mode: 'level', scenario: C.CUSTOM_BATTLE.key, muster, entries, seed, place: level.scene, general: { corner: 'red', index: 0 }, battleMode: true, simQuality: 'high' };
  return { setup, title: `Custom battle: ${C.CUSTOM_BATTLE.maps[map]?.label ?? map}`, place: level.scene, level, weather: battle.weather };
}

/** A named battle's setup at `seed`: a set battle's (battleSetup) or a custom one's (customBattleSetup). */
export function namedBattle(name, seed) {
  const battle = BATTLES[name];
  return battle.custom ? customBattleSetup(battle.custom, seed ?? battle.seed) : battleSetup(battle.scenario, seed ?? battle.seed);
}

/**
 * The flagship battles by their live key: the battle, the seed a watch of it starts from, and its proof: the step its anchor is read at and the
 * camera's stations (slice P1b). A large battle fights in full what the camera sees (sim.js newCommand `view`), so the proof's camera is fixed: from
 * step `from` on the camera stands at `eye` and looks at `at` (JS axes, metres), its view `half` rad wide on the floor. The numbers are literals,
 * the same in Unity (Menu/Core/Duels.cs, pinned by a test), so the player's proof and battle-check.mjs hand the sim the same view bit for bit.
 */
export const BATTLES = {
  // The third flagship (the owner, 2026-12-06): Pyongyang, 8 February 1593, the Ming against Konishi's men in the town's broad street.
  // (74 men: a large battle too (tableduel.js largeBattleOf: more than 70), so its view is read: the fight with no view, 27d7e71f at step 3600, is not the page's watched one.)
  'battle-pyongyang': {
    scenario: 'pyongyang', seed: 1593,
    proof: {
      step: 3600,
      // (the street's fight is about x = -5, z = 1: from the side and above, then along the street from behind the Ming, then from behind the Japanese)
      stations: [
        { from: 0, eye: [-6, 12, 26], at: [-4, 1, 0], half: 0.5743 },
        { from: 1200, eye: [-22, 5, -8], at: [-2, 1, 0], half: 0.5743 },
        { from: 2400, eye: [14, 6, 10], at: [-2, 1, 0], half: 0.5743 },
      ],
    },
  },
  // The flagship's bout (the lead, 2026-12-06): the custom battle on the Walls of Pyongyang, Ming against Japanese, 500 asked: 510 men, under snow.
  'battle-pyongyang-walls': {
    custom: { map: 'pyongyang', factions: { red: 'ming', blue: 'japanese' }, men: 500 }, seed: 1593,
    proof: {
      step: 3600,
      // (the lines meet near x = -33, west of the wall at x = 1; the ground is 140 m by 18: from the side, then from behind the Ming, then from the wall's side)
      stations: [
        { from: 0, eye: [-33, 9, -24], at: [-33, 1, 0], half: 0.5743 },
        { from: 1200, eye: [-52, 6, -14], at: [-36, 1, 0], half: 0.5743 },
        { from: 2400, eye: [-12, 7, 13], at: [-30, 1, 0], half: 0.5743 },
      ],
    },
  },
};

/** The proof's view at `step` (the step about to be made, from 0): the last station begun, or null with none. */
export function proofView(name, step) {
  let view = null;
  for (const station of BATTLES[name]?.proof?.stations ?? []) if (step >= station.from) view = { eye: [station.eye[0], station.eye[2]], at: [station.at[0], station.at[2]], half: station.half };
  return view;
}
