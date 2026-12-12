// T2 (DESIGN-TERRAIN.md section 2): the procedural producer of a place's height field (.hland).
//   node unity/Tools~/gen-land.mjs [--check] [--stats] [place ...]
// Reads Tools~/land/<place>.json (the recipe) and writes, deterministically (same recipe, same bytes):
//   unity/Assets/Hacs/Sim/Core/Content/Land/<place>.hland        the field (Physics/LandField.cs reads it)
//   unity/Assets/Hacs/Sim/Core/Content/Land/<place>.hland.json   the recipe's hash, the file's hash, the grade statistics
//   unity/Assets/Hacs/Sim/Core/Content/Places/PlaceLandTables.g.cs   the place -> file/floor table (all recipes)
// --check regenerates all of it in memory and compares it with the checked-in bytes (exit 1 on any difference).
// Determinism: integer-hash value noise, + - * / and Math.sin (V8's port of fdlibm, the same on every platform node runs on; the grade statistics also use Math.hypot, rounded to 5 places), loops in a fixed order, no Date or Math.random.
//
// Format (little-endian), as LandField.cs: "HLND", u32 version 1, u32 nu, u32 nv, f64 cell, f64 originX, f64 originZ, f64 range, f64 zero,
// then ushort[(nu+1)*(nv+1)] row-major (i + j*(nu+1)). Height = h16 * (range / 65535) - zero.
//
// Recipe: { place, file, seed, cell, origin:[x,z], cells:[nu,nv], floor:{halfX,halfZ} (the fought rectangle: its mean is height 0 and its grades
// are the ones judged), edgeBlend (cells: the outer ring is brought to 0 so the field meets the flat beyond it), erosion:{talus,passes},
// layers:[...] }. Layers add (metres, before the zone's mean is taken off):
//   tilt     { axis:"x"|"z", perMetre, clamp? }        a plane, held level beyond |axis| = clamp (perMetre > 0 rises toward +axis)
//   furrows  { along:"x"|"z", wavelength, amplitude }  rig and furrow: a sine across the rows, faded in over the floor
//   rolls    { wavelength, octaves, amplitude }        value-noise fbm, zero-mean-ish low rolls
//   hollows  { count, radius, depth }                  shallow wet hollows scattered over the floor (a smooth bump, depth negative = lower)
//   bank     { axis:"x"|"z", from, to, height }        land rising beyond the floor: smoothstep from |axis|=from to |axis|=to, up to height
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { writeGeneratedFile } from './genfile.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const recipeDir = path.join(here, 'land');
const landDir = path.join(here, '..', 'Assets', 'Hacs', 'Sim', 'Core', 'Content', 'Land');
const tableFile = path.join(here, '..', 'Assets', 'Hacs', 'Sim', 'Core', 'Content', 'Places', 'PlaceLandTables.g.cs');

const sha256 = (b) => crypto.createHash('sha256').update(b).digest('hex');
const smooth = (t) => { t = Math.min(1, Math.max(0, t)); return t * t * (3 - 2 * t); };

// ---- noise: a lattice hash, no state ------------------------------------------------------------------------------------------------------
function hash2(seed, ix, iz) {
  let h = (Math.imul(ix, 0x27d4eb2d) ^ Math.imul(iz, 0x165667b1) ^ Math.imul(seed, 0x9e3779b1)) | 0;
  h = Math.imul(h ^ (h >>> 15), 0x85ebca6b);
  h = Math.imul(h ^ (h >>> 13), 0xc2b2ae35);
  h ^= h >>> 16;
  return (h >>> 0) / 4294967296; // [0, 1)
}
function valueNoise(seed, x, z) {
  const ix = Math.floor(x), iz = Math.floor(z);
  const fx = smooth(x - ix), fz = smooth(z - iz);
  const a = hash2(seed, ix, iz), b = hash2(seed, ix + 1, iz), c = hash2(seed, ix, iz + 1), d = hash2(seed, ix + 1, iz + 1);
  return (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fz; // [0, 1)
}
function fbm(seed, x, z, octaves) {
  let sum = 0, amp = 1, norm = 0, f = 1;
  for (let o = 0; o < octaves; o++) { sum += (valueNoise(seed + o * 101, x * f, z * f) * 2 - 1) * amp; norm += amp; amp *= 0.5; f *= 2; }
  return sum / norm; // about [-1, 1]
}

// ---- the field -----------------------------------------------------------------------------------------------------------------------------
function build(recipe) {
  const [nu, nv] = recipe.cells, cell = recipe.cell, [ox, oz] = recipe.origin;
  const row = nu + 1, count = row * (nv + 1);
  const h = new Float64Array(count);
  const { halfX, halfZ } = recipe.floor;
  // Hollow centres: seeded, over the floor, by the same lattice hash.
  const hollows = [];
  for (const layer of recipe.layers) if (layer.kind === 'hollows') {
    for (let k = 0; k < layer.count; k++) hollows.push({ x: (hash2(recipe.seed + 7, k, 1) * 2 - 1) * halfX, z: (hash2(recipe.seed + 7, k, 2) * 2 - 1) * halfZ, r: layer.radius, d: layer.depth });
  }
  for (let j = 0; j <= nv; j++) for (let i = 0; i <= nu; i++) {
    const x = ox + i * cell, z = oz + j * cell;
    let v = 0;
    for (const layer of recipe.layers) {
      switch (layer.kind) {
        case 'tilt': { const a = layer.axis === 'x' ? x : z, c = layer.clamp ?? Infinity; v += layer.perMetre * Math.min(c, Math.max(-c, a)); break; }
        case 'furrows': {
          const across = layer.along === 'x' ? z : x;
          const fade = smooth(1 - Math.max(Math.abs(x) / (halfX + 20), Math.abs(z) / (halfZ + 20)));
          v += layer.amplitude * Math.sin((across / layer.wavelength) * 2 * Math.PI) * fade; break;
        }
        case 'rolls': v += layer.amplitude * fbm(recipe.seed, x / layer.wavelength, z / layer.wavelength, layer.octaves); break;
        case 'bank': {
          const a = Math.abs(layer.axis === 'x' ? x : z);
          v += layer.height * smooth((a - layer.from) / (layer.to - layer.from)); break;
        }
        case 'hollows': break;
        default: throw new Error('gen-land: unknown layer ' + layer.kind);
      }
    }
    for (const hol of hollows) {
      const d2 = ((x - hol.x) ** 2 + (z - hol.z) ** 2) / (hol.r * hol.r);
      if (d2 < 1) v += hol.d * (1 - d2) * (1 - d2);
    }
    h[i + j * row] = v;
  }
  // The zone's mean is height 0 (EnvLie's mean taken off): the fought rectangle's corner samples.
  let sum = 0, n = 0;
  for (let j = 0; j <= nv; j++) for (let i = 0; i <= nu; i++) {
    const x = ox + i * cell, z = oz + j * cell;
    if (Math.abs(x) <= halfX && Math.abs(z) <= halfZ) { sum += h[i + j * row]; n++; }
  }
  const mean = sum / n;
  for (let k = 0; k < count; k++) h[k] -= mean;
  // The outer ring comes to 0 (ReliefAt is 0 outside the box).
  const blend = recipe.edgeBlend;
  for (let j = 0; j <= nv; j++) for (let i = 0; i <= nu; i++) {
    const d = Math.min(i, j, nu - i, nv - j);
    h[i + j * row] *= smooth(d / blend);
  }
  // Thermal erosion: where a neighbour is steeper than the talus, a quarter of the excess moves down it (Jacobi, fixed order), outside the floor
  // only (the fought ground keeps its recipe) and never at the ring.
  const { talus, passes } = recipe.erosion;
  const dirs = [[1, 0], [-1, 0], [0, 1], [0, -1]];
  for (let p = 0; p < passes; p++) {
    const delta = new Float64Array(count);
    for (let j = 1; j < nv; j++) for (let i = 1; i < nu; i++) {
      const x = ox + i * cell, z = oz + j * cell;
      if (Math.abs(x) <= halfX + 4 && Math.abs(z) <= halfZ + 4) continue;
      const k = i + j * row;
      for (const [di, dj] of dirs) {
        const m = k + di + dj * row;
        const diff = h[k] - h[m];
        if (diff > talus * cell) { const move = (diff - talus * cell) / 4; delta[k] -= move; delta[m] += move; }
      }
    }
    for (let k = 0; k < count; k++) h[k] += delta[k];
  }
  return { h, nu, nv, cell, ox, oz };
}

function encode(recipe, f) {
  const { h, nu, nv } = f;
  let lo = Infinity, hi = -Infinity;
  for (const v of h) { if (v < lo) lo = v; if (v > hi) hi = v; }
  const range = Math.ceil((hi - lo) * 1000 + 1) / 1000; // whole millimetres, a little over
  const step = range / 65535;
  const samples = new Uint16Array(h.length);
  for (let k = 0; k < h.length; k++) samples[k] = Math.min(65535, Math.max(0, Math.round((h[k] - lo) / step)));
  // zero: the dequantised zone's mean, so the stored height's mean over the zone is 0 to within rounding.
  const { halfX, halfZ } = recipe.floor;
  const row = nu + 1;
  let sum = 0, n = 0;
  for (let j = 0; j <= nv; j++) for (let i = 0; i <= nu; i++) {
    const x = f.ox + i * f.cell, z = f.oz + j * f.cell;
    if (Math.abs(x) <= halfX && Math.abs(z) <= halfZ) { sum += samples[i + j * row] * step; n++; }
  }
  const zero = sum / n;
  const bytes = Buffer.alloc(56 + samples.length * 2);
  bytes.write('HLND', 0, 'ascii');
  bytes.writeUInt32LE(1, 4); bytes.writeUInt32LE(nu, 8); bytes.writeUInt32LE(nv, 12);
  bytes.writeDoubleLE(f.cell, 16); bytes.writeDoubleLE(f.ox, 24); bytes.writeDoubleLE(f.oz, 32);
  bytes.writeDoubleLE(range, 40); bytes.writeDoubleLE(zero, 48);
  for (let k = 0; k < samples.length; k++) bytes.writeUInt16LE(samples[k], 56 + 2 * k);
  return { bytes, samples, range, zero, step };
}

// ---- the grade statistics, from the stored (dequantised) heights, as the sim reads them (two triangles a cell) ------------------------------
function stats(recipe, f, enc) {
  const { nu, nv, cell } = f, row = nu + 1;
  const H = (i, j) => enc.samples[i + j * row] * enc.step - enc.zero;
  const { halfX, halfZ } = recipe.floor;
  const grades = [], fought = [];
  for (let j = 0; j < nv; j++) for (let i = 0; i < nu; i++) {
    const h00 = H(i, j), h10 = H(i + 1, j), h01 = H(i, j + 1), h11 = H(i + 1, j + 1);
    // lower triangle (a >= b): gradient (h10-h00, h11-h10)/cell; upper: (h11-h01, h01-h00)/cell.
    const g1 = Math.hypot(h10 - h00, h11 - h10) / cell, g2 = Math.hypot(h11 - h01, h01 - h00) / cell;
    const g = Math.max(g1, g2);
    grades.push(g);
    const cx = f.ox + (i + 0.5) * cell, cz = f.oz + (j + 0.5) * cell;
    if (Math.abs(cx) <= halfX && Math.abs(cz) <= halfZ) fought.push(g);
  }
  const summary = (a) => {
    const s = [...a].sort((x, y) => x - y);
    const q = (p) => s[Math.min(s.length - 1, Math.floor(p * s.length))];
    const max = s[s.length - 1];
    const share = (t) => +(s.filter((g) => g > t).length / s.length).toFixed(6);
    return {
      cells: s.length, max: +max.toFixed(5), p50: +q(0.5).toFixed(5), p95: +q(0.95).toFixed(5),
      shareOfCellsAtTheSteepest: +(s.filter((g) => g >= 0.9 * max).length / s.length).toFixed(6), // cells within 90% of the steepest grade
      shareAbove5: share(0.05), shareAbove10: share(0.10), shareAbove15: share(0.15), shareAbove30: share(0.30),
    };
  };
  let lo = Infinity, hi = -Infinity;
  for (let k = 0; k < enc.samples.length; k++) { const v = enc.samples[k] * enc.step - enc.zero; if (v < lo) lo = v; if (v > hi) hi = v; }
  let zs = 0, zn = 0;
  for (let j = 0; j <= nv; j++) for (let i = 0; i <= nu; i++) {
    const x = f.ox + i * cell, z = f.oz + j * cell;
    if (Math.abs(x) <= halfX && Math.abs(z) <= halfZ) { zs += H(i, j); zn++; }
  }
  return { fought: summary(fought), whole: summary(grades), heightMin: +lo.toFixed(4), heightMax: +hi.toFixed(4), zoneMean: +(zs / zn).toExponential(3) };
}

// ---- outputs -------------------------------------------------------------------------------------------------------------------------------
function produce(place) {
  const recipeText = fs.readFileSync(path.join(recipeDir, place + '.json'), 'utf8');
  const recipe = JSON.parse(recipeText);
  const f = build(recipe);
  const enc = encode(recipe, f);
  const st = stats(recipe, f, enc);
  const side = { place, recipe: 'land/' + place + '.json', recipeSha256: sha256(recipeText), file: recipe.file, bytes: enc.bytes.length, sha256: sha256(enc.bytes), range: enc.range, zero: enc.zero, grades: st };
  return { recipe, bytes: enc.bytes, side: JSON.stringify(side, null, 2) + '\n', st };
}

function table(recipes) {
  // No static state and no Dictionary (the architecture scan): a switch, and the places as a fresh array.
  const cases = recipes.map((r) => `                case "${r.place}": return new PlaceLandRow { File = "${r.file}", HalfX = ${r.floor.halfX}, HalfZ = ${r.floor.halfZ}, Slopes = ${r.slopes ? 'true' : 'false'} };`);
  return `// <auto-generated>
// Generated by unity/Tools~/gen-land.mjs from Tools~/land/*.json: do not edit; rerun the script.
// </auto-generated>
namespace Hacs.Content
{
    public sealed partial class PlaceLandTables
    {
        /// <summary>The row of a place that has a land file, else null.</summary>
        public static PlaceLandRow RowOf(string place)
        {
            switch (place)
            {
${cases.join('\n')}
                default: return null;
            }
        }

        /// <summary>The places that have a land file (a fresh array).</summary>
        public static string[] Places() => new string[] { ${recipes.map((r) => '"' + r.place + '"').join(', ')} };
    }
}
`;
}

const args = process.argv.slice(2);
const check = args.includes('--check');
const places = fs.readdirSync(recipeDir).filter((n) => n.endsWith('.json')).map((n) => n.slice(0, -5)).sort();
const made = places.map(produce);
const tableText = table(made.map((m) => m.recipe));
if (args.includes('--stats') || !check) for (const m of made) console.log(m.recipe.place, JSON.stringify(m.st));

// The table is a text file (checkout line endings follow core.autocrlf, as every generator's: genfile.mjs); the field and its sidecar are
// byte-exact (.gitattributes: -text).
let bad = 0;
if (!writeGeneratedFile(tableFile, tableText, { generator: 'gen-land.mjs', label: path.relative(path.join(here, '..'), tableFile) })) bad++;
const files = [];
for (const m of made) {
  files.push([path.join(landDir, m.recipe.file), m.bytes]);
  files.push([path.join(landDir, m.recipe.file + '.json'), Buffer.from(m.side)]);
}
for (const [file, bytes] of files) {
  if (check) {
    if (!fs.existsSync(file) || !fs.readFileSync(file).equals(bytes)) { console.error('gen-land --check: ' + path.relative(path.join(here, '..'), file) + ' differs'); bad++; }
  } else {
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, bytes);
  }
}
if (check) { console.log(bad ? 'gen-land --check: ' + bad + ' file(s) differ' : 'gen-land --check: ' + (files.length + 1) + ' files equal (' + places.join(', ') + ')'); process.exit(bad ? 1 : 0); }
