// The data of the other ways a battle is made (slice B6c): node unity/Tools~/gen-setups.mjs [--check] -> Core/Content/Setups/
// RandomArmyTables.g.cs (src/randomarmy.js), MusterTables.g.cs (src/muster.js), CustomBattleTables.g.cs (src/custombattle.js) and
// UnitEditTables.g.cs (src/unitedit.js), each read from the live module (contentlive.mjs). randomarmy.js is loaded first with its private consts
// exported (RANK_GRADES, GRADES); the other three are loaded as they are and their exported tables taken (their private consts are the corners'
// signs and lists, written in the ports). Content/Setups ports the functions line for line, each citing its line.
// - randomarmy.js: FACTION_ERAS, NAMED_GENERALS, FACTION_ARMIES and GENERALS are worked out at load from factions.js POLITIES; they are written
//   here as the module holds them and RandomArmy.cs works them out again the same way (RandomArmyTests holds the two equal). `sampledRanks` is
//   a Map (the ranks' samples, worked out when asked): left out.
// - custombattle.js: CUSTOM_BATTLE.maps.pyongyang and .canaltown are getters over places/pyongyang.js and places/canaltown.js (B7's): listed,
//   not called. CUSTOM_BATTLE.maps.subway.arena is props/arenasize.js SUBWAY_ARENA (written again here as data).

import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { CHECK } from '../genfile.mjs';
import { bindingsOf, liveModule, writeContentTables } from '../contentlive.mjs';
import { root } from '../golden/run.mjs';

const live = await liveModule('src/randomarmy.js');
const army = bindingsOf(live, { sampledRanks: 'a Map: each rank\'s sample, worked out when asked (randomarmy.js:153 rankSample); RandomArmy.cs keeps its own' });
let ok = writeContentTables({
  generator: 'gen-setups.mjs', module: 'src/randomarmy.js', cls: 'RandomArmyTables', out: 'Content/Setups/RandomArmyTables.g.cs',
  summary: "The data of src/randomarmy.js: RANDOM_ARMY, RANK_GRADES, GRADES, and the factions' eras, armies and generals as the module works them out at load.",
  tables: army.tables, skipped: army.skipped,
});
const load = async (path) => import(pathToFileURL(join(root, path)).href);
const muster = await load('src/muster.js');
ok = writeContentTables({
  generator: 'gen-setups.mjs', module: 'src/muster.js', cls: 'MusterTables', out: 'Content/Setups/MusterTables.g.cs',
  summary: 'The data of src/muster.js: MUSTER (the caps, the zones, the formations a side may take, the box).',
  tables: { MUSTER: muster.MUSTER }, skipped: { MUSTER_SIGN: "private: a corner's sign, { red: -1, blue: 1 } (Muster.cs)" },
}) && ok;
const custom = await load('src/custombattle.js');
ok = writeContentTables({
  generator: 'gen-setups.mjs', module: 'src/custombattle.js', cls: 'CustomBattleTables', out: 'Content/Setups/CustomBattleTables.g.cs',
  summary: "The data of src/custombattle.js: CUSTOM_BATTLE (its grounds, caps, order, first visit, budget and allies).",
  tables: { CUSTOM_BATTLE: custom.CUSTOM_BATTLE }, skipped: { CUSTOM_CORNERS: "private: ['red', 'blue'] (CustomBattle.cs)" },
}) && ok;
const unitedit = await load('src/unitedit.js');
ok = writeContentTables({
  generator: 'gen-setups.mjs', module: 'src/unitedit.js', cls: 'UnitEditTables', out: 'Content/Setups/UnitEditTables.g.cs',
  summary: "The data of src/unitedit.js: UNIT_EDIT (the fed slider's body mass indices and its calorie step).",
  tables: { UNIT_EDIT: unitedit.UNIT_EDIT }, skipped: {},
}) && ok;
if (CHECK && !ok) process.exitCode = 1;
