"""The iron arms (铁臂手): a shoulder cap of riveted plates along the shoulder's slope, a lame under it, and two columns of narrow lames down the
outside of the arm to a hinged plate over the hand. Every lame is rigid. Those of the shoulder and the elbow take a share of the joint's
turn each, about the joint, so they slide on one another as a fan's leaves do; the inside of the arm shows the sleeve."""
import numpy as np
import hang
from hang import Capsule
from core import B, Mesh, apply, keyed, smooth, unit, weights
from shapes import ball, face_out, sheet, studs, tube
from coat import surface

GAP = .0115                      # the lames' clearance over the sleeve's own piece (sleeves.py), 3 mm out from the limb
# The cap, tied to the coat's shoulder (a hinge there: the raised arm lifts it), and the lame under it, which shares the shoulder's turn: how far
# down the arm each ends (m under the joint), its height (None: the cap, from the top), its share of the arm's turn, how far it lies over the
# arm's own lames.
CUPS = [(.044, None, 0, .0085), (.078, .062, .8, -.0024)]
CAP_UP = .074                    # the cap's top over the joint: low, along the shoulder's slope
CROWD_CUPS = [(.060, None, .12, .012), (.104, .060, 1, 0.0)]
A0, A1 = np.radians(-2), np.radians(163)      # the cap's front and back ends
B0, B1 = np.radians(24), np.radians(168)      # the lame's under it
INNER_UP, INNER_IN = 14, 18      # degrees off the lames' inner edge, above the elbow and from it down: the resting arm hangs against the coat
ROOM = .004                      # the arm's stop under the cap, over the arm itself
LIFT, TIE = 56, (-.045, .068)    # how far the arm may lift the cap (degrees); its hinge, from the shoulder's joint: across, up
# (Turned with the arm as well, by a share of its turn or by a hinge that swings it forward, the cap goes 10 to 45 mm into the coat.)
ROUND = .5                       # how much lower the elbow's lames are at their free ends: a sharp bend fans them out there (cut shorter behind too, they bare the elbow at rest)
SEAM = np.radians(142)           # the seam between the two columns: behind the outside, over the elbow's point


def turned(az, side):
    """Azimuths are given 0 the front, 90 out from the body, 180 behind, on both arms (a hanging arm's own z axis points to the `r` side)."""
    return -az if side > 0 else az


def build(kit):
    return Mesh.join([Mesh.join(make(kit, side, t)).named(t + part) for side, t in ((1, 'l'), (-1, 'r')) for make, part in ((shoulder, 'Shoulder'), (lames, 'Arm'), (hand, 'Hand')) if not (kit.far and make is hand)])


def cup_point(kit, side, t, y, az, out=0.0):
    """A point of the cap or a shoulder lame in the bind pose: `y` down the arm from the joint (m), above it over the cap's round to its top
    (-CAP_UP), at an azimuth; and its way out. Its plan is the arm's own at the deltoid's full, so it runs straight on into the lames."""
    k, L = kit.k, kit.of(t + 'UpperArm')
    y, az = np.broadcast_arrays(np.asarray(y, float), np.asarray(az, float))
    a = turned(az, side)
    at = np.maximum(y, .045) * k
    c = L.centre(at)
    r = np.maximum(L.radius(at, a, wide=.012), L.radius(np.full(at.shape, .06 * k), a, wide=.01) * (y < .06)) + .0100 * k + np.broadcast_to(out, y.shape) + .009 * k * smooth(np.radians(125), np.radians(165), az)
    ring = np.stack([c[..., 0] + r * np.cos(a), c[..., 1] + r * np.sin(a)], -1)
    # over the joint: a squared round, flat on top
    q = np.clip(-(y - .012) / (CAP_UP + .012), 0, 1)
    w = (1 - q ** 2.5) ** (1 / 2.5)
    top = np.array([-.012, .012 * (1 if side > 0 else -1)]) * k      # (its top a little in from the joint, towards the neck)
    p2 = top + (ring - top) * w[..., None]
    lift = np.where(y < .012, y * k - out, y * k)
    n = unit(np.stack([np.cos(a) * (1 - q ** 3), -q ** 1.5 * 1.2, np.sin(a) * (1 - q ** 3)], -1))
    p = np.stack([p2[..., 0], lift, p2[..., 1]], -1)
    return apply(L.frame, p.reshape(-1, 3)).reshape(p.shape), (n.reshape(-1, 3) @ L.frame[:3, :3].T).reshape(p.shape)


def cap_hinge(kit, side, t):
    """The cap hangs from the coat's shoulder by its ties, along a line fore and aft: the arm lifts it as it rises."""
    k, U = kit.k, kit.of(t + 'UpperArm')
    S = U.frame[:3, 3]
    z = 1 if t == 'l' else -1
    J = S + np.array([-.012, TIE[1], TIE[0] * z]) * k
    foot = S + np.array([-.012, -.040, .110 * z]) * k
    around = np.linspace(0, 2 * np.pi, 12, endpoint=False)
    p = lambda y: U.world(np.array([y]), np.array([0.0]), np.array([0.0]))[0]
    r = lambda y: float(np.mean(U.radius(np.full(12, y), around))) + ROOM
    arm = Capsule(t + 'UpperArm', p(.07 * k), p(.25 * k), r(.07 * k), r(.25 * k) + .006)
    return hang.chain(kit, t + 'Shoulder', 'chest', [J, foot], axis=[-z, 0, 0], limits=(0,), stops=[[arm]], halves=(.11,), pushed=LIFT, hang=0.0)[0].index


def shoulder(kit, side, t):
    parts = []
    tie = cap_hinge(kit, side, t) if kit.near else B[t + 'UpperArm']
    share = lambda n, w: weights(n, {tie if w == 0 else kit.mix('chest', t + 'UpperArm', w): 1}, kit.bones)
    cups = CUPS if kit.near else CROWD_CUPS if kit.crowd else [(.104, None, 0, .003)]
    for c, (foot, tall, w, over) in enumerate(cups):
        rows, cols = kit.pick(((9 if c == 0 else 3), 17), (4 if c == 0 else 2, 7), (3, 4))
        f = np.linspace(0, 1, rows)[:, None]
        u = np.linspace(-1, 1, cols)[None]
        if tall is None:
            f = np.sin(f * np.pi / 2) if kit.near else f
            Y = -CAP_UP + (foot + CAP_UP) * f ** 1.25
        else:
            Y = foot - tall * (1 - f)
        # a shallow point at the middle of the lower edge, its ends cut up
        Y = Y + (.004 * (1 - np.abs(u)) - .012 * np.abs(u) ** 3) * f
        a0, a1 = (A0, A1) if tall is None else (B0, B1)
        AZ = (a0 + a1) / 2 + u * (a1 - a0) / 2 + 0 * f
        ridge = .0018 * np.exp(-(u / .06) ** 2) + .0016 * (np.abs(u) < .42) * smooth(-.065, -.045, Y) if c == 0 and kit.near else 0
        p, n = cup_point(kit, side, t, Y, AZ, over + ridge + (.0014 * f if tall is None else -.0022 * f))
        W = share(rows * cols, w)
        m = sheet(p, rows, cols, W, 'steel', kit.pick(.0020, 0, 0), n)
        parts.append(m if kit.near else face_out(m, n.reshape(-1, 3)))
        if not kit.near:
            continue
        parts.append(tube(p[-1] + n[-1] * .0004, .0017, W[:cols], 'steel', 4, up=n[-1]))
        if c == 0:
            for q in (-.42, .42):          # the front and the back plate lie over the middle one: their edges
                j = int(round((q + 1) / 2 * (cols - 1)))
                parts.append(tube(p[:, j] + n[:, j] * .0006, .0019, W[:rows], 'steel', 4, up=n[:, j]))
            parts.append(tube(p[0], .0020, W[:cols], 'steel', 4, up=n[0]))
            at = [(x, y) for x in (-.46, .46) for y in (-.038, -.010, .018)] + [(x, foot - .010) for x in (-.8, -.25, .25, .8)]
            q, nn = cup_point(kit, side, t, np.array([y for _, y in at]), np.array([(A0 + A1) / 2 + x * (A1 - A0) / 2 for x, _ in at]), over + .0026)
            parts.append(studs(q, nn, .0036 * kit.k, share(len(q), w), 'steel'))
    return parts + (straps(kit, side, t, share, tie) if kit.near else [])


def straps(kit, side, t, share, tie):
    """Two leather ties from the coat's shoulder to the cap: riveted flat to the coat, over the gap, and flat down the plate to their ends."""
    T, k = kit.trunk, kit.k
    parts = []
    for x, az in ((.030, 42.0), (-.062, 138.0)):
        ph = np.arctan2(.098 * side, x - T.x0 / k)
        ss = np.linspace(T.split + .5 * (1 - T.split), .97, 60)
        q = surface(kit, ss, np.full(60, ph))
        i = [int(np.argmin(np.abs(np.abs(q[:, 2]) - z * k))) for z in (.092, .106, .120)]
        up = T.normal(ss[i], np.full(3, ph))
        coat = q[i] + up * .0032
        plate, n = cup_point(kit, side, t, np.array([-.068, -.058]), np.full(2, np.radians(az)), CUPS[0][3] + .0036)
        path, way = np.concatenate([coat, plate]), np.concatenate([up, n])
        W = np.zeros((5, kit.bones))
        W[:3, B['chest']] = 1
        W[3:, tie] = 1
        parts.append(tube(path, np.array([.0068, .0068, .0066, .0062, .0056]), W, 'leather', 4, squash=.28, up=way))
        parts.append(studs((coat[0] + up[0] * .0016)[None], up[:1], .0042, W[:1], 'stud'))
        parts.append(ball(plate[1] + n[1] * .0022, .0062, W[4], 'leather', 6, 4, (1, .75, 1)))
        for lean in (-.10, .13):              # its ends lie down the plate
            e, en = cup_point(kit, side, t, np.array([-.054, -.042, -.030]), np.radians(az) + lean * np.array([.3, 1, 1.5]), CUPS[0][3] + .0034)
            parts.append(tube(e, np.array([.0042, .0040, .0030]), np.repeat(W[4:5], 3, 0), 'leather', 4, squash=.4, up=en))
    return parts


def plan(kit):
    """The lames down the arm: (where, its lower edge: m down the bone or off the elbow, height, share of the elbow's turn)."""
    up = kit.body.lengths['upperArm'] / kit.k
    out = []
    n = kit.pick(9, 2, 1)
    y = np.linspace(.106, up - .034, n) if n > 1 else np.array([up - .06])
    step = y[1] - y[0] if n > 1 else 0
    # (none reaches up over the shoulder's joint)
    out += [('UpperArm', q, min(step + kit.pick(.011, .020, .15), q - .058), 0.0) for q in y]
    n = kit.pick(8, 3, 2)
    # (the elbow's lames in pairs, each pair on one share of its turn)
    turns = kit.pick((.2, .2, .4, .4, .6, .6, .8, .8), (0, .5, 1), (0, 1))
    # (each where the sleeve under it takes the same share: sleeves.py)
    mid = [-.05 + .1 * w for w in turns] if kit.near else np.linspace(-.036, .036, n)
    tall = kit.pick(.052, .080, .11)
    out += [('Elbow', m + (kit.near and (-.006 if i % 2 == 0 else .006)) + tall / 2, tall, w) for i, (m, w) in enumerate(zip(mid, turns))]
    n = kit.pick(10, 3, 1)
    y = np.linspace(.078, .262, n) if n > 1 else np.array([.262])
    step = y[1] - y[0] if n > 1 else 0
    return out + [('Forearm', q, step + kit.pick(.010, .012, .21), 1.0) for q in y]


def ties(p, n, down, W):
    """Small leather knots, a little longer than broad, standing on the plate."""
    a = np.cross(n, down)
    lay = [(-1, -1, 0), (1, -1, 0), (1, 1, 0), (-1, 1, 0), (0, -.45, 1), (0, .45, 1)]
    v = np.stack([p + a * x * .0021 + down * y * .0044 + n * (z * .0024 - .0004) for x, y, z in lay], 1)
    f = np.array([[0, 1, 4], [1, 2, 5], [1, 5, 4], [2, 3, 5], [3, 0, 4], [3, 4, 5]])
    F = (f[None] + (np.arange(len(p)) * 6)[:, None, None]).reshape(-1, 3)
    m = Mesh(v.reshape(-1, 3), F, np.repeat(W, 6, 0), 'leather')
    mid = np.repeat(p, 6, 0)
    return face_out(m, m.v - mid + np.repeat(n, 6, 0) * .001)


def one(L, y, a):
    r = L.radius(y, a, wide=.010)
    c = L.world(y, a, 0 * r)
    return c, unit(L.world(y, a, r) - c), r


def outline(kit, t, where, y, a):
    """The sleeve's middle, way out and radius in the bind pose at a height down the upper arm, down the forearm, or off the elbow."""
    U, F = kit.of(t + 'UpperArm'), kit.of(t + 'Forearm')
    if where != 'Elbow':
        return one(U if where == 'UpperArm' else F, y, a)
    p, q = one(U, np.minimum(U.length + y, U.length + .015), a), one(F, np.maximum(y, -.012), a)
    s = smooth(-.012, .012, y)
    return tuple((i.T * (1 - s) + j.T * s).T for i, j in zip(p, q))


def lames(kit, side, t):
    k = kit.k
    parts = []
    todo = plan(kit)
    r = np.radians
    columns = [(SEAM - r(114), SEAM - r(1.6), 0.0, 0.0), (SEAM + r(1.6), SEAM + r(72), 0.0, .5)] if kit.near else [(SEAM - r(112), SEAM + r(70), 0.0, 0.0)]
    cols = kit.pick(7, 6, 4)
    lay = kit.pick([(1.0, .0014), (.88, .0022), (0, -.0018)], [(1.0, .002), (0, 0)], [(1.0, .002), (0, 0)])
    for a0, a1, out, shift in columns:
        for i, (where, y, h, w) in enumerate(todo):
            az = turned(np.linspace(a0, a1 - r(INNER_UP if where == 'UpperArm' else INNER_IN) * (a1 > SEAM + r(9)), cols), side)
            step = todo[i + 1][1] - y if i + 1 < len(todo) and todo[i + 1][0] == where else 0
            y, h = (y + step * shift) * k, h * k
            # (the elbow's narrow to their free ends, which a sharp bend would fan out in points)
            free = np.linspace(1, 0, cols) if a1 <= SEAM else np.linspace(0, 1, cols) if a0 > SEAM else np.abs(np.linspace(-1, 1, cols))
            cut = h / 2 * ROUND * smooth(.35, 1, free) * (where == 'Elbow')
            c, d, rr = zip(*[outline(kit, t, where, q, az) for q in (y - cut, np.full(cols, y - h * .5), y - h + cut)])
            # (a plate is a clean curve: its outline smoothed round, never inside the sleeve's)
            rad = np.max(rr, 0)
            rad = np.maximum(rad, np.convolve(np.pad(rad, 2, 'edge'), [.1, .2, .4, .2, .1], 'valid'))
            way = [unit(d[0] + (d[2] - d[0]) * f) for f, _ in lay]
            g = np.array([c[0] + (c[2] - c[0]) * f + n * (rad + ((GAP if where != 'UpperArm' else .0100) + out) * k + o)[:, None] for (f, o), n in zip(lay, way)])
            nn = np.array(way)
            W = weights(len(lay) * cols, {kit.mix(t + 'UpperArm', t + 'Forearm', w): 1}, kit.bones)
            m = face_out(sheet(g, len(lay), cols, W, 'steel'), nn.reshape(-1, 3))
            if kit.near:
                # the upper edge's thickness, and a rivet at the seam
                e = sheet(np.stack([g[0], g[0] - nn[0] * .0024]), 2, cols, W[:2 * cols], 'steel')
                e.side[:] = 1
                parts.append(face_out(e, np.tile(unit(c[0] - c[2]), (2, 1)) * -1))
                # its back: seen where the sleeve hangs clear of it
                few = np.arange(0, cols, 2) if cols % 2 else np.arange(cols)
                b = sheet((g[[0, -1]] - nn[[0, -1]] * .0024)[:, few], 2, len(few), W[:2 * len(few)], 'steel')
                b.side[:] = 1
                parts.append(face_out(b, -nn[[0, -1]][:, few].reshape(-1, 3)))
                # its two leather ties, near the lower corners, and the dark of the seam behind it
                x = [1, cols - 2]
                q, tn = g[1, x] * .45 + g[2, x] * .55, nn[1, x]
                parts.append(ties(q, tn, unit(c[0] - c[2])[x], W[:2]))
                if shift == 0:
                    sa = turned(SEAM + np.array([-1, 1]) * r(6), side)
                    e, f, rr2 = zip(*[outline(kit, t, where, np.full(2, v), sa) for v in (y - h, y)])
                    strip = np.array([e[v] + f[v] * (rad[-1] + GAP * k - .0045) for v in (0, 1)])
                    parts.append(face_out(sheet(strip, 2, 2, W[:4], 'cloth_dark'), np.array(f).reshape(-1, 3)))
            parts.append(m)
    return parts


def hand(kit, side, t):
    """The last plate over the wrist and the root of the hand, short, for the hand turns on the forearm under it; and the strap that holds it,
    round the sleeve at the wrist."""
    k, F = kit.k, kit.of(t + 'Forearm')
    parts = []
    W = lambda n: weights(n, {t + 'Forearm': 1}, kit.bones)
    mid = np.radians(104)
    rows, cols = kit.pick((5, 9), (2, 4), None)
    end = .262 * k
    around = turned(mid + np.linspace(-1.15, 1.15, cols), side)
    rad = F.radius(np.full(cols, end), around, wide=.01) + (GAP + .0025) * k
    cen = F.centre(end)
    f = np.linspace(0, 1, rows)
    y = end - .016 * k + .058 * k * f
    half = keyed([(0, 1.0), (.5, .92), (1, .62)], f)          # (its foot rounded in)
    A = turned(mid + 1.15 * half[:, None] * np.linspace(-1, 1, cols)[None], side)
    rr = rad[None] * (1 - .06 * smooth(.3, 1, f))[:, None]
    P = np.stack([cen[0] + rr * np.cos(A), np.repeat(y[:, None], cols, 1), cen[1] + rr * np.sin(A)], -1)
    R = F.frame[:3, :3].T
    g = apply(F.frame, P.reshape(-1, 3)).reshape(P.shape)
    n = (np.stack([np.cos(A), 0 * A, np.sin(A)], -1).reshape(-1, 3) @ R).reshape(P.shape)
    m = sheet(g, rows, cols, W(rows * cols), 'steel', kit.pick(.0020, 0, 0), n)
    if not kit.near:
        return [face_out(m, n.reshape(-1, 3))]
    parts.append(m)
    rim = lambda q: np.concatenate([q[:, 0], q[-1, 1:], q[-2::-1, -1]])
    parts.append(tube(rim(g), .0019, W(len(rim(g))), 'steel', 4, up=rim(n)))
    parts.append(tube(g[2] + n[2] * .0022, .0030, W(cols), 'steel_dark', 5, up=n[2]))
    parts.append(studs(g[[1, 1], [1, -2]], n[[1, 1], [1, -2]], .0030, W(2), 'steel'))
    a = turned(np.linspace(mid + 1.0, mid + 2 * np.pi - 1.0, 14), side)
    way = np.stack([np.cos(a), 0 * a, np.sin(a)], 1)
    q = F.world(np.full(14, end - .006), a, F.radius(np.full(14, end - .006), a, wide=.01) + keyed([(0, .013), (.12, .0060), (.88, .0060), (1, .013)], np.linspace(0, 1, 14)))
    parts.append(tube(q, .0058, W(14), 'leather', 4, squash=.3, up=way @ R))
    return parts
