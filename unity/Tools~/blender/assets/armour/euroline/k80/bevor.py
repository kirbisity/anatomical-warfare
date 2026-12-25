"""The bevor over chin and mouth, standing in the harness's collar, and the mail standard round the neck under it. It goes with the neck: its foot is
a ball about the neck's joint, so it turns in the collar's round hole and never through it."""
import numpy as np
from core import B, Mesh, apply, keyed, smooth, weights
from plates import Plate
from shapes import face_out, sheet

FOOT, TOP = -.050, .146           # its lower edge, down inside the collar (whose hole is .0935 across), and its upper before the mouth: up the neck from its joint
ROUND = np.radians(102)
FRONT = [(-.055, .0693), (-.030, .0833), (0, .0885), (.022, .0868), (.045, .0880), (.070, .0965), (.100, .1085), (.125, .1130), (.156, .1135)]
SIDE = [(-.055, .0693), (-.030, .0833), (0, .0885), (.022, .0850), (.045, .0815), (.070, .0850), (.100, .0945), (.125, .0985), (.156, .0990)]


def local(y, az):
    f, s = keyed(FRONT, y, True), keyed(SIDE, y, True)
    r = ((np.abs(np.cos(az)) / f) ** 2 + (np.abs(np.sin(az)) / s) ** 2) ** -.5
    return np.stack([r * np.cos(az), y, r * np.sin(az)], -1)


def build(kit):
    M, k = kit.body.bind[B['neck']], kit.k
    axis, way = M[:3, 3], M[:3, 1]
    out = lambda p: (p - axis) - ((p - axis) @ way)[..., None] * way

    def f(u, v):
        a = np.abs(u)
        top = TOP - .010 * a ** 1.5 - .036 * smooth(.62, .97, a)
        return apply(M, local(FOOT + (top - FOOT) * v, u * ROUND).reshape(-1, 3) * k).reshape(np.shape(u) + (3,))
    half = np.array(kit.pick([0, .09, .18, .32, .47, .62, .76, .89, 1.0], [0, .4, 1], [0, 1]))
    u = np.concatenate([-half[:0:-1], half])
    # sharp down the middle over the chin
    ridge = lambda u, v: .0075 * np.clip(1 - np.abs(u) / .14, 0, 1) ** 1.2 * smooth(.42, .62, v)
    P = Plate(kit, f, u[None], np.linspace(0, 1, kit.pick(10, 4, 2))[:, None], out, B['neck'], relief=ridge if not kit.far else (lambda u, v: .010 + 0 * u), rims={'foot': ('roll', .0028), 'top': ('roll', .0010), 'left': ('roll', .0022), 'right': ('roll', .0022)})
    if kit.near:                      # the row of heads round its root (photographs 13 and 14)
        P.rivets([(3.6, c) for c in np.linspace(1.5, P.cols - 2.5, 11)], .0036)
    parts = [m.named('bevor') for m in P.parts]
    if not kit.far:
        n = kit.pick(16, 6, 0)
        az = np.arange(n) * 2 * np.pi / n
        rows = np.linspace(-.045, .100, kit.pick(6, 2, 0))
        q = np.array([np.stack([np.cos(az) * (.074 + .003 * np.cos(az)), np.full(n, y), np.sin(az) * .068], 1) for y in rows]) * k
        m = sheet(apply(M, q.reshape(-1, 3)), len(rows), n, weights(len(rows) * n, {'neck': 1}, kit.bones), 'mail', wrap=True)
        parts.append(face_out(m, out(m.v)).named('sleeves'))
    return Mesh.join(parts)
