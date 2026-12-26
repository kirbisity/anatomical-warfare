"""What there is to look at and to read in Dunnottar, one table for the words (make_story_data.py) and for the places (run this file: it writes OUTDIR/place-looks.json).
Each: id, "look" or "read", the area, where the player stands [east, north], the floor's height (None: the ground's own), its name as the pause lists it, and its one text
(at most two lines of the screen: 170 letters, 80 in Chinese). `needs`: what must be true (level.json's own form). `of`: it is on a man, wherever he lies.
Nothing here says what the player should do. A thing is named only for what a man can see of it."""
import json, sys, collections
O = collections.OrderedDict
LOOKS = [
 ("north_track", "look", "moor", (-46, 6), None, "A track down the north slope", "北坡的小径",
  "A track goes down the north slope where no sheep has reason to walk. At its foot a keel has cut the shingle.", "北坡有一条小径，羊没有理由走那里。坡脚下，一道龙骨划开了卵石。"),
 ("south_path", "look", "moor", (-46, -6), None, "The dulse cutters' path", "采海藻人的小路",
  "The dulse cutters' path. Far down, a lantern moves along the edge of the water and stops, and moves.", "采海藻人的小路。下面很远处，一盏灯笼沿着水边移动，停下，又移动。"),
 ("drowned", "look", "strand", (-21.4, -34.6), 4.4, "The drowned soldier", "溺死的士兵",
  "A soldier of the rock. The sea has had him three days. Both palms are worn raw in one line, as from an iron bar.", "是礁岩上的兵，在海里泡了三天。两只手掌都磨破了一道，像是磨过铁条。"),
 ("wrack", "look", "northbay", (-48.5, 27.5), 4.4, "The wrack line", "海藻线",
  "The sea stands against the rock, and no man wades it. Wet wrack lies a man's height above: it goes far out here. It turns when the bell on the rock is rung.", "海贴着礁岩，没有人蹚得过去。湿海藻挂在一人高的地方：这里的潮退得很远。岩上的钟一响，潮就回头。"),
 ("window", "look", "northbay", (-34, 20), None, "The window from the shore", "从岸边望见的窗",
  "One lit window hangs over the bay. Under it the cliff is stained brown, all the way down to an arch at the water.", "一扇亮着的窗悬在海湾上方。窗下的崖壁有一道褐色的污迹，直流到水边的拱门。"),
 ("blind_foot", "look", "fiddle", (12, -11), None, "Under the gun loops", "枪眼之下",
  "The gun loops look out over your head. None of them can see its own foot, and here the ledge is worn by someone's shoes.", "枪眼从你头顶上望出去，没有一个看得见自己的脚下。这里的石棱，被谁的鞋磨过。"),
 ("bones", "look", "lionden", (41.6, -20.6), 30, "Bones in the den", "兽穴里的骨头",
  "A lion's bones, under sixty years of dust. One slab in the wall has none on it, and the air moves there.", "狮子的骨头，积了六十年的灰。墙上有一块石板一点灰也没有，那里有风。"),
 ("new_brick", "look", "masonstair", (86.6, -21.5), 44, "New brick", "新砖",
  "New brick on old stone. The mortar was never pointed. Whoever built it stood on the other side.", "旧石上砌着新砖，灰缝没有勾过。砌它的人站在另一边。"),
 ("candle", "look", "keepcellar", (90.6, -21.5), 44, "The leaning candle", "歪着的烛火",
  "A bricked arch behind the barrels. The candle's flame leans toward it, and nobody has opened a door.", "木桶后面是一道砖封的拱门。没有人开门，烛火却朝它歪着。"),
 ("from_above", "look", "keeproof", (96.6, -20.4), 62, "The rock from above", "从高处看礁岩",
  "From here the rock lies open like a plan. Every man who crosses it turns his face once to the same window.", "从这里看，礁岩像一张图纸摊开。每个走过的人，都要朝同一扇窗望一眼。"),
 ("tide_book", "read", "priest", (171.0, -4.2), 47, "The reader's book", "诵经人的簿子",
  "Psalms. In the margin the bells are set against the sea: it turns at each one. Below, the muster, one name struck out: John Mill.", "是诗篇。页边把钟点和海潮对着写：每一声钟，潮水便转一次。下面是名册，划去了一个名字：约翰·米尔。"),
 ("crosses", "look", "chapel", (188.6, -7.0), 47, "Twelve crosses", "十二个十字",
  "Twelve crosses, cut when the walls were blessed. Eleven are at one height. One is lower, over a slab.", "十二个十字，祝圣这四壁时刻下的。十一个一般高，有一个低些，在一块石板上方。"),
 ("grave", "look", "graveyard", (194.2, -16.4), 47, "A scraped slab", "刮亮的墓石",
  "One edge of this slab is scraped bright. The grass beside it is flat and has not had time to rise.", "这块墓石有一条边刮得发亮。旁边的草倒着，还没来得及直起来。"),
 ("tomb_lamp", "look", "crypt", (188.6, -9.4), 42, "The tomb lamp", "墓灯",
  "A lamp burns before the old tombs, filled tonight. Candle ends stand on every step of the stair beside it.", "古墓前点着一盏灯，油是今晚添的。旁边的楼梯，每一级上都有蜡烛头。"),
 ("yett_bar", "look", "watergate", (149.5, 52.5), 38, "The postern's bar", "后门的门闩",
  "The bar is worn smooth on this side only. This door has let people out, and never in.", "门闩只有这一侧磨得光滑。这扇门放人出去，从不放人进来。"),
 ("tallies", "read", "cave", (151.2, 54.6), 5, "Chalk on the cave wall", "洞壁上的粉笔记号",
  "Chalk rows: strokes of the bell. Each odd count, a wave. Two: bare stones and a small bowl. Four: stones. Six: stones and the bowl. Eight: stones.", "一行行粉笔记号，记的是钟敲几下。凡单数，画一道浪。两下，裸石，旁边一只小碗；四下，裸石；六下，裸石和碗；八下，裸石。"),
 ("grille", "look", "seagate", (210.6, 23.4), 4, "The grille", "铁栅",
  "The grille was made to keep a sea out. It is rusted through at the foot, where the water never stops working.", "这道铁栅本是用来挡海的。根部已经锈穿，海水在那里从不歇手。"),
 ("window_bars", "look", "whigs", (219.4, 27.4), 44, "Two bright bars", "两根发亮的铁条",
  "Two bars of the window shine. Hands did that, over many nights. One man was thin enough.", "窗上有两根铁条发亮，是许多个夜里用手磨出来的。有一个人，够瘦。"),
 ("trapdoor", "look", "whigs", (217.9, 38.4), 44, "Under the straw", "稻草下面",
  "Under the straw a trapdoor. The men along the wall look at anything but you.", "稻草下面有一扇活板门。靠墙的人什么都看，就是不看你。"),
 ("last_stall", "look", "lowvault", (217.6, 30.6), 39, "The last stall", "最里面的隔间",
  "The other stalls have names in chalk. This one was wiped. Its floor drain is as wide as a man, with scratches round it.", "别的隔间都用粉笔写着名字，这一间被抹掉了。地上的排水口有一人宽，四周都是抓痕。"),
 ("threshold", "look", "lodgings", (184.4, 21.4), 45, "One worn threshold", "磨平的门槛",
  "Seven doors, all alike. This threshold is worn hollow and its lintel is black with lamp smoke, and nobody lodges here.", "七扇一样的门。这道门槛磨凹了，门楣被灯烟熏黑，可是这间没有人住。"),
 ("cistern", "look", "quad", (210.7, 24.7), 45, "The cistern", "蓄水池",
  "There is a sound in the cistern, slow, in and out. It is the sea. Inside the rim, wet steps go down.", "蓄水池里有一种声音，慢慢地，一进一出。是海。池沿里侧，有湿台阶往下去。"),
 ("turret", "look", "gallery", (182.7, 41.4), 50, "The turret door", "角楼的门",
  "The smoke of the candles bends and goes under this door. There is open sky behind it.", "烛烟弯过去，钻进这扇门下。门后是露天。"),
 ("muster", "read", "silver", (186.7, -1.6), 50, "The muster roll", "名册与饷账",
  # (43 is the commission of July 1651: a lieutenant, two sergeants, forty men. Struck out: John Mill, the drowned deserter, the four who would not stand watch unpaid. What is left is who stands on the rock.)
  "Forty-three names of July 1651, eleven more in other inks, six struck out. Nine months unpaid: each month the sum is carried over, and nobody has signed for it.", "一六五一年七月的名字四十三个，后来用别的墨添了十一个，划掉六个。九个月没有发饷：数目月月结转，没有一个人签收。"),
 ("order", "read", "silver", (180.3, 1.0), 50, "An order, June 1651", "一道命令，一六五一年六月",
  # (told, not quoted: no source gives its wording)
  "An order of June 1651. The Honours of the kingdom are to be received here and kept from the enemy. It does not say for how long, or with what bread.", "一六五一年六月的一道命令：王国之器要收存在这里，不可落入敌手。没有说要守多久，也没有说拿什么吃。"),
 ("chest", "look", "litroom", (216.2, 54.2), 50, "The chest", "箱子",
  "Three seals on the chest, and dust on all three. The men on the stair have never seen it opened.", "箱上三道封印，三道都落了灰。守楼梯的人，从没见过它打开。"),
 ("window_lamp", "look", "litroom", (212.8, 52.6), 50, "The lamp in the window", "窗里的灯",
  "The lamp is trimmed and full. It stands where the sea can see it, not where a man could read by it.", "灯芯剪过，油是满的。它放在海上看得见的地方，不是放在人能借光读书的地方。"),
 ("service_stair", "look", "kitchen", (202.6, 44.9), 44, "The service stair", "仆役楼梯",
  "A stair behind the hearth, greasy at the height of a hand. Seven dishes go up it. Six men's, and one better.", "炉灶后有一道楼梯，齐手高处一片油腻。每回端上去七份，六份是兵的，一份好些。"),
 ("scratched_boat", "look", "sump", (201.0, 35.4), 10, "Scratched on the stone", "石头上的刻痕",
  "Low on the wall somebody has scratched a boat with a nail, and in it two men of one size.", "墙脚有人用钉子刻了一条船，船上两个人，一般高。"),
 ("wet_stair", "look", "crypt", (199.6, -10.2), 41.08, "Water on the steps", "台阶上的水迹",
  "Steps going down into the rock. They are wet on one side only, where something dripping was carried up.", "台阶往岩石里去。只有一侧是湿的：有人提着滴水的东西，从这里走上来。"),
 ("tide_line", "look", "crypt", (196.85, -10.4), 2.122, "The line on the wall", "墙上的水线",
  "Weed grows on the wall up to your shoulder, and stops in a straight line. The last steps have it too.", "墙上长着海藻，齐你的肩头，到一条直线为止。最后几级台阶上也有。"),
 ("pattens", "look", "deep", (190.6, -11.4), 0.3, "Prints in the silt", "淤泥里的脚印",
  "Small round prints in the silt: a woman's iron pattens. They go in light and come out deep.", "淤泥里有小小的圆印，是女人的铁底木屐。进去时浅，出来时深。"),
 ("rope_block", "look", "deep", (190.6, -23.8), 4.6, "The rope and block", "绳子和滑车",
  "A block hangs over the water, its rope new and greased. It was rigged to let something down gently.", "水面上吊着一只滑车，绳子是新的，上过油。装它的人，要把什么东西轻轻放下去。"),
 ("wet_creel", "look", "deep", (190.6, -21.4), 4.6, "The creel", "鱼篓",
  "A creel, still wet, and it smells of dulse. The bottom has been lined with wool.", "一只鱼篓，还是湿的，有海藻的气味。篓底垫着羊毛。"),
 ("the_lock", "look", "sump", None, None, "The man in the iron", "戴铁的人",
  "A man stands with his face to the stone. An iron frame is locked about his head, a bit in his mouth. Under the ear hangs a lock no bigger than a thumb.", "一个人面朝石壁站着。头上锁着一副铁架，嘴里勒着铁舌。耳下挂着一把锁，不过拇指大。"),
 ("his_face", "look", "sump", None, None, "The man under the iron", "铁面下的人",
  "You turn him to the light. Under the iron is your own face, thinner. It is John.", "你把他翻向亮处。铁面之下是你自己的脸，只是更瘦。是约翰。"),
]
# What is true only for a while: the wrack line is read while the sea is in; the lock is seen on the living man still in his iron; his face once he is dead.
EXTRA = {"his_face": dict(of="brother", needs=O(flags=["brother_dead"])), "the_lock": dict(of="brother", needs=O(not_flags=["brother_dead", "brother_free"])), "wrack": dict(needs=O(tide="high"))}
def rows(): return [O([("id", l[0]), ("kind", l[1])] + [(k, EXTRA[l[0]][k]) for k in ("of", "needs") if k in EXTRA.get(l[0], {})]) for l in LOOKS]
def words(word):
    for l in LOOKS: word("look." + l[0], l[7], l[8]); word("look." + l[0] + ".name", l[5], l[6])
if __name__ == "__main__":
    spots = []
    for id, kind, area, at, y, *_ in LOOKS:
        if at is None: continue
        s = O(kind="look", id=id, area=area, at=list(at), reach=1.5)
        if y is not None: s["y"] = y
        spots.append(s)
    place = O(version=1, kind="story-place", id="dunnottar", slice=5, areas=O(), ground=[], spots=spots,
              # (a candle end by the reader's book and one by the order: enough to read by, and enough to be seen by)
              lights=[O(at=[171.26, -3.0], reach=3, lit=0.45, y=47, show="candle"), O(at=[179.53, 1.74], reach=2.6, lit=0.4, y=50, show="candle")])
    with open(sys.argv[1] + "/place-looks.json", "w", encoding="utf-8", newline="\n") as f: json.dump(place, f, ensure_ascii=False, indent=1); f.write("\n")
    print("dunnottar looks:", len(LOOKS), "things to look at,", len(spots), "with a place")
