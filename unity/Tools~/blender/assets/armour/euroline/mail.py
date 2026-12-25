"""The mail coat over the quilted one: to mid-thigh, its sleeves to the elbow, a slit before and behind for a man who rides or walks far. It is the oldest of them, worn alone by the
foot of 1187 and 1241 and still by poor men two hundred years on. Heavy: it lies in slack folds over the belt and hangs straight."""
import numpy as np
from core import Mesh, smooth
from padding import sleeve
from shapes import clip, tube
from shells import cloth, hole, quilt, sway, weigh

r_ = np.radians
OVER, FOOT = .0065, .700


def out(kit, y, phi):
    if not kit.near:
        return OVER + .004
    y, phi = np.asarray(y, float), np.asarray(phi, float)
    slack = .0060 * np.exp(-((y - 1.066) / .017) ** 2) - .0040 * np.exp(-((y - 1.030) / .013) ** 2)       # (bloused over the belt)
    sag = .0022 * np.sin(y * 85 + 2.0 * np.sin(2 * phi + .6)) * smooth(1.36, 1.25, y) * smooth(1.02, 1.08, y)
    hang = smooth(1.00, .74, y) * (.0060 * np.sin(phi * 8 + .7) + .0030 * np.sin(phi * 13 + 2)) * (1 - .8 * np.exp(-((np.abs(phi) - 1.5) / .5) ** 2))
    return OVER + slack + sag + hang + .003 * smooth(.95, FOOT, y)


def neck(phi):
    return .977 - .026 * np.clip(np.cos(phi), 0, 1) ** 1.5


def coat(kit):
    S, cols = quilt(kit), kit.pick(64, 14, 8)
    phi = np.linspace(-np.pi, np.pi, cols, endpoint=False) + 1e-4
    s0 = S.s(np.full(cols, 1.33), phi)
    rows = [S.up(s0 + (neck(phi) - s0) * t, phi, OVER + kit.pick(0, .004, .004)) for t in np.linspace(1, 0, kit.pick(8, 3, 2))[:-1]]
    rows += [S.on(np.full(cols, y), phi, out(kit, y, phi)) for y in np.linspace(1.33, FOOT, kit.pick(42, 7, 5))]
    p, n = (np.array([r[i] for r in rows]) for i in (0, 1))
    parts = cloth(kit, p, n, phi, 'mail', wrap=True, deep=5, thick=.003)
    a = np.append(phi, phi[0] + 2 * np.pi)
    for m in parts:                   # (whole files of rings round him; the last column meets the first)
        if len(m.uv) == p.shape[0] * (cols + 1):
            m.uv[:, 0] = np.tile(a, p.shape[0]) * 1.000 / (2 * np.pi)
    parts[0], _ = clip(parts[0], hole(kit, parts[0].v))
    if kit.near:                      # the slits
        for f in (0.0, np.pi):
            v = np.linspace(.86, FOOT + .002, 12)
            q, w = S.on(v, 0 * v + f, out(kit, v, 0 * v + f) + .0004)
            parts.append(tube(q, .0026, weigh(kit, q, 0 * v + f), 'cloth_dark', 4, up=w, sway=sway(kit, q)))
    return parts


def build(kit):
    out_ = {'mail.coat': Mesh.join(coat(kit))}
    for side, t in ((1, 'l'), (-1, 'r')):
        out_[t + 'Mail.sleeve'] = Mesh.join(sleeve(kit, side, t, 'mail', .0105, .275, False))
    return out_
