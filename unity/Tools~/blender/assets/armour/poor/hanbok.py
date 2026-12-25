"""Joseon townspeople after the fire (The Last Night; the owner's picture pyongyang-night 01): a scholar's long coat, and a grown woman's short jacket over a skirt to the ankles. Hemp, black with soot, torn and
scorched at hems and sleeves (common/tatter.py); a plain grey collar inside; the left side over the right, tied in a bow on the breast. Cut on the two people's own starved bodies (common/dump_person.mjs):
the cloth hangs from the bones. The cut must read in the dark: collar, ribbons and waistband two steps lighter than the cloth, its edges and seams worn pale."""
import numpy as np
import jacket
import skirt
import tatter
from bodyline import s_at, surface
from coat import neckline
from core import B, Mesh, keyed, smooth, unit, weights
from drape import four
from limbs import weigh_sleeve
from hang import Hinge
from kit import Kit
from shapes import Limb, TrunkShell, ball, clip, face_out, sheet, tube

r_ = np.radians
CLOTH, LIGHT, UNDER, WORN, CHAR, HAIR, GREY = 'sooted', 'sooted_light', 'sooted_under', 'worn', 'charred', 'hair_black', 'hair_grey'


def kit_on(body, level='near'):
    """A kit on somebody's bare body, with the hung skirt's hinges."""
    kit = Kit(body, level)
    kit.trunk = TrunkShell(body, .80 * kit.k, breast=1.2 * kit.k, hull=.8, boxy=.45, under=('skin', 'kit'))
    bare(kit)
    skirt.build(kit)
    kit.rivets = {}
    return kit


def bare(kit):
    """The arms' own flesh for the sleeves to hang from (the game's drawn sleeves left out: they are full ones), and the neck's (its middle x, radius) for the collar."""
    if hasattr(kit, 'nape'):
        return kit.nape
    for t in 'lr':
        kit.limb[t + 'UpperArm'] = Limb(kit.body, t + 'UpperArm', [t + 'Clavicle'], under=('skin',))
        kit.limb[t + 'Forearm'] = Limb(kit.body, t + 'Forearm', under=('skin',))
    v = kit.body.region('skin', ['skin']).v
    q = v[(np.abs(v[:, 1] - 1.475 * kit.k) < .012 * kit.k) & (np.abs(v[:, 2]) < .09 * kit.k)]
    kit.nape = ((q[:, 0].min() + q[:, 0].max()) / 2, (q[:, 0].max() - q[:, 0].min()) / 2, (q[:, 2].max() - q[:, 2].min()) / 2)
    return kit.nape


def armhole(kit, p):
    """Metres outside the armholes, which are as small as the arms are thin: an upright oval, and over the shoulder a line just short of its point."""
    k = kit.k
    S = kit.body.bind[B['lUpperArm']][:3, 3]
    r = kit.of('lUpperArm').radius(np.full(8, .05 * k), np.arange(8) * np.pi / 4, wide=.01).mean() + .004
    x, y, z = p[:, 0], p[:, 1], np.abs(p[:, 2])
    oval = (np.hypot((x - S[0] + .012 * k) / r, (y - S[1] + .035 * k) / (r * 1.45)) - 1) * r
    return np.where(z < S[2] * .55, 1.0, np.where(y > S[1] - .01 * k, S[2] - .010 - z, oval))


def fold(kit, p, f, deep, seed):
    return deep * (tatter.noise(p * [1, .22, 1], f, seed) - .5) if kit.near else 0


def body(kit, low, loose, seed, vee=1.262):
    """The bodice, from `low` up to the neck, open in a V before."""
    k, T = kit.k, kit.trunk
    rows, cols = kit.pick((18, 40), (7, 14), (4, 8))
    phi = np.arange(cols) * 2 * np.pi / cols
    s0 = np.array([float(s_at(kit, low * k, a)) for a in phi]) if kit.near else s_at(kit, np.full(cols, low * k), phi)
    t = np.linspace(0, 1, rows)[:, None]
    S, P = s0[None] + (neckline(kit, phi)[None] - s0[None]) * t, np.tile(phi, (rows, 1))
    p0 = surface(kit, S, P, 0)
    n = T.normal(S, P)
    drape = .0075 * (.5 + .5 * np.cos(p0[..., 2] * 88 + (p0[..., 1] - 1.2) * 34 * np.sign(p0[..., 2]) + 5 * tatter.noise(p0.reshape(-1, 3), 5, seed).reshape(P.shape))) * (1 - smooth(.55, .95, t)) if kit.near else 0 * P
    p0 = p0 + n * drape[..., None]
    p = p0 + n * ((loose * (1 - .72 * smooth(.62, 1.0, t)))[..., None] if np.ndim(loose) == 0 else loose[..., None]) + n * np.asarray(fold(kit, p0.reshape(-1, 3), 17, .016, seed)).reshape(rows, cols, 1) * (1 - .8 * smooth(.7, 1, t))[..., None] if kit.near else p0 + n * (loose + .004)
    # (closed up to the neck, under the collar)
    x0, rx, rz = bare(kit)
    neck = np.stack([x0 + (rx + .007) * np.cos(phi), np.maximum(p[-1][:, 1] + .008, (1.462 - .02 * np.cos(phi)) * k), (rz + .007) * np.sin(phi)], 1)
    q = np.array([.5, 1.0])[:, None, None]
    p = np.concatenate([p, p[-1][None] * (1 - q) + neck[None] * q])
    n = np.concatenate([n, np.repeat(unit(n[-1] + [0, .6, 0])[None], 2, 0)])
    rows += 2
    m = face_out(sheet(p.reshape(-1, 3), rows, cols, T.weigh(p.reshape(-1, 3), kit.bones), CLOTH, wrap=True), n.reshape(-1, 3))
    # (cut off where the sleeve is set in: it lies over the shoulder)
    m, _ = clip(m, armhole(kit, m.v), 0.0)
    return m


def v_open(kit, p, vee):
    """Metres outside the open V at the throat (under 0 in it)."""
    k = kit.k
    a = np.abs(np.arctan2(p[:, 2], p[:, 0] - kit.trunk.x0))
    top = 1.425
    line = (vee + (top - vee) * np.clip(a / .82, 0, 1.4)) * k
    return np.where(a < 1.25, (line - p[:, 1]) * .75, 1.0)


def collar(kit, vee, foot, out, zone, wide, seed, both=True):
    """The straight collar band: round the nape, down over both breasts; the left one across the right and on to his right side (`foot`: azimuth and height of its end)."""
    k, T = kit.k, kit.trunk
    n = kit.pick(25, 9, 5)
    parts = []
    for side in (1, -1):
        keys = [(-.0, (np.pi, 1.452)), (.22, (side * 2.0, 1.462)), (.42, (side * 1.02, 1.435)), (.72, (side * .02, vee))]
        keys += [(1.0, (-foot[0], foot[1]))] if side > 0 else [(1.0, (side * -.20, vee - .05))]
        t = np.linspace(0, 1, n)
        a = keyed([(q, x[0] if q else side * np.pi) for q, x in keys], t)
        y = keyed([(q, x[1]) for q, x in keys], t, True) * k
        s = np.minimum(s_at(kit, y, a), neckline(kit, a) + .004)
        c = surface(kit, s, a, out + (.0045 if side > 0 else 0))
        nn = T.normal(s, a)
        c[:, 1] = np.where(np.abs(a) > .95, np.maximum(c[:, 1], y), c[:, 1])
        # (round the neck it lies on the neck, not on the shoulders)
        x0, rx, rz = bare(kit)
        g = np.arctan2(c[:, 2] / rz, (c[:, 0] - x0) / rx)
        on = np.stack([x0 + (rx + .011 + out * .5) * np.cos(g), c[:, 1], (rz + .011 + out * .5) * np.sin(g)], 1)
        far = np.hypot(c[:, 0] - x0, c[:, 2]) > np.hypot(on[:, 0] - x0, on[:, 2])
        share = (smooth(.45, 1.15, np.abs(a)) * far)[:, None]
        c = c + (on - c) * share
        nn = unit(nn + (unit((on - [x0, 0, 0]) * [1, 0, 1]) + [0, .55, 0] - nn) * share)
        way = unit(np.gradient(c, axis=0))
        across = unit(np.cross(nn, way))
        q = np.linspace(-1, 1, kit.pick(5, 2, 2))
        G = c[:, None] + across[:, None] * (q[None, :, None] * wide * k / 2) + nn[:, None] * (.0022 * (1 - q[None, :, None] ** 2))
        W = np.repeat(T.weigh(c, kit.bones), len(q), 0)
        parts.append(face_out(sheet(G.reshape(-1, 3), n, len(q), W, zone), np.repeat(nn, len(q), 0)))
        if kit.near:                   # (its other side, seen across the open neck)
            b = parts[-1].copy(parts[-1].v - np.repeat(nn, len(q), 0) * .002)
            b.f, b.side = b.f[:, ::-1].copy(), np.ones(len(b.f), int)
            parts.append(b)
        if kit.near and both:
            for e in (0, -1):
                parts.append(tube(G[:, e] + nn * .0006, .0016, T.weigh(c, kit.bones), WORN, 3, up=nn))
    return parts


def bow(kit, at, tails, seed, hang_at=None):
    """The jacket's ties on the breast: one loop, two long flat tails."""
    if kit.far:
        return []
    k, T = kit.k, kit.trunk
    a0, y0 = at
    c = surface(kit, s_at(kit, y0 * k, a0), a0, .024)
    w = T.weigh(c[None], kit.bones)[0]
    n = T.normal(s_at(kit, np.array([y0 * k]), np.array([a0])), np.array([a0]))[0]
    si = unit(np.cross([0, 1.0, 0], n))
    parts = [ball(c, .0150, w, LIGHT, *kit.pick((8, 5), (5, 3), (4, 3)), (.8, 1.0, 1.1))]
    # the loop, to his left
    q = np.linspace(0, 1, 14)
    path = c + si * (.074 * np.sin(np.pi * q))[:, None] + np.array([0, 1.0, 0]) * (.015 * np.sin(2 * np.pi * q) - .010 * np.sin(np.pi * q))[:, None] + n * (.005 + .006 * np.sin(np.pi * q))[:, None]
    if kit.near:
        parts.append(tube(path, .0165, np.tile(w, (14, 1)), LIGHT, 6, squash=.30, up=np.tile(np.array([0, 1.0, 0]) * .9 + n * .2, (14, 1))))
    for i, long in enumerate(tails):
        rows, cols = kit.pick((18, 5), (6, 2), (2, 2))
        t = np.linspace(0, 1, rows)
        y = (y0 - long * t) * k
        a = a0 + (.05 if i else -.06) * (1 + 1.2 * t)
        lowest = np.maximum(y, .97 * k)
        s = s_at(kit, lowest, a)
        mid = surface(kit, s, a, .026 + .012 * smooth(0, .3, t))
        ring = hang_at(y, a) if hang_at else skirt.ring(kit, y, a, .034)[0]
        f = smooth(1.02 * k, .94 * k, y)[:, None]
        mid = mid * (1 - f) + ring * f
        mid[:, 1] = y
        nn = np.tile(n, (rows, 1))
        u = np.linspace(-1, 1, cols)
        half = (.017 + .014 * smooth(0, .3, t)) * k
        G = mid[:, None] + si * (half[:, None] * u[None])[..., None] + n * (.0045 * np.sin(u[None] * 2.6 + 5 * t[:, None] + i))[..., None]
        W = kit_weigh(kit, G.reshape(-1, 3), np.repeat(a, cols))
        m = face_out(sheet(G.reshape(-1, 3), rows, cols, W, LIGHT, sway=np.repeat(t, cols)), np.repeat(nn, cols, 0))
        parts += [m] if not kit.near else tatter.torn(m, lambda q, i=i, long=long: tatter.hem(q, (y0 - long + .02) * k, .05, .02, seed + i), seed=seed + i, band=.005, inside=1, threads=.6)
    return parts


def kit_weigh(kit, p, phi):
    """With the trunk above the waist, with the hung panels below it."""
    p = np.asarray(p, float).reshape(-1, 3)
    a = np.zeros((len(p), kit.bones))
    w = kit.trunk.weigh(p, kit.bones)
    a[:, :w.shape[1]] = w
    b = jacket.weigh(kit, p, np.asarray(phi).ravel())
    b = np.pad(b, ((0, 0), (0, kit.bones - b.shape[1])))
    t = smooth(1.03 * kit.k, .96 * kit.k, p[:, 1])[:, None]
    return four(a * (1 - t) + b * t)


def fall(kit, top, foot, out, pleats, seed, high=False, belt=None, fine=(19, 60)):
    """What hangs from the waist (or, `high`, from under the breast) to `foot`: full, in folds that deepen to the hem."""
    k = kit.k
    rows, cols = kit.pick(fine, (6, 16), (3, 9))
    phi = np.arange(cols) * 2 * np.pi / cols
    y = np.linspace(top, foot, rows) * k
    Y, A = np.meshgrid(y, phi, indexing='ij')
    low = smooth(top * k, (foot + .10) * k, Y)
    g, n = skirt.ring(kit, Y, A, out[0] + (out[1] - out[0]) * low)
    if high:
        # (straight from where it is tied down to the hips' widest: no waist in it)
        x0 = kit.trunk.x0
        rad = lambda q: np.hypot(q[..., 0] - x0, q[..., 2])
        up = rad(surface(kit, s_at(kit, np.full(cols, top * k), phi), phi, .012))[None]
        hip = rad(skirt.ring(kit, np.full(cols, .86 * k), phi, out[0] + .012)[0])[None]
        t = np.clip((top * k - Y) / ((top - .86) * k), 0, 1)
        line = up * (1 - t) + hip * t
        own = rad(surface(kit, s_at(kit, np.maximum(Y, .97 * k), A), A, .006))
        rr = np.where(Y > .86 * k, np.maximum(line, own * .93), np.maximum(rad(g), hip * (1 - .0 * t)))
        if belt:
            # (a cord round the waist: the cloth drawn in under it, hanging over it above)
            at = belt * k
            b = rad(surface(kit, s_at(kit, np.full(cols, max(at, .97 * k)), phi), phi, .010))[None]
            drawn = np.exp(-((Y - at) / (.045 * k)) ** 2)
            rr = rr + (np.minimum(rr, b) - rr) * drawn + .013 * np.exp(-((Y - at - .052 * k) / (.026 * k)) ** 2) * (1 + .5 * np.sin(5 * A + seed))
        g = np.stack([x0 + rr * np.cos(A), Y, rr * np.sin(A)], -1)
    if kit.near:
        wander = A + .10 * np.sin(3 * A + seed) + .05 * np.sin(Y * 9 + 5 * A)
        soft = .5 + .5 * np.cos(wander * pleats)
        ridge = (1 - np.abs(np.sin(wander * pleats / 2))) ** 1.5 - .36 if not belt else soft ** 1.4 - .42
        deep = (.0055 if high else .001) + (.028 if high else .026) * low
        if belt:
            # (gathered: many small folds at the cord, every second or third running on down and growing, the rest dying out; shallow ones above it)
            down = np.clip((belt * k - Y) / ((belt - foot) * k), 0, 1)
            few = (.5 + .5 * np.cos(wander * pleats / 2 + 1.3 * tatter.noise(np.stack([np.cos(A), Y * .6, np.sin(A)], -1).reshape(-1, 3), 2.2, seed).reshape(A.shape))) ** 1.3 - .43
            t_ = smooth(.10, .55, down)
            ridge = ridge * (1 - t_) + few * t_
            deep = np.where(Y > belt * k, .009 * np.exp(-(Y - belt * k) / (.075 * k)) + .003, .010 + .034 * smooth(0, .8, down))
        g = g + n * (ridge * deep)[..., None] + n * np.asarray(fold(kit, g.reshape(-1, 3), 8, .022, seed)).reshape(rows, cols, 1) * low[..., None]
    p = g.reshape(-1, 3)
    return face_out(sheet(p, rows, cols, kit_weigh(kit, p, A), CLOTH, wrap=True, sway=skirt.sway_at(kit, p[:, 1])), n.reshape(-1, 3))


def sleeve(kit, t, wide, end, seed, cuts):
    """Set in at the shoulder, cut wide and straight; its mouth burnt ragged."""
    bare(kit)
    k, U, F = kit.k, kit.of(t + 'UpperArm'), kit.of(t + 'Forearm')
    cols = kit.pick(17, 7, 5)
    az = np.arange(cols) * 2 * np.pi / cols
    along = np.concatenate([np.linspace(-.055 * k, U.length - .008, kit.pick(10, 3, 2)), U.length + np.linspace(.008, end * k, kit.pick(10, 3, 2))])
    out = 1 if t == 'l' else -1
    g = []
    for y in along:
        L, at = (U, y) if y < U.length else (F, y - U.length)
        q = np.full(cols, at)
        r = L.radius(q, az, wide=.012)
        near = float(np.exp(-((y - U.length) / (.05 * k)) ** 2)) * .5
        other = np.mean((F if L is U else U).radius(np.full(cols, .02 if L is U else U.length - .02), az, wide=.02))
        r = r * (1 - near) + other * near
        r = r * .55 + r.mean() * .45 + .011 + .007 * smooth(.09, .02, y / k) + wide * smooth(.0, U.length + .10 * k, y) + (.002 * k * smooth(.07, -.03, y / k) - .013 * k * smooth(.09, .0, y / k)) * np.where(np.sin(az) * out > 0, np.abs(np.sin(az)), 0) - .010 * k * smooth(.09, .0, y / k) * np.clip(-np.sin(az) * out, 0, 1)
        g.append(L.world(q, az, r))
    g = np.array(g)
    way = unit(g - g.mean(1, keepdims=True))
    W = weigh_sleeve(kit, t, along, cols)
    g, way, W, along = jacket.crowned(kit, t, g, way, W, along, np.clip(-np.sin(az) * out, 0, 1))
    p = g.reshape(-1, 3)
    p = p + way.reshape(-1, 3) * np.asarray(fold(kit, p, 24, .012 + wide * .35, seed)).reshape(-1, 1) * np.repeat(smooth(.0, .10, along), cols)[:, None] if kit.near else p
    # (its shoulder slopes with the bones: no square point)
    S = U.frame[:3, 3]
    off = np.clip(np.abs(p[:, 2]) - abs(S[2]) + .012 * k, 0, .06 * k) * smooth(S[1] - .06 * k, S[1], p[:, 1])
    p = p - np.array([0, 1.0, 0]) * (off * .18)[:, None]
    m = face_out(sheet(p, len(along), cols, W, CLOTH, wrap=True), way.reshape(-1, 3))
    # (on so narrow a man a corner of the crown finds no shoulder to go under, and runs to the breast: off with it)
    m = m.keep(np.abs(m.v[m.f][:, :, 2]).min(1) > .40 * abs(U.frame[2, 3]))
    if not kit.near:
        return [m]
    E, W_, S_ = F.frame[:3, 3], F.frame[:3, 1], U.frame[:3, 3]
    at = [(F.world(np.array([c[0] - U.length]), np.array([c[1]]), F.radius(np.array([c[0] - U.length]), np.array([c[1]]), wide=.02) + wide)[0] if c[0] > U.length
           else U.world(np.array([c[0]]), np.array([c[1]]), U.radius(np.array([c[0]]), np.array([c[1]]), wide=.02) + .02)[0], c[2], c[3]) for c in cuts]

    def rule(q):
        d = (q - E) @ W_                      # (down the forearm)
        q2 = np.stack([q[:, 0], q[:, 1] * .3, q[:, 2]], 1)
        mouth = end * k - d - .060 * tatter.noise(q2, 11, seed) ** 1.5 - .040 * np.clip(.4 - np.abs(tatter.noise(q2, 26, seed + 4) * 2 - 1), 0, 1) / .4 - .010 * tatter.rough(q, seed)
        return tatter.least(np.where(d > 0, mouth, 1.0), tatter.holes(q, at, seed)) if at else np.where(d > 0, mouth, 1.0)
    return tatter.torn(m, rule, seed=seed, fine=(.032, 1), inside=.010, curl=.012)


def on_body(kit, a, y, out=.012):
    return surface(kit, s_at(kit, np.array([y * kit.k]), np.array([a])), np.array([a]), out)[0]


def shirt(kit, low=.97, vee=1.262):
    """What shows in the holes and at the throat: a plain grey under-jacket."""
    k, T = kit.k, kit.trunk
    rows, cols = kit.pick((9, 24), (4, 10), (3, 7))
    phi = np.arange(cols) * 2 * np.pi / cols
    s0 = s_at(kit, np.full(cols, low * k), phi)
    t = np.linspace(0, 1, rows)[:, None]
    S, P = s0[None] + (neckline(kit, phi)[None] - .030 - s0[None]) * t, np.tile(phi, (rows, 1))
    p = surface(kit, S, P, -.0035).reshape(-1, 3)
    m = face_out(sheet(p, rows, cols, T.weigh(p, kit.bones), UNDER, wrap=True), T.normal(S, P).reshape(-1, 3))
    if kit.near:
        m, _ = clip(m, np.minimum(v_open(kit, m.v, vee + .040), armhole(kit, m.v) + .018), 0.0)
    return [m]


def on_skirt(kit, m, spots):
    ph = np.arctan2(m.v[:, 2], m.v[:, 0] - kit.trunk.x0)
    return [(m.v[np.argmin(np.abs(ph - a) * .2 + np.abs(m.v[:, 1] - y * kit.k))], w, h) for a, y, w, h in spots]


def line(kit, p, n, W, r=.0017):
    """A seam, worn pale."""
    return [tube(p + n * .0008, r, W, WORN, 3, up=n)] if kit.near else []


def on_fall(kit, F, y, a):
    """The places on a hung sheet nearest to heights and azimuths round him, and their ways out and weights."""
    v, n = F.v, F.normals()[0]
    ph = np.arctan2(v[:, 2], v[:, 0] - kit.trunk.x0)
    d = np.abs((ph[None] - np.asarray(a)[:, None] + np.pi) % (2 * np.pi) - np.pi) * .22 + np.abs(v[:, 1][None] - np.asarray(y)[:, None])
    near = np.argsort(d, 1)[:, :4]
    w = 1 / (np.take_along_axis(d, near, 1) + 1e-3)
    w /= w.sum(1, keepdims=True)
    mix = lambda x: (x[near] * w[..., None]).sum(1)
    p = mix(v)
    p[:, 1] = y
    return p, unit(mix(n)), mix(F.W)


def cord(kit, y, F, turns, r, seed, tails=()):
    """A cord belt lying on a hung sheet `F`, `turns` times round, its ends hanging."""
    if not kit.near:
        a = np.linspace(0, 2 * np.pi, kit.pick(1, 9, 1))
        return []
    out = []
    for j in range(turns):
        a = np.linspace(0, 2 * np.pi, 33)
        yy = y * kit.k + (j - (turns - 1) / 2) * r * 1.9 + .004 * np.sin(2 * a + j + seed)
        p, n, W = on_fall(kit, F, yy, (a + np.pi) % (2 * np.pi) - np.pi)
        p = p + n * r * .8
        p[-1], n[-1], W[-1] = p[0], n[0], W[0]
        out.append(tube(p, r, W, LIGHT, 5, up=n))
    for a0, long in tails:
        t = np.linspace(0, 1, 8)
        yy = y * kit.k - long * kit.k * t
        p, n, W = on_fall(kit, F, yy, a0 + .10 * t * np.sin(5 * t + seed))
        out.append(tube(p + n * (r + .004), r * (1 - .25 * t), W, LIGHT, 5, up=n, sway=t * .8))
    p, n, W = on_fall(kit, F, np.full(1, y * kit.k), np.full(1, tails[0][0] if tails else 0.0))
    out.append(ball(p[0] + n[0] * r * 2, r * 2.1, W[0], LIGHT, 7, 5, (1, .9, 1)))
    return out


def trousers(kit, t, baggy=1.0):
    """Wide trousers of the time, tied under the knee with a band; from there to the ankle the leg is wound in cloth, and the sock goes into the straw shoe (the shoes are the game's)."""
    k, H, S = kit.k, kit.of(t + 'Thigh'), bare_shin(kit, t)
    cols = kit.pick(16, 6, 4)
    az = np.arange(cols) * 2 * np.pi / cols
    tie = .36 * S.length
    parts = []
    # wide leg, over the band
    along = np.concatenate([np.linspace(.02, H.length - .02, kit.pick(6, 3, 2)), H.length + np.linspace(.03, tie + .012, kit.pick(6, 2, 1))])
    G, W = [], []
    for y in along:
        L, at, bone = (H, y, 'Thigh') if y < H.length else (S, y - H.length, 'Shin')
        rr = L.radius(np.full(cols, at), az, wide=.02)
        rr = rr * .4 + rr.mean() * .6
        full = .020 + .030 * baggy * smooth(.05, H.length, y)
        end = smooth(H.length + tie - .035, H.length + tie + .012, y)
        rr = (rr + full) * (1 - end) + (rr + .010) * end + .010 * baggy * np.exp(-((y - H.length - tie + .045) / .028) ** 2)
        if kit.near:
            rr = rr + (.004 + .009 * smooth(H.length * .3, H.length + tie, y)) * (np.cos(5 * az + 2.4 * np.sin(y * 9) + (t == 'l')) + .6 * np.cos(8 * az + y * 21))
        G.append(L.world(np.full(cols, at), az, rr))
        s_ = float(smooth(H.length - .06, H.length + .06, y))
        W.append(np.tile(weights(1, {t + 'Thigh': 1 - s_, t + 'Shin': s_}, kit.bones), (cols, 1)))
    G = np.array(G)
    way = unit(G - G.mean(1, keepdims=True))
    parts.append(face_out(sheet(G.reshape(-1, 3), len(along), cols, np.concatenate(W), CLOTH, wrap=True), way.reshape(-1, 3)))
    if kit.far:
        return parts
    # wound cloth from the band to the ankle, each turn's lower edge over the next
    n = kit.pick(15, 4, 2)
    y = np.linspace(tie - .005, .985 * S.length, n)
    G = []
    for i, q in enumerate(y):
        rr = S.radius(np.full(cols, min(q, S.length * .97)), az, wide=.02)
        lap = .0032 * ((i % 3) / 2.0) if kit.near else 0
        G.append(S.world(np.full(cols, q) + (.010 * np.sin(az + 1.0) if kit.near else 0), az, rr * .6 + rr.mean() * .4 + .0065 + lap))
    G = np.array(G)
    way = unit(G - G.mean(1, keepdims=True))
    parts.append(face_out(sheet(G.reshape(-1, 3), n, cols, weights(n * cols, {t + 'Shin': 1}, kit.bones), UNDER, wrap=True), way.reshape(-1, 3)))
    if kit.near:
        for q, a0 in ((tie, 0), (tie + .012, 1)):
            rr = S.radius(np.full(17, q), np.linspace(0, 2 * np.pi, 17), wide=.02).mean() + .0135
            c = S.world(np.full(17, q), np.linspace(0, 2 * np.pi, 17), np.full(17, rr))
            parts.append(tube(c, .0042, weights(17, {t + 'Shin': 1}, kit.bones), LIGHT, 4))
        out = 1 if t == 'l' else -1
        for j, a in enumerate((out * 1.0, out * 1.25)):
            c = S.world(np.full(5, tie) + np.linspace(0, .10 - .02 * j, 5), np.full(5, a) + np.linspace(0, .15 - .4 * j, 5), np.full(5, rr) + [.004, .012, .010, .008, .009])
            parts.append(tube(c, [.006, .006, .0065, .006, .004], weights(5, {t + 'Shin': 1}, kit.bones), LIGHT, 4, squash=.35, sway=np.linspace(0, .6, 5)))
    return parts


def bare_shin(kit, t):
    if t + 'Shin' not in kit.limb:
        kit.limb[t + 'Shin'] = Limb(kit.body, t + 'Shin', under=('skin',))
        kit.limb[t + 'Thigh'] = Limb(kit.body, t + 'Thigh', under=('skin',), least=.5)
    return kit.limb[t + 'Shin']


def bundle(kit, t):
    """What was saved, knotted in a cloth and hung over his forearm: it hangs from there on a hinge of its own, whatever the arm does."""
    if kit.far:
        return []
    k, F = kit.k, kit.of(t + 'Forearm')
    L = .46 * kit.body.lengths['elbowToWrist']
    at = F.world(np.array([L]), np.array([0.0]), np.array([0.0]))[0]
    h = Hinge('bundle.1', t + 'Forearm', at, np.array([0, -1.0, 0]), .30 * k)
    kit.bone(h)
    w = np.zeros(kit.bones)
    w[h.index] = 1
    c = at - [0, .215 * k, 0]
    rows, cols = kit.pick((13, 22), (5, 8), (2, 3))
    v = np.linspace(0, 1, rows)
    a = np.arange(cols) * 2 * np.pi / cols
    V, A = np.meshgrid(v, a, indexing='ij')
    out = np.sin(np.pi * V ** .72) ** .62                                    # (round below, drawn together to the knot above)
    # (V 0 the knot, 1 the bottom: heavy things sagging low in it, corners of a box pushing out, the cloth drawn in folds to the knot)
    out = np.sin(np.pi * np.clip(V, 0, 1) ** 1.55) ** .75 * (1 + .10 * V)
    r = (.098 * out + .013) * k * (1 + (.17 * np.cos(5 * A + 1) + .12 * np.cos(9 * A)) * np.exp(-((V - .22) / .20) ** 2) + .13 * np.cos(3 * A + .6) * np.exp(-((V - .68) / .22) ** 2))
    p = np.stack([c[0] + r * np.cos(A) + .012 * k * V, c[1] + (.120 - .250 * V) * k, c[2] + r * .72 * np.sin(A)], -1).reshape(-1, 3)
    if kit.near:
        p = p + unit((p - c) * [1, .4, 1]) * (.030 * (tatter.noise(p, 17, 77) - .5) * np.repeat(np.clip(V[:, 0] * 3, 0, 1), cols))[:, None]
    n = unit(p - c)
    parts = [face_out(sheet(p, rows, cols, np.tile(w, (len(p), 1)), UNDER, wrap=True), n)]
    if kit.near:
        top = c + [0, .118 * k, 0]
        parts.append(ball(top, .020 * k, w, UNDER, 8, 6, (1.2, .9, 1)))
        for j, (x, z) in enumerate(((1, .3), (-.8, -.6))):
            q = np.linspace(0, 1, 5)
            e = top + np.stack([x * .062 * q, .030 * np.sin(2.6 * q) - .030 * q, z * .062 * q], 1) * k
            parts.append(tube(e, np.array([.012, .020, .022, .017, .004]) * k, np.tile(w, (5, 1)), UNDER, 5, squash=.35, sway=q * .5))
    # the loop over the arm
    q = np.linspace(-1, 1, kit.pick(13, 5, 2))
    R = float(F.radius(np.full(8, L), np.arange(8) * np.pi / 4, wide=.02).mean()) + .020
    side = np.array([1.0, 0, 0])
    loop = at + side * (R * np.sin(q * np.pi * .5) * np.where(np.abs(q) < 1, 1, 1))[:, None] + np.array([0, 1.0, 0]) * (np.cos(q * np.pi * .5) * R)[:, None]
    ends = c + [0, .118 * k, 0]
    path = np.concatenate([[ends + side * .004], loop, [ends - side * .004]])
    parts.append(tube(path, .0125 * k, np.tile(w, (len(path), 1)), UNDER, kit.pick(5, 4, 3), squash=.45))
    return parts


def strays(kit, places, seed, grey=0.0):
    """Hair come loose from the knot or the braid: thin locks, each its own way. `places`: (azimuths, how many, from, longest), of the head's own radius."""
    if not kit.near:
        return []
    rng = np.random.default_rng(seed)
    b, r = kit.body, kit.body.head_r
    o, w = b.bind[B['head']][:3, 3], weights(1, {'head': 1}, kit.bones)[0]
    out = []
    for (a0, a1), n, y0, long in places:
        for _ in range(n):
            a = rng.uniform(a0, a1) * rng.choice([-1, 1])
            way, L = np.array([np.cos(a), 0, np.sin(a)]), long * rng.uniform(.45, 1)
            at = o + r * np.array([.98 * way[0], y0 + rng.uniform(-.10, .10), .80 * way[2]])
            t = np.linspace(0, 1, 4)
            bend = rng.normal(0, .10, 2)
            p = at + way * (r * (.10 * np.sin(np.pi * t * .8) + bend[0] * t ** 2))[:, None] + np.cross(way, [0, 1.0, 0]) * (r * bend[1] * t ** 2)[:, None] - np.array([0, 1.0, 0]) * (L * t)[:, None]
            out.append(tube(p, r * np.array([.013, .017, .011, .002]) * rng.uniform(.6, 1.3), np.tile(w, (4, 1)), GREY if rng.random() < grey else HAIR, 3, squash=.5, up=np.tile(way, (4, 1))))
    return out


def father(kit):
    """The long coat (dopo): straight from the breast to the shins, open down his right side where its front is lapped over; another, shorter, under it."""
    k, parts = kit.k, {}
    m = body(kit, 1.185, .013, 1)
    F = fall(kit, 1.215, .285, (-.014, .002), 22, 2, True, belt=1.045, fine=(20, 84))
    U = fall(kit, .90, .385, (-.030, -.012), 7, 3, fine=(12, 44))
    U.zone[:] = UNDER
    if kit.near:
        hol = [(on_body(kit, a, y), w, h) for a, y, w, h in ((.95, 1.385, .026, .024), (1.35, 1.36, .012, .034), (-.62, 1.345, .010, .030), (-1.25, 1.395, .030, .016), (-1.0, 1.30, .012, .030), (2.5, 1.33, .032, .015), (-2.3, 1.27, .011, .034), (.30, 1.19, .008, .026))]
        coat = tatter.torn(m, lambda q: tatter.least(v_open(kit, q, 1.232) + .02, tatter.holes(q, hol, 5)), seed=5, threads=.8, fine=(.026, 1), inside=.02, curl=.011)
        g = on_skirt(kit, F, ((.55, 1.06, .009, .030), (.5, .62, .014, .060), (-.75, .74, .010, .040), (-.25, .50, .018, .065), (2.6, .57, .024, .065), (-2.4, .88, .014, .042), (1.6, .52, .018, .060)))

        def lap(q):                    # (the lapped front's edge falls open from the thigh down)
            a = np.arctan2(q[:, 2], q[:, 0] - kit.trunk.x0)
            return np.where(q[:, 1] < .80 * k, np.abs(a + .95) * .20 - .045 * smooth(.80 * k, .35 * k, q[:, 1]), 1.0)
        hang_ = tatter.torn(F, lambda q: tatter.least(tatter.hem(q, .318 * k, .230 * k, .055, 8), tatter.holes(q, g, 9), lap(q)), seed=9, long=.045, threads=.55, fine=(.036, 1), inside=.008, curl=.022)
        y = np.linspace(1.10, .44, 18) * k
        p, n, W = on_fall(kit, F, y, np.full(18, -.86))
        hang_ += line(kit, p, n, W, .0022)
        for a in (1.55, 3.10, -1.75):
            p, n, W = on_fall(kit, F, np.linspace(1.15, .50, 14) * k, np.full(14, a))
            hang_ += line(kit, p, n, W, .0013)
        under = tatter.torn(U, lambda q: tatter.hem(q, .400 * k, .06 * k, .06, 13), seed=13, threads=.5, inside=0, both=0, fine=(.024, 1))
    else:
        coat, hang_, under = [m], [F], [U] if kit.crowd else []
    parts['coat'] = coat + shirt(kit, 1.0, 1.232)
    parts['coat.skirt'] = hang_ + under
    parts['collar'] = collar(kit, 1.232, (.95, 1.085), .0165, LIGHT, .052, 3) + collar(kit, 1.292, (.10, 1.235), .0095, UNDER, .034, 4, False)
    parts['ties'] = bow(kit, (-.36, 1.150), (.44, .35), 12, lambda y, a: on_fall(kit, F, y, a)[0] + on_fall(kit, F, y, a)[1] * .016)
    parts['belt'] = cord(kit, 1.045, F, 2, .0065, 3, ((.30, .34), (.38, .27)))
    parts['trousers'] = [q for t in 'lr' for q in trousers(kit, t)]
    parts['bundle'] = bundle(kit, 'l')
    parts['strays'] = strays(kit, (((.7, 1.5), 9, .45, .115), ((1.6, 3.0), 12, -.35, .075), ((.1, .6), 4, .78, .07)), 61, .5)
    parts['sleeves'] = [q for t in 'lr' for q in sleeve(kit, t, .021, .215, 20 + (t == 'l'), ((.03, .9 if t == 'l' else -1.3, .024, .034), (.10, 1.9 if t == 'l' else -2.2, .015, .050), (.19, .5 if t == 'l' else -.4, .012, .048), (.31, .8, .024, .050), (.42, 2.2, .026, .024), (.37, -1.6, .014, .046)))]
    return {n: Mesh.join(v) for n, v in parts.items() if v}


def daughter(kit):
    """The short jacket (jeogori), ending high; under it the skirt's pleated band, and the skirt (chima) to the ankles. Torn at the hem alone, no higher than the calf: she is a grown woman, and decently covered."""
    k, parts = kit.k, {}
    m = body(kit, 1.150, .015, 41, 1.318)
    C = fall(kit, 1.085, .110, (-.014, .014), 26, 42, True)
    if kit.near:
        hol = [(on_body(kit, 2.4, 1.33, .010), .016, .009)]
        top = tatter.torn(m, lambda q: tatter.least(v_open(kit, q, 1.318) + .02, tatter.hem(q, 1.158 * k, .020, .035, 43), tatter.holes(q, hol, 44)), seed=44, threads=.7, fine=(.017, 1), inside=.03)
        g = on_skirt(kit, C, ((.7, .35, .012, .045), (-.5, .30, .015, .040), (2.7, .38, .017, .045)))
        skirt_ = tatter.torn(C, lambda q: tatter.least(tatter.hem(q, .130 * k, .130 * k, .05, 45), tatter.holes(q, g, 46)), seed=46, long=.038, threads=.8, fine=(.024, 1), inside=.03, curl=.014)
    else:
        top, skirt_ = [m], [C]
    # the band the skirt hangs from, in small upright pleats
    rows, cols = kit.pick((4, 128), (2, 14), (2, 8))
    phi = np.arange(cols) * 2 * np.pi / cols
    Y, A = np.meshgrid(np.linspace(1.205, 1.078, rows) * k, phi, indexing='ij')
    s_ = s_at(kit, Y, A)
    p = surface(kit, s_, A, .0055 - .007 * smooth(1.135 * k, 1.165 * k, Y))
    n = np.stack([np.cos(A), 0 * A, np.sin(A)], -1)
    p = p + n * (.0045 * (np.arange(cols) % 4 < 2) if kit.near else 0 * A)[..., None]
    band = face_out(sheet(p.reshape(-1, 3), rows, cols, kit.trunk.weigh(p.reshape(-1, 3), kit.bones), LIGHT, wrap=True), n.reshape(-1, 3))
    skirt_ = skirt_ + [band]
    if kit.near:
        skirt_ += line(kit, p[-1] + n[-1] * .004, n[-1], kit.trunk.weigh(p[-1], kit.bones), .0022)
    parts['jacket'] = top + shirt(kit, 1.16, 1.318)
    parts['chima'] = skirt_
    parts['collar'] = collar(kit, 1.318, (.62, 1.185), .0195, LIGHT, .046, 47) + collar(kit, 1.352, (.10, 1.30), .0125, UNDER, .032, 48, False)
    parts['ties'] = bow(kit, (-.20, 1.215), (.62, .53), 49, lambda y, a: on_fall(kit, C, np.minimum(y, 1.08 * k), a)[0] * [1, 0, 1] + np.stack([0 * y, y, 0 * y], 1) + on_fall(kit, C, y, a)[1] * .012)
    parts['trousers'] = [q for t in 'lr' for q in trousers(kit, t, .5)]
    parts['strays'] = strays(kit, (((.75, 1.4), 14, .55, .17), ((1.5, 2.8), 12, -.30, .10)), 62)
    parts['sleeves'] = [q for t in 'lr' for q in sleeve(kit, t, .015, .222, 50 + (t == 'l'), ((.36, .9, .007, .026),))]
    return {n: Mesh.join(v) for n, v in parts.items() if v}


def soot(kit, p):
    """How black a place is with soot, 0 to 1 (baked in the file): from the hem up, at elbows and shoulders, in broad smears between."""
    k, B_ = kit.k, kit.body.bind
    d = np.maximum(.25, 1 - smooth(.02, .55 * k, p[:, 1]))
    for bone in ('lForearm', 'rForearm', 'lUpperArm', 'rUpperArm'):
        d = np.maximum(d, np.exp(-(np.linalg.norm(p - B_[B[bone]][:3, 3], axis=1) / .085) ** 2))
    return np.clip(d * (.45 + 1.0 * tatter.noise(p, 8, 1)) + .35 * (tatter.noise(p, 31, 2) - .5), 0, 1)
