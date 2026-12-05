// The golden of slice G3 (the base body, unity/Assets/Hacs/Viewer/Body/BaseBody.cs): the JS page's default look for a fighter's skin
// (bodystyles.js DEFAULT_BODY_STYLE 'base'), on the men of the recorded pilot fights and named edge cases. Node 22, no change to src/.
//
//   node unity/Tools~/golden/basebody.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/basebody.json
//   node unity/Tools~/golden/basebody.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)
//
// What is run (all the source's own functions): src/loftbody.js buildLoftBody(body, { ...baseLoftOptions(false), base: true }), which is
// what bodystyles.js buildSkinMesh builds for the style 'base' (the fighter's mesh, not a crowd's), except `hideCovered` (the skin the
// clothes cover left out: the clothes are slice G4's): of the mesh, the base skin (its regions 'skin'), its drawn points' positions,
// normals, texture coordinates, skin weights, the bones' bind frames and the joints the skin is bound to (basebody.js baseBindJoints,
// by the same arguments loftbody.js gives it).
//   NECK_JOIN.photoHead is set false (basebody.js :1380): the neck's top is not run up under the photo head's jaw line (neckUnderHead),
//   the head model being slice G5's. The page's drawn-head fallback (#faces=off) is this path.
// What the C# is given, the record (bodyrecord.mjs baseRecord, the loft's ring makers' answers), is in each man's entry as doubles
// (base64 of little-endian f64); the baked sexes (gen-basebody.mjs) are not repeated here.
// Buffers are base64 of little-endian typed arrays. The triangles are the sex's (baked) and are written once, under `topology`, after
// checking each man's are the same. Deterministic: a rerun writes the same bytes.

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root } from './run.mjs';
import { bodyRecord, bodyRecordSource, baseRecord, baseRecordSource, baseScalars } from '../bodyrecord.mjs';
import { morphInputs } from '../facerecord.mjs';
import { installPageMath, restoreNodeMath } from '../threelite.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'basebody.json');

const { loadSource } = await import('../probe/corpus.mjs');
const S = await loadSource();
const L = await load('src/loftbody.js');
const base = await load('src/basebody.js');
const rig = await load('src/rig.js');
const { buildBody, P } = await load('src/body.js');
const R = await bodyRecordSource(load);
const B = await baseRecordSource(load);
base.NECK_JOIN.photoHead = false;

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f64s = (values) => b64(Float64Array.from(values));

const worlds = {
  duel: () => S.cases.duel('plate', 'tosei', 7),
  staff: () => S.cases.duel(S.oracle.STAFF_SMASH.monk, S.oracle.STAFF_SMASH.knight, 1),
  '2v2': () => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7),
  mounted: () => {
    const ride = (key) => Object.assign(structuredClone(S.cases.WARRIOR.get(key)), { mounted: true });
    return S.createWorld([{ inputs: ride('sipahi'), corner: 'red' }, { inputs: ride('kheshig'), corner: 'blue' }], { seed: 3, arena: { halfX: 40, halfZ: 24 } });
  },
  sarhu60: () => S.cases.scaledBattle('sarhu', 60, 1),
};

// The pilot fights' men (each distinct body once: the 2v2's plate man and tosei samurai are the duel's), and roster men of other
// builds: the fattest (sumo, his belly hanging as an apron), a woman in a corset (ladyAshford), a big boxer in gloves, a gloved woman
// (muayThai), the starved man (the rib cage of the emaciated build).
const BODIES = [
  { key: 'duel/0', fight: 'duel', fighter: 0 },
  { key: 'duel/1', fight: 'duel', fighter: 1 },
  { key: 'staff/0', fight: 'staff', fighter: 0 },
  { key: 'staff/1', fight: 'staff', fighter: 1 },
  { key: '2v2/1', fight: '2v2', fighter: 1 },
  { key: '2v2/3', fight: '2v2', fighter: 3 },
  { key: 'mounted/0', fight: 'mounted', fighter: 0 },
  { key: 'mounted/1', fight: 'mounted', fighter: 1 },
  { key: 'sarhu60/0', fight: 'sarhu60', fighter: 0 },
  { key: 'sumo', roster: 'sumo' },
  { key: 'ladyAshford', roster: 'ladyAshford' },
  { key: 'boxer', roster: 'boxer' },
  { key: 'muayThai', roster: 'muayThai' },
  { key: 'starved', roster: 'starved' },
];

const frameDoubles = (frames) => f64s(frames.flatMap((frame) => [...frame.origin, ...frame.x, ...frame.y, ...frame.z, ...frame.end]));
const jointDoubles = (joints) => f64s(Object.keys(P).flatMap((name) => joints[name]));

function make() {
  const fightWorlds = {};
  const bodies = [];
  const topology = {};
  const neckJoin = [];
  for (const spec of BODIES) {
    let body;
    if (spec.fight) {
      fightWorlds[spec.fight] ??= worlds[spec.fight]();
      body = fightWorlds[spec.fight].fighters[spec.fighter].body;
    } else body = buildBody(structuredClone(S.cases.WARRIOR.get(spec.roster)));
    const sex = body.inputs.sex === 'female' ? 'female' : 'male';
    const baked = L.baseRigOf(sex, false);
    const built = B.buildLoftBodyWithParts(body, { ...L.baseLoftOptions(false), base: { skipFit: true }, hideCovered: false });
    // The base skin: the vertices of region 'skin' (they are one run), and the triangles all of whose corners are among them.
    let start = -1;
    let count = 0;
    built.regions.forEach((region, vertex) => {
      if (region !== 'skin') return;
      if (start < 0) start = vertex;
      if (vertex !== start + count) throw new Error(`${spec.key}: the skin is not one run`);
      count += 1;
    });
    if (count !== baked.render.count) throw new Error(`${spec.key}: ${count} skin vertices, the baked sex has ${baked.render.count}`);
    const triangles = [];
    for (let corner = 0; corner < built.indices.length; corner += 3) {
      const c = [built.indices[corner], built.indices[corner + 1], built.indices[corner + 2]];
      if (c.every((v) => v >= start && v < start + count)) triangles.push(...c.map((v) => v - start));
    }
    if (triangles.length !== baked.triangles.length || triangles.some((v, k) => v !== baked.triangles[k])) throw new Error(`${spec.key}: the triangles are not the baked sex's`);
    // (The texture coordinates are each point's place on its part, the sex's: the same for every man, written once with the triangles.)
    const uvs = b64(built.uvs.slice(start * 2, (start + count) * 2));
    topology[sex] ??= { indices: b64(Uint16Array.from(triangles)), uvs };
    if (topology[sex].uvs !== uvs) throw new Error(`${spec.key}: texture coordinates differ from the sex's`);
    const slice = (array, width) => array.slice(start * width, (start + count) * width);
    // The joints the skin is bound to (loftbody.js :4987-4996, the arguments as it gives baseBindJoints).
    const record = baseRecord(B, body);
    const points = rig.bindPoints(body);
    const named = Object.fromEntries(Object.entries(P).map(([name, index]) => [name, points[index]]));
    const joints = base.baseBindJoints(baked, named, body.heightM, record.apart, body.lengths.wristToFist);
    const scalars = baseScalars(record);
    const record0 = bodyRecord(R, body);
    // G5a: the same skin with the neck run up under the photo head's jaw line (basebody.js neckUnderHead: NECK_JOIN.photoHead), on the page's own
    // sine and cosine (headJawLine's cosine series). Only the points it changes are written, with the morph's inputs it is given. The jaw lines
    // are kept by key in the JS, so the men are joined in this order (the C# test builds them in it, from none).
    base.NECK_JOIN.photoHead = true;
    installPageMath();
    const joined = B.buildLoftBodyWithParts(body, { ...L.baseLoftOptions(false), base: { skipFit: true }, hideCovered: false });
    restoreNodeMath();
    base.NECK_JOIN.photoHead = false;
    const changed = [];
    const joinedPositions = slice(joined.positions, 3);
    const joinedNormals = slice(joined.normals, 3);
    const plainPositions = slice(built.positions, 3);
    const plainNormals = slice(built.normals, 3);
    for (let vertex = 0; vertex < count; vertex += 1) {
      let differs = false;
      for (let axis = 0; axis < 3; axis += 1) {
        if (joinedPositions[vertex * 3 + axis] !== plainPositions[vertex * 3 + axis] || joinedNormals[vertex * 3 + axis] !== plainNormals[vertex * 3 + axis]) differs = true;
      }
      if (differs) changed.push(vertex);
    }
    neckJoin.push({
      key: spec.key,
      female: sex === 'female',
      morph: f64s(morphInputs(body)),
      changed: b64(Uint16Array.from(changed)),
      positions: b64(Float32Array.from(changed.flatMap((vertex) => [0, 1, 2].map((axis) => joinedPositions[vertex * 3 + axis])))),
      normals: b64(Float32Array.from(changed.flatMap((vertex) => [0, 1, 2].map((axis) => joinedNormals[vertex * 3 + axis])))),
    });
    bodies.push({
      key: spec.key,
      source: spec.fight ? `${spec.fight} fighter ${spec.fighter} (${body.inputs.name})` : `roster ${spec.roster} (${body.inputs.name})`,
      sex,
      // (`segments` flat, four a segment: JsonUtility reads no arrays of arrays.)
      record: { flags: record0.flags, template: 0, breastplate: record0.breastplate.map(f64), heightM: f64(record0.heightM), neckIndex: f64(record0.neckIndex), lengths: record0.lengths.map(f64), segments: record0.segments.flat().map(f64) },
      base: { scalars: f64s(scalars), rings: f64s(record.rings) },
      joints: { loft: jointDoubles(joints.loft), skin: jointDoubles(joints.skin), bind: jointDoubles(joints.bind), reach: f64s(['lFore', 'rFore', 'lUpper', 'rUpper'].map((name) => (name.endsWith('Fore') ? joints.reach[name].extra : joints.reach[name].within))) },
      extras: { gameHead: f64s(joints.skin.gameHead), boundNeck: f64s(joints.skin.boundNeck), boundHead: f64s(joints.skin.boundHead) },
      bindFrames: frameDoubles(built.bindFrames),
      vertices: count,
      positions: b64(slice(built.positions, 3)),
      normals: b64(slice(built.normals, 3)),
      skinIndex: b64(Uint8Array.from(slice(built.skinIndex, 4))),
      skinWeight: b64(slice(built.skinWeight, 4)),
    });
  }
  const json = { version: 1, source: 'unity/Tools~/golden/basebody.mjs', topology, bodies, neckJoin };
  return `${JSON.stringify(json, null, 1)}\n`;
}

const text = make();
if (process.argv.includes('--check')) {
  // (Ignoring line endings: the repo checks out CRLF on Windows, as genfile.mjs does.)
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text.replace(/\r\n/g, '\n');
  console.log(`basebody.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`basebody.json: ${text.length} bytes, ${BODIES.length} bodies`);
