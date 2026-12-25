# The Last Night's ground: the burnt south quarter of Pyongyang as a story part file (kind "story-place"), written for both the simulation
# (list "ground": slab, wall, ramp, ceiling, all square to the town's grid) and the drawing (the same solids by their ids, and "dress").
#
#   python make_lastnight_ground.py OUTDIR      -> OUTDIR/place-ground.json
#
# Space: the town's own numbers unturned, x east, z SOUTH, the streets at y 0 (lane C's place.json is in the same).
# What stands here replaces the town's own solids inside the yards (list "replaces": a town solid whose middle lies in one of its boxes is
# left out by whoever lays the town under the story), so the yards' walls, with their breaches, are written here too.
#
# A house is rooms in a row behind a veranda (maru) on its front: kitchen (earth floor at the ground), room (heated floor: solid, 0.8 up),
# hall (boards on posts, 0.8 up: a man on his belly goes under it), store (earth floor). One number each for what the play depends on.
import json, math, sys, os, hashlib

FLOOR = 0.8        # a room's floor over the ground
UNDER = 0.7        # the underside of boards on posts (maru, hall): the crawl height, lane C's measure pending
WALL = 0.2         # a house wall's thickness (wattle and clay between posts)
ROOM = 2.2         # clear height of a room
TOP = FLOOR + ROOM # wall plate
DOOR = (0.9, 1.85) # width, height over its floor
LOW = (0.8, 1.1)   # a kitchen hatch, a hole burnt through: stooped or on hands and knees
MARU = 1.2         # the veranda's depth
STEP = 0.4         # the most one step rises (the simulation walks up 0.45)
YARD = 2.1         # a yard wall's height
EAVE, RIDGE = TOP, TOP + 1.5

ground, dress, houses, hides, lights, smoke, covered, noise, replaces = [], [], [], [], [], [], [], [], []

def r(v): return round(v, 3)
def box(kind, id, x0, x1, z0, z1, bottom, top, style=None, **more):
    if x1 - x0 < 0.02 or z1 - z0 < 0.02 or top - bottom < 0.005: return
    s = {"kind": kind, "id": id, "at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0), r(z1 - z0)], "yaw": 0, "bottom": r(bottom), "top": r(top)}
    if style: s["style"] = style
    s.update(more); ground.append(s)
def slab(id, x0, x1, z0, z1, bottom, top, style=None): box("slab", id, x0, x1, z0, z1, bottom, top, style)
def wall(id, x0, x1, z0, z1, bottom, top, style=None): box("wall", id, x0, x1, z0, z1, bottom, top, style)
def ceiling(id, x0, x1, z0, z1, bottom, top): box("ceiling", id, x0, x1, z0, z1, bottom, top)
def ramp(id, x0, x1, z0, z1, low, high, bottom, style=None, south=False):
    # the slope runs along x from x0 (low) to x1 (high); `south`: along z, by a quarter turn (the one turn the drawing takes)
    s = {"kind": "ramp", "id": id, "at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0), r(z1 - z0)] if not south else [r(z1 - z0), r(x1 - x0)],
         "yaw": 0 if not south else r(-math.pi / 2), "from": r(low), "to": r(high), "bottom": r(bottom)}
    if style: s["style"] = style
    ground.append(s)
def piece(kind, id, **more): dress.append({"kind": kind, "id": id, **more})
def light(id, x, z, y, reach, lit, show="ember"): lights.append({"id": id, "at": [r(x), r(z)], "y": r(y), "reach": reach, "lit": lit, "show": show})
def hash01(*k): return int(hashlib.md5("|".join(str(v) for v in k).encode()).hexdigest()[:8], 16) / float(1 << 32)

def run(id, axis, a0, a1, c0, c1, bottom, top, gaps=(), style=None):
    """A wall along `axis` ('x' or 'z') from a0 to a1, c0..c1 across, with gaps (g0, g1, sill, lintel): heights absolute; lintel None: open to the sky."""
    def put(n, p0, p1, b, t):
        if axis == "x": wall(f"{id}-{n}", p0, p1, c0, c1, b, t, style)
        else: wall(f"{id}-{n}", c0, c1, p0, p1, b, t, style)
    at, n = a0, 0
    for (g0, g1, sill, lintel) in sorted(gaps):
        put(n, at, g0, bottom, top); n += 1
        if sill is not None and sill > bottom + 0.01: put(f"{n}s", g0, g1, bottom, sill)
        if lintel is not None and lintel < top - 0.01: put(f"{n}l", g0, g1, lintel, top)
        n += 1; at = g1
    put(n, at, a1, bottom, top)

class House:
    """
    rooms: [(kind, width, opts)], along the house from its first end. opts: f (front), b (back), p (partition to the next room), e (the
    end wall, first or last room only): 'door', 'low', 'hole', 'gone', 'paper' (a closed paper door: a wall light comes through), None (whole).
    burnt: the roof over it is down and its walls are stubs. under: 'through' (hall: the crawl goes out at the back). hide: what a man can
    get into or behind there. state of the house: whole, half, ruin (from its rooms).
    """
    def __init__(self, id, yard, front, x0, z0, rooms, depth=3.6, raised=FLOOR, name=None):
        self.id, self.yard, self.front, self.x0, self.z0, self.rooms, self.depth, self.raised = id, yard, front, x0, z0, rooms, depth, raised
        self.L = sum(w for _, w, _ in rooms); self.D = MARU + depth
        self.openings, self.name = [], name or id
        self.build()

    # local (u along, v from the veranda's edge to the back, y) to the town's
    def X(self, u0, u1, v0, v1):
        f = self.front
        if f == "n": return (self.x0 + u0, self.x0 + u1, self.z0 + v0, self.z0 + v1)
        if f == "s": return (self.x0 + u0, self.x0 + u1, self.z0 + self.D - v1, self.z0 + self.D - v0)
        if f == "w": return (self.x0 + v0, self.x0 + v1, self.z0 + u0, self.z0 + u1)
        return (self.x0 + self.D - v1, self.x0 + self.D - v0, self.z0 + u0, self.z0 + u1)
    def P(self, u, v): b = self.X(u, u, v, v); return [r(b[0]), r(b[2])]
    def extent(self): return self.X(0, self.L, 0, self.D)
    def s(self, part, u0, u1, v0, v1, bottom, top, style=None): slab(f"{self.id}-{part}", *self.X(u0, u1, v0, v1), bottom, top, style)
    def w(self, part, u0, u1, v0, v1, bottom, top, style=None): wall(f"{self.id}-{part}", *self.X(u0, u1, v0, v1), bottom, top, style)
    def c(self, part, u0, u1, v0, v1, bottom, top): ceiling(f"{self.id}-{part}", *self.X(u0, u1, v0, v1), bottom, top)

    def stub(self, part, k): return 0.45 + 1.5 * hash01(self.id, part, k) ** 1.5   # how much of a burnt wall still stands over its floor

    def line(self, part, along_u, a0, a1, c0, c1, base, floor, what, burnt, off=0.0, top=TOP):
        """One wall of a room, with its one opening `what` in the middle (moved by `off`). a: along the wall, c: across it."""
        def put(n, p0, p1, b, t, style=None):
            if p1 - p0 < 0.02: return
            if along_u: self.w(f"{part}-{n}", p0, p1, c0, c1, b, t, style)
            else: self.w(f"{part}-{n}", c0, c1, p0, p1, b, t, style)
        mid = (a0 + a1) / 2 + off
        if burnt:
            # stubs: the wall in lengths of about 0.9 m, each as much as the fire left; a 'gone' wall leaves its two ends only
            n = max(1, round((a1 - a0) / 0.9))
            for k in range(n):
                p0, p1 = a0 + (a1 - a0) * k / n, a0 + (a1 - a0) * (k + 1) / n
                open_ = what in ("door", "low", "hole", "gap") and p0 < mid + 0.45 and p1 > mid - 0.45
                if what == "gone" and 0 < k < n - 1 or open_: continue
                put(f"b{k}", p0, p1, base, floor + self.stub(part, k), "burnt")
            if what in ("door", "low", "hole", "gap", "gone"): self.opening(part, along_u, mid, (c0 + c1) / 2, 0.9 if what != "gone" else a1 - a0 - 1.8, None, "gap", floor)
            return
        if what is None or what == "paper":
            put("0", a0, a1, base, top, "paper" if what == "paper" else None); return
        if what == "gone":
            put("0", a0, a0 + 0.3, base, top); put("1", a1 - 0.3, a1, base, top)
            self.opening(part, along_u, mid, (c0 + c1) / 2, a1 - a0 - 0.6, None, "gap", floor); return
        wide, high = DOOR if what == "door" else LOW
        sill = floor if what != "hole" else floor + 0.0
        g0, g1 = mid - wide / 2, mid + wide / 2
        put("0", a0, g0, base, top); put("1", g1, a1, base, top)
        if sill > base + 0.01: put("s", g0, g1, base, sill)
        put("l", g0, g1, sill + high, top, "burnt" if what == "hole" else None)
        self.opening(part, along_u, mid, (c0 + c1) / 2, wide, high, {"door": "door", "low": "low", "hole": "low"}[what], sill)

    def opening(self, part, along_u, a, c, wide, high, kind, floor):
        at = self.P(a, c) if along_u else self.P(c, a)
        self.openings.append({"id": f"{self.id}-{part}", "at": at, "y": r(floor), "width": r(wide), "high": high, "kind": kind})

    def build(self):
        id, D, u = self.id, self.D, 0.0
        spans, burnt_any, whole_any = [], False, False
        for k, (kind, width, o) in enumerate(self.rooms): spans.append((u, u + width)); u += width
        first_raised = next((k for k, (kind, _, _) in enumerate(self.rooms) if kind in ("room", "hall")), None)
        for k, (kind, width, o) in enumerate(self.rooms):
            u0, u1 = spans[k]; burnt = bool(o.get("burnt")); burnt_any |= burnt; whole_any |= not burnt
            raised = kind in ("room", "hall")
            floor = self.raised if raised else 0.0
            base = 0.0 if kind != "hall" else (floor if o.get("under") else 0.0)
            name = o.get("name", f"{kind}{k}")
            a0, a1 = u0 + (WALL if k == 0 else WALL / 2), u1 - (WALL if k == len(self.rooms) - 1 else WALL / 2)
            # the floor
            if kind == "room": self.s(f"{name}-floor", u0, u1, MARU, D, 0, floor, "ash" if burnt else "ondol")
            elif kind == "hall":
                self.s(f"{name}-boards", u0, u1, MARU, D, UNDER, floor, "boards"); self.c(f"{name}-under", u0, u1, MARU, D, UNDER, floor)
                hides.append({"id": f"{id}-{name}-under", "house": id, "kind": "maru", "at": self.mid(u0, u1, MARU, D), "size": self.size(u1 - u0, D - MARU), "y": [0, UNDER], "from": self.P((u0 + u1) / 2, -0.6)})
            elif burnt: self.s(f"{name}-ash", u0, u1, MARU, D, -0.2, 0.02, "ash")
            # the veranda before a raised room, its stepping stone before the door
            if raised:
                self.s(f"{name}-maru", u0, u1, 0, MARU, UNDER, floor, "boards" if not burnt else "burnt"); self.c(f"{name}-maru-under", u0, u1, 0, MARU, UNDER, floor)
                steps = max(1, math.ceil(floor / STEP - 1e-6) - 1)   # stepping stones up to it, none over STEP
                for n in range(steps): self.s(f"{name}-stone{n}", (u0 + u1) / 2 - 0.5, (u0 + u1) / 2 + 0.5, -0.5 * (steps - n), -0.5 * (steps - n - 1), -0.3, floor * (n + 1) / (steps + 1), "stone")
            # front, back
            f, b = o.get("f", "door" if kind != "hall" else "open"), o.get("b")
            if f != "open": self.line(f"{name}-front", True, a0 - WALL / 2 if k else u0, a1 + WALL / 2 if k < len(self.rooms) - 1 else u1, MARU, MARU + WALL, base, floor, f, burnt, o.get("foff", 0))
            else: self.openings.append({"id": f"{id}-{name}-front", "at": self.P((u0 + u1) / 2, MARU), "y": r(floor), "width": r(u1 - u0), "high": None, "kind": "open"})
            self.line(f"{name}-back", True, u0, u1, D - WALL, D, base, floor, b, burnt, o.get("boff", 0))
            if kind == "hall" and o.get("under"): self.openings.append({"id": f"{id}-{name}-crawl", "at": self.P((u0 + u1) / 2, D), "y": 0, "width": r(u1 - u0), "high": UNDER, "kind": "crawl"})
            if b in ("door", "low", "hole") and raised and not burnt: self.s(f"{name}-backstone", (u0 + u1) / 2 + o.get("boff", 0) - 0.5, (u0 + u1) / 2 + o.get("boff", 0) + 0.5, D, D + 0.5, -0.3, floor / 2, "stone")
            # the ends, and the partition to the next room (its floor the higher of the two; a step where they differ)
            if k == 0: self.line(f"{name}-end", False, MARU + WALL, D - WALL, u0, u0 + WALL, 0.0 if not raised else base, floor, o.get("e"), burnt)
            if k == len(self.rooms) - 1: self.line(f"{name}-end", False, MARU + WALL, D - WALL, u1 - WALL, u1, 0.0 if not raised else base, floor, o.get("e"), burnt)
            else:
                nkind, _, no = self.rooms[k + 1]; nraised = nkind in ("room", "hall")
                pf = max(floor, self.raised if nraised else 0.0)
                pbase = min(base, (self.raised if no.get("under") else 0.0) if nkind == "hall" else 0.0) if (kind == "hall" and nkind == "hall") else 0.0
                self.line(f"{name}-part", False, MARU + WALL, D - WALL, u1 - WALL / 2, u1 + WALL / 2, pbase, pf, o.get("p"), burnt and bool(no.get("burnt")), o.get("poff", 0))
                if o.get("p") in ("door", "low", "hole") and raised != nraised:
                    mid = (MARU + D) / 2 + o.get("poff", 0); lowside = (u1 + WALL / 2, u1 + 0.6) if raised else (u1 - 0.6, u1 - WALL / 2)
                    self.s(f"{name}-partstone", lowside[0], lowside[1], mid - 0.5, mid + 0.5, -0.3, pf / 2, "stone")
            # the loft over a whole room (what a man's head and a sentry's eye meet), and what the snow does not reach
            if not burnt:
                self.s(f"{name}-loft", u0, u1, 0 if raised else MARU, D, TOP, TOP + 0.15, "loft")
                x0, x1, z0, z1 = self.X(u0, u1, 0 if raised else MARU, D); covered.append({"at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0), r(z1 - z0)], "y": [0, TOP]})
            if kind == "hall" and not burnt: x0, x1, z0, z1 = self.X(u0, u1, MARU, D); noise.append({"name": "floorboards", "at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0), r(z1 - z0)], "y": [floor - 0.1, TOP], "loud": 1.5})
            # what a man gets into or behind, as the room's opts say: (kind, u0, u1, v0, v1, high) in the room's own metres from its first front corner
            for h in o.get("hides", []):
                hk, hu0, hu1, hv0, hv1, hh = h
                x0, x1, z0, z1 = self.X(u0 + hu0, u0 + hu1, MARU + hv0, MARU + hv1)
                hides.append({"id": f"{id}-{name}-{hk}", "house": id, "kind": hk, "at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0), r(z1 - z0)], "y": [r(floor), r(floor + hh)], "from": self.P((u0 + u1) / 2, MARU + (D - MARU) / 2)})
                piece(hk, f"{id}-{name}-{hk}", at=[r((x0 + x1) / 2), r((z0 + z1) / 2)], size=[r(x1 - x0), r(z1 - z0)], y=[r(floor), r(floor + hh)], house=id)
            for t in o.get("things", []): tk, tu, tv = t[:3]; piece(tk, f"{id}-{name}-{tk}", at=self.P(u0 + tu, MARU + tv), y=r(floor), house=id, **(t[3] if len(t) > 3 else {}))
        x0, x1, z0, z1 = self.extent()
        state = "ruin" if not whole_any else "half" if burnt_any else "whole"
        self.state = state
        # the roof, for the drawing: one ridge along the house, each room's share whole, slid (down over the veranda) or fallen (into the room)
        piece("roof", f"{id}-roof", at=[r((x0 + x1) / 2), r((z0 + z1) / 2)], size=[r(x1 - x0), r(z1 - z0)], axis="x" if self.front in "ns" else "z", front=self.front, eave=EAVE, ridge=RIDGE, house=id,
              spans=[{"from": r(a), "to": r(b), "state": o.get("roof", "fallen" if o.get("burnt") else "whole"), "kind": kind} for (a, b), (kind, _, o) in zip(spans, self.rooms)])
        houses.append({"id": id, "name": self.name, "yard": self.yard, "state": state, "front": self.front, "at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0), r(z1 - z0)], "floor": self.raised, "openings": self.openings})
    def mid(self, u0, u1, v0, v1): x0, x1, z0, z1 = self.X(u0, u1, v0, v1); return [r((x0 + x1) / 2), r((z0 + z1) / 2)]
    def size(self, du, dv): return [r(du), r(dv)] if self.front in "ns" else [r(dv), r(du)]
    def room(self, k):
        u0 = sum(w for _, w, _ in self.rooms[:k]); return self.X(u0, u0 + self.rooms[k][1], MARU, self.D)

def embers(id, x, z, y, size, reach=5.5, lit=0.5, reek=1.0):
    """A bed of coals: the drawing's glow, the watch's light, and the smoke that stands over it."""
    piece("embers", id, at=[r(x), r(z)], y=r(y), size=size, reek=reek)
    light(id, x, z, y + 0.4, reach, lit)

# ---- the yards: their walls with gates, breaches (open, rubble to step over), crawls (a low hole) ----------------------------------

YARDS = {  # name: (x0, x1, z0, z1) the walls' middle lines, thickness 0.5
    "N1": (15.3, 30.7, 10.3, 31.7), "N2": (35.3, 50.9, 10.3, 31.7), "N3": (71.1, 87.7, 10.3, 31.7),
    "M1": (15.3, 30.7, 43.3, 63.7), "M2": (35.3, 50.9, 43.3, 63.7), "M3": (71.1, 87.7, 43.3, 63.7),
    "L1a": (15.3, 30.7, 68.3, 82.2), "L1b": (15.3, 30.7, 82.8, 96.7), "L2a": (35.3, 50.9, 68.3, 82.2), "L2b": (35.3, 50.9, 82.8, 96.7),
    "L3a": (71.1, 87.7, 68.3, 82.2), "L3b": (71.1, 87.7, 82.8, 96.7),
    "R1": (15.3, 30.7, 101.3, 120.7), "R3": (71.1, 87.7, 101.3, 120.7),
}
WAYS = []   # every opening in a yard wall, for the plan and for lane C
def yard(name, n=(), s=(), w=(), e=()):
    """Gaps a side: (from, to, kind) along the wall; kind 'gate' (the town's own), 'breach', 'crawl', 'low' (the wall down to 0.8 there)."""
    x0, x1, z0, z1 = YARDS[name]; h = 0.25
    replaces.append({"at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0 + 0.6), r(z1 - z0 + 0.6)], "what": f"yard {name}: its walls and all inside them"})
    for side, gaps, axis, a0, a1, c in (("n", n, "x", x0 - h, x1 + h, z0), ("s", s, "x", x0 - h, x1 + h, z1), ("w", w, "z", z0 + h, z1 - h, x0), ("e", e, "z", z0 + h, z1 - h, x1)):
        cut = []
        for k, (g0, g1, kind) in enumerate(gaps):
            sill, lintel = {"gate": (None, None), "breach": (None, None), "crawl": (None, 0.8), "low": (0.8, None)}[kind]
            cut.append((g0, g1, sill, lintel))
            at = [r((g0 + g1) / 2), r(c)] if axis == "x" else [r(c), r((g0 + g1) / 2)]
            WAYS.append({"id": f"{name.lower()}-{side}-{kind}{k}", "yard": name, "at": at, "width": r(g1 - g0), "kind": kind})
            bx = (g0, g1, c - 0.6, c + 0.6) if axis == "x" else (c - 0.6, c + 0.6, g0, g1)
            if kind == "breach":
                slab(f"{name.lower()}-{side}-rubble{k}", *bx, -0.3, 0.3, "rubble"); noise.append({"name": "rubble", "at": [r((bx[0] + bx[1]) / 2), r((bx[2] + bx[3]) / 2)], "size": [r(bx[1] - bx[0]), r(bx[3] - bx[2])], "loud": 1.4})
            if kind == "crawl": ceiling(f"{name.lower()}-{side}-crawl{k}", *((g0, g1, c - h, c + h) if axis == "x" else (c - h, c + h, g0, g1)), 0.8, YARD)
        run(f"{name.lower()}-wall-{side}", axis, a0, a1, c - h, c + h, -1, YARD, cut, "yardwall")

# ---- stretch 1: the burnt quarter ----------------------------------------------------------------------------------------------------

# N1, the family's own: kitchen, the room one wakes in, the east room with the roof in it. Its back to the yard's south wall, 1.2 m between.
yard("N1", n=[(23.49, 25.19, "gate")], s=[(18.2, 19.1, "breach")], e=[(27.3, 28.9, "breach")])
N1 = House("n1", "N1", "n", 17.4, 25.4, name="the family's house", rooms=[
    ("kitchen", 2.8, {"f": "door", "b": "hole", "p": "low", "things": [("hearth", 0.8, 2.6), ("brokenbar", 1.4, 0.1)]}),
    ("room", 3.3, {"name": "room", "f": "door", "p": "gone", "roof": "slid", "hides": [("quilts", 0.3, 1.9, 2.2, 3.3, 0.5)], "things": [("chest", 2.7, 3.0), ("bedding", 1.6, 1.4), ("table", 2.4, 0.9, {"laid": True})]}),
    ("room", 3.5, {"name": "east", "burnt": True, "f": "gone", "e": "gap", "b": None, "things": [("loom", 1.2, 2.6, {"burnt": True})]}),
])
# (the east room's wall to the yard is a gap one sees the lane through: line()'s burnt 'gap'.) The roof's north slope over the room one
# wakes in has slid down over the veranda and stands on its eave in the yard: under it the veranda is a tunnel 0.75 high, shut at its east
# end by the ridge beam and the coals under it, open at the west by the kitchen door. The ridge beam lies across the room's door.
_x0, _x1, _z0, _z1 = N1.X(2.8, 6.1, 0, MARU)
ceiling("n1-slid-roof", _x0, _x1, _z0 - 0.5, _z1, FLOOR + 0.75, FLOOR + 0.95)
wall("n1-slid-eave", _x0 + 0.9, _x1 + 3.5, _z0 - 0.75, _z0 - 0.5, 0, 1.2, "burnt")     # the slid slope's foot in the yard: no way out north from under it
wall("n1-beam-east", _x1 - 0.1, _x1 + 0.2, _z0 - 0.5, _z1, 0, FLOOR + 0.6, "burnt")
_p = N1.X(6.1 - 0.25, 6.1 + 0.25, MARU + WALL + 0.3, N1.D - WALL - 0.3)
ceiling("n1-beam-partition", *_p, FLOOR + 0.75, FLOOR + 1.1)                             # the ridge beam lies across the way into the east room: under it on the belly    # the east end shut: the fallen ridge beam and what lies on it
piece("slidroof", "n1-slid", at=[r((_x0 + _x1) / 2 + 1.7), r(_z0 + 0.1)], size=[r(_x1 - _x0 + 3.4), 2.4], y=[0, EAVE], house="n1")
piece("beam", "n1-ridge-beam", points=[[_x0 + 1.2, FLOOR + 0.8, _z1 + 0.4], [_x1 + 2.6, 0.5, _z0 - 0.3]], thick=0.24, glow=0.5, house="n1")
embers("n1-east-bed", *N1.mid(6.1, 9.6, MARU, N1.D), FLOOR + 0.25, [2.4, 2.0], reach=5.0, lit=0.5)
embers("n1-maru-bed", _x1 + 0.8, _z0 + 0.5, FLOOR + 0.1, [1.2, 0.8], reach=3.0, lit=0.35, reek=0.5)
piece("snowfall", "n1-east-snow", at=N1.mid(6.1, 9.6, MARU, N1.D), size=[3.5, 3.6], y=[FLOOR, RIDGE], house="n1")   # snow through the open roof onto warm ash: it melts, steams
piece("jars", "n1-jars", at=[28.6, 22.5], size=[2.4, 1.8], y=0, count=7, broken=3)
piece("well", "n1-well", at=[19.2, 14.5], y=0)
piece("shoes", "n1-shoes", at=N1.P(4.4, -0.3), y=0.4, house="n1", pairs=2)   # on the stepping stone, where they were left

# N2: the ruin whose coals light the lane and the yard, and the whole house in its south-east corner, dark, that is crossed on the inside:
# in at its front or under its hall, out by the store's low door through the yard's south wall, 8 m from Hamgumun's north mouth.
yard("N2", n=[(47.09, 48.79, "gate")], w=[(26.9, 28.6, "breach")], s=[(48.45, 49.25, "crawl")])
N2R = House("n2r", "N2", "s", 36.6, 17.4, name="the burnt house", rooms=[
    ("kitchen", 2.6, {"burnt": True, "f": "gone", "b": "gone"}),
    ("room", 3.2, {"burnt": True, "f": "gone", "p": "gone"}),
    ("room", 3.0, {"burnt": True, "f": "gone", "e": "gap"}),
])
embers("n2r-bed-a", *N2R.mid(2.6, 5.8, MARU, N2R.D), FLOOR + 0.2, [2.6, 2.4], reach=6.5, lit=0.55)
embers("n2r-bed-b", *N2R.mid(0.3, 2.4, MARU + 0.5, N2R.D - 0.4), 0.2, [1.6, 1.8], reach=5.0, lit=0.45)
embers("n2r-bed-c", *N2R.mid(6.2, 8.5, 0.2, MARU + 1.4), FLOOR + 0.15, [1.8, 1.4], reach=4.5, lit=0.4)
N2H = House("n2h", "N2", "w", 45.85, 20.6, name="the whole house by the gate", rooms=[
    ("kitchen", 2.6, {"f": "door", "p": "low", "things": [("hearth", 1.3, 2.9)]}),
    ("hall", 3.0, {"under": "through", "p": "door", "things": [("table", 1.5, 1.2, {"laid": True})]}),
    ("room", 3.0, {"f": "paper", "p": "door", "hides": [("screen", 0.25, 2.2, 2.6, 3.3, 1.5)], "things": [("bedding", 1.5, 1.6), ("childshoes", 0.5, 0.4)]}),
    ("store", 2.25, {"f": None, "e": "low", "hides": [("straw", 0.3, 1.9, 0.4, 1.7, 0.9)]}),
])
# (the store's end wall stands against the yard's south wall; its low door and the wall's crawl hole are one way: the 'crawl' above)

# The drain under the city's south wall, 0.8 wide and 0.9 high, from the lane at z 33 to the lane at z 42: the second way past the wall.
DRAIN = (23.6, 24.4)
replaces.append({"at": [22.02, 38.1], "size": [4.9, 3.9], "what": "the south wall's length x 19.56..24.48 (its walk and its parapet), written again here with the drain through it"})
slab("southwall-walk-a", 19.56, DRAIN[0], 36.2, 39.1, -2, 4.5, "citywall"); slab("southwall-walk-b", DRAIN[1], 24.48, 36.2, 39.1, -2, 4.5, "citywall")
slab("southwall-walk-over", DRAIN[0], DRAIN[1], 36.2, 39.1, 0.9, 4.5, "citywall")
wall("southwall-face-a", 19.54, DRAIN[0], 39.1, 40.0, -2, 5.6, "citywall"); wall("southwall-face-b", DRAIN[1], 24.51, 39.1, 40.0, -2, 5.6, "citywall")
wall("southwall-face-over", DRAIN[0], DRAIN[1], 39.1, 40.0, 0.9, 5.6, "citywall")
ceiling("drain-roof", DRAIN[0], DRAIN[1], 36.2, 40.0, 0.9, 1.2)
slab("drain-bed", DRAIN[0], DRAIN[1], 35.6, 40.6, -0.3, 0.02, "ice")      # a film of black water frozen at the rims: no depth
piece("culvert", "drain", at=[24.0, 38.1], size=[0.8, 3.8], y=[0, 0.9])
WAYS.append({"id": "drain", "yard": "south wall", "at": [24.0, 38.1], "width": 0.8, "kind": "crawl"})

# N3, the great house of two wings: a warren. The north wing's hall is crawled under to the strip behind it; the east wing's store has the
# grain bin under its boards (a pit cannot be dug in the simulation's ground: the bin stands in the footing, 0.7 deep, under a lid).
yard("N3", n=[(74.73, 77.63, "gate")], s=[(73.0, 73.9, "crawl")], w=[(19.0, 20.4, "breach")])
N3A = House("n3a", "N3", "s", 72.4, 11.6, name="the great house, north wing", rooms=[
    ("store", 2.4, {"f": "door", "hides": [("jars", 0.3, 2.0, 1.6, 3.3, 1.1)]}),
    ("room", 3.0, {"f": "door", "p": "door", "things": [("chest", 0.5, 3.0), ("loom", 1.8, 2.4)]}),
    ("hall", 3.6, {"under": "through", "p": "door", "things": [("table", 1.8, 1.4, {"laid": True})]}),
    ("room", 3.0, {"f": "paper", "p": "low", "hides": [("screen", 0.25, 2.4, 2.7, 3.3, 1.5)], "things": [("bedding", 1.4, 1.5)]}),
    ("kitchen", 2.6, {"f": "door", "e": "low", "things": [("hearth", 1.3, 2.9), ("brokenbar", 1.3, 0.1)]}),
])
N3B = House("n3b", "N3", "w", 82.6, 18.0, name="the great house, east wing", rooms=[
    ("room", 3.2, {"f": "door", "p": "door", "things": [("bedding", 1.6, 1.6)]}),
    ("room", 3.2, {"f": "paper", "p": "low", "hides": [("quilts", 0.3, 1.9, 2.3, 3.3, 0.5)]}),
    ("hall", 3.2, {"under": "through", "p": "door"}),
    ("store", 3.0, {"f": "door", "hides": [("pit", 0.5, 2.3, 1.4, 3.0, 0.7)], "things": [("sacks", 2.5, 0.6)]}),
])

# ---- stretch 2: the market -------------------------------------------------------------------------------------------------------------

# M1: two wings on raised floors. Under the west wing's hall to the strip along the yard's west wall, and out by the hole low in the south
# wall to the lane at z 66: the way that never touches the market street.
yard("M1", n=[(22.71, 25.61, "gate")], s=[(15.6, 16.4, "crawl"), (26.9, 27.7, "crawl")], e=[(55.0, 56.5, "breach")])
M1A = House("m1a", "M1", "e", 16.45, 45.6, name="the west wing", rooms=[
    ("kitchen", 2.6, {"f": "door", "p": "low", "things": [("hearth", 1.3, 2.9)]}),
    ("hall", 3.4, {"under": "through", "p": "door"}),
    ("room", 3.0, {"f": "paper", "hides": [("quilts", 0.3, 1.9, 2.3, 3.3, 0.5)], "things": [("chest", 2.5, 3.0)]}),
])
M1B = House("m1b", "M1", "n", 19.6, 58.65, name="the south wing", rooms=[
    ("room", 3.0, {"f": "door", "p": "door", "things": [("bedding", 1.5, 1.5)]}),
    ("hall", 3.4, {"under": None, "p": "door", "things": [("table", 1.7, 1.3, {"laid": True})]}),
    ("store", 2.6, {"f": "door", "b": "low", "hides": [("straw", 0.3, 2.2, 1.9, 3.3, 0.9)]}),
])

# M2: the burnt house with the cellar (the first hiding place) on a footing 1.2 high, the cellar in the footing under its east room: a stone
# room 1.1 high, in by the trap in the floor (three steps down) or by the vent low in the footing's east side; and the whole wing on the
# yard's south side, its store's low door through the yard's wall to the lane at z 66.
yard("M2", n=[(37.53, 40.43, "gate")], s=[(46.3, 47.1, "crawl")], w=[(47.0, 48.4, "breach")])
CELL = (46.5, 49.5, 46.5, 49.5)   # the cellar's inside
M2R = House("m2r", "M2", "n", 41.2, 45.0, raised=1.2, name="the burnt house with the cellar", rooms=[
    ("kitchen", 2.4, {"burnt": True, "f": "gone", "b": "gone"}),
    ("room", 2.6, {"burnt": True, "f": "gone", "p": "gone"}),
    ("room", 3.6, {"name": "over", "burnt": True, "f": "gone"}),
])
# (the room over the cellar: its solid floor is taken out again and laid as the cellar's walls and its lid)
ground[:] = [g for g in ground if g["id"] != "m2r-over-floor"]
_x0, _x1, _z0, _z1 = M2R.room(2)
TRAP = (CELL[1] - 1.0, CELL[1], CELL[2] + 1.0, CELL[3])   # the trap in the floor, in the cellar's south-east corner
for n, (a0, a1, b0, b1) in enumerate(((_x0, _x1, _z0, TRAP[2]), (_x0, TRAP[0], TRAP[2], _z1), (TRAP[1], _x1, TRAP[2], _z1))):
    slab(f"m2r-cellar-lid{n}", a0, a1, b0, b1, 1.1, 1.2, "ash"); ceiling(f"m2r-cellar-roof{n}", a0, a1, b0, b1, 1.1, 1.2)
wall("m2r-cellar-w", _x0, CELL[0], _z0, _z1, 0, 1.1, "footing"); wall("m2r-cellar-n", CELL[0], _x1, _z0, CELL[2], 0, 1.1, "footing")
wall("m2r-cellar-s", CELL[0], _x1, CELL[3], _z1, 0, 1.1, "footing")
run("m2r-cellar-e", "z", CELL[2], CELL[3], CELL[1], _x1, 0, 1.1, [(46.7, 47.5, None, 0.7)], "footing")       # the vent: 0.8 wide, 0.7 high
for k in range(2): slab(f"m2r-cellar-step{k}", TRAP[0], TRAP[1], CELL[3] - 0.5 * (k + 1), CELL[3] - 0.5 * k, 0, 0.8 - 0.4 * k, "stone")
hides.append({"id": "hide1", "house": "m2r", "kind": "cellar", "rest": True, "at": [r((CELL[0] + CELL[1]) / 2), r((CELL[2] + CELL[3]) / 2)], "size": [r(CELL[1] - CELL[0]), r(CELL[3] - CELL[2])], "y": [0, 1.1], "from": [r(CELL[1] - 0.5), r(CELL[3] - 0.75)]})
M2R.openings += [{"id": "m2r-trap", "at": [r(CELL[1] - 0.5), r(CELL[3] - 0.75)], "y": 1.2, "width": 1.0, "high": None, "kind": "pit"}, {"id": "m2r-vent", "at": [r(_x1), 47.1], "y": 0, "width": 0.8, "high": 0.7, "kind": "crawl"}]
embers("m2r-bed-a", *M2R.mid(2.4, 5.0, MARU, M2R.D), 1.4, [2.2, 2.4], reach=6.0, lit=0.5)       # the coals over the cellar's west wall keep the cold off it
embers("m2r-bed-b", *M2R.mid(0.2, 2.2, MARU + 0.4, M2R.D - 0.4), 0.2, [1.6, 2.0], reach=4.5, lit=0.4)
M2H = House("m2h", "M2", "n", 36.4, 58.65, name="the south wing", rooms=[
    ("kitchen", 2.6, {"f": "door", "p": "low", "things": [("hearth", 1.3, 2.9)]}),
    ("room", 3.0, {"f": "door", "p": "door", "hides": [("quilts", 0.3, 1.9, 2.3, 3.3, 0.5)]}),
    ("hall", 3.4, {"under": None, "p": "door"}),
    ("store", 2.6, {"f": "door", "b": "low", "hides": [("jars", 0.3, 2.2, 1.9, 3.3, 1.1)]}),
])

# M3: a ruin and a house across the market street (the east side: the long way round the fire).
yard("M3", n=[(73.99, 75.69, "gate")], w=[(52.0, 53.4, "breach")], s=[(82.1, 82.9, "crawl")])
M3R = House("m3r", "M3", "w", 82.6, 45.0, name="the burnt house", rooms=[("room", 3.0, {"burnt": True, "f": "gone", "p": "gone"}), ("room", 3.0, {"burnt": True, "f": "gone", "p": "gone"}), ("kitchen", 2.6, {"burnt": True, "f": "gone"})])
embers("m3r-bed", *M3R.mid(0.4, 5.6, MARU, M3R.D), FLOOR + 0.2, [3.0, 4.6], reach=6.5, lit=0.5)
M3H = House("m3h", "M3", "n", 72.4, 58.65, name="the house", rooms=[
    ("kitchen", 2.6, {"f": "door", "p": "low"}), ("room", 3.0, {"f": "paper", "p": "door", "hides": [("screen", 0.25, 2.4, 2.7, 3.3, 1.5)]}),
    ("hall", 3.2, {"under": None, "p": "door"}), ("store", 2.6, {"f": "door", "b": "low", "hides": [("straw", 0.3, 2.2, 1.9, 3.3, 0.9)]})])

# L1: two yards back to back. From the lane at z 66 into the north one by M1's way; over the jar terrace where the two back walls are down
# to 0.8 into the south one, whose house was not touched: dark, a table still laid; out by its gate onto the lane at z 99.
yard("L1a", n=[(20.8, 22.5, "gate"), (15.6, 16.4, "crawl")], s=[(26.4, 28.4, "low")])
yard("L1b", n=[(26.4, 28.4, "low")], s=[(22.94, 25.84, "gate")], w=[(92.0, 92.8, "crawl")])
slab("l1-wall-low", 26.4, 28.4, 81.95, 83.05, -1, 0.8, "rubble")              # the two walls' stump, one block
slab("l1a-jar-terrace", 25.6, 29.4, 80.2, 81.95, -0.3, 0.4, "stone"); slab("l1b-rubble", 26.2, 28.6, 83.05, 84.0, -0.3, 0.4, "rubble")
piece("jars", "l1a-jars", at=[27.5, 81.0], size=[3.6, 1.5], y=0.4, count=11, broken=2)
hides.append({"id": "l1a-jars", "house": "l1a", "kind": "jars", "at": [26.0, 81.0], "size": [0.8, 1.5], "y": [0.4, 1.5], "from": [27.4, 79.6]})
L1A = House("l1a", "L1a", "n", 17.0, 73.4, name="the house with the jar terrace", rooms=[
    ("kitchen", 2.6, {"f": "door", "p": "low", "b": "low"}), ("hall", 3.4, {"under": "through", "p": "door"}), ("room", 3.0, {"f": "door", "hides": [("quilts", 0.3, 1.9, 2.3, 3.3, 0.5)]})])
L1B = House("l1b", "L1b", "s", 16.6, 84.6, name="the untouched house", rooms=[
    ("room", 3.0, {"f": "paper", "p": "door", "things": [("bedding", 1.5, 1.6), ("childshoes", 2.4, 0.4)]}),
    ("hall", 3.4, {"under": None, "p": "door", "things": [("table", 1.7, 1.3, {"laid": True}), ("loom", 2.6, 2.6)]}),
    ("kitchen", 2.8, {"f": "door", "e": "low", "things": [("hearth", 1.4, 2.9)]})])

# L2: the roof that bears in part. The north house's west end has come down: its rafters and tiles lie as a slope from the yard to the
# eave. Up it, along the valley where the two houses' back eaves meet over the yards' wall (that much bears: the wall is under it), and
# down the south house's shed roof at its east end onto the wood pile. The rest of both roofs bears nobody: what steps on it is in the room.
yard("L2a", n=[(39.12, 42.02, "gate")], w=[(73.0, 74.4, "breach")])
yard("L2b", s=[(40.1, 41.8, "gate")], e=[(90.0, 91.4, "breach")])
L2A = House("l2a", "L2a", "n", 37.0, 77.15, name="the house with the fallen end", rooms=[
    ("kitchen", 2.8, {"burnt": True, "roof": "ramp", "f": "gone", "p": "low"}),
    ("room", 3.0, {"f": "door", "p": "door", "hides": [("screen", 0.25, 2.4, 2.7, 3.3, 1.5)]}),
    ("hall", 3.4, {"under": None, "p": "door"}), ("room", 3.0, {"f": "paper", "things": [("bedding", 1.5, 1.6)]})])
L2B = House("l2b", "L2b", "s", 37.0, 83.05, name="the house with the shed", rooms=[
    ("store", 2.6, {"f": "door", "hides": [("straw", 0.3, 2.2, 0.4, 1.8, 0.9)]}), ("room", 3.0, {"f": "door", "p": "door"}),
    ("hall", 3.4, {"under": "through", "p": "door"}), ("kitchen", 3.2, {"f": "door", "things": [("hearth", 1.6, 2.9)]})])
ramp("l2-roof-fallen", 36.2, 40.2, 79.9, 81.9, 0.0, EAVE, -0.3, "tiles")             # the fallen end: 4 m up to the eave (37 degrees)
slab("l2-roof-valley", 40.2, 49.2, 80.9, 84.1, EAVE - 0.15, EAVE, "tiles")           # the valley over the yards' wall
ramp("l2-shed-roof", 46.6, 49.2, 84.1, 87.1, 1.2, EAVE, 1.0, "tiles", south=True)    # low at its south edge: the shed at the east end, in the south yard
ground[-1]["from"], ground[-1]["to"] = EAVE, 1.2                                    # (high at the valley, low to the south)
for k in range(2): slab(f"l2b-woodpile{k}", 47.2, 48.8, 87.1 + 0.6 * k, 87.7 + 0.6 * k, -0.3, 0.8 - 0.4 * k, "wood")
noise.append({"name": "roof tiles", "at": [44.0, 82.5], "size": [16, 6], "y": [2.5, 5], "loud": 1.6})
WAYS.append({"id": "l2-roof", "yard": "L2a-L2b", "at": [44.7, 82.5], "width": 3.2, "kind": "roof"})

# L3 (east of the market street): a house and a ruin.
yard("L3a", n=[(82.91, 84.61, "gate")], w=[(75.0, 76.4, "breach")], s=[(73.0, 75.0, "low")])
yard("L3b", n=[(73.0, 75.0, "low")], s=[(72.58, 74.28, "gate")])
slab("l3-wall-low", 73.0, 75.0, 81.95, 83.05, -1, 0.8, "rubble"); slab("l3a-rubble", 72.8, 75.2, 81.0, 81.95, -0.3, 0.4, "rubble"); slab("l3b-rubble", 72.8, 75.2, 83.05, 84.0, -0.3, 0.4, "rubble")
L3A = House("l3a", "L3a", "w", 82.6, 70.0, name="the house", rooms=[("kitchen", 2.6, {"f": "door", "p": "low"}), ("room", 3.0, {"f": "door", "p": "door", "hides": [("quilts", 0.3, 1.9, 2.3, 3.3, 0.5)]}), ("hall", 3.2, {"under": "through"})])
L3B = House("l3b", "L3b", "n", 76.5, 90.0, name="the burnt house", rooms=[("room", 3.0, {"burnt": True, "f": "gone", "p": "gone"}), ("room", 3.0, {"burnt": True, "f": "gone", "p": "gone"}), ("kitchen", 2.6, {"burnt": True, "f": "gone", "b": "gone"})])
embers("l3b-bed", *L3B.mid(0.4, 5.6, MARU, L3B.D), FLOOR + 0.2, [4.6, 2.8], reach=6.5, lit=0.5)

# ---- stretch 3: the river ----------------------------------------------------------------------------------------------------------------

# R1: through the house (its kitchen's low back door to the strip by the alley) or out by the breach in the yard's west wall to the ground
# under the city's west wall. R2, the river pavilion, is the town's own and stays (its terrace is solid stone: the hiding place under its
# floor is still to be made: see the report). R3: a house east of the street.
yard("R1", n=[(23.31, 25.01, "gate")], w=[(110.0, 111.4, "breach")], s=[(19.4, 20.2, "crawl")])
R1 = House("r1", "R1", "n", 18.4, 114.6, name="the house by the alley", rooms=[
    ("kitchen", 2.8, {"f": "door", "p": "low", "b": "low", "things": [("hearth", 1.4, 2.9)]}),
    ("room", 3.0, {"f": "door", "p": "door", "hides": [("quilts", 0.3, 1.9, 2.3, 3.3, 0.5)]}),
    ("hall", 3.6, {"under": "through", "things": [("table", 1.8, 1.4, {"laid": True})]})])
yard("R3", n=[(84.34, 86.04, "gate")], w=[(108.0, 109.4, "breach")])
R3 = House("r3", "R3", "n", 74.0, 114.6, name="the house", rooms=[("kitchen", 2.6, {"f": "door", "p": "low"}), ("hall", 3.4, {"under": None, "p": "door"}), ("room", 3.0, {"f": "paper", "hides": [("screen", 0.25, 2.4, 2.7, 3.3, 1.5)]})])

# ---- the smoke: low between the walls, over every bed and down the wind from it (the town's wind blows to the south-east) ---------------

for l in list(lights):
    x, z = l["at"]
    smoke.append({"id": l["id"] + "-reek", "at": [r(x), r(z)], "size": [7, 7], "y": [0, 3.2], "sight": 9})                # close over the coals a man is lost at 9 m
    smoke.append({"id": l["id"] + "-drift", "at": [r(x + 7), r(z + 5)], "size": [16, 12], "y": [0.6, 3.5], "sight": 13})   # the bank it leaves down the wind
for name, (x0, x1, z0, z1) in (("lane-33", (31, 35, 8, 34)), ("lane-z33", (15, 58, 32, 36.2)), ("lane-z42", (15, 58, 40, 43)), ("lane-z66", (15, 51, 64, 68)), ("lane-z99", (15, 51, 97, 101))):
    smoke.append({"id": name, "at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0), r(z1 - z0)], "y": [0.4, 3.0], "sight": 14})

def write(out):
    place = {"version": 1, "kind": "story-place", "id": "lastnight", "kit": "giwa",
             "frame": "the town's own: x east, z south, streets at y 0",
             "measures": {"floor": FLOOR, "under": UNDER, "wall": WALL, "room": ROOM, "door": DOOR, "low": LOW, "step": STEP, "yardwall": YARD, "eave": EAVE, "ridge": RIDGE},
             "replaces": replaces, "ground": ground, "houses": houses, "ways": WAYS, "hides": hides, "lights": lights, "smoke": smoke, "covered": covered, "noise": noise, "dress": dress}
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "place-ground.json"), "w", encoding="utf-8", newline="\n") as f: json.dump(place, f, indent=1); f.write("\n")
    return place

if __name__ == "__main__":
    p = write(sys.argv[1] if len(sys.argv) > 1 else ".")
    kinds = {}
    for g in p["ground"]: kinds[g["kind"]] = kinds.get(g["kind"], 0) + 1
    print(len(p["ground"]), "solids", kinds, "|", len(p["houses"]), "houses", sum(len(h["openings"]) for h in p["houses"]), "openings |", len(p["ways"]), "ways through walls |", len(p["hides"]), "hides |", len(p["lights"]), "ember beds |", len(p["smoke"]), "smoke boxes")
