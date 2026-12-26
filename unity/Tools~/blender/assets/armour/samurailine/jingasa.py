"""The ashigaru's war hat (jingasa): a low cone of sixteen gores of thin iron, each lapped over the next with a raised seam, its foot turned flatter into a brim with a rolled edge,
lacquered; a padded ring inside, and a white cord under the chin (photograph 18). And the headband of a man without one."""
import numpy as np
from core import B, Mesh, keyed, unit
from kabuto import head_out, one, place, turnway
from menpo import face_at
from plates import Plate, border, lay, rope
from shapes import ball, face_out, sheet, studs, tube

r_ = np.radians
GORES = 16
AFT, TIP, RIM, BROW = -.006, .186, .205, .052       # its middle, its point's height, its brim's radius and height over the head's middle (m on a head of r = .1025)
# out from the middle: how high (0 the brim, 1 the point)
LINE = [(0, 1.0), (.045, .975), (.12, .885), (.30, .660), (.50, .425), (.68, .235), (.80, .125), (.90, .055), (.965, .018), (1.0, .0)]
TILT = -4.0                       # a little down before (degrees)
COVERS = {}


def at(az, q):
    """A place on it: round from the front, and the share of its radius."""
    az, q = np.broadcast_arrays(np.asarray(az, float), np.asarray(q, float))
    r = RIM * q * (1 + .015 * np.cos(az))
    y = BROW + (TIP - BROW) * keyed(LINE, q, True)
    x, z = AFT + r * np.cos(az), r * np.sin(az)
    c, s = np.cos(r_(TILT)), np.sin(r_(TILT))
    return np.stack([x * c - (y - BROW) * s, BROW + (y - BROW) * c + x * s, z], -1)


def build(kit):
    return {'helmet.jingasa': Mesh.join(hat(kit)), 'hat.band': Mesh.join(band(kit))}


def hat(kit):
    head = B['head']
    f, out = lambda a, q: place(kit, at(a, q)), head_out(kit, .02)
    up = lambda p: p - place(kit, [0, -.05, 0])
    if not kit.near:
        cols = kit.pick(None, 12, 8)
        a = np.arange(cols) * 2 * np.pi / cols
        P = Plate(kit, f, a[None], np.array(kit.pick(None, [.03, .45, .85, 1.0], [.03, .6, 1.0]))[:, None], up, head, 'lacquer', wrap=True, step=(.02, .004), bare=('top', 'foot'))
        under = Plate(kit, f, a[None], np.array([.45, 1.0])[:, None], up, head, 'lacquer', wrap=True, step=(.02, .004), relief=lambda x, y: np.full(np.shape(y), -.003), bare=('top', 'foot')).parts[0]
        under.f = under.f[:, ::-1]
        return P.parts + [under]
    # a gore is three columns, and stands a hair proud where it lies over its neighbour
    q = np.array([.018, .045, .10, .20, .34, .48, .62, .74, .84, .92, .97, 1.0])
    g = 2 * np.pi / GORES
    a = np.concatenate([i * g + g * np.array([.0, .06, .5, .97]) for i in range(GORES)])
    step = np.tile([.0014, .0011, .0004, .0], GORES)
    P = Plate(kit, f, a[None], q[:, None], up, head, 'lacquer', wrap=True, step=(.02, .004), relief=lambda x, y: np.broadcast_to(step, np.shape(y)), bare=('top', 'foot'))
    parts = P.parts
    m = Plate(kit, f, (np.arange(32) * 2 * np.pi / 32)[None], np.array([.30, .60, .82, 1.0])[:, None], up, head, 'lacquer', wrap=True, step=(.02, .004), relief=lambda x, y: np.full(np.shape(y), -.0020), bare=('top', 'foot')).parts[0]
    m.f = m.f[:, ::-1]
    m.side[:] = 1
    parts.append(m)
    # the brim's edge, wired
    e = np.arange(48) * 2 * np.pi / 48
    p, n = lay(f, e, np.full(48, .998), up, (.02, .004))
    parts.append(border(tube(p - n * .0006, .0024, one(kit, head, 48), 'lacquer_edge', 5, True, up=n)))
    # the seams, and a rivet or two on each
    for i in range(GORES):
        t = np.array([.05, .12, .28, .48, .68, .84, .97])
        p, n = lay(f, np.full(7, i * g + g * .03), t, up, (.02, .004))
        parts.append(border(tube(p + n * .0010, np.linspace(.0010, .0017, 7), one(kit, head, 7), 'lacquer', 4, up=n)))
    p, n = lay(f, (np.arange(GORES) + .10) * g, np.where(np.arange(GORES) % 2, .60, .66), up, (.02, .004))
    parts.append(border(studs(p, n, .0030, one(kit, head, GORES), 'lacquer', 6, .5)))
    c = place(kit, at(0.0, 0.0))
    n = turnway(kit, [[0, 1.0, 0]])[0]
    parts.append(border(studs((c + n * .0004)[None], n[None], .0085, one(kit, head, 1), 'lacquer', 10, .45, rings=2)))
    return parts + cushion(kit) + cord(kit)


def cushion(kit):
    """The padded ring it sits on, dark in its shade."""
    a = np.arange(20) * 2 * np.pi / 20
    c, s = np.cos(a), np.sin(a)
    r = lambda k: ((np.abs(c) / np.where(c > 0, .113, .122)) ** 2.15 + (np.abs(s) / .094) ** 2.15) ** (-1 / 2.15) * k
    g = np.array([np.stack([r(k) * c - .002, np.full(20, y) + .010 * np.clip(-c, 0, 1), r(k) * s], 1) for k, y in ((.96, .088), (1.0, .076), (1.0, .062), (.965, .058))])
    m = sheet(place(kit, g).reshape(-1, 3), 4, 20, one(kit, B['head'], 80), 'black', wrap=True)
    return [face_out(m, turnway(kit, np.tile(np.stack([c, -.2 + 0 * a, s], 1), (4, 1))))]


def cord(kit):
    """The chin cord: from the hat's sides down before the ears, over the cheeks, crossed on the chin and tied under it."""
    f = lambda a, y: place(kit, np.stack([(face_at(kit, y, a) + .0034) * np.cos(a), y, (face_at(kit, y, a) + .0034) * np.sin(a)], -1))
    out = lambda p: p - place(kit, [-.03, -.05, 0])
    a = r_(np.array([82, 80, 75, 66, 54, 38, 18, 0]))
    y = np.array([.052, .010, -.026, -.058, -.082, -.100, -.110, -.1125])
    A, Y = np.concatenate([a, -a[-2::-1]]), np.concatenate([y, y[-2::-1]])
    q = np.linspace(0, len(A) - 1, 31)
    w = lambda x: keyed(np.stack([np.arange(len(x)), x], 1), q, True)
    p, n = lay(f, w(A), w(Y), out, (.01, .0012))
    W = one(kit, B['head'], len(p))
    parts = [border(rope(p, n, .0036, W, 'sash', pitch=.013))]
    c, m = p[15], n[15]
    parts.append(border(ball(c + m * .002, .0085, W[0], 'sash', 7, 5)))
    for side, long in ((1, .046), (-1, .036)):
        e = c + np.array([[.004, 0, 0], [.013, -.015, .007 * side], [.013, -long, .011 * side]])
        parts.append(border(tube(e, np.array([.0036, .0038, .0044]), W[:3], 'sash', 5, up=np.tile(m, (3, 1)))))
    return parts


# the greatest outline of the game's five faces and of their skulls round the brow (m on a head of r = .1025; heights, then every 15 degrees from the front): the common head's own brow is
# 5 to 9 mm slimmer, and a band laid on that sank into the men's foreheads
BROWS = (np.array([.010, .020, .030, .040, .050, .060]), np.array([
    [.1024, .1021, .0982, .0860, .0745, .0678, .0661, .0672, .0743, .0816, .0918, .0959, .0982], [.1025, .1026, .0994, .0862, .0739, .0684, .0653, .0674, .0755, .0829, .0931, .0971, .0991],
    [.1018, .1019, .0990, .0861, .0742, .0686, .0657, .0680, .0759, .0831, .0936, .0971, .0989], [.1008, .1001, .0952, .0856, .0744, .0688, .0658, .0682, .0758, .0832, .0934, .0969, .0982],
    [.0999, .0990, .0934, .0839, .0730, .0674, .0657, .0672, .0754, .0823, .0913, .0956, .0966], [.0983, .0974, .0918, .0833, .0724, .0654, .0642, .0660, .0744, .0808, .0886, .0907, .0914]]))


def brow(y, a):
    from scipy.ndimage import map_coordinates
    y, a = np.broadcast_arrays(np.asarray(y, float), np.abs((np.asarray(a, float) + np.pi) % (2 * np.pi) - np.pi))
    # (a man's cropped hair lies between it and his head from the temples back)
    return map_coordinates(BROWS[1], [np.interp(y, BROWS[0], np.arange(6)), a / r_(15)], order=1, mode='nearest') + .0025 * np.clip((a - r_(50)) / r_(25), 0, 1)


def band(kit):
    """The hachimaki: a folded cotton band round the brow, knotted behind."""
    cols = kit.pick(30, 10, 6)
    a = np.arange(cols) * 2 * np.pi / cols
    ys = np.array(kit.pick([.052, .049, .036, .027, .022], [.052, .022], [.052, .022]))
    over = np.array(kit.pick([.001, .0045, .0058, .0045, .001], [.005, .005], [.007, .007]))
    c = np.cos(a)
    g = []
    for y, o in zip(ys, over):
        h = y - .014 * (1 - c) * .5 + (.0012 * np.sin(5 * a + y * 200) if kit.near else 0)
        r = np.maximum(brow(h, a), face_at(kit, h, (a + np.pi) % (2 * np.pi) - np.pi)) + o + .002
        g.append(np.stack([r * c, h, r * np.sin(a)], 1))
    g = np.array(g)
    m = sheet(place(kit, g).reshape(-1, 3), len(ys), cols, one(kit, B['head'], g.size // 3), 'sash', wrap=True)
    parts = [face_out(m, turnway(kit, np.tile(np.stack([c, 0 * a, np.sin(a)], 1), (len(ys), 1))))]
    if kit.near:
        k = np.array([g[2, cols // 2, 0] - .006, g[2, cols // 2, 1], 0])
        w = one(kit, B['head'], 3)
        parts.append(border(ball(place(kit, k), .0125, w[0], 'sash', 7, 5, (.8, 1, 1.1))))
        for s, long in ((1, .070), (-1, .055)):
            e = np.array([k, k + [-.012, -.022, .012 * s], k + [-.013, -long, .020 * s]])
            parts.append(border(tube(place(kit, e), np.array([.006, .0085, .0095]), w, 'sash', 5, up=np.tile(turnway(kit, [[-1.0, 0, 0]]), (3, 1)), squash=.35)))
    return parts
