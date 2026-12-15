# Porting the JS renderer to Unity

How the viewer's drawing is ported from the JS page (`src/render.js` and the modules it draws with), one slice at a time.
G2, the lofted body, was the first slice; later slices (wardrobe, weapons, horses, faces, arena) follow the same pattern.

## The rule

The JS source is the spec. A renderer slice ports the JS functions that make the geometry, in the source's order of operations, and checks
them against what the JS itself computes on real inputs. Taste is not part of the spec. Where the JS and its docs disagree, the code wins, and
the slice's report names the gap. Lighting, materials and post effects can't be checked number for number (three.js against Unity's
pipeline), so they are matched by eye in the captures and listed as differences.

## The golden method

1. **A JS golden tool**: `unity/Tools~/golden/<slice>.mjs`, run with Node 22.
   - It loads `src/` as the page does (the `golden/run.mjs` and `probe/corpus.mjs` loaders) and changes nothing in `src/`.
   - It runs the source's own functions on real inputs: the men of the recorded pilot fights, plus named edge cases.
   - It writes `Tests/Golden/<slice>.json`.
   - `--check` builds the file again in memory and fails unless it is byte-equal to the file on disk.
   - Keep the file under about 5 MB. `loftbody.json` is 3.76 MB: 12 bodies and 12 poses.
   - Where the JS calls three.js (which isn't in Node), the tool writes three's arithmetic out as three.js r15x has it, and says so.
2. **The format**: JSON that `JsonUtility` can read, so no arrays of arrays (flatten them).
   - Buffers are base64 of little-endian typed arrays: `f32` for a JS `Float32Array`, `f64`, `u16`, `u8`.
   - A double the C# must hit exactly is written as `"<text> <hex bits>"`.
3. **The C# port** lives under `unity/Assets/Hacs/Viewer/<Area>/`.
   - Use doubles where the JS has numbers and `float` where the JS stores a `Float32Array`. Round at the same steps.
   - Use `Hacs.Sim.Foundation.JsMath` where .NET and V8 differ (`Math.hypot`, `pow`, and so on).
   - Iterate the JS's `Map` and `Set` in insertion order, and sort stably.
   - No LINQ, and no allocation per frame (a test measures it).
4. **The tests** (`Tests/<Slice>Tests.cs`) read the golden file and compare:
   - counts and indices exactly;
   - positions and normals within 1e-5;
   - bone frames within 1e-9;
   - bind frames and bone inverses within 1e-12.

   G2 meets these with room to spare. Every skin, far body, posed position, normal and skinning matrix is bit-exact (max diff 0). Bone
   frames are within 2.2e-16 (measured: the largest difference over every golden frame is 2.22e-16, printed by the pose tests), because .NET and V8 round some `sqrt` and `hypot` results differently in the last bit.
5. **A scratch harness** speeds up the loop. Link the slice's pure files and `Hacs.Sim` into a small `dotnet run` console, and print each
   array's max diff and how many values are exact. Unity runs the same comparisons as the tests.

## Where the code lives

| Path | What |
| --- | --- |
| `Body/` | The geometry and its rules. These files don't use `UnityEngine`, except `CrowdLod`, which reads the `IFrameSource`. `LoftBody` builds the skin, `FarBody` the far body, `Rig` the bones, `Skinning` the three.js matrices, `BodyRecord` the man's numbers, and `D3` is the JS's `vec`. |
| `Render/` | The Unity side. `BodyMeshes` makes the Unity meshes, `BodyRenderer` poses and draws the men, `FigureRenderer` draws G1's pieces, and `ArenaView` the arena. |
| `Shaders/` | `Hacs/Skinned`, the GPU skinning shader (surface shader, built-in pipeline, shader model 4.5), and G1's `Hacs/Instanced`. |
| `Tests/` | The golden tests, the LOD rule tests, and the reader tests (`ReplayReaderTests`, including a synthetic v1 and v2 file). |
| `unity/Tools~/` | `replay.mjs` (the recorder), `bodyrecord.mjs` (a man's record, shared by the recorder and the golden tool), and `golden/*.mjs`. |

**Axes.** The JS world is right-handed, and Unity mirrors it in z.
- Geometry is ported in the JS's axes and mirrored once, at the Unity mesh (`BodyMeshes`). Each z is negated and each triangle is wound
  the other way (a, c, b), because a mirror turns faces inside out.
- Bone matrices go to the GPU as S·M·S (S = diag(1, 1, -1, 1)), three rows a bone. A test checks that this is the JS's skinning, mirrored.
- Particles read from a replay are mirrored back (z negated) before the rig sees them.

**GPU skinning.**
- Every man's 17 bones go into one `ComputeBuffer`, which is written once a frame.
- Each mesh vertex carries its four bones in uv2 and their four weights in uv3.
- Each instance carries `_BoneBase` and `_Color`.
- The men who share one mesh are drawn in one `Graphics.DrawMeshInstanced` call, with identity matrices and world-sized bounds.

**Surface shaders.** A surface shader's analysis pass can't parse `StructuredBuffer`. Wrap the buffer and its use in
`#ifndef SHADER_TARGET_SURFACE_ANALYSIS`. A shader with errors is still found by `Shader.Find` and draws nothing, so
`LoftBodyTests.TheViewerShadersCompile` and the capture both check `ShaderUtil.ShaderHasError`.

## How replay data grows

(HRPL is at v3: G6 added the SHIELDS table and each man's 22 ARMS channels after his horse's. `RecordedJsFrames` reads v1 to v3; a file without ARMS draws
its weapons and shields as G1's rods and slabs.)

A slice that needs more of a man than the particles adds a block to the replay format (HRPL, documented at the top of `replay.mjs`).
1. Bump the version and append the block where it belongs. G2 put the `BODY` block after each fighter's horse.
2. Write the block from a module that the golden tool shares (`bodyrecord.mjs`), so the replay and the golden can't disagree.
3. Keep the old versions readable. `RecordedJsFrames` reads `OldestVersion` to `Version` (1 to 3). A v1 file has no bodies: its men are
   drawn as G1's figures, and each man is his own template. A v2 file has no BASE blocks: its men are drawn on the plain loft.
   (G3 added the BASE block as v3, after BODY: a present byte, 28 scalars and 1950 ring values, all doubles, and only for men drawn in full.
   The lead renumbers versions at merge.)
4. Regenerate the pilots with `node unity/Tools~/replay.mjs` and run `--check`. It reruns each fight in a fresh process, compares the
   bytes, and checks that recording doesn't change the fight (the world hash of a recorded run against an unrecorded one).
5. Record only what the JS knows when the fight starts and the C# can't derive (the body's numbers, outfit flags, crowd template).
   Recompute everything else in C#.

Memory: the reader keeps the inflated file and a keyframe every 32 frames. Each frame takes (11 + 2 × channels) bytes a man, which is
about 131 bytes for a man on foot. A 600-man replay holds about 82 KB a frame, so 1,200 frames take about 105 MB with the keyframes.
The stress file, 601 frames, inflates to 49.6 MB.

## Weapons and shields (G6): the page's meshes, built once by the JS and drawn from a data file

The weapon and shield builders are some 2,000 lines of recipe over three.js's geometry classes. They are not ported to C#. They are run, unchanged, by a
committed script, and the viewer draws what they build (this is the "data file converted by a script you write" of the method, not a hand copy):

- `unity/Tools~/threelite.mjs` is the part of three.js r128 (the page's version) the builders call, written out: the primitives (Box, Cylinder, Cone,
  Sphere, Torus, Lathe, Tube, Plane, Ring), CatmullRomCurve3 and QuadraticBezierCurve3 with their arc-length mapping and Frenet frames, Shape, ShapeGeometry
  and ExtrudeGeometry with earcut 2.2 as r128 embeds it, `computeVertexNormals`, Matrix4, Quaternion, Euler and Object3D. `src/weaponview.js` is imported as
  it is, with `THREE` and `document` set to these; a name three has that the builders never call is a Proxy that throws if it is built with.
  Not written out: extrusion along a path or with holes, a canvas texture's painting. (The bevel, closed curves and tubes, and r128's own Lathe seam
  averaging are: a first version left them out or took them from a later three, and the check below caught it.)
- **The page is the reference.** `threelite.mjs` is checked against the real three r128: the page's `buildWeaponMesh` and `buildShieldMesh` for every
  kind were digested (every mesh's position, normal and index arrays, matrixWorld, counts) in Chrome and in Node on threelite, and all 105 kinds are
  bit-identical. The digest script and the page's numbers are the coordinator's (`scratchpad/g6x/digest.mjs`, `browser.json`); rerun it against any
  change to threelite. One thing is not three but the engine: Chrome's `Math.sin` and `Math.cos` are glibc's (correctly rounded), Node 22's are
  fdlibm's (an ulp off now and then, e.g. `cos(-0.6853981633974483)`), which shows in a matrix (a double) though not in a position (float32).
  `makeThree()` therefore installs correctly rounded `Math.sin` and `Math.cos` (`installPageMath`). Tools that transcribe three's arithmetic
  (G7's horses golden, any other) should do the same or expect ulp differences against the page.
- **Three subset note:** anything another slice writes out of three (a geometry class, Quaternion, Euler, Matrix4) should be taken from r128's source
  (`build/three.js` at tag r128), not from memory or a later release: this slice's first Lathe was r129's and its curves ignored `closed`.
- `unity/Tools~/weaponbake.mjs` flattens each built tree (the position, turn and scale of every piece, an `InstancedMesh`'s instances, a double-sided
  material as two single-sided sets of triangles) to one mesh a kind: positions, normals, albedo, smoothness, metalness. A material that is the side's
  colour (a standard's cloth, a painted shield's field) is built white and marked, and the viewer tints it with the colour the replay gives.
- `unity/Tools~/golden/weapons.mjs` writes `Weapons/weaponmeshes.bytes` (what the viewer loads, 0.7 MB) and `Tests/Golden/weapons.json` (every kind's counts,
  box and a sha256 of its bytes; the whole mesh of the pilots' kinds and of one kind for each hard primitive; the matrices `updateArms` gave at the sampled
  frames). `--check` rebuilds both and compares. It also asserts three's own vertex and index counts for each primitive (r128's formulas).
- `WeaponMeshFile` reads the data, `WeaponMeshes` mirrors it in z into Unity meshes (z and the normals' z negated, each triangle a, c, b), `WeaponPlacement`
  makes the matrices, `WeaponRenderer` draws one instanced batch a kind, `Hacs/Props` lights them.
- **Where a weapon stands** is `updateArms`' own matrix, not a rederivation: `replay.mjs` runs `updateArms` on each fighter (his bone frames from `rig.js`, a
  stand-in for the scene) and records its weapon matrices' origin, +y and +z (the edge) and the shield's +z, in HRPL v3's ARMS channels. The edge's facing
  depends on the forearm's bone, the bow's `facing`, `edgeUp`, the polearm's smoothed leading edge (a state kept between frames) and a staff's grip shift;
  the recorder gets all of them by running the JS. `+x = y cross z`, and the quantised vectors are made orthonormal again in C#.

## The LOD rule (the JS's, ported)

- **Who is a crowd** (`main.js` `rebuildViews`, :716-760; `CrowdLod.Crowded`, `LeadOf`).
  - In a fight of more than `CROWD_DRAWING` (8) men, each side's lead (that side's first man) is drawn in full, and the rest as a crowd.
  - A crowd man is drawn on his template's low-detail skin (`lowDetail`: 11 sides, 0.6 of the rows), stretched to his own bones
    (`crowdview.js` `stretchedInverses`, :727-736).
  - Templates are shared by shape (`crowdShapeKey`). At Sarhu 60 the key keeps each man's aptitude and training, so every man is his own
    template, in the JS too. At Sarhu 600 there are 61 templates plus the 2 leads.
- **How a crowd man is drawn** (`crowdlod.js` `pastLimit` and `chooseDraw`, :49-67, with `CROWD_VIEW`'s distances; `CrowdLod.ChooseDraw`).
  - He is culled when his 4.5 m sphere is off screen.
  - He gets his far body (`simplifyTemplate`, :598-708) past 12 m, or past 6 m when he is down. He gets his near body back at 1.5 m inside the limit.
  - He casts no shadow past 20 m, or past 7 m when he is down, with the same 1.5 m margin.
- **How often a man is posed** (`viewbudget.js`, :102-124, the high tier; `main.js` `poseNowFor`, :2067-2081).
  - It goes by his height on the screen: every frame at 80 px or more, every 2 frames from 36 px, every 3 from 16 px, every 4 below that.
  - Each man has his own beat: `(frame + id) % every`. A man who is down is posed no more often than every 3 frames.
  - A man back on screen is posed at once. Between poses he is held as last posed, with his head, hands, weapons and horse (`BodyRenderer.Posed`).
- **What the viewer doesn't have.**
  - The JS's `safe` set (men picked or followed) is empty, and its shadow camera's box is taken as everything.
  - `poseNowFor`'s other rules aren't ported (`BodyRenderer` calls `CrowdLod.PoseNow` with `safe: false`):
    - `proxy`: a baked proxy man is posed no more often than every 2 frames (`max(every, 2)`). The proxy rule isn't recorded.
    - `faced`: a man whose face is drawn is always posed.
    - `layer`: a man not on the `skin` layer is always posed.
    - `trunkSplit`: a man with a split trunk is always posed.
    - `safe` is always false (the picked and followed men, and the player, are always posed in the JS).
  - `CROWD_BATCH` (merging crowd men into one draw) isn't needed: instancing does that job.

## The places (G8)

The pilot fights are fought in three places (HRPL v3 records the place's key, `ARENA`'s `str place`; the file holds no features for them):
the ring (duel, staff, 2v2), the open field (mounted: the world has no place, and the page gives horsemen the field, `main.js:616`), and Sarhu
(sarhu60). Every other place is left out; an arena with no place named is drawn from its recorded features as before (G1).

- **Which look.** `render.js`'s own builders (`buildRing`, `buildField`, `buildOpenPlain('sarhu')`, `props/plains.js plainsRidge`, `daySky`): the
  classic look's places (`scenery.js` `current`). The realistic look (`probe-lite`, the game's official one) draws the field and Sarhu from `env/`
  (its own land, sky, grass, trees and weather) instead; that is not ported. The ring is the same in both.
- **Code.** `Place/PlaceSpec.cs` (the light table, the places' numbers), `Place/PlaceGeometry.cs` (ring, rail, litter, hills, three's sphere),
  `Render/PlaceView.cs` (the objects and the light), `PlaceMeshes.cs`, `PlaceTextures.cs`, shaders `Hacs/Ground`, `Hacs/Overlay`, `Hacs/Sky`.
- **Golden.** `unity/Tools~/golden/arena.mjs` reads `PLACE_LIGHT`, `PLACE_WEATHER`, `OPEN_PLAINS`, `CORNER_COLORS`, `scatterRandom`, `fieldSpots`
  (render.js) and `ruralRandom` (props/rural.js) out of the source's text and runs them (`placegeom.mjs`), and writes three's arithmetic out by hand
  (Euler for the ropes, `SphereGeometry`, the field rail's layout). The painted canvas textures (the ground's speckle, the sky's cloud) use
  `Math.random` and a 2D canvas: the recipe is ported, the draws are seeded, the look is matched by eye. The far hills' radii and heights use
  `Math.random` too (seeded here, `PlaceSpec.HillSeed`).
- **Lighting.** `lightPlace` and `applyWeather`'s numbers are set as the scene's parameters (linear fog, the hemisphere as trilight ambient, the key
  spot, the rim, the sun); the shading is Unity's.
## The official look's air (L1)

The official look is probe-lite plus the open air. The ring is a hall (the hall's SH probe, the key times `keyGain`, no sun, no rim, the place's own fog); the field and Sarhu are
the open air (`env/`'s air state, the sun, the haze, the sky dome, the post chain). `BattleViewer.Official` (the `L` key; default on) and `ViewerCapture -look official|classic`.

- **Contract.** `Env/EnvGlobals.cs` names every shared uniform as the JS does (`uEnv*`, `uHacsLook`, `uHacsSH`, `uHacsProbe`); `Shaders/HacsEnv.cginc` is the JS's GLSL as HLSL
  (haze, sky, cloud, the air walk, the film curve, the probe's irradiance); `HacsEnvConfig.g.cginc` and `Env/Air/EnvConfig.g.cs` are generated from `src/env/config.js`
  (`unity/Tools~/gen-envconfig.mjs`, `--check`). Surface shaders opt in with `HacsEnvLit.cginc` (see its head): a lighting model, `finalcolor:hacsFinal`, `worldPos` in `Input`.
- **Code.** `Env/Air/` is the processor's port (noise picture, air state, tone and meter, cloud share, probe-lite), golden-exact against `Tests/Golden/envair.json`
  (`unity/Tools~/golden/envair.mjs`, the JS's own code; scalars at 1e-12). `Env/EnvRig.cs` sets the scene (sun, haze, cloud, wind, probe, camera), `EnvPost.cs` is the frame's passes
  (`Hacs/EnvPost`), `EnvSteel.cs` bakes what steel mirrors (`Hacs/SteelCube`), `Hacs/SkyEnv` is the dome.
- **Left out (later slices).** The near map, the cover and the bodies are neutral until L2 and L3 set them (`EnvGlobals.SetNearMap`, `SetBodies`); the place's own sun map, the wet and
  snow layers, falling particles, the pressed ground, the crowns' cover in the frame's air share. In the official open air the far hills, litter, track and painted sky are not drawn
  (the land is L2's): the painted ground runs to the land's reach.
- **Source quirk.** `post.js:53` reads `tune.bloomFrom` where `tune` is `ENV.tone` (the bloom's default `bloomFrom` is in `ENV.post`): a grade with none gives `undefined`, and the draw
  (`post.js:408`) falls back to `ENV.post.bloomFrom` with `??`. Same result, ported as it is (`EnvTone.BloomFrom` is nullable).

## The base body (G3)

The page's default body is `src/basebody.js`: a modelled human skin, with no head, hands or feet, placed on each man by his build
(`loftbody.js` `buildLoftBody` with `base`). `BaseBody.Build(BodyRecord, BaseRig)` ports it and returns a `LoftMesh`, so G2's
`BodyMeshes`, `Skinning` and the `Hacs/Skinned` shader draw it unchanged (there is no second skinning path).
- **The baked rig** (`Resources/hacs-basebody.bytes`, written by `unity/Tools~/gen-basebody.mjs` from `baseRigOf(sex, false)`, with
  `--check`). It holds both sexes' `basebody-data.js` points, parts, blends, coordinates on each build of the family, triangles, joints
  and bone-heat weights. `BaseRig.Shared()` loads it from `Resources`. With no asset, or a replay with no BASE block (v2), the viewer draws
  the plain loft.
- **The BASE block** (HRPL v3, per man drawn in full): 28 scalars (`apart`, `across`, `wristToFist`, `starve`, `waste`, `neckGirth`,
  `shoulderKeep`, the family's 7 weights, `relief` x10, `armForms` x4) and 1950 ring doubles (the man's 10 parts' rings at 65 stops over the
  baked spans). `bodyrecord.mjs` `baseRecord` writes them for both the recorder and the golden. The rings need the build of the skin as
  `baseParts` sees it, which the page doesn't export: `loftWithParts` loads a patched temporary copy of `loftbody.js` (two string
  patches, and it throws if they stop matching) with `base.parts` and `base.skipFit`.
- **The golden** (`golden/basebody.mjs`, `Tests/Golden/basebody.json`, 4.8 MB): 14 men, the pilots' (9) and sumo, ladyAshford, boxer,
  muayThai and starved. Skin points, normals, bones, weights, bind frames and joints. The skin is taken before `fitClothToBase`, which moves
  skin points under the clothes (1 to 12 cm): that is G4's.
- **Skinning.** The model's bone-heat weights are carried on the rig's bones, the trunk's share parted over pelvis, spine and chest by
  distance, the armpit sharpened, a breastplate's chest rigid. The page may skin with dual quaternions; this is linear blend skinning, as G2's.
- **Crowd men** (corrected, G9a): the page bakes a crowd template on the base body too, on its own coarser mesh: `buildLoftBody(body,
  { lowDetail: true, base: true })` (render.js :2705; `crowdBase` is true for the default style 'base') takes `baseRigOf(sex, true)`
  (loftbody.js :4944, `baseBodyMesh(sex, true)` basebody.js :346: 1420 points to place and 1846 drawn on a man, no family of builds, no
  bone-heat weights). The BASE block (v3) is still recorded only for men drawn in full; the crowd mesh's record is HRPL v11's CROWD
  block (see G9a below).
- **The crowd dressed (G9, done for male crowd men; mac/crowdlooks 2026-12-15).** `BodyRendererCrowdDress.cs`: the crowd men are grouped by
  `DressKey` (sex, corner, flags, faction, second, the outfit without its paint, theme and colours, the accessories: crowdview.js
  `crowdShapeKey`). Each group's dress is built once, on its first man's CROWD record (`BaseRig.SharedCrowd`, `ArmourPipeline.Build` on a
  clone with `Base = CrowdBase`). All groups are built while the battle loads, on half the cores (`LoadWorkers`, at most 8), so the crowd
  is dressed at the first frame and no dress thread runs in the battle. A group the load did not build gets one lowest-priority worker in the
  battle (`-hacsCrowdDressLater`: all in the battle, as in w4i). Its men share it with their own bones stretched to it
  (`Skinning.StretchedInverses`). The build is painted up to four times (`DressVariants`, `-hacsCrowdVariants N`): the men are split by their
  own colours (the outfit's chosen colours, their skin), and each lot is painted in its middle man's colours over the same build. The meshes
  are made on the main thread (one paint a frame in the battle). Near men draw the split parts; far men draw a simplified painted body with the armour
  shader. A man whose group is not built yet draws G2's crowd loft as a stand-in, painted per bone in his colours. **Gaps:** the female
  crowd men's dresses fail with "the lofted armour does not draw a skirt yet", so they keep the painted stand-in (the skirt is not ported).
  Helmets stay HelmetDresser's, drawn on crowd men without the head fit (HelmetFit needs the man's drawn head geometry, which crowd heads
  do not keep). So a look's soft hanging part, such as a kettle hat's mail coif or a bascinet's aventail, hangs as its stiff baked
  cylinder under the brim, instead of being laid over the head as on a lead. That is his real kit, not a second helmet: the dress draws no headgear.
  `-hacsCrowdBare` turns the dress off.
- **The crowd dress's cost (w4k).** custom500's 28 dress builds took 40.8 s of one thread. FitCloth was 25.5 s of that, mostly the page's
  atan2/sin/cos run for every pair of a ring's points. Shared fixes, the same output bit for bit (the body and armour goldens unchanged):
  - FitCloth: the exact wrapped angle only near the span's edge; the along passes copy only their own piece; the reach scan reuses one
    stamped grid of cells and one list, and works out each sample's leg, arm and side once; IsLeg without substrings.
  - FitBoards.PieceRadius: the exact turn only for the points that could be nearest.
  - FitLayers.Surface: its scratch collections reused.
  Crowd only (leads pass no `LoftDetail`, so their path is untouched):
  - A coarser loft: half the sides and rings, and the skin sampled 3 times as far apart (`-hacsCrowdSides/-hacsCrowdRows/-hacsCrowdSampling`).
  - A group's later paints recolour the first: the masks, parts, mesh arrays and wear marks are shared (`ArmourSkins.Repaint`,
    `SplitMeshes.Repainted`, `ClothWear.MarksOf/Apply`).
  Together, on the Mac with one worker: 40.8 s to 4.9-5.5 s for custom500's dress (shared fixes alone: 19.5-21 s). At load it builds on
  `LoadWorkers` threads (half the cores, at most 8; `-hacsCrowdLoadWorkers`).
  `-hacsCrowdProfile` logs each step's time; `-hacsCrowdDetailAB` builds the other detail too, so BigBattleProof can show the same frame both
  ways.
- **(w4l) The rest of a crowd man's looks.**
  - A skirt (`bottom.skirt` on a woman: loftbody.js :5427) is lofted, hung from the waist to 0.85 of the thighs, so the female commoners'
    dress groups are made (custom500: 30 of 30, was 28; no lead golden has a skirted woman).
  - Hair: a soldier dealt his look on the spot (cast.js varyCharacter, `look.hairDealt`) is recorded with a colour drawn from every people's,
    blond and red among them, on the page too. `HairColours.PeoplesDark` draws one whose kit's or faction's hair custom (haircustoms.js
    KIT_HAIR, FACTION_HAIR) is Japanese, Korean or Chinese, Jurchen, steppe or American in the dark colours his named men are authored in.
  - Feet: a crowd man near the camera wears his kit's footwear (`HandsFeetRenderer`, footwear.js through `Footwear`, already the leads'), on
    the unmeasured ankle (ANKLE_FIT), the meshes shared by kind, design and colours and made at the load (w4m: `MakeCrowdShoes`, the parts on worker threads; made at the first
    frame that showed them they took one frame 216 ms on custom250). (w4n) Built once a shape: each of the 12 shapes of custom500 with
    its palette all black and once with each colour white, each vertex's colour read as base + weight x colour (footwear.js's colours are affine
    in each), and the 938 shoes (each man's palette, his skin in the sandals' toes) painted from them, equal to their own builds
    (`-hacsCrowdShoeCheck`: largest difference 0); his far body keeps G1's foot (`-hacsCrowdFeet 0`: G1's foot throughout). His hands stay G1's balls.
- **Crowd faces near the camera.** A crowd head is the template's coarse lattice painted from the face's thumbnail (`painted: true`, face.js
  :654-662), which reads as a smooth ball at a few metres. `HeadRendererCrowdFaces.cs`: a crowd man whose head stands `CrowdFacePixels` (24,
  with `LodBand`; `-hacsCrowdFacePixels`) tall or more is drawn in his template's photo head instead, as a lead's (full lattice, the face's
  maps, `_full` with its block), made once a template the first time one of its men comes near (shape on a worker, mesh and maps on the main
  thread, one a frame). Crowd hair cards stay the painted head's.
- **Left out.** `neckUnderHead` (it needs the drawn head: G5, with `NECK_JOIN.photoHead` and `HEAD_SKULL` = [0.94, 1.06, 0.86], which the
  golden pins to `photoHead = false`), uvs and skin textures, the slosh, and clothes fitting.
- **Source quirks, carried.** A trunk point blended into an arm is thinned about the trunk's axis, not the arm's; `shoulderPlus` reads
  `frames[partName] ?? side.frame`.
- **The crowd's base body (G9a).** `BaseBody.BuildCrowd(body, BaseRig.SharedCrowd()[sex])`, from `hacs-basebody.bytes` v2 (the crowd's two
  meshes after the fighter's two; `BaseRig.LoadCrowd`) and `BodyRecord.CrowdBase`. The crowd record is `baseRecord(B, body, true)`: apart and
  across 1, no family, neck girth, shoulder keep or arm forms (lowDetail passes no rules: loftbody.js :4988, :6175). Its weights are by
  distance to the bones among the lists of the trunk's `abdomen` (the other parts any bone): the crowd mesh has no bone-heat weights, so
  `mesh.heat` is an array of nulls, still truthy, and `blendShoulders` (:6395) is never reached for a crowd (a fighter without heat would
  reach it; none exists). Golden `crowdbase.json`: 6 men of sarhu60 (the six kits), bit for bit, plain and with the neck run up under
  the photo head. **HRPL v11**: each fighter's CROWD block (after TACK): `u16 colouring` (the first man with his `crowdKey`; `template`
  stays the first of his `crowdShapeKey`), `u8 present`, and for the first man of each key drawn in a crowd the 28 scalars and 1950 rings.

## Captures and the bench

These need a graphics device, so don't pass `-nographics`. Both run a step each editor tick and exit by themselves, so don't pass `-quit` either.

    Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ViewerCapture.Capture -captureOut DIR
    Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ViewerCapture.Bench -replay FILE [-benchFrames N]

- The null-graphics path (`-nographics`, what the EditMode tests run under) builds no `ComputeBuffer`, and `Flush` then skips
  `SetFloatArray`, `SetVectorArray` and `Graphics.DrawMeshInstanced`. So the tests run the posing, the choosing and the call counting of
  `BodyRenderer.Draw` (and measure that it allocates nothing: `PosingAManAllocatesNothing`), but the buffer upload and the instanced draws
  are covered only by the captures and the bench.
- Rebuild the scene and its materials first after a change to them: `-executeMethod Hacs.Viewer.Editor.ViewerSceneBuilder.Build -quit`.
- The capture turns off asynchronous shader compilation. Otherwise a variant still compiling draws nothing, and the shot silently lacks it.
- The bench plays the first N frames (300 by default) at 1600×900 and reports, per frame:
  - draw ms (CPU: poses, bones, submit);
  - render ms;
  - the bodies, calls and men posed.
- The stress case is `node unity/Tools~/replay.mjs --fight sarhu60 --men 600 --steps 600 --out <scratch>`. Don't commit it.

## Helmets and rigid worn pieces (G4-W2, phase 1)

The sallet with its bevor, the kabuto with its menpo mask, the plumes and crest, and the scabbards are not ported to C#: the page's own builders (`wardrobe.js` `buildHeadgear`,
`buildHeadProp`, `buildSwinging`) are run unchanged on `threelite.mjs`, and the viewer draws what they build (the G6 method).
- `unity/Tools~/helmetbake.mjs` bakes a man's pieces (one mesh a piece: a group of his, one sheet, one way of lighting it) in the frame of what carries them: the head group
  (`render.js:4822`: the head bone's frame, its origin down its y by `headRadius * HEAD_SEAT`, scaled by `HEAD_SCALE`) or the hips group (the pelvis bone's frame at the pelvis particle).
  Format `HHMB` in its header; the data is `Resources/hacs-helmets.bytes`. `helmMapsReady()` is false in Node, which would build the fallback helmet: a stub `Image` "loads" the sheets
  (no geometry reads a pixel) so the page's own helmet is built. `HelmetMeshFile` reads it, `HelmetMeshes` mirrors it in z into Unity meshes and makes the materials
  (`Hacs/Helm`: modes plain, sheet, lacquer mask, steel mask), `HelmetPlacement` makes the matrices, `HelmetRenderer` draws one instanced batch a piece.
- `unity/Tools~/convert-helmsheets.mjs` (with `decode-webp.ps1`) decodes the sheets' WebP (`helmmaps-data.js`, `knighthelms-data.js`) with Windows' codec (WIC) into
  `Resources/hacs-helmsheets.bytes` (raw RGBA). `--check` decodes again. WIC is not libwebp: a pixel may differ from Chrome's in its last bit.
- `unity/Tools~/golden/helmets.mjs` writes both files and `Tests/Golden/helmets.json` (every piece whole, the pure grids `knightGrid`, `formGrid`, `maskPoints` and where they lie
  in the baked vertices, the head and hips matrices of fixed particle sets, the sheets' sha256). `golden/threelite-w2.mjs` holds test vectors for what the slice added to threelite
  (the r128 `Color`, `Vector3.setScalar`, `Box3`, `computeBoundingBox`); `golden/helmetdigest.mjs` digests the builders' meshes for a check against real three in the page.
- Drawn at rest: the shikoro, the haguma plume and the hanging mail swing on the page (`pagodaSwing`, `maneSwing`, `hangingSwing`). Not carried: the ink outlines, the toon bands,
  the steel's reflection, the armour decoration (brass) over the steel, `fitHeadgear` and `fitMasksToFace` (they measure the drawn head: G5).

## The horse's mane, tail, tack and bard (G7b)

- The page lays the tack and the bard over surfaces measured off the user's horse model (`horsebase.js horseBaseFit`); `horsemesh.js buildHorseModel` builds each model once per key
  `[breed, barding, style, coat, seed, 'c', 'full', corner, 'model']` (the withers are not in it). `unity/Tools~/horsetackbake.mjs` runs those builders in Node on threelite and bakes
  every piece (body, neck, head, ear, stirrup ring, tread, leather; soft, metal, detail tiles) into `Resources/hacs-horsetack.bytes` (format `HHTK`, documented in the tool's header).
  `golden/horsetack.mjs --check` writes both that file and `Tests/Golden/horsetack.json`. The C# does not rebuild a model: a horse whose model is not baked has no tack
  (the pilots' four horses and five showcase horses are).
- The dynamic parts are ported, not baked: `HorseHang` (`HorseHair.Advance` is `horsehair.js stepHair`; the mane, tail, stirrups and reins are `horseview.js updateMane`,
  `updateTail`, `updateStirrups`, `updateReins`). The hang runs on the frame number: a step of 1 to 3 frames is dt delta/60, any other (a seek) resets the chains.
- Bones: the horse's 15 plus 7 (`HorseTackRenderer.BonesPerHorse` = 22): 15/16 the irons, 17/18 the leathers, 19 the neck's world matrix, 20 the head's, 21 the world (reins).
  Static pieces carry `uv2` = bone and `uv3` = (1,0,0,0); mane = 19, tail = 0, reins = 21 (lines). Drawn with `Hacs/Armour` (modes body, steel, tile), instanced per submesh.
- HRPL v10 adds a TACK block after the FACE block (order OUTFIT v7, FACE v9, TACK v10) of a fighter with a horse: corner colour, and `horse.finish` (style, steel, lace, cloth, gold). `horsetackrecord.mjs`.
- HRPL v11 adds a CROWD block after TACK (order OUTFIT v7, FACE v9, TACK v10, CROWD v11) of every fighter: his crowd colouring and, for the first man of each crowdKey drawn in a crowd, his base record on the crowd mesh. `bodyrecord.mjs` (`crowdColourings`, `writeCrowd`, `skipCrowd`).
- The look hooks: L1 (the official look) takes over `HorseTackRenderer.Materials(tile, kind, lace)` (and `TintOf` for the finish colours).
- Captures: `ViewerCapture.CaptureHorse -captureOut DIR [-captureFight mounted -captureFrames 0,150,300 -captureRider N]`: three-quarter, side and head close.

## Heads and photo faces (G5a)

The head of a man drawn in full is the page's: the 72 x 117 lattice of `head.js` (five base heads mixed by `faceMorph`'s shares, the per-face PCA residual, the skirt, the neck join into the
lofted body) with the photographed face's maps. Ported to C# in `Viewer/Face` and bit-exact against `Tests/Golden/head.json` (`unity/Tools~/golden/head.mjs`, `--check`).
- Data: `Resources/hacs-faces.bytes` (the base heads, PCA tables, manifest) and `Resources/Faces/*` (478 maps copied byte for byte from `assets/faces`) from `unity/Tools~/gen-faces.mjs`.
  `FaceTextureImport` sets the import: albedo CompressedHQ sRGB, every other map uncompressed linear (read as numbers; the normal maps are NOT Unity normal maps), pores repeat.
- HRPL v9 (v8 is G5c's EXPR) adds a FACE block after OUTFIT (`facerecord.mjs`, `replay.mjs`'s header says each field): the helm kind and flags, the morph inputs, and the cast (photoFaceFor's
  result, order dependent: the leads are cast first). The cast is recorded, never recomputed. A file older than v9 has no cast: its men keep G1's ball head.
- Order of the page's builds matters twice. `headJawLine` caches by sex and morph weights to two places (a later head with the same key gets the first's line: kept), so the C# tests call
  `HeadJaw.Forget()` and replay the golden's order. The lattice and neck join run on the page's correctly rounded sin/cos; the recorder steps on Node's.
- Crowd rule: more than 8 men means the leads in full and the rest painted coarse heads (37 x 59, Lambert vertex colour, `_PAINTED`) on their template's head. A closed helm (great helm, stechhelm, bascinet,
  proximity hood) means no head drawn. `HeadRenderer` draws one instanced batch a head shape; `HacsFace.shader` is a surface shader with `LightingHacsSkin` (wrap 0.5, fill 1).
- Geometry is built in the JS's axes and mirrored at the mesh (negate z, flip winding, tangent w negated).
- Left out: the hair cards' lighting, the ink outline, `fitHeadgear`/`fitMasksToFace` (the expression and the rig are G5c's, below).
- `FaceCapture` (Hacs / Viewer: `-executeMethod Hacs.Viewer.Editor.FaceCapture.Capture -captureOut DIR [-faces duel:1:150,...]`) takes the head close-ups.

## The face's life (G5c)

A man drawn in full moves his face as the page's `face.js` does, from the EXPR block (HRPL v8: ten weights, the rig's lid, mouth, brow and flush targets, the damage; the recorder runs `stepExpression`, the viewer never does).
- `Viewer/FaceLife`: `FaceSolver`/`HeadExpressions` (src/facecustom/solver.js `headExpressions`: the compiled shapes on the head's lattice, `set`, `mouth`), `FaceRig` (face.js `update`'s easing: lid 14 or 45 blinking, mouth 12,
  brow 10, flush 2; the rig's jaw and brows on the skin, 0.6 and 0.8), `HeadFace` (one man: rig, mix, solver, the drawn points), `HeadRendererFace.cs` (a partial of `HeadRenderer`: `Drive` per frame).
- Per frame `BattleViewer.DrawFrame` calls `HeadRenderer.Drive(source, bodies, frame)`: it steps each face by the frames since the last call (dt = frames x FrameSeconds), writes the skull's points (rest + offsets, z turned) into the
  man's own mesh when the solver wrote, and sets `_Lid`, `_Mouth`, `_MouthBare`, `_MouthBand`, `_Gaze` and the bruise-lerped `_Color` on his property block. A seek of over 30 frames settles the faces over the 60 frames before it.
- `Tests/Golden/facedrive.json` (`golden/facedrive.mjs`): the duel's two men and one of sarhu60's, every frame from 0 against the JS's own headExpressions run: the frames the points were written at, the rig, and at the frames
  where the face moves the mouth's numbers and the offsets (bit for bit).
- Not as the page has it: a blink and the gaze's wander are `Math.random`'s (the viewer draws its own, seeded by the man's id); a dazed man's gaze (`stun` is not recorded); the hair's kick on a blow; the normals are not
  recomputed and the ears do not move (the page's neither); a crowd man's painted head has no face; a man in a closed helm has no head drawn.
- Bench (1600x900, 290 frames, draw ms including the heads' drive): duel 0.30, sarhu60 1.18, sarhu600 5.37 (G2: 1.8, 3.6, 8.4).

## Every pilot helmet, fitted to the face (G4-W2b)

The five pilots' (duel, staff, 2v2, mounted, sarhu60) helmets and head props are all baked: `helmetbake.mjs` runs `buildHeadgear` / `buildHeadProp` / `buildSwinging` for every man whose crowd template is himself (70 men; `crowdTemplates`), and a crowd man wears his template's pieces on his own head bone, scaled by his head radius over his template's (`HelmetDresser.KeyOf`). `hacs-helmets.bytes` is HHMB v2 (about 13.5 MB): each piece also carries its group's fit block (kind, position, scale, breadth, the war mask's point and axis, flags: war mask, mask piece, hangs, fitted, instanced) and, for a piece the fit moves, its points in double (the page transforms float32 geometry in double: points rounded to float32 in the head's frame measured 1e-8 off and failed the 1e-9 golden).
- The fit is the page's own: `Head/HeadTuck.cs` (headtuck.js grid and rays), `Head/HelmetFit.cs` (headfit.js `fitHeadgear`: the seat's lift, the size's widening, cloth laid over the head; render.js `fitMasksToFace`), as a matrix a piece (lift, widen, mask drawn out) and a laid mesh where the cloth was laid. The head it measures is G5a's (`HeadRenderer.GeometryOf`: the skull and its photo atlas). Golden: `golden/helmetfit.mjs` runs the real `headfit.js` and `fitMasksToFace` on the lattice heads of 8 in-full men; `HelmetFitTests` holds seat, measures, widening, laid and seen counts and mask scale to 1e-9 and the points to float32.
- A man drawn in full is fitted (`HelmetDresser.FitOf`); crowd men and closed helms are not, as on the page. (w4l) `-hacsCrowdHelmetFit 1` fits a
  crowd man too: his template's painted head (`HeadRenderer.CrowdLatticeOf`, the coarse lattice kept with the template's head) fitted with his
  pieces once a template, pieces and bake, shared by every man of them (`HelmetDresser.CrowdLookFitOf`, `CrowdFitOf`). Off by default: the page's
  lay only moves cloth out where the head stands through it (headfit.js `layHeadgear`), so a coif's or an aventail's fall below the jaw, which no
  head point reaches, keeps the bake's cone fitted or not, on a crowd man and a lead alike; and the fits, made on the main thread as the heads
  come, took custom500 from 0.43x to 0.32x on the Mac. Open: a drape of the hanging part onto the neck and shoulders, which the page does not
  have (for leads it would change the helmet goldens), and the fits made off the main thread. G1's helm ellipsoid and crowd bobble are not drawn for a man with a baked helmet (`FigureRenderer._helmDrawn`).
- Not ported: `tuckHead` (drawing the head in under a helmet), the swinging of hanging pieces, the page's hair/eye/brow measures of the mask fit (the skull alone is measured), instanced meshes in the fit's grid (the page's headtuck skips them too), the Chinese helms' painted canvas sheets (a flat finish colour), `ExtrudeGeometry` uv (no map uses it).
