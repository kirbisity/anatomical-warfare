// Digest of buildWeaponMesh / buildShieldMesh per kind, the same code as the browser check: runs on threelite (G6) in Node.
import { pathToFileURL } from 'node:url';
import { join } from 'node:path';
import { createHash } from 'node:crypto';
const WT = process.argv[2];
const { makeThree, makeDocument } = await import(pathToFileURL(join(WT, 'unity', 'Tools~', 'threelite.mjs')).href);
globalThis.THREE = makeThree(); globalThis.document = makeDocument();
const W = await import(pathToFileURL(join(WT, 'src', 'weaponview.js')).href);
const { WEAPONS, SHIELDS } = await import(pathToFileURL(join(WT, 'src', 'weapons.js')).href);
function digest(root) {
  root.updateMatrixWorld(true); const out = [];
  root.traverse((o) => { if (!o.isMesh) return; const g = o.geometry; const p = g.attributes.position.array; const n = g.attributes.normal?.array; const idx = g.index?.array;
    let s = 0, t = 0, u = 0; for (let i = 0; i < p.length; i++) s += p[i] * ((i % 7) + 1); if (n) for (let i = 0; i < n.length; i++) t += n[i] * ((i % 5) + 1); if (idx) for (let i = 0; i < idx.length; i++) u += idx[i] * ((i % 3) + 1);
    const m = o.matrixWorld.elements.reduce((a, v, i) => a + v * (i + 1), 0); out.push([p.length, idx ? idx.length : 0, s, t, u, m, o.isInstancedMesh ? o.count : 0].join(',')); });
  return out.join(';');
}
const res = {};
for (const k of Object.keys(WEAPONS)) { try { res['w:' + k] = createHash('sha256').update(digest(W.buildWeaponMesh(k, null))).digest('hex').slice(0, 16); } catch (e) { res['w:' + k] = 'ERR ' + e.message.slice(0, 60); } }
for (const k of Object.keys(SHIELDS ?? {})) { try { res['s:' + k] = createHash('sha256').update(digest(W.buildShieldMesh(SHIELDS[k], null))).digest('hex').slice(0, 16); } catch (e) { res['s:' + k] = 'ERR ' + e.message.slice(0, 60); } }
console.log(JSON.stringify(res));
