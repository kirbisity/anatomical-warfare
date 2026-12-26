"""The bevor over chin and mouth, standing in the harness's collar, and the mail standard round the neck under it. It goes with the neck: its foot is
a ball about the neck's joint, so it turns in the collar's round hole and never through it."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, weights
from plates import Plate, buckle, strap
from shapes import face_out, sheet

FOOT, TOP = -.050, .146           # its lower edge, down inside the collar (whose hole is .0935 across), and its upper before the mouth: up the neck from its joint
ROUND = np.radians(102)
FRONT = [(-.055, .0693), (-.030, .0833), (0, .0885), (.022, .0868), (.045, .0880), (.070, .0965), (.100, .1085), (.125, .1130), (.156, .1135)]
SIDE = [(-.055, .0693), (-.030, .0833), (0, .0885), (.022, .0850), (.045, .0815), (.070, .0850), (.100, .0945), (.125, .0985), (.156, .0990)]


def local(y, az):
    f, s = keyed(FRONT, y, True), keyed(SIDE, y, True)
    r = ((np.abs(np.cos(az)) / f) ** 2 + (np.abs(np.sin(az)) / s) ** 2) ** -.5
    return np.stack([r * np.cos(az), y, r * np.sin(az)], -1)


LAMES = ((.030, .146, 0), (-.004, .050, .0036), (-.032, .010, .0016), (-.050, -.022, 0))          # (its edges up the neck, how far out: chin and lip in one, then the throat's three, each over the next)


def build(kit):
    M, k = kit.body.bind[B['neck']], kit.k
    axis, way = M[:3, 3], M[:3, 1]
    out = lambda p: (p - axis) - ((p - axis) @ way)[..., None] * way
    half = np.array(kit.pick([0, .035, .09, .17, .27, .40, .55, .70, .84, 1.0], [0, .4, 1], [0, 1]))
    u = np.concatenate([-half[:0:-1], half])
    parts = []

    def lame(low, high, over, rows, rims, bare, ends=0.0):
        """One plate of it: between two heights, its middle a sharp keel with hollowed flanks, its upper edge drawn up to a point before."""
        def f(u, v):
            a = np.abs(u)
            top = high + .008 * np.exp(-(a / .20) ** 2) - .010 * a ** 1.5 - (.036 * smooth(.62, .97, a) if high >= TOP else 0)
            foot = low - .009 * np.exp(-(a / .22) ** 2) - ends * a ** 2
            y = top + (foot - top) * v              # (the first row its upper edge)
            tall = smooth(.014, .054, y) * (1 - .55 * smooth(.074, .108, y))          # (none at the root, which turns in the collar's round hole; less under the sallet)
            keel = .0185 * tall * np.clip(1 - a / .22, 0, 1) - .0050 * tall * np.exp(-((a - .36) / .15) ** 2)
            p = local(y, u * ROUND)
            r = np.linalg.norm(p[..., [0, 2]], axis=-1, keepdims=True)
            return apply(M, ((p * [1, 0, 1]) * (1 + (over * (.45 + .55 * smooth(-.006, .030, y)) + keel)[..., None] / r) + p * [0, 1, 0]).reshape(-1, 3) * k).reshape(np.shape(u) + (3,))
        return Plate(kit, f, u[None], np.linspace(0, 1, rows)[:, None], out, B['neck'], rims=rims, bare=bare)
    if kit.near:
        lip = lame(*LAMES[0], 8, {'top': ('gilt', .0022), 'left': ('roll', .0020), 'right': ('roll', .0020)}, ('foot',))
        chin = lame(*LAMES[1], 9, {'top': ('rope', .0032), 'left': ('roll', .0020), 'right': ('roll', .0020)}, ('foot',), .006)
        upper = lame(*LAMES[2], 4, {'top': ('roll', .0022)}, ('foot', 'left', 'right'))
        root = lame(*LAMES[3], 4, {'top': ('roll', .0018)}, ('foot', 'left', 'right'))
        # the pins the lip's plate turns on, and the row of heads round the root (photographs 13 and 14)
        chin.rivets([(2.2, 1.6), (2.2, chin.cols - 2.6)], .0062)
        upper.rivets([(1.6, c) for c in np.linspace(1.2, upper.cols - 2.2, 9)], .0032)
        root.rivets([(1.7, c) for c in np.linspace(1.0, root.cols - 2.0, 9)], .0032)
        for P in (lip, chin, upper, root):
            parts += P.parts
        # the strap it is held by, round behind over the mail, buckled at his left
        a = np.linspace(ROUND * .93, 2 * np.pi - ROUND * .93, 13)
        y = .046 + .010 * np.cos(a)
        q = local(y, a)
        r = np.linalg.norm(q[:, [0, 2]], axis=1, keepdims=True)
        n = np.stack([np.cos(a), 0 * a, np.sin(a)], 1)
        q = q + n * np.where(np.abs(a - np.pi) > np.pi - ROUND * 1.12, .0050, .0010)[:, None]
        W = weights(13, {'neck': 1}, kit.bones)
        p, n = apply(M, q * k), n @ M[:3, :3].T
        parts += [strap(p, n, .017, W)] + buckle(p[2] + n[2] * .0020, p[3] - p[1], n[2], .021, W[0])
    else:
        parts += lame(FOOT, TOP, .0008, kit.pick(0, 4, 2), None, ('foot',)).parts
    parts = [m.named('bevor') for m in parts]
    if not kit.far:
        n = kit.pick(16, 6, 0)
        az = np.arange(n) * 2 * np.pi / n
        rows = np.linspace(-.045, .100, kit.pick(6, 2, 0))
        q = np.array([np.stack([np.cos(az) * (.074 + .003 * np.cos(az)), np.full(n, y), np.sin(az) * .068], 1) for y in rows]) * k
        m = sheet(apply(M, q.reshape(-1, 3)), len(rows), n, weights(len(rows) * n, {'neck': 1}, kit.bones), 'mail_white', wrap=True)
        parts.append(face_out(m, out(m.v)).named('sleeves'))
    return Mesh.join(parts)
