# The live tuner: a place held open in the one kept editor, its look tuned without leaving Play

Why: a player build per look change costs minutes; the owner asked for one window kept open and the tuning iterated in it. The tuner holds a battle open in Play in
the bridge's editor (`live-bridge.md`) and takes knob changes and stills in about two seconds each. Code: `Viewer/Showcase/LiveHold.cs` (the hold and the poses),
`PlayerProof.Check.cs` WalkHold (the walk that opens the battle and holds it), `Viewer/Showcase/Editor/LiveTune.cs` (the commands), `Tools~/live/tune.sh` (the client),
`Tools~/live/sheet.py` (side-by-side sheets with each image's sky, middle and ground colours).

## Use

```
bash unity/Tools~/live/bridge.sh start                          # the one editor (batch mode: no window), Unity Hub running
bash unity/Tools~/live/bridge.sh send refresh                   # after a C# change (out of Play only)
bash unity/Tools~/live/tune.sh hold ground-meadow               # a custom battle on the meadow (or hold level-tumu: a battle card), paused, camera at the fixed pose
bash unity/Tools~/live/tune.sh shot C:/x/a.png fixed            # a 1920x1080 still at the walk's fixed pose (wide1, wide2: the -hacsWide poses)
bash unity/Tools~/live/tune.sh shot C:/x/b.png wide2 "Places.PlaceWeatherLook.StormBreak.CloudLit=0.6" restage
bash unity/Tools~/live/tune.sh do '{"knobs":"ShowcaseShafts.Gain=0.4","retune":true,"eye":[0,30,-80],"aim":[0,0,0],"fov":50,"shot":"C:/x/c.png"}'
bash unity/Tools~/live/tune.sh hold ground-pyongyang -hour night -weather snow   # held at an hour under a weather (a player's -hacsHour, -hacsWeather)
bash unity/Tools~/live/tune.sh sky dusk mist C:/x/d.png fixed    # the held place stood again at another hour and weather, and a still (- : the battle's own)
bash unity/Tools~/live/tune.sh end                              # let the battle go: the walk and Play end, the bridge's queue runs again
python unity/Tools~/live/sheet.py out.jpg -w 800 live=a.png web=web.png ref=ref.png
bash unity/Tools~/live/build.sh C:/x/build                        # the player build through the kept editor; a try whose editor the watchdog kills is sent again
```

- `knobs` are a player's `-hacsKnob` (ShowcaseKnobs: public static fields, and fields of static objects such as `Places.PlaceWeatherLook.StormBreak.Haze`). `restage`
  stands the place again (ground colours, grass, plants: anything read when the stage stands); `retune` only puts the look on again (grade, sky, haze). `call` runs any
  static parameterless method. `refresh` re-imports a changed shader or texture in Play. A C# change needs `end`, `bridge.sh send refresh`, `hold` again (about 30 s).
- The stills are the cameras rendered into a texture (no UI), at the same poses as the built player's walk stills (`-hacsWalk ground-KEY -hacsWide`), so they sit beside
  them and the page's. A knob tried live goes into the shared finishes (PlaceWeatherLook) or the place's tune, never a per-shot hack.
- The place, the hour and the weather are three settings (`Places/PlaceHours.cs`): the hour moves the sun or puts up the moon, the weather gives cloud, haze, fall and wet,
  the place only its small tune (`PlaceWeatherLook.Tunes`). A night is the shared `BlueHour`, a snow day the shared `SnowDay`; no place has a night of its own.
- Static knobs set live last until Play ends (the next Play reloads the domain). Write the values you keep into the code.
- The answer's report is the director's look report (exposure, sun, fill, fog) and the camera's pose.

## How it works, and what bit

- A batch editor in Play runs no `EditorApplication.update`, so the bridge's queue waits and the tuner is called by the held walk itself every frame (`LiveHold.Tick`).
- `LiveRefresh.Active` reads the editor's own command line for `-hacsLive`: through `EditorArgs.Get()` (the job's args under a bridge job) the domain Play reloads had the
  bridge unhooked, and the editor never answered again after a `play` (fixed here).
- A tune command is taken only while a battle is held (a file taken before Play was lost to Play's reload).
- `Live/tune/release` lets the held battle go when the tuner does not answer; `Live/tune/beat.txt` is its heartbeat (frame, held, the command running).
- The editor's still and the built player's at the same pose matched to within a unit of luma at the meadow's fixed pose (live1).
- Glows are judged in the player (live2). The Edo mansion's lit screens drew yellow in the editor's stills and red-orange in the built player's, with the same material
  in both (`Place shoji x3`: URP Lit, `_EMISSION`, emission (4.2, 0.9, 0.1), RealtimeEmissive), the same URP asset (HDR on, 32-bit buffer, HDR grading, ACES) and the
  same still size (1920 and 1280 alike). What differs: the editor's look line meters the level brighter (key +0.09 at level light 0.535 against the player's -0.25 at
  0.678, 0.34 EV), and the editor's still is the camera rendered into an ARGB32 texture where the player's is the screen. Neither alone explains the hue: an emission
  this saturated is where the two diverge, so a lit window, lamp or fire is checked in a player still before it is called right; land, sky and cloud matched to a unit.

## An IL2CPP player on this machine (12-23)

The kept editor cannot build IL2CPP here: with it open the C++ stage runs out of memory and the watchdog kills it. This way worked, on the third try:

1. Close the kept editor (`bridge.sh stop`), Blender and anything else large. About 9 GB should be free.
2. Build in a fresh process that quits, with no bridge, no import workers and one compiler thread (from `unity/`, Unity Hub running):
   `BEE_BUILD_THREADS=1 Unity.exe -batchmode -nographics -quit -projectPath <unity> -mute -job-worker-count 2 -desiredWorkerCount 0 -standbyWorkerCount 0 -executeMethod Hacs.Viewer.Showcase.Editor.PlayerBuild.BuildWindows -hacsOut <folder> -logFile <log>`
3. If the watchdog kills it (see `memwatch.log`; exit code 1), run the same line again. The C++ objects already compiled are kept (Library/Bee), so each try starts
   further on: try 1 died while importing (an import worker was up: hence `-desiredWorkerCount 0`), try 2 in the C++ compile at 2.9 GB free, try 3 finished in two minutes.
4. `GameAssembly.dll` beside the exe says it is IL2CPP. Then restore the editor's side-effect files before committing.
5. (12-23, later) With about 8.7 GB free at the start it failed eleven times running: every C++ object was already compiled, and the watchdog killed it at the link each time (2.7 to 3.8 GB free against its 4 GB limit; the editor holds 3 GB, `il2cpp.exe` 2.3 GB, then the linker). `-desiredWorkerCount 0` is refused ("Failed to set desired worker count 0") and an import worker of 0.75 GB still starts. It needs about 10 GB free at the start, so close the browser first, or ask the owner.

## An IL2CPP player when memory is short: the link without the editor (12-23, works at 6.6 to 9 GB free)

`bash unity/Tools~/live/build-il2cpp.sh OUT` (Unity Hub running; no editor or player open). What it does, and why each part:

1. The editor builds as above (step 2). It writes the build's plan, `Library/Bee/Player<hash>.dag`, and starts it; the watchdog usually kills the editor somewhere on the way.
2. Unity's own `bee_backend.exe` then runs that plan with no editor open: `bee_backend.exe --threads=3 --dagfile=Library/Bee/Player<hash>.dag <the linked GameAssembly.dll in Library/Bee/artifacts>`
   (from `unity/`). It takes 0.1 GB itself, and the compiler and linker have the machine: 83 seconds for 240 steps, the link among them.
3. The editor again: it finds the link done, runs Burst and copies the player (33 seconds).

- Give bee the linked `GameAssembly.dll` as its target, never `Player`: one step of the whole (Burst, `GenerateNativePluginsForAssemblies`) is asked of the editor, and without one bee waits for it for ever.
- A bee that is killed forgets what it did (its state is saved when it ends): its next run compiles the same files again.
- The first tries may die before there is a plan (importing, shaders); the script tries six times, and each starts further on.

## A folder every player build used to empty (12-23)

`PlayerBuild` makes its own tables in `Assets/Hacs/Player/Resources` and took the whole folder away at its end, whatever else was in it: the battle screen's stylesheet
went with it (the build itself had it; the next one would not have). It now deletes the folder only when it is empty. Keep assets of your own elsewhere all the same: any
folder named `Resources` is loaded alike (the battle screen's is `Player/Hud/Resources`). After a build, `git status` shows a deleted file as ` D`: look before you check out.
