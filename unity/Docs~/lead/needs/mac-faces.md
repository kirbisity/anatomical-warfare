# Mac lane 2: faces and expressions as drawn

Branch `mac/faces` (from `unity-port/pilot-next`). Scope: the look of the photo heads (`Viewer/Face`, the `Hacs/Face` shader) and their
expressions in fights (`Viewer/FaceLife`). Nothing in `Sim/**`, `Menu/**` or the hub's folders was changed.

## How faces are built and driven today (survey)

- **Head.** `HeadGeometries.Build` (face.js buildHead, photo path): a lattice head (`HeadLattice`) mixed from the base heads of the man's
  set (`FaceBases`), his reference face's own residual, the cast's jitter and the body's morph (`FaceMorph`: gaunt, full, defined,
  square, sag from bmi, smi, body fat, exercise, frame, age), plus two ears (flattened 12x10 spheres). A crowd man gets his template's
  coarse head painted in vertex colours.
- **Skin.** `Hacs/Face` (built-in pipeline, gamma): the face's photo albedo (1024x512 atlas, neutral grey outside the face) times
  the cast's skin, the base head's relief map plus the face's own fine normal map, pores, wrinkles, stubble, freckles, moles,
  redness, the painted scalp and beard density, painted eyelids, a mouth band with teeth, and a gaze slide of the photo iris.
  **No hair mesh**: every head's hair is painted on the scalp.
- **Expression.** The recorder runs faceexpr.js and writes each near man's ten channel weights (fury, fear, shout, pain, calm,
  frown, press, smirk, jawLeft, jawRight) and the rig's targets (lid, mouth, brow, flush, damage) in the replay's EXPR block.
  `HeadFace` eases the rig (`FaceRig`: blinks, gaze wander, the wince), mixes the weights and moves the head's lattice points
  (`HeadExpressions` / `FaceSolver`: bone moves on 22 facial bones, solver.js FACE_EXPRESSIONS). Driven per frame by
  `HeadRenderer.Drive`. Sim state behind them: `fighter.fear`, `panicked`, `adrenaline`, `rage`, a charge, `hitAt`, wounds
  (hurtShare), maiming shock, voices (orders, cries, screaming), `stun`, `punch`, `stamina`, `concussion`/`knockdowns`/head damage,
  `state` (`down`/`out`).
- **Capture tools.** `FaceCapture.Capture` shoots a replay man's head at 0.7 m; in several pilot shots the camera lands inside a
  weapon or a helmet, so it can't judge faces. Added `FaceCapture.Sheets` / `SheetsTo` (below).

## Ranked gaps (worst first: how much each hurts at game distance and close up)

1. **A milky blue-white veil over every face in a dim place.** The skin's specular reflected Unity's default procedural skybox
   (`Battle.unity` keeps Default-Skybox as the reflection source), a sky no place draws. In the duel's hall at night (official
   look 2, a moon at 0.35) it outshone the place's own light: brows, lids, nose and lips came out frosted, and the whole face grey
   and plastic. The veil also varied from run to run. In Sarhu's daylight it is only a faint grey sheen. The worst fault close up
   wherever the place is darker than that default sky: halls, night, dusk. **Fixed.**
2. **No hair volume.** The hair is painted on the scalp only: women, long-haired men, topknots and queues all read as cropped
   heads, and beards are a painted density with no volume. Hurts the silhouette at any distance. **Not fixed**: the web's
   hairmass.js, hairlocks.js and hairswing.js are about 4,600 lines. It needs its own lane: port the builders, or use Unity hair
   cards from an asset (needs the owner's yes). HRPL already carries `HairStyle`, `HairLength`, `HairScalp` and `FacialHair`.
3. **Expressions too slight to read.** The page caps each situation well short of the shapes' full ("no cartoon"). At 4 m a
   snarl, fear or a grimace was a pixel or less. **Fixed**: `HeadRenderer.ExpressionGain` 1.5 on fury, fear, shout and pain;
   idle life is unchanged.
4. **The bruise turned the whole face plum.** The page lerps the whole skin 60% toward 0x9c3b48 at full head damage, so a dazed or
   dead man looked like another people. **Fixed**: blotches round the eye sockets, cheekbones and brow, uneven left and right.
5. **The flush of effort was never drawn.** The EXPR block's flush was eased by the rig but unused on photo heads. **Fixed**:
   cheeks, nose and ears redden with it.
6. **Skin without warmth.** The page's wrap lighting was grey at the terminator. **Fixed (lightly)**: the light let through the
   skin comes out red-shifted (`_ScatterTint`).
7. **Dead eyes.** There was no catchlight. **Fixed**: a small sky glint on each cornea, which moves with the gaze and is covered
   by the lids.
8. **Khaki teeth and a flat mouth.** **Fixed**: ivory teeth, and a mouth inside that darkens toward the throat, wet.
9. **Age read weakly.** At 75 the skin looked 30. **Partly fixed**: age lines twice as deep in colour and relief. The face's
   sag stays the morph's.
10. **Ears are flattened spheres.** They show at 3/4 and in profile. **Not fixed**: the ear geometry is pinned by the port's
    parity tests (FaceTests). Moving it off parity is the lead's call; a sculpted ear mesh would replace it.
11. **Builds and peoples.** The seven builds read, subtly (E hollow-cheeked, F3 and F4 jowled and wide). Peoples come from the
    photo albedo and read well once the veil is gone. No change.

## Done (commits on `mac/faces`)

- Face studio (`FaceLife/FaceStudio.cs`, `FaceLife/HeadRendererStudio.cs`): a head built and posed without a replay, on the
  battle's own mesh, block, face and shader path. It has a neutral spread (20 peoples, 4 ages on one face, the 7 builds on one face)
  and the 14 expressions the code supports, at the strengths the game drives them.
- `FaceCapture.Sheets` (batch) / `SheetsTo` (live editor): front, 3/4, and a game view (4 m off, in the pixels a 1080-row
  40-degree screen gives the head). Labelled sheets come from `aw-logs/faces/sheet.py`.
- `Hacs/Face`: the sky reflection is the place's own ambient (probe in the official look, Unity's flat ambient in the classic),
  red-shifted scatter, flush, blotch bruise, catchlight, teeth and mouth, deeper age lines.
- `HeadFace.Gain` / `HeadRenderer.ExpressionGain` = 1.5. At a gain of 1 the solver is the page's to the bit; FaceDriveTests still
  pin it.

## Proof

- Sheets (not committed; in `~/Documents/unix_workspace/aw-logs/faces/`): `before-day/sheets/` and `after-day/sheets/`
  (Sarhu, open air, low sun; the comparable pair), `before/sheets/` and `after/sheets/` (the duel's hall at night).
- `unity/Docs~/lead/proof/mac-faces/`: before/after JPGs (neutral peoples, ages and builds, expressions close up, expressions at game
  distance).
- Tests: `Viewer/Tests/FaceStudioTests.cs` (5: sitters build, the seven builds go gaunt to full, the gain is stronger and 1 is
  the page's, shout/pain/dead open the mouth and blink/dead shut the lids, the bruise and flush reach the drawn head over its own
  skin colour). Full Viewer EditMode (batch, -nographics): **476/476 passed, 0 error CS**. In the live editor with graphics, 9
  tests outside the faces (CrowdLod, HandsFeetDraw, HorseTack) fail on a null material and 4 are inconclusive: they are written for
  -nographics.
- The proof JPGs are `1-peoples-front`, `2-ages-builds-34`, `3-expressions-close` and `4-expressions-game` (Sarhu daylight), and
  `5-hall-veil` (the duel's hall at night, where the veil was worst). Since review 1 these files compare review 1's state with its fixes; `5-hall-veil` became `5-hall-night`.

## Left

- Hair volume (gap 2): the biggest gap left. Decided: own hair cards, in its own lane after this one.
- Ears (gap 10): done, sculpted (D60).
- The skin is still one Standard lobe plus a wrap; a second, sharper specular lobe (oily T-zone) and cavity occlusion would help
  close up.
- `FaceCapture.Capture` (replay close-ups) puts the camera inside props in several pilot shots; the studio sheets replace it for
  judging faces.

## After the Fable review 1, part A (2026-12-13)

Each item of `aw-logs/review/fable-review-1.md` part A, in its order. Judged against `reference-images/portraits` (master-sheets,
ai-nationality-composites) in the live editor loop.

| # | Review call | Done |
|---|---|---|
| gain | Per part: brows, lids, jaw 1.5; fury's and pain's lips ~1.2; fear's inner brow ~1.3 | `HeadFace.LipGain` / `FearBrowGain` (`HeadRenderer.LipGain` 1.2, `FearBrowGain` 1.3). The parts are compiled as their own shapes (`FaceTables.PartChanges`, `FaceSolver.CompileShapes`) and blended in three extra slots that weigh the part's own gain less the whole gain (`HeadExpressions.SlotFuryLips`..`SlotFearBrowIn`). At gain 1 every slot is 0 and the offsets are the page's to the bit (FaceDriveTests, and a new test over all 14 poses). |
| 2 | Jowl shelf at mouth height | `FaceMorph.HeadPointDrawn` (battle heads only, `HeadGeometries.Build(drawn: true)`): cheek fill cut to a third, side push below the mouth 40% less, the widest point at the jaw's angle, more under-chin fullness running into the neck. The page's `HeadPoint` stays for the parity tests. |
| 3 | Age | Hair greys hair by hair (salt and pepper; `HeadRenderer.HairGrey`: none at 38, about half at 55, 0.95 by 72) to a neutral grey white (0.64, 0.65, 0.67), not the page's 0x9a958e. Also fixed a viewer bug: `Tint` capped the hair at the skin's own colour channel by channel, so grey or fair hair came out skin-hued blond. Brows grey with the hair. The hairline thins from 55. From 45: hooded upper lids and eye bags (geometry), jowls and cheeks sag, a nasolabial fold (shade and relief), lower-lid bags, mottling and age spots, lips paler. |
| 4 | Mouth and teeth | Teeth (0.78, 0.72, 0.62) under the place's light, the upper lip's shadow over the top third, darker toward the corners, soft gaps, a lower row once the jaw is well down (shout), the inside occluded. Men's lips 30% less saturated (old lips too). The lower lip's bulge is the gain's (1.2). |
| 5 | Night: flat, catchlight with no light | Catchlight scaled by the key light and sky. Under a weak key (a moon) the wrap is 0.3, the flat ambient is shaped by the key's side, and a faint warm fill comes from the other side. A second, sharper specular lobe (about smoothness 0.6, weight 0.25) on the forehead, nose and cheekbones (`Oily` in a custom surface output). |
| 6 | Eyes | Catchlight smaller and different in the two eyes, whites a sixth brighter and less skin-tinted, the inner corner a grey pink. |
| 7 | Under-nose black smear | The albedo under the nose, under the brows and on the forehead is held to no darker than a share of the cheeks' tone (spanish-m3's forehead patch included). |
| 8 | Symmetric bruise | One side full, the other at 0.3 (by seed), a dark blue-purple core and a yellow-green rim, the struck side's lid at least 0.3 down, one off-centre brow patch, and a swollen sheen. It shows on dark skin as darkening and sheen. |
| 9 | Ears | The owner's call (PARITY D60): `HeadGeometries.SculptedEar`, 154 triangles (helix rolled over the scapha, antihelix, concha down to the canal, a soft lobe, the back closed onto the head, cavities shaded by vertex colour), on every head. The page's sphere (`Ear`) is kept for reference only. |
| 10 | Flush, lasting redness | A faint lasting redness on cheeks, nose and ears on every skin, and the effort flush 1.2x (ears too). |
| 11 | Capture | One head size for every place (`FaceCapture.StudioRadius` 0.0955, so the night game cell is the day's size). The 3/4 view is pulled back, a true profile cell is added, and the neck is framed in. |
| hairline | Stopgap before hair volume | The hairline broken by a 2D noise about 5 mm deep, with finer noise over it. |
| jurchen-m4 | Hair wrong | **Viewer, not people data.** Every Jurchen unit's look in roster-cards has hairColor #120d0a (black), and the game paints the look's colour over the face's own. The studio sheets used the web manifest's own hair for the face (jurchen-m4 #584e46, a grey brown measured off the composite's shaved pate), and the `Tint` cap turned that pale. The studio sitter now wears the roster's colour. The manifest's hair for jurchen-m1, m2 and m4 (#56-#58 grey brown) is still wrong as a fallback: see the needs table. |

Sheets (not committed): `aw-logs/faces/after2-day/sheets/` (Sarhu daylight) and `aw-logs/faces/after2/sheets/` (the duel's hall at
night). Each sitter gets front, 3/4, profile and game-view cells. Compare with `after-day/` and `after/` (the state the review judged). Proof
JPGs in `unity/Docs~/lead/proof/mac-faces/` compare review-state with now: `1`-`4` and `5-hall-night`, plus `6-profile-ears`.

Tests: FaceStudioTests has 6 new tests: the per-part gains and gain 1 equal to the page's over all 14 poses; the jowl moved to the jaw's
angle; grey hair and the uncapped tint; the Jurchen sitter's black; the sculpted ear, 85 vertices and 154 triangles a side, facing out.
FaceStudioTests is 11 in all, and the Face* fixtures are 52/52. Gate (batch, -nographics, after the live editor quit, on `f2a48250`
plus this lane's commits): the full Viewer EditMode set is **636/636 passed, 0 error CS**, and the face fixtures 52/52 with the ear test
added. The whole project run (5098 tests) has one failure outside this lane, in the hub's Sim:
`Hacs.Sim.Tests.SimStepSeamTests.TheYardsPartnerThinksNothing_IsSimulatedInFull_AndIsSteppedByTheYardOnceAStep` ("Expected (0.25, 0.5)
But was (0.25, 0.5)", from the w3f merge).

### Tests the hub removes (D60)

None. No test pins the ear's shape: FaceTests, FaceDriveTests, FaceLifeTests and HelmetFitTests all pass with the sculpted ear (the
painted-head golden checks the skull and the scalp, not the ears' points).

## After the owner's look at the interim proof (2026-12-13)

| # | Owner's call | Done |
|---|---|---|
| shout | A gasp (a tall dark oval), not a war cry | `FaceTables.ShoutCry`, a lane-2 shape added over the shout in its own slot (`HeadExpressions.SlotShoutCry`, weighed by `HeadFace.ShoutCry` times the gained shout; `HeadRenderer.ShoutCry` 1): corners out and a little down, the upper lip raised off the upper teeth, the lower lip down off the lower, the jaw a little less dropped, brows down and in, nostrils flared, cheeks up, eyes narrowed. The shader draws the cry's opening wider and squarer (`_MouthBare.w`). At gain 1 the cry is 0: FaceDriveTests and the all-poses page test are untouched. No other pose changes. |
| ears | Flat tabs from the front | `HeadGeometries.SculptedEar`: the front (tragus, helix root) sits on the head and the shell opens back at `EarAngle` 20 degrees (the old code had the free edge in front), the rings lower, the helix a thicker roll. Each ear is a little redder, the rim most. The rim lets the light through: vertex alpha is the thinness (`EarThin`), and the skin's lighting adds a red back light. No painted hair on the ear's shell. Checked front, 3/4 and profile. |
| jurchen-m4 | Hair dark brown, not black | Two viewer causes. (1) `Tint` had a floor of 0.12 times the skin, channel by channel: black came out a skin-hued brown. The floor is now 0.015. (2) The roster's #120d0a is a warm 5%, which under a daylit face's light (gamma space) still read as dark brown (#3a2d25 on the sheet). `HeadRenderer.DrawnHair` draws a black under luminance 0.1 near neutral and darker (#120d0a to about #070606). Photo heads use it, and crowd heads too (`Build(painted, drawn: true)`; the parity painted-head golden keeps the look's own colour). Painted hair also shades itself and is rougher (occlusion 0.7, roughness at least 0.7). In game: sarhu60's Jurchen all wear `qingHelm`. A crowd Jurchen with #120d0a paints (0.024, 0.024, 0.020) where the page painted (0.071, 0.051, 0.039). |

Sheets (not committed): `aw-logs/faces/after3-day/sheets/` (Sarhu daylight) and `aw-logs/faces/after3/sheets/` (the duel's hall at night), compared with
`after2-day/` and `after2/`. The proof JPGs (same names) now compare the review 1 fixes state (before) with these fixes (after), and `6-profile-ears` shows
ears before and after in front, 3/4 and profile. `FaceCapture.SheetsTo` takes `only=<ids and poses, | between>` for a quick look in the live loop.

Tests: FaceStudioTests gains 3 (the ear's angle and seat, black hair drawn black on photo and crowd heads, the shout a war cry with gain 1 still the
page's). Gate (batch, -nographics, after the live editor quit): the full Viewer EditMode set is **640/640 passed, 0 error CS** (Hacs.Viewer.Tests 510, Showcase and Audio 130). FaceStudioTests is 14 in all.

## What the hub must add (optional; drawn from what exists meanwhile)

| Need | Why | Today |
|---|---|---|
| Where on the head the last blows landed (EXPR: side or point of the last head hit) | To put the bruise and swelling where he was struck | Blotches at fixed places, left and right by seed |
| Dead or knocked out (EXPR: `out` kind) | The dead's eyes often stay half open, a knocked-out man's shut | Both drawn with the lids shut (face.js `out`) |
| Head wounds as cuts (position and size) | Blood on the face | None drawn |
| The face customizer's preview uses `HeadRenderer.ExpressionGain` | So its expression preview matches the fight | Hub-side; the shader change reaches the customizer by itself |
| The face customizer's preview uses `HeadRenderer.Gained` (whole, lip and fear-brow gains) | Same as above, per part | Hub-side |
| The web manifest's hair for jurchen-m1, m2, m4 (`assets/faces/manifest.json`: #564e49, #574d46, #584e46) to black (#120d0a or near) | It was measured off the composite's shaved pate. It is the fallback for a man whose look gives no hairColor (every Jurchen roster unit has one, so today it only shows in tools) | Studio sitters use the roster's colour |
| Bannermen's hair (`Cast.Makers.cs` Bannerman, cast.js:383) to black #120d0a | `VaryCharacter` gives a Jurchen bannerman a random hairColor: in sarhu60, Nurhaci is #6b4a2a and Mergen and two Gaha are #c9a25e (blond). Hidden today by the `qingHelm` | The viewer draws whatever the look gives |
| A replacement for the photo albedo's pale pate on shaved-front peoples (Jurchen, Manchu queue) | The painted hair covers it today; once hair has volume (own hair cards, its own lane), the shaved front needs a stubble-grey scalp, not the photo's pale one | Painted scalp |
