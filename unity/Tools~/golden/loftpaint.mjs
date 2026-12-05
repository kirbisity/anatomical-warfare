// The golden of slice G4-W1c (paint and split: unity/Assets/Hacs/Viewer/Armour/Loft/Paint*.cs, Split*.cs): the page's own functions that
// choose a lofted armour's colours and tiles, on many inputs, so the C# is held to the JS beyond the two duel men (whose paint and split are
// in loftarmour.json). Node 22, no change to src/.
//
//   node unity/Tools~/golden/loftpaint.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/loftpaint.json
//   node unity/Tools~/golden/loftpaint.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)
//
// What is run: detailmaps.js (detailKindOf, tileSize, isLacedTile, armourTileOf, measureRings, tileUv, wholeUv, stripUv, plateUvAt, clothCellOf,
// metalClothCell, clothUvAt, clothMaterialOf), armourkinds.js pieceMaterial (on every object in ARMOR_KINDS), clothwear.js clothWearOf, and
// wardrobe.js dressFor + roleColors for the first designs of every outfit (on three.js r128's Color, written out in threelite.mjs).
// A double is written as its 16 hex digits of bits. Deterministic.

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { bits, load, root } from './run.mjs';
import { makeDocument, makeThree, R128Color } from '../threelite.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'loftpaint.json');

const { loadSource } = await import('../probe/corpus.mjs');
await loadSource();
globalThis.THREE = { ...makeThree(), Color: R128Color };
globalThis.document = makeDocument();

const detail = await load('src/detailmaps.js');
const kinds = await load('src/armourkinds.js');
const outfits = await load('src/outfits.js');
const wardrobe = await load('src/wardrobe.js');
const clothwear = await load('src/clothwear.js');

const hex = (x) => bits(x);
let seed = 20260105;
const rnd = () => ((seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0) / 4294967296);

// ---- detailKindOf, clothCellOf, metalClothCell, tileSize
const us = [];
for (const spec of Object.values(detail.DETAIL_ARMOUR)) for (const d of [0, 0.3, 0.49, 0.5, 1.2, 7.9, 24.9, -0.2]) us.push(spec.band + d);
us.push(-5000, -0.001, 0, 0.5, 1, 49.999, 50, 50.1, 99, 150, 250, 3000.5, 2650, 2349.9, 1e6);
for (let i = 0; i < 60; i += 1) us.push((rnd() - 0.2) * 2600);
const detailKinds = us.map((u) => ({ u: hex(u), kind: detail.detailKindOf(u) ?? '' }));
const cloth = [];
for (let i = 0; i < 160; i += 1) {
  const u = i < 8 ? [-0.001, 0, 0.5, -1, -999.9, -1000, -7999, -8000][i] : -rnd() * 9000;
  const v = i < 12 ? [0, 1, 999.9, 1000, 7000, 7999, -5, 0.5, 63000, 2500.25, 3999.99, 4000][i % 12] : rnd() * 8200;
  const cell = detail.clothCellOf(u, v);
  cloth.push({ u: hex(u), v: hex(v), cell: cell === null ? -1 : cell });
}
const metalCells = Array.from({ length: 70 }, (_, cell) => detail.metalClothCell(cell));
const tiles = Object.keys(detail.DETAIL_ARMOUR).map((kind) => ({ kind, size: detail.tileSize(kind).map(hex), laced: detail.isLacedTile(kind) }));

// ---- armourTileOf over every armour kind
const kindNames = [...new Set([...Object.keys(detail.ARMOUR_COVERAGE), ...Object.keys(detail.ARMOUR_TILES), ...Object.keys(kinds.ARMOR_KINDS), 'nothing'])];
const materials = [null, 'steel', 'mail', 'armor', 'pad', 'kozane', 'lamellae', 'scales', 'studded', 'boned', 'cloth'];
const slots = [null, 'trunk', 'skirt', 'upperArm', 'forearm', 'knee', 'thigh', 'shin'];
const armourTile = [];
for (const kind of kindNames) for (const material of materials) for (const slot of slots) {
  armourTile.push([kind, material ?? '', slot ?? '', detail.armourTileOf(kind, material, slot) ?? '']);
}

// ---- ring runs: measureRings, tileUv, wholeUv, stripUv, plateUvAt, clothUvAt
const ringRuns = [];
for (let run = 0; run < 48; run += 1) {
  const count = 2 + Math.floor(rnd() * 8);
  const up = run % 3 === 0;
  const rings = [];
  let y = rnd();
  for (let i = 0; i < count; i += 1) {
    y += (up ? 1 : -1) * (0.02 + rnd() * 0.12);
    rings.push({ center: [(rnd() - 0.5) * 0.1, y, (rnd() - 0.5) * 0.1], depth: 0.05 + rnd() * 0.12, width: 0.08 + rnd() * 0.2 });
  }
  const inflate = 0.9 + rnd() * 0.4;
  const measure = detail.measureRings(rings, inflate);
  const entry = {
    rings: rings.flatMap((ring) => [...ring.center, ring.depth, ring.width].map(hex)),
    inflate: hex(inflate),
    girth: hex(measure.girth), along: measure.along.map(hex), length: hex(measure.length), rising: measure.rising,
    fields: [],
    whole: [],
    strip: [],
    plate: [],
    cloth: [],
  };
  const shares = [0, 0.125, 0.5, 0.97, 1];
  for (const kind of ['mail', 'plate', 'segmentata', 'yokohagi', 'fluted', 'krug']) {
    const uv = detail.tileUv(rings, inflate, kind);
    entry.fields.push({ kind, uv: rings.flatMap((ring) => shares.flatMap((share) => uv(ring, share).map(hex))) });
  }
  const whole = detail.wholeUv(rings, inflate, 'corsetSatin');
  entry.whole = rings.flatMap((ring) => shares.flatMap((share) => whole(ring, share).map(hex)));
  const strip = detail.stripUv(rings[0], rings[1], inflate, 'harnessEdge');
  entry.strip = rings.slice(0, 2).flatMap((ring) => shares.flatMap((share) => strip(ring, share).map(hex)));
  for (let k = 0; k < 6; k += 1) {
    const place = -0.5 + rnd() * (count + 0.5);
    const angle = (rnd() - 0.5) * 8;
    entry.plate.push({ place: hex(place), angle: hex(angle), kind: k % 2 ? 'plate' : 'fluted', uv: detail.plateUvAt(measure, place, angle, k % 2 ? 'plate' : 'fluted').map(hex) });
  }
  for (const material of ['linen', 'wool', 'none', 'satin', 'hemp', 'aluminized', 'quiltedFine', 'tapestry', 'rope']) {
    const along = rnd() * measure.length;
    const share = rnd();
    entry.cloth.push({ material, along: hex(along), share: hex(share), uv: detail.clothUvAt(measure, material, share, along).map(hex) });
  }
  ringRuns.push(entry);
}

// ---- pieceMaterial over every object (and string) anywhere in ARMOR_KINDS, and some hand-made ones
const paints = [];
const seen = new Set();
const collect = (value) => {
  if (value && typeof value === 'object') {
    const text = JSON.stringify(value);
    if (!seen.has(text) && paints.length < 900) {
      seen.add(text);
      paints.push(value);
    }
    for (const inner of Object.values(value)) collect(inner);
  }
};
collect(kinds.ARMOR_KINDS);
for (const extra of [null, 'steel', 'steel2', 'gold', 'mail', 'armor', 'pad', 'cloth', 'skin', 42, true, { mail: true }, { lamellae: true, pointDown: true }, { lamellae: true }, { scales: true }, { kozane: true }, { studded: 1 }, { rivets: 2, base: 'cloth' }, { lames: [] }, { boning: 1 }, { rows: ['mail', 'steel'] }, { rows: ['mail'] }, { rows: [], base: 'gold' }, { mon: [1, 2, 'armor'] }, { rows: ['armor', 'gold'] }, { rows: ['armor', 'cloth'] }, {}]) paints.push(extra);
// (An object the function throws on, say `rows: 3` inside some other table's entry, is not a paint: left out.)
const pieceMaterials = [];
for (const paint of paints) {
  try {
    pieceMaterials.push({ paint: JSON.stringify(paint), material: kinds.pieceMaterial(paint) ?? '' });
  } catch {
    // not a paint
  }
}

// ---- the wear amount of a station
const wearOf = [...Object.keys(clothwear.OUTFIT_STATION), 'boxing', 'nothing', 'incaNoble:0', 'incaNoble:3', 'incaNoble:4', 'incaNoble:9', 'incaNoble:'].map((key) => {
  const [kind, design] = key.split(':');
  const outfit = design === undefined ? { kind } : { kind, design: design === '' ? undefined : Number(design) };
  return { kind: key, amount: hex(clothwear.clothWearOf(outfit)) };
});
wearOf.push({ kind: '(none)', amount: hex(clothwear.clothWearOf(undefined)) });

// ---- dressFor, roleColors and clothMaterialOf: the first designs of every outfit
const CORNERS = [0xc8262c, 0x2457c5];
const dresses = [];
const jsonOf = (value) => JSON.stringify(value);
for (const kind of Object.keys(outfits.OUTFITS)) {
  const designs = outfits.OUTFITS[kind].designs.length;
  for (let design = 0; design < Math.min(designs, 2); design += 1) {
    for (const sex of design === 0 ? ["male", "female"] : ["male"]) {
      const corner = CORNERS[(design + (sex === 'male' ? 0 : 1)) % 2];
      const inputs = { sex, outfit: { kind, design }, accessories: [], name: 'x', heightM: 1.8 };
      let dress;
      try {
        dress = wardrobe.dressFor(inputs, corner);
      } catch (error) {
        continue;
      }
      const skin = new globalThis.THREE.Color(0xc89a78);
      const byRole = wardrobe.roleColors(dress, skin);
      const roleNames = Object.keys(byRole);
      const look = outfits.outfitOf(inputs).look;
      const roles = [...new Set(Object.keys(detail.CLOTH_ROLES))];
      const faction = outfits.factionOf(inputs);
      dresses.push({
        key: `${kind}/${design}/${sex}`,
        corner,
        dress: jsonOf({ top: dress.top, bottom: dress.bottom, armor: dress.armor, feet: dress.feet, look: { belt: dress.look?.belt, rope: dress.look?.rope } }),
        roleNames,
        roleColors: roleNames.flatMap((name) => [byRole[name].r, byRole[name].g, byRole[name].b].map(hex)),
        faction,
        outfit: outfits.outfitOf(inputs).kind,
        look: jsonOf({ top: look.top, bottom: look.bottom, armor: look.armor ? { kind: look.armor.kind } : undefined, feet: look.feet ?? undefined }),
        materials: roles.map((role) => detail.clothMaterialOf(look, role, { faction, outfit: outfits.outfitOf(inputs).kind }) ?? ''),
        materialRoles: roles,
      });
    }
  }
}

const json = {
  version: 1,
  source: 'unity/Tools~/golden/loftpaint.mjs',
  detailKinds, cloth, metalCells, tiles,
  armourTile: armourTile.map((row) => row.join('|')),
  ringRuns, pieceMaterials, wearOf, dresses,
};
const text = `${JSON.stringify(json, null, 1)}\n`;
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text.replace(/\r\n/g, '\n');
  console.log(`loftpaint.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`loftpaint.json: ${text.length} bytes, ${dresses.length} dresses, ${armourTile.length} armour tiles, ${pieceMaterials.length} paints, ${ringRuns.length} ring runs`);
