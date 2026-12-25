# The Europeans' wardrobe: one family of parts (owner, 2026-12-25)

Source: `unity/Tools~/blender/assets/armour/euroline/family.py`. One file a level, `EuroFamily.{near,crowd,far}.kit.bytes`; an outfit is a list of its parts and four colours
(`KitRecipes.cs`, `KitRecipes.Euro`). Mend a part once and every man who wears it is mended. Photographs: `aw-reference-images/armour/european-armour`, by number; they are private and never go into this repo.

Units: J jack foot, B brigandine foot, P breastplate foot, M mail foot, F foot of 1200.

| Part | What | Photograph | Units |
|---|---|---|---|
| lHose, rHose; lShoe, rShoe | wool hose, folds at knee and ankle; low turned shoes, tied | 29, 75, 77 | J B P M F |
| quilt.collar, lSleeve.quilt, rSleeve.quilt | the quilted coat's collar and sleeves, stitched slanting | 29 | J B P M F |
| lSleeve.puff, rSleeve.puff | the same with the head stuffed out | 57, 59, 71 | J (Gascons of 1503) |
| quilt.body, quilt.yoke | its body; of it, what shows round a brigandine | 29 | J P M F; B |
| quilt.hem, quilt.skirt, quilt.laces | its foot under a brigandine, open at the sides; its skirt under a plate; its laces | 29 | B; P; P |
| jack, jack.laces | linen in upright channels, bound hem | 56 to 64 | J |
| brigandine, brigandine.straps | leather over plates, copper rivets in threes and ones, buckled before | 29, 91, 92 | B; straps also J |
| mail.coat, lMail.sleeve, rMail.sleeve | to mid-thigh, sleeve to the elbow | 94, 95, 97 | M F |
| mail.cape, quilt.cape | wide collars over neck and shoulders | 59, 60; 63 | J (cape of linen: a levy); mail.cape: nobody yet, it would add protection |
| mail.collar, mail.skirt | lifted from the bascinet knight's file as shipped | knight's | nobody yet; for the men-at-arms |
| surcoat | wool, to the knee | 93 to 95 | F |
| breast, back, fauld, breast.straps | dented plates of a common smith | 29, 84 | P |
| helmet.kettle, .sallet, .nasal | two halves with a keel; ribbed brow, open face; nasal bar and toothed brow band | 29, 63; 29; 94, 96 | J B M; J B P; F |
| helmet.coif, .mail, .linen | what is worn under them, or alone | 29; 96; 56, 64 | all; F; archers without a helmet |
| belt, hipBelt, belt.low, belt.over | at the waist, on the hips, under a plate, over a surcoat | 29 | by outfit |
| purse, knife | at the belt; near and crowd only | 29, 59 | by the man (`KitRecipes.LeftOff`) |

The brigandine's rivet rows behind follow its plates (92); no photograph shows a man's back in one. All is cut on the mended body (branch body-shape).

## Bones

Everything round the hips hangs on the one ring of the bascinet's mail skirt (`bascinet/skirt.py`), so no two of these cross. A harness drawn in at the waist (k80) has its own.

## In the simulation (armourbuild.json `parts`)

| part | place: weight both sides, plate, quilting (mm), share covered |
|---|---|
| quilt.coat | trunk 0.9 kg, quilting 5; shoulder 0.15 kg, quilting 5; upperArm 0.35 kg, quilting 5; forearm 0.3 kg, quilting 4, 85%; hips 0.2 kg, quilting 5, 70% |
| quilt.skirt | hips 0.1 kg, quilting 5; thigh 0.4 kg, quilting 5, 50% |
| brigandine.coat | trunk 5.2 kg, 1.2 mm x1.3 lowSteel, quilting 6, 95%; hips 1.2 kg, 1.0 mm x1.1 lowSteel, quilting 6, 70% |
| plate.breast | trunk 5.3 kg, 1.8 mm lowSteel, quilting 6, 92% |
| plate.fauld | hips 0.7 kg, 1.2 mm lowSteel, quilting 6, 40% |
| mail.coat | trunk 4.6 kg, 1.2 mm mail, quilting 6; shoulder 0.8 kg, 1.2 mm mail, quilting 6; upperArm 0.9 kg, 1.2 mm mail, quilting 5, 85%; hips 1.4 kg, 1.2 mm mail, quilting 6; thigh 1.1 kg, 1.2 mm mail, quilting 3, 50% |
| mail.coif | neck 0.45 kg, 1.2 mm mail, quilting 3 |
| surcoat | trunk 0.4 kg; thigh 0.4 kg |
| jack.light | trunk 1.25 kg, quilting 6; shoulder 0.13 kg, quilting 3; upperArm 0.3 kg, quilting 3, 95%; forearm 0.2 kg, quilting 3, 85%; hips 0.5 kg, quilting 6; thigh 0.82 kg, quilting 6, 50% |

Estimates: the quilted coat's weight, the jack's cloths on the sleeves, the back plate. The jack: 12 cloths on the body and 6 on the sleeves, 0.25 kg a square metre and cloth, over 0.85 and 0.42 m2 of this model.
Not carried by the simulation: hose, shoes beyond their own cover, belts, purse, knife, the surcoat's wool (it weighs, it stops nothing).
