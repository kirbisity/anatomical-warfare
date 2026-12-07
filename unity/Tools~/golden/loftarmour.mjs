// The golden of slice G4-W1 (lofted armour: unity/Assets/Hacs/Viewer/Body/Armour*.cs): the JS page's armoured body for the two men of the
// `duel` pilot (the Noble Knight in Gothic plate, the One-Eyed Dragon in tosei-do), as src/loftbody.js builds it for the body style 'base'
// (bodystyles.js buildSkinMeshSteps: buildLoftBodySteps(body, { ...baseLoftOptions(false), base: true })). Node 22, no change to src/.
//
//   node unity/Tools~/golden/loftarmour.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/loftarmour.json
//   node unity/Tools~/golden/loftarmour.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)
//
// What is run (all the source's own functions): src/loftbody.js (a temporary copy with two read-only hooks, as bodyrecord.mjs loftWithParts
// does: the build's `mesh` is handed to `globalThis.__stage` where the pieces are lofted ('pre', before the base skin is added) and where
// they are fitted to the base skin ('fit', before the final smoothing), the code itself unchanged), then the page's paint: wardrobe.js
// dressFor and roleColors (render.js paintBody) on three.js r128's Color (the arithmetic is written out in threelite.mjs's G4-W1 section),
// clothwear.js wearCloth, and render.js skinParts' split of the triangles (the tile or cloth cell a triangle's first corner lies in).
// Buffers are base64 of little-endian typed arrays. Deterministic: a rerun writes the same bytes.

import { existsSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { f64, load, root } from './run.mjs';
import { bodyRecord, bodyRecordSource, baseRecord, baseRecordSource, baseScalars } from '../bodyrecord.mjs';
import { makeDocument, makeThree, R128Color } from '../threelite.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'loftarmour.json');

const { loadSource } = await import('../probe/corpus.mjs');
const S = await loadSource();

// wardrobe.js reads THREE and document as globals; its Color is r128's own arithmetic (below).
globalThis.THREE = { ...makeThree(), Color: R128Color };
globalThis.document = makeDocument();

const { buildBody, P } = await load('src/body.js');
const rigModule = await load('src/rig.js');
const outfits = await load('src/outfits.js');
const kinds = await load('src/armourkinds.js');
const wardrobe = await load('src/wardrobe.js');
const clothwear = await load('src/clothwear.js');
const detail = await load('src/detailmaps.js');
const R = await bodyRecordSource(load);
const B = await baseRecordSource(load);

/** src/loftbody.js with two hooks, loaded from a temporary copy (src/ is not touched); it throws if the text the hooks go before has changed. */
async function loftWithStages() {
  const here = fileURLToPath(import.meta.url);
  const src = join(here, '..', '..', '..', '..', 'src');
  let text = readFileSync(join(src, 'loftbody.js'), 'utf8').replace(/\r\n/g, '\n');
  const hooks = [
    ['  if (base?.measure) return { baseParts };\n', "  globalThis.__stage?.('pre', mesh, baseParts);\n"],
    ['  retile(mesh);\n  // What the armour covers of each skin part', "  globalThis.__stage?.('fit', mesh, baseParts);\n"],
  ];
  for (const [before, hook] of hooks) {
    if (text.split(before).length !== 2) throw new Error(`src/loftbody.js: the text the hook goes before is not there once: ${before.trim()}`);
    text = text.replace(before, hook + before);
  }
  text = text.replaceAll(/from '\.\//g, `from '${pathToFileURL(src).href}/`);
  const file = join(mkdtempSync(join(tmpdir(), 'hacs-loftarmour-')), 'loftbody-stages.mjs');
  writeFileSync(file, text, 'utf8');
  return import(pathToFileURL(file).href);
}
const L = await loftWithStages();

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f32 = (values) => b64(Float32Array.from(values));
const f64s = (values) => b64(Float64Array.from(values));
const u8 = (values) => b64(Uint8Array.from(values));
const u16 = (values) => b64(Uint16Array.from(values));
const u32 = (values) => b64(Uint32Array.from(values));
const frameDoubles = (frames) => f64s(frames.flatMap((frame) => [...frame.origin, ...frame.x, ...frame.y, ...frame.z, ...frame.end]));

const CORNER_COLORS = { red: 0xc8262c, blue: 0x2457c5 };
const BODIES = [
  { key: 'duel/0', fighter: 0 },
  { key: 'duel/1', fighter: 1 },
];
// The census (slice G4-W1e): every other man of the pilot replays drawn in full (a BASE record and a dress record), each pilot's world made
// as unity/Tools~/replay.mjs `fights` makes it (the body is built when the world is: what the fight does after does not change it). Written
// to loftcensus.json, the same per-man shape as loftarmour.json's without the stage dumps (kept under the size the goldens keep to);
// `--dump DIR` writes the census with its stages too, for a scratch harness.
const ride = (key) => {
  const inputs = structuredClone(S.cases.WARRIOR.get(key));
  inputs.mounted = true;
  return inputs;
};
const WORLDS = {
  staff: () => S.cases.duel(S.oracle.STAFF_SMASH.monk, S.oracle.STAFF_SMASH.knight, 1),
  '2v2': () => S.cases.team(['plate', 'footSpear'], ['tosei', 'mingDao'], 7),
  mounted: () => S.createWorld([{ inputs: ride('sipahi'), corner: 'red' }, { inputs: ride('kheshig'), corner: 'blue' }], { seed: 3, arena: { halfX: 40, halfZ: 24 } }),
  sarhu60: () => S.cases.scaledBattle('sarhu', 60, 1),
  // (Slice LC1: the Colosseum flagship's duel, as replay.mjs REPLAYS 'duel-colosseum' makes it: the murmillo and the retiarius, who wear a loincloth.)
  'duel-colosseum': () => S.createWorld([{ inputs: structuredClone(S.cases.WARRIOR.get('murmillo')), corner: 'red' }, { inputs: structuredClone(S.cases.WARRIOR.get('retiarius')), corner: 'blue' }], { seed: 152, arena: { halfX: 13, halfZ: 8 }, place: 'colosseum' }),
};
const CENSUS = [
  { key: '2v2/1', fight: '2v2', fighter: 1 },
  { key: '2v2/3', fight: '2v2', fighter: 3 },
  { key: 'mounted/0', fight: 'mounted', fighter: 0 },
  { key: 'mounted/1', fight: 'mounted', fighter: 1 },
  { key: 'sarhu60/0', fight: 'sarhu60', fighter: 0 },
  { key: 'sarhu60/30', fight: 'sarhu60', fighter: 30 },
  { key: 'staff/0', fight: 'staff', fighter: 0 },
  { key: 'duel-colosseum/0', fight: 'duel-colosseum', fighter: 0 },
  { key: 'duel-colosseum/1', fight: 'duel-colosseum', fighter: 1 },
];
const CENSUS_OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'loftcensus.json');

/** A JSON text of a value as the JS holds it, key order kept, numbers as the shortest text that parses back to the same double. */
const jsonOf = (value) => JSON.stringify(value, (key, v) => (typeof v === 'number' && !Number.isFinite(v) ? String(v) : v));

/** A mesh's per-vertex lists as buffers; `roles` the golden's role names (shared, in the order first met). */
function dumpMesh(mesh, roles, lists) {
  const count = mesh.positions.length / 3;
  const roleIndex = (name) => {
    let at = roles.indexOf(name);
    if (at < 0) at = roles.push(name) - 1;
    return at;
  };
  // The bone lists a vertex may take: by identity (loftbody.js `list === chestOnly`), each list's bones as a bit mask (null: -1).
  const identities = [];
  const bones = Array.from({ length: count }, (_, vertex) => {
    const list = mesh.bones[vertex];
    if (list === null || list === undefined) return 0;
    let at = identities.indexOf(list);
    if (at < 0) at = identities.push(list) - 1;
    return at + 1;
  });
  const kinds = [...mesh.kinds.entries()];
  return {
    vertices: count,
    positions: f64s(mesh.positions),
    weightPositions: f64s(mesh.weightPositions),
    indices: u16(mesh.indices),
    colors: u16(mesh.colors.map(roleIndex)),
    bones: u16(bones),
    boneLists: identities.map((list) => list.reduce((mask, bone) => mask | (1 << bone), 0)),
    stiff: u16(mesh.stiff),
    stiffKinds: kinds.map(([body]) => body),
    stiffKindNames: kinds.map(([, kind]) => kind),
    ringT: f64s(Array.from({ length: count }, (_, vertex) => mesh.ringT[vertex] ?? Number.NaN)),
    ringA: f64s(Array.from({ length: count }, (_, vertex) => mesh.ringA[vertex] ?? Number.NaN)),
    // (The coordinates a loft or a patch gave a vertex in the tile maps; the others have none, NaN.)
    uvs: f64s(Array.from({ length: count * 2 }, (_, at) => mesh.uvs.get(Math.floor(at / 2))?.[at % 2] ?? Number.NaN)),
    ...lists,
  };
}

function make() {
  const world = S.cases.duel('plate', 'tosei', 7);
  const roles = [];
  const bodies = [];
  for (const spec of BODIES) bodies.push(manOf(world.fighters[spec.fighter], spec.key, `duel fighter ${spec.fighter}`, roles, true));
  const json = { version: 1, source: 'unity/Tools~/golden/loftarmour.mjs', roles, bodies };
  return `${JSON.stringify(json, null, 1)}\n`;
}

/** The census's men (CENSUS), each from his pilot's world; with their stage dumps where `withStages`. */
function makeCensus(withStages) {
  const roles = [];
  const bodies = [];
  const worlds = new Map();
  for (const spec of CENSUS) {
    if (!worlds.has(spec.fight)) worlds.set(spec.fight, WORLDS[spec.fight]());
    const man = manOf(worlds.get(spec.fight).fighters[spec.fighter], spec.key, `${spec.fight} fighter ${spec.fighter}`, roles, withStages);
    // (outfitOf(inputs).spec.gaps.mail as the JS holds it: an array of names, 'all', or none)
    man.build.mailGapsJson = jsonOf(outfits.outfitOf(worlds.get(spec.fight).fighters[spec.fighter].body.inputs).spec?.gaps?.mail ?? null);
    if (!Array.isArray(JSON.parse(man.build.mailGapsJson))) man.build.mailGaps = [];
    bodies.push(man);
  }
  const json = { version: 1, source: 'unity/Tools~/golden/loftarmour.mjs (the census)', roles, bodies };
  return `${JSON.stringify(json, null, 1)}\n`;
}

/** One man's golden: his inputs and records, the build's stages (where `withStages`), the final arrays, the paint and the split. */
function manOf(fighter, key, where, roles, withStages) {
  {
    const spec = { key };
    const body = fighter.body;
    const stages = {};
    globalThis.__stage = (name, mesh, parts) => {
      if (withStages) stages[name] = name === 'pre' ? dumpMesh(mesh, roles, {}) : { vertices: mesh.positions.length / 3, positions: f64s(mesh.positions), weightPositions: f64s(mesh.weightPositions) };
      void parts;
    };
    const built = L.buildLoftBody(body, { ...L.baseLoftOptions(false), base: true });
    globalThis.__stage = null;
    const look = outfits.outfitOf(body.inputs).look;
    const corner = CORNER_COLORS[fighter.corner];
    const dress = wardrobe.dressFor(body.inputs, corner);
    const skin = new globalThis.THREE.Color(0xc89a78);
    const byRole = wardrobe.roleColors(dress, skin);
    const roleNames = Object.keys(byRole);
    const record = bodyRecord(R, body);
    const baseRec = baseRecord(B, body);
    const finalRoles = built.regions.map((region) => {
      let at = roles.indexOf(region);
      if (at < 0) at = roles.push(region) - 1;
      return at;
    });
    // The page's paint of the mesh (render.js paintBody): the role's colour, then the garment worn.
    const colors = new Float32Array(built.positions.length);
    built.regions.forEach((region, vertex) => {
      const color = byRole[region] ?? skin;
      colors.set([color.r, color.g, color.b], vertex * 3);
    });
    const amount = clothwear.clothWearOf(body.inputs.outfit);
    clothwear.wearCloth(colors, built, amount, P);
    // render.js skinParts' split: steel (its mask), a tile of the armour (the detail kind of the first corner's u), the cloth atlas, worn.
    const skinMask = built.regions.map((region) => region === 'skin');
    const matte = Boolean(dress.armor?.matte);
    const steelMask = built.regions.map((region) => (!matte && (region === 'steel' || region === 'steel2')) || region === 'gold' || region === 'mail' || region === 'mail2');
    const split = [];
    const kindNames = [];
    for (let triangle = 0; triangle < built.indices.length / 3; triangle += 1) {
      const first = built.indices[triangle * 3];
      const kind = detail.detailKindOf(built.uvs[first * 2]);
      const cell = !kind ? detail.clothCellOf(built.uvs[first * 2], built.uvs[first * 2 + 1]) : null;
      const steel = steelMask[first] && steelMask[built.indices[triangle * 3 + 1]] && steelMask[built.indices[triangle * 3 + 2]];
      const worn = [0, 1, 2].every((corner) => !skinMask[built.indices[triangle * 3 + corner]]);
      // 0 body, 1 steel, 2 tile (its kind named), 3 cloth, 4 foil, 5 worn
      let target;
      if (kind) {
        let at = kindNames.indexOf(kind);
        if (at < 0) at = kindNames.push(kind) - 1;
        target = 16 + at;
      } else target = steel ? 1 : cell !== null ? (detail.metalClothCell(cell) ? 4 : 3) : worn ? 5 : 0;
      split.push(target);
    }
    return {
      key: spec.key,
      source: `${where} (${body.inputs.name})`,
      sex: body.inputs.sex === 'female' ? 'female' : 'male',
      corner,
      inputs: jsonOf(body.inputs),
      look: jsonOf(look),
      kit: jsonOf(kinds.ARMOR_KINDS[look.armor?.kind] ?? null),
      dress: jsonOf({ kind: dress.kind, design: dress.design, top: dress.top, bottom: dress.bottom, armor: dress.armor, feet: dress.feet }),
      record: { flags: record.flags, template: 0, breastplate: record.breastplate.map(f64), heightM: f64(record.heightM), neckIndex: f64(record.neckIndex), lengths: record.lengths.map(f64), segments: record.segments.flat().map(f64) },
      base: { scalars: f64s(baseScalars(baseRec)), rings: f64s(baseRec.rings) },
      bindFrames: frameDoubles(built.bindFrames),
      stages,
      final: {
        vertices: built.positions.length / 3,
        positions: b64(built.positions),
        normals: b64(built.normals),
        indices: u16(built.indices),
        regions: u16(finalRoles),
        uvs: b64(built.uvs),
        skinIndex: b64(built.skinIndex),
        skinWeight: b64(built.skinWeight),
        sway: built.sway ? b64(built.sway) : '',
        air: built.air ? b64(built.air) : '',
        rigid: u8(built.rigid.map(Number)),
        hiddenTriangles: built.hiddenTriangles ?? 0,
        // the covered stretches of each skin part, flat: part name, then [from, to] pairs
        coveredParts: Object.keys(built.covered ?? {}),
        coveredCounts: Object.values(built.covered ?? {}).map((stretches) => stretches.length),
        covered: f64s(Object.values(built.covered ?? {}).flat(2)),
      },
      paint: {
        roleNames,
        // each role's colour in the page's own paint (r128 Color: doubles)
        roleColors: f64s(roleNames.flatMap((name) => [byRole[name].r, byRole[name].g, byRole[name].b])),
        wearAmount: f64(amount),
        colors: b64(colors),
        steelMask: u8(steelMask.map(Number)),
        splitKinds: kindNames,
        split: u8(split),
      },
      // What the build reads of the man that neither the body record nor its BASE block holds (slice W1a's inputs): sculpt.js
      // sculptTraits' muscleKg and statureM (body.js buildBody's) and inputs.exercise; the cloth atlas's faction and outfit kind
      // (outfits.js factionOf, outfitOf(inputs).kind); where the set's gaps are closed with mail (outfitOf(inputs).spec.gaps.mail, [] for none).
      build: {
        muscleKg: f64(body.muscleKg),
        statureM: f64(body.statureM),
        exercise: f64(body.inputs.exercise),
        faction: outfits.factionOf(body.inputs),
        outfit: outfits.outfitOf(body.inputs).kind,
        mailGaps: outfits.outfitOf(body.inputs).spec?.gaps?.mail ?? [],
      },
    };
  }
}

/** The rings the loft made (loft() notes each against its piece): per ring its piece, t, centre, axes, depth, width, kind, part. Only the ones the pieces were lofted on. */
function ringsOf(mesh) {
  const seen = new Map();
  for (const ring of mesh.ringOf?.values() ?? []) if (!seen.has(ring)) seen.set(ring, seen.size);
  return [...seen.keys()].map((ring) => ({ piece: ring.piece, kind: ring.kind ?? '', t: f64(ring.t), depth: f64(ring.depth), width: f64(ring.width) }));
}

// (Slice P1c, the battle flagships' kits) `--battle NAME INDICES FILE [--stages]`: the census's golden for men of a named live battle
// (unity/Tools~/live/battles.mjs, its own seed), keyed NAME/INDEX, written to FILE (with `--check`: compared with it); the two goldens above are not made.
const battleAt = process.argv.indexOf('--battle');
if (battleAt >= 0) {
  const [name, list, file] = process.argv.slice(battleAt + 1, battleAt + 4);
  const { BATTLES, namedBattle } = await import('../live/battles.mjs');
  const sim = await load('src/sim.js');
  const world = sim.createSim(namedBattle(name, BATTLES[name].seed).setup);
  const roles = [];
  const bodies = list.split(',').map(Number).map((index) => {
    const fighter = world.fighters[index];
    const man = manOf(fighter, `${name}/${index}`, `${name} fighter ${index}`, roles, process.argv.includes('--stages'));
    man.build.mailGapsJson = jsonOf(outfits.outfitOf(fighter.body.inputs).spec?.gaps?.mail ?? null);
    if (!Array.isArray(JSON.parse(man.build.mailGapsJson))) man.build.mailGaps = [];
    return man;
  });
  const text = `${JSON.stringify({ version: 1, source: `unity/Tools~/golden/loftarmour.mjs --battle ${name} ${list}`, roles, bodies }, null, 1)}\n`;
  if (process.argv.includes('--check')) {
    const same = existsSync(file) && readFileSync(file, 'utf8').replace(/\r\n/g, '\n') === text;
    console.log(`${file.split(/[\\/]/).pop()}: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
    process.exit(same ? 0 : 1);
  }
  writeFileSync(file, text, 'utf8');
  console.log(`${file.split(/[\\/]/).pop()}: ${text.length} bytes, ${bodies.length} bodies (${bodies.map((body) => body.source).join('; ')})`);
  process.exit(0);
}
const dumpAt = process.argv.indexOf('--dump');
if (dumpAt >= 0) {
  const file = join(process.argv[dumpAt + 1], 'loftcensus-stages.json');
  writeFileSync(file, makeCensus(true), 'utf8');
  console.log(`${file}: the census with its stages`);
  process.exit(0);
}
const outputs = [[OUT, make(), BODIES.length], [CENSUS_OUT, makeCensus(false), CENSUS.length]];
if (process.argv.includes('--check')) {
  // (Ignoring line endings: the repo checks out CRLF on Windows, as genfile.mjs does.)
  let all = true;
  for (const [file, text] of outputs) {
    const same = existsSync(file) && readFileSync(file, 'utf8').replace(/\r\n/g, '\n') === text.replace(/\r\n/g, '\n');
    console.log(`${file.split(/[\\/]/).pop()}: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
    all &&= same;
  }
  process.exit(all ? 0 : 1);
}
for (const [file, text, count] of outputs) {
  writeFileSync(file, text, 'utf8');
  console.log(`${file.split(/[\\/]/).pop()}: ${text.length} bytes, ${count} bodies`);
}
