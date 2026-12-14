# The baked place (P-BAKE-R, PARITY D57)

The owner, 2026-12-12 (D57 (2)): places are built in the Unity editor (Terrain, ready-made assets, the shared world system) and baked
into the data the sim reads: height field, solids, surfaces, the fought area. The sim reads only the baked data, so it stays headless and
deterministic. No size cap (D56 (3)). This note is the format: a contract between the editor's baker (the MacBook writes it) and the sim's
reader (`Sim/Core/Content/Places/BakedPlace*.cs`, this lane). The reader is the authority: where this note and the reader disagree, the
reader is right and this note is fixed.

## 1. What a baked place is

A place is the ground a fight stands on and everything a body meets there. The sim fights on a **floor** (the engine's `Arena`): a
rectangle of half sizes `halfX` x `halfZ` about the world's origin, with fieldworks `ground` (height fields) and `soft` (mud, water)
under it and a compiled `terrain` of solids. Today those come from three hand-built sources: `PLACE_ARENAS` (props/arenasize.js) and a
level's `arena` (scenarios.js) for the rectangle and its flags, `PLACE_ENV`'s lie (env/lie.js, laid by createWorld's arenaOnItsGround)
or a `.hland` land file (T0) for the height field, and a place's solids (Pyongyang's 931, compiled by terrain.js createTerrain). A baked
place holds all of it as data. Building a floor from the baked file gives the same `Arena` by value as the hand-built path, so the same
world (section 7).

A baked place holds facts about the place (where the ground is, how high, where the walls stand, what is mud) and never a tuning
number of the solver: the engine's tables (physics constants, the terrain grid's cell and margin, the lie's own constants) stay C#.

## 2. Files, keys, versions

- `unity/Assets/StreamingAssets/Content/places/<key>.json`: one place. Read through the content pack (`DataFolder`, CONTENT-PACK.md
  section 3): the editor, dotnet-sim and the player read the same folder.
- `<key>` is the place's name (the game's `place`, a world's `world.place`: `field`, `pyongyangtown`, `coastFort`) with each capital
  written `-` and its small letter (`coast-fort`): file names hold no capitals, as NTFS folds case. `BakedPlace.KeyOf(place)`.
- `places/<key>/<field>-<ci>-<cj>.json`: chunk files of a height field cut into chunks (section 5). Nothing else lives in the folder.
- Every file is a pack data file: `{ "version": 1, "kind": ..., ... }`, read by `Data.Parse`. `kind` is `"place"` for a place file,
  `"place-chunk"` for a chunk file. A file of another `version` is refused. A change that a v1 reader would misread is a new version
  (`"version": 2`) and a reader that reads both; a v1 file stays readable. A new optional key is also a new version: the v1 reader
  refuses keys it does not know (section 6), so a baker can never add a meaning the sim would silently drop.
- Every file has its Unity `.meta` (a fresh guid), as every pack file has.

## 3. Units and frames

- Metres, radians, seconds. Numbers are JSON numbers, read exactly (`Js.ParseNumber`) and written as the shortest text that reads back
  to the same double (`DataWrite.NumberText`); NaN, the infinities and -0 as `{"$number": "..."}` (none is expected in a place).
- Axes are the sim's: x and z the ground plane, y up. The viewer draws the sim's (x, y, z) at Unity's (x, y, -z) (LandMeshes, PlaceView and the bodies alike), so a baker maps sim z = -scene z, and a Terrain's row j to nv - j. Red
  faces +x at the start of a battle.
- **The place's frame**: the frame the place was built in (the editor scene's origin). The place-level land, soft ground and solids
  (`ground`, `soft`, `solids` at the root) are in it.
- **A floor's frame**: the world's frame when that floor is fought, its origin at the floor's middle `at` (given in the place's frame).
  The reader moves every place-level part by `-at` (`x - at[0]`, `z - at[1]`), as pyongyang.js:909-910 moves the town's solids for its
  fight. A floor's own land and soft ground (`floors.<name>.ground`, `.soft`) are written in the floor's frame already and not moved.
- Yaw (a solid's turn about y) is terrain.js's: a point's local coordinates are `u = dx cos(yaw) - dz sin(yaw)`,
  `v = dx sin(yaw) + dz cos(yaw)`, so the solid's length axis u lies along `(cos yaw, -sin yaw)` in (x, z). That is Unity's turn about
  y with z mirrored: a transform with Euler y = θ degrees has yaw = -θ π / 180.

## 4. The place file

```
{ "version": 1, "kind": "place", "place": "<name>",
  "surface"?: "<kind>",
  "floors": { "<floor>": floor, ... },          (at least one; the first is the place's default)
  "ground"?: [ field, ... ],                     (place frame)
  "soft"?: [ area, ... ],                        (place frame)
  "solids"?: [ solid, ... ],                     (place frame)
  "sea"?: <m> }                                  (absent: no sea)
```

- `place`: the game's name of the place; its key must be the file's.
- `surface`: the ground's kind under foot where nothing else says (surface.js `PLACE_SURFACE`'s value for the place: `grass`, `earth`,
  `sand`, `stone`, `snow`, `mud`, `wood`, `tile`). Read and held (`BakedPlace.Surface`); the engine's ear still reads `PLACE_SURFACE` by
  the place's name (section 9).
- `sea`: terrain.js createTerrain's `sea` (the water's level the terrain reports); absent is createTerrain's default, no sea.

**A floor** (`floors.<floor>`; its name small letters, digits, `-`, `_`):

```
{ "at": [x, z], "halfX": m, "halfZ": m,
  "ring"?: bool, "camps"?: bool, "forts"?: bool, "paddies"?: bool, "storm"?: bool, "open"?: bool,
  "drop"?: { "at": m, "floor": m, "to": m, "reason": "<text>" },
  "ride"?: { "x": [m, ...], "z": [m, ...], "edge": m },
  "ground"?: [ field, ... ], "soft"?: [ area, ... ] }      (the floor's frame)
```

- `at`: the floor's middle in the place's frame (required; `[0, 0]` where the place was built about its floor).
- `halfX`, `halfZ`: the fought rectangle's half sizes (the engine's `arena.halfX`, `arena.halfZ`), positive. They are the FOUGHT size, the
  one the armies are laid for, not the level's raw arena: scenarios.js:1021 drawnApart widens a level's arena for its armies (and caps it by
  `SPREAD.room[scene]`), so `thirty`'s 16 x 9 is fought at 22.25 x 9. An author cannot know that number, so the sim owns the rule:
  `Scenarios.FoughtSize(level)` gives a level's fought size and the baker writes it (section 11). A floor of any other size is not used by
  the level that names it (the level keeps its tables), and a test holds every named level to its size.
- The flags and `drop`, `ride` are the engine's `Arena` fields of the same names, copied as they are; absent is the engine's absent.
- `ground`, `soft`: the floor's own land and soft ground, which replace the place's for this floor (today's lie is made for one floor's
  size, so a baked lie is a floor's own; an editor-built land is the place's and every floor shares it).

**A height field** (fieldworks `ground`, sampled by `Terrain.FieldHeight` as every field of the works):

```
{ "at": [x, z], "size": [sx, sz], "cells": [nu, nv], "base"?: m,
  "heights": [h, ...]  |  "chunks": [cu, cv] }
```

- `at` is the field's middle, `size` its extent, `cells` whole numbers from 1. The corners are `(nu + 1) x (nv + 1)`, corner (i, j) at
  `x = at[0] - sx/2 + i sx/nu`, `z = at[1] - sz/2 + j sz/nv`, its height `heights[i + j (nu + 1)]` in metres (i along x fastest).
  Outside its box a field adds nothing (`ReliefAt`).
- `base`: the engine's `Ground.base` (the mean the lie took off; nothing in the physics reads it). Absent where the field has none.
- Exactly one of `heights` (inline) or `chunks` (section 5).

**Soft ground** (fieldworks `soft`: mud and water a foot sinks in), the engine's `Soft`, every key of it:

```
{ "x": [x0, x1], "z": [z0, z1], "depth": m, "firm": n, "viscosity": n, "footing": n, "surface": "<kind>", "edge": m, "water": m,
  "shape"?: "<text>", "murk"?: "<text>", "bare"?: bool }
```

A soft area may instead name a sim-owned preset (format version 2, section 10: `mud`, `ploughed-mud`, `ford`), and the sim fills the numbers.

These numbers are the level's data today (scenarios.js levels' `works.soft`), so a baked place holds them as data. They are not the
baker's to choose (section 8).

**A solid** (terrain.js createTerrain's argument, the engine's `SolidSpec`), compiled by `Terrain.CreateTerrain` with the engine's grid:

```
{ "kind": "slab" | "ramp" | "stairs" | "field" | "wall" | "ceiling", "at": [x, z], "size": [length, width],
  "yaw"?: rad, "top"?: m, "bottom"?: m, "from"?: m, "to"?: m, "steps"?: n, "rise"?: m,
  "cells"?: [nu, nv], "heights"?: [h, ...], "id"?: "<text>", "style"?: "<text>" }
```

What each kind needs is createTerrain's (Physics/Terrain.cs Compile): a slab its `top`; a ramp `from` (height at -u) and `to` (at +u); a
stairs `steps`, `from`, `rise`; a field `cells` and `(nu + 1)(nv + 1)` `heights`; a wall `bottom` and `top`; `bottom` absent is -Infinity
(the solid reaches down without end). `style` is the drawn material, read by the ear (surface.js `STYLE_SURFACE`: `flags`, `cobble`,
`boards`, `grass` ...) and by the walls (`fence`: a body cannot pass it, the eye sees through). A kind or a missing number createTerrain
refuses is refused when the floor is made.

## 5. Large places: chunks

No size cap (D56). A height field may be cut into chunk files so no file is huge and a later streamer can read only the chunks it needs:

- `"chunks": [cu, cv]`: cells a chunk holds along x and z. Chunk (ci, cj) covers corners `i0 = ci cu .. min(i0 + cu, nu)` and
  `j0 = cj cv .. min(j0 + cv, nv)`: neighbouring chunks share their edge corners, and the shared corners must be equal (bit for bit) or
  the load fails, naming the corner.
- Its file is `places/<key>/<field>-<ci>-<cj>.json`, `<field>` being `ground<k>` for the place's k-th field and `<floor>-ground<k>` for a
  floor's own: `{ "version": 1, "kind": "place-chunk", "place": "<name>", "field": "<field>", "from": [i0, j0], "corners": [ni, nj],
  "heights": [...] }`, `ni nj` heights with i fastest.
- Every chunk must be there; a missing one fails the load by its path. v1 reads all of a field's chunks when the place is read
  (streaming by chunk is a later reader's, not a format change).
- Solids are a list, unsized; a place of tens of thousands of solids is one longer list (createTerrain grids them by cell). Cutting the
  solids into chunk files is v2 if a place ever needs it.

## 6. Reading (the sim)

`BakedPlace.Read(folder, key)` / `BakedPlace.Of(folder, place)` (null where the pack has no baked file of the place), then
`ArenaOf(floor, tables.Config)`: the engine's `Arena` with the floor's half sizes and flags, `works.ground` and `works.soft` (the floor's
own, else the place's moved by `-at`), and `terrain = Terrain.CreateTerrain(config, the place's solids moved by -at, sea)`. A floor's
Arena is made once, the same object every call after, as the source makes a place's floor once (a world's terrain queries stamp it).

- Strict: a key the format does not name fails the load naming its path; a required key missing, a value of the wrong type, a corner
  count that is not `(nu + 1)(nv + 1)`, non-positive sizes, a broken chunk: each fails naming where.
- Deterministic: no floats, no hashing, no dictionary order (the floors in file order), no clock; the same file is the same Arena on
  every machine. The world it makes stays serializable through the snapshot codec as any world.
- An Arena whose `works.ground` is set is taken by createWorld as it is (arenaOnItsGround asks no lie), so a baked land replaces the
  lie with no engine change.

## 7. Writing, and the proof

- `BakedPlace.Text()` is the one canonical text: the keys in the order of section 4, absent ones left out, the pack's layout
  (`DataWrite.Pretty`). `ChunkTexts()` the chunk files; `Write(folder)` writes both. Read, write, read is the same text and data.
- `BakedPlaceExport.Of(config, place, floor, worldArena, floorAt, placeSolids, surface)` bakes a place from the sim's own data: a world's
  fought floor (world 0's `world.arena`) and the place's solids as createTerrain took them. It bakes the ground and soft ground (a level's
  other fieldworks are the level's, section 9), and it checks that the baked floor, read back, is the fought one by value (`SameFloor`: every number by its bits, the compiled
  solids and the grid) before it returns.
- The proof places (needs/p-bake-r.md): `field` (Battle Mode `thirty`: the lie's land, 49 x 22 cells under a floor of 22.25 x 9),
  `pyongyangtown` (`pyongyang`: 931 solids, the floor's middle at PY_TOWN_FIGHT.at, the wings' floor 26 x 15), `sarhu`
  (`byeokjegwan`: a mud field as soft ground; Sarhu's lie lays no land under the floor, its rolls all begin past it). Each level's world made with its floor
  read from the committed file has the hand-built floor by value and the hand-built world's worldHash at world 0 and after each of 60
  think-then-step steps (`Tests/Places/BakedPlaceTests.cs`).

## 8. To the MacBook baker

The baker turns an authored place scene (L0's `PlaceAuthored` root: its `Land` (`PlaceAuthoredLand`: near and far TerrainData, `NearAt`,
`FarAt`, `HalfX`, `HalfZ`) and its `Placed` prefabs) into `places/<key>.json`. Run it against the reader: a file is good when
`BakedPlace.Read` loads it and `ArenaOf` makes every floor.

What it must write:

- `version` 1, `kind` "place", `place` (the scene's place name), and at least one floor with its `at` and half sizes as authored
  (`PlaceAuthoredLand.HalfX`, `HalfZ`; `at` where the floor's middle lies in the scene).
- The land as the place's `ground`: one field per Terrain tile, sampled at its heightmap's own resolution
  (`TerrainData.GetHeights` x `size.y` + the terrain's y), corner (i, j) at i + j (nu + 1), in metres, in the scene's frame. A field of
  more than about 513 x 513 corners in chunks (256-cell chunks suggested). Heights are written as the doubles the baker computes: they are
  data, read exactly; the baker must compute them the same way every time (no random, no time).
- Solids from colliders: a BoxCollider on an upright transform as a `slab` (a floor or roof one stands on: `top`) or a `wall` (`bottom`,
  `top`), `at` the box's centre (x, z) in the scene's frame, `size` its world length and width, `yaw` minus its transform's Euler y in radians (z is mirrored, section 3);
  ramps, stairs and fields where the prefab says so (a marker component naming the kind and its numbers). The drawn material as `style`
  from the prefab's own tag, from the names in section 4 (`STYLE_SURFACE`).
- Soft ground and the place's `surface` from marker components the designer placed, their values copied as written in the marker.
- Three Unity conversions the baker must make, each a common slip:
  - `TerrainData.GetHeights(0, 0, w, h)` returns `[z, x]` (row = z). The file's corner (i, j) is x index i, z index j, so read
    `heights[j, i]`, never `heights[i, j]`.
  - A Terrain's `transform.position` is its corner (min x, min z), not its middle. Corner (i, j) lies at
    `position.x + i * size.x / (nu)`, `position.z + j * size.z / (nv)` in the place's frame (the scene's origin). Write place-level land as that, unmoved: the reader subtracts the floor's `at` itself (section 3).
  - A BoxCollider's `size` is local: its world length and width are `size` times the transform's `lossyScale` (x and z), and its
    world centre is `transform.TransformPoint(center)`, not `transform.position`.
- The text as `BakedPlace.Text()` writes it (the C# writer is the reference; a baker in the editor can call it: build a `BakedPlace`
  and call `Write`). Same scene in, same bytes out.

What it must never decide:

- No gameplay or tuning value: no friction, softness, footing, sink depth, damage, AI weight, spawn rule or speed. The soft ground's
  numbers come from the designer's marker (or a sim-owned preset when one exists), never from the baker's defaults or from the look
  (a texture is not a softness).
- No floor of its own choosing: the floors and their sizes are authored, not inferred from the scene's bounds.
- No look data in the file: materials, colours, light, plants and weather are the viewer's (L0's place looks), never the sim's.
- No key the format does not name (the reader refuses it); a need for one goes to the lead as a format change (section 2).
- No grid, cell or margin of the terrain: the engine grids the solids itself (Config's `world.terrain`).

## 9. Not in v1 (gaps, named)

- **Fieldworks other than ground and soft** (decided: the level's; the seam below): `works.walls`, `stakes`, `ditches`, `breach`,
  `ladders`, `gatehouse`, `placeDraws` are the levels' (agincourt's stakes, rhodes' and malta's walls and breach, nagashino's palisade,
  pavia's stockade) and stay in scenarios.json. The format holds none of them and gets none; a baker never writes them.
  **The seam** (P-WORKS): a level named in `tables/bakedfloors.json` gets its floor from the baked place **and its own works laid on
  it**, built as on the hand-built path:
  - `Scenarios.ArenaOf(level)` reads the level's own `Works` (the object the hand-built level holds, by reference: the same lists of walls,
    stakes, ditches, the same breach) and calls `BakedFloors.ArenaOf(level, halfX, halfZ, config, ownWorks)` (size rule as before:
    `FitsLevel`), which calls `BakedPlace.ArenaOf(floor, config, ownWorks)`.
  - The Arena is **new** (one a level, made once; the place's own floor object stays whole for the levels that lay nothing, as they get it
    today): the floor's halves, flags, drop, ride and compiled terrain (shared with the floor's own object, not compiled again), and a new
    `Works` of the floor's `ground` and `soft` where the floor holds any, else the level's own, and the level's other fieldworks.
    `BakedPlace.LaysOn(floor, ownWorks)` says whether a level lays anything (any fieldwork, or ground/soft the floor lacks); where it
    does not, the floor's own object is handed over as before (a wired level with no such works is unchanged).
  - Both a floor's soft preset (`ford`, `ploughed-mud`, equal to the level's own soft by a test) and a floor with no soft ground (the level's
    own ford stays) are the same world as the hand-built level: `BakedWiringTests.AWalledLevelKeepsItsWorksOnItsBakedFloor`, world hash at
    world 0 and after 60 steps, for rhodes, malta (floor of `hospitallerFort`), nagashino (of `sengoku`), pavia (of `field`) and agincourt.
  - The exporter (`BakedPlaceExport.Of`) bakes a walled level's floor of its ground and soft ground alone (it no longer refuses the
    fieldworks: they are the level's), so the floor a baker bakes for a walled level is the open floor of its fought size.
  - A baker needs no new key: a place file holds, per walled level, a floor of the level's fought size (`Scenarios.FoughtSize`) and the
    level is named in `bakedfloors.json`; the walls come from scenarios.json.
- **Spawn and start areas**: today a level's formation and a custom battle's placement put the men; no place data is read for it. A v2
  key when a mode asks the place for its start areas.
- **The production seam** (wired by P-WIRE, section 11): a level named in `tables/bakedfloors.json` reads its floor from the baked place.
  `PLACE_ARENAS` (a duel's floor, `PlaceArenas.Of`) and a custom battle's ground still come from their tables until each is rebuilt in its
  family lane (D57).
- **`surface` and per-cell ground kinds**: the ear reads `PLACE_SURFACE` by the place's name; `surface` is held, not yet read. A
  per-cell ground-kind map (grass here, a road there) beyond soft areas and solids' styles is v2.
- **A floor with no land still lets the lie in**: createWorld lays the place's lie under an Arena with no `works.ground`, so a baked floor
  without land (sarhu's) is the same world only because the lie lays nothing there too. Once the game reads baked places, a floor with
  no land should come with an empty `ground` list or the lie should not be asked for a baked place (the wiring lane's, with the engine's
  owner).
- **`PLACE_ENV`'s `own`** (render.js: a place the open-air system does not draw whole) and the `PLACE_ARENAS` entries with `own`: the
  viewer's question, not the sim's; not held.
- **The `.hland` land file** (agincourt): its field is a place-level `ground` (LandField.ToGround) and can be baked the same way; not
  converted here.

## 10. Format version 2 (P-WIRE)

A file of `"version": 2` reads everything version 1 does and two things more; the reader reads both versions, and `BakedPlace.Text()` writes
version 2 only for a place that uses one of them (every v1 file keeps its bytes). A v1 file holding a v2 key is refused by its path. Read a
place file with `Data.ParseJson` (the pack's `Data.Parse` is version 1 only); chunk files stay version 1.

- **Soft-ground presets.** A soft area may be `{ "preset": "<name>", "x": [x0, x1], "z": [z0, z1] }`: nothing else (a `depth` beside a
  `preset` is refused). The sim fills the numbers from `SoftPresets` (content pack `tables/softground.json`, read when a preset is first
  met, from the folder the place is read from): `mud` (Sarhu's), `ploughed-mud` (Agincourt's), `ford` (Nagashino's), each a copy of that
  level's own soft area, held to it by a test. An unknown name is refused naming it. No other preset exists because no other level has soft
  ground; paddies are an arena flag (`paddies`), not soft ground. In memory the area is a `Soft` with the preset's numbers and the name is
  kept beside it (`BakedPlace.SoftNames` / `BakedFloor.SoftNames`, parallel to `Soft`, null at an area with numbers) so a write gives the
  name back. A baker adds one with `floor.Soft.Add(SoftPresets.Load().Of(name, x, z))` and the name in `SoftNames` (lists of one length).
- **Capsules.** A solid `{ "kind": "capsule", "at": [x, z], "radius": r, "top": m, "bottom"?: m, "id"?, "style"? }` is held as its
  bounding shape: an upright `wall` of the square `2r x 2r` about the axis, between its ends (a body cannot pass it; no yaw: a circle has
  none). `BakedPlace.SolidRadius` (parallel to `Solids`, null at a box) keeps the radius so a write gives the capsule back. A mesh collider
  is still refused by the baker by name.

## 11. The wiring (P-WIRE)

- **Which level fights on which baked floor**: `tables/bakedfloors.json` (`{ "version": 1, "kind": "baked-floors", "levels": { "<level>":
  { "place": "<place>", "floor": "<floor>" } } }`), read by `BakedFloors`. Today `thirty` (field), `pyongyang` (pyongyangtown) and
  `byeokjegwan` (sarhu). A new baked place is wired by one line there.
- **The seam**: `Scenarios` (its optional `BakedFloors` argument; the game's three constructions pass `BakedFloors.Load()`) answers
  `ArenaOf(level)` with the baked floor's own Arena (made once, the same object every call) for a named level whose fought size is the
  floor's, and from its generated tables otherwise (a level not named; a mustered or custom army's wider floor). A level with fieldworks
  (walls, stakes, breach ...) gets them laid on the baked floor (section 9, "The seam"). A floor with land is not
  given the lie; a floor without land (Sarhu's) still lets the place's lie in, as before (the lie lays nothing there).
- **The proof**: `BakedWiringTests`: each of the three levels made with its baked floor has the hand-built floor by value and the same
  worldHash at world 0 and after each of 60 steps. Nothing moved.
- **The size rule**: `Scenarios.FoughtSize(level)`, the size `battleOf` draws the armies apart to. The baker writes it as the floor's
  `halfX`/`halfZ` for a level the place is built for (`thirty`: 22.25 x 9).
- **Order of work for a baker**: choose the level; ask `FoughtSize`; write the floor; list it in `bakedfloors.json`; run `BakedWiringTests`.
