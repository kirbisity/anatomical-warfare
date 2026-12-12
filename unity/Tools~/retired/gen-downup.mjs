// Generates the tables of src/physics/afflictions.js and src/physics/quadruped.js (slice GT2, after GT's gen-fireguns.mjs):
//   node unity/Tools~/gen-downup.mjs [--check] [--root <dir>]
// -> unity/Assets/Hacs/Sim/Core/Physics/AfflictionsTables.g.cs (AFFLICT) and Physics/QuadrupedTables.g.cs (QUADRUPED)
// Read from the live modules and written with the names, field order and modifiers the hand-typed classes had (the reading and the checks:
// srctables.mjs). AFFLICT.nausea and .cold are Afflictions.AfflictNausea and .AfflictCold, a nested key's leaves flattened (`shell.fat.k` ->
// ShellFatK, `ground.pose.crawl` -> GroundPoseCrawl), `retchEvery`'s pair RetchEveryFrom and RetchEveryTo; `cold.dress`, `cold.ground.kinds`
// and `cold.ground.surfaces` are lookups by key (Dress, GroundKindOf, GroundSurface), null for a key the source lacks (its undefined: each
// caller reads it with `??`). A ground kind is Physics/Afflictions.cs's GroundKind, its constructor's parameters checked against the keys.
// QUADRUPED is Quadruped's constants. Tests/HandTypedGoldenTests walks every leaf by bits against Tools~/golden/handtyped.mjs.

import { Source, constFields, emit, header, lineOf, loadSrc, num, srcText, str, stringSwitch, writer, coreDir } from '../srctables.mjs';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

const GEN = 'gen-downup.mjs';
const { AFFLICT } = await loadSrc('src/physics/afflictions.js');
const { QUADRUPED } = await loadSrc('src/physics/quadruped.js');

// ---- AFFLICT -------------------------------------------------------------------------------------------------------------------------------

function afflictions() {
  const src = new Source('AFFLICT', AFFLICT);
  const path = 'src/physics/afflictions.js';
  const nauseaLine = lineOf(path, '  nausea: {');
  const coldLine = lineOf(path, '  cold: {');
  const at = (line) => srcText(path).split('\n').findIndex((text, i) => i + 1 > coldLine && text.startsWith(line)) + 1;
  const w = writer();
  w(header(GEN, 'src/physics/afflictions.js (AFFLICT)'));
  w('namespace Hacs.Sim.Physics');
  w('{');
  w('    public static partial class Afflictions');
  w('    {');
  w(`        /// <summary>afflictions.js:${nauseaLine} AFFLICT.nausea (\`retchEvery\`: RetchEveryFrom, RetchEveryTo).</summary>`);
  w('        public static class AfflictNausea');
  w('        {');
  for (const f of constFields(src, 'nausea', { names: { 'retchEvery[0]': 'RetchEveryFrom', 'retchEvery[1]': 'RetchEveryTo' } })) {
    w(`            public const ${f.type} ${f.name} = ${f.literal};`);
  }
  w('        }');
  w('');
  w(`        /// <summary>afflictions.js:${coldLine} AFFLICT.cold (a nested key's leaves flattened: \`shell.fat.k\` is ShellFatK, \`ground.look\` GroundLook).</summary>`);
  w('        public static class AfflictCold');
  w('        {');
  for (const f of constFields(src, 'cold', { except: ['cold.dress', 'cold.ground.kinds', 'cold.ground.surfaces'] })) {
    w(`            public const ${f.type} ${f.name} = ${f.literal};`);
  }
  w('');
  w(`            /// <summary>AFFLICT.cold.dress[kind] (afflictions.js:${at('    dress: {')}): null where the outfit has none.</summary>`);
  w('            public static double? Dress(string kind)');
  w('            {');
  stringSwitch(w, '                ', 'kind', src.keys('cold.dress').map((key) => [key, src.num(`cold.dress.${key}`)]), 'return null;');
  w('            }');
  w('');
  // GroundKind(double tau, double? most, double? least, bool frozen, string freezes): the keys a kind may hold, in its constructor's order.
  const ctor = readFileSync(join(coreDir, 'Physics', 'Afflictions.cs'), 'utf8').match(/public GroundKind\(([^)]*)\)/);
  const params = ctor ? ctor[1].split(',').map((p) => p.trim().split(/\s+/)[1]) : [];
  const want = ['tau', 'most', 'least', 'frozen', 'freezes'];
  if (params.join() !== want.join()) throw new Error(`Physics/Afflictions.cs GroundKind's constructor takes (${params}), not (${want})`);
  const kind = (name) => {
    const base = `cold.ground.kinds.${name}`;
    const args = src.keys(base).map((key) => {
      if (!want.includes(key)) throw new Error(`AFFLICT.${base}.${key}: GroundKind has no such parameter`);
      const p = `${base}.${key}`;
      const v = src.get(p);
      return `${key}: ${typeof v === 'boolean' ? (v ? 'true' : 'false') : typeof v === 'string' ? str(v) : num(v)}`;
    });
    if (!args[0]?.startsWith('tau: ')) throw new Error(`AFFLICT.${base}: no tau first`);
    return `new GroundKind(${args.join(', ')})`;
  };
  w(`            /// <summary>AFFLICT.cold.ground.kinds[name] (afflictions.js:${at('      kinds: {')}): a fresh GroundKind, null for a name it does not know.</summary>`);
  w('            public static GroundKind GroundKindOf(string name)');
  w('            {');
  stringSwitch(w, '                ', 'name', src.keys('cold.ground.kinds').map((key) => [key, kind(key)]), 'return null;');
  w('            }');
  w('');
  w(`            /// <summary>AFFLICT.cold.ground.surfaces[name] (afflictions.js:${at('      surfaces: {')}): audio/surface.js's names to the kinds; null where it has none.</summary>`);
  w('            public static string GroundSurface(string name)');
  w('            {');
  stringSwitch(w, '                ', 'name', src.keys('cold.ground.surfaces').map((key) => [key, src.str(`cold.ground.surfaces.${key}`)]), 'return null;');
  w('            }');
  w('        }');
  w('    }');
  w('}');
  src.done();
  return emit(GEN, 'Physics/AfflictionsTables.g.cs', w.lines);
}

// ---- QUADRUPED -----------------------------------------------------------------------------------------------------------------------------

function quadruped() {
  const src = new Source('QUADRUPED', QUADRUPED);
  const w = writer();
  w(header(GEN, 'src/physics/quadruped.js (QUADRUPED)'));
  w('namespace Hacs.Sim.Physics');
  w('{');
  w('    public static partial class Quadruped');
  w('    {');
  w(`        // ---- quadruped.js:${lineOf('src/physics/quadruped.js', 'export const QUADRUPED = {')} QUADRUPED (see the source for each figure's grounds) ----`);
  for (const f of constFields(src, '')) w(`        public const ${f.type} ${f.name} = ${f.literal};`);
  w('    }');
  w('}');
  src.done();
  return emit(GEN, 'Physics/QuadrupedTables.g.cs', w.lines);
}

const results = [afflictions(), quadruped()];
if (results.includes(false)) process.exit(1);
