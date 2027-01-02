"""Tabi and waraji: black cloth socks with the great toe apart, on straw sandals tied over the instep and round the ankle."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, unit, weights
from plates import border, rope
from shapes import face_out, sheet, tube


def build(kit):
    return Mesh.join([Mesh.join(foot(kit, side, t)).named(t + 'Boot') for side, t in ((1, 'l'), (-1, 'r'))])


def foot(kit, side, t):
    """In the foot bone's frame: x up, y to the toe, z across. Sections from the heel to the toes, the leg's opening above, the straw under them."""
    k = kit.k
    frame = kit.body.bind[B[t + 'Foot']]
    inner = 1.0 if frame[2, 2] * side < 0 else -1.0             # which way across is the great toe's
    cols = kit.pick(15, 6, 4)
    sole, straw = -kit.body.lengths['ankle'], .011 * k
    long, heel = .246 * k, -.062 * k
    u = kit.pick(np.array([0, .01, .04, .10, .20, .32, .46, .60, .70, .78, .85, .91, .96, 1.0]), np.array([0, .12, .42, .78, 1.0]), np.array([0, .3, .75, 1.0]))
    y = heel + long * u
    half = keyed([(0, .0010), (.01, .013), (.035, .022), (.08, .0275), (.16, .0320), (.26, .0330), (.42, .0360), (.60, .0430), (.74, .0465), (.84, .0440), (.93, .034), (.97, .025), (1, .004)], u, True) * k
    top = keyed([(0, .040), (.05, .090), (.12, .150), (.24, .152), (.34, .112), (.46, .078), (.60, .055), (.75, .040), (.88, .032), (.96, .026), (1, .016)], u, True) * k
    mid = inner * .006 * k * smooth(.3, .9, u)
    a = np.arange(cols) * 2 * np.pi / cols
    ca, sa = np.cos(a), np.sin(a)
    split = inner * (.0135 * k)                                 # the cleft beside the great toe
    G, W = [], []
    for i in range(len(u)):
        z = mid[i] + half[i] * np.sign(sa) * np.abs(sa) ** .8 * (1 - .30 * np.clip(ca, 0, 1))
        if kit.near:                                            # (points drawn to the cleft's sides, so it is a crease and not a dent)
            near_ = np.exp(-((z - split) / (.010 * k)) ** 2) * smooth(.66, .80, u[i]) * (ca > .2)
            z = z + (split - z) * .55 * near_
        x = sole + straw + (top[i] - straw) * (.5 + .5 * np.sign(ca) * np.abs(ca) ** np.where(ca > 0, 1.0, .35))
        if kit.near:
            cleft = np.exp(-((z - split) / (.0052 * k)) ** 2) * smooth(.68, .80, u[i]) * (1 - .8 * smooth(.93, 1, u[i]))
            x = np.where(ca > .1, x - cleft * (top[i] - straw) * .75, x)
        yy = np.full(cols, y[i]) - (.006 * k * np.exp(-((z - split) / (.006 * k)) ** 2) * smooth(.93, 1, u[i]) if kit.near else 0) - (.020 * k * smooth(0, 1, np.clip(-(z - split) * inner / (.05 * k), 0, 1)) * smooth(.75, 1, u[i]))
        G.append(np.stack([x, yy, z], 1))
        up = smooth(.045, .10, x - sole) * .85 * (u[i] < .5)
        W.append(weights(cols, {t + 'Shin': up, t + 'Foot': 1 - up}, kit.bones))
    G = np.array(G)
    way = (G - G.mean(1, keepdims=True)).reshape(-1, 3) @ frame[:3, :3].T
    parts = [face_out(sheet(apply(frame, G.reshape(-1, 3)), len(u), cols, np.concatenate(W), 'boot', wrap=True), way)]
    if kit.far:
        return parts
    # the straw sole
    m = kit.pick(12, 5, 0)
    q = np.linspace(0, 1, m)
    hw, be = np.interp(q, u, half) * 1.02 + .0045 * k, np.interp(q, u, mid)
    yy = heel - .005 * k + (long + .006 * k) * q
    edge = np.concatenate([be + hw, (be - hw)[::-1]])
    both = lambda x: np.concatenate([x, x[::-1]])
    loop = lambda x, z: np.stack([np.full(2 * m, sole + x), both(yy), z], 1)
    H = np.stack([loop(straw, edge * .55 + both(be) * .45), loop(straw + .003, edge), loop(straw * .5, edge + np.sign(edge - both(be)) * .002), loop(.001, edge), loop(0.0, both(be))])
    way = (H - (H[4] + [straw / 2, 0, 0])).reshape(-1, 3) * [.4, .2, 1]
    s = sheet(apply(frame, H.reshape(-1, 3)), 5, 2 * m, weights(10 * m, {t + 'Foot': 1}, kit.bones), 'felt', wrap=True)
    parts.append(face_out(s, way @ frame[:3, :3].T))
    if not kit.near:
        return parts
    # its cords: over the instep from side to side, forward to the cleft, and round behind the ankle
    f = {'u': u, 'half': half, 'top': top, 'mid': mid}

    def over(uu, ang, out=.0022):
        """A place on the tabi: how far along, and the angle round (0 the instep's top, +-90 the sides)."""
        c, s = np.cos(np.radians(ang)), np.sin(np.radians(ang))
        h, tp, md = (np.interp(uu, f['u'], f[n]) for n in ('half', 'top', 'mid'))
        z = md + (h + out) * np.sign(s) * np.abs(s) ** .8 * (1 - .30 * np.clip(c, 0, 1))
        return np.stack([sole + straw + (tp + out - straw) * (.5 + .5 * np.sign(c) * np.abs(c) ** np.where(c > 0, 1.0, .35)), heel + long * uu, z], -1)
    w = weights(1, {t + 'Foot': 1}, kit.bones)
    cord = lambda path, r=.0036, o=None: parts.append(border(tube(apply(frame, path), r, np.repeat(w, len(path), 0), 'felt', 4, up=(np.asarray(path) - np.stack([np.full(len(path), sole + .035), np.asarray(path)[:, 1], 0 * path[:, 2]], 1)) @ frame[:3, :3].T)))
    ang = np.linspace(-84, 84, 9)
    cord(over(np.full(9, .44), ang))
    cord(over(np.full(9, .56), ang))
    a1 = np.degrees(np.arctan2(split, .035 * k))
    cord(over(np.linspace(.56, .83, 5), np.linspace(0, a1, 5), .0030))
    for s_ in (-1, 1):                                          # from the instep back round the heel
        cord(over(np.linspace(.44, .035, 7), np.linspace(14, 62, 7) * s_, .0030))
    return parts
