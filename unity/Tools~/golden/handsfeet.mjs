// The golden of slice G4-W3 (armoured hands and feet, and the cloth and mail sway: unity/Assets/Hacs/Viewer/Kit): the hand and what is worn on it
// (src/handform.js: handPose, handParts, wristFit; the gauntlet and the tekko), the foot and what is worn on it (src/footwear.js: footwearParts,
// ankleFit, footFit; the sabaton and the kogake), the loose cloth's spring (src/clothsway.js ClothSwing) and the wind (src/wind.js windNow, placeWind;
// src/clothwind.js updateClothWind). Node 22, no change to src/.
//
//   node unity/Tools~/golden/handsfeet.mjs           writes unity/Assets/Hacs/Viewer/Tests/Golden/handsfeet.json
//   node unity/Tools~/golden/handsfeet.mjs --check   builds it again and compares it with the file (ignoring line endings; exit 1 if it differs)
//
// What is run (the source's own functions, unchanged):
//   - the two men of the `duel` pilot (S.cases.duel('plate', 'tosei', 7): the Noble Knight, the One-Eyed Dragon): their bodies, their dress
//     (wardrobe.js dressFor, handKind), the page's own loft of each (loftbody.js buildLoftBody with baseLoftOptions, base: true: what render.js
//     detailedView hands wristFit and ankleFit as `built`), and from it the wrist and ankle fits render.js :2775-2788 takes;
//   - handPose for every posture the hands can take (handview.js handHold: fist, rest, limp, grip at a handle's thickness, slant), handParts for
//     both men's covers (gothic, tekko), the bare hand as the control, and every other HAND_WEAR cover once; footwearParts for the sabaton and the
//     kogake, the bare foot as the control, and every kind of FOOTWEAR once on each side (with heels where a kind takes them);
//   - ClothSwing stepped over the duel's bone frames: the fight is run as unity/Tools~/replay.mjs runs it, each frame's fifteen particles quantised
//     to the replay's millimetre (what the viewer reads back), the bones made by rig.js boneFrames/coherentFrames, and the swing and the hem the
//     cloth's materials would read each frame (every `stride` frames; the springs' state is carried through all of them);
//   - windNow, placeWind and updateClothWind at a spread of times for every place.
// wardrobe.js is imported on unity/Tools~/threelite.mjs (it needs THREE at import). The few wardrobe.js expressions that are private to it
// (handBuild, handWear, buildFootwear's ground and the palette's hex numbers) are cut from its text and run, or written out and named.
//
// Not golden-checked against a drawn page: the colours (materials), which the Unity side matches by eye.
// Buffers are base64 of little-endian typed arrays (f32 Float32Array, f64 Float64Array, u16, u8); a lone double is "<text> <bits>" (run.mjs f64).
// Where a result is large (every cover and every kind), it is a digest: counts, the sha256 of the triangles' corners and every 13th point's
// position, normal and uv/colour; the main covers' and kinds' arrays are whole. Deterministic: a rerun writes the same bytes.

import { createHash } from 'node:crypto';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { f64, load, root } from './run.mjs';
import { makeThree, makeDocument, BufferGeometry, Float32BufferAttribute, installPageMath, restoreNodeMath } from '../threelite.mjs';
import { CORNER_COLORS } from '../placegeom.mjs';

const OUT = join(root, 'unity', 'Assets', 'Hacs', 'Viewer', 'Tests', 'Golden', 'handsfeet.json');

globalThis.THREE = makeThree();
globalThis.document = makeDocument();
const { loadSource } = await import('../probe/corpus.mjs');
const S = await loadSource();
const W = await load('src/wardrobe.js');
const L = await load('src/loftbody.js');
const O = await load('src/outfits.js');
const H = await load('src/handform.js');
const F = await load('src/footwear.js');
const rig = await load('src/rig.js');
const bodyJs = await load('src/body.js');
const config = await load('src/physics/config.js');
const detail = await load('src/detailmaps.js');
const sway = await load('src/clothsway.js');
const wind = await load('src/wind.js');
const clothwind = await load('src/clothwind.js');

const b64 = (typed) => Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength).toString('base64');
const f32 = (values) => b64(Float32Array.from(values));
const f64s = (values) => b64(Float64Array.from(values));
const u8 = (values) => b64(Uint8Array.from(values));
const u16 = (values) => b64(Uint16Array.from(values));
const sha = (typed) => createHash('sha256').update(Buffer.from(typed.buffer, typed.byteOffset, typed.byteLength)).digest('hex');

// ---- wardrobe.js's private expressions, cut from its text and run ---------------------------------------------------------------------

const wardrobeText = readFileSync(join(root, 'src', 'wardrobe.js'), 'utf8').replace(/\r\n/g, '\n');
function cut(name, startMark, endMark = '\n}\n') {
  const start = wardrobeText.indexOf(startMark);
  const end = wardrobeText.indexOf(endMark, start);
  if (start < 0 || end < 0) throw new Error(`wardrobe.js: no ${name}`);
  return wardrobeText.slice(start, end + endMark.length);
}
const HAND_BUILD = new Function(`return ${/^const HAND_BUILD = (\{.*\});$/m.exec(wardrobeText)[1]};`)();
const handBuild = new Function('FRAMES', 'HAND_BUILD', `${cut('handBuild', 'function handBuild(body) {')}\nreturn handBuild;`)(bodyJs.FRAMES, HAND_BUILD);
const handWear = new Function('gauntletOf', `${cut('handWear', 'function handWear(kind, glove, dress) {')}\nreturn handWear;`)(O.gauntletOf);
const HAND_BUILT_FOR = Number(/^const HAND_BUILT_FOR = ([\d.]+);$/m.exec(wardrobeText)[1]);
const FOOT_BUILT_FOR = Number(/^const FOOT_BUILT_FOR = ([\d.]+);$/m.exec(wardrobeText)[1]);

// ---- three.js's computeVertexNormals (threelite, r128) over a foot's part -----------------------------------------------------------

function footNormals(positions, indices) {
  const g = new BufferGeometry();
  g.setIndex(Array.from(indices));
  g.setAttribute('position', new Float32BufferAttribute(positions, 3));
  g.computeVertexNormals();
  return g.attributes.normal.array;
}

// ---- digests and whole parts ----------------------------------------------------------------------------------------------------------

const SAMPLE = 13;
function sampled(typed, width) {
  const out = [];
  for (let at = 0; at * width < typed.length; at += SAMPLE) for (let k = 0; k < width; k += 1) out.push(typed[at * width + k]);
  return f32(out);
}

/** A hand part, whole. */
const wholeHand = (role, part) => ({ role, vertices: part.positions.length / 3, positions: b64(part.positions), normals: b64(part.normals), uvs: b64(part.uvs), indices: u16(part.indices) });
const digestHand = (role, part) => ({ role, vertices: part.positions.length / 3, triangles: part.indices.length / 3, indexSha: sha(part.indices), positions: sampled(part.positions, 3), normals: sampled(part.normals, 3), uvs: sampled(part.uvs, 2) });
/** A foot part, whole (with the normals three would compute). */
const wholeFoot = (role, part) => ({ role, vertices: part.positions.length / 3, positions: b64(part.positions), colors: b64(part.colors), normals: b64(footNormals(part.positions, part.indices)), indices: u16(part.indices) });
const digestFoot = (role, part) => ({ role, vertices: part.positions.length / 3, triangles: part.indices.length / 3, indexSha: sha(part.indices), positions: sampled(part.positions, 3), colors: sampled(part.colors, 3), normals: sampled(footNormals(part.positions, part.indices), 3) });

// ---- the two men -------------------------------------------------------------------------------------------------------------------------

const world = S.cases.duel('plate', 'tosei', 7);
const MEN = world.fighters.slice(0, 2);
const SKIN_HEX = 0xd9a07a; // (the page's own skin tone is the dress record's, slice W0; the bare control's colour is the page's fallback)
const hexOf = (value, fallback) => (value === undefined || value === null ? fallback : new THREE.Color(value).getHex());
const subset = (positions, centre, within) => {
  const keep = [];
  for (let v = 0; v < positions.length / 3; v += 1) if (Math.hypot(positions[v * 3] - centre[0], positions[v * 3 + 1] - centre[1], positions[v * 3 + 2] - centre[2]) < within) keep.push(v);
  return keep;
};
const frameDoubles = (frame) => [...frame.origin, ...frame.x, ...frame.y, ...frame.z, ...frame.end];
const fitDoubles = (fit) => (fit ? [1, fit.far.a, fit.far.b, fit.far.x, fit.far.z, fit.near.a, fit.near.b, fit.near.x, fit.near.z, fit.sleeved ? 1 : 0, fit.outerA, fit.outerB, fit.heel] : [0]);
const ankleDoubles = (fit) => (fit ? [1, fit.v, fit.front, fit.back, fit.inner, fit.outer] : [0]);
const coarse = (value) => (typeof value === 'number' ? Math.round(value * 250) / 250 : value && typeof value === 'object' ? Object.fromEntries(Object.entries(value).map(([name, inner]) => [name, coarse(inner)])) : value);

function manOf(fighter, index) {
  const body = fighter.body;
  const inputs = body.inputs;
  const corner = CORNER_COLORS[fighter.corner];
  const dress = W.dressFor(inputs, corner);
  const kind = W.handKind(inputs, O.glovedFists(inputs));
  const { cover } = handWear(kind, dress.look?.gloves ?? null, dress);
  const scale = body.heightM / HAND_BUILT_FOR;
  // (wardrobe.js buildHand :358-360, and buildFootwear :500, :506: the same expressions.)
  const heel = Math.round(((body.lengths?.wristToFist ?? bodyJs.ARM_LENGTHS.male.wristToFist * body.heightM) / scale) * 500) / 500;
  const face = Math.round((config.WORLD.fists.bare.radius / scale) * 500) / 500;
  const { girth, relief } = handBuild(body);
  const footScale = body.heightM / FOOT_BUILT_FOR;
  const ground = Math.round(((body.lengths?.ankle ?? F.FOOT.ankle * body.heightM) / footScale) * 1000) / 1000;
  const built = L.buildLoftBody(body, { ...L.baseLoftOptions(false), base: true });
  const frame = bodyJs.FRAMES[inputs.frame] ?? bodyJs.FRAMES.medium;
  const man = {
    key: `duel/${index}`,
    name: inputs.name,
    kind,
    cover,
    feetKind: dress.feet.kind,
    build: { frameBone: f64(frame.bone), bodyFat: f64(inputs.bodyFat ?? 0.16), age: f64(inputs.age ?? 30), female: inputs.sex === 'female' ? 1 : 0, girth: f64(girth), relief: f64(relief) },
    heelM: f64(heel),
    face: f64(face),
    girth: f64(girth),
    scale: f64(scale),
    ground: f64(ground),
    vertices: built.positions.length / 3,
  };
  // The wrist and the ankle as render.js :2775-2788 fits them, from the page's own loft (a subset of its points: the function ignores all but those
  // within 0.15 m of the wrist or 0.12 m of the ankle, and the golden checks the subset gives the answer the whole mesh does).
  man.wrists = [];
  man.ankles = [];
  const fits = {};
  for (const side of ['l', 'r']) {
    const armBone = rig.BONE[`${side}Forearm`];
    const armFrame = built.bindFrames[armBone];
    const handAt = built.bindPoints[bodyJs.P[`${side}Hand`]];
    const onArm = (vertex) => [0, 1, 2, 3].reduce((sum, k) => sum + (built.skinIndex[vertex * 4 + k] === armBone ? built.skinWeight[vertex * 4 + k] : 0), 0) >= 0.5;
    const isSkin = (vertex) => !built.regions || built.regions[vertex] === 'skin';
    const whole = H.wristFit(built.positions, armFrame, handAt, body.lengths.wristToFist, body.heightM / 1.8, onArm, isSkin);
    const keep = subset(built.positions, handAt, 0.5);
    const small = Float32Array.from(keep.flatMap((v) => [built.positions[v * 3], built.positions[v * 3 + 1], built.positions[v * 3 + 2]]));
    const part = H.wristFit(small, armFrame, handAt, body.lengths.wristToFist, body.heightM / 1.8, (v) => onArm(keep[v]), (v) => isSkin(keep[v]));
    if (JSON.stringify(whole) !== JSON.stringify(part)) throw new Error(`${man.key} ${side}: the wrist fit of the subset differs from the whole mesh's`);
    man.wrists.push({
      side,
      points: keep.length,
      positions: b64(small),
      onArm: u8(keep.map((v) => (onArm(v) ? 1 : 0))),
      isSkin: u8(keep.map((v) => (isSkin(v) ? 1 : 0))),
      frame: f64s(frameDoubles(armFrame)),
      at: f64s(handAt),
      heel: f64(body.lengths.wristToFist),
      scale: f64(body.heightM / 1.8),
      fit: f64s(fitDoubles(whole)),
    });
    fits[side] = { wrist: whole };
    // the ankle
    const footFrame = built.bindFrames[rig.BONE[`${side}Foot`]];
    const origin = footFrame.origin;
    const keepFoot = subset(built.positions, origin, 0.5);
    const smallFoot = Float32Array.from(keepFoot.flatMap((v) => [built.positions[v * 3], built.positions[v * 3 + 1], built.positions[v * 3 + 2]]));
    const regionCode = (v) => (built.regions[v] === 'boot' ? 1 : built.regions[v] === 'skin' ? 2 : 0);
    const results = {};
    for (const which of ['skin', 'boot', 'outer']) {
      const wholeFit = F.ankleFit(built.positions, built.regions, footFrame, side, which, body.heightM / 1.8);
      const smallFit = F.ankleFit(smallFoot, keepFoot.map((v) => built.regions[v]), footFrame, side, which, body.heightM / 1.8);
      if (JSON.stringify(wholeFit) !== JSON.stringify(smallFit)) throw new Error(`${man.key} ${side}: the ankle fit (${which}) of the subset differs from the whole mesh's`);
      results[which] = wholeFit;
    }
    const kinds = ['sabaton', 'kogake', 'bare', 'compactBoot', 'trainer', dress.feet.kind];
    const footFits = {};
    for (const k of new Set(kinds)) footFits[k] = F.footFit(k, (which) => F.ankleFit(built.positions, built.regions, footFrame, side, which, body.heightM / 1.8));
    man.ankles.push({
      side,
      points: keepFoot.length,
      positions: b64(smallFoot),
      region: u8(keepFoot.map(regionCode)),
      frame: f64s(frameDoubles(footFrame)),
      scale: f64(body.heightM / 1.8),
      skin: f64s(ankleDoubles(results.skin)),
      boot: f64s(ankleDoubles(results.boot)),
      outer: f64s(ankleDoubles(results.outer)),
      footFits: Object.entries(footFits).map(([k, v]) => ({ kind: k, fit: f64s(ankleDoubles(v)) })),
    });
    fits[side].ankle = footFits[dress.feet.kind];
    fits[side].ankles = results;
  }
  // The foot's inputs as buildFootwear builds them (wardrobe.js :499-511).
  const feet = dress.feet;
  man.feet = {
    design: { point: feet.point === undefined ? '' : f64(feet.point), lames: feet.lames ?? -1, rivets: feet.rivets ? 1 : 0, laced: feet.laced ? 1 : 0, socks: feet.socks ? 1 : 0 },
    palette: { upper: hexOf(feet.color ? dress.color(feet.color) : 0x17171c), accent: feet.accent === undefined ? -1 : hexOf(feet.accent), skin: SKIN_HEX, gold: hexOf(dress.armor?.gold ? dress.color(dress.armor.gold) : 0xd6a743), trim: feet.trim === undefined ? -1 : hexOf(feet.trim) },
    stuff: detail.clothMaterialOf({ feet: { kind: feet.kind } }, 'boot', { faction: O.factionOf(inputs), outfit: O.outfitOf(inputs).kind }) ?? '',
  };
  return { man, dress, fits, body, built };
}

const made = MEN.map(manOf);
const men = made.map((m) => m.man);

// ---- postures and the hands ------------------------------------------------------------------------------------------------------------

// What handview.js handHold gives: a name, and for a closed hand the handle's half thickness and slant (a handle's thickness is measured off
// the weapon: to 2 mm, up to HAND_VIEW.handleMost 0.034; slants HAND_VIEW.slants 0, 0.4, 0.8).
const HOLDS = [
  { hold: 'fist' }, { hold: 'rest' }, { hold: 'limp' }, { hold: 'open' }, { hold: 'hook' },
  { hold: 'grip', radius: 0.012, slant: 0 }, { hold: 'grip', radius: 0.02, slant: 0 }, { hold: 'grip', radius: 0.034, slant: 0 },
  { hold: 'slant', radius: 0.016, slant: 0.4 }, { hold: 'slant', radius: 0.024, slant: 0.8 }, { hold: 'grip', radius: 0.004, slant: 0 },
];
const holdJson = (hold) => ({ name: hold.hold, radius: hold.radius === undefined ? '' : f64(hold.radius), slant: hold.slant === undefined ? '' : f64(hold.slant) });
const poseDoubles = (pose) => [...pose.fingers.flat(), ...pose.thumb, pose.cup, pose.drop, pose.lean, ...pose.at];

const poses = [];
for (const [index, { man }] of made.entries()) {
  const heel = Number(man.heelM.split(' ')[0]);
  const face = Number(man.face.split(' ')[0]);
  const girth = Number(man.girth.split(' ')[0]);
  for (const hold of HOLDS) poses.push({ man: index, hold: holdJson(hold), pose: f64s(poseDoubles(H.handPose(hold, { heel, face, girth }))) });
}
// other builds' hands (a heavy frame's, a light one's) and the default heel and face
for (const [heel, face, girth] of [[0.0637, 0.042, 1], [0.055, 0.04, 0.85], [0.07, 0.046, 1.3]]) {
  for (const hold of [HOLDS[0], HOLDS[1], HOLDS[6], HOLDS[8]]) poses.push({ man: -1, hold: holdJson(hold), heel: f64(heel), face: f64(face), girth: f64(girth), pose: f64s(poseDoubles(H.handPose(hold, { heel, face, girth }))) });
}
// a blend half way between two postures (wardrobe.js geometryOf's cache steps)
const blends = [];
{
  const { man } = made[0];
  const heel = Number(man.heelM.split(' ')[0]);
  const face = Number(man.face.split(' ')[0]);
  const girth = Number(man.girth.split(' ')[0]);
  const a = H.handPose(HOLDS[1], { heel, face, girth });
  const b = H.handPose(HOLDS[6], { heel, face, girth });
  for (const t of [0, 1 / 3, 2 / 3, 1]) blends.push({ from: holdJson(HOLDS[1]), to: holdJson(HOLDS[6]), t: f64(t), pose: f64s(poseDoubles(H.handBlend(a, b, t))) });
}

const handJobs = [];
/** One hand: `full` whole arrays (else a digest). `fitted`: the man's own wrist fit (as buildHand rounds it); `man`: whose build. */
function hand(id, manIndex, { cover, side, detail: detailLevel = 'full', hold, turn = 0, fitted = true, full = false }) {
  const { man, fits } = made[manIndex];
  const heel = Number(man.heelM.split(' ')[0]);
  const face = Number(man.face.split(' ')[0]);
  const girth = Number(man.girth.split(' ')[0]);
  const pose = H.handPose(hold, { heel, face, girth });
  const fit = fitted && fits[side].wrist ? { ...coarse(fits[side].wrist), heel } : undefined;
  const result = H.handParts(pose, { side, fit, detail: detailLevel, girth, cover, wear: {}, turn });
  handJobs.push({
    id, man: manIndex, cover, side, detail: detailLevel, hold: holdJson(hold), turn: f64(turn), fitted: fit ? 1 : 0, triangles: result.triangles,
    parts: Object.entries(result.parts).map(([role, part]) => (full ? wholeHand(role, part) : digestHand(role, part))),
    full: full ? 1 : 0,
  });
}
// The two men's own hands, whole: both sides, the postures the duel's hands take, turned about the forearm as the weapon lies.
const T = (steps) => (steps / 16) * 2 * Math.PI;
hand('knight r grip', 0, { cover: made[0].man.cover, side: 'r', hold: HOLDS[6], full: true });
hand('knight l rest', 0, { cover: made[0].man.cover, side: 'l', hold: HOLDS[1], turn: T(3), full: true });
hand('knight r fist', 0, { cover: made[0].man.cover, side: 'r', hold: HOLDS[0], full: true });
hand('knight r grip low', 0, { cover: made[0].man.cover, side: 'r', hold: HOLDS[6], detail: 'low', full: true });
hand('samurai r grip', 1, { cover: made[1].man.cover, side: 'r', hold: HOLDS[6], full: true });
hand('samurai l rest', 1, { cover: made[1].man.cover, side: 'l', hold: HOLDS[1], turn: T(13), full: true });
hand('samurai r slant', 1, { cover: made[1].man.cover, side: 'r', hold: HOLDS[8], turn: T(2), full: true });
hand('samurai r grip low', 1, { cover: made[1].man.cover, side: 'r', hold: HOLDS[6], detail: 'low', full: true });
// The bare hand, the control (G1 draws a sphere there today): both sides, with and without the fit.
hand('bare r fist', 0, { cover: 'bare', side: 'r', hold: HOLDS[0], full: true });
hand('bare l rest nofit', 0, { cover: 'bare', side: 'l', hold: HOLDS[1], fitted: false, full: true });
// Every posture on both men's covers, and every other cover once on each side in two postures.
for (const [index, { man }] of made.entries()) {
  for (const side of ['l', 'r']) for (const hold of HOLDS) hand(`${man.key} ${side} ${hold.hold} ${hold.radius ?? ''}/${hold.slant ?? ''}`, index, { cover: man.cover, side, hold, turn: side === 'l' ? T(5) : 0 });
  hand(`${man.key} r grip low nofit`, index, { cover: man.cover, side: 'r', hold: HOLDS[6], detail: 'low', fitted: false });
}
for (const cover of Object.keys(H.HAND_WEAR)) {
  for (const side of ['l', 'r']) for (const hold of [HOLDS[0], HOLDS[6], HOLDS[1]]) hand(`cover ${cover} ${side} ${hold.hold}`, 0, { cover, side, hold, turn: side === 'l' ? T(2) : 0, fitted: side === 'r' });
  hand(`cover ${cover} r grip low`, 1, { cover, side: 'r', hold: HOLDS[6], detail: 'low' });
}

// ---- feet --------------------------------------------------------------------------------------------------------------------------------

const feetJobs = [];
const heelsOf = (heels) => (heels ? { point: f64(heels.point ?? 0.28), platform: f64(heels.platform ?? 0), pitch: f64(heels.pitch ?? 0), straps: heels.straps ?? 0, round: heels.round ? 1 : 0, block: heels.block ? 1 : 0 } : null);
function foot(id, { kind, feet = {}, heels = null, side, ground, fit, detailLevel = 'full', palette, stuff = null, full = false }) {
  const result = F.footwearParts(kind, { feet, heels, side, ground, fit, detail: detailLevel, palette, stuff });
  feetJobs.push({
    id, kind, side, detail: detailLevel, ground: f64(ground), fit: f64s(fit ? [fit.v, fit.front, fit.back, fit.inner, fit.outer] : []),
    design: { point: feet.point === undefined ? '' : f64(feet.point), lames: feet.lames ?? -1, rivets: feet.rivets ? 1 : 0, laced: feet.laced ? 1 : 0, socks: feet.socks ? 1 : 0 },
    heels: heelsOf(heels), palette: { upper: palette.upper ?? 0x3a2a20, accent: palette.accent ?? -1, skin: palette.skin ?? 0xd9a07a, gold: palette.gold ?? 0xd6a743, trim: palette.trim ?? -1 }, stuff: stuff ?? '',
    triangles: result.triangles, rise: f64(result.rise),
    parts: Object.entries(result.parts).map(([role, part]) => (full ? wholeFoot(role, part) : digestFoot(role, part))), full: full ? 1 : 0,
  });
}
const roundedFit = (fit) => fit && Object.fromEntries(Object.entries(fit).map(([name, value]) => [name, Math.round(value * 500) / 500]));
for (const [index, { man, dress, fits }] of made.entries()) {
  const feet = dress.feet;
  const palette = { upper: man.feet.palette.upper, accent: man.feet.palette.accent < 0 ? undefined : man.feet.palette.accent, skin: man.feet.palette.skin, gold: man.feet.palette.gold, trim: man.feet.palette.trim < 0 ? undefined : man.feet.palette.trim };
  const ground = Number(man.ground.split(' ')[0]);
  for (const side of ['l', 'r']) {
    const fit = roundedFit(fits[side].ankle) ?? undefined;
    foot(`${man.key} ${side} ${feet.kind}`, { kind: feet.kind, feet, heels: feet.heels ?? null, side, ground, fit, palette, stuff: man.feet.stuff, full: true });
    foot(`${man.key} ${side} ${feet.kind} low`, { kind: feet.kind, feet, heels: feet.heels ?? null, side, ground, fit, detailLevel: 'low', palette, stuff: man.feet.stuff, full: true });
    foot(`${man.key} ${side} ${feet.kind} nofit`, { kind: feet.kind, feet, heels: feet.heels ?? null, side, ground, palette, stuff: man.feet.stuff });
  }
}
// the bare foot, the control (G1 draws a box there today), whole on both sides
{
  const { man, fits } = made[0];
  const palette = { upper: 0x17171c, skin: SKIN_HEX, gold: 0xd6a743 };
  const ground = Number(man.ground.split(' ')[0]);
  for (const side of ['l', 'r']) foot(`bare ${side}`, { kind: 'bare', side, ground, fit: roundedFit(fits[side].ankles.skin) ?? undefined, palette, full: true });
}
// every kind once on each side, on the reference fit, with a heel where it takes one; and a sabaton in other designs
const REF = { palette: { upper: 0x5a3a28, accent: 0xb5482a, skin: SKIN_HEX, gold: 0xd6a743, trim: 0x6a4a2a }, ground: F.FOOT.ankle * 1.8 };
const HEELED = {
  dressShoe: { pitch: 0.18, point: 0.4 }, heelAnkleBoot: { pitch: 0.35, point: 0.5, block: false }, platformShoe: { pitch: 0.3, point: 0.42, platform: 0.02, block: true, straps: 2, round: true },
  ridingBoot: { pitch: 0.12, point: 0.3 }, ottomanBoot: { pitch: 0.1, point: 0.3 },
};
for (const kind of Object.keys(F.FOOTWEAR)) {
  for (const side of ['l', 'r']) {
    const common = { kind, side, ground: REF.ground, palette: REF.palette };
    foot(`kind ${kind} ${side}`, { ...common, feet: kind === 'sabaton' ? { point: 0.08, lames: 4, rivets: true } : { laced: true, socks: true }, stuff: kind === 'sandal' ? 'straw' : null });
    if (HEELED[kind]) foot(`kind ${kind} ${side} heeled`, { ...common, feet: { laced: true }, heels: HEELED[kind] });
  }
  foot(`kind ${kind} l low`, { kind, side: 'l', ground: REF.ground, palette: REF.palette, detailLevel: 'low' });
}
for (const [id, feet] of Object.entries({ 'sabaton six lames': { point: 0.12, lames: 6, rivets: true }, 'sabaton plain': {} })) foot(`${id} r`, { kind: 'sabaton', feet, side: 'r', ground: REF.ground, palette: REF.palette });

// ---- the sway ---------------------------------------------------------------------------------------------------------------------------

const STEPS = 900;
const QUANTUM = 0.001;
function duelParticles() {
  // (As replay.mjs runs the fight: the simulation steps on Node's own sine and cosine, not the page's that makeThree installed.)
  restoreNodeMath();
  try {
    const w = S.cases.duel('plate', 'tosei', 7);
    const q = Math.fround(QUANTUM);
    const out = [];
    const frame = () => out.push(w.fighters.map((fighter) => Array.from({ length: 15 }, (_, p) => [0, 1, 2].map((axis) => Math.fround(Math.fround(Math.round(fighter.x[p * 3 + axis] / QUANTUM)) * q)))));
    frame();
    for (let step = 0; step < STEPS; step += 1) {
      S.thinkAll(w, 1 / 60);
      S.step(w, 1 / 60);
      frame();
    }
    return out;
  } finally {
    installPageMath();
  }
}
const particles = duelParticles();

const RUNS = [
  { key: 'knight, steady', man: 0, frames: 901, stride: 3, dts: [1 / 60], soft: 0, wet: 0 },
  { key: 'samurai, soft swing', man: 1, frames: 901, stride: 3, dts: [1 / 60], soft: 1, wet: 0 },
  { key: 'knight, wet and an irregular step, placed anew at 120', man: 0, frames: 361, stride: 2, dts: [1 / 60, 1 / 30, 0.05, 1 / 144, 0, 1 / 90], soft: 1, wet: 0.6, jumpAt: 120, jump: 3 },
  { key: 'samurai, half wet, soft eased in and out', man: 1, frames: 361, stride: 2, dts: [1 / 120, 1 / 60, 1 / 25], soft: 0.5, wet: 0.3, softFlip: 180 },
];
const swayRuns = RUNS.map((run) => {
  const body = made[run.man].body;
  const swing = new sway.ClothSwing(rig.BONES.length);
  swing.wet.value = run.wet;
  swing.softWanted = run.soft;
  let previous = null;
  const swings = [];
  const hems = [];
  const clocks = [];
  const softs = [];
  const targets = [];
  for (let frame = 0; frame < run.frames; frame += 1) {
    let points = particles[frame][run.man];
    if (run.jumpAt !== undefined && frame >= run.jumpAt) points = points.map(([x, y, z]) => [x + run.jump, y, z]);
    const frames = rig.coherentFrames(rig.boneFrames(points, body), previous);
    previous = frames;
    if (run.softFlip !== undefined && frame === run.softFlip) swing.softWanted = 0;
    const dt = run.dts[frame % run.dts.length];
    swing.update(frames, dt);
    if (frame % run.stride === 0) {
      swings.push(...swing.uniform.value);
      hems.push(...swing.hem.value);
      clocks.push(swing.clock.value, swing.soft.value);
    }
    if (frame % 100 === 0) targets.push(...frames.flatMap((f) => f.end));
  }
  return {
    key: run.key, man: run.man, frames: run.frames, stride: run.stride, dts: f64s(run.dts), soft: f64(run.soft), wet: f64(run.wet), softFlip: run.softFlip ?? -1, jumpAt: run.jumpAt ?? -1, jump: f64(run.jump ?? 0),
    swing: f32(swings), hem: f32(hems), clocks: f64s(clocks),
    // the bones' far ends every 100 frames, as the C# test checks its own bones against (the fight is the same fight)
    targets: f64s(targets),
    state: { at: f32(swing.at), speed: f32(swing.speed), was: f32(swing.was), pace: f32(swing.pace), chain: f32(swing.chain), chainSpeed: f32(swing.chainSpeed) },
  };
});
const sampleFrames = [0, 1, 300, 600, 900];
const particleSamples = [0, 1].map((man) => ({ man, frames: sampleFrames.map((frame) => ({ frame, values: f64s(particles[frame][man].flat()) })) }));

// ---- the wind ---------------------------------------------------------------------------------------------------------------------------

const TIMES = [0, 0.37, 1, 2.5, 7.7, 16.1, 30, 61.3, 123.4, 300, 599.9, 1800];
const WEATHERS = [null, { wind: { speed: 9, gust: 0.7, toward: [0, -2] } }, { wind: { gust: 0.1 } }, { fog: true }];
const windPlaces = Object.keys(wind.PLACE_WIND);
const placeJson = [];
for (const place of [...windPlaces, 'nowhere']) {
  for (const [w, weather] of WEATHERS.entries()) {
    const base = wind.placeWind(place, weather);
    const now = TIMES.map((time) => { const out = wind.windNow(base, time); return [out.x, out.z, out.speed]; });
    placeJson.push({ place, weather: w, base: f64s([base.x, base.z, base.speed, base.gust]), now: f64s(now.flat()) });
  }
}
// updateClothWind: the shared uniforms and the air now, for a view of each place at the times, the way carried from one to the next as the page does
const uniforms = clothwind.clothWindUniforms();
const clothWindJson = [];
for (const place of windPlaces) {
  const view = { place };
  const rows = [];
  for (const time of [0, 0.37, 1, 7.7, 30, 123.4, 599.9]) {
    clothwind.updateClothWind(view, { time });
    rows.push(uniforms.uWindStrength.value, uniforms.uWindWay.value.x, uniforms.uWindWay.value.y, uniforms.uWindTime.value, clothwind.AIR_NOW.x, clothwind.AIR_NOW.z, clothwind.AIR_NOW.speed);
  }
  clothWindJson.push({ place, rows: f64s(rows) });
}

// ---- the file ----------------------------------------------------------------------------------------------------------------------------

function make() {
  const json = {
    version: 1,
    source: 'unity/Tools~/golden/handsfeet.mjs',
    spec: { sway: JSON.stringify(sway.CLOTH_SWAY), windTimes: f64s(TIMES), sample: SAMPLE },
    men,
    poses,
    blends,
    hands: handJobs,
    feet: feetJobs,
    wind: placeJson,
    clothWind: clothWindJson,
    particleSamples,
    sway: swayRuns,
  };
  return `${JSON.stringify(json, null, 1)}\n`;
}

const text = make();
if (process.argv.includes('--check')) {
  const same = existsSync(OUT) && readFileSync(OUT, 'utf8').replace(/\r\n/g, '\n') === text.replace(/\r\n/g, '\n');
  console.log(`handsfeet.json: ${text.length} bytes, ${same ? 'the same as the file on disk' : 'DIFFERENT or missing'}`);
  process.exit(same ? 0 : 1);
}
writeFileSync(OUT, text, 'utf8');
console.log(`handsfeet.json: ${text.length} bytes, ${men.length} men, ${poses.length} poses, ${handJobs.length} hands, ${feetJobs.length} feet, ${swayRuns.length} sway runs, ${placeJson.length} winds`);
