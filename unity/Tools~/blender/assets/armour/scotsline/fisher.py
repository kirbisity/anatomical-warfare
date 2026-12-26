"""Ewan Mill, a fisher lad of the Mearns in the winter of 1651 to 1652: a short jacket of dark wool, seamed down the back and flaring in skirts to the top of the thigh; breeches of undyed
hodden grey, gathered under the knee; the shirt's collar turned down over the jacket; bare shins and feet, for he wades and climbs. Cut on the Europeans' shell (../euroline/shells.py), with
their sleeve, their breeches' folds, their ring of hinges round the hips. No photograph or find is copied: the cut is the plain one of the century, and what is judgement is said to be.

  python fisher.py <bodies.json> <out folder> [near,crowd,far]"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', 'euroline'))
import family                                        # (sets the shared modules' paths)
import numpy as np
from core import B, Mesh, load_bodies, smooth, unit, weights
from hose import around
from kit import Kit
from padding import sleeve
from shapes import clip, face_out, sheet, tube
from shells import cloth, hole, quilt, sway, weigh

r_ = np.radians
FOOT = .800                       # the jacket's hem (m on the 1.742 m man)
VENTS = (np.pi, r_(100), r_(-100))


def out(kit, y, phi):
    if not kit.near:
        return .003 + .010 * smooth(.98, FOOT, y)
    y, phi = np.asarray(y, float), np.asarray(phi, float)
    waist = -.0060 * np.exp(-((y - 1.055) / .040) ** 2)
    sag = .0024 * np.sin(y * 62 + 2 * np.sin(2 * phi + .4)) * smooth(1.34, 1.24, y) * smooth(1.06, 1.12, y)
    skirts = smooth(1.02, FOOT, y) * (.0130 + .0060 * np.sin(phi * 5 + .8) + .0030 * np.sin(phi * 9 + 2))
    slit = -.0050 * smooth(.96, .90, y) * sum(np.exp(-(((phi - v + np.pi) % (2 * np.pi) - np.pi) / .05) ** 2) for v in VENTS)
    return .0045 + waist + sag + skirts + slit


def neck(phi):
    return .975 - .040 * np.clip(np.cos(phi), 0, 1) ** 1.5


def jacket(kit):
    S, cols = quilt(kit), kit.pick(72, 14, 8)
    phi = np.linspace(-np.pi, np.pi, cols, endpoint=False) + 1e-4
    s0 = S.s(np.full(cols, 1.33), phi)
    rows = [S.up(s0 + (neck(phi) - s0) * t, phi, .0045) for t in np.linspace(1, 0, kit.pick(7, 3, 2))[:-1]]
    rows += [S.on(np.full(cols, y), phi, out(kit, y, phi)) for y in np.linspace(1.33, FOOT, kit.pick(30, 6, 4))]
    p, n = (np.array([r[i] for r in rows]) for i in (0, 1))
    parts = cloth(kit, p, n, phi, 'cloth', wrap=True, lining='cloth_dark', deep=5, thick=.005)
    parts[0], _ = clip(parts[0], hole(kit, parts[0].v) + (.10 if kit.near else .16))
    if not kit.near:
        return parts
    line = lambda v, a, r, zone, off: (lambda q, w: tube(q, r, weigh(kit, q, a), zone, 4, up=w, sway=sway(kit, q)))(*S.on(v, a, out(kit, v, a) + off))
    # the seams: down the middle of the back, and one to each side of it from the armhole to the skirt's vent
    v = np.linspace(1.375, FOOT + .003, 40)
    parts.append(line(v, 0 * v + np.pi, .0026, 'cloth_dark', .0006))
    for s in (1, -1):
        a = s * (r_(100) + r_(36) * np.exp(-((v[8:] - 1.30) / .16) ** 2))
        parts.append(line(v[8:], a, .0024, 'cloth_dark', .0004))
    parts.append(line(np.linspace(1.355, FOOT + .003, 34), np.zeros(34) + 1e-3, .0030, 'cloth_dark', .0008))
    for h in np.arange(.985, 1.35, .058):          # (its buttons, of horn or cloth)
        q, w = S.on(np.array([h, h]), np.array([.075, .105]), out(kit, np.array([h, h]), np.array([.075, .105])) + .0035)
        parts.append(tube(q, .0062, weigh(kit, q, np.array([.075, .105])), 'wood', 6, up=w, squash=.6))
    e, w = p[-1], n[-1]
    parts.append(tube(e - w * .002, .0042, weigh(kit, e, phi), 'cloth_dark', 5, True, up=w, sway=sway(kit, e)))
    return parts


def collar(kit):
    """The shirt's: up the neck, and turned down over the jacket's own, open at the throat."""
    if kit.far:
        return []
    k, cols = kit.k, kit.pick(40, 9, 0)
    phi = np.linspace(.20, 2 * np.pi - .20, cols)
    S, c, s = quilt(kit), np.cos(phi), np.sin(phi)
    ring = lambda y, f, b, w: np.stack([-.012 + ((np.abs(c) / np.where(c > 0, f, b)) ** 2.1 + (np.abs(s) / w) ** 2.1) ** (-1 / 2.1) * c + (y - 1.42) * .10, y - .030 * np.clip(c, 0, 1) ** 2 + .010 * (1 - c), ((np.abs(c) / np.where(c > 0, f, b)) ** 2.1 + (np.abs(s) / w) ** 2.1) ** (-1 / 2.1) * s], 1) * k
    G = [ring(*v) for v in ((1.420, .076, .090, .083), (1.446, .070, .082, .074), (1.452, .074, .087, .079))]
    low = .925 + .004 * np.sin(phi * 3 + 1) * (1 if kit.near else 0)
    for t in kit.pick((.35, .7, 1.0), (1.0,), ()):
        G.append(G[2] * (1 - smooth(0, .5, t)) + S.up(.985 + (low - .985) * t, phi, .0125 + .0016 * np.sin(phi * 3) * (1 if kit.near else 0))[0] * smooth(0, .5, t))
    G = np.array(G)
    n = unit((G - G.mean(1, keepdims=True)) * [1, .3, 1]).reshape(-1, 3)
    up = np.repeat(np.clip(np.array([.6, 1, .9] + [.45, .1, 0][:len(G) - 3] if kit.near else [.6, 1, .9, 0]), 0, 1), cols)
    m = face_out(sheet(G.reshape(-1, 3), len(G), cols, weights(len(up), {'chest': 1 - up, 'neck': up}, kit.bones), 'sleeve'), n)
    if not kit.near:
        return [m]
    back = m.copy(m.v - n * .003)
    back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
    e = (len(G) - 1) * cols + np.arange(cols)
    return [m, back, tube(m.v[e], .0024, m.W[e], 'sleeve', 4, up=n[e])]


def breeches(kit, side, t):
    """One leg of them, from under the skirts: wide at the thigh, gathered into a band under the knee."""
    cols = kit.pick(24, 7, 4)
    ys = kit.pick(np.concatenate([np.linspace(-.385, .040, 17), [.056, .068, .078, .090]]), np.array([-.37, -.17, .02, .085]), np.array([-.37, .085]))

    def more(e, az):
        full = .010 + .022 * smooth(-.38, -.05, e) * smooth(.084, .030, e)
        if not kit.near:
            return full + .003
        fold = np.sin(4 * az + 1.6 * np.sin(e * 13 + side)) * .0065 + np.sin(9 * az + side + 6 * e) * .0024
        sag = .0070 * np.sin(np.pi * (e + .010 * np.sin(2 * az)) / .046) * smooth(-.06, .02, e) * smooth(.078, .045, e)
        return full + (fold + sag) * smooth(-.38, -.24, e) * smooth(.086, .050, e)
    m, G, n, W = around(kit, side, t, ys, more, 'trim', cols)
    if not kit.near:
        return [m]
    return [m, tube(G[-2][:-1] + n[-2][:-1] * .001, .0045, W[-2][:-1], 'trim', 5, True, up=n[-2][:-1])]


def cuff(kit, side, t):
    """The shirt's sleeve, a finger's breadth of it at the wrist."""
    if not kit.near:
        return []
    F, k = kit.of(t + 'Forearm'), kit.k
    az = np.arange(17) * 2 * np.pi / 16
    G = np.array([F.world(np.full(17, y * k), az, np.full(17, r * k)) for y, r in ((.226, .0300), (.250, .0325), (.272, .0330), (.274, .0290))])
    n = unit(G - G[:, :-1].mean(1, keepdims=True)).reshape(-1, 3)
    return [face_out(sheet(G, 4, 17, weights(68, {t + 'Forearm': 1}, kit.bones), 'sleeve'), n)]


ALL = (-180, 180, 'all')
COVERS = {
    'jacket': [('pelvis', -.6, 1.02, *ALL), ('spine', 0, 1, *ALL), ('chest', 0, .86, *ALL), ('lClavicle', .1, 1.4, *ALL), ('rClavicle', .1, 1.4, *ALL)],
    'collar': [('chest', .86, 1.1, 40, 180, 'all'), ('chest', .86, 1.1, -180, -40, 'all')],
    **{t + 'Sleeve': [(t + 'UpperArm', -.12, 1.02, *ALL), (t + 'Forearm', 0, .68, *ALL)] for t in 'lr'},
    **{t + 'Breeches': [(t + 'Thigh', -.3, 1.1, *ALL), (t + 'Shin', -.1, .10, *ALL)] for t in 'lr'}}


def build(kit):
    parts = {'jacket': jacket(kit), 'collar': collar(kit)}
    for side, t in ((1, 'l'), (-1, 'r')):
        parts[t + 'Sleeve'] = sleeve(kit, side, t, 'cloth', .0, None, False) + cuff(kit, side, t)
        parts[t + 'Breeches'] = breeches(kit, side, t)
    return {n: family.arrays_of(Mesh.join(p), n) for n, p in parts.items() if p}


def whole(path):
    """A kit worn as it is, not by a recipe of its parts: what it hides stands in the file as the whole kit's."""
    import gzip
    import json
    import struct
    d = gzip.decompress(open(path, 'rb').read())
    n = struct.unpack('<I', d[8:12])[0]
    h, blob = json.loads(d[12:12 + n]), d[12 + n:]
    h['covers'] = [c for name in h['parts'] for c in h['partCovers'].get(name, [])]
    del h['partCovers']
    t = json.dumps(h, separators=(',', ':')).encode()
    t += b' ' * (-(12 + len(t)) % 4)
    with open(path, 'wb') as f:
        f.write(gzip.compress(d[:8] + struct.pack('<I', len(t)) + t + blob, 9, mtime=0))


if __name__ == '__main__':
    import skirt
    import trunk
    family.NAME, family.REPLACES = 'ScotsFisher', ['armor', 'top']
    bodies = load_bodies(sys.argv[1])[1]
    for level in (sys.argv[3] if len(sys.argv) > 3 else 'near,crowd,far').split(','):
        kit = Kit(bodies['standard'], level, hull=.9, boxy=0.0)
        trunk.shape(kit)
        skirt.ring(kit)
        parts = build(kit)
        path = '%s/ScotsFisher.%s.kit.bytes' % (sys.argv[2], level)
        head = family.write(path, parts, kit, COVERS)
        whole(path)
        print(level, head['triangles'], 'triangles', len(kit.own), 'bones', {n: len(q['index']) for n, q in parts.items()}, flush=True)
