"""The haidate: a panel over the front and the outside of each thigh, small lacquered plates tied row on row by blue cord on dark cloth, bound at its edge.
Tied behind the thigh, so it rides it; its last rows, over the knee, are one stiff hinge that falls down over a bent knee and is held off by the shin."""
import numpy as np
import hang
from around import turned
from core import B, Mesh, keyed, smooth, unit
from hang import Capsule
from laced import pads, rows
from plates import border, lay
from shapes import resample, tube
from shapes_of import sleeve

r_ = np.radians
TOP, FOLD, FOOT = .060, .300, .418
MIDDLE, HALF = 26, 78             # the way it looks (degrees out from the front), and its half width
OUT = .0092


def outline(kit, t):
    """The thigh's round with the hakama, hanging straight from its fullest place."""
    S = sleeve(kit, t + 'Thigh', square=2.2)
    y = S.ys / kit.k
    full = lambda r, a, b: np.where(y < .20, r, np.maximum(r, np.interp(.20, y, r) + (np.interp(y, [.20, .44], [0, -a]) + b * 0) * kit.k))
    S.front, S.back, S.left, S.right = (full(r, a, 0) for r, a in ((S.front, .012), (S.back, .012), (S.left, .008), (S.right, .008)))
    return S


def surface(kit, side, t):
    S, k = outline(kit, t), kit.k

    def f(u, v):
        y = TOP + (FOOT - TOP) * np.asarray(v, float)
        a = MIDDLE + np.asarray(u, float) * (HALF - 14 * np.clip(v, 0, 1) - (24 * np.clip(-u, 0, 1) + 30 * np.clip(u, 0, 1)) * smooth(.55, 0, v))
        # (it leaves the leg a little towards its edges and its foot)
        return S.point(y * k, turned(r_(a), side), (OUT + .0075 * np.abs(u) ** 4 + .023 * smooth(.45, 1, v)) * k)
    return f, S.outward


def build(kit):
    return Mesh.join([Mesh.join(one(kit, side, t)).named(t + 'ThighGuard') for side, t in ((1, 'l'), (-1, 'r'))])


def one(kit, side, t):
    k = kit.k
    f, out = surface(kit, side, t)
    n = 6
    fold = (FOLD - TOP) / (FOOT - TOP)
    low = B[t + 'Thigh']
    if kit.near:
        G = kit.of(t + 'Shin')
        c = lambda y: G.world(np.array([y * k]), np.array([0.0]), np.array([0.0]))[0]
        J, E = f(np.array([0.0]), np.array([fold]))[0], f(np.array([0.0]), np.array([1.0]))[0]
        away = out(J[None])[0]
        J, E = (p - unit(away) * .008 * k for p in (J, E))
        d = unit(E - J)
        low = hang.chain(kit, t + 'ThighGuard.low', t + 'Thigh', [J, E], axis=unit(np.cross(d, away)), limits=(45,), stops=[[Capsule(t + 'Shin', c(.0), c(.16), .080 * k, .080 * k)]], halves=(.07,), pushed=60, hang=.55)[0].index
    parts = []
    lines = np.linspace(0, 1, n + 1)
    ride = lambda i: low if lines[i] >= fold - .01 else B[t + 'Thigh']
    at = np.linspace(-.86, .86, 9)
    if not kit.near:
        return rows(kit, f, out, 1, ride, kit.pick(None, 5, 3), 'none')
    parts += rows(kit, f, out, n, ride, 13, 'none', proud=.0028, thick=.0016)
    # the plates' own seams and their ties: a dot over each lap, a smaller one below
    for i in range(n):
        h = lines[i + 1] - lines[i]
        W = np.zeros((1, kit.bones))
        W[0, ride(i)] = 1
        for q, size in ((.10, 1.0), (.52, .72)):
            if i == 0 and q < .3:
                continue
            p, nn = lay(f, at, np.full(9, lines[i] + h * q), out, (2e-3, 4e-3))
            parts.append(pads(p + nn * .0028 * (1 - q), nn, np.tile([0, 1, 0], (9, 1)) + unit(np.cross(nn, [0, 1, 0])) * .5, .0125 * size, .0088 * size, W, 'cloth', .0022 * size, sides=4))
    # the dark cloth it is sewn on, showing as a border at the sides and the foot
    u = np.array([-1.10, -.98])
    for s in (-1, 1):
        for a, b in ((0, fold), (fold, 1.0)):
            v = np.linspace(a, b + (.05 if b == 1 else 0), 4)
            bone = low if a > 0 else B[t + 'Thigh']
            parts += cloth(kit, f, out, np.repeat((s * u)[None], 4, 0), np.repeat(v[:, None], 2, 1), bone)
    parts += cloth(kit, f, out, np.repeat(np.linspace(-1.10, 1.10, 13)[None], 2, 0), np.repeat([[.99], [1.05]], 13, 1), low)
    rim = np.concatenate([np.stack([np.full(6, -1.10), np.linspace(0, fold, 6)], 1), np.stack([np.full(4, -1.10), np.linspace(fold, 1.03, 4)], 1)[1:], np.stack([np.linspace(-1.08, 1.08, 13), np.full(13, 1.05)], 1), np.stack([np.full(4, 1.10), np.linspace(1.03, fold, 4)], 1), np.stack([np.full(6, 1.10), np.linspace(fold, 0, 6)], 1)[1:]])
    p, nn = lay(f, rim[:, 0], rim[:, 1], out, (2e-3, 4e-3))
    W = np.zeros((len(p), kit.bones))
    W[np.arange(len(p)), np.where(rim[:, 1] > fold + 1e-6, low, B[t + 'Thigh'])] = 1
    parts.append(border(tube(p - nn * .001, .0036, W, 'cloth_dark', 5, up=nn)))
    return parts


def cloth(kit, f, out, u, v, bone):
    from plates import Plate
    return Plate(kit, f, u, v, out, bone, 'cloth_dark', relief=lambda a, b: np.full(np.shape(b), -.0012), step=(2e-3, 4e-3), bare=('top', 'foot', 'left', 'right')).parts
