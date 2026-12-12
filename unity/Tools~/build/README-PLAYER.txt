HACS - building and running the Windows player
==============================================

Part 1 is for whoever builds the player from the repository (needs the Unity editor, a licence, and Node 22). Part 2, further down, is for whoever plays it.
Written from the tools as they stand on unity-port/pilot-next (unity/Assets/Hacs/Viewer/Showcase/Editor/PlayerBuild.cs, unity/Tools~/build, unity/Docs~/lead/G-COMMON.md).
Not run end to end for this note: the editor was not available when it was written, so the build steps are read from the code, not tried.

Part 1 - Build it
-----------------

Needs: Unity 6000.6.12f1 (unity/ProjectSettings/ProjectVersion.txt) with the Windows Mono build support (IL2CPP is used only if its module is installed, else the player is
Mono); Node 22 (C:\Program Files\nodejs\node.exe); a Windows x64 PC. Run the commands from the repository root. One Unity process at a time on the machine
(a second one has frozen this laptop): close the editor before a batch build.

Step 1. Fetch Steam Audio's native libraries (they are not in git):
    node unity/Tools~/setup-steam-audio.mjs
  It downloads Valve's Steam Audio 4.8.1 Unity release (about 139 MB), checks the asset's SHA-256, and writes the Windows x64, iOS and macOS libraries into
  unity/Assets/Plugins/SteamAudio/Binaries/, each checked against its pinned SHA-256. Nothing from the download is run.
  Check later with:  node unity/Tools~/setup-steam-audio.mjs --check      (no network; exit code 0 when every file is there and right)
  Without these files the project opens but the sound spatializer cannot load. The licence notice is in unity/THIRD-PARTY.md.

Step 2. Fetch the menus' Chinese font (not in git):
    node unity/Tools~/setup-cjk-font.mjs
  This script is on branch unity-port/uip-screens and comes with it; where it is not in your checkout yet, skip this step (the game runs, and Chinese text shows as boxes).
  Same pattern: --check only verifies.

Step 3. Build. Either in the editor, menu Hacs / Build Windows player, or in batch mode (the editor must not be open on the same project):
    "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -quit -projectPath unity ^
        -executeMethod Hacs.Viewer.Showcase.Editor.PlayerBuild.BuildWindows -logFile <absolute path of a log> -hacsOut <absolute output folder>
  - The output folder must be outside the repository (the build refuses one inside it). Without -hacsOut it is C:\Users\zyn_z\workspace\hacs-builds\windows.
  - The scenes built are the menu (Assets/Hacs/Menu/Scenes/Menu.unity) and the showcase; the player is Windows x64, 1600x900 windowed and resizable.
  - -hacsNoSidecar (after the others) builds with no node.exe and no sidecar scripts.
  - The first import of a fresh worktree takes several minutes; run it in the background. In a worktree whose Library was copied from another, run first
    -executeMethod Hacs.Viewer.Showcase.Editor.PlayerBuild.ReimportCopiedLibrary (forced reimport), or the build can lose scripts.
  - Success: the log has "[build] player built: ...Anatomical Warfare.exe" then "[build] done", and the exit code is 0.
    Search the log for "is missing or no valid script": it must have 0 such lines, or the build does not count.
  - The build puts beside Anatomical Warfare.exe: Anatomical Warfare_Data (with StreamingAssets\sidecar: node.exe, its licence, the sidecar's scripts as listed in
    unity/Tools~/build/sidecar-files.txt), THIRD-PARTY.txt (written from unity/THIRD-PARTY.md, which carries the Steam Audio notice) and NODE-LICENSE.txt.

Step 4 (optional). Prove the player. Start it with -hacsProof <absolute folder>: it goes through the menu to a duel's banner and leaves recording.json there. Then:
    node unity/Tools~/build/check-proof.mjs <that folder> duel-colosseum        (or duel-sengoku)
  It prints EQUAL and exits 0 when the world's hash at the pinned step equals the replay's (duel-colosseum step 1140 eef58a47; duel-sengoku step 900 7bb1a04c).

Part 2 - Run it
---------------

HACS - the Windows player
=========================

Double-click Anatomical Warfare.exe. Nothing else is needed: no Unity, no Node install (the game carries its own, in Anatomical Warfare_Data\StreamingAssets\sidecar).

At the menu, choose Battle Mode, then a duel: "Duel in Sekigahara's wood" (a plate knight against a samurai in mist) or "Duel in the Colosseum"
(a murmillo against a retiarius). On its start screen pick Watch, or play a corner (the red or the blue man), then Start.
The Keys button on the screen shows the keys; the bout ends with a banner, then Again runs the next seed and Menu goes home.
Alt+Enter toggles full screen; the window can be resized.

If a bout does not start, the simulation's log is hacs-livesim.log in your temp folder (%TEMP%).

Licences: THIRD-PARTY.txt and NODE-LICENSE.txt, in this folder.
