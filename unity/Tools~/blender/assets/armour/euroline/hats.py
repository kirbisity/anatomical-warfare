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


def kettle(kit, zone='steel', BOWL=BOWL, TALL=TALL, BRIM=BRIM, fall=1.0):
    near = kit.near
    rows, cols = kit.pick((12, 36), (5, 12), (3, 7))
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
    G = np.array([base + out * (BRIM * q + .0012) + [0, h * fall, 0] for q, h in lay])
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


# an older, plainer one: a round low skull, a broad flat brim, left dark from the forge (the kettle hats of the 14th century have both shapes)
LOW = Skull([(-.02, .1240, .1260, .1050), (.02, .1235, .1255, .1045), (.05, .1205, .1230, .1020), (.080, .1090, .1130, .0935), (.105, .0900, .0955, .0780), (.125, .0650, .0715, .0565), (.138, .0360, .0430, .0310), (.144, .0010, .0060, .0012)],
            lambda az, y: .0016 * np.exp(-(np.abs(np.sin(az)) / .06) ** 1.4) * smooth(-.01, .11, y))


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


# ---- the nasal helmet of about 1200 (photographs 94 to 96)

NTOP = .182
NASAL = Skull([(.010, .1235, .1265, .1040), (.05, .1215, .1245, .1020), (.09, .1120, .1160, .0940), (.125, .0905, .0950, .0765), (.150, .0650, .0695, .0550), (.170, .0350, .0390, .0290), (NTOP, .0010, .0040, .0010)],
              lambda az, y: .0022 * np.exp(-(np.abs(np.sin(az)) / .05) ** 1.5) * smooth(.02, .10, y))


def nasal(kit, zone='steel'):
    near = kit.near
    foot = lambda a: .026 - .022 * smooth(40, 130, np.degrees(away(a)))
    rows, cols = kit.pick((13, 36), (5, 12), (3, 7))
    az = np.arange(cols) * 2 * np.pi / cols
    t = np.linspace(0, 1, rows)[:, None] ** .85
    Y = foot(az)[None] + (NTOP - foot(az)[None]) * t
    A = np.tile(az, (rows, 1))
    parts = [face_out(sheet(place(kit, NASAL.at(A, Y)), rows, cols, many(kit, rows * cols), zone, wrap=True), turn(kit, NASAL.way(A, np.minimum(Y, NTOP - .004))))]
    # the bar before the nose, broader below, standing off it
    h = np.linspace(.040, -.052, kit.pick(9, 3, 2))
    x = keyed([(-.052, .1390), (-.03, .1370), (.0, .1310), (.026, .1262), (.040, .1240)], h, True)
    w = keyed([(-.052, .0165), (-.035, .0150), (.0, .0105), (.026, .0120), (.040, .0140)], h, True)
    g = np.stack([np.stack([x - .0035, h, -w], 1), np.stack([x + .0010, h, -w * .5], 1), np.stack([x + .0024, h, 0 * h], 1), np.stack([x + .0010, h, w * .5], 1), np.stack([x - .0035, h, w], 1)], 1)
    m = sheet(place(kit, g), len(h), 5, many(kit, 5 * len(h)), zone, .0022 if near else 0, turn(kit, np.tile([1.0, 0, 0], (5 * len(h), 1))), inner_zone='steel_dark')
    parts.append(m)
    if not near:
        return parts
    # the brow band, its upper edge cut in teeth, riveted
    u = np.linspace(0, 2 * np.pi, 97)[:-1]
    tooth = .0055 * np.abs(((u * 24 / (2 * np.pi)) % 1) * 2 - 1) * smooth(75, 60, np.degrees(away(u)))
    lay = [(foot(u) - .001, .0002), (foot(u), .0026), (foot(u) + .021 + tooth, .0026), (foot(u) + .0215 + tooth, .0002)]
    G = np.array([NASAL.at(u, y, o) for y, o in lay])
    parts.append(face_out(sheet(place(kit, G), 4, 96, many(kit, 384), zone, wrap=True), turn(kit, np.array([NASAL.way(u, foot(u) + .01)] * 4))))
    a = np.linspace(0, 2 * np.pi, 18, endpoint=False) + .17
    parts.append(border(studs(place(kit, NASAL.at(a, foot(a) + .010, .0026)), turn(kit, NASAL.way(a, foot(a) + .010)), .0036, many(kit, 18), zone, 7, .6)))
    return parts


# ---- under them

def head_r(kit, az, y):
    """The greatest of the game's heads at a height (m on the standard head)."""
    rows = np.array([[q] + list(v) for q, v in kit.body.helm_head['rows']])
    col = np.array([np.interp(np.clip(y / .1025, rows[0, 0], rows[-1, 0]), rows[:, 0], rows[:, i + 1]) for i in range(9)])
    return np.interp(away(az), np.linspace(0, np.pi, 9), col) * .1025


def coif(kit, zone='cloth_dark'):
    """Of dark wool, or of mail (photographs 93 to 96), over the ears and down to the collar; open round the face."""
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
    m = face_out(sheet(place(kit, G), len(G), len(az), many(kit, len(n)), zone), turn(kit, n))
    if zone == 'mail':
        m.uv[:, 0] = np.tile(az, len(G)) * .600 / (2 * np.pi)
    if not kit.near:
        return [m]
    back = m.copy(m.v - turn(kit, n) * .003)
    back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
    q = np.concatenate([G[:, 0], G[-1, 1:], G[-2::-1, -1]])
    return [m, back, tube(place(kit, q), .0032, many(kit, len(q)), 'leather' if zone == 'mail' else zone, 5)]


def hood(kit):
    """The hood of wool a man wears under his helmet, in the cloth of his hose: close over the ears and under the chin, down the neck, its foot lying on the shoulders all round in heavy
    folds (photograph 29)."""
    if kit.far:
        return []
    from shells import quilt
    S, k = quilt(kit), kit.k
    cols = kit.pick(64, 12, 0)
    az = np.linspace(-np.pi, np.pi, cols + 1)                # (its last column at the first's place)
    fore, rear = smooth(r_(80), r_(20), np.abs(az)), smooth(r_(95), r_(140), np.abs(az))          # (behind, over the coat's collar)
    G, H = [], []                     # (its places; how much each row goes with the head, the neck and the chest)
    for y in kit.pick((.050, .020, -.012, -.040, -.066, -.088, -.104), (.045, -.05, -.10), ()):
        r = np.maximum(head_r(kit, az, max(y, -.092)) + .0075 + .004 * smooth(-.05, -.10, y), (.080 + .014 * rear) * smooth(-.02, -.08, y))
        r = r - .010 * fore * smooth(-.090, -.104, y) + kit.pick(0, .012, 0)
        if kit.near:
            r = r + .0020 * np.sin(az * 9 + y * 30) * smooth(-.03, -.09, y)
        G.append(place(kit, np.stack([r * np.cos(az), 0 * az + y, r * np.sin(az)], 1)))
        a = float(smooth(-.115, -.070, y))
        H.append((a, 1 - a, 0))
    last = G[-1]
    # drawn in under the jaw, slack at the neck, then out over the shell of the quilted coat to an uneven hem a hand below the neck
    fold = .0080 * (1 - np.abs(np.sin(az * 3.5 + .9 * np.sin(2 * az)))) ** 1.5 + .0028 * np.sin(az * 12 + 1)
    low = .885 + .020 * np.sin(az) ** 2 + .008 * np.sin(5 * az + 1) + .005 * np.sin(8 * az)
    for t in kit.pick((.12, .26, .40, .54, .68, .82, .93, 1.0), (.35, 1.0), ()):
        p, n = S.up(.990 + (low - .990) * t, az, .0165 + (.002 + fold) * smooth(.15, .8, t) * (1 if kit.near else .5))
        near = smooth(0, .42, t)
        q = last * (1 - near) + p * near
        q[:, 1] = np.minimum(q[:, 1], last[:, 1] - .030 * t * k)
        if kit.near:                  # (a slack roll of cloth where it turns from the neck to the shoulder)
            out = unit((q - q.mean(0)) * [1, 0, 1])
            q = q + out * (.0050 * np.exp(-((t - .20) / .10) ** 2) * (1 + .6 * np.sin(az * 5 + 2)) + .010 * rear * np.exp(-((t - .28) / .18) ** 2))[:, None] * k
        G.append(q)
        c = float(smooth(.05, .75, t))
        H.append((0, 1 - c, c))
    G = np.array(G)
    rows = len(G)
    W = np.zeros((rows * (cols + 1), kit.bones))
    for i, bone in enumerate(('head', 'neck', 'chest')):
        W[:, B[bone]] = np.repeat([h[i] for h in H], cols + 1)
    way = np.tile(turn(kit, np.stack([np.cos(az), 0 * az + .15, np.sin(az)], 1)), (rows, 1))
    whole = face_out(sheet(G, rows, cols + 1, W, 'trim'), way)
    # his face, from the brow to under the chin
    row = np.repeat(np.array(list(kit.pick((.050, .020, -.012, -.040, -.066, -.088, -.104), (.045, -.05, -.10), ())) + [-.2] * (rows - kit.pick(7, 3, 0))), cols + 1)
    x, y = np.tile(np.abs(np.degrees(az)) / 60, rows), np.maximum(.010 - row, 0) / .102
    m, cut_ = clip(whole, (x ** 2.6 + y ** 2.6) ** (1 / 2.6) - 1)
    if not kit.near:
        return [m]
    nn = m.normals()[0]
    back = m.copy(m.v - nn * .003)
    back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
    parts = [m, back]
    for path, closed in loops(cut_):
        if len(path) > 8:
            q, w, up = resample(m.v[path], 34, closed, (m.W[path], nn[path]))
            parts.append(tube(q, .0030, w, 'trim', 5, closed, up=up))
    e = (rows - 1) * (cols + 1) + np.arange(cols)
    return parts + [tube(whole.v[e], .0034, W[e], 'trim', 5, True, up=way[e])]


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
    out = {'helmet.kettle': kettle(kit), 'helmet.kettleLow': kettle(kit, 'iron', LOW, .144, .060, .52), 'helmet.sallet': sallet(kit), 'helmet.nasal': nasal(kit), 'helmet.coif': coif(kit) + chin(kit), 'helmet.hood': hood(kit) + chin(kit), 'helmet.mail': coif(kit, 'mail') + chin(kit)}
    return {n: Mesh.join(p) for n, p in out.items() if p}
