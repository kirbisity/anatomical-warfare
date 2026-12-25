"""The do: a barrel of riveted lames before and behind, each lying outside the one above, gilt-edged at the neck and the armholes; its padded shoulder straps, the
cords that tie it, a collar and the cloth under the arms. One stiff piece on the chest: the man's trunk only twists (rig.js)."""
import numpy as np
from around import between, grid, mirrored, put, r_, s_at, wrap
from core import B, Mesh, apply, keyed, ray_out, smooth, unit, weights
from plates import Held, Plate, border, rope
from shapes import ball, face_out, sheet, tube
from shapes_of import trunk

FOOT = 1.060
FRONT = [1.060, 1.103, 1.146, 1.189, 1.232, 1.275]           # the lames' lower edges; the last runs up to the neck
BACK = [1.060, 1.103, 1.146, 1.189, 1.232, 1.275, 1.325]


def side_of(y):
    """How far round the front reaches at a height: to the side seam, then in along the armhole to the strap."""
    return r_(keyed([(1.0, 96), (1.165, 96), (1.178, 85), (1.198, 65), (1.225, 51), (1.260, 47), (1.30, 47), (1.36, 47), (1.42, 47)], y, True))


def back_of(y):
    return r_(keyed([(1.0, 88), (1.170, 88), (1.190, 82), (1.215, 68), (1.245, 57), (1.30, 48), (1.38, 44), (1.45, 42)], y, True))


def build(kit):
    trunk(kit)
    shell = half(kit, FRONT, side_of, 0.0, 'front') + half(kit, BACK, back_of, np.pi, 'back')
    cloth = under(kit)
    if kit.near:
        shell += straps(kit) + cords(kit)
    elif kit.crowd:
        shell += straps(kit)
    return Mesh.join([m.named('cuirass') for m in shell] + [m.named('sleeves') for m in cloth])


def neckline(front, a):
    if front:
        return 1.336 + .046 * a ** 1.7
    return 1.386 + .010 * smooth(.2, .9, a)


def half(kit, lines, sides, base, which):
    front = which == 'front'
    u = mirrored(kit.pick([0, .16, .32, .47, .61, .74, .86, .95, 1.0], [0, .5, 1], [0, 1]))
    a = np.abs(u)
    top = neckline(front, a)
    if not kit.near:
        ys = between(np.full(u.shape, FOOT), top, kit.pick(0, 5, 3))
        phi, s = grid(kit, u, ys, sides, base)
        return put(kit, phi, s, 0.0 if front else -.0008, B['chest'], zone='lacquer').parts
    parts = []
    n = len(lines)
    for i in range(n):
        # the lames bow down a little to the middle, as the iron was cut
        bow = -.004 * (1 - a ** 2)
        y0 = np.full(u.shape, lines[i]) + (bow if i else -.003 * (1 - a ** 2))
        y1 = lines[i + 1] + bow if i + 1 < n else top
        last = i == n - 1
        lap = 0 if last else .0065
        t = np.array([0, .45, 1.0]) if not last else np.array([0, .35, .7, 1.0])
        ys = [y0 + (y1 + lap - y0) * q for q in t]
        phi, s = grid(kit, u, ys, sides, base)
        # (its top edge stands out over the lame above it, whose foot goes behind)
        over = (np.array([0, .0010, .0042]) if not last else np.array([0, .0004, .0006, .0008]))[:, None] - (0 if front else .0008)
        P = put(kit, phi, s, over, B['chest'], zone='lacquer', thick=.0020, bare=('top',) if i else (), rims={'left': ('gilt', .0026), 'right': ('gilt', .0026), **({'foot': ('gilt', .0026)} if last else {})} if lines[i] > 1.15 else {})
        if not last:
            P.rivets([(1.55, c) for c in (2, 5, 8, 11, 14)], .0026, 'lacquer', 4)
        parts += P.parts
    return parts


def straps(kit, up=0.0):
    """The watagami: two stout padded bands from the back's top over the shoulders to the breast, their buttons under the throat guard. `up`: how much higher they lie (m)."""
    T, parts, k = kit.trunk, [], kit.k
    m = kit.pick(13, 4, 0)
    for side in (1, -1):
        q = np.linspace(0, 1, m)
        phi = r_(keyed([(0, 144), (.35, 112), (.55, 88), (.8, 52), (1, 36)], q, True))
        # how far from the neck's middle the band's two edges lie, over the shoulder's own slope
        want = keyed([(0, .130), (.35, .120), (.55, .123), (.8, .131), (1, .130)], q, True)
        rows = []
        for w in (-.020, -.016, .019, .023):
            s = np.empty(m)
            ss = np.linspace(T.split * 1.05, 1, 400)
            for i in range(m):
                p = T._raw(ss, np.full(400, side * phi[i])) / k
                rad = np.hypot(p[:, 0] - T.x0 / k, p[:, 2])
                # (the highest place that far out)
                reach = want[i] + w * np.interp(q[i], [0, .2, .8, 1], [.35, 1, 1, .8])
                far = np.nonzero(rad >= reach)[0]
                s[i] = ss[far[-1]] if len(far) else ss[np.argmax(rad)]
            rows.append(s)
        S = np.array(rows)
        ph = np.repeat((side * phi)[None], 4, 0)
        rise = np.array([.0015, .0055, .0070, .002])[:, None] * np.ones(m) + .0022 * smooth(.30, .05, q)[None] + .0035 * smooth(.8, 1, q)[None] + up
        P = put(kit, ph, S, rise, B['chest'], zone='lacquer', thick=.0025, inner=False, rims={'top': ('gilt', .0022), 'foot': ('gilt', .0022)} if kit.near else None)
        parts += P.parts
    return parts


def cords(kit):
    """The tie at the right side: a cord from the breast to the back's edge with a bow and its ends (11)."""
    T, parts = kit.trunk, []
    w = weights(1, {'chest': 1}, kit.bones)
    on = lambda y, a, o: (T.point(s_at(kit, np.array(y), r_(np.array(a))), r_(np.array(a)), o), T.normal(s_at(kit, np.array(y), r_(np.array(a))), r_(np.array(a))))
    p, n = on([1.166, 1.158, 1.150, 1.146, 1.148], [-58, -68, -78, -88, -98], .0062)
    parts.append(border(rope(p, n, .0030, np.repeat(w, 5, 0), 'cloth', pitch=.012)))
    parts.append(border(ball(p[0], .0058, w[0], 'gilt', 6, 4)))
    c, cn = p[3], n[3]
    parts.append(border(ball(c + cn * .002, .0062, w[0], 'cloth', 6, 4)))
    along = unit(p[4] - p[2])
    for s in (-1, 1):
        loop = np.array([c, c + along * s * .018 + [0, .007, 0], c + along * s * .030 + [0, -.004, 0], c + along * s * .016 + [0, -.010, 0], c]) + cn * .004
        q, m = on([1.146, 1.120, 1.095], [-88 + 3 * s, -88 + 7 * s, -88 + 8 * s], .0060)
        for path, up in ((loop, np.tile(cn, (5, 1))), (q, m)):
            parts.append(border(tube(path, .0028, np.repeat(w, len(path), 0), 'cloth', 4, up=up)))
    return parts


def under(kit):
    """What shows between: the under-dress's crossed collar round the neck, and its cloth in the armholes."""
    T, k, parts = kit.trunk, kit.k, []
    out = lambda g: g - np.array([T.x0, 1.12, 0]) * [1, k, 1]
    if not kit.far:
        for side in (1, -1):
            a = np.linspace(r_(40), r_(140), kit.pick(9, 4, 0))[None]
            t = np.linspace(0, 1, kit.pick(6, 3, 0))[:, None]
            y, a = np.broadcast_arrays(1.110 + (1.375 - 1.110) * t, a)
            g = T.point(s_at(kit, y, side * a), side * a, -(.0065 + .010 * np.clip(np.sin(a), 0, 1) ** 4) * k)
            parts.append(face_out(sheet(g.reshape(-1, 3), *y.shape, weights(y.size, {'chest': 1}, kit.bones), 'sleeve'), unit(out(g) * [1, .35, 1]).reshape(-1, 3)))
    cols, rows = kit.pick(24, 8, 6), kit.pick(5, 3, 2)
    phi = np.linspace(0, 2 * np.pi, cols, endpoint=False)
    M = kit.body.bind[B['neck']]
    c = np.cos(phi)
    ring = apply(M, np.stack([np.cos(phi) * .075 - .012, .058 - .062 * np.clip(c, 0, 1) ** 1.5, np.sin(phi) * .072], 1) * k)
    low = np.where(c > 0, 1.300, 1.360) + 0 * phi
    foot = T.point(s_at(kit, low + .03 * np.abs(np.sin(phi)), phi), phi, -.004 * k)
    mid = T.point(s_at(kit, 1.385 + .024 * np.abs(np.sin(phi)) + .015 * np.clip(-c, 0, 1) - .02 * np.clip(c, 0, 1), phi), phi, -.006 * k)
    t = np.linspace(0, 1, rows)[:, None, None]
    g = foot * (1 - t) ** 2 + 2 * mid * t * (1 - t) + ring * t ** 2
    # (nowhere inside his neck and shoulders)
    skin = kit.body.region('skin', ['skin'])
    mid_ = np.stack([-.012 + .08 * (g[..., 1] - 1.394 * k), g[..., 1], 0 * g[..., 1]], -1)
    away = unit((g - mid_) * [1, 0, 1])
    have, need = np.linalg.norm((g - mid_) * [1, 0, 1], axis=-1), ray_out(skin.v, skin.f, mid_.reshape(-1, 3), away.reshape(-1, 3)).reshape(g.shape[:2]) + .0055 * k
    # (between the straps from lower down; under them only its edge)
    low = (1.422 - .035 * smooth(.72, .86, -c)[None]) * k
    from_ = smooth(low, low + .018 * k, g[..., 1])
    g = g + away * (np.clip(np.nan_to_num(need) - have, 0, .05) * from_)[..., None]
    ring = g[-1]
    f = Held(g, unit(g - np.array([-.02, 1.25, 0]) * k), wrap=True)
    P = Plate(kit, f.point, *f.grid(), f.out, B['chest'], 'sleeve', wrap=True, step=(.35, .35))
    parts += P.parts
    parts.append(stand(kit, ring, phi, skin))
    if kit.near:
        p, n, W = parts[-1].v[-cols:], unit(ring - apply(M, [-.012, 0, 0])), parts[-1].W[-cols:]
        parts.append(tube(p, .0046, W, 'sash', 5, True, up=n))
    return parts


HIGH = [(0, .004), (40, .008), (70, .034), (100, .044), (135, .051), (180, .052)]     # how far the collar stands up over its root, by the degrees round from the front (m)


def stand(kit, root, phi, skin):
    """The collar standing up behind and at the sides, close round the neck as far as the shikoro's foot and the hair come down. It turns with the neck, as the skin in it does."""
    k, cols = kit.k, len(phi)
    t = np.linspace(0, 1, kit.pick(4, 2, 2))[:, None]
    y = root[:, 1] + keyed(HIGH, np.degrees(np.abs(wrap(phi))), True) * k * t
    axis = np.stack([-.012 * k + .08 * (y - 1.394 * k), y, 0 * y], -1)
    away = unit((root - axis[0]) * [1, 0, 1])[None] + 0 * axis
    hit = np.nanmax([np.nan_to_num(ray_out(m.v, m.f, axis.reshape(-1, 3), away.reshape(-1, 3))) for m in (skin, kit.body.head_mesh())], 0).reshape(y.shape)
    have = np.linalg.norm((root - axis[0]) * [1, 0, 1], axis=1)
    # (in from its root as the neck goes in, never nearer it than a finger's breadth of cloth)
    r = np.maximum(have + (.068 * k - have) * t ** .8, hit + kit.pick(.0065, .010, .012) * k)
    r[0] = have
    g = axis + away * r[..., None]
    w = (smooth(1.440, 1.500, y / k) * .85 * (t > 0)).ravel()
    return face_out(sheet(g.reshape(-1, 3), len(t), cols, weights(w.size, {'chest': 1 - w, 'neck': w}, kit.bones), 'sleeve', wrap=True), away.reshape(-1, 3))
