"""The Last Night from the sixth minute to the end: the night's own data, joined to the play's by make_lastnight_place.py (`join`, called once before the files are written).
Frame as there: x east, z south, streets at y 0. Nothing here places a man because of where the player is: rounds, courses and fires are the night's.

THE CURVE (a careful run about 22 minutes; the first five are the play's own)
   5-6     the lane behind the yard      lets go: nobody, his own prints behind him
   6-7     the south wall                the gate (fire, three men) or the drain (black water, blind at its end)
   7-9     the burnt house's cellar      first peak, by waiting: warm, red at its mouth, one way out; the pair comes through the next house to it
   9-10    the lane beyond               lets go: snow slides off a roof
  10-11    the market fire               light alone: four shadows on the shop fronts, the street shut; the three ways part
  11-14    the middle                    each way its own (WAYS); the tracker first heard
  14-15    the lane before the river     lets go, shortest
  15-16.5  under the pavilion            second peak: wide, low, black, bitter cold; the torch comes in under the floor; through the gate the lane's end, and the black samurai crossing it whole
  16.5-18  the alley, the gap, the rise  NOBODY and NO SOUND, longer than is comfortable (EMPTY: no man's round, no post and no sound of the place reaches in)
  18-19.5  the bank's top                the fire on the ice, three men, boards overhead at the wall's end, himself on the skyline
  19.5-24  the ice                       300 m, nobody; the cold counts

THREE WAYS from the drain's mouth (they meet at every lane):
  wall     the foot of the town wall: all snow, no cover, a sentry's boards above; the tracker never loses him there
  houses   the cellar, under a raised hall, the jar terrace, the house nobody touched, the pavilion: the pairs' ground
  lanes    the market street's dark edge and the black samurai's lanes, timed by his step
  (roof    over L2's roof valley: not yet a way, nothing leads up to it. See ASKS.)
"""
import json, math, os

# ---- The ways, as points to be joined on the solids (a third number: the floor he stands on there) ---------------------------------------------------
DRAIN = [24.0, 41.6]          # the drain's mouth south of the wall: where the play's slow way comes out, and the three part
WARM = "the burnt house's room over its coals"          # (stands in a way for the hand-laid legs WARMROOM, there and back)
GAP = [12.0, 123.5]           # the gap to the bank, in the alley
WAYS = {
    "wall": [DRAIN, [10.05, 42.5], [10.05, 66.5], [10.05, 99.5], [10.5, 122.45], GAP],
    "houses": [DRAIN, [38.98, 44.5], WARM, [38.98, 44.5], [47.0, 52.5],                              # the cellar's yard (the cellar itself: CELLAR)
               [46.65, 61.7], [46.65, 65.0],                                      # through the south wing's store and its hatch to the lane
               [21.6, 69.5], [26.7, 73.4],                                        # the jar terrace's house, round its east end on his feet. (Under its raised hall, flat, is where
                                                                                  # he lies when the black one goes over the boards: a place to hide, not to pass. Who creeps its
                                                                                  # whole length on the frozen ground does not get up again: the daughter did not.)
               [27.15, 81.8, 0.4], [27.45, 84.05],                                # over the terrace and the low wall
               [21.3, 90.9], [21.3, 90.15, 0.28], [21.3, 89.65, 0.57], [21.3, 88.8, 0.85], [21.3, 86.9, 0.85],     # the house nobody touched, by its own stepping stones
               [21.3, 88.8, 0.85], [21.3, 89.65, 0.57], [21.3, 90.15, 0.28], [21.3, 90.9],
               [24.45, 98.0], [40.35, 102.5], [38.6, 109.6, 0.02],                 # the lane, the pavilion's gate, under its floor: its corner only, for what lies under it is ice,
               [36.2, 110.6], [34.05, 116.75], [31.05, 121.7], GAP],                 # and who creeps its whole breadth does not get up again (the daughter did not, twice)
    "lanes": [DRAIN, [48.0, 41.6], [51.9, 42.45], [52.6, 44.5], [52.95, 66.05], [40.5, 66.95], [33.0, 66.05], [33.0, 99.05], [31.65, 104.0], [31.65, 121.7], GAP],
    # (the lanes' way with the one roof that half bears in place of the lane's middle: up the fallen end from the north yard, along the valley between the two houses, down the lean-to)
    "roof": [DRAIN, [48.0, 41.6], [51.9, 42.45], [52.6, 44.5], [52.95, 66.05], [40.5, 66.95], [36.0, 79.2], [35.95, 80.7, 0.3], [39.55, 80.9, 3.2], [40.6, 81.3, 3.2], [44.7, 82.5, 3.05], [49.6, 84.15, 3.05], [49.9, 90.0],
             [33.0, 99.05], [31.65, 104.0], [31.65, 121.7], GAP],
}
# The burnt house (m2r), laid tread by tread ([x, z, floor, creeping]): the tool's walker finds these ways too (join checks the cellar's), but its ways cut the corners of the steps,
# and the body needs each tread (treads of 0.5 with rises of 0.26: it did not climb 0.35 with 0.325). From the houses' way in the yard along the yard wall past the next room's short
# stones to the flight's foot, up the flight along the veranda and onto it.
FLIGHT = [[38.98, 44.5, 0.0, 0], [43.9, 43.75, 0.0, 0], [45.7, 43.75, 0.0, 0], [45.7, 44.55, 0.0, 0], [46.25, 44.55, 0.26, 0], [46.75, 44.55, 0.52, 0], [47.25, 44.55, 0.78, 0], [48.0, 44.55, 1.04, 0],
          [48.0, 45.5, 1.3, 0]]
# The room over the coals, the one warm place before the river but the house nobody touched (25 C): who goes on creeping through the houses warms himself here first; the daughter does
# not get up again under the next hall otherwise.
WARMROOM = FLIGHT + [[47.5, 47.0, 1.3, 0], [45.75, 47.9, 1.3, 0], [44.9, 47.6, 1.3, 0]]
# The cellar, in and out again by the one way it has: over the room's floor and the cellar's lid, off the lid's edge onto the trap's top step, down its four steps and under the lid to where he rests.
CELLAR = FLIGHT + [[47.6, 46.6, 1.3, 0], [48.0, 49.25, 1.3, 0], [49.0, 49.25, 1.04, 0], [49.0, 48.75, 0.78, 0], [49.0, 48.25, 0.52, 0], [49.0, 47.75, 0.26, 0], [49.0, 47.25, 0.0, 1],
                   [47.5, 48.3, 0.0, 1]]
# From the gap on there is one ground for all: the bank under the wall, round the wall's end onto the ice, and over it. (The field has its own heights; the body finds them.)
TAIL = [[12.0, 131.0], [7.0, 136.0], [7.0, 154.0], [10.0, 168.0], [13.8, 183.0], [13.4, 188.5], [4.0, 200.0], [-10.0, 240.0], [-10.0, 400.0], [-10.0, 508.0], [-10.0, 531.0]]

# ---- Where nobody is and nothing sounds: after the pavilion (z 118 to 158, the alley, the gap, the bank's rise) --------------------------------------
EMPTY = {"z": [118.0, 158.0], "x": [-20.0, 60.0]}

# ---- What is looked at: as few as there can be ---------------------------------------------------------------------------------------------------------
LOOKS = [
    {"id": "ladder", "area": "wallfoot", "at": [6.4, 79.0], "reach": 2.0},
    {"id": "shoes", "area": "untouched", "at": [21.3, 88.3], "reach": 1.6, "y": 0.85},
    {"id": "under", "area": "hide2", "at": [46.9, 117.3], "reach": 1.6, "y": 0},
    {"id": "fires", "area": "roof", "at": [44.7, 82.5], "reach": 2.5, "y": 3.05},
]
WORDS = {
    "act.look": ("Look", "看"),
    "act.lie": ("Lie down", "躺下"),
    "area.wallfoot": ("The town wall", "城墙根"),
    "area.untouched": ("The market street", "市街"),
    "area.roof": ("The market street", "市街"),
    "look.ladder": ("A ladder against the wall, an arm's length too short. Those who tried it lie at its foot.", "墙根靠着一架梯子，短了一臂。爬过的人躺在梯子下面。"),
    "look.ladder.name": ("The ladder", "梯子"),
    "look.shoes": ("Five pairs of shoes on the step, toes to the door. The floor is warm. Nobody is in the house.", "台阶上摆着五双鞋，鞋尖朝着门。炕是热的。屋里没有人。"),
    "look.shoes.name": ("The shoes", "鞋"),
    "look.under": ("An old man under the floor, knees drawn up, a quilt round him. Frozen.", "地板下躺着一个老人，蜷着腿，裹着被子。已经冻硬了。"),
    "look.under.name": ("The old man", "老人"),
    "look.fires": ("The whole south town glows. Far over the river, a row of small fires.", "整个城南都泛着红光。江对岸很远的地方，有一排小小的火。"),
    "look.fires.name": ("The fires", "火光"),
    "card.slept.father": ("The floor was warm. He lay down on it, only until the feeling came back into his hands.", "炕是热的。他躺了下去，只想等手上有了知觉。"),
    "card.slept.daughter": ("The floor was warm. She lay down on it, only until the feeling came back into her hands.", "炕是热的。她躺了下去，只想等手上有了知觉。"),
    "card.slept.2": ("It was light when the door slid open.", "门被拉开的时候，天已经亮了。"),
    "end.slept": ("The Last Night", "最后一夜"),
}

# ---- The endings, and what leads to each ----------------------------------------------------------------------------------------------------------------
# father, daughter   over the ice to the far bank (the play's own two; their cards are the web's)
# slept              he lies down on the one warm floor of the quarter (the deed "lie", only in the house nobody touched)
ENDS = [{"id": "slept", "at": ["untouched"], "needs": {"flags": ["slept"]},
         "card": [{"say": "card.slept.father", "needs": {"flags": ["is_father"]}}, {"say": "card.slept.daughter", "needs": {"flags": ["is_daughter"]}}, {"say": "card.slept.2"}, {"say": "card.end.3"}, {"say": "card.end.5"}]}]

# ---- What this file asks of the others (printed at each making, until it is there) -------------------------------------------------------------------
ASKS = [
    "play: the cellar (hide1) is never searched ('not reached: m2r: hide1')",
]


def inside(p, z, x): return z[0] <= p[1] <= z[1] and x[0] <= p[0] <= x[1]


def join(g):
    """`g`: the generator's own names (land, ground, place, level, proof, men, searched, course, OUT...). Changes them in place; returns nothing."""
    land, place, level, proof = g["land"], g["place"], g["level"], g["proof"]
    long = g["long"]

    # -- the ways, each from the drain's mouth to the far bank
    def walked(name, points):
        legs, y, lost = [], 0.0, False
        for a, b in zip(points, points[1:]):
            if b is WARM: legs += [{"how": "walk", "points": WARMROOM}, {"how": "walk", "points": WARMROOM[::-1]}]
            if a is WARM or b is WARM: continue
            yb = b[2] if len(b) > 2 else 0.0
            w = land.way(a[:2], b[:2], land.LOW, ya=y, yb=yb, drop=1.4, near=0.6)
            if w is None or abs(w[-1][2] - yb) > 0.25:
                print("WAY %s: none from %s to %s" % (name, a, b)); lost = True; y = yb; continue
            creeps = lambda p, q: not land.floors(land.cell([(p[0] + q[0]) / 2, (p[1] + q[1]) / 2]), max(p[2], q[2]), land.MAN, 1.4)
            legs.append({"how": "creep", "points": [w[0] + [0]] + [q + [int(creeps(p, q))] for p, q in zip(w, w[1:])]})
            y = w[-1][2]
        return legs, lost

    for name, points in WAYS.items():
        legs, lost = walked(name, points)
        legs.append({"how": "walk", "points": [GAP + [0.0, 0]] + [p + [0.0, 0] for p in TAIL]})
        proof[name] = legs
        print("way %-7s %4.0f m to the gap, creeping %3.0f m of it%s; %3.0f m more to the far bank" % (name, sum(long(l["points"]) for l in legs[:-1]),
              sum(math.dist(p[:2], q[:2]) for l in legs[:-1] for p, q in zip(l["points"], l["points"][1:]) if q[3]), " (BROKEN)" if lost else "", long(legs[-1]["points"])))
    if walked("cellar in", [CELLAR[0], CELLAR[-1]])[1] or walked("cellar out", [CELLAR[-1], CELLAR[0]])[1]: raise SystemExit("the cellar has no way in and out again")
    proof["cellar"] = [{"how": "walk", "points": CELLAR}, {"how": "walk", "points": CELLAR[::-1]}]

    # -- the men: nobody in the empty stretch; the wall's two sentries where the ways need them; the dead
    men = {m["id"]: m for m in place["men"]}

    def round_of(id, points):
        way = []
        for a, b in zip(points, points[1:] + points[:1]):
            w = land.way(a, b)
            if w is None: raise SystemExit("the round %s: no way from %s to %s" % (id, a, b))
            way += [[p[0], p[1]] for p in w[:-1]]
        men[id]["patrol"], men[id]["post"] = way, [way[0][0], 0.0, way[0][1]]

    # (the third black samurai: the lane by the pavilion, past its breach, and the lane's end before its gate; he turns short of the alley)
    if "black3" in men: round_of("black3", [[33.0, 100.5], [33.0, 117.0], [33.0, 100.5], [46.0, 99.2]])
    # (the wall's walk: one over the wall way's middle, one at the wall's end over the ice)
    # (the sentry on the wall's walk, z 58 to 100: on each pass he stands 20 s above the ladder and the two who tried it, turned to the wall's foot, and listens. Below, a man knows
    # only that the steps overhead have stopped. A course of one man, as the play's black one has: a patrol cannot stand.)
    if "wall1" in men:
        men["wall1"].update(post=[3.3, 4.5, 58.0]); men["wall1"].pop("patrol", None)
        stand = {"do": "listen", "at": [3.3, 79.0], "seconds": 20, "to": [10.0, 79.0]}
        place["searches"].append({"id": "wall1", "men": ["wall1"], "after": 0, "courses": [[{"do": "pass", "at": [3.3, 58.0]}, {"do": "pass", "at": [3.3, 74.0]}, stand,
                                                                                           {"do": "pass", "at": [3.3, 100.0]}, {"do": "pass", "at": [3.3, 84.0]}, stand]]})
    if "wall2" in men: men["wall2"].update(post=[7.6, 4.3, 170.5], patrol=[[7.6, 170.5], [10.4, 181.0]])
    dead = {"preset": "pyFather", "lies": "dead", "kind": "servant", "facing": 0.0}
    place["men"] += [dict(dead, id="ladder1", area="wallfoot", post=[6.3, 0.0, 78.2], name="A man of the quarter"), dict(dead, id="ladder2", area="wallfoot", post=[7.2, 0.0, 80.1], facing=1.9, name="A man of the quarter"),
                     dict(dead, id="under1", area="hide2", post=[47.6, 0.0, 117.6], facing=3.0, name="An old man")]
    for m in place["men"]:
        at = [m["post"][0], m["post"][2]]
        for p in [at] + [q for q in m.get("patrol", [])]:
            if inside(p, **EMPTY) and m.get("lies") != "dead": raise SystemExit("%s stands or walks in the empty stretch at %s" % (m["id"], p))

    # -- the searches: the hiding place's neighbour first, then the hiding place (pair c: from its second course on); a waking begins the course anew (a rest does not stop it)
    course, searched = g["course"], g["searched"]
    orders = {"c": [["m1a", "m1b", "m3r", "m2r", "m2h"], ["m1a", "m1b", "m3r", "m2h", "m2r"], ["m1a", "m1b", "m2h", "m3r", "m2r"]], "f": [["r1", "r2", "r3"], ["r3", "r1", "r2"], ["r1", "r3", "r2"]]}
    for s in place["searches"]:
        if s["id"] in orders: s["courses"] = [course([n for n in o if n in searched]) for o in orders[s["id"]]]
        # (pair c finishes one yard before the next: the west yard first, then the burnt house of M3, then the cellar's yard; so it crosses the lane at the drain once and does not go to and fro.
        # After a waking in the cellar it begins in the west yard, next door.)
        if s["id"] == "errand": continue     # (over by the time anybody has rested)
        s["wakes"] = {"hide1": 1 if s["id"] == "c" else 0, "hide2": 0}
    # Pair c searches each of its houses once: nobody searches again the house he searched ten minutes before. Then to the fire on the market street, and there it stays, talks now and then and has its ears: a cry or a run on
    # boards that reaches it brings it back to where that came from, and then to the fire again. In a night begun again from the cellar it is next door, then in the cellar's own yard, and then gone: who lies still
    # till then sees its torch go away down the lane and hears it at the fire.
    # (up and down the burnt house's flight in its middle, as FLIGHT has the player: the way found on the cells ran a hand's breadth from its open side, and jostled there a man stepped off it and could not get up again)
    def middle(p):
        if 45.6 <= p[0] <= 47.95 and 43.95 <= p[1] <= 45.1: p[1] = 44.55
    for h in place["searched"]:
        if h["id"] != "m2r": continue
        for p in h["in"] + h["out"]: middle(p)
        # (and over the top step onto the veranda, as FLIGHT goes)
        top, over = [48.05, 44.55], [48.0, 45.75]
        i = max(k for k, s in enumerate(h["stops"]) if s["do"] == "pass" and 47.5 < s["at"][0] < 48.0 and s["at"][1] < 45.0)
        h["stops"][i]["at"] = top
        h["stops"].insert(i + 1, {"do": "pass", "at": over})
        i = min(k for k, p in enumerate(h["out"]) if 47.0 < p[0] < 48.1 and p[1] < 45.2)
        h["out"][i:i] = [over, top]
        for s in h["stops"]:
            for k in ("at", "by"):
                if k in s: middle(s[k])
    land, FIRE = g["land"], [64.0, 74.0]
    def off_to_the_fire(order):
        way = land.way(searched[order[-1]]["out"][-1], [61.6, 72.2], near=0.9, round=60)
        if way is None: raise SystemExit("pair c: no way from %s to the fire" % order[-1])
        houses = course(order)
        while not isinstance(houses[-1], str): houses.pop()     # (course closes the round with the way back to its first house: they do not go it)
        return houses + [{"do": "pass", "at": p[:2]} for p in way[1:-1]] + [{"do": "talk", "at": way[-1][:2], "by": [61.0, 73.6], "to": FIRE, "seconds": 4}]
    for s in place["searches"]:
        if s["id"] != "c": continue
        s.update(again=False, idles=[14, 34], quarter={"at": [33.5, 53.5], "size": [39.0, 25.0], "y": [-3, 6]}, courses=[off_to_the_fire([n for n in o if n in searched]) for o in orders["c"]], rested={"hide1": [off_to_the_fire(o) for o in (["m1b", "m2h", "m2r"], ["m1b", "m2r", "m2h"])]})
        s["wakes"].pop("hide1", None)
    # (from where he stands as the night begins to the first of his course, by a way: gone once)
    land, posts = g["land"], {m["id"]: m["post"] for m in place["men"]}
    for s in place["searches"]:
        for c in s["courses"]:
            if not c: continue
            to, at = searched[c[0]]["in"][0] if isinstance(c[0], str) else c[0]["at"] if isinstance(c[0], dict) else c[0], posts[s["men"][0]]
            way = land.way([at[0], at[2]], to, ya=at[1], near=0.9, round=30) if at[1] < 1 else None
            if way: c[0:0] = [{"do": "pass", "at": p[:2], "once": True} for p in way[1:-1]]

    # -- the sounds that are no man: none reaches into the empty stretch
    kept = []
    for s in place["sounds"]:
        z = s["at"][1]
        near = 0 if EMPTY["z"][0] <= z <= EMPTY["z"][1] else min(abs(z - EMPTY["z"][0]), abs(z - EMPTY["z"][1]))
        if s["kind"] == "dog": s["at"], s["reach"] = [110, 0], 100; kept.append(s); continue     # (north-east of the quarter: heard in the family's house, 92 m off; the alley's nearest corner is 128 m)
        if near < s["reach"]:
            if near < 8: print("sound %s at %s left out: it lies in the empty stretch" % (s["kind"], s["at"])); continue
            s["reach"] = round(near, 1)
        kept.append(s)
    # (the snow that slides: off the south wing's roof into the lane behind the cellar's yard; and a shutter in the house nobody touched)
    kept += [{"kind": "shutter", "at": [17.0, 87.0], "y": 1.6, "reach": 16, "every": [20, 70]}]
    place["sounds"] = kept

    # -- warm: the one floor of the quarter that last evening's fire still warms
    place["warm"].append({"at": [21.2, 87.0], "size": [9.0, 4.6], "y": [0.6, 3.0], "air": 25})      # (a heated floor: its stone is 25 to 35 C when the fire under it was fed that evening; as the play reckons a bed of coals at arm's length)
    # -- where the garrison's own feet have trodden the snow hard: no print is left (for StoryPrints, once it reads them)
    place["trodden"] = [{"at": [61.0, 71.0], "size": [20.0, 58.0], "y": [-1.5, 3.0], "name": "the market street"}, {"at": [61.0, 42.0], "size": [8.0, 6.0], "y": [-1.5, 3.0], "name": "the gate"}]

    # -- areas, in the order they are asked: the small before the wide
    mine = {"wallfoot": {"at": [10.4, 82.3], "size": [9.0, 80.0]}, "untouched": {"at": [21.2, 87.0], "size": [9.2, 4.8], "y": [0.6, 3.0]}, "roof": {"at": [44.7, 82.5], "size": [9.0, 3.2], "y": [2.6, 5.0]}}
    areas = {}
    for id, box in place["areas"].items():
        if id == "burnt": areas.update(mine)
        areas[id] = box
    place["areas"] = areas
    level["areas"] += [{"id": id, "lit": 0.0} for id in mine]
    level["links"] += [{"a": a, "b": b} for a, b in (("market", "wallfoot"), ("wallfoot", "river"), ("market", "untouched"), ("market", "roof"))]
    level["flags"] += ["slept"]
    level["actions"] = level.get("actions", []) + [{"id": "lie", "at": "untouched", "sets": "slept"}]
    level["ends"] += ENDS
    level["looks"] = level.get("looks", []) + [{"id": l["id"], "kind": "look"} for l in LOOKS]
    if "look" not in level["settings"]["context"]: level["settings"]["context"].append("look")
    place["spots"] += [dict(l, kind="look") for l in LOOKS] + [{"kind": "act", "id": "lie", "area": "untouched", "at": [21.3, 86.6], "reach": 1.4, "y": 0.85}]

    # -- the words: the web's, and these
    os.makedirs(g["OUT"], exist_ok=True)
    path = os.path.join(g["OUT"], "words.json")
    words = json.load(open(path if os.path.exists(path) else os.path.join(g["CONTENT"], "stories", "lastnight", "words.json"), encoding="utf8"))
    for key, (en, zh) in WORDS.items(): words["words"][key] = {"en": en, "zh": zh}
    with open(path, "w", encoding="utf8", newline="\n") as f: json.dump(words, f, ensure_ascii=False, indent=1); f.write("\n")
    for ask in ASKS: print("asked:", ask)
