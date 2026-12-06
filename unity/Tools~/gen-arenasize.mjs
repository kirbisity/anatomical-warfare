// The tables of src/props/arenasize.js as typed C# (slice C9a): node unity/Tools~/gen-arenasize.mjs [--check] -> Core/Content/Places/ArenaSizeTables.g.cs.
// The rules are gen-tables-lib.mjs's; the values are read from Sim/Data/props-arenasize.json (checked equal to the live module). A place's
// floor (PLACE_ARENAS[place], sim.js:78 createSim) is HACS's content (ENGINE-ARCHITECTURE.md section 1: the places are a game's): one record
// class, PlaceArena, which SUBWAY_ARENA is too (PLACE_ARENAS.subway is that object). Content/Places/PlaceArenas.cs hands a place's floor to the
// engine as its own Arena.

import { generateModule } from './gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-arenasize.mjs',
  module: 'src/props/arenasize.js',
  moduleClass: 'ArenaSizeTables',
  namespace: 'Hacs.Content',
  usings: ['Hacs.Sim'],
  out: 'Content/Places/ArenaSizeTables.g.cs',
  dataFile: 'props-arenasize.json',
  summary: 'The tables of src/props/arenasize.js (immutable after Load), in the order the module declares them.',
  names: {
    'ArenaSizeTables.COLOSSEUM': 'ColosseumSize',
    'ArenaSizeTables.SUBWAY_ARENA': 'PlaceArena',
    'ArenaSizeTables.PLACE_ARENAS.*': 'PlaceArena',
    'PlaceArena.drop': 'PlaceDrop',
  },
  maps: ['ArenaSizeTables.PLACE_ARENAS'],
});
