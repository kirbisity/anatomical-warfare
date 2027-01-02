"""The white cloak of a knight of the Temple (photographs 01, 04; the Rule gives it to the knights alone, the sergeants go in black or brown): a half circle of wool thrown back over both
shoulders, held by a cord across the breast, hanging behind him to the calf in deep folds, the red cross on its left shoulder. It hangs on three chains of hinges from between the shoulders,
solved as his skirts are: it falls by its weight, lies on his seat, his thighs and his horse, and keeps off the ground; the wind stirs its foot."""
import numpy as np
import hang
from core import B, Mesh, apply, nearest_on, smooth, unit, weights
from drape import four
from hang import Capsule
from marks import rounded, ears, divided
from plates import border
from shapes import face_out, sheet, studs, tube

r_ = np.radians
ROOT, FOOT = 1.235, .470          # the hinge line behind him, and the hem
COVERS = {'cloak': []}


def exits(skin, d, start):
    """Where rays from inside his chest leave him."""
    A, C, D = (skin.v[skin.f[:, i]] for i in range(3))
    e1, e2, s = C - A, D - A, start - A
    out = []
    for ray in d:
        h = np.cross(ray, e2)
        k = np.einsum('ij,ij->i', e1, h)
        k = np.where(np.abs(k) < 1e-12, 1e-12, k)
        u, q = np.einsum('ij,ij->i', s, h) / k, np.cross(s, e1)
        v, t = (q @ ray) / k, np.einsum('ij,ij->i', e2, q) / k
        t = t[(u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0)]
        out.append(start + ray * (t.max() if len(t) else .12))
    return np.array(out)


def shoulders(kit, u, rows):
    """The yoke: from his neck over the shoulders' slope to between the blades. u: -1 his right edge to 1 his left."""
    k, skin = kit.k, kit.body.region('skin', ['skin'])
    start = np.array([-.012, 1.300, 0]) * k
    g = []
    for q in np.linspace(0, 1, rows):
        wide = r_(128 - 56 * q)                   # (round from behind: at the neck nearly to the front, below only the back)
        lean = r_(66 - 76 * q)
        a = np.pi - u * wide
        d = np.stack([np.cos(lean) * np.cos(a), np.full(len(u), np.sin(lean)), np.cos(lean) * np.sin(a)], 1)
        g.append(exits(skin, d, start) + d * (.046 + .006 * q) * k)
    g = np.array(g)
    for _ in range(6):                                    # (cloth does not follow the blades and the spine between them)
        m = g.copy()
        m[:, 1:-1] = g[:, 1:-1] * .5 + (g[:, :-2] + g[:, 2:]) * .25
        m[1:-1] = m[1:-1] * .5 + (m[:-2] + m[2:]) * .25
        g = m
    return g


def hanging(kit, u, y, edge):
    """Below the blades: a slack curtain, wider and deeper folded to the foot. `edge`: the yoke's last row, which it goes on from."""
    k = kit.k
    t = (ROOT - y) / (ROOT - FOOT)
    half = .222 + .098 * t ** .8
    fold = (.5 - .5 * np.cos(u * 3.5 * 2 * np.pi)) * (.012 + .040 * t) * smooth(0, .25, t) if kit.near else 0 * u
    x = -(.205 + .055 * smooth(0, .35, t) + .030 * t) + .075 * np.abs(u) ** 2.2 - fold
    free = np.stack([x, np.full(len(u), y), half * u], 1) * k
    s = smooth(0, .22, t)
    down = edge + np.array([0, (y - ROOT) * k, 0]) + [-.06 * k * smooth(0, .3, t), 0, 0]
    return down * (1 - s) + free * s


def build(kit):
    k = kit.k
    cols, top = kit.pick(43, 11, 5), kit.pick(11, 4, 2)
    u = np.linspace(-1, 1, cols)
    yoke = shoulders(kit, u, top)
    ys = np.linspace(ROOT, FOOT, kit.pick(20, 5, 3))[1:]
    low = yoke[-1].copy()
    low[:, 1] = ROOT * k
    G = np.concatenate([yoke[:-1], low[None], [hanging(kit, u, y, low) for y in ys]])
    rows = len(G)
    Y = G[..., 1] / k
    # ---- what carries it: the shoulders' own bones above, three chains behind
    W = np.zeros((rows * cols, kit.bones))
    flat = G.reshape(-1, 3)
    side = flat[:, 2] / k
    c = np.clip((np.abs(side) - .05) / .12, 0, 1) * .55 * smooth(1.26, 1.36, flat[:, 1] / k)
    W[:, B['chest']] = 1 - c
    W[np.arange(len(W)), np.where(side > 0, B['lClavicle'], B['rClavicle'])] += c
    U = np.tile(u, rows)
    t_row = np.repeat(np.concatenate([np.zeros(top), (ROOT - ys) / (ROOT - FOOT)]), cols)
    if kit.far:
        s = smooth(0, .5, t_row) * .8
        W = W * (1 - s)[:, None]
        W[:, B['pelvis']] += s
    else:
        L = lambda t, y: kit.of(t + 'Thigh').world(np.array([y * k]), np.array([0.0]), np.array([0.0]))[0]
        seat = Capsule('pelvis', np.array([-.03, .80, .05]) * k, np.array([-.03, .80, -.05]) * k, .232 * k, .232 * k)
        loins = Capsule('spine', np.array([-.01, 1.10, .04]) * k, np.array([-.01, 1.10, -.04]) * k, .185 * k, .185 * k)
        leg = lambda t: Capsule(t + 'Thigh', L(t, .12), L(t, .40), .170 * k, .165 * k)
        calf = lambda t: Capsule(t + 'Shin', apply(kit.body.bind[B[t + 'Shin']], np.array([0, .02, 0]) * k), apply(kit.body.bind[B[t + 'Shin']], np.array([0, .20, 0]) * k), .085 * k, .085 * k)
        horse = Capsule('mount', np.zeros(3), np.zeros(3), 0, 0)
        chains = []
        for name, at in (('L', .62), ('M', 0.0), ('R', -.62)):
            line = np.array([[-.185 if y == ROOT else -.245 if y > .6 else -.275, y, at * (.205 if y == ROOT else .27)] for y in ((ROOT, .84, FOOT) if kit.near else (ROOT, FOOT))]) * k
            legs = 'lr' if name == 'M' else name.lower()
            stops = [[loins, seat, horse], [seat] + [leg(t) for t in legs] + [horse]] if kit.near else [[seat] + [leg(t) for t in legs] + [horse]]
            out = np.array([-1.0, 0, 0])
            chains.append(hang.chain(kit, 'cloak.' + name, 'chest', line, axis=unit(np.cross(unit(line[1] - line[0]), out)), limits=(42, 25), stops=stops, halves=(.11,), pushed=100, hang=(1.0, .9), slide=0.0, ground=True))
        W = np.pad(W, ((0, 0), (0, kit.bones - W.shape[1])))
        down = np.maximum(ROOT - flat[:, 1] / k, -.05) * k
        share = np.stack([np.clip((U + .0) / .62, 0, 1), 1 - np.clip(np.abs(U) / .62, 0, 1), np.clip(-U / .62, 0, 1)], 1)
        out = np.zeros_like(W)
        for i, ch in enumerate(chains):
            out += hang.share_out(ch, W, down, .035 * k) * share[:, i:i + 1]
        W = four(out)
    way = np.stack([G[..., 0] - .02 * k, np.maximum(G[..., 1] - 1.32 * k, 0) * 2, G[..., 2] * .35], -1).reshape(-1, 3)
    sway = .55 * smooth(.25, 1, t_row)
    m = face_out(sheet(flat, rows, cols, W, 'cloth', sway=sway), way)
    parts = [m]
    if kit.far:
        return {'cloak': m}
    n = m.normals()[0]
    back = m.copy(m.v - n * .0025)
    back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
    parts.append(back)
    grid = lambda p, q: (np.clip(p, 0, rows - 1.001), np.clip((q + 1) / 2 * (cols - 1), 0, cols - 1.001))

    def on(p, q, lift):
        """A place on it: so many rows down, so far across."""
        i, j = grid(p, q)
        a, b = i.astype(int), j.astype(int)
        f, g = (i - a)[:, None], (j - b)[:, None]
        mix = lambda X: (X[a * cols + b] * (1 - f) + X[(a + 1) * cols + b] * f) * (1 - g) + (X[a * cols + b + 1] * (1 - f) + X[(a + 1) * cols + b + 1] * f) * g
        v = unit(mix(n))
        return mix(flat) + v * lift, v, four(mix(W))
    if kit.near:
        # its hem and edges turned; the collar's edge; the cord across the breast, a knot at either end
        for path in (G[0], G[-1], G[:, 0], G[:, -1]):
            idx = np.array([np.argmin(np.linalg.norm(flat - p, axis=1)) for p in path])
            parts.append(tube(path, .0032, W[idx], 'cloth', 5, up=n[idx]))
        a, b = G[top // 3, 0], G[top // 3, -1]
        q = np.linspace(0, 1, 15)[:, None]
        cord = a * (1 - q) + b * q
        cord[:, 0] += .20 * k * np.sin(np.pi * q[:, 0])
        cord[:, 1] -= .085 * k * np.sin(np.pi * q[:, 0]) ** .7
        skin = kit.body.region('skin', ['skin'])
        vn = skin.normals()[0]
        for _ in range(2):
            t_, p_, bary = nearest_on(skin.v, skin.f, cord)
            w = unit((vn[skin.f[t_]] * bary[..., None]).sum(1))
            lie = np.sin(np.pi * q[:, 0]) > .2
            cord[lie] = (p_ + w * .047 * k)[lie]
        for _ in range(4):
            cord[1:-1] = cord[1:-1] * .5 + (cord[:-2] + cord[2:]) * .25
        Wc = weights(15, {'chest': 1}, W.shape[1])
        parts.append(tube(cord, .0042, Wc, 'sash', 6, up=w))
        parts.append(border(studs(cord[[0, -1]], w[[0, -1]], .012, Wc[:2], 'sash', 8, .7, rings=2)))
    # the cross on the left shoulder
    from brothers import PATTEE
    poly = np.array(PATTEE, float)
    q, f = divided(poly, ears(poly), .22 if kit.near else .6)
    c, v, _ = on(np.array([top * .60]), np.array([.44]), 0)
    along = unit(on(np.array([top * .60 + .5]), np.array([.44]), 0)[0] - on(np.array([top * .60 - .5]), np.array([.44]), 0)[0])
    aside = np.cross(along, v)
    p = c + (q[:, :1] * aside - q[:, 1:] * along) * .135 * k
    t_, p, bary = nearest_on(m.v, m.f, p)
    w = unit((n[m.f[t_]] * bary[..., None]).sum(1))
    parts.append(border(face_out(Mesh(p + w * (.0042 if kit.near else .007), f, four((W[m.f[t_]] * bary[..., None]).sum(1)), 'trim'), w)))
    return {'cloak': Mesh.join(parts)}
