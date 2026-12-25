"""The officer's own coat, skirts and neck curtain riveted as the photographs have it (the owner, 2026-12-25): his old heads off, the lattice's on. Nothing else of him is touched."""
import numpy as np
import coat
import helmet
import skirt
from core import smooth
from jacket import CURTAIN, OFFICER
from lattice import Sheet, Torso, even, flat
from long_coat import riveted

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
