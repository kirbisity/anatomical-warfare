"""The belt: a red sash under a broad leather belt with an iron buckle, and a second strap slung across it; on the coat at the waist, with the
coat's own weights, over the hinge of the skirt. Two short tails of the sash lie on the coat's hem and swing with its panel."""
import numpy as np
from core import Mesh, smooth
from shapes import face_out, sheet, studs, tube
from coat import OUT
from skirt import ring, weigh


def around(kit, y, phi, out):
    y, phi = np.broadcast_arrays(np.asarray(y, float), np.asarray(phi, float))
    p = kit.trunk.point(kit.trunk.s_of_y(y), phi, OUT + out)
    p[..., 1] = y
    return p, np.stack([np.cos(phi), 0 * phi, np.sin(phi)], -1)


def band(kit, y, half, out, zone, cols, thick=.0045, drop=0.0):
    phi = np.arange(cols) * 2 * np.pi / cols
    mid = y + .004 * kit.k * np.cos(phi) + (drop(phi) if callable(drop) else drop)
    lay = kit.pick([(-1, 0), (-.86, 1), (.86, 1), (1, 0)], [(-1, 1), (1, 1)], [(-1, 1), (1, 1)])
    g, n = zip(*[around(kit, mid + v * half, phi, out - thick * (1 - u)) for v, u in lay])
    # stiff across: one weight for each place round it, so it does not shear
    W = np.tile(kit.trunk.weigh(around(kit, mid, phi, out)[0], kit.bones), (len(lay), 1))
    return face_out(sheet(np.array(g), len(lay), cols, W, zone, wrap=True), np.array(n).reshape(-1, 3))


def build(kit):
    k = kit.k
    cols = kit.pick(44, 14, 8)
    y = 1.012 * k
    parts = [band(kit, y, .024 * k, .0185, 'leather', cols)]
    if kit.far:
        return parts[0].named('belt')
    parts.append(band(kit, y + .021 * k, .014 * k, .0115, 'sash', cols))
    if kit.crowd:
        return Mesh.join(parts).named('belt')
    slung = lambda a: -.017 * k * np.exp(-((a - .5 + np.pi) % (2 * np.pi) - np.pi) ** 2 / .35)
    parts.append(band(kit, y - .010 * k, .010 * k, .0240, 'leather', cols, drop=slung))
    # the buckle, on the front
    p, n = (x[0] for x in around(kit, np.full(1, y + .004 * k), np.array([.30]), .026))
    si = np.array([-n[2], 0, n[0]])
    w = kit.trunk.weigh(p[None], kit.bones)
    h, b = .022 * k, .019 * k
    c = [p + si * b * x + np.array([0, h * v, 0]) for x, v in ((-1, -1), (-1, 1), (1, 1), (1, -1))]
    parts.append(tube(np.array(c), .0040, np.repeat(w, 4, 0), 'steel_dark', 5, True, up=np.tile(n, (4, 1))))
    parts.append(tube(np.array([p - si * b, p + si * b]) + n * .002, .0028, np.repeat(w, 2, 0), 'steel_dark', 4, up=np.tile(n, (2, 1))))
    q, nn = around(kit, np.full(6, y + .003 * k), np.linspace(.62, 1.35, 6), .019)
    parts.append(studs(q, nn, .0030 * k, kit.trunk.weigh(q, kit.bones), 'steel_dark'))
    return Mesh.join([Mesh.join(parts).named('belt'), Mesh.join(tails(kit)).named('sash')])


def tails(kit):
    k = kit.k
    panel = kit.chains['lFront']
    parts = []
    for a, drop, tw in ((.34, .150, .02), (.52, .120, -.05)):
        g, nn = [], []
        for t in np.linspace(0, 1, 7):
            y = (1.000 - drop * t) * k
            half = (.010 + .004 * t) * k
            p, n = ring(kit, y, a + tw * t, .024 + .0065 + .004 + .009 * float(smooth(.95, .99, y / k)))
            si = np.array([-n[2], 0, n[0]])
            g += [p - si * half - n * .002, p + n * .003, p + si * half - n * .002]
            nn += [n] * 3
        g = np.array(g)
        parts.append(face_out(sheet(g, 7, 3, weigh(kit, panel, g), 'sash', sway=smooth(1.0, .85, g[:, 1] / k) * .5), np.array(nn)))
    return parts
