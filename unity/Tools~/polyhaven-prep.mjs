// F4: Poly Haven's CC0 models (glTF, as downloaded) made ready for the flagship's wood: each node written as a small mesh file (.bytes) ShowcaseForest reads, with its textures
// beside it and a manifest of its materials. The trees' needles are real geometry there (4 to 7 million triangles a tree): a share of the needle bundles is
// kept and each kept one widened, so a crown holds its mass at a few hundred thousand triangles; the trunks are thinned by vertex clustering.
//   node Tools~/polyhaven-prep.mjs <download>/models Assets/ThirdParty/PolyHaven id[:twigTris[:suffix]] ...
import fs from 'fs';
import path from 'path';

const [src, dst, ...ids] = process.argv.slice(2);
for (const spec of ids) {
  const [id, twigArg, far = ''] = spec.split(':');   // (far: a suffix, e.g. _far: the tree as it stands far off, its trunk and branches thinned harder)
  const twigTarget = +(twigArg || 400000);
  const dir = path.join(src, id), out = path.join(dst, id);
  fs.mkdirSync(out, { recursive: true });
  const g = JSON.parse(fs.readFileSync(path.join(dir, id + '_2k.gltf'), 'utf8'));
  const bin = fs.readFileSync(path.join(dir, g.buffers[0].uri));
  const acc = i => {
    const a = g.accessors[i], v = g.bufferViews[a.bufferView], n = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4 }[a.type];
    const T = { 5126: Float32Array, 5125: Uint32Array, 5123: Uint16Array, 5121: Uint8Array }[a.componentType];
    const off = bin.byteOffset + (v.byteOffset || 0) + (a.byteOffset || 0);
    if (v.byteStride && v.byteStride !== n * T.BYTES_PER_ELEMENT) throw new Error('interleaved buffer in ' + id);
    if (off % T.BYTES_PER_ELEMENT) return new T(bin.buffer.slice(off, off + a.count * n * T.BYTES_PER_ELEMENT));
    return new T(bin.buffer, off, a.count * n);
  };
  const manifest = { id, source: 'https://polyhaven.com/a/' + id, licence: 'CC0', materials: {}, meshes: [] };
  const image = t => t ? g.images[g.textures[t.index].source].uri : null;
  g.materials.forEach(m => {
    const p = m.pbrMetallicRoughness || {};
    const files = { diff: image(p.baseColorTexture), nor: image(m.normalTexture), arm: image(p.metallicRoughnessTexture) };
    for (const k in files) if (files[k]) { const to = path.join(out, path.basename(files[k])); if (!fs.existsSync(to)) fs.copyFileSync(path.join(dir, files[k]), to); files[k] = path.basename(files[k]); }
    manifest.materials[m.name] = { ...files, alpha: m.alphaMode || 'OPAQUE', cutoff: m.alphaCutoff ?? 0.5, twoSided: !!m.doubleSided };
  });
  g.nodes.forEach((node, k) => {
    if (node.mesh == null) return;
    const mesh = g.meshes[node.mesh], name = id + '_' + String.fromCharCode(97 + k) + far;
    // (the mesh as bytes ShowcaseForest reads: "HFM1", the count of parts; a part: its material's name, vertices, indices, then position (3 float32), normal
    // (3 int8 and a pad), uv (2 float32) a vertex, and uint32 indices. Unity's axes: x negated, the winding turned, v from the bottom.)
    const chunks = [Buffer.from('HFM1'), u32(mesh.primitives.length)]; const groups = []; let total = 0;
    for (const prim of mesh.primitives) {
      const mat = g.materials[prim.material];
      let pos = Float32Array.from(acc(prim.attributes.POSITION)), nor = acc(prim.attributes.NORMAL), uv = prim.attributes.TEXCOORD_0 != null ? Float32Array.from(acc(prim.attributes.TEXCOORD_0)) : new Float32Array(pos.length / 3 * 2), idx = Uint32Array.from(acc(prim.indices));
      const tt = mat.pbrMetallicRoughness?.baseColorTexture?.extensions?.KHR_texture_transform;
      if (tt) { const [ox, oy] = tt.offset || [0, 0], [sx, sy] = tt.scale || [1, 1]; for (let i = 0; i < uv.length; i += 2) { uv[i] = uv[i] * sx + ox; uv[i + 1] = uv[i + 1] * sy + oy; } }
      if (node.scale) for (let i = 0; i < pos.length; i++) pos[i] *= node.scale[i % 3];
      if (/twig/.test(mat.name) && idx.length / 3 > twigTarget) ({ pos, nor, uv, idx } = thin(pos, nor, uv, idx, twigTarget));
      else if (idx.length / 3 > 30000 && !/twig|branch|bark$/.test(mat.name)) ({ pos, nor, uv, idx } = cluster(pos, nor, uv, idx, /trunk/.test(mat.name) ? (far ? 0.14 : 0.05) : 0.02));
      else if (far && idx.length / 3 > 3000) ({ pos, nor, uv, idx } = cluster(pos, nor, uv, idx, 0.07));
      const n = pos.length / 3, body = Buffer.alloc(n * 24 + idx.length * 4), nm = Buffer.from(mat.name);
      for (let i = 0; i < n; i++) {
        const o = i * 24;
        body.writeFloatLE(-pos[i * 3], o); body.writeFloatLE(pos[i * 3 + 1], o + 4); body.writeFloatLE(pos[i * 3 + 2], o + 8);
        body.writeInt8(Math.round(-nor[i * 3] * 127), o + 12); body.writeInt8(Math.round(nor[i * 3 + 1] * 127), o + 13); body.writeInt8(Math.round(nor[i * 3 + 2] * 127), o + 14);
        body.writeFloatLE(uv[i * 2], o + 16); body.writeFloatLE(1 - uv[i * 2 + 1], o + 20);
      }
      for (let t = 0; t < idx.length; t += 3) { const o = n * 24 + t * 4; body.writeUInt32LE(idx[t], o); body.writeUInt32LE(idx[t + 2], o + 4); body.writeUInt32LE(idx[t + 1], o + 8); }
      chunks.push(u32(nm.length), nm, u32(n), u32(idx.length), body);
      groups.push(mat.name); total += idx.length / 3;
    }
    fs.writeFileSync(path.join(out, name + '.bytes'), Buffer.concat(chunks));
    manifest.meshes.push({ file: name + '.bytes', node: node.name, materials: groups, triangles: total });
    console.log(name, total, 'triangles', groups.join(','));
  });
  fs.writeFileSync(path.join(out, id + far + '.json'), JSON.stringify(manifest, null, 1) + '\n');
  // (the same as lines ShowcaseForest reads: "mat name diff nor arm", "mesh file material,material")
  fs.writeFileSync(path.join(out, id + far + '.txt'), Object.entries(manifest.materials).map(([k, m]) => ['mat', k, m.diff || '-', m.nor || '-', m.arm || '-'].join(' ')).concat(manifest.meshes.map(m => ['mesh', m.file, m.materials.join(',')].join(' '))).join('\n') + '\n');
}

function u32(v) { const b = Buffer.alloc(4); b.writeUInt32LE(v); return b; }

// keep a share of the needle bundles (the connected pieces), each widened about its own long axis, so the crown's cover holds
function thin(pos, nor, uv, idx, target) {
  const n = pos.length / 3, parent = new Uint32Array(n);
  for (let i = 0; i < n; i++) parent[i] = i;
  const find = x => { while (parent[x] !== x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
  for (let t = 0; t < idx.length; t += 3) { const a = find(idx[t]), b = find(idx[t + 1]); if (b !== a) parent[b] = a; const c = find(idx[t + 2]); if (c !== a) parent[c] = a; }
  const count = new Uint32Array(n), cx = new Float64Array(n), cy = new Float64Array(n), cz = new Float64Array(n);
  for (let i = 0; i < n; i++) { const r = find(i); count[r]++; cx[r] += pos[i * 3]; cy[r] += pos[i * 3 + 1]; cz[r] += pos[i * 3 + 2]; }
  const share = target / (idx.length / 3), wide = Math.min(7, 0.62 / Math.sqrt(share) * 1.9), long = Math.min(1.8, 0.62 / Math.sqrt(share) / 1.9 * 2.2);
  // the farthest vertex of each piece from its middle: its long axis
  const far = new Float32Array(n), ax = new Float32Array(n * 3);
  for (let i = 0; i < n; i++) { const r = find(i), x = pos[i * 3] - cx[r] / count[r], y = pos[i * 3 + 1] - cy[r] / count[r], z = pos[i * 3 + 2] - cz[r] / count[r], d = x * x + y * y + z * z; if (d > far[r]) { far[r] = d; ax[r * 3] = x; ax[r * 3 + 1] = y; ax[r * 3 + 2] = z; } }
  const keep = new Uint8Array(n); let seed = 12345;
  for (let r = 0; r < n; r++) if (count[r] > 0) { seed = (seed * 1664525 + 1013904223) >>> 0; const roll = seed / 4294967296; keep[r] = count[r] > 60 ? (roll < share * 1.5 ? 2 : 0) : (roll < share ? 1 : 0); }
  const map = new Int32Array(n).fill(-1), P = [], N = [], U = []; let m = 0;
  for (let i = 0; i < n; i++) {
    const r = find(i); if (!keep[r]) continue;
    let x = pos[i * 3], y = pos[i * 3 + 1], z = pos[i * 3 + 2];
    if (keep[r] === 1) {
      const mx = cx[r] / count[r], my = cy[r] / count[r], mz = cz[r] / count[r], l = Math.sqrt(far[r]) || 1, ux = ax[r * 3] / l, uy = ax[r * 3 + 1] / l, uz = ax[r * 3 + 2] / l;
      x -= mx; y -= my; z -= mz; const along = x * ux + y * uy + z * uz;
      x = mx + ux * along * long + (x - ux * along) * wide; y = my + uy * along * long + (y - uy * along) * wide; z = mz + uz * along * long + (z - uz * along) * wide;
    }
    map[i] = m++; P.push(x, y, z); N.push(nor[i * 3], nor[i * 3 + 1], nor[i * 3 + 2]); U.push(uv[i * 2], uv[i * 2 + 1]);
  }
  const I = []; for (let t = 0; t < idx.length; t += 3) if (map[idx[t]] >= 0) I.push(map[idx[t]], map[idx[t + 1]], map[idx[t + 2]]);
  return { pos: Float32Array.from(P), nor: Float32Array.from(N), uv: Float32Array.from(U), idx: Uint32Array.from(I) };
}

// vertex clustering: the vertices of a cell (and of one side of a seam of the texture) become one
function cluster(pos, nor, uv, idx, cell) {
  const n = pos.length / 3, cells = new Map(), map = new Uint32Array(n), sum = [];
  for (let i = 0; i < n; i++) {
    const key = Math.round(pos[i * 3] / cell) + ',' + Math.round(pos[i * 3 + 1] / cell) + ',' + Math.round(pos[i * 3 + 2] / cell) + ',' + Math.floor(uv[i * 2] * 2) + ',' + Math.floor(uv[i * 2 + 1] * 2);
    let at = cells.get(key); if (at === undefined) { at = sum.length; cells.set(key, at); sum.push([0, 0, 0, 0, 0, 0, 0, 0, 0]); }
    const s = sum[at]; map[i] = at; s[0] += pos[i * 3]; s[1] += pos[i * 3 + 1]; s[2] += pos[i * 3 + 2]; s[3] += nor[i * 3]; s[4] += nor[i * 3 + 1]; s[5] += nor[i * 3 + 2]; s[6] += uv[i * 2]; s[7] += uv[i * 2 + 1]; s[8]++;
  }
  const m = sum.length, P = new Float32Array(m * 3), N = new Float32Array(m * 3), U = new Float32Array(m * 2);
  sum.forEach((s, i) => { const l = Math.hypot(s[3], s[4], s[5]) || 1; P[i * 3] = s[0] / s[8]; P[i * 3 + 1] = s[1] / s[8]; P[i * 3 + 2] = s[2] / s[8]; N[i * 3] = s[3] / l; N[i * 3 + 1] = s[4] / l; N[i * 3 + 2] = s[5] / l; U[i * 2] = s[6] / s[8]; U[i * 2 + 1] = s[7] / s[8]; });
  const I = []; for (let t = 0; t < idx.length; t += 3) { const a = map[idx[t]], b = map[idx[t + 1]], c = map[idx[t + 2]]; if (a !== b && b !== c && a !== c) I.push(a, b, c); }
  return { pos: P, nor: N, uv: U, idx: Uint32Array.from(I) };
}
