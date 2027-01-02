# The drawn man's shape (BodyForm, 25 December)

What was measured, what was mended, and what was left. Code: `Assets/Hacs/Viewer/Body/BodyForm.cs`, called by `BaseBody` (`Shaped`). Tests: `dotnet test unity/dotnet-body`.

## Where the shape comes from

- **Skeleton** (`Sim/Core/Body`, `Rig.BindPoints`): joint places and lengths. Measured sound, not touched: hip 0.530 of height, knee 0.286, shoulder joints 36.8 cm apart, hip joints 18.6 cm (standard man, 1.742 m drawn).
- **Skin of a man drawn in full** (`BaseBody`): a blend of seven modelled builds laid on the skeleton (`Family`), eased into the sim's rings down the limbs. The faults below are here.
- **Lofted clothes** (`Viewer/Armour/Loft`): tubes on the sim's rings, then fitted to the skin point by point (`FitCloth`): soft cloth is moved out to clear the skin and drawn in to lie on it, no further in than 0.7 of its ring (`fit.tightest`), standing off by its looseness. So the clothes follow the mended skin of themselves; what they did not do is in "The clothes' cut" below.
- **Crowd men** (a battle of more than 8: all but each side's lead): the crowd's base mesh (`BaseBody.BuildCrowd`, 1846 points, no modelled builds, laid on the sim's rings) under the same lofted clothes at half the sides and rows (`BodyRendererCrowdDress`). The plain ring loft (`LoftBody`, low detail) is only the stand-in while a dress is being built.
- **Kits** (`*.kit.bytes`): modelled over the page's dump of the standard man (`Tools~/blender/assets/armour/common/dump_body.mjs`), bound to the rig's bones, let out by `KitBodies.GirthOf` (the body record, not the skin). They hide the skin under closed pieces by covers.

## Numbers (bare, at rest; cm; the armour kits' three builds of the Li Rusong preset)

| | standard 75 kg, old | mended | slim 69 kg, old | mended | stout 119 kg, old | mended | a man (about) |
|---|---|---|---|---|---|---|---|
| across the deltoids | 55.6 | 51.4 | 46.3 | 43.8 | 60.5 | 54.5 | 49 to 51 at 75 to 85 kg |
| shoulder top at 23 cm out (m) | 1.391 | 1.378 | 1.354 | 1.294 | 1.405 | 1.393 | falls 5 to 7 cm from the acromion to the edge |
| chest | 101.8 | 101.8 | 93.5 | 93.4 | 121.6 | 120.1 | 98 to 106 |
| waist | 69.3 | 76.2 | 73.8 | 76.5 | 106.3 | 106.3 | 78 to 84 lean |
| thigh, middle (0.70 m) | 52.8 | 52.9 | 50.9 | 51.0 | 72.7 | 72.8 | 53 to 55 |
| lower thigh (0.56 m) | 34.4 | 39.8 | 33.9 | 39.3 | 48.1 | 55.7 | 40 |
| knee (0.50 m) | 33.6 | 36.8 | 32.0 | 35.0 | 44.7 | 48.8 | 37 to 38 |
| calf (0.36 m) | 36.0 | 36.0 | 33.8 | 33.8 | 47.0 | 47.1 | 37 to 38 |
| ankle (0.14 m) | 19.6 | 19.6 | 19.0 | 19.0 | 24.3 | 24.3 | 22 |

The "about" column: the source is the US Army's survey of 4,082 men, ANSUR II (Gordon et al., *2012 Anthropometric Survey of U.S. Army Personnel: Methods and Summary Statistics*, Natick TR-15/007, 2014; the public data file is at Penn State's Open Design Lab). Its male means as the writer remembers them, NOT read off the report on the day (no download was allowed; a search found the report and the measures' names but not the table): bideltoid breadth 51.0, chest 105.9, waist at the navel 94.1, thigh 62.5, lower thigh 41, calf 39.2, ankle 22.9, neck 39.8, at a mean of 175.6 cm and 85.5 kg. The column scales those to this man's 75 kg where girth goes with weight (waist, thigh). The shoulder's fall and the knee have no figure in it: they are from life drawing. Check the report before quoting any of it.

## What BodyForm does (1 January 2027: by the man's own numbers)

The man (`BodyForm.Man`): his height, his BMI (the face record's; from his segments' muscle and fat where there is none), how starved he is, his sex. A girth is a soldier's of his sex (ANSUR II) brought to his height and weight (`Girth`, `Neck`). Each place is measured as a tape would: the skin's triangles cut by a plane (`Section`).

1. Shoulder: the deltoid's side at `DeltoidOverJoint` plus his own arm outside the joint, the corner rounded; then shoulder and the pit of the throat eased (`Ease`, each point toward its neighbours), so trapezius, shoulder and deltoid are one line.
2. Waist, the lower thigh and the knee as before; the small of the back no deeper than `BackHollow` under a rule from shoulder blades to seat.
   Then `Trunk`, which tells the builds apart at ten metres: ribcage and breast before, shoulder blades behind; an old man's (45 to 78) stoop, sunk chest, flat seat and let-down belly; a heavy man's (20 to 36 percent fat) breast, belly and flanks; a woman's hips, waist, narrower shoulders, finer neck and arms.
3. Calf and ankle brought out to his girths, more behind than before (`Shins`).
4. Arms (`Arms`): upper arm, elbow, forearm, wrist to his girths, and the section's depth over its width to an arm's (`deep`): the older builds' upper arm was a blade half as deep as wide, the crowd's women had half an arm.
5. Neck (`NeckAndTrapezius`): collar bones, the pit of the throat and the trapezius beside the neck are let down 2.6 cm (the pit stood 2 cm under the chin; a man's stands 8), the column above drawn out to his own girth (36.4 cm at 66 kg, 39.3 at 82; it was 32 and 33). Then its top is run up under the head again (`BaseBody.NeckUnderHead`): at the sides and the nape it keeps its girth nearer up to the head and stands 4 mm out over the hem of the head's skirt (`OverHem`), so no lip shows; the head's shader turns to the neck's skin a centimetre above that line (HacsUrpForward.hlsl, `nape`).

No joint and no bind frame moves; the bone weights are made from the points as placed, so they are the old ones bit for bit. Hands and feet are fitted to the skin's own wrists and ankles when they are made, so they follow.

| cm, drawn | neck (at the larynx) | ankle | calf | wrist, elbow, arm |
|---|---|---|---|---|
| 66 kg, was | 32.1 | 18.6 | 33.1 | his |
| 66 kg, now | 36.4 | 20.9 | 36.1 | his, round |
| 82 kg trained, was | 37.1 tapering to 30 | 20.3 | 38.0 | |
| 82 kg trained, now | 39.3 | 22.2 | 39.7 | |

## The clothes' cut (`BodyForm.Cut`, `-bodyFormCut`; off until seen in the editor)

Measured with the C# loft itself outside Unity (below), standard man, dressed, eight outfits: on the mended skin the clothes already change of themselves. The sleeve's head no longer stands in a point beside the coat (the old deltoid pushed it up), and the dressed shoulders narrow by 0.4 to 1.0 cm only (blue coat 50.6 to 50.0 cm). Two things the fit did not do, added in `FitCloth` and run only with the switch on and on a mended man:

1. **The sleeve's head closes on the shoulder.** A sleeve's rings over the joint (t under 0, to `LOFT.sleeveHead`) may be drawn in past `tightest`, to half of it at the top, so the head lies on the deltoid as a cap.
2. **A belt draws the cloth in.** Where a belt or rope is tied round the trunk, soft cloth under it keeps 0.3 of its stand-off, easing back over a tenth of the trunk above and below: the robe blouses over the belt and flares under it, and the belt lies on the cloth, no hoop round a tube.

The skirt over the thigh in a lunge: with the skirt's own bones (`LoftSkirts`, `SkirtBones`) it already opens over the forward thigh, near and crowd; nothing was changed there.

## The crowd (`BodyForm.Crowd`, on; `-bodyFormCrowdOff`)

The crowd's base mesh is mended by the same calls, not a point or a triangle more.

## The crowd's skirts over the thighs (on; `-hacsCrowdOwnLine` goes back)

A crowd man's pieces have half the sides: a skirt's ring six, a point before the middle, one at each flank, none before a thigh. Two faults came of it, old ones, seen in every big battle: standing, the thighs showed through the front of robes, mail skirts and coats in patches; striding, the raised thigh came through whole.

1. **Standing** (`FitCloth`, `CrowdSpans`): the fit moved each worn point out along its own line only, and the straight side between two fitted points cut across what swells between them. A crowd point now also holds its half of the side to either neighbour clear: in the ring's own measure, where its sides are a regular polygon's, a skin point at the angle `turn` from it asks the ring out by `cos(span - turn) / cos(span)` of its distance. Skin of the same kind only (an arm's cloth the arm, the trunk's the rest), as far aside as 10 cm.
2. **Striding** (`BuildMain`, `LoftDetail.HalfThigh`): a skirt reaching half way down the thigh keeps all its sides in the crowd, as long robes already did, so a point stands before each thigh and goes with it. This costs triangles: the eight outfits' crowd men go from 1348..1815 to 1435..1927, the belted robes most (commoner 1381 to 1552, wokou 1805 to 1927), the red coat 1469 to 1492.

Not mended: the near man's coat hem over a raised thigh (the red coat aiming). The coat's skirt and the trousers under it lie 2 mm apart as fitted and slide up to 1 cm over each other in a lunge (measured); giving the coat the leg's skin's weights made the slide larger, not smaller, and was taken out again. What it needs is room between the two layers at the hem, in `FitLayers`.

## The harness (`unity/dotnet-body/loft`)

`ArmourPipeline.Build` runs outside Unity on the viewer's assembly compiled without the editor (the lanes' `compile.sh`): nothing of Unity's is called on that path but `Resources.Load` for the loft's tables, which the harness puts in by reflection. `dump_dressed.mjs` writes each man's body, base and dress records from the page; the harness dresses him near and as a crowd man, old and mended, poses him with the skirt bones, and writes JSON for the offline renderer. About 120 MB, seconds a man. A kit's man is not built there (`KitShelf` is Unity's). How to start it: `unity/dotnet-body/loft/README.md`.

## Kits

A kit file's `body` says what it was modelled on. `"standard"`: its wearer keeps the old skin (`BodyRecord.KitShape`). `"standard-mended"` (`KitBodies.Mended`): the wearer is mended like any man. The mended dump for modellers: `python unity/dotnet-body/tools/mended_dump.py bodies.json <skins dir> bodies-mended.json`, the skins written by `HACS_BODY_OUT=<dir> dotnet test unity/dotnet-body`.

### Which kits could move to the mended body (measured at rest: `view REPO any.json x.png kits`)

The skin points under each kit's cloth that the mended skin would push through it, on the standard man:

| kit | would come through | what it needs |
|---|---|---|
| KnightBascinet (14th-century knight), SamuraiTosei | nothing | only its `body` renamed and a look in motion |
| KnightGothic | 8 points a thigh, 6 mm | the cuisse's lower edge let out 6 mm |
| BrigandineFamily (the Ming and Qing) | waist and seat 10 mm, shoulder 6, boots 3 | coat's waist let out 1 cm, sleeves' heads 7 mm, boots 3 mm |
| SamuraiFamily | waist 13 to 14 mm, breast 10, shoulder 8, forearm 8, thigh 13 | do and cuirass waist 1.5 cm, kote 1 cm, haidate 1.3 cm |
| EuroFamily | waist 18 mm, thigh 14, breast and shoulder 9, hose 4 | fauld, backplate and mail skirt 2 cm, hose 4 mm |

## The view (`unity/dotnet-body/view`)

`Hacs.Body.View.exe REPO BATTLE.json OUT.png [men=..] [views=20,90,200] [pose=rest,fight] [shape=old,new] [px=] [from= to=] [wide=] [crowd] [bare] [clay] [trace]`: a battle's men as the game dresses them, their heads and their skin's maps, at rest and as the fight has them, a row a man; prints his girths. Ten seconds for a sheet. Skin drawn blue is the inside of something: a hole.

## Left

- An elastic waistband still shows a spot of the flank about 1 cm across in a deep stance (it was 5 cm): one triangle runs from under the band's edge to over it.
- A very fat man's (over 200 kg) arm bands and waistband tear.
- The sleeve is its own tube beside the coat's: the notch at the shoulder seam is less, not gone.
- Slim man's shoulders: 43 cm is his small frame's joint span, the skeleton's.
