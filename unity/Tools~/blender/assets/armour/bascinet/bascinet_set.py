"""The late 14th-century knight, about 1380-1415, as at Agincourt: hounskull bascinet with its aventail, a globose breastplate and no back, spaudlers and closed
arms, hourglass gauntlets, legs of plate open behind the thigh, over a mail shirt that shows at the armpits, the elbows, the back and to mid-thigh; and a
jupon that can be left off. One module a piece. Sides are named as the rig's bones."""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
for p in (os.path.join(HERE, '..', 'common'), HERE):
    if p not in sys.path:
        sys.path.insert(0, p)

from kit import Kit

NAME = 'KnightBascinet'
PARTS = ['helmet.bowl', 'helmet.visor', 'helmet.aventail', 'lHand', 'rHand', 'lShoulder', 'rShoulder', 'surcoat', 'surcoat.sleeves', 'surcoat.skirt', 'belt', 'dagger', 'lArm', 'rArm', 'lLeg', 'rLeg', 'lBoot', 'rBoot', 'breast', 'back',
         'mail.skirt', 'collar', 'mail', 'sleeves']
# What the bare harness hides; all of it is whole without them.
CLOTH = ['surcoat', 'surcoat.sleeves', 'surcoat.skirt', 'belt', 'dagger']
REPLACES = ['armor', 'top', 'feet', 'head']
# What the fixed closed pieces hide of the man under them (shares of a bone, degrees round it, 0 the front and positive to the l side), 20 mm inside
# their rims. His own hose stay in the fork and over the seat, always under the mail; from mid-thigh down the kit brings its own (legs.hose).
ROUND = (-180, 180)
COVERS = [(bone, a, b, *ROUND, 'all') for bone, a, b in (
    ('pelvis', .42, 1.02), ('spine', 0, 1), ('chest', 0, 1.02), ('neck', -.4, 1.1), ('lClavicle', -.1, 1.1), ('rClavicle', -.1, 1.1), ('lUpperArm', -.3, 1.05), ('rUpperArm', -.3, 1.05), ('lForearm', -.05, 1.1), ('rForearm', -.05, 1.1),
    ('lThigh', .40, 1.1), ('rThigh', .40, 1.1), ('lShin', -.1, 1.1), ('rShin', -.1, 1.1), ('lFoot', -.5, 1.6), ('rFoot', -.5, 1.6))]
COVERS += [('lThigh', -.30, .45, 25, 150, 'all'), ('rThigh', -.30, .45, -150, -25, 'all'), ('pelvis', -1.3, .43, 40, 150, 'all'), ('pelvis', -1.3, .43, -150, -40, 'all')]      # (the outside of the hips, always under the mail skirt)
COVERS += [('lThigh', .40, .58, -78, 150, 'all'), ('rThigh', .40, .58, -150, 78, 'all'), ('lThigh', .50, .84, -78, 134, 'all'), ('rThigh', .50, .84, -134, 78, 'all'), ('lThigh', .80, 1.04, -104, 128, 'all'), ('rThigh', .80, 1.04, -128, 104, 'all'),
           ('lShin', -.04, .14, -104, 128, 'all'), ('rShin', -.04, .14, -128, 104, 'all'), ('lShin', .09, .24, -150, 150, 'all'), ('rShin', .09, .24, -150, 150, 'all')]


def covers():
    return [dict(zip(('bone', 'from', 'to', 'arcFrom', 'arcTo', 'hide'), c)) for c in COVERS]


ORDER = ['trunk', 'skirt', 'legs', 'feet', 'shoulders', 'arms', 'hands', 'surcoat', 'bascinet', 'aventail']


def build(body, level='near', only=None):
    """{piece: mesh}, and the kit with its own bones."""
    kit = Kit(body, level, hull=.9, boxy=0.0)
    out = {}
    for name in ORDER:
        if only and name not in only:
            continue
        out[name] = importlib.import_module(name).build(kit)
    return out, kit
