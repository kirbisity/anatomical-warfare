"""The brigandine (photograph 29, left): leather over small plates, no sleeves, to the hips, closed down the front by buckled straps. Its rivets are the plates' own: threes along
the armholes and the neck, single rows down and across the breast, threes and ones in turn below the belt. Behind, where no photograph shows it, only what holds the plates."""
import numpy as np
from core import Mesh, smooth, unit
from plates import border, buckle, strap
from shapes import clip, face_out, loops, resample, studs, tube
from shells import COAT, cloth, hole, quilt, sway, weigh

r_ = np.radians
FOOT = .812
OPEN = r_(3)                      # the front's edge, a little to his left of the middle: the right side lies over


def out(kit, y, phi):
    """Leather with plates in it: nearly smooth; it gives a little between their rows and is drawn in by the belt."""
    if not kit.near:
        return COAT + .004
    y, phi = np.asarray(y, float), np.asarray(phi, float)
    belt = -.0045 * np.exp(-((y - 1.035) / .018) ** 2)
    slack = .0016 * np.sin(y * 120 + 1.4 * np.sin(2 * phi)) * np.exp(-((y - 1.07) / .06) ** 2)
    broad = .0020 * np.sin(phi * 5 + 2 * np.sin(y * 9)) * smooth(1.35, 1.2, y)
    return COAT + belt + slack + broad + .004 * smooth(.95, FOOT, y)


def neck(phi):
    """Its neck hole: cut low and round before (the quilted coat shows in it), high behind."""
    return .974 - .052 * np.clip(np.cos(phi), 0, 1) ** 1.5


def body(kit):
    S, cols = quilt(kit), kit.pick(56, 14, 8)
    phi = np.linspace(-np.pi, np.pi, cols, endpoint=False) + 1e-4
    s0 = S.s(np.full(cols, 1.33), phi)
    rows = [S.up(s0 + (neck(phi) - s0) * t, phi, COAT + kit.pick(0, .004, .004)) for t in np.linspace(1, 0, kit.pick(8, 3, 2))[:-1]]
    rows += [S.on(np.full(cols, y), phi, out(kit, y, phi)) for y in np.linspace(1.33, FOOT, kit.pick(22, 6, 4))]
    p, n = (np.array([r[i] for r in rows]) for i in (0, 1))
    whole, *inside = cloth(kit, p, n, phi, kit.pick('cloth', 'riveted_boxed', 'riveted_boxed'), wrap=True, lining='plates', deep=5, thick=.0055)
    shell, cut_ = clip(whole, hole(kit, whole.v))
    parts = [shell, *inside]
    if not kit.near:
        return parts
    nn = shell.normals()[0]
    for path, closed in loops(cut_):
        if len(path) >= 6:
            q, w, m = resample(shell.v[path], 46, closed, (shell.W[path], nn[path]))
            parts.append(tube(q - m * .0030, .0042, w, 'cloth', 5, closed, up=m))
    # its edges bound: the neck, the foot, the front
    q, m = S.up(neck(phi), phi, COAT - .003)
    parts.append(tube(q, .0040, weigh(kit, q, phi), 'cloth', 5, True, up=m))
    e = p[-1] - n[-1] * .0028
    parts.append(tube(e, .0040, weigh(kit, e, phi), 'cloth', 5, True, up=n[-1], sway=sway(kit, e)))
    y = np.linspace(FOOT + .002, 1.355, 34)
    a = np.full(34, OPEN)
    q, m = S.on(y, a, out(kit, y, a) - .0004)
    parts.append(tube(q, .0032, weigh(kit, q, a), 'cloth', 4, up=m, sway=sway(kit, q)))
    q = q + [0, 0, .0044] - m * .0010
    parts.append(tube(q, .0014, weigh(kit, q, a), 'cloth_dark', 3, up=m, sway=sway(kit, q)))
    return parts


def azimuth(S, y, d):
    """The azimuth at which the arc round the shell from the front's middle is `d` m, at each height."""
    f = np.linspace(0, np.pi, 91)
    y, d = np.broadcast_arrays(np.asarray(y, float), np.asarray(d, float))
    a = np.empty(len(y))
    for i, (h, x) in enumerate(zip(y, d)):
        q, _ = S.on(np.full(91, h), f)
        a[i] = np.interp(abs(x), np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]), f) * np.sign(x)
    return a


def trefoil(p, n, r=.0046):
    """Three heads close together about each place."""
    side = unit(np.cross([0, 1.0, 0], n))
    up = np.cross(n, side)
    q = np.concatenate([p + side * np.cos(x) * r + up * np.sin(x) * r for x in r_(np.array([90, 210, 330]))])
    return q, np.concatenate([n] * 3)


def rivets(kit):
    """The pattern of photograph 29, both halves alike."""
    if not kit.near:
        return []
    S = quilt(kit)
    ones, threes = [], []             # (height, m round from the middle)
    row = lambda y0, y1, step=.031: np.arange(y0, y1, step)
    # the breast: two upright rows running into two level ones, and one by the opening
    ones += [(y, .118 + .10 * max(0, y - 1.235)) for y in row(1.155, 1.330)]
    ones += [(y, .078 + .012 * np.sin((y - 1.17) * 24)) for y in row(1.175, 1.290)]
    ones += [(y, d) for y in (1.155, 1.248) for d in np.arange(.022, .078, .024)]
    ones += [(y, .012 + .008 * (i % 2)) for i, y in enumerate(row(1.150, 1.330))]
    # below them, threes and ones in turn, level with each other
    for i, y in enumerate((1.112, 1.075, .985, .945, .905, .865, .832)):
        for j, d in enumerate((.018, .062, .106, .150)):
            (threes if (i + j) % 2 == 0 else ones).append((y, d))
    P, N = [], []

    def add(p, n, group):
        p, n = trefoil(p, n) if group else (p, n)
        P.append(p)
        N.append(n)
    lay = lambda y, a: S.on(y, a, out(kit, y, a) + .0004)
    for sign in (1, -1):
        for marks, group in ((ones, False), (threes, True)):
            y, d = np.array(marks).T
            add(*lay(y, azimuth(S, y, d * sign)), group)
        # threes down the armhole and up over the shoulder
        y = np.arange(1.075, 1.34, .042)
        add(*lay(y, r_(np.interp(y, [1.07, 1.17, 1.22, 1.27, 1.32], [78, 70, 60, 53, 50])) * sign), True)
        # behind: the plates' own rows, level, one head at each
        for y in (1.300, 1.248, 1.200, 1.155, 1.112, 1.075, .985, .945, .905, .865, .832):
            a = np.arange(180, 126 if y > 1.17 else 100, -13 if y > 1.17 else -11)[0 if sign > 0 else 1:]
            for group in (True, False):          # (threes and ones in turn, as before)
                q = a[(np.arange(len(a)) + (0 if sign > 0 else 1) + int(round(y * 1000)) // 40) % 2 == (0 if group else 1)]
                if len(q):
                    add(*lay(np.full(len(q), y), r_(q) * sign), group)
    # two close rings round the neck before
    for down, step, hi, group in ((.012, 5.4, 100, True), (.030, 6.6, 74, False)):
        a = r_(np.arange(-hi, hi + .1, step))
        a = a[np.abs(a - OPEN) > r_(2)]
        add(*S.up(neck(a) - down, a, COAT + .0004), group)
    P, N = np.concatenate(P), np.concatenate(N)
    ok = (hole(kit, P) > .10) & (np.abs(P[:, 1] / kit.k - 1.035) > .016)
    P, N = P[ok], N[ok]
    return [border(studs(P, N, .0029 * kit.k, weigh(kit, P), 'copper', 5, .55, sway=sway(kit, P)))]


def straps(kit):
    """Five straps with brass buckles across the opening, each riveted on at its one end; the first three close together on the breast."""
    if kit.far:
        return []
    S, parts = quilt(kit), []
    for y in kit.pick((1.338, 1.292, 1.222, .975, .895), (1.31, 1.22, .93), ()):
        a = azimuth(S, np.full(7, y), np.linspace(-.060, .052, 7))
        p, n = S.on(y + .004 * np.linspace(1, -1, 7), a, out(kit, y, a) + .0030)
        W = weigh(kit, p, a)
        parts.append(strap(p, n, .0165, W, thick=.0030))
        if kit.near:
            c, m = S.on(np.array([y]), azimuth(S, [y], [-.012]), out(kit, y, 0) + .0052)
            parts += buckle(c[0], p[4] - p[2], m[0], .023, W[3])
            parts.append(border(studs(p[[0]] + n[[0]] * .0014 + (p[[1]] - p[[0]]) * .4, n[[0]], .0030, W[[0]], 'copper', 6, .45)))
    return parts


def build(kit):
    out_ = {'brigandine': Mesh.join(body(kit) + rivets(kit))}
    if not kit.far:
        out_['brigandine.straps'] = Mesh.join(straps(kit))
    return out_
