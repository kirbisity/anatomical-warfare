"""What a player knows the generals by at twenty metres: cloth in their own arms (PARTS.md names the sources and the doubts). It stops nothing: in the simulation it is cloth without protection.
The arms are cut as shapes in the cloth itself: the field in the wearer's first tint, its second colour in the fourth, gold in gilt thread, silver in white cloth.
  k00.tabard.*  over the white harness of 1415, from under the aventail to below the hoops, belted
  k80.base.*    a pleated skirt from the belt to mid-thigh over the harness of 1480 (worn in place of its hoops, tassets and mail hem): the fashion of 1500 to 1525
  helmet.crown  Henry's, round the bascinet
  k00.billets   Beaumanoir's, sewn on the covered breast"""
import numpy as np
import skirt
import whiteharness as wh
from core import B, Mesh, keyed, smooth, weights
from drape import Ring
from hang import Capsule
from around import mirrored, oval
from plates import border, buckle
from shapes import face_out, sheet, studs, tube
from trunk import around_, lay_on

r_ = np.radians
GOLD, WHITE = 'gilt_dull', 'felt'
FIELD, SECOND = 'cloth', 'trim'

# ---- the charges, drawn flat: x to the viewer's right, y up, one unit high
LILY = [(0, .50), (.09, .30), (.10, .10), (.07, .0), (.20, .14), (.33, .13), (.38, -.02), (.30, -.10), (.24, -.02), (.16, -.06), (.10, -.14), (.17, -.14), (.17, -.22), (.08, -.22), (.12, -.38), (0, -.50)]
LILY = LILY + [(-x, y) for x, y in LILY[-2:0:-1]]
# (one of a crowd's, seen from 20 m)
LILY_CROWD = [(0, .50), (.13, .10), (.37, .06), (0, -.50), (-.37, .06), (-.13, .10)]
# (the leopard of England: walking, his face to the viewer, a paw raised, the tail over his back)
PASSANT = [(-.70, .20), (-.80, .26), (-.84, .40), (-.76, .52), (-.66, .50), (-.56, .54), (-.46, .50), (-.38, .38), (-.36, .24), (-.12, .15), (.14, .18), (.36, .16), (.52, .20), (.60, .32), (.52, .42), (.30, .40), (.22, .50), (.34, .58), (.46, .52), (.62, .52),
           (.74, .38), (.70, .18), (.62, .04), (.64, -.10), (.56, -.22), (.62, -.36), (.72, -.44), (.46, -.45), (.44, -.32), (.36, -.18), (.24, -.08), (.04, -.12), (-.14, -.12), (-.10, -.34), (.00, -.44), (-.26, -.45), (-.28, -.32), (-.32, -.16),
           (-.46, -.08), (-.60, -.10), (-.80, -.22), (-.92, -.16), (-.86, -.06), (-.94, -.02), (-.80, .02), (-.66, .06)]
PASSANT_CROWD = [(-.84, .50), (-.44, .50), (-.30, .16), (.44, .16), (.66, .50), (.70, .10), (.60, -.45), (.30, -.10), (-.24, -.10), (-.22, -.45), (-.60, -.08), (-.94, -.10)]
# (the lion rampant: upright, three paws before him, mouth open, the tail curled out behind)
RAMPANT = [(-.14, .50), (-.28, .49), (-.40, .42), (-.46, .34), (-.34, .33), (-.40, .26), (-.28, .25), (-.22, .17), (-.34, .16), (-.46, .24), (-.58, .22), (-.52, .16), (-.60, .10), (-.42, .06), (-.24, .04), (-.18, -.02), (-.32, -.06), (-.46, -.02),
           (-.56, -.08), (-.48, -.12), (-.54, -.18), (-.34, -.18), (-.12, -.14), (-.04, -.22), (-.14, -.32), (-.30, -.32), (-.42, -.40), (-.32, -.42), (-.34, -.50), (-.12, -.48), (.02, -.38), (.10, -.34), (.10, -.44), (-.02, -.50), (.28, -.50),
           (.26, -.34), (.26, -.18), (.34, -.12), (.42, .00), (.38, .12), (.30, .20), (.34, .30), (.46, .34), (.42, .42), (.50, .50), (.34, .48), (.24, .38), (.20, .26), (.28, .12), (.26, .02), (.20, .10), (.14, .24), (.08, .38), (-.02, .46)]


def rounded(poly):
    """Its corners cut once, as a needle rounds them."""
    p = np.asarray(poly, float)
    q = np.roll(p, -1, 0)
    return np.stack([p * .78 + q * .22, p * .22 + q * .78], 1).reshape(-1, 2)


def ears(poly):
    """A flat outline as triangles."""
    p = np.asarray(poly, float)
    area = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    left = list(range(len(p)))
    if sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in left) < 0:
        left = left[::-1]
    out = []
    while len(left) > 3:
        for k in range(len(left)):
            i, j, l = left[k - 1], left[k], left[(k + 1) % len(left)]
            if area(p[i], p[j], p[l]) <= 1e-9:
                continue
            if any(area(p[i], p[j], p[q]) >= 0 and area(p[j], p[l], p[q]) >= 0 and area(p[l], p[i], p[q]) >= 0 for q in left if q not in (i, j, l)):
                continue
            out.append([i, j, l])
            left.pop(k)
            break
        else:
            break
    return np.array(out + [left])


def divided(q, f, most):
    """Its long triangles halved until they follow a round cloth: a flat one across a man's flank sinks into it."""
    q, todo, out, mid = list(map(tuple, q)), [tuple(t) for t in f], [], {}
    while todo:
        t = todo.pop()
        e = [np.hypot(q[t[i]][0] - q[t[(i + 1) % 3]][0], (q[t[i]][1] - q[t[(i + 1) % 3]][1]) * .4) for i in range(3)]      # (the cloth is nearly straight up and down)
        i = int(np.argmax(e))
        if e[i] <= most:
            out.append(t)
            continue
        a, b, c = t[i], t[(i + 1) % 3], t[(i + 2) % 3]
        k = (min(a, b), max(a, b))
        if k not in mid:
            mid[k] = len(q)
            q.append(((q[a][0] + q[b][0]) / 2, (q[a][1] + q[b][1]) / 2))
        todo += [(a, mid[k], c), (mid[k], b, c)]
    return np.array(q), np.array(out)


def charge(kit, on, poly, y, phi, high, zone, broad=1.0, lift=.0032):
    """A charge sewn on a cloth. `on`(y, phi, out): places on it, the way out there, what they ride. The viewer's right is the way the azimuth falls."""
    poly = (rounded(poly) if len(poly) > 40 else poly) if kit.near or len(poly) < 9 else LILY_CROWD if poly is LILY else PASSANT_CROWD if poly is PASSANT else poly[::3]
    q = np.asarray(poly, float) * [high * broad, high]
    q, f = divided(q, ears(poly), .036 if kit.near else .2)
    p, _, _ = on(np.array([y]), np.array([phi]), .003)
    r = np.hypot(p[0, 0] + .022, p[0, 2]) / kit.k
    p, n, W = on(y + q[:, 1], phi + q[:, 0] / r, lift if kit.near else .006)          # (the game draws him mirrored: the rig's azimuth runs to the viewer's right there)
    return border(face_out(Mesh(p, f, W, zone), n))


def painted(m, rows, cols, y, phi, zone_of):
    """Each face of a grid in the colour of its place."""
    c = lambda g: (g[:-1, :-1] + g[1:, :-1] + g[:-1, 1:] + g[1:, 1:]) / 4
    z = zone_of(c(y), c(phi))
    m.zone = np.repeat(np.asarray(z, dtype=object).ravel(), 2)
    return m


# ---- the tabard of 1415

TOP, HEM, BELT = 1.362, .800, 1.050
MID = 1.085                       # where the quarters part


def tabard_out(kit, y, phi):
    y, phi = np.broadcast_arrays(np.asarray(y, float), np.asarray(phi, float))
    behind = smooth(1.35, 1.80, np.abs(phi))
    body = kit.pick(.0072, .0225, .012) + .0052 * behind
    hoops = np.interp(y, [.80, .878, .93, .968, 1.006, 1.044, 1.082], [.0165, .0150, .0128, .0105, .0085, .0070, .0055]) * wh.beside(phi, .97) + kit.pick(.0044, .0060, .008)          # (no hoops are worn under it; close at the hips, where the arms hang)
    out = np.where(y > 1.082, body, np.maximum(hoops, body - .001))
    if kit.near:
        arms = 1 - .95 * np.exp(-((np.abs(np.abs(phi) - r_(92)) / r_(24)) ** 2))
        out = out + smooth(1.02, .86, y) * arms * (.0070 * (1 - np.abs(np.sin(phi * 5 + .4))) + .0024 * np.sin(phi * 13)) - .0030 * np.exp(-((y - BELT) / .012) ** 2) + .0022 * np.exp(-((y - 1.075) / .014) ** 2)
    return out


def tabard_on(kit, y, phi, out=0.0):
    y, phi = (np.array(x, float) for x in np.broadcast_arrays(y, phi))
    up = y > 1.060
    o = tabard_out(kit, y, phi) + out
    p, n = np.empty(y.shape + (3,)), np.empty(y.shape + (3,))
    if up.any():
        p[up], n[up] = lay_on(kit, y[up], phi[up], o[up])
    if (~up).any():
        p[~up], n[~up] = around_(kit, y[~up], phi[~up], o[~up])
    turn = (phi.ravel() + np.pi) % (2 * np.pi) - np.pi
    W = skirt.weigh(kit, p.reshape(-1, 3), turn)
    W = np.pad(W, ((0, 0), (0, max(0, kit.bones - W.shape[1]))))
    c = np.zeros(W.shape[1])
    c[B['chest']] = 1
    s = smooth(1.050, 1.085, y).ravel()[:, None]
    return p, n, W * (1 - s) + c * s


def arm_hole(y):
    return r_(keyed([(1.12, 90), (1.170, 84), (1.192, 73), (1.22, 60), (1.26, 50), (1.30, 45), (1.40, 44)], y, True))


def tabard(kit, field, charges):
    """Front and back to the arm-holes, closed below them; its skirt on the mail's own hinges, slit at nothing: it is short."""
    parts = []
    grids = []
    k = kit.pick(1, 0, 0)
    y = np.unique(np.concatenate([np.linspace(TOP, 1.14, kit.pick(9, 3, 2)), [MID, 1.060], np.linspace(1.045, HEM, kit.pick(11, 4, 3))]))[::-1]
    for base in (0.0, np.pi):
        u = mirrored(kit.pick(np.linspace(0, 1, 13), [0, .5, 1], [0, 1]))
        phi = base + u[None] * np.where(y > 1.12, arm_hole(np.maximum(y, 1.12)), r_(90))[:, None]
        if base:                          # (behind it reaches farther in over the shoulder blades)
            phi = base + u[None] * np.where(y > 1.12, r_(180) - np.maximum(arm_hole(np.maximum(y, 1.12)), r_(90)) * 0 - r_(90) - (r_(90) - arm_hole(np.maximum(y, 1.12))) * .85, r_(90))[:, None]
        Y = np.repeat(y[:, None], len(u), 1)
        p, n, W = tabard_on(kit, Y, phi)
        m = face_out(sheet(p.reshape(-1, 3), *Y.shape, W, FIELD, sway=(.25 * smooth(1.0, HEM, Y)).ravel()), n.reshape(-1, 3))
        parts.append(painted(m, *Y.shape, Y, phi, field))
        if kit.near:
            back = m.copy(p.reshape(-1, 3) - n.reshape(-1, 3) * .003)
            back.f, back.side, back.zone = m.f[:, ::-1], np.ones(len(m.f), int), np.array(['cloth_dark'] * len(m.f), dtype=object)
            row = np.repeat(np.arange(len(y) - 1), (len(u) - 1) * 2)
            parts.append(back.keep(row >= len(y) - 4))
            W3 = W.reshape(Y.shape + (-1,))
            for i in (slice(None), 0), (slice(None), -1), (-1, slice(None)):
                e, en, eW = p[i], n[i], W3[i]
                if i[0] != -1:
                    keep = y > 1.11
                    e, en, eW = e[keep], en[keep], eW[keep]
                parts.append(border(tube(e + en * .0006, .0022, eW, GOLD, 3, up=en)))
    on = lambda yy, f, o: tabard_on(kit, yy, f, o)
    if not kit.far:
        parts += [charge(kit, on, *c) for c in charges]
    if kit.near:                          # its belt
        f = np.linspace(-np.pi, np.pi, 41)
        G, N = [], []
        for d, o in ((.0110, .0006), (.0090, .0036), (-.0090, .0036), (-.0110, .0006)):
            p, n, W = tabard_on(kit, np.full(41, BELT + d), f, o)
            G.append(p), N.append(n)
        c = np.zeros((41, kit.bones))
        c[:, kit.mix('pelvis', 'chest', .5)] = 1
        parts.append(face_out(sheet(np.array(G).reshape(-1, 3), 4, 41, np.tile(c, (4, 1)), 'leather'), np.array(N).reshape(-1, 3)))
        p, n, _ = tabard_on(kit, np.full(3, BELT), np.array([-.05, .05, .15]), .0046)
        parts += buckle(p[1], p[2] - p[0], n[1], .030, c[0])
    return Mesh.join(parts)


def quarters(first, second):
    """Quartered as a shield seen from before and from behind: the chief quarter at the viewer's left (which is his right before, his left behind). On the rig 'l' is +z; drawn, his left is the viewer's right."""
    def f(y, phi):
        a = (phi + np.pi) % (2 * np.pi) - np.pi
        left = np.where(np.abs(a) < np.pi / 2, a < 0, a > 0)
        return np.where((y > MID) == left, first, second)
    return f


def lilies(y, phi, size, near=1.0):
    """Three, two and one."""
    d = .29 * size / .075 * near
    return [(LILY, y + size * .62, phi - d, size, GOLD), (LILY, y + size * .62, phi + d, size, GOLD), (LILY, y - size * .62, phi, size, GOLD)]


def leopards(y, phi, size):
    return [(PASSANT, y + d * size * 1.22, phi, size, GOLD) for d in (1, 0, -1)]


def faces(q):
    """Places given for the front, and the same behind."""
    return q + [(c[0], c[1], c[2] + np.pi, *c[3:]) for c in q]


# ---- the pleated skirt of 1500 to 1525

BASE = [(.660, .190, .198, .196), (.72, .189, .197, .195), (.80, .186, .194, .192), (.88, .179, .187, .187), (.95, .167, .174, .177), (1.00, .144, .150, .151), (1.04, .115, .118, .129), (1.066, .0865, .0820, .0950), (1.085, .0845, .0795, .0925)]
WAIST80, FOOT80, PLEATS = 1.070, .690, 20


def base_ring(kit):
    """The skirt's own hinges. The family's ring is made for the bascinet knight's slimmer cuisse and for mail that lies on it: over the Gothic cuisse, high on the outside of the hip, a kneeling
    man's thigh came right through a skirt hung on it. Nobody wears another garment with this one, so nothing can cross it."""
    if 'k80.base' in kit.chains or kit.far:
        return kit.chains.get('k80.base')
    # (it is cut open before and behind, so nothing hangs in the middle: each half has three panels of its own)
    P = {n: (np.sign(v[0]) * r_(FRONT[0]), v[1], FRONT[1], v[3]) if 'Front' in n and kit.near else v for n, v in skirt.panels(kit).items() if n not in ('mid', 'tail') and (kit.near or 'Side' not in n)}          # (in the crowd two: with his shoulders' six, ten hinges are all he may have)
    L = np.array(BASE)

    def line(phi, y):
        r = oval(np.array([phi]), *[np.interp(y / kit.k, L[:, 0], L[:, i]) for i in (1, 2, 3)], n=2.1)[0] - .004
        return np.array([-.022 + r * np.cos(phi), y / kit.k, r * np.sin(phi)]) * kit.k

    def leg(n, more):
        # (how far out his thigh in its cuisse is: more before than beside; `more`: what the skirt clears it by, a centimetre or two, since in a run it is not at rest)
        wide = SIDE if 'Side' in n else .108 if 'Back' in n else .117
        out = []
        for t in 'lr' if n in ('mid', 'tail') else n[0]:
            T = kit.of(t + 'Thigh')
            p = lambda y: T.world(np.array([y * kit.k]), np.array([0.0]), np.array([0.0]))[0]
            out += [Capsule(t + 'Thigh', p(.04), p(.20), (wide + more) * kit.k, (wide + .002 + more) * kit.k), Capsule(t + 'Thigh', p(.20), p(.36), (wide + .002 + more) * kit.k, (wide - .022 + more) * kit.k)]
        return out
    y = np.array([1.040, .865, FOOT80] if kit.near else [1.040, FOOT80]) * kit.k
    loose = {n: ((1, 3) if 'Side' in n else (6, 9)) if kit.near else (3,) for n in P}
    R = Ring(kit, 'k80.base', 'pelvis', {n: v[0] for n, v in P.items()}, line, y, (lambda n: [leg(n, m) for m in (.016, .020)]) if kit.near else (lambda n: [leg(n, .020)]), {n: (v[1],) for n, v in P.items()},
             hold={n: v[2] for n, v in P.items()}, limits=loose, pushed=kit.pick((125, 60), (125,), 0), hang=kit.pick((.55, .5), (.55,), 0), slide=kit.pick((.010, 0.0), (.010,), 0), ground=True)
    kit.chains['k80.base'] = R
    return R


def base_weigh(kit, p, phi, half):
    if kit.far:
        return skirt.weigh(kit, p, phi)
    R = base_ring(kit)
    mine = np.abs(R.faces)
    phi = half * np.clip(phi * half + np.where(phi * half < -np.pi / 2, 2 * np.pi, 0), mine.min(), mine.max())          # (a half knows nothing of the other's legs)
    y = p[:, 1]
    up = smooth(1.045 * kit.k, 1.075 * kit.k, y)
    return R.weigh(weights(len(p), {'pelvis': 1 - .5 * up, 'chest': .5 * up}, kit.bones), y, phi, .026 * kit.k)


def base_on(kit, y, phi, out=0.0, pleated=True, half=None):
    y, phi = (np.array(x, float) for x in np.broadcast_arrays(y, phi))
    L = np.array(BASE)
    r = oval(phi, *[np.interp(y, L[:, 0], L[:, i]) for i in (1, 2, 3)], n=2.1)
    fold = -smooth(1.064, .95, y) * (.0085 if kit.near and pleated else 0) * np.clip(-np.cos(phi * PLEATS), 0, 1) ** .8 * (1 - .9 * np.exp(-((np.abs(np.abs((phi + np.pi) % (2 * np.pi) - np.pi) - r_(95)) / r_(24)) ** 2)))          # (smooth at the hips: his arms hang there, and the thigh lies close)
    r = r + fold + out
    c, s = np.cos(phi), np.sin(phi)
    p = np.stack([-.022 + r * c, y, r * s], -1) * kit.k
    turn = (phi.ravel() + np.pi) % (2 * np.pi) - np.pi
    W = base_weigh(kit, p.reshape(-1, 3), turn, np.where(turn < 0, -1, 1) if half is None else half)
    return p, np.stack([c, .15 + 0 * c, s], -1), np.pad(W, ((0, 0), (0, max(0, kit.bones - W.shape[1]))))


def lapped(kit, y, phi):
    """How far his left half lies out where it goes over the other."""
    a = (phi + np.pi / 2) % (2 * np.pi) - np.pi / 2
    return .0075 * smooth(LAP * 2, LAP, np.minimum(a, np.pi - a)) * smooth(1.05, 1.0, y) * (a > -LAP * 1.01) * (a < np.pi + LAP * 1.01) if kit.near else 0.0


def base(kit, field, charges, lines=()):
    """`lines`: heights its colours part at."""
    cols = kit.pick(PLEATS * 2, 7, 8)
    y = np.unique(np.round(np.concatenate([kit.pick([WAIST80, 1.058, 1.045, 1.028, 1.005], [WAIST80, 1.02], [WAIST80]), np.linspace(.975, FOOT80, kit.pick(8 if len(lines) < 4 else 5, 3, 2)), lines]), 4))[::-1]
    parts = []
    for half in (1, -1) if not kit.far else (0,):
        # (two halves, open before and behind as a rider's were: the steel skirt that copies one is cut out there for the saddle, Met 22285; standing, his left laps over)
        way = np.linspace(-LAP, np.pi + LAP, cols + 3) if half > 0 and kit.near else np.linspace(0, np.pi, cols + 1)
        phi = half * way if half else np.linspace(-np.pi, np.pi, cols + 1)
        Y, F = np.repeat(y[:, None], len(phi), 1), np.repeat(phi[None], len(y), 0)
        p, n, W = base_on(kit, Y, F, lapped(kit, Y, F) if half > 0 else 0.0, half=half or None)
        g = p.reshape(-1, 3)
        m = face_out(sheet(g, *Y.shape, W, FIELD, sway=(.45 * smooth(1.0, FOOT80, Y)).ravel()), n.reshape(-1, 3))
        parts.append(painted(m, *Y.shape, Y, F, field))
        if kit.near:
            back = m.copy(g - n.reshape(-1, 3) * .003)
            back.f, back.side, back.zone = m.f[:, ::-1], np.ones(len(m.f), int), np.array(['cloth_dark'] * len(m.f), dtype=object)
            row = np.repeat(np.arange(len(y) - 1), (len(phi) - 1) * 2)
            parts.append(back.keep(row >= 5))
            w = W.reshape(Y.shape + (-1,))
            edge = [(slice(4, None), 0), (-1, slice(None, None, 2)), (slice(None, 3, -1), -1)]          # (up the one slit, round the hem, up the other)
            for e in edge:
                parts.append(border(tube(p[e], .0026, w[e], GOLD, 3, up=n[e])))
    on = lambda yy, f, o: base_on(kit, yy, f, o + lapped(kit, yy, f), False)        # (sewn over the pleats)
    if not kit.far:
        parts += [charge(kit, on, *c) for c in charges]
    return Mesh.join(parts)


def bars(edges):
    return lambda y, phi: np.where(np.any([(y < a) & (y > b) for a, b in edges], 0), SECOND, FIELD)


def cross(y, phi):
    """The Order's, white, before, behind and at each side."""
    a = np.abs((phi + np.pi / 4) % (np.pi / 2) - np.pi / 4)
    return np.where((a < r_(11.5)) | ((np.abs(y - CROSS) < .036) & (a < r_(34))), WHITE, FIELD)


CROSS = .846
CORDOBA = [(.930, .882), (.834, .786), (.738, .702)]
MIDDLE = .845
FRONT, SIDE = (47.0, .36), .089       # the front panels' way round and hold; how far out the thigh is beside
LAP = r_(13)                      # how far one half goes over the other at the slits, standing
LIONS = 41.0                      # how far round from the middle a charge stands


def lions(kit):
    """Quartered on each half: silver with a red lion, red with a gold one."""
    out = []
    for b in (0.0, np.pi):
        for s in (-1, 1):
            for up in (1, 0):
                first = (up == 1) == (s < 0)
                out.append((RAMPANT, MIDDLE + (.070 if up else -.078), b + s * r_(LIONS), .130, SECOND if first else GOLD))
    return out


def nemours(y, phi):
    a = (phi + np.pi) % (2 * np.pi) - np.pi
    left = np.where(np.abs(a) < np.pi / 2, a < 0, a > 0)
    return np.where((y > MIDDLE) == left, FIELD, SECOND)


# ---- the crown, the billets

def crown(kit):
    """A plain gold circlet with lilies, round the bascinet above the visor's upper edge."""
    import bascinet
    w = np.zeros((1, kit.bones))
    w[0, B['head']] = 1
    n = kit.pick(32, 8, 6)
    a = np.linspace(0, 2 * np.pi, n, endpoint=False)
    lo, hi = .092, .112
    at = lambda az, y, out: (bascinet.place(kit, bascinet.skull_at(az, y, out)), np.stack([np.cos(az), 0 * az, np.sin(az)], -1))
    parts = []
    g = [at(a, 0 * a + y, o)[0] for y, o in ((lo, .0030), (lo, .0068), (hi, .0068), (hi, .0030))]
    way = at(a, 0 * a + lo, 0)[1]
    ways = [way * .2 - [0, 1, 0], way, way, way * .2 + [0, 1, 0]]
    if not kit.near:
        g, ways = g[1:3], ways[1:3]
    parts.append(face_out(sheet(np.array(g).reshape(-1, 3), len(g), n, np.repeat(w, len(g) * n, 0), 'gilt', wrap=True), np.concatenate(ways)))
    if kit.far:
        return Mesh.join(parts)
    count, size = 8, .052
    lily = LILY if kit.near else LILY_CROWD
    q = np.asarray(lily) * size
    f = ears(lily)
    for i in range(count):
        c = i * 2 * np.pi / count
        for s in (1, -1) if kit.near else (1,):
            # (upright, not leaning in with the skull)
            r = np.linalg.norm((bascinet.skull_at(np.array([c]), np.array([hi]), .0062)[0]) * [1, 0, 1])
            az = c + q[:, 0] / .10
            p = bascinet.skull_at(az, 0 * az + hi, .0062 + .0008 * s)
            p[:, 1] = hi + size * .46 + q[:, 1]
            nn = np.tile([np.cos(c) * s, 0, np.sin(c) * s], (len(q), 1))
            m = face_out(Mesh(bascinet.place(kit, p), f, np.repeat(w, len(q), 0), 'gilt'), nn)
            parts.append(border(m))
    if kit.near:
        c = np.arange(8) * 2 * np.pi / 8 + np.pi / 8
        p, nn = at(c, 0 * c + (lo + hi) / 2, .0072)
        parts.append(border(studs(p, nn, .0062, np.repeat(w, 8, 0), 'trim', 8, .6, rings=2)))
    return Mesh.join(parts)


def billets(kit):
    """Eleven: four, three and four, between the straps of the covered breast and on its skirt."""
    on = lambda y, f, o: wh.lay(kit, y, f, o)
    parts = []
    for y, at in ((1.206, (-47, -20, 28, 55)), (1.106, (-38, 4, 46)), (.966, (-50, -21, 29, 58))):
        for a in at:
            parts.append(charge(kit, on, [(-.5, -.5), (.5, -.5), (.5, .5), (-.5, .5)], y, r_(a), .052, WHITE, .56, .0058))
    return Mesh.join(parts)


def build(kit):
    f, e, s = .080, .061, .32
    chief, foot = 1.172, .935
    france = lambda y, a, near=1.0: lilies(y, a, f, near)
    low = r_(43)            # (below the belt a quarter's charges lie on the front panel, not over its seam: there a kneeling man's thigh drew them out)
    royal = faces(france(chief, -s * 1.15) + leopards(chief + .004, .37, e) + leopards(foot, -low, e) + france(foot, low, .78))
    albret = faces(france(chief, -s * 1.15) + france(foot, low, .78))
    many = [(LILY, y, s * r_(a), .072, GOLD) for j, y in enumerate((.930, .840, .750)) for a in range(15 if j % 2 == 0 else 30, 180, 30) for s in (1, -1)]          # (none across a slit)
    out = {'k00.tabard.england': tabard(kit, quarters(FIELD, SECOND), royal), 'k00.tabard.albret': tabard(kit, quarters(FIELD, SECOND), albret),
           'k80.base.france': base(kit, lambda y, a: np.full(np.shape(y), FIELD, dtype=object), many), 'k80.base.cordoba': base(kit, bars(CORDOBA), [], [v for q in CORDOBA for v in q]),
           'k80.base.nemours': base(kit, nemours, lions(kit), [MIDDLE]), 'k80.base.order': base(kit, cross, [], [CROSS - .036, CROSS + .036]),
           'k80.base.plain': base(kit, lambda y, a: np.full(np.shape(y), FIELD, dtype=object), []), 'helmet.crown': crown(kit)}
    if not kit.far:
        out['k00.billets'] = billets(kit)
    return out


COVERS = {'k80.base.' + n: [('pelvis', .24, .45, 24, 156, 'all'), ('pelvis', .24, .45, -156, -24, 'all'), ('lThigh', -.4, -.08, 24, 156, 'all'), ('rThigh', -.4, -.08, -156, -24, 'all')] for n in ('france', 'cordoba', 'nemours', 'order', 'plain')}      # (his hips only: his hose is seen in the slits)
# who wears what: (the harness's own list, what goes, what comes)
_1480 = {'helmet.k80.bowl', 'helmet.k80.visor', 'helmet.k80.nape', 'k80.bevor', 'k80.fauld', 'k80.mail', 'lK80.tasset', 'rK80.tasset'}


def _dressed():
    import knight1480
    harness = [p for p in knight1480.OUTFITS['knight1480'] if p not in _1480]
    helm = ['helmet.k80.armet', 'helmet.k80.armetVisor', 'k80.gorget']
    out = {n: helm + harness + ['k80.base.' + b] for n, b in (('knight1510', 'plain'), ('general.cordoba', 'cordoba'), ('general.nemours', 'nemours'), ('general.order', 'order'), ('general.france', 'france'))}
    white = [p for p in wh.OUTFITS['white1415'] if p != 'k00.fauld']        # (all under the tabard)
    out['general.england'] = ['helmet.crown'] + white + ['k00.tabard.england']
    out['general.albret'] = white + ['k00.tabard.albret']
    out['general.beaumanoir'] = wh.OUTFITS['covered1351'] + ['k00.billets']
    return out


OUTFITS = _dressed()
