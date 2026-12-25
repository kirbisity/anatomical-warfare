"""The man-at-arms of about 1400 to 1415, on the accepted bascinet knight's own body, mail, limbs and helmet (lifted by family.py as shipped): in place of his lone breastplate either the
new closed cuirass with its skirt of hoops (the white harness that the French writers saw above the long coats of steel), or the breast covered in red cloth over its plates (photograph 31).
Everything here stands on the bascinet kit's own outline (kit.trunk) and, below the waist, outside its mail skirt."""
import numpy as np
import skirt
from around import between, grid, mirrored, put
from core import B, Mesh, keyed, smooth, unit, weights
from plates import Plate, border, buckle, strap
from shapes import face_out, sheet, studs, tube
from fittings import shadow
from trunk import WAIST, around_, lay_on, shape

r_ = np.radians
_ = (-180, 180, 'all')
COVERS = {n: [('pelvis', .42, 1.02, *_), ('spine', 0, 1, *_), ('chest', 0, 1.0, *_)] for n in ('k00.breast', 'k00.covered')}

FRONT = [(.95, 92), (1.150, 92), (1.170, 85), (1.192, 74), (1.22, 61), (1.26, 50.5), (1.30, 45.5), (1.35, 44.5), (1.45, 45)]
BEHIND = [(.95, 90), (1.150, 90), (1.180, 80), (1.22, 66), (1.28, 55), (1.36, 49), (1.45, 47)]
OVER_BACK = .0062                 # the back plate over the mail shirt


def one(kit, i, n):
    W = np.zeros((n, kit.bones))
    W[:, i] = 1
    return W


# ---- the closed cuirass

def breast(kit):
    """Globose, deepest at the lower ribs, a turned neck and a stop-rib; plain steel."""
    near, bone = kit.near, B['chest']
    u = mirrored(kit.pick([0, .10, .21, .33, .45, .57, .68, .78, .87, .94, 1.0], [0, .5, 1], [0, 1]))
    a = np.abs(u)
    top = 1.352 + .050 * np.clip(a / .80, 0, 1) ** 2.2
    phi, s = grid(kit, u, between(0 * u + WAIST - .004, top, kit.pick(16, 5, 4)), lambda y: r_(keyed(FRONT, y, True)), 0.0)
    # (a soft ridge that is hardly one: the first sign of the later form)
    P = put(kit, phi, s, .0035 * np.clip(1 - np.abs(phi) / .30, 0, 1) ** 1.5 + kit.pick(.0002, .0035, .004), bone, rims={'left': ('roll', .0034), 'right': ('roll', .0034), 'top': ('roll', .0044), 'foot': ('roll', .0024)})
    parts = P.parts
    if near:
        q = np.linspace(-1, 1, 21)
        p, n = lay_on(kit, 1.290 + .060 * np.abs(q) ** 1.1, r_(28) * q, .0016)
        parts.append(border(tube(p, np.full(21, .0032), one(kit, bone, 21), 'steel', 4, up=n)))
        p, n = lay_on(kit, np.array([1.372, 1.372, 1.10, 1.10, 1.14, 1.14]), r_(np.array([38, -38, 84, -84, 84, -84])), .0006)
        parts.append(border(studs(p, n, .0036, one(kit, bone, 6), 'gilt', 6)))
    return parts


def back(kit):
    near, bone = kit.near, B['chest']
    u = mirrored(kit.pick([0, .12, .24, .36, .5, .64, .78, .90, 1.0], [0, .5, 1], [0, 1]))
    a = np.abs(u)
    top = 1.388 - .006 * np.exp(-(a / .3) ** 2)
    phi, s = grid(kit, u, between(0 * u + WAIST - .004, top, kit.pick(14, 5, 4)), lambda y: r_(keyed(BEHIND, y, True)), np.pi)
    # (hollowed a little down the spine, as a back plate must be to sit)
    P = put(kit, phi, s, OVER_BACK + kit.pick(0, .004, .006) - .0030 * np.exp(-(a / .16) ** 2)[None] * near, bone, rims={'left': ('roll', .0026), 'right': ('roll', .0026), 'top': ('roll', .0034), 'foot': ('roll', .0020)})
    parts = P.parts
    if near:                          # two straps a side draw it to the breast, one over each shoulder
        for sd in (1, -1):
            for y in (1.105, 1.145):
                f = r_(np.linspace(80, 106, 5)) * sd
                p, n = lay_on(kit, np.full(5, y), f, np.array([.0040, .0055, .0075, .0095, .0095]))
                parts.append(strap(p, n, .014, one(kit, bone, 5), thick=.0026))
                parts += buckle(p[1] + n[1] * .0014, p[2] - p[0], n[1], .019, one(kit, bone, 1)[0])
            f = r_(np.array([41, 58, 80, 102, 122, 136])) * sd
            p, n = lay_on(kit, np.array([1.374, 1.402, 1.415, 1.410, 1.388, 1.362]), f, np.array([.0042, .0050, .0055, .0070, .0095, .0092]))
            parts.append(strap(p, n, .020, one(kit, bone, 6), thick=.0030))
            parts += buckle(p[1] + n[1] * .0016, p[2] - p[0], n[1], .024, one(kit, bone, 1)[0])
    return parts


# (upper edge, lower edge, how far out over the mail)
HOOPS = [(1.082, 1.034, .0060), (1.044, .996, .0092), (1.006, .958, .0124), (.968, .920, .0156), (.930, .878, .0188)]
HOOPS_CROWD = [(1.082, 1.000, .0110), (1.010, .878, .0200)]
HOOPS_FAR = [(1.082, .878, .0240)]


def beside(phi, share=.55):
    """Flatter at the hips, where the arms hang."""
    return 1 - share * np.exp(-((np.abs(np.abs(np.asarray(phi, float)) - r_(92)) / r_(24)) ** 2))


def fauld(kit):
    """Five hoops from the waist to the fork, each lying over the foot of the one above, a rivet at each end and one in the middle. Each hangs on the mail skirt's own hinges at its height, as the real
    ones slide on their leathers: a raised thigh pushes the mail and the hoops before it together, and they cannot cross."""
    from plates import Held
    parts = []
    hoops = kit.pick(HOOPS, HOOPS_CROWD, HOOPS_FAR)
    for i, (y1, y0, over) in enumerate(hoops):
        last = i == len(hoops) - 1
        for f in (0.0, np.pi):
            fore = f == 0
            u = mirrored(np.linspace(0, 1, kit.pick(11, 4, 3)))
            a = np.abs(u)
            dn = y0 + (.016 * np.clip(1 - (a / .20) ** 2, 0, 1) if last and fore and not kit.far else 0 * a)
            lies = kit.near and not last           # (the next one's upper edge lies over its foot: a line of shadow along it)
            hid = 1 if last else (y1 - hoops[i + 1][0]) / (y1 - y0)
            v = (np.array([0, hid - .055, hid + .03, 1]) if lies else np.linspace(0, 1, kit.pick(3, 2, 2)))[:, None]
            y = y1 + (dn - y1) * v
            phi = f + u * r_(93 if fore else 90) + 0 * y
            lap = (.0018 if fore else -.0012) * smooth(.86, .97, a)
            p, n = around_(kit, y, phi, over * beside((phi + np.pi) % (2 * np.pi) - np.pi) + lap + .0010 * v ** 2)
            q = p.reshape(-1, 3).copy()
            q[:, 1] = (y1 + y0) / 2 * kit.k
            W = skirt.weigh(kit, q, ((phi + np.pi) % (2 * np.pi) - np.pi).ravel())
            H = Held(p, n)
            P = Plate(kit, H.point, *H.grid(), H.out, np.pad(W, ((0, 0), (0, kit.bones - W.shape[1]))), step=(.35, .35), thick=.0016, inner=last, rims={**({'foot': ('roll', .0030)} if last else {}), **({'top': ('roll', .0018)} if i else {})}, bare=('left', 'right', 'top', 'foot'))
            if lies:
                shadow(P, 1)
            if kit.near:
                at = np.array([(1.1, c) for c in (1.2, 10, 18.8)])
                j = np.round(at[:, 1]).astype(int)
                parts.append(border(studs((P.p[0, j] * .55 + P.p[1, j] * .45) + P.n[1, j] * .0004, P.n[-1, j], .0034, P.W.reshape(P.rows, P.cols, -1)[-1, j], 'gilt', 5)))
            parts += P.parts
    return parts


# ---- the covered breast

FOOT = .872
CLOSE = r_(4)                     # its front edge, a hand's breadth of nothing: the right half laps the left


def cover_out(kit, y, phi):
    """Velvet over plates: smooth, a little drawn in by the belt, the skirt of it standing out over the hips."""
    base = .0055 + kit.pick(0, .003, .004)
    return base + .0075 * smooth(1.045, .955, y) * beside(phi, .75) - .0040 * np.exp(-((y - 1.052) / .016) ** 2) * kit.near + (.0014 * np.sin(y * 70 + 2 * np.sin(2 * phi)) if kit.near else 0)


def covered(kit):
    """Red cloth nailed over a breast in two halves and, below the waist, over narrow hoops; strapped down the front; open behind but for its straps, as such breasts were."""
    near, k = kit.near, kit.k
    ring = skirt.ring(kit)
    cols = kit.pick(49, 13, 7)
    # round to behind the side line above, all the way round below the belt
    parts = []
    u = np.linspace(-1, 1, cols)
    top = 1.352 + .046 * np.clip(np.abs(u) / .80, 0, 1) ** 2.2
    ys = np.array(between(0 * u + 1.050, top, kit.pick(18, 5, 4)))
    phi, s = grid(kit, u, list(ys), lambda y: r_(keyed(FRONT, y, True)), 0.0)
    T = shape(kit)
    q = T.point(s, phi, cover_out(kit, ys, phi) * k)
    n = T.normal(s, phi)
    m = face_out(sheet(q.reshape(-1, 3), len(ys), cols, one(kit, B['chest'], q.size // 3), 'cloth'), n.reshape(-1, 3))
    parts.append(m)
    # the skirt: closed all round, on the mail skirt's own hinges
    cs = kit.pick(57, 13, 7)
    f = np.linspace(-np.pi, np.pi, cs)
    y = np.array(kit.pick(np.concatenate([[1.066, 1.052, 1.040, 1.025, 1.005], np.linspace(.980, FOOT, 7)]), [1.066, 1.025, .95, FOOT], [1.066, .96, FOOT]))
    Y = np.repeat(y[:, None], cs, 1)
    p, w = around_(kit, Y, f[None] + 0 * Y, cover_out(kit, Y, f[None]) + .0005)
    W = skirt.weigh(kit, p.reshape(-1, 3), np.tile(f, len(y)))
    g = face_out(sheet(p.reshape(-1, 3), len(y), cs, W, 'cloth', sway=(.12 * smooth(1.0, FOOT, Y)).ravel()), w.reshape(-1, 3))
    parts.append(g)
    if not near:
        return parts
    back_ = g.copy(g.v - w.reshape(-1, 3) * .004)
    back_.f, back_.side, back_.zone = g.f[:, ::-1], np.ones(len(g.f), int), np.array(['cloth_dark'] * len(g.f), dtype=object)
    row = np.repeat(np.arange(len(y) - 1), (cs - 1) * 2)
    parts.append(back_.keep(row >= len(y) - 4))
    # bound edges
    edge = lambda P_, N_, W_: border(tube(P_ + N_ * .0008, .0026, W_, 'cloth', 4, up=N_))
    c1 = one(kit, B['chest'], len(ys))
    for j in (0, -1):
        parts.append(edge(q[:, j], n[:, j], c1))
    parts.append(edge(q[-1], n[-1], one(kit, B['chest'], cols)))
    parts.append(edge(p[-1], w[-1], W[-cs:]))
    # the front's opening: the right half's edge a cord's height over the left
    on = lambda yy, ff, o: lay(kit, yy, ff, o)
    yy = np.linspace(1.074, 1.342, 16)
    a, b, c = on(yy, 0 * yy + CLOSE, .0010)
    parts.append(border(tube(a, .0024, c, 'cloth_dark', 3, up=b)))
    yy = np.linspace(FOOT + .003, 1.050, 12)
    a, b, c = on(yy, 0 * yy + CLOSE, .0010)
    parts.append(border(tube(a, .0024, c, 'cloth_dark', 3, up=b)))
    # the nails: a double row down the opening, one along each edge, four rows down the skirt's quarters
    rows = [(np.arange(1.082, 1.345, .0165), CLOSE + d) for d in (-r_(6), r_(6))] + [(np.arange(FOOT + .016, 1.040, .0165), CLOSE + d) for d in (-r_(6), r_(6))]
    rows += [(np.arange(FOOT + .016, 1.030, .0165), f0) for f0 in r_(np.array([48, 60, -48, -60, 120, -120]))]
    Yn, Fn = (np.concatenate([np.broadcast_to(r[i], np.shape(r[0])) for r in rows]) for i in (0, 1))
    hem = np.arange(-np.pi + .05, np.pi, .115)
    Yn, Fn = np.concatenate([Yn, np.full(len(hem), FOOT + .008)]), np.concatenate([Fn, hem])
    e = np.linspace(1.10, 1.345, 15)
    for s_ in (1, -1):
        Yn, Fn = np.concatenate([Yn, e]), np.concatenate([Fn, s_ * (r_(keyed(FRONT, e, True)) - .055)])
    a, b, c = on(Yn, Fn, .0004)
    parts.append(border(studs(a, b, .0030, c, 'gilt', 4)))
    return parts


def lay(kit, y, phi, out):
    """Places on the cover, the way out there, and what they ride."""
    y, phi = np.broadcast_arrays(np.asarray(y, float), np.asarray(phi, float))
    up = y > 1.055
    p, n = np.empty(y.shape + (3,)), np.empty(y.shape + (3,))
    if up.any():
        p[up], n[up] = lay_on(kit, y[up], phi[up], cover_out(kit, y[up], phi[up]) + out)
    if (~up).any():
        p[~up], n[~up] = around_(kit, y[~up], phi[~up], cover_out(kit, y[~up], phi[~up]) + .0005 + out)
    W = skirt.weigh(kit, p, phi)
    W[up] = one(kit, B['chest'], 1)[0] if W.shape[1] == kit.bones else np.pad(one(kit, B['chest'], 1)[0], (0, W.shape[1] - kit.bones))
    return p, n, W


def cover_straps(kit):
    """Red leather straps across the front, two crossed behind, and the belt of plaques."""
    if kit.far:
        return []
    parts = []
    if kit.near:
        for y in (1.250, 1.160, 1.020, .915):
            f = CLOSE + r_(np.linspace(-13, 13, 6))
            p, n, W = lay(kit, np.full(6, y), f, .0024)
            parts.append(strap(p, n, .015, W, zone='sash', thick=.0028))
            parts += buckle(p[3] + n[3] * .0016, p[4] - p[2], n[3], .020, W[3])
            parts.append(border(studs(p[[0]] + n[[0]] * .0014, n[[0]], .0040, W[:1], 'gilt', 7, .45)))
        for sd in (1, -1):
            f = r_(np.array([42, 60, 82, 105, 128, 148, 166, 182, 199, 217, 236, 256, 268.0])) * sd
            y = np.array([1.374, 1.405, 1.418, 1.414, 1.392, 1.358, 1.317, 1.272, 1.226, 1.180, 1.138, 1.104, 1.092])
            lift = np.interp(np.degrees(np.abs(f)), [42, 62, 150, 182, 210, 268], [.0095, .0060, .0050, .0052 + .0030 * (sd > 0), .0050, .0085])
            p, n = lay_on(kit, y, f, lift)
            parts.append(strap(p, n, .021, one(kit, B['chest'], 13), zone='sash', thick=.0030))
    # the belt
    cols = kit.pick(41, 10, 0)
    f = np.linspace(-np.pi, np.pi, cols)
    c = one(kit, kit.mix('pelvis', 'chest', .5), cols)
    G, N = [], []
    for d, o in ((.0125, .0010), (.0100, .0046), (-.0100, .0046), (-.0125, .0010)):
        p, n = around_(kit, np.full(cols, 1.052 + d), f, cover_out(kit, np.full(cols, 1.052), f) + o + .0010)
        G.append(p), N.append(n)
    parts.append(face_out(sheet(np.array(G).reshape(-1, 3), 4, cols, np.tile(c, (4, 1)), 'leather'), np.array(N).reshape(-1, 3)))
    if kit.near:
        g = np.arange(-np.pi + .10, np.pi, .215)
        g = g[np.abs(g - .15) > .24]
        p, n = around_(kit, np.full(len(g), 1.052), g, cover_out(kit, np.full(len(g), 1.052), g) + .0058)
        parts.append(border(studs(p, n, .0100, one(kit, kit.mix('pelvis', 'chest', .5), len(g)), 'gilt', 4, .22)))
        p, n = around_(kit, np.full(3, 1.052), np.array([.05, .15, .25]), cover_out(kit, np.full(3, 1.052), np.array([.05, .15, .25])) + .0064)
        parts += buckle(p[1], p[2] - p[0], n[1], .034, c[0])
    return parts


def plume(kit):
    """The 1480 knight's feathers, in a socket behind the bascinet's point."""
    from k80.sallet import plume as feathers
    return feathers(kit, np.array([-.057, 1.8505, 0]) * kit.k, unit([-.35, .94, 0]), 'helmet.k00.plume')


def build(kit):
    out = {'helmet.k00.plume': plume(kit), 'k00.breast': breast(kit), 'k00.back': back(kit), 'k00.fauld': fauld(kit), 'k00.covered': covered(kit), 'k00.covered.straps': cover_straps(kit)}
    return {n: Mesh.join(p) for n, p in out.items() if p}


# what is taken point for point from the bascinet knight's shipped file: {his part: the name here}
LIFTED = {'helmet.bowl': 'helmet.k00.bowl', 'helmet.visor': 'helmet.k00.visor', 'helmet.aventail': 'helmet.k00.aventail', 'mail': 'k00.mail', 'sleeves': 'k00.sleeves'}
for t in 'lr':
    LIFTED.update({t + 'Hand': t + 'Hand.k00', t + 'Shoulder': t + 'K00.spaudler', t + 'Arm': t + 'K00.arm', t + 'Leg': t + 'K00.leg', t + 'Boot': t + 'K00.sabaton'})
    out = 1 if t == 'l' else -1
    arc = lambda a, b: (a, b, 'all') if out > 0 else (-b, -a, 'all')
    COVERS[t + 'K00.arm'] = [(t + 'Clavicle', -.1, 1.1, *_), (t + 'UpperArm', -.3, 1.05, *_), (t + 'Forearm', -.05, 1.1, *_)]
    COVERS[t + 'K00.leg'] = [(t + 'Thigh', .40, 1.1, *_), (t + 'Shin', -.1, 1.1, *_), (t + 'Thigh', -.30, .45, *arc(25, 150)), ('pelvis', -1.3, .43, *arc(40, 150))]
    COVERS[t + 'K00.sabaton'] = [(t + 'Foot', -.5, 1.6, *_)]
COVERS['helmet.k00.aventail'] = [('neck', -.4, 1.1, *_)]
LIMBS = ['helmet.k00.bowl', 'helmet.k00.visor', 'helmet.k00.aventail', 'lHand.k00', 'rHand.k00', 'lK00.spaudler', 'rK00.spaudler', 'lK00.arm', 'rK00.arm', 'lK00.leg', 'rK00.leg', 'lK00.sabaton', 'rK00.sabaton', 'mail.skirt', 'k00.mail', 'mail.collar', 'k00.sleeves']
OUTFITS = {'white1415': ['helmet.k00.plume', 'k00.breast', 'k00.back', 'k00.fauld'] + LIMBS, 'covered1415': ['helmet.k00.plume', 'k00.covered', 'k00.covered.straps'] + LIMBS}
# (for 1351 and 1381: the same without the pointed visor, his face open in the mail)
OUTFITS['covered1351'] = [p for p in OUTFITS['covered1415'] if p not in ('helmet.k00.visor', 'helmet.k00.plume')]
