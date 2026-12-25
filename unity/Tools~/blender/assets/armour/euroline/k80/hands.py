"""The gauntlets, closed as on a hilt: a long cuff drawn to a point over the outside of the forearm, lames over the back of the hand, a gilt row of knuckles,
two plates over the bent fingers and one down the thumb, on a leather glove. All on the forearm, as the rig's hand is.

A lead's own hands are drawn by the game, jointed, in its Gothic gauntlet, and turn with what they hold: there these two parts are to be hidden
(they are parts of their own for that), and the vambrace is slim enough to end inside that gauntlet's cuff."""
import numpy as np
from .arms import turned
from core import B, Mesh, apply, keyed, smooth, unit, weights
from plates import Plate, border, flutes, rope
from shapes import ball, outward_at, tube

r_ = np.radians


def build(kit):
    return Mesh.join([Mesh.join(one(kit, side, t)).named(t + 'Hand') for side, t in ((1, 'l'), (-1, 'r'))])


def one(kit, side, t):
    k = kit.k
    F = kit.of(t + 'Forearm')
    M = F.frame
    bone = B[t + 'Forearm']
    fist = kit.body.lengths['forearmToFist'] / k
    c = F.centre(fist * k) / k
    out = -1.0 if side > 0 else 1.0                       # the way out from the body along the bone's own z
    place = lambda x, y, o: apply(M, np.stack(np.broadcast_arrays(np.asarray(c[0] + x), np.asarray(y), np.asarray(c[1] + out * np.asarray(o))), -1).reshape(-1, 3) * k)
    parts = []
    axis = lambda p: (p - place(0, 0, 0)[0]) - ((p - place(0, 0, 0)[0]) @ M[:3, 1])[..., None] * M[:3, 1]

    def cuff(a, v):
        """a: degrees round, 0 the thumb's side, 90 the back of the hand; v from the wrist up to its flared, pointed mouth."""
        q = r_(a)
        far = .176 - .052 * np.clip(np.sin(q), 0, 1) ** 1.6 + .008 * np.clip(-np.sin(q), 0, 1)
        y = .272 + (far - .272) * v
        cc = np.stack([np.interp(y * k, F.ys, F.c[:, i]) for i in (0, 1)], -1) / k
        d, b = keyed([(0, .036), (.25, .038), (.6, .048), (1, .057)], v, True), np.where(np.sin(q) > 0, keyed([(0, .031), (.25, .034), (.6, .047), (1, .058)], v, True), keyed([(0, .031), (.25, .033), (.6, .039), (1, .040)], v, True))
        r = ((np.abs(np.cos(q)) / d) ** 2.1 + (np.abs(np.sin(q)) / b) ** 2.1) ** (-1 / 2.1)
        return apply(M, (np.stack([cc[..., 0] + r * np.cos(q), y, cc[..., 1] + out * r * np.sin(q)], -1) * k).reshape(-1, 3)).reshape(np.shape(q) + (3,))
    a = kit.pick(np.concatenate([np.arange(-78.75, 205, 11.25), [225, 247]]), np.arange(-90, 270, 72.0), np.arange(-90, 270, 120.0))
    fl = (lambda a, v: flutes(a / 22.5, .0036, .9) * smooth(.25, .6, v) * (1 - smooth(.86, .97, v))) if kit.near else None
    mid = lambda p: axis(p)
    P = Plate(kit, cuff, a[None], np.array(kit.pick(np.linspace(0, 1, 7), [0, .5, .87, 1], [0, 1]))[:, None], mid, bone, inner=2, relief=fl, wrap=True, band={'foot': 1}, step=(.6, 4e-3))
    parts += P.parts
    if kit.near:
        p, nn, W, _ = P.edge('foot')
        q = lambda x: np.concatenate([x, x[:1]])
        parts.append(border(rope(q(p), q(nn), .0034, q(W))))
        parts.append(tube(P.p[1] + P.n[1] * .001, .0022, W, 'steel', 4, True, up=P.n[1]))
    # the hand's back from the wrist over the knuckles and round the bent fingers: a line in the plane of hand and palm (y down the arm, o out)
    line = np.array([(.262, .030), (.285, .034), (.305, .037), (.326, .039), (.345, .038), (.362, .031), (.374, .016), (.376, -.004), (.368, -.022), (.352, -.033), (.334, -.036)])
    long = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    long /= long[-1]
    half = [(0, .034), (.2, .040), (.45, .044), (.7, .042), (1, .038)]

    def back(u, v, over=0.0):
        v = np.clip(v, .001, .999)
        y, o = np.interp(v, long, line[:, 0]), np.interp(v, long, line[:, 1])
        e = 1e-3
        dy, do = np.interp(v + e, long, line[:, 0]) - np.interp(v - e, long, line[:, 0]), np.interp(v + e, long, line[:, 1]) - np.interp(v - e, long, line[:, 1])
        ny, no = -do, dy
        s = np.hypot(ny, no)
        ny, no = ny / s, no / s
        x = np.sin(u * 1.45) / np.sin(1.45) * keyed(half, v, True)
        drop = (1 - np.cos(u * 1.45)) * .026 * (1 - smooth(.42, .6, v) * .75)
        return place(x, y + ny * (over - drop), o + no * (over - drop)).reshape(np.shape(u) + (3,))
    middle = place(0, .325, 0)[0]
    out_ = lambda p: p - middle
    cols = np.linspace(-1, 1, kit.pick(8, 4, 3))
    if not kit.near:                  # a closed mitt
        n, m = kit.pick(None, (4, 6), (3, 4))
        w = np.zeros(kit.bones)
        w[bone] = 1
        q = ball((0, 0, 0), 1.0, w, 'steel', m, n)
        q.v = apply(M, np.stack([c[0] + q.v[:, 0] * .046, .318 + q.v[:, 1] * .062, c[1] + out * (.002 + q.v[:, 2] * .040)], 1) * k)
        return parts + [outward_at(q, q.v.mean(0))]
    bumps = lambda u, v: .0042 * np.clip(np.cos(u * 1.18 * 4 * np.pi / 2 * 1.0 + np.pi), 0, 1) * np.exp(-((v - .455) / .035) ** 2)
    plates = [(0, .15, .0040, 'steel'), (.12, .25, .0050, 'steel'), (.22, .35, .0060, 'steel'), (.32, .55, .0072, 'steel'), (.52, .74, .0048, 'steel'), (.71, .99, .0036, 'steel')]
    for i, (v0, v1, over, zone) in enumerate(plates):
        c_ = np.linspace(-1, 1, 17) if i == 3 else cols
        P = Plate(kit, lambda u, v, a=v0, b=v1, o=over: back(u, a + (b - a) * v, o), c_[None], np.linspace(0, 1, 6 if i == 3 else 3 if i < 3 else 4)[:, None], out_, bone, step=(.01, .02),
                  relief=(lambda u, v, a=v0, b=v1: bumps(u, a + (b - a) * v)) if i == 3 else None, rims={'foot': ('roll', .0014), 'left': ('roll', .0012), 'right': ('roll', .0012)}, band={'foot': 1} if i == 3 else None, bare=('top',))
        parts += P.parts
        if i in (0, 1, 2):
            P.rivets([(1.5, .7), (1.5, 6.3)], .0022)
    # the thumb, along the hilt's near side, over the first finger's
    th = np.array([(.036, .290, .008), (.044, .308, -.006), (.041, .328, -.022), (.030, .344, -.032)])
    p = np.concatenate([place(*q) for q in th])
    parts.append(tube(p, np.array([.0125, .0140, .0125, .0095]) * k, weights(4, {bone: 1}, kit.bones), 'leather', 4, up=np.tile(M[:3, 0], (4, 1))))
    for j in range(3):
        q = np.array([p[j] * .95 + p[j + 1] * .05, p[j] * .45 + p[j + 1] * .55, p[j] * -.12 + p[j + 1] * 1.12])
        parts.append(tube(q, np.array([.0150, .0158, .0140]) * k * [1, .97, .82][j], weights(3, {bone: 1}, kit.bones), 'steel', 6, up=np.tile(M[:3, 0], (3, 1))))
    # the glove within, and the hollow the hilt runs through stays dark
    w = np.zeros(kit.bones)
    w[bone] = 1
    b = ball((0, 0, 0), 1.0, w, 'leather', 7, 5)
    b.v = apply(M, (np.stack([c[0] + b.v[:, 0] * .034, .318 + b.v[:, 1] * .042, c[1] + out * (.004 + b.v[:, 2] * .027)], 1)) * k)
    parts.append(outward_at(b, b.v.mean(0)))
    return parts
