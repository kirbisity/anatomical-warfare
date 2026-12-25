"""The hourglass gauntlets, closed as on a hilt: a narrow wrist, a short bell cuff with a row of brass heads, one plate over the back of the hand to the
knuckles, a boss on each, and small lames down the fingers on a leather glove. All on the forearm, as the rig's hand is.

A lead's own hands are drawn by the game, jointed, in its `hourglass` gauntlet: there these two parts are hidden (they are parts of their own for that), and
the vambrace is slim enough to end inside that gauntlet's cuff."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, weights
from plates import Plate, border
from fittings import heads, rivets
from shapes import ball, outward_at, tube

r_ = np.radians


def build(kit):
    return Mesh.join([Mesh.join(one(kit, side, t)).named(t + 'Hand') for side, t in ((1, 'l'), (-1, 'r'))])


def one(kit, side, t):
    k = kit.k
    F = kit.of(t + 'Forearm')
    M = F.frame
    bone = B[t + 'Forearm']
    c = F.centre(kit.body.lengths['forearmToFist']) / k
    out = -1.0 if side > 0 else 1.0                       # the way out from the body along the bone's own z
    place = lambda x, y, o: apply(M, np.stack(np.broadcast_arrays(np.asarray(c[0] + x), np.asarray(y), np.asarray(c[1] + out * np.asarray(o))), -1).reshape(-1, 3) * k)
    parts = []
    mid = place(0, 0, 0)[0]
    axis = lambda p: (p - mid) - ((p - mid) @ M[:3, 1])[..., None] * M[:3, 1]

    def cuff(a, v):
        """a: degrees round, 0 the thumb's side, 90 the back of the hand; v from the wrist up to its flared mouth."""
        q = r_(a)
        far = .194 - .010 * np.clip(np.sin(q), 0, 1)
        y = .292 + (far - .292) * v
        cc = np.stack([np.interp(y * k, F.ys, F.c[:, i]) for i in (0, 1)], -1) / k
        d = keyed([(0, .0400), (.24, .0375), (.50, .0430), (.78, .0560), (1, .0670)], v, True)
        # (flared less towards the hip)
        b = np.where(np.sin(q) > 0, keyed([(0, .0335), (.24, .0330), (.50, .0410), (.78, .0550), (1, .0655)], v, True), keyed([(0, .0320), (.24, .0328), (.50, .0360), (.78, .0420), (1, .0470)], v, True))
        r = ((np.abs(np.cos(q)) / d) ** 2.1 + (np.abs(np.sin(q)) / b) ** 2.1) ** (-1 / 2.1)
        return apply(M, (np.stack([cc[..., 0] + r * np.cos(q), y, cc[..., 1] + out * r * np.sin(q)], -1) * k).reshape(-1, 3)).reshape(np.shape(q) + (3,))
    a = kit.pick(np.arange(-90, 270, 18.0), np.arange(-90, 270, 72.0), np.arange(-90, 270, 120.0))
    P = Plate(kit, cuff, a[None], np.array(kit.pick(np.linspace(0, 1, 7), [.35, 1], [.35, 1]))[:, None], axis, bone, inner=3 if kit.near else False, wrap=True, step=(.6, 4e-3), rims=None, bare=('top', 'foot'))
    parts += P.parts if not kit.far else []
    if kit.near:
        w = np.tile(P.W[0], (P.cols, 1))
        parts.append(border(tube(P.p[-1], .0022, w, 'steel', 4, True, up=P.n[-1])))
        P2 = P.p[-2] * .70 + P.p[-1] * .30
        parts.append(heads(P2[1::2], P.n[-1][1::2], .0034, w[1::2], 'gilt', 6, .8))
    # the hand's back from the wrist over the knuckles and round the bent fingers: a line in the plane of hand and palm (y down the arm, o out)
    line = np.array([(.262, .031), (.285, .036), (.305, .040), (.326, .041), (.345, .039), (.362, .031), (.374, .016), (.376, -.004), (.368, -.022), (.352, -.033), (.334, -.036)])
    long = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    long /= long[-1]
    half = [(0, .035), (.2, .042), (.45, .044), (.7, .042), (1, .038)]

    def back(u, v, over=0.0):
        v = np.clip(v, .001, .999)
        y, o = np.interp(v, long, line[:, 0]), np.interp(v, long, line[:, 1])
        e = 1e-3
        dy, do = np.interp(v + e, long, line[:, 0]) - np.interp(v - e, long, line[:, 0]), np.interp(v + e, long, line[:, 1]) - np.interp(v - e, long, line[:, 1])
        s = np.hypot(do, dy)
        ny, no = -do / s, dy / s
        x = np.sin(u * 1.45) / np.sin(1.45) * keyed(half, v, True)
        drop = (1 - np.cos(u * 1.45)) * .026 * (1 - smooth(.42, .6, v) * .75)
        return place(x, y + ny * (over - drop), o + no * (over - drop)).reshape(np.shape(u) + (3,))
    if not kit.near:                  # a closed mitt
        n, m = kit.pick(None, (3, 6), (2, 4))
        w = np.zeros(kit.bones)
        w[bone] = 1
        q = ball((0, 0, 0), 1.0, w, 'steel', m, n)
        q.v = apply(M, np.stack([c[0] + q.v[:, 0] * .046, kit.pick(0, .318, .296) + q.v[:, 1] * kit.pick(0, .062, .086), c[1] + out * (.002 + q.v[:, 2] * .040)], 1) * k)
        return parts + [outward_at(q, q.v.mean(0))]
    middle = place(0, .325, 0)[0]
    # four fingers: grooves between them from the knuckles on, and a boss on each knuckle
    groove = lambda u: np.abs(np.sin((u + 1) * 2 * np.pi))
    plates = [(0, .43, .0052, 7, 13), (.40, .51, .0062, 3, 17), (.49, .61, .0050, 3, 17), (.59, .71, .0044, 3, 17), (.69, .81, .0038, 3, 17), (.79, .99, .0032, 3, 17)]
    for i, (v0, v1, over, rows, cols) in enumerate(plates):
        def f(u, v, a=v0, b=v1, o=over, i=i):
            w = a + (b - a) * v
            return back(u, w, o - (.0030 * (1 - groove(u) ** .5) if i else .0014 * (1 - groove(u)) * smooth(.30, .43, w)))
        P = Plate(kit, f, np.linspace(-1, 1, cols)[None], np.linspace(0, 1, rows)[:, None], lambda p: p - middle, bone, step=(.01, .02), rims={'foot': ('roll', .0010)}, bare=('top',))
        parts += P.parts
    u = np.array([-.75, -.25, .25, .75])
    p = back(u, np.full(4, .45), .0070)
    parts.append(heads(p, p - middle, .0056, weights(4, {bone: 1}, kit.bones), 'steel', 8, .8, rings=2))
    # the thumb, along the hilt's near side, over the first finger's
    th = np.array([(.036, .290, .008), (.044, .308, -.006), (.041, .328, -.022), (.030, .344, -.032)])
    p = np.concatenate([place(*q) for q in th])
    parts.append(tube(p, np.array([.0125, .0140, .0125, .0095]) * k, weights(4, {bone: 1}, kit.bones), 'leather', 5, up=np.tile(M[:3, 0], (4, 1))))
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
