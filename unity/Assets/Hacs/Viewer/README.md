# Hacs.Viewer: the battle viewer (slice G1)

Plays a fight in Unity from an `IFrameSource`. Today the source is `RecordedJsFrames`, a fight the JS game fought and `unity/Tools~/replay.mjs`
recorded; later it is a `SimFrames` over a C# `Hacs.Sim` `World` (the seam is documented on `IFrameSource`).

- `Replays/*.bytes` the pilot fights: `duel`, `staff` (the oracle's staff smash), `2v2`, `mounted` (a sipahi and a kheshig on horses), `sarhu60` (60 men).
  Made by `node unity/Tools~/replay.mjs` (the format, HRPL v1, is documented at the top of that script); `--check` reruns each in a fresh process and
  compares bytes with the files here. `Tests/Golden/*.json` are the recorder's exact numbers for the reader's tests.
- `Frames/` the interface, the buffer the caller owns, the replay reader.
- `Render/` the figures (limbs, balls, slabs: instanced, `Graphics.DrawMeshInstanced`, no GameObject per limb), the ground and its features.
- `Playback/` the playhead (0.25x to 4x, pause, step, scrub) and the camera (the JS rig's start, orbit, zoom, follow).
- `BattleViewer.cs` the component: IMGUI controls and the event ticker. Scene: `Battle.unity`, built by `Hacs / Viewer / Build Scene`
  (`Editor/ViewerSceneBuilder.cs`).
- `Editor/ViewerCapture.cs` PNG captures and a timing bench, in batch mode with a graphics device:
  `Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ViewerCapture.Capture -captureOut DIR`
  `... ViewerCapture.Bench -replay FILE -benchFrames 300` (neither takes `-quit`: they run a step per editor tick and exit by themselves).

Controls: left drag orbits, wheel zooms, Space plays or pauses, `,` and `.` step a frame, `[` and `]` change speed, R restarts, F follows the fight,
Home resets the camera, Tab picks the next fight, T hides the ticker.

`Hacs.Sim` never references this assembly (a test checks the compiled assembly, the asmdefs and the sources).
