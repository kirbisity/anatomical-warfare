"""Joseon townspeople after the fire (The Last Night; the owner's picture pyongyang-night 01): a scholar's long coat, and a grown woman's short jacket over a skirt to the ankles. Hemp, black with soot, torn and
scorched at hems and sleeves (common/tatter.py); a plain grey collar inside; the left side over the right, tied in a bow on the breast. Built on the Ming body's kit: its hung panels' hinges carry the skirts."""
import numpy as np
import jacket
import skirt
import tatter
from bodyline import s_at, surface
from coat import armhole, neckline
from core import B, Mesh, keyed, smooth, unit, weights
from drape import four
from limbs import weigh_sleeve
from shapes import ball, clip, face_out, sheet, tube

r_ = np.radians
CLOTH, UNDER, CHAR = 'sooted', 'sooted_light', 'charred'


def fold(kit, p, f, deep, seed):
    return deep * (tatter.noise(p * [1, .22, 1], f, seed) - .5) if kit.near else 0


def body(kit, low, loose, seed, vee=1.262):
    """The bodice, from `low` up to the neck, open in a V before."""
    k, T = kit.k, kit.trunk
    rows, cols = kit.pick((30, 66), (7, 14), (4, 8))
    phi = np.arange(cols) * 2 * np.pi / cols
    s0 = np.array([float(s_at(kit, low * k, a)) for a in phi]) if kit.near else s_at(kit, np.full(cols, low * k), phi)
    t = np.linspace(0, 1, rows)[:, None]
    S, P = s0[None] + (neckline(kit, phi)[None] - s0[None]) * t, np.tile(phi, (rows, 1))
    p0 = surface(kit, S, P, 0)
    n = T.normal(S, P)
    p = p0 + n * ((loose * (1 - .72 * smooth(.62, 1.0, t)))[..., None] if np.ndim(loose) == 0 else loose[..., None]) + n * np.asarray(fold(kit, p0.reshape(-1, 3), 17, .013, seed)).reshape(rows, cols, 1) * (1 - .8 * smooth(.7, 1, t))[..., None] if kit.near else p0 + n * (loose + .004)
    m = face_out(sheet(p.reshape(-1, 3), rows, cols, T.weigh(p.reshape(-1, 3), kit.bones), CLOTH, wrap=True), n.reshape(-1, 3))
    # (cut off where the sleeve is set in: it lies over the shoulder)
    m, _ = clip(m, armhole(kit, m.v) + .10, 0.0)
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
    n = kit.pick(46, 9, 5)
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
        way = unit(np.gradient(c, axis=0))
        across = unit(np.cross(nn, way))
        q = np.linspace(-1, 1, kit.pick(5, 2, 2))
        G = c[:, None] + across[:, None] * (q[None, :, None] * wide * k / 2) + nn[:, None] * (.0022 * (1 - q[None, :, None] ** 2))
        W = np.repeat(T.weigh(c, kit.bones), len(q), 0)
        parts.append(face_out(sheet(G.reshape(-1, 3), n, len(q), W, zone), np.repeat(nn, len(q), 0)))
    return parts


def bow(kit, at, tails, seed):
    """The jacket's ties on the breast: one loop, two long flat tails."""
    if not kit.near:
        return []
    k, T = kit.k, kit.trunk
    a0, y0 = at
    c = surface(kit, s_at(kit, y0 * k, a0), a0, .024)
    w = T.weigh(c[None], kit.bones)[0]
    n = T.normal(s_at(kit, np.array([y0 * k]), np.array([a0])), np.array([a0]))[0]
    si = unit(np.cross([0, 1.0, 0], n))
    parts = [ball(c, .0135, w, CLOTH, 9, 6, (.8, 1.0, 1.1))]
    # the loop, to his left
    q = np.linspace(0, 1, 14)
    path = c + si * (.074 * np.sin(np.pi * q))[:, None] + np.array([0, 1.0, 0]) * (.015 * np.sin(2 * np.pi * q) - .010 * np.sin(np.pi * q))[:, None] + n * (.005 + .006 * np.sin(np.pi * q))[:, None]
    parts.append(tube(path, .0140, np.tile(w, (14, 1)), CLOTH, 6, squash=.34, up=np.tile(np.array([0, 1.0, 0]) * .9 + n * .2, (14, 1))))
    for i, long in enumerate(tails):
        rows, cols = 26, 7
        t = np.linspace(0, 1, rows)
        y = (y0 - long * t) * k
        a = a0 + (.05 if i else -.06) * (1 + 1.2 * t)
        lowest = np.maximum(y, .97 * k)
        s = s_at(kit, lowest, a)
        mid = surface(kit, s, a, .020 + .010 * smooth(0, .3, t))
        ring = skirt.ring(kit, y, a, .034)[0]
        f = smooth(1.02 * k, .94 * k, y)[:, None]
        mid = mid * (1 - f) + ring * f
        mid[:, 1] = y
        nn = np.tile(n, (rows, 1))
        u = np.linspace(-1, 1, cols)
        half = (.013 + .010 * smooth(0, .3, t)) * k
        G = mid[:, None] + si * (half[:, None] * u[None])[..., None] + n * (.0045 * np.sin(u[None] * 2.6 + 5 * t[:, None] + i))[..., None]
        W = kit_weigh(kit, G.reshape(-1, 3), np.repeat(a, cols))
        m = face_out(sheet(G.reshape(-1, 3), rows, cols, W, CLOTH, sway=np.repeat(t, cols)), np.repeat(nn, cols, 0))
        parts += tatter.torn(m, lambda q, i=i, long=long: tatter.hem(q, (y0 - long + .02) * k, .05, .02, seed + i), seed=seed + i, band=.006, inside=1)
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


def fall(kit, top, foot, out, pleats, seed, high=False):
    """What hangs from the waist (or, `high`, from under the breast) to `foot`: full, in folds that deepen to the hem."""
    k = kit.k
    rows, cols = kit.pick((30, 96), (6, 16), (3, 9))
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
        g = np.stack([x0 + rr * np.cos(A), Y, rr * np.sin(A)], -1)
    if kit.near:
        wander = A + .10 * np.sin(3 * A + seed) + .05 * np.sin(Y * 9 + 5 * A)
        ridge = (1 - np.abs(np.sin(wander * pleats / 2))) ** 1.5 - .36
        deep = (.0055 if high else .001) + (.028 if high else .026) * low
        g = g + n * (ridge * deep)[..., None] + n * np.asarray(fold(kit, g.reshape(-1, 3), 8, .022, seed)).reshape(rows, cols, 1) * low[..., None]
    p = g.reshape(-1, 3)
    return face_out(sheet(p, rows, cols, kit_weigh(kit, p, A), CLOTH, wrap=True, sway=skirt.sway_at(kit, p[:, 1])), n.reshape(-1, 3))


def sleeve(kit, t, wide, end, seed, cuts):
    """Set in at the shoulder, cut wide and straight; its mouth burnt ragged."""
    k, U, F = kit.k, kit.of(t + 'UpperArm'), kit.of(t + 'Forearm')
    cols = kit.pick(28, 7, 5)
    az = np.arange(cols) * 2 * np.pi / cols
    along = np.concatenate([np.linspace(-.055 * k, U.length - .008, kit.pick(13, 3, 2)), U.length + np.linspace(.008, end * k, kit.pick(13, 3, 2))])
    out = 1 if t == 'l' else -1
    g = []
    for y in along:
        L, at = (U, y) if y < U.length else (F, y - U.length)
        q = np.full(cols, at)
        r = L.radius(q, az, wide=.012)
        near = float(np.exp(-((y - U.length) / (.05 * k)) ** 2)) * .5
        other = np.mean((F if L is U else U).radius(np.full(cols, .02 if L is U else U.length - .02), az, wide=.02))
        r = r * (1 - near) + other * near
        r = r * .55 + r.mean() * .45 + .007 + wide * smooth(.0, U.length + .10 * k, y) + (.030 * k * smooth(.07, -.03, y / k) - .011 * k * smooth(.09, .0, y / k)) * np.where(np.sin(az) * out > 0, np.abs(np.sin(az)), 0) - .010 * k * smooth(.09, .0, y / k) * np.clip(-np.sin(az) * out, 0, 1)
        g.append(L.world(q, az, r))
    g = np.array(g)
    way = unit(g - g.mean(1, keepdims=True))
    W = weigh_sleeve(kit, t, along, cols)
    g, way, W, along = jacket.crowned(kit, t, g, way, W, along, np.clip(-np.sin(az) * out, 0, 1))
    p = g.reshape(-1, 3)
    p = p + way.reshape(-1, 3) * np.asarray(fold(kit, p, 24, .012 + wide * .35, seed)).reshape(-1, 1) * np.repeat(smooth(.0, .10, along), cols)[:, None] if kit.near else p
    m = face_out(sheet(p, len(along), cols, W, CLOTH, wrap=True), way.reshape(-1, 3))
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
    return tatter.torn(m, rule, seed=seed)


def on_body(kit, a, y, out=.012):
    return surface(kit, s_at(kit, np.array([y * kit.k]), np.array([a])), np.array([a]), out)[0]


def shirt(kit, low=.97, vee=1.262):
    """What shows in the holes and at the throat: a plain grey under-jacket."""
    k, T = kit.k, kit.trunk
    rows, cols = kit.pick((22, 48), (4, 10), (3, 7))
    phi = np.arange(cols) * 2 * np.pi / cols
    s0 = s_at(kit, np.full(cols, low * k), phi)
    t = np.linspace(0, 1, rows)[:, None]
    S, P = s0[None] + (neckline(kit, phi)[None] - .030 - s0[None]) * t, np.tile(phi, (rows, 1))
    p = surface(kit, S, P, -.0035).reshape(-1, 3)
    m = face_out(sheet(p, rows, cols, T.weigh(p, kit.bones), UNDER, wrap=True), T.normal(S, P).reshape(-1, 3))
    if kit.near:
        m, _ = clip(m, np.minimum(v_open(kit, m.v, vee + .040), armhole(kit, m.v) - .05), 0.0)
    return [m]


def on_skirt(kit, m, spots):
    ph = np.arctan2(m.v[:, 2], m.v[:, 0] - kit.trunk.x0)
    return [(m.v[np.argmin(np.abs(ph - a) * .2 + np.abs(m.v[:, 1] - y * kit.k))], w, h) for a, y, w, h in spots]


def father(kit):
    """The long coat (dopo): straight from the breast to the shins."""
    k, parts = kit.k, {}
    m = body(kit, 1.185, .012, 1)
    F = fall(kit, 1.215, .285, (.004, .046), 11, 2, True)
    if kit.near:
        hol = [(on_body(kit, a, y), w, h) for a, y, w, h in ((.95, 1.375, .024, .022), (-.62, 1.335, .010, .030), (-1.25, 1.390, .026, .014), (2.5, 1.32, .030, .014), (-2.3, 1.25, .010, .032))]
        coat = tatter.torn(m, lambda q: tatter.least(v_open(kit, q, 1.262) + .02, tatter.holes(q, hol, 5)), seed=5)
        g = on_skirt(kit, F, ((.55, 1.09, .010, .030), (.5, .62, .014, .055), (-.75, .74, .010, .038), (-.25, .50, .018, .060), (2.6, .57, .024, .060), (-2.4, .88, .014, .040), (1.6, .52, .018, .055)))
        hang_ = tatter.torn(F, lambda q: tatter.least(tatter.hem(q, .318 * k, .230 * k, .055, 8), tatter.holes(q, g, 9)), seed=9, long=.045)
    else:
        coat, hang_ = [m], [F]
    parts['coat'] = coat + shirt(kit)
    parts['coat.skirt'] = hang_
    parts['collar'] = collar(kit, 1.262, (.95, 1.085), .0205, CLOTH, .046, 3) + collar(kit, 1.292, (.12, 1.262), .0125, UNDER, .034, 4)
    parts['ties'] = bow(kit, (-.34, 1.165), (.44, .36), 12)
    parts['sleeves'] = [q for t in 'lr' for q in sleeve(kit, t, .032, .225, 20 + (t == 'l'), ((.10, 1.5 if t == 'l' else -1.5, .016, .034), (.33, .6, .012, .040), (.42, 2.2, .020, .018)))]
    return {n: Mesh.join(v) for n, v in parts.items() if v}


def daughter(kit):
    """The short jacket (jeogori) and the skirt (chima) from under the breast to the ankles. Torn at the hem alone, no higher than the calf: she is a grown woman, and decently covered."""
    k, parts = kit.k, {}
    m = body(kit, 1.105, .021, 41, 1.285)
    C = fall(kit, 1.205, .110, (.010, .066), 30, 42, True)
    if kit.near:
        hol = [(on_body(kit, a, y, .018), w, h) for a, y, w, h in ((-.9, 1.215, .008, .022), (2.4, 1.31, .024, .010))]
        top = tatter.torn(m, lambda q: tatter.least(v_open(kit, q, 1.285) + .02, tatter.hem(q, 1.118 * k, .030, .035, 43), tatter.holes(q, hol, 44)), seed=44)
        g = on_skirt(kit, C, ((.7, .35, .012, .045), (-.5, .30, .016, .040), (2.7, .38, .018, .045)))
        skirt_ = tatter.torn(C, lambda q: tatter.least(tatter.hem(q, .130 * k, .130 * k, .05, 45), tatter.holes(q, g, 46)), seed=46, long=.038)
    else:
        top, skirt_ = [m], [C]
    parts['jacket'] = top + shirt(kit, 1.10, 1.285)
    parts['chima'] = skirt_
    parts['collar'] = collar(kit, 1.285, (.75, 1.165), .0275, CLOTH, .042, 47) + collar(kit, 1.315, (.12, 1.285), .0185, UNDER, .030, 48)
    parts['ties'] = bow(kit, (-.22, 1.215), (.46, .40), 49)
    parts['sleeves'] = [q for t in 'lr' for q in sleeve(kit, t, .020, .232, 50 + (t == 'l'), ((.40, .9, .008, .030),))]
    return {n: Mesh.join(v) for n, v in parts.items() if v}
