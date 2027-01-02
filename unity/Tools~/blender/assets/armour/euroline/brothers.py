"""The knights and sergeants of the orders, 1187 to 1291 (photographs 01 to 04, 93 to 98): the flat-topped great helm, mail to the wrist and to the foot, a cross sewn on the surcoat.
And the slashed cloth of the landsknechts, about 1500 to 1530 (photographs 20, 21): sleeves and hose in two colours under the common breastplate."""
import numpy as np
import hose
import mail
import marks
from core import Mesh, smooth
from hats import Skull, away, many, place, turn
from padding import sleeve
from plates import border
from shapes import face_out, sheet, studs, tube

r_ = np.radians
ALL = (-180, 180, 'all')
COVERS = {}
for t in 'lr':
    COVERS[t + 'Mail.long'] = COVERS[t + 'Sleeve.slashed'] = [(t + 'UpperArm', -.12, 1.02, *ALL), (t + 'Forearm', 0, .68, *ALL)]
    COVERS[t + 'Mail.leg'] = COVERS[t + 'Hose.slashed'] = hose.COVERS[t + 'Hose']
for n in ('surcoat.brother', 'surcoat.pale'):
    COVERS[n] = []

# ---- the great helm

SIGHT = .012
HELM = Skull([(-.160, .1300, .1200, .1090), (-.120, .1370, .1260, .1130), (-.060, .1410, .1310, .1160), (SIGHT, .1400, .1320, .1165), (.050, .1350, .1300, .1140), (.112, .1180, .1160, .1000)], lambda az, y: .0030 * np.exp(-(np.abs(np.sin(az / 2)) / .05) ** 1.3), 2.25)
CROWN = .112
HEM = lambda az: -.116 - .036 * np.clip(np.cos(az), 0, 1) ** 1.5


def helm(kit):
    near, cols = kit.near, kit.pick(48, 12, 7)
    rows = kit.pick(12, 4, 2)
    az = np.arange(cols) * 2 * np.pi / cols
    t = np.linspace(0, 1, rows)[:, None]
    A, Y = np.tile(az, (rows, 1)), HEM(az)[None] + (CROWN - HEM(az)[None]) * t
    whole = face_out(sheet(place(kit, HELM.at(A, Y)), rows, cols, many(kit, rows * cols), 'steel', wrap=True), turn(kit, HELM.way(A, np.minimum(Y, CROWN - .004))))
    # its flat crown, a little domed
    top = HELM.at(az, CROWN)
    G = np.array([top * [q, 1, q] + [0, .0075 * (1 - q * q), 0] for q in kit.pick((1, .96, .6, .02), (1, .02), (1, .02))])
    parts = [whole, face_out(sheet(place(kit, G), len(G), cols, many(kit, len(G) * cols), 'steel', wrap=True), np.tile(turn(kit, [[0, 1.0, 0]]), (len(G) * cols, 1)))]
    dark = lambda a0, a1, lo, hi, n, o: face_out(sheet(place(kit, np.array([HELM.at(np.linspace(a0, a1, n), y, o) for y in (lo, hi)])), 2, n, many(kit, 2 * n), 'black'), turn(kit, np.array([HELM.way(np.linspace(a0, a1, n), SIGHT)] * 2)))
    for s in (1, -1):
        parts.append(dark(s * r_(7), s * r_(62), SIGHT - .0045, SIGHT + .0045, kit.pick(12, 3, 2), .0012 if near else .004))
    if not near:
        if kit.crowd:
            g = np.array([[HELM.at(a, y, .006) for a in (-.06, .06)] for y in (-.11, .075)])
            parts.append(face_out(sheet(place(kit, g), 2, 2, many(kit, 4), 'steel_dark'), np.tile(turn(kit, [[1.0, 0, 0]]), (4, 1))))
        return parts
    # the plates' edges: the upper lies over the lower at the sight, and both over the back ones at the sides; the bar before and the band along the sight, one cross
    def strip(points, n, wide, zone, up):
        q, w = HELM.at(*points, .0016), HELM.way(*points)
        return border(tube(place(kit, q), wide, many(kit, n), zone, 6, squash=.24, up=turn(kit, w)))
    y = np.linspace(-.136, .098, 24)
    parts.append(strip((0 * y, y), 24, .0105, 'steel', None))
    for o in (.0115, -.0115):
        a = np.linspace(-r_(74), r_(74), 41)
        parts.append(strip((a, 0 * a + SIGHT + o), 41, .0062, 'steel', None))
    for s in (1, -1):
        y = np.linspace(HEM(r_(84)) + .004, .104, 16)
        parts.append(strip((0 * y + s * r_(84), y), 16, .0042, 'steel', None))
    parts.append(strip((np.append(az, 0), np.full(cols + 1, CROWN - .010)), cols + 1, .0050, 'steel', None))
    parts.append(border(tube(place(kit, HELM.at(az, HEM(az), .0004)), .0024, many(kit, cols), 'steel', 6, True, up=turn(kit, HELM.way(az, HEM(az) + .004)))))
    rivet = lambda a, y, r, zone='steel': border(studs(place(kit, HELM.at(a, y, .0018 if zone == 'steel' else .0002)), turn(kit, HELM.way(a, y)), r, many(kit, len(a)), zone, 7, .5 if zone == 'steel' else .12))
    a = np.linspace(0, 2 * np.pi, 18, endpoint=False) + .17
    parts.append(rivet(a, 0 * a + CROWN - .010, .0032))
    y = np.linspace(-.10, .085, 7)
    for s in (1, -1):
        parts.append(rivet(0 * y + s * r_(84), y, .0030))
    parts.append(rivet(r_(np.array([-70., -50, -30, 30, 50, 70])), np.full(6, SIGHT + .0115), .0028))
    parts.append(rivet(0 * y[::2], y[::2] + .004, .0032))
    # the breaths, in rows below the sight
    for s in (1, -1):
        g = np.array([(s * r_(x), h) for h in (-.030, -.046, -.062, -.078, -.094) for x in (14, 23, 32, 41)])
        parts.append(rivet(g[:, 0], g[:, 1], .0032, 'black'))
    inner = whole.copy(whole.v - whole.normals()[0] * .0026)
    inner.f, inner.side = whole.f[:, ::-1], np.ones(len(whole.f), int)
    inner.zone[:] = 'steel_dark'
    c = np.repeat(np.arange(rows - 1), cols * 2)
    return parts + [inner.keep(c < 4)]


# ---- the surcoat's cross, in its own cloth, and the coat parted black and white

PATTEE = [(-.05, .06), (-.17, .50), (.17, .50), (.05, .06), (.50, .17), (.50, -.17), (.05, -.06), (.17, -.50), (-.17, -.50), (-.05, -.06), (-.50, -.17), (-.50, .17)]


def coats(kit):
    from shells import quilt, weigh
    S, whole = quilt(kit), Mesh.join(mail.surcoat(kit))
    on = lambda y, phi, o: (lambda g: (g[0], g[1], weigh(kit, g[0], np.asarray(phi, float))))(S.on(np.asarray(y, float), np.asarray(phi, float), mail.OVER + (.0118 if kit.near else .014) + o))
    sewn = []
    for at, y, high in ((0.0, 1.178, .160), (np.pi, 1.185, .160)):
        if not kit.far:
            sewn.append(marks.charge(kit, on, PATTEE, y, at + 1e-3, high, 'trim'))
    pale = whole.copy(whole.v)
    c = pale.v[pale.f].mean(1)
    pale.zone = np.where((c[:, 2] > 0) & np.isin(pale.zone.astype(str), ['cloth']), 'trim', pale.zone)
    return Mesh.join([whole] + sewn), pale


# ---- slashed cloth

def striped(m, rows, cols, zones, wide=1, until=None, below=None):
    """Bands of two colours down a sleeve or a leg; `until`: as far as that row, then one colour."""
    z = np.tile(np.array([zones[(c // wide) % 2] for c in range(cols)], dtype=object), (rows - 1, 1))
    if until is not None:
        z[until:] = below
    m.zone = m.zone.copy()
    m.zone[:2 * z.size] = np.repeat(z.ravel(), 2)
    return m


def build(kit):
    brother, pale = coats(kit)
    out = {'helmet.great': Mesh.join(helm(kit)), 'surcoat.brother': brother, 'surcoat.pale': pale}
    for side, t in ((1, 'l'), (-1, 'r')):
        out[t + 'Mail.long'] = Mesh.join(sleeve(kit, side, t, 'mail', .0060, None, False))
        m = hose.leg(kit, side, t, .0035)
        m.zone[:] = 'mail'
        m.uv = m.uv.copy()
        out[t + 'Mail.leg'] = m
        parts = sleeve(kit, side, t, puff=.030)
        cols = kit.pick(18, 8, 5)
        striped(parts[0], len(parts[0].v) // (cols + 1), cols, ('sleeve', 'sash'))
        out[t + 'Sleeve.slashed'] = Mesh.join(parts)
        cols = kit.pick(18, 7, 5)
        m = hose.leg(kit, side, t, bag=.016)
        rows = len(m.v) // (cols + 1)
        out[t + 'Hose.slashed'] = striped(m, rows, cols, ('sleeve', 'sash'), 1, kit.pick(12, 2, 1), 'trim')
    return out


pair = lambda *names: [t + n for n in names for t in 'lr']
OUTFITS = {
    'knightbrother': ['helmet.great', 'mail.cape', 'mail.coat', 'surcoat.brother', 'belt.over', 'quilt.yoke', 'quilt.collar', 'cloak'] + pair('Mail.long', 'Mail.leg', 'Shoe'),
    'brother': ['helmet.great', 'mail.cape', 'mail.coat', 'surcoat.brother', 'belt.over', 'quilt.yoke', 'quilt.collar'] + pair('Mail.long', 'Mail.leg', 'Shoe'),
    'landsknecht': ['breast', 'back', 'fauld', 'breast.straps', 'quilt.laces', 'quilt.skirt', 'belt.low', 'quilt.body', 'quilt.collar'] + pair('Sleeve.slashed', 'Hose.slashed', 'Shoe'),
    'conquistador': ['breast', 'back', 'fauld', 'breast.straps', 'quilt.laces', 'quilt.skirt', 'belt.low', 'quilt.body', 'quilt.collar'] + pair('Mail.sleeve', 'Sleeve.under', 'Hose', 'AnkleBoot'),
    'escaupil': ['jack', 'jack.laces', 'quilt.yoke', 'quilt.collar', 'belt'] + pair('Sleeve.quilt', 'Hose', 'AnkleBoot'),
    'maid': ['k00.covered', 'k00.covered.straps', 'mail.skirt', 'k00.mail', 'mail.collar', 'k00.sleeves'] + pair('Hand.k00', 'K00.spaudler', 'K00.arm', 'K00.leg', 'K00.sabaton'),
}
