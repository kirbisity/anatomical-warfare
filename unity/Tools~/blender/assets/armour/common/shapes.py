"""Shapes the armour is made of, laid over a body: the trunk's shell, lames round a limb, sheets with a real edge, bindings, studs, straps."""
import numpy as np
from core import B, Mesh, apply, grid_faces, nearest_on, ray_out, smooth, unit
from scipy.ndimage import gaussian_filter, map_coordinates

TRUNK = ['pelvis', 'spine', 'chest']


def ring_hull(r, phi):
    """The radii of a closed ring's convex outline (a coat spans the hollows of the back and the waist, it does not follow them)."""
    from scipy.spatial import ConvexHull
    p = np.stack([r * np.cos(phi), r * np.sin(phi)], 1)
    h = p[ConvexHull(p).vertices]
    a, b = h, np.roll(h, -1, 0)
    d = np.stack([np.cos(phi), np.sin(phi)], 1)
    e = b - a
    den = d[:, None, 0] * e[None, :, 1] - d[:, None, 1] * e[None, :, 0]
    t = (a[None, :, 0] * e[None, :, 1] - a[None, :, 1] * e[None, :, 0]) / np.where(np.abs(den) < 1e-12, 1e-12, den)
    u = (a[None, :, 0] * d[:, None, 1] - a[None, :, 1] * d[:, None, 0]) / np.where(np.abs(den) < 1e-12, 1e-12, den)
    ok = (t > 0) & (u >= -1e-6) & (u <= 1 + 1e-6)
    return np.maximum(r, np.where(ok, t, 0).max(1))


class TrunkShell:
    """The trunk's outside as a function: point(s, phi, out). s runs 0 (its foot) to 1 (the neck), phi round from the front (0) to the `l`
    side (90 deg). The low rings are level; above the breast they tip up and close round the neck like a dome, so the shoulders are one sheet
    from front to back. `hull` 0..1: how far the hollows are spanned."""

    def __init__(self, body, low, breast=1.2, top=70, hull=.75, rows=56, cols=96, under=('skin', 'top', 'kit'), blur=(1.2, 1.6), boxy=0.0):
        src = Mesh.join([body.region('skin', ['skin']), body.region('dressed', [u for u in under if u != 'skin'])])
        self.source = src
        arm = src.W[:, [B['lUpperArm'], B['rUpperArm'], B['lForearm'], B['rForearm']]].sum(1)
        leg = src.W[:, [B[k] for k in ('lShin', 'rShin', 'lFoot', 'rFoot', 'head')]].sum(1)
        src = src.keep((arm[src.f].max(1) < .62) & (leg[src.f].max(1) < .5))
        self.src, self.low, self.breast, self.rows, self.cols = src, low, breast, rows, cols
        self.x0 = -0.022
        self.phi = np.arange(cols) * 2 * np.pi / cols
        self.s = np.linspace(0, 1, rows)
        self.split = (breast - low) / ((breast - low) + np.radians(top) * .2)
        self.top = np.radians(top)
        o, d = self._ray(np.repeat(self.s, cols), np.tile(self.phi, rows))
        r = ray_out(src.v, src.f, o, d).reshape(rows, cols)
        # (rays that leave through an armhole: from their neighbours round the ring, then down the column)
        for i in range(rows):
            bad = np.isnan(r[i]) | (r[i] < .04)
            if bad.all():
                r[i] = r[i - 1]
            elif bad.any():
                r[i] = np.interp(np.arange(cols), np.arange(-cols, 2 * cols)[np.tile(~bad, 3)], np.tile(r[i], 3)[np.tile(~bad, 3)])
        self.body_r = r.copy()
        h = np.array([ring_hull(x, self.phi) for x in r])
        r = np.maximum(r, r + (h - r) * hull)
        if boxy:
            widest = r[(self.s > .35 * self.split) & (self.s < self.split)].max(0)
            level = smooth(0, .2, self.s) * (1 - smooth(self.split * .95, self.split * 1.1, self.s))
            # (square from the breast to the hips, and drawn in at the waist by its belt)
            y = low + (breast - low) * np.minimum(self.s / self.split, 1)
            level = level * (1 - .75 * np.exp(-((y - .843 * breast) / (.030 * breast)) ** 2))
            r = np.maximum(r, r + (widest - r) * boxy * level[:, None])
        soft = gaussian_filter(r, blur, mode=('nearest', 'wrap'))
        self.r = np.maximum(soft, gaussian_filter(np.maximum(soft, r - .002), .7, mode=('nearest', 'wrap')))

    def _ray(self, s, phi):
        s, phi = np.broadcast_arrays(np.asarray(s, float), np.asarray(phi, float))
        t = np.clip((s - self.split) / (1 - self.split), 0, None)
        e = self.top * t
        y = self.low + (self.breast - self.low) * np.minimum(s / self.split, 1)
        o = np.stack([np.full_like(y, self.x0), y, np.zeros_like(y)], -1)
        d = np.stack([np.cos(e) * np.cos(phi), np.sin(e), np.cos(e) * np.sin(phi)], -1)
        return o, d

    def s_of_y(self, y):
        return self.split * (np.asarray(y, float) - self.low) / (self.breast - self.low)

    def radius(self, s, phi):
        i = np.clip(np.asarray(s, float), 0, 1) * (self.rows - 1)
        j = (np.asarray(phi, float) % (2 * np.pi)) / (2 * np.pi) * self.cols
        i, j = np.broadcast_arrays(i, j)
        return map_coordinates(self.r, [np.atleast_1d(i), np.atleast_1d(j)], order=1, mode='grid-wrap').reshape(i.shape)

    def _raw(self, s, phi):
        o, d = self._ray(s, phi)
        return o + d * self.radius(s, phi)[..., None]

    def point(self, s, phi, out=0.0):
        s, phi = np.broadcast_arrays(np.asarray(s, float), np.asarray(phi, float))
        p = self._raw(s, phi)
        return p + self.normal(s, phi) * np.broadcast_to(out, s.shape)[..., None]

    def normal(self, s, phi):
        e = .02
        a = self._raw(np.minimum(s + e, 1), phi) - self._raw(np.maximum(s - e, 0), phi)
        b = self._raw(s, phi + .06) - self._raw(s, phi - .06)
        return unit(np.cross(b, a)) * -1

    def normal_near(self, p):
        """The way out at points on or by the shell."""
        s, a = np.meshgrid(np.linspace(0, 1, 60), np.linspace(0, 2 * np.pi, 72, endpoint=False), indexing='ij')
        from scipy.spatial import cKDTree
        _, i = cKDTree(self._raw(s, a).reshape(-1, 3)).query(p)
        return self.normal(s.ravel()[i], a.ravel()[i])

    def weigh(self, p, bones=None):
        """The trunk bones' weights of the skin next to each point: the coat bends as the body under it does."""
        t, _, bary = nearest_on(self.src.v, self.src.f, p)
        w = (self.src.W[self.src.f[t]] * bary[..., None]).sum(1)
        W = np.zeros((len(p), bones or w.shape[1]))
        W[:, B['pelvis']] = w[:, B['pelvis']] + w[:, B['lThigh']] + w[:, B['rThigh']]
        W[:, B['spine']] = w[:, B['spine']]
        W[:, B['chest']] = np.maximum(1e-9, 1 - W[:, B['pelvis']] - W[:, B['spine']])
        return W / W.sum(1, keepdims=True)


def uv_grid(p, rows, cols):
    """A grid's uv in metres: along its rows and down its columns (each from the grid's middle column)."""
    g = p.reshape(rows, cols, 3)
    du = np.linalg.norm(np.diff(g, axis=1), axis=2)
    dv = np.linalg.norm(np.diff(g, axis=0), axis=2)
    u = np.concatenate([np.zeros((rows, 1)), np.cumsum(du, 1)], 1)
    u -= u[:, cols // 2:cols // 2 + 1]
    v = np.concatenate([np.zeros((1, cols)), np.cumsum(dv, 0)], 0)
    return np.stack([u, v], -1).reshape(-1, 2)


def sheet(outer, rows, cols, W, zone, thick=0.0, normals=None, wrap=False, flip=False, inner=True, inner_zone=None, sway=None, edge_zone=None, bevel=0.0):
    """A grid of points (row by row) as a plate or a cloth: its outer face, and with `thick` its edge walls and its inner face, closed.
    `bevel`: the edge drawn in this much on the outer face, so a plate's rim catches the light."""
    outer = np.asarray(outer, float).reshape(-1, 3)
    f = grid_faces(rows, cols, wrap, flip)
    base = Mesh(outer, f, W, zone, uv_grid(outer, rows, cols), sway)
    if normals is not None:
        face_out(base, normals)
        f = base.f
    if not thick:
        return base
    n = base.normals()[0] if normals is None else unit(normals).reshape(-1, 3)
    parts = [base]
    back = outer - n * thick
    idx = np.arange(rows * cols).reshape(rows, cols)
    loops = [idx[0], idx[-1][::-1]] if wrap else [np.concatenate([idx[0], idx[1:, -1], idx[-1, -2::-1], idx[-2:0:-1, 0]])]
    for loop in loops:
        m = len(loop)
        v = np.concatenate([outer[loop], back[loop]])
        a = np.arange(m)
        b = (a + 1) % m
        wall = np.concatenate([np.stack([a, b, a + m], 1), np.stack([b, b + m, a + m], 1)])
        # wound to face away from the sheet: from each edge point's own neighbour inside it
        inside = outer[idx[1] if loop[0] == idx[0, 0] else idx[-2][::-1]] if wrap else np.tile(outer.mean(0), (m, 1))
        away = np.concatenate([outer[loop] - inside] * 2)
        ww = np.concatenate([base.W[loop]] * 2)
        uv = np.stack([np.tile(np.arange(m) * .01, 2), np.repeat([0, thick], m)], 1)
        parts.append(face_out(Mesh(v, wall, ww, edge_zone or zone, uv, np.concatenate([base.sway[loop]] * 2), np.ones(2 * m, int)), away))
    if inner:
        parts.append(Mesh(back, f[:, ::-1], base.W, inner_zone or zone, base.uv, base.sway, np.ones(len(f), int)))
    return Mesh.join(parts)


def tube(path, r, W, zone, sides=6, closed=False, squash=1.0, up=None, sway=None):
    """A cord, a binding or a rolled edge along a path. `up`: the outward direction at each point (the squash is across it)."""
    p = np.asarray(path, float)
    n = len(p)
    t = np.roll(p, -1, 0) - np.roll(p, 1, 0) if closed else np.gradient(p, axis=0)
    t = unit(t)
    if up is None:
        up = np.tile([.31, .9, .3], (n, 1))
    up = unit(up - t * np.einsum('ij,ij->i', up, t)[:, None])
    s = np.cross(t, up)
    a = np.arange(sides) * 2 * np.pi / sides
    r = np.broadcast_to(r, (n,))
    v = (p[:, None] + (np.cos(a)[None, :, None] * up[:, None] * squash + np.sin(a)[None, :, None] * s[:, None]) * r[:, None, None]).reshape(-1, 3)
    rows = n + 1 if closed else n
    f = grid_faces(rows, sides, wrap=True)
    if closed:
        f = f % (n * sides)
    if not closed:
        cap = lambda o, rev: np.array([[o, o + k, o + k + 1][::-1 if rev else 1] for k in range(1, sides - 1)])
        f = np.concatenate([f, cap(0, False), cap((n - 1) * sides, True)])
    along = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    uv = np.stack([np.repeat(along, sides), np.tile(a * np.mean(r), n)], 1)
    m = Mesh(v, f, np.repeat(np.asarray(W), sides, 0), zone, uv, None if sway is None else np.repeat(np.broadcast_to(sway, (n,)), sides))
    return outward(m)


def outward(m):
    """The mesh wound so that its faces look out of it (a closed, roughly convex or tubular solid)."""
    a, b, c = (m.v[m.f[:, i]] for i in range(3))
    if np.einsum('ij,ij->i', a, np.cross(b, c)).sum() < 0:
        m.f = m.f[:, ::-1]
    return m


def studs(p, n, r, W, zone='stud', sides=6, height=.55, sway=None, rings=1):
    """Rivet heads: low domes at points `p` looking along `n`."""
    p, n = np.asarray(p, float), unit(n)
    k = len(p)
    if not k:
        return None
    a = unit(np.cross(n, np.where(np.abs(n[:, 1:2]) < .9, [[0, 1, 0]], [[1, 0, 0]])))
    b = np.cross(n, a)
    th = np.arange(sides) * 2 * np.pi / sides
    prof = [(1, -.12), (0, height)] if rings == 1 else [(1, -.12), (.72, height * .72), (0, height)]
    v = []
    for q, h in prof[:-1]:
        v.append(p[:, None] + (np.cos(th)[None, :, None] * a[:, None] + np.sin(th)[None, :, None] * b[:, None]) * r * q + n[:, None] * r * h)
    v.append((p + n * r * prof[-1][1])[:, None])
    v = np.concatenate(v, 1)
    m = v.shape[1]
    f = []
    for q in range(len(prof) - 2):
        for s in range(sides):
            x, y = q * sides + s, q * sides + (s + 1) % sides
            f += [[x, y, x + sides], [y, y + sides, x + sides]]
    o = (len(prof) - 2) * sides
    f += [[o + s, o + (s + 1) % sides, m - 1] for s in range(sides)]
    f = np.array(f)
    if np.dot(np.cross(v[0, f[-1, 1]] - v[0, f[-1, 0]], v[0, f[-1, 2]] - v[0, f[-1, 0]]), n[0]) < 0:
        f = f[:, ::-1]
    F = (f[None] + (np.arange(k) * m)[:, None, None]).reshape(-1, 3)
    return Mesh(v.reshape(-1, 3), F, np.repeat(np.asarray(W), m, 0), zone, None, None if sway is None else np.repeat(np.broadcast_to(sway, (k,)), m))


def ball(c, r, w, zone, sides=8, rings=4, squash=(1, 1, 1), sway=None):
    th = np.arange(sides) * 2 * np.pi / sides
    ph = np.linspace(-np.pi / 2, np.pi / 2, rings + 1)
    v = np.array([[np.cos(p) * np.cos(t), np.sin(p), np.cos(p) * np.sin(t)] for p in ph for t in th]) * r * np.asarray(squash) + np.asarray(c)
    return outward_at(Mesh(v, grid_faces(rings + 1, sides, True), np.tile(w, (len(v), 1)), zone, None, sway), c)


def outward_at(m, c):
    a, b, d = (m.v[m.f[:, i]] - np.asarray(c) for i in range(3))
    if np.einsum('ij,ij->i', a, np.cross(b, d)).sum() < 0:
        m.f = m.f[:, ::-1]
    return m


def clip(mesh, value, keep_above=0.0):
    """The part of a mesh where a value at its points is above a level, its triangles cut along the line: a clean edge wherever it runs.
    Returns the mesh and the cut's segments (pairs of its points)."""
    val = np.asarray(value, float) - keep_above
    val = np.where(np.abs(val) < 1e-7, 1e-7, val)
    v, W, uv, sw = [mesh.v], [mesh.W], [mesh.uv], [mesh.sway]
    n = len(mesh.v)
    made, faces, zones, sides, cut = {}, [], [], [], []

    def mid(i, j):
        nonlocal n
        key = (min(i, j), max(i, j))
        if key not in made:
            t = val[i] / (val[i] - val[j])
            v.append((mesh.v[i] + (mesh.v[j] - mesh.v[i]) * t)[None])
            W.append((mesh.W[i] + (mesh.W[j] - mesh.W[i]) * t)[None])
            uv.append((mesh.uv[i] + (mesh.uv[j] - mesh.uv[i]) * t)[None])
            sw.append(np.array([mesh.sway[i] + (mesh.sway[j] - mesh.sway[i]) * t]))
            made[key] = n
            n += 1
        return made[key]

    up = val[mesh.f] > 0
    count = up.sum(1)
    whole = count == 3
    faces += mesh.f[whole].tolist()
    zones += mesh.zone[whole].tolist()
    sides += mesh.side[whole].tolist()
    for t in np.nonzero((count > 0) & (count < 3))[0]:
        f = mesh.f[t]
        k = int(np.nonzero(up[t] == (count[t] == 1))[0][0])
        a, b, c = f[k], f[(k + 1) % 3], f[(k + 2) % 3]
        ab, ac = mid(a, b), mid(a, c)
        new = [[a, ab, ac]] if count[t] == 1 else [[ab, b, c], [ab, c, ac]]
        cut.append((ab, ac))
        for g in new:
            faces.append(g)
            zones.append(mesh.zone[t])
            sides.append(mesh.side[t])
    m = Mesh(np.concatenate(v), np.array(faces), np.concatenate(W), np.array(zones, dtype=object), np.concatenate(uv), np.concatenate(sw), np.array(sides), mesh.part[0])
    used, inv = np.unique(m.f, return_inverse=True)
    back = np.full(len(m.v), -1)
    back[used] = np.arange(len(used))
    out = Mesh(m.v[used], inv.reshape(-1, 3), m.W[used], m.zone, m.uv[used], m.sway[used], m.side, m.part)
    return out, [(back[a], back[b]) for a, b in cut if back[a] >= 0 and back[b] >= 0]


def loops(segments):
    """Segments chained into paths of point indices: [(path, closed)]."""
    near = {}
    for a, b in segments:
        if a != b:
            near.setdefault(a, set()).add(b)
            near.setdefault(b, set()).add(a)
    out = []
    left = {frozenset((a, b)) for a, b in segments if a != b}
    while left:
        ends = [k for k, x in near.items() if sum(frozenset((k, y)) in left for y in x) == 1]
        at = ends[0] if ends else next(iter(next(iter(left))))
        path = [at]
        while True:
            step = next((y for y in near[at] if frozenset((at, y)) in left), None)
            if step is None:
                break
            left.discard(frozenset((at, step)))
            path.append(step)
            at = step
        closed = path[0] == path[-1] and len(path) > 3
        out.append((path[:-1] if closed else path, closed))
    return out


def resample(p, n, closed=False, extra=()):
    """A path at `n` even steps, with whatever goes with it (weights, normals)."""
    p = np.asarray(p, float)
    q = np.concatenate([p, p[:1]]) if closed else p
    d = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
    t = np.linspace(0, d[-1], n + 1)[:-1] if closed else np.linspace(0, d[-1], n)
    f = lambda a: np.stack([np.interp(t, d, np.concatenate([a, a[:1]])[:, k] if closed else a[:, k]) for k in range(a.shape[1])], 1)
    return [f(p)] + [f(np.asarray(a, float)) for a in extra]


class Limb:
    """A limb's outline along its bone (its own frame: y along, x the front, z out to the `l` side): radius(y, az) of
    skin and clothes about its flesh's middle (centre)."""

    def __init__(self, body, bone, near=None, under=('skin', 'top', 'kit'), rows=40, cols=36, least=.35):
        self.bone = bone
        near = [bone] + list(near or [])
        src = Mesh.join([body.region('skin', ['skin']), body.region('dressed', [u for u in under if u != 'skin'])])
        w = src.W[:, [B[b] for b in near]].sum(1)
        src = src.keep(w[src.f].min(1) > least)
        m = body.bind[B[bone]]
        v = apply(np.linalg.inv(m), src.v)
        self.length = {'UpperArm': body.lengths['upperArm'], 'Forearm': body.lengths['forearmToFist'], 'Thigh': body.lengths['thigh'], 'Shin': body.lengths['shank']}[bone[1:]]
        self.frame = m
        self.ys = np.linspace(v[:, 1].min() + .004, v[:, 1].max() - .004, rows)
        self.az = np.arange(cols) * 2 * np.pi / cols
        # The flesh does not lie round the bone's own line: its middle at each height, then the radii about that.
        self.c = np.zeros((rows, 2))
        y, a = np.repeat(self.ys, cols), np.tile(self.az, rows)
        d = np.stack([np.cos(a), 0 * a, np.sin(a)], 1)
        for step in range(3):
            c = np.repeat(self.c, cols, 0)
            r = ray_out(v, src.f, np.stack([c[:, 0], y, c[:, 1]], 1), d).reshape(rows, cols)
            good = (~np.isnan(r)).mean(1) > .7
            if step == 0 and good.mean() < .5:
                # (a starved limb, beside its bone's own line altogether: begin from its flesh's middle)
                for i, h in enumerate(self.ys):
                    q = v[np.argsort(np.abs(v[:, 1] - h))[:24]][:, [0, 2]]
                    self.c[i] = (q.min(0) + q.max(0)) / 2
                self.c = gaussian_filter(self.c, (2.2, 0), mode='nearest')
                continue
            for i in np.nonzero(good)[0]:
                bad = np.isnan(r[i])
                r[i] = np.interp(np.arange(cols), np.arange(-cols, 2 * cols)[np.tile(~bad, 3)], np.tile(r[i], 3)[np.tile(~bad, 3)])
            for j in range(cols):
                r[:, j] = np.interp(self.ys, self.ys[good], r[good, j])
            if step == 2:
                break
            half = cols // 2
            move = np.stack([(r[:, 0] - r[:, half]) / 2, (r[:, half // 2] - r[:, half + half // 2]) / 2], 1)
            self.c = gaussian_filter(self.c + move, (2.2, 0), mode='nearest')
        self.r = r

    def hold(self, r, y0, y1, ease=.03):
        """Room for something round on the bone's own line as well (m, between two heights): the outline let out wherever that stands beyond it."""
        for i, y in enumerate(self.ys):
            share = float(smooth(y0 - ease, y0, y) * (1 - smooth(y1, y1 + ease, y)))
            if share <= 0:
                continue
            d = np.stack([np.cos(self.az), np.sin(self.az)], 1)
            b = d @ self.c[i]                       # (from the flesh's middle, how far out along each way the bone's circle reaches)
            reach = -b + np.sqrt(np.maximum(0, b * b - self.c[i] @ self.c[i] + r * r))
            self.r[i] = np.maximum(self.r[i], self.r[i] + (reach - self.r[i]) * share)
        return self

    def centre(self, y):
        return np.stack([np.interp(y, self.ys, self.c[:, k]) for k in (0, 1)], -1)

    def radius(self, y, az, wide=0.0):
        """The radius at a height and an azimuth; `wide` (m): the greatest within this much along the limb."""
        off = [0] if not wide else np.linspace(-wide, wide, 5)
        best = 0
        for o in off:
            i = np.clip((np.asarray(y, float) + o - self.ys[0]) / (self.ys[1] - self.ys[0]), 0, len(self.ys) - 1)
            j = (np.asarray(az, float) % (2 * np.pi)) / (2 * np.pi) * len(self.az)
            i, j = np.broadcast_arrays(i, j)
            best = np.maximum(best, map_coordinates(self.r, [np.atleast_1d(i), np.atleast_1d(j)], order=1, mode='grid-wrap').reshape(i.shape))
        return best

    def world(self, y, az, r):
        y, az, r = np.broadcast_arrays(np.asarray(y, float), az, r)
        c = self.centre(y)
        return apply(self.frame, np.stack([c[..., 0] + r * np.cos(az), y, c[..., 1] + r * np.sin(az)], -1).reshape(-1, 3)).reshape(y.shape + (3,))


def face_out(m, n):
    """The mesh wound to look along `n` (one way out for each of its points), a triangle at a time. None: left as it is."""
    if n is None:
        return m
    a, b, c = (m.v[m.f[:, i]] for i in range(3))
    away = np.einsum('ij,ij->i', np.cross(b - a, c - a), np.asarray(n).reshape(-1, 3)[m.f].sum(1))
    m.f = np.where((away < 0)[:, None], m.f[:, ::-1], m.f)
    return m
