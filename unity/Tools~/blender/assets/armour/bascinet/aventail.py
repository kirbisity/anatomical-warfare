"""The aventail: the cape of mail from the bascinet's foot over the shoulders. It hangs on the vervelles and goes with the head above; its broad foot lies
on breast, back and shoulders, on four wide hinges of the chest: an arm that comes up lifts it, and it swings out a little. So the neck is covered however
the head bows, and the cape turns under the helmet as the real one does."""
import numpy as np
import bascinet
from core import B, Mesh, keyed, smooth, unit, weights
from drape import Ring, four
from hang import Capsule
from plates import border
from shapes import face_out, sheet, tube
from shoulders import SLEEVE, frame, surface
from trunk import oval, shape

r_ = np.radians
FACES = {'front': 0.0, 'lFore': r_(48), 'left': r_(96), 'back': np.pi, 'right': r_(-96), 'rFore': r_(-48)}
# its foot, on the shoulders: how high it lies, round from the front (degrees)
FOOT = [(0, 1.262), (25, 1.274), (50, 1.315), (72, 1.360), (90, 1.372), (108, 1.360), (135, 1.322), (160, 1.290), (180, 1.280)]
FINE = 1.25                       # the collar's and the aventail's rings are that much smaller than the shirt's
OVER = .0165                      # the foot off the breast (the jupon passes under it)


def rim(kit, phi):
    """Where it begins: inside the visor's foot before, on the skull's foot at the sides and behind."""
    a = np.degrees(np.abs(phi))
    y = np.where(a > 84, bascinet.rim(phi) + .004, bascinet.CHIN + .030 + (bascinet.rim(phi) + .004 - bascinet.CHIN - .030) * smooth(60, 86, a))
    p = bascinet.skull_at(phi, y, np.where(a > 88, .0018, -.006 - .004 * (a < 60)))
    return bascinet.place(kit, p)


def lifted(kit, p, clear):
    """The points brought out to stand clear of the trunk's shell (and the shoulders' rounds)."""
    T, k = shape(kit), kit.k
    clear = np.broadcast_to(clear, p.shape[:-1]).ravel()
    q = p.reshape(-1, 3).copy()
    for _ in range(2):
        o = q - np.array([T.x0, T.breast, 0])
        phi = np.arctan2(o[:, 2], o[:, 0])
        e = np.arctan2(o[:, 1], np.hypot(o[:, 0], o[:, 2]))
        s = np.where(e > 0, T.split + (1 - T.split) * e / T.top, T.s_of_y(q[:, 1]))
        on = s <= 1.0
        r = np.where(e > 0, np.linalg.norm(o, axis=1), np.hypot(o[:, 0], o[:, 2]))
        need = T.radius(np.clip(s, 0, 1), phi) + clear * k
        push = np.where(on, np.maximum(need - r, 0), 0)
        d = np.where((e > 0)[:, None], unit(o), unit(o * [1, 0, 1]))
        q = q + d * push[:, None]
    for side, t in ((1, 'l'), (-1, 'r')):
        S, d, _ = frame(kit, side, t)
        c = S + np.array([-.014, 0, 0]) * k
        v = q - c
        r = np.linalg.norm(v, axis=1)
        # (flatter on its top: shoulders.flat)
        need = (.0850 - .0125 * np.clip(-(unit(v) @ d), 0, 1) ** 1.4 + .0110) * k
        q = np.where((r < need)[:, None], c + unit(v) * need[:, None], q)
    # and of the jupon's sleeves as they are
    from scipy.spatial import cKDTree
    from shoulders import tube_at
    U, Q = np.meshgrid(np.linspace(-.95, .95, 61), np.linspace(-46, 80, 57))
    for side, t in ((1, 'l'), (-1, 'r')):
        s = tube_at(kit, side, t, U, Q, SLEEVE)
        n = unit(np.cross(np.gradient(s, axis=1), np.gradient(s, axis=0)))
        n = n * np.sign(np.einsum('...i,...i->...', n, s - frame(kit, side, t)[0]))[..., None]
        s, n = s.reshape(-1, 3), n.reshape(-1, 3)
        d, i = cKDTree(s).query(q)
        h = np.einsum('ij,ij->i', q - s[i], n[i])
        push = np.where(d < .03, np.clip(.0062 * k - h, 0, .02), 0)
        q = q + n[i] * push[:, None]
    return q.reshape(p.shape)


def sheet_of(kit, cols, rows):
    """The cape's points: always made whole and fine, and for the coarse levels picked from, a little farther out."""
    if kit.near:
        return fine(kit, cols, rows)
    phi, g = fine(kit, 49, 13)
    i, j = np.round(np.linspace(0, 12, rows)).astype(int), np.round(np.linspace(0, 48, cols)).astype(int)
    g = g[i][:, j]
    n = grid_normals(g)
    return phi[j], g + n * (kit.pick(0, .0130, .0180) * smooth(0, .5, np.linspace(0, 1, rows)))[:, None, None]


def taut(g, a):
    """Over the hollow between neck and shoulder the mail hangs from the one to the other: each column there brought up towards the straight line over it."""
    g = g.copy()
    share = .75 * smooth(48, 72, a) * smooth(142, 118, a)
    for j in np.nonzero(share > 0)[0]:
        x, y = np.hypot(g[:, j, 0], g[:, j, 2]), g[:, j, 1]
        x = np.maximum.accumulate(x + np.arange(len(x)) * 1e-6)
        hull = []
        for p in zip(x, y):
            while len(hull) > 1 and (hull[-1][1] - hull[-2][1]) * (p[0] - hull[-2][0]) <= (p[1] - hull[-2][1]) * (hull[-1][0] - hull[-2][0]):
                hull.pop()
            hull.append(p)
        h = np.array(hull)
        g[:, j, 1] += share[j] * np.maximum(0, np.interp(x, h[:, 0], h[:, 1]) - y)
    return g


def fine(kit, cols, rows):
    phi = np.linspace(-np.pi, np.pi, cols)
    k = kit.k
    top = rim(kit, phi)
    a = np.degrees(np.abs(phi))
    # (a broad oval, out over the points of the shoulders)
    c, s = np.cos(phi), np.sin(phi)
    reach = oval(phi, .168, .164, .222, 2.1, 0.0)
    uneven = .0050 * np.sin(phi * 5 + .7) * np.sin(phi * 3 + 2) + .0025 * np.sin(phi * 13)
    foot = np.stack([-.010 + reach * c, keyed(FOOT, a, True) + uneven * (not kit.far), reach * s], 1) * k
    # (over the shoulders it runs on down the round of the arm, and lies on it)
    side = smooth(46, 70, a) * smooth(136, 112, a)
    lie = np.zeros_like(foot)
    for s_, t in ((1, 'l'), (-1, 'r')):
        f, _ = surface(kit, s_, t)
        on = phi * s_ > 0
        lie[on] = f(np.clip((a[on] - 91) / 46, -1, 1) * .80, 40 + 0 * a[on], SLEEVE + .0050)
    foot = foot * (1 - side)[:, None] + lie * side[:, None]
    # the root of the neck, where it bends from hanging to lying
    r = keyed([(0, .160), (60, .164), (90, .182), (130, .154), (180, .142)], a, True)
    y = keyed([(0, 1.414), (60, 1.464), (90, 1.504), (130, 1.484), (180, 1.454)], a, True)
    bend = np.stack([-.008 + r * np.cos(phi), y, r * np.sin(phi)], 1) * k
    v = np.linspace(0, 1, rows)[:, None, None]
    clear = np.repeat((OVER + .0080 * smooth(80, 115, a) + .0065 * smooth(80, 45, a))[None], rows, 0)
    g = top * (1 - v) ** 2 + 2 * bend * v * (1 - v) + foot * v ** 2
    for _ in range(4):              # clear of all under it, and smooth again
        g = lifted(kit, g, clear)
        for _ in range(2):
            g[1:-1] = g[1:-1] * .5 + .25 * (g[:-2] + g[2:])
            g[:-1, 1:-1] = g[:-1, 1:-1] * .5 + .25 * (g[:-1, :-2] + g[:-1, 2:])
            g[:, 0] = g[:, -1] = (g[:, 1] + g[:, -2]) / 2
            g[0] = top
    g[-1, 1:-1] = g[-1, 1:-1] * .5 + .25 * (g[-1, :-2] + g[-1, 2:])
    g = taut(lifted(kit, g, clear - .002), a)
    g[0] = top
    if True:                        # soft folds where it lies on the shoulders
        n = grid_normals(g)
        g = g + n * ((.0042 if kit.near else 0) * smooth(.35, .9, v[..., 0]) * (np.sin(phi * 11 + .5) + .5 * np.sin(phi * 17)))[..., None]
    return phi, g


def grid_normals(g):
    du = np.gradient(g, axis=1)
    du[:, 0] = du[:, -1] = g[:, 1] - g[:, -2]
    n = unit(np.cross(du, np.gradient(g, axis=0)))
    c = g.mean((0, 1)) - [0, .1, 0]
    return n * np.sign(np.einsum('...i,...i->...', n, g - c).mean())


def ring(kit):
    """Its hinges, on the chest about the root of the neck."""
    if kit.far:
        return None
    if 'aventail' in kit.chains:
        return kit.chains['aventail']
    k = kit.k
    neck = kit.body.bind[B['neck']][:3, 3]
    J = {'front': ([.088, 1.385, 0], [.158, 1.262, 0]), 'back': ([-.100, 1.420, 0], [-.160, 1.285, 0]), 'left': ([-.012, 1.452, .098], [-.012, 1.418, .215])}
    J['lFore'] = ([.055, 1.420, .068], [.108, 1.315, .128])
    J.update({'r' + n[1:] if n == 'lFore' else 'right': tuple([x, y, -z] for x, y, z in J[n]) for n in ('left', 'lFore')})

    def rests(n):
        """What it lies on: a round just under it, so that it swings out and never in."""
        a, b = (np.array(x) * k for x in J[n])
        d, o = unit(b - a), np.array([np.cos(FACES[n]), 0, np.sin(FACES[n])])
        o = unit(o - d * (o @ d))
        across = np.cross(d, o)
        c = a + (b - a) * .75 - o * .0605 * k
        return Capsule('chest', c - across * .05 * k, c + across * .05 * k, .060 * k, .060 * k)
    stops = {}
    for side, n, t in ((1, 'left', 'l'), (-1, 'right', 'r')):
        S, d, o = frame(kit, side, t)
        U = lambda y: S + d * y * k + np.array([-.014, 0, 0]) * k
        stops[n] = [[Capsule(t + 'UpperArm', U(.015), U(.20), .079 * k, .098 * k), rests(n)]]
        n = t + 'Fore'
        stops[n] = [[Capsule(t + 'UpperArm', U(.02), U(.20), .086 * k, .072 * k), rests(n)]]
    stops['front'], stops['back'] = [[rests('front')]], [[rests('back')]]

    def line(phi, y):
        n = next(q for q in FACES if abs(FACES[q] - phi) < 1e-6)
        return np.array(J[n][0 if y > .5 else 1]) * k
    faces = FACES if kit.near else {n: v for n, v in FACES.items() if 'Fore' not in n}
    kit.chains['aventail'] = Ring(kit, 'aventail', 'chest', faces, line, np.array([1.0, 0.0]), lambda n: stops[n], (.10,), limits=(6,), pushed=(100,), hang=(.35,), slide=(.02,))
    return kit.chains['aventail']


def weigh(kit, v, phi):
    """v: 0 at the helmet .. 1 the foot."""
    head, foot = 1 - smooth(.02, .27, v), smooth(.19, .47, v)
    neck = np.clip(1 - head - foot, 0, 1)
    base = weights(len(v), {'head': head, 'neck': neck, 'chest': foot}, kit.bones)
    R = ring(kit)
    if R is None:
        return base
    from drape import between
    share = between(phi, R.faces) * smooth(.36, .66, v)[:, None]
    W = np.zeros((len(v), kit.bones))
    W[:, :base.shape[1]] = base
    take = W[:, B['chest']].copy()
    for i, c in enumerate(R.chains):
        W[:, c[0].index] += take * share[:, i]
    W[:, B['chest']] = take * (1 - share.sum(1))
    return four(W)


def widened(kit, m, phi, rows, cols):
    """Its rings in straight files, more of them round at two courses on the way down, as a mail-maker widens a cape; whole numbers of them, so they run on behind."""
    bands = [(0, rows)] if kit.far else [(0, rows // 2 + 1), (rows // 2, rows)] if kit.crowd else [(0, 4), (3, 8), (7, rows)]
    round_ = [1.20] if kit.far else [1.08, 1.40] if kit.crowd else [.96, 1.20, 1.48]
    v = m.uv[:, 1] * FINE
    out = []
    r = np.repeat(np.arange(rows - 1), (cols - 1) * 2)
    for (a, b), wide in zip(bands, round_):
        q = m.copy()
        q.uv = np.stack([np.tile(phi, rows) * wide / (2 * np.pi), v], 1)
        out.append(q.keep((r >= a) & (r < b - 1)))
    return out


def build(kit):
    ring(kit)
    cols, rows = kit.pick(45, 13, 7), kit.pick(13, 5, 3)
    phi, g = sheet_of(kit, cols, rows)
    n = grid_normals(g).reshape(-1, 3)
    v = np.repeat(np.linspace(0, 1, rows), cols)
    W = weigh(kit, v, np.tile(phi, rows))
    sway = .5 * smooth(.55, 1, v)
    m = face_out(sheet(g.reshape(-1, 3), rows, cols, W, 'mail', sway=sway), n)
    parts = widened(kit, m, phi, rows, cols)
    if kit.near:
        b = m.copy(m.v - n * .003)
        b.f, b.side = m.f[:, ::-1], np.ones(len(m.f), int)
        row = np.repeat(np.arange(rows - 1), (cols - 1) * 2)
        parts.append(b.keep(row >= rows - 4))
        e = slice((rows - 1) * cols, None)
        parts.append(border(tube(m.v[e] - n[e] * .001, .0034, W[e], 'mail', 3, up=n[e], sway=sway[e])))
    return Mesh.join(parts).named('helmet.aventail')
