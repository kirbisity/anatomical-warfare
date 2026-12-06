// The tables of src/lastgate.js as data, for gen-aicontent.mjs (slice C8a): the live module's own objects, in its order, but for its input
// builders, which are code: LAST_GATE_FOES (every entry a function of `random`) is left out, and of each of LAST_GATE_MODES's levels the keys
// `hero`, `companion` and `enemy` (functions that make a man's inputs: cast.js and body.js, C9a's) are dropped, every other key kept in its
// order. Anything else that is a function, or a builder key that is not one, throws: the data is never changed by hand.
// LAST_GATE_HEROES is LAST_GATE_MODES and LAST_GATE_HERO_KEYS is LAST_GATE_MODE_KEYS in the source (lastgate.js:267-268): one object each here too.

import * as live from '../../src/lastgate.js';

const BUILDERS = ['hero', 'companion', 'enemy'];

function levelData(key, level) {
  const out = {};
  for (const name of Object.keys(level)) {
    const value = level[name];
    if (BUILDERS.includes(name)) {
      if (typeof value !== 'function') throw new Error(`LAST_GATE_MODES.${key}.${name} is not a function: lastgate-tables.mjs must keep it`);
      continue;
    }
    if (typeof value === 'function') throw new Error(`LAST_GATE_MODES.${key}.${name} is a function: not table data`);
    out[name] = value;
  }
  return out;
}

if (live.LAST_GATE_HEROES !== live.LAST_GATE_MODES || live.LAST_GATE_HERO_KEYS !== live.LAST_GATE_MODE_KEYS) throw new Error('lastgate.js: the heroes are no longer the modes');
for (const [kind, make] of Object.entries(live.LAST_GATE_FOES)) if (typeof make !== 'function') throw new Error(`LAST_GATE_FOES.${kind} is data: lastgate-tables.mjs must keep it`);

export const LAST_GATE = live.LAST_GATE;
export const LAST_GATE_MODES = Object.fromEntries(Object.entries(live.LAST_GATE_MODES).map(([key, level]) => [key, levelData(key, level)]));
export const LAST_GATE_MODE_KEYS = live.LAST_GATE_MODE_KEYS;
export const LAST_GATE_HEROES = LAST_GATE_MODES;
export const LAST_GATE_HERO_KEYS = LAST_GATE_MODE_KEYS;
export const LAST_GATE_BOARD = live.LAST_GATE_BOARD;
