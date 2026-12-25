"""The helmet (高顶盔 with a cloth 顿项): a tall steel bowl of four plates under riveted strips, a small peak over the brow, a stepped neck and a
spike with its red tuft and a short pennant; under it two studded cheek guards and a flared neck guard, each hung from the rim."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, unit, weights
import hang
from hang import Capsule
from shapes import ball, face_out, resample, sheet, studs, tube

HEAD = {'head': 1}


def rim_y(az):
    """The rim's height off the head's middle (m on r = .1025): over the brows in front, a finger lower behind."""
    return .013 + .012 * np.cos(az)


def bowl_radius(kit, y, az):
    """The bowl's outline: an egg on the head's own oval, 11-14 mm over it for the lining, drawn up to the neck of the finial."""
    r0 = kit.body.head_r
    keys = np.linspace(0, np.pi, 9)
    row = {q: k for q, k in kit.body.helm_head['rows']}
    a = np.abs((np.asarray(az, float) + np.pi) % (2 * np.pi) - np.pi)
    oval = np.maximum(np.interp(a, keys, row[.2]), np.interp(a, keys, row[.3])) * r0 + .0135
    oval = np.maximum(oval, .099 * kit.k)
    h = np.asarray(y, float) / (.184 * r0 / .1025)
    return oval * keyed([(-.2, 1.0), (.05, 1.0), (.25, 1.0), (.45, .965), (.62, .885), (.76, .755), (.88, .565), (.96, .37), (1.0, .23)], h, True)


def place(kit, p, bone='head'):
    return apply(kit.body.bind[B['head']], np.asarray(p, float).reshape(-1, 3))


def turnway(kit, n):
    return np.asarray(n, float).reshape(-1, 3) @ kit.body.bind[B['head']][:3, :3].T


def around(kit, y, az, out=0.0):
    y, az = np.broadcast_arrays(np.asarray(y, float), np.asarray(az, float))
    r = bowl_radius(kit, y, az)
    e = 1e-3
    slope = (bowl_radius(kit, y + e, az) - bowl_radius(kit, y - e, az)) / (2 * e)
    n = unit(np.stack([np.cos(az), -slope, np.sin(az)], -1))
    return np.stack([r * np.cos(az), y, r * np.sin(az)], -1) + n * np.broadcast_to(out, y.shape)[..., None], n


def build(kit):
    return Mesh.join([Mesh.join(bowl(kit) + finial(kit)).named('helmet.bowl'), plume(kit, kit.body.head_r / .1025)] + guards(kit))


def bowl(kit):
    k = kit.body.head_r / .1025
    rows, cols = kit.pick((13, 36), (6, 10), (3, 6))
    az = np.arange(cols) * 2 * np.pi / cols
    t = np.linspace(0, 1, rows)[:, None] ** .9
    Y = (rim_y(az)[None] + (.184 - rim_y(az)[None]) * t) * k
    p, n = around(kit, Y, np.tile(az, (rows, 1)))
    W = lambda c: weights(c, HEAD, kit.bones)
    parts = [face_out(sheet(place(kit, p), rows, cols, W(rows * cols), 'steel', wrap=True), turnway(kit, n))]
    # the peak: a short plate out over the brow
    c = kit.pick(17, 6, 4)
    a = np.linspace(-1, 1, c) * np.radians(50)
    f = np.array(kit.pick([0, .45, 1.0, 1.0, .02], [0, 1.0], [0, 1.0]))
    lay = []
    for i, q in enumerate(f):
        reach = .034 * k * np.cos(a / np.radians(50) * np.pi / 2) ** .55 * q
        b, _ = around(kit, (rim_y(a) + .007) * k, a, -.001)
        lay.append(b + np.stack([np.cos(a) * reach, -.22 * reach - (.0026 if i >= 3 else 0), np.sin(a) * reach], -1))
    lay = np.array(lay)
    m = sheet(place(kit, lay), len(f), c, W(len(f) * c), 'steel')
    parts.append(face_out(m, np.tile(turnway(kit, [0, 1, 0]), (len(m.v), 1)) if not kit.near else turnway(kit, np.repeat([[0, 1, 0], [0, 1, 0], [.6, .3, 0], [.6, -.5, 0], [0, -1, 0]], c, 0))))
    if kit.far:
        return parts
    # the band round the foot, and what hangs from under it
    c = kit.pick(36, 10, 0)
    a = np.arange(c) * 2 * np.pi / c
    lay = kit.pick([(-.003, .0), (-.003, .0028), (.013, .0028), (.0145, .0005)], [(-.003, .0022), (.013, .0022)], None)
    g, n = zip(*[around(kit, (rim_y(a) + h) * k, a, o) for h, o in lay])
    parts.append(face_out(sheet(place(kit, np.array(g)), len(lay), c, W(len(lay) * c), 'cloth_dark', wrap=True), turnway(kit, np.array(n))))
    if not kit.near:
        return parts
    a = np.linspace(0, 2 * np.pi, 22, endpoint=False) + .14
    q, n = around(kit, (rim_y(a) + .0055) * k, a, .0026)
    parts.append(studs(place(kit, q), turnway(kit, n), .0040 * k, W(len(a)), 'stud'))
    # four strips over the plates' seams, a rib down each: front, back, sides
    for a in np.radians([0, 90, 180, 270]):
        y = np.linspace(rim_y(a) + .014, .181, 15) * k
        q, n = around(kit, y, np.full(15, a), .0)
        si = np.array([-np.sin(a), 0, np.cos(a)])
        w = keyed([(0, .0066), (.8, .0052), (1, .0030)], np.linspace(0, 1, 15))[:, None] * k
        g = np.stack([q - si * w - n * .001, q - si * w * .7 + n * .0018, q + n * .0040, q + si * w * .7 + n * .0018, q + si * w - n * .001], 1)
        parts.append(face_out(sheet(place(kit, g), 15, 5, W(75), 'steel'), turnway(kit, np.repeat(n, 5, 0))))
        pick = [1, 5, 9]
        for s in (-1, 1):
            parts.append(studs(place(kit, q[pick] + si * s * .011 * k + n[pick] * .0004), turnway(kit, n[pick]), .0022 * k, W(3), 'steel', 5))
    return parts


def lathe(kit, prof, sides, zone, at=(0, 0, 0), lean=0.0):
    th = np.arange(sides) * 2 * np.pi / sides
    g = np.stack([np.stack([r * np.cos(th), np.full(sides, y), r * np.sin(th)], 1) for y, r in prof])
    d = np.gradient(np.array([[r, y] for y, r in prof], float), axis=0)
    n = np.stack([np.stack([e[1] * np.cos(th), np.full(sides, -e[0]), e[1] * np.sin(th)], 1) for e in d])
    return face_out(sheet(place(kit, g + np.asarray(at)), len(prof), sides, weights(len(prof) * sides, HEAD, kit.bones), zone, wrap=True), turnway(kit, unit(n)))


SPIKE = .312                     # the spike's top over the head's middle (m on r = .1025)


def finial(kit):
    k = kit.body.head_r / .1025
    sides = kit.pick(18, 6, 4)
    q = lambda *p: [(y * k, r * k) for y, r in p]
    if not kit.near:
        parts = [lathe(kit, q((.168, .034), (.204, .026), (.212, .005), (SPIKE, .003)), sides, 'steel')]
    else:
        parts = [lathe(kit, q((.170, .031), (.176, .038), (.182, .040), (.190, .036), (.199, .031), (.206, .032), (.211, .029), (.214, .016), (.219, .0085), (.227, .0062), (.258, .0052), (.260, .0076), (.264, .0076),
                                      (.266, .0050), (.296, .0046), (.304, .0062), (SPIKE + .004, .0052), (SPIKE + .016, .0036), (SPIKE + .034, .0004)), sides, 'steel')]
    return parts


def plume(kit, k):
    """The red tuft under the spike's point and the short pennant: two stiff segments that only lean."""
    bind = kit.body.bind[B['head']]
    J = apply(bind, np.array([[0, .304, 0], [-.022, .268, 0], [-.036, .234, 0]]) * k)
    c = hang.chain(kit, 'helmet.plume', 'head', J, limits=(40,), hang=.25) if kit.near else None
    parts = []
    rng = np.random.default_rng(3)
    # the tuft: hanks of horsehair falling round the spike, each a flat tapered lock
    n = kit.pick(18, 4, 2)
    for i in range(n):
        a = i * 2 * np.pi / n + rng.uniform(-.1, .1)
        long = (.050 + rng.uniform(-.008, .010)) * k
        wide = kit.pick(.0075, .020, .024) * k
        t = np.linspace(0, 1, kit.pick(5, 3, 2))
        out = (.008 + .021 * np.sin(np.minimum(t * 2.0, 1.9)) + .002 * rng.uniform(-1, 1) * t) * k
        y = .306 * k - long * t ** 1.25
        d, s = np.array([np.cos(a), 0, np.sin(a)]), np.array([-np.sin(a), 0, np.cos(a)])
        mid = d * out[:, None] + np.stack([0 * t - .006 * k * t, y, 0 * t], 1)
        w = wide * np.array([.5, 1, 1.05, .9, .35])[:len(t)] if kit.near else wide * np.linspace(.7, .8, len(t))
        g = np.stack([mid - s * w[:, None] / 2, mid + d * .0018 * k, mid + s * w[:, None] / 2], 1)
        p = place(kit, g)
        fall = np.repeat(t, 3)
        W = weights(len(p), HEAD, kit.bones)
        if c:
            W = hang.share_out(c, W, fall * long - .010 * k, .012 * k)
        parts.append(face_out(sheet(p, len(t), 3, W, 'tuft', sway=fall), turnway(kit, np.repeat(d[None], len(p), 0))))
    parts = [Mesh.join(parts).named('helmet.plume')]
    if not kit.far:
        # the pennant, below the tuft, flying a little behind
        t = np.linspace(0, 1, kit.pick(7, 3, 0))
        J2 = apply(bind, np.array([[-.005, .240, 0], [-.045, .228, .003], [-.085, .210, -.003]]) * k)
        c2 = hang.chain(kit, 'helmet.pennant', 'head', J2, limits=(35,), hang=.35) if kit.near else None
        g = []
        for q in t:
            x = (-.004 - .082 * q) * k
            z = .006 * np.sin(q * 5.5) * q * k
            mid = (.238 - .022 * q ** 1.4) * k
            h = (.017 - .010 * q) * k
            g += [[x, mid + h, z], [x, mid - h, z]]
        p = place(kit, g)
        along = np.linalg.norm(p - p[:2].mean(0), axis=1)
        W = weights(len(p), HEAD, kit.bones)
        if c2:
            W = hang.share_out(c2, W, along - .012 * k, .012 * k)
        s = np.repeat(t, 2)
        a = sheet(p, len(t), 2, W, 'sash', sway=s)
        b = sheet(p, len(t), 2, W, 'sash', flip=True, sway=s)
        b.side[:] = 1
        parts.append(Mesh.join([a, b]).named('helmet.pennant'))
    return Mesh.join(parts)


# The neck guard's stop on the shoulder and its lower corners, set by search over the poses: it touches nothing in any of them.
NAPE = {'z': .02, 'y': 0.0, 'r': .142, 'half': .24, 'end': 52, 'rise': .070}


def shoulders(kit, t):
    """What the guards are stopped by on one side: the shoulder under its coat and strap, and the back beside the spine."""
    k, side = kit.k, 1 if t == 'l' else -1
    neck, S = (kit.body.bind[B[b]][:3, 3] for b in ('neck', t + 'UpperArm'))
    return [Capsule('chest', neck + np.array([-.052, -.050, .03 * side]) * k, S + np.array([-.030, NAPE['y'], NAPE['z'] * side]) * k, .116 * k, NAPE['r'] * k),
            Capsule('chest', neck + np.array([-.062, -.09, .05 * side]) * k, neck + np.array([-.062, -.20, .055 * side]) * k, .112 * k, .112 * k)]


def cheek_out(kit, y, az):
    """How far out a cheek guard stands: the cheeks' and the jaw's own outline and a finger over it, never inside the rim's fall."""
    r0 = kit.body.head_r
    keys = np.linspace(0, np.pi, 9)
    rows = np.array([[q] + list(v) for q, v in kit.body.helm_head['rows']])
    y, az = np.broadcast_arrays(np.asarray(y, float), np.asarray(az, float))
    a = np.abs(az)
    from scipy.ndimage import map_coordinates
    i = np.interp(y / r0, rows[:, 0], np.arange(len(rows)))
    face = np.maximum(map_coordinates(rows[:, 1:], [i, a / np.pi * 8], order=1, mode='nearest'), 0) * r0
    side = bowl_radius(kit, rim_y(az), az) + .001
    return np.maximum(np.maximum(face + .011, side * .97), .084 * kit.k)


def guards(kit):
    k = kit.body.head_r / .1025
    bind = kit.body.bind[B['head']]
    stops = {t: shoulders(kit, t) for t in 'lr'}
    parts = []
    # ---- the cheek guards: from the temple to behind the ear, drawn in under the jaw, their front edge a long curve off the face
    for side, t in ((1, 'l'), (-1, 'r')):
        rows, cols = kit.pick((11, 11), (3, 3), (2, 2))
        f = np.linspace(0, 1, rows)[:, None]
        g = np.linspace(0, 1, cols)[None]
        drop = .130 * k
        front = keyed([(0, 47), (.2, 43), (.45, 38), (.7, 28), (.88, 31), (1, 50)], f, True)
        back = keyed([(0, 112), (.35, 110), (.6, 103), (.82, 88), (1, 66)], f, True)
        AZ = np.radians(front + (back - front) * g)
        Y = (rim_y(AZ) * k + .006 * k) - (drop + .006 * k) * (f + .05 * np.sin(np.pi * g) * f)
        r = cheek_out(kit, Y, AZ) + .003 * np.sin(np.pi * g) * np.sin(np.pi * f)
        p = np.stack([r * np.cos(AZ), Y, side * r * np.sin(AZ)], -1)
        n = np.stack([np.cos(AZ), 0 * AZ, side * np.sin(AZ)], -1)
        hinge = np.radians(74)
        r1 = cheek_out(kit, np.array([rim_y(hinge) * k, -.10 * k]), np.full(2, hinge))
        J = apply(bind, np.array([[r1[i] * np.cos(hinge), h, side * r1[i] * np.sin(hinge)] for i, h in enumerate((rim_y(hinge) * k, -.10 * k))]))
        out = turnway(kit, [[np.cos(hinge), 0, side * np.sin(hinge)]])[0]
        c = hang.chain(kit, 'helmet.%sCheek' % t, 'head', J, axis=np.cross(unit(J[1] - J[0]), out), limits=(8,), stops=[stops[t][:1]], halves=(.05,), pushed=70, hang=.35) if kit.near else None
        P = place(kit, p)
        N = turnway(kit, n)
        parts += flap(kit, c, P, N, rows, cols, rim_y(hinge) * k, side, True, 'helmet.%sCheek' % t)
    # ---- the neck guard: a flared trapezium behind, its foot a shallow point, its corners sharp
    rows, cols = kit.pick((11, 16), (4, 5), (3, 3))
    f = np.linspace(0, 1, rows)[:, None]
    u = np.linspace(-1, 1, cols)[None]
    half = np.radians(keyed([(0, 84), (.5, 72), (1, NAPE['end'])], f))
    AZ = np.pi + u * half
    foot = -.215 * k + NAPE['rise'] * k * np.abs(u) ** 1.6
    top = rim_y(AZ) * k + .006 * k
    Y = top + (foot - top) * f
    r = bowl_radius(kit, rim_y(AZ) * k, AZ) - .0015 + .0045 * smooth(0, .12, f) + (.012 * f + .062 * f ** 2.0) * k * (1 + .62 * np.abs(u) ** 3)
    p = np.stack([r * np.cos(AZ), Y, r * np.sin(AZ)], -1)
    n = np.stack([np.cos(AZ), .35 * f + 0 * AZ, np.sin(AZ)], -1)
    P, N = place(kit, p), turnway(kit, unit(n))
    G = P.reshape(rows, cols, 3)
    mid = lambda h: (lambda i: (G[i, cols // 2] + G[i, (cols - 1) // 2]) / 2)(int(round(h * (rows - 1))))
    J = np.stack([mid(.04) if kit.near else mid(0), mid(.5), mid(1)])
    J = J - turnway(kit, [[-1, 0, 0]])[0] * .008
    out = turnway(kit, [[-1, 0, 0]])[0]
    both = [stops['l'][0], stops['r'][0], stops['l'][1], stops['r'][1]]
    c = hang.chain(kit, 'helmet.nape', 'head', J, axis=unit(np.cross(unit(J[1] - J[0]), out)), limits=(8,), stops=[both], halves=(NAPE['half'],), pushed=95, hang=.8) if not kit.far else None
    parts += flap(kit, c, P, N, rows, cols, rim_y(np.pi) * k, 1, False, 'helmet.nape')
    return parts


def flap(kit, c, P, N, rows, cols, hinge, side, cheek, part):
    """One hung guard of studded cloth: lined, bound, its rivets in rows; a cheek guard with its pierced ear boss and tie."""
    k = kit.body.head_r / .1025
    y = apply(np.linalg.inv(kit.body.bind[B['head']]), P)[:, 1]
    long = float(y.max() - y.min())
    down = lambda q: hinge - .004 * k - apply(np.linalg.inv(kit.body.bind[B['head']]), q)[:, 1]
    head = lambda q: weights(len(q), HEAD, kit.bones)
    W = lambda q: hang.share_out(c, head(q), down(q), .010 if cheek else .022) if c else head(q)
    sw = lambda q: np.clip(down(q) / long, 0, 1)
    m = sheet(P, rows, cols, W(P), 'cloth', kit.pick(.0060, 0, 0), N, inner_zone='felt', sway=sw(P))
    parts = [m if kit.near else face_out(m, N)]
    if not kit.near:
        return [parts[0].named(part)]
    G, NN = P.reshape(rows, cols, 3), N.reshape(rows, cols, 3)
    if cheek:
        rim = lambda g: np.concatenate([g[:, 0], g[-1, 1:], g[-2::-1, -1]])
    else:
        rim = lambda g: np.concatenate([g[:, 0], g[-1, 1:], g[-2::-1, -1]])
    q, nn = resample(rim(G), 48, False, (rim(NN),))
    parts.append(tube(q - unit(nn) * .0028, .0042, W(q), 'cloth_dark', 5, up=unit(nn), sway=sw(q)))
    if cheek:
        at = [(.12, x) for x in (.12, .32, .52, .72, .9)] + [(.30, .10), (.30, .93), (.47, .10), (.47, .92)] + [(.64, x) for x in (.12, .36, .60, .86)] + [(.80, x) for x in (.18, .46, .74)]
        ear = (.38, .56)
        i, j = ear[0] * (rows - 1), ear[1] * (cols - 1)
        e, en = G[int(round(i)), int(round(j))], unit(NN[int(round(i)), int(round(j))])
        a = unit(np.cross(en, [0, 1, 0]))
        b = np.cross(a, en)
        th = np.arange(16) * 2 * np.pi / 16
        ring = np.cos(th)[:, None] * a + np.sin(th)[:, None] * b
        lay = [(.0205, -.001), (.0205, .0026), (.0150, .0052), (.0125, .0046), (.0115, .0010)]
        g = np.stack([e + (ring * r + en * h) * k for r, h in lay])
        parts.append(face_out(sheet(g, 5, 16, W(g.reshape(-1, 3)), 'steel', wrap=True, sway=.4), np.tile(en, (80, 1))))
        g = np.stack([e + (ring * .0118 + en * .0014) * k, e + (ring * .0001 + en * .0014) * k])
        parts.append(face_out(sheet(g, 2, 16, W(g.reshape(-1, 3)), 'steel_dark', wrap=True, sway=.4), np.tile(en, (32, 1))))
        for z in (a + b, a - b):           # the coin's bars across the hole
            z = unit(z)
            parts.append(tube(np.stack([e + (-z * .012 + en * .0028) * k, e + (z * .012 + en * .0028) * k]), .0022 * k, W(np.stack([e, e])), 'steel', 4, up=np.tile(en, (2, 1)), sway=.4))
        parts.append(ball(e + en * .0032 * k, .0032 * k, W(e[None])[0], 'steel', 6, 3, sway=.4))
        # the chin tie, from its lowest corner in under the jaw
        s = G[-2, cols // 3]
        inner = place(kit, np.array([[.052, -.150, .030 * side], [.058, -.158, .006 * side]]) * k)
        path = np.stack([s - unit(NN[-2, cols // 3]) * .006, inner[0], inner[1]])
        parts.append(tube(path, .0045, W(np.repeat(s[None], 3, 0)), 'cloth_light', 4, squash=.35, up=turnway(kit, [[.4, .2, side], [.8, .1, .5 * side], [1, 0, 0]]), sway=.8))
        if side > 0:
            parts.append(ball(place(kit, np.array([.060, -.158, 0]) * k)[0], .0085 * k, W(s[None])[0], 'cloth_light', 6, 4, (.8, .9, 1.2), sway=.8))
    else:
        at = []
        for h, n in ((.12, 11), (.22, 11), (.40, 11), (.58, 11), (.75, 9)):
            w = .84 if h < .7 else .66
            at += [(h, .5 + x * w / 2) for x in np.linspace(-1, 1, n)]
    I = np.array([[h * (rows - 1), x * (cols - 1)] for h, x in at])
    i, j = np.floor(I).astype(int).T
    i, j = np.minimum(i, rows - 2), np.minimum(j, cols - 2)
    s, t = (I[:, 0] - i)[:, None], (I[:, 1] - j)[:, None]
    lerp = lambda g: (g[i, j] * (1 - t) + g[i, j + 1] * t) * (1 - s) + (g[i + 1, j] * (1 - t) + g[i + 1, j + 1] * t) * s
    q, nn = lerp(G), unit(lerp(NN))
    parts.append(studs(q, nn, .0044 * k, W(q), sway=sw(q)))
    return [Mesh.join(parts).named(part)]
