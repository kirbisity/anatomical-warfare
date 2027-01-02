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

FLOOR = 0.85       # a room's floor over the ground, and its veranda's (both solid: a footing of stone and earth)
UNDER = 1.2        # the least clear height a man creeps under (lane C's measure: on hands and knees he is 0.86 to 0.94 high and needs 1.2)
CREEP = 0.70       # the least a man creeps under flat on his belly (lane C, proven 12-25: 0.70 passes, 0.65 is a wall to him; not 0.69)
LOFTY = 0.85       # the top of a hall's boards one can creep under: the rooms' own floor again, 0.15 of boards and joists over CREEP
WALL = 0.2         # a house wall's thickness (wattle and clay between posts)
ROOM = 2.2         # clear height of a room
TOP = FLOOR + ROOM # wall plate
DOOR = (0.9, 1.85) # width, height over its floor
LOW = (0.9, 1.25)  # a kitchen hatch, a hole burnt through, a hole in a yard wall: on hands and knees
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
def ceiling(id, x0, x1, z0, z1, bottom, top): box("slab", id, x0, x1, z0, z1, bottom, top, "over")   # what lies over a creeping man: a slab he cannot rise through
def ramp(id, x0, x1, z0, z1, low, high, bottom, style=None, south=False):
    # the slope runs along x from x0 (low) to x1 (high); `south`: along z, by a quarter turn (the one turn the drawing takes)
    s = {"kind": "ramp", "id": id, "at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0), r(z1 - z0)] if not south else [r(z1 - z0), r(x1 - x0)],
         "yaw": 0 if not south else -math.pi / 2, "from": r(low), "to": r(high), "bottom": r(bottom)}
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
    def __init__(self, id, yard, front, x0, z0, rooms, depth=3.6, raised=FLOOR, name=None, tread=0.5):
        self.id, self.yard, self.front, self.x0, self.z0, self.rooms, self.depth, self.raised = id, yard, front, x0, z0, rooms, depth, raised
        self.L = sum(w for _, w, _ in rooms); self.D = MARU + depth
        self.openings, self.name = [], name or id
        self.tread = tread   # a stepping stone's depth (less where the yard's wall stands close before the house)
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
            lofty = kind == "hall" and bool(o.get("under"))
            floor = (LOFTY if lofty else self.raised) if raised else 0.0
            base = floor if lofty else 0.0
            name = o.get("name", f"{kind}{k}")
            a0, a1 = u0 + (WALL if k == 0 else WALL / 2), u1 - (WALL if k == len(self.rooms) - 1 else WALL / 2)
            # the floor
            if kind == "room": self.s(f"{name}-floor", u0, u1, MARU, D, 0, floor, "ash" if burnt else "ondol")
            elif lofty:
                self.s(f"{name}-boards", u0, u1, 0, D, CREEP, floor, "boards")
                hides.append({"id": f"{id}-{name}-under", "house": id, "kind": "maru", "at": self.mid(u0, u1, 0, D), "size": self.size(u1 - u0, D), "y": [0, CREEP], "from": self.P((u0 + u1) / 2, -0.8)})
            elif kind == "hall": self.s(f"{name}-boards", u0, u1, MARU, D, 0, floor, "boards")
            elif burnt: self.s(f"{name}-ash", u0, u1, MARU, D, -0.2, 0.02, "ash")
            # the veranda before a raised room, its stepping stone before the door
            if raised and not lofty:
                self.s(f"{name}-maru", u0, u1, 0, MARU, 0, floor, "boards" if not burnt else "burnt")
                steps = max(1, math.ceil(floor / STEP - 1e-6) - 1)   # stepping stones up to it, none over STEP
                for n in range(steps): self.s(f"{name}-stone{n}", (u0 + u1) / 2 - 0.5, (u0 + u1) / 2 + 0.5, -self.tread * (steps - n), -self.tread * (steps - n - 1), -0.3, floor * (n + 1) / (steps + 1), "stone")
            # front, back
            f, b = o.get("f", "door" if kind != "hall" else "open"), o.get("b")
            if f != "open": self.line(f"{name}-front", True, a0 - WALL / 2 if k else u0, a1 + WALL / 2 if k < len(self.rooms) - 1 else u1, MARU, MARU + WALL, base, floor, f, burnt, o.get("foff", 0))
            else: self.openings.append({"id": f"{id}-{name}-front", "at": self.P((u0 + u1) / 2, MARU), "y": r(floor), "width": r(u1 - u0), "high": None, "kind": "open"})
            self.line(f"{name}-back", True, u0, u1, D - WALL, D, base, floor, b, burnt, o.get("boff", 0))
            if lofty: self.openings.append({"id": f"{id}-{name}-crawl", "at": self.P((u0 + u1) / 2, D), "y": 0, "width": r(u1 - u0), "high": CREEP, "kind": "crawl"})
            if b in ("door", "low", "hole") and raised and not burnt:
                n = max(1, math.ceil(floor / STEP - 1e-6) - 1)
                for q in range(n): self.s(f"{name}-backstone{q}", (u0 + u1) / 2 + o.get("boff", 0) - 0.5, (u0 + u1) / 2 + o.get("boff", 0) + 0.5, D + 0.4 * (n - 1 - q), D + 0.4 * (n - q), -0.3, floor * (q + 1) / (n + 1), "stone")
            # the ends, and the partition to the next room (its floor the higher of the two; a step where they differ)
            if k == 0: self.line(f"{name}-end", False, MARU + WALL, D - WALL, u0, u0 + WALL, 0.0 if not raised else base, floor, o.get("e"), burnt)
            if k == len(self.rooms) - 1: self.line(f"{name}-end", False, MARU + WALL, D - WALL, u1 - WALL, u1, 0.0 if not raised else base, floor, o.get("e"), burnt)
            else:
                nkind, _, no = self.rooms[k + 1]; nraised = nkind in ("room", "hall")
                pf = max(floor, ((LOFTY if nkind == "hall" and no.get("under") else self.raised) if nraised else 0.0))
                pbase = 0.0
                self.line(f"{name}-part", False, MARU + WALL, D - WALL, u1 - WALL / 2, u1 + WALL / 2, pbase, pf, o.get("p"), burnt and bool(no.get("burnt")), o.get("poff", 0))
                if o.get("p") in ("door", "low", "hole") and raised != nraised:
                    mid = (MARU + D) / 2 + o.get("poff", 0); n = max(1, math.ceil(pf / STEP - 1e-6) - 1)
                    for q in range(n):
                        lowside = (u1 + WALL / 2 + 0.45 * (n - 1 - q), u1 + WALL / 2 + 0.45 * (n - q)) if raised else (u1 - WALL / 2 - 0.45 * (n - q), u1 - WALL / 2 - 0.45 * (n - 1 - q))
                        self.s(f"{name}-partstone{q}", lowside[0], lowside[1], mid - 0.5, mid + 0.5, -0.3, pf * (q + 1) / (n + 1), "stone")
            # the loft over a whole room (what a man's head and a sentry's eye meet), and what the snow does not reach
            holed = o.get("roof") == "holed"
            if holed:   # the roof burnt through over it: its walls stand, snow comes in, what fell still glows and dies
                gx, gz = self.mid(u0 + 0.5, u1 - 0.5, MARU + 0.8, D - 0.6)
                piece("embers", f"{id}-{name}-glow", at=[gx, gz], y=r(floor + 0.1), size=[1.0, 0.8], reek=0.3, dying=True, house=id)
            if o.get("scorched"): piece("scorch", f"{id}-{name}-scorch", at=self.mid(u0, u1, MARU, D), size=self.size(u1 - u0, D - MARU), y=[0, TOP], house=id)
            if not burnt and not holed:
                self.s(f"{name}-loft", u0, u1, 0 if raised else MARU, D, TOP + (LOFTY - FLOOR if lofty else 0), TOP + 0.15 + (LOFTY - FLOOR if lofty else 0), "loft")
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
        touched = any(o.get("roof") == "holed" or o.get("scorched") for _, _, o in self.rooms)
        state = "ruin" if not whole_any else "half" if burnt_any else "touched" if touched else "whole"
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
    "R1": (15.3, 30.7, 101.3, 120.7), "R2": (35.3, 50.9, 101.3, 120.7), "R3": (71.1, 87.7, 101.3, 120.7),
}
WAYS = []   # every opening in a yard wall, for the plan and for lane C
def yard(name, n=(), s=(), w=(), e=()):
    """Gaps a side: (from, to, kind) along the wall; kind 'gate' (the town's own), 'breach', 'crawl', 'low' (the wall down to 0.8 there)."""
    x0, x1, z0, z1 = YARDS[name]; h = 0.25
    replaces.append({"at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0 + 0.6), r(z1 - z0 + 0.6)], "what": f"yard {name}: its walls and all inside them"})
    for side, gaps, axis, a0, a1, c in (("n", n, "x", x0 - h, x1 + h, z0), ("s", s, "x", x0 - h, x1 + h, z1), ("w", w, "z", z0 + h, z1 - h, x0), ("e", e, "z", z0 + h, z1 - h, x1)):
        cut = []
        for k, (g0, g1, kind) in enumerate(gaps):
            if kind == "crawl": g0, g1 = (g0 + g1) / 2 - LOW[0] / 2, (g0 + g1) / 2 + LOW[0] / 2
            sill, lintel = {"gate": (None, None), "breach": (None, None), "crawl": (None, LOW[1]), "low": (0.8, None)}[kind]
            cut.append((g0, g1, sill, lintel))
            at = [r((g0 + g1) / 2), r(c)] if axis == "x" else [r(c), r((g0 + g1) / 2)]
            WAYS.append({"id": f"{name.lower()}-{side}-{kind}{k}", "yard": name, "at": at, "width": r(g1 - g0), "kind": kind})
            bx = (g0, g1, c - 0.6, c + 0.6) if axis == "x" else (c - 0.6, c + 0.6, g0, g1)
            if kind == "breach":
                slab(f"{name.lower()}-{side}-rubble{k}", *bx, -0.3, 0.3, "rubble"); noise.append({"name": "rubble", "at": [r((bx[0] + bx[1]) / 2), r((bx[2] + bx[3]) / 2)], "size": [r(bx[1] - bx[0]), r(bx[3] - bx[2])], "loud": 1.4})
        run(f"{name.lower()}-wall-{side}", axis, a0, a1, c - h, c + h, -1, YARD, cut, "yardwall")

# ---- stretch 1: the burnt quarter ----------------------------------------------------------------------------------------------------

# N1, the family's own: kitchen, the room one wakes in, the east room with the roof in it. Its back to the yard's south wall, 1.2 m between.
yard("N1", n=[(23.49, 25.19, "gate")], s=[(18.2, 19.1, "breach")], e=[(27.3, 28.9, "breach")])
N1 = House("n1", "N1", "n", 17.4, 25.4, name="the family's house", rooms=[
    ("kitchen", 2.8, {"f": "door", "b": "hole", "p": "low", "things": [("hearth", 0.8, 2.6), ("brokenbar", 1.4, 0.1)]}),
    ("room", 3.3, {"name": "room", "f": "door", "p": "gone", "roof": "slid", "hides": [("quilts", 0.15, 1.15, 2.4, 3.4, 0.5)], "things": [("chest", 2.7, 3.0), ("bedding", 0.95, 2.1), ("table", 2.4, 0.9, {"laid": True})]}),   # (12-25: the quilts in the south-west corner and his mat along x at plan (21.15, 28.7), he at its west end (20.75, 28.7), lane C's place; nearer the door he was found every night: stacked across the room they stood as a black block between the pillow's eye and the door)
    ("room", 3.5, {"name": "east", "burnt": True, "f": "gone", "e": "gap", "b": None, "things": [("loom", 1.2, 2.6, {"burnt": True})]}),
])
# (the east room's wall to the yard is a gap one sees the lane through: line()'s burnt 'gap'.) The roof's north slope over the room one
# wakes in has slid down over the veranda and stands on its eave in the yard: under it the veranda is a tunnel 1.2 high, shut at its east
# end by the ridge beam and the coals under it, open at the west by the kitchen door. The ridge beam lies across the room's door.
_x0, _x1, _z0, _z1 = N1.X(2.8, 6.1, 0, MARU)
# (lane C, 12-25: the slope lies over the veranda's east part only, x 22.4..23.5: the door, x 21.4..22.3, stands open to its lintel with two rises before
# it, for the man who comes up on the veranda and stands listening before the door, a shape against the torch in the yard)
_xs = 22.4
ceiling("n1-slid-roof", _xs, _x1, _z0 - 0.5, _z1, FLOOR + UNDER, FLOOR + UNDER + 0.2)
box("slab", "n1-door-step", 21.4, 22.3, _z0 - 0.4, _z0, 0, r(FLOOR / 2), "stone")
# (between the eave, the beam, the veranda and the door's steps there was a pit half a metre wide and too deep to step out of: who came down off the veranda there stood in it for good, lane C, 12-26. What came down
# with the slope fills it to a step's height: out by the door's steps, or up on the veranda)
slab("n1-slid-heap", _xs - 0.05, _x1 - 0.1, _z0 - 0.5, _z0, -0.3, 0.43, "rubble")
slab("n1-slid-heap2", _x1 + 0.2, _x1 + 1.3, _z0 - 0.5, _z0, -0.3, 0.43, "rubble")     # (and the same pit on the beam's other side)
wall("n1-slid-eave", _xs, _x1 + 3.5, _z0 - 0.75, _z0 - 0.5, 0, FLOOR + 0.7, "burnt")     # the slid slope's foot in the yard: no way out north from under it
wall("n1-beam-east", _x1 - 0.1, _x1 + 0.2, _z0 - 0.5, _z1, 0, FLOOR + 1.0, "burnt")
_p = N1.X(6.1 - 0.25, 6.1 + 0.25, MARU + WALL + 0.3, N1.D - WALL - 0.3)
ceiling("n1-beam-partition", *_p, FLOOR + UNDER, FLOOR + UNDER + 0.3)                             # the ridge beam lies across the way into the east room: under it on the belly    # the east end shut: the fallen ridge beam and what lies on it
piece("slidroof", "n1-slid", at=[r((_xs + _x1 + 3.4) / 2), r(_z0 + 0.1)], size=[r(_x1 + 3.4 - _xs), 2.4], y=[0, EAVE], house="n1")
piece("beam", "n1-ridge-beam", points=[[_x1 + 0.05, FLOOR + UNDER + 0.15, _z1 + 3.2], [_x1 + 0.05, FLOOR + UNDER + 0.15, _z1 + 0.3], [_x1 + 2.6, 0.5, _z0 - 0.3]], thick=0.24, glow=0.5, house="n1")
# (the night sky's red come in by the room's door and lattice: a dim patch on the floor and the bedding, falling off; no lamp. The coordinator, 12-25)
light("n1-room-sky", 21.85, 28.1, FLOOR + 1.7, 5.5, 0.07, show="sky")   # (lastnight-2, seen: at z 27.3 and 2 m up it hung half a metre from the lintel and burnt it and the right post out to white; the light on him where he lies is as before, 0.054)
#   # (the north slope over this room has slid off: the sky's red comes in from above, over the door's half. Low and by the door (seen 12-25) it lit only what faced the door: floor, bedding and chest were black from the pillow)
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

# The drain under the city's south wall, 0.9 wide and 1.2 high, from the lane at z 33 to the lane at z 42: the second way past the wall.
DRAIN = (23.55, 24.45)
replaces.append({"at": [22.02, 38.1], "size": [4.9, 3.9], "what": "the south wall's length x 19.56..24.48 (its walk and its parapet), written again here with the drain through it"})
slab("southwall-walk-a", 19.56, DRAIN[0], 36.2, 39.1, -2, 4.5, "citywall"); slab("southwall-walk-b", DRAIN[1], 24.48, 36.2, 39.1, -2, 4.5, "citywall")
slab("southwall-walk-over", DRAIN[0], DRAIN[1], 36.2, 39.1, UNDER, 4.5, "citywall")
wall("southwall-face-a", 19.54, DRAIN[0], 39.1, 40.0, -2, 5.6, "citywall"); wall("southwall-face-b", DRAIN[1], 24.51, 39.1, 40.0, -2, 5.6, "citywall")
wall("southwall-face-over", DRAIN[0], DRAIN[1], 39.1, 40.0, UNDER, 5.6, "citywall")
slab("drain-bed", DRAIN[0], DRAIN[1], 35.6, 40.6, -0.3, 0.02, "ice")      # a film of black water frozen at the rims: no depth
piece("culvert", "drain", at=[24.0, 38.1], size=[0.9, 3.8], y=[0, UNDER])
WAYS.append({"id": "drain", "yard": "south wall", "at": [24.0, 38.1], "width": 0.9, "kind": "crawl"})

# N3, the great house of two wings: a warren. The north wing's hall is crawled under to the strip behind it; the east wing's store has the
# grain bin under its boards (a pit cannot be dug in the simulation's ground: the bin stands in the footing, 0.7 deep, under a lid).
yard("N3", n=[(74.73, 77.63, "gate")], s=[(73.0, 73.9, "crawl")], w=[(19.0, 20.4, "breach")])
N3A = House("n3a", "N3", "s", 72.4, 11.6, name="the great house, north wing", rooms=[
    ("store", 2.4, {"f": "door", "hides": [("jars", 0.3, 2.0, 1.6, 3.3, 1.1)]}),
    ("room", 3.0, {"f": "door", "p": "door", "things": [("chest", 0.5, 3.0), ("loom", 1.8, 2.4)]}),
    ("hall", 3.6, {"under": "through", "p": "door", "things": [("table", 1.8, 1.4, {"laid": True})]}),
    ("room", 3.0, {"f": "paper", "p": "low", "hides": [("screen", 0.25, 2.4, 2.7, 3.3, 1.5)], "things": [("bedding", 1.4, 1.5)]}),
    ("kitchen", 2.6, {"f": "door", "e": "low", "roof": "holed", "things": [("hearth", 1.3, 2.9), ("brokenbar", 1.3, 0.1)]}),
])
N3B = House("n3b", "N3", "w", 82.6, 18.0, name="the great house, east wing", rooms=[
    ("room", 3.2, {"f": "door", "p": "door", "things": [("bedding", 1.6, 1.6)]}),
    ("room", 3.2, {"f": "paper", "p": "low", "hides": [("quilts", 0.3, 1.9, 2.3, 3.3, 0.5)]}),
    ("hall", 3.2, {"under": "through", "p": "door"}),
    ("store", 3.0, {"f": "door", "scorched": True, "hides": [("sacks", 0.4, 2.4, 1.6, 3.2, 1.0)]}),
])

# ---- stretch 2: the market -------------------------------------------------------------------------------------------------------------

# M1: two wings on raised floors. Under the west wing's hall to the strip along the yard's west wall, and out by the hole low in the south
# wall to the lane at z 66: the way that never touches the market street.
yard("M1", n=[(22.71, 25.61, "gate")], s=[(15.6, 16.4, "crawl"), (26.9, 27.7, "crawl")], e=[(55.0, 56.5, "breach")])
M1A = House("m1a", "M1", "e", 16.45, 45.6, name="the west wing", rooms=[
    ("kitchen", 2.6, {"f": "door", "p": "low", "roof": "holed", "things": [("hearth", 1.3, 2.9)]}),
    ("hall", 3.4, {"under": "through", "p": "door", "scorched": True}),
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
M2R = House("m2r", "M2", "n", 41.2, 45.0, raised=UNDER + 0.1, tread=0.35, name="the burnt house with the cellar", rooms=[   # (treads of 0.35: at 0.5 the lowest stone stood in the yard wall's breadth and no walker came up: the rest lane, 12-25)
    ("kitchen", 2.4, {"burnt": True, "f": "gone", "b": "gone"}),
    ("room", 2.6, {"burnt": True, "f": "gone", "p": "gone"}),
    ("room", 3.6, {"name": "over", "burnt": True, "f": "gone"}),
])
# (the room over the cellar: its solid floor is taken out again and laid as the cellar's walls and its lid)
ground[:] = [g for g in ground if g["id"] != "m2r-over-floor" and not (g["id"].startswith("m2r-") and "-stone" in g["id"])]   # (and every short stone of this house: the veranda is one level, the flight serves it all, and they stood in the way to its foot)
# (its stepping stones: a flight along the veranda's front from the west, treads of 0.5 rising 0.26, the last a landing before the door. Straight
# out from the door there is 1.45 m to the yard's wall, and the simulation's body does not climb treads of 0.35 rising 0.325: the rest lane, 12-25)
for k in range(4): slab(f"m2r-over-flight{k}", 46.0 + 0.5 * k, 46.5 + 0.5 * k + (0.5 if k == 3 else 0), 44.1, 45.0, -0.3, (UNDER + 0.1) * (k + 1) / 5, "stone")
_x0, _x1, _z0, _z1 = M2R.room(2); _lid = UNDER + 0.1
TRAP = (CELL[1] - 1.0, CELL[1], CELL[2] + 0.5, CELL[3])   # the trap in the floor, in the cellar's south-east corner
for n, (a0, a1, b0, b1) in enumerate(((_x0, _x1, _z0, TRAP[2]), (_x0, TRAP[0], TRAP[2], _z1), (TRAP[1], _x1, TRAP[2], _z1))): slab(f"m2r-cellar-lid{n}", a0, a1, b0, b1, UNDER, _lid, "ash")
wall("m2r-cellar-w", _x0, CELL[0], _z0, _z1, 0, UNDER, "footing"); wall("m2r-cellar-n", CELL[0], _x1, _z0, CELL[2], 0, UNDER, "footing")
wall("m2r-cellar-s", CELL[0], _x1, CELL[3], _z1, 0, UNDER, "footing")
run("m2r-cellar-e", "z", CELL[2], CELL[3], CELL[1], _x1, 0, UNDER, [(46.65, 47.55, None, None)], "footing")       # its door low in the footing's east side: 0.9 wide, the cellar's height
# (four steps of 0.26 on treads of 0.5, a standing place of 0.5 at their foot: two rose 0.433 each, over the walker's 0.43, and three of 0.325 on
# treads of 0.5 the body was not tried on; this is the measure it walks at l1b's stones)
for k in range(4): slab(f"m2r-cellar-step{k}", TRAP[0], TRAP[1], CELL[3] - 0.5 * (k + 1), CELL[3] - 0.5 * k, 0, _lid * (4 - k) / 5, "stone")
# (the burnt end wall's stubs stand on the footing, not through the low door in it)
for g in ground:
    if g["id"].startswith("m2r-over-end") and g.get("bottom", 0) < UNDER: g["bottom"] = UNDER
hides.append({"id": "hide1", "house": "m2r", "kind": "cellar", "rest": True, "at": [r((CELL[0] + CELL[1]) / 2), r((CELL[2] + CELL[3]) / 2)], "size": [r(CELL[1] - CELL[0]), r(CELL[3] - CELL[2])], "y": [0, UNDER], "from": [r(CELL[1] - 0.5), r(CELL[3] - 0.75)]})
M2R.openings += [{"id": "m2r-trap", "at": [r(CELL[1] - 0.5), r(CELL[3] - 1.0)], "y": _lid, "width": 1.0, "high": None, "kind": "pit"}, {"id": "m2r-door", "at": [r(_x1), 47.1], "y": 0, "width": 0.9, "high": UNDER, "kind": "crawl"}]
# (the kitchen's doorway to the coals: the stub east of it is gone and its burnt door post lies fallen aside in the yard, so the gap is 1.5 m and a
# body in a cloak comes to the coals and sits by them: at 0.8 the simulation's body stopped in it. The coordinator, 12-25)
ground[:] = [g for g in ground if g["id"] != "m2r-kitchen0-front-b2"]
for o in M2R.openings:
    if o["id"] == "m2r-kitchen0-front": o["at"], o["width"] = [42.75, o["at"][1]], 1.5
piece("beam", "m2r-kitchen-post", points=[[43.05, 0.1, 46.05], [43.5, 0.1, 44.75]], thick=0.2, glow=0.0, house="m2r")
embers("m2r-bed-a", *M2R.mid(2.4, 5.0, MARU, M2R.D), UNDER + 0.3, [2.2, 2.4], reach=6.0, lit=0.5)       # the coals over the cellar's west wall keep the cold off it
embers("m2r-bed-b", *M2R.mid(0.2, 2.2, MARU + 0.4, M2R.D - 0.4), 0.2, [1.6, 2.0], reach=4.5, lit=0.4)
M2H = House("m2h", "M2", "n", 36.4, 58.65, name="the south wing", rooms=[
    ("kitchen", 2.6, {"f": "door", "p": "low", "things": [("hearth", 1.3, 2.9)]}),
    ("room", 3.0, {"f": "door", "p": "door", "hides": [("quilts", 0.3, 1.9, 2.3, 3.3, 0.5)]}),
    ("hall", 3.4, {"under": None, "p": "door", "roof": "holed"}),
    ("store", 2.6, {"f": "door", "b": "low", "hides": [("jars", 0.3, 2.2, 1.9, 3.3, 1.1)]}),
])

# M3: a ruin and a house across the market street (the east side: the long way round the fire).
yard("M3", n=[(73.99, 75.69, "gate")], w=[(52.0, 53.4, "breach")], s=[(82.1, 82.9, "crawl")])
M3R = House("m3r", "M3", "w", 82.6, 45.0, name="the burnt house", rooms=[("room", 3.0, {"burnt": True, "f": "gone", "p": "gone"}), ("room", 3.0, {"burnt": True, "f": "gone", "p": "gone"}), ("kitchen", 2.6, {"burnt": True, "f": "gone"})])
embers("m3r-bed", *M3R.mid(0.4, 5.6, MARU, M3R.D), FLOOR + 0.2, [3.0, 4.6], reach=6.5, lit=0.5)
M3H = House("m3h", "M3", "n", 72.4, 58.65, name="the house", rooms=[
    ("kitchen", 2.6, {"f": "door", "p": "low"}), ("room", 3.0, {"f": "paper", "p": "door", "hides": [("screen", 0.25, 2.4, 2.7, 3.3, 1.5)]}),
    ("hall", 3.2, {"under": None, "p": "door", "scorched": True}), ("store", 2.6, {"burnt": True, "f": "gone", "b": "low"})])
embers("m3h-store-bed", *M3H.mid(9.0, 11.2, MARU + 0.4, M3H.D - 0.4), 0.2, [1.6, 2.2], reach=4.0, lit=0.4)

# L1: two yards back to back. From the lane at z 66 into the north one by M1's way; over the jar terrace where the two back walls are down
# to 0.8 into the south one, whose house was not touched: dark, a table still laid; out by its gate onto the lane at z 99.
yard("L1a", n=[(20.8, 22.5, "gate"), (15.6, 16.4, "crawl")], s=[(26.4, 28.4, "low")])
yard("L1b", n=[(26.4, 28.4, "low")], s=[(22.94, 25.84, "gate")], w=[(92.0, 92.8, "crawl")])
slab("l1-wall-low", 26.4, 28.4, 81.95, 83.05, -1, 0.8, "rubble")              # the two walls' stump, one block
slab("l1a-jar-terrace", 25.6, 29.4, 80.2, 81.95, -0.3, 0.4, "stone"); slab("l1b-rubble", 26.2, 28.6, 83.05, 84.0, -0.3, 0.4, "rubble")
piece("jars", "l1a-jars", at=[27.5, 81.0], size=[3.6, 1.5], y=0.4, count=11, broken=2)
hides.append({"id": "l1a-jars", "house": "l1a", "kind": "jars", "at": [26.0, 81.0], "size": [0.8, 1.5], "y": [0.4, 1.5], "from": [27.4, 79.6]})
L1A = House("l1a", "L1a", "n", 17.0, 73.4, name="the house with the jar terrace", rooms=[
    ("kitchen", 2.6, {"f": "door", "p": "low", "b": "low"}), ("hall", 3.4, {"under": "through", "p": "door"}), ("room", 3.0, {"f": "door", "roof": "holed", "hides": [("quilts", 0.3, 1.9, 2.3, 3.3, 0.5)]})])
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
# (the way over the roof, mended for the rest lane, 12-25: the fallen end ended 0.45 under the next room's ceiling, over a walker's step, and the
# kitchen's end stubs stood through it; the shed's roof lay INSIDE the east kitchen, under its ceiling, so the way down was a fall of 1.7 m)
ramp("l2-roof-fallen", 35.6, 39.3, 79.9, 81.9, 0.0, EAVE + 0.15, -0.3, "tiles")      # the fallen end: 3.7 m up to the ceilings' top (41 degrees), its foot at the yard's west wall
slab("l2-roof-fallen-head", 39.3, 39.8, 79.9, 81.9, EAVE, EAVE + 0.15, "tiles")      # (its head lies flat on the wall between kitchen and room: the wall's top is 0.15 under it, no wall to a walker)
for g in ground:
    if g["id"] in ("l2a-kitchen0-end-b1", "l2a-kitchen0-end-b2"): g["top"] = min(g["top"], 0.8)   # (the end wall's stubs: under the fallen roof)
slab("l2-roof-valley", 40.2, 49.2, 80.9, 84.1, EAVE - 0.15, EAVE, "tiles")           # the valley over the yards' wall
slab("l2-shed-head", 49.2, 50.65, 83.25, 84.4, EAVE - 0.15, EAVE, "tiles")           # (its head, level with the house's end wall: one steps off the roof onto it)
# (the lean-to's roof in five courses of 0.37 down to 1.2 at its south edge, not one turned ramp: the turned one here had its two ends named the wrong way round (with yaw -pi/2
# the end named "to" is the NORTH one, in the walker and in the simulation alike: lane C, 12-25), so it rose to the south; courses cannot be misread)
for k in range(5): slab(f"l2-shed-roof{k}", 49.2, 50.65, 84.4 + 0.6 * k, 85.0 + 0.6 * k, 1.0, EAVE - 0.37 * (k + 1), "tiles")
for k in range(2): slab(f"l2b-woodpile{k}", 49.25, 50.6, 87.4 + 0.6 * k, 88.0 + 0.6 * k, -0.3, 0.8 - 0.4 * k, "wood")
noise.append({"name": "roof tiles", "at": [44.0, 82.5], "size": [16, 6], "y": [2.5, 5], "loud": 1.6})
WAYS.append({"id": "l2-roof", "yard": "L2a-L2b", "at": [44.7, 82.5], "width": 3.2, "kind": "roof"})

# L3 (east of the market street): a house and a ruin.
yard("L3a", n=[(82.91, 84.61, "gate")], w=[(75.0, 76.4, "breach")], s=[(73.0, 75.0, "low")])
yard("L3b", n=[(73.0, 75.0, "low")], s=[(72.58, 74.28, "gate")])
slab("l3-wall-low", 73.0, 75.0, 81.95, 83.05, -1, 0.8, "rubble"); slab("l3a-rubble", 72.8, 75.2, 81.0, 81.95, -0.3, 0.4, "rubble"); slab("l3b-rubble", 72.8, 75.2, 83.05, 84.0, -0.3, 0.4, "rubble")
L3A = House("l3a", "L3a", "w", 82.6, 70.0, name="the house", rooms=[("kitchen", 2.6, {"burnt": True, "f": "gone", "p": "low"}), ("room", 3.0, {"f": "door", "p": "door", "hides": [("quilts", 0.3, 1.9, 2.3, 3.3, 0.5)]}), ("hall", 3.2, {"under": "through"})])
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
    ("hall", 3.6, {"under": "through", "roof": "holed", "scorched": True, "things": [("table", 1.8, 1.4, {"laid": True})]})])
yard("R3", n=[(84.34, 86.04, "gate")], w=[(108.0, 109.4, "breach")])
R3 = House("r3", "R3", "n", 74.0, 114.6, name="the house", rooms=[("kitchen", 2.6, {"f": "door", "p": "low"}), ("hall", 3.4, {"under": None, "p": "door"}), ("room", 3.0, {"burnt": True, "f": "gone"})])
embers("r3-room-bed", *R3.mid(6.4, 8.6, MARU + 0.4, R3.D - 0.4), FLOOR + 0.2, [1.8, 2.4], reach=4.5, lit=0.4)

# R2, the river pavilion: on posts, its dark floor 1.5 over the ground, ice under it (the second hiding place). The town's own stands on a
# solid terrace and goes out with its yard; this one's floor is boards on sixteen posts, its stair on the north, the yard as it was.
yard("R2", n=[(39.51, 41.21, "gate")], w=[(116.0, 117.4, "breach")])
PAV = (37.0, 48.4, 107.8, 118.6); PAVH = 1.5
slab("r2-pavilion-floor", *PAV, PAVH, PAVH + 0.15, "boards")
slab("r2-pavilion-ice", PAV[0] + 0.3, PAV[1] - 0.3, PAV[2] + 0.3, PAV[3] - 0.3, -0.3, 0.02, "ice")
for i in range(4):
    for j in range(4):
        px, pz = PAV[0] + 0.3 + (PAV[1] - PAV[0] - 0.6) * i / 3, PAV[2] + 0.3 + (PAV[3] - PAV[2] - 0.6) * j / 3
        wall(f"r2-pavilion-post{i}{j}", px - 0.18, px + 0.18, pz - 0.18, pz + 0.18, 0, PAVH + 3.2, "post")
for k in range(3): slab(f"r2-pavilion-step{k}", 39.6, 41.2, PAV[2] - 0.45 * (3 - k), PAV[2] - 0.45 * (2 - k), -0.3, PAVH * (k + 1) / 4, "stone")
slab("r2-pavilion-loft", *PAV, PAVH + 3.2, PAVH + 3.35, "loft")
piece("pavilion", "r2-pavilion", at=[r((PAV[0] + PAV[1]) / 2), r((PAV[2] + PAV[3]) / 2)], size=[r(PAV[1] - PAV[0]), r(PAV[3] - PAV[2])], y=[PAVH, PAVH + 3.2])
hides.append({"id": "hide2", "house": "r2", "kind": "maru", "rest": True, "at": [r((PAV[0] + PAV[1]) / 2), r((PAV[2] + PAV[3]) / 2)], "size": [r(PAV[1] - PAV[0]), r(PAV[3] - PAV[2])], "y": [0, PAVH], "from": [40.4, 106.5]})
noise.append({"name": "ice", "at": [r((PAV[0] + PAV[1]) / 2), r((PAV[2] + PAV[3]) / 2)], "size": [r(PAV[1] - PAV[0]), r(PAV[3] - PAV[2])], "y": [-0.5, PAVH], "loud": 1.3})
houses.append({"id": "r2", "name": "the river pavilion", "yard": "R2", "state": "whole", "front": "n", "at": [r((PAV[0] + PAV[1]) / 2), r((PAV[2] + PAV[3]) / 2)], "size": [r(PAV[1] - PAV[0]), r(PAV[3] - PAV[2])], "floor": PAVH,
               "openings": [{"id": "r2-under", "at": [r((PAV[0] + PAV[1]) / 2), PAV[2]], "y": 0, "width": r(PAV[1] - PAV[0]), "high": PAVH, "kind": "crawl"}, {"id": "r2-stair", "at": [40.4, PAV[2]], "y": PAVH, "width": 1.6, "high": None, "kind": "open"}]})

# ---- what stands in the yards and lies in the lanes: so that the way across is a choice --------------------------------------------------

def thing(kind, id, x, z, sx, sz, high, style, solid="wall", **more):
    """A thing in a yard as the simulation has it (a block to go round, or steps to go over) and as it is drawn (a dress piece of its kind)."""
    if solid == "wall": wall(id, x - sx / 2, x + sx / 2, z - sz / 2, z + sz / 2, -0.3, high, style)
    elif solid == "slab": slab(id, x - sx / 2, x + sx / 2, z - sz / 2, z + sz / 2, -0.3, high, style)
    piece(kind, id, at=[r(x), r(z)], size=[sx, sz], y=[0, high], **more)
def woodpile(id, x, z, along="x", n=2):   # split logs stacked: two steps of 0.4, to sit behind or step up
    for k in range(n):
        dx, dz = (0.7 * k, 0) if along == "x" else (0, 0.7 * k)
        slab(f"{id}-{k}", x + dx - 0.35 - (0.6 if along == "z" else 0), x + dx + 0.35 + (0.6 if along == "z" else 0), z + dz - 0.35 - (0.6 if along == "x" else 0), z + dz + 0.35 + (0.6 if along == "x" else 0), -0.3, 0.4 * (k + 1), "wood")
    piece("woodpile", id, at=[r(x), r(z)], along=along, steps=n)
def terrace(id, x, z, sx, sz, count, broken=0):
    slab(id, x - sx / 2, x + sx / 2, z - sz / 2, z + sz / 2, -0.3, 0.4, "stone"); piece("jars", id + "-jars", at=[r(x), r(z)], size=[sx - 0.4, sz - 0.4], y=0.4, count=count, broken=broken)
    hides.append({"id": id, "house": id.split("-")[0], "kind": "jars", "at": [r(x), r(z)], "size": [sx, sz], "y": [0.4, 1.5], "from": [r(x), r(z - sz / 2 - 1.2)]})
def drift(id, x, z, sx, sz): slab(id, x - sx / 2, x + sx / 2, z - sz / 2, z + sz / 2, -0.3, 0.3, "snow"); piece("drift", id, at=[r(x), r(z)], size=[sx, sz], y=[0, 0.3])
def block(id, x0, x1, z0, z1, high, what):
    """A lane shut: a wall fallen across it and what burned there. Nobody climbs it (its face is over a step), so the way is through a house."""
    wall(id, x0, x1, z0, z1, -0.3, high, "rubble"); piece("fallenwall", id, at=[r((x0 + x1) / 2), r((z0 + z1) / 2)], size=[r(x1 - x0), r(z1 - z0)], y=[0, high], what=what)
    noise.append({"name": "rubble", "at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0 + 1.5), r(z1 - z0 + 1.5)], "loud": 1.4})
    WAYS.append({"id": id, "yard": "lane", "at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "width": 0, "kind": "shut"})

# the broad street's far side at the lane's end (x 33): what is left of a fire the soldiers sat at, burnt down. Who comes out of N1 by the breach and looks up the
# lane sees the man of the street's round cross before it, 21 m off, black against its glow on the snow (lead and lane C, 12-25). No solid: the round passes at z 7.
embers("street-n-bed", 33.3, 2.6, 0.12, [1.8, 1.1], reach=5.0, lit=0.4, reek=0.5)

# for the night after the first yard (the rest lane, 12-25): the untouched house's shoes in a row before its step, as the family left them; a ladder against
# the city's west wall inside, an arm too short; a quilt over the old man under the pavilion. Drawn only: no solid.
piece("shoes", "l1b-shoes-row", at=[20.4, 88.5], y=FLOOR + 0.01, house="l1b", pairs=5)
piece("ladder", "west-wall-ladder", at=[5.6, 79.0], size=[1.1, 0.45], y=[0, 4.6], lean="west")
piece("bedding", "r2-oldman-quilt", at=[47.6, 117.6], y=0.03)

# N1
thing("well", "n1-well", 19.2, 14.5, 1.3, 1.3, 0.8, "stone"); woodpile("n1-wood", 16.4, 22.5, "z"); thing("tree", "n1-tree", 27.5, 14.0, 0.45, 0.45, 5.0, "trunk", burnt="east")
thing("rack", "n1-rack", 21.0, 19.5, 3.2, 0.15, 1.7, "rack"); drift("n1-drift", 16.3, 12.0, 1.4, 2.6); thing("cart", "n1-cart", 27.6, 18.6, 1.3, 2.6, 1.0, "wood", burnt=True)
# N2
terrace("n2-jarterrace", 38.2, 13.0, 3.6, 2.2, 9, 4); thing("shed", "n2-shed", 43.0, 29.4, 3.4, 2.2, 1.1, "burnt", fallen=True); thing("dung", "n2-dung", 36.9, 30.2, 2.0, 1.6, 0.4, "earth", "slab")
thing("tree", "n2-tree", 44.2, 12.6, 0.5, 0.5, 6.0, "trunk", burnt="south"); woodpile("n2-wood", 44.6, 26.6, "x"); drift("n2-drift", 49.8, 13.5, 1.6, 4.0)
# N3
thing("well", "n3-well", 76.5, 22.0, 1.3, 1.3, 0.8, "stone"); terrace("n3-jarterrace", 73.6, 27.5, 3.0, 4.0, 14, 2); thing("rack", "n3-rack", 78.5, 26.0, 0.15, 3.6, 1.7, "rack"); thing("cart", "n3-cart", 79.2, 18.6, 2.6, 1.3, 1.0, "wood"); woodpile("n3-wood", 80.6, 30.4, "x")
# M1, M2, M3
thing("well", "m1-well", 26.5, 47.5, 1.3, 1.3, 0.8, "stone"); terrace("m1-jarterrace", 28.4, 52.0, 2.6, 3.2, 8); thing("rack", "m1-rack", 24.5, 54.0, 3.0, 0.15, 1.7, "rack"); woodpile("m1-wood", 16.5, 59.5, "z"); drift("m1-drift", 29.6, 45.0, 1.6, 2.4)
thing("cart", "m2-cart", 38.6, 50.0, 1.3, 2.6, 1.0, "wood", burnt=True); thing("tree", "m2-tree", 37.4, 55.4, 0.5, 0.5, 5.5, "trunk", burnt="north"); thing("shed", "m2-shed", 48.6, 55.2, 3.0, 2.4, 1.1, "burnt", fallen=True); terrace("m2-jarterrace", 40.4, 56.6, 3.0, 2.0, 7, 3)
thing("well", "m3-well", 76.0, 51.0, 1.3, 1.3, 0.8, "stone"); woodpile("m3-wood", 73.0, 56.0, "z"); thing("rack", "m3-rack", 79.0, 48.0, 0.15, 3.4, 1.7, "rack"); drift("m3-drift", 72.2, 45.2, 1.6, 3.0)
# L1, L2, L3
thing("well", "l1a-well", 27.6, 71.2, 1.3, 1.3, 0.8, "stone"); woodpile("l1a-wood", 16.4, 70.6, "z"); thing("tree", "l1b-tree", 28.2, 92.0, 0.5, 0.5, 6.0, "trunk"); thing("rack", "l1b-rack", 21.0, 91.6, 3.4, 0.15, 1.7, "rack"); terrace("l1b-jarterrace", 17.2, 93.6, 2.4, 3.0, 9)
thing("cart", "l2a-cart", 46.0, 71.4, 2.6, 1.3, 1.0, "wood"); terrace("l2a-jarterrace", 49.2, 74.4, 2.2, 3.0, 8, 1); thing("dung", "l2b-dung", 49.4, 94.6, 2.0, 2.0, 0.4, "earth", "slab"); thing("well", "l2b-well", 38.0, 92.6, 1.3, 1.3, 0.8, "stone"); drift("l2b-drift", 36.3, 89.5, 1.4, 3.6)
thing("tree", "l3a-tree", 74.6, 72.0, 0.5, 0.5, 5.5, "trunk", burnt="south"); woodpile("l3a-wood", 79.6, 80.4, "x"); thing("cart", "l3b-cart", 73.6, 93.0, 1.3, 2.6, 1.0, "wood", burnt=True); thing("well", "l3b-well", 85.0, 86.0, 1.3, 1.3, 0.8, "stone")
# R1, R2, R3
thing("rack", "r1-rack", 22.0, 108.0, 3.6, 0.15, 1.7, "rack"); terrace("r1-jarterrace", 28.6, 110.0, 2.6, 3.4, 10, 2); woodpile("r1-wood", 16.4, 105.0, "z"); thing("boat", "r1-boat", 20.0, 112.4, 4.2, 1.3, 0.6, "wood"); drift("r1-drift", 29.8, 103.0, 1.4, 2.6)
thing("tree", "r2-tree", 49.4, 104.0, 0.55, 0.55, 7.0, "trunk"); thing("tree", "r2-tree-b", 36.6, 119.4, 0.5, 0.5, 6.0, "trunk"); drift("r2-drift", 44.0, 119.9, 5.0, 1.2)
thing("well", "r3-well", 80.0, 106.0, 1.3, 1.3, 0.8, "stone"); woodpile("r3-wood", 72.2, 110.0, "z"); thing("rack", "r3-rack", 77.0, 110.0, 3.4, 0.15, 1.7, "rack")

# The grid broken. The lane under the south wall is shut east of the drain where N2's wall and a cart burned and fell: to Hamgumun from the
# west one goes through N2 (the breach, the yard, the whole house, its store's low door, which opens east of the fall) or round by the
# broad street. The lane at x 33 is shut between M1 and M2: south from the lane at z 42 one goes through a yard.
block("lane-z33-fall", 41.0, 43.2, 31.95, 36.2, 1.6, "yard wall, cart, roof timbers"); embers("lane-z33-fall-bed", 42.1, 33.8, 0.5, [1.4, 1.6], reach=3.5, lit=0.35, reek=0.6)
block("lane-x33-fall", 30.95, 35.05, 51.0, 53.0, 1.6, "two yard walls leaning on each other")
block("lane-z66-fall", 57.0, 58.6, 63.95, 68.05, 1.5, "a shop front down across the lane's mouth")   # the lane at z 66 does not open on the market street's fire

# Beyond the quarter: the glow of other burnt blocks under the pall, to the horizon (no flame seen; for the air's maker)
# (bearing: degrees from +x toward +z, the town's own; width degrees; strength 0..1)
for k, (bearing, width, strength) in enumerate(((20, 20, 0.6), (75, 25, 1.0), (110, 18, 0.5), (160, 26, 0.8), (300, 18, 0.4))):
    piece("farglow", f"farglow{k}", bearing=bearing, width=width, strength=strength)

# ---- the smoke: low between the walls, over every bed and down the wind from it (the town's wind blows to the south-east) ---------------

for l in list(lights):
    x, z = l["at"]
    smoke.append({"id": l["id"] + "-reek", "at": [r(x), r(z)], "size": [7, 7], "y": [0, 3.2], "sight": 9})                # close over the coals a man is lost at 9 m
    smoke.append({"id": l["id"] + "-drift", "at": [r(x + 7), r(z + 5)], "size": [16, 12], "y": [0.6, 3.5], "sight": 13})   # the bank it leaves down the wind
for name, (x0, x1, z0, z1) in (("lane-33", (31, 35, 8, 34)), ("lane-z33", (15, 58, 32, 36.2)), ("lane-z42", (15, 58, 40, 43)), ("lane-z66", (15, 51, 64, 68)), ("lane-z99", (15, 51, 97, 101))):
    smoke.append({"id": name, "at": [r((x0 + x1) / 2), r((z0 + z1) / 2)], "size": [r(x1 - x0), r(z1 - z0)], "y": [0.4, 3.0], "sight": 14})

def sills():
    # (lane C, 12-25: a door's sill and a low hole's is a floor to step on and not a wall. A wall stops everybody who stands lower than its top, so nobody
    # stepped from a room up to a hall; a slab of 0.43 or less is stepped on)
    import re
    n = 0
    for g in ground:
        if g["kind"] == "wall" and re.search(r"-(s|\d+s)$", g["id"]) and g["top"] <= 1.3 and g.get("bottom", 0) <= 0.01: g["kind"] = "slab"; n += 1
    return n

def write(out):
    sills()
    place = {"version": 1, "kind": "story-place", "id": "lastnight", "kit": "giwa",
             "frame": "the town's own: x east, z south, streets at y 0",
             # (how the story's space rule reads every number of this story, StorySpace: the town's plan, whose x 60 is the world's middle (the town fight's
             # shift, PY_TOWN_FIGHT at[0]: GiwaPlaceTests holds the two together) and whose z runs south)
             "plan": {"east": 60, "second": "south"},
             "measures": {"floor": FLOOR, "under": UNDER, "creep": CREEP, "wall": WALL, "room": ROOM, "door": DOOR, "low": LOW, "step": STEP, "yardwall": YARD, "eave": EAVE, "ridge": RIDGE},
             "replaces": replaces, "ground": ground, "houses": houses, "ways": WAYS, "hides": hides, "lights": lights, "smoke": smoke, "covered": covered, "noise": noise, "dress": dress}
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, "place-ground.json"), "w", encoding="utf-8", newline="\n") as f: json.dump(place, f, indent=1); f.write("\n")
    return place

if __name__ == "__main__":
    p = write(sys.argv[1] if len(sys.argv) > 1 else ".")
    kinds = {}
    for g in p["ground"]: kinds[g["kind"]] = kinds.get(g["kind"], 0) + 1
    print(len(p["ground"]), "solids", kinds, "|", len(p["houses"]), "houses", sum(len(h["openings"]) for h in p["houses"]), "openings |", len(p["ways"]), "ways through walls |", len(p["hides"]), "hides |", len(p["lights"]), "ember beds |", len(p["smoke"]), "smoke boxes")
