# Mac lane 1, looks pass 2: the rest of the Fable judge's review 1, part B

Branch `mac/units-looks2` (from `mac/units-looks` @97aeebb3). Viewer-only: no sim, no hub folder, no `Face/` or `Head/` hair touched.
Review: `aw-logs/review/fable-review-1.md`, part B. Built the Unity way (owner rule D61). The project is on the built-in pipeline, so there is no
URP decal projector: decals are geometry laid a hair off the baked shells (`Render/ShellDecal.cs`, a planar projector and a radial one that cast
rays at the shell) or drawn in a shader. Nothing was downloaded; every texture and decal is made by script.

## Done

| Review item | Commit | What changed |
|---|---|---|
| B#4 riot / SWAT helmet | 5ed44f4a | `Render/HelmetLookDress.cs` (finishes the baked looks once as they load): the closed neck guard cut away from the face and cheeks, its flare drawn in, the shell's front edge lifted to the brow so the helmet is round; a clear visor (`Hacs/PropsGlass`, alpha 0.25, smoothness 0.9) drawn by `HelmetDresser` on the helmet's fitted matrix. Same for SWAT. |
| B#4 riot kit | 072d2a67 | `Armour/Loft/ArmourFinish.cs`: a riot/heavyRiot kit's "steel" is polymer (metal 0, smoothness 0.5); its worn paints are taken to matt black (x0.38, about 0.05 albedo). `Armour/Loft/KitGear.cs`: pouches on the vest, skinned to the nearest armour point's bones. |
| B#11 special forces | 072d2a67, 3b5f7b88 | Plate-carrier gear: 3 magazine pouches, an admin pouch, 2 hip pouches, a back pouch and the belt kit, all part of the one skinned mesh. Boots: the coyote `tacticalBoot` (#5a4a32) showed near white because the page takes a paint as linear; `HandsFeetDress` converts a tactical boot's sRGB dye so it shows as named. The rifleman's camo is kept. |
| B#7 segmentata | 9b843ddf | `Editor/Bake~/segmentata.py` draws the tile procedurally: 3 hoops per 15.6 cm tile (6 or 7 down a torso), each lapping the next at a rolled lip with a dark gap line (albedo and occlusion) and 2 brass rivets a hoop. |
| B#7 belt and straps | 072d2a67 | KitGear: the legionary's apron of 6 leather straps with brass studs hangs from the belt. |
| B#7 scutum | 59423c7b | `Render/ShieldFaces.cs`: the wings and thunderbolt in yellow on the red field, as ShellDecal strokes on the curved board. |
| B#7 cheek guards | 5ed44f4a | The galea's cheek guards are drawn in to hug the jaw. |
| B#8 Ming elite helmet | 5ed44f4a | The cone is lowered by 30% over the brim, with 8 plate seams, brass rivets on the seams, a rivet band at the foot and a narrow brim. |
| B#8 勇 | 5ed44f4a | 勇 in nine gold strokes on the front of the red brimmed helmet. |
| B#8 rattan shield | 59423c7b | The face is drawn separately in the new `Shaders/HacsPropsCoil.shader`: 34 coils (crown and seam in the normal and the colour) and 6 stitched cane spokes, worked out procedurally from object space. |
| B#6 samurai (viewer part) | 5ed44f4a, 072d2a67 | Kabuto lacquer at smoothness 0.7. Japanese tiles (kozane, yokohagi, sugake) and lacquered kits at smoothness 0.7 with metal at most 0.45. Rows of gilt hoshi rivets. The crest (maedate, kuwagata) is gilt whatever the kit's gold. A Takeda-bishi mon in gold on the ashigaru jingasa. The steel albedo cap (B#5) now spares strongly coloured metals, so gilt and brass stay bright. |
| B#5 plate occlusion | 072d2a67 | `ArmourFinish.Overlap`, per man from his bind pose: where another layer lies over a point (lames, cops, the fauld under the belt), that point is shaded. The shade goes in the vertex colour's alpha; `Hacs/Armour` scales the ambient by it and darkens the albedo (official look only). |
| Tool | 58f25f47 | `UnitSheets -only` also takes unit ids. |
| Tests | b2e65a16 | `Tests/LooksFinishTests.cs`, 11 tests. They cover: ShellDecal (cast, on-shell, outward winding); the riot guard is off the face and has its visor, and finishing runs only once; the Ming cone is lower, and 勇 is on the front in gold with no colour role; the galea cheeks are narrower at the jaw; the kabuto lacquer and gilt crest; the polymer, lacquer and matte rules; overlap occlusion; the gear joins the skinned mesh consistently on all kits; the riot kit's black; the scutum motif and the rattan split, including that `Hacs/PropsCoil` compiles; the 3 gap lines on the segmentata tile; the boot colour. |

## Proof

- Tests: the batch EditMode run (`-nographics`, filter Hacs.Viewer, after b2e65a16) had 0 error CS, and Hacs.Viewer **646/646 passed**. Results: `aw-logs/ulooks2/tests.xml`.
- Sheets (sheets.py): `~/Documents/unix_workspace/aw-logs/ulooks2/after/sheets/` for england, romans, japanese, ming and law (riot, SWAT, special forces). Before: `aw-logs/ulooks/after/<group>/`.
- Proof JPGs (`unity/Docs~/lead/proof/mac-units-looks2/`; each row shows before and after, front then 3/4): `b4-riot-swat-helmet-kit.jpg`, `b11-special-forces.jpg`, `b7-legionary-segmentata-scutum.jpg`, `b8-ming-helmets-rattan.jpg`, `b6-samurai-gilt-mon.jpg`, `b5-plate-overlap.jpg`.

## Not done, and why

| Item | Why |
|---|---|
| B#6 lace colours (a colour per man) | Kit content (hub), as the brief said. |
| Infantry desert-tan boots | They still look a little pale. Their kind is not `tacticalBoot`, and the sRGB conversion is only for named tactical dyes, so other paints keep the page's linear convention (changing it everywhere would shift every kit's colour). Hub call: widen it, or repaint in content. |
| The rattan shield's tiger face | Not in the review. The coil shader leaves room for it as a further layer. |

## Notes for the hub

- **The `aw-logs/bin/aw-unity` wrapper took no slot under zsh** while I worked: `SLOTS=(${AW_UNITY_SLOTS:-a b})` made a single element in zsh, so every caller waited forever. I ran with `AW_UNITY_SLOTS=<one lock dir>` as a workaround. The wrapper now has `${=AW_UNITY_SLOTS:-...}`, which fixes it; this is only a record.
- **The classic look changes slightly too.** The material parameters (polymer metal/roughness, lacquer smoothness, the gilt colour) are not gated on `uHacsLook`. The overlap shade and the steel cap are.
- Asset Store: none needed; everything was made by script.
