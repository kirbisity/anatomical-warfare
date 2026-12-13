# Mac lane 1, rest: the last loft armour features (no custom-battle man bare)

Branch `mac/units-rest` (pilot-next + mac/units). Every custom-battle unit and every theme now builds its loft armour: units.tsv
**bare rows 26 before, 0 after** (537 rows: 537 lofted armour). Ported from `src/loftbody.js` into `Viewer/Armour/Loft`, one commit
per feature, no change to the sim or the parity looks.

## Done

| Commit | Feature | Units |
|---|---|---|
| 9384e415 | apron below the waist, a belly that hangs (baseBelly, tiltWaist) | sumo, scissor |
| 3b51d44e | rags: torn shirt, torn sleeves, rag trousers (the Sim's `Outfits.RagTorn`/`RagTear`) | starved |
| 1b3bfec3 | sleeveFlare: a wide sleeve hung in a bag (widened, bagged, flared, falls) | sohei |
| 62972e57 | jousting harness (pauldron, harness pieces, tassets) | maximilian |
| 96160c99 | coat worn over the armour (huque) | joan |
| 0d83fb73 | corset cinch, boned bodice, busk, frill, bertha, puff sleeve, ball gown, drawers | ladyAshford |
| 1ef04a76 | the decal system: decalOn, decalRow, pieceFace, relayDecals (after the riders), decalsFollow (after the bone heat) | (needed below) |
| b1c41c30 | wrapped robe collar (wrappedCollarOn) and the gi/dobok belt over the jacket (beltOver) | judo, taekwondo, kosode wearers |
| d83b375d | hakama worn long: pleated yoke, cords and knot, straight pleated legs, the koshi-ita board (a taut decal) | ronin x3, swordSaint |
| a45ef39a | tailored cut (tailoredOn, coatSkirt, the coat's collar, sleeve tailoring) and pressed trousers (creaseShape) | lordAshford |

New files: `BuildDecal.cs`, `BuildTailored.cs` (with their .meta).

## Proof

- Viewer EditMode: **621/621 green, 0 error CS** (Hacs.Viewer.Tests 496/496; the five Showcase/Audio test assemblies 125/125).
- `ArmourFeatureTests`: new cases hangingBelly, rags, sleeveFlare, joust, coatOver, corsetAndGown, robeCollar (ronin,
  koxinga.ronin.ronin, raiders.ronin.ronin, swordSaint, judo, taekwondo), tailoredAndCreased (lordAshford); and
  `TheRobeCollarLiesOnTheFittedRobe`: after the fit the collar (and the hakama board) lie on the fitted robe (relayDecals):
  median 8.5 mm off their host face, 95% within 12.5 mm (the bands' own lift); worst 47 mm on ronin (the taut board across
  the hollow of the back).
- Sheets: `~/Documents/unix_workspace/aw-logs/rest/sheets-after/sheets/` (60; the full run ran out of its 11-min budget on 5
  theme worlds) and `~/Documents/unix_workspace/aw-logs/rest/sheets-themes/sheets/` (5, themes alone). units.tsv in both.
- The local ffmpeg lacks `drawtext`, so UnitSheets' own sheets fail; sheets.py builds them.

## Proof images

- `unity/Docs~/lead/proof/mac-units/infantry-england-foot-bow.jpg`
- `unity/Docs~/lead/proof/mac-units/knight-templar.jpg`
- `unity/Docs~/lead/proof/mac-units/cavalry-templar-horse.jpg`
- `unity/Docs~/lead/proof/mac-units/asian-samurai-naginata.jpg`
- `unity/Docs~/lead/proof/mac-units/asian-han-crossbow.jpg`
- `unity/Docs~/lead/proof/mac-units/modern-riot.jpg`
- `unity/Docs~/lead/proof/mac-units/rest-tailored-robe-collar.jpg` (after: lordAshford front and 3/4, ronin front and 3/4,
  judo, taekwondo)
- `unity/Docs~/lead/proof/mac-units/rest-gown-belly-sleeve-joust-coat-rags.jpg` (after: ladyAshford, sumo, scissor, sohei,
  maximilian, joan, starved)

## Left

- Still unported, worn by no custom-battle unit today (each throws `Unported` and the man is drawn bare): a shell's zip cut
  (LOFT.tailoring.shell), jabot, kataginu, standCollar, a woman's skirt, trousers' under-layer/vents, flared or broken trousers,
  some lamellae variants. Riot visors were out of scope.
- Looks to watch: the gi/dobok skirt below the belt stands out stiffly when the man turns (taekwondo 3/4); the decals have no
  web golden yet, so they are judged by eye and by the relay test only.
