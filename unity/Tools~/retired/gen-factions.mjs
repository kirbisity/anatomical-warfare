// The data of src/factions.js (slice B6c): node unity/Tools~/gen-factions.mjs [--check] -> Core/Content/Factions/FactionsTables.g.cs.
// Every top-level const of factions.js that is data, read from the live module (contentlive.mjs): FACTION_REGIONS, REGION_KEYS,
// REGION_ALIASES, POLITIES (its periods' `general` and `retainer` a card key or a rank, `knightGuard`'s results written as they are), POLITY_KEYS
// and FACTION_ALIASES. The functions (regionKey, polityKey, politySlots, homePolityOf, polityOfMan ...) and the maps worked out once at load
// (cardPolity, plainHome, firstHome, armyPolity: Maps, not data) are ported line for line in Content/Factions/Factions.cs.

import { CHECK } from '../genfile.mjs';
import { bindingsOf, liveModule, writeContentTables } from '../contentlive.mjs';

const MODULE = 'src/factions.js';
const live = await liveModule(MODULE);
const { tables, skipped } = bindingsOf(live, {
  cardPolity: "a Map worked out at load from politySlots (factions.js:385): Factions.cs works it out the same way",
  plainHome: "a Map worked out at load (factions.js:386): Factions.cs",
  firstHome: "a Map worked out at load (factions.js:387): Factions.cs",
  armyPolity: "a Map worked out at load from polityArmies (factions.js:411): Factions.cs",
});
const ok = writeContentTables({
  generator: 'gen-factions.mjs', module: MODULE, cls: 'FactionsTables', out: 'Content/Factions/FactionsTables.g.cs',
  summary: 'The data of src/factions.js: the regions, the factions (POLITIES) and the old keys each stands for now.',
  tables, skipped,
});
if (CHECK && !ok) process.exitCode = 1;
