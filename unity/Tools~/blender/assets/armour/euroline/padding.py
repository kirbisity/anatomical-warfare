"""The quilted coat: linen in layers, stitched across into soft rolls, close at the neck and the wrist, its skirt to the hip or to mid-thigh. Under the brigandine only its sleeves, its
collar and a hand's breadth of its foot are seen (photograph 29, the man in the kettle hat); under a breastplate all of it is (the other man). Alone it is the poor man's jack."""
import numpy as np
from coat import armhole
from core import B, Mesh, keyed, smooth, unit, weights
from drape import four
from shapes import Limb, clip, face_out, sheet, tube
from shells import cloth, hole, quilt, sway, tucked, weigh

r_ = np.radians
ROLL = .040                       # from one line of stitches to the next (m)
SHORT, LONG = .762, .690          # its foot: a hand under the brigandine; mid-thigh


def rolls(at, deep, pitch=ROLL):
    """Wadding between two lines of stitches, `at` m along (m out; 0 at a line): flat, drawn in close at the stitches."""
    return deep * np.abs(np.sin(np.pi * np.asarray(at, float) / pitch)) ** .42


def quilting(d, a, side=1, deep=.0108):
    """A sleeve's stitching (photograph 29): lines a finger or two apart that wander, lean round the arm and die out, the cloth between them hardly raised; creased across at the elbow
    (m out). `d`: m down the arm, `a`: round it."""
    lean = .036 * np.sin(a + 1.1 * side) + .007 * np.sin(2 * a - 26 * d) + .005 * np.sin(3 * a + 55 * d + side)
    line = np.abs(np.sin(np.pi * (d + lean) / .041)) ** .45
    fade = .45 + .55 * np.clip(.5 + .8 * np.sin(2 * a + 17 * d + 2 * side) * np.sin(31 * d + a), 0, 1)
    return deep * (line - 1) * fade


def crumple(a, b):
    """The small creases of stuffed cloth, never twice the same (-1..1)."""
    return .4 * np.sin(5 * a + 31 * b) * np.sin(23 * b + 2 * np.sin(3 * a)) + .3 * np.sin(4 * a - 47 * b + 1.3) + .5 * np.sin(2 * a + 83 * b + 3 * np.sin(2 * a - 19 * b)) * np.sin(3 * a + 7 * b + .4)


def torso(kit):
    """From the belt to the neck, its armholes closed by its own sleeves."""
    S, near = quilt(kit), kit.near
    cols = kit.pick(56, 12, 7)
    phi = np.linspace(-np.pi, np.pi, cols, endpoint=False)
    y = np.linspace(1.330, 1.02, kit.pick(41, 4, 3))
    # (over the shoulders by the shell's own measure, up to the neck's hole)
    s0 = S.s(np.full(cols, y[0]), phi)
    neck = .985 - .018 * np.maximum(np.cos(phi), 0) ** 2
    rows = []
    for t in np.linspace(1, 0, kit.pick(9, 3, 2))[:-1]:
        rows.append(S.up(s0 + (neck - s0) * t, phi, rolls((1 - t) * .16 + .01, .0055) - .003 if near else .002))
    for v in y:
        rows.append(S.on(np.full(cols, v), phi, rolls(v, .0065) - .0035 + .0012 * crumple(phi, v) if near else .002))
    parts = cloth(kit, np.array([r[0] for r in rows]), np.array([r[1] for r in rows]), phi, 'sleeve', wrap=True)
    m, _ = clip(parts[0], armhole(kit, parts[0].v) + (.16 if near else .5))
    parts = [m]
    return parts


def laces(kit):
    """Its front: the edge, and the points it is tied with (not under a brigandine: they would stand through it)."""
    S, parts = quilt(kit), []
    if kit.near:
        v = np.linspace(1.035, 1.372, 26)
        p, n = S.on(v, 0 * v, .0036)
        parts.append(tube(p, .0028, weigh(kit, p), 'sleeve', 4, up=n))
        for h in np.arange(1.09, 1.36, .062):
            p, n = S.on(np.full(4, h), np.linspace(-.13, .05, 4), .0062)
            parts.append(tube(p, .0021, weigh(kit, p), 'leather', 4, up=n))
    return parts


def collar(kit):
    """A low standing collar, stitched in upright rolls, a little open at the throat."""
    if kit.far:
        return []
    k, cols = kit.k, kit.pick(44, 9, 0)
    phi = np.linspace(.09, 2 * np.pi - .09, cols)            # (from the throat round: its two ends nearly meet before)
    S = quilt(kit)
    c, s = np.cos(phi), np.sin(phi)
    G = [S.up(.980 - .012 * np.maximum(c, 0) ** 2, phi, .0010)[0]]
    for y, f, b, w in kit.pick(((1.424, .078, .094, .086), (1.440, .071, .083, .075), (1.454, .069, .078, .071), (1.459, .065, .074, .067)), ((1.452, .071, .080, .073),), ()):
        r = ((np.abs(c) / np.where(c > 0, f, b)) ** 2.1 + (np.abs(s) / w) ** 2.1) ** (-1 / 2.1) + (rolls(phi * .085, .0045, .021) if kit.near and y < 1.457 else 0)
        dip = .026 * np.clip(c, 0, 1) ** 3
        G.append(np.stack([-.012 + r * c + (y - 1.42) * .10, y - dip + .012 * (1 - c), r * s], 1) * k)
    G = np.array(G)
    n = unit((G - G.mean(1, keepdims=True)) * [1, .2, 1])
    v = np.repeat(np.linspace(0, 1, len(G)), cols)
    W = weights(len(v), {'chest': 1 - smooth(.2, .85, v), 'neck': smooth(.2, .85, v)}, kit.bones)
    m = face_out(sheet(G.reshape(-1, 3), len(G), cols, W, 'sleeve'), n.reshape(-1, 3))
    if not kit.near:
        return [m]
    inner = m.copy(m.v - n.reshape(-1, 3) * .006)
    inner.f, inner.side = m.f[:, ::-1], np.ones(len(m.f), int)
    return [m, inner]


def skirt_(kit, foot, top=1.045):
    """Its skirt, stitched across and, at every hand's breadth, down; open at the sides from the hip (photograph 29)."""
    S, near = quilt(kit), kit.near
    cols = kit.pick(64, 13, 8)
    phi = np.linspace(-np.pi, np.pi, cols, endpoint=False)
    pitch = ROLL * 1.15
    y = np.linspace(top, foot, max(2, int(round((top - foot) / pitch))) * 4 + 1 if near else kit.pick(0, 4 if foot < .75 else 3, 2))
    Y, A = np.meshgrid(y, phi, indexing='ij')
    if foot > .75:                    # (the short one cut up at the sides, where a leg thrown back comes out: photograph 29's is open there)
        up = foot + .046 * np.exp(-((np.abs(A) - r_(98)) / r_(24)) ** 2)
        Y = top + (Y - top) * (top - up) / (top - foot)
    o = .001
    wide = .0045 * np.exp(-((np.abs(A) - r_(95)) / r_(40)) ** 2) * smooth(.97, .90, Y)          # (over the widest of his thighs)
    if near:
        o = rolls(Y - foot, .0062, pitch) * (.40 + .60 * np.abs(np.sin(A * 8)) ** .4) - .003 + .0022 * crumple(A, Y)
        o = o + .0045 * smooth(.92, .70, Y) * np.sin(A * 4 + .8)      # (it stands off the thighs in broad waves)
        o = o * smooth(top, top - .045, Y) - .002 + wide
    p, m3 = S.on(Y, A, o)
    parts = cloth(kit, p, m3, phi, 'sleeve', wrap=True, deep=6, thick=.010)
    if near:
        e = p[-1] - m3[-1] * .004
        parts.append(tube(e, .0062, weigh(kit, e, phi), 'sleeve', 6, True, up=m3[-1], sway=sway(kit, e)))
        for side in (1, -1):          # the vents
            v = np.linspace(min(.90, foot + .14), foot + (.004 if foot < .75 else .050), 12)
            q, w = S.on(v, np.full(12, side * r_(96)), .0052)
            parts.append(tube(q, .0030, weigh(kit, q), 'cloth_dark', 4, up=w, sway=sway(kit, q)))
    return parts


# the arm's half breadth in the sleeve: down the upper arm from the shoulder's joint, and down the forearm from the elbow
UPPER = [(.0, .0420), (.06, .0430), (.085, .0445), (.12, .0472), (.17, .0512), (.24, .0530), (.31, .0512)]          # (thin over the shoulder, full below it)
FORE = [(-.02, .0520), (.03, .0515), (.08, .0500), (.14, .0445), (.19, .0390), (.225, .0352), (.26, .0335)]


def weigh_arm(kit, t, y, n):
    """By the place down the arm: the chest's at the coat's armhole, then the shoulder's turn shared out over a hand's breadth below the joint, so that the cloth hangs in one line from the
    neck to the elbow whichever way the arm goes; then the elbow's."""
    up = kit.body.lengths['upperArm']
    W = np.zeros((len(y), kit.bones))
    for a, b, lo, hi, c in (('chest', t + 'UpperArm', -.045 * kit.k, .165 * kit.k, (0, .25, .5, .75, 1)), (t + 'UpperArm', t + 'Forearm', up - .055 * kit.k, up + .055 * kit.k, (0, .25, .5, .75, 1))):
        first = a == 'chest'
        if not kit.near:
            c = ((0, .5, 1) if kit.crowd else (0, 1))
        bones = [kit.mix(a, b, q) for q in c]
        W = np.pad(W, ((0, 0), (0, kit.bones - W.shape[1])))
        s = np.clip((np.asarray(y, float) - lo) / (hi - lo), 0, 1)
        s = (s * s * (3 - 2 * s) if first else s) * (len(c) - 1)
        have = np.ones(len(s)) if first else W[:, B[a]].copy()
        if not first:
            W[:, B[a]] = 0
        for i, q in enumerate(bones):
            W[:, q] += have * np.clip(1 - np.abs(s - i), 0, 1)
    return np.repeat(W / W.sum(1, keepdims=True), n, 0)


def bare(kit, t):
    """His upper arm without the game's own shirt."""
    key = t + 'UpperArm bare'
    if key not in kit.limb:
        kit.limb[key] = Limb(kit.body, t + 'UpperArm', [t + 'Clavicle'], under=('skin',))
    return kit.limb[key]


def sleeve(kit, side, t, zone='sleeve', over=0.0, last=None, quilted=True, puff=0.0, first=None):
    """Set in under the coat's shoulder, full to the elbow, close at the wrist; rolls run round it, leaning a little, two fingers apart. `over`: so much wider
    (another's sleeve over it), only as far as `last` m from the shoulder's joint, and plain. `puff`: its head stuffed out so far (photographs 57, 59, 71),
    drawn in by a seam a hand below the shoulder. `first`: only from so far down (what is seen of it under a mail sleeve: the rest would stand through the rings)."""
    k, U, F = kit.k, bare(kit, t), kit.of(t + 'Forearm')
    long = U.length / k
    cols = kit.pick(18, 8, 5)
    az = np.arange(cols) * 2 * np.pi / cols
    out = -1 if t == 'l' else 1           # (the arm's own frame has its across to the body's side)
    cap = np.clip(np.sin(az) * out, 0, 1)
    y = kit.pick(np.concatenate([np.linspace(START, long - .055, 20), long + np.linspace(-.045, .045, 9), long + np.linspace(.055, .248, 22)]), np.array([START, .20, long, long + .10, long + .245]), np.array([START, long, long + .24]))
    if last:
        y = np.append(y[y < last - .008], last)
    if first and not kit.far:
        y = np.append(first, y[y > first + .008])
    G = []
    for v in y:
        e = v - long
        a, b = (None, None)
        s = float(smooth(-.050, .050, e))
        for L, keys, at, floor in ((U, UPPER, v, .002), (F, FORE, e, .004)):
            if (s >= 1 and L is U) or (s <= 0 and L is F):
                continue
            c = np.full(cols, at * k)
            r = keyed(keys, np.array([at]), True)[0] * k * (1 - .05 * np.cos(az) ** 2)
            if L is F or at > .125:   # (above, his own shoulder is not drawn, and its breadth would stand out as a ledge)
                r = np.maximum(r, L.radius(c, az, wide=.012) + floor)
            r = r + kit.pick(0, .003, .004) + over * (1 - .35 * cap * float(smooth(.22, .08, v)))
            if L is U:                # (close over the shoulder's point)
                r = r - .0075 * k * smooth(.17, .07, at) * cap
                if puff:
                    r = r + puff * k * (.45 + .55 * cap) * (np.exp(-((at - .085) / .036) ** 2) * (1 + (.10 * np.cos(az * 7) if kit.near else 0)) - .28 * np.exp(-((at - .150) / .013) ** 2))
            if kit.near:
                w = float(smooth(START - .01, START + .05, v))
                r = r + ((quilting(v, az, side) - .0032 * np.exp(-(e / .055) ** 2) * np.abs(np.sin(np.pi * (e + .008 * np.sin(2 * az)) / .026)) * np.clip(.3 + np.cos(az), 0, 1)) * w if quilted else .0030 * np.sin(v * 70 + 2.5 * np.sin(az + side)) * w) + .0032 * crumple(az, v * side) * w
                r = r - .006 * np.exp(-(e / .022) ** 2) * np.clip(np.cos(az), 0, 1)       # (pinched at the crook)
            p = L.world(c, az, r)
            a, b = (p, b) if L is U else (a, p)
        G.append(a if b is None else b if a is None else a * (1 - s) + b * s)
    G = np.array(G)
    n = unit(G - G.mean(1, keepdims=True))
    if first and not kit.far:
        W, y = weigh_arm(kit, t, y * k, cols), y * k
    else:
        G, n, W, y = headed(kit, t, G, n, weigh_arm(kit, t, y * k, cols), y * k, az, out, .0010 + .25 * over, 1.55 if puff else 1.0)
    shut = lambda g: np.concatenate([g, g[:, :1]], 1)          # (its last column again at the first's place: the weave runs on across the seam)
    parts = [face_out(sheet(shut(G), len(y), cols + 1, shut(W.reshape(len(y), cols, -1)).reshape(len(y) * (cols + 1), -1), zone), shut(n).reshape(-1, 3))]
    if zone == 'mail':                # (its rings in straight files down the arm: a whole number of them round)
        parts[0].uv[:, 0] = np.tile(np.append(az, 2 * np.pi), len(y)) * .360 / (2 * np.pi)
    if kit.near:
        e = W[-cols:]
        if quilted:
            parts.append(tube(G[-1] - n[-1] * .003, .0055, e, zone, 5, True, up=n[-1]))
        i = face_out(sheet(np.stack([G[-1] - n[-1] * (.004 if quilted else 0), G[-5] - n[-5] * (.012 if quilted else .004)]), 2, cols, np.concatenate([e, W[-5 * cols:-4 * cols]]), 'cloth_dark' if quilted else zone, wrap=True), np.concatenate([-n[-1], -n[-5]]))
        i.side[:] = 1
        parts.append(i)
    return parts


START = .085                      # where the sleeve proper begins, down the arm from the shoulder's joint


def headed(kit, t, G, way, W, y, az, out, under, full=1.0):
    """The sleeve's head: one smooth cap from a curve lying `under` the coat round its armhole, drawn over the shoulder into the arm's first ring."""
    from scipy.ndimage import gaussian_filter1d
    k, side, cols = kit.k, 1 if t == 'l' else -1, G.shape[1]
    tucked(kit, np.zeros((1, 3)))         # (makes the shell's places)
    _, q, n = kit.limb['tuck']
    near = q[:, 2] * side > .06 * k
    q, n = q[near], n[near]
    S = kit.body.bind[B[t + 'UpperArm']]
    x, up = (-.014 + .104 * np.cos(az)) * k, S[1, 3] - .045 * k + .134 * k * np.sin(az) * out
    pick = [int(np.argmin((q[:, 0] - a) ** 2 + (q[:, 1] - b) ** 2 + 4 * np.maximum(0, .137 * k - q[:, 2] * side) ** 2)) for a, b in zip(x, up)]
    C, N = (gaussian_filter1d(g[pick], .9 if kit.near else .3, axis=0, mode='wrap') for g in (q, n))
    N = unit(N)
    C = C + N * under * k
    long = np.linalg.norm(G[0] - C, axis=1)[:, None]
    leave = (G[0] - C) - N * np.einsum('ij,ij->i', G[0] - C, N)[:, None]
    leave = unit(leave) * long * .50 * full
    arrive = unit(S[:3, 1]) * long * .55 * full
    rows, ways, h = [], [], kit.pick(np.linspace(0, 1, 11)[:-1], (0.0, .5), (0.0,))
    h = np.asarray(h)
    for u in h:
        rows.append((2 * u ** 3 - 3 * u ** 2 + 1) * C + (u ** 3 - 2 * u ** 2 + u) * leave + (3 * u ** 2 - 2 * u ** 3) * G[0] + (u ** 3 - u ** 2) * arrive)
        ways.append(unit(N * (1 - u) + way[0] * u))
    yy = -.034 * k + (y[0] + .034 * k) * h
    return np.concatenate([np.array(rows), G]), np.concatenate([np.array(ways), way]), np.concatenate([weigh_arm(kit, t, yy, cols), W]), np.concatenate([yy, y])


def build(kit):
    body = torso(kit)
    # (what shows of it round a brigandine's neck and in its armholes)
    c = body[0].v[body[0].f].mean(1)
    yoke = body[0].copy().keep((c[:, 1] > 1.335 * kit.k) | (hole(kit, c) < .55))
    out = {'quilt.laces': laces(kit), 'quilt.yoke': [yoke], 'quilt.body': body, 'quilt.collar': collar(kit), 'quilt.hem': skirt_(kit, SHORT, .880 if kit.near else 1.045), 'quilt.skirt': skirt_(kit, LONG)}
    for side, t in ((1, 'l'), (-1, 'r')):
        out[t + 'Sleeve.quilt'] = sleeve(kit, side, t)
        out[t + 'Sleeve.puff'] = sleeve(kit, side, t, puff=.026)
        out[t + 'Sleeve.under'] = sleeve(kit, side, t, first=.225)
    return {n: Mesh.join(p) for n, p in out.items() if p}
