"""The hounskull bascinet: a tall skull drawn up to a point far back over a nearly straight nape; the visor on side pivots, its two sights between lips,
its face drawn out to a long snout with breaths and a lip under it; the band and the vervelles the aventail hangs from. Measures in m on the head's own
frame, for the standard head."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, unit
from plates import Plate, border
from fittings import heads, rivets
from shapes import face_out, sheet, tube

r_ = np.radians
PEAK = .242
# the skull from the side and from the front: a height, and how far it reaches there
FORE = [(-.12, .118), (-.05, .121), (.00, .1225), (.03, .1200), (.07, .1110), (.11, .0935), (.15, .0620), (.18, .0270), (.205, -.0140), (.225, -.0560), (PEAK, -.0975)]
AFT = [(-.13, .1210), (-.10, .1215), (-.05, .1265), (.00, .1295), (.05, .1295), (.10, .1275), (.15, .1225), (.19, .1160), (.220, .1080), (PEAK, .0995)]
SIDE = [(-.13, .0980), (-.09, .1005), (-.04, .1030), (.02, .1035), (.06, .1000), (.10, .0915), (.14, .0755), (.175, .0550), (.205, .0340), (.227, .0155), (PEAK, .0010)]
CHIN, BROW = -.143, .083          # the visor's lower and upper edges before
SIGHT = (.0125, .0035)            # the sights' lips
POINT, TIP = (.2420, -.1050), -.1015       # the snout's point: how far before the head's middle, and its height
BASE, CONE = (.082, -.056), (.097, .112, .074)      # where it springs from the face, and its half breadth, its height above and below there

RIM = [(0, -.090), (70, -.092), (110, -.090), (150, -.078), (180, -.074)]


def scale(kit):
    return kit.body.head_r / .1025


def place(kit, p):
    p = np.asarray(p, float)
    return apply(kit.body.bind[B['head']], p.reshape(-1, 3) * scale(kit)).reshape(p.shape)


def turnway(kit, n):
    n = np.asarray(n, float)
    return (n.reshape(-1, 3) @ kit.body.bind[B['head']][:3, :3].T).reshape(n.shape)


def many(kit, n, bone=None):
    W = np.zeros((n, kit.bones))
    W[:, B['head'] if bone is None else bone] = 1
    return W


def off(az):
    return np.degrees(np.abs((np.asarray(az, float) + np.pi) % (2 * np.pi) - np.pi))


def skull_at(az, y, out=0.0):
    """Round about the section's own middle, which goes back with the point."""
    az, y = np.broadcast_arrays(np.asarray(az, float), np.asarray(y, float))
    f, b, w = keyed(FORE, y, True), keyed(AFT, y, True), keyed(SIDE, y, True)
    m, d = (f - b) / 2, (f + b) / 2
    n = 2.12
    c, s = np.cos(az), np.sin(az)
    r = ((np.abs(c) / d) ** n + (np.abs(s) / w) ** n) ** (-1 / n)
    # (a soft ridge down the middle before and behind, sharper to the point)
    r = r * (1 + .020 * np.exp(-(np.abs(s) / .16) ** 1.3) * smooth(-.02, .12, y))
    return np.stack([m + (r + out) * c, y, (r + out) * s], -1)


_face = {}


def face_at(az, y, out=0.0):
    """The visor's face, its joins worked smooth as a hammer leaves them (all but the ridge and the point)."""
    from scipy.ndimage import gaussian_filter, map_coordinates
    az, y = np.broadcast_arrays(np.asarray(az, float), np.asarray(y, float))
    a, h = np.radians(np.arange(-120, 120.1, 2.0)), np.linspace(CHIN - .012, .13, 104)
    if not _face:
        m, r = drawn(a[None], np.repeat(h[:, None], len(a), 1))
        soft = gaussian_filter(r, (2.2, 3.2), mode='nearest')
        keep = np.exp(-(np.degrees(a) / 16) ** 2)[None] * smooth(.004, -.012, h)[:, None]
        soft = gaussian_filter(r, (.6, .4), mode='nearest') * keep + soft * (1 - keep)
        _face.update(m=m[:, 0], r=np.where(h[:, None] > .004, r, soft))
    i, j = (y - h[0]) / (h[1] - h[0]), (np.arctan2(np.sin(az), np.cos(az)) - a[0]) / (a[1] - a[0])
    r = map_coordinates(_face['r'], [i.ravel(), j.ravel()], order=1, mode='nearest').reshape(y.shape) + out
    m = np.interp(y, h, _face['m'])
    return np.stack([m + r * np.cos(az), y, r * np.sin(az)], -1)


def drawn(az, y):
    """As it is first drawn: on the skull at the brow; below the sights drawn out to the snout, and under it back to the chin. The section's middle, and the radius about it."""
    az, y = np.broadcast_arrays(np.asarray(az, float), np.asarray(y, float))
    p = skull_at(az, np.maximum(y, -.125), 0)
    f, h = keyed(FORE, np.maximum(y, -.125), True), keyed(AFT, np.maximum(y, -.125), True)
    m, d = (f - h) / 2, (f + h) / 2
    r = np.hypot(p[..., 0] - m, p[..., 2])
    a = off(az)
    lift = .0042 + .0030 * smooth(.05, .012, y) * (1 - smooth(55, 80, a))
    # the snout: a cone out of the face, its point forward and low, its two sides meeting above in a ridge, round below
    out_ = snout(az, y, m)
    over = np.clip(1 - np.abs(r - out_) / .036, 0, 1)
    r = np.maximum(r, out_) + over ** 2 * .036 / 4 - .004 * smooth(-.135, CHIN, y) * np.clip(1 - a / 60, 0, 1)
    # (its flanks a little hollow beside the ridge; the cheeks full)
    return m, r + lift + .0030 * np.exp(-((a - 62) / 20) ** 2) * smooth(.0, -.06, y)


def snout(az, y, m):
    """How far out the cone stands, from the section's middle `m`, at each azimuth and height (0: not there)."""
    x0, (xt, yt) = BASE[0], POINT
    r = np.linspace(.09, .36, 190)
    R = r.reshape((-1,) + (1,) * np.ndim(y))
    x, z = m + R * np.cos(az), R * np.sin(az)
    s = np.clip((x - x0) / (xt - x0), -1, 1)
    left = np.maximum(1 - s, 1e-6)
    v = y - (BASE[1] + (yt - BASE[1]) * s)
    up = v > 0
    t = np.minimum(np.abs(v) / (np.where(up, CONE[1], CONE[2]) * left), 1)
    # (its section: round below and at the sides, drawn together to a ridge on top)
    broad = np.where(up, 1 - t ** 1.7, np.sqrt(1 - t * t))
    inside = (np.abs(z) <= CONE[0] * left * broad) & (t < 1) & (s < 1) & (s > -.12) & (np.cos(az) > 0)
    far = np.where(inside, R, 0).max(0)
    return far


def edge(y):
    """How far round the visor runs at a height: back to the pivots above, in a hollow before the ear, back again over the cheek, and rounded to the chin."""
    return r_(keyed([(CHIN, 60), (-.138, 76), (-.120, 88), (-.095, 91), (-.06, 86), (-.02, 80), (.02, 79), (.055, 85), (BROW, 97), (.12, 97)], y, True))


def on(kit, f, az, y, out=0.0):
    """Places and ways out on one of the two surfaces."""
    az, y = np.broadcast_arrays(np.asarray(az, float), np.asarray(y, float))
    e = 2e-3
    n = np.cross(f(az, np.minimum(y + e, PEAK)) - f(az, np.minimum(y, PEAK) - e), f(az + .02, np.minimum(y, PEAK - e)) - f(az - .02, np.minimum(y, PEAK - e)))
    n = unit(n) * np.where(n[..., 0] * np.cos(az) + n[..., 2] * np.sin(az) < 0, -1, 1)[..., None]
    return place(kit, f(az, y) + n * np.asarray(out)[..., None]), unit(turnway(kit, n))


def shell(kit, f, az, y, zone='steel', out=0.0, inner=0, wrap=False):
    p, n = on(kit, f, az, y, out)
    rows, cols = p.shape[:2]
    m = face_out(sheet(p.reshape(-1, 3), rows, cols, many(kit, rows * cols), zone, wrap=wrap), n.reshape(-1, 3))
    parts = [m]
    if kit.near and inner:
        b = m.copy(p.reshape(-1, 3) - n.reshape(-1, 3) * .0018)
        b.f, b.side = m.f[:, ::-1], np.ones(len(m.f), int)
        b.zone = np.array(['steel_dark'] * len(b.f), dtype=object)
        row = np.repeat(np.arange(rows - 1), (cols if wrap else cols - 1) * 2)
        parts.append(b.keep(row < inner))
    return parts, p, n


def rim(az):
    return keyed(RIM, off(az), True)


def skull(kit):
    half = np.array(kit.pick([0, 7, 16, 29, 44, 60, 78, 97, 115, 133, 150, 166], [0, 40, 80, 125], [0, 60, 120]), float)
    az = r_(np.concatenate([half, [180], 360 - half[:0:-1]]))
    a = off(az)
    # (before, it stops at the brow, behind the visor)
    foot = np.where(a > 100, rim(az), keyed([(0, .040), (44, .040), (58, .025), (72, -.088), (98, -.090), (180, -.090)], a, True)) if kit.near else np.where(a > 60, rim(az), kit.pick(0, .02, -.02))
    t = np.array(kit.pick([0, .12, .24, .36, .47, .57, .66, .74, .81, .87, .92, .955, .98, .993, 1], [0, .3, .55, .78, 1], [0, .5, 1]))
    if kit.near:                        # (level above the brow, whatever the foot below does)
        level = np.array([.048, .072, .097, .121, .143, .163, .181, .197, .211, .223, .2325, .2385, .2410, PEAK])
        t = np.concatenate([[0, .45], level])
        Y = np.concatenate([foot + (level[0] - foot) * np.array([0, .45])[:, None], np.repeat(level[:, None], len(az), 1)])
    else:
        Y = foot + (PEAK - foot) * t[:, None]
    parts, p, n = shell(kit, skull_at, np.tile(az, (len(t), 1)), Y, wrap=True, inner=2, out=kit.pick(0, 0, .006))
    if not kit.near:
        return parts
    j = np.nonzero(a >= 98)[0]
    # its hammered finial, the pivots' bolts, the vervelles over their leather band
    c = place(kit, skull_at(np.array([0.0]), np.array([PEAK]))[0])
    up = unit(turnway(kit, [-.28, .96, 0]))
    parts.append(border(tube(np.array([c - up * .006, c + up * .001, c + up * .0035]), np.array([.0042, .0030, .0008]), many(kit, 3), 'steel', 7)))
    parts.append(border(tube(p[0, j], .0018, many(kit, len(j)), 'steel', 4, up=n[0, j])))
    return parts


def band(kit):
    """Along the skull's foot, from cheek to cheek behind: a dark leather band with a line of small silver flowers, brass edges, the vervelles and their cord."""
    if not kit.near:
        return []
    az = r_(np.linspace(97, 263, 27))
    y = rim(az)
    parts = []
    P, N = [], []
    for up, o in ((.0005, .0010), (.0010, .0024), (.0165, .0024), (.0170, .0010)):
        p, n = on(kit, skull_at, az, y + up, o)
        P.append(p)
        N.append(n)
    parts.append(face_out(sheet(np.concatenate(P), 4, len(az), many(kit, 4 * len(az)), 'leather'), np.concatenate(N)))
    for up in (.0012, .0163):
        p, n = on(kit, skull_at, az, y + up, .0026)
        parts.append(border(tube(p, .0012, many(kit, len(az)), 'gilt', 3, up=n)))
    q = r_(np.linspace(102, 258, 19))
    p, n = on(kit, skull_at, q, rim(q) + .0088, .0026)
    parts.append(heads(p[::2], n[::2], .0040, many(kit, len(p[::2])), 'gilt', 6, .9))
    parts.append(heads(p[1::2], n[1::2], .0034, many(kit, len(p[1::2])), 'steel', 4, .4))
    p, n = on(kit, skull_at, az, y + .0088, .0052)
    parts.append(border(tube(p, .0011, many(kit, len(az)), 'cloth_dark', 3, up=n)))
    return parts


def visor(kit):
    u = np.array(kit.pick([0, .035, .10, .18, .27, .37, .48, .59, .70, .80, .90, 1.0], [0, .15, .50, 1.0], [0, .30, 1]), float)
    u = np.concatenate([-u[:0:-1], u])
    if not kit.near:
        y = np.array(kit.pick(None, [CHIN, -.122, TIP, -.050, .004, BROW], [CHIN, TIP, .004, BROW]))
        Y = np.repeat(y[:, None], len(u), 1)
        A = u[None] * edge(Y)
        # (few points: the snout's a little drawn out, for what the flats cut off it)
        parts, *_ = shell(kit, face_at, A, Y, out=kit.pick(0, .003, .012) + .016 * np.exp(-(off(A) / 12) ** 2 - ((Y - TIP) / .03) ** 2))
        if kit.crowd:
            for s in (-1, 1):
                az = r_(np.array([5, 26, 50.0])) * s
                parts += shell(kit, face_at, np.tile(az, (2, 1)), np.repeat(np.array([[.002], [.017]]), 3, 1), 'boot', out=.0095)[0]
        return parts
    parts = []
    # above the sights
    top = lambda a: BROW + .004 * np.cos(np.minimum(a * 1.8, np.pi))
    low = np.concatenate([[SIGHT[0], SIGHT[0] + .0035], [.024, .038, .052, .066, .077]])
    Y = np.repeat(low[:, None], len(u), 1)
    A = u[None] * edge(Y)
    lip = np.array([.0040, .0026, .0004, 0, 0, 0, 0])[:, None] * (1 - smooth(50, 64, np.degrees(np.abs(A))))
    Y = np.concatenate([Y, top(np.abs(u) * r_(95))[None]])
    A = np.concatenate([A, (u * edge(Y[-1]))[None]])
    lip = np.concatenate([lip, 0 * lip[:1]])
    m, p, n = shell(kit, face_at, A, Y, out=lip, inner=3)
    parts += m
    w = many(kit, len(u))
    parts += [border(tube(p[-1], .0016, w, 'steel', 4, up=n[-1])), border(tube(p[0], .0015, w, 'steel', 4, up=n[0]))]
    side = lambda P, N: [border(tube(P[:, e], .0015, many(kit, len(P)), 'steel', 4, up=N[:, e])) for e in (0, -1)]
    parts += side(p, n)
    # below them, over the snout to the chin
    y = np.array([CHIN, CHIN + .007, -.127, -.117, -.108, TIP, -.095, -.085, -.070, -.053, -.036, -.020, -.007, SIGHT[1] - .0040, SIGHT[1]])
    Y = np.repeat(y[:, None], len(u), 1)
    A = u[None] * edge(Y)
    a = np.degrees(np.abs(A))
    # (the sights are open between the nose and the temples: elsewhere the plate runs on up to the other lip)
    shut = np.clip(1 - smooth(4.0, 4.6, a) + smooth(50, 54, a), 0, 1)
    Y[-1] += (SIGHT[0] - SIGHT[1]) * shut[-1]
    lip = 0 * Y
    lip[-1], lip[-2] = .0058 * (1 - smooth(50, 64, a[-1])), .0026 * (1 - smooth(50, 64, a[-1]))
    lip[0] = .0030
    m, p, n = shell(kit, face_at, A, Y, out=lip, inner=4)
    parts += m
    parts += [border(tube(p[-1], .0015, w, 'steel', 4, up=n[-1])), border(tube(p[0], .0024, w, 'steel', 5, up=n[0]))] + side(p, n)
    # dark behind the sights
    q = r_(np.linspace(-56, 56, 15))
    Z = np.repeat(np.array([[-.006], [.022]]), 15, 1)
    parts += shell(kit, face_at, np.tile(q, (2, 1)), Z, 'boot', out=-.004)[0]
    # the lip under the snout: a mouth on each side of the ridge
    for s in (-1, 1):
        q = r_(np.linspace(8, 40, 7)) * s
        yy = np.linspace(-.1220, -.1120, 7)
        a1, b1 = on(kit, face_at, q, yy + .0022, .0056)
        a2, b2 = on(kit, face_at, q, yy - .0035, .0008)
        g = np.concatenate([a1, a2])
        parts.append(border(face_out(sheet(g, 2, 7, many(kit, 14), 'steel'), np.tile(turnway(kit, [[0, -1.0, 0]]), (14, 1)) + np.concatenate([b1, b2]))))
        c1, d1 = on(kit, face_at, q, yy + .0035, .0010)
        parts.append(border(tube(a1, .0012, many(kit, 7), 'steel', 4, up=b1)))
        parts.append(face_out(sheet(np.concatenate([a1 - b1 * .0004, c1]), 2, 7, many(kit, 14), 'boot'), np.concatenate([b1, d1]) + turnway(kit, [[0, .8, 0]])))
    # the breaths: rows of small holes each side of the ridge
    H, D = [], []
    for i, yy in enumerate(np.arange(-.020, -.099, -.0125)):
        f = np.arange(9.5 + 3.2 * (i % 2), 50 - 1.2 * i, 7.2)
        for s in (-1, 1):
            h, d = on(kit, face_at, r_(f) * s, np.full(len(f), yy) - .004 * (f - 9) / 40, .0006)
            H.append(h)
            D.append(d)
    H, D = np.concatenate(H), np.concatenate(D)
    parts.append(border(heads(H, D, .0021, many(kit, len(H)), 'boot', 6, .06)))
    # the pivots: a hinge plate on the skull, a leaf on the visor, its pin and a round bolt
    for s in (-1, 1):
        q = np.linspace(.066, .104, 5)
        P1, N1 = on(kit, skull_at, r_(np.array([99.5, 100.5, 101, 101.5, 102])) * s, q, .0050)
        parts.append(border(tube(P1, .0030, many(kit, 5), 'steel', 6, up=N1)))
        for j in (.074, .085, .096):
            P1, N1 = on(kit, skull_at, r_(np.array([96, 101, 107.0])) * s, np.full(3, j), .0046)
            parts.append(border(tube(P1, np.array([.0036, .0046, .0024]), many(kit, 3), 'steel', 4, up=N1, squash=.5)))
        P1, N1 = on(kit, skull_at, r_(np.array([113.0])) * s, np.array([.085]), .0012)
        parts.append(border(heads(P1, N1, .0088, many(kit, 1), 'steel', 10, .55, rings=2)))
        P1, N1 = on(kit, face_at, r_(np.array([90.0, 88])) * s, np.array([.070, .056]), .0004)
        parts.append(border(heads(P1, N1, .0024, many(kit, 2), 'steel', 6)))
    return parts


def build(kit):
    named = lambda ms, n: [m.named(n) for m in ms]
    return Mesh.join(named(skull(kit) + band(kit), 'helmet.bowl') + named(visor(kit), 'helmet.visor'))
