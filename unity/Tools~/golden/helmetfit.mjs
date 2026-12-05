// The golden of slice G4-W2b's fit (unity/Assets/Hacs/Viewer/Head/HelmetFit.cs): what the page does to a helmet, a hat or a hood, and a war mask, on the head it is worn on, so that the
// head does not stand out through it (src/headfit.js fitHeadgear: its seat, its size, the cloth laid over the head; src/render.js fitMasksToFace). Node 22, no change to src/.
//
//   node unity/Tools~/golden/helmetfit.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/helmetfit.json
//   node unity/Tools~/golden/helmetfit.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if different)
//
// What is run: the page's own headfit.js and headtuck.js (unchanged, on threelite.mjs) on each man the pilots draw in full: his head is the page's own lattice head (headlattice.js
// buildLatticeHead, the arguments golden/head.mjs gives it, in the order the pilots and their men come), his helmet and head props are what helmetbake.mjs builds, set on the head
// as render.js sets them (render.js:2796-2829). render.js's fitMasksToFace is not exported: its source text is taken from the file and compiled alone. The head the page
// measures is the skull alone (the soft skull's points and normals, its photo atlas's texture coordinates); the page's ears, hair, brows and eyes are not in this stub: the ears
// stand outside the strip the mask is measured in, and the page hides the hair under a helmet that encloses it.
// For each man the file holds what fitHeadgear returned (the seat's lift, the size's widening, the points laid, the points seen, the measures), the war mask's scale, and the fitted
// pieces' positions (every STRIDE-th vertex of each piece of helmetbake's flatten, which the unfitted bake has in the same order), which the C# fit is held to.

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root } from './run.mjs';

const lite = await import('../threelite.mjs');
const { bakeMan, loadHelmetSource } = await import('../helmetbake.mjs');
// (the helmets' sheets are "loaded" by a stub Image that must be in place before the page's modules are first imported)
await loadHelmetSource();
Object.assign(globalThis, { THREE: lite.makeThree(), document: lite.makeDocument() });

const { faceRecordSource, faceRecords } = await import('../facerecord.mjs');
const { CROWD_DRAWING, drawnInFull, bodyRecordSource } = await import('../bodyrecord.mjs');
const replay = await import('../replay.mjs');

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'helmetfit.json');
const STRIDE = 7;

const R = await bodyRecordSource(load);
const F = await faceRecordSource(load);
const morphJs = await load('src/facemorph.js');
const basesJs = await load('src/facebases.js');
const headsJs = await load('src/faceheads.js');
const latticeJs = await load('src/headlattice.js');
const { HEAD_GRID_DATA } = await load('src/headgrid-data.js');
const { PHOTO_ATLAS } = await load('src/photoface.js');
const fitJs = await load('src/headfit.js');
const tuckJs = await load('src/headtuck.js');
const manifest = JSON.parse(readFileSync(join(root, 'assets', 'faces', 'manifest.json'), 'utf8'));
const SKULL = [0.94, 1.06, 0.86];

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values));
const f32s = (values) => b64(Float32Array.from(values));

// render.js fitMasksToFace, its source text, with MASK_FIT
function maskFitFunction() {
  const text = readFileSync(join(root, 'src', 'render.js'), 'utf8').replace(/\r\n/g, '\n');
  const start = text.indexOf('function fitMasksToFace(gear, head) {');
  const end = text.indexOf('\n}\n', start);
  const spec = /const MASK_FIT = \{[^}]*\};/.exec(text);
  if (start < 0 || end < 0 || !spec) throw new Error('render.js: fitMasksToFace or MASK_FIT not found');
  return new Function('THREE', `"use strict";\n${spec[0]}\n${text.slice(start, end + 2)}\nreturn fitMasksToFace;`)(globalThis.THREE);
}
const fitMasksToFace = maskFitFunction();

const pilots = [];
{
  const source = await replay.loadSource();
  const made = replay.fights(source);
  for (const fight of replay.PILOTS) {
    const { world } = made[fight].make();
    const leads = new Set(['red', 'blue'].map((corner) => R.leadOf(world.fighters, corner, 0)?.id));
    const records = faceRecords(F, world.fighters, { crowd: world.fighters.length > CROWD_DRAWING, leads });
    const full = drawnInFull(source.bodyRecord, world.fighters);
    pilots.push({ fight, world, records, full });
  }
}

/** The page's lattice head of a cast man, as golden/head.mjs builds it. */
function headOf(body, record) {
  const cast = record.cast;
  const female = body.inputs.sex === 'female';
  const shape = basesJs.shapeForCast({ set: manifest.faces[cast.faceId].set, faceId: cast.faceId, sex: female ? 'female' : 'male' });
  const residual = shape.residual && headsJs.hasFaceHead(shape.residual) ? headsJs.faceHeadResidual(shape.residual) : null;
  return latticeJs.buildLatticeHead({
    data: HEAD_GRID_DATA, radius: body.lengths.headRadius, skull: SKULL, shape: { morph: morphJs.faceMorphWeights(body) }, atlas: PHOTO_ATLAS, weights: shape.weights, residual,
    jitter: { width: cast.jitter[0], eyeRow: cast.jitter[1], mouthRow: cast.jitter[2] }, coarse: false, female,
  });
}

/** face.js buildHead's view of it, as far as headfit.js and fitMasksToFace read it. */
function headView(lattice, r) {
  const geometry = new lite.BufferGeometry();
  geometry.setAttribute('position', new lite.Float32BufferAttribute(lattice.positions, 3));
  geometry.setAttribute('normal', new lite.Float32BufferAttribute(lattice.normals, 3));
  geometry.setAttribute('uv', new lite.Float32BufferAttribute(lattice.uvs, 2));
  const mesh = new lite.Mesh(geometry, new lite.Material());
  const group = new lite.Group();
  group.matrixAutoUpdate = false;
  group.add(mesh);
  // face.js:870-874: the cranium's half-breadth over the ears' tops
  let breadth = 0;
  const position = geometry.attributes.position;
  for (let index = 0; index < position.count; index += 1) if (position.getY(index) > 0.15 * r) breadth = Math.max(breadth, Math.abs(position.getZ(index)) / r);
  return { group, atlasHead: true, shell: { mesh, rest: Float32Array.from(geometry.attributes.position.array) }, breadth };
}

const men = [];
for (const { fight, world, records, full } of pilots) {
  for (let index = 0; index < world.fighters.length; index += 1) {
    const fighter = world.fighters[index];
    const record = records[index];
    if (!full[index] || !record.cast || (record.helm.flags & 1) !== 0) continue;
    const r = fighter.body.lengths.headRadius;
    const view = headView(headOf(fighter.body, record), r);
    const masks = { scale: 1 };
    const fit = {
      headView: view,
      fitHeadgear: (...args) => fitJs.fitHeadgear(...args),
      fitMasks: (gear, head) => {
        const flagged = [];
        gear.traverse((object) => { if (object.userData.warMask) flagged.push([object, object.scale.x]); });
        fitMasksToFace(gear, head);
        for (const [object, was] of flagged) masks.scale = object.scale.x / was;
      },
    };
    const key = `${fight}/${index}`;
    const man = await bakeMan(key, fighter, fit);
    if (!man.pieces.some((piece) => piece.anchor === 0)) continue;
    men.push({
      key,
      fight,
      fighter: index,
      headKind: man.kinds.head,
      breadth: f64(view.breadth),
      maskScale: f64(masks.scale),
      // per group: [lift, widen x, widen z, laid, seen, eye, brow, band, brim, covers] (NaN: none), the widening of the helmet to a broad head first
      fits: man.fits.map((entry) => ({
        group: entry.group,
        widen: f64(entry.widen),
        done: entry.done ? 1 : 0,
        numbers: f64s(entry.done ? [entry.done.lift, entry.done.widen[0], entry.done.widen[1], entry.done.laid, entry.done.seen ?? -1, entry.done.measured.eye, entry.done.measured.brow, entry.done.measured.band ?? NaN, entry.done.measured.brim ?? NaN, entry.done.measured.covers ? 1 : 0] : []),
      })),
      pieces: man.pieces.filter((piece) => piece.anchor === 0).map((piece) => {
        const sampled = [];
        for (let vertex = 0; vertex < piece.positions.length / 3; vertex += STRIDE) sampled.push(piece.positions[vertex * 3], piece.positions[vertex * 3 + 1], piece.positions[vertex * 3 + 2]);
        return { key: piece.key, vertices: piece.positions.length / 3, positions: f32s(sampled) };
      }),
    });
  }
}

const text = `${JSON.stringify({ version: 1, source: 'unity/Tools~/golden/helmetfit.mjs', stride: STRIDE, men }, null, 1)}\n`;
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text;
  console.log(`helmetfit.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`helmetfit.json: ${text.length} bytes, ${men.length} men`);
for (const man of men) console.log(man.key, man.headKind, man.fits.map((f) => `${f.group}${f.done ? '' : '(none)'}`).join(' '));
