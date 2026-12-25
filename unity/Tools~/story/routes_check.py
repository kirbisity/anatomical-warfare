"""Proof for routes.json (Dunnottar): run  python routes_check.py [routes.json]
Checks, and exits 1 if any fails:
  1 every area can be reached from the start
  2 no state locks the player in: from every reachable state an ending can still be reached, and so can the start
  3 each of the three ways walks its written route to an ending, using only its own links and the shared ones
  4 every loop is a closed walk; every hidden or gated link has a sign and a reason; every dead end has a purpose
  5 the shortest and the longest first run, in rooms entered
A state is (area, tide, items held, flags set). Waiting anywhere turns the tide; a rest at a fire turns it too and
resets the flags the level names (meta.rest.resets_flags: the watch is relieved, the gate is shut again)."""
import json, sys
from collections import deque

path = sys.argv[1] if len(sys.argv) > 1 else __file__.replace("routes_check.py", "routes.json")
D = json.load(open(path, encoding="utf-8"))
AREAS = [a["id"] for a in D["areas"]]
AID = {a: i for i, a in enumerate(AREAS)}
ITEMS = [i for i in D["items"] if i["gates"]]
BIT = {}
for it in ITEMS: BIT[it["id"]] = len(BIT)
for f in D["flags"]: BIT[f] = len(BIT)
TIDES = D["states"]["tide"]["values"]
FIRES = {a["id"] for a in D["areas"] if a["fire"]}
REST_RESETS = D["meta"].get("rest", {}).get("resets_flags", [])
fails = []
def check(ok, text):
    print(("  ok    " if ok else "  FAIL  ") + text)
    if not ok: fails.append(text)

def has(mask, name): return mask >> BIT[name] & 1
def needs_ok(needs, tide, mask):
    if not needs: return True
    if "tide" in needs and needs["tide"] != tide: return False
    if "item" in needs and not has(mask, needs["item"]): return False
    if "flag" in needs and not has(mask, needs["flag"]): return False
    if any(not has(mask, n) for n in needs.get("items", []) + needs.get("flags", [])): return False
    if any(has(mask, n) for n in needs.get("not_flags", [])): return False
    if "any_of" in needs and not any(needs_ok(n, tide, mask) for n in needs["any_of"]): return False
    return True

def end_at(area, tide, mask):
    for e in D["ends"]:
        if area in e["at"] and needs_ok(e["needs"], tide, mask):
            u = e.get("unless")
            if u and needs_ok(u, tide, mask): continue
            return e["id"]
    return None

def moves(state, ways=None):
    """(what, next state) for every step from a state; `ways` limits the links to those ways and the shared ones."""
    area, tide, mask = state
    out = [("wait", (area, TIDES[1 - TIDES.index(tide)], mask))]
    # A rest at a fire: the tide moves on and the watch is relieved (posts filled, the gate shut again); shortcuts and what is carried stay.
    if area in FIRES:
        m = mask
        for f in REST_RESETS: m &= ~(1 << BIT[f])
        out.append(("rest", (area, TIDES[1 - TIDES.index(tide)], m)))
    for it in ITEMS:
        if area in it["at"] and not has(mask, it["id"]): out.append(("take " + it["id"], (area, tide, mask | 1 << BIT[it["id"]])))
    for ac in D["actions"]:
        if ac["at"] == area and needs_ok(ac["needs"], tide, mask) and not has(mask, ac["sets"]):
            out.append(("!" + ac["id"], (area, tide, mask | 1 << BIT[ac["sets"]])))
    for l in D["links"]:
        if ways is not None and not (set(l["ways"]) & ways): continue
        for a, b in ((l["a"], l["b"]), (l["b"], l["a"])):
            if a != area or (l.get("oneway") and a != l["a"]): continue
            if not needs_ok(l.get("needs"), tide, mask): continue
            m = mask
            if "opens_from" in l:
                if a == l["opens_from"]: m |= 1 << BIT[l["flag"]]
                elif not has(mask, l["flag"]): continue
            out.append(("go", (b, tide, m)))
    return out

START = (D["meta"]["start"], D["meta"]["start_tide"], 0)

def explore(start, ways=None):
    seen, order, q = {start: None}, [], deque([start])
    while q:
        s = q.popleft(); order.append(s)
        if end_at(*s): continue
        for what, n in moves(s, ways):
            if n not in seen: seen[n] = (s, what); q.append(n)
    return seen

def path_to(start, goal, ways=None):
    """Fewest rooms entered from `start` to a state where goal(state) holds: 0-1 search, a room entered costs 1, the rest 0."""
    dist, prev, q = {start: 0}, {start: None}, deque([start])
    while q:
        s = q.popleft()
        if goal(s):
            steps = []
            while prev[s]: steps.append((prev[s][1], s)); s = prev[s][0]
            return steps[::-1]
        if end_at(*s) and s != start: continue
        for what, n in moves(s, ways):
            c = dist[s] + (what == "go")
            if n not in dist or c < dist[n]:
                dist[n], prev[n] = c, (s, what)
                (q.append if what == "go" else q.appendleft)(n)
    return None

rooms = lambda steps: sum(1 for what, _ in steps if what == "go")
show = lambda steps: " > ".join(s[0] if what == "go" else what for what, s in steps if what != "wait")

print("Dunnottar routes: %d areas, %d links, %d loops" % (len(AREAS), len(D["links"]), len(D["loops"])))
print("1 Reach")
seen = explore(START)
reached = {s[0] for s in seen}
check(reached == set(AREAS), "every area can be reached (%d of %d)%s" % (len(reached), len(AREAS), "" if reached == set(AREAS) else ": not " + ", ".join(sorted(set(AREAS) - reached))))
ends_found = {end_at(*s) for s in seen} - {None}
check(ends_found == {e["id"] for e in D["ends"]}, "every ending can be reached: " + ", ".join(sorted(ends_found)))

print("2 No lock-in (%d reachable states)" % len(seen))
back = {}
for s in seen:
    if end_at(*s): continue
    for _, n in moves(s): back.setdefault(n, []).append(s)
def can_reach(targets):
    ok, q = set(targets), deque(targets)
    while q:
        for p in back.get(q.popleft(), []):
            if p not in ok: ok.add(p); q.append(p)
    return ok
can_end = can_reach([s for s in seen if end_at(*s)])
stuck = [s for s in seen if s not in can_end]
check(not stuck, "from every reachable state an ending can still be reached" + ("" if not stuck else ": %d stuck, e.g. %s" % (len(stuck), stuck[0])))
# The ring's doors lock again at a rest (meta.rest.relocks_doors). In this proof no door is ever remembered unlocked: a link that needs a
# thing needs it at every passing, so every state above was walked with those doors locked. What is left to show is that a key cannot be
# lost (then a locked door behind the player is never a trap), and that the rest keeps the shortcuts and shuts the gate.
ITEM_BITS = sum(1 << BIT[i["id"]] for i in ITEMS)
KEEP_BITS = sum(1 << BIT[f] for f in D["meta"]["rest"]["keeps"] if f in BIT)
lost_key = [(s, n) for s in seen for what, n in moves(s) if s[2] & ITEM_BITS & ~n[2]]
rests = [(s, n) for s in seen for what, n in moves(s) if what == "rest"]
keyed = [l for l in D["links"] if "item" in json.dumps(l.get("needs") or {})]
check(D["meta"]["rest"].get("relocks_doors") is True and not lost_key, "the ring's doors lock again at a rest and trap nobody: %d keyed doors, a thing once carried is never lost (%d moves looked at)" % (len(keyed), sum(len(moves(s)) for s in seen)))
check(rests and all(not (n[2] >> BIT[f] & 1) for _, n in rests for f in REST_RESETS) and all((s[2] & KEEP_BITS) == (n[2] & KEEP_BITS) and (s[2] & ITEM_BITS) == (n[2] & ITEM_BITS) for s, n in rests),
      "every rest (%d of them) shuts the gate again, keeps the three shortcuts and what is carried" % len(rests))
for e in D["ends"]:
    n = len(can_reach([s for s in seen if end_at(*s) == e["id"]]))
    print("        %-8s still open from %d of %d states" % (e["id"], n, len(seen)))
# The same with the endings left out (nothing stops at an ending): can a body always get back to the start's ground?
free, q, back2 = {START}, deque([START]), {}
while q:
    s = q.popleft()
    for _, n in moves(s):
        back2.setdefault(n, []).append(s)
        if n not in free: free.add(n); q.append(n)
home, q = {s for s in free if s[0] == START[0]}, deque(s for s in free if s[0] == START[0])
while q:
    for p in back2.get(q.popleft(), []):
        if p not in home: home.add(p); q.append(p)
lost = [s for s in free if s not in home]
check(not lost, "from every state (%d, endings left out) the player can walk back to the start" % len(free) + ("" if not lost else ": %d cannot, e.g. %s" % (len(lost), lost[0])))
oneway = [l for l in D["links"] if l.get("oneway")]
print("        one-way links: " + "; ".join("%s to %s" % (l["a"], l["b"]) for l in oneway))

print("3 The three ways")
way_rooms = {}
for key, way in D["ways"].items():
    allowed = {key, "core"}
    s, n, own, err = START, 0, 0, None
    for step in way["route"][1:]:
        if step.startswith("!"):
            nxt = [m for m in moves(s, allowed) if m[0] == step]
        else:
            nxt = []
            for tries in range(2):
                while True:
                    takes = [m for m in moves(s, allowed) if m[0].startswith("take")]
                    if not takes: break
                    s = takes[0][1]
                nxt = [m for m in moves(s, allowed) if m[0] == "go" and m[1][0] == step]
                if nxt: break
                s = (s[0], TIDES[1 - TIDES.index(s[1])], s[2])
        if not nxt: err = "cannot do '%s' from %s" % (step, s[0]); break
        if not step.startswith("!"):
            n += 1
            link = [l for l in D["links"] if {l["a"], l["b"]} == {s[0], step}][0]
            own += key in link["ways"]
        s = nxt[0][1]
    end = end_at(*s)
    way_rooms[key] = n
    check(err is None and end is not None, "%-14s %2d rooms, %2d on links of its own kind, ends in %s%s" % (way["name"], n, own, end, "" if not err else " (" + err + ")"))
    short = path_to(START, lambda t: end_at(*t) is not None, allowed)
    check(short is not None, "%-14s shortest by its own links: %d rooms" % ("", rooms(short) if short else -1))
shared = set.intersection(*[set(w["route"]) for w in D["ways"].values()]) - {"moor"}
print("        rooms all three written routes pass: " + ", ".join(sorted(a for a in shared if not a.startswith("!"))))

print("4 Loops, signs, dead ends")
def linked(a, b):
    return any((l["a"] == a and l["b"] == b) or (l["b"] == a and l["a"] == b and not l.get("oneway")) for l in D["links"])
for lp in D["loops"]:
    t = lp["through"]
    check(all(linked(t[i], t[(i + 1) % len(t)]) for i in range(len(t))), "loop %s %s closes (%d areas)" % (lp["id"], lp["name"], len(t)))
gated = [l for l in D["links"] if l.get("hidden") or l.get("needs") or l.get("opens_from") or l.get("oneway")]
bare = [l for l in gated if not l.get("reason") or not (l.get("sign") or l.get("label"))]
check(not bare, "all %d hidden, locked, tidal or one-way links have a sign and a reason" % len(gated) + ("" if not bare else ": not " + ", ".join(l["a"] + "-" + l["b"] for l in bare)))
deg = {a: 0 for a in AREAS}
for l in D["links"]: deg[l["a"]] += 1; deg[l["b"]] += 1
ends1 = [a for a in D["areas"] if deg[a["id"]] <= 1]
check(all(a.get("purpose") for a in D["areas"]), "every area has a purpose")
print("        dead ends (one door): " + "; ".join("%s (%s)" % (a["name"], a["purpose"]) for a in ends1))
print("        independent loops in the graph: %d" % (len(D["links"]) - len(AREAS) + 1))
men = sum(a["men"] for a in D["areas"])
check(max(a["men"] for a in D["areas"]) <= 12, "no area holds more than 12 armed men (most %d; garrison %d)" % (max(a["men"] for a in D["areas"]), men))

print("5 First runs, in rooms entered")
short = path_to(START, lambda t: end_at(*t) is not None)
print("        shortest (a player who already knows): %d rooms, ends in %s" % (rooms(short), end_at(*short[-1][1])))
print("          " + show(short))
for e in D["ends"]:
    p = path_to(START, lambda t, e=e: end_at(*t) == e["id"])
    print("        shortest to %-8s %d rooms" % (e["id"] + ":", rooms(p)))
# The longest first run: someone who looks into everything. He always walks to the nearest area he has not seen, and when he
# has seen them all he goes to the ending that is farthest from where he stands.
s, visited, total = START, {START[0]}, 0
while visited != set(AREAS):
    p = path_to(s, lambda t: t[0] not in visited)
    total += rooms(p); s = p[-1][1]; visited.add(s[0])
far = max((path_to(s, lambda t, e=e: end_at(*t) == e["id"]) for e in D["ends"]), key=lambda p: rooms(p) if p else -1)
total += rooms(far)
print("        longest (looks into every area, then the farthest ending, %s): %d rooms" % (end_at(*far[-1][1]), total))
lo, hi = D["meta"]["minutes_per_room"]
first = sorted(way_rooms.values())
print("        the three written first routes: %s rooms; at %d to %d minutes a room: %d to %d minutes; the longest: about %d to %d" % (
    ", ".join(map(str, first)), lo, hi, first[0] * lo, first[-1] * hi, total * lo, total * hi))
print("\n" + ("ALL CHECKS PASS" if not fails else "%d CHECKS FAIL" % len(fails)))
sys.exit(1 if fails else 0)
