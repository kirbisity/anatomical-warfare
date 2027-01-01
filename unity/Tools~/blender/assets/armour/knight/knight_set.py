"""A knight's Gothic field harness, German, about 1480: sallet and bevor, breast with plackart, fauld and tassets, articulated arms and legs, pointed
sabatons, over an arming doublet with mail at the gaps. One module a piece, in the order they are put on. Sides are named as the rig's bones."""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
for p in (os.path.join(HERE, '..', 'common'), HERE):
    if p not in sys.path:
        sys.path.insert(0, p)

from kit import Kit

NAME = 'KnightGothic'
PARTS = ['helmet.bowl', 'helmet.visor', 'helmet.nape', 'helmet.plume', 'lHand', 'rHand', 'lShoulder', 'rShoulder', 'lTasset', 'rTasset', 'lArm', 'rArm', 'bevor', 'lLeg', 'rLeg', 'lBoot', 'rBoot', 'fauld', 'mail', 'breast', 'back', 'collar', 'belt',
         'sleeves']
REPLACES = ['armor', 'top', 'feet', 'head']
# What the fixed closed pieces hide of the man under them (shares of a bone, degrees round it, 0 the front and positive to the l side), 20 mm inside
# their rims. His own hose stay behind the thighs, in the fork and behind the knees.
ROUND = (-180, 180)
COVERS = [(bone, a, b, *ROUND, 'all') for bone, a, b in (
    ('pelvis', .42, 1.02), ('spine', 0, 1), ('chest', 0, 1.02), ('neck', -.4, 1.1), ('lClavicle', -.1, 1.1), ('rClavicle', -.1, 1.1), ('lUpperArm', -.3, 1.05), ('rUpperArm', -.3, 1.05), ('lForearm', -.05, 1.1), ('rForearm', -.05, 1.1),
    ('lShin', .22, 1.1), ('rShin', .22, 1.1), ('lFoot', -.5, 1.6), ('rFoot', -.5, 1.6))]
COVERS += [('lThigh', .36, 1.04, -70, 100, 'all'), ('rThigh', .36, 1.04, -100, 70, 'all'), ('lThigh', .20, .37, -25, 75, 'all'), ('rThigh', .20, .37, -75, 25, 'all'),
           ('lShin', -.04, .24, -100, 100, 'all'), ('rShin', -.04, .24, -100, 100, 'all')]


def covers():
    return [dict(zip(('bone', 'from', 'to', 'arcFrom', 'arcTo', 'hide'), c)) for c in COVERS]


ORDER = ['cloth', 'legs', 'sabatons', 'trunk', 'tassets', 'bevor', 'arms', 'shoulders', 'hands', 'sallet']


def build(body, level='near', only=None):
    """{piece: mesh}, and the kit with its own bones."""
    kit = Kit(body, level, hull=.9, boxy=0.0)
    out = {}
    for name in ORDER:
        if (only and name not in only) or not os.path.exists(os.path.join(HERE, name + '.py')):
            continue
        out[name] = importlib.import_module(name).build(kit)
    return out, kit
