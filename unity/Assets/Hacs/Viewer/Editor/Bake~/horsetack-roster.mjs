// The tack of every custom-battle horse (GV-UNITS N2), baked from the page's own builders, unchanged, through the hub's bake helpers
// (unity/Tools~/horsetackbake.mjs). The hub's bake (unity/Tools~/golden/horsetack.mjs) holds only the pilot fights' horses, keyed by the page's whole
// model key, which carries the horse's seed (horseview.js horseSeed, one of HORSE_LOOK.variety looks from the horse's id) and coat, so a custom battle's
// horse never matched. This bakes one model a look the tack can have, the seed and the coat left out.
//
//   node unity/Assets/Hacs/Viewer/Editor/Bake~/horsetack-roster.mjs    writes unity/Assets/Hacs/Viewer/Resources/hacs-horsetack-roster.bytes
//
// What depends on the seed and the coat (found from src/horsemesh.js buildHorseModel with the user's horse model, `base`, and checked below on every
// roster look, every coat of its breed and every seed): nothing of the tack's or the bard's geometry, nor their colours. Only the hair:
//   - the forelock (head) and the standing ridge (neck) are coat.mane (or 0.8 of it): horseCoat(hex, seed) (a chestnut is flaxen by its seed);
//   - the rig's mane (its side, each tuft's length, width and phase: horseRandom(seed * 31 + 7)) and its colours.
// So a model here is a template: each soft piece carries which of its vertices are hair (0 none, 1 coat.mane, 2 coat.mane * 0.8), and the mane's
// numbers hold what the seed's draws multiply (side 0, each tuft's length build.mane.length, width and phase 0). The viewer (TackFile.Derive) puts the
// horse's own coat and seed in, as the page's lines do.
// The looks: every (breed, barding, plate style) a custom-battle unit rides (custombattle.js customUnitsOf, each unit's men, on horse; the unit editor's
// kits reach no other), with and without a caparison where horseCaparison can give one. The corner: horsemesh.js has two cloths (`dyed`: blue for a blue
// corner, else red); the template is red, and each piece lists the vertices whose colour the blue cloth changes with their blue colour.
// A caparison's trapper (horsemesh.js rig.trapper, hung by horseview.js horseTrapper) is added as a soft body piece, tile 'trapper', at its rest (the
// columns hanging straight, an even hem), white: the viewer colours it (trapperPiece).
//
// HHTK version 2 = version 1 (horsetackbake.mjs) and, after each piece's indices, u8 hasHair and (hasHair) u8 hair[vertices], then u32 blues and
// each blue: u16 vertex, f32 r, g, b. Flags bit 8: a template.

import { writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';

const worktree = join(new URL('.', import.meta.url).pathname, '..', '..', '..', '..', '..', '..');
const bake = await import(pathToFileURL(join(worktree, 'unity', 'Tools~', 'horsetackbake.mjs')).href);
const load = (path) => import(pathToFileURL(join(worktree, path)).href);
const hm = await load('src/horsemesh.js');
const { HORSES, isMounted, mountOf } = await load('src/horses.js');
const cb = await load('src/custombattle.js');
const page = await bake.pageFunctions();

const OUT = join(worktree, 'unity', 'Assets', 'Hacs', 'Viewer', 'Resources', 'hacs-horsetack-roster.bytes');
const CORNERS = ['red', 'blue'];
// The template's coat and seed, and a second coat whose mane differs in every channel (to find the hair's vertices).
const COAT = '#5a3a22';
const OTHER = '#8a8a86';
const SEED = 1;
const MEN = 12;

// ---- The looks the roster rides --------------------------------------------------------------------------------------------------------

function rosterLooks() {
  const looks = new Map();
  for (const faction of cb.customFactions()) {
    for (const unit of cb.customUnitsOf(faction.key)) {
      if (!unit.mounted) continue;
      for (let i = 0; i < MEN; i += 1) {
        const inputs = unit.make(i);
        if (!isMounted(inputs)) continue;
        const mount = mountOf(inputs);
        if (!mount || !HORSES[mount.breed]) continue; // (a robot dog has no tack)
        const style = mount.barding === 'plate' ? mount.finish?.style ?? 'plain' : null;
        const key = `${mount.breed}|${mount.barding}|${style ?? '-'}`;
        if (!looks.has(key)) looks.set(key, { breed: mount.breed, barding: mount.barding, style, units: [] });
        const look = looks.get(key);
        if (look.units.length < 3 && !look.units.includes(unit.id)) look.units.push(unit.id);
      }
    }
  }
  return [...looks.values()].sort((a, b) => `${a.breed}|${a.barding}|${a.style}`.localeCompare(`${b.breed}|${b.barding}|${b.style}`));
}

/** horseview.js horseCaparison's say for a horse of this look whose record names none, over every seed: which values it can take. */
function caparisonsOf(look) {
  const can = new Set();
  for (let seed = 1; seed <= 12; seed += 1) can.add(page.horseCaparison({ breed: look.breed, barding: look.barding }, seed));
  return [...can];
}

/** The seedless key (TackFile.SeedlessKeyOf). */
export const seedlessKey = (breed, barding, style, caparison) => [breed, barding, style ?? '-', caparison ? 'c' : '-', 'seedless'].join('|');

// ---- A model, built as horseview.js horseModelFor builds it ------------------------------------------------------------------------------

function build(look, coat, seed, caparison, corner) {
  const spec = { breed: look.breed, barding: look.barding, style: look.style, coat, seed, caparison, detail: 'full', withers: HORSES[look.breed].withers, corner, base: page.HORSE_LOOK.base };
  const model = hm.buildHorseModel(spec);
  return { spec, model, pieces: bake.piecesOf(model, page), numbers: bake.numbersOf(model.rig) };
}

const f32 = Math.fround;

/** Each piece's hair codes, from the template and the same look in another coat (null where a piece has no hair). */
function hairOf(template, other) {
  const mane = template.model.rig.coat.mane;
  const maneOther = other.model.rig.coat.mane;
  return template.pieces.map((piece, p) => {
    const a = piece.colours;
    const b = other.pieces[p].colours;
    if (a.length !== b.length) throw new Error('the pieces differ between coats');
    const codes = new Uint8Array(a.length / 3);
    let any = false;
    for (let v = 0; v < codes.length; v += 1) {
      if (a[v * 3] === b[v * 3] && a[v * 3 + 1] === b[v * 3 + 1] && a[v * 3 + 2] === b[v * 3 + 2]) continue;
      const code = [1, 0.8].findIndex((s) => [0, 1, 2].every((c) => a[v * 3 + c] === f32(s === 1 ? mane[c] : mane[c] * s) && b[v * 3 + c] === f32(s === 1 ? maneOther[c] : maneOther[c] * s)));
      if (code < 0) throw new Error(`piece ${p} vertex ${v}: a colour that follows the coat but is not its mane's`);
      codes[v] = code + 1;
      any = true;
    }
    return any ? codes : null;
  });
}

/** Each piece's vertices the blue cloth recolours ([vertex, r, g, b]), from the red template and the blue model (the geometry must be the same). */
function bluesOf(red, blue) {
  if (red.pieces.length !== blue.pieces.length) throw new Error('the corners differ in pieces');
  return red.pieces.map((piece, p) => {
    const other = blue.pieces[p];
    if (!same(piece.positions, other.positions) || !same(piece.indices, other.indices)) throw new Error(`piece ${p}: the corner changes its geometry`);
    const a = Float32Array.from(piece.colours);
    const b = Float32Array.from(other.colours);
    const out = [];
    for (let v = 0; v < a.length / 3; v += 1) if (a[v * 3] !== b[v * 3] || a[v * 3 + 1] !== b[v * 3 + 1] || a[v * 3 + 2] !== b[v * 3 + 2]) out.push([v, b[v * 3], b[v * 3 + 1], b[v * 3 + 2]]);
    return out;
  });
}

/** The template's numbers: the mane's side and the tufts' draws taken out (what TackFile.Derive multiplies). */
function templateNumbers(numbers, model) {
  const out = numbers.slice();
  const tufts = out[33];
  out[25] = 0;
  for (let k = 0; k < tufts; k += 1) {
    out[34 + k * 8 + 5] = model.build.mane.length;
    out[34 + k * 8 + 6] = 0;
    out[34 + k * 8 + 7] = 0;
  }
  return out;
}

/** What TackFile.Derive does, in JS: the template made the horse of `coat` and `seed`. */
function derive(template, hair, blues, numbers, coat, seed, corner) {
  const c = hm.horseCoat(coat, seed);
  const random = hm.horseRandom(seed * 31 + 7);
  const out = numbers.slice();
  const W = out[0];
  out[25] = random() < 0.5 ? 1 : -1;
  for (let k = 0; k < out[33]; k += 1) {
    const at = 34 + k * 8;
    const ml = out[at + 5];
    out[at + 5] = (0.75 + 0.55 * random()) * ml * (k === 0 ? 0.6 : 1) * W;
    out[at + 6] = (0.075 + 0.025 * random()) * W;
    out[at + 7] = k * 0.7 + random();
  }
  for (let k = 0; k < 3; k += 1) { out[27 + k] = c.mane[k]; out[30 + k] = c.mane[k]; }
  const colours = template.pieces.map((piece, p) => {
    const codes = hair[p];
    const next = Float32Array.from(piece.colours);
    if (codes) for (let v = 0; v < codes.length; v += 1) if (codes[v]) for (let k = 0; k < 3; k += 1) next[v * 3 + k] = codes[v] === 1 ? c.mane[k] : c.mane[k] * 0.8;
    if (corner === 'blue') for (const [v, r, g, b] of blues[p]) next.set([r, g, b], v * 3);
    return next;
  });
  return { numbers: out, colours };
}

const same = (a, b) => {
  if (a === b) return true;
  if (!a || !b || a.length !== b.length) return false;
  for (let k = 0; k < a.length; k += 1) if (a[k] !== b[k]) return false;
  return true;
};

/** Check the template against the page's own model of every coat and seed: the geometry the same, the colours and numbers as derived. */
function check(look, template, hair, blues, numbers, caparison) {
  let checked = 0;
  for (const corner of CORNERS) for (const coat of HORSES[look.breed].coats) {
    for (let seed = 1; seed <= 12; seed += 1) {
      const real = build(look, coat, seed, caparison, corner);
      const got = derive(template, hair, blues, numbers, coat, seed, corner);
      const what = `${look.breed}/${look.barding}/${look.style} ${coat} seed ${seed} ${corner}${caparison ? ' caparison' : ''}`;
      if (real.pieces.length !== template.pieces.length) throw new Error(`${what}: ${real.pieces.length} pieces, the template ${template.pieces.length}`);
      real.pieces.forEach((piece, p) => {
        const t = template.pieces[p];
        if (piece.part !== t.part || piece.kind !== t.kind || piece.tile !== t.tile) throw new Error(`${what}: piece ${p} is another piece`);
        if (!same(piece.positions, t.positions) || !same(piece.normals, t.normals) || !same(piece.uvs, t.uvs) || !same(piece.indices, t.indices)) throw new Error(`${what}: piece ${p}'s geometry depends on the seed or the coat`);
        if (!same(Float32Array.from(piece.colours), got.colours[p])) throw new Error(`${what}: piece ${p}'s colours are not the template's with the horse's mane`);
      });
      if (real.numbers.length !== got.numbers.length) throw new Error(`${what}: numbers`);
      real.numbers.forEach((v, k) => { if (Math.abs(v - got.numbers[k]) > 1e-12 * Math.max(1, Math.abs(v))) throw new Error(`${what}: number ${k} ${v} derived ${got.numbers[k]}`); });
      checked += 1;
    }
  }
  return checked;
}

// ---- The trapper, at rest ------------------------------------------------------------------------------------------------------------

/**
 * horseview.js horseTrapper's cloth with each column at its rest (pivot, then its links), as a soft body piece (tile 'trapper') facing out on both
 * sides. Two departures from the page, which swings the cloth: the hem is levelled (the page's alternating column drops read, at rest, as a jagged
 * hem, not folds), and the cloth is white with only the page's fold shade (0.92 / 1 a column), no gold hem: the viewer colours it (the rider's own cloth,
 * else the corner's dye) as one solid cloth.
 */
function trapperPiece(rig) {
  const t = rig.trapper;
  const rows = t.links + 1;
  const positions = new Float32Array(t.vertices * 3);
  // (the hem levelled: on each side, each column's links stretched so its last one ends at the side's mean hem height)
  const hems = [0, 0];
  t.hung.forEach((column, index) => { hems[Math.floor(index / t.columns)] += column.rest[column.rest.length - 1][1] / t.columns; });
  t.hung.forEach((column, index) => {
    const hem = column.rest[column.rest.length - 1][1];
    const stretch = (column.pivot[1] - hems[Math.floor(index / t.columns)]) / (column.pivot[1] - hem);
    [column.pivot, ...column.rest].forEach((q, row) => positions.set([q[0], column.pivot[1] + (q[1] - column.pivot[1]) * stretch, q[2]], (index * rows + row) * 3));
  });
  const colours = new Float32Array(t.vertices * 3);
  t.hung.forEach((column, index) => {
    const tone = 0.92 + 0.08 * ((index % t.columns) % 2);
    for (let row = 0; row < rows; row += 1) colours.fill(tone, (index * rows + row) * 3, (index * rows + row) * 3 + 3);
  });
  // (The page draws it from both sides; one face here, wound so it faces away from the horse on either side.)
  const indices = Uint16Array.from(t.indices);
  const half = indices.length / 2;
  for (let k = half; k < indices.length; k += 3) { const s = indices[k + 1]; indices[k + 1] = indices[k + 2]; indices[k + 2] = s; }
  const normals = new Float32Array(t.vertices * 3);
  for (let k = 0; k < indices.length; k += 3) {
    const [a, b, c] = [indices[k], indices[k + 1], indices[k + 2]];
    const e1 = [0, 1, 2].map((i) => positions[b * 3 + i] - positions[a * 3 + i]);
    const e2 = [0, 1, 2].map((i) => positions[c * 3 + i] - positions[a * 3 + i]);
    const n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]];
    for (const v of [a, b, c]) for (let i = 0; i < 3; i += 1) normals[v * 3 + i] += n[i];
  }
  for (let v = 0; v < t.vertices; v += 1) {
    const l = Math.hypot(normals[v * 3], normals[v * 3 + 1], normals[v * 3 + 2]) || 1;
    for (let i = 0; i < 3; i += 1) normals[v * 3 + i] /= l;
  }
  // (each side's normals point away from the horse's middle)
  for (let v = 0; v < t.vertices; v += 1) if (Math.sign(normals[v * 3 + 2]) !== Math.sign(positions[v * 3 + 2])) throw new Error('a trapper normal faces the horse');
  return { part: bake.PARTS.indexOf('body'), kind: bake.KINDS.indexOf('soft'), tile: 'trapper', positions, normals, colours, uvs: null, indices };
}

// ---- Encode (HHTK v2) ------------------------------------------------------------------------------------------------------------------

function encode(models) {
  const chunks = [];
  const u8 = (v) => Buffer.from([v]);
  const u16 = (v) => { const b = Buffer.alloc(2); b.writeUInt16LE(v); return b; };
  const u32 = (v) => { const b = Buffer.alloc(4); b.writeUInt32LE(v); return b; };
  const f64s = (values) => { const b = Buffer.alloc(values.length * 8); values.forEach((v, k) => b.writeDoubleLE(v, k * 8)); return b; };
  const typed = (array) => Buffer.from(array.buffer, array.byteOffset, array.byteLength);
  chunks.push(Buffer.from('HHTK', 'latin1'), u32(2), u32(models.length));
  for (const m of models) {
    const key = Buffer.from(m.key, 'utf8');
    chunks.push(u16(key.length), key, u8(m.flags), u16(m.numbers.length), f64s(m.numbers), u16(m.pieces.length));
    m.pieces.forEach((p, k) => {
      const tile = Buffer.from(p.tile, 'utf8');
      const vertices = p.positions.length / 3;
      if (vertices > 65535) throw new Error(`${m.key}: a piece of ${vertices} vertices`);
      chunks.push(u8(p.part), u8(p.kind), u8(tile.length), tile, u32(vertices), u32(p.indices.length), u8(p.uvs ? 1 : 0), typed(Float32Array.from(p.positions)), typed(Float32Array.from(p.normals)), typed(Float32Array.from(p.colours)));
      if (p.uvs) chunks.push(typed(Float32Array.from(p.uvs)));
      chunks.push(typed(Uint16Array.from(p.indices)));
      const hair = m.hair[k];
      chunks.push(u8(hair ? 1 : 0));
      if (hair) chunks.push(Buffer.from(hair));
      const blues = m.blues[k];
      chunks.push(u32(blues.length));
      for (const [v, r, g, b] of blues) { const e = Buffer.alloc(14); e.writeUInt16LE(v, 0); e.writeFloatLE(r, 2); e.writeFloatLE(g, 6); e.writeFloatLE(b, 10); chunks.push(e); }
    });
  }
  return Buffer.concat(chunks);
}

// ---- Run --------------------------------------------------------------------------------------------------------------------------------

const clock = Date.now();
const looks = rosterLooks();
const models = [];
let checked = 0;
for (const look of looks) {
  for (const caparison of caparisonsOf(look)) {
    const template = build(look, COAT, SEED, caparison, 'red');
    const blueModel = build(look, COAT, SEED, caparison, 'blue');
    const hair = hairOf(template, build(look, OTHER, SEED, caparison, 'red'));
    const blues = bluesOf(template, blueModel);
    const numbers = templateNumbers(template.numbers, template.model);
    checked += check(look, template, hair, blues, numbers, caparison);
    const pieces = [...template.pieces];
    const hairs = [...hair];
    const blueLists = [...blues];
    if (template.model.rig.trapper) {
      const red = trapperPiece(template.model.rig);
      const blue = trapperPiece(blueModel.model.rig);
      pieces.push(red);
      hairs.push(null);
      blueLists.push(bluesOf({ pieces: [red] }, { pieces: [blue] })[0]);
    }
    const rig = template.model.rig;
    const flags = (rig.maneHidden ? 1 : 0) | (rig.trapper ? 2 : 0) | (caparison ? 4 : 0) | 8;
    models.push({ key: seedlessKey(look.breed, look.barding, look.style, caparison), flags, numbers, pieces, hair: hairs, blues: blueLists });
  }
  console.log(`${look.breed}/${look.barding}/${look.style ?? '-'}: ${look.units.join(', ')}`);
}
const bytes = encode(models);
writeFileSync(OUT, bytes);
console.log(`${models.length} models of ${looks.length} looks, ${checked} page models checked against them, ${bytes.length} bytes, ${Date.now() - clock} ms -> ${OUT}`);
