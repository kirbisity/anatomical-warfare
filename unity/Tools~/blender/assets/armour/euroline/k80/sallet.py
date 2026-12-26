"""The German sallet: a round skull with a low ridge, a visor over the brow and nose with one long sight between its two lips, two narrow lames and a
short tail behind that lift off the shoulders, and a plume of feathers in a socket at the crown's back."""
import numpy as np
import hang
from core import B, Mesh, apply, keyed, smooth, unit, weights
from hang import Capsule
from plates import border
from shapes import face_out, sheet, studs
from shapes import tube as cord


def tube(*a, **k):
    return border(cord(*a, **k))


r_ = np.radians
CROWN = .131
ROUND = 2.2                       # how round the crown is: 2 a ball
FRONT = [(-.20, .137), (-.09, .1350), (-.050, .1290), (-.02, .1300), (.0, .1310), (.05, .1310)]
SIDE = [(-.20, .128), (-.12, .1190), (-.09, .1115), (-.060, .1035), (-.03, .1030), (0, .1065), (.05, .1075)]
BACK = [(-.210, .275), (-.190, .241), (-.165, .202), (-.14, .168), (-.11, .1385), (-.08, .1245), (-.05, .1205), (-.02, .1235), (.02, .1280), (.05, .1285)]
SIGHT = (.0050, -.0055)           # the sight's lips, off the head's middle
HEAD = .95                         # his whole helmet against the head's own size: as small as the game's head lets it be
SOCKET = (.090, 180.0)            # where the plume stands: a height and an azimuth on the skull


def degrees_round(az):
    return np.degrees(np.abs((np.asarray(az, float) + np.pi) % (2 * np.pi) - np.pi))


def profile(y, az):
    """The skull's radius at a height over the head's middle and an azimuth (m on the standard head)."""
    c, s = np.cos(az), np.abs(np.sin(az))
    d = np.where(c > 0, keyed(FRONT, y, True), keyed(BACK, y, True))
    n = 2.0 + .25 * smooth(-.02, -.09, y)
    r = ((np.abs(c) / d) ** n + (s / keyed(SIDE, y, True)) ** n) ** (-1 / n)
    return r * (1 - np.clip(np.asarray(y, float) / CROWN, 0, 1) ** ROUND) ** (1 / ROUND)


def at(kit, y, az, out=0.0):
    """Points and ways out, in the world."""
    y, az = np.broadcast_arrays(np.asarray(y, float), np.asarray(az, float))
    e = 4e-4
    slope = (profile(np.minimum(y + e, CROWN - 1e-5), az) - profile(y - e, az)) / (2 * e)
    n = unit(np.stack([np.cos(az), -np.clip(slope, -60, 60), np.sin(az)], -1))
    r = profile(y, az)
    p = np.stack([r * np.cos(az), y, r * np.sin(az)], -1) + n * np.broadcast_to(out, y.shape)[..., None]
    M = kit.body.bind[B['head']]
    return apply(M, p.reshape(-1, 3) * kit.body.head_r / .1025 * HEAD).reshape(p.shape), (n.reshape(-1, 3) @ M[:3, :3].T).reshape(p.shape)


def rim(az):
    """The lower edge, off the head's middle: under the nose before, a little lower at the sides, falling to the tail behind."""
    return keyed([(0, -.087), (40, -.089), (75, -.098), (104, -.111), (140, -.116), (180, -.118)], degrees_round(az), True)


def piece(kit, Y, AZ, over, w, zone='steel', inner=False, wrap=False):
    p, n = at(kit, Y, AZ, over)
    rows, cols = p.shape[:2]
    m = sheet(p.reshape(-1, 3), rows, cols, np.tile(w, (rows * cols, 1)), zone, kit.pick(.0018, 0, 0), n.reshape(-1, 3), wrap=wrap, inner=inner and kit.near, inner_zone='steel_dark')
    if kit.near and inner and inner is not True:          # (only so many rows up from its lower edge)
        row = np.repeat(np.arange(rows - 1), (cols if wrap else cols - 1) * 2)
        m = m.keep((m.side == 0) | (np.arange(len(m.f)) < len(m.f) - len(row)) | np.concatenate([np.zeros(len(m.f) - len(row), bool), row < inner]))
    return (m if kit.near else face_out(m, n.reshape(-1, 3))), p, n


def one(kit, i):
    w = np.zeros(kit.bones)
    w[i] = 1
    return w


def many(w, n):
    return np.tile(w, (n, 1))


def ridge(az, y, high=.0085, wide=.034):
    """The low crease down the middle of the skull, one width all the way over the crown, from the sight to the nape."""
    off = profile(y, az) * np.abs(np.sin(az))
    return high * np.clip(1 - off / wide, 0, 1) ** 1.25 * smooth(-.09, -.01, y)


def skull(kit):
    w = one(kit, B['head'])
    half = np.array(kit.pick([0, 8, 22, 40, 60, 80, 100, 118, 136, 152, 164, 173], [0, 35, 75, 115, 150], [0, 45, 100, 140]), float)
    az = r_(np.concatenate([half, [180], 360 - half[:0:-1]]))
    a = degrees_round(az)
    # (before, the skull stops at the brow, under the visor)
    low = np.where(a > 100, rim(az), keyed([(0, .022), (60, .022), (84, .012), (99, -.080), (180, -.080)], a, True)) if kit.near else rim(az)
    # (up the side, then even steps over the round of the crown)
    up, over_ = kit.pick((4, 10), (2, 5), (1, 3))
    turn = np.linspace(np.arcsin((.02 / CROWN) ** (ROUND / 2)), np.pi / 2, over_)
    crown = CROWN * np.sin(turn) ** (2 / ROUND) - 1e-6
    low = np.minimum(low, .019) - kit.pick(0, 0, .024) * (a < 120)
    Y = np.concatenate([low + (.02 - low) * np.arange(up)[:, None] / up, np.repeat(crown[:, None], len(az), 1)])
    m, p, n = piece(kit, Y, np.tile(az, (len(Y), 1)), ridge(az, Y) + kit.pick(0, 0, .010), w, inner=4, wrap=True)
    parts = [m]
    if kit.crowd:
        Z, A = np.meshgrid([.006, -.008], r_(np.linspace(-58, 58, 5)), indexing='ij')
        parts.append(piece(kit, Z, A, .0050 + ridge(A, Z), w, 'cloth_dark')[0])
    if kit.far:
        Z, A = np.meshgrid([.012, -.014], r_(np.linspace(-45, 45, 3)), indexing='ij')
        parts.append(piece(kit, Z, A, .0240, w, 'cloth_dark')[0])
    if not kit.near:
        return parts
    # rolled foot behind the visor, and the row of heads the lining is held by
    j = np.nonzero(a >= 99)[0]
    parts.append(tube(p[0, j], .0022, many(w, len(j)), 'steel', 5, up=n[0, j]))
    q = r_(np.array([112, 126, 140, 154, 168, 192, 206, 220, 234, 248.0]))
    P, N = at(kit, np.full(len(q), -.012), q, .0006)
    parts.append(studs(P, N, .0046, many(w, len(q)), 'gilt', 7, rings=2))
    for s in (-1, 1):                    # the rosettes at the visor's pivots
        P, N = at(kit, np.array([.054]), r_(np.array([99.0 * s])), .0030)
        parts.append(studs(P, N, .0105, w[None], 'gilt', 10, .42, rings=2))
        ring = np.arange(8) * np.pi / 4
        P, N = at(kit, .054 + .0125 * np.sin(ring), r_(99.0 * s) + .125 * np.cos(ring), .0026)
        parts.append(studs(P, N, .0026, many(w, 8), 'steel', 5))
    return parts


def visor(kit):
    """From ear to ear: a scalloped upper edge on the skull, the sight, and the plate over the nose standing a little out under it."""
    if not kit.near:
        return []
    w = one(kit, B['head'])
    half = np.array([0, 6, 13, 24, 36, 48, 58, 65, 74, 84, 94, 104], float)
    deg = np.concatenate([-half[:0:-1], half])
    az, a, c = r_(deg), np.abs(deg), len(deg)
    top = keyed([(0, .071), (10, .067), (28, .061), (48, .058), (66, .059), (84, .065), (97, .069), (104, .065)], a, True)
    Y = SIGHT[0] + (top - SIGHT[0]) * np.array([0, .10, .36, .68, 1])[:, None]
    over = .0022 + ridge(az, Y) + np.array([.0026, .0006, 0, 0, 0])[:, None] * (1 - smooth(60, 72, a))
    m, p, n = piece(kit, Y, np.tile(az, (5, 1)), over, w)
    parts = [m, tube(p[-1], .0013, many(w, c), 'steel', 3, up=n[-1]), tube(p[0], .0026, many(w, c), 'steel', 4, up=n[0])]
    Z, A = np.meshgrid([.013, -.013], r_(np.linspace(-66, 66, 9)), indexing='ij')
    parts.append(piece(kit, Z, A, -.0015, w, 'steel_dark')[0])          # (nothing is seen in the sight but the dark)
    foot = rim(az) + .008 * smooth(92, 104, a) ** 2      # (its hind corner cut round)
    low = SIGHT[1] + (SIGHT[0] - SIGHT[1]) * smooth(60, 66, a)
    f = np.array([0, .10, .35, .65, .90, 1])[:, None]
    lip = .0030 + np.array([.0060, .0026, .0006, .0006, .0030, .0052])[:, None] * np.where(f > .7, 1 - smooth(60, 72, a), 1)
    prow = .0080 * np.clip(1 - a / 13, 0, 1) ** 1.2
    m, p, n = piece(kit, foot + (low - foot) * f, np.tile(az, (6, 1)), .0024 + lip + prow, w, inner=True)
    parts += [m, tube(p[0], .0026, many(w, c), 'steel', 5, up=n[0]), tube(p[-1], .0021, many(w, c), 'steel', 4, up=n[-1])]
    parts += [tube(p[:, e], .0014, many(w, 6), 'steel', 3, up=n[:, e]) for e in (0, -1)]
    q = r_(np.array([-88, -58, -30, 30, 58, 88.0]))
    P, N = at(kit, rim(q) + .013, q, .0052)
    return parts + [studs(P, N, .0034, many(w, 6), 'gilt', 6)]


def shoulders(kit):
    """The upper back and the collar's back, as what the tail comes to rest on."""
    k = kit.k
    return [Capsule('chest', np.array([-.075, 1.380, -.112]) * k, np.array([-.075, 1.380, .112]) * k, .101 * k, .101 * k)]


def tail(kit):
    M, h = kit.body.bind[B['head']], kit.body.head_r / .1025 * HEAD
    bone = B['head']
    if not kit.far:
        J, F = (apply(M, np.array(q) * h) for q in ((-.118, -.092, 0), (-.246, -.204, 0)))
        bone = hang.chain(kit, 'helmet.tail', 'head', [J, F], axis=[0, 0, -1], limits=(0,), stops=[shoulders(kit)], halves=(.13,), pushed=78, hang=0.0)[0].index
    w = one(kit, bone)
    parts = []
    lames = kit.pick([(-.106, -.138, .0030, 109), (-.128, -.161, .0056, 109), (-.151, -.206, .0082, 109)], [(-.106, -.204, .004, 118)], [(-.110, -.204, .002, 118)])
    for i, (y0, y1, over, start) in enumerate(lames):
        c, last = kit.pick(13, 7, 3), i == len(lames) - 1
        u = np.linspace(-1, 1, c)
        az = np.pi + u * r_(180 - start)
        up = np.abs(u) ** 1.7
        top, foot = y0 + (.010 if i == 0 else .020) * up, y1 + kit.pick((.026, .040, .080)[i], .080, .074) * up
        Y = top + (foot - top) * np.linspace(0, 1, kit.pick(4 if last else 3, 2, 2))[:, None]
        m, p, n = piece(kit, Y, np.tile(az, (len(Y), 1)), over + ridge(az, 0 * Y - .04, .003), w, inner=last)
        parts.append(m)
        if kit.near:
            parts.append(tube(p[-1], .0026 if last else .0012, many(w, c), 'steel', 5 if last else 4, up=n[-1]))
            q = np.pi + np.array([-.80, 0, .80]) * r_(180 - start)
            P, N = at(kit, np.interp([-.80, 0, .80], u, (top + foot) / 2), q, over + .0006)
            parts.append(studs(P, N, .0036, many(w, 3), 'gilt', 6))
    return parts


def plume(kit, foot=None, way=None, name='helmet.plume'):
    """Ostrich feathers in a small brass socket: up from the crown's back, over, and falling behind. `foot`, `way`: another place for them on the head, in the world, and the way out there."""
    P, N = at(kit, np.array([SOCKET[0]]), r_(np.array([SOCKET[1]]))) if foot is None else (np.array([foot]), np.array([way]))
    M, k = kit.body.bind[B['head']], kit.body.head_r / .1025 * HEAD
    fwd, up, across = M[:3, 0], M[:3, 1], M[:3, 2]
    base = P[0] + N[0] * .004
    head = one(kit, B['head'])
    if kit.far:
        q = P[0] + (np.array([[0, .01, -.012], [0, .01, .012], [-.06, .20, .045], [-.06, .20, -.045], [-.21, .16, 0]]) * k) @ M[:3, :3].T
        return [Mesh(q, [[0, 1, 2], [0, 2, 3], [3, 2, 4]], many(head, 5), 'tuft').named(name)]
    parts, chain = [], []
    if kit.near:
        line = np.array([base, base + (up * .085 - fwd * .025) * k, base + (up * .165 - fwd * .110) * k])
        chain = hang.chain(kit, name, 'head', line, limits=(9, 14), hang=(.35, .5))
        s = np.array([base - N[0] * .006, base + up * .010 * k, base + up * .018 * k])
        parts.append(tube(s, np.array([.0110, .0085, .0095]) * k, many(head, 3), 'gilt', 7).named(name))
    for lean, size, back in ([(.10, 1.10, .004), (.62, .92, -.008), (-.62, .95, -.004), (-.16, .74, -.020)] if kit.near else [(0, 1.0, 0)]):
        t = np.linspace(0, 1, kit.pick(12, 6, 0))
        # its stem from the side: up, over, down behind
        x = -(.004 + .030 * t + .195 * t ** 1.9) * size + back
        y = (.007 + .195 * np.sin(t * 2.25) * (1 - .10 * t)) * size
        z = lean * (.10 * t + .02 * t ** 2) * size
        stem = base + (fwd * x[:, None] + up * y[:, None] + across * z[:, None]) * k
        d = unit(np.gradient(stem, axis=0))
        wide = across * np.cos(lean * .9) - up * np.sin(lean * .9)
        wide = unit(wide - d * (d @ wide)[:, None])
        n = np.cross(wide, d)
        n = n * np.where(n @ up < 0, -1, 1)[:, None] if lean == 0 else n * np.sign((n @ up).mean())
        half = keyed([(0, .019), (.12, .038), (.45, .060), (.75, .062), (.93, .048), (1, .018)], t, True) * size * k
        sway = t ** 1.5
        along = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(stem, axis=0), axis=1))])
        if kit.near:
            quill(kit, parts, stem, d, wide, n, half, along, chain, sway, seed=int(lean * 10), name=name)
            continue
        g = np.stack([stem + wide * (c * half)[:, None] - n * (c ** 2 * half * .75)[:, None] + d * (abs(c) * half * .35)[:, None] for c in (-1, 0, 1)], 1).reshape(-1, 3)
        parts.append(face_out(sheet(g, len(t), 3, many(head, len(g)), 'tuft', sway=np.repeat(sway, 3)), np.repeat(n, 3, 0)).named(name))
    return parts


def quill(kit, parts, stem, d, wide, n, half, along, chain, sway, seed, name='helmet.plume'):
    """One feather close to: its vane as curled barbs, each a tapered leaf swept to the tip and drooping, over one another from the root up."""
    rng = np.random.default_rng(7 + seed)
    count = 11
    V, F, S, A, N = [], [], [], [], []
    at = lambda x, q: np.stack([np.interp(q, np.linspace(0, 1, len(x)), x[:, i]) for i in range(x.shape[1])], -1)
    one_ = lambda x, q: np.interp(q, np.linspace(0, 1, len(x)), x)
    for i in range(count):
        for s in (-1, 1):
            q = min(1.0, (i + .5 + .25 * s) / count)
            h = one_(half, q) * rng.uniform(.80, 1.16) * (1.06 if i % 2 else .94)
            broad = .80 * along[-1] / count * rng.uniform(.95, 1.2)
            m = len(V)
            # (out from the stem, over and down, its end curling in and on towards the tip)
            for x, drop, sweep, size in ((0, 0, 0, 1.0), (.56, .05, .22, 1.10), (.93, .38, .55, .66), (.96, .92, .98, .06)):
                qq = min(1.0, q + sweep * h / along[-1] * .35)
                c, dd, w, nn = at(stem, qq), at(d, qq), at(wide, qq), at(n, qq)
                mid = c + w * s * h * x - nn * h * drop + dd * h * sweep * .65
                for e in (-1, 1):
                    V.append(mid + dd * e * broad * size + nn * .0010 * s * e)
                    S.append(one_(sway, q))
                    A.append(one_(along, q))
                    N.append(unit(nn * (1 - .75 * drop) + w * s * (.25 + .9 * drop)))
            F += [f for j in range(0, 6, 2) for f in ([m + j, m + j + 1, m + j + 2], [m + j + 1, m + j + 3, m + j + 2])]
    V, N = np.array(V), np.array(N)
    W = hang.share_out(chain, many(one(kit, B['head']), len(V)), np.array(A), .025)
    m = face_out(Mesh(V, F, W, 'tuft', np.stack([np.array(A), np.array(S)], 1), np.array(S)), N).named(name)
    parts += [m, Mesh(V - N * .0006, m.f[:, ::-1], W, 'tuft', m.uv, m.sway, np.ones(len(m.f), int), name)]


def build(kit):
    named = lambda ms, n: [m.named(n) for m in ms]
    return Mesh.join(named(skull(kit), 'helmet.bowl') + named(visor(kit), 'helmet.visor') + named(tail(kit), 'helmet.nape') + plume(kit))
