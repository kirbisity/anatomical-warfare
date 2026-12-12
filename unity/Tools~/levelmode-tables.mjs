// The constant tables of Level Mode's own code as data, for gen-levelmode.mjs (slice B3-T): the live modules' own objects, each re-exported as
// it is (never copied by hand), in the order the generated class declares them:
//   - levelmode/config.js:5 LEVEL_CONFIG (the level's tuning: interact, supplies, rest, boss, wade, awareRange);
//   - levelmode/cutscene.js:16 CUTSCENE (the boss's death scene's phases and timings);
//   - levelmode/ending.js:45 ENDING_WAIT and :51 TWIST (the castle's ending: the door's wait in a world with no screen, the twist's words and times);
//   - levelmode/water.js:19 WATER, :49 BATTLE_WATER (WATER's keys over WATER: one class) and :96 STENCH (ripples, splashes, the sewage's reek);
//   - levelmode/stage.js:347 SEAL (a boss room's seals' defaults).
// None is held by a world by reference (none is a module of probe/identity.mjs TABLE_MODULES): plain records (gen-tables-lib.mjs).

import { LEVEL_CONFIG as config } from '../../src/levelmode/config.js';
import { CUTSCENE as cutscene } from '../../src/levelmode/cutscene.js';
import { ENDING_WAIT as endingWait, TWIST as twist } from '../../src/levelmode/ending.js';
import { BATTLE_WATER as battleWater, STENCH as stench, WATER as water } from '../../src/levelmode/water.js';
import { SEAL as seal } from '../../src/levelmode/stage.js';

export const LEVEL_CONFIG = config;
export const CUTSCENE = cutscene;
export const ENDING_WAIT = endingWait;
export const TWIST = twist;
export const WATER = water;
export const BATTLE_WATER = battleWater;
export const STENCH = stench;
export const SEAL = seal;
