Sound (the samples, the ambience loops, the stings)
--------------------------------------------------
The game's recorded sound effects and ambience loops are the web game's own files (src/audio/samples/*.mp3, carried into the player by
GameAssets as "samples/<name>"): cut from the project owner's screen recordings (2026-10-29 to 2026-11-18), each labelled on screen,
as src/audio/samples/README.md lists them file by file (source recording, time, label, trim). No third-party licence is recorded for
them there. The victory and defeat stings (music/victory, music/defeat) are recordings supplied to the project (src/audio/music/
manifest.js). The step's heel thud is made by the game itself (a sine, Assets/Hacs/Viewer/Audio/Play/HacsAudioClips.cs).

The take table (Assets/Hacs/Viewer/Audio/Play/Resources/HacsAudioTakes.json) is measured from those files by the project's own tool
(unity/Tools~/audio/cues.mjs --takes, with ffmpeg run at build time of the table only; ffmpeg is not shipped).

If the project adds Steam Audio (Valve Corporation, https://github.com/ValveSoftware/steam-audio) for the 3D rendering, its licence
(Apache License 2.0) and notices go here with it; the sound plays without it (Unity's own panning).
