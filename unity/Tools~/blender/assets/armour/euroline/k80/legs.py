"""The leg: the cuisse in an upper and a lower plate, open behind the thigh; the poleyn with a lame above and below it and its side wing; the closed greave."""
import numpy as np
from .arms import WING, tube_plate, turned
from core import B, Mesh, keyed, smooth
from joint import Round, Sleeve
from plates import Plate, border, buckle, flutes, strap

r_ = np.radians
OVER = .0070                      # the cuisse over the hose


def ease(S, k, front, sides, back=None):
    """The plate's own line down the limb: what is under it before and beside is not drawn; behind it keeps off the flesh."""
    y = S.ys / k
    S.front, S.back = keyed(front, y, True) * k, np.maximum(S.back, keyed(back or front, y, True) * k * .98)
    S.left, S.right = (keyed(sides, y, True) * k for r in (S.left, S.right))
    return S


def thigh(kit, side, t):
    k, bone = kit.k, B[t + 'Thigh']
    S = ease(Sleeve(kit.of(t + 'Thigh')), k, [(0, .088), (.12, .0985), (.20, .0965), (.30, .0780), (.36, .0640), (.43, .0560)], [(0, .068), (.12, .0745), (.20, .0730), (.30, .0590), (.36, .0510), (.43, .0480)])
    # its upper edge: high over the outside of the hip, low in the groin
    top = lambda a: keyed([(-100, .152), (-70, .148), (-30, .122), (10, .092), (50, .066), (90, .050), (130, .058), (160, .070)], a, True)
    band = lambda a: .232 - .012 * np.cos(r_(a))
    if not kit.near:
        if kit.far:
            return tube_plate(kit, S, side, top, .388, -88, 142, .024, bone, 2, 5).parts
        return tube_plate(kit, S, side, top, band, -88, 142, OVER + .003, bone, [0, .82, 1], 7, band={'foot': 1}).parts + tube_plate(kit, S, side, .222, .388, -88, 142, OVER, bone, 3, 7).parts
    # five narrow plates riveted close, an edge to each
    v = np.sort(np.concatenate([[0], *[[q - .004, q + .012] for q in (.17, .34, .51, .68, .85)], [1.0]]))
    steps = lambda a, x: OVER + .0082 - .0011 * np.searchsorted([.17, .34, .51, .68, .85], x, side='right') + .0012 * ((x % .17) / .17) * (x < .85)
    cols = np.array([-100, -84, -66, -48, -30, -13, 0, 13, 30, 48, 66, 84, 102, 120, 137, 152.0])
    P = tube_plate(kit, S, side, top, band, 0, 0, steps, bone, v, cols, lambda a, x: .0065 * np.clip(1 - np.abs(a) / 22, 0, 1) ** 1.3, rims={'foot': ('rope', .0038), 'top': ('roll', .0026), 'left': ('roll', .0020), 'right': ('roll', .0020)}, band={'foot': 1})
    P.rivets([(r, c) for r in (1, 3, 5, 7, 9) for c in (1.6,)], .0030)
    P.rivets([(.5, c) for c in (2.5, 4.5, 8.5, 10.5, 12.5)], .0030)
    # the lower plate, two sprays of flutes drawn together down to the middle over the knee (photograph 13)
    spray = lambda a, x: flutes(np.where((np.abs(a) > 14) & (np.abs(a) < 88), (np.abs(a) - 24) / 15, np.nan), .0088, .9) * smooth(.04, .16, x) * (1 - smooth(.70, .95, x)) + .0065 * np.clip(1 - np.abs(a) / 14, 0, 1) ** 1.3
    c = np.array([-96, -84, -76.5, -69, -61.5, -54, -46.5, -39, -31.5, -24, -12, 0, 12, 24, 31.5, 39, 46.5, 54, 61.5, 69, 76.5, 84, 100, 120, 142.0])

    def f(a, v):
        y = band(a) - .012 + (.398 - .012 * (1 - np.clip(np.cos(r_(a)), 0, 1)) - band(a) + .012) * v
        return S.point(y * k, turned(r_(a * (1 - .50 * v * (1 - smooth(40, 110, np.abs(a))))), side), OVER * k)
    Q = Plate(kit, f, c[None], np.array([0, .10, .22, .40, .58, .74, .9, 1])[:, None], S.outward, bone, relief=spray, step=(.6, 4e-3), rims={'left': ('roll', .0020), 'right': ('roll', .0020)})
    parts = P.parts + Q.parts
    # the plate over its end, drawn up to a point as the one under the knee is drawn down
    c = np.array([-76, -57, -38, -19, 0, 19, 38, 57, 76.0])
    crown = lambda a: .338 - .044 * np.clip(1 - np.abs(a) / 88, 0, 1) ** 1.15
    chev = lambda a, v: .0065 * np.clip(1 - np.abs(a) / 18, 0, 1) ** 1.3 + flutes(v * 2 + .5, .0034, .9) * smooth(1, .8, v)
    G = tube_plate(kit, S, side, crown, lambda a: .383 + .010 * np.clip(np.cos(r_(a)), 0, 1), 0, 0, OVER + .0052, bone, 5, c, chev, rims={'top': ('roll', .0016), 'left': ('roll', .0013), 'right': ('roll', .0013)}, bare=('foot',))
    G.rivets([(.6, 1.2), (.6, 6.8), (.9, 4)], .0036)
    parts += G.parts
    a = np.linspace(148, 258, 7)
    for y in (.175, .335):                # its straps behind the thigh
        p = S.point(np.full(7, y * k), turned(r_(a), side), (OVER - .002) * k)
        n = S.outward(p)
        n /= np.linalg.norm(n, axis=1, keepdims=True)
        W = np.tile(P.W[0], (7, 1))
        parts += [strap(p, n, .018, W)] + buckle(p[2] + n[2] * .0014, p[3] - p[1], n[2], .021, W[0])
    return parts


def round_of(kit, side, t):
    """The round the poleyn's plates share."""
    k = kit.k
    H, S = kit.body.bind[B[t + 'Thigh']], kit.body.bind[B[t + 'Shin']]
    L = kit.of(t + 'Shin')
    R = Round(kit, S[:3, 3], H[:3, 0] + S[:3, 0], -(H[:3, 1] + S[:3, 1]), .0660 * k, np.array([(-85, .070), (-55, .0620), (-25, .053), (0, .054), (30, .063), (60, .077), (85, .086)]) * [1, k], square=2.5)
    R.sign = 1 if R.across[2] * side > 0 else -1
    middle = L.world(np.array([0.0]), np.array([0.0]), np.array([0.0]))[0]
    R.middle = float((middle - R.at) @ R.across)
    return R


def knee(kit, side, t):
    k, R = kit.k, round_of(kit, side, t)
    up, low = t + 'Thigh', t + 'Shin'
    parts = []
    half = B[low] if kit.far else kit.mix(up, low, .5)
    if kit.near:
        cusp = lambda e, d: (lambda q: e + d * np.exp(-(q / .10) ** 2) + .5 * d * np.cos(q * 8) * (1 - np.abs(q)))
        keel = lambda u, v: .0030 * np.clip(1 - np.abs(u) / .10, 0, 1) ** 1.2
        # (above, over the cuisse's end; below, over the greave's)
        parts += R.lame(26, cusp(68, 5), -.0026 * k, kit.mix(up, low, .25), 13, 3, wide=.93, relief=keel, rims={'top': ('roll', .0015)}).parts
        parts += R.lame(cusp(-78, -7), -26, -.0026 * k, kit.mix(up, low, .75), 13, 4, wide=.93, relief=keel, rims={'foot': ('roll', .0015)}).parts
    # the cop: a blunt point before, pinched above and below
    form = lambda u, v: .0075 * np.exp(-((v - .5) / .20) ** 2) * np.clip(1 - np.abs(u) / .62, 0, 1) - .0030 * np.exp(-((np.abs(v - .5) - .36) / .09) ** 2) * np.clip(1 - np.abs(u) / .9, 0, 1) + .0035 * np.clip(1 - np.abs(u) / .09, 0, 1) ** 1.2
    tall = kit.pick(40, 68, 70)
    P = R.lame(lambda q: -tall - 5 * (1 - np.abs(q)), lambda q: tall + 5 * (1 - np.abs(q)), 0, half, kit.pick(15, 5, 3), kit.pick(9, 3, 2), wide=.91, relief=form if kit.near else None if kit.crowd else (lambda u, v: .012 + 0 * u), rims={'top': ('roll', .0022), 'foot': ('roll', .0022)})
    P.rivets([(4, 1), (4, 13)], .0036)
    parts += P.parts
    if kit.far:
        return parts
    reach = np.array([(0, .070), (20, .058), (42, .068), (65, .064), (90, .050), (125, .042), (155, .040), (180, .042), (205, .040), (235, .042), (270, .050), (295, .064), (318, .068), (340, .058), (360, .070)]) * [1, k]
    for s, size in ((R.sign, 1.0), (-R.sign, .62)) if kit.near else ((R.sign, 1.0),):
        fl = (lambda u, v: flutes(u / 24.0, .0036 * (s == R.sign), .9) * smooth(.25, .6, v) * (1 - smooth(.88, 1, v)) * (np.abs((u + 180) % 360 - 180) < 100)) if kit.near else None
        r = (reach if kit.near else reach[::3]) * [1, size]
        parts += R.wing(s, r, .0012 * k, half, kit.pick(30 if s == R.sign else 15, 5, 0), kit.pick(4 if s == R.sign else 3, 2, 0), flare=(.014 if s == R.sign else .004) * k, relief=fl, start=.02, rims={'foot': ('roll', .0024)}).parts
    if kit.near:
        # a strap behind the knee
        a = np.linspace(-70, 70, 6)
        c = R.at + R.across * R.middle - R.face * (.012 * k + float((R.at - kit.of(low).world(np.array([0.0]), np.array([0.0]), np.array([0.0]))[0]) @ R.face))
        back = -R.face
        p = np.array([c + back * .066 * k * np.cos(r_(q)) + R.across * .061 * k * np.sin(r_(q)) for q in a])
        n = np.array([back * np.cos(r_(q)) + R.across * np.sin(r_(q)) for q in a])
        parts += [strap(p, n, .016, np.tile(P.W[0], (6, 1)))]
    return parts


def greave(kit, side, t):
    k = kit.k
    S = ease(Sleeve(kit.of(t + 'Shin')), k, [(0, .054), (.06, .0530), (.14, .0525), (.22, .0480), (.30, .0405), (.35, .0365), (.40, .0405), (.43, .046)],
             [(0, .0455), (.06, .0500), (.13, .0575), (.20, .0530), (.28, .0395), (.345, .0305), (.40, .0345), (.43, .037)], [(0, .054), (.06, .0580), (.13, .0640), (.20, .0590), (.28, .0440), (.345, .0350), (.40, .0410), (.43, .046)])
    top = lambda a: .046 + .034 * np.clip(-np.cos(r_(a)), 0, 1)
    # its foot: arched over the instep, down behind the ankles
    foot = lambda a: .366 + .046 * (1 - np.clip(np.cos(r_(a)), 0, 1) ** .7) + .006 * np.clip(-np.cos(r_(a)), 0, 1) ** 1.5
    keel = lambda a, v: .0095 * np.clip(1 - np.abs((a + 180) % 360 - 180) / 30, 0, 1) ** 1.3 * (1 - .4 * v)
    cols = kit.pick(np.concatenate([[0, 13, 30], np.arange(48, 320, 18.0), [330, 347]]), 6, 4)
    P = tube_plate(kit, S, side, top, foot, 0, 360, kit.pick(.0075, .0170, .0270), B[t + 'Shin'], kit.pick(10, 4, 3), cols, keel if kit.near else None, wrap=True)
    parts = P.parts
    if kit.near:
        from shapes import tube
        from .trunk import pierced
        # the plate that runs down from the knee over the greave's front to a point, fluted in chevrons, openwork under it (photograph 15)
        c = np.array([-72, -54, -36, -18, 0, 18, 36, 54, 72.0])
        point = lambda a: .072 + .058 * np.clip(1 - np.abs(a) / 84, 0, 1) ** 1.15
        chev = lambda a, v: .0060 * np.clip(1 - np.abs(a) / 26, 0, 1) ** 1.3 + flutes(v * 4, .0040, .9) * smooth(0, .15, v)
        G = tube_plate(kit, S, side, lambda a: .040 + .012 * np.cos(r_(a)), point, 0, 0, .0135, B[t + 'Shin'], np.sort(np.concatenate([np.arange(9) / 8])), c, chev, rims={'foot': ('roll', .0018), 'left': ('roll', .0015), 'right': ('roll', .0015)}, bare=('top',))
        G.rivets([(6.3, 4)], .0042)
        parts += G.parts
        n = P.n[4, 0]
        parts += pierced(S.point(np.array([.146 * k]), np.array([0.0]), .0175 * k)[0], n, [0, -1, 0], .014, P.W[0])
        for e, r in (('top', .0022), ('foot', .0022)):
            p, n, W, _ = P.edge(e)
            parts.append(border(tube(p + n * .0006, r, W, 'steel', 3, True, up=n)))
        # the seam of its two halves inside and outside, hinges without, buckles within
        for c in (5, 15):
            parts.append(tube(P.p[:, c] + P.n[:, c] * .0002, .0013, P.W.reshape(P.rows, P.cols, -1)[:, c], 'steel_dark', 3, up=P.n[:, c]))
        P.rivets([(r + d, c + e) for r in (2.3, 6.2) for c in (5, 15) for d in (-.3, .3) for e in (-.45, .45)], .0024)
    return parts


def build(kit):
    return Mesh.join([Mesh.join(thigh(kit, side, t) + knee(kit, side, t) + greave(kit, side, t)).named(t + 'Leg') for side, t in ((1, 'l'), (-1, 'r'))])
