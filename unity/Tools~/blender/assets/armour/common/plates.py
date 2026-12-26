"""Plate: a rigid sheet of steel laid on any surface given as a function, with what an armourer does to one: a real edge, rolled or roped
borders, flutes, steps where one plate laps the next, rivets, straps, buckles, lace points. For every set whose pieces are plates."""
import numpy as np
from core import Mesh, unit
from scipy.ndimage import map_coordinates
from shapes import ball, face_out, resample, sheet, studs, tube


def border(m):
    """Marked as a border: an outer face to the game, but not one that covers anything (check.py)."""
    m.side[:] = 2
    return m


def lay(f, u, v, out, step=(1e-3, 1e-3), relief=None):
    """Points and ways out of a surface f(u, v) -> (..., 3). `out`(p) tells roughly which way is out; `relief`(u, v): metres raised."""
    u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
    p = f(u, v)
    n = np.cross(f(u + step[0], v) - f(u - step[0], v), f(u, v + step[1]) - f(u, v - step[1]))
    flat = np.linalg.norm(n, axis=-1) < 1e-12
    n, o = unit(n), out(p)
    n = np.where((np.einsum('...i,...i->...', n, o) < 0)[..., None], -n, n)
    n[flat] = unit(o)[flat]
    if relief is not None:
        p = p + n * np.asarray(relief(u, v))[..., None]
    return p, n


def from_axis(a, b):
    """Out: away from a line (a limb's bone, the trunk's middle)."""
    a = np.asarray(a, float)
    d = unit(np.asarray(b, float) - a)
    return lambda p: (p - a) - ((p - a) @ d)[..., None] * d


class Held:
    """A grid of points, and a way out at each, as a surface of its own columns and rows."""

    def __init__(self, p, n, wrap=False):
        self.p, self.n, self.wrap = p, n, wrap

    def grid(self):
        rows, cols = self.p.shape[:2]
        return np.arange(cols, dtype=float)[None], np.arange(rows, dtype=float)[:, None]

    def point(self, u, v):
        u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
        p, at = self.p, u.ravel()
        if self.wrap:
            p, at = np.concatenate([p[:, -1:], p, p[:, :1]], 1), at + 1
        return np.stack([map_coordinates(p[..., i], [v.ravel(), at], order=1, mode='nearest').reshape(u.shape) for i in range(3)], -1)

    def out(self, p):
        return self.n


def flutes(s, h=.0022, sharp=.8):
    """Ridges at the whole numbers of `s` with hollows between them, nothing where `s` is nan."""
    s = np.asarray(s, float)
    c = np.abs((s + .5) % 1 - .5) * 2
    return np.where(np.isnan(s), 0, h * (1 - c ** sharp))


def rope(path, up, r, W, zone='gilt', pitch=.0118, turn=45.0, sway=None):
    """A roped border: a square cord twisted along its edge."""
    path = np.asarray(path, float)
    long = np.linalg.norm(np.diff(path, axis=0), axis=1).sum()
    n = max(4, int(long / pitch) + 1)
    q, up, w = resample(path, n, False, (up, W))
    t = unit(np.gradient(q, axis=0))
    up = unit(up - t * np.einsum('ij,ij->i', up, t)[:, None])
    s = np.cross(t, up)
    a = np.radians(turn) * np.arange(n)
    return tube(q, r, w, zone, 4, up=up * np.cos(a)[:, None] + s * np.sin(a)[:, None], sway=sway)


def bordered(kit, path, up, r, W, sway=None):
    """A gilt border the way this kit has them: roped, or (kit.even_rolls) rolled plain and round, where a cord of so few sides read as a row of teeth."""
    if not getattr(kit, 'even_rolls', False):
        return rope(path, up, r, W, pitch=getattr(kit, 'rope_pitch', .0118), sway=sway)
    return tube(path, r, W, 'gilt', 6 if r > .0028 else 5, up=up, sway=sway)


class Plate:
    """One plate on a grid of (u, v): rows run along u. `bone`: the one bone it rides (index), or its weights a point. `rims`: {'top' (first row),
    'foot' (last row), 'left', 'right': (kind, radius)}, the kinds 'roll' (the plate's own steel turned over), 'rope' (a gilt cord, twisted) and
    'gilt' (a plain one). `bare`: edges hidden under the next plate, left without their thickness. `band`: {'top' or 'foot': rows of faces drawn as an applied gilt band}."""

    def __init__(self, kit, f, u, v, out, bone, zone='steel', thick=.0018, inner=False, relief=None, rims=None, band=None, wrap=False, sway=None, step=(1e-3, 1e-3), inner_zone=None, bare=()):
        self.kit = kit
        self.p, self.n = lay(f, u, v, out, step, relief)
        self.rows, self.cols = self.p.shape[:2]
        k = self.rows * self.cols
        if np.ndim(bone) == 0:
            self.W = np.zeros((k, kit.bones))
            self.W[:, bone] = 1
        else:
            self.W = np.asarray(bone, float)
        self.sway = np.zeros(k) if sway is None else np.broadcast_to(np.asarray(sway, float), (self.rows, self.cols)).ravel()
        p, n = self.p.reshape(-1, 3), self.n.reshape(-1, 3)
        m = face_out(sheet(p, self.rows, self.cols, self.W, zone, wrap=wrap, sway=self.sway), n)
        self.parts = [m]
        if kit.near:
            if inner:
                back = m.copy(p - n * thick)
                back.f = m.f[:, ::-1]
                # (new arrays: a copy shares its own with the outer face, which was marked an inner one with it)
                back.side = np.ones(len(m.f), int)
                back.zone = np.array([inner_zone or zone] * len(m.f), dtype=object)
                # (`inner` a number: only so many rows from the foot, as far in as an eye gets)
                if inner is not True:
                    row = np.repeat(np.arange(self.rows - 1), (self.cols if wrap else self.cols - 1) * 2)
                    back = back.keep(row >= self.rows - 1 - inner)
                self.parts.append(back)
            for side in ('top', 'foot') if wrap else ('top', 'foot', 'left', 'right'):
                if side not in (rims or {}) and side not in bare:
                    self.wall(side, thick, zone, wrap)
        if band and not kit.far:
            row = np.repeat(np.arange(self.rows - 1), (self.cols if wrap else self.cols - 1) * 2)
            gilt = np.zeros(len(m.f), bool)
            for side, count in band.items():
                gilt[:len(row)] |= (row < count) if side == 'top' else (row >= self.rows - 1 - count)
            m.zone = np.where(gilt, 'gilt', m.zone.astype(str)).astype(object)
        if kit.near:
            for side, (kind, r) in (rims or {}).items():
                self.rim(side, kind, r)

    def edge(self, side):
        pick = {'top': (0, slice(None)), 'foot': (-1, slice(None)), 'left': (slice(None), 0), 'right': (slice(None), -1)}[side]
        return self.p[pick], self.n[pick], self.W.reshape(self.rows, self.cols, -1)[pick], self.sway.reshape(self.rows, self.cols)[pick]

    def wall(self, side, thick, zone, wrap):
        """The steel's own thickness along an edge that has no border."""
        p, n, W, s = self.edge(side)
        if wrap:
            p, n, W, s = (np.concatenate([x, x[:1]]) for x in (p, n, W, s))
        m = sheet(np.concatenate([p, p - n * thick]), 2, len(p), np.concatenate([W, W]), zone, sway=np.concatenate([s, s]))
        m.side[:] = 1
        away = p - (self.p[1] if side == 'top' else self.p[-2] if side == 'foot' else self.p[:, 1] if side == 'left' else self.p[:, -2])[:len(p)] if not wrap else None
        self.parts.append(m if away is None else face_out(m, np.concatenate([away, away])))

    def rim(self, side, kind, r):
        p, n, W, s = self.edge(side)
        if (kind != 'rope' or getattr(self.kit, 'even_rolls', False)) and len(p) > 14:         # (a border of its own needs no point at every flute)
            keep = np.unique(np.concatenate([np.arange(0, len(p), 2), [len(p) - 1]]))
            p, n, W, s = p[keep], n[keep], W[keep], s[keep]
        m = bordered(self.kit, p + n * r * .3, n, r * .88, W) if kind == 'rope' else tube(p + n * r * .3, r, W, 'gilt' if kind == 'gilt' else 'steel', 4 if r > getattr(self.kit, 'fine_roll', .002) else 3, up=n, sway=s)
        self.parts.append(border(m))

    def rivets(self, at, r=.0032, zone='gilt', sides=5):
        """Heads at places [(row, column)] of the grid, whole or between."""
        if self.kit.near and len(at):
            at = np.asarray(at, float)
            g = lambda x: np.stack([map_coordinates(x[..., i], at.T, order=1, mode='nearest') for i in range(3)], 1)
            W = np.repeat(self.W[int(round(at[0][0])) * self.cols + int(round(at[0][1]))][None], len(at), 0)
            self.parts.append(studs(g(self.p), unit(g(self.n)), r, W, zone, sides))
        return self


def strap(path, up, wide, W, zone='leather', thick=.0026):
    """A flat strap along a path, `up` its face."""
    return tube(np.asarray(path, float), np.full(len(path), wide / 2), W, zone, 4, squash=thick / wide * 2, up=up)


def buckle(c, along, up, size, w, zone='gilt'):
    """A square frame with its tongue, lying on a strap at `c`."""
    along, up = unit(along), unit(up)
    s = np.cross(up, along)
    q = np.array([c + along * a * size * .5 + s * b * size * .62 + up * .0018 for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    W = np.tile(w, (4, 1))
    return [tube(q, size * .11, W, zone, 4, True, up=np.tile(up, (4, 1))),
            tube(np.array([c - along * size * .5 + up * .0026, c + along * size * .55 + up * .0026]), size * .07, W[:2], zone, 3, up=np.tile(up, (2, 1)))]


def bow(c, up, side, size, w, zone='sash'):
    """A lace point tied in a small bow, flat on the plate: two loops and two ends."""
    up = unit(up)
    side = unit(np.asarray(side, float) - up * (up @ side))
    down = np.cross(side, up)
    down = down if down[1] < 0 else -down
    out = []
    for s in (-1, 1):
        loop = [(0, 0), (.5, -.18), (.95, .05), (.5, .22)]
        end = [(0, 0), (.28, .5), (.42, 1.05)]
        for path in (loop, end):
            q = np.array([c + side * s * size * a + down * size * b + up * .0022 for a, b in path])
            out.append(tube(q, .0016, np.tile(w, (len(q), 1)), zone, 3, len(q) > 3, up=np.tile(up, (len(q), 1))))
    return out + [ball(c + up * .0026, .0030, w, zone, 4, 2)]
