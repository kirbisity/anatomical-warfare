"""The suneate: iron splints down the front and the outside of the shin, joined by mail on a gaiter of the under-dress's cloth, tied behind below the knee and over the ankle.
All of it on the shin."""
import numpy as np
from around import tube_plate, turned
from core import B, Mesh, keyed, smooth, unit
from laced import pads
from plates import border, rope
from shapes import ball, face_out, sheet, tube
from shapes_of import bare, sleeve

r_ = np.radians
TOP, FOOT = .074, .372
SPLINTS = (-58, -30, 0, 30, 60, 90)
# the gaiter's own round, not the calf's: how far out before, behind, to the sides
SHAPE = [(.06, .062, .060, .0585), (.10, .0615, .0615, .0600), (.15, .0600, .0630, .0600), (.20, .0560, .0590, .0565), (.26, .0490, .0510, .0490), (.32, .0415, .0425, .0410), (.38, .0375, .0385, .0365)]


def outline(kit, t):
    S = sleeve(kit, t + 'Shin', square=2.1)
    q = np.array(SHAPE)
    S.front, S.back = (keyed(q[:, [0, i]], S.ys / kit.k, True) * kit.k for i in (1, 2))
    S.left = S.right = keyed(q[:, [0, 3]], S.ys / kit.k, True) * kit.k
    return S


def build(kit):
    return Mesh.join([Mesh.join(one(kit, side, t)).named(t + 'Leg') for side, t in ((1, 'l'), (-1, 'r'))])


def one(kit, side, t, splints=SPLINTS, sewn=True, wide=9.5, heads='gilt'):
    """`splints`: where they lie (degrees round); `sewn`: joined by mail; `wide`: half a splint's width (degrees); `heads`: the rivets' zone."""
    S, k, bone = outline(kit, t), kit.k, B[t + 'Shin']
    top = lambda a: TOP - .012 * np.clip(np.cos(r_(a)), 0, 1) ** 2
    G = tube_plate(kit, S, side, top, FOOT + (0 if kit.near else .025), -180, 180, 0, bone, kit.pick([0, .03, .25, .5, .75, .97, 1], [0, .5, 1], 2), kit.pick(18, 7, 4), zone='sleeve', wrap=True)
    parts = G.parts
    if not kit.near:
        P = tube_plate(kit, S, side, lambda a: top(a) + .012, FOOT - .02, -70, 105, kit.pick(0, .0085, .013), bone, 2, kit.pick(None, 4, 3), zone='lacquer')
        return parts + P.parts
    M = sewn and tube_plate(kit, S, side, lambda a: top(a) + .014, FOOT - .022, -72, 104, .0016, bone, 5, 13, zone='mail', bare=('top', 'foot', 'left', 'right'))
    parts += M.parts if sewn else []
    for a in splints:
        long = .010 if abs(a) < 45 else .016
        hump = lambda x, v, a=a: .0056 + .0018 * (1 - np.clip(np.abs(x - a) / wide, 0, 1) ** 2)
        P = tube_plate(kit, S, side, lambda x, e=long: top(x) + e, FOOT - .016 - long * .4, a - wide, a + wide, hump, bone, [0, .03, .5, .97, 1], 4, zone='lacquer', thick=.0022)
        P.rivets([(q, c) for q in (.95, 3.05) for c in (1.5,)], .0022, heads)
        parts += P.parts
    # the ties: two turns of blue cord, a knot and two ends at the outside before
    for y, r in ((.100, .0046), (.335, .0042)):
        a = np.linspace(-180, 180, 16, endpoint=False)
        for d in (-.0045, .0045):
            p = S.point(np.full(16, (y + d) * k), turned(r_(a), side), .0090 * k)
            n = unit(S.outward(p))
            parts.append(border(rope(np.concatenate([p, p[:1]]), np.concatenate([n, n[:1]]), r * .8, np.repeat(G.W[:1], 17, 0), 'cloth', pitch=.030)))
        c = S.point(np.array([y * k]), turned(np.array([r_(38)]), side), .0122 * k)[0]
        n = unit(S.outward(c[None]))[0]
        across = unit(np.cross([0, 1, 0], n))
        w = G.W[0]
        parts.append(border(ball(c, .0068, w, 'cloth', 6, 4)))
        for s, drop in ((-1, .030), (1, .036)):
            loop = np.array([c, c + across * s * .016 + np.array([0, .004, 0]) + n * .003, c + across * s * .026 + np.array([0, -.008, 0]) + n * .002, c + across * s * .012 + np.array([0, -.010, 0]) + n * .003, c])
            end = np.array([c, c + across * s * .007 + np.array([0, -.016, 0]) + n * .002, c + across * s * .011 + np.array([0, -drop, 0]) - n * .001])
            for q in (loop, end):
                parts.append(border(tube(q, .0030, np.tile(w, (len(q), 1)), 'cloth', 3, up=np.tile(n, (len(q), 1)))))
    return parts
