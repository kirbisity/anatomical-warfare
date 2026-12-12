// Generates the field slice's tables (C7.5d's modules: fieldworks.js, ladders.js, groundplan.js, stepover.js, walkfield.js, brush.js, and the
// part of levelmode/config.js LEVEL_CONFIG.wade that wadeDrag reads) (slice GT2, after GT's gen-fireguns.mjs):
//   node unity/Tools~/gen-fieldtables.mjs [--check] [--root <dir>]
// -> unity/Assets/Hacs/Sim/Core/Physics/FieldTables.g.cs
// Read from the live modules (a private constant compiled alone from its module's text: srctables.mjs moduleConst) and written with the
// names, field order and modifiers the hand-typed classes had: a nested key's leaves flattened into one name, a nested object a nested class
// where the hand-typed one had it (FIELDWORKS.stake -> FieldWorksSpec.Stakes), an int where it had an int (a count), an array of rows as a
// lookup by index (`HorseBodyAhead(k)`) with its length (`HorseBodyCount`). A row past the end throws, as the source's destructuring of
// undefined does. WALKFIELD.endOff is FIELDWORKS.wall.root in the source (walkfield.js), so it is written as FieldWorksSpec.Walls.Root: one
// number, read from one place. GROUND_PLAN.man.room is WORLD.terrain.bodyRadius (groundplan.js), which GroundPlanFns reads from the Config:
// checked to be that number, not written. Tests/HandTypedGoldenTests walks every leaf by bits against Tools~/golden/handtyped.mjs.

import { Source, constFields, emit, header, indexSwitch, int, lineOf, loadSrc, moduleConst, num, srcText, writer } from '../srctables.mjs';

const GEN = 'gen-fieldtables.mjs';
const { FIELDWORKS } = await loadSrc('src/physics/fieldworks.js');
const { LADDERS } = await loadSrc('src/physics/ladders.js');
const { GROUND_PLAN } = await loadSrc('src/physics/groundplan.js');
const { STEPOVER } = await loadSrc('src/physics/stepover.js');
const { WALKFIELD } = await loadSrc('src/physics/walkfield.js');
const { BRUSH } = await loadSrc('src/physics/brush.js');
const { LEVEL_CONFIG } = await loadSrc('src/levelmode/config.js');
const { WORLD } = await loadSrc('src/physics/config.js');

const w = writer();
const field = (indent, mod) => (f) => w(`${indent}${mod} ${f.type} ${f.name} = ${f.literal};`);
const TYPE_ERROR = (what) => `throw new System.InvalidOperationException("${what} is undefined (TypeError in JS)");`;

/**
 * A static class of constants: each key under `base` in order, a leaf (or a nested object's leaves, flattened) a constant, a key `nested`
 * names a nested class (in its place), a key in `except` left out.
 */
function constClass(src, indent, name, base, { doc, mod = 'public const', nested = {}, except = [], ints = [] } = {}) {
  if (doc) w(`${indent}/// <summary>${doc}</summary>`);
  w(`${indent}public static class ${name}`);
  w(`${indent}{`);
  const inner = `${indent}    `;
  for (const key of src.keys(base)) {
    const path = base ? `${base}.${key}` : key;
    if (nested[key]) {
      w('');
      constClass(src, inner, nested[key].name, path, nested[key]);
      w('');
    } else if (!except.includes(key)) {
      for (const f of constFields(src, path, { from: base, ints })) field(inner, mod)(f);
    }
  }
  w(`${indent}}`);
}

// ---- FIELDWORKS (fieldworks.js) and LEVEL_CONFIG.wade (levelmode/config.js) ----------------------------------------------------------------

w(header(GEN, 'src/physics/fieldworks.js (FIELDWORKS), ladders.js (LADDERS), groundplan.js (GROUND_PLAN, PLAN_*), stepover.js (STEPOVER), walkfield.js (WALKFIELD, WALK_*), brush.js (BRUSH), levelmode/config.js (LEVEL_CONFIG.wade)'));
w('namespace Hacs.Sim.Physics');
w('{');

const fieldworks = new Source('FIELDWORKS', FIELDWORKS);
/** A static class's constants written one per leaf, flattened under `base`. */
function simple(src, indent, name, base, opts = {}) {
  w(`${indent}/// <summary>${opts.doc ?? `${src.label}${base ? `.${base}` : ''}.`}</summary>`);
  w(`${indent}public static class ${name}`);
  w(`${indent}{`);
  for (const f of constFields(src, base, opts)) field(`${indent}    `, opts.mod ?? 'public const')(f);
  if (opts.tail) opts.tail(`${indent}    `);
  w(`${indent}}`);
}

w(`    /// <summary>FIELDWORKS (fieldworks.js:${lineOf('src/physics/fieldworks.js', 'export const FIELDWORKS = {')}): the works' physical numbers.</summary>`);
w('    public static class FieldWorksSpec');
w('    {');
const worksClasses = { stake: 'Stakes', wall: 'Walls', horse: 'Horses', climb: 'Climb', face: 'Face', mud: 'Mud', smother: 'Smother' };
fieldworks.keys('').forEach((key, i) => {
  if (!worksClasses[key]) throw new Error(`FIELDWORKS.${key}: no class named for it`);
  if (i > 0) w('');
  simple(fieldworks, '        ', worksClasses[key], key);
});
w('    }');
fieldworks.done();
w('');

const wade = new Source('LEVEL_CONFIG.wade', LEVEL_CONFIG.wade);
const wadeLine = lineOf('src/levelmode/config.js', '  wade: {');
w('    public static partial class FieldWorks');
w('    {');
w(`        // LEVEL_CONFIG.wade (levelmode/config.js:${wadeLine}), the part wadeDrag reads (\`sole\`, \`tire\` and \`mire\` are levelmode/level.js wadeGear's, not ported).`);
for (const f of constFields(wade, '', { except: ['sole', 'table', 'tire', 'mire'] })) w(`        private const ${f.type} Wade${f.name} = ${f.literal};`);
const rows = wade.keys('table');
w(`        private const int WadeRows = ${int(rows.length)};`);
w('');
w('        /// <summary>LEVEL_CONFIG.wade.table[k][0]: the depth (m, reference man) of row `k`; past the last row the source\'s destructuring throws.</summary>');
w('        private static double WadeDepth(int k)');
w('        {');
indexSwitch(w, '            ', 'k', rows.map((k) => wade.num(`table[${k}][0]`)), TYPE_ERROR('LEVEL_CONFIG.wade.table[k]'));
w('        }');
w('');
w('        /// <summary>LEVEL_CONFIG.wade.table[k][1]: the footwork share at row `k`\'s depth.</summary>');
w('        private static double WadeShare(int k)');
w('        {');
indexSwitch(w, '            ', 'k', rows.map((k) => {
  if (wade.keys(`table[${k}]`).length !== 2) throw new Error(`LEVEL_CONFIG.wade.table[${k}]: not a [depth, share] pair`);
  return wade.num(`table[${k}][1]`);
}), TYPE_ERROR('LEVEL_CONFIG.wade.table[k]'));
w('        }');
w('    }');
wade.done({ sole: 'level.js wadeGear', tire: 'level.js wadeGear', mire: 'level.js wadeGear' });
w('');

// ---- LADDERS (ladders.js) -----------------------------------------------------------------------------------------------------------------

const ladders = new Source('LADDERS', LADDERS);
w(`    /// <summary>LADDERS (ladders.js:${lineOf('src/physics/ladders.js', 'export const LADDERS = {')}).</summary>`);
w('    public static class LaddersSpec');
w('    {');
for (const f of constFields(ladders, '', { except: ['climb', 'queue'], ints: ['lanes', 'pushers', 'raisers'] })) field('        ', 'public const')(f);
w('');
simple(ladders, '        ', 'Climb', 'climb');
w('');
simple(ladders, '        ', 'Queue', 'queue');
w('    }');
ladders.done();
w('');

// ---- GROUND_PLAN, PLAN_SHUT, PLAN_MAN, PLAN_HORSE, PLAN_STEPS (groundplan.js) --------------------------------------------------------------

const plan = new Source('GROUND_PLAN', GROUND_PLAN);
if (!Object.is(GROUND_PLAN.man.room, WORLD.terrain.bodyRadius) || !/\n {2}man: \{ room: WORLD\.terrain\.bodyRadius \},\n/.test(srcText('src/physics/groundplan.js'))) {
  throw new Error('GROUND_PLAN.man.room is no longer WORLD.terrain.bodyRadius: GroundPlanFns reads the Config\'s');
}
w(`    /// <summary>GROUND_PLAN (groundplan.js:${lineOf('src/physics/groundplan.js', 'export const GROUND_PLAN = {')}).</summary>`);
w('    public static class GroundPlanSpec');
w('    {');
for (const key of plan.keys('')) {
  if (key === 'man') {
    w('        // `man.room` is WORLD.terrain.bodyRadius (config): GroundPlanFns reads it there.');
  } else if (key === 'horse') {
    w('');
    simple(plan, '        ', 'Horses', 'horse');
    w('');
  } else if (key === 'steer') {
    w('');
    simple(plan, '        ', 'Steer', 'steer');
  } else if (key === 'horseBody') {
    const bodies = plan.keys('horseBody');
    w('');
    w(`        /// <summary>\`horseBody\`'s length: its rounds, [ahead, radius] each.</summary>`);
    w(`        public const int HorseBodyCount = ${int(bodies.length)};`);
    w('');
    w('        /// <summary>`horseBody[k][0]`: ahead of its middle, a share of its withers\' height (past the end the source\'s destructuring throws).</summary>');
    w('        public static double HorseBodyAhead(int k)');
    w('        {');
    indexSwitch(w, '            ', 'k', bodies.map((k) => {
      if (plan.keys(`horseBody[${k}]`).length !== 2) throw new Error(`GROUND_PLAN.horseBody[${k}]: not an [ahead, radius] pair`);
      return plan.num(`horseBody[${k}][0]`);
    }), TYPE_ERROR('GROUND_PLAN.horseBody[k]'));
    w('        }');
    w('');
    w('        /// <summary>`horseBody[k][1]`: the round\'s radius, a share of its withers\' height.</summary>');
    w('        public static double HorseBodyRadius(int k)');
    w('        {');
    indexSwitch(w, '            ', 'k', bodies.map((k) => plan.num(`horseBody[${k}][1]`)), TYPE_ERROR('GROUND_PLAN.horseBody[k]'));
    w('        }');
    w('');
  } else {
    for (const f of constFields(plan, key, { ints: ['goals'] })) field('        ', 'public const')(f);
  }
}
w('    }');
plan.done({ 'man.room': 'WORLD.terrain.bodyRadius, read from the Config' });
w('');

const planLine = (name) => lineOf('src/physics/groundplan.js', `const ${name} = `);
const planConsts = new Source('PLAN_*', {
  PLAN_SHUT: moduleConst('src/physics/groundplan.js', 'PLAN_SHUT').value,
  PLAN_MAN: moduleConst('src/physics/groundplan.js', 'PLAN_MAN').value,
  PLAN_HORSE: moduleConst('src/physics/groundplan.js', 'PLAN_HORSE').value,
  PLAN_STEPS: moduleConst('src/physics/groundplan.js', 'PLAN_STEPS').value,
});
w('    public static partial class GroundPlanFns');
w('    {');
w(`        // groundplan.js:${planLine('PLAN_SHUT')}-${planLine('PLAN_HORSE')} PLAN_SHUT, PLAN_MAN, PLAN_HORSE: a cell's bits.`);
w(`        public const int PlanShut = ${planConsts.int('PLAN_SHUT')};`);
w(`        public const int PlanMan = ${planConsts.int('PLAN_MAN')};`);
w(`        public const int PlanHorse = ${planConsts.int('PLAN_HORSE')};`);
w('');
const steps = planConsts.keys('PLAN_STEPS');
w(`        // PLAN_STEPS (:${planLine('PLAN_STEPS')}): the ways out of a cell (di, dj) and their lengths in cells; past the end the source's destructuring throws.`);
w(`        private const int PlanStepCount = ${int(steps.length)};`);
w('');
const stepColumn = (name, type, column, literal) => {
  w(`        private static ${type} ${name}(int s)`);
  w('        {');
  indexSwitch(w, '            ', 's', steps.map((s) => {
    if (planConsts.keys(`PLAN_STEPS[${s}]`).length !== 3) throw new Error(`PLAN_STEPS[${s}]: not a [di, dj, length] triple`);
    return literal(planConsts.get(`PLAN_STEPS[${s}][${column}]`));
  }), TYPE_ERROR('PLAN_STEPS[s]'));
  w('        }');
};
stepColumn('PlanStepDi', 'int', 0, int);
w('');
stepColumn('PlanStepDj', 'int', 1, int);
w('');
stepColumn('PlanStepLength', 'double', 2, num);
w('    }');
planConsts.done();
w('');

// ---- STEPOVER (stepover.js) ---------------------------------------------------------------------------------------------------------------

const stepover = new Source('STEPOVER', STEPOVER);
constClass(stepover, '    ', 'StepOverSpec', '', {
  doc: `stepover.js:${lineOf('src/physics/stepover.js', 'export const STEPOVER = {')} STEPOVER (every figure as the source has it; see the source for its grounds).`,
  nested: {
    leap: { name: 'Leap' },
    attention: { name: 'Attention' },
    horse: { name: 'Horses', doc: 'STEPOVER.horse: read by physics/mounted.js hoofClear (C7.5b).' },
  },
});
stepover.done();
w('');

// ---- WALKFIELD, WALK_NEAR, WALK_STEPS (walkfield.js) ---------------------------------------------------------------------------------------

const walkfield = new Source('WALKFIELD', WALKFIELD);
if (!Object.is(WALKFIELD.endOff, FIELDWORKS.wall.root) || !/\n {2}endOff: FIELDWORKS\.wall\.root,\n/.test(srcText('src/physics/walkfield.js'))) {
  throw new Error('WALKFIELD.endOff is no longer FIELDWORKS.wall.root: write it as its own number');
}
w(`    /// <summary>WALKFIELD (walkfield.js:${lineOf('src/physics/walkfield.js', 'export const WALKFIELD = {')}).</summary>`);
w('    public static class WalkFieldSpec');
w('    {');
for (const key of walkfield.keys('')) {
  if (key === 'endOff') {
    walkfield.get('endOff');
    w('        /// <summary>FIELDWORKS.wall.root, as the source has it.</summary>');
    w('        public const double EndOff = FieldWorksSpec.Walls.Root;');
  } else for (const f of constFields(walkfield, key)) field('        ', 'public const')(f);
}
w('    }');
walkfield.done();
w('');

const walk = new Source('WALK_*', {
  WALK_NEAR: moduleConst('src/physics/walkfield.js', 'WALK_NEAR').value,
  WALK_STEPS: moduleConst('src/physics/walkfield.js', 'WALK_STEPS').value,
});
const walkLine = (name) => lineOf('src/physics/walkfield.js', `const ${name} = `);
const walkSteps = walk.keys('WALK_STEPS');
w('    public static partial class WalkFieldFns');
w('    {');
w(`        /// <summary>WALK_NEAR (walkfield.js:${walkLine('WALK_NEAR')}).</summary>`);
w(`        private const int WalkNear = ${walk.int('WALK_NEAR')};`);
w('');
w(`        // WALK_STEPS (:${walkLine('WALK_STEPS')}): the ways out of a cell (di, dj); past the end the source's destructuring throws.`);
w(`        private const int WalkStepCount = ${int(walkSteps.length)};`);
w('');
for (const [name, column] of [['WalkStepDi', 0], ['WalkStepDj', 1]]) {
  if (column > 0) w('');
  w(`        private static int ${name}(int k)`);
  w('        {');
  indexSwitch(w, '            ', 'k', walkSteps.map((k) => {
    if (walk.keys(`WALK_STEPS[${k}]`).length !== 2) throw new Error(`WALK_STEPS[${k}]: not a [di, dj] pair`);
    return walk.int(`WALK_STEPS[${k}][${column}]`);
  }), TYPE_ERROR('WALK_STEPS[k]'));
  w('        }');
}
w('    }');
walk.done();
w('');

// ---- BRUSH (brush.js) ---------------------------------------------------------------------------------------------------------------------

const brush = new Source('BRUSH', BRUSH);
simple(brush, '    ', 'BrushSpec', '', { doc: `brush.js:${lineOf('src/physics/brush.js', 'export const BRUSH = {')} BRUSH (every figure as the source has it; see the source for its grounds).` });
brush.done();
w('}');

if (!emit(GEN, 'Physics/FieldTables.g.cs', w.lines)) process.exit(1);
