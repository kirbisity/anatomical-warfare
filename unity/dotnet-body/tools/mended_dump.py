"""The armour kits' body dump (Tools~/blender/assets/armour/common/dump_body.mjs: bodies.json) with the skin mended as the game now draws it (BodyForm).
   python mended_dump.py <bodies.json> <dir of the skins written by `HACS_BODY_OUT=<dir> dotnet test unity/dotnet-body`> <out.json>
Each skin point of `skin` and `dressed` moves by what BodyForm moves it (the mended skin less the old, both from the C#); the clothes, the weights, the bind
and the poses are the old file's. The crowd's mesh is not mended (the game does not mend it)."""
import json, sys
import numpy as np
src, cs, out = sys.argv[1:4]
d = json.load(open(src))
for name, b in d['bodies'].items():
    old = np.array(json.load(open(f'{cs}/{name}-old.json'))['positions']).reshape(-1, 3)
    new = np.array(json.load(open(f'{cs}/{name}-mended.json'))['positions']).reshape(-1, 3)
    for key in ('skin', 'dressed'):
        mesh = b[key]
        at = [i for i, r in enumerate(mesh['regions']) if r == 'skin']
        assert len(at) == len(old), (name, key, len(at), len(old))
        P = np.array(mesh['positions']).reshape(-1, 3)
        P[at] += new - old
        mesh['positions'] = [round(float(v), 6) for v in P.reshape(-1)]
    print(name, 'most moved (m)', round(float(np.linalg.norm(new - old, axis=1).max()), 4))
d['bodyForm'] = 'mended'
json.dump(d, open(out, 'w'), separators=(',', ':'))
