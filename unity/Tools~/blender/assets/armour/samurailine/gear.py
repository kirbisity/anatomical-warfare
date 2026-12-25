"""What hangs on a gunner and a spearman, for a near man alone: the lacquered cartridge box, the priming flask and a coil of match (photograph 19); the rolled ration bag over one shoulder."""
import numpy as np
from around import s_at
from core import B, Mesh, smooth, unit, weights
from kusazuri import surface
from tassets import PANELS
from plates import border, lay, rope
from shapes import ball, face_out, sheet, tube

r_ = np.radians
COVERS = {}


def build(kit):
    if not kit.near:
        return {'gear.rations': rations(kit)} if kit.crowd else {}
    return {'gear.box': Mesh.join(box(kit)), 'gear.flask': Mesh.join(flask(kit)), 'gear.match': Mesh.join(match(kit)), 'gear.rations': rations(kit)}


def hung(kit, name, u, v, out):
    """A place on a panel of the skirt, with its way out and across, and the panel's weights."""
    f = surface(kit, name, PANELS)
    p, n = lay(f, np.array([float(u)]), np.array([float(v)]), lambda q: np.stack([q[..., 0] + .012 * kit.k, 0 * q[..., 1], q[..., 2]], -1), (2e-3, 4e-3))
    W = np.zeros((1, kit.bones))
    W[0, kit.chains['kusazuri.' + name].index] = 1
    n = unit(n[0] * [1, .15, 1])
    return p[0] + n * out, n, unit(np.cross([0, 1, 0], n)), W


def block(c, n, x, size, W, zone, soft=.12):
    """A box with rounded corners, its back on the man: `size` across, high, deep."""
    y = np.cross(n, x)
    y = y if y[1] > 0 else -y
    a = np.array([-1, -1 + soft, 1 - soft, 1])
    ring = [(-1 + soft, -1), (1 - soft, -1), (1, -1 + soft), (1, 1 - soft), (1 - soft, 1), (-1 + soft, 1), (-1, 1 - soft), (-1, -1 + soft)]
    g = []
    for d, k in ((0, 1.0), (.88, 1.0), (1.0, .90)):
        g.append([c + x * p * size[0] / 2 * k + y * q * size[1] / 2 * k + n * d * size[2] for p, q in ring])
    g.append([c + n * size[2] * 1.02] * 8)
    g = np.array(g)
    return face_out(sheet(g.reshape(-1, 3), 4, 8, np.repeat(W, 32, 0), zone, wrap=True), (g - (c + n * size[2] * .4)).reshape(-1, 3))


def box(kit):
    c, n, x, W = hung(kit, 'rFront', -.10, .03, .004)
    parts = [block(c - [0, .012, 0], n, x, (.098, .066, .046), W, 'lacquer_black')]
    parts.append(block(c + [0, .020, 0], n, x, (.103, .030, .050), W, 'lacquer_black'))       # its lid
    parts.append(border(tube(np.array([c + n * .050 + [0, .010, 0], c + n * .052 + [0, -.012, 0], c + n * .046 + [0, -.026, 0]]), .0022, np.repeat(W, 3, 0), 'sash', 4, up=np.tile(n, (3, 1)))))
    return parts


def flask(kit):
    """A gourd-shaped flask of wood, a horn stopper, on a red cord."""
    c, n, x, W = hung(kit, 'rSide', .25, .24, .026)
    prof = [(0, .001), (.006, .016), (.022, .025), (.042, .0265), (.060, .019), (.072, .0125), (.082, .0095), (.098, .0085), (.101, .001)]
    a = np.arange(10) * 2 * np.pi / 10
    ax = unit(np.array([0, -1.0, 0]) + x * .25)
    s, t = x, np.cross(ax, x)
    g = np.array([[c + ax * (.052 - h) + (s * np.cos(q) + t * np.sin(q) * .8) * r for q in a] for h, r in prof])
    mid = c + ax * 0
    m = face_out(sheet(g.reshape(-1, 3), len(prof), 10, np.repeat(W, g.size // 3, 0), 'wood', wrap=True), (g - (c + ax * np.array([.052 - h for h, _ in prof])[:, None, None])).reshape(-1, 3) + 1e-6)
    row = np.repeat(np.arange(len(prof) - 1), 20)
    m.zone = np.where(row >= 5, 'black', 'wood').astype(object)
    top = c - ax * .040
    p = np.array([top, top + [0, .030, 0] + n * -.004, top + [0, .062, 0] - n * .016])
    return [m, border(tube(p, .0028, np.repeat(W, 3, 0), 'cord_red', 4, up=np.tile(n, (3, 1)))), border(ball(top, .0062, W[0], 'cord_red', 6, 4))]


def match(kit):
    """A hank of match cord, white, looped at the left side."""
    c, n, x, W = hung(kit, 'lFront', .30, .10, .008)
    parts = []
    for i in range(5):
        th = np.arange(16) * 2 * np.pi / 16
        wide, high = .026 + .004 * np.sin(i * 2.1), .062 + .010 * np.cos(i * 1.7)
        o = n * (.003 + .0046 * (i % 3)) + x * (.004 * (i - 2))
        p = np.array([c + o + x * wide * np.sin(q) + np.array([0, -1.0, 0]) * high * (.85 - np.cos(q)) for q in th])
        parts.append(border(rope(np.concatenate([p, p[:1]]), np.tile(n, (17, 1)), .0029, np.repeat(W, 17, 0), 'sash', pitch=.012)))
    q = np.arange(3) - 1
    for i in q:                                               # bound about its middle
        th = np.arange(9) * 2 * np.pi / 8
        p = np.array([c + n * .008 + np.array([0, -.012 - .006 * i, 0]) + x * .020 * np.cos(a) + n * .012 * np.sin(a) for a in th])
        parts.append(border(tube(p, .0031, np.repeat(W, 9, 0), 'sash', 4, up=np.tile([0, 1.0, 0], (9, 1)))))
    return parts


def rations(kit):
    """A long bag of cloth, knotted between the meals, from the right shoulder down to the left hip and round behind."""
    T, k = kit.trunk, kit.k
    n = kit.pick(66, 14, 0)
    t = np.linspace(0, 1, n, endpoint=False)
    # round him from the shoulder, down before to the hip, back up behind
    keys = np.array([(0, 1.0, -62, 1.418), (.10, 1, -46, 1.350), (.25, 1, -6, 1.225), (.40, 1, 44, 1.115), (.50, 1, 92, 1.080), (.62, 1, 140, 1.120), (.78, 1, 196, 1.255), (.90, 1, 232, 1.375), (1.0, 1, 298, 1.418)])
    from core import keyed
    a = r_(keyed(keys[:, [0, 2]], t, True))
    y = keyed(keys[:, [0, 3]], t, True)
    s = s_at(kit, y, a)
    beads = 11
    f = np.abs(np.sin(np.pi * beads * t))
    r = (.0085 + .0165 * f ** .55) if kit.near else np.full(n, .021)
    p, m = T.point(s, a, r * .82 + .007), T.normal(s, a)
    W = np.repeat(weights(1, {'chest': 1}, kit.bones), n, 0)
    return tube(p, r, W, 'patch', kit.pick(8, 5, 0), True, up=m, squash=.88)
