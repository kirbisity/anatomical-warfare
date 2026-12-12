# For the MacBook: the place baker's contract (P-BAKE-R, PARITY D57)

The format is `unity/Docs~/lead/BAKED-PLACE.md`; section 8 is addressed to you. The sim's reader is
`unity/Assets/Hacs/Sim/Core/Content/Places/BakedPlace*.cs` (Hacs.Content): it is the authority where the note and the code differ.

## What to build

An editor baker that turns an authored place scene (L0's `PlaceAuthored` root: `Land` = `PlaceAuthoredLand`, `Placed` = the dropped
prefabs) into `unity/Assets/StreamingAssets/Content/places/<key>.json` (and, for a large land, chunk files `places/<key>/*.json`), each
with a `.meta` of a fresh guid. `<key>` = `BakedPlace.KeyOf(placeName)` (capitals become `-` and the small letter).

## Done when

1. `BakedPlace.Read(DataFolder.Content(), key)` loads the file and `ArenaOf(floor, tables.Config)` makes every floor (the reader is
   strict: an unknown key, a wrong corner count, a broken chunk edge fail by name).
2. Baking the same scene twice writes the same bytes (build a `BakedPlace` and call `Write(folder)`: the C# writer is the canonical text).
3. Read, write, read is the same text (`Tests/Places/BakedPlaceTests.cs` runs this on every file in `places/`;
   a new file is picked up by itself).

## The rules (BAKED-PLACE.md section 8, short)

- Write: the floors as authored (`at`, `halfX`, `halfZ`), the land as height fields in metres from the Terrain tiles (chunks past about
  513 x 513 corners), solids from colliders (slab, wall; ramp, stairs, field from marker components), `style` from the prefab's tag,
  soft ground and `surface` from the designer's markers, values copied as written.
- Frame: sim (x, y, z) = Unity (x, y, z); a transform's Euler y in degrees x pi / 180 is the solid's `yaw`; place-level parts in the
  scene's frame, each floor's `at` its middle there.
- Never decide: a gameplay or tuning number (softness, footing, friction, damage, speed, spawns), a floor from the scene's bounds, a look
  value (materials, light, plants, weather stay in the viewer's data), a key the format does not name, the terrain grid's cell or margin.

## Not yet (ask the lead, do not work round)

Walls, stakes, ditches, breaches, ladders and gatehouses as place data; spawn and start areas; a per-cell ground-kind map; the game
reading a baked place in place of its hand tables (the family lanes wire each place). BAKED-PLACE.md section 9.
