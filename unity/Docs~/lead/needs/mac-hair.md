# Mac lane: hair

Branch `mac/hair` (from `mac/faces` @0e52c272). Scope: hair cards, shells and beards on the photo heads (`Viewer/Face`,
`Viewer/FaceLife`, `Viewer/Shaders`, `Viewer/Resources`, `Viewer/Editor`, `Viewer/Tests`), plus the war cry's teeth in `Hacs/Face`.
Nothing in `Sim/**`, `Menu/**`, `Player/**` or the hub's folders was changed. A single tools-only flag was added to `Render/HelmetDresser.cs`
(`Hidden`, used by the hair shots only). Parity captures are untouched.

## Survey: hair data that reaches the viewer

Everything needed is already in HRPL FACE, so **no new field was required**:
`FaceCast.HairStyle` (the resolved hairmass key), `HairLength`, `HairScalp`, `HairStubble`, `FacialHair`
(none/mustache/handlebar/beard/longBeard/goatee), `Paint` (the look's hair colour), `Age`, `Detail[0]` (seed);
`FaceRecord.HelmKind` / `HelmFlags` (Closed 1, HidesHair 2, ShowsBeard 4, OpenFace 8).

Bundled replays (`HairCapture.Survey`, aw-logs/hair/survey.tsv): queue 30, topknot 27, bun 5, pageboy 3, sakayaki 2, buzz, kegul, bald.
**Almost every recorded man wears a helmet that hides his hair** (qingHelm, mingHat, clothWrap, bascinet, kabuto, mingHelm, loovuuz,
kettleHat, chichak); only the staff monk (bald) has none. That is why a hidden-hair helmet still shows a queue, plaits and long back
hair from the nape down, and the beard.

## What was built

- `Face/HairStyles.cs`: about 45 hairmass styles ported with the web's HAIR_SHAPES numbers (cap, hang, parts), grouped in 9 families
  (bald, cropped, loose, tied back, topknot, queue, braids, curls, locs). Aliases resolve (midLong to pageboy, ringletUpdo to
  victorianUpdo, cavalierCurls to ringlets); an unknown style falls back to its length class.
- `Face/HairCards.cs`: one mesh per head, anchored to the lattice (each point is a lattice vertex plus an offset, so hair and beard
  follow the face's expression).
  - **Shell cap**: 6 layers near (9 for thick or curly caps) on every 4th lattice row and column; 3 to 4 layers far on every 8th.
    The cover is the painted scalp (hairline, temples, sideburns, nape), so a sakayaki, queue or fade leaves the front shaved.
  - **Cards**: hanging strips (loose long, pageboy, bob, fringe), knots (bun, topknot, sangtu, chonmage), plaits (queue, braids,
    ponytail), ropes (dreads, locs), ribbons. Each is shaped by the web's numbers: fall, flare, drape, blunt.
  - **Beards**: shells on the jaw and lip zones (4 layers near, 2 far; never across the mouth), plus 9 cards for a long beard.
    Kinds: mustache, handlebar, goatee, beard, long beard.
  - **Helmets**: none / band (hachimaki, llautu, feather band, headguard: thin cap, knot kept) / hat (only hair below the brim,
    polar 1.45) / hidden (closed or hidesHair: beard only, plus plaits and long back hair from the nape at polar 2.0).
    Nothing pokes through above the brim.
- `Shaders/HacsHair.shader` + `HacsHairStrands.hlsl`: two SubShaders (URP UniversalForward + ShadowCaster; built-in surface shader with
  addshadow and the official look's haze). Strands are procedural alpha-to-coverage with a clip at 0.35, root-to-tip shading, two
  Kajiya-Kay lobes (shifted, tinted), a spec mask so plaits and knots do not glare. Uses the look's hair colour (near-black #120d0a
  reads black) and greys with age (`HairGrey(age)`, salt and pepper). `Resources/HacsHair.mat` (instancing on).
- `Shaders/HacsFace.shader`: a shaved front (`_Shaved`) is painted as stubble on a bare pate (Jurchen/Manchu queue, sakayaki,
  kegul, fades). **War cry teeth**: as the shout's cry weight rises, the upper teeth show up to 9.5 px rows and the lower ones up
  to 6. At gain 1 the cry is 0, so the mouth is the web's.
- `Face/HeadRendererHair.cs`: LOD by the head's on-screen size: near cards at 40 px and up, far shell at 12 px and up, painted scalp
  below that. Crowd men wear their template's hair, drawn instanced. Shadows come from the near level only.
- `Face/HairColours.cs`: **Jurchen bannermen are drawn with #120d0a hair.** The sim's Bannerman maker (Cast.Makers.cs) gives them a
  random colour (sarhu60: three blond #c9a25e, Nurhaci #6b4a2a), and the hub kept that (fixing it changed the world hashes). The
  viewer decides from the frame source: an outfit of kind bannerArmour or bayara, a Jurchen / Later Jin / Manchu faction, or the name
  Nurhaci. `HeadRenderer.Build` applies it to the record before any head is built, so full heads, crowd templates' painted heads and
  the hair cards all read it. The roster's Jurchen already get black from the faces manifest and are left alone.
  Tests: `HairColoursTests` (a fake blond bannerman draws #120d0a; Nurhaci, the faction and the bayara do too; a knight keeps his blond).
- Tools: `Editor/HairCapture.cs` (Survey; Shots: near, back and 4 m views of a replay man, hair off and on, helmet as recorded or
  taken off). `FaceCapture`: `hair=off` and a cell name `-<style>`. `FaceStudio` sitters now carry period styles (40 sitters).

## Pass 2 (the lead's review of the proof, 2026-12-13)

Worst first; tuned in the live editor with `FaceCapture.SheetsTo only=...` on the same sitters. Sheets: `aw-logs/hair/after2/`.

1. **War cry mouth** (`Shaders/HacsFace.shader`, `FaceLife/FaceTables.cs` ShoutCry). The opening is drawn tooth by tooth in millimetres
   from the midline: upper centrals widest, laterals a little shorter, canines longer and pointed, a darker gap between teeth, the
   incisal edges on a smile's curve, a grey see-through edge, a sliver of gum; lower incisors narrower, about 4 mm, partly behind
   the lip; a dark tongue low in the mouth; the cavity darkening toward the throat; the teeth past the canines lost in the cheek's
   shadow. The lips stretch to a thin, paler strip (no rolled band), the nasolabial folds deepen and run lower, the upper lids
   come down a quarter. The bone moves are softened: corners out 0.045 (was 0.065) and not down, upper lip up 0.026 (0.04), lower lip
   down 0.05 (the centre opens more than the corners; the jaw kept as the owner set it, wider not taller), cheeks higher, eyes narrower. The page's mouth (no cry) is
   unchanged.
2. **Long loose hair** (`Face/HairCards.cs` Hang/Fall, `Shaders/HacsHairStrands.hlsl`). Long styles get a third ring of narrower cards
   turned up to 35 degrees, with jittered azimuths, widths and lengths and a soft V at the back. The strands gather in three clumps per card
   toward the tips, the tips are soft and taper, the colour lightens from root to tip (a warm brown on near-black), and below the
   shoulders the hair spreads over the back and wraps forward a little instead of hanging as a plane.
3. **Crown line and hard hairline.** Card roots fade in over their first 2.7 cm, strand by strand, into the cap. The cap's crown band
   is fixed: the lattice's rows are 0.15 rad apart over the crown, so the 4th or 8th row there made chords that sank under the
   skin. Rows are now added until no step is over 0.4 rad near and 0.6 far. Every layer sits 2 mm off the skin (a base, not a floor;
   pale blotches where the drawn head bulged are gone). The cap thins to the skin at the hairline, the strands there are sparse, finer
   and shorter, and the innermost layer closes only well inside the hairline.
4. **Afro**: `Round` {1.25, 1.52, 1.45, 1.52, lift 0.22} (was {1.5, 1.95, 1.85, 1.95, 0.42}), crown/edge 0.36/0.18. That is about 60% of
   the hair's reach beyond the skull. The curls are a dense mass whose noise is averaged away under two pixels, with a broad sheen
   and no glints.
5. **Age greying**: the shader now knows how many strands a pixel holds (`blur`). Where it holds several, grey share, tone and
   shade are the strands' mean, the shell's coverage is their mean (clip down to 0.08, so a thinning mass blends evenly and does not
   break into islands), and the far shell's occlusion is averaged. The shell's grey is 12% lighter to match the painted scalp under it.
6. **Long beard**: a body of five wide cards, solid in their middle 70% (strands only at the edge), curved round the chin and turned
   at the sides, in the near and far lists, under the nine fringe cards.

Cost after pass 2 (budgets unchanged, tests hold them): near under 4,000 and far under 700 per style. Curly caps carry 8 layers near
(were 9) and 3 far (were 4), which pays for the crown rows.

### The hub's ask: hats that let the back hair out

`HairCards.BackHairHats`: for these kinds, even when FACE says hidesHair, the hair is drawn as under a hat. That means the shell below
the brim (polar 1.45), and the queue, a tail or plaits from under the brim (rooted at the brim, the part above hidden). It also means
a topknot when the hat is open on top, and still nothing on the crown under the brim. The FACE flags are untouched. The table holds
mingHat, clothWrap (open on top), loovuuz, furHat, feltHat, topHat, shako and policeCap. A closed helmet still hides it all.
Any plait rooted under a hat (also qingHat, jingasa, which never hid the hair) now shows from the brim down, where it was dropped before.
Test: `ASoftHat_FlaggedHidesHair_LetsTheBackHairOut` (a mingHat with a queue draws the queue down the back, nothing above the brim;
the clothWrap's topknot shows; a kettleHat still hides).

Survey: in the bundled replays, mingHat (17 men), clothWrap (11) and loovuuz (1) need it. In the roster outfits, wardrobe.js hides the
hair under every headgear it does not clear by name, so eight hat kinds need the table. The hub's answer (2026-12-13): `BackHairHats` is
the only list and the Mac owns it. The sim gets no copy, the FACE flags stay, and the list wins for the back hair only.

## Pass 3 (2026-12-13)

- **Studio body.** Sheets draw a plain neck, shoulders and upper back under every head (`HeadRenderer.StudioBody`; `body=off` drops it). "busts"
  adds a bust view and a back view. Judged on it, long hair sank into the upper back: the back hang now lies at 1.18 r + 0.3 drape behind the
  head's centre (was 0.95 r) and spreads over the shoulder blades (proof 8).
- **The cloth wrap opens on top.** `BackHairHats["clothWrap"] = true` means OpenHat. `HelmetRenderer.OpenCrown` draws the laid cloth's points within
  0.42 rad of the top out to a rim at the cloth's own radius just below the opening, so the topknot comes through. Only the Mac's helmet renderer and
  dresser changed; HelmetFit and the kit files are untouched (proof 10).
- **Andean pageboy blank cell.** The root cause was the proof script's key (`andean` against the face id `preColonialAndean`), not the render. The script is
  fixed, and the pageboy renders (proof 8, last cell).
- **Hair swing.** `HairSwing` is a damped spring (1.3 Hz, damping ratio 0.3) per head. It takes the head's acceleration and tilt from the drawn frames,
  and every hair point moves by lean times its weight. The weight is the length run down a card, a plait or a queue; the cap and the chonmage weigh 0.
  It is on at Medium and higher (off at Very Low and Low), only for near heads (hair level 0), and only on heads with long locks. `HairSwingTests` covers it (7 tests).
  The sheets tool's `swing` option writes a strip: a 60 degree turn and a side step, seen from behind (proof 9).
- **Wet hair.** In rain (`uEnvWet.x`), the shell lies flatter, card strands gather into clumps, the albedo halves and the highlight rises 40%. On
  the built-in pass only; the cap reads darker, and the long lengths clump (proof 11). The sheets tool's `wet=on` option shoots in rain.
- **Black hair after linear colour** (`mac/linear-colour` merged). `HeadRenderer.DrawnHair` used to draw the roster's #120d0a as about #070606. With
  colours now reaching the shader as linear, that crushed it to a flat #000 with no sheen. It now loses most of its warmth but only a tenth of its
  light (about #0e0d0c), so the strands and the sheen show. Hair above 0.1 luminance is unchanged, so brown stays brown (proof 7). `FaceStudioTests`
  now pins the black's luminance between 0.045 and 0.054, and its red minus blue under 0.01.

## Pass 4 (2026-12-13)

- **Swing strip re-rendered** with the 1.18 r back hang, so proof 9 matches the code.
- **Wet always reads darker.** The lighter look came from the highlights. On dark hair most of the light is highlight, and the wet shine had raised it.
  Wet now narrows both highlights (exponents 110 to 260 and 36 to 110) and raises them only 25%. The albedo drops to 0.45 times. The clumps tighten only
  slightly (0.85 times the dry gather), so no gaps open, and the edges of each clump go up to 40% darker. Measured dry to wet: Irish long hair from behind
  20.0 to 17.8, British long hair from behind 25.0 to 20.7, and the Chinese crown 40.2 to 35.7 (proof 11).
- **Colosseum check** (duel-colosseum, the murmillo and the retiarius, at the Tracking shot's 6.5 m and 38 degree lens, scaled to a 1080-row screen; proof 12).
  `HairCapture.Shots` now opens replays from their files and has `track` and `track34` views.
  - The murmillo's arenaHelm hides his hair, which is right.
  - The retiarius's pageboy showed grey tips on its black fringe. The cause was the warm-tip add in `HairAlbedo`, a gamma-era constant: in linear colour
    it is about ten times a black's albedo. It is cut to an eighth, and the tips now stay black.
  - Pass 5: the retiarius is drawn a Roman short crop ("caesar": close at the sides, a short fringe). The override is a viewer table,
    `HairColours.Styles`, keyed on the fighter's name, the same way the bannermen's black is drawn; the sim roster and the world hash are untouched (proof 12).

## Cost per head (triangles; one draw call per head, plus one for the beard's material block when instanced)

| style | near | far |
|---|---|---|
| cropped (buzz, caesar, cleanShort) | 1,900 to 2,100 | 310 to 330 |
| queue / topknot / bun / sakayaki | 2,000 to 2,300 | 370 to 560 |
| loose long / pageboy / hime | 2,600 to 2,850 | 410 to 420 |
| curly caps (afro, mopTop, gibson) | 2,900 to 3,600 | 410 to 600 |
| mustache / beard / long beard | +330 / +1,720 / +1,830 | +36 / +210 / +270 |
| under a hiding helmet (survey's usual case) | 330 to 1,630 | small |

Budgets held by tests: near under 4,000 and far under 700 per style; crowd with long hair and a beard under 5,000 / 900.
In the sarhu60 replay at the 4 m view: 12 hair draw calls for 60 men.

## Proof

`unity/Docs~/lead/proof/mac-hair/`:
1. `1-peoples-34.jpg`: 8 peoples with period hair, 3/4, before (painted scalp) and after.
2. `2-peoples-profile.jpg`: 8 more, profile.
3. `3-ages-builds-front.jpg`: ages 20 to 75 (greying) and builds.
4. `4-game-4m.jpg`: at 4 m in 1080p pixels (the far shell).
5. `5-battle-helmets.jpg`: replay men with the helmet as recorded and taken off (see "left", item 1).
6. `6-shout-teeth.jpg`: the war cry.

Full sheets and cells: `~/Documents/unix_workspace/aw-logs/hair/` (before/, after/, shout/, battle3/, survey.tsv, cost.txt).

## Tests

`Tests/HairCardsTests.cs`, 12 tests, and `Tests/HairColoursTests.cs`, 2 tests. Hair cards: every style builds outside the head within budget; unknown style falls back; long hangs below
the jaw and a crop does not; the queue shaves the front and hangs down the back; headgear hides, keeps under the brim or leaves a
knot; fits all seven builds; beards by kind; LOD levels; plait thickness; crowd cost; a queue under a hiding helmet; a beard
never closes the mouth.

Gate: the Viewer EditMode run (`-testFilter ^Hacs\.Viewer\.Tests\.`, batch, -nographics) passed 524 of 524, with 0 error CS.
Pass 2, after merging unity-port/w3h-candidate @b51fd205: 549 of 549 passed (`aw-logs/hair/gate3.xml`), 0 error CS. That includes the new
`ASoftHat_FlaggedHidesHair_LetsTheBackHairOut`.

## What is left

1. **The bare-headed battle shot does not take the helmet off** in every replay: `HelmetDresser.Hidden` stops its own draw, but some
   helmets are drawn by the unit look's dresser. The hair under the shot does change (Orlok's kegul plaits, Nurhaci's queue).
   The samurai's long grey hair in shot 5 is his kabuto's mane, not ours.
2. Look (pass 2 addressed the lead's six points). Still open: long hair is judged without a body in the studio sheets, so the back
   hair reads as a curtain below the jaw there; the Unity clothWrap is drawn as a closed dome, so the topknot the table lets through
   sits inside it (the web's wrap is wound below the knot).
3. No hair swing and no body collision (the web's hairswing.js): long hair is rigid with the head.
4. The URP Showcase has not been checked by eye (the URP pass compiles).
5. The resident editor's include cache once kept an old `HacsHairCommon.hlsl` and drew every hair flat yellow; the include was renamed
   `HacsHairStrands.hlsl`. If hair ever draws in one flat colour, reimport `Shaders/`.

## Hub needs

- Bannermen's hair colours are random in the sim (Nurhaci #6b4a2a brown). The viewer now overrides them (above). If the sim is ever
  fixed, `HairColours` becomes a no-op.
- Hair swing (hairswing.js) would need a per-frame head velocity. The viewer can derive one; no recorder change is needed.
