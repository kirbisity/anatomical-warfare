// Generates the private constants of src/body.js and src/joints.js the C# once held hand-typed (slice GT2; the exported tables are
// gen-body.mjs's): node unity/Tools~/gen-bodyconsts.mjs [--check] [--root <dir>]
// -> unity/Assets/Hacs/Sim/Core/Body/BodyConsts.g.cs: body.js SHARE, DENSITY, LENGTH, NECK_RISE, RIG_STATURE (Bodies) and joints.js LIMB_BIND
// (Joints). Each `const NAME = ...;` is compiled alone from its module's own text (srctables.mjs moduleConst) and written with the names the
// hand-typed constants had: SHARE's rows TissueShare instances (MuscleShare ...) read by segment kind, NaN for a kind a row lacks (the
// source's undefined in arithmetic); DENSITY's `<Tissue>Density` (bone's BoneDensityKg); LENGTH's `Length<Key>`; LIMB_BIND a lookup by
// limb kind, NaN for another. Tests/HandTypedGoldenTests walks every leaf by bits against Tools~/golden/handtyped.mjs.

import { Source, emit, header, moduleConst, num, pascal, stringSwitch, writer } from './srctables.mjs';

const GEN = 'gen-bodyconsts.mjs';
const SHARE = moduleConst('src/body.js', 'SHARE');
const DENSITY = moduleConst('src/body.js', 'DENSITY');
const LENGTH = moduleConst('src/body.js', 'LENGTH');
const NECK_RISE = moduleConst('src/body.js', 'NECK_RISE');
const RIG_STATURE = moduleConst('src/body.js', 'RIG_STATURE');
const LIMB_BIND = moduleConst('src/joints.js', 'LIMB_BIND');

const w = writer();
w(header(GEN, 'src/body.js (SHARE, DENSITY, LENGTH, NECK_RISE, RIG_STATURE) and src/joints.js (LIMB_BIND)'));
w('namespace Hacs.Sim');
w('{');
w('    public static partial class Bodies');
w('    {');

// ---- SHARE: one TissueShare per tissue, its fields the segment kinds in the rows' order ----------------------------------------------------
const share = new Source('SHARE', SHARE.value);
const tissues = share.keys('');
const kinds = share.keys(tissues[0]);
for (const tissue of tissues) {
  if (share.keys(tissue).join() !== kinds.join()) throw new Error(`SHARE.${tissue}'s kinds are not SHARE.${tissues[0]}'s (${kinds}): one TissueShare cannot hold both`);
}
const fieldOf = (kind) => `_${kind}`;
w(`        /// <summary>One tissue's row of body.js:${SHARE.line} SHARE: its share carried by each kind of segment.</summary>`);
w('        private sealed class TissueShare');
w('        {');
w(`            private readonly double ${kinds.map(fieldOf).join(', ')};`);
w('');
w(`            public TissueShare(${kinds.map((kind) => `double ${kind}`).join(', ')})`);
w('            {');
for (const kind of kinds) w(`                ${fieldOf(kind)} = ${kind};`);
w('            }');
w('');
w('            /// <summary>`SHARE[tissue][kind]`: undefined (NaN) for a kind the row lacks.</summary>');
w('            public double Of(string kind)');
w('            {');
stringSwitch(w, '                ', 'kind', kinds.map((kind) => [kind, fieldOf(kind)]), 'return double.NaN;');
w('            }');
w('        }');
w('');
w(`        // body.js:${SHARE.line} SHARE: muscle and bone by Dempster's segment fractions, fat mostly on the trunk and thighs, "other" (organs, skin, blood)`);
w('        // mostly in the trunk and head.');
for (const tissue of tissues) {
  w(`        private static readonly TissueShare ${pascal(tissue)}Share = new TissueShare(${kinds.map((kind) => share.num(`${tissue}.${kind}`)).join(', ')});`);
}
share.done();
w('');

// ---- DENSITY, LENGTH, NECK_RISE, RIG_STATURE -----------------------------------------------------------------------------------------------
const density = new Source('DENSITY', DENSITY.value);
const densityName = { bone: 'BoneDensityKg' };
w(`        // body.js:${DENSITY.line} DENSITY (kg per cubic metre).`);
for (const tissue of density.keys('')) w(`        private const double ${densityName[tissue] ?? `${pascal(tissue)}Density`} = ${density.num(tissue)};`);
density.done();
w('');
const length = new Source('LENGTH', LENGTH.value);
w(`        // body.js:${LENGTH.line} LENGTH: fractions of standing height (Drillis & Contini 1966); the arms and shoulders are ARM_LENGTHS'.`);
for (const key of length.keys('')) w(`        private const double Length${pascal(key)} = ${length.num(key)};`);
length.done();
w('');
w(`        // body.js:${NECK_RISE.line} NECK_RISE: the head's joint over the neck's beyond LENGTH.neckToHead, a fraction of standing height.`);
w(`        private const double NeckRise = ${num(NECK_RISE.value)};`);
w('');
w(`        // body.js:${RIG_STATURE.line} RIG_STATURE: the rig's stature over the stature given, for a man drawn on the base body (no fixed \`build\`).`);
w(`        private const double RigStature = ${num(RIG_STATURE.value)};`);
w('    }');
w('');

// ---- LIMB_BIND (joints.js) ----------------------------------------------------------------------------------------------------------------
const bind = new Source('LIMB_BIND', LIMB_BIND.value);
w('    public static partial class Joints');
w('    {');
w(`        /// <summary>joints.js:${LIMB_BIND.line} LIMB_BIND[kind]: the limb's turn out from the trunk in the rig's bind pose (rad); another kind is undefined there (NaN in the arithmetic).</summary>`);
w('        private static double LimbBind(string kind)');
w('        {');
stringSwitch(w, '            ', 'kind', bind.keys('').map((kind) => [kind, bind.num(kind)]), 'return double.NaN;');
w('        }');
w('    }');
w('}');
bind.done();

if (!emit(GEN, 'Body/BodyConsts.g.cs', w.lines)) process.exit(1);
