"""The two tassets: pointed, fluted plates hung by a pair of straps from the fauld's lowest hoop over the front of each thigh. Each is one stiff hinge: it
swings, the raised thigh lifts it, and it rides up with the hoop it hangs from."""
import numpy as np
import hang
from core import B, Mesh, unit
from plates import Plate, buckle, flutes, strap
from .trunk import oval, thigh_stops, tipping

FACE = np.radians(30)             # which way round it looks
WIDE, TOP, FOOT = .079, .954, .775


def surface(kit, side):
    """Hung straight from the hoop's edge, curved round the thigh: (across -1..1, height) -> a place."""
    k = kit.k
    c = np.array([-.022 + oval(FACE, .150, .172, .205) * np.cos(FACE), 0, oval(FACE, .150, .172, .205) * np.sin(FACE)])
    out = np.array([np.cos(FACE), 0, np.sin(FACE)])
    across = np.array([-np.sin(FACE), 0, np.cos(FACE)])

    def f(u, y):
        x = np.asarray(u, float) * kit.pick(WIDE, .068, WIDE) * (1 + .10 * (TOP - y) / (TOP - FOOT))
        p = c + across * x[..., None] - out * (x ** 2 / kit.pick(.13, .16, .13))[..., None] + out * (.012 * (TOP - y) / (TOP - FOOT))[..., None]
        p[..., 1] = y
        return p * [1, 1, side] * k
    return f, out * [1, 1, side], across * [1, 1, side]


def build(kit):
    return Mesh.join([Mesh.join(one(kit, side, t)).named(t + 'Tasset') for side, t in ((1, 'l'), (-1, 'r'))])


def one(kit, side, t):
    k = kit.k
    f, out, across = surface(kit, side)
    tips = tipping(kit)
    point = lambda y: f(np.array([0.0]), np.array([y]))[0]
    if kit.far:
        bone = B[t + 'Thigh']
    else:
        J, E = point(TOP + .018), point(FOOT)
        down = unit(E - J)
        stops = [[c for c in thigh_stops(kit, kit.pick(.006, .028, 0)) if c.bone[0] == t]]
        bone = hang.chain(kit, t + 'Tasset', kit.chains['fauld']['low2'], [J, E], axis=unit(np.cross(down, out)), limits=(16,), stops=stops, halves=(.07,), pushed=100, hang=1.0, slide=.02, ground=True)[0].index

    def g(u, v):
        a = np.abs(u)
        top = TOP - .012 * a ** 2
        foot = FOOT + .052 * a ** 1.6 + .006 * np.cos(a * 9) * (a > .1) * kit.near
        return f(u, top + (foot - top) * v)
    half = np.array(kit.pick([0, .12, .29, .40, .51, .62, .73, .86, 1.0], [0, .5, 1], [0, 1]), float)
    u = np.concatenate([-half[:0:-1], half])
    fan = (lambda u, v: .0055 * np.clip(1 - np.abs(u) / .09, 0, 1) ** 1.2 + flutes(np.where((np.abs(u) > .15) & (np.abs(u) < .88), (np.abs(u) - .29) / .22, np.nan), .0044, .9) * np.clip((v - .12) / .3, 0, 1) * np.clip((1 - v) / .12, 0, 1)) if kit.near else None
    P = Plate(kit, g, u[None], np.linspace(0, 1, kit.pick(8, 3, 2))[:, None], lambda p: np.broadcast_to(out, p.shape), bone, inner=True, relief=fan,
              rims={'top': ('roll', .0022), 'left': ('roll', .0024), 'right': ('roll', .0024), 'foot': ('rope', .0032)})
    parts = P.parts
    if kit.near:
        for x in (-.52, .52):             # its straps, riveted to the hoop, buckled on the plate
            q = f(np.full(5, x), np.array([TOP + .026, TOP + .012, TOP - .002, TOP - .018, TOP - .034])) + out * (np.array([.0030, .0034, .0044, .0046, .0046]) * k)[:, None]
            # (its upper end on the hoop itself)
            from .trunk import HOOPS, keel, shape
            T = shape(kit)
            for i, y in enumerate((TOP + .024, TOP + .006)):
                a = np.arctan2(q[i, 2], q[i, 0] - T.x0)
                q[i] = T.point(T.s_of_y(np.array([y * k])), np.array([a]), (HOOPS[3][2] + .006) * k)[0]
            W = np.zeros((5, kit.bones))
            W[0, tips['low2']] = 1
            W[1] = P.W[0] * .5 + W[0] * .5
            W[2:, bone] = 1
            n = np.tile(out, (5, 1))
            parts += [strap(q, n, .019, W)] + buckle(q[3] + out * .0010, [0, 1, 0], out, .022, W[4])
    return parts
