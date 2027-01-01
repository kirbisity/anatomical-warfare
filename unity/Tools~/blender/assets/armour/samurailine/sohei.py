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
FALLS = {'mBack': (180, 52, 50, .0400, 'lr', .118), 'mSideL': (88, 42, 38, .0360, 'l', .100), 'mSideR': (-88, 42, 38, .0360, 'r', .100)}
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

def cloth_at(kit, y, a, gap):
    """Off his head, smoothed, so it lies as cloth over what is under it."""
    # (the common head's outline too: a coarse head at a distance is that one)
    most = lambda y, a: np.maximum(heads.out(np.clip(y, -.13, .07), a), face_at(kit, np.minimum(y, .06), np.angle(np.exp(1j * np.asarray(a, float)))))
    r = np.mean([most(y + d, a + e) for d in (-.010, 0, .010) for e in (-.12, 0, .12)], 0)
    return np.maximum(r, most(y, a)) + gap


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
        r = cloth_at(kit, h, a, .0085 - (.004 if i == 0 and kit.near else 0)) + (.0030 * np.sin(4 * a + i * 1.5) if kit.near else 0)
        g.append(np.stack([r * np.cos(a), h, r * np.sin(a)], 1))
    top = g[-1]
    for q in kit.pick([.88, .70, .48, .24, .02], [.72, .02], [.02]):
        e = 1 - np.sqrt(np.clip(1 - q ** 2, 0, 1))
        g.append(np.stack([top[:, 0] * q - .010 * (1 - q), .070 + .055 * (1 - e) + (.0030 * np.sin(4 * a + 9 * q) if kit.near else 0 * a), top[:, 2] * q], 1))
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
        for turn, up, r_o in ((0, .040, .0130), (1, .028, .0150)):
            y = up + .010 * np.cos(a + turn * .9) - .014 * (1 - np.cos(a)) * .5
            r = cloth_at(kit, y, a, r_o)
            p = np.stack([r * np.cos(a), y, r * np.sin(a)], 1)
            n_ = turnway(kit, np.stack([np.cos(a), 0 * a, np.sin(a)], 1))
            w = .0125 + .0022 * np.sin(6 * a + turn)
            parts.append(border(tube(place(kit, p), w, W(33), 'sash', 6, up=n_, squash=.55)))
        c0 = np.array([cloth_at(kit, np.array([.030]), np.array([r_(100)]), .024)[0] * np.cos(r_(100)), .030, cloth_at(kit, np.array([.030]), np.array([r_(100)]), .024)[0] * np.sin(r_(100))])
        parts.append(border(ball(place(kit, c0), .0165, W(1)[0], 'sash', 8, 5, (.9, 1, .8))))
    if kit.far:
        return parts
    # its ends down over neck and shoulders on the breast and the back, going as the skin under them goes
    skin = kit.body.region('skin', ['skin'])
    M, c = kit.body.bind[B['neck']], kit.pick(40, 12, 6)
    a = np.linspace(-np.pi, np.pi, c, endpoint=False)
    ring = place(kit, np.stack([cloth_at(kit, np.full(c, -.112), a, .012) * np.cos(a), np.full(c, -.112), cloth_at(kit, np.full(c, -.112), a, .012) * np.sin(a)], 1))
    foot = kit.trunk.point(s_at(kit, 1.300 - .050 * np.cos(a) ** 2 + (.012 * np.sin(4 * a) if kit.near else 0), a), a, .050 * k)
    g, rows = [], kit.pick(8, 4, 3)
    for t in np.linspace(0, 1, rows):
        mid = ring * .45 + foot * .55 + np.array([0, .055 * k, 0])
        g.append(ring * (1 - t) ** 2 + 2 * mid * t * (1 - t) + foot * t ** 2)
    g, way = clear(kit, skin, np.array(g), (.0150 + .0290 * smooth(0, .55, np.linspace(0, 1, rows)))[:, None])
    if kit.near:
        g = g + way * (.0035 * np.sin(np.arange(c) * 2 * np.pi / c * 7 + np.arange(rows)[:, None] * .5) * np.linspace(0, 1, rows)[:, None])[..., None]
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
        # (open before: wider at the belt)
        p = phi + np.sign(wrap(phi)) * 0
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
    return [face_out(sheet(g.reshape(-1, 3), rows, n, W, 'cloth_robe'), out.reshape(-1, 3))]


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
    m = face_out(sheet(g.reshape(-1, 3), len(y), cols, weigh(kit, t, y, cols), 'cloth_robe', wrap=True), (g - mid).reshape(-1, 3))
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
    p = kit.trunk.point(s_at(kit, np.minimum(y, 1.335), a * .62), a * .62, .056 * kit.k) + np.stack([0 * y, np.maximum(y - 1.335, 0) * kit.k, 0 * y], -1)
    W = np.zeros(kit.bones)
    W[B['chest']] = 1
    keep = np.abs(a) < 2.0
    return Mesh.join([border(ball(q, .0085, W, 'wood', 6, 4)) for q in p[keep]])
