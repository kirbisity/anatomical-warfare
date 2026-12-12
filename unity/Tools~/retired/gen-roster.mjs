// The tables of src/roster.js that C9a ports, as typed C# (slice C9a): node unity/Tools~/gen-roster.mjs [--check] -> Core/Content/Roster/RosterTables.g.cs.
// The rules are gen-tables-lib.mjs's. UNIT_NAMES (a unit's name by its roster key, roster.js:48) is a plain table and comes whole. The others
// are not tables to read but what the roster's builders make (WARRIORS: warrior() and unitNamed over body.js PRESETS, ported in
// Content/Roster/Roster.cs; CARDS: factions.js's slots; TEST_WARRIORS: the flame test's units), or the matchmaking's numbers (PAIRING, STARS),
// which no ported code reads yet: skipped, listed in the slice's report.
// Slice B6c: what roster.js builds when it loads, as data (contentlive.mjs: the live module's values after load) -> Core/Content/Roster/
// RosterCardsTables.g.cs: WARRIORS (each warrior() made from body.js PRESETS and named by unitNamed, then sorted by armourWeight and ratingOf,
// roster.js:435), TEST_WARRIORS, and CARDS (each faction's fighters, factions.js politySlots, in the look inLook and armythemes.js themedMan
// make where the faction gives one, :453). Content/Roster/Roster.cs reads them; its functions (cardsOf, cardByKey, ratingOf) are ported.

import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { generateModule } from '../gen-tables-lib.mjs';
import { CHECK } from '../genfile.mjs';
import { writeContentTables } from '../contentlive.mjs';
import { root } from '../golden/run.mjs';

await generateModule({
  generator: 'gen-roster.mjs',
  module: 'src/roster.js',
  moduleClass: 'RosterTables',
  namespace: 'Hacs.Content',
  usings: ['Hacs.Sim'],
  out: 'Content/Roster/RosterTables.g.cs',
  dataFile: null,
  summary: 'The tables of src/roster.js that are data (immutable after Load): UNIT_NAMES.',
  skip: ['WARRIORS', 'TEST_WARRIORS', 'PAIRING', 'STARS', 'CARDS'],
  maps: ['RosterTables.UNIT_NAMES'],
});

const roster = await import(pathToFileURL(join(root, 'src/roster.js')).href);
const cardsOk = writeContentTables({
  generator: 'gen-roster.mjs', module: 'src/roster.js', cls: 'RosterCardsTables', out: 'Content/Roster/RosterCardsTables.g.cs',
  summary: "What src/roster.js builds when it loads: WARRIORS (named, sorted), TEST_WARRIORS and CARDS (each faction's fighters, in its looks).",
  tables: { WARRIORS: roster.WARRIORS, TEST_WARRIORS: roster.TEST_WARRIORS, CARDS: roster.CARDS },
  skipped: { PAIRING: "the quick battle's numbers (pairedOpponent): nothing ported reads them", STARS: "the stars' bands (starsOf): nothing ported reads them" },
});
if (CHECK && !cardsOk) process.exitCode = 1;
