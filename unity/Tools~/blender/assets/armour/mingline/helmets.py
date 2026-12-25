"""The closed helmets: the officer's bowl (../ming/helmet.py) in other metals and with other tops, so the neck curtain (dunxiang) that hangs from his fits them all.
  plumed   the elite foot's: dull iron, a plain tube with a small red tuft
  banner   the bannermen's: tall black lacquer, gilt seams, a black horsehair cone
  bayara   bright steel under gilt bands, a gilt tiered crown, a long dark tassel
and what the Qing curtain has more than the Ming's: the collar closed at the throat (collar)."""
import numpy as np
import hang
import helmet
from bodyline import s_at, surface
from jacket import CURTAIN
from lattice import flat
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


def mane(kit):
    """The long black horsehair that falls from the top of a banner man's helmet over its bowl, thinner before the face."""
    k = kit.body.head_r / .1025
    n = kit.pick(30, 8, 4)
    parts = []
    line = np.array([(.386, .004), (.340, .022), (.290, .040), (.240, .057), (.190, .080), (.145, .103), (.100, .121), (.055, .131)])        # (height, how far out)
    for i in range(n):
        a = i * 2 * np.pi / n + (.09 * np.sin(i * 2.4) if kit.near else 0)
        long = 5.2 + (1.4 if abs(np.cos(a / 2)) < .75 else 0) + .5 * np.sin(i * 1.7)      # (longer behind)
        t = np.linspace(0, min(long, 6.99) if kit.near else 5.6, kit.pick(8, 4, 2))
        y, r = np.interp(t, np.arange(8), line[:, 0]) * k, (np.interp(t, np.arange(8), line[:, 1]) + (.004 * np.sin(i * 3.1 + t) if kit.near else 0)) * k
        d, s = np.array([np.cos(a), 0, np.sin(a)]), np.array([-np.sin(a), 0, np.cos(a)])
        mid = d * r[:, None] + np.stack([0 * t, y, 0 * t], 1)
        w = (np.minimum(r * 2 * np.pi / n * kit.pick(1.05, 1.15, 1.2), .034 * k) * np.interp(t / t[-1], [0, .6, 1], [1, 1, .3] if kit.near else [1, 1, .8]))[:, None]
        g = np.stack([mid - s * w / 2, mid + d * .0022 * k, mid + s * w / 2], 1)
        parts.append(face_out(sheet(place(kit, g), len(t), 3, weights(3 * len(t), HEAD, kit.bones), 'hair_black', sway=np.repeat(t / 7 * .6, 3)), turnway(kit, np.tile(d, (3 * len(t), 1)))))
    return Mesh.join(parts)


def banner(kit):
    b = recoloured(helmet.bowl(kit), {'steel': 'lacquer_black', 'stud': 'gilt', 'cloth_dark': 'gilt'})
    t = top(kit, ((.166, .037), (.174, .041), (.186, .040), (.194, .030), (.206, .026), (.216, .027), (.222, .018), (.226, .016)) if kit.near else ((.166, .037), (.186, .038), (.226, .016)), 'gilt')
    # the horsehair cone
    c = top(kit, ((.224, .030), (.236, .034), (.262, .029), (.300, .021), (.340, .0135), (.372, .0065), (.384, .0005)) if kit.near else ((.222, .030), (.250, .031), (.384, .0005)), 'hair_black')
    c.sway = smooth(.24, .38, (c.v[:, 1] - c.v[:, 1].min()) / max(1e-6, np.ptp(c.v[:, 1])) * .16 + .224) * .3
    fall_ = mane(kit)
    return Mesh.join([b, t, c, fall_])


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


def fold(kit, side, t):
    """One half of the Qing curtain's front (qing-china-armour 01): from the temple down before the ear, in under the cheek to the chin, where it meets the other half over the collar: only the face shows. It
    hangs on the hinge of the officer's cheek piece, and at the chin goes with the head, so the two halves stay shut."""
    k = kit.body.head_r / .1025
    rows, cols = kit.pick((14, 15), (4, 5), (3, 3))
    f, g = np.linspace(0, 1, rows)[:, None], np.linspace(0, 1, cols)[None]
    front = keyed([(0, 44), (.22, 41), (.42, 37), (.58, 28), (.70, 14), (.78, 2), (.86, 0), (1, 0)], f, True)
    back = keyed([(0, 114), (.35, 114), (.6, 110), (.82, 104), (1, 96)], f, True)
    AZ = np.radians(front + (back - front) * g)
    top = helmet.rim_y(AZ) * k + .006 * k
    foot = (-.176 + .026 * smooth(np.radians(30), np.radians(95), AZ)) * k
    Y = top + (foot - top) * f
    r = helmet.cheek_out(kit, np.maximum(Y, -.118 * k), AZ) + (.004 + .010 * smooth(-.085, -.17, Y / k) + .006 * smooth(.6, .1, AZ) * smooth(-.05, -.10, Y / k)) * k
    r = r + .0022 * np.sin(np.pi * g) * np.sin(np.pi * f) * k
    p = np.stack([r * np.cos(AZ), Y, side * r * np.sin(AZ)], -1)
    n = np.stack([np.cos(AZ), -.10 * f + 0 * AZ, side * np.sin(AZ)], -1)
    P, N = place(kit, p).reshape(rows, cols, 3), unit(turnway(kit, n)).reshape(rows, cols, 3)
    W = weights(rows * cols, HEAD, kit.bones)
    if kit.near:
        c = kit.hinges('helmet.%sCheek' % t)
        down = (helmet.rim_y(np.radians(74)) * k - .004 * k - Y).ravel()
        H = hang.share_out(c, W, down, .012)
        w = smooth(np.radians(22), np.radians(58), AZ).ravel()[:, None]
        H = np.pad(H, ((0, 0), (0, kit.bones - H.shape[1])))
        W = np.pad(W, ((0, 0), (0, kit.bones - W.shape[1]))) * (1 - w) + H * w
    m = sheet(P, rows, cols, W, kit.pick('cloth', 'riveted', 'riveted'), kit.pick(.0060, 0, 0), N, inner_zone='felt')
    parts = [m if kit.near else face_out(m, N.reshape(-1, 3))]
    # its border: down the face's opening and along its foot
    Wg = W.reshape(rows, cols, -1)
    edges = [(P[:, 0], N[:, 0], Wg[:, 0], P[:, 1] - P[:, 0]), (P[-1], N[-1], Wg[-1], P[-2] - P[-1])]
    wide, up = kit.pick(.0125, .013, .014) * k, kit.pick(.0030, .005, .008)
    lay = [(0, .0004), (.06, up), (.94, up), (1, .0004)] if kit.near else [(0, up), (1, up)]
    for q, m3, w, way in edges:
        way = unit(way - m3 * np.einsum('ij,ij->i', way, m3)[:, None])
        b = np.array([q + way * wide * x + m3 * h for x, h in lay])
        parts.append(face_out(sheet(b, len(lay), len(q), np.tile(w, (len(lay), 1)), 'trim'), np.tile(m3, (len(lay), 1))))
    if kit.near:
        o, m3, w = (np.concatenate([a[::-1][-rows:][::-1] * 1.0, b[1:], c_[-2::-1]]) for a, b, c_ in ((P[:, 0], P[-1], P[:, -1]), (N[:, 0], N[-1], N[:, -1]), (Wg[:, 0], Wg[-1], Wg[:, -1])))
        parts.append(tube(o - m3 * .0028, .0040, w, 'trim', 5, up=m3))
        L = flat(P, N, CURTAIN['step'], CURTAIN['row'], (.021, .012, .014, .021))
        kit.rivets['helmet.%sFold' % t] = (L, *L.studs(), CURTAIN['r'])
        # the toggles under the chin
        if side > 0:
            for v in (-.128, -.148, -.166):
                i = int(np.argmin(np.abs(Y[:, 0] - v * k)))
                q = P[i, 0] + N[i, 0] * .0040
                parts.append(tube(np.array([q + turnway(kit, [[0, 0, z]])[0] for z in (-.016, -.006, .006, .016)]), .0023, np.repeat(weights(1, HEAD, kit.bones), 4, 0), 'black', 4, up=np.tile(N[i, 0], (4, 1))))
    return Mesh.join(parts)


def collar(kit):
    """The Qing curtain's lower half: a studded band round the throat under the chin, buttoned before, bound in the coat's border."""
    k = kit.k
    rows, cols = kit.pick((8, 41), (3, 9), (2, 5))
    a = np.linspace(-np.pi * .60, np.pi * .60, cols)      # (behind it the curtain hangs)
    s0 = neckline(kit, a)
    base = surface(kit, s0 - .062 - .020 * np.cos(a) ** 2 * (np.cos(a) > 0), a, .012)
    neck = kit.body.bind[B['neck']][:3, 3]
    out = unit((base - neck) * [1, 0, 1])
    c = np.cos(a)
    top_ = (1.398 + .034 * smooth(.3, -1, c)) * k + .050 * k
    tall = top_ - base[:, 1]
    t = np.linspace(0, 1, rows)
    G = np.array([base + np.stack([0 * a, tall * q, 0 * a], 1) + (out * (.010 * np.sin(np.pi * q)) * k) + (np.stack([neck[0] + out[:, 0] * .083 * k, base[:, 1], neck[2] + out[:, 2] * .083 * k], 1) - base) * smooth(.15, 1, q) for q in t])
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
    # its border, and the strip where it closes
    ring_ = lambda g: np.concatenate([g[-1], g[0, ::-1]])
    for row, d in ((0, 1), (-1, -1)):
        o, i_ = G[row], G[row + d]
        w_ = unit(i_ - o)
        n_ = N.reshape(rows, cols, 3)[row]
        b = np.array([o + w_ * x + n_ * h for x, h in ((0, .0004), (.001, .0034), (.0135, .0034), (.0145, .0004))])
        tq = np.clip(np.full(cols, 0 if row == 0 else 1.0), 0, 1) * .55
        parts.append(face_out(sheet(b, 4, cols, np.tile(weights(cols, {'chest': 1 - tq, 'neck': tq}, kit.bones), (4, 1)), 'trim'), np.tile(n_, (4, 1))))
    mid = cols // 2
    f = np.interp(np.array([-.014, -.0128, .0128, .014]), G[rows // 2, mid - 3:mid + 4, 2], np.arange(-3, 4)) if G[rows // 2, mid + 3, 2] > G[rows // 2, mid - 3, 2] else np.array([-1, -.9, .9, 1])
    line = np.array([[G[r, mid] + np.array([0, 0, z]) + N.reshape(rows, cols, 3)[r, mid] * h for z, h in ((-.014, .0004), (-.0128, .0044), (.0128, .0044), (.014, .0004))] for r in range(rows)])
    parts.append(face_out(sheet(line, rows, 4, np.repeat(W[mid::cols], 4, 0), 'trim'), np.repeat(N.reshape(rows, cols, 3)[:, mid], 4, 0)))
    L = flat(G, N.reshape(rows, cols, 3), CURTAIN['step'], CURTAIN['row'], (.020, .020, .024, .024))
    kit.rivets['collar'] = (L, *L.studs(lambda c, r, p: np.abs(p[:, 2]) > .024 * k), CURTAIN['r'])
    return Mesh.join(parts)
