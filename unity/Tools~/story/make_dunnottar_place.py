"""Dunnottar, slice 1: the ground and masonry of the Black Hill, the Fiddle Head, the Gate, Benholm's Lodging, the Lion's Den and the Pends
as place data:   python make_dunnottar_place.py OUTDIR    writes OUTDIR/place.json (kind story-place).
Everything is one of the simulation's own solids (slab, wall, ramp); a flight of steps is a run of slabs, so it may climb any way.
It is written in the true plan of the picture: every pair on the ground is [east, north] in metres (east from the mainland to the rock),
every facing is counter-clockwise from east seen from above; the module hands it to the simulation through StorySpace alone.
Here x is east and z is north; heights are metres above low water (the sea is lost ground below 1 m).
The plan here is the generator's; the editor dresses it in the coastal fort's rock and the dun-rubble stone (CoastPlace, FortKit)."""
import json, sys, math, collections
O = collections.OrderedDict
out = sys.argv[1]
G = []           # the ground and the masonry
def slab(name, x0, x1, z0, z1, top, bottom=0.0):
    G.append(O(kind="slab", at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0], yaw=0, top=top, bottom=bottom, id=name))
def wall(name, x0, x1, z0, z1, bottom, top):
    G.append(O(kind="wall", at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0], yaw=0, bottom=bottom, top=top, id=name))
STEPS = []       # every flight, for the tests: name, foot [x, z, y], head [x, z, y], width
def steps(name, x0, z0, x1, z1, y0, y1, width, rise=0.18, hang=None):
    """A flight from (x0, z0) at y0 up to (x1, z1) at y1, along x or along z: slabs, each `rise` higher (the last takes what is left)."""
    n = max(1, int(round(abs(y1 - y0) / rise)))
    dx, dz = (x1 - x0) / n, (z1 - z0) / n
    for i in range(n):
        top = y0 + (y1 - y0) * (i + 1) / n
        ax, az = x0 + dx * i, z0 + dz * i
        bx, bz = ax + dx, az + dz
        # Each step's block runs on under all the higher ones to the flight's head: no hairline between two treads, and solid stone to a line of sight.
        # (A flight that hangs in a stairwell, `hang` m thick, has room under it: there each tread only laps a little under the next.)
        ex, ez = (x1, z1) if hang is None else (bx + dx * 0.2 if i < n - 1 else bx, bz + dz * 0.2 if i < n - 1 else bz)
        bottom = 0.0 if hang is None else top - hang
        if abs(dx) > abs(dz): slab(name, min(ax, ex), max(ax, ex), z0 - width / 2, z0 + width / 2, top, bottom)
        else: slab(name, x0 - width / 2, x0 + width / 2, min(az, ez), max(az, ez), top, bottom)
    STEPS.append(O(id=name, foot=[x0, z0, y0], head=[x1, z1, y1], width=width, steps=n))

# ---- The Black Hill (+48): the leaguer's picket, and the road down to the neck -------------------------------------------------------
slab("hill", -210, -110, -40, 40, 48)
# (Its landward edges: the leaguer's own line. A pressed man does not walk back through the camp. The editor makes these the camp's bank and ditch.)
wall("leaguer-west", -211, -210, -41, 41, 40, 51); wall("leaguer-north", -211, -110, 40, 41, 40, 51); wall("leaguer-south", -211, -110, -41, -40, 40, 51)
G.append(O(kind="ramp", at=[-67, 0], size=[86, 12], yaw=0, to=18, bottom=0, id="road", **{"from": 48}))
# ---- The Fiddle Head (+18): the neck, the sea on both sides -------------------------------------------------------------------------
slab("fiddle", -24, 10, -7, 7, 18)
# ---- The Gate (+26) in its cleft: the stair up, the gate wall with the portcullis, the court behind it ----------------------------------
steps("gate-stair", 10, 0, 28, 0, 18, 26, 4)
slab("court", 28, 46, -5, 5, 26)
wall("gate-south", 28.4, 29.6, -5, -1.3, 10, 35); wall("gate-north", 28.4, 29.6, 1.3, 5, 10, 35); wall("gate-lintel", 28.4, 29.6, -1.3, 1.3, 29.4, 35)
slab("stair-cheek-south", 10, 28.4, -4, -2, 27)                  # the rock between the stair and the keeper's ledge: it hides the ledge
wall("court-north-w", 28, 30, 5, 5.6, 20, 35); wall("court-north-e", 39.4, 46.6, 5, 5.6, 20, 33)
wall("court-south-w", 28, 30, -5.6, -5, 20, 35); wall("court-south-e", 44, 46.6, -5.6, -5, 20, 33)
slab("cleft-south-rock", 30, 40, -14, -5, 33)                     # the cleft's south side: living rock between the court and the den
# ---- North of the stair: the shelf at the foot of Benholm's Lodging (+24), which no loop of it can look at -------------------------------
slab("shelf", 10, 30, 2, 14, 24)
# ---- South of the stair: the keeper's ledge (+22) and the way up to the Lion's Den (+30), the gate lying north of it --------------------
steps("ledge-steps", 2, -5.5, 10, -5.5, 18, 22, 3)
slab("ledge", 10, 30, -24, -4, 22)
steps("den-steps", 14, -20, 30, -20, 22, 30, 3)
slab("den", 30, 44, -24, -14, 30); slab("den-door-floor", 44, 45, -22.3, -20.7, 30)
wall("den-south", 30, 44, -25, -24, 22, 33); wall("den-east", 44, 45, -25, -22.3, 22, 33); wall("den-east-n", 44, 45, -20.7, -5.6, 22, 33); wall("den-east-lintel", 44, 45, -22.3, -20.7, 32, 33); wall("den-east-sill", 44, 45, -22.3, -20.7, 22, 30); wall("den-rim-west", 29.5, 30, -18.5, -14, 22, 31); wall("den-rim-west2", 29.5, 30, -24, -21.5, 22, 31)
# The keeper's stair: from the den down north into the court behind the portcullis.
steps("keeper-steps", 42, -5, 42, -14, 26, 30, 4)
# ---- Benholm's Lodging: a tower 9 by 9 north of the court, three floors of gun loops looking west down the neck ---------------------------
# Its door is in the court; a stair hangs along its north wall from floor to floor; from the middle floor a passage in the rock runs east
# and comes out through the north wall of the first pend, a third of the way up it: the second way into the pends.
LOOPS = []
bx0, bx1, bz0, bz1 = 30, 39.4, 5, 14
T = 1.2                                                           # wall thickness
floors = [26, 29, 32]
well = bz1 - T - 1.2                                              # the stairwell: the strip along the north wall
slab("benholm-base", bx0, bx1, bz0, bz1, 22)
slab("benholm-floor-0", bx0 + T, bx1, bz0 + T, bz1 - T, floors[0], floors[0] - 0.4)
for k in (1, 2):
    f = floors[k]
    slab("benholm-floor-%d" % k, bx0 + T, bx1, bz0 + T, well, f, f - 0.4)
    slab("benholm-landing-%d" % k, bx0 + T, bx0 + T + 1.0, well, bz1 - T, f, f - 0.4)             # the head of the flight below
    if k < 2: slab("benholm-foot-%d" % k, 37.3, bx1 - T, well, bz1 - T, f, f - 0.4)               # the foot of the flight above
    steps("benholm-stair-%d" % (k - 1), 37.3, well + 0.6, bx0 + T + 1.0, well + 0.6, floors[k - 1], f, 1.2, hang=0.4)
wall("benholm-north", bx0, bx1, bz1 - T, bz1, 22, 40)
# The south wall, with the door from the court (1.2 wide, 2.2 high) and its sill.
dx0, dx1 = 36.0, 37.2
wall("benholm-south", bx0, dx0, bz0, bz0 + T, 22, 40); wall("benholm-south", dx1, bx1, bz0, bz0 + T, 22, 40); wall("benholm-door-lintel", dx0, dx1, bz0, bz0 + T, floors[0] + 2.2, 40)
slab("benholm-sill", dx0, dx1, bz0, bz0 + T, floors[0])
# The east wall, with the door of the middle floor into the passage.
pz0, pz1 = 7.4, 8.6
wall("benholm-east", bx1 - T, bx1, bz0, pz0, 22, 40); wall("benholm-east", bx1 - T, bx1, pz1, bz1, 22, 40)
wall("benholm-east", bx1 - T, bx1, pz0, pz1, 22, floors[1] - 0.4); wall("benholm-east-lintel", bx1 - T, bx1, pz0, pz1, floors[1] + 2.2, 40)
# The passage (+29): east from that door, then south through the pend's north wall where the first flight stands at the same height.
slab("passage", bx1 - T, 56, 7, 9, floors[1]); slab("passage-turn", 54, 56, 2, 7, floors[1])
wall("passage-north", bx1, 56.6, 9, 9.6, 20, 33); wall("passage-south", bx1, 54, 6.4, 7, 20, 33); wall("passage-end", 56, 56.6, 5, 9, 20, 33); wall("passage-turn-west", 53.4, 54, 5, 6.4, 20, 33)
# The west wall, with the loops: piers between them stand whole; under and over each loop the wall is whole too.
loop_z = [6.6, 7.5, 8.4]; half = 0.25
edges = [bz0 + T] + [e for z in loop_z for e in (z - half, z + half)] + [bz1 - T]
for i in range(0, len(edges), 2): wall("benholm-west-pier", bx0, bx0 + T, edges[i], edges[i + 1], 22, 40)
for z in loop_z:
    cuts = [22] + [h for f in floors for h in (f + 0.5, f + 1.5)] + [40]
    for i in range(0, len(cuts), 2): wall("benholm-west-loop", bx0, bx0 + T, z - half, z + half, cuts[i], cuts[i + 1])
    for f in floors: LOOPS.append(O(eye=[bx0 + T + 0.3, z, f + 1.3], floor=f, faces="west"))
# ---- The Pends: two flights in the rock from the court (+26) to the top (+44), the guardroom and its windlass between them -------------------
slab("pend-low", 46, 76, -2, 2, 26)          # the rock the first flight is cut in (the flight's slabs stand on it)
steps("pend-1", 46, 0, 76, 0, 26, 36, 4)
slab("guardroom", 76, 86, -5, 5, 36)
steps("pend-2", 81, 5, 81, 29, 36, 44, 4)
slab("pend-head", 74, 88, 29, 37, 44)
# (the cliff's face over the pends, no higher than a breast wall over the rock behind it, which steps 38, 43, 46: as one wall to 47 its west end stood 9 m over the rock, a thin spike seen from the road)
wall("pend-1-south", 46, 58, -5.6, -5, 20, 39.1); wall("pend-1-south", 58, 72, -5.6, -5, 20, 44.1); wall("pend-1-south", 72, 86.6, -5.6, -5, 20, 47); wall("pend-1-north-a", 46, 54, 2, 5, 20, 39); wall("pend-1-north-a", 56, 76, 2, 5, 20, 39); wall("pend-1-north-lintel", 54, 56, 2, 5, 31.4, 39); wall("guard-east", 86, 86.6, -5, 31, 20, 47); wall("guard-east-n", 86, 86.6, 35, 37, 20, 47); wall("guard-east-sill", 86, 86.6, 31, 35, 20, 44)
wall("pend-1-south-cheek", 46, 76, -5, -2, 20, 39)
wall("pend-2-west", 76, 79, 5, 29, 20, 47); wall("pend-2-east", 83, 86, 5, 29, 20, 47)
wall("head-north", 74, 88, 37, 37.6, 30, 47); wall("head-west", 73.4, 74, 29, 37.6, 30, 47); wall("head-south-w", 74, 79, 28.4, 29, 30, 47)
wall("court-north-w", 28, 30, 5, 5.6, 20, 35); wall("court-east-n", 46, 46.6, 2, 5, 20, 33)

# What stands in the court on a wet night: oak for the palisade stacked against the cleft's south rock, head high, between the brazier under
# the arch and the keeper's steps. Who comes down from the Lion's Den comes out behind it, in the dark.
slab("timber-stack", 37.8, 39.4, -4.9, -1.2, 27.9, 26)
place = O(version=1, kind="story-place", id="dunnottar", slice=1, sea=1.0, start=O(at=[-146, 48, 0], facing=0))
def box(x0, x1, z0, z1, y0=None, y1=None):
    b = O(at=[(x0 + x1) / 2, (z0 + z1) / 2], size=[x1 - x0, z1 - z0])
    if y0 is not None: b["y"] = [y0, y1]
    return b
place["areas"] = O([
    ("benholm", [box(bx0, bx1, bz0, bz1, 21, 41), box(bx1, 46, 6.4, 9.6)]),
    ("lionden", [box(10, 30, -25, -13.5, 21.5, 31), box(30, 45, -25, -14), box(40, 45, -14, -5.6)]),
    ("pends", [box(46, 88, -6, 38)]),
    ("gate", [box(28.4, 46, -5.6, 5.6)]),
    ("fiddle", [box(-24, 30, -13.5, 14.5)]),
    ("moor", [box(-211, -24, -41, 41)])])
# What each solid is made of, for the look (the simulation does not read it): the living rock where a broad slab stands on the world's floor,
# turf on the hill; walls are rubble, steps and floors flags, the road earth by the kit's own rule.
for g in G:
    if g["id"] == "hill": g["stone"] = "turf"
    elif g["id"] == "timber-stack": g["stone"] = "timber"
    elif g["id"] == "stair-cheek-south": g["stone"] = "rubble"   # (a retaining wall beside the stair: as rock it was a fin two metres thick, a box)
    elif g["kind"] == "slab" and g.get("bottom", 0) <= 0.01 and g["size"][0] >= 8 and g["size"][1] >= 8: g["stone"] = "crag" if g["id"] in ("fiddle", "cleft-south-rock", "shelf", "ledge", "den", "benholm-base") else "flags" if g["id"] == "court" else "rock"   # (the foot's living rock: one crag surface over these, no boxes: ScotsKit.CragMass; a room's rock floor stays a floor)
place["ground"] = G
place["doors"] = [O(link="fiddle-gate", at=[29, 0], size=[1.2, 2.6], bottom=26, top=29.4)]
place["spots"] = [O(kind="rest", id="moor", at=[-152, 0]), O(kind="leave", id="road", area="moor", at=[-168, 0], reach=3), O(kind="act", id="windlass", at=[84.6, 3.6], loud=12, rings=[29, 0, 14]), O(kind="open", id="fiddle-gate", area="fiddle", at=[27.2, 0])]
# What is only seen: the King's Chamber's one lit window, in the west face of the wing that stands out over the north-east cliff, which a man on
# the Black Hill and one in Old Hall Bay look straight at (the wing itself is make_dunnottar_palace.py's). The screen draws it; the sim never reads it.
place["seen"] = O(blocks=[], windows=[O(id="kings-chamber", at=[210.9, 53.9], y=[50.7, 52.2], width=1.2, facing=math.pi)])
# Under cover (the rain does not reach a man there, so his match stays lit): Benholm's three floors under its roof, the Pends' guardroom
# under its vault. The court, the stair and the heads of the walls are open sky.
# The ground as it sounds under a foot (a later box lies on an earlier): wet turf on the hill, the road's gravel and loose stone, the boards of
# Benholm's floors, and straw on its ground floor where the gunners sleep. The words in the names choose the step's sound on the screen.
place["noise"] = [O(name="wet turf", at=[-117.5, 0], size=[187, 82], loud=0.8),
                  O(name="gravel and loose stone", at=[-67, 0], size=[86, 12], loud=1.4),
                  O(name="gravel", at=[3, 0], size=[54, 12], y=[17, 24], loud=1.3),
                  O(name="boards", at=[34.7, 9.5], size=[9.4, 9], y=[28.5, 36], loud=1.3),
                  O(name="soft straw", at=[34.7, 9.5], size=[9.4, 9], y=[25, 28.5], loud=0.5),
                  O(name="wet cobbles", at=[37.2, 0], size=[17.6, 10], y=[25, 28], loud=1.3)]
place["covered"] = [O(at=[34.7, 9.5], size=[9.4, 9], y=[25, 36]), O(at=[81, 0], size=[10, 10], y=[35, 40])]
# The lights: the fire on the hill; the lantern outside the Gate; a brazier under the Gate's arch and one in the guardroom's corner, each with
# (the corporals' rounds are set by Tools~/story/rounds.py: a careless man crossing at a walk is caught in about one try of three, gate 0.29, guardroom 0.34;
# before, one in seven and one in four.) Each brazier with
# two men at it; a torch half-way up the first pend. The court and the pends have no light of their own (the level's 0.1 and 0.05): what is
# not near a flame is dark, and the corporals' lanterns go where they go (a man's "lantern": reach, lit).
place["lights"] = [O(at=[-152, 0], reach=10, lit=0.7), O(at=[24, 0], reach=16, lit=0.8), O(at=[31, 2.6], reach=6, lit=0.85, y=26, show="brazier"),
                   O(at=[76.9, -4.1], reach=4, lit=0.8, y=36, show="brazier"), O(at=[60, 0], reach=6, lit=0.6),
                   # (a cresset burnt low on the east wall by the chains: the windlass is seen by it, and so is the man who stands at it)
                   O(at=[85.58, 2.2], reach=3.5, lit=0.35, y=36, show="cresset")]
W = math.pi
place["men"] = [
    # The Gate, three men on a wet March night: the corporal walks his round with the lantern (out to the pend's stair, along Benholm's wall, to
    # the Gate and back); two keep to the arch's shelter by the brazier, facing the Gate and the warmth, half blind beyond it (minds.glare).
    O(id="gate-corporal", area="gate", preset="dunnottarGuard", post=[35, 26, -1], facing=W, lantern=[7, 0.8], patrol=[[40, -1], [44.5, -2], [44.5, 3], [38, 3.4]]),
    O(id="gate-1", area="gate", preset="dunnottarMatchlock", post=[32.7, 26, 2.0], facing=W), O(id="gate-2", area="gate", preset="dunnottarMatchlock", post=[32.4, 26, 4.0], facing=W),
    O(id="gunner-1", area="benholm", preset="dunnottarMatchlock", post=[32.2, floors[0], 9.5], facing=W), O(id="gunner-2", area="benholm", preset="dunnottarMatchlock", post=[32.2, floors[1], 9.5], facing=W),
    O(id="gunner-3", area="benholm", preset="dunnottarMatchlock", post=[32.2, floors[2], 9.5], facing=W),
    # The guardroom: two at the brazier in the corner behind the stair's cheek, their backs to the room; the corporal's round goes up the second
    # pend and down again with the lantern. The windlass stands in the far corner, in the dark while he is up the stair.
    O(id="pend-1", area="pends", preset="dunnottarSoldier", post=[78.8, 36, -4.1], facing=W), O(id="pend-2", area="pends", preset="dunnottarSoldier", post=[77.2, 36, -3.2], facing=-W / 2),
    O(id="pend-3", area="pends", preset="dunnottarGuard", post=[81, 36, 0], facing=W / 2, lantern=[7, 0.8], patrol=[[81, 0], [81, 6], [81, 20], [81, 6]]), O(id="pend-4", area="pends", preset="dunnottarSoldier", post=[81, 44, 33], facing=W / 2, patrol=[[81, 33], [76, 33]])]
# The clothes of 1652 (tables/outfits.json: kind, design) and the weapon each carries, over the old cast's bodies: musketeers at the gate,
# gunners at the loops, pikes in the Pends, the corporals in buff with halberds.
DRESS = {"gate-corporal": ("scotsBuff", 0, "halberd"), "gate-1": ("scotsGarrison", 0, None), "gate-2": ("scotsGarrison", 1, None),
         "gunner-1": ("scotsGarrison", 6, None),
         "gunner-2": ("scotsGarrison", 7, None), "gunner-3": ("scotsGarrison", 8, None), "pend-1": ("scotsPike", 0, "pike"),
         "pend-2": ("scotsPike", 1, "pike"), "pend-3": ("scotsBuff", 1, "halberd"), "pend-4": ("scotsPike", 2, "pike")}
# Their names, shown once the player has a man in sight: plain men of the Mearns and the Earl Marischal's regiment, all invented.
NAMES = {"gate-corporal": "Corporal Rait", "gate-1": "Sandy Burnett", "gate-2": "Tam Carnegie", 
         "gunner-1": "Hew Arbuthnott", "gunner-2": "Jock Durie", "gunner-3": "Pate Wishart", "pend-1": "Andro Lindsay", "pend-2": "Wat Middleton",
         "pend-3": "Corporal Falconer", "pend-4": "Gib Stratoun"}
for man in place["men"]:
    kind, design, style = DRESS[man["id"]]
    man["outfit"] = [kind, design]
    if style: man["style"] = style
    man["name"] = NAMES[man["id"]]
# What the places tests read: each way between two areas as points to walk ([x, z]), the flights, the loops and what they must and must not see.
place["proof"] = O(
    walks=[O(link="moor-fiddle", points=[[-150, 3], [-112, 0], [-26, 0], [-10, 0]]),
           O(link="fiddle-gate", points=[[10, 0], [27, 0], [32, 0], [36, 0]]),
           O(link="fiddle-lionden", points=[[0, -5.5], [13, -5.5], [13, -20], [31.5, -20], [36, -19]]),
           O(link="lionden-gate", points=[[36, -19], [42, -16], [42, -4], [40, 0]]),
           O(link="gate-benholm", points=[[36.6, 0], [36.6, 5.6], [36.6, 8]]),
           O(link="benholm-pends", floor=floors[0], points=[[36.6, 8], [37.7, 10.8], [37.7, 12.2], [32.0, 12.2], [32.0, 10.5], [36, 8], [40, 8], [55, 8], [55, 1]]),
           O(link="gate-pends", points=[[40, 0], [47, 0], [77, 0], [81, 0], [81, 6], [81, 30], [80, 33]])],
    flights=STEPS, loops=LOOPS,
    # the approach: loops see each             (each [east, north, floor])
    swept=[[-40, 0, 23.58], [-20, 0, 18], [-20, 3, 18], [-12, 4, 18], [-5, 5, 18]],
    # the foot of the lodging's own wall, and the keeper's way south of the stair: no loop sees any
    dead=[[29, 6.6, 24], [29.2, 7.5, 24], [29, 8.4, 24], [29.3, 11, 24], [28.8, 13, 24], [6, -5.5, 20], [13, -12, 22], [20, -20, 25], [36, -19, 30]])
# What is seen and never walked on the hill and at the gate (make_dunnottar_first_dress.py's list, in the Scottish kit's form).
import os
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "dunnottar_first_dress.json"), encoding="utf-8") as f: place["dress"] = json.load(f)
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
place["beside"] = beside(out + "/place-top.json")
with open(out + "/place.json", "w", encoding="utf-8", newline="\n") as f:
    json.dump(place, f, ensure_ascii=False, indent=1); f.write("\n")
print("dunnottar place:", len(G), "solids,", len(STEPS), "flights,", len(LOOPS), "loops,", len(place["men"]), "men")
