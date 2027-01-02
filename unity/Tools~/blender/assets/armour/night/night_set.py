"""The night patrol: the tosei samurai's harness (samurai/) under a helmet and a mask of its own, all black (The Last Night; owner's pictures pyongyang-night 02, 03)."""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
for p in (os.path.join(HERE, '..', 'common'), os.path.join(HERE, '..', 'samurai'), HERE):
    if p not in sys.path:
        sys.path.insert(0, p)
import samurai_set
from kit import Kit

NAME = 'NightPatrol'
PARTS = [p if p != 'helmet.crest' else 'helmet.horns' for p in samurai_set.PARTS]
REPLACES, covers = samurai_set.REPLACES, samurai_set.covers


def build(body, level='near', only=None):
    kit = Kit(body, level, hull=.9, boxy=0.0)
    out = {}
    for name in [n for n in samurai_set.ORDER if n not in ('kabuto', 'menpo')] + ['horns', 'snarl']:
        if only and name not in only:
            continue
        out[name] = importlib.import_module(name).build(kit)
    return out, kit
