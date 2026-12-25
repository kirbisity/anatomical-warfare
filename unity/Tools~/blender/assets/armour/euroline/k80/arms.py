"""The arm below the shoulder: rerebrace, the winged couter with a lame above and below it, vambrace. The rerebrace is open inside the arm, where the
doublet shows; the couter's plates are sectors of one round about the elbow (joint.py)."""
import numpy as np
from around import mirrored, tube_plate, turned
from core import B, Mesh, apply, keyed, smooth
from joint import Round, Sleeve
from plates import Plate, bow, buckle, flutes, strap

r_ = np.radians


def elbow(kit, side, t):
    """The round the couter's plates share."""
    F = kit.body.bind[B[t + 'Forearm']]
    U = kit.body.bind[B[t + 'UpperArm']]
    face = -(F[:3, 0] + U[:3, 0])
    R = Round(kit, F[:3, 3], face, -(F[:3, 1] + U[:3, 1]), .0625 * kit.k, np.array([(-88, .0940), (-80, .0905), (-60, .0850), (-40, .0785), (0, .0740), (40, .0790), (60, .0865), (80, .0915)]) * [1, kit.k], square=3.3)
    out = np.array([0, 0, side])
    R.sign = 1 if R.across @ out > 0 else -1          # which way along its axis is out from the body
    R.middle = -.0015 * R.sign * kit.k
    return R


# the wings' outlines: degrees round from the open side (90 up, 180 the elbow's point): m
WING = [(-180, .066), (-145, .052), (-105, .053), (-78, .066), (-62, .080), (-50, .086), (-32, .066), (-14, .046), (0, .041), (14, .046), (32, .067), (50, .089), (62, .083), (78, .068), (105, .054), (145, .052), (180, .066)]


def couter(kit, side, t):
    R, k = elbow(kit, side, t), kit.k
    up, fore = t + 'UpperArm', t + 'Forearm'
    half = B[fore] if kit.far else kit.mix(up, fore, .5)
    parts = []
    if kit.near:
        for lo, hi, share, over in ((34, 80, .25, -.0030), (-85, -34, .75, -.0030)):
            parts += R.lame(lo, hi, over * k, kit.mix(up, fore, share), 11, 3, wide=.93, bare=('foot' if lo > 0 else 'top',), rims={'top' if lo > 0 else 'foot': ('roll', .0015)}).parts
    # the cop: drawn out to a point behind, a crease across it from side to side
    point = lambda u, v: .020 * np.clip(1 - np.abs(u) / .55, 0, 1) ** 1.6 * np.clip(1 - np.abs(v - .5) / .5, 0, 1) ** 1.3 + (.0022 * np.clip(1 - np.abs(v - .5) / .12, 0, 1) if kit.near else 0)
    parts += R.lame(lambda q: -58 - 6 * (1 - np.abs(q)), lambda q: 58 + 6 * (1 - np.abs(q)), 0, half, kit.pick(15, 5, 3), kit.pick(9, 3, 2), wide=.90, relief=point if not kit.far else None,
                    rims={'top': ('rope', .0032), 'foot': ('rope', .0032)}, band={'top': 1, 'foot': 1} if kit.near else None).parts
    if kit.far:
        return parts
    for s, size in ((R.sign, 1.0), (-R.sign, .66)):
        reach = np.array(WING) * [1, size * k]
        if not kit.near:
            reach = reach[::4]
        fl = lambda u, v: flutes(np.where(np.abs(u) < 140, u / 24.0, np.nan), .0056 * (s == R.sign), .9) * smooth(.25, .6, v) * (1 - smooth(.90, 1, v)) if kit.near else 0 * u
        W = R.wing(s, reach, (.0065 if s == R.sign else .0020) * k, half, kit.pick(31 if s == R.sign else 16, 5, 0), kit.pick(4 if s == R.sign else 3, 2, 0), flare=(.013 if s == R.sign else .002) * k, relief=fl, inner=s == R.sign, rims={'foot': ('rope', .0032)}, band={'foot': 1} if kit.near else None, start=.02)
        parts += W.parts
        if kit.near and s == R.sign:
            c, n = W.p[2, 15], W.n[2, 15]
            parts += bow(c, n, R.up, .034, W.W[0], 'trim')
    return parts


def upper(kit, side, t):
    """The rerebrace: from under the pauldron's lames to above the elbow, open inside the arm."""
    k = kit.k
    S = Sleeve(kit.of(t + 'UpperArm'))
    L = S.limb.length / k
    S.drawn_in(S.limb.length, .07 * k, .12)
    bone = B[t + 'UpperArm']
    fan = lambda a, v: flutes((a - 95) / 24.0, .0058, .9) * smooth(.36, .6, v) * (1 - smooth(.62, .85, v)) * (np.abs(a - 95) < 100) if kit.near else 0 * a
    foot = lambda a: L - .062 - .014 * np.clip(np.cos(r_(a)), 0, 1) - .010 * np.clip(-np.cos(r_(a)), 0, 1)
    cols = np.concatenate([[-34, -25], np.arange(-13, 204, 12.0), [202]])
    P = tube_plate(kit, S, side, kit.pick(.108, .100, .02), foot, -34, 202, .0042, bone, kit.pick(6, 2, 2), kit.pick(cols, 6, 4), fan, rims={'left': ('roll', .0018), 'right': ('roll', .0018), 'foot': ('roll', .0020)})
    parts = P.parts
    if kit.near:
        Q = tube_plate(kit, S, side, lambda a: L - .100 - .012 * np.clip(np.cos(r_(a)), 0, 1), lambda a: foot(a) + .001, -37, 206, .0084, bone, 3, 17, rims={'left': ('roll', .0016), 'right': ('roll', .0016), 'top': ('roll', .0014), 'foot': ('roll', .0018)})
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


TAPER = [(-.02, .0455), (.05, .0475), (.10, .0450), (.14, .0380), (.18, .0290), (.205, .0250), (.33, .0240)]


def lower(kit, side, t):
    """The vambrace: closed round the forearm, cut low within the elbow, its end inside the gauntlet's cuff."""
    k = kit.k
    S = Sleeve(kit.of(t + 'Forearm'), square=2.05)
    # (a taper of its own, not the flesh's, which widens to the thumb: slim enough at the wrist for the cuff over it)
    S.front, S.back, S.left, S.right = (keyed(TAPER, S.ys / k, True) * k for _ in range(4))
    S.drawn_in(.02 * k, .06 * k, .12)
    top = lambda a: .055 + .034 * np.clip(np.cos(r_(a)), 0, 1) ** 1.5 + .006 * np.clip(-np.cos(r_(a - 90)), 0, 1) + .019 * np.clip(-np.cos(r_(a)), 0, 1) + .005 * np.abs(np.sin(r_(a)))
    fan = lambda a, v: flutes(a / 22.5, .0052, .9) * smooth(.06, .2, v) * (1 - smooth(.45, .75, v)) * (np.abs((a - 110 + 180) % 360 - 180) < 86) if kit.near else 0 * a
    P = tube_plate(kit, S, side, top, .206, -90, 270, .0034, B[t + 'Forearm'], kit.pick(7, 3, 2), kit.pick(np.concatenate([np.arange(-78.75, 205, 11.25), [225, 247]]), 6, 4), fan, wrap=True)
    parts = P.parts
    if kit.near:
        from plates import border, rope
        p, n, W, _ = P.edge('top')
        q = lambda x: np.concatenate([x, x[:1]])
        parts.append(border(rope(q(p) + q(n) * .0006, q(n), .0028, q(W))))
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


def build(kit):
    return Mesh.join([Mesh.join(upper(kit, side, t) + couter(kit, side, t) + lower(kit, side, t)).named(t + 'Arm') for side, t in ((1, 'l'), (-1, 'r'))])
