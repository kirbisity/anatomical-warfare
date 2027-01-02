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
| helmet.great | flat-topped great helm, a cross of bars at the sight, breaths | 01 to 04 | the orders' brothers |
| surcoat.brother, surcoat.pale | the surcoat with a cross sewn before and behind; parted in two colours | 02 to 04 | the orders' brothers |
| lMail.long, lMail.leg | mail to the wrist; mail hose | 01 to 04 | the orders' brothers |
| lSleeve.slashed, lHose.slashed | stuffed sleeves and hose in bands of two colours, one colour below the knee | 20, 21 | landsknechts |
| cloak | white half circle of wool on three chains of hinges from between the shoulders, a cord across the breast, the cross on its left shoulder; it lies on seat, thighs and horse | 01, 04 | knights of the Temple, not sergeants |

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

## The knights (knight1480.py with k80/, whiteharness.py, marks.py)

White steel is zone `steel_white`. How far a kit is let out for a stout man: 1.05 with k80 parts, 1.10 with k00 parts (not measured on the heavy man).

| Part | What | Photograph; what is inferred |
|---|---|---|
| helmet.k80.bowl, .visor, .nape | the sallet of 1480, its visor and the lames of its tail | 13, 14, 78 |
| helmet.k80.plume, helmet.k00.plume | ostrich feathers in a brass socket (third colour) | 08; no photograph shows one on a sallet |
| k80.bevor, k80.collar | bevor; the plate at the neck's root | 13, 14 |
| k80.breast, k80.back, k80.belt | fluted breast with stepped plackart; fluted back | 13, 14; 83, 85 |
| lK80.pauldron, rK80.pauldron | laced, unequal: the right one cut away for the lance; leaves over breast and shoulder blade | 13, 14; behind 88 (later) |
| k80.lanceRest | on his right | 14 |
| lK80.arm, rK80.arm | with winged couter; the two narrow plates inside the bend are ours, so that no wide gap of cloth stands open | 13, 14 |
| lHand.k80, rHand.k80 | gauntlets, closed | 13 |
| k80.fauld, lK80.tasset, rK80.tasset, k80.mail | four hoops, pointed tassets, a hem of mail | 13; tassets 30; the small fan behind 85, 88 |
| lK80.leg, rK80.leg, lK80.sabaton, rK80.sabaton | open behind the thigh; the points shorter than the real long ones | 13, 15 |
| helmet.k80.armet, .armetVisor, k80.gorget | an armet of about 1510 | skull, comb, pointed visor, one sight, breaths: 05, 08, 36, close helmets of later in the century. Inferred: the cheek-pieces' seam at the chin and the round plate at the nape, from the Metropolitan Museum's descriptions; the date of the whole form; no photograph of an armet itself |
| k00.breast, k00.back, k00.fauld | the white harness of 1415: closed cuirass and five hoops | 31 has the globose breast under its cloth; the closed back and the hoops from RESEARCH (white harness), no photograph |
| k00.covered, k00.covered.straps | red cloth over plates; the crossed straps behind as on the bascinet knight | 31 |
| all other k00 parts | the bascinet knight's own, point for point | |
| k00.tabard.england, .albret; helmet.crown | cloth in arms; a gold circlet with lilies | none; see below |
| k80.base.cordoba, .nemours, .order, .france | pleated skirts, worn in place of fauld, tassets and mail hem | none: the fashion of 1500 to 1525. Open before and behind for the saddle, after what the Metropolitan Museum says of its steel skirt made in imitation of the cloth one (22285: arched cut-outs front and back, to sit a horse; read as quoted by a search, no picture seen); length and pleats ours |
| k00.billets | eleven billets of white cloth | none |

**The arms.** England quartered with France, and a crown on the bascinet: accounts of Agincourt. Albret, France quartered with plain red from the 14th century: fr.wikipedia, Maison d'Albret.
Beaumanoir, blue with eleven silver billets 4, 3, 4: fr.wikipedia, Maison de Beaumanoir. Córdoba, gold with three red bars: blason.es. Nemours, silver with a red lion quartered with red with a gold lion: the
arms of the Armagnac branch; the blue label some of it bore is left off, as nothing was found for Louis himself. Francis I in blue with gold lilies: the arms of France; what he wore at Pavia was not found. The white
cross on red of the Order of St John: general knowledge. Bemborough: no arms found, so he has none.

**In the simulation** all of marks.py is cloth and stops nothing, and a man in a pleated skirt keeps the protection of the hoops and tassets it covers. The armet's weight, 3.58 kg, is the
mean of three in the Metropolitan Museum: 25.188.21 (about 1500 to 1510) 3655 g, 14.25.584 (about 1510 to 1515) 4350 g, 1985.259.3 (about 1520) 2721 g. Its thickness was not found: it takes the sallet's and bevor's.
