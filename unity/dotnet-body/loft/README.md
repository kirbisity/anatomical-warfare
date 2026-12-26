# The C# loft outside Unity

Dresses a man with the game's own loft (`ArmourPipeline`, the fit, the skirts' bones), near and as a crowd man, and writes what it made as JSON. No editor, no player: about 120 MB and a few seconds a man. For looking at shapes (shoulders, waists, skirts over thighs, what comes through what) before anything is opened in Unity.

It does not draw. It writes points, triangles, pieces' names, bones and weights; a renderer of your own turns those into pictures. A man in a modelled kit is not built here (`KitShelf` is Unity's).

## Start it

All from the repository's root; `S` is a scratch folder of your own.

1. The men to dress, from the page's source (node, reads `src/`, changes nothing):

   ```
   node unity/dotnet-body/loft/dump_dressed.mjs S/dressed.json wokou:0 lineInfantry:0
   ```

   `kind:design` as in `outfits.js`; none named: eight common ones. Each is written for three builds (standard, slim, heavy) of the preset `liRusong`.

2. The poses to show them in (optional; without it, standing only): `bodies.<build>.poses.<pose>` of the file `unity/Tools~/blender/assets/armour/common/dump_body.mjs` writes.

3. The viewer's assembly, compiled without the editor (the lanes' `compile.sh <worktree>`; it leaves `Hacs.Viewer/bin/Debug/netstandard2.1/Hacs.Viewer.dll` and the same for `Hacs.Sim` and `Hacs.Prefs` under one folder). Build the harness against that folder:

   ```
   dotnet build unity/dotnet-body/loft -p:ViewerBin=<that folder> -p:UnityManaged=<Unity>/Editor/Data/Managed/UnityEngine
   ```

   Build it again after every new compile of the viewer: the harness runs its own copy of `Hacs.Viewer.dll`, taken at its last build, and an old copy runs the old loft without a word.

4. Run it. `HACS_UNITY_DLLS` names the folders Unity's own libraries are looked for in (the folder `Hacs.Viewer.dll` lies in, `Managed/UnityEngine`, `NetStandard/ref/2.1.0`), `;` between them:

   ```
   dotnet exec unity/dotnet-body/loft/bin/Debug/net10.0/Hacs.Loft.Harness.dll unity/Assets S/dressed.json S/out S/poses.json
   ```

   On the shared machine every `dotnet` goes through the queue (`mech/dn.sh`; this one is classed light there).

## What it writes

`S/out/<kind>-<design>-<build>[-crowd]-{old,mended}.json`: `positions`, `indices`, `regions` (the piece each point belongs to; `skin` the body), `bones`, `weights`, `bind`, and `posed.<pose>` (the points in each pose, skirts hung by their bones). `old` is the body as it was (`BodyForm.On` false); `mended` has `BodyForm.On`, `Cut` and `Crowd` all on. Beside them the bare skins: `bare-<build>-{near,crowd,plain}-{old,mended}.json`.

## What holds it together

Nothing on the loft's path calls Unity but `Resources.Load` for the loft's tables; the harness reads those from `Assets` and puts them in by reflection (`LoftData._shared`), and calls the private `ArmourPipeline.DressOf`. If either is renamed, the harness fails on its first lines (a null reference at start), before any man is dressed.
