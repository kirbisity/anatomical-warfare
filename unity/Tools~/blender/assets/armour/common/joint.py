"""The plates over a hinge joint (elbow, knee): every one is a sector of one round about the joint's own cross axis, so they turn into and out of each
other as a visor's do, however far the limb bends, and never cut one another; and the limb's outline as a clean oval for the plates between."""
import numpy as np
from core import B, Mesh, apply, unit
from plates import Plate
from scipy.ndimage import gaussian_filter1d
from shapes import face_out


class Round:
    """About a joint `at`: `face` the way its outer bend looks (a knee's front, an elbow's back), `up` towards the bone above, `half` its half
    width along the axis about `middle` (m along the axis from the joint), `deep` how far out the bend stands, by the angle up (degrees): [(angle, m)]."""

    def __init__(self, kit, at, face, up, half, deep, middle=0.0, square=2.8):
        self.kit, self.at = kit, np.asarray(at, float)
        self.up = unit(up)
        self.face = unit(np.asarray(face, float) - self.up * (np.asarray(face, float) @ self.up))
        self.across = np.cross(self.face, self.up)
        self.half, self.middle, self.square = half, middle, square
        self.deep = np.asarray(deep, float)

    def point(self, q, psi, over=0.0):
        """q -1..1 from one side's pivot round the bend to the other's; psi the angle up (radians)."""
        th = np.clip(q, -1, 1) * np.pi / 2
        e = 2 / self.square
        rho = (np.interp(np.degrees(psi), self.deep[:, 0], self.deep[:, 1]) + over) * np.abs(np.cos(th)) ** e
        l = self.middle + np.sign(th) * (self.half + over) * np.abs(np.sin(th)) ** e
        return self.at + (np.cos(psi) * rho)[..., None] * self.face + (np.sin(psi) * rho)[..., None] * self.up + l[..., None] * self.across

    def out(self, p):
        return p - (self.at + self.across * self.middle)

    def lame(self, lo, hi, over, bone, cols, rows, wide=.97, relief=None, edge=None, **more):
        """A sector from `lo` to `hi` degrees (each a number or a function of q: a cusp at the middle), standing `over` more than the last."""
        value = lambda x, q: np.radians(x(q) if callable(x) else x + 0 * q)

        def f(u, v):
            a, b = value(hi, u), value(lo, u)
            return self.point(u * wide, a + (b - a) * v, over)
        # (closer columns where it turns the corner to the side)
        t = np.linspace(-1, 1, cols)
        u = np.sign(t) * np.abs(t) ** .85
        return Plate(self.kit, f, u[None], np.linspace(0, 1, rows)[:, None], self.out, bone, relief=relief, **more)

    def wing(self, side, reach, over, bone, spokes, rings, flare=.010, relief=None, start=.18, cup=0.0, **more):
        """A plate at one side of the joint: `reach` [(degrees round: 0 away from the bend, 90 up, 180 the bend, 270 down; m)], bent out at its edge. `cup`: so much its open side is drawn round before the joint."""
        R = np.asarray(reach, float)

        def f(u, v):
            a = np.radians(u)
            r = np.interp(u % 360, R[:, 0], R[:, 1]) * (start + (1 - start) * v)
            open_ = .25 + .75 * np.cos(a / 2) ** 2           # (it stands out at the open side and lies to the bend's own plate behind)
            l = self.middle + side * (self.half + over + flare * open_ * (start + (1 - start) * v) ** 2.5 - cup * np.clip(np.cos(a), 0, 1) ** 1.5 * np.asarray(v, float) ** 2)
            return self.at + (-np.cos(a) * r)[..., None] * self.face + (np.sin(a) * r)[..., None] * self.up + np.broadcast_to(l, r.shape)[..., None] * self.across
        a0, a1 = R[0, 0], R[-1, 0]
        whole = a1 - a0 >= 359
        u = np.linspace(a0, a1, spokes, endpoint=not whole)
        return Plate(self.kit, f, u[None], (np.linspace(0, 1, rings) if np.ndim(rings) == 0 else np.asarray(rings, float))[:, None], lambda p: np.broadcast_to(self.across * side, p.shape), bone, relief=relief, wrap=whole, step=(.5, .01), **more)


class Sleeve:
    """A limb's outline as an oval a plate can follow: its depth and breadth down the bone, eased, about the flesh's own middle."""

    def __init__(self, limb, wide=.018, square=2.35, ease=2.0):
        self.limb, self.square = limb, square
        self.ys = np.linspace(limb.ys[0], limb.ys[-1], 60)
        a = lambda z: limb.radius(self.ys, np.full(60, z), wide=wide)
        self.front, self.back, self.left, self.right = (gaussian_filter1d(a(z), ease, mode='nearest') for z in (0, np.pi, np.pi / 2, -np.pi / 2))

    def radius(self, y, az, out=0.0):
        g = lambda r: np.interp(y, self.ys, r)
        c, s = np.cos(az), np.sin(az)
        d, b = np.where(c > 0, g(self.front), g(self.back)) + out, np.where(s > 0, g(self.left), g(self.right)) + out
        return ((np.abs(c) / d) ** self.square + (np.abs(s) / b) ** self.square) ** (-1 / self.square)

    def drawn_in(self, y, wide, share):
        """The back of it closer by a share about a place down the bone (at a joint, where plates must pass)."""
        self.back = self.back * (1 - share * np.exp(-((self.ys - y) / wide) ** 2))
        return self

    def point(self, y, az, out=0.0):
        y, az = np.broadcast_arrays(np.asarray(y, float), np.asarray(az, float))
        return self.limb.world(y, az, self.radius(y, az, out))

    def outward(self, p):
        q = apply(np.linalg.inv(self.limb.frame), p.reshape(-1, 3))
        c = self.limb.centre(q[:, 1])
        return (np.stack([q[:, 0] - c[:, 0], 0 * q[:, 1], q[:, 2] - c[:, 1]], 1) @ self.limb.frame[:3, :3].T).reshape(p.shape)
