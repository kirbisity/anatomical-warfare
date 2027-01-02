"""The Last Night's place.json and level.json (the play's: men, rounds, searches, lights of the watch, sounds, areas):
    python make_lastnight_place.py GROUND.json [--out DIR]
GROUND.json is the scene's part (make_lastnight_ground.py: the quarter's yards and houses). The town round them is the baked town's own
(places/pyongyangtown.json) less what the scene writes again ("replaces"), its south bound opened at the gap to the bank as the web's night has it.
Frame: the town's own numbers, x east and z south, streets at y 0; a facing is the plan's (counter-clockwise from +x in (x, z)).
The ways of the searchers are not drawn by hand: they are found here on the solids themselves (Ground.way), from a yard's gate to each thing in a house that
could hide a man (the scene's "hides") and out again, so that a wall moved is a way found anew. What cannot be reached is printed and left out."""
import heapq, json, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
CONTENT = os.path.join(HERE, "..", "..", "Assets", "StreamingAssets", "Content")
OUT = sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv else os.path.join(CONTENT, "stories", "lastnight")
ground = json.load(open(sys.argv[1], encoding="utf8"))
town = json.load(open(os.path.join(CONTENT, "places", "pyongyangtown.json"), encoding="utf8"))["solids"]
# (The family's door is clear, so that a man can stand before it; the scene's next file has it so: until then, here.)
for g in ground["ground"]:
    if g.get("id") == "n1-slid-roof" and g["size"][0] > 2: g["at"][0], g["size"][0] = 22.95, 1.1
    if g.get("id") == "n1-slid-eave" and g["size"][0] > 5: g["at"][0], g["size"][0] = 24.7, 4.6
# (A door's sill is stepped on, so it is a floor, not a wall: a wall stops a man who stands lower than its top.)
for g in ground["ground"]:
    if g["kind"] == "wall" and (g.get("id", "").endswith("-s") or (g.get("id", "").endswith("s") and g["id"][-2].isdigit())) and g["top"] <= 1.4: g["kind"] = "slab"
# The long lane behind the market's houses (z 66), bare walls on both sides, where a pair with a torch and the tracker go by: what one can be behind there. In the store before its hatch the jars stand to
# one side and straw lies in the corner beside the hole, out of the line of it (whoever watches from the hole itself is in the light when they pass two metres off); and half way along the lane a burnt cart
# with a fallen wall's rubble at its east end: room for one between it and the wall (1.1 m: in 0.8 nobody got in). (By id: the file read may be this one's own.)
def put(row, item):
    for k, old in enumerate(row):
        if old.get("id") == item["id"]: row[k] = item; return
    row.append(item)


for row in (ground["hides"], ground["dress"]):
    for h in row:
        if h.get("id") == "m2h-store3-jars": h["at"], h["size"] = [45.95, 62.4], [0.9, 1.5]
put(ground["hides"], {"id": "m2h-store3-straw", "house": "m2h", "kind": "straw", "at": [47.4, 62.6], "size": [0.8, 1.2], "y": [0.0, 0.9], "from": [46.8, 61.65]})
put(ground["dress"], {"kind": "straw", "id": "m2h-store3-straw", "at": [47.4, 62.6], "size": [0.8, 1.2], "y": [0.0, 0.9], "house": "m2h"})
put(ground["ground"], {"kind": "wall", "id": "lane-cart", "at": [36.9, 65.75], "size": [2.6, 1.3], "yaw": 0, "bottom": -0.3, "top": 1.0, "style": "wood", "stone": "timber"})
put(ground["dress"], {"kind": "cart", "id": "lane-cart", "at": [36.9, 65.75], "size": [2.6, 1.3], "y": [0, 1.0], "burnt": True})
put(ground["ground"], {"kind": "slab", "id": "lane-rubble", "at": [38.6, 65.2], "size": [0.7, 2.5], "yaw": 0, "bottom": -0.3, "top": 0.9, "style": "rubble"})
# (The same in the lane before the river, z 99, where two pairs and the black ones go by: a cart against its north wall, closed to the east.)
put(ground["ground"], {"kind": "wall", "id": "river-lane-cart", "at": [29.2, 98.7], "size": [2.6, 1.3], "yaw": 0, "bottom": -0.3, "top": 1.0, "style": "wood", "stone": "timber"})
put(ground["dress"], {"kind": "cart", "id": "river-lane-cart", "at": [29.2, 98.7], "size": [2.6, 1.3], "y": [0, 1.0]})
put(ground["ground"], {"kind": "slab", "id": "river-lane-rubble", "at": [30.9, 97.85], "size": [0.7, 1.8], "yaw": 0, "bottom": -0.3, "top": 0.9, "style": "rubble"})
# (And in the yard before that lane, east of the gate one leaves it by: firewood stacked out from the wall, with room behind it. Who waits for the lane there is not in the house when the pair comes to search it.)
put(ground["ground"], {"kind": "wall", "id": "l1b-stack", "at": [26.6, 95.15], "size": [0.8, 2.6], "yaw": 0, "bottom": -0.3, "top": 1.1, "style": "wood", "stone": "timber"})
# (The market street's west edge, the way by the lanes: what is left standing of two shop fronts. Without them it lay in the gate's firelight all night long and the man there never looked away. The gap between
# them is open to the gate and to the market fire.)
put(ground["ground"], {"kind": "wall", "id": "market0-front", "at": [55.6, 48.3], "size": [0.4, 10.6], "yaw": 0, "bottom": -0.3, "top": 2.4, "style": "burnt", "stone": "timber"})
put(ground["ground"], {"kind": "wall", "id": "market1-front", "at": [55.6, 60.0], "size": [0.4, 5.0], "yaw": 0, "bottom": -0.3, "top": 2.4, "style": "burnt", "stone": "timber"})
# (The narrow lane x 33 between z 68 and 97, thirty metres of bare walls down which the black ones come: two carts against its west wall, each closed to the south by what has fallen from the wall.)
for k, z in enumerate((79.0, 92.0)):
    put(ground["ground"], {"kind": "wall", "id": "alley%d-cart" % k, "at": [32.7, z], "size": [1.3, 2.6], "yaw": 0, "bottom": -0.3, "top": 1.0, "style": "wood", "stone": "timber"})
    put(ground["dress"], {"kind": "cart", "id": "alley%d-cart" % k, "at": [32.7, z], "size": [1.3, 2.6], "y": [0, 1.0], "burnt": k == 1})
    put(ground["ground"], {"kind": "slab", "id": "alley%d-rubble" % k, "at": [32.15, z + 1.7], "size": [2.4, 0.7], "yaw": 0, "bottom": -0.3, "top": 0.9, "style": "rubble"})
# (and the lane on past the cross lane, to the wall: one more against its east side, closed to the north, whence they come, and past where the black one turns round)
put(ground["ground"], {"kind": "wall", "id": "alley2-cart", "at": [33.75, 110.4], "size": [1.3, 2.6], "yaw": 0, "bottom": -0.3, "top": 1.0, "style": "wood", "stone": "timber"})
put(ground["dress"], {"kind": "cart", "id": "alley2-cart", "at": [33.75, 110.4], "size": [1.3, 2.6], "y": [0, 1.0], "burnt": False})
put(ground["ground"], {"kind": "slab", "id": "alley2-rubble", "at": [33.7, 108.7], "size": [1.6, 0.7], "yaw": 0, "bottom": -0.3, "top": 0.9, "style": "rubble"})
GAP, LINES = (9, 15), (124.5, 130)
PI = math.pi


def inside(p, box):
    return abs(p[0] - box["at"][0]) <= box["size"][0] / 2 and abs(p[1] - box["at"][1]) <= box["size"][1] / 2


solids = []
for s in town:
    s = {k: (float(v["$number"]) if isinstance(v, dict) and "$number" in v else v) for k, v in s.items() if v is not None}
    bound = s["kind"] == "wall" and s.get("bottom") == -20 and abs(s.get("yaw", 0)) < 1e-6
    if bound and any(abs(s["at"][1] - z) < 0.01 for z in LINES):
        x0, x1 = s["at"][0] - s["size"][0] / 2, s["at"][0] + s["size"][0] / 2
        for a, b in ((x0, min(x1, GAP[0])), (max(x0, GAP[1]), x1)):
            if b > a: solids.append(dict(s, at=[(a + b) / 2, s["at"][1]], size=[b - a, s["size"][1]]))
        continue
    if s["kind"] != "field" and any(inside(s["at"], r) for r in ground["replaces"]): continue
    # (the simulation's yaw turns the other way from the plan's: StorySpace.Yaw turns every solid's once more as it is read)
    if s.get("yaw"): s["yaw"] = -s["yaw"]
    else: s.pop("yaw", None)
    if s["kind"] == "field":
        # (the bank and the river are one piece of land in the town: cut across where the bank's slope has come down to the ice, on a row of its own heights, so that prints lie on the one and not on the other)
        far = s["at"][1] > 300
        if far:
            z0, step, row = s["at"][1] - s["size"][1] / 2, s["size"][1] / s["cells"][1], int(s["cells"][0]) + 1
            k = next(j for j in range(int(s["cells"][1]) + 1) if max(s["heights"][j * row:(j + 1) * row]) - min(s["heights"][j * row:(j + 1) * row]) < 1e-6)
            solids.append(dict(s, at=[s["at"][0], z0 + k * step / 2], size=[s["size"][0], k * step], cells=[s["cells"][0], k], heights=s["heights"][:(k + 1) * row], style="snow"))
            s = dict(s, at=[s["at"][0], (z0 + k * step + s["at"][1] + s["size"][1] / 2) / 2], size=[s["size"][0], s["size"][1] - k * step], cells=[s["cells"][0], s["cells"][1] - k], heights=s["heights"][k * row:])
        s["style"] = "ice" if far else "snow"
    solids.append(s)


class Ground:
    """The solids of a part of the town cut into cells: where a man can stand, and the way from one point to another."""
    CELL, WIDE, STEP, MAN, LOW = 0.15, 0.3, 0.43, 1.75, 0.68

    def __init__(self, parts, x0, z0, x1, z1):
        self.x0, self.z0, self.nx, self.nz = x0, z0, int((x1 - x0) / self.CELL) + 1, int((z1 - z0) / self.CELL) + 1
        self.floor, self.block, self.known, self.brinks = {}, {}, {}, {}
        for s in parts:
            if s["kind"] in ("field", "ceiling"): continue
            c, w = math.cos(-s.get("yaw", 0)), math.sin(-s.get("yaw", 0))
            hu, hv = s["size"][0] / 2, s["size"][1] / 2
            far = math.hypot(hu, hv) + self.WIDE
            for i in range(max(0, int((s["at"][0] - far - x0) / self.CELL)), min(self.nx, int((s["at"][0] + far - x0) / self.CELL) + 2)):
                for j in range(max(0, int((s["at"][1] - far - z0) / self.CELL)), min(self.nz, int((s["at"][1] + far - z0) / self.CELL) + 2)):
                    dx, dz = x0 + i * self.CELL - s["at"][0], z0 + j * self.CELL - s["at"][1]
                    u, v = dx * c - dz * w, dx * w + dz * c
                    part = max(0, min(1, (u + hu) / (2 * hu)))
                    top = s.get("top", 0)
                    if s["kind"] == "ramp": top = s["from"] + (s["to"] - s["from"]) * part
                    if s["kind"] == "stairs": top = s["from"] + s["rise"] * min(s["steps"], int(part * s["steps"]) + 1)
                    # (his shoulders against a wall; a floor higher than a step as well; a beam touches him only where he is under it)
                    if abs(u) <= hu + self.WIDE and abs(v) <= hv + self.WIDE:
                        self.block.setdefault((i, j), []).append((s.get("bottom", -9), top, s["kind"] == "wall", s["kind"] == "wall" or (abs(u) <= hu + 0.08 and abs(v) <= hv + 0.08)))
                    if s["kind"] != "wall" and abs(u) <= hu + 1e-6 and abs(v) <= hv + 1e-6: self.floor.setdefault((i, j), set()).add(round(top, 2))

    def floors(self, key, y, high, drop=0.46):
        """The floor a man coming from the height y stands on here, as a list of one or none."""
        k = (key, y, high, drop)
        if k not in self.known: self.known[k] = self._floors(key, y, high, drop)
        return self.known[k]

    def _floors(self, key, y, high, drop):
        tops = [t for t in list(self.floor.get(key, ())) + [0.0] if t <= y + self.STEP]
        if not tops: return []
        t = max(tops)
        if t < y - drop: return []
        for b, top, wall, near in self.block.get(key, ()):
            if top > t + (0.02 if wall else self.STEP) and b < t + high and (near or b < t + 0.3): return []
        return [t]

    def cell(self, p):
        return int(round((p[0] - self.x0) / self.CELL)), int(round((p[1] - self.z0) / self.CELL))

    def at(self, key):
        return [round(self.x0 + key[0] * self.CELL, 2), round(self.z0 + key[1] * self.CELL, 2)]

    def near(self, p, y, high, far=1.0):
        """The standing place nearest a point, on the floor nearest y."""
        (i, j), r, best = self.cell(p), int(far / self.CELL), None
        for di in range(-r, r + 1):
            for dj in range(-r, r + 1):
                d = math.hypot(di, dj) * self.CELL
                if d > far: continue
                for t in self.floors((i + di, j + dj), y, high):
                    cost = d + abs(t - y) * 2
                    if best is None or cost < best[0]: best = (cost, (i + di, j + dj, t))
        return best and best[1]

    def way(self, a, b, high=MAN, ya=0.0, yb=0.0, near=1.0, round=None, drop=0.46):
        """`round`: how far outside the two points' box it may go (m).
        The way from a to b as points with their floors, drawn tight; None where there is none for a man of that height."""
        start, goal = self.near(a, ya, high, near), self.near(b, yb, high, near)
        if start is None or goal is None: return None
        lim = [0, 0, self.nx, self.nz]
        if round is not None:
            m = int(round / self.CELL)
            lim = [max(0, min(start[0], goal[0]) - m), max(0, min(start[1], goal[1]) - m), min(self.nx, max(start[0], goal[0]) + m), min(self.nz, max(start[1], goal[1]) + m)]
        came, cost, todo = {start: None}, {start: 0.0}, [(0.0, start)]
        while todo:
            _, n = heapq.heappop(todo)
            if n == goal: break
            for di in (-1, 0, 1):
                for dj in (-1, 0, 1):
                    if not di and not dj: continue
                    k = (n[0] + di, n[1] + dj)
                    if not (lim[0] <= k[0] < lim[2] and lim[1] <= k[1] < lim[3]): continue
                    if di and dj and not (self.floors((n[0] + di, n[1]), n[2], high, drop) and self.floors((n[0], n[1] + dj), n[2], high, drop)): continue
                    for t in self.floors(k, n[2], high, drop):
                        if di and dj and abs(t - n[2]) > 0.05: continue
                        # (creeping is some five times as slow as walking: only where he must)
                        c = cost[n] + math.hypot(di, dj) * self.CELL * (5 if high < self.MAN and not self.floors(k, n[2], self.MAN, drop) else 1) + abs(t - n[2]) + (0 if self.free(k, t, high) else 0.25) + (0.4 if self.brink(k, t) > 0.15 else 0) + (0.4 if self.ledge(k, t) else 0)
                        m = (k[0], k[1], t)
                        if c < cost.get(m, 1e9) - 1e-9:
                            cost[m], came[m] = c, n
                            heapq.heappush(todo, (c + math.hypot(k[0] - goal[0], k[1] - goal[1]) * self.CELL, m))
        if goal not in came: return None
        line = [goal]
        while came[line[-1]] is not None: line.append(came[line[-1]])
        line.reverse()
        kept, i = [line[0]], 0
        while i < len(line) - 1:
            j = min(len(line) - 1, i + 160)
            if high < self.MAN:   # (a piece is all creeping or all walking)
                low = bool(self.floors(line[i + 1][:2], line[i + 1][2], self.MAN, drop))
                j = next((k - 1 for k in range(i + 2, j + 1) if bool(self.floors(line[k][:2], line[k][2], self.MAN, drop)) != low), j)
            while j > i + 1 and not self.straight(line[i], line[j], high, drop): j -= 1
            kept.append(line[j])
            i = j
        return [self.at(n) + [n[2]] for n in kept]

    # (a cell with room round it: the way keeps off the walls where it can)
    def free(self, key, y, high):
        return all(self.floors((key[0] + di, key[1] + dj), y, high) for di, dj in ((2, 0), (-2, 0), (0, 2), (0, -2)))

    def brink(self, key, t):
        """How far it goes down on both hands and before and behind at once within 0.45 m of here (m): 0 in the middle of a tread or along a veranda's edge, more on a tread's corner."""
        k = (key, t)
        if k not in self.brinks:
            def down(di, dj):
                tops = [f for f in list(self.floor.get((key[0] + di, key[1] + dj), ())) + [0.0] if f <= t + self.STEP]
                return max(0.0, t - max(tops))
            self.brinks[k] = min(max(down(3, 0), down(-3, 0)), max(down(0, 3), down(0, -3))) if t > 0.05 else 0.0
        return self.brinks[k]

    def ledge(self, key, t):
        """Whether it goes down here by more than a step within a shoulder's breadth on any side."""
        k = (key, t, 0)
        if k not in self.brinks:
            self.brinks[k] = t > self.STEP and any(max([f for f in self.floor.get((key[0] + di, key[1] + dj), ()) if f <= t + self.STEP] + [0.0]) < t - self.STEP for di, dj in ((2, 0), (-2, 0), (0, 2), (0, -2)))
        return self.brinks[k]

    def straight(self, a, b, high, drop):
        n, y = max(abs(a[0] - b[0]), abs(a[1] - b[1])) * 2, a[2]
        last = (a[0], a[1])
        for k in range(1, n + 1):
            tops = self.floors((int(round(a[0] + (b[0] - a[0]) * k / n)), int(round(a[1] + (b[1] - a[1]) * k / n))), y, high, drop)
            if not tops: return False
            # (a step up or down is taken in the middle of its tread, not over the corner)
            here = (int(round(a[0] + (b[0] - a[0]) * k / n)), int(round(a[1] + (b[1] - a[1]) * k / n)))
            if abs(tops[0] - a[2]) > 0.05 and self.brink(here, tops[0]) > 0.15: return False
            # (and with both feet on it: a shoulder's breadth round the last place on the one floor and the first on the other it goes nowhere down by more than a tread)
            if abs(tops[0] - y) > 0.05:
                if min(abs(a[0] - b[0]), abs(a[1] - b[1])) > 0.35 * max(abs(a[0] - b[0]), abs(a[1] - b[1])): return False     # (up and down square to the edge, not slantwise)
                least = min(y, tops[0]) - 0.3
                for p in (last, here):
                    for di, dj in ((3, 0), (-3, 0), (0, 3), (0, -3)):
                        if max([f for f in self.floor.get((p[0] + di, p[1] + dj), ()) if f <= max(y, tops[0]) + self.STEP] + [0.0]) < least: return False
            # (not along the very edge of a veranda, where he would step off it)
            if 4 < k < n - 3 and abs(tops[0] - y) <= 0.05 and self.ledge(here, tops[0]): return False
            last = here
            y = tops[0]
        return abs(y - b[2]) < 0.05


# (What each is made of, for the ear: how dull a voice is through it.)
STONE = {"yardwall": "mud", "burnt": "timber", "paper": "paper", "ondol": "mud", "boards": "timber", "wood": "timber", "post": "timber", "rack": "timber", "trunk": "timber", "loft": "timber", "over": "thatch",
         "tiles": "mud", "snow": "snow", "earth": "mud"}
for s in ground["ground"]:
    stone = STONE.get(s.get("style")) or ("plaster" if s["kind"] == "wall" and "style" not in s else None)
    if stone: s["stone"] = stone

land = Ground(solids + ground["ground"], 6, -4, 94, 128)


def flat(way): return [[p[0], p[1]] for p in way]


def long(way): return sum(math.dist(p[:2], q[:2]) for p, q in zip(way, way[1:]))


# ---- The search: each house from its yard's gate -----------------------------------------------------------------------------------------------------
gates = {}
for w in ground["ways"]:
    if w["kind"] == "gate": gates.setdefault(w["yard"], w["at"] + [1 if "-s-" in w["id"] else -1])
SECONDS = {"look": 3, "under": 4, "lift": 3.5, "spear": 3.5}
DOES = {"maru": "under", "quilts": "spear", "straw": "spear", "jars": "lift", "sacks": "lift", "cellar": "lift", "screen": "look"}
searched, lost = {}, []


doors = {}


def door(yard):
    """Where a pair stands and speaks before a yard's houses: inside its gate and to one side, toward the houses. (Outside, in the lane, they stood before the drain's mouth each time they went from the
    one house to the other, and their torch shone into it.)"""
    if yard not in doors:
        x, z, out = gates[yard]
        middle = [h["at"][0] for h in ground["houses"] if h["yard"] == yard]
        side = 1 if sum(middle) / len(middle) >= x else -1
        spot = next((s for s in (land.near([x + side * lateral * way, z - out * deep], 0.0, land.MAN, 0.6) for deep in (2.0, 2.6) for lateral in (2.8, 2.2) for way in (1, -1)) if s and s[2] < 0.05 and land.way([x, z + out * 1.2], land.at(s), near=0.6, round=6)), None)
        doors[yard] = land.at(spot) if spot else [x, z + out * 1.6]
    return doors[yard]


def landed(w):
    """The points between a way's ends, and where it climbs one more at the top of the stones and one a metre on: the second of a pair, a step behind, turns toward the next point once he is near this one,
    and would leave the stones by their side."""
    points = []
    for p, q in zip(w, w[1:]):
        far = math.dist(p[:2], q[:2])
        if q[2] - p[2] > 0.2 and far > 1.2:
            for k in range(1, int(far / 0.15)):
                s = k * 0.15 / far
                at = [round(p[i] + (q[i] - p[i]) * s, 2) for i in (0, 1)]
                c = land.near(at, q[2], land.MAN, 0.25)
                if c and abs(c[2] - q[2]) < 0.05:
                    points += [[round(p[i] + (q[i] - p[i]) * (s + on / far), 2) for i in (0, 1)] for on in (0.3, 1.3) if s + on / far < 0.95]
                    break
        points.append(q[:2])
    return points[:-1]


def house_stops(house, first):
    """The way in, the stops and the way out of one house; None where a searcher cannot come in."""
    fronts = [o for o in house["openings"] if o["kind"] in ("door", "open", "gap") and "front" in o["id"]] or [dict(at=h["from"], y=0.0) for h in ground["hides"] if h["house"] == house["id"]]
    yards = house["yard"].lower()
    hides = [h for h in ground["hides"] if h["house"] == house["id"] or (first and h["house"] == yards)]
    into = None
    for o in sorted(fronts, key=lambda o: o["y"]):
        into = land.way(door(house["yard"]), o["at"], yb=o["y"], near=0.9, round=12)
        if into: break
    if not into: return None
    at, y, stops = into[-1][:2], into[-1][2], []
    todo = [(o["at"], o["y"], "look", None) for o in house["openings"] if "part" in o["id"] and o["kind"] in ("door", "gap")]
    todo += [(h["from"], h["y"][0] if h["kind"] not in ("maru", "jars") or h["y"][0] > 0.5 else 0.0, DOES[h["kind"]], h) for h in hides]
    while todo:
        # (the nearest by the way there, as a man who goes through a house takes it)
        ways = [(land.way(at, t[0], ya=y, yb=t[1], near=0.8, round=6), t) for t in todo]
        ways = [(long(w), i, w, t) for i, (w, t) in enumerate(ways) if w]
        if not ways:
            lost.extend(house["id"] + ": " + (t[3]["id"] if t[3] else "the room beyond %s" % t[0]) for t in todo)
            break
        _, _, w, t = min(ways)
        todo.remove(t)
        stops += [{"do": "pass", "at": p[:2]} for p in landed(w)]
        spot, h = w[-1], t[3]
        stop = {"do": t[2], "at": spot[:2], "seconds": SECONDS[t[2]]}
        to = h["at"] if h else [2 * t[0][0] - at[0], 2 * t[0][1] - at[1]]
        if math.dist(to, spot[:2]) < 0.3: to = [house["at"][0], house["at"][1]]
        stop["to"] = [round(to[0], 2), round(to[1], 2)]
        if h and t[2] in ("spear", "under"): stop["y"] = round(h["y"][0] + 0.35, 2)
        if h and t[2] == "lift": stop["box"] = {"at": h["at"], "size": [h["size"][0] + 0.4, h["size"][1] + 0.4], "y": [h["y"][0] - 0.6, h["y"][1] + 0.6]}
        if h and t[2] == "spear":
            # (the other steps up to it: his spear from there reaches into the heap)
            by = land.near([spot[0] + (h["at"][0] - spot[0]) * 0.35, spot[1] + (h["at"][1] - spot[1]) * 0.35], spot[2], land.MAN, 0.8)
            if by and math.dist(land.at(by), spot[:2]) > 0.55: stop["by"] = land.at(by)
        stops.append(stop)
        at, y = spot[:2], spot[2]
    out = land.way(at, door(house["yard"]), ya=y, round=12)
    if not out: return None
    return {"id": house["id"], "in": flat(into), "stops": stops, "out": flat(out[1:]) or [door(house["yard"])]}


firsts = set()
for house in ground["houses"]:
    if house["yard"] not in gates: lost.append(house["id"] + ": its yard has no gate"); continue
    made = house_stops(house, house["yard"] not in firsts)
    if made: searched[house["id"]] = made; firsts.add(house["yard"])
    else: lost.append(house["id"] + ": no way in for a man with a torch")


def course(places):
    """Houses and points in a row, with the ways between them found."""
    row, at = [], None
    for p in list(places) + [places[0]]:
        first = searched[p]["in"][0] if isinstance(p, str) else p
        if at is not None:
            way = land.way(at, first, round=30)
            if way is None: raise SystemExit("no way from %s to %s" % (at, p))
            row += flat(way[1:-1])
        row.append(p)
        at = searched[p]["out"][-1] if isinstance(p, str) else p
    return row[:-1]


def visit(seconds, back):
    """The pair's coming back to the family's house: their talk in the street, quiet at the gate; the light stays in the yard, west of the door, the other goes up on the veranda and stands before
    the door, and listens; then away through the gate. `back`: he turns round once more on the steps. (The light where it stands cannot fall through the door on him who lies by the quilts.)"""
    yard, door_at = [19.4, 24.4], [21.85, 25.95]
    legs = [{"do": "talk", "at": [27, 6], "seconds": 3}, {"do": "talk", "at": [24.4, 12.4], "seconds": 3}]
    legs += [{"do": "pass", "at": p} for p in flat(land.way([24.4, 12.4], yard)[1:-1])]
    # (on the veranda he stands quite still and listens; then puts his head and one foot over the sill and looks to one side and the other; draws back, listens once more, and goes. The sill, not the
    # room: from there the bed's corner is further than he sees one who lies in the dark.)
    sill = [21.85, 26.6]
    # (the other up and down again by the stones before the door, as he came)
    foot = {"do": "pass", "at": yard, "by": [21.85, 24.2]}
    legs += [foot, {"do": "listen", "at": yard, "by": door_at, "to": [21.9, 28], "seconds": seconds - 7}, {"do": "look", "at": yard, "by": sill, "to": [21.9, 28.4], "seconds": 4},
             {"do": "listen", "at": yard, "by": door_at, "to": [21.9, 28], "seconds": 3}]
    if back: legs += [foot, {"do": "pass", "at": [20.2, 23.6]}, foot, {"do": "listen", "at": yard, "by": door_at, "to": [21.9, 28], "seconds": 5}]
    legs += [foot] + [{"do": "pass", "at": p} for p in flat(land.way(yard, [24.4, 8.6]))]
    legs += [{"do": "talk", "at": [24.4, 7.4], "seconds": 3}]
    # (Then the heap in the corner of the yard next door, dung and straw under mats, briskly by the lane and the breach: twice a mat torn off, and the spear put in. Whoever left the house behind them
    # is in the south lane by then, a wall and a dozen metres away, and hears what they would have done with him.)
    heap = {"at": [36.9, 30.2], "size": [2.4, 2.0], "y": [-0.6, 1.0]}
    one, other = land.at(land.near([36.5, 28.5], 0.0, land.MAN, 0.6)), land.at(land.near([37.9, 28.6], 0.0, land.MAN, 0.6))
    way = land.way([24.4, 7.4], one, near=0.8, round=40)
    if way is None: raise SystemExit("no way to the heap")
    legs += [{"do": "pass", "at": p[:2], "pace": 1.0} for p in way[1:-1]]
    for do, seconds in (("lift", 4), ("spear", 5), ("lift", 6), ("spear", 5)):
        legs.append(dict({"do": do, "at": one, "by": other, "seconds": seconds, "to": heap["at"], "pace": 1.0}, **({"box": heap} if do == "lift" else {"y": 0.2})))
    return legs


def turned(names):
    """Three courses of one round: as it is, from its middle, and backwards."""
    k = len(names) // 2
    return [course(names), course(names[k:] + names[:k]), course(names[::-1])]


# ---- The men ------------------------------------------------------------------------------------------------------------------------------------------
men, searches = [], []


def man(id, area, preset, at, facing=0.0, y=0.0, **more):
    men.append(dict({"id": id, "area": area, "preset": preset, "post": [at[0], y, at[1]], "facing": round(facing, 4)}, **more))


def stands(at, apart=2.6):
    """Where a man can stand near a point as the night begins, a spear's length clear of the next man on either side: nobody's shaft through another."""
    rings = sorted((math.hypot(x, z), x, z) for x in [k * 0.6 for k in range(-10, 11)] for z in [k * 0.6 for k in range(-10, 11)])
    for _, x, z in rings:
        spot = land.near([at[0] + x, at[1] + z], 0.0, land.MAN, 0.4)
        if spot is None: continue
        p = land.at(spot)
        if all(math.dist(p, [m["post"][0], m["post"][2]]) >= apart for m in men) and land.near(at, 0.0, land.MAN, 0.8) and land.straight(spot, land.near(at, 0.0, land.MAN, 0.8), land.MAN, 0.46): return p     # (no wall between: not in the lane behind it)
    raise SystemExit("no place to stand near %s" % at)


def joined(before, names):
    """A course after what comes before it, with the way from the one to the other."""
    way = land.way(before[-1]["at"], searched[names[0]]["in"][0], round=30)
    if way is None: raise SystemExit("no way from %s to %s" % (before[-1]["at"], names[0]))
    return [{"do": "pass", "at": p} for p in flat(way[1:-1])] + course(names)


def home(before, names):
    """And from its last house back to where all of it began, for the round after it."""
    way = land.way(searched[names[-1]]["out"][-1], before[0]["at"], round=30)
    if way is None: raise SystemExit("no way home from %s" % names[-1])
    return [{"do": "pass", "at": p} for p in flat(way[1:-1])]


def pair(id, area, after, names, outfit=0, first=None, orders=None):
    names = [n for n in names if n in searched]
    if not names: lost.append("the pair %s has no house" % id); return
    begins = first[0][0]["at"] if first else searched[names[0]]["in"][0]
    a = stands(begins)
    man(id + "1", area, "yari", a, style="torchSword", name="Ashigaru with a torch", lantern=[6.5, 1], outfit=["ashigaru", outfit])
    b = stands(begins)
    man(id + "2", area, "yari", b, name="Ashigaru", outfit=["ashigaru", 2 - outfit])
    searches.append({"id": id, "men": [id + "1", id + "2"], "after": after, "listens": [5, 16, 0.4], "courses": [f + joined(f, o) + home(f, o) for f, o in zip(first, orders)] if first else turned(names)})


def round_of(id, area, preset, points, facing=0.0, **more):
    way = []
    for a, b in zip(points, points[1:] + points[:1]):
        w = land.way(a, b)
        if w is None: raise SystemExit("the round %s: no way from %s to %s" % (id, a, b))
        way += flat(w[:-1])
    man(id, area, preset, way[0], facing, patrol=way, **more)


# (their breath in the mask, heard at 4 m and not at 10)
MASK = dict(set="breath-mask", level=50, every=[0.9, 2.2], strokes=1, beat=2.6, always=True)
# The black samurai: the broad street before the family's gate and the neighbours'; the lanes round L1 and L2; the back alley; the one before the family's gate.
round_of("black1", "burnt", "demonOdachi", [[46, 7], [21, 7]], work=MASK)   # (whoever stands in the breach of the family's yard and looks up the lane sees him cross its end, 20 m off, black before the sky)
# The second goes through a house: the lanes z 99 and x 33, then the yard of the jar terrace, up into its east room under the door's lintel (1.85; he is 1.97 and horned: the horns first, then the plates,
# then he, bent), stands in the dark and hears, under the next lintel into the hall, stands on its boards, whoever lies under them close beneath him, and off by its open front. No light. It is his
# round, all night, whoever is there or not. Outside he stands more than a minute and watches the house he has left: whether somebody stirs in it now. (Out from under him: the way south beneath the hall to the terrace; the kitchen's low hatch, 1.25, is not for him.)
def through_a_house():
    legs = [([33, 99], 0, "pass", 0, None), ([33, 66], 0, "pass", 0, None), ([21.6, 66.65], 0, "pass", 0, None),
            ([24.45, 76.3], 0.85, "listen", 8, [22.0, 77.6]), ([22.0, 76.3], 0.85, "listen", 11, [18.5, 76.4]), ([18.6, 71.4], 0, "look", 45, [22.5, 76.0]), ([21.6, 66.65], 0, "pass", 0, None)]
    row, (at, y) = [], (legs[-1][0], 0)
    for to, high, do, seconds, facing in legs:
        way = land.way(at, to, ya=y, yb=high, near=0.6, round=30)
        if way is None: raise SystemExit("black2: no way from %s to %s" % (at, to))
        inside = dict(house="l1a") if "l1a" in searched and 68 < to[1] < 80 and to[0] < 30 else {}
        row += [dict({"do": "pass", "at": q[:2]}, **inside) for q in way[1:-1]]
        row.append(dict({"do": do, "at": way[-1][:2]}, **(dict(seconds=seconds, to=facing) if do != "pass" else {}), **inside))
        at, y = way[-1][:2], way[-1][2]
    return row


walk = through_a_house()
man("black2", "market", "demonOdachi", walk[0]["at"], work=MASK)
searches.append({"id": "black2", "men": ["black2"], "after": 0, "courses": [walk], "wakes": {"hide1": 0, "hide2": 0}})
round_of("black3", "river", "demonOdachi", [[33, 122.3], [33, 100], [13, 100], [13, 122.3]], work=MASK)

# The searchers: two pairs to a stretch.
# (The first comes back to the family's house after the scream; then it takes the neighbours'; and theirs only after the first five minutes: who lies still till then lives.)
pair("a", "burnt", 0, ["n2h", "n2r", "n1"], first=[visit(16, False), visit(14, False), visit(9, True)], orders=[["n2r", "n2h", "n1"], ["n2h", "n2r", "n1"], ["n2h", "n2r", "n1"]])
pair("b", "burnt", 40, ["n3a", "n3b"], 2)
pair("c", "market", 0, ["m1a", "m1b", "m2h", "m2r"], 2)
pair("d", "market", 20, ["l2a", "m3h", "l3a"])
# (And while they are in the yard across from the hatch they talk as they go about it: silence there means that they have gone.)
yard = searched["l2a"]["stops"]
for near in ([41.25, 76.1], [45.75, 78.05], [48.0, 72.95]):
    for k, stop in enumerate(yard):
        if stop["do"] == "pass" and math.dist(stop["at"], near) < 0.8: yard[k] = {"do": "talk", "at": stop["at"], "seconds": 2.5}; break
    else: lost.append("no place to talk near %s" % near)
for k in range(len(yard) - 1, -1, -1):
    if yard[k]["do"] == "look" and yard[k]["at"][0] > 42: yard.insert(k, {"do": "talk", "at": yard[k]["at"], "seconds": 2.5})
# (They call to each other as they turn into the long lane and as they leave it, ten seconds and more before their light is at the hatch and after it is gone: a rhythm who waits there can learn.)
for c in searches[-1]["courses"]:
    at = [None if isinstance(s, str) else s["at"] if isinstance(s, dict) else s for s in c]
    for k in range(len(c) - 1, 0, -1):
        a, b = at[k - 1], at[k]
        if a and b and (a[0] - 55) * (b[0] - 55) < 0 and 50 < a[1] + b[1] - 62 < 80:
            s = (55 - a[0]) / (b[0] - a[0])
            c.insert(k, dict({"do": "talk", "at": [55, round(a[1] + (b[1] - a[1]) * s, 2)], "seconds": 4}, **({"once": True} if isinstance(c[k], dict) and c[k].get("once") else {})))
# (the east of the market, one yard after the other; not the house of the jar terrace: that is the black samurai's)
pair("e", "river", 0, ["l1b", "l2b", "l3b"])
pair("f", "river", 30, ["r1", "r2", "r3"], 2)
# (The lane before the river, z 99, the same way: both pairs call as they turn into it, and talk in the two yards on either side of the gate one comes out by.)
for name in ("l1b", "r1"):
    yard, last = searched[name]["stops"], -9
    for k, stop in enumerate(yard):
        if stop["do"] == "pass" and k - last > 2 and 0 < k: yard[k], last = {"do": "talk", "at": stop["at"], "seconds": 2.5}, k

# He who comes late: from the blind end of the lane beside the family's yard he hears the scream, and runs to it the short way, through the breach and across the family's yard: his torch goes past their door and their lattice as
# the black lifts. In the street there is nobody any more. He looks about, and goes back the way he came, briskly and without a stop: in at the gate, along the front of their house, so that the
# lattice's shadow wanders once over the room, out by the breach and up the lane. All of it one round, begun as the scream begins; afterwards he goes away east to the street's post and stays there.
def late():
    row, at = [], [33, 31.6]
    for to, do, seconds, facing, run in [([30, 27.65], "pass", 0, None, True), ([27.4, 24.3], "pass", 0, None, True), ([24.45, 12.0], "pass", 0, None, True), ([27.6, 5.6], "look", 4, [40, 4], True),
                                         ([24.45, 12.0], "pass", 0, None, 1.0), ([20.4, 22.9], "pass", 0, None, 1.0), ([27.2, 23.3], "pass", 0, None, 1.0), ([33, 27.6], "pass", 0, None, 1.0), ([33, 7.4], "pass", 0, None, False), ([79.4, 5.6], "look", 6, [60, 5], False)]:
        way = land.way(at, to, near=0.6, round=40)
        if way is None: raise SystemExit("late: no way from %s to %s" % (at, to))
        fast = dict(run=True) if run is True else dict(pace=run) if run else {}
        row += [dict({"do": "pass", "at": q[:2]}, **fast) for q in way[1:-1]]
        row.append(dict({"do": do, "at": way[-1][:2]}, **(dict(seconds=seconds, to=facing) if do != "pass" else {}), **fast))
        at = way[-1][:2]
    return row


man("late", "burnt", "yari", [33, 31.6], PI / 2, style="torchSword", name="Ashigaru with a torch", lantern=[6.5, 1], outfit=["ashigaru", 2])
searches.append({"id": "late", "men": ["late"], "after": 4.4, "again": False, "courses": [late()]})

# The posts: a fire on the market street that shuts it, the gate, the broad street's east end, the wall over the bank, the ice.
def samurai(design): return {"outfit": ["samuraiTosei", design], "name": "Samurai"}


SAMURAI = samurai(7)
FOOT = {"outfit": ["ashigaru", 0], "name": "Ashigaru"}
for k, (x, z) in enumerate(((62.6, 74), (65.4, 74.2), (64.2, 72.6), (63.8, 75.6))): man("fire%d" % (k + 1), "market", "yari" if k else "samurai", (x, z), math.atan2(74 - z, 64 - x) if k % 2 else math.atan2(z - 74, x - 64), **(FOOT if k else SAMURAI))
for k, (x, z) in enumerate(((59.6, 44.6), (62.4, 44.6), (61, 46.2))): man("gate%d" % (k + 1), "market", "samurai" if k == 2 else "yari", (x, z), (-PI / 2, -PI / 2, PI / 2)[k], **(samurai(0) if k == 2 else FOOT))
man("street1", "burnt", "samurai", (82, 1), PI, **samurai(1))
man("street2", "burnt", "yari", (82, 3.2), PI, **FOOT)
man("wall1", "river", "yari", (3.3, 104), 0, y=4.2, patrol=[[3.3, 104], [3.3, 121]], **FOOT)
man("wall2", "river", "yari", (3.4, 134), 0, y=4.2, patrol=[[3.4, 134], [3.4, 149]], **FOOT)
# He who follows by the snow: he warms himself at the burnt-down fire at the end of the family's lane, his back to the lane; after the first five minutes and a half he goes down the lane, through the breach
# into the family's yard and back, without a light, and on by the west lane to the back alley, until he comes on prints. From then on he is wherever the player has gone over snow (StoryTracks), and leaves his own beside them.
round_of("tracker", "burnt", "yari", [[33.3, 4.4], [33, 27.6], [27.5, 24.4], [33, 27.6], [33, 42], [33, 66], [33, 99], [33, 66], [33, 42]], facing=-PI / 2, tracks=330, reads=0.5, warms=240, coughs=[35, 80], **FOOT)
# Till then his fire burns down, and he is a man with nothing to do in the cold: some nights he goes down the lane and behind the family's yard, for burnt wood from the gap in its wall or to make water out of the wind by the
# drain. He looks for nobody, carries no light, and may walk into whoever lies there. He calls a word to the others as he goes and one before he turns into the dark lane. When, where to, and whether he turns back half way is
# the night's (its seed, its deaths). The scream takes him from his fire to the street; he is back at it after a minute and a half (92 s), cold, and it has burnt down meanwhile: the seconds are counted from there.
# (The courses go by seed and deaths, and the game's own first night is seed 1 with no death, the second of the list: then he turns back half way, so that the first fright says he is there and does not kill. Once he takes
# his wood from the neighbour's fallen wall at the lane's end, by the family's breach: heard, and seen from the dark lane, and he does not come round the corner.)
WOOD, WATER, HALF, NEXT = [18.9, 32.6], [24.0, 34.6], [33, 19.5], [33.6, 28.6]
def errand(after, to, seconds, facing):
    if to is None: return []
    fire, mouth = [33.3, 4.4], [32.6, 26.0]
    row, at = [{"do": "pass", "at": fire, "seconds": after, "to": [33.3, 3.0]}, {"do": "talk", "at": fire, "seconds": 2, "to": [27, 6]}], fire
    legs = [(HALF, "pass", 5, [33, 30]), (fire, "pass", 1, [33.3, 3.0])] if to is HALF else [(mouth, "talk", 2, [36.4, 28.5]), (to, "lift" if to in (WOOD, NEXT) else "pass", seconds, facing), (fire, "pass", 1, [33.3, 3.0])]
    for spot, do, wait, look in legs:
        way = land.way(at, spot, near=0.6, round=30)
        if way is None: raise SystemExit("the errand: no way from %s to %s" % (at, spot))
        row += [{"do": "pass", "at": p} for p in flat(way[1:-1])]
        row.append(dict({"do": do, "at": way[-1][:2], "seconds": wait, "to": look}, **(dict(box={"at": facing, "size": [0.9, 1.0], "y": [0, 0.6]}) if do == "lift" else {})))
        at = way[-1][:2]
    return row


searches.append({"id": "errand", "men": ["tracker"], "after": 0, "again": False, "wakes": {"hide1": 999, "hide2": 999},
                 "courses": [errand(*e) for e in ((35, NEXT, 14, [35.3, 29.4]), (35, HALF, 0, None), (0, None, 0, None), (55, WATER, 22, [24.0, 36.2]), (80, WOOD, 14, [18.65, 31.4]), (80, HALF, 0, None), (95, WATER, 22, [24.0, 36.2]))]})
man("ice1", "bank", "samurai", (30, 190), PI, y=-1.6, **SAMURAI)
man("ice2", "bank", "yari", (33, 191), PI, y=-1.6, **FOOT)
man("ice3", "bank", "yari", (50, 190), PI, y=-1.6, patrol=[[50, 190], [22, 190]], **FOOT)

lights = [{"at": [64, 74], "reach": 11, "lit": 0.9, "y": 0.6, "show": "watchfire"}, {"at": [61, 45], "reach": 7, "lit": 0.7, "y": 0.6, "show": "watchfire"},
          {"at": [31.5, 191.5], "reach": 10, "lit": 0.8, "y": -1.0, "show": "watchfire"}]
sounds = [{"kind": "beam", "at": [41, 19.2], "y": 1.5, "reach": 26, "every": [55, 140]}, {"kind": "beam", "at": [45.5, 47.4], "y": 1.5, "reach": 26, "every": [70, 170]},
          {"kind": "shutter", "at": [85, 24.3], "y": 1.6, "reach": 34, "every": [18, 60]}, {"kind": "shutter", "at": [21.5, 75.8], "y": 1.6, "reach": 30, "every": [25, 80]},
          {"kind": "snowfall", "at": [42.2, 61], "y": 3, "reach": 18, "every": [60, 160]}, {"kind": "snowfall", "at": [23.1, 117], "y": 3, "reach": 18, "every": [50, 150]},
          {"kind": "embers", "at": [25.2, 28.4], "y": 1, "reach": 9, "every": [6, 20]}, {"kind": "dog", "at": [110, 60], "y": 0.5, "reach": 160, "every": [70, 200]}]

# (Where the fire of the night before still warms: near a bed of coals, and the family's room, whose heated floor and clay walls hold it. The degrees are estimates: a few over nothing where the
# roof is gone, a cool room's where it holds, against -9 outside.)
warm = [{"at": l["at"], "size": [5, 5], "y": [-1.5, 4], "air": 8} for l in ground["lights"] if l.get("show") == "ember"]
# (And close to a bed that still burns through: some 9 kW a square metre off ashed coals at 380 degrees, half a square metre of them, is about 1 kW a square metre on whoever sits 1.2 m off: it warms
# the side he turns to it as a hot summer's day would. 25 is that with his other side cold; an estimate. The rule by the bed's strength: only where the coals are lit 0.4 and more.)
warm += [{"at": l["at"], "size": [3, 3], "y": [-1.5, 2.5], "air": 25} for l in ground["lights"] if l.get("show") == "ember" and l.get("lit", 0) >= 0.4]
warm += [{"at": [21.85, 28.4], "size": [3.4, 3.8], "y": [0, 3], "air": 6}, {"at": [48, 48], "size": [3.2, 3.2], "y": [-1.5, 1.2], "air": 12}]

# How far a sound carries (m): from its loudness at a metre (dB) down to a still winter night's own (25 dB), 6 dB each time the way doubles. (Snow on the ground and wind would take some of it, and are
# left out.) What stands between takes its own share: walls_by_stuff, StoryEar.
# A frozen straw mat torn off and thrown down, a spear put hard through straw to the ground: some 63, a guess by the others (kneeling in armour 4 less).
# At most 15 dB in all: these houses are burnt open or have windows of paper on a lattice, and about 15 is what is left out by a room with a window ajar (the World Health Organization's figure
# for noise from outside).
# Words are 55 to 65 dB at a metre, a cough 65 to 75, a scream some 95 and more: the middle of each.
def carries(db): return round(10 ** ((db - 25) / 20))


place = {
    "version": 1, "kind": "story-place", "id": "lastnight", "source": "Tools~/story/make_lastnight_place.py", "frame": "the town's own numbers: x east, z south, streets at y 0",
    "climate": "pyongyangNight", "ground_chill": True, "start": {"at": [20.9, 0.85, 28.2], "facing": -1.45, "low": True},
    "opening": {"path": [[40, 4], [50, 4], [70, 3], [86, 2], [110, 2], [134, 2]], "speed": 4, "from": 4, "breath": 0.8, "calls": 18, "heard": carries(95), "black": [7, 6]},
    "areas": {
        "house": {"at": [22.2, 27.8], "size": [9.8, 5.0]}, "hide1": {"at": [48, 48], "size": [3.4, 3.4], "y": [-1.5, 0.7]}, "hide2": {"at": [42.7, 113.2], "size": [11.6, 11.0], "y": [-1.5, 0.9]},
        "burnt": {"at": [52, 18], "size": [90, 48.2]}, "market": {"at": [52, 71], "size": [90, 57.6]},
        "river": {"at": [50, 113], "size": [100, 27]}, "bank": {"at": [-20, 162], "size": [170, 71]}, "ice": {"at": [-44, 361], "size": [210, 327]}, "far": {"at": [-44, 582], "size": [210, 114]},
    },
    "ground": solids, "lights": lights, "warm": warm, "soft": [{"at": h["at"], "size": [1.2, 1.1], "y": [h["y"][0], round(h["y"][1] + 0.25, 2)]} for h in ground["hides"] if h["kind"] == "quilts"], "sounds": sounds, "men": men, "searched": list(searched.values()), "searches": searches,
    "spots": [{"kind": "rest", "id": "hide1", "area": "hide1", "at": [47.4, 48.6], "reach": 1.8, "y": 0}, {"kind": "rest", "id": "hide2", "area": "hide2", "at": [42.7, 113.2], "reach": 1.8, "y": 0}],
}


def area(id, **more): return dict({"id": id, "lit": 0.0}, **more)


level = {
    "version": 1, "kind": "story-level", "id": "lastnight", "title": "The Last Night",
    "settings": {"world": "history", "place": "pyongyangtown", "endings_right": ["father", "daughter"], "dead_stay_dead": False, "death_returns_to": "last_fire", "rest_moves": [], "start": "house", "start_tide": "none",
                 "players": [{"id": "father", "preset": "pyFather", "flag": "is_father", "voice": "female", "scream": 2.0}, {"id": "daughter", "preset": "pyDaughter", "flag": "is_daughter", "voice": "male", "scream": 2.0}],
                 "men_most": 40, "context": ["rest", "act", "take", "open"]},
    "tides": ["none"],
    "minds": {"stance": {"run": 14, "walk": 10, "still": 5, "crawl": 2}, "chase": True, "loses_by_sight": True, "lee": [-1, -1], "lamp_walls": True, "breath": True, "screams": True, "startle": 1.0, "talk": carries(60), "cough": carries(70), "rummage": carries(63), "walls_by_stuff": True, "walls_most": 15, "plates": 31, "weighs_kit": True, "near": 1.2, "range": 18, "cone": 120, "glare": 0.5, "earshot": 22, "lose": 3, "search": 18,
              "patrol_pace": 0.7, "home_pace": 1},
    "areas": [area("house", fire=True), area("burnt"), area("market"), area("hide1", fire=True), area("river"), area("hide2", fire=True), area("bank"), area("ice"), area("far")],
    "links": [{"a": a, "b": b} for a, b in (("house", "burnt"), ("burnt", "market"), ("market", "hide1"), ("market", "river"), ("river", "hide2"), ("river", "bank"), ("bank", "ice"), ("ice", "far"))],
    "flags": ["is_father", "is_daughter"],
    "ends": [{"id": who, "at": ["far"], "needs": {"flags": ["is_" + who]}} for who in ("father", "daughter")],
}

# ---- The player's ways, walked on the same cells: standing where he can, creeping where he must -------------------------------------------------------
WAYS = {
    "quick": [[20.9, 28.2], [30.7, 28.1], [33, 20], [33, 7], [57, 7], [57, 33], [61, 41], [55, 47], [55, 66], [55, 99], [33, 99], [31.6, 122.3], [12, 122.6]],
    "slow": [[20.9, 28.2], [18.65, 31.7], [24, 34.4], [24, 41.6], [24.2, 45], [27.3, 63.7], [21.6, 70], [27.4, 84.6], [24.4, 96.7], [24.2, 103], [19.8, 120.7], [12, 122.6]],
    # (not under L2b's floor: a hide for whoever is warm; the daughter, who comes there with cold hands, creeps out and cannot rise)
    "silent": [[20.9, 28.2], [30.7, 28.1], [35.3, 27.7], [48.85, 26.0], [48.85, 31.7], [57, 33.6], [61, 41], [39, 45], [44, 52], [46.7, 63.7], [40.6, 70], [41, 96.7], [40.4, 103], [35.3, 116.7], [31.6, 122.3], [12, 122.6]],
}
proof = {}
for name, points in WAYS.items():
    legs, y = [], 0.85
    for a, b in zip(points, points[1:]):
        w, how = land.way(a, b, land.LOW, ya=y, drop=1.4), "creep"
        if w is None: print("WAY %s: none from %s to %s, not even creeping" % (name, a, b)); y = 0.0; continue
        # (each point: where, its floor, and whether he creeps to it)
        def creeps(p, q): return how == "creep" and not land.floors(land.cell([(p[0] + q[0]) / 2, (p[1] + q[1]) / 2]), max(p[2], q[2]), land.MAN, 1.4)
        legs.append({"how": how, "points": [w[0] + [0]] + [q + [int(creeps(p, q))] for p, q in zip(w, w[1:])]})
        y = w[-1][2]
    proof[name] = legs
    print("way %-7s %4.0f m, creeping %3.0f m of it" % (name, sum(long(l["points"]) for l in legs), sum(math.dist(p[:2], q[:2]) for l in legs for p, q in zip(l["points"], l["points"][1:]) if q[3])))

# (The night from the sixth minute on is its own file's: lastnight_rest.py changes the place, the level and the ways before they are written.)
sys.path.insert(0, HERE)
import lastnight_rest
lastnight_rest.join(globals())
for s in place["searches"]:
    if s["id"] not in ("e", "f"): continue
    for c in s["courses"]:
        at = [None if isinstance(p, str) else p["at"] if isinstance(p, dict) else p for p in c]
        for k in range(len(c) - 1, 0, -1):
            a, b = at[k - 1], at[k]
            if a and b and (a[0] - 46) * (b[0] - 46) < 0 and 95 < (a[1] + b[1]) / 2 < 103:
                u = (46 - a[0]) / (b[0] - a[0])
                c.insert(k, dict({"do": "talk", "at": [46, round(a[1] + (b[1] - a[1]) * u, 2)], "seconds": 4}, **({"once": True} if isinstance(c[k], dict) and c[k].get("once") else {})))

os.makedirs(OUT, exist_ok=True)
for name, doc in (("place.json", place), ("level.json", level), ("place-ground.json", ground), ("ways.json", {"version": 1, "kind": "story-ways", "ways": proof})):
    with open(os.path.join(OUT, name), "w", encoding="utf8", newline="\n") as f: json.dump(doc, f, ensure_ascii=False, separators=(", ", ": ")); f.write("\n")
print(len(solids), "solids of the town,", len(ground["ground"]), "of the quarter;", len(men), "men,", len(searches), "pairs,", len(searched), "houses searched,", sum(len([s for s in h["stops"] if s["do"] != "pass"]) for h in searched.values()), "stops")
for l in lost: print("not reached:", l)
