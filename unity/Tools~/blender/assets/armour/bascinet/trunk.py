"""The trunk: the mail shirt he stands in, whole behind; the globose breastplate over its front, down to the waist and round to the side line, with its
stop-rib and brass borders; the straps that hold it, crossed on the back; and the mail standard round his neck, its edge bound in leather."""
import numpy as np
from around import between, cut, grid, mirrored, oval, put, s_at, tube_plate, wrap
from core import B, Mesh, apply, keyed, smooth, unit, weights
from plates import Held, Plate, border, buckle, strap
from fittings import heads, rivets
from shapes import face_out, sheet, tube

r_ = np.radians
WAIST = 1.066
# The outline over the plate: how far before, behind and to each side of the middle.
LINE = [(.66, .149, .160, .1830), (.72, .149, .160, .1825), (.80, .148, .160, .1795), (.88, .145, .158, .1730), (.94, .141, .153, .1655), (.99, .135, .143, .1580), (1.03, .129, .131, .1495), (WAIST, .1250, .120, .1400),
        (1.10, .1430, .118, .1480), (1.14, .1620, .121, .1555), (1.18, .1735, .126, .1560), (1.22, .1765, .131, .1535), (1.26, .1720, .135, .1490), (1.30, .1595, .137, .1440), (1.34, .1350, .134, .1380), (1.38, .1110, .125, .1240), (1.42, .086, .112, .105), (1.45, .07, .10, .09)]
SQUARE = 2.12                     # nearly round
UNDER = -.0085                    # the mail under the plate


def shape(kit):
    return cut(kit, LINE, SQUARE)


def around_(kit, y, phi, out=0.0):
    """The same outline as a plain tube, for what hangs below the waist: heights on the 1.742 m man."""
    y, phi = np.broadcast_arrays(np.asarray(y, float), np.asarray(phi, float))
    L, x0 = np.array(LINE), kit.trunk.x0 / kit.k
    r = oval(phi, *[np.interp(y, L[:, 0], L[:, i]) for i in (1, 2, 3)], n=SQUARE, x0=x0) + out
    c, s = np.cos(phi), np.sin(phi)
    return np.stack([x0 + r * c, y, r * s], -1) * kit.k, np.stack([c, 0 * c, s], -1)


def side_of(y):
    """How far round the breastplate runs: to the side line, then in along a deep arm-hole."""
    return r_(keyed([(1.0, 94), (1.150, 94), (1.170, 86), (1.192, 74), (1.22, 61), (1.26, 50.5), (1.30, 45.5), (1.35, 44.5), (1.40, 46), (1.45, 46)], y, True))


def breast(kit):
    near = kit.near
    u = mirrored(kit.pick([0, .10, .21, .33, .45, .57, .68, .78, .87, .94, 1.0], [0, .45, .90, 1], [0, .6, 1]))
    a = np.abs(u)
    foot = np.full(u.shape, WAIST - .004)
    top = 1.352 + .050 * np.clip(a / .80, 0, 1) ** 2.2
    lines = between(foot, top, kit.pick(17, 6, 4))
    if kit.crowd:                       # (its brass borders are narrow faces of the plate itself)
        lines = [foot, foot + .015, 1.18 + 0 * u, top - .015, top]
    phi, s = grid(kit, u, lines, side_of, 0.0)
    bone = B['chest']
    # (a gentle roundness of its own, no ridge)
    P = put(kit, phi, s, 0.0 * phi + kit.pick(0, .0035, .004), bone, rims={'left': ('gilt', .0032), 'right': ('gilt', .0032), 'top': ('gilt', .0034), 'foot': ('gilt', .0030)})
    parts = P.parts
    if kit.crowd:
        c = np.tile(np.repeat(np.arange(len(u) - 1), 2), len(lines) - 1)
        r = np.repeat(np.arange(len(lines) - 1), (len(u) - 1) * 2)
        parts[0].zone = np.where((c == 0) | (c == len(u) - 2) | (r == 0) | (r == len(lines) - 2), 'gilt', 'steel').astype(object)
    if not near:
        return parts
    # its brass borders: bands laid along the edges
    p, n = P.p, P.n
    for e, wide in (('left', .0130), ('right', .0130), ('top', .0125), ('foot', .0125)):
        parts.append(band(kit, P, e, wide))
    rows, cols = P.rows, P.cols
    W1 = lambda k: np.tile(P.W[0], (k, 1))
    # the stop-rib: a V standing off the plate under the neck, a rivet at each end
    q = np.linspace(-1, 1, 25)
    b = np.abs(q)
    y = 1.284 + .068 * b ** 1.12
    f = r_(29) * q
    p, n = lay_on(kit, y, f, .0014)
    parts.append(border(tube(p, np.array([.0024 + .0014 * (1 - x) for x in b]), W1(25), 'steel', 6, up=n, squash=1.35)))
    p, n = lay_on(kit, np.array([1.279, 1.356, 1.356]), np.array([0, r_(30.5), -r_(30.5)]), .0004)
    parts.append(heads(p, n, .0040, W1(3), 'steel', 7, rings=2))
    # rivets by the arm-holes, where the straps are held inside
    p, n = lay_on(kit, np.array([1.375, 1.360, 1.375, 1.360, 1.30, 1.10, 1.10]), r_(np.array([36, 40, -36, -40, 0, 86, -86])), .0004)
    parts.append(heads(np.delete(p, 4, 0), np.delete(n, 4, 0), .0030, W1(6), 'gilt', 6))
    return parts


def lay_on(kit, y, phi, out):
    s = s_at(kit, y, phi)
    return shape(kit).point(s, phi, out * kit.k), shape(kit).normal(s, phi)


def band(kit, P, side, wide, over=.0017, zone='gilt'):
    """A flat border laid along one edge of a plate, inward from it."""
    p, n, W, _ = P.edge(side)
    q = {'left': P.p[:, 2], 'right': P.p[:, -3], 'top': P.p[2], 'foot': P.p[-3]}[side]
    d = unit(q - p)
    t = np.gradient(p, axis=0)
    t = unit(t)
    d = unit(d - t * np.einsum('ij,ij->i', d, t)[:, None])
    inner = p + d * wide * kit.k
    # (kept on the plate: the way along the surface from the edge, dropped to it)
    from core import nearest_on
    m = P.parts[0]
    g = [p + n * over]
    for share in (.5, 1.0):
        x = p + d * wide * kit.k * share
        i, c, bary = nearest_on(m.v, m.f, x)
        nn = unit((P.n.reshape(-1, 3)[m.f[i]] * bary[..., None]).sum(1))
        g.append(c + nn * over)
    g = np.array(g)
    b = face_out(sheet(g.reshape(-1, 3), 3, len(p), np.tile(W, (3, 1)), zone), np.tile(n, (3, 1)))
    b = border(b)
    # a line of small rivets down the middle of it
    return b


def shirt(kit):
    """The mail shirt from the waist to the neck: all of the back, the sides, and under the plate as far as an arm-hole shows it."""

    cols = kit.pick(41, 13, 7)
    T, k = shape(kit), kit.k
    phi = np.linspace(-np.pi, np.pi, cols)
    y = np.array(kit.pick(np.concatenate([[1.03, 1.05], np.linspace(1.075, 1.38, 12), [1.400, 1.418, 1.432]]), [1.03, 1.12, 1.30, 1.42], [1.03, 1.22, 1.42]))
    # (under the plate it goes in farther: it cannot be seen there)
    side = side_of(y)
    P, N = [], []
    for v, sd in zip(y, side):
        a = np.abs(phi)
        deep = UNDER - .006 * smooth(sd - .10, sd - .40, a) + .0065 * smooth(sd + .15, sd + .55, a) * smooth(1.42, 1.38, v)
        deep = deep - .0065 * smooth(1.090, 1.066, v)           # (in under the skirt's upper edge)
        s = s_at(kit, np.full(cols, v), phi)
        P.append(T.point(s, phi, deep * k))
        N.append(T.normal(s, phi))
    P, N = np.array(P), np.array(N)
    if kit.near:                    # (it lies in shallow folds where nothing presses on it)
        P = P + N * (.0014 * np.sin(P[..., 1] * 95 + 2.2 * np.cos(3 * phi)[None]) * (np.abs(phi) > 1.7))[..., None]
    W = weights(P.size // 3, {'chest': 1}, kit.bones)
    low = P.reshape(-1, 3)[:, 1] / k
    W[:, B['chest']] = .5 + .5 * smooth(1.02, 1.12, low)
    W[:, B['pelvis']] = 1 - W[:, B['chest']]
    m = face_out(sheet(P.reshape(-1, 3), len(y), cols, W, 'mail'), N.reshape(-1, 3))
    m.uv[:, 0] = np.tile(phi, len(y)) * .840 / (2 * np.pi)
    if kit.near:                    # what the plate hides is left out
        q = m.v[m.f].mean(1)
        a, h = np.abs(np.arctan2(q[:, 2], q[:, 0] - T.x0)), q[:, 1] / k
        m = m.keep(~((a < side_of(h) - .30) & (h < 1.345) & (h > 1.09)))
    return [m]


def collar(kit):
    """The standard: a close collar of mail standing up the neck, its upper edge bound in scalloped leather; its foot under the plate and the shirt."""
    if kit.far:
        return []
    cols, k = kit.pick(31, 7, 0), kit.k
    phi = np.linspace(-np.pi, np.pi, cols)
    T = shape(kit)
    c, s = np.cos(phi), np.sin(phi)

    def ring(y, front, back, side):
        r = oval(phi, front, back, side, 2.1, 0.0)
        return np.stack([-.012 + r * c + (y - 1.42) * .06, np.full(cols, y) + .012 * (1 - c) * (y > 1.47), r * s], 1) * k
    foot = T.point(s_at(kit, 1.392 + .018 * np.abs(s) + .012 * np.clip(-c, 0, 1), phi), phi, .0010 * k)
    G = [foot, ring(1.432, .094, .106, .099), ring(1.455, .087, .092, .083), ring(1.480, .084, .083, .076), ring(1.505, .083, .080, .073)]
    G = np.array(G if kit.near else [G[0], G[4]])
    C = G.mean(1, keepdims=True)
    n = unit((G - C) * [1, .2, 1])
    v = np.repeat(np.linspace(0, 1, len(G)), cols)
    W = weights(len(v), {'chest': 1 - smooth(.15, .75, v), 'neck': smooth(.15, .75, v)}, kit.bones)
    parts = [face_out(sheet(G.reshape(-1, 3), len(G), cols, W, 'mail'), n.reshape(-1, 3))]
    parts[0].uv = np.stack([np.tile(phi, len(G)) * .680 / (2 * np.pi), parts[0].uv[:, 1] * 1.25], 1)               # (finer rings, as the aventail's)
    if kit.near:
        w = weights(cols, {'neck': 1}, kit.bones)
        e, up = G[-1], n[-1]
        scallop = .0045 * np.abs(np.sin(phi * 7.5))[:, None] * [0, 1, 0]
        g = np.stack([e + up * .0030 - [0, .014, 0] - scallop, e + up * .0030 + [0, .002, 0], e + [0, .004, 0], e - up * .003 - [0, .006, 0]])
        parts.append(face_out(sheet(g.reshape(-1, 3), 4, cols, np.tile(w, (4, 1)), 'leather'), np.concatenate([up, up, up * .2 + [0, 1, 0], -up])))
    return parts


def straps(kit):
    """What holds the plate: over the shoulders from its corners, crossed between the shoulder blades, to the side line at the waist; and one round the waist behind."""
    if kit.far:
        return []
    k = kit.k
    W = lambda n: weights(n, {'chest': 1}, kit.bones)
    parts = []
    for s in (1, -1) if kit.crowd else ():      # (a crowd man's: two flat bands, crossed)
        phi = r_(np.array([108, 150, 197, 262.0])) * s
        p, n = lay_on(kit, np.array([1.395, 1.330, 1.200, 1.095]), phi, .0135 + .0015 * (s > 0))
        w = unit(np.cross(np.gradient(p, axis=0), n)) * .012
        parts.append(face_out(sheet(np.stack([p + w, p - w]).reshape(-1, 3), 2, 4, W(8), 'leather'), np.tile(n, (2, 1))))
    if kit.crowd:
        return parts
    for s in (1, -1):
        phi = r_(np.array([42, 60, 82, 105, 128, 148, 166, 182, 199, 217, 236, 256, 268.0])) * s
        y = np.array([1.374, 1.405, 1.418, 1.414, 1.392, 1.358, 1.317, 1.272, 1.226, 1.180, 1.138, 1.104, 1.092])
        lift = np.interp(np.degrees(np.abs(phi)), [42, 62, 150, 182, 210, 268], [.0042, .0052, .0050, .0052 + .0030 * (s > 0), .0050, .0046])
        p, n = lay_on(kit, y, phi, lift)
        parts.append(strap(p, n, .021, W(len(p)), thick=.0030))
        p1, n1 = lay_on(kit, np.array([1.100]), np.array([r_(258) * s]), .0050)
        parts += buckle(p1[0], p[-1] - p[-3], n1[0], .024, W(1)[0])
        q, m = lay_on(kit, np.array([1.386, 1.372]), r_(np.array([47, 40])) * s, .0066)
        parts.append(heads(q, m, .0034, W(2), 'gilt', 6))
    phi = r_(np.linspace(88, 272, 21))
    p, n = lay_on(kit, np.full(21, 1.088), phi, .0040)
    parts.append(strap(p, n, .021, W(21), thick=.0030))
    p1, n1 = lay_on(kit, np.array([1.088]), np.array([np.pi + .35]), .0046)
    return parts + buckle(p1[0], p[13] - p[11], n1[0], .026, W(1)[0])


def build(kit):
    shape(kit)
    named = lambda ms, n: [m.named(n) for m in ms]
    return Mesh.join(named(breast(kit), 'breast') + named(straps(kit), 'back') + named(shirt(kit), 'mail') + named(collar(kit), 'collar'))
