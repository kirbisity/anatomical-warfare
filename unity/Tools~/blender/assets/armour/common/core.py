"""Shared core of the armour models: the game's bodies, bone skinning, and a mesh that carries its weights, zones and sway.

Everything is numpy, in the rig's own axes (src/rig.js): x forward, y up, z out to the `l` bones' side, metres. Blender is only
needed to draw and to export (blend.py). Bones 0-16 are the rig's; a hung part's own bones come after them (hang.py).
"""
import json
import numpy as np

BONES = ['pelvis', 'spine', 'chest', 'neck', 'head', 'lClavicle', 'lUpperArm', 'lForearm', 'rClavicle', 'rUpperArm', 'rForearm',
         'lThigh', 'lShin', 'lFoot', 'rThigh', 'rShin', 'rFoot']
B = {n: i for i, n in enumerate(BONES)}


def unit(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def smooth(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def keyed(keys, x, ease=False):
    """A curve through [(x, y), ...]: straight between them, or a monotone cubic (`ease`)."""
    k = np.asarray(keys, float)
    if not ease:
        return np.interp(x, k[:, 0], k[:, 1])
    from scipy.interpolate import PchipInterpolator
    return PchipInterpolator(k[:, 0], k[:, 1])(np.clip(x, k[0, 0], k[-1, 0]))


def axis_angle(axis, a):
    x, y, z = unit(axis)
    c, s = np.cos(a), np.sin(a)
    C = 1 - c
    return np.array([[c + x * x * C, x * y * C - z * s, x * z * C + y * s], [y * x * C + z * s, c + y * y * C, y * z * C - x * s],
                     [z * x * C - y * s, z * y * C + x * s, c + z * z * C]])


def rigid(R=None, t=(0, 0, 0)):
    m = np.eye(4)
    if R is not None:
        m[:3, :3] = R
    m[:3, 3] = t
    return m


def about(point, R):
    return rigid(R, np.asarray(point) - R @ np.asarray(point))


def apply(m, p):
    return np.asarray(p) @ m[:3, :3].T + m[:3, 3]


def quat(R):
    m = np.asarray(R)
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2
        q = [0.25 * s, (m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s]
    else:
        i = int(np.argmax(np.diag(m)))
        j, k = (i + 1) % 3, (i + 2) % 3
        s = np.sqrt(max(1e-12, 1 + m[i, i] - m[j, j] - m[k, k])) * 2
        q = [0, 0, 0, 0]
        q[0] = (m[k, j] - m[j, k]) / s
        q[1 + i] = 0.25 * s
        q[1 + j] = (m[j, i] + m[i, j]) / s
        q[1 + k] = (m[k, i] + m[i, k]) / s
    return np.array(q) / np.linalg.norm(q)


def lbs(p, W, mats):
    """Points by the linear blend of the bones' matrices, as the game's shader has it."""
    m = np.tensordot(W, mats[:, :3], (1, 0))
    return np.einsum('nij,nj->ni', m[:, :, :3], p) + m[:, :, 3]


def frame_mats(rows):
    rows = np.asarray(rows, float)
    m = np.tile(np.eye(4), (len(rows), 1, 1))
    m[:, :3, 0], m[:, :3, 1], m[:, :3, 2], m[:, :3, 3] = rows[:, 0:3], rows[:, 3:6], rows[:, 6:9], rows[:, 9:12]
    return m


class Mesh:
    """Vertices with weights, faces with a zone (material), a uv in metres and a sway (0 at the hinge, 1 at the free edge)."""

    def __init__(self, v, f, W, zone, uv=None, sway=None, side=None, part=''):
        self.v = np.asarray(v, float).reshape(-1, 3)
        self.f = np.asarray(f, int).reshape(-1, 3)
        self.W = np.asarray(W, float)
        n = len(self.f)
        self.zone = np.array([zone] * n, dtype=object) if isinstance(zone, str) else np.asarray(zone, dtype=object)
        self.uv = np.zeros((len(self.v), 2)) if uv is None else np.asarray(uv, float)
        self.sway = np.zeros(len(self.v)) if sway is None else np.broadcast_to(np.asarray(sway, float), (len(self.v),)).copy()
        # 0 the outer face, 1 an inner face or an edge's wall (left out of the "stands out" tests)
        self.side = np.zeros(n, int) if side is None else np.asarray(side, int)
        self.part = np.array([part] * n, dtype=object) if isinstance(part, str) else np.asarray(part, dtype=object)

    @staticmethod
    def join(parts):
        parts = [p for p in parts if p is not None and len(p.v)]
        nb = max(p.W.shape[1] for p in parts)
        off = np.cumsum([0] + [len(p.v) for p in parts])
        W = [np.pad(p.W, ((0, 0), (0, nb - p.W.shape[1]))) for p in parts]
        return Mesh(np.concatenate([p.v for p in parts]), np.concatenate([p.f + o for p, o in zip(parts, off)]), np.concatenate(W),
                    np.concatenate([p.zone for p in parts]), np.concatenate([p.uv for p in parts]), np.concatenate([p.sway for p in parts]), np.concatenate([p.side for p in parts]), np.concatenate([p.part for p in parts]))

    def named(self, part):
        self.part = np.array([part] * len(self.f), dtype=object)
        return self

    def of(self, *parts):
        return self.keep(np.isin(self.part.astype(str), parts))

    def copy(self, v=None):
        return Mesh(self.v.copy() if v is None else v, self.f, self.W, self.zone, self.uv, self.sway, self.side, self.part)

    def keep(self, faces):
        """Only these faces (a mask), the unused points dropped."""
        f = self.f[faces]
        used, inv = np.unique(f, return_inverse=True)
        return Mesh(self.v[used], inv.reshape(-1, 3), self.W[used], self.zone[faces], self.uv[used], self.sway[used], self.side[faces], self.part[faces])

    def normals(self):
        a, b, c = (self.v[self.f[:, i]] for i in range(3))
        fn = np.cross(b - a, c - a)
        vn = np.zeros_like(self.v)
        for i in range(3):
            np.add.at(vn, self.f[:, i], fn)
        return unit(vn), unit(fn)

    @property
    def tris(self):
        return len(self.f)


def weights(n, table, bones=len(BONES)):
    """`table`: {bone name or index: value or array}, made to add up to 1."""
    table = {B[b] if isinstance(b, str) else b: w for b, w in table.items()}
    W = np.zeros((n, max(bones, max(table) + 1)))
    for b, w in table.items():
        W[:, b] += w
    return W / W.sum(1, keepdims=True)


class Body:
    def __init__(self, data, name='standard'):
        d = data['bodies'][name]
        self.name, self.lengths, self.H, self.stature = name, d['lengths'], d['heightM'], d['statureM']
        self.bind = frame_mats(d['bind'])
        self.inv = np.linalg.inv(self.bind)
        self.poses = {k: frame_mats(v) for k, v in d['poses'].items()}
        self.head_r = d['lengths']['headRadius'] * data['headScale']
        self.helm_head = data['helmHead']
        self.meshes = {k: self._mesh(d[k]) for k in ('skin', 'dressed', 'crowd') if k in d}

    @staticmethod
    def _mesh(m):
        v = np.array(m['positions']).reshape(-1, 3)
        f = np.array(m['indices']).reshape(-1, 3)
        W = np.zeros((len(v), len(BONES)))
        bi, bw = np.array(m['bones']).reshape(-1, 4), np.array(m['weights']).reshape(-1, 4)
        for k in range(4):
            np.add.at(W, (np.arange(len(v)), bi[:, k]), bw[:, k])
        W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
        reg = np.array(m['regions'], dtype=object)
        return Mesh(v, f, W, reg[f[:, 0]])

    def region(self, which, names):
        m = self.meshes[which]
        return m.keep(np.isin(m.zone.astype(str), names))

    def head_mesh(self, around=24):
        """The head (helmforms.js HELM_HEAD: the greatest of the game's heads at each height), on the head bone."""
        rows = self.helm_head['rows']
        r = self.head_r
        ys = [y for y, _ in rows] + [self.helm_head['crown']]
        ring = []
        th = np.arange(around) * 2 * np.pi / around
        for y, k in rows:
            a = np.interp(np.abs((th + np.pi) % (2 * np.pi) - np.pi), np.linspace(0, np.pi, len(k)), k)
            ring.append(np.stack([a * np.cos(th), np.full(around, y), a * np.sin(th)], 1))
        ring.append(np.tile([0, ys[-1], 0], (around, 1)))
        v = np.concatenate(ring) * r
        m = grid_faces(len(ring), around, wrap=True)
        return Mesh(apply(self.bind[B['head']], v), m, weights(len(v), {'head': 1}), 'skin')

    def at(self, bone, p):
        """A point given in a bone's bind frame."""
        return apply(self.bind[B[bone]], p)

    def mats(self, pose):
        return (self.bind if pose == 'bind' else self.poses[pose]) @ self.inv


def grid_faces(rows, cols, wrap=False, flip=False):
    """Triangles of a rows x cols grid (row by row); `wrap`: the last column joins the first."""
    c = cols if wrap else cols - 1
    i, j = np.meshgrid(np.arange(rows - 1), np.arange(c), indexing='ij')
    a = i * cols + j
    b = i * cols + (j + 1) % cols
    d, e = a + cols, b + cols
    f = np.stack([np.stack([a, d, b], -1), np.stack([b, d, e], -1)], 2).reshape(-1, 3)
    return f[:, ::-1] if flip else f


def nearest_on(mesh_v, mesh_f, pts, k=14):
    """The nearest point of a mesh to each of `pts`: (triangle, point, barycentric)."""
    from scipy.spatial import cKDTree
    a, b, c = (mesh_v[mesh_f[:, i]] for i in range(3))
    tree = cKDTree((a + b + c) / 3)
    k = min(k, len(mesh_f))
    _, idx = tree.query(pts, k=k)
    idx = idx.reshape(len(pts), k)
    best = np.full(len(pts), np.inf)
    out_t = np.zeros(len(pts), int)
    out_p = np.zeros((len(pts), 3))
    out_b = np.zeros((len(pts), 3))
    for j in range(k):
        t = idx[:, j]
        q, bary = closest_tri(pts, a[t], b[t], c[t])
        d = np.einsum('ij,ij->i', pts - q, pts - q)
        m = d < best
        best[m], out_t[m], out_p[m], out_b[m] = d[m], t[m], q[m], bary[m]
    return out_t, out_p, out_b


def closest_tri(p, a, b, c):
    ab, ac, ap = b - a, c - a, p - a
    dot = lambda x, y: np.einsum('ij,ij->i', x, y)
    d1, d2 = dot(ab, ap), dot(ac, ap)
    bp = p - b
    d3, d4 = dot(ab, bp), dot(ac, bp)
    cp = p - c
    d5, d6 = dot(ab, cp), dot(ac, cp)
    va, vb, vc = d3 * d6 - d5 * d4, d5 * d2 - d1 * d6, d1 * d4 - d3 * d2
    den = va + vb + vc
    den = np.where(np.abs(den) < 1e-18, 1e-18, den)
    v, w = vb / den, vc / den
    bary = np.stack([1 - v - w, v, w], 1)
    safe = lambda n, d: np.clip(n / np.where(np.abs(d) < 1e-18, 1e-18, d), 0, 1)
    m = (vc <= 0) & (d1 >= 0) & (d3 <= 0)
    t = safe(d1, d1 - d3)
    bary[m] = np.stack([1 - t, t, 0 * t], 1)[m]
    m = (vb <= 0) & (d2 >= 0) & (d6 <= 0)
    t = safe(d2, d2 - d6)
    bary[m] = np.stack([1 - t, 0 * t, t], 1)[m]
    m = (va <= 0) & (d4 - d3 >= 0) & (d5 - d6 >= 0)
    t = safe(d4 - d3, (d4 - d3) + (d5 - d6))
    bary[m] = np.stack([0 * t, 1 - t, t], 1)[m]
    bary[(d1 <= 0) & (d2 <= 0)] = [1, 0, 0]
    bary[(d3 >= 0) & (d4 <= d3)] = [0, 1, 0]
    bary[(d6 >= 0) & (d5 <= d6)] = [0, 0, 1]
    q = bary[:, :1] * a + bary[:, 1:2] * b + bary[:, 2:] * c
    return q, bary


def ray_out(mesh_v, mesh_f, origins, dirs, chunk=48):
    """How far out along each ray the mesh's outermost hit is (nan: none)."""
    a, b, c = (mesh_v[mesh_f[:, i]] for i in range(3))
    e1, e2 = b - a, c - a
    out = np.full(len(origins), np.nan)
    for s in range(0, len(origins), chunk):
        o, d = origins[s:s + chunk, None], dirs[s:s + chunk, None]
        h = np.cross(d, e2[None])
        det = np.einsum('ijk,jk->ij', h, e1)
        det = np.where(np.abs(det) < 1e-12, np.nan, det)
        t0 = o - a[None]
        u = np.einsum('ijk,ijk->ij', t0, h) / det
        q = np.cross(t0, e1[None])
        v = np.einsum('ijk,ijk->ij', np.broadcast_to(d, q.shape), q) / det
        t = np.einsum('ijk,jk->ij', q, e2) / det
        ok = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (t > 0)
        t = np.where(ok, t, -np.inf)
        m = np.nanmax(np.where(np.isnan(t), -np.inf, t), 1)
        out[s:s + chunk] = np.where(np.isfinite(m), m, np.nan)
    return out


def load_bodies(path):
    with open(path, encoding='utf8') as f:
        data = json.load(f)
    return data, {n: Body(data, n) for n in data['bodies']}
