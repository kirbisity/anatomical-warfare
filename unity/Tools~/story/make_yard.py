"""The story module's small test yard:  python make_yard.py OUTDIR   writes level.json, words.json and place.json.
Four areas on flat ground: a dark lane (start, a fire), a lit court (a fire, the key), a lodge behind a locked door, and a ford behind a
bar and a tide. Twelve men. Every kind of thing the module does is here once."""
import json, sys, collections
O = collections.OrderedDict
out = sys.argv[1]
level = O(version=1, kind="story-level", id="yard", source="tools/make_yard.py")
level["settings"] = O(world="test", endings_right=["out"], dead_stay_dead=False, stay_dead=["captain"], rest_resets=["gate_up"], rest_relocks=True,
                      death_returns_to="last_fire", rest_moves=["bell", "tide"], start="lane", start_tide="high", bells=8, start_bell=0, rest_bells=1,
                      tide_every=1, men_most=12, context=["act", "take", "open", "rest", "wait"])
level["tides"] = ["low", "high"]
level["minds"] = O(search=6, lose=2, coat=O(item="coat", close=3, lit=0.5), bowl=O(item="bowl"), helmet=O(cone=50, range=7, freed="thing_free"))
level["items"] = [O(id="key", at=["court"], gates=True), O(id="coat", at=["lane"], gates=False), O(id="bowl", at=["court"], gates=False)]
level["flags"] = ["bar_off", "bell_rung", "gate_up", "thing_free", "seen_lodge"]
level["actions"] = [O(id="ring_bell", at="lodge", needs={}, sets="bell_rung"), O(id="raise", at="court", needs={}, sets="gate_up"),
                    O(id="unlock_thing", at="lodge", needs={"items": ["key"]}, sets="thing_free")]
level["ends"] = [O(id="out", at=["lane"], needs={"flags": ["bell_rung"]})]
level["triggers"] = [O(id="lodge", enter="lodge", once=True, sets=["seen_lodge"], say="say.lodge"), O(id="ford", enter="ford", once=False, say="say.ford")]
level["ways"] = O(door=O(route=["lane", "court", "lodge", "!ring_bell", "court", "lane"]), water=O(route=["lane", "court", "lodge", "!ring_bell", "ford", "lane"]))
level["loops"] = [O(id="Y1", through=["lane", "court", "lodge", "ford"])]
level["areas"] = [O(id="ford", lit=0.1, men=0, fire=False), O(id="lane", lit=0.05, men=0, fire=True), O(id="court", lit=0.6, men=8, fire=True), O(id="lodge", lit=0.5, men=4, fire=False)]
level["links"] = [O(a="lane", b="court", ways=["core"], kind="path"),
                  O(a="court", b="lodge", ways=["door", "water"], kind="door", needs={"item": "key"}),
                  O(a="lodge", b="ford", ways=["water"], kind="door", opens_from="lodge", flag="bar_off"),
                  O(a="lane", b="ford", ways=["water"], kind="wade", needs={"tide": "low"})]
W = O()
def w(k, en, zh): W[k] = O(en=en, zh=zh)
w("area.ford", "The Ford", "浅滩"); w("area.lane", "The Lane", "小巷"); w("area.court", "The Court", "庭院"); w("area.lodge", "The Lodge", "门房")
w("item.key", "A key", "一把钥匙"); w("item.coat", "A coat", "一件外衣"); w("item.bowl", "A bowl", "一只碗")
w("act.ring_bell", "Ring the bell.", "敲钟。"); w("act.raise", "Raise the gate.", "升起闸门。"); w("act.unlock_thing", "Turn the key in the iron.", "把钥匙插进铁具里转动。")
w("act.take", "Take", "拿取"); w("act.open", "Open", "打开"); w("act.rest", "Rest", "歇息"); w("act.wait", "Wait for the tide", "等潮水")
w("end.out", "Out", "出去"); w("say.lodge", "A bell hangs here.", "这里挂着一口钟。"); w("say.ford", "Wet to the knee.", "水没到膝盖。")
w("say.rest", "You sit by the fire. A bell goes by; the watch is relieved.", "你在火边坐下。一声钟过去，岗哨换了班。"); w("say.death", "You wake by the last fire.", "你在上一堆火旁醒来。")
w("say.locked", "It does not open from this side.", "从这一侧打不开。")
w("door.court-lodge", "locked: the key", "锁着：要钥匙"); w("sign.court-lodge", "a keyhole worn bright", "磨亮的锁孔")
w("door.lodge-ford", "barred inside", "里面上闩"); w("sign.lodge-ford", "a bar on the lodge side only", "门闩只在门房这一侧")
w("door.lane-ford", "low water", "低潮"); w("sign.lane-ford", "a weed line on the wall", "墙上的海藻线")
place = O(version=1, kind="story-place", id="yard", sea=-8, start=O(at=[-26, 0, 0], facing=0))
place["areas"] = O(ford=O(at=[0, 16], size=[80, 8]), lane=O(at=[-25, 0], size=[30, 40]), court=O(at=[0, 0], size=[20, 40]), lodge=O(at=[20, -4], size=[20, 32]))
def wall(x, z, sx, sz, top=2.6): return O(kind="wall", at=[x, z], size=[sx, sz], yaw=0, bottom=0, top=top)
place["ground"] = [O(kind="slab", at=[0, 0], size=[84, 44], yaw=0, top=0, bottom=-1, id="ground"),
                   wall(10, -10.5, 0.4, 19), wall(10, 6.5, 0.4, 11),          # court | lodge, a door at z 0
                   wall(30, -4, 0.4, 32),                                      # the lodge's far wall
                   wall(14.5, 12, 9, 0.4), wall(25.5, 12, 9, 0.4),             # lodge | ford, a door at x 20
                   wall(-33.5, 12, 13, 0.4), wall(-6.5, 12, 33, 0.4)]          # lane and court | ford, the wading place at x -25
place["doors"] = [O(link="court-lodge", at=[10, 0], size=[0.4, 2], top=2.4), O(link="lodge-ford", at=[20, 12], size=[2, 0.4], top=2.4),
                  O(link="lane-ford", at=[-25, 12], size=[4, 0.4], top=1.6)]
place["spots"] = [O(kind="take", id="key", area="court", at=[3, 3]), O(kind="take", id="coat", area="lane", at=[-30, -5]), O(kind="take", id="bowl", area="court", at=[-3, 6]),
                  O(kind="act", id="ring_bell", at=[25, -10]), O(kind="act", id="raise", at=[0, -10]), O(kind="act", id="unlock_thing", at=[27, 8]),
                  O(kind="rest", id="court", at=[0, -6]), O(kind="rest", id="lane", at=[-35, 0]),
                  O(kind="open", id="court-lodge", area="court", at=[9, 0]), O(kind="open", id="lodge-ford", area="lodge", at=[20, 11])]
place["lights"] = [O(at=[0, 0], reach=12, lit=1)]
men = []
def man(i, preset, x, z, facing=3.14159, kind=None, patrol=None, area="court"):
    m = O(id=i, area=area, preset=preset, post=[x, 0, z], facing=facing)
    if kind: m["kind"] = kind
    if patrol: m["patrol"] = patrol
    men.append(m)
man("g1", "dunnottarGuard", 0, 0)                      # under the torch, facing the lane
man("g2", "dunnottarGuard", 5, -14, facing=0)          # back to the lane
man("g3", "dunnottarSoldier", 6, 15 - 6)               # by the wall
man("g4", "dunnottarSoldier", -4, -16, patrol=[[-4, -16], [4, -16]])
man("g5", "dunnottarGuard", 8, -4)
man("g6", "dunnottarSoldier", 7, 5)
man("cook", "dunnottarServant", -6, 9, kind="servant")
man("g7", "dunnottarSoldier", 2, -18)
man("captain", "dunnottarGuard", 22, -14, area="lodge")
man("g8", "dunnottarSoldier", 27, -2, area="lodge")
man("g9", "dunnottarSoldier", 14, -16, area="lodge")
man("thing", "noname", 27, 9.5, facing=3.14159, kind="thing", area="lodge")
place["men"] = men
def dump(name, obj):
    with open(out + "/" + name, "w", encoding="utf-8", newline="\n") as f:
        json.dump(obj, f, ensure_ascii=False, indent=2); f.write("\n")
dump("level.json", level); dump("words.json", O(version=1, kind="story-words", id="yard", words=W)); dump("place.json", place)
print("yard:", len(men), "men")
