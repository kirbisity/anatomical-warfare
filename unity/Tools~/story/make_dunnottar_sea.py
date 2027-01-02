"""Dunnottar, the way by the sea as place data:   python make_dunnottar_sea.py OUTDIR    writes OUTDIR/place-sea.json.
Old Hall Bay north of the neck and Castle Haven south of it with the tracks down to them, the foot of the rock (walked at low water only),
the Fishers' Cave with its fire, the Postern Path, the Sea-Gate and the Cellar Climb. Same form and same space as make_dunnottar_place.py
(kind story-place): x east, z north, heights in metres above low water; every solid a slab, a wall or a ramp of the simulation's.
Added to that form: "water" (the sea: its level at each tide, how fast it creeps, the height under which a man is lost, the boxes it lies
over). Low water 0, high water 3.5. What is dry at high water stands at 4 and more; the foot of the rock lies at about 0.
A ramp may lie any way: its yaw says which way its `to` end points, counter-clockwise from east.
Left ("later"): what is only to be shown. The ways on into the rock and the castle are the palace's (make_dunnottar_palace.py)."""
import json, sys, math, collections
O = collections.OrderedDict
out = sys.argv[1]
LOW, HIGH = 0.0, 3.5
G, STEPS = [], []
B = -6.0                                                           # under the sea's bed
def slab(name, x0, x1, z0, z1, top, bottom=B, stone="rock"):
    G.append(O(kind="slab", at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0], yaw=0, top=round(top, 4), bottom=bottom, id=name, stone=stone))
def wall(name, x0, x1, z0, z1, bottom, top, stone="rock"):
    G.append(O(kind="wall", at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0], yaw=0, bottom=bottom, top=top, id=name, stone=stone))
def shelve(name, x0, x1, z0, z1, way, high, low, stone="shingle"):
    """Ground falling from `high` to `low` toward `way`: "n", "s" or "e"."""
    long, wide = (x1 - x0, z1 - z0) if way == "e" else (z1 - z0, x1 - x0)
    yaw = {"e": 0, "n": math.pi / 2, "s": -math.pi / 2}[way]
    G.append(O(kind="ramp", at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[long, wide], yaw=yaw, to=low, bottom=B, id=name, stone=stone, **{"from": high}))
def steps(name, x0, z0, x1, z1, y0, y1, width, rise=0.18, stone="rock"):
    """A flight from its foot (x0, z0) at y0 up to its head (x1, z1) at y1, along x or along z; each step's block runs on to the head."""
    n = max(1, int(round((y1 - y0) / rise)))
    dx, dz = (x1 - x0) / n, (z1 - z0) / n
    for i in range(n):
        top, ax, az = y0 + (y1 - y0) * (i + 1) / n, x0 + dx * i, z0 + dz * i
        if abs(dx) > abs(dz): slab(name, min(ax, x1), max(ax, x1), z0 - width / 2, z0 + width / 2, top, stone=stone)
        else: slab(name, x0 - width / 2, x0 + width / 2, min(az, z1), max(az, z1), top, stone=stone)
    STEPS.append(O(id=name, foot=[x0, z0, round(y0, 4)], head=[x1, z1, round(y1, 4)], width=width, steps=n))
def box(x0, x1, z0, z1, y0=None, y1=None, **more):
    b = O(at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0])
    if y0 is not None: b["y"] = [y0, y1]
    b.update(more); return b
def road(x): return 48 - 30 * (x + 110) / 86                       # the road's height down from the Black Hill (place.json's ramp)

DRY, FLAT, DEEP = 4.4, 0.15, -3.0                                  # the storm beach, the sand at the ebb's edge, the last bottom
# ---- Old Hall Bay: the neck's north side. A track the sheep do not use leaves the road, turns under the hill and comes down on the storm beach ----
ax, ah = -31, road(-31)
slab("track-north-head", ax - 1.2, ax + 1.2, 5.9, 9, ah)
steps("track-north-1", ax, 25, ax, 9, ah - 8, ah, 2.4)
slab("track-north-turn", ax - 2, ax + 1.6, 25, 27.4, ah - 8)
steps("track-north-2", ax - 2 - 2 * (ah - 8 - DRY), 26.2, ax - 2, 26.2, DRY, ah - 8, 2.4)
slab("bay-backshore", -58, 14, 6, 33, DRY, stone="shingle")
shelve("bay-beach", -58, 14, 33, 57, "n", DRY, FLAT)
slab("bay-sand", -58, 14, 57, 66, FLAT, stone="sand")
shelve("bay-deep", -58, 136, 66, 80, "n", FLAT, DEEP, "sand")
wall("bay-cliff", -59.5, -58, 6, 80, B, 16)
# ---- Castle Haven: the neck's south side. The dulse cutters' path from the road, and the stair in the rock up to the neck ----------------------
bx, bh = -44, road(-44)
slab("track-south-head", bx - 1.2, bx + 1.2, -9, -5.9, bh)
steps("track-south-1", bx, -29, bx, -9, bh - 10, bh, 2.4)
slab("track-south-turn", bx - 1.2, bx + 2, -31.4, -29, bh - 10)
steps("track-south-2", bx + 2 + 2 * (bh - 10 - DRY), -30.2, bx + 2, -30.2, DRY, bh - 10, 2.4)
steps("neck-stair-1", -12, -25, -12, -7, 9, 18, 1.6)
slab("neck-stair-turn", -12.8, -10.8, -27, -25, 9)
steps("neck-stair-2", -10.8 + 2 * (9 - DRY), -26, -10.8, -26, DRY, 9, 1.6)
slab("haven-backshore", -58, 30, -35, -6, DRY, stone="shingle")
shelve("haven-beach", -58, 30, -59, -35, "s", DRY, FLAT)
slab("haven-sand", -58, 30, -68, -59, FLAT, stone="sand")
shelve("haven-deep", -58, 30, -82, -68, "s", FLAT, DEEP, "sand")
wall("haven-cliff-west", -59.5, -58, -82, -6, B, 16); wall("haven-cliff-east", 30, 31.5, -82, -24, B, 16)
# ---- The foot of the rock, north face: sand and weed between the cliff and the ebb, two gullies that hold water, two ledges a man can wait on -----
slab("north-face-west", 14, 73.4, 14, 50, 9); slab("north-face-mid", 73.4, 96, 37, 50, 9); slab("north-face-nook", 88, 96, 31, 37, 9)
def foot(x0, x1, top, stone): slab("foot", x0, x1, 50, 66, top, stone=stone)
def gully(x0, x1, deep, before, after):
    """A channel across the foot that holds water at the ebb, its two banks a step each."""
    foot(x0, x0 + 1, (before + deep) / 2, "sand"); foot(x0 + 1, x1 - 1, deep, "sand"); foot(x1 - 1, x1, (after + deep) / 2, "sand")
foot(14, 58, FLAT, "sand"); gully(58, 64, -0.45, FLAT, 0.25); foot(64, 112, 0.25, "weed"); gully(112, 118, -0.5, 0.25, 0.2); foot(118, 140, 0.2, "sand")
LEDGES = []
def ledge(name, x, z, h=DRY):
    """A ledge over the high water with worn steps to it: a man the tide has caught waits here."""
    y = 0.25 if x > 64 else FLAT
    steps(name + "-steps", x - 2 * (h - y), z, x, z, y, h, 1.6)
    slab(name, x, x + 4, z - 0.8, z + 0.8, h); LEDGES.append(O(id=name, at=[x + 2, z], top=h))
ledge("ledge-1", 38, 50.8); ledge("ledge-2", 84, 50.8)
# ---- The Fishers' Cave: a headland of the north face, hollow; its floor climbs from the sand to a dry shelf with a fire ---------------------------
slab("cave-foot", 140, 172, 72, 84, 0.1, stone="sand"); slab("cave-foot-west", 140, 146, 50, 72, 0.1, stone="sand"); slab("cave-foot-east", 166, 172, 50, 72, 0.1, stone="sand")
shelve("cave-deep", 136, 176, 84, 94, "n", 0.1, DEEP, "sand"); slab("cave-deep-west", 136, 140, 66, 84, -0.6, stone="sand"); slab("cave-deep-east", 172, 176, 66, 84, -0.6, stone="sand")
SHELF = 5.0
slab("cave-shelf", 150, 162, 50, 57, SHELF)
shelve("cave-floor", 150, 162, 57, 72, "n", SHELF, 0.1, "sand")
hz0, hz1 = 51.65, 53.35                                            # the hole in the west wall, onto the Postern Path
wall("cave-west", 146, 150, 50, hz0, B, 8); wall("cave-west", 146, 150, hz1, 72, B, 8); slab("cave-sill", 146, 150, hz0, hz1, SHELF); wall("cave-west-lintel", 146, 150, hz0, hz1, SHELF + 2.4, 8)
wall("cave-east", 162, 166, 50, 72, B, 8); slab("cave-roof", 146, 166, 50, 74, 14, bottom=8)
# ---- The Postern Path: two lanes of worn steps on the face over the foot, from the cave's shelf up to the postern's ledge ---------------------------
steps("path-low", 146, 52.5, 104, 52.5, SHELF, 22, 1.7)
slab("path-foot", 142, 146, 50, 51.65, SHELF, bottom=B)   # (behind the lowest steps: whoever falls from the upper lane stands on a level with them)
slab("path-turn", 101.6, 104, 50, 53.35, 22)
steps("path-high", 104, 50.825, 142, 50.825, 22, 38, 1.65)
slab("postern-ledge", 142, 148, 50, 53.35, 38, bottom=37)
# ---- East of the cave: the foot goes on round the corner to the east face --------------------------------------------------------------------------
wall("north-face-east", 178.4, 222, 48.5, 50, B, 43); wall("east-face", 220.4, 222, 25, 48.5, B, 43); wall("east-face", 220.4, 222, -10, 19, B, 43)
foot(172, 196, 0.2, "sand"); gully(196, 202, -0.5, 0.2, 0.25); foot(202, 238, 0.25, "weed")
slab("foot-east", 222, 238, -10, 50, 0.25, stone="weed"); wall("foot-east-end", 222, 252, -11.5, -10, B, 12)
shelve("east-north-deep", 176, 238, 66, 80, "n", 0.2, DEEP, "sand"); shelve("east-deep", 238, 252, -10, 66, "e", 0.25, DEEP, "sand")
steps("ledge-3-steps", 188 - 2 * (DRY - 0.2), 50.8, 188, 50.8, 0.2, DRY, 1.6); slab("ledge-3", 188, 192, 50, 51.6, DRY); LEDGES.append(O(id="ledge-3", at=[190, 50.8], top=DRY))
# (Skerries where one bottom ends beside another: nobody steps off the ebb's edge into nothing.)
for n, (a0, a1, b0, b1) in enumerate([(135, 136, 80, 94), (176, 177, 80, 94), (238, 239, 66, 80), (239, 252, 66, 67)]): wall("skerry-%d" % (n + 1), a0, a1, b0, b1, B, 1.6, "weed")
# ---- The Sea-Gate: a terrace over the high water, an arch in the east face, the chamber where the castle's water comes out ------------------------
SG = 4.0
slab("seagate-terrace", 222, 227.4, 18, 27, SG)
steps("seagate-steps", 227.4 + 2 * (SG - 0.25), 22, 227.4, 22, 0.25, SG, 2.4)
slab("seagate-floor", 209.4, 222, 20, 24, SG, stone="dressed")
wall("seagate-south", 209.4, 222, 19, 20, B, 8, "dressed"); wall("seagate-north", 211.4, 222, 24, 25, B, 8, "dressed"); wall("seagate-north", 209.4, 210, 24, 25, B, 8, "dressed"); slab("seagate-north-sill", 210, 211.4, 24, 25, SG, stone="dressed"); wall("seagate-north-head", 210, 211.4, 24, 25, SG + 2.4, 8, "dressed"); wall("seagate-back", 208.4, 209.4, 19, 25, B, 8, "dressed")
wall("seagate-arch", 220.4, 222, 20, 21.2, SG, 43, "dressed"); wall("seagate-arch", 220.4, 222, 22.8, 24, SG, 43, "dressed"); wall("seagate-arch-head", 220.4, 222, 21.2, 22.8, SG + 2.6, 43, "dressed")
wall("seagate-over", 220.4, 222, 19, 20, 8, 43); wall("seagate-over", 220.4, 222, 24, 25, 8, 43)
slab("seagate-vault", 209.4, 220.4, 20, 24, 8, bottom=7, stone="dressed")
# ---- The Cellar Climb: four lanes of ledges up the east face to under the long vault's window --------------------------------------------------------
c = [226.7, 225.4, 224.1, 222.75]                                  # each lane's middle, the lowest outermost
steps("climb-1", c[0], 27, c[0], 47, SG, 14, 1.3); slab("climb-turn-1", c[1] - 0.65, 227.35, 47, 48.4, 14)
steps("climb-2", c[1], 47, c[1], 27, 14, 24, 1.3); slab("climb-turn-2", c[2] - 0.65, c[1] + 0.65, 25.6, 27, 24, bottom=23)
steps("climb-3", c[2], 27, c[2], 47, 24, 34, 1.3); slab("climb-turn-3", 222, c[2] + 0.65, 47, 48.4, 34)
steps("climb-4", c[3], 47, c[3], 27, 34, 44, 1.5); slab("climb-ledge", 222, 223.5, 24.6, 27, 44, bottom=43)

place = O(version=1, kind="story-place", id="dunnottar", slice=2, sea=1.0)
place["water"] = O(levels=O(low=LOW, high=HIGH), rise=0.01, lost=-4.0,
                   # (a man cut off on a ledge: how long he waits before the sea turns for him, and how fast it falls then, m/s: he sees it go)
                   ebb=O(after=30, fall=0.04, ledges=[box(l["at"][0] - 2.6, l["at"][0] + 2.6, l["at"][1] - 1.6, l["at"][1] + 1.6, 3.4, 6) for l in LEDGES]),
                   boxes=[box(-58, 256, 6, 94, name="Old Hall Bay and the north foot"), box(-58, 30, -82, -6, name="Castle Haven"), box(222, 256, -10, 6, name="the east foot")])
# (The first areas named again: the hill and the road alone, and the neck by its height, now that there is ground under both.)
place["areas"] = O([
    ("moor", [box(-211, -110, -41, 41), box(-110, -24, -6.6, 6.6, 17, 60)]),
    ("fiddle", [box(-24, 30, -13.5, 14.5, 17.4, 40)]),
    ("postern", [box(142, 148.2, 49.8, 53.6, 37.5, 42)]),
    ("cliffpath", [box(101.4, 146, 49.8, 53.5, 5.05, 37.5)]),
    ("cave", [box(136, 176, 49.8, 94, -10, 30)]),
    ("eastcliff", [box(221.9, 227.6, 27, 48.6, 4.05, 50), box(221.9, 227.6, 24, 27, 20, 50)]),
    ("seagate", [box(176, 252, 49.8, 80, -10, 30), box(208, 252, -11.5, 49.8, -10, 9.4)]),
    ("northbay", [box(-60, 136, 6, 80)]),
    ("strand", [box(-60, 31.5, -82, -6)])])
place["ground"] = G
place["doors"] = []
place["spots"] = [O(kind="rest", id="cave", at=[156, 53.4], y=SHELF), O(kind="leave", id="boat", area="northbay", at=[-40, 16], y=DRY, reach=3), O(kind="take", id="coat", area="strand", at=[-22, -34], y=DRY)]
place["noise"] = [box(-58, 14, 6, 57, 0, 5, name="shingle", loud=1.8), box(-58, 30, -59, -6, 0, 5, name="shingle", loud=1.8),
                  box(-58, 252, 57, 66, -5, 1, name="wet sand", loud=0.6), box(-58, 30, -82, -59, -5, 1, name="wet sand", loud=0.6),
                  box(14, 252, 50, 66, -5, 1, name="wet sand", loud=0.6), box(64, 112, 50, 66, -5, 1, name="weed on stone", loud=0.9),
                  box(202, 252, -10, 66, -5, 1, name="weed on stone", loud=0.9), box(136, 176, 57, 94, -5, 4.9, name="wet sand", loud=0.6)]
place["covered"] = [box(146, 166, 50, 74, -1, 8), box(209.4, 222, 20, 24, 3.5, 7.2)]
place["lights"] = [O(at=[156, 53.4], reach=9, lit=0.7, y=SHELF, show="ember")]
# what is only seen (the masonry kit's pieces, as the other parts' "dress"): the chalk count on the cave's west wall, north of the hole to the path,
# where the fire's light falls on it (place-looks.json "tallies": a bell and a wave, a bell and bare stones)
# (the look, 12-25: haven-cliff-east stood as a straight flat-topped wall in the sea, right of the rock from the hill. A cliff's face drawn on its
# seaward side and its south end (ScotsKit.Crag: gone along with the rock on the left hand), its top line rising to the rock; nothing on the beach's
# side, the wall's inner face and top as they are)
place["dress"] = [
    O(kind="crag", id="haven-spur-east", points=[[31.5, -82], [31.5, -62]], y=[-9, 16], sea=-7),
    O(kind="crag", id="haven-spur-east", points=[[31.5, -62], [31.5, -44]], y=[-9, 19], sea=-7),
    O(kind="crag", id="haven-spur-east", points=[[31.5, -44], [31.5, -24]], y=[-9, 23], sea=-7),
    O(kind="crag", id="haven-spur-end", points=[[30.0, -82.2], [31.6, -82.2]], y=[-9, 16], sea=-7),
    O(kind="tallies", id="tide-tallies", at=[150.0, 54.6], y=[SHELF + 0.75], facing=0.0, width=1.3, count=6)]
place["later"] = [O(id="old-yawl", area="northbay", at=[-40, 16, DRY], note="a fisher's yawl behind the track's foot"),
                  O(id="dulse-women", area="strand", at=[-6, -60, FLAT], count=2), O(id="drowned-deserter", area="strand", at=[-22, -34, DRY], note="where the coat is taken")]
place["proof"] = O(
    # (`tide`: walked only then; without it at both)
    walks=[O(link="moor-northbay", points=[[-40, 0], [-31, 0], [-31, 26.2], [-51, 26.2], [-51, 31]]),
           O(link="moor-strand", points=[[-52, 0], [-44, 0], [-44, -30.2], [-19, -30.2], [-19, -33]]),
           O(link="strand-fiddle", points=[[2, -32], [2, -26], [-12, -26], [-12, -3]], floor=DRY),
           O(link="northbay-cave", tide="low", points=[[-51, 31], [-20, 58], [10, 60], [130, 60], [143, 60], [143, 76], [156, 76], [156, 60], [156, 55]]),
           O(link="cliffpath-cave", points=[[156, 53], [148, 52.5], [103, 52.5]], back=True, floor=SHELF),
           O(link="postern-cliffpath", points=[[103, 52.5], [103, 50.825], [145, 51]], back=True, floor=22),
           O(link="cave-seagate", tide="low", points=[[156, 55], [156, 76], [169, 76], [169, 60], [230, 60], [236, 40], [236, 22], [224, 22], [214, 22]], floor=SHELF),
           O(link="seagate-eastcliff", points=[[224, 22], [226.7, 24], [226.7, 47.7], [225.4, 47.7], [225.4, 26.3], [224.1, 26.3], [224.1, 47.7], [222.75, 47.7], [222.75, 25.4]], floor=SG)],
    flights=STEPS, ledges=LEDGES,
    # dry ground at high water a man on the foot can make for: the beaches, the ledges, the cave's shelf, the terrace
    refuges=[O(id="bay", at=[8, 31])] + [O(id=l["id"], at=l["at"]) for l in LEDGES] + [O(id="cave", at=[156, 56]), O(id="terrace", at=[224, 22])],
    foot=[[8, 60], [130, 60], [143, 60], [143, 76], [156, 76], [169, 76], [169, 60], [230, 60], [236, 40], [236, 22]])
with open(out + "/place-sea.json", "w", encoding="utf-8", newline="\n") as f:
    json.dump(place, f, ensure_ascii=False, indent=1); f.write("\n")
print("dunnottar sea:", len(G), "solids,", len(STEPS), "flights,", len(LEDGES), "ledges")
