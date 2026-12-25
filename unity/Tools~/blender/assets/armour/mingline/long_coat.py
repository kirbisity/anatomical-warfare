"""The long coat of the brigandine foot (photographs 10, 13 and 39): the officer's own coat, and these four panels of it to the knee on his skirt's hinges, the iron
plates on their insides."""
import numpy as np
import skirt
from core import Mesh
from jacket import BOXED
from lattice import flat

LONG = .440                      # its hem


def panels(kit):
    """{name: mesh}."""
    was, skirt.HEM = skirt.HEM, LONG
    out = {}
    for name, side, lo, hi, over in skirt.panels(kit):
        front = 'Front' in name
        parts = skirt.panel(kit, kit.chains[name], side, lo, hi, over, front)
        out[name] = plated(kit, Mesh.join(parts))
        if kit.near:
            riveted(kit, 'long.' + name, name, side, lo, hi, over, front, BOXED, .055)
    skirt.HEM = was
    return out


def riveted(kit, part, name, side, lo, hi, over, front, style, foot):
    """A skirt panel's heads: a column down each of its edges, the first beside the front's opening, the others fitted between."""
    _, p, n = skirt.cloth(kit, kit.chains[name], side, lo, hi, over, front, .990 * kit.k, skirt.HEM * kit.k, 14, 15)
    L = flat(p, n, style['step'], style['row'], (.016, .016, .012, foot))
    kit.rivets[part] = (L, *L.studs(), style['r'])


def plated(kit, m):
    m = m.keep(m.zone.astype(str) != 'stud')
    z = m.zone.astype(str)
    m.zone[(m.side == 1) & (z == 'cloth_dark')] = 'plates'
    if not kit.near:
        m.zone[z == 'cloth'] = 'riveted'
    return m
