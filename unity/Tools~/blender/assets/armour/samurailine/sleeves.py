"""An ashigaru's cotton sleeve: cut straight and wide from the shoulder, hanging under and behind the arm to the elbow, broken into folds there, and gathered into the top of the forearm's
splints, over which it bags a little. Its splints, its wrist and its bones are the samurai's own sleeve's (../samurai/kote.py)."""
import numpy as np
from around import turned
from core import Mesh, smooth, unit
from kote import END, arm, cap, weigh
from shapes import face_out, sheet

r_ = np.radians
UNDER = 168                       # the way it hangs from the arm (degrees round: 0 before, 90 out, 180 behind)
GATHER = .052                     # down the forearm: where it goes in under the splints' tops


def loose(kit, h, az, L):
    """How far the cloth stands off the arm (m on the 1.742 m man): `h` down the arm, `az` degrees round."""
    below = np.clip(np.cos(r_(az - UNDER)), 0, 1)
    end = smooth(L + GATHER + .010, L + GATHER - .012, h)                  # (nothing past the gathers)
    wide = .012 * smooth(.05, .20, h) + .024 * below ** 1.2 * smooth(.08, .27, h) * smooth(L + .05, L - .02, h)
    bag = .010 * np.exp(-((h - L - GATHER + .020) / .013) ** 2) * (.5 + .5 * below)
    # (close on the side towards the do and the skirt)
    end = end * (1 - .85 * np.clip(-np.sin(r_(az)), 0, 1) ** .7 * smooth(.02, .08, h))
    if not kit.near:
        return (wide + bag * .5) * end
    # the folds run aslant round the elbow from its crook, deep there and shallow behind; long soft ones up the arm
    s = (h - .222 + .016 * np.cos(r_(az - 20)) + .004 * np.sin(r_(2 * az + 40))) / .036
    deep = .0085 * np.exp(-((h - L + .010) / .062) ** 2) * (.55 + .45 * np.cos(r_(az - 10)))
    folds = deep * (.85 * np.cos(2 * np.pi * s) + .25 * np.cos(4 * np.pi * s + 1))
    along = .0034 * np.cos(r_(3 * az + 60 * h / .1)) * smooth(.05, .11, h) * smooth(L - .02, L - .10, h)
    return (wide + bag + folds + along) * end


def sleeve(kit, side, t, lines):
    k = kit.k
    U, F = arm(kit, t, *lines)
    L = U.limb.length
    l, cols = L / k, kit.pick(18, 7, 4)
    az = np.arange(cols) * 360 / cols
    y = np.array(kit.pick(np.concatenate([[-.100, -.070, -.040, -.012, .016, .040, .065, .095, .130, .165, .195], np.arange(.215, l + GATHER + .006, .0088), l + np.array([.075, .11, .15, .19, .222, END, END + .004])]),
                          np.concatenate([[-.09, .0, .06, .20], l + np.array([.0, .040, .10, END])]), np.concatenate([[-.08, .06, .20], l + np.array([.0, END])]))) * k
    g = []
    for h in y:
        off = np.maximum(loose(kit, h / k, az, l), -.004) - (.012 if h == y[-1] and kit.near else 0)
        a, at = turned(r_(az), side), np.full(cols, h)
        g.append(cap(kit, U, side, h, a, off * k) if h < L else F.point(at - L, a, off * k))
    g = np.array(g)
    # (the two bones' rounds meet at the elbow without a step)
    if kit.near:
        i = np.nonzero(np.abs(y / k - l) < .030)[0]
        for _ in range(2):
            g[i] = g[i] * .6 + (g[i - 1] + g[i + 1]) * .2
    way = unit(g - g.mean(1, keepdims=True)).reshape(-1, 3)
    return face_out(sheet(g.reshape(-1, 3), len(y), cols, weigh(kit, t, y, cols), 'sleeve', wrap=True), way)
