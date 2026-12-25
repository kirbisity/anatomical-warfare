"""The sleeves of the padded jacket under the coat: the armour's own under-layer on the arm, from inside the coat's armhole to the wrist, so
the lames are cut to it and no bare arm shows between them. They bend with the arm."""
import numpy as np
from core import B, Mesh, smooth, unit, weights
from shapes import face_out, sheet, tube

OUT = .003                       # over the limb with the game's own shirt


def weigh(kit, t, y, n):
    """By the place down the arm: the chest's inside the armhole, then through the lames' own shares of the shoulder's and the elbow's turn, so
    the cloth goes round a joint without folding in on itself."""
    up = kit.body.lengths['upperArm']
    W = np.zeros((len(y), kit.bones))
    for a, b, lo, hi, c in (('chest', t + 'UpperArm', -.03 * kit.k, .075 * kit.k, (0, .4, .8, 1)), (t + 'UpperArm', t + 'Forearm', up - .05 * kit.k, up + .05 * kit.k, (0, .2, .4, .6, .8, 1))):
        if not kit.near:
            c = ((0, .12, 1) if a == 'chest' else (0, .5, 1)) if kit.crowd else (0, 1)      # (the crowd cap's own share: arms.py)
        bones = [kit.mix(a, b, q) for q in c]
        W = np.pad(W, ((0, 0), (0, kit.bones - W.shape[1])))
        s = np.clip((y - lo) / (hi - lo), 0, 1) * (len(c) - 1)
        first = b.endswith('Forearm')
        have = W[:, B[a]].copy() if first else np.ones(len(y))
        if first:
            W[:, B[a]] = 0
        for i, q in enumerate(bones):
            W[:, q] += have * np.clip(1 - np.abs(s - i), 0, 1)
    return np.repeat(W / W.sum(1, keepdims=True), n, 0)


def build(kit):
    return Mesh.join([m for t in 'lr' for m in arm(kit, t)]).named('sleeves')


def arm(kit, t):
    k, U, F = kit.k, kit.of(t + 'UpperArm'), kit.of(t + 'Forearm')
    cols = kit.pick(16, 6, 4)
    az = np.arange(cols) * 2 * np.pi / cols
    along = np.concatenate([np.linspace(-.045 * k, U.length - .012, kit.pick(11, 3, 2)), U.length + np.linspace(.012, .268 * k, kit.pick(10, 3, 2))])
    g = []
    for y in along:
        at = np.full(cols, y)
        full = .004 * np.sin(np.pi * np.clip(y / U.length, 0, 1)) * (y < U.length) - .024 * smooth(.075, .025, y / k)      # (close under the cap)
        fold = (.0012 * np.sin(y * 150 + 3 * np.sin(az)) + .0010 * np.sin(y * 230 + az * 2)) * smooth(.05, .12, y) if kit.near else 0
        if y < U.length:
            r = U.radius(at, az, wide=.01) + OUT + full + fold + .034 * k * smooth(.06, -.03, y / k) * np.clip(np.sin(az) * (1 if t == 'l' else -1), 0, 1)      # (full under the arm, where it is set in inside the coat)
            g.append(U.world(at, az, r))
        else:
            r = F.radius(at - U.length, az, wide=.01) + OUT + full + fold
            g.append(F.world(at - U.length, az, r))
    g = np.array(g)
    way = unit(g - g.mean(1, keepdims=True)).reshape(-1, 3)
    p = g.reshape(-1, 3)
    parts = [face_out(sheet(p, len(along), cols, weigh(kit, t, along, cols), 'sleeve', wrap=True), way)]
    if kit.near:
        parts.append(tube(g[-1], .0035, weights(cols, {t + 'Forearm': 1}, kit.bones), 'cloth_dark', 5, True, up=way[-cols:]))
    return parts
