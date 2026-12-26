"""The sode: six lames down the outside of the arm from the shoulder strap, bent round it, joined by five columns of cords.

How it moves. It swings forward with the arm about the shoulder's cross line, a little after it (`swing`), and on that all but its top lame hang by their own weight about the
shoulder's fore-and-aft line and are lifted by the arm (`lift`)."""
import numpy as np
import hang
from core import B, Mesh, keyed, ray_out, smooth, unit
from hang import Capsule
from laced import rows
from plates import border
from shapes import ball, tube
from shapes_of import trunk

r_ = np.radians
# its line from the shoulder's joint, outward and up, from the strap down (m)
# (12-25: its top lies on the shoulder, a finger over the sleeve; till then there was a hand's breadth of air under it, and no cord to the do)
LINE = [(-.040, .078), (.0, .068), (.036, .053), (.062, .026), (.078, -.010), (.088, -.050), (.0955, -.100), (.1010, -.148), (.1055, -.187)]
WIDE, MIDDLE, BOW = .118, -.012, .205      # its half breadth, its middle before the joint, the round it is bent to
LAG, SWING_MOST, LIFT_MOST = 20, 135, 118      # how far forward the arm comes before the sode swings with it (degrees), and how far it may be swung and lifted


def surface(kit, side, t):
    k = kit.k
    S = kit.body.bind[B[t + 'UpperArm']][:3, 3]
    q = np.array(LINE)
    long = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
    long /= long[-1]

    def f(u, v):
        u, v = np.asarray(u, float), np.asarray(v, float)
        o, y = keyed(np.stack([long, q[:, 0]], 1), v, True), keyed(np.stack([long, q[:, 1]], 1), v, True)
        x = u * WIDE * (.86 + .14 * smooth(0, .35, v))
        # (bent round the arm: its fore and hind edges in, more so below the shoulder)
        o = o - (BOW - np.sqrt(BOW ** 2 - x ** 2)) * (.55 + .45 * smooth(0, .3, v))
        y = y - (.16 * np.abs(x) + .6 * x ** 2) * smooth(.45, 0, v)
        return S + np.stack([MIDDLE + x, y, side * o], -1) * k
    out = lambda p: (p - (S + np.array([MIDDLE, -.07, side * -.05]) * k)) * np.array([.6, .55, 1])
    return f, out, S


def bones(kit, side, t):
    k = kit.k
    U = kit.body.bind[B[t + 'UpperArm']]
    S, down = U[:3, 3], U[:3, 1]
    # it follows a thin line down the arm's bone, once that has come `LAG` forward
    lead_r, far = .02, .20
    tilt = np.arcsin(lead_r / far) + r_(LAG)
    flat = unit(down * [1, 1, 0])
    rest = np.array([flat[0] * np.cos(tilt) - flat[1] * np.sin(tilt), flat[0] * np.sin(tilt) + flat[1] * np.cos(tilt), 0])
    p = S + down * far * k
    swing = hang.chain(kit, t + 'Shoulder.swing', 'chest', [S, S + rest * .3 * k], axis=[0, 0, 1], limits=(0,), stops=[[Capsule(t + 'UpperArm', p, p + down * .01 * k, lead_r * k, lead_r * k)]], halves=(.30,), pushed=SWING_MOST, hang=0.0)[0]
    f, out, _ = surface(kit, side, t)
    J, E = f(np.array([0.0]), np.array([1 / 6]))[0], f(np.array([0.0]), np.array([1.0]))[0]
    d = unit((E - J) * [0, 1, 1])
    c = lambda y: S + (down * y + np.array([-.016, 0, 0])) * k
    # (the arm in its sleeve, from below the board's own hinge: a fuller one, up to the joint, held the board off like a wing now that it lies lower)
    lift = hang.chain(kit, t + 'Shoulder.lift', swing, [J, E], axis=[-side, 0, 0], limits=(7,), stops=[[Capsule(t + 'UpperArm', c(.095), c(.235), .056 * k, .058 * k)]], halves=(WIDE,), pushed=LIFT_MOST, hang=.5)[0]
    return swing.index, lift.index


def build(kit):
    trunk(kit)
    return Mesh.join([Mesh.join(one(kit, side, t)).named(t + 'Shoulder') for side, t in ((1, 'l'), (-1, 'r'))])


def one(kit, side, t):
    f, out, S = surface(kit, side, t)
    if not kit.near:                  # (at a distance on half the arm's turn, the kote's own share at the shoulder)
        bone = B[t + 'UpperArm'] if kit.far else kit.mix('chest', t + 'UpperArm', .5)
        return rows(kit, f, out, 1, lambda i: bone, kit.pick(None, 4, 3), 'spaced', ends=(.10, 1))
    top, low = bones(kit, side, t)
    n = 6
    ride = lambda i: top if i == 0 else low
    ms = rows(kit, f, out, n, ride, 13, 'spaced', at=np.linspace(-.80, .80, 5), inner='sheet', lining=5, sway=lambda v: np.clip(v - .2, 0, 1), foot=lambda u: .035 * np.abs(u) ** 6, first=0, cord=1.12, lap=.13)
    # the doubled cords that hold it to the do's strap, knotted there: from the board's upper edge in over the shoulder
    k, skin = kit.k, kit.body.region('skin', ['skin'])
    for u in (-.42, .34):
        for d in (-1, 1):
            p = f(np.full(3, u + d * .05), np.array([.09, .03, -.005]))
            x, z = p[-1, 0] * .72, side * .116 * k
            y = 1.25 * k + ray_out(skin.v, skin.f, np.array([[x, 1.25 * k, z]]), np.array([[0, 1.0, 0]]))[0]
            strap_ = np.array([[x, y + .0195 * k, z], [x, y + .0100 * k, z - side * .013 * k]])
            nn = np.concatenate([unit(out(p)), [[0, 1.0, 0], [0, .6, -side * .8]]])
            W = np.zeros((5, kit.bones))
            W[:3, top] = 1
            W[3:, B['chest']] = 1
            ms.append(border(tube(np.concatenate([p + nn[:3] * np.array([.0035, .0045, .0050])[:, None], strap_]), .0030, W, 'cloth', 4, up=nn)))
        ms.append(border(ball(strap_[0] + [-.05 * WIDE * k, .001, 0], .0062, W[-1], 'cloth', 6, 4)))
    return ms
