"""The samurai's armour through the clipping test. python test_poses.py <bodies.json> [standard|slim|heavy][.crowd] [pose ...]: the worst depth, in mm, a pose."""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'common'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import samurai_set
from check import DRIVES, covered, girths, hidden, matrices, measure, outside
from core import B, BONES, Mesh, lbs, load_bodies

STIFF = ['lacquer', 'steel', 'gilt', 'mail']
PANELS = ('front', 'lFront', 'rFront', 'lSide', 'rSide', 'lBack', 'rBack')
OWN = ('head*', 'neck*')


def riding(mesh, bones):
    return mesh.keep(mesh.W[:, [b for b in bones if 0 <= b < mesh.W.shape[1]]].sum(1)[mesh.f].min(1) > .99)


def layers(P, kit, b, borders=False):
    whole = Mesh.join(list(P.values()))
    get = lambda parts, zones=None: outside(whole.of(*([parts] if isinstance(parts, str) else parts)), zones, borders)
    named = {h.name: h.index for h in kit.own}
    skin = b.region('skin', ['skin'])
    skin = skin.keep(~hidden(b, skin, samurai_set.covers())[skin.f].any(1))
    head = b.head_mesh()
    mask = get('helmet.mask')
    m = {'head': head.keep(head.v[head.f][:, :, 1].min(1) > 1.49 * kit.k), 'neck': skin.keep((skin.W[:, B['neck']] > .3)[skin.f].all(1)), 'bowl': get('helmet.bowl', ['lacquer']), 'mask': riding(mask, [B['head']]), 'throat': riding(mask, [named.get('helmet.throat', -1)]),
         'nape': get('helmet.nape', ['lacquer', 'cloth']), 'do': get('cuirass', ['lacquer']), 'obi': get('sash', ['sash'])}
    m['obi'] = m['obi'].keep(m['obi'].v[m['obi'].f][:, :, 1].min(1) > 1.0 * kit.k)
    over = [('head', 'bowl'), ('neck', 'throat'), ('neck', 'nape'), ('do', 'obi')]
    solid = [('nape', 'do'), ('throat', 'do'), ('mask', 'do')]
    for n in PANELS:
        m[n] = get('skirt.' + n, ['lacquer', 'cloth'])
    over += [('front', 'lFront'), ('front', 'rFront'), ('lSide', 'lFront'), ('rSide', 'rFront'), ('lSide', 'lBack'), ('rSide', 'rBack')]
    over += [(n, 'obi') for n in PANELS]
    cloth, pants = get('sleeves', ['sleeve', 'mail']), get('trousers')
    for t in 'lr':
        n = lambda x: '%s %s' % (t, x)
        u, f, th, sh = (B[t + x] for x in ('UpperArm', 'Forearm', 'Thigh', 'Shin'))
        A = get(t + 'Arm', STIFF)
        elbow = [q for k, q in named.items() if k.startswith(t + 'UpperArm-')]
        knee = [q for k, q in named.items() if k.startswith(t + 'Thigh-')]
        own = lambda mesh, bones, least: mesh.keep((mesh.W[:, [i for i in bones if i < mesh.W.shape[1]]].sum(1) > least)[mesh.f].all(1))
        m[n('sode')], m[n('splints')], m[n('wrist')], m[n('hand')] = get(t + 'Shoulder', ['lacquer']), riding(A, [u]), riding(A, [f]), get(t + 'Hand')
        m[n('kote')], m[n('hakama')] = own(cloth, [u, f] + elbow, .6), own(pants, [th, sh] + knee, .3)
        m[n('haidate')], m[n('suneate')], m[n('tabi')] = get(t + 'ThighGuard', ['lacquer']), get(t + 'Leg', ['lacquer', 'sleeve']), get(t + 'Boot', ['boot'])
        over += [(n('kote'), n('sode')), (n('kote'), n('splints')), (n('kote'), n('wrist')), (n('splints'), n('sode')), (n('hakama'), n('haidate')), (n('hakama'), n('suneate')), (n('tabi'), n('suneate')), ('do', n('sode')), (n('sode'), 'nape')]
        mine = ('front', t + 'Front', t + 'Side', t + 'Back')
        over += [(n(x), p) for x in ('hakama', 'haidate') for p in mine]
        solid += [(n(x), 'do') for x in ('sode', 'kote', 'splints', 'wrist', 'hand')] + [(n(x), 'bowl') for x in ('sode', 'wrist', 'splints')] + [(n('sode'), 'mask')]
        solid += [(n(x), p) for x in ('hand', 'wrist') for p in mine] + [(n('hand'), n('haidate')), (n('wrist'), 'obi')]
    solid += [('l haidate', 'r haidate'), ('l suneate', 'r suneate'), ('l tabi', 'r tabi')]
    pairs = [(a, c, 'over') for a, c in over] + [(a, c, 'solid') for a, c in solid]
    return m, [p for p in pairs if len(m[p[0]].v) and len(m[p[1]].v)]


def place(body, mats, p):
    """A place in a pose, told as where it is on the bind body: by the nearest skin."""
    skin = body.meshes['skin']
    i = int(np.argmin(np.linalg.norm(lbs(skin.v, np.pad(skin.W, ((0, 0), (0, len(mats) - skin.W.shape[1]))), mats) - p, axis=1)))
    return '%s y%.2f x%.2f z%.2f' % (BONES[int(np.argmax(skin.W[i]))], skin.v[i, 1], skin.v[i, 0], skin.v[i, 2])


def run(body, poses=None, drives=DRIVES, P=None, kit=None, show=True, wearer=None, level='near', least=.0010, only=None, most=10):
    """Every pose at rest and pushed four ways. `wearer`: another man in the same kit, stretched to him as the game stretches it."""
    if P is None:
        P, kit = samurai_set.build(body, level)
    who = wearer or body
    full = girths(kit, wearer) if wearer else None
    m, pairs = layers(P, kit, who)
    m.update({n + '*': q for n, q in layers(P, kit, who, True)[0].items()})
    pairs = [(a + '*', c, how) for a, c, how in pairs]
    if only:
        pairs = [p for p in pairs if any(o in p[0] or o in p[1] for o in only)]
    at = lambda pose, d=(0, 0, 0): matrices(kit, pose, d, wearer, full)
    under = covered(m, pairs, at('stand'), (OWN, who.mats('stand')))
    table = {}
    for pose in poses or body.poses:
        best = {}
        for name, d in drives.items():
            for k, v in measure(m, pairs, at(pose, d), under, (OWN, who.mats(pose))).items():
                if v[0] > best.get(k, (0,))[0]:
                    best[k] = v + (name,)
        table[pose] = best
        if show:
            rows = sorted(best.items(), key=lambda x: -x[1][0])[:most]
            print('%-10s' % pose, ' | '.join('%s>%s %.0f (%d, %s)' % (a[:-1], c, v[0] * 1000, v[2], v[3] + ' ' + place(who, who.mats(pose), v[1])) for (a, c), v in rows if v[0] > least), flush=True)
    return table


if __name__ == '__main__':
    bodies = load_bodies(sys.argv[1])[1]
    which, _, level = (sys.argv[2] if len(sys.argv) > 2 else 'standard').partition('.')
    run(bodies['standard'], sys.argv[3:] or None, wearer=None if which == 'standard' else bodies[which], level=level or 'near')
