"""What a raider (wokou) in a do-maru has besides it: its skirt of seven panels in the same close lacing (photograph 11, right), hung on the ashigaru's own hinges, for a thigh with no guard on it;
and a short cotton sleeve, open above the elbow. Below that he is bare: his arms, legs and feet are the man's own, as the game draws them."""
import numpy as np
import sleeves
from around import turned
from core import B, Mesh, smooth
from dress import FORE
from kote import arm, cap, weigh
from kusazuri import bones, surface
from laced import rows
from shapes import face_out, sheet
from shapes_of import trunk
from tassets import PANELS

ROUND = (-180, 180, 'all')
UPPER = [(-.06, .042), (-.02, .049), (.02, .0560), (.06, .0590), (.10, .0590), (.16, .0585), (.22, .0600), (.30, .0620)]
HEM = .232                        # the sleeve's edge, down the upper arm (m on the 1.742 m man)
COVERS = {t + 'Sleeve.short': [(t + 'UpperArm', -.3, .66, *ROUND)] for t in 'lr'}


def build(kit):
    trunk(kit)
    out = {}
    for name in PANELS:
        bone = B['pelvis']
        if not kit.far:
            h = kit.chains.get('kusazuri.' + name) or bones(kit, name, PANELS)
            kit.chains['kusazuri.' + name] = h
            bone = h.index
        out['maru.' + name] = Mesh.join(panel(kit, surface(kit, name, PANELS), bone))
    for side, t in ((1, 'l'), (-1, 'r')):
        out[t + 'Sleeve.short'] = Mesh.join(sleeve(kit, side, t))
    return out


def panel(kit, f, bone):
    out = lambda p: np.stack([p[..., 0] + .012 * kit.k, 0 * p[..., 1], p[..., 2]], -1)
    if not kit.near:
        return rows(kit, f, out, 1, lambda i: bone, kit.pick(None, 3, 2), 'dense', ends=(-.02, 1), sway=lambda v: v)
    return rows(kit, f, out, 5, lambda i: bone, 15, 'dense', ends=(-.02, 1), sway=lambda v: np.clip(v, 0, 1), proud=.0028, lap=.12, thick=.0016, pitch=.026, cord=.9, foot=lambda u: .04 * np.abs(u) ** 6)


def sleeve(kit, side, t):
    k = kit.k
    U, _ = arm(kit, t, UPPER, FORE)
    cols = kit.pick(18, 7, 4)
    az = np.arange(cols) * 360 / cols
    y = np.array(kit.pick([-.100, -.070, -.040, -.012, .016, .040, .065, .095, .125, .155, .180, .205, HEM - .006, HEM], [-.09, 0, .07, .15, HEM], [-.08, .06, HEM])) * k
    g = []
    for h in y:
        d = h / k
        below = np.clip(np.cos(np.radians(az - sleeves.UNDER)), 0, 1)
        folds = .0045 * np.cos(np.radians(4 * az + 260 * d)) * smooth(.06, .20, d) if kit.near else 0
        # (hanging wide under the arm; close on the side towards the do)
        off = (.010 * smooth(.04, .20, d) + .030 * below ** 1.2 * smooth(.06, HEM, d) + folds) * (1 - .8 * np.clip(-np.sin(np.radians(az)), 0, 1) ** .7)
        g.append(cap(kit, U, side, h, turned(np.radians(az), side), np.maximum(off, -.004) * k))
    g = np.array(g)
    way = (g - g.mean(1, keepdims=True)).reshape(-1, 3)
    W = weigh(kit, t, y, cols)
    m = face_out(sheet(g.reshape(-1, 3), len(y), cols, W, 'sleeve', wrap=True), way)
    if not kit.near:
        return [m]
    # its inside, as far up as an eye gets
    n = len(y) - 5
    inner = m.copy(m.v - (g - g.mean(1, keepdims=True)).reshape(-1, 3) * .03)
    inner.f = m.f[:, ::-1]
    inner.side = np.ones(len(m.f), int)
    inner = inner.keep(np.repeat(np.arange(len(y) - 1), cols * 2) >= n)
    return [m, inner]

