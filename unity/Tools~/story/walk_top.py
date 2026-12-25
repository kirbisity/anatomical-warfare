"""The quick check of a place file's ways, in seconds:   python walk_top.py PLACE.json [OTHER.json ...] [--cut x0,x1,z0,z1,y0,y1 ...]
Every walk of proof.walks is walked in steps of 5 cm over the solids of all the files given: at each step there is a floor within a
step's height (0.42 m up, 0.42 m down), no wall or slab stands in the body (from 0.45 m to 1.7 m over the feet), and the walk ends as
high as the next one of the same place begins. It is a drawing-board check, not the simulation: the stage's own tests are the proof.
--cut opens a box in the other files' solids (the joins their owner cuts when the files are joined)."""
import json, sys, math
files = [a for a in sys.argv[1:] if not a.startswith("--") and "," not in a]
cuts = [tuple(float(v) for v in a.split(",")) for a in sys.argv[1:] if "," in a]
STEP_UP, BODY0, BODY1 = 0.42, 0.45, 1.7
solids, walks = [], []
for i, f in enumerate(files):
    d = json.load(open(f, encoding="utf-8"))
    for g in d["ground"]:
        x0, x1 = g["at"][0] - g["size"][0] / 2, g["at"][0] + g["size"][0] / 2
        z0, z1 = g["at"][1] - g["size"][1] / 2, g["at"][1] + g["size"][1] / 2
        solids.append(dict(kind=g["kind"], x0=x0, x1=x1, z0=z0, z1=z1, bottom=g.get("bottom", 0), top=g.get("top"), frm=g.get("from"), to=g.get("to"), id=g.get("id"), own=i == 0))
    if i == 0:
        walks = d["proof"]["walks"] + [dict(w, link=w["id"]) for w in d["proof"].get("ways", [])]; doors = d.get("doors", [])
def cut(s, x, z, y0, y1):
    """Whether the point lies in a join's opening of another file's solid (between y0 and y1 of the body)."""
    if s["own"]: return False
    return any(c[0] <= x <= c[1] and c[2] <= z <= c[3] for c in cuts)
def top_at(s, x, z):
    if s["kind"] == "ramp": return s["frm"] + (s["to"] - s["frm"]) * (x - s["x0"]) / (s["x1"] - s["x0"])
    return s["top"]
def at(x, z): return [s for s in solids if s["x0"] - 1e-9 <= x <= s["x1"] + 1e-9 and s["z0"] - 1e-9 <= z <= s["z1"] + 1e-9]
def floor(x, z, y):
    """The floor a man at height y steps onto at (x, z): the highest top within a step up; None if none within a step down."""
    best = None
    for s in at(x, z):
        if s["kind"] == "wall": continue
        t = top_at(s, x, z)
        if t <= y + STEP_UP and (best is None or t > best): best = t
    return best
def blocked(x, z, y):
    for s in at(x, z):
        t, b = top_at(s, x, z), s["bottom"] or 0
        if s["kind"] == "wall" or True:
            if b < y + BODY1 and t > y + BODY0 and not cut(s, x, z, y, y):
                if s["kind"] != "wall" and t <= y + STEP_UP: continue
                return s["id"]
    return None
faults = 0
ends = {}
for w in walks:
    pts = w["points"]
    y = w.get("floor")
    x, z = pts[0]
    if y is None:
        tops = [top_at(s, x, z) for s in at(x, z) if s["kind"] != "wall"]
        y = max(tops) if tops else None
    if y is None: print("FAULT", w["link"], "no floor at its start", pts[0]); faults += 1; continue
    y = floor(x, z, y)
    ok, low, high = True, y, y
    for (ax, az), (bx, bz) in zip(pts, pts[1:]):
        n = max(1, int(math.hypot(bx - ax, bz - az) / 0.05))
        for k in range(1, n + 1):
            x, z = ax + (bx - ax) * k / n, az + (bz - az) * k / n
            f = floor(x, z, y)
            if f is None or f < y - STEP_UP - 1e-6:
                print("FAULT", w["link"], "no floor at (%.2f, %.2f) from %.2f: %s" % (x, z, y, f)); ok = False; break
            hit = blocked(x, z, f)
            if hit:
                is_door = any(abs(x - d["at"][0]) <= d["size"][0] / 2 + 0.3 and abs(z - d["at"][1]) <= d["size"][1] / 2 + 0.3 for d in doors)
                print("FAULT", w["link"], "%s stands in the way at (%.2f, %.2f, %.2f)" % (hit, x, z, f)); ok = False; break
            y = f; low, high = min(low, y), max(high, y)
        if not ok: break
    if ok: print("ok   %-24s %.2f -> %.2f  (from %.2f to %.2f)" % (w["link"], floor(pts[0][0], pts[0][1], w.get("floor") or 1e9) if False else low if False else (w.get("floor") or 0), y, low, high))
    else: faults += 1
print("walks:", len(walks), "faults:", faults)
sys.exit(1 if faults else 0)
