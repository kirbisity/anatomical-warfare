"""What a soldier has round his middle: a linen sash twisted and knotted before, a narrow leather belt over it, and what hangs from them (near only): a gourd, a
wooden tally, a linen bag; the musketeer's two leather pouches. Each hung thing rides the skirt's panel behind it."""
import numpy as np
import jacket
import skirt
from belt import around, band
from core import Mesh, smooth, unit, weights
from shapes import ball, face_out, sheet, studs, tube

Y = 1.012


def rope(kit, y, out, r, turns):
    """Two strands of it twisted round each other."""
    phi = np.linspace(-np.pi, np.pi, 72, endpoint=False)
    parts = []
    # (flat and smooth behind, twisted before)
    twist = smooth(2.3, .9, np.abs(phi))
    for s in (0, np.pi):
        a = turns * phi + s
        dy, do = np.sin(a) * r * .8 * (1 - .15 * (1 - twist)), np.cos(a) * r * .55 * twist
        p, n = around(kit, y + dy + .006 * np.cos(phi) * kit.k, phi, out + do)
        parts.append(tube(p, r * (1.02 - .12 * twist), kit.trunk.weigh(p, kit.bones), 'patch', 6, True, squash=.55 + .25 * float(twist.mean()), up=n))
    return parts


def hung(kit, phi, y, out):
    """Where something hangs by the coat's hem, and the one bone-share it goes with."""
    p, n = skirt.ring(kit, np.array([y * kit.k]), np.array([phi]), out)
    return p[0], n[0], jacket.weigh(kit, p, np.array([phi]))


def lathe(p, down, prof, sides, w, zone):
    """Turned things: prof [(along `down`, radius)]."""
    a = unit(np.cross(down, [.2, .1, 1.0]))
    b = np.cross(down, a)
    th = np.arange(sides) * 2 * np.pi / sides
    ring = np.cos(th)[:, None] * a + np.sin(th)[:, None] * b
    G = np.array([p + down * h + ring * r for h, r in prof])
    d = np.gradient(np.array(prof, float), axis=0)
    N = np.array([ring * e[0] - down * e[1] for e in d])
    return face_out(sheet(G, len(prof), sides, np.repeat(w, len(prof) * sides, 0), zone, wrap=True), N.reshape(-1, 3))


def gourd(kit):
    p, n, w = hung(kit, 1.36, .850, .066)
    k, d = kit.k, np.array([0, -1.0, 0])
    q = lambda *x: [(h * k, max(r, .0005) * k) for h, r in x]
    parts = [lathe(p, d, q((-.012, .0005), (-.012, .008), (.004, .0085), (.010, .011), (.022, .022), (.036, .026), (.050, .021), (.060, .0165), (.070, .021), (.085, .034), (.104, .0395), (.123, .034), (.138, .018), (.143, .0005)), 14, w, 'gourd'),
             lathe(p, d, q((-.028, .0005), (-.028, .0065), (-.010, .0075), (-.009, .0005)), 8, w, 'black')]
    waist = np.array([p + d * .060 * k + (np.cos(a) * n + np.sin(a) * np.cross(d, n)) * .0175 * k for a in np.linspace(0, 2 * np.pi, 10, endpoint=False)])
    parts.append(tube(waist, .0022, np.repeat(w, 10, 0), 'wood', 4, True))
    top, _, w0 = hung(kit, 1.33, .985, .034)
    parts.append(tube(np.array([top, (top + p) / 2 + n * .006, p + d * .055 * k + n * .016]), .0020, np.concatenate([w0, (w0 + w) / 2, w]), 'wood', 4))
    # a dark tassel from its waist
    t0 = p + d * .060 * k + n * .017 + np.array([.012, 0, 0])
    parts.append(tube(np.array([t0, t0 + d * .05 + n * .024, t0 + d * .10 + n * .025, t0 + d * .155 + n * .022]), np.array([.0016, .0060, .0075, .0088]), np.repeat(w, 4, 0), 'wood', 6))
    return Mesh.join(parts).named('gear.gourd')


def tally(kit):
    p, n, w = hung(kit, -.80, .955, .034)
    e, n1, w1 = hung(kit, -.80, .852, .036)
    d = unit(e - p)
    si = unit(np.cross(d, n))
    k = kit.k
    out = [(-.021, .0), (.021, .0), (.021, .100), (-.021, .100)]
    G = np.array([[p + si * x * k + d * y * k + n * h for x, y in out] for h in (.0, .007)])
    v = np.concatenate([G.reshape(-1, 3)])
    f = np.array([[4, 5, 6], [4, 6, 7]] + [q for i in range(4) for q in ([i, (i + 1) % 4, 4 + i], [(i + 1) % 4, 4 + (i + 1) % 4, 4 + i])])
    c = v.mean(0)
    m = face_out(Mesh(v, f, np.repeat(w1, 8, 0), 'wood'), v - c)
    top, _, w0 = hung(kit, -.78, 1.0, .036)
    parts = [m, tube(np.array([top, p + n * .004]), .0018, np.concatenate([w0, w1]), 'black', 4)]
    for y in np.linspace(.022, .086, 6):
        for x in (-.010, .004):
            a, b = p + si * x * k + d * y * k + n * .0075, p + si * (x + .008) * k + d * (y + .002) * k + n * .0075
            parts.append(tube(np.array([a, b]), .0011, np.repeat(w1, 2, 0), 'black', 3))
    return Mesh.join(parts).named('gear.tally')


def bag(kit):
    """A linen bag with its mouth drawn in, behind his right hip."""
    p, n, w = hung(kit, -2.35, .965, .040)
    k, d = kit.k, np.array([0, -1.0, 0])
    q = [(-.018, .016), (-.004, .009), (.004, .009), (.020, .020), (.050, .030), (.085, .034), (.112, .032), (.124, .020), (.127, .0005)]
    m = lathe(p, d, [(h * k, r * k) for h, r in q], 12, w, 'patch')
    c = (m.v - p) @ n                      # (flat against him)
    m.v = m.v - n * (c * .42)[:, None] + n * .010 + np.outer(np.sin(np.arctan2((m.v - p) @ np.cross(d, n), c) * 3 + 1), n) * .002
    neck = np.array([p + n * .010 + (np.cos(a) * n * .6 + np.sin(a) * np.cross(d, n)) * .0105 * k for a in np.linspace(0, 2 * np.pi, 8, endpoint=False)])
    top, _, w0 = hung(kit, -2.33, 1.0, .036)
    return Mesh.join([m, tube(neck, .0018, np.repeat(w, 8, 0), 'wood', 4, True), tube(np.array([top, p + n * .012]), .0018, np.concatenate([w0, w]), 'wood', 4)]).named('gear.bag')


def pouches(kit):
    """The musketeer's: a round-bottomed leather pouch at each hip for ball and match."""
    parts = []
    k, d = kit.k, np.array([0, -1.0, 0])
    for phi, s in ((1.02, 1.0), (-1.10, 1.08)):
        p, n, w = hung(kit, phi, .955, .044)
        si = np.cross(d, n)
        t = np.linspace(0, 1, 7)
        half = np.array([.026, .034, .041, .045, .043, .033, .004]) * s * k
        fat = np.array([.004, .012, .018, .021, .020, .014, .003]) * s * k
        th = np.linspace(-np.pi / 2, np.pi / 2, 7)
        G = np.array([[p + d * (.118 * s * k * v) + si * np.sin(a) * h + n * np.cos(a) * f for a in th] for v, h, f in zip(t, half, fat)])
        N = np.array([[si * np.sin(a) * .5 + n * np.cos(a) for a in th] for _ in t])
        parts.append(face_out(sheet(G, 7, 7, np.repeat(w, 49, 0), 'leather'), N.reshape(-1, 3)))
        # its flap, a finger's breadth proud, and its cord
        F = np.array([[p + d * (-.004 + .066 * s * k * v) + si * np.sin(a) * h * 1.05 + n * (np.cos(a) * f + .0045) for a in th] for v, h, f in zip((0, .5, 1), np.interp([0, .25, .5], t, half), np.interp([0, .25, .5], t, fat))])
        parts.append(face_out(sheet(F, 3, 7, np.repeat(w, 21, 0), 'wood'), np.array([N[0]] * 3).reshape(-1, 3)))
        parts.append(ball(F[-1, 3], .0045, w[0], 'gilt', 6, 3))
        top, _, w0 = hung(kit, phi, 1.0, .038)
        parts.append(tube(np.array([top + si * .012, p + si * .014 + n * .004]), .0028, np.concatenate([w0, w]), 'leather', 4))
    return Mesh.join(parts).named('gear.pouch')


def girdle(kit):
    """The sash, and its knot with the frayed ends."""
    k = kit.k
    y = Y * k
    if not kit.near:
        return band(kit, y, kit.pick(0, .020, .024) * k, kit.pick(0, .0150, .0170), 'patch', kit.pick(0, 14, 8))
    parts = [band(kit, y, .024 * k, .0105, 'patch', 44)] + rope(kit, y - .002 * k, .0165, .0125 * k, 7)
    p, n = (x[0] for x in around(kit, np.full(1, y - .004 * k), np.array([.36]), .030))
    w = kit.trunk.weigh(p[None], kit.bones)
    parts += [ball(p, .018 * k, w[0], 'patch', 9, 6, (.8, .85, 1.15)), ball(p + [.004, .008, .012], .011 * k, w[0], 'patch', 7, 4)]
    for phi, long, tw in ((.44, .072, .06), (.28, .058, -.05)):
        t = np.linspace(0, 1, 5)
        a = phi + tw * t
        yy = y - .010 * k - long * k * t
        q, m = skirt.ring(kit, yy, a, .0145 + jacket.HEM_OUT + .0085 * (1 - t) ** 2)
        parts.append(tube(q, np.array([.008, .0085, .0095, .0125, .0145]) * k, jacket.weigh(kit, q, a), 'patch', 6, squash=.40, up=m, sway=t * .5))
    return Mesh.join(parts)


def strap(kit):
    """The narrow leather belt slung over it, its buckle off the middle."""
    k = kit.k
    y = Y * k
    if kit.far:
        return None
    if kit.crowd:
        return band(kit, y + .010 * k, .008 * k, .0185, 'leather', 14)
    slung = lambda a: -.016 * k * np.exp(-((a - 1.2 + np.pi) % (2 * np.pi) - np.pi) ** 2 / .5)
    parts = [band(kit, y + .015 * k, .0095 * k, .0290, 'leather', 48, drop=slung)]
    p, n = (x[0] for x in around(kit, np.full(1, y + .017 * k), np.array([.16]), .031))
    w = kit.trunk.weigh(p[None], kit.bones)
    si = np.array([-n[2], 0, n[0]])
    c = [p + si * .012 * k * x + np.array([0, .013 * k * v, 0]) for x, v in ((-1, -1), (-1, 1), (1, 1), (1, -1))]
    parts.append(tube(np.array(c), .0026, np.repeat(w, 4, 0), 'gilt', 5, True, up=np.tile(n, (4, 1))))
    return Mesh.join(parts)


def waistband(kit):
    """What the split skirts hang from: a broad band of their own, laced to it and tied before at his left, over the coat's lower edge."""
    k = kit.k
    y = 1.002 * k
    if not kit.near:
        return band(kit, y, .024 * k, kit.pick(0, .0200, .0200), 'trim', kit.pick(0, 14, 8))
    cols = 60
    phi = np.arange(cols) * 2 * np.pi / cols
    parts = [band(kit, y, .0235 * k, .0215, 'trim', cols, thick=.006)]
    for d in (.0165, -.0165):               # stitched along both edges
        p, n = around(kit, y + d * k + .004 * k * np.cos(phi), phi, .0222)
        parts.append(tube(p, .0014, kit.trunk.weigh(p, kit.bones), 'cloth_dark', 3, True, up=n))
    # the ties: a flat bow and two long ends, down over the front panel
    at = .52
    p, n = (x[0] for x in around(kit, np.full(1, y), np.array([at]), .026))
    w = kit.trunk.weigh(p[None], kit.bones)
    si = np.array([-n[2], 0, n[0]])
    parts.append(ball(p + n * .003, .011 * k, w[0], 'sash', 8, 5, (.8, 1.1, .9)))
    for s in (1, -1):
        loop = np.array([p, p + si * s * .022 * k + [0, .010, 0] + n * .006, p + si * s * .045 * k + [0, .002, 0] + n * .004, p + si * s * .040 * k + [0, -.012, 0] + n * .002, p + si * s * .012 * k + [0, -.004, 0]])
        parts.append(tube(loop, .0065 * k, np.repeat(w, 5, 0), 'sash', 5, squash=.32, up=np.tile(n, (5, 1))))
    for tw, long in ((.05, .200), (-.07, .165)):
        t = np.linspace(0, 1, 7)
        a = at + tw * t
        yy = y - .008 * k - long * k * t
        q, m = skirt.ring(kit, yy, a, .033 + .004 * np.sin(5 * t + tw * 40))
        parts.append(tube(q, .0085 * k, jacket.weigh(kit, q, a), 'sash', 5, squash=.28, up=m, sway=t * .7))
    return Mesh.join(parts)
