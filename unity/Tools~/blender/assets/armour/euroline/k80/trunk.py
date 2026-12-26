"""The trunk: breastplate with its two-stepped plackart, sharp down the middle and drawn in to the waist; backplate; the collar plate under both; the
waist strap; the hooped fauld and culet. All of it rigid: the man's trunk only twists (rig.js), so the hoops share the twist, and the fauld's two
lowest front hoops tip up together with a raised thigh, as they slide on their leathers."""
import numpy as np
import hang
from around import between, grid, mirrored, oval, put, s_at, wrap
from core import B, Mesh, apply, keyed, smooth, unit, weights
from hang import Capsule
from plates import Held, Plate, border, buckle, flutes, strap
import shells
from shapes import face_out, sheet, tube

r_ = np.radians
WAIST = 1.074
# The harness's own outline from the hips to the breast, over the arming clothes: how far before, behind and to each side of the middle.
LINE = [(.80, .140, .174, .196), (.90, .139, .168, .182), (.95, .137, .160, .1715), (1.00, .112, .124, .1360), (1.04, .0890, .0905, .1050), (WAIST, .0800, .0750, .0880),
        (1.11, .0935, .0800, .0975), (1.15, .1210, .095, .1230), (1.20, .1480, .115, .1510), (1.24, .1545, .128, .1550), (1.28, .1510, .134, .1520), (1.32, .1380, .134, .1430), (1.36, .1180, .129, .1310), (1.40, .0950, .119, .1160), (1.45, .07, .10, .09)]
COLLAR = .0935                    # the hole the bevor stands in, round the neck's joint


def body(kit):
    """The kit with this harness's own trunk (the family's is the mail shirt's)."""
    if 'shell k80' not in kit.limb:
        kit.limb['shell k80'] = shells.Shell(kit, LINE, 2.25, .80)
    return kit.limb['shell k80']


def shape(kit):
    return body(kit).trunk


def outward(kit):
    c = np.array([shape(kit).x0, 1.12 * kit.k, 0])
    return lambda p: (p - c) * [1, .35, 1]


KEEL = .013


def keel(phi, high=KEEL, wide=.42):
    return high * np.clip(1 - np.abs(wrap(phi)) / wide, 0, 1) ** 1.35


def side_of(y):
    """How far round the breastplate runs at a height: to the side seam, then in along the armhole."""
    return r_(keyed([(1.0, 97), (1.150, 97), (1.185, 82), (1.215, 70), (1.25, 62), (1.30, 57), (1.36, 55), (1.42, 52)], y, True))


def back_of(y):
    return r_(keyed([(1.0, 87), (1.165, 87), (1.20, 72), (1.24, 58), (1.30, 50), (1.38, 45), (1.45, 42)], y, True))


def lozenge(c, n, up, high, wide, w, zone='gilt', rise=.0030):
    """A small raised plate with a scalloped edge, lying on another."""
    n = unit(n)
    up = unit(np.asarray(up, float) - n * (n @ up))
    s = np.cross(up, n)
    t = np.arange(14) * np.pi / 7
    r = 1 + .10 * np.cos(7 * t)
    ring = c + (np.cos(t) * r)[:, None] * up * high + (np.sin(t) * r)[:, None] * s * wide
    v = np.concatenate([ring - n * .001, c + (ring - c) * .84 + n * rise, (c + n * rise)[None]])
    f = [[i, (i + 1) % 14, 14 + i] for i in range(14)] + [[(i + 1) % 14, 14 + (i + 1) % 14, 14 + i] for i in range(14)] + [[14 + i, 14 + (i + 1) % 14, 28] for i in range(14)]
    return [border(face_out(Mesh(v, f, np.tile(w, (29, 1)), zone), np.tile(n, (29, 1))))]


def pierced(c, n, up, size, w):
    """Openwork cut in a plate's edge, a leaf of three: dark, a hair over the steel."""
    n = unit(n)
    up = unit(np.asarray(up, float) - n * (n @ up))
    s = np.cross(up, n)
    out = []
    for a, long in ((0, 1.25), (1.25, .95), (-1.25, .95)):
        d = up * np.cos(a) + s * np.sin(a)
        e = np.cross(d, n)
        v = np.array([c + d * size * .12, c + d * size * long * .62 + e * size * .26, c + d * size * long, c + d * size * long * .62 - e * size * .26]) + n * .0007
        out.append(border(face_out(Mesh(v, [[0, 1, 2], [0, 2, 3]], np.tile(w, (4, 1)), 'steel_dark'), np.tile(n, (4, 1)))))
    return out


def breast(kit):
    near = kit.near
    u = mirrored(kit.pick([0, .06, .16, .30, .52, .58, .635, .69, .745, .80, .855, .91, .96, 1.0], [0, .3, .65, 1], [0, 1]))
    a = np.abs(u)
    foot = np.full(u.shape, WAIST - .006)
    low = 1.125 + .128 * (1 - a) ** 2.1 + .014 * np.exp(-a / .06)
    high = 1.152 + .130 * (1 - a) ** 1.8 + .018 * np.exp(-a / .06)
    # the neckline: a point at the middle, up along the collar to the shoulder's corner
    top = 1.322 + .084 * np.clip(a / .74, 0, 1) ** 1.05 - .004 * smooth(.86, 1, a)
    if near:
        lines = between(foot, low, 5) + between(low, high, 3) + between(high, top, 9)
        step = np.concatenate([np.full(5, .0062), np.full(3, .0031), np.zeros(9)])
        rise = np.concatenate([np.zeros(8), smooth(.12, .75, np.linspace(0, 1, 9))])
        ph = np.where((a > .52) & (a < .97), (a - .58) / .11, np.nan)
        fl = rise[:, None] * flutes(ph, .0072, .9)
    else:
        lines = between(foot, top, 3) if kit.far else between(foot, top - .017, 5) + [top]
        step, fl = np.zeros(len(lines)), 0
    phi, s = grid(body(kit), u, lines, side_of, 0.0)
    P = put(body(kit), phi, s, keel(phi) * .7 * kit.k + step[:, None] + fl, B['chest'], rims={'left': ('roll', .0052), 'right': ('roll', .0052), 'foot': ('rope', .0060), 'top': ('roll', .0014)}, band={'foot': 1} if not kit.far else None)
    if near:
        P.rivets([(4, 7), (4, 19), (7, 7), (7, 19)], .0036)
        # the hasp the bevor is held by, at the point of the neckline: a gilt plate, its staple and pin
        c, n, w = P.p[-2, 13], P.n[-2, 13], P.W[0]
        parts = P.parts
        parts += lozenge(c - [0, .012, 0] + n * .003, n, [0, 1, 0], .026, .017, w, 'gilt')
        q = np.array([c + n * .006 + d for d in ([0, .014, 0], [.002, -.004, 0], [.001, -.034, 0])])
        parts.append(tube(q, np.array([.0060, .0075, .0050]), np.tile(w, (3, 1)), 'steel', 4, squash=.6, up=np.tile(n, (3, 1))))
        for d in (-.004, -.020):
            parts.append(tube(np.array([c + n * .010 + [0, d, -.015], c + n * .012 + [0, d, .015]]), .0040, np.tile(w, (2, 1)), 'gilt', 5))
        # pierced leaves where the plackart's edges run out
        for r, k_ in ((4, 9), (4, 17), (7, 8), (7, 18)):
            parts += pierced(P.p[r, k_] + P.n[r, k_] * .0008 - [0, .014, 0], P.n[r, k_], [0, 1, 0], .010, w)
    return P.parts


def rest(kit):
    """The lance rest, high on his right breast: a gilt base with a scalloped edge and the hook that takes the lance, turned up."""
    if kit.far:
        return []
    T, k, a = shape(kit), kit.k, np.array([-r_(35)])
    s = s_at(body(kit), np.array([1.248]), a)
    c, n = T.point(s, a, .0040 * k)[0], T.normal(s, a)[0]
    w = np.zeros(kit.bones)
    w[B['chest']] = 1
    up = np.array([0, 1.0, 0])
    out = lozenge(c, n, up, .040 * k, .021 * k, w) if kit.near else []
    side = unit(np.cross(n, up))
    side = side if side[2] < 0 else -side              # (away from his middle)
    q = c + (np.array([[0, .002, 0], [.4, .012, -.002], [1.1, .028, -.004], [1.9, .040, .002], [2.4, .047, .014]]) * [.012, 1, 1] * k) @ np.array([side, n, up])
    W = np.tile(w, (5, 1))
    m = tube(q, np.array([.0100, .0085, .0085, .0095, .0080]) * k, W, 'gilt', kit.pick(6, 3, 0), squash=.55, up=np.tile(up, (5, 1)))
    out.append(m)
    if kit.near:
        out += [tube(np.array([c + side * .010 * k + n * .008 - up * .018 * k, c + side * .010 * k + n * .008 + up * .018 * k]), .0055, W[:2], 'steel', 6)]
    return out


def back(kit):
    u = mirrored(kit.pick([0, .10, .18, .26, .34, .42, .50, .58, .66, .74, .82, 1.0], [0, .5, 1], [0, 1]))
    a = np.abs(u)
    foot = np.full(u.shape, WAIST - .006)
    low = 1.120 + .070 * (1 - a) ** 1.3
    top = 1.418 - .014 * smooth(.55, 1, a) - .012 * np.exp(-(a / .3) ** 2)
    if kit.near:
        lines = between(foot, low, 4) + between(low, top, 9)
        step = np.concatenate([np.full(4, .0028), np.zeros(9)])
        t = np.concatenate([np.linspace(0, .3, 4), np.linspace(.3, 1, 9)])
        fan = flutes(np.where((a > .12) & (a < .88), (a - .18) / .16, np.nan), .0075, .9)[None] * (smooth(.02, .22, t) * (1 - smooth(.72, .95, t)))[:, None]
    else:
        lines = between(foot, top, kit.pick(0, 5, 3))
        step, fan = np.zeros(len(lines)), 0
    phi, s = grid(body(kit), u, lines, back_of, np.pi)
    return put(body(kit), phi, s, step[:, None] + fan - .0008, B['chest'], rims={'left': ('roll', .0032), 'right': ('roll', .0032), 'foot': ('rope', .0050), 'top': ('roll', .0014)}, band={'foot': 1} if kit.near else None).parts


def collar(kit):
    """Under breast and back: the plate round the neck's root, from the hole the bevor stands in out over the shoulders."""
    cols, rows, k = kit.pick(28, 10, 6), kit.pick(5, 3, 2), kit.k
    phi = np.linspace(0, 2 * np.pi, cols, endpoint=False)
    M, T = kit.body.bind[B['neck']], shape(kit)
    ring = apply(M, np.stack([np.cos(phi) * COLLAR, -.004 - .010 * np.cos(phi), np.sin(phi) * COLLAR], 1) * k)
    c = np.abs(np.sin(phi)) ** 1.5
    foot = T.point(s_at(body(kit), 1.300 + .102 * c + .040 * np.clip(-np.cos(phi), 0, 1), phi), phi, -.0045 * k)
    mid = T.point(s_at(body(kit), 1.395 + .012 * c, phi), phi, -.0045 * k)
    t = np.linspace(0, 1, rows)[:, None, None]
    g = foot * (1 - t) ** 2 + 2 * mid * t * (1 - t) + ring * t ** 2
    f = Held(g, unit(g - np.array([-.02, 1.25, 0]) * k), wrap=True)
    P = Plate(kit, f.point, *f.grid(), f.out, B['chest'], wrap=True, step=(.35, .35))
    if kit.near:
        away = unit(ring - apply(M, [0, 0, 0]))
        P.parts.append(tube(ring + away * .001, .0024, np.tile(P.W[0], (cols, 1)), 'steel', 5, True, up=away))
        # the row of heads the lining is held by
        P.rivets([(3.2, q) for q in np.linspace(0, cols - 1, 15)[:-1] if abs((q / cols * 360 + 180) % 360 - 180) < 100], .0030)
    return P.parts


def voider(kit):
    """Mail under the arms, between breast and back: no bare gap in the armhole."""
    if kit.far:
        return []
    T = shape(kit)
    parts = []
    for side in (1, -1):
        a = np.linspace(r_(30), r_(141), kit.pick(12, 4, 0))[None]
        t = np.linspace(0, 1, kit.pick(11, 3, 0))[:, None]
        y, a = np.broadcast_arrays(1.125 + (1.385 - 1.125) * t, a)
        fold = (.0030 * np.sin(y * 105 + 3.0 * np.cos(a * 2)) + .0016 * np.sin(y * 61 - a * 5)) if kit.near else 0
        g = T.point(s_at(body(kit), y, side * a), side * a, -(.0052 + .0075 * np.clip(np.sin(a), 0, 1) ** 4 - fold) * kit.k)      # (it hangs slack from under one plate to the other, in the light)
        W = weights(y.size, {'chest': 1}, kit.bones)
        parts.append(face_out(sheet(g.reshape(-1, 3), *y.shape, W, 'mail_white'), unit(outward(kit)(g)).reshape(-1, 3)))
    return parts


# The hoops from the waist down: (upper edge at the middle, lower edge, how far out, what each rides), each over the one above.
HOOPS = [(1.080, 1.046, .0030, ('spine', 'chest', .5)), (1.060, 1.018, .0068, ('spine', 'chest', 0)), (1.032, .984, .0108, 'low'), (1.000, .944, .0150, 'low2')]
HOOPS_CROWD = [(1.094, 1.018, .0040, ('spine', 'chest', 0)), (1.034, .944, .0110, 'low')]
HOOPS_FAR = [(1.094, .944, .010, ('spine', 'chest', 0))]
PIVOT = (-.020, 1.030)            # the line across the hips the two lowest front hoops tip about


def thigh_stops(kit, more=.0):
    out = []
    for t in 'lr':
        L = kit.of(t + 'Thigh')
        p = lambda y: L.world(np.array([y * kit.k]), np.array([0.0]), np.array([0.0]))[0]
        out.append(Capsule(t + 'Thigh', p(.05), p(.30), .099 + more, .100 + more))
    return out


def tipping(kit):
    """The bones of the two lowest front hoops (made once)."""
    if 'fauld' in kit.chains:
        return {n: B['pelvis'] if h is None else h.index for n, h in kit.chains['fauld'].items()}
    k = kit.k
    J = np.array([PIVOT[0], PIVOT[1], 0]) * k
    make = lambda name, x, y, more: hang.chain(kit, name, 'pelvis', [J, np.array([x, y, 0]) * k], axis=[0, 0, 1], limits=(0,), stops=[thigh_stops(kit, more)], halves=(.17,), pushed=48, hang=0.0)[0]
    if kit.near:
        tips = {'low': make('fauld.low', .140, .990, .004), 'low2': make('fauld.low2', .150, .950, .004)}
    elif kit.crowd:
        h = make('fauld', .150, .950, .006)
        tips = {'low': h, 'low2': h}
    else:
        tips = {'low': None, 'low2': None}
    kit.chains['fauld'] = tips
    return {n: B['pelvis'] if h is None else h.index for n, h in tips.items()}


def fauld(kit):
    k, parts, T = kit.k, [], shape(kit)
    tips = tipping(kit)
    hoops = kit.pick(HOOPS, HOOPS_CROWD, HOOPS_FAR)
    for i, (y1, y0, over, who) in enumerate(hoops):
        last = i == len(hoops) - 1
        for front in (True, False):
            bone = kit.mix(*who) if isinstance(who, tuple) else tips[who] if front else B['pelvis']
            # (behind, a small fan of flutes in the middle, spreading down to the border: photographs 85 and 88)
            u = mirrored(np.linspace(0, 1, kit.pick(9, 4, 3))) if front or not kit.near else mirrored([0, .032, .064, .096, .128, .30, .52, .76, 1.0])
            a = np.abs(u)
            wave = .0045 * np.cos(a * 11) * np.exp(-a * 1.2) + .010 * np.exp(-(a / .07) ** 2) if kit.near and i else 0
            up = y1 + wave * (1 if front else .5) - .004 * a
            dn = np.full(u.shape, y0) - .010 * (1 - a ** 2) * (not front) * last
            if front and last:                  # the arch over the fork
                dn = dn + .014 * np.clip(1 - (a / .22) ** 2, 0, 1) ** .5 + .010 * smooth(.6, 1, a)
            v = np.array([0, .86, 1])[:, None] if kit.crowd and last else np.linspace(0, 1, kit.pick(4 if last else 3, 2, 2))[:, None]
            y = up + (dn - up) * v
            phi = (0 if front else np.pi) + u * r_(93 if front else 91) + 0 * y
            lap = (.0016 if front else -.0016) * smooth(.86, .97, a)
            rel = (over + lap + .0010 * v ** 2) * k + (keel(phi, KEEL * .7, .30) if front else keel(phi - np.pi, .005, .2))
            if kit.near and not front:
                rel = rel + flutes(np.where(a < .13, a / .064, np.nan), .0050, .9) * smooth(1.05, .95, y)
            P = put(body(kit), phi, T.s_of_y(y * k), rel, bone, thick=.0016, inner=last, rims={**({'foot': ('rope', .0042)} if last else {}), **({'top': ('roll', .0015)} if i else {})}, bare=('left', 'right', 'top', 'foot'), band={'foot': 1} if last else None)
            if not last:
                P.rivets([(1.2, c) for c in (1.6, 5, 11, 14.4)], .0028)
            parts += [m.named('fauld') for m in P.parts]
    return parts


def belt(kit):
    """The waist strap over the seam of breast and fauld, its buckle a little to the l side."""
    if not kit.near:
        return []
    T, k = shape(kit), kit.k
    a = np.linspace(-np.pi, np.pi, 33)[:-1]
    s = T.s_of_y(np.full(32, (WAIST - .001) * k))
    p, n = T.point(s, a, .0088 * k + keel(a) * .8), T.normal(s, a)
    W = np.zeros((32, kit.bones))
    W[:, kit.mix('spine', 'chest', .5)] = 1
    strip = np.stack([p + [0, .0088, 0], p + n * .0022 + [0, .0062, 0], p + n * .0022 - [0, .0062, 0], p - [0, .0088, 0]])
    m = face_out(sheet(strip.reshape(-1, 3), 4, 32, np.tile(W, (4, 1)), 'leather', wrap=True), np.tile(n, (4, 1)))
    i = 18
    out = [m] + buckle(p[i] + n[i] * .0030, unit(p[i + 1] - p[i - 1]), n[i], .026, W[0])
    out.append(strap(p[i:i + 5] + n[i:i + 5] * .0040, n[i:i + 5], .0135, W[:5]))
    return out


def build(kit):
    shape(kit)
    named = lambda ms, n: [m.named(n) for m in ms]
    return Mesh.join(named(breast(kit), 'breast') + named(back(kit), 'back') + named(collar(kit), 'collar') + named(rest(kit), 'rest') + fauld(kit) + named(belt(kit), 'belt') + named(voider(kit), 'sleeves'))
