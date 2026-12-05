// The golden of slice G9a (the crowd's base body, unity/Assets/Hacs/Viewer/Body/BaseBody.cs BuildCrowd): the skin a crowd man is drawn on, on the men of
// the recorded sarhu60 pilot who wear each of the six kits the crowd of the sarhu battles wears. Node 22, no change to src/.
//
//   node unity/Tools~/golden/crowdbase.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/crowdbase.json
//   node unity/Tools~/golden/crowdbase.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)
//
// What is run (all the source's own functions): src/loftbody.js buildLoftBody(body, { ...baseLoftOptions(true), base: ... }), which is what the page
// bakes a crowd template from (render.js :2705 buildLoftBody(body, { lowDetail: true, base: true })): of the mesh, the base skin (its regions 'skin'),
// before fitClothToBase moves it where the clothes lie on it (the clothes are the next slices'): its drawn points' positions, normals, skin weights
// (skinIndex, skinWeight) and the crowd mesh's triangles. In the style of golden/basebody.mjs, whose notes on the loader (loftWithParts' `skipFit`),
// NECK_JOIN.photoHead and the page's own sine and cosine hold here as there.
//   The man: for each kit (armour kind) of KITS, the first man of sarhu60 who wears it, is drawn in the crowd (not a lead), and is the first of his
//   crowdKey (his colouring: the man whose crowd record the replay carries), found here, not named.
// What the C# is given, the record (bodyrecord.mjs baseRecord(B, body, true)), is in each man's entry as doubles (base64 of little-endian f64).
// Buffers are base64 of little-endian typed arrays. The triangles are the crowd mesh's (baked) and are written once per sex, under `topology`, after
// checking each man's are the same. Deterministic: a rerun writes the same bytes.

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root } from './run.mjs';
import { baseRecord, baseRecordSource, baseScalars, bodyRecord, bodyRecordSource, crowdColourings, crowdTemplates, drawnInFull } from '../bodyrecord.mjs';
import { morphInputs } from '../facerecord.mjs';
import { installPageMath, restoreNodeMath } from '../threelite.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'crowdbase.json');

const { loadSource } = await import('../probe/corpus.mjs');
const S = await loadSource();
const L = await load('src/loftbody.js');
const base = await load('src/basebody.js');
const outfits = await load('src/outfits.js');
const R = await bodyRecordSource(load);
const B = await baseRecordSource(load);
base.NECK_JOIN.photoHead = false;

/** The six kits the sarhu battles' crowd wears (armour kinds of src/armourkinds.js), the census of RESEARCH.md section 3. */
const KITS = ['mingBrigandine', 'bannerCoat', 'bayaraCoat', 'mingVest', 'mingElite', 'mingScale'];

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values));

function make() {
  const world = S.cases.scaledBattle('sarhu', 60, 1);
  const templates = crowdTemplates(R, world.fighters);
  const colourings = crowdColourings(R, world.fighters);
  const full = drawnInFull(R, world.fighters);
  const bodies = [];
  const topology = {};
  const neckJoin = [];
  for (const kit of KITS) {
    const index = world.fighters.findIndex((fighter, at) => !full[at] && colourings[at] === at && outfits.outfitOf(fighter.body.inputs).look?.armor?.kind === kit);
    if (index < 0) throw new Error(`no crowd man of sarhu60 wears ${kit}`);
    const body = world.fighters[index].body;
    const key = `sarhu60/${index}`;
    const sex = body.inputs.sex === 'female' ? 'female' : 'male';
    const baked = L.baseRigOf(sex, true);
    const built = B.buildLoftBodyWithParts(body, { ...L.baseLoftOptions(true), base: { skipFit: true } });
    // The base skin: the vertices of region 'skin' (they are one run), and the triangles all of whose corners are among them.
    let start = -1;
    let count = 0;
    built.regions.forEach((region, vertex) => {
      if (region !== 'skin') return;
      if (start < 0) start = vertex;
      if (vertex !== start + count) throw new Error(`${key}: the skin is not one run`);
      count += 1;
    });
    if (count !== baked.render.count) throw new Error(`${key}: ${count} skin vertices, the baked crowd sex has ${baked.render.count}`);
    const triangles = [];
    for (let corner = 0; corner < built.indices.length; corner += 3) {
      const c = [built.indices[corner], built.indices[corner + 1], built.indices[corner + 2]];
      if (c.every((v) => v >= start && v < start + count)) triangles.push(...c.map((v) => v - start));
    }
    if (triangles.length !== baked.triangles.length || triangles.some((v, k) => v !== baked.triangles[k])) throw new Error(`${key}: the triangles are not the baked crowd sex's`);
    topology[sex] ??= { indices: b64(Uint16Array.from(triangles)) };
    const slice = (array, width) => array.slice(start * width, (start + count) * width);
    const record = baseRecord(B, body, true);
    const record0 = bodyRecord(R, body);
    // G5a's: the same skin with the neck run up under the photo head's jaw line (NECK_JOIN.photoHead), on the page's own sine and cosine. Only the points it
    // changes are written, with the morph's inputs it is given (the jaw lines are kept by key in the JS: the men are joined in this order).
    base.NECK_JOIN.photoHead = true;
    installPageMath();
    const joined = B.buildLoftBodyWithParts(body, { ...L.baseLoftOptions(true), base: { skipFit: true } });
    restoreNodeMath();
    base.NECK_JOIN.photoHead = false;
    const changed = [];
    const joinedPositions = slice(joined.positions, 3);
    const joinedNormals = slice(joined.normals, 3);
    const plainPositions = slice(built.positions, 3);
    const plainNormals = slice(built.normals, 3);
    // (The weights are by distance to the bones from the points where they lie, the neck's run-up among them: the joined skin's weights are written too.)
    const joinedIndex = slice(joined.skinIndex, 4);
    const joinedWeight = slice(joined.skinWeight, 4);
    const plainIndex = slice(built.skinIndex, 4);
    const plainWeight = slice(built.skinWeight, 4);
    for (let vertex = 0; vertex < count; vertex += 1) {
      let differs = false;
      for (let axis = 0; axis < 3; axis += 1) {
        if (joinedPositions[vertex * 3 + axis] !== plainPositions[vertex * 3 + axis] || joinedNormals[vertex * 3 + axis] !== plainNormals[vertex * 3 + axis]) differs = true;
      }
      for (let slot = 0; slot < 4; slot += 1) {
        if (joinedIndex[vertex * 4 + slot] !== plainIndex[vertex * 4 + slot] || joinedWeight[vertex * 4 + slot] !== plainWeight[vertex * 4 + slot]) differs = true;
      }
      if (differs) changed.push(vertex);
    }
    const some = (typed, width, make) => make(changed.flatMap((vertex) => Array.from({ length: width }, (_, k) => typed[vertex * width + k])));
    neckJoin.push({
      key,
      female: sex === 'female',
      morph: f64s(morphInputs(body)),
      changed: b64(Uint16Array.from(changed)),
      positions: some(joinedPositions, 3, (a) => b64(Float32Array.from(a))),
      normals: some(joinedNormals, 3, (a) => b64(Float32Array.from(a))),
      skinIndex: some(joinedIndex, 4, (a) => b64(Uint8Array.from(a))),
      skinWeight: some(joinedWeight, 4, (a) => b64(Float32Array.from(a))),
    });
    bodies.push({
      key,
      kit,
      source: `sarhu60 fighter ${index} (${body.inputs.name})`,
      sex,
      // (`segments` flat, four a segment: JsonUtility reads no arrays of arrays.)
      record: { flags: record0.flags, template: templates[index], colouring: colourings[index], breastplate: record0.breastplate.map(f64), heightM: f64(record0.heightM), neckIndex: f64(record0.neckIndex), lengths: record0.lengths.map(f64), segments: record0.segments.flat().map(f64) },
      base: { scalars: f64s(baseScalars(record)), rings: f64s(record.rings) },
      vertices: count,
      positions: b64(plainPositions),
      normals: b64(plainNormals),
      skinIndex: b64(Uint8Array.from(plainIndex)),
      skinWeight: b64(plainWeight),
    });
  }
  const json = { version: 1, source: 'unity/Tools~/golden/crowdbase.mjs', topology, bodies, neckJoin };
  return `${JSON.stringify(json, null, 1)}\n`;
}

const text = make();
if (process.argv.includes('--check')) {
  // (Ignoring line endings: the repo checks out CRLF on Windows, as genfile.mjs does.)
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text.replace(/\r\n/g, '\n');
  console.log(`crowdbase.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`crowdbase.json: ${text.length} bytes, ${KITS.length} bodies`);
