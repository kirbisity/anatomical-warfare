"""The hands, closed as on a hilt: the kote's tekko, a lacquered plate over the back of the hand to the knuckles and a small one on the thumb, on dark cloth, the fingers in a dark deerskin glove.
A lead's own jointed hands are the game's (its tekko: src/handform.js), and these two parts are to be hidden then."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, unit, weights
from plates import Plate
from shapes import ball, outward_at, tube
from shapes_of import bare


def build(kit):
    return Mesh.join([Mesh.join(one(kit, side, t)).named(t + 'Hand') for side, t in ((1, 'l'), (-1, 'r'))])


def one(kit, side, t):
    k = kit.k
    M = kit.body.bind[B[t + 'Forearm']]
    bone = B[t + 'Forearm']
    c = np.array([-.018, .000])
    out = -1.0 if side > 0 else 1.0                         # the way out from the body along the bone's own z
    place = lambda x, y, o: apply(M, np.stack(np.broadcast_arrays(np.asarray(c[0] + x), np.asarray(y), np.asarray(c[1] + out * np.asarray(o))), -1).reshape(-1, 3) * k)
    w = np.zeros(kit.bones)
    w[bone] = 1
    one_ = lambda n: np.tile(w, (n, 1))
    # the hand's mass: wrist to bent fingers
    n, m = kit.pick((6, 4), (5, 3), (4, 2))
    q = ball((0, 0, 0), 1.0, w, 'leather', n, m)
    q.v = apply(M, np.stack([c[0] + q.v[:, 0] * .036, .306 + q.v[:, 1] * (.066 if kit.near else .080), c[1] + out * (.002 + q.v[:, 2] * .026)], 1) * k)
    parts = [outward_at(q, q.v.mean(0))]
    if kit.far:
        return parts
    line = np.array([(.232, .030), (.262, .029), (.285, .032), (.306, .0345), (.328, .036), (.345, .034), (.356, .026)])
    long = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))])
    long /= long[-1]

    def back(u, v, over=0.0):
        v = np.clip(v, .001, .999)
        y, o = np.interp(v, long, line[:, 0]), np.interp(v, long, line[:, 1])
        x = np.sin(u * 1.4) / np.sin(1.4) * keyed([(0, .030), (.3, .036), (.7, .043), (1, .036)], v, True)
        return place(x, y, o + over - (1 - np.cos(u * 1.4)) * .024).reshape(np.shape(u) + (3,))
    mid = place(0, .30, -.01)[0]
    out_ = lambda p: p - mid
    if not kit.near:
        P = Plate(kit, back, np.linspace(-1, 1, 3)[None], np.linspace(0, 1, 2)[:, None], out_, bone, 'lacquer', step=(.01, .02))
        return parts + P.parts
    knuckles = lambda u, v: .0035 * np.clip(np.cos(u * 4 * np.pi * .95 + np.pi), 0, 1) * np.exp(-((v - .80) / .09) ** 2)
    P = Plate(kit, back, np.linspace(-1, 1, 13)[None], np.linspace(0, 1, 7)[:, None], out_, bone, 'lacquer', step=(.01, .02), relief=knuckles, rims={'foot': ('roll', .0016), 'left': ('roll', .0014), 'right': ('roll', .0014)})
    for m_ in P.parts:
        m_.zone = np.where(m_.zone == 'steel', 'lacquer', m_.zone.astype(str)).astype(object)
    P.rivets([(3.2, c_) for c_ in (1.8, 4.5, 7.5, 10.2)] + [(5, 6)], .0022)
    parts += P.parts
    # the four fingers, closed, and the thumb over the first
    for i, x in enumerate((-.030, -.010, .010, .030)):
        s = 1 - .10 * abs(i - 1.6)
        p = place(np.full(5, x), np.array([.340, .366, .374, .360, .340]), np.array([.022, .016, -.004, -.021, -.026]) * s)
        parts.append(tube(p, np.array([.0096, .0100, .0098, .0094, .0084]) * k, one_(5), 'leather', 5, up=np.tile(M[:3, 0], (5, 1))))
    p = place(np.array([.034, .043, .041, .029]), np.array([.286, .306, .326, .344]), np.array([.006, -.006, -.020, -.030]))
    parts.append(tube(p, np.array([.0125, .0135, .0120, .0088]) * k, one_(4), 'leather', 6, up=np.tile(M[:3, 0], (4, 1))))
    q = np.array([p[0] * .6 + p[1] * .4, p[1], p[1] * .4 + p[2] * .6])
    parts.append(tube(q + M[:3, 0] * .002, np.array([.0145, .0162, .0140]) * k, one_(3), 'lacquer', 6, up=np.tile(M[:3, 0], (3, 1))))
    return parts
