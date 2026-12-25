"""What an ashigaru wears under his iron and on his limbs: the crossed collar of his coat and its cloth in the armholes; sleeves with a few thin splints sewn on (kote); trousers gathered below the knee;
gaiters with a few splints (suneate); socks and straw sandals; a plain sash. The accepted samurai's own pieces, with less iron on them."""
import numpy as np
import feet
import hakama
import kote
import suneate
from around import s_at, wrap
from core import B, Mesh, apply, keyed, ray_out, smooth, unit, weights
from kusazuri import round_at
from plates import border, rope
from shapes import ball, face_out, sheet, tube
from shapes_of import trunk

r_ = np.radians
ROUND = (-180, 180, 'all')
COVERS = {'robe': [('lClavicle', .34, 1.1, *ROUND), ('rClavicle', .34, 1.1, *ROUND)], 'trousers.plain': [(t + b, x, y, *ROUND) for t in 'lr' for b, x, y in (('Thigh', -.4, 1.1), ('Shin', -.1, .3))] + [('pelvis', -1.2, .70, *ROUND)]}
for t in 'lr':
    COVERS[t + 'Arm.plain'] = [(t + 'UpperArm', -.3, 1.05, *ROUND), (t + 'Forearm', -.05, .70, *ROUND)]
    COVERS[t + 'Gaiter'] = [(t + 'Shin', .2, 1.1, *ROUND)]
    COVERS[t + 'Sandal'] = [(t + 'Foot', -.5, 1.6, *ROUND), (t + 'Shin', .9, 1.1, *ROUND)]


def build(kit):
    trunk(kit)
    out = {'robe': Mesh.join(collar(kit)), 'trousers.plain': hakama.build(kit), 'sash.plain': Mesh.join(sash(kit))}
    for side, t in ((1, 'l'), (-1, 'r')):
        out[t + 'Arm.plain'] = Mesh.join(kote.one(kit, side, t, upper=(), fore=(12, 47, 82, 117, 152), sewn=False, wide=8.0, lace='sash'))
        out[t + 'Gaiter'] = Mesh.join(suneate.one(kit, side, t, splints=(-36, 0, 36, 72), sewn=False, wide=7.5, heads='lacquer'))
        out[t + 'Sandal'] = Mesh.join(feet.foot(kit, side, t))
    return out


def edge(phi):
    """The collar's own edge (neck's frame): high behind, over the shoulders' roots beside the neck, and open before, where the two sides cross under the do."""
    a = np.degrees(np.abs(wrap(phi)))
    y = keyed([(0, -.052), (14, -.022), (30, .012), (55, .040), (85, .058), (130, .074), (180, .078)], a, True)
    r = keyed([(0, .098), (14, .092), (30, .083), (55, .074), (85, .072), (130, .073), (180, .076)], a, True)
    return y, r


def collar(kit):
    T, k, parts = kit.trunk, kit.k, []
    if not kit.far:
        from dou import under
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
    g, way = clear(kit, skin, g, .0050)
    w = smooth(1.430, 1.500, g[..., 1] / k) * .7
    parts.append(face_out(sheet(g.reshape(-1, 3), rows, cols, weights(w.size, {'chest': 1 - w.ravel(), 'neck': w.ravel()}, kit.bones), 'sleeve', wrap=True), way.reshape(-1, 3)))
    if kit.far:
        return parts
    # the two bands of it, the left side's over the right's
    n = kit.pick(26, 8, 0)
    for side, out in ((-1, .0030), (1, .0062)):
        a = side * r_(np.linspace(182, -13, n))
        y, r = edge(a)
        low = np.degrees(np.abs(wrap(a))) < 20
        q = np.linspace(0, 1, n)
        y = y - .040 * smooth(.90, 1.0, q)
        rows_ = []
        for d, o in ((.004, .35), (.001, 1.0), (-.017, 1.0), (-.033, .8), (-.036, .1)):      # (across it: its edge, its breadth down over the coat)
            lie = keyed([(0, .15), (70, .95), (180, .25)], np.degrees(np.abs(wrap(a))), True)     # how far it leans out over the shoulder
            p = np.stack([(r - d * lie * 1.1) * np.cos(a) - .012, y + d * (1 - .55 * lie), (r - d * lie * 1.1) * np.sin(a)], 1)
            rows_.append(apply(M, p * k))
        b, way = clear(kit, skin, np.array(rows_), .0055)
        b = b + way * (out * np.array([.35, 1, 1, .8, .1]))[:, None, None] * k
        w = smooth(1.430, 1.500, b[..., 1] / k) * .7
        parts.append(face_out(sheet(b.reshape(-1, 3), 5, n, weights(w.size, {'chest': 1 - w.ravel(), 'neck': w.ravel()}, kit.bones), 'sleeve'), way.reshape(-1, 3)))
    return parts


def clear(kit, skin, g, gap):
    """Nowhere inside his neck and shoulders."""
    k = kit.k
    axis = np.stack([-.012 * k + .08 * (g[..., 1] - 1.394 * k), g[..., 1], 0 * g[..., 1]], -1)
    away = unit((g - axis) * [1, 0, 1])
    have = np.linalg.norm((g - axis) * [1, 0, 1], axis=-1)
    need = np.nan_to_num(ray_out(skin.v, skin.f, axis.reshape(-1, 3), away.reshape(-1, 3))).reshape(have.shape) + gap * k
    up = smooth(1.385 * k, 1.405 * k, g[..., 1])
    return g + away * (np.clip(need - have, 0, .035) * up)[..., None], away


def armholes(kit):
    T, k, parts = kit.trunk, kit.k, []
    for side in (1, -1):
        a = np.linspace(r_(40), r_(140), kit.pick(9, 4, 0))[None]
        t = np.linspace(0, 1, kit.pick(6, 3, 0))[:, None]
        y, a = np.broadcast_arrays(1.110 + (1.375 - 1.110) * t, a)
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
