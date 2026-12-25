"""The robe's sleeves, the black wrist cloths or the leather forearm guards over them, the leg cloths and the cloth shoes."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, unit, weights
from shapes import Limb, face_out, sheet, tube
from sleeves import weigh

OUT = .004


def sleeve_r(kit, t, y, az):
    """The robe's sleeve: full from the elbow to where the wrist cloth gathers it."""
    U, F, k = kit.of(t + 'UpperArm'), kit.of(t + 'Forearm'), kit.k
    at = np.full(len(az), y)
    out = 1 if t == 'l' else -1
    e = y - U.length
    full = .013 * smooth(.06, .20, y / k) * smooth(.108, .060, e / k) - .024 * smooth(.075, .025, y / k) - .013 * smooth(.10, .04, y / k) * np.clip(-np.sin(az) * out, 0, 1)
    fold = (.0034 * np.sin(y * 62 + 2.2 * np.sin(az)) + .0020 * np.sin(y * 105 + az * 2)) * smooth(.10, .20, y) * smooth(.112, .075, e / k) if kit.near else 0
    # (one line through the elbow: the two bones' outlines run into each other over a hand's breadth)
    near = float(np.exp(-(e / (.045 * k)) ** 2)) * .5
    if y < U.length:
        r = U.radius(at, az, wide=.01) * (1 - near) + np.mean(F.radius(np.full(len(az), .02), az, wide=.02)) * near + .020 * k * smooth(.06, -.03, y / k) * np.clip(np.sin(az) * out, 0, 1)
        return U, at, r + OUT + full + fold
    return F, at - U.length, F.radius(at - U.length, az, wide=.01) * (1 - near) + np.mean(U.radius(np.full(len(az), U.length - .02), az, wide=.02)) * near + OUT + full + fold


def weigh_sleeve(kit, t, y, n):
    """The shoulder's turn as sleeves.py shares it, the under side later: it is sewn into the coat, and goes with the arm only from a hand's breadth further down (else a reaching arm carries it
    up through the breast). The coat's sleeve and the robe's in it alike."""
    if kit.far:
        return weigh(kit, t, y, n)
    az = np.arange(n) * 2 * np.pi / n
    under = smooth(-.25, .8, np.sin(az) * (1 if t == 'l' else -1))
    return weigh(kit, t, (y[:, None] - .085 * kit.k * under[None] * smooth(.17 * kit.k, .10 * kit.k, y)[:, None]).ravel(), 1)


def arm(kit, t):
    k, U = kit.k, kit.of(t + 'UpperArm')
    cols = kit.pick(20, 6, 4)
    az = np.arange(cols) * 2 * np.pi / cols
    if kit.near:               # (close where it folds, wide under the coat's sleeve and the wrist cloth)
        along = np.concatenate([[-.045 * k, .02 * k, .07 * k, .11 * k], np.linspace(.145 * k, U.length - .008, 9), U.length + np.linspace(.008, .125 * k, 9), U.length + np.array([.17, .215, .262]) * k])
    else:
        along = np.concatenate([np.linspace(-.045 * k, U.length - .012, kit.pick(0, 3, 2)), U.length + np.linspace(.012, .262 * k, kit.pick(0, 3, 2))])
    g = np.array([L.world(at, az, r) for L, at, r in (sleeve_r(kit, t, y, az) for y in along)])
    way = unit(g - g.mean(1, keepdims=True)).reshape(-1, 3)
    parts = [face_out(sheet(g, len(along), cols, weigh_sleeve(kit, t, along, cols), 'sleeve', wrap=True), way)]
    if kit.near:
        parts.append(tube(g[-1], .0030, weights(cols, {t + 'Forearm': 1}, kit.bones), 'sleeve', 5, True, up=way[-cols:]))
    return parts


def cuff(kit, t, zone, y0, y1):
    """Over the sleeve from the middle of the forearm to the wrist: cloth wound round (black), or a leather guard laced along the inside."""
    k, U = kit.k, kit.of(t + 'UpperArm')
    cols = kit.pick(16, 6, 4)
    az = np.arange(cols) * 2 * np.pi / cols
    wound = zone == 'black'
    if kit.near and wound:
        y = np.sort(np.concatenate([np.linspace(y0, y1, 8), np.linspace(y0, y1, 8)[1:-1] + .002]))
    else:
        y = np.linspace(y0, y1, kit.pick(7, 2, 2))
    g = []
    for i, v in enumerate(y):
        L, at, r = sleeve_r(kit, t, U.length + v * k, az)
        r = L.radius(at, az, wide=.012) + OUT + kit.pick(.0052, .008, .010) + (.001 + .008 * smooth(y1, y0, v) ** 1.5 if not wound else 0)
        if kit.near and wound:                 # (each turn lies over the last)
            r = r + .0022 * (i % 2) + .0012 * np.sin(az + i)
        g.append(L.world(at, az, r))
    g = np.array(g)
    way = unit(g - g.mean(1, keepdims=True))
    one = lambda n: weights(n, {t + 'Forearm': 1}, kit.bones)
    parts = [face_out(sheet(g, len(y), cols, one(len(y) * cols), zone, wrap=True), way.reshape(-1, 3))]
    if not kit.near:
        return parts
    for e, j in ((0, 1), (-1, -2)):
        parts.append(tube(g[e] - way[e] * .0015, .0030, one(cols), zone, 5, True, up=way[e]))
    # in at its upper mouth
    i = face_out(sheet(np.stack([g[0] - way[0] * .002, g[0] - way[0] * .012 + (g[1] - g[0]) * .4]), 2, cols, one(2 * cols), zone, wrap=True), np.tile(-way[0], (2, 1)))
    i.side[:] = 1
    parts.append(i)
    if not wound:                              # its lacing, on the inside of the arm
        out = 1 if t == 'l' else -1
        c = int(np.argmax(np.sin(az) * out))
        n = 7
        s = np.linspace(0, len(y) - 1, n)
        q = np.array([(g[int(v)] * (1 - v % 1) + g[min(int(v) + 1, len(y) - 1)] * (v % 1)) for v in s])
        w = np.array([way[int(v)] for v in s])
        for z in (1, -1):
            j = [(c + (z if i % 2 else -z)) % cols for i in range(n)]
            p = np.array([q[i, j[i]] * .5 + q[i, c] * .5 + w[i, c] * .003 for i in range(n)])
            parts.append(tube(p, .0014, one(n), 'black', 3, up=w[:, c]))
    return parts


# ---- the legs

LEG = .052                       # the leg cloth's top, below the knee
ANKLE = .400


def bare(kit, t):
    key = t + 'Shin bare'
    if key not in kit.limb:
        kit.limb[key] = Limb(kit.body, t + 'Shin', under=('skin',))
    return kit.limb[key]


def leg(kit, t):
    """The leg cloth: wound up from the ankle, turn over turn, tied under the knee."""
    k, S = kit.k, bare(kit, t)
    cols = kit.pick(16, 6, 4)
    az = np.arange(cols) * 2 * np.pi / cols
    turns = 8
    if kit.near:
        y = np.linspace(LEG, ANKLE, turns + 1)
        y = np.sort(np.concatenate([y, y[1:-1] - .0025]))
    else:
        y = np.linspace(LEG, ANKLE + .008, kit.pick(0, 3, 2))
    g, W = [], []
    for i, v in enumerate(y):
        lean = .016 * np.sin(az + (.4 if t == 'l' else 2.6)) * smooth(LEG, LEG + .04, v) * smooth(ANKLE, ANKLE - .04, v) if kit.near else 0      # (each turn climbs)
        at = (v + lean) * k + 0 * az
        r = S.radius(at, az, wide=.012)
        r = r * .6 + r.mean() * .4 + kit.pick(.0095, .014, .016) - .003 * smooth(.30, .40, v)
        if kit.near:
            r = r + (.0036 if i % 2 else 0) + .0014 * np.sin(2 * az + i * 1.7)
        g.append(S.world(at, az, r))
        w = smooth(S.length - .075, S.length, v * k) * .35
        W.append(weights(cols, {t + 'Shin': 1 - w, t + 'Foot': w}, kit.bones))
    g = np.array(g)
    way = unit(g - g.mean(1, keepdims=True))
    parts = [face_out(sheet(g, len(y), cols, np.concatenate(W), 'wrap', wrap=True), way.reshape(-1, 3))]
    if kit.near:
        parts.append(tube(g[0] - way[0] * .001, .0036, W[0], 'wrap', 5, True, up=way[0]))
        i = face_out(sheet(np.stack([g[0] - way[0] * .001, g[0] - way[0] * .010 + (g[1] - g[0]) * .3]), 2, cols, np.concatenate([W[0], W[0]]), 'wrap', wrap=True), np.tile(-way[0], (2, 1)))
        i.side[:] = 1
        parts.append(i)
        q = g[1] + way[1] * .0025
        parts.append(tube(q, .0028, W[1], 'black', 4, True, up=way[1]))
    return parts


def shoe(kit, side, t):
    """A black cloth shoe, low and round, on a thin pale sole. In the foot bone's frame: x up, y to the toe, z across."""
    k = kit.k
    frame = kit.body.bind[B[t + 'Foot']]
    cols = kit.pick(14, 6, 4)
    sole, thick = -kit.body.lengths['ankle'], .009 * k
    long, heel = .262 * k, -.066 * k
    n = kit.pick(12, 5, 4)
    u = np.concatenate([[0, .008, .03, .07], np.linspace(.16, .9, n - 6), [.96, .99, 1.0]]) if kit.near else np.array([0, .12, .42, .78, 1.0])[:n + 1] if kit.crowd else np.array([0, .3, .75, 1.0])
    y = heel + long * u
    lift = .008 * k * smooth(.75, 1.02, u) ** 1.6
    half = keyed([(0, .0004), (.008, .014), (.03, .025), (.07, .032), (.2, .036), (.42, .037), (.68, .048), (.84, .043), (.96, .025), (1, .0004)], u, True) * k
    top = keyed([(0, .062), (.05, .092), (.16, .112), (.30, .108), (.45, .080), (.62, .062), (.80, .048), (.94, .032), (1, .014)], u, True) * k
    if not kit.near:                  # (a blunt toe and heel: drawn to a point they were daggers)
        half, top = np.maximum(half, .021 * k), np.maximum(top, .026 * k)
    bend = -.010 * k * side * smooth(.3, 1, u)
    a = np.arange(cols) * 2 * np.pi / cols
    ca, sa = np.cos(a), np.sin(a)
    G, W = [], []
    for i in range(len(u)):
        x = sole + lift[i] + thick + (top[i] - thick) * (.5 + .5 * np.sign(ca) * np.abs(ca) ** np.where(ca > 0, 1.0, .35))
        w = half[i] * np.sign(sa) * np.abs(sa) ** .75 * (1 - .35 * np.clip(ca, 0, 1))
        G.append(np.stack([x, np.full(cols, y[i]), bend[i] + w], 1))
        up = smooth(.03, .085, x - sole - .012) * .75 * (u[i] < .5)
        W.append(weights(cols, {t + 'Shin': up, t + 'Foot': 1 - up}, kit.bones))
    G = np.array(G)
    way = (G - G.mean(1, keepdims=True)).reshape(-1, 3) @ frame[:3, :3].T
    parts = [face_out(sheet(apply(frame, G.reshape(-1, 3)), len(u), cols, np.concatenate(W), 'black', wrap=True), way)]
    if not kit.near:
        return parts
    m = 12
    q = np.linspace(0, 1, m)
    hw, lf, be = np.interp(q, u, half) + .0030 * k, np.interp(q, u, lift), np.interp(q, u, bend)
    yy = heel - .003 * k + (long + .007 * k) * q
    both = lambda x: np.concatenate([x, x[::-1]])
    edge = np.concatenate([be + hw, (be - hw)[::-1]])
    loop = lambda x, z: np.stack([sole + both(lf) + x, both(yy), z], 1)
    H = np.stack([loop(thick + .002, edge), loop(0.0, edge), loop(0.0, both(be))])
    way = (H - (H[2] + [thick / 2, 0, 0])).reshape(-1, 3) * [.3, .2, 1]
    s = face_out(sheet(apply(frame, H.reshape(-1, 3)), 3, 2 * m, weights(6 * m, {t + 'Foot': 1}, kit.bones), 'felt', wrap=True), way @ frame[:3, :3].T)
    s.zone[-4 * m:] = 'black'
    return parts + [s]
