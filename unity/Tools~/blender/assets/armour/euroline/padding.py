"""The quilted coat: linen in layers, stitched across into soft rolls, close at the neck and the wrist, its skirt to the hip or to mid-thigh. Under the brigandine only its sleeves, its
collar and a hand's breadth of its foot are seen (photograph 29, the man in the kettle hat); under a breastplate all of it is (the other man). Alone it is the poor man's jack."""
import numpy as np
import shoulders
from around import turned
from arms import ELBOW
from coat import armhole
from core import Mesh, keyed, smooth, unit, weights
from shapes import clip, face_out, sheet, tube
from shells import cloth, quilt, sway, weigh

r_ = np.radians
ROLL = .040                       # from one line of stitches to the next (m)
SHORT, LONG = .770, .690          # its foot: a hand under the brigandine; mid-thigh


def rolls(at, deep, pitch=ROLL):
    """Wadding between two lines of stitches, `at` m along (m out; 0 at a line)."""
    return deep * np.abs(np.sin(np.pi * np.asarray(at, float) / pitch)) ** .62


def crumple(a, b):
    """The small creases of stuffed cloth, never twice the same (-1..1)."""
    return .5 * np.sin(5 * a + 31 * b) * np.sin(23 * b + 2 * np.sin(3 * a)) + .5 * np.sin(9 * a - 47 * b + 1.3)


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
    if near:                          # its front, laced: the edge, and the points it is tied with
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
    phi = np.linspace(0, 2 * np.pi, cols)            # (from the throat round: its two ends meet before)
    S = quilt(kit)
    c, s = np.cos(phi), np.sin(phi)
    G = [S.up(.972 - .012 * np.maximum(c, 0) ** 2, phi, .0015)[0]]
    for y, f, b, w in kit.pick(((1.432, .083, .100, .092), (1.452, .078, .090, .082), (1.468, .076, .084, .077), (1.474, .072, .080, .073)), ((1.466, .078, .086, .079),), ()):
        r = ((np.abs(c) / np.where(c > 0, f, b)) ** 2.1 + (np.abs(s) / w) ** 2.1) ** (-1 / 2.1) + (rolls(phi * .085, .0045, .021) if kit.near and y < 1.47 else 0)
        dip = .020 * np.clip(c, 0, 1) ** 3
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


def skirt_(kit, foot):
    """Its skirt, stitched across and, at every hand's breadth, down; open at the sides from the hip (photograph 29)."""
    S, near = quilt(kit), kit.near
    cols = kit.pick(80, 13, 8)
    phi = np.linspace(-np.pi, np.pi, cols, endpoint=False)
    pitch = ROLL * 1.15
    y = np.linspace(1.045, foot, max(3, int(round((1.045 - foot) / pitch))) * 4 + 1 if near else kit.pick(0, 4 if foot < .75 else 3, 2))
    Y, A = np.meshgrid(y, phi, indexing='ij')
    o = .001
    if near:
        o = rolls(Y - foot, .0085, pitch) * (.45 + .55 * np.abs(np.sin(A * 8)) ** .5) - .004 + .0016 * crumple(A, Y)
        o = o + .0045 * smooth(.92, .70, Y) * np.sin(A * 4 + .8)      # (it stands off the thighs in broad waves)
        o = o * smooth(1.045, 1.00, Y) - .002
    p, m3 = S.on(Y, A, o)
    parts = cloth(kit, p, m3, phi, 'sleeve', wrap=True, deep=6, thick=.010)
    if near:
        e = p[-1] - m3[-1] * .004
        parts.append(tube(e, .0062, weigh(kit, e, phi), 'sleeve', 6, True, up=m3[-1], sway=sway(kit, e)))
        for side in (1, -1):          # the vents
            v = np.linspace(min(.90, foot + .14), foot + .004, 12)
            q, w = S.on(v, np.full(12, side * r_(96)), .0052)
            parts.append(tube(q, .0030, weigh(kit, q), 'cloth_dark', 4, up=w, sway=sway(kit, q)))
    return parts


# the forearm's half breadth in the sleeve, down the bone
ARM = [(-.05, .0600), (-.02, .0600), (.03, .0610), (.08, .0590), (.14, .0520), (.19, .0445), (.225, .0385), (.26, .0360)]


def sleeve(kit, side, t):
    """Full over the shoulder and the elbow, close at the wrist; rolls run round it a hand's half apart."""
    k, long = kit.k, kit.body.lengths['upperArm']
    cols = kit.pick(23, 7, 5)
    u = np.linspace(-1, 1, cols)
    F = kit.of(t + 'Forearm')
    G, W = [], []
    q = np.asarray(kit.pick(np.concatenate([np.linspace(-46, 100, 17), np.linspace(108, 90 + (long / k - .050) / shoulders.LONG, 14)]), [-46, 45, 150, 250], [-40, 90, 240]), float)
    down = np.where(q < 90, (q - 90) * .0014, (q - 90) * shoulders.LONG)          # (m along it from the shoulder's side)
    fat = keyed([(-.25, -.0080), (-.10, -.0060), (-.02, -.0020), (.08, .0030), (.25, .0060)], down, True)
    for x, d, o in zip(q, down, fat):
        o = o + kit.pick(0, .003, .004)
        if kit.near:                  # (the rolls lean round the arm)
            o = o + rolls(d + .012 * np.sin(u * np.pi + .6), .0085) - .004 + .0018 * crumple(u * 3, d)
        G.append(shoulders.tube_at(kit, side, t, u, x, o))
        W.append(shoulders.weigh(kit, t, np.full(cols, x)))
    az = turned((u + .5) * np.pi, side)
    y = np.array(kit.pick(np.concatenate([[-.034, -.020, -.008, .004, .016, .028, .040], np.linspace(.052, .248, 21)]), [0.0, .10, .245], [.02, .24])) * k
    mixes = [kit.mix(t + 'UpperArm', t + 'Forearm', x) for x in (ELBOW if kit.near else (0, .5, .5, .5, 1) if kit.crowd else (0, 0, 0, 1, 1))]
    for v in y:
        r = keyed(ARM, np.array([v / k]), True)[0] * k * np.ones(cols)
        if kit.near:
            r = r + rolls(v / k + .010 * np.sin(u * np.pi + 1.9), .0078) - .0035 + .0016 * crumple(u * 3 + 1, v / k)
        r = np.maximum(r, F.radius(np.full(cols, max(v, -.02 * k)), az) + .004)
        G.append(F.world(np.full(cols, v), az, r))
        w = np.zeros((cols, kit.bones))
        x = float(np.clip((v / k + .045) / .090, 0, 1)) * 4
        for i, b in enumerate(mixes):
            w[:, b] += max(0, 1 - abs(x - i))
        W.append(w / w.sum(1, keepdims=True))
    G = np.array(G)
    n = unit(G - G.mean(1, keepdims=True))
    W = np.concatenate([np.pad(w, ((0, 0), (0, kit.bones - w.shape[1]))) for w in W])
    parts = [face_out(sheet(G.reshape(-1, 3), len(G), cols, W, 'sleeve'), n.reshape(-1, 3))]
    if kit.near:
        e = W[-cols:]
        parts.append(tube(G[-1][:-1] - n[-1][:-1] * .003, .0055, e[:-1], 'sleeve', 5, True, up=n[-1][:-1]))
        i = face_out(sheet(np.stack([G[-1] - n[-1] * .004, G[-5] - n[-5] * .012]), 2, cols, np.concatenate([e, W[-5 * cols:-4 * cols]]), 'cloth_dark'), np.concatenate([-n[-1], -n[-5]]))
        i.side[:] = 1
        parts.append(i)
    return parts


def build(kit):
    out = {'quilt.body': torso(kit), 'quilt.collar': collar(kit), 'quilt.hem': skirt_(kit, SHORT), 'quilt.skirt': skirt_(kit, LONG)}
    for side, t in ((1, 'l'), (-1, 'r')):
        out[t + 'Sleeve.quilt'] = sleeve(kit, side, t)
    return {n: Mesh.join(p) for n, p in out.items() if p}
