"""The Ming officer of the Korea campaign (1592-98), whole: its pieces in the order they are put on. One module a piece.

Layers out from the skin (mm): the game's own sleeves and trousers; the coat 13 over them; the skirt 14, and the coat's hem over it; the belt,
the gorget and the mirror on the coat; the arm's lames 9.5 off the sleeve. Sides are named as the rig's bones are (`l`, `r`)."""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
for p in (HERE, os.path.join(HERE, '..', 'common')):
    if p not in sys.path:
        sys.path.insert(0, p)

import arms
import belt
import boots
import coat
import helmet
import skirt
import sleeves
from kit import Kit

NAME = 'MingOfficer'
# (the skirt before the belt: the sash's tails hang on its front panel)
PIECES = {'sleeves': sleeves, 'boots': boots, 'skirt': skirt, 'coat': coat, 'belt': belt, 'arms': arms, 'helmet': helmet}


def build(body, level='near', only=None):
    """{piece: mesh}, and the kit with its own bones."""
    kit = Kit(body, level)
    out = {}
    for name, module in PIECES.items():
        if only and name not in only:
            continue
        out[name] = module.build(kit)
    return out, kit
