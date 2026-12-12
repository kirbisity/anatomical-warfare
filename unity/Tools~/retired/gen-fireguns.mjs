// Generates the tables of src/physics/flame.js and src/physics/artillery.js (slice GT, roadmap 4.3 item 3):
//   node unity/Tools~/gen-fireguns.mjs [--check] [--root <dir>]
// -> unity/Assets/Hacs/Sim/Core/Physics/FlameTables.g.cs (FLAME) and Physics/ArtilleryTables.g.cs (ARTILLERY, MING_JIN)
// FLAME and ARTILLERY are read from the live modules and written as classes with their values (the JS stays the cited source); nothing is
// typed by hand. MING_JIN, the module's own constant, is read from artillery.js's text and compiled alone. Each class keeps the name, the
// fields (readonly, in the JS keys' order: Tests/FireGunsGoldenTests walks them so against Tools~/golden/fire-guns.mjs, by bits) and the
// constructor the hand-typed one had, so Engine/Tables.cs builds them as before: `new FlameTable()`, `new ArtilleryTable(ballistics.Gravity)`.
// ARTILLERY.gravity is BALLISTICS.gravity (artillery.js:42): the constructor's argument, checked here to be that same number. A piece is the
// census's GunPieceSpec (Engine/World.Fields.g.cs), its canister GunCanisterSpec: their [JsKeys] are checked here against each piece's keys.
// `--root <dir>`: read src/ from <dir> (a copy of the repo's src/ there) instead of this checkout's; the output files stay this checkout's.
// For the mutation proof, never for a real run. Refuses what it cannot write: a value of another kind, a key without a class, a string with a
// character a C# literal would have to escape.

import { readFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { CHECK, writeGeneratedFile } from '../genfile.mjs';
import { root } from '../golden/run.mjs';

const rootAt = process.argv.indexOf('--root');
const srcRoot = rootAt >= 0 ? resolve(process.argv[rootAt + 1]) : root;
const load = (path) => import(pathToFileURL(join(srcRoot, path)).href);
const text = (path) => readFileSync(join(srcRoot, path), 'utf8').replace(/\r\n/g, '\n');
const physicsDir = join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', 'Physics');

const { FLAME } = await load('src/physics/flame.js');
const { ARTILLERY } = await load('src/physics/artillery.js');
const { BALLISTICS } = await load('src/physics/ballistics.js');

// ---- what a value is written as ------------------------------------------------------------------------------------------------------------

const num = (x) => {
  if (typeof x !== 'number' || !Number.isFinite(x) || Object.is(x, -0)) throw new Error(`cannot write ${String(x)} as a literal`);
  const t = String(x);
  return /^-?\d+$/.test(t) ? `${t}.0` : t;
};
const str = (s) => {
  if (!/^[A-Za-z0-9_ ]*$/.test(s)) throw new Error(`cannot write the string ${JSON.stringify(s)} as a plain literal`);
  return `"${s}"`;
};
const pascal = (key) => key[0].toUpperCase() + key.slice(1);
const isPlain = (v) => v !== null && typeof v === 'object' && !Array.isArray(v) && Object.getPrototypeOf(v) === Object.prototype;
const isNumbers = (v) => Array.isArray(v) && v.every((x) => typeof x === 'number');

/** The line `export const NAME = {` (or `const NAME = `) stands on in a module's text: the cited source line. */
function lineOf(path, declaration) {
  const lines = text(path).split('\n');
  const at = lines.findIndex((line) => line.startsWith(declaration));
  if (at < 0) throw new Error(`${path}: no line starting ${JSON.stringify(declaration)}`);
  return at + 1;
}

/** A module's own top-level `const NAME = <number literal>;`, compiled alone (the source's text, not a copy). */
function moduleNumber(path, name) {
  const match = text(path).match(new RegExp(`\\nconst ${name} = ([^;\\n]+);\\n`));
  if (!match || !/^[\d.e+-]+$/.test(match[1])) throw new Error(`${path}: no top-level \`const ${name} = <number>;\``);
  return new Function(`"use strict";\nconst ${name} = ${match[1]};\nreturn ${name};`)();
}

/** A census type's key list, its [JsKeys] in Engine/World.Fields.g.cs. */
function censusKeys(type) {
  const fields = readFileSync(join(root, 'unity', 'Assets', 'Hacs', 'Sim', 'Core', 'Engine', 'World.Fields.g.cs'), 'utf8');
  const match = fields.match(new RegExp(`\\[JsKeys\\("([^"]*)"\\)\\]\\r?\\n\\s*public sealed partial class ${type}\\b`));
  if (!match) throw new Error(`Engine/World.Fields.g.cs: no [JsKeys] class ${type}`);
  return match[1].split(',');
}

const sameKeys = (a, b) => a.length === b.length && a.every((key, i) => key === b[i]);

/**
 * The classes of one table, breadth first from its root (the order the hand-typed file had them): `classes` names the class of each object
 * by its path; `doc` gives a class's summary (else its path). A class whose objects stand at more than one path (TorchStuff: the torch's cloth
 * and shell) is one class with a constructor taking its keys in order, each object `new Class(values)`; their key lists must be the same.
 */
function writeTable(w, table, rootPath, classes, doc, special = {}) {
  const queue = [[rootPath]];
  const done = new Set();
  const pathsOf = (name) => Object.keys(classes).filter((path) => classes[path] === name);
  const valueAt = (path) => path.split('.').slice(1).reduce((value, key) => value[key], table);
  for (let i = 0; i < queue.length; i++) {
    const [path] = queue[i];
    const name = classes[path];
    if (done.has(name)) continue;
    done.add(name);
    const paths = pathsOf(name);
    const value = valueAt(path);
    const keys = Object.keys(value);
    for (const other of paths) {
      if (!sameKeys(Object.keys(valueAt(other)), keys)) throw new Error(`${other}'s keys differ from ${path}'s: one class ${name} cannot hold both`);
    }
    const shared = paths.length > 1;
    if (i > 0) w('');
    w(`    /// <summary>${doc[name] ?? `${path}.`}</summary>`);
    w(`    public sealed class ${name}`);
    w('    {');
    if (special.head && path === rootPath) special.head(w);
    for (const key of keys) {
      const v = value[key];
      const field = pascal(key);
      const at = `${path}.${key}`;
      if (special.fields?.[key] && path === rootPath) {
        special.fields[key](w, v);
        continue;
      }
      if (shared) {
        if (typeof v !== 'number') throw new Error(`${at}: a shared class ${name} holds numbers only`);
        w(`        public readonly double ${field};`);
      } else if (typeof v === 'number') w(`        public readonly double ${field} = ${num(v)};`);
      else if (typeof v === 'string') w(`        public readonly string ${field} = ${str(v)};`);
      else if (isNumbers(v)) w(`        public readonly double[] ${field} = { ${v.map(num).join(', ')} };`);
      else if (isPlain(v)) {
        const child = classes[at];
        if (!child) throw new Error(`${at}: an object with no class named for it`);
        queue.push([at]);
        if (pathsOf(child).length > 1) w(`        public readonly ${child} ${field} = new ${child}(${Object.values(v).map(num).join(', ')});`);
        else w(`        public readonly ${child} ${field} = new ${child}();`);
      } else throw new Error(`${at}: cannot write ${typeof v} ${JSON.stringify(v)}`);
    }
    if (shared) {
      w('');
      w(`        public ${name}(${keys.map((key) => `double ${key}`).join(', ')})`);
      w('        {');
      for (const key of keys) w(`            ${pascal(key)} = ${key};`);
      w('        }');
    }
    if (special.tail && path === rootPath) special.tail(w);
    w('    }');
  }
  for (const path of Object.keys(classes)) if (!done.has(classes[path])) throw new Error(`${path} (${classes[path]}): no such object in ${rootPath}`);
}

function generate(file, label, lines) {
  const ok = writeGeneratedFile(join(physicsDir, file), `${lines.join('\n')}\n`, { generator: 'gen-fireguns.mjs', label });
  if (ok) console.log(`gen-fireguns.mjs: ${label}${CHECK ? ' (check: up to date)' : ''}`);
  return ok;
}

// ---- FLAME (flame.js) ----------------------------------------------------------------------------------------------------------------------

function flameLines() {
  const lines = [];
  const w = (t = '') => lines.push(t);
  w('// <auto-generated> by unity/Tools~/gen-fireguns.mjs from src/physics/flame.js (FLAME): do not edit; run the script. </auto-generated>');
  w('namespace Hacs.Sim.Physics');
  w('{');
  writeTable(w, FLAME, 'FLAME', {
    FLAME: 'FlameTable',
    'FLAME.patch': 'FlamePatchTable',
    'FLAME.man': 'FlameManTable',
    'FLAME.suit': 'FlameSuitTable',
    'FLAME.machine': 'FlameMachineTable',
    'FLAME.fright': 'FlameFrightTable',
    'FLAME.torch': 'FlameTorchTable',
    'FLAME.torch.cloth': 'TorchStuff',
    'FLAME.torch.shell': 'TorchStuff',
  }, {
    FlameTable: `FLAME (flame.js:${lineOf('src/physics/flame.js', 'export const FLAME = {')}): the jet, a lump's strike, the patches, the burning, the suit, a machine's heating, the fear, a torch, the tanks.`,
    TorchStuff: 'FLAME.torch.cloth and .shell: `{ areal, ignites }`.',
  });
  w('}');
  return lines;
}

// ---- ARTILLERY (artillery.js) --------------------------------------------------------------------------------------------------------------

function artilleryLines() {
  if (!Object.is(ARTILLERY.gravity, BALLISTICS.gravity)) throw new Error('ARTILLERY.gravity is no longer BALLISTICS.gravity: ArtilleryTable(gravity) would take the wrong number');
  const mingJin = moduleNumber('src/physics/artillery.js', 'MING_JIN');
  const pieceKeys = censusKeys('GunPieceSpec');
  const canisterKeys = censusKeys('GunCanisterSpec');
  for (const [kind, piece] of Object.entries(ARTILLERY.pieces)) {
    if (!sameKeys(Object.keys(piece), pieceKeys)) throw new Error(`ARTILLERY.pieces.${kind}'s keys are not GunPieceSpec's [JsKeys] (${pieceKeys}): rerun the census`);
    if (!sameKeys(Object.keys(piece.canister), canisterKeys)) throw new Error(`ARTILLERY.pieces.${kind}.canister's keys are not GunCanisterSpec's [JsKeys] (${canisterKeys})`);
  }
  const pieceValue = (kind, key, v) => {
    if (typeof v === 'number') return num(v);
    if (key === 'canister') return `new GunCanisterSpec { ${Object.entries(v).map(([k, x]) => `${pascal(k)} = ${num(x)}`).join(', ')} }`;
    throw new Error(`ARTILLERY.pieces.${kind}.${key}: cannot write ${JSON.stringify(v)}`);
  };
  const lines = [];
  const w = (t = '') => lines.push(t);
  w('// <auto-generated> by unity/Tools~/gen-fireguns.mjs from src/physics/artillery.js (ARTILLERY, MING_JIN): do not edit; run the script. </auto-generated>');
  w('using Hacs.Sim.Engine;');
  w('using Hacs.Sim.Foundation;');
  w('');
  w('namespace Hacs.Sim.Physics');
  w('{');
  writeTable(w, ARTILLERY, 'ARTILLERY', {
    ARTILLERY: 'ArtilleryTable',
    'ARTILLERY.tissue': 'ArtilleryTissue',
    'ARTILLERY.referenceBall': 'ArtilleryReferenceBall',
  }, {
    ArtilleryTable: `ARTILLERY (artillery.js:${lineOf('src/physics/artillery.js', 'export const ARTILLERY = {')}).`,
  }, {
    head(w) {
      w(`        /// <summary>The Ming jin (斤) in kg (artillery.js:${lineOf('src/physics/artillery.js', 'const MING_JIN = ')} MING_JIN).</summary>`);
      w(`        public const double MingJin = ${num(mingJin)};`);
      w('');
    },
    fields: {
      gravity(w) {
        w('        /// <summary>BALLISTICS.gravity: the constructor\'s argument (Tables passes BallisticsSpec.Gravity).</summary>');
        w('        public readonly double Gravity;');
      },
      pieces(w, pieces) {
        w(`        /// <summary>\`pieces\`, by kind (${Object.keys(pieces).join(', ')}).</summary>`);
        w('        public readonly OrderedMap<string, GunPieceSpec> Pieces = new OrderedMap<string, GunPieceSpec>();');
      },
    },
    tail(w) {
      w('');
      w('        public ArtilleryTable(double gravity)');
      w('        {');
      w('            Gravity = gravity;');
      for (const [kind, piece] of Object.entries(ARTILLERY.pieces)) {
        if (!/^[A-Za-z0-9_]+$/.test(kind)) throw new Error(`ARTILLERY.pieces: cannot write the key ${JSON.stringify(kind)}`);
        w(`            Pieces["${kind}"] = new GunPieceSpec`);
        w('            {');
        w(`                ${Object.entries(piece).map(([key, v]) => `${pascal(key)} = ${pieceValue(kind, key, v)}`).join(', ')},`);
        w('            };');
      }
      w('        }');
    },
  });
  w('}');
  return lines;
}

// The file's own line endings; --check writes nothing and exits 1 when a committed file differs (genfile.mjs, E1).
const flameOk = generate('FlameTables.g.cs', 'Physics/FlameTables.g.cs', flameLines());
const artilleryOk = generate('ArtilleryTables.g.cs', 'Physics/ArtilleryTables.g.cs', artilleryLines());
if (!flameOk || !artilleryOk) process.exit(1);
