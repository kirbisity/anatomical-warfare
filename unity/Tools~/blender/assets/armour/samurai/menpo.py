"""The menpo: an iron half mask from under the eyes to below the chin, with its nose, ribbed cheeks and open mouth; the twisted white cord that ties the helmet over it; and the throat
guard's four laced rows, one stiff hinge under the chin, held off by the do."""
import numpy as np
import functools

import hang
import heads
from core import B, Mesh, apply, keyed, smooth, unit
from hang import Capsule
from kabuto import one, place, scale, turnway
from laced import rows
from plates import Plate, border, lay
from scipy.ndimage import map_coordinates
from shapes import ball, clip, tube

r_ = np.radians
OFF = .0065                       # over the greatest of the game's faces
GUARD = 74                        # the throat guard's half width round the neck (degrees)
MOUTH, TIP = -.0705, -.0490       # the mouth's middle and the nose's tip (heights in the head's frame, m on r = .1025)


def face_at(kit, y, az, nose=False):
    """The outline of the greatest of the game's faces at a height, the nose taken out, that is the mask's own (`nose`: with it)."""
    at = kit.body.helm_head['rows']
    ys = np.array([q for q, _ in at])
    keys = np.array([v for _, v in at])
    if not nose:
        keys[:, 0] = np.minimum(keys[:, 0], np.interp(ys, [-1.3, -1.0, -.8, -.6, -.4, 0, .3], [.80, .835, .885, .90, .93, .985, .95]))
    i = np.interp(np.asarray(y, float) / .1025, ys, np.arange(len(ys)))
    a = np.abs(np.asarray(az, float))
    return map_coordinates(keys, [np.atleast_1d(i), np.atleast_1d(a / np.pi * 8)], order=1, mode='nearest').reshape(np.shape(i)) * .1025


CLEAR = .0032, .0014              # the iron's outside over the skin of the Japanese men, whose it is, and of any of the five bases


@functools.lru_cache(None)
def least_of_all():
    """How far out the iron must lie at the least (heights, angles, m), so that no man's lips, chin or nose come through it; a little smoothed."""
    from scipy.ndimage import gaussian_filter
    ys, az, top = heads.outline(('eastAsian', 'japanese-m1', 'japanese-m2', 'japanese-m3', 'japanese-m4'))
    top = np.maximum(top + CLEAR[0], heads.outline()[2] + CLEAR[1])
    return ys, az, np.maximum(top, gaussian_filter(top, (1.2, 1.2), mode=('nearest', 'mirror')))


@functools.lru_cache(None)
def stands_off(kit):
    """How much farther out than its own form the mask lies about the mouth and the chin: a broad swell, on which its lines and its lips stay as they were cut. (The nose needs none: there it is
    only laid over the longest of theirs.)"""
    from scipy.ndimage import gaussian_filter
    ys, az, top = least_of_all()
    A, Y = np.meshgrid(az[:30], ys[ys < .0121])
    t, f = edges(np.clip(A / r_(84), 0, 1))
    share = ((Y < t + .003) & (Y > f - .003)) * smooth(-.054, -.062, Y)
    off = np.zeros(A.shape)
    for _ in range(60):                    # (let out a little at a time where it is still short, so it ends no farther out than it must)
        r = np.linalg.norm(mask_at(kit, A, Y, off)[0][..., [0, 2]], axis=-1)
        off = off + gaussian_filter(share * np.clip(top[:len(Y), :30] - r, 0, None), (2.2, 1.6), mode=('nearest', 'mirror'))
    return ys, az, off


def laid(table, a, y):
    ys, az, t = table
    return map_coordinates(t, np.stack([np.clip((y - ys[0]) / .002, 0, len(t) - 1), np.clip(a / az[1], 0, t.shape[1] - 1)]).reshape(2, -1), order=1, mode='nearest').reshape(np.shape(a))


def mask_at(kit, az, y, off=None):
    """The mask's outside (head frame), and how far each place is from the mouth's middle (1 at its edge)."""
    az, y = np.broadcast_arrays(np.asarray(az, float), np.asarray(y, float))
    a = np.abs(az)
    # one smooth cheek and jaw: the outline eased
    r = np.mean([face_at(kit, y + d, np.clip(np.abs(a + e), 0, np.pi)) for d in (-.012, 0, .012) for e in (-.12, 0, .12)], 0)
    r = np.maximum(r, face_at(kit, y, a)) + OFF + (laid(stands_off(kit), a, y) if off is None else off)
    # (his own nose, whoever's is longest: no broader than a nose)
    least = face_at(kit, y, a) + (face_at(kit, y, 0 * a, True) - face_at(kit, y, 0 * a)) * np.exp(-(r * np.sin(a) / .0255) ** 4) + .0032
    z = r * np.sin(a)
    g = lambda c, w, q: np.exp(-(np.abs(q - c) / w) ** 2)
    # the nose: a ridge from between the eyes out to its tip, the wings beside it, cut back under
    h = np.clip(y, -.066, .012)
    high = keyed([(-.066, 0), (-.0590, .005), (-.0530, .025), (TIP, .0305), (-.040, .0250), (-.026, .0160), (-.012, .0095), (.004, .0060), (.012, .0050)], h, True)
    broad = keyed([(-.066, .013), (-.052, .0135), (-.040, .0110), (-.020, .0082), (.012, .0070)], h, True)
    r = r + high * np.exp(-(z / broad) ** 2 * 1.1) + .0135 * g(.0165, .0058, z) * g(-.0520, .0070, y)
    # the cheeks full, and the deep line from the nose's wing to the mouth's corner
    r = r + .0075 * g(.043, .013, z) * g(-.038, .015, y)
    line = z - (.026 + .55 * np.clip(-.050 - y, -.01, .04))
    r = r - .0070 * np.exp(-(line / .0046) ** 2) * smooth(-.040, -.050, y) * smooth(-.098, -.084, y)
    # the lips' roll round the open mouth, and the chin
    d = np.hypot(z / .0335, (y - MOUTH - .0055 * (z / .03) ** 2) / .0108)
    r = r + .0052 * np.exp(-((d - 1.16) / .20) ** 2)
    r = r + .0100 * g(0, .021, z) * g(-.101, .012, y) - .0035 * g(0, .026, z) * g(-.0885, .0045, y)
    # (over the longest nose among them)
    r = np.where(y > -.066, np.logaddexp(r * 600, least * 600) / 600, r)
    # below the chin it turns in under the jaw; and nowhere is it nearer than the greatest of the men's own faces
    r = r - .020 * smooth(-.108, -.126, y)
    if off is None:
        r = np.logaddexp(r * 900, (laid(least_of_all(), a, y) - .0004) * 900) / 900
    return np.stack([r * np.cos(az), y, r * np.sin(az)], -1), d


def edges(u):
    """The mask's upper and lower edge at u -1..1 (its side edges at 84 degrees)."""
    a = np.abs(u) * 84
    top = keyed([(0, .0060), (6, .0020), (13, -.0165), (24, -.0265), (38, -.0255), (52, -.0170), (66, -.0020), (76, .0040), (84, .0030)], a, True)
    foot = keyed([(0, -.1240), (20, -.1230), (40, -.1170), (58, -.1060), (72, -.0900), (84, -.0720)], a, True)
    return top, foot


def build(kit):
    parts = mask(kit) + guard(kit) + (cord(kit) if kit.near else [])
    return Mesh.join([m.named('helmet.mask') for m in parts])


def on_mask(kit):
    f = lambda a, y: place(kit, mask_at(kit, a, y)[0])
    c = place(kit, [-.03, -.05, 0])
    return f, lambda p: p - c


def mask(kit):
    head = B['head']
    half = np.array(kit.pick([0, .025, .055, .085, .115, .15, .19, .235, .29, .36, .45, .56, .70, .86, 1.0], [0, .15, .5, 1], [0, .45, 1]))
    u = np.concatenate([-half[:0:-1], half])
    n = kit.pick(30, 5, 3)
    t = np.linspace(0, 1, n)
    if kit.near:                                            # (rows closer at the nose's foot and the mouth)
        t = np.interp(t, [0, .3, .42, .75, 1], [0, .26, .40, .78, 1])
    top, foot = edges(u)
    Y = top + (foot - top) * t[:, None]
    A = np.repeat((u * r_(84))[None], n, 0)
    f, out = on_mask(kit)
    ribs = (lambda a, y: .0007 * np.where(np.arange(n)[:, None] % 2, 1, -1) * smooth(.30, .5, np.abs(a))) if kit.near else None
    # (its few points stand out farther at a distance, where the face between them is a flat)
    far = None if kit.near else lambda a, y: np.full(np.shape(y), kit.pick(0, .008, .017))
    m = Plate(kit, f, A, Y, out, head, 'lacquer', step=(.01, .0012), relief=ribs or far, bare=('top', 'foot', 'left', 'right')).parts[0]
    if not kit.near:
        return [m]
    # the mouth, cut out
    shell, _ = clip(m, mask_at(kit, A, Y)[1].ravel(), 1.0)
    # its lining, open round the mouth as the iron is: the man's own lips are behind it
    c = np.radians([-84, -66, -48, -32, -20, 0, 20, 32, 48, 66, 84])
    t2, f2 = edges(c / r_(84))
    high, low = np.full(11, MOUTH + .0130), np.maximum(MOUTH - .0135, f2 + .004)
    y = np.stack([t2, (t2 + high) / 2, high, low, (low + f2) / 2, f2])
    inside = Plate(kit, f, np.repeat(c[None], 6, 0), y, out, head, 'lacquer', step=(.01, .0012), relief=lambda a, y: np.full(np.shape(y), -.0062), bare=('top', 'foot', 'left', 'right')).parts[0]
    row, col = np.divmod(np.arange(len(inside.f)) // 2, 10)
    inside = inside.keep(~((row == 2) & (col >= 4) & (col < 6)))
    inside.f = inside.f[:, ::-1]
    inside.side[:] = 1
    parts = [shell, inside]
    q = np.linspace(0, 2 * np.pi, 26, endpoint=False)
    z, y = .0338 * np.cos(q), .0109 * np.sin(q)
    y = MOUTH + y + .0055 * (z / .03) ** 2
    a = np.arcsin(z / .1005)
    for _ in range(4):
        a = np.arcsin(z / np.linalg.norm(mask_at(kit, a, y)[0][:, [0, 2]], axis=1))
    p, nn = lay(f, a, y, out, (.01, .0012))
    parts.append(border(tube(p + nn * .0004, .0021, one(kit, head, 26), 'lacquer', 4, True, up=nn)))
    # its rolled edge all round, the pegs the cord is held by, and the rivets of the nose's plate
    uu = np.linspace(-1, 1, 31)
    t2, f2 = edges(uu)
    s = np.linspace(0, 1, 6)[1:-1]
    ring = np.concatenate([np.stack([uu * r_(84), t2], 1), np.stack([np.full(4, r_(84)), t2[-1] + (f2[-1] - t2[-1]) * s], 1), np.stack([uu[::-1] * r_(84), f2[::-1]], 1), np.stack([np.full(4, -r_(84)), f2[0] + (t2[0] - f2[0]) * s], 1)])
    p, nn = lay(f, ring[:, 0], ring[:, 1], out, (.01, .0012))
    parts.append(border(tube(p, .0019, one(kit, head, len(p)), 'lacquer', 4, True, up=nn)))
    p, nn = lay(f, r_(np.array([-46, 46, -33, 33])), np.array([-.090, -.090, -.030, -.030]), out, (.01, .0012))
    for i in range(4):
        parts.append(border(tube(np.stack([p[i], p[i] + nn[i] * (.011 if i < 2 else .003)]), .0024, one(kit, head, 2), 'steel_dark', 5)))
    # the wrinkles over the nose's bridge
    for y in (-.012, -.019, -.026):
        p, nn = lay(f, r_(np.array([-7, 0, 7]) * (1 + (-y - .012) * 20)), y + np.array([.003, 0, .003]), out, (.01, .0012))
        parts.append(border(tube(p + nn * .0004, .0011, one(kit, head, 3), 'lacquer', 3, up=nn)))
    return parts


def cord(kit):
    """The shinobi-no-o: two white strands twisted, from inside the brim down over the cheeks and under the chin, tied there."""
    f, out = on_mask(kit)
    a, y = r_(np.array([79, 74, 66, 55, 42, 27, 12, 0])), np.array([.010, -.026, -.058, -.084, -.103, -.114, -.1165, -.1170])
    A, Y = np.concatenate([a, -a[-2::-1]]), np.concatenate([y, y[-2::-1]])
    at = lambda q: keyed(np.stack([np.arange(len(q)), q], 1), np.linspace(0, len(q) - 1, 35), True)
    p, n = lay(f, at(A), at(Y), out, (.01, .0012))
    p = p + n * .0056
    W = one(kit, B['head'], len(p))
    s = np.cross(unit(np.gradient(p, axis=0)), n)
    turn = np.arange(len(p)) * 1.0
    parts = []
    for q in (0, np.pi):
        off = np.cos(turn + q)[:, None] * n + np.sin(turn + q)[:, None] * s
        parts.append(border(tube(p + off * .0038, .0050, W, 'sash', 4, up=n)))
    i = len(p) // 2
    parts.append(border(ball(p[i] + n[i] * .003, .0100, W[0], 'sash', 7, 5)))
    for side, long in ((1, .040), (-1, .034)):
        e = p[i] + np.array([[.004, 0, 0], [.012, -.014, .008 * side], [.013, -long, .012 * side]]) * scale(kit)
        parts.append(border(tube(e, np.array([.005, .0055, .0040]), W[:3], 'sash', 5, up=np.tile(n[i], (3, 1)))))
    return parts


def guard_at(u, v):
    """Under the jaw and out over the do's neck (head frame)."""
    u, v = np.asarray(u, float), np.asarray(v, float)
    a = u * r_(GUARD)
    c = np.cos(a)
    y0 = keyed([(0, -.1140), (.5, -.108), (1, -.084)], np.abs(u), True)
    y1 = keyed([(0, -.2300), (.5, -.2180), (1, -.1800)], np.abs(u), True)
    x = .0700 + (.0560 + .012 * c) * np.clip(v, 0, None) ** 1.15 + .0060 * v
    z = .0660 + .0520 * v
    r = ((np.abs(c) / x) ** 2.2 + (np.abs(np.sin(a)) / z) ** 2.2) ** (-1 / 2.2)
    return np.stack([.004 + r * c, y0 + (y1 - y0) * v, r * np.sin(a)], -1)


def guard(kit):
    f = lambda u, v: place(kit, guard_at(u, v))
    c = place(kit, [-.02, -.10, 0])
    out = lambda p: (p - c) * np.array([1, .3, 1])
    bone = B['head']
    if not kit.far:
        k = kit.k
        J, E = f(np.array([0.0]), np.array([.04]))[0], f(np.array([0.0]), np.array([1.0]))[0]
        way = turnway(kit, [[1.0, 0, 0]])[0]
        J, E = J - way * .004, E - way * .004
        neck = kit.body.bind[B['neck']][:3, 3]
        s = [Capsule('chest', neck + np.array([.020, -.125, z * .050]) * k, neck + np.array([.012, -.060, z * .046]) * k, .108 * k, .082 * k) for z in (1, -1)]
        bone = hang.chain(kit, 'helmet.throat', 'head', [J, E], axis=unit(np.cross(unit(E - J), way)), limits=(10,), stops=[s], halves=(.085,), pushed=80, hang=.6)[0].index
    if not kit.near:
        return rows(kit, f, out, 1, lambda i: bone, kit.pick(None, 5, 4), 'dense')
    return rows(kit, f, out, 4, lambda i: bone, 29, 'dense', pitch=.024, proud=.0030, lap=.12, sway=lambda v: v * .5)
