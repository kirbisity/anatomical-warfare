"""Straw sandals (waraji) as a foot soldier had them: a thin plaited sole no wider than the foot, its straw cords over the instep and round the heel and the ankle; on a bare foot, or on dark
cotton socks with the great toe apart (tabi)."""
import numpy as np
from core import B, apply, keyed, smooth, unit, weights
from plates import border
from shapes import face_out, sheet, tube

SOLE, LONG, HEEL = .0075, .246, -.062            # the straw's thickness, the foot's length, where its heel is behind the ankle (m)
HALF = [(0, .0010), (.01, .012), (.035, .0205), (.08, .0260), (.16, .0300), (.26, .0305), (.42, .0335), (.60, .0415), (.74, .0460), (.84, .0445), (.93, .0360), (.97, .0260), (1, .004)]
TOP = [(0, .036), (.05, .080), (.12, .150), (.25, .150), (.34, .100), (.46, .070), (.60, .050), (.72, .036), (.82, .028), (.92, .024), (1, .012)]


def sections(kit, side, t, bare):
    k, frame = kit.k, kit.body.bind[B[t + 'Foot']]
    inner = 1.0 if frame[2, 2] * side < 0 else -1.0
    cols = kit.pick(25 if bare else 14, 5, 4)
    u = kit.pick(np.array([0, .01, .04, .10, .18, .27, .36, .47, .60, .70, .77, .82, .87, .92, .96, 1.0]), np.array([0, .14, .50, 1.0]), np.array([0, .3, .75, 1.0]))
    half, top = keyed(HALF, u, True) * k, keyed(TOP, u, True) * k
    mid = inner * .006 * k * smooth(.3, .9, u)
    return k, frame, inner, cols, u, half, top, mid


def foot(kit, side, t, bare):
    """The foot itself: x up, y to the toe, z across, in the foot bone's frame."""
    k, frame, inner, cols, u, half, top, mid = sections(kit, side, t, bare)
    base = -kit.body.lengths['ankle']
    a = np.arange(cols) * 2 * np.pi / cols
    ca, sa = np.cos(a), np.sin(a)
    # where the toes part (m from the foot's middle, + to the great toe)
    gaps = np.array([.0150, -.0035, -.0170, -.0290]) if bare else np.array([.0135])
    G, W = [], []
    for i in range(len(u)):
        z = mid[i] + half[i] * np.sign(sa) * np.abs(sa) ** .8 * (1 - .30 * np.clip(ca, 0, 1))
        x = base + SOLE * k + (top[i] - SOLE * k) * (.5 + .5 * np.sign(ca) * np.abs(ca) ** np.where(ca > 0, .9, .35))
        y = np.full(cols, HEEL + LONG * u[i]) * k
        # (narrow over the ankle, and hollow above the heel)
        high = smooth(.045, .110, (x - base) / k)
        z, y = z * (1 - .24 * high), y + .016 * k * high * smooth(.16, 0, u[i])
        if kit.near:
            across = z / k * inner
            on = smooth(.76 if bare else .68, .84, u[i])
            for g in gaps:
                x = np.where(ca > -.2, x - (top[i] - SOLE * k) * .60 * on * np.exp(-((across - g) / .0036) ** 2), x)
            # the toes' ends fall back to the little one
            y = y - .034 * k * smooth(0, 1, np.clip((.030 - across) / .070, 0, 1)) * smooth(.62, 1, u[i])
            if bare:                             # the ankle's two bones
                z = z + np.sign(sa) * .0045 * k * np.exp(-((u[i] - .20) / .05) ** 2) * np.exp(-((x - base - .072 * k) / (.014 * k)) ** 2)
        G.append(np.stack([x, y, z], 1))
        up = smooth(.045, .10, x - base) * .85 * (u[i] < .5)
        W.append(weights(cols, {t + 'Shin': up, t + 'Foot': 1 - up}, kit.bones))
    G = np.array(G)
    way = (G - G.mean(1, keepdims=True)).reshape(-1, 3) @ frame[:3, :3].T
    m = face_out(sheet(apply(frame, G.reshape(-1, 3)), len(u), cols, np.concatenate(W), 'foot' if bare else 'black', wrap=True), way)
    if not kit.near:
        return m
    # (what stands on the straw, and what is well up in the gaiter, nobody sees)
    x = (G.reshape(-1, 3)[:, 0] - base) / k
    return m.keep(~((x[m.f] < SOLE + .0015).all(1) | (x[m.f] > .134).all(1)))


def straw(kit, side, t):
    """The sole and its cords."""
    if kit.far:
        return []
    k, frame, inner, _, u, half, top, mid = sections(kit, side, t, False)
    base, parts = -kit.body.lengths['ankle'], []
    m = kit.pick(13, 4, 0)
    q = np.linspace(0, 1, m)
    hw, be = np.interp(q, u, half) * .99 + .0015 * k, np.interp(q, u, mid)
    yy = (HEEL - .003 + (LONG - .010) * q) * k
    yy = np.concatenate([yy, yy[::-1]])
    edge = np.concatenate([be + hw, (be - hw)[::-1]])
    yy = yy - .030 * k * smooth(0, 1, np.clip((.030 * k - edge * inner) / (.070 * k), 0, 1)) * smooth(.62, 1, np.concatenate([q, q[::-1]]))
    c = np.concatenate([be, be[::-1]])
    ring = lambda x, z: np.stack([np.full(2 * m, base + x * k), yy, z], 1)
    H = np.stack([ring(SOLE, c + (edge - c) * .86), ring(SOLE, edge), ring(SOLE * .5, edge + np.sign(edge - c) * .0012 * k), ring(.0004, edge), ring(0, c)])
    way = (H - (H[4] + [SOLE * k / 2, 0, 0])).reshape(-1, 3) * [.5, .2, 1]
    w = weights(1, {t + 'Foot': 1}, kit.bones)
    parts.append(face_out(sheet(apply(frame, H.reshape(-1, 3)), 5, 2 * m, np.repeat(w, 10 * m, 0), 'straw', wrap=True), way @ frame[:3, :3].T))
    if not kit.near:
        return parts

    def over(uu, ang, out=.0016):
        """A place on the foot: how far along, and the angle round (0 the instep's top, +-90 the sides)."""
        uu, ang = np.broadcast_arrays(np.asarray(uu, float), np.asarray(ang, float))
        c_, s_ = np.cos(np.radians(ang)), np.sin(np.radians(ang))
        h, tp, md = (np.interp(uu, u, x) for x in (half, top, mid))
        z = md + (h + out * k) * np.sign(s_) * np.abs(s_) ** .8 * (1 - .30 * np.clip(c_, 0, 1))
        return np.stack([base + SOLE * k + (tp + out * k - SOLE * k) * (.5 + .5 * np.sign(c_) * np.abs(c_) ** np.where(c_ > 0, .9, .35)), (HEEL + LONG * uu) * k, z], -1)

    def cord(path, r=.0024):
        mid_ = np.stack([np.full(len(path), base + .035 * k), path[:, 1], 0 * path[:, 2]], 1)
        parts.append(border(tube(apply(frame, path), r * k, np.repeat(w, len(path), 0), 'straw', 3, up=(path - mid_) @ frame[:3, :3].T)))
    toe = np.degrees(np.arctan2(inner * .0135, .030))
    for s_ in (-1, 1):
        # from between the toes back over the instep to the loop at each side of the sole, on round the heel; and from the instep round the ankle
        cord(over([.80, .72, .62, .52, .45, .40], np.array([toe, toe * .8 + 6 * s_, 22 * s_, 46 * s_, 68 * s_, 92 * s_])))
        cord(over([.40, .28, .16, .05, .005], np.array([92, 74, 66, 64, 60]) * s_))
        cord(over([.50, .43, .34, .20, .07, .01], np.array([8, 26, 40, 50, 46, 10]) * s_))
    cord(over(.47, np.linspace(-62, 62, 7)))
    cord(over([.50, .505, .50], np.array([-10, 0, 10]), .004), .0038)
    return parts
