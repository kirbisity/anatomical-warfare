"""Where a man can come to rest and not get out:   python traps.py PLACE.json [PART.json ...] [--cell 0.25] [--open]
A drawing-board check over the solids of the files given (the first has the start), in seconds. The ground is cut into cells; a man stands
on any floor or wall head with room for his body over it, walks to the next cell when its floor is within a step (0.42 m) up or down, and drops off an
edge onto whatever lies under it. From the start every standing place he can come to by walking and by drops he lives through (under DEAD m)
is found; from each of them there must be a way back to the start by walking and by drops a man would take on purpose (up to SAFE m).
What has none is a trap, listed in patches with its floor and the drop that leads into it. Water (floor under the high tide) is the sea's
own matter and left out. Doors stand shut unless --open. Not the simulation: a patch named here is a place to look at, not a proof."""
import json, sys, math, collections
args = sys.argv[1:]
cell = float(args[args.index("--cell") + 1]) if "--cell" in args else 0.25
open_doors = "--open" in args
files = [a for i, a in enumerate(args) if not a.startswith("--") and (i == 0 or args[i - 1] != "--cell")]
STEP, BODY0, BODY1, SAFE, DEAD = 0.42, 0.45, 1.7, 3.5, 9.0   # SAFE: what a man lets himself down by his hands
solids, start, tide = [], None, 0.0
for i, f in enumerate(files):
    d = json.load(open(f, encoding="utf-8"))
    if i == 0: start = d["start"]["at"]
    if "levels" in d.get("water", {}): tide = max(tide, d["water"]["levels"]["high"])
    for g in d["ground"] + ([] if open_doors else [dict(x, kind="wall", id="door " + x["link"]) for x in d.get("doors", [])]):
        yaw = g.get("yaw", 0) or 0
        solids.append(dict(kind=g["kind"], x=g["at"][0], z=g["at"][1], hu=g["size"][0] / 2, hv=g["size"][1] / 2, c=math.cos(yaw), s=math.sin(yaw),
                           bottom=g.get("bottom", 0) or 0, top=g.get("top"), frm=g.get("from"), to=g.get("to"), id=g.get("id")))
x0 = min(s["x"] - max(s["hu"], s["hv"]) for s in solids); z0 = min(s["z"] - max(s["hu"], s["hv"]) for s in solids)
x1 = max(s["x"] + max(s["hu"], s["hv"]) for s in solids); z1 = max(s["z"] + max(s["hu"], s["hv"]) for s in solids)
nx, nz = int((x1 - x0) / cell) + 1, int((z1 - z0) / cell) + 1
cells = collections.defaultdict(list)          # (i, j) -> [(bottom, top, wall)]
for s in solids:
    r = math.hypot(s["hu"], s["hv"])
    for i in range(max(0, int((s["x"] - r - x0) / cell)), min(nx, int((s["x"] + r - x0) / cell) + 2)):
        px = x0 + (i + 0.5) * cell - s["x"]
        for j in range(max(0, int((s["z"] - r - z0) / cell)), min(nz, int((s["z"] + r - z0) / cell) + 2)):
            pz = z0 + (j + 0.5) * cell - s["z"]
            u, v = px * s["c"] + pz * s["s"], -px * s["s"] + pz * s["c"]
            if abs(u) > s["hu"] or abs(v) > s["hv"]: continue
            top = s["top"] if s["kind"] != "ramp" else s["frm"] + (s["to"] - s["frm"]) * (u + s["hu"]) / (2 * s["hu"])
            cells[(i, j)].append((s["bottom"], top, s["kind"] == "wall"))
floors = {}                                    # (i, j) -> the tops a man can stand on, low to high
for key, parts in cells.items():
    tops = sorted({round(t, 3) for b, t, wall in parts})          # a wall's head is a floor too: a falling man lands on it
    stand = [y for y in tops if not any(b < y + BODY1 and t > y + 0.02 for b, t, wall in parts)]
    if stand: floors[key] = stand
def step(key, y):
    """From a floor: the walks (to a floor within a step) and the drops (onto the highest floor under the edge), four ways."""
    for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        k = (key[0] + di, key[1] + dj)
        if any(b < y + BODY1 and t > y + STEP + 0.02 for b, t, wall in cells.get(k, ())): continue      # something stands in the body there
        near = [f for f in floors.get(k, ()) if f <= y + STEP + 1e-6]
        if not near: continue
        f = max(near)
        yield (k, f), max(0.0, y - f)
si, sj = int((start[0] - x0) / cell), int((start[2] - z0) / cell)
home = ((si, sj), min(floors[(si, sj)], key=lambda f: abs(f - start[1])))
reach, drop_in, todo = {home: 0.0}, {}, collections.deque([home])
while todo:
    at = todo.popleft()
    for to, fall in step(*at):
        if fall >= DEAD or to in reach: continue
        reach[to] = fall; todo.append(to)
        if fall > STEP: drop_in[to] = (at, fall)
back = collections.defaultdict(list)
for at in reach:
    for to, fall in step(*at):
        if to in reach and fall <= SAFE: back[to].append(at)
out, todo = {home}, collections.deque([home])
while todo:
    at = todo.popleft()
    for frm in back[at]:
        if frm not in out: out.add(frm); todo.append(frm)
stuck = {n for n in reach if n not in out and n[1] > tide}
patches, seen = [], set()
for n in sorted(stuck):
    if n in seen: continue
    patch, todo = [], [n]; seen.add(n)
    while todo:
        a = todo.pop(); patch.append(a)
        for to, fall in step(*a):
            if to in stuck and to not in seen and fall <= STEP: seen.add(to); todo.append(to)
    patches.append(patch)
print("standing places: %d, with a way back: %d, wet: %d" % (len(reach), len(out), sum(1 for n in reach if n not in out and n[1] <= tide)))
for p in sorted(patches, key=lambda p: -len(p)):
    xs = [x0 + (n[0][0] + 0.5) * cell for n in p]; zs = [z0 + (n[0][1] + 0.5) * cell for n in p]; ys = [n[1] for n in p]
    ins = [drop_in[n] for n in p if n in drop_in]
    way = max(ins, key=lambda d: -d[1]) if ins else None
    print("TRAP %6.1f m2  east %.1f..%.1f  north %.1f..%.1f  floor %.1f..%.1f  %s" % (len(p) * cell * cell, min(xs), max(xs), min(zs), max(zs), min(ys), max(ys),
          "least drop in %.1f m from (%.1f, %.1f)" % (way[1], x0 + (way[0][0][0] + 0.5) * cell, z0 + (way[0][0][1] + 0.5) * cell) if way else "walked into"))
print("traps:", len(patches))
sys.exit(1 if patches else 0)
