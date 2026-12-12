// The data of src/scenarios.js (slice B6a): node unity/Tools~/gen-scenarios.mjs [--check] -> Core/Content/Scenarios/ScenariosTables.g.cs.
// Every top-level const of scenarios.js that is data, read from the live module after it has loaded (its private ones exported in memory:
// contentlive.mjs): SCENARIOS' levels (their works, layouts and formations as the module built them at load), ARMIES' armies and ranks, and
// the levels' own tables (LEGION, SARHU, AGINCOURT ...). Where they hold code (a level's `cast`, its `wings.cast`, a rank's `make`) the path
// is listed and Content/Scenarios ports the function, citing its line. SCENARIOS.pyongyang's floor (`arena.terrain`, a getter over
// places/pyongyang.js) is listed as a getter and never called: the level is B7's (parked).

import { CHECK } from '../genfile.mjs';
import { bindingsOf, foreignObjects, liveModule, writeContentTables } from '../contentlive.mjs';

const MODULE = 'src/scenarios.js';
const live = await liveModule(MODULE);
const { tables, skipped } = bindingsOf(live, {});
// SCENARIOS' objects a record lists at another module's path (PackModules.cs leaves them to it): SCENARIOS.subway.arena is SUBWAY_ARENA.
const foreign = await foreignObjects(live.module.SCENARIOS, 'SCENARIOS', 'scenarios.js:');
console.log(`gen-scenarios.mjs: foreign ${foreign.map(([path, listed]) => `${path} = ${listed}`).join(', ') || 'none'}`);
const ok = writeContentTables({
  generator: 'gen-scenarios.mjs', module: MODULE, cls: 'ScenariosTables', out: 'Content/Scenarios/ScenariosTables.g.cs',
  summary: "The data of src/scenarios.js: SCENARIOS' levels, ARMIES, SPREAD and the levels' own tables, as the module holds them once loaded.",
  tables, skipped, foreign,
});
if (CHECK && !ok) process.exitCode = 1;
