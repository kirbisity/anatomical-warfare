"""How high a man's helmet stands over his crown, and what stands on it (horns, a plume, a spike), measured on the armour kits he is drawn in: Content/tables/helmetheights.json, which the
simulation reads for whoever goes under a low lintel (Physics/Intent.LowOver.cs).
    python helmet_heights.py [ASSETS]      (ASSETS: the project's Assets folder whose kits are read, by default this one; a kit it has not is left out and said)
A kit is made on a body whose crown is at its `heightM`, his feet at 0. The bowl: the highest of what covers the skull, further than 35 mm from its axis (a spike or a finial on top is no bowl). The
crest: the highest of anything of the helmet. In shares of the body's height.
Its room, for his own hands, hilt and shaft (Sim/Core/Body/HeadPiece.cs): two eggs about what of it is hard (SOFT is left out: what stands on it and what hangs as cloth or mail), each by how far it
reaches before, behind, beside, over and under the head's middle (the crown less HEAD of his height, on the body's axis). The helmet is cut in bands of BAND of his height; the `egg` holds the bands of the
common width, the `bulge` the run of bands about the widest one that stand out past WIDE times the median (a brim, a snouted visor, a sallet's tail, a flared neck guard; none: no bulge).
The sight through it is not measured here (the kits' eye slits are painted, not cut): sightAcross, sightUp, sightDown written by hand in a row of the table are kept as they stand.
Who wears which kit is read from Viewer/Armour/Kits/KitWearers.Table.cs and Viewer/Armour/Kits/KitRecipes.cs."""
import array, gzip, json, math, os, re, struct, sys
here = os.path.dirname(os.path.abspath(__file__))
own = os.path.join(here, "..", "..", "Assets")
assets = sys.argv[1] if len(sys.argv) > 1 else own
SKULL = ("helmet.bowl", "helmet.kettle", "helmet.lacquer", "helmet.plumed", "helmet.banner", "helmet.bayara", "hat.wrap")
# (a banner is broad and stands on a dome like his fellow's: the dome's height is taken from that)
DOME = {"helmet.banner": "helmet.bayara"}
SOFT = ("helmet.plume", "helmet.pennant", "helmet.crest", "helmet.aventail", "helmet.cloth", "helmet.band", "helmet.yong")
# (the Ming and Qing neck curtains hang as cloth from the bowl; a sallet's tail and a kabuto's neck guard are plate)
SOFT_IN = {"BrigandineFamily": ("helmet.nape", "helmet.lCheek", "helmet.rCheek", "helmet.lFold", "helmet.rFold")}
HEAD, BAND, WIDE = 0.055, 0.008, 1.25
kits, missing, meshes = {}, set(), {}


def room(name, parts, bowl):
    """The two eggs about the hard parts of a kit's helmet; the egg no higher than its bowl."""
    points, H = meshes[name]
    hard = [k for k in parts if k in points and k not in SOFT and k not in SOFT_IN.get(name, ())]
    at = [q for k in hard for q in points[k]]
    if not at: return {}
    cy = H * (1 - HEAD)
    bands = {}
    for q in at: bands.setdefault(int(math.floor((q[1] - cy) / (BAND * H))), []).append(q)
    wide = {i: max(math.hypot(q[0], q[2]) for q in b) for i, b in bands.items()}
    median = sorted(wide.values())[len(wide) // 2]
    top = max(wide, key=wide.get); out = set()
    if wide[top] > WIDE * median:
        for step in (1, -1):
            i = top
            while i in wide and wide[i] > WIDE * median: out.add(i); i += step
    def egg(rows):
        b = [q for i in rows for q in bands[i]]
        if not b: return None
        low, high = min(rows) * BAND * H, (max(rows) + 1) * BAND * H
        return [round(v / H, 4) for v in (max(q[0] for q in b), -min(q[0] for q in b), max(abs(q[2]) for q in b), min(high, max(q[1] for q in b) - cy + 0.004), -max(low, min(q[1] for q in b) - cy - 0.004))]
    made = {"egg": egg([i for i in bands if i not in out]) or egg(list(bands))}
    if bowl > 0: made["egg"][3] = min(made["egg"][3], round(HEAD + bowl, 4))
    if out and len(out) < len(bands): made["bulge"] = egg(sorted(out))
    return made


def measured(name):
    """Each part of a kit's helmet: how high its top is over the crown, and how high without what is slender."""
    if name in kits: return kits[name]
    path = os.path.join(assets, "Hacs/Viewer/Resources/Armour/Kits", name + ".near.kit.bytes")
    if not os.path.exists(path): missing.add(name); kits[name] = {}; return {}
    raw = gzip.open(path).read()
    n = struct.unpack("<I", raw[8:12])[0]
    h = json.loads(raw[12:12 + n])
    def read(key, kind, wide):
        a = array.array(kind); at = 12 + n + h["arrays"][key][0]
        a.frombytes(raw[at:at + h["vertices"] * wide * a.itemsize]); return a
    p, part, points = read("position", "f", 3), read("part", "B", 1), {}
    for i in range(h["vertices"]):
        k = h["parts"][part[i]]
        if k.startswith(("helmet.", "hat.")): points.setdefault(k, []).append(p[i * 3:i * 3 + 3])
    meshes[name] = (points, h["heightM"])
    H, made = h["heightM"], {}
    for k, at in points.items():
        x, z = (min(q[0] for q in at) + max(q[0] for q in at)) / 2, (min(q[2] for q in at) + max(q[2] for q in at)) / 2
        broad = [q[1] for q in at if math.hypot(q[0] - x, q[2] - z) > 0.035]
        made[k] = (round((max(q[1] for q in at) - H) / H, 4), round((max(broad) - H) / H, 4) if broad else -1)
    kits[name] = made
    return made


shelf = open(os.path.join(assets, "Hacs/Viewer/Armour/Kits/KitWearers.Table.cs"), encoding="utf8").read()
recipes = open(os.path.join(assets, "Hacs/Viewer/Armour/Kits/KitRecipes.cs"), encoding="utf8").read()
sets = {name: re.findall(r'"([^"]+)"', row) for name, row in re.findall(r'(\w+) = \{ ("[^}]*) \}', recipes)}
rows, rooms = {}, {}
to = os.path.join(own, "StreamingAssets/Content/tables/helmetheights.json")
before = json.load(open(to, encoding="utf8"))["rows"] if os.path.exists(to) else {}
for outfit, kit in re.findall(r'\{ "(\w+/[\w*]+)(?:@[\w\-]+)?", "([\w.\-]+)" \}', shelf[shelf.index("Table = new"):shelf.index("};", shelf.index("Table = new"))]):
    line = re.search(r'\{ "' + re.escape(kit) + r'", ((?:.*\n){1,2})', recipes)
    if line:
        text = line[1] if "KitRecipe {" in line[1] else line[1].split("\n")[0]
        parts = re.findall(r'"((?:helmet|hat)\.\w+)"', text) + [p for name in re.findall(r'\b([A-Z]\w+)\b', text) for p in sets.get(name, [])]
        file = "BrigandineFamily"; tops = measured(file)
    else:
        file = kit.split("-")[0]; tops = measured(file); parts = [k for k in tops if k not in kit.split("-")[1:]]
    bowl = [tops[DOME.get(k, k)][1] for k in parts if k in tops and k in SKULL]
    if not bowl: continue
    if outfit in rows: continue
    rows[outfit] = {"kit": kit, "bowl": max(0, max(bowl)), "crest": max([0] + [tops[k][0] for k in parts if k in tops])}
    key = (file, tuple(sorted(set(parts))), rows[outfit]["bowl"])
    if key not in rooms: rooms[key] = room(file, key[1], key[2])
    rows[outfit].update(rooms[key])
    rows[outfit].update({k: v for k, v in before.get(outfit, {}).items() if k.startswith("sight")})
out = {"version": 1, "source": "Tools~/armour/helmet_heights.py, measured on the armour kits",
       "note": "How far the helmet's bowl, and the highest thing on it, stand over the crown of the man in it, in shares of his height. An outfit by kind and design (*: any other design of the kind). egg, bulge: the room its hard parts take, as two eggs, each [before, behind, beside, over, under] the head's middle (the crown less 0.055 of his height, on his axis), in shares of his height. sightAcross, sightUp, sightDown: how far from straight ahead he sees through it, rad, written by hand (none: as bare-headed).", "rows": rows}
def text(v, deep=0):
    """As the game's own writer has it (Foundation/DataWrite.cs Pretty): two spaces, a list of plain things on one line."""
    if isinstance(v, dict):
        return "{\n" + ",\n".join("  " * (deep + 1) + json.dumps(k, ensure_ascii=False) + ": " + text(x, deep + 1) for k, x in v.items()) + "\n" + "  " * deep + "}"
    if isinstance(v, list):
        return "[" + ", ".join(text(x) for x in v) + "]"
    return str(int(v)) if isinstance(v, (int, float)) and float(v).is_integer() else json.dumps(v, ensure_ascii=False)


open(to, "w", encoding="utf8", newline="\n").write(text(out) + "\n")
for k, v in rows.items(): print(k, v)
print("no kit file:", sorted(missing))
