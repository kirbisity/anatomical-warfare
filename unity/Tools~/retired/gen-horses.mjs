// The tables of src/horses.js as typed C# (slice C4d): node unity/Tools~/gen-horses.mjs [--check] -> Core/Horses/HorsesTables.g.cs.
// HORSES, HORSE_LOAD and BARDING are the tables tools/exportdata.js exports (Sim/Data/horses.json, which the lib checks equal to the live module).
// The rules are gen-tables-lib.mjs's; here which objects are dictionaries (HORSES by a breed's key, BARDING by a barding's, a barding's `parts` by a
// part's) and the names. BARDING's part objects are shared in the source (PLATE_BARD, CRINET, NONE... each in several places): every place of a part
// is one class, BardingPart, so the lib's identity links keep it (bardingAt returns NONE, which is the table's own object).
// BARDING.robotShell is robotdogs.js's ROBOT_SHELL in JS (one object in two modules); here it is a BardingKit of its own, equal in every value
// (see PARITY: the identity across the two modules is not kept, nothing in src compares it).

import { generateModule } from '../gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-horses.mjs',
  module: 'src/horses.js',
  moduleClass: 'HorsesTables',
  namespace: 'Hacs.Sim',
  out: 'Horses/HorsesTables.g.cs',
  dataFile: 'horses.json',
  summary: 'The tables of src/horses.js (immutable after Load), in the order the module declares them.',
  names: {
    'HorsesTables.HORSES.*': 'HorseBreed',
    'HorsesTables.HORSE_LOAD': 'HorseLoad',
    'HorsesTables.BARDING.*': 'BardingKit',
    'BardingKit.parts.*': 'BardingPart',
  },
  maps: ['HorsesTables.HORSES', 'HorsesTables.BARDING', 'BardingKit.parts'],
});
