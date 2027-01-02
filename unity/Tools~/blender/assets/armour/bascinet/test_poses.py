"""The late 14th-century knight through the clipping test. python test_poses.py <bodies.json> [standard|slim|heavy][.crowd] [pose ...]: the worst depth, in
mm, a pose; both looks at once (the jupon's layers and the bare harness's are measured side by side). `python test_poses.py ... --only a,b` : those layers."""
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'common'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import arms
import bascinet_set
import legs
from check import DRIVES, covered, girths, matrices, measure, outside, posed
from core import B, BONES, Mesh, apply, lbs, load_bodies, ray_out, unit

METAL = ['steel', 'gilt']


def riding(mesh, bones):
    """The faces of a mesh that ride these bones."""
    return mesh.keep(mesh.W[:, [b for b in bones if b < mesh.W.shape[1]]].sum(1)[mesh.f].min(1) > .99)


def bend_side(kit, R, mix):
    """Of points over a joint, those on the side of the bend its plates cover, or out past them sideways: not those in its open side."""
    i = next((h.index for h in kit.own if h.name == mix), None)

    def f(p, mats):
        q = apply(np.linalg.inv(mats[i]), p) - R.at
        return (q @ R.face > .010 * kit.k) | (np.abs(q @ R.across - R.middle) > R.half)
    return f


def seen(m, kit):
    """Of points about the neck, those an eye could reach: not those the helmet or another fold of the aventail still covers, looked at square and from above."""
    whole = Mesh.join([m['aventail'], m['bowl']])
    c = np.array([-.01, 1.38, 0]) * kit.k

    def f(p, mats):
        q = posed(whole, mats)
        d = unit(p - apply(mats[B['chest']], c))
        up = mats[B['chest']][:3, 1]
        out = np.zeros(len(p), bool)
        for tilt in (0, .5, 1.0):
            way = unit(d + up * tilt)
            hit = ray_out(q.v, q.f, p + way * .002, way)
            out |= np.isnan(hit)
        return out
    return f


def layers(P, kit, b, borders=False):
    whole = Mesh.join(list(P.values()))
    get = lambda parts, zones=None: outside(whole.of(*([parts] if isinstance(parts, str) else parts)), zones, borders)
    skull = b.head_mesh()
    m = {'head': skull.keep(skull.v[skull.f][:, :, 1].min(1) > 1.505 * kit.k), 'bowl': get(('helmet.bowl', 'helmet.visor'), METAL), 'aventail': get('helmet.aventail'), 'breast': get('breast', METAL), 'collar': get('collar', ['mail']),
         'shirt': get('mail'), 'skirt': get('mail.skirt'), 'jupon': get('surcoat', ['cloth']), 'jskirt': get('surcoat.skirt', ['cloth']), 'belt': get('belt', ['sash']), 'dagger': get('dagger'), 'arms': get('sleeves')}
    named = {h.name: h.index for h in kit.own}
    m['trunk'] = Mesh.join([m['breast'], m['shirt']])
    over = [('head', 'bowl'), ('collar', 'aventail'), ('breast', 'aventail'), ('shirt', 'aventail'), ('jupon', 'aventail'), ('breast', 'jupon'), ('shirt', 'jupon'), ('skirt', 'jskirt'), ('jskirt', 'belt'), ('collar', 'bowl')]
    solid = [('bowl', 'breast'), ('bowl', 'jupon'), ('dagger', 'jskirt'), ('dagger', 'skirt')]
    for side, t in ((1, 'l'), (-1, 'r')):
        u, f, th, sh = (B[t + n] for n in ('UpperArm', 'Forearm', 'Thigh', 'Shin'))
        A, L, S = get(t + 'Arm', METAL), get(t + 'Leg', METAL), get(t + 'Shoulder', METAL)
        n = lambda x: '%s %s' % (t, x)
        mixes = [named[k] for k in named if k.startswith('chest-' + t)]
        cap = min(mixes) if mixes else u
        elbow = [i for k, i in named.items() if k.startswith(t + 'UpperArm-')]
        m[n('cap')], m[n('lames')] = riding(S, [cap]), riding(S, [i for i in mixes + [u] if i != cap])
        m[n('cannon')], m[n('vambrace')], m[n('couter')] = riding(A, [u]), riding(A, [f]), riding(A, elbow)
        m[n('gauntlet')], m[n('sabaton')] = get(t + 'Hand', METAL), get(t + 'Boot', METAL)
        m[n('cuisse')], m[n('greave')], m[n('poleyn')] = riding(L, [th]), riding(L, [sh]), riding(L, [i for k, i in named.items() if k.startswith(t + 'Thigh-')])
        m[n('hose')] = get(t + 'Leg', ['cloth_dark'])
        half = lambda x: x.keep((x.v[x.f].mean(1)[:, 2] * side > 0))
        own = half(m['arms'])
        m[n('sleeve')] = own.keep(own.W[:, [i for i in [u, f] + elbow if i < own.W.shape[1]]].sum(1)[own.f].min(1) > .6)
        m[n('jsleeve')] = half(get('surcoat.sleeves'))
        over += [(n(a), n(c)) for a, c in (('sleeve', 'cannon'), ('sleeve', 'vambrace'), ('sleeve', 'couter'), ('sleeve', 'lames'), ('lames', 'cap'), ('cannon', 'lames'), ('cannon', 'cap'), ('cannon', 'couter'), ('vambrace', 'couter'), ('vambrace', 'gauntlet'), ('cap', 'jsleeve'),
                 ('lames', 'jsleeve'), ('cannon', 'jsleeve'), ('hose', 'cuisse'), ('hose', 'greave'), ('cuisse', 'poleyn'), ('greave', 'poleyn'), ('sabaton', 'greave'))]
        over += [(n(x), c) for x in ('cuisse', 'hose') for c in ('skirt', 'jskirt')] + [(n('jsleeve'), 'aventail'), (n('cap'), 'aventail')]
        solid += [(n(x), c) for x in ('cap', 'lames', 'cannon', 'couter', 'vambrace', 'gauntlet') for c in ('breast', 'jupon', 'bowl') if c != 'jupon' or x not in ('cap', 'lames', 'cannon')]      # (the jupon's sleeve is sewn on over those) + [(n(x), c) for x in ('couter', 'vambrace', 'gauntlet') for c in ('skirt', 'jskirt', 'belt', 'dagger')]
        solid += [('aventail', n('cannon')), ('aventail', n('vambrace')), (n('gauntlet'), n('cuisse')), ('dagger', n('cuisse'))]
    solid += [('l ' + x, 'r ' + x) for x in ('cuisse', 'poleyn', 'greave', 'sabaton')]
    pairs = [(a, c, 'over') for a, c in over] + [(a, c, 'solid') for a, c in solid]
    return m, [p for p in pairs if len(m[p[0]].v) and len(m[p[1]].v)]


def place(body, mats, p):
    """A place in a pose, told as where it is on the bind body: by the nearest skin."""
    skin = body.meshes['skin']
    i = int(np.argmin(np.linalg.norm(lbs(skin.v, np.pad(skin.W, ((0, 0), (0, len(mats) - skin.W.shape[1]))), mats) - p, axis=1)))
    return '%s y%.2f x%.2f z%.2f' % (BONES[int(np.argmax(skin.W[i]))], skin.v[i, 1], skin.v[i, 0], skin.v[i, 2])


OWN = ('head*',)
GIRTH = 1.10                      # the most the game lets this kit out for a stout man


def run(body, poses=None, drives=DRIVES, P=None, kit=None, show=True, wearer=None, level='near', least=.0010, only=None, most=12):
    """Every pose at rest and pushed four ways. `wearer`: another man in the same kit, stretched to him as the game stretches it."""
    if P is None:
        P, kit = bascinet_set.build(body, level)
    who = wearer or body
    full = np.minimum(girths(kit, wearer), GIRTH) if wearer else None
    m, pairs = layers(P, kit, who)
    # (what pokes is taken with its rolled edges, what covers without)
    m.update({n + '*': q for n, q in layers(P, kit, who, True)[0].items()})
    pairs = [(a + '*', c, how) for a, c, how in pairs]
    if only:
        pairs = [p for p in pairs if any(o in p[0][:-1].split() or o in p[1].split() for o in only)]
    at = lambda pose, d=(0, 0, 0): matrices(kit, pose, d, wearer, full)
    within = {}
    for side, t in ((1, 'l'), (-1, 'r')):
        for joint, mix, outer, inner in ((arms.elbow(kit, side, t), t + 'UpperArm-' + t + 'Forearm.50', 'couter', ('sleeve', 'cannon', 'vambrace')), (legs.round_of(kit, side, t), t + 'Thigh-' + t + 'Shin.50', 'poleyn', ('cuisse', 'greave'))):
            within.update({(t + ' ' + i + '*', t + ' ' + outer): bend_side(kit, joint, mix) for i in inner})
    for inner in ('collar', 'shirt', 'breast', 'jupon', 'l jsleeve', 'r jsleeve', 'l cap', 'r cap'):
        within[inner + '*', 'aventail'] = seen(m, kit)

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
            rows = sorted(best.items(), key=lambda x: -x[1][0])[:most]
            print('%-10s' % pose, ' | '.join('%s>%s %.1f (%d, %s)' % (a[:-1], c, v[0] * 1000, v[2], v[3] + ' ' + place(who, who.mats(pose), v[1])) for (a, c), v in rows if v[0] > least), flush=True)
    return table


if __name__ == '__main__':
    bodies = load_bodies(sys.argv[1])[1]
    args = sys.argv[2:]
    only = None
    if '--only' in args:
        i = args.index('--only')
        only = args[i + 1].split(',')
        args = args[:i] + args[i + 2:]
    which, _, level = (args[0] if args else 'standard').partition('.')
    run(bodies['standard'], args[1:] or None, wearer=None if which == 'standard' else bodies[which], level=level or 'near', only=only)
