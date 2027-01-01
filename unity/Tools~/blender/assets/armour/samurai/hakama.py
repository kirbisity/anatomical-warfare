"""The hakama: one full leg each, from inside the do's skirt to its gathers in the top of the shin guard, bloused over them below the knee. It bends at the knee through
a few shares of the turn, so the cloth goes round it without folding in on itself. Close under the thigh guard, full behind and below."""
import numpy as np
from around import turned
from core import B, Mesh, keyed, smooth, unit, weights
from shapes import face_out, sheet
from shapes_of import bare

# down the leg (m from the hip along the thigh, then on down the shin): how much it stands off the leg before, and behind
END = .098                        # down the shin: gathered inside the guard's top
FULL = [(-.12, .000, .000), (.0, .004, .004), (.12, .005, .009), (.20, .007, .016), (.28, .012, .044), (.34, .018, .054), (.40, .024, .055), (.427, .028, .051), (.455, .037, .052), (.480, .041, .050), (.500, .030, .036), (.516, .010, .012), (.529, .003, .004)]
KNEE = (0, .33, .67, 1)


def build(kit):
    return Mesh.join([leg(kit, side, t) for side, t in ((1, 'l'), (-1, 'r'))]).named('trousers')


def leg(kit, side, t, full=FULL, droop=0.0):
    """`full`: how far it stands off the leg, by the way down; `droop`: how far (m) its pouch hangs down over the band, to the outside and behind."""
    k = kit.k
    T, S = bare(kit, t + 'Thigh'), bare(kit, t + 'Shin')
    L = T.length
    cols = kit.pick(24, 8, 4)
    az = np.arange(cols) * 2 * np.pi / cols                 # 0 the front, 90 out, 180 behind
    end = L / k + END
    y = np.array(kit.pick(np.concatenate([[-.12, -.06, 0, .06, .13, .20, .27, .32, .36, .395, .427, .452, .474, .492, .508, .518], [end]]), [-.10, .02, .24, .40, .478, end], [-.10, .24, .427, end]))
    keys = np.array(full)
    front, back = keyed(keys[:, :2], y, True), keyed(keys[:, [0, 2]], y, True)
    g = []
    for i, h in enumerate(y):
        at = np.full(cols, h * k)
        if droop:
            at = at + droop * k * (.5 + .5 * np.cos(az - np.radians(128))) ** 1.4 * np.exp(-((h - .494) / .020) ** 2)
        c = np.cos(az)
        off = (front[i] + (back[i] - front[i]) * (.5 - .5 * c)) * k
        # loose folds, running down, drawn together at the foot
        if kit.near:
            deep = .0125 * smooth(.14, .44, h) * (1 - .55 * smooth(.495, .525, h)) * (1 - .55 * smooth(.45, .30, h) * np.clip(c, 0, 1))
            off = off + deep * k * (np.cos(az * 6 + side + h * 7) * .8 + np.cos(az * 9 + 1.3 - h * 5) * .5) * (.35 + .65 * (.5 - .5 * c) + .4 * smooth(.42, .47, h))
        # (close at the hip's side, where the arm hangs; not so full between the knees)
        off = off * (1 - .7 * np.clip(np.sin(az), 0, 1) * smooth(.30, .16, h))
        off = off * (1 - .32 * np.exp(-((np.degrees(az) - 104) / 46) ** 2) * smooth(.30, .38, h) * smooth(.455, .435, h))
        off = off * (1 - .55 * np.clip(-np.sin(az), 0, 1) * smooth(.2, .4, h))
        if h * k < L:
            r = T.radius(at, turned(az, side), wide=.012)
            inward = np.clip(-np.sin(az), 0, 1)             # (the two legs meet in the fork: no farther in than the middle)
            q = T.world(at, turned(az, side), r + off)
            over = np.maximum(0, .0015 * k - side * q[:, 2])
            g.append(q + np.stack([0 * over, 0 * over, side * over], 1) * (inward > 0)[:, None])
        else:
            g.append(S.world(at - L, turned(az, side), S.radius(at - L, turned(az, side), wide=.012) + off))
    g = np.array(g)
    W = weigh(kit, t, y * k, L, cols)
    way = unit(g - g.mean(1, keepdims=True)).reshape(-1, 3)
    return face_out(sheet(g.reshape(-1, 3), len(y), cols, W, 'sleeve', wrap=True), way)


def weigh(kit, t, y, L, n):
    share = kit.pick(KNEE, (0, 1), (0, 1))
    bones = [kit.mix(t + 'Thigh', t + 'Shin', q) for q in share]
    W = np.zeros((len(y), kit.bones))
    s = np.clip((y - (L - .065 * kit.k)) / (.13 * kit.k), 0, 1) * (len(share) - 1)
    hip = 1 - smooth(-.09, .07, y / kit.k)
    for i, q in enumerate(bones):
        W[:, q] += np.clip(1 - np.abs(s - i), 0, 1) * (1 - hip)
    W[:, B['pelvis']] += hip
    return np.repeat(W, n, 0)
