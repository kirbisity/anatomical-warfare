// The tables of src/roster.js that C9a ports, as typed C# (slice C9a): node unity/Tools~/gen-roster.mjs [--check] -> Core/Content/Roster/RosterTables.g.cs.
// The rules are gen-tables-lib.mjs's. UNIT_NAMES (a unit's name by its roster key, roster.js:48) is a plain table and comes whole. The others
// are not tables to read but what the roster's builders make (WARRIORS: warrior() and unitNamed over body.js PRESETS, ported in
// Content/Roster/Roster.cs; CARDS: factions.js's slots; TEST_WARRIORS: the flame test's units), or the matchmaking's numbers (PAIRING, STARS),
// which no ported code reads yet: skipped, listed in the slice's report.

import { generateModule } from './gen-tables-lib.mjs';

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
