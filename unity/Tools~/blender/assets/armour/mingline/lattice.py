"""How a brigandine is riveted (photographs 40 to 42): the heads draw the plates behind the cloth. A full row, a head at every step; under it a half row, a head at every second step, straight under
those of the full row; and so on: upright columns every two steps that never break, and between them a head on every other row. One plate, one box: two steps wide, two rows high.
A lattice says for any place on a piece of the coat where it is in that grid (column, row): the heads are its corners, the plates inside are cut by it, and what the coarse levels have drawn on them is laid by it, so
the three always agree. (The soldiers' ochre coats, photographs 35 and 38, are riveted otherwise: every row alike, each half a step on from the last: `staggered`.)"""
import numpy as np
from core import nearest_on, smooth, unit

R = .0050                         # a head's radius (m)
PLATE, CELL, DOTS = (.050, .055), (.032, .036), (.042, .0425)      # what a plate, a step and a row, and a staggered step are to the game's shader (HacsKitSurf.hlsl)


class Lattice:
    staggered = False

    def nodes(self, j0, j1, r0, r1):
        out = []
        for r in range(r0, r1 + 1):
            for j in range(j0, j1 + 1):
                if self.staggered:
                    out.append((j + .5 * (r % 2), r))
                elif r % 2 == 0 or j % 2 == 0:
                    out.append((j, r))
        return np.array(out, float)


class Torso(Lattice):
    """Round a coat's trunk. The columns are upright from the belt; over the breast each keeps its distance from the middle, so they do not lean in to the neck. `border`: the first column from the front's middle."""

    def __init__(self, kit, surface, step, pitch, low, border, staggered=False, ref=1.20):
        self.kit, self.surface, self.pitch, self.low, self.border, self.staggered, self.ref = kit, surface, pitch * kit.k, low * kit.k, border * kit.k, staggered, ref * kit.k
        self.phi = np.linspace(0, np.pi, 361)
        s = self.s_at(np.full(361, self.ref), self.phi)
        q = (surface(kit, s, self.phi) + surface(kit, s, -self.phi) * [1, 1, -1]) / 2
        self.arc = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
        self.z = q[:, 2]
        self.side = int(np.argmax(self.z))
        self.n = int(2 * round((self.arc[-1] - self.border) / (step * kit.k) / 2))
        self.step = (self.arc[-1] - self.border) / self.n
        # the rows are level, and a pitch apart along the cloth: up the breast by height, closer and closer in height over the flat of the shoulder
        want = .105 * kit.k
        f = np.linspace(0, self.phi[self.side], 121)
        s = np.linspace(0, .992, 240)
        q = surface(kit, np.repeat(s[:, None], 121, 1), np.tile(f, (240, 1)))
        i = np.argmin(np.abs(q[..., 2] - want), 1)
        line = q[np.arange(240), i]
        line[:, 1] = np.maximum.accumulate(line[:, 1])
        self.Y = line[:, 1] + np.arange(240) * 1e-7
        self.A = np.concatenate([[0], np.cumsum(np.hypot(np.diff(line[:, 0]), np.diff(line[:, 1])))])
        self.A = np.where(self.Y < self.ref, self.Y - self.ref + np.interp(self.ref, self.Y, self.A), self.A)
        self.A0 = float(self.length(self.low))

    def length(self, y):
        y = np.asarray(y, float)
        return np.interp(y, self.Y, self.A) + np.minimum(y - self.Y[0], 0)

    def row(self, y):
        return (self.length(y) - self.A0) / self.pitch

    def height(self, r):
        a = self.A0 + np.asarray(r, float) * self.pitch
        return np.interp(a, self.A, self.Y) + np.minimum(a - self.A[0], 0)

    def s_at(self, y, phi):
        ss = np.linspace(0, 1, 90)
        g = self.surface(self.kit, np.repeat(ss[:, None], len(phi), 1), np.tile(phi, (90, 1)))[..., 1]
        g = np.maximum.accumulate(g, 0) + np.arange(90)[:, None] * 1e-7
        return np.array([np.interp(v, g[:, i], ss) for i, v in enumerate(y)])

    def column(self, a):
        """Of an azimuth at the reference ring (0 the front to pi behind, and a little past both)."""
        a = np.asarray(a, float)
        inside = np.interp(np.clip(a, 0, np.pi), self.phi, self.arc)
        slope0, slope1 = self.arc[1] / self.phi[1], (self.arc[-1] - self.arc[-2]) / (self.phi[-1] - self.phi[-2])
        return (inside + np.minimum(a, 0) * slope0 + np.maximum(a - np.pi, 0) * slope1 - self.border) / self.step

    def at(self, tri):
        """(column, row) of each corner of triangles (n, 3, 3)."""
        x0 = self.kit.trunk.x0
        mid = tri.mean(1)
        side = np.where(mid[:, 2] >= 0, 1.0, -1.0)[:, None]
        x, y, z = tri[..., 0] - x0, tri[..., 1], tri[..., 2] * side
        a = np.arctan2(z, x)
        a = np.where(a < -np.pi / 2, a + 2 * np.pi, a)
        f, b = self.side, len(self.phi) - 1
        before = np.interp(z, np.concatenate([[-.05], self.z[:f + 1]]), np.concatenate([[-.05 / max(1e-6, (self.z[1] / self.phi[1]))], self.phi[:f + 1]]))
        behind = np.interp(-z, -self.z[f:], self.phi[f:])
        behind = np.where(z < 0, np.pi + np.abs(z) / .12, behind)
        up = np.where(np.repeat((mid[:, 0] - x0 >= 0)[:, None], 3, 1), before, behind)
        a = np.where(y > self.ref, up, a)
        return self.column(a), self.row(y)

    def studs(self, keep, out=.0012):
        """Heads over the trunk: (places, ways out). `keep`(points, s, azimuths)."""
        P, N = [], []
        T = self.kit.trunk
        nodes = self.nodes(0, self.n, 0, int(self.row(self.Y[-1])))
        fine = np.linspace(0, np.pi, 181)
        for r in np.unique(nodes[:, 1]):
            y = float(self.height(r))
            a_ref = np.interp(nodes[nodes[:, 1] == r][:, 0] * self.step + self.border, self.arc, self.phi)
            for side in (1, -1):
                if y <= self.ref:
                    a = a_ref
                else:
                    s = self.s_at(np.full(181, y), fine * side)
                    q = self.surface(self.kit, s, fine * side)
                    zz = q[:, 2] * side
                    ok = np.abs(q[:, 1] - y) < .004
                    want = np.interp(a_ref, self.phi, self.z)
                    top = int(np.argmax(np.where(ok, zz, -1)))
                    a = []
                    for w, ar in zip(want, a_ref):
                        half = slice(0, top + 1) if ar < self.phi[self.side] else slice(top, None)
                        g, f = zz[half], fine[half]
                        i = int(np.argmin(np.abs(g - w) + ~ok[half] * 9))
                        a.append(f[i] if abs(g[i] - w) < .006 and ok[half][i] else np.nan)
                    a = np.array(a)
                    a = a[~np.isnan(a)]
                if side < 0:                       # (the middle behind is one column)
                    a = a[a < np.pi - 1e-3]
                if not len(a):
                    continue
                f = a * side
                s = self.s_at(np.full(len(f), y), f)
                p = self.surface(self.kit, s, f, out)
                ok = (np.abs(p[:, 1] - y) < .006) & keep(p, s, f)
                P.append(p[ok])
                N.append(T.normal(s, f)[ok])
        return np.concatenate(P), np.concatenate(N)


class Sheet(Lattice):
    """On a sheet given as a grid of points: columns across it (a number of steps to each of its grid's columns), rows down it. `wrap`: round a limb, the last column the first again."""

    def __init__(self, G, N, cols, rows, wrap=False, staggered=False):
        self.G, self.N, self.wrap, self.staggered = G, N, wrap, staggered
        self.cols, self.rows = np.asarray(cols, float), np.asarray(rows, float)      # (cols one longer than the grid where it wraps)
        if wrap:
            self.G, self.N = np.concatenate([G, G[:, :1]], 1), np.concatenate([N, N[:, :1]], 1)
        r, c = self.G.shape[:2]
        i, j = np.meshgrid(np.arange(r - 1), np.arange(c - 1), indexing='ij')
        a = (i * c + j).ravel()
        self.f = np.concatenate([np.stack([a, a + c, a + 1], 1), np.stack([a + 1, a + c, a + c + 1], 1)])
        self.v = self.G.reshape(-1, 3)
        self.p = np.stack([np.tile(self.cols, r), np.repeat(self.rows, c)], 1)

    def find(self, pts):
        t, _, bary = nearest_on(self.v, self.f, pts, 12)
        return (self.p[self.f[t]] * bary[..., None]).sum(1)

    def at(self, tri):
        mid = self.find(tri.mean(1))
        q = self.find(tri.reshape(-1, 3)).reshape(-1, 3, 2)
        if self.wrap:
            round_ = self.cols[-1] - self.cols[0]
            q[..., 0] -= np.round((q[..., 0] - mid[:, None, 0]) / round_) * round_
        return q[..., 0], q[..., 1]

    def studs(self, keep=lambda c, r, p: np.ones(len(p), bool), out=.0010):
        n = self.nodes(int(np.ceil(self.cols.min() - 1e-6)), int(np.floor(self.cols.max() + 1e-6)) - (1 if self.wrap else 0), int(np.ceil(self.rows.min() - 1e-6)), int(np.floor(self.rows.max() + 1e-6)))
        up = self.rows[-1] >= self.rows[0]
        r = np.interp(n[:, 1], self.rows if up else self.rows[::-1], np.arange(len(self.rows)) if up else np.arange(len(self.rows))[::-1])
        c = np.interp(n[:, 0], self.cols, np.arange(len(self.cols)))
        i, j = np.minimum(r.astype(int), len(self.rows) - 2), np.minimum(c.astype(int), len(self.cols) - 2)
        a, b = (r - i)[:, None], (c - j)[:, None]
        take = lambda g: (g[i, j] * (1 - b) + g[i, j + 1] * b) * (1 - a) + (g[i + 1, j] * (1 - b) + g[i + 1, j + 1] * b) * a
        N = unit(take(self.N))
        P = take(self.G) + N * out
        ok = keep(n[:, 0], n[:, 1], P)
        return P[ok], N[ok]


def even(width, step):
    """An even number of steps across a width, so both its edges have an unbroken column."""
    return max(2, int(2 * round(width / step / 2)))


def flat(G, N, step, pitch, edge=(.012, .012, .014, .014), staggered=False, wrap=False, rows_from=None):
    """The lattice of a sheet: columns fitted between its two edges, `edge` (m) in from them (left, right, top, foot), rows down it at a pitch."""
    G = np.asarray(G)
    across = np.linalg.norm(np.diff(G, axis=1), axis=2)
    w = np.concatenate([[0], np.cumsum(across.mean(0))])
    if wrap:
        w = np.concatenate([w, [w[-1] + np.linalg.norm(G[:, 0] - G[:, -1], axis=1).mean()]])
        n = even(w[-1], step)
        cols = w / w[-1] * n
    else:
        n = even(w[-1] - edge[0] - edge[1], step)
        cols = (w - edge[0]) / (w[-1] - edge[0] - edge[1]) * n
    mid = G.shape[1] // 2
    d = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(G[:, mid], axis=0), axis=1))])
    if rows_from is None:
        k = max(1, round((d[-1] - edge[2] - edge[3]) / pitch))
        rows = (d - edge[2]) / (d[-1] - edge[2] - edge[3]) * k
    else:
        rows = rows_from(d)
    return Sheet(G, N, cols, rows, wrap, staggered)


def heads(P, N, bones, weights, r=R, sway=None, zone=0, sides=6):
    """Low domes at the places, as a part's arrays (family.py): six triangles each, round by their normals."""
    n = len(P)
    a = unit(np.cross(N, np.where(np.abs(N[:, 1:2]) < .9, [[0, 1.0, 0]], [[1.0, 0, 0]])))
    b = np.cross(N, a)
    th = np.arange(sides) * 2 * np.pi / sides
    ring = np.cos(th)[None, :, None] * a[:, None] + np.sin(th)[None, :, None] * b[:, None]
    v = np.concatenate([P[:, None] + ring * r - N[:, None] * r * .12, (P + N * r * .74)[:, None]], 1)
    way = np.concatenate([unit(ring * .92 + N[:, None] * .40), N[:, None]], 1)
    f = np.array([[i, (i + 1) % sides, sides] for i in range(sides)])
    m = sides + 1
    q = lambda x, w: np.repeat(x, m, 0).reshape(-1, w) if w > 1 else np.repeat(x, m)
    return {'position': v.reshape(-1, 3).astype('f4'), 'normal': way.reshape(-1, 3).astype('f4'), 'uv': np.zeros((n * m, 2), 'f4'), 'bones': q(bones, 4).astype('u1'), 'weights': q(weights, 4).astype('f4'), 'zone': np.full(n * m, zone, 'u1'),
            'sway': q(np.zeros(n) if sway is None else sway, 1).astype('f4'), 'side': np.zeros(n * m, 'u1'), 'index': (f[None] + (np.arange(n) * m)[:, None, None]).reshape(-1, 3).astype('u4')}


def laid(a, lattice, zones, plates, plain=None):
    """The arrays of a part (family.py) with the uv of its riveted and its plated faces laid by the lattice; points split where the grid's two ends meet. `zones`: the indices of the riveted zones; `plates`: of the plates."""
    zone = a['zone'][a['index'][:, 0]]
    mine = np.nonzero(np.isin(zone, list(zones) + [plates]))[0]
    if not len(mine):
        return a
    tri = a['position'][a['index'][mine]].astype(float)
    j, r = lattice.at(tri)
    inside = (zone[mine] == plates)[:, None]
    scale = DOTS if lattice.staggered else CELL
    half = .5 if lattice.staggered else 0      # (the shader's staggered heads stand in the middle of their cells, the boxed ones on the lines)
    u = np.where(inside, j / 2 * PLATE[0], (j + half) * scale[0])
    v = np.where(inside, r / 2 * PLATE[1], (r + half) * scale[1])
    # (`plain`, on the coarse levels: the zone of a triangle over the shoulder's crest, whose rows run down both ways from it: its heads would be drawn out in streaks)
    lone = np.zeros(len(mine), bool)
    if plain is not None:
        e = np.stack([tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]], 2)
        g = np.stack([np.stack([w[:, 1] - w[:, 0], w[:, 2] - w[:, 0]], 1) for w in (u, v)], 1)
        s = np.linalg.svd(g @ np.linalg.inv(np.linalg.qr(e)[1] + np.eye(2) * 1e-9), compute_uv=False)
        lone = ((s[:, 1] < .46) | (s[:, 0] > 2.35)) & ~inside[:, 0]
    corner = np.concatenate([a['index'][mine].reshape(-1, 1), np.round(np.stack([u, v], -1).reshape(-1, 2) * 2e5).astype(np.int64), np.repeat(lone, 3)[:, None]], 1)
    rows, first, inv = np.unique(corner, axis=0, return_index=True, return_inverse=True)
    base = len(a['position'])
    out = {k: (np.concatenate([x, x[rows[:, 0]]]) if k != 'index' else x.copy()) for k, x in a.items()}
    out['uv'][base:] = np.stack([u, v], -1).reshape(-1, 2)[first]
    if plain is not None:
        out['zone'][base:][rows[:, 3] > 0] = plain
    out['index'][mine] = (inv.reshape(-1, 3) + base).astype('u4')
    keep = np.unique(out['index'])
    to = np.zeros(len(out['position']), 'u4')
    to[keep] = np.arange(len(keep))
    return {k: to[x] if k == 'index' else x[keep] for k, x in out.items()}
