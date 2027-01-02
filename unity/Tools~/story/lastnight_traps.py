"""The Last Night: where a man can come to and not get out again, by the same walker that finds the level's ways (make_lastnight_place.py, Ground).
    python lastnight_traps.py GROUND.json [--png OUT.png]
Every place he can come to from the bed (standing or creeping, up a step of 0.43, down a drop of 1.4) must have a way on to the gap over the bank by the same means.
It must say `traps: 0`. Each trap is printed as a patch: its middle, its floor, how many cells. And every place the night sends him to (the hiding places he rests in, what he looks at)
must be among the places he comes to: `not reached: 0`."""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
GEN = os.path.join(HERE, "make_lastnight_place.py")
png = sys.argv[sys.argv.index("--png") + 1] if "--png" in sys.argv else None
src = open(GEN, encoding="utf8").read()
ns = {"__file__": GEN, "__name__": "gen"}
sys.argv = [GEN, sys.argv[1]]
exec(compile(src[:src.index("def flat(way)")], GEN, "exec"), ns)      # (the generator as far as its ground: nothing is written)
land = ns["land"]
HIGH, DROP = land.LOW, 1.4
START, GOAL = ([20.75, 28.7], 0.85), ([12.0, 123.5], 0.0)


def nexts(n):
    for di in (-1, 0, 1):
        for dj in (-1, 0, 1):
            if not di and not dj: continue
            k = (n[0] + di, n[1] + dj)
            if not (0 <= k[0] < land.nx and 0 <= k[1] < land.nz): continue
            if di and dj and not (land.floors((n[0] + di, n[1]), n[2], HIGH, DROP) and land.floors((n[0], n[1] + dj), n[2], HIGH, DROP)): continue
            for t in land.floors(k, n[2], HIGH, DROP): yield (k[0], k[1], t)


start, goal = land.near(START[0], START[1], HIGH), land.near(GOAL[0], GOAL[1], HIGH)
seen, todo, back = {start}, [start], {}
while todo:
    n = todo.pop()
    for m in nexts(n):
        back.setdefault(m, []).append(n)
        if m not in seen: seen.add(m); todo.append(m)
if goal not in seen: raise SystemExit("traps: the gap is not reached from the bed at all")
out, todo = {goal}, [goal]
while todo:
    n = todo.pop()
    for m in back.get(n, ()):
        if m not in out: out.add(m); todo.append(m)
stuck = seen - out
# (patches of trapped cells that touch)
patches, at = [], {}
for n in stuck: at.setdefault(n[:2], []).append(n)
left = set(stuck)
while left:
    first = left.pop()
    patch, todo = [first], [first]
    while todo:
        n = todo.pop()
        for di in (-1, 0, 1):
            for dj in (-1, 0, 1):
                for m in at.get((n[0] + di, n[1] + dj), ()):
                    if m in left: left.discard(m); patch.append(m); todo.append(m)
    patches.append(patch)
print("reached from the bed: %d places; out again to the gap: %d" % (len(seen), len(out & seen)))
for patch in sorted(patches, key=len, reverse=True):
    if len(patch) < 3: continue
    x = sum(land.at(n[:2])[0] for n in patch) / len(patch); z = sum(land.at(n[:2])[1] for n in patch) / len(patch)
    print("TRAP at %.1f, %.1f floor %.2f: %d cells (%.1f m2)" % (x, z, min(n[2] for n in patch), len(patch), len(patch) * land.CELL ** 2))
print("traps:", len([p for p in patches if len(p) >= 3]))
sys.path.insert(0, HERE)
import lastnight_rest
wanted = [(h["id"], h["at"], h["y"][0]) for h in ns["ground"]["hides"] if h.get("rest")] + [("look " + l["id"], l["at"], l.get("y", 0.0)) for l in lastnight_rest.LOOKS]
missed = []
for id, at, y in wanted:
    n = land.near(at, y, HIGH, 1.6)
    if n is None or abs(n[2] - y) > 0.3 or n not in seen: missed.append(id); print("NOT REACHED: %s at %s, floor %s" % (id, at, y))
print("not reached:", len(missed))
if png:
    from PIL import Image
    img = Image.new("RGB", (land.nx, land.nz), (12, 12, 14))
    px = img.load()
    for n in seen: px[n[0], n[1]] = (70, 70, 80)
    for n in stuck: px[n[0], n[1]] = (255, 60, 40)
    img.save(png)
