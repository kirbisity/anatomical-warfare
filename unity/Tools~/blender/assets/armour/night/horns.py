"""The night patrol's helmet (the owner's pictures pyongyang-night 02 and 03): samurai/kabuto.py's bowl a hand lower and rounder, a short stiff tuft on its crown, and in place of the crescent a water
buffalo's horns at its sides (wakidate): real horn, black, rising out of the brow's corners, their tips turned in."""
import numpy as np
import kabuto
from core import B, Mesh, keyed, smooth, unit
from kabuto import bowl_at, head_out, one, place, turnway
from plates import border, lay
from scipy.interpolate import CubicSpline
from shapes import ball, tube

r_ = np.radians
HIGH = .190
WIDE = [(0, 1.0), (.12, 1.0), (.25, .985), (.40, .945), (.55, .870), (.70, .750), (.82, .600), (.91, .435), (.97, .260), (1, .090)]
DEEP = [(0, 1.0), (.12, 1.0), (.25, .990), (.40, .955), (.55, .890), (.70, .780), (.82, .640), (.91, .480), (.97, .300), (1, .120)]
# a horn's middle line (head frame: forward, up, out), and its half width: off the brow's corner, out and up, its last third turned in and a little forward
LINE = [(0, (.074, .060, .060)), (.14, (.081, .070, .100)), (.32, (.082, .106, .138)), (.52, (.077, .168, .156)), (.75, (.077, .240, .140)), (1, (.090, .308, .096))]
THICK = [(0, .0205), (.10, .0200), (.35, .0170), (.65, .0115), (.88, .0055), (1, .0009)]


def build(kit):
    kabuto.HIGH, kabuto.WIDE, kabuto.DEEP = HIGH, WIDE, DEEP
    parts = [m.named('helmet.bowl') for m in kabuto.bowl(kit)] + [m.named('helmet.nape') for m in kabuto.shikoro(kit)]
    if not kit.far:
        parts += [m.named('helmet.nape') for m in kabuto.fukigaeshi(kit)]
    parts += [m.named('helmet.horns') for m in horns(kit)] + [m.named('helmet.plume') for m in tuft(kit)]
    return Mesh.join(parts)


def horns(kit):
    head, parts = B['head'], []
    n, sides = kit.pick(26, 7, 4), kit.pick(12, 5, 3)
    t = np.linspace(0, 1, n)
    for side in (1, -1):
        p = CubicSpline([a for a, _ in LINE], [q for _, q in LINE])(t) * [1, 1, side]
        wide = keyed(THICK, t, True)
        if kit.near:                    # (ringed at the root, as horn grows)
            wide = wide * (1 + .035 * np.sin(t * 95) * smooth(.45, .05, t))
        up = turnway(kit, np.tile([[1.0, 0, 0]], (n, 1)))
        parts.append(tube(place(kit, p), wide, one(kit, head, n), 'horn', sides, squash=.72, up=up))
        if kit.near:                    # what holds it: an iron socket, and its pin
            parts.append(border(tube(place(kit, p[:4] + (p[0] - p[1]) * .25), np.array([.0245, .0238, .0232, .0220]), one(kit, head, 4), 'steel_dark', 12, squash=.74, up=up[:4])))
            c = place(kit, p[2] + [.0165, 0, 0])
            parts.append(border(ball(c, .0042, one(kit, head, 1)[0], 'steel_dark', 6, 4)))
    return parts


def tuft(kit):
    """A hand's breadth of bristle out of the crown's ring, falling apart."""
    head, parts = B['head'], []
    top = bowl_at(0.0, 1.0) + [-.004, -.004, 0]
    rng = np.random.default_rng(7)
    for i in range(kit.pick(64, 9, 5)):
        a, r = rng.uniform(0, 2 * np.pi), rng.uniform(.15, 1) ** .7
        way = unit(np.array([np.cos(a) * .55 * r - .10, 1.0, np.sin(a) * .55 * r]))
        long = rng.uniform(.050, .086)
        fall = np.array([way[0] * .020, -.016 * r, way[2] * .020])
        q = np.array([top + [np.cos(a) * .006, 0, np.sin(a) * .006], top + way * long * .55, top + way * long + fall])
        parts.append(tube(place(kit, q), np.array(kit.pick([.0030, .0024, .0005], [.008, .008, .002], [.014, .012, .003])), one(kit, head, 3), 'hair_black', 3, sway=np.array([0, .3, .8])))
    if kit.near:
        parts.append(border(tube(place(kit, top + np.stack([np.cos(np.linspace(0, 2 * np.pi, 12, endpoint=False)) * .0105, np.full(12, .006), np.sin(np.linspace(0, 2 * np.pi, 12, endpoint=False)) * .0105], 1)), .0035,
                                 one(kit, head, 12), 'steel_dark', 5, True)))
    return parts
