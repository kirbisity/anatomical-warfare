"""The jupon: fitted cloth over the breastplate, laced down the front, its sleeves short over the spaudlers with a white guard and a dagged ochre edge,
its skirt on the mail skirt's own hinges; the red plaque belt on the hips with its end hanging, and a rondel dagger at his right side.
All of these are parts of their own: hidden, the bare harness under them is whole."""
import numpy as np
import shoulders
import skirt
from core import B, Mesh, smooth, unit, weights
from plates import border
from fittings import heads, rivets
from shapes import ball, face_out, sheet, tube
from trunk import WAIST, around_, lay_on, r_, s_at, shape

OVER = .0086                      # the cloth over the plate
HEM = .690
BELT = 1.034


def body(kit):
    T, k = shape(kit), kit.k
    phi = np.linspace(-np.pi, np.pi, 41 if kit.near else kit.pick(0, 13, 7))
    if kit.near:                        # (closer before, where it is laced)
        phi = phi - .30 * np.sin(phi)
    cols = len(phi)
    y = np.array(kit.pick(np.concatenate([np.linspace(1.050, 1.20, 15), [1.216, 1.235, 1.258, 1.282, 1.306, 1.330, 1.352, 1.372, 1.384]]), [1.045, 1.13, 1.23, 1.32, 1.38], [1.045, 1.22, 1.38]))
    P, N = [], []
    for v in y:
        out = padded(kit, v, phi) + (creases(v, phi) if kit.near else 0)        # (drawn tight: creases across from the lacing, closer at the waist)
        s = s_at(kit, np.full(cols, v), phi)
        # (in under the arms, where the sleeve is sewn)
        out = out - .0075 * np.exp(-((np.abs(phi) - 1.5) / .30) ** 2) * smooth(1.15, 1.22, v) * smooth(1.40, 1.34, v) * (not kit.far)
        P.append(T.point(s, phi, out * k + .0050 * k * smooth(1.50, 1.75, np.abs(phi))))
        N.append(T.normal(s, phi))
    P, N = np.array(P), np.array(N)
    h = P.reshape(-1, 3)[:, 1] / k
    up = smooth(1.02, 1.10, h)
    W = weights(len(h), {'chest': .5 + .5 * up, 'pelvis': .5 - .5 * up}, kit.bones)
    parts = [face_out(sheet(P.reshape(-1, 3), len(y), cols, W, 'cloth'), N.reshape(-1, 3))]
    if kit.near:
        parts += lace(kit, np.arange(1.066, 1.335, .0190), lambda y, f, o: lay_on(kit, y, f, padded(kit, y, f) + .0022 + o), lambda y: weights(len(y), {'chest': .5 + .5 * smooth(1.02, 1.10, y), 'pelvis': .5 - .5 * smooth(1.02, 1.10, y)}, kit.bones))
    return parts


def padded(kit, y, phi):
    """The cloth over the plate: close at the waist, fuller over the chest."""
    return kit.pick(OVER, .0145, .042 - .022 * smooth(1.45, 1.8, np.abs(phi))) + .0045 * np.exp(-((np.asarray(y, float) - 1.23) / .07) ** 2) * smooth(1.45, 1.0, np.abs(phi))


def creases(y, phi):
    """Pulled across by the lacing: long folds from the front round to the sides, sharp above and soft under, each its own length (m)."""
    a = np.abs(phi)
    t = y * 34 + .55 * np.cos(phi * 1.5 + 5 * y) + .35 * np.sin(phi * 3 + 1)
    fold = 1 - np.abs(((t % 1) - .35) / .5)
    long = .45 + .55 * np.sin(np.floor(t) * 2.4 + (phi > 0) * 1.9) ** 2
    return .0048 * np.clip(fold, 0, 1) ** 1.3 * long * smooth(1.45, .9, a) * smooth(1.27, 1.19, y) * smooth(.80, .90, y)


def lace(kit, ys, on, W):
    """Criss-crossed lacing down the front: a dark seam under it, a lace from eyelet to eyelet."""
    out = []
    y = np.linspace(ys[0], ys[-1], len(ys))
    p, n = on(y, 0 * y, .0008)
    out.append(border(tube(p, .0022, W(y), 'cloth_dark', 3, up=n, squash=.5)))
    for s in (1, -1):
        f = np.where(np.arange(len(ys)) % 2, s, -s) * .062
        p, n = on(ys, f, .0016)
        out.append(border(tube(p, .0014, W(ys), 'cloth_dark', 3, up=n)))
    return out


def low(kit):
    """Its skirt, open a little at the sides below, and the lacing's end."""
    k = kit.k
    out = lambda y, phi: kit.pick(OVER - .0014 - .0018 * np.exp(-((np.abs(phi) - 1.45) / .45) ** 2), .014, .028) * np.ones_like(y + phi) + kit.pick(.0052 * smooth(1.60, 1.75, np.abs(phi)) * smooth(1.0, 1.05, y), 0, 0)
    parts, p, n, W = skirt.hung(kit, 1.058, HEM, out, 'cloth', kit.pick(47, 13, 7), inner=2, inner_zone='cloth_dark', sway=.6)
    if kit.near:
        c = p.shape[1]
        w = W.reshape(*p.shape[:2], -1)
        parts.append(border(tube(p[-1] - n[-1] * .0002, .0018, w[-1], 'cloth_light', 3, up=n[-1], sway=np.full(c, .6))))
        ys = np.arange(1.047, .752, -.0190)
        on = lambda y, f, o: around_(kit, y, f, OVER + .0010 + o + skirt.folds(kit, y, f))
        ww = lambda y: skirt.weigh(kit, np.stack([0 * y, y * k, 0 * y], 1), 0 * y)
        parts += lace(kit, ys, on, ww)
    return parts


def sleeve(kit, side, t):
    """Over the spaudler: every point of it rides what the plate under it rides."""
    f, S = shoulders.surface(kit, side, t)
    cols = kit.pick(21, 7, 5)
    u = np.linspace(-1, 1, cols)                          # round from under the arm by the front, over, and behind
    rows = kit.pick([-40, -28, -10, 10, 28, 44, 58, 72, 86, 102, 116, 128], [-40, 20, 75, 128], [-30, 70, 215])
    G = []
    for q in rows:
        crease = .0016 * np.sin(u * 9 + q * .12) if kit.near else 0
        G.append(shoulders.tube_at(kit, side, t, u, q, kit.pick(shoulders.SLEEVE + .0020 * float(smooth(40, 100, q)), .018, .028) + crease))
    G = np.array(G)
    C = G.mean(1, keepdims=True)
    q = np.repeat(np.array(rows, float), cols)
    W = shoulders.weigh(kit, t, q)
    parts = [face_out(sheet(G.reshape(-1, 3), len(rows), cols, W, 'cloth'), (G - C).reshape(-1, 3))]
    if kit.far:                          # (in two colours by its rows)
        parts[0].zone = np.where(np.arange(len(parts[0].f)) >= len(parts[0].f) // 2, 'cloth_light', 'cloth').astype(object)
        return parts
    # the white guard, then the ochre sleeve cut in long dags to the elbow
    def ring(q0, over):
        return shoulders.tube_at(kit, side, t, u, q0, over)
    if kit.near:
        g = np.array([ring(125, .0118), ring(134, .0122), ring(143, .0112)])
        parts.append(face_out(sheet(g.reshape(-1, 3), 3, cols, shoulders.weigh(kit, t, np.repeat([126.0, 134, 143], cols)), 'felt'), (g - g.mean(1, keepdims=True)).reshape(-1, 3)))
        n = 6
        c = n * 8 + 1
        u2 = np.linspace(-1, 1, c)
        tooth = np.abs(np.sin(np.linspace(0, n * np.pi, c))) ** .55
        end = 176 + 56 * tooth
        qs = [140 + (end - 140) * v for v in (0, .3, .55, .8, 1.0)]
        g = np.array([shoulders.tube_at(kit, side, t, u2, x, .0088 + .0045 * i / 4 + .0022 * np.sin(u2 * 21) * i / 4) for i, x in enumerate(qs)])
        W = shoulders.weigh(kit, t, np.array(qs).ravel())
        sway = np.repeat([0, .1, .25, .45, .7], c)
        n3 = (g - g.mean(1, keepdims=True)).reshape(-1, 3)
        m = face_out(sheet(g.reshape(-1, 3), 5, c, W, 'cloth_light', sway=sway), n3)
        back = m.copy(m.v - unit(n3) * .0022)
        back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
        parts += [m, back.keep(np.arange(len(back.f)) >= len(back.f) // 2)]
    else:
        g = np.array([ring(126, .019), ring(205, .016)])
        parts.append(face_out(sheet(g.reshape(-1, 3), 2, cols, shoulders.weigh(kit, t, np.repeat([126.0, 200], cols)), 'cloth_light'), (g - g.mean(1, keepdims=True)).reshape(-1, 3)))
    return parts


def belt_line(kit, phi):
    """At the top of the hips, a little lower before."""
    return BELT - .003 * np.cos(phi)


def belt(kit):
    k = kit.k
    over = kit.pick(OVER + .0050, .021, .037)
    cols = kit.pick(49, 13, 7)
    phi = np.linspace(-np.pi, np.pi, cols)
    y = belt_line(kit, phi)
    half = kit.pick(.0150, .019, .022)
    rows = kit.pick([(1, 0), (.8, .0030), (-.8, .0030), (-1, 0)], [(1, 0), (-1, 0)], [(1, 0), (-1, 0)])
    g = np.array([around_(kit, y + half * a, phi, over + o)[0] for a, o in rows])
    n = around_(kit, y, phi, over)[1]
    # (it goes as the cloth under it goes)
    W = lambda f: skirt.weigh(kit, np.stack([0 * f, np.full(len(f), BELT * k), 0 * f], 1), f)
    parts = [face_out(sheet(g.reshape(-1, 3), len(g), cols, np.tile(W(phi), (len(g), 1)), 'sash'), np.tile(n, (len(g), 1)))]
    if not kit.near:
        return parts
    parts[0].side[:] = 0
    # the plaques: small gilt crosses of four petals
    f = np.arange(-160, 180, 20.0)
    f = r_(f[np.abs(f - 13) > 9])
    p, n = around_(kit, belt_line(kit, f), f, over + .0032)
    parts += plaques(kit, p, n, np.tile([0, 1.0, 0], (len(f), 1)), W(f))
    # the buckle, and the long end through it, hanging by the thigh on its hinge
    f = r_(13.0)
    c, n = (x[0] for x in around_(kit, np.array([belt_line(kit, f)]), np.array([f]), over + .0060))
    a = np.linspace(0, 2 * np.pi, 13)[:-1]
    s = unit(np.cross([0, 1.0, 0], n))
    ringp = c + (np.cos(a)[:, None] * s + np.sin(a)[:, None] * [0, 1.0, 0]) * .0200
    parts.append(border(tube(ringp, .0030, W(np.full(12, f)), 'gilt', 5, True, up=np.tile(n, (12, 1)))))
    return parts


def plaques(kit, p, n, up, W, r=.0062, sway=None):
    s = np.cross(up, n)
    out = []
    for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        out.append(heads(p + s * a * r * .72 + up * b * r * .72, n, r * .52, W, 'gilt', 4, .35, sway))
    return out


def belt_end(kit):
    """The belt's long end, down before the left thigh: a hinge of its own on the panel behind it."""
    if not kit.near:
        return []
    k, f = kit.k, r_(13.0)
    over = OVER + .0095
    ys = np.array([1.022, 1.004, .97, .92, .895, .875, .855, .835, .79, .745, .715, .702])
    p, n = around_(kit, ys, np.full(len(ys), f), over + .0065 * smooth(.98, .75, ys))
    # it goes with the cloth under it, and swings a little more
    W = skirt.weigh(kit, p, np.full(len(ys), f))
    up = np.tile([0, 1.0, 0], (len(ys), 1))
    s = np.cross(up, n)
    half = np.array([.0125] * 10 + [.0105, .001])
    sway = smooth(.99, .70, ys) * .8
    g = np.stack([p - s * half[:, None], p + s * half[:, None]], 1)
    m = face_out(sheet(g.reshape(-1, 3), len(ys), 2, np.repeat(W, 2, 0), 'sash', sway=np.repeat(sway, 2)), np.repeat(n, 2, 0))
    back = m.copy(m.v - np.repeat(n, 2, 0) * .0028)
    back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
    y = np.arange(.970, .72, -.040)
    q, nn = around_(kit, y, np.full(len(y), f), over + .0065 * smooth(.98, .75, y) + .0004)
    parts = [m, back] + plaques(kit, q, nn, np.tile([0, 1.0, 0], (len(y), 1)), skirt.weigh(kit, q, np.full(len(y), f)), sway=smooth(.99, .70, y) * .8)
    # its loop over the belt
    c, n0 = around_(kit, np.array([1.046, 1.018]), np.full(2, f), over + .003)
    parts.append(tube(c, .0135, skirt.weigh(kit, c, np.full(2, f)), 'sash', 4, up=n0, squash=.35))
    return parts


def dagger(kit):
    """A rondel dagger in a black sheath at the right hip, a little behind the side: it rides the skirt's own panel there."""
    if kit.far:
        return []
    k, f = kit.k, r_(-112)
    J, n = (x[0] for x in around_(kit, np.array([.985]), np.array([f]), kit.pick(.041, .041, 0)))
    E = around_(kit, np.array([.750]), np.array([f - .10]), kit.pick(.040, .042, 0))[0][0]
    d = unit(E - J)
    # (one share for all of it: as the cloth behind it goes there)
    W = skirt.ring(kit).weigh(weights(1, {'pelvis': 1}, kit.bones), np.array([.868 * k]), np.array([f]))[0]
    W = np.pad(W, (0, kit.bones - len(W)))
    q = lambda *a: np.array([J + d * x * k for x in a])
    w = lambda c: np.tile(W, (c, 1))
    up = np.tile(n, (12, 1))
    if not kit.near:
        return [tube(q(-.11, .22), np.array([.016, .012]), w(2), 'boot', 3, up=up[:2])]
    parts = [tube(q(.002, .02, .12, .21, .236), np.array([.0165, .0170, .0140, .0095, .004]), w(5), 'boot', 7, squash=.62, up=up[:5]),
             tube(q(-.006, .012), np.array([.0185, .0185]), w(2), 'gilt', 8, squash=.68, up=up[:2]), tube(q(.205, .240), np.array([.0112, .0050]), w(2), 'gilt', 7, squash=.7, up=up[:2]),
             tube(q(-.012, -.018), np.array([.0260, .0260]), w(2), 'steel', 12, up=up[:2]), tube(q(-.018, -.05, -.085, -.112), np.array([.0088, .0115, .0110, .0088]), w(4), 'boot', 7, up=up[:4]),
             tube(q(-.112, -.119), np.array([.0235, .0235]), w(2), 'steel', 12, up=up[:2])]
    # its hanger from the belt
    c, m = (x[0] for x in around_(kit, np.array([1.034]), np.array([f]), .018))
    parts.append(tube(np.array([c, J + d * .012 * k + n * .004]), .0075, np.stack([weights(1, {'pelvis': 1}, kit.bones)[0], W]), 'leather', 4, squash=.3, up=up[:2]))
    return parts


def build(kit):
    parts = [m.named('surcoat') for m in body(kit)] + [m.named('surcoat.skirt') for m in low(kit)]
    for side, t in ((1, 'l'), (-1, 'r')):
        parts += [m.named('surcoat.sleeves') for m in sleeve(kit, side, t)]
    parts += [m.named('belt') for m in belt(kit) + belt_end(kit)] + [m.named('dagger') for m in dagger(kit)]
    return Mesh.join(parts)
