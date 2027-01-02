"""The leg: a plain rounded cuisse over the front and the outside of the thigh, two narrow lames at its foot, the poleyn with its small wing, and the closed
greave. Behind, down to the greave, there is only his hose and the straps."""
import numpy as np
from around import tube_plate, turned
from core import B, Mesh, keyed, smooth, unit
from joint import Round, Sleeve
from plates import border, buckle, strap
from fittings import heads, ring_rim, rivets, shadow
from shapes import face_out, sheet, tube

r_ = np.radians
OVER = .0050                      # the cuisse over the hose


def ease(S, k, front, sides, back=None):
    """The plate's own line down the limb: what is under it before and beside is not drawn; behind it keeps off the flesh."""
    y = S.ys / k
    S.front, S.back = keyed(front, y, True) * k, np.maximum(S.back, keyed(back or front, y, True) * k * .98)
    S.left, S.right = (keyed(sides, y, True) * k for _ in range(2))
    return S


FRONT = [(0, .088), (.12, .0985), (.20, .0965), (.30, .0800), (.36, .0665), (.43, .0560)]
SIDES = [(0, .060), (.12, .0625), (.20, .0625), (.30, .0580), (.36, .0525), (.43, .0480)]
FROM, TO = -88, 140               # how far round it goes: inside, outside


def thigh(kit, side, t):
    k, bone = kit.k, B[t + 'Thigh']
    S = ease(Sleeve(kit.of(t + 'Thigh')), k, FRONT, SIDES)
    # its upper edge under the mail skirt: high outside, lower to the fork
    top = lambda a: keyed([(-100, .196), (-60, .186), (-10, .170), (40, .160), (90, .158), (130, .168), (150, .176)], a, True)
    if not kit.near:
        return tube_plate(kit, S, side, top, .388, FROM, TO, kit.pick(0, OVER + .003, .020), bone, 3, kit.pick(0, 6, 4)).parts
    end = lambda a: .272 + .004 * np.cos(r_(a) * 2)
    cols = np.array([-92, -76, -54, -32, -14, 0, 14, 32, 54, 76, 98, 120, 143.0])
    # the least keel down the front
    keel = lambda a, x: .0030 * np.clip(1 - np.abs(a) / 26, 0, 1) ** 1.6
    P = tube_plate(kit, S, side, top, end, 0, 0, OVER + .0034, bone, 6, cols, keel, thick=.0021, rims={'left': ('roll', .0020), 'right': ('roll', .0020)})
    parts = P.parts
    # three broad lames to the knee, each under the one above
    wave = lambda a: .004 * np.cos(r_(a) * 2)
    for y0, y1, over, edge in ((.262, .310, .0022, .272), (.300, .347, .0011, .310), (.337, .388, 0.0, .347)):
        rows = np.array([0, edge - .0006 - y0, edge + .0016 - y0, y1 - y0]) / (y1 - y0)
        Q = tube_plate(kit, S, side, lambda a, y=y0: y + wave(a), lambda a, y=y1: y + wave(a), 0, 0, OVER + over, bone, rows, cols, keel, thick=.0021, rims={'left': ('roll', .0014), 'right': ('roll', .0014)}, bare=('top',))
        shadow(Q, 1)
        rivets(Q, [(2.4, .8), (2.4, 11.2)], .0028, 'steel', 6)
        parts += Q.parts
    rivets(P, [(4.3, .8), (4.3, 11.2), (.6, 3), (.6, 8)], .0028, 'steel', 6)
    a = np.linspace(136, 262, 6)
    for y in (.205, .290):               # its straps behind the thigh, over the hose
        p = S.point(np.full(6, y * k), turned(r_(a), side), (OVER + .001) * k)
        n = unit(S.outward(p))
        W = np.tile(P.W[0], (6, 1))
        parts += [strap(p, n, .020, W, thick=.003)] + buckle(p[2] + n[2] * .0016, p[3] - p[1], n[2], .023, W[0])
    return parts


def round_of(kit, side, t):
    """The round the poleyn's plates share."""
    k = kit.k
    H, S = kit.body.bind[B[t + 'Thigh']], kit.body.bind[B[t + 'Shin']]
    L = kit.of(t + 'Shin')
    R = Round(kit, S[:3, 3], H[:3, 0] + S[:3, 0], -(H[:3, 1] + S[:3, 1]), .0655 * k, np.array([(-85, .070), (-55, .0620), (-25, .054), (0, .055), (30, .063), (60, .077), (85, .086)]) * [1, k], square=2.45)
    R.sign = 1 if R.across[2] * side > 0 else -1
    middle = L.world(np.array([0.0]), np.array([0.0]), np.array([0.0]))[0]
    R.middle = float((middle - R.at) @ R.across)
    return R


# the small round wing outside the knee
WING = np.array([(0, .054), (25, .056), (50, .055), (75, .051), (100, .046), (140, .040), (180, .038), (220, .040), (260, .046), (285, .051), (310, .055), (335, .056), (360, .054)])


def knee(kit, side, t):
    k, R = kit.k, round_of(kit, side, t)
    up, low = t + 'Thigh', t + 'Shin'
    parts = []
    half = B[low] if kit.far else kit.mix(up, low, .5)
    if kit.near:
        for a, b, share, n in ((26, 70, .25, 3), (-80, -26, .75, 4)):
            P = R.lame(a, b, -.0028 * k, kit.mix(up, low, share), 13, n, wide=.91, rims={'top' if a > 0 else 'foot': ('roll', .0014)}, bare=('foot' if a > 0 else 'top',))
            rivets(P, [(1.0, 1.0), (1.0, 11.0)], .0026, 'steel', 6)
            parts += P.parts
    form = lambda u, v: .0085 * np.exp(-((v - .5) / .22) ** 2) * np.clip(1 - np.abs(u) / .70, 0, 1) + .0020 * np.clip(1 - np.abs(u) / .10, 0, 1) ** 1.2
    tall = kit.pick(40, 68, 70)
    P = R.lame(lambda q: -tall - 5 * (1 - np.abs(q)), lambda q: tall + 5 * (1 - np.abs(q)), 0, half, kit.pick(13, 5, 3), kit.pick(8, 3, 2), wide=.90, relief=form if kit.near else None if kit.crowd else (lambda u, v: .012 + 0 * u), rims={'top': ('roll', .0018), 'foot': ('roll', .0018)})
    parts += P.parts
    if kit.far:
        return parts
    r = (WING if kit.near else WING[::3]) * [1, k]
    W = R.wing(R.sign, r, .0014 * k, half, kit.pick(26, 5, 0), kit.pick(4, 2, 0), flare=.006 * k, start=.02, bare=('foot', 'top'), inner=1 if kit.near else False)
    parts += W.parts + ([ring_rim(W, 'foot', .0016)] if kit.near else [])
    if kit.near:
        c, n = W.p[0].mean(0), unit(R.across * R.sign)
        parts.append(heads(c[None] + n * .0004, n[None], .0095, W.W[:1], 'gilt', 10, .55, rings=2))
        a = np.linspace(-70, 70, 6)          # its strap behind the knee
        m = kit.of(low).world(np.array([0.0]), np.array([0.0]), np.array([0.0]))[0]
        c = R.at + R.across * R.middle - R.face * (.012 * k + float((R.at - m) @ R.face))
        p = np.array([c - R.face * .066 * k * np.cos(r_(q)) + R.across * .061 * k * np.sin(r_(q)) for q in a])
        n = np.array([-R.face * np.cos(r_(q)) + R.across * np.sin(r_(q)) for q in a])
        parts.append(strap(p, n, .016, np.tile(P.W[0], (6, 1))))
    return parts


def greave(kit, side, t):
    k = kit.k
    S = ease(Sleeve(kit.of(t + 'Shin')), k, [(0, .054), (.06, .0530), (.14, .0525), (.22, .0480), (.30, .0405), (.35, .0365), (.40, .0405), (.43, .046)],
             [(0, .0455), (.06, .0500), (.13, .0575), (.20, .0530), (.28, .0395), (.345, .0305), (.40, .0345), (.43, .037)], [(0, .054), (.06, .0580), (.13, .0640), (.20, .0590), (.28, .0440), (.345, .0350), (.40, .0410), (.43, .046)])
    top = lambda a: .046 + .026 * np.clip(-np.cos(r_(a)), 0, 1)
    foot = lambda a: .366 + .046 * (1 - np.clip(np.cos(r_(a)), 0, 1) ** .7) + .006 * np.clip(-np.cos(r_(a)), 0, 1) ** 1.5
    keel = lambda a, v: .0045 * np.clip(1 - np.abs((a + 180) % 360 - 180) / 34, 0, 1) ** 1.5 * (1 - .4 * v)
    cols = kit.pick(np.concatenate([[0, 14, 34], np.arange(56, 310, 22.6), [326, 346]]), 6, 4)
    P = tube_plate(kit, S, side, top, foot, 0, 360, kit.pick(.0075, .0140, .0220), B[t + 'Shin'], kit.pick(9, 4, 2), cols, keel if kit.near else None, wrap=True, bare=('top', 'foot') if kit.near else ())
    parts = P.parts
    if kit.near:
        from arms import hinge, seam
        for e in (0, -1):
            parts.append(border(tube(P.p[e] + P.n[e] * .0006, .0022, np.tile(P.W[0], (P.cols, 1)), 'steel', 3, True, up=P.n[e])))
        parts += hinge(kit, P, 5, 1.2, 3.2) + hinge(kit, P, 5, 4.8, 6.6) + seam(kit, P, 13)
    return parts


def hose(kit, side, t):
    """His padded hose behind the plates, from under the mail to within the greave: the kit's own, so that it is whole behind the knee and inside the plates' lines."""
    k = kit.k
    H, S = Sleeve(kit.of(t + 'Thigh')), Sleeve(kit.of(t + 'Shin'))
    long = kit.body.lengths['thigh']
    a = np.radians(np.linspace(0, 360, kit.pick(13, 7, 5)))          # (0 the front, 90 outside)
    az = turned(a, side)
    lead = np.clip(np.cos(a - .45), 0, 1)                            # before and outside he is under steel
    G, W = [], []
    mixes = [kit.mix(t + 'Thigh', t + 'Shin', q) for q in ((0, .25, .5, .75, 1) if kit.near else (0, .5, .5, .5, 1) if kit.crowd else (0, 0, 0, 1, 1))]
    ys = kit.pick([.10, .19, .26, .32, .36, .395, .427, .45, .475, .505, .54], [.10, .30, .427, .52], [.20, .40, .53])
    for y in ys:
        x = float(np.clip((y - .427 + .050) / .100, 0, 1)) * 4
        w = np.zeros((len(a), kit.bones))
        for i, m in enumerate(mixes):
            w[:, m] += max(0, 1 - abs(x - i))
        if y <= .427:
            r = H.radius(np.full(len(a), y * k), az) - .0015 * k
            # (within the cuisse's own oval, but full behind)
            deep = np.where(np.cos(a) > 0, keyed(FRONT, y, True) - .010, keyed([(.10, .088), (.20, .084), (.30, .069), (.36, .061), (.43, .057)], y))
            wide = keyed(SIDES, y, True) - .0025
            r = np.minimum(r, ((np.abs(np.cos(a)) / deep) ** 2.1 + (np.abs(np.sin(a)) / wide) ** 2.1) ** (-1 / 2.1) * k)
            G.append(H.limb.world(np.full(len(a), y * k), az, r))
        else:
            r = np.minimum(S.radius(np.full(len(a), y * k - long), az), keyed([(.427, .058), (.47, .0545), (.50, .0525), (.55, .051)], y) * k) * (1 - .06 * lead)
            G.append(S.limb.world(np.full(len(a), y * k - long), az, r))
        W.append(w / w.sum(1, keepdims=True))
    G = np.array(G)
    m = face_out(sheet(G.reshape(-1, 3), len(G), len(a), np.concatenate(W), 'cloth_dark'), (G - G.mean(1, keepdims=True)).reshape(-1, 3))
    # (what is always under the cuisse is left out)
    q = np.tile(np.repeat((a[:-1] + a[1:]) / 2, 2), len(G) - 1)
    row = np.repeat(np.arange(len(G) - 1), (len(a) - 1) * 2)
    return [m.keep(~((np.cos(q - r_(20)) > .55) & (np.array(ys)[row] > .15) & (np.array(ys)[row] < .33)))]


def build(kit):
    return Mesh.join([Mesh.join(thigh(kit, side, t) + knee(kit, side, t) + greave(kit, side, t) + hose(kit, side, t)).named(t + 'Leg') for side, t in ((1, 'l'), (-1, 'r'))])
