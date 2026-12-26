"""Writes the father's and the daughter's kits, each made on his own body. python export.py <pyFather.json> <pyDaughter.json> <folder>  (common/dump_person.mjs writes the bodies)"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
for p in ('common', 'ming', 'mingline', 'poor'):
    sys.path.insert(0, os.path.join(HERE, '..', p))
import facing
import hanbok
import numpy as np
from core import Mesh, load_bodies
from kitfile import read, write

ALL = (-180, 180)
R_ = lambda *rows: [dict(zip(('bone', 'from', 'to', 'arcFrom', 'arcTo', 'hide'), (*r, *ALL, 'all'))) for r in rows]
# (his skin stays where the coat is open and in the sleeves, whose holes show it)
COVERS = R_(('pelvis', -1.2, 1.1), ('spine', 0, 1), ('chest', 0, .70), ('lUpperArm', -.3, .16), ('rUpperArm', -.3, .16), ('lClavicle', .5, 1.4), ('rClavicle', .5, 1.4),
            ('lThigh', -.4, 1.1), ('rThigh', -.4, 1.1), ('lShin', -.1, .93), ('rShin', -.1, .93))
PEOPLE = (('FugitiveFather', hanbok.father, ['coat', 'coat.skirt', 'collar', 'ties', 'belt', 'trousers', 'bundle', 'strays', 'sleeves']),
          ('FugitiveDaughter', hanbok.daughter, ['jacket', 'chima', 'collar', 'ties', 'trousers', 'strays', 'sleeves']))

if __name__ == '__main__':
    for file, (name, make, parts) in zip(sys.argv[1:3], PEOPLE):
        data, bodies = load_bodies(file)
        body, his = bodies['standard'], data['bodies']['standard']
        own = {'body': name, 'bind': [[round(float(x), 6) for x in row] for row in his['bind']], 'girths': his['girths'],
               'lengths': {k: his['lengths'][k] for k in ('headRadius', 'forearmToFist', 'neckToHead')}}
        for level in ('near', 'crowd', 'far'):
            kit = hanbok.kit_on(body, level)
            P = make(kit)
            path = '%s/%s.%s.kit.bytes' % (sys.argv[3], name, level)
            write(path, Mesh.join([facing.mesh(m).named(k) for k, m in P.items()]), kit, name, ['top', 'bottom'], COVERS, height=body.H, parts=parts, cords=100, sharp=75, own=own, soot=lambda p: hanbok.soot(kit, p))
            head, a = read(path)
            print(name, level, head['triangles'], 'triangles', head['vertices'], 'points', len(head['bones']), 'bones', 'weights ok' if np.allclose(a['weights'].sum(1), 1, atol=1e-5) else 'WEIGHTS',
                  'finite' if all(np.isfinite(x).all() for x in a.values()) else 'NOT FINITE', {k: int((a['part'].ravel()[a['index'].astype(int)[:, 0]] == i).sum()) for i, k in enumerate(parts)})
