"""Writes a kit's level as the game reads it (kit contract v1): gzip of AWKT, version, a JSON header, then the arrays."""
import gzip
import json
import os
import struct
import numpy as np
from core import BONES, unit

ZONES = ['steel', 'steel_dark', 'gilt', 'stud', 'lacquer', 'cloth', 'cloth_light', 'cloth_dark', 'sleeve', 'sash', 'tuft', 'leather', 'boot', 'felt',
         'mail',                   # (from here on: added by later sets; a file lists them only if it has them)
         'plates', 'riveted', 'iron', 'lacquer_brown', 'black', 'wrap', 'gourd', 'wood', 'hemp', 'patch', 'ink', 'trim', 'tuft_red', 'hair_black', 'lacquer_black', 'gilt_dull', 'riveted_boxed', 'riveted_apart',
         'lacquer_red', 'gold_leaf', 'cord_red', 'lamellar',      # (the Ming's: branches ming-kettle and ming-scales, the same four in the same place)
         'steel_white',            # (a white harness: mirror-bright beside a common smith's steel)
         'copper',                 # (a brigandine's rivets)
         'laced', 'laced_wide', 'stitched', 'straw', 'foot', 'lacquer_edge', 'lamed',      # (the samurai family's: lacing drawn, on the coarse levels; straw sandals, a bare foot in them)
         'mail_white', 'leather_print', 'cloth_robe',             # (scoured mail beside a white harness)
         'horn', 'teeth', 'sooted', 'sooted_light', 'sooted_under', 'worn', 'charred', 'hair_grey']      # (The Last Night's; a file carries its own list of names, so the order here binds none baked before)
FIRST_ZONES = 14
PARTS = ['helmet.bowl', 'helmet.nape', 'helmet.lCheek', 'helmet.rCheek', 'helmet.plume', 'helmet.pennant', 'lShoulder', 'rShoulder', 'lArm', 'rArm', 'lHand', 'rHand',
         'skirt.lFront', 'skirt.rFront', 'skirt.lBack', 'skirt.rBack', 'skirt.lining', 'coat.hem', 'gorget', 'mirror', 'belt', 'sash', 'lBoot', 'rBoot', 'coat', 'sleeves']


def corners(mesh, sharp=38.0, parts=PARTS, cords=None):
    """The mesh with a point for each corner that differs: a normal of its own across a hard edge, a zone, a part, a side. `cords`: degrees up to which borders (side 2: cords,
    rolled edges) are round, however few their sides; none: as the rest."""
    v, f = mesh.v, mesh.f
    a, b, c = (v[f[:, i]] for i in range(3))
    big = np.cross(b - a, c - a)
    area = np.linalg.norm(big, axis=1)
    ok = area > 1e-10
    f, big = f[ok], big[ok]
    fn = unit(big)
    zone = np.array([ZONES.index(z) for z in mesh.zone[ok].astype(str)])
    part = np.array([parts.index(p) for p in mesh.part[ok].astype(str)])
    side = mesh.side[ok] % 2                # (2: a border, an outer face)
    soft = mesh.side[ok] == 2 if cords else np.zeros(ok.sum(), bool)
    n = len(f)
    # the faces round each point, by place (points of one place in one part count as one)
    key = np.round(v * 2e5).astype(np.int64)
    _, at = np.unique(key, axis=0, return_inverse=True)
    at = at.ravel()[f]                                                  # faces x 3: the place of each corner
    group = at.ravel() * 4096 + np.repeat(part * 4 + side + 2 * soft, 3)
    order = np.argsort(group, kind='stable')
    face = np.repeat(np.arange(n), 3)[order]
    g = group[order]
    starts = np.concatenate([[0], np.nonzero(np.diff(g))[0] + 1, [len(g)]])
    N = np.zeros((3 * n, 3))
    cos = np.cos(np.radians(np.where(soft, cords or sharp, sharp)))
    for s, e in zip(starts[:-1], starts[1:]):
        q = face[s:e]
        near = (fn[q] @ fn[q].T) >= cos[q[0]]
        N[order[s:e]] = near @ big[q]
    N = unit(N)
    bad = np.linalg.norm(N, axis=1) < .5
    N[bad] = np.repeat(fn, 3, 0)[bad]
    vi = f.ravel()
    row = np.concatenate([vi[:, None], np.round(N * 200).astype(int), np.repeat(np.stack([zone, part, side], 1), 3, 0)], 1)
    _, first, inv = np.unique(row, axis=0, return_index=True, return_inverse=True)
    src = vi[first]
    rep = lambda x: np.repeat(x, 3)[first]
    return {'position': v[src], 'normal': N[first], 'uv': mesh.uv[src], 'W': mesh.W[src], 'zone': rep(zone), 'part': rep(part), 'sway': mesh.sway[src], 'side': rep(side), 'index': inv.reshape(-1, 3)}


def write(path, mesh, kit, name, replaces, covers, height=1.742, parts=PARTS, cords=None, sharp=38.0, own=None, soot=None):
    """`parts`: the set's own list, those a blow can take off or the game may hide among its first 24."""
    d = corners(mesh, sharp, parts=parts, cords=cords)
    W = d.pop('W')
    top = np.argsort(-W, axis=1)[:, :4]
    w = np.take_along_axis(W, top, 1)
    lost = float((1 - w.sum(1)).max())
    assert lost < .02, 'more than four bones a point: %.3f lost' % lost
    w = w / w.sum(1, keepdims=True)
    top = np.where(w > 0, top, 0)
    assert kit.bones <= 255
    arrays = {'position': (d['position'], '<f4', 'f32', 3), 'normal': (d['normal'], '<f4', 'f32', 3), 'uv': (d['uv'], '<f4', 'f32', 2), 'bones': (top, 'u1', 'u8', 4), 'weights': (w, '<f4', 'f32', 4),
              'zone': (d['zone'], 'u1', 'u8', 1), 'part': (d['part'], 'u1', 'u8', 1), 'sway': (d['sway'], '<f4', 'f32', 1), 'side': (d['side'], 'u1', 'u8', 1), 'index': (d['index'], '<u4', 'u32', 3)}
    if soot is not None:
        arrays['soot'] = (np.round(np.clip(soot(d['position']), 0, 1) * 255), 'u1', 'u8', 1)
    blob, where = b'', {}
    for k, (a, t, kind, width) in arrays.items():
        blob += b'\0' * (-len(blob) % 4)
        where[k] = [len(blob), kind, width]
        blob += np.ascontiguousarray(a, dtype=t).tobytes()
    head = {'kit': name, 'level': kit.level, 'body': kit.body.name, 'heightM': height, 'bones': BONES + [b.record() for b in kit.own], 'parts': parts, 'zones': ZONES[:max(FIRST_ZONES, int(d['zone'].max()) + 1)], 'replaces': replaces, 'covers': covers,
            'vertices': len(d['position']), 'triangles': len(d['index']), 'arrays': where}
    if own:                                   # (made on somebody's own body, not the standard: his bind frames, lengths and girths, KitBodies.cs)
        head.update(own)
    text = json.dumps(head).encode()
    text += b' ' * (-len(text) % 4)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'wb') as f:
        f.write(gzip.compress(b'AWKT' + struct.pack('<II', 1, len(text)) + text + blob, 6, mtime=0))
    return head


def read(path):
    """The header and the arrays again (offsets count from the end of the header)."""
    with open(path, 'rb') as f:
        raw = gzip.decompress(f.read())
    assert raw[:4] == b'AWKT'
    version, n = struct.unpack('<II', raw[4:12])
    head = json.loads(raw[12:12 + n])
    base = 12 + n
    out = {}
    for k, (off, kind, width) in head['arrays'].items():
        count = (head['triangles'] if k == 'index' else head['vertices']) * width
        out[k] = np.frombuffer(raw, {'f32': '<f4', 'u8': 'u1', 'u32': '<u4'}[kind], count, base + off).reshape(-1, width)
    return head, out
