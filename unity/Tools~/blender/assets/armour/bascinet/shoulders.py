"""The spaudler: a close cap on the point of the shoulder and three lames under it, running into the upper cannon.

How it moves. Every plate is a sector of one round about the shoulder's own middle and takes a share of the arm's turn (mix bones), the lower ones more, so
they slide under one another whichever way the arm goes and nothing opens overhead: the cap goes in towards the neck, as the shoulder itself does.
`surface` is that round run on down the arm; the mail, the cannon and the jupon's sleeve lie on the same one."""
import numpy as np
from around import mirrored
from core import B, Mesh, keyed, unit
from fittings import rivets, shadow
from plates import Plate

r_ = np.radians
LONG = .0015                      # m down the arm for each degree past the shoulder's side
ROUND = [(0, .0850), (.03, .0805), (.06, .0752), (.10, .0690), (.15, .0640), (.20, .0605), (.25, .0585), (.32, .0570)]
DEPTH = [(0, .0830), (.03, .0800), (.06, .0745), (.10, .0675), (.15, .0630), (.20, .0600), (.25, .0580), (.32, .0565)]
MIDDLE = [(0, -.0140), (.06, -.0185), (.15, -.0215), (.25, -.0185), (.32, -.0130)]
SHARES = (.60, .85)               # of the arm's turn: the cap, and the two lames under it
CAP = (-26, 60)
LAMES = [(50, 75, 1), (67, 92, 1), (85, 111, 2)]
STEP = .0023
SLEEVE = .0068                    # the jupon's sleeve over the plates


def bones(kit, t):
    a, b = 'chest', t + 'UpperArm'
    if kit.far:
        return [B[b]] * 3
    if kit.crowd:
        return [kit.mix(a, b, .7)] * 2 + [B[b]]
    return [kit.mix(a, b, SHARES[0]), kit.mix(a, b, SHARES[1]), B[b]]


def frame(kit, side, t):
    U = kit.body.bind[B[t + 'UpperArm']]
    d = U[:3, 1]
    o = np.array([0, 0, side], float)
    o = unit(o - d * (o @ d))
    return U[:3, 3], d, o


def far_down(q):
    return np.clip(np.asarray(q, float) - 90, 0, None) * LONG


def flat(q):
    """The shoulder is flatter on its top than at its side: it falls from the neck to the arm."""
    return .0125 * np.clip(np.cos(r_(np.minimum(q, 90))), 0, 1) ** 1.4


def surface(kit, side, t):
    """f(u, q, over): u -1 the front .. 1 the back over the outside of the arm; q 0 the top of the shoulder, 90 its side, and on down the arm."""
    S, d, o = frame(kit, side, t)
    k = kit.k

    def f(u, q, over=0.0):
        u, q, over = np.broadcast_arrays(np.asarray(u, float), np.asarray(q, float), over)
        s, a = far_down(q), u * r_(88)
        R, L, M = (keyed(x, s, True) for x in (ROUND, DEPTH, MIDDLE))
        e = 2 / 2.25
        x = np.sign(a) * np.abs(np.sin(a)) ** e * (L + over)
        r = np.abs(np.cos(a)) ** e * (R + over)
        g = np.minimum(r_(q), np.pi / 2)
        r = r - np.abs(np.cos(a)) ** e * flat(q)
        return S + k * ((M - x)[..., None] * [1.0, 0, 0] - (r * np.cos(g))[..., None] * d + (r * np.sin(g))[..., None] * o + s[..., None] * d)
    return f, S


def tube_at(kit, side, t, u, q, over=0.0):
    """The same round closed under the arm: u -1..1 the whole way round from under it by the front. Above the shoulder's side its rings lean on the armpit."""
    S, d, o = frame(kit, side, t)
    k = kit.k
    u, q, over = np.broadcast_arrays(np.asarray(u, float), np.asarray(q, float), over)
    s, a = far_down(q), u * np.pi
    R, L, M = (keyed(x, s, True) for x in (ROUND, DEPTH, MIDDLE))
    e = 2 / 2.2
    c, x = np.sign(np.cos(a)) * np.abs(np.cos(a)) ** e, np.sign(a) * np.abs(np.sin(a)) ** e
    g = np.minimum(r_(q), np.pi / 2)
    R = R - flat(q)
    top = ((R + over) * np.cos(g))[..., None] * -d + ((R + over) * np.sin(g))[..., None] * o + s[..., None] * d
    under = -(keyed([(0, .93), (.06, .90), (.12, .81), (.22, .84), (.30, .95)], s, True) * keyed(ROUND, np.maximum(s, .05), True) + over)[..., None] * o + np.maximum(s, .05 * (np.asarray(q) < 124))[..., None] * d
    mid, half = (top + under) / 2, (top - under) / 2
    return S + k * (mid + half * c[..., None] + (M - x * (L + over))[..., None] * [1.0, 0, 0])


def weigh(kit, t, q):
    """What cloth on this round rides: at each place what the plate there rides, drawn from one to the next."""
    q = np.asarray(q, float)
    b = bones(kit, t)
    W = np.zeros((len(q), kit.bones))
    keys = [(-52, 0, 0, 0), (-34, .35, 0, 0), (-22, 1, 0, 0), (50, 1, 0, 0), (64, 0, 1, 0), (84, 0, 1, 0), (100, 0, 0, 1), (400, 0, 0, 1)]
    K = np.array(keys, float)
    share = [np.interp(q, K[:, 0], K[:, i]) for i in (1, 2, 3)]
    for i, w in zip(b, share):
        W[:, i] += w
    W[:, B['chest']] += 1 - sum(share)
    return W


def one(kit, side, t):
    f, S = surface(kit, side, t)
    b = bones(kit, t)
    c = S + frame(kit, side, t)[1] * .02 * kit.k
    out = lambda p: p - c
    parts = []
    lames = kit.pick(LAMES, [(52, 112, 2)], [])
    for i, (q0, q1, who) in enumerate(lames):
        over = -STEP * (i + 1) if kit.near else -.004
        u = mirrored(np.linspace(0, 1, kit.pick(8, 3, 0)))
        foot = lambda u, q1=q1: q1 - 7 * np.abs(u) ** 3
        last = CAP[1] if i == 0 else LAMES[i - 1][1]
        above = lambda u, last=last: last - (8 if last == CAP[1] else 7) * np.abs(u) ** 3

        def lame(u, v, q0=q0, foot=foot, above=above, over=over):
            """Its rows: under the one above, two close ones by that one's edge (the line of shadow there), its own foot."""
            if not kit.near:
                return f(u * .97, q0 + (foot(u) - q0) * v, over)
            u, v = np.broadcast_arrays(u, v)
            q = np.array([0 * u + q0, above(u) - .5, above(u) + 1.1, foot(u)])
            n = np.clip(np.floor(v * 3).astype(int), 0, 2)
            w = v * 3 - n
            pick = lambda j: np.take_along_axis(q, j[None], 0)[0]
            return f(u * .97, pick(n) * (1 - w) + pick(n + 1) * w, over)
        P = Plate(kit, lame, u[None], np.linspace(0, 1, kit.pick(4, 2, 0))[:, None], out, b[who], thick=.0020, bare=('top', 'left', 'right'), step=(.02, .02))
        if kit.near:
            shadow(P, 1)
        rivets(P, [(2.4, 1.5), (2.4, 12.5)], .0030, 'steel', 6)
        parts += P.parts

    def cap(u, v):
        a = np.abs(u)
        lo = CAP[1] - 8 * a ** 3 if not kit.far else 112
        hi = CAP[0] + 30 * a ** 2.4                 # its corners round, before and behind
        return f(u * .97, hi + (lo - hi) * v)
    u = mirrored(np.linspace(0, 1, kit.pick(8, 3, 2)))
    P = Plate(kit, cap, u[None], np.linspace(0, 1, kit.pick(11, 4, 3))[:, None], out, b[0], thick=.0016, inner=False, rims={'foot': ('roll', .0013), 'top': ('roll', .0020), 'left': ('roll', .0016), 'right': ('roll', .0016)}, step=(.02, .02))
    if kit.near:
        rivets(P, [(8.8, 1.4), (8.8, 12.6)], .0030, 'steel', 6)

    return parts + P.parts


def build(kit):
    return Mesh.join([Mesh.join(one(kit, side, t)).named(t + 'Shoulder') for side, t in ((1, 'l'), (-1, 'r'))])
