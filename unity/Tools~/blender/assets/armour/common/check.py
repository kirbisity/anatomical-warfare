"""The clipping test: the kit on the game's body in every pose, its hung parts at rest and at their stops, each pair of layers measured.

`over`: the outer layer must keep covering the inner. Counted: how far a point of the inner that lies under it when he stands comes out beyond the
outer's outside, where the outer has surface over it (not past its edge). `solid`: two pieces that should not meet; counted: how deep one's points lie inside the other.

What cannot be judged is said, never dropped (2026-12-25: a thigh stood a hand's length out of a skirt and the test, which looked no farther than 5 cm, called it 9 mm). Every program that measures prints at its
end, for each `over` pair, how many of the inner's watched points lay in some pose farther from the outer than REACH ("beyond"), and how many nearest to its rim ("past its edge": a thigh out of a skirt's hem is
there, and so is one that came out at its side: look at a picture).

And what only lies beside a raised edge (a shoulder one sees in beneath a lifted cape) is told from what stands through the cloth: through it, the inner surface must cross the outer one somewhere. Where a patch of
standing-out points has sound points round it and nothing of it crosses, it is not in the figures but in the printed list, as "beside". A piece that is out as a whole crosses nothing either, so it stays an alarm."""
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


def cords(mesh, thin=.006):
    """Its faces that are a cord, a strap, a rolled edge or a boss: pieces closed in themselves and thin (volume over surface under `thin`, m). The maker marks them (side 2), but a written kit
    file knows only outer and inner, and there a cord's back looks inward like the outside of nothing: a thigh 8 cm under a tasset was nearest to it and read as 81 mm through."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    # (points of one place are one: a file splits them at every hard edge)
    p, f = np.unique(np.round(mesh.v, 5), axis=0, return_inverse=True)
    f = f.ravel()[mesh.f]
    e = np.sort(np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1)
    _, part = connected_components(coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), shape=(len(p), len(p))), directed=False)
    whose = part[f[:, 0]]
    n = part.max() + 1
    real = e[:, 0] != e[:, 1]
    one, at, count = np.unique(e[real], axis=0, return_inverse=True, return_counts=True)
    open_ = np.bincount(part[one[:, 0]], weights=count != 2, minlength=n)
    edges = np.bincount(part[one[:, 0]], minlength=n)
    a, b, c = (p[f[:, i]] for i in range(3))
    mid = np.stack([np.bincount(whose, weights=a[:, i], minlength=n) for i in range(3)], 1) / np.maximum(np.bincount(whose, minlength=n), 1)[:, None]
    a, b, c = (x - mid[whose] for x in (a, b, c))
    x = np.cross(b - a, c - a)
    area = np.bincount(whose, weights=np.linalg.norm(x, axis=1) / 2, minlength=n)
    volume = np.abs(np.bincount(whose, weights=np.einsum('ij,ij->i', a, np.cross(b, c)) / 6, minlength=n))
    return ((open_ <= .02 * edges) & (volume < thin * area))[whose]


def outside(mesh, zones=None, borders=False):
    """Only the broad outer faces: what a layer covers with (no studs, cords, walls or linings). `borders`: with its rolled edges, which may poke."""
    if (mesh.side != 2).all() and (mesh.side == 0).any():          # (read from a file, or it has no borders)
        out = np.nonzero(mesh.side == 0)[0]
        side = mesh.side.copy()
        side[out[cords(mesh.keep(mesh.side == 0))]] = 2
        mesh = mesh.copy()
        mesh.side = side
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
AT_REST = {}                     # {(inner, outer): (points, m)}: what stands out of an `over` pair's outer as he stands, and so is watched in no pose
NOT_JUDGED = {}                  # {(inner, outer): {'watched', 'beyond', 'farthest', 'edge'}: the most of any pose}


def note(pair, watched, beyond, farthest, edge, beside=0, high=0.0):
    e = NOT_JUDGED.setdefault(pair, {'watched': 0, 'beyond': 0, 'farthest': 0.0, 'edge': 0, 'beside': 0, 'high': 0.0})
    for k, v in (('watched', watched), ('beyond', beyond), ('farthest', farthest), ('edge', edge), ('beside', beside), ('high', high)):
        e[k] = max(e[k], v)


@atexit.register
def not_judged():
    """Printed at the end of whatever measured."""
    rows = sorted(((k, e) for k, e in NOT_JUDGED.items() if e['beyond'] or e['edge'] or e['beside']), key=lambda x: (-x[1]['beyond'], -x[1]['edge']))
    if AT_REST:
        print('OUT AT REST (stands over 2 mm out of what should cover it as he stands, so it is watched in no pose): ' + ', '.join('%s > %s %d points up to %.0f mm' % (a, b, n, h * 1000) for (a, b), (n, h) in sorted(AT_REST.items(), key=lambda x: -x[1][1])), flush=True)
    if NOT_JUDGED:
        print('NOT JUDGED (the most in any one pose, of the points watched; look at a picture of these): ' + ('nothing' if not rows else ''))
        for (a, b), e in rows:
            print('  %s > %s: %d beyond %.0f cm%s, %d past its edge%s, of %d' % (a, b, e['beyond'], REACH * 100, ' (the farthest %.0f cm)' % (e['farthest'] * 100) if e['beyond'] else '', e['edge'],
                                                                              ', %d beside it, up to %.0f mm, nothing crossing' % (e['beside'], e['high'] * 1000) if e['beside'] else '', e['watched']), flush=True)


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


def crossing(a, b, outer, chunk=64):
    """Which of the lines from points `a` to `b` pass through a face of the outer mesh."""
    lo, hi = np.minimum(a, b).min(0) - .002, np.maximum(a, b).max(0) + .002
    t = outer.v[outer.f]
    t = t[((t.max(1) > lo) & (t.min(1) < hi)).all(1)]
    out = np.zeros(len(a), bool)
    if not len(t):
        return out
    e1, e2 = t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]
    for i in range(0, len(a), chunk):
        o, d = a[i:i + chunk, None], (b - a)[i:i + chunk, None]
        q = np.cross(d, e2[None])
        det = np.einsum('ijk,jk->ij', q, e1)
        det = np.where(np.abs(det) < 1e-14, np.nan, det)
        s = o - t[None, :, 0]
        u = np.einsum('ijk,ijk->ij', s, q) / det
        w = np.cross(s, np.broadcast_to(e1[None], s.shape))
        v = np.einsum('ijk,ijk->ij', np.broadcast_to(d, w.shape), w) / det
        k = np.einsum('ijk,jk->ij', w, e2) / det
        out[i:i + chunk] = ((u >= 0) & (v >= 0) & (u + v <= 1) & (k >= 0) & (k <= 1)).any(1)
    return out


def beside(inner, at, h, outer, far=False):
    """Of the inner's points `at` that stand out (h), those in a patch that crosses the outer nowhere and has sound points of its own surface round it."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    out = np.zeros(len(at), bool)
    bad = np.zeros(len(inner.v), bool)
    bad[at[np.where(np.isnan(h), -1, h) > .001]] = True
    if not bad.any():
        return out
    # (points of one place are one, or every plate would fall apart at its hard edges)
    _, same = np.unique(np.round(inner.v, 5), axis=0, return_inverse=True)
    same = same.ravel()
    f = inner.f
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]])
    B_ = np.zeros(same.max() + 1, bool)
    B_[same[bad]] = True
    g = same[e]
    both = B_[g].all(1)
    n, part = connected_components(coo_matrix((np.ones(both.sum()), (g[both, 0], g[both, 1])), shape=(len(B_), len(B_))), directed=False)
    touch = B_[g].any(1)
    whose = np.where(B_[g[touch, 0]], part[g[touch, 0]], part[g[touch, 1]])
    through, sound = np.zeros(n, bool), np.zeros(n, bool)
    through[whose[crossing(inner.v[e[touch, 0]], inner.v[e[touch, 1]], outer)]] = True
    # (sound: judged, and under it; a point that was not judged vouches for nothing)
    fine = np.zeros(len(B_), bool)
    fine[same[at[np.where(np.isnan(h), 1, h) <= .001]]] = True
    fine |= far              # (`far`: of two pieces that should not meet, what is nowhere near is sound too)
    sound[whose[(fine & ~B_)[g[touch]].any(1)]] = True
    ok = sound & ~through
    return bad[at] & ok[part[same[at]]]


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
            high = ~np.isnan(h) & (h > .002) & (h < .05)          # (what already stands out as he stands is watched in no pose)
            if high.any():
                AT_REST[a, b] = max(AT_REST.get((a, b), (0, 0.0)), (int(high.sum()), float(h[high].max())))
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
        at = np.nonzero(under[a, b])[0] if how == 'over' else np.arange(len(now[a].v))
        p = now[a].v[at]
        if within and (a, b) in within:
            at = at[within[a, b](p, mats)]
            p = now[a].v[at]
        if how == 'solid':                      # (what is nowhere near cannot be inside)
            lo, hi = now[b].v.min(0) - REACH, now[b].v.max(0) + REACH
            near = ((p > lo) & (p < hi)).all(1)
            at, p = at[near], p[near]
        if not len(p):
            out[a, b] = (0.0, None, 0)
            continue
        why = {}
        h = heights(p, now[b], why=why)
        if how == 'over':
            lie = beside(now[a], at, h, now[b])
            note((a, b), len(p), int(why['far'].sum()), float(why['away'].max()), int(why['edge'].sum()), int(lie.sum()), float(h[lie].max()) if lie.any() else 0.0)
            h = np.where(lie, np.nan, h)
        else:
            # (behind an open plate's back is not in it, unless it goes through: an arm's plates before the chest lay "14 cm deep" in the plate round the neck)
            lie = beside(now[a], at, -h, now[b], True)
            if lie.any():
                note((a, b), len(p), 0, 0.0, 0, int(lie.sum()), float((-h[lie]).max()))
            h = np.where(lie, np.nan, h)
        out[a, b] = worst(h, p, 1 if how == 'over' else -1)
    return out
