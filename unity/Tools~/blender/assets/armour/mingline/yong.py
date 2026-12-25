"""The red kettle helmet of the Ming foot with 勇 on its front (ming-china-armour: blue-studded-coat-red-yong-helmet-soldier-02, red-brimmed-helmet-yong-character-01,
iron-bowl-helmets-red-lacquer-yong-04): the iron hat's bowl, smooth and drawn up to an egg, a modest brim, red lacquer over all of it, a short holder with a red tuft. The character is painted on in
gold with a brush, half the bowl high. The lacquer's uv.y is how far (m) a point is from the brim's edge: the shader wears it there."""
import numpy as np
from core import Mesh, keyed, smooth, unit, weights
from helmet import HEAD, cheek_out as helmet_cheek, lathe, place, turnway
from shapes import ball, face_out, sheet, tube
import hat

TALL, BRIM = .191, .050
MIDDLE, HIGH = .092, .100           # the character's middle over the head's, and its height
ASIDE, WIDE = 62, 1.24              # its strokes are written about their own middle, and stand as broad as the photographs' do
BOLD = 1.55, 2.05                   # a full brush: how much heavier a stroke lies across, and down

# Its strokes as a brush lays them, the reader's right and up: (along, up, half the width) in 920ths of its height; each its own polyline, a corner where two meet.
STROKES = [
    [(-268, 372, 8), (-205, 402, 22), (-95, 432, 19), (20, 455, 20), (105, 452, 26), (180, 415, 12)],            # the top stroke, across
    [(168, 418, 12), (95, 388, 17), (20, 352, 12), (-20, 330, 5)],                                                # and back down
    [(-130, 392, 6), (-85, 362, 17), (-22, 326, 20), (8, 300, 14)],                                              # the dot under it
    [(-300, 262, 10), (-290, 205, 22), (-272, 110, 22), (-250, 22, 23), (-232, -18, 12)],                         # the field's left side
    [(-298, 246, 14), (-185, 292, 21), (-40, 322, 22), (90, 338, 22), (160, 318, 27)],                             # its top, turning down into its right side
    [(158, 326, 22), (180, 268, 28), (168, 165, 26), (150, 75, 25), (138, 18, 16)],
    [(-222, 150, 8), (-150, 168, 16), (-20, 186, 17), (90, 194, 16), (150, 192, 10)],                              # the bar across it
    [(-250, 2, 12), (-140, 16, 20), (0, 34, 21), (90, 42, 20), (142, 38, 14)],                                    # its foot
    [(-28, 318, 14), (-34, 230, 22), (-42, 110, 23), (-52, 0, 22), (-58, -40, 14)],                                # the upright through the middle
    [(-312, -170, 8), (-262, -138, 23), (-150, -96, 21), (-20, -66, 21), (90, -62, 24), (158, -92, 27)],          # 力: across and down
    [(150, -78, 22), (182, -142, 29), (168, -250, 28), (118, -352, 26), (58, -432, 22), (28, -458, 12)],
    [(40, -448, 17), (0, -412, 14), (-46, -362, 3)],                                                              # its hook
    [(-62, -30, 14), (-66, -120, 25), (-104, -232, 27), (-168, -338, 22), (-246, -424, 14), (-296, -462, 3)],     # and the long stroke falling left
]


def profile(kit, y, az):
    r0 = kit.body.head_r
    base = hat.bowl_radius(kit, np.zeros_like(y), az)
    return base * keyed([(-.2, 1.02), (.04, 1.0), (.22, .985), (.40, .925), (.56, .825), (.70, .690), (.82, .530), (.91, .365), (.97, .205), (1.0, .085)], y / (TALL * r0 / .1025), True)


def around(kit, y, az, out=0.0):
    y, az = np.broadcast_arrays(np.asarray(y, float), np.asarray(az, float))
    e = 1e-3
    r = profile(kit, y, az)
    n = unit(np.stack([np.cos(az), -(profile(kit, y + e, az) - profile(kit, y - e, az)) / (2 * e), np.sin(az)], -1))
    return np.stack([r * np.cos(az), y, r * np.sin(az)], -1) + n * np.broadcast_to(out, y.shape)[..., None], n


def on_faces(P, F, y, az, out):
    """Points on the bowl as it is meshed (a coarse one's faces lie inside the round it is cut from): along the level ray from the middle at (y, az), `out` over it."""
    a, b, c = (P[F[:, i]] for i in range(3))
    n = np.cross(b - a, c - a)
    nn = np.maximum(np.einsum('ij,ij->i', n, n), 1e-18)
    got = np.zeros((len(y), 3))
    for i, (h, z) in enumerate(zip(y, az)):
        d, o = np.array([np.cos(z), 0, np.sin(z)]), np.array([0, h, 0])
        down = n @ d
        flat = np.abs(down) < 1e-9
        t = np.einsum('ij,ij->i', n, a - o) / np.where(flat, 1, down)
        p = o + d * t[:, None]
        inside = np.min([np.einsum('ij,ij->i', np.cross(v - u, p - u), n) / nn for u, v in ((a, b), (b, c), (c, a))], 0)
        ok = np.where((t > 0) & (inside > -1e-6) & ~flat)[0]
        j = ok[np.argmax(t[ok])]
        m = n[j] / np.sqrt(nn[j])
        got[i] = p[j] + m * np.sign(m @ d) * out
    return got


def strokes(level):
    """The character as ribbons [(points n x 2, half widths n)], in shares of its height."""
    out = []
    for s in STROKES:
        q = (np.array(s, float) + [ASIDE, 0, 0]) * [WIDE, 1, 1] / 920
        way = np.abs(unit(np.gradient(q[:, :2], axis=0))[:, 1])
        q[:, 2] *= BOLD[0] + (BOLD[1] - BOLD[0]) * smooth(.2, .8, way)
        t = np.linspace(0, 1, len(q))
        n = {'near': 4 * len(q) + 1, 'crowd': 4 if len(q) > 3 else 3}[level]
        at = np.linspace(0, 1, n)
        out.append((np.stack([keyed(np.stack([t, q[:, i]], 1), at, True) for i in range(2)], 1), keyed(np.stack([t, q[:, 2]], 1), at, True)))
    return out


def character(kit, P, F):
    k = kit.body.head_r / .1025
    lift = {'near': .0007, 'crowd': .0032, 'far': .003}[kit.level]
    parts = []
    if kit.far:         # (a few pixels high: a bar with as much gold in it)
        ribbons = [(np.array([[0, .5], [0, .17], [0, -.17], [0, -.5]]), np.full(4, .16))]
    else:
        ribbons = strokes(kit.level)
    for q, w in ribbons:
        d = unit(np.gradient(q, axis=0))
        side = np.stack([-d[:, 1], d[:, 0]], 1) * w[:, None]
        across = (1, -1) if kit.level == 'crowd' else (1, 0, -1)
        pts = np.stack([q + side * a for a in across], 1).reshape(-1, 2) * HIGH * k
        y = MIDDLE * k + pts[:, 1]
        # (the reader's right, before him, is the man's own left: +z)
        az = pts[:, 0] / profile(kit, (np.full(len(y), MIDDLE * k) + y) / 2, np.zeros(len(y)))
        g = on_faces(P, F, y, az, lift)
        n = around(kit, y, az)[1]
        parts.append(face_out(sheet(place(kit, g), len(q), len(across), weights(len(g), HEAD, kit.bones), 'gold_leaf'), turnway(kit, n)))
    return parts


def helmet(kit):
    k = kit.body.head_r / .1025
    W = lambda c: weights(c, HEAD, kit.bones)
    rows, cols = kit.pick((16, 48), (5, 14), (4, 8))
    az = np.arange(cols) * 2 * np.pi / cols
    t = np.linspace(0, 1, rows)[:, None] ** .85
    foot = hat.rim_y(az)
    Y = (foot[None] + (TALL - foot[None]) * t) * k
    p, n = around(kit, Y, np.tile(az, (rows, 1)))
    dome = face_out(sheet(p.reshape(-1, 3), rows, cols, W(rows * cols), 'lacquer_red', wrap=True), n.reshape(-1, 3))
    bowl = dome.copy(place(kit, dome.v))
    bowl.uv = np.stack([bowl.uv[:, 0], np.full(len(bowl.v), .2)], 1)
    parts = [bowl]
    # the brim: out of a small hollow at the bowl's foot, falling a little to a rounded edge
    lay = kit.pick([(0, .006), (.06, .0015), (.35, -.0055), (.70, -.0125), (.97, -.0170), (1.0, -.0180), (1.0, -.0200), (.97, -.0206), (.5, -.0100), (.02, -.0010)], [(0, .003), (1.0, -.019)], [(0, .003), (1.0, -.019)])
    base, _ = around(kit, foot * k, az, -.0005)
    G, U = [], []
    for q, h in lay:
        wave = (.0016 * np.sin(2 * az + 1.9) + .0007 * np.sin(5 * az)) * q if kit.near else 0
        G.append(base + np.stack([np.cos(az) * BRIM * k * q, (h + wave) * k + 0 * az, np.sin(az) * BRIM * k * q], 1))
        U.append(np.stack([az * .15, np.full(cols, (1 - q) * BRIM * k)], 1))
    for a, b, up in ((0, 6, 1.0), (5, 7, 0.0), (6, len(lay), -1.0)) if kit.near else ((0, len(lay), 1.0),):
        n = np.tile(np.stack([np.cos(az) * (1 - abs(up)), np.full(cols, up), np.sin(az) * (1 - abs(up))], 1), (b - a, 1))
        m = face_out(sheet(place(kit, np.concatenate(G[a:b])), b - a, cols, W((b - a) * cols), 'lacquer_red', wrap=True), turnway(kit, n))
        assert len(m.v) == (b - a) * cols
        m.uv = np.concatenate(U[a:b])
        parts.append(m)
    parts += character(kit, dome.v, dome.f)
    # the holder on its point, and the tuft standing in it, bound at its foot and full above
    q = lambda *s: [(y * k, r * k) for y, r in s]
    if not kit.far:
        parts.append(lathe(kit, q((TALL - .010, .030), (TALL - .002, .017), (TALL + .003, .0075), (TALL + .026, .0066), (TALL + .0265, .0085), (TALL + .030, .0085), (TALL + .0305, .0050)) if kit.near else q((TALL - .004, .020), (TALL + .003, .007), (TALL + .030, .007)), kit.pick(16, 5, 0), 'gilt_dull'))
    parts.append(tuft(kit, k))
    if not kit.far:
        parts += hood(kit)
    if kit.near:
        parts += cord(kit)
    return Mesh.join(parts)


def hood(kit):
    """The dark cloth hood he wears under it (photograph 02): from under the brim down over the ears and round the jaw to the throat, only the face out of it."""
    k = kit.body.head_r / .1025
    rows, half = kit.pick((9, 15), (4, 5), (0, 0))
    f = np.linspace(0, 1, rows)[:, None]
    out = []
    for side in (1, -1):
        g = np.linspace(0, 1, half)[None]
        front = keyed([(0, 47), (.25, 48), (.5, 45), (.68, 36), (.82, 20), (.92, 6), (1, 0)], f, True)
        AZ = np.radians(front + (180 - front) * g)
        top = (hat.rim_y(AZ) + .004) * k
        foot = (-.142 + .030 * smooth(np.radians(20), np.radians(110), AZ)) * k
        Y = top + (foot - top) * f
        r = helmet_cheek(kit, np.maximum(Y, -.118 * k), AZ) - kit.pick(.0045, -.0060, 0) * k
        r = r + (.0016 * np.sin(AZ * 9 + Y / k * 60) * np.sin(np.pi * g) if kit.near else 0) * k
        p = np.stack([r * np.cos(AZ), Y, side * r * np.sin(AZ)], -1)
        n = np.stack([np.cos(AZ), 0 * AZ, side * np.sin(AZ)], -1).reshape(-1, 3)
        N = turnway(kit, n)
        P = place(kit, p)
        W = weights(rows * half, HEAD, kit.bones)
        out.append(face_out(sheet(P, rows, half, W, 'cloth_dark'), N))
        if kit.near:        # its turned edge round the face
            e = P.reshape(rows, half, 3)[:, 0]
            out.append(tube(e, .0026, weights(rows, HEAD, kit.bones), 'cloth_dark', 5, up=N.reshape(rows, half, 3)[:, 0]))
    return out


def cord(kit):
    """The red cord over the hood: from under the brim before the ears to a bow under the chin, two loops and two ends of it hanging."""
    k = kit.body.head_r / .1025
    one = lambda n: weights(n, HEAD, kit.bones)
    parts = []
    for s in (1, -1):
        a = np.radians([84, 80, 74, 62, 44, 24, 5])
        y = np.array([.004, -.030, -.062, -.092, -.116, -.130, -.136]) * k
        r = helmet_cheek(kit, np.maximum(y, -.118 * k), a) + .0015 * k
        q = np.stack([r * np.cos(a), y, s * r * np.sin(a)], 1)
        end = q[-1] * [1, 1, 0]
        parts.append(tube(place(kit, q), .0030 * k, one(7), 'cord_red', 5, up=turnway(kit, np.stack([np.cos(a), 0 * a, s * np.sin(a)], 1))))
        for loop, sway in (([(.002, -.002, .004), (.007, -.016, .014), (.008, -.034, .019), (.007, -.042, .013), (.006, -.034, .007), (.004, -.014, .003), (.002, -.002, .002)], .15), ([(.002, -.004, .002), (.008, -.026, .006), (.007, -.052, .010), (.005, -.074, .009)], .3)):
            g = end + np.array(loop) * [1, 1, s] * k
            parts.append(tube(place(kit, g), .0026 * k, one(len(g)), 'cord_red', 5, up=turnway(kit, np.tile([1.0, 0, 0], (len(g), 1))), sway=np.linspace(0, sway, len(g))))
    parts.append(ball(place(kit, [end + np.array([.003, -.003, 0]) * k])[0], .0062 * k, one(1)[0], 'cord_red', 7, 4))
    return parts


def tuft(kit, k):
    n, rows = kit.pick(30, 5, 3), kit.pick(7, 4, 3)
    parts = []
    for i in range(n):
        a = i * (2.39996 if kit.near else 2 * np.pi / n)
        lean = (.35 + .65 * ((i * .618) % 1)) if kit.near else 1.0         # (the hair inside stands straighter)
        t = np.linspace(0, 1, rows)
        out = (.003 + .0300 * lean * np.sin(np.pi * np.clip(t * .86 + .02, 0, 1)) ** .8) * k
        foot = TALL - .004 if kit.far else TALL + .028          # (far off it has no holder drawn)
        y = (foot + (TALL + .028 - foot + .058 + (.010 * np.sin(i * 1.7) if kit.near else 0)) * t) * k
        d, s = np.array([np.cos(a), 0, np.sin(a)]), np.array([-np.sin(a), 0, np.cos(a)])
        mid = d * out[:, None] + np.stack([0 * t, y, 0 * t], 1)
        w = kit.pick(.0130, .040, .048) * k * np.interp(t, [0, .35, .8, 1], [.45, 1, .75, .12])[:, None]
        g = np.stack([mid - s * w / 2, mid + d * .0014 * k, mid + s * w / 2], 1)
        parts.append(face_out(sheet(place(kit, g), rows, 3, weights(3 * rows, HEAD, kit.bones), 'tuft_red', sway=np.repeat(t * .35, 3)), turnway(kit, np.tile(d + [0, .2, 0], (3 * rows, 1)))))
    return Mesh.join(parts)
