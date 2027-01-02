"""The iron lamellar of the Ming foot (早明 imperial guard, ming-china-armour early-ming-imperial-guard 05 to 07, 25, 26; lamellar-and-scale 02, 03): long narrow plates laced edge to edge in rows, each
row's top lying over the foot of the row above; wide pulls of cord at every plate's top, two lines of small stitches under them; its edges bound; a sleeveless coat to the hips and four panels of the same to the
knee on the skirt's own hinges, a band of cloth at their foot. The rows are modelled, the plates and the cord drawn (HacsKitSurf.hlsl, finish 15): uv.x metres across, uv.y rows of PITCH down."""
import numpy as np
import skirt
from bodyline import s_at, surface
from coat import armhole, neckline
from core import Mesh, smooth, unit
from lattice import Torso
from shapes import ball, clip, face_out, loops, resample, sheet, tube

PLATE, PITCH = .0165, .062       # a plate's width and what is seen of a row (m)
PROUD, LOW = .0060, .0008        # how far out a row stands at its top and at its foot
LONG, BAND = .455, .055          # the panels' hem and the cloth band above it


def lines(kit, r0, r1, at=()):
    """The places down a piece, in rows, with how far out each lies: both sides of every step, and one between."""
    if not kit.near:
        r = np.linspace(r0, r1, kit.pick(0, 8, 5))
        return r, np.full(len(r), .003)
    r, out = [], []
    for k in range(int(np.floor(r0)), int(np.ceil(r1 - 1e-6))):
        for f in (0.0, .10, .55, 1.0):          # (from a row's foot to its top)
            q = k + f
            if r0 - 1e-6 <= q <= r1 + 1e-6:
                r.append(q)
                out.append(LOW + (PROUD - LOW) * f ** .8)
        # (the edge of the plates' tops)
        if r0 <= k + 1 <= r1:
            r.append(k + 1 + 1e-4)
            out.append(LOW)
    r, out = np.array(r), np.array(out)
    if r[-1] < r1 - 1e-3:
        r, out = np.append(r, r1), np.append(out, LOW)
    return r, out


def coat(kit):
    T, k = kit.trunk, kit.k
    L = Torso(kit, surface, PLATE, PITCH, .965, .004)
    cols = kit.pick(88, 14, 8)
    phi = np.linspace(-np.pi, np.pi, cols + 1)
    top = 40
    while float(L.height(top)) >= L.Y[-1] - 1e-4:
        top -= .25
    r, out = lines(kit, 0, top)
    edge = neckline(kit, phi)
    y = np.array([float(L.height(q)) for q in r])
    S = np.minimum(s_at(kit, y[:, None] + 0 * phi, phi[None] + 0 * y[:, None]), edge)
    S = np.concatenate([S, edge[None]])                      # (to the neck)
    R, out = np.append(r, r[-1] + .6), np.append(out, .003)
    P = np.tile(phi, (len(R), 1))
    gone = S >= edge - 1e-6
    # (a crowd man's few points are drawn in under his belt)
    out = out[:, None] - (0 if kit.near else .020 * smooth(1.085, 1.035, surface(kit, S, P)[..., 1] / k))
    p = surface(kit, S, P, np.where(gone, .003, out)).reshape(-1, 3)
    n = T.normal(S, P).reshape(-1, 3)
    m = sheet(p, len(R), cols + 1, T.weigh(p, kit.bones), 'lamellar')
    u = np.sign(phi) * np.interp(np.abs(phi), L.phi, L.arc)
    # (over the crest a line cut short at the neck keeps the row of the place it was cut at)
    yy = p[:, 1].reshape(len(R), -1)
    v = np.where(gone, np.minimum(R[:, None], L.row(yy)), R[:, None])
    m.uv = np.stack([np.tile(u, len(R)), -v.ravel() * PITCH], 1)
    m = face_out(m, n)
    hole = armhole(kit, m.v)
    shell, cut = clip(m, hole)
    parts = [shell]
    if kit.far:
        return parts
    fill, _ = clip(m, -hole + .22)
    fill.v = fill.v - T.normal_near(fill.v) * .018 * k
    fill.zone[:] = 'sleeve'
    parts.append(fill)
    if not kit.near:
        return parts
    nn = shell.normals()[0]
    for path, closed in loops(cut):
        if len(path) >= 6:
            q, w, up = resample(shell.v[path], 48, closed, (shell.W[path], nn[path]))
            parts.append(tube(q - up * .001, .0066, w, 'trim', 5, closed, up=up, squash=.8))
    a = np.linspace(0, 2 * np.pi, 48, endpoint=False)
    q = surface(kit, neckline(kit, a), a, .002)
    parts.append(tube(q, .0068, T.weigh(q, kit.bones), 'trim', 5, True, up=T.normal(neckline(kit, a), a)))
    # closed before: its two edges, and three ties of the cord in bows
    y = np.linspace(.985, 1.345, 24) * k
    s = s_at(kit, y, 0 * y)
    c = surface(kit, s, 0 * y, .0062)
    n0 = T.normal(s, 0 * y)
    si = unit(np.cross([0, 1.0, 0], n0))
    for side in (1, -1):
        parts.append(tube(c + si * .0032 * side, .0030, T.weigh(c, kit.bones), 'trim', 4, up=n0))
    for h in (1.085, 1.175, 1.265):
        at = float(s_at(kit, h * k, 0.0))
        o, w = surface(kit, at, 0.0, .0110), T.weigh(surface(kit, at, 0.0)[None], kit.bones)
        d, g = T.normal(np.array([at]), np.array([0.0]))[0], None
        x = unit(np.cross([0, 1.0, 0], d))
        parts.append(ball(o, .0062, w[0], 'trim', 6, 4))
        for sg in (1, -1):
            loop = np.array([[0, 0], [.012, .010], [.026, .012], [.030, .002], [.020, -.005], [.004, -.002]])
            end = np.array([[0, 0], [.008, -.014], [.012, -.032], [.011, -.046]])
            for l in (loop, end):
                pts = o + x * l[:, :1] * sg * k + np.array([0, 1.0, 0]) * l[:, 1:] * k
                pts = pts - d * (np.abs(l[:, :1]) * .12) * k
                parts.append(tube(pts, .0025, np.repeat(w, len(l), 0), 'trim', 4, up=np.tile(d, (len(l), 1))))
    return parts


def panels(kit):
    """{name: mesh}: the skirt."""
    was, skirt.HEM = skirt.HEM, LONG
    out = {}
    for name, side, lo, hi, over in skirt.panels(kit):
        out[name] = Mesh.join(panel(kit, kit.chains[name], side, lo, hi, over, 'Front' in name))
    skirt.HEM = was
    return out


def panel(kit, chain, side, lo, hi, over, front):
    k = kit.k
    y0, y1, foot = skirt.TOP * k, LONG * k, (LONG + BAND) * k
    row = lambda y: (np.asarray(y) - foot) / (PITCH * k)
    r, out = lines(kit, 0, float(row(y0)))
    y, o = foot + r * PITCH * k, out
    if kit.near:         # (points on both sides of each hinge, as every layer of the skirt has them)
        for h in skirt.rows_of(kit, y0, foot, 14):
            if np.abs(y - h).min() > .006 * k:
                f = float(row(h)) % 1
                y, o = np.append(y, h), np.append(o, LOW + (PROUD - LOW) * f ** .8)
        i = np.argsort(y, kind='stable')
        y, o = y[i], o[i]
    low = np.array(kit.pick([foot - 1e-4 * k, foot - .010 * k, (foot + y1) / 2, y1], [y1], [y1]))
    y, o = np.concatenate([low[::-1], y]), np.concatenate([np.full(len(low), .002), o])
    y, o = y[::-1], o[::-1]                    # (from the top down)
    cols = kit.pick(12, 4, 3)
    # (under the belt the two front ones meet; the split opens below)
    a0 = skirt.edge_at(kit, lo, y, front) - (np.radians(7.2) * smooth(.84 * k, .92 * k, y) if front else 0)
    A = a0[:, None] + (hi - a0[:, None]) * np.linspace(0, 1, cols)
    Y = np.repeat(y[:, None], cols, 1)
    lap = skirt.LAP_OUT * smooth(np.radians(80), np.radians(99), A) if front else 0
    p, n = skirt.ring(kit, Y, side * A, (over(Y) if callable(over) else over) + o[:, None] + lap * smooth(skirt.LAP_FROM * k, .55 * k, Y))
    p3, n3 = p.reshape(-1, 3), n.reshape(-1, 3)
    sway = skirt.sway_at(kit, p3[:, 1])
    m = face_out(sheet(p3, len(y), cols, skirt.weigh(kit, chain, p3), 'lamellar'), n3)
    m.sway = sway
    m.uv = np.stack([(side * A * .19 * k).ravel(), np.repeat(-row(y) * PITCH, cols)], 1)
    band = m.v[m.f][:, :, 1].mean(1) < foot - 1e-5
    m.zone[band] = 'cloth'
    parts = [m]
    if not kit.near:
        return parts
    back = m.copy(p3 - n3 * .0060)
    back.f, back.side, back.zone = m.f[:, ::-1], np.ones(len(m.f), int), np.array(['leather'] * len(m.f), dtype=object)
    parts.append(back)
    around = lambda g: np.concatenate([g[:, 0], g[-1, 1:], g[-2::-1, -1]])
    q, nn = resample(around(p), 34, False, (around(n),))
    nn = unit(nn)
    parts.append(tube(q - nn * .003, .0050, skirt.weigh(kit, chain, q), 'trim', 4, up=nn, sway=skirt.sway_at(kit, q[:, 1])))
    i = int(np.argmin(np.abs(y - foot)))
    parts.append(tube(p[i] + n[i] * .0010, .0036, skirt.weigh(kit, chain, p[i]), 'trim', 4, up=n[i], sway=skirt.sway_at(kit, p[i][:, 1])))
    return parts
