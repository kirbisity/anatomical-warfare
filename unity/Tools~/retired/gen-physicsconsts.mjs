// Generates the single module constants the C# core once held hand-typed, one by one in the classes that read them (slice GT2, the sweep's
// "lead" rows): node unity/Tools~/gen-physicsconsts.mjs [--check] [--root <dir>]
// -> unity/Assets/Hacs/Sim/Core/Physics/PhysicsConsts.g.cs and Gear/GearConsts.g.cs
// Each is read where the source keeps it (an exported table from the live module; a private `const NAME = ...;` compiled alone from its
// module's text: srctables.mjs moduleConst) and written as the constant the hand-typed one was: its class (made partial), name and modifier.
// REACH_MARGIN (physics.js), which Contacts and IntentFns both read, is written once, Contacts.ReachMargin (internal). A table read here
// whole (HORSE_HEALTH, POLE_GRIP, SHAFT_FLEX, HILT) has every key written, or the generator throws. Tests/HandTypedGoldenTests checks each
// by bits against Tools~/golden/handtyped.mjs.

import { Source, emit, header, lineOf, loadSrc, moduleConst, num, writer } from '../srctables.mjs';

const GEN = 'gen-physicsconsts.mjs';
const { HILT } = await loadSrc('src/physics/hilt.js');
const { HORSE_HEALTH } = await loadSrc('src/physics/mounted.js');
const { POLE_GRIP } = await loadSrc('src/physics/polegrip.js');

/** [class, modifier, field, module, source name, key of a table (or null), the reader's note]. */
const PHYSICS = [
  ['Contacts', 'internal', 'ReachMargin', 'src/physics.js', 'REACH_MARGIN', null, 'm, what a defender can be pushed in one substep\'s contacts, and more (IntentFns reads it too)'],
  ['Contacts', 'private', 'UnderLegEase', 'src/physics.js', 'UNDER_LEG_EASE', null, 'm/s, the most a small body against a leg is eased out at'],
  ['DiveRoll', 'private', 'RollG', 'src/physics/diveroll.js', 'ROLL_G', null, null],
  ['DiveRoll', 'private', 'RollTurn', 'src/physics/diveroll.js', 'ROLL_TURN', null, null],
  ['GaitFns', 'private', 'ReferenceLeg', 'src/physics/gait.js', 'REFERENCE_LEG', null, null],
  ['Gaps', 'private', 'GapDegrees', 'src/physics/gaps.js', 'GAP_DEGREES', null, null],
  ['Hilt', 'public', 'Plane', 'src/physics/hilt.js', 'HILT', 'plane', '2/π, the mean of |cos θ| over the turns of the grip'],
  ['Jump', 'public', 'G', 'src/physics/jump.js', 'G', null, null],
  ['Mounted', 'private', 'SetPointAgain', 'src/physics/mounted.js', 'SET_POINT_AGAIN', null, 'a set point strikes each part of each horse once in this many seconds'],
  ['Mounted', 'private', 'GroundMass', 'src/physics/mounted.js', 'GROUND_MASS', null, 'what is behind a grounded point (kg): the earth, through the shaft'],
  ['Mounted', 'public', 'HorseHealthLame', 'src/physics/mounted.js', 'HORSE_HEALTH', 'lame', 'a lame horse is at least this far gone'],
  ['Mounted', 'public', 'HorseHealthFastBleed', 'src/physics/mounted.js', 'HORSE_HEALTH', 'fastBleed', 'bleeding this share of its blood a second or more, its bar pulses'],
  ['PoleGrip', 'public', 'Slide', 'src/physics/polegrip.js', 'POLE_GRIP', 'slide', 'how fast (m/s) the hands slide along the staff to a new grip'],
  ['PoleGrip', 'public', 'EndClear', 'src/physics/polegrip.js', 'POLE_GRIP', 'endClear', 'the nearest the main hand comes to either end (m)'],
  ['PoleGrip', 'public', 'Quantum', 'src/physics/polegrip.js', 'POLE_GRIP', 'quantum', 'the quantum (m) the held grip is kept to'],
  ['Props', 'private', 'HelmetPropRadius', 'src/physics.js', 'HELMET_PROP_RADIUS', null, 'how high a helmet\'s middle stands off the floor it lies on (m)'],
  ['Roots', 'private', 'PenLook', 'src/physics.js', 'PEN_LOOK', null, null],
  ['Roots', 'private', 'PenBack', 'src/physics.js', 'PEN_BACK', null, null],
  ['Terrain', 'private', 'LowWall', 'src/physics/terrain.js', 'LOW_WALL', null, 'm: a wall no taller than this is low: no higher than a man\'s waist, the camera looks over it'],
  ['Wounding', 'private', 'ClatterFrom', 'src/physics.js', 'CLATTER_FROM', null, 'a dropped weapon meeting the floor slower than this (m/s) makes no clatter'],
  ['HandlingFns', 'private', 'StandardGravity', 'src/handling.js', 'STANDARD_GRAVITY', null, null],
];
const GEAR = [
  ['Outfits', 'public', 'HeelSoleBelowAnkle', 'src/outfits.js', 'HEEL_SOLE_BELOW_ANKLE', null, null],
  ['Outfits', 'public', 'FootPerMetre', 'src/outfits.js', 'FOOT_PER_METRE', null, null],
  ['Outfits', 'public', 'HelmSlotMinKg', 'src/outfits.js', 'HELM_SLOT_MIN_KG', null, null],
  ['Outfits', 'public', 'HelmSlotBodyKg', 'src/outfits.js', 'HELM_SLOT_BODY_KG', null, null],
  ['Weapons', 'public', 'ShaftFlexPulse', 'src/weapons.js', 'SHAFT_FLEX', 'pulse', null],
  ['Weapons', 'public', 'ShaftFlexDefaultSeconds', 'src/weapons.js', 'SHAFT_FLEX', 'defaultSeconds', null],
];
const EXPORTED = { HILT, HORSE_HEALTH, POLE_GRIP };

function file(rows, namespace, out) {
  const sources = new Map();
  const sourceOf = (module, name) => {
    const id = `${module}:${name}`;
    if (!sources.has(id)) {
      const value = EXPORTED[name] ?? moduleConst(module, name).value;
      const line = lineOf(module, EXPORTED[name] ? `export const ${name} = ` : `const ${name} = `);
      sources.set(id, { src: new Source(name, typeof value === 'number' ? { [name]: value } : value), line });
    }
    return sources.get(id);
  };
  const w = writer();
  w(header(GEN, [...new Set(rows.map((r) => `${r[3]} ${r[4]}`))].join(', ')));
  w(`namespace ${namespace}`);
  w('{');
  const classes = [...new Set(rows.map((r) => r[0]))];
  classes.forEach((cls, i) => {
    if (i > 0) w('');
    w(`    public static partial class ${cls}`);
    w('    {');
    for (const [, mod, field, module, name, key, note] of rows.filter((r) => r[0] === cls)) {
      const { src, line } = sourceOf(module, name);
      const file = module.replace(/^src\//, '');
      w(`        /// <summary>${file}:${line} ${name}${key ? `.${key}` : ''}${note ? `: ${note}` : ''}.</summary>`);
      w(`        ${mod} const double ${field} = ${num(src.get(key ?? name))};`);
    }
    w('    }');
  });
  w('}');
  for (const { src } of sources.values()) src.done();
  return emit(GEN, out, w.lines);
}

const ok = [file(PHYSICS, 'Hacs.Sim.Physics', 'Physics/PhysicsConsts.g.cs'), file(GEAR, 'Hacs.Sim', 'Gear/GearConsts.g.cs')];
if (ok.includes(false)) process.exit(1);
