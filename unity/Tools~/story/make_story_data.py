"""routes.json (the design's graph) -> the story module's own files, in the content pack's shape:
   python make_story_data.py routes.json OUTDIR      writes OUTDIR/level.json and OUTDIR/words.json
The level's defaults (which world, what a death does, what a rest moves) are settings of this data, not rules in the code."""
import json, sys, collections, os
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dunnottar_looks
src, out = sys.argv[1], sys.argv[2]
D = json.load(open(src, encoding="utf-8"), object_pairs_hook=collections.OrderedDict)

LIT = dict(moor=0.35, strand=0.1, northbay=0.1, fiddle=0.6, gate=0.1, benholm=0.15, lionden=0.0, pends=0.05, masonstair=0.0, ward=0.3,
           keeproof=0.25, keephall=0.7, keepcellar=0.2, stables=0.6, wallwalk=0.1, priest=0.3, graveyard=0.1, chapel=0.5, green=0.4,
           watergate=0.5, postern=0.1, cliffpath=0.05, cave=0.4, seagate=0.25, eastcliff=0.25, quad=0.4, lodgings=0.1, gallery=0.6,
           silver=0.6, kitchen=0.7, greatchamber=0.9, roofs=0.25, eastrange=0.5, litroom=0.6, whigs=0.3, lowvault=0.0, drain=0.0,
           sump=0.2, crypt=0.3, deep=0.3)
ZH_ITEM = {"coat": "溺死逃兵的外衣和软帽", "ring": "军士的钥匙环", "bowl": "夜碗", "sack": "割开的羊毛袋"}
# What a thing is, told when it is taken and under its name in the pause: what a man can know of it with it in his hand, in two lines of the screen (routes.json has the design's fuller note).
WHY = {
 "coat": ("A drowned man's hodden grey and blue bonnet. At a walk, with no light and steel put up, the watch takes its wearer for one of its own, until he is close under a lamp.",
          "溺死者的灰呢外衣和蓝软帽。缓步而行，不举火，刀剑入鞘，守军便当穿它的人是自己人，直到他走到灯下近前。"),
 "ring": ("The Sergeant's keys: the Long Cellar's, the King's Chamber's, and one small key that fits no door.", "军士的钥匙：长窖的，国王寝室的，还有一把小钥匙，哪扇门也不配。"),
 "bowl": ("The bowl that goes down at the feeding bell. The man in the Hole does not rise for a bare head, the bowl and no steel in the hand.", "喂食钟响时端下去的碗。坑里的人，不会为一个光着头、端着碗、手中无铁的人起身。"),
 "sack": ("A wool sack, slit. The Honours came into Dunnottar in such sacks. Its grease still holds the print of a crown's arches.", "一只割开的羊毛袋。王权之器就是藏在这样的袋里进的邓诺特。油脂上还留着王冠拱梁的印子。")}
ZH_ACT = {"let_out": "放他们出去。", "windlass": "在门房的绞盘上升起吊闸。", "kill": "杀死戴铁口枷的人。", "free": "把小钥匙插进铁口枷的锁里转动。",
          "leave_branks": "锁上空的铁口枷，照原样留在稻草里。"}
ZH_LABEL = {"portcullis: coat, or raised inside": "吊闸：穿外衣，或从里面升起", "bricked arch: falls in from the stair side": "砖封的拱门：从楼梯一侧推倒",
            "yett: barred inside": "铁栅门：里面上闩", "low water": "低潮", "ring": "钥匙环", "trap: bolted above": "活板门：上面闩着",
            "the privy chute, down only": "茅厕滑道，只能下"}
ZH_SIGN = {
 "moor-northbay": "北坡上一条连羊都不走的小径，卵石滩上一道龙骨拖出的沟。",
 "moor-strand": "采海藻人的小路，下面有她们的灯笼。",
 "fiddle-gate": "钟响换岗时，小门为接班的人打开。",
 "fiddle-lionden": "门楼的枪眼看不到自己的脚下；枪眼下面有一道石棱，被喂狮子的人踩得发亮。",
 "lionden-gate": "饲养人的小门，在吊闸后面。",
 "lionden-masonstair": "每一根骨头上都落着灰，只有一块石板没有，那里有风。",
 "masonstair-keepcellar": "从地窖看，是一道砖封的拱门，烛火朝它歪着；从楼梯看，旧石上砌着新砖，灰缝从未勾过。",
 "wallwalk-chapel": "钟亭的梯子。",
 "gallery-roofs": "一扇角楼的门，烛烟被吸进门缝下。",
 "roofs-litroom": "唯一亮着灯的那扇窗。",
 "kitchen-greatchamber": "仆役楼梯，齐手高处一片油腻。",
 "watergate-postern": "一根门闩，只在宫殿这一侧被磨得光滑。",
 "cliffpath-cave": "台阶中间踩出了凹陷。",
 "northbay-cave": "海藻线和湿石头标出水能退多远；洞里的粉笔记号把潮水和钟点一一对上。",
 "cave-seagate": "一道褐色的污迹，从亮灯的窗沿崖壁流下，直到水边的一道拱门。",
 "seagate-sump": "铁栅在根部锈穿了，那是海水日夜冲刷的地方。",
 "eastcliff-whigs": "大窗上有两根铁条发亮，是被手磨出来的。",
 "whigs-lowvault": "稻草下面有一扇活板门。",
 "lowvault-drain": "最里面的隔间地上有个排水口，宽得不像排水口，四周满是抓痕。",
 "litroom-sump": "呻吟声顺着它传上来。",
 "drain-quad": "在蓄水池里听得见海；池沿内侧有湿台阶。",
 "lodgings-drain": "七扇一样的门；有一道门槛磨平了，门楣被灯烟熏黑。",
 "drain-crypt": "一道侧梯，每一级上都有蜡烛头。",
 "chapel-crypt": "十一个十字刻在同一高度，还有一个刻得低些，在一块石板上方。",
 "graveyard-crypt": "一块墓石，有一条边被刮得发亮。",
 "crypt-deep": "一道楼梯通进静水里；低潮时，它就是一道楼梯。礼拜堂里有一个十字刻得比别的低，诵经人的簿子把潮水和钟点一一对上。"}
ZH_LOOP = {"L1": "兽穴与绞盘", "L2": "砖封的拱门", "L3": "蓄水池", "L4": "滑道", "L5": "地窖的窗", "L6": "后门", "L7": "死者的楼梯"}

words = collections.OrderedDict()
def word(key, en, zh):
    assert en and zh, key
    words[key] = collections.OrderedDict(en=en, zh=zh)

level = collections.OrderedDict(version=1, kind="story-level", id="dunnottar", source="design: DUNNOTTAR.md, routes.json (make_story_data.py)", when=D["meta"]["when"])
level["settings"] = collections.OrderedDict([
    ("world", "history"),             # the siege of 1651-52, as the owner answered; "invented" was the other answer
    ("endings_right", ["branks", "brother", "notrace"]),   # the dark ending and the short way are both right: none of them is a failure
    ("dead_stay_dead", False),        # the ordinary watch: false, the posts are filled again at a rest and after a death (the watch is relieved)
    ("stay_dead", D["meta"]["rest"]["named_stay_dead"]),   # the named men who stay dead; so do those who only serve (a place's men of kind "servant")
    ("rest_resets", D["meta"]["rest"]["resets_flags"]),    # the facts a rest undoes: the gate is shut again behind the relief
    ("leave_asks", True),               # the night is left by the player's own act, at the boat or on the road
    ("tide_says", True),                # a rest tells which way the sea has turned
    ("bell_says", True), ("items_say", True),   # and how often the bell strikes; and a thing taken tells what it is for
    ("rest_relocks", D["meta"]["rest"]["relocks_doors"]),  # doors with a key lock again; a door opened from its own side stays open
    ("death_returns_to", "last_fire"),  # or "start"
    ("rest_moves", ["bell", "tide"]),   # what sitting at a fire moves on
    ("player", "forgerTobin"),          # Ewan's body: the cast's plain man with a short sword, until the kit of 1651 is made
    ("player_name", "Ewan Mill"),
    ("player_outfit", ["scotsFolk", 10]),  # Ewan Mill the fisher, in the clothes of 1652 (tables/outfits.json)
    ("player_age", 30),                   # his face and hair: a man of thirty, brown, weathered by the sea, a short beard
    ("player_look", collections.OrderedDict(skinColor="#85593f", faceColor="#85593f", hairColor="#33241a", facialHair="shortBeard", eyeColor="grey")),
    ("rain", True),                      # the first night is wet: the world's own rule (a matchlock fails most pulls, as in a battle in rain)
    ("place", "hospitallerFort"),             # the place the viewer dresses round the story's own ground
    ("start_say", "say.begin"),         # the opening scene: what the captain wants in there
    ("start_then", ["say.begin_fear"]),  # and what he fears
    ("start", D["meta"]["start"]), ("start_tide", D["meta"]["start_tide"]),
    ("bells", 8), ("start_bell", 6), ("rest_bells", 1), ("tide_every", 1),
    ("men_most", 72),                    # the whole rock: 51 under arms on paper, the held, those who only serve, the one in the Hole; never more than ten armed in one place
    ("context", ["act", "take", "look", "open", "leave", "rest", "wait"])])   # the one context action: the first of these there is to do (a thing is looked at before the door beside it is opened: the sign before the way)
level["tides"] = D["states"]["tide"]["values"]
level["minds"] = collections.OrderedDict(glare=0.6, slow_deed=0.35, soft=2.2, flash=1, thunder=0.7, rain_hush=0.7, roof_hush=0.9, through_door=0.85, surf=collections.OrderedDict(low=5, high=40, hush=0.35), coat=collections.OrderedDict(item="coat", close=3, lit=0.5), bowl=collections.OrderedDict(item="bowl"), helmet=collections.OrderedDict(cone=50, range=7, freed="brother_free"))
# Who carries a thing, and whom a deed is done to: men of the place (place-*.json), found by the hand wherever they are. The graph (routes.json) knows their rooms only.
CARRIER = {"ring": "sergeant"}
WEARS = {"coat": ["scotsGarrison", 9]}      # the drowned deserter's hodden grey and his bonnet
DEED = {"let_out": dict(say="say.let_out"), "kill": dict(of="brother", by="death", clears="brother_free", say="say.killed"), "free": dict(of="brother", follows=True, say="say.freed")}
level["items"] = []
for it in D["items"]:
    level["items"].append(collections.OrderedDict(id=it["id"], at=it["at"], gates=it["gates"]))
    if it["id"] in WEARS: level["items"][-1]["wears"] = WEARS[it["id"]]
    if it["id"] in CARRIER: level["items"][-1]["carrier"] = CARRIER[it["id"]]
    word("item." + it["id"], it["name"], ZH_ITEM[it["id"]]); word("item." + it["id"] + ".why", *WHY[it["id"]])
level["flags"] = D["flags"]
level["actions"] = []
for ac in D["actions"]:
    level["actions"].append(collections.OrderedDict(id=ac["id"], at=ac["at"], needs=ac["needs"], sets=ac["sets"], **DEED.get(ac["id"], {})))
    for k in ("aside", "unlocks"):
        if k in ac: level["actions"][-1][k] = ac[k]
    word("act." + ac["id"], ac["text"], ZH_ACT[ac["id"]])
# What an ending's card says, line by line, each only where it is true. No line judges, and none names what the player did not learn.
def line(key, en, zh, **when):
    if "card." + key not in words: word("card." + key, en, zh)
    return collections.OrderedDict(say="card." + key, **when)
SHORE = ("two", "Two men come down to the boat, and they have one face.", "两个人走下来，到了船边，长着同一张脸。")
FELL = ("fell", "Times you fell before the night was lived once: {n}.", "这一夜，先死过 {n} 回，才活过一回。")
# Who leaves without having stood in the room they all guard is told what he did not learn (the short way is right, and it leaves this).
WINDOW = (("window", "The window was still lit when you left. You never learned what it lights.", "你走的时候，那扇窗还亮着。你始终不知道，它照的是什么。"), dict(not_marks=["fired.hear_hole"]))
ATE = (("ate", "Six men who had stood watch for nothing ate that night.", "那一夜，六个白白守过城的人吃上了饭。"), dict(marks=["did.let_out"]))
SERVED = ("served", "Among the dead were some who only carried water and lit fires.", "死者之中，有人不过是挑水生火的。")
CARDS = {
 "branks": [("alone", "You leave the rock alone.", "你独自离开礁岩。"),
            (("lost", "You had him out of the iron, and you did not bring him home.", "你把他从铁里放了出来，却没能带他回家。"), dict(marks=["did.free"])),
            (("knew", "Under the iron was your brother.", "铁面之下，是你的兄弟。"), dict(marks=["seen.his_face"])),
            (("knew_not", "The man under the iron never gave a name. You had not asked why the iron was on him.", "铁面下的人始终没有说出名字。你也没有问过，那铁为什么在他头上。"), dict(not_marks=["seen.his_face", "did.free"])),
            (("not_mine", "It was not your hand that did it. That is no use to anyone.", "不是死在你手上的。这话对谁都没有用。"), dict(not_marks=["by_hand.brother"])),
            (SERVED, dict(served=True)), ("no_bread", "The captain has turned his horse before you finish. There is no bread.", "你话没说完，上尉已经拨转马头。没有粮。"), ATE, (FELL, dict(fell=True)), WINDOW,
            ("may", "In May the castle yields. The chest is opened, and it is empty.", "五月，城堡降了。箱子打开，是空的。")],
 "brother": [SHORE, ("four_words", "He does not speak. For the captain he writes four words: they are not there.", "他不说话。他只给上尉写了四个字：早已不在。"), (SERVED, dict(served=True)),
             ("bread", "Your bairns eat. Nobody asks him what he saw.", "你的孩子有饭吃了。没有人问他看见过什么。"), ATE, (FELL, dict(fell=True)), WINDOW,
             ("sought", "In May the castle yields, and they begin to look for who carried it away.", "五月，城堡降了。他们开始追查，是谁把东西带走的。")],
 "notrace": [SHORE, ("as_it_lay", "Behind you the iron lies locked in its straw, and the lamp burns in the window.", "在你们身后，铁口枷锁着躺在草里，窗上的灯还亮着。"), (SERVED, dict(served=True)),
             ("neither", "Neither army has anything from either of you.", "两边的军队，谁也没有从你们这里得到什么。"), ATE, (FELL, dict(fell=True)),
             (("nobody", "In May the chest is opened. Nobody can say which way it went, or when, or in whose hands.", "五月，箱子打开了。没有人说得出，它是从哪条路，什么时候，经谁的手走的。"), dict(killed=False)),
             (("buried", "In May the chest is opened. There was blood on these stones one night in March, and they ask whose hand it was.", "五月，箱子打开了。三月里有一夜，这些石头上见过血。他们追问，那是谁的手。"), dict(killed=True))]}
level["ends"] = []
for e in D["ends"]:
    row = collections.OrderedDict(id=e["id"], at=e["at"], needs=e["needs"])
    if "unless" in e: row["unless"] = e["unless"]
    row["card"] = [line(*c[0], **c[1]) if isinstance(c[0], tuple) else line(*c) for c in CARDS[e["id"]]]
    level["ends"].append(row); word("end." + e["id"], e["name"], e["zh"])
level["looks"] = dunnottar_looks.rows(); dunnottar_looks.words(word); word("act.look", "Look", "细看"); word("act.read", "Read", "阅读")
# What is told once, on the way in (a first cut: the deep place's count, the Pit's groan). Marks only: nothing here gates a door.
level["triggers"] = [
    collections.OrderedDict(id="see_rock", enter="fiddle", once=True, say="say.see_rock"),
    collections.OrderedDict(id="hear_hole", enter="litroom", once=True, say="say.hear_hole"),
    collections.OrderedDict(id="read_cell", enter="deep", once=True, say="say.read_cell"),
    collections.OrderedDict(id="empty_branks", enter="sump", needs={"flags": ["branks_left"]}, once=True, say="say.empty_branks")]
word("say.begin", "“Your brother John sent word he would sell where the Honours lie, and then no word. He has your face. Bring him out and your bairns eat.”", "“你兄弟约翰捎出话来，说肯卖王权之器的下落，后来再没有信。他长着你的脸。把他带出来，你的孩子就有饭吃。”")
word("say.begin_fear", "“The great guns are coming. When they open, I take a ruin, and no crown in it.”", "“大炮就要到了。炮一响，我攻下的只是一座没有王冠的废墟。”")
word("say.see_rock", "One window is lit, high on the north-east cliff. Every man on the rock faces it.", "东北崖高处，只有一扇窗亮着。礁岩上人人都朝着它。")
word("say.hear_hole", "A chest. A lamp. A groan comes up the chute.", "一只箱子。一盏灯。呻吟声顺着滑道传上来。")
word("say.read_cell", "A cave, and the sea in it. Somebody has worked here by candlelight, and gone.", "一个洞，海在里面。有人在这里点着蜡烛做过活，已经走了。")
word("say.empty_branks", "The branks lie in the straw as they lay.", "铁口枷照原样躺在稻草里。")
word("say.ebb", "The sea has turned. The stones under you are coming up out of it.", "潮水回头了。脚下的石头正一块块露出来。")
word("say.rest", "You sit by the fire. A bell goes by; the watch is relieved, and its gaps are filled.", "你在火边坐下。一声钟过去，岗哨换了班，空缺也补上了。")
word("say.death", "You wake by the last fire.", "你在上一堆火旁醒来。")
word("say.locked", "It does not open from this side.", "从这一侧打不开。")
word("say.locked_key", "Locked. There is a keyhole, and no key in it.", "锁着。有锁孔，没有钥匙。")
word("say.killed", "The iron face lies still. Nobody comes to see.", "铁脸不动了。没有人来看。")
word("say.freed", "The iron comes away. He looks at you with your own eyes, and does not speak.", "铁口枷松开了。他用你自己的眼睛望着你，没有说话。")
word("say.not_with_you", "Not without him.", "不能丢下他。")
word("tide.low", "The sea has gone out. The foot of the rock is bare.", "潮水退了，礁岩的脚露了出来。")
word("tide.high", "The sea has come in. It stands against the rock.", "潮水涨了，海贴着礁岩。")
word("act.leave", "Leave the rock", "离开礁岩")
word("act.take", "Take", "拿取"); word("act.open", "Open", "打开"); word("act.rest", "Rest", "歇息"); word("act.wait", "Wait for the tide", "等潮水")
level["ways"] = collections.OrderedDict()
for key, w in D["ways"].items():
    level["ways"][key] = collections.OrderedDict(route=w["route"]); word("way." + key, w["name"], w["zh"])
level["loops"] = []
for lp in D["loops"]:
    level["loops"].append(collections.OrderedDict(id=lp["id"], through=lp["through"])); word("loop." + lp["id"], lp["name"], ZH_LOOP[lp["id"]])
level["areas"] = []
for a in D["areas"]:
    row = collections.OrderedDict(id=a["id"], tier=a["tier"], h=a["h"], lit=LIT[a["id"]], men=a["men"], fire=a["fire"])
    if a.get("secret"): row["secret"] = True
    level["areas"].append(row); word("area." + a["id"], a["name"], a["zh"])
# What gives a hidden door away: from that side the hand finds it only once this was looked at (dunnottar_looks.py). And the gate the watch itself opens: for one of theirs, for so long after a bell.
SIGNS = {"lionden-masonstair": ("lionden", "bones"), "masonstair-keepcellar": ("masonstair", "new_brick"), "lowvault-drain": ("lowvault", "last_stall"), "chapel-crypt": ("chapel", "crosses"), "graveyard-crypt": ("graveyard", "grave")}
LET_IN = {"fiddle-gate": collections.OrderedDict([("at", "fiddle"), ("for", 300)])}
word("say.let_out", "They do not thank you. They go toward the smell of bread, and they are not quiet.", "他们没有道谢，循着饼香去了，脚步可不轻。")
word("say.older_night", "The castle has changed. You wake at your last fire, with all you had and knew.", "城堡变了样。你在上一堆火旁醒来，拿到的和知道的都还在。")
word("say.let_in", "Shut. No hand moves it from here. It goes up for the relief, when the bell has rung.", "关着。从这边没有人推得动。钟响过后，换岗时它才升起。")
for i, (n, zh) in enumerate([("once", "一"), ("twice", "两"), ("three times", "三"), ("four times", "四"), ("five times", "五"), ("six times", "六"), ("seven times", "七"), ("eight times", "八")]):
    word("bell.%d" % (i + 1), "The bell strikes %s." % n, "钟敲了%s下。" % zh)
level["links"] = []
for l in D["links"]:
    row = collections.OrderedDict(a=l["a"], b=l["b"], ways=l["ways"], kind=l["kind"])
    for k in ("needs", "opens_from", "flag", "oneway", "hidden", "secret"):
        if k in l: row[k] = l[k]
    key = l["a"] + "-" + l["b"]
    if key in SIGNS: row["sign"] = collections.OrderedDict(look=SIGNS[key][1], at=SIGNS[key][0])
    if key in LET_IN: row["let_in"] = LET_IN[key]
    if "label" in l: word("door." + key, l["label"], ZH_LABEL[l["label"]])
    if "sign" in l: word("sign." + key, l["sign"], ZH_SIGN[key])
    level["links"].append(row)

def dump(name, obj):
    with open(out + "/" + name, "w", encoding="utf-8", newline="\n") as f:
        json.dump(obj, f, ensure_ascii=False, indent=2); f.write("\n")
dump("level.json", level)
dump("words.json", collections.OrderedDict(version=1, kind="story-words", id="dunnottar", words=words))
print(len(level["areas"]), "areas", len(level["links"]), "links", len(words), "words")
