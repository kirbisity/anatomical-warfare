"""The kit's own bones, after the rig's 17, solved from the posed rig as the game solves them (kit contract v1).

mix: a rigid share of the turn across a joint, for a lame that lies over it. hinge: one stiff hung segment that falls by its weight and is
stopped by the limbs: one angle about its axis, in closed form, no state. (An earlier, iterative solver is in this file's history.)
"""
from dataclasses import dataclass, field
import numpy as np
from core import B, apply, axis_angle, quat, rigid, unit

DOWN = np.array([0.0, -1.0, 0.0])


@dataclass
class Capsule:
    """A tapered capsule on a rig bone, given in the bind pose: the limb with its clothes and a gap."""
    bone: str
    a: np.ndarray
    b: np.ndarray
    ra: float
    rb: float


@dataclass
class Mix:
    name: str
    a: str
    b: str                           # its origin is the joint
    share: float
    index: int = 0

    def record(self):
        return {'name': self.name, 'kind': 'mix', 'a': self.a, 'b': self.b, 'share': self.share}


@dataclass
class Hinge:
    name: str
    parent: object                   # a rig bone's name or the hinge above it
    joint: np.ndarray
    rest: np.ndarray                 # joint to its far end, unit
    length: float
    axis: object = None              # so that axis x rest points away from the body; None: free both ways, no stops
    half: float = .1                 # half its width along the axis
    limit: float = 20.0              # its free swing each way (degrees)
    pushed: float = 125.0            # the most a limb may push it
    hang: float = 1.0
    slide: float = 0.0
    ground: bool = False
    stops: list = field(default_factory=list)
    index: int = 0

    def parent_index(self):
        return B[self.parent] if isinstance(self.parent, str) else self.parent.index

    def record(self):
        r = lambda v: [round(float(x), 5) for x in v]
        return {'name': self.name, 'kind': 'hinge', 'parent': self.parent if isinstance(self.parent, str) else self.parent.name, 'joint': r(self.joint),
                'axis': None if self.axis is None else r(self.axis), 'rest': r(self.rest), 'length': round(self.length, 5), 'halfWidth': round(self.half, 5),
                'limit': self.limit, 'pushed': self.pushed, 'hang': self.hang, 'slide': round(self.slide, 5), 'ground': self.ground,
                'fall0': round(float(fall(np.asarray(self.rest), np.asarray(self.axis), DOWN)) if self.axis is not None else 0.0, 5),
                'stops': [{'bone': c.bone, 'a': r(c.a), 'b': r(c.b), 'ra': round(c.ra, 5), 'rb': round(c.rb, 5)} for c in self.stops]}


def chain(kit, name, parent, points, axis=None, limits=(20,), stops=((),), halves=(.1,), **more):
    """Hinges down a line of points, each hung on the last. Their names are the chain's with a number."""
    out = []
    at = parent
    pick = lambda q, i: q[min(i, len(q) - 1)]
    for i, (p, q) in enumerate(zip(points[:-1], points[1:])):
        d = np.asarray(q) - p
        h = Hinge('%s.%d' % (name, i + 1), at, np.asarray(p, float), unit(d), float(np.linalg.norm(d)), None if axis is None else unit(axis), pick(halves, i), pick(limits, i),
                  stops=list(pick(stops, i)), **{k: (pick(v, i) if isinstance(v, (tuple, list)) else v) for k, v in more.items()})
        assert len(h.stops) <= 4, name
        kit.bone(h)
        out.append(h)
        at = h
    return out


def share_out(hinges, W, along, blend, sway=None):
    """Hands the weights of points `along` a chain (m below its first hinge) to its hinges, blended within `blend` m of each hinge line."""
    starts = np.concatenate([[0], np.cumsum([h.length for h in hinges])])[:-1]
    e = [np.clip((along - c + blend) / (2 * blend), 0, 1) for c in starts]
    e = [x * x * (3 - 2 * x) for x in e]
    last = hinges[-1].index
    out = np.zeros((len(W), max(W.shape[1], last + 1)))
    out[:, :W.shape[1]] = W * (1 - e[0])[:, None]
    for i, h in enumerate(hinges):
        out[:, h.index] = e[i] * (1 - e[i + 1] if i + 1 < len(hinges) else 1)
    return out


def fall(rest, axis, pull):
    """The angle about the axis from the rest to the pull, both taken across it."""
    a, b = rest - axis * (rest @ axis), pull - axis * (pull @ axis)
    return np.arctan2(np.cross(a, b) @ axis, a @ b) if np.linalg.norm(b) > 1e-6 else 0.0


LET_GO = .25                     # the share of a stop's radius over which it lets a piece go, past its foot and past its side edges
BEHIND = np.radians(155), np.radians(135)      # a limb farther round than this from the rest is behind the hinge: gone, and from where it fades


def beside(past, r):
    return max(0.0, min(1.0, 1 - past / (LET_GO * r)))


def ahead(phi):
    return max(0.0, min(1.0, (BEHIND[0] - phi) / (BEHIND[0] - BEHIND[1])))


def ball_off(p, r, half):
    """How far out the hinge must come to be clear of a ball (p: along the rest, out, along the hinge)."""
    x, y, z = p
    return 0.0 if x * x + y * y >= r * r else beside(abs(z) - half, r) * (y + np.sqrt(r * r - x * x))


def ball_stop(p, r, free, L, half):
    x, y, z = p
    share = beside(abs(z) - half, r)
    q = x * x + y * y
    rho = np.sqrt(q)
    share *= min(1.0, (L + r - rho) / (LET_GO * r))
    if share <= 0 or rho < 1e-6 or (rho < r and y > 0):         # (one that still holds the hinge, from outside the piece, no turn clears)
        return free
    lean = np.arcsin(min(1.0, r / rho)) if q <= L * L + r * r else np.arccos(np.clip((q + L * L - r * r) / (2 * rho * L), -1, 1))
    phi = np.arctan2(y, x)
    angle = min(np.pi, phi + lean)
    return free + share * ahead(phi) * (angle - free) if angle > free else free


def side_stop(a, b, ra, rb, free, L, half):
    """The angle at which the foot of the piece comes clear of a capsule's side, between its ends."""
    ux, uy = b[0] - a[0], b[1] - a[1]
    l = np.hypot(ux, uy)
    if l < 1e-6:
        return free
    most, taper = free, (rb - ra) / (l * l)
    for side in (-1, 1):
        mx, my = -uy / l * side - ux * taper, ux / l * side - uy * taper
        size = np.hypot(mx, my)
        k = ra + a[0] * mx + a[1] * my
        if abs(k) >= L * size:
            continue
        angle = np.arctan2(my, mx) - np.arccos(k / (L * size))
        angle = (angle + np.pi) % (2 * np.pi) - np.pi
        if angle <= most:
            continue
        t = ((L * np.cos(angle) - a[0]) * ux + (L * np.sin(angle) - a[1]) * uy) / (l * l)
        if 0 < t < 1:
            share = ahead(np.arctan2(a[1] + t * uy, a[0] + t * ux)) * beside(abs(a[2] + t * (b[2] - a[2])) - half, ra + (rb - ra) * t)
            most = max(most, free + share * (angle - free))
    return most


def solve_hinge(h, mats, drive, upright=1.0, full=None):
    """As the game has it (Viewer/Armour/Kits/KitBones.cs), without a near man's spring."""
    P = mats[h.parent_index()]
    R = P[:3, :3]
    joint = apply(P, h.joint)
    rest = unit(R @ h.rest)
    pull = DOWN + drive
    lim = np.radians(h.limit)
    hang = h.hang * upright                 # (a man lying down: his hung parts keep their rest, the stops still on)
    if h.axis is None:
        # free: one lean towards the pull, from how the pull lay in the bind pose; none straight against it
        was = R @ DOWN
        turn = np.cross(was, pull / np.linalg.norm(pull))
        s, c = np.linalg.norm(turn), was @ pull / np.linalg.norm(pull)
        ang = np.arctan2(s, c)
        ang = min(ang, np.pi - ang) if ang > np.pi / 2 else ang
        T = axis_angle(turn, min(ang * hang, lim)) if s > 1e-6 else np.eye(3)
        return rigid(T @ R, joint - T @ R @ h.joint)
    axis = unit(R @ h.axis)
    out = unit(np.cross(axis, rest))
    L = h.length * np.linalg.norm(R @ h.rest)
    half = h.half * np.linalg.norm(R @ h.axis)
    # it falls by how far the pull has turned from where it was in the bind pose: a flared hem keeps its flare
    free = fall(rest, axis, pull) - fall(np.asarray(h.rest), np.asarray(h.axis), DOWN)
    free = np.clip(((free + np.pi) % (2 * np.pi) - np.pi) * hang, -lim, lim)
    frame = np.stack([rest, out, axis])
    caps = []
    for c in h.stops:
        m, g = mats[B[c.bone]], 1 if full is None else full[B[c.bone]]
        caps.append((apply(m, c.a), apply(m, c.b), c.ra * g, c.rb * g))
    moved = 0.0
    if h.slide:
        for a, b, ra, rb in caps:
            a, b = frame @ (a - joint), frame @ (b - joint)
            u = b[:2] - a[:2]
            t = np.clip(-(a[:2] @ u) / max(1e-12, u @ u), 0, 1)
            moved = max(moved, ball_off(a, ra, half), ball_off(b, rb, half), ball_off(a + (b - a) * t, ra + (rb - ra) * t, half))
    joint = joint + out * min(moved, h.slide)
    if h.ground:                            # (before the limbs: between a leg and the floor, a panel goes into the floor, unseen)
        # the foot of it no lower than the floor: turned to the nearer of the two angles at which it just touches
        flat = np.hypot(rest[1], out[1]) * L
        if joint[1] + L * (rest[1] * np.cos(free) + out[1] * np.sin(free)) < .006 and flat > 1e-4:
            plumb = np.arctan2(-out[1], -rest[1])
            apart = np.arccos(np.clip((joint[1] - .006) / flat, -1, 1))
            off = (free - plumb + np.pi) % (2 * np.pi) - np.pi
            free = free - off + (apart if off >= 0 else -apart)
    theta = free
    for a, b, ra, rb in caps:
        a, b = frame @ (a - joint), frame @ (b - joint)
        theta = max(theta, ball_stop(a, ra, free, L, half), ball_stop(b, rb, free, L, half), side_stop(a, b, ra, rb, free, L, half))
        for edge in (-half, half):          # and where it crosses the piece's side edges
            if (a[2] - edge) * (b[2] - edge) < 0:
                t = (edge - a[2]) / (b[2] - a[2])
                theta = max(theta, ball_stop(a + (b - a) * t, ra + (rb - ra) * t, free, L, half))
    theta = min(max(free, np.radians(h.pushed)), theta)
    T = axis_angle(axis, theta) @ R
    return rigid(T, joint - T @ h.joint)


def rot(m):
    """A matrix's turn alone (a man fuller or slighter than the kit's has his bones stretched)."""
    u, _, v = np.linalg.svd(m[:3, :3])
    return u @ v


def solve_mix(m, mats, body):
    A, C = mats[B[m.a]], mats[B[m.b]]
    pivot = body.bind[B[m.b]][:3, 3]
    q = quat(rot(C) @ rot(A).T)
    if q[0] < 0:
        q = -q
    ang = 2 * np.arccos(np.clip(q[0], -1, 1))
    T = axis_angle(q[1:], ang * m.share) if ang > 1e-6 else np.eye(3)
    R = T @ A[:3, :3]
    return rigid(R, apply(C, pivot) - R @ pivot)


def solve(kit, rig, drive=(0, 0, 0), full=None):
    """The rig's matrices (pose times bind inverse) and the kit's own after them."""
    up = np.clip((rig[B['pelvis']][1, 1] - .25) / .35, 0, 1)
    out = list(rig)
    for b in kit.own:
        out.append(solve_mix(b, out, kit.body) if isinstance(b, Mix) else solve_hinge(b, out, np.asarray(drive, float), up, full))
    return np.array(out)
