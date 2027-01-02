"""A samurai's tosei gusoku of about 1590-1600: the pointed kabuto dressed in white hair, menpo and throat guard, a do of riveted lames, sode, kote,
seven kusazuri, haidate, suneate, tabi and waraji, over a dark under-dress. One module a piece, in the order they are put on. Sides are named as the
rig's bones."""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
for p in (os.path.join(HERE, '..', 'common'), HERE):
    if p not in sys.path:
        sys.path.insert(0, p)

from kit import Kit

NAME = 'SamuraiTosei'
# (the first 24 can be knocked off or hidden, each by itself)
PARTS = ['helmet.bowl', 'helmet.crest', 'helmet.plume', 'helmet.nape', 'helmet.mask', 'lHand', 'rHand', 'lShoulder', 'rShoulder', 'skirt.front', 'skirt.lFront', 'skirt.rFront', 'skirt.lSide', 'skirt.rSide', 'skirt.lBack', 'skirt.rBack',
         'lThighGuard', 'rThighGuard', 'lArm', 'rArm', 'lLeg', 'rLeg', 'sash', 'cuirass', 'sleeves', 'trousers', 'lBoot', 'rBoot']
REPLACES = ['armor', 'top', 'bottom', 'feet', 'head']
ROUND = (-180, 180)
COVERS = [(bone, a, b, *ROUND, 'all') for bone, a, b in (
    ('pelvis', -1.2, 1.02), ('spine', 0, 1), ('chest', 0, 1.02), ('lClavicle', .34, 1.1), ('rClavicle', .34, 1.1), ('lUpperArm', -.3, 1.05), ('rUpperArm', -.3, 1.05), ('lForearm', -.05, 1.1), ('rForearm', -.05, 1.1),
    ('lThigh', -.4, 1.1), ('rThigh', -.4, 1.1), ('lShin', -.1, 1.1), ('rShin', -.1, 1.1), ('lFoot', -.5, 1.6), ('rFoot', -.5, 1.6))]
# (his nape and the slope of his shoulders inside the collar; before, his throat behind its guard stays)
COVERS += [('chest', 1.0, 1.35, 65, 180, 'all'), ('chest', 1.0, 1.35, -180, -65, 'all'), ('neck', -.6, .54, 65, 180, 'all'), ('neck', -.6, .54, -180, -65, 'all'), ('neck', .5, .74, 78, 180, 'all'), ('neck', .5, .74, -180, -78, 'all'), ('neck', -.6, .02, *ROUND, 'all')]


def covers():
    return [dict(zip(('bone', 'from', 'to', 'arcFrom', 'arcTo', 'hide'), c)) for c in COVERS]


ORDER = ['hakama', 'feet', 'suneate', 'dou', 'haidate', 'kusazuri', 'obi', 'kote', 'sode', 'tekko', 'kabuto', 'menpo']


def build(body, level='near', only=None):
    """{piece: mesh}, and the kit with its own bones."""
    kit = Kit(body, level, hull=.9, boxy=0.0)
    out = {}
    for name in ORDER:
        if (only and name not in only) or not os.path.exists(os.path.join(HERE, name + '.py')):
            continue
        out[name] = importlib.import_module(name).build(kit)
    return out, kit
