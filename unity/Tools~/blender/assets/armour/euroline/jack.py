"""The poor man's armour, about 1380 to 1480 (photographs 56 to 64): the jack, many layers of linen stitched in upright channels two fingers wide, to mid-thigh, its hem bound, laced or
buckled before; the cape round the neck and shoulders, of mail (59, 60) or quilted like the jack (61 to 63); the linen coif of a man without a helmet (56, 64)."""
import numpy as np
from core import Mesh, smooth, unit, weights
from hats import head_r, many, place, turn
from padding import crumple
from shapes import clip, face_out, loops, resample, sheet, tube
from shells import cloth, hole, quilt, sway, weigh

r_ = np.radians
OVER, FOOT = .0075, .705
CHANNELS = 30                     # round him


def ridge(phi, n=CHANNELS):
    return np.abs(np.sin(np.asarray(phi, float) * n / 2)) ** .45


def out(kit, y, phi):
    if not kit.near:
        return OVER + .003
    y, phi = np.asarray(y, float), np.asarray(phi, float)
    belt = -.0060 * np.exp(-((y - 1.030) / .016) ** 2) + .0040 * np.exp(-((y - 1.070) / .022) ** 2)
    return OVER + .0050 * ridge(phi) - .0030 + belt + .0022 * crumple(phi, y) + .0035 * smooth(.95, FOOT, y) * np.sin(4 * phi + .5)


def neck(phi):
    return .982 - .030 * np.clip(np.cos(phi), 0, 1) ** 1.5


def coat(kit):
    S, cols = quilt(kit), kit.pick(CHANNELS * 4, 14, 8)
    phi = np.linspace(-np.pi, np.pi, cols, endpoint=False) + 1e-4
    s0 = S.s(np.full(cols, 1.33), phi)
    rows = [S.up(s0 + (neck(phi) - s0) * t, phi, OVER + (.0050 * ridge(phi) - .0030 if kit.near else .003)) for t in np.linspace(1, 0, kit.pick(7, 3, 2))[:-1]]
    rows += [S.on(np.full(cols, y), phi, out(kit, y, phi)) for y in np.linspace(1.33, FOOT, kit.pick(24, 7, 5))]
    p, n = (np.array([r[i] for r in rows]) for i in (0, 1))
    if kit.near:                      # (its channels stitched flat round the armholes, the edge over the sleeve's head)
        rim = smooth(.34, .04, hole(kit, p.reshape(-1, 3))).reshape(p.shape[:2])
        p = p + n * (rim * (.0085 + .0050 * (1 - ridge(phi))))[..., None] * kit.k
    whole, *inside = cloth(kit, p, n, phi, 'cloth', wrap=True, lining='cloth_dark', deep=3, thick=.010)
    m, cut_ = clip(whole, hole(kit, whole.v))
    parts = [m, *inside]
    if not kit.near:
        return parts
    nn = m.normals()[0]
    for path, closed in loops(cut_):
        if len(path) >= 6:
            q, w, up = resample(m.v[path], 46, closed, (m.W[path], nn[path]))
            parts.append(tube(q - up * .0030, .0044, w, 'cloth', 5, closed, up=up))
    e = p[-1][::2] - n[-1][::2] * .0045      # its hem bound
    parts.append(tube(e, .0068, weigh(kit, e, phi[::2]), 'cloth_dark', 6, True, up=n[-1][::2], sway=sway(kit, e)))
    y = np.linspace(FOOT + .004, 1.365, 30)
    q, up = S.on(y, 0 * y + r_(1), out(kit, y, 0 * y) + .0010)
    parts.append(tube(q, .0034, weigh(kit, q, 0 * y), 'cloth_dark', 4, up=up, sway=sway(kit, q)))
    return parts


def laces(kit):
    """Leather points in pairs down its front, each tied in a small knot."""
    if not kit.near:
        return []
    S, parts = quilt(kit), []
    for i, h in enumerate((1.335, 1.265, 1.195, 1.125, .955, .885)):
        a = np.linspace(-.12, .12, 5)
        p, n = S.on(h + .004 * np.sin(a * 20), a, out(kit, h, a) + .0030)
        parts.append(tube(p, .0020, weigh(kit, p, a), 'leather', 4, up=n, sway=sway(kit, p)))
        for s, long in ((-1, .034), (1, .026 + .006 * (i % 2))):
            t = np.linspace(0, 1, 4)
            b = .015 * s + .05 * s * t
            p, n = S.on(h - long * t ** 1.2, b, out(kit, h - long * t, b) + .0032)
            parts.append(tube(p, .0017, weigh(kit, p, b), 'leather', 3, up=n, sway=sway(kit, p)))
    return parts


def cape(kit, zone):
    """From close under the chin, down the neck and out over the shoulders a hand's breadth; it goes with the neck above and lies on the chest below."""
    k, S, mail = kit.k, quilt(kit), zone == 'mail'
    if kit.far:
        return []
    cols = kit.pick(64 if mail else 84, 12, 0)
    phi = np.linspace(-np.pi, np.pi, cols + 1)
    c, s = np.cos(phi), np.sin(phi)
    ripple = (.0050 * ridge(phi, 28) - .001) if kit.near and not mail else .0016 * np.sin(phi * 9) if kit.near else 0 * phi
    ring = lambda y, f, b, w: np.stack([(-.012 + ((np.abs(c) / np.where(c > 0, f, b)) ** 2.1 + (np.abs(s) / w) ** 2.1) ** (-1 / 2.1) * c + (y - 1.42) * .10), y - .022 * np.clip(c, 0, 1) ** 2 + .010 * (1 - c), ((np.abs(c) / np.where(c > 0, f, b)) ** 2.1 + (np.abs(s) / w) ** 2.1) ** (-1 / 2.1) * s], 1) * k
    G = [ring(*v) for v in kit.pick(((1.478, .080, .086, .079), (1.462, .083, .090, .083), (1.445, .087, .097, .090)), ((1.470, .083, .092, .084),), ())]
    # over the coat's shoulders: down the shell, farther before and behind than over the arms
    s0 = np.full(cols + 1, .975)
    foot = S.s(1.300 - .012 * np.cos(2 * phi), phi)
    for t in kit.pick(np.linspace(0, 1, 9), (0.1, .55, 1.0), ()):
        G.append(S.up(s0 + (foot - s0) * t, phi, OVER + .0085 + .004 * smooth(0, .3, t) + kit.pick(0, .004, 0))[0])
    G = np.array(G)
    G[1:-1] = (G[:-2] + 2 * G[1:-1] + G[2:]) / 4
    way = unit((G - (G.mean(1, keepdims=True) - [0, .05, 0])) * [1, 1.0, 1])
    G = G + way * ripple[None, :, None]
    up = smooth(1.425 * k, 1.470 * k, G[..., 1]).ravel()
    W = weights(len(up), {'chest': 1 - up, 'neck': up}, kit.bones)
    m = face_out(sheet(G, len(G), cols + 1, W, zone), way.reshape(-1, 3))
    if mail:
        m.uv[:, 0] = np.tile(phi, len(G)) * .840 / (2 * np.pi)
    if not kit.near:
        return [m]
    back = m.copy(m.v - way.reshape(-1, 3) * .004)
    back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
    parts = [m, back]
    col = lambda r: weights(cols, {'chest': 1 - (r == 0), 'neck': float(r == 0)}, kit.bones)
    parts.append(tube(G[0][:-1], .0045, col(0), 'leather' if mail else zone, 5, True, up=way[0][:-1]))
    if not mail:
        parts.append(tube(G[-1][:-1] - way[-1][:-1] * .002, .0050, col(1), zone, 5, True, up=way[-1][:-1]))
    return parts


def linen(kit):
    """The coif: close over the head, a seam from the brow to the nape, tied under the chin."""
    cols, rows = kit.pick(34, 10, 7), kit.pick(12, 4, 3)
    az = np.arange(cols) * 2 * np.pi / cols
    a = np.degrees(np.abs((az + np.pi) % (2 * np.pi) - np.pi))
    low = .058 - .135 * smooth(48, 74, a) - .022 * smooth(110, 170, a)
    t = np.linspace(0, 1, rows)[:, None]
    Y = low[None] + (.119 - low[None]) * t
    r = np.array([head_r(kit, az, float(v)) if np.ndim(v) == 0 else np.array([head_r(kit, np.array([b]), h)[0] for b, h in zip(az, v)]) for v in Y])
    dome = np.sqrt(np.clip(1 - (np.maximum(Y - .055, 0) / .0645) ** 2, 0, 1))
    r = np.where(Y < .055, r + .0060, np.minimum(r + .0060, (np.array([head_r(kit, np.array([b]), .055)[0] for b in az])[None] + .0062) * np.maximum(dome, .02)))
    if kit.near:
        r = r + .0014 * np.sin(az * 6 + 30 * Y) * smooth(0, .2, t) + .0022 * np.exp(-(np.abs(np.sin(az)) / .05) ** 2)
    G = np.stack([r * np.cos(az), Y, r * np.sin(az)], -1)
    n = unit(G - [0, .01, 0])
    m = face_out(sheet(place(kit, G), rows, cols, many(kit, rows * cols), 'patch', wrap=True), turn(kit, n))
    if not kit.near:
        return [m]
    parts = [m, tube(place(kit, G[0]), .0026, many(kit, cols), 'patch', 5, True)]
    for s in (1, -1):
        y = np.array([-.066, -.092, -.116])
        b = r_(np.array([64, 44, 4.0])) * s
        q = np.array([head_r(kit, np.array([x]), h)[0] for x, h in zip(b, y)]) + .005
        parts.append(tube(place(kit, np.stack([q * np.cos(b), y, q * np.sin(b)], 1)), .0034, many(kit, 3), 'patch', 4, squash=.4, up=turn(kit, np.stack([np.cos(b), 0 * b, np.sin(b)], 1))))
    return parts


def build(kit):
    out_ = {'jack': coat(kit), 'jack.laces': laces(kit), 'mail.cape': cape(kit, 'mail'), 'quilt.cape': cape(kit, 'cloth'), 'helmet.linen': linen(kit)}
    return {n: Mesh.join(p) for n, p in out_.items() if p}
