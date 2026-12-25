"""The coat: a sleeveless studded coat of plates (布面甲) from the neck to the belt, its armholes bound, its front closed by toggles, its side
panels bound and tied; the steel gorget and the round chest mirror on it. It bends with the trunk's own three bones, as the body under it."""
import numpy as np
from scipy.ndimage import gaussian_filter1d
from core import B, Mesh, smooth, unit, weights
from shapes import ball, clip, face_out, loops, resample, sheet, studs, tube

OUT = .013                       # the coat's outside over the sleeves and the skin (m)


def drape(kit, s, phi):
    """The cloth's relief (m): full between the belt and the ribs, drawn in at the belt, soft upright folds."""
    T = kit.trunk
    y = T.low + (T.breast - T.low) * np.minimum(np.asarray(s, float) / T.split, 1.0)
    low = smooth(1.03, 1.075, y / kit.k) * (1 - smooth(1.14, 1.24, y / kit.k))
    fold = .5 * np.sin(phi * 17 + 1.1 * np.sin(phi * 3)) + .35 * np.sin(phi * 29 + 2)
    return .013 * low + (fold * .0045 * low if kit.near else 0)


def surface(kit, s, phi, out=0.0):
    return kit.trunk.point(s, phi, OUT + drape(kit, s, phi) + out)


def armhole(kit, p):
    """Above 0 outside the armholes: an upright oval on each side, its top on the shoulder's slope."""
    k = kit.k
    S = kit.body.bind[B['lUpperArm']][:3, 3]
    x, y, z = p[:, 0], p[:, 1], np.abs(p[:, 2])
    oval = np.sqrt(((x + .014 * k) / (.092 * k)) ** 2 + ((y - (S[1] - .045 * k)) / (.118 * k)) ** 2) - 1
    # over the shoulder the strap ends on an upright line
    strap = ((S[2] - .034 * k) - z) / (.1 * k)
    high = y > S[1] - .02 * k
    return np.where(z < .09 * k, 1, np.where(high, np.minimum(np.maximum(strap, oval), strap + .3), oval))


def neckline(kit, phi):
    """s of the neck hole's edge round the neck: low at the throat, high at the nape."""
    c = np.cos(phi)
    return .992 - .020 * np.maximum(c, 0) ** 2 - .008 * np.maximum(-c, 0) ** 2


def build(kit):
    T = kit.trunk
    low = T.s_of_y(.965 * kit.k)
    rows, cols = kit.pick((25, 50), (8, 14), (5, 7))
    phi = np.arange(cols) * 2 * np.pi / cols
    t = np.linspace(0, 1, rows)
    S = low + (neckline(kit, phi)[None] - low) * t[:, None]
    P = np.tile(phi, (rows, 1))
    p = surface(kit, S, P).reshape(-1, 3)
    shell = face_out(sheet(p, rows, cols, T.weigh(p, kit.bones), 'cloth', wrap=True), T.normal(S, P).reshape(-1, 3))
    whole = shell
    shell, cut = clip(whole, armhole(kit, whole.v))
    parts = [shell]
    if not kit.far:
        # the jacket's own stuff behind the armholes, a little in: nothing looks into the coat there
        fill, _ = clip(whole, -armhole(kit, whole.v) + .22)
        fill.v = fill.v - T.normal_near(fill.v) * .016 * kit.k
        fill.zone[:] = 'sleeve'
        parts.append(fill)
    n = shell.normals()[0]
    # its thickness shows at the armholes and the neck: a bound edge
    side = kit.pick(5, 0, 0)
    if side:
        for path, closed in loops(cut):
            if len(path) < 6:
                continue
            q, w, nn = resample(shell.v[path], kit.pick(44, 14, 0), closed, (shell.W[path], n[path]))
            parts.append(tube(q - nn * .002, .0052, w, 'cloth_dark', side, closed, up=nn))
        a = np.linspace(0, 2 * np.pi, kit.pick(48, 14, 0), endpoint=False)
        q = surface(kit, neckline(kit, a), a, -.002)
        parts.append(tube(q, .0055, T.weigh(q, kit.bones), 'cloth_dark', side, True, up=T.normal(neckline(kit, a), a)))
    if kit.near:
        parts += rivets(kit) + closings(kit)
    return Mesh.join([Mesh.join(parts).named('coat'), Mesh.join(gorget(kit)).named('gorget'), Mesh.join(mirror(kit)).named('mirror')])


def strip(kit, s, phi, half, out, zone):
    """A band of cloth sewn on the coat along a line (s, phi), `half` wide each way."""
    s, phi = np.asarray(s, float), np.asarray(phi, float)
    q = surface(kit, s, phi, 0)
    t = unit(np.gradient(q, axis=0))
    nn = kit.trunk.normal(s, phi)
    a = np.cross(t, nn)
    lay = np.array([-1.0, -.8, .8, 1.0]) * half
    up = np.array([-.002, out, out, -.002])
    p = q[:, None] + a[:, None] * lay[None, :, None] + nn[:, None] * up[None, :, None]
    return face_out(sheet(p, len(s), 4, np.repeat(kit.trunk.weigh(q, kit.bones), 4, 0), zone), np.repeat(nn, 4, 0))


SIDE = np.radians(52)            # the bound front edge of the side panels (from the front), and behind
BACK = np.radians(128)


def closings(kit):
    T, k = kit.trunk, kit.k
    parts = []
    y = np.linspace(.99, 1.20, 12) * k
    parts.append(strip(kit, T.s_of_y(y), 0 * y, .010, .003, 'cloth_dark'))
    for side in (1, -1):
        for a in (SIDE, BACK):
            inward = 1 if a == SIDE else -1
            s = np.concatenate([T.s_of_y(y), T.split + (1 - T.split) * np.linspace(.08, .30, 5)])
            lean = np.linspace(0, .10, len(s)) * inward
            parts.append(strip(kit, s, side * (a + lean), .0075, .003, 'cloth_dark'))
            e, f = s[-1], side * (a + lean[-1])
            # the panel's top edge, to the armhole, and its toggle
            parts.append(strip(kit, np.full(4, e), np.linspace(f, f + side * inward * .13, 4), .0065, .003, 'cloth_dark'))
            parts.append(strip(kit, e + np.linspace(-.05, .05, 4), np.full(4, f), .0035, .006, 'cloth_dark'))
            q = surface(kit, e, f, .009)
            parts.append(ball(q, .0075, T.weigh(q[None], kit.bones)[0], 'gilt', 7, 4))
    for h in (1.075, 1.15):
        s = T.s_of_y(h * k)
        parts.append(strip(kit, np.full(5, s), np.linspace(-.24, .24, 5), .004, .007, 'cloth_dark'))
        q = surface(kit, s, 0, .010)
        parts.append(ball(q, .0078, T.weigh(q[None], kit.bones)[0], 'gilt', 7, 4))
    # the tie under the breast, knotted in front, lying on the coat
    a = np.linspace(-np.pi, np.pi, 60, endpoint=False)
    s = np.full(60, T.s_of_y(1.185 * k))
    q = surface(kit, s, a, .002)
    parts.append(tube(q, .0045, T.weigh(q, kit.bones), 'cloth_light', 5, True, squash=.55, up=T.normal(s, a)))
    knot = surface(kit, T.s_of_y(1.183 * k), .05, .008)
    parts.append(ball(knot, .011, T.weigh(knot[None], kit.bones)[0], 'cloth_light', 7, 4, (.7, 1, 1.1)))
    for turn, dn in ((-.10, .075), (.13, .095)):
        t = np.linspace(0, 1, 6)
        parts.append(strip(kit, T.s_of_y((1.183 - dn * t) * k), .05 + turn * np.sqrt(t) + .02 * np.sin(5 * t), .0065, .007, 'cloth_light'))
    return parts


def rivets(kit):
    """The plates' rivet heads in level rows, every other row closer set, as the photographs show them."""
    T, k = kit.trunk, kit.k
    P, N = [], []
    phi = np.linspace(-np.pi, np.pi, 241)
    ss = np.linspace(float(T.s_of_y(1.03 * k)), 1, 70)
    S, F = np.meshgrid(ss, phi, indexing='ij')
    g = surface(kit, S, F)
    for i, y in enumerate(np.arange(1.063, 1.42, .037) * k):
        # where each upright line of the coat comes to this height
        up = np.maximum.accumulate(g[..., 1], 0)
        s = np.array([np.interp(y, up[:, j], ss) for j in range(len(phi))])
        ok = up[-1] > y
        p = surface(kit, s, phi)
        step = np.linalg.norm(np.diff(p, axis=0), axis=1) * (ok[1:] & ok[:-1])
        along = np.concatenate([[0], np.cumsum(step)])
        n = int(along[-1] / (.044 if i % 2 else .037) / k)
        a = np.interp((np.arange(n) + (.5 if i % 2 else 0)) * along[-1] / n, along + np.arange(len(along)) * 1e-9, phi)
        a = a + .012 * np.sin(a * 7 + i * 2.3)
        s = np.interp(a, phi, s)
        p = surface(kit, s, a)
        fold = np.abs((a + np.pi) % (2 * np.pi) - np.pi)
        seam = (np.abs(fold - SIDE) < .07) | (np.abs(fold - BACK) < .07) | ((fold < .10) & (y < 1.2 * k))
        keep = (armhole(kit, p) > .16) & (s < neckline(kit, a) - .035) & ~(seam & (y < 1.3 * k)) & (np.abs(p[:, 1] - y) < .006)
        P.append(p[keep])
        N.append(T.normal(s, a)[keep])
    P, N = np.concatenate(P), np.concatenate(N)
    return [studs(P, N, .0056 * k, T.weigh(P, kit.bones))]


def gorget(kit):
    """The steel gorget: a low collar in front of the throat and the crescent under it, one piece with the chest."""
    T, k = kit.trunk, kit.k
    chest = {'chest': 1}
    parts = []
    # the crescent: from the neck's edge down over the breast bone, its lower edge a bow
    half = np.radians(50)
    rows, cols = kit.pick((8, 21), (3, 6), (2, 4))
    bow = lambda u: np.sqrt(np.maximum(0, 1 - np.abs(u) ** 2.3))
    u = np.linspace(-1, 1, cols)
    top = neckline(kit, u * half) + .006
    t = np.linspace(0, 1, rows)[:, None]
    s = top - (.066 * bow(u) + .020) * t
    ph = np.tile(u * half, (rows, 1)) * (1 - .10 * t)
    n = T.normal(s, ph)
    p = surface(kit, s, ph, .0085)
    if kit.near:                       # a step across it, as the second plate laps the first
        p = p + n * (.0022 * (t > .44) * np.ones_like(u))[..., None]
    parts.append(face_out(sheet(p, rows, cols, weights(rows * cols, chest, kit.bones), 'steel', kit.pick(.0022, 0, 0), n, inner=False), None if kit.near else n.reshape(-1, 3)))
    if kit.near:
        e = np.linspace(-.96, .96, 30)
        ef = neckline(kit, e * half) + .006 - .066 * bow(e) - .018
        q = surface(kit, ef, e * half * .9, .0105)
        parts.append(tube(q, .0022, weights(30, chest, kit.bones), 'steel', 5, up=T.normal(ef, e * half * .9)))
        a = np.array([-.78, -.30, .30, .78]) * half
        parts.append(studs(surface(kit, neckline(kit, a) - .02, a, .0105), T.normal(neckline(kit, a) - .02, a), .0035, weights(4, chest, kit.bones), 'steel'))
    # the collar: stands from the coat's neck edge, a little out, its upper rim turned over
    half = np.radians(88)
    cols = kit.pick(23, 6, 3)
    a = np.linspace(-half, half, cols)
    fine = np.linspace(-half, half, 121)
    base = surface(kit, neckline(kit, fine), fine, .004)
    base = (base + base[::-1] * [1, 1, -1]) / 2           # (even on both sides, and a clean bow: the neck's own hollows are not in it)
    base = gaussian_filter1d(base, 9, axis=0, mode='nearest')
    base = np.stack([np.interp(a, fine, base[:, i]) for i in range(3)], 1)
    out = np.stack([np.cos(a), 0 * a, np.sin(a)], 1)
    tall = .032 * k * (1 - .80 * smooth(.45, 1, np.abs(a) / half))
    lay = kit.pick([(0, 0), (.25, -.001), (.8, .001), (.93, .0032), (1.0, .0036), (1.02, .0018)], [(0, 0), (1, .002)], [(0, 0), (1, .002)])
    g = np.stack([base + np.stack([0 * a, tall * h, 0 * a], 1) + out * o for h, o in lay])
    nn = np.tile(out, (len(lay), 1))
    m = sheet(g, len(lay), cols, weights(len(nn), chest, kit.bones), 'steel', kit.pick(.002, 0, 0), nn)
    parts.append(m if kit.near else face_out(m, nn))
    return parts


def mirror(kit):
    """The round steel mirror (护心镜) over the breast bone, a shallow dome of plain steel, held by four toggles."""
    T, k = kit.trunk, kit.k
    s = T.split + .015
    n = unit(T.normal(np.array([s]), np.array([0.0]))[0] * [1, .35, 0])
    c = surface(kit, s, 0) + n * .010
    up = unit(np.array([0, 1, 0]) - n * n[1])
    si = np.cross(n, up)
    r = .061 * k
    sides = kit.pick(26, 10, 5)
    th = np.arange(sides) * 2 * np.pi / sides
    prof = kit.pick([(1.0, -.009), (1.0, .0), (.965, .0022), (.93, .0012), (.90, .0028), (.70, .0072), (.40, .0112), (.0, .013)], [(1.0, -.006), (.93, .002), (.0, .012)], [(1.0, -.006), (0, .010)])
    ring = np.stack([c + (np.cos(th)[:, None] * up + np.sin(th)[:, None] * si) * r * q + n * h for q, h in prof])
    one = {'chest': 1}
    m = sheet(ring, len(prof), sides, weights(len(prof) * sides, one, kit.bones), 'steel', wrap=True)
    m = face_out(m, np.tile(n, (len(m.v), 1)))
    if not kit.near:
        return [m]
    parts = [m]
    for a in np.radians([45, 135, 225, 315]):
        d = np.cos(a) * up + np.sin(a) * si
        parts.append(studs((c + d * r * .80 + n * .0050)[None], n[None], .003, weights(1, one, kit.bones), 'steel'))
        parts.append(ball(c + d * r * 1.13 - n * .002, .0072, weights(1, one, kit.bones)[0], 'gilt', 7, 4))
        path = np.stack([c + d * r * f - n * h for f, h in ((1.0, .002), (1.13, .0045), (1.42, .0065))])
        parts.append(tube(path, .0040, weights(3, one, kit.bones), 'cloth_dark', 5, squash=.7))
    return parts
