"""Woollen hose, cut on the cross and joined: one leg from under the coat to within the shoe, close, with a few folds where it bends and where it is too long."""
import numpy as np
from core import B, Mesh, keyed, smooth, unit
from drape import four
from shapes import Limb, face_out, sheet

COVERS = {t + 'Hose': [(t + 'Thigh', .10, 1.1, -180, 180, 'all'), (t + 'Shin', -.1, 1.02, -180, 180, 'all')] for t in 'lr'}


def leg(kit, side, t):
    k = kit.k
    H, S = (Limb(kit.body, t + b, under=('skin',)) for b in ('Thigh', 'Shin'))
    long = kit.body.lengths['thigh'] / k
    cols = kit.pick(18, 7, 5)
    az = np.arange(cols + 1) * 2 * np.pi / cols
    before = np.clip(np.cos(az), 0, 1)
    ys = kit.pick(np.concatenate([np.linspace(.005, long - .085, 9), long + np.linspace(-.065, .075, 11), long + np.linspace(.11, .29, 6), long + np.linspace(.312, .408, 9)]),
                  np.array([.03, .20, long, long + .14, long + .39]), np.array([.03, long, long + .39]))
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
            r = r * .72 + r.mean() * .28 + .0050 * k + kit.pick(0, .003, .004)
            if kit.near:
                bend = np.exp(-(e / .050) ** 2)          # (behind the knee it folds, over it it is stretched)
                r = r + .0034 * bend * np.abs(np.sin(np.pi * (e + .010 * np.sin(az + side)) / .031)) * np.clip(.35 - np.cos(az), 0, 1)
                foot = smooth(.300, .340, e) * smooth(.420, .385, e)
                r = r + .0040 * foot * np.abs(np.sin(np.pi * (e + .008 * np.sin(2 * az + side)) / .026)) + .0012 * np.sin(2 * az + y * 34 + side) * np.sin(y * 21) + .0010 * np.sin(3 * az - 47 * y)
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


def build(kit):
    return {t + 'Hose': leg(kit, side, t) for side, t in ((1, 'l'), (-1, 'r'))}
