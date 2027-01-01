"""The arm: the mail shirt's sleeve to below the elbow and the arming cotte's to the wrist; over them the closed upper cannon with its hinge, the small couter
with a lame above and below and its heart-shaped wing, and the closed vambrace. The inside of the elbow is mail."""
import numpy as np
from around import mirrored, tube_plate, turned
from core import B, Mesh, keyed, smooth, unit
from joint import Round, Sleeve
from plates import Plate, border, buckle, strap
from fittings import heads, ring_rim, rivets
from shapes import face_out, sheet, tube
from shoulders import LONG, tube_at, weigh

r_ = np.radians
CANNON = -.0098                   # the cannon's outside, off the shoulder's round run on down the arm
CLOTH = -.0160
TAPER = [(-.02, .0465), (.05, .0485), (.10, .0455), (.14, .0395), (.18, .0305), (.205, .0250), (.33, .0240)]
ELBOW = (0, .25, .5, .75, 1)


def elbow(kit, side, t):
    """The round the couter's plates share."""
    F, U = kit.body.bind[B[t + 'Forearm']], kit.body.bind[B[t + 'UpperArm']]
    R = Round(kit, F[:3, 3], -(F[:3, 0] + U[:3, 0]), -(F[:3, 1] + U[:3, 1]), .0565 * kit.k, np.array([(-88, .0900), (-70, .0860), (-45, .0790), (0, .0745), (45, .0800), (70, .0880), (88, .0930)]) * [1, kit.k], square=3.0)
    R.sign = 1 if R.across @ np.array([0, 0, side]) > 0 else -1
    R.middle = .0020 * R.sign * kit.k          # (closer within, where it hangs by the hip)
    return R


def cannon(kit, side, t):
    k = kit.k
    L = kit.body.lengths['upperArm'] / k
    deg = lambda s: 90 + s / LONG
    # a: degrees round, 0 out from the body, -90 before, 90 behind, 180 under the arm
    inside = lambda a: np.clip(-np.cos(r_(a)), 0, 1)
    top = lambda a: kit.pick(104, 100, 60) + inside(a) ** .8 * 76
    foot = lambda a: deg(L - .046 - .030 * np.exp(-((a + 90) / 48) ** 2) - .012 * np.exp(-((a - 90) / 50) ** 2) - .010 * inside(a))
    f = lambda a, v: tube_at(kit, side, t, a / 180, top(a) + (foot(a) - top(a)) * v, CANNON - (.0050 + .0032 * inside(a)) * smooth(.60, 1, v))
    F = kit.body.bind[B[t + 'UpperArm']]
    c, d = F[:3, 3], F[:3, 1]
    out = lambda p: (p - c) - ((p - c) @ d)[..., None] * d
    a = kit.pick(np.linspace(-180, 180, 23)[:-1], np.linspace(-180, 180, 7)[:-1], np.linspace(-180, 180, 5)[:-1])
    P = Plate(kit, f, a[None], np.linspace(0, 1, kit.pick(8, 3, 2))[:, None], out, B[t + 'UpperArm'], wrap=True, step=(.8, .01), rims=None, bare=('top', 'foot'))
    parts = P.parts
    if kit.near:
        w = np.tile(P.W[0], (P.cols, 1))
        for e, r in ((0, .0018), (-1, .0018)):
            parts.append(border(tube(P.p[e] + P.n[e] * .0004, r, w, 'steel', 3, True, up=P.n[e])))
        parts += hinge(kit, P, 6, 1.8, 5.6) + [m for m in seam(kit, P, 0)]
    return parts


def seam(kit, P, c, zone='steel_dark'):
    """The line where a cannon's two halves meet."""
    return [border(tube(P.p[:, c] + P.n[:, c] * .0002, .0009, np.tile(P.W[0], (P.rows, 1)), zone, 3, up=P.n[:, c]))]


def hinge(kit, P, c, r0, r1):
    """A long hinge laid on the seam: its pin, and its rivets in two lines."""
    from scipy.ndimage import map_coordinates
    r = np.linspace(r0, r1, 6)
    at = lambda x, rr, cc: np.stack([map_coordinates(np.concatenate([x, x[:, :1]], 1)[..., i], [rr, np.full(len(rr), cc)], order=1) for i in range(3)], 1)
    p, n = at(P.p, r, c), unit(at(P.n, r, c))
    out = seam(kit, P, c) + [border(tube(p + n * .0008, .0021, np.tile(P.W[0], (6, 1)), 'steel', 5, up=n))]
    q = np.array([r0 + .5, (r0 + r1) / 2, r1 - .5])
    for d in (-.42, .42):
        out.append(heads(at(P.p, q, c + d), unit(at(P.n, q, c + d)), .0022, np.tile(P.W[0], (3, 1)), 'steel', 5))
    return out


# the wing's outline, a heart lying on its side, its notch to the front: degrees round from the open side (90 up, 180 the elbow's point): m
HEART = [(-180, .037), (-150, .038), (-120, .042), (-90, .047), (-65, .0505), (-42, .0520), (-24, .0480), (-11, .0370), (0, .0275), (11, .0370), (24, .0480), (42, .0520), (65, .0505), (90, .047), (120, .042), (150, .038), (180, .037)]


def couter(kit, side, t):
    R, k = elbow(kit, side, t), kit.k
    up, fore = t + 'UpperArm', t + 'Forearm'
    half = B[fore] if kit.far else kit.mix(up, fore, .5)
    parts = []
    if kit.near:
        for lo, hi, share in ((30, 70, .25), (-72, -30, .75)):
            P = R.lame(lo, hi, -.0030 * k, kit.mix(up, fore, share), 11, 4, wide=.90, bare=('foot' if lo > 0 else 'top',), rims={'top' if lo > 0 else 'foot': ('roll', .0014)})
            rivets(P, [(1.0 if lo > 0 else 2.0, 1.4), (1.0 if lo > 0 else 2.0, 8.6)], .0026, 'steel', 6)
            parts += P.parts
    # the cop: small, drawn out to a blunt point behind
    form = lambda u, v: .0125 * np.clip(1 - np.abs(u) / .60, 0, 1) ** 1.4 * np.clip(1 - np.abs(v - .5) / .5, 0, 1) ** 1.2
    tall = kit.pick(46, 62, 66)
    parts += R.lame(lambda q: -tall - 5 * (1 - np.abs(q)), lambda q: tall + 5 * (1 - np.abs(q)), 0, half, kit.pick(13, 5, 3), kit.pick(8, 3, 2), wide=.88, relief=None if kit.far else form, rims={'top': ('roll', .0015), 'foot': ('roll', .0015)}).parts
    if kit.far:
        return parts
    s = R.sign
    reach = np.array(HEART if kit.near else HEART[::2]) * [1, k]
    W = R.wing(s, reach, .0022 * k, half, kit.pick(29, 9, 0), kit.pick(4, 2, 0), flare=.0035 * k, inner=1 if kit.near else False, bare=('foot', 'top'), start=.02)
    parts += W.parts + ([ring_rim(W, 'foot', .0015)] if kit.near else [])
    if kit.near:
        c, n = W.p[0].mean(0), unit(R.across * s)
        w = W.W[:1]
        parts.append(heads(c[None] + n * .0004, n[None], .0125, w, 'gilt', 12, .62, rings=2))
        q = np.radians([115, 180, 245])
        p = c - np.cos(q)[:, None] * R.face * -.029 * k + np.sin(q)[:, None] * R.up * .029 * k
        parts.append(heads(p + n * .0026, np.tile(n, (3, 1)), .0022, np.tile(w, (3, 1)), 'steel', 5))
    return parts


def forearm(kit, t):
    S = Sleeve(kit.of(t + 'Forearm'), square=2.05)
    S.front, S.back, S.left, S.right = (keyed(TAPER, S.ys / kit.k, True) * kit.k for _ in range(4))
    return S


def lower(kit, side, t):
    """The vambrace: a closed tube of two halves, cut low within the elbow, its end in the gauntlet's cuff."""
    k = kit.k
    S = forearm(kit, t)
    S.drawn_in(.02 * k, .06 * k, .12)
    top = lambda a: .054 + .036 * np.clip(np.cos(r_(a)), 0, 1) ** 1.5 + .023 * np.clip(-np.cos(r_(a)), 0, 1) + .005 * np.abs(np.sin(r_(a)))
    P = tube_plate(kit, S, side, top, .213, -90, 270, lambda a, v: .0040 - .0022 * smooth(.3, 0, v), B[t + 'Forearm'], kit.pick(7, 3, 2), kit.pick(np.linspace(-90, 270, 21)[:-1], 6, 4), None, wrap=True, bare=('top', 'foot'))
    parts = P.parts
    if kit.near:
        w = np.tile(P.W[0], (P.cols, 1))
        for e, r in ((0, .0022), (-1, .0018)):
            parts.append(border(tube(P.p[e] + P.n[e] * .0006, r, w, 'steel', 3, True, up=P.n[e])))
        parts += hinge(kit, P, 8, 1.4, 4.8) + seam(kit, P, 18)
        a = np.linspace(-140, -40, 5)
        for y in (.110, .178):
            p = S.point(np.full(5, y * k), turned(r_(a), side), .0070 * k)
            n = unit(S.outward(p))
            W = np.tile(P.W[0], (5, 1))
            parts += [strap(p, n, .011, W, thick=.002)] + buckle(p[2] + n[2] * .0012, p[3] - p[1], n[2], .013, W[0])
    return parts


def sleeves(kit, side, t):
    """Mail from the shoulder over the elbow; the cotte's cloth from there to the wrist."""
    k = kit.k
    long = kit.body.lengths['upperArm']
    if kit.far:
        return []
    cols = kit.pick(19, 7, 0)
    u = np.linspace(-1, 1, cols)
    F = forearm(kit, t)
    G, W, zones = [], [], []
    q = kit.pick(np.concatenate([[-46, -30, -14, 4, 24, 44, 62, 78, 92, 106], np.linspace(125, 90 + (long / k - .048) / LONG, 5)]), [-46, 45, 175, 255], [-46, 90, 250])
    q = np.asarray(q, float)
    s = np.clip((q - 90) * LONG, 0, None)
    for x, d in zip(q, s):
        fold = .0012 * np.sin(u * 10 + x * .11) * (x > 100) if kit.near else 0
        G.append(tube_at(kit, side, t, u, x, kit.pick(CLOTH, CLOTH - .004, CLOTH - .004) - .003 * (x < 70) - .0030 * float(smooth(180, 240, x)) + fold))
        W.append(weigh(kit, t, np.full(cols, x)))
    # through the elbow: its turn shared as the couter's lames share it
    # (azimuths on the forearm's own frame: u -1 is the body's side, -.5 the front)
    az = turned((u + .5) * np.pi, side)
    y = np.array(kit.pick([-.030, -.012, .006, .024, .042, .060, .075, .12, .234], [0.0, .05, .10], [.02, .22])) * k
    share = lambda v: np.clip((v / k + .045) / .090, 0, 1) * 4
    mixes = [kit.mix(t + 'UpperArm', t + 'Forearm', x) for x in (ELBOW if kit.near else (0, .5, .5, .5, 1) if kit.crowd else (0, 0, 0, 1, 1))]
    for v in y:
        fold = .0011 * np.sin(u * 13 + v * 160) if kit.near else 0
        r = F.radius(np.full(cols, max(v, -.02 * k)), az, (kit.pick(-.0022, -.006, -.006) - .0030 * float(smooth(.05, .02, v / k))) * k + fold)
        G.append(F.limb.world(np.full(cols, v), az, r))
        w = np.zeros((cols, kit.bones))
        x = float(share(v))
        for i, b in enumerate(mixes):
            w[:, b] += max(0, 1 - abs(x - i))
        W.append(w / w.sum(1, keepdims=True))
    G = np.array(G)
    # (the upper arm's last rings and the forearm's first meet as one tube: the same places round)
    n = (G - G.mean(1, keepdims=True)).reshape(-1, 3)
    W = np.concatenate([np.pad(w, ((0, 0), (0, kit.bones - w.shape[1]))) for w in W])
    m = face_out(sheet(G.reshape(-1, 3), len(G), cols, W, 'mail'), n)
    m.uv[:, 0] = np.tile(u, len(G)) * .180
    row = np.repeat(np.arange(len(G) - 1), (cols - 1) * 2)
    last = len(q) + kit.pick(6, 2, 1) - 1
    m.zone = np.where(row < last, 'mail', 'cloth_dark').astype(object)
    if kit.crowd:                  # (what lies all under the cannon is left out)
        m = m.keep(row != 2)
    parts = [m.keep(m.zone == 'mail'), m.keep(m.zone != 'mail')]
    if kit.near:                   # the mail's edge hangs a little off the cloth
        e = G[last]
        nn = unit(e - e.mean(0))
        parts.append(border(tube(e + nn * .0012, .0026, W[last * cols:(last + 1) * cols], 'mail', 4, up=nn)))
        # the cotte's cuff, rolled at the wrist
    return parts


def build(kit):
    parts = []
    for side, t in ((1, 'l'), (-1, 'r')):
        parts += [Mesh.join(cannon(kit, side, t) + couter(kit, side, t) + lower(kit, side, t)).named(t + 'Arm')] + [m.named('sleeves') for m in sleeves(kit, side, t)]
    return Mesh.join(parts)
