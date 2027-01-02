"""Rivets and rims as this set has them: small heads shaded round however few their sides, and rims that follow every point of their plate's edge."""
import numpy as np
from plates import border
from shapes import studs, tube


def heads(*a, **k):
    m = studs(*a, **k)
    return m if m is None else border(m)


def rivets(P, at, r=.0028, zone='steel', sides=6):
    """On a plate, at (row, column)."""
    n = len(P.parts)
    P.rivets(at, r, zone, sides)
    for m in P.parts[n:]:
        border(m)
    return P


def shadow(P, row):
    """One row of a plate's faces dark: the line of shadow under the edge of the plate that lies over it."""
    m = P.parts[0]
    r = np.repeat(np.arange(P.rows - 1), (P.cols - 1) * 2)
    m.zone = np.where(r == row, 'steel_dark', m.zone.astype(str)).astype(object)
    return P


def ring_rim(P, side, r, sides=4, zone='steel'):
    """A turned rim all the way round a closed plate's edge."""
    p, n, W, _ = P.edge(side)
    return border(tube(p + n * r * .35, r, W, zone, sides, True, up=n))
