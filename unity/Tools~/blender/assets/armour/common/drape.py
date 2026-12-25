"""Cloth and mail that hang round a man in one closed piece: a ring of hinged panels, each solved on its own, the cloth between two of them drawn between
their bones. It has no slits to gape and nothing to tuck: where one panel is pushed up by a thigh, the next follows by its nearness."""
import numpy as np
import hang
from core import unit


def between(phi, faces, hold=.12):
    """The shares of the panels that look `faces` (radians round, any order) at azimuths `phi`: two at most, going over smoothly. `hold`: how much of the way to its
    neighbour each keeps to itself (one number, or one a panel)."""
    phi = np.asarray(phi, float) % (2 * np.pi)
    order = np.argsort(np.asarray(faces) % (2 * np.pi))
    f = (np.asarray(faces) % (2 * np.pi))[order]
    hold = np.broadcast_to(np.asarray(hold, float), (len(f),))[order]
    out = np.zeros((len(phi), len(f)))
    i = np.searchsorted(f, phi, side='right') - 1
    a, b = i % len(f), (i + 1) % len(f)
    gap = (f[b] - f[a]) % (2 * np.pi)
    t = ((phi - f[a]) % (2 * np.pi)) / gap
    t = np.clip((t - hold[a]) / (1 - hold[a] - hold[b]), 0, 1)
    t = t * t * (3 - 2 * t)
    at = np.arange(len(phi))
    out[at, order[a]] += 1 - t
    out[at, order[b]] += t
    return out


class Ring:
    """`faces`: {name: which way round each panel looks}; `line`(face, height) -> its places; `heights`: the hinge lines and the hem."""

    def __init__(self, kit, name, parent, faces, line, heights, stops, halves, hold=.12, **more):
        self.kit, self.names, self.heights = kit, list(faces), np.asarray(heights, float)
        self.faces = np.array([faces[n] for n in self.names])
        self.chains = []
        self.hold = np.array([hold[n] for n in self.names]) if isinstance(hold, dict) else hold
        pick = lambda v, n: v[n] if isinstance(v, dict) else v
        for n in self.names:
            J = np.array([line(faces[n], y) for y in heights])
            out = np.array([np.cos(faces[n]), 0, np.sin(faces[n])])
            self.chains.append(hang.chain(kit, '%s.%s' % (name, n), parent, J, axis=unit(np.cross(unit(J[1] - J[0]), out)), stops=stops(n), halves=pick(halves, n), **{k: pick(v, n) for k, v in more.items()}))

    def weigh(self, base, y, phi, blend=.03):
        """`base`: the weights above the hinge line; y, phi: the points' heights and azimuths at rest."""
        share = between(phi, self.faces, self.hold)
        n = max([base.shape[1]] + [c[-1].index + 1 for c in self.chains])
        out = np.zeros((len(base), n))
        for i, c in enumerate(self.chains):
            down = self.heights[0] - np.asarray(y, float)
            scale = (self.heights[0] - self.heights[-1]) / sum(h.length for h in c)
            W = hang.share_out(c, base, down / scale, blend)
            out[:, :W.shape[1]] += W * share[:, i:i + 1]
        return four(out)


def four(W, most=4):
    """At most four bones a point."""
    if (W > 1e-9).sum(1).max() <= most:
        return W
    cut_ = np.sort(W, axis=1)[:, -most][:, None]
    W = np.where(W >= cut_, W, 0)
    return W / W.sum(1, keepdims=True)
