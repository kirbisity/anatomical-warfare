"""Writes the set's three kit files. python export.py <bodies.json> <folder>"""
import sys
import numpy as np
import bascinet_set
from core import Mesh, load_bodies
from kitfile import read, write

if __name__ == '__main__':
    bodies = load_bodies(sys.argv[1])[1]
    for level in ('near', 'crowd', 'far'):
        P, kit = bascinet_set.build(bodies['standard'], level)
        path = '%s/%s.%s.kit.bytes' % (sys.argv[2], bascinet_set.NAME, level)
        write(path, Mesh.join(list(P.values())), kit, bascinet_set.NAME, bascinet_set.REPLACES, bascinet_set.covers(), parts=bascinet_set.PARTS, cords=100)
        head, a = read(path)
        kinds = [b['kind'] for b in head['bones'][17:]]
        print(level, head['triangles'], 'triangles', head['vertices'], 'points', kinds.count('hinge'), 'hinges', kinds.count('mix'), 'mixes', 'weights ok' if np.allclose(a['weights'].sum(1), 1, atol=1e-5) else 'WEIGHTS',
              'finite' if all(np.isfinite(x).all() for x in a.values()) else 'NOT FINITE', 'bones to', int(a['bones'].max()), path)
