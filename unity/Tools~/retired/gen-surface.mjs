// Generates the tables of src/audio/surface.js (slice SURF, part of B9: the ground a point stands on, ported beside FieldWorks):
//   node unity/Tools~/gen-surface.mjs [--check] [--root <dir>]
// -> unity/Assets/Hacs/Sim/Core/Physics/SurfaceTables.g.cs
// STYLE_SURFACE (a stage solid's drawn style, as the ground it is to walk on) and PLACE_SURFACE (the ground of each place a fight on the flat is
// fought in) are a game's tables (scratchpad engine-review/REVIEW-1.md 3.2): each a TableMap<string> on Tables (Engine/Tables.Surface.cs), its
// keys in the source's order, until slice S2 moves them to the pack (Tests/SurfaceArchitectureTests.cs holds their baseline row). WADE_FROM, the
// module's private number, is Surface.WadeFrom. Read from the live module (WADE_FROM compiled alone from the module's own text: srctables.mjs
// moduleConst), every leaf taken once (srctables.mjs Source): a key added to the source is written or stops the generator.
// A lookup by a key the table lacks is the source's undefined (TableMap's null). The C# reads world.place's null as no key (Physics/Surface.cs),
// which is exact only while no table holds a key "null" or "undefined" (String(null), String(undefined)) or a name Object.prototype answers
// (`constructor`, `toString`: a plain object's lookup would find those): checked here.

import { Source, emit, header, lineOf, loadSrc, moduleConst, num, str, writer } from '../srctables.mjs';

const GEN = 'gen-surface.mjs';
const PATH = 'src/audio/surface.js';
const { STYLE_SURFACE, PLACE_SURFACE } = await loadSrc(PATH);
const { value: WADE_FROM, line: wadeLine } = moduleConst(PATH, 'WADE_FROM');

const w = writer();
w(header(GEN, `${PATH} (STYLE_SURFACE, PLACE_SURFACE, WADE_FROM)`));
w('namespace Hacs.Sim.Physics');
w('{');
w('    /// <summary>');
w('    /// The tables of src/audio/surface.js: a game\'s (STYLE_SURFACE keyed by a stage\'s drawn styles, PLACE_SURFACE by its places), on Tables');
w('    /// (Engine/Tables.Surface.cs) until slice S2 moves them to the pack. A key a table lacks reads null, the source\'s undefined.');
w('    /// </summary>');
w('    public sealed class SurfaceTables');
w('    {');

/** One table as a TableMap<string>: its keys and its names in the source's order, every leaf taken. */
function table(label, value, field, declaration, doc) {
  const src = new Source(label, value);
  const keys = src.keys('');
  for (const key of keys) {
    if (key === 'null' || key === 'undefined' || key in Object.prototype) throw new Error(`${label}.${key}: a key the C# lookup of a null place or a plain object's prototype would read otherwise (see the header)`);
    if (typeof value[key] !== 'string') throw new Error(`${label}.${key}: not a name (${typeof value[key]})`);
  }
  const names = keys.map((key) => str(src.get(key)));
  src.done();
  w(`        /// <summary>surface.js:${lineOf(PATH, declaration)} ${label} (${keys.length} keys): ${doc}</summary>`);
  w(`        public readonly TableMap<string> ${field} = new TableMap<string>(`);
  w(`            new[] { ${keys.map(str).join(', ')} },`);
  w(`            new[] { ${names.join(', ')} },`);
  w('            null);');
}

table('STYLE_SURFACE', STYLE_SURFACE, 'StyleSurface', 'export const STYLE_SURFACE = {', 'a stage solid\'s drawn style, as the ground it is to walk on.');
w('');
table('PLACE_SURFACE', PLACE_SURFACE, 'PlaceSurface', 'export const PLACE_SURFACE = {', 'the ground of each place a fight on the flat is fought in.');
w('    }');
w('');
w('    public static partial class Surface');
w('    {');
w(`        /// <summary>surface.js:${wadeLine} WADE_FROM: water shallower than this (m) is a wet floor, not a wade.</summary>`);
w(`        private const double WadeFrom = ${num(WADE_FROM)};`);
w('    }');
w('}');

if (!emit(GEN, 'Physics/SurfaceTables.g.cs', w.lines)) process.exit(1);
