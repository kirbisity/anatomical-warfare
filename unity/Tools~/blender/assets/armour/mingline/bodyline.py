"""The line of the soldiers' coats: the officer's shell (../ming/coat.py), but hanging nearly straight from the breast and bagging a little over the sash, as a coat with iron in it does."""
import numpy as np
from coat import surface as shell
from core import smooth


def bag(kit, s, phi):
    T, k = kit.trunk, kit.k
    s, phi = np.broadcast_arrays(np.asarray(s, float), np.asarray(phi, float))
    y = (T.low + (T.breast - T.low) * np.minimum(s / T.split, 1.0)) / k
    key = 'widest'
    if key not in kit.limb:
        a = np.linspace(0, 2 * np.pi, 97)
        h = np.linspace(.55 * T.split, T.split * 1.05, 14)
        w = np.array([T.radius(np.full(97, v), a) for v in h]).max(0)
        kit.limb[key] = (a, w)
    a, w = kit.limb[key]
    wide = np.interp(phi % (2 * np.pi), a, w)
    level = smooth(1.030, 1.062, y) * (1 - smooth(1.17, 1.26, y))
    over = .0075 * np.exp(-((y - 1.066) / .020) ** 2)
    # (less at the sides, where the arms hang)
    side = 1 - .45 * np.exp(-((np.abs((phi + np.pi) % (2 * np.pi) - np.pi) - 1.57) / .45) ** 2)
    return (np.maximum(0, wide - T.radius(s, phi)) * .80 * level + over) * side


def surface(kit, s, phi, out=0.0):
    return shell(kit, s, phi, bag(kit, s, phi) + out)


def s_at(kit, y, phi):
    """Where up the coat each upright line comes to a height."""
    y, phi = np.broadcast_arrays(np.asarray(y, float), np.asarray(phi, float))
    ss = np.linspace(0, 1, 80)
    f = phi.ravel()
    g = surface(kit, np.repeat(ss[:, None], len(f), 1), np.tile(f, (80, 1)))[..., 1]
    g = np.maximum.accumulate(g, 0) + np.arange(80)[:, None] * 1e-7
    return np.array([np.interp(v, g[:, j], ss) for j, v in enumerate(y.ravel())]).reshape(y.shape)
