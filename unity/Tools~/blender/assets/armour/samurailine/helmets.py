"""The samurai's other helmets, over the accepted one's own rim, so its neck guard, mask and cord fit them all: the plain head-shaped bowl of a few plates with its brow plate (zunari,
photograph 19, left and middle), the bowl of many ridged plates (suji, 07), a lighter neck guard in spaced lacing (11, 19), and the crests, each a part that a blow may take off."""
import numpy as np
import kabuto
from core import B, Mesh, ray_out, smooth, unit
from kabuto import AFT, BASE, FROM, base, head_out, one, place, shikoro_at, turnway
from laced import rows
from plates import Plate, border, lay
from shapes import ball, face_out, sheet, studs, tube

r_ = np.radians
COVERS = {}
ZUNARI = {'high': .158, 'square': 2.35, 'aft': .012}
SUJI = {'high': .168, 'square': 2.15, 'aft': .010}


def bowl_at(kind):
    """A bowl over the common rim (head frame): azimuth, and the share of its height; round as a skull is."""
    H, sq, aft = kind['high'], kind['square'], kind['aft']

    def f(az, h):
        az, h = np.broadcast_arrays(np.asarray(az, float), np.asarray(h, float))
        r = base(az)
        q = np.clip(1 - np.abs(np.clip(h, 0, 1)) ** sq, 0, 1) ** (1 / sq)
        x, z = r * np.cos(az) * q, r * np.sin(az) * q
        y = BASE + (H - BASE) * h - .008 * (1 - np.cos(az)) * .5 * (1 - np.clip(h, 0, 1))
        return np.stack([AFT + x - aft * np.clip(h, 0, None) ** 1.5, y, z], -1)
    return f


def build(kit):
    out = {'helmet.zunari': Mesh.join(zunari(kit)), 'helmet.suji': Mesh.join(suji(kit)), 'helmet.neck': Mesh.join(neck(kit))}
    out.update({'helmet.' + n: Mesh.join(m) for n, m in crests(kit).items()})
    return out


def shell(kit, f, cols, h, relief=None):
    az = np.arange(cols) * 2 * np.pi / cols
    return Plate(kit, lambda a, q: place(kit, f(a, q)), az[None], np.asarray(h, float)[:, None], head_out(kit), B['head'], 'lacquer', wrap=True, step=(.02, .004), relief=relief, bare=('top', 'foot')).parts


def visor(kit, f, reach):
    """The narrow brim turned out over the brow and round to the ears."""
    c = kit.pick(36, 10, 6)
    a = np.arange(c) * 2 * np.pi / c
    off = np.abs(np.arctan2(np.sin(a), np.cos(a)))
    out = .004 + reach * smooth(1.35, .1, off)
    e = np.stack([np.cos(a), 0 * a, np.sin(a)], 1)
    g = [f(a, .03) + e * .0006]
    for q, d in kit.pick(((.4, .0008), (1.0, -.0035), (1.02, -.0060), (.2, -.0045)), ((1.0, -.004),), ((1.0, -.004),)):
        g.append(f(a, 0) + e * (out * q)[:, None] + np.array([0, .003 + d, 0]))
    g = np.array(g)
    m = sheet(place(kit, g).reshape(-1, 3), len(g), c, one(kit, B['head'], g.size // 3), 'lacquer', wrap=True)
    n = np.repeat(np.array([[.3, 1, 0], [.2, 1, 0], [1, .5, 0], [1, -.5, 0], [0, -1, 0]][:len(g)])[:, None], c, 1)
    n = np.stack([n[..., 0] * np.cos(a), n[..., 1], n[..., 0] * np.sin(a)], -1)
    return [face_out(m, turnway(kit, n).reshape(-1, 3))]


def zunari(kit):
    f = bowl_at(ZUNARI)
    parts = shell(kit, f, kit.pick(36, 10, 6), kit.pick([0, .08, .20, .34, .48, .62, .75, .86, .94, .985, 1], [0, .4, .75, 1], [0, .6, 1]))
    parts += visor(kit, f, .026)
    if not kit.near:
        return parts
    head = B['head']
    on = lambda a, h, o=0.0: (lambda p, n: (p + n * o, n))(*lay(lambda u, v: place(kit, f(u, v)), a, h, head_out(kit), (.02, .004)))
    # the broad plate from the brow over the crown to the nape, lapped on the two side plates
    t = np.linspace(-.98, .98, 27)
    half, h = .036 + .006 * np.abs(t), 1 - np.abs(t) ** 1.7
    line = f(np.where(t < 0, 0.0, np.pi), h)
    mid = np.array([AFT, .035, 0])
    g = np.array([line + np.stack([0 * t, 0 * t, w * half], 1) for w in (-1, -.94, 0, .94, 1)])
    away = unit(g - mid)
    # (laid down on the bowl)
    A, Q = np.meshgrid(np.arange(48) * 2 * np.pi / 48, np.linspace(0, 1, 40))
    skin = sheet(f(A, Q).reshape(-1, 3), 40, 48, one(kit, head, 1920), 'lacquer', wrap=True)
    far = ray_out(skin.v, skin.f, np.broadcast_to(mid, g.shape).reshape(-1, 3), away.reshape(-1, 3)).reshape(g.shape[:2])
    g = mid + away * (far + np.array([.0002, .0032, .0034, .0032, .0002])[:, None])[..., None]
    m = sheet(place(kit, g).reshape(-1, 3), 5, len(t), one(kit, head, g.size // 3), 'lacquer')
    parts.append(face_out(m, turnway(kit, away).reshape(-1, 3)))
    # the brow plate, and its row of rivets
    a = np.linspace(r_(-74), r_(74), 25)
    top = .19 + .10 * smooth(r_(50), 0, np.abs(a))
    P = Plate(kit, lambda u, v: place(kit, f(u, .015 + (np.interp(u, a, top) - .015) * v)), a[None], np.array([0, .5, .94, 1])[:, None], head_out(kit), head, 'lacquer', step=(.02, .02), relief=lambda u, v: .0045 + 0 * v, bare=('foot',))
    parts += P.parts
    q = r_(np.array([-66, -48, -30, -10, 10, 30, 48, 66]))
    p, n = on(q, np.full(8, .085), .0046)
    parts.append(border(studs(p, n, .0040, one(kit, head, 8), 'lacquer', 6, .6, rings=2)))
    # the rings of cord beside the crown
    for s in (-1, 1):
        p, n = on(np.array([s * r_(100)]), np.array([.62]), .001)
        parts.append(border(ball(p[0], .0050, one(kit, head, 1)[0], 'cloth', 6, 4)))
    return parts


def suji(kit):
    f, head = bowl_at(SUJI), B['head']
    if not kit.near:
        return shell(kit, f, kit.pick(None, 12, 6), kit.pick(None, [0, .4, .75, 1], [0, .6, 1])) + visor(kit, f, .026)
    n = 32
    # each plate's edge turned up into a ridge: three columns a plate
    a = np.concatenate([(i + np.array([0, .10, .55])) * 2 * np.pi / n for i in range(n)])
    lift = np.tile([.0034, .0006, .0], n)
    h = np.array([0, .10, .26, .42, .58, .72, .84, .92, .965])
    fade = lambda v: smooth(.99, .80, v) * smooth(-.01, .06, v)
    P = Plate(kit, lambda u, q: place(kit, f(u, q)), a[None], h[:, None], head_out(kit), head, 'lacquer', wrap=True, step=(.02, .004), relief=lambda u, v: np.broadcast_to(lift, np.shape(v)) * fade(v), bare=('top', 'foot'))
    parts = P.parts + visor(kit, f, .026)
    # the crown's hole and its gilt collar in three rings
    c = f(0.0, 1.0)
    for r, y, w in ((.026, -.0040, .0036), (.021, .0010, .0034), (.0165, .0062, .0032)):
        th = np.arange(16) * 2 * np.pi / 16
        p = np.stack([c[0] + r * np.cos(th), c[1] + y + 0 * th, r * np.sin(th)], 1)
        parts.append(border(tube(place(kit, p), w, one(kit, head, 16), 'gilt', 5, True, up=np.tile([0, 1.0, 0], (16, 1)))))
    parts.append(ball(place(kit, c + [0, .001, 0]), .017, one(kit, head, 1)[0], 'steel_dark', 10, 3, (1, .4, 1)))
    # the brow plate with its rivets
    q = np.linspace(r_(-72), r_(72), 21)
    P = Plate(kit, lambda u, v: place(kit, f(u, .015 + .15 * v)), q[None], np.array([0, .9, 1])[:, None], head_out(kit), head, 'lacquer', step=(.02, .02), relief=lambda u, v: .0050 + 0 * v, bare=('foot',), rims={'top': ('gilt', .0014)})
    parts += P.parts
    q = r_(np.array([-62, -31, 0, 31, 62]))
    p, m = lay(lambda u, v: place(kit, f(u, v)), q, np.full(5, .085), head_out(kit), (.02, .004))
    parts.append(border(studs(p + m * .005, m, .0042, one(kit, head, 5), 'gilt', 6, .6, rings=2)))
    return parts


def neck(kit):
    """The accepted helmet's neck guard in five broader lames of spaced lacing, on the same hinges."""
    f, way = lambda u, v: place(kit, shikoro_at(u, v)), head_out(kit, -.40)
    if kit.far:
        return rows(kit, f, way, 1, lambda i: B['head'], 6, 'none')
    c = kabuto.bones(kit)
    if kit.crowd:
        return laced(rows(kit, f, way, 1, lambda i: c[0].index, 8, 'none'))
    n = 5
    ride = lambda i: B['head'] if i == 0 else c[0].index if i < 3 else c[1].index
    ms = rows(kit, f, way, n, ride, 31, 'spaced', at=np.linspace(-.93, .93, 13), inner='sheet', lining=19, thick=.0018, sway=lambda v: v * .6, proud=.0032, lap=.12, cord=1.0)
    for s in (-1, 1):
        for i in range(n):
            p, m = lay(f, np.full(3, s * .998), np.array([i, i + .5, i + 1.0]) / n, way, (2e-3, 4e-3))
            ms.append(border(tube(p + m * .001, .0022, one(kit, ride(i), 3), 'lacquer', 3, up=m)))
    return ms + kabuto.fukigaeshi(kit)


def laced(ms):
    for m in ms:
        m.zone = np.where(m.zone.astype(str) == 'lacquer', 'laced', m.zone.astype(str)).astype(object)
    return ms


# ---- the crests, on the brow of either bowl: outlines in their own plane (z out, y up), m

def crests(kit):
    s = lambda pts: np.array(pts, float)
    horn = s([(.012, .000), (.024, .022), (.043, .060), (.056, .105), (.064, .150), (.078, .158), (.072, .176), (.052, .176), (.044, .150), (.034, .108), (.020, .066), (.006, .030)])
    antler = [s([(.010, .002), (.034, .018), (.060, .050), (.072, .092), (.070, .140), (.064, .140), (.062, .096), (.050, .062), (.028, .034), (.006, .018)]),
              s([(.064, .070), (.086, .080), (.100, .108), (.094, .110), (.082, .090), (.066, .082)]), s([(.036, .030), (.032, .062), (.040, .092), (.034, .092), (.024, .064), (.026, .034)])]
    # a moon on its back: two arcs, the inner one set higher
    a, b = np.linspace(-1, 1, kit.pick(23, 9, 5)) * r_(146), np.linspace(1, -1, kit.pick(23, 9, 5))[1:-1] * r_(139)
    moon = np.concatenate([np.stack([np.sin(a) * .070, .070 - np.cos(a) * .070], 1), np.stack([np.sin(b) * .056, .084 - np.cos(b) * .057], 1)])
    out = {'crest.crescent': [flat(kit, moon, 1), stand(kit)], 'crest.kuwagata': [flat(kit, horn, 1), flat(kit, horn, -1), stand(kit)], 'crest.antlers': [flat(kit, a, z) for a in antler for z in (1, -1)] + [stand(kit)], 'crest.sun': [disc(kit, .058, .064), stand(kit)]}
    return {n: [m for m in ms if m is not None] for n, ms in out.items()}


def to(kit, q, d):
    """From a crest's own plane to the head: over the brow, leaning a little forward, bent round the bowl."""
    lean, c = r_(9), np.array([AFT + base(np.array([0.0]))[0] + .0085, BASE + .022, 0])
    z, y = q[:, 0], q[:, 1]
    x = d - 1.3 * z ** 2
    return place(kit, np.stack([c[0] + x * np.cos(lean) + y * np.sin(lean), c[1] + y * np.cos(lean) - x * np.sin(lean), c[2] + z], 1))


def ears(p):
    """An outline's triangles: it need not be convex."""
    idx, out = list(range(len(p))), []
    area = lambda a, b, c: (p[b][0] - p[a][0]) * (p[c][1] - p[a][1]) - (p[b][1] - p[a][1]) * (p[c][0] - p[a][0])
    if sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in idx) < 0:
        idx.reverse()
    while len(idx) > 3:
        for k in range(len(idx)):
            a, b, c = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            if area(a, b, c) <= 1e-12:
                continue
            if any(area(a, b, d) >= 0 and area(b, c, d) >= 0 and area(c, a, d) >= 0 for d in idx if d not in (a, b, c)):
                continue
            out.append((a, b, c))
            idx.pop(k)
            break
        else:
            break
    return np.array(out + [tuple(idx[:3])])


def flat(kit, line, side, zone='gilt'):
    """A cut sheet of gilt metal, 2 mm, both its faces and its edge."""
    p = line * [side, 1]
    n, W, t = len(p), one(kit, B['head'], len(p)), ears(p)
    fore = np.repeat(turnway(kit, [[1.0, 0, 0]]), n, 0)
    front = face_out(Mesh(to(kit, p, .001), t, W, zone), fore)
    if not kit.near:
        return front
    back = face_out(Mesh(to(kit, p, -.001), t, W, zone), -fore)
    rim = tube(to(kit, p, 0), .0013, W, zone, 4, True, up=fore)
    return border(Mesh.join([front, back, rim]))


def disc(kit, r, up):
    a = np.arange(kit.pick(28, 8, 6)) * 2 * np.pi / kit.pick(28, 8, 6)
    return flat(kit, np.stack([r * np.cos(a), up + r * np.sin(a)], 1), 1)


def stand(kit):
    if not kit.near:
        return None
    q = np.array([[0, -.012], [0, .002], [0, .022]])
    return border(tube(to(kit, q, -.001), np.array([.007, .0085, .006]), one(kit, B['head'], 3), 'gilt', 6, up=np.repeat(turnway(kit, [[1.0, 0, 0]]), 3, 0), squash=.5))
