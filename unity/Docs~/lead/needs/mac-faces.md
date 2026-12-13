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
  `5-hall-veil` (the duel's hall at night, where the veil was worst).

## Left

- Hair volume (gap 2): the biggest gap left. It needs its own lane, a port or an asset.
- Ears (gap 10): the lead's call on parity.
- The skin is still one Standard lobe plus a wrap; a second, sharper specular lobe (oily T-zone) and cavity occlusion would help
  close up.
- `FaceCapture.Capture` (replay close-ups) puts the camera inside props in several pilot shots; the studio sheets replace it for
  judging faces.

## What the hub must add (optional; drawn from what exists meanwhile)

| Need | Why | Today |
|---|---|---|
| Where on the head the last blows landed (EXPR: side or point of the last head hit) | To put the bruise and swelling where he was struck | Blotches at fixed places, left and right by seed |
| Dead or knocked out (EXPR: `out` kind) | The dead's eyes often stay half open, a knocked-out man's shut | Both drawn with the lids shut (face.js `out`) |
| Head wounds as cuts (position and size) | Blood on the face | None drawn |
| The face customizer's preview uses `HeadRenderer.ExpressionGain` | So its expression preview matches the fight | Hub-side; the shader change reaches the customizer by itself |
