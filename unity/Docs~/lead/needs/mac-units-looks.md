# Mac lane 1, looks: fixes from the Fable judge's review 1, part B

Branch `mac/units-looks` (mac/units-rest + pilot-next; pilot-next 1bf7f71c merged in at 506f48d3). Viewer-only changes; no sim, no
hub folder touched. Review: `aw-logs/review/fable-review-1.md`, part B.

## Done

| Review item | Commit | What changed |
|---|---|---|
| B#1 Roman oval shield's square plane (bug) | 27182e92 | `Render/OvalShield.cs`: the bake kept the canvas' first fill and lost its alpha, so the face was the uncut rectangle. Rebuilt as an oval on the dished board, painted as weaponview.js ovalShield (field in the wearer's colour, rawhide edge, pale border, ring and eight rays), bare-wood back; baked boss and rim kept. |
| B#2 horse goggles, muzzle box, stirrup buckets (bug) | d0c887ec | **Root cause:** the tack meshes (and mane, tail, reins) had no uv4-6, the sway/fall channels `Hacs/Armour` reads. On Metal an absent stream is not zeros, so the cloth fall pushed each vertex off along its normal: eyes and bridle swelled into goggles, the bit rings into a grey box, the 1.4 cm stirrup ring into a foot-sized bucket, saddle cloth and trapper puffed. `HorseTackRenderer.NoSway` zero-fills them; `SplitMeshes` now always sets uv4-6 too (the same guard for the men's armour). `Horse/TackLooks.cs`: stirrups and bit rings dark blackened iron, tack iron metal 0.8 / roughness 0.6; the eye's catchlight smaller and dimmer. At their true size the irons are right, so they were not shrunk (the review's 40% came from the swollen draw). |
| B#5 chalk-white plate and helmets | f510023b | `Hacs/Armour`, `Hacs/Helm`, `Hacs/Props`: in the official look a metal's albedo (metal >= 0.35, lacquered lamellae included) is held to 0.30 linear (~0.58 sRGB) at its brightest channel, hue kept; darker paints untouched. The open-air steel already reflects the place's own sky-and-land cube (EnvSteel), so no extra probe was needed there. |
| B#10 cloth weave reads as mail; Templar surcoat grey | 3bbc4348 | The cloth atlas (normal RG, shade B, roughness A) was imported as sRGB; the page loads it linear. sRGB off: the normals are true and the shade ~20% lighter, so the weave is soft and the Templar's surcoat off-white. |
| B#12 paddock fence across the figure | 6d57a296 | `PlaceView.NoRail`, set by UnitSheets only (a fight keeps its rail). |
| B#4 riot shield (part) | 24f69746 | `Render/RiotShield.cs` + `Shaders/HacsPropsGlass.shader`: the polycarbonate board drawn see-through (alpha 0.25, smoothness 0.9) as its own instanced mesh, the band black with POLICE in white block letters. |
| Hub request: reflection source | 3e94d95c | Battle.unity's Environment Reflections source is Custom (ViewerSceneBuilder too), never Unity's default skybox. **Finding:** in a hall (ring) the milky veil on faces came less from the default skybox than from EnvSteel's mirror cube (the hall's lamps and walls), which was the whole scene's reflection, so skin and eyes took it too. Now `Env/AmbientReflection.cs` is the scene's reflection: the place's own light probe as radiance (uHacsSH / pi) in the official look, its trilight/flat ambient in the classic. EnvSteel's cube goes only to steel (`uHacsSteelCube`, sampled in HacsEnvLit.cginc's HacsStandard GI: armour, helmets, props). Open-air steel reads a touch darker (swords, sabatons), which is in the direction of B#5. |

Tools: `UnitSheets.ArgsOverride` lets a resident editor run a sheet without quitting.

## Proof

- Tests: `OvalShieldTests`, `TackLooksTests`, `RiotShieldTests`, `AmbientReflectionTests`; `ArmourDrawTests` checks uv5/uv6.
- Batch EditMode run (`-nographics`, after 24f69746), 0 error CS: Hacs.Viewer **635/635 passed**. Whole project 5097: 4973 passed, 112 skipped, 11 inconclusive, 1 failed: `Hacs.Sim.Tests.SimStepSeamTests.TheYardsPartnerThinksNothing_IsSimulatedInFull_AndIsSteppedByTheYardOnceAStep` ("Expected (0.25, 0.5) But was (0.25, 0.5)", a float compare in the sim's seam test; this branch changes no sim file). Results: `aw-logs/ulooks/tests-final.xml`.
- Sheets (sheets.py): `~/Documents/unix_workspace/aw-logs/ulooks/after/<group>/sheets/` for romans, han, mongols, law, england, orders, japanese, ming. Before: `aw-logs/rest/sheets-after/`.
- Proof JPGs (`unity/Docs~/lead/proof/mac-units-looks/`): `b1-oval-shield.jpg`, `b2-horse-tack.jpg`, `b4-riot-shield.jpg`, `b5-plate-steel.jpg`, `b10-cloth-templar.jpg` (also shows B#12, no rail), `reflection-hall-face.jpg` (the ring hall, close on a face: before the hall mirror on the skin, after the place's ambient).

## Left (not done here, and why)

| # | Item | Why left |
|---|---|---|
| B#3 | Guan Yu blank head | Content: see needs below. The gown and joust figures do have photo heads (units.tsv `photo`); their bald look is the faces lane's hair-volume work. |
| B#6 | Samurai lacing colour per man, gilt rivets, mon | The lace colour is the kit's (content); a seeded choice per man is a content call. Rivets/mon need decals on the lofted pieces: next pass. |
| B#7 | Segmentata hoops, scutum wing-and-bolt decal, cheek guards | Needs a normal map/decal pass on the loft tiles and the helmet bake; not started. |
| B#8 | Ming helmet cone, 勇, rattan rings | Helmet geometry is the helmet bake's (hub's helmetbake.mjs); a viewer-side reshape or decal pass: not started. |
| B#9 | Body skin vs photo face tone, neck seam | Lives in Face/ (the faces lane is working there); leave to it to avoid two writers. |
| B#4 rest | Riot helmet round with clear visor, matte black cloth, vest | Helmet shape is baked; a visor needs a clear part like the shield's. Asset that would help: none chosen yet. |
| B#11 | Special forces boots and vest | Boot colour is the kit's (content); a vest mesh is new geometry: not started. |
| B#5 rest | Occlusion where plates overlap | Not started. |
| Showcase.unity, Menu.unity | Default skybox reflection | Showcase sets its own realtime probe as the reflection every frame; left as is. Menu.unity is the hub's folder: row below. |

## Needs for the hub

| Need | Where | Why |
|---|---|---|
| Give Guan Yu a photo face cast (a Han face, the long beard) and carry `look.faceColor` in the face record, so the viewer can tint the cast's skin red-brown | `Sim/Core/Game/Frames/HrplFaceRecords.cs:575` (`Truthy(Look("faceColor")) ? null : PhotoFaceFor(...)`) | A man with his own face colour gets no cast, so the viewer has nothing but the G1 ball: units.tsv `head = G1 ball` for guanYu and guanYu.horse, the only humans so. The web drew a stylised red head; the Unity heads are photo heads only. |
| Stirrups by era: a horse (or rider kit) flag `stirrups: false` for Roman, Han, Xiongnu, Hun, Parthian and other pre-4th-century riders; the seat physics may also want it | horse/kit data (horses.js breeds or the outfits' `horse`), `Physics/Mounted.Seat.cs` | The sim has no stirrup notion: every horse is seated in stirrups and every tack model has irons. The viewer will leave the irons and leathers out when the flag says so. |
| Caparisons by era: `caparison: 0` (or a small saddle cloth) for romanAuxiliary, hanCavalry, and modern riders (flame trooper, fireman) | the outfits' horse spec / `HorseInfo.Caparison` | They ride `warhorse`, and horseview.js horseCaparison gives a bare warhorse or destrier a full trapper on every other seed. The viewer follows the sim's say when it is given (0 or 1). |
| Han helmet shape (less sure): Han iron helmets were low laced-plate caps; the hanHelm bake draws a tall smooth hood whose lamellae maps are not on it in Unity | `Tools~/helmetbake.mjs` (chinahelms.js HAN_HOOD) | Content/bake; the viewer draws what the bake gives. |
| Samurai/ashigaru lace colours: 4-5 seeded lace choices per man in the kit, if wanted | kit data (outfits) | The viewer draws the kit's one lace colour. |
| Menu.unity's Environment Reflections source is Unity's default skybox | `Menu/Scenes/Menu.unity` (hub folder) | Same milky veil risk; set it to Custom / the place's ambient as Battle.unity now is. |

## Asset Store candidates (not fetched)

None needed for the items done. For a clear riot visor a URP/Built-in glass material is enough (done procedurally here for the shield).
