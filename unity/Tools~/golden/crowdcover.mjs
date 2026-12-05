// The golden of slice G9e (the crowd template's cover, far body and shape sharing: unity/Assets/Hacs/Viewer/Crowd/*.cs): src/crowdview.js's template
// stage run in Node on the six census kits' men of the `sarhu600` battle (a crowd of 600; the six kits of the research, RESEARCH.md section 3: mingBrigandine,
// bannerCoat, bayaraCoat, mingVest, mingElite, mingScale; none a lead). Node 22, no change to src/.
//
//   node unity/Tools~/golden/crowdcover.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/crowdcover.json
//   node unity/Tools~/golden/crowdcover.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)
//
// What is run (the page's own functions, on threelite.mjs, the page's correctly rounded sin and cos in place):
//   - the template of each man as render.js bakeCrowdTemplate makes it (unity/Tools~/crowdtemplate.mjs): buildLoftBody lowDetail + base, paintBody and
//     skinParts' split, then the head (face.js buildHead, the photo face the page casts him), both hands, both boots, the helmet and what hangs at his collar
//     and hips, each built as detailedView builds it and baked by crowdview.js bakePieces; the arrays joined as :3529-3553 joins them. These arrays are
//     the INPUT the C# runs on (whole);
//   - render.js shareShape (:3564) on it, step by step: topologyOf (crowdview.js :150), coverLayers (:481: layerGrid, castLayer, followUnder, the pull, the
//     hiding, compactTemplate) which returns `kept`, farTemplate (:3626; simplifyTemplate :598), splitHeads (:3602: withoutVariant, onlyVariant);
//   - another colouring of the same shape (the other side's corner: the same body, the paint and the banner's colours changed): its topologyOf must be the
//     first's, and its colours cut to `kept` (keptOf :558) and merged into the far body's (clusterColors :171);
//   - simplifyTemplate in the coarser cell a far batch would use (CROWD_VIEW.farCell x CROWD_BATCH.fartherCells), as the page's `farther` body.
// Outputs are digests (sha256 of the little-endian bytes of each array, with its length): bit-exact is what the test compares. Buffers are base64 of
// little-endian typed arrays. Deterministic: a rerun writes the same bytes.

import { createHash } from 'node:crypto';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root } from './run.mjs';
import { bodyRecordSource } from '../bodyrecord.mjs';
import { bakeTemplate, crowdSource } from '../crowdtemplate.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'crowdcover.json');

const { loadSource } = await import('../probe/corpus.mjs');
const S = await loadSource();
const m = await crowdSource();
const R = await bodyRecordSource(load);
const crowd = m.crowd;
const batch = await load('src/crowdbatch.js');

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const sha = (typed) => `${typed.length}:${createHash('sha256').update(Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength)).digest('hex')}`;
const SEGMENTS = ['trunk', 'head', 'lUpperArm', 'rUpperArm', 'lForearm', 'rForearm', 'lThigh', 'rThigh', 'lShank', 'rShank'];
const segmentCodes = (list) => Int8Array.from(list, (segment) => (segment ? SEGMENTS.indexOf(segment) : -1));

const KITS = [
  { kit: 'mingBrigandine', index: 2 },
  { kit: 'bannerCoat', index: 301 },
  { kit: 'bayaraCoat', index: 328 },
  { kit: 'mingVest', index: 15 },
  { kit: 'mingElite', index: 23 },
  { kit: 'mingScale', index: 1 },
];

/** The arrays of a template (the page's object), whole. */
function dumpInput(t) {
  if (t.vertices > 65535 || t.attributes.skinIndex.array.some((bone) => bone > 255)) throw new Error('crowdcover: the input does not fit u16 indices and u8 bones');
  const frames = t.frames.map((frame) => [...frame.origin, ...(frame.end ?? [0, 0, 0])]).flat();
  return {
    vertices: t.vertices,
    position: b64(t.attributes.position.array),
    normal: b64(t.attributes.normal.array),
    skinIndex: b64(Uint8Array.from(t.attributes.skinIndex.array)),
    skinWeight: b64(t.attributes.skinWeight.array),
    colors: b64(t.colors),
    bodyIndex: b64(Uint16Array.from(t.bodyIndex)),
    steelIndex: b64(Uint16Array.from(t.steelIndex)),
    bodyOutlineIndex: b64(Uint16Array.from(t.bodyOutlineIndex)),
    steelOutlineIndex: b64(Uint16Array.from(t.steelOutlineIndex)),
    vertexSegment: b64(segmentCodes(t.vertexSegment)),
    variant: b64(t.variant),
    bakedOn: b64(t.bakedOn),
    frames: b64(Float64Array.from(frames)),
    frameEnds: t.frames.map((frame) => (frame.end ? 1 : 0)),
  };
}

/** Digests of a template's arrays (after the cover pass, or a far body). */
function digestOf(t) {
  const attributes = t.attributes;
  const position = attributes ? attributes.position.array : t.position;
  const normal = attributes ? attributes.normal.array : t.normal;
  const skinIndex = attributes ? attributes.skinIndex.array : t.skinIndex;
  const skinWeight = attributes ? attributes.skinWeight.array : t.skinWeight;
  const out = {
    vertices: t.vertices,
    position: sha(Float32Array.from(position)),
    normal: sha(Float32Array.from(normal)),
    skinIndex: sha(Uint16Array.from(skinIndex)),
    skinWeight: sha(Float32Array.from(skinWeight)),
    colors: sha(Float32Array.from(t.colors)),
    bodyIndex: sha(Uint32Array.from(t.bodyIndex)),
    steelIndex: sha(Uint32Array.from(t.steelIndex)),
    bodyOutlineIndex: sha(Uint32Array.from(t.bodyOutlineIndex)),
    steelOutlineIndex: sha(Uint32Array.from(t.steelOutlineIndex)),
    vertexSegment: sha(segmentCodes(t.vertexSegment)),
    variant: t.variant ? sha(Uint8Array.from(t.variant)) : '',
    bakedOn: t.bakedOn ? sha(Uint8Array.from(t.bakedOn)) : '',
  };
  if (t.clusterOf) {
    out.clusterOf = sha(Uint32Array.from(t.clusterOf));
    out.members = sha(Uint32Array.from(t.members));
  }
  return out;
}

const bareDigest = (bare) => (bare ? Object.fromEntries(['bodyIndex', 'steelIndex', 'bodyOutlineIndex', 'steelOutlineIndex'].map((name) => [name, sha(Uint32Array.from(bare[name]))])) : null);

/** render.js splitHeads (:3602) as written there, on a template or a far body. */
function splitHeads(template) {
  template.bare = null;
  if (!template.variant?.some((variant) => variant !== crowd.HEAD_VARIANT.always)) return;
  template.bare = {};
  for (const name of ['bodyIndex', 'steelIndex', 'bodyOutlineIndex', 'steelOutlineIndex']) {
    template.bare[name] = crowd.onlyVariant(template[name], template.variant, crowd.HEAD_VARIANT.bare);
    template[name] = crowd.withoutVariant(template[name], template.variant, crowd.HEAD_VARIANT.bare);
  }
}

/** render.js farTemplate (:3626) without the GPU attributes: simplifyTemplate, then the steel joined to the body if the steel is not drawn apart. */
function farTemplate(template, options = undefined) {
  const far = crowd.simplifyTemplate(template, options);
  if (!crowd.CROWD_VIEW.farSteelApart) throw new Error('crowdcover: farSteelApart is false: the join is not recorded');
  return far;
}

/** The small functions on a made-up template: the page's keptOf, withoutVariant, onlyVariant, topologyOf and clusterColors, each answer in full. */
function units() {
  const colors = Float32Array.from({ length: 18 }, (_, at) => Math.fround((at * 0.0731) % 1));
  const keptList = Uint32Array.from([4, 1, 5]);
  const indices = Uint32Array.from([0, 1, 2, 3, 4, 5, 6, 7, 8, 2, 3, 0]);
  const variants = Uint8Array.from([0, 0, 0, 1, 1, 1, 2, 2, 2]);
  const template = {
    vertices: 9,
    bodyIndex: indices,
    steelIndex: Uint32Array.from([0, 3, 6]),
    bodyOutlineIndex: indices,
    steelOutlineIndex: new Uint32Array(0),
    variant: variants,
    vertexSegment: ['trunk', null, 'head', null, null, 'lShank', null, null, null],
  };
  const far = { vertices: 3, clusterOf: Uint32Array.from([0, 1, 0, 2, 1, 2]), members: Uint32Array.from([2, 2, 2]) };
  const farColors = crowd.clusterColors(far, colors);
  const byVariant = (variant) => ({ without: b64(crowd.withoutVariant(indices, variants, variant)), only: b64(crowd.onlyVariant(indices, variants, variant)) });
  const keptFloat = crowd.keptOf(colors, keptList, 3);
  const keptByte = crowd.keptOf(Uint8Array.from([5, 6, 7, 8, 9, 10]), keptList.slice(0, 2), 1);
  const keptArray = crowd.keptOf(['a', null, 'c', 'd', 'e', 'f'], keptList.slice(0, 2), 1);
  return {
    colors: b64(colors),
    kept: b64(keptList),
    keptFloat: b64(keptFloat),
    keptByte: b64(keptByte),
    keptArray: keptArray.map((value) => (value ? value : '')),
    indices: b64(indices),
    variants: b64(variants),
    variantCuts: [0, 1, 2].map(byVariant),
    topology: crowd.topologyOf(template),
    topologyOneMore: crowd.topologyOf({ ...template, vertices: 10 }),
    topologyOtherSegment: crowd.topologyOf({ ...template, vertexSegment: ['trunk', 'trunk', 'head', null, null, 'lShank', null, null, null] }),
    clusterOf: b64(far.clusterOf),
    members: b64(far.members),
    farColors: b64(farColors),
  };
}

function make() {
  const world = S.cases.scaledBattle('sarhu', 600, 1);
  const leads = new Set(['red', 'blue'].map((corner) => R.leadOf(world.fighters, corner, 0)?.id));
  // main.js rebuildViews: the casting reset, the leads first, then the rest in order (every man is cast: render.js lookOf)
  m.F.photo.resetPhotoCasting();
  const order = world.fighters.map((fighter, index) => ({ fighter, index })).sort((a, b) => Number(leads.has(b.fighter.id)) - Number(leads.has(a.fighter.id)));
  for (const { fighter } of order) {
    const inputs = fighter.body.inputs;
    const outfit = m.outfits.outfitOf(inputs);
    const face = outfit.look.face;
    const look = face ? { ...(inputs.look ?? {}), ...face } : inputs.look ?? {};
    if (!(look.skinColor || look.faceColor)) m.photo.fighterSkin(inputs, outfit.faceRegion);
  }
  const men = [];
  for (const { kit, index } of KITS) {
    const fighter = world.fighters[index];
    if (leads.has(fighter.id)) throw new Error(`crowdcover: ${kit} (${index}) is a lead`);
    const inputs = fighter.body.inputs;
    if (m.outfits.outfitOf(inputs).look.armor?.kind !== kit) throw new Error(`crowdcover: man ${index} wears ${m.outfits.outfitOf(inputs).look.armor?.kind}, not ${kit}`);
    const other = fighter.corner === 'red' ? 'blue' : 'red';
    const first = bakeTemplate(m, fighter).template;
    const second = bakeTemplate(m, { ...fighter, corner: other }).template;
    const input = dumpInput(first);
    const secondColors = b64(second.colors);
    const topology = crowd.topologyOf(first);
    const topologyOther = crowd.topologyOf(second);
    // shareShape :3576
    const before = { bodyIndex: first.bodyIndex.length, steelIndex: first.steelIndex.length, bodyOutlineIndex: first.bodyOutlineIndex.length, steelOutlineIndex: first.steelOutlineIndex.length };
    const kept = crowd.coverLayers(first);
    const cover = { stats: first.coverStats, before, after: digestOf(first), kept: b64(kept), keptDigest: sha(kept) };
    const far = farTemplate(first);
    const farther = farTemplate(first, { cell: crowd.CROWD_VIEW.farCell * batch.CROWD_BATCH.fartherCells });
    splitHeads(first);
    splitHeads(far);
    splitHeads(farther);
    const colorsKept = crowd.keptOf(second.colors, kept, 3);
    const farColors = crowd.clusterColors(far, colorsKept);
    const fartherColors = crowd.clusterColors(farther, colorsKept);
    men.push({
      kit,
      index,
      corner: fighter.corner,
      own: input.vertices,
      input,
      topology,
      colouring: { colors: secondColors, topology: topologyOther, keptColors: sha(colorsKept), farColors: sha(farColors), fartherColors: sha(fartherColors) },
      cover,
      split: { template: digestOf(first), bare: bareDigest(first.bare) },
      far: { ...digestOf(far), bare: bareDigest(far.bare) },
      farther: { ...digestOf(farther), bare: bareDigest(farther.bare), cell: f64(crowd.CROWD_VIEW.farCell * batch.CROWD_BATCH.fartherCells) },
    });
  }
  const view = crowd.CROWD_VIEW;
  const json = {
    version: 1,
    source: 'unity/Tools~/golden/crowdcover.mjs',
    battle: 'sarhu600',
    segments: SEGMENTS,
    constants: Object.fromEntries(['coverReach', 'coverFacing', 'coverCell', 'coverPull', 'coverGap', 'coverTogether', 'coverOverMin', 'coverFollowReach', 'farCell', 'farColorStep', 'farHeadCell'].map((name) => [name, f64(view[name])])),
    farFacings: view.farFacings,
    farSteelApart: view.farSteelApart,
    units: units(),
    men,
  };
  return `${JSON.stringify(json, null, 1)}\n`;
}

const text = make();
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text.replace(/\r\n/g, '\n');
  console.log(`crowdcover.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`crowdcover.json: ${text.length} bytes, ${KITS.length} men`);
