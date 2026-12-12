// Generates the tables of src/handling.js, src/stancefit.js and src/crowdgrid.js (slice GT3, after GT2's generators):
//   node unity/Tools~/gen-handlingtables.mjs [--check] [--root <dir>]
// -> unity/Assets/Hacs/Sim/Core/Physics/HandlingTables.g.cs (HANDLING), Physics/StanceFitTables.g.cs (STANCE_FIT) and
//    Physics/CrowdGridTables.g.cs (CROWD_GRID)
// Each is a table instance a test or the oracle's --perturb changes per world (ENGINE-DESIGN 1.2), so each is written as the hand-typed class
// was: a sealed class of public mutable fields with the source's values as initializers, in the source's key order, a nested object its own
// class (STANCE_FIT.legs: StanceFitLegs), an array of numbers a double[]; and its Clone, which shares nothing (a flat table's is
// MemberwiseClone, a nested one's copies each field). Read from the live modules through srctables.mjs (a key the generator writes nowhere
// throws). Tests/HandTypedGoldenTests walks every leaf by bits against Tools~/golden/handtyped.mjs; Tests/HandlingStanceFitCrowdGoldenTests
// still checks them against handling-stancefit-crowd.mjs.

import { Source, emit, header, lineOf, loadSrc, num, bool, pascal, writer } from '../srctables.mjs';

const GEN = 'gen-handlingtables.mjs';
const { HANDLING } = await loadSrc('src/handling.js');
const { STANCE_FIT } = await loadSrc('src/stancefit.js');
const { CROWD_GRID } = await loadSrc('src/crowdgrid.js');

const isPlain = (v) => v !== null && typeof v === 'object' && !Array.isArray(v) && Object.getPrototypeOf(v) === Object.prototype;

/**
 * The classes of a table: `name` for the object at `base`, `nested[key]` for each plain object under it (one level, as the hand-typed
 * classes had). Writes the nested classes first (each with its summary), then the table's own, whose Clone copies every field.
 */
function tableClasses(w, src, { name, summary, nested = {} }) {
  const fieldsOf = (base) => src.keys(base).map((key) => ({ key, path: base === '' ? key : `${base}.${key}` }));
  const field = (path, key, indent) => {
    const at = src.get(path);
    if (typeof at === 'number') return { line: `${indent}public double ${pascal(key)} = ${num(at)};`, clone: 'copy' };
    if (typeof at === 'boolean') return { line: `${indent}public bool ${pascal(key)} = ${bool(at)};`, clone: 'copy' };
    if (Array.isArray(at)) {
      const items = at.map((_, i) => {
        const item = src.get(`${path}[${i}]`);
        if (typeof item !== 'number') throw new Error(`${src.label}.${path}[${i}]: an array of numbers only`);
        return num(item);
      });
      return { line: `${indent}public double[] ${pascal(key)} = { ${items.join(', ')} };`, clone: 'array' };
    }
    if (isPlain(at)) {
      const cls = nested[path];
      if (!cls) throw new Error(`${src.label}.${path}: a nested object needs its class's name (nested)`);
      return { line: `${indent}public ${cls.name} ${pascal(key)} = new ${cls.name}();`, clone: 'object', cls, path };
    }
    throw new Error(`${src.label}.${path}: cannot write ${typeof at} as a table field`);
  };
  const own = [];
  const lines = [];
  for (const { key, path } of fieldsOf('')) {
    const f = field(path, key, '        ');
    if (f.clone === 'object') {
      lines.push('');
      lines.push(`    /// <summary>${f.cls.summary}</summary>`);
      lines.push(`    public sealed class ${f.cls.name}`);
      lines.push('    {');
      f.members = [];
      for (const sub of fieldsOf(path)) {
        const g = field(sub.path, sub.key, '        ');
        if (g.clone === 'object') throw new Error(`${src.label}.${sub.path}: nested two deep (the hand-typed classes were one)`);
        lines.push(g.line);
        f.members.push({ key: sub.key, clone: g.clone });
      }
      lines.push('    }');
    }
    own.push({ key, ...f });
  }
  for (const line of lines) w(line);
  w('');
  w(`    /// <summary>${summary}</summary>`);
  w(`    public sealed class ${name}`);
  w('    {');
  for (const f of own) w(f.line);
  w('');
  if (own.every((f) => f.clone === 'copy')) {
    w(`        public ${name} Clone() => (${name})MemberwiseClone();`);
  } else {
    const copy = (f, from) =>
      f.clone === 'array' ? `(double[])${from}${pascal(f.key)}.Clone()` : `${from}${pascal(f.key)}`;
    w('        /// <summary>A copy that shares nothing with this one.</summary>');
    w(`        public ${name} Clone()`);
    w('        {');
    w(`            return new ${name}`);
    w('            {');
    for (const f of own) {
      if (f.clone !== 'object') {
        w(`                ${pascal(f.key)} = ${copy(f, '')},`);
        continue;
      }
      const inner = f.members.map((m) => `${pascal(m.key)} = ${copy(m, `${pascal(f.key)}.`)}`).join(', ');
      w(`                ${pascal(f.key)} = new ${f.cls.name} { ${inner} },`);
    }
    w('            };');
    w('        }');
  }
  w('    }');
}

function file(out, from, build) {
  const w = writer();
  w(header(GEN, from));
  w('namespace Hacs.Sim.Physics');
  w('{');
  const src = build(w);
  w('}');
  src.done();
  // (The first line after `{` is the blank one tableClasses opens a nested class with, or none: drop a blank line straight after `{`.)
  const lines = w.lines.filter((line, i) => !(line === '' && w.lines[i - 1] === '{'));
  return emit(GEN, out, lines);
}

const handling = () =>
  file('Physics/HandlingTables.g.cs', 'src/handling.js (HANDLING)', (w) => {
    const src = new Source('HANDLING', HANDLING);
    tableClasses(w, src, {
      name: 'HandlingTable',
      summary: `handling.js:${lineOf('src/handling.js', 'export const HANDLING = {')} HANDLING: the numbers, in the source's order. Written only on a Clone made for the purpose (a test's change, --perturb).`,
    });
    return src;
  });

const stanceFit = () =>
  file('Physics/StanceFitTables.g.cs', 'src/stancefit.js (STANCE_FIT)', (w) => {
    const src = new Source('STANCE_FIT', STANCE_FIT);
    const line = lineOf('src/stancefit.js', 'export const STANCE_FIT = {');
    tableClasses(w, src, {
      name: 'StanceFitTable',
      summary: `stancefit.js:${line} STANCE_FIT, in the source's order. Written only on a Clone made for the purpose (a test's change, --perturb).`,
      nested: Object.fromEntries(
        src.keys('').filter((key) => isPlain(STANCE_FIT[key])).map((key) => [key, { name: `StanceFit${pascal(key)}`, summary: `stancefit.js:${lineOf('src/stancefit.js', `  ${key}: `)} STANCE_FIT.${key}.` }]),
      ),
    });
    return src;
  });

const crowdGrid = () =>
  file('Physics/CrowdGridTables.g.cs', 'src/crowdgrid.js (CROWD_GRID)', (w) => {
    const src = new Source('CROWD_GRID', CROWD_GRID);
    tableClasses(w, src, {
      name: 'CrowdGridTable',
      summary: `crowdgrid.js:${lineOf('src/crowdgrid.js', 'export const CROWD_GRID = {')} CROWD_GRID. \`enabled\`: false walks everyone (for comparing); \`slack\` m: how far a man may have moved since the fill; \`cell\` m: the cells' size.`,
    });
    return src;
  });

const results = [handling(), stanceFit(), crowdGrid()];
if (results.includes(false)) process.exit(1);
