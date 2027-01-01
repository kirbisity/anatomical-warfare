"""The arm below the shoulder: rerebrace, the winged couter with a lame above and below it, vambrace. The rerebrace is open inside the arm, where the
doublet shows; the couter's plates are sectors of one round about the elbow (joint.py)."""
import numpy as np
from around import mirrored, tube_plate, turned
from core import B, Mesh, apply, keyed, smooth
from joint import Round, Sleeve
from plates import Plate, bow, buckle, flutes, strap
from shapes import studs

r_ = np.radians


# The arm in its doublet, m from the bone's middle by the way down it: slimmer than the game's dressed arm, which carries a robe's sleeve, and nothing of that is drawn under him.
UPPER = [(-.04, .034), (0, .040), (.05, .0465), (.10, .0480), (.14, .0475), (.18, .0470), (.22, .0450), (.26, .0430), (.32, .0445)]


def upper_arm(kit, t):
    S = Sleeve(kit.of(t + 'UpperArm'))
    S.front, S.back, S.left, S.right = (keyed(UPPER, S.ys / kit.k, True) * kit.k for _ in range(4))
    return S


def elbow(kit, side, t):
    """The round the couter's plates share."""
    F = kit.body.bind[B[t + 'Forearm']]
    U = kit.body.bind[B[t + 'UpperArm']]
    face = -(F[:3, 0] + U[:3, 0])
    R = Round(kit, F[:3, 3], face, -(F[:3, 1] + U[:3, 1]), .0575 * kit.k, np.array([(-88, .0890), (-80, .0855), (-60, .0800), (-40, .0740), (0, .0700), (40, .0745), (60, .0815), (80, .0865)]) * [1, kit.k], square=3.3)
    out = np.array([0, 0, side])
    R.sign = 1 if R.across @ out > 0 else -1          # which way along its axis is out from the body
    R.middle = -.0015 * R.sign * kit.k
    return R


# the wing: it grows out of the cop's own sector (from where the cop's edges run, 120 degrees round from the open side) and closes the elbow before and beside: degrees (90 up), m
WING = [(-120, .064), (-104, .066), (-86, .078), (-70, .094), (-56, .100), (-40, .080), (-20, .058), (0, .047), (20, .058), (40, .082), (56, .103), (70, .097), (86, .079), (104, .066), (120, .064)]


def couter(kit, side, t):
    R, k = elbow(kit, side, t), kit.k
    up, fore = t + 'UpperArm', t + 'Forearm'
    half = B[fore] if kit.far else kit.mix(up, fore, .5)
    parts = []
    if kit.near:
        for lo, hi, share, over in ((34, 80, .25, -.0030), (-85, -34, .75, -.0030)):
            parts += R.lame(lo, hi, over * k, kit.mix(up, fore, share), 11, 3, wide=.97, bare=('foot' if lo > 0 else 'top',), rims={'top' if lo > 0 else 'foot': ('roll', .0015)}).parts
    # the cop: drawn out to a point behind, a crease across it from side to side
    point = lambda u, v: .020 * np.clip(1 - np.abs(u) / .55, 0, 1) ** 1.6 * np.clip(1 - np.abs(v - .5) / .5, 0, 1) ** 1.3 + (.0022 * np.clip(1 - np.abs(v - .5) / .12, 0, 1) if kit.near else 0)
    parts += R.lame(lambda q: -58 - 6 * (1 - np.abs(q)), lambda q: 58 + 6 * (1 - np.abs(q)), 0, half, kit.pick(15, 5, 3), kit.pick(9, 3, 2), wide=.97, relief=point if not kit.far else None,
                    rims={'top': ('rope', .0032), 'foot': ('rope', .0032)}, band={'top': 1, 'foot': 1} if kit.near else None).parts
    if kit.far:
        return parts
    for s, size in ((R.sign, 1.0), (-R.sign, .60)):
        reach = np.array(WING) * [1, size * k]
        if not kit.near:
            reach = reach[::3]
        fl = lambda u, v: flutes(np.where(np.abs(u) < 116, u / 20.0, np.nan), .0056 * (s == R.sign), .9) * smooth(.25, .6, v) * (1 - smooth(.90, 1, v)) if kit.near else 0 * u
        W = R.wing(s, reach, (.0065 if s == R.sign else .0020) * k, half, kit.pick(25 if s == R.sign else 13, 5, 0), kit.pick([0, .36, .68, .93, 1] if s == R.sign else 3, 2, 0), flare=(.010 if s == R.sign else .002) * k, cup=(.020 if s == R.sign else .008) * k, relief=fl, inner=s == R.sign, rims={'foot': ('rope', .0032)}, band={'foot': 1} if kit.near else None, start=.02)
        parts += W.parts
        if kit.near and s == R.sign:
            # a gilt boss over the pivot, where wing and cop run together, and the lace over it
            n = R.across * s
            c = R.at + R.across * R.middle + n * (R.half + .0065 * k + .0035 * k)
            parts.append(studs(c[None], n[None], .0130, W.W[:1], 'gilt', 9, .40, rings=2))
            parts += bow(c + n * .0050 - R.face * .010 * k, n, R.up, .034, W.W[0], 'trim')
    return parts


def upper(kit, side, t):
    """The rerebrace: from under the pauldron's lames to above the elbow, open inside the arm."""
    k = kit.k
    S = upper_arm(kit, t)
    L = S.limb.length / k
    S.drawn_in(S.limb.length, .07 * k, .12)
    bone = B[t + 'UpperArm']
    fan = lambda a, v: flutes((a - 95) / 24.0, .0058, .9) * smooth(.10, .30, v) * (1 - smooth(.72, .95, v)) * (np.abs(a - 95) < 100) if kit.near else 0 * a
    foot = lambda a: L - .066 - .004 * np.clip(np.cos(r_(a)), 0, 1) - .010 * np.clip(-np.cos(r_(a)), 0, 1)
    cols = np.concatenate([[-34, -25], np.arange(-13, 204, 12.0), [202]])
    P = tube_plate(kit, S, side, kit.pick(.108, .100, -.02), foot, -34, 202, .0042, bone, kit.pick(6, 2, 2), kit.pick(cols, 6, 4), fan, rims={'left': ('roll', .0018), 'right': ('roll', .0018), 'foot': ('roll', .0020)})
    parts = P.parts
    if kit.near:
        Q = tube_plate(kit, S, side, lambda a: L - .100 - .012 * np.clip(np.cos(r_(a)), 0, 1), lambda a: foot(a) + .001, -37, 206, .0068, bone, 3, 17, rims={'left': ('roll', .0016), 'right': ('roll', .0016), 'top': ('roll', .0014), 'foot': ('roll', .0018)})
        Q.rivets([(1, 1), (1, 15)], .0030)
        parts += Q.parts
        # the strap that holds it, round the inside of the arm
        a = np.linspace(-40, -140, 6)
        y = np.full(6, (L - .155) * k)
        p = S.point(y, turned(r_(a), side), .0072 * k)
        n = S.outward(p)
        n /= np.linalg.norm(n, axis=1, keepdims=True)
        W = np.tile(P.W[0], (6, 1))
        parts += [strap(p, n, .015, W)] + buckle(p[0] + n[0] * .002, p[1] - p[0], n[0], .017, W[0])
    return parts


TAPER = [(-.02, .0440), (.05, .0455), (.10, .0425), (.14, .0362), (.18, .0290), (.205, .0250), (.33, .0240)]


def lower(kit, side, t):
    """The vambrace: closed round the forearm, cut low within the elbow, its end inside the gauntlet's cuff."""
    k = kit.k
    S = Sleeve(kit.of(t + 'Forearm'), square=2.05)
    # (a taper of its own, not the flesh's, which widens to the thumb: slim enough at the wrist for the cuff over it)
    S.front, S.back, S.left, S.right = (keyed(TAPER, S.ys / k, True) * k for _ in range(4))
    S.drawn_in(.02 * k, .06 * k, .12)
    top = lambda a: .055 + .018 * np.clip(np.cos(r_(a)), 0, 1) ** 1.5 + .006 * np.clip(-np.cos(r_(a - 90)), 0, 1) + .019 * np.clip(-np.cos(r_(a)), 0, 1) + .005 * np.abs(np.sin(r_(a)))
    fan = lambda a, v: flutes(a / 22.5, .0052, .9) * smooth(.06, .2, v) * (1 - smooth(.45, .75, v)) * (np.abs((a - 110 + 180) % 360 - 180) < 86) if kit.near else 0 * a
    P = tube_plate(kit, S, side, top, .206, -90, 270, .0034, B[t + 'Forearm'], kit.pick(7, 3, 2), kit.pick(np.concatenate([np.arange(-78.75, 205, 11.25), [225, 247]]), 6, 4), fan, wrap=True)
    parts = P.parts
    if kit.near:
        from plates import border, bordered
        p, n, W, _ = P.edge('top')
        q = lambda x: np.concatenate([x, x[:1]])
        parts.append(border(bordered(kit, q(p) + q(n) * .0006, q(n), .0028, q(W))))
        # its hinges before and behind, and the two straps within
        P.rivets([(r + d, c + e) for r in (2.2, 4.6) for c in (7, 23) for d in (-.22, .22) for e in (-.3, .3)], .0021)
        a = np.linspace(-140, -40, 7)
        for y in (.120, .180):
            p = S.point(np.full(7, y * k), turned(r_(a), side), .0085 * k)
            n = S.outward(p)
            n /= np.linalg.norm(n, axis=1, keepdims=True)
            W = np.tile(P.W[0], (7, 1))
            parts += [strap(p, n, .011, W, thick=.002)] + buckle(p[3] + n[3] * .0012, p[4] - p[2], n[3], .013, W[0])
    return parts


def gussets(kit, side, t):
    """Two narrow plates in the open side of the elbow, one under the rerebrace's end and one under the vambrace's, each turning a quarter from its own: they slide in under them as
    the arm bends and leave only a slit of cloth between."""
    if kit.far:
        return []
    k, parts = kit.k, []
    U, F = upper_arm(kit, t), Sleeve(kit.of(t + 'Forearm'), square=2.05)
    L = U.limb.length / k
    U.drawn_in(U.limb.length, .07 * k, .12)
    F.front, F.back, F.left, F.right = (keyed(TAPER, F.ys / k, True) * k for _ in range(4))
    F.drawn_in(.02 * k, .06 * k, .12)
    for S, share, y0, y1, end in ((U, .24, lambda a: L - .100 + .040 * (1 - np.clip(np.cos(r_(a - 10)), 0, 1)), lambda a: L - .038 - .020 * (1 - np.clip(np.cos(r_(a - 10)), 0, 1)), 'foot'), (F, .76, lambda a: .036 + .020 * (1 - np.clip(np.cos(r_(a - 10)), 0, 1)), lambda a: .096 - .036 * (1 - np.clip(np.cos(r_(a - 10)), 0, 1)), 'top')):
        parts += tube_plate(kit, S, side, y0, y1, -78, 98, .0034, kit.mix(t + 'UpperArm', t + 'Forearm', share if kit.near else .5), 3 if kit.near else 2, 11 if kit.near else 4, rims={end: ('roll', .0020)}, bare=('left', 'right', 'top', 'foot')).parts
    return parts


def build(kit):
    return Mesh.join([Mesh.join(upper(kit, side, t) + couter(kit, side, t) + gussets(kit, side, t) + lower(kit, side, t)).named(t + 'Arm') for side, t in ((1, 'l'), (-1, 'r'))])
