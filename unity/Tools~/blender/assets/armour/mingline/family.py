"""One wardrobe for the Ming and the Qing foot: every part authored once, on one body and one set of bones, in one file a level (BrigandineFamily.*.kit.bytes); what a man
wears is a list of its parts (OUTFITS here for the pictures, KitShelf.cs Recipes in the game). The officer's own parts are lifted point for point from his file as it was
shipped (mingline/officer/MingOfficer.*.kit.bytes), so he is unchanged; all else is built here on the hinges his skirt already has.

  python family.py <bodies.json> <folder of the officer's files> <out folder>"""
import gzip
import json
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
for p in (os.path.join(HERE, '..', 'common'), os.path.join(HERE, '..', 'ming'), HERE):
    if p not in sys.path:
        sys.path.insert(0, p)

import numpy as np
import hat
import helmets
import jacket
import limbs
import long_coat
import ming_set
import qing
import scarf
import waist
from core import BONES, Mesh, load_bodies
from kitfile import ZONES, corners, read

NAME = 'BrigandineFamily'
ALL = (-180, 180)
R_ = lambda *rows: [dict(zip(('bone', 'from', 'to', 'arcFrom', 'arcTo', 'hide'), (*r, *ALL, 'all'))) for r in rows]


def made(kit):
    """The parts built here: {name: mesh}."""
    J, n, out = Mesh.join, kit.near, {}

    def put(name, *parts):
        parts = [q for p in parts for q in (p if isinstance(p, list) else [p]) if q is not None]
        if parts:
            out[name] = J(parts)
    # helmets, and what is worn under them
    put('helmet.kettle', hat.bowl(kit, 'iron'))
    put('helmet.lacquer', hat.bowl(kit, 'lacquer_brown'))
    put('helmet.plumed', helmets.plumed(kit))
    put('helmet.banner', helmets.banner(kit))
    put('helmet.bayara', helmets.bayara(kit))
    if not kit.far:
        put('helmet.cloth', hat.cap(kit), hat.cord(kit) if n else None)
    put('hat.wrap', hat.wrap(kit))
    put('collar', helmets.collar(kit))
    put('scarf', scarf.cowl(kit), scarf.corner(kit) if not kit.far else None)
    if not kit.far:
        put('scarf.ends', scarf.ends(kit))
    # the coat in its three makes
    put('coat.padded', jacket.body(kit, True, False), jacket.opening(kit, True) if n else None)
    put('hem.padded', jacket.hem(kit, True))
    put('coat.plain', jacket.body(kit, False, False, jacket.PLAIN), jacket.opening(kit, False) + jacket.heads(kit, True) if n else None)
    put('hem.plain', jacket.hem(kit, False))
    dense = jacket.body(kit, False, False) + (jacket.opening(kit, False) + jacket.heads(kit, True, jacket.DENSE, False) if n else [])
    put('coat.dense', smooth_cloth(J(dense)))
    if not kit.far:
        put('patch', jacket.patch(kit))
    put('coat.border', qing.border(kit))
    for t in 'lr':
        put(t + 'Sleeve.padded', jacket.arm(kit, t, None, .285))
        put(t + 'Sleeve.plain', jacket.arm(kit, t))
        put(t + 'Sleeve.dense', smooth_cloth(J(jacket.arm(kit, t, jacket.DENSE))))
        put(t + 'Sleeve.long', smooth_cloth(J(qing.sleeve(kit, t))))
    put('apron', qing.apron(kit))
    for k, m in long_coat.panels(kit).items():
        out['long.' + k] = m
    # the robe and the limbs
    put('robe', jacket.robe(kit))
    put('robe.sleeves', [m for t in 'lr' for m in limbs.arm(kit, t)])
    for side, t in ((1, 'l'), (-1, 'r')):
        put(t + 'Wrap', limbs.cuff(kit, t, 'black', .112, .262))
        put(t + 'Guard', limbs.cuff(kit, t, 'leather', .120, .262))
        put(t + 'Leg', limbs.leg(kit, t), limbs.shoe(kit, side, t))
    # what hangs about the middle
    put('girdle', waist.girdle(kit))
    put('strap', waist.strap(kit))
    put('waistband', waist.waistband(kit))
    if n:
        for g, f in (('gourd', waist.gourd), ('tally', waist.tally), ('bag', waist.bag), ('pouch', waist.pouches)):
            put('gear.' + g, f(kit))
    return out


def smooth_cloth(m):
    """(the dense coat is the officer's own close cloth, not the soldier's hemp)"""
    m.zone[m.zone.astype(str) == 'hemp'] = 'cloth'
    m.zone[m.zone.astype(str) == 'riveted'] = 'riveted_dense'
    return m


# What a part hides of the man under it, 20 mm inside its rims; and what of the game's own dress the family brings.
TRUNK = R_(('pelvis', .46, 1.02), ('spine', 0, 1), ('chest', 0, .86), ('lClavicle', .4, 1.1), ('rClavicle', .4, 1.1))
ARMS = R_(*[(t + b, a, c) for t in 'lr' for b, a, c in (('UpperArm', -.12, 1.02), ('Forearm', 0, .74))])
THIGHS = [dict(zip(('bone', 'from', 'to', 'arcFrom', 'arcTo', 'hide'), c)) for c in (('lThigh', -.15, .42, -15, 85, 'all'), ('rThigh', -.15, .42, -85, 15, 'all'))]


def covers():
    out = {c: TRUNK for c in ('coat', 'coat.padded', 'coat.plain', 'coat.dense')}
    out.update({'sleeves': ARMS, 'robe.sleeves': ARMS, 'robe': [dict(zip(('bone', 'from', 'to', 'arcFrom', 'arcTo', 'hide'), c)) for c in (('lThigh', -.2, .74, -35, 125, 'all'), ('rThigh', -.2, .74, -125, 35, 'all'))], 'skirt.lining': THIGHS})
    for t in 'lr':
        out[t + 'Boot'] = R_((t + 'Shin', .34, 1.05), (t + 'Foot', -.4, 1.4))
        out[t + 'Leg'] = R_((t + 'Shin', .18, 1.05), (t + 'Foot', -.4, 1.4))
    return out


REPLACES = ['armor', 'top', 'feet', 'head']


def rim_of(a, plates):
    """A plated point's side: 2, and how far it lies from the edge of its cloth in mm (the shader's border: kit-ming-plates.py)."""
    from scipy.spatial import cKDTree
    mine = a['index'][a['zone'][a['index'][:, 0]] == plates]
    if not len(mine):
        return
    P = a['position']
    weld = np.unique(np.round(P, 5), axis=0, return_inverse=True)[1].reshape(-1)
    e = np.concatenate([mine[:, [0, 1]], mine[:, [1, 2]], mine[:, [2, 0]]])
    _, first, count = np.unique(np.sort(weld[e], axis=1), axis=0, return_index=True, return_counts=True)
    ends = e[first[count == 1]]
    rim = np.concatenate([P[ends[:, 0]] * (1 - t) + P[ends[:, 1]] * t for t in np.linspace(0, 1, 9)])
    used = np.unique(mine)
    a['side'][used] = 2 + np.minimum(np.round(cKDTree(rim).query(P[used])[0] * 1000), 200).astype(np.uint8)


def arrays_of(mesh, name):
    m = mesh.copy().named(name)
    d = corners(m, parts=[name])
    W = d.pop('W')
    top = np.argsort(-W, axis=1)[:, :4]
    w = np.take_along_axis(W, top, 1)
    assert (1 - w.sum(1)).max() < .02, name + ': more than four bones a point'
    w = w / w.sum(1, keepdims=True)
    a = {'position': d['position'].astype('f4'), 'normal': d['normal'].astype('f4'), 'uv': d['uv'].astype('f4'), 'bones': np.where(w > 0, top, 0).astype('u1'), 'weights': w.astype('f4'), 'zone': d['zone'].astype('u1'),
         'sway': d['sway'].astype('f4'), 'side': d['side'].astype('u1'), 'index': d['index'].astype('u4')}
    rim_of(a, ZONES.index('plates'))
    return a


def lifted(path, kit):
    """The officer's parts as they are in his file: {name: arrays}, his zones by the family's list."""
    head, a = read(path)
    mine = {n: i for i, n in enumerate(BONES + [b.name for b in kit.own])}
    recs = {b.name: b.record() for b in kit.own}
    for b in head['bones'][17:]:
        assert json.loads(json.dumps(recs[b['name']])) == b, b['name'] + ': not the bone it was'
    to = np.array([mine[b if isinstance(b, str) else b['name']] for b in head['bones']], 'u1')
    zone = np.array([ZONES.index(z) for z in head['zones']], 'u1')
    out = {}
    for i, name in enumerate(head['parts']):
        f = a['index'][a['part'][a['index'][:, 0]].ravel() == i]
        if not len(f):
            continue
        used, inv = np.unique(f, return_inverse=True)
        q = {k: a[k][used].copy() for k in ('position', 'normal', 'uv', 'bones', 'weights')}
        q.update({k: a[k][used].ravel().copy() for k in ('zone', 'sway', 'side')})
        q['bones'], q['zone'] = to[q['bones']], zone[q['zone']]
        if head['level'] != 'near':        # (what KitZones.cs made of his cloth on the coarse levels, now said in the file)
            q['zone'][q['zone'] == ZONES.index('cloth')] = ZONES.index('riveted_close' if name == 'helmet.nape' else 'riveted')
        elif name in CURTAIN + SKIRTS[:4]:      # (their bindings take the border's colour: on him the coat's own in shade, on a banner's man his banner's)
            q['zone'][(q['zone'] == ZONES.index('cloth_dark')) & (q['side'] == 0)] = ZONES.index('trim')
        q['index'] = inv.reshape(-1, 3).astype('u4')
        out[name] = q
    return out


def boards(q):
    """The Bayara's shoulder boards: the officer's shoulder caps in gilt scale work."""
    out = {k: v.copy() for k, v in q.items()}
    out['zone'][out['zone'] == ZONES.index('steel')] = ZONES.index('gilt_dull')
    return out


def build(body, level, officer):
    P, kit = ming_set.build(body, level)      # (for its bones; its shapes are taken from the file)
    new = {n: arrays_of(m, n) for n, m in made(kit).items()}
    out = lifted(os.path.join(officer, 'MingOfficer.%s.kit.bytes' % level), kit)
    for t in 'lr':
        out[t + 'Board'] = boards(out[t + 'Shoulder'])
    out.update(new)
    return out, kit


def write(path, parts, kit):
    names = list(parts)
    where, blob, arrays = {}, b'', {}
    at = np.cumsum([0] + [len(q['position']) for q in parts.values()])
    for k in ('position', 'normal', 'uv', 'bones', 'weights', 'zone', 'sway', 'side'):
        arrays[k] = np.concatenate([q[k] for q in parts.values()])
    arrays['part'] = np.concatenate([np.full(len(q['position']), i, 'u1') for i, q in enumerate(parts.values())])
    arrays['index'] = np.concatenate([q['index'] + o for q, o in zip(parts.values(), at)]).astype('u4')
    for k, a in arrays.items():
        blob += b'\0' * (-len(blob) % 4)
        where[k] = [len(blob), {'float32': 'f32', 'uint8': 'u8', 'uint32': 'u32'}[a.dtype.name], a.shape[1] if a.ndim > 1 else 1]
        blob += np.ascontiguousarray(a).tobytes()
    head = {'kit': NAME, 'level': kit.level, 'body': kit.body.name, 'heightM': 1.742, 'bones': BONES + [b.record() for b in kit.own], 'parts': names, 'zones': ZONES, 'replaces': REPLACES,
            'covers': [], 'partCovers': {n: c for n, c in covers().items() if n in names}, 'vertices': int(at[-1]), 'triangles': len(arrays['index']), 'arrays': where}
    text = json.dumps(head, separators=(',', ':')).encode()
    text += b' ' * (-(12 + len(text)) % 4)
    with open(path, 'wb') as f:
        f.write(gzip.compress(b'AWKT' + struct.pack('<II', 1, len(text)) + text + blob, 9, mtime=0))
    return head


# ---- who wears what

ELITE = ['helmet.bowl', 'helmet.nape', 'helmet.lCheek', 'helmet.rCheek', 'helmet.plume', 'helmet.pennant', 'lShoulder', 'rShoulder', 'lArm', 'rArm', 'lHand', 'rHand',
         'skirt.lFront', 'skirt.rFront', 'skirt.lBack', 'skirt.rBack', 'skirt.lining', 'gorget', 'mirror', 'belt', 'sash', 'lBoot', 'rBoot', 'coat', 'sleeves']
CURTAIN = ['helmet.nape', 'helmet.lCheek', 'helmet.rCheek']
SKIRTS = ['skirt.lFront', 'skirt.rFront', 'skirt.lBack', 'skirt.rBack', 'skirt.lining']
LEGS, WRAPS, SCARF = ['lLeg', 'rLeg'], ['lWrap', 'rWrap'], ['scarf', 'scarf.ends']
SOLDIER = ['robe', 'robe.sleeves', 'girdle'] + LEGS
MID = ['helmet.kettle', 'helmet.cloth'] + SCARF + ['coat.plain', 'hem.plain', 'lSleeve.plain', 'rSleeve.plain', 'strap'] + WRAPS + SOLDIER
QING = ['waistband', 'lBoot', 'rBoot', 'robe.sleeves', 'coat.dense', 'coat.border', 'apron', 'collar'] + CURTAIN + SKIRTS
OUTFITS = {
    'low': ['hat.wrap', 'coat.padded', 'hem.padded', 'lSleeve.padded', 'rSleeve.padded', 'gear.bag'] + SCARF + SOLDIER,
    'mid': MID + ['patch', 'gear.gourd', 'gear.tally', 'gear.bag'],
    'musketeer': ['helmet.lacquer', 'helmet.cloth', 'coat', 'long.lFront', 'long.rFront', 'long.lBack', 'long.rBack', 'skirt.lining', 'lGuard', 'rGuard', 'robe.sleeves', 'strap', 'girdle', 'gear.pouch'] + LEGS + SCARF,
    'high': ['helmet.plumed', 'coat.dense', 'lSleeve.dense', 'rSleeve.dense', 'waistband', 'robe.sleeves'] + CURTAIN + SKIRTS + WRAPS + LEGS,
    'top': ELITE,
    'qing.mid': [p for p in MID if p not in LEGS] + ['lBoot', 'rBoot', 'gear.pouch'],
    'qing.high': ['helmet.banner', 'lSleeve.dense', 'rSleeve.dense'] + WRAPS + QING,
    'qing.top': ['helmet.bayara', 'lSleeve.long', 'rSleeve.long', 'lBoard', 'rBoard', 'mirror'] + QING,
}

if __name__ == '__main__':
    bodies = load_bodies(sys.argv[1])[1]
    for level in ('near', 'crowd', 'far'):
        parts, kit = build(bodies['standard'], level, sys.argv[2])
        head = write('%s/%s.%s.kit.bytes' % (sys.argv[3], NAME, level), parts, kit)
        print(level, head['triangles'], 'triangles', len(kit.own), 'bones', len(parts), 'parts', {o: sum(len(parts[p]['index']) for p in ps if p in parts) for o, ps in OUTFITS.items()}, flush=True)
