// The Last Stand Squad's tables as typed C# (slice C8a): node unity/Tools~/gen-lastgate.mjs [--check] -> Core/Game/LastGate/LastGateTables.g.cs.
// lastgate.js is a mode (sim.js:35 imports its step; ai.js does not import it): the game's, Hacs.Game (ENGINE-ARCHITECTURE.md section 8). Its tables
// (LAST_GATE, the levels LAST_GATE_MODES and their keys, LAST_GATE_BOARD) come through lastgate-tables.mjs, which drops only the levels' input
// builders (functions: code, C9a's cast) and throws on anything else. The rules are gen-tables-lib.mjs's (every value from the live module; a
// rerun is byte-identical).

import { generateModule } from './gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-lastgate.mjs',
  module: 'unity/Tools~/lastgate-tables.mjs',
  moduleClass: 'LastGateTables',
  namespace: 'Hacs.Game',
  usings: ['Hacs.Sim'],
  out: 'Game/LastGate/LastGateTables.g.cs',
  dataFile: null,
  summary: 'The tables of src/lastgate.js (immutable after Load), in the order the module declares them.',
  // LAST_GATE_HEROES and LAST_GATE_HERO_KEYS are the modes and their keys (one object each): LastGateTables.Heroes.cs hands those out.
  skip: ['LAST_GATE_HEROES', 'LAST_GATE_HERO_KEYS'],
  // A level by its key (lgMode: LAST_GATE_MODES[key]); a people's look by the input key it sets (lastgate.js:296 Object.entries(people.look)).
  maps: ['LastGateTables.LAST_GATE_MODES', 'LastGatePeople.look'],
  names: {
    'LastGateTables.LAST_GATE_MODES.*': 'LastGateMode',
    'LastGateMode.people': 'LastGatePeople',
    'LastGateMode.strength': 'LastGateWords',
    'LastGateMode.blurb': 'LastGateWords',
    'LastGateMode.ladder': 'LastGateModeLadder',
    'LastGateMode.stream': 'LastGateModeStream',
  },
});
