"""The noble knight of about 1480 in white harness: every part of k80/ under the family's names. He wears no mail skirt or quilted coat of the family's: the harness is drawn in at the waist
far inside their outline, so his doublet's sleeves and the hem of mail under the fauld are his own (k80/cloth.py)."""
import numpy as np
from core import Mesh
from k80 import armet, arms, bevor, cloth, hands, legs, sabatons, sallet, shoulders, tassets, trunk

ORDER = [cloth, legs, sabatons, trunk, tassets, bevor, arms, shoulders, hands, sallet]
# the pieces' own names -> the family's
NAMES = {'helmet.bowl': 'helmet.k80.bowl', 'helmet.visor': 'helmet.k80.visor', 'helmet.nape': 'helmet.k80.nape', 'helmet.plume': 'helmet.k80.plume', 'bevor': 'k80.bevor', 'breast': 'k80.breast', 'rest': 'k80.lanceRest',
         'back': 'k80.back', 'collar': 'k80.collar', 'fauld': 'k80.fauld', 'belt': 'k80.belt', 'mail': 'k80.mail', 'sleeves': 'k80.doublet'}
for t in 'lr':
    NAMES.update({t + 'Hand': t + 'Hand.k80', t + 'Shoulder': t + 'K80.pauldron', t + 'Tasset': t + 'K80.tasset', t + 'Arm': t + 'K80.arm', t + 'Leg': t + 'K80.leg', t + 'Boot': t + 'K80.sabaton'})
OUTFITS = {'knight1480': ['helmet.k80.bowl', 'helmet.k80.visor', 'helmet.k80.nape', 'helmet.k80.plume', 'lHand.k80', 'rHand.k80', 'lK80.pauldron', 'rK80.pauldron', 'lK80.tasset', 'rK80.tasset', 'k80.lanceRest', 'k80.bevor', 'lK80.arm', 'rK80.arm', 'lK80.leg',
          'rK80.leg', 'lK80.sabaton', 'rK80.sabaton', 'k80.fauld', 'k80.belt', 'k80.mail', 'k80.breast', 'k80.back', 'k80.collar', 'k80.doublet']}


def build(kit):
    # (a man all of bordered plates: his gilt borders plain round rolls, and only the thickest rolled edges four-sided, to keep within 40,000 triangles)
    kit.even_rolls, kit.fine_roll = True, .0030
    whole = Mesh.join([m.build(kit) for m in ORDER])
    head = armet.build(kit)               # (another man's helmet: worn in place of the sallet and the bevor)
    del kit.even_rolls, kit.fine_roll
    whole.zone = np.where(whole.zone.astype(str) == 'steel', 'steel_white', whole.zone.astype(str)).astype(object)
    for m in head.values():
        m.zone = np.where(m.zone.astype(str) == 'steel', 'steel_white', m.zone.astype(str)).astype(object)
    return {**{mine: whole.of(old) for old, mine in NAMES.items() if (whole.part.astype(str) == old).any()}, **head}


# What each closed piece hides of the man, 20 mm inside its rims (shares of a bone, degrees round it: 0 the front, positive to his left). His own hose stay behind the thighs, in the fork and behind the knees.
_ = (-180, 180, 'all')
COVERS = {'k80.breast': [('pelvis', .42, 1.02, *_), ('spine', 0, 1, *_), ('chest', 0, 1.02, *_)], 'k80.bevor': [('neck', -.4, 1.1, *_)], 'k80.gorget': [('neck', -.4, 1.1, *_)]}
COVERS['k80.fauld'] = [('pelvis', .24, .45, *_), ('lThigh', -.4, -.08, *_), ('rThigh', -.4, -.08, *_)]      # (his hips under the hoops, as KitShelf has it for the first model)
for t, out in (('l', 1), ('r', -1)):
    arc = lambda a, b: (a, b, 'all') if out > 0 else (-b, -a, 'all')
    COVERS[t + 'K80.pauldron'] = [(t + 'Clavicle', -.1, 1.1, *_)]
    COVERS[t + 'K80.arm'] = [(t + 'UpperArm', -.3, 1.05, *_), (t + 'Forearm', -.05, 1.1, *_)]
    COVERS[t + 'K80.leg'] = [(t + 'Thigh', .36, 1.04, *arc(-78, 124)), (t + 'Thigh', .20, .37, *arc(-25, 124)), (t + 'Shin', .22, 1.1, *_), (t + 'Shin', -.04, .24, -100, 100, 'all')]
    COVERS[t + 'K80.sabaton'] = [(t + 'Foot', -.5, 1.6, *_)]
