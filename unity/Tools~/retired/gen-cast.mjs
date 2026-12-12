// The data of src/cast.js (slice B6a): node unity/Tools~/gen-cast.mjs [--check] -> Core/Content/Scenarios/CastTables.g.cs.
// Every top-level const of cast.js that is data, read from the live module (its private ones exported in memory: contentlive.mjs), for
// Content/Scenarios/Cast.cs, which ports its functions line for line. Left out, each with why: below. (A list written inside a function's
// body, a maker's names, is that function's code and is ported with it.)

import { CHECK } from '../genfile.mjs';
import { bindingsOf, liveModule, writeContentTables } from '../contentlive.mjs';

const MODULE = 'src/cast.js';
const live = await liveModule(MODULE);
const { tables, skipped } = bindingsOf(live, {
  UNIT_MEAN: 'a Symbol (the unit mean rides on the man): Cast.cs keeps it beside him (UnitMeans)',
  DEALT: "body.js PRESETS filtered (randomCharacter's): no scenario level reads it",
  BOXERS: "body.js PRESETS filtered (randomBoxer's): no scenario level reads it",
});
const ok = writeContentTables({
  generator: 'gen-cast.mjs', module: MODULE, cls: 'CastTables', out: 'Content/Scenarios/CastTables.g.cs',
  summary: "The data of src/cast.js: CAST, UNIT_VARIATION, PERIOD_BUILD (peoples.js peopleBuilds' result), the name lists, the order's ranks.",
  tables, skipped,
});
if (CHECK && !ok) process.exitCode = 1;
