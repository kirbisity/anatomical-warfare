"""Dunnottar's rock as one weathered mass:   python make_dunnottar_crag.py STORY_DIR OUT.bytes [--cell 0.6] [--preview OUT.npz]

The simulation walks on boxes; drawn as boxes they are boxes whatever paper they wear. Here the boxes of living rock are taken together as one solid, a field of
distance is laid round it, and the field is worn as the conglomerate wears: buttresses with clefts between them, beds that stand out and are undercut, a broken brink,
a foot that runs out into blocks and skerries. The surface of that field (surface nets) is what the game draws (Places/ScotsCrag.cs).
What is walked stays as it is walked: every place a man can come to (traps.py) keeps its floor, its walls and a clear 0.3 m round them, there the field lies just under
the boxes, which are still drawn; a box nobody can come near is not drawn any more (the list goes with the file). Run it after any of the place's other makers."""
import json, sys, os, io, contextlib, struct, math
import numpy as np
from scipy import ndimage as nd
here = os.path.dirname(os.path.abspath(__file__))
story, out = sys.argv[1], sys.argv[2]
H = float(sys.argv[sys.argv.index("--cell") + 1]) if "--cell" in sys.argv else 0.6
PARTS = ["place.json", "place-top.json", "place-sea.json", "place-palace.json", "place-deep.json"]
docs = [json.load(open(os.path.join(story, p), encoding="utf-8")) for p in PARTS]
ROCK = {"rock", "crag", "weed"}
EARTH = {"turf", "earth"}; LOOSE = {"sand", "shingle"}; GROUND = ("hill", "road", "neck", "fiddle", "moor")      # (the first part names no stone: its land by name, the rest of it is laid by masons); LOOSE = {"sand", "shingle"}
X0, X1, Z0, Z1, Y0, Y1 = -124.0, 268.0, -112.0, 116.0, -5.4, 56.0
nx, nz, ny = int((X1 - X0) / H), int((Z1 - Z0) / H), int((Y1 - Y0) / H)
xs, zs, ys = X0 + (np.arange(nx) + 0.5) * H, Z0 + (np.arange(nz) + 0.5) * H, Y0 + (np.arange(ny) + 0.5) * H
rng = np.random.default_rng(1652)

# ---- the places a man can come to: traps.py's own reach ------------------------------------------------------------------------------------------------
argv = sys.argv; sys.argv = ["traps.py"] + [os.path.join(story, p) for p in PARTS] + ["--open"]
space = {"__name__": "traps"}
with contextlib.redirect_stdout(io.StringIO()):
    try: exec(compile(open(os.path.join(here, "traps.py"), encoding="utf-8").read(), "traps.py", "exec"), space)
    except SystemExit: pass
sys.argv = argv
reach = space["reach"]; rc, rx0, rz0 = space["cell"], space["x0"], space["z0"]
feet = np.array([[rx0 + (k[0] + 0.5) * rc, y, rz0 + (k[1] + 0.5) * rc] for k, y in reach], dtype=np.float32)
print("walked cells", len(feet))

# ---- the solids in the grid ------------------------------------------------------------------------------------------------------------------------------
def box(mask, x0, x1, z0, z1, y0, y1):
    a, b = np.searchsorted(xs, [x0, x1]); c, d = np.searchsorted(zs, [z0, z1]); e, f = np.searchsorted(ys, [y0, y1])
    if b > a and d > c and f > e: mask[a:b, c:d, e:f] = True
rock = np.zeros((nx, nz, ny), bool); made = np.zeros_like(rock); loose = np.zeros_like(rock); boxes = []
# (the walls that bound the bays are straight and flat-topped to the simulation: here a ridge of the cliff running down into the sea, its back broken, higher where it joins the land)
RIDGES = ("haven-cliff", "bay-cliff", "foot-east-end"); ridges = []
for part, doc in enumerate(docs):
    for index, g in enumerate(doc["ground"]):
        stone, kind = g.get("stone"), g["kind"]
        living = stone in ROCK or (kind != "wall" and (stone in EARTH or stone is None and str(g.get("id", "")).startswith(GROUND)) and (g.get("bottom") or 0) <= 0.01)
        sx, sz = g["size"]
        if abs(g.get("yaw", 0) or 0) > 1: sx, sz = sz, sx
        x0, x1, z0, z1 = g["at"][0] - sx / 2, g["at"][0] + sx / 2, g["at"][1] - sz / 2, g["at"][1] + sz / 2
        bottom = g.get("bottom") or 0
        if bottom <= 0.01: bottom = -9
        if kind == "ramp":
            n = 24
            for k in range(n):
                a, b = k / n, (k + 1) / n; top = g["from"] + (g["to"] - g["from"]) * (a + b) / 2
                into = loose if stone in LOOSE else rock
                if abs(g.get("yaw", 0) or 0) > 1: box(into, x0, x1, z0 + (z1 - z0) * a, z0 + (z1 - z0) * b, bottom, top)
                else: box(into, x0 + (x1 - x0) * a, x0 + (x1 - x0) * b, z0, z1, bottom, top)
            continue
        if str(g.get("id", "")).startswith(RIDGES):
            ridges.append((part, index, x0, x1, z0, z1)); along = x1 - x0 > z1 - z0; n = int(max(x1 - x0, z1 - z0) / 1.0) + 1; r1 = np.random.default_rng(index)
            bumps = np.interp(np.arange(n), np.arange(0, n + 9, 9), r1.uniform(0.2, 1.0, len(np.arange(0, n + 9, 9)))) + r1.uniform(-0.12, 0.12, n)
            for t in range(n):
                # (toward the land, at north 0, high; out at sea low)
                mid0 = (x0 if along else z0) + (t + 0.5) * max(x1 - x0, z1 - z0) / n; out_at = 0.0 if along else min(1.0, max(0.0, (abs(mid0) - 22) / 62.0))
                top = max(3.9, 2.0 + 17.0 * bumps[t] * (1 - 0.72 * out_at) + 4.0 * (1 - out_at)); wide = 0.4 + 1.6 * bumps[t]
                if along: box(rock, mid0 - 0.6, mid0 + 0.6, z0 - wide * 0.5, z1 + wide * 0.5, bottom, top)
                else: box(rock, x0 - wide * 0.5, x1 + wide * 0.5, mid0 - 0.6, mid0 + 0.6, bottom, top)
            continue
        box(rock if living else loose if stone in LOOSE else made, x0, x1, z0, z1, bottom, g["top"])
        if stone in ROCK: boxes.append((part, index, x0, x1, z0, z1, max(bottom, Y0), g["top"]))
# (rooms and passages cut in the rock by joining boxes are gaps between boxes already)

# ---- how far from what is walked and from what is built --------------------------------------------------------------------------------------------------
# (where he goes: within WAYS m of the places' proven walks, and everywhere on the top, in the courts and in the rooms. Down at the foot, off the ways, the drawn rock may stand where
# a man could wade; there it is solid too: the boxes this writes, place-crag.json)
WAYS = 4.5
ways = []
for doc in docs:
    for w in doc.get("proof", {}).get("walks", []):
        pts = w["points"]
        for (ax, az), (bx, bz) in zip([q[:2] for q in pts], [q[:2] for q in pts[1:]]):
            n = max(1, int(math.hypot(bx - ax, bz - az) / 0.8)); ways += [(ax + (bx - ax) * t / n, az + (bz - az) * t / n) for t in range(n + 1)]
    for sp in doc.get("spots", []): ways.append(tuple(sp["at"][:2]))
from scipy.spatial import cKDTree
near_way = cKDTree(np.array(ways)).query(feet[:, [0, 2]])[0] < WAYS
kept = near_way | (feet[:, 1] > 17.5)
for _, _, x0, x1, z0, z1 in ridges: kept &= ~((feet[:, 0] > x0 - 0.3) & (feet[:, 0] < x1 + 0.3) & (feet[:, 2] > z0 - 0.3) & (feet[:, 2] < z1 + 0.3) & (feet[:, 1] > 6))
walls = (rock | made | loose)
def grid(pts): return ((pts[:, 0] - X0) / H).astype(int), ((pts[:, 2] - Z0) / H).astype(int), ((pts[:, 1] + 0.02 - Y0) / H)
def columns(pts, high):
    m = np.zeros_like(rock); i, k, j = grid(pts); ok = (i >= 0) & (i < nx) & (k >= 0) & (k < nz)
    for up in np.arange(0, high, H / 2):
        jj = (j + up / H).astype(int); good = ok & (jj >= 0) & (jj < ny); m[i[good], k[good], jj[good]] = True
    return m
walk = columns(feet[kept], 2.3)
def far(mask): return (nd.distance_transform_edt(~mask) * H).astype(np.float32)
def sky(full, opening=1.3):
    """The air the sky or the sea looks into: not the rooms behind a door, which are drawn in their boxes."""
    lab, n = nd.label(far(full) > opening); up = np.unique(lab[:, :, -1]); up = up[up > 0]
    return far(np.isin(lab, up)) < 2 * opening + 0.1
# (a room behind a metre of rock does not hold the cliff's face back)
fromwalk, frommade = far(walk & sky(walls)), far(made)
clear = np.minimum(fromwalk + 0.22, frommade - 0.1); keep = np.minimum(fromwalk + 0.22, frommade - 0.7)          # (his middle is never nearer a wall than 0.44 m: the rock may stand out over its box by half of that)
solid = rock
sd = far(solid) - (nd.distance_transform_edt(solid) * H).astype(np.float32)
sd += np.where(sd > 0, -0.5 * H, 0.5 * H).astype(np.float32)

# ---- the weathering --------------------------------------------------------------------------------------------------------------------------------------
def noise(fx, fz, fy, seed, warp=None):
    """Smooth noise, -1..1, of so many metres a lattice step along x, z and y."""
    r = np.random.default_rng(seed); shape = [int((X1 - X0) / fx) + 4, int((Z1 - Z0) / fz) + 4, int((Y1 - Y0) / fy) + 4]
    lat = r.uniform(-1, 1, shape).astype(np.float32); res = np.empty((nx, nz, ny), np.float32)
    gx, gz, gy = (xs - X0) / fx + 1, (zs - Z0) / fz + 1, (ys - Y0) / fy + 1
    for a in range(nx):
        cz, cy = np.meshgrid(gz, gy, indexing="ij"); cx = np.full_like(cz, gx[a])
        if warp is not None: cx = cx + warp[a] / fx; cz = cz + warp[a] * 0.7 / fz
        res[a] = nd.map_coordinates(lat, [cx, cz, cy], order=1, mode="reflect")
    return res
smooth = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))
warp = noise(19, 19, 23, 3) * 3.0
Y = ys[None, None, :].astype(np.float32); Xg = xs[:, None, None].astype(np.float32); Zg = zs[None, :, None].astype(np.float32)
# buttresses: great rounded bellies, sharp clefts between them, upright, wandering with the height; smaller ones on them
def bellies(n, sharp): return 1 - np.maximum(1 - np.abs(n) * sharp, -0.3) ** 2 * 1.3
but = 5.0 * bellies(noise(24, 24, 70, 5, warp), 1.9)
fine = 2.0 * bellies(noise(9.5, 9.5, 30, 7, warp), 2.1) + 0.6 * bellies(noise(3.7, 3.7, 9, 8, warp), 2.0)
# beds: few and unlike, each standing out at its head and undercut at its foot, broken off along the rock
bed = (Y + 0.10 * Xg + 0.06 * Zg + noise(26, 26, 16, 11) * 3.5) / 6.5
f = bed - np.floor(bed); stand = np.take(np.random.default_rng(13).uniform(0.0, 1.0, 64).astype(np.float32), np.floor(bed).astype(int) % 64)
beds = stand * smooth(0.5 + 1.3 * noise(13, 13, 40, 12)) * (1.5 * smooth(f * 1.15) - 1.9 * smooth((f - 0.88) * 9))
mid = noise(3.1, 3.1, 2.7, 17) * 0.75 + noise(1.7, 1.7, 1.5, 19) * 0.5
blocks = np.round(noise(5.3, 5.3, 4.4, 23, warp) * 1.7) * 0.6
# (the cliff leans back: it stands out further the lower it is; and the foot runs out where the sea has not carried the fallen rock off)
solid_heads = np.where(solid.any(2), ys[ny - 1 - np.argmax(solid[:, :, ::-1], axis=2)], -9.0).astype(np.float32)
crown = nd.maximum_filter(solid_heads, size=int(8 / H) | 1)[:, :, None]
lean = np.clip((crown - Y) * 0.085, 0, 3.4)
foot = 2.6 * np.exp(-np.maximum(Y - 0.5, 0) / 3.0) * (0.55 + 0.45 * noise(11, 11, 99, 29))
wear = but + fine + beds + mid + blocks + foot + lean - 1.5
room = smooth((keep - 0.15) / 4.5)
inland = np.where(sd < 0, smooth((keep - 2.0) / 4.0), 1.0)           # (only what nobody comes near is worn away from the box itself; elsewhere the rock only stands out over it)
g = np.where(wear > 0, wear * room, wear * room * smooth((keep - 2.5) / 4.0)) + 0.16
# how high the rock stands here: growth over the top of what it grows on only as a broken lip
heads = np.where(solid.any(2), ys[ny - 1 - np.argmax(solid[:, :, ::-1], axis=2)], -9.0).astype(np.float32)
# (out from the rock, as high as the rock it grows from: the nearest column's own head, its steps worn round)
index = nd.distance_transform_edt(heads < 0.6, return_distances=False, return_indices=True)
near = np.maximum(heads, heads[index[0], index[1]]); near = np.where(heads > 0.6, heads, nd.gaussian_filter(near, 1.2 / H))
tall = nd.maximum_filter(heads, size=int(5 / H) * 2 + 1)[index[0], index[1]]
lone = smooth((nd.minimum_filter(np.where(solid.any(2), keep.min(2), 99.0), size=3) - 3.0) / 5.0)      # (a top nobody walks may rise and fall by metres)
# (over a top the rock grows by a hand only, or by metres up and down where nobody walks; out from a face as the weather has it)
ix = nd.distance_transform_edt(~solid, return_distances=False, return_indices=True)
up = (np.arange(ny, dtype=np.int32)[None, None, :] - ix[2]).astype(np.float32) * H; del ix
steep = smooth((up / np.maximum(np.abs(sd) + 0.5 * H, 0.1) - 0.45) / 0.35)
ridge = lone[:, :, None] * (5.5 * noise(17, 17, 99, 31) - 1.5 + 2.2 * noise(6, 6, 99, 37))
g = g * (1 - steep) + np.minimum(g, 0.2 + np.maximum(ridge, 0)) * steep
# (a rough skin wherever there is a hand's room for it, along the ways too)
g = np.maximum(g, 0.16 + np.clip(mid + 0.4 * blocks, 0, 1.1) * smooth((keep - 0.1) / 0.9) * (1 - steep))
g = np.where((steep > 0.3) & (frommade < 4.0), np.minimum(g, 0.1), g)          # (nothing heaped against a wall's foot)
field = np.maximum(sd - g, Y - tall[:, :, None] - 0.35 - np.maximum(ridge, 0))
# (and nothing hangs further than it can be held: out by less than it rises)
for level in range(1, ny):
    held = nd.distance_transform_edt((field[:, :, level - 1] >= 0) & ~solid[:, :, level]) * H - 1.5 * H
    field[:, :, level] = np.maximum(field[:, :, level], np.where(sd[:, :, level] < 1.3, -9, held))
field = np.maximum(field, np.where(lone[:, :, None] > 0.05, Y - near[:, :, None] - ridge, -9))
# ---- fallen blocks at the foot, skerries and stacks off it -------------------------------------------------------------------------------------------------
sea = nd.distance_transform_edt(~solid[:, :, np.searchsorted(ys, 1.0)]) * H
free = keep[:, :, np.searchsorted(ys, 1.2)]
def stone(cx, cz, cy, hx, hz, hy, yaw, tilt):
    r = max(hx, hz, hy) * 1.8; a, b = np.searchsorted(xs, [cx - r, cx + r]); c, d = np.searchsorted(zs, [cz - r, cz + r]); e, f2 = np.searchsorted(ys, [cy - r, cy + r])
    if b <= a or d <= c or f2 <= e: return
    px, pz, py = np.meshgrid(xs[a:b] - cx, zs[c:d] - cz, ys[e:f2] - cy, indexing="ij")
    px, pz = px * math.cos(yaw) + pz * math.sin(yaw), -px * math.sin(yaw) + pz * math.cos(yaw); px, py = px * math.cos(tilt) + py * math.sin(tilt), -px * math.sin(tilt) + py * math.cos(tilt)
    q = np.stack([np.abs(px) / hx, np.abs(pz) / hz, np.abs(py) / hy]); dd = ((q ** 4).sum(0) ** 0.25 - 1) * min(hx, hz, hy) - 0.35 * (mid[a:b, c:d, e:f2] + fine[a:b, c:d, e:f2] + 0.5 * beds[a:b, c:d, e:f2])
    field[a:b, c:d, e:f2] = np.minimum(field[a:b, c:d, e:f2], dd)
spots = np.argwhere((sea > 1.0) & (sea < 15) & (free > 3.0))
taken = []
for n in rng.permutation(len(spots)):
    if len(taken) > 210: break
    a, b = spots[n]; d = sea[a, b]; size = rng.uniform(0.7, 2.6) * (1.3 if d < 5 else 0.9)
    if free[a, b] < size + 1.2 or any((xs[a] - t[0]) ** 2 + (zs[b] - t[1]) ** 2 < (size + t[2]) ** 2 * 0.8 for t in taken): continue
    taken.append((xs[a], zs[b], size)); stone(xs[a], zs[b], -0.5 + size * rng.uniform(-0.1, 0.55) - 0.10 * d, size * rng.uniform(0.8, 1.5), size * rng.uniform(0.7, 1.2), size * rng.uniform(0.6, 1.0), rng.uniform(0, 3.1), rng.uniform(-0.5, 0.5))
for cx, cz, r, h in [(196, 84, 5.5, 15), (204, 91, 3.6, 8), (187, 92, 3.0, 5), (255, -12, 5.0, 11), (259, 3, 3.0, 5), (120, -76, 4.6, 9), (131, -83, 3.0, 5), (110, -84, 2.4, 3.5), (232, -62, 4.5, 8)]:
    a, b = np.searchsorted(xs, cx), np.searchsorted(zs, cz)
    if a >= nx or b >= nz or free[a, b] < r + 2: print("no room for the stack at", cx, cz); continue
    stone(cx, cz, h / 2 - 3, r, r * 0.8, h / 2 + 3, rng.uniform(0, 3), rng.uniform(-0.12, 0.12))
field = np.maximum(field, 0.06 - clear)          # (the clear room round what is walked and built)
field[:, :, 0] = 1
# ---- where the drawn rock stands in a place a man could come to, off the ways ---------------------------------------------------------------------------
i, k, j = grid(feet); ok = (i >= 0) & (i < nx) & (k >= 0) & (k < nz)
hit = np.zeros(len(feet), bool)
for up in (0.6, 1.1, 1.6): hit[ok] |= field[i[ok], k[ok], np.minimum((j[ok] + up / H).astype(int), ny - 1)] < -0.15
print("walked places", len(feet), "on the ways or the top", int(kept.sum()), "the drawn rock stands in", int(hit.sum()), "of them on the ways and in the open", int((hit[ok] & kept[ok] & sky(walls)[i[ok], k[ok], np.minimum(j[ok].astype(int) + 1, ny - 1)]).sum()))
# (solid there too: posts of rock as high as a man needs to be stopped, joined into as few boxes as they make)
C = 0.75; cx0, cz0 = X0, Z0; low = {}
for n in np.nonzero(hit & ~near_way)[0]:
    c = (int((feet[n, 0] - cx0) / C), int((feet[n, 2] - cz0) / C)); low.setdefault(c, []).append(feet[n, 1])
floor_of = {c: (round(float(min(v)), 1), round(float(max(v)), 1)) for c, v in low.items() if len(v) >= 4}
wayset = {(int((x - cx0) / C) + a, int((z - cz0) / C) + b) for x, _, z in feet[near_way] for a in (-1, 0, 1) for b in (-1, 0, 1)}
cells2 = {c for c in floor_of if c not in wayset}; solids = []
while cells2:
    a, b = min(cells2); y = floor_of[(a, b)][0]; w = 1
    same = lambda c: c in cells2 and abs(floor_of[c][0] - y) < 1.5
    while same((a + w, b)): w += 1
    h = 1
    while all(same((a + q, b + h)) for q in range(w)): h += 1
    part = [(a + q, b + t) for q in range(w) for t in range(h)]; cells2 -= set(part)
    lows, highs = min(floor_of[c][0] for c in part), max(floor_of[c][1] for c in part)
    solids.append(dict(kind="wall", at=[round(float(cx0) + (a + w / 2) * C, 3), round(cz0 + (b + h / 2) * C, 3)], size=[w * C, h * C], yaw=0, top=round(float(highs) + 3.0, 2), bottom=round(float(lows) - 1.0, 2), id="crag-fallen", stone="rock"))
print("boxes of fallen rock", len(solids))
with open(os.path.join(story, "place-crag.json"), "w", encoding="utf-8", newline="\n") as fh:
    json.dump(dict(version=1, kind=docs[0]["kind"], id=docs[0]["id"], slice=7, areas={}, ground=solids, spots=[], covered=[], lights=[], dress=[]), fh, ensure_ascii=False, indent=1); fh.write("\n")
# ---- what the sky and the sea can see of it ----------------------------------------------------------------------------------------------------------------
full = (field < 0) | rock | made | loose
outdoor = sky(full)
occupied = nd.gaussian_filter(full.astype(np.float32), 2.2 / H); broad = nd.gaussian_filter(full.astype(np.float32), 5.0 / H)

# ---- the surface: a point in each cell the field crosses (surface nets) ------------------------------------------------------------------------------------
field = np.clip(field, -2, 2); inside = field < 0
c = [inside[a:nx - 1 + a, b:nz - 1 + b, d:ny - 1 + d] for a in (0, 1) for b in (0, 1) for d in (0, 1)]
s = sum(x.astype(np.int8) for x in c); cross = (s > 0) & (s < 8); idx = np.argwhere(cross); number = np.full(cross.shape, -1, np.int32); number[cross] = np.arange(len(idx))
corner = np.array([(a, b, d) for a in (0, 1) for b in (0, 1) for d in (0, 1)]); val = np.stack([field[idx[:, 0] + a, idx[:, 1] + b, idx[:, 2] + d] for a, b, d in corner], 1)
acc = np.zeros((len(idx), 3), np.float32); cnt = np.zeros(len(idx), np.float32)
for p in range(8):
    for q in range(p + 1, 8):
        if np.abs(corner[p] - corner[q]).sum() != 1: continue
        hit = (val[:, p] < 0) != (val[:, q] < 0); t = np.where(hit, val[:, p] / np.where(hit, val[:, p] - val[:, q], 1), 0)
        acc += np.where(hit[:, None], corner[p] + (corner[q] - corner[p]) * t[:, None], 0); cnt += hit
v = idx + acc / cnt[:, None]                                    # (x, z, y) in cells
boxed = nd.binary_erosion(rock, border_value=1) | made | loose
quads = []
for ax in range(3):
    sh = [nx, nz, ny]; sl0 = [slice(1, -1)] * 3; sl1 = [slice(1, -1)] * 3; sl0[ax] = slice(0, sh[ax] - 1); sl1[ax] = slice(1, sh[ax])
    a0, a1 = inside[tuple(sl0)], inside[tuple(sl1)]; e = np.argwhere(a0 != a1); first = a0[tuple(e.T)]
    base = e.copy(); o = [q for q in range(3) if q != ax]
    for q in o: base[:, q] += 1
    def at(du, dw):
        b2 = base.copy(); b2[:, o[0]] -= du; b2[:, o[1]] -= dw
        return number[np.minimum(b2[:, 0], nx - 2), np.minimum(b2[:, 1], nz - 2), np.minimum(b2[:, 2], ny - 2)]
    A, B, C, D = at(0, 0), at(1, 0), at(1, 1), at(0, 1)
    flip = first if ax != 1 else ~first
    outc = base.copy(); outc[:, ax] = e[:, ax] + first.astype(int)          # (the air side's cell)
    hidden = boxed[outc[:, 0], outc[:, 1], outc[:, 2]]           # (under a box that is drawn)
    seen = outdoor[outc[:, 0], outc[:, 1], outc[:, 2]] & (base.min(1) >= 0) & ~hidden
    Q = np.where(flip[:, None], np.stack([A, B, C, D], 1), np.stack([D, C, B, A], 1))[seen]; quads.append(Q[(Q >= 0).all(1)])
quads = np.concatenate(quads)
# (one pass of rest for the net, held to its cells, so that the facets are the rock's and not the grid's)
pos = np.stack([X0 + (v[:, 0] + 0.5) * H, Y0 + (v[:, 2] + 0.5) * H, Z0 + (v[:, 1] + 0.5) * H], 1)
used = np.unique(quads); remap = np.full(len(pos), -1, np.int64); remap[used] = np.arange(len(used)); quads = remap[quads]; pos = pos[used]; idx = idx[used]; v = v[used]
def normals(p):
    a, b, cc, d = (p[quads[:, k]] for k in range(4)); fn = np.cross(cc - a, d - b); n = np.zeros_like(p)
    for k in range(4): np.add.at(n, quads[:, k], fn)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
nrm = normals(pos)
# which way is out: the field grows outward
grad = np.stack([nd.map_coordinates(field, (v + np.eye(3)[q] * 0.8).T, order=1) - nd.map_coordinates(field, (v - np.eye(3)[q] * 0.8).T, order=1) for q in (0, 2, 1)], 1)
turned = (grad * nrm).sum(1).mean() < 0
if turned: quads = quads[:, ::-1]; nrm = -nrm
out1 = pos + nrm * 1.1; at3 = np.stack([(out1[:, 0] - X0) / H - 0.5, (out1[:, 2] - Z0) / H - 0.5, (out1[:, 1] - Y0) / H - 0.5])
shade = np.clip(1.28 - 1.25 * nd.map_coordinates(occupied, at3, order=1), 0, 1) * np.clip(1.45 - 1.1 * nd.map_coordinates(broad, at3, order=1), 0.3, 1)
brink = np.clip(1 - (nd.map_coordinates(near, [at3[0], at3[1]], order=1) - pos[:, 1]) / 5.0, 0, 1)
print("vertices", len(pos), "quads", len(quads), "turned", turned)
# ---- the boxes that are not drawn any more: nobody comes near them -----------------------------------------------------------------------------------------
# (what is stood on keeps its exact floor; the walls of a room are its boxes; every other face of the rock the mass covers)
indoor = far(columns(feet, 2.3) & ~outdoor)
i, k, j = grid(feet); ok = (i >= 0) & (i < nx) & (k >= 0) & (k < nz); stood = {}
for a, b, y in zip(i[ok], k[ok], feet[ok, 1]): stood.setdefault((a, b), []).append(y)
gone = [(part, index) for part, index, *_ in ridges]
for part, index, x0, x1, z0, z1, y0, y1 in boxes:
    if x0 < X0 or x1 > X1 or z0 < Z0 or z1 > Z1: continue
    a, b = np.searchsorted(xs, [x0 - 0.9, x1 + 0.9]); cc, d = np.searchsorted(zs, [z0 - 0.9, z1 + 0.9]); e, f2 = np.searchsorted(ys, [y0 - 0.9, y1 + 0.9])
    if b <= a or d <= cc or f2 <= e or indoor[a:b, cc:d, e:f2].min() < 0.5: continue
    if any(abs(y - y1) < 0.05 for p in range(a, b) for q in range(cc, d) if x0 - H < xs[p] < x1 + H and z0 - H < zs[q] < z1 + H for y in stood.get((p, q), ())): continue
    gone.append((part, index))
print("boxes of rock", len(boxes), "not drawn", len(gone))
# ---- the file: pieces along the rock, each with its own short indices ---------------------------------------------------------------------------------------
piece = np.floor((pos[quads].mean(1)[:, 0] - X0) / 49).astype(int) * 8 + np.floor((pos[quads].mean(1)[:, 2] - Z0) / 57.1).astype(int)
lo, hi = pos.min(0), pos.max(0)
with open(out, "wb") as fh:
    fh.write(b"CRAG"); fh.write(struct.pack("<i6f", 1, *lo, *hi)); fh.write(struct.pack("<i", len(docs))); fh.write(struct.pack("<%di" % len(docs), *[len(d["ground"]) for d in docs]))
    fh.write(struct.pack("<i", len(gone))); fh.write(np.array(gone, "<i4").reshape(-1).tobytes())
    names = np.unique(piece); fh.write(struct.pack("<i", len(names)))
    for name in names:
        q = quads[piece == name]; u, inv = np.unique(q, return_inverse=True); q = inv.reshape(q.shape); assert len(u) < 65535, len(u)
        # (each four-cornered piece cut along its shorter diagonal)
        p = pos[u]; short = np.linalg.norm(p[q[:, 0]] - p[q[:, 2]], axis=1) <= np.linalg.norm(p[q[:, 1]] - p[q[:, 3]], axis=1)
        t = np.where(short[:, None], q[:, [0, 1, 2, 0, 2, 3]], q[:, [1, 2, 3, 1, 3, 0]])
        fh.write(struct.pack("<ii", len(u), t.size)); fh.write(np.round((p - lo) / (hi - lo) * 65535).astype("<u2").tobytes())
        fh.write(np.round(nrm[u] * 127).astype("i1").tobytes()); fh.write(np.round(np.stack([shade[u], brink[u]], 1) * 255).astype("u1").tobytes()); fh.write(t.astype("<u2").tobytes())
print("file", os.path.getsize(out) // 1024, "KB,", len(names), "pieces")
if "--preview" in sys.argv: np.savez(sys.argv[sys.argv.index("--preview") + 1], pos=pos, quads=quads, shade=shade, brink=brink, gone=np.array(gone))
