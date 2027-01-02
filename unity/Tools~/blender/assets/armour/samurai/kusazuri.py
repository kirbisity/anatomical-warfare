"""The kusazuri: seven panels of five lames hung from the do, joined by pairs of cords. Each panel is one stiff hinge under the obi, pushed off the thighs, never through them; the two
over the thighs also turn aside with a leg that opens. They lie over one another outward from the middle of the front and of the back to those that a thigh lifts."""
import numpy as np
import hang
from around import wrap
from core import B, Mesh, smooth, unit
from hang import Capsule
from laced import rows
from shapes_of import trunk

r_ = np.radians
HINGE, FOOT = 1.036, .770
# name: the middle azimuth (degrees from the front to the l side), half its width at the top and at the foot, how far out over its neighbours, the thighs that stop it, and
# how full a thigh in its guard is where the panel lies (m)
PANELS = {'front': (0, 22.5, 18.5, 0.0, 'lr', .106), 'lFront': (47, 23, 19.5, .0070, 'l', .122), 'lSide': (93, 22, 20.5, .0010, 'l', .087), 'lBack': (151, 29.5, 24, .0060, 'l', .122),
          'rFront': (-47, 23, 19.5, .0070, 'r', .122), 'rSide': (-93, 22, 20.5, .0010, 'r', .087), 'rBack': (-151, 29.5, 24, .0060, 'r', .122)}
INNER, SLIDE = -.006, .015
HANG = .07                        # its hinge, this share down it: under the obi


def round_at(kit, y, phi):
    """The skirt's outside: from the do's foot falling outward, more to the sides."""
    y = np.asarray(y, float)
    t = np.clip((HINGE + .02 - y) / (HINGE + .02 - FOOT), 0, 1.2)
    c, s = np.cos(phi), np.sin(phi)
    front, back, side = .1230 + .064 * t, .1280 + .074 * t, .1420 + .064 * t
    r = ((np.abs(c) / np.where(c > 0, front, back)) ** 2.3 + (np.abs(s) / side) ** 2.3) ** (-1 / 2.3)
    # (closer over the hip behind the side, where the resting arm hangs and swings)
    a = np.abs(wrap(phi))
    return r - .013 * np.exp(-((a - r_(116)) / r_(24)) ** 2) * smooth(0, .4, t)


def surface(kit, name, panels=PANELS):
    mid, top, foot, over = panels[name][:4]
    k = kit.k

    def f(u, v):
        u, v = np.asarray(u, float), np.asarray(v, float)
        y = HINGE + .014 + (FOOT - HINGE - .014) * v
        phi = r_(mid + u * (top + (foot - top) * np.clip(v, 0, 1)))
        # (each panel flatter than the round it lies on, its corners a little in)
        r = round_at(kit, y, phi) + over * smooth(-.02, .25, v) + .0010
        return np.stack([-.012 + r * np.cos(phi), y - .006 * (1 - np.abs(u) ** 2) * v, r * np.sin(phi)], -1) * k
    return f


def thighs(kit, which, full):
    out = []
    for t in which:
        L = kit.of(t + 'Thigh')
        p = lambda y: L.world(np.array([y * kit.k]), np.array([0.0]), np.array([0.0]))[0]
        out += [Capsule(t + 'Thigh', p(.06), p(.36), full * kit.k, (full + .009) * kit.k)]
    return out


def bones(kit, name, panels=PANELS):
    mid, _, _, _, which, full = panels[name]
    k = kit.k
    f = surface(kit, name, panels)
    a = r_(mid)
    out = np.array([np.cos(a), 0, np.sin(a)])
    J = f(np.array([0.0]), np.array([HANG]))[0] + out * INNER * k
    E = f(np.array([0.0]), np.array([1.0]))[0] + out * INNER * k
    d = unit(E - J)
    parent = 'pelvis'
    h = hang.chain(kit, 'skirt.' + name, parent, [J, E], axis=unit(np.cross(d, out)), limits=(4 if 'Side' in name else 8,), stops=[thighs(kit, which, full)], halves=(.090 if 'Back' in name else .070 if panels is PANELS else max(.070, (1.15 if name.startswith("o") else .75) * np.linalg.norm(f(np.array([1.0]), np.array([.7])) - f(np.array([-1.0]), np.array([.7]))) / 2 / k),), pushed=112, hang=1.0, slide=SLIDE, ground=True)[0]
    return h


def build(kit):
    trunk(kit)
    parts = []
    for name in PANELS:
        f = surface(kit, name)
        mid = r_(PANELS[name][0])
        out = lambda p: np.stack([p[..., 0] + .012 * kit.k, 0 * p[..., 1], p[..., 2]], -1)
        if kit.far:
            bone = B['pelvis']
        else:
            h = bones(kit, name)
            kit.chains[name] = h
            bone = h.index
        cols = kit.pick(9, 3, 2)
        at = np.linspace(-.74, .74, 4)
        if kit.near:
            ms = rows(kit, f, out, 5, lambda i: bone, cols, 'spaced', at=at, inner=False, thick=.0018, sway=lambda v: v, foot=lambda u: .045 * np.abs(u) ** 6, proud=.0030, lap=.14)
        else:
            ms = rows(kit, f, out, 1, lambda i: bone, cols, 'spaced', sway=lambda v: v)
        parts.append(Mesh.join(ms).named('skirt.' + name))
    return Mesh.join(parts)
