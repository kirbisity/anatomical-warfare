// The golden of slice G4-W2 (helmets and rigid worn pieces, unity/Assets/Hacs/Viewer/Head and Render/HelmetRenderer.cs): the knight's sallet with its bevor and
// plume, the samurai's kabuto with its menpo mask, haguma plume and crest, and both scabbards (the dagger's, the wakizashi's), as the page builds them. Node 22, no
// change to src/.
//
//   node unity/Tools~/golden/helmets.mjs           writes Resources/hacs-helmets.bytes, Resources/hacs-helmsheets.bytes and Tests/Golden/helmets.json
//   node unity/Tools~/golden/helmets.mjs --check   builds all three again and compares them with the files (exit 1 if one differs)
//
// What is run: the source's own builders (src/wardrobe.js buildHeadgear, buildHeadProp, buildSwinging: unity/Tools~/helmetbake.mjs) on threelite.mjs, with the helmets'
// sheets "loaded" by a stub Image so helmMapsReady() is true (Node would draw the fallback helmet), for the two men of the duel (S.cases.duel('plate', 'tosei', 7)),
// flattened to the pieces the viewer draws (helmetbake.mjs says how). The file holds, for every piece: its counts, box and a sha256 of its mesh bytes as the data file
// stores them, and its whole mesh (positions, normals, uv, albedo, roughness, metalness, indices), so the C# test reads the data file and compares it all; plus
//   grids: the pure functions the pieces are made of, as the page calls them (knighthelms.js knightGrid for each part of the sallet; helmforms.js formGrid of
//     KABUTO_FORM.bowl; menpo.js maskPoints of the menpo sheet's grid), and where each lies in its piece's vertices: the test checks the data file's vertices against
//     them (f32(f32(grid) * r), the page's own two roundings), which ties the bake to the pure sources;
//   placements: the head group's matrix (render.js:4822: the head bone's frame, its origin moved down its y by headRadius * HEAD_SEAT, scaled by HEAD_SCALE) and the
//     hips group's (render.js:4826: the pelvis bone's frame at the pelvis particle) for fixed particle sets of each man (his bind pose, and poses turned and leant from it);
//   sheets: the helmet sheets' decoded pixels' sizes and sha256 (convert-helmsheets.mjs).
// Buffers are base64 of little-endian typed arrays. Deterministic: a rerun writes the same bytes.

import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { f64, load, root } from './run.mjs';
import { bakeMan, encode, headSeat, loadHelmetSource } from '../helmetbake.mjs';

const VIEWER = join(root, 'unity', 'Assets', 'Hacs', 'Viewer');
const MESHES = join(VIEWER, 'Resources', 'hacs-helmets.bytes');
const SHEET_FILE = join(VIEWER, 'Resources', 'hacs-helmsheets.bytes');
const OUT = join(VIEWER, 'Tests', 'Golden', 'helmets.json');

// (the helmets' sheets are "loaded" by a stub Image that must be in place before the page's modules are first imported: the replay's loader imports wardrobe.js)
await loadHelmetSource();
// (the loaders below take THREE and document away again when they are done: helmmaps.js helmMapsReady wants them when a helmet is built)
const PAGE = { THREE: globalThis.THREE, document: globalThis.document };
const { decodeSheets, encodeSheets, SHEETS } = await import('../convert-helmsheets.mjs');
const { bodyRecord, bodyRecordSource } = await import('../bodyrecord.mjs');
const { loadSource } = await import('../probe/corpus.mjs');
const S = await loadSource();
const rig = await load('src/rig.js');
const R = await bodyRecordSource(load);
const { P } = await load('src/body.js');
// G4-W2b: every man the pilots draw with a helmet of his own: each of the five pilot fights' men whose crowd template is himself (a fight of 8 or fewer: every man; a crowd:
// each side's lead and the first man of each look: bodyrecord.mjs crowdTemplates). The others of a crowd are drawn with their template's pieces, scaled.
// F2: and the men of every other replay the recorder keeps (replay.mjs REPLAYS: the showcase's flagship fights, duel-field and those after it), under their own
// fight's key, so the showcase draws them as themselves (it borrowed the duel's bake before: D28).
const replay = await import('../replay.mjs');
const { crowdTemplates } = await import('../bodyrecord.mjs');
const pilotWorlds = new Map();
const MEN = [];
{
  const source = await replay.loadSource();
  const made = replay.fights(source);
  for (const fight of replay.REPLAYS) {
    const { world: pilot } = made[fight].make();
    pilotWorlds.set(fight, pilot);
    const templates = crowdTemplates(source.bodyRecord, pilot.fighters);
    pilot.fighters.forEach((fighter, index) => { if (templates[index] === index) MEN.push({ key: `${fight}/${index}`, fight, fighter: index, full: fight === 'duel' }); });
  }
}
const fighterOf = (spec) => pilotWorlds.get(spec.fight).fighters[spec.fighter];

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values));

function boxOf(positions) {
  const box = [Infinity, Infinity, Infinity, -Infinity, -Infinity, -Infinity];
  for (let i = 0; i < positions.length; i += 3) for (let k = 0; k < 3; k += 1) { box[k] = Math.min(box[k], positions[i + k]); box[3 + k] = Math.max(box[3 + k], positions[i + k]); }
  return box.map((v) => (Number.isFinite(v) ? v : 0));
}

/** The share of a piece's triangles whose winding agrees with their vertices' normals. */
function agreement(piece) {
  let agree = 0, total = 0;
  const p = piece.positions, n = piece.normals;
  for (let t = 0; t < piece.indices.length; t += 3) {
    const [a, b, c] = [piece.indices[t], piece.indices[t + 1], piece.indices[t + 2]];
    const u = [p[b * 3] - p[a * 3], p[b * 3 + 1] - p[a * 3 + 1], p[b * 3 + 2] - p[a * 3 + 2]];
    const v = [p[c * 3] - p[a * 3], p[c * 3 + 1] - p[a * 3 + 1], p[c * 3 + 2] - p[a * 3 + 2]];
    const cross = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]];
    if (Math.hypot(...cross) < 1e-12) continue;
    const mean = [0, 1, 2].map((k) => n[a * 3 + k] + n[b * 3 + k] + n[c * 3 + k]);
    total += 1;
    if (cross[0] * mean[0] + cross[1] * mean[1] + cross[2] * mean[2] > 0) agree += 1;
  }
  return total ? agree / total : 1;
}

function pieceJson(piece, whole = true) {
  const wide = piece.positions.length / 3 > 65535;
  const body = Buffer.concat([
    Buffer.from(Float32Array.from(piece.positions).buffer), Buffer.from(Float32Array.from(piece.normals).buffer), Buffer.from(Float32Array.from(piece.uvs).buffer),
    Buffer.from(Uint8Array.from(piece.colours).buffer), Buffer.from(Uint8Array.from(piece.rough).buffer), Buffer.from(Uint8Array.from(piece.metal).buffer),
    Buffer.from((wide ? Uint32Array : Uint16Array).from(piece.indices).buffer),
  ]);
  return {
    key: piece.key,
    anchor: piece.anchor,
    group: piece.group,
    sheet: piece.sheet,
    mode: piece.mode,
    relief: piece.relief,
    cut: piece.cut,
    tint: piece.tint,
    vertices: piece.positions.length / 3,
    triangles: piece.indices.length / 3,
    box: boxOf(piece.positions),
    agree: Math.round(agreement(piece) * 10000) / 10000,
    sha256: createHash('sha256').update(body).digest('hex'),
    flags: (piece.cut ? 1 : 0) | ((piece.flags ?? 0) & 0xfe),
    fitKind: piece.fit?.kind ?? '',
    fit: b64(Float32Array.from([...(piece.fit?.origin ?? [0, 0, 0]), ...(piece.fit?.span ?? [1, 1, 1]), ...(piece.point ?? [0, 0, 0]), ...(piece.axis ?? [1, 0, 0]), piece.fit?.breadth ?? 0])),
    // (only the duel's two men are written whole: the others' pieces are held to their counts, box and the sha256 of their bytes in the data file)
    positions: whole ? b64(Float32Array.from(piece.positions)) : '',
    normals: whole ? b64(Float32Array.from(piece.normals)) : '',
    uv: whole ? b64(Float32Array.from(piece.uvs)) : '',
    rgba: whole ? b64(Uint8Array.from(piece.colours)) : '',
    rough: whole ? b64(Uint8Array.from(piece.rough)) : '',
    metal: whole ? b64(Uint8Array.from(piece.metal)) : '',
    indices: whole ? b64(wide ? Uint32Array.from(piece.indices) : Uint16Array.from(piece.indices)) : '',
  };
}

// ---- The pure grids the pieces are made of ------------------------------------------------------------------------------------------

/** The sallet's parts as knighthelms.js knightGrid gives them (head radii), the order and doubling of their vertices in the knight's sheet piece. */
async function salletGrids(man) {
  const { knightFormOf, knightGrid, knightDressOf } = await import('../../../src/knighthelms.js');
  const { HELM_STYLE } = await import('../../../src/helmstyle.js');


  const dress = (await import('../../../src/wardrobe.js')).dressFor(fighterOf(man).body.inputs, 0xc8262c);
  const form = knightFormOf(dress.head.kind, HELM_STYLE.knight, dress.head.design);
  const dressOver = knightDressOf(dress.head.kind, HELM_STYLE.knight, dress.head.design);
  if (dressOver) throw new Error('helmets golden: the sallet is dressed over a base (not the duel knight)');
  return Object.entries(form.parts).map(([name, part]) => {
    const { positions, uvs, indices } = knightGrid(form, part);
    const rect = part.region ? form.regions[part.region] : null;
    return {
      name,
      look: part.look ?? '',
      // (buildHeadgear ends with toon.js doubleSided(group): every part is drawn from both sides, so its vertices come twice, the back set after the front)
      copies: 2,
      sheet: form.sheet,
      region: rect ? rect.map(f64) : [],
      count: positions.length / 3,
      positions: f64s(positions),
      uvs: f64s(uvs),
      indices: b64(Uint16Array.from(indices)),
    };
  });
}

async function kabutoGrid() {
  const { formGrid, KABUTO_FORM, HELM_SPAN } = await import('../../../src/helmforms.js');
  const { positions, uvs, indices } = formGrid(KABUTO_FORM.bowl);
  return { count: positions.length / 3, span: HELM_SPAN.kabuto.map(f64), positions: f64s(positions), uvs: f64s(uvs), indices: b64(Uint16Array.from(indices)) };
}

async function maskGrid(r) {
  const { maskPoints, MASK_SHEETS } = await import('../../../src/menpo.js');
  const { MASK_FITS } = await import('../../../src/helmforms.js');
  const { HELM_MAP_DATA } = await import('../../../src/helmmaps-data.js');
  const grid = HELM_MAP_DATA[MASK_SHEETS.menpo].grid;
  const { positions, uvs } = maskPoints(grid, r, MASK_FITS.menpo);
  return { count: positions.length / 3, positions: f64s(positions), uvs: f64s(uvs) };
}

// ---- Placements ---------------------------------------------------------------------------------------------------------------------

/** Particle sets of a man: his bind pose, then turned about y and leant about z (a pelvis-centred rotation), the head thrown off a little. */
function poseSets(body) {
  const bind = rig.bindPoints(body);
  const sets = [{ name: 'bind', points: bind }];
  const rotate = (points, about, yaw, lean, shift, headKick) => points.map((p, i) => {
    let [x, y, z] = [p[0] - about[0], p[1] - about[1], p[2] - about[2]];
    const cy = Math.cos(yaw), sy = Math.sin(yaw);
    [x, z] = [cy * x + sy * z, -sy * x + cy * z];
    const cl = Math.cos(lean), sl = Math.sin(lean);
    [x, y] = [cl * x - sl * y, sl * x + cl * y];
    const kick = i === P.head ? headKick : [0, 0, 0];
    return [x + about[0] + shift[0] + kick[0], y + about[1] + shift[1] + kick[1], z + about[2] + shift[2] + kick[2]];
  });
  const about = bind[P.pelvis];
  sets.push({ name: 'turned', points: rotate(bind, about, 0.7, 0, [1.3, 0, -0.4], [0, 0, 0]) });
  sets.push({ name: 'leant', points: rotate(bind, about, -1.9, 0.35, [-2.1, 0.02, 0.9], [0.02, -0.01, 0.015]) });
  sets.push({ name: 'thrown', points: rotate(bind, about, 2.6, -0.5, [0.4, -0.3, 2.2], [-0.03, 0.02, -0.025]) });
  return sets;
}

function placements(body, seatInfo) {
  const r = body.lengths.headRadius;
  return poseSets(body).map(({ name, points }) => {
    const frames = rig.coherentFrames(rig.boneFrames(points, body), null);
    const head = frames[4];
    const seat = r * seatInfo.seat;
    // render.js:4822: frameMatrix({ ...headFrame, origin: origin - y * seat }), then Matrix4.scale (HEAD_SCALES): its x, y and z columns times the scale
    const origin = head.origin.map((value, axis) => value - head.y[axis] * seat);
    const m = rig.frameMatrix({ ...head, origin }).slice();
    for (let k = 0; k < 12; k += 1) m[k] *= seatInfo.scale;
    // render.js:4826: the hips' attachment, the pelvis bone's frame at the pelvis particle
    const hips = rig.frameMatrix({ ...frames[0], origin: points[P.pelvis] });
    return { name, particles: f64s(points.flat()), head: f64s(m), hips: f64s(hips) };
  });
}

// ---- The golden ---------------------------------------------------------------------------------------------------------------------

async function make() {
  const { BASE_BODY } = await loadHelmetSource();
  const seatInfo = headSeat(BASE_BODY);
  const men = [];
  const baked = [];
  for (const spec of MEN) {
    const fighter = fighterOf(spec);
    Object.assign(globalThis, PAGE);
    const man = await bakeMan(spec.key, fighter);
    baked.push(man);
    men.push({
      key: spec.key,
      replay: spec.fight,
      fighter: spec.fighter,
      full: spec.full,
      fitted: man.fitted,
      name: fighter.body.inputs.name ?? '',
      headRadius: f64(man.headRadius),
      heightM: f64(man.heightM),
      // the man's body record, as golden/loftbody.mjs writes it (the C# rig is built from it; `segments` flat, four a segment)
      record: spec.full ? (({ flags, breastplate, heightM, neckIndex, lengths, segments }) => ({ flags, template: 0, breastplate: breastplate.map(f64), heightM: f64(heightM), neckIndex: f64(neckIndex), lengths: lengths.map(f64), segments: segments.flat().map(f64) }))(bodyRecord(R, fighter.body)) : null,
      headKind: man.kinds.head,
      design: man.kinds.design,
      pieces: man.pieces.map((piece) => pieceJson(piece, spec.full)),
      placements: spec.full ? placements(fighter.body, seatInfo) : [],
    });
  }
  const file = encode(baked);
  const images = await decodeSheets();
  const sheetFile = encodeSheets(images);
  const sheets = images.map((image) => ({ name: image.name, kind: image.kind, width: image.width, height: image.height, sha256: createHash('sha256').update(image.rgba).digest('hex') }));

  const grids = {
    headScale: f64(seatInfo.scale),
    headSeat: f64(seatInfo.seat),
    sallet: await salletGrids(MEN[0]),
    kabutoBowl: await kabutoGrid(),
    menpo: await maskGrid(baked[1].headRadius),
  };
  const json = { version: 1, source: 'unity/Tools~/golden/helmets.mjs', sheetNames: SHEETS, sheets, grids, men };

  return { file, sheetFile, text: `${JSON.stringify(json, null, 1)}\n` };
}

const { file, sheetFile, text } = await make();
if (process.argv.includes('--check')) {
  const sameFile = existsSync(MESHES) && readFileSync(MESHES).equals(file);
  const sameSheets = existsSync(SHEET_FILE) && readFileSync(SHEET_FILE).equals(sheetFile);
  const sameJson = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text;
  console.log(`hacs-helmets.bytes: ${file.length} bytes, ${sameFile ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  console.log(`hacs-helmsheets.bytes: ${sheetFile.length} bytes, ${sameSheets ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  console.log(`helmets.json: ${text.length} bytes, ${sameJson ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(sameFile && sameSheets && sameJson ? 0 : 1);
}
mkdirSync(dirname(MESHES), { recursive: true });
writeFileSync(MESHES, file);
writeFileSync(SHEET_FILE, sheetFile);
writeFileSync(OUT, text, 'utf8');
console.log(`hacs-helmets.bytes: ${file.length} bytes; hacs-helmsheets.bytes: ${sheetFile.length} bytes; helmets.json: ${text.length} bytes`);
