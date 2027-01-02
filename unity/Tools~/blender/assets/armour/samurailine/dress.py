"""What an ashigaru wears under his iron and on his limbs: the crossed collar of his coat and its cloth in the armholes; sleeves with a few thin splints sewn on (kote); trousers gathered below the knee;
gaiters with a few splints (suneate); straw sandals on bare feet or dark socks; a plain sash. Sleeves, trousers and gaiters are cut as the accepted samurai's, narrower and with less iron on them."""
import numpy as np
import hakama
import kote
import sleeves
import suneate
import waraji
from around import s_at, turned, wrap
from core import B, Mesh, apply, keyed, nearest_on, smooth, unit, weights
from drape import four
from kusazuri import round_at
from plates import border, rope
from shapes import ball, face_out, sheet, tube
from shapes_of import trunk

r_ = np.radians
ROUND = (-180, 180, 'all')
# the sleeve's half thickness down the upper arm and the forearm (m): full at the shoulder, a third less above the elbow, close under the splints and over the hand's own wrist
UPPER = [(-.06, .042), (-.02, .049), (.02, .0550), (.06, .0560), (.10, .0530), (.16, .0465), (.22, .0405), (.28, .0385), (.33, .0400)]
FORE = [(-.04, .0400), (0, .0420), (.04, .0440), (.08, .0430), (.13, .0405), (.18, .0375), (.22, .0368), (.27, .0368)]
# how far the trousers stand off the leg before and behind, by the way down from the hip (../samurai/hakama.py): narrower than a samurai's
FULL = [(-.12, .000, .000), (.0, .004, .004), (.12, .005, .009), (.20, .006, .013), (.28, .009, .024), (.34, .013, .030), (.40, .018, .032), (.427, .020, .031), (.455, .024, .034), (.480, .025, .035), (.500, .018, .024), (.516, .007, .008), (.529, .003, .004)]
COVERS = {'robe': [('chest', .5, 1.02, 34, 180, 'all'), ('chest', .5, 1.02, -180, -34, 'all'), ('lClavicle', .34, 1.1, *ROUND), ('rClavicle', .34, 1.1, *ROUND)], 'trousers.plain': [(t + b, x, y, *ROUND) for t in 'lr' for b, x, y in (('Thigh', -.4, 1.1), ('Shin', -.1, .3))] + [('pelvis', -1.2, .70, *ROUND)]}
for t in 'lr':
    COVERS[t + 'Arm.plain'] = [(t + 'UpperArm', -.3, 1.05, *ROUND), (t + 'Forearm', -.05, .70, *ROUND)]
    COVERS[t + 'Sleeve.cloth'] = COVERS[t + 'Arm.plain']
    COVERS[t + 'Gaiter'] = [(t + 'Shin', .2, 1.1, *ROUND)]
    COVERS[t + 'Sandal'] = [(t + 'Foot', -.5, 1.6, *ROUND), (t + 'Shin', .9, 1.1, *ROUND)]


def build(kit):
    trunk(kit)
    out = {'robe': Mesh.join(collar(kit)), 'trousers.plain': Mesh.join([hakama.leg(kit, side, t, FULL, .034) for side, t in ((1, 'l'), (-1, 'r'))]), 'sash.plain': Mesh.join(sash(kit))}
    for side, t in ((1, 'l'), (-1, 'r')):
        out[t + 'Arm.plain'] = Mesh.join([sleeves.sleeve(kit, side, t, (UPPER, FORE))] + kote.one(kit, side, t, upper=(), fore=(12, 47, 82, 117, 152), sewn=False, wide=8.0, lace='sash', cup=False, lines=(UPPER, FORE))[1:])
        # (and one of cloth alone: a great armour has iron on the bow arm only)
        out[t + 'Sleeve.cloth'] = Mesh.join([sleeves.sleeve(kit, side, t, (UPPER, FORE))] + (wrist(kit, side, t) if kit.near else []))
        out[t + 'Gaiter'] = Mesh.join(suneate.one(kit, side, t, splints=(-36, 0, 36, 72), sewn=False, wide=7.5, heads='lacquer'))
        out[t + 'Sandal'] = Mesh.join(waraji.straw(kit, side, t) + ([waraji.foot(kit, side, t, True)] if kit.far else []))
        if not kit.far:
            out[t + 'Sock'], out[t + 'Bare'] = waraji.foot(kit, side, t, False), waraji.foot(kit, side, t, True)
    return out


def wrist(kit, side, t):
    """The cord a sleeve of cloth alone is tied with."""
    F = kote.arm(kit, t, UPPER, FORE)[1]
    p = F.point(np.full(16, .217 * kit.k), turned(r_(np.linspace(0, 360, 16)), side), .0045 * kit.k)
    W = np.zeros((16, kit.bones))
    W[:, B[t + 'Forearm']] = 1
    return [border(rope(p, unit(F.outward(p)), .0036, W, 'sash', pitch=.013))]


def edge(phi):
    """The collar's own edge (neck's frame): high behind, over the shoulders' roots beside the neck, and open before, where the two sides cross under the do."""
    a = np.degrees(np.abs(wrap(phi)))
    y = keyed([(0, -.052), (14, -.022), (30, .012), (55, .040), (85, .058), (130, .074), (180, .078)], a, True)
    r = keyed([(0, .098), (14, .092), (30, .083), (55, .074), (85, .072), (130, .073), (180, .076)], a, True)
    return y, r


def collar(kit):
    T, k, parts = kit.trunk, kit.k, []
    if not kit.far:
        parts.append(armholes(kit))
    M, skin = kit.body.bind[B['neck']], kit.body.region('skin', ['skin'])
    cols, rows = kit.pick(40, 10, 6), kit.pick(6, 3, 2)
    phi = np.linspace(0, 2 * np.pi, cols, endpoint=False)
    c = np.cos(phi)
    y, r = edge(phi)
    ring = apply(M, np.stack([r * c - .012, y, r * np.sin(phi)], 1) * k)
    foot = T.point(s_at(kit, np.where(c > 0, 1.300, 1.360) + .03 * np.abs(np.sin(phi)), phi), phi, -.004 * k)
    mid = T.point(s_at(kit, 1.385 + .024 * np.abs(np.sin(phi)) + .015 * np.clip(-c, 0, 1) - .045 * np.clip(c, 0, 1), phi), phi, -.005 * k)
    t = np.linspace(0, 1, rows)[:, None, None]
    g = foot * (1 - t) ** 2 + 2 * mid * t * (1 - t) + ring * t ** 2
    # (under the do and its straps it may lie in his skin, which is not drawn there: the do is not to be pushed out by it)
    low = 1 - smooth(1.365, 1.415, g[..., 1] / k)
    g, way = clear(kit, skin, g, .0058 - low * (.0133 - .0095 * smooth(r_(40), r_(24), np.abs(wrap(phi)))[None]))
    parts.append(face_out(sheet(g.reshape(-1, 3), rows, cols, as_skin(kit, skin, g), 'sleeve', wrap=True), way.reshape(-1, 3)))
    if kit.far:
        return parts
    # the two bands of it, the left side's over the right's
    n = kit.pick(26, 8, 0)
    for side, out in ((-1, .0030), (1, .0062)):
        a = side * r_(np.linspace(182, -13, n))
        y, r = edge(a)
        q = np.linspace(0, 1, n)
        y = y - .040 * smooth(.90, 1.0, q)
        rows_ = []
        for d, o in ((.004, .35), (.001, 1.0), (-.017, 1.0), (-.033, .8), (-.036, .1)):      # (across it: its edge, its breadth down over the coat)
            lie = keyed([(0, .15), (70, .95), (180, .25)], np.degrees(np.abs(wrap(a))), True)     # how far it leans out over the shoulder
            p = np.stack([(r - d * lie * 1.1) * np.cos(a) - .012, y + d * (1 - .55 * lie), (r - d * lie * 1.1) * np.sin(a)], 1)
            rows_.append(apply(M, p * k))
        b, way = clear(kit, skin, np.array(rows_), .0085)
        b = b + way * (out * np.array([.35, 1, 1, .8, .1]))[:, None, None] * k
        parts.append(face_out(sheet(b.reshape(-1, 3), 5, n, as_skin(kit, skin, b), 'sleeve'), way.reshape(-1, 3)))
    return parts


def clear(kit, skin, g, gap):
    """Nowhere inside his neck and shoulders: each place at least `gap` off the nearest skin, then eased along the sheet."""
    shape, p = g.shape, g.reshape(-1, 3).copy()
    vn = skin.normals()[0]
    for step in range(3):
        t, q, bary = nearest_on(skin.v, skin.f, p)
        n = unit((vn[skin.f[t]] * bary[..., None]).sum(1))
        p = p + n * np.clip(np.broadcast_to(gap, shape[:2]).ravel() * kit.k - np.einsum('ij,ij->i', p - q, n), 0, .05)[:, None]
        if step < 2:
            m = p.reshape(shape)
            m[1:-1] = m[1:-1] * .5 + (m[:-2] + m[2:]) * .25
            p = m.reshape(-1, 3)
    return p.reshape(shape), n.reshape(shape)


def as_skin(kit, skin, g):
    """The collar goes as the skin under it goes, or a turned neck comes through it; down on the breast it is the chest's, as the do is."""
    p = g.reshape(-1, 3)
    t, _, bary = nearest_on(skin.v, skin.f, p)
    W = np.zeros((len(p), kit.bones))
    W[:, :17] = (skin.W[skin.f[t]] * bary[..., None]).sum(1)[:, :17]
    up = smooth(1.365, 1.400, p[:, 1] / kit.k)[:, None]
    W *= up
    W[:, B['chest']] += 1 - up[:, 0]
    return four(W / W.sum(1, keepdims=True))


def armholes(kit):
    T, k, parts = kit.trunk, kit.k, []
    for side in (1, -1):
        a = np.linspace(r_(40), r_(140), kit.pick(9, 4, 0))[None]
        t = np.linspace(0, 1, kit.pick(6, 3, 0))[:, None]
        # (lower behind, where a raised arm leaves its corner standing)
        y, a = np.broadcast_arrays(1.110 + (.292 - .026 * smooth(r_(104), r_(134), a)) * t, a)
        g = T.point(s_at(kit, y, side * a), side * a, -(.0065 + .010 * np.clip(np.sin(a), 0, 1) ** 4) * k)
        out = unit((g - np.array([T.x0, 1.12 * k, 0])) * [1, .35, 1]).reshape(-1, 3)
        parts.append(face_out(sheet(g.reshape(-1, 3), *y.shape, weights(y.size, {'chest': 1}, kit.bones), 'sleeve'), out))
    return Mesh.join(parts)


def sash(kit):
    """A narrow cotton sash at the do's foot, twisted, knotted before; the long cords of the skirt are seen under it."""
    cols = kit.pick(44, 10, 6)
    a = np.linspace(-np.pi, np.pi, cols, endpoint=False)
    parts, W = [], np.zeros((1, kit.bones))
    W[0, B['spine']] = 1

    def at(y, phi, out):
        y, phi = np.broadcast_arrays(np.asarray(y, float), np.asarray(phi, float))
        r = round_at(kit, np.minimum(y, 1.045), phi) + out + .005 * np.clip(-np.cos(phi), 0, 1)
        return np.stack([-.012 + r * np.cos(phi), y, r * np.sin(phi)], -1) * kit.k, np.stack([np.cos(phi), 0 * phi, np.sin(phi)], -1)
    prof = kit.pick([(-.0125, .001), (-.0095, .0060), (-.0030, .0072), (.0010, .0056), (.0050, .0076), (.0105, .0058), (.0130, .001)], [(-.012, .004), (.012, .004)], [(-.012, .005), (.012, .005)])
    g, n = [], []
    for d, o in prof:
        wave = .0018 * np.sin(a * 7 + d * 300) if kit.near else 0
        p, m = at(1.0545 + d + .0025 * np.sin(a + .6), a, .0058 + o + wave)
        g.append(p)
        n.append(m)
    parts.append(face_out(sheet(np.array(g).reshape(-1, 3), len(prof), cols, np.repeat(W, len(prof) * cols, 0), 'sash', wrap=True), np.array(n).reshape(-1, 3)))
    if kit.near:
        c, nn = (x[0] for x in at(np.array([1.053]), np.array([.30]), .0150))
        parts.append(border(ball(c, .0125, W[0], 'sash', 8, 5, (.75, 1.05, .95))))
        for s, long in ((1, .085), (-1, .070)):
            p, m = at(np.array([1.053, 1.040, 1.053 - long]), .30 + s * np.array([0, .05, .07]), np.array([.016, .021, .021]))
            parts.append(border(tube(p, np.array([.006, .009, .010]), np.repeat(W, 3, 0), 'sash', 5, up=m, squash=.4)))
    return parts
