"""The cuirasses whose lames are joined by silk: the sewn do (nuinobe) of broad lames in pairs of cords set apart (photographs 11, left, and 19, left), and the do-maru, narrow rows all
hidden in their lacing (05, and 11, right), as older men and warrior monks had it. Both on the common barrel, under the common straps."""
import numpy as np
from around import between, grid, mirrored, put, r_, s_at
from core import B, Mesh, unit
from dou import back_of, side_of
from laced import rows
from okegawa import TRUNK, lift, neckline
from plates import border
from shapes import tube
from shapes_of import trunk

FOOT = 1.050
COVERS = {'do.nuinobe': TRUNK, 'do.maru': TRUNK}


def build(kit):
    trunk(kit)
    return {'do.nuinobe': lift(kit, Mesh.join(made(kit, 'spaced', 1.262, 5)), .0060), 'do.maru': lift(kit, Mesh.join(made(kit, 'dense', 1.290, 8)), .0060)}


def made(kit, lacing, high, lames):
    parts = []
    for front in (True, False):
        sides, base = (side_of, 0.0) if front else (back_of, np.pi)

        def f(u, v, sides=sides, base=base, front=front):
            u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
            y = high + (FOOT - high) * v + .008 * (1 - np.clip(u, -1, 1) ** 2) * v
            phi = base + u * np.interp(y, HEIGHTS, sides(HEIGHTS))
            return kit.trunk.point(s_at(kit, y, phi), phi, .0004 if front else -.0010)
        out = lambda p: (p - np.array([kit.trunk.x0, 1.15 * kit.k, 0])) * [1, .2, 1]
        chest = lambda i: B['chest']
        parts += plate(kit, front, sides, base, high)
        if not kit.near:
            ms = rows(kit, f, out, 1, chest, kit.pick(None, 7, 4), 'dense' if lacing == 'dense' else 'none', step=(4e-3, 6e-3))
            for m in ms:
                m.zone = np.where(m.zone.astype(str) == 'lacquer', 'laced' if lacing == 'spaced' else 'lacquer', m.zone.astype(str)).astype(object)
            parts += ms
        elif lacing == 'spaced':
            parts += rows(kit, f, out, lames, chest, mirrored([0, .2, .4, .6, .78, .92, 1.0]), 'spaced', at=np.linspace(-.90, .90, 9), step=(4e-3, 6e-3), proud=.0032, lap=.14, thick=.0018, cord=1.05, more=(.34, .56, .78))
        else:
            parts += rows(kit, f, out, lames, chest, 45, 'dense', step=(4e-3, 6e-3), proud=.0028, lap=.12, thick=.0016, pitch=.020, cord=.9)
        if kit.near:                              # the sides' edges
            for s in (-1, 1):
                p = f(np.full(9, s * .999), np.linspace(0, 1, 9))
                n = unit(out(p))
                W = np.zeros((9, kit.bones))
                W[:, B['chest']] = 1
                parts.append(border(tube(p + n * .001, .0022, W, 'lacquer', 4, up=n)))
    return parts


HEIGHTS = np.linspace(1.03, 1.40, 60)


def plate(kit, front, sides, base, low):
    """The solid plate over the lames, to the neck."""
    u = mirrored(kit.pick([0, .16, .32, .46, .58, .70, .82, .93, 1.0], [0, .5, 1], [0, 1]))
    top = neckline(front, np.abs(u))
    ys = between(np.full(u.shape, low - .012), top, kit.pick(6, 3, 2))
    phi, s = grid(kit, u, ys, sides, base)
    over = 0 * s + (0 if front else -.0010)
    if kit.near:
        over = over + np.array([.0, .0002, .0006, .0010, .0020, .0036])[:, None]
    P = put(kit, phi, s, over, B['chest'], zone='lacquer', thick=.0018, rims={'left': ('gilt', .0020), 'right': ('gilt', .0020), 'foot': ('gilt', .0020)})
    return P.parts
