"""The arming doublet's sleeves, with mail over the top of the arm and the armpit; and the short skirt of mail that shows under the culet and between the
tassets. The hose are the game's own."""
import numpy as np
import hang
from core import B, Mesh, keyed, smooth, unit, weights
from joint import Sleeve
from shapes import face_out, sheet
from .trunk import oval, thigh_stops

HIPS = {'near': (.130, .152, .172), 'crowd': (.118, .146, .160), 'far': None}      # the mail's own round, inside the hoops
SHOULDER, ELBOW = (0, .5, 1), (0, .25, .5, .75, 1)      # the shares of each joint's turn its cloth is drawn through (the couter's lames ride the elbow's)


def weigh(kit, t, y, n):
    up = kit.body.lengths['upperArm']
    W = np.zeros((len(y), kit.bones))
    for a, b, lo, hi, c in (('chest', t + 'UpperArm', -.03 * kit.k, .07 * kit.k, SHOULDER), (t + 'UpperArm', t + 'Forearm', up - .045 * kit.k, up + .045 * kit.k, ELBOW)):
        first = b.endswith('Forearm')
        if not kit.near:
            c = (0, 1) if kit.far or not first else (0, .5, 1)
        bones = [kit.mix(a, b, q) for q in c]
        W = np.pad(W, ((0, 0), (0, kit.bones - W.shape[1])))
        s = np.clip((y - lo) / (hi - lo), 0, 1) * (len(c) - 1)
        have = W[:, B[a]].copy() if first else np.ones(len(y))
        W[:, B[a]] = 0
        for i, q in enumerate(bones):
            W[:, q] += have * np.clip(1 - np.abs(s - i), 0, 1)
    return np.repeat(W / W.sum(1, keepdims=True), n, 0)


def arm(kit, side, t):
    k = kit.k
    from .arms import TAPER, upper_arm
    U, F = upper_arm(kit, t), Sleeve(kit.of(t + 'Forearm'))
    long = U.limb.length
    U.drawn_in(long, .07 * k, .16)
    F.front, F.back, F.left, F.right = (np.minimum(r, keyed(TAPER, F.ys / k, True) * k) for r in (F.front, F.back, F.left, F.right))
    F.drawn_in(.01 * k, .07 * k, .16)
    cols = kit.pick(12, 6, 4)
    az = np.arange(cols) * 2 * np.pi / cols
    along = np.concatenate([np.linspace(-.035 * k, long - .012, kit.pick(8, 3, 2)), long + np.linspace(.012, .198 * k, kit.pick(6, 2, 2))])
    g = []
    for y in along:
        at = np.full(cols, y)
        fold = (.0012 * np.sin(y * 190 + 3 * np.sin(az)) + .0008 * np.sin(y * 260 + az * 2)) if kit.near else 0
        if y < long:
            tuck = .020 * smooth(.070, .010, y / k)                     # (small under the pauldron)
            most = keyed([(-.04, .029), (0, .033), (.03, .041), (.06, .0465), (.10, .0480), (.14, .070)], y / k) * k     # (inside its lames)
            g.append(U.limb.world(at, az, np.clip(U.radius(at, az) - .001 + fold - tuck, .030 * k, most)))
        else:
            g.append(F.limb.world(at - long, az, F.radius(at - long, az) - .001 + fold))
    g = np.array(g)
    # (drawn in within the elbow's open side, under its two narrow plates)
    near = np.exp(-(((along - long) / (.075 * k)) ** 4))[:, None, None]
    mid = g.mean(1, keepdims=True)
    g = g + (mid - g) * .10 * near
    way = unit(g - g.mean(1, keepdims=True)).reshape(-1, 3)
    m = face_out(sheet(g.reshape(-1, 3), len(along), cols, weigh(kit, t, along, cols), 'sleeve', wrap=True), way)
    rows = np.repeat(np.arange(len(along) - 1), cols * 2)
    m.zone = np.where(along[rows] < .085 * k, 'mail_white', 'sleeve').astype(object)
    return m


def skirt(kit):
    """Mail under the hoops: before, sewn inside the lowest hoop; behind, in two halves that a thigh pushes out."""
    if kit.far:
        return []
    k, parts = kit.k, []
    line = lambda phi, y: np.stack([-.022 + oval(phi, *HIPS[kit.level]) * np.cos(phi), y + 0 * phi, oval(phi, *HIPS[kit.level]) * np.sin(phi)], -1) * k
    for front in (True, False):
        for side, t in ((1, 'l'), (-1, 'r')):
            lo, hi = (0, 70) if front else (106, 180)
            cols = kit.pick(11 if front else 13, 4, 0)
            a = np.radians(np.linspace(lo, hi, cols)) * side
            y = np.linspace(.966, .898 if front else .900, kit.pick(5, 2, 0))[:, None]
            Y = np.repeat(y, cols, 1)
            g = line(a[None] + 0 * Y, Y)
            if kit.near:                        # (falling in shallow folds)
                g = g + np.stack([np.cos(a), 0 * a, np.sin(a)], -1)[None] * (.0022 * np.sin(a * 26) * smooth(.95, .90, y))[..., None]
            if front:
                h = kit.chains['fauld']['low2']
                W = weights(Y.size, {h.index: 1}, kit.bones)
            else:
                mid = np.radians(145) * side
                J, E = line(np.array([mid]), np.array([.962]))[0], line(np.array([mid]), np.array([.900]))[0]
                out = np.array([np.cos(mid), 0, np.sin(mid)])
                h = hang.chain(kit, 'mail.' + t, 'pelvis', [J, E], axis=unit(np.cross(unit(E - J), out)), limits=(8,), stops=[[c for c in thigh_stops(kit, .004) if c.bone[0] == t]], halves=(.10,), pushed=70, hang=1.0)[0] if kit.near else None
                W = weights(Y.size, {h.index if h else 'pelvis': 1}, kit.bones)
            way = unit(g - np.array([-.02 * k, 0, 0]) - [0, 1, 0] * g).reshape(-1, 3)
            parts.append(face_out(sheet(g.reshape(-1, 3), len(y), cols, W, 'mail_white', sway=np.repeat(np.linspace(0, .6, len(y)), cols)), way).named('mail'))
    return parts


def build(kit):
    from .trunk import tipping
    tipping(kit)
    return Mesh.join([arm(kit, side, t).named('sleeves') for side, t in ((1, 'l'), (-1, 'r'))] + skirt(kit))
