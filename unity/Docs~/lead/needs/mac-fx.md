# needs/mac-fx.md: lane 5 (light, shaders, effects), branch `mac/fx`

What the Mac's lane 5 needs from the hub, and what it set up. The lane owns the renderer, the post stack, the shadows, the effects and the shaders (global);
per-place lighting is the flagship lane's (`mac/flagship`).

## Rows for the hub

| # | Need | Why | Until then |
|---|---|---|---|
| FX1 | ~~Settings keys~~ **Done (round 2)**: `QualityRules` reads `Hacs.Prefs.PrefKeys.Quality`, `.MotionBlur`, `.DynamicResolution` with the Settings screen's values (`auto`/`high`/`low`, `off`/`subtle`/`cinematic`, `on`/`off`; also `medium` and 0..2). `Hacs.Viewer.Showcase` now references `Hacs.Prefs` (the Viewer gate already lists it for `Hacs.Viewer`). | | `auto`: High on a PC, Low on an iPhone; `-lookQuality` overrides. |
| FX2 | ~~Gunshot events~~ **Done (round 2, U-SHOTS)**: the smoke and flash read `IFrameSource.ShotsAt` (muzzle, weapon), their way toward the shooter's `LandingsAt` point; `sarhu60` re-recorded at v14 (`Fx/Tests/Sarhu60Record.cs`, explicit). | | Old (v12/v13) records: no smoke; the capture's demonstration volley is a fallback only. |
| FX3 | (optional) **Cannon shots' impact point** (`to`) and a **ground-hit event** for balls and bullets. | Dirt kicked up where a ball lands. | Not drawn. |
| FX4 | ~~Fords for the viewer~~ **Done (round 3, U-PLACEFX)**: `ShowcaseDirector` reads `IFrameSource.PlaceFx` when it changes; each `SoftGroundView` with `Ford` becomes a `Ford` (`SplashRules.FordsOf`: its box, the surface the ground at its middle plus `Water`; an ellipse patch splashes over its whole box). Was: The places' soft ground named `ford` (SoftPresets, BakedPlace floors' `soft` with `SoftNames`) lives in `Hacs.Content`, which the Viewer may not name. Wanted: the soft areas (name, x and z ranges, Unity axes) on `ArenaInfo` or `IFrameSource`, and the water's surface height where the place draws water. | Splashes (`Fx/Water/SplashFx`): `SplashFx.Fords.Add(new Ford(min, max, depth))` is the one call. | Only `SplashFx.Forced` (the capture's proof ford). A replay gets them only where `RecordedJsFrames.PlaceFx` is set. |
| FX5 | ~~Fire points~~ **Done (round 3, U-PLACEFX)** for what C# has: each `FirePointView` burns as a blaze (`FireRules.BlazeOf`: a rest brazier 2 torches' fire, a brazier 1.4, a torch 0.8, dim 0.55; flame 0.9 m over a brazier's foot, 0.3 m over a torch's bracket). Only Dunnottar's stage props exist in C#; Pyongyang's burning houses, braziers and camp fires are still web-only, so its night torches stay. Was: (place lane / flagship): where a place burns (the Last Night's smouldering town, `Smoulder` 1; a fort's braziers): positions and sizes. | `FireFx.AddBlaze(at, size)` draws flame, embers and smoke there. | Torches only (round the fight at a night look or a night place). Night places keep the 4 stand-in torches. |
| FX6 | **The ring duel's sun (flagship / place lane).** Root cause of the missing shadow: the ring's look puts the sun at **7 degrees** (intensity 1.75) under a custom ambient of about 2 (sky 0.94/1.10/1.51): the direct light on the floor is 1.75 x sin 7 = 0.21 against an ambient over 1, so a full shadow darkens the floor by about a tenth, in streaks 8x a man's height. Not the shadow settings: 70 m reach, 4 cascades, 4096 map, the camera 5 m from the men (`-diag` in FxCapture logs them). Proof 9: the same frame with the sun lifted to 45 degrees shows hard shadows. The ring is a planned Night-family place still drawn as the Field family; its own key spot (`PlaceView` "Place key", soft shadows) is turned off because the open air is on. | Give the ring a higher sun or its key spot (its family), or less ambient. | |
| FX7 | **sarhu60's v14 record (hub decision).** Recorded again from the JS's createWorld call (jsbattle.mjs, then `Sarhu60Record`, the BattleRecorder at `BattleRun.Version = HrplRebuilt.Version`): 14 shots, 8 landings. Put over `Viewer/Replays/sarhu60.bytes` it fails ten hub goldens: five read the version (12 expected: CrowdBase, DressRecord, FaceLife, HorseTack, ...), and FaceDrive (frame 449), LoftBody (frame 420) and FaceTests (sarhu60/30's hair) differ: the C# record is no longer the JS's frame for frame. So it lives beside the pilot, `Showcase/Fx/Replays/sarhu60-shots.bytes` (the Showcase lists it). | To replace the pilot: rebaseline those goldens, or record the JS's v14 replay. | The showcase plays the v14 record; the viewer's pilots are unchanged. |

## What the lane set up (first pass)

- **Quality steps** (`Fx/Quality`): `LookQuality` Low / Medium / High → `QualitySpec`: MSAA 1/2/4, render scale 0.8/1/1 (dynamic resolution down to 0.6/0.75/0.8 at 60 fps budget),
  sun shadows 2/3/4 cascades, 2048/2048/4096 map, reach 30-45 / 50-80 / 70-120 m following the battle camera (camera-to-fight distance + the fight's spread + 6 m,
  in 5 m steps), splits that keep the duel (first ~4-10 m) in the first cascade, soft filter low/medium/high; SSAO off/on/on; motion blur off/on/on; volumetric march off/on/on;
  bloom x0.6/0.7/0.75 of the look's (quarter-res on Low, HQ filter on High), vignette at most 0.12/0.16/0.2, grain x0/0.5/0.6; particles x0.4/0.7/1.
  Low also draws with the phone URP asset and the place families' phone caps (`PlaceLookApplier.Tier = Phone`).
  Tonemapping stays the director's Neutral (the F2 A/B chose it over ACES; `-set neutraltone=0` gives ACES).
- **Gun smoke** (`Fx/Smoke`): ParticleSystem, URP Particles/Unlit with soft particles; flash + cloud thrown out of the barrel, dragged, swelling to 2-3 m (a cannon's 7 m), rising and drifting
  downwind 7-15 s (by quality), tinted by the look's sun and sky.
- **Weather** (`Fx/Weather`): rain streaks or snow flakes in a box over the camera from the place's own weather (`FallKind`, `FallShare`, its wind), count by quality; the men's fog
  thickened by it (x1.8 rain, x2.2 snow at full fall). `WeatherFx.Forced` (a capture's or a level's) puts one on any place.
- Already there and kept: ImpactFx (sparks, chips, ground dust, mud), ShowcaseDust (feet and hooves), the blood (BloodSim), SSAO feature, the looks' Volumes, ShowcaseVolumetric.

## Proof

- Before: `~/Documents/unix_workspace/aw-logs/fx/before/`, after: `~/Documents/unix_workspace/aw-logs/fx/after/` (FxCapture: the battle camera, each fight in its place's look).
  Low step: `~/Documents/unix_workspace/aw-logs/fx/after-low/`.
- Proof JPGs (`unity/Docs~/lead/proof/mac-fx/`, each left | right, 1600x450):
  1 sarhu before | after (the demonstration volley's smoke, shadow reach 95 m), 2 field before | after rain, 3 Sekigahara before | after snow,
  4 sarhu Low | High, 5 the volley close-up before | after, 6 the field blow before | Low.
- Tests: `Viewer/Showcase/Fx/Tests/LaneFxTests.cs` (12); the full Viewer EditMode run (-nographics) 660 of 660 passed, 0 error CS. After merging
  w3h-candidate (b51fd205): 703 of 704; the one failure, `PlaceLandTests.TwoPlacesWithOtherNumbersHaveOtherHeightsColoursAndLayers`, is a 180 s timeout under load;
  run alone it passes (2 of 2, 179.6 s, right at the limit: the hub may want a longer TimeoutAttribute).
- Perf (ShowcaseCapture.Bench, sarhu60, 60 men, golden hour, 1600x900, this Mac's editor, 190 frames): **High 32.2 ms** (draw 4.8 + render 27.4, 31 fps),
  **Low 24.2 ms** (draw 5.0 + render 19.2, 41 fps): Low saves about a quarter of the frame. The smoke and weather add particles only (a volley: 144 puffs at High,
  60 at Low; rain 6000/900 drops, snow 3600/540 flakes); not benched separately. No iPhone measure yet (lane 6).

## Found on the way
- **ImpactFx drew nothing in editor captures**: a ParticleSystem never played takes no `Emit` (a probe: 0 particles after Emit on a stopped system, 10 after
  `Simulate(t, restart: true)` or Play+Pause). ImpactFx's systems are now primed when made and after each Clear; GunSmoke's too. `ShowcaseDust` and `ShowcaseSparks`
  have the same pattern and were not touched (ImpactFx supersedes them when attached).
- The `duel-colosseum` replay is not in the Showcase scene's replay list (FxCapture skips it).
- In the ring (`duel`), the men cast no visible sun shadow at the battle camera, before and after this lane: worth a look by the flagship/place lane.

## Round 2 (fire, water, blows, night, shots, linear colour)

- **Fire** (`Fx/Fire`): each torch light stands on a pole with a Particle System flame (additive tongues, white-yellow to red), embers and, at Medium and High, a thin
  smoke; the light flickers with it (`FireRules.Flicker`, the fight's time) and casts shadows by step: Low none, Medium the 2 nearest hard, High all soft;
  flames 22/40/64, embers 1.5/4/8, smoke 0/2/4 a second a torch. `FireFx.AddBlaze(at, size)` for a burning house (FX5).
- **Night**: a place whose look says night (`PlaceData.Night`, the Last Night) stands 4 torches round the fight though its look names none; the night look's
  torches (9, about the moon's 0.28 x 30) are its key light. `WeatherRules` takes `ash` (PY_NIGHT's fall): slow grey flakes.
- **Water** (`Fx/Water`): a ground strike in a ford throws drops, a spreading ring and foam instead of dust; a mounted man's horse splashes every 1.1 m in it.
  Fords from FX4 (`SplashFx.Fords`), `SplashFx.Forced` for the proof.
- **Blows** (`Fx/Hit`): a landed blunt blow knocks dust out of the clothes, soaked cloth sprays, snow puffs; a cut leaves it to FX-B's blood. A shot coming
  down (`shotLand`): a miss or the works kicks up dust and earth (a splash in a ford), a man or horse takes the impact's puff. A recorded blow throws the
  sweat a live one does. **A replay with no cut now strikes its record's impacts** (ImpactFx: sparks, dust, mud), so stills and the Colosseum demo show them.
- **Shots**: the smoke and flash come from `ShotsAt` (muzzle and weapon; the way toward the shooter's `LandingsAt`); the demonstration volley is a fallback.
- **Ring shadow**: FX6 (not a lane 5 setting).
- **Linear colour** (mac/linear-colour merged): the Colosseum tan now reaches the bodies as its linear multiple (`LookColor.Multiple`), matching the hands and
  feet, which LookColor already converts. The camps' dyes go through `Material.SetColor` (Unity converts them), so `CampGain` stays 1. Exposure is
  unchanged: the whole frame moved under 1% in every look (14 captures), the men 4-6% darker by day and 15% at night, by their cloth; no look reads dark.
- **Low step at 60 fps**: not reached on this Mac's editor bench (sarhu60, 60 men, golden hour, 1600x900, `FxBench`): Low 27.9 ms (36 fps), draw 6.8 + render 21.1.
  Every profile switch off together is still 25.1 ms; the dof, leaves, probes, flare, polish, forest and a 1024 shadow map each save under 1 ms. The rest is
  the land, grass and bodies' draw (the place lane's caps) and the editor's own cost; the script's biggest lap is FX-B's pools (2.5 ms mean, 17 ms worst).
  Soft shadows off made it slower (43.8 ms) and is worth a look. iPhone guesses (no device run yet, lane 6): the phone asset at 0.8 scale with dynamic resolution
  to 0.6, no SSAO, 2 cascades: a 30 fps floor for the 60-man battle on an A15-class phone and 60 for a duel; the fire, splashes and puffs add particles only
  (a torch 22 flames a second at Low).
- Proof 7-15 (`proof/mac-fx/`): 7 ring sun 7 vs 45 degrees, 8 night torches before | after, 9 night with ash and torches, 10 ford blow, 11 Colosseum close hit
  (replay) before | after, 12 Colosseum blow (replay), 13 linear colour before | after, 14 Sarhu: round 1's demonstration volley | the record's own volleys (v14), 15 night Low | High.
  Stills: `~/Documents/unix_workspace/aw-logs/fx/r2/{before,after,after-lin,after-low}` (FxCapture fx1-fx15; `-round1` is the before).
- Tests: LaneFxTests 21 (round 2: fire steps, flicker, night torches, the fire system, fords, the splash system, the landed puff, landings, ash). The full Viewer EditMode run (-nographics) after merging pilot-next 7b3711af: **943 passed, 0 failed**, 35 skipped, 0 error CS.

## Round 3 (blood pools, soft shadows, the Colosseum demo, the frame breakdown)

All on this Mac's editor (Unity 6000.6.12f1, Metal, batch mode), `FxBench` (draw, render, a pixel read back, 150 frames counted after 10), Low step (the phone URP
asset, 0.8 scale). Other agents' Unity runs share the machine: a run moves by about 1 ms from one session to the next, so differences under 1 ms are noise.

- **Blood pools** (FX-B, `Fx/Blood`): **2.49 ms mean, 16.9 worst -> 0.18 mean** on sarhu60. The cause: a pool had two textures of its own (128 x 128,
  colour and mask) and its own material and projector, made when it first showed, and each painting filled 16 384 texels with an atan2, a sqrt, a cos, a sin and
  eight sines for the value noise apiece, then uploaded both maps whole. Now: one atlas (colour and mask) for all the pools, one material (instanced decals,
  the projector's uvScale and uvBias pick the cell); the cap and the cell by step: **Low 16 pools of 64 texels, Medium 36 of 96, High 64 of 128** (a pool
  past the cap is not drawn until a cell frees); the projectors (one a cell) and the marks' 48 made with the atlas, not when blood first pools; a painting is
  staged in a small map and copied into its cell on the GPU (`Graphics.CopyTexture`; a device without it writes the cell); the angle, spoke and distance of
  each texel are made once a size, the noise's lattice hashes once a painting (`BloodLook.PoolMaps`, the same picture: a test checks it texel for texel
  against the old painting, within one step of 255); a seek back repaints at most 3 pools a frame. One painting a frame as before. A worst frame of about
  10 ms is still seen once in a run in the blood laps (pools on sarhu60, marks on the Colosseum), the GC's or the editor's, not a painting.
- **Soft shadows off slower (43.8 ms in round 2)**: **the editor compiling shader variants on first use, not a runtime cost.** In batch mode Unity compiles a
  variant the first time it draws it, inside the frame. Turning soft shadows off (or every shadow off) switches every lit material to variants not yet drawn
  (`_SHADOWS_SOFT` off, the shadow keywords off). Proof: the Colosseum's softshadows and noshadows variants ran at **68.5 and 57.7 ms** the first time
  (none 12.2) and at **10.4 and 9.7 ms** in the next session (none 10.8), once the shader cache held them; sarhu60's softshadows 22.0 and 21.9 against none
  21.3 to 22.2. A player build compiles its variants ahead, so nothing to fix in the look. For the iPhone lane: a variant the build strips is not drawn at
  all, so the phone asset must keep the shadow variants the Low step uses (the sun soft at low quality: soft shadows on in `ShowcasePhoneURP`, or the sun falls
  back to hard, which is fine).
- **Colosseum duel (the demo), Low**: **1600 x 900: 10.8 to 12.2 ms (82 to 92 fps)**; **Phone (Low, `-placeTier phone`, 2532 x 1170, the phone asset's
  0.8 scale): 14.2 ms (70 fps)**. Both under 16.6 ms; nothing of lane 5's had to go. What it costs at the phone's size (off, ms saved): post-processing 6.1
  (8.1 without), shadows 1.5, the effects 1.1, the men 0.9; every profile switch off together (bloom, dof, motion blur, SSAO, flare, ...) only 0.8, so the post
  cost is the post path itself (an intermediate target at 0.8 scale, the colour grading and the final scale-up), not an effect. The replay's first frame
  builds the impact plan over the record (ImpactFx, 17 ms once on the Colosseum, 117 ms on sarhu60's 60 men): a hitch when a replay opens, not a frame cost.
- **For the iPhone lane** (`mac/iphone`): post-processing is the largest single cost at the phone's size; on a device, try the Low step without the post path
  (tonemapping in the shaders) before cutting effects. **For the flagship lane** (`mac/flagship`): the Colosseum's own place and dressing cost under 1 ms here
  (`noarena`).

**Frame breakdown, Low, sarhu60 (60 men, golden hour), 1600 x 900** (for 60 fps at 500 men). The whole frame 21.3 to 22.2 ms (round 2's 27.9 before the pools),
draw 4.0 (the script and the draw calls' queueing) + render 17.8 (the editor's render thread and the GPU, waited on). Each row: that system alone off.

| System | Frame with it off (ms) | Its cost (ms) | Note |
|---|---|---|---|
| (nothing off) | 21.3 to 22.2 | | |
| Land (`noland`: the land's and mud's renderers) | 21.3 | about 0.5 | noise level |
| Grass and plants (`nograss`: the place's plants, the showcase forest and leaves) | 17.9 | **3.9** | the largest render cost |
| Bodies (skins, hands, feet) | 22.6 | under 0.5 | |
| Armour (the armoured leads' own skins) | 23.2 | under 0.5 | |
| Heads and hair | 21.6 | about 0.2 | |
| Horses and tack | 22.3 | under 0.5 | |
| Kit (weapons, helmets, shields, figures' parts: InstanceBatch; machines) | 18.8 | **3.0** | many small instanced calls |
| All the men together (`nomen`) | 17.0 | **4.8** | more than the parts' sum: they share passes |
| Place dressing and arena (`noarena`) | 22.6 | under 0.5 | |
| Shadows (`noshadows`: no shadow maps rendered) | 20.3 | **1.5** | |
| Post-processing (`nopost`) | 19.5 | **2.3** | |
| Effects (`nofx`: dust, smoke, weather, fire, water, hits, sparks, blood, impacts) | 18.2 to 20.2 | **1.6 to 3.0** | of which script 1.8 to 2.1 |
| Script (FrameCost laps, mean) | | **4.0 in all** | blood sim 1.4 to 1.5, bodies 0.7, impacts 0.4, blood pools 0.2, frames 0.1, the rest under 0.1 each |

What is left with the men, grass, shadows and post all off is the sky, the land and the editor's own cost (about 10 ms here). The variants are in
`FxBench` (`-variants "none;noshadows;nopost;noland;nograss;noarena;nobodies;noarmour;noheads;nohorses;nokit;nomen;nofx"`, `-benchSize WxH`, `-look -1` the
fight's own look; the laps of the first 10 frames apart). The draw switches are `Viewer/Render/DrawParts` (all on; only a bench turns them off).
- **U-PLACEFX** (w3l candidate a7626f7b merged): fords and fire points from `IFrameSource.PlaceFx` (FX4, FX5 above); the blazes carry no light of their own (the stage props' lights are the place's). The sarhu60 recorder now lives in `Assets/Hacs/Recorders` (hub).
- Tests: LaneFxTests 26 (round 3: the pools' painting against the old one at 64, 96 and 128; fords and fire points from PlaceFx). The full Viewer EditMode run (-nographics) after merging the w3l candidate a7626f7b: **847 total, 829 passed, 0 failed**, 18 skipped, 0 error CS.


## Round 4 (the blood's long frame, the replay's opening, the iPhone's post, the stand-in torches)

Same bench as round 3 (FxBench, this Mac's editor, Low). New: `Fx/FxCost` laps the managed bytes each part of the showcase allocates (the Mono heap's used size;
Mono's `GC.GetAllocatedBytesForCurrentThread` reads 0), and FxBench logs each long frame's laps, bytes and collections.

- **The blood's once-a-run long frame is not the GC**: no collection ran in any long frame. It came from first uses inside the fight, now moved to when the
  blood is made (`ShowcaseBlood.Warm`):
  - The first pool painting made the texel grid: **200 KB, now 16 KB** in that frame. Warm paints a dummy pool and copies it into the atlas once.
  - The first time a decal material's projector was turned on, URP made that material's decal batch. Now one keeper projector per material stays on far under
    the ground, and every mark and pool projector is turned on and off once at load.
  - What is left is one frame in a run: **pools 8.9 to 9.1 ms at the first pool on sarhu60** (16 to 20 KB; warming the first atlas copy did not move it) and **marks 8.6 ms at the first wound on the Colosseum** (45 KB),
    still no collection in either. The profiler's deep view is the next step. I think it is first-use cost the editor's Mono JIT and Metal pay and an iPhone
    (IL2CPP, compiled ahead) may not, but that is not measured.
  - Steady blood laps: pools 0.12 ms, marks 0.01 to 0.06 ms; steady bytes a frame in blood under 100.
- **Per-frame allocations removed** in fx code: the fire's and the splashes' per-frame step arrays, and the impact plan's sort delegates (a new delegate on
  every sort, each frame a plan grows). Left: the probe lap's ~400 B a frame (the reflection probe's, not lane 5's fx), and while a replay's plan grows (its first ~150 frames) about 3 KB a frame, the plan's own new entries and its lists growing (kept, not garbage).
- **The replay's opening hitch** (ImpactFx building its plan over the whole record on the first frame, 117 ms on sarhu60): the plan now takes the record's
  events at once and its ground dust **8 record frames a frame** (`ImpactFx.GrowFrames`), all 1200 in about 150 frames, about 1 ms a frame while it grows.
  - First frame: **impacts 117 ms -> 17.7 ms** on sarhu60 (13.2 on the Colosseum), the rest being the events and the systems' making.
  - A test checks the grown plan against the whole one on sarhu60 and the Colosseum.
  - Captures (FxCapture, ShowcaseCapture) still build it whole (`ImpactFx.Whole`), as a still is shot from a frame the growing plan may not have reached.
- **The iPhone's post question** (Colosseum, Low, phone tier, 2532 x 1170, ms):

  | Variant | Frame | Note |
  |---|---|---|
  | post as now (0.8 scale) | 13.6 to 14.8 | |
  | no post (`nopost`) | **9.2 to 9.5** | the whole post path saved: about 4.5 ms |
  | colour grading only (`cheappost`: bloom, vignette, grain, dof, motion blur off) | 13.8 | saves nothing |
  | post, full scale (`scale1`) | 13.8 | the scale-up is not the cost |
  | no post, full scale | 9.4 | |
  | grading only, full scale | 15.2 | |
  | post in 8 bits (`ldr`, no HDR target) | 14.0 | saves nothing |
  | grading only, 8 bits | 13.8 | |

  On this Mac the cost is not the post effects, the HDR target or the scale-up. (Corrected in round 5: it is **STP**, the upscaler, which `nopost` also turned off; see below.) **For the iPhone lane**: there, the cheap post is
  no post at all, with the tonemapping and grading done in the shaders, or a LUT on the final blit. Measure on the device before choosing, as a phone GPU's
  bandwidth may weigh the HDR target and the scale-up more than this Mac's does.
- **Stand-in torches** (Pyongyang's fires stay stand-ins): every fire, torch and PlaceFx blaze alike, now has a hot core inside its tongues (`FireFx.Core`,
  60% of the flame rate). A torch's pole has a dull ember pitch head (unlit: a lit one sat a hand from its own light and went white). Proof 16 (before |
  after), 17 (torches and a blaze), 18 (4x close-up).
- **w3l 6542dbe1 merged**: the PlaceFx views are doubles (cast in `SplashRules.FordsOf`, `FireRules.BlazeOf`). `PlaceFxView.None` is a new object each call,
  so the director tells a change by `SplashRules.Signature` (the contents). It reads PlaceFx when the source changes, and twice a second while the source has
  none yet (a live fight's arrive at its start).

## Round 5 (shader warm-up, the first frames, one phone number)

Same bench (FxBench, this Mac's editor, Low, 1600 x 900 unless said).

- **Shader and pipeline-state warm-up** (`Fx/Quality/FxWarm`, recorded by the editor's `FxWarmRecord.Record` from a Colosseum and a sarhu60 run, 240 frames
  each): `Resources/FxWarm/fx-variants.shadervariants` (8 variants of 8 shaders) and `fx-states-Metal.graphicsstate` (a GraphicsStateCollection, 88 pipeline
  states; tracing works in the batch editor on Metal). The director warms both when the showcase is built (`FxWarm.Begin`); FxBench waits for them
  (`-nowarm` for the before). **They did not move the once-a-run frames**: pools 9.7 -> 9.6 ms (sarhu60), marks 8.6 -> 8.7 ms (Colosseum). So that spike was
  not Metal pipeline creation. Kept, as a device pays pipeline creation the Mac may hide; a phone needs its own trace (`fx-states-Metal` is the Mac's GPU's;
  `FxWarm` loads only the file for the running device type, so re-run `FxWarmRecord` on an iPhone build to make the device's).
- **What the ~9 ms frame was**: timed inside the frame, it was **turning a decal projector's GameObject on** (9.7 ms the first pool, 3 ms the next; 8.4 ms
  the first wound mark), and the same for **changing a projector's material** (7.8 ms, a stain going from soaked to dry). URP takes the projector up again
  each time. Fix: every projector is on from when it is made (behind the loading screen); one not shown is parked far under the ground, where the decal system
  culls it (`ShowcaseBlood.Park`); a stain has a projector for each soak, the other parked. No projector is turned on or off, or changes material, in the fight.
  - (Round 6: as pushed in round 5 the parked projectors **did not draw**; fixed in round 6, see below.)
  - **Result: no long frame left** in either run (FxBench logs none): worst blood lap after the first frames 0.4 ms (was 9.7 and 8.6).
  - (Round 6: not the change; the same session before and after is 11.2 to 11.6 ms both ways.) The Colosseum's mean frame also fell, 12.3 -> 9.1 ms (render 10.9 -> 7.7); sarhu60 22.7 -> 20.9 to 22.4 (noise). The on/off toggling of marks each frame
    seems to have cost render time too; I have not split that further.
  - Captures of the Colosseum before and after differ only as two captures of the same code do (its dust is not frame-exact), and URP re-reads a moved
    projector's transform each frame (`DecalUpdateCachedSystem`), the path the marks always used. No shot in the set shows a wound close enough to compare.
- **The replay's first frames**: the director makes a replay's impact effects when it opens (`PrepareImpacts`, behind the loading screen, 11 to 16 ms
  there) and steps each particle system once. The Colosseum's look-file path returned before it; fixed. **First-frame impacts: Colosseum 14 -> 3.1 ms,
  sarhu60 6.7 -> 4.1 ms** (round 4's 13.2 and 17.7).
- **One phone number** (Colosseum, Low, phone tier, **2532 x 1170**, render scale 0.8, warm-up on):

  | Variant | Frame (ms) | |
  |---|---|---|
  | post as now (STP on) | 14.1 to 14.8 | |
  | `cheappost` (grading only, STP still on) | 13.8 | round 4's "grading only" |
  | `nostp` (full post, linear upscale) | 10.0 | |
  | **`phonelow`** (grading only, linear upscale: the iPhone lane's Phone Low) | **9.4** | |
  | `nopost` (no post, so no STP either) | 8.8 | |

  Reconciled: round 4's 13.8 kept STP on; the iPhone lane's 9.0 ms has it off, at 2045 x 943 (35% fewer pixels). On this Mac **STP costs about 4 ms**;
  the grading pass itself about 0.6 ms. **For the device run: Phone Low should cost about what `nopost` does plus 0.6 ms**, and on this Mac at 2532 x 1170
  it is **9.4 ms**. If the device's Phone Low is far above its own no-post frame, STP is still on somewhere.

## Round 6 (do the parked projectors draw; the Colosseum's 9.1 ms; the phone notes)

- **They did not.** Close stills of wounds and pools (FxCapture fx16 to fx19: the camera put on the widest shown decals, by name, so the same capture
  runs on any version of the blood), round 4's code against round 5's: round 5 drew **no wound marks on the Colosseum and no pool on sarhu60**.
  Proof 19 (before | round 5 | round 6).
  - Why: URP's decal manager takes a projector up when it is turned on, or, for those already on, when the manager is made, and it finds those with
    `FindObjectsByType`, which skips DontSave objects (the blood's are DontSave). The manager is made at the decal feature's first render, after the
    blood has made its projectors, and again whenever the renderer is rebuilt. Round 4's projectors were turned on later and so were taken up; round 5's
    were on from the start and never were. The isActiveAndEnabled checks I had (and the bench's count) could not see it.
  - Fix: the blood watches URP's manager (`DecalRendererFeature.sharedDecalEntityManager`, internal, read by reflection) and when it is a new one turns
    every projector off and on once (`ShowcaseBlood.Rebind`): **452 to 500 projectors in 16.5 to 18.5 ms**, once at a replay's start (the feature's
    first render) and after a renderer rebuild, not in the fight. Wounds and pools now match round 4's pixel for pixel (fx16: 0 pixels differ; one
    view 276, sarhu60's pools 1).
  - The once-a-run frame stays gone with the decals drawing: no blood long frame on either run, worst blood lap 0.4 ms (one 8.7 ms frame on the
    Colosseum was a GC collection, not the blood).
  - Tests (`BloodDecalTests`): played through the Colosseum and sarhu60, every projector stays on and on its own material, a mark (the Colosseum) and
    a stain (sarhu60) are moved into place (sarhu60's pools need the place's real ground, which a test has not: fx18's still shows them), a rebind keeps them all on, on their materials, where they were; and the blood can see URP's manager (a URP
    that moves it fails the test instead of leaving the blood undrawn).
  - Not shot: a wound on sarhu60 (marks are drawn on men within 28 m of the camera, and no shot put a man that close), and a wide pool (sarhu60's pools
    at frames 120 and 360 are 3 cm, before and after alike).
- **The Colosseum's 12.3 -> 9.1 ms was not the change**: run in one session, round 4's blood and round 6's give 11.2 to 11.6 ms and 11.4 ms. The drop was
  between sessions (the Mac's load). Draw calls (FxBench now logs the profiler's counters): 43 draw calls and 44 set-pass calls a frame with round 4's
  and round 6's blood, **41 and 42 with round 5's**: the two missing were the decals.
- **Pipeline states per kind of device**: a Mac and an iPhone are both Metal, so the states' file is now `fx-states-Metal-mac` (renamed), and the phone's
  will be `fx-states-Metal-ios`. A player started with `-fxWarmTrace` (on an iPhone: Xcode's scheme, Arguments Passed On Launch) traces its pipeline
  states and writes them to its documents when it goes to the background. The steps are in `aw-logs/ios/FIRST-RUN.md`, with the phone's expected numbers
  (Phone Low about no-post + 0.6 ms; far above it, STP is still on).

## Round 7 (a sarhu60 wound; who allocates each frame)

- **A sarhu60 wound draws, as in round 4.** sarhu60's first landed blow is at frame 629 (32 in all), so the earlier stills (frames 120 to 360) had none to
  show. FxCapture's fx17 now keeps the battle camera 3.5 m off the most wounded man through the roll-up (`Near`: marks are drawn on men within 28 m of
  the camera) and shoots frame 800: 5 men with 9 marks, all 9 shown. They are thin scores (0.2 x 0.05 m), drawn the same by round 4's blood and round 6's
  (0, 463, 0 and 1 pixels differ in the four views). Proof 20.
- **GC per frame** (FxBench now logs it): the profiler's `GC Allocated In Frame` (all work, the editor's included) and each lap's Mono-heap bytes with the
  frames it allocated over 1 KB (the heap moves in 4 KB steps, so a single frame reads 0 or 4096 and up). The render callbacks and the viewer's own work
  after the fx are laps of their own now.

  | Colosseum, Low, 300 frames | mean a frame | worst | frames over 1 KB |
  |---|---|---|---|
  | all work (profiler counter) | 823 to 826 KB | 4.3 MB | 290 of 290; 10 to 12 collections |
  | **render** (`Camera.Render`, URP itself, outside our callbacks) | **110 to 147 KB** | 4.8 MB | 118 to 119 |
  | viewer after fx (arena, bodies, heads, figures) | about 26 KB | 1.4 MB | 129 to 130 |
  | render callbacks: before ours (URP) / the director's / the plants' | 2.0 / 0.3 / 0 KB | 20 KB | 94 / 23 / 0 |
  | every fx lap (probe, impacts, blood, fire, water, camera+fx) | under 0.5 KB | 8 KB | 1 to 28 |

  **The biggest allocator is URP's render in the editor**, not the fx: it fills the heap that the 8.7 ms collection empties. That is the render pipeline
  (hub), measured in the batch editor, where URP and the editor allocate more than a player does. **Check on the device** with Instruments' Allocations
  before cutting anything. The viewer-after-fx lap (arena, bodies, heads) is BattleViewer's to split; I did not edit it. The one fx lap over 1 KB on sarhu60
  is impacts, 3 KB a frame while the replay's plan grows (its first ~150 frames, round 4): kept entries, not garbage.

## Round 8 (BattleViewer's frame split, by the hub's leave)

`BattleViewer.DrawFrame`, past the camera's placing, now has a ProfilerMarker per part (`BattleViewer.ArenaFollow`, `ArenaAir`, `ArenaBodies`, `Bodies`,
`Helmets`, `Horses`, `HeadsDrive`, `Heads`, `Figures`, `Machines`) and a static hook `BattleViewer.Lapped` (null in play) that FxBench uses to time each
part and count its bytes (`FxCost.Parts`). FrameCost keeps its "arena" and "bodies" laps as they were, plus "heads+figures" for the rest (FrameCost holds
24 names, so the parts are not FrameCost laps). No behaviour change. Low, 300 frames, ms a frame mean/worst and KB a frame mean/worst (frames over 1 KB):

| Part | Colosseum ms | Colosseum KB | sarhu60 ms | sarhu60 KB |
|---|---|---|---|---|
| arena follow, air, bodies | 0.00 to 0.02 | 0.0 to 0.2 / 4 | 0.00 to 0.02 / 0.4 | 0.0 to 0.2 / 4 |
| bodies | 0.12 / 0.2 | 0.3 / 60 (6) | 0.70 / 0.9 | 0.1 / 4 (6) |
| helmets | 0.02 / 0.0 | 0.1 / 20 (3) | 0.57 / 0.8 | 0.2 / 4 (15) |
| horses | 0.00 | 0.1 / 4 (5) | 0.12 / 0.2 | 1.5 / 4 (106) |
| heads drive | 0.42 / 0.7 | 0.6 / 140 (7) | 0.16 / 0.5 | 0.1 / 4 (5) |
| heads | 0.04 / 0.1 | 0.2 / 28 (8) | 0.09 / 0.1 | 0.0 / 4 (3) |
| **figures** | 0.18 / 1.9 | **25.2 / 1332 (130 of 290)** | 0.23 / 0.6 | **6.1 / 140 (57)** |
| machines | 0.00 | 0.1 / 4 | 0.00 | 0.1 / 4 |

- **The viewer's allocator is `FigureRenderer.Draw`** (Viewer/Render): 25 KB a frame on the Colosseum, in 130 of 290 frames, worst 1.3 MB, nearly all
  of round 7's "viewer after fx" lap. The horses allocate a little in most sarhu60 frames (1.5 KB, 106 frames). Still far below the render's 110 to 147 KB
  (round 7), which remains the biggest. Not fixed this round (the ask was the split).
- Time: heads drive is the costliest viewer part on the Colosseum (0.42 ms); bodies and helmets on sarhu60 (0.70 and 0.57 ms).


## Round 9 (FigureRenderer's garbage, the heads drive)

**What FigureRenderer.Draw allocated:** none of it was the figure's own drawing (InstanceBatch was already garbage-free). Probes inside `Draw` put all of it
in `HandsFeetRenderer`: the **hand meshes made for new postures** (176 on the Colosseum's 300 frames, 65 on sarhu60's). Each mesh gathered its points in
new lists (`Accumulator`), and `Make` made one more for the linear colours (`LookColor.ToLinear(List)`), on the main thread when a worker's mesh was
collected, so it landed in "figures" in 126 of the Colosseum's frames.

**Fixed (Viewer/Render):** the Accumulators are pooled (a ConcurrentBag; their lists keep the size they grew to, cleared before reuse), the linear colours go
into one reused list (`LookColor.ToLinear(srgb, into)`), the worker jobs are pooled, and each hand's mesh name is made once. Mesh content unchanged: new
EditMode test `AHandMeshGatheredInListsUsedBeforeIsTheSameMesh` (points, normals, colours, finish, both triangle lists equal after the lists held other
postures). A mesh is still made per new posture (cached; that is content, not per-frame garbage).

| Low, 300 frames | round 8 | round 9 |
|---|---|---|
| Colosseum figures, KB a frame mean / worst (frames over 1 KB) | 25.2 / 1332 (130) | **10.8 / 1148 (17)** |
| Colosseum "figures: begin" (collecting workers' meshes) | 13.7 / 80 (126) | **0.2 / 20 (6)** |
| sarhu60 figures | 6.1 / 140 (57) | **3.9 / 104 (37)** |
| GC allocated a frame, all work, Colosseum (profiler) | 824 KB | **692 KB** |
| GC allocated a frame, all work, sarhu60 | 205 KB | **172 KB** |

- What is left in figures: a hand seen for the first time is made at once (HandForm.HandParts on the main thread; the 1.1 MB worst, a few frames at the
  start), and the workers' own HandParts garbage, which the heap-wide counter books to whatever part is running. Pooling HandParts' output arrays (Kit/HandForm)
  is the next step if the device shows it matters.
- **Pixels:** before/after captures (fx3, fx17) differ from each other no more than two "after" runs differ (the dust and sparks are not frame-exact; the
  hands and feet are not in the differing areas). FxCapture now makes hand meshes in-frame (`Background = false`) so the hands are the same in every run.
- FxCost held 48 names and silently dropped the rest; it holds 96 and the summary says when any was dropped. FxBench logs hand meshes built and the
  editor's code optimisation (Release).

**Heads drive (0.42 ms, Colosseum), split:** `HeadExpressions.Set`'s re-blend of the active shapes (FaceSolver.Blend) 0.24 ms, `WriteVertices` 0.09,
`Mesh.SetVertices` 0.04, hair following 0.04; reading the expression and the rig ~0. All garbage-free. The blend rebuilds every active shape's offsets
whenever any weight moves (nearly every frame for two fighting men). **No cheap exact win:** a tighter loop gained nothing (0.25 to 0.24, not kept);
updating by weight differences would change float rounding. A cheaper option that changes pixels slightly, for the hub to decide: blend a far head's face
at a lower rate, or not at all under a few pixels' height.

## Round 10 (faces blended by the head's size on screen)

By the hub's call (perception-based detail): `HeadRenderer.Drive` now blends a face's expression shapes based on how tall his head stood on screen when
last drawn (`Man.Pixels`, set in `HeadRenderer.Draw`; 0 for a man culled, endless before his first draw):
- **40 px or more: every frame**, as before (every duel close-up is drawn exactly as it was);
- 12 to 40 px: every 2nd (30 to 40 px), 3rd (20 to 30) or 4th (12 to 20) frame, the men's turns spread over the frames;
- under 12 px: frozen at the last blend.
The rig (blinks, easing, gaze, lids, bruise, flush) steps every frame whatever the size, so a face that grows blends where it is now; a seek's last frame
blends every face. Tests (FaceDriveTests): a head from 40 px blends on every frame for every man; the rates in between and the freeze; a face that skips
blends keeps its rig equal to one blended every frame, keeps its points on skipped frames, and is the same face to the last offset where both blend.

| Low, 300 frames | heads drive before | after | faces blended / skipped |
|---|---|---|---|
| Colosseum (duel, close) | 0.42 / 0.7 ms | 0.42 / 0.7 ms | 1145 / 53 |
| sarhu60 (bench camera, wide) | 0.16 / 0.5 ms | **0.01 / 0.0 ms** | 2 / 1196 |

- There is no 200+ man replay in the repo (sarhu60 is the largest; making one needs the sim, hub side), so no number for a big battle. The saving
  grows with the faces drawn small: each skipped blend is ~0.12 ms of Colosseum-sized work (FaceSolver.Blend plus writing the points).
- HandParts' output arrays were **not** pooled: HandForm.HandParts builds its parts through about 130 allocations (lists, closures, per-part arrays);
  pooling them is not a small change. Left for a later round if the device shows it matters.

## Round 11 (the 500-man battle)

Merged origin/unity-port/u-bigproof 9d0d7de0 (PlayerProof's `-hacsBattle`); one conflict, HeadRendererFace.Drive: the hub's `ReadExpr(source, at, i)`
with round 10's blend by size kept.

**The live battle in the Mac editor.** `Showcase/Editor/BigBattleProof.Run` opens the menu scene and enters Play in the batch editor; PlayerProof (same
command line) runs `custom500` and writes battle.txt; the runner quits once battle.txt is 10 s old (the proof's last still waits for a frame end a batch
editor never draws). A batch editor has no game view: base cameras draw into a 1600x900 target. Quality via `-lookQuality` (battle.txt's "quality level
in force" always says Showcase; the step is ShowcaseQuality's). 30 s after a 3 s warm-up, M1 Pro, producer csharp, 510 fighters:

| | Low | Phone Low | High |
|---|---|---|---|
| loaded in | 139 s | 217 s | 129 s |
| frame ms p50 / p95 / p99 / max | 43.4 / 104 / 169 / 219 | 28.6 / 45.9 / 58.3 / 92.1 | 37.0 / 54.1 / 63.8 / 102 |
| mean frame (fps) | 52.0 (19) | 31.6 (32) | 39.3 (25) |
| script parts: bodies / heads+figures / camera+fx | 5.8 / 10.8 / 3.2 | 5.8 / 4.6 / 2.6 | 5.8 / 4.3 / 2.5 |
| **sim step on its worker, mean** | **812 ms** | **473 ms** | **500 ms** |
| world time / wall time | 0.02x | 0.03x | 0.03x |
| GC collections in 30 s (every one full) | 99 | 197 | 172 |
| peak mono heap | 980 MB | 820 MB | 895 MB |

(Low ran first and cold; its frame numbers are the noisiest. The editor's Mono, not IL2CPP: the device will differ.)

**The fixed replay.** `Recorders/Custom500Record` (Explicit; `-steps N`, 600 = 10 s): the proof's own custom500 entry (BigBattle.CustomFile(250),
seed 1, no man played) through GameEntries.Create and SimStep.StepSim, as the live host steps it. Written to
`Viewer/Showcase/Fx/Replays/Bench~/custom500.bytes` (19.6 MB, 601 frames, 510 men, 708 events), a folder Unity does not import, so neither the
showcase scene nor a player carries it. Recording took 181 s. FxBench takes replays by name now: `-replay custom500`.

**FxBench on custom500 (Low, 300 frames, look -1):** draw 11.8 + render 21.9 = 33.7 ms. Variants: noshadows 33.4, nobodies 28.5, noheads 29.9, nokit
32.4, **nomen 23.1** (the men cost ~10.6 ms in all). Parts: bodies 5.0 ms, helmets 1.15 ms and 90 KB every frame, figures 1.3, heads 0.7, impacts 2.6.

**Top costs at 500, by owner:**

| Cost | Size | Owner |
|---|---|---|
| The sim's step | 470 to 810 ms a step live (0.03x real time) | hub (Sim) |
| Full GCs over a ~0.9 GB mono heap | 100 to 200 in 30 s | mostly hub (the sim's heap); render and viewer add ~0.26 MB a frame |
| URP render | 21 to 22 ms | hub's pipeline (lane 5 tunes its quality) |
| BodyRenderer.Draw | 5 ms | ours; not a cheap fix (posing 510 lofted men) |
| Load | 130 to 220 s | hub (the setup and world) |
| Blade trails' frame reads | 2.4 ms → **0.8 ms "impacts"** | ours, **fixed** |
| Helmets | 1.15 ms, 90 KB a frame → **0.8 ms, 0 KB** | ours, **fixed** |

**Fixed (ours):**
- *BladeTrail* re-read the whole 0.13 s window each frame into one buffer, which sends RecordedJsFrames back to a keyframe and forward again (2.4 ms at
  510 men). It now keeps what its four slots read of each window frame and reads only the frame new to the window. Impacts 2.6 to 0.84 ms; draw 11.8
  to 9.4 ms. Test `TrailsSteppedOverKeptFramesAreTheTrailsReadAfresh`: trails stepped frame by frame lay the same mesh as a new trail at that moment.
- *Helmets* made a string key a piece a man a frame (`piece + "#" + paint`, `man + "#" + k`, `"look#" + i`) and a new 16-double matrix a fitted
  piece. The keys are value tuples and cached names now, and the matrices go into reused buffers (`HelmetFit.Multiply(a, b, into)`). Each man's hidden
  pieces read only his accessory events, not all 708 for each piece. 90 KB to 0 KB a frame; 1.15 to 0.8 ms.
- All-work GC a frame on custom500: 367 to 259 KB.

Gate 900, 882 passed, 0 failed.

## Round 12 (the men's bodies at 500)

**What the 5 ms was.** BodyRenderer already poses by screen height (viewbudget.js's own rule, ported: every frame from 80 px, every 2nd from 36, 3rd
from 16, 4th under, staggered by man; 170 of 510 posed a frame on custom500), and already draws every far crowd man on a far body. The split at 500:
posing 2.4 ms, **drawing 2.4 ms in 521 instanced calls of one man each**. In a custom battle every man is his own crowd template (no two have the same
body record), so the instancing shared nothing.

**Done (perception-based detail):** a crowd man drawn far and under `BodyRenderer.TinyPx` (40 px, the faces' and hair's line) is drawn on the far body
of the first template of his sex, his bones stretched to it with `Skinning.StretchedInverses` (the crowd's own way of wearing a template's skin). The far
body's vertices are white and the man's own colour comes from his instance, so only the shape is shared. A man crossing the line is posed at once, his
bones for the skin he is drawn on. Leads, near bodies and men at or over 40 px are posed and drawn as before. The pose rate was left as it was: it is
already the 1/2/3/4 rule the round asked for. At this bench's 1600x900 view every far man at 500 stands 16 to 40 px tall, so a line at 16 shared nothing
(tried first).

| Low, 300 frames | before | after |
|---|---|---|
| custom500 bodies | 4.86 ms, 521 calls | **2.69 ms, 15 calls** (508 men shared) |
| custom500 frame (draw + render) | 9.40 + 21.45 = 30.9 ms | 7.35 + 19.66 = **27.0 ms** (notiny in the same run: 33.0 vs 27.6) |
| sarhu60 bodies | 0.67 ms, 68 calls | **0.51 ms, 27 calls** (42 men shared) |
| sarhu60 frame | 21.2 ms | 21.4 ms (noise) |

- Tests (BodyTinyTests): only a far crowd man under 40 px is drawn tiny; on sarhu60, from 4 m and from 400 m, every man not tiny has exactly the bone
  rows he has with the shared bodies off (so the same pixels), no man is tiny from close by, and the far men are drawn on the shared body's bones.
- Proof 22 (`22-custom500-shared-far-bodies-off-on.jpg`): the 500-man battle's last bench frame with every man on his own skin and with the shared bodies;
  no difference to see at that size. FxBench: variant `notiny`, and `-benchStill DIR` saves each variant's last frame.
- Gate 902, 884 passed, 0 failed.

## The load split at 510 men (after round 12)

**How it is timed.** `LoadLap` (Viewer/Render) sums stopwatch laps by part on the viewer's load path: BattleViewer's Prepare (the renderers'
constructors and the files they read), each Build in Open (place, bodies, heads, hands and feet, machines, horses), the place's light (its air,
plants and land), the showcase's begin and Opened, and the first three frames' parts (hooked ahead of BattleViewer.Lapped). The showcase logs
`[load] the viewer's load split` after the third frame, both in play (the proof, the game) and in FxBench, which adds its own laps (scene open,
replay read, Prepare called apart, Open as a whole). There are a few dozen laps per open, about 2,500 in the body loop, and none per frame.

**custom500 on the Mac (FxBench, Low, editor, Release C#).**

| part | before | after | per man, after |
|---|---|---|---|
| Prepare (the viewer's Awake): helmet looks dressed | 5.6 s | 2.2 s (pieces on worker threads) | fixed |
| Prepare, the rest (helmet and weapon files) | 0.5 s | 0.5 s | fixed |
| bodies: the 2 leads' skins and lofted armour | 3.1 s | 3.1 s | fixed (per lead) |
| bodies: 508 crowd lofts and far bodies | 2.3 s | 0.4 s (worker threads) | 0.8 ms |
| bodies: the rest (armour started, meshes, bones, shared far bodies) | 0.5 s | 0.5 s | 1 ms |
| heads: 503 crowd heads shaped | 6.5 s | 1.2 s (worker threads) | 2.3 ms |
| heads: crowd meshes and hair (main thread) | 1.3 s | 1.4 s | 2.7 ms |
| place lit: land disc | 5.6 s | 1.2 s (rings on worker threads) | fixed (place) |
| place lit: land near map | 4.0 s | 1.2 s (rows on worker threads) | fixed (place) |
| place lit: plants, air | 1.3 s | 1.9 s (noise) | fixed (place) |
| hands, feet, machines, horses, rebuilder, showcase begin and open | 0.2 s | 0.2 s | |
| first 3 frames (helmets bound, figures, render) | 0.9 s | 0.9 s | |
| **the viewer's whole load** | **about 32 s** | **about 15 s** | |

Every fix runs the same pure build as before, on worker threads, with each result written to its own slot: each crowd template's loft and far
body, each crowd template's head shape (the meshes are still made on the main thread, in the order they were first met), each helmet-look piece's
finish (the log and the visors under a lock), each land ring, and each near-map row. The same meshes and maps come out.

**What is left, and whose it is.** The viewer's part of custom500's 130 to 220 s load here is about 15 s now (about 32 s before). The rest is
outside the viewer: scene loads, the sim's start and the producer. Of the viewer's 15 s:
- about 6 s does not depend on the men: the place's land, plants and air, the helmet looks, and the files.
- about 3 s is the two leads' lofted armour, which already runs on worker threads, one per lead.
- about 5 ms a man is the crowd: 2.3 ms shaping the head (threaded), 2.7 ms making head meshes and hair on the main thread, and 1.6 ms for the body.

Next cheap steps, not done:
- Make the crowd's hair cards on worker threads too (1.1 s).
- Keep the dressed helmet looks for the whole run, so only the first battle pays the 2.2 s.
- Make a far crowd man's head mesh lazily, when he is first drawn large (most of 500 men never are).

## Round 14 (the three cheap load steps)

- **Hair cards on worker threads.** A crowd head's hair cards (`HairCards.Build`, a pure build) are now made with its shape, on the workers, and
  only the hair mesh is made on the main thread. Crowd heads went from 2.7 s to 1.6 s (shape and cards on workers 1.28 s, head meshes 0.20 s,
  hair meshes 0.09 s).
- **Helmet looks kept across battles.** `HelmetDresser.KeepLooks`: the looks are read and dressed once per run. Nothing changes them after
  HelmetLookDress, which was checked. A next battle's dresser now takes 0.25 s instead of 2.5 s (FxBench builds one at its end). The cost is that
  the looks' pieces stay in memory between battles; they are read from 17 MB of bakes. `ForgetKeptLooks()` gives them up.
- **Lazy crowd heads.** `HeadRenderer.LazyCrowd`: a crowd template's head (shape, hair, meshes) is made at the first draw that shows one of its
  men, before any head is drawn that frame, so no man is ever drawn headless. The helmets' head ratio is set at the open, from the same radius. The
  head is the same mesh whenever it is made.
  - On custom500 this saves nothing: the opening camera sees every man, so all 503 heads are made in the first frame (1.6 s there instead of in
    Open). It only helps where the opening camera leaves men out of view.
  - Keeping pixels identical rules out a size line, because a crowd head is drawn at every size. So "far" here means "not drawn yet".
- **Test:** HeadLazyTests.
  - Looking into the sky: no crowd head is made.
  - Turned on the battle from 400 m: every crowd man drawn has his head in that same frame, with the same vertices, colours and triangles as the
    open made before.

| custom500 viewer load (FxBench, Low) | before the split | round 13 | round 14 |
|---|---|---|---|
| Prepare | 6.1 s | 2.7 s | 2.8 s (a next battle: 0.5 s) |
| Open | 24.9 s | 11.1 s | 7.5 s |
| first 3 frames (wall) | 0.9 s | 0.9 s | 2.3 s (the crowd heads) |
| **total** | **about 32 s** | **about 15 s** | **about 12.6 s** (a next battle: about 10 s) |

Gate 903, 885 passed, 0 failed.

## Round 15: the neck seam (review B#9)

- **Cause.** The seam was a shading mismatch, not a colour one.
  - The probe read the photo at the foot of the head (uv 0.37-0.63, v 0.03-0.20) for 14 leads. Photo over neutral came to 0.97-1.00 in every channel, so the head's skin colour at the neck already equals the cast skin the body is painted in.
  - The two sides were lit by different models:
    - The photo face (Hacs/Showcase/Face) is lit as skin: a wrap of 0.5 round the terminator, plus the look's subsurface, sweat and arena tan through `s.skin`.
    - The lofted armour's bare skin (the neck, arms and legs of every armoured or clothed man) was lit as the toon cloth beside it: rough, plain N.L, no wrap, no tan.
  - So at night, or with the sun low, the head's skirt showed as a hard diagonal line across the neck. In the arena the face was tanned and the body was not.
- **Fix.**
  - SplitMeshes marks bare-skin vertices in uv1.x. Every armour mesh now has the channel, with zeros where there is no skin, for the same reason the sway channels are always set.
  - ArmourSkins sets `_SkinInUv1` on the body part's material.
  - HacsUrpForward lights those vertices as the face is lit: wrap 0.5, untinted, smoothness 0.38, `s.skin = 1`.
  - Bare-body men (Hacs/Showcase/Skinned) and the parity look are unchanged.
- **Proof.** `proof/mac-fx/23-neck-seam-before-after.jpg` shows five men in four skin tones (#966851, #b08068, #95634a, #a77d64, #b07e64), in daylight (look 4) and at night (look 3). Taken with the new editor tool `Hacs.Viewer.Showcase.Editor.NeckCapture.Capture`; UnitSheets gained `-saveReplays DIR` to supply the unit fights.
- **Test.** ArmourSkinLightTests.
- **Left over (not the seam):**
  - Flat bright flaps at the collar on some kits (ashigaru, Jaguar). These are kit geometry and belong to the kit lane.
  - A faint crease where the head's skirt dips into the neck remains. It comes from the parity head lattice's skirt normals (HeadLattice); I left it, to keep parity.

Gate 905, 887 passed, 0 failed.

## Round 16: the neck crease and the collar flaps

- **The crease (fixed in the main look).**
  - **Cause.** The fold in the head lattice's normals at the jaw line. There the normals turn from the chin's underside down into the skirt, which drew a dark line about 10 levels deep at night.
  - **How it was found.** A debug capture coloured each pixel by the skirt share. The share mapping was right, but the first blend began at the jaw line, so the fold itself was never touched.
  - **Fix.**
    - HeadLattice gives each skirted photo-head vertex its skirt share (0 at the jaw line, 1 at the skirt's end, negative above it) and the neck normal its column lands on.
    - HeadRenderer.Make writes these into uv1. Painted heads, the ears and the closing ring get zeros. The photo head's block sets `_HeadFeather` and `_HeadSkin`.
    - HacsUrpForward turns the normal to the neck's, starting a skirt's length above the jaw line and finishing a third of the way down.
    - It also moves the paint part way to the cast's skin, and the gloss to the bare body's, starting 0.8 above the jaw line and finishing a fifth of the way down.
    - Positions and normals are unchanged, and the parity looks don't read uv1.
  - **Measured.** The jaw-line dip went from 9.7 to 2.8 (Jaguar) and from 10.6 to 2.8 (rifleman) at night, and from 9.1 to 8.0 and from 6.1 to 4.0 by day. By day what remains is mostly the photo's own shadow under the jaw.
  - **Tried and dropped.** A horizontal neck normal (the skirt came out about 25% brighter than the body), and dropping the paint blend (no gain).
  - **Still visible.** A soft step, about 7%, where the skirt enters the body's neck. Its size depends on the man, because the body's neck is faceted and the head can't know its normal.
- **Proof.** `proof/mac-fx/24-neck-crease-flaps-before-after.jpg` shows the ashigaru, the Jaguar, the rifleman and the gladiator, night (look 3) and day (look 4).
  - Before: the round-15 commit. After: this round.
  - Taken with NeckCapture using the round-15 arguments (`-necks <r15 replays>,2v2:3:300,staff:0:40 -looks 4,3 -yaw 40`).
- **Test.** HeadSkirtUvTests (sarhu60): uv1 is set on photo heads (the skirt and the rows above the jaw line, with unit neck normals) and is all zeros on painted heads. NeckCapture also gains `-roles`.
- **The collar flaps: not fixed. Found the cause; the plan follows.**
  - **What they are.** Pixel probes, with CPU-skinned triangles under the pixel at the capture's last frame, find the same triangles on both men:
    - The ashigaru's orange "arrow" and pale spike, and the Jaguar's thin orange spike, are **base-skin triangles of the Body part, all three corners `skin`**, not non-skin ones. They are 8 triangles about 10-11 cm long at the back of the neck, in left/right pairs.
    - Each runs from the upper back at the shoulder line (rest x about -0.12, y about 1.29 on the ashigaru) up to the nape (x -0.055, y 1.36). Examples: ashigaru 3453/3457/3452, Jaguar 3187/3191/3186.
    - Their low corners carry 25-45% weight on bones 5 and 8 (shoulders and upper arms) and the nape corner 70% on bone 3.
    - At rest they lie 1-3 cm inside the collar or pelt. They aren't stretched in the pose: posed edge over rest is at most 1.2.
    - But each is one flat triangle spanning from under the armour to the bare nape. When the head turns or the shoulders move, its plane cuts out through the collar, and the low sun lights it orange.
    - hideCovered can't drop them, because their nape corner is uncovered. Cloth sway plays no part: zeroing uv4-6 changed nothing.
  - **The Jaguar's gold rim** is a Cloth triangle on the pelt's neck opening (e.g. 829/847/848, the band y 1.30-1.38), seen from inside. Cloth is double-sided, so its back face is lit like its front.
  - **Plan (for a round of its own; it moves the fit goldens):**
    1. In the fit (FitBaseSkin, or FitFinish's relax and weights), split those long nape triangles at the collar line, so hideCovered can drop the covered half. Or pull their covered corners in under the collar by the collar's thickness plus 1 cm. Then re-run LoftFitGolden and LoftBuildGolden and accept only the changes at those vertices.
    2. Or, cheaper and Unity-only after FitFinal: in ArmourSkins.Paint, drop Body triangles that have a corner inside the covered stretch and are longer than about 6 cm. This changes the split golden (ArmourDrawTests' TriangleTarget) only for those triangles.
    3. For the rim: in HacsUrpForward, darken back faces of the Cloth part (`s.facing < 0`) by an occlusion term, only where the inside is deep (an opening narrower than about 20 cm). A plain back-face darkening would also darken capes seen from behind, so it needs that limit.

Gate 906, 888 passed, 0 failed, 18 skipped.

## Round 17: the inside of the Jaguar's pelt at the neck

- **Cause.** Cloth is double-sided, and its back face was lit as brightly as its front. Seen through the neck opening, the inside of the pelt showed as a flat, bright gold rim and flap.
- **Fix: back faces are darkened only inside narrow openings.**
  - The new `ClothOpenings` (in Armour/Loft) finds the lofted armour's open edges: edges that only one triangle uses, with points welded by position so a coordinate seam doesn't count as an edge.
  - It groups the open edges into connected runs. A run whose box is under 32 cm across counts as a narrow opening: a neck hole, an arm hole or a sleeve end.
  - Each cloth point gets a share: 1 on such an edge, easing to 0 at 9 cm in. SplitMeshes writes it to uv1.y; uv1.x is still the bare-skin mark.
  - HacsUrpForward (armour only) darkens back faces by the share: albedo to 0.3, occlusion to 0.45, gloss cut by 0.7, and sheen and coat removed.
  - A coat's or robe's hem runs round the whole man, so it is never marked and its inside looks as before. The port has no cape garment; "Mail, red cloak" and "Mail, blue cloak" are only design labels. So the long-garment checks were Saladin's surcoat and the Shaolin monk's robe, seen from behind.
- **Proof.** `proof/mac-fx/25-cloth-opening-inside-before-after.jpg`: the Jaguar by day and by night, and Saladin and the monk from behind.
  - Before and after were taken with identical NeckCapture argument lists, each with a warm-up shot first. Without the warm-up, the first shot's light differs from run to run.
  - Pixels that changed by more than 8 levels:
    - the Jaguar: 4,372 by day and 4,360 at night, at the pelt's opening;
    - Saladin from behind: 1,311, at the sleeve ends and the belt's edges; the hem didn't change;
    - the monk from behind: 164;
    - the 2v2 swordsman from behind: 589.
- **Test.** ClothOpeningsTests checks four things:
  - a 6 cm tube is marked at its edge, part way at 3 cm in, and not at 15 cm;
  - a 30 cm hem is not marked at all;
  - only the cloth is marked, and the seam between two parts is not an edge;
  - the share is written to uv1.y.
- **Left for after mac/neck lands:** the nape triangles (the collar flaps in Round 16), as the lead asked.

Gate 910, 892 passed, 0 failed, 18 skipped (the fit and split goldens among them, unchanged).

## Round 18: the Fable review's face fixes reach the showcase look

- **Finding.** The faces lane fixed A#4-A#8 and A#10 (teeth and mouth, the oily lobe, eyes and catchlight, de-light, bruise, redness, the ears' rim) in the parity shader `Shaders/HacsFace.shader`. The showcase look's twin (`Showcase/Shaders/Face.shader` + `HacsFaceSurf.g.hlsl`) was never regenerated, so play still drew the old face. `node unity/Tools~/showcase-shaders.mjs --check` failed on Face, Helm and Armour at HEAD.
- **Cause it was not regenerated.** The parity surf now writes a `SurfaceOutputSkin` (with `Oily`, `Thin`), and lights it in `LightingHacsSkin`; the generator's SHIM still calls `surf` with a `SurfaceOutputStandard`, so the regenerated face did not compile. The surf also reads `_LightColor0`, `ShadeSH9`, `HacsProbeIrradiance`, `UNITY_PI` and `tex2Dlod`, which the URP twin had no names for.
- **Fix.**
  - Ran the generator (not edited). Face, Helm and Armour twins now carry the parity text; Helm and Armour also gain B#5's steel albedo cap and plate overlap occlusion, which act only when `uHacsLook` > 0.5 (Profile.Polished).
  - `HacsUrp.hlsl`: the built-in names above for the forward pass (`_LightColor0` = URP main light, `ShadeSH9` = URP SH, `HacsProbeIrradiance` = SH x pi, `tex2Dlod`), and `HacsSurf.oily / thin / thinTint`.
  - `HacsUrpForward.hlsl`: LightingHacsSkin's three extras ported: the oily second lobe (power 120, Schlick), the ear rim lit through from behind, and the weak-key warm fill.
  - `HacsFaceSurf.g.hlsl` SHIM, two hand lines (generated file): `SurfaceOutputSkin o` instead of `SurfaceOutputStandard o`, then `s.oily = o.Oily * _Sheen; s.thin = o.Thin; s.thinTint = _ScatterTint.rgb * _ScatterTint.rgb;`. **Hub:** please fold these into the generator's Face block (the shared SHIM is fine for Helm/Armour), after which `--check` should pass for the Face too.
- **Parity look and JS-exact goldens:** untouched (no file under `Shaders/` or the goldens changed).
- **Proof.** `proof/mac-fx/26-showcase-face-twin-before-after.jpg`: gladiator and law-officer by day, the 2v2 man and the bald staff fighter in the ring at night. After: catchlights in the eyes, red ears lit through, the de-lit nose and brow, the oily sheen on forehead and nose.
- **Gate (round 19 correction).** Round 18's first gate run left out `-nographics`, so Unity ran on the Metal device instead of the Null device that earlier gates used. On Metal, 15 draw tests fail (BodyTiny, CrowdLod, FighterRebuild, HandsFeetDraw, HeadLazy, HorseTack, Machine, V13Draw), with a null material from `Graphics.DrawMeshInstanced` or a NullReferenceException: they build `new BodyRenderer(null)` with no armour shader, which draws bodies with a null material. The Null device skips the draw. They fail the same way at 247047196 when run on Metal, so neither the code nor the project state changed. Re-run with `-nographics`: see the gate line below. **Hub:** those tests are only green on the Null device. To make them pass on a real GPU as well, give them a throwaway material, or have `BodyRenderer.Flush` skip the draw when the material is null.
- **Skipped from the review list:** A#2-11 and B#1, 2, 4, 5, 7, 8, 10-12 are done in the needs files (this round brings A#4-8 and A#10 into the showcase look). B#3 and B#6's lace colours are content. B#9 was fixed in round 15; only the nape flaps are held for the golden rebaseline. Hair volume and the flat black beards belong to the hair lane. The pale infantry boots are a hub call. Historical items are content.
- **Gate:** 910 total, 892 passed, 0 failed, 18 skipped, with `-nographics` (the Null device, as in every earlier gate), on 7de50fd04.

## Round 20: the hair lane's Fable review items (beards as slabs, hair volume), main look only

- **Cause of the slab.** Three things, found with a debug render of the beard's layers:
  - The beard's strand cells, at 0.55 of the cap's, put several hairs in one pixel even close up (`blur` ~1). So every layer was drawn as the hairs' mean coverage: solid.
  - Under the shell, the painted beard (`Hacs/Face`) kept the skin's gloss, and since round 18 the oily lobe too. So under the sun it shone as one smooth black sheet.
  - The shell's normal is the smooth mass's, so the light fell on it as on one surface.
- **Fix (showcase look only; the parity looks are unchanged).**
  - `HacsHairStrands.hlsl`: a new `hhShowcase` static, set only by Hacs/Hair's URP pass (the built-in pass leaves it at 0, so its output is the same). With it on, a beard shell has:
    - coarser strands (0.32 of the cap's cells);
    - finer strands with gaps, fewer in the outer layers, shorter and sparser toward the beard's edge;
    - a thinner far mean;
    - inner layers shaded darker, and a per-strand tone.
  - `HacsHair.shader` URP pass:
    - Each strand gets its own normal, turned about the strand by its number, so the mass reads as fibres. None where a pixel holds several strands.
    - Hair albedo has a floor of 0.016 linear: the looks' near-black #120d0a is darker than any real hair.
    - `_Volume`: a bare head's cap layers (kinds 0 and 1) are pushed out by `_Volume` x 2 cm x layer², in the forward and shadow passes. `HeadRendererHair` sets `_Volume` by hair length (short 0.5, medium 0.9, long 1.2) when `HelmOf(record)` is None, and 0 under any headgear, so nothing pokes through a band, a brim or a helmet.
  - `HacsFace.shader`: under `#ifdef HACS_SHOWCASE`, the painted beard is matte (roughness at least 0.85) and the oily lobe is off on it. `HACS_SHOWCASE` is defined only in `Showcase/Shaders/HacsUrp.hlsl`, so the built-in parity face compiles to the same code as before. I re-ran `showcase-shaders.mjs` and re-applied round 18's two shim lines in `HacsFaceSurf.g.hlsl`, which the hub still needs to fold into the generator.
  - `NeckCapture`: `fight:man:frame:bare` takes the man's headgear off for the shot (as HairCapture's bare shots do) and puts it back afterwards.
- **Proof.** `proof/mac-fx/27-beards-hair-volume-before-after.jpg`:
  - five bearded men by day and night: the sipahi, the rifleman, Zhao Wu, Chen Er, and the knight;
  - the pageboy knight by day and night, close;
  - the knight at 3 m.
  The beards now read as hair: strands, gaps and a broken edge, no gloss.
- **What is still open.**
  - Volume: the pageboy's cap is visibly fuller close up, but at 3-4 m the change is small (about 1,000 pixels). The skull-cap read at a distance needs the styles' own cap thickness (HairStyles/HairCards), which is shared by every look, so I did not change it. That is the owner's choice of port or asset, as the review says.
  - The thin moustache shell (sarhu60 m33) still reads dark and flat.
  - The long-haired men in the bundled replays all wear helmets that hide the hair, so the "long hair" shots are pageboys and a queue with the helmet taken off.
- **Gate:** 910 total, 892 passed, 0 failed, 18 skipped, with `-nographics`. Compile checked on Metal in the capture runs: no shader errors.

## Round 21: pilot-next merged; the thin moustache

- **Merge.** I merged `origin/unity-port/pilot-next` @9251cb637 (merge only, no conflicts).
- **Generator: the skin shim is not there.** The brief said the hub had added a skin shim to `showcase-shaders.mjs`, but neither pilot-next nor any remote branch has it: no `SurfaceOutputSkin` or `s.oily` in any branch's copy of the generator, and its last commit is 704029a6d (F5).
  - Running the generator gives back the old SHIM: `SurfaceOutputStandard o` passed to a `surf` that takes `SurfaceOutputSkin`. That does not compile, so the showcase face would not draw.
  - So I kept the two hand-written SHIM lines in `HacsFaceSurf.g.hlsl`, and `--check` still exits 1 on that one file.
  - **Hub:** in the Face block's SHIM, use `SurfaceOutputSkin o = (SurfaceOutputSkin)0;` and, after `s.skin = 1;`, add `s.oily = o.Oily * _Sheen; s.thin = o.Thin; s.thinTint = _ScatterTint.rgb * _ScatterTint.rgb;`. Then `--check` exits 0. Every other twin matches the generator.
- **Cause of the flat moustache.** A moustache's shell over the upper lip is seen almost edge-on. So even with round 20's coarser beard cells, its layers are drawn as the hairs' mean (`blur` ~1, checked with a debug render of the shell). That mean was even, so it drew as one dark plate, lit by one even band of sheen.
- **Fix (showcase only, `hhShowcase`).**
  - In the beard shell's averaged mean, two noises (about 15 and 45 cells across the face) break the moustache into clumps. Gaps open toward its edge and in the outer layers, so it is tufts, not a plate.
  - The clump noise stands in for the strand's number where hairs are averaged. It gives each clump its own tone and its own normal (half the strand turn).
  - The URP pass dims and breaks the averaged sheen of a beard shell (x 0.35 to 0.85 by clump).
- **Proof.** `proof/mac-fx/28-moustache-before-after.jpg`: Mergen (sarhu60 m33) by day and night, the Garrison Swordsman, the One-Eyed Dragon and Wu Fu, at 2x crops.
  - The plate's gloss is gone and the moustaches are tufts with gaps.
  - Black moustaches stay dark, as black hair is.
  - Wu Fu's after shot came out with a darker overall exposure than his before shot, so judge his row by the moustache's shape.
- **Gate:** 915 total, 897 passed, 0 failed, 18 skipped, with `-nographics`, after the merge. No shader errors in the Metal capture runs.

## Round 22: the viewer's Mono heap at custom500 (hub's Mono profile: 707 MB heap, 565 full GCs a minute)

- **Merge.** I merged `origin/unity-port/pilot-next` @404c639e (merge only, no conflicts).
- **Tools.**
  - `Showcase/Editor/HeapCensus.cs` walks every object reached from the viewer, the director, the replay and the Hacs assemblies' statics, field by field. Each object is counted once and charged to the first owner that reaches it. Sizes are Mono's 64-bit layout, near enough. UnityEngine.Objects are not walked, since their data is native.
  - `FxBench -census [-censusDepth N] [-censusTop N]` logs it after the open, at frame 30 and at the run's last frames, with Mono's used size and the live heap.
  - `LoadLap.MemoryOn` (set by `-census`) adds each load lap's heap growth to the summary. It is off in play.
- **Census at custom500, editor, look 4** (MB charged to each owner):

  | owner | before (frame 30) | after (frame 155) |
  |---|---|---|
  | helmet looks (`HelmetLooks`: file pieces, its Raw, paint) | 146.1 | 81.8 |
  | replays' helmets (`_renderer`: file pieces and Raw) | 93.6 | 15.2 (the gzip file only) |
  | crowd heads' hair (`HairDraw` points, offsets, cards' build) | 89.9 | ~0 |
  | looks renderer (sheet images' pixels) | 43.1 | 14.0 |
  | the replay's bytes (`RecordedJsFrames._raw`, editor bench only; the player has LiveJsFrames) | 59.6 | 59.6 |
  | everything else of the viewer | ~50 | ~50 |
  | statics (tables, BaseRig, AirNoise) | 12.1 | 12.2 |
  | **all reached** | **494.9** | **233.7** |
  | **the viewer without the replay's bytes** | **~435** | **~174** |

  The editor's live heap after a forced collection went from 881 MB to 605 MB (the editor's own share is in both).
- **The cuts** (behaviour-neutral: no mesh is made unreadable, nothing drawn changes).
  1. `HelmetMeshFile.Raw`, the inflated file kept beside the arrays copied out of it, is only kept when asked for (`keepRaw`). The tests that hash the stored bytes still ask; the viewer does not. That is 64 MB (looks) and 44 MB (replays' helmets).
  2. The replays' helmets file is lazy (`FromBytes(..., lazy: true)`). Keys, groups and fit blocks are read at load; a piece's arrays are read the first time they are asked for, through `HelmetPiece` properties (thread-safe, a lock and a volatile owner). The gzip file (15 MB) is kept; its inflated form is let go 120 draws after the last piece read (`SettleIfIdle`, from `HelmetDresser.Draw`). A custom battle's men wear the looks, so at custom500 none of its pieces is ever read.
  3. Helmet sheet images are lazy in the same way, both the replays' and the looks' own. Once a sheet's texture is made, its pixels are let go; one texture per image is shared by both renderers. A lazy image read again comes back from the file. An eager file's images, as the tests read them, are kept.
  4. A crowd template's hair (`HeadRenderer`, `crowd: true`) keeps only its mesh, block and triangle counts. No face moves it (FollowFace is a full head's) and it never swings (SwingHair is a full head's). Its points, base, offsets, anchors, weights and the cards' build are let go. FollowFace returns if it is ever given such hair.
- **What is left, and why I did not cut it.**
  - The looks' pieces (69 MB) are all dressed at load (`HelmetLookDress.Apply`, every piece) and kept across battles (`KeepLooks`). Making them lazy means dressing a piece when it is first used, which changes the round-14 load design. That is the next lever.
  - The replay bytes are the hub's.
  - Lands' maps (8 MB) and bodies' rows (7 MB) are used every frame.
- **GC count and frame cost** (editor bench, 780 frames, about 30 s, no census):
  - before: 26 collections, 115 KB allocated a frame, 7.48 ms draw + 30.5 ms render;
  - after: 29 collections, 115 KB a frame, 7.44 ms draw + 31.9 ms render (render within run-to-run noise).
  - The count of collections follows the allocation rate, which did not change. What the cuts change is each collection's cost: Boehm scans the whole heap, which is now about 260 MB smaller at custom500. The editor cannot show that, so **the hub should re-profile on the Windows Mono player** for the real heap, GCs a minute and stall.
- **Gate:** 918 total, 900 passed, 0 failed, 18 skipped, with `-nographics`. One fix on the way there: releasing a sheet image's pixels broke `HelmetTests.TheSheetsAreTheOnesTheGoldenDecoded`, which reads a file a renderer had drawn from. Now only a lazy file's images are released, and they can be read again. Sanity shots of the duel samurai and a sarhu bannerman show helmets and sheets drawn as before.

## Round 23: the looks' pieces, read and finished on first use

- **What changed.**
  - `HelmetLooks.Lazily(meshes, paint, meshesAgain)`: the looks file reads only keys, groups and fit blocks at load. A piece's arrays and its paint (`Role`, `A`, `W`) are read the first time anything asks for them. Then its finish (`HelmetLookDress`) runs, before any reader sees the piece. The hook is `HelmetMeshFile.Dress`, run under the piece's own lock. Re-entry from the same thread is guarded, and other threads wait.
  - `HelmetLookDress.Apply` on lazy looks only sets the hook. Eager looks (the tests' `FromBytes`) are finished whole, as before. A riot visor is made from the look's radius when it is first asked for. `Done` and `Visors` are weak tables now, so they no longer hold old looks alive.
  - `HelmetPiece.Vertices` is a property that reads the piece. The paint check and the file's own reader use the header count (`VerticesRead`).
  - `HelmetDresser.Open(source)` is called from `BattleViewer.Open`. It binds the men's looks at the open, reads and finishes only the pieces they wear on worker threads (`HelmetLooks.Warm`), then lets the inflated files and the packed copy go (`Settle`; `PackedAgain` reads the Resources asset again if a later piece is wanted).
  - `KeepLooks` and `_kept` are removed. Nothing is resident across battles: a next battle reads the keys and its own pieces.
- **Census at custom500, editor, look 4** (frame 155, MB):

  | owner | before | after |
  |---|---|---|
  | `Helmets._looks` | 81.8 | 10.8 (55 of 299 pieces, the paint's 0.14 MB file) |
  | all reached | 233.7 | 162.5 |

  After the open: 80.2 → 9.2 MB (306.8 → 236.0 MB reached).
- **Load and first frames** (laps):
  - prepare, helmet dresser: 2.500 s → 0.281 s (the 2.2 s finish of all 299 pieces is gone);
  - open (new): bind 0.31 s (moved out of the first frame) + 55 pieces read and finished 0.62 s;
  - first frames' helmets lap 0.234 → 0.155 s; the first frames' wall time 2.497 → 2.299 s;
  - a next battle's dresser: 193 ms (kept looks) → 369 ms (the lazy read), plus its own pieces at its open.
- **Looks identical.** `LooksFinishTests.ALazyPieceIsReadAndFinishedOnFirstUseAsTheWholeFileIs` checks one piece of every finish plus plain pieces, read one by one and warmed on workers. Each matches the whole file finished at once, array for array: positions, normals, uv, colours, rough, metal, indices, exact, roles, A, W and tint. It also checks that pieces nobody asks for stay unread, and that a piece read after a settle fetches the packed file again.
- **Frame cost:** 8.25 + 31.71 ms before → 7.80 + 31.74 ms after (noise).
- **Gate:** 919 total, 901 passed, 0 failed, 18 skipped, with `-nographics` (one more test than round 22: the lazy-looks test).

## Round 24: the viewer's per-frame garbage at custom500

- **Tools.**
  - `Showcase/Editor/AllocProbe.cs` with `FxBench -allocProbe N [-allocTop K] [-allocDepth D]`: Unity's profiler (editor profiling, allocation call stacks) records N steady frames from frame 100. Each GC.Alloc sample is then charged to its thread, to the marker path above it, and to its managed call site (the innermost D frames).
  - `FxCost` now leaves out a frame in which a collection ran. Before, the heap's fall during a GC read as a negative lap (round 22's "render -26 KB"), and the per-part bytes are now honest.
- **Where it came from (before).**
  - The profiler counter read 115 KB a frame, with every one of the 780 frames over 1 KB.
  - The steady per-frame part (main thread, about 6 KB a frame and in every frame):
    - a `System.Random` per impact, hit, landing and splash (`ImpactFx`, `HitFx`, `SplashFx`), plus a delegate per `Random3(R)`;
    - a `ShowcaseLook.Clone` and a joined key in `PlaceLookApplier.Spec`/`Resolve` four times a frame (`ShowcaseDirector.LookHere`);
    - three `GroundAt` delegates a frame in `ShowcaseDirector.Place`;
    - `SmokeRules.KindOf`'s `ToLowerInvariant` and nine `q + ":"` strings for each shooter.
  - The rest came in spikes in about 48 frames: hand meshes built on the thread-pool workers (`HandForm.HandParts`, 81 built in the run). The biggest sites were:
    - `Normals`'s dictionary and three arrays per triangle;
    - `Ring.At`'s two arrays per section point;
    - `HandMesh`'s growing lists;
    - `Place`/`Turned`'s two arrays per vertex.
- **Cuts** (looks unchanged; the JS-exact goldens pass):
  - `SeedRandom`: System.Random's own algorithm, re-seeded per event; a test checks it against System.Random seed for seed;
  - `ShowcaseLook.CopyFrom` into four kept looks; `Resolve` keeps the last place;
  - one cached `GroundAt` delegate;
  - `KindOf` lowers the text only when it has an upper-case letter, and matches `q:` in place, with a test;
  - in `HandForm`:
    - `HandMesh` lists come from a shared pool;
    - `Normals` uses per-worker scratch and an inline cross product (same terms);
    - `Ring.At` writes into a per-worker arena of point arrays, open only inside `HandParts`;
    - `Place` returns three doubles instead of two arrays.
- **After** (editor bench, 780 frames):

  | | before | after |
  |---|---|---|
  | profiler "GC Allocated In Frame", mean | 115.1 KB | 22.8 KB |
  | frames over 1 KB | 780 of 780 | 99 of 780 (the hand builds and a few new batches) |
  | collections (editor, about 30 s) | 34 | 29 |
  | FxCost by part, KB a frame (mean): render (workers' builds landing in it) | 84.1 | 12.5 |
  | figures (hand jobs, new batches) | 23.7 | 9.1 |
  | impacts | 1.6 | 0.24 |
  | director camera | 0.8 | 0.01 |
  | hits | 0.45 | 0 |
  | probe | 0.38 | 0.02 |
  | draw + render ms | 7.36 + 30.53 | 7.51 + 30.80 (noise) |

- **The hub's share.**
  - No allocation site in `RecordedJsFrames` or `LiveJsFrames` appears in the probe. Recorded playback reads frames into the caller's buffers.
  - The live path is not run by this bench. Note that `LiveFramesTests.ReadingLiveFramesIsAllocationFree…` asserts with `GC.GetAllocatedBytesForCurrentThread`, which reads 0 under Unity's Mono, so that check proves nothing. The AllocProbe can measure it in a live run.
- **What is left.**
  - The hand builds themselves (on workers): the ring objects and their point lists, the output arrays, and `Join`'s copies, about 0.2 MB a build.
  - One-time batch and weapon-mesh creation.
  - URP's own allocations (under 1 KB, Unity's).
- **AllocProbe, 117 recorded frames:**
  - all threads: 32.8 → 13.4 KB a frame;
  - workers (hand builds): 26.6 → 11.2 KB;
  - main thread: 6.2 → 2.1 KB, of which 1.8 KB is a new weapon batch made once (`InstanceBatch`), not every frame.
  - The worker's top sites now: `DigitRings.AddRing` (the ring's point list), `BuildParts`' output arrays, `Ring.Section`, `PalmPoint`/`KnuckleLine`.
- **Gate:** 921 total, 903 passed, 0 failed, 18 skipped, with `-nographics`.

## Round 25: the HandForm rewrite (the hands' per-build garbage)

- **What changed** (`Kit/HandForm.cs`; the JS-exact hand goldens are bit-identical, with the same operations in the same order):
  - **A build's scratch.** While `HandParts` builds a hand, each worker thread keeps and reuses its own scratch, cleared by a generation number at each build's open:
    - the small vectors (`Add`, `Sub`, `Cross`, `Scaled`, `Unit`, `Turn`, `Between`, `PalmPoint`, `Ring.At`, the frames);
    - the rings (`Ring.Section`, the apex ring), their point lists and the `Digit`s;
    - the segments and segment arrays (`Chain`);
    - the rows (`int[]` by length) and the row and ring lists of `DigitRings`, `DigitSkin`, `Lames`, `Scales`, `MittenLames`, `BackPlate`, `CuffPiece` and `BuildParts`;
    - the `Context`, `Section` and `WristRing` objects.
    - With the scratch closed (`HandPose`, `Reach`, `HandBlend`, a test's own calls) everything is new, as before.
  - **The parts' arrays** (positions, normals, uvs, indices, and `Join`/`Cat`'s copies) come from a shared pool, kept by exact length. `HandsFeetRenderer` gives them back (`HandForm.Recycle`) once its accumulator has copied them, and `Join` gives back the two parts it joins.
  - **Other cuts:**
    - `KnuckleLine` reads the roots in place, with no array per call;
    - `SizesOf` is made once per girth;
    - `DigitAt` and the part search use a loop instead of a lambda;
    - the constant arrays (web shares, mitten turns, digit orders) are static.
  - **Two non-hand sites on sarhu60:**
    - `Three.BaseFrame` (horse legs) uses three thread-kept axes instead of three new arrays per leg per frame;
    - `PlaceLookApplier.Move` uses a kept tint array.
- **Test.** `HandScratchTests.AHandFromTheScratchIsTheHandMadeNew` builds every cover with seven holds, both sides, low and full detail, with everything new (`HandForm.ScratchOn = false`). It then builds them twice more on four threads with pooled arrays given back between builds, and checks every array is equal bit for bit.
- **Measured** (editor bench; the probe covers frames 100 to 220):

  | | custom500 before | custom500 after | sarhu60 before | sarhu60 after |
  |---|---|---|---|---|
  | profiler "GC Allocated In Frame", mean | 22.8 KB | 5.1 KB | 35.5 KB | 4.9 KB |
  | frames over 1 KB (of 780) | 99 | 99 | 780 | 182 |
  | collections | 29 | 25 | 9 | 10 |
  | AllocProbe, all threads, a frame | 13.4 KB | 10.7 KB | 28.7 KB | 0.9 KB |
  | of which the workers (hand builds) | 11.2 KB | 8.6 KB | 26.7 KB | 0.36 KB |
  | hand meshes built | 81 | 81 | 141 | 141 |
  | draw + render ms | 7.51 + 30.80 | 7.32 + 31.92 | 4.67 + 26.30 | 4.56 + 25.85 |

- **What is left.**
  - custom500's probe window holds the first hand builds of each new thread-pool thread. Each thread grows its own scratch once (`Normals`' arrays, the kept vectors), and that is the 8.6 KB. Over the whole run the counter reads 5.1 KB a frame. Round 26's fixed viewer workers keep the scratch warm on a few long-lived threads.
  - Elsewhere: a new weapon batch made once (`InstanceBatch`, 1.4 KB), blood stains on sarhu (3.6 KB a frame in decal bursts), and URP's own.
- **Gate:** 922 total, 904 passed, 0 failed, 18 skipped, with `-nographics`.
- **Bench note.** On this Mac, an FxBench editor sometimes never started its `-executeMethod` (it stopped at "TrimDiskCacheJob"). That happened when the previous run had left the SteamAudio plugin metas deleted. Restoring the churn before each run, with a retry, fixed it.

## Round 26: the live frame's tail at custom500 (pilot-next 84def7a9 merged)

- **Tool.** `Showcase/Editor/SlowFrameProbe.cs` profiles the LIVE path: BigBattleProof, `-hacsBattle custom500`, with `-slowProbe N [-slowProbeDepth D] [-slowProbeWait s] [-slowProbeDeep -slowProbeRoots a,b]`.
  - Unity's profiler records the battle's frames once it is showing. Each frame's main-thread time is charged to its marker paths, and the frames over 16.7 ms are kept apart.
  - Each frame is put in a bucket by the sim frames that arrived in it. `BattleViewer` emits an empty marker for this, `Hacs.SimFramesArrived.0/1/2/3+`.
  - Other threads' busy time is summed by thread name.
  - `-slowProbeDeep` turns on deep profiling. `-slowProbeRoots` keeps only the subtrees named, which gives call sites (times inflated, shares kept).
- **What spikes (before, Mac editor, 1988 frames profiled).** The frames that take in sim frames are the slow ones:

  | sim frames arrived in the frame | frames | mean ms | p95 ms |
  |---|---|---|---|
  | 0 | 1745 | 8.2 | 11.6 |
  | 1 | 23 | 23.4 | 31.3 |
  | 2 | 220 | 31.3 | 44.0 |

  - The sim delivers its frames two at a time, about one draw in eight. Two costs were paid in that draw, once per sim frame:
  - **The blood** (`ShowcaseBlood` → `BloodPlayer.RunTo` → `Step`, about 5 ms a step). Every step remade all 510 men's bone frames (`Rig.BoneFrames`, `Rig.CoherentFrames`), and two steps ran in the same draw.
  - **The live watch's packets** (`LiveWatch.Update` → `CSharpSim.Pump` → `LiveReceiver.Apply` → `LiveJsFrames.Apply`). By the deep profile's call sites:
    - 93% is `HacsAudio.Hear` → `HearPacket`: `AudioJson.Parse` of the sound packet (70%) and `AudioFighter.Read` (25%);
    - 4% is `LiveStatus.Read`;
    - 2% is `LivePad.Tick`.
  - The skinning upload, the crowd rebuild and the hand builds landing do not show (under 0.1 ms; `HandsFeet.Collect` has a marker now).
- **Cuts** (viewer side; no hub file touched):
  - `ViewerWorkers` (Render):
    - the viewer's own long-lived workers, `Count` = processor count − 2 (the main thread and the sim's worker each keep a core), from 1 to 4, at BelowNormal priority;
    - the hand jobs go there, not to the thread pool, so a build's scratch also stays warm (round 25's remainder);
    - the in-play `Parallel` calls (`HelmetLookDress.Apply`, `HelmetLooks.Warm`) are capped to `Count`.
  - **The blood.**
    - Live, `RunTo` runs one frame of the record a draw (`most` = 1; a seek of 30 or more runs whole). The second frame goes to the next draw, so the same frames run in the same order.
    - Each step's men run on the main thread and one more (`ViewerWorkers.InFrame`, 32 men a batch), each man by his own calls. Four threads took a few per cent off the sim's steps; two do not.
    - Under 64 men (the goldens' duels) it runs as before.
  - **The sound packet.** `HacsAudio.Hear` reads its JSON on a viewer worker. `HacsAudio.Update` hears the read packets in arrival order at the next frame's start; a packet not yet read holds back those after it.
  - `-hacsFrameAsBefore` on the command line (`ViewerWorkers.AsBefore`) restores all three. It is used for before-and-after runs on one build.
- **Measured** (BigBattleProof, live custom500, 30 s, Mac editor M1 Pro, uncapped; before and after interleaved on one build):
  - This Mac has two states. When quiet, p50 is about 7 ms. When busy, another lane's Unity is drawing and p50 is about 14 ms. So the runs are paired.

  | run | p50 | p95 | p99 | over 16.7 ms | over 33 ms | sim real-time factor | sim tick mean |
  |---|---|---|---|---|---|---|---|
  | quiet, as before (off2) | 7.52 | 27.93 | 33.04 | 361 of 2986 (12%) | 30 | 0.37x | 76.3 ms |
  | quiet, round 26, 4 threads (on2) | 7.02 | **12.92** | **16.16** | 30 of 3823 (0.8%) | 2 | 0.33x | 83.7 ms |
  | busy, as before (off4, off5) | 14.8, 13.8 | 47.4, 50.3 | 59.0, 61.6 | 39%, 33% | 316, 326 | 0.33x, 0.29x | 79.3, 86.9 ms |
  | busy, round 26, 2 threads (on4, on5) | 14.2, 13.8 | 39.7, 41.6 | 46.7, 48.2 | 37%, 36% | 169, 197 | 0.33x, 0.29x | 82.9, 84.4 ms |

  - The live watch went from 0.77–1.38 to 0.07–0.17 ms a frame mean, and the blood from 1.3–2.6 to 0.3–1.2 ms.
  - The profile run (profiler on, after) put the arrival frames at 12.3 to 12.7 ms mean, against 23 to 31 before.
  - With 4 blood threads, the sim's tick mean rose 3 to 9% (0.37x to 0.33x in the quiet pair). With 2 threads it matched in both busy pairs, at the same real-time factors.
- **What is left.**
  - On the busy Mac the floor is the GPU and other processes, not this frame's script.
  - GC: 52 to 65 full collections in 30 s, with an 860 MB Mono heap. Most of the garbage is the sim's own and the packet decoding's.
  - `GarbageCollector.CollectIncremental` and `MemoryFrameMaintenance` are the top slow-frame items after the cuts.
  - For the hub (Viewer/Live, Frames):
    - `LiveJsFrames.Apply` calls `HacsAudio.Hear` with a fresh UTF-8 string per packet;
    - the sound packet's whole fighters list (510 men) is JSON, about 1 ms to read even on a worker. A binary form would cost the main thread nothing.
- **Gate:** 922 total, 904 passed, 0 failed, 18 skipped, with `-nographics`.

## Round 27: worker overrides, the counts logged, the applied-frame work in the live summary (pilot-next e5ef28c0 merged)

- **Command line** (read once; no rebuild needed):
  - `-viewerWorkers N` (1 to 16) sets `ViewerWorkers.Count`. The default is processor count − 2, clamped to 1–4.
  - `-bloodThreads N` (1 to 16) sets the blood step's split, main thread included. 1 runs it all on the main thread, with no `Parallel.For`. The default is min(2, workers).
  - `-viewerWorkerPriority normal|below` sets the workers' priority. The default is below normal.
- **Logged.**
  - At a live battle's open, `BattleViewer.Open` logs `[viewer workers] N viewer worker(s), M blood thread(s), priority P; Environment.ProcessorCount X, SystemInfo.processorCount Y`.
  - PlayerProof's battle.txt carries the same line, plus a new `applied-frame work on the main thread` line (`AppliedCost`). That line gives, over the measured frames:
    - how many frames took in sim frames;
    - the blood's main-thread ms per frame, its worst frame, and its steps with ms per step;
    - the sound packets heard: ms per frame, worst, and ms per packet. This covers the UTF-8 decode in the pump and the hearing in `HacsAudio.Update`.
- **Mac test** (live custom500, 30 s, M1 Pro; ProcessorCount 10 and SystemInfo 10, so the defaults are 4 workers and 2 blood threads). The machine was quiet for def1 only, so def2 against one1/one2 is the fair comparison:

  | run | p50 | p95 | p99 | over 16.7 ms | blood ms/frame, per step | sound ms/frame | sim tick mean, real-time |
  |---|---|---|---|---|---|---|---|
  | def1, defaults (quiet Mac) | 7.10 | 14.19 | 18.18 | 71 of 3674 | 0.59, 3.36 | 0.06 | 81.9 ms, 0.36x |
  | def2, defaults (busy Mac) | 15.68 | 40.20 | 45.38 | 702 of 1636 | 1.28, 3.44 | 0.15 | 82.7 ms, 0.34x |
  | one1, `-viewerWorkers 1 -bloodThreads 1` (busy) | 15.04 | 43.43 | 49.09 | 705 of 1578 | 2.60, 6.47 | 0.16 | 80.4 ms, 0.35x |
  | one2, the same (busy) | 15.88 | 44.07 | 50.51 | 736 of 1545 | 2.73, 6.53 | 0.15 | 79.1 ms, 0.36x |

  - One blood thread doubles the step (3.4 to 6.5 ms) and adds about 1 ms to p99 and 3–4 ms to p95. The sim's ticks were 2–4% faster, which is within this Mac's noise.
  - That is no clear rule, so the defaults stay. The quiet def1 run confirms round 26's quiet result with 2 blood threads (p95 14.2, p99 18.2).
  - On the p50 frame the applied-frame work is small: blood 0.6 to 1.3 ms per frame mean, the sound under 0.2. The Mac's p50 is set elsewhere (render, GPU, machine load). The hub's new summary line will say whether that holds on Windows.
- **Gate:** 922 total, 904 passed, 0 failed, 18 skipped, with `-nographics`.

## Round 28: viewer workers default to two

- Merged pilot-next 9e606ff6 (w4d), merge only.
- `ViewerWorkers.Count` now defaults to `max(1, min(2, processor count - 2))`; it was at most 4. Blood threads stay at 2 (`min(2, Count)`), priority stays BelowNormal. `-viewerWorkers N` still overrides.
- Why: the hub's Windows custom500 runs (60 s, 24 logical cores) gave p95 17.8 / 16.6 / 18.8 ms and 0.73x / 0.80x / - real time for 4 / 2 / 1 workers; 2 was best.
- Mac check, one pair, custom500 30 s, 10 cores. The Mac was in its busy state (another lane's Unity drawing, p50 about 15 ms), the same for both runs:

| Workers | p50 | p95 | p99 | over 16.7 ms | blood ms/frame | sim tick mean | real time |
|---|---|---|---|---|---|---|---|
| 4 | 16.17 | 39.49 | 44.37 | 755 of 1652 (46%) | 1.43 | 74.4 | 0.39x |
| 2 (new default) | 15.02 | 39.01 | 45.90 | 657 of 1710 (38%) | 1.28 | 75.0 | 0.37x |

- On the Mac, 2 is no worse than 4: slightly fewer slow frames, and the same p95 and sim within noise. Logs are in aw-logs/fx/r28/.

## Round 29: PlaceView's Trilight on the iOS target (not affected)

- pilot-next 9e606ff6 is still the latest, and it is already in.
- The question came from the flagship's edoMansion fix (482c6c114 on mac/flagship). Under Trilight on the iOS target, URP Terrain/Lit was lit by a stale flat ambient, and the fix gives Trilight's harmonics as Custom. Does `PlaceView.ApplyLight`, which sets Trilight for the place's hemisphere, have the same problem?
- PlaceView's Trilight is what the classic (parity) look draws with. In the official look, `EnvRig.Apply` sets Flat over it.
- How it was checked: ViewerCapture.Capture (all 14 shots: duel, staff, 2v2, mounted, sarhu60) in both looks on the Mac and with `-buildTarget iOS` in a temporary worktree, which was removed afterwards.
  - Classic: the mean colour of every shot is the same to 0.1 of 255 on each channel. 95% of pixels are equal, nearly all the rest are 1 level off, and a few edge pixels differ more (texture compression).
  - Official: every shot is within 1% (worst sarhu60 f420 close, 96.5 against 95.6 red). That is texture-format noise. The flagship's stale ambient was a 9% shift.
- Not affected, so PlaceView is unchanged and the Mac images are untouched. Logs and images are in aw-logs/fx/r29/ (mac0/ios0 classic, mac1/ios1 official).

## Round 30: the 500-man battle's slow-frame tail (viewer side)

- Merged pilot-next 240e6a63 (w4g); it was a fast-forward.
- Measured with the live PlayerProof custom500 (BigBattleProof) and `-slowProbe`, plus a deep profile rooted at BattleViewer.Update.
  - FxBench `-replay custom500 -look -1`: the replay is seeked, so the blood runs whole and there is no live tail. Draw was 7.0 ms and render 28.7 ms at 1600x900 on a busy Mac (GPU). It has no `-slowProbe`, because the probe waits for a live watch.
- What the slow frames spent their time on (Mac, busy state, live, 2,189 frames profiled):
  - BattleViewer.Update was +3.2 ms over the frame mean in slow frames. Most of it was the blood: BloodPlayer.RunTo, each man's move and bone frames for all 500 men every sim frame, 3.3 to 3.9 ms a step, a step a draw while frames arrive. Frames that took in two sim frames averaged 29 ms against 19 ms.
  - Render submit was +2.2 to +3.6 ms (GPU and driver; another lane's Unity draws on the same GPU).
  - Bodies +0.7 to +1.1 ms, Heads +0.3 ms.
  - GC: CollectIncremental 0.2 to 0.3 ms a frame. That is not a tail cause now, at 80 to 145 collections a minute in both builds.
  - UI Toolkit UpdatePanels costs 2 ms on every frame, but only +0.1 to +0.2 ms more in slow frames, so it is not a tail cause.
  - The blood draw's DrawStains read every stain projector's transform position each frame (up to 3,200): 0.64 ms a frame in the deep profile.
- Fixes, both in Showcase/Fx/Blood:
  1. **Blood made ahead** (`BloodPlayer.RunLive`, live only). The next frame's men (move, velocity, bone frames) are made on a viewer worker between draws, into arrays of their own. The next draw swaps them in and finishes the step on the main thread: the debris, the events and the blood's own step, which reads the ground texture. The main thread helps when the worker has not finished. Each man is made by the same calls, so the numbers are the same in the same order; the blood shows one draw (about 16 ms) after the men. The step's main-thread cost went from 3.2 to 3.9 ms to 0.4 to 0.5 ms; per frame, from 0.9 to 1.9 ms to 0.1 to 0.24 ms.
     - Switches: `-noBloodAhead` gives round 26's one step a draw on the main thread. `-bloodAheadWorkers N` sets the workers; the default is 1, since it has a whole draw to finish in.
     - Recorded fights, captures and seeks run as before (RunTo).
     - New test `MenMadeAheadAreTheSame`: bit for bit against RunTo at every frame, at the end, and after a seek back while a frame is ahead.
  2. **Stain projectors' shown state kept in a bool array** instead of read from each transform every frame. DrawStains went from 0.64 to 0.02 ms (deep profile).
- Live custom500, 60 s, before against after on one Mac, alternating runs. The Mac switches between a quiet state (p50 about 8 ms) and a busy one (p50 15 to 19 ms) that does not follow the build, so runs are grouped by state. "Over 16.7" is the share of frames over 16.7 ms.

| state | build | p50 | p95 | p99 | over 16.7 | GC/min | sim real time |
|---|---|---|---|---|---|---|---|
| quiet | before (fb1, fb4, qb7, qb9) | 7.9-8.4 | 14.8-16.4 | 19.3-21.8 | 2.4-4.6% | 109-145 | 0.46-0.52x |
| quiet | after, 2 ahead workers (fa1, fa4) | 7.7-7.8 | 12.3-13.2 | 16.6-19.5 | 1.0-2.2% | 102-120 | 0.37, 0.45x |
| busy | before (gb5, gb6, qb8) | 17.5-19.6 | 37.4-40.1 | 43.2-46.7 | 55-65% | 106-107 | 0.40-0.41x |
| busy | after, 1 ahead worker (g1w5, g1w6, qa7, qa8, qa9) | 15.2-16.4 | 30.4-37.8 | 37.3-49.2 | 32-47% | 94-113 | 0.35-0.42x |

- **Open question, the sim's real time.** Busy runs average the same in both builds (before 0.38x over 7 runs, after 0.38x over 10). The two quiet "after" runs, both with two ahead workers, were slower than the quiet "before" runs (0.37 and 0.45x against 0.46 to 0.52x). The Mac gave no quiet run with one worker. The hub should check it on Windows with `-noBloodAhead` against the default, and `-bloodAheadWorkers 1|2`.
- Images: the recorded fights' blood path is unchanged (RunTo), and the stain cache is exact. The JS-exact blood goldens pass. FxCapture before against after differs only within its own run-to-run noise (the same build twice differs up to 6 levels of mean colour on fx15). The blood-pool stills (fx18) are the same to 2 pixels. There are no LOD changes.
- Logs are in aw-logs/fx/r30/.

## Round 31: UI Toolkit's flat 2 ms (UpdatePanels) in the live battle

- Merged pilot-next 99f770a1 (w4h); it was a fast-forward.
- What is live during a custom500 battle (`-uiCensus` on the slow probe): two documents.
  - Showcase: LiveHud, 67 elements, 38 shown.
  - The game flow's: BattleHud, 30 elements, 9 shown.
  - Both are copies of LiveHud/LiveHudPanel. No menu or setup document is in the scene; the menu scene is unloaded.
- Where the 2.03-2.11 ms went (deep profile under UIElementsUpdatePanels): 1.79 ms in RuntimePanel.Update > PanelSettings.ApplyPanelSettings > CacheDisplayRectAndScale > ResolveScale > Screen.dpi > EditorScreen.get_dpi. The HUD's panel asset is ConstantPhysicalSize, so every panel asks the screen's dpi every frame, and in the editor that goes through the game view.
  - Layout, styles, bindings and scheduled actions together were about 0.05 ms. The HUD's per-frame style and text sets were not the cost.
  - In a built player Screen.dpi is cheap. This cost is the editor's, and the editor is where the proofs and benches run.
- Fix: the HUD's panel copies are made by `HudPanelScale.Load` (Showcase/HudPanelScale.cs), used by LiveHud, LiveTouch and the Battle Mode HUD (Player/Hud/BattleHud.cs, one line).
  - Each copy becomes ConstantPixelSize at the scale ConstantPhysicalSize gives: the dpi over the reference dpi, times the asset's scale, or the fallback dpi when none is reported.
  - The dpi is read again once a second and when the screen's size changes.
  - Test `HudPanelScaleTests`: the copy's scale equals UI Toolkit's own ResolveScale of the asset at the editor's dpi, and the rule holds at 72 to 460 dpi.
- UpdatePanels: 2.11 ms a frame before, 0.04 ms after (1,500 frames each, live custom500). RepaintPanels is unchanged at 0.17-0.24 ms.
- custom500 60 s (busy Mac): p95 32.3 and 34.6 ms before, 31.8 after; frames over 16.7 ms 27% and 46% before, 23% after. One quiet "after" run gave p95 9.4 ms with 0.5% over, but there was no quiet "before" to pair it with.
- Stills, `-hudShots DIR` (Showcase/Editor/HudShots.cs, BigBattleProof).
  - Each document is drawn into its own texture and laid over the camera's frame, and each layer is also saved apart.
  - The HUD's buttons are pressed as a player presses them: the battle, Pause, Resume, then the HUD's Menu back to the menu scene.
  - Before and after: the same layout in every still. The cards, clock, PAUSED, the strength bar, the speed, Resume, Restart and Menu buttons, and the menu's cards and bar are all in the same places and sizes. Only the live content differs (the counts, the hit labels, the menu's moving backdrop).
  - The stills are in aw-logs/fx/r31/shots-before and shots-after.
- Unity is 6000.6.12f1 (the create-ui skill is written for 6000.7). Nothing here depends on 6000.7.

## Round 32: the rare long blood frame and the steel's in-play bake

- Merged pilot-next fec52a8b, then mac/crowdlooks 3113aa709 for the probe's longest frames. Both were fast-forwards.
- The blood spike, from the crowd logs (lp500_4 and lp500_5): in those two runs the blood's steps took 7.7 and 9.8 ms on average, against 0.4-0.5 in the other three, with worsts of 324 and 113 ms.
  - Cause: the ahead worker's join. The worker runs below normal priority. On a busy Mac the system put it aside while it held a batch of 32 men, and the main thread waited for it to come back.
  - It was not a pool, stain or texture growth, a wound burst or the ground read. Those stay under 2 ms.
- Fix (BloodPlayer): each man is taken alone and made into the maker's own arrays. Whoever finishes him first puts him in; each man's state is free, being made, being put in or in, stamped with the frame's generation.
  - When the main thread needs the frame, it makes every man not yet in itself, including one a stalled worker holds. It never waits on a worker, except for the copy of a man being put in.
  - A late worker's man is dropped.
  - The numbers are the same. MenMadeAheadAreTheSame still passes bit for bit.
  - New test AStalledWorkerIsNotWaitedOn: a worker sleeps 400 ms after taking each man. The live frames still match the whole run, and the 40 frames took 36 ms in all.
- The steel (EnvSteel, EnvRig.Update): the open air's bake when the cloud's share changes mid-fight is now shot one face a frame (`Step`, before drawing). The steel's map takes the cube after the sixth face, five frames later.
  - The bake at load, the hall's bakes and the hall's mirror shots are whole, as before.
  - The sky's ball and its camera are now kept between bakes instead of made each time.
  - `-steelWhole` restores the old bake for before-and-after runs.
  - A temporary check shot the sliced cube and then the whole cube in a live run and read both back: 73,728 numbers, worst difference 0.
- AppliedCost now also reports the steel's cube shots, faces and worst ms a frame.
- custom500 60 s on one build, four runs each. "Before" means the old BloodPlayer plus `-steelWhole`. "Busy" means 8 CPU burners alongside.
  - Blood worst a frame (ms): quiet 11.8 and 15.9 before, 3.9 and 10.1 after; busy 64.5 and 134.7 before, 9.1 and 14.2 after.
  - Blood ms a step, busy: 3.91 and 9.99 before, 1.62 and 1.71 after. Quiet: 0.46-0.50 before, 0.43-0.55 after.
  - Steel worst a frame (ms): 4.2, 4.5, 6.6 and 5.2 before (six faces in one frame); 1.7 and 4.1 after (one face a frame). The 38 and 95 ms from the crowd runs did not recur here; the whole bake was 4-7 ms.
  - Probe's longest game frame (ms): before 71, 59, 102 and 181; after 74 and 101 quiet, 167 (the second frame of the run) busy. The 101 was BattleViewer.Heads (73 ms). One busy after-run's 1,251 ms frame was the EditorLoop.
  - The proof's "max" (2.1-4.1 s) is the first frame's load in every run, before and after.
- Logs: aw-logs/fx/r32.

## Round 33: the GC pauses (heap and allocations)

- Merged mac/crowdlooks 55e6b267c. It was a fast-forward.
- New tools:
  - `-census` on BigBattleProof: HeapCensus at the live battle's end (`-censusDepth`, `-censusTop`).
  - `-allocProbe` on SlowFrameProbe: GC.Alloc by thread and marker path, in MB a minute. `-allocStacks` adds each allocation's call stack.
  - FrameCost's longest-frames section now ends with "frames a collection ran in": the count a minute, their mean and worst ms against the other frames' mean, and so the pause.
- The heap at the end of a live custom500 in the editor: 547 MB reached from the viewer.
  - Crowd photo heads keep their whole HeadGeometry, which nothing reads after the mesh is made: 142 MB.
  - Painted crowd templates keep their whole lattice head for the helmet fit: the skull lattice 122 MB, and the triangles, tangents and colours about 50 MB more.
  - viewer._source._chunks, the live source (hub), is 8-64 MB. CSharpSim's statics are 27 MB.
- Fix, in HeadRenderer:
  - A crowd photo head drops its geometry once its mesh is made.
  - A painted head keeps only what the helmet fit reads (`FitOnly`: positions, normals, uvs, the skull's vertex count and the radius).
  - After: 144-195 MB from the viewer in the editor census.
- Allocations, live custom500 in the editor, MB a minute:
  - the sim's thread about 3,000-3,200 (no markers). The call stacks put the most in AiFns.LineBlocked/ShotFouled/FindClearMark, CrowdGridFns.CrowdFirst, HrplWriter, Roots and Pose.DesiredPose closures. This is the hub's.
  - the thread pool 345-590: crowd photo heads built by HeadLattice.Build, HeadGeometries.Build and ArraysOf in CrowdFaceOf's task (the crowd lane's).
  - the main thread 170-190, of which LiveWatch.Update (hub) is 110-126, HacsAudio 17, Heads 28 and Figures 6.
  - the two viewer workers about 32 each.
  - With call stacks on, the totals read far lower. Their shares are only good as a ranking.
- Fixed: HeadRenderer.CrowdFaceOf's task captured the method's own `face`, so its closure was allocated on every call, for every crowd man, every frame. It is now made once a template.
- Mac player, custom500 60 s, 3 runs each alternated, same build apart from the head changes (aw-builds/fx-r33-before and -after):

| | mono heap peak MB | GCs a minute | pause, mean ms | GC frame worst ms | p99 ms | max ms (after the start's ~237) |
|---|---|---|---|---|---|---|
| before | 888 / 953 / 971 | 91 / 87 / 104 | 8.6 / 7.4 / 10.1 | 84.8 / 49.2 / 53.7 | 28.3 / 30.2 / 30.8 | 84.8 / 49.2 / 53.7 |
| after | 484 / 519 / 568 | 133 / 128 / 132 | 8.0 / 7.8 / 9.0 | 51.1 / 62.6 / 67.8 | 27.9 / 28.9 / 28.9 | 51.1 / 62.6 / 67.8 |

- Reading:
  - The heap fell by about 400 MB (45%), and each collection's pause stayed about 8 ms.
  - Collections came about 45% more often. Boehm collects after an allocation of a share of its heap, so a smaller heap under the same allocation rate collects sooner. GC time a minute went from about 0.83 s to about 1.08 s.
  - The long frames did not change.
  - The pauses come from the allocation rate, and 85-90% of it is the sim's thread. Cutting the sim's allocations is the lever; the viewer's heap is not.
  - The trimmed heap is kept for the phone's memory. It can be undone for the Mac if the hub prefers fewer collections until the sim allocates less.
- Logs: aw-logs/fx/r33 (census1-2, stacks1, alloc3, player/before1-3, after1-3).

## Round 34: the long frames with no script in them ("the rest")

- Merged pilot-next 936b1d32 (w4r). It was a fast-forward.
- New tools:
  - `-renderProbe` (Viewer/RenderProbe.cs, from FrameCost; written by PlayerProof). It reads ProfilerRecorder on every engine marker whose name says render, shader, pipeline, upload, load, present or wait, on every thread. For the 5 longest frames it lists their markers, and for every marker its worst frame against its mean.
  - It also gives the GPU's 8 longest frames and its mean (FrameTimingManager).
  - It needs a development player: PlayerBuild `-hacsDevelopment` builds one with frame timing stats on.
- What the rest is (development Mac player, custom500 and custom250, two runs each):
  - **Compiles:** none in the battle. Shader.CreateGPUProgram (212 ms once) and the texture uploads (Gfx.UploadTexture, 15 ms) come in the load's frames, before the battle's are counted.
  - **The steel's sliced bake:** one face shot by Camera.RenderToCubemap took 13-29 ms in custom250 and up to 18 ms in custom500 in the player, against about 1 ms in the editor. The main thread waits on the render thread inside it (Gfx.WaitForPresentOnGfxThread 28 ms in that frame).
  - **Present waits:** the other long frames (32-46 ms, every script lap under 4 ms) are the main thread waiting on the GPU. In them Gfx.WaitForPresentOnGfxThread is 15-21 ms and "Wait for nextDrawable" up to 18 ms. The GPU's longest frames were 24-34 ms, against a 13-15 ms frame at p50. These are GPU-bound frames; a GPU capture (Xcode Metal) is what would say which pass.
- Fix (EnvSteel): the sky's ball is drawn into the cube's faces by a command buffer: no camera, no render pipeline, nothing waited on. The faces' views were matched to Camera.RenderToCubemap's by reading both back: worst difference one half-float step (0.00049) over 73,728 numbers.
  - The bake is still sliced, one face a frame in play; the load's is whole.
  - `-steelCamera` shoots it with the camera as before, for before-and-after runs on one build.
- Release Mac player (aw-builds/fx-r34), three runs each, alternated with `-steelCamera`:

| | max ms | p99 ms | the 3 longest frames' rest, ms | steel worst ms a frame | load s |
|---|---|---|---|---|---|
| custom500 before | 234.5 (frame 1) / 42.4 / 33.9 | 28.1 / 28.0 / 28.2 | 59.8-30.2 / 17.8-25.4 / 20.1-26.6 | 9.6 / 18.1 / 0.5 | 27.2 (cold) / 17.6 / 18.3 |
| custom500 after | 33.5 / 34.6 / 37.5 | 28.2 / 28.7 / 27.8 | 20.5-27.3 / 11.0-18.3 / 10.2-26.4 | 0.1 / 0.1 / 0.1 | 18.9 / 19.3 / 19.1 |
| custom250 before | 36.6 / 42.8 / 147.0 | 30.5 / 29.2 / 28.9 | 25.6-28.3 / 29.5-38.2 / 29.7-140.3 | 17.5 / 14.4 / 9.3 | 14.9 / 15.0 / 14.4 |
| custom250 after | 36.5 / 43.4 / 46.3 | 31.1 / 29.9 / 30.0 | 25.4-29.8 / 33.8-36.4 / 35.1-40.8 | 0.1 / 0.1 / 0.1 | 14.5 / 14.3 / 14.8 |

- Reading:
  - The steel's frame is gone (9-18 ms to 0.1 ms) and the load is the same.
  - The 147 ms frame in a custom250 before-run (frame 4024, 140 ms of rest) was not seen again in six after-runs, but it was not attributed either.
  - The 30-46 ms frames that remain are the GPU's.
- Logs: aw-logs/fx/r34 (player/dev500, dev250, dev500b, dev250b with `-renderProbe`; player/before-*, after-*).

## Round 35: a warm render at load, the counts, and Direct3D 11 first on Windows

- **Warm render** (`Viewer/Render/WarmRender.cs`, off with `-noWarmRender`):
  - Once the live battle's first frame is in, the battle camera draws 6 frames into an off-screen HDR target, two from each of three poses: far (the whole army in view), mid, and close.
  - Every LOD bucket is drawn: near, far and tiny. The player sees none of it, and the camera's own target is put back after.
  - The aim is that culling, per-draw and constant-buffer heaps reach their peak before the battle starts. This answers the hub's D3D12 ReserveScratchMemory frames.
  - Load cost on the Mac player: custom500 1.65-1.85 s, custom250 0.99-1.04 s.
- **Counts** (RenderProbe, dev player, `-renderProbe`):
  - ProfilerRecorder render counters plus the viewer's own calls and instances per kind.
  - The far warm pose drew 7747 draw calls, 1170 SetPass, 4448 shadow casters and 69.6 M triangles.
  - The battle's frame with the most draw calls had 5709 draw calls (5410 in the no-warm run). So the warm frame is above the battle's peak.
  - The same peak frame per kind, as calls (instances): bodies 172 (471), heads 465 (465), helmets 61 (469), figures 72 (2413), of which hands and feet 58.
  - "Batches" (the SRP Batcher counter) reads 0 on Metal.
  - The counters lag a frame: pose 0's first frame reads 0.
- **Before/after on the Mac release player**, 3 runs each:

  | run | max (ms) | p99 (ms) |
  |---|---|---|
  | custom500 before | 41.7, 33.6, 38.3 | 29.2, 26.5, 28.4 |
  | custom500 after | 47.1, 34.6, 35.9 | 27.7, 28.3, 27.1 |
  | custom250 before | 38.2, 38.5, 43.0 | 32.2, 30.2, 32.4 |
  | custom250 after | 39.8, 37.6, 37.0 | 30.0, 29.9, 29.1 |

  The longest frames are still mostly "the rest" (20-38 ms). On Metal the warm render changes nothing clear. The heaps it targets are D3D12's, so the test is the hub's.
- **Windows graphics APIs:**
  - PlayerBuild.Build sets StandaloneWindows64 to Direct3D11, then Direct3D12, for the build only (SetUseDefaultGraphicsAPIs false, then SetGraphicsAPIs).
  - The old setting is put back in the finally block, and no ProjectSettings line is committed.
  - The editor may still keep the list in ProjectSettings' m_BuildTargetGraphicsAPIs. Restore that as churn.
- **D3D12 audit**, with a verdict for each:
  - **GPU Resident Drawer and BatchRendererGroup:** not used. The drawer mode is 0 in both URP assets, and no code uses BRG. Safe.
  - **Compute shaders:** none. There are no `.compute` files. Blood and steel run on the CPU and on plain draws. Safe.
  - **Steel cube command buffer:** SetRenderTarget to a cube face, clear, view-projection, then DrawMesh. All of this is D3D11-level. Safe. Watch the face orientation: Variant 3 was matched on Metal, and D3D's y flip on render textures differs. Compare the steel.
  - **StructuredBuffer in vertex shaders and procedural instancing** (skinned bones, grass, forest, horse, armour; `#pragma target 4.5`): needs feature level 11.0, which D3D11 has. Safe.
  - **Render-texture formats:** ARGBHalf, DefaultHDR, R16G16B16A16_SFloat, and an ARGBHalf cube with a 24-bit depth buffer. All are D3D11 formats. Safe.
  - **Texture formats:** no per-platform ASTC overrides for Standalone; the default is BC/DXT. Safe.
  - **SV_ semantics:** SV_POSITION, SV_Target, SV_InstanceID and SV_IsFrontFace only. No wave intrinsics and no SV_RenderTargetArrayIndex. Safe.
  - **URP settings:** Forward+, SRP Batcher, HDR at the default precision, and the decals added at build time. None of these needs DX12. Render Graph runs on D3D11.
- **For the hub's side-by-side frames on Windows**, D3D11 against D3D12:
  - a duel: the default Showcase duel, a close shot with skin and the steel;
  - custom500 from the camera near the crowd, in the battle's first seconds and again about 30 s in;
  - a steel-heavy place: agincourt, with plate knights in the open air;
  - blood pools: custom250 after about 40 s, at the camera's own place.
- Logs: aw-logs/fx/r35 (player/dev-warm-custom500 and dev-nowarm-custom500 with `-renderProbe`; player/before-*, after-*).

## Round 36: what the remaining long frames' "rest" is

- **Measured on:** a Mac development player at custom500 with `-slowProbe -renderProbe`.
  - RenderProbe now also reads the player loop's systems, UI Toolkit and TextCore markers, `Semaphore`, `WaitForJob`, and new `Hacs.<Class>.Update` markers on every MonoBehaviour Update and LateUpdate. The markers are ProfilerMarker, so they are stripped from release players.
  - A development build now logs each shader variant it uploads (`GraphicsSettings.logWhenShaderIsCompiled`, set for the build only).
  - Other lanes' Unity copies loaded the Mac heavily (load 10-35 on 10 cores). Runs taken then had 100-260 ms frames and p95 up to 40 ms, so they are not used. Every run below started with the 1-minute load under 4 (`quiet.sh`).
- **What the rest is**, over 3+3+3 development runs, 5 longest frames each:
  - **Present/GPU wait (most of them, 30-40 ms):** Gfx.WaitForPresentOnGfxThread 15-21 ms plus "Wait for nextDrawable", with the GPU's frame at 23-33 ms (FrameTimingManager). These come in the battle's first 100 frames and when the most men are in view: the GPU's own load, mostly shadows (4 cascades at 4096, soft) and about 3000 draw calls. That is renderer count, left for its own round.
  - **The main thread's render submit:** RenderLoop 4-9 ms, of which Shadows.Draw is 3-7 ms and BatchRenderer.Flush 3-6 ms. Steady, not spikes.
  - **GC.Collect:** 3-5 ms in a collection frame, about 94 a minute. Those frames average 21-22 ms against 14-15 ms for the others.
  - **Script frames:** Update.ScriptRunBehaviourUpdate 25-28 ms, of which Hacs.LiveWatch.Update is up to 15.6 ms (the live tick waiting on the sim, with GC.Resize on the sim's threads). These are the sim's.
  - **Ours, fixed: first-time shader variants in the fight.** After the warm render, every run still uploaded 6 variants at the first wound:
    - URP/Lit INSTANCING_ON ShadowCaster and DepthNormals (the blood drops);
    - the BloodDecal projector pass.
    With the driver's cache warm they cost 0.2-1.6 ms. Cold, one run had a 262 ms frame (Shader.CreateGPUProgram 240 ms, frame 68) and a 50 ms frame (CreateGPUProgram 30 ms, at the first drops).
- **Fix:** WarmRender.Warming and WarmAt tell the effects a warm frame is on. During those frames ShowcaseBlood moves its four decal keepers to the army's middle and draws one shadow-casting drop there, then parks the keepers again. After the fix: 0 variants uploaded after the warm render, in 3 of 3 runs (6 in each before).
- **Before/after, Mac release player, custom500**, 3 runs each, interleaved, each started at load under 4:

  | run | max (ms) | p99 (ms) | p95 (ms) | p50 (ms) |
  |---|---|---|---|---|
  | before | 47.7, 35.9, 45.4 | 23.7, 24.1, 25.0 | 19.2, 20.4, 19.4 | 14.4, 15.2, 14.3 |
  | after | 39.1, 37.7, 30.6 | 23.9, 23.9, 22.9 | 20.3, 19.7, 19.1 | 15.5, 14.2, 14.5 |

  The longest frames after are present waits in the first 100 frames and GC frames.
- Logs: aw-logs/fx/r36 (player/qdev-*, pdev-*, adev-* development; rbefore-*, rafter-* release; the dev-*, before-* runs were taken under heavy load).
