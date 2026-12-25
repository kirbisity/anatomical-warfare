"""What the foot wear on their heads (photograph 29): the kettle hat, two halves met in a keel, its brim falling steeply; the open sallet, ribbed across the brow, cut square round
the face and drawn out low over the nape; the dark coif under either, and the strap under the chin. Measures on the head's own frame, for the standard head."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, unit
from plates import border
from shapes import clip, face_out, loops, resample, sheet, studs, tube

r_ = np.radians
away = lambda az: np.abs((np.asarray(az, float) + np.pi) % (2 * np.pi) - np.pi)


def place(kit, p):
    p = np.asarray(p, float)
    return apply(kit.body.bind[B['head']], p.reshape(-1, 3) * kit.body.head_r / .1025).reshape(p.shape)


def turn(kit, n):
    n = np.asarray(n, float)
    return (n.reshape(-1, 3) @ kit.body.bind[B['head']][:3, :3].T).reshape(n.shape)


def many(kit, n):
    W = np.zeros((n, kit.bones))
    W[:, B['head']] = 1
    return W


class Skull:
    """A bowl by its outline: keys (height, how far before, behind, to each side); `relief`(azimuth, height): m raised."""

    def __init__(self, keys, relief=None, square=2.1):
        self.k, self.relief, self.n = np.array(keys, float), relief, square

    def at(self, az, y, out=0.0):
        az, y = np.broadcast_arrays(np.asarray(az, float), np.asarray(y, float))
        f, b, w = (keyed(self.k[:, [0, i]], y, True) for i in (1, 2, 3))
        m, d = (f - b) / 2, (f + b) / 2
        r = ((np.abs(np.cos(az)) / d) ** self.n + (np.abs(np.sin(az)) / w) ** self.n) ** (-1 / self.n) + out
        if self.relief is not None:
            r = r + self.relief(az, y)
        return np.stack([m + r * np.cos(az), y, r * np.sin(az)], -1)

    def way(self, az, y):
        az, y = np.broadcast_arrays(np.asarray(az, float), np.asarray(y, float))
        e = 2e-3
        n = unit(np.cross(self.at(az + e, y) - self.at(az - e, y), self.at(az, y + e) - self.at(az, y - e)))
        p = self.at(az, y) - [0, .02, 0]
        return np.where((np.einsum('...i,...i->...', n, p) < 0)[..., None], -n, n)


# ---- the kettle hat

TALL, BRIM = .170, .048
FOOT = lambda az: .026 - .004 * np.cos(az)
KEEL = lambda az, y: .0042 * np.exp(-(np.abs(np.sin(az)) / .055) ** 1.4) * smooth(-.01, .11, y)
BOWL = Skull([(-.02, .1235, .1255, .1040), (.02, .1230, .1250, .1035), (.06, .1185, .1215, .1000), (.095, .1055, .1100, .0895), (.125, .0835, .0900, .0710), (.148, .0555, .0635, .0465), (.163, .0270, .0360, .0220), (TALL, .0010, .0100, .0012)], KEEL)


def kettle(kit, zone='steel'):
    near = kit.near
    rows, cols = kit.pick((14, 40), (5, 12), (3, 7))
    az = np.arange(cols) * 2 * np.pi / cols
    if near:                          # (close columns at the keel)
        az = az - .11 * np.sin(2 * az)
    t = np.linspace(0, 1, rows)[:, None] ** .8
    Y = FOOT(az)[None] + (TALL - FOOT(az)[None]) * t
    A = np.tile(az, (rows, 1))
    p, n = BOWL.at(A, Y), BOWL.way(A, np.minimum(Y, TALL - .004))
    if near:                          # (hammered, and knocked about)
        p = p + n * (.0006 * np.sin(5 * A + 60 * Y) * np.sin(3 * A - 25 * Y) * np.clip(1.2 - Y / TALL, 0, 1))[..., None]
    parts = [face_out(sheet(place(kit, p), rows, cols, many(kit, rows * cols), zone, wrap=True), turn(kit, n))]
    # the brim: hollowed a little, falling, its edge turned
    base = BOWL.at(az, FOOT(az))
    out = np.stack([np.cos(az), 0 * az, np.sin(az)], 1)
    lay = kit.pick([(0, .002), (.08, -.003), (.30, -.0150), (.60, -.0285), (.85, -.0385), (1, -.0430)], [(0, .003), (1, -.0420)], [(0, .003), (1, -.0420)])
    G = np.array([base + out * (BRIM * q + .0012) + [0, h, 0] for q, h in lay])
    m = face_out(sheet(place(kit, G), len(lay), cols, many(kit, len(lay) * cols), zone, wrap=True), np.tile(turn(kit, [[0, 1.0, 0]]), (len(lay) * cols, 1)))
    under = m.copy(m.v - turn(kit, [[0, .0018, 0]]))
    under.f = m.f[:, ::-1]
    under.zone[:] = 'steel_dark'
    parts += [m, under]
    if not near:
        return parts
    parts.append(tube(place(kit, G[-1]), .0025, many(kit, cols), zone, 6, True))
    parts.append(border(tube(place(kit, BOWL.at(az, FOOT(az) + .003, .0010)), .0016, many(kit, cols), zone, 4, True, up=turn(kit, out))))
    a = np.linspace(0, 2 * np.pi, 16, endpoint=False) + .19
    parts.append(border(studs(place(kit, BOWL.at(a, FOOT(a) + .013, .0004)), turn(kit, BOWL.way(a, FOOT(a) + .013)), .0042, many(kit, 16), zone, 8, .6, rings=2)))
    return parts


# ---- the open sallet

BROW, CHEEK, NAPE = .040, -.074, -.088
WIDE = 57                         # how far round to each side the face is open (degrees)
RIBS = lambda az, y: .0042 * np.abs(np.sin(np.pi * (y - .066) / .021)) ** .7 * smooth(.064, .069, y) * smooth(.131, .125, y) * smooth(r_(84), r_(66), away(az))
TOP = .158
SHELL = Skull([(NAPE, .1190, .1520, .1130), (-.060, .1190, .1370, .1085), (-.030, .1200, .1290, .1060), (.0, .1215, .1275, .1050), (.04, .1205, .1265, .1035), (.08, .1090, .1180, .0950), (.11, .0905, .1010, .0800), (.135, .0640, .0765, .0570), (.150, .0360, .0490, .0320),
               (TOP, .0010, .0150, .0012)], RIBS)


def edge(az):
    """The lower edge's height: the cheeks', falling to the nape."""
    a = np.degrees(away(az))
    return CHEEK + (NAPE - CHEEK) * smooth(80, 180, a) + .010 * smooth(75, 50, a)


def sallet(kit, zone='steel'):
    near = kit.near
    rows, cols = kit.pick((36, 44), (9, 14), (4, 8))
    az = np.arange(cols) * 2 * np.pi / cols
    t = np.linspace(0, 1, rows)[:, None]
    Y = edge(az)[None] + (TOP - edge(az)[None]) * t
    A = np.tile(az, (rows, 1))
    p, n = SHELL.at(A, Y), SHELL.way(A, np.minimum(Y, TOP - .004))
    whole = face_out(sheet(place(kit, p), rows, cols, many(kit, rows * cols), zone, wrap=True), turn(kit, n))
    # (a square opening, its corners rounded)
    x, y = np.degrees(away(A)) / WIDE, (Y + .2) / (BROW + .2)
    m, cut_ = clip(whole, ((x ** 9 + y ** 9) ** (1 / 9) - 1).ravel())
    nn = m.normals()[0]
    inner = m.copy(m.v - nn * .0030)
    inner.f, inner.side = m.f[:, ::-1], np.ones(len(m.f), int)
    inner.zone[:] = 'steel_dark'
    if near:                          # (only as far up as an eye gets)
        c = (m.v[m.f].mean(1) - kit.body.bind[B['head']][:3, 3])[:, 1]
        inner = inner.keep(c < .055)
    parts = [m, inner]
    if not near:
        return parts
    for path, closed in loops(cut_):
        if len(path) > 8:
            q, w, up = resample(m.v[path], 60, closed, (m.W[path], nn[path]))
            parts.append(border(tube(q, .0022, w, zone, 6, closed, up=up)))
    b = az[np.degrees(away(az)) > WIDE + 1]
    parts.append(border(tube(place(kit, SHELL.at(b, edge(b))), .0022, many(kit, len(b)), zone, 6, up=turn(kit, SHELL.way(b, edge(b))))))
    # the brow plate, riveted on over the opening, and held at the temples by a broad head
    u = np.linspace(-r_(80), r_(80), 41)
    end = np.clip((r_(80) - np.abs(u)) / r_(14), 0, 1) ** .5
    lo, hi = .0435 + .010 * (1 - end), .0690 - .008 * (1 - end)
    g = np.array([SHELL.at(u, lo + (hi - lo) * q, o) for q, o in ((0, .0004), (.02, .0036), (.5, .0042), (.98, .0036), (1, .0004))])
    parts.append(face_out(sheet(place(kit, g), 5, 41, many(kit, 205), zone), turn(kit, np.array([SHELL.way(u, lo)] * 5))))
    for at, y, r in (([-74, 74], .057, .0062), ([-96, 96, 128, -128, 160, -160], .036, .0034), ([-66, 66], -.058, .0030), ([-70, 70], .010, .0030)):
        at = r_(np.array(at, float))
        parts.append(border(studs(place(kit, SHELL.at(at, y, .0040 if r > .006 else .0004)), turn(kit, SHELL.way(at, y)), r, many(kit, len(at)), zone, 8, .6, rings=2)))
    return parts


# ---- under them

def head_r(kit, az, y):
    """The greatest of the game's heads at a height (m on the standard head)."""
    rows = np.array([[q] + list(v) for q, v in kit.body.helm_head['rows']])
    col = np.array([np.interp(np.clip(y / .1025, rows[0, 0], rows[-1, 0]), rows[:, 0], rows[:, i + 1]) for i in range(9)])
    return np.interp(away(az), np.linspace(0, np.pi, 9), col) * .1025


def coif(kit):
    """Of dark wool, over the ears and down to the collar; open round the face."""
    if kit.far:
        return []
    az = np.linspace(r_(62), r_(298), kit.pick(30, 8, 0))
    G = []
    for y in kit.pick((.050, .020, -.015, -.050, -.080, -.105, -.122), (.045, -.05, -.118), ()):
        r = head_r(kit, az, y) + .0075 + .010 * smooth(-.05, -.12, y)
        r = np.maximum(r, .080 * smooth(-.02, -.08, y))
        if kit.near:
            r = r + .0030 * np.sin(az * 9 + y * 30) * smooth(-.03, -.10, y)
        G.append(np.stack([r * np.cos(az), 0 * az + y, r * np.sin(az)], 1))
    G = np.array(G)
    n = np.tile(np.stack([np.cos(az), 0 * az, np.sin(az)], 1), (len(G), 1))
    m = face_out(sheet(place(kit, G), len(G), len(az), many(kit, len(n)), 'black'), turn(kit, n))
    if not kit.near:
        return [m]
    back = m.copy(m.v - turn(kit, n) * .003)
    back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
    q = np.concatenate([G[:, 0], G[-1, 1:], G[-2::-1, -1]])
    return [m, back, tube(place(kit, q), .0032, many(kit, len(q)), 'black', 5)]


def chin(kit):
    """The strap, from inside the helmet before the ears to under the jaw."""
    if not kit.near:
        return []
    parts = []
    for s in (1, -1):
        y = np.array([.020, -.030, -.070, -.100, -.118])
        a = r_(np.array([78, 76, 66, 48, 0.0])) * s
        r = np.array([head_r(kit, np.array([b]), h)[0] for b, h in zip(a, y)]) + np.array([.010, .006, .006, .008, .004])
        q = np.stack([r * np.cos(a), y, r * np.sin(a)], 1)
        parts.append(tube(place(kit, q), .0052, many(kit, 5), 'leather', 4, squash=.35, up=turn(kit, unit(q * [1, .4, 1]))))
    return parts


def build(kit):
    out = {'helmet.kettle': kettle(kit), 'helmet.sallet': sallet(kit), 'helmet.coif': coif(kit) + chin(kit)}
    return {n: Mesh.join(p) for n, p in out.items() if p}
