// The names the game keeps its settings under in the browser's storage, and the one-time move from the old names.
//
// The game was called Gladiator, and its keys began `gladiator.`; it is Anatomical Warfare now (renamed 2026-12-12), and the
// keys begin `anatomical-warfare.`. migrateStorageKeys() copies each old value to its new key when the new key is empty, and
// leaves the old keys where they are, so the old address's page still finds its settings. After it, everything reads and
// writes the new keys only. It runs as this module loads, so a module that reads a setting at load (the language does) is
// imported after this one: src/main.js and src/faceui/page.js name it first.

export const OLD_PREFIX = 'gladiator';
export const NEW_PREFIX = 'anatomical-warfare';

/** Every setting's new key, as the modules that own them spell it (the old key is the same with OLD_PREFIX for NEW_PREFIX). */
export const STORAGE_KEYS = [
  `${NEW_PREFIX}.lang`,
  `${NEW_PREFIX}.dynamicResolution`,
  `${NEW_PREFIX}.customBattle.v1`,
  `${NEW_PREFIX}.customBattle.setups.v1`,
  `${NEW_PREFIX}.cameraDials`,
  `${NEW_PREFIX}.deflectDials`,
  `${NEW_PREFIX}.faceCustom`,
  `${NEW_PREFIX}.fightControls`,
  `${NEW_PREFIX}.fightLegendSeen`,
  `${NEW_PREFIX}.introSeen`,
  `${NEW_PREFIX}.quality`,
  `${NEW_PREFIX}.look`,
  `${NEW_PREFIX}.battleBranch`,
  `${NEW_PREFIX}.sideRings.v1`,
  `${NEW_PREFIX}.story.v1`,
  `${NEW_PREFIX}.story.lang`,
  `${NEW_PREFIX}.tutorialDone`,
];

/** Key families that carry a suffix (a mode) after a slash: the Last Stand board and squad. Found by scanning the storage. */
export const STORAGE_FAMILIES = ['laststand-board/', 'laststand-squad/'];

const oldName = (key) => OLD_PREFIX + key.slice(NEW_PREFIX.length);

/** Copy each old key's value to its new key where the new one is missing. Never overwrites; safe to run again. Returns the count copied. */
export function migrateStorageKeys(storage = globalThis.localStorage) {
  let copied = 0;
  try {
    const copy = (key) => {
      if (storage.getItem(key) !== null) return;
      const old = storage.getItem(oldName(key));
      if (old === null) return;
      storage.setItem(key, old);
      copied++;
    };
    STORAGE_KEYS.forEach(copy);
    const names = [];
    for (let i = 0; i < storage.length; i++) names.push(storage.key(i));
    for (const name of names) {
      if (STORAGE_FAMILIES.some((family) => name?.startsWith(`${OLD_PREFIX}/${family}`))) copy(NEW_PREFIX + name.slice(OLD_PREFIX.length));
    }
  } catch {
    // (No storage, or one that throws: the game runs on its defaults.)
  }
  return copied;
}

migrateStorageKeys();
