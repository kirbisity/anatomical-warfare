"""The mail shirt's skirt, from under the breastplate to mid-thigh: heavy and close, one closed piece on six panels of two hinges each (common/drape.py).
The jupon's skirt hangs on the same hinges (surcoat.py), so the two lie together however he moves."""
import numpy as np
from core import B, Mesh, keyed, smooth, unit, weights
from drape import Ring
from hang import Capsule
from shapes import face_out, sheet
from trunk import WAIST, around_, shape

r_ = np.radians
HINGE, FOLD, HEM = 1.035, .865, .700      # (the upper line high enough for a thigh raised level to come up under it)
# the panels: which way round each looks (degrees), half its width, how much of the way to the next it keeps, how much slighter than from before the leg is for it
PANELS = {'mid': (0.0, 0.1483, 0.325, 0.0199), 'Front': (41.9733, 0.094, 0.2734, 0.02), 'Side': (99.7402, 0.1476, 0.1504, -0.033), 'Back': (135.9565, 0.1549, 0.1737, 0.02), 'tail': (180.0, 0.16, 0.3798, 0.0057)}
PANELS_CROWD = {'Front': (38.7484, 0.16, 0.45, -0.0071), 'Side': (108.2967, 0.16, 0.05, -0.035), 'Back': (145.5219, 0.1561, 0.45, 0.0016)}
MORE = (0.0006, 0.0050)               # the stops' own room, the upper hinges' and the lower ones'


def panels(kit):
    """{name: its row above}, the middle ones once, the others on each side."""
    out = {}
    for n, v in (PANELS if kit.near else PANELS_CROWD).items():
        for t, s in ((('', 1),) if n in ('mid', 'tail') else (('l', 1), ('r', -1))):
            out[t + n] = (r_(v[0]) * s, *v[1:])
    return out


INNER = -.004                     # the hinges lie on its inner face


def thigh(kit, t, more=0.0, slight=0.0):
    """The thigh in its cuisse, as what pushes a panel."""
    L = kit.of(t + 'Thigh')
    p = lambda y: L.world(np.array([y * kit.k]), np.array([0.0]), np.array([0.0]))[0]
    a = slight + more
    return [Capsule(t + 'Thigh', p(.05), p(.20), (.099 + a) * kit.k, (.103 + a) * kit.k), Capsule(t + 'Thigh', p(.20), p(.36), (.103 + a) * kit.k, (.082 + a * .8) * kit.k)]


def ring(kit):
    """The skirt's hinges (made once)."""
    if 'skirt' in kit.chains or kit.far:
        return kit.chains.get('skirt')
    line = lambda phi, y: around_(kit, y / kit.k, phi, INNER)[0]
    P = panels(kit)
    legs = lambda n, m: [c for t in ('lr' if n in ('mid', 'tail') else n[0]) for c in thigh(kit, t, m, P[n][3])]
    y = np.array([HINGE, FOLD, HEM] if kit.near else [HINGE, HEM]) * kit.k
    stops = (lambda n: [legs(n, m) for m in MORE]) if kit.near else (lambda n: [legs(n, .012)])
    # (the sides swing little: the arms hang there)
    loose = {n: ((.5, 1.0) if 'Side' in n else (5, 7)) if kit.near else (1.0,) if 'Side' in n else (6,) for n in P}
    R = Ring(kit, 'skirt', 'pelvis', {n: v[0] for n, v in P.items()}, line, y, stops, {n: (v[1],) for n, v in P.items()}, hold={n: v[2] for n, v in P.items()}, limits=loose, pushed=kit.pick((125, 60), (125,), 0), hang=kit.pick((.55, .5), (.55,), 0),
             slide=kit.pick((.005, 0.0), (.005,), 0), ground=True)
    kit.chains['skirt'] = R
    return R


def heights(kit, top, foot):
    """The rows a hung sheet has: even ones, and close ones by the hinge lines, the same in the mail and in the cloth over it."""
    if kit.far:
        return np.array([top, .98, foot])
    if kit.crowd:
        return np.array([top, HINGE + .006, HINGE - .055, .5 * (HINGE - .055 + foot), foot])
    folds = np.array([h + d for h in (HINGE, FOLD) for d in (.030, .010, -.010, -.030)])
    even = np.linspace(1.075, HEM, 13)
    even = even[np.abs(even[:, None] - folds).min(1) > .012]
    y = np.concatenate([even, folds])
    y = y[(y < top - .008) & (y > foot + .008)]
    return np.unique(np.round(np.concatenate([[top, foot], y]), 5))[::-1]


def weigh(kit, p, phi):
    """Between the waist and the hinges it goes with the hips and the loins; below, with the panels."""
    y = p[:, 1]
    up = smooth(1.03 * kit.k, 1.080 * kit.k, y)
    # (the loins as between hips and chest: the spine's own bone is filled out by a man's belt line, whatever his girth)
    base = weights(len(p), {'pelvis': 1 - .5 * up, 'chest': .5 * up}, kit.bones)
    if kit.far:
        s = smooth(1.0 * kit.k, .78 * kit.k, y) * .8
        l = smooth(-.05, .05, p[:, 2])
        return weights(len(p), {'pelvis': (1 - s) * (1 - up), 'chest': (1 - s) * up, 'lThigh': s * l, 'rThigh': s * (1 - l)}, kit.bones)
    return ring(kit).weigh(base, y, phi, .028 * kit.k)


def folds(kit, y, phi):
    """Mail and cloth fall in shallow folds, deeper to the hem (m)."""
    if not kit.near:
        return 0 * phi
    # (none at the sides, where the arms hang)
    return smooth(.99, .72, y) * (.0024 * np.sin(phi * 9 + .6) + .0014 * np.sin(phi * 14 + 2.0)) * (1 - .85 * np.exp(-((np.abs(phi) - 1.45) / .45) ** 2))


def hung(kit, top, foot, out, zone, cols, lo=-np.pi, hi=np.pi, inner=3, inner_zone=None, sway=.35):
    """A sheet round the hips from `top` to `foot` (a height, or one for each azimuth), `out`(y, phi) over the outline."""
    phi = np.linspace(lo, hi, cols)
    f = foot(phi) if callable(foot) else np.full(cols, foot)
    y = heights(kit, top, float(f.min()))
    Y = np.repeat(y[:, None], cols, 1)
    # (a hem that is not level: the last rows are drawn to it)
    Y = np.maximum(Y, np.where(Y < HINGE - .04, f[None] + (Y - f.min()) * .25, 0)) if callable(foot) else Y
    p, n = around_(kit, Y, phi[None], out(Y, phi[None]) + folds(kit, Y, phi[None] + 0 * Y))
    q, m3 = p.reshape(-1, 3), n.reshape(-1, 3)
    W = weigh(kit, q, np.tile(phi, len(y)))
    s = sway * smooth(HINGE, HEM, Y).ravel()
    m = face_out(sheet(q, len(y), cols, W, zone, sway=s), m3)
    m.uv[:, 0] = np.tile(phi, len(y)) * .960 / (2 * np.pi)          # (its rings in straight files down to the hem, opening a little; a whole number of them round, so they run on where the sheet meets)
    parts = [m]
    if kit.near and inner:
        back = m.copy(q - m3 * .003)
        back.f, back.side = m.f[:, ::-1], np.ones(len(m.f), int)
        back.zone = np.array([inner_zone or zone] * len(m.f), dtype=object)
        row = np.repeat(np.arange(len(y) - 1), (cols - 1) * 2)
        parts.append(back.keep(row >= len(y) - 1 - inner))
        e = len(q) - cols
        edge = np.concatenate([q[e:], q[e:] - m3[e:] * .003])
        w = sheet(edge, 2, cols, np.concatenate([W[e:], W[e:]]), zone, sway=np.concatenate([s[e:], s[e:]]))
        w.side[:] = 1
        parts.append(face_out(w, np.tile([0, -1.0, 0], (2 * cols, 1))))
    return parts, p, n, W


def build(kit):
    shape(kit)
    # (narrow where the breastplate's foot stands over it, and out to the hips below)
    out = lambda y, phi: kit.pick(0, 0, .016) + kit.pick(-.0060, -.012, -.012) * smooth(1.030, 1.058, y) * smooth(1.75, 1.55, np.abs(phi)) + 0 * phi
    parts, *_ = hung(kit, WAIST + .012, HEM, out, 'mail', kit.pick(49, 13, 7), inner=5)
    return Mesh.join(parts).named('mail.skirt')
