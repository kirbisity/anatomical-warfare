# Blender art loop

One Blender process stays alive and takes commands, so a change shows as a preview and an FBX in well under a second. For fixed art only (weapons, helmets, armour, shields, props, scenery). Fighters' bodies stay code-built.

Files: `unity/Tools~/blender/serve.py` (worker), `blender.sh` (client), `assets/gladius.py` (sample).
Blender: `C:/Users/zyn_z/tools/blender-5.3.1-windows-x64/blender.exe` (override with `BLENDER_EXE`).
Queue: `unity/Live/blender/` (git-ignored with `unity/Live/`): `cmd/` in, `res/` out, `server.log`, `pid`.

## Use

```
unity/Tools~/blender/blender.sh start
unity/Tools~/blender/blender.sh send run     '{"file":"C:/.../assets/gladius.py","params":{"blade_len":0.55}}'
unity/Tools~/blender/blender.sh send preview '{"out":"C:/.../gladius.png"}'
unity/Tools~/blender/blender.sh send export  '{"out":"C:/.../unity/Assets/Hacs/<dir>/Gladius.fbx"}'
unity/Tools~/blender/blender.sh stop
```

`send` prints one JSON line (`ok`, `ms`, outputs, or `error` with the traceback) and exits non-zero on error. Use absolute paths (Windows `C:/...` form). Commands run oldest first.

## Ops

- `ping`: returns the Blender version.
- `run`: resets to an empty scene, then execs `file` (a .py) or `code` (a string). `params` is available to the script as `params`; `bpy` is in scope. Optional `save`: also writes a .blend. Returns triangle count and object names.
- `preview`: with `asset` (.blend, .fbx, .glb, .obj) it loads that; without it, it previews the scene the last `run` left. Renders Workbench (grey studio, `"engine":"EEVEE"` optional, `cell` default 512) as a 1024x1024 PNG: top-left front, top-right side, bottom-left top, bottom-right three-quarter, with red metre rulers on X, Y and Z (ticks every 0.1 m, or 1 m for assets over 2.5 m). Returns `png`, `tris`, `size_m` (Blender X, Y, Z).
- `export`: FBX from the current scene (or `asset`) to `out`: metres, Y-up, transforms baked (scale 1, rotation 0 in Unity), no leaf bones. Objects named `__*` are dropped.
- `quit`: stops the worker.

Blender is Z-up; Unity is Y-up. The export handles it, so model in Blender axes (the gladius blade points along +Y there and along +Z in Unity).

## Unity pickup

Export into `unity/Assets/Hacs/...`. Unity imports the FBX by itself when the editor is open and focused, or on Assets > Refresh. Re-exporting to the same path keeps the .meta (and the guid), so prefabs and references survive. Set the import scale to 1 if it shows 100 (the export already uses metres).

## Timings (warm, this laptop)

ping about 0 ms, `run` of the gladius about 45 ms, `preview` about 340 ms, `export` about 30 ms in-server. The `blender.sh` round trip adds a few hundred ms of shell overhead. Cold start about 1 s here once the files are cached (up to ~19 s on first run).

## Limits

Workbench shows material colours, not textures or PBR. The first preview after start compiles shaders and can take a few seconds. Textures in FBX are not embedded.
