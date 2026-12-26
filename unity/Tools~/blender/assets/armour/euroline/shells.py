"""The outlines the foot soldier's clothes and plates are cut to, one over the other: the quilted coat, the brigandine over it, the breastplate over it. Each is one shell from
mid-thigh to the neck, so a garment is one sheet with no seam at the belt; above the hips it bends with the trunk, below it hangs on the mail skirt's own hinges
(../bascinet/skirt.py), as whatever else is worn there, so no two of them cross."""
import numpy as np
import skirt
from around import cut
from coat import armhole
from core import smooth, weights
from shapes import TrunkShell, face_out, sheet

r_ = np.radians
# (height, how far before the middle, behind it, to each side: m on the 1.742 m man)
QUILT = [(.66, .160, .164, .200), (.72, .160, .164, .201), (.80, .158, .164, .199), (.88, .154, .161, .193), (.94, .149, .156, .182), (.99, .144, .150, .170), (1.03, .140, .141, .161), (1.066, .139, .134, .157),
         (1.10, .141, .131, .156), (1.14, .146, .132, .158), (1.18, .150, .135, .159), (1.22, .151, .139, .157), (1.26, .148, .142, .152), (1.30, .141, .143, .146), (1.34, .128, .139, .139), (1.38, .108, .129, .125),
         (1.42, .086, .114, .106), (1.45, .071, .101, .091)]
COAT = .0085                      # the brigandine over the quilted coat: leather, its plates inside
SQUARE = 2.2


class Shell:
    """The kit with another trunk: what around.py asks of a kit."""

    def __init__(self, kit, line, square=SQUARE, low=.655):
        self._kit = kit
        self.trunk = TrunkShell(kit.body, low * kit.k, breast=1.2 * kit.k, hull=.9, boxy=0.0, rows=80)
        cut(self, line, square)
        self.__init_heights__()

    def __init_heights__(self):
        self.ss = np.linspace(0, 1, 200)
        g = self.trunk._raw(np.repeat(self.ss[:, None], 73, 1), np.tile(np.linspace(-np.pi, np.pi, 73), (200, 1)))[..., 1]
        self.yy = np.maximum.accumulate(g, 0) + np.arange(200)[:, None] * 1e-8

    def __getattr__(self, n):
        return getattr(self.__dict__['_kit'], n)

    def s(self, y, phi):
        """How far up the shell a height (m on the 1.742 m man) is."""
        y, phi = np.broadcast_arrays(np.asarray(y, float) * self.k, np.asarray(phi, float))
        a = (phi.ravel() + np.pi) % (2 * np.pi)
        j = np.clip(a / (2 * np.pi) * 72, 0, 71.999)
        i, t = j.astype(int), j % 1
        out = [(1 - t[n]) * np.interp(v, self.yy[:, i[n]], self.ss) + t[n] * np.interp(v, self.yy[:, i[n] + 1], self.ss) for n, v in enumerate(y.ravel())]
        return np.array(out).reshape(y.shape)

    def up(self, s, phi, out=0.0):
        """Places `out` over it, and the way out there."""
        return self.trunk.point(s, phi, np.asarray(out) * self.k), self.trunk.normal(s, phi)

    def on(self, y, phi, out=0.0):
        y, phi = np.broadcast_arrays(np.asarray(y, float), np.asarray(phi, float))
        return self.up(self.s(y, phi), phi, out)


def shell(kit, name, line, square=SQUARE):
    key = 'shell ' + name
    if key not in kit.limb:
        kit.limb[key] = Shell(kit, line, square)
    return kit.limb[key]


def quilt(kit):
    return shell(kit, 'quilt', QUILT)


def evened(shell, least=.006, rows=7.0):
    """Behind, the shell one smooth sheet from the waist to the neck, nowhere less than `least` over what it was: a plate does not follow the shoulder blades."""
    from scipy.ndimage import gaussian_filter1d, maximum_filter1d
    T = shell.trunk
    if not getattr(T, 'even', False):
        a = np.abs((T.phi + np.pi) % (2 * np.pi) - np.pi)
        up = gaussian_filter1d(maximum_filter1d(T.r, 9, axis=0, mode='nearest'), rows, axis=0, mode='nearest') + least
        T.r = T.r + np.maximum(up - T.r, 0) * smooth(r_(80), r_(105), a)[None] * smooth(.45, .55, T.s / T.split)[:, None]
        T.even = True
        shell.__init_heights__()
    return shell


def hole(kit, p):
    """Above 0 outside the armholes: the coat's own, its strap run out to the point of the shoulder, over the sleeve's head."""
    k = kit.k
    q = np.array(p, float)
    high = smooth(1.30, 1.40, q[:, 1] / k)
    q[:, 2] = np.sign(q[:, 2]) * (np.abs(q[:, 2]) - .022 * k * high)
    return armhole(kit, q) - .02


def tucked(kit, p, out=.0015):
    """Places drawn in under a coat wherever the coat lies over them (`out` over the quilting at most); free where its armhole is open."""
    from scipy.spatial import cKDTree
    S = quilt(kit)
    if 'tuck' not in kit.limb:
        s, a = np.meshgrid(np.linspace(.62, 1, 130), np.linspace(0, 2 * np.pi, 220, endpoint=False), indexing='ij')
        q, n = S.up(s, a)
        kit.limb['tuck'] = cKDTree(q.reshape(-1, 3)), q.reshape(-1, 3), n.reshape(-1, 3)
    tree, q, n = kit.limb['tuck']
    f = np.asarray(p, float).reshape(-1, 3)
    i = tree.query(f)[1]
    high = np.einsum('ij,ij->i', f - q[i], n[i]) - out * kit.k
    under = smooth(-.22, .02, hole(kit, f))
    return (f - n[i] * (np.maximum(high, 0) * under)[:, None]).reshape(np.shape(p))


def weigh(kit, p, phi=None):
    """A garment's weights at places on it: the trunk's bend shared between hips and chest, and the hinges below the belt."""
    p = np.asarray(p, float).reshape(-1, 3)
    y = p[:, 1] / kit.k
    if phi is None:
        phi = np.arctan2(p[:, 2], p[:, 0] - quilt(kit).trunk.x0)
    up = smooth(1.01, 1.09, y)          # (above the belt it goes with the ribs: plates, or a coat stiff with them, lie on it)
    if kit.far:
        s = smooth(1.0, .78, y) * .8
        l = smooth(-.05, .05, p[:, 2])
        return weights(len(p), {'pelvis': (1 - s) * (1 - up), 'chest': (1 - s) * up, 'lThigh': s * l, 'rThigh': s * (1 - l)}, kit.bones)
    base = weights(len(p), {'pelvis': 1 - up, 'chest': up}, kit.bones)
    return skirt.ring(kit).weigh(base, p[:, 1], np.asarray(phi, float).ravel(), .028 * kit.k)


def sway(kit, p, most=.35):
    return most * smooth(skirt.HINGE, skirt.HEM, np.asarray(p)[..., 1] / kit.k).ravel()


def cloth(kit, p, n, phi, zone, wrap=False, lining=None, deep=0, thick=.004):
    """A grid (rows from the top down) as a garment; `deep`: so many rows of its inside, from the hem."""
    if wrap:                          # (its last column again at the first's place: the weave runs on across the seam)
        p, n = (np.concatenate([g, g[:, :1]], 1) for g in (p, n))
        phi = np.append(phi, phi[0] + 2 * np.pi)
    rows, cols = p.shape[:2]
    q, m3 = p.reshape(-1, 3), n.reshape(-1, 3)
    W = weigh(kit, q, np.broadcast_to(phi, p.shape[:2]))
    m = face_out(sheet(q, rows, cols, W, zone, sway=sway(kit, q)), m3)
    parts = [m]
    if kit.near and deep:
        # (its upper edge ends in the dark, well in: it stood out of a jack's stitching behind as small black triangles, where the skirt bends)
        up = np.repeat(np.clip(1 - np.abs(np.arange(rows) - (rows - 1 - deep)) / 2, 0, 1), cols)
        back = m.copy(q - m3 * (thick + .016 * kit.k * up)[:, None])
        back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
        back.zone = np.array([lining or zone] * len(m.f), dtype=object)
        row = np.repeat(np.arange(rows - 1), (cols - 1) * 2)
        parts.append(back.keep(row >= rows - 1 - deep))
    return parts
