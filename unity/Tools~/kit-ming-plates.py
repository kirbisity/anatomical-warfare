"""The Ming officer's kit made one brigandine over a plain robe (the owner, 2026-12-24): run once on the kit as it came from Blender, and after any new export of it.
- the coat's short studded flap over the skirt (coat.hem) goes: two studded layers read as two armours;
- the inner faces of the skirt's panels, and of the neck guard, are the brigandine's iron plates (zone "plates"), a cloth border left along each panel's edge;
- the robe under it (skirt.lining) is the robe's own cloth (zone "sleeve"), not the coat's darkened, and a hand longer than the panels.
  python Tools~/kit-ming-plates.py            (from unity/; writes Resources/Armour/Kits/MingOfficer.*.kit.bytes in place; a kit already done is left alone)
"""
import gzip, json, os, struct, sys
import numpy as np

DIR = 'Assets/Hacs/Viewer/Resources/Armour/Kits/'
TYPES = {'f32': np.float32, 'u8': np.uint8, 'u32': np.uint32}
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
    return np.concatenate([points[ends[:, 0]] * (1 - t) + points[ends[:, 1]] * t for t in np.linspace(0, 1, 7)])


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
        low = robe & (points[:, 1] < 0.55)
        drop = (0.55 - points[low, 1]) * 0.30
        points[low, 1] -= drop
        a['uv'][low, 1] += drop
    _, weld = np.unique(np.round(points, 5), axis=0, return_inverse=True)
    weld = weld.reshape(-1)
    copies = []
    if level == 'near':
        for name in PANELS + ('helmet.nape',):
            mine = np.nonzero(a['part'][index[:, 0]] == part(name))[0]
            tri = points[index[mine]]
            normal = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
            normal /= np.linalg.norm(normal, axis=1)[:, None] + 1e-12
            middle = tri.mean(1)
            out = (normal[:, 0] * middle[:, 0] + normal[:, 2] * middle[:, 2]) / np.hypot(middle[:, 0], middle[:, 2])
            lining = zone('felt') if name == 'helmet.nape' else zone('cloth_dark')
            inside = mine[(out < -0.4) & (a['zone'][index[mine, 0]] == lining) & (a['side'][index[mine, 0]] == 1)]
            edge = patch_edge(points, index[inside], weld)
            middle = points[index[inside]].mean(1)
            far = np.array([np.linalg.norm(edge - m, axis=1).min() for m in middle])
            covered = inside[far > (0.010 if name == 'helmet.nape' else 0.016)]
            # (points of their own: the border keeps its cloth)
            copies.append(covered)
            print(' ', name, len(inside), 'inner faces,', len(covered), 'plated')
        covered, count = np.concatenate(copies), len(points)
        used, turned = np.unique(index[covered], return_inverse=True)
        index[covered] = count + turned.reshape(-1, 3)
        for key in list(a):
            if key != 'index':
                a[key] = np.concatenate([a[key], a[key][used]])
        a['zone'][count:] = plates
    a['index'] = index
    # (points no face uses any more)
    keep = np.unique(index)
    to = np.zeros(len(a['position']), np.uint32)
    to[keep] = np.arange(len(keep), dtype=np.uint32)
    for key in list(a):
        a[key] = to[index] if key == 'index' else a[key][keep]
    write(path, head, a)
    print(level, len(a['position']), 'points', len(a['index']), 'triangles')
