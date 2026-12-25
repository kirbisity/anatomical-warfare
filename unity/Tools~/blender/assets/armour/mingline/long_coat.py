"""The long coat of the brigandine foot (photographs 10, 13 and 39): the officer's own coat, and these four panels of it to the knee on his skirt's hinges, the iron
plates on their insides."""
import numpy as np
import skirt
from core import Mesh

LONG = .440                      # its hem


def panels(kit):
    """{name: mesh}."""
    was, skirt.HEM = skirt.HEM, LONG
    out = {}
    for name, side, lo, hi, over in skirt.panels(kit):
        front = 'Front' in name
        parts = skirt.panel(kit, kit.chains[name], side, lo, hi, over, front)
        if kit.near:                      # (and the upper rows of heads, which the officer's flap had hidden)
            parts.append(skirt.heads(kit, kit.chains[name], side, lo, hi, over, front, np.arange(.79 + .039 * 5, .80, -.039) * kit.k))
        out[name] = plated(kit, Mesh.join(parts))
    skirt.HEM = was
    return out


def plated(kit, m):
    z = m.zone.astype(str)
    m.zone[(m.side == 1) & (z == 'cloth_dark')] = 'plates'
    if not kit.near:
        m.zone[z == 'cloth'] = 'riveted'
    return m
