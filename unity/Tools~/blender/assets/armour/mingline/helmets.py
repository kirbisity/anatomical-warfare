"""The closed helmets: the officer's bowl (../ming/helmet.py) in other metals and with other tops, so the neck curtain (dunxiang) that hangs from his fits them all.
  plumed   the elite foot's: dull iron, a plain tube with a small red tuft
  banner   the bannermen's: tall black lacquer, gilt seams, a black horsehair cone
  bayara   bright steel under gilt bands, a gilt tiered crown, a long dark tassel
and what the Qing curtain has more than the Ming's: the collar closed at the throat (collar)."""
import numpy as np
import helmet
from bodyline import s_at, surface
from coat import neckline
from core import B, Mesh, keyed, smooth, unit, weights
from helmet import HEAD, lathe, place, turnway
from shapes import face_out, resample, sheet, studs, tube


def recoloured(parts, table):
    m = Mesh.join(parts)
    m.zone = np.array([table.get(z, z) for z in m.zone.astype(str)], dtype=object)
    return m


def tuft(kit, zone, top, long, wide, n):
    """Horsehair falling round a stem."""
    k = kit.body.head_r / .1025
    parts = []
    for i in range(n):
        a = i * 2 * np.pi / n
        t = np.linspace(0, 1, kit.pick(5, 2, 2))
        out = (.004 + wide * np.sin(np.minimum(t * 1.9, 1.8))) * k
        y = (top - long * t ** 1.1) * k
        d, s = np.array([np.cos(a), 0, np.sin(a)]), np.array([-np.sin(a), 0, np.cos(a)])
        mid = d * out[:, None] + np.stack([0 * t, y, 0 * t], 1)
        w = (.5 + .9 * np.sin(np.pi * np.clip(t, .1, .9)))[:, None] * wide * 2.4 * np.pi / n * k
        g = np.stack([mid - s * w / 2, mid + d * .001, mid + s * w / 2], 1)
        parts.append(face_out(sheet(place(kit, g), len(t), 3, weights(3 * len(t), HEAD, kit.bones), zone, sway=np.repeat(t * .5, 3)), turnway(kit, np.tile(d, (3 * len(t), 1)))))
    return Mesh.join(parts)


def top(kit, prof, zone):
    k = kit.body.head_r / .1025
    return lathe(kit, [(y * k, r * k) for y, r in prof], kit.pick(16, 6, 4), zone)


def plumed(kit):
    b = recoloured(helmet.bowl(kit), {'steel': 'iron', 'stud': 'iron'})
    t = top(kit, ((.168, .034), (.176, .037), (.186, .034), (.192, .015), (.196, .0070), (.262, .0060), (.263, .0035)) if kit.near else ((.168, .034), (.19, .02), (.262, .006)), 'iron')
    return Mesh.join([b, t, tuft(kit, 'tuft_red', .258, .050, .013, kit.pick(12, 3, 2))])


def banner(kit):
    b = recoloured(helmet.bowl(kit), {'steel': 'lacquer_black', 'stud': 'gilt', 'cloth_dark': 'gilt'})
    t = top(kit, ((.166, .037), (.174, .041), (.186, .040), (.194, .030), (.206, .026), (.216, .027), (.222, .018), (.226, .016)) if kit.near else ((.166, .037), (.186, .038), (.226, .016)), 'gilt')
    # the horsehair cone
    c = top(kit, ((.224, .030), (.236, .034), (.262, .029), (.300, .021), (.340, .0135), (.372, .0065), (.384, .0005)) if kit.near else ((.222, .030), (.250, .031), (.384, .0005)), 'hair_black')
    c.sway = smooth(.24, .38, (c.v[:, 1] - c.v[:, 1].min()) / max(1e-6, np.ptp(c.v[:, 1])) * .16 + .224) * .3
    return Mesh.join([b, t, c])


def bayara(kit):
    b = recoloured(helmet.bowl(kit), {'stud': 'gilt', 'cloth_dark': 'gilt'})
    parts = [b, top(kit, ((.150, .062), (.156, .064), (.164, .056), (.170, .046), (.180, .044), (.190, .046), (.194, .034), (.204, .026), (.216, .028), (.221, .018), (.228, .0075), (.262, .0065), (.266, .010), (.272, .010), (.276, .0045), (.318, .0040), (.320, .001))
                     if kit.near else ((.150, .062), (.190, .044), (.226, .012), (.318, .004)), 'gilt')]
    parts.append(tuft(kit, 'hair_black', .316, .085, .016, kit.pick(14, 3, 2)))
    if kit.near:                                # gilt ribs over the seams
        k = kit.body.head_r / .1025
        for a in np.radians([45, 135, 225, 315]):
            y = np.linspace(helmet.rim_y(a) + .014, .155, 9) * k
            q, n = helmet.around(kit, y, np.full(9, a), .0012)
            parts.append(tube(place(kit, q), .0024, weights(9, HEAD, kit.bones), 'gilt', 4, up=turnway(kit, n), squash=.6))
    return Mesh.join(parts)


def collar(kit):
    """The Qing curtain's lower half: a studded band round the throat under the chin, buttoned before, bound in the coat's border."""
    k = kit.k
    rows, cols = kit.pick((6, 31), (2, 9), (2, 5))
    a = np.linspace(-np.pi * .60, np.pi * .60, cols)      # (behind it the curtain hangs)
    s0 = neckline(kit, a)
    base = surface(kit, s0 - .030, a, .010)
    neck = kit.body.bind[B['neck']][:3, 3]
    out = unit((base - neck) * [1, 0, 1])
    c = np.cos(a)
    tall = (.062 + .016 * smooth(.3, -1, c)) * k
    t = np.linspace(0, 1, rows)
    G = np.array([base + np.stack([0 * a, tall * q, 0 * a], 1) + out * (.012 * np.sin(np.pi * q) - .004 * q) * k for q in t])
    N = np.tile(out, (rows, 1))
    turn = np.repeat(.55 * t, cols)
    W = weights(rows * cols, {'chest': 1 - turn, 'neck': turn}, kit.bones)
    m = sheet(G, rows, cols, W, kit.pick('cloth', 'riveted', 'riveted'), kit.pick(.006, 0, 0), N, inner_zone='cloth_dark')
    if not kit.near:
        return face_out(m, N)
    parts = [m]
    rim = lambda g: np.concatenate([g[:, 0], g[-1, 1:], g[-2::-1, -1], g[0, -2::-1]])
    q, n = resample(rim(G), 90, True, (rim(N.reshape(rows, cols, 3)),))
    tq = np.clip((q[:, 1] - q[:, 1].min()) / np.ptp(q[:, 1]), 0, 1) * .55
    parts.append(tube(q, .0055, weights(90, {'chest': 1 - tq, 'neck': tq}, kit.bones), 'trim', 5, True, up=unit(n)))
    P, NN = [], []
    for i, h in enumerate((1.4, 3.4)):
        for x in np.arange(1.5 + (i % 2) * .8, cols - 1.6, 1.6):
            j = int(x)
            f = x - j
            r = int(h)
            g = (G[r] * (1 - h + r) + G[r + 1] * (h - r))
            P.append(g[j] * (1 - f) + g[j + 1] * f)
            NN.append(unit(out[j] * (1 - f) + out[j + 1] * f))
    P, NN = np.array(P), np.array(NN)
    tq = np.clip((P[:, 1] - G[..., 1].min()) / np.ptp(G[..., 1]), 0, 1) * .55
    parts.append(studs(P, NN, .0050 * k, weights(len(P), {'chest': 1 - tq, 'neck': tq}, kit.bones)))
    return Mesh.join(parts)
