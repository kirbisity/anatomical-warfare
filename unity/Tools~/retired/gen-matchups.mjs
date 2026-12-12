// matchups.js MATCHUPS as typed C# (slice C8a): node unity/Tools~/gen-matchups.mjs [--check] -> Core/Content/MatchupsTables.g.cs.
// The menu's words on each warrior (made by tools/matchups.js from ratings.js): HACS's data, Hacs.Content (ENGINE-ARCHITECTURE.md section 8).
// The rules are gen-tables-lib.mjs's (every value from the live module; a rerun is byte-identical).

import { generateModule } from '../gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-matchups.mjs',
  module: 'src/matchups.js',
  moduleClass: 'MatchupsTables',
  namespace: 'Hacs.Content',
  usings: ['Hacs.Sim'],
  out: 'Content/MatchupsTables.g.cs',
  dataFile: null,
  summary: 'The tables of src/matchups.js (immutable after Load), in the order the module declares them.',
  maps: ['MatchupsTables.MATCHUPS'],
  names: { 'MatchupsTables.MATCHUPS.*': 'Matchup' },
});
