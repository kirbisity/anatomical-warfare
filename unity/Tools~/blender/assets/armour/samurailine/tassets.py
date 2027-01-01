"""The munition cuirass's skirt (kusazuri): seven panels of four plain lames, each lame joined to the next by three doubled cords of which only a stitch shows, hung from the do on long
cords left open (photograph 17). They hang as the samurai's own seven do (../samurai/kusazuri.py), a little farther over
their neighbours, and lie closer on a thigh without a guard."""
import numpy as np
import kusazuri
from core import B, Mesh, unit
from kusazuri import PANELS as SAMURAIS, bones, surface
from laced import pads, rows
from plates import border, lay
from shapes import tube
from shapes_of import trunk

PANELS = {n: (mid, top, foot, over * 1.7, which, full - (0 if 'Side' in n else .012)) for n, (mid, top, foot, over, which, full) in SAMURAIS.items()}
LAMES, FIRST = 4, .135            # how far down the panel its first lame begins: above it the cords are seen
AT = (-.72, 0.0, .72)
COVERS = {}


def build(kit):
    trunk(kit)
    out = {}
    for name in PANELS:
        f, h = surface(kit, name, PANELS), None
        way = lambda p: np.stack([p[..., 0] + .012 * kit.k, 0 * p[..., 1], p[..., 2]], -1)
        bone = B['pelvis']
        if not kit.far:
            h = kit.chains.get('kusazuri.' + name) or bones(kit, name, PANELS)
            kit.chains['kusazuri.' + name] = h
            bone = h.index
        out['tasset.' + name] = Mesh.join(panel(kit, f, way, bone))
    return out


def panel(kit, f, out, bone):
    if not kit.near:
        return rows(kit, f, out, 1, lambda i: bone, kit.pick(None, 3, 2), 'none', ends=(.06, 1), sway=lambda v: v, zone='laced_wide')
    # each lame's lower corners cut off round
    foot = lambda u: .030 * np.clip((np.abs(u) - .86) / .14, 0, 1) ** 2
    cols = np.array([-1, -.95, -.86, -.5, 0, .5, .86, .95, 1])
    parts = rows(kit, f, out, LAMES, lambda i: bone, cols, 'none', ends=(FIRST, 1), lap=.16, proud=.0034, thick=.0017, sway=lambda v: v, foot=foot)
    lames = [m for m in parts if (m.side == 0).all()]
    for i, m in enumerate(lames):
        row = np.arange(len(m.f)) // ((len(cols) - 1) * 2)
        # (each lame's upper lip lies over the one above; the last one's foot is bare)
        m.zone = np.where((row == 0) | (i == LAMES - 1) & (row == row.max()), 'lacquer_edge', m.zone.astype(str)).astype(object)
    lines, W = np.linspace(FIRST, 1, LAMES + 1), np.zeros((1, kit.bones))
    W[0, bone] = 1
    for i in range(LAMES):
        h = lines[i + 1] - lines[i]
        # the stitch at each lame's head: two cords side by side
        u = np.array([a + d * .055 for a in AT for d in (-1, 1)])
        p, n = lay(f, u, np.full(6, lines[i] + h * .11), out, (2e-3, 4e-3))
        parts.append(pads(p + n * .0030, n, np.tile([0, 1, 0], (6, 1)), .0135, .0068, W, 'cloth', .0022, sides=6))
        if i == LAMES - 1:
            p, n = lay(f, np.array(AT), np.full(3, lines[i] + h * .60), out, (2e-3, 4e-3))
            parts.append(pads(p, n, np.tile([1, 0, 0], (3, 1)) + 0 * n, .0110, .0062, W, 'cloth', .0020, sides=6))
    # the long cords up to the do
    for a in AT:
        for d in (-1, 1):
            v = np.array([-.10, -.03, .05, FIRST + .015])
            p, n = lay(f, a + d * .055 * np.array([.8, 1, 1.1, 1]), v, out, (2e-3, 4e-3))
            parts.append(border(tube(p + n * np.array([-.004, .0010, .0024, .0030])[:, None], .0030, np.repeat(W, 4, 0), 'cloth', 4, up=n, squash=.6)))
    return parts
