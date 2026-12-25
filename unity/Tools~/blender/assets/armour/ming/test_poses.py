"""The Ming set through the clipping test. python test_poses.py <bodies.json> [body] [pose ...]: a table of the worst depth, in mm, a pose."""
import sys
import numpy as np
import ming_set
from kit import Kit
from check import DRIVES, covered, girths, matrices, measure, outside
from core import B, BONES, Mesh, apply, lbs, load_bodies


def thigh_covered(kit, legs):
    """The trousers' points the set's covers leave undrawn: the top of each thigh, before and outside (export.py COVERS)."""
    out = np.zeros(len(legs.v), bool)
    for t, side in (('l', 1), ('r', -1)):
        L = kit.of(t + 'Thigh')
        q = apply(np.linalg.inv(L.frame), legs.v)
        c = L.centre(np.clip(q[:, 1], 0, L.length))
        az = np.degrees(np.arctan2(-side * (q[:, 2] - c[:, 1]), q[:, 0] - c[:, 0]))
        out |= (legs.W[:, [B[t + 'Thigh'], B['pelvis']]].sum(1) > .5) & (side * legs.v[:, 2] > 0) & (q[:, 1] > -.15 * L.length) & (q[:, 1] < .42 * L.length) & (az > -15) & (az < 85)
    return out


def layers(P, kit, b=None):
    """The set taken apart into the layers that are tested, their outer faces only; and the pairs."""
    b = b or kit.body
    skin = b.region('skin', ['skin'])
    w = skin.W[:, [B['neck'], B['head']]].sum(1)
    legs = b.region('dressed', ['kit'])
    legs = legs.keep(legs.v[legs.f][:, :, 1].min(1) > .33 * kit.k)      # (they end inside the boots)
    legs = legs.keep(~thigh_covered(kit if b is kit.body else Kit(b), legs)[legs.f].any(1))
    all_ = Mesh.join(list(P.values()))
    get = lambda parts, zones=None: outside(all_.of(*([parts] if isinstance(parts, str) else parts)), zones)
    m = {'neck': skin.keep(w[skin.f].min(1) > .3), 'head': b.head_mesh(), 'trousers': legs, 'sleeves': get('sleeves', ['sleeve']), 'coat': get('coat', ['cloth']), 'gorget': get('gorget', ['steel']),
         'belt': get('belt', ['leather']), 'boots': get(('lBoot', 'rBoot'), ['boot']), 'cups': get(('lShoulder', 'rShoulder'), ['steel']), 'lames': get(('lArm', 'rArm', 'lHand', 'rHand'), ['steel']),
         'bowl': get('helmet.bowl', ['steel']), 'lCheek': get('helmet.lCheek', ['cloth']), 'rCheek': get('helmet.rCheek', ['cloth']), 'nape': get('helmet.nape', ['cloth'])}
    hem, lined = get('coat.hem', ['cloth']), get('skirt.lining')
    for n in ('lFront', 'rFront', 'lBack', 'rBack'):
        q = [h.index for h in kit.chains[n]]
        own_ = lambda mesh: mesh.keep(mesh.W[:, q].sum(1)[mesh.f].max(1) > .02)
        m[n] = Mesh.join([get('skirt.' + n, ['cloth']), own_(hem)])
        m[n + ' lining'] = own_(lined)
    for t in 'lr':
        own = lambda mesh: mesh.keep(mesh.W[:, [B[t + 'Thigh'], B[t + 'Shin'], B[t + 'Foot']]].sum(1)[mesh.f].min(1) > .5)
        m[t + ' leg'], m[t + ' boot'] = own(legs), own(m['boots'])
    over = [('sleeves', 'cups'), ('sleeves', 'lames'), ('coat', 'belt'), ('head', 'bowl'), ('head', 'nape'), ('neck', 'nape'), ('neck', 'coat'), ('head', 'lCheek'), ('head', 'rCheek'), ('l leg', 'l boot'), ('r leg', 'r boot')]
    solid = [('gorget', 'coat'), ('cups', 'coat'), ('cups', 'gorget'), ('nape', 'coat'), ('nape', 'cups'), ('lCheek', 'gorget'), ('rCheek', 'gorget'), ('lCheek', 'coat'), ('rCheek', 'coat'), ('lames', 'coat'), ('cups', 'head')]
    for n in ('lFront', 'rFront', 'lBack', 'rBack'):
        over += [(n[0] + ' leg', n), (n[0] + ' boot', n), (n, 'belt'), (n + ' lining', n)]
        solid += [('lames', n)]
    over += [('lBack', 'lFront'), ('rBack', 'rFront')]
    return m, [(a, b, 'over') for a, b in over] + [(a, b, 'solid') for a, b in solid]


def place(body, mats, p):
    """A place in a pose, told as where it is on the bind body: by the nearest skin."""
    skin = body.meshes['skin']
    i = int(np.argmin(np.linalg.norm(lbs(skin.v, np.pad(skin.W, ((0, 0), (0, len(mats) - skin.W.shape[1]))), mats) - p, axis=1)))
    return '%s y%.2f x%.2f z%.2f' % (BONES[int(np.argmax(skin.W[i]))], skin.v[i, 1], skin.v[i, 0], skin.v[i, 2])


OWN = ('neck', 'head', 'trousers', 'l leg', 'r leg')


def run(body, poses=None, drives=DRIVES, P=None, kit=None, show=True, wearer=None, level='near'):
    """Every pose at rest and at the four stops. `wearer`: another man in the same kit, stretched to him as the game stretches it."""
    if P is None:
        P, kit = ming_set.build(body, level)
    who = wearer or body
    full = girths(kit, wearer) if wearer else None
    m, pairs = layers(P, kit, who)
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
            rows = sorted(best.items(), key=lambda x: -x[1][0])[:7]
            print('%-9s' % pose, ' | '.join('%s>%s %.0f (%d, %s)' % (a, c, v[0] * 1000, v[2], v[3] + ' ' + place(who, who.mats(pose), v[1])) for (a, c), v in rows if v[0] > .0015), flush=True)
    return table


if __name__ == '__main__':
    bodies = load_bodies(sys.argv[1])[1]
    which, _, level = (sys.argv[2] if len(sys.argv) > 2 else 'standard').partition('.')
    run(bodies['standard'], sys.argv[3:] or None, wearer=None if which == 'standard' else bodies[which], level=level or 'near')
