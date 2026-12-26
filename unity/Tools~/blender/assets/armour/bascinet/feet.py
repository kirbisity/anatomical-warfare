"""The sabatons: pointed, of narrow lames, as the Gothic knight's; plain steel rivets."""
import importlib.util
import os
import numpy as np

spec = importlib.util.spec_from_file_location('knight_sabatons', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'knight', 'sabatons.py'))
sabatons = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sabatons)


def build(kit):
    m = sabatons.build(kit)
    m.zone = np.where(m.zone.astype(str) == 'gilt', 'steel', m.zone.astype(str)).astype(object)
    return m
