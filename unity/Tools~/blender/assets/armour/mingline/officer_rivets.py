"""The officer's own coat, skirts and neck curtain riveted as the photographs have it (the owner, 2026-12-25): his old heads off, the lattice's on. Nothing else of him is touched."""
import numpy as np
import arms
import coat
import helmet
import skirt
from core import smooth, weights
from jacket import CURTAIN, OFFICER
from lattice import Sheet, Torso, even, flat
from long_coat import riveted
from shapes import sheet, tube

CLOTH = ['coat', 'skirt.lFront', 'skirt.rFront', 'skirt.lBack', 'skirt.rBack', 'helmet.nape', 'helmet.lCheek', 'helmet.rCheek']


def lattices(kit):
    """Into kit.rivets: {part: (lattice, places, ways out, radius)}."""
    k = kit.k
    L = Torso(kit, lambda kit_, s, a, out=0.0: coat.surface(kit_, s, a, out), OFFICER['step'], OFFICER['row'], 1.056, .022)

    def keep(p, s, a):
        fold = np.abs((a + np.pi) % (2 * np.pi) - np.pi)
        seam = (np.abs(fold - coat.SIDE) < .075) | (np.abs(fold - coat.BACK) < .075)
        return (coat.armhole(kit, p) > .15) & (s < coat.neckline(kit, a) - .030) & ~(seam & (p[:, 1] < 1.30 * k)) & (np.abs(p[:, 1] - 1.185 * k) > .009 * k)
    kit.rivets['coat'] = (L, *L.studs(keep), OFFICER['r'])
    for name, side, lo, hi, over in skirt.panels(kit):
        riveted(kit, 'skirt.' + name, name, side, lo, hi, over, 'Front' in name, OFFICER, .060)
    # the guards that hang from the helmet: their grids caught as they are made
    seen, was = {}, helmet.flap

    def flap(kit_, c, P, N, rows, cols, hinge, side, cheek, part):
        seen[part] = (P.reshape(rows, cols, 3), N.reshape(rows, cols, 3), cheek)
        return []
    helmet.flap = flap
    own = (list(kit.own), kit.bones)
    helmet.guards(kit)
    helmet.flap, kit.own, kit.bones = was, own[0], own[1]
    for part, (G, N, cheek) in seen.items():
        s = CURTAIN['step']
        L = flat(G, N, s, CURTAIN['row'], (.012, .012, .014, .013))
        ok = lambda c, r, p: np.ones(len(p), bool)
        if cheek:
            i, j = .38 * (G.shape[0] - 1), .56 * (G.shape[1] - 1)
            ear = G[int(round(i)), int(round(j))]
            ok = lambda c, r, p, e=ear: np.linalg.norm(p - e, axis=1) > .0255 * k
        kit.rivets[part] = (L, *L.studs(ok), CURTAIN['r'])


# Two lames more between the officer's shoulder plate and the lame under it: (lower edge, height: m down the arm; share of the arm's turn; how far over the arm's lames). An arm
# reaching forward swung that lame 60 degrees from the plate, and the sleeve stood bare between them; with these the plates open as a fan, like the elbow's. At rest they lie under the plate.
FAN = [(.058, .066, .28, .0050), (.066, .060, .55, .0014)]


def fan(kit, side, t):
    parts = []
    for foot, tall, share, over in FAN:
        rows, cols = kit.pick((4, 15), (2, 5), None)
        f, u = np.linspace(0, 1, rows)[:, None], np.linspace(-1, 1, cols)[None]
        Y = foot - tall * (1 - f) + (.004 * (1 - np.abs(u)) - .012 * np.abs(u) ** 3) * f
        a0, a1 = arms.A0 + np.radians(4), arms.A1
        p, n = arms.cup_point(kit, side, t, Y, (a0 + a1) / 2 + u * (a1 - a0) / 2 + 0 * f, over - .0020 * f)
        W = weights(rows * cols, {kit.mix('chest', t + 'UpperArm', share): 1}, kit.bones)
        parts.append(sheet(p, rows, cols, W, 'steel', .0018, n))
        parts.append(tube(p[-1] + n[-1] * .0004, .0015, W[:cols], 'steel', 4, up=n[-1]))
    return parts
