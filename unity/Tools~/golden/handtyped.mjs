// Golden data for the tables the C# core once held hand-typed and GT2 and GT3 generate (gen-downup.mjs, gen-fieldtables.mjs, gen-bodyconsts.mjs,
// gen-intenttables.mjs, gen-physicsconsts.mjs, gen-handlingtables.mjs): node unity/Tools~/golden/handtyped.mjs -> unity/Assets/Hacs/Sim/Tests/Golden/handtyped.json
// Each table walked leaf by leaf in Object.keys order: [path, value], a number f64, a string or boolean itself (an array's element is a leaf
// `path[i]`). A module's private constant is compiled alone from the module's own text (srctables.mjs moduleConst). `absent`: what the source
// reads for a key or an index its table lacks, each by the source's own expression: {"u":0} undefined, {"throws":"TypeError"} a throw.
// Tests/HandTypedGoldenTests claims every leaf with one C# member (by bits) and proves each lookup's absent case.
// --check: builds the golden again in memory and compares it byte for byte with the committed file, writing nothing (run.mjs writeGolden).

import { f64, load, writeGolden } from './run.mjs';
import { moduleConst } from '../srctables.mjs';

if (process.version !== 'v22.23.5') throw new Error(`handtyped golden must be generated on Node v22.23.5 (the pinned baseline), not ${process.version}`);

const { AFFLICT } = await load('src/physics/afflictions.js');
const { QUADRUPED } = await load('src/physics/quadruped.js');

const out = {};

function walk(list, value, path) {
  if (typeof value === 'number') list.push([path, f64(value)]);
  else if (typeof value === 'string' || typeof value === 'boolean') list.push([path, value]);
  else if (Array.isArray(value)) value.forEach((item, i) => walk(list, item, `${path}[${i}]`));
  else if (value !== null && typeof value === 'object') for (const key of Object.keys(value)) walk(list, value[key], `${path}.${key}`);
  else throw new Error(`${path}: ${value} is not table data`);
}

function table(name, value) {
  const list = [];
  walk(list, value, name);
  out[name] = list;
}

const absent = [];
const enc = (v) => (v === undefined ? { u: 0 } : typeof v === 'number' ? f64(v) : v);
/** What `read()` gives for a key (or index) the table at `path` lacks: its value, or that it throws. */
function absentCase(path, key, read) {
  let result;
  try {
    result = enc(read());
  } catch (error) {
    result = { throws: error.constructor.name };
  }
  absent.push([path, key, result]);
}

// ---- afflictions.js, quadruped.js (gen-downup.mjs) ------------------------------------------------------------------------------------------
table('AFFLICT', AFFLICT);
absentCase('AFFLICT.cold.dress', 'plate', () => AFFLICT.cold.dress.plate);
absentCase('AFFLICT.cold.ground.kinds', 'sand', () => AFFLICT.cold.ground.kinds.sand);
absentCase('AFFLICT.cold.ground.surfaces', 'snow', () => AFFLICT.cold.ground.surfaces.snow);
table('QUADRUPED', QUADRUPED);

// ---- fieldworks.js, levelmode/config.js wade, ladders.js, groundplan.js, stepover.js, walkfield.js, brush.js (gen-fieldtables.mjs) ----------
const { FIELDWORKS } = await load('src/physics/fieldworks.js');
const { LEVEL_CONFIG } = await load('src/levelmode/config.js');
const { LADDERS } = await load('src/physics/ladders.js');
const { GROUND_PLAN } = await load('src/physics/groundplan.js');
const { STEPOVER } = await load('src/physics/stepover.js');
const { WALKFIELD } = await load('src/physics/walkfield.js');
const { BRUSH } = await load('src/physics/brush.js');
table('FIELDWORKS', FIELDWORKS);
table('LEVEL_CONFIG.wade', LEVEL_CONFIG.wade);
// (wadeDrag, levelmode/water.js: `const [d0, s0] = table[k - 1]; const [d1, s1] = table[k];`.)
absentCase('LEVEL_CONFIG.wade.table', String(LEVEL_CONFIG.wade.table.length), () => {
  const [d1] = LEVEL_CONFIG.wade.table[LEVEL_CONFIG.wade.table.length];
  return d1;
});
table('LADDERS', LADDERS);
table('GROUND_PLAN', GROUND_PLAN);
// (horseBodyOffWalls, fieldworks.js: `const [ahead, share] = GROUND_PLAN.horseBody[k];`.)
absentCase('GROUND_PLAN.horseBody', String(GROUND_PLAN.horseBody.length), () => {
  const [ahead] = GROUND_PLAN.horseBody[GROUND_PLAN.horseBody.length];
  return ahead;
});
for (const name of ['PLAN_SHUT', 'PLAN_MAN', 'PLAN_HORSE', 'PLAN_STEPS']) table(name, moduleConst('src/physics/groundplan.js', name).value);
const PLAN_STEPS = moduleConst('src/physics/groundplan.js', 'PLAN_STEPS').value;
// (planWalkField, groundplan.js: `const step = PLAN_STEPS[s]; ... step[0]`.)
absentCase('PLAN_STEPS', String(PLAN_STEPS.length), () => PLAN_STEPS[PLAN_STEPS.length][0]);
table('STEPOVER', STEPOVER);
table('WALKFIELD', WALKFIELD);
for (const name of ['WALK_NEAR', 'WALK_STEPS']) table(name, moduleConst('src/physics/walkfield.js', name).value);
const WALK_STEPS = moduleConst('src/physics/walkfield.js', 'WALK_STEPS').value;
// (walkfield.js: `const [di, dj] = WALK_STEPS[k];`.)
absentCase('WALK_STEPS', String(WALK_STEPS.length), () => {
  const [di] = WALK_STEPS[WALK_STEPS.length];
  return di;
});
table('BRUSH', BRUSH);

// ---- body.js, joints.js private constants (gen-bodyconsts.mjs) -------------------------------------------------------------------------------
for (const name of ['SHARE', 'DENSITY', 'LENGTH', 'NECK_RISE', 'RIG_STATURE']) table(name, moduleConst('src/body.js', name).value);
const SHARE = moduleConst('src/body.js', 'SHARE').value;
// (buildBody: `SHARE.muscle[kind]`, a segment kind the row lacks.)
for (const tissue of Object.keys(SHARE)) absentCase(`SHARE.${tissue}`, 'hand', () => SHARE[tissue].hand);
const LIMB_BIND = moduleConst('src/joints.js', 'LIMB_BIND').value;
table('LIMB_BIND', LIMB_BIND);
absentCase('LIMB_BIND', 'neck', () => LIMB_BIND.neck);

// ---- display.js, life.js, arts.js, setpoint.js (gen-intenttables.mjs) --------------------------------------------------------------------
const { DISPLAY } = await load('src/physics/display.js');
const { LIFE } = await load('src/life.js');
const { ART_MECHANICS } = await load('src/physics/arts.js');
table('DISPLAY', DISPLAY);
table('LIFE', LIFE);
// (life.js wave: `LIFE.periods[index]`.)
absentCase('LIFE.periods', String(LIFE.periods.length), () => LIFE.periods[LIFE.periods.length]);
table('ART_MECHANICS', ART_MECHANICS);
table('BRACE_SWING', moduleConst('src/physics/setpoint.js', 'BRACE_SWING').value);

// ---- single module constants (gen-physicsconsts.mjs) ---------------------------------------------------------------------------------------
const singles = [
  ['src/physics.js', 'REACH_MARGIN'], ['src/physics.js', 'UNDER_LEG_EASE'], ['src/physics/diveroll.js', 'ROLL_G'], ['src/physics/diveroll.js', 'ROLL_TURN'],
  ['src/physics/gait.js', 'REFERENCE_LEG'], ['src/physics/gaps.js', 'GAP_DEGREES'], ['src/physics/jump.js', 'G'], ['src/physics/mounted.js', 'SET_POINT_AGAIN'],
  ['src/physics/mounted.js', 'GROUND_MASS'], ['src/physics.js', 'HELMET_PROP_RADIUS'], ['src/physics.js', 'PEN_LOOK'], ['src/physics.js', 'PEN_BACK'],
  ['src/physics/terrain.js', 'LOW_WALL'], ['src/physics.js', 'CLATTER_FROM'], ['src/handling.js', 'STANDARD_GRAVITY'], ['src/outfits.js', 'HEEL_SOLE_BELOW_ANKLE'],
  ['src/outfits.js', 'FOOT_PER_METRE'], ['src/outfits.js', 'HELM_SLOT_MIN_KG'], ['src/outfits.js', 'HELM_SLOT_BODY_KG'], ['src/weapons.js', 'SHAFT_FLEX'],
];
for (const [module, name] of singles) table(name, moduleConst(module, name).value);
table('HILT', (await load('src/physics/hilt.js')).HILT);
table('HORSE_HEALTH', (await load('src/physics/mounted.js')).HORSE_HEALTH);
table('POLE_GRIP', (await load('src/physics/polegrip.js')).POLE_GRIP);

// ---- handling.js, stancefit.js, crowdgrid.js (gen-handlingtables.mjs) ---------------------------------------------------------------------
table('HANDLING', (await load('src/handling.js')).HANDLING);
table('STANCE_FIT', (await load('src/stancefit.js')).STANCE_FIT);
table('CROWD_GRID', (await load('src/crowdgrid.js')).CROWD_GRID);

// ---- body.js ASSISTED (gen-bodyconsts.mjs): a list of particle names by part ----------------------------------------------------------------
table('ASSISTED', moduleConst('src/body.js', 'ASSISTED').value);

// ---- physics/blunt.js BLUNT: still hand-typed (Engine/Tables.Wounds.cs BluntTable; SRC-MOVE-1's finding: no golden held it) ----------------
const { BLUNT } = await load('src/physics/blunt.js');
table('BLUNT', BLUNT);
// (bluntFlesh: `BLUNT.cover[kind] ?? BLUNT.cover.trunk`; bluntPart: `BLUNT.bony[kind] ?? 0.5`: a kind the rows lack.)
absentCase('BLUNT.cover', 'hand', () => BLUNT.cover.hand);
absentCase('BLUNT.bony', 'hand', () => BLUNT.bony.hand);

out.absent = absent;
writeGolden('handtyped', out);
