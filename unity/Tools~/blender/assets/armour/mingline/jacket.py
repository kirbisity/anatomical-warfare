"""The soldier's coat (photographs 35 to 38): coarse cloth over plates from the neck to the hips, short sleeves to the middle of the upper arm, open
before with three cloth toggles, its lower corners rounded; brass heads in staggered rows. The garrison's is the same coat with no plates, no heads and
no sleeves. The robe under it falls below the knee: one closed cloth on the officer's own skirt hinges, and the coat's hem goes with it, so the two never
cross."""
import numpy as np
import skirt
import limbs
from bodyline import s_at, surface
from coat import armhole, neckline
from lattice import Sheet, Torso, flat
from core import B, Mesh, smooth, unit, weights
from shapes import ball, clip, face_out, loops, resample, sheet, studs, tube

r_ = np.radians
ROBE = .425                      # the robe's hem (m on the 1.742 m man)
HIPS = .800                      # the coat's


# how each make is riveted (lattice.py), and how far its heads keep from the front's edge and the other bound ones: the ochre coats staggered (photographs 35, 38), the others in boxes (40 to 42)
OCHRE = {'step': .042, 'row': .0425, 'r': .0062, 'edge': .056, 'staggered': True}
BOXED = {'step': .032, 'row': .0365, 'r': .0052, 'edge': .030, 'staggered': False}
OFFICER = {'step': .030, 'row': .0345, 'r': .0050, 'edge': .022, 'staggered': False}
CURTAIN = {'step': .0215, 'row': .0235, 'r': .0037, 'edge': .012, 'staggered': False}
DENSE = {'step': .0275, 'row': .0315, 'r': .0047, 'edge': .026, 'staggered': False}


def trunk_lattice(kit, style, surface_=None, low=1.056):
    return Torso(kit, surface_ or surface, style['step'], style['row'], low, style['edge'], style['staggered'])


def dimpled(kit, p, n, at, deep=.0042, wide=.0125):
    """Wadding held down at each head and standing up between them: points `p` moved along `n` by how near the nearest head is."""
    from scipy.spatial import cKDTree
    d, _ = cKDTree(at).query(p)
    return p + n * (deep * (1 - np.exp(-(d / (wide * kit.k)) ** 2)) - deep * .55)[:, None]


def body(kit, plain, cut, set_=None, name=None, trim=None):
    """The coat's trunk. `cut`: its armholes open (no sleeves on it)."""
    T = kit.trunk
    low = T.s_of_y(.965 * kit.k)
    rows, cols = kit.pick((27, 100) if plain else (34, 82) if set_ in (OCHRE, BOXED) else (27, 56), (8, 14), (5, 8))
    phi = np.arange(cols) * 2 * np.pi / cols
    t = np.linspace(0, 1, rows)
    S = low + (neckline(kit, phi)[None] - low) * t[:, None]
    P = np.tile(phi, (rows, 1))
    p = surface(kit, S, P, puff(kit, S, P, plain)).reshape(-1, 3)
    if set_ and kit.near:
        L = trunk_lattice(kit, set_)
        at, way = L.studs(clear(kit, cut, set_))
        kit.rivets[name] = (L, at, way, set_['r'])
        if set_ is not DENSE:
            p = dimpled(kit, p, T.normal(S, P).reshape(-1, 3), at)
    zone = ('cloth' if plain else 'hemp') if kit.near else ('cloth' if plain else 'riveted')
    whole = face_out(sheet(p, rows, cols, T.weigh(p, kit.bones), zone, wrap=True), T.normal(S, P).reshape(-1, 3))
    hole = armhole(kit, whole.v)
    shell, cut_ = clip(whole, hole + (0 if cut else .22))
    parts = [shell]
    if not kit.far:
        fill, _ = clip(whole, -hole + (.22 if cut else -.02))
        fill.v = fill.v - T.normal_near(fill.v) * .016 * kit.k
        fill.zone[:] = 'sleeve' if cut else zone      # (with sleeves on the coat, their own cloth: the robe's showed white in the armpit)
        parts.append(fill)
    n = shell.normals()[0]
    if kit.near:
        for path, closed in loops(cut_):
            if len(path) >= 6 and cut:
                q, w, nn = resample(shell.v[path], 44, closed, (shell.W[path], n[path]))
                parts.append(tube(q - nn * .002, .0072 if trim else .0052, w, trim or zone, 5, closed, up=nn, squash=.7 if trim else 1))
        # the broad flat band at the neck, stitched down
        a = np.linspace(0, 2 * np.pi, 48, endpoint=False)
        q = surface(kit, neckline(kit, a), a, -.001)
        parts.append(tube(q, .0055, T.weigh(q, kit.bones), zone, 5, True, up=T.normal(neckline(kit, a), a)))
        q = surface(kit, neckline(kit, a) - .050, a, .0010)
        parts.append(tube(q, .0016, T.weigh(q, kit.bones), 'cloth_dark', 3, True, up=T.normal(neckline(kit, a) - .050, a)))
    return parts


def quilt(phi):
    """Wadding between upright seams, a hand's half apart (m)."""
    return .0105 * np.abs(np.sin(phi * 10)) ** .55 - .0050


def puff(kit, s, phi, plain):
    """Wadded cloth held down by the heads (m): it stands up a little between their rows."""
    if not kit.near:
        return 0.0
    y = surface(kit, s, phi)[..., 1] / kit.k
    row = 0
    # (the quilted one in upright seams)
    seam = quilt(phi) if plain else 0
    slack = .0030 * np.sin(phi * 7 + y * 19) * np.sin(y * 31 + 2 * np.sin(phi * 2)) * smooth(1.02, 1.08, y) * smooth(1.40, 1.30, y)
    return row + seam + slack


def opening(kit, plain):
    """Its front: the edges laid side by side under a flat band each, the robe seen in the gap between two toggles, and the three toggles of knotted cloth."""
    T, k = kit.trunk, kit.k
    parts = []
    y = np.linspace(.985, 1.345, 22) * k
    s = s_at(kit, y, 0 * y)
    gap = (.0052 * np.abs(np.sin((y / k - 1.075) / .085 * np.pi)) * (y > 1.07 * k) * (y < 1.33 * k) + .0008)
    # the robe in the gap
    p, n = surface(kit, s, 0 * y, .0016), T.normal(s, 0 * y)
    si = unit(np.cross([0, 1.0, 0], n))
    g = np.stack([p - si * gap[:, None], p + si * gap[:, None]], 1)
    parts.append(face_out(sheet(g, len(y), 2, np.repeat(T.weigh(p, kit.bones), 2, 0), 'sleeve'), np.repeat(n, 2, 0)))
    for side in (1, -1):
        e = surface(kit, s, 0 * y, .0022) + si * ((gap + .0024) * side)[:, None]
        parts.append(tube(e, .0026, T.weigh(e, kit.bones), 'cloth' if plain else 'hemp', 4, up=n))
        a = np.full(len(y), side * .165)
        q = surface(kit, s_at(kit, y, a), a, .0008)
        parts.append(tube(q, .0015, T.weigh(q, kit.bones), 'cloth_dark', 3, up=T.normal(s, a)))
    zone_ = 'cloth' if plain else 'hemp'
    for h in (1.075, 1.160, 1.245):
        at = float(s_at(kit, h * k, 0.0))
        c = surface(kit, at, 0.0, .009)
        w = T.weigh(c[None], kit.bones)
        x = np.linspace(-.028, .028, 7) * k
        nn = T.normal(np.array([at]), np.array([0.0]))[0]
        sd = unit(np.cross([0, 1.0, 0], nn))
        for up in (.0028, -.0028):
            q = np.array([c + sd * v + np.array([0, up + .0012 * np.cos(v * 90), 0]) - nn * .0035 * (abs(v) / .028) ** 2 for v in x])
            parts.append(tube(q, .0026, np.repeat(w, 7, 0), zone_, 4, up=np.tile(nn, (7, 1))))
        parts.append(ball(c + nn * .0015, .0068, w[0], zone_, 7, 5))
        parts.append(ball(c + sd * .027 - nn * .003, .0045, w[0], zone_, 6, 3))
    return parts


def clear(kit, cut, set_):
    """Where a head may stand on the trunk: off the armholes (or, under a sleeve sewn on, to its seam), the neck's band, and the patch."""
    k = kit.k

    def keep(p, s, a):
        ok = (armhole(kit, p) > (.16 if cut else .0)) & (s < neckline(kit, a) - .066)
        return ok & ((p[:, 0] > 0) | (np.hypot(p[:, 1] - PATCH[0] * k, p[:, 2]) > (PATCH[1] + .012) * k) | (set_ is DENSE))
    return keep


PATCH = (1.215, .066)             # the round patch on the back: its middle's height, its radius


def arm(kit, t, set_=OCHRE, long=.165, name=None):
    """A short sleeve: set into the armhole, wide, straight down to the middle of the upper arm."""
    k, U = kit.k, kit.of(t + 'UpperArm')
    out = -1 if t == 'l' else 1            # (the arm's own frame has its across to the body's side)
    cols = kit.pick(28 if set_ else 56, 7, 5)
    az = np.arange(cols) * 2 * np.pi / cols
    y = np.linspace(-.050, long, kit.pick(13, 4, 2)) * k
    if kit.far:
        y = np.array([-.03, long]) * k
    cap = np.clip(np.sin(az) * out, 0, 1)                     # 1 on the outside of the arm
    G = []
    for v in y:
        at = np.full(cols, v)
        r = U.radius(at, az, wide=.012)
        r = r * .72 + r.mean() * .28 + kit.pick(.0085 if set_ else .0150, .014, .018) + .021 * smooth(.02, .165, v / k)
        # (close over the shoulder's point; full under the arm, where it is sewn into the coat)
        inn = np.clip(-np.sin(az) * out, 0, 1)
        r = r - .013 * k * smooth(.090, -.005, v / k) * cap + (.037 if set_ else .020) * k * smooth(.075, -.03, v / k) * inn
        if kit.near:
            drag = (1 - np.abs(np.sin(az * 1.5 - v / k * 13 * out + .5))) ** 3 * (.35 + .65 * inn)
            r = r + (.0075 * drag - .002) * smooth(.0, .05, v / k) * smooth(long + .01, long - .05, v / k) + (0 if set_ else quilt(az * .7))
        G.append(U.world(at, az, r))
    G = np.array(G)
    way = unit(G - G.mean(1, keepdims=True))
    W = weigh_arm(kit, t, y, cols)
    zone = kit.pick('hemp', 'riveted', 'riveted') if set_ else 'cloth'
    G, way, W, y = crowned(kit, t, G, way, W, y, cap)
    parts = [face_out(sheet(G, len(y), cols, W, zone, wrap=True), way.reshape(-1, 3))]
    if not kit.near:
        return parts
    e = W[-cols:]
    parts.append(tube(G[-1] - way[-1] * .003, .0050, e, zone, 5, True, up=way[-1]))
    # inside its mouth: the plates' lining
    i = face_out(sheet(np.stack([G[-1] - way[-1] * .005, G[-3] - way[-3] * .009]), 2, cols, np.concatenate([e, W[-3 * cols:-2 * cols]]), 'plates' if set_ else 'cloth_dark', wrap=True), np.concatenate([-way[-1], -way[-3]]))
    i.side[:] = 1
    parts.append(i)
    # the stitched line over its hem
    j = int(np.argmin(np.abs(y - (long - .017) * k)))
    parts.append(tube(G[j] + way[j] * .0006, .0015, W[j * cols:(j + 1) * cols], 'cloth_dark', 3, True, up=way[j]))
    if set_:
        n = 2 * round((2 * np.pi * .078 * k) / set_['step'] / 2)
        L = Sheet(G, way, np.arange(cols + 1) / cols * n, (y - .010 * k) / (set_['row'] * k), True, set_['staggered'])
        ok = lambda c, r, p: (np.sin(c / n * 2 * np.pi) * out > np.where(r > 1, -.45, .15)) & (r * set_['row'] < long - (.034 if set_ is OCHRE else .026) - .010) & (r >= 0)
        kit.rivets[name] = (L, *L.studs(ok), set_['r'])
    return parts


def crowned(kit, t, G, way, W, y, cap):
    """The crown of a sleeve: drawn in from its top row to under the coat's shoulder, so there is no hole to look into."""
    k, out, cols = kit.k, 1 if t == 'l' else -1, G.shape[1]
    S = kit.body.bind[B[t + 'UpperArm']][:3, 3]
    x = np.clip(G[0][:, 0], S[0] - .07 * k, S[0] + .06 * k)
    F = np.linspace(.45, 1, 90)
    z = out * (np.abs(S[2]) - .052 * k)
    a = np.arctan2(z, x - kit.trunk.x0)
    roof = np.array([surface(kit, F, np.full(90, g), .0035) for g in a])
    i = np.argmin(np.abs(np.abs(roof[:, :, 2]) - abs(z)) + (roof[:, :, 1] < S[1] - .03 * k) * 9, 1)
    C = roof[np.arange(cols), i]
    C = G[0] + (C - G[0]) * smooth(.02, .45, cap)[:, None]
    edge = abs(S[2]) - .012 * k              # (how far out the coat's own shoulder goes: body())

    def over_shoulder(p):
        """Laid over the coat's shoulder and sewn on top; past its edge, falling from it."""
        p = p.copy()
        g = np.arctan2(p[:, 2], p[:, 0] - kit.trunk.x0)
        for j in np.nonzero(cap > .02)[0]:
            line = surface(kit, F, np.full(90, g[j]), .0035)
            high = line[line[:, 1] > S[1] - .02 * k]
            if len(high):
                near = high[np.argmin(np.abs(np.abs(high[:, 2]) - min(abs(p[j, 2]), edge)))]
                p[j, 1] += max(0, near[1] - .75 * max(0, abs(p[j, 2]) - edge) - p[j, 1]) * float(smooth(.02, .45, cap[j]))
        return p
    G = G.copy()
    for r, share in enumerate(kit.pick((1, 1, .8, .5, .2), (1, .5), (1,))):
        G[r] += (over_shoulder(G[r]) - G[r]) * (share * smooth(.0, .35, cap))[:, None]
    rows, ways = [], []
    up = unit(np.array([0, 1.0, .5 * out]))
    for q in kit.pick((1.0, .66, .33), (1.0,), (1.0,)):
        p = G[0] * (1 - q) + C * q
        p[:, 1] += np.sin(np.pi * q) * .004 * k * cap
        p = over_shoulder(p)
        rows.append(p)
        ways.append(unit(way[0] * (1 - q) + up * q))
    n = len(rows)
    first = weigh_arm(kit, t, [y[0]], cols)
    return np.concatenate([np.array(rows), G]), np.concatenate([np.array(ways), way]), np.concatenate([first] * n + [W]), np.concatenate([y[0] - .012 * np.arange(n, 0, -1), y])


def weigh_arm(kit, t, y, n):
    """The shoulder's turn shared as the robe's sleeve under it has it."""
    return limbs.weigh_sleeve(kit, t, np.asarray(y, float), n)


# ---- the hung cloth: robe and hem

def shares(kit, phi):
    """Which of the four hinged panels a place round him goes with: its own, and over a hand's breadth between two, both."""
    a = (np.asarray(phi, float) + np.pi) % (2 * np.pi) - np.pi
    b = np.abs(a)
    left = smooth(-r_(10), r_(10), a) * (b < np.pi / 2) + smooth(np.pi + r_(9), np.pi - r_(9), a % (2 * np.pi)) * (b >= np.pi / 2)
    before = 1 - smooth(r_(90), r_(112), b)
    return {'lFront': left * before, 'rFront': (1 - left) * before, 'lBack': left * (1 - before), 'rBack': (1 - left) * (1 - before)}


def weigh(kit, p, phi):
    """Most four bones: the two panels beside a place, each with the segments its height lies between."""
    p = np.asarray(p, float).reshape(-1, 3)
    if kit.far:
        return skirt.weigh(kit, None, p)
    base = weights(len(p), {'pelvis': 1}, kit.bones)
    down = skirt.HINGE * kit.k - p[:, 1]
    out = np.zeros((len(p), kit.bones))
    for n, s in shares(kit, np.asarray(phi).ravel()).items():
        W = skirt.hang.share_out(kit.chains[n], base, down, .027 * kit.k)
        out[:, :W.shape[1]] += W * s[:, None]
    from drape import four
    return four(out / out.sum(1, keepdims=True))


def rounds(kit, n):
    """Even places round him, closer before, between his legs."""
    a = np.linspace(-np.pi, np.pi, n, endpoint=False)
    return a - .28 * np.sin(a) if kit.near else a + 1e-3


def off(kit, y, phi):
    """The robe over the hips' own outline (m): the officer's panels', before and behind, run into one."""
    before = 1 - smooth(r_(75), r_(110), np.abs((phi + np.pi) % (2 * np.pi) - np.pi))
    return .006 * before - .008 * aside(phi) * smooth(.97 * kit.k, .90 * kit.k, np.asarray(y, float))


def robe_fold(kit, Y, A):
    """Soft folds of heavy cloth, from nothing at the belt to a finger deep at the hem (m), outward of the hips' line."""
    if not kit.near:                  # (a crowd man's few straight sides lie inside the round: out before, clear of a stepping knee)
        return .024 * smooth(.88 * kit.k, .62 * kit.k, Y) * (1 - smooth(r_(60), r_(95), np.abs((A + np.pi) % (2 * np.pi) - np.pi)))
    k = kit.k
    low = smooth(.95 * k, ROBE * k, Y)
    ridge = lambda t, p: (1 - np.abs(np.sin(t))) ** p
    side = np.exp(-((np.abs((A + np.pi) % (2 * np.pi) - np.pi) - 1.6) / .45) ** 2)
    lean = .35 * (1 - Y / k)
    uneven = .62 + .38 * np.sin(1.7 * A + 2.1) * np.cos(A * .9 + .4)      # (deep here, nearly flat there)
    return low * uneven * (.0290 * ridge(A * 3 + .7 * np.sin(A + .5) + lean, 1.7) + .0130 * ridge(A * 5.5 + 1.2 - lean * 1.6 + .5 * np.sin(3 * A), 2.2) + .0030 * np.sin(A * 13 + 11 * Y)) * (1 - .9 * side)


def robe(kit):
    k = kit.k
    n = kit.pick(72, 14, 8)
    phi = rounds(kit, n)
    top, hem_ = .955 * k, ROBE * k
    y = skirt.rows_of(kit, top, hem_, 14) if kit.near else np.linspace(top, hem_, kit.pick(0, 5, 3))
    Y, A = np.meshgrid(y, phi, indexing='ij')
    low = smooth(.93 * k, hem_, Y)
    side = np.exp(-((np.abs(A) - 1.6) / .5) ** 2)
    # it falls in broad soft folds, deeper to the hem
    fold = robe_fold(kit, Y, A)
    p, nn = skirt.ring(kit, Y, A, off(kit, Y, A) + fold)
    p[..., 1] += ((.010 * np.sin(A * 2 + 1) + .006 * np.sin(A * 5 + .6) - .0045 * np.abs(np.sin(A * 5.5 + 1.2))) * k * smooth(.55 * k, hem_, Y)) if kit.near else 0
    q, m3 = p.reshape(-1, 3), nn.reshape(-1, 3)
    W = weigh(kit, q, A)
    sw = skirt.sway_at(kit, q[:, 1])
    m = face_out(sheet(q, len(y), n, W, 'sleeve', wrap=True, sway=sw), m3)
    parts = [m]
    if kit.near:
        i = m.copy(q - m3 * .003)
        i.f, i.side = m.f[:, ::-1], np.ones(len(m.f), int)
        row = np.repeat(np.arange(len(y) - 1), n * 2)
        parts.append(i.keep(y[row + 1] < .70 * k))
        e = slice(-n, None)
        parts.append(tube(q[e] - m3[e] * .0015, .0028, W[e], 'sleeve', 4, True, up=m3[e], sway=sw[e]))
        # the wrapped front's edge, down his right side of the middle
        yy = y[1:]
        a = np.full(len(yy), -.30)
        q2, n2 = skirt.ring(kit, yy, a, off(kit, yy, a) + robe_fold(kit, yy, a) + .0012)
        parts.append(tube(q2, .0026, weigh(kit, q2, a), 'sleeve', 4, up=n2, sway=skirt.sway_at(kit, q2[:, 1])))
    return parts


def collar(kit):
    """The robe's collar standing out of the coat's neck, crossed before: a soft band of its cloth up the neck, so none of it is bare behind."""
    k = kit.k
    rows, cols = kit.pick((6, 40), (3, 10), None)
    a = np.linspace(-np.pi, np.pi, cols, endpoint=False)
    base = surface(kit, neckline(kit, a) + .004, a, -.013)
    neck = kit.body.bind[B['neck']][:3, 3]
    out = unit((base - neck) * [1, 0, 1])
    c = np.cos(a)
    # (high behind, low at the throat; it leaves the coat's wide neck and lies near the man's own)
    top = (1.440 + .066 * smooth(.45, -.8, c)) * k
    near_ = np.stack([neck[0] + out[:, 0] * .075 * k, top, neck[2] + out[:, 2] * .072 * k], 1)
    t = np.linspace(0, 1, rows)
    G = np.array([base * (1 - q) + near_ * q + out * (.010 * np.sin(np.pi * q ** .7) + (.0016 * np.sin(a * 5 + q * 7) if kit.near else 0 * a)[:, None]) * k for q in t])
    N = np.tile(unit(out + [0, .35, 0]), (rows, 1))
    turn = np.repeat(.75 * smooth(0, 1, t), cols)
    W = weights(rows * cols, {'chest': 1 - turn, 'neck': turn}, kit.bones)
    parts = [face_out(sheet(G, rows, cols, W, 'sleeve', wrap=True), N)]
    if kit.near:
        # (its inside, seen past the throat)
        m = parts[0]
        i = m.copy(m.v - N * .0015)
        i.f, i.side = m.f[:, ::-1], np.ones(len(m.f), int)
        parts.append(i)
        e = slice(-cols, None)
        parts.append(tube(G[-1], .0032, W[e], 'sleeve', 5, True, up=out))
        # the left side crossed over the right
        f = np.linspace(0, 1, 7)
        ang = -.42 + .62 * f
        i = lambda q, g: np.array([np.interp(x, np.append(a, np.pi), np.append(g[:, j], g[0, j])) for x in q for j in range(3)]).reshape(-1, 3)
        line = np.array([(i([w], G[0]) * (1 - h) + i([w], G[-1]) * h)[0] for w, h in zip(ang, f)])
        o = i(ang, out)
        parts.append(tube(line + o * .0085 * k, .0028, weights(7, {'chest': 1 - .75 * f, 'neck': .75 * f}, kit.bones), 'sleeve', 4, up=o))
    return parts


def aside(a):
    """1 at his sides, where the arms hang."""
    return np.exp(-((np.abs((np.asarray(a, float) + np.pi) % (2 * np.pi) - np.pi) - r_(97)) / r_(26)) ** 2)


def robe_top(kit, y, a):
    """(the robe's folds under it, smoothed out: a stiff coat lies over them)"""
    return .012 * smooth(.95 * kit.k, ROBE * kit.k, np.asarray(y, float)) * (1 - aside(a)) if kit.near else 0


HEM_OUT = .0135                   # the coat's hem over the robe


def hem(kit, plain, set_=None, name=None):
    """The coat below the belt: from edge to edge of its front opening, the corners rounded off."""
    k = kit.k
    n = kit.pick(101 if plain else 67, 13, 7)
    lo, hi = r_(5), 2 * np.pi - r_(5)
    phi = np.linspace(lo, hi, n)
    if kit.near:
        phi = phi + .28 * np.sin(phi) * -1 * np.sin(np.clip((phi - lo) / (hi - lo), 0, 1) * np.pi)
    b = np.minimum(phi, 2 * np.pi - phi)                    # from the front, round
    top = (skirt.TOP + .004) * k
    foot = (HIPS + .070 * np.clip(1 - (b - lo) / r_(20), 0, 1) ** 2.2) * k      # (the corners cut round)
    t = np.linspace(0, 1, kit.pick(13, 3, 2))[:, None]
    Y = top + (foot[None] - top) * t
    # the two fronts part towards the hem
    part = lo + r_(13) * smooth(.98 * k, HIPS * k, Y)
    A = np.where(phi <= np.pi, part + (phi - lo) * (np.pi - part) / (np.pi - lo), 2 * np.pi - (part + (2 * np.pi - phi - lo) * (np.pi - part) / (np.pi - lo)))
    slack = .0032 * np.sin(A * 9 + 1) * smooth(.98 * k, .86 * k, Y) + (0 if not plain else quilt(A) * smooth(1.01 * k, .97 * k, Y)) if kit.near else 0
    put = lambda y, a, o=0.0: skirt.ring(kit, y, a, off(kit, y, a) + HEM_OUT + robe_top(kit, y, a) + .009 * smooth(1.01 * k, .90 * k, y) * (1 - aside(a)) - .0085 * aside(a) * smooth(1.0 * k, .93 * k, y) + (.010 if kit.far else .004 if kit.crowd else 0) + o)
    p, nn = put(Y, A, slack)
    if kit.near and set_:
        # (its rows level, as if its corners were square; a head only where there is cloth)
        flat_, fn = put(top + (HIPS * k - top) * t, lo + r_(6) + (phi - lo) * (np.pi - lo - r_(6)) / (np.pi - lo) * 1.0)
        side = set_['edge'] - .012
        L = flat(flat_, fn, set_['step'], set_['row'], (side, side, .026, .040 if set_ is OCHRE else .020), set_['staggered'])

        def ok(c, r, p):
            a = np.arctan2(p[:, 2], p[:, 0] - kit.trunk.x0) % (2 * np.pi)
            b = np.minimum(a, 2 * np.pi - a)
            return (p[:, 1] > (HIPS + .070 * np.clip(1 - (b - lo) / r_(20), 0, 1) ** 2.2 + .018) * k) & (b > lo + r_(13) * smooth(.98 * k, HIPS * k, p[:, 1]) + (.05 if set_ is not OCHRE else .20)) & (p[:, 1] < .975 * k)
        at, way = L.studs(ok)
        kit.rivets[name] = (L, at, way, set_['r'])
        p = dimpled(kit, p.reshape(-1, 3), nn.reshape(-1, 3), at).reshape(p.shape)
    q, m3 = p.reshape(-1, 3), nn.reshape(-1, 3)
    zone = 'cloth' if plain else kit.pick('hemp', 'riveted', 'riveted')
    W = weigh(kit, q, A)
    sw = skirt.sway_at(kit, q[:, 1])
    m = sheet(p, len(t), n, W, zone, kit.pick(.0065, 0, 0), m3, inner_zone='cloth_dark' if plain else 'plates', sway=sw)
    if not kit.near:
        return [face_out(m, m3)]
    parts = [m]
    # bound edges, and the stitched line inside them
    ring_ = lambda g: np.concatenate([g[:, 0], g[-1, 1:], g[-2::-1, -1]])
    wq, wn = resample(ring_(p), 90, False, (ring_(nn),))
    a = np.arctan2(wq[:, 2], wq[:, 0] - kit.trunk.x0)
    parts.append(tube(wq - unit(wn) * .003, .0046, weigh(kit, wq, a), zone, 4, up=unit(wn), sway=skirt.sway_at(kit, wq[:, 1])))
    inn = lambda g: np.concatenate([g[:-1, 1], g[-2, 1:-1], g[-2::-1, -2]])
    wq, wn = resample(inn(p), 80, False, (inn(nn),))
    a = np.arctan2(wq[:, 2], wq[:, 0] - kit.trunk.x0)
    parts.append(tube(wq + unit(wn) * .0006, .0015, weigh(kit, wq, a), 'cloth_dark', 3, up=unit(wn), sway=skirt.sway_at(kit, wq[:, 1])))
    return parts


# ---- the patch on the back

# 天兵, brushed: each stroke its middle line and its half width along it, on a square two wide (x to the reader's right, y up). As one reads them from behind him.
STROKES = [
    [(-.24, .78, .035), (.05, .82, .045), (.27, .86, .03)],
    [(-.50, .50, .035), (0, .55, .05), (.50, .60, .035)],
    [(.03, .82, .04), (-.01, .55, .05), (-.16, .28, .04), (-.42, .08, .012)],
    [(.0, .50, .035), (.14, .28, .05), (.46, .07, .06), (.52, .06, .01)],
    [(.22, -.05, .05), (.02, -.10, .045), (-.16, -.16, .02)],
    [(-.20, -.12, .04), (-.23, -.30, .045), (-.25, -.50, .04)],
    [(-.20, -.29, .03), (.02, -.27, .035), (.24, -.26, .025)],
    [(.10, -.27, .035), (.10, -.38, .04), (.09, -.50, .04)],
    [(-.58, -.53, .035), (0, -.50, .05), (.60, -.47, .04)],
    [(-.12, -.58, .045), (-.24, -.72, .04), (-.46, -.86, .012)],
    [(.10, -.57, .03), (.26, -.70, .05), (.46, -.86, .055)],
]


def patch(kit):
    """The round cloth on his back. The strokes are parted from the rest by their zone ('ink'): the game lays them the way they read."""
    T, k = kit.trunk, kit.k
    n = kit.pick(28, 8, 0)
    y0, r = PATCH[0] * k, PATCH[1] * k

    def on(z, y, out):
        """A place on his back by its height and its distance from the middle, the same on both sides."""
        z, y = np.atleast_1d(z), np.atleast_1d(y)
        a = np.pi - np.arctan2(np.abs(z), .125 * k)
        for _ in range(12):
            q = surface(kit, s_at(kit, y, a), a)
            a = np.clip(a + (np.abs(q[:, 2]) - np.abs(z)) * 5, np.pi / 2, np.pi)
        L, R = surface(kit, s_at(kit, y, a), a, out), surface(kit, s_at(kit, y, -a), -a, out)
        q = (L + R * [1, 1, -1]) / 2
        q[:, 2] = z
        q[:, 1] = y
        return q
    th = np.arange(n) * 2 * np.pi / n
    rings = kit.pick((1.03, 1.0, .72, .40), (1.0,), None)
    lift = kit.pick((.0010, .0052, .0054, .0054), (.007,), None)
    G = np.array([on(np.sin(th) * r * q, y0 + np.cos(th) * r * q, h) for q, h in zip(rings, lift)])
    c = on(0.0, y0, lift[-1])
    v = np.concatenate([G.reshape(-1, 3), c])
    from core import grid_faces
    f = grid_faces(len(rings), n, wrap=True) if len(rings) > 1 else np.zeros((0, 3), int)
    o = (len(rings) - 1) * n
    f = np.concatenate([f, [[o + i, o + (i + 1) % n, len(v) - 1] for i in range(n)]])
    one = lambda c_: weights(c_, {'chest': 1}, kit.bones)
    m = face_out(Mesh(v, f, T.weigh(v, kit.bones), 'patch', np.stack([v[:, 2], -v[:, 1]], 1)), np.tile([-1.0, 0, 0], (len(v), 1)))
    out = [m]
    if not kit.near:
        return out
    e = on(np.sin(th) * r * .91, y0 + np.cos(th) * r * .91, .0057)
    out.append(tube(e, .0009, T.weigh(e, kit.bones), 'wood', 3, True, up=np.tile([-1.0, 0, 0], (n, 1))))
    for s in STROKES:
        q = np.array(s, float)
        t = np.linspace(0, 1, 9)
        at = np.linspace(0, 1, len(q))
        from core import keyed
        x, y, w = (keyed(np.stack([at, q[:, i]], 1), t, True) if len(q) > 2 else np.interp(t, at, q[:, i]) for i in range(3))
        d = unit(np.stack([np.gradient(x), np.gradient(y)], 1))
        across = np.stack([-d[:, 1], d[:, 0]], 1) * w[:, None] * 1.15
        pts = np.stack([np.stack([x, y], 1) + across, np.stack([x, y], 1) - across], 1).reshape(-1, 2) * r * .84
        # (the reader's right, behind him, is his own right: -z)
        g = on(-pts[:, 0], y0 + pts[:, 1], .0062)
        out.append(face_out(sheet(g, 9, 2, T.weigh(g, kit.bones), 'ink'), np.tile([-1.0, 0, 0], (18, 1))))
    return out


