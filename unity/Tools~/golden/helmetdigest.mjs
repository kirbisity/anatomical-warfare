// A digest of what the page's helmet builders make for the duel's two men, per mesh, for checking threelite.mjs against the real three.js r128 (slice G4-W2; as
// threedigest.mjs does for the weapons). Node 22, no change to src/.
//
//   node unity/Tools~/golden/helmetdigest.mjs <worktree root>        prints one JSON object { "<man>:<builder>": "<sha256 of the digest, first 16 hex>", ... } and, with --meshes,
//                                                                    one line a mesh (vertex and index counts, weighted sums of position, normal and index, matrixWorld)
//
// In the game page (real three, real Image): run the same `digest(root)` over buildHeadgear(...).group, buildHeadProp(...) and the hips group buildSwinging fills, for the
// same two men (their bodies from the duel world: S.cases.duel('plate', 'tosei', 7); corner colours red 0xc8262c, blue 0x2457c5; steel = steelMaterial(null, {vertexColors:false,
// color: roleColors(dress, skin).steel}); the head group scaled by HELM_SPAN[kind], as helmetbake.mjs does) and compare. Outlines (`userData.outline`) are left out of the digest.
// The page's Float32BufferAttribute and Math.sin / Math.cos are Chrome's (the page's), threelite installs correctly rounded sin and cos, which is the page's.

import { createHash } from 'node:crypto';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';

const WT = process.argv[2];
if (!WT) throw new Error('usage: helmetdigest.mjs <worktree root> [--meshes]');
const { loadSource } = await import(pathToFileURL(join(WT, 'unity', 'Tools~', 'probe', 'corpus.mjs')).href);
const S = await loadSource();
const { loadHelmetSource } = await import(pathToFileURL(join(WT, 'unity', 'Tools~', 'helmetbake.mjs')).href);
const lite = await import(pathToFileURL(join(WT, 'unity', 'Tools~', 'threelite.mjs')).href);
const { W, HELM_SPAN } = await loadHelmetSource();
const THREE = globalThis.THREE;

export function digest(root) {
  root.updateMatrixWorld(true);
  const out = [];
  root.traverse((o) => {
    if (!o.isMesh || o.userData.outline) return;
    const g = o.geometry;
    const p = g.attributes.position.array;
    const n = g.attributes.normal?.array;
    const uv = g.attributes.uv?.array;
    const idx = g.index?.array;
    let s = 0, t = 0, v = 0, u = 0;
    for (let i = 0; i < p.length; i += 1) s += p[i] * ((i % 7) + 1);
    if (n) for (let i = 0; i < n.length; i += 1) t += n[i] * ((i % 5) + 1);
    if (uv) for (let i = 0; i < uv.length; i += 1) v += uv[i] * ((i % 3) + 1);
    if (idx) for (let i = 0; i < idx.length; i += 1) u += idx[i] * ((i % 3) + 1);
    const m = o.matrixWorld.elements.reduce((a, e, i) => a + e * (i + 1), 0);
    out.push([p.length, idx ? idx.length : 0, s, t, v, u, m, o.isInstancedMesh ? o.count : 0].join(','));
  });
  return out;
}

const world = S.cases.duel('plate', 'tosei', 7);
const corners = { red: 0xc8262c, blue: 0x2457c5 };
const result = {};
lite.state.building = true;
world.fighters.forEach((fighter, index) => {
  const body = fighter.body;
  const corner = corners[fighter.corner];
  const dress = W.dressFor(body.inputs, corner);
  const colors = W.roleColors(dress, new THREE.Color(0xc8a080));
  const garment = { ...colors, accent: dress.feet.accent };
  const steel = W.steelMaterial(null, { vertexColors: false, color: colors.steel });
  const man = `duel/${index}`;
  const headgear = W.buildHeadgear(body, dress.head, garment, steel, corner, { lowDetail: false });
  const [sx, sy, sz] = HELM_SPAN[dress.head.kind] ?? [1, 1, 1];
  headgear.group.scale.set(sx, sy, sz);
  const head = new THREE.Group();
  head.add(headgear.group);
  const record = (name, root) => {
    const lines = digest(root);
    result[`${man}:${name}`] = createHash('sha256').update(lines.join(';')).digest('hex').slice(0, 16);
    if (process.argv.includes('--meshes')) lines.forEach((line, k) => console.log(`${man}:${name}:${k} ${line}`));
  };
  record('headgear', head);
  for (const kind of body.inputs.accessories ?? []) {
    const prop = W.buildHeadProp(kind, body, dress, garment, steel, corner);
    if (!prop) continue;
    const holder = new THREE.Group();
    holder.add(prop);
    record(`prop:${kind}`, holder);
  }
  const hips = new THREE.Group();
  W.buildSwinging(body, dress, new THREE.Group(), hips, corner);
  record('hips', hips);
});
console.log(JSON.stringify(result));
