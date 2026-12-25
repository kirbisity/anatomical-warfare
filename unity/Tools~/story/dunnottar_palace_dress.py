"""Dunnottar's palace, what stands in it and is only seen (make_dunnottar_palace.py calls `dress` once its ground, men and ways are made).
A house of 1652 in the eighth month of a siege, lived in by a small unpaid garrison: straw on the sleepers' plank beds (the beds are the ground's own), kists, wet cloaks on their pegs,
halberds in the corners, straw on the floors, casks (most of them empty), a kitchen that still has a fire, a Great Chamber with its hangings
left up, the best room's bed and its lamp in the window. The court is cobbled and holds water; the cistern has its cope and its lining.
Nothing here is known to the simulation: a man walks through it. So every piece with a body stands against a wall, and `clear` proves each of
them out of every proved way, every patrol and every post (it walks the ways over the ground to know which floor each stretch is on).
Kinds are ScotsKit's (ScotsKit.House.cs)."""
import math, collections
O = collections.OrderedDict
E, N, W, S = 0.0, math.pi / 2, math.pi, -math.pi / 2
r4 = lambda v: round(v, 4)

def dress(G, place, K):
    QY, KY, UP, HY, EAVE = K["QY"], K["KY"], K["UP"], K["HY"], K["EAVE"]
    rooms, mid, WORN = K["rooms"], K["mid"], K["WORN"]
    D, BODIES = [], []
    made = set(g.get("id") for g in G)                                                      # (what the ground has made a solid of is drawn from the solid, not twice)
    def piece(kind, x, z, y, body=None, **more):
        """One piece at a plan point; `body`: its footprint (x0, x1, z0, z1) if a man could not stand where it stands."""
        p = O(kind=kind, at=[r4(x), r4(z)], y=[r4(v) for v in (y if isinstance(y, (list, tuple)) else [y])])
        p.update(more); D.append(p)
        if body: BODIES.append((kind, p.get("id", ""), body, p["y"][0]))
        return p
    def rect(kind, x0, x1, z0, z1, y, solid=True, **more):
        p = O(kind=kind, at=[r4((x0 + x1) / 2), r4((z0 + z1) / 2)], size=[r4(x1 - x0), r4(z1 - z0)], y=[r4(v) for v in (y if isinstance(y, (list, tuple)) else [y])])
        p.update(more); D.append(p)
        if solid: BODIES.append((kind, p.get("id", ""), (x0, x1, z0, z1), p["y"][0]))
        return p
    def on_wall(x, z, facing, half, out):
        """The footprint of a thing `half` wide either way on a wall's face, standing `out` from it."""
        nx, nz = round(math.cos(facing)), round(math.sin(facing))
        if nx: return (min(x, x + nx * out), max(x, x + nx * out), z - half, z + half)
        return (x - half, x + half, min(z, z + nz * out), max(z, z + nz * out))
    def wall(kind, x, z, y, facing, half=0, out=0, **more):
        return piece(kind, x, z, y, on_wall(x, z, facing, half, out) if half else None, facing=facing, **more)
    def tops(x0, x1, z0, z1, top):
        """The ground's own rock at one height within a rectangle, as [x0, x1, z0, z1] by turns: a floor to pave."""
        flat = []
        for g in G:
            if g["kind"] != "slab" or abs(g["top"] - top) > 1e-3 or g["id"] != "palace-rock": continue
            a0, a1, c0, c1 = g["at"][0] - g["size"][0] / 2, g["at"][0] + g["size"][0] / 2, g["at"][1] - g["size"][1] / 2, g["at"][1] + g["size"][1] / 2
            i0, i1, k0, k1 = max(a0, x0), min(a1, x1), max(c0, z0), min(c1, z1)
            if i1 - i0 > 0.02 and k1 - k0 > 0.02: flat += [r4(i0), r4(i1), r4(k0), r4(k1)]
        return flat
    def outline(boxes):
        """The edge of a union of rectangles, as stretches (x, z, x, z) with the union on the left hand."""
        xs = sorted(set(v for b in boxes for v in b[:2])); zs = sorted(set(v for b in boxes for v in b[2:]))
        inside = lambda x, z: any(b[0] < x < b[1] and b[2] < z < b[3] for b in boxes)
        cell = [[inside((xs[i] + xs[i + 1]) / 2, (zs[k] + zs[k + 1]) / 2) for k in range(len(zs) - 1)] for i in range(len(xs) - 1)]
        at = lambda i, k: 0 <= i < len(xs) - 1 and 0 <= k < len(zs) - 1 and cell[i][k]
        segs = []
        for i in range(len(xs) - 1):
            for k in range(len(zs) - 1):
                if not cell[i][k]: continue
                if not at(i, k - 1): segs.append((xs[i + 1], zs[k], xs[i], zs[k]))          # south edge, going west: the cell on the left
                if not at(i, k + 1): segs.append((xs[i], zs[k + 1], xs[i + 1], zs[k + 1]))
                if not at(i - 1, k): segs.append((xs[i], zs[k], xs[i], zs[k + 1]))
                if not at(i + 1, k): segs.append((xs[i + 1], zs[k + 1], xs[i + 1], zs[k]))
        joined = True
        while joined:
            joined = False
            for a in segs:
                for b in segs:
                    if a is b or a[2:] != b[:2]: continue
                    if (a[0] == a[2] == b[2]) or (a[1] == a[3] == b[3]): segs.remove(a); segs.remove(b); segs.append(a[:2] + b[2:]); joined = True; break
                if joined: break
        return segs

    # ---- The Quadrangle: cobbles holding the rain, the cistern's cope and lining, what a garrison leaves standing in a yard -------------------------
    D.append(O(kind="paving", id="court-cobbles", y=[QY], stone="cobble", points=tops(186.2, 213.0, -2.2, 40.0, QY)))
    CX, CZ, CR = K["cistern"]
    cistern = list(K["eight"](CX, CZ, CR)) + [(206.0, 209.9, 24, 25.4)]
    cope = [s for s in outline(cistern) if not (s[0] == s[2] == 209.9)]                      # (the steps go down at its east end: no kerb across them)
    # (Dunnottar's cistern is a great round basin. While the ground cuts it as a stepped eight the cope follows the steps, or a man would stand on drawn stone
    # over air; once the ground cuts it round (K["round"]: its radius, within a hand and a half of the cut) the cope and lining are one circle)
    if K.get("round"): D.append(O(kind="roundcope", id="cistern-cope", at=[CX, CZ], size=[2 * K["round"], 2 * K["round"]], y=[QY, K["MEET"] + 2.2], high=0.12, width=0.45, out=r4(QY - K["WATER"] + 0.6), points=[205.5, 210.4, 23.9, 25.5, 200.85, 202.35, 21.2, 22.0]))   # the steps in through the kerb; the drain's door in the lining, open to its head
    else:
        D.append(O(kind="coping", id="cistern-cope", y=[QY], high=0.12, width=0.45, out=r4(QY - K["WATER"] + 0.6), points=[r4(v) for s in cope for v in s]))
    for (x, z, a, b) in [(190.6, 13, 0.8, 0.5), (196.5, 8.5, 0.5, 0.7), (203.5, 6, 0.9, 0.5), (209.5, 11, 0.5, 0.8), (192.6, 21, 0.6, 0.9), (211.4, 20.5, 0.4, 0.6), (190.4, 31, 0.7, 0.5),
                         (210.8, 32, 0.5, 0.9), (195.5, 38.9, 0.9, 0.4), (206, 38.6, 0.6, 0.35), (207, -0.8, 0.7, 0.4), (199, 15, 1.1, 0.6), (188.2, 3, 0.5, 0.5), (196.5, 18.6, 0.5, 0.35)]:
        D.append(O(kind="puddle", at=[x, z], size=[a, b], y=[QY]))
    piece("barrel", 186.58, 3.3, QY, (186.25, 186.92, 2.95, 3.65), id="water-butt"); piece("barrel", 186.58, 38.9, QY, (186.25, 186.92, 38.55, 39.25), id="water-butt")
    piece("barrel", 212.6, 7.3, QY, (212.25, 212.95, 6.55, 8.05), id="brewhouse-butts", count=2, axis="z")
    piece("cart", 208.0, -0.9, QY, (206.8, 211.1, -1.7, -0.1), yaw=0.0)
    rect("peats", 203.6, 206.4, 39.35, 39.95, [QY, QY + 0.85], id="court-peats")
    piece("bucket", 210.35, 25.85, QY, (210.15, 210.55, 25.65, 26.05))

    # ---- The West Range: seven like doors; behind five of them two men asleep, behind the middle one the Sergeant's store -------------------------------
    D.append(O(kind="beams", id="lodging-joists", at=[182.35, 21.0], size=[5.9, 36.2], y=[UP - 0.3], axis="x", width=1.3))
    slept = (0, 1, 2, 4, 5)
    for k, (z0, z1) in enumerate(rooms):
        m = mid[k]
        wall("threshold", 186.2, m - 0.6, [QY, QY + 2.1], E, id="lodging-threshold-%d" % (k + 1), width=1.2, worn=(k == WORN))
        if k == WORN:
            # the store: what the Sergeant keeps under his own key. The stair goes down along its south side, so everything stands north of the door.
            rect("strewn", 179.4, 185.3, 20.1, z1, QY, solid=False)
            piece("barrel", 182.3, z1 - 0.42, QY, (180.9, 183.7, z1 - 0.8, z1), count=4, axis="x"); piece("sacks", 184.5, z1 - 0.5, QY, (183.9, 185.2, z1 - 1.0, z1), count=5)
            wall("chest", 179.4 + 0.24, 22.0, QY, E, of="plain"); BODIES.append(("chest", "store-kist", (179.4, 179.9, 21.5, 22.5), QY))
            wall("pikes", 185.3, z1 - 1.5, QY, W, 0.5, 0.6, count=4, high=2.3)
            continue
        rect("strewn", 179.4, 185.3, z0, z1, QY, solid=False)
        wall("cloak", 185.3, m + 0.45, QY, W, count=2)
        wall("pikes", 179.4, z0 + 0.45, QY, E, 0.3, 0.6, count=2, high=2.3)
        if k in slept:
            piece("chest", 184.2, z0 + 0.23, QY, (183.75, 184.65, z0, z0 + 0.47), facing=N, of="plain"); piece("chest", 181.6, z0 + 0.23, QY, (181.15, 182.05, z0, z0 + 0.47), facing=N, of="plain")
            piece("stool", 181.9, m - 1.3, QY, (181.7, 182.1, m - 1.5, m - 1.1))
            piece("crocks", 179.75, m + 0.8, QY, count=2)
        else:
            # the last room: where they eat, when there is anything
            rect("trestle", 180.4, 183.6, z1 - 1.25, z1 - 0.5, QY); rect("bench", 180.6, 183.4, z1 - 0.32, z1 - 0.04, QY); rect("bench", 180.6, 183.4, z1 - 1.75, z1 - 1.45, QY)
            piece("crocks", 181.4, z1 - 0.9, QY + 0.765, count=3); piece("crocks", 182.9, z1 - 0.85, QY + 0.765, count=2)
            piece("barrel", 184.85, z0 + 0.42, QY, (184.5, 185.2, z0 + 0.05, z0 + 0.8))

    # ---- The Long Gallery: light through its row of windows; the family's hangings still up between them, nothing else left --------------------------------
    D.append(O(kind="beams", id="gallery-joists", at=[182.35, 21.0], size=[5.9, 36.2], y=[EAVE], axis="x", width=1.3))
    for k, m in enumerate(mid):
        D.append(O(kind="candlebeam", id="gallery-candles-%d" % (k + 1), at=[182.4, r4(m)], y=[UP, EAVE]))
        if k < 6:
            if k % 2 == 0: wall("hanging", 179.4, m + 2.65, [UP + 0.45, UP + 2.9], E, width=2.7, of=("red", "blue", "pale")[k // 2])
            else: rect("bench", 179.45, 179.8, m + 1.7, m + 3.6, UP)
    wall("pikes", 185.3, 38.2, UP, W, 0.4, 0.6, count=3, high=2.3)
    wall("chest", 179.4 + 0.24, 3.6, UP, E, of="plain"); BODIES.append(("chest", "gallery-kist", (179.4, 179.9, 3.1, 4.1), UP))

    # ---- The Silver House: the clerk's desk and the roll on it, the pay chest ----------------------------------------------------------------------------
    wall("desk", 187.05, -2.3, UP, N, 0.55, 0.5, id="muster-roll")       # (the clerk stands at it)
    wall("shelf", 187.6, 0.9, UP + 1.45, W, width=1.0)

    # ---- The Great Chamber: the Lieutenant and six; hangings, a board along the sea wall, forms by the fire ----------------------------------------------
    D.append(O(kind="beams", id="great-joists", at=[198.3, 44.5], size=[22.6, 7.0], y=[EAVE], axis="z", width=1.25))
    for (x, z) in ((192, 45.5), (204, 46)): D.append(O(kind="candlebeam", at=[x, z], y=[UP, EAVE]))
    if "board-great" not in made:
        rect("trestle", 191.6, 195.6, 47.2, 47.95, UP); rect("bench", 192.0, 195.2, 46.72, 47.02, UP)
        piece("crocks", 192.6, 47.6, UP + 0.765, count=3); piece("crocks", 194.6, 47.55, UP + 0.765, count=2); piece("candle", 193.7, 47.6, UP + 0.765)
    rect("bench", 196.7, 198.3, 41.05, 41.38, UP); rect("bench", 200.9, 202.4, 41.05, 41.38, UP)
    wall("hanging", 187.0, 46.2, [UP + 0.4, UP + 2.8], E, width=2.8, of="red"); wall("hanging", 193.5, 48.0, [UP + 1.0, UP + 3.2], S, width=3.6, of="blue")
    wall("hanging", 199.5, 48.0, [UP + 0.4, UP + 3.0], S, width=3.6, of="red"); wall("hanging", 195.1, 41.0, [UP + 0.4, UP + 3.0], N, width=2.6, of="pale")
    wall("chest", 187.0 + 0.24, 45.0, UP, E, of="plain"); BODIES.append(("chest", "great-kist", (187.0, 187.5, 44.5, 45.5), UP))
    wall("pikes", 187.0, 41.6, UP, E, 0.4, 0.6, count=3, high=2.3)
    wall("cloak", 188.9, 41.0, UP, N, count=3)
    wall("cloak", 213.4, 43.0, UP, N, count=2)                                              # the vestibule

    # ---- The King's Chamber, behind the lit window: the house's best bed, its chest, the lamp that is trimmed each night to be seen -----------------------
    D.append(O(kind="beams", id="kings-joists", at=[215.0, 52.8], size=[6.4, 6.4], y=[EAVE], axis="x", width=1.1))
    wall("bed", 215.1, 56.0, UP, S, 0.8, 2.15, id="kings-bed", of="tester")
    D.append(O(kind="lamp", id="the-lamp", at=[211.45, 54.38], y=[UP + 0.4]))
    rect("trestle", 214.6, 216.0, 49.65, 50.3, UP); piece("stool", 215.3, 50.75, UP, (215.1, 215.5, 50.55, 50.95)); piece("crocks", 215.0, 49.95, UP + 0.765, count=2); piece("candle", 215.7, 49.95, UP + 0.765)
    D.append(O(kind="hearth", id="kings-hearth", at=[218.2, 52.9], y=[UP, UP + 1.3], width=1.2, facing=W, lit=0.0))
    wall("hanging", 213.0, 56.0, [UP + 0.4, UP + 3.0], S, width=2.2, of="red"); wall("hanging", 217.2, 56.0, [UP + 0.9, UP + 3.0], S, width=1.8, of="blue"); wall("hanging", 211.8, 51.3, [UP + 0.4, UP + 3.0], E, width=2.6, of="red")
    wall("cloak", 216.45, 49.6, UP, N)

    # ---- The kitchens: the one fire in the house -----------------------------------------------------------------------------------------------------------
    D.append(O(kind="paving", id="kitchen-flags", y=[KY], stone="flags", points=tops(191.0, 209.6, 41.0, 48.0, KY)))
    wall("hearthgear", 196.0, 48.0, KY, S, id="kitchen-irons", width=3.4, lit=1.0); BODIES.append(("hearthgear", "kitchen-irons", (194.4, 197.6, 47.2, 48.0), KY))
    D.append(O(kind="hams", at=[194.5, 44.5], y=[49.15], count=6, axis="x")); D.append(O(kind="hams", at=[198.6, 45.6], y=[49.0], count=4, axis="x"))
    rect("trestle", 192.0, 196.6, 41.05, 41.75, KY); piece("crocks", 192.7, 41.4, KY + 0.765, count=3); piece("crocks", 194.4, 41.35, KY + 0.765, count=4); piece("crocks", 196.0, 41.45, KY + 0.765, count=2)
    piece("barrel", 191.45, 42.6, KY, (191.1, 191.8, 41.9, 43.3), count=2, axis="z")
    rect("peats", 198.35, 199.5, 47.35, 47.95, [KY, KY + 0.8]); rect("logs", 191.2, 192.2, 47.35, 47.9, [KY, KY + 0.55])
    piece("stool", 192.75, 46.2, KY, (192.55, 192.95, 46.0, 46.4)); piece("sacks", 191.75, 44.9, KY, (191.1, 192.3, 44.5, 45.3), count=4)
    piece("crocks", 198.0, 47.6, KY, count=2)
    rect("trough", 203.2, 205.4, 47.3, 47.95, KY); piece("bucket", 205.85, 47.65, KY, (205.65, 206.05, 47.45, 47.85)); wall("shelf", 207.9, 48.0, KY + 1.45, S, width=1.4)
    wall("cloak", 202.6, 46.7, KY, E, count=2)

    # ---- The East Range: brewhouse, bakehouse (its oven still warm), the Sergeant's room ------------------------------------------------------------------
    D.append(O(kind="paving", id="east-flags", y=[QY], stone="flags", points=tops(213.9, 220.4, -2.1, 24.2, QY)))
    D.append(O(kind="beams", id="east-joists", at=[217.45, 11.05], size=[7.1, 26.3], y=[49.6], axis="x", width=1.4))
    if "tun-brewhouse" not in made: piece("vat", 218.7, 0.2, QY, (217.8, 219.6, -0.7, 1.1), width=0.85, high=1.0)
    piece("vat", 216.3, -1.2, QY, (215.65, 216.95, -1.85, -0.55), width=0.6, high=0.8)
    piece("barrel", 219.95, 5.6, QY, (219.4, 220.5, 4.1, 7.1), count=4, axis="z", of="lying"); piece("bucket", 217.3, -1.5, QY, (217.1, 217.5, -1.7, -1.3))
    rect("trestle", 214.0, 214.75, 9.2, 11.4, QY); piece("crocks", 214.35, 10.3, QY + 0.765, count=3)
    piece("sacks", 219.9, 13.9, QY, (219.3, 220.5, 13.4, 14.4), count=5); rect("peats", 219.7, 220.9, 7.6, 8.5, [QY, QY + 0.7])
    wall("bed", 221.0, 18.2, QY, W, 0.55, 2.0, id="sergeants-bed")
    rect("trestle", 215.6, 216.7, 20.1, 20.9, QY); piece("candle", 216.5, 20.5, QY + 0.765); piece("crocks", 216.0, 20.4, QY + 0.765, count=2); piece("stool", 215.95, 21.45, QY, (215.75, 216.15, 21.25, 21.65))
    wall("chest", 219.5, 24.2 - 0.24, QY, S, of="plain"); BODIES.append(("chest", "sergeants-kist", (219.05, 219.95, 23.7, 24.2), QY))
    wall("cloak", 221.0, 21.6, QY, W, count=2); wall("pikes", 215.2, 16.0, QY, N, 0.4, 0.6, count=3, high=2.3)

    # ---- The Long Cellar: straw, rings in the wall, the stillage with its casks long empty; a candle end ----------------------------------------------------
    for (x0, x1, z0, z1) in ((215.8, 220.4, 25.2, 33.0), (217.2, 220.4, 33.0, 36.6), (215.8, 220.4, 36.6, 41.0)): rect("strewn", x0, x1, z0, z1, KY, solid=False)
    for z in (29.4, 33.4, 38.9): wall("ringbolt", 220.4, z, KY + 1.0, W)
    piece("barrel", 216.3, 29.6, KY, (215.8, 216.85, 28.5, 30.7), count=3, axis="z", of="lying")
    piece("bucket", 216.05, 40.6, KY, (215.85, 216.25, 40.4, 40.8)); piece("candle", 218.0, 38.0, KY)
    piece("barrel", 219.3, 31.6, 39.0, (218.8, 219.85, 30.9, 32.3), count=2, axis="z", of="lying")        # the lower vault

    # ---- The Thieves' Hole and the Old Drain: straw long rotten, a ring in the wall, water standing where the stair turns ------------------------------------
    rect("strewn", 196.0, 206.0, 22.6, 32.8, HY, solid=False)
    wall("ringbolt", 193.0, 28.0, HY + 1.1, E); piece("strawheap", 195.6, 31.2, HY, size=[1.1, 0.9], high=0.35); piece("bucket", 196.3, 24.6, HY, (196.1, 196.5, 24.4, 24.8))
    piece("candle", 203.0, 35.2, HY)
    # (place-looks.json) the boat scratched low on the hole's north wall, by the candle's door, a burnt-out end on the floor under it; and in the
    # Silver House the order of June 1651 nailed by the gallery's door, a candle on a pricket beside it
    wall("scratch", 201.0, 36.5, HY + 0.28, -math.pi / 2, width=0.6, id="scratched-boat"); piece("candle", 201.45, 36.36, HY, of="end")
    wall("notice", K["IX0"], 1.4, UP + 1.45, 0.0, lit=1.0, id="order-1651")
    y, length, turns = HY, 54.7, []
    for (run, x, z) in ((12.2, 207, 2), (16.2, 189, 2), (12.2, 189, 16)):
        y += (K["MEET"] - HY) * run / length
        D.append(O(kind="puddle", at=[x, z], size=[0.6, 0.5], y=[r4(y)]))
    D.append(O(kind="puddle", at=[206.0, 17.4], size=[0.9, 0.6], y=[K["MEET"]])); D.append(O(kind="puddle", at=[204.9, 14.2], size=[0.5, 0.4], y=[K["MEET"]]))

    # ---- The Water Gate: the watch's lantern set down on the cliff's step ------------------------------------------------------------------------------------
    D.append(O(kind="lamp", id="watergate-lantern", at=[184.6, 49.7], y=[KY + 0.5]))

    # ---- The rock's own faces to the sea, north and east: the crag swelling out of the cliff's planes (the sea's file has them as flat walls). Where the
    # climb goes up the east face the swell is a hand and no more (men lean on it); the Sea-Gate's arch and the stretch under the barred window are
    # left as they are, built stone and the stain on it. ------------------------------------------------------------------------------------------------------
    D.append(O(kind="rockwrap", id="rock-east-south", at=[200.25, 4.5], size=[43.5, 29.0], y=[0, 43.0], sides="e", out=0.6, width=1.4))
    D.append(O(kind="rockwrap", id="rock-east-climb", at=[200.25, 37.75], size=[43.5, 21.5], y=[0, 43.0], sides="e", out=0.14, width=0.0))
    D.append(O(kind="rockwrap", id="rock-north", at=[194.2, 23.5], size=[31.6, 53.0], y=[0, 42.5], sides="n", out=0.6, width=1.6))

    clear(G, place, BODIES)
    return D

def clear(G, place, bodies, room=0.4):
    """Every body out of every proved way, patrol and post on its own floor: a way is walked over the ground's solids, so each of its points has its height."""
    slabs = [(g["at"][0] - g["size"][0] / 2, g["at"][0] + g["size"][0] / 2, g["at"][1] - g["size"][1] / 2, g["at"][1] + g["size"][1] / 2, g["top"]) for g in G if g["kind"] == "slab"]
    def walk(points, level):
        out = []
        for (a, b) in zip(points, points[1:]):
            n = max(1, int(math.hypot(b[0] - a[0], b[1] - a[1]) / 0.15))
            for i in range(n + 1):
                x, z = a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n
                under = [s[4] for s in slabs if s[0] <= x <= s[1] and s[2] <= z <= s[3] and abs(s[4] - level) < 0.7]
                if under: level = min(under, key=lambda t: abs(t - level))
                out.append((x, z, level))
        return out
    points = []
    for w in place["proof"]["walks"] + place["proof"]["drops"]: points += [(p, "the way " + w["link"]) for p in walk(w["points"], w["floor"])]
    for m in place["men"]:
        x, y, z = m["post"]
        points.append(((x, z, y), "the post of " + m["id"]))
        if "patrol" in m: points += [(p, "the patrol of " + m["id"]) for p in walk(m["patrol"] + m["patrol"][:1], y)]
    for s in place["spots"]: points.append(((s["at"][0], s["at"][1], s["y"]), "the spot " + s["id"]))
    faults = []
    for (kind, name, (x0, x1, z0, z1), y) in bodies:
        hit = set(what for ((x, z, level), what) in points if x0 - room < x < x1 + room and z0 - room < z < z1 + room and abs(level - y) < 1.2)
        if hit: faults.append("%s %s at %.1f..%.1f, %.1f..%.1f (+%.1f) stands in %s" % (kind, name, x0, x1, z0, z1, y, ", ".join(sorted(hit))))
    if faults: raise SystemExit("palace dress: " + str(len(faults)) + " in the way:\n  " + "\n  ".join(faults))
