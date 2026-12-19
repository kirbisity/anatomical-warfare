# Mac lane 6: the iPhone build

Branch `mac/iphone` (from `mac/faces` + `mac/units-looks`). Scope: get Anatomical Warfare building for iPhone, the Unity way, first pass
complete and basic. Nothing in `Sim/**`, `Menu/**`, `Player/**` or the hub's folders was changed.

## What exists for iOS (survey, 2026-12-13)

- **Editor module:** iOS Build Support is installed in 6000.6.12f1 (`PlaybackEngines/iOSSupport`). Xcode 27.2 (iOS SDK 27.2); no
  simulator runtime is installed, so the proof build is a generic device build with no signing.
- **Player settings before this lane:** no iOS bundle id (`applicationIdentifier: {}`), no team, automatic signing off, target iOS
  version empty (Unity's minimum), iPhone + iPad, auto-rotation with portrait allowed, IL2CPP implied (the only iOS backend),
  `STEAMAUDIO_ENABLED` defined for iPhone, thermal-state fps on (30 serious, 15 critical).
- **Quality:** the iPhone's default level was Medium (no pipeline); the showcase switches to its own level "Showcase" by name.
- **The iPhone tier already existed in code** (L0): `PlaceTier.Phone`, `ShowcasePhoneURP` (2048 shadows over 2 cascades, STP at 0.8,
  Forward+, no SSAO, no MSAA) and `PlaceCaps.For(Phone)` (a quarter of the grass, a 24-step half-res march), but it was reached only with
  `-placeTier phone` on the command line, which an iPhone app never has.
- **Build script:** `PlayerBuild.cs` built Windows only (Menu + Showcase scenes; Poly Haven tables, variant keep, always-included
  shaders, decal feature, data files beside the player, the Node sidecar).
- **Scenes in the build:** `Menu/Scenes/Menu.unity`, `Viewer/Showcase/Showcase.unity` (PlayerBuild's list; EditorBuildSettings also
  lists `Viewer/Battle.unity`, which the players do not ship).
- **Platform conditionals:** few and safe: `UNITY_EDITOR` around asset-database code (GameAssets, CSharpSim, LiveSim),
  `UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN` (OsMotion, LiveSim's node.exe name), `STEAMAUDIO_ENABLED`, `ENABLE_INPUT_SYSTEM`.
  Steam Audio ships its iOS static libraries and app controller.

## What this lane did

- `PlayerBuild.BuildIos` (Showcase/Editor/PlayerBuild.Ios.cs): batch-mode iOS build to an Xcode project under
  `~/Documents/unix_workspace/aw-logs/ios/xcode`, with the build report summary written beside it.
- The iPhone tier is the default on a mobile player (`PlaceLookApplier.TierFor`): no command line needed.
- A **Phone** quality level, the iPhone's only one (every other level excludes iPhone); the build's default pipeline is the phone URP.
- Phone URP trims that change no look: no lens flares (none are drawn), gobo cookie atlas 1024.
- ASTC texture overrides for iPhone on the Mac's art folders (`IosTextureImport`; 783 pictures' metas carry the iPhone section): ASTC 6x6
  colour, 5x5 normal maps, 4x4 UI and every picture the PC keeps uncompressed (faces' fine normals, armour tiles), HDR 6x6 skies; at most
  1024 (skies, UI 2048); a picture kept at its own non-power-of-two size and larger than 256 is capped to a power of two (the build
  stored the faces' 768x384 normals as RGBA32 whatever their ASTC setting); smaller ones keep their size.
- Shader variant stripping for iOS (`IosShaderStrip`: SSAO, soft-shadow low/high, DBuffer, light layers, debug). In practice URP's own
  stripping already drops all of these (0 more removed), so its use today is the per-shader count it writes (`shader-variants.tsv`).
- A Metal shader fix: `HacsUrpForward.hlsl`'s armour finish (`HacsFinish`) in float. The first iOS build had 40 shader errors (every
  Armour and Helm forward variant with additional-light shadows: FXC "Incompatible min precision type ... Expected int or uint"); 0 now.
  On the PC `half` was float already, so nothing drawn there changes.
- iOS data LZ4HC-compressed (`BuildOptions.CompressWithLz4HC`).

## Round 2 (2026-12-13): size, memory, phone shading, touch, frame rate, Steam Audio

Aimed first at the demo target, the **Colosseum duel on an iPhone at 60 fps**.

- **Steam Audio is left out of iOS** (the hub's ruling): `SteamAudioUnity.asmdef` excludes iOS, the iOS `.a` files and app controller
  are marked `Exclude iOS`, and `SteamAudioScene` is guarded by `STEAMAUDIO_ENABLED && !UNITY_IOS`. A guard on the define alone is not
  enough: Steam Audio's editor script adds `STEAMAUDIO_ENABLED` back for every platform each time the project loads. The build clears
  the AudioManager's spatializer plugin while it builds, so iOS uses Unity's built-in spatializer, and puts it back afterwards. The
  PC keeps Steam Audio. The dynamic-symbol workaround is gone, and the **strict Xcode link passes** (build 5).
- **60 fps on mobile:** `MobileFrameRate` sets `Application.targetFrameRate = 60` before the first scene on any mobile player. There
  is no flag. iOS's thermal-state cap still applies (30 when the phone is hot, 15 when it is critical).
- **The phone's armour noise:** on the Phone tier the armour and helmets' finish takes its 3D value noise from a single fetch of a
  256x256 RG noise texture (`HacsPhoneShading`, `HacsUrpForward.hlsl` `HacsFinishNoiseTex`), in place of 8 hashes per call at 5
  calls per steel pixel. The switch is the global uniform `_HacsPhone`, set by `ShowcaseDirector` at the Phone tier. It adds no
  shader variants and leaves the generated `Armour.shader` and `Helm.shader` alone, which `Tools~/showcase-shaders.mjs` owns. The
  PC draws exactly as before.
- **The phone URP has no additional-light shadows.** Our shaders light by the sun and the sky alone, so those shadow maps would
  have been drawn only for URP's Lit props.
- **Memory:**
  - `PolyHavenTable.Hook` no longer calls `Resources.LoadAll`. That call loaded every folder's table, and through them every
    Poly Haven texture and mesh file in the game, at boot. Now a place loads only what it asks for.
  - The trees' and helmets' `.bytes` TextAssets are now let go once decoded (`ResourceBytes.Take` and `Release`, players only).
    Before, each was held as the asset, as its managed copy and as the meshes.
  - Faces: a battle already loaded only its own faces. Now the previous battle's face maps are unloaded when the next battle's
    heads are built. Maps the two battles share are taken back rather than loaded again.
- **Size:**
  - Face albedo is 512 on the phone (a face is a few hundred pixels tall on a phone screen at the closest shot).
  - The Menu's textures are ASTC, at most 2048, with the portrait card sheet at 4096 (the hub's answer; 59 Menu metas plus the
    card sheet).
  - The Poly Haven `.bytes` are already LZ4HC-compressed in the build (their on-disk share is in the Data folder's 328 MB).
    Turning them into mesh assets on import is the refinement that would cut their memory further.
- **Touch, first pass:**
  - `LiveTouch` sits beside `LiveKeyboard`. It feeds the same `LiveKeys` with the page's key names, through one table
    (`TouchControls`).
  - The scheme comes from `PrefKeys.FightControls`, read through `DisplaySettings.Controls`.
  - **target** (the default): a tap on the opponent is hit-tested against his drawn skeleton, projected through the view camera.
    - Head: aim at the head, then jab.
    - Body (trunk and arms): aim at the body (`b`), then jab.
    - Legs: low kick (`o`), whose zone is the legs.
  - **buttons**: one button per strike: Jab, Cross, Hook, Upper, Kick, Low kick, Teep, Knee, Elbow, Aim body.
  - Both schemes have a w-a-s-d stick (eight ways) and Guard, Run (held), Lock and Jump.
  - The controls show only while a man is played, and only on a touch screen (a phone, or `-hacsTouch`).
  - Tests: `IosRound2Tests`.
  - Screenshots: `Docs~/lead/proof/mac-iphone/touch-target.jpg` and `touch-buttons.jpg`, from `LivePlay` "keys" with `"touch"`.
    - The capture draws the controls into the HUD's texture without clearing it, so translucent parts pile up frame on frame: the
      stick looks solid and the name tag smears. A screen clears every frame, so a phone does not show this.
    - The same run checks the hit test on the drawn opponent: his head is Head, his chest is Body and his knee is Legs.
  - The sizes are in the HUD panel's units (about 740x415 on a 16:9 screen), and the controls sit above the HUD's speed bar.

### Build 5 (after round 2 and the w3i merge)

| | Build 4 | Build 5 |
|---|---|---|
| Unity | 9.8 min | 2.2 min, 0 error CS, 0 shader errors |
| User assets (uncompressed) | 483 MB | 435 MB |
| Textures | 246 MB | 198 MB |
| TextAssets | 161 MB | 161 MB (size unchanged; memory now freed after decoding) |
| Data folder (LZ4HC) | 342 MB | 328 MB |
| UnityFramework (IL2CPP, arm64) | 115 MB | 116 MB |
| Xcode | dynamic lookup for Steam Audio | **strict link, BUILD SUCCEEDED**, no `ipl*` symbols |
| App | 459 MB | **444 MB** |

EditMode gate (Viewer + iOS tests, Mac target): **568/568, 0 error CS** (`testH.xml`); after the w3j, flagship and pilot-next merges, the full Viewer set: **813 run, 795 passed, 0 failed, 18 skipped, 0 error CS** (`testI.xml`). Run it on the Mac target. On the iPhone
target, two Viewer tests that read imported texture sizes see the phone's caps (the leaf atlas at 1024, an armour tile at 1024).

### The Colosseum duel on Phone: frame-cost estimate (not measured; iPhone 15, A16)

These figures are worked out from the scene as built, not measured: 617-653k triangles (stone and crowd), 3428 instanced
spectators, two men. The Phone tier renders at 2045x943 (render scale 0.8), upscaled by STP. Budget at 60 fps: 16.7 ms.

| Pass | Estimate | Note |
|---|---|---|
| Main shadow map (2048, 2 cascades) | 1.5-2.5 ms | travertine and podium cast two-sided; the crowd and the awning cast none |
| Geometry (opaque, ~650k triangles + shadow re-draw) | 2-3 ms | the crowd near/far LOD already instanced |
| Opaque shading at 1.9 M pixels | 2-3 ms | Poly Haven ASTC sets; the two men's armour ~10-15 % of the screen in a duel, now one fetch where it was 40 hashes |
| Dust, sand wear, gobo cookie | 0.5-1.5 ms | the dust's alpha overdraw near the camera is the unknown |
| STP upscale | 1.5-2.5 ms | |
| Post (bloom, tonemap, subtle motion blur, DOF) | 1.5-3 ms | |
| **GPU total** | **~9-15 ms** | inside 16.7 ms on paper; with little margin once the phone heats |
| CPU: sim step, cloth, viewer, crowd draw | unknown | IL2CPP; the first device run must measure it (Xcode's FPS gauge, Instruments Time Profiler) |

**Measured proxy: the Colosseum duel on the Mac at the Phone tier.** This is not a phone measurement. It is the replay
`duel-colosseum` drawn through the phone URP at 2045x943 on an M1 Pro, via `LivePlay` replay with `-placeTier phone` and
`"tune"`. The time per frame is render plus a one-pixel readback, which waits for the GPU. The flagship crowd (lane 4) was merged
in first.

| `ColosseumLook.BodyNearPhone` | Colosseum triangles | Frame p50 / p90 |
|---|---|---|
| 20 m (lane 4's value) | 1.01 M | 13.4 / 16.0 ms |
| **17 m (set on this branch)** | **0.79 M** | **12.6 / 15.8 ms** |
| 0 (plain figures only) | 0.65 M | 12.3 / 15.4 ms |

- The seated bodies cost about 1.1 ms of the frame at 20 m and 0.3 ms at 17 m.
- The A16's GPU has roughly a third to a half of the M1 Pro's throughput. Taken at face value, the same frame would be about 25-40
  ms on an iPhone 15. The Mac's figure, however, also includes editor-side CPU rendering, which a phone's IL2CPP player does not
  pay in the same way.
- So 60 fps on the phone is not settled by `BodyNearPhone`: the bodies are under a tenth of the frame. 17 m keeps the podium rows
  as real bodies.
- The first device run decides the rest. If the device misses 60, cut in this order, cheapest first:

1. DOF and motion blur off at the Phone tier.
2. Shadows: one cascade in a duel, and one-sided casting for the travertine.
3. Render scale 0.7.
4. Thin the crowd's far ring.

The armour noise and the additional-light shadows are already cut.

## Round 3 (2026-12-13)

- **Texture-size tests now pass on both targets.** `LoftPaintTests` (cloth atlas, plate tile) and `PlantsTests` (leaf atlas) compare
  against the source size capped by the active target's import (`Viewer/Tests/TextureCap.cs`). On the iPhone the leaf atlas is 1024
  and ASTC, so the byte-for-byte check against the page is made on the PC only.
- **iOS audio** (`Showcase/Editor/IosAudioImport.cs`): iOS overrides only, so the PC's settings (GameAssetsPostprocessor's, from the
  manifest) are unchanged. The 321 metas under GameAssets gain an `iPhone` section.

  | Clips | iOS setting |
  |---|---|
  | Music | Vorbis quality 0.45, Streaming, no preload |
  | Effects under 32 KB of source (about a second) | Decompress On Load, Vorbis 0.6 |
  | Longer effects | Compressed In Memory, Vorbis 0.6 |

  Result: AudioClips in the build went from 42.6 MB to **34.4 MB** (music 40.6 to 32.4), and the Data folder from 327.8 to **320.4 MB**
  (build 6). If the hub's GameAssets manifest check compares metas, it will need to accept the iOS section.
- **Poly Haven `.bytes` as mesh assets: not done, because it is not cheap.**
  - The set holds 3.15 M vertices and 9.4 M indices in 113 MB of files. LZ4HC already compresses them in the app.
  - Decoded, they come to about 189 MB per copy if every model is loaded. Each place loads only its own: the wood loads some, the
    Colosseum duel loads none.
  - On an iPhone a readable mesh is held twice in unified memory: once as its CPU copy and once for the GPU.
  - The real gain would come from making the meshes non-readable (`UploadMeshData(true)`), which saves half their memory. But two
    things read them on the CPU: `ShowcaseForest`'s thinned tufts read `mesh.vertices`, and Steam Audio does on the PC.
  - A conversion at import also needs a new importer or a build-time bake, plus new table paths.
  - Recommended next step: on the phone, mark the tree meshes non-readable. The tufts that get thinned stay readable. Also store
    normals and tangents as half floats, which cuts a vertex from 48 to 36 bytes. Together these save about 55-60 % of the forest
    mesh memory, and nothing for the Colosseum.
- **The owner's checklist for the first device run:** `~/Documents/unix_workspace/aw-logs/ios/FIRST-RUN.md`. It covers the build
  command, signing in Xcode, Developer Mode, and what to measure in Instruments for the Colosseum duel and how to send it back.

## Touch pass 2 (2026-12-13, on the hub's U-ACTIONS)

- `TouchControls` and `LiveTouch` now speak `Hacs.Game.Host.FightAction` and send it with `LiveKeys.PressAction` /
  `ReleaseAction`; whether a control is held comes from `FightKeys.IsHeld`. No key names are left in the touch layer.
- **Target:** the parts are `FightParts.All`, and the hint shows their HudWords `part.*` words (English or Chinese, from the
  stored language). Until the pad takes an aimed part, a tap throws the strike that lands there:
  - head: Jab
  - body: Teep
  - legs: Low kick
- **Buttons:** Jab, Cross, Upper, Kick, Low kick, Teep, Knee and Elbow, plus Guard, Run, Lock, Jump and the stick.
  - Dropped: Hook and Aim body (shadowed in a duel: `FightKeys.IsShadowed`), and Clinch and Collar tie (no key yet).
  - A test checks that no offered action is shadowed and that each has a key.
- Proof stills are re-shot in `Docs~/lead/proof/mac-iphone/`. The gate on the Mac target (Viewer, PlaceLookApplier, FightAction)
  ran 854: 836 passed, 0 failed, 18 skipped, with 0 error CS.
- Still needed from the hub: strike names in HudWords (the button labels are English only), and a pad input for an aimed part.

## Round 4 (2026-12-13): phone memory, Phone Low, hint

- **Target hint:** the parts are now separated by a middle dot, because UI Toolkit collapsed the runs of spaces between them.
- **Poly Haven meshes on the phone** (`ShowcaseForest.MeshOf`, Phone tier only):
  - Normals and tangents are stored as half floats (`PhoneLayout`). A vertex is now 36 bytes instead of 48; positions and UVs
    stay full floats.
  - Meshes are uploaded non-readable, so iOS's shared memory no longer holds a CPU copy beside the GPU one.
  - The grass tufts stay readable (`KeepsCpuCopy`: paths with `/grass_`), because `Thin` reads them. `Thin` has been checked
    on a half-float mesh.
  - Gain, computed from the files: 3.11 M tree, sapling, fern, rock and root vertices and 9.33 M indices. The trees go from
    373 MB to 149 MB; the grass from 4.0 MB to 3.2 MB. That is **377 MB down to 153 MB, -60 %** with every model loaded.
    The wood's battle loads most of it; the Colosseum loads none.
  - The wood was drawn at the Phone tier with the new layout and looks unchanged.
- **Phone Low** (`QualityChoice.GradingOnly`, asked as `phonelow` in the quality pref or `-lookQuality phonelow`):
  - Low with the post cut to the colour grade: no bloom, depth of field, motion blur, vignette, grain, chromatic aberration,
    lens distortion or panini.
  - No STP pass: the upscaling filter is Linear, restored afterwards.
  - URP still needs its intermediate target whenever a colour grade is drawn, so "no intermediate target" is not possible
    with a grade. The plain linear scale-up is URP's final blit, which it draws anyway.

  The Colosseum duel at the Phone tier, 2045x943, M1 Pro (`LivePlay` replay with `"quality"` and `"post"`):

  | | Frame p50 / p90 |
  |---|---|
  | Low | 14.5 / 16.4 ms |
  | Low, post off | 7.9 / 10.7 ms (the post costs 6.6 ms) |
  | **Phone Low** | **9.0 / 11.4 ms** (-5.5 ms, -38 %; the grade costs about 1 ms) |

  The pref value `phonelow` needs a place on the hub's Settings screen (Quality: auto, high, low, phone low).
- Gate on the Mac target (Viewer, PlaceLookApplier, FightAction): 856 run, 838 passed, 0 failed, 18 skipped, 0 error CS. Proof
  stills: `proof/mac-iphone/colosseum-phone-low.jpg`, `wood-phone-half-float-meshes.jpg`, and `touch-target.jpg` re-shot.
- **Touch labels:** still English. The HudWords `action.*` names are not on origin yet (neither `pilot-next` nor a w3m
  candidate). They will switch when w3m lands.

## Round 4, continued: w3m merged

- **Phone Low is now the iPhone's "auto".** Asking for Low keeps its post, and a PC's "auto" stays High. Our value `phonelow` is
  the hub's Settings value (`DisplaySettings.Quality`), and a test checks that the two match.
- **Touch labels come from HudWords** `action.` plus the `FightAction` name, in EN or ZH, for both the buttons and the target
  hint. The capture can force the language (`"lang"` in `LivePlay`).
  - Proofs: `touch-buttons.jpg` (EN), `touch-buttons-zh.jpg`, `touch-target-zh.jpg`.
  - "Roundhouse" only just fits its button in EN.
- The merge of `w3m-candidate` (w3l 6542dbe1, action words, the Phone Low setting) compiled as it stood: nothing in
  `TouchControls` had to change for it.
- Gate on the Mac target: 886 tests run, 868 passed, 0 failed, 18 skipped, 0 error CS.
- The "Touch labels: still English" note under round 4 above is now out of date.

## Round 5 (2026-12-13): label fit, icon and launch, memory, a white-out on the iPhone target

- **Touch labels fit.** `TouchControls.FontSizeFor(label, width)` shrinks a button's text (13 px down to 8 px, half-pixel steps) from its width in ems
  (CJK 1 em, capitals 0.66, others 0.56); `LiveTouch` buttons use it with no wrap. "Roundhouse" and every ZH action word fit; test
  `EveryButtonLabelFitsItsButton`. Proof: `proof/mac-iphone/touch-buttons.jpg`, `touch-buttons-zh.jpg` (re-shot).
- **App icon and launch screen, first pass**, from an in-game render (Colosseum duel, the murmillo against the retiarius, iPhone target, Phone
  tier, frame 60): `Showcase/Ios/AppIcon.png` (1024 x 1024) and `Showcase/Ios/LaunchLandscape.png` (2360 x 1180; the iPhone import caps it, so the build's launch picture is 1024 x 512, soft on a 2556-wide screen: a second pass should keep it at full size). No text, no emoji.
  `PlayerBuild.SetIconAndLaunch` puts them in the iOS Player Settings (every iOS icon kind, the 1024 App Store icon included: 20 icons in the Xcode asset catalogue; iPhone launch screen
  *Image and background (relative)*, landscape image) **during the build only** and puts the old values back after, as with the bundle id, so
  ProjectSettings.asset is not changed in the repo. If the hub wants them stored in ProjectSettings instead, that is a hub edit.
  Proof: `proof/mac-iphone/app-icon.jpg`, `launch-screen.jpg` (taken from the built Xcode project's asset catalogue).
- **A white-out on the iPhone target, found and contained.** On the iOS build target in the editor the Colosseum went white after about
  1.5 s (proof `colosseum-ios-target-white-out-before.jpg`: no sky, sky, post off, quality Low). Cause, measured: the fight's reflection
  probe's fourth take came back with every texel at the format's top (98304, B10G11R11), so the ambient from its nine harmonics went to 7.5 and
  the steel's mirror went white. Not the sky's format (RGB9E5 instead of ASTC HDR did not change it) and not a NaN.
  `ShowcaseDirector` now leaves out a take whose texels' mean passes `ProbeBlownMean` (64; a clear sky's mean is about 1): it keeps the last
  sound ambient, the mirror falls back to the sky and the probe's own intensity goes to 0 until a sound take. NaN or infinite texels are
  also left out. Proof `colosseum-ios-target-probe-guard.jpg`. **Still open:** some cloth (the murmillo's skirt and arm wrap, the
  retiarius' loincloth) still draws white from about the same frame, so a shader on the iOS variants overflows (half precision is the
  likely cause), and that same overflow is probably what blows out the probe. To look at on a device and in the next round: which shader draws the cloth,
  and where its numbers pass half's range. The Mac target at the Phone tier does not show it.
- **Memory, Colosseum duel, Phone tier, iPhone target, in the editor** (`LivePlay` ask `"memory": true`, `Profiler.GetRuntimeMemorySizeLong`
  over the loaded assets): textures 132.6 MB (254), render targets 17.4 MB (2), meshes 53.8 MB (371), audio 0.0 MB (streamed, none resident
  at the sample), text assets 57.9 MB (2669, editor's own included): **262 MB of assets**. The editor process (820 MB allocated, 196 MB
  driver, 674 MB managed heap) is not a player's. Against the 400 to 550 MB estimate: assets about 260 MB plus code (about 60 to 80 MB
  IL2CPP), the managed heap and the swapchain puts a player at about 400 to 480 MB, the low half of the estimate. Still to be measured on a device.
- **Xcode project built** from this branch with the FIRST-RUN command (unchanged; FIRST-RUN.md now says the icon and launch picture go in by
  themselves): `~/Documents/unix_workspace/aw-logs/ios/xcode/Unity-iPhone.xcodeproj`, 1.5 GB on disk (Data 325 MB; Unity's count 1477 MB:
  textures 198 MB, text assets 165 MB, audio 34 MB, font 27 MB), 0 errors, 95 warnings; log `aw-logs/ios/build.log`, report `aw-logs/ios/build-report.md`.
  Not compiled with xcodebuild this round.

## Round 6 (2026-12-14): the white kit's cause, the launch picture whole, Xcode compiled

- **The white kit, root cause.** Not a cloth shader and not a generated `.g` shader: the kit that drew white (skirt, arm wrap, greave, loincloth,
  the scutum's face, the crest) is `GladiatorKit`'s **URP Lit** materials, which read the fight's reflection probe for every pixel. The probe
  blew out because of the **HDRI sky**: the Poly Haven sky's sun reaches **117248** (31 texels past half's 65504). Unity's `Skybox/Panoramic`
  works in half, and on the iPhone half is real, so the disc came out infinite. The probe (B10G11R11) took it and its prefilter spread it over
  the whole cube. URP Lit then read infinity times the guard's intensity of 0 as NaN, which drew white.
  - **How it was found.** A debug output in the forward pass did not change the white pixels, so they came from another shader. With the
    probe switched off the white went away. With the kit off the probe still blew out. With the sky off it stayed sound.
  - **Fix:** `Shaders/SkyPanorama.shader` (`Hacs/Showcase/SkyPanorama`, hand-written, not from `Tools~/showcase-shaders.mjs`). It is
    Skybox/Panoramic with the radiance held at 60000 on the PC (just under half's top; the picture and the bloom's 65472 clamp saturate there
    already, so the PC draws as before) and at **512 at the iPhone tier** (`_HacsPhone`). At 60000 the phone's probe still blew out (its
    prefilter sums in half). `ShowcaseForest`, `ShowcaseColosseum` and `PlaceLookApplier.SkyFor` use it, and the iOS build always includes it.
    Test `TheHdriSkyHoldsItsRadianceUnderHalfPrecisionsTop`.
  - **The probe guard no longer fires:** seven takes, 0 blown (it was 4 of 7). It stays as a safety net. A blown take now switches the probe
    off until the next take, since intensity 0 did not help. In the merge of pilot-next 3d1b395e it runs before the walled town's desaturated ambient.
  - Proof: `colosseum-ios-target-sky-held.jpg` (frames 60, 100, 140, 220 on the iPhone target at the Phone tier).
- **Launch picture whole.** `IosTextureImport` gives the app art (`Showcase/Ios/`) its own rule: its own size up to 4096, no power-of-two
  scaling, no mips, uncompressed (RGBA32 on the iPhone). The build's launch picture is now 2360 x 1180 (it was 1024 x 512), and the icon stays
  1024. Test `TheAppArtIsImportedWholeForTheIphone`. Both are still set at build time only.
- **Xcode compiled and linked:** `xcodebuild -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' CODE_SIGNING_ALLOWED=NO`
  gave BUILD SUCCEEDED (0 errors, 558 warnings, all from IL2CPP's generated C++ and Unity's run-script phase). `AnatomicalWarfare.app` is 453 MB;
  the Xcode project is 1.5 GB (Unity counts 1481 MB). Logs: `aw-logs/ios/build.log` and `aw-logs/ios/xcodebuild.log`.
- `LivePlay` gains two bench asks: `"off"` turns the look's switches off by name, and `"globals"` sets shader globals each frame. Each still
  reports the probe's takes, how many were blown, its texels, and the sky's shader.

## Round 7 (2026-12-14): a sweep for half-precision traps, the device checklist

- **Sweep.** Every place's still (29 places, frames 60 and 200, `PlaceStills.ContactSheet -placeTier phone`) on the iPhone target in the editor,
  plus the Colosseum and sengoku replays through `LivePlay`. Output is in `aw-logs/ios/sweep/`.
  - **White (NaN) pixels: none.** No still has a flat white pixel (each scanned for pure white).
  - **Probe:** one blown take in the whole sweep, sengoku's 8th in the contact sheet. The guard left it out and the still is clean. Sengoku's own
    replay gave no blown take (6 takes), and the Colosseum none (7 takes). Not found again, so it is not fixed; the device's `[probe]` log will show
    whether it happens there. `ShowcaseDirector` now writes each blown take (up to 5 a bout) and the first non-finite texel to the log as
    `[probe] ...`, which Xcode's console shows on the device.
  - **Black:** 0 to 5.6 % pure black a still. Compared with the Mac target at the same Phone tier (proof
    `places-ios-vs-mac-target-phone-tier.jpg`): the black is dark windows, night silhouettes and the grade's crushed shadow speckle, not NaN.
    **But two places light darker on the iPhone target:** edoMansion (the snow under the night sky is near black where the Mac's is blue-lit)
    and town (the square's ground darker). lastgate and sengoku match. It is not a broken pixel. More likely the iPhone's texture formats
    (ASTC against the Mac's BC) or the night sky's light; it is for lane 4 or 5 to look at with the device's picture.
- **FIRST-RUN.md** (`aw-logs/ios/`) now has a "Check the picture and the probe log" step: white or black patches, the `[probe]` lines in
  Xcode's console, Phone Low's frame time against the no-post frame (+0.6 ms), and the `-fxWarmTrace` shader-state recording. The report
  template asks for each.
- **The app art's metas** carry the WebGL platform block that the Windows editor adds (it has WebGL installed), in the same form as the armour
  metas, so a Windows run leaves the tree clean.
- Merged pilot-next 15b2154c (w3n).

## Round 8 (2026-12-14): w3p merged, the sweep again, Xcode rebuilt

- Merged pilot-next e4ad8b92 (w3p: the flagship lane's PlaceTerrain per-pixel normals, the fx decal fix).
- **Sweep, all 29 places, Phone tier, frame 200, iPhone target against the Mac target** (`aw-logs/ios/sweep8-ios`, `sweep8-mac`):
  no white (NaN) pixel in any still. **28 places match**: mean luma within 1 to 3 %, mean pixel difference 0.2 to 2.4 of 255, and pure black the
  same on both. **town now matches** (luma 57.2 against 57.8; it was much darker in round 7).
  **edoMansion still differs, now the other way:** the iPhone target is 32 % brighter (luma 88.0 against 66.5), its snow grey-white where the
  Mac's is blue. It also has the sweep's one blown probe take (take 19, edoMansion, iPhone target only; the guard left it out). With the probes
  off both targets are brighter and closer, but the iPhone is still 9 % over (190.9 against 175.6). So most of the gap comes from the probe at
  night there, and a little from elsewhere (the snow's texture formats, perhaps). Proof: `w3p-edo-town-ios-vs-mac.jpg` (edoMansion on top,
  town below; iPhone left, Mac right). For lane 4 (edoMansion is theirs), with the device's picture.
- **Xcode rebuilt and compiled:** the FIRST-RUN command (1483 MB by Unity's count, 121 s), then `xcodebuild` (generic iOS device, Release,
  no signing): **BUILD SUCCEEDED**, 0 errors; `AnatomicalWarfare.app` is **454 MB**; the project is 1.5 GB.

## ProjectSettings changes (for the hub's review)

| File | Change | Why |
|---|---|---|
| `ProjectSettings/QualitySettings.asset` | New level **Phone** (index 7): no custom pipeline, 4 skin weights, no vsync (iOS paces by `targetFrameRate`), aniso per texture, LOD bias 1, no MSAA (the URP asset's STP), 256 particle raycasts. | The iPhone's quality tier. |
| `ProjectSettings/QualitySettings.asset` | `excludedTargetPlatforms: [iPhone]` on Very Low, Low, Medium, High, Very High, Ultra and Showcase. | Only Phone ships on the iPhone; the PC levels are untouched on every other platform. The showcase looks its level up by name and keeps Phone when Showcase is absent. |
| `ProjectSettings/QualitySettings.asset` | `m_PerPlatformDefaultQuality: iPhone: 2 -> 7`. | Phone is the iPhone's default. |
| `ProjectSettings/AudioManager.asset` | none kept. The iOS build clears `m_SpatializerPlugin` (Steam Audio) while it builds and puts it back afterwards. | iOS uses Unity's built-in spatializer; the PC keeps Steam Audio. |
| `ProjectSettings/ProjectSettings.asset` | none kept. The build sets the bundle id, IL2CPP, device/simulator SDK, iOS 16.0 minimum, portrait first with landscape allowed (the owner's call on the device run, 2026-12-18) and a hidden status bar while it builds, and puts each back after, as the Windows build does with its window. | Shared file kept as it was. |

## Proof (2026-12-13)

Logs in `~/Documents/unix_workspace/aw-logs/ios/` (outside the repo): `build1.log`..`build3.log` (Unity), `build-report-1.md`,
`build-report-2.md`, `build-report-3.md`, `build-report.md` (build 4), `shader-variants.tsv`, `xcode1.log` (the strict link), `xcode3.log`, `xcode4.log` (Xcode), `testD.xml`, `testE.xml` (EditMode; E after the merge: 557/557).
The build's Poly Haven loader (PlayerBuild.MakeTables, LiveLook.LoadAsset) also set three Poly Haven ARM/normal maps linear (`sRGBTexture: 0`); those metas are committed with the rest.

| Build | Unity | Shader errors | User assets (uncompressed) | Textures | App data on disk | Xcode (generic device, no signing) |
|---|---|---|---|---|---|---|
| 1 | succeeded, 0 error CS, 3.0 min | 40 (Armour, Helm on Metal) | 794 MB | 557 MB | 819 MB | C# and IL2CPP compile; link fails only on 134 Steam Audio `ipl*` symbols (its iOS `.a` files are not in this checkout); with those left to dynamic lookup: BUILD SUCCEEDED, app 934 MB |
| 2 | succeeded, 4.7 min | 0 | 794 MB | 557 MB (faces' NPOT normals still RGBA32) | 368 MB (LZ4HC) | BUILD SUCCEEDED, app 483 MB (binary 115 MB) |
| 3 | succeeded, 4.8 min | 0 | 483 MB | 246 MB | 342 MB | BUILD SUCCEEDED (Steam Audio symbols left to dynamic lookup), 0 errors, app 457 MB |
| 4 (after merging the hub's w3h base, f4fa3595) | succeeded, 9.8 min, 0 error CS | 0 | 483 MB | 246 MB | 342 MB | BUILD SUCCEEDED (same dynamic lookup), 0 errors, app 459 MB |

Shader variants in the iPhone build: 4648 in 141 shaders after URP's stripping (UberPost 961, URP Lit 300, Hacs/Face 232, Simple Lit 152,
each Hacs/* body shader 116).

### Biggest assets (build 3, uncompressed sizes before LZ4HC)

| What | Size | Owner | Note |
|---|---|---|---|
| Faces: 232 albedo (1024x512 ASTC 6x6) + 232 fine normals (512x256 ASTC 4x4) + 14 shared | 116 MB | Mac | All 232 ship in Resources; a battle loads only its own. Candidates: Addressables / on-demand resources, or albedo at 512 on the phone. |
| Poly Haven trees and saplings kept as mesh `.bytes` (fir_tree_01 a-c 31 MB, pine_tree_01 a-c 27 MB, saplings 26 MB, ...) | ~110 MB | Mac | Read as TextAssets and decoded at run time: on the phone a LOD'd mesh asset (or fewer variants) would cut both size and memory. |
| Helmets: `hacs-helmlooks.bytes` 16.6, `hacs-helmets.bytes` 15.0, `-sheets` 6.6 + 2.6 | 41 MB | Mac | Kept resident after decoding (no `Resources.UnloadAsset`). |
| Music (GameAssets/music, 18 mp3) | 41 MB | Mac (import via GameAssetsPostprocessor) | iOS: AAC/Vorbis at a lower quality, Streaming load type. |
| `Menu/Fonts/notoserifsc/NotoSerifSC[wght].ttf` | 24 MB | hub | Subset it, or the system CJK font on iOS. |
| Armour tiles (59, ASTC 4x4) | 22 MB | Mac | |
| GameAssets/stormsky (6 x 3 MB jpg skies) | 18 MB | Mac | |
| IL2CPP binary (UnityFramework, arm64 Release) | 115 MB | both | Managed stripping is Low; Medium may save 10-30 MB but needs a `link.xml` for what is reached by reflection (SteamAudioBridge's assembly scan, ShowcaseBlood's DecalRendererFeature settings). |

## First estimate of memory per battle (iPhone tier; not measured on a device)

No simulator runtime and no iPhone here, so these are worked from the build and the phone URP's settings; the owner's first device
run should replace them (Xcode's memory gauge, Instruments VM Tracker). Screen: an iPhone 15 (2556x1179), render scale 0.8.

| Part | Estimate | Basis |
|---|---|---|
| Render targets | 140-170 MB | HDR colour (R11G11B10) + depth + depth copy at 2045x943 (~25 MB), STP's motion vectors and history (~40 MB), the upscaled target and 3 swap-chain buffers at native (~50 MB), bloom chain (~6 MB), main shadow map 2048 (8-16 MB), additional-light shadows 1024 (4 MB), cookie atlas 1024 (4 MB) |
| Textures | 80-130 MB | the place's ground, plants and sky (Poly Haven sets ~2-3 MB each at ASTC), the battle's faces (~0.5 MB a face), armour tiles (22 MB if all load), skies |
| Meshes and their source bytes | 150-300 MB in a forest place, ~80 MB on open ground | helmets 41 MB of TextAsset kept + their meshes; trees' `.bytes` (up to ~110 MB) + decoded meshes + the managed copy `asset.bytes` makes |
| Men | 1-3 MB a near man | the body, armour and helmet meshes per man (the web's figure was ~3 MB unique mesh a man); 60 men: 60-180 MB |
| Code, managed heap, audio, fonts | 200-250 MB | IL2CPP code (115 MB mapped), managed heap ~60-100 MB, music and effects ~20-40 MB, CJK font 24 MB |
| **Total** | **~600-950 MB** (60 men in the wood) | |
| **Round 2 revision** | **~450-750 MB** in the wood; **~400-550 MB** for the Colosseum duel | The trees' and helmets' TextAssets are let go after decoding (-40 to -150 MB). Boot no longer loads every Poly Haven asset. Only one battle's faces are held. Face albedo is 512. No additional-light shadow atlas. |

Budget proposed for the phone tier: **1.2 GB peak** (fits the ~2 GB jetsam limit of 4 GB iPhones 12/13 with margin; 6 GB iPhones allow ~3 GB):
render targets 170, textures 250, meshes and data 300, men 200, code/heap/audio 250.

## Top performance offenders to look at next (refine pass)

1. **Tree and helmet data kept twice or three times** (TextAsset, `asset.bytes` copy, mesh): unload after decoding; on the phone bake to mesh assets.
2. **The armour finish's 3D value noise** (`HacsFinishNoise`, 5 calls a steel pixel, each 8 hashes) on every man's armour and helmet: heavy for a phone GPU; at the phone tier a tiled noise texture or the finish's cheaper path.
3. **Additional-light shadows on in the phone URP** while the Hacs showcase shaders loop no additional lights (`HacsUrpForward` has no `_CLUSTER_LIGHT_LOOP` / `GetAdditionalLight`): the torches' shadow maps are drawn for nobody but URP Lit props; turn them off at the phone tier unless the night look needs them.
4. **UberPost 961 variants** (URP's post): check which post effects the phone tier really uses (film grain, lens distortion, chromatic aberration off) so URP strips more.
5. **Frame pacing:** iOS runs at 30 fps unless `Application.targetFrameRate` is set; the thermal-state cap is on (30 serious, 15 critical). A battle at 60 needs a measured device run first.
6. **Mipmap streaming** is off (the Phone level has a 384 MB budget ready); turning it on needs the textures' Streaming Mipmaps flag (a PC-wide import change, so not in the first pass).

## The owner's steps: signing and running on an iPhone

1. **Steam Audio** is not in the iOS build (the hub's ruling), so nothing needs fetching for iOS. The PC build still needs
   `node unity/Tools~/setup-steam-audio.mjs`.
2. **Make the Xcode project** (one Unity slot, ~5 min with an imported iOS Library; the first switch to iOS reimports everything):
   `~/Documents/unix_workspace/aw-logs/bin/aw-unity <worktree> <log> -quit -buildTarget iOS -executeMethod Hacs.Viewer.Showcase.Editor.PlayerBuild.BuildIos`
   (or the menu **Hacs > Build iOS Xcode project**). It writes `~/Documents/unix_workspace/aw-logs/ios/xcode/Unity-iPhone.xcodeproj`.
   `-hacsBundleId <id>` changes the bundle id (default `com.kirbisity.anatomicalwarfare`); `-hacsOut <dir>` the folder.
3. **Open** `Unity-iPhone.xcodeproj` in Xcode. Xcode > Settings > Accounts: add your Apple ID. A free Personal Team installs on your own
   iPhone for 7 days at a time; the paid Apple Developer Program (99 USD a year) is needed for TestFlight and the App Store.
4. Select the **Unity-iPhone** target > **Signing & Capabilities**: tick *Automatically manage signing*, choose your **Team**. If the
   bundle id is taken, change it here (and pass the same `-hacsBundleId` next time). Leave UnityFramework and GameAssembly unsigned
   (Xcode signs the embedded framework when it copies it).
5. **The iPhone:** connect it by cable, tap *Trust*, and turn on Settings > Privacy & Security > **Developer Mode** (it restarts).
6. In Xcode pick the scheme **Unity-iPhone** (Product > Scheme > Manage Schemes > Autocreate if only GameAssembly is listed) and the
   iPhone as the destination; **Product > Run**. Use the Release configuration for play, ReleaseForProfiling for Instruments.
7. With a free team, the first launch is blocked until Settings > General > VPN & Device Management > your Apple ID > **Trust**.
8. **Measure:** in a battle, Xcode's Debug navigator memory gauge and fps; Instruments (VM Tracker, Allocations, Metal System Trace).
   Send the numbers back so the estimate above can be replaced.

Command line alternative for step 6, once a team is set: `xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -destination
'platform=iOS,name=<your iPhone>' -allowProvisioningUpdates DEVELOPMENT_TEAM=<TEAMID> build`, then `xcrun devicectl device install app
--device <id> <path>/AnatomicalWarfare.app`.

## Needs from the hub (iOS)

| Need | From | Why |
|---|---|---|
| Touch, second pass: named fight actions and the sim's body-part names. The first pass sends page key names through `TouchControls`' table, which the hub approved. Once the hub exposes actions (attack at a part) and part names, only that table changes. | hub (Viewer/Live, Sim) | A tap could then aim at an arm or a leg exactly, not only at head, body or legs through the `b` toggle. |
| `#pragma dynamic_branch_fragment` is not needed: the phone's noise switch is a uniform. If the hub ever wants it as a keyword, it belongs in `Tools~/showcase-shaders.mjs`, not in the generated `.shader` files. | hub (Tools~) | For information only. |
| `gen-armourtex.mjs` writes the armour metas without the trailing space Unity puts after an empty key (`userData: `, `spriteID: `, ...), so every Unity run rewrites the 22 armour metas (whitespace only; never staged here) | hub (Tools~) | Noise in every Mac checkout's `git status` after a Unity run. |
| The CJK font (24 MB) | hub | Left alone here, as asked; the hub will subset it. |
| Music import for iOS (quality, Streaming): done in round 3 (iOS overrides) | hub (Viewer/Audio) or the lead | 41 MB of mp3 in the app; how the audio plays is the hub's. |
| A reimport on every checkout when this merges | all | `IosTextureImport`'s version makes each Library reimport the 783 pictures once (the metas already carry the result). |

No hub-side C# failed to compile for iOS: IL2CPP built every assembly (Sim, Menu, Player, Viewer, Steam Audio's scripts) with no error.

## Orientation (mac/ui-fit, 2026-12-18)

- Phones: fights locked to landscape (hub call, 2026-12-18); the owner can overrule on the device run. Build-only in `PlayerBuild.BuildIos` (the whole app, menus too: Info.plist UISupportedInterfaceOrientations = LandscapeLeft, LandscapeRight); ProjectSettings untouched. The touch attack row is not wrapped.
