"""The boots (靴): black leather to the calf over the trousers, a high instep, the white felt sole turned up at the toe."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, unit, weights
from shapes import Limb, face_out, sheet, tube

TOP = .125                       # its top, down the shin from the knee


def build(kit):
    return Mesh.join([Mesh.join(shaft(kit, t) + foot(kit, side, t)).named(t + 'Boot') for side, t in ((1, 'l'), (-1, 'r'))])


def calf(kit, t):
    """The bare shin: the trousers end inside the boot's top (what is under it is not drawn)."""
    key = t + 'Shin bare'
    if key not in kit.limb:
        kit.limb[key] = Limb(kit.body, t + 'Shin', under=('skin',))
    return kit.limb[key]


def shaft(kit, t):
    """The calf's outline eased (leather does not follow the muscle), narrowing to the ankle."""
    k, S = kit.k, calf(kit, t)
    cols = kit.pick(14, 6, 4)
    az = np.arange(cols) * 2 * np.pi / cols
    g, W = [], []
    for y in np.linspace(TOP * k, S.length - .004, kit.pick(11, 3, 2)):
        at = np.full(cols, y)
        r = S.radius(at, az, wide=.02)
        slack = .016 - .006 * smooth(TOP * k, .33 * k, y) - .007 * smooth(.35 * k, .42 * k, y)      # (close at the ankle, into the foot)
        r = np.maximum(r * .55 + r.mean() * .45, S.radius(at, az)) + slack
        if kit.near:
            r = r + .0025 * np.sin(y * 95 + az * 2) * smooth(.24, .34, y)
        g.append(S.world(at, az, r))
        w = smooth(S.length - .075, S.length, y) * .35
        W.append(weights(cols, {t + 'Shin': 1 - w, t + 'Foot': w}, kit.bones))
    g = np.array(g)
    way = unit(g - g.mean(1, keepdims=True))
    parts = [face_out(sheet(g, len(g), cols, np.concatenate(W), 'boot', wrap=True), way.reshape(-1, 3))]
    if kit.near:
        parts.append(tube(g[0] - way[0] * .001, .0035, W[0], 'boot', 5, True, up=way[0]))
        i = sheet(np.stack([g[0] - way[0] * .001, g[0] - way[0] * .009 + (g[1] - g[0]) * .3]), 2, cols, np.concatenate([W[0], W[0]]), 'boot', wrap=True)
        i.side[:] = 1
        parts.append(face_out(i, np.tile(-way[0], (2, 1))))
        for a in (0, cols // 2):        # the seams, before and behind
            parts.append(tube(g[:, a] + way[:, a] * .0004, .0022, np.array([w[a] for w in W]), 'boot', 4, squash=.6, up=way[:, a]))
    return parts


def foot(kit, side, t):
    """In the foot bone's frame: x up, y to the toe, z across. Sections from the heel to the toe, and the felt sole under them."""
    k = kit.k
    frame = kit.body.bind[B[t + 'Foot']]
    cols = kit.pick(14, 6, 4)
    sole, felt = -kit.body.lengths['ankle'], .021 * k
    long, heel = .272 * k, -.070 * k
    n = kit.pick(13, 5, 4)
    u = np.concatenate([[0, .008, .03, .07], np.linspace(.16, .9, n - 6), [.96, .99, 1.0]]) if kit.near else np.array([0, .12, .42, .78, 1.0])[:n + 1] if kit.crowd else np.array([0, .3, .75, 1.0])
    y = heel + long * u
    lift = .030 * k * smooth(.62, 1.02, u) ** 1.6
    half = keyed([(0, .0004), (.008, .013), (.03, .024), (.07, .031), (.2, .036), (.42, .036), (.68, .047), (.84, .040), (.96, .021), (1, .0004)], u, True) * k
    top = keyed([(0, .070), (.05, .105), (.16, .135), (.30, .128), (.45, .092), (.62, .068), (.80, .052), (.94, .036), (1, .022)], u, True) * k
    bend = -.010 * k * side * smooth(.3, 1, u)
    a = np.arange(cols) * 2 * np.pi / cols
    ca, sa = np.cos(a), np.sin(a)
    G, W = [], []
    for i in range(len(u)):
        x = sole + lift[i] + felt + (top[i] - felt) * (.5 + .5 * np.sign(ca) * np.abs(ca) ** np.where(ca > 0, 1.0, .35))
        w = half[i] * np.sign(sa) * np.abs(sa) ** .75 * (1 - .35 * np.clip(ca, 0, 1))
        G.append(np.stack([x, np.full(cols, y[i]), bend[i] + w], 1))
        up = smooth(.03, .085, x - sole - .012) * .75 * (u[i] < .5)
        W.append(weights(cols, {t + 'Shin': up, t + 'Foot': 1 - up}, kit.bones))
    G = np.array(G)
    p = apply(frame, G.reshape(-1, 3))
    way = (G - G.mean(1, keepdims=True)).reshape(-1, 3) @ frame[:3, :3].T
    parts = [face_out(sheet(p, len(u), cols, np.concatenate(W), 'boot', wrap=True), way)]
    if kit.far:
        return parts
    m = kit.pick(12, 5, 0)
    q = np.linspace(0, 1, m)
    hw, lf, be = np.interp(q, u, half) + .0035 * k, np.interp(q, u, lift), np.interp(q, u, bend)
    yy = heel - .003 * k + (long + .008 * k) * q
    both = lambda x: np.concatenate([x, x[::-1]])
    edge = np.concatenate([be + hw, (be - hw)[::-1]])
    loop = lambda x, z: np.stack([sole + both(lf) + x, both(yy), z], 1)
    H = np.stack([loop(felt + .002, edge), loop(felt * .55, edge), loop(.002, edge), loop(0.0, edge), loop(0.0, both(be))])
    way = (H - (H[4] + [felt / 2, 0, 0])).reshape(-1, 3) * [.3, .2, 1]
    s = sheet(apply(frame, H.reshape(-1, 3)), 5, 2 * m, weights(10 * m, {t + 'Foot': 1}, kit.bones), 'felt', wrap=True)
    s = face_out(s, way @ frame[:3, :3].T)
    s.zone[-4 * m:] = 'boot'
    return parts + [s]
