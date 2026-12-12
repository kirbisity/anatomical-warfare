// Level Mode's constant tables (slice B3-T): node unity/Tools~/gen-levelmode.mjs [--check] -> Core/Content/Levels/LevelModeTables.g.cs, from
// the live modules through unity/Tools~/levelmode-tables.mjs (LEVEL_CONFIG, CUTSCENE, ENDING_WAIT, TWIST, WATER, BATTLE_WATER, STENCH, SEAL),
// with gen-tables-lib.mjs: a record class per shape, the values the modules' own as JSON in the generated file. `--check` writes nothing and
// exits 1 if the file differs; a rerun is byte-identical.

import { generateModule } from './gen-tables-lib.mjs';

await generateModule({
  generator: 'gen-levelmode.mjs',
  module: 'unity/Tools~/levelmode-tables.mjs',
  moduleClass: 'LevelModeTables',
  namespace: 'Hacs.Content',
  usings: ['Hacs.Sim'],
  out: 'Content/Levels/LevelModeTables.g.cs',
  dataFile: null,
  summary: "Level Mode's constant tables (config.js, cutscene.js, ending.js, water.js, stage.js: levelmode-tables.mjs), immutable after Load.",
  // Dictionaries, read by a key in a variable or spread whole: water.js:211 `WATER.viscosity[water.murk]` (murk -> viscosity); items.js:210
  // `LEVEL_CONFIG.cap[item.kind]` and level.js:61 `{ ...LEVEL_CONFIG.start, ...stage.start.items }` (an item's kind -> a count).
  maps: ['WaterTable.viscosity', 'LevelConfigTable.cap', 'LevelConfigTable.start'],
  // water.js:49 BATTLE_WATER is `{ ...WATER, ... }`: WATER's keys, one class.
  names: { 'LevelModeTables.BATTLE_WATER': 'WaterTable' },
});
