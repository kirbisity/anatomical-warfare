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

## ProjectSettings changes (for the hub's review)

| File | Change | Why |
|---|---|---|
| `ProjectSettings/QualitySettings.asset` | New level **Phone** (index 7): no custom pipeline, 4 skin weights, no vsync (iOS paces by `targetFrameRate`), aniso per texture, LOD bias 1, no MSAA (the URP asset's STP), 256 particle raycasts. | The iPhone's quality tier. |
| `ProjectSettings/QualitySettings.asset` | `excludedTargetPlatforms: [iPhone]` on Very Low, Low, Medium, High, Very High, Ultra and Showcase. | Only Phone ships on the iPhone; the PC levels are untouched on every other platform. The showcase looks its level up by name and keeps Phone when Showcase is absent. |
| `ProjectSettings/QualitySettings.asset` | `m_PerPlatformDefaultQuality: iPhone: 2 -> 7`. | Phone is the iPhone's default. |
| `ProjectSettings/ProjectSettings.asset` | none kept. The build sets the bundle id, IL2CPP, device/simulator SDK, iOS 16.0 minimum, landscape only and a hidden status bar while it builds, and puts each back after, as the Windows build does with its window. | Shared file kept as it was. |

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

1. **Steam Audio's iOS libraries** (once per checkout): `node unity/Tools~/setup-steam-audio.mjs` (the hub's script; downloads Valve's
   steamaudio_unity_4.8.1.zip, 139 MB, and checks each file's SHA-256). Without them the Xcode link fails on the 134 `ipl*` symbols
   (the only link error). Not run by this lane: downloads need the lead's yes.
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
| Steam Audio's iOS `.a` files in the Mac checkouts (run `setup-steam-audio.mjs`), and a ruling on whether Steam Audio ships on iOS at all | the lead / owner | They are fetched, not committed; without them the iOS app does not link. Opening the project without them makes Unity delete their `.meta` files (seen here: never staged). |
| Touch controls for live play: not built in this first pass (the build came first). The plan, per the lead (2026-12-13): a `LiveTouch` beside `LiveKeyboard` in Viewer/Showcase reads `PrefKeys.FightControls` ("target", the default: tap a body part of the opponent to aim; "buttons": on-screen buttons) and feeds the same live input. What it needs from the hub: (1) the Settings change (`PrefKeys.FightControls`, `DisplaySettings.Controls`): now on this branch with the w3h merge, so nothing more is needed there; (2) the fight's controls as intents, not key names: a table in Viewer/Live (or the sim) of what each page key does in a fight (move, turn, guard, each attack, the aim at head / body / legs / arms) so a touch can send "attack at the left arm" instead of faking 'w' or ','; or a ruling that faking `LiveKeys` names is fine for the first pass; (3) the aim's part names as the sim knows them (the Viewer draws the opponent's skeleton, so the tap's hit test is the Mac's; which part is aimable and under which name is the sim's). | hub (Menu, Viewer/Live, Sim) | `LiveKeyboard` reads the keyboard only; on a phone a battle can be watched but not played. |
| `Application.targetFrameRate` on mobile (30 or 60) | hub (Player) | iOS paces at 30 by default; the choice needs a device measurement. |
| The Menu's iPhone texture and font settings | hub (Menu) | `IosTextureImport` covers only the Mac's folders; `NotoSerifSC[wght].ttf` is 24 MB (subset or system font), the Menu posters are 3 MB. |
| Music import for iOS (quality, Streaming) | hub (Viewer/Audio) or the lead | 41 MB of mp3 in the app; how the audio plays is the hub's. |
| A reimport on every checkout when this merges | all | `IosTextureImport`'s version makes each Library reimport the 783 pictures once (the metas already carry the result). |

No hub-side C# failed to compile for iOS: IL2CPP built every assembly (Sim, Menu, Player, Viewer, Steam Audio's scripts) with no error.
