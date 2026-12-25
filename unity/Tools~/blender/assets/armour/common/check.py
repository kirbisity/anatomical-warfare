"""The clipping test: the kit on the game's body in every pose, its hung parts at rest and at their stops, each pair of layers measured.

`over`: the outer layer must keep covering the inner. Counted: how far a point of the inner that lies under it when he stands comes out beyond the
outer's outside, where the outer has surface over it (not past its edge). `solid`: two pieces that should not meet; counted: how deep one's points lie inside the other.

What cannot be judged is said, never dropped (2026-12-25: a thigh stood a hand's length out of a skirt and the test, which looked no farther than 5 cm, called it 9 mm). Every program that measures prints at its
end, for each `over` pair, how many of the inner's watched points lay in some pose farther from the outer than REACH ("beyond"), and how many nearest to its rim ("past its edge": a thigh out of a skirt's hem is
there, and so is one that came out at its side: look at a picture)."""
import atexit
import numpy as np
from core import B, BONES, lbs, nearest_on
from hang import solve

DRIVES = {'rest': (0, 0, 0), 'fore': (.45, 0, 0), 'aft': (-.45, 0, 0), 'side': (0, 0, .45), 'other side': (0, 0, -.45)}


def girths(kit, wearer, most=1.20):
    """How much fuller each of the wearer's parts is than the body the kit was made on, as the game takes it: 0.85 to 1.20 (`most`: a kit that is let out less, KitWearer.Fit)."""
    from shapes import Limb, TrunkShell
    out = np.ones(len(BONES))
    around = np.linspace(0, 2 * np.pi, 16, endpoint=False)
    a, b = (TrunkShell(x, .80 * x.H / 1.742, breast=1.2 * x.H / 1.742) for x in (kit.body, wearer))
    for bone, y in (('pelvis', .95), ('spine', 1.1), ('chest', 1.25)):
        s = a.s_of_y(y * kit.k) if y < 1.2 else a.split + .15
        out[B[bone]] = np.mean(b.radius(np.full(16, s), around)) / np.mean(a.radius(np.full(16, s), around))
    for t in 'lr':
        for bone in ('UpperArm', 'Forearm', 'Thigh', 'Shin'):
            x, y = kit.of(t + bone), Limb(wearer, t + bone, [t + 'Clavicle'] if bone == 'UpperArm' else [])
            h = np.linspace(.3, .8, 6)[:, None]
            out[B[t + bone]] = np.mean(y.radius(h * y.length, around[None])) / np.mean(x.radius(h * x.length, around[None]))
        out[B[t + 'Clavicle']] = out[B['chest']]
    out[B['neck']] = out[B['chest']]
    return np.clip(out, .85, most)


def rig_of(kit, pose, wearer=None, full=None):
    """The rig's matrices the kit is drawn with: on another man, stretched along each bone to his length and across it to his girth."""
    if wearer is None or wearer is kit.body:
        return kit.body.mats(pose)
    L, M = kit.body.lengths, wearer.lengths
    ratio = {'Thigh': 'thigh', 'Shin': 'shank', 'UpperArm': 'upperArm', 'Forearm': 'forearmToFist'}
    out = []
    for i, n in enumerate(BONES):
        key = ratio.get(n[1:], 'trunk' if n in ('pelvis', 'spine', 'chest') else None)
        S = np.eye(4)
        S[1, 1] = M[key] / L[key] if key else 1.0
        S[0, 0], S[2, 2] = full[i], side(n, full, kit.body, wearer) if key == 'trunk' else full[i]
        out.append((wearer.bind if pose == 'bind' else wearer.poses[pose])[i] @ S @ kit.body.inv[i])
    return np.array(out)


def side(bone, full, was, own):
    """How wide the kit is at a trunk bone, side to side, as the game has it (KitBone.cs Side): by his own girth, but no wider than his resting arms leave it."""
    at = lambda b: abs(b.bind[B['lUpperArm']][2, 3] - b.bind[B['rUpperArm']][2, 3]) / 2
    room = lambda b, thick: at(b) + b.lengths['upperArm'] * .139 - .06 * thick
    hips = lambda b, thick: abs(b.bind[B['lThigh']][2, 3] - b.bind[B['rThigh']][2, 3]) / 2 + .085 * thick
    g = full[B[bone]]
    if bone == 'chest':
        return g * min(1, at(own) / at(was))
    s = min(g, room(own, full[B['lUpperArm']]) / room(was, 1))
    return max(.84 * g, s) if bone != 'pelvis' else max(min(g, hips(own, max(1, full[B['lThigh']])) / hips(was, 1)), s)


def matrices(kit, pose, drive=(0, 0, 0), wearer=None, full=None):
    """The rig's bones and the hung parts' in a pose. The drive is in the man's own directions."""
    rig = rig_of(kit, pose, wearer, full)
    f = rig[B['pelvis']][:3, 0] * [1, 0, 1]
    f = f / max(1e-6, np.linalg.norm(f))
    way = f * drive[0] + np.array([0, drive[1], 0]) + np.cross(f, [0, 1, 0]) * drive[2]
    return solve(kit, rig, way, full)


def posed(mesh, mats):
    W = mesh.W if mesh.W.shape[1] == len(mats) else np.pad(mesh.W, ((0, 0), (0, len(mats) - mesh.W.shape[1])))
    return mesh.copy(lbs(mesh.v, W, mats))


def hidden(body, mesh, covers):
    """The points of the man's own skin and clothes that a kit's covers leave undrawn, as the game has it (KitCovers.cs)."""
    out = np.zeros(len(mesh.v), bool)
    ends = {'pelvis': 'spine', 'spine': 'chest', 'chest': 'neck', 'neck': None, 'head': None}
    L = body.lengths
    for c in covers:
        i = B[c['bone']]
        f = body.bind[i]
        n = c['bone'][1:]
        if c['bone'] in ends:
            long = np.linalg.norm(body.bind[B[ends[c['bone']]]][:3, 3] - f[:3, 3]) if ends[c['bone']] else L['neckToHead'] * .55 if c['bone'] == 'neck' else L['headRadius']
        else:
            long = {'UpperArm': L['upperArm'], 'Forearm': L['forearmToFist'], 'Thigh': L['thigh'], 'Shin': L['shank'], 'Clavicle': L['shoulderSpan'] / 2, 'Foot': .2}[n]
        q = mesh.v - f[:3, 3]
        t = q @ f[:3, 1] / long
        left = f[:3, 2] if f[2, 2] >= 0 else -f[:3, 2]
        at = np.degrees(np.arctan2(q @ left, q @ f[:3, 0]))
        whole = c['arcTo'] - c['arcFrom'] >= 360
        out |= (mesh.W[:, i] >= .05) & (t >= c['from']) & (t <= c['to']) & (whole | ((at - c['arcFrom']) % 360 <= c['arcTo'] - c['arcFrom']))
    return out


def outside(mesh, zones=None, borders=False):
    """Only the broad outer faces: what a layer covers with (no studs, cords, walls or linings). `borders`: with its rolled edges, which may poke."""
    ok = (mesh.side == 0) | (borders & (mesh.side == 2))
    if zones:
        ok &= np.isin(mesh.zone.astype(str), zones)
    return mesh.keep(ok)


def rims(f):
    """For each triangle, which of its corners lie opposite an edge that nothing else shares; and which points are on such an edge."""
    e = np.sort(np.stack([f[:, [1, 2]], f[:, [2, 0]], f[:, [0, 1]]], 1).reshape(-1, 2), 1)
    _, inv, count = np.unique(e, axis=0, return_inverse=True, return_counts=True)
    free = (count[inv.ravel()] == 1).reshape(-1, 3)
    pts = np.zeros(f.max() + 1, bool)
    pts[e[free.ravel()].ravel()] = True
    return free, pts


REACH = .15                     # how far a point may stand from a piece and still be judged against it (m)
NOT_JUDGED = {}                  # {(inner, outer): {'watched', 'beyond', 'farthest', 'edge'}: the most of any pose}


def note(pair, watched, beyond, farthest, edge):
    e = NOT_JUDGED.setdefault(pair, {'watched': 0, 'beyond': 0, 'farthest': 0.0, 'edge': 0})
    for k, v in (('watched', watched), ('beyond', beyond), ('farthest', farthest), ('edge', edge)):
        e[k] = max(e[k], v)


@atexit.register
def not_judged():
    """Printed at the end of whatever measured."""
    rows = sorted(((k, e) for k, e in NOT_JUDGED.items() if e['beyond'] or e['edge']), key=lambda x: (-x[1]['beyond'], -x[1]['edge']))
    if NOT_JUDGED:
        print('NOT JUDGED (the most in any one pose, of the points watched; look at a picture of these): ' + ('nothing' if not rows else ''))
        for (a, b), e in rows:
            print('  %s > %s: %d beyond %.0f cm%s, %d past its edge, of %d' % (a, b, e['beyond'], REACH * 100, ' (the farthest %.0f cm)' % (e['farthest'] * 100) if e['beyond'] else '', e['edge'], e['watched']), flush=True)


def heights(points, outer, info=None, reach=REACH, why=None):
    """Each point's height over the outer mesh's surface next to it (nan where the nearest place is on its edge, or too far). `why`: a dict that is told which was which, and how far each is."""
    free, pts = info or rims(outer.f)
    t, q, bary = nearest_on(outer.v, outer.f, points, 10)
    _, fn = outer.normals()
    vn = outer.normals()[0]
    n = (vn[outer.f[t]] * bary[..., None]).sum(1)
    n /= np.maximum(1e-9, np.linalg.norm(n, axis=1, keepdims=True))
    d = points - q
    h = np.einsum('ij,ij->i', d, n)
    low = bary < 1e-3
    edge = (low & free[t]).any(1) | ((bary > .999) & pts[outer.f[t]]).any(1)
    away = np.linalg.norm(d, axis=1)
    far = away > reach
    if why is not None:
        why.update(far=far, edge=edge & ~far, away=away)
    return np.where(edge | far, np.nan, h)


def worst(h, points, sign=1):
    v = np.where(np.isnan(h), -1, h * sign)
    i = int(np.argmax(v)) if len(v) else 0
    return (float(v[i]), points[i], int((v > .001).sum())) if len(v) and v[i] > 0 else (0.0, None, 0)


def covered(meshes, pairs, mats, his=None):
    """For each `over` pair, the inner's points that lie under the outer as he stands."""
    now = {n: posed(m, his[1] if his and n in his[0] else mats) for n, m in meshes.items()}
    out = {}
    for a, b, how in pairs:
        if how == 'over':
            h = heights(now[a].v, now[b])
            out[a, b] = ~np.isnan(h) & (h < .001)
    return out


def measure(meshes, pairs, mats, under, his=None, within=None):
    """`meshes`: {name: bind mesh}; `pairs`: [(inner, outer, how)]; `his`: the meshes that are the
    wearer's own, with his own matrices; `within`: {(inner, outer): f(points, mats) -> which of them the outer is meant to cover there}. Returns {(inner, outer): (depth, where, count)} for one pose."""
    now = {}
    out = {}
    for a, b, how in pairs:
        for n in (a, b):
            if n not in now:
                now[n] = posed(meshes[n], his[1] if his and n in his[0] else mats)
        p = now[a].v[under[a, b]] if how == 'over' else now[a].v
        if within and (a, b) in within:
            p = p[within[a, b](p, mats)]
        if how == 'solid':                      # (what is nowhere near cannot be inside)
            lo, hi = now[b].v.min(0) - .03, now[b].v.max(0) + .03
            p = p[((p > lo) & (p < hi)).all(1)]
        if not len(p):
            out[a, b] = (0.0, None, 0)
            continue
        why = {}
        out[a, b] = worst(heights(p, now[b], why=why), p, 1 if how == 'over' else -1)
        if how == 'over':
            note((a, b), len(p), int(why['far'].sum()), float(why['away'].max()), int(why['edge'].sum()))
    return out
