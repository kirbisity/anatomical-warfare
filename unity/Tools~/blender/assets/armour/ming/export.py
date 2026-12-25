"""Writes the set's three kit files. python export.py <bodies.json> <folder>"""
import sys
import numpy as np
import ming_set
from core import Mesh, load_bodies
from kitfile import read, write

REPLACES = ['armor', 'top', 'feet', 'head']
# What the fixed closed pieces hide of the man under them (shares of a bone; the whole way round), 20 mm inside their rims.
ROUND = (-180, 180)
COVERS = [(bone, a, b, *ROUND, 'all') for bone, a, b in (
    ('pelvis', .46, 1.02), ('spine', 0, 1), ('chest', 0, .86),
    ('lClavicle', .4, 1.1), ('rClavicle', .4, 1.1), ('lUpperArm', -.12, 1.02), ('rUpperArm', -.12, 1.02), ('lForearm', 0, .74), ('rForearm', 0, .74),
    # (the top of the thigh before and outside: always under the coat's hem and the panel, and what a deep lunge brings up into them)
    ('lShin', .34, 1.05), ('rShin', .34, 1.05), ('lFoot', -.4, 1.4), ('rFoot', -.4, 1.4))]
COVERS += [('lThigh', -.15, .42, -15, 85, 'all'), ('rThigh', -.15, .42, -85, 15, 'all')]


def covers():
    return [dict(zip(('bone', 'from', 'to', 'arcFrom', 'arcTo', 'hide'), c)) for c in COVERS]


if __name__ == '__main__':
    bodies = load_bodies(sys.argv[1])[1]
    for level in ('near', 'crowd', 'far'):
        P, kit = ming_set.build(bodies['standard'], level)
        path = '%s/%s.%s.kit.bytes' % (sys.argv[2], ming_set.NAME, level)
        write(path, Mesh.join(list(P.values())), kit, ming_set.NAME, REPLACES, covers())
        head, a = read(path)
        kinds = [b['kind'] for b in head['bones'][17:]]
        print(level, head['triangles'], 'triangles', head['vertices'], 'points', kinds.count('hinge'), 'hinges', kinds.count('mix'), 'mixes', 'weights ok' if np.allclose(a['weights'].sum(1), 1, atol=1e-5) else 'WEIGHTS',
              'bones to', int(a['bones'].max()), path)
