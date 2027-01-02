"""One wardrobe for the Europeans, about 1380 to 1525: every part authored once, on one body and one set of bones, in one file a level (EuroFamily.*.kit.bytes); what a man wears is a list
of its parts (OUTFITS here for the pictures, KitRecipes.cs in the game). The two accepted knights keep their own files; what the others share with them is lifted point for point from
those files as shipped (`lifted`).

  python family.py <bodies.json> <folder of the shipped kits> <out folder> [near,crowd,far]

The bodies are the mended ones (branch body-shape: tools/mended_dump.py; the same bones, rounder shoulders, a fuller waist and thigh). BODY is what the file says it was made on: the game
keeps the old skin under a kit made on 'standard' and draws the mended man under one made on 'standard-mended', which it knows only with that branch.

A module of parts (MODULES) has
  build(kit) -> {part name: Mesh}     for kit.near / kit.crowd / kit.far; a part a coarse level leaves out is simply not in the dict
  COVERS = {part name: [(bone, from, to, arc from, arc to, 'all' | 'skin')]}     what of the man it hides, 20 mm inside its rims
Names: whatever comes off with a helmet begins 'helmet.', the two closed hands are 'lHand...' and 'rHand...', a left or a right piece begins with l or r. No name twice.
Bones: kit.mix(a, b, share), hang.chain(kit, name, ...) with a name of the module's own; ../bascinet/skirt.py ring(kit) is the one ring everything round the hips hangs on.
Tints: 'cloth' the wearer's first colour (coat, brigandine), 'sleeve' the second (quilted coat, arming cotte), 'sash' the third (lining, ribbons), 'trim' the fourth; 'cloth_dark' a
shade of the first; steel, steel_dark, gilt, leather, wood (brown shoes), boot (black), black, mail are their own. New zones go at the end of common/kitfile.py ZONES and nowhere else."""
import gzip
import importlib
import json
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
# (the bascinet's modules before the Ming's of the same name)
for p in reversed([HERE] + [os.path.join(HERE, '..', d) for d in ('common', 'bascinet', 'ming', 'mingline')]):
    if p in sys.path:
        sys.path.remove(p)
    sys.path.insert(0, p)

import numpy as np
import facing
from core import BONES, load_bodies
from kit import Kit
from kitfile import ZONES, corners, read

NAME = 'EuroFamily'
BODY = 'standard'
MODULES = ['padding', 'hose', 'brigandine', 'mail', 'jack', 'breast', 'hats', 'gear', 'knight1480', 'whiteharness', 'marks', 'brothers', 'cloak']      # (the last two: euro-knight's; skipped while they are not there)
REPLACES = ['armor', 'top', 'feet', 'head']
ALL = (-180, 180)

# What is taken from a shipped kit: {file: {its part: the name here}}. The bones it rides come with it, under its file's letter where another here has the name.
LIFT = {'KnightBascinet': {'collar': 'mail.collar', 'mail.skirt': 'mail.skirt'}}
LETTER = {'KnightBascinet': 'b', 'KnightGothic': 'g'}

COVERS = {n: [(bone, a, b, *ALL, 'all') for bone, a, b in rows] for n, rows in {
    'quilt.body': (('pelvis', .46, 1.02), ('spine', 0, 1), ('chest', 0, .86), ('lClavicle', .1, 1.4), ('rClavicle', .1, 1.4)),
    'brigandine': (('pelvis', .46, 1.02), ('spine', 0, 1), ('chest', 0, .86), ('lClavicle', .1, 1.4), ('rClavicle', .1, 1.4)),
    'quilt.collar': (),
    'jack': (('pelvis', .46, 1.02), ('spine', 0, 1), ('chest', 0, .86), ('lClavicle', .1, 1.4), ('rClavicle', .1, 1.4)),
    'mail.coat': (('pelvis', .46, 1.02), ('spine', 0, 1), ('chest', 0, .86), ('lClavicle', .1, 1.4), ('rClavicle', .1, 1.4)),
    'lSleeve.quilt': (('lUpperArm', -.12, 1.02), ('lForearm', 0, .68)), 'rSleeve.quilt': (('rUpperArm', -.12, 1.02), ('rForearm', 0, .68)),
    'lSleeve.puff': (('lUpperArm', -.12, 1.02), ('lForearm', 0, .68)), 'rSleeve.puff': (('rUpperArm', -.12, 1.02), ('rForearm', 0, .68)),
    'lSleeve.under': (('lUpperArm', -.12, 1.02), ('lForearm', 0, .68)), 'rSleeve.under': (('rUpperArm', -.12, 1.02), ('rForearm', 0, .68)),
    'lShoe': (('lFoot', -.5, 1.6), ('lShin', .93, 1.1)), 'rShoe': (('rFoot', -.5, 1.6), ('rShin', .93, 1.1)),
    'lAnkleBoot': (('lFoot', -.5, 1.6), ('lShin', .93, 1.1)), 'rAnkleBoot': (('rFoot', -.5, 1.6), ('rShin', .93, 1.1))}.items()}

# (his own breeches under a coat that hangs over them: on a stout man they stood through it)
for n in ('quilt.hem', 'quilt.skirt', 'jack', 'mail.coat'):
    COVERS.setdefault(n, []).append(('pelvis', -.6, .48, *ALL, 'all'))
    COVERS[n] += [(t + 'Thigh', -.2, .12, *ALL, 'all') for t in 'lr']
    # (and their seat, down to the coat's hem: cut off at -.6, 0.83 m up, what was left came through the stitching behind as small dark triangles with flat tops; his fork stays, seen from below)
    COVERS[n] += [('pelvis', -1.25, -.55, *arc, 'all') for arc in ((95, 180), (-180, -95))]
# (before, his throat shows between its ends: the skin stays there)
COVERS['quilt.collar'] = [('chest', .80, 1.1, 35, 180, 'all'), ('chest', .80, 1.1, -180, -35, 'all'), ('chest', .80, .90, -35, 35, 'all')]


class Lent:
    """A bone of another kit's file, as it is written there."""

    def __init__(self, record):
        self.name, self._record = record['name'], record

    def record(self):
        return self._record


def lifted(path, kit, want, letter):
    """Parts of a shipped kit as they are in its file: {name here: arrays}."""
    head, a = read(path)
    plain = lambda r: json.loads(json.dumps(r))
    mine = {n: i for i, n in enumerate(BONES)}
    mine.update({b.name: b.index for b in kit.own})
    have = {b.name: plain(b.record()) for b in kit.own}
    parts = {i: want[n] for i, n in enumerate(head['parts']) if n in want}
    which = a['part'][a['index'][:, 0]].ravel()
    ridden = np.zeros(len(head['bones']), bool)
    for i in parts:
        f = np.unique(a['index'][which == i])
        ridden[a['bones'][f][a['weights'][f] > 0]] = True
    records = {b['name']: b for b in head['bones'][17:]}
    for j, b in reversed(list(enumerate(head['bones']))[17:]):       # (what they hang on)
        if ridden[j] and b.get('parent') in records:
            ridden[[x if isinstance(x, str) else x['name'] for x in head['bones']].index(b['parent'])] = True
    called, to = {}, np.zeros(len(head['bones']), 'u1')
    for j, b in enumerate(head['bones']):
        if j < 17:
            to[j] = mine[b]
        elif ridden[j]:
            r = dict(b)
            if r.get('parent') in called:
                r['parent'] = called[r['parent']]
            if r['name'].startswith('skirt.') and r['name'] in have:
                # (the one ring round the hips: his mail hangs on the family's, the same but for the mended body's joints and stops, so that it moves with what is worn over it)
                called[b['name']] = r['name']
                to[j] = mine[r['name']]
                continue
            if r['name'] in have and have[r['name']] != r:
                r['name'] = letter + '.' + r['name']
            if r['name'] not in have:
                bone = kit.bone(Lent(r))
                have[r['name']], mine[r['name']] = r, bone.index
            called[b['name']] = r['name']
            to[j] = mine[r['name']]
    zone = np.array([ZONES.index(z) for z in head['zones']], 'u1')
    out = {}
    for i, name in parts.items():
        f = a['index'][which == i]
        if not len(f):
            continue
        used, inv = np.unique(f, return_inverse=True)
        q = {k: a[k][used].copy() for k in ('position', 'normal', 'uv', 'bones', 'weights')}
        q.update({k: a[k][used].ravel().copy() for k in ('zone', 'sway', 'side')})
        q['bones'], q['zone'] = to[q['bones']], zone[q['zone']]
        q['index'] = inv.reshape(-1, 3).astype('u4')
        out[name] = q
    return out


def arrays_of(mesh, name, cords=80.0):
    m = facing.mesh(mesh.copy().named(name))
    d = corners(m, parts=[name], cords=cords)
    W = d.pop('W')
    top = np.argsort(-W, axis=1)[:, :4]
    w = np.take_along_axis(W, top, 1)
    if name.split('.')[0] in ('jack', 'quilt', 'brigandine'):          # (stiff with their layers and plates: they swing on their bones, no wind stirs them, and their sharp stitched valleys were blown open to fine cracks)
        d['sway'] = np.zeros_like(d['sway'])
    assert (1 - w.sum(1)).max() < .02, name + ': more than four bones a point'
    w = w / w.sum(1, keepdims=True)
    return {'position': d['position'].astype('f4'), 'normal': d['normal'].astype('f4'), 'uv': d['uv'].astype('f4'), 'bones': np.where(w > 0, top, 0).astype('u1'), 'weights': w.astype('f4'),
            'zone': d['zone'].astype('u1'), 'sway': d['sway'].astype('f4'), 'side': d['side'].astype('u1'), 'index': d['index'].astype('u4')}


def build(body, level, shipped, only=None):
    """{part: arrays}, the kit, and what each part hides. `only`: these modules."""
    import skirt
    import trunk
    kit = Kit(body, level, hull=.9, boxy=0.0)
    trunk.shape(kit)
    skirt.ring(kit)
    out, covers = {}, dict(COVERS)
    more = {}
    for name in only or MODULES:
        if not os.path.exists(os.path.join(HERE, name + '.py')):
            continue
        module = importlib.import_module(name)
        for n, m in module.build(kit).items():
            assert n not in out, n + ': made twice'
            out[n] = arrays_of(m, n)
        covers.update(getattr(module, 'COVERS', {}))
        more.update(getattr(module, 'LIFTED', {}))                # (what a module takes from the bascinet knight for itself)
        OUTFITS.update(getattr(module, 'OUTFITS', {}))
    for file, want in LIFT.items():
        out.update(lifted('%s/%s.%s.kit.bytes' % (shipped, file, level), kit, {**want, **more} if file == 'KnightBascinet' else want, LETTER[file]))
    return out, kit, covers


def write(path, parts, kit, covers):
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
    assert kit.bones <= 255
    record = lambda c: dict(zip(('bone', 'from', 'to', 'arcFrom', 'arcTo', 'hide'), c))
    head = {'kit': NAME, 'level': kit.level, 'body': BODY, 'heightM': 1.742, 'bones': BONES + [b.record() for b in kit.own], 'parts': names, 'zones': ZONES, 'replaces': REPLACES,
            'covers': [], 'partCovers': {n: [record(c) for c in cs] for n, cs in covers.items() if n in names}, 'vertices': int(at[-1]), 'triangles': len(arrays['index']), 'arrays': where}
    text = json.dumps(head, separators=(',', ':')).encode()
    text += b' ' * (-(12 + len(text)) % 4)
    with open(path, 'wb') as f:
        f.write(gzip.compress(b'AWKT' + struct.pack('<II', 1, len(text)) + text + blob, 9, mtime=0))
    return head


# ---- who wears what

pair = lambda *names: [t + n for n in names for t in 'lr']
LEGS = pair('Hose', 'Shoe')
QUILT = ['quilt.body', 'quilt.collar'] + pair('Sleeve.quilt') + LEGS
UNDER = ['quilt.yoke', 'quilt.collar'] + pair('Sleeve.under') + LEGS
JACK = ['jack', 'quilt.yoke', 'quilt.collar', 'belt'] + pair('Sleeve.quilt') + LEGS
OUTFITS = {
    'jack.laced': ['helmet.kettle', 'helmet.hood', 'jack.laces', 'purse', 'knife'] + JACK,
    'jack.puff': ['helmet.sallet', 'helmet.hood', 'jack.laces', 'purse', 'knife', 'jack', 'quilt.yoke', 'quilt.collar', 'belt'] + pair('Sleeve.puff') + LEGS,
    'jack.mail': ['helmet.kettle', 'helmet.coif', 'brigandine.straps', 'mail.cape', 'purse'] + JACK,
    'jack.cape': ['helmet.kettle', 'helmet.coif', 'quilt.cape', 'jack.laces', 'knife'] + JACK,
    'jack.bare': ['helmet.linen', 'jack.laces', 'purse', 'knife'] + JACK,
    'brigandine': ['helmet.kettle', 'helmet.hood', 'brigandine', 'brigandine.straps', 'quilt.hem', 'belt', 'purse', 'knife', 'quilt.yoke', 'quilt.collar'] + pair('Sleeve.quilt') + LEGS,
    'mail': ['helmet.kettle', 'helmet.hood', 'mail.coat', 'lMail.sleeve', 'rMail.sleeve', 'belt', 'knife'] + UNDER,
    'mail.1200': ['helmet.nasal', 'helmet.mail', 'mail.coat', 'lMail.sleeve', 'rMail.sleeve', 'surcoat', 'belt.over'] + UNDER,
    'breastplate': ['helmet.sallet', 'helmet.coif', 'breast', 'back', 'fauld', 'breast.straps', 'quilt.laces', 'quilt.skirt', 'belt.low'] + QUILT,
}

if __name__ == '__main__':
    bodies = load_bodies(sys.argv[1])[1]
    for level in (sys.argv[4] if len(sys.argv) > 4 else 'near,crowd,far').split(','):
        parts, kit, covers = build(bodies['standard'], level, sys.argv[2])
        head = write('%s/%s.%s.kit.bytes' % (sys.argv[3], NAME, level), parts, kit, covers)
        print(level, head['triangles'], 'triangles', len(kit.own), 'bones', len(parts), 'parts', {o: sum(len(parts[p]['index']) for p in ps if p in parts) for o, ps in OUTFITS.items()}, flush=True)
        print({n: len(q['index']) for n, q in parts.items()}, flush=True)
