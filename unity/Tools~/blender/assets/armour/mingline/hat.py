"""The kettle helmet of the Ming foot (铁斗笠盔 as the photographs 35 to 39 have it): a tall bowl of plates under riveted strips, a little cap with
a tube for the plume, a flat brim falling a little. Rigid with the head. Under it a black head-cloth and the chin cord. `zone`: iron, or the
musketeer's brown lacquer."""
import numpy as np
from core import Mesh, keyed, smooth, unit, weights
from helmet import HEAD, lathe, place, turnway
from shapes import ball, face_out, sheet, studs, tube

TALL = .186                      # the bowl's top over the head's middle (m on r = .1025)
BRIM = .067                      # how far the brim stands out


def rim_y(az):
    # (over the brow, the eyes free under the brim: photograph 02)
    return .0215 + .0095 * np.cos(az)


def bowl_radius(kit, y, az):
    r0 = kit.body.head_r
    keys = np.linspace(0, np.pi, 9)
    row = {q: k for q, k in kit.body.helm_head['rows']}
    a = np.abs((np.asarray(az, float) + np.pi) % (2 * np.pi) - np.pi)
    oval = np.maximum(np.interp(a, keys, row[.2]), np.interp(a, keys, row[.3])) * r0 + .0165
    # (rounder than the head: a hat's bowl stands off the temples)
    oval = np.maximum(oval, oval * .45 + .112 * kit.k * .55)
    return oval * keyed([(-.2, 1.02), (.06, 1.0), (.30, .985), (.50, .925), (.66, .835), (.80, .70), (.90, .545), (.96, .40), (1.0, .27)], np.asarray(y, float) / (TALL * r0 / .1025), True)


def around(kit, y, az, out=0.0):
    y, az = np.broadcast_arrays(np.asarray(y, float), np.asarray(az, float))
    r = bowl_radius(kit, y, az)
    # (hammered by hand and knocked about)
    dent = .0013 * np.sin(3 * az + 40 * y) * np.sin(2 * az + 1.3) + .0008 * np.sin(5 * az + 70 * y + 2)
    for a0, y0, deep in ((2.1, .075, .0042), (-.9, .110, .0034), (.6, .045, .0026)):
        dent = dent - deep * np.exp(-(((az - a0 + np.pi) % (2 * np.pi) - np.pi) / .17) ** 2 - ((y - y0) / .015) ** 2)
    r = r + (dent if kit.near else 0) * np.clip(1.2 - y / (.17 * kit.k), 0, 1)
    e = 1e-3
    slope = (bowl_radius(kit, y + e, az) - bowl_radius(kit, y - e, az)) / (2 * e)
    n = unit(np.stack([np.cos(az), -slope, np.sin(az)], -1))
    return np.stack([r * np.cos(az), y, r * np.sin(az)], -1) + n * np.broadcast_to(out, y.shape)[..., None], n


def bowl(kit, zone):
    k = kit.body.head_r / .1025
    W = lambda c: weights(c, HEAD, kit.bones)
    rows, cols = kit.pick((12, 36), (5, 12), (3, 7))
    az = np.arange(cols) * 2 * np.pi / cols
    t = np.linspace(0, 1, rows)[:, None] ** .85
    Y = (rim_y(az)[None] + (TALL - rim_y(az)[None]) * t) * k
    p, n = around(kit, Y, np.tile(az, (rows, 1)))
    parts = [face_out(sheet(place(kit, p), rows, cols, W(rows * cols), zone, wrap=True), turnway(kit, n))]
    # the brim: from under the bowl's foot out and down, flat, its edge turned over; its under side in shade
    lay = kit.pick([(0, .004), (.10, .0005), (.45, -.006), (.80, -.013), (1.0, -.0176), (1.0, -.0196), (.5, -.0085), (.02, -.0015)], [(0, .003), (1.0, -.018)], [(0, .003), (1.0, -.018)])
    G, N = [], []
    foot, _ = around(kit, rim_y(az) * k, az, -.0005)
    for i, (q, h) in enumerate(lay):
        # (a hand's own work: not quite true)
        wave = (.0030 * np.sin(2 * az + .7) + .0016 * np.sin(5 * az + 2)) * q if kit.near else 0
        out = np.stack([np.cos(az), 0 * az, np.sin(az)], 1) * (BRIM * k * q)
        G.append(foot + out + np.stack([0 * az, (h + wave) * k + 0 * az, 0 * az], 1))
        N.append(np.tile([0, 1.0 if i < 5 else -1.0, 0], (cols, 1)))
    # (its upper and its under side apart, a round rim between them: one sheet folded over so sharply was lit by turns as the one and the other, a row of teeth)
    G = np.array(G)
    for r in ((0, 5), (5, len(lay))) if kit.near else ((0, len(lay)),):
        parts.append(face_out(sheet(place(kit, np.concatenate(G[r[0]:r[1]]).reshape(r[1] - r[0], cols, 3)), r[1] - r[0], cols, W((r[1] - r[0]) * cols), zone, wrap=True), turnway(kit, np.concatenate(N[r[0]:r[1]]))))
    if kit.near:
        parts.append(tube(place(kit, (G[4] + G[5]) / 2), .0019 * k, W(cols), zone, 6, True))
    if kit.far:
        return parts
    # the cap over the plates' tops, and the tube the plume stands in
    q = lambda *p: [(y * k, r * k) for y, r in p]
    if kit.near:
        parts.append(lathe(kit, q((TALL - .017, .057), (TALL - .012, .056), (TALL - .001, .036), (TALL + .004, .0135), (TALL + .0045, .0075), (TALL + .008, .0062), (TALL + .054, .0056), (TALL + .0545, .0040), (TALL + .050, .0036)), 18, zone))
    else:
        parts.append(lathe(kit, q((TALL - .004, .032), (TALL + .004, .007), (TALL + .054, .006)), 5, zone))
        return parts
    # its strips: broad with a rib before and behind, plain at the sides, a rivet either side in pairs; rivets all round the foot
    heads_, ways = [], []
    for j, a in enumerate(np.radians([0, 90, 180, 270])):
        y = np.linspace(rim_y(a) + .002, TALL - .014, 13) * k
        p, n = around(kit, y, np.full(13, a))
        si = np.array([-np.sin(a), 0, np.cos(a)])
        w = keyed([(0, .0145), (.75, .0115), (1, .0070)], np.linspace(0, 1, 13))[:, None] * k * (1 if j % 2 == 0 else .55)
        edge = (1 + .10 * np.sin(np.arange(13) * 2.1))[:, None]        # (cut in a slow wave)
        g = np.stack([p - si * w * edge - n * .001, p - si * w * edge * .96 + n * .0016, p + n * (.0032 if j % 2 == 0 else .0024), p + si * w * edge * .96 + n * .0016, p + si * w * edge - n * .001], 1)
        parts.append(face_out(sheet(place(kit, g), 13, 5, W(65), zone), turnway(kit, np.repeat(n, 5, 0))))
        for s in (-1, 1):
            at = [1, 5, 9]
            heads_.append(p[at] + si * s * w[at] * (.62 if j % 2 == 0 else 1.9) + n[at] * .0014)
            ways.append(n[at])
    a = np.linspace(0, 2 * np.pi, 20, endpoint=False) + .16
    p, n = around(kit, (rim_y(a) + .010) * k, a, .0004)
    heads_.append(p)
    ways.append(n)
    P, N = np.concatenate(heads_), np.concatenate(ways)
    parts.append(studs(place(kit, P), turnway(kit, N), .0036 * k, W(len(P)), zone, 6))
    return parts


def cap(kit):
    """The black head-cloth under the brim: closes the bowl's mouth round the head, tied behind."""
    k = kit.body.head_r / .1025
    r0 = kit.body.head_r
    cols = kit.pick(24, 8, 0)
    az = np.arange(cols) * 2 * np.pi / cols
    keys = np.linspace(0, np.pi, 9)
    a = np.abs((az + np.pi) % (2 * np.pi) - np.pi)
    rows = np.array([[q] + list(v) for q, v in kit.body.helm_head['rows']])
    skull = lambda y: np.array([np.interp(b, keys, [np.interp(y / r0, rows[:, 0], rows[:, i + 1]) for i in range(9)]) for b in a]) * r0
    low = (.027 - .057 * smooth(np.radians(45), np.radians(100), a)) * k      # (over the brow before, down behind the ears)
    G = []
    for t in kit.pick((1.0, .6, .25, 0.0), (1.0, 0.0), None):
        y = low + (.030 * k - low) * t
        r = np.array([skull(v)[i] for i, v in enumerate(y)]) + .0065 + .002 * (1 - t)
        G.append(np.stack([r * np.cos(az), y, r * np.sin(az)], 1))
    G = np.array(G)
    n = np.tile(np.stack([np.cos(az), 0 * az, np.sin(az)], 1), (len(G), 1))
    return face_out(sheet(place(kit, G), len(G), cols, weights(len(G) * cols, HEAD, kit.bones), 'black', wrap=True), turnway(kit, n))


def band(kit):
    """Where a neck curtain hangs under this hat: a band of its cloth from the bowl's foot down over the curtain's top, all round but the face, so nobody sees in between the two."""
    import helmet
    k = kit.body.head_r / .1025
    rows, cols = kit.pick((5, 45), (2, 9), None)
    az = np.linspace(np.radians(46), np.radians(314), cols)
    a = (az + np.pi) % (2 * np.pi) - np.pi
    low, high = (helmet.rim_y(a) - .013) * k, (rim_y(a) + .004) * k
    r0, r1 = helmet.bowl_radius(kit, helmet.rim_y(a) * k, a) + .0052 * k, bowl_radius(kit, high, a) - .0012 * k
    t = np.linspace(0, 1, rows)[:, None]
    r = r0 + (r1 - r0) * t
    g = np.stack([r * np.cos(az), low + (high - low) * t, r * np.sin(az)], -1)
    n = np.tile(np.stack([np.cos(az), 0 * az, np.sin(az)], 1), (rows, 1))
    W = weights(rows * cols, HEAD, kit.bones)
    m = face_out(sheet(place(kit, g), rows, cols, W, 'cloth'), turnway(kit, n))
    if not kit.near:
        return m
    i = m.copy(m.v - turnway(kit, n) * .0012)
    i.f, i.side, i.zone = m.f[:, ::-1], np.ones(len(m.f), int), np.array(['cloth_dark'] * len(m.f), dtype=object)
    return Mesh.join([m, i, tube(place(kit, g[0]), .0016, W[:cols], 'cloth_dark', 4, up=turnway(kit, n[:cols]))])


def cord(kit):
    """The chin cord, from under the brim before the ears to a knot under the jaw."""
    k = kit.body.head_r / .1025
    parts = []
    for s in (1, -1):
        path = place(kit, np.array([[.012, .010, .093 * s], [.020, -.040, .090 * s], [.034, -.082, .076 * s], [.050, -.112, .046 * s], [.058, -.122, .004 * s]]) * k)
        parts.append(tube(path, .0030, weights(5, HEAD, kit.bones), 'black', 4, up=turnway(kit, np.tile([.3, 0, s], (5, 1)))))
    knot = place(kit, np.array([[.060, -.124, 0]]) * k)
    parts.append(ball(knot[0], .0065, weights(1, HEAD, kit.bones)[0], 'black', 6, 3))
    return parts


def wrap(kit):
    """The garrison's head-cloth: linen wound round the head, higher behind, its end tucked over the brow. No iron."""
    k = kit.body.head_r / .1025
    r0 = kit.body.head_r
    cols = kit.pick(28, 9, 6)
    az = np.arange(cols) * 2 * np.pi / cols
    rows = np.array([[q] + list(v) for q, v in kit.body.helm_head['rows']])
    keys = np.linspace(0, np.pi, 9)
    a = np.abs((az + np.pi) % (2 * np.pi) - np.pi)
    crown = kit.body.helm_head['crown'] * r0

    def skull(y):
        col = np.array([np.interp(np.clip(v / r0, rows[0, 0], rows[-1, 0]), rows[:, 0], rows[:, j + 1]) for v in y for j in range(9)]).reshape(len(y), 9)
        return np.array([np.interp(b, keys, c) for b, c in zip(a, col)]) * r0
    low = (.026 - .034 * smooth(np.radians(50), np.radians(120), a)) * k
    high = crown + .018 * k
    G = []
    for i, t in enumerate(kit.pick((0, .02, .18, .32, .34, .48, .60, .62, .74, .86, .95, 1.0), (0, .4, .75, 1.0), (0, .55, 1.0))):
        y = low + (high - low) * t
        dome = np.sqrt(np.clip(1 - (t / 1.005) ** 2.6, 0, 1))
        band = (.0045 if i in (1, 2, 3, 5, 6) else .0015) if kit.near else .004
        turn = .0030 * np.sin(az * 3 + i * 1.9) + .0018 * np.sin(az * 7 + i) if kit.near else 0
        r = np.maximum(skull(np.minimum(y, .30 * r0)), 0) * (.01 + .99 * dome) + (.0095 + band + turn) * (.02 + .98 * dome)
        G.append(np.stack([r * np.cos(az), y + (.004 * np.sin(az * 2 + i) * k if kit.near and 0 < i < 9 else 0), r * np.sin(az)], 1))
    G = np.array(G)
    c = G.mean(1, keepdims=True) - [0, .02, 0]
    m = face_out(sheet(place(kit, G), len(G), cols, weights(len(G) * cols, HEAD, kit.bones), 'patch', wrap=True), turnway(kit, unit(G - c).reshape(-1, 3)))
    parts = [m]
    if kit.near:                      # its tail, tied at the nape
        for s in (1, -1):
            t = np.linspace(0, 1, 5)
            p = np.stack([-.108 - .012 * np.sin(t * 2.5), .012 - .085 * t, s * (.006 + .030 * t)], 1) * k
            w = np.array([.007, .011, .014, .015, .011])[:, None] * k
            g = np.stack([p - [0, 0, 1] * w, p + [-.002, 0, 0], p + [0, 0, 1] * w], 1)
            q = face_out(sheet(place(kit, g), 5, 3, weights(15, HEAD, kit.bones), 'patch', sway=np.repeat(t, 3)), turnway(kit, np.tile([-1.0, 0, 0], (15, 1))))
            b = q.copy(q.v + turnway(kit, [[1.0, 0, 0]]) * .0015)
            b.f, b.side = q.f[:, ::-1], np.ones(len(q.f), int)
            parts += [q, b]
        parts.append(ball(place(kit, np.array([[-.110, .014, 0]]) * k)[0], .011 * k, weights(1, HEAD, kit.bones)[0], 'patch', 7, 4))
    return parts
