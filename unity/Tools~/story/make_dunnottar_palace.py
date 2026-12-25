"""Dunnottar, the palace and what lies under it, as place data:   python make_dunnottar_palace.py OUTDIR    writes OUTDIR/place-palace.json.
The Bowling Green, the Water Gate and the way down to the Postern, the Silver House, the West Range (seven lodgings, the gallery over them),
the Quadrangle with its cistern, the North Range (kitchens, the Great Chamber over them, the leads), the North-East Wing on its own crag, the
Long Cellar, the brewhouse and the Sergeant; under them the lower vault, the Old Drain, the Thieves' Hole, and the way in from the Sea-Gate.
Same form and same space as make_dunnottar_place.py (kind story-place): x east, z north, heights in metres above low water.
The plan is the ruin's: three ranges round a court of about 27 by 40 m, the west range's seven like doors with the gallery over, the north
range on vaults with an arched pend through its west end, the cistern toward the court's east side, a wing at the north-east on the cliff.
The rock is one mass with the rooms and stairs cut out of it (`Rock`): each void is a box of air, a stair a run of them, and what is left is
written as slabs, so a floor is always the top of what stands under it."""
import json, sys, math, collections
O = collections.OrderedDict
out = sys.argv[1]
G, STEPS, DRESS, LADDERS = [], [], [], []
B = -6.0
r4 = lambda v: round(v, 6)
def solid(kind, name, x0, x1, z0, z1, bottom, top, stone):
    if x1 - x0 < 1e-3 or z1 - z0 < 1e-3 or top - bottom < 1e-3: return
    G.append(O(kind=kind, at=[r4((x0 + x1) / 2), r4((z0 + z1) / 2)], size=[r4(x1 - x0), r4(z1 - z0)], yaw=0, top=r4(top), bottom=r4(bottom), id=name, stone=stone))
def slab(name, x0, x1, z0, z1, top, bottom, stone="rubble"):
    if x1 - x0 < 1e-3 or z1 - z0 < 1e-3: return
    solid("slab", name, x0 - 5e-4, x1 + 5e-4, z0 - 5e-4, z1 + 5e-4, bottom, top, stone)       # (half a millimetre over its neighbours: no hairline to step into)
def wall(name, x0, x1, z0, z1, bottom, top, stone="rubble"): solid("wall", name, x0, x1, z0, z1, bottom, top, stone)
def opening(name, axis, a0, a1, c0, c1, bottom, top, gaps, stone="rubble"):
    """A wall along `axis` from a0 to a1, c0 to c1 thick, with gaps (g0, g1, sill, lintel) left open."""
    at = a0
    def piece(p0, p1, b, t, s=stone):
        if axis == "x": wall(name, p0, p1, c0, c1, b, t, s)
        else: wall(name, c0, c1, p0, p1, b, t, s)
    for (g0, g1, sill, lintel) in sorted(gaps):
        # (a door over a lower floor has its threshold: a floor through the wall's thickness, and under it the wall)
        door = sill > bottom + 0.2 and lintel - sill >= 1.95
        piece(at, g0, bottom, top)
        if door:
            low = bottom if sill - bottom <= 1 else sill - 0.3
            if axis == "x": slab(name + "-sill", g0, g1, c0, c1, sill, low, "dressed")
            else: slab(name + "-sill", c0, c1, g0, g1, sill, low, "dressed")
            piece(g0, g1, bottom, low)
        else: piece(g0, g1, bottom, sill)
        if top - lintel > 0.4: piece(g0, g1, lintel, lintel + 0.3, "dressed"); piece(g0, g1, lintel + 0.3, top)
        else: piece(g0, g1, lintel, top, "dressed")
        at = g1
    piece(at, a1, bottom, top)
def steps(name, x0, z0, x1, z1, y0, y1, width, rise=0.19, hang=0.4, base=None, stone="dressed"):
    """A flight from (x0, z0) at y0 to (x1, z1) at y1, along x or z: it hangs, `hang` thick, or stands on `base`."""
    if y1 < y0: x0, z0, x1, z1, y0, y1 = x1, z1, x0, z0, y1, y0
    n = max(1, int(round((y1 - y0) / rise))); dx, dz = (x1 - x0) / n, (z1 - z0) / n
    for i in range(n):
        top, ax, az = y0 + (y1 - y0) * (i + 1) / n, x0 + dx * i, z0 + dz * i
        lap = 1.2 if i < n - 1 else 1
        bx, bz = (x1, z1) if base is not None else (ax + dx * lap, az + dz * lap)
        bottom = base if base is not None else top - hang
        if abs(dx) > abs(dz): slab(name, min(ax, bx), max(ax, bx), z0 - width / 2, z0 + width / 2, top, bottom, stone)
        else: slab(name, x0 - width / 2, x0 + width / 2, min(az, bz), max(az, bz), top, bottom, stone)
    STEPS.append(O(id=name, foot=[r4(x0), r4(z0), r4(y0)], head=[r4(x1), r4(z1), r4(y1)], width=width, steps=n))
def hole(kind, name, x, z, y0, y1, width, facing, lit=0.0): DRESS.append(O(kind=kind, id=name, at=[r4(x), r4(z)], y=[r4(y0), r4(y1)], width=width, facing=facing, lit=lit))
def roof(name, x0, x1, z0, z1, eave, ridge, axis, chimneys=()):
    DRESS.append(O(kind="roof", id=name, at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0], eave=eave, ridge=ridge, axis=axis, crowsteps=True, stone="slate", chimneys=[[r4(v) for v in c] for c in chimneys]))
def quoins(name, x, z, dx, dz, y0, y1):
    """A dressed corner at (x, z), the kit's form: (dx, dz) the two ways out of the corner, each -1 or 1."""
    DRESS.append(O(kind="quoins", id=name, at=[x, z], y=[y0, y1], size=[dx, dz]))
def dress(**piece): DRESS.append(O(piece))
E, N, W, S = 0.0, math.pi / 2, math.pi, -math.pi / 2

# ---- The rock and what is cut out of it ------------------------------------------------------------------------------------------------------
class Rock:
    """A mass standing from B up to `top` over a rectangle, with boxes of air cut out of it."""
    def __init__(self, name, x0, x1, z0, z1, top, stone="rock"):
        self.name, self.stone, self.cells = name, stone, [((x0, x1, z0, z1), [(B, top)])]
    def cut(self, x0, x1, z0, z1, y0, y1):
        cells = []
        for (a0, a1, c0, c1), spans in self.cells:
            i0, i1, k0, k1 = max(a0, x0), min(a1, x1), max(c0, z0), min(c1, z1)
            if i1 - i0 < 1e-4 or k1 - k0 < 1e-4 or all(t <= y0 + 1e-6 or b >= y1 - 1e-6 for b, t in spans): cells.append(((a0, a1, c0, c1), spans)); continue
            if i0 - a0 > 1e-4: cells.append(((a0, i0, c0, c1), spans))
            if a1 - i1 > 1e-4: cells.append(((i1, a1, c0, c1), spans))
            if k0 - c0 > 1e-4: cells.append(((i0, i1, c0, k0), spans))
            if c1 - k1 > 1e-4: cells.append(((i0, i1, k1, c1), spans))
            left = []
            for b, t in spans:
                if t <= y0 or b >= y1: left.append((b, t)); continue
                if b < y0 - 1e-4: left.append((b, y0))
                if t > y1 + 1e-4: left.append((y1, t))
            cells.append(((i0, i1, k0, k1), left))
        self.cells = cells
    def stair(self, name, x0, z0, x1, z1, y0, y1, width, high=2.3, rise=0.19, proof=True):
        """A stair cut from (x0, z0) at y0 to (x1, z1) at y1, along x or z: each tread its own height of air."""
        if y1 < y0: x0, z0, x1, z1, y0, y1 = x1, z1, x0, z0, y1, y0
        n = max(1, int(round((y1 - y0) / rise))); dx, dz = (x1 - x0) / n, (z1 - z0) / n
        for i in range(n):
            floor = y0 + (y1 - y0) * (i + 1) / n
            ax, az = x0 + dx * i, z0 + dz * i; bx, bz = ax + dx, az + dz
            if abs(dx) > abs(dz): self.cut(min(ax, bx), max(ax, bx), z0 - width / 2, z0 + width / 2, floor, floor + high)
            else: self.cut(x0 - width / 2, x0 + width / 2, min(az, bz), max(az, bz), floor, floor + high)
        if proof: STEPS.append(O(id=name, foot=[r4(x0), r4(z0), r4(y0)], head=[r4(x1), r4(z1), r4(y1)], width=width, steps=n))
    def write(self):
        # (neighbours of the same height joined, so that the stairs' cuts do not shred the mass)
        cells = [(tuple(round(v, 6) for v in r), tuple((round(b, 4), round(t, 4)) for b, t in s)) for r, s in self.cells if s]
        joined = True
        while joined:
            joined = False
            for (lo, hi, k0, k1) in ((0, 1, 2, 3), (2, 3, 0, 1)):
                by = collections.defaultdict(list)
                for r, s in cells: by[(r[k0], r[k1], s)].append(r)
                cells = []
                for (a, b, s), rects in by.items():
                    rects.sort(key=lambda r: r[lo]); run = list(rects[0])
                    for r in rects[1:]:
                        if abs(r[lo] - run[hi]) < 1e-4: run[hi] = r[hi]; joined = True
                        else: cells.append((tuple(run), s)); run = list(r)
                    cells.append((tuple(run), s))
        for (x0, x1, z0, z1), spans in cells:
            for b, t in spans: slab(self.name, x0, x1, z0, z1, t, b, self.stone)
def ring(cx, cz, r, turns=30):
    """A round room as boxes laid over each other, their edge in small steps that keep within r * (pi / 4 / turns) of the circle's own line."""
    for i in range(turns):
        a, b = math.pi / 2 * i / turns, math.pi / 2 * (i + 1) / turns
        yield cx - r * (math.cos(a) + math.cos(b)) / 2, cx + r * (math.cos(a) + math.cos(b)) / 2, cz - r * (math.sin(a) + math.sin(b)) / 2, cz + r * (math.sin(a) + math.sin(b)) / 2
def eight(cx, cz, r):
    """An eight-sided room as four boxes laid over each other."""
    c = r * (math.sqrt(2) - 1)
    for a, b in ((r, c), (r * 0.86, c + r * 0.14), (r * 0.72, c + r * 0.28), (c, r)): yield cx - a, cx + a, cz - b, cz + b

QY, KY, UP, EAVE, LEADS = 45.0, 44.0, 50.0, 55.3, 56.0        # the court, the kitchens and cellars, the upper floors, the wall heads, the leads
rock = Rock("palace-rock", 178.5, 220.4, -3.0, 48.5, QY)
# ---- The Thieves' Hole (+10): eight-sided, 17 across, under the cistern -----------------------------------------------------------------------
TX, TZ, HY = 201.5, 28.0, 10.0
for b in eight(TX, TZ, 8.5): rock.cut(*b, HY, 17)
# from the Sea-Gate's chamber: a door in its north wall, a stair up beside the hole, a turn, a door into its north side
rock.cut(209.4, 220.4, 20, 24, 4, 7)
rock.cut(210, 211.4, 24, 25.2, 4, 6.4); rock.stair("seagate-stair", 210.7, 25.2, 210.7, 37, 4, HY, 1.4)
rock.cut(202.2, 211.4, 37, 38.6, HY, HY + 2.4); rock.cut(202.2, 203.8, 36, 37, HY, HY + 2.4)
# ---- The Old Drain: one long turn of stairs round the rock south of the hole, from +10 to the place where five ways meet, +41 -------------------
DW, MEET = 1.8, 41.0
rock.cut(200.8, 202.2, 15.1, 20, HY, HY + 2.4); rock.cut(200.8, 207.9, 15.1, 16.9, HY, HY + 2.4)
run = [(207, 15.1, 207, 2.9), (206.1, 2, 189.9, 2), (189, 2.9, 189, 15.1), (189.9, 16, 204, 16)]
length, y = sum(abs(c - a) + abs(d - b) for a, b, c, d in run), HY
for i, (a, b, c, d) in enumerate(run):
    y1 = y + (MEET - HY) * (abs(c - a) + abs(d - b)) / length
    rock.stair("drain-%d" % (i + 1), a, b, c, d, y, y1, DW); y = y1
    if i < 3: tx, tz = [(207, 2), (189, 2), (189, 16)][i]; rock.cut(tx - 0.9, tx + 0.9, tz - 0.9, tz + 0.9, y, y + 2.4)
rock.cut(204, 208, 12.6, 20, MEET, MEET + 2.8)                # where they meet: a low chamber, water going down its floor
rock.cut(196, 197.2, -3.0, 13.2, 42, 44.3); rock.cut(196, 199, 12.8, 14.4, 42, 44.3); rock.stair("undercroft-stair", 204, 13.6, 199, 13.6, MEET, 42, 1.6)   # to the undercroft's stub
WORN = 3                                                      # to the lodgings: the fourth door, the middle one of the seven, its stair along the room's south side
LZ = 19.4
rock.stair("lodging-stair", 180.6, LZ, 188.6, LZ, QY, MEET, 1.1); rock.cut(188.6, 204, LZ - 0.55, LZ + 0.55, MEET, MEET + 2.2)
rock.cut(200.9, 202.3, 19.9, 21.7, MEET, MEET + 2.2)          # to the cistern: a door in its side, above the water
rock.cut(208, 212.6, 15.2, 16.8, MEET, MEET + 2.2); rock.cut(211.2, 212.6, 16.8, 24, MEET, MEET + 2.2)   # to the lower vault
rock.stair("trap-steps", 211.9, 24, 211.9, 28.5, MEET, 39, 1.4); rock.cut(211.2, 215.9, 28.5, 30, 39, 41.2)
# ---- The cistern: a round basin, 15 across, 7.6 deep ------------------------------------------------------------------------------------------------
CX, CZ, CR, CY, WATER = 201.0, 29.0, 7.5, QY - 7.6, 40.4
for b in ring(CX, CZ, CR): rock.cut(*b, CY, QY + 1)
rock.cut(206.0, 209.9, 24, 25.4, CY, QY + 1)
# ---- The cellars -------------------------------------------------------------------------------------------------------------------------------
rock.cut(191, 209.6, 41, 48, KY, QY + 1); rock.stair("kitchen-steps", 199, 41, 199, 40, KY, QY, 1.4, rise=0.34, proof=False); rock.stair("pend-slope", 188.5, 48.5, 188.5, 40, KY, QY, 3.0, rise=0.25, proof=False)
rock.cut(209.6, 210.4, 46.4, 47.6, KY + 0.35, QY + 1); rock.cut(210.4, 211.2, 46.4, 47.6, KY + 0.7, QY + 1)   # the kitchens' back door, two steps up
rock.cut(215.8, 220.4, 25.2, 41, KY, QY + 1); rock.cut(216.6, 217.8, 23.4, 25.2, 44.6, QY + 1); rock.cut(216.6, 217.8, 24.3, 25.2, 44.3, QY + 1)   # the Long Cellar, 15.8 by 4.6, and two steps down to it
rock.cut(215.9, 219.9, 27, 33, 39, 42.4); rock.stair("cellar-ladder", 216.5, 33, 216.5, 36.6, 39, KY, 1.2, high=6, rise=0.385, proof=False)       # the lower vault; its trapdoor and ladder
LADDERS.append(O(link="whigs-lowvault", foot=[216.5, 33, 39], head=[216.5, 36.6, KY]))
# ---- The privy's shaft: broken corbels round a pillar, each over half a metre under the last (a man steps down so far, and never up), then a stone
# gutter to the hole's vault and the vault's fallen stones ---------------------------------------------------------------------------------------------
PX0, PZ0, CELL, FOOT, DROPS = 216.0, 43.4, 0.9, 15.2, 63
PX1, PZ1 = PX0 + 3 * CELL, PZ0 + 3 * CELL
rock.cut(PX0, PX1, PZ0, PZ1, FOOT, QY + 1)
rock.stair("gutter", 206.0, 44.75, PX0, 44.75, 12.7, FOOT, 1.5, high=2.4, proof=False); rock.cut(204.6, 206.0, 35.4, 45.5, 12.7, 15.1); rock.cut(204.6, 206.0, 32.5, 35.4, HY, 15.1)
rock.write()
RING = [(1, 2), (2, 2), (2, 1), (2, 0), (1, 0), (0, 0), (0, 1), (0, 2)]            # north, then round by the east: the last lies at the gutter's mouth
SHAFT = []
for i in range(DROPS):
    (cx, cz), y = RING[i % 8], UP - (UP - FOOT) * (i + 1) / DROPS
    x0, z0 = PX0 + CELL * cx, PZ0 + CELL * cz
    if i < DROPS - 1: slab("shaft-ledge", x0, x0 + CELL, z0, z0 + CELL, y, y - 0.35, "dressed")
    SHAFT.append((r4(x0 + CELL / 2), r4(z0 + CELL / 2)))
wall("shaft-pillar", PX0 + CELL, PX0 + 2 * CELL, PZ0 + CELL, PZ0 + 2 * CELL, FOOT, UP - 0.1, "dressed")
for i in range(4): slab("fallen-stones", 204.6, 206.0, 35.4 - 0.45 * (i + 1), 35.4 - 0.45 * i, 12.7 - 0.54 * (i + 1), HY, "rock")
# the overflow: steps down inside the cistern's south side to the drain's door
steps("cistern-steps", 209.9, 24.7, 202.4, 24.7, QY, MEET, 1.4, base=CY); slab("cistern-stand", 200.7, 202.4, 21.4, 25.4, MEET, CY, "dressed"); slab("cistern-stand", 202.4, 207, 21.4, 24.0, MEET, CY, "dressed"); slab("cistern-stand", 195.6, 200.7, 21.4, 24.01, MEET, CY, "dressed")
# and on down under the water, the way it was drawn from and cleaned: whoever falls in climbs out by them
steps("cistern-draw", 200.7, 24.7, 195.7, 24.7, MEET, CY, 1.4, rise=0.24, base=CY)
# ---- The crag of the North-East Wing, out over the foot of the rock; the edges over the sea's cliffs (place-sea.json, to +43) --------------------------------
slab("wing-crag", 210, 222, 48.5, 57, KY, B, "rock"); slab("wing-base", 210, 222, 48.5, 57, UP, KY, "rubble")
slab("cliff-edge", 220.4, 222, -3, 48.5, KY, 43, "rock"); slab("cliff-edge", 178.5, 187, 48.5, 50, KY + 0.5, 43, "rock"); slab("cliff-edge", 190, 210, 48.5, 50, KY + 0.5, 43, "rock"); slab("pend-sill", 187, 190, 48.5, 50, KY, 43, "flags"); slab("wing-edge", 220.4, 221, 43, 48.5, QY, KY, "rubble")

# =====================================================================================================================================
T = 0.9
# ---- The West Range: seven like doors to the court, the gallery over them -------------------------------------------------------------------------
WX0, WX1, WZ0, WZ1 = 178.5, 186.2, 2.0, 40.0
IX0, IX1 = WX0 + T, WX1 - T
pitch = (WZ1 - WZ0 - T) / 7
rooms = [(WZ0 + T + pitch * k, WZ0 + pitch * (k + 1)) for k in range(7)]
mid = [(a + b) / 2 for a, b in rooms]
opening("west-court", "z", WZ0, WZ1, IX1, WX1, QY, UP - 0.3, [(m - 1.2, m, QY, QY + 2.1) for m in mid])
opening("west-court-upper", "z", WZ0, WZ1, IX1, WX1, UP - 0.3, EAVE, [(m + 0.05, m + 1.15, UP + 0.9, UP + 2.6) for m in mid])
wall("west-back", WX0, IX0, WZ0, WZ1, QY, UP - 0.3)
opening("west-back-upper", "z", WZ0, WZ1, WX0, IX0, UP - 0.3, EAVE, [(m - 0.55, m + 0.55, UP + 0.9, UP + 2.6) for m in mid])
for k in range(6): wall("west-cross", IX0, IX1, rooms[k][1], rooms[k + 1][0], QY, UP - 0.3)
opening("west-south", "x", WX0, WX1, WZ0, WZ0 + T, QY, EAVE, [(IX0 + 0.4, IX0 + 1.6, UP, UP + 2.1)])
opening("west-north", "x", WX0, WX1, WZ1 - T, WZ1, QY, EAVE, [(182.0, 183.4, UP, UP + 2.1)])
# (a low bed of boards for each sleeper, his head to the room's north wall; his post is under his hips)
BED, BEDS = QY + 0.14, [(k, 180.6 + 2.6 * s) for k in (0, 1, 2, 4, 5) for s in (0, 1)]
for k, x in BEDS: slab("bed", x - 0.45, x + 0.45, rooms[k][1] - 2.1, rooms[k][1] - 0.12, BED, QY, "timber"); dress(kind="straw", id="bed-straw", at=[r4(x), r4(rooms[k][1] - 1.11)], size=[0.9, 1.98], y=[BED, BED + 0.05])
slab("gallery-floor", IX0, IX1, WZ0 + T, WZ1 - T, UP, UP - 0.3, "timber"); slab("roof-floor-west", WX0, WX1, WZ0, WZ1, LEADS, EAVE, "slate")
for k, m in enumerate(mid):
    hole("doorframe", "lodging-door-%d" % (k + 1), WX1, m - 0.6, QY, QY + 2.1, 1.2, E); hole("slit", "lodging-slit", WX1, m + 1.3, QY + 1.1, QY + 2.1, 0.4, E)
    hole("window", "gallery-window-court", WX1, m + 0.6, UP + 0.9, UP + 2.6, 1.1, E, 0.6); hole("window", "gallery-window-green", WX0, m, UP + 0.9, UP + 2.6, 1.1, W, 0.6)
    dress(kind="hearth", id="lodging-hearth-%d" % (k + 1), at=[IX0, r4(m + 0.8)], y=[QY, QY + 1.3], width=1.2, facing=E, lit=0.0)
LATER = [O(id="worn-threshold", area="lodgings", at=[WX1 - 0.45, r4(mid[WORN] - 0.6), QY], note="the middle door's threshold is worn hollow and its lintel black with lamp smoke; the other six are like it and are not")]
wall("roof-mass-west", 179.2, 185.6, 3.4, 39.6, LEADS, 58.6, "slate"); roof("west-roof", WX0, WX1, WZ0, WZ1, LEADS, 59.6, "z", [(WX1 - 0.3, b + 0.45, 62.0) for a, b in rooms[:6]])
# ---- The north-west corner over solid ground: the gallery's end, the turret stair to the leads --------------------------------------------------------
NZ0, NZ1 = 40.0, 49.0
slab("corner-base", WX0, WX1, NZ0, NZ1, UP, QY, "rubble"); wall("corner-west", WX0, IX0, NZ0, NZ1, UP, EAVE); wall("corner-north", IX0, WX1, NZ1 - T, NZ1, UP, EAVE)
steps("turret-1", 184.9, 47.4, 180.4, 47.4, UP, UP + 2.3, 1.2); slab("turret-turn", IX0, 180.4, 45.4, 48.1, UP + 2.3, UP + 1.9, "dressed"); steps("turret-2", 180.4, 46.0, 186.2, 46.0, UP + 2.3, LEADS - 0.4, 1.2, rise=0.2)
wall("turret-cheek", 180.4, 184.6, 45.2, 45.4, UP, UP + 1.6, "dressed")
slab("roof-floor-corner", WX0, WX1, NZ0, 45.4, LEADS, EAVE, "slate"); slab("roof-floor-corner", WX0, 181.6, 45.4, NZ1, LEADS, EAVE, "slate"); slab("roof-floor-corner", 181.6, WX1, 46.6, NZ1, LEADS, EAVE, "slate")
for (a, b, c, d) in [(181.4, 181.6, 45.4, 46.6), (181.4, 186.4, 45.2, 45.4), (181.4, 186.4, 46.6, 46.8)]: wall("turret-head", a, b, c, d, LEADS, LEADS + 2.2)
slab("turret-cap", 181.4, 186.4, 45.2, 46.8, LEADS + 2.5, LEADS + 2.2, "slate")
# ---- The North Range: the pend, the kitchens on their vaults, the Great Chamber over all --------------------------------------------------------------
RX0, RX1 = 186.2, 210.0
opening("north-court", "x", RX0, 211.2, NZ0, NZ0 + 1.0, KY, UP - 0.4, [(187, 190, KY, QY + 2.6), (198.3, 199.7, KY, QY + 2.0), (194.0, 195.0, QY + 1.2, QY + 2.0)])
opening("north-court-upper", "x", RX0, 211.0, NZ0, NZ0 + 1.0, UP - 0.4, EAVE, [(x, x + 1.2, UP + 0.9, UP + 2.9) for x in (192, 197, 202, 206.5)])
opening("north-cliff", "x", RX0, 211.2, 48.0, NZ1, KY, UP - 0.4, [(187, 190, KY, KY + 2.6)])
opening("north-cliff-upper", "x", RX0, 211.0, 48.0, NZ1, UP - 0.4, EAVE, [(x, x + 1.1, UP + 0.9, UP + 2.7) for x in (190, 196, 202)])
wall("pend-side", 186.2, 187, 41, 48, KY, UP - 0.4); wall("pend-side", 190, 191, 41, 48, KY, UP - 0.4)
opening("kitchen-east", "z", 41, 48, 209.6, 211.2, KY, UP - 0.4, [(46.4, 47.6, KY, QY + 2.0)])
wall("kitchen-cross", 201.8, 202.6, 41, 44, KY, UP - 0.4); wall("kitchen-cross", 201.8, 202.6, 45.4, 48, KY, UP - 0.4)
# the service stair in the kitchens' east bay, greasy at hand height; the Great Chamber's floor is open over it, behind a screen
SVX = 203.0
steps("service-stair", 203.9, 41.7, 208.6, 41.7, KY, KY + 2.6, 1.2); slab("service-turn", 208.4, 209.6, 41, 43.7, KY + 2.6, KY + 2.2, "dressed"); steps("service-stair-2", 208.4, 43.05, 202.6, 43.05, KY + 2.6, UP, 1.2)
slab("great-floor", 186.2, 209.6, 43.7, 48, UP, UP - 0.4, "timber"); slab("great-floor", 186.2, 202.6, 41, 43.7, UP, UP - 0.4, "timber"); slab("great-floor", 209.6, 211, 43, 48, UP, UP - 0.4, "timber"); wall("service-screen", SVX, 209.6, 43.7, 43.9, UP, UP + 1.1, "timber")   # (chest high: the hall is seen from the stair's head, and a man who stoops is not)
# (what a man walks round and hides behind: drawn from these ids by the kit)
slab("board-great", 192.2, 198.8, 44.25, 45.15, UP + 0.765, UP, "timber"); slab("board-kitchen", 193.6, 197.6, 43.4, 44.3, KY + 0.765, KY, "timber"); slab("tun-brewhouse", 217.85, 219.55, -0.65, 1.05, QY + 1.0, QY, "timber")
opening("great-west", "z", NZ0, NZ1, WX1, 187.0, UP, EAVE, [(42.6, 44.0, UP, UP + 2.2), (45.4, 46.6, UP + 3.0, EAVE)]); opening("great-east", "z", NZ0, NZ1, 209.6, 211.0, UP, EAVE, [(46.4, 47.6, UP, UP + 2.1)])
slab("roof-floor-north", 187.4, 211, NZ0, NZ1, LEADS, EAVE, "slate"); slab("roof-floor-north", 186.2, 187.4, NZ0, 45.2, LEADS, EAVE, "slate"); slab("roof-floor-north", 186.2, 187.4, 46.8, NZ1, LEADS, EAVE, "slate"); slab("turret-top", 186.2, 187.4, 45.2, 46.8, LEADS - 0.2, EAVE, "slate")
wall("roof-mass-north", 188.4, 209.6, NZ0 + 0.4, 46.4, LEADS, 58.6, "slate"); roof("north-roof", 188.4, 209.6, NZ0, 46.6, LEADS, 60.0, "x", [(188.9, 43.3, 62), (209.1, 43.3, 62)])
for x in (192, 197, 202, 206.5): hole("window", "great-window", x + 0.6, NZ0, UP + 0.9, UP + 2.9, 1.2, S, 0.9)
for x in (190, 196, 202): hole("window", "great-window-sea", x + 0.55, NZ1, UP + 0.9, UP + 2.7, 1.1, N, 0.9)
hole("doorframe", "kitchen-door", 199, NZ0, QY, QY + 2.0, 1.4, S); hole("doorframe", "pend-arch", 188.5, NZ0, QY, QY + 2.6, 3.0, S)
dress(kind="hearth", id="kitchen-hearth", at=[196, 48.0], y=[KY, KY + 1.9], width=3.4, facing=S, lit=1.0); dress(kind="hearth", id="great-hearth", at=[199.6, 41.0], y=[UP, UP + 1.6], width=1.8, facing=N, lit=0.6)
dress(kind="vault", id="kitchen-vault", at=[196.4, 44.5], size=[10.8, 7], y=[KY, 49.4], spring=46.4, crown=49.2, axis="x", stone="rubble")
# ---- The way to the lit window: from the leads down the north face by a hanging stair, a ledge round the wing's corner ------------------------------------
steps("window-stair", 208.8, 49.65, 197.5, 49.65, UP + 0.4, LEADS, 1.3); slab("window-ledge", 208.8, 211, 49, 55.6, UP + 0.4, UP, "dressed"); slab("window-stair-head", 196.2, 197.5, 49, 50.3, LEADS, LEADS - 0.4, "dressed")
# ---- The North-East Wing: a vestibule off the Great Chamber, the King's Chamber, the privy -------------------------------------------------------------
for (a, b, c, d) in [(211, PX0, 43.0, 48.5), (PX1, 222, 43.0, 48.5), (PX0, PX1, PZ1, 48.5), (PX0, PX1, 43.0, PZ0)]: slab("wing-floor", a, b, c, d, UP, UP - 0.4, "timber")
wall("wing-under", 221, 222, 43, 48.5, KY, UP - 0.4); opening("wing-under", "x", 211.2, 222, 42.0, 43, KY, UP - 0.4, [(212.8, 214.2, QY, QY + 2.1)])
for (a, b, c, d) in [(PX0 - 0.6, PX0, PZ0 - 0.6, PZ1 + 0.6), (PX1, PX1 + 0.6, PZ0 - 0.6, PZ1 + 0.6), (PX0, PX1, PZ0 - 0.6, PZ0), (PX0, PX1, PZ1, PZ1 + 0.6)]: wall("shaft-wall", a, b, c, d, QY, UP - 0.4)
opening("wing-west", "z", 42, 57, 211, 211.8, UP, EAVE, [(46.4, 47.6, UP, UP + 2.1), (53.2, 54.6, UP + 0.4, UP + 2.4)])
wall("wing-east", 221, 222, 42, 57, UP, EAVE); wall("wing-north", 211.8, 221, 56, 57, UP, EAVE); wall("wing-south", 211.8, 221, 42, 43, UP, EAVE)
opening("kings-south", "x", 211.8, 221, 48.6, 49.6, UP, EAVE, [(212.6, 213.8, UP, UP + 2.1), (216.9, 218.0, UP, UP + 2.0)])
wall("kings-east", 218.2, 219.0, 49.6, 56, UP, EAVE); wall("privy-west", 215.0, 215.4, 43, 48.6, UP, EAVE, "timber")
slab("roof-floor-wing", 211, 222, 42, 57, LEADS, EAVE, "slate"); wall("roof-mass-wing", 213.4, 221.4, 47.4, 56.6, LEADS, 58.4, "slate"); roof("wing-roof", 213.0, 222, 47, 57, LEADS, 59.8, "x", [(221.4, 52, 61.5)])
hole("window", "kings-window", 211, 53.9, UP + 0.4, UP + 2.4, 1.4, W, 1.0); hole("window", "kings-window-sea", 222, 53.0, UP + 0.9, UP + 2.3, 1.0, E, 0.0)
dress(kind="chest", id="the-chest", at=[217.2, 55.2], y=[UP], facing=S); dress(kind="stain", id="brown-stain", at=[222, 25.8], y=[4, KY], width=1.6, facing=E)
# ---- The Long Cellar: its walls, its one window toward the sea, the two bars that shine -------------------------------------------------------------------
wall("cellar-west", 214.8, 215.8, 24.2, 42, KY, 48.6); wall("cellar-north", 215.8, 220.4, 41, 42, KY, 48.6)
opening("cellar-east", "z", 24.2, 42, 220.4, 222, KY, 48.6, [(25.3, 26.5, KY + 0.3, KY + 2.3)]); opening("cellar-south", "x", 215.8, 220.4, 24.2, 25.2, KY, 48.6, [(216.6, 217.8, KY, QY + 1.8)])
slab("cellar-roof", 214.8, 222, 24.2, 42, 49.0, 48.6, "slate"); hole("window", "cellar-window", 222, 25.9, KY + 0.3, KY + 2.3, 1.2, E)
dress(kind="bars", id="worn-bars", at=[222, 25.9], y=[KY + 0.3, KY + 2.3], width=1.2, facing=E, note="two bars shine where hands have worked them"); dress(kind="vault", id="cellar-vault", at=[218.1, 33.1], size=[4.6, 15.8], y=[KY, 48.6], spring=46.4, crown=48.5, axis="z", stone="rubble")
# ---- The East Range: brewhouse and bakehouse, the Sergeant's room at its north end; the household's back way along the cellar to the kitchens ---------------------
EX0, EX1, EZ0, EZ1 = 213.0, 222.0, -3.0, 24.2
opening("east-court", "z", EZ0, EZ1, EX0, EX0 + T, QY, 49.6, [(4, 5.4, QY, QY + 2.1), (17, 18.2, QY, QY + 2.1), (9.5, 10.5, QY + 1.1, QY + 2.0), (12.5, 13.5, QY + 1.1, QY + 2.0)])
wall("east-sea", 221, EX1, EZ0, EZ1, KY, 49.6); wall("east-south", EX0, EX1, EZ0, EZ0 + T, QY, 49.6); slab("east-floor-edge", 220.4, 221, EZ0, EZ1, QY, KY, "rubble")
opening("east-cross", "x", EX0 + T, 221, 15.2, 16.0, QY, 49.6, [(219.2, 220.4, QY, QY + 2.0)]); opening("east-north", "x", EX0, 214.8, EZ1, EZ1 + 1.0, QY, 49.6, [(213.4, 214.6, QY, QY + 2.0)])
slab("roof-floor-east", EX0, EX1, EZ0, EZ1, 50.0, 49.6, "slate"); roof("east-roof", EX0, EX1, EZ0, EZ1, 50.0, 53.4, "z", [(221.6, 10, 55.5), (221.6, 20, 55)])
opening("back-way-west", "z", 25.2, 42, 212.2, 213.0, QY, 47.7, [(26, 27.2, QY, QY + 2.0)]); slab("back-way-roof", 212.2, 214.8, 25.2, 42, 48.0, 47.7, "slate")
wall("back-way-corner", 211.2, 212.2, 41.0, 42, QY, 47.7)
hole("doorframe", "brewhouse-door", EX0, 4.7, QY, QY + 2.1, 1.4, W); hole("doorframe", "sergeant-door", EX0, 17.6, QY, QY + 2.1, 1.2, W); hole("window", "bakehouse-window", EX0, 10, QY + 1.1, QY + 2.0, 1.0, W, 0.7); hole("window", "bakehouse-window", EX0, 13, QY + 1.1, QY + 2.0, 1.0, W, 0.4)
dress(kind="hearth", id="bread-oven", at=[221, 10], y=[QY, QY + 1.4], width=2.2, facing=W, lit=0.8)
# ---- The court's south side: the chapel's step brought down, the old wall between it and the kirkyard ---------------------------------------------------------
steps("chapel-steps", 194.1, 1.0, 194.1, -3.0, QY, 47, 2.2, base=QY - 0.5); opening("court-south", "x", 188.5, EX0, -3.0, -2.2, QY, 49.6, [(193.0, 195.2, QY, 49.6)])
# ---- The Silver House: from the green down to the court, and up past the muster roll to the gallery --------------------------------------------------------
VZ0, VZ1, SX1 = -3.0, 2.0, 188.5
opening("silver-west", "z", VZ0, VZ1, WX0, IX0, QY, 53.4, [(-0.3, 0.9, 47, 49.1)]); wall("silver-south", IX0, SX1, VZ0, VZ0 + 0.7, QY, 53.4)
opening("silver-east", "z", VZ0, VZ1 + T, SX1 - T, SX1, QY, 53.4, [(-2.15, -0.95, QY, QY + 2.1)]); wall("silver-north", WX1, SX1 - T, VZ1, VZ1 + T, QY, 53.4)
slab("silver-landing", IX0, 181.4, VZ0 + 0.7, VZ1, 47, QY, "flags"); steps("silver-down", 185.6, -1.55, 181.4, -1.55, QY, 47, 1.4, base=QY - 0.3); steps("silver-up", 181.4, 0.6, 186.8, 0.6, 47, UP, 1.4)
slab("treasury-floor", 186.8, SX1 - T, VZ0 + 0.7, VZ1, UP, UP - 0.3, "timber"); slab("treasury-floor", IX0, 186.8, VZ0 + 0.7, -0.15, UP, UP - 0.3, "timber"); slab("treasury-floor", IX0, 181.4, -0.15, VZ1, UP, UP - 0.3, "timber")
slab("silver-roof-floor", WX0, SX1, VZ0, VZ1, 53.9, 53.4, "slate"); roof("silver-roof", WX0, SX1, VZ0, VZ1 + 0.4, 53.9, 56.6, "x", [(179, -0.5, 58)])
# (the slates are no floor: the leads end at a low parapet, and nobody comes down among the rafters)
wall("roof-mass-silver", WX0, WX1, VZ0, VZ1, 53.9, LEADS + 0.6, "slate"); wall("roof-mass-silver", WX1, SX1, VZ0, VZ1 + T, 53.9, LEADS + 0.6, "slate"); wall("leads-parapet", WX0, WX1, WZ0, WZ0 + 0.3, LEADS, LEADS + 0.7)
hole("doorframe", "silver-door-green", WX0, 0.3, 47, 49.1, 1.2, W); hole("doorframe", "silver-door-court", SX1, -1.55, QY, QY + 2.1, 1.2, E); hole("window", "silver-window", WX0, -1.6, UP + 1, UP + 2.2, 0.8, W, 0.5)
# ---- The Water Gate: out of the pend onto a ledge built along the cliff, up to the green, down to the postern ----------------------------------------------
slab("gate-ledge", 162, 190.6, 50, 53.4, KY, KY - 1.4, "rubble"); wall("gate-ledge-rail", 150.2, 190.6, 53.4, 53.9, 36.5, KY + 1.1); wall("gate-ledge-end", 190.0, 191.0, 49.0, 53.9, KY - 1.4, KY + 2.4)
slab("green-step", 169.4, 171.4, 50, 51.3, 47, KY - 1.4, "rubble"); steps("green-stair", 177.4, 50.65, 171.4, 50.65, KY, 47, 1.3)
opening("water-gate", "z", 50.0, 53.4, 185.4, 186.2, KY, KY + 3.4, [(50.9, 52.5, KY, KY + 2.5)], "dressed")
steps("postern-stair", 150.2, 52.35, 162, 52.35, 38, KY, 2.0); slab("postern-stand", 148.0, 150.2, 50, 53.4, 38, 37, "rubble"); wall("postern-stair-side", 150.2, 162, 50.8, 51.3, 37, KY + 1.0)
opening("postern-yett-wall", "z", 50, 53.9, 148, 148.5, 38, 41, [(51.2, 52.6, 38, 40.2)], "dressed")
# (only the corners that stand free: the ranges run into one another at the rest. Before, each was written as a box's middle and size, which the kit reads as
# one corner in the middle of the range: a stack of dressed stones 30 m long stood in the gallery)
quoins("west-quoins", WX0, NZ1, -1, 1, QY, EAVE); quoins("silver-quoins", WX0, VZ0, -1, -1, QY, 53.4); quoins("silver-quoins", SX1, VZ0, 1, -1, QY, 53.4); quoins("silver-quoins", SX1, VZ1 + T, 1, 1, QY, 53.4)
quoins("wing-quoins", 211, 57, -1, 1, UP, EAVE); quoins("wing-quoins", 222, 57, 1, 1, KY, EAVE); quoins("wing-quoins", 222, 42, 1, -1, 49.0, EAVE); quoins("east-quoins", EX1, EZ0, 1, -1, QY, 49.6)
dress(kind="rockwrap", id="wing-crag-wrap", at=[216, 52.75], size=[12, 8.5], y=[0, KY], sides="nwe", out=0.6, width=1.5)

# =====================================================================================================================================
def box(x0, x1, z0, z1, y0=None, y1=None, **more):
    b = O(at=[r4((x0 + x1) / 2), r4((z0 + z1) / 2)], size=[r4(x1 - x0), r4(z1 - z0)])
    if y0 is not None: b["y"] = [y0, y1]
    b.update(more); return b
place = O(version=1, kind="story-place", id="dunnottar", slice=4, sea=1.0)
place["pools"] = [box(CX - CR, CX + CR + 1.5, CZ - CR, CZ + CR, CY - 0.1, WATER, name="the cistern")]
place["areas"] = O([
    ("watergate", [box(148.2, 191.2, 49.1, 53.9, 37.5, 46.9), box(186.2, 190.5, 40.5, 50, 43.5, 49.5)]),
    ("silver", [box(178.5, 188.5, -3, 2, 44.5, 54)]),
    ("gallery", [box(178.5, 186.6, 2, 49, 49.6, 55.4)]),
    ("lodgings", [box(178.5, 186.2, 2, 40, 42.4, 49.6)]),
    ("roofs", [box(178.5, 222, 1, 57, 55.4, 64), box(196.1, 211.0, 48.9, 57.2, 49.9, 56)]),
    ("greatchamber", [box(186.6, 211.0, 40, 49, 49.6, 55.4), box(211.0, 215.2, 42, 48.8, 49.6, 55.4), box(202.6, 209.6, 41, 43.8, 47.4, 49.7)]),
    ("litroom", [box(211.0, 222, 42, 57, 49.6, 55.4)]),
    ("kitchen", [box(190.5, 210.2, 40.5, 49, 43.5, 49.6)]),
    ("whigs", [box(214.8, 222, 24.7, 42, 42.6, 49)]),
    ("lowvault", [box(214.2, 220.4, 26, 37, 38.5, 42.6)]),
    ("eastrange", [box(213, 222, -3, 24.7, 44, 51), box(212.2, 214.8, 24, 42.6, 44.5, 48), box(210.2, 221, 41, 48.5, 44, 48)]),
    ("sump", [box(192.5, 210.0, 19, 37, 9.5, 18), box(202, 211.5, 36.4, 38.7, 9.5, 12.6), box(209.5, 211.6, 33, 37, 9.35, 12.6), box(204.5, 218.7, 35.3, 46.0, 12.6, 18), box(215.4, 219.3, 42.8, 46.7, 12.6, 49.6)]),
    ("quad", [box(186.2, 213.0, -3, 40.5, 44.4, 60), box(193, 210.5, 23.6, 37, 37, 44.4)]),
    ("drain", [box(186.2, 214.5, -3.7, 30.2, 9.5, 44.4)]),
    ("green", [box(158, 178.5, 4, 50, 45.5, 60), box(169, 171.6, 49, 51.4, 46.9, 60), box(172, 178.5, -2, 4, 45.5, 60)]),
    ("ward", [box(86.6, 158, -36.5, 50), box(158, 178.5, -36.5, 4), box(178.5, 205, -36.5, -3, 46, 60)])])
place["ground"] = G
place["later"] = LATER + [O(id="muster-roll", area="silver", at=[187.2, -1.8, UP], note="the muster roll, nine months unpaid, and the order that brought the Honours here")]
place["doors"] = [O(link="watergate-postern", at=[148.25, 51.9], size=[0.5, 1.4], bottom=38, top=40.2, stone="iron"),
                  O(link="eastrange-whigs", at=[217.2, 24.4], size=[1.2, 0.4], bottom=KY, top=QY + 1.8),
                  O(link="greatchamber-litroom", at=[213.2, 49.1], size=[1.2, 0.4], bottom=UP, top=UP + 2.1),
                  O(link="lowvault-drain", at=[214.0, 29.25], size=[0.4, 1.5], bottom=39, top=41.2, stone="flags")]
def spot(kind, id, x, z, y, **more): s = O(kind=kind, id=id, at=[x, z], y=y); s.update(more); return s
place["spots"] = [spot("rest", "kitchen", 195.4, 45.6, KY), spot("take", "bowl", 192.6, 43, KY, area="kitchen")] + \
                 [spot("act", k, TX - 3, TZ, HY, reach=2.2) for k in ("leave_branks",)] + \
                 [spot("open", "watergate-postern", 149.4, 51.9, 38, area="watergate"), spot("open", "eastrange-whigs", 217.2, 23.0, QY, area="eastrange"), spot("open", "eastrange-whigs", 217.2, 26.0, KY, area="whigs"),
                  spot("open", "greatchamber-litroom", 213.2, 47.8, UP, area="greatchamber"), spot("open", "greatchamber-litroom", 213.2, 50.4, UP, area="litroom"), spot("open", "lowvault-drain", 215.4, 29.25, 39, area="lowvault")]
# (the ring hangs at the Sergeant's belt, the lock is on the man in the Hole: level.json names them, the hand finds them)
# How it sounds under a foot. The household's boards talk, the gallery's most of all, but for a strip along its joists' ends; straw and turf keep quiet.
place["noise"] = [box(186.2, 213, -3, 40, 44.5, 46.5, name="wet cobble stone", loud=1.2), box(158, 178.5, 4, 50, 46, 48.5, name="lawn grass", loud=0.6),
                  box(179.4, 185.3, 2.9, 39.1, 49.7, 51, name="gallery boards", loud=2.0), box(179.4, 180.3, 2.9, 39.1, 49.7, 51, name="gallery boards over the wall's head", loud=0.9),
                  box(179.4, 185.3, 2.9, 39.1, 44.5, 46, name="soft straw", loud=0.6), box(187, 209.6, 41, 48, 49.7, 51, name="boards", loud=1.4), box(191, 209.6, 41, 48, 43.5, 45, name="kitchen flags stone", loud=1.0),
                  box(178.5, 222, 1, 57, 55.6, 57.5, name="wet slate stone", loud=1.5), box(196, 211, 49, 56, 50, 56, name="wet slate stone", loud=1.3), box(215.8, 220.4, 25.2, 41, 43.5, 45, name="soft straw", loud=0.7),
                  box(186, 215, -3, 37, 9, 44, name="wet stone, water going down", loud=1.1), box(193, 210, 19.5, 36.5, 9.5, 11.5, name="soft straw", loud=0.5), box(211.8, 218.2, 49.6, 56, 49.7, 51, name="boards", loud=1.6), box(179.4, 188, -2.3, 2, 49.7, 51, name="boards", loud=1.5)]
place["covered"] = [box(178.5, 222, 2, 49, 49.6, 55.4), box(211, 222, 42, 57, 49.6, 55.4), box(178.5, 186.2, 2, 40, 42, 49.6), box(186.2, 211.2, 40, 49, 43, 49.6), box(213, 222, -3, 42, 43, 49.6), box(211.2, 222, 24.2, 48.5, 44, 48),
                    box(178.5, 188.5, -3, 2, 44, 53.4), box(178.5, 222, -3, 46.5, 3, 44.4)]
# Every light has an owner and a reason. The gallery's candles stand in its windows; the lamp in the wing is trimmed each night to be seen.
def light(x, z, reach, lit, y, show): return O(at=[r4(x), r4(z)], reach=reach, lit=lit, y=y, show=show)
place["lights"] = [light(195.4, 46.6, 9, 0.8, KY, "ember"), light(184.6, 50.4, 6, 0.6, KY, "lantern"), light(199.6, 42, 8, 0.6, UP, "ember"), light(192, 45.5, 7, 0.9, UP, "candle"), light(204, 46, 7, 0.9, UP, "candle"), light(212.4, 53.9, 7, 0.9, UP, "lantern"),
                   light(219.6, 10, 7, 0.7, QY, "ember"), light(216.5, 20.5, 5, 0.6, QY, "candle"), light(187, -1, 4, 0.6, UP, "lantern"), light(199, 38.8, 4, 0.35, QY, "lantern"), light(218, 38, 3, 0.25, KY, "candle"), light(203, 35.2, 4, 0.2, HY, "candle")] + \
                  [light(182.4, m, 4.2, 0.55, UP, "candle") for m in mid]
# ---- Who is there. Under arms: one at the Water Gate, three crossing the court, two in the gallery, the clerk, the Lieutenant and six, the Sergeant and two.
# Asleep in the lodgings: ten off watch, in five of the seven rooms; the worn door's room is the Sergeant's store and nobody sleeps there.
M = []
def man(id, area, preset, x, y, z, facing, outfit, design, name, style=None, patrol=None, kind=None, sleeps=False):
    m = O(id=id, area=area, preset=preset, post=[r4(x), y, r4(z)], facing=facing)
    if patrol: m["patrol"] = patrol
    if kind: m["kind"] = kind
    m["outfit"] = [outfit, design]
    if style: m["style"] = style
    m["name"] = name
    if sleeps: m["sleeps"] = True
    M.append(m)
G_, S_, K_, SV, PR = "dunnottarGuard", "dunnottarSoldier", "dunnottarMatchlock", "dunnottarServant", "vaultPrisoner"
man("water-gate-1", "watergate", K_, 184, KY, 52, W, "scotsGarrison", 1, "Dod Moncur")
man("court-1", "quad", S_, 190, QY, 10, E, "scotsPike", 3, "Sim Keith", "pike", [[190, 8], [190, 36]])
man("court-2", "quad", K_, 210.6, QY, 36, W, "scotsGarrison", 4, "Allan Dunbar", None, [[191.8, 38.4], [210.6, 38.4], [211.4, 14], [191.8, 12]])
man("court-3", "quad", K_, 206, QY, 6, W, "scotsGarrison", 0, "Will Reith", None, [[206, 4], [198, 4], [191, 5]])
man("gallery-1", "gallery", S_, 181.4, UP, 8, N, "scotsPike", 1, "Archie Barclay", "pike", [[181.4, 5], [181.4, 37]])
man("gallery-2", "gallery", K_, 184, UP, 34, S, "scotsGarrison", 5, "Colin Fraser", None, [[184, 37], [184, 5]])
man("clerk", "silver", G_, 187.1, UP, -1.4, W, "scotsBuff", 2, "Master Hay, clerk", "armingSword")
man("lieutenant", "greatchamber", G_, 205, UP, 46, W, "scotsHarness", 0, "The Lieutenant", "armingSword", [[205, 46], [191, 46]])
for i, (x, z, o, d, n, st) in enumerate([(208, 46.9, "scotsPike", 0, "Geordie Tait", "halberd"), (208, 45.0, "scotsPike", 2, "Sandy Leith", "halberd"), (195.5, 43.4, "scotsGarrison", 2, "Robin Cargill", None), (201, 44.4, "scotsPike", 1, "Mungo Scott", "pike"),
                                         (190, 42.2, "scotsGarrison", 3, "Johnnie Weir", None), (189.4, 47.2, "scotsPike", 3, "Peter Innes", "pike")]):
    man("great-%d" % (i + 1), "greatchamber", K_ if o == "scotsGarrison" else S_, x, UP, z, W if x > 200 else E, o, d, n, st)
man("sergeant", "eastrange", G_, 217.5, QY, 20, W, "scotsBuff", 1, "Sergeant Gordon", "armingSword"); man("ropes-end", "eastrange", G_, 215.4, QY, 12, W, "scotsBuff", 0, "Corporal Bisset", "halberd"); man("brewhouse-1", "eastrange", S_, 216, QY, 5, W, "scotsPike", 2, "Eck Paterson", "pike")
who = ["Davie Ross", "Tam Young", "Hob Elder", "Rory Munro", "Ned Forbes", "Patrick Hog", "Jamie Low", "Andrew Mair", "Dand Kerr", "Watty Shaw"]
for i, (k, s) in enumerate([(k, s) for k in (0, 1, 2, 4, 5) for s in (0, 1)]):
    pike = i % 2 == 0
    man("sleeper-%d" % (i + 1), "lodgings", S_ if pike else K_, 180.6 + 2.6 * s, BED, rooms[k][1] - 1.15, S, "scotsPike" if pike else "scotsGarrison", i % 4 if pike else [6, 7, 8, 1, 4][i // 2], who[i], "halberd" if pike else None, sleeps=True)
man("cook", "kitchen", SV, 197.4, KY, 46.4, N, "scotsFolk", 9, "Bessie the cook", kind="servant"); man("scullion", "kitchen", SV, 206.5, KY, 46, W, "scotsFolk", 7, "Marion", kind="servant"); man("turnspit", "kitchen", PR, 193.2, KY, 46.8, E, "scotsFolk", 3, "Wee Alec", kind="servant")
for i, (z, o, d, n) in enumerate([(28.5, "scotsGarrison", 9, "An unpaid soldier"), (30.4, "scotsFolk", 1, "An unpaid soldier"), (32.2, "scotsFolk", 3, "An unpaid soldier"), (38.2, "scotsFolk", 2, "An unpaid soldier"), (39.6, "scotsFolk", 4, "A fisher of the haven"), (36.6, "scotsFolk", 1, "A one-eyed trooper")]):
    man("held-%d" % (i + 1), "whigs", PR, 219.4, KY, z, W, o, d, n, kind="servant")
man("brother", "sump", "noname", TX - 3.4, HY, TZ, E, "scotsBranks", 0, "A man in the branks", "unskilled", kind="thing")
# At the feeding bell (low water, one bell in four) the Sergeant is down in the Hole with the bowl, a lantern by him.
[m for m in M if m["id"] == "sergeant"][0].update(hours=[O(bells=[1, 5], area="sump", post=[TX - 0.6, HY, TZ + 3.4], facing=-2.4)])
# The man in the branks is John Mill of the garrison: freed, he is seen to be.
[m for m in M if m["id"] == "brother"][0].update(freed=O(outfit=["scotsGarrison", 9], name="John Mill"))
place["men"] = M
place["dress"], place["ladders"] = DRESS, LADDERS
D = lambda k: r4(mid[k] - 0.6)
def way(link, floor, *points): return O(link=link, floor=floor, points=[list(p) for p in points])
place["proof"] = O(
    walks=[way("ward-green", 46, (152, 8), (166, 14), (170, 30)), way("green-watergate", 47, (170, 30), (170.4, 49), (170.4, 50.65), (178.4, 50.65), (178.6, 51.7), (182, 51.7)),
           way("watergate-quad", KY, (182, 51.7), (188.5, 51.7), (188.5, 38), (189, 34)), way("watergate-postern", KY, (182, 51.7), (178.6, 52.3), (149.4, 52.2), (149.4, 51.9), (145, 51.9)),
           way("green-silver", 47, (170, 30), (174, 3), (177.4, 0.3), (180.4, 0.3)), way("silver-quad", 47, (180.4, 0.3), (180.4, -1.55), (187, -1.55), (190, -1.5), (190.6, 6)),
           way("silver-gallery", 47, (180.4, 0.6), (187.1, 0.6), (187.1, -1.2), (180.4, -1.2), (180.4, 5)), way("chapel-quad", 47, (190, -8), (194.1, -8), (194.1, 4)),
           way("quad-lodgings", QY, (190, 8), (190, D(0)), (184, D(0))), way("lodgings-drain", QY, (184, D(WORN)), (180.1, D(WORN)), (180.1, LZ), (204.9, LZ), (205.4, 17)),
           way("gallery-greatchamber", UP, (182.7, 6), (182.7, 43.3), (190, 43.3)), way("gallery-roofs", UP, (182.7, 38), (182.7, 44), (185.5, 44.6), (185.5, 47.4), (179.9, 47.4), (179.9, 46.0), (186.8, 46.0), (187.9, 46.9), (187.9, 47.8)),
           way("roofs-litroom", LEADS, (187.9, 47.8), (196.8, 47.8), (196.8, 49.65), (209.8, 49.65), (209.9, 53.9), (213.5, 53.9)), way("greatchamber-litroom", UP, (200, 47), (213.2, 47.0), (213.2, 52)),
           way("quad-kitchen", QY, (199, 38), (199, 42.4), (199, 44.5)), way("kitchen-greatchamber", KY, (199, 44.7), (203.2, 44.7), (203.2, 41.7), (209.0, 41.7), (209.0, 43.05), (201.5, 43.05), (201.5, 45)),
           way("quad-eastrange", QY, (208, 4.7), (215.5, 4.7)), way("kitchen-eastrange", KY, (206, 44.7), (207.5, 47.0), (213.5, 47.0), (213.5, 41), (214.1, 38), (214.2, 26), (214.2, 21)),
           way("eastrange-whigs", QY, (217.2, 20), (217.2, 28)), way("whigs-lowvault", KY, (218.5, 35), (218.5, 37.4), (216.5, 37.4), (216.5, 31)), way("lowvault-drain", 39, (217, 29.25), (211.9, 29.25), (211.9, 16), (206, 16)),
           way("drain-quad", MEET, (205.1, LZ), (201.6, LZ), (201.6, 24.7), (211.5, 24.7)), way("drain-crypt", MEET, (206, 14), (205, 13.6), (196.6, 13.6), (196.6, -5)),
           way("sump-drain", HY, (201.5, 24), (201.5, 16), (207, 16), (207, 2), (189, 2), (189, 16), (205.4, 16)), way("seagate-sump", 4, (214, 22), (210.7, 22), (210.7, 37.8), (203, 37.8), (203, 33)),
           way("eastcliff-whigs", 44, (222.75, 27.6), (222.75, 25.9), (218, 25.9))],
    # one way only: down by drops of more than a step up and less than a man's reach down
    drops=[way("litroom-sump", UP, (217.4, 51), (217.4, 47), *SHAFT, (206.2, 44.75), (205.3, 44.6), (205.3, 33.2), (203, 32))], flights=STEPS)
# ---- What stands in the house and is only seen: beds, boards, casks, cloaks, straw, the court's cobbles, the cistern's cope, the rock's faces to the sea
# (dunnottar_palace_dress.py; it proves every piece out of the ways, the patrols and the posts above)
import dunnottar_palace_dress
place["dress"] = DRESS + dunnottar_palace_dress.dress(G, place, dict(QY=QY, KY=KY, UP=UP, HY=HY, EAVE=EAVE, MEET=MEET, WATER=WATER, rooms=rooms, mid=mid, WORN=WORN, cistern=(CX, CZ, CR), eight=eight, round=CR, IX0=IX0))
with open(out + "/place-palace.json", "w", encoding="utf-8", newline="\n") as f: json.dump(place, f, ensure_ascii=False, indent=1); f.write("\n")
print("dunnottar palace:", len(G), "solids (", sum(1 for g in G if g["id"] == "palace-rock"), "of the rock ),", len(STEPS), "flights,", len(M), "men,", len(SHAFT), "ledges in the shaft")
