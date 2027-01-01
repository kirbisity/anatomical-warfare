"""The foot soldier's breast and back (photograph 29, right): plain plates from a common smith, dented; the breast in two, the lower one drawn up to a point and held to the upper by
a strap; a short skirt of one lame; straps over the shoulders and at the sides. Behind, no more than such a plate must have: its edge, its straps."""
import numpy as np
from around import between, grid, mirrored, put
from core import B, Mesh, keyed, smooth, weights
from plates import border, buckle, strap
from shapes import studs
from shells import evened, shell

r_ = np.radians
LINE = [(.66, .176, .188, .210), (.80, .174, .187, .206), (.94, .165, .175, .192), (.99, .159, .165, .182), (1.03, .153, .154, .174), (1.055, .151, .148, .170), (1.10, .158, .145, .169), (1.14, .167, .147, .170), (1.18, .174, .150, .171), (1.22, .176, .154, .169), (1.26, .171, .157, .164),
        (1.30, .160, .157, .158), (1.34, .140, .152, .150), (1.38, .117, .140, .134), (1.42, .093, .122, .112), (1.45, .077, .107, .096)]
WAIST = 1.052
FRONT = [(.95, 92), (1.150, 92), (1.170, 86), (1.192, 75), (1.22, 63), (1.26, 53), (1.30, 48), (1.35, 46), (1.45, 46)]
BEHIND = [(.95, 87), (1.130, 86), (1.165, 74), (1.21, 60), (1.27, 50), (1.36, 45), (1.45, 44)]          # (cut well in for the arm: at 66 degrees its edge stood in the sleeve)


def line(kit):
    return shell(kit, 'breast', LINE)


def dents(kit, phi, y):
    """Hammer marks and old blows: a common plate is never true (m)."""
    if not kit.near:
        return 0.0
    d = .0007 * np.sin(11 * phi + 60 * y) * np.sin(7 * phi - 85 * y + 1) + .0005 * np.sin(23 * phi + 140 * y)
    for a0, y0, deep, wide in ((.45, 1.16, .0026, .11), (-.30, 1.22, .0022, .09), (-.75, 1.12, .0024, .10), (.15, 1.10, .0018, .08), (2.7, 1.25, .0024, .10)):
        d = d - deep * np.exp(-((phi - a0) / wide) ** 2 - ((y - y0) / (wide * .16)) ** 2)
    return d


def behind(kit):
    return evened(shell(kit, 'back', LINE))


def piece(kit, u, lines, keys, base, over, bone, S=None, **more):
    S = S or line(kit)
    phi, s = grid(S, u, lines, lambda y: r_(keyed(keys, y, True)), base)
    y = np.array([np.broadcast_to(np.asarray(v, float), u.shape) for v in lines])
    return put(S, phi, s, over + dents(kit, (phi + np.pi) % (2 * np.pi) - np.pi, y), bone, **more)


def lay_on(kit, y, phi, out, S=None):
    """On the plates: the breast's before, the back's behind."""
    if S is None and np.max(np.abs(phi)) > r_(100):
        S = behind(kit)
    return (S or line(kit)).on(np.asarray(y, float), np.asarray(phi, float), out)


def breast(kit):
    bone = B['chest']
    u = mirrored(kit.pick(np.linspace(0, 1, 13), [0, .5, 1], [0, 1.0]))
    a = np.abs(u)
    top = 1.345 + .048 * np.clip(a / .85, 0, 1) ** 2.0
    rows = between(0 * u + (1.10 if kit.near else WAIST), top, kit.pick(16, 5, 4))
    # (its foot goes in under the lower plate)
    parts = piece(kit, u, rows, FRONT, 0.0, kit.pick(-.0040 * smooth(1.165, 1.12, np.array(rows)), .003, .004), bone, rims={'left': ('roll', .0030), 'right': ('roll', .0030), 'top': ('roll', .0036)}, bare=('foot',)).parts
    if not kit.near:
        return parts
    # the lower plate: up to a point before, down to the arm-holes at the sides
    head = 1.236 - .072 * np.clip(a / .95, 0, 1) ** .85
    parts += piece(kit, u, between(0 * u + WAIST, head, 13), FRONT, 0.0, .0034, bone, rims={'left': ('roll', .0024), 'right': ('roll', .0024), 'top': ('roll', .0014), 'foot': ('roll', .0024)}).parts
    W1 = lambda n: weights(n, {'chest': 1}, kit.bones)
    p, n = lay_on(kit, [1.160, 1.160], r_(np.array([74, -74])), .0040)
    parts.append(border(studs(p, n, .0044, W1(2), 'steel', 8, .6, rings=2)))
    # the strap that holds the point up
    y = np.linspace(1.205, 1.290, 6)
    p, n = lay_on(kit, y, 0 * y, .0058)
    parts.append(strap(p, n, .017, W1(6), thick=.0030))
    parts += buckle(p[4] + n[4] * .0018, p[5] - p[3], n[4], .024, W1(1)[0], 'steel')
    parts.append(border(studs(p[[0]] + n[[0]] * .0016, n[[0]], .0040, W1(1), 'steel', 7, .5)))
    return parts


def back(kit):
    u = mirrored(kit.pick(np.linspace(0, 1, 10), [0, .5, 1], [0, 1.0]))
    rows = between(0 * u + WAIST, 1.372 + .026 * np.clip(np.abs(u) / .85, 0, 1) ** 2, kit.pick(17, 5, 4))
    return piece(kit, u, rows, BEHIND, np.pi, kit.pick(-.0010, .002, .003), B['chest'], S=behind(kit),
                 rims={'left': ('roll', .0024), 'right': ('roll', .0024), 'top': ('roll', .0030), 'foot': ('roll', .0024)}).parts


def fauld(kit):
    """One lame below the waist before, and one behind: from under the plates' feet, standing out over the hips."""
    parts = []
    bone = kit.mix('pelvis', 'chest', .35) if kit.near else B['pelvis']
    for keys, base, foot, cols in ((FRONT, 0.0, 1.000, 13), (BEHIND, np.pi, 1.006, 9)):
        u = mirrored(kit.pick(np.linspace(0, 1, cols), [0, .5, 1], [0, 1.0]))
        ys = between(0 * u + foot + .006 * np.abs(u), 0 * u + WAIST + .012, kit.pick(5, 2, 2))
        flare = np.linspace(.0075, (-.0022 if base == 0 else -.0050) if kit.near else 0, len(ys))[:, None] + 0 * u
        parts += piece(kit, u, ys, keys, base, flare, bone, rims={'foot': ('roll', .0024), 'left': ('roll', .0018), 'right': ('roll', .0018)}, bare=('top',), inner=2 if kit.near else False).parts
    return parts


def straps(kit):
    if kit.far:
        return []
    W = lambda n: weights(n, {'chest': 1}, kit.bones)
    parts = []
    at = np.linspace(0, 1, 8)
    for s in (1, -1):
        n0 = kit.pick(11, 4, 0)
        x = np.linspace(0, 1, n0)
        phi = r_(np.interp(x, at, [34, 44, 58, 76, 98, 118, 134, 146])) * s
        y = np.interp(x, at, [1.352, 1.382, 1.405, 1.418, 1.416, 1.400, 1.378, 1.350])
        p, n = lay_on(kit, y, phi, np.interp(x, at, [.0055, .0056, .0065, .0075, .0085, .0090, .0085, .0050]))
        parts.append(strap(p, n, .024, W(n0), thick=.0034))
        if not kit.near:
            continue
        parts += buckle(p[2] + n[2] * .0020, p[3] - p[1], n[2], .030, W(1)[0], 'steel')
        parts.append(border(studs(p[[0, -1]] + n[[0, -1]] * .0018, n[[0, -1]], .0042, W(2), 'steel', 7, .5)))
        q, m = lay_on(kit, np.full(5, 1.092), r_(np.linspace(74, 108, 5)) * s, .0052)
        parts.append(strap(q, m, .019, W(5), thick=.0030))
        parts += buckle(q[1] + m[1] * .0018, q[2] - q[0], m[1], .026, W(1)[0], 'steel')
    return parts


def build(kit):
    out = {'breast': breast(kit), 'back': back(kit), 'fauld': fauld(kit), 'breast.straps': straps(kit)}
    return {n: Mesh.join(p) for n, p in out.items() if p}
