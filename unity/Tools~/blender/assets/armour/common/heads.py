"""The heads the game draws, for whatever lies close on a man's face: read from its own file (hacs-faces.bytes) as FaceData.Load, FaceBases and HeadLattice.Build make them, the five base heads and
a set's own photographed men. Points in the head's frame, metres on a head of r = .1025. (The lattice is in head radii as it stands: the skull's axes are not laid on it a second time. A body's
`helm_head` is another outline, for helmets: before the mouth and the chin a man stands up to 15 mm out of it.)"""
import functools
import gzip
import os
import struct

import numpy as np

FILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), *['..'] * 5, 'Assets', 'Hacs', 'Viewer', 'Resources', 'hacs-faces.bytes')
R = .1025


class Bytes:
    def __init__(self, b):
        self.b, self.o = b, 4

    def one(self, f):
        v = struct.unpack_from('<' + f, self.b, self.o)[0]
        self.o += struct.calcsize('<' + f)
        return v

    def many(self, d, n):
        v = np.frombuffer(self.b, d, n, self.o)
        self.o += v.nbytes
        return v

    def name(self):
        n = self.one('B')
        self.o += n
        return self.b[self.o - n:self.o].decode()


@functools.lru_cache(None)
def men(sets=('japanese',)):
    """{name: (rows, columns, 3)}: the five men's bases, and every man of these sets."""
    r = Bytes(gzip.decompress(open(FILE, 'rb').read()))
    assert r.b[:4] == b'HFAC' and r.one('i') == 1
    r.many('<f8', 3)
    scale, polars, azimuths = r.one('d'), r.one('i'), r.one('i')
    half = [{}, {}]
    for sex in half:
        cols = r.one('i')
        r.many('<f8', cols)
        rows = r.one('i')
        r.many('<f8', rows)
        for _ in range(r.one('B')):
            n = r.name()
            sex[n] = r.many('<i2', rows * cols * 3).reshape(rows, cols, 3) / scale
            r.many('<u2', (polars + 1) * azimuths)
    bases, share, own = [r.name() for _ in range(r.one('B'))], {}, {}
    for _ in range(r.one('H')):
        s = r.name()
        share[s] = [{bases[r.one('B')]: r.one('d') for _ in range(r.one('B'))} for _ in half][0]
    c, h, w = r.one('i'), r.one('i'), r.one('i')
    basis = r.many('<i2', c * h * w * 3).reshape(c, h, w, 3)
    for _ in range(r.one('H')):
        n = r.name()
        own[n] = np.tensordot(r.many('<f8', c), basis, 1)
    out = dict(half[0])
    for s in sets:
        total = sum(share[s].values())
        out.update({n: sum(v / total * half[0][b] for b, v in share[s].items()) + d for n, d in own.items() if n.startswith(s + '-m')})
    return {n: np.concatenate([p[:, 1:][:, ::-1] * [1, 1, -1], p], 1) * R for n, p in out.items()}


@functools.lru_cache(None)
def outline(names=None, sets=('japanese',)):
    """The greatest of them: heights (every 2 mm), angles (every 3 degrees from the front) and how far out one of them reaches there."""
    from scipy.ndimage import zoom
    ys, az = np.arange(-.134, .0721, .002), np.arange(0, 181, 3.0)
    top = np.zeros((len(ys), len(az)))
    for n, p in men(sets).items():
        if names and n not in names:
            continue
        p = np.stack([zoom(p[..., i], (6, 3), order=1) for i in range(3)], -1).reshape(-1, 3)
        i = np.rint((p[:, 1] - ys[0]) / .002).astype(int)
        j = np.rint(np.degrees(np.abs(np.arctan2(p[:, 2], p[:, 0]))) / 3).astype(int)
        on = (i >= 0) & (i < len(ys))
        np.maximum.at(top, (i[on], j[on]), np.hypot(p[on, 0], p[on, 2]))
    return ys, np.radians(az), top


def out(y, a, names=None):
    """How far out the greatest of them reaches at a height and an angle from the front."""
    from scipy.ndimage import map_coordinates
    ys, az, top = outline(names)
    y, a = np.broadcast_arrays(np.asarray(y, float), np.abs((np.asarray(a, float) + np.pi) % (2 * np.pi) - np.pi))
    at = np.stack([(np.clip(y, ys[0], ys[-1]) - ys[0]) / .002, a / az[1]]).reshape(2, -1)
    return map_coordinates(top, at, order=1, mode='nearest').reshape(y.shape)
