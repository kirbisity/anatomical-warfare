# The wardrobe: one family of parts (owner, 2026-12-25)

Source: `unity/Tools~/blender/assets/armour/mingline/family.py` (worktree ming-line). One file a level, `BrigandineFamily.{near,crowd,far}.kit.bytes`; an outfit is a list of its parts and four colours.
Mend a part once and every man who wears it is mended.

| Part | What | Reference | Who wears it |
|---|---|---|---|
| hat.wrap | linen head wrap | owner's list | garrison |
| helmet.kettle / helmet.lacquer | riveted, battered kettle hat, iron / brown lacquer | 35-38 / 39 | mid and high Ming, Green Standard / musketeer |
| helmet.yong | the same hat, smooth, in red lacquer with a gold 勇 and a red tuft; vermilion to deep red by the man, worn at the brim (yong.py) | blue-studded-coat-red-yong-helmet-soldier-02, yong-character-01, red-lacquer-yong-04 | one Ming soldier in three (mid, musketeer, high), by his number: KitRecipes.Second |
| helmet.band | the curtain's cloth up into the kettle hat, which sits higher than the officer's bowl | brim.jpg 12-25 | high |
| helmet.cloth | black head cloth under the brim | 35-39 | all under a kettle hat |
| helmet.bowl, .plume, .pennant | the elite's, as shipped | elite | elite |
| helmet.banner / helmet.bayara | black lacquer with long horsehair / bright steel under gilt bands | qing 01 / 02-04 | banners / Bayara |
| helmet.nape | the neck curtain behind, small boxes | 40, elite | high, elite, banners, Bayara |
| helmet.lCheek, .rCheek | the Ming curtain's cheek pieces, open before | 40, elite | high, elite |
| helmet.lFold, .rFold | the Qing curtain's cheek pieces, closed and laced under the chin | qing 01 | banners, Bayara |
| collar | the Qing curtain's closed yoke, bordered | qing 01 | banners, Bayara |
| scarf, scarf.ends | neck cloth, knotted; laid on whichever coat and sleeve heads lie under it and carried by them (scarf.py laid_over) | 35-39 | garrison, mid, musketeer, Green Standard |
| coat.padded, hem.padded, Sleeve.padded | quilted cloth, no iron | owner's list | garrison |
| coat.plain, hem.plain, Sleeve.plain | brigandine to the hips, short sleeve, heads STAGGERED 42 mm apart, row 42.5 mm (near and crowd alike) | 35, 38 | Ming spearman (ochre) |
| coat.boxed, hem.boxed, Sleeve.boxed | the same cut, heads in BOXES, step 32, row 36.5 mm | 41, 42 | Ming shield soldier (indigo), Green Standard |
| coat + long.* | the elite's torso with four panels to the knee, boxes | 39, 41 | musketeer |
| coat.dense, Sleeve.dense | boxes, step 27.5, row 31.5 mm | 11, 12, 42 | high Ming |
| coat, gorget, mirror | the elite's; new boxes of 30 by 34.5 mm, nothing else changed | 40 | elite |
| skirt.* + skirt.lining | split skirts, plates inside on the same boxes; plain robe behind | elite, 40 | high, elite, banners, Bayara |
| coat.lamellar, lamellar.* | iron lamellar, no sleeves, and its four panels to the knee: rows of 62 mm modelled, plates of 16.5 mm and their cord drawn by the shader (lamellar.py; finish 15) | early-ming-imperial-guard 05-07, 25, 26; lamellar-and-scale 02, 03 | Ming lamellar foot (mingBrigandine 3 red, 4 undyed cord) |
| waistband | the skirts' own tied band | owner's list | high Ming |
| Shoulder, Arm, Hand | steel pads and iron bifu, as shipped | elite | elite |
| coat.vest, coat.border, apron, skirt.border | the Qing sleeveless jacket, closed down the front, its strip, underarm lines, foot, small apron, and the skirts' borders | qing 01 | banners, Bayara |
| lBoard, rBoard | the winged shoulder board, plates inside, bordered, corded at the neck | qing 01 | banners, Bayara |
| lSleeve.long, rSleeve.long | brigandine sleeve to the wrist | qing 01, 02 | Bayara |
| robe, robe.sleeves | wine red or off-white, below the knee | 35-38 | garrison, mid, Green Standard (sleeves also: musketeer, high, banners) |
| Wrap, Guard, Leg, Boot | black wrist cloths, leather guards, leg cloths and shoes, black boots | 36, 39 | by tier |
| robe.collar | the robe's collar up the neck, crossed before | blue-studded-coat-red-yong-helmet-soldier-02 | high |
| girdle, strap, patch, gear.* | sash, belt, back patch; gourd, tally, bag, pouches (near only) | 35-39 | by tier |

## Colours: what the data says and what the game draws

There is no one factor. Each place grades its picture, and the grade works on colours differently. Measured on flat lit cloth in stills of 12-25 (brightness and saturation as the drawn colour's share of the data's, in sRGB):

| place, cloth | data | drawn | brightness | saturation |
|---|---|---|---|---|
| Pyongyang, own light, ochre coat | #a68346 | #b49c78 | 1.18 | 0.58 |
| Pyongyang, dull, ochre coat | #a68346 | #a79778 | 1.14 | 0.49 |
| Pyongyang, own light, robe | #66272b | #461e20 | 0.73 | 0.93 |
| Pyongyang, dull, robe | #66272b | #542b2f | 0.99 | 0.79 |
| Pyongyang, dull, indigo coat | #1e324b | #273957 | 1.16 | 0.92 |
| Sarhu, blue | #2b4a80 | #154896 | 0.94 | 1.30 |
| Sarhu, yellow skirt | #e0a51e | #a28348 | 0.79 | 0.64 |
| Sarhu, Bayara yellow | #d9a524 | #a3894d | 0.83 | 0.63 |

What to take from it:
- an ochre or a yellow loses 35 to 50 % of its saturation and is not made darker by dull light: write it browner and darker than the photograph;
- a strong blue gains about 30 %: write a navy duller than the photograph;
- wine red and indigo come out near enough to the data.
- Pyongyang's own grade takes 42 % of all saturation, so a coat is judged there and in one other place.

A side's theme can overrule an outfit's colour: `armythemes.json` BANNER_KINDS and ARMY_THEMES.banners give banner designs 4 and 5 and Bayara 3 colours of their own (white, blue and yellow). Change both files.
Set on 12-25: middle and high Ming ochre #7f6029 to #94733a (garrison and elite as before); banner blue #20273d (#1f2d52 was still drawn a royal blue, #112d63), yellow #b88822 to #bd9030, red #8c2428, borders #8e1c20.

## One side out

The game draws only the side a triangle faces. One turned over among its neighbours is a hole, and a picture that draws both sides does not show it. `facing.py` makes every part's triangles agree; judge
new parts in a picture with the turned-away triangles left out.

## Lamellar at Tumu, 1449: an inference

Seven of the fourteen regulars wear mingBrigandine 4 there (tables/scenarios.json TUMU.laced, whose note has the same). No source found puts laced iron on Ming foot in that very year.
- For it, Da Ming huidian 192: laced plates prescribed for the coat in 1383 (hide lacing; cotton cord on Zhejiang's coast and in Guangdong), 6,000 willow-leaf coats for the imperial city's soldiers in 1393, the first dated rule found for cloth-faced riveted coats in 1496, iron coats still laced with cotton cord in the southern garrisons in 1503.
- Missing: any entry between 1426 and 1457; any that names foot; the make of the 5,080 coats reported picked up at Tumu. The statute was read in extracts and through an article (163.com, HC38HFL50523WLD9), not in the original.
- Not counted: a claim that the army wore bright laced armour under Zhengtong, for want of the passage itself.
In the game's text it is no more than "laced iron coats of the old pattern".

## The parts in the simulation (armourbuild.json `parts`)

| part | place: weight both sides, plate, wadding (mm), share covered |
|---|---|
| coat.padded | trunk 1.5 kg, wadding 8, 95%; hips 0.4 kg, wadding 8, 70% |
| sleeves.padded | shoulder 0.2 kg, wadding 6, 95%; upperArm 0.4 kg, wadding 6, 90% |
| coat.plain | trunk 7.5 kg, 1.4 mm x1.3 iron, wadding 8, 95%; hips 1.6 kg, 1.2 mm x1.2 iron, wadding 7, 70% |
| sleeves.plain | shoulder 0.7 kg, 1.1 mm x1.2 iron, wadding 6, 90%; upperArm 0.5 kg, 1.1 mm x1.2 iron, wadding 5, 35% |
| coat.long | trunk 7.5 kg, 1.4 mm x1.3 iron, wadding 8, 90%; hips 2.2 kg, 1.2 mm x1.2 iron, wadding 7, 85%; thigh 1.5 kg, 1.1 mm x1.2 iron, wadding 6, 50% |
| guards.leather | forearm 0.35 kg, 45% |
| coat.lamellar | trunk 6 kg, 1.0 mm x1.7 iron, wadding 4, 90%; hips 2.2 kg, 1.0 mm x1.5 iron, wadding 3, 85%; thigh 1.5 kg, 1.0 mm x1.4 iron, wadding 3, 50% |
| coat.dense | trunk 9.4 kg, 1.5 mm x1.5 iron, wadding 9, 95% |
| sleeves.dense | shoulder 0.8 kg, 1.2 mm x1.3 iron, wadding 6, 90%; upperArm 0.6 kg, 1.2 mm x1.3 iron, wadding 5, 35% |
| coat.heavy | trunk 9.4 kg, 1.5 mm x1.5 iron, wadding 9 |
| curtain | neck 0.5 kg, 1.2 mm x1.2 iron, wadding 8 |
| collar | neck 0.3 kg, 1.1 mm x1.2 iron, wadding 7 |
| skirts | hips 2.7 kg, 1.3 mm x1.3 iron, wadding 8, 90%; thigh 1.7 kg, 1.2 mm x1.2 iron, wadding 7, 50% |
| pads.steel | shoulder 0.9 kg, 1.2 mm x1.2 lowSteel, wadding 3, 90% |
| arms.iron | upperArm 1.4 kg, 1.1 mm x1.2 lowSteel, wadding 4, 80%; forearm 1.4 kg, 1.1 mm x1.2 lowSteel, wadding 3, 90%; hand 0.25 kg, 0.9 mm x1.0 lowSteel, wadding 1, 30% |
| boards | shoulder 0.9 kg, 1.1 mm x1.2 iron, wadding 6, 95%; upperArm 0.6 kg, 1.1 mm x1.2 iron, wadding 5, 50% |
| arms.brigandine | upperArm 1.1 kg, 1.1 mm x1.2 iron, wadding 5, 90%; forearm 1.1 kg, 1.0 mm x1.2 iron, wadding 4, 85% |
| jacket.foot | hips 1.1 kg, 1.1 mm x1.2 iron, wadding 6, 60% |

## Each armour before and after, place by place

| kind (who) | place | before | after |
|---|---|---|---|
| mingVest (garrison) | trunk | 1.1 kg, wadding 6 | 1.5 kg, wadding 8, 95% |
| mingVest (garrison) | shoulder | - | 0.2 kg, wadding 6, 95% |
| mingVest (garrison) | upperArm | - | 0.4 kg, wadding 6, 90% |
| mingVest (garrison) | hips | - | 0.4 kg, wadding 8, 70% |
| mingBrigandine (Ming spear, shield; Green Standard (before: a cloth jacket)) | trunk | 7.5 kg, 1.4 mm x1.3 iron, wadding 8, 90% | 7.5 kg, 1.4 mm x1.3 iron, wadding 8, 95% |
| mingBrigandine (Ming spear, shield; Green Standard (before: a cloth jacket)) | shoulder | - | 0.7 kg, 1.1 mm x1.2 iron, wadding 6, 90% |
| mingBrigandine (Ming spear, shield; Green Standard (before: a cloth jacket)) | upperArm | - | 0.5 kg, 1.1 mm x1.2 iron, wadding 5, 35% |
| mingBrigandine (Ming spear, shield; Green Standard (before: a cloth jacket)) | hips | 0.48 kg, 1.2 mm x1.2 iron, wadding 7, 30% | 1.6 kg, 1.2 mm x1.2 iron, wadding 7, 70% |
| mingLongCoat (Ming musketeer (before: mingBrigandine)) | trunk | 7.5 kg, 1.4 mm x1.3 iron, wadding 8, 90% | same |
| mingLongCoat (Ming musketeer (before: mingBrigandine)) | forearm | - | 0.35 kg, 45% |
| mingLongCoat (Ming musketeer (before: mingBrigandine)) | hips | 0.48 kg, 1.2 mm x1.2 iron, wadding 7, 30% | 2.2 kg, 1.2 mm x1.2 iron, wadding 7, 85% |
| mingLongCoat (Ming musketeer (before: mingBrigandine)) | thigh | - | 1.5 kg, 1.1 mm x1.2 iron, wadding 6, 50% |
| mingEliteInfantry (elite foot) | neck | - | 0.5 kg, 1.2 mm x1.2 iron, wadding 8 |
| mingEliteInfantry (elite foot) | trunk | 9.4 kg, 1.5 mm x1.5 iron, wadding 9, 95% | same |
| mingEliteInfantry (elite foot) | shoulder | - | 0.8 kg, 1.2 mm x1.3 iron, wadding 6, 90% |
| mingEliteInfantry (elite foot) | upperArm | - | 0.6 kg, 1.2 mm x1.3 iron, wadding 5, 35% |
| mingEliteInfantry (elite foot) | hips | 1 kg, 1.3 mm x1.3 iron, wadding 8, 45% | 2.7 kg, 1.3 mm x1.3 iron, wadding 8, 90% |
| mingEliteInfantry (elite foot) | thigh | - | 1.7 kg, 1.2 mm x1.2 iron, wadding 7, 50% |
| mingElite (elite, officers) | neck | 0.5 kg, 1.2 mm x1.2 iron, wadding 8 | same |
| mingElite (elite, officers) | trunk | 9.4 kg, 1.5 mm x1.5 iron, wadding 9 | same |
| mingElite (elite, officers) | shoulder | 0.9 kg, 1.2 mm x1.2 lowSteel, wadding 3, 90% | same |
| mingElite (elite, officers) | upperArm | 1.4 kg, 1.1 mm x1.2 lowSteel, wadding 4, 80% | same |
| mingElite (elite, officers) | forearm | 1.4 kg, 1.1 mm x1.2 lowSteel, wadding 3, 90% | same |
| mingElite (elite, officers) | hand | 0.25 kg, 0.9 mm x1.0 lowSteel, wadding 1, 30% | same |
| mingElite (elite, officers) | hips | 2.7 kg, 1.3 mm x1.3 iron, wadding 8, 90% | same |
| mingElite (elite, officers) | thigh | 1.7 kg, 1.2 mm x1.2 iron, wadding 7, 50% | same |
| bannerCoat (banners) | neck | 0.3 kg, 1.1 mm x1.2 iron, wadding 7 | 0.8 kg, 1.2 mm x1.2 iron, wadding 8 |
| bannerCoat (banners) | trunk | 8 kg, 1.4 mm x1.4 iron, wadding 8, 95% | 9.4 kg, 1.5 mm x1.5 iron, wadding 9, 95% |
| bannerCoat (banners) | shoulder | 0.8 kg, 1.1 mm x1.2 iron, wadding 6 | 0.9 kg, 1.1 mm x1.2 iron, wadding 6, 95% |
| bannerCoat (banners) | upperArm | 1 kg, 1.1 mm x1.2 iron, wadding 5, 60% | 0.6 kg, 1.1 mm x1.2 iron, wadding 5, 50% |
| bannerCoat (banners) | forearm | 1.2 kg, 1.0 mm x1.3 iron, wadding 4, 70% | - |
| bannerCoat (banners) | hand | 0.2 kg, 1.0 mm x1.0 iron, wadding 2, 20% | - |
| bannerCoat (banners) | hips | 1.9 kg, 1.2 mm x1.2 iron, wadding 7, 70% | 3.8 kg, 1.3 mm x1.3 iron, wadding 8, 90% |
| bannerCoat (banners) | thigh | 1.2 kg, 1.1 mm x1.2 iron, wadding 6, 40% | 1.7 kg, 1.2 mm x1.2 iron, wadding 7, 50% |
| bayaraCoat (Bayara) | neck | 0.3 kg, 1.1 mm x1.2 iron, wadding 7 | 0.8 kg, 1.2 mm x1.2 iron, wadding 8 |
| bayaraCoat (Bayara) | trunk | 6.8 kg, 1.3 mm x1.3 iron, wadding 7, 95% | 9.4 kg, 1.5 mm x1.5 iron, wadding 9, 95% |
| bayaraCoat (Bayara) | shoulder | 0.7 kg, 1.1 mm x1.2 lowSteel, wadding 4, 80% | 0.9 kg, 1.1 mm x1.2 iron, wadding 6, 95% |
| bayaraCoat (Bayara) | upperArm | 0.8 kg, 1.0 mm x1.2 lowSteel, wadding 3, 70% | 1.7 kg, 1.1 mm x1.2 iron, wadding 5, 90% |
| bayaraCoat (Bayara) | forearm | 1 kg, 1.0 mm x1.2 lowSteel, wadding 3, 80% | 1.1 kg, 1.0 mm x1.2 iron, wadding 4, 85% |
| bayaraCoat (Bayara) | hand | 0.15 kg, 0.9 mm x1.0 lowSteel, wadding 1, 20% | - |
| bayaraCoat (Bayara) | hips | 1.6 kg, 1.1 mm x1.2 iron, wadding 6, 70% | 3.8 kg, 1.3 mm x1.3 iron, wadding 8, 90% |
| bayaraCoat (Bayara) | thigh | 1 kg, 1.0 mm x1.2 iron, wadding 5, 40% | 1.7 kg, 1.2 mm x1.2 iron, wadding 7, 50% |

## Figures of the outfits

| outfit | weight, share of body (kg at 75, helmet in) | blunt / cut / pierce | head |
|---|---|---|---|
| mingGarrison | 0.033 (2.5) -> 0.035 (2.6) | .10/.10/.05 -> .14/.20/.10 (8 mm of wadding, as the levy's jack) | steel douli .58/.87/.78, 1.6 kg -> cloth, 0.1 kg |
| mingBrigandine 0, 2 | 0.125 (9.4) -> 0.159 (11.9) | .48/.87/.72 same, now over the shoulders, half the upper arms and the hips too | same |
| mingBrigandine 1 (musketeer) | 0.125 (9.4) -> 0.175 (13.1) | same figures, now over the thighs to the knee | same |
| mingBrigandine 3, 4 (lamellar) | 0.150 (11.3) -> 0.151 (11.3) | .60/.83/.85 same on the trunk, now over hips and thighs to the knee; no iron on the arms any more | pointed 1.4 kg -> the brimmed iron hat, 1.6 kg |
| mingEliteInfantry | 0.160 (12.0) -> 0.231 (17.3) | .48/.87/.72 -> .58/.91/.74 (the elite's own coat) | the mid man's brimmed iron hat, 1.6 kg, .58/.87/.78, open, over the neck curtain (12-25, owner) |
| mingElite | 0.270 same | same | same |
| greenStandard 5-8 (new designs, before 1750; the card) | 0.033 (2.5) -> 0.159 (11.9) | .10/.12/.05 -> .48/.87/.72 | straw hat -> iron douli 1.6 kg |
| greenStandard 0-3 (the men of 1841) | same | same | same |
| bannerArmour | 0.220 (16.5) -> 0.255 (19.1) | same figures; a shoulder board over half the upper arm, forearms and hands now bare | same |
| bayara | 0.190 (14.3) -> 0.284 (21.3) | same; shoulder boards; arms from steel lames (.55/.98/.93) to brigandine at .73 and .67 of the coat's thickness | same |

Not carried by the simulation: the leather forearm guards weigh 0.35 kg but stop nothing (it knows no hide as armour); wrist cloths, leg cloths and the scarf are cloth.
