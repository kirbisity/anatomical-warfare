"""The obi: a white sash wound twice over the laces between the do and its skirt, knotted before, with a cord over it; two short ends on the front panel."""
import numpy as np
from core import B, Mesh, smooth, unit
from kusazuri import round_at, surface
from plates import border, rope
from shapes import ball, face_out, sheet, tube


def build(kit):
    if kit.far:
        return Mesh.join([band(kit, 1.045, .030, .016, 6, 0.0)]).named('sash')
    parts = [band(kit, 1.063, .020, .0032, kit.pick(28, 10, 0), .3), band(kit, 1.0475, .0175, .0078, kit.pick(28, 10, 0), 1.7)]
    if not kit.near:
        return band(kit, 1.050, .026, .009, 10, 0.0).named('sash')
    k = kit.k
    waist = B['spine']
    W = np.zeros((1, kit.bones))
    W[0, waist] = 1
    a = np.linspace(-np.pi, np.pi, 40, endpoint=False)
    p, n = at(kit, np.full(40, 1.0545) + .003 * np.sin(a * 2), a, .0162)
    parts.append(border(rope(np.concatenate([p, p[:1]]), np.concatenate([n, n[:1]]), .0040, np.repeat(W, 41, 0), 'cloth', pitch=.024)))
    # the knot, a little to the l side
    c, nn = (x[0] for x in at(kit, np.array([1.052]), np.array([.26]), .0170))
    parts.append(border(ball(c, .0150, W[0], 'sash', 8, 5, (.75, 1.05, .95))))
    for s, y in ((1, .004), (-1, -.004)):
        q, m = at(kit, np.array([1.052 + y * .5, 1.054 + y, 1.052 + y, 1.048 + y]), .26 + s * np.array([.03, .13, .22, .27]), np.array([.017, .020, .016, .012]))
        parts.append(border(tube(q, np.array([.0085, .0135, .0125, .004]), np.repeat(W, 4, 0), 'sash', 6, up=m, squash=.55)))
    # its ends, on the panel under them
    h = kit.chains['front'].index
    f = surface(kit, 'front')
    for u, v1, w in ((.42, .50, .021), (.66, .42, .020)):
        v = np.linspace(-.02, v1, 6)
        q = f(np.array(u) + .10 * v, v)
        out = unit(np.stack([q[:, 0], 0 * v, q[:, 2]], 1))
        across = unit(np.cross([0, 1, 0], out))
        width = w * (.55 + .5 * smooth(0, .3, v))[:, None]
        lift = (.0075 + .002 * np.sin(v * 16 + u * 9))[:, None]
        g = np.stack([q - across * width / 2 + out * lift, q + out * (lift + .0035), q + across * width / 2 + out * lift], 1) * 1.0
        S = np.zeros((18, kit.bones))
        S[:, h] = 1
        parts.append(face_out(sheet(g.reshape(-1, 3), 6, 3, S, 'sash', .0022, np.repeat(out, 3, 0), sway=np.repeat(v / v1, 3).clip(0, 1) * .5), None))
    return Mesh.join(parts).named('sash')


def at(kit, y, phi, out):
    """On the waist's own round, between the do and the skirt."""
    y, phi = np.broadcast_arrays(np.asarray(y, float), np.asarray(phi, float))
    r = round_at(kit, np.minimum(y, 1.045), phi) + out + .007 * np.clip(-np.cos(phi), 0, 1)
    return np.stack([-.012 + r * np.cos(phi), y, r * np.sin(phi)], -1) * kit.k, np.stack([np.cos(phi), 0 * phi, np.sin(phi)], -1)


def band(kit, y, half, out, cols, turn):
    phi = np.arange(cols) * 2 * np.pi / cols
    # cloth, not a strap: two soft folds along it
    lay = kit.pick([(-1, -.002), (-.72, .0075), (-.30, .0055), (.05, .0090), (.45, .0060), (.80, .0080), (1, -.002)], [(-1, .004), (1, .004)], [(-1, .004), (1, .004)])
    g, n = [], []
    for v, o in lay:
        wave = (.0016 * np.sin(phi * 5 + v * 3 + turn) + .0012 * np.sin(phi * 9 + turn * 2)) if kit.near else 0
        p, m = at(kit, y + v * half + .004 * np.sin(phi + turn) * (1 if kit.near else 0), phi, out + o + wave)
        g.append(p)
        n.append(m)
    waist = B['spine']
    W = np.zeros((len(lay) * cols, kit.bones))
    W[:, waist] = 1
    return face_out(sheet(np.array(g).reshape(-1, 3), len(lay), cols, W, 'sash', wrap=True), np.array(n).reshape(-1, 3))
