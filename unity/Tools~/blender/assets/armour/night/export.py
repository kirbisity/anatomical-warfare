"""Writes the night patrol's three kit files. python export.py <bodies.json> <folder>"""
import os
import sys

import night_set
import numpy as np

sys.path.append(os.path.join(night_set.HERE, '..', 'mingline'))
import facing
from core import Mesh, load_bodies
from kitfile import read, write

if __name__ == '__main__':
    bodies = load_bodies(sys.argv[1])[1]
    for level in ('near', 'crowd', 'far'):
        P, kit = night_set.build(bodies['standard'], level)
        path = '%s/%s.%s.kit.bytes' % (sys.argv[2], night_set.NAME, level)
        write(path, Mesh.join([facing.mesh(m) for m in P.values()]), kit, night_set.NAME, night_set.REPLACES, night_set.covers(), parts=night_set.PARTS, cords=100)
        head, a = read(path)
        print(level, head['triangles'], 'triangles', head['vertices'], 'points', len(head['bones']), 'bones', 'weights ok' if np.allclose(a['weights'].sum(1), 1, atol=1e-5) else 'WEIGHTS',
              'finite' if all(np.isfinite(x).all() for x in a.values()) else 'NOT FINITE', [head['zones'][i] for i in np.unique(a['zone'])])
