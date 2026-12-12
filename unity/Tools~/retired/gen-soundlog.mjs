// Generates the module constants of src/audio/log.js (slice AUD-a: the sound log's readers; its writers, AUD-b, read the rest):
//   node unity/Tools~/gen-soundlog.mjs [--check] [--root <dir>]
// -> unity/Assets/Hacs/Sim/Core/Physics/SoundLogTables.g.cs
// ARMOUR_COVERING (keyed by a kit's armour kind), HELM_COVERING (by a helm's kind), KIT_ARMOUR (by a covering) and MOVING_ARMOUR (by an
// armour kind) are tables read by a key held in a variable: each a TableMap<string> on Tables (Engine/Tables.SoundLog.cs), its keys in the
// source's order, as slice SURF bound audio/surface.js's (scratchpad engine-review/REVIEW-1.md 3.2), on Tests/SurfaceArchitectureTests.cs'
// baseline until slice S2 moves the game's ones to the pack. ARMOUR_COVERING's null entries (the gladiators' kits, cloth in the armour's
// place) are stored as null, as TableMap holds a stored null (ContainsKey tells it from a missing key; the source's two readers, `if (kit)`
// and `??`, read both alike). The two Sets, MAP_WIDE_SHOTS and WEAPON_STRIKERS, are read only by `.has`: each a switch on SoundLog (as
// gen-shottables.mjs writes net.js CATCHES). The numbers are SoundLog's consts: SOUND_RING (an int: an array's length and a ring index),
// BARE_BELOW, STRUCK_FULL, CUT_FULL, CRY_FROM, FALL_FROM, FALL_AGAIN, SWING_FROM, PUNCH_SWING_LEAST. Every module constant of log.js is here
// (the WeakMaps `fellAt`, `swings` and the WeakSet `punchesHeard` are state, not constants: AUD-b's), so AUD-b adds none.
// Read from the live module (the exported ones) or compiled alone from the module's own text (the private ones: srctables.mjs moduleConst).
// A lookup by a key a table lacks is the source's undefined (TableMap's null). The C# reads an undefined key (a design with no head or no
// armour) as no key (JsObj.At), which is exact only while no table holds a key "null" or "undefined" or a name Object.prototype answers
// (`constructor`, `toString`): checked here.

import { emit, header, int, lineOf, loadSrc, moduleConst, num, str, writer } from '../srctables.mjs';

const GEN = 'gen-soundlog.mjs';
const PATH = 'src/audio/log.js';
const { SOUND_RING, ARMOUR_COVERING, HELM_COVERING } = await loadSrc(PATH);
const mod = (name) => moduleConst(PATH, name);
const exported = (name) => lineOf(PATH, `export const ${name} = `);

const w = writer();
w(header(GEN, `${PATH} (ARMOUR_COVERING, HELM_COVERING, KIT_ARMOUR, MOVING_ARMOUR, MAP_WIDE_SHOTS, WEAPON_STRIKERS, SOUND_RING, BARE_BELOW, STRUCK_FULL, CUT_FULL, CRY_FROM, FALL_FROM, FALL_AGAIN, SWING_FROM, PUNCH_SWING_LEAST)`));
w('namespace Hacs.Sim.Physics');
w('{');
w('    /// <summary>');
w('    /// The tables of src/audio/log.js read by a key in a variable: what a blow on a kit or a helm meets (ARMOUR_COVERING, HELM_COVERING, a');
w('    /// game\'s), and the armour a man moves in (KIT_ARMOUR by his trunk\'s covering, MOVING_ARMOUR by a kit that moves otherwise), on Tables');
w('    /// (Engine/Tables.SoundLog.cs) until slice S2 moves the game\'s ones to the pack. A key a table lacks reads null, the source\'s undefined;');
w('    /// so does a key that holds null (ContainsKey tells them apart).');
w('    /// </summary>');
w('    public sealed class SoundLogTables');
w('    {');

/** One table as a TableMap<string>: every key in the source's order, each value a name (or, where `nulls`, null). */
function table(label, value, field, line, doc, nulls = false) {
  if (value === null || typeof value !== 'object' || Array.isArray(value) || Object.getPrototypeOf(value) !== Object.prototype) throw new Error(`${label}: not a plain object`);
  const keys = Object.keys(value);
  if (keys.length === 0) throw new Error(`${label}: no keys`);
  const names = keys.map((key) => {
    if (key === 'null' || key === 'undefined' || key in Object.prototype) throw new Error(`${label}.${key}: a key the C# lookup of an undefined key or a plain object's prototype would read otherwise (see the header)`);
    const name = value[key];
    if (name === null && nulls) return 'null';
    if (typeof name !== 'string') throw new Error(`${label}.${key}: not a name (${name === null ? 'null' : typeof name})`);
    return str(name);
  });
  w(`        /// <summary>log.js:${line} ${label} (${keys.length} keys): ${doc}</summary>`);
  w(`        public readonly TableMap<string> ${field} = new TableMap<string>(`);
  w(`            new[] { ${keys.map(str).join(', ')} },`);
  w(`            new string[] { ${names.join(', ')} },`);
  w('            null);');
}

const KIT_ARMOUR = mod('KIT_ARMOUR');
const MOVING_ARMOUR = mod('MOVING_ARMOUR');
table('ARMOUR_COVERING', ARMOUR_COVERING, 'ArmourCovering', exported('ARMOUR_COVERING'), 'what each kit\'s body armour (an outfit design\'s `armor.kind`) is made of, as a blow sounds on it; null: no armour there, or pieces only on the limbs and head.', true);
w('');
table('HELM_COVERING', HELM_COVERING, 'HelmCovering', exported('HELM_COVERING'), 'what each helm (a design\'s `head.kind`) is made of.');
w('');
table('KIT_ARMOUR', KIT_ARMOUR.value, 'KitArmour', KIT_ARMOUR.line, 'the step\'s and the fall\'s armour by the trunk\'s covering (scale rattles as lamellar does).');
w('');
table('MOVING_ARMOUR', MOVING_ARMOUR.value, 'MovingArmour', MOVING_ARMOUR.line, 'kits that move otherwise than a blow on them sounds (by `armor.kind`).');
w('    }');
w('');
w('    public static partial class SoundLog');
w('    {');

/** A Set read by `.has(key)`: a switch, true for each member, false for any other key (and for null: the source\'s undefined is no member). */
function set(label, field, doc, arg) {
  const { value, line } = mod(label);
  if (!(value instanceof Set)) throw new Error(`log.js ${label}: not a Set`);
  const members = [...value];
  w(`        /// <summary>log.js:${line} ${label} \`.has(${arg})\`: ${doc} (${members.join(', ')}).</summary>`);
  w(`        public static bool ${field}(string ${arg})`);
  w('        {');
  w(`            switch (${arg})`);
  w('            {');
  for (const member of members) {
    if (typeof member !== 'string' || !/^[A-Za-z0-9_]+$/.test(member)) throw new Error(`${label}: ${JSON.stringify(member)} is not a plain name`);
    w(`                case "${member}":`);
  }
  w('                    return true;');
  w('                default: return false;');
  w('            }');
  w('        }');
}

set('MAP_WIDE_SHOTS', 'IsMapWideShot', 'heard over the whole map, wherever the ear is', 'kind');
w('');
set('WEAPON_STRIKERS', 'IsWeaponStriker', 'the strikers that are a weapon\'s head (weaponStriker\'s answers)', 'striker');
w('');

/** A private number of the module, as a const double. */
function number(label, field, doc) {
  const { value, line } = mod(label);
  w(`        /// <summary>log.js:${line} ${label}: ${doc}</summary>`);
  w(`        public const double ${field} = ${num(value)};`);
}

w(`        /// <summary>log.js:${exported('SOUND_RING')} SOUND_RING: how many events the log keeps (a reader more than this far behind has lost the oldest).</summary>`);
w(`        public const int SoundRing = ${int(SOUND_RING)};`);
number('BARE_BELOW', 'BareBelow', 'a part guarded by less than this (blunt or cut, 0..1) is bare to a blow: what it meets is the man.');
number('STRUCK_FULL', 'StruckFull', 'a blow that moves the part struck this fast (m/s) is as hard as a cry gets.');
number('CUT_FULL', 'CutFull', 'a cut into the flesh that spends this much (J) is the worst there is.');
number('CRY_FROM', 'CryFrom', 'a wound this bad or worse (0..1) makes him cry out.');
number('FALL_FROM', 'FallFrom', 'a body settling onto the floor slower than this (m/s) makes no thud.');
number('FALL_AGAIN', 'FallAgain', 'once down, his hips bouncing on the floor within this (s) are the same fall.');
number('SWING_FROM', 'SwingFrom', 'a weapon\'s tip slower than this (m/s) does not whoosh.');
number('PUNCH_SWING_LEAST', 'PunchSwingLeast', 'the least drive an unarmed strike is heard at (m/s).');
w('    }');
w('}');

if (!emit(GEN, 'Physics/SoundLogTables.g.cs', w.lines)) process.exit(1);
