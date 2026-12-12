// Saved setups (spec goal 10): a side as the player set it up (its men, their edits, where each stands) kept under a name
// in the browser, beside the custom battle (custombattle.js CUSTOM_BATTLE.storageKey's store), loaded again onto either
// side, and copied as a short text code to paste back in or share.
//
// A setup holds every man's full inputs as edited (body, kit, weapon, calories, sex, name), not a roster key or a rank to
// make him again from, so it plays the same after the game's units change. A setup is plain data:
//   { faction, allies, men: [{ unit, inputs, at, leads? }], edits }
// `faction` the side's own, `allies` the other factions it holds ([key], none in a code made before sides held several),
// `unit` his unit's id (custombattle.js customUnitsOf), `at` his place as his side sees it ([back, across], m: the floor's
// [x, z] turned so the side faces the same way whichever end it stands at), `leads` the side's general, `edits` each unit's
// unit editor settings (unitedit.js), so men added later are made the same.
//
// The code: each unit's first man in full, then each man as his unit and place with only what differs from that first man
// (a rank's men differ in name, face, height and the like), as JSON, packed (LZW over its UTF-8) into URL-safe base64,
// after a mark and version ("HS1."). A code that will not read back is no setup (null), never an error.

import { STYLES } from './moves.js';
import { polityKey } from './factions.js';

export const SAVED_SETUPS = {
  // The browser's store of setups, by name: { [name]: { code, faction, men, saved } }.
  storageKey: 'anatomical-warfare.customBattle.setups.v1',
  mark: 'HS1.',
  // Places are kept to the nearest 5 cm.
  placeStep: 0.05,
  // The packer's table stops growing at this many entries (a code of thousands of men still reads back).
  tableMost: 1 << 16,
};

const SETUP_ALPHABET = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_';

/** Bytes packed by LZW into URL-safe base64: each code as wide as the table could then be (it grows by one a code). */
function packBytes(bytes) {
  const table = new Map();
  for (let byte = 0; byte < 256; byte += 1) table.set(String.fromCharCode(byte), byte);
  const codes = [];
  let word = '';
  for (const byte of bytes) {
    const char = String.fromCharCode(byte);
    if (table.has(word + char)) {
      word += char;
      continue;
    }
    codes.push(table.get(word));
    if (table.size < SAVED_SETUPS.tableMost) table.set(word + char, table.size);
    word = char;
  }
  if (word) codes.push(table.get(word));
  let out = '';
  let bits = 0;
  let held = 0;
  codes.forEach((code, at) => {
    const width = Math.min(256 + at, SAVED_SETUPS.tableMost).toString(2).length;
    held = held * 2 ** width + code;
    bits += width;
    while (bits >= 6) {
      bits -= 6;
      out += SETUP_ALPHABET[Math.floor(held / 2 ** bits) % 64];
      held %= 2 ** bits;
    }
  });
  if (bits) out += SETUP_ALPHABET[(held * 2 ** (6 - bits)) % 64];
  return out;
}

/** packBytes undone: the bytes, or null where the text is not a packing. */
function unpackBytes(text) {
  const values = [...text].map((char) => SETUP_ALPHABET.indexOf(char));
  if (values.some((value) => value < 0)) return null;
  const table = [];
  for (let byte = 0; byte < 256; byte += 1) table.push([byte]);
  const out = [];
  let held = 0;
  let bits = 0;
  let next = 0;
  let previous = null;
  for (let at = 0; ; at += 1) {
    const width = Math.min(256 + at, SAVED_SETUPS.tableMost).toString(2).length;
    while (bits < width && next < values.length) {
      held = held * 64 + values[next];
      bits += 6;
      next += 1;
    }
    // (What is left is the last character's padding, fewer bits than a code.)
    if (bits < width) break;
    bits -= width;
    const code = Math.floor(held / 2 ** bits);
    held %= 2 ** bits;
    let entry;
    if (code < table.length) entry = table[code];
    else if (code === table.length && previous) entry = [...previous, previous[0]];
    else return null;
    out.push(...entry);
    if (previous && table.length < SAVED_SETUPS.tableMost) table.push([...previous, entry[0]]);
    previous = entry;
  }
  return out;
}

const isPlain = (value) => Boolean(value) && typeof value === 'object' && !Array.isArray(value);
const roundPlace = (value) => Math.round(value / SAVED_SETUPS.placeStep) * SAVED_SETUPS.placeStep;

/** A setup's code: the short text that setupFromCode reads back. */
export function setupCode(side) {
  const units = [];
  const firsts = new Map();
  const men = side.men.map((man) => {
    if (!firsts.has(man.unit)) {
      firsts.set(man.unit, units.length);
      units.push([man.unit, man.inputs]);
    }
    const index = firsts.get(man.unit);
    const first = units[index][1];
    // Only what differs from his unit's first man (and what that man has that he lacks, by name, under `-`).
    const own = {};
    for (const [key, value] of Object.entries(man.inputs)) if (JSON.stringify(value) !== JSON.stringify(first[key])) own[key] = value;
    const lacks = Object.keys(first).filter((key) => !(key in man.inputs));
    if (lacks.length) own['-'] = lacks;
    return [index, +roundPlace(man.at[0]).toFixed(2), +roundPlace(man.at[1]).toFixed(2), Object.keys(own).length ? own : 0, man.leads ? 1 : 0];
  });
  const allies = Array.isArray(side.allies) ? side.allies.filter((key) => typeof key === 'string') : [];
  const data = { v: 1, f: side.faction ?? null, ...(allies.length ? { a: allies } : {}), e: isPlain(side.edits) ? side.edits : {}, u: units, m: men };
  return `${SAVED_SETUPS.mark}${packBytes(new TextEncoder().encode(JSON.stringify(data)))}`;
}

/** The setup a code holds (as setupCode was given it, places to the nearest 5 cm), or null for a code that is not one. */
export function setupFromCode(code) {
  try {
    const text = String(code ?? '').replace(/\s+/g, '');
    if (!text.startsWith(SAVED_SETUPS.mark)) return null;
    const bytes = unpackBytes(text.slice(SAVED_SETUPS.mark.length));
    if (!bytes) return null;
    const data = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(new Uint8Array(bytes)));
    if (data?.v !== 1 || !Array.isArray(data.u) || !Array.isArray(data.m)) return null;
    if (!data.u.every((unit) => Array.isArray(unit) && typeof unit[0] === 'string' && isPlain(unit[1]))) return null;
    const men = [];
    for (const man of data.m) {
      if (!Array.isArray(man) || !data.u[man[0]] || !Number.isFinite(man[1]) || !Number.isFinite(man[2])) return null;
      const [unit, first] = data.u[man[0]];
      const own = isPlain(man[3]) ? man[3] : {};
      const inputs = { ...structuredClone(first), ...structuredClone(own) };
      delete inputs['-'];
      for (const key of Array.isArray(own['-']) ? own['-'] : []) delete inputs[key];
      men.push({ unit, inputs, at: [man[1], man[2]], ...(man[4] ? { leads: true } : {}) });
    }
    // (A code made before the factions were split by region names an old faction: the one it stands for now, factions.js FACTION_ALIASES.)
    const allies = Array.isArray(data.a) ? data.a.filter((key) => typeof key === 'string').map((key) => polityKey(key) ?? key) : [];
    return { faction: typeof data.f === 'string' ? polityKey(data.f) ?? data.f : null, allies, men, edits: isPlain(data.e) ? data.e : {} };
  } catch {
    // (A code cut short or mistyped: not a setup.)
    return null;
  }
}

// One fighter's code (the Deadliest Warrior screen, spec goal 14): the same format, a side of one man, so a code copied
// from either screen reads on the other. What the card calls him and whether he rides go in his unit's edits.
const FIGHTER_UNIT = 'fighter';

/** A lone fighter's code: { inputs, title, faction, mounted } as fighterFromCode reads it back. */
export function fighterCode({ inputs, title = null, faction = null, mounted = false }) {
  const { leads, saved, ...own } = inputs;
  return setupCode({ faction, edits: { [FIGHTER_UNIT]: { title: title ?? own.name ?? '', mounted: Boolean(mounted) } }, men: [{ unit: FIGHTER_UNIT, inputs: own, at: [0, 0], leads: true }] });
}

/**
 * The fighter a code holds ({ inputs, title, faction, mounted }), or null for a code that is not one. A whole side's code
 * gives its general, else its first man; a man with no style the game knows is no fighter (a forged or old code).
 */
export function fighterFromCode(code) {
  const setup = setupFromCode(code);
  const man = setup?.men.find((each) => each.leads) ?? setup?.men[0];
  if (!man || typeof man.inputs.style !== 'string' || !STYLES[man.inputs.style]) return null;
  const about = man.unit === FIGHTER_UNIT && isPlain(setup.edits[FIGHTER_UNIT]) ? setup.edits[FIGHTER_UNIT] : {};
  return {
    inputs: man.inputs,
    title: typeof about.title === 'string' && about.title ? about.title : String(man.inputs.name ?? ''),
    faction: setup.faction,
    mounted: about.mounted === true,
  };
}

/** The setups kept in this browser: { [name]: { code, faction, allies?, men, saved } } ({} where the store cannot be read). */
export function savedSetups(storage = globalThis.localStorage) {
  try {
    const kept = JSON.parse(storage?.getItem(SAVED_SETUPS.storageKey) ?? '{}');
    return isPlain(kept) ? kept : {};
  } catch {
    return {};
  }
}

/** Keep a side's setup under `name` (one already of that name is replaced); false where the browser will not keep it. */
export function saveSetup(name, side, storage = globalThis.localStorage) {
  const key = String(name ?? '').trim();
  if (!key) return false;
  try {
    const kept = savedSetups(storage);
    kept[key] = { code: setupCode(side), faction: side.faction ?? null, ...(side.allies?.length ? { allies: [...side.allies] } : {}), men: side.men.length, saved: Date.now() };
    storage.setItem(SAVED_SETUPS.storageKey, JSON.stringify(kept));
    return true;
  } catch {
    return false;
  }
}

/** The setup kept under `name`, or null. */
export function loadSavedSetup(name, storage = globalThis.localStorage) {
  const kept = savedSetups(storage)[String(name ?? '').trim()];
  return kept ? setupFromCode(kept.code) : null;
}

/** Forget the setup kept under `name`. */
export function deleteSetup(name, storage = globalThis.localStorage) {
  try {
    const kept = savedSetups(storage);
    delete kept[name];
    storage.setItem(SAVED_SETUPS.storageKey, JSON.stringify(kept));
    return true;
  } catch {
    return false;
  }
}

// My fighters (Deadliest Warrior's and the sandbox's): a fighter made, copied or kept, in the same store as the setups, as his
// one-man code (fighterCode) marked `fighter`, so the setup screen's list leaves him out and the fighter lists show only him.

/** The fighters kept in this browser, newest first: [{ name, saved, fighter: { inputs, title, faction, mounted } }]. */
export function savedFighters(storage = globalThis.localStorage) {
  return Object.entries(savedSetups(storage)).filter(([, entry]) => entry?.fighter)
    .map(([name, entry]) => ({ name, saved: entry.saved ?? 0, fighter: fighterFromCode(entry.code) }))
    .filter((each) => each.fighter).sort((a, b) => b.saved - a.saved);
}

/** Keep a fighter ({ inputs, title, faction, mounted }) under his title, or "title 2" and on where it is taken; the name kept, or null. */
export function saveFighter(fighter, storage = globalThis.localStorage) {
  const base = String(fighter.title || fighter.inputs?.name || '').trim() || 'Fighter';
  try {
    const kept = savedSetups(storage);
    let name = base;
    for (let n = 2; kept[name]; n += 1) name = `${base} ${n}`;
    kept[name] = { code: fighterCode(fighter), faction: fighter.faction ?? null, men: 1, saved: Date.now(), fighter: true };
    storage.setItem(SAVED_SETUPS.storageKey, JSON.stringify(kept));
    return name;
  } catch {
    return null;
  }
}
