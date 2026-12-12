// The data of src/armythemes.js and what it reads of src/factions.js (slice B6a): node unity/Tools~/gen-armythemes.mjs [--check]
//   -> Core/Content/Scenarios/ArmyThemesTables.g.cs.
// Every top-level const of armythemes.js that is data, from the live module (its private ones exported in memory: contentlive.mjs), and
// factions.js POLITY_KEYS (themeFor's `POLITIES[inputs.polity]`: whether a key is a polity), for Content/Scenarios/ArmyThemes.cs.

import { CHECK } from '../genfile.mjs';
import { bindingsOf, foreignObjects, liveModule, writeContentTables } from '../contentlive.mjs';
import { load } from '../golden/run.mjs';

const MODULE = 'src/armythemes.js';
const live = await liveModule(MODULE);
const { POLITY_KEYS } = await load('src/factions.js');
const { tables, skipped } = bindingsOf(live, {});
// ARMY_THEMES' objects a record lists at another module's path (PackModules.cs leaves them to it).
const foreign = await foreignObjects(live.module.ARMY_THEMES, 'ARMY_THEMES', 'armythemes.js:');
console.log(`gen-armythemes.mjs: foreign ${foreign.map(([path, listed]) => `${path} = ${listed}`).join(', ') || 'none'}`);
const ok = writeContentTables({
  foreign,
  generator: 'gen-armythemes.mjs', module: MODULE, cls: 'ArmyThemesTables', out: 'Content/Scenarios/ArmyThemesTables.g.cs',
  summary: 'The data of src/armythemes.js (ARMY_THEMES, BATTLE_THEMES, ARMY_DEFAULT, FACTION_THEMES, THEME_SHADE, THEME_CONTRAST, its private tables) and factions.js POLITY_KEYS.',
  tables: { ...tables, 'factions.POLITY_KEYS': POLITY_KEYS }, skipped,
  extraNotes: ["`factions.POLITY_KEYS`: src/factions.js's, what themeFor reads of POLITIES (whether a key is a polity)."],
});
if (CHECK && !ok) process.exitCode = 1;
