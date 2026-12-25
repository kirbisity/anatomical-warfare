"""The armoured skirt (裙甲) in four hung panels, before and behind each leg, and the coat's hem over their tops in four of its own; a pleated
lining sewn under them closes the split in front. Each panel is three stiff segments hinged under the belt: they are pushed off the thighs and
the shins, never through them, so the man may stride, kneel and ride."""
import numpy as np
from core import B, Mesh, apply, smooth, unit, weights
import hang
from hang import Capsule
from shapes import face_out, resample, sheet, studs, tube

TOP, HINGE = 1.018, .982          # its top edge under the belt, and its hinge (heights on the 1.742 m man)
KNEE, LOW, HEM = .670, .550, .372
PEPLUM = .815


def ring(kit, y, phi, out=0.0):
    """The skirt's outside at a height: the hips' own outline to the hinge, then falling nearly straight, wider to the sides at the foot."""
    y, phi = np.broadcast_arrays(np.asarray(y, float), np.asarray(phi, float))
    T, k = kit.trunk, kit.k
    hip = T.radius(T.s_of_y(np.maximum(y, .87 * k)), phi)
    wide = np.max([T.radius(T.s_of_y(np.full(phi.shape, h * k)), phi) for h in (.87, .90, .94)], 0)
    c, s = np.cos(phi), np.sin(phi)
    # the foot's oval: front, back, side
    # (squarer than an oval: a leg swung out to a corner has room there)
    foot = ((np.abs(c) / (np.where(c > 0, .172, .188) * k)) ** 2.5 + (np.abs(s) / (.231 * k)) ** 2.5) ** (-1 / 2.5)
    t = smooth(1.0 * k, .35 * k, y) ** .8
    r = np.maximum(hip, hip + (wide - hip) * smooth(1.0 * k, .88 * k, y))
    r = r * (1 - t) + np.maximum(foot, r) * t + (.019 + out) * (.35 + .65 * smooth(1.008 * k, .955 * k, y))
    # (full over the front of the hip, where a raised thigh comes up into it)
    r = r + .025 * k * np.exp(-((np.abs((phi + np.pi) % (2 * np.pi) - np.pi) - np.radians(62)) / np.radians(22)) ** 2) * smooth(1.02 * k, .93 * k, y) * (1 - smooth(.68 * k, .46 * k, y))
    # (closer over the side of the hip, where the resting arm hangs in its lames)
    r = r - SIDE_IN * k * np.exp(-((np.abs((phi + np.pi) % (2 * np.pi) - np.pi) - np.radians(97)) / np.radians(20)) ** 2) * smooth(1.0 * k, .93 * k, y) * (1 - smooth(.74 * k, .58 * k, y))
    return np.stack([T.x0 - .010 * k * t + r * c, y, r * s], -1), np.stack([c, 0 * c, s], -1)


def panels(kit):
    """(name, side, from, to, over): the angles round of each, and how far out it lies over its neighbour."""
    r = np.radians
    out = []
    back, front = (BACK_FROM, FRONT_TO)     # (near, a lining behind the slit closes it: side_strip)
    for side, tag in ((1, 'l'), (-1, 'r')):
        out.append((tag + 'Back', side, r(back), r(191 if side > 0 else 177), .003 if side > 0 else 0.0))
        out.append((tag + 'Front', side, r(7), r(front), lambda y: FRONT_OUT + LAP_STEP * smooth(.86, .50, np.asarray(y) / kit.k)))
    return out


def edge_at(kit, lo, y, runs):
    """The front panels' inner edge runs away from the middle towards the foot, as the photograph has it."""
    y = np.asarray(y, float)
    return lo + np.radians(25) * smooth(.86 * kit.k, .40 * kit.k, y) if runs else np.full(y.shape, lo)


def leg(kit, t):
    """One leg in its trousers and boot, as the capsules a panel is stopped by, a little off them: the thigh and the shin in two halves each,
    and the foot."""
    around = np.linspace(0, 2 * np.pi, 12, endpoint=False)
    out = []
    for bone, y0, y1, more in ((t + 'Thigh', .04, .21, 0), (t + 'Thigh', .21, .40, 0), (t + 'Shin', .02, .20, .010), (t + 'Shin', .20, .38, .010)):
        L = kit.of(bone)
        r = lambda y: float(np.percentile(L.radius(np.full(12, y), around), 75)) + .006 + more
        p = lambda y: L.world(np.array([y]), np.array([0.0]), np.array([0.0]))[0]
        out.append(Capsule(bone, p(y0 * kit.k), p(y1 * kit.k), r(y0 * kit.k), r(y1 * kit.k)))
    foot = kit.body.bind[B[t + 'Foot']]
    return out + [Capsule(t + 'Foot', apply(foot, [-.01, -.03, 0]), apply(foot, [-.03, .15, 0]), .062, .045)]


FACE = {'Front': np.radians(22), 'Back': np.radians(144)}       # which way round each panel looks: its hinge lies across that
FACE_FAR = {'Front': np.radians(36), 'Back': np.radians(141)}  # (a crowd man's front panel has no second hinge to turn aside on: it looks between)
HALF = {'Front': .24, 'Back': .21}
LAP_OUT, LAP_IN, LAP_STEP = .010, 0.0, .008   # at the sides: the front panel's edge stands off, the back one's is drawn in, and the front hangs farther out by its foot
LAP_FROM = 1.0
SIDE_IN = .011
FRONT_OUT = .012
BACK_FROM, FRONT_TO = 95, 98    # where the back panel begins and the front one ends, round from the front (degrees)
HANG = (.6, .3)
FALL = {'Front': (55, 40), 'Back': (8, 10)}
MORE = .040                      # the back panels' lower stops, this much fuller (m): they are cut round, and a stop knows them flat
MORE_CROWD = .10                 # (with two pieces to a panel, not three)
INNER = -.012                    # the hinge lies on the panel's inner face


def fuller(c, more=None):
    more = MORE if more is None else more
    return Capsule(c.bone, c.a, c.b, c.ra + more, c.rb + more)


def build(kit):
    k = kit.k
    parts = []
    legs = {t: leg(kit, t) for t in 'lr'}
    for name, side, lo, hi, over in panels(kit):
        front = 'Front' in name
        face = side * (FACE if kit.near else FACE_FAR)[name[1:]]
        out = np.array([np.cos(face), 0, np.sin(face)])
        hip, knee, calf, ankle, foot = legs[name[0]]
        _, _, calf2, ankle2, _ = legs['r' if side > 0 else 'l']
        if kit.far:
            chain = None
        else:
            J = ring(kit, np.array(kit.pick([HINGE, KNEE, LOW, HEM], [HINGE, .66, HEM], None)) * k, np.full(kit.pick(4, 3, 0), face), INNER)[0]
            if not front:              # (the seat is the panel's own shape: a slighter stop there)
                hip = Capsule(hip.bone, hip.a, hip.b, hip.ra * .84, hip.rb)
            stops = [[hip, knee], [hip, knee, calf], [knee, calf, ankle, foot]] if front else [[hip, knee], [knee, fuller(calf), fuller(calf2)], [fuller(calf), fuller(ankle), fuller(calf2), fuller(ankle2)]]
            if kit.crowd:
                stops = [[hip, knee], [knee, calf, ankle, foot] if front else [knee, fuller(calf, MORE_CROWD), fuller(ankle, MORE_CROWD), fuller(calf2, MORE_CROWD)]]
            down = unit(J[1] - J[0])
            axis = unit(np.cross(down, out))
            parent = 'pelvis'
            if front and kit.near:
                # A raised thigh lifts the panel (this first hinge, which nothing is weighted to), and one that opens to the side, as a rider's
                # does, turns it sideways in its own plane (the chain's own first hinge is that one).
                parent = hang.chain(kit, 'skirt.%s.lift' % name, 'pelvis', J[:2], axis=axis, limits=(7,), stops=stops[:1], halves=(HALF['Front'],), slide=.055, ground=True)[0]
                L = kit.of(name[0] + 'Thigh')
                p = lambda y: L.world(np.array([y * k]), np.array([0.0]), np.array([0.0]))[0]
                lead = Capsule(name[0] + 'Thigh', p(.40), p(.41), .06, .06)
                aside = np.array([0, 0, side])
                # (its joint out where the thigh, hanging a little aside, just does not touch it)
                side_ = np.array([J[0][0], J[0][1], side * (kit.body.lengths['hipSpan'] / 2 + .090 * k)])
                turn = hang.chain(kit, 'skirt.%s.turn' % name, parent, [side_, side_ + down * .5 * k], axis=unit(np.cross(down, aside)), limits=(0,), stops=[[lead]], halves=(.20,), hang=0.0, pushed=45)[0]
                low = hang.chain(kit, 'skirt.' + name, turn, J[1:], axis=axis, limits=FALL['Front'], stops=stops[1:], halves=(HALF['Front'],), ground=True, slide=(.02, 0.0), hang=HANG)
                chain = [turn] + low
            else:
                chain = hang.chain(kit, 'skirt.' + name, 'pelvis', J, axis=axis, limits=(7,) + FALL[name[1:]], stops=stops, halves=(HALF[name[1:]],), slide=(.055 if front else .03, 0.0), ground=True, hang=(1,) + HANG)
        n = 'skirt.' + name
        kit.chains[name] = chain
        parts += [Mesh.join(panel(kit, chain, side, lo, hi, over, front)).named(n), Mesh.join(hem(kit, chain, side, lo, hi, over, front)).named('coat.hem')]
        parts += [m.named('skirt.lining') for m in lining(kit, chain, side, lo, hi, front)]
    return Mesh.join(parts)


def weigh(kit, chain, p):
    base = weights(len(p), {'pelvis': 1}, kit.bones)
    down = HINGE * kit.k - p[:, 1]
    if chain is None:                  # far: a bell between the hips and the two thighs
        s = smooth(-.02, .25, down) * .85
        l = smooth(-.06, .06, p[:, 2])
        return weights(len(p), {'pelvis': 1 - s, 'lThigh': s * l, 'rThigh': s * (1 - l)}, kit.bones)
    return hang.share_out(chain, base, down, .027 * kit.k)


def sway_at(kit, y):
    return smooth(TOP * kit.k, HEM * kit.k, y)


def rows_of(kit, y0, y1, n):
    """The heights a sheet has points at: evenly down it, and both sides of each hinge line, the same in every layer, so none cuts another in a fold."""
    if not kit.near:
        return np.linspace(y0, y1, n)
    k = kit.k
    folds = np.array([h + d for h in (HINGE, KNEE, LOW) for d in (.028, .010, -.010, -.028)]) * k
    even = np.linspace(TOP, HEM, 10) * k
    even = even[np.abs(even[:, None] - folds).min(1) > .012 * k]
    y = np.concatenate([even, folds, [HEM * k]])
    y = y[(y < y0 - .008 * k) & (y > y1 + .008 * k)]
    return np.unique(np.round(np.concatenate([[y0, y1], y]), 5))[::-1]


def cloth(kit, chain, side, lo, hi, over, runs, y0, y1, rows, cols, wave=0.0):
    y = rows_of(kit, y0, y1, rows)
    rows = len(y)
    a0 = edge_at(kit, lo, y, runs)
    A = a0[:, None] + (hi - a0[:, None]) * np.linspace(0, 1, cols)
    Y = np.repeat(y[:, None], cols, 1)
    ripple = wave * smooth(y0, y1, Y) * np.sin(A * 12 + 1.3 * side) if kit.near else 0
    front = hi < np.radians(120)
    # (at the sides the front panel's edge stands off a little, and the back panel's under it is drawn in: they pass without touching)
    lap = LAP_OUT * smooth(np.radians(80), np.radians(99), A) if front else -LAP_IN * (1 - smooth(np.radians(92), np.radians(112), A))
    p, n = ring(kit, Y, side * A, (over(Y) if callable(over) else over) + ripple + lap * smooth(LAP_FROM * kit.k, .55 * kit.k, Y))
    p3, n3 = p.reshape(-1, 3), n.reshape(-1, 3)
    m = sheet(p3, rows, cols, weigh(kit, chain, p3), 'cloth', kit.pick(.0065, 0, 0), n3, inner_zone='cloth_dark', sway=sway_at(kit, p3[:, 1]))
    return (m if kit.near else face_out(m, n3)), p, n


def bound(kit, chain, p, n):
    """The dark binding round a panel's three free edges."""
    around = lambda g: np.concatenate([g[:, 0], g[-1, 1:], g[-2::-1, -1]])
    q, nn = resample(around(p), 30, False, (around(n),))
    nn = unit(nn)
    return tube(q - nn * .003, .0048, weigh(kit, chain, q), 'cloth_dark', 4, up=nn, sway=sway_at(kit, q[:, 1]))


def heads(kit, chain, side, lo, hi, over, runs, ys, r=.0054):
    P, N = [], []
    for i, y in enumerate(ys):
        a0, a1 = float(edge_at(kit, lo, y, runs)) + .10, hi - .09
        rad = np.linalg.norm(ring(kit, y, side * (a0 + a1) / 2)[0][[0, 2]])
        n = max(2, int((a1 - a0) * rad * 1.05 / (.043 if i % 2 else .037) / kit.k))
        p, nn = ring(kit, np.full(n, y), side * np.linspace(a0, a1, n), (over(np.full(n, y)) if callable(over) else over) + .0005)
        P.append(p)
        N.append(nn)
    P, N = np.concatenate(P), np.concatenate(N)
    return studs(P, N, r * kit.k, weigh(kit, chain, P), sway=sway_at(kit, P[:, 1]))


def panel(kit, chain, side, lo, hi, over, front):
    k = kit.k
    rows, cols = kit.pick((14, 9), (6, 4), (3, 3))
    m, p, n = cloth(kit, chain, side, lo, hi, over, front, TOP * k, HEM * k, rows, cols, .0022)
    if not kit.near:
        return [m]
    return [m, bound(kit, chain, p, n), heads(kit, chain, side, lo, hi, over, front, np.arange(.79, .42, -.039) * k)]


def hem(kit, chain, side, lo, hi, over, front):
    """The coat's hem below the belt: on the same hinge as the panel under it, so the two never cross."""
    k = kit.k
    rows, cols = kit.pick((7, 9), (3, 4), (2, 2))
    if front:
        lo = np.radians(-3 if side > 0 else 2)
    over = lambda y, o=over: (o(y) if callable(o) else o) + .003 + .008 * smooth(TOP * k, .90 * k, y)
    m, p, n = cloth(kit, chain, side, lo, hi, over, False, (TOP + .004) * k, PEPLUM * k, rows, cols, .0045)
    if not kit.near:
        return [m]
    return [m, bound(kit, chain, p, n), heads(kit, chain, side, lo, hi, over, False, np.array([.945, .905, .868, .838]) * k)]


def lining(kit, chain, side, lo, hi, front):
    """The pleated under-skirt, sewn to the panel: it closes the split in front and shows a hand's breadth under the hem."""
    if kit.far:
        return []
    k = kit.k
    y0, y1 = (.90 if front else .46) * k, (HEM - .052) * k
    rows, cols = kit.pick((7 if front else 3, 23), (3, 4), None)
    a0, a1 = (np.radians(-5) if front else lo + .03), hi - .04
    y = rows_of(kit, y0, y1, rows)
    rows = len(y)
    # (over the thigh only as far round as the split needs: farther, the raised panel's fold would fold it through)
    end = np.minimum(a1, np.radians(52) + (a1 - np.radians(52)) * smooth(.50 * k, .43 * k, y)) if front else np.full(rows, a1)
    A = a0 + (end[:, None] - a0) * np.linspace(0, 1, cols)
    Y = np.repeat(y[:, None], cols, 1)
    deep = -.014 - (.007 if side < 0 else 0)
    pleat = .0065 * smooth(y0, y1 + .2 * k, Y) * np.where(np.arange(cols) % 2, 1, -1) * (1 - np.exp(-((Y - KNEE * k) / (.03 * k)) ** 2) - np.exp(-((Y - LOW * k) / (.03 * k)) ** 2)) if kit.near else 0
    p, n = ring(kit, Y, side * A, deep + pleat)
    p, n = p.reshape(-1, 3), n.reshape(-1, 3)
    hem_ = [face_out(sheet(p, rows, cols, weigh(kit, chain, p), 'cloth_dark', sway=sway_at(kit, p[:, 1])), n)]
    return hem_ if front or not kit.near else hem_ + [side_strip(kit, chain, side, lo)]


def side_strip(kit, chain, side, lo):
    """Behind the slit at the side: a strip sewn inside the back panel's front edge, well in, so it stays inside the front one."""
    k = kit.k
    y = rows_of(kit, .965 * k, HEM * k, 9)
    Y, A = np.meshgrid(y, np.linspace(lo - np.radians(17), lo + np.radians(5), 4), indexing='ij')
    p, n = ring(kit, Y, side * A, -.018)
    p, n = p.reshape(-1, 3), n.reshape(-1, 3)
    return face_out(sheet(p, len(y), 4, weigh(kit, chain, p), 'cloth_dark', sway=sway_at(kit, p[:, 1])), n)
