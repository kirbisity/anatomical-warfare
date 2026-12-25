"""How high a man's helmet stands over his crown, and what stands on it (horns, a plume, a spike), measured on the armour kits he is drawn in: Content/tables/helmetheights.json, which the
simulation reads for whoever goes under a low lintel (Physics/Intent.LowOver.cs).
    python helmet_heights.py [ASSETS]      (ASSETS: the project's Assets folder whose kits are read, by default this one; a kit it has not is left out and said)
A kit is made on a body whose crown is at its `heightM`, his feet at 0. The bowl: the highest of what covers the skull, further than 35 mm from its axis (a spike or a finial on top is no bowl). The
crest: the highest of anything of the helmet. In shares of the body's height. Who wears which kit is read from Viewer/Render/KitShelf.cs and Viewer/Armour/Kits/KitRecipes.cs."""
import array, gzip, json, math, os, re, struct, sys
here = os.path.dirname(os.path.abspath(__file__))
own = os.path.join(here, "..", "..", "Assets")
assets = sys.argv[1] if len(sys.argv) > 1 else own
SKULL = ("helmet.bowl", "helmet.kettle", "helmet.lacquer", "helmet.plumed", "helmet.banner", "helmet.bayara", "hat.wrap")
# (a banner is broad and stands on a dome like his fellow's: the dome's height is taken from that)
DOME = {"helmet.banner": "helmet.bayara"}
kits, missing = {}, set()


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
    H, made = h["heightM"], {}
    for k, at in points.items():
        x, z = (min(q[0] for q in at) + max(q[0] for q in at)) / 2, (min(q[2] for q in at) + max(q[2] for q in at)) / 2
        broad = [q[1] for q in at if math.hypot(q[0] - x, q[2] - z) > 0.035]
        made[k] = (round((max(q[1] for q in at) - H) / H, 4), round((max(broad) - H) / H, 4) if broad else -1)
    kits[name] = made
    return made


shelf = open(os.path.join(assets, "Hacs/Viewer/Render/KitShelf.cs"), encoding="utf8").read()
recipes = open(os.path.join(assets, "Hacs/Viewer/Armour/Kits/KitRecipes.cs"), encoding="utf8").read()
sets = {name: re.findall(r'"([^"]+)"', row) for name, row in re.findall(r'(\w+) = \{ ("[^}]*) \}', recipes)}
rows = {}
for outfit, kit in re.findall(r'\{ "(\w+/[\w*]+)(?:@[\w\-]+)?", "([\w.\-]+)" \}', shelf[shelf.index("Wearers = new"):shelf.index("Womens")]):
    line = re.search(r'\{ "' + re.escape(kit) + r'", ((?:.*\n){1,2})', recipes)
    if line:
        text = line[1] if "KitRecipe {" in line[1] else line[1].split("\n")[0]
        parts = re.findall(r'"((?:helmet|hat)\.\w+)"', text) + [p for name in re.findall(r'\b([A-Z]\w+)\b', text) for p in sets.get(name, [])]
        tops = measured("BrigandineFamily")
    else:
        tops = measured(kit.split("-")[0]); parts = [k for k in tops if k not in kit.split("-")[1:]]
    bowl = [tops[DOME.get(k, k)][1] for k in parts if k in tops and k in SKULL]
    if not bowl: continue
    rows.setdefault(outfit, {"kit": kit, "bowl": max(0, max(bowl)), "crest": max([0] + [tops[k][0] for k in parts if k in tops])})
out = {"version": 1, "source": "Tools~/armour/helmet_heights.py, measured on the armour kits",
       "note": "How far the helmet's bowl, and the highest thing on it, stand over the crown of the man in it, in shares of his height. An outfit by kind and design (*: any other design of the kind).", "rows": rows}
to = os.path.join(own, "StreamingAssets/Content/tables/helmetheights.json")
open(to, "w", encoding="utf8", newline="\n").write(json.dumps(out, indent=1, ensure_ascii=False) + "\n")
for k, v in rows.items(): print(k, v)
print("no kit file:", sorted(missing))
