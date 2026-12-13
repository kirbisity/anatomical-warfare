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

## What is left

1. **The bare-headed battle shot does not take the helmet off** in every replay: `HelmetDresser.Hidden` stops its own draw, but some
   helmets are drawn by the unit look's dresser. The hair under the shot does change (Orlok's kegul plaits, Nurhaci's queue).
   The samurai's long grey hair in shot 5 is his kabuto's mane, not ours.
2. Look: the card roots show as a line on the crown of loose styles; the cap's hairline is hard; the afro uses the web's numbers
   and reads too large; age greying is speckled rather than streaked.
3. No hair swing and no body collision (the web's hairswing.js): long hair is rigid with the head.
4. The URP Showcase has not been checked by eye (the URP pass compiles).
5. The resident editor's include cache once kept an old `HacsHairCommon.hlsl` and drew every hair flat yellow; the include was renamed
   `HacsHairStrands.hlsl`. If hair ever draws in one flat colour, reimport `Shaders/`.

## Hub needs

- Soft hats flagged `hidesHair` (mingHat, clothWrap) hide a queue or topknot that would show beside or under them. Consider dropping
  the flag on them, or a "hat" flag so the hair keeps under the brim.
- Bannermen's hair colours are random in the sim (Nurhaci #6b4a2a brown). The viewer now overrides them (above). If the sim is ever
  fixed, `HairColours` becomes a no-op.
- Hair swing (hairswing.js) would need a per-frame head velocity. The viewer can derive one; no recorder change is needed.
