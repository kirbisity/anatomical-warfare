"""The kote: a dark cloth sleeve from inside the do's armhole to the wrist, mail over the shoulder's outside and the elbow, short splints on the upper arm and long ones on the
forearm, a blue tie at the wrist. The cloth goes round each joint by a few shares of the turn; every splint is stiff, on one bone."""
import numpy as np
from around import tube_plate, turned
from core import B, Mesh, keyed, smooth, unit
from plates import border, rope
from shapes import face_out, sheet
from shapes_of import sleeve

r_ = np.radians
UPPER = [(-.06, .040), (-.02, .046), (.02, .0525), (.06, .0520), (.10, .0468), (.16, .0455), (.22, .0472), (.28, .0520), (.33, .0530)]
FORE = [(-.04, .0530), (0, .0520), (.05, .0520), (.10, .0500), (.15, .0465), (.19, .0440), (.22, .0435), (.27, .0430)]
END = .236                        # down the forearm: the wrist's end, over the hand's own cuff


def arm(kit, t, upper=UPPER, fore=FORE):
    """The two rounds the cloth and its iron follow, eased: his own flesh is not drawn."""
    U, F = sleeve(kit, t + 'UpperArm', square=2.05), sleeve(kit, t + 'Forearm', square=2.05)
    for S, line in ((U, upper), (F, fore)):
        S.front = S.back = S.left = S.right = keyed(line, S.ys / kit.k, True) * kit.k
        if not getattr(S.limb, 'eased', False):
            # (round one straight line: the flesh's own middle wanders at the shoulder)
            y = S.limb.ys / kit.k
            first = S is U
            S.limb.c = np.stack([np.interp(y, [0, .30], [-.020, -.012]) if first else np.interp(y, [0, .20, .27], [-.010, -.0155, -.0205]), np.interp(y, [0, .06, .30], [.004, -.004, .004]) if first else np.interp(y, [0, .10, .27], [.004, .007, .000])], 1) * kit.k
            S.limb.eased = True
    return U, F


def build(kit):
    return Mesh.join([m for side, t in ((1, 'l'), (-1, 'r')) for m in one(kit, side, t)])


def shares(kit, t):
    up = kit.body.lengths['upperArm'] / kit.k
    return [('chest', t + 'UpperArm', -.080, .055, kit.pick((0, .35, .7, 1), (0, .5, 1), (0, 1))), (t + 'UpperArm', t + 'Forearm', up - .055, up + .055, kit.pick((0, .2, .4, .6, .8, 1), (0, .5, 1), (0, 1)))]


def weigh(kit, t, y, n):
    W = np.zeros((len(y), kit.bones))
    for a, b, lo, hi, c in shares(kit, t):
        bones = [kit.mix(a, b, q) for q in c]
        W = np.pad(W, ((0, 0), (0, kit.bones - W.shape[1])))
        s = np.clip((y / kit.k - lo) / (hi - lo), 0, 1) * (len(c) - 1)
        first = b.endswith('Forearm')
        have = W[:, B[a]].copy() if first else np.ones(len(y))
        if first:
            W[:, B[a]] = 0
        for i, q in enumerate(bones):
            W[:, q] += have * np.clip(1 - np.abs(s - i), 0, 1)
    return np.repeat(W / W.sum(1, keepdims=True), n, 0)


BEND = .055                       # above here (m down the arm) the sleeve turns in over the shoulder, towards the neck


def cap(kit, U, side, h, a, out):
    """A ring of the upper sleeve: down the arm across it, and from the shoulder's joint up turning over to run in towards the neck."""
    k = kit.k
    n = len(a)
    if h >= BEND * k:
        return U.point(np.full(n, h), a, out)
    ring = U.point(np.full(n, BEND * k), a, out)
    c = U.limb.world(np.array([BEND * k]), np.array([0.0]), np.array([0.0]))[0]
    share = np.clip((BEND - h / k) / (BEND + .10), 0, 1)
    # about a line fore and aft below the shoulder, inside the arm
    pivot = c + np.array([0, -.004, -side * .058]) * k
    q = ring - pivot
    s, co = np.sin(r_(82) * share), np.cos(r_(82) * share)
    return pivot + np.stack([q[:, 0] * (1 - .06 * share), q[:, 1] * co + side * q[:, 2] * s, side * (side * q[:, 2] * co - q[:, 1] * s)], 1)


def one(kit, side, t, upper=(38, 66, 94, 122, 150), fore=(12, 40, 68, 96, 124, 152), sewn=True, wide=9.5, lace='cloth', cup=True, lines=(UPPER, FORE), folds=1.0):
    """`upper`, `fore`: where the splints lie (degrees round); `sewn`: mail between them; `wide`: half a forearm splint's width (degrees); `lace`: the wrist tie's zone; `cup`: the plate over the elbow's point;
    `lines`: how thick the sleeve is down the arm; `folds`: how deep its folds are about the elbow."""
    k = kit.k
    U, F = arm(kit, t, *lines)
    L = U.limb.length
    cols = kit.pick(15, 7, 4)
    az = np.arange(cols) * 360 / cols
    y = np.array(kit.pick(np.concatenate([[-.100, -.070, -.040, -.012, .016, .040, .06, .10, .14, .18, .22, .25, .275, .295], L / k + np.array([.008, .028, .05, .08, .11, .14, .17, .20, .222, END, END + .004])]), np.concatenate([[-.09, .0, .06, .20], L / k + np.array([.0, .10, END])]), np.concatenate([[-.08, .06, .20], L / k + np.array([.0, END])]))) * k
    g = []
    for h in y:
        at = np.full(cols, h)
        a = turned(r_(az), side)
        # (loose cloth on the upper arm and about the elbow, not where the iron lies)
        free = np.clip(np.cos(r_(az - 222)), 0, 1) ** .7 * smooth(152, 185, az) * smooth(285, 245, az)
        fold = free * (.018 * np.exp(-((h / k - .15) / .085) ** 2) + .009 * np.exp(-((h / k - L / k - .02) / .05) ** 2)) * (.5 if kit.far else 1)
        if kit.near:
            deep = .0034 + .0040 * np.exp(-((h / k - .15) / .05) ** 2) + .0030 * folds * np.exp(-((h / k - L / k) / .05) ** 2)
            fold = fold + deep * (.35 + 1.0 * free) * np.sin(h / k * 190 + 2.2 * np.sin(r_(az) + 1)) * smooth(.05, .09, h / k) * (1 - smooth(.44, .50, h / k))
        if h == y[-1] and kit.near:                         # (closed to the wrist)
            fold = fold - .012
        g.append(cap(kit, U, side, h, a, fold * k) if h < L else F.point(at - L, a, fold * k))
    g = np.array(g)
    way = unit(g - g.mean(1, keepdims=True)).reshape(-1, 3)
    m = face_out(sheet(g.reshape(-1, 3), len(y), cols, weigh(kit, t, y, cols), 'sleeve', wrap=True), way)
    # the mail sewn on it: over the shoulder's outside, round the elbow's, and down between the splints
    if sewn and not kit.far:
        c = np.degrees(np.angle(np.exp(1j * r_(np.repeat(np.tile((az + 180 / cols), len(y) - 1), 2) - 95))))
        mid = np.repeat(np.repeat((y[:-1] + y[1:]) / 2 / k, cols), 2)
        l = L / k
        mail = (np.abs(c) < 72) & (((mid > .01) & (mid < .125)) | ((mid > l - .055) & (mid < l + .055)) | (mid > l + .055) & (mid < l + .20))
        m.zone = np.where(mail, 'mail', 'sleeve').astype(object)
    parts = [m.named('sleeves')]
    if kit.far:
        return parts
    iron = []
    up, on = B[t + 'UpperArm'], B[t + 'Forearm']
    if not kit.near:
        iron += tube_plate(kit, F, side, .060, .205, 30, 165, .0045, on, 2, 4, zone='lacquer').parts
        return parts + [Mesh.join(iron).named(t + 'Arm')]
    hump = lambda a: (lambda x, v: .0046 + .0018 * (1 - np.clip(np.abs(x - a) / (wide + 1.5), 0, 1) ** 2))
    for a in upper:
        P = tube_plate(kit, U, side, .150 - .004 * abs(a - 94) / 56, .226 + .002 * abs(a - 94) / 56, a - 10.5, a + 10.5, hump(a), up, [0, .05, .95, 1], 4, zone='lacquer', thick=.002)
        P.rivets([(1, 1.5)], .0019, sides=4)
        iron += P.parts
    for a in fore:
        P = tube_plate(kit, F, side, .058 + .006 * abs(a - 82) / 70, .206, a - wide, a + wide, hump(a), on, [0, .03, .5, .97, 1], 4, zone='lacquer', thick=.002)
        P.rivets([(1, 1.5), (3, 1.5)], .0020, sides=4)
        iron += P.parts
    if cup:
        # a gilt-headed plate over the elbow's point
        from joint import Round
        R = Round(kit, kit.body.bind[on][:3, 3], -(kit.body.bind[on][:3, 0] + kit.body.bind[up][:3, 0]), -(kit.body.bind[on][:3, 1] + kit.body.bind[up][:3, 1]), .046 * k, np.array([(-60, .078), (0, .0790), (60, .078)]) * [1, k], square=2.4)
        w = kit.mix(t + 'UpperArm', t + 'Forearm', .4)
        P = R.lame(lambda q: -40 * np.sqrt(np.clip(1 - q ** 2, .02, 1)), lambda q: 40 * np.sqrt(np.clip(1 - q ** 2, .02, 1)), 0, w, 9, 6, wide=.62, zone='lacquer', thick=.002)
        P.rivets([(2.5, 4)], .0036)
        iron += P.parts
    # the tie at the wrist
    a = np.linspace(0, 360, 15, endpoint=False)
    for d in (-.0042, .0042):
        p = F.point(np.full(15, (.217 + d) * k), turned(r_(a), side), .0045 * k)
        n = unit(F.outward(p))
        W = np.zeros((16, kit.bones))
        W[:, on] = 1
        iron.append(border(rope(np.concatenate([p, p[:1]]), np.concatenate([n, n[:1]]), .0036, W, lace, pitch=.028)))
    return parts + [Mesh.join(iron).named(t + 'Arm')]
