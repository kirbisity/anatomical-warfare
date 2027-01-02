"""The people of Dunnottar who stand in nobody else's file:   python make_dunnottar_people.py OUTDIR   writes OUTDIR/place-people.json, a part of the place with men and a little dress, no ground.
The picket at the fire where the night begins; the two women cutting dulse, down on the flat at the ebb and by their creels when the sea is in; the drowned soldier the coat is taken from;
the Keep's men asleep by the hearth, the smith, the groom, and the reader, who climbs to the chapel at every second bell. The grey ones harm nobody and are nobody's to fight ("servant":
of the household, remembered if harmed; "camp": the leaguer's own)."""
import json, sys, math, collections
O = collections.OrderedDict
E, N, W, S = 0.0, math.pi / 2, math.pi, -math.pi / 2
men, dress, spots = [], [], []
def man(id, area, preset, at, facing, outfit, design, name, kind=None, **more):
    m = O(id=id, area=area, preset=preset, post=[at[0], at[2], at[1]], facing=round(facing, 4))
    if kind: m["kind"] = kind
    m["outfit"] = [outfit, design]
    m["name"] = name
    m.update(more); men.append(m)
G, P, V = "dunnottarGuard", "dunnottarSoldier", "dunnottarServant"
# ---- The Black Hill: the captain between Ewan and the castle, two troopers at the fire --------------------------------------------------------------------
man("captain", "moor", G, (-143.6, 1.5, 48), math.pi - 0.55, "scotsBuff", 2, "The captain", "camp", style="armingSword")
man("trooper-1", "moor", G, (-153.7, 1.7, 48), -0.75, "scotsBuff", 0, "A trooper", "camp", style="armingSword")
man("trooper-2", "moor", G, (-153.4, -1.9, 48), 0.9, "scotsBuff", 1, "A trooper", "camp", style="armingSword")
# ---- Castle Haven: the dulse, and the man the sea gave back ---------------------------------------------------------------------------------------------------
LOW = [1, 3, 5, 7]                                            # (the ebb's bells: level.json, start_bell 6 at high water, a bell to a tide)
for i, (dry, flat, face, design, name) in enumerate([((-7.5, -33.6), (-6.0, -59.4), 2.4, 7, "Isobel"), ((-5.6, -33.9), (-3.4, -57.8), -1.9, 8, "Ailie")]):
    more = dict(hours=[O(bells=LOW, area="strand", post=[flat[0], 0.15, flat[1]], facing=face)])
    if i == 0: more["lantern"] = [6, 0.55]
    man("dulse-%d" % (i + 1), "strand", V, (dry[0], dry[1], 4.4), N + 0.4 * i, "scotsFolk", design, name, "servant", **more)
man("drowned", "strand", P, (-22.3, -34.2, 4.4), 0.7, "scotsGarrison", 9, "A drowned soldier", "servant", lies="dead")
# ---- The Keep: four off watch on straw by the hearth, heads to the wall ---------------------------------------------------------------------------------------
for i, (x, z, face, name) in enumerate([(90.15, -25.3, N, "Neil Baxter"), (91.25, -25.3, N, "Tosh Rennie"), (92.35, -25.35, N, "Wattie Croll"), (90.75, -21.3, E, "Alec Stott")]):
    man("hall-%d" % (i + 2), "keephall", P, (x, z, 49), face, "scotsPike", i % 4, name, None, style="halberd", sleeps=True)
    dress.append(O(kind="straw", id="hall-straw-%d" % (i + 1), at=[x, z], size=[0.9, 2.0] if face == N else [2.0, 0.9], y=[49, 49.05]))
# ---- Those who work at night -----------------------------------------------------------------------------------------------------------------------------------------
man("smith", "stables", V, (110.3, -31.7, 46.05), S, "scotsFolk", 5, "The smith", "servant", work=O(set="hammer", level=88, every=[14, 34], strokes=5, beat=1.05))
man("groom", "stables", V, (131.0, -30.4, 46.05), S, "scotsFolk", 4, "The groom", "servant")
man("reader", "priest", V, (172.5, -4.2, 50), W, "scotsFolk", 6, "The reader", "servant", hours=[O(bells=[0, 2, 4, 6], area="chapel", post=[182.4, 47, -8.5], facing=W)])
place = O(version=1, kind="story-place", id="dunnottar", slice=6, areas=O(), ground=[], men=men, dress=dress)
with open(sys.argv[1] + "/place-people.json", "w", encoding="utf-8", newline="\n") as f: json.dump(place, f, ensure_ascii=False, indent=1); f.write("\n")
print("dunnottar people:", len(men))
