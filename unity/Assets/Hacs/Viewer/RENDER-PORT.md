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
   frames are within 2.3e-16, because .NET and V8 round some `sqrt` and `hypot` results differently in the last bit.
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
3. Keep the old versions readable. `RecordedJsFrames` reads `OldestVersion` to `Version` (1 to 2). A v1 file has no bodies: its men are
   drawn as G1's figures, and each man is his own template.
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
  - The proxy rule isn't recorded.
  - `CROWD_BATCH` (merging crowd men into one draw) isn't needed: instancing does that job.

## Captures and the bench

These need a graphics device, so don't pass `-nographics`. Both run a step each editor tick and exit by themselves, so don't pass `-quit` either.

    Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ViewerCapture.Capture -captureOut DIR
    Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ViewerCapture.Bench -replay FILE [-benchFrames N]

- Rebuild the scene and its materials first after a change to them: `-executeMethod Hacs.Viewer.Editor.ViewerSceneBuilder.Build -quit`.
- The capture turns off asynchronous shader compilation. Otherwise a variant still compiling draws nothing, and the shot silently lacks it.
- The bench plays the first N frames (300 by default) at 1600×900 and reports, per frame:
  - draw ms (CPU: poses, bones, submit);
  - render ms;
  - the bodies, calls and men posed.
- The stress case is `node unity/Tools~/replay.mjs --fight sarhu60 --men 600 --steps 600 --out <scratch>`. Don't commit it.
