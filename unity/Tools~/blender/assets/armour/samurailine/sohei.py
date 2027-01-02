"""The warrior monk (photographs 04, 05): a white cloth wound round head and jaw, his eyes free, its ends over the shoulders; a wide-sleeved robe over the laced do, open before so the do and its
skirt are seen; a string of beads. The iron under it is the family's own."""
import heads
import kusazuri
import numpy as np
from around import r_, s_at, turned, wrap
from core import B, Mesh, apply, keyed, smooth, unit
from dress import FORE, as_skin, clear
from drape import four
from kabuto import one, place, turnway
from kote import arm, cap, weigh
from menpo import face_at
from oyoroi import Named
from plates import border
from shapes import ball, face_out, sheet, tube
from shapes_of import trunk

ROUND = (-180, 180, 'all')
COVERS = {}
# the robe's three hanging parts: behind, and one at each side; open before
FALLS = {'mBack': (180, 52, 50, .0500, 'lr', .118), 'mSideL': (88, 42, 38, .0440, 'l', .100), 'mSideR': (-88, 42, 38, .0440, 'r', .100)}
LONG = 1.78                       # as the skirt's own length goes: to below the knee
UPPER = [(-.06, .052), (-.02, .062), (.02, .070), (.06, .074), (.10, .075), (.16, .076), (.22, .080), (.30, .084)]
HEM = .285


def build(kit):
    trunk(kit)
    out = {'helmet.hood': Mesh.join(hood(kit)), 'mantle': Mesh.join(over(kit)), 'beads': beads(kit)}
    for side, t in ((1, 'l'), (-1, 'r')):
        out[t + 'Sleeve.wide'] = Mesh.join(sleeve(kit, side, t))
    for name in FALLS:
        bone = B['pelvis'] if kit.far else kusazuri.bones(Named(kit, 'robe.'), name, FALLS).index
        out['mantle.' + name] = fall(kit, name, bone)
    if beads(kit) is None:
        out.pop('beads')
    return out


# ---- the hood

GRID = {}


def cloth_at(kit, y, a, gap):
    """Off his head, drawn taut over its bumps as cloth is: the head's outline widened by a window and then smoothed by the same one, so it is nowhere inside."""
    ys, az = np.linspace(-.170, .080, 51), np.linspace(-np.pi, np.pi, 96, endpoint=False)
    if kit.level not in GRID:
        Y, A = np.meshgrid(ys, az, indexing='ij')
        # (the common head's outline too: a coarse head at a distance is that one)
        m = np.maximum(heads.out(np.clip(Y, -.13, .07), A), face_at(kit, np.clip(Y, -.14, .06), A))
        w = [(u, v) for u in range(-3, 4) for v in range(-5, 6)]
        at = lambda q, u, v: np.roll(q[np.clip(np.arange(len(ys)) + u, 0, len(ys) - 1)], v, 1)
        m = np.max([at(m, u, v) for u, v in w], 0)
        GRID[kit.level] = np.mean([at(m, u, v) for u, v in w], 0)
    y, a = np.broadcast_arrays(np.asarray(y, float), np.asarray(a, float))
    i = np.clip((y - ys[0]) / (ys[1] - ys[0]), 0, len(ys) - 1.001)
    j = np.mod((a + np.pi) / (2 * np.pi) * len(az), len(az))
    u, v, g = i.astype(int), j.astype(int) % len(az), GRID[kit.level]
    i, j, w = i - u, j - np.floor(j), (v + 1) % len(az)
    return (g[u, v] * (1 - i) + g[u + 1, v] * i) * (1 - j) + (g[u, w] * (1 - i) + g[u + 1, w] * i) * j + gap - .003


def shoulder(skin, a, lean, start):
    """Where a ray from `start` inside his chest, turned by `a` and leaning up by `lean`, leaves his skin."""
    return along(skin, np.stack([np.cos(lean) * np.cos(a), np.sin(lean), np.cos(lean) * np.sin(a)], 1), start)


def along(skin, d, start):
    A, B_, C = (skin.v[skin.f[:, i]] for i in range(3))
    e1, e2, s = B_ - A, C - A, start - A
    out = []
    for ray in d:
        h = np.cross(ray, e2)
        k = np.einsum('ij,ij->i', e1, h)
        k = np.where(np.abs(k) < 1e-12, 1e-12, k)
        u, q = np.einsum('ij,ij->i', s, h) / k, np.cross(s, e1)
        v, t = (q @ ray) / k, np.einsum('ij,ij->i', e2, q) / k
        t = t[(u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0)]
        out.append(start + ray * t.max())
    return np.array(out), d


def hood(kit):
    parts, head, k = [], B['head'], kit.k
    W = lambda n: one(kit, head, n)
    # over the crown and round the brow: rings from the brow's edge up, the cloth's folds slanting round it
    c = kit.pick(40, 12, 6)
    a = np.linspace(-np.pi, np.pi, c, endpoint=False)
    ys = np.array(kit.pick([.030, .034, .044, .056, .070], [.032, .060], [.032, .060]))
    g = []
    for i, y in enumerate(ys):
        h = y - .030 * (1 - np.cos(a)) * .5 * (1 - i / len(ys))
        r = cloth_at(kit, h, a, .0085 - (.004 if i == 0 and kit.near else 0)) + (.0020 * np.sin(4 * a + i * .4) if kit.near else 0)
        g.append(np.stack([r * np.cos(a), h, r * np.sin(a)], 1))
    top = g[-1]
    for q in kit.pick([.95, .86, .74, .58, .40, .20, .02], [.72, .02], [.02]):
        e = 1 - np.sqrt(np.clip(1 - q ** 2, 0, 1))
        g.append(np.stack([top[:, 0] * q - .010 * (1 - q), .070 + .055 * (1 - e) + (.0020 * np.sin(4 * a + 4 * q) if kit.near else 0 * a), top[:, 2] * q], 1))
    g = np.array(g)
    way = np.stack([g[..., 0], np.maximum(g[..., 1] - .03, 0) * 1.4, g[..., 2]], -1)
    parts.append(face_out(sheet(place(kit, g).reshape(-1, 3), len(g), c, W(g.size // 3), 'sash', wrap=True), turnway(kit, way.reshape(-1, 3))))
    # round behind from temple to temple, and under the eyes across nose and mouth: open between brow and nose
    n = kit.pick(37, 11, 7)
    a = np.linspace(-np.pi, np.pi, n)
    up = np.degrees(np.abs(a))
    high = keyed([(0, -.026), (22, -.020), (40, -.006), (52, .030), (180, .020)], up, True)
    low = np.full(n, -.128) + .010 * smooth(60, 150, up)
    g = []
    for i, t in enumerate(kit.pick([0, .04, .22, .42, .62, .82, 1], [0, .5, 1], [0, 1])):
        y = high + (low - high) * t
        r = cloth_at(kit, y, a, .0105 - (.0045 if i == 0 and kit.near else 0)) + (.0032 * np.sin(20 * t + 3 * a) * smooth(0, .2, t) if kit.near else 0)
        g.append(np.stack([r * np.cos(a), y, r * np.sin(a)], 1))
    g = np.array(g)
    parts.append(face_out(sheet(place(kit, g).reshape(-1, 3), len(g), n, W(g.size // 3), 'sash'), turnway(kit, (g * [1, 0, 1]).reshape(-1, 3))))
    if kit.near:
        # the band it is wound with, twisted round the brow and lower behind, knotted over one temple
        a = np.linspace(-np.pi, np.pi, 33)
        for turn, up, r_o in ((0, .038, .0095), (1, .029, .0110)):
            y = up + .010 * np.cos(a + turn * .9) - .014 * (1 - np.cos(a)) * .5
            r = cloth_at(kit, y, a, r_o)
            p = np.stack([r * np.cos(a), y, r * np.sin(a)], 1)
            n_ = turnway(kit, np.stack([np.cos(a), 0 * a, np.sin(a)], 1))
            w = .0085 + .0014 * np.sin(6 * a + turn)
            parts.append(border(tube(place(kit, p), w, W(33), 'sash', 6, up=n_, squash=.55)))
        c0 = np.array([cloth_at(kit, np.array([.030]), np.array([r_(100)]), .024)[0] * np.cos(r_(100)), .030, cloth_at(kit, np.array([.030]), np.array([r_(100)]), .024)[0] * np.sin(r_(100))])
        parts.append(border(ball(place(kit, c0), .0120, W(1)[0], 'sash', 8, 5, (.9, 1, .8))))
    if kit.far:
        return parts
    # its ends down over neck and shoulders on the breast and the back, going as the skin under them goes
    # (one cloth wound loosely round his neck: a cowl that lies on the shoulders' roots and hangs lower before, its turns slanting across the breast)
    skin = kit.body.region('skin', ['skin'])
    c = kit.pick(56, 12, 6)
    a = np.linspace(-np.pi, np.pi, c, endpoint=False)
    top = -.098 + .012 * np.cos(a)
    ring = place(kit, np.stack([cloth_at(kit, top, a, .010) * np.cos(a), top, cloth_at(kit, top, a, .010) * np.sin(a)], 1))
    off = np.degrees(np.abs(wrap(a)))
    foot, ray = shoulder(skin, a, r_(keyed([(0, -14), (30, -4), (60, 24), (90, 42), (120, 34), (180, 10)], off, True)), np.array([kit.trunk.x0, 1.320, 0]) * k)
    foot = foot + ray * (.040 - .012 * smooth(50, 85, off) * smooth(150, 115, off))[:, None] * k
    g, rows = [], kit.pick(15, 4, 3)
    t = np.linspace(0, 1, rows)
    for q in t:
        mid = ring * .42 + foot * .58 + np.array([0, .030 * k, 0]) + ray * [1, 0, 1] * .012 * k
        g.append(ring * (1 - q) ** 2 + 2 * mid * q * (1 - q) + foot * q ** 2)
    g = np.array(g)
    lie = .0150 + .0250 * smooth(0, .55, t)[:, None] * (1 - .32 * smooth(50, 85, off) * smooth(150, 115, off))
    e, way = clear(kit, skin, g, lie)
    # (at its top it stands off the neck with the hood, whatever his chin does)
    g = g + (e - g) * smooth(.06, .36, t)[:, None, None]
    if kit.near:
        slant = 2 * np.pi * (3.2 * t[:, None] + .34 * np.sin(a)[None] + .10 * np.sin(2 * a + 1)[None])
        g = g + way * ((.0085 * np.abs(np.sin(slant / 2)) ** .8 - .0035) * np.sin(np.pi * np.clip(t * 1.04, 0, 1))[:, None] ** .5 * k)[..., None]
    W = as_skin(kit, skin, g)
    s = np.repeat(smooth(.55, 0, np.linspace(0, 1, rows)), c)[:, None]
    H = np.zeros_like(W)
    H[:, head] = 1
    parts.append(face_out(sheet(g.reshape(-1, 3), rows, c, four(W * (1 - s) + H * s), 'sash', wrap=True, sway=np.repeat(np.linspace(0, .25, rows), c)), way.reshape(-1, 3)))
    return parts


# ---- the robe over the iron

def over(kit):
    """From the shoulders to the belt, over the do: whole behind, two broad edges before."""
    k, skin = kit.k, kit.body.region('skin', ['skin'])
    n, rows = kit.pick(41, 13, 7), kit.pick(12, 5, 3)
    t = np.linspace(0, 1, rows)
    a = np.linspace(38, 322, n)
    phi = r_(a)
    off = np.degrees(np.abs(wrap(phi)))
    g = []
    for q in t:
        y = keyed([(38, 1.372), (66, 1.385), (90, 1.352), (118, 1.372), (180, 1.386)], off, True) * (1 - q) + 1.052 * q
        # (open round the arm: its edge drawn aside to either)
        hole = np.where(off < 92, np.minimum(off, 62), np.maximum(off, 124))
        p = np.sign(wrap(phi)) * r_(off + (hole - off) * smooth(1.19, 1.26, y))
        rise = .0220 + .0050 * np.sin(np.pi * q)
        folds = .0028 * np.sin(phi * 9 + 2 * q) * q if kit.near else 0
        g.append(kit.trunk.point(s_at(kit, np.minimum(y, 1.335), p), p, (rise + folds) * k) + np.stack([0 * y, np.maximum(y - 1.335, 0) * k, 0 * y], -1))
    g = np.array(g)
    high = g[..., 1] > 1.30 * k
    c, way = clear(kit, skin, g, .0240)
    g = np.where(high[..., None], c, g)
    out = (g - np.array([kit.trunk.x0, 1.15 * k, 0])) * [1, .25, 1]
    W = np.zeros((g.size // 3, kit.bones))
    W[:, B['chest']] = 1
    m = face_out(sheet(g.reshape(-1, 3), rows, n, W, 'cloth_robe'), out.reshape(-1, 3))
    # (open round the arm; over the shoulder a piece of its own, that goes as the shoulder goes)
    mid = m.v[m.f].mean(1)
    col = np.sort(m.f % n, 1)
    over_arm = (off[col[:, 0]] < 92) != (off[col[:, 2]] < 92)
    thin = np.linalg.norm(np.cross(m.v[m.f[:, 1]] - m.v[m.f[:, 0]], m.v[m.f[:, 2]] - m.v[m.f[:, 0]]), axis=1) < 1e-7
    m = m.keep(~(over_arm & (mid[:, 1] > 1.20 * k)) & ~thin & (mid[:, 1] < 1.345 * k))
    return [m] + [yoke(kit, skin, side) for side in (1, -1)]


def yoke(kit, skin, side):
    k = kit.k
    across, over_ = np.linspace(.062, .160, kit.pick(7, 3, 2)), r_(np.linspace(-24, 204, kit.pick(17, 6, 4)))
    g = []
    for z in across:
        at = np.array([kit.trunk.x0, 1.335, side * z]) * k
        p, d = along(skin, np.stack([np.cos(over_), np.sin(over_), 0 * over_], 1), at)
        g.append(p + d * .021 * k)
    g, way = clear(kit, skin, np.array(g), .0190)
    return face_out(sheet(g.reshape(-1, 3), len(across), len(over_), as_skin(kit, skin, g), 'cloth_robe'), way.reshape(-1, 3))


def fall(kit, name, bone):
    f = kusazuri.surface(kit, name, FALLS)
    u, v = np.linspace(-1, 1, kit.pick(15, 5, 3)), np.linspace(-.04, LONG, kit.pick(12, 4, 3))
    U, V = np.meshgrid(u, v)
    g = f(U, V)
    out = np.stack([g[..., 0] + .012 * kit.k, 0 * g[..., 1], g[..., 2]], -1)
    if kit.near:
        g = g + unit(out) * (.0075 * np.sin(U * 9 + .6 * V) * smooth(0, .9, V))[..., None]
    W = np.zeros((g.size // 3, kit.bones))
    W[:, bone] = 1
    m = face_out(sheet(g.reshape(-1, 3), len(v), len(u), W, 'cloth_robe', sway=np.repeat(np.clip(v / LONG, 0, 1), len(u))), out.reshape(-1, 3))
    if kit.far:
        return m
    back = m.copy(m.v - unit(out).reshape(-1, 3) * .0015)
    back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
    return Mesh.join([m, back])


def sleeve(kit, side, t):
    """Wide, over the armour's own, open below the elbow."""
    k = kit.k
    U, F = arm(kit, t, UPPER, [(h, r + .042) for h, r in FORE])
    L = U.limb.length
    cols = kit.pick(18, 7, 4)
    az = np.arange(cols) * 360 / cols
    y = np.array(kit.pick([-.100, -.070, -.040, -.012, .016, .045, .08, .12, .16, .20, .235, .265, L / k + .01, L / k + .035, L / k + .060], [-.09, 0, .10, .20, L / k + .055], [-.08, .10, L / k + .05])) * k
    g = []
    for h in y:
        d = h / k
        below = np.clip(np.cos(r_(az - 175)), 0, 1)
        folds = .0055 * np.cos(r_(3 * az + 200 * d)) * smooth(.08, .24, d) if kit.near else 0
        off = (.008 * smooth(.04, .20, d) + .070 * below ** 1.3 * smooth(.06, .34, d) + folds) * (1 - .8 * np.clip(-np.sin(r_(az)), 0, 1) ** .7)
        a = turned(r_(az), side)
        g.append(cap(kit, U, side, h, a, off * k) if h < L else F.point(np.full(cols, h - L), a, off * k))
    g = np.array(g)
    mid = g.mean(1, keepdims=True)
    m = face_out(sheet(g.reshape(-1, 3), len(y), cols, weigh(kit, t, y, cols), 'sash', wrap=True), (g - mid).reshape(-1, 3))
    if not kit.near:
        return [m]
    inner = m.copy(m.v - (g - mid).reshape(-1, 3) * .025)
    inner.f, inner.side = m.f[:, ::-1], np.ones(len(m.f), int)
    return [m, inner.keep(np.repeat(np.arange(len(y) - 1), cols * 2) >= len(y) - 6)]


def beads(kit):
    if not kit.near:
        return None
    a = np.linspace(-np.pi, np.pi, 34, endpoint=False)
    y = 1.355 - .150 * np.clip(np.cos(a), 0, 1) ** 1.6 + .030 * np.clip(-np.cos(a), 0, 1)
    p = kit.trunk.point(s_at(kit, np.minimum(y, 1.335), a * .62), a * .62, keyed([(1.19, .034), (1.24, .038), (1.27, .060), (1.40, .060)], np.minimum(y, 1.39), True) * kit.k) + np.stack([0 * y, np.maximum(y - 1.335, 0) * kit.k, 0 * y], -1)
    W = np.zeros(kit.bones)
    W[B['chest']] = 1
    keep = np.abs(a) < 2.0
    return Mesh.join([border(ball(q, .0085, W, 'wood', 6, 4)) for q in p[keep]])
