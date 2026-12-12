// Generates the intent slice's own numbers (C7.3b's modules: physics/display.js DISPLAY, life.js LIFE, physics/arts.js ART_MECHANICS,
// physics/setpoint.js BRACE_SWING) (slice GT2, after GT's gen-fireguns.mjs): node unity/Tools~/gen-intenttables.mjs [--check] [--root <dir>]
// -> unity/Assets/Hacs/Sim/Core/Physics/IntentTables.g.cs
// Read from the live modules (BRACE_SWING, private, compiled alone from setpoint.js's text: srctables.mjs moduleConst) and written as the
// private and internal constants the hand-typed classes had: DisplayFns' DISPLAY, LifeFns' LIFE (`bounceHz.min` -> BounceHzMin; `periods` a
// lookup by index, Period(i), NaN past the end: the source's undefined in its arithmetic), Arts' ART_MECHANICS (`hilt.knob` -> HiltKnobM, the
// rest flattened), SetPoint's BraceSwing. LIFE's lifePhases half is Physics/Fighters.cs's LifeTable (TA7's file, not this generator's):
// Tests/HandTypedGoldenTests checks both copies by bits against Tools~/golden/handtyped.mjs.

import { Source, constFields, emit, header, indexSwitch, lineOf, loadSrc, moduleConst, num, writer } from '../srctables.mjs';

const GEN = 'gen-intenttables.mjs';
const { DISPLAY } = await loadSrc('src/physics/display.js');
const { LIFE } = await loadSrc('src/life.js');
const { ART_MECHANICS } = await loadSrc('src/physics/arts.js');
const BRACE_SWING = moduleConst('src/physics/setpoint.js', 'BRACE_SWING');

const w = writer();
w(header(GEN, 'src/physics/display.js (DISPLAY), src/life.js (LIFE), src/physics/arts.js (ART_MECHANICS), src/physics/setpoint.js (BRACE_SWING)'));
w('namespace Hacs.Sim.Physics');
w('{');

const display = new Source('DISPLAY', DISPLAY);
w('    public static partial class DisplayFns');
w('    {');
w(`        // ---- display.js:${lineOf('src/physics/display.js', 'export const DISPLAY = {')} DISPLAY ----`);
for (const f of constFields(display, '')) w(`        private const ${f.type} ${f.name} = ${f.literal};`);
w('    }');
display.done();
w('');

const life = new Source('LIFE', LIFE);
w('    public static partial class LifeFns');
w('    {');
w(`        // ---- life.js:${lineOf('src/life.js', 'export const LIFE = {')} LIFE (\`bounceHz.min\` is BounceHzMin) ----`);
for (const f of constFields(life, '', { except: ['periods'] })) w(`        private const ${f.type} ${f.name} = ${f.literal};`);
w('');
w('        /// <summary>life.js LIFE.periods[index] (s): undefined past the end, NaN in the source\'s arithmetic.</summary>');
w('        private static double Period(int index)');
w('        {');
indexSwitch(w, '            ', 'index', life.keys('periods').map((i) => life.num(`periods[${i}]`)), 'return double.NaN;');
w('        }');
w('    }');
life.done();
w('');

const arts = new Source('ART_MECHANICS', ART_MECHANICS);
w('    public static partial class Arts');
w('    {');
w(`        // ---- arts.js:${lineOf('src/physics/arts.js', 'export const ART_MECHANICS = {')} ART_MECHANICS (\`hilt.knob\` is HiltKnobM, the rest flattened: \`range.gain\` RangeGain) ----`);
for (const f of constFields(arts, '', { names: { 'hilt.knob': 'HiltKnobM' } })) w(`        internal const ${f.type} ${f.name} = ${f.literal};`);
w('    }');
arts.done();
w('');

w('    public static partial class SetPoint');
w('    {');
w(`        /// <summary>setpoint.js:${BRACE_SWING.line} BRACE_SWING (rad): how far the shaft swings off his line to a horse he aims at.</summary>`);
w(`        private const double BraceSwing = ${num(BRACE_SWING.value)};`);
w('    }');
w('}');

if (!emit(GEN, 'Physics/IntentTables.g.cs', w.lines)) process.exit(1);
