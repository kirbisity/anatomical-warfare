"""The great armour (o-yoroi) of the mounted archer, for those who are known by it (photographs 01, 02, 03; the bowl 08): a boxy do, close laced, its front under one sheet of printed leather, with
two small plates hung before the armpits; four broad skirts; great square boards on the shoulders; a low bowl set with rows of standing heads, its neck guard spread wide and its first rows turned
back in two leather-faced leaves; tall flat horns. And boots of fur."""
import kabuto
import kusazuri
import numpy as np
import sode
import waraji
from around import mirrored, r_, s_at
from core import B, Mesh, keyed, ray_out, smooth, unit
from dou import back_of, side_of
from helmets import bowl_at, flat, shell, stand, visor
from kabuto import AFT, BASE, base, head_out, one, place, turnway
from lacedo import FOOT, HEIGHTS, plate
from laced import rows
from okegawa import TRUNK, lift
from plates import Plate, border, lay
from shapes import ball, studs, tube
from shapes_of import trunk

COVERS = {'do.oyoroi': TRUNK + [('pelvis', -1.2, .70, -180, 180, 'all')]}
for t in 'lr':
    # (all of his legs: who wears them has not the tosei's under-dress, which says it for the others)
    COVERS[t + 'Fur'] = [(t + b, x, y, -180, 180, 'all') for b, x, y in (('Thigh', -.4, 1.1), ('Shin', -.1, 1.1), ('Foot', -.5, 1.6))]
HOSHI = {'high': .152, 'square': 2.45, 'aft': .008}
HIGH, LAMES = 1.275, 7
# name: its middle, half its width above and below, out over its neighbours, the thighs that lift it, how full a thigh is there
SKIRTS = {'oFront': (0, 47, 45, .0060, 'lr', .122), 'oSideL': (91, 42, 41, .0, 'l', .092), 'oSideR': (-91, 42, 41, .0, 'r', .092), 'oBack': (180, 47, 45, .0060, 'lr', .118)}
LONG = 1.13                       # how much lower they hang than a tosei's
# the boards: from the strap down (m from the shoulder's joint, out and up)
LINE = [(-.034, .080), (.004, .071), (.040, .056), (.068, .028), (.086, -.010), (.098, -.056), (.107, -.110), (.114, -.166), (.120, -.226)]
WIDE, BOW = .150, .46
GILT = ('gilt', .0021)


def build(kit):
    trunk(kit)
    out = {'do.oyoroi': lift(kit, Mesh.join(cuirass(kit)), .0060)}
    for name in SKIRTS:
        f = kusazuri.surface(kit, name, SKIRTS)
        way = lambda p: np.stack([p[..., 0] + .012 * kit.k, 0 * p[..., 1], p[..., 2]], -1)
        bone = B['pelvis'] if kit.far else kusazuri.bones(kit, name, SKIRTS).index
        out['oyoroi.' + name] = Mesh.join(skirt(kit, f, way, bone))
    for side, t in ((1, 'l'), (-1, 'r')):
        out[t + 'GreatSode'] = Mesh.join(board(kit, side, t))
        out[t + 'Fur'] = fur(kit, side, t)
    out['helmet.hoshi'], out['helmet.wide'] = Mesh.join(bowl(kit)), Mesh.join(neck(kit))
    horn = np.array([(.008, .000), (.034, .010), (.052, .060), (.067, .120), (.081, .180), (.094, .232), (.122, .254), (.116, .274), (.092, .268), (.062, .280), (.058, .256), (.050, .210), (.036, .150),
                     (.020, .085), (.003, .028)], float)
    out['helmet.crest.tall'] = Mesh.join([m for m in (flat(kit, horn, 1), flat(kit, horn, -1), stand(kit)) if m is not None])
    return out


def on_chest(kit, n):
    W = np.zeros((n, kit.bones))
    W[:, B['chest']] = 1
    return W


def away(kit):
    return lambda p: (p - np.array([kit.trunk.x0, 1.15 * kit.k, 0])) * [1, .2, 1]


def on_trunk(kit, y, phi, off):
    return kit.trunk.point(s_at(kit, y, phi), phi, off)


def cuirass(kit):
    parts, out, chest = [], away(kit), lambda i: B['chest']

    def lames(sides, middle, front, u0, u1, cols):
        def f(u, v):
            u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
            y = HIGH + (FOOT - HIGH) * v
            phi = middle + (u0 + (u1 - u0) * (u + 1) / 2) * np.interp(y, HEIGHTS, sides(HEIGHTS))
            return on_trunk(kit, y, phi, .0004 if front else -.0010)
        if not kit.near:
            return rows(kit, f, out, 1, chest, kit.pick(None, 3, 2) if front else kit.pick(None, 7, 4), 'dense', step=(4e-3, 6e-3))
        return rows(kit, f, out, LAMES, chest, cols, 'dense', step=(4e-3, 6e-3), proud=.0030, lap=.12, thick=.0018, pitch=.032, cord=1.0)
    parts += lames(back_of, np.pi, False, -1, 1, 33)
    for u0, u1 in ((-1, -.40), (.40, 1)):       # (before, only what the leather leaves to be seen)
        parts += lames(side_of, 0.0, True, u0, u1, 11)
    # the one sheet of printed leather from the belt to the breast, its sides bound
    u = mirrored(np.array(kit.pick([0, .2, .4, .6, .8, .95, 1.0], [0, .5, 1], [0, 1])))
    v = np.array(kit.pick([0, .08, .25, .45, .65, .85, 1.0], [0, .5, 1], [0, 1]))

    def sheet_at(a, q):
        a, q = np.broadcast_arrays(np.asarray(a, float), np.asarray(q, float))
        y = 1.300 + (1.052 - 1.300) * q
        return on_trunk(kit, y, a * .52 * np.interp(y, HEIGHTS, side_of(HEIGHTS)), .0110)
    parts += Plate(kit, sheet_at, u[None], v[:, None], out, B['chest'], 'leather_print', step=(4e-3, 6e-3), rims={'left': GILT, 'right': GILT}).parts
    for front in (True, False):
        for m in plate(kit, front, side_of if front else back_of, 0.0 if front else np.pi, HIGH - .012):
            z = m.zone.astype(str)
            m.zone = np.where(z == 'lacquer', 'leather_print' if front else 'lacquer', z).astype(object)
            parts.append(m)
    if not kit.far:
        parts += hung(kit, out)
    if kit.near:
        parts += knot(kit, out)
    return parts


def hung(kit, out):
    """The two plates before the armpits: on the bow side one under leather, on the sword side three laced lames."""
    parts, chest = [], lambda i: B['chest']
    for s, half in ((1, 9.5), (-1, 14.0)):
        def f(u, v, s=s, half=half):
            u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
            y = 1.362 + (1.232 - 1.362) * v
            phi = s * r_(47) + u * r_(half) * (.86 + .14 * v)
            return on_trunk(kit, np.minimum(y, 1.335), phi, .0215 - .006 * v) + np.stack([0 * y, np.maximum(y - 1.335, 0) * kit.k, 0 * y], -1)
        if s > 0:
            u, v = np.array(kit.pick([-1, -.5, 0, .5, 1], [-1, 1], [-1, 1])), np.array(kit.pick([0, .06, .5, .94, 1], [0, 1], [0, 1]))
            parts += Plate(kit, f, u[None], v[:, None], out, B['chest'], 'leather_print', inner=True, step=(.02, .01), rims={k: GILT for k in ('top', 'foot', 'left', 'right')}).parts
        elif kit.near:
            parts += rows(kit, f, out, 3, chest, 11, 'dense', step=(.02, .01), proud=.0026, lap=.12, thick=.0018, pitch=.022, inner=True)
        else:
            parts += rows(kit, f, out, 1, chest, 3, 'dense', step=(.02, .01))
        if kit.near:                        # what they hang by
            for d in (-.5, .5):
                p, n = lay(f, np.full(3, d), np.array([.08, -.10, -.30]), out, (.02, .01))
                parts.append(border(tube(p + n * .001, .0026, on_chest(kit, 3), 'cord_red', 4, up=n)))
    return parts


def knot(kit, out):
    """The great bow of cord on the back that holds the boards, and its two tassels (agemaki)."""
    f = lambda y, a: on_trunk(kit, np.minimum(np.asarray(y, float), 1.33), np.pi + np.asarray(a, float), .0150)
    parts = []

    def cord(y, a, r=.0042):
        p = f(y, a)
        parts.append(border(tube(p, r, on_chest(kit, len(p)), 'cord_red', 5, up=unit(out(p)))))
    for s in (-1, 1):
        cord([1.275, 1.292, 1.300, 1.290, 1.270, 1.258, 1.262, 1.273], [s * .02, s * .11, s * .24, s * .33, s * .30, s * .18, s * .07, 0])
        cord([1.272, 1.245, 1.205, 1.165], [0, s * .05, s * .09, s * .10])
        cord([1.170, 1.150, 1.120, 1.085], [s * .10, s * .10, s * .105, s * .11], np.array([.007, .010, .012, .0135]))
        cord([1.273, 1.300, 1.325], [s * .02, s * .30, s * .62], .0032)
    c = f([1.272], [0.0])[0]
    parts.append(border(ball(c + unit(out(c)) * .003, .0125, on_chest(kit, 1)[0], 'cord_red', 8, 5)))
    return parts


def skirt(kit, f, out, bone):
    if not kit.near:
        return rows(kit, f, out, 1, lambda i: bone, kit.pick(None, 4, 3), 'dense', ends=(-.02, LONG), sway=lambda v: np.clip(v, 0, 1))
    parts = rows(kit, f, out, 5, lambda i: bone, 21, 'dense', ends=(-.02, LONG), sway=lambda v: np.clip(v, 0, 1), proud=.0030, lap=.12, thick=.0018, pitch=.034, cord=1.0)
    p, n = lay(f, np.array([-.86, 0, .86]), np.full(3, LONG * .93), out, (2e-3, 4e-3))
    W = np.zeros((3, kit.bones))
    W[:, bone] = 1
    return parts + [border(studs(p + n * .001, n, .0100, W, 'gilt', 10, .35, rings=2))]


class Larger:
    """The tosei's boards, cut larger for a while (../samurai/sode.py)."""
    def __enter__(self):
        self.was = sode.LINE, sode.WIDE, sode.BOW
        sode.LINE, sode.WIDE, sode.BOW = LINE, WIDE, BOW

    def __exit__(self, *_):
        sode.LINE, sode.WIDE, sode.BOW = self.was


class Named:
    """A kit whose own bones get a word before their names: two makes of a piece may stand in one file."""
    def __init__(self, kit, word):
        self.__dict__.update(kit=kit, word=word)

    def __getattr__(self, name):
        return getattr(self.kit, name)

    def bone(self, b):
        b.name = self.word + b.name
        return self.kit.bone(b)


def board(kit, side, t):
    with Larger():
        f, out, _ = sode.surface(kit, side, t)
        if not kit.near:
            bone = B[t + 'UpperArm'] if kit.far else kit.mix('chest', t + 'UpperArm', .5)
            return rows(kit, f, out, 1, lambda i: bone, kit.pick(None, 4, 3), 'dense', ends=(.10, 1))
        top, low = sode.bones(Named(kit, 'great.'), side, t)
        ms = rows(kit, f, out, 7, lambda i: top if i == 0 else low, 19, 'dense', inner='sheet', lining=5, sway=lambda v: np.clip(v - .2, 0, 1), first=0, proud=.0030, lap=.12, pitch=.034, cord=1.0)
        # (its head is an iron plate under the printed leather, bound in gilt)
        ms += Plate(kit, f, np.linspace(-1, 1, 9)[None], np.array([-.01, .07, .145])[:, None], out, top, 'leather_print', step=(2e-3, 4e-3), relief=lambda u, v: .0040 + 0 * v,
                    rims={k: GILT for k in ('top', 'foot', 'left', 'right')}).parts
        k, skin = kit.k, kit.body.region('skin', ['skin'])
        for u in (-.34, .28):               # the cords in over the shoulder
            p = f(np.full(3, u), np.array([.06, .01, -.02]))
            x, z = p[-1, 0] * .72, side * .112 * k
            y = 1.25 * k + ray_out(skin.v, skin.f, np.array([[x, 1.25 * k, z]]), np.array([[0, 1.0, 0]]))[0]
            q = np.concatenate([p, [[x, y + .0200 * k, z], [x, y + .0105 * k, z - side * .013 * k]]])
            n = np.concatenate([unit(out(p)), [[0, 1.0, 0], unit(np.array([0, .6, -side * .8]))]])
            W = np.zeros((5, kit.bones))
            W[:3, top], W[3:, B['chest']] = 1, 1
            ms.append(border(tube(q + n * .006, .0040, W, 'cord_red', 5, up=n)))
    return ms


def bowl(kit):
    f, head = bowl_at(HOSHI), B['head']
    parts = shell(kit, f, kit.pick(32, 10, 6), kit.pick([0, .10, .22, .36, .50, .64, .77, .87, .94, 1], [0, .4, .75, 1], [0, .6, 1]))
    for m in visor(kit, f, .036):
        m.zone = np.array(['leather_print'] * len(m.f), dtype=object)
        parts.append(m)
    if not kit.near:
        return parts
    on = lambda a, h, o=0.0: (lambda p, n: (p + n * o, n))(*lay(lambda u, v: place(kit, f(u, v)), a, h, head_out(kit), (.02, .004)))
    # sixteen plates, their seams, and the standing heads in rows up each of them, smaller to the crown
    A = (np.arange(16) + .5) * np.pi / 8
    for h, r in ((.13, .0058), (.27, .0056), (.41, .0052), (.55, .0047), (.68, .0042), (.79, .0036)):
        p, n = on(A, np.full(16, h))
        parts.append(border(studs(p, n, r, one(kit, head, 16), 'lacquer', 5, 1.05)))
    for a in np.arange(16) * np.pi / 8:
        p, n = on(np.full(6, a), np.linspace(.04, .93, 6), .0004)
        parts.append(border(tube(p, .0014, one(kit, head, 6), 'lacquer', 3, up=n)))
    # three gilt bars down the brow from the crown, and its gilt ring
    for a in (-.16, 0, .16):
        p, n = on(np.full(9, a), np.linspace(.10, .93, 9), .0016)
        parts.append(border(tube(p, np.linspace(.0050, .0028, 9), one(kit, head, 9), 'gilt', 4, up=n, squash=.4)))
    c = f(0.0, 1.0)
    for r, y, w in ((.028, -.0050, .0038), (.022, .0008, .0036), (.0170, .0064, .0034)):
        th = np.arange(16) * 2 * np.pi / 16
        p = np.stack([c[0] + r * np.cos(th), c[1] + y + 0 * th, r * np.sin(th)], 1)
        parts.append(border(tube(place(kit, p), w, one(kit, head, 16), 'gilt', 5, True, up=np.tile([0, 1.0, 0], (16, 1)))))
    parts.append(ball(place(kit, c + [0, .001, 0]), .018, one(kit, head, 1)[0], 'steel_dark', 10, 3, (1, .4, 1)))
    return parts


def wide_at(u, v):
    """The neck guard spread like a hat's brim over the shoulders."""
    u, v = np.asarray(u, float), np.asarray(v, float)
    az = np.pi + u * r_(180 - 54)
    a = np.degrees(np.abs(np.arctan2(np.sin(az), np.cos(az))))
    fall = keyed([(54, .082), (85, .088), (120, .100), (180, .118)], a, True)
    out = keyed([(54, .070), (85, .112), (120, .118), (180, .112)], a, True)
    r = base(az) * .985 + .0020 + out * (.80 * v + .20 * v ** 2)
    y = BASE + .008 - .008 * (1 - np.cos(az)) * .5 - fall * (.72 * v + .28 * v ** 2)
    return np.stack([AFT + r * np.cos(az), y, r * np.sin(az)], -1)


def neck(kit):
    f, way = lambda u, v: place(kit, wide_at(u, v)), head_out(kit, -.40)
    if kit.far:
        return rows(kit, f, way, 1, lambda i: B['head'], 6, 'dense')
    c = kit.chains.get('nape') or kabuto.bones(kit)
    if kit.crowd:
        return rows(kit, f, way, 1, lambda i: c[0].index, 8, 'dense') + leaves(kit)
    n = 5
    ride = lambda i: B['head'] if i == 0 else c[0].index if i < 3 else c[1].index
    ms = rows(kit, f, way, n, ride, 37, 'dense', inner='sheet', lining=15, pitch=.034, thick=.0018, sway=lambda v: v * .5, proud=.0030, lap=.10, cord=1.05)
    for s in (-1, 1):
        for i in range(n):
            p, m = lay(f, np.full(3, s * .998), np.array([i, i + .5, i + 1.0]) / n, way, (2e-3, 4e-3))
            ms.append(border(tube(p + m * .001, .0024, one(kit, ride(i), 3), 'lacquer', 3, up=m)))
    return ms + leaves(kit)


def leaves(kit):
    """The first rows' ends turned out and back: a broad leaf each side under printed leather, bound in gilt, a gilt boss on it (photograph 03)."""
    parts = []
    for s in (-1, 1):
        root0, root1 = wide_at(s * 1.0, .0), wide_at(s * 1.0, .62)

        def f(u, v, s=s, root0=root0, root1=root1):
            u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
            root = root0 + (root1 - root0) * v[..., None]
            # (u -1..1 runs round behind, so the edge at +1 is on the r side)
            d = np.stack([.36 - .66 * u, .34 * u * (1 - .5 * v), -s * (.80 + .30 * u)], -1)
            return place(kit, root + d * (.088 * u)[..., None])
        way = lambda p, s=s: np.broadcast_to(turnway(kit, [[1.0, .1, -.30 * s]])[0], p.shape)
        parts += Plate(kit, f, np.linspace(0, 1, kit.pick(8, 3, 2))[None], np.linspace(0, 1, kit.pick(6, 2, 2))[:, None], way, B['head'], 'leather_print', thick=.0024, inner=True, inner_zone='lacquer',
                       step=(.02, .02), rims={k: ('gilt', .0022) for k in ('top', 'foot', 'right')}).parts
        if kit.near:
            c, nn = lay(f, np.array([.55]), np.array([.48]), way, (.02, .02))
            parts.append(border(studs(c, nn, .0135, one(kit, B['head'], 1), 'gilt', 12, .45, rings=3)))
    return parts


def fur(kit, side, t):
    """A low boot of bear's or boar's skin, the hair out."""
    m, rng = waraji.foot(kit, side, t, False), np.random.default_rng(3 + side)
    rough = rng.uniform(-.002, .003, len(m.v)) if kit.near else np.zeros(len(m.v))
    m.v = m.v + m.normals()[0] * (kit.pick(.0075, .009, .010) + rough)[:, None] * kit.k
    m.zone = np.array(['hair_black'] * len(m.f), dtype=object)
    if not kit.near:
        return m
    # locks lying down over it, their points out
    at = rng.choice(len(m.f), 260, replace=False)
    a, b, c = (m.v[m.f[at, i]] for i in range(3))
    mid, n = (a + b + c) / 3, unit(np.cross(b - a, c - a))
    down = unit(np.array([.55, -1.0, 0]) + rng.uniform(-.35, .35, (260, 3)))
    down = unit(down - n * np.einsum('ij,ij->i', down, n)[:, None] * .8)
    x, long = unit(np.cross(n, down)) * .0050, rng.uniform(.020, .034, 260)[:, None]
    v = np.stack([mid - x + n * .001, mid + x + n * .001, mid + down * long + n * .009], 1).reshape(-1, 3)
    v[:, 1] = np.maximum(v[:, 1], m.v[:, 1].min() + .001)
    f = np.arange(780).reshape(-1, 3)
    return Mesh.join([m, border(Mesh(v, np.concatenate([f, f[:, ::-1]]), np.repeat(m.W[m.f[at, 0]], 3, 0), 'hair_black'))])
