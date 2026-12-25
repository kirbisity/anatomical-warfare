"""The Qing cut (qing-china-armour 01): a sleeveless jacket to the hips, closed down the front under a broad strip, its armholes, its underarm panel and its foot bordered in the banner's second colour; a small
bordered apron at its foot; on each shoulder a board of its own, a big rounded leaf of studded cloth over plates, tied on at the neck, lying over the shoulder and half the upper arm and standing off it
below; for the Bayara a brigandine sleeve besides. The split skirts are the officer's, with the border laid on."""
import numpy as np
import arms
import jacket
import skirt
import sleeves
from bodyline import s_at, surface
from coat import armhole, neckline
from core import B, Mesh, smooth, unit, weights
from jacket import DENSE, crowned, r_, trunk_lattice, weigh_arm
from lattice import Sheet, flat
from limbs import sleeve_r
from shapes import face_out, resample, sheet, studs, tube

TOP, FOOT = 1.080, .848           # the jacket's lower part: where it leaves the trunk's shell, and its foot


def lower(kit, y, phi, out=0.0):
    """The jacket under the breast: straight down from its fullest to the hips, no waist in it."""
    k = kit.k
    y, phi = np.broadcast_arrays(np.asarray(y, float), np.asarray(phi, float))
    T = kit.trunk
    f = phi.ravel()
    a = surface(kit, s_at(kit, np.full(len(f), TOP * k), f), f)
    b = skirt.ring(kit, np.full(len(f), .860 * k), f, jacket.off(kit, np.full(len(f), .860 * k), f) + .024)[0]
    r = lambda p: np.hypot(p[:, 0] - T.x0, p[:, 2]).reshape(y.shape)
    t = smooth(TOP * k, .870 * k, y)
    R = r(a) * (1 - t) + r(b) * t + out + .004 * smooth(.88 * k, FOOT * k, y)
    n = np.stack([np.cos(phi), .06 + 0 * phi, np.sin(phi)], -1)
    return np.stack([T.x0 + R * np.cos(phi), y, R * np.sin(phi)], -1), unit(n)


def weigh(kit, p, phi):
    """With the trunk above the belt, with the skirts' panels below it."""
    p = np.asarray(p, float).reshape(-1, 3)
    a = np.zeros((len(p), kit.bones))
    w = kit.trunk.weigh(p, kit.bones)
    a[:, :w.shape[1]] = w
    b = jacket.weigh(kit, p, np.asarray(phi).ravel())
    b = np.pad(b, ((0, 0), (0, kit.bones - b.shape[1])))
    t = smooth(1.035 * kit.k, .985 * kit.k, p[:, 1])[:, None]
    from drape import four
    return four(a * (1 - t) + b * t)


def band(kit, on, W, path, half, zone='trim', lift=.0030, cols=4, sway=None, wrap=False):
    """A flat strip of cloth sewn on: `on`(u, v, out) -> places, ways out; path [(u, v)]; `half`: [(du, dv)], from the path's middle to its edge."""
    path, half = np.asarray(path, float), np.broadcast_to(np.asarray(half, float), (len(path), 2))
    q = np.linspace(-1, 1, cols)
    up = np.array([0, 1, 1, 0]) * lift + .0004 if cols == 4 else np.full(cols, lift)
    q = np.array([-1, -.92, .92, 1]) if cols == 4 else q
    U, V = path[:, :1] + half[:, :1] * q, path[:, 1:] + half[:, 1:] * q
    p, n = on(U, V, np.broadcast_to(up, U.shape))
    m = sheet(p, len(path), cols, W(p.reshape(-1, 3), U.ravel(), V.ravel()), zone, wrap=False, sway=None if sway is None else sway(p.reshape(-1, 3)))
    return face_out(m, n.reshape(-1, 3))


def on_trunk(kit):
    """(azimuth, height) on the jacket, above and below."""
    k = kit.k

    def f(A, Y, out):
        low, n1 = lower(kit, np.minimum(Y, TOP * k), A, 0)
        s = s_at(kit, np.maximum(Y, TOP * k), A)
        up, n2 = surface(kit, s, A), kit.trunk.normal(s, A)
        up[..., 1] = np.maximum(Y, TOP * k)
        t = (Y >= TOP * k)[..., None]
        n = np.where(t, n2, n1)
        return np.where(t, up, low) + n * np.asarray(out)[..., None], n
    return f


def vest(kit):
    """The jacket. Its trunk is the common one, its armholes open; the lower part is a sheet of its own."""
    k = kit.k
    # (the common trunk down to where the lower sheet begins, each triangle that reaches above the line kept whole: cut by their middles they left a row of holes)
    parts = [m.keep(m.v[m.f][:, :, 1].max(1) > (TOP + .0005) * k) for m in jacket.body(kit, False, True, DENSE, 'coat.vest', 'trim')]
    parts = [m for m in parts if len(m.f)]
    n = kit.pick(60, 14, 8)
    phi = np.arange(n) * 2 * np.pi / n
    y = np.linspace(TOP, FOOT, kit.pick(9, 3, 2)) * k
    Y, A = np.meshgrid(y, phi, indexing='ij')
    fold = .0022 * np.sin(A * 9 + 1) * smooth(1.05 * k, .90 * k, Y) if kit.near else 0
    p, nn = lower(kit, Y, A, fold)
    q, m3 = p.reshape(-1, 3), nn.reshape(-1, 3)
    sw = skirt.sway_at(kit, q[:, 1])
    W = weigh(kit, q, A)
    zone = kit.pick('cloth', 'riveted', 'riveted')
    parts.append(face_out(sheet(q, len(y), n, W, zone, wrap=True, sway=sw), m3))
    if kit.near:
        i = face_out(sheet(q[-4 * n:] - m3[-4 * n:] * .0065, 4, n, W[-4 * n:], 'plates', wrap=True, sway=sw[-4 * n:]), -m3[-4 * n:])
        i.side[:] = 1
        parts.append(i)
        L, at, way, r = kit.rivets['coat.vest']
        ok = at[:, 1] > (TOP + .002) * k
        P, N = [at[ok]], [way[ok]]
        nodes = L.nodes(0, L.n, int(np.floor(L.row(FOOT * k + .030))), 0)
        for side in (1, -1):
            a = np.interp(nodes[:, 0] * L.step + L.border, L.arc, L.phi) * side
            b, m = lower(kit, L.height(nodes[:, 1]), a, .001)
            keep = ((side > 0) | (nodes[:, 0] < L.n)) & (b[:, 1] > (FOOT + .028) * k) & (b[:, 1] < TOP * k) & seams(a) & ~((np.abs(a) < r_(31)) & (b[:, 1] < .975 * k))
            P.append(b[keep])
            N.append(m[keep])
        low = np.concatenate([seams(np.arctan2(x[:, 2], x[:, 0] - kit.trunk.x0)) | (x[:, 1] > 1.19 * k) for x in P])
        kit.rivets['coat.vest'] = (L, np.concatenate(P)[low], np.concatenate(N)[low], r)
    return parts


SIDES = (r_(60), r_(124))         # the underarm panel's borders


def seams(a):
    a = np.abs(np.asarray(a))
    return (np.abs(a - SIDES[0]) > .075) & (np.abs(a - SIDES[1]) > .075)


def borders(kit):
    """The banner's second colour on the jacket: the strip down the front, the foot, the two lines of the underarm panel."""
    k, on = kit.k, on_trunk(kit)
    W = lambda p, u, v: weigh(kit, p, u)
    many = lambda a, b, c: np.linspace(a, b, kit.pick(c, max(3, c // 5), 2))
    arc = lambda m: m / (.155 * k)                     # (metres round him, as an angle)
    low = lambda p: skirt.sway_at(kit, p[:, 1])
    lift = kit.pick(.0052, .007, .009)
    cols = kit.pick(4, 2, 2)
    y = many(1.385, FOOT + .004, 26) * k
    parts = [band(kit, on, W, np.stack([0 * y, y], 1), (arc(.0235 * k), 0), lift=lift, cols=cols, sway=low)]
    a = many(-np.pi, np.pi, 61)
    parts.append(band(kit, on, W, np.stack([a, 0 * a + (FOOT + .011) * k], 1), (0, .0125 * k), lift=lift, cols=cols, sway=low))
    if kit.far:
        return parts
    for side in (1, -1):
        for b in SIDES:
            y = many(1.205 if b < 1.5 else 1.215, FOOT + .02, 18) * k
            parts.append(band(kit, on, W, np.stack([0 * y + b * side, y], 1), (arc(.0085 * k), 0), lift=lift, cols=cols, sway=low))
    if kit.near:
        # the stitched lines beside the strip, its toggles, and the cord round under the breast
        for side in (1, -1):
            y = np.linspace(1.375, FOOT + .01, 30) * k
            p, n = on(0 * y + side * arc(.0190 * k), y, .0040 + 0 * y)
            parts.append(tube(p, .0011, W(p, 0 * y, y), 'cloth', 3, up=n))
        for h in (1.095, 1.155, 1.215, 1.275, 1.335):
            p, n = on(np.zeros(1), np.full(1, h * k), np.full(1, .0055))
            parts.append(studs(p, n, .0060 * k, W(p, np.zeros(1), p[:, 1]), 'gilt'))
        a = np.linspace(-np.pi, np.pi, 60, endpoint=False)
        p, n = on(a, np.full(60, 1.188 * k), np.full(60, .0036))
        parts.append(tube(p, .0024, W(p, a, p[:, 1]), 'trim', 4, True, up=n))
    return parts


def skirt_borders(kit):
    """The same on the officer's skirt panels: down the opening, along the foot, up the side."""
    parts = []
    k = kit.k
    for name, side, lo, hi, over in skirt.panels(kit):
        front = 'Front' in name
        o = over if callable(over) else (lambda y, o=over: o + 0 * y)

        def on(U, V, out):                     # (U 0..1 across the panel, V a height)
            e = skirt.edge_at(kit, lo, V, front)
            A = e + (hi - e) * U
            lap = skirt.LAP_OUT * smooth(np.radians(80), np.radians(99), A) if front else 0
            return skirt.ring(kit, V, side * A, o(V) + lap * smooth(skirt.LAP_FROM * k, .55 * k, V) + out)
        W = lambda p, u, v: skirt.weigh(kit, kit.chains.get(name), p)
        sw = lambda p: skirt.sway_at(kit, p[:, 1])
        wide = .105
        y = np.linspace(.985, skirt.HEM / 1 + .003, kit.pick(20, 4, 3)) * k
        cols, lift = kit.pick(4, 2, 2), kit.pick(.0036, .006, .009)
        edges = (wide / 2, 1 - wide / 2) if not kit.far else ((wide / 2,) if front else ())
        for u in edges:
            parts.append(band(kit, on, W, np.stack([0 * y + u, y], 1), (wide / 2, 0), lift=lift, cols=cols, sway=sw))
        x = np.linspace(0, 1, kit.pick(12, 4, 3))
        parts.append(band(kit, on, W, np.stack([x, 0 * x + (skirt.HEM + .014) * k], 1), (0, .0135 * k), lift=lift, cols=cols, sway=sw))
    return parts


# ---- the shoulder board

def board_grid(kit, side, t, rows, cols):
    """A leaf from beside the neck over the shoulder to the middle of the upper arm. In the bind pose; (places, ways out, how far down the arm each row lies (m; under 0 on the coat))."""
    k, T = kit.k, kit.trunk
    w = np.linspace(-1, 1, cols)
    S = kit.body.bind[B[t + 'UpperArm']][:3, 3]
    f = np.linspace(0, 1, rows)
    G, N, down = [], [], []
    ss = np.linspace(T.split + .4 * (1 - T.split), .985, 70)
    neck = 4 / 15
    for q in f:
        if q < neck:                           # on the coat's shoulder: a line fore and aft at a distance from the neck
            u = q / neck
            z = (.080 + (.128 - .080) * u) * k
            half = (.058 + .040 * u) * k
            row, way = [], []
            for a in w:
                x = -.020 * k - a * half * (1 - .12 * (1 - u) * a * a)      # (from before to behind, as the arm's rows run)
                ph = np.arctan2(z * side, x - T.x0)
                c = surface(kit, ss, np.full(70, ph))
                i = int(np.argmin(np.abs(np.abs(c[:, 2]) - z)))
                n = T.normal(ss[i:i + 1], np.array([ph]))[0]
                row.append(c[i] + n * .0165 * k)
                way.append(n)
            G.append(row)
            N.append(way)
            down.append(-.09 + .03 * u)
        else:                                  # over the shoulder's round and down the arm
            u = (q - neck) / (1 - neck)
            end = .222 - .075 * np.abs(w) ** 2.4
            Y = -.052 + (end + .052) * u
            half = np.radians(78 + 16 * smooth(0, .45, u) - 10 * smooth(.75, 1, u))
            off = .019 + .010 * u + .020 * smooth(.35, 1, u) + .026 * np.abs(w) ** 2.4 * u ** 2
            p, n = arms.cup_point(kit, side, t, Y, np.radians(80) + w * half, off)
            G.append(p)
            N.append(n)
            down.append(float(Y[cols // 2]))
    G, N = np.array(G), np.array(N)
    from scipy.ndimage import gaussian_filter1d
    size = rows / 16
    G = gaussian_filter1d(G, .9 * size, axis=0, mode='nearest')
    N = unit(gaussian_filter1d(N, 1.2 * size, axis=0, mode='nearest'))
    return G, N, np.array(down)


def board_weights(kit, t, down, cols):
    """It is tied at the neck and rises with the arm: the chest's there, then through the shoulder's shares."""
    W = sleeves.weigh(kit, t, np.maximum(down, -.03) * kit.k, cols)
    w = np.repeat(smooth(-.055, -.020, down), cols)[:, None]
    C = np.zeros_like(W)
    C[:, B['chest']] = 1
    from drape import four
    return four(C * (1 - w) + W * w)


def board(kit, side, t):
    rows, cols = kit.pick((14, 13), (6, 5), (4, 3))
    G, N, down = board_grid(kit, side, t, rows, cols)
    W = board_weights(kit, t, down, cols)
    zone = kit.pick('cloth', 'riveted', 'riveted')
    sw = np.repeat(smooth(.02, .20, down) * .5, cols)
    m = sheet(G, rows, cols, W, zone, kit.pick(.0075, 0, 0), N, inner_zone='plates', sway=sw)
    parts = [m if kit.near else face_out(m, N.reshape(-1, 3))]
    # its border, all the way round
    ring = lambda g: np.concatenate([g[:, 0], g[-1, 1:], g[-2::-1, -1], g[0, -2:0:-1]])
    inner = lambda g, a=kit.pick(.62, .5, .5): np.concatenate([(g[:, 0] * (1 - a) + g[:, 1 + 0 * (g.shape[1] > 9)] * a), (g[-1, 1:] * (1 - a) + g[-2, 1:] * a), (g[-2::-1, -1] * (1 - a) + g[-2::-1, -2] * a), (g[0, -2:0:-1] * (1 - a) + g[1, -2:0:-1] * a)])
    Wg = W.reshape(rows, cols, -1)
    o, n = ring(G), unit(ring(N))
    way = inner(G, 1.0) - o
    way = unit(way - n * np.einsum('ij,ij->i', way, n)[:, None])
    wide = .0215 * kit.k
    up = kit.pick(.0034, .006, .009)
    lay = [(0, .0004), (.05, up), (.95, up), (1, .0004)] if kit.near else [(0, up), (1, up)]
    b = np.array([o + way * wide * x + n * h for x, h in lay])
    parts.append(face_out(sheet(b, len(lay), len(o), np.tile(ring(Wg), (len(lay), 1)), 'trim', wrap=True, sway=np.tile(ring(sw.reshape(rows, cols)[..., None])[:, 0], len(lay))), np.tile(n, (len(lay), 1))))
    if not kit.near:
        return parts
    parts.append(tube(o - n * .0035, .0050, ring(Wg), 'trim', 5, True, up=n, sway=ring(sw.reshape(rows, cols)[..., None])[:, 0]))
    # the cords that tie it on at the neck: a knot at each corner of its upper end, the stiff ends standing up
    for c in (1, cols - 2):
        p, u = G[1, c], N[1, c]
        w = np.repeat(Wg[1, c][None], 4, 0)
        out_ = np.array([0, 0, side * 1.0])
        fore = np.array([1.0 if c > cols // 2 else -1.0, 0, 0])
        parts.append(tube(np.array([p + u * .005 - fore * .010, p + u * .010, p + u * .010 + fore * .004, p + u * .005 + fore * .012]), .0040, w, 'black', 5))
        for lean, long in ((.35, .050), (-.25, .042), (.9, .036)):
            d = unit(np.array([0, 1.0, 0]) + out_ * .45 + fore * lean)
            parts.append(tube(np.array([p + u * .008, p + u * .010 + d * .4 * long, p + u * .010 + d * long]), np.array([.0026, .0024, .0020]), w[:3], 'black', 4))
    L = flat(G, N, DENSE['step'], DENSE['row'], (.030, .030, .030, .030))
    kit.rivets[t + 'Board'] = (L, *L.studs(), DENSE['r'])
    return parts


def sleeve(kit, t):
    """Plates under cloth from the shoulder to the wrist, wide, with a flared cuff."""
    k, U = kit.k, kit.of(t + 'UpperArm')
    inn = 1 if t == 'l' else -1                    # (the arm's own frame has its across to the body's side)
    cols = kit.pick(18, 7, 5)
    az = np.arange(cols) * 2 * np.pi / cols
    end = U.length + .272 * k
    y = np.concatenate([np.linspace(-.050 * k, U.length - .012, kit.pick(12, 3, 2)), np.linspace(U.length + .012, end, kit.pick(12, 3, 2))])
    if kit.far:
        y = np.array([-.03 * k, U.length, end])
    cap = np.clip(-np.sin(az) * inn, 0, 1)
    G = []
    for v in y:
        L, at, r = sleeve_r(kit, t, min(v, U.length + .255 * k), az)
        if L is not U:
            at = at + (v - min(v, U.length + .255 * k))
        r = r * .6 + r.mean() * .4 + kit.pick(.0130, .017, .019) + .016 * k * smooth(U.length + .19 * k, end, v)
        r = r - .012 * k * smooth(.085, .0, v / k) * cap
        if kit.near:
            r = r + .0010 * np.sin(v * 70 + 2 * np.sin(az))
        G.append(L.world(at, az, r))
    G = np.array(G)
    way = unit(G - G.mean(1, keepdims=True))
    W = weigh_arm(kit, t, y, cols)
    zone = kit.pick('cloth', 'riveted', 'riveted')
    G, way, W, y = crowned(kit, t, G, way, W, y, cap)
    parts = [face_out(sheet(G, len(y), cols, W, zone, wrap=True), way.reshape(-1, 3))]
    if not kit.near:
        return parts
    e = W[-cols:]
    parts.append(tube(G[-1] - way[-1] * .002, .0058, e, 'trim', 5, True, up=way[-1]))
    i = face_out(sheet(np.stack([G[-1] - way[-1] * .005, G[-3] - way[-3] * .009]), 2, cols, np.concatenate([e, W[-3 * cols:-2 * cols]]), 'plates', wrap=True), np.concatenate([-way[-1], -way[-3]]))
    i.side[:] = 1
    parts.append(i)
    n = 2 * round((2 * np.pi * .066 * k) / DENSE['step'] / 2)
    L = Sheet(G, way, np.arange(cols + 1) / cols * n, (y - .010 * k) / (DENSE['row'] * k), True)
    kit.rivets[t + 'Sleeve.long'] = (L, *L.studs(lambda c, r, p: (-np.sin(c / n * 2 * np.pi) * inn > np.where(r > 1, -2, .15)) & (r >= 0) & (r * DENSE['row'] * k < end - .030 * k)), DENSE['r'])
    return parts


def apron(kit):
    """The hip apron (前挡): a studded trapezium over the split before."""
    k = kit.k
    rows, cols = kit.pick((9, 9), (3, 3), (2, 2))
    t = np.linspace(0, 1, rows)[:, None]
    u = np.linspace(-1, 1, cols)[None]
    Y = (.985 - .128 * t) * k + 0 * u
    A = u * (r_(19) + r_(9) * t)
    p, n = lower(kit, Y, A, .0075 + .003 * t)
    W = weigh(kit, p.reshape(-1, 3), A)
    m3 = n.reshape(-1, 3)
    sw = skirt.sway_at(kit, p.reshape(-1, 3)[:, 1])
    m = sheet(p, rows, cols, W, kit.pick('cloth', 'riveted', 'riveted'), kit.pick(.0065, 0, 0), m3, inner_zone='plates', sway=sw)
    if not kit.near:
        return [face_out(m, m3)]
    rim = lambda g: np.concatenate([g[:, 0], g[-1, 1:], g[-2::-1, -1], g[0, -2::-1]])
    q, nn = resample(rim(p), 60, True, (rim(n),))
    a = np.arctan2(q[:, 2], q[:, 0] - kit.trunk.x0)
    way = np.concatenate([p[1:-1].reshape(-1, 3)]).mean(0) - q
    way = unit(way - unit(nn) * np.einsum('ij,ij->i', way, unit(nn))[:, None])
    lay = [(0, .0004), (.001, .0036), (.0125, .0036), (.0135, .0004)]
    b = np.array([q + way * x + unit(nn) * h for x, h in lay])
    Wq = weigh(kit, q, a)
    parts = [m, face_out(sheet(b, 4, 60, np.tile(Wq, (4, 1)), 'trim', wrap=True, sway=np.tile(skirt.sway_at(kit, q[:, 1]), 4)), np.tile(unit(nn), (4, 1))),
             tube(q - unit(nn) * .002, .0048, Wq, 'trim', 5, True, up=unit(nn), sway=skirt.sway_at(kit, q[:, 1]))]
    L = flat(p, n, DENSE['step'], DENSE['row'], (.026, .026, .026, .026))
    kit.rivets['apron'] = (L, *L.studs(), DENSE['r'])
    return parts
