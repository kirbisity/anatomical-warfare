"""The Qing cut on the shared coat (qing-china-armour 01, 02): brigandine sleeves to the wrist, the apron over the skirts' split, the shoulder boards, and the coat's border."""
import numpy as np
import jacket
import skirt
from bodyline import s_at, surface
from coat import neckline
from core import B, Mesh, smooth, unit
from jacket import DENSE, crowned, r_, weigh_arm
from limbs import sleeve_r
from shapes import face_out, resample, sheet, studs, tube


def sleeve(kit, t):
    """Plates under cloth from the shoulder to the wrist, wide, with a flared cuff."""
    k, U = kit.k, kit.of(t + 'UpperArm')
    inn = 1 if t == 'l' else -1                    # (the arm's own frame has its across to the body's side)
    cols = kit.pick(20, 7, 5)
    az = np.arange(cols) * 2 * np.pi / cols
    end = U.length + .272 * k
    y = np.concatenate([np.linspace(-.050 * k, U.length - .012, kit.pick(12, 3, 2)), np.linspace(U.length + .012, end, kit.pick(12, 3, 2))])
    if kit.far:
        y = np.array([-.03 * k, U.length, end])
    cap = np.clip(-np.sin(az) * inn, 0, 1)
    G = []
    for v in y:
        L, at, r = sleeve_r(kit, t, min(v, U.length + .255 * k), az)
        if L is not U:
            at = at + (v - min(v, U.length + .255 * k))
        r = r * .6 + r.mean() * .4 + kit.pick(.0130, .017, .019) + .016 * k * smooth(U.length + .19 * k, end, v)
        r = r - .012 * k * smooth(.085, .0, v / k) * cap
        if kit.near:
            r = r + .0014 * np.cos(2 * np.pi * v / (DENSE['row'] * k))
        G.append(L.world(at, az, r))
    G = np.array(G)
    way = unit(G - G.mean(1, keepdims=True))
    W = weigh_arm(kit, t, y, cols)
    zone = kit.pick('cloth', 'riveted', 'riveted')
    G, way, W, y = crowned(kit, t, G, way, W, y, cap)
    parts = [face_out(sheet(G, len(y), cols, W, zone, wrap=True), way.reshape(-1, 3))]
    if not kit.near:
        return parts
    e = W[-cols:]
    parts.append(tube(G[-1] - way[-1] * .002, .0058, e, 'trim', 5, True, up=way[-1]))
    i = face_out(sheet(np.stack([G[-1] - way[-1] * .005, G[-3] - way[-3] * .009]), 2, cols, np.concatenate([e, W[-3 * cols:-2 * cols]]), 'plates', wrap=True), np.concatenate([-way[-1], -way[-3]]))
    i.side[:] = 1
    parts.append(i)
    P, N, V = [], [], []
    for i_, v in enumerate(np.arange(.012 * k, end - .014 * k, DENSE['row'] * k)):
        n = 11
        a = (np.arange(n) + (.5 if i_ % 2 else 0)) * 2 * np.pi / n
        lo = min(int(np.searchsorted(y, v)) - 1, len(y) - 2)
        f = (v - y[lo]) / (y[lo + 1] - y[lo])
        g, w = G[lo] * (1 - f) + G[lo + 1] * f, way[lo] * (1 - f) + way[lo + 1] * f
        x = a / (2 * np.pi) * cols
        c0 = np.floor(x).astype(int) % cols
        q = (x - np.floor(x))[:, None]
        ok = -np.sin(a) * inn > (-.35 if v > .04 * k else .1)
        P.append((g[c0] * (1 - q) + g[(c0 + 1) % cols] * q)[ok]); N.append(unit(w[c0])[ok]); V.append(np.full(ok.sum(), v))
    P, N, V = np.concatenate(P), np.concatenate(N), np.concatenate(V)
    parts.append(studs(P, N, DENSE['r'] * k, weigh_arm(kit, t, V, 1)))
    return parts


def apron(kit):
    """The hip apron (前挡): a studded trapezium over the split before."""
    k = kit.k
    rows, cols = kit.pick((9, 9), (3, 3), (2, 2))
    t = np.linspace(0, 1, rows)[:, None]
    u = np.linspace(-1, 1, cols)[None]
    Y = (.985 - .150 * t) * k + 0 * u
    A = u * (r_(19) + r_(9) * t)
    p, n = skirt.ring(kit, Y, A, .030 + .010 * t)
    W = jacket.weigh(kit, p.reshape(-1, 3), A)
    m3 = n.reshape(-1, 3)
    sw = skirt.sway_at(kit, p.reshape(-1, 3)[:, 1])
    m = sheet(p, rows, cols, W, kit.pick('cloth', 'riveted', 'riveted'), kit.pick(.0065, 0, 0), m3, inner_zone='plates', sway=sw)
    if not kit.near:
        return [face_out(m, m3)]
    rim = lambda g: np.concatenate([g[:, 0], g[-1, 1:], g[-2::-1, -1], g[0, -2::-1]])
    q, nn = resample(rim(p), 60, True, (rim(n),))
    a = np.arctan2(q[:, 2], q[:, 0] - kit.trunk.x0)
    parts = [m, tube(q - unit(nn) * .002, .0062, jacket.weigh(kit, q, a), 'trim', 5, True, up=unit(nn), sway=skirt.sway_at(kit, q[:, 1]))]
    P, N, F = [], [], []
    for i, h in enumerate(np.linspace(.16, .84, 5)):
        for x in np.linspace(-.8, .8, 7) + (.13 if i % 2 else 0) - (.065):
            f = x * (r_(19) + r_(9) * h)
            g, w = skirt.ring(kit, np.array([(.985 - .150 * h) * k]), np.array([f]), .0305 + .010 * h)
            P.append(g[0]); N.append(w[0]); F.append(f)
    P, N, F = np.array(P), np.array(N), np.array(F)
    parts.append(studs(P, N, DENSE['r'] * k, jacket.weigh(kit, P, F), sway=skirt.sway_at(kit, P[:, 1])))
    return parts


def border(kit):
    """The coat's border: down the front, and round its foot over the belt."""
    if not kit.near:
        return []
    T, k = kit.trunk, kit.k
    y = np.linspace(1.045, 1.375, 20) * k
    parts = []
    for side in (1, -1):
        a = np.full(len(y), side * .085)
        s = s_at(kit, y, a)
        q = surface(kit, s, a, .0022)
        parts.append(tube(q, .0085, T.weigh(q, kit.bones), 'trim', 5, up=T.normal(s, a), squash=.28))
    return parts


