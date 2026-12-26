"""Laced lames, as Japanese and other East Asian armour hangs: stiff rows on any surface, each lower one lying outside the one above so that its top
edge shows, joined by silk. `dense` lacing hides the rows but for their scale heads (kebiki); `spaced` is pairs of cords in columns (sugake)."""
import numpy as np
from core import Mesh, unit
from plates import Plate, border, lay, rope


def pads(p, n, along, long, wide, W, zone='cloth', high=.0016, square=.8, sides=6):
    """Low domed lozenges: where a cord lies on a plate. `along`: the way each runs; long, wide: its whole length and width (m)."""
    p, n = np.asarray(p, float), unit(n)
    k = len(p)
    a = unit(np.asarray(along, float) - n * np.einsum('ij,ij->i', np.broadcast_to(along, p.shape), n)[:, None])
    b = np.cross(n, a)
    th = (np.arange(sides) + (.5 if sides == 6 else 0)) * 2 * np.pi / sides
    c, s = np.cos(th), np.sin(th)
    c, s = np.sign(c) * np.abs(c) ** square, np.sign(s) * np.abs(s) ** square
    L, D = (np.broadcast_to(x, (k,))[:, None, None] / 2 for x in (long, wide))
    ring = p[:, None] + s[None, :, None] * a[:, None] * L + c[None, :, None] * b[:, None] * D - n[:, None] * .0004
    v = np.concatenate([ring, (p + n * high)[:, None]], 1)
    f = np.array([[i, (i + 1) % sides, sides] for i in range(sides)])
    if np.dot(np.cross(v[0, 1] - v[0, 0], v[0, sides] - v[0, 0]), n[0]) < 0:
        f = f[:, ::-1]
    F = (f[None] + (np.arange(k) * (sides + 1))[:, None, None]).reshape(-1, 3)
    return border(Mesh(v.reshape(-1, 3), F, np.repeat(np.broadcast_to(W, (k, np.shape(W)[-1])), sides + 1, 0), zone))


def rows(kit, f, out, n, bone, cols, lacing='spaced', at=(), lap=.16, proud=.0032, ends=(0, 1), step=(2e-3, 4e-3), thick=.0018, inner=False, edge=None, sway=None, foot=None, cord=1.0, first=0.0, zone='lacquer', side_edge=None, lining=9, pitch=.0175, more=()):
    """`n` lames down f(u -1..1, v 0..1). `bone`(i): the one bone a lame rides. `at`: the columns of the spaced cords (u). `ends`: the stretch of v they
    take. `edge`: the last one's border (kind, radius); `foot`(u): how far its lower edge is cut up, as a share of v. `sway`(v). `inner`='sheet': one
    coarse lining for each bone's lames, `lining` columns wide. `more`: further rows of points down a spaced lame (shares of it), where its sides run in fast."""
    if not kit.near:
        return plain(kit, f, out, n, bone, cols, lacing, ends, step, sway, zone)
    parts = []
    lines = np.linspace(*ends, n + 1)
    if inner == 'sheet':
        at_ = [0] + [i for i in range(1, n) if bone(i) != bone(i - 1)] + [n]
        for i, j in zip(at_[:-1], at_[1:]):
            v = np.linspace(lines[i], lines[j], max(2, (j - i) + 1))
            q = np.linspace(-1, 1, lining)[None]
            m = Plate(kit, f, q, v[:, None], out, bone(i), zone, step=step, relief=lambda uu, vv: np.full(np.shape(vv), -thick - .0022), bare=('top', 'foot', 'left', 'right'), sway=None if sway is None else np.repeat(np.clip(sway(v), 0, 1)[:, None], lining, 1)).parts[0]
            m.f = m.f[:, ::-1]
            m.side[:] = 1
            parts.append(m)
        inner = False
    high = lines[1] - lines[0]
    u = np.linspace(-1, 1, cols) if np.ndim(cols) == 0 else np.asarray(cols, float)
    teeth = np.where(np.arange(len(u)) % 2, 1.0, -1.0)
    for i in range(n):
        last = i == n - 1
        v0, v1 = lines[i] - (lap * high if i else 0), lines[i + 1]
        t = np.array([0, .10, .20, 1.0]) if lacing == 'dense' else np.unique(np.concatenate([[0, .12, 1.0] if not last else [0, .12, .9, 1.0], more]))
        V = v0 + (v1 - v0) * np.repeat(t[:, None], len(u), 1)
        if last and foot is not None:
            V = V - foot(u)[None] * t[:, None] ** 2
        # (its top stands out over the foot of the one above, which lies behind it)
        rise = (proud if i else first) * np.clip(1 - t / .9, 0, 1)[:, None] + (.0004 if last else 0)
        if lacing == 'dense':
            rise = rise + teeth[None] * np.array([.0006, .0006, .0012, .0012])[:, None]
            V[0] += teeth * .025 * high
        g = lambda uu, vv, V=V, rise=rise: f(uu, vv)
        b = bone(i)
        P = Plate(kit, g, np.repeat(u[None], len(t), 0), V, out, b, zone, thick, inner=inner if inner is True or last else False, step=step, relief=lambda uu, vv, r=rise: np.broadcast_to(r, vv.shape),
                  bare=() if last else ('foot',), rims={**({'foot': edge} if last and edge else {}), **({'left': side_edge, 'right': side_edge} if side_edge else {})},
                  sway=None if sway is None else np.repeat(np.clip(sway(V.mean(1)), 0, 1)[:, None], len(u), 1))
        parts += P.parts
        w = P.W[:1]
        if lacing == 'dense':
            row = np.repeat(np.arange(len(t) - 1), (len(u) - 1) * 2)
            silk = row >= 2 if not last else np.zeros(len(row), bool)
            m = P.parts[0]
            m.zone = np.where(silk[:len(m.f)], 'cloth', m.zone.astype(str)).astype(object)
            c = np.linspace(-1, 1, 25) * .985
            for q in ((.27,) if not last else (.34, .62)):
                p, nn = lay(f, c, np.full(25, v0 + (v1 - v0) * q) - (foot(c) * q ** 2 if last and foot is not None else 0), out, step)
                parts.append(border(rope(p + nn * (.0022 + rise[2].mean()), nn, .0026 * cord, np.repeat(w, 25, 0), 'cloth', pitch=pitch)))
        elif len(at):
            c = np.asarray(at, float)
            span = v1 - v0
            d = .5 * (c[1] - c[0]) * .25 if len(c) > 1 else .03
            for s in (-1, 1):
                uu = c + s * d
                for q, long, wide in ((.205, .21, .0078), (.63, .60, .0066)):
                    if last and q > .5:
                        q, long = .42, .16
                    if i == 0 and q < .3:
                        continue
                    p, nn = lay(f, uu, np.full(len(c), v0 + span * q), out, step)
                    e, _ = lay(f, uu, np.full(len(c), v0 + span * q + 1e-3), out, step)
                    run = np.linalg.norm(e - p, axis=1) / 1e-3
                    parts.append(pads(p + nn * (.0004 + np.interp(q, t, rise[:, 0])), nn, e - p, run * span * long, wide * cord, w, sides=6 if long > .3 else 4))
    return parts


def plain(kit, f, out, n, bone, cols, lacing, ends, step, sway, zone):
    """The same at a distance: `n` sheets, one a bone; for a crowd man their lacing as colour, a broad field (dense) or two bands (spaced)."""
    parts, lines = [], np.linspace(*ends, n + 1)
    for i in range(n):
        t = np.array([0, 1.0]) if kit.far else np.array({'dense': [0, .14, .86, 1.0], 'spaced': [0, .25, .35, .63, .73, 1.0]}.get(lacing, [0, .5, 1.0]))
        v = lines[i] + (lines[i + 1] - lines[i]) * t
        P = Plate(kit, f, np.linspace(-1, 1, cols)[None], v[:, None], out, bone(i), zone, step=step, sway=None if sway is None else np.repeat(np.clip(sway(v), 0, 1)[:, None], cols, 1))
        m = P.parts[0]
        if lacing != 'none':
            row = np.repeat(np.arange(len(t) - 1), (cols - 1) * 2)
            m.zone = np.where(row % 2 == 1, 'cloth', zone).astype(object) if not kit.far else np.full(len(row), 'cloth' if lacing == 'dense' else zone, dtype=object)
        parts += P.parts
    return parts
