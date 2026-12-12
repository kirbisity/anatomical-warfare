// The player control's tables as typed C# (slice B1a): node unity/Tools~/gen-control.mjs [--check] -> Core/Game/Control/ControlTables.g.cs and
// RunSteerTables.g.cs. control.js (CONTROL, MOVE_KEYS, ATTACK_PAD, MOVE_NAMES, ACTIONS) and runsteer.js (RUN_STEER) are the player's side of the
// seam: the game's (Hacs.Game.Control, Core/Game/Control/), which may read the engine and which the engine never reads (EngineArchitectureTests rule 3).
// The rules are gen-tables-lib.mjs's (every value from the live module, never by hand; a rerun is byte-identical). CONTROL is tools/exportdata.js's
// (Sim/Data/control.json, checked against the live table); the others are written into the generated file.
// The dictionaries, each read by a key in a variable: MOVE_KEYS by the key held (control.js:180 `MOVE_KEYS[key]`), ATTACK_PAD.paths by a move's path
// (:538 `ATTACK_PAD.paths[spec.path]`), MOVE_NAMES by a move's key (:626), ACTIONS by an action's name (touch.js, fightui).

import { generateModule } from '../gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-control.mjs',
  module: 'src/control.js',
  moduleClass: 'ControlTables',
  namespace: 'Hacs.Game.Control',
  usings: ['Hacs.Sim'],
  out: 'Game/Control/ControlTables.g.cs',
  dataFile: 'control.json',
  summary: 'The tables of src/control.js (immutable after Load), in the order the module declares them.',
  maps: ['ControlTables.MOVE_KEYS', 'AttackPadTable.paths', 'ControlTables.MOVE_NAMES', 'ControlTables.ACTIONS'],
  names: { 'ControlTables.ACTIONS.*': 'ControlAction' },
  // (CONTROL.keys: `Keys` is TableRecord's own member; the Shift key's ramp.)
  renames: { 'ControlTable.keys': 'KeyRamp' },
});

// (Slice B1b: weaponarts.js ARTS, through weaponarts-tables.mjs, which stands each situational choice's code in as `zoned`. Its dictionaries:
// labels by an art's name (weaponarts.js:281 `ARTS.labels[name]`), choices by his family's art (:206 `ARTS.choices[own]`).)
await generateModule({
  generator: 'gen-control.mjs',
  module: 'unity/Tools~/weaponarts-tables.mjs',
  moduleClass: 'WeaponArtsTables',
  namespace: 'Hacs.Game.Control',
  usings: ['Hacs.Sim'],
  out: 'Game/Control/WeaponArtsTables.g.cs',
  dataFile: null,
  summary: 'The table of src/weaponarts.js (immutable after Load): ARTS, its situational choices\' code ported by hand (WeaponArtsFns).',
  maps: ['ArtsTable.labels', 'ArtsTable.choices'],
  names: { 'ArtsTable.choices.*[]': 'ArtChoice' },
});

await generateModule({
  generator: 'gen-control.mjs',
  module: 'src/runsteer.js',
  moduleClass: 'RunSteerTables',
  namespace: 'Hacs.Game.Control',
  usings: ['Hacs.Sim'],
  out: 'Game/Control/RunSteerTables.g.cs',
  dataFile: null,
  summary: 'The table of src/runsteer.js (immutable after Load).',
});
