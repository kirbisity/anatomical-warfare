// Generates the shot modules' tables (slice GT3; the sweep's ShotTables row, C7.5c's hand-typed Physics/ShotTables.cs):
//   node unity/Tools~/gen-shottables.mjs [--check] [--root <dir>]
// -> unity/Assets/Hacs/Sim/Core/Physics/ShotTables.g.cs
// suppression.js VOLLEY_SHOCK, NEAR_MISS, MISSILE_HIT; cover.js COVER; ranged.js SUPPORT_GRIP, SADDLE_SPREAD, LONG_GUN, CYLINDER_LOAD,
// MAGAZINE_CHANGE, TUBE_LOAD, FAR_OFF_LINE, NEAR_OFF_LINE, ARROW_PATH, FIRE_LANE, BULLET_JOINT; net.js CATCHES; throwable.js THROW_KEYS (its
// hands, twists, leans and length); beltpistol.js DRAWN_FROM, POINTED. Read from the live modules (a private `const`, compiled alone from its
// module's text: srctables.mjs moduleConst; NEAR_OFF_LINE with the live NEAR_MISS, so the module's `NEAR_MISS.reach + 0.9` at its load) and
// written as the hand-typed classes were: ShotTables (made partial) and its table classes, readonly fields in the source's key order, a
// nested object its class (NEAR_MISS.heft: NearMissHeft) or flattened (MISSILE_HIT.guard.from: GuardFrom), the lookups as switches with the
// source's absent value (SADDLE_SPREAD, BULLET_JOINT: null, undefined; COVER.materials: a throw, `undefined.stress`; CATCHES: false).
// Not here, as they are code the C# ports: WHOLE_BODY (`PARTICLES.map((name, index) => [index, 1])`, ShotTables' constructor) and
// THROW_KEYS' `at` (expressions of weapons.js THROW, a table a world may change: ThrowableFns.ThrowKeyAt). Tests/ShotGoldenTests walks every
// leaf, key and length against Tools~/golden/shot.mjs by bits (TheModuleTablesAreTheSourcesLeafByLeaf).

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { Source, bool, coreDir, emit, flat, header, int, lineOf, loadSrc, moduleConst, num, pascal, str, stringSwitch, writer } from '../srctables.mjs';

const GEN = 'gen-shottables.mjs';
const SUPPRESSION = 'src/physics/suppression.js';
const COVER_JS = 'src/physics/cover.js';
const RANGED = 'src/physics/ranged.js';
const NET = 'src/physics/net.js';
const THROWABLE = 'src/physics/throwable.js';
const BELT = 'src/physics/beltpistol.js';
// ranged.js first, as shot.mjs loads them (the shot modules and physics.js import each other: suppression.js first meets one in its TDZ).
const { SUPPORT_GRIP, SADDLE_SPREAD, LONG_GUN, CYLINDER_LOAD, MAGAZINE_CHANGE, TUBE_LOAD, ARROW_PATH, FIRE_LANE, BULLET_JOINT } = await loadSrc(RANGED);
const { VOLLEY_SHOCK, NEAR_MISS, MISSILE_HIT } = await loadSrc(SUPPRESSION);
const { COVER } = await loadSrc(COVER_JS);
const { THROW } = await loadSrc('src/weapons.js');

const isPlain = (v) => v !== null && typeof v === 'object' && !Array.isArray(v) && Object.getPrototypeOf(v) === Object.prototype;
const file = (path) => path.replace(/^src\//, '').replace(/^physics\//, '');
const at = (path, name, exported = true) => `${file(path)}:${lineOf(path, `${exported ? 'export ' : ''}const ${name} = `)}`;

const sources = [];
const source = (label, value) => {
  const src = new Source(label, value);
  sources.push(src);
  return src;
};

/** A leaf as its C# literal and type: a double, a bool or a string. */
function leaf(src, path) {
  const v = src.get(path);
  if (typeof v === 'number') return { type: 'double', literal: num(v) };
  if (typeof v === 'boolean') return { type: 'bool', literal: bool(v) };
  if (typeof v === 'string') return { type: 'string', literal: str(v) };
  throw new Error(`${src.label}.${path}: not a leaf`);
}

/** An array of numbers at a path, every element taken: `{ a, b, c }`. */
function numbers(src, path) {
  const list = src.get(path);
  if (!Array.isArray(list)) throw new Error(`${src.label}.${path}: not an array`);
  return list.map((_, i) => {
    const v = src.get(`${path}[${i}]`);
    if (typeof v !== 'number') throw new Error(`${src.label}.${path}[${i}]: an array of numbers only`);
    return num(v);
  });
}

const valueAt = (src, path) => (path === '' ? src.value : path.replace(/\[(\d+)\]/g, '.$1').split('.').reduce((v, k) => v[k], src.value));

/**
 * The fields of a table class: each key of the object at `base` in order; a plain object either its own class (`nested[key]`, written into
 * `classes` too) or its leaves flattened (`guard.from` -> GuardFrom); an array of numbers a double[]. Returns the field lines.
 */
function tableFields(src, base, nested, classes) {
  const lines = [];
  for (const key of src.keys(base)) {
    const path = base === '' ? key : `${base}.${key}`;
    const v = valueAt(src, path);
    if (nested[key]) {
      lines.push(`        public readonly ${nested[key]} ${pascal(key)} = new ${nested[key]}();`);
      classes.push(tableClass(src, path, nested[key], {}, []));
    } else if (isPlain(v)) {
      for (const sub of src.under(path)) {
        const rel = sub.slice(base === '' ? 0 : base.length + 1);
        if (/\[/.test(rel)) throw new Error(`${src.label}.${sub}: an array under a flattened object`);
        const { type, literal } = leaf(src, sub);
        lines.push(`        public readonly ${type} ${flat(rel)} = ${literal};`);
      }
    } else if (Array.isArray(v)) {
      lines.push(`        public readonly double[] ${pascal(key)} = { ${numbers(src, path).join(', ')} };`);
    } else {
      const { type, literal } = leaf(src, path);
      lines.push(`        public readonly ${type} ${pascal(key)} = ${literal};`);
    }
  }
  return lines;
}

/** A sealed class of a table's readonly fields (nested classes after it), as lines. */
function tableClass(src, base, name, nested, summary) {
  const classes = [];
  const fields = tableFields(src, base, nested, classes);
  return [
    '',
    ...summary.map((line) => `    /// ${line}`),
    `    public sealed class ${name}`,
    '    {',
    ...fields,
    '    }',
    ...classes.flat(),
  ];
}

// ---- the parts of ShotTables --------------------------------------------------------------------------------------------------------------------

const out = writer();
const w = out;
w(header(GEN, 'src/physics/suppression.js, cover.js, ranged.js, net.js, throwable.js, beltpistol.js (the shot modules\' tables)'));
w('namespace Hacs.Sim.Physics');
w('{');
w('    public sealed partial class ShotTables');
w('    {');

const classes = [];

// suppression.js
const nearMiss = source('NEAR_MISS', NEAR_MISS);
const volley = source('VOLLEY_SHOCK', VOLLEY_SHOCK);
const missile = source('MISSILE_HIT', MISSILE_HIT);
w(`        /// <summary>${at(SUPPRESSION, 'NEAR_MISS')} NEAR_MISS.</summary>`);
w('        public readonly NearMissTable NearMiss = new NearMissTable();');
classes.push(tableClass(nearMiss, '', 'NearMissTable', Object.fromEntries(nearMiss.keys('').filter((k) => isPlain(NEAR_MISS[k])).map((k) => [k, `NearMiss${pascal(k)}`])), []));
w(`        /// <summary>${at(SUPPRESSION, 'VOLLEY_SHOCK')} VOLLEY_SHOCK.</summary>`);
w('        public readonly VolleyShockTable VolleyShock = new VolleyShockTable();');
classes.push(tableClass(volley, '', 'VolleyShockTable', {}, []));
w(`        /// <summary>${at(SUPPRESSION, 'MISSILE_HIT')} MISSILE_HIT (\`guard.from\` is GuardFrom).</summary>`);
w('        public readonly MissileHitTable MissileHit = new MissileHitTable();');
classes.push(tableClass(missile, '', 'MissileHitTable', {}, []));

// cover.js
const cover = source('COVER', COVER);
w(`        /// <summary>${at(COVER_JS, 'COVER')} COVER.</summary>`);
w('        public readonly CoverTable Cover = new CoverTable();');
{
  const pText = readFileSync(join(coreDir, 'Body', 'P.g.cs'), 'utf8');
  const lines = ['', '    public sealed class CoverTable', '    {'];
  let stressOf = null;
  for (const key of cover.keys('')) {
    if (key === 'materials') {
      const materials = cover.keys('materials');
      lines.push(`        /// <summary>COVER.materials.${materials.map((m) => `${m}.stress`).join(', .')} (Pa).</summary>`);
      for (const material of materials) {
        if (cover.keys(`materials.${material}`).join() !== 'stress') throw new Error(`COVER.materials.${material}: a material holds its stress alone`);
        lines.push(`        public readonly double ${pascal(material)}Stress = ${cover.num(`materials.${material}.stress`)};`);
      }
      stressOf = materials;
    } else if (key === 'marks') {
      const marks = valueAt(cover, 'marks');
      const parts = marks.map((mark, i) => {
        if (!Array.isArray(mark) || mark.length !== 2) throw new Error(`COVER.marks[${i}]: [part, up]`);
        return cover.get(`marks[${i}][0]`);
      });
      const particles = parts.map((part) => {
        const name = pascal(part);
        if (!new RegExp(`public const int ${name} = `).test(pText)) throw new Error(`COVER.marks: P has no ${name} (Body/P.g.cs)`);
        return `P.${name}`;
      });
      lines.push('        /// <summary>COVER.marks: [part, up] each; the parts\' particles in MarkParticles.</summary>');
      lines.push(`        public readonly string[] MarkParts = { ${parts.map(str).join(', ')} };`);
      lines.push(`        public readonly int[] MarkParticles = { ${particles.join(', ')} };`);
      lines.push(`        public readonly double[] MarkUps = { ${marks.map((_, i) => cover.num(`marks[${i}][1]`)).join(', ')} };`);
    } else {
      const { type, literal } = leaf(cover, key);
      lines.push(`        public readonly ${type} ${pascal(key)} = ${literal};`);
    }
  }
  if (!stressOf) throw new Error('COVER: no materials');
  lines.push('');
  lines.push('        /// <summary>`COVER.materials[material].stress`: throws for a material the table does not have, as the source\'s `undefined.stress` does.</summary>');
  lines.push('        public double StressOf(string material)');
  lines.push('        {');
  const sw = writer();
  stringSwitch(sw, '            ', 'material', stressOf.map((m) => [m, `${pascal(m)}Stress`]),
    'throw new System.InvalidOperationException("COVER.materials has no " + (material ?? "undefined"));');
  lines.push(...sw.lines);
  lines.push('        }');
  lines.push('    }');
  classes.push(lines);
}

// ranged.js
w('');
const grip = source('SUPPORT_GRIP', { SUPPORT_GRIP });
w(`        /// <summary>${at(RANGED, 'SUPPORT_GRIP')} SUPPORT_GRIP: the support hand on a two-handed pistol, from the gun hand (heights, local).</summary>`);
w(`        public readonly double[] SupportGrip = { ${numbers(grip, 'SUPPORT_GRIP').join(', ')} };`);
const longGun = source('LONG_GUN', LONG_GUN);
w(`        /// <summary>${at(RANGED, 'LONG_GUN')} LONG_GUN.</summary>`);
w('        public readonly LongGunTable LongGun = new LongGunTable();');
classes.push(tableClass(longGun, '', 'LongGunTable', {}, []));
const cylinder = source('CYLINDER_LOAD', CYLINDER_LOAD);
w(`        /// <summary>${at(RANGED, 'CYLINDER_LOAD')} CYLINDER_LOAD.</summary>`);
w('        public readonly CylinderLoadTable CylinderLoad = new CylinderLoadTable();');
classes.push(tableClass(cylinder, '', 'CylinderLoadTable', {}, []));

// A staged load: new StagedLoad(hand, dir, pouch, stops, <each other key by name>), the constructor's parameters checked.
const shotText = readFileSync(join(coreDir, 'Physics', 'ShotTables.cs'), 'utf8');
const ctor = shotText.match(/public StagedLoad\(([^)]*)\)/);
const params = ctor ? ctor[1].split(',').map((p) => p.trim().split(/\s+/)[1]) : [];
if (params.slice(0, 4).join() !== 'hand,dir,pouch,stops') throw new Error(`Physics/ShotTables.cs StagedLoad's constructor takes (${params}), not (hand, dir, pouch, stops, ...)`);
function staged(name, field, table) {
  const src = source(name, table);
  const vec = (key) => `new[] { ${numbers(src, key).join(', ')} }`;
  const named = src.keys('').filter((key) => !['hand', 'dir', 'pouch', 'stops'].includes(key)).map((key) => {
    if (!params.includes(key)) throw new Error(`${name}.${key}: StagedLoad's constructor has no such parameter`);
    return `${key}: ${src.num(key)}`;
  });
  const stops = valueAt(src, 'stops').map((stop, i) => {
    const p = `stops[${i}]`;
    const keys = src.keys(p).join();
    if (keys === 'at,gun') {
      const gun = numbers(src, `${p}.gun`);
      if (gun.length !== 2) throw new Error(`${name}.${p}.gun: [along, up]`);
      return `LoadStop.OnGun(${src.num(`${p}.at`)}, ${gun.join(', ')})`;
    }
    if (keys === 'at,body') return `LoadStop.OnBody(${src.num(`${p}.at`)}, ${src.str(`${p}.body`)})`;
    throw new Error(`${name}.${p}: a stop is { at, gun } or { at, body }, not { ${keys} }`);
  });
  w(`        /// <summary>${at(RANGED, name)} ${name}.</summary>`);
  w(`        public readonly StagedLoad ${field} = new StagedLoad(`);
  w(`            ${vec('hand')}, ${vec('dir')}, ${vec('pouch')},`);
  w('            new[]');
  w('            {');
  for (const stop of stops) w(`                ${stop},`);
  w(`            }${named.length ? ',' : ');'}`);
  if (named.length) w(`            ${named.join(', ')});`);
}
staged('MAGAZINE_CHANGE', 'MagazineChange', MAGAZINE_CHANGE);
staged('TUBE_LOAD', 'TubeLoad', TUBE_LOAD);

const far = source('FAR_OFF_LINE', { FAR_OFF_LINE: moduleConst(RANGED, 'FAR_OFF_LINE').value });
w(`        /// <summary>${at(RANGED, 'FAR_OFF_LINE', false)} FAR_OFF_LINE (m).</summary>`);
w(`        public readonly double FarOffLine = ${far.num('FAR_OFF_LINE')};`);
const nearOff = source('NEAR_OFF_LINE', { NEAR_OFF_LINE: moduleConst(RANGED, 'NEAR_OFF_LINE', { NEAR_MISS }).value });
w(`        /// <summary>${at(RANGED, 'NEAR_OFF_LINE', false)} NEAR_OFF_LINE: NEAR_MISS.reach + 0.9, as the module reckons it at its load.</summary>`);
w(`        public readonly double NearOffLine = ${nearOff.num('NEAR_OFF_LINE')};`);
const arrowPath = source('ARROW_PATH', ARROW_PATH);
for (const key of arrowPath.keys('')) {
  w(`        /// <summary>${at(RANGED, 'ARROW_PATH')} ARROW_PATH.${key}${key === 'step' ? ' (s)' : ''}.</summary>`);
  w(`        public readonly double ArrowPath${pascal(key)} = ${arrowPath.num(key)};`);
}
const fireLane = source('FIRE_LANE', FIRE_LANE);
w(`        /// <summary>${at(RANGED, 'FIRE_LANE')} FIRE_LANE.</summary>`);
w('        public readonly FireLaneTable FireLane = new FireLaneTable();');
classes.push(tableClass(fireLane, '', 'FireLaneTable', {}, []));

// throwable.js THROW_KEYS: hands, twists, leans (each key's `at` is THROW's: ThrowableFns.ThrowKeyAt).
const THROW_KEYS = moduleConst(THROWABLE, 'THROW_KEYS', { THROW }).value;
const throwKeys = source('THROW_KEYS', { THROW_KEYS });
THROW_KEYS.forEach((_, i) => {
  const keys = throwKeys.keys(`THROW_KEYS[${i}]`).join();
  if (keys !== 'at,hand,twist,lean') throw new Error(`THROW_KEYS[${i}]: { at, hand, twist, lean }, not { ${keys} }`);
});
w('');
w(`        /// <summary>${at(THROWABLE, 'THROW_KEYS', false)} THROW_KEYS' hands (× height: forward, up, out to his side), twists and leans; their \`at\` are THROW's (ThrowableFns).</summary>`);
w('        public readonly double[][] ThrowHands =');
w('        {');
w(`            ${THROW_KEYS.map((_, i) => `new[] { ${numbers(throwKeys, `THROW_KEYS[${i}].hand`).join(', ')} }`).join(', ')},`);
w('        };');
w(`        public readonly double[] ThrowTwists = { ${THROW_KEYS.map((_, i) => throwKeys.num(`THROW_KEYS[${i}].twist`)).join(', ')} };`);
w(`        public readonly double[] ThrowLeans = { ${THROW_KEYS.map((_, i) => throwKeys.num(`THROW_KEYS[${i}].lean`)).join(', ')} };`);

// beltpistol.js
const drawn = source('DRAWN_FROM', { DRAWN_FROM: moduleConst(BELT, 'DRAWN_FROM').value });
const pointed = source('POINTED', { POINTED: moduleConst(BELT, 'POINTED').value });
w('');
w(`        /// <summary>${at(BELT, 'DRAWN_FROM', false)} DRAWN_FROM, :${lineOf(BELT, 'const POINTED = ')} POINTED (× height: forward, up, out to its side).</summary>`);
w(`        public readonly double[] DrawnFrom = { ${numbers(drawn, 'DRAWN_FROM').join(', ')} };`);
w(`        public readonly double[] Pointed = { ${numbers(pointed, 'POINTED').join(', ')} };`);

// the lookups
const saddle = source('SADDLE_SPREAD', SADDLE_SPREAD);
w('');
w(`        /// <summary>${at(RANGED, 'SADDLE_SPREAD')} \`SADDLE_SPREAD[gait]\`: null (undefined) for a gait it does not name.</summary>`);
w('        public static double? SaddleSpread(string gait)');
w('        {');
stringSwitch(w, '            ', 'gait', saddle.keys('').map((key) => [key, saddle.num(key)]), 'return null;');
w('        }');
const joint = source('BULLET_JOINT', BULLET_JOINT);
w('');
w(`        /// <summary>${at(RANGED, 'BULLET_JOINT')} \`BULLET_JOINT[part]\`: the joint a shattered limb bone gives way at; null (undefined) for any other part.</summary>`);
w('        public static string BulletJoint(string part)');
w('        {');
stringSwitch(w, '            ', 'part', joint.keys('').map((key) => [key, joint.str(key)]), 'return null;');
w('        }');
const CATCHES = moduleConst(NET, 'CATCHES').value;
if (!(CATCHES instanceof Set)) throw new Error('net.js CATCHES: not a Set');
const catches = source('CATCHES', { CATCHES: [...CATCHES] });
w('');
w(`        /// <summary>${at(NET, 'CATCHES', false)} \`CATCHES.has(key)\`: ${[...CATCHES].join(', ')}.</summary>`);
w('        public static bool NetCatches(string key)');
w('        {');
w('            switch (key)');
w('            {');
[...CATCHES].forEach((_, i) => {
  const key = catches.get(`CATCHES[${i}]`);
  if (typeof key !== 'string' || !/^[A-Za-z0-9_]+$/.test(key)) throw new Error(`CATCHES: ${JSON.stringify(key)}`);
  w(`                case "${key}":`);
});
w('                    return true;');
w('                default: return false;');
w('            }');
w('        }');
w('    }');

for (const lines of classes) for (const line of lines) w(line);

// The length of THROW_KEYS (ThrowableFns walks the keys by index).
w('');
w('    public static partial class ThrowableFns');
w('    {');
w(`        /// <summary>${at(THROWABLE, 'THROW_KEYS', false)} THROW_KEYS.length.</summary>`);
w(`        public const int ThrowKeyCount = ${int(THROW_KEYS.length)};`);
w('    }');
w('}');

// THROW_KEYS[i].at: THROW's times (ThrowableFns.ThrowKeyAt reads the tables' THROW), not numbers of this module's.
for (const s of sources) s.done(s === throwKeys ? Object.fromEntries(THROW_KEYS.map((_, i) => [`THROW_KEYS[${i}].at`, 'THROW\'s'])) : {});
if (!emit(GEN, 'Physics/ShotTables.g.cs', out.lines)) process.exit(1);
