"""The Ming officer's kit made one brigandine over a plain robe (the owner, 2026-12-24): run once on the kit as it came from Blender, and after any new export of it.
- the coat's short studded flap over the skirt (coat.hem) goes: two studded layers read as two armours;
- the inner faces of the skirt's panels, and of the neck guard, are the brigandine's iron plates (zone "plates"), a cloth border left along each panel's edge;
- the robe under it (skirt.lining) is the robe's own cloth (zone "sleeve"), not the coat's darkened, and ends over the knee, so the plates show under it.
  python Tools~/kit-ming-plates.py            (from unity/; writes mingline/officer/MingOfficer.*.kit.bytes in place; a kit already done is left alone)
"""
import gzip, json, os, struct, sys
import numpy as np

DIR = 'Tools~/blender/assets/armour/mingline/officer/'   # (his file as the family lifts it: mingline/family.py)
TYPES = {'f32': np.float32, 'u8': np.uint8, 'u32': np.uint32}
ROBE = 0.60  # how low the robe's skirt hangs (m over the ground)
PANELS = ('skirt.lFront', 'skirt.rFront', 'skirt.lBack', 'skirt.rBack')


def read(path):
    raw = gzip.decompress(open(path, 'rb').read())
    size = struct.unpack('<I', raw[8:12])[0]
    head, start, arrays = json.loads(raw[12:12 + size].decode()), 12 + size, {}
    for key, (at, kind, width) in head['arrays'].items():
        count = (head['triangles'] if key == 'index' else head['vertices']) * width
        a = np.frombuffer(raw, TYPES[kind], count, start + at).copy()
        arrays[key] = a.reshape(-1, width) if width > 1 else a
    return head, arrays


def write(path, head, arrays):
    blob, kinds = b'', {np.dtype(v): k for k, v in TYPES.items()}
    head['vertices'], head['triangles'], head['arrays'] = len(arrays['position']), len(arrays['index']), {}
    for key, a in arrays.items():
        blob += b'\0' * (-len(blob) % 4)
        head['arrays'][key] = [len(blob), kinds[a.dtype], a.shape[1] if a.ndim > 1 else 1]
        blob += a.tobytes()
    text = json.dumps(head, separators=(',', ':')).encode()
    text += b' ' * (-(12 + len(text)) % 4)
    open(path, 'wb').write(gzip.compress(b'AWKT' + struct.pack('<II', 1, len(text)) + text + blob, 9, mtime=0))


def patch_edge(points, faces, weld):
    """The points along the free edges of a patch of faces."""
    ids = weld[faces]
    edges = np.sort(np.concatenate([ids[:, [0, 1]], ids[:, [1, 2]], ids[:, [2, 0]]]), axis=1)
    at = np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]])
    _, first, count = np.unique(edges, axis=0, return_index=True, return_counts=True)
    ends = at[first[count == 1]]
    return np.concatenate([points[ends[:, 0]] * (1 - t) + points[ends[:, 1]] * t for t in np.linspace(0, 1, 13)])


def studs_above(head, a, index):
    """The panels' rows of studs carried on up to the belt, where the flap had hidden that there were none: each a copy of one two rows (or four, or six) under it, laid on the cloth."""
    points, normals, uv, row = a['position'], a['normal'], a['uv'], 0.0385
    stud, cloth = head['zones'].index('stud'), head['zones'].index('cloth')
    more, faces, count = {k: [] for k in a if k != 'index'}, [], len(points)
    for name in PANELS:
        mine = index[a['part'][index[:, 0]] == head['parts'].index(name)]
        skin = mine[a['zone'][mine[:, 0]] == cloth]
        corner = points[skin]
        way = np.cross(corner[:, 1] - corner[:, 0], corner[:, 2] - corner[:, 0])
        middle = corner.mean(1)
        skin = skin[(way[:, 0] * middle[:, 0] + way[:, 2] * middle[:, 2]) > 0.5 * np.linalg.norm(way, axis=1) * np.hypot(middle[:, 0], middle[:, 2])]
        heads = mine[a['zone'][mine[:, 0]] == stud].reshape(-1, 6, 3)
        flat, solid = uv[skin], points[skin]
        rim = patch_edge(np.concatenate([uv, np.zeros((len(uv), 1), uv.dtype)], 1), skin, np.unique(np.round(points, 5), axis=0, return_inverse=True)[1].reshape(-1))[:, :2]
        base = np.array([points[h].reshape(-1, 3).mean(0) for h in heads])
        top = base[:, 1].max()
        for h, at in zip(heads, base):
            rows = [2, 4] if at[1] > top - 0.01 else [2, 4, 6] if at[1] > top - 0.05 else []
            if not rows:
                continue
            near = np.argmin(np.linalg.norm(solid.mean(1) - at, axis=1))
            place = lambda t, w: (uv[skin[t]] * w[:, None]).sum(0)
            w = np.linalg.lstsq(np.vstack([solid[near].T, np.ones(3) * 10]), np.append(at, 10), rcond=None)[0]
            here = place(near, w)
            for n in rows:
                to = here - [0, n * row]
                if np.linalg.norm(rim - to, axis=1).min() < 0.013:
                    continue
                d1, d2, off = flat[:, 1] - flat[:, 0], flat[:, 2] - flat[:, 0], to - flat[:, 0]
                det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]
                det = np.where(abs(det) < 1e-12, 1e-12, det)
                u, v = (off[:, 0] * d2[:, 1] - off[:, 1] * d2[:, 0]) / det, (d1[:, 0] * off[:, 1] - d1[:, 1] * off[:, 0]) / det
                hit = np.nonzero((u >= -1e-4) & (v >= -1e-4) & (u + v <= 1.0001))[0]
                if not len(hit):
                    continue
                t = hit[0]
                share = np.array([1 - u[t] - v[t], u[t], v[t]])
                n0, n1 = (normals[skin[near]] * w[:, None]).sum(0), (normals[skin[t]] * share[:, None]).sum(0)
                n0, n1 = n0 / np.linalg.norm(n0), n1 / np.linalg.norm(n1)
                axis, c = np.cross(n0, n1), float(n0 @ n1)
                k = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
                turn = np.eye(3) + k + k @ k / (1 + c)
                used, turned = np.unique(h, return_inverse=True)
                was, now = (solid[near] * w[:, None]).sum(0), (solid[t] * share[:, None]).sum(0)
                rides = skin[t][np.argmax(share)]
                for key in more:
                    piece = a[key][used].copy()
                    if key == 'position':
                        piece = ((points[used] - was) @ turn.T + now).astype(piece.dtype)
                    elif key == 'normal':
                        piece = (normals[used] @ turn.T).astype(piece.dtype)
                    elif key in ('bones', 'weights', 'sway'):
                        piece[:] = a[key][rides]
                    more[key].append(piece)
                faces.append(count + turned.reshape(-1, 3))
                count += len(used)
    for key in more:
        a[key] = np.concatenate([a[key]] + more[key])
    print('  studs added:', len(faces))
    return np.concatenate([index] + faces).astype(np.uint32)


for level in ('near', 'crowd', 'far'):
    path = DIR + 'MingOfficer.' + level + '.kit.bytes'
    head, a = read(path)
    if 'plates' in head['zones']:
        print(level, 'done already')
        continue
    part, zone = head['parts'].index, head['zones'].index
    head['zones'].append('plates')
    plates, index, points = len(head['zones']) - 1, a['index'], a['position']
    index = index[a['part'][index[:, 0]] != part('coat.hem')]
    # (the coat's light trim took the second colour, the robe's now: it stays the coat's)
    a['zone'][a['zone'] == zone('cloth_light')] = zone('cloth')
    if 'skirt.lining' in head['parts']:
        robe = a['part'] == part('skirt.lining')
        a['zone'][robe] = zone('sleeve')
        # (out towards the panels, which stand some 35 mm off it: where it lay a thigh came through it in a stride)
        flat = np.hypot(points[robe, 0], points[robe, 2])
        out = 0.017 * np.clip((0.86 - points[robe, 1]) / 0.16, 0, 1) / np.maximum(flat, 1e-3)
        points[robe, 0] *= 1 + out
        points[robe, 2] *= 1 + out
        # (a short one: down to the shins it lay over every plate there was to see)
        mine = a['part'][index[:, 0]] == part('skirt.lining')
        index = index[~(mine & (points[index, 1].min(1) < ROBE))]
    _, weld = np.unique(np.round(points, 5), axis=0, return_inverse=True)
    weld = weld.reshape(-1)
    copies, edges = [], []
    if level == 'near':
        index = studs_above(head, a, index)
        points = a['position']
        _, weld = np.unique(np.round(points, 5), axis=0, return_inverse=True)
        weld = weld.reshape(-1)
        for name in PANELS + ('helmet.nape',):
            mine = np.nonzero(a['part'][index[:, 0]] == part(name))[0]
            tri = points[index[mine]]
            normal = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
            normal /= np.linalg.norm(normal, axis=1)[:, None] + 1e-12
            middle = tri.mean(1)
            out = (normal[:, 0] * middle[:, 0] + normal[:, 2] * middle[:, 2]) / np.hypot(middle[:, 0], middle[:, 2])
            lining = zone('felt') if name == 'helmet.nape' else zone('cloth_dark')
            inside = mine[(out < -0.4) & (a['zone'][index[mine, 0]] == lining) & (a['side'][index[mine, 0]] == 1)]
            covered = inside
            edges.append((np.unique(index[inside]), patch_edge(points, index[inside], weld)))
            copies.append(covered)
            print(' ', name, len(inside), 'inner faces,', len(covered), 'plated')
        covered, count = np.concatenate(copies), len(points)
        used, turned = np.unique(index[covered], return_inverse=True)
        index[covered] = count + turned.reshape(-1, 3)
        for key in list(a):
            if key != 'index':
                a[key] = np.concatenate([a[key], a[key][used]])
        a['zone'][count:] = plates
        # (their side: 2 and how far each lies from the panel's edge, mm, for the shader's cloth border)
        far = np.zeros(len(used))
        for mine, edge in edges:
            for v in mine:
                far[np.searchsorted(used, v)] = np.linalg.norm(edge - points[v], axis=1).min()
        a['side'][count:] = 2 + np.minimum(np.round(far * 1000), 200).astype(np.uint8)
    a['index'] = index
    # (points no face uses any more)
    keep = np.unique(index)
    to = np.zeros(len(a['position']), np.uint32)
    to[keep] = np.arange(len(keep), dtype=np.uint32)
    for key in list(a):
        a[key] = to[index] if key == 'index' else a[key][keep]
    write(path, head, a)
    print(level, len(a['position']), 'points', len(a['index']), 'triangles')
