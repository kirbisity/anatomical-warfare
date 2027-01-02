"""A lord's mark (mon) in gold leaf on his men's hats and breasts, one and the same on both; and the small flag at the back (sashimono), for the few who carry one. The marks are plain
ones a painter's stencil makes: four lozenges (Takeda), a disc, a ring (Kato's snake's eye), three leaves in a ring (Tokugawa)."""
import numpy as np
import hang
import jingasa
from around import s_at
from core import B, Mesh, unit, weights
from helmets import ears
from kabuto import head_out, one, place
from plates import border, lay
from shapes import face_out, sheet, tube

MARKS = ('bishi', 'disc', 'ring', 'leaves')
COVERS = {}


def circle(r, n, x=0, y=0, turn=0):
    a = np.arange(n) * 2 * np.pi / n + turn
    return np.stack([x + r * np.cos(a), y + r * np.sin(a)], 1)


def leaf(turn, near=True):
    """A hollyhock leaf, its point to the middle."""
    p = np.array([(.10, 0), (.62, -.42), (.74, 0), (.62, .42)] if not near else [(.10, 0), (.30, -.30), (.56, -.42), (.76, -.30), (.80, -.10), (.70, 0), (.80, .10), (.76, .30), (.56, .42), (.30, .30)])
    c, s = np.cos(turn), np.sin(turn)
    return p @ np.array([[c, s], [-s, c]])


def shapes(mark, near):
    """[(points, triangles)] on a mark of radius 1."""
    def solid(p):
        return p, ears(p)

    def hoop(r0, r1, n):
        p = np.concatenate([circle(r0, n), circle(r1, n)])
        i = np.arange(n)
        j = (i + 1) % n
        return p, np.concatenate([np.stack([i, j, i + n], 1), np.stack([j, j + n, i + n], 1)])
    n = 24 if near else 6
    if mark == 'bishi':
        # (each lozenge half the whole, a gap between)
        d = np.array([(.46, 0), (0, .29), (-.46, 0), (0, -.29)])
        return [solid(d + c) for c in ((.52, 0), (-.52, 0), (0, .33), (0, -.33))]
    if mark == 'disc':
        return [solid(circle(.86, n))]
    if mark == 'ring':
        return [hoop(1.0, .50, n)]
    return [hoop(1.0, .88, n)] + [solid(leaf(np.pi / 2 + i * 2 * np.pi / 3, near)) for i in range(3)]


def laid(kit, mark, to, bone, up):
    """The mark on a surface: `to`(x across, y up in shares of its radius) gives points and ways out."""
    out = []
    for p, f in shapes(mark, kit.near):
        q, n = to(p[:, 0], p[:, 1])
        W = np.zeros((len(p), kit.bones))
        W[:, bone] = 1
        out.append(border(face_out(Mesh(q + n * up, f, W, 'gilt'), n)))
    return Mesh.join(out)


def build(kit):
    if kit.far:
        return {}
    k, T = kit.k, kit.trunk

    def breast(x, y, r=.040):
        z, h = x * r, 1.232 + y * r
        a = np.arcsin(np.clip(z / .155, -1, 1))
        s = s_at(kit, h, a)
        return T.point(s, a, 0.0), T.normal(s, a)

    def hat(x, y, r=.043):
        z, q = x * r, .60 - y * r / jingasa.RIM * .86
        a = np.arcsin(np.clip(z / (jingasa.RIM * q), -1, 1))
        return lay(lambda u, v: place(kit, jingasa.at(u, v)), a, q, lambda p: p - place(kit, [0, -.05, 0]), (.02, .004))
    out = {}
    for m in MARKS:
        # (over the laps of the lames, the seams of the gores)
        out['mon.' + m] = laid(kit, m, breast, B['chest'], kit.pick(.0048, .0030, 0))
        out['helmet.mon.' + m] = laid(kit, m, hat, B['head'], kit.pick(.0022, .0026, 0))
    cloth, on = flag(kit)
    out['sashimono'] = Mesh.join(cloth)
    for m in MARKS:
        out['sashimono.' + m] = Mesh.join(on(m))
    return out


def flag(kit):
    """A lacquered pole in its socket on the back plate, a bar across its top, a cotton cloth on both: one stiff hinge about the pole's head, which gives a little as he moves."""
    k, chest = kit.k, weights(1, {'chest': 1}, kit.bones)
    a = np.array([np.pi, np.pi])
    s = s_at(kit, np.array([1.09, 1.30]), a)
    foot, high = kit.trunk.point(s, a, .052)         # (held off his back by its irons, clear of the hat's brim)
    foot, high = np.array([min(foot[0], high[0]), foot[1], 0]), np.array([min(foot[0], high[0]) - .012 * k, high[1], 0])
    lean = unit(np.array([-.105, 1, 0]))
    top = high + lean * .98 * k
    parts = [border(tube(np.stack([foot, high, top]), .0085 * k, np.repeat(chest, 3, 0), 'lacquer_black', kit.pick(7, 4, 0), up=np.tile([1.0, 0, 0], (3, 1))))]
    if kit.near:                                  # the two irons that hold it, on the back plate
        for q, r in ((high, .0062), (foot + [0, .02 * k, 0], .0075)):
            parts.append(border(tube(np.stack([q, q + np.array([.060, -.004, 0]) * k]), r * k, np.repeat(chest, 2, 0), 'steel_dark', 5, up=np.tile([0, 1.0, 0], (2, 1)))))
    side = np.array([0, 0, -1.0])                 # (to his left as he is drawn: rig l is drawn on the right)
    bar = top - lean * .022 * k
    parts.append(border(tube(np.stack([bar, bar + side * .30 * k]), .0050 * k, np.repeat(chest, 2, 0), 'lacquer_black', kit.pick(6, 3, 0), up=np.tile([1.0, 0, 0], (2, 1)))))
    h = hang.chain(kit, 'sashimono', 'chest', [bar, bar - lean * .62 * k], axis=side, limits=(9,), stops=[()], halves=(.15,), pushed=20, hang=.35)[0]
    kit.chains['sashimono'] = [h]
    def at(u, v):
        u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
        wave = (.012 * np.sin(u * 5 + v * 3.5) * v * (.3 + u)) if kit.near else 0 * u
        return bar + side * (.012 + .280 * u)[..., None] * k - lean * (.62 * v)[..., None] * k + np.array([1.0, 0, 0]) * wave[..., None] * k
    rows, cols = kit.pick(9, 3, 0), kit.pick(7, 3, 0)
    v, u = np.meshgrid(np.linspace(0, 1, rows), np.linspace(0, 1, cols), indexing='ij')
    W = np.zeros((rows * cols, kit.bones))
    W[:, h.index] = 1
    m = sheet(at(u, v).reshape(-1, 3), rows, cols, W, 'sash', sway=(v * (.35 + .65 * u)).ravel())
    back = m.copy()
    back.f = back.f[:, ::-1]
    parts += [m, back]

    def mark(name):
        """The lord's mark dyed on both its faces, a third down it."""
        made = []
        for face in (1, -1):
            for p, f in shapes(name, kit.near):
                uu, vv = .5 + face * p[:, 0] * .098 / .280, .30 - p[:, 1] * .098 / .62
                W = np.zeros((len(p), kit.bones))
                W[:, h.index] = 1
                way = np.tile([face * 1.0, 0, 0], (len(p), 1))
                made.append(border(face_out(Mesh(at(uu, vv) + way * kit.pick(.0012, .003, 0), f, W, 'cloth_dark', sway=vv * (.35 + .65 * uu)), way)))
        return made
    if kit.near:                                  # the loops it is tied by down the pole
        for q in np.linspace(.10, .95, 5):
            c = bar - lean * (.62 * q) * k
            parts.append(border(tube(np.stack([c - side * .010, c + side * .016]), .0075, np.repeat(chest, 2, 0), 'sash', 4, up=np.tile([1.0, 0, 0], (2, 1)))))
    return parts, mark
