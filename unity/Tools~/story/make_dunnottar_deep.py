"""Dunnottar, what the way down from the undercroft comes to, as place data:   python make_dunnottar_deep.py OUTDIR    writes OUTDIR/place-deep.json.
Same form and same space as make_dunnottar_place.py (kind story-place). Its rock takes the place of the ward's and the chapel's under the heights DEEP_TOP and SHAFT_TOP,
which make_dunnottar_top.py leaves out over the same plan (it imports them from here), so that no solid lies in another.
A stair of 40 m in three flights; its foot is a stair only at low water: from there a passage whose roof is under the high tide, and a sea cave of 20 by 9 with a cleft to the
sea in its south end, too narrow for a man, and a dry ledge over the high water. A man the tide has shut in waits on the ledge, as on the foot of the rock (place-sea.json)."""
import collections, json, sys
import rockcut
O = collections.OrderedDict
# the plan of it: all the rock under the kirkyard and the chapel up to DEEP_TOP, and up to SHAFT_TOP in the strip at the cliff's east brink where the stair begins
X0, X1, Z0, Z1, SHAFT_X = 180.0, 205.0, -36.5, -3.0, 201.6
DEEP_TOP, SHAFT_TOP = 37.0, 42.3

def make(out):
    G, STEPS, DRESS = [], [], []
    def slab(name, x0, x1, z0, z1, top, bottom, stone="rock"):
        if x1 - x0 < 1e-3 or z1 - z0 < 1e-3 or top - bottom < 1e-3: return
        G.append(O(kind="slab", at=[round((x0 + x1) / 2, 6), round((z0 + z1) / 2, 6)], size=[round(x1 - x0 + 1e-3, 6), round(z1 - z0 + 1e-3, 6)], yaw=0, top=round(top, 6), bottom=round(bottom, 6), id=name, stone=stone))
    def dress(**piece): DRESS.append(O(piece))
    under = rockcut.Rock(slab, STEPS, "deep-rock", X0, X1, Z0, Z1, DEEP_TOP)
    shaft = rockcut.Rock(slab, STEPS, "deep-rock", SHAFT_X, X1, Z0, Z1, SHAFT_TOP, bottom=DEEP_TOP)
    def cut(*box):
        for rock in (under, shaft): rock.cut(*box)
    def stair(name, *way):
        under.stair(name, *way, high=2.3, rise=0.23); shaft.stair(name, *way, high=2.3, rise=0.23, proof=False)
    # ---- The stair: from the undercroft's steps (39.7) south along the brink, back north beside it, and west down into the water
    A, B_, C, HEAD, TURN, FOOT = 202.8, 200.6, -10.4, 39.7, 21.9, 0.3
    LOW, W = 4.4, 1.2
    cut(SHAFT_X, A + 0.6, -10.8, -9.6, HEAD, HEAD + 2.3)
    stair("deep-stair-a", A, -10.8, A, -33.0, HEAD, TURN, W)
    cut(B_ - 0.6, A + 0.6, -34.2, -33.0, TURN, TURN + 2.4)
    stair("deep-stair-b", B_, -33.0, B_, -11.0, TURN, LOW, W)
    cut(B_ - 0.6, B_ + 0.6, -11.0, -9.8, LOW, LOW + 2.4)
    stair("deep-stair-c", B_ - 0.6, C, 194.6, C, LOW, FOOT, W)
    # ---- The passage: its roof is a metre under the high water
    CX0, CX1, CZ0, CZ1, ROOF = 183.0, 192.0, -30.0, -9.8, 7.4
    cut(CX1, 194.6, C - 0.6, C + 0.6, FOOT, 2.5)
    # ---- The cave: a floor of shingle that slopes into the water, the ledge along its east wall with rough steps, the cleft
    cut(CX0, CX1, -13.0, CZ1, FOOT, ROOF - 1.4)
    for k, y in enumerate((0.0, -0.3, -0.6, -0.9)): cut(CX0, CX1 if k == 0 else 189.6, -13.0 - 0.6 * (k + 1), -13.0 - 0.6 * k, y, ROOF - 0.6)
    cut(CX0, 189.6, CZ0, -15.4, -1.2, ROOF)
    LEDGE = 4.6
    stair("deep-ledge-steps", 190.8, -13.6, 190.8, -19.0, 0.0, LEDGE, 2.4)
    cut(189.6, CX1, CZ0 + 1.0, -19.0, LEDGE, ROOF)
    CLEFT = 186.4
    cut(CLEFT - 0.17, CLEFT + 0.17, Z0, CZ0, -1.2, 5.2)
    under.write(); shaft.write()
    # ---- What is there (drawn; nobody lives here): the block hangs over the water from a beam wedged across the roof
    dress(kind="block", id="deep-block", at=[188.8, -24.0], y=[LEDGE, ROOF - 0.3], length=3.4, axis="x")
    dress(kind="creel", id="deep-creel", at=[191.4, -21.2], y=[LEDGE], wet=True)
    dress(kind="wool", id="deep-sacks", at=[190.9, -27.2], y=[LEDGE], count=3, slit=True)
    for i, (x, z) in enumerate(((191.8, -20.2), (191.85, -22.6), (191.8, -25.4), (189.9, -28.7))): dress(kind="candle-end", id="deep-candle-%d" % (i + 1), at=[x, z], y=[LEDGE])
    dress(kind="prints", id="deep-prints", at=[190.6, -11.6], y=[FOOT], facing=0, of="patten")
    dress(kind="cleft", id="deep-cleft", at=[CLEFT, Z0], y=[-1.2, 5.2], width=0.34, cross=6.2)
    box = lambda x0, x1, z0, z1, y0=None, y1=None: O([("at", [(x0 + x1) / 2, (z0 + z1) / 2]), ("size", [x1 - x0, z1 - z0])] + ([("y", [y0, y1])] if y0 is not None else []))
    place = O(version=1, kind="story-place", id="dunnottar", slice=6,
              areas=O(deep=[box(X0, CX1 + 0.3, Z0, -8.0, -4, 12)]), ground=G,
              # (the sea reaches in: it stands in the cave and up the stair's foot as it stands outside)
              water=O(boxes=[O(box(CX0, B_ + 0.6, CZ0, CZ1), name="under the kirkyard")], ebb=O(ledges=[box(189.6, CX1, CZ0, -18.6, LEDGE - 0.4, LEDGE + 1.6)])),
              spots=[O(kind="take", id="sack", area="deep", at=[190.8, -26.4], y=LEDGE)],
              covered=[box(X0, X1, Z0, -8.0, -4, 42)],
              # (what light comes in by the cleft lies on the water; the ledge has almost none)
              lights=[O(at=[CLEFT, -29.0], reach=9, lit=0.25, y=1.5, show="sea")],
              dress=DRESS,
              proof=O(walks=[O(link="crypt-deep", tide="low", floor=42, points=[[190, -8], [197, -10.2], [A, -10.2], [A, -33.6], [B_, -33.6], [B_, C], [191.0, C], [190.8, -12.0], [190.8, -21.0]])], flights=STEPS))
    with open(out + "/place-deep.json", "w", encoding="utf-8", newline="\n") as f: json.dump(place, f, ensure_ascii=False, indent=1); f.write("\n")
    print("dunnottar deep:", len(G), "solids,", len(STEPS), "flights,", sum(s["steps"] for s in STEPS), "steps")

if __name__ == "__main__": make(sys.argv[1])
