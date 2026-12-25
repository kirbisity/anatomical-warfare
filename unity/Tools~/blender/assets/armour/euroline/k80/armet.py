"""The armet of about 1510, for the four generals of 1503 to 1525: a round skull with a low comb, a plate over the brow, two cheek-pieces that close before the chin, a visor drawn out to a point
with one sight, and on a stem at the nape a small round plate; under it a gorget on the neck. From photographs 05, 08 and 36 (close helmets, somewhat later) the round skull, the comb, the point
of the visor and its one sight; the cheek-pieces, their seam at the chin and the plate at the nape from the Metropolitan Museum's descriptions of its armets. PARTS.md says which is which."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, unit
from plates import Plate, border
from shapes import studs, tube

r_ = np.radians
CROWN, ROUND = .1285, 2.15
# how far the skull reaches before, beside and behind, by the height over the head's middle
FORE = [(-.17, .080), (-.06, .112), (-.02, .1165), (0, .1175), (.05, .1175)]
SIDE = [(-.17, .083), (-.12, .0865), (-.08, .0945), (-.04, .0985), (0, .0995), (.05, .0995)]
AFT = [(-.17, .102), (-.13, .0980), (-.09, .1020), (-.05, .1110), (0, .1190), (.05, .1200)]
# the cheek-pieces, closed: over the jaw to the neck, turned out at the foot
CHIN = [(-.166, .1030), (-.150, .0945), (-.128, .0985), (-.10, .1130), (-.07, .1225), (-.03, .1240), (.02, .1220)]
JAW = [(-.166, .0985), (-.150, .0890), (-.128, .0880), (-.10, .0935), (-.07, .0985), (-.03, .1015), (.02, .1020)]
NAPE = [(-.166, .1060), (-.150, .1000), (-.128, .0990), (-.10, .1025), (-.07, .1090), (-.03, .1165), (.02, .1215)]
SIGHT = (.0215, .0125)
PIVOT = (.030, 96.0)


def head(kit, p):
    p = np.asarray(p, float)
    return apply(kit.body.bind[B['head']], p.reshape(-1, 3) * kit.body.head_r / .1025).reshape(p.shape)


def round_(az, y, front, side, back, n=2.05):
    c, s = np.cos(az), np.abs(np.sin(az))
    d = np.where(c > 0, keyed(front, y, True), keyed(back, y, True))
    return ((np.abs(c) / d) ** n + (s / keyed(side, y, True)) ** n) ** (-1 / n)


def skull_r(az, y):
    r = round_(az, y, FORE, SIDE, AFT) * (1 - np.clip(np.asarray(y, float) / CROWN, 0, 1) ** ROUND) ** (1 / ROUND)
    # the comb: narrow, one height from the brow over the crown to the nape
    off = r * np.abs(np.sin(az))
    return r + .0090 * np.clip(1 - off / .017, 0, 1) ** .8 * smooth(-.09, -.04, y)


def visor_r(az, y):
    """Drawn out to a point before: sharp down the middle, its farthest just under the sight."""
    a = np.abs(np.degrees(az))
    r = round_(az, y, [(-.12, .118), (-.02, .124), (.05, .1225), (.09, .113)], [(-.12, .101), (0, .1045), (.09, .098)], AFT)
    far = keyed([(-.105, .014), (-.075, .030), (-.040, .045), (-.005, .049), (.012, .046), (.030, .018), (.075, .003)], y, True)
    # (nearly flat from the point back to the temples, as a ploughshare; the middle sharp)
    return r + far * np.clip(1 - a / 78, 0, 1) ** 1.18 + .0055 * np.clip(1 - a / 11, 0, 1) * smooth(-.11, -.07, y) * smooth(.06, .02, y)


def lay(kit, radius, az, y, bone, over=0.0, wrap=False, **more):
    """A plate on a round: rows of heights, columns of azimuths (radians)."""
    az, y = np.asarray(az, float), np.asarray(y, float)

    def f(u, v):
        a = np.interp(u, np.arange(len(az) + wrap), np.append(az, az[0] + 2 * np.pi) if wrap else az)
        i = np.clip(v, 0, len(y) - 1)
        lo = np.floor(i).astype(int)
        hi = np.minimum(lo + 1, len(y) - 1)
        col = u % len(az) if wrap else np.clip(u, 0, len(az) - 1)
        c0 = np.floor(col).astype(int)
        c1 = (c0 + 1) % len(az) if wrap else np.minimum(c0 + 1, len(az) - 1)
        t, s = i - lo, col - c0
        yy = (y[lo, c0] * (1 - s) + y[lo, c1] * s) * (1 - t) + (y[hi, c0] * (1 - s) + y[hi, c1] * s) * t
        r = radius(a, yy) + (over(a, yy) if callable(over) else over)
        return head(kit, np.stack([r * np.cos(a), yy, r * np.sin(a)], -1))
    c = head(kit, [0, -.02, 0])
    return Plate(kit, f, np.arange(len(az), dtype=float)[None], np.arange(len(y), dtype=float)[:, None], lambda p: p - c, bone, zone=more.pop('zone', 'steel'), wrap=wrap, step=(.35, .35), **more)


def mirrored(half):
    half = np.asarray(half, float)
    return np.concatenate([-half[:0:-1], half])


def closed(kit):
    """From a distance: skull, cheeks and visor as one, the sight dark."""
    az = r_(np.arange(kit.pick(0, 10, 7)) * 360 / kit.pick(1, 10, 7))
    ys = np.array(kit.pick(None, [-.166, -.12, -.06, .010, .055, .095, .118, CROWN - 1e-5], [-.166, -.05, .02, .09, CROWN - 1e-5]))
    P = lay(kit, lambda a, y: np.where(y < .03, np.maximum(round_(a, y, CHIN, JAW, NAPE), np.where(np.cos(a) > 0, visor_r(np.arctan2(np.sin(a), np.cos(a)), y), 0) * (y > -.10)), skull_r(a, y)) + kit.pick(0, .001, .008), az, np.repeat(ys[:, None], len(az), 1), B['head'], wrap=True)
    a = r_(np.linspace(-52, 52, kit.pick(0, 5, 3)))
    Y = np.repeat(np.array([[.026], [.008]]), len(a), 1)
    return P.parts + lay(kit, visor_r, a, Y, B['head'], over=kit.pick(0, .006, .016), zone='cloth_dark').parts


def build(kit):
    """{part: mesh}"""
    gorget_ = {'k80.gorget': Mesh.join(gorget(kit))}
    if not kit.near:
        return {'helmet.k80.armet': Mesh.join(closed(kit)), **gorget_}
    bone = B['head']
    one = np.zeros((1, kit.bones))
    one[0, bone] = 1
    W = lambda n: np.repeat(one, n, 0)
    bowl, visor = [], []
    # the skull: to the brow before, low behind
    half = np.array([0, 5, 12, 24, 38, 54, 70, 86, 100, 116, 132, 148, 162, 173.0])
    deg = np.concatenate([half, [180], 360 - half[:0:-1]])
    a = np.abs((deg + 180) % 360 - 180)
    low = np.where(a > 88, keyed([(88, .000), (110, -.040), (140, -.090), (180, -.106)], a, True), .030)
    turn = np.linspace(np.arcsin((.045 / CROWN) ** (ROUND / 2)), np.pi / 2, 9)
    crown = CROWN * np.sin(turn) ** (2 / ROUND) - 1e-6
    Y = np.concatenate([np.array([low + (.045 - low) * t for t in (0, .34, .67)]), np.repeat(crown[:, None], len(deg), 1)])
    bowl += lay(kit, skull_r, r_(deg), Y, bone, wrap=True, bare=('foot',)).parts
    # the plate over the brow, cut to a point above and scalloped down at the temples
    d = mirrored([0, 6, 14, 26, 40, 54, 66, 76])
    top = keyed([(0, .092), (14, .078), (40, .068), (76, .052)], np.abs(d), True)
    P = lay(kit, skull_r, r_(d), np.array([.026 + (top - .026) * t for t in np.linspace(0, 1, 5)]), bone, over=.0026, rims={'foot': ('roll', .0014), 'left': ('roll', .0012), 'right': ('roll', .0012)})
    bowl += P.rivets([(2.2, 1.3), (2.2, len(d) - 2.3)], .0032).parts
    # the two cheek-pieces, meeting before the chin, the seam a line of shadow with a pin through it
    d = np.concatenate([mirrored([0, 5, 14, 26, 40, 56, 72, 88, 104, 120, 138, 156, 177]), []])
    b = np.abs(d)
    head_ = keyed([(0, -.040), (60, -.030), (88, .012), (104, .016), (120, -.030), (150, -.075), (177, -.088)], b, True)
    foot = np.full(len(d), -.166)
    t = np.array([0, .06, .16, .34, .52, .76, 1])[:, None]
    P = lay(kit, lambda q, y: round_(q, y, CHIN, JAW, NAPE), r_(d), foot + (head_ - foot) * t, bone, over=lambda q, y: .0050 * np.clip(1 - np.abs(np.degrees(q)) / 9, 0, 1), inner=2,
            rims={'top': ('roll', .0030), 'foot': ('roll', .0012), 'left': ('roll', .0014), 'right': ('roll', .0014)})
    bowl += P.parts
    y = np.linspace(-.158, -.090, 6)
    q = head(kit, np.stack([round_(0 * y, y, CHIN, JAW, NAPE) + .0054, y, 0 * y], -1))
    fwd = np.tile(kit.body.bind[B['head']][:3, 0], (6, 1))
    bowl.append(border(tube(q, .0013, W(6), 'steel_dark', 3, up=fwd)))
    bowl.append(border(studs(q[[2]], fwd[:1], .0050, W(1), 'gilt', 8, .5, rings=2)))
    P.parts = []
    bowl += P.rivets([(1.6, c) for c in (3, 6, 9, 15, 18, 21)], .0030).parts
    # the visor: the plate above the sight, and the pointed one below it, from pivot to pivot
    d = mirrored([0, 5, 12, 21, 32, 44, 56, 68, 80, 92, 101])
    b = np.abs(d)
    arm = lambda e, y0: np.where(b > e, y0, 0)
    up0 = keyed([(0, SIGHT[0]), (58, SIGHT[0]), (66, .017), (101, .024)], b, True)
    up1 = keyed([(0, .050), (30, .046), (60, .045), (84, .047), (101, .040)], b, True)
    P = lay(kit, visor_r, r_(d), np.array([up0 + (up1 - up0) * t for t in (0, .2, .6, 1)]), bone, over=.0030, rims={'top': ('roll', .0024), 'foot': ('roll', .0013), 'left': ('roll', .0012), 'right': ('roll', .0012)})
    visor += P.parts
    dn1 = keyed([(0, SIGHT[1]), (58, SIGHT[1]), (66, .017), (101, .024)], b, True)
    dn0 = keyed([(0, -.098), (20, -.088), (44, -.064), (68, -.030), (86, .000), (101, .010)], b, True)
    P = lay(kit, visor_r, r_(d), np.array([dn0 + (dn1 - dn0) * t for t in (0, .14, .34, .56, .78, .93, 1)]), bone, over=lambda q, y: .0030 + .0030 * smooth(.004, .0125, y) * (1 - smooth(50, 66, np.abs(np.degrees(q)))),
            inner=2, rims={'foot': ('roll', .0026), 'top': ('roll', .0024), 'left': ('roll', .0012), 'right': ('roll', .0012)})
    visor += P.parts
    dark = lay(kit, visor_r, r_(mirrored([0, 14, 32, 48, 62])), np.repeat(np.array([[.028], [.006]]), 9, 1), bone, over=-.0030, zone='steel_dark', bare=('top', 'foot', 'left', 'right'))
    visor += dark.parts
    # breaths on his right cheek, two rings of small holes (photograph 05); the pivots
    side = -1
    for k_, (r, n) in enumerate(((.0, 1), (.0095, 6))):
        g = np.arange(n) * 2 * np.pi / n
        a, y = r_(side * 40) + r * np.cos(g) / .125, -.026 + r * np.sin(g)
        e = lambda aa, yy: head(kit, np.stack([(visor_r(aa, yy) + .0036) * np.cos(aa), yy, (visor_r(aa, yy) + .0036) * np.sin(aa)], -1))
        p = e(a, y)
        nn = unit(np.cross(e(a + .02, y) - e(a - .02, y), e(a, y + .002) - e(a, y - .002)))
        nn = np.where(np.einsum('ij,ij->i', nn, p - head(kit, [0, 0, 0]))[:, None] < 0, -nn, nn)
        visor.append(border(studs(p, nn, .0028, W(n), 'steel_dark', 6, .08)))
    for s in (1, -1):
        az = r_(PIVOT[1] * s)
        p = head(kit, [(visor_r(az, PIVOT[0]) + .0040) * np.cos(az), PIVOT[0], (visor_r(az, PIVOT[0]) + .0040) * np.sin(az)])
        visor.append(border(studs(p[None], unit(p - head(kit, [0, PIVOT[0], 0]))[None], .0100, W(1), 'gilt', 9, .45, rings=2)))
    # the plate at the nape, on its stem
    M = kit.body.bind[B['head']][:3, :3]
    c = head(kit, [-.112, -.082, 0])
    e = head(kit, [-.140, -.088, 0])
    bowl.append(tube(np.array([c, e]), .0055, W(2), 'steel', 6, up=np.tile(M[:, 1], (2, 1))))
    bowl.append(border(studs(e[None], unit(e - c)[None], .0270, W(1), 'steel', 14, .16, rings=2)))
    g = np.arange(14) * 2 * np.pi / 14
    n = unit(e - c)
    s = unit(np.cross(n, M[:, 1]))
    u = np.cross(s, n)
    ring = e + (np.cos(g)[:, None] * u + np.sin(g)[:, None] * s) * .0268
    bowl.append(border(tube(ring, .0017, W(14), 'steel', 3, True, up=np.tile(n, (14, 1)))))
    return {'helmet.k80.armet': Mesh.join(bowl), 'helmet.k80.armetVisor': Mesh.join(visor), **gorget_}


def gorget(kit):
    """What stands in the collar under the helmet's turned foot: the bevor's own foot, cut off below the chin, all the way round."""
    M, k = kit.body.bind[B['neck']], kit.k
    cols = kit.pick(22, 6, 4)
    a = np.arange(cols) * 2 * np.pi / cols
    y = np.array(kit.pick([-.050, -.028, -.004, .020, .044, .062], [-.050, .062], [-.050, .062]))
    axis, way = M[:3, 3], M[:3, 1]

    def f(u, v):
        yy = np.interp(v, np.arange(len(y)), y)
        r = np.interp(yy, [-.055, -.030, 0, .022, .062], [.0693, .0833, .0885, .0850, .0815])
        q = np.stack([r * np.cos(u), yy, r * np.sin(u)], -1)
        return apply(M, q.reshape(-1, 3) * k).reshape(q.shape)
    P = Plate(kit, f, a[None], np.arange(len(y), dtype=float)[:, None], lambda p: (p - axis) - ((p - axis) @ way)[..., None] * way, B['neck'], wrap=True, step=(1e-3, .05), rims={}, bare=('top', 'foot'))
    if kit.near:
        P.rivets([(2.4, c) for c in np.arange(.5, cols, 2)], .0034)
    return P.parts
