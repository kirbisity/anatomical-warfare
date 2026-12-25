"""Plates laid round a man: the trunk's shell cut to an armour's own outline, places on it by height and azimuth, and plates round a limb."""
import numpy as np
from core import smooth
from plates import Held, Plate
from scipy.ndimage import gaussian_filter

r_ = np.radians


def wrap(phi):
    return (np.asarray(phi, float) + np.pi) % (2 * np.pi) - np.pi


def oval(phi, front, back, side, n=2.25, x0=-.022):
    c, s = np.cos(phi), np.sin(phi)
    d = np.where(c > 0, front - x0, back + x0)
    return ((np.abs(c) / d) ** n + (np.abs(s) / side) ** n) ** (-1 / n)


def mirrored(half):
    half = np.asarray(half, float)
    return np.concatenate([-half[:0:-1], half])


def between(a, b, n):
    return [a + (b - a) * q for q in np.linspace(0, 1, n)]


def turned(az, side):
    """Azimuths are given 0 the front, 90 out from the body, 180 behind, on both arms and both legs."""
    return -az if side > 0 else az


def cut(kit, line, square=2.25):
    """The kit's trunk shell cut to an armour's own outline, `line` [(height, front, back, side: m)]: nothing of the man under it is drawn, so the
    plate may be slimmer than he is. `square`: 2 an ellipse, more a squarer round."""
    T, k = kit.trunk, kit.k
    if getattr(T, 'harness', False):
        return T
    L = np.array(line)
    r = T.r.copy()
    a = np.abs(wrap(T.phi))[None]
    # one smooth body all the way up before and behind; over the shoulders the man's own, a little out
    mine = np.where(T.s[:, None] <= T.split, 1, 1 - smooth(r_(58), r_(80), a) * smooth(1.55, .95, np.pi - a) * 1.0)
    for _ in range(12):
        T.r = r
        p = T._raw(T.s[:, None], T.phi[None]) / k
        at = np.arctan2(p[..., 2], p[..., 0] - T.x0 / k)
        want = oval(at, *[np.interp(p[..., 1], L[:, 0], L[:, i]) for i in (1, 2, 3)], n=square)
        have = np.hypot(p[..., 0] - T.x0 / k, p[..., 2])
        r = r + (want - have) * k * mine * .7
    over = T.s > T.split
    r[over] = r[over] * mine[over] + np.maximum(r[over], T.body_r[over] + .004) * (1 - mine[over])
    T.r = gaussian_filter(r, (1.3, 1.4), mode=('nearest', 'wrap'))
    T.harness = True
    return T


def s_at(kit, y, phi):
    """How far up the (cut) shell a height is, at an azimuth (the shell's upper part leans in, so it is looked up)."""
    T = kit.trunk
    y, phi = np.broadcast_arrays(np.asarray(y, float) * kit.k, np.asarray(phi, float))
    s = np.linspace(0, 1, 160)
    out = np.empty(y.size)
    for i, (q, a) in enumerate(zip(y.ravel(), phi.ravel())):
        out[i] = np.interp(q, np.maximum.accumulate(T._raw(s, np.full(160, a))[:, 1]), s)
    return out.reshape(y.shape)


def put(kit, phi, s, over, bone, **more):
    """A Plate whose grid is given point by point on the (cut) trunk's shell."""
    T = kit.trunk
    f = Held(T.point(s, phi, over), T.normal(s, phi))
    return Plate(kit, f.point, *f.grid(), f.out, bone, step=(.35, .35), **more)


def grid(kit, u, lines, sides, base):
    """s and phi for columns `u` (-1..1) and rows through the heights `lines` (each a height for every column): a plate's side edge, `sides`(height), is where |u| is 1."""
    phi = np.array([base + u * sides(np.broadcast_to(np.asarray(y, float), u.shape)) for y in lines])
    return phi, s_at(kit, np.array([np.broadcast_to(np.asarray(y, float), u.shape) for y in lines]), phi)


def tube_plate(kit, S, side, y0, y1, a0, a1, over, bone, rows, cols, relief=None, wrap=False, **more):
    """A plate round a limb: rows from `y0` to `y1` down the bone (numbers or functions of the azimuth in degrees), columns from `a0` to `a1`."""
    val = lambda y, a: (y(a) if callable(y) else y + 0 * a) * kit.k

    def f(a, v):
        y = val(y0, a) + (val(y1, a) - val(y0, a)) * v
        return S.point(y, turned(r_(a), side), (over(a, v) if callable(over) else over) * kit.k)
    a = np.linspace(a0, a1, cols, endpoint=not wrap) if np.ndim(cols) == 0 else np.asarray(cols, float)
    v = np.linspace(0, 1, rows) if np.ndim(rows) == 0 else np.asarray(rows, float)
    return Plate(kit, f, a[None], v[:, None], S.outward, bone, relief=relief, wrap=wrap, step=(.6, 4e-3), **more)
