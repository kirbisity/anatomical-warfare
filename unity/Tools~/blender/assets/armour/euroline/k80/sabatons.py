"""The sabatons: a cap at the ankle, narrow lames across the instep, and a short drawn-out toe, over a leather sole."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, unit, weights
from shapes import face_out, sheet, studs

TOE = .280                        # the point, before the ankle: nine centimetres past the toes, half the length of the long ones of photograph 15 (those were for the saddle and for show)


def build(kit):
    return Mesh.join([Mesh.join(foot(kit, side, t)).named(t + 'Boot') for side, t in ((1, 'l'), (-1, 'r'))])


def section(kit, y):
    """Half breadth, crown's height over the sole, the sole's lift, and the bend towards the other foot, at places along the foot."""
    half = keyed([(-.074, .004), (-.071, .014), (-.062, .024), (-.040, .032), (0, .036), (.06, .041), (.105, .046), (.145, .0415), (.175, .0310), (.200, .0190), (.222, .0110), (.250, .0062), (TOE, .0030)], y, True)
    top = keyed([(-.074, .046), (-.062, .070), (-.035, .084), (.010, .088), (.035, .083), (.06, .073), (.105, .056), (.145, .046), (.175, .038), (.200, .030), (.222, .0225), (.250, .0165), (TOE, .010)], y, True)
    lift = .004 * smooth(.10, .16, y) + .006 * np.sin(np.pi * np.clip((y - .15) / (TOE - .15), 0, 1))
    return half * kit.k, top * kit.k, lift * kit.k


def foot(kit, side, t):
    k = kit.k
    frame = kit.body.bind[B[t + 'Foot']]
    sole = -kit.body.lengths['ankle']
    cols = np.array(kit.pick([-1, -.80, -.56, -.33, -.14, 0, .14, .33, .56, .80, 1], [-1, -.75, -.35, 0, .35, .75, 1], [-1, 0, 1]), float)

    def arc(y, over):
        """Points across the foot from one edge of the sole over the ridge of the instep to the other."""
        h, top, lift = section(kit, y)
        a = np.abs(cols)
        w = np.where(a > .8, 1, np.sin(np.clip(a / .8, 0, 1) * np.pi / 2) ** .85)
        up = np.where(a > .8, (1 - a) / .2 * .30, .30 + .70 * np.cos(np.clip(a / .8, 0, 1) * np.pi / 2) ** .9)
        ridge = .10 * np.clip(1 - a / .14, 0, 1)
        x = sole + lift + .004 * k + (top - lift) * (up + ridge * (y > -.02)) + over * k
        z = np.sign(cols) * (h * w + over * k)
        return np.stack([x, np.full(len(cols), y * k), z], 1)
    parts = []
    whole = lambda n, w: weights(n, w, kit.bones)

    def plate(ys, overs, bone, zone='steel'):
        G = np.array([arc(y, o) for y, o in zip(ys, overs)])
        way = np.stack([G[..., 0] - (sole + .02 * k), 0 * G[..., 1], G[..., 2]], -1)
        n = G.shape[0] * G.shape[1]
        W = np.zeros((n, kit.bones))
        W[:, bone] = 1
        m = face_out(sheet(apply(frame, G.reshape(-1, 3)), len(ys), len(cols), W, zone), way.reshape(-1, 3) @ frame[:3, :3].T)
        parts.append(m)
        return G, way
    F = B[t + 'Foot']
    if not kit.near:
        ys = kit.pick(None, [-.074, -.03, .035, .115, .19, TOE], [-.074, .03, .12, TOE])
        plate(ys, np.full(len(ys), .004), F)
        return parts
    # the heel's cup, the cap over the ankle's front, the lames each under the one behind it, and the toe
    plate([-.074, -.071, -.062, -.040, .012], np.full(5, .0020), F)
    edges = [.008, .030, .049, .067, .084, .101, .118]
    for i, (a, b) in enumerate(zip(edges[:-1], edges[1:])):
        o = .0062 - .0002 * i
        G, way = plate([a - .003, a + .010, b + .0015, b + .0030], [o - .0022, o - .0008, o + .0006, o - .0016], F)
        q = apply(frame, G[1, [2, 8]] * .4 + G[2, [2, 8]] * .6)
        n = unit(way[2, [2, 8]] @ frame[:3, :3].T)
        parts.append(studs(q, n, .0046, whole(2, {F: 1}), 'gilt', 6))
    plate([.115, .124, .145, .165, .182, .200, .220, .250, TOE - .003, TOE], np.array([.0036, .0048, .0044, .0040, .0034, .0026, .0020, .0016, .0014, -.0010]), F)
    # the sole
    y = np.linspace(-.070, .195, 12)
    h, _, lift = section(kit, y)
    p = np.concatenate([np.stack([sole + lift + .001, y * k, h + .002], 1), np.stack([sole + lift + .001, y * k, -h - .002], 1)])
    low = p - [.004, 0, 0]
    g = np.stack([p[:12], low[:12], low[12:], p[12:]])
    m = face_out(sheet(apply(frame, g.reshape(-1, 3)), 4, 12, whole(48, {F: 1}), 'leather'), np.repeat(np.array([[0, 0, 1], [-1, 0, .3], [-1, 0, -.3], [0, 0, -1.0]]) @ frame[:3, :3].T, 12, 0))
    parts.append(m)
    # what closes the ankle under the greave: a cuff of steel over the instep, inside the greave's arch
    a = np.radians(np.linspace(-100, 100, 9))
    M = kit.body.bind[B[t + 'Foot']]
    G = []
    for q in np.radians([68, 50, 32, 14]):               # sectors about the ankle's cross line
        r = np.array([.062, .064, .070, .078])[len(G)] * k
        G.append(np.stack([np.sin(q) * r * np.cos(a * .9) ** 1.0 + 0 * a, np.cos(q) * r * np.clip(np.cos(a * .9), 0, 1), np.sin(a * .9) * .041 * k], 1))
    G = np.array(G)
    m = sheet(apply(M, G.reshape(-1, 3)), 4, 9, whole(36, {F: 1}), 'steel')
    parts.append(face_out(m, G.reshape(-1, 3) @ M[:3, :3].T))
    return parts
