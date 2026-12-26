"""What of the accepted harness (../samurai) is made anew, for every samurai who wears it (the lead, 2026-12-25): the shoulder boards, which lie on the shoulder now and are tied to the do; the do's
straps, whose ends stood up behind the neck; the half mask, which stands off the game's own faces now; and straw sandals on dark socks in the place of white cords and a white sole. All else of it is lifted from its files as they were shipped (family.py)."""
import numpy as np
import dou
import menpo
import sode
import waraji
from core import Mesh
from okegawa import lift, straps
from shapes_of import trunk

COVERS = {}


def build(kit):
    trunk(kit)
    do = dou.half(kit, dou.FRONT, dou.side_of, 0.0, 'front') + dou.half(kit, dou.BACK, dou.back_of, np.pi, 'back')
    out = {'cuirass': lift(kit, Mesh.join(do), .0060)}
    if not kit.far:
        band = straps(kit, {'top': ('gilt', .0018), 'foot': ('gilt', .0018)})
        out['cuirass'] = Mesh.join([out['cuirass'], lift(kit, Mesh.join(band), .0120)] + (dou.cords(kit) if kit.near else []))
    out['helmet.mask'] = menpo.build(kit)
    boards = sode.build(kit)
    for side, t in ((1, 'l'), (-1, 'r')):
        m = boards.of(t + 'Shoulder')
        if not kit.near:                # (its lacing drawn, as KitZones.cs has it)
            m.zone[np.isin(m.zone.astype(str), ['cloth', 'lacquer'])] = 'laced_wide'
        out[t + 'Shoulder'] = m
        out[t + 'Boot'] = Mesh.join(waraji.straw(kit, side, t) + [waraji.foot(kit, side, t, False)])
    return out
