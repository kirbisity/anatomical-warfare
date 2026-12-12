// The `kind` a saved file carries (a fighter's code, a whole fight's setup). Files are written under the game's present name
// and read under it or either older one (Gladiator, then the working name boxer-simulator), so a code kept earlier still loads.

export const FIGHTER_KIND = 'anatomical-warfare/fighter';
export const SETUP_KIND = 'anatomical-warfare/setup';

const FIGHTER_KINDS = [FIGHTER_KIND, 'gladiator/fighter', 'boxer-simulator/fighter'];
const SETUP_KINDS = [SETUP_KIND, 'gladiator/setup', 'boxer-simulator/setup'];

export const isFighterKind = (kind) => FIGHTER_KINDS.includes(kind);
export const isSetupKind = (kind) => SETUP_KINDS.includes(kind);
