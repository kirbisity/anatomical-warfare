"""What any of them has on: the belt, the purse at it, and the low shoes, tied before (photograph 29)."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, unit, weights
from plates import border, buckle, strap
from shapes import face_out, sheet, studs, tube
from shells import COAT, quilt, weigh

r_ = np.radians


def belt(kit, y0, over):
    """A plain leather belt, buckled a little to his right of the middle, its end hanging."""
    if kit.far:
        return []
    S, n = quilt(kit), kit.pick(56, 13, 0)
    a = np.linspace(-np.pi, np.pi, n, endpoint=False)
    p, m = S.on(y0 - .012 * np.cos(a), a, over)          # (lower before)
    W = weigh(kit, p, a)
    wide, thick = np.array([0, .0155, 0]), .0036
    g = np.stack([p + wide - m * .002, p + wide * .94 + m * thick, p - wide * .94 + m * thick, p - wide - m * .002])
    parts = [face_out(sheet(g, 4, n, np.tile(W, (4, 1)), 'leather', wrap=True), np.tile(m, (4, 1)))]
    if not kit.near:
        return parts
    b = np.array([r_(-9)])
    c, w = S.on(y0 - .012, b, over + thick + .002)
    parts += buckle(c[0], [0, 0, 1.0], w[0], .036, weigh(kit, c, b)[0], 'gilt')
    # the end, put through and let fall
    t = np.linspace(0, 1, 9)
    f = r_(-13 - 13 * np.sin(t * 1.9) / np.sin(1.9))
    q, w = S.on(y0 - .016 - .155 * t ** 1.5, f, over + thick + .0035)
    return parts + [strap(q, w, .027, weigh(kit, q, f), thick=.0032)]


DEEP = [(0, .006), (.2, .020), (.6, .034), (.9, .026), (1, .004)]
HALF = [(0, .046), (.15, .054), (.6, .064), (.9, .058), (1, .044)]


def purse(kit, y0, over):
    """A black leather purse with a flap, before his left hip, clear of the arm; it goes with what the hips' ring does there."""
    if kit.far:
        return []
    S, a = quilt(kit), np.array([r_(60.0)])
    c, n = S.on(np.array([y0 + .004]), a, over + .010)
    c, n = c[0], unit(n[0] * [1, 0, 1])
    # (hung clear of the coat, which spreads below the belt)
    foot = S.on(np.array([y0 - .15]), a, over + .008)[0][0]
    c = c + n * max(0.0, float((foot - c) @ n)) * .6
    s = np.array([n[2], 0, -n[0]])
    w = weigh(kit, np.array([c - [0, .09, 0]]), a)
    rows, cols = kit.pick((9, 9), (3, 3), (0, 0))
    v, u = np.linspace(0, 1, rows)[:, None], np.linspace(-1, 1, cols)[None]
    at = lambda v, half, deep: c + s * (u * half)[..., None] - np.array([0, 1.0, 0]) * (.020 + .150 * v + 0 * u)[..., None] + n * (deep + 0 * u)[..., None]
    many = lambda k: np.tile(w, (k, 1))
    round_ = 1 - np.abs(u) ** 3
    parts = [face_out(sheet(at(v, keyed(HALF, v, True), d), rows, cols, many(rows * cols), 'boot'), np.tile(n * x, (rows * cols, 1))) for d, x in ((keyed(DEEP, v, True) * round_ + .003, 1), (0.0, -1))]
    if not kit.near:
        return parts
    # its flap, rounded, a stud on it; the loops on the belt
    v2 = np.linspace(-.03, .68, 7)[:, None] * (1 - .30 * np.abs(u) ** 2.5)
    F = at(v2, keyed(HALF, np.clip(v2, 0, 1), True) + .003, keyed(DEEP, np.clip(v2, 0, 1), True) * round_ + .008)
    parts.append(sheet(F, 7, cols, many(7 * cols), 'boot', .003, np.tile(n, (7 * cols, 1))))
    e = F[-1]
    parts.append(tube(e, .0022, many(cols), 'boot', 4, up=np.tile(n, (cols, 1))))
    for d in (-.028, .028):
        q = np.array([c + s * d + [0, h, 0] + n * o for h, o in ((-.024, .008), (.004, .010), (.018, .002))])
        parts.append(strap(q, np.tile(n, (3, 1)), .013, many(3), 'boot', .003))
    parts.append(border(studs((e[cols // 2] + n * .002 + [0, .012, 0])[None], n[None], .0045, w, 'gilt', 8, .7, rings=2)))
    return parts


def knife(kit, y0, over):
    """A plain knife in a black sheath before his right hip, its grip of wood, hung by a thong from the belt."""
    if kit.far:
        return []
    S, a = quilt(kit), np.array([r_(-68.0)])
    c, n = S.on(np.array([y0]), a, over + .030)
    foot, _ = S.on(np.array([y0 - .20]), a, over + .036)
    c, n, foot = c[0], unit(n[0] * [1, 0, 1]), foot[0]
    w = weigh(kit, np.array([c - [0, .10, 0]]), a)
    d = unit(foot - c + np.array([-.030, 0, 0]))            # (its point a little behind)
    at = lambda q: np.array([c + d * v for v in q])
    many = lambda k: np.tile(w, (k, 1))
    if not kit.near:
        return [tube(at((-.10, .21)), .013, many(2), 'boot', 4, up=np.tile(n, (2, 1)), squash=.6)]
    N = lambda k: np.tile(n, (k, 1))
    parts = [tube(at((-.004, .05, .12, .19, .212)), np.array([.0165, .0155, .0125, .0080, .0030]), many(5), 'boot', 7, up=N(5), squash=.55),
             tube(at((-.112, -.104, -.070, -.035, -.010)), np.array([.0090, .0125, .0095, .0105, .0095]), many(5), 'wood', 7, up=N(5), squash=.8),
             tube(at((-.012, -.004)), .0165, many(2), 'steel', 8, up=N(2), squash=.7), tube(at((-.118, -.110)), .0105, many(2), 'steel', 8, up=N(2), squash=.8)]
    q = np.array([c + d * .030 + n * .010, c + [0, .012, 0] + n * .006, c + [0, .030, 0] - n * .006])
    return parts + [strap(q, N(3), .012, many(3), 'leather', .003)]


def shoe(kit, side, t):
    """A turned shoe to the ankle, pointed a little, brown, tied over the instep. The foot bone's frame: x up, y to the toe, z across."""
    k, near = kit.k, kit.near
    M = kit.body.bind[B[t + 'Foot']]
    cols = kit.pick(16, 5, 4)
    long, heel, sole = .272, -.064, -kit.body.lengths['ankle'] / k
    u = np.array(kit.pick([0, .006, .025, .06, .12, .19, .26, .33, .40, .48, .57, .66, .75, .83, .90, .95, .985, 1.0], [0, .15, .42, .74, 1.0], [0, .3, .6, 1.0]))
    half = keyed([(0, .004), (.006, .014), (.025, .025), (.07, .032), (.2, .036), (.42, .037), (.66, .049), (.80, .046), (.92, .030), (.98, .012), (1, .002)], u, True)
    top = keyed([(0, .078), (.05, .096), (.12, .108), (.26, .112), (.36, .100), (.48, .080), (.62, .062), (.78, .047), (.92, .032), (1, .016)], u, True)
    if not near:                      # (a blunt toe and heel: drawn to a point they were daggers)
        half, top = np.maximum(half, .022), np.maximum(top, .026)
    bend, lift = -.010 * side * smooth(.3, 1, u), .010 * smooth(.80, 1.02, u) ** 1.6
    a = np.arange(cols) * 2 * np.pi / cols
    ca, sa = np.cos(a), np.sin(a)
    G, W = [], []
    for i, v in enumerate(u):
        x = lift[i] + (top[i] - .004) * (.5 + .5 * np.sign(ca) * np.abs(ca) ** np.where(ca > 0, 1.0, .30)) + .002
        z = bend[i] + half[i] * np.sign(sa) * np.abs(sa) ** .72 * (1 - .36 * np.clip(ca, 0, 1))
        if near:                      # (creased where it bends)
            x = x + .0016 * np.sin(v * 95) * np.clip(ca, 0, 1) * np.exp(-((v - .56) / .13) ** 2)
        G.append(np.stack([sole + x, np.full(cols, heel + long * v), z], 1))
        up = smooth(.040, .100, x) * .75 * (v < .5)
        W.append(weights(cols, {t + 'Shin': up, t + 'Foot': 1 - up}, kit.bones))
    G = np.array(G) * k
    way = (G - G.mean(1, keepdims=True)).reshape(-1, 3) @ M[:3, :3].T
    parts = [face_out(sheet(apply(M, G.reshape(-1, 3)), len(u), cols, np.concatenate(W), 'wood', wrap=True), way)]
    if not near:
        return parts
    f = lambda n: weights(n, {t + 'Foot': 1}, kit.bones)
    put = lambda q: apply(M, (np.asarray(q, float) + [sole, 0, 0]) * k)
    q = np.linspace(0, 1, 15)         # its sole
    hw, be, li = np.interp(q, u, half) + .0022, np.interp(q, u, bend), np.interp(q, u, lift)
    e = np.concatenate([np.stack([li + .0035, heel - .002 + (long + .004) * q, be + x * hw], 1)[::x] for x in (1, -1)])
    # (a flat piece of thick hide, its edge standing a little past the upper)
    mid = np.stack([np.tile(li, 2), e[:, 1], np.tile(be, 2)], 1)
    mid[15:, [0, 2]] = np.stack([li, be], 1)[::-1]
    H = np.array([e, e - [.0042, 0, 0], mid - [.0007, 0, 0]])
    n = np.array([np.tile([1.0, 0, 0], (30, 1)), np.tile([-1.0, 0, 0], (30, 1)), np.tile([-1.0, 0, 0], (30, 1))])
    n[0], n[1] = (e - mid) * [0, 1, 1] + [.02, 0, 0], (e - mid) * [0, 1, 1] - [.02, 0, 0]
    parts.append(face_out(sheet(put(H.reshape(-1, 3)), 3, 30, f(90), 'leather', wrap=True), n.reshape(-1, 3) @ M[:3, :3].T))
    c = np.linspace(0, 2 * np.pi, 20, endpoint=False)          # the cuff round the ankle, and the tie
    parts.append(tube(put(np.stack([.108 + .006 * np.cos(c), .006 + .049 * np.cos(c), .034 * np.sin(c)], 1)), .0040, weights(20, {t + 'Shin': .6, t + 'Foot': .4}, kit.bones), 'wood', 5, True))
    s = np.linspace(-1, 1, 7)
    for y, x in ((.034, .108), (.052, .093)):
        parts.append(tube(put(np.stack([x - .022 * s ** 2, 0 * s + y, .026 * s], 1)), .0021, f(7), 'patch', 4))
    for s in (-1, 1):
        parts.append(tube(put([(.110, .036, 0), (.112, .044, .016 * s), (.103, .056, .026 * s), (.106, .044, .012 * s)]), .0018, f(4), 'patch', 4))
    return parts



def ankle_boot(kit, side, t):
    """A boot of dark hide to a hand above the ankle, laced before; its foot the shoe's."""
    from shapes import Limb
    k, near = kit.k, kit.near
    foot = Mesh.join(shoe(kit, side, t))
    zone = foot.zone.astype(str)
    foot.zone = np.where(zone == 'wood', 'boot', zone).astype(object)
    if not near:
        return [foot]
    foot = foot.keep(zone != 'patch')                       # (the shoe's own ties)
    L = Limb(kit.body, t + 'Shin', under=('skin',))
    cols, long = 20, kit.body.lengths['shank'] / k
    az = np.arange(cols + 1) * 2 * np.pi / cols
    G, W = [], []
    ys = long + np.array([-.128, -.124, -.105, -.085, -.065, -.045, -.022, .0])
    for y in ys:
        c = np.full(cols + 1, y * k)
        r = L.radius(c, az, wide=.014)
        r = r * .6 + r.mean() * .4 + (.0185 + .0030 * np.sin((y - long) * 150 + 1.5 * np.sin(az + side)) * smooth(-.13, -.06, y - long) + (.0018 if y < long - .125 else 0)) * k
        G.append(L.world(c, az, r))
        down = float(smooth(-.050, .010, y - long)) * .6
        W.append(weights(cols + 1, {t + 'Shin': 1 - down, t + 'Foot': down}, kit.bones))
    G = np.array(G)
    n = unit(G - G[:, :-1].mean(1, keepdims=True))
    parts = [foot, face_out(sheet(G, len(ys), cols + 1, np.concatenate(W), 'boot'), n.reshape(-1, 3)), tube(G[0][:-1], .0030, W[0][:-1], 'boot', 5, True, up=n[0][:-1])]
    for i in range(1, 7):             # the lace, across from hole to hole
        a = np.linspace(-.42, .42, 5) * (1 if i % 2 else -1)
        at = lambda row, b: np.stack([np.interp(b, np.concatenate([az[cols // 2:-1] - 2 * np.pi, az[:cols // 2]]), np.concatenate([G[row][cols // 2:-1, j], G[row][:cols // 2, j]])) for j in range(3)], 1)
        u = np.linspace(0, 1, 5)[:, None]
        q = at(i, a) * (1 - u) + at(min(i + 1, 7), a) * u if i < 7 else at(i, a)
        parts.append(tube(q + unit(q - G[i][:-1].mean(0)) * .0022, .0016, np.repeat(W[i][:1], 5, 0), 'patch', 4))
    return parts


def build(kit):
    out = {'hipBelt': belt(kit, .984, COAT + .0015), 'belt': belt(kit, 1.035, COAT - .001), 'belt.low': belt(kit, .966, .0060), 'belt.over': belt(kit, 1.030, COAT + .0085), 'purse': purse(kit, 1.035, COAT), 'knife': knife(kit, 1.035, COAT)}
    for side, t in ((1, 'l'), (-1, 'r')):
        out[t + 'Shoe'] = shoe(kit, side, t)
        out[t + 'AnkleBoot'] = ankle_boot(kit, side, t)
    return {n: Mesh.join(p) for n, p in out.items() if p}
