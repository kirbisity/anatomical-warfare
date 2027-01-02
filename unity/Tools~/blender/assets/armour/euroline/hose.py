"""Woollen hose, cut on the cross and joined: one leg from under the coat to within the shoe, close, with a few folds where it bends and where it is too long."""
import numpy as np
from core import B, Mesh, keyed, smooth, unit
from drape import four
from shapes import Limb, face_out, sheet, tube

COVERS = {t + 'Hose': [(t + 'Thigh', .10, 1.1, -180, 180, 'all'), (t + 'Shin', -.1, 1.02, -180, 180, 'all')] for t in 'lr'}


def leg(kit, side, t, more=0.0, bag=0.0):
    k = kit.k
    H, S = (Limb(kit.body, t + b, under=('skin',)) for b in ('Thigh', 'Shin'))
    long = kit.body.lengths['thigh'] / k
    cols = kit.pick(18, 7, 5)
    az = np.arange(cols + 1) * 2 * np.pi / cols
    before = np.clip(np.cos(az), 0, 1)
    ys = kit.pick(np.concatenate([np.linspace(.060, long - .095, 8), long + np.linspace(-.080, .085, 16), long + np.linspace(.115, .275, 6), long + np.linspace(.292, .408, 15)]),
                  np.array([.07, .20, long, long + .14, long + .39]), np.array([.07, long, long + .39]))
    mixes = [kit.mix(t + 'Thigh', t + 'Shin', q) for q in (kit.pick((0, .25, .5, .75, 1), (0, .5, .5, .5, 1), (0, 0, 0, 1, 1)))]
    G, W = [], []
    for y in ys:
        e, s = y - long, float(smooth(-.055, .055, y - long))
        p = 0
        for L, at, share in ((H, y, 1 - s), (S, e, s)):
            if share <= 0:
                continue
            c = np.full(cols + 1, at * k)
            r = L.radius(c, az, wide=.014)
            r = r * .72 + r.mean() * .28 + (.0050 + more + bag * float(smooth(.17, .26, y) * smooth(long - .035, long - .10, y)) * (1 + .25 * np.cos(az * 9))) * k + kit.pick(0, .003, .004) - .016 * k * float(smooth(.17, .06, y))          # (drawn in at its top, far under every coat: its edge stood out of a jack behind)
            if kit.near:
                bend = np.exp(-((e - .004) / .056) ** 2)          # (behind the knee it lies in folds that run up at the sides; over it, it has been knelt in and bags)
                back = np.clip(.45 - np.cos(az), 0, 1.2)
                r = r + .0080 * bend * back * (np.abs(np.sin(np.pi * (e + .016 * np.cos(az) + .006 * np.sin(2 * az + side)) / .036)) ** .6 - .35)
                r = r + .0075 * np.exp(-((e - .022) / .034) ** 2) * np.clip(np.cos(az), 0, 1) ** 1.5 + .0030 * np.exp(-((e - .068) / .016) ** 2) * np.clip(np.cos(az), 0, 1)
                foot = smooth(.300, .340, e) * smooth(.420, .385, e)
                r = r + .0085 * foot * (np.abs(np.sin(np.pi * (e + .012 * np.sin(az + 2 * side) + .006 * np.sin(2 * az + side)) / .029)) ** .7 - .12) * (.75 + .25 * np.sin(az * 2 - side))
                r = r + (.0022 * np.sin(2 * az + y * 34 + side) * np.sin(y * 21) + .0016 * np.sin(3 * az - 47 * y)) * (1 - bend)
            p = p + L.world(c, az, r) * share
        G.append(p)
        w = np.zeros((cols + 1, kit.bones))
        x = float(np.clip((e + .050) / .100, 0, 1)) * 4
        for i, m in enumerate(mixes):
            w[:, m] += max(0, 1 - abs(x - i))
        a = float(smooth(.36, .42, e)) * .5          # (into the shoe with the foot)
        w = w * (1 - a)
        w[:, B[t + 'Foot']] += a
        W.append(w)
    G = np.array(G)
    m = G[:, :-1].mean(1, keepdims=True)
    return face_out(sheet(G, len(ys), cols + 1, four(np.concatenate(W)), 'trim'), unit(G - m).reshape(-1, 3))


def around(kit, side, t, ys, more, zone, cols):
    """Rings round the leg, `more`(e, az) m off his skin, e m below the knee: (places, outward, weights)."""
    k = kit.k
    H, S = (Limb(kit.body, t + b, under=('skin',)) for b in ('Thigh', 'Shin'))
    long = kit.body.lengths['thigh'] / k
    az = np.arange(cols + 1) * 2 * np.pi / cols
    G, W = [], []
    for e in ys:
        s, p = float(smooth(-.055, .055, e)), 0
        for L, at, share in ((H, e + long, 1 - s), (S, e, s)):
            if share > 0:
                r = L.radius(np.full(cols + 1, at * k), az, wide=.014)
                p = p + L.world(np.full(cols + 1, at * k), az, r * .72 + r.mean() * .28 + more(e, az) * k) * share
        G.append(p)
        w = np.zeros((cols + 1, kit.bones))
        x = float(np.clip((e + .050) / .100, 0, 1))
        w[:, B[t + 'Thigh']], w[:, B[t + 'Shin']] = 1 - x, x
        W.append(w)
    G = np.array(G)
    n = unit(G - G[:, :-1].mean(1, keepdims=True))
    return face_out(sheet(G, len(ys), cols + 1, np.concatenate(W), zone), n.reshape(-1, 3)), G, n, W


def roll(kit, side, t):
    """Hose rolled down to below the knee, as men did at work and in heat: a thick uneven roll."""
    if not kit.near:
        return []
    ys = .074 + .030 * np.sin(np.linspace(-1.5, 1.5, 7))
    m = around(kit, side, t, ys, lambda e, az: .005 + .0105 * np.sqrt(np.clip(1 - ((e - .074) / .031) ** 2, 0, 1)) * (1 + .30 * np.sin(2 * az + 2 * side) + .16 * np.sin(5 * az)), 'trim', 18)[0]
    return [m]


def garter(kit, side, t):
    """A strap tied round the hose under the knee, its two ends hanging at the outside: what holds a leg that is not laced to anything."""
    if not kit.near:
        return []
    band = lambda e, az: np.interp(e, [.052, .0535, .0665, .068], [.004, .0125, .0125, .004]) + .0012 * np.sin(5 * az + side)
    m, G, n, W = around(kit, side, t, np.array([.052, .0535, .0665, .068]), band, 'leather', 20)
    at = 4 if side > 0 else 16                                       # (his outer side, a little before)
    parts, down = [m], -unit(G[0].mean(0) - G[-1].mean(0))
    for q, long in ((-1, .070), (1, .056)):
        u = np.linspace(0, 1, 4)[:, None]
        a = G[1][at] + n[1][at] * .004
        across = unit(np.cross(down, n[1][at]))
        p = a + across * q * (.004 + .016 * u ** 1.3) + down * long * u + n[1][at] * .006 * np.sin(u * 3)
        parts.append(tube(p, .0036, np.repeat(W[1][at][None], 4, 0), 'leather', 4, squash=.45, up=np.repeat(n[1][at][None], 4, 0)))
    parts.append(tube(np.array([G[1][at] - across * .009, G[1][at] + n[1][at] * .006, G[1][at] + across * .009]), .0055, np.repeat(W[1][at][None], 3, 0), 'leather', 5))
    return parts


def build(kit):
    out = {}
    for side, t in ((1, 'l'), (-1, 'r')):
        out[t + 'Hose'] = leg(kit, side, t)
        for name, parts in (('Roll', roll(kit, side, t)), ('Garter', garter(kit, side, t))):
            if parts:
                out[t + name] = Mesh.join(parts)
    return out
