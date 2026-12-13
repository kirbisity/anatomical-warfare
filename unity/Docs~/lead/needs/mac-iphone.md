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
- ASTC texture overrides for iPhone on the Mac's art folders (`IosTextureImport`), shader variant stripping for iOS (`IosShaderStrip`).

## ProjectSettings changes (for the hub's review)

| File | Change | Why |
|---|---|---|
| `ProjectSettings/QualitySettings.asset` | New level **Phone** (index 7): no custom pipeline, 4 skin weights, no vsync (iOS paces by `targetFrameRate`), aniso per texture, LOD bias 1, no MSAA (the URP asset's STP), 256 particle raycasts. | The iPhone's quality tier. |
| `ProjectSettings/QualitySettings.asset` | `excludedTargetPlatforms: [iPhone]` on Very Low, Low, Medium, High, Very High, Ultra and Showcase. | Only Phone ships on the iPhone; the PC levels are untouched on every other platform. The showcase looks its level up by name and keeps Phone when Showcase is absent. |
| `ProjectSettings/QualitySettings.asset` | `m_PerPlatformDefaultQuality: iPhone: 2 -> 7`. | Phone is the iPhone's default. |
| `ProjectSettings/ProjectSettings.asset` | none kept. The build sets the bundle id, IL2CPP, device/simulator SDK, iOS 16.0 minimum, landscape only and a hidden status bar while it builds, and puts each back after, as the Windows build does with its window. | Shared file kept as it was. |

## The owner's steps: signing and running on an iPhone

(filled in below)
