"""Torn and burnt cloth, for any sheet of any garment. Say where it is whole, in metres to the nearest tear (`hem`, `holes`, or both: `least`), and `torn` cuts the sheet along that line, chars a band beside
the cut, turns the cloth's other side in, and hangs loose threads from the edge. Cut in the mesh and not in a shader: the shadow, the depth and every level have the same holes, and what is worn under shows."""
import numpy as np
from core import Mesh, smooth, unit
from shapes import clip, loops


def noise(p, f, seed=0):
    """Smooth noise 0..1 at places, `f` cells a metre."""
    q = np.asarray(p, float) * f + seed * 17.31
    i = np.floor(q).astype(np.int64)
    t = q - i
    t = t * t * (3 - 2 * t)

    def at(d):
        x = (i + d).astype(np.uint64)
        h = (x[..., 0] * np.uint64(73856093)) ^ (x[..., 1] * np.uint64(19349663)) ^ (x[..., 2] * np.uint64(83492791)) ^ np.uint64(seed * 2654435 + 11)
        h = (h ^ (h >> np.uint64(13))) * np.uint64(1274126177)
        return ((h ^ (h >> np.uint64(16))) & np.uint64(0xffff)).astype(float) / 65535
    out = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1):
                w = np.where(a, t[..., 0], 1 - t[..., 0]) * np.where(b, t[..., 1], 1 - t[..., 1]) * np.where(c, t[..., 2], 1 - t[..., 2])
                out = out + w * at(np.array([a, b, c]))
    return out


def rough(p, seed=0):
    """What a tear's line wanders by, -1..1: broad and fine together."""
    return (noise(p, 26, seed) - .5) * 1.0 + (noise(p, 70, seed + 1) - .5) * .7 + (noise(p, 190, seed + 2) - .5) * .4


def finer(m, rule, within=.014, least_=.012, times=2):
    """The sheet cut finer beside a tear and nowhere else: every long edge that comes near where `rule`(places) is 0 is halved, on both its triangles alike, so nothing gapes."""
    for _ in range(times):
        v = rule(m.v)
        e = np.concatenate([m.f[:, [0, 1]], m.f[:, [1, 2]], m.f[:, [2, 0]]])
        s = np.sort(e, 1)
        u, inv = np.unique(s, axis=0, return_inverse=True)
        inv = inv.ravel()
        long = np.linalg.norm(m.v[u[:, 0]] - m.v[u[:, 1]], axis=1)
        near = np.minimum(np.abs(v[u[:, 0]]), np.abs(v[u[:, 1]])) < within
        near |= (v[u[:, 0]] > 0) != (v[u[:, 1]] > 0)
        cut = near & (long > least_)
        if not cut.any():
            break
        at = np.full(len(u), -1)
        at[cut] = len(m.v) + np.arange(cut.sum())
        c = u[cut]
        mid = lambda x: np.concatenate([x, (x[c[:, 0]] + x[c[:, 1]]) / 2])
        t = len(m.f)
        q = np.stack([at[inv[:t]], at[inv[t:2 * t]], at[inv[2 * t:]]], 1)      # (the middles of its sides 01, 12, 20, or -1)
        F, of = [], []
        for k in range(t):
            a, b, d = m.f[k]
            x, y, z = q[k]
            g = (x >= 0) * 1 + (y >= 0) * 2 + (z >= 0) * 4
            new = {0: [(a, b, d)], 1: [(a, x, d), (x, b, d)], 2: [(b, y, a), (y, d, a)], 4: [(d, z, b), (z, a, b)], 3: [(x, b, y), (a, x, y), (a, y, d)], 6: [(y, d, z), (b, y, z), (b, z, a)],
                   5: [(z, a, x), (d, z, x), (d, x, b)], 7: [(a, x, z), (x, b, y), (z, y, d), (x, y, z)]}[int(g)]
            F += new
            of += [k] * len(new)
        m = Mesh(mid(m.v), np.array(F), mid(m.W), m.zone[of], mid(m.uv), mid(m.sway), m.side[of], m.part[0])
    return m


def hem(p, level, deep, wide=.05, seed=0):
    """A hem burnt away and torn up in strips: `level`(p) its line's height, `deep` how far up the worst tears run, `wide` a strip's width."""
    lv = level(p) if callable(level) else level
    flat = np.stack([p[:, 0], 0 * p[:, 1] + .3 * p[:, 1], p[:, 2]], 1)
    broad, strip = noise(flat, .45 / wide, seed + 5), np.abs(noise(flat, 1.0 / wide, seed + 9) * 2 - 1)
    return p[:, 1] - lv - deep * (broad ** 1.6 * .75 + .55 * np.clip(.42 - strip, 0, 1) / .42 * broad) - .010 * rough(p, seed)


def holes(p, at, seed=0):
    """Burnt and torn through: [(place, half width, half height)]. No two alike: each a ragged slit, leaning, with a lesser one or two run into it."""
    v = np.full(len(p), 1.0)
    for i, (c, a, b) in enumerate(at):
        rng = np.random.default_rng(seed * 101 + i)
        for j in range(rng.integers(2, 4)):
            size = 1.0 if j == 0 else rng.uniform(.35, .65)
            off = np.array([0, 0, 0]) if j == 0 else np.array([rng.normal(0, .6) * a, rng.uniform(-1.1, 1.1) * b, rng.normal(0, .6) * a])
            d = p - np.asarray(c, float) - off
            lean = rng.normal(0, .35)
            flat = np.hypot(d[:, 0], d[:, 2]) * np.sign(d[:, 2] + d[:, 0] * .3 + 1e-9)
            x, y = flat * np.cos(lean) + d[:, 1] * np.sin(lean), d[:, 1] * np.cos(lean) - flat * np.sin(lean)
            r = (np.abs(x / (a * size)) ** 1.3 + np.abs(y / (b * size)) ** 1.3) ** (1 / 1.3)
            v = np.minimum(v, (r - 1) * min(a, b) * size + 1.15 * min(a, b) * size * rough(p, seed + 31 * i + j))
    return v


def least(*v):
    return np.minimum.reduce(v)


def torn(m, rule, band=.010, char='charred', threads=1.0, both=.0022, inside=.07, seed=0, long=.030, fine=(.012, 2), curl=0.0):
    """The sheet where `rule`(places), the metres to the nearest tear, is over 0. Its inside is turned in only as far as `inside` from an edge: further in nobody sees it. `fine`: how short its edges are cut beside a tear (m), and in how many halvings.
    `curl`: how far a torn edge has drawn up, dry and scorched (m): out or in by turns, most at the edge and gone 45 mm from it."""
    m = finer(m, rule, least_=fine[0], times=fine[1])
    whole = rule(m.v)
    flat = m.v
    if curl:
        near = np.clip(1 - whole / .045, 0, 1) ** 2 * (whole < .9)
        turn = noise(m.v, 13, seed + 21) * 1.7 - .45
        m.v = m.v + (m.normals()[0] * (curl * turn)[:, None] + np.array([0, 1.0, 0]) * (curl * .55 * np.abs(turn))[:, None]) * near[:, None]
    out, cut = clip(m, whole, 0.0)
    if not len(out.f):
        return []
    # (scorched unevenly: here a hair's breadth, there two fingers')
    wide = band * (.25 + 2.2 * noise(flat, 19, seed + 7) ** 2)
    inner, _ = clip(m, whole - wide, 0.0)
    edge, _ = clip(m, np.minimum(whole, wide - whole), 0.0)
    edge.zone[:] = char
    parts = [x for x in (inner, edge) if len(x.f)]
    if both:
        for x in list(parts):
            n = x.normals()[0]
            keep = (rule(x.v)[x.f] < inside + curl).all(1)
            if not keep.any():
                continue
            b = x.copy(x.v - n * both)
            b.f, b.side = x.f[:, ::-1].copy(), np.ones(len(x.f), int)
            parts.append(b.keep(keep))
    if threads and cut:
        parts += strands(out, cut, threads, seed, long, char)
    return parts


def strands(m, cut, share, seed, long, char):
    """Threads hanging out of a cut edge, each a sliver seen from both sides."""
    rng = np.random.default_rng(seed + 3)
    n = m.normals()[0]
    V, F, W, S = [], [], [], []
    for path, closed in loops(cut):
        p = m.v[path]
        step = np.linalg.norm(np.diff(p, axis=0), axis=1)
        walk = np.concatenate([[0], np.cumsum(step)])
        for s in np.arange(rng.uniform(0, .02), walk[-1], .011 / share):
            if rng.random() < .45:
                continue
            i = int(np.searchsorted(walk, s, 'right') - 1)
            i = min(i, len(path) - 2)
            a, along = p[i], unit(p[i + 1] - p[i] + 1e-9)
            L = long * rng.uniform(.25, 1) ** 1.6 * (2.2 if rng.random() < .10 else 1)
            down = unit(np.array([0, -1.0, 0]) + along * rng.normal(0, .35) + n[path[i]] * rng.uniform(.0, .30))
            w = .00065 * rng.uniform(.8, 1.7)
            q = [a - along * w + n[path[i]] * .0006, a + along * w + n[path[i]] * .0006, a + down * L * .55 + along * w * .8, a + down * L + along * rng.normal(0, .004)]
            k = len(V)
            V += q
            W += [m.W[path[i]]] * 4
            S += [m.sway[path[i]]] * 2 + [min(1, m.sway[path[i]] + .3), min(1, m.sway[path[i]] + .6)]
            F += [[k, k + 1, k + 2], [k, k + 2, k + 3], [k + 2, k + 1, k], [k + 3, k + 2, k]]
    if not V:
        return []
    return [Mesh(np.array(V), np.array(F), np.array(W), char, None, np.array(S), np.array([0, 0, 1, 1] * (len(F) // 4)), m.part[0])]
