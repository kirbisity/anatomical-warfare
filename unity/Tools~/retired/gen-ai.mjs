// The tables of the AI's machinery as typed C# (slice C8a): node unity/Tools~/gen-ai.mjs [--check] -> Core/AI/*Tables.g.cs, one file a module.
// The modules: ai.js (AI), command.js (COMMAND and the order lists), formation.js (DRILL, WINGS), finisher.js (FINISHER), fearmap.js (FEAR_MAP),
// finalcharge.js (FINAL_CHARGE), battlegeneral.js (BATTLE_GENERAL), parrykeen.js (PARRY_KEEN), movefit.js (MOVE_FIT), riding.js (RIDING),
// doctrine.js (DOCTRINE: the doctrines' figures, a mechanism's parameter table, ENGINE-ARCHITECTURE.md section 8).
// The rules are gen-tables-lib.mjs's (every value from the live module, never by hand; a rerun is byte-identical); here which objects are
// dictionaries and the names. The only dictionary: AI.press.plans, read by a strategy's key (ai.js:873-874 `pressed[key]`).
// Engine and content (unity/Docs~/lead, the engine-reuse rule): these are the machinery's tuning, as physics/config.js WORLD is; three of them
// name content and are listed for the engine director: FINAL_CHARGE.peoples names the people `japanese` (finalcharge.js:27), FINISHER.belt
// names the weapon `knife` (finisher.js:52), AI.brush.thrust the move `spearThrust` (ai.js:858). The game's tables the cluster holds are
// gen-lastgate.mjs's (a mode: Hacs.Game) and gen-matchups.mjs's (HACS's data: Hacs.Content).

import { generateModule } from '../gen-tables-lib.mjs';

const MODULES = [
  { module: 'ai', moduleClass: 'AiTables', maps: ['AiPress.plans'], names: { 'AiTable.cadence': 'AiCadenceTable', 'AiTable.breather': 'AiBreatherTable' }, renames: { 'AiStopThrust.read': 'ReadShare' } },
  { module: 'command', moduleClass: 'CommandTables' },
  { module: 'formation', moduleClass: 'FormationTables' },
  // A5a-null: FINISHER.profile is the very object a punch holds (finisher.js:759 `punch.finisher = ... : FINISHER.profile`), so it is read into the
  // census class of that place (engine-review RULING-6, as gen-moves' and gen-config's KINDS), and the Tables hold it (Tables.Finisher).
  { module: 'finisher', moduleClass: 'FinisherTables', kinds: { 'FinisherTable.profile': { cls: 'PunchFinisher', file: 'Engine/Fighter.Fields.g.cs', why: 'finisher.js:759 punch.finisher = FINISHER.profile itself' } } },
  { module: 'fearmap', moduleClass: 'FearMapTables' },
  { module: 'finalcharge', moduleClass: 'FinalChargeTables', maps: ['FinalChargeTable.peoples'] },
  { module: 'battlegeneral', moduleClass: 'BattleGeneralTables' },
  { module: 'parrykeen', moduleClass: 'ParryKeenTables' },
  { module: 'movefit', moduleClass: 'MoveFitTables' },
  { module: 'riding', moduleClass: 'RidingTables' },
  { module: 'doctrine', moduleClass: 'DoctrineTables' },
];

for (const { module, moduleClass, maps = [], names = {}, renames = {}, kinds } of MODULES) {
  await generateModule({
    generator: 'gen-ai.mjs',
    module: `src/${module}.js`,
    moduleClass,
    namespace: 'Hacs.Sim.AI',
    out: `AI/${moduleClass}.g.cs`,
    dataFile: null,
    summary: `The tables of src/${module}.js (immutable after Load), in the order the module declares them.`,
    names,
    maps,
    renames,
    kinds,
  });
}
