// The tables of src/loadout.js as typed C# (slice C6a): node unity/Tools~/gen-loadout.mjs [--check] -> Core/Gear/LoadoutTables.g.cs.
// The rules are gen-tables-lib.mjs's. Every table here is keyed by a weapon or a kit (loadout.js:205 KIT_RIDE[kind], :216 KIT_FIRST[kind]).

import { generateModule } from '../gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-loadout.mjs',
  module: 'src/loadout.js',
  moduleClass: 'LoadoutTables',
  namespace: 'Hacs.Sim',
  out: 'Gear/LoadoutTables.g.cs',
  dataFile: null,
  summary: 'The tables of src/loadout.js (immutable after Load), in the order the module declares them.',
  names: { 'LoadoutTables.KIT_ARMS.*': 'KitArms' },
  maps: ['LoadoutTables.CARRY', 'LoadoutTables.KIT_ARMS', 'LoadoutTables.KIT_FIRST', 'LoadoutTables.KIT_RIDE'],
});
