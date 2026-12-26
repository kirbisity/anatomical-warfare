"""The munition cuirass (okegawa do): lames of lacquered iron riveted edge over edge into one stiff barrel, before and behind, their edges bare, nothing gilt (photographs 17 and 19);
the back's shoulder straps come over to the front, each held by a cord through a toggle; a cord ties it at the right side. One stiff piece on the chest."""
import numpy as np
from around import between, grid, mirrored, put, r_, s_at
from core import B, Mesh, keyed, nearest_on, ray_out, smooth, unit, weights
from dou import back_of, side_of
from plates import Held, Plate, border, rope
from shapes import ball, tube
from shapes_of import trunk

FOOT = 1.050
FRONT = [1.050, 1.093, 1.136, 1.178, 1.219, 1.259, 1.298]      # the lames' lower edges: seven, the last runs up to the neck
BACK = [1.050, 1.093, 1.136, 1.178, 1.219, 1.259, 1.300]
TRUNK = [(b, x, y, -180, 180, 'all') for b, x, y in (('pelvis', .62, 1.02), ('spine', 0, 1), ('chest', 0, .62))]
COVERS = {'do.okegawa': TRUNK, 'do.straps': [], 'do.cords': []}


def build(kit):
    trunk(kit)
    out = {'do.okegawa': Mesh.join(half(kit, FRONT, side_of, 0.0, True) + half(kit, BACK, back_of, np.pi, False))}
    if not kit.far:
        out['do.straps'] = Mesh.join(straps(kit))
    if kit.near:
        out['do.cords'] = Mesh.join(toggles(kit) + side_tie(kit))
    return {n: lift(kit, m, {'do.okegawa': .0060, 'do.straps': .0120, 'do.cords': .0130}[n]) for n, m in out.items()}


def lift(kit, m, gap):
    """Above the breast, where the common barrel is slimmer than a man's shoulders: the whole thickness of a plate moved out together, till its outside is `gap` (m) off his skin."""
    from scipy.spatial import cKDTree
    skin = kit.body.region('skin', ['skin'])
    at = np.unique(m.f[m.side == 0] if (m.side == 0).any() else m.f)
    t, q, bary = nearest_on(skin.v, skin.f, m.v[at])
    n = unit((skin.normals()[0][skin.f[t]] * bary[..., None]).sum(1))
    short = np.clip(gap * kit.k - np.einsum('ij,ij->i', m.v[at] - q, n), 0, .03) * smooth(1.25 * kit.k, 1.30 * kit.k, m.v[at][:, 1])
    d, i = cKDTree(m.v[at]).query(m.v, k=min(8, len(at)))
    w = 1 / (d + .004)
    m.v = m.v + ((n * short[:, None])[i] * w[..., None]).sum(1) / w.sum(1, keepdims=True)
    return m


def straps(kit, rims=None):
    """The two shoulder straps (watagami): narrow plates from the back's upper edge over the shoulder's root to the tabs of the breast."""
    from dress import clear
    parts, skin, k = [], kit.body.region('skin', ['skin']), kit.k
    q = np.linspace(0, 1, kit.pick(11, 5, 0))
    for side in (1, -1):
        # on the back plate, over the shoulder a hand's breadth from the neck's middle, on the tab before
        end = lambda y, a: kit.trunk.point(s_at(kit, np.array(y), side * r_(np.array(a))), side * r_(np.array(a)), .006)
        x = np.array([-.062, -.020, .026])
        z = np.full(3, .101 * side)
        top = ray_out(skin.v, skin.f, np.stack([x, np.full(3, 1.30), z], 1) * k, np.tile([0, 1.0, 0], (3, 1)))
        over = np.stack([x * k, 1.30 * k + top, z * k], 1)
        way = np.concatenate([end([1.360, 1.392], [151, 147]), over, end([1.392, 1.362], [43, 38])])
        long = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(way, axis=0), axis=1))])
        c = np.stack([keyed(np.stack([long / long[-1], way[:, i]], 1), q, True) for i in range(3)], 1)
        c, n = (g[0] for g in clear(kit, skin, np.stack([c, c, c]), .0110))
        along = unit(np.gradient(c, axis=0))
        across = unit(np.cross(n, along))
        g = np.array([c + across * w * kit.k - n * d * kit.k for w, d in ((-.020, .0030), (-.017, 0), (0, -.0012), (.017, 0), (.020, .0030))])
        f = Held(g, np.broadcast_to(n, g.shape))
        parts += Plate(kit, f.point, *f.grid(), f.out, B['chest'], 'lacquer', .0022, step=(.35, .35), rims=rims).parts
    return parts


def neckline(front, a):
    """A shallow scoop between two tabs, their corners rounded."""
    if front:
        return 1.334 + .050 * smooth(.30, .62, a) - .012 * smooth(.86, 1, a)
    # (its corners no higher than the shell still runs up: past that they stood out at the neck)
    return 1.380 - .018 * smooth(.50, 1, a)


def half(kit, lines, sides, base, front):
    u = mirrored(kit.pick([0, .16, .32, .46, .58, .70, .82, .93, 1.0], [0, .5, 1], [0, 1]))
    a = np.abs(u)
    top = neckline(front, a)
    if not kit.near:
        ys = between(np.full(u.shape, FOOT), top, kit.pick(0, 6, 3))
        phi, s = grid(kit, u, ys, sides, base)
        return put(kit, phi, s, 0.0 if front else -.0008, B['chest'], zone='lamed').parts
    parts, n = [], len(lines)
    for i in range(n):
        # (the iron is cut to a bow: lower at the sides, as the lowest lame shows it most)
        bow = lambda j: (.014 - .0025 * j) * (1 - a ** 2) - .004
        y0 = np.full(u.shape, lines[i]) + bow(i)
        last = i == n - 1
        y1 = top if last else lines[i + 1] + bow(i + 1)
        # (more rows where the armhole runs in: a long flat there sinks into the barrel's round)
        t = np.array([0, .10, .93, 1.0]) if not last else np.array([0, .12, .5, .92, 1.0])
        if not last and lines[i + 1] > 1.165:
            t = np.array([0, .10, .27, .44, .61, .78, .93, 1.0])
        ys = [y0 + (y1 + (0 if last else .0075) - y0) * q for q in t]
        phi, s = grid(kit, u, ys, sides, base)
        # its top edge lies over the foot of the lame above, a finger's thickness of iron proud of it and rounded off
        over = (np.interp(t, [0, .10, .93, 1.0], [0, .0004, .0040, .0032]) if not last else np.array([0, .0004, .0012, .0045, .0065]))[:, None] - (0 if front else .0008)
        P = put(kit, phi, s, over, B['chest'], zone='lacquer', thick=.0018, bare=('foot',) if i else (), rims={'left': ('roll', .0016), 'right': ('roll', .0016), **({'foot': ('roll', .0018)} if last else {})})
        plain_steel(P.parts)
        # (where the black thins on the iron's edge and takes the light: the lip that lies over the next lame, and the barrel's own foot)
        row = np.repeat(np.arange(len(t) - 1), (len(u) - 1) * 2)
        P.parts[0].zone = np.where((row == len(t) - 2) & (not last) | (row == 0) & (i == 0), 'lacquer_edge', P.parts[0].zone.astype(str)).astype(object)
        if not last:
            P.rivets([(len(t) - 2.15, c) for c in (1.5, 5, 8, 11, 14.5)], .0024, 'lacquer', 5)
        parts += P.parts
    return parts


def plain_steel(parts):
    """(the turned edges in the lacquer of the plate, worn as an edge is)"""
    for m in parts:
        m.zone = np.where(m.zone.astype(str) == 'steel', 'lacquer_edge', m.zone.astype(str)).astype(object)


def on(kit, y, a, o):
    y, a = np.broadcast_arrays(np.asarray(y, float), r_(np.asarray(a, float)))
    s = s_at(kit, y, a)
    return kit.trunk.point(s, a, o), kit.trunk.normal(s, a)


def toggles(kit):
    """Where each strap meets the breast: a doubled cord down through a ring on the plate, its toggle, its ends."""
    w, parts = weights(1, {'chest': 1}, kit.bones), []
    for side in (1, -1):
        for d in (-1, 1):
            p, n = on(kit, [1.392, 1.378, 1.362, 1.344, 1.330], side * 36 + d * np.array([2.2, 2.0, 1.6, 1.8, 2.6]), np.array([.0165, .0165, .0130, .0100, .0065]))
            parts.append(border(rope(p, n, .0027, np.repeat(w, 5, 0), 'cloth', pitch=.013)))
        c, m = on(kit, [1.358], [side * 36], .0160)
        across = unit(np.cross([0, 1, 0], m[0]))
        parts.append(border(tube(np.stack([c[0] - across * .013, c[0], c[0] + across * .013]), np.array([.0035, .0050, .0035]), np.repeat(w, 3, 0), 'wood', 6, up=np.repeat(m, 3, 0))))
        parts.append(border(ball(on(kit, [1.330], [side * 36], .0055)[0][0], .0060, w[0], 'cloth', 6, 4)))
        for d, long in ((-1, .036), (1, .046)):
            p, n = on(kit, [1.330, 1.330 - long * .5, 1.330 - long], side * 36 + d * np.array([1.0, 2.6, 2.2]), np.array([.0060, .0066, .0048]))
            parts.append(border(tube(p, np.array([.0026, .0028, .0034]), np.repeat(w, 3, 0), 'cloth', 4, up=n)))
    return parts


def side_tie(kit):
    w, parts = weights(1, {'chest': 1}, kit.bones), []
    for y in (1.150, 1.082):
        p, n = on(kit, y - np.array([0, .003, .005, .003, 0]), [-70, -78, -86, -94, -104], .0055)
        parts.append(border(rope(p, n, .0028, np.repeat(w, 5, 0), 'cloth', pitch=.013)))
        parts.append(border(ball(p[2] + n[2] * .003, .0062, w[0], 'cloth', 6, 4)))
        for d, long in ((-1, .030), (1, .040)):
            q, m = on(kit, [y - .005, y - .005 - long * .5, y - .005 - long], -86 + d * np.array([.5, 3.5, 4]), np.array([.0085, .0070, .0050]))
            parts.append(border(tube(q, .0026, np.repeat(w, 3, 0), 'cloth', 4, up=m)))
    return parts
