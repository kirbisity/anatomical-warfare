"""The kabuto: a tall bowl of two russet halves drawn up to a keel, its narrow brim and a row of round heads; small turned-back fukigaeshi with a gilt wheel; the shikoro's seven rows
of dense blue lacing, spread over the shoulders; a gilt crescent before it; and the white yak hair that falls from its crown over the sides and the back."""
import numpy as np
import hang
from core import B, Mesh, apply, keyed, smooth, unit
from hang import Capsule
from laced import rows
from plates import Plate, border, lay
from shapes import ball, face_out, sheet, studs, tube

r_ = np.radians
HIGH, BASE = .228, .026           # its top and its foot over the head's middle (m on a head of r = .1025)
WIDE = [(0, 1.0), (.12, .985), (.25, .935), (.40, .840), (.55, .715), (.70, .555), (.82, .395), (.91, .245), (.97, .110), (1, .010)]
DEEP = [(0, 1.0), (.12, 1.0), (.25, .985), (.40, .945), (.55, .875), (.70, .765), (.82, .630), (.91, .475), (.97, .300), (1, .130)]
FRONT, BACK, SIDE = .121, .130, .100
AFT = .0035
# the shikoro: where it begins, round from the front (degrees), its rows, how far it falls before, at the side and behind, and how far its foot stands out there
FROM, ROWS = 60, 7
FALL = [(60, .126), (85, .120), (120, .130), (180, .160)]
OUT = [(60, .058), (85, .098), (120, .108), (180, .100)]


def scale(kit):
    return kit.body.head_r / .1025


def place(kit, p):
    p = np.asarray(p, float)
    return apply(kit.body.bind[B['head']], p.reshape(-1, 3) * scale(kit)).reshape(p.shape)


def turnway(kit, n):
    n = np.asarray(n, float)
    return (n.reshape(-1, 3) @ kit.body.bind[B['head']][:3, :3].T).reshape(n.shape)


def one(kit, bone, n):
    W = np.zeros((n, kit.bones))
    W[:, bone] = 1
    return W


def base(az):
    c, s = np.cos(az), np.sin(az)
    return ((np.abs(c) / np.where(c > 0, FRONT - AFT, BACK + AFT)) ** 2.15 + (np.abs(s) / SIDE) ** 2.15) ** (-1 / 2.15)


def bowl_at(az, h):
    """A place on the bowl (head frame): azimuth, and the share of its height."""
    az, h = np.broadcast_arrays(np.asarray(az, float), np.asarray(h, float))
    r = base(az)
    x, z = r * np.cos(az) * keyed(DEEP, h, True), r * np.sin(az) * keyed(WIDE, h, True)
    # (its two halves meet in a low ridge before and behind)
    x = x * (1 + .022 * np.exp(-(np.abs(np.sin(az)) ** .8 / .16) ** 1.2) * smooth(1, .8, h))
    y = BASE + (HIGH - BASE) * h - .008 * (1 - np.cos(az)) * .5 * (1 - h)
    # (its highest place a little behind the middle)
    return np.stack([AFT + x - .016 * np.clip(h, 0, None) ** 1.6, y, z], -1)


def head_out(kit, low=-.06):
    c = place(kit, [0, low, 0])
    return lambda p: p - c


def build(kit):
    parts = [m.named('helmet.bowl') for m in bowl(kit)] + [m.named('helmet.crest') for m in crest(kit)]
    parts += [m.named('helmet.nape') for m in shikoro(kit)]
    if not kit.far:
        parts += [m.named('helmet.nape') for m in fukigaeshi(kit)]
    parts += [m.named('helmet.plume') for m in hair(kit)]
    return Mesh.join(parts)


def bowl(kit):
    head = B['head']
    cols = kit.pick(36, 10, 6)
    az = np.arange(cols) * 2 * np.pi / cols
    if kit.near:                                            # (closer columns by the ridge)
        az = az - .10 * np.sin(2 * az)
    h = np.array(kit.pick([0, .06, .14, .25, .37, .49, .61, .72, .82, .90, .96, 1.0], [0, .3, .6, .85, 1], [0, .55, 1]))
    P = Plate(kit, lambda a, q: place(kit, bowl_at(a, q)), az[None], h[:, None], head_out(kit), head, 'lacquer', wrap=True, step=(.02, .004), bare=('top', 'foot'))
    parts = P.parts
    # the brim: narrow, turned down, wider over the brow
    c = kit.pick(36, 10, 6)
    a = np.arange(c) * 2 * np.pi / c
    off = np.abs(np.arctan2(np.sin(a), np.cos(a)))
    reach = .0105 + .0165 * smooth(1.25, .15, off) - .006 * smooth(1.7, 2.3, off)
    e = np.stack([np.cos(a), 0 * a, np.sin(a)], 1)
    g = [bowl_at(a, .035) + e * .0004]
    for q, d in kit.pick(((.35, -.0005), (1.0, -.0045), (1.0, -.0072), (.1, -.0045)), ((1.0, -.005),), ((1.0, -.005),)):
        g.append(bowl_at(a, 0) + e * (reach * q)[:, None] + np.array([0, .003 + d, 0]))
    g = np.array(g)
    m = sheet(place(kit, g).reshape(-1, 3), len(g), c, one(kit, head, g.size // 3), 'lacquer', wrap=True)
    n = np.repeat(np.array(kit.pick([[.3, 1, 0], [.1, 1, 0], [1, .5, 0], [1, -.5, 0], [0, -1, 0]], [[.3, 1, 0], [.3, 1, 0]], [[.3, 1, 0], [.3, 1, 0]]))[:, None], c, 1)
    n = np.stack([n[..., 0] * np.cos(a), n[..., 1], n[..., 0] * np.sin(a)], -1)
    parts.append(face_out(m, turnway(kit, n).reshape(-1, 3)))
    if not kit.near:
        return parts
    on = lambda x, y: lay(lambda u, v: place(kit, bowl_at(u, v)), x, y, head_out(kit), (.02, .004))
    # the row of heads, and the seam's raised line
    p, n = on(r_(np.array([-160, -128, -96, -64, -36, -12, 12, 36, 64, 96, 128, 160])), np.full(12, .115))
    parts.append(border(studs(p, n, .0056, one(kit, head, 12), 'steel', 6, .62, rings=2)))
    for a in (0, np.pi):
        p, n = on(np.full(16, a), np.linspace(.04, .985, 16))
        parts.append(border(tube(p, .0019, one(kit, head, 16), 'lacquer', 4, up=n)))
    # the band round the brow inside, dark
    a = np.linspace(r_(-80), r_(80), 21)
    q = np.stack([bowl_at(a, 0) * [.955, 1, .955] + [0, .004, 0], bowl_at(a, 0) * [.93, 1, .93] + [0, -.012, 0]])
    m = sheet(place(kit, q).reshape(-1, 3), 2, 21, one(kit, head, 42), 'steel_dark')
    parts.append(face_out(m, np.tile(turnway(kit, np.stack([np.cos(a), 0 * a, np.sin(a)], 1)), (2, 1))))
    return parts


def crest(kit):
    """The maedate: a crescent, its horns up, leaning a little forward over the brow."""
    head = B['head']
    n = kit.pick(21, 7, 5)
    R, rin, up = .080, .0655, .0235
    a, b = np.linspace(-1, 1, n) * r_(148), np.linspace(-1, 1, n) * r_(141)
    outer = np.stack([np.sin(a) * R, -np.cos(a) * R], 1)
    inner = np.stack([np.sin(b) * rin, up * .72 - np.cos(b) * rin], 1)
    t = np.clip((1 - np.abs(np.linspace(-1, 1, n))) * 6, 0, 1)[:, None]
    inner = outer * (1 - t) + inner * t
    c = bowl_at(0.0, .13) + np.array([.0115, .086, 0])
    lean = r_(8)

    def to(q, d):
        # (bent round the bowl a little)
        z, y = q[:, 0], q[:, 1]
        x = d - 1.6 * z ** 2
        return np.stack([c[0] + x * np.cos(lean) + y * np.sin(lean), c[1] + y * np.cos(lean) - x * np.sin(lean), c[2] + z], 1)
    fore = lambda k: np.repeat(turnway(kit, [[1.0, 0, 0]]), k, 0)
    if not kit.near:
        return [face_out(sheet(place(kit, np.concatenate([to(outer, 0), to(inner, 0)])), 2, n, one(kit, head, 2 * n), 'gilt'), fore(2 * n))]
    g = np.stack([to(outer, 0), to((outer + inner) / 2, .0018), to(inner, 0)])
    W = one(kit, head, 3 * n)
    front = face_out(sheet(place(kit, g).reshape(-1, 3), 3, n, W, 'gilt'), fore(3 * n))
    back = face_out(sheet(place(kit, g - np.array([.0022, 0, 0])).reshape(-1, 3), 3, n, W, 'gilt'), -fore(3 * n))
    edge = np.concatenate([to(outer, -.0011), to(inner, -.0011)[::-1]])
    rim = tube(place(kit, edge), .0014, one(kit, head, len(edge)), 'gilt', 4, True, up=fore(len(edge)))
    # what it stands on goes with it: without it the bowl is whole
    p, n = lay(lambda x, y: place(kit, bowl_at(x, y)), np.zeros(3), np.array([.06, .13, .22]), head_out(kit), (.02, .004))
    foot = tube(p + n * .003, np.array([.006, .0075, .004]), one(kit, head, 3), 'gilt', 6, up=n, squash=.7)
    return [border(m) for m in (front, back, rim, foot)]


def shikoro_at(u, v):
    """Head frame: u -1..1 round behind from one front edge to the other; v 0..1 down."""
    u, v = np.asarray(u, float), np.asarray(v, float)
    az = np.pi + u * r_(180 - FROM)
    a = np.degrees(np.abs(np.arctan2(np.sin(az), np.cos(az))))
    fall, out = keyed(FALL, a, True), keyed(OUT, a, True)
    r = base(az) * .985 + .0015 + .012 * v + out * (.55 * v + .45 * v ** 2)
    y = BASE + .006 - .008 * (1 - np.cos(az)) * .5 - fall * v
    # (its front edges fall straight, not round towards the face)
    push = .012 * np.clip((82 - a) / 19, 0, 1) * v
    return np.stack([AFT + r * np.cos(az) - push, y, r * np.sin(az)], -1)


def stops(kit):
    """What it is lifted by: the shoulders under their straps and sode, and the back."""
    k = kit.k
    neck = kit.body.bind[B['neck']][:3, 3]
    out = []
    for t, side in (('l', 1), ('r', -1)):
        S = kit.body.bind[B[t + 'UpperArm']][:3, 3]
        out.append(Capsule('chest', neck + np.array([-.030, -.075, .055 * side]) * k, S + np.array([-.012, -.010, -.010 * side]) * k, .108 * k, .102 * k))
    return out


def bones(kit):
    J = place(kit, shikoro_at(np.zeros(3), np.array([1 / ROWS, 4 / ROWS, 1.0])))[[0, 1, 2] if kit.near else [0, 2]]
    out = turnway(kit, [[-1.0, 0, 0]])[0]
    J = J - out * .004
    s = stops(kit)
    c = hang.chain(kit, 'helmet.nape', 'head', J, axis=unit(np.cross(unit(J[1] - J[0]), out)), limits=(5, 6), stops=[s, s], halves=(.20,), pushed=(55, 60), hang=.6)
    kit.chains['nape'] = c
    return c


def shikoro(kit):
    f = lambda u, v: place(kit, shikoro_at(u, v))
    way = head_out(kit, -.40)
    if kit.far:
        return rows(kit, f, way, 1, lambda i: B['head'], 6, 'dense')
    c = bones(kit)
    if kit.crowd:
        return rows(kit, f, way, 1, lambda i: c[0].index, 8, 'dense')
    ride = lambda i: B['head'] if i == 0 else c[0].index if i < 4 else c[1].index
    ms = rows(kit, f, way, ROWS, ride, 51, 'dense', inner='sheet', lining=19, pitch=.024, thick=.0018, sway=lambda v: v * .6, proud=.0030, lap=.10, cord=1.05)
    # its two front edges, bound
    for s in (-1, 1):
        for i in range(ROWS):
            p, n = lay(f, np.full(3, s * .998), np.array([i, i + .5, i + 1.0]) / ROWS, way, (2e-3, 4e-3))
            ms.append(border(tube(p + n * .001, .0024, one(kit, ride(i), 3), 'lacquer', 3, up=n)))
    return ms


def fukigaeshi(kit):
    """The first row's front ends, turned out and back: a small lacquered leaf each with a gilt edge and the wheel."""
    parts = []
    for s in (-1, 1):
        root0, root1 = shikoro_at(s * 1.0, 0.02), shikoro_at(s * 1.0, .30)

        def f(u, v, s=s, root0=root0, root1=root1):
            # u 0 at the shikoro's edge .. 1 its free edge; v 0 up .. 1 down
            u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
            root = root0 + (root1 - root0) * v[..., None]
            long = .056 * (1 - .30 * np.abs(2 * v - 1) ** 3 - .10 * v)
            d = np.stack([.42 - .75 * u, .22 * (1 - v) * u + .04 * u, -s * (.72 + .30 * u)], -1)
            return place(kit, root + d * (long * u)[..., None])
        way = lambda p, s=s: np.broadcast_to(turnway(kit, [[1.0, .1, .35 * s]])[0], p.shape)
        P = Plate(kit, f, np.linspace(0, 1, kit.pick(7, 2, 0))[None], np.linspace(0, 1, kit.pick(8, 2, 0))[:, None], way, B['head'], 'lacquer', thick=.002, inner=True, step=(.02, .02), rims={'top': ('gilt', .0020), 'foot': ('gilt', .0020), 'right': ('gilt', .0020)})
        parts += P.parts
        if kit.near:
            c, nn = lay(f, np.array([.56]), np.array([.50]), way, (.02, .02))
            c, nn = c[0] + nn[0] * .0012, nn[0]
            e1 = unit(np.cross(nn, [0, 1, 0]))
            e2 = np.cross(nn, e1)
            th = np.arange(8) * 2 * np.pi / 8
            ring = np.cos(th)[:, None] * e1 + np.sin(th)[:, None] * e2
            w = one(kit, B['head'], 8)
            parts.append(border(tube(c + ring * .0098, .0013, w, 'gilt', 3, True, up=np.tile(nn, (8, 1)))))
            for i in range(4):
                parts.append(border(tube(np.stack([c - ring[i] * .0098, c + ring[i] * .0098]), .0008, w[:2], 'gilt', 3, up=np.tile(nn, (2, 1)))))
            parts.append(border(ball(c, .0022, w[0], 'gilt', 5, 3)))
    return parts


def hair(kit):
    """The yak hair: broad clumps from the crown behind the keel down over the sides and the back, on the shikoro and a little past its foot, their ends ragged; a few thin
    locks over them. Down to the shikoro it rides the head, then the shikoro's own hinges, so it cannot fall through them."""
    rng = np.random.default_rng(7)
    parts = []
    c = kit.chains.get('nape')
    e, on = 1e-2, .44                                       # (`on`: the share of a lock that lies on the bowl)

    def lock(mid, half, long, lift, cols, m, wave, phase, drift, thin):
        """One clump: round behind from `mid` - `half` to `mid` + `half` at the shikoro (radians), drawn together at the crown."""
        t = np.array(kit.pick([0, .045, .11, .21, .34, .47, .64, .82, 1], [0, .14, .42, 1], [0, .20, 1]))     # (more of it where the bowl is round)
        s = np.linspace(-1, 1, cols)
        P, N = np.empty((m, cols, 3)), np.empty((m, cols, 3))
        strands = .0017 * np.where(np.arange(cols) % 2, -1, 1) if kit.near and cols > 3 else 0.0
        for i, tt in enumerate(t):
            wide = half * np.interp(tt, [0, .12, .45, .8, 1], [1.10, 1.10, 1.04, 1.0, thin])
            a = mid + s * wide + drift * tt + wave * np.sin(tt * 8 + phase) * tt
            hump = np.sqrt(np.clip(1 - s ** 2, 0, 1))
            if tt < on:
                h = np.full(cols, .982 - .95 * (tt / on) ** .9)
                f, x, y = bowl_at, a, h
                out = .0075 * np.clip(tt / .06, .5, 1) + .008 * np.sin(np.pi * np.clip(tt / .5, 0, 1))
                hang_ = np.zeros(cols)
            else:
                v = (tt - on) / (1 - on) * long * np.ones(cols)
                if tt == 1 and kit.near:                    # its ragged end
                    v = v + rng.uniform(-.12, .08, cols)
                f, x, y = shikoro_at, np.clip((a - np.pi) / r_(180 - FROM), -1.03, 1.03), np.minimum(v, 1.0)
                out = .0120 - .002 * smooth(1.0, 1.25, v)
                hang_ = np.maximum(v - 1, 0)
            nn = unit(np.cross(f(x + e, y) - f(x - e, y), f(x, y + e) - f(x, y - e)))
            p = f(x, y)
            nn = np.where((np.einsum('ij,ij->i', nn, p - np.array([0, -.02, 0])) < 0)[:, None], -nn, nn)
            if hang_.any():
                p = p + (shikoro_at(x, np.ones(cols)) - shikoro_at(x, np.full(cols, .94))) / .06 * hang_[:, None] * np.array([.35, 1.15, .35])
            P[i] = p + nn * (out + lift + (.0085 * hump + strands) * np.interp(tt, [0, .2, .9, 1], [.4, 1, .8, .3]))[:, None]
            N[i] = nn
        # (one easy fall from the bowl to the shikoro)
        P[1:-1] = P[1:-1] * .5 + (P[:-2] + P[2:]) * .25 + N[1:-1] * .0036
        W = np.zeros((m, kit.bones))
        if c is None:
            W[:, B['head']] = 1
        else:
            v = np.clip((t - on) / (1 - on) * long, 0, 2) * ROWS
            s1, s2 = smooth(.4, 1.6, v), smooth(3.4, 4.6, v)
            W[:, B['head']], W[:, c[0].index] = 1 - s1, s1 * (1 - s2)
            W[:, c[-1].index] += s1 * s2
        fall = np.repeat(np.clip((t - .55) / .45, 0, 1) ** 1.5, cols)
        parts.append(face_out(sheet(place(kit, P).reshape(-1, 3), m, cols, np.repeat(W, cols, 0), 'tuft', sway=fall * .7), turnway(kit, N).reshape(-1, 3)))

    n = kit.pick(17, 7, 5)
    span = r_(102)
    any_ = lambda x: rng.uniform(-x, x) if kit.near else 0.0
    for i in range(n):
        q = (i + .5) / n * 2 - 1
        lock(np.pi + q * span + any_(.03), span / n * (1.30 + any_(.15)), 1.16 + any_(.10), .0030 * (i % 2) if kit.near else kit.pick(0, .010, .020), kit.pick(7, 3, 2), kit.pick(9, 4, 3), .03 * kit.near, any_(3), any_(.05), kit.pick(.62, .9, 1))
    if kit.near:
        for i in range(4):
            lock(np.pi + rng.uniform(-1, 1) * span * 1.02, rng.uniform(.035, .06), 1.24 + any_(.16), .0075 + any_(.002), 3, 9, .06, any_(3), any_(.12), .15)
        p = place(kit, bowl_at(np.pi, .985) + np.array([.004, .003, 0]))
        parts.append(ball(p, .013, one(kit, B['head'], 1)[0], 'tuft', 8, 4, (1.6, .55, .8)))
    return parts
