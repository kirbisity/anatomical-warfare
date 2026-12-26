"""The 1480 harness (knight1480.py) through the clipping test. python test_knight1480.py <bodies.json> [standard|slim|heavy][.crowd] [pose ...]: the worst depth, in mm, a pose."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import family  # noqa: F401 (its folders)
import numpy as np
import knight1480
from k80 import arms, legs
from kit import Kit
from check import DRIVES, covered, girths, hidden, matrices, measure, outside
from core import B, BONES, Mesh, apply, lbs, load_bodies

METAL = ['steel', 'gilt']
COVERS = [dict(zip(('bone', 'from', 'to', 'arcFrom', 'arcTo', 'hide'), c)) for cs in knight1480.COVERS.values() for c in cs]


def harness(body, level):
    kit = Kit(body, level, hull=.9, boxy=0.0)
    return {m.__name__: m.build(kit) for m in knight1480.ORDER}, kit


def riding(mesh, bones):
    """The faces of a mesh that ride these bones."""
    return mesh.keep(mesh.W[:, [b for b in bones if b < mesh.W.shape[1]]].sum(1)[mesh.f].min(1) > .99)


def bend_side(kit, joint, mix):
    """Of points over a joint, those on the side of the bend its plates cover, or out past them sideways: not those in the open side, between the wings."""
    R = joint
    i = next((h.index for h in kit.own if h.name == mix), None)

    def f(p, mats):
        q = apply(np.linalg.inv(mats[i]), p) - R.at
        return (q @ R.face > .010 * kit.k) | (np.abs(q @ R.across - R.middle) > R.half)
    return f


def layers(P, kit, b, borders=False):
    whole = Mesh.join(list(P.values()))
    get = lambda parts, zones=None: outside(whole.of(*([parts] if isinstance(parts, str) else parts)), zones, borders)
    skull = b.head_mesh()
    m = {'head': skull.keep(skull.v[skull.f][:, :, 1].min(1) > 1.505 * kit.k), 'bowl': get(('helmet.bowl', 'helmet.visor'), METAL), 'tail': get('helmet.nape', METAL), 'bevor': get('bevor', METAL), 'collar': get('collar', METAL), 'breast': get('breast', METAL),
         'back': get('back', METAL), 'fauld': get('fauld', METAL), 'sleeves': get('sleeves', ['sleeve', 'mail']), 'mail': get('mail')}
    hose = b.region('dressed', ['kit'])
    skin = b.region('skin', ['skin'])
    # (his whole legs: the dump's hose are open where the lofted armour he wears there covers them)
    hose = Mesh.join([hose, skin.keep(skin.W[:, [B[x] for x in ('pelvis', 'lThigh', 'rThigh', 'lShin', 'rShin')]].sum(1)[skin.f].min(1) > .5)])
    hose = hose.keep(~hidden(b, hose, COVERS)[hose.f].any(1))
    named = {h.name: h.index for h in kit.own}
    m['trunk'] = Mesh.join([m['breast'], m['back']])
    over = [('head', 'bowl'), ('head', 'bevor'), ('bevor', 'bowl')]
    solid = [('tail', 'collar'), ('tail', 'back'), ('collar', 'bevor'), ('breast', 'bevor')]
    arms = []
    for t in 'lr':
        u, f, th, sh, ft = (B[t + n] for n in ('UpperArm', 'Forearm', 'Thigh', 'Shin', 'Foot'))
        A, L, H = get(t + 'Arm', METAL), get(t + 'Leg', METAL), get(t + 'Hand', METAL)
        S = get(t + 'Shoulder', METAL)
        n = lambda x: '%s %s' % (t, x)
        m[n('main')] = riding(S, [named.get(t + 'Shoulder.main.1', named.get(t + 'Shoulder.main', -1)), named.get('chest-%sUpperArm.50' % t, -1)])
        m[n('lames')] = riding(S, [named[k] for k in named if k.startswith(t + 'Shoulder.lame')] + [u])
        m[n('leaf')] = riding(S, [B['chest']])
        m[n('rerebrace')], m[n('vambrace')] = riding(A, [u]), riding(A, [f])
        gus = [i for k, i in named.items() if k.startswith(t + 'UpperArm-') and k[-3:] in ('.24', '.76')]
        m[n('couter')] = riding(A, [i for k, i in named.items() if k.startswith(t + 'UpperArm-') and i not in gus])
        m[n('gusset')] = riding(A, gus)
        m[n('gauntlet')] = H
        m[n('cuisse')], m[n('greave')] = riding(L, [th]), riding(L, [sh])
        m[n('poleyn')] = riding(L, [i for k, i in named.items() if k.startswith(t + 'Thigh-')])
        m[n('sabaton')], m[n('tasset')] = get(t + 'Boot', METAL), get(t + 'Tasset', METAL)
        m[n('hose')] = hose.keep((hose.W[:, th] > .9)[hose.f].all(1) & (hose.v[hose.f][:, :, 1].min(1) > .54 * kit.k))
        own = lambda x: x.keep((x.W[:, [i for i in (u, f, *[q for k, q in named.items() if k.startswith(t + 'UpperArm-')]) if i < x.W.shape[1]]].sum(1) > .6)[x.f].all(1))
        m[n('sleeve')] = own(m['sleeves'])
        over += [(n('leaf'), n('main')), (n('gusset'), n('rerebrace')), (n('gusset'), n('vambrace')), (n('sleeve'), n('gusset')), (n('gusset'), n('couter'))]
        over += [(n('sleeve'), n('rerebrace')), (n('sleeve'), n('vambrace')), (n('sleeve'), n('couter')), (n('sleeve'), n('lames')), (n('sleeve'), n('main')), (n('lames'), n('main')), (n('rerebrace'), n('lames')), (n('rerebrace'), n('couter')), (n('vambrace'), n('couter')),
                 (n('vambrace'), n('gauntlet')), (n('hose'), n('cuisse')), (n('cuisse'), n('poleyn')), (n('greave'), n('poleyn')), (n('sabaton'), n('greave')), (n('cuisse'), 'fauld'), (n('cuisse'), n('tasset')), (n('cuisse'), 'mail'), (n('hose'), 'mail'), (n('hose'), 'fauld'), (n('hose'), n('tasset'))]
        solid += [(n(x), 'trunk') for x in ('sleeve', 'main', 'lames', 'rerebrace', 'couter', 'vambrace', 'gauntlet')] + [(n(x), 'fauld') for x in ('couter', 'vambrace', 'gauntlet')]
        solid += [('tail', n('leaf'))]
        solid += [(n('leaf'), 'trunk'), (n('leaf'), 'bevor'), (n('leaf'), n('rerebrace')), (n('leaf'), n('lames')), (n('leaf'), 'bowl')]
        solid += [(n('main'), 'collar'), (n('lames'), 'collar'), (n('main'), 'bevor'), (n('main'), 'bowl'), (n('lames'), 'bowl'), ('tail', n('main')), (n('gauntlet'), n('tasset')), (n('vambrace'), n('tasset')), (n('gauntlet'), n('cuisse')), (n('couter'), n('tasset')), (n('rerebrace'), 'bowl'), (n('vambrace'), 'bowl')]
    for x in ('cuisse', 'poleyn', 'greave', 'sabaton'):
        solid += [('l ' + x, 'r ' + x)]
    solid += [('l tasset', 'r tasset')]
    pairs = [(a, c, 'over') for a, c in over] + [(a, c, 'solid') for a, c in solid]
    return m, [p for p in pairs if len(m[p[0]].v) and len(m[p[1]].v)]


def place(body, mats, p):
    """A place in a pose, told as where it is on the bind body: by the nearest skin."""
    skin = body.meshes['skin']
    i = int(np.argmin(np.linalg.norm(lbs(skin.v, np.pad(skin.W, ((0, 0), (0, len(mats) - skin.W.shape[1]))), mats) - p, axis=1)))
    return '%s y%.2f x%.2f z%.2f' % (BONES[int(np.argmax(skin.W[i]))], skin.v[i, 1], skin.v[i, 0], skin.v[i, 2])


OWN = ('head*', 'l hose*', 'r hose*')


def run(body, poses=None, drives=DRIVES, P=None, kit=None, show=True, wearer=None, level='near', least=.0015, only=None, most=1.20):
    """Every pose at rest and pushed four ways. `wearer`: another man in the same kit, stretched to him as the game stretches it."""
    if P is None:
        P, kit = harness(body, level)
    who = wearer or body
    full = girths(kit, wearer, most) if wearer else None
    m, pairs = layers(P, kit, who)
    # (what pokes is taken with its rolled edges, what covers without)
    m.update({n + '*': q for n, q in layers(P, kit, who, True)[0].items()})
    pairs = [(a + '*', c, how) for a, c, how in pairs]
    if only:
        pairs = [p for p in pairs if any(o in p[0] or o in p[1] for o in only)]
    at = lambda pose, d=(0, 0, 0): matrices(kit, pose, d, wearer, full)
    within = {}
    for side, t in ((1, 'l'), (-1, 'r')):
        for joint, mix, outer, inner in ((arms.elbow(kit, side, t), t + 'UpperArm-' + t + 'Forearm.50', 'couter', ('sleeve', 'rerebrace', 'vambrace')), (legs.round_of(kit, side, t), t + 'Thigh-' + t + 'Shin.50', 'poleyn', ('cuisse', 'greave'))):
            within.update({(t + ' ' + i + '*', t + ' ' + outer): bend_side(kit, joint, mix) for i in inner})
    under = covered(m, pairs, at('stand'), (OWN, who.mats('stand')))
    table = {}
    for pose in poses or body.poses:
        best = {}
        for name, d in drives.items():
            for k, v in measure(m, pairs, at(pose, d), under, (OWN, who.mats(pose)), within).items():
                if v[0] > best.get(k, (0,))[0]:
                    best[k] = v + (name,)
        table[pose] = best
        if show:
            rows = sorted(best.items(), key=lambda x: -x[1][0])[:9]
            print('%-10s' % pose, ' | '.join('%s>%s %.0f (%d, %s)' % (a[:-1], c, v[0] * 1000, v[2], v[3] + ' ' + place(who, who.mats(pose), v[1])) for (a, c), v in rows if v[0] > least), flush=True)
    return table


if __name__ == '__main__':
    bodies = load_bodies(sys.argv[1])[1]
    most = float(os.environ.get('MOST', 1.20))
    which, _, level = (sys.argv[2] if len(sys.argv) > 2 else 'standard').partition('.')
    run(bodies['standard'], sys.argv[3:] or None, wearer=None if which == 'standard' else bodies[which], level=level or 'near', most=most)
