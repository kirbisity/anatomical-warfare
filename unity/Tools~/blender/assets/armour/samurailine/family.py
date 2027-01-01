"""One wardrobe for the Japanese of about 1550 to 1615: every part authored once, on one body and one set of bones, in one file a level (SamuraiFamily.*.kit.bytes); what a man wears is a
list of its parts (OUTFITS here for the pictures, KitRecipes.cs in the game). The accepted tosei gusoku (SamuraiTosei, ../samurai) is taken in from its files as shipped, under its own
parts' names, but for what harness.py makes anew.

  python family.py <bodies.json> <folder of the shipped SamuraiTosei> <out folder> [near,crowd,far]

How a module of parts is written: ../euroline/family.py, whose machinery this uses.
Tints: 'cloth' the lacing, 'sleeve' the clothes, 'sash' the sash, cords and hair, 'lacquer' the lord's lacquer."""
import importlib.util
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location('wardrobe', os.path.join(HERE, '..', 'euroline', 'family.py'))
wardrobe = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(wardrobe)
for p in [os.path.join(HERE, '..', 'common'), os.path.join(HERE, '..', 'samurai'), HERE]:
    if p in sys.path:
        sys.path.remove(p)
    sys.path.insert(0, p)

import numpy as np
import samurai_set
from core import load_bodies
from kit import Kit
from kitfile import ZONES, read

NAME = 'SamuraiFamily'
BODY = 'standard'
MODULES = ['okegawa', 'lacedo', 'tassets', 'dress', 'jingasa', 'gear', 'helmets', 'signs', 'maru', 'oyoroi', 'sohei', 'harness']
REPLACES = samurai_set.REPLACES
wardrobe.NAME, wardrobe.BODY, wardrobe.REPLACES = NAME, BODY, REPLACES
SHIPPED = 'SamuraiTosei'
# What the coarse levels draw in place of the near level's modelled lacing, by the shipped set's parts (as KitZones.cs says it of that set by its name)
COARSE = {'ThighGuard': 'stitched', 'Shoulder': 'laced_wide', 'skirt.': 'laced'}


def shipped(folder, kit):
    """The accepted set's parts, unchanged; on the coarse levels their lacing said by the zone and no longer by the kit's name."""
    parts = wardrobe.lifted('%s/%s.%s.kit.bytes' % (folder, SHIPPED, kit.level), kit, {n: n for n in samurai_set.PARTS}, 't')
    if not kit.near:
        for n, a in parts.items():
            drawn = [z for k, z in COARSE.items() if k in n]
            if drawn:
                a['zone'][np.isin(a['zone'], [ZONES.index('cloth'), ZONES.index('lacquer')])] = ZONES.index(drawn[0])
    return parts


def build(body, level, folder, only=None):
    """{part: arrays}, the kit, and what each part hides."""
    kit = Kit(body, level, hull=.9, boxy=0.0)
    out, covers = {}, {}
    for name in only or MODULES:
        module = importlib.import_module(name)
        for n, m in module.build(kit).items():
            assert n not in out, n + ': made twice'
            # (the accepted harness's cords and rolled edges are shaded round, four sides or not, as they were shipped)
            out[n] = wardrobe.arrays_of(m, n, *([100.0] if name == 'harness' else []))
        covers.update(module.COVERS)
    out.update({n: a for n, a in shipped(folder, kit).items() if n not in out})        # (but what harness.py makes anew)
    # (the Brute's mask, black under a red helmet)
    dark = {k: v.copy() for k, v in out['helmet.mask'].items()}
    dark['zone'][dark['zone'] == ZONES.index('lacquer')] = ZONES.index('lacquer_black')
    out['helmet.mask.black'] = dark
    covers['sleeves'] = samurai_set.COVERS          # (whichever do he has, his under-dress and the rest of his harness are the accepted ones)
    return out, kit, covers


pair = lambda *names: [t + n for n in names for t in 'lr']
PANELS = ['front', 'lFront', 'rFront', 'lSide', 'rSide', 'lBack', 'rBack']
MUNITION = ['do.okegawa', 'do.straps', 'do.cords', 'robe', 'trousers.plain', 'sash.plain'] + ['tasset.' + p for p in PANELS] + pair('Arm.plain', 'Gaiter', 'Sandal')
BAREFOOT, SOCKS = pair('Bare'), pair('Sock')
HARNESS = [p for p in samurai_set.PARTS if not p.startswith('helmet.') and p != 'cuirass']
GREAT = ['oyoroi.oFront', 'oyoroi.oSideL', 'oyoroi.oSideR', 'oyoroi.oBack'] + pair('GreatSode')
MARU = ['do.maru', 'do.straps', 'do.cords', 'robe', 'sash.plain'] + ['maru.' + p for p in PANELS] + pair('Sleeve.short')
OUTFITS = {
    'ashigaru.gun': ['helmet.jingasa', 'mon.ring', 'helmet.mon.ring', 'gear.box', 'gear.flask', 'gear.match'] + MUNITION + BAREFOOT,
    'ashigaru.spear': ['helmet.jingasa', 'mon.leaves', 'helmet.mon.leaves', 'sashimono', 'sashimono.leaves', 'gear.rations'] + MUNITION + SOCKS,
    'ashigaru.bare': ['hat.band'] + MUNITION + BAREFOOT,
    'raider': MARU,
    'raider.sode': MARU + pair('Shoulder'),
    'raider.hat': ['helmet.jingasa'] + MARU,
    'great': ['helmet.hoshi', 'helmet.wide', 'helmet.crest.tall', 'do.oyoroi', 'do.straps', 'do.cords'] + GREAT + ['robe', 'lArm.plain', 'rSleeve.cloth', 'trousers', 'sash'] + pair('Leg', 'Fur'),
    'great.sun': ['helmet.hoshi', 'helmet.wide', 'helmet.crest.sun', 'do.oyoroi', 'do.straps', 'do.cords'] + GREAT + ['sleeves', 'trousers', 'sash'] + pair('ThighGuard', 'Arm', 'Hand', 'Leg', 'Boot'),
    'great.mask': ['helmet.hoshi', 'helmet.wide', 'helmet.crest.tall', 'helmet.mask', 'do.oyoroi', 'do.straps', 'do.cords'] + GREAT + ['sleeves', 'trousers', 'sash'] + pair('ThighGuard', 'Arm', 'Hand', 'Leg', 'Boot'),
    'brute': ['helmet.mask.black' if p == 'helmet.mask' else p for p in samurai_set.PARTS if p != 'helmet.crest'],
    'monk': ['helmet.hood', 'do.maru', 'do.straps', 'do.cords', 'mantle', 'mantle.mBack', 'mantle.mSideL', 'mantle.mSideR', 'beads'] + pair('Sleeve.wide') + ['maru.' + p for p in PANELS if 'Back' not in p] + ['sleeves', 'trousers'] + pair('ThighGuard', 'Arm', 'Hand', 'Leg', 'Boot'),
    'tosei': samurai_set.PARTS,
    'nuinobe': ['helmet.suji', 'helmet.neck', 'helmet.crest.crescent', 'helmet.mask', 'do.nuinobe', 'do.straps', 'do.cords'] + HARNESS,
    'maru': ['helmet.suji', 'helmet.nape', 'do.maru', 'do.straps', 'do.cords'] + HARNESS,
    'zunari': ['helmet.zunari', 'helmet.neck', 'helmet.mask', 'helmet.crest.sun', 'do.okegawa', 'do.straps', 'do.cords'] + HARNESS,
    'suji': ['helmet.suji', 'helmet.nape', 'helmet.mask', 'helmet.crest.antlers'] + ['cuirass'] + HARNESS,
    'kuwagata': ['helmet.suji', 'helmet.neck', 'helmet.crest.kuwagata'] + ['cuirass'] + HARNESS,
}

if __name__ == '__main__':
    bodies = load_bodies(sys.argv[1])[1]
    for level in (sys.argv[4] if len(sys.argv) > 4 else 'near,crowd,far').split(','):
        parts, kit, covers = build(bodies['standard'], level, sys.argv[2])
        head = wardrobe.write('%s/%s.%s.kit.bytes' % (sys.argv[3], NAME, level), parts, kit, covers)
        print(level, head['triangles'], 'triangles', len(kit.own), 'bones', len(parts), 'parts', {o: sum(len(parts[p]['index']) for p in ps if p in parts) for o, ps in OUTFITS.items()}, flush=True)
        print({n: len(q['index']) for n, q in parts.items()}, flush=True)
