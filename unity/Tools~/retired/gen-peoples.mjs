// The tables of src/peoples.js as typed C# (slice C4c): node unity/Tools~/gen-peoples.mjs [--check] -> Core/Peoples/PeoplesTables.g.cs.
// The rules are gen-tables-lib.mjs's; here which objects are dictionaries (PEOPLES by a people's key, a people's ranks by a rank's) and
// that a rank and a `mix` kind (a difference from its rank, with the same keys) are one record class.

import { generateModule } from '../gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-peoples.mjs',
  module: 'src/peoples.js',
  moduleClass: 'PeoplesTables',
  namespace: 'Hacs.Sim',
  out: 'Peoples/PeoplesTables.g.cs',
  dataFile: null,
  summary: 'The tables of src/peoples.js (immutable after Load), in the order the module declares them.',
  names: {
    'PeoplesTables.PEOPLES.*': 'PeopleSpec',
    'PeopleSpec.ranks.*': 'PeopleRank',
    'PeopleRank.mix[][]': 'PeopleRank',
  },
  maps: ['PeoplesTables.PEOPLES', 'PeopleSpec.ranks'],
});
