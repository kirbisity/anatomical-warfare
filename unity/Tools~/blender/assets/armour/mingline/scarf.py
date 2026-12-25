"""The cream neck cloth: a rolled cowl round the collar, knotted at the throat with two loose ends, its corner folded down between the shoulders."""
import numpy as np
import hang
from bodyline import s_at, surface
from coat import neckline
from core import B, Mesh, smooth, unit, weights
from hang import Capsule
from shapes import ball, face_out, sheet


def crumple(q, a):
    """Folds of a rag tied round a neck (m): sharp ridges running round and slanting to the knot, soft between, no two alike. q: 0 inside the collar to 1 its loose edge."""
    c = np.cos(a)
    ridge = lambda t, p: (1 - np.abs(np.sin(t))) ** p
    f = .0075 * ridge(q * 7.5 + 1.5 * c + .7 * np.sin(2 * a + .6), 2.2) + .0050 * ridge(q * 13 - 2.4 * c + 1.1 * np.sin(3 * a + 2), 2.6) + .0032 * ridge(q * 5 + 4.2 * a + np.sin(q * 6), 3)
    return (f - .0045) * np.sin(np.pi * np.clip(q * 1.12, 0, 1)) ** .7


def cowl(kit):
    k = kit.k
    cols = kit.pick(72, 12, 6)
    a = np.arange(cols) * 2 * np.pi / cols
    neck = kit.body.bind[B['neck']][:3, 3]
    s0 = neckline(kit, a)
    base = surface(kit, s0, a, 0)
    out = unit((base - neck) * [1, 0, 1])
    up = np.array([0, 1.0, 0])
    c = np.cos(a)
    # how high it stands: under the ears and behind; lower at the throat
    tall = (.050 - .010 * smooth(.2, 1, c) + .022 * smooth(-.2, -1, c)) * k
    # (s down the coat from the collar, height over the collar, how far out): from inside the collar up over the roll and down on to the shoulders
    if kit.near:
        lay = [(0, .20, -.024), (0, .75, -.022), (0, 1.0, -.012), (0, .97, -.003), (0, .84, .006), (0, .68, .012), (0, .50, .016), (0, .32, .019), (.012, None, .021), (.028, None, .020), (.045, None, .017), (.063, None, .014), (.080, None, .011), (.095, None, .009)]
    else:
        lay = [(0, .85, -.018), (0, .95, .002), (.045, None, .020), (.085, None, .012)] if kit.crowd else [(0, .9, -.01), (.07, None, .024)]
    G = []
    for i, (d, h, o) in enumerate(lay):
        q = i / (len(lay) - 1)
        # folds run round and slant down to the knot
        fold = crumple(q, a) if kit.near else 0
        if h is not None:
            G.append(base + up * (tall * h)[:, None] + out * (o * k + fold)[:, None] if kit.near else base + up * (tall * h)[:, None] + out * o * k)
        else:
            wide = 1 + (.40 * smooth(-.3, -1, c) - .15 * smooth(.5, 1, c) - .38 * np.exp(-(c / .42) ** 2)) + (.10 * np.sin(5 * a + 1) if kit.near else 0)
            G.append(surface(kit, s0 - d * wide, a, o + fold))
    G = np.array(G)
    turn = np.concatenate([[0, .35, .32, .28, .22, .15, .10, .05], np.zeros(len(lay))])[:len(lay)] if kit.near else np.array([.3, .3, 0, 0])[:len(lay)]
    turn[0] = turn[1]
    W = np.concatenate([weights(cols, {'chest': 1 - t, 'neck': t}, kit.bones) for t in turn])
    mid = G[:len(lay)].mean(0) if not kit.near else G[1:9].mean(0) - out * .012
    way = (G - mid[None]).reshape(-1, 3)
    if kit.near:
        way[:cols] = -out
    else:
        way = np.concatenate([out * (1 if i else -1) * (1 if i else 1) + up * .4 for i in range(len(lay))])
        way[:cols] = way[cols:2 * cols]
    m = face_out(sheet(G, len(lay), cols, W, 'sash', wrap=True), way)
    parts = [m]
    if kit.near:                       # its loose edge has a thickness
        e = np.stack([G[-1], surface(kit, s0 - .088, a, .003)])
        w = face_out(sheet(e, 2, cols, np.concatenate([W[-cols:]] * 2), 'sash', wrap=True), np.concatenate([out - up] * 2))
        w.side[:] = 1
        parts.append(w)
    return parts


def corner(kit):
    """Behind: the cloth's corner, folded down flat on the back; it swings out when he bends."""
    k = kit.k
    top, tip = 1.375, 1.292
    rows, cols = kit.pick((10, 21), (2, 4), None)
    t = np.linspace(0, 1, rows)[:, None]
    u = np.linspace(-1, 1, cols)[None]
    half = np.radians(46) * (1 - t) ** .75 + np.radians(4)
    A = np.pi + u * half + np.radians(9) * t
    y = (top - (top - tip) * t) * k + .012 * k * np.abs(u) * (1 - t)
    T = kit.trunk
    S = s_at(kit, y, A)
    fold = .0065 * (1 - np.abs(np.sin(u * 4.2 + 1.2 * t + .4))) ** 1.8 + .0035 * np.sin(u * 9 + 5 * t) * t if kit.near else 0
    p = surface(kit, S, A, .0125 + .004 * t + fold)
    n = T.normal(S, A)
    J = surface(kit, s_at(kit, np.array([top, tip]) * k, np.full(2, np.pi)), np.full(2, np.pi), .008)
    W = weights(rows * cols, {'chest': 1}, kit.bones)
    if kit.near:
        neck = kit.body.bind[B['neck']][:3, 3]
        d = unit(J[1] - J[0])
        back = Capsule('chest', J[0] + d * .01 - [-.10, 0, 0], J[1] + d * .05 - [-.10, 0, 0], .085, .085)
        c = hang.chain(kit, 'scarf.corner', 'chest', J, axis=unit(np.cross(d, [-1.0, 0, 0])), limits=(38,), stops=[[back]], halves=(.05,), hang=.8)
        W = hang.share_out(c, W, ((top * k - p[..., 1])).ravel() - .008, .014)
    sw = np.repeat(np.linspace(0, .8, rows), cols)
    m = sheet(p, rows, cols, W, 'sash', kit.pick(.003, 0, 0), n.reshape(-1, 3), sway=sw)
    return [m if kit.near else face_out(m, n.reshape(-1, 3))]


def ends(kit):
    """Before: the knot, and its two ends, each a strip on a hinge of its own."""
    k = kit.k
    y0 = 1.352 * k
    c = surface(kit, s_at(kit, y0, 0.0), 0.0, .020)
    chest = weights(1, {'chest': 1}, kit.bones)[0]
    parts = []
    if kit.near:
        parts.append(ball(c, .017 * k, chest, 'sash', 9, 6, (.75, .95, 1.1)))
        parts.append(ball(c + [.004, .004, .012], .012 * k, chest, 'sash', 7, 5, (.8, 1.2, .8)))
    for side, long, lean in ((1, .215, .13), (-1, .165, .22)):
        rows, cols = kit.pick((13, 7), (3, 2), None)
        t = np.linspace(0, 1, rows)
        y = y0 - long * k * t
        a = side * (.05 + lean * smooth(0, .8, t))
        half = (.008 + .027 * smooth(0, .55, t) - .025 * smooth(.70, 1, t)) * k
        on = lambda q, w: surface(kit, s_at(kit, y0 - long * k * q, a * 0 + side * .1), side * .1, w)
        mid = surface(kit, s_at(kit, y, a), a, .0165 + .002 * np.sin(t * 6))
        n = kit.trunk.normal(s_at(kit, y, a), a)
        si = unit(np.cross([0, 1.0, 0], n))
        u = np.linspace(-1, 1, cols)
        fold = (.0085 * (1 - np.abs(np.sin(u[None] * 2.0 + 2.2 * t[:, None] + side))) ** 1.6 - .003 + .003 * np.sin(u[None] * 5 + 9 * t[:, None])) * smooth(0, .25, t)[:, None] if kit.near else np.zeros((rows, cols))
        slant = side * .020 * smooth(.7, 1, t)[:, None] * u[None] * k            # (cut across at the end)
        p = mid[:, None] + si[:, None] * (half[:, None] * u[None])[..., None] + n[:, None] * fold[..., None]
        p[..., 1] += slant
        W = weights(rows * cols, {'chest': 1}, kit.bones)
        if kit.near:
            J = np.stack([mid[1], mid[-1]]) - n[0] * .006
            d = unit(J[1] - J[0])
            stop = Capsule('chest', J[0] + d * .02 - n[0] * .115, J[1] + d * .04 - n[0] * .115, .105, .105)
            h = hang.chain(kit, 'scarf.%sEnd' % ('l' if side > 0 else 'r'), 'chest', J, axis=unit(np.cross(d, n[0])), limits=(48,), stops=[[stop]], halves=(.03,), hang=.9)
            W = hang.share_out(h, W, np.repeat(t * long * k, cols) - .020 * k, .014)
        sw = np.repeat(t, cols)
        nn = np.repeat(n, cols, 0)
        m = face_out(sheet(p, rows, cols, W, 'sash', sway=sw), nn)
        parts.append(m)
        if kit.near:
            b = m.copy(m.v - nn * .0018)
            b.f, b.side = m.f[:, ::-1], np.ones(len(m.f), int)
            parts.append(b)
    return parts


def laid_over(kit, m, under, clear=.0055, reach=.045):
    """The cowl's skirt laid on what it lies on, coat and sleeve heads: out to `clear` over them, and carried by them (a raised shoulder takes it along; else the coat comes through)."""
    k, T = kit.k, kit.trunk
    own = m.W[:, B['chest']] > .97
    i = np.nonzero(own)[0]
    p = m.v[i]
    a = np.arctan2(p[:, 2], p[:, 0] - T.x0)
    n = T.normal(s_at(kit, p[:, 1], a), a)
    tri = np.concatenate([u.v[u.f] for u in under])
    wide = m.W.shape[1]
    W = np.concatenate([np.pad(u.W, ((0, 0), (0, max(0, wide - u.W.shape[1]))))[:, :wide][u.f] for u in under])
    near = (tri[:, :, 1].max(1) > p[:, 1].min() - .05 * k)
    tri, W = tri[near], W[near]
    e1, e2 = tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]
    up, w = np.zeros(len(i)), m.W[i].copy()
    for j, (o, d) in enumerate(zip(p - n * reach, n)):
        h = np.cross(d, e2)
        det = (e1 * h).sum(1)
        det = np.where(np.abs(det) < 1e-12, 1e-12, det)
        s = o - tri[:, 0]
        u = (s * h).sum(1) / det
        q = np.cross(s, e1)
        v, t = (q @ d) / det, (e2 * q).sum(1) / det
        hit = np.nonzero((u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0) & (t < 2 * reach))[0]
        if len(hit):
            b = hit[np.argmax(t[hit])]
            up[j] = max(0, t[b] - reach + clear)
            w[j] = np.array([1 - u[b] - v[b], u[b], v[b]]) @ W[b]
    # (softened over its neighbours: a rise in one place lifts the cloth about it, and no two places go with quite different bones)
    from drape import four
    d2 = ((p[:, None] - p[None]) ** 2).sum(-1)
    g = np.exp(-d2 / (2 * (.014 * k) ** 2))
    m.v[i] += n * np.maximum(up, (g @ up) / g.sum(1))[:, None]
    g = np.exp(-d2 / (2 * (.022 * k) ** 2))
    share = smooth(.02 * k, .06 * k, m.v[m.W[:, B['neck']] > .02][:, 1].min() + .02 * k - p[:, 1])[:, None]
    m.W[i] = four(m.W[i] * (1 - share) + (g @ w) / g.sum(1)[:, None] * share)
    return m
