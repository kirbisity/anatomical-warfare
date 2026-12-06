// What the Unity viewer draws a man's helmet, plume, crest and scabbard with (slice G4-W2): the JS page's own meshes, built once here for the men of every
// fight the recorder keeps (golden/helmets.mjs walks replay.mjs REPLAYS: the pilots, duel-field and duel-sengoku; F2) and written as one data file. src/wardrobe.js buildHeadgear (the sallet and bevor, the kabuto with its menpo mask and haguma plume), buildHeadProp (the
// knight's plume, the samurai's crest) and buildSwinging (the dagger's and the wakizashi's scabbard, buildSheath) run unchanged, with THREE the part of three.js r128
// written out in threelite.mjs and with the helmets' sheets "loaded" by a stub Image, so helmMapsReady() is true and the page's own helmet is built, not the
// fallback Node would draw (helmmaps.js helmMapsReady wants an Image and a document). The sheets' pixels are not read by any geometry: the stub only records which
// sheet (and which of its maps) a material wears; the pixels are unity/Tools~/convert-helmsheets.mjs's.
//
// A man's pieces are baked in the frame of what carries them, as render.js builds them:
//   anchor 0, the head's group: headView.group, which updateFighterView sets from the head bone's frame, its origin moved down the bone's y by headRadius * HEAD_SEAT,
//           and scaled by HEAD_SCALE (render.js:4822). The helmet is a child of it with HELM_SPAN's scale (render.js:2801; `widen` is 1: it needs the drawn head's breadth, G5's),
//           and so are the worn props. The fit (headfit.js, render.js fitMasksToFace) is not baked in: Head/HelmetFit.cs does it on these pieces (G4-W2b; file v2 carries each group's fit block, and its points in double).
//   anchor 1, the hips' group: the pelvis bone's frame with its origin at the pelvis particle (render.js:4826), which the scabbards hang from.
// What each builder returns is a tree of meshes; it is flattened to one mesh a piece (a piece: a group of the man, one sheet, one way of lighting it): every mesh's
// vertices carried to the anchor's frame by its world matrix (positions, and normals by the inverse transpose), an InstancedMesh expanded, a double-sided material drawn
// as two single-sided sets of triangles (the back one reversed, its normals turned, its colour's alpha 255), per-vertex albedo (a geometry's `color` attribute times the
// material's colour), roughness (x100) and metalness (x255).
//
// Not carried: the ink outlines (`userData.outline`), the toon material's bands (the Unity shader lights it as a plain material), the steel's reflection (`envMap`), the
// swing of the shikoro, the haguma plume and the hanging mail (they are drawn at rest: the page moves them with the head, pagodaSwing, maneSwing, hangingSwing),
// `armourDecorMaterial`'s brass decoration over the steel (a shader on the page; the knight's brass bands), the cloth atlas of `clothPropMaterial` on a hat's cloth.
//
// File format (little endian, one gzip stream, mtime 0): "HHMB" u16 version(1) u16 pieces; each piece:
//   str key (u8 length, UTF-8: "<man>:<group>:<n>"), u8 anchor (0 head, 1 hips), str group ("headgear", "prop:plume", "prop:crest", "sheath", "hilt:<weapon>"),
//   str sheet ("" none), u8 mode (0 plain; 1 helm sheet: albedo x colour, normal, orm, the normal's alpha < 0.5 cut away; 2 lacquer war mask: helmmaps.js maskMaterial;
//   3 steel war mask: maskSteelMaterial), u8 relief (normal scale x100), u8 flags (bit 0: the normal's alpha < 0.5 is cut away; the war masks always cut), u32 maskTint (0xRRGGBB, mode 2), u32 vertices, u32 indices,
//   then f32 positions[3n], f32 normals[3n], f32 uv[2n], u8 rgba[4n] (albedo sRGB bytes; alpha 255: a back face, modes 2 and 3), u8 rough[n] (x100), u8 metal[n] (x255),
//   u16 or u32 indices (u16 while n <= 65535). All in the JS world's axes, z not mirrored (the viewer mirrors it, as it does every JS mesh).

import { gzipSync } from 'node:zlib';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { makeDocument, makeThree, Matrix4, state, Vector3 } from './threelite.mjs';

const ROOT = join(import.meta.dirname, '..', '..');
export const MESH_VERSION = 2;
export const CORNER_COLORS = { red: 0xc8262c, blue: 0x2457c5 };
const f32 = Math.fround;
const byte = (v) => Math.max(0, Math.min(255, Math.round(v)));

let source = null;
/** The page's modules, loaded once with THREE, `document` and a stub `Image` in place (they stay: the builders read them when they run). */
export async function loadHelmetSource() {
  if (source) return source;
  globalThis.THREE = makeThree();
  globalThis.document = makeDocument();
  const sheets = new Map();
  // A stub Image: setting src "loads" at once, and remembers which sheet and map the data URL is (helmmaps.js helmMapSheet: image.onload sets texture.image).
  globalThis.Image = class StubImage {
    set src(value) {
      this._src = value;
      this.width = 512;
      this.height = 512;
      this.sheet = sheets.get(value) ?? null;
      if (typeof this.onload === 'function') this.onload();
    }
    get src() { return this._src; }
  };
  const W = await import(pathToFileURL(join(ROOT, 'src', 'wardrobe.js')).href);
  await import(pathToFileURL(join(ROOT, 'src', 'knighthelms.js')).href);
  const { HELM_MAP_DATA } = await import(pathToFileURL(join(ROOT, 'src', 'helmmaps-data.js')).href);
  for (const [name, data] of Object.entries(HELM_MAP_DATA)) {
    for (const kind of ['albedo', 'normal', 'orm']) sheets.set(`data:image/webp;base64,${data[kind]}`, { name, kind });
  }
  const forms = await import(pathToFileURL(join(ROOT, 'src', 'helmforms.js')).href);
  const base = await import(pathToFileURL(join(ROOT, 'src', 'basebody.js')).href);
  source = { W, HELM_SPAN: forms.HELM_SPAN, BASE_BODY: base.BASE_BODY, forms };
  return source;
}

/** render.js:105-109. */
export function headSeat(BASE_BODY) {
  const { size, smaller, seat, lift } = BASE_BODY.head;
  return { scale: size * (1 - smaller), seat: seat - lift };
}

/** A material as the viewer needs it: its colour, roughness, metalness, sheet, mode, cut, relief, side. */
function materialOf(material) {
  const image = material.map?.image;
  const sheet = image?.sheet ?? null;
  let mode = 0;
  let tint = 0;
  let cut = false;
  const key = typeof material.customProgramCacheKey === 'function' ? material.customProgramCacheKey() : '';
  if (sheet) {
    if (key === 'war-mask') { mode = 2; tint = material.userData.crowdColor ?? 0; } else if (key === 'war-mask-steel') mode = 3; else mode = 1;
    cut = key === 'helm-cut';
  }
  const toon = Boolean(material.isMeshToonMaterial);
  const roughness = toon ? material.userData.wetRough ?? 0.6 : material.roughness;
  // A map painted on a canvas (the Chinese helmets' sheets, chinahelmview.js, drawn with the page's 2D canvas, which Node has none of): it is carried as the colour it was
  // first filled with (the finish), times the material's colour; its hammering, glyphs, rivets and relief are not drawn.
  let hex = material.color.getHex();
  const fill = !sheet && typeof material.map?.userData?.fill === 'string' ? /^#([0-9a-f]{6})$/i.exec(material.map.userData.fill) : null;
  if (fill) {
    const f = parseInt(fill[1], 16);
    const channel = (shift) => byte((((hex >> shift) & 255) * ((f >> shift) & 255)) / 255);
    hex = (channel(16) << 16) | (channel(8) << 8) | channel(0);
  }
  return {
    hex,
    rough: byte(roughness * 100),
    metal: byte((toon ? 0 : material.metalness ?? 0) * 255),
    sheet: sheet?.name ?? '',
    mode,
    tint,
    relief: mode === 3 ? 80 : 100,
    cut,
    double: material.side === 2,
    opaque: !(material.transparent && material.opacity < 1),
  };
}

const runsOf = (geometry, total) => (geometry.groups?.length ? geometry.groups.map((g) => [g.start, Math.min(g.count, total - g.start), g.materialIndex ?? 0]) : [[0, total, 0]]);

/** Flatten a built object (updateMatrixWorld done) into pieces, one per (sheet, mode, tint, relief) class of its meshes' materials. */
function flatten(root, accept = null) {
  root.updateMatrixWorld();
  const classes = new Map();
  // What the fit (headfit.js, render.js fitMasksToFace) needs to know of a mesh: whether it is a war mask (flag 2) or a piece set on one (flag 4: a hook, the moustache), which
  // object it is (each such object is a piece of its own: it is moved by itself), and whether it hangs (flag 8: userData.hangs, a coif, an aventail, a plume).
  let mesh = { flags: 0, object: -1, point: [0, 0, 0], axis: [1, 0, 0] };
  const masks = new Map();
  const classOf = (m) => {
    const id = `${m.sheet}|${m.mode}|${m.tint}|${m.relief}|${m.cut}|${mesh.flags}|${mesh.object}`;
    if (!classes.has(id)) classes.set(id, { sheet: m.sheet, mode: m.mode, tint: m.tint, relief: m.relief, cut: m.cut, flags: mesh.flags, point: mesh.point, axis: mesh.axis, positions: [], normals: [], uvs: [], colours: [], rough: [], metal: [], indices: [] });
    return classes.get(id);
  };
  const emit = (geometry, matrixWorld, materials, instance) => {
    const matrix = instance ? new Matrix4().multiplyMatrices(matrixWorld, instance) : matrixWorld;
    const e = matrix.elements;
    const a = e[0], b = e[4], c = e[8], d = e[1], f = e[5], g = e[9], h = e[2], i = e[6], j = e[10];
    const det = a * (f * j - g * i) - b * (d * j - g * h) + c * (d * i - f * h);
    const inv = det === 0 ? 0 : 1 / det;
    const n = [(f * j - g * i) * inv, (g * h - d * j) * inv, (d * i - f * h) * inv, (c * i - b * j) * inv, (a * j - c * h) * inv, (b * h - a * i) * inv, (b * g - c * f) * inv, (c * d - a * g) * inv, (a * f - b * d) * inv];
    const position = geometry.attributes.position, normal = geometry.attributes.normal, uv = geometry.attributes.uv, colour = geometry.attributes.color;
    const count = position.count;
    const v = new Vector3();
    const mats = materials.map(materialOf);
    const copies = new Map();
    const copy = (materialIndex, back) => {
      const key = materialIndex * 2 + (back ? 1 : 0);
      if (copies.has(key)) return copies.get(key);
      const m = mats[Math.min(materialIndex, mats.length - 1)];
      const piece = classOf(m);
      const at = piece.positions.length / 3;
      const mat = materials[Math.min(materialIndex, materials.length - 1)];
      for (let k = 0; k < count; k += 1) {
        v.set(position.getX(k), position.getY(k), position.getZ(k)).applyMatrix4(matrix);
        piece.positions.push(v.x, v.y, v.z); // (double: written as float32, and in double beside it for a piece the fit moves)
        const nx = normal.getX(k), ny = normal.getY(k), nz = normal.getZ(k);
        let x = n[0] * nx + n[1] * ny + n[2] * nz, y = n[3] * nx + n[4] * ny + n[5] * nz, z = n[6] * nx + n[7] * ny + n[8] * nz;
        const l = Math.sqrt(x * x + y * y + z * z) || 1;
        x /= l; y /= l; z /= l;
        if (back) { x = -x; y = -y; z = -z; }
        piece.normals.push(f32(x), f32(y), f32(z));
        piece.uvs.push(uv ? f32(uv.getX(k)) : 0, uv ? f32(uv.getY(k)) : 0);
        let r = (m.hex >> 16) & 255, gC = (m.hex >> 8) & 255, bC = m.hex & 255;
        if (mat.vertexColors && colour) { r = byte(r * colour.getX(k)); gC = byte(gC * colour.getY(k)); bC = byte(bC * colour.getZ(k)); }
        piece.colours.push(r, gC, bC, back ? 255 : 0);
        piece.rough.push(m.rough);
        piece.metal.push(m.metal);
      }
      copies.set(key, at);
      return at;
    };
    const index = geometry.index ? geometry.index.array : null;
    const total = index ? index.length : count;
    const mirrored = det < 0;
    for (const [start, runCount, groupMaterial] of runsOf(geometry, total)) {
      const materialIndex = Math.min(groupMaterial, mats.length - 1);
      const m = mats[materialIndex];
      if (!m.opaque) throw new Error('helmetbake: a translucent material (not carried)');
      const piece = classOf(m);
      for (const back of m.double ? [false, true] : [false]) {
        const at = copy(materialIndex, back);
        for (let t = start; t + 2 < start + runCount; t += 3) {
          const tri = index ? [index[t], index[t + 1], index[t + 2]] : [t, t + 1, t + 2];
          const flip = back !== mirrored;
          piece.indices.push(at + tri[0], at + (flip ? tri[2] : tri[1]), at + (flip ? tri[1] : tri[2]));
        }
      }
    }
  };
  root.traverse((object) => {
    if (!object.isMesh || object.userData.outline) return;
    for (let p = object; p; p = p.parent) if (p.visible === false) return;
    if (accept && !accept(object)) return;
    const materials = [].concat(object.material ?? []);
    // (flag 32: an InstancedMesh; headtuck.js reads its base geometry once, at the mesh's own matrix, and never its instances: the fit leaves such a piece out of what it measures)
    mesh = { flags: (object.userData.hangs ? 8 : 0) | (object.isInstancedMesh ? 32 : 0), object: -1, point: [0, 0, 0], axis: [1, 0, 0] };
    for (let p = object; p && p !== root; p = p.parent) {
      if (!p.userData.warMask && !p.userData.maskPiece) continue;
      if (!masks.has(p)) masks.set(p, masks.size);
      // (fitMasksToFace scales the object's x and its position's x: along its own x axis, which is the x axis of its rotation, from its position)
      const q = p.quaternion;
      const axis = [1 - 2 * (q.y * q.y + q.z * q.z), 2 * (q.x * q.y + q.w * q.z), 2 * (q.x * q.z - q.w * q.y)];
      mesh = { flags: mesh.flags | (p.userData.warMask ? 2 : 4), object: masks.get(p), point: [p.position.x, p.position.y, p.position.z], axis };
      break;
    }
    if (object.isInstancedMesh) {
      for (let k = 0; k < object.count; k += 1) emit(object.geometry, object.matrixWorld, materials, new Matrix4().fromArray(object.instanceMatrix.array, k * 16));
    } else emit(object.geometry, object.matrixWorld, materials, null);
  });
  return [...classes.values()].filter((piece) => piece.indices.length > 0);
}

/**
 * One man's pieces. `fighter` is a world's fighter (body, corner); returns { key, headRadius, heightM, pieces: [{ key, anchor, group, sheet, mode, ... arrays }] } in the
 * order head gear, head props (the body's accessories, in order), then the hips' scabbards and their hilts.
 * `fit` (the golden of the fit only: golden/helmetfit.mjs): { headView, fitHeadgear, fitMasks }, the page's headfit.js and render.js fitMasksToFace run on a head, to bake the
 * pieces as the page draws them fitted to it; the unfitted pieces are what the data file holds, and the C# fit (Head/HelmetFit.cs) is held to the fitted ones.
 */
export async function bakeMan(key, fighter, fit = null) {
  const { W, HELM_SPAN, BASE_BODY, forms } = await loadHelmetSource();
  const { scale: headScale, seat } = headSeat(BASE_BODY);
  const body = fighter.body;
  const corner = CORNER_COLORS[fighter.corner];
  const THREE = globalThis.THREE;
  state.building = true;
  try {
    const dress = W.dressFor(body.inputs, corner);
    // render.js:2756-2757, 2748: the colours of the dress and the plain steel of the man's armour (its role colour)
    const skin = new THREE.Color(0xc8a080);
    const colors = W.roleColors(dress, skin);
    const garmentColors = { ...colors, accent: dress.feet.accent };
    const plainSteel = W.steelMaterial(null, { vertexColors: false, color: colors.steel });
    const pieceDecor = dress.armor?.decor ?? dress.head?.decor;
    if (pieceDecor) plainSteel.userData.decor = pieceDecor;
    const pieces = [];
    // `fit`: what headfit.js fitHeadgear is given of the group (its kind, its own position and scale in the head's frame, whether the helmet is made to the game's head and
    // so widened to a broader one: render.js:2800), and flag 16 on its pieces says the helmet is `fitted`
    const add = (anchor, group, root, accept = null, fit = null) => {
      flatten(root, accept).forEach((piece, n) => pieces.push({ key: `${key}:${group}:${n}`, anchor, group, fit, ...piece, flags: piece.flags | (fit?.fitted ? 16 : 0) }));
    };
    const head = fit ? fit.headView.group : new THREE.Group();
    const fits = [];
    // (the head the fit measures is in the group while the pieces are flattened: it is not one of them)
    const bare = fit ? (object) => object !== fit.headView.shell.mesh : null;
    const headgear = W.buildHeadgear(body, dress.head, garmentColors, plainSteel, corner, { lowDetail: false });
    if (headgear) {
      const [spanX, spanY, spanZ] = HELM_SPAN[dress.head?.kind] ?? [1, 1, 1];
      // render.js:2800: a helmet made to the game's head, widened to a broader one
      const widen = fit && headgear.fitted && fit.headView.breadth > forms.HELM_HEAD_BREADTH ? fit.headView.breadth / forms.HELM_HEAD_BREADTH : 1;
      headgear.group.scale.set(spanX, spanY, spanZ * widen);
      head.add(headgear.group);
      const at = headgear.group.position;
      const info = { kind: dress.head?.kind ?? '', origin: [at.x, at.y, at.z], span: [spanX, spanY, spanZ], fitted: Boolean(headgear.fitted), breadth: forms.HELM_HEAD_BREADTH };
      if (fit) {
        fits.push({ group: 'headgear', widen, done: fit.fitHeadgear(fit.headView, headgear.group, dress.head.kind, body.lengths.headRadius) });
        fit.fitMasks(headgear.group, head);
      }
      add(0, 'headgear', head, bare, info);
      head.remove(headgear.group);
    }
    for (const kind of body.inputs.accessories ?? []) {
      const worn = W.buildHeadProp(kind, body, dress, garmentColors, plainSteel, corner);
      if (!worn) continue;
      head.add(worn);
      const info = { kind, origin: [worn.position.x, worn.position.y, worn.position.z], span: [worn.scale.x, worn.scale.y, worn.scale.z], fitted: false, breadth: forms.HELM_HEAD_BREADTH };
      if (fit) fits.push({ group: `prop:${kind}`, widen: 1, done: fit.fitHeadgear(fit.headView, worn, kind, body.lengths.headRadius) });
      add(0, `prop:${kind}`, head, bare, info);
      head.remove(worn);
    }
    const hips = new THREE.Group();
    const collar = new THREE.Group();
    W.buildSwinging(body, dress, collar, hips, corner);
    // the scabbards, then each hilt apart (render.js:4767 hides a hilt while its weapon is in the man's hand)
    const hilts = hips.userData.hilts ?? [];
    add(1, 'sheath', hips, (object) => !hilts.some((hilt) => isInside(object, hilt)));
    for (const hilt of hilts) add(1, `hilt:${hilt.userData.sheathHilt}`, hips, (object) => isInside(object, hilt));
    return { key, headRadius: body.lengths.headRadius, heightM: body.heightM, headScale, headSeat: seat, kinds: { head: dress.head?.kind ?? '', design: dress.head?.design ?? '' }, fitted: Boolean(headgear?.fitted), fits, pieces };
  } finally {
    state.building = false;
  }
}

function isInside(object, ancestor) {
  for (let p = object; p; p = p.parent) if (p === ancestor) return true;
  return false;
}

/** The data file's bytes (gzip) for these men's pieces. */
export function encode(men) {
  const parts = [];
  const all = men.flatMap((man) => man.pieces);
  const header = Buffer.alloc(8);
  header.write('HHMB', 0, 'latin1');
  header.writeUInt16LE(MESH_VERSION, 4);
  header.writeUInt16LE(all.length, 6);
  parts.push(header);
  const str = (text) => {
    const bytes = Buffer.from(text, 'utf8');
    return Buffer.concat([Buffer.from([bytes.length]), bytes]);
  };
  for (const piece of all) {
    const n = piece.positions.length / 3;
    const wide = n > 65535;
    const fixed = Buffer.alloc(4 + 4 + 4);
    fixed.writeUInt8(piece.anchor, 0);
    fixed.writeUInt8(piece.mode, 1);
    fixed.writeUInt8(piece.relief, 2);
    fixed.writeUInt8((piece.cut ? 1 : 0) | ((piece.flags ?? 0) & 0xfe), 3);
    fixed.writeUInt32LE(piece.tint >>> 0, 4);
    fixed.writeUInt32LE(n, 8);
    parts.push(str(piece.key), str(piece.group), str(piece.sheet), fixed);
    // the fit block: the group's fit kind, its position (3), scale (3) in the head's frame, the point (3) and x axis (3) of the war mask or the piece set on it that is moved
    // by itself (render.js fitMasksToFace), and the breadth of the head the helmets were made on (helmforms.js HELM_HEAD_BREADTH)
    const fit = piece.fit;
    parts.push(str(fit?.kind ?? ''), Buffer.from(Float64Array.from([...(fit?.origin ?? [0, 0, 0]), ...(fit?.span ?? [1, 1, 1])]).buffer), Buffer.from(Float32Array.from([...(piece.point ?? [0, 0, 0]), ...(piece.axis ?? [1, 0, 0])]).buffer), Buffer.from(Float64Array.of(fit?.breadth ?? 0).buffer));
    const count = Buffer.alloc(4);
    count.writeUInt32LE(piece.indices.length);
    parts.push(count);
    parts.push(Buffer.from(Float32Array.from(piece.positions).buffer));
    parts.push(Buffer.from(Float32Array.from(piece.normals).buffer));
    parts.push(Buffer.from(Float32Array.from(piece.uvs).buffer));
    parts.push(Buffer.from(Uint8Array.from(piece.colours).buffer));
    parts.push(Buffer.from(Uint8Array.from(piece.rough).buffer));
    parts.push(Buffer.from(Uint8Array.from(piece.metal).buffer));
    parts.push(Buffer.from((wide ? Uint32Array : Uint16Array).from(piece.indices).buffer));
    // (a piece the fit moves also holds its points as the page reads them, in double: headfit.js transforms its float32 geometry in double, and a point rounded to float32 in the head's frame measures 1e-8 off)
    if (fit?.kind) parts.push(Buffer.from(Float64Array.from(piece.positions).buffer));
  }
  return gzipSync(Buffer.concat(parts), { level: 9 });
}
