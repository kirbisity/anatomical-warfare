# Hacs.Viewer: the battle viewer (slices G1, G2)

Plays a fight in Unity from an `IFrameSource`. Today the source is `RecordedJsFrames`, a fight the JS game fought and `unity/Tools~/replay.mjs`
recorded; later it is a `SimFrames` over a C# `Hacs.Sim` `World` (the seam is documented on `IFrameSource`).

- `Replays/*.bytes` the pilot fights: `duel`, `staff` (the oracle's staff smash), `2v2`, `mounted` (a sipahi and a kheshig on horses), `sarhu60` (60 men).
  Made by `node unity/Tools~/replay.mjs` (the format, HRPL v2 with each man's body; v1 is still read, is documented at the top of that script);
  `--check` reruns each in a fresh process and compares bytes with the files here. `Tests/Golden/*.json` are the recorder's exact numbers for the
  reader's tests, and `Tests/Golden/loftbody.json` the JS loft's own meshes and poses (`unity/Tools~/golden/loftbody.mjs`).
  Memory: a replay is held inflated (about 131 bytes a man a frame, and a keyframe every 32 frames): 600 men for 1,200 frames about 105 MB.
- `Frames/` the interface, the buffer the caller owns, the replay reader.
- `Body/` the JS lofted body (G2): the skin (`LoftBody`, src/loftbody.js), the far body (`FarBody`), the bones (`Rig`, src/rig.js), the three.js
  skinning (`Skinning`), and the JS renderer's rules for crowds, far bodies and how often a man is posed (`CrowdLod`).
- `Render/` the men's skins (`BodyRenderer`: skinned on the GPU, `Shaders/HacsSkinned.shader`, instanced per skin), and G1's pieces (limbs, balls,
  slabs: instanced, `Graphics.DrawMeshInstanced`, no GameObject per limb): a lofted man's head, hands, feet, weapons and horse; a man of a v1 replay
  whole. The ground and its features.
- `Playback/` the playhead (0.25x to 4x, pause, step, scrub) and the camera (the JS rig's start, orbit, zoom, follow).
- `BattleViewer.cs` the component: IMGUI controls and the event ticker. Scene: `Battle.unity`, built by `Hacs / Viewer / Build Scene`
  (`Editor/ViewerSceneBuilder.cs`, with the materials `Materials/HacsInstanced.mat` and `Materials/HacsSkinned.mat`).
- `Editor/ViewerCapture.cs` PNG captures and a timing bench, in batch mode with a graphics device:
  `Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.ViewerCapture.Capture -captureOut DIR`
  `... ViewerCapture.Bench -replay FILE -benchFrames 300` (neither takes `-quit`: they run a step per editor tick and exit by themselves).
- `RENDER-PORT.md` how the JS renderer is ported slice by slice: the golden method, tolerances, axes, how the replay grows, the LOD rule.

Controls: left drag orbits, wheel zooms, Space plays or pauses, `,` and `.` step a frame, `[` and `]` change speed, R restarts, F follows the fight,
Home resets the camera, Tab picks the next fight, T hides the ticker.

`Hacs.Sim` never references this assembly (a test checks the compiled assembly, the asmdefs and the sources).
