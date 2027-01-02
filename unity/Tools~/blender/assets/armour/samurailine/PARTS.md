# The Japanese wardrobe, about 1550 to 1615 (owner, 2026-12-25)

Source: `family.py`; one file a level, `SamuraiFamily.{near,crowd,far}.kit.bytes`; who wears what: `KitRecipes.cs`, `KitShelf.cs`. Numbers of photographs: aw-reference-images, armour/japanese-armour.
The tosei gusoku accepted on 12-23 (`../samurai`) is taken in from its files as shipped, but for the shoulder boards (they lie on the shoulder and are tied to the do by doubled cords), the half mask (it stands off the game's own faces, `../common/heads.py`: his lips and chin came through it), the do's straps and the straw sandals on dark socks (`harness.py`); every other samurai wears its under-dress, sleeves, shoulders, skirt, thigh guards, shin guards and feet.

| part | what | photograph | who |
|---|---|---|---|
| helmet.jingasa | iron cone of sixteen lapped gores; its chin cord is the game's (HelmetDresserKitCords.cs) | 18 | ashigaru |
| hat.band | cotton headband, no iron; laid over the greatest brow of the game's five faces | owner's list | two ashigaru in eleven |
| mon.*, helmet.mon.* | the lord's mark, one and the same on breast and hat: leaves (the East), disc (the West, Konishi), ring (Kato), four lozenges (any other) | 18 (painted badge) | ashigaru |
| sashimono, sashimono.* | small flag on a pole, one stiff hinge, the lord's mark dyed on both faces | 19 | one ashigaru in eight, and who leads |
| do.okegawa | seven riveted lames, edges bare, the black worn thin on them (zone lacquer_edge; drawn on the coarse levels, lamed) | 17, 19 | ashigaru, samurai |
| do.nuinobe | five broad lames in spaced lacing under a solid plate | 11 left, 19 left | samurai |
| do.maru | eight narrow rows in close lacing | 05, 11 right | raiders (RaiderMaru*) |
| maru.* | seven panels of the skirt in the same close lacing, on the ashigaru's hinges | 11 right | raiders |
| lSleeve.short | cotton sleeve, open above the elbow; arms, legs and feet are the man's own | no photograph | raiders |
| do.straps, do.cords | shoulder straps; toggles, knots, side ties | 17, 19 | all three |
| tasset.* | seven panels of four plain lames on long open cords | 17 | ashigaru |
| robe, sash.plain, trousers.plain | crossed collar, narrow sash, trousers hanging over the band under the knee | 19, 11 | ashigaru |
| lSandal; lBare or lSock | straw sandals; in them a bare foot, or for one man in four a dark sock | the lead's word; no photograph | ashigaru |
| lArm.plain | wide cotton sleeve, folded at the elbow, gathered into five narrow splints on the forearm | 19 | ashigaru |
| lGaiter | cloth gaiter, four splints before | 11 | ashigaru |
| gear.box, gear.flask, gear.match | cartridge box, priming flask, hank of match | 19 | gunners, near only |
| gear.rations | knotted bag of rice over the shoulder | no photograph | spearmen, bowmen |
| helmet.hoshi, helmet.wide, do.oyoroi, oyoroi.*, lGreatSode, lFur | the great armour: riveted bowl, wide neck guard, printed leather before, four broad skirt panels, great shoulder boards, fur boots | 01, 02, 03 | Great-Bow Archer, Tiger of Kai, Glaive Maiden, Fan-Shooter |
| helmet.mask.black | the accepted mask, black under a red bowl | owner's card | Kanabo Brute |
| helmet.hood, mantle, mantle.*, lSleeve.wide, beads | white cloth wound to the eyes and round the neck as a cowl; a sleeveless robe open before over a do-maru; wide white sleeves; beads | 04, 05 | Warrior Monk |
| helmet.zunari | plain head-shaped bowl, brow plate | 19 left, middle | samurai |
| helmet.suji | bowl of 32 ridged plates | 07 | samurai |
| helmet.neck | the accepted neck guard's shape in five lames, spaced lacing | 11, 19 | samurai |
| helmet.crest.* | crescent, sun, antlers, great horns (kuwagata) | 19, 11, 07 and 10, 11 | samurai |

## Who stands where, and why

A side's men as the battle makes them (scenarios.json). Samurai draw one of five designs with equal chance.

| battle | ashigaru | samurai, and mounted beside them | dressed so because |
|---|---|---|---|
| Nagashino, 1575 | Oda 36, Takeda 9 | Oda 12, Takeda 7 and 6 | massed foot in lent armour are what the battle is known for; plate do were in use, the pointed bowl with white hair is left to the 1590s |
| Pyongyang, 1593 | 29 | 5 and 3 | Konishi's men, black lacquer, dark blue lacing |
| Byeokjegwan, 1593 | 42 | 8 | the same campaign, other lords |
| Sekigahara, 1600 | East 28, West 29 | 3 and 3 a side | the munition armour at its commonest; the accepted harness is of this year |
| Wokou raids, 1554 and 1561 | none (owner, 11-09); about half the Chinese raiders in a do-maru | 1, bare-headed | he in the do of Nagashino's men, his armour in the simulation being plate; they close laced |
| Custom and random battles | as rolled | as rolled, and a general's guard | as at Sekigahara |
| 47 ronin, 1703; Shiroyama, 1877 | none | none in armour | cloth only |

Until 12-25 the maker dressed every second samurai of these battles in o-yoroi, three centuries old by then; now none. O-yoroi stays on its cards, the Daimyo's (the owner's choice of general) among them.

| samurai's design | recipe | helmet, do |
|---|---|---|
| 0 iron | SamuraiSuji | ridged bowl, crescent, mask; sewn do |
| 1 russet | SamuraiTosei without crest (accepted); at Nagashino SamuraiZunari without crest | pointed bowl; as accepted |
| 2 black | SamuraiTosei (accepted); at Nagashino SamuraiSuji | pointed bowl, crescent, white hair |
| 3 silver | SamuraiZunari | plain bowl, sun disc, mask; riveted do |
| 4 blued | SamuraiAntlers | ridged bowl, antlers, mask; the accepted do |

## Triangles a man (near, crowd, far)

gunner 25,132, 1,134, 286; spearman 24,698, 1,314, 286; bare-headed 20,710, 1,034, 250, each counted with one lord's mark and one kind of feet (with all four marks, the back flag and both, as the file has them, the spearman stays under the crowd's 1,600);
SamuraiTosei 39,886, 1,402, 376 (as shipped 39,962, 1,444, 376); SamuraiSuji 38,678, 1,300, 354; SamuraiZunari 37,634, 1,282, 348; SamuraiAntlers 38,998, 1,320, 376.

## Clipping (common/check.py f28c15724, near, 15 poses, five winds)

| | standard body | heavy body |
|---|---|---|
| thigh through a tasset | 5 mm, 3 points | 6 mm, 1 point (riding) |
| arm into do or tasset | 5 mm | 30 mm at rest, 70 with the arms crossed |
| arm into the flask | 9 mm | 9 mm |

The accepted samurai, standard: thigh through a tasset 10 mm (kneeling), arm into tasset 21 mm; heavy: arm into tasset 50 mm, into do 27 mm at rest, 41 with the arms crossed, 53 with a pole on the shoulder. The three new samurai, standard: as he is, for the arms and skirt are his (21 mm, 10 mm). Neighbouring tassets slide past each other in both, 47 and 39 mm, without crossing. The leg behind the back tassets cannot be judged by the test: it leaves the skirt.

## In the simulation (armourbuild.json `okegawa`)

| place | before | after | on the model |
|---|---|---|---|
| trunk | 4.5 kg, 1.2 mm poor iron, 90% | same | front and back plate meet at the sides, open at the armholes |
| forearm | 0.8 kg, 0.9 mm x0.6, whole | 0.6 kg, 0.9 mm, 45% | five splints of 16 degrees on the outside |
| hips | 1.2 kg, 0.7 mm x1.2, 50% | 1.0 kg, 0.8 mm x1.2, 75% | seven panels all round, gaps between them |
| thigh | none | 0.5 kg, 0.8 mm x1.2, 30% | they reach a third down the thigh |
| shin | 0.75 kg, 0.9 mm x0.6, 60% | 0.65 kg, 0.9 mm, 40% | four splints of 15 degrees before |

The whole is as heavy as before, 8.25 kg with the hat, 7.35 with a headband. The weights are estimates. The samurai's figures are untouched: the riveted and the sewn do count as the tosei's until weighed.
