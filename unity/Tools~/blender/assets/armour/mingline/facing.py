"""One side out: the game draws only the side a triangle faces, so one turned over among its neighbours is a hole (the neck cloth's ragged checks and the kettle hat's teeth, 2026-12-25).
Each surface's triangles are made to agree with one another, on the side the most of it already faces."""
import numpy as np


def agreed(position, index, kind=None):
    """Which triangles to turn over (bool). `kind`: triangles of different kinds (a coat and its lining) are never one surface."""
    key = np.unique(np.round(position, 5), axis=0, return_inverse=True)[1].ravel()
    f = key[np.asarray(index, int)]
    kind = np.zeros(len(f), int) if kind is None else np.asarray(kind)
    whole = (f[:, 0] != f[:, 1]) & (f[:, 1] != f[:, 2]) & (f[:, 0] != f[:, 2])
    p = position[np.asarray(index, int)]
    area = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1)
    edges = {}
    for t in np.nonzero(whole)[0]:
        for a, b in ((f[t, 0], f[t, 1]), (f[t, 1], f[t, 2]), (f[t, 2], f[t, 0])):
            edges.setdefault((min(a, b), max(a, b), kind[t]), []).append((t, a < b))
    near = [[] for _ in f]
    for e in edges.values():
        if len(e) == 2:                       # (an edge of three or more is where surfaces meet: it says nothing)
            (s, x), (t, y) = e
            near[s].append((t, x == y))
            near[t].append((s, x == y))
    turn, seen = np.zeros(len(f), bool), np.zeros(len(f), bool)
    for start in range(len(f)):
        if seen[start]:
            continue
        seen[start], here, todo = True, [start], [start]
        while todo:
            s = todo.pop()
            for t, against in near[s]:
                if not seen[t]:
                    seen[t], turn[t] = True, turn[s] ^ against
                    here.append(t)
                    todo.append(t)
        here = np.array(here)
        if area[here][turn[here]].sum() > area[here].sum() / 2:
            turn[here] ^= True
    return turn


def mesh(m):
    t = agreed(m.v, m.f, np.asarray(m.side) * 1000 + np.unique(m.zone.astype(str), return_inverse=True)[1])
    m.f[t] = m.f[t][:, ::-1]
    return m


def arrays(a):
    """The same for a part read from a file: a corner used by turned triangles alone has its way out turned with them."""
    i = a['index'].astype(int)
    t = agreed(a['position'], i, a['side'][i[:, 0]].astype(int) * 1000 + a['zone'][i[:, 0]])
    if t.any():
        a['index'][t] = a['index'][t][:, ::-1]
        only = np.setdiff1d(i[t].ravel(), i[~t].ravel())
        a['normal'][only] *= -1
    return a
