// A crowd man's template as the page makes it (src/render.js bakeCrowdTemplate :3494, on detailedView(view, fighter, true) :2683), run in Node on
// threelite.mjs: the body (buildLoftBody lowDetail, base), its paint and its split into body and steel (paintBody :2462, skinParts :3014), the head, the
// hands, the boots, the helmet and what hangs at the collar and hips (the page's own builders), baked into one skinned mesh by crowdview.js bakePieces,
// and the arrays of the template object exactly as bakeCrowdTemplate joins them. It stops where shareShape begins (the golden runs that, step by step).
// What is the page's own text and what is written out here is said at each place: the few render.js functions it needs that render.js does not export
// (fitMasksToFace, headVariant, helmetBackFoot) are cut from its text and compiled, as golden/handsfeet.mjs does. src/ is not touched.

import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import * as lite from './threelite.mjs';
import { faceRecordSource } from './facerecord.mjs';

const ROOT = join(import.meta.dirname, '..', '..');
export const CORNER_COLORS = { red: 0xc8262c, blue: 0x2457c5 };
const load = (path) => import(pathToFileURL(join(ROOT, path)).href);

/** A top-level `function name(` of src/render.js, compiled alone with `scope` (names it reads that render.js defines at its top level). */
function renderFunction(name, scope) {
  const text = readFileSync(join(ROOT, 'src', 'render.js'), 'utf8').replace(/\r\n/g, '\n');
  const start = text.indexOf(`\nfunction ${name}(`);
  const end = text.indexOf('\n}\n', start);
  if (start < 0 || end < 0) throw new Error(`src/render.js: no top-level function ${name}`);
  return new Function(...Object.keys(scope), `"use strict";\n${text.slice(start + 1, end + 2)}\nreturn ${name};`)(...Object.values(scope));
}

let M = null;

/** The page's modules with THREE and `document` in place (threelite, r128's Color). Loaded once. */
export async function crowdSource() {
  if (M) return M;
  globalThis.THREE = lite.makeThree();
  globalThis.document = lite.makeDocument();
  const sheets = new Map();
  globalThis.Image = class StubImage {
    set src(value) { this._src = value; this.width = 512; this.height = 512; this.sheet = sheets.get(value) ?? null; if (typeof this.onload === 'function') this.onload(); }
    get src() { return this._src; }
  };
  const F = await faceRecordSource(load);
  const m = {
    F, load,
    body: await load('src/body.js'), rig: await load('src/rig.js'), loft: await load('src/loftbody.js'), wardrobe: await load('src/wardrobe.js'),
    outfits: await load('src/outfits.js'), clothwear: await load('src/clothwear.js'), crowd: await load('src/crowdview.js'), face: await load('src/face.js'),
    photo: await load('src/photoface.js'), hair: await load('src/haircustoms.js'), toon: await load('src/toon.js'), basebody: await load('src/basebody.js'),
    handform: await load('src/handform.js'), handview: await load('src/handview.js'), footwear: await load('src/footwear.js'), skintones: await load('src/skintones.js'),
    physics: await load('src/physics.js'), bodystyles: await load('src/bodystyles.js'), helmforms: await load('src/helmforms.js'),
  };
  M = m;
  return m;
}

/** render.js :102 skinHex and :2674 lookOf, as written there. */
export function lookOf(m, inputs) {
  const skinHex = (look) => (look.skinColor ? new THREE.Color(look.skinColor).getHex() : m.skintones.lookSkinHex(look));
  const face = m.outfits.outfitOf(inputs).look.face;
  const look = face ? { ...(inputs.look ?? {}), ...face } : inputs.look ?? {};
  const skin = look.skinColor || look.faceColor ? null : m.photo.fighterSkin(inputs, m.outfits.outfitOf(inputs).faceRegion);
  const own = skin ? { ...look, skinColor: skin } : look;
  return { look: own, skinHex: skinHex(own), skinHexOf: skinHex };
}

const BONE_SEGMENT = {
  pelvis: 'trunk', spine: 'trunk', chest: 'trunk', neck: 'head', head: 'head',
  lClavicle: 'trunk', rClavicle: 'trunk', lUpperArm: 'lUpperArm', rUpperArm: 'rUpperArm', lForearm: 'lForearm', rForearm: 'rForearm',
  lThigh: 'lThigh', rThigh: 'rThigh', lShin: 'lShank', rShin: 'rShank', lFoot: 'lShank', rFoot: 'rShank',
};

/**
 * The template of one crowd man (bakeCrowdTemplate before shareShape): `{ template, parts }`, `template` as render.js :3529 holds it, `parts` the
 * unbaked pieces' counts for the record. `casts`: whether the page's photo faces are cast (always, as the page does).
 */
export function bakeTemplate(m, fighter) {
  const { body: bodyMod, rig, loft, wardrobe: W, outfits, clothwear, crowd, face, hair, toon, basebody, handform, handview, footwear } = m;
  const { BONE, BONES, bindPoints } = rig;
  const { P } = bodyMod;
  const body = fighter.body;
  const { look, skinHex: skinColor, skinHexOf } = lookOf(m, body.inputs);
  const corner = CORNER_COLORS[fighter.corner];
  const simple = true;
  // detailedView :2706
  const built = loft.buildLoftBody(body, { lowDetail: true, base: true });
  const dressLook = W.dressFor(body.inputs, corner);
  const machine = Boolean(dressLook.armor?.robot);
  const lacquer = dressLook.armor?.kind === 'lamellar' || dressLook.armor?.kind === 'okegawa' ? { metalness: 0.45, roughness: 0.3 } : {};
  // paintBody :2462 (the lofted body's branch), skinParts :3014 (no uvs: no detail meshes; the split is steel / body)
  const skin = new THREE.Color(skinHexOf(look));
  const dress0 = W.dressFor(body.inputs, corner);
  const byRegion = W.roleColors(dress0, skin);
  const baseColors = new Float32Array(built.positions.length);
  if (dress0.tattoo) throw new Error('crowdtemplate: a tattooed crowd man is not written out');
  built.regions.forEach((region, vertex) => {
    const color = byRegion[region] ?? skin;
    baseColors.set([color.r, color.g, color.b], vertex * 3);
  });
  clothwear.wearCloth(baseColors, built, clothwear.clothWearOf(body.inputs.outfit), P);
  built.skinMask = built.regions.map((region) => region === 'skin');
  const matte = Boolean(dress0.armor?.matte);
  built.steelMask = built.regions.map((region) => (!matte && (region === 'steel' || region === 'steel2')) || region === 'gold' || region === 'mail' || region === 'mail2');
  if (built.uvs) throw new Error('crowdtemplate: a lowDetail loft has uvs');
  const bodyIndices = [];
  const steelIndices = [];
  for (let triangle = 0; triangle < built.indices.length / 3; triangle += 1) {
    const [a, b, c] = [built.indices[triangle * 3], built.indices[triangle * 3 + 1], built.indices[triangle * 3 + 2]];
    (built.steelMask[a] && built.steelMask[b] && built.steelMask[c] ? steelIndices : bodyIndices).push(a, b, c);
  }
  const vertexSegment = Array.from({ length: built.positions.length / 3 }, (_, vertex) => (built.skinMask[vertex] ? BONE_SEGMENT[BONES[built.skinIndex[vertex * 4]]] : null));
  const full = { skinMesh: { geometry: { index: { array: Uint32Array.from(bodyIndices) } } }, steelMesh: steelIndices.length ? { geometry: { index: { array: Uint32Array.from(steelIndices) } } } : null, baseColors, vertexSegment, built };

  const dress = dressLook.armor || true ? dress0 : dress0;
  const faceColor = look.faceColor ? new THREE.Color(look.faceColor).getHex() : skinColor;
  const faceHidden = false;
  const photoFace = machine || faceHidden || look.faceColor ? null : m.photo.photoFaceFor(body.inputs, outfits.outfitOf(body.inputs).faceRegion);
  const wanted = 'lofted';
  const faceLook = { ...look, hairStyle: hair.hairStyleFor(body.inputs, dress.look.hair), faceMorph: Boolean(m.bodystyles.styleSpec(wanted).face) && !faceHidden, photoFace, photoPainted: simple };
  const headView = face.buildHead(body, faceLook, faceColor, corner);
  headView.group.matrixAutoUpdate = false;
  const root = new THREE.Group();
  root.add(headView.group);

  const attachments = [];
  const surface = toon.surface;
  const hands = W.handKind(body.inputs, outfits.glovedFists(body.inputs));
  const plainSteel = W.steelMaterial(null, { vertexColors: false, color: W.roleColors(dress, new THREE.Color(skinColor)).steel, ...lacquer });
  const garmentColors = { ...W.roleColors(dress, new THREE.Color(skinColor)), accent: dress.feet.accent };
  for (const side of ['l', 'r']) {
    let hand;
    if (hands === 'gloved') throw new Error('crowdtemplate: a gloved fist is not written out (no census man wears one)');
    const armFrame = built.bindFrames?.[BONE[`${side}Forearm`]];
    const handAt = (built.bindPoints ?? bindPoints(body))[P[`${side}Hand`]];
    const armBone = BONE[`${side}Forearm`];
    const onArm = (vertex) => [0, 1, 2, 3].reduce((sum, k) => sum + (built.skinIndex[vertex * 4 + k] === armBone ? built.skinWeight[vertex * 4 + k] : 0), 0) >= 0.5;
    const wrist = armFrame && built.positions?.length && built.skinIndex ? handform.wristFit(built.positions, armFrame, handAt, body.lengths.wristToFist, body.heightM / 1.8, onArm, (vertex) => !built.regions || built.regions[vertex] === 'skin') : null;
    const { hold, radius, slant } = handview.handHold(fighter, side);
    hand = W.buildHand(body, side, hands, skinColor, plainSteel, dress.look?.gloves ?? null, { fit: wrist, lowDetail: simple, hold: { hold, radius, slant }, dress });
    root.add(hand);
    attachments.push({ object: hand, bone: BONE[`${side}Forearm`], at: P[`${side}Hand`] });
    const footFrame = built.bindFrames?.[BONE[`${side}Foot`]];
    const fit = footFrame && built.positions?.length ? footwear.footFit(dress.feet.kind, (which) => footwear.ankleFit(built.positions, built.regions, footFrame, side, which, body.heightM / 1.8)) : null;
    const shoe = W.buildFootwear(body, dress.feet.kind, garmentColors, skinColor, plainSteel, dress.feet.heels ?? null, dress.feet, { side, fit, lowDetail: simple });
    root.add(shoe);
    attachments.push({ object: shoe, bone: BONE[`${side}Foot`], at: P[`${side}Foot`] });
  }
  const headVariant = renderFunction('headVariant', {});
  const helmetBackFoot = renderFunction('helmetBackFoot', {});
  const fitMasksToFace = renderFunction('fitMasksToFace', { MASK_FIT: { band: 0.01, across: 0.35, clear: 0.03 } });
  const headgear = W.buildHeadgear(body, dress.head, garmentColors, plainSteel, corner, { lowDetail: simple });
  if (headgear) {
    const [spanX, spanY, spanZ] = m.helmforms.HELM_SPAN[dress.head?.kind] ?? [1, 1, 1];
    const widen = headgear.fitted && headView.breadth > m.helmforms.HELM_HEAD_BREADTH ? headView.breadth / m.helmforms.HELM_HEAD_BREADTH : 1;
    headgear.group.scale.set(spanX, spanY, spanZ * widen);
    headView.group.add(headgear.group);
    const hidden = headgear.hidesHair ? headView.hideHair({ beard: headgear.showsBeard, below: helmetBackFoot(headgear.group, headView.group) }) : [];
    fitMasksToFace(headgear.group, headView.group);
    headVariant(headgear.group, 'helmed');
    for (const mesh of hidden) {
      mesh.visible = true;
      mesh.userData.crowdVariant = 'bare';
    }
  }
  const dangles = [];
  const collar = new THREE.Group();
  collar.matrixAutoUpdate = false;
  root.add(collar);
  attachments.push({ object: collar, bone: BONE.chest, at: P.neck });
  const hips = new THREE.Group();
  hips.matrixAutoUpdate = false;
  root.add(hips);
  attachments.push({ object: hips, bone: BONE.pelvis, at: P.pelvis });
  if (dress.top?.kind === 'hoodie') throw new Error('crowdtemplate: a hood is not written out');
  dangles.push(...W.buildSwinging(body, dress, collar, hips, corner));
  if (!headgear?.hidesHair) for (const curtain of headView.curtains ?? []) dangles.push(...[face.hairCurtain(collar, headView.hairMaterial, body.lengths.headRadius, curtain)]);
  else for (const curtain of headView.curtains ?? []) headVariant(face.hairCurtain(collar, headView.hairMaterial, body.lengths.headRadius, curtain).group, 'bare');
  if (dress.armor?.backPrint) collar.add(W.buildBackPrint(body, dress.armor.backPrint));
  if (dress.armor?.backBox) collar.add(W.buildBackBox(body, garmentColors));
  for (const kind of ['oyoroi', 'maximus', 'segmentata', 'centurion', 'commodus', 'scissor']) if (dress.armor?.kind === kind) throw new Error(`crowdtemplate: ${kind} is not written out`);
  if (dress.armor?.joust || dress.look.airPack || dress.look.exo || machine) throw new Error('crowdtemplate: a joust kit, air pack, exo or machine is not written out');
  // (A banner and field signs: left out of the bake, render.js :3505.)
  const doubleSided = toon.doubleSided;
  doubleSided(headgear?.group);
  for (const { object } of attachments) doubleSided(object);

  // bakeCrowdTemplate :3494
  const frames = built.bindFrames;
  const points = built.bindPoints ?? bindPoints(body);
  const HEAD_SCALE = basebody.BASE_BODY.head.size * (1 - basebody.BASE_BODY.head.smaller);
  const HEAD_SEAT = basebody.BASE_BODY.head.seat - basebody.BASE_BODY.head.lift;
  const seat = body.lengths.headRadius * HEAD_SEAT;
  const headFrame = frames[BONE.head];
  headView.group.matrix.copy(crowd.frameAt(headFrame, headFrame.origin.map((value, axis) => value - headFrame.y[axis] * seat))).scale(new THREE.Vector3(HEAD_SCALE, HEAD_SCALE, HEAD_SCALE));
  const pieces = [{ root: headView.group, bone: BONE.head }];
  for (const { object, bone, at } of attachments) {
    object.matrix.copy(crowd.frameAt(frames[bone], points[at]));
    pieces.push({ root: object, bone });
  }
  globalThis.__debugPieces?.(pieces);
  const baked = crowd.bakePieces(pieces);
  const own = built.positions.length / 3;
  const added = baked.positions.length / 3;
  const join = (Type, first, second) => {
    const joined = new Type(first.length + second.length);
    joined.set(first);
    joined.set(second, first.length);
    return joined;
  };
  const after = (indices) => indices.map((index) => index + own);
  const bakedSkinIndex = baked.skinIndex.flatMap((bone) => [bone, 0, 0, 0]);
  const bakedSkinWeight = baked.skinIndex.flatMap(() => [1, 0, 0, 0]);
  const template = {
    attributes: {
      position: new THREE.BufferAttribute(join(Float32Array, built.positions, baked.positions), 3),
      normal: new THREE.BufferAttribute(join(Float32Array, built.normals, baked.normals), 3),
      skinIndex: new THREE.Uint16BufferAttribute(join(Uint16Array, built.skinIndex, bakedSkinIndex), 4),
      skinWeight: new THREE.Float32BufferAttribute(join(Float32Array, built.skinWeight, bakedSkinWeight), 4),
    },
    colors: join(Float32Array, full.baseColors, baked.colors),
    bodyIndex: join(Uint32Array, full.skinMesh.geometry.index.array, after(baked.body)),
    steelIndex: join(Uint32Array, full.steelMesh?.geometry.index.array ?? [], after(baked.steel)),
    bodyOutlineIndex: join(Uint32Array, full.skinMesh.geometry.index.array, after(baked.outlined.body)),
    steelOutlineIndex: join(Uint32Array, full.steelMesh?.geometry.index.array ?? [], after(baked.outlined.steel)),
    vertexSegment: [...full.vertexSegment, ...new Array(added).fill(null)],
    variant: join(Uint8Array, new Uint8Array(own), baked.variant),
    bakedOn: join(Uint8Array, new Uint8Array(own), new Uint8Array(added).fill(1)),
    frames,
    headRadius: body.lengths.headRadius,
    lacquer,
    vertices: own + added,
    helm: headgear ? { hidesHair: Boolean(headgear.hidesHair), showsBeard: Boolean(headgear.showsBeard) } : null,
    indexAttributes: {},
  };
  return { template, own, added };
}
