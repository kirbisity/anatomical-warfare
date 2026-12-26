"""The pauldron: a fluted main plate from the collar over the shoulder to breast and back, and three lames under it down the arm.

How it moves. All of it swings fore and aft with the arm about the shoulder's cross line (`swing`: a hinge that follows the arm). On that, the raised arm
lifts the main plate about its laces by the collar, and pushes each lame round the shoulder's fore-and-aft line only as far as it must. The lames
are drums about that line, one inside the other, so they slide under the main plate as real ones do and none can stand off or cut another."""
import numpy as np
import hang
from .arms import turned
from core import B, Mesh, unit, weights
from hang import Capsule
from plates import Plate, bow, buckle, flutes, strap
from shapes import face_out, sheet, tube
from around import mirrored
from .trunk import body, pierced, s_at, shape

r_ = np.radians
MIDDLE = -.014                    # the drum's middle before the shoulder's joint
LONG = .0790                       # its half length, to where it would close
MAIN = .0822                      # the main plate's drum
# the lames: (upper edge, lower edge: degrees round from the top, out and down; the drum's radius), the innermost and lowest first
LAMES = [(84, 104, .0728), (72, 94, .0751), (60, 82, .0774)]
SWING_MOST, MAIN_MOST, LAME_MOST = 95, 48, 85
SLOPE = np.radians(15)             # how steeply the shoulder rises to the neck
FOOT = 66                         # the main plate's own lower edge


def drum(kit, side, t, R):
    """f(u, degrees): u -1 the front .. 1 the back of the shoulder; the degrees from the top, out from the body and down."""
    k = kit.k
    S = kit.body.bind[B[t + 'UpperArm']][:3, 3]

    def f(u, deg):
        x = .0775 * np.sin(np.asarray(u, float) * 1.45) / np.sin(1.45)     # (closer columns where it turns in to the front and the back)
        rad = R(u, np.clip(deg, 0, None)) if callable(R) else R
        r = rad * np.clip(1 - np.abs(x / LONG) ** 2.7, 0, 1) ** (1 / 2.3)
        a = r_(np.asarray(deg, float))
        # (past the shoulder's slope, towards the neck, it leaves the round and runs straight on up it)
        run = np.clip(SLOPE - a, 0, None) * rad
        t = np.maximum(a, SLOPE)
        z = r * np.sin(t) - run * np.cos(SLOPE)
        y = r * np.cos(t) + run * np.sin(SLOPE)
        return S + np.stack([MIDDLE - x + 0 * z, y, side * z], -1) * k
    return f, S


def arm_stop(kit, t, r, y0=.075, y1=.25):
    U = kit.of(t + 'UpperArm')
    p = lambda y: U.world(np.array([y * kit.k]), np.array([0.0]), np.array([0.0]))[0]
    return Capsule(t + 'UpperArm', p(y0), p(y1), r * kit.k, r * kit.k)


def bones(kit, side, t, lames_=LAMES):
    """The swing, and on it the main plate's hinge and each lame's."""
    k = kit.k
    U = kit.body.bind[B[t + 'UpperArm']]
    S = U[:3, 3]
    down = U[:3, 1]
    lead_r, far = .02, .20
    # it follows a thin line down the arm's bone, which just touches it at rest
    tilt = np.arcsin(lead_r / far)
    flat = unit(down * [1, 1, 0])
    rest = np.array([flat[0] * np.cos(tilt) - flat[1] * np.sin(tilt), flat[0] * np.sin(tilt) + flat[1] * np.cos(tilt), 0])
    p = S + down * far * k
    swing = hang.chain(kit, t + 'Shoulder.swing', 'chest', [S, S + rest * .3 * k], axis=[0, 0, 1], limits=(0,), stops=[[Capsule(t + 'UpperArm', p, p + down * .01 * k, lead_r * k, lead_r * k)]], halves=(.30,), pushed=SWING_MOST, hang=0.0)[0]
    axis = np.array([-side, 0, 0])
    J = S + np.array([MIDDLE, .080, -.055 * side]) * k
    F = S + np.array([MIDDLE, .010, .086 * side]) * k
    main = hang.chain(kit, t + 'Shoulder.main', swing, [J, F], axis=axis, limits=(0,), stops=[[arm_stop(kit, t, .0675)]], halves=(.08,), pushed=MAIN_MOST, hang=0.0)[0]
    lames = []
    for i, (_, lo, R) in enumerate(lames_):
        a = r_(lo - 1)
        E = S + np.array([MIDDLE, R * np.cos(a), side * R * np.sin(a)]) * k
        O = S + np.array([MIDDLE, 0, 0]) * k
        lames.append(hang.chain(kit, '%sShoulder.lame%d' % (t, i + 1), swing, [O, E], axis=axis, limits=(0,), stops=[[arm_stop(kit, t, .0680)]], halves=(.08,), pushed=LAME_MOST, hang=0.0)[0])
    return main, lames


def build(kit):
    return Mesh.join([Mesh.join(one(kit, side, t)).named(t + 'Shoulder') for side, t in ((1, 'l'), (-1, 'r'))])


def on_arm(kit, side, t):
    """The two lowest lames, laid round the arm below the shoulder, the last one bordered; and the strap that draws them to it."""
    from .arms import tube_plate
    from joint import Sleeve
    k, bone = kit.k, B[t + 'UpperArm']
    S = Sleeve(kit.of(t + 'UpperArm'))
    # (their own round, not the flesh's: it runs on from the main plate's and closes to the rerebrace)
    from core import keyed
    S.front = S.back = keyed([(0, .049), (.03, .0530), (.06, .0555), (.09, .0545), (.13, .0520)], S.ys / k, True) * k
    inner, outer = (keyed(q, S.ys / k, True) * k for q in ([(0, .044), (.03, .0520), (.06, .0545), (.09, .0535), (.13, .0510)], [(0, .0635), (.03, .0645), (.06, .0630), (.09, .0605), (.13, .0560)]))
    S.left, S.right = (inner, outer) if side > 0 else (outer, inner)        # (the bone's z runs in to the body on his left)
    parts = []
    for y0, y1, over, last in ((.004, .046, .0035, False), (.036, .082, .0055, False), (.072, .126, .0080, True)) if kit.near else ((.002, .126, .0070, True),):
        low = lambda a, y=y1: y - .014 * (np.abs(a - 88) / 100) ** 3 + .004 * np.exp(-((a - 88) / 9) ** 2)
        P = tube_plate(kit, S, side, lambda a, y=y0: y + .042 * (y < .01) * np.clip((np.abs(a - 88) - 60) / 60, 0, 1) ** 1.5, low, -40, 200, over, bone, kit.pick(4 if last else 3, [0, .86, 1], 0), kit.pick(17, 6, 0), rims={'foot': ('rope', .0036) if last else ('roll', .0014), 'left': ('roll', .0016), 'right': ('roll', .0016)}, band={'foot': 1} if last else None)
        P.rivets([(1.4, 1), (1.4, 15)], .0036)
        parts += P.parts
        if kit.near and not last:
            n = P.n[1, 8]
            parts += pierced(P.p[1, 8] + n * .0006, n, P.p[0, 8] - P.p[2, 8], .0125, P.W[0])
    if not kit.near:
        return parts
    a = np.linspace(-34, -90, 5)
    y = np.full(5, .100 * k)
    p = S.point(y, turned(r_(a), side), .0060 * k * np.linspace(1.6, .2, 5))
    n = unit(S.outward(p))
    W = np.tile(P.W[0], (5, 1))
    return parts + [strap(p, n, .013, W)] + buckle(p[1] + n[1] * .002, p[2] - p[0], n[1], .016, W[0])


# The front leaf over the arm-hole, under the top plate's front corner: azimuths round the trunk and heights of its corners. The left one covers all the arm-hole; the right one is cut away for the lance.
LEAF = {'l': (r_(27), r_(72), 1.258, .046), 'r': (r_(31), r_(69), 1.314, .016)}
HIND = (r_(154), r_(112), 1.262, .030)         # over the shoulder blade, both alike (photographs 83 and 88)


def leaf(kit, side, t, hind=False):
    """Fast on the breast (or the back), far enough in from the arm-hole that the arm swings clear of it."""
    k, T, S = kit.k, shape(kit), body(kit)
    a0, a1, low, rise = HIND if hind else LEAF[t]
    top = 1.378 if hind else 1.402
    u = np.linspace(0, 1, kit.pick(11, 4, 0)) ** 1.25
    v = np.linspace(0, 1, kit.pick(8, 3, 0))[:, None]
    # it comes out from under the top plate's front corner and sweeps in over the breast to its lowest point, then is cut up round the arm-hole
    foot = low + rise * u ** 1.3 + .058 * np.clip((.40 - u) / .40, 0, 1) ** 2.2
    y = top + (foot - top) * v
    a = a0 + (r_(141 if hind else 62) - a0) * np.clip(1 - v / .70, 0, 1) ** 1.5
    phi = a + (a1 - a) * u
    s = s_at(S, y, phi * side)
    q = T.point(s, phi * side, (.0135 + .006 * u) * k + 0 * s)
    n = T.normal(s, phi * side)
    if kit.near:
        fl = flutes(np.where((u > .28), (u - .40) / .15, np.nan), .0042, .9) * np.clip(v / .25, 0, 1) * np.clip((1 - v) / .2, 0, 1)
        q = q + n * fl[..., None]
    from plates import Held
    H = Held(q, n)
    P = Plate(kit, H.point, *H.grid(), H.out, B['chest'], step=(.35, .35), inner=not hind, rims={x: ('roll', .0024) for x in ('foot', 'left')})
    P.rivets([(1.2, 1.5), (1.2, 8.5)], .0034)
    return P.parts


def one(kit, side, t):
    k = kit.k
    todo = kit.pick(LAMES, [(58, 106, .0746)], [])
    if kit.far:
        main, lames = B[t + 'UpperArm'], []
    else:
        main, lames = bones(kit, side, t, todo)
        main, lames = main.index, [h.index for h in lames]
    parts = []
    out = lambda S: (lambda p: p - (S + np.array([MIDDLE, -.02, 0]) * k))
    for i, ((hi, lo, R), bone) in enumerate(zip(todo, lames)):
        f, S = drum(kit, side, t, R)
        cusp = lambda u, h=hi, l=lo: (h - 5 * np.exp(-(u / .10) ** 2) + 1.5 * np.cos(u * 9), l - 9 * np.abs(u) ** 3)
        g = lambda u, v, f=f, c=cusp: f(u * np.where(u > 0, .74, .93), c(u)[0] + (c(u)[1] - c(u)[0]) * v)
        u = mirrored(np.linspace(0, 1, kit.pick(8, 3, 0)))
        last = i == 0 and not kit.near
        P = Plate(kit, g, u[None], np.linspace(0, 1, kit.pick(4, 2, 0))[:, None], out(S), bone, inner=False, rims={'foot': ('roll', .0014), 'left': ('roll', .0014), 'right': ('roll', .0014)})
        P.rivets([(1.4, 1.0), (1.4, 13.0)], .0034)
        parts += P.parts
        if kit.near:                      # openwork at the point of each, over the outside of the arm
            n = P.n[3, 7]
            parts += pierced(P.p[3, 7] * .72 + P.p[2, 7] * .28 + n * .0005, n, P.p[1, 7] - P.p[3, 7], .0135, P.W[0])
    if not kit.far:
        parts += on_arm(kit, side, t) + leaf(kit, side, t) + (leaf(kit, side, t, True) if kit.near else [])
    # the main plate: its fore and hind corners cut round under the collar bone and the shoulder blade
    # (flatter on top than at the side: it falls from the neck to the arm)
    f, S = drum(kit, side, t, lambda u, deg: MAIN - .0090 * np.clip(np.cos(r_(deg)), 0, 1) ** 1.5)

    def g(u, v):
        a = np.abs(u)
        hi = -56 + np.where(u > 0, 24, 12) * a ** 2 + 6 * np.cos(u * 6) * (1 - a)
        lo = FOOT + np.where(u < 0, 12, -10) * a ** 3
        return f(u, hi + (lo - hi) * v)
    if kit.near:
        u = mirrored([0, .125, .25, .375, .5, .625, .75, .88, 1.0])
        # flutes fanned from the point of the shoulder up to the collar
        fan = lambda u, v: flutes(np.where(np.abs(u) < .80, u * 4, np.nan), .0075, .9) * np.clip(v / .10, 0, 1) * np.clip((.80 - v) / .35, 0, 1)
    else:
        u, fan = mirrored(kit.pick(None, [0, .45, .8, 1], [0, 1])), None
    P = Plate(kit, g, u[None], np.linspace(0, 1, kit.pick(9, 5, 4))[:, None], out(S), main, inner=True, relief=fan, rims={'top': ('rope', .0034), 'foot': ('roll', .0018), 'left': ('roll', .0024), 'right': ('roll', .0024)})
    parts += P.parts
    if kit.near:
        P.rivets([(6.2, 7.6), (6.2, 8.4)], .0036)
        for c in (4, 12):                 # the points it hangs by
            parts += bow(P.p[1, c], P.n[1, c], [1, 0, 0], .040, P.W[0], 'trim')
    return parts
