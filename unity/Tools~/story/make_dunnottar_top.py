"""Dunnottar, slice 3: the top of the rock as place data:   python make_dunnottar_top.py OUTDIR    writes OUTDIR/place-top.json.
The Mason's Stair, the Upper Ward, the Keep (cellar, hall, two chambers, cap-house), the smithy and stables, the south wall-walk,
Waterton's Lodging, the graveyard, the chapel and the undercroft. Same form and same space as make_dunnottar_place.py (kind story-place):
x east, z north, heights in metres above low water; every solid a slab, a wall or a ramp of the simulation's, a flight a run of slabs.
Added to that form, all for the look alone: a solid's "stone" (rock, turf, rubble, dressed, brick, flags, slate, timber, earth), the "dress"
list (roofs, gables, openings, carvings: what is seen and never walked) and the "ladders" list (a ladder hung on a flight of steep steps).
The joins with slice 1 (cut in place.json by its owner): the pend head's east wall opens at z 31 to 35 (44 to 47); the Lion's Den's east
wall opens at z -22.3 to -20.7 (30 to 32)."""
import json, sys, math, collections
O = collections.OrderedDict
out = sys.argv[1]
G, STEPS, DRESS, LADDERS = [], [], [], []

def slab(name, x0, x1, z0, z1, top, bottom=0.0, stone="rubble"):
    if x1 - x0 < 1e-6 or z1 - z0 < 1e-6: return
    G.append(O(kind="slab", at=[round((x0 + x1) / 2, 4), round((z0 + z1) / 2, 4)], size=[round(x1 - x0, 4), round(z1 - z0, 4)], yaw=0, top=round(top, 4), bottom=round(bottom, 4), id=name, stone=stone))
def wall(name, x0, x1, z0, z1, bottom, top, stone="rubble"):
    if x1 - x0 < 1e-6 or z1 - z0 < 1e-6 or top - bottom < 1e-6: return
    G.append(O(kind="wall", at=[round((x0 + x1) / 2, 4), round((z0 + z1) / 2, 4)], size=[round(x1 - x0, 4), round(z1 - z0, 4)], yaw=0, bottom=round(bottom, 4), top=round(top, 4), id=name, stone=stone))
def ramp(name, x0, x1, z0, z1, low, high, stone="turf"):
    G.append(O(kind="ramp", at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0], yaw=0, to=high, bottom=0, id=name, stone=stone, **{"from": low}))

def minus(rect, holes):
    """The rectangle (x0, x1, z0, z1) less the holes, as rectangles."""
    rects = [rect]
    for (hx0, hx1, hz0, hz1) in holes:
        nxt = []
        for (x0, x1, z0, z1) in rects:
            if hx0 >= x1 or hx1 <= x0 or hz0 >= z1 or hz1 <= z0: nxt.append((x0, x1, z0, z1)); continue
            if hx0 > x0: nxt.append((x0, hx0, z0, z1))
            if hx1 < x1: nxt.append((hx1, x1, z0, z1))
            cx0, cx1 = max(x0, hx0), min(x1, hx1)
            if hz0 > z0: nxt.append((cx0, cx1, z0, hz0))
            if hz1 < z1: nxt.append((cx0, cx1, hz1, z1))
        rects = nxt
    return rects
def slabs(name, rect, holes, top, bottom=0.0, stone="rubble"):
    for (x0, x1, z0, z1) in minus(rect, holes): slab(name, x0, x1, z0, z1, top, bottom, stone)
def walls(name, rect, holes, bottom, top, stone="rubble"):
    for (x0, x1, z0, z1) in minus(rect, holes): wall(name, x0, x1, z0, z1, bottom, top, stone)

def steps(name, x0, z0, x1, z1, y0, y1, width, rise=0.19, hang=None, stone="dressed"):
    """A flight from (x0, z0) at y0 to (x1, z1) at y1 (up or down), along x or z. Built going up: each tread's block runs on under the
    higher ones to the flight's head (no hairline between two treads), or laps a little under the next where the flight hangs."""
    if y1 < y0: x0, z0, x1, z1, y0, y1 = x1, z1, x0, z0, y1, y0
    n = max(1, int(round((y1 - y0) / rise)))
    dx, dz = (x1 - x0) / n, (z1 - z0) / n
    for i in range(n):
        top = y0 + (y1 - y0) * (i + 1) / n
        ax, az = x0 + dx * i, z0 + dz * i
        bx, bz = ax + dx, az + dz
        ex, ez = (x1, z1) if hang is None else (bx + dx * 0.2 if i < n - 1 else bx, bz + dz * 0.2 if i < n - 1 else bz)
        bottom = 0.0 if hang is None else top - hang
        if abs(dx) > abs(dz): slab(name, min(ax, ex), max(ax, ex), z0 - width / 2, z0 + width / 2, top, bottom, stone)
        else: slab(name, x0 - width / 2, x0 + width / 2, min(az, ez), max(az, ez), top, bottom, stone)
    STEPS.append(O(id=name, foot=[x0, z0, y0], head=[x1, z1, y1], width=width, steps=n))

def opening(name, axis, a0, a1, c0, c1, bottom, top, gaps, stone="rubble", head=None):
    """A wall along `axis` ('x': it runs from a0 to a1 in x and is c0..c1 thick in z; 'z' the other way) from bottom to top, with gaps
    (g0, g1, sill, lintel) left open: under the sill and over the lintel it stands."""
    cuts = sorted(gaps)
    at = a0
    def piece(p0, p1, b, t, s=stone):
        if axis == "x": wall(name, p0, p1, c0, c1, b, t, s)
        else: wall(name, c0, c1, p0, p1, b, t, s)
    for (g0, g1, sill, lintel) in cuts:
        piece(at, g0, bottom, top)
        piece(g0, g1, bottom, sill)
        # (the head stone is the lintel only, a course high: the wall over it is the wall's own)
        if head and head != stone and top - lintel > 0.4: piece(g0, g1, lintel, lintel + 0.3, head); piece(g0, g1, lintel + 0.3, top)
        else: piece(g0, g1, lintel, top, head or stone)
        at = g1
    piece(at, a1, bottom, top)

def roof(name, x0, x1, z0, z1, eave, ridge, axis, crow=True, slate="slate", chimneys=()):
    DRESS.append(O(kind="roof", id=name, at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0], eave=eave, ridge=ridge, axis=axis, crowsteps=crow, stone=slate, chimneys=[list(c) for c in chimneys]))
def hole(kind, name, x, z, y0, y1, width, facing, lit=0.0):
    """An opening seen in a wall's face (a window, a slit, a gun loop, a door's dressed frame): at the face's own place, looking `facing`."""
    DRESS.append(O(kind=kind, id=name, at=[x, z], y=[y0, y1], width=width, facing=facing, lit=lit))
E, N, W, S_ = 0.0, math.pi / 2, math.pi, -math.pi / 2

# =====================================================================================================================================
# The rock under the top, west of it: the cliff over the gate, with the Mason's Stair cut through it from the Lion's Den to the Keep.
# The stair: a door in the den's east wall (x 44 to 45, z -22.3 to -20.7, slice 1's to cut), a landing, 74 steps east, a landing under
# the Keep's west wall, the bricked arch.
SZ0, SZ1 = -22.3, -20.7                 # the stair's width
SX0, SX1 = 47.0, 85.0                   # its steps
def stair_y(x): return 30 + 14 * min(1, max(0, (x - SX0) / (SX1 - SX0)))
masses = [(45, 58, 38), (58, 72, 43), (72, 86.6, 46)]
for (x0, x1, top) in masses:
    slab("cliff-over-gate", x0, x1, SZ1, -5.6, top, 0, "crag")   # (the living rock: one crag surface, no box: ScotsKit.CragMass)
    slab("cliff-over-gate", x0, x1, -36.5, SZ0, top, 0, "crag")   # (the living rock: one crag surface, no box: ScotsKit.CragMass)
# The shoulder's two drops (5 m and 3 m) are not a trap: a man who comes down them from the ward climbs back by the rock's own ledges,
# rough treads worn in the pudding stone at the south end, out of the gate's sight (traps.py found the two terraces with no way back).
steps("shoulder-scramble-low", 52.0, -31, 58.0, -31, 38, 43, 2.0, rise=0.3, stone="rock")
steps("shoulder-scramble-high", 68.4, -33.5, 72.0, -33.5, 43, 46, 2.0, rise=0.3, stone="rock")
slab("mason-foot", 44, SX0, SZ0, SZ1, 30, 0, "rock")              # from under the den wall's opening (its sill)
steps("mason-stair", SX0, (SZ0 + SZ1) / 2, SX1, (SZ0 + SZ1) / 2, 30, 44, SZ1 - SZ0, rise=0.19, stone="rock")
slab("mason-head", SX1, 88, SZ0, SZ1, 44, 0, "rock")
# its roof: the rock left over it, in lengths, each 2.2 m over the highest tread under it
cuts = [45, 47] + [SX0 + (SX1 - SX0) * k / 8 for k in range(1, 9)] + [88]
for a, b in zip(cuts, cuts[1:]):
    top = next(t for (x0, x1, t) in masses + [(86.6, 88, 46)] if a < x1)
    low = stair_y(b) + 2.2
    slab("mason-roof", a, min(b, 88), SZ0, SZ1, max(top, low + 0.4), low, "rock")

# =====================================================================================================================================
# The top's ground. Turf at 46 from the pend head east to a long gentle rise (x 156 to 164), 47 beyond it. Its edges are the cliff.
KX0, KX1, KZ0, KZ1 = 88.0, 100.0, -28.0, -17.0          # the Keep, outside
TOP_S, TOP_N = -36.5, 50.0
holes_a = [(86.6, 88, 29, 37.6),                         # the pend head (slice 1's slab and wall)
           (88, 96, 31, 35),                             # the way up out of it
           (KX0, KX1, KZ0, KZ1),                         # the Keep
           (86.6, 88, SZ0, SZ1),                         # the stair's head under the Keep's wall
           (102, 154, 40, 43.5)]                         # the hollow way along the north edge (built with the ward's things, below)
slabs("ward", (86.6, 156, TOP_S, TOP_N), holes_a, 46, 0, "turf")
ramp("pend-rise", 88, 96, 31, 35, 44, 46, "earth")
slab("mason-roof", 86.6, 88, SZ0, SZ1, 46.6, 46.2, "turf")
ramp("ward-rise", 156, 164, TOP_S, TOP_N, 46, 47, "turf")
# East of the rise (47): the ward's east end, the kirkyard, and the chapel with what lies under it (its own solids, below).
CX0, CX1, CZ0, CZ1 = 180.0, 200.0, -12.0, -5.0           # the chapel, outside
UNDER = (CX0, CX1, -14.6, CZ1)                           # the chapel and the lair against its south wall: built below
slabs("ward-east", (164, 205, TOP_S, -3), [UNDER, (200, 201.6, -10.8, -9.6), (196.0, 197.2, -5.0, -3.0), (193, 195.2, -5.0, -3)], 47, 0, "turf")
slab("ward-east", 164, 178.5, -3, TOP_N, 47, 0, "turf")
slab("chapel-north-step", 193, 195.2, CZ1, -3, 47, 0, "flags")      # outside the north door: the Quadrangle's side (a stub)

# =====================================================================================================================================
# The Keep: a tower 12 by 11, walls 1.5 thick, 18 m to its wall head. Cellar (+44, vaulted), hall (+49), two chambers (+53.2, +57.4),
# the wall head and cap-house (+62). The stair hangs along the inside of the north wall, floor to floor, each flight rising west.
T = 1.5
IX0, IX1, IZ0, IZ1 = KX0 + T, KX1 - T, KZ0 + T, KZ1 - T
FLOORS = [44.0, 49.0, 53.2, 57.4, 62.0]
WELL = IZ1 - 1.2                                         # the stairwell: the strip along the north wall
HEAD, FOOT = 1.0, 0.9                                    # the landings at the flights' ends
slab("keep-base", KX0, KX1, KZ0, KZ1, 44, 0, "flags")
for k in range(1, 5):
    f = FLOORS[k]
    thick, stone = (0.8, "dressed") if k == 1 else (0.5, "flags") if k == 4 else (0.3, "timber")
    slab("keep-floor-%d" % k, IX0, IX1, IZ0, WELL, f, f - thick, stone)
    slab("keep-landing-%d" % k, IX0, IX0 + HEAD, WELL, IZ1, f, f - 0.4, stone)
    if k < 4: slab("keep-foot-%d" % k, IX1 - FOOT, IX1, WELL, IZ1, f, f - 0.4, stone)
    steps("keep-stair-%d" % (k - 1), IX1 - FOOT, WELL + 0.6, IX0 + HEAD, WELL + 0.6, FLOORS[k - 1], f, 1.2, rise=0.195, hang=0.4)
WALLTOP = 62.0
# West wall: the bricked arch into the cellar (the Mason's Stair behind it), slits above.
opening("keep-west", "z", KZ0, KZ1, KX0, KX0 + T, 44, WALLTOP, [(SZ0, SZ1, 44, 46.2)], head="dressed")
# North wall: whole (the stair is behind it).
wall("keep-north", KX0, KX1, KZ1 - T, KZ1, 44, WALLTOP)
# East wall: the hall's door at +49, reached by the forestair outside.
DZ0, DZ1 = -24.0, -22.8
opening("keep-east", "z", KZ0, KZ1, KX1 - T, KX1, 44, WALLTOP, [(DZ0, DZ1, 49, 51.2)], head="dressed")
# South wall: the door from the hall to the wall-walk.
WX0, WX1 = 96.65, 97.85
opening("keep-south", "x", KX0, KX1, KZ0, KZ0 + T, 44, WALLTOP, [(WX0, WX1, 49, 51.2)], head="dressed")
# The wall head (+62): the walk is the wall's own top, 1.5 wide, a parapet on corbels round its outside; within it the garret under its
# own crow-stepped roof, the stair's head inside its north side (the cap-house), its door west onto the walk.
slab("keep-wallhead", KX0, KX1, KZ0, KZ0 + T, 62, 61.5, "flags"); slab("keep-wallhead", KX0, KX0 + T, IZ0, KZ1, 62, 61.5, "flags")
slab("keep-wallhead", KX1 - T, KX1, IZ0, KZ1, 62, 61.5, "flags"); slab("keep-wallhead", IX0, IX1, IZ1, KZ1, 62, 61.5, "flags")
for (x0, x1, z0, z1) in [(KX0, KX1, KZ0, KZ0 + 0.3), (KX0, KX1, KZ1 - 0.3, KZ1), (KX0, KX0 + 0.3, KZ0, KZ1), (KX1 - 0.3, KX1, KZ0, KZ1)]:
    wall("keep-parapet", x0, x1, z0, z1, 62, 63.1, "dressed")
GT = 0.3                                                 # the garret's walls stand on the wall head's inner edge
wall("keep-garret", IX0 - GT, IX1 + GT, IZ0 - GT, IZ0, 62, 63.6); wall("keep-garret", IX0 - GT, IX1 + GT, IZ1, IZ1 + GT, 62, 63.6); wall("keep-garret", IX1, IX1 + GT, IZ0, IZ1, 62, 63.6)
opening("keep-garret", "z", IZ0, IZ1, IX0 - GT, IX0, 62, 63.6 + 1.2, [(WELL + 0.05, IZ1 - 0.05, 62, 64.0)], head="dressed")       # the cap-house door, in the west gable
roof("keep-roof", IX0 - GT, IX1 + GT, IZ0 - GT, IZ1 + GT, 63.6, 67.4, "x", chimneys=[(IX1 + 0.1, -22.5, 68.6)])
DRESS.append(O(kind="corbels", id="keep-corbels", at=[(KX0 + KX1) / 2, (KZ0 + KZ1) / 2], size=[KX1 - KX0, KZ1 - KZ0], y=61.6, out=0.25))
# The forestair to the hall's door: a platform at the door, a flight down north along the east wall to the ward.
slab("keep-door-sill", KX1 - T, KX1, DZ0, DZ1, 49, 48.2, "dressed")
slab("keep-forestair-head", KX1, KX1 + 1.5, DZ0 - 0.4, DZ1 + 0.4, 49, 0, "rubble")
steps("keep-forestair", KX1 + 0.75, -17.2, KX1 + 0.75, DZ1 + 0.4, 46, 49, 1.5, rise=0.1875, stone="dressed")
# What is seen of it: slits and windows (all dark), the door frames.
for (z, y) in [(-25.2, 45.4), (-19.4, 45.4)]: hole("slit", "keep-cellar-slit", KX0, z, y, y + 0.9, 0.12, W)
for y in (50.2, 54.3, 58.5):
    hole("window", "keep-window", KX1, -20.2, y, y + 1.3, 0.7, E); hole("window", "keep-window", 93.0, KZ0, y, y + 1.3, 0.7, S_)
    hole("slit", "keep-slit", KX0, -24.0, y, y + 1.0, 0.14, W); hole("slit", "keep-stair-slit", 94.0, KZ1, y + 0.6, y + 1.5, 0.12, N)
hole("doorframe", "keep-hall-door", KX1, (DZ0 + DZ1) / 2, 49, 51.2, DZ1 - DZ0, E)
hole("doorframe", "keep-walk-door", (WX0 + WX1) / 2, KZ0, 49, 51.2, WX1 - WX0, S_)
hole("brickarch", "keep-arch", KX0 + T, (SZ0 + SZ1) / 2, 44, 46.2, SZ1 - SZ0, E)       # seen from the cellar: brick in an old dressed arch
hole("roughbrick", "keep-arch-back", KX0, (SZ0 + SZ1) / 2, 44, 46.2, SZ1 - SZ0, W)      # seen from the stair: new brick, never pointed
DRESS.append(O(kind="vault", id="keep-cellar-vault", at=[(IX0 + IX1) / 2, (IZ0 + WELL) / 2], size=[IX1 - IX0, WELL - IZ0], spring=46.2, crown=48.2, axis="x", stone="rubble"))
DRESS.append(O(kind="hearth", id="keep-hall-hearth", at=[IX0, -23.0], y=49, width=2.0, facing=E, lit=0.5))

# =====================================================================================================================================
# The south curtain and its wall-walk (+50): from the Keep's south door a short length south, then east along the cliff's edge to the
# kirkyard's corner, then north as the kirkyard's wall to the chapel's west gable. The walk is the wall's top, its parapet on the outside.
LX0, LX1 = 96.5, 98.0                                    # the link's walk, x
slab("curtain-link", LX0, LX1, -34.5, KZ0 - 1.4, 50, 45, "rubble"); wall("curtain-link-parapet", LX0 - 0.4, LX0, -36.5, KZ0, 44, 51.1, "rubble")
steps("walk-door-steps", (LX0 + LX1) / 2, KZ0, (LX0 + LX1) / 2, KZ0 - 1.4, 49, 50, LX1 - LX0, rise=0.2, stone="dressed")
slab("walk-door-sill", WX0, WX1, KZ0, KZ0 + T, 49, 48.2, "dressed")
SWX1 = 180.5
slab("curtain-south", LX0, SWX1, -36.1, -34.5, 50, 45, "rubble"); wall("curtain-south-parapet", LX0 - 0.4, SWX1, -36.5, -36.1, 44, 51.1, "rubble")
# The kirkyard wall: its two gates under the walk (to the stables' end and to Waterton's).
GATES = [(-30.0, -28.6), (-17.0, -15.6)]
KW0, KW1 = 178.9, 180.5
at = -34.5
for (g0, g1) in GATES:
    slab("curtain-kirk", KW0, KW1, at, g0, 50, 45, "rubble")
    slab("curtain-kirk-arch", KW0, KW1, g0, g1, 50, 49.3, "dressed")
    at = g1
slab("curtain-kirk", KW0, KW1, at, -12.0, 50, 45, "rubble")
# (its parapet is one wall from the ground: where a gate passes under, its foot is opened)
opening("curtain-kirk-parapet", "z", -34.5, -8.0, KW0 - 0.4, KW0, 45, 51.1, [(g0, g1, 45, 49.3) for (g0, g1) in GATES])
# The walk's end is a ledge on the chapel's west gable (x 178.9 to 180): the ringer's. From it a door into the loft.
# The stair from the walk down to the ground, at the stables' east end, inside the curtain.
slab("walk-stair-head", 147.8, 149.0, -34.5, -33.3, 50, 49.6, "dressed")
steps("walk-stair", 149.0, -33.9, 155.3, -33.9, 50, 46, 1.2, rise=0.19, stone="dressed")

# =====================================================================================================================================
# The smithy and the stables: one range against the curtain, x 108 to 148. The smithy at its west end, open to the ward by a wide door,
# the forge against the curtain: the top's one fire.
RX0, RX1, RZ0, RZ1 = 108.0, 148.0, -34.5, -26.5
slab("range-floor", RX0, RX1, RZ0, RZ1, 46.05, 0, "flags")
wall("range-west", RX0, RX0 + 0.6, RZ0, RZ1, 46, 49.2); wall("range-east", RX1 - 0.6, RX1, RZ0, RZ1, 46, 49.2)
wall("range-cross", 120.0, 120.5, RZ0, RZ1 - 2.2, 46, 49.2)                                    # between smithy and stables: open at its north end
opening("range-north", "x", RX0, RX1, RZ1 - 0.6, RZ1, 46, 49.2, [(112.6, 114.4, 46, 48.4), (126.0, 127.4, 46, 48.3), (138.0, 139.4, 46, 48.3)], head="timber")
wall("smithy-half-door", 112.6, 113.5, RZ1 - 0.35, RZ1 - 0.25, 46, 48.4, "timber")                        # one leaf of the smithy's door stands shut
for k in range(5): wall("stall", 123.0 + 4.6 * k, 123.15 + 4.6 * k, RZ0, RZ0 + 2.6, 46, 47.5, "timber")
roof("range-roof", RX0, RX1, RZ0, RZ1, 49.2, 50.0, "x", crow=False, chimneys=[(110.0, -33.6, 51.4)])     # a lean-to against the curtain, under the walk's parapet
DRESS.append(O(kind="forge", id="forge", at=[110.6, -33.4], y=46.05, facing=N, lit=0.3))                # banked for the night: a dull red, no flame

# =====================================================================================================================================
# Waterton's Lodging: 10 by 6, two floors, the reader's. Door north to the ward; the upper floor by a hanging stair along the south wall.
PX0, PX1, PZ0, PZ1 = 166.0, 176.0, -8.0, -2.0
PT = 0.7
slab("waterton-floor", PX0, PX1, PZ0, PZ1, 47.05, 0, "flags")
slab("waterton-upper", PX0 + PT, PX1 - PT, PZ0 + PT + 1.1, PZ1 - PT, 50, 49.75, "timber")
slab("waterton-landing", PX1 - PT - 1.0, PX1 - PT, PZ0 + PT, PZ0 + PT + 1.1, 50, 49.75, "timber")
steps("waterton-stair", PX0 + PT + 1.0, PZ0 + PT + 0.55, PX1 - PT - 1.0, PZ0 + PT + 0.55, 47.05, 50, 1.1, rise=0.2, hang=0.3, stone="timber")
opening("waterton-north", "x", PX0, PX1, PZ1 - PT, PZ1, 47, 52.6, [(168.0, 169.2, 47, 49.2)], head="dressed")
wall("waterton-south", PX0, PX1, PZ0, PZ0 + PT, 47, 52.6); wall("waterton-west", PX0, PX0 + PT, PZ0, PZ1, 47, 52.6); wall("waterton-east", PX1 - PT, PX1, PZ0, PZ1, 47, 52.6)
roof("waterton-roof", PX0, PX1, PZ0, PZ1, 52.6, 55.4, "x", chimneys=[(PX0 + 0.35, -5.0, 56.6)])
hole("doorframe", "waterton-door", 168.6, PZ1, 47, 49.2, 1.2, N)
DRESS.append(O(kind="doorline", id="waterton-doorline", at=[168.6, PZ1], y=47.06, width=1.1, facing=N, lit=0.15))     # the reader's rushlight: a line under his door
hole("window", "waterton-window", 172.5, PZ1, 48.0, 49.0, 0.6, N); hole("window", "waterton-window", 171.0, PZ0, 50.9, 51.9, 0.6, S_)

# =====================================================================================================================================
# The chapel (20 by 7, +47) and what lies under it. Walls 0.9. West: a timber loft (+50) with the ringer's door from the walk's ledge on
# the gable and steep steps down to the floor (the bell-cote's ladder). South door to the kirkyard, north door to the Quadrangle.
# Against the north wall the stair's housing: a low stone house whose end is one slab, under the cross cut lower than the rest.
# Under the east part the undercroft (+42); south of the chapel, in the kirkyard, the lair whose slab turns.
CT = 0.9
NX0, NX1, NZ0, NZ1 = CX0 + CT, CX1 - CT, CZ0 + CT, CZ1 - CT                      # the nave, inside
UX0, UX1, UZ0, UZ1 = 186.0, 198.0, -11.0, -6.0                                  # the undercroft, inside
# the chapel stair: flight A down west under its housing, a landing, flight B back east, a passage to the undercroft's west door
AZ0, AZ1 = -7.1, NZ1                    # flight A's strip (against the north wall)
BZ0, BZ1 = -9.5, -8.3                   # flight B's strip
AX_HEAD, TURN, BX_FOOT = 185.4, 182.28, 184.44
MID = 44.05
LZ0, LZ1, LX0_, LX1_ = -14.3, -11.0, 192.0, 193.2                                # the lair's steps (the kirkyard's "ladder"), z and x
voids = [(NX0, UX0, BZ0, AZ1),                                                   # the stair's well
         (UX0, UX1, UZ0, UZ1),                                                   # the undercroft
         (LX0_, LX1_, -14.6, UZ0),                                               # the lair's shaft
         (196.0, 197.2, UZ1, -3.6),                                              # the north door's passage
         (UX1, 201.6, -10.8, -9.6)]                                              # the steps down, east
# the rock and footing round the voids, up to the chapel's floor (the strip south of the chapel is the kirkyard's turf)
slabs("chapel-ground", (CX0, CX1, CZ0, CZ1), voids, 47, 0, "flags")
slabs("kirkyard-strip", (CX0, CX1, -14.6, CZ0), voids, 47, 0, "turf")
# the floors of the voids
slab("stair-well-floor", NX0, UX0, BZ0, AZ1, 42, 0, "rock")
slab("stair-spine", TURN, UX0, BZ1, AZ0, 46.7, 0, "rubble")                      # the wall between the two flights
slab("undercroft-floor", UX0, UX1, UZ0, UZ1, 42, 0, "flags")
slab("lair-floor", LX0_, LX1_, -14.6, UZ0, 42, 0, "rock")
# the chapel's floor over them (thin over the stair, thick over the vault), open only under the stair's housing
HX0 = 183.0                                                                      # the housing's west end
slabs("chapel-floor", (NX0, UX0, BZ0, AZ1), [(HX0, AX_HEAD, AZ0, AZ1)], 47, 46.7, "flags")
slab("chapel-floor", UX0, UX1, UZ0, UZ1, 47, 46.2, "flags")
slab("lair-roof", LX0_, LX1_, CZ0, UZ0, 47, 45.75, "rubble")                      # the chapel's south wall footing bridges the lair's steps
# flight A (13 steps), the landing, flight B (9 steps)
steps("chapel-stair-a", AX_HEAD, (AZ0 + AZ1) / 2, TURN, (AZ0 + AZ1) / 2, 47, MID, AZ1 - AZ0, rise=0.227, stone="dressed")
slab("chapel-stair-landing", NX0, TURN, BZ0, AZ1, MID, 0, "dressed")
steps("chapel-stair-b", TURN, (BZ0 + BZ1) / 2, BX_FOOT, (BZ0 + BZ1) / 2, MID, 42, BZ1 - BZ0, rise=0.2278, stone="dressed")
# (the well's part under flight B's strip east of the landing and under flight A is closed by the flights' own blocks; the rest of the well is the passage)
# the housing over flight A's head: two side walls and a roof; its east end is the door (the slab)
wall("stair-house", HX0, AX_HEAD + 0.3, AZ0 - 0.3, AZ0, 47, 49.3, "dressed"); wall("stair-house", HX0 - 0.3, HX0, AZ0 - 0.3, AZ1, 47, 49.3, "dressed")
slab("stair-house-roof", HX0 - 0.3, AX_HEAD + 0.3, AZ0 - 0.3, AZ1, 49.3, 49.1, "dressed")
# the chapel's walls
opening("chapel-south", "x", CX0, CX1, CZ0, NZ0, 47, 51.5, [(189.4, 190.6, 47, 49.3)], head="dressed")
opening("chapel-north", "x", CX0, CX1, NZ1, CZ1, 47, 51.5, [(193.5, 194.7, 47, 49.3)], head="dressed")
opening("chapel-west", "z", CZ0, CZ1, CX0, NX0, 47, 53.0, [(-9.1, -7.9, 50, 51.9)], head="dressed")       # the gable: the roof's dress carries it on to the ridge
wall("chapel-east", NX1, CX1, CZ0, CZ1, 47, 51.5)
roof("chapel-roof", CX0, CX1, CZ0, CZ1, 51.5, 55.0, "x")
DRESS.append(O(kind="bellcote", id="bellcote", at=[CX0 + 0.45, -8.5], y=[55.0, 57.2], facing=W))
# the loft, the ledge on the gable, the steep steps (the ladder)
slab("chapel-loft", NX0, 183.6, NZ0, BZ0 + 0.0, 50, 49.8, "timber"); slab("chapel-loft", NX0, 182.6, BZ0, AZ0 - 0.3, 50, 49.8, "timber")
slab("ringers-ledge", KW0, CX0, -12.0, -7.4, 50, 49.6, "dressed"); slab("ringers-sill", CX0, NX0, -9.1, -7.9, 50, 49.6, "dressed")
wall("ringers-ledge-rail", KW0 - 0.4, KW0, -8.0, -7.4, 49.6, 51.1, "rubble"); wall("ringers-ledge-rail", KW0 - 0.4, CX0, -7.4, -7.0, 49.6, 51.1, "rubble")
steps("loft-ladder", 183.6, -10.3, 185.4, -10.3, 50, 47, 0.9, rise=0.375, hang=0.3, stone="timber")
LADDERS.append(O(link="wallwalk-chapel", foot=[185.4, -10.3, 47], head=[183.6, -10.3, 50]))
# the undercroft's walls are the rock round its void; its doors are gaps in that rock:
#   west, from the stair's passage (x 185.6 to 186 is the void's own edge: open, z -9.5 to -8.3 only)
slab("undercroft-west", UX0 - 0.4, UX0, BZ1, AZ1, 46.7, 0, "rubble")             # closes the well from the vault north of the passage
#   north, the Old Drain's side stair: a stub two metres long, for the palace's slice
slab("drain-stub", 196.0, 197.2, UZ1, -3.0, 42, 0, "rock"); slab("drain-stub-roof", 196.0, 197.2, UZ1, -3.0, 47, 44.3, "rubble")
#   east, steps going down into the dark (they end at a wall in this slice)
steps("undercroft-steps-down", UX1, -10.2, 201.6, -10.2, 42, 39.7, 1.2, rise=0.23, stone="rock")
slab("undercroft-steps-roof", UX1, CX1, -10.8, -9.6, 47, 44.2, "rubble"); slab("undercroft-steps-roof", CX1, 201.6, -10.8, -9.6, 47, 44.2, "turf")
#   south, the lair's steps from the kirkyard: steep (the ladder), under a small stone house whose south end is the slab that turns
slab("lair-sill", LX0_, LX1_, -14.6, LZ0, 47, 0, "dressed")
steps("lair-ladder", (LX0_ + LX1_) / 2, LZ0, (LX0_ + LX1_) / 2, LZ1, 47, 42, LX1_ - LX0_, rise=0.385, stone="rock")
LADDERS.append(O(link="graveyard-crypt", foot=[(LX0_ + LX1_) / 2, LZ1, 42], head=[(LX0_ + LX1_) / 2, LZ0, 47]))
wall("lair-house", LX0_ - 0.3, LX0_, -14.6, CZ0, 47, 49.2, "dressed"); wall("lair-house", LX1_, LX1_ + 0.3, -14.6, CZ0, 47, 49.2, "dressed")
slab("lair-house-roof", LX0_ - 0.3, LX1_ + 0.3, -14.6, CZ0, 49.4, 49.2, "dressed")
DRESS.append(O(kind="vault", id="undercroft-vault", at=[(UX0 + UX1) / 2, (UZ0 + UZ1) / 2], size=[UX1 - UX0, UZ1 - UZ0], spring=44.4, crown=46.2, axis="x", stone="rubble"))
# the twelve consecration crosses: eleven at one height, one cut lower, over the slab
crosses = [(x, NZ0, N) for x in (183.0, 186.5, 193.0, 196.5)] + [(x, NZ1, S_) for x in (190.5, 196.5)] + [(NX1, z, W) for z in (-10.0, -8.5, -7.0)] + [(NX0, -10.4, E), (NX0, -6.6, E)]
for i, (x, z, f) in enumerate(crosses): DRESS.append(O(kind="cross", id="cross-%d" % (i + 1), at=[x, z], y=49.0, facing=f))
DRESS.append(O(kind="cross", id="cross-low", at=[AX_HEAD + 0.3, (AZ0 + AZ1) / 2], y=48.2, facing=E, low=True))   # on the slab itself, a hand lower than the others' line
# What the eye finds where the story has something to read (place-looks.json): the reader's book open on its desk under his rushlight, against
# his north wall; an old chest tomb against the undercroft's south wall with the lamp before it; a candle end on every step of the stair beside it.
DRESS.append(O(kind="lectern", id="tide-book", at=[171.0, PZ1 - PT], y=[47.05], facing=-math.pi / 2))
DRESS.append(O(kind="tomb", id="old-tomb", at=[188.6, UZ0], y=[42], facing=math.pi / 2, width=2.1, lit=1.0))
for i in range(9):
    sx = TURN + (i + 0.5) * (BX_FOOT - TURN) / 9
    tops = [g["top"] for g in G if g.get("id") == "chapel-stair-b" and abs(g["at"][0] - sx) <= g["size"][0] / 2]
    if tops: DRESS.append(O(kind="candle", of="end", at=[round(sx + 0.03 * (i % 3 - 1), 3), BZ0 + 0.1 + 0.05 * (i % 2)], y=[round(max(tops), 4)]))
crosses_n = sum(1 for d in DRESS if d["kind"] == "cross")
for (x, z, y) in [(184.0, CZ0, 48.3), (187.5, CZ0, 48.3), (195.5, CZ0, 48.3), (186.0, CZ1, 48.3), (190.0, CZ1, 48.3)]:
    hole("lancet", "chapel-lancet", x, z, y, y + 2.0, 0.45, S_ if z == CZ0 else N)
hole("doorframe", "chapel-south-door", 190.0, CZ0, 47, 49.3, 1.2, S_); hole("doorframe", "chapel-north-door", 194.1, CZ1, 47, 49.3, 1.2, N)

# =====================================================================================================================================
# The kirkyard: turf, the Keiths' slabs and stones; its edges are the kirkyard wall (west), the chapel (north) and the cliff.
for i, (x, z, yaw) in enumerate([(184, -18, 0.1), (187.5, -22, -0.05), (190, -17.5, 0.0), (194.5, -20, 0.12), (198, -25, -0.1), (186, -27, 0.05), (192, -28.5, 0.0), (201, -17, 0.2)]):
    DRESS.append(O(kind="grave", id="grave-%d" % i, at=[x, z], y=47, yaw=yaw, upright=i % 3 == 0))

# =====================================================================================================================================
# The ward: eight months of a starved garrison on older ground. Nothing in it is a way-mark; three ways cross it and differ in light,
# cover and noise (proof.ways): the trodden way through the middle (open, silent turf, under the watch's lantern at the well); the hollow
# way along the north edge (sunk 1.3 m behind the rock's humps, black, but the garrison's midden lies in it: bones underfoot); and the old
# footings to the south (walls knee to breast high, dark, soft earth, within hearing of the stables' horses and the Keep's door).
NOISE = []
# the hollow way: a natural gully the garrison uses as its midden
slab("hollow", 106, 150, 40, 43.5, 44.7, 0, "earth")
ramp("hollow-west", 102, 106, 40, 43.5, 46, 44.7, "earth"); ramp("hollow-east", 150, 154, 40, 43.5, 44.7, 46, "earth")
for i, (x0, x1, z0, top) in enumerate([(106, 114, 37, 47.4), (114, 121.5, 36.5, 48.0), (122.5, 131, 37.5, 47.3), (131, 140, 36.5, 48.2), (141, 150, 37, 47.5)]):
    slab("outcrop-hump", x0, x1, z0, 40, top, 0, "rock"); slab("outcrop-hump", x0 + 1.2, x1 - 1.5, z0 + 0.8, 40, top + 0.45, 0, "rock")
DRESS.append(O(kind="bones", id="midden", at=[126, 41.75], size=[9, 3], y=44.7)); NOISE.append(O(name="bones", at=[126, 41.75], size=[9, 3.5], y=[44, 46.2], loud=4.0))
# rock breaking the turf elsewhere
for i, (x0, x1, z0, z1, top) in enumerate([(111, 115.5, 24, 27, 47.3), (133, 136, 30, 35.5, 47.7), (143, 148.5, 14, 17, 47.4), (150, 155, -2, 2, 47.2), (108, 112, 13, 17, 46.9)]):
    slab("outcrop", x0, x1, z0, z1, top, 0, "rock"); slab("outcrop", x0 + 0.8, x1 - 0.6, z0 + 0.7, z1 - 0.5, top + 0.5, 0, "rock")
# the gun platform by the pend head: rammed earth, its breastwork toward the Black Hill, two guns nobody stands at
slab("gun-platform", 89, 101, 39, 49, 46.9, 0, "earth"); ramp("gun-platform-ramp", 101, 104, 44.5, 48.5, 46.9, 46, "earth")
opening("breastwork", "z", 39, 49.6, 88, 89, 46, 48.2, [(41.6, 42.6, 46, 47.5), (45.4, 46.4, 46, 47.5)], stone="earth")
wall("breastwork", 89, 101, 49, 49.6, 46, 48.2, "earth")
for z in (42.1, 45.9): DRESS.append(O(kind="cannon", id="gun", at=[91.2, z], y=46.9, facing=W, cover=True))
# the kale yard: dug over, a dry-stone dyke round it, a gap south and a gap east
KY = (116.0, 134.0, 12.0, 26.0)
slab("kale-yard", KY[0], KY[1], KY[2], KY[3], 46.04, 0, "earth")
opening("kale-dyke", "x", KY[0], KY[1], KY[2], KY[2] + 0.5, 46, 46.9, [(124.0, 125.4, 46, 46.9)]); wall("kale-dyke", KY[0] + 2.6, KY[1], KY[3] - 0.5, KY[3], 46, 46.95)                                    # (its north-west corner has slid into the yard)
wall("kale-dyke", KY[0], KY[0] + 0.5, KY[2], KY[3] - 3.2, 46, 46.85); slab("fallen-stones", KY[0] + 0.3, KY[0] + 2.2, KY[3] - 2.6, KY[3] - 0.9, 46.3, 0, "rubble"); opening("kale-dyke", "z", KY[2], KY[3], KY[1] - 0.5, KY[1], 46, 46.9, [(18.0, 19.4, 46, 46.9)])
NOISE.append(O(name="dug earth", at=[125, 19], size=[17, 13], y=[45.5, 47.2], loud=0.5))
DRESS.append(O(kind="kale", id="kale", at=[125, 19], size=[16.5, 12.5], y=46.04))
# the well, its house, the trough; the watch's lantern hangs here
for (x0, x1, z0, z1) in [(137.0, 139.4, 3.0, 3.4), (137.0, 139.4, 5.0, 5.4), (137.0, 137.4, 3.4, 5.0), (139.0, 139.4, 3.4, 5.0)]: wall("well", x0, x1, z0, z1, 46, 46.9, "dressed")
DRESS.append(O(kind="well", id="well", at=[138.2, 4.2], y=46, house=True))
slab("trough", 141.0, 143.2, 6.0, 6.7, 46.6, 0, "dressed")
# the footings of an older range (the first castle's hall): what is left after its stone went into the curtain
def footing(x0, x1, z0, z1, high): wall("footing", x0, x1, z0, z1, 46, 46 + high)
FX0, FX1, FZ0, FZ1 = 106.0, 134.0, -12.0, 4.0
for (x0, x1, h) in [(FX0, 113, 1.3), (114.5, 125, 0.6), (125, 130.6, 1.4)]: footing(x0, x1, FZ1 - 0.8, FZ1, h)
for (x0, x1, h) in [(FX0, 118, 1.2), (119.5, FX1, 0.9)]: footing(x0, x1, FZ0, FZ0 + 0.8, h)
for (z0, z1, h) in [(FZ0 + 0.8, -4, 1.4), (-2.5, FZ1 - 0.8, 1.0)]: footing(FX0, FX0 + 0.8, z0, z1, h)
for (z0, z1, h) in [(FZ0 + 0.8, -1, 1.3), (0.5, 1.8, 0.7)]: footing(FX1 - 0.8, FX1, z0, z1, h)
slab("fallen-stones", 131.2, 133.6, 2.2, 3.7, 46.3, 0, "rubble")
for (z0, z1, h) in [(FZ0 + 0.8, -6, 1.1), (-4.5, FZ1 - 0.8, 1.4)]: footing(115.6, 116.4, z0, z1, h)
for (z0, z1, h) in [(FZ0 + 0.8, -2, 0.8), (-0.5, FZ1 - 0.8, 1.2)]: footing(124.6, 125.4, z0, z1, h)
for (x0, x1, z0, z1, h) in [(109, 110.4, -8, -7, 0.5), (120, 121, 1.2, 2.6, 0.45), (128.5, 130, -9, -8.2, 0.6)]: slab("fallen-stones", x0, x1, z0, z1, 46 + h, 0, "rubble")
# the burnt house: its walls stand, its roof lies in it (burnt for nothing: a spark from the forge, in January)
BX0, BX1, BZ0_, BZ1_ = 138.0, 147.0, -12.0, -5.0
opening("burnt-house", "x", BX0, BX1, BZ1_ - 0.7, BZ1_, 46, 48.6, [(142.0, 143.2, 46, 48.1)]); wall("burnt-house", BX0, BX1, BZ0_, BZ0_ + 0.7, 46, 48.9)
wall("burnt-house", BX0, BX0 + 0.7, BZ0_, BZ1_, 46, 49.6); wall("burnt-house", BX1 - 0.7, BX1, BZ0_, -9.5, 46, 49.2); wall("burnt-house", BX1 - 0.7, BX1, -8.0, BZ1_, 46, 47.9)
slab("burnt-floor", BX0, BX1, BZ0_, BZ1_, 46.03, 0, "earth")
DRESS.append(O(kind="burnt", id="burnt-roof", at=[(BX0 + BX1) / 2, (BZ0_ + BZ1_) / 2], size=[BX1 - BX0 - 1.4, BZ1_ - BZ0_ - 1.4], y=46.03, high=3.0))
NOISE.append(O(name="charred boards and slates", at=[(BX0 + BX1) / 2, (BZ0_ + BZ1_) / 2], size=[BX1 - BX0 - 1.4, BZ1_ - BZ0_ - 1.4], y=[45.5, 47.5], loud=1.6))
# stacks, sheds, the cart
slab("peat-stack", 116.5, 119.5, -25.6, -24.2, 47.5, 0, "earth"); slab("peat-stack", 104.7, 105.9, 5.0, 7.6, 47.3, 0, "earth")
slab("timber-stack", 122.0, 126.0, -22.6, -21.2, 47.3, 0, "timber"); slab("timber-stack", 150.5, 153.5, 18.6, 19.8, 47.0, 0, "timber")
for (x0, x1, z0, z1, door) in [(150.0, 154.5, 22.0, 26.0, "s"), (144.0, 148.0, 28.0, 31.0, "e")]:
    wall("shed", x0, x1, z1 - 0.15, z1, 46, 48.4, "timber"); wall("shed", x0, x0 + 0.15, z0, z1, 46, 48.4, "timber")
    if door == "s": opening("shed", "x", x0, x1, z0, z0 + 0.15, 46, 48.4, [(x0 + 1.6, x0 + 2.8, 46, 48.0)], stone="timber"); wall("shed", x1 - 0.15, x1, z0, z1, 46, 48.4, "timber")
    else: wall("shed", x0, x1, z0, z0 + 0.15, 46, 48.4, "timber"); opening("shed", "z", z0, z1, x1 - 0.15, x1, 46, 48.4, [(z0 + 0.9, z0 + 2.1, 46, 48.0)], stone="timber")
    DRESS.append(O(kind="roof", id="shed-roof", at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0], eave=48.4, ridge=49.0, axis="x", crowsteps=False, stone="timber", chimneys=[]))
slab("cart", 127.0, 129.4, 30.4, 31.6, 46.85, 0, "timber"); DRESS.append(O(kind="cart", id="cart", at=[128.2, 31.0], y=46, yaw=0.2, wheels=1))
# the trodden ways (seen only, and never the whole story: the hollow and the footings have none)
PATHS = [("way-round", [[114, 30], [122, 34.5], [132, 28.6]], 0.9), ("way-in", [[96, 33], [114, 30], [135, 28], [140.5, 9], [152, 8], [172, 22]], 2.2),
         ("way-keep", [[102, 31], [102.5, 5], [100.8, -17]], 1.3), ("way-smithy", [[102.6, -6], [104, -14], [113.5, -20], [113.5, -26]], 1.5),
         ("way-kirk", [[152, 8], [166, 3], [177.6, -2], [177.6, -16.3]], 1.1), ("way-stables", [[113.5, -22], [127, -25], [139, -25.5], [165, -25], [177, -29.3]], 1.3)]
for (name, pts, width) in PATHS: DRESS.append(O(kind="path", id=name, points=pts, width=width, stone="earth"))

# the living rock of the cliffs' faces over the ground's flat boxes (seen only; each line gone along with the rock on the left hand)
def crag(name, pts, y0, y1, sea=None):
    d = O(kind="crag", id=name, points=pts, y=[y0, y1])
    if sea is not None: d["sea"] = sea
    DRESS.append(d)
# (the sea faces go down under the drawn sea at -7 and are undercut at its line; the face over the gate court stands on the court)
crag("crag-south", [[45, -36.5], [58, -36.5]], -9, 38, -7); crag("crag-south", [[58, -36.5], [72, -36.5]], -9, 43, -7); crag("crag-south", [[72, -36.5], [205, -36.5]], -9, 46, -7)
crag("crag-east", [[205, -36.5], [205, -3]], -9, 47, -7); crag("crag-north", [[178.5, 50], [86.6, 50]], -9, 46, -7)
crag("crag-over-court", [[86.6, -5.6], [72, -5.6]], 26, 46); crag("crag-over-court", [[72, -5.6], [58, -5.6]], 26, 43); crag("crag-over-court", [[58, -5.6], [45, -5.6]], 26, 38)

# dressed corners (long and short work), and the Keep's two gun loops, cut into its cellar when guns came
def quoins(name, x0, x1, z0, z1, y0, y1, corners="swseNwne"):
    for (x, z, dx, dz) in [(x0, z0, -1, -1), (x1, z0, 1, -1), (x0, z1, -1, 1), (x1, z1, 1, 1)]:
        DRESS.append(O(kind="quoins", id=name, at=[x, z], y=[y0, y1], size=[dx, dz]))
quoins("keep-quoins", 88, 100, -28, -17, 44, 61.6); quoins("waterton-quoins", 166, 176, -8, -2, 47, 52.6); quoins("chapel-quoins", 180, 200, -12, -5, 47, 51.5)
quoins("burnt-quoins", 138, 147, -12, -5, 46, 47.9)
DRESS.append(O(kind="quoins", id="range-quoins", at=[108, -26.5], y=[46, 49.2], size=[-1, 1])); DRESS.append(O(kind="quoins", id="range-quoins", at=[148, -26.5], y=[46, 49.2], size=[1, 1]))
DRESS.append(O(kind="gunloop", id="keep-loop-east", at=[100, -26.2], y=[45.0, 45.3], width=0.7, facing=E))
DRESS.append(O(kind="gunloop", id="keep-loop-north", at=[94.5, -17], y=[45.0, 45.3], width=0.7, facing=N))

place = O(version=1, kind="story-place", id="dunnottar", slice=3, sea=1.0)
def box(x0, x1, z0, z1, y0=None, y1=None):
    b = O(at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0])
    if y0 is not None: b["y"] = [y0, y1]
    return b
place["bell"] = [round(CX0 + 0.45, 4), 55.6, -8.5]      # where it hangs in its cote (the story rings it at each rest)
place["areas"] = O([
    ("masonstair", [box(45, 88, SZ0, SZ1, 29, 46.2)]),
    ("keepcellar", [box(KX0, KX1, KZ0, KZ1, 43.5, 48.2)]),
    ("keephall", [box(KX0, KX1 + 1.5, KZ0, KZ1, 48.2, 61.4)]),
    ("keeproof", [box(KX0, KX1, KZ0, KZ1, 61.4, 67)]),
    ("crypt", [box(NX0, 201.6, -14.6, -3.6, 38, 46.75), box(192.3, 205, TOP_S, -8, -4, 42.3)]),
    ("chapel", [box(CX0, CX1, CZ0, CZ1, 46.75, 58), box(KW0, CX0, -12, -7.4, 49.5, 52)]),
    ("wallwalk", [box(LX0 - 0.4, LX1, -36.5, KZ0, 49.3, 53), box(LX0 - 0.4, SWX1, -36.5, -34.5, 49.3, 53), box(KW0 - 0.4, KW1, -36.5, -12, 49.3, 53), box(148.5, 156, -34.5, -33.3, 46.5, 53)]),
    ("stables", [box(RX0, RX1, RZ0, RZ1 + 3)]),
    ("priest", [box(PX0, PX1, PZ0, PZ1 + 2)]),
    ("graveyard", [box(KW1, 205, TOP_S, CZ0, 42.3, 70)]),
    ("ward", [box(86.6, 205, TOP_S, -3, 40, 70), box(86.6, 205, -3, TOP_N)])])
# (under the chapel and the kirkyard the rock is another part's from its own top down: what stands to the bottom here stands on that)
import make_dunnottar_deep as deep
for g in G:
    if g["kind"] != "slab" or g["bottom"] > 0.01: continue
    x0, x1, z0, z1 = g["at"][0] - g["size"][0] / 2, g["at"][0] + g["size"][0] / 2, g["at"][1] - g["size"][1] / 2, g["at"][1] + g["size"][1] / 2
    if x0 < deep.X0 - 0.01 or x1 > deep.X1 + 0.01 or z0 < deep.Z0 - 0.01 or z1 > deep.Z1 + 0.01: continue
    g["bottom"] = deep.SHAFT_TOP if x0 > deep.SHAFT_X - 0.01 else deep.DEEP_TOP
place["ground"] = G
# The doors: only the gated links have one. The bricked arch (opened first from the stair), the slab under the low cross, the lair's slab.
place["doors"] = [O(link="lionden-masonstair", at=[44.5, (SZ0 + SZ1) / 2], size=[0.4, SZ1 - SZ0], bottom=30, top=32, stone="flags"),
                  O(link="masonstair-keepcellar", at=[KX0 + T / 2, (SZ0 + SZ1) / 2], size=[0.5, SZ1 - SZ0], bottom=44, top=46.2, stone="brick"),
                  O(link="chapel-crypt", at=[AX_HEAD + 0.15, (AZ0 + AZ1) / 2], size=[0.3, AZ1 - AZ0], bottom=47, top=49.1, stone="flags"),
                  O(link="graveyard-crypt", at=[(LX0_ + LX1_) / 2, -14.45], size=[LX1_ - LX0_, 0.3], bottom=47, top=49.2, stone="flags")]
place["spots"] = [O(kind="rest", id="stables", at=[111.5, -31.5]), O(kind="rest", id="crypt", at=[190.0, -7.0]),
                  O(kind="open", id="masonstair-keepcellar", area="masonstair", at=[87.2, -21.5]),
                  O(kind="open", id="lionden-masonstair", area="lionden", at=[43.3, -21.5]), O(kind="open", id="lionden-masonstair", area="masonstair", at=[45.8, -21.5]),
                  O(kind="open", id="chapel-crypt", area="chapel", at=[186.6, -6.5]), O(kind="open", id="chapel-crypt", area="crypt", at=[184.6, -6.5]),
                  O(kind="open", id="graveyard-crypt", area="graveyard", at=[192.6, -15.4]), O(kind="open", id="graveyard-crypt", area="crypt", at=[192.6, -13.6])]
# Under cover: the Keep's floors, the range, Waterton's, the chapel and everything under the ground.
place["covered"] = [O(at=[94, -22.5], size=[12, 11], y=[43, 61.4]), O(at=[94, -22.5], size=[9.6, 8.6], y=[61.4, 66]), O(at=[128, -30.5], size=[40, 8], y=[45, 49.5]),
                    O(at=[171, -5], size=[10, 6], y=[46, 53]), O(at=[190, -8.5], size=[20, 7], y=[46.5, 52]), O(at=[191, -9], size=[22, 12], y=[37, 46.5]),
                    O(at=[66.5, -21.5], size=[43, 1.6], y=[29, 46.3])]
# Lights, each with its owner: the forge, the hall's hearth (low: the garrison saves its peat), the patrol's lantern stands at its post,
# the cellar's one candle, the tomb lamp, the chapel's two candles (one light), the reader's rushlight. The cap-house has none.
# "show": what the drawing puts there. ember: a dull red glow, no flame, nothing drawn (the kit's forge and hearth are its embers); lantern:
# the watch's, hung at the well's house (the kit draws its horn box; no post); candle: a small flame indoors, which must not light the
# far side of its room's walls (draw it with shadows or keep its range inside the room).
place["lights"] = [O(at=[110.6, -32.6], reach=4, lit=0.3, ember=True, show="ember"), O(at=[90.6, -23.0], reach=5, lit=0.4, y=49, ember=True, show="ember"),
                   O(at=[139.2, 4.4], reach=6, lit=0.4, show="lantern", y=46, high=1.9),
                   O(at=[92.0, -20.6], reach=3, lit=0.3, y=44, show="candle"), O(at=[190.0, -7.0], reach=4, lit=0.4, y=42, show="candle"), O(at=[197.5, -8.5], reach=3, lit=0.3, y=47, show="candle"),
                   O(at=[172.5, -4.0], reach=2.5, lit=0.25, y=50, show="candle")]
H = math.pi
place["men"] = [
    O(id="ward-1", area="ward", preset="dunnottarGuard", post=[135, 46, 28], facing=W, lantern=True, patrol=[[100, 33], [114, 30], [122, 34.5], [132, 28.6], [135, 28], [140.5, 9], [152, 8], [140.5, 9], [135, 28], [132, 28.6], [122, 34.5], [114, 30]]),
    O(id="ward-2", area="ward", preset="dunnottarMatchlock", post=[133, 46, 28.4], facing=W, patrol=[[98, 33], [112, 30.4], [121, 33.6], [131, 28.8], [133, 28.4], [139.4, 10.5], [150, 8], [139.4, 10.5], [133, 28.4], [131, 28.8], [121, 33.6], [112, 30.4]]),
    O(id="hall-1", area="keephall", preset="dunnottarSoldier", post=[93.5, 49, -24.5], facing=E),
    O(id="lookout", area="keeproof", preset="dunnottarMatchlock", post=[99.25, 62, -22.5], facing=E),
    O(id="walk-1", area="wallwalk", preset="dunnottarMatchlock", post=[120, 50, -35.3], facing=E, patrol=[[104, -35.3], [176, -35.3]]),
    O(id="walk-2", area="wallwalk", preset="dunnottarSoldier", post=[179.7, 50, -24], facing=N, patrol=[[179.7, -33], [179.7, -13]])]
# Who else is here by the design and is not stood yet (the level stands twelve men at most, and these only serve or sleep):
place["later"] = [O(id="hall-sleepers", area="keephall", count=4, note="pikemen off watch, asleep by the hearth"), O(id="smith", area="stables", at=[112.5, -31]),
                  O(id="groom", area="stables", at=[131, -31]), O(id="reader", area="priest", at=[172.5, -4.2, 50], note="in the chapel at each bell")]
MZ = (SZ0 + SZ1) / 2
place["proof"] = O(
    walks=[O(link="lionden-masonstair", floor=30, points=[[43, MZ], [47, MZ], [60, MZ], [84, MZ], [87.4, MZ]]),
           O(link="masonstair-keepcellar", floor=44, points=[[87.4, MZ], [90.5, MZ], [94, -23]]),
           O(link="keephall-keepcellar", floor=49, points=[[94, -23], [90.0, -21], [90.0, -19.1], [98.05, -19.1], [98.0, -21], [94, -23]]),
           O(link="pends-ward", points=[[84, 33], [88.5, 33], [96.5, 33], [104, 20]]),
           O(link="ward-keephall", points=[[104, 20], [100.75, -16.5], [100.75, -23.4], [97, -23.4], [94, -23]]),
           O(link="keephall-keeproof", floor=49, points=[[94, -23], [98.0, -21], [98.05, -19.1], [90.0, -19.1], [90.0, -21], [97.5, -21], [98.05, -19.1], [90.0, -19.1], [90.0, -21], [97.5, -21], [98.05, -19.1], [90.0, -19.1], [88.75, -19.1], [88.75, -27.25], [99.25, -27.25], [99.25, -22.5]]),
           O(link="keephall-wallwalk", floor=49, points=[[94, -23], [97.25, -25.5], [97.25, -28.2], [97.25, -30], [97.25, -35.3], [120, -35.3]]),
           O(link="wallwalk-stables", floor=50, points=[[120, -35.3], [148.4, -35.3], [148.4, -33.9], [155.6, -33.9], [150, -25], [139, -25.5], [138.7, -29]]),
           O(link="wallwalk-chapel", floor=50, points=[[148.4, -35.3], [179.7, -35.3], [179.7, -13], [179.45, -8.5], [181.5, -8.5], [183.0, -10.3], [185.8, -10.3], [188, -8.5]]),
           O(link="ward-stables", points=[[104, 20], [104, -14], [113.95, -20], [113.95, -29]]),
           O(link="ward-priest", points=[[104, 20], [104, 28], [114, 30], [135, 28], [140.5, 9], [152, 8], [168.6, 0], [168.6, -4]]),
           O(link="priest-graveyard", floor=47.05, points=[[168.6, -4], [168.6, 0], [177.5, -0.5], [177.6, -16.3], [181.5, -16.3], [186, -20]]),
           O(link="stables-graveyard", floor=46.05, points=[[138.7, -29], [138.7, -25.5], [165, -25], [177, -29.3], [181.5, -29.3], [186, -20]]),
           O(link="graveyard-chapel", points=[[186, -20], [190, -13.5], [190, -10.5], [188, -8.5]]),
           O(link="chapel-crypt", floor=47, points=[[188, -8.5], [186.6, -6.5], [184.9, -6.5], [181.6, -6.5], [181.6, -8.9], [184.8, -8.9], [187, -8.9], [190, -8]]),
           O(link="graveyard-crypt", points=[[186, -20], [192.6, -15.4], [192.6, -11.2], [190, -8]]),
           O(link="drain-crypt", floor=42, points=[[190, -8], [196.6, -6.5], [196.6, -3.8]]),
           ],
    # ways inside one area (no link of the level's): Waterton's upper floor, and the ward's three crossings from the pend head to the rise
    ways=[O(id="waterton-upper", area="priest", floor=47.05, points=[[168.6, -4], [167.2, -6.75], [174.8, -6.75], [174.8, -5.5], [172.5, -4.2]]),
          O(id="ward-middle", area="ward", light="the watch's lantern at the well", cover="none", noise="silent turf", points=[[96.5, 33], [114, 30], [135, 28], [140.5, 9], [152, 8], [166, 3]]),
          O(id="ward-hollow", area="ward", light="none", cover="sunk 1.3 m behind the humps", noise="the midden's bones: at loud 4 a walk carries 14 m in this rain and a creep less than half; the round turns in at the gap, 5 m off, so it is crossed while the lantern is at either end", points=[[96.5, 33], [103.5, 37], [103, 41.75], [128, 41.75], [153, 41.75], [158, 36], [166, 30]]),
          O(id="ward-footings", area="ward", light="the forge's dull glow across one gap", cover="walls knee to breast high", noise="plain turf; the stables' horses", points=[[96.5, 33], [103.5, 20], [104.5, -3.25], [112, -3.25], [116, -5.25], [121, -3], [125, -1.25], [130, -0.25], [136, -0.25], [142.6, -3], [142.6, -8.5], [148.5, -8.75], [160, -6], [166, 3]])],
    flights=STEPS)
place["dress"] = DRESS
place["ladders"] = LADDERS
place["noise"] = NOISE              # where the ground is loud or soft underfoot (the loader's form: name, at, size, y, loud = times as far a step is heard; later boxes win)
# The stone's names, for the look (the kit registers them): what each is on this rock.
place["stones"] = O(rock="the rock itself: red-brown pudding stone", turf="short wet turf over the rock", rubble="rubble walling of the same stone, wide lime joints",
                    dressed="dressed red sandstone: corners, door and window frames, steps, copes", brick="new brick, mortar never pointed", flags="stone flags",
                    slate="stone slates, wet", timber="oak boards and posts", earth="trodden earth")
place["stones"]["crag"] = "the rock itself where it is drawn as one crag surface over its solids and not as boxes"
def beside(path):
    """The other part's ground a man stands on, as [x0, x1, z0, z1, top] (a ramp: its higher end): the crag surface reads how high the rock stands over what lies beside it across the two files."""
    import os
    if not os.path.exists(path): return []
    with open(path, encoding="utf-8") as f: other = json.load(f)
    rows = []
    for g in other["ground"]:
        if g["kind"] == "wall" or g.get("bottom", 0) > 0.01 or str(g.get("id", "")).startswith("leaguer-"): continue
        (x, z), (sx, sz) = g["at"], g["size"]
        rows.append([round(x - sx / 2, 3), round(x + sx / 2, 3), round(z - sz / 2, 3), round(z + sz / 2, 3), round(max(g.get("from", 0), g.get("to", 0)) if g["kind"] == "ramp" else g["top"], 3)])
    return rows
place["beside"] = beside(out + "/place.json")
with open(out + "/place-top.json", "w", encoding="utf-8", newline="\n") as f:
    json.dump(place, f, ensure_ascii=False, indent=1); f.write("\n")
print("dunnottar top:", len(G), "solids,", len(STEPS), "flights,", len(DRESS), "dress,", len(place["men"]), "men,", crosses_n, "crosses")
